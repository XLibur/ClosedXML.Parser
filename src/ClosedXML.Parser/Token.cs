using System.Reflection;
using XLibur.Parser.Rolex;

// ReSharper disable InconsistentNaming
namespace XLibur.Parser;

/// <summary>
/// A token for a formula input.
/// </summary>
internal readonly struct Token
{
    private static readonly IReadOnlyDictionary<int, string> SymbolNames = typeof(Token)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(int) && f.IsLiteral)
        // A literal int field always has a value, so the unboxing cannot see a null.
        .ToDictionary(x => (int)x.GetValue(null)!, x => x.Name);

    /// <summary>
    /// An error symbol id.
    /// </summary>
    public const int ErrorSymbolId = -2;

    /// <summary>
    /// An symbol id for end of file. Mostly for compatibility with ANTLR.
    /// </summary>
    public const int EofSymbolId = -1;

    // The IDs are the ones of the ANTLR lexer, which numbers the tokens from 1 (see FormulaLexer.tokens).
    // The Rolex tables are generated from the same grammar, but number the tokens from 0, and the lexer
    // adds one to what a table accepts. Deriving each ID from the generated constant keeps this list in
    // step with the grammar. Both tables number the tokens alike, so the A1 one stands for both.
    public const int REF_CONSTANT = LexerTables.REF_CONSTANT + 1;
    public const int NONREF_ERRORS = LexerTables.NONREF_ERRORS + 1;
    public const int LOGICAL_CONSTANT = LexerTables.LOGICAL_CONSTANT + 1;
    public const int NUMERICAL_CONSTANT = LexerTables.NUMERICAL_CONSTANT + 1;
    public const int STRING_CONSTANT = LexerTables.STRING_CONSTANT + 1;
    public const int POW = LexerTables.POW + 1;
    public const int MULT = LexerTables.MULT + 1;
    public const int DIV = LexerTables.DIV + 1;
    public const int PLUS = LexerTables.PLUS + 1;
    public const int MINUS = LexerTables.MINUS + 1;
    public const int CONCAT = LexerTables.CONCAT + 1;
    public const int EQUAL = LexerTables.EQUAL + 1;
    public const int NOT_EQUAL = LexerTables.NOT_EQUAL + 1;
    public const int LESS_OR_EQUAL_THAN = LexerTables.LESS_OR_EQUAL_THAN + 1;
    public const int LESS_THAN = LexerTables.LESS_THAN + 1;
    public const int GREATER_OR_EQUAL_THAN = LexerTables.GREATER_OR_EQUAL_THAN + 1;
    public const int GREATER_THAN = LexerTables.GREATER_THAN + 1;
    public const int PERCENT = LexerTables.PERCENT + 1;
    public const int SEMICOLON = LexerTables.SEMICOLON + 1;
    public const int COLON = LexerTables.COLON + 1;
    public const int OPEN_BRACE = LexerTables.OPEN_BRACE + 1;
    public const int CLOSE_BRACE = LexerTables.CLOSE_BRACE + 1;
    public const int OPEN_CURLY = LexerTables.OPEN_CURLY + 1;
    public const int CLOSE_CURLY = LexerTables.CLOSE_CURLY + 1;
    public const int COMMA = LexerTables.COMMA + 1;
    public const int SPACE = LexerTables.SPACE + 1;
    public const int INTERSECT = LexerTables.INTERSECT + 1;
    public const int SPILL = LexerTables.SPILL + 1;
    public const int BOOK_PREFIX = LexerTables.BOOK_PREFIX + 1;
    public const int BANG_REFERENCE = LexerTables.BANG_REFERENCE + 1;
    public const int SHEET_RANGE_PREFIX = LexerTables.SHEET_RANGE_PREFIX + 1;
    public const int SINGLE_SHEET_PREFIX = LexerTables.SINGLE_SHEET_PREFIX + 1;
    public const int A1_CELL = LexerTables.A1_CELL + 1;
    public const int A1_SPAN_REFERENCE = LexerTables.A1_SPAN_REFERENCE + 1;
    public const int REF_FUNCTION_LIST = LexerTables.REF_FUNCTION_LIST + 1;
    public const int CELL_FUNCTION_LIST = LexerTables.CELL_FUNCTION_LIST + 1;
    public const int USER_DEFINED_FUNCTION_NAME = LexerTables.USER_DEFINED_FUNCTION_NAME + 1;
    public const int NAME = LexerTables.NAME + 1;
    public const int INTRA_TABLE_REFERENCE = LexerTables.INTRA_TABLE_REFERENCE + 1;
    public const int DDE_ITEM = LexerTables.DDE_ITEM + 1;
    public const int BANG_NAME = LexerTables.BANG_NAME + 1;

    /// <summary>
    /// A token ID or TokenType. Non-negative integer. The values are from Antlr grammar, starting with 1.
    /// See <c>FormulaLexer.tokens</c>. The value -1 indicates an error and unrecognized token and is always
    /// last token.
    /// </summary>
    public readonly int SymbolId;

    /// <summary>
    /// The starting index of a token, in code units (=chars).
    /// </summary>
    public readonly int StartIndex;

    /// <summary>
    /// Length of a token in code units (=chars). For non-error tokens, must be at least 1. Ignore for error token.
    /// </summary>
    public readonly int Length;

    public Token(int symbolId, int startIndex, int length)
    {
        SymbolId = symbolId;
        StartIndex = startIndex;
        Length = length;
    }

    public static Token EofSymbol(int index) => new(EofSymbolId, index, 0);

    public static string GetSymbolName(int symbolId)
    {
        if (!SymbolNames.TryGetValue(symbolId, out var name))
            throw new ArgumentOutOfRangeException(nameof(symbolId), symbolId, "Invalid symbol.");

        return name;
    }

    public bool Equals(Token other)
    {
        return SymbolId == other.SymbolId && StartIndex == other.StartIndex && Length == other.Length;
    }

    public override bool Equals(object? obj)
    {
        return obj is Token other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            var hashCode = SymbolId;
            hashCode = (hashCode * 397) ^ StartIndex;
            hashCode = (hashCode * 397) ^ Length;
            return hashCode;
        }
    }

    public override string ToString() => $"Symbol: {SymbolId}; StartIdx: {StartIndex}; Len: {Length}";
}