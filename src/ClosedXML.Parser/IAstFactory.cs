using JetBrains.Annotations;

namespace XLibur.Parser;

/// <summary>
/// A factory used to create an AST through <see cref="FormulaParser{TScalarValue,TNode,TContext}"/>.
/// </summary>
/// <remarks>
/// Sheet names are in most cases strings, while most other texts are <c>ReadOnlySpan&lt;char&gt;</c>.
/// The reason is that sheet name is always used as-is and in some methods is null, while
/// other parameters might be processed. E.g. errors are likely to be transformed to enum, function name
/// might need conversion from text <c>IFS</c> to <c>_xlfn.IFS</c> and so on.
/// </remarks>
/// <typeparam name="TScalarValue">Type of a scalar value used across expressions.</typeparam>
/// <typeparam name="TNode">Type of a node used in the AST.</typeparam>
/// <typeparam name="TContext">A context of the parsing. It's passed to every factory method and can contain global info that doesn't belong individual nodes.</typeparam>
[PublicAPI]
public interface IAstFactory<TScalarValue, TNode, in TContext>
{
    /// <summary>
    /// Create a logical value for an array item.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Symbol range of the logical token in the formula.</param>
    /// <param name="value">The logical value of an array.</param>
    TScalarValue LogicalValue(TContext context, SymbolRange range, bool value);

    /// <summary>
    /// Create a numerical value for an array item.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Symbol range of the number token in the formula.</param>
    /// <param name="value">The numeric value of an array. Never <c>NaN</c> or <c>Infinity</c>.</param>
    TScalarValue NumberValue(TContext context, SymbolRange range, double value);

    /// <summary>
    /// Create a text value for an array item.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Symbol range of the text token in the formula.</param>
    /// <param name="text">The text. The characters of text are already unescaped.</param>
    TScalarValue TextValue(TContext context, SymbolRange range, string text);

    /// <summary>
    /// Create an error for an array item.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Symbol range of the error token in the formula.</param>
    /// <param name="error">The error text, string with <c>#</c> until the end of an error. No whitespace, converted to upper case, no matter the input.</param>
    TScalarValue ErrorValue(TContext context, SymbolRange range, ReadOnlySpan<char> error);

    /// <summary>
    /// Create an array for scalar values.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Symbol range of the array symbol in the formula.</param>
    /// <param name="rows">Number of rows of an array. At least 1.</param>
    /// <param name="columns">Number of column of an array. At least 1.</param>
    /// <param name="elements">Elements of an array, row by row. The number of elements is <paramref name="rows"/>*<paramref name="columns"/>.</param>
    TNode ArrayNode(TContext context, SymbolRange range, int rows, int columns, IReadOnlyList<TScalarValue> elements);

    /// <summary>
    /// Create a blank node. In most cases, a blank argument of a function, e.g. <c>IF(TRUE,,)</c>.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the blank.</param>
    TNode BlankNode(TContext context, SymbolRange range);

    /// <summary>
    /// Create a node with a logical value.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the logical.</param>
    /// <param name="value">The logical value that will be represented by the node.</param>
    TNode LogicalNode(TContext context, SymbolRange range, bool value);

    /// <summary>
    /// Create a node with an error value.
    /// </summary>
    /// <remarks>
    /// A ref error that swallowed a reference (e.g. <c>#REF!$A$4</c>, <c>#REF!#REF!</c> or <c>!#REF!</c>) also
    /// uses this node. In that case, the <paramref name="range"/> contains whole section used to create the
    /// error, but <paramref name="error"/> contains normalized <c>#REF!</c> error. A ref error qualified with
    /// a sheet, e.g. <c>Sheet1!#REF!</c>, is a <see cref="SheetErrorNode"/> instead, because its sheet is
    /// still there to be renamed.
    /// </remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the error.</param>
    /// <param name="error">The error text, string with <c>#</c> until the end of an error. No whitespace. In upper case format.</param>
    TNode ErrorNode(TContext context, SymbolRange range, ReadOnlySpan<char> error);

    /// <summary>
    /// Create a node for a ref error qualified with a sheet, e.g. <c>Sheet1!#REF!</c> or
    /// <c>'[1]Jane''s'!#REF!</c>. Only the area the reference pointed to is gone; the sheet is still there and
    /// a modification renames it like the sheet of any other reference.
    /// </summary>
    /// <remarks>
    /// The grammar allows one sheet here, optionally behind a book prefix, but never a sheet range:
    /// <c>First:Last!#REF!</c> doesn't parse.
    /// </remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the sheet prefix and the error.</param>
    /// <param name="workbookIndex">Index of the workbook the sheet is in, or <c>null</c> when it is in this workbook.</param>
    /// <param name="sheet">The name of the sheet, unescaped and without the quotes it was written with.</param>
    /// <param name="error">The error text, as written in the formula, e.g. <c>#REF!</c>.</param>
    TNode SheetErrorNode(TContext context, SymbolRange range, int? workbookIndex, string sheet, ReadOnlySpan<char> error);

    /// <summary>
    /// Create a node with an error value.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the number.</param>
    /// <param name="value">The numeric value of an array. Never <c>NaN</c> or <c>Infinity</c>.</param>
    TNode NumberNode(TContext context, SymbolRange range, double value);

    /// <summary>
    /// Create a node with a text value.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the text.</param>
    /// <param name="text">The text. The characters of text are already unescaped.</param>
    TNode TextNode(TContext context, SymbolRange range, string text);

    /// <summary>
    /// Create a node for a reference to cells without a worksheet.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the reference.</param>
    /// <param name="reference">The referenced area.</param>
    TNode Reference(TContext context, SymbolRange range, ReferenceArea reference);

    /// <summary>
    /// Create a node for a reference in a specific sheet.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the sheet reference.</param>
    /// <param name="sheet">Name of a sheet (unescaped) of the <paramref name="reference"/>.</param>
    /// <param name="reference">Area in the sheet.</param>
    TNode SheetReference(TContext context, SymbolRange range, string sheet, ReferenceArea reference);

    /// <summary>
    /// Create a node that processes a bang reference in a formula (e.g <c>"Branch:" &amp; !$C$5</c>). Bang reference should
    /// <list>
    ///   <item>Be used only in defined names.</item>
    ///   <item>Always be absolute (name doesn't have an anchor).</item>
    /// </list>
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the bang reference.</param>
    /// <param name="reference">Area in the sheet.</param>
    TNode BangReference(TContext context, SymbolRange range, ReferenceArea reference);

    /// <summary>
    /// Create a node for a 3D reference.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the 3D reference.</param>
    /// <param name="firstSheet">First sheet of 3D reference.</param>
    /// <param name="lastSheet">Last sheet of 3D reference.</param>
    /// <param name="reference">Area in all sheets of 3D reference.</param>
    TNode Reference3D(TContext context, SymbolRange range, string firstSheet, string lastSheet, ReferenceArea reference);

    /// <summary>
    /// Create a node for a reference to cells of a specific sheet in a different worksheet.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the external sheet reference.</param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="sheet">Name of a sheet (unescaped) of the <paramref name="reference"/>.</param>
    /// <param name="reference">Area the external sheet.</param>
    TNode ExternalSheetReference(TContext context, SymbolRange range, int workbookIndex, string sheet, ReferenceArea reference);

    /// <summary>
    /// Create a node for a 3D reference in a different workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the external 3D reference.</param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="firstSheet">First sheet of 3D reference.</param>
    /// <param name="lastSheet">Last sheet of 3D reference.</param>
    /// <param name="reference">Area in all sheets of 3D reference.</param>
    TNode ExternalReference3D(TContext context, SymbolRange range, int workbookIndex, string firstSheet, string lastSheet, ReferenceArea reference);

    /// <summary>
    /// Create a node for a function.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the function including arguments.</param>
    /// <param name="functionName">Name of a function.</param>
    /// <param name="arguments">Nodes of argument values. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode Function(TContext context, SymbolRange range, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments);

    /// <summary>
    /// Create a node for a function, from arguments the factory can't keep. The parser calls this method for a
    /// function without a sheet or a book prefix. By default, it copies the arguments to an array and calls
    /// <see cref="Function(TContext, SymbolRange, ReadOnlySpan{char}, IReadOnlyList{TNode})"/>. A factory
    /// that doesn't keep the arguments can implement it to avoid the array.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the function including arguments.</param>
    /// <param name="functionName">Name of a function.</param>
    /// <param name="arguments">Nodes of argument values. The parser reuses the memory once the call returns.</param>
    TNode FunctionSpan(TContext context, SymbolRange range, ReadOnlySpan<char> functionName, ReadOnlySpan<TNode> arguments)
        => Function(context, range, functionName, (IReadOnlyList<TNode>)arguments.ToArray());

    /// <summary>
    /// Create a node for a function on a sheet. Might happen for VBA.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range"></param>
    /// <param name="sheetName">Name of a sheet.</param>
    /// <param name="functionName">Name of a function.</param>
    /// <param name="args">Nodes of argument values. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode Function(TContext context, SymbolRange range, string sheetName, ReadOnlySpan<char> functionName,
        IReadOnlyList<TNode> args);

    /// <summary>
    /// Create a node for a sheet-scoped function from an external workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range"></param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="sheetName">Name of a sheet in external workbook.</param>
    /// <param name="functionName">Name of the function.</param>
    /// <param name="arguments">Nodes of argument values. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode ExternalFunction(TContext context, SymbolRange range, int workbookIndex, string sheetName,
        ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments);

    /// <summary>
    /// Create a node for a function from an external workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the function including arguments.</param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="functionName">Name of the function.</param>
    /// <param name="arguments">Nodes of argument values. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode ExternalFunction(TContext context, SymbolRange range, int workbookIndex, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments);

    /// <summary>
    /// Create a cell function. It references another function that should likely contain a LAMBDA value.
    /// </summary>
    /// <remarks>Cell functions are not yet supported by Excel, but are part of a grammar.</remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the cell function.</param>
    /// <param name="cell">A reference to a cell with a LAMBDA. Is a single cell.</param>
    /// <param name="arguments">Arguments to pass to a LAMBDA. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode CellFunction(TContext context, SymbolRange range, RowCol cell, IReadOnlyList<TNode> arguments);

    /// <summary>
    /// Create a node that calls the value of an expression, e.g. <c>LAMBDA(x,x*2)(3)</c>. The target is a function
    /// call or an expression in braces, and an argument list can follow another, as in <c>f(1)(2)</c>.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the target and the arguments.</param>
    /// <param name="target">Node of the expression that gives the value to call, usually a LAMBDA.</param>
    /// <param name="arguments">Arguments to pass to the value. The factory may keep the list: the parser doesn't touch it once the call returns.</param>
    TNode ExpressionCall(TContext context, SymbolRange range, TNode target, IReadOnlyList<TNode> arguments);

    /// <summary>
    /// Create a node to represent a structure reference without a table to a range of columns.
    /// Such reference is only allowed in the table (e.g. total formulas).
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the structure reference.</param>
    /// <param name="area">A portion of a table that should be considered.</param>
    /// <param name="firstColumn">The first column of a range. Null, if whole table. If only one column, same as <paramref name="lastColumn"/>.</param>
    /// <param name="lastColumn">The last column of a range. Null, if whole table.If only one column, same as <paramref name="firstColumn"/>.</param>
    TNode StructureReference(TContext context, SymbolRange range, StructuredReferenceArea area, string? firstColumn, string? lastColumn);

    /// <summary>
    /// Create a node to represent a structure reference to a table.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the structure reference.</param>
    /// <param name="table">A name of a table.</param>
    /// <param name="area">A portion of a table that should be considered.</param>
    /// <param name="firstColumn">The first column of a range. Null, if whole table. If only one column, same as <paramref name="lastColumn"/>.</param>
    /// <param name="lastColumn">The last column of a range. Null, if whole table.If only one column, same as <paramref name="firstColumn"/>.</param>
    TNode StructureReference(TContext context, SymbolRange range, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn);

    /// <summary>
    /// Create a node to represent a structure reference to a table in some other workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the structure reference.</param>
    /// <param name="workbookIndex">Id of external workbook.</param>
    /// <param name="table">A name of a table.</param>
    /// <param name="area">A portion of a table that should be considered.</param>
    /// <param name="firstColumn">The first column of a range. Null, if whole table. If only one column, same as <paramref name="lastColumn"/>.</param>
    /// <param name="lastColumn">The last column of a range. Null, if whole table.If only one column, same as <paramref name="firstColumn"/>.</param>
    TNode ExternalStructureReference(TContext context, SymbolRange range, int workbookIndex, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn);

    /// <summary>
    /// Create a node that should evaluate to a value of a name defined in a workbook.
    /// </summary>
    /// <remarks>
    /// Name can be any formula, though in most cases, it is a cell reference. Also note that
    /// names can be global (usable in a whole workbook) or local (only for one worksheet).
    /// </remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the name.</param>
    /// <param name="name">The defined name.</param>
    TNode Name(TContext context, SymbolRange range, string name);

    /// <summary>
    /// Create a node that should evaluate to a value of a name defined in a worksheet.
    /// </summary>
    /// <remarks>
    /// Name can be any formula, though in most cases, it is a cell reference. Also note that
    /// names can be global (usable in a whole workbook) or local (only for one worksheet).
    /// </remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the name.</param>
    /// <param name="sheet">Name of a sheet, unescaped.</param>
    /// <param name="name">The defined name.</param>
    TNode SheetName(TContext context, SymbolRange range, string sheet, string name);

    /// <summary>
    /// Create a node that processes a bang name in a formula (e.g <c>"Branch:" &amp; !Data</c>). Bang name should
    /// be used only in defined names.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the bang name.</param>
    /// <param name="name">The defined name.</param>
    TNode BangName(TContext context, SymbolRange range, string name);

    /// <summary>
    /// Create a node that should evaluate to a value of a defined name in a different workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range"></param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="name">Name from a workbook. It can be defined name or a name of a table.</param>
    TNode ExternalName(TContext context, SymbolRange range, int workbookIndex, string name);

    /// <summary>
    /// Create a node that should evaluate to a value of a defined name in a worksheet of a different workbook.
    /// </summary>
    /// <remarks>
    /// Name can be any formula, though in most cases, it is a cell reference. Also note that
    /// names can be global (usable in a whole workbook) or local (only for one worksheet).
    /// </remarks>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the name.</param>
    /// <param name="workbookIndex">Id of an external workbook. The actual path to the file is in workbook part, <c>externalReferences</c> tag.</param>
    /// <param name="sheet">Name of a sheet in the external workbook, unescaped.</param>
    /// <param name="name">The defined name.</param>
    TNode ExternalSheetName(TContext context, SymbolRange range, int workbookIndex, string sheet, string name);

    /// <summary>
    /// Create a node for an item of a dynamic data exchange (DDE) link, written after the book prefix
    /// of the link (e.g. <c>[1]!'id1?req?AAPL'</c>). This is how Excel stores a DDE formula in a workbook.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the book prefix and the item.</param>
    /// <param name="workbookIndex">Id of the link in workbook part, <c>externalReferences</c> tag. Its external link part holds the link, a <c>ddeLink</c> with the application and the topic. An item of an <c>oleLink</c> is written the same way.</param>
    /// <param name="item">The item, without the enclosing ticks and with a doubled tick unescaped.</param>
    TNode ExternalDynamicDataExchange(TContext context, SymbolRange range, int workbookIndex, string item);

    /// <summary>
    /// Create a node for an item of a dynamic data exchange (DDE) link, written after the application
    /// and the topic of the link (e.g. <c>Sdemo123|tik!'id1?req?AAPL'</c>). This is how Excel displays
    /// a DDE formula.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the application, the topic and the item.</param>
    /// <param name="application">The DDE server application, the part of the prefix before the first <c>|</c>.</param>
    /// <param name="topic">The topic, the rest of the prefix after the first <c>|</c>.</param>
    /// <param name="item">The item, without the enclosing ticks and with a doubled tick unescaped.</param>
    TNode DynamicDataExchange(TContext context, SymbolRange range, string application, string topic, string item);

    /// <summary>
    /// Create a node that performs a binary operation on values from another nodes.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range">Range in a formula that contains the binary operation.</param>
    /// <param name="operation">Binary operation.</param>
    /// <param name="leftNode">Node that should be evaluated for left argument of a binary operation.</param>
    /// <param name="rightNode">Node that should be evaluated for right argument of a binary operation.</param>
    TNode BinaryNode(TContext context, SymbolRange range, BinaryOperation operation, TNode leftNode, TNode rightNode);

    /// <summary>
    /// Create a node that performs an unary operation on a value from another node.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range"></param>
    /// <param name="operation">Unary operation.</param>
    /// <param name="node">Node that should be evaluated for a value.</param>
    TNode Unary(TContext context, SymbolRange range, UnaryOperation operation, TNode node);

    /// <summary>
    /// This factory method is called for nested expression in braces (<c>(1+2)/4</c>). The problem isn't that
    /// it would be evaluated incorrectly, but it is to preserve braces during A1 to R1C1 transformation.
    /// </summary>
    /// <param name="context">User supplied context for parsing a tree that is an argument of a parsing method.</param>
    /// <param name="range"></param>
    /// <param name="node">The node representing expression in braces.</param>
    /// <remarks>Simplest implementation returns the same node and avoids extra nodes.</remarks>
    TNode Nested(TContext context, SymbolRange range, TNode node);
}
