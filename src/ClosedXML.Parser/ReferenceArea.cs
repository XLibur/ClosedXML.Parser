using System.Text;

namespace XLibur.Parser;

/// <summary>
/// Due to frequency of an area in formulas, the grammar has a token that represents
/// an area in a sheet. This is the DTO from parser to engine. Two corners make an area
/// for A1 notation, but not for R1C1 (has several edge cases).
/// </summary>
public readonly record struct ReferenceArea
{
    /// <summary>
    /// First reference. First in terms of position in formula, not position
    /// in sheet.
    /// </summary>
    public RowCol First { get; }

    /// <summary>
    /// Second reference. Second in terms of position in formula, not position
    /// in sheet. If area was specified using only one cell, the value is
    /// same as <see cref="First"/>.
    /// </summary>
    public RowCol Second { get; }

    /// <summary>
    /// Semantic style of reference.
    /// </summary>
    public ReferenceStyle Style => First.Style;

    /// <summary>
    /// Does the reference have two corners, i.e. was it written with a colon? It tells <c>A1:A1</c> from <c>A1</c>,
    /// which have the same <see cref="First"/> and <see cref="Second"/>. A row or a column span of
    /// <em>A1</em> always has two (<c>A:A</c>), and one of <em>R1C1</em> can have one (<c>C1</c>).
    /// </summary>
    /// <remarks>
    /// Two references that differ only in this are equal, because they refer to the same cells.
    /// </remarks>
    public bool HasTwoCorners { get; }

    /// <summary>
    /// Is area a row span (e.g. <c>$5:7</c> in A1 or <c>R[7]</c>, <c>R7:R[9]</c>)?
    /// </summary>
    internal bool IsRowSpan => First.IsRow && Second.IsRow;

    /// <summary>
    /// Is area a col span (e.g. <c>$C:Z</c> in A1 or <c>C[7]</c>, <c>C7:C[9]</c>)?
    /// </summary>
    internal bool IsColSpan => First.IsColumn && Second.IsColumn;

    /// <summary>
    /// Create a reference symbol using the two <see cref="RowCol"/> (e.g.
    /// <c>A1:B2</c>) or two columns (e.g. <c>A:D</c>) or two rows (e.g.
    /// <c>7:8</c>).
    /// </summary>
    public ReferenceArea(RowCol first, RowCol second)
    {
        if (first.IsA1 ^ second.IsA1)
            throw new ArgumentException("Both RowCol must use same semantic.");

        First = first;
        Second = second;
        HasTwoCorners = true;
    }

    /// <summary>
    /// Create an area for a single reference.
    /// </summary>
    public ReferenceArea(RowCol rowCol)
    {
        First = rowCol;
        Second = rowCol;
    }

    private ReferenceArea(RowCol first, RowCol second, bool hasTwoCorners)
    {
        First = first;
        Second = second;
        HasTwoCorners = hasTwoCorners;
    }

    /// <summary>
    /// Create a new area from a single <see cref="RowCol"/>.
    /// </summary>
    /// <param name="rowType">Row axis type of a reference.</param>
    /// <param name="rowPosition">Row position.</param>
    /// <param name="columnType">Column axis type of a reference.</param>
    /// <param name="columnPosition">Column position.</param>
    /// <param name="style">Semantic of the reference.</param>
    /// <exception cref="ArgumentException">Both axes are <see cref="ReferenceAxisType.None"/>, or a
    /// <see cref="ReferenceAxisType.None"/> axis carries a value other than zero.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An axis is outside a sheet. See the remarks of
    /// the <see cref="RowCol(ReferenceAxisType,int,ReferenceAxisType,int,ReferenceStyle)"/>
    /// constructor this one builds on for the bounds.</exception>
    public ReferenceArea(ReferenceAxisType rowType, int rowPosition, ReferenceAxisType columnType,
        int columnPosition, ReferenceStyle style)
        : this(new RowCol(rowType, rowPosition, columnType, columnPosition, style))
    {
    }

    /// <summary>
    /// Create a new area from a single row/column intersection.
    /// </summary>
    /// <param name="rowPosition"><see cref="ReferenceAxisType.Relative"/> row.</param>
    /// <param name="columnPosition"><see cref="ReferenceAxisType.Relative"/> column.</param>
    /// <param name="style">Semantic of the reference.</param>
    internal ReferenceArea(int rowPosition, int columnPosition, ReferenceStyle style)
        : this(new RowCol(ReferenceAxisType.Relative, rowPosition, ReferenceAxisType.Relative, columnPosition, style))
    {
    }

    /// <summary>
    /// Do both references have the same corners? <see cref="HasTwoCorners"/> doesn't count.
    /// </summary>
    public bool Equals(ReferenceArea other) => First == other.First && Second == other.Second;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(First, Second);

    /// <summary>
    /// Render area in A1 notation. The content must be a valid content
    /// from A1 token. If both references are same, only one is converted
    /// to display string.
    /// </summary>
    public string GetDisplayStringA1()
    {
        var sb = new StringBuilder();
        AppendA1(sb);
        return sb.ToString();
    }

    /// <summary>
    /// Render area in R1C1 notation. The content must be a valid content
    /// from R1C1 token. If both references are same, only one is converted
    /// to display string.
    /// </summary>
    public string GetDisplayStringR1C1()
    {
        return AppendR1C1(new StringBuilder()).ToString();
    }

    /// <summary>
    /// Convert A1 reference to R1C1.
    /// </summary>
    /// <remarks>Assumes reference is in A1.</remarks>
    internal ReferenceArea ToR1C1(int anchorRow, int anchorCol)
    {
        var first = First.ToR1C1(anchorRow, anchorCol);
        var second = First != Second ? Second.ToR1C1(anchorRow, anchorCol) : first;
        return new ReferenceArea(first, second, HasTwoCorners);
    }

    /// <summary>
    /// Convert R1C1 reference to A1.
    /// </summary>
    /// <remarks>Assumes reference is in R1C1.</remarks>
    internal ReferenceArea? ToA1OrError(int anchorRow, int anchorCol)
    {
        var first = First.ToA1OrError(anchorRow, anchorCol);
        if (first is null)
            return null;

        var second = First != Second ? Second.ToA1OrError(anchorRow, anchorCol) : first;
        if (second is null)
            return null;

        return new ReferenceArea(first.Value, second.Value, HasTwoCorners);
    }

    internal StringBuilder Append(StringBuilder sb)
    {
        return Style == A1 ? AppendA1(sb) : AppendR1C1(sb);
    }

    /// <summary>
    /// Get reference in A1 notation.
    /// </summary>
    /// <remarks>Assumes reference is in A1.</remarks>
    internal StringBuilder AppendA1(StringBuilder sb)
    {
        // In A1, column and row span must have both parts specified.
        if (First == Second && !IsColSpan && !IsRowSpan)
            return First.AppendA1(sb);

        First.AppendA1(sb);
        sb.Append(':');
        Second.AppendA1(sb);
        return sb;
    }

    /// <summary>
    /// Get reference in R1C1 notation.
    /// </summary>
    /// <remarks>Assumes reference is in R1C1.</remarks>
    internal StringBuilder AppendR1C1(StringBuilder sb)
    {
        First.AppendR1C1(sb);

        if (First != Second)
        {
            sb.Append(':');
            Second.AppendR1C1(sb);
        }

        return sb;
    }
}
