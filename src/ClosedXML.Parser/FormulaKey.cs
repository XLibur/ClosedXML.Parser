using System.Runtime.InteropServices;
using JetBrains.Annotations;
using XLibur.Parser.Rolex;

namespace XLibur.Parser;

/// <summary>
/// A cheap way to see that formulas of different cells are one formula, filled down or filled right. The key of a
/// formula is its text with each relative reference replaced by its offset from the cell, so <c>A1+$B$1</c> in
/// <c>C1</c> has the key of <c>A2+$B$1</c> in <c>C2</c>.
/// </summary>
/// <remarks>
/// <para>
/// Formulas with the same key have the same text in <em>R1C1</em>, so the parser accepts all of them or refuses all of
/// them. The parser doesn't read the formula to make a key, so a key doesn't say which. Formulas with different keys
/// can still be the same formula, e.g. when they have different whitespace or differ in case.
/// </para>
/// <para>
/// A key is for comparison in one process. It isn't a text to show or to parse, and another version of the library can
/// write another key.
/// </para>
/// </remarks>
[PublicAPI]
public static class FormulaKey
{
    // A formula that has one of these characters gets no key, so a mark in a key is always a reference.
    private const char CellMark = '\u0001';
    private const char AreaMark = '\u0002';

    private const int CornerLength = 3;

    /// <summary>
    /// The most characters the key of a formula of the <paramref name="formulaLength"/> can have.
    /// </summary>
    /// <param name="formulaLength">Number of characters of the formula.</param>
    public static int GetMaxLength(int formulaLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(formulaLength);

        // The shortest references grow the most: `A:A` takes a mark and two corners.
        return checked(formulaLength * 3);
    }

    /// <summary>
    /// Write the key of a formula in <em>A1</em> form.
    /// </summary>
    /// <param name="formulaA1">Formula text.</param>
    /// <param name="row">Row of the cell with the formula, from 1 to 1048576.</param>
    /// <param name="col">Column of the cell with the formula, from 1 to 16384.</param>
    /// <param name="key">Where the key is written. It must have room for <see cref="GetMaxLength"/> characters.</param>
    /// <param name="length">Number of characters of the key.</param>
    /// <returns>
    /// <c>false</c> if the formula has no key: it has a text no token matches, a control character U+0001 or U+0002,
    /// a cell called as a function (<c>A1(5)</c>), or a name before a cell that reads like columns (<c>r:A3</c>).
    /// </returns>
    /// <exception cref="ArgumentException">The <paramref name="key"/> is too short.</exception>
    public static bool TryWriteA1(ReadOnlySpan<char> formulaA1, int row, int col, Span<char> key, out int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(row, RowCol.MinRow);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(row, RowCol.MaxRow);
        ArgumentOutOfRangeException.ThrowIfLessThan(col, RowCol.MinCol);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(col, RowCol.MaxCol);

        if (key.Length < GetMaxLength(formulaA1.Length))
            throw new ArgumentException("The key doesn't have room for the longest key of the formula.", nameof(key));

        length = 0;
        if (formulaA1.IndexOfAny(CellMark, AreaMark) >= 0)
            return false;

        // The parser doesn't read the whitespace at the end either, but a conversion keeps it.
        var tokens = RolexLexer.RentTokens(formulaA1.TrimEnd(), TokenParser.A1Style.Dfa);
        try
        {
            return TryWrite(formulaA1, CollectionsMarshal.AsSpan(tokens), row, col, key, out length);
        }
        finally
        {
            RolexLexer.ReturnTokens(tokens);
        }
    }

    private static bool TryWrite(ReadOnlySpan<char> formula, ReadOnlySpan<Token> tokens, int row, int col, Span<char> key, out int length)
    {
        length = 0;
        if (tokens[^1].SymbolId == Token.ErrorSymbolId)
            return false;

        var copied = 0;
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            ReferenceArea reference;
            switch (token.SymbolId)
            {
                case Token.A1_CELL:
                    reference = TokenParser.A1Style.ParseReference(formula, token);
                    break;

                case Token.A1_SPAN_REFERENCE:
                    // `r:A3` is lexed as the columns `r:A` and the number 3, but it is a name and the cell A3.
                    if (tokens[i + 1].SymbolId == Token.NUMERICAL_CONSTANT)
                        return false;

                    reference = TokenParser.A1Style.ParseReference(formula, token);
                    break;

                case Token.BANG_REFERENCE:
                    // `!#REF!` has no reference in it.
                    if (!TokenParser.TryParseBangReference(TokenParser.A1Style, formula, token, out reference))
                        continue;

                    break;

                case Token.CELL_FUNCTION_LIST:
                    if (TokenParser.IsFunctionNamedLikeCell(formula, token))
                        continue;

                    return false;

                default:
                    continue;
            }

            // The text between references is the same in each cell. The `!` of a bang reference belongs to it.
            var start = token.SymbolId == Token.BANG_REFERENCE ? token.StartIndex + 1 : token.StartIndex;
            var text = formula.Slice(copied, start - copied);
            text.CopyTo(key.Slice(length));
            length += text.Length;
            copied = token.StartIndex + token.Length;

            key[length++] = reference.HasTwoCorners ? AreaMark : CellMark;
            WriteCorner(reference.First, row, col, key.Slice(length, CornerLength));
            length += CornerLength;
            if (reference.HasTwoCorners)
            {
                WriteCorner(reference.Second, row, col, key.Slice(length, CornerLength));
                length += CornerLength;
            }
        }

        var rest = formula.Slice(copied);
        rest.CopyTo(key.Slice(length));
        length += rest.Length;
        return true;
    }

    /// <summary>
    /// Write one corner: what its axes are and the higher bits of the row, the lower bits of the row, and the column.
    /// </summary>
    private static void WriteCorner(RowCol corner, int anchorRow, int anchorCol, Span<char> key)
    {
        var row = corner.RowType == ReferenceAxisType.Relative ? corner.RowValue - anchorRow : corner.RowValue;
        var column = corner.ColumnType == ReferenceAxisType.Relative ? corner.ColumnValue - anchorCol : corner.ColumnValue;

        // An offset of rows needs 21 bits with its sign, so 5 of them go to the first character.
        key[2] = (char)column;
        key[1] = (char)row;
        key[0] = (char)(((row >> 16) & 0x1F) << 4 | (int)corner.RowType << 2 | (int)corner.ColumnType);
    }
}
