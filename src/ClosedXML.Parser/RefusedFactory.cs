namespace XLibur.Parser;

/// <summary>
/// The factory of a formula the parser has refused. It takes the place of the caller's factory while the parser
/// returns from the rules it is in, so the caller sees no part of the formula after the error.
/// </summary>
internal sealed class RefusedFactory<TScalarValue, TNode, TContext> : IAstFactory<TScalarValue, TNode, TContext>
{
    internal static readonly RefusedFactory<TScalarValue, TNode, TContext> Instance = new();

    public TScalarValue LogicalValue(TContext context, SymbolRange range, bool value) => default!;

    public TScalarValue NumberValue(TContext context, SymbolRange range, double value) => default!;

    public TScalarValue TextValue(TContext context, SymbolRange range, string text) => default!;

    public TScalarValue ErrorValue(TContext context, SymbolRange range, ReadOnlySpan<char> error) => default!;

    public TNode ArrayNode(TContext context, SymbolRange range, int rows, int columns, IReadOnlyList<TScalarValue> elements) => default!;

    public TNode BlankNode(TContext context, SymbolRange range) => default!;

    public TNode LogicalNode(TContext context, SymbolRange range, bool value) => default!;

    public TNode ErrorNode(TContext context, SymbolRange range, ReadOnlySpan<char> error) => default!;

    public TNode SheetErrorNode(TContext context, SymbolRange range, int? workbookIndex, string sheet, ReadOnlySpan<char> error) => default!;

    public TNode NumberNode(TContext context, SymbolRange range, double value) => default!;

    public TNode TextNode(TContext context, SymbolRange range, string text) => default!;

    public TNode Reference(TContext context, SymbolRange range, ReferenceArea reference) => default!;

    public TNode SheetReference(TContext context, SymbolRange range, string sheet, ReferenceArea reference) => default!;

    public TNode BangReference(TContext context, SymbolRange range, ReferenceArea reference) => default!;

    public TNode Reference3D(TContext context, SymbolRange range, string firstSheet, string lastSheet, ReferenceArea reference) => default!;

    public TNode ExternalSheetReference(TContext context, SymbolRange range, int workbookIndex, string sheet, ReferenceArea reference) => default!;

    public TNode ExternalReference3D(TContext context, SymbolRange range, int workbookIndex, string firstSheet, string lastSheet, ReferenceArea reference) => default!;

    public TNode Function(TContext context, SymbolRange range, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments) => default!;

    public TNode FunctionSpan(TContext context, SymbolRange range, ReadOnlySpan<char> functionName, ReadOnlySpan<TNode> arguments) => default!;

    public TNode Function(TContext context, SymbolRange range, string sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> args) => default!;

    public TNode ExternalFunction(TContext context, SymbolRange range, int workbookIndex, string sheetName, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments) => default!;

    public TNode ExternalFunction(TContext context, SymbolRange range, int workbookIndex, ReadOnlySpan<char> functionName, IReadOnlyList<TNode> arguments) => default!;

    public TNode CellFunction(TContext context, SymbolRange range, RowCol cell, IReadOnlyList<TNode> arguments) => default!;

    public TNode ExpressionCall(TContext context, SymbolRange range, TNode target, IReadOnlyList<TNode> arguments) => default!;

    public TNode StructureReference(TContext context, SymbolRange range, StructuredReferenceArea area, string? firstColumn, string? lastColumn) => default!;

    public TNode StructureReference(TContext context, SymbolRange range, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn) => default!;

    public TNode ExternalStructureReference(TContext context, SymbolRange range, int workbookIndex, string table, StructuredReferenceArea area, string? firstColumn, string? lastColumn) => default!;

    public TNode Name(TContext context, SymbolRange range, string name) => default!;

    public TNode SheetName(TContext context, SymbolRange range, string sheet, string name) => default!;

    public TNode BangName(TContext context, SymbolRange range, string name) => default!;

    public TNode ExternalName(TContext context, SymbolRange range, int workbookIndex, string name) => default!;

    public TNode ExternalSheetName(TContext context, SymbolRange range, int workbookIndex, string sheet, string name) => default!;

    public TNode ExternalDynamicDataExchange(TContext context, SymbolRange range, int workbookIndex, string item) => default!;

    public TNode DynamicDataExchange(TContext context, SymbolRange range, string application, string topic, string item) => default!;

    public TNode BinaryNode(TContext context, SymbolRange range, BinaryOperation operation, TNode leftNode, TNode rightNode) => default!;

    public TNode Unary(TContext context, SymbolRange range, UnaryOperation operation, TNode node) => default!;

    public TNode Nested(TContext context, SymbolRange range, TNode node) => default!;
}
