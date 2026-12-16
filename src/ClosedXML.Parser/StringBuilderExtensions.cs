using System.Globalization;
using System.Text;

namespace XLibur.Parser;

/// <summary>
/// Extension methods for building formulas.
/// </summary>
internal static class StringBuilderExtensions
{
    /// <summary>Length of <c>int.MinValue</c> (<c>-2147483648</c>), the longest <see cref="int"/> text.</summary>
    private const int MaxInt32Length = 11;

    /// <summary>
    /// Append an <see cref="int"/> formatted with the invariant culture.
    /// </summary>
    /// <remarks>
    /// A formula is a machine format, not a display one. <see cref="StringBuilder.Append(int)"/>
    /// formats with <see cref="CultureInfo.CurrentCulture"/>, so under a culture whose
    /// <see cref="NumberFormatInfo.NegativeSign"/> is the Unicode MINUS SIGN U+2212 (sv-SE,
    /// fi-FI, nb-NO, ...) a negative R1C1 offset would be written as <c>RC[−1]</c>. The
    /// readers only accept the ASCII hyphen-minus, so such output can't be parsed back.
    /// </remarks>
    public static StringBuilder AppendInvariant(this StringBuilder sb, int value)
    {
        Span<char> buffer = stackalloc char[MaxInt32Length];
        return value.TryFormat(buffer, out var length, default, CultureInfo.InvariantCulture)
            ? sb.Append(buffer.Slice(0, length))
            : sb.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Append a <see cref="SheetPrefix"/>, which decides the quotes it needs.
    /// </summary>
    public static StringBuilder AppendPrefix(this StringBuilder sb, SheetPrefix prefix)
    {
        return prefix.Append(sb);
    }

    public static StringBuilder AppendEscapedSheetName(this StringBuilder sb, string sheetName)
    {
        var startIndex = sb.Length;
        return sb.Append(sheetName).Replace("'", "''", startIndex, sheetName.Length);
    }

    /// <summary>
    /// Append an item of a DDE link, enclosed in ticks and with a tick doubled (e.g. <c>'It''s'</c>).
    /// </summary>
    public static StringBuilder AppendDdeItem(this StringBuilder sb, string item)
    {
        sb.Append('\'');
        var startIndex = sb.Length;
        return sb.Append(item).Replace("'", "''", startIndex, item.Length).Append('\'');
    }

    public static StringBuilder AppendReferenceSeparator(this StringBuilder sb)
    {
        return sb.Append('!');
    }

    public static StringBuilder AppendBookIndex(this StringBuilder sb, int bookIndex)
    {
        return sb.Append('[').AppendInvariant(bookIndex).Append(']');
    }

    public static StringBuilder AppendRef(this StringBuilder sb, ReferenceArea? reference)
    {
        return reference is null ? sb.Append("#REF!") : reference.Value.Append(sb);
    }

    public static StringBuilder AppendRef(this StringBuilder sb, RowCol? rowCol)
    {
        if (rowCol is null)
            return sb.Append("#REF!");

        rowCol.Value.Append(sb);
        return sb;
    }
}
