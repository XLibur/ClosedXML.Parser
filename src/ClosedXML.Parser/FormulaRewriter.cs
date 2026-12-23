using System.Text;

namespace XLibur.Parser;

public partial class FormulaModifier
{
    /// <summary>
    /// Writes a modified formula. It asks the <see cref="ModContext.Modifier"/> of the context about every
    /// part of the formula that can change, and writes a part again only when the answer differs from what
    /// it passed in. Everything else is copied from the original formula, character for character, so a
    /// modification changes what it changes and leaves the rest of the text as it was written.
    /// </summary>
    /// <remarks>
    /// A part is compared as a whole: a reference whose sheet is renamed is written again in full, so the
    /// area of <c>'Old sheet'!D5:D5</c> is written from its value and comes out as <c>New!D5</c>. Only a
    /// part that nothing touched keeps its own text.
    /// <para>
    /// One deliberate exception: <c>#REF!A1</c> and <c>#REF!#REF!</c> are always written as <c>#REF!</c>.
    /// See <see cref="ErrorNode"/>.
    /// </para>
    /// </remarks>
    private sealed class Rewriter : IAstFactory<TransformedSymbol, TransformedSymbol, ModContext>
    {
        private const string REF_ERROR = "#REF!";
        private const string BANG_REF_ERROR = "!#REF!";

        /// <summary>
        /// Ask the modifier what a sheet is called now, and hold the answer to <see cref="CheckRename"/>.
        /// <c>null</c> keeps its meaning - the sheet is gone and the part becomes <c>#REF!</c>.
        /// </summary>
        /// <exception cref="InvalidOperationException">The modifier renamed the sheet to a name
        /// <see cref="NameUtils.IsSheetNameValid"/> rejects.</exception>
        private static string? ModifySheet(ModContext ctx, string sheet)
        {
            var modifiedSheet = ctx.Modifier.ModifySheet(ctx, sheet);
            CheckRename(sheet, modifiedSheet);
            return modifiedSheet;
        }

        /// <summary>
        /// Ask the modifier which sheets a 3D reference spans now, and hold each end of the answer
        /// to <see cref="CheckRename"/>. <c>null</c> means the reference is gone and the part
        /// becomes <c>#REF!</c>.
        /// </summary>
        /// <exception cref="InvalidOperationException">The modifier renamed a sheet to a name
        /// <see cref="NameUtils.IsSheetNameValid"/> rejects, or answered with a sheet range that
        /// names no sheets.</exception>
        private static SheetRange? ModifySheetRange(ModContext ctx, string firstSheet, string lastSheet)
        {
            var modifiedSheets = ctx.Modifier.ModifySheetRange(ctx, firstSheet, lastSheet);
            if (modifiedSheets is null)
                return null;

            // A `default` SheetRange names no sheet at either end, and a reference with no sheets
            // left is answered with `null`. Caught here, the answer is a fault in the call rather
            // than a null reference from inside the writer.
            var modifiedFirstSheet = modifiedSheets.Value.FirstSheet;
            var modifiedLastSheet = modifiedSheets.Value.LastSheet;
            if (modifiedFirstSheet is null || modifiedLastSheet is null)
            {
                throw new InvalidOperationException(
                    $"The modifier answered about the sheets '{firstSheet}' and '{lastSheet}' with a sheet range that names no sheets. A 3D reference that has no sheets left is answered with null.");
            }

            CheckRename(firstSheet, modifiedFirstSheet);
            CheckRename(lastSheet, modifiedLastSheet);
            return modifiedSheets;
        }

        public TransformedSymbol LogicalValue(ModContext ctx, SymbolRange range, bool value)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol NumberValue(ModContext ctx, SymbolRange range, double value)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol TextValue(ModContext ctx, SymbolRange range, string text)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ErrorValue(ModContext ctx, SymbolRange range, ReadOnlySpan<char> error)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ArrayNode(ModContext ctx, SymbolRange range, int rows, int columns, IReadOnlyList<TransformedSymbol> elements)
        {
            return Combine(range, AllOriginal(elements));
        }

        public TransformedSymbol BlankNode(ModContext ctx, SymbolRange range)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol LogicalNode(ModContext ctx, SymbolRange range, bool value)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ErrorNode(ModContext ctx, SymbolRange range, ReadOnlySpan<char> error)
        {
            if (range.Length == error.Length)
                return TransformedSymbol.CopyOriginal(range);

            // `#REF!A1` and `#REF!#REF!` are an invalid formula that Excel can't parse. It is displayed,
            // but likely only because it is a serialization of internal structures. When a sheet is
            // deleted, the result is `#REF!`, which is how it is actually saved in the file. This is the
            // one part that is written again although nothing changed it.
            var symbol = ctx.Formula.AsSpan().Slice(range.Start, range.Length);
            if (symbol.StartsWith(REF_ERROR.AsSpan(), StringComparison.OrdinalIgnoreCase))
                return ctx.Replace(range, REF_ERROR);

            // A bang reference to a deleted cell, `!#REF!`, has no sheet to modify.
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol SheetErrorNode(ModContext ctx, SymbolRange range, int? workbookIndex, string sheet, ReadOnlySpan<char> error)
        {
            // A sheet of another workbook isn't modified.
            if (workbookIndex is not null)
                return TransformedSymbol.CopyOriginal(range);

            var modifiedSheet = ModifySheet(ctx, sheet);
            if (modifiedSheet == sheet)
                return TransformedSymbol.CopyOriginal(range);

            // A sheet error names a sheet that is still there. Once that sheet is gone too, nothing is
            // left to name, and Excel saves such a reference as a plain `#REF!` - writing the error
            // behind a deleted prefix would give `#REF!#REF!`, a formula Excel can't read. See ErrorNode.
            if (modifiedSheet is null)
                return ctx.Replace(range, REF_ERROR);

            var replacement = ctx.BeginReplacement();
            replacement.Text.AppendPrefix(SheetPrefix.Sheet(modifiedSheet)).Append(error);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol NumberNode(ModContext ctx, SymbolRange range, double value)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol TextNode(ModContext ctx, SymbolRange range, string text)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol Reference(ModContext ctx, SymbolRange range, ReferenceArea reference)
        {
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedReference is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text.AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol SheetReference(ModContext ctx, SymbolRange range, string sheet, ReferenceArea reference)
        {
            var modifiedSheet = ModifySheet(ctx, sheet);
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedSheet is null || modifiedReference is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedSheet == sheet && modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Sheet(modifiedSheet))
                .AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol BangReference(ModContext ctx, SymbolRange range, ReferenceArea reference)
        {
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedReference is null)
                return ctx.Replace(range, BANG_REF_ERROR);

            if (modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Bang)
                .AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol Reference3D(ModContext ctx, SymbolRange range, string firstSheet, string lastSheet, ReferenceArea reference)
        {
            var modifiedSheets = ModifySheetRange(ctx, firstSheet, lastSheet);
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedSheets is null || modifiedReference is null)
                return ctx.Replace(range, REF_ERROR);

            var modifiedFirstSheet = modifiedSheets.Value.FirstSheet;
            var modifiedLastSheet = modifiedSheets.Value.LastSheet;
            if (modifiedFirstSheet == firstSheet && modifiedLastSheet == lastSheet && modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Range(modifiedFirstSheet, modifiedLastSheet))
                .AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol ExternalSheetReference(ModContext ctx, SymbolRange range, int workbookIndex, string sheet, ReferenceArea reference)
        {
            // The sheet is a sheet of another workbook, so it isn't modified.
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedReference is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Sheet(sheet, workbookIndex))
                .AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol ExternalReference3D(ModContext ctx, SymbolRange range, int workbookIndex, string firstSheet, string lastSheet, ReferenceArea reference)
        {
            // The sheets are sheets of another workbook, so they aren't modified.
            var modifiedReference = ctx.Modifier.ModifyRef(ctx, reference);
            if (modifiedReference is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedReference.Value == reference)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Range(firstSheet, lastSheet, workbookIndex))
                .AppendRef(modifiedReference.Value);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol Function(ModContext ctx, SymbolRange range, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
        {
            return FunctionSpan(ctx, range, functionName, arguments.ToArray());
        }

        public TransformedSymbol FunctionSpan(ModContext ctx, SymbolRange range, ReadOnlySpan<char> functionName, ReadOnlySpan<TransformedSymbol> arguments)
        {
            var modifiedFunction = ctx.Modifier.ModifyFunction(ctx, functionName);
            if (!modifiedFunction.SequenceEqual(functionName))
            {
                var replacement = ctx.BeginReplacement();
                replacement.Text.Append(modifiedFunction);
                return ReplaceCallee(ctx, range, arguments.IsEmpty ? range.End : arguments[0].OriginalRange.Start, replacement);
            }

            foreach (var argument in arguments)
            {
                if (!argument.IsOriginal)
                    return TransformedSymbol.Changed(range);
            }

            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol Function(ModContext ctx, SymbolRange range, string sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
        {
            var modifiedSheet = ModifySheet(ctx, sheetName);
            if (modifiedSheet is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedSheet != sheetName)
            {
                var replacement = ctx.BeginReplacement();
                replacement.Text.AppendPrefix(SheetPrefix.Sheet(modifiedSheet)).Append(functionName);
                return ReplaceCallee(ctx, range, arguments, replacement);
            }

            return Combine(range, AllOriginal(arguments));
        }

        public TransformedSymbol ExternalFunction(ModContext ctx, SymbolRange range, int workbookIndex, string sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
        {
            // The sheet is a sheet of another workbook, so nothing before the arguments can change.
            return Combine(range, AllOriginal(arguments));
        }

        public TransformedSymbol ExternalFunction(ModContext ctx, SymbolRange range, int workbookIndex, ReadOnlySpan<char> functionName, IReadOnlyList<TransformedSymbol> arguments)
        {
            // The function is a function of another workbook, so nothing before the arguments can change.
            return Combine(range, AllOriginal(arguments));
        }

        public TransformedSymbol CellFunction(ModContext ctx, SymbolRange range, RowCol cell, IReadOnlyList<TransformedSymbol> arguments)
        {
            var modifiedCell = ctx.Modifier.ModifyCellFunction(ctx, cell);
            if (modifiedCell is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedCell.Value != cell)
            {
                var replacement = ctx.BeginReplacement();
                replacement.Text.AppendRef(modifiedCell.Value);
                return ReplaceCallee(ctx, range, arguments, replacement);
            }

            return Combine(range, AllOriginal(arguments));
        }

        public TransformedSymbol StructureReference(ModContext ctx, SymbolRange range, StructuredReferenceArea area, string? firstColumn, string? lastColumn)
        {
            // Nothing in a structured reference without a table can be modified.
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol StructureReference(ModContext ctx, SymbolRange range, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn)
        {
            var modifiedTable = ctx.Modifier.ModifyTable(ctx, table);
            if (modifiedTable is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedTable == table)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text.Append(modifiedTable).Append(GetIntraTableReference(area, firstColumn, lastColumn));
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol ExternalStructureReference(ModContext ctx, SymbolRange range, int workbookIndex, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn)
        {
            // The table is a table of another workbook, so it isn't modified.
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol Name(ModContext ctx, SymbolRange range, string name)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol SheetName(ModContext ctx, SymbolRange range, string sheet, string name)
        {
            var modifiedSheet = ModifySheet(ctx, sheet);
            if (modifiedSheet is null)
                return ctx.Replace(range, REF_ERROR);

            if (modifiedSheet == sheet)
                return TransformedSymbol.CopyOriginal(range);

            var replacement = ctx.BeginReplacement();
            replacement.Text
                .AppendPrefix(SheetPrefix.Sheet(modifiedSheet))
                .Append(name);
            return ctx.Replace(range, replacement);
        }

        public TransformedSymbol BangName(ModContext ctx, SymbolRange range, string name)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ExternalName(ModContext ctx, SymbolRange range, int workbookIndex, string name)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ExternalSheetName(ModContext ctx, SymbolRange range, int workbookIndex, string sheet, string name)
        {
            // The sheet is a sheet of another workbook, so it isn't modified.
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol ExternalDynamicDataExchange(ModContext ctx, SymbolRange range, int workbookIndex, string item)
        {
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol DynamicDataExchange(ModContext ctx, SymbolRange range, string application, string topic, string item)
        {
            // The prefix is the application and the topic of a DDE link, not a sheet, so a sheet rename doesn't apply.
            return TransformedSymbol.CopyOriginal(range);
        }

        public TransformedSymbol BinaryNode(ModContext ctx, SymbolRange range, BinaryOperation operation, TransformedSymbol leftNode, TransformedSymbol rightNode)
        {
            return Combine(range, leftNode.IsOriginal && rightNode.IsOriginal);
        }

        public TransformedSymbol Unary(ModContext ctx, SymbolRange range, UnaryOperation operation, TransformedSymbol node)
        {
            return Combine(range, node.IsOriginal);
        }

        public TransformedSymbol ExpressionCall(ModContext ctx, SymbolRange range, TransformedSymbol target, IReadOnlyList<TransformedSymbol> arguments)
        {
            return Combine(range, target.IsOriginal && AllOriginal(arguments));
        }

        public TransformedSymbol Nested(ModContext ctx, SymbolRange range, TransformedSymbol node)
        {
            return Combine(range, node.IsOriginal);
        }

        /// <summary>
        /// Was every part of a node left as it was written? If so, the node keeps its own text.
        /// </summary>
        private static bool AllOriginal(IReadOnlyList<TransformedSymbol> nodes)
        {
            for (var i = 0; i < nodes.Count; ++i)
            {
                if (!nodes[i].IsOriginal)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// A node whose own text is copied: it changed only if a node inside it did.
        /// </summary>
        private static TransformedSymbol Combine(SymbolRange range, bool allOriginal)
        {
            return allOriginal ? TransformedSymbol.CopyOriginal(range) : TransformedSymbol.Changed(range);
        }

        /// <summary>
        /// Replace the callee of a call, everything before the brace of its argument list. The arguments keep
        /// their own replacements.
        /// </summary>
        private static TransformedSymbol ReplaceCallee(ModContext ctx, SymbolRange range, IReadOnlyList<TransformedSymbol> arguments, ModContext.Replacement replacement)
        {
            return ReplaceCallee(ctx, range, arguments.Count == 0 ? range.End : arguments[0].OriginalRange.Start, replacement);
        }

        private static TransformedSymbol ReplaceCallee(ModContext ctx, SymbolRange range, int argumentsStart, ModContext.Replacement replacement)
        {
            var formula = ctx.Formula;
            var braceIdx = argumentsStart - 1;
            while (formula[braceIdx] != '(')
                braceIdx--;

            ctx.ReplaceCallee(range.Start, braceIdx, replacement);
            return TransformedSymbol.Changed(range);
        }

        private static string GetIntraTableReference(StructuredReferenceArea area, string? firstColumn, string? lastColumn)
        {
            if (firstColumn is null || lastColumn is null)
            {
                // No column

                // Shorthand for full table inside the table.
                if (area == StructuredReferenceArea.None)
                    return "[]";

                if (area == (StructuredReferenceArea.Headers | StructuredReferenceArea.Data))
                    return "[[#Headers],[#Data]]";

                if (area == (StructuredReferenceArea.Data | StructuredReferenceArea.Totals))
                    return "[[#Data],[#Totals]]";

                return Keyword(area);
            }

            if (firstColumn == lastColumn)
            {
                // One column
                if (area == StructuredReferenceArea.None)
                {
                    // One column, no keyword
                    return new StringBuilder(firstColumn.Length + 2)
                        .Append('[').Append(firstColumn).Append(']')
                        .ToString();
                }

                // One column, keyword
                var keywordList = KeywordList(area);
                return new StringBuilder(keywordList.Length + firstColumn.Length + 5)
                    .Append('[')
                    .Append(keywordList).Append(',')
                    .Append('[').Append(firstColumn).Append(']')
                    .Append(']')
                    .ToString();
            }
            else
            {
                // Two columns
                var keywordList = KeywordList(area);
                var sb = new StringBuilder(firstColumn.Length + lastColumn.Length + keywordList.Length + 8);
                sb.Append('[');
                if (keywordList.Length > 0)
                    sb.Append(keywordList).Append(',');

                return sb
                    .Append('[').Append(firstColumn).Append(']')
                    .Append(':')
                    .Append('[').Append(lastColumn).Append(']')
                    .Append(']')
                    .ToString();
            }

            static string KeywordList(StructuredReferenceArea area)
            {
                return area switch
                {
                    StructuredReferenceArea.Headers | StructuredReferenceArea.Data => "[#Headers],[#Data]",
                    StructuredReferenceArea.Data | StructuredReferenceArea.Totals => "[#Data],[#Totals]",
                    _ => Keyword(area),
                };
            }

            static string Keyword(StructuredReferenceArea area)
            {
                return area switch
                {
                    StructuredReferenceArea.None => string.Empty,
                    StructuredReferenceArea.Headers => "[#Headers]",
                    StructuredReferenceArea.Data => "[#Data]",
                    StructuredReferenceArea.Totals => "[#Totals]",
                    StructuredReferenceArea.All => "[#All]",
                    StructuredReferenceArea.ThisRow => "[#This Row]",
                    _ => throw new NotSupportedException(),
                };
            }
        }
    }
}
