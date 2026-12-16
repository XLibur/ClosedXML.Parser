using System.Text;

namespace XLibur.Parser;

/// <summary>
/// Where a modified formula is. <see cref="FormulaConverter"/> passes it to every method of a
/// <see cref="FormulaModifier"/>.
/// </summary>
public class ModContext
{
    internal ModContext(string formula, string sheet, int row, int col, bool isA1, FormulaModifier modifier)
    {
        // A formula that is empty or nothing but whitespace is refused, but by the parser and as a
        // ParsingException, which is what FormulaConverter documents and what every other unparseable
        // text gets. Refusing it here threw an ArgumentException naming a parameter the caller never
        // passed, so the same input came back as two different exception types depending on which
        // entry point read it.
        if (formula is null)
            throw new ArgumentNullException(nameof(formula));

        if (row is < 1 or > RowCol.MaxRow)
            throw new ArgumentOutOfRangeException(nameof(row));

        if (col is < 1 or > RowCol.MaxCol)
            throw new ArgumentOutOfRangeException(nameof(col));

        Formula = formula;
        Sheet = sheet;
        Row = row;
        Col = col;
        IsA1 = isA1;
        Modifier = modifier;
    }

    /// <summary>
    /// The original formula without any modifications. The modification writes the formula again from it, so a
    /// modifier gets the parts of the formula, not the text.
    /// </summary>
    internal string Formula { get; }

    /// <summary>
    /// Name of the sheet the formula is on.
    /// </summary>
    public string Sheet { get; }

    /// <summary>
    /// Absolute row number in a sheet.
    /// </summary>
    public int Row { get; }

    /// <summary>
    /// Absolute column number in a sheet.
    /// </summary>
    public int Col { get; }

    /// <summary>
    /// Is the formula written in the A1 reference style? If not, it is written in R1C1, and so are the references
    /// passed to the modifier.
    /// </summary>
    public bool IsA1 { get; }

    /// <summary>
    /// The modifier of the formula.
    /// </summary>
    internal FormulaModifier Modifier { get; }

    /// <summary>
    /// The replacements of the modification, in the order they lie in the formula. They don't overlap.
    /// </summary>
    private List<Edit>? _edits;

    /// <summary>
    /// The text of every replacement, one after another. A replacement a later one dropped leaves its text
    /// here, unread.
    /// </summary>
    private StringBuilder? _replacements;

    /// <summary>
    /// Start the text of a replacement. Append it to <see cref="Replacement.Text"/>, then put it in with
    /// <see cref="Replace(SymbolRange, Replacement)"/> or <see cref="ReplaceCallee"/>.
    /// </summary>
    internal Replacement BeginReplacement() => new(_replacements ??= new StringBuilder());

    internal TransformedSymbol Replace(SymbolRange range, string text)
    {
        var replacement = BeginReplacement();
        replacement.Text.Append(text);
        return Replace(range, replacement);
    }

    /// <summary>
    /// Replace <paramref name="range"/>. The replacement covers the nodes inside the range, so their
    /// replacements are dropped.
    /// </summary>
    internal TransformedSymbol Replace(SymbolRange range, Replacement replacement)
    {
        var edits = _edits ??= new List<Edit>();
        var first = FirstEditFrom(range.Start);
        edits.RemoveRange(first, edits.Count - first);
        edits.Add(replacement.ToEdit(range.Start, range.End));
        return TransformedSymbol.Changed(range);
    }

    /// <summary>
    /// Replace the callee of a call, the text from <paramref name="start"/> to <paramref name="end"/>. The
    /// arguments of the call come after the callee and keep their replacements.
    /// </summary>
    internal void ReplaceCallee(int start, int end, Replacement replacement)
    {
        var edits = _edits ??= new List<Edit>();
        edits.Insert(FirstEditFrom(start), replacement.ToEdit(start, end));
    }

    internal string ApplyEdits()
    {
        if (_edits is null || _edits.Count == 0)
            return Formula;

        var length = Formula.Length;
        foreach (var edit in _edits)
            length += edit.TextLength - (edit.End - edit.Start);

        return string.Create(length, this, static (output, ctx) =>
        {
            var formula = ctx.Formula.AsSpan();
            var read = 0;
            foreach (var edit in ctx._edits!)
            {
                formula.Slice(read, edit.Start - read).CopyTo(output);
                output = output.Slice(edit.Start - read);
                ctx._replacements!.CopyTo(edit.TextStart, output, edit.TextLength);
                output = output.Slice(edit.TextLength);
                read = edit.End;
            }

            formula.Slice(read).CopyTo(output);
        });
    }

    /// <summary>
    /// The index of the first edit at or after <paramref name="start"/>. The parser reads the nodes of the
    /// formula from left to right, so a node's edits are the last ones and the search runs from the end.
    /// </summary>
    private int FirstEditFrom(int start)
    {
        var index = _edits!.Count;
        while (index > 0 && _edits[index - 1].Start >= start)
            index--;

        return index;
    }

    /// <summary>
    /// The text of one replacement, from where it starts in the shared buffer to the buffer's end.
    /// </summary>
    internal readonly struct Replacement
    {
        private readonly int _textStart;

        internal Replacement(StringBuilder text)
        {
            Text = text;
            _textStart = text.Length;
        }

        internal StringBuilder Text { get; }

        internal Edit ToEdit(int start, int end) => new(start, end, _textStart, Text.Length - _textStart);
    }

    internal readonly record struct Edit(int Start, int End, int TextStart, int TextLength);
}
