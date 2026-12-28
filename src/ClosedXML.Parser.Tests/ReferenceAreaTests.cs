using static XLibur.Parser.ReferenceAxisType;

namespace XLibur.Parser.Tests;

public class ReferenceAreaTests
{
    [Theory]
    [InlineData("A1", false)]
    [InlineData("$A$1", false)]
    [InlineData("A1:A1", true)]
    [InlineData("A1:B2", true)]
    [InlineData("A:A", true)]
    [InlineData("$1:1", true)]
    [InlineData("Sheet1!A1", false)]
    [InlineData("Sheet1!A1:A1", true)]
    [InlineData("'a b:c'!A1", false)]
    [InlineData("'a b:c'!A1:A1", true)]
    [InlineData("!A1", false)]
    [InlineData("!A1:A1", true)]
    public void Reference_of_a_formula_in_A1_says_if_it_was_written_with_two_corners(string formula, bool expected)
    {
        var factory = new AreaFactory();
        FormulaParser<object, object, object?>.CellFormulaA1(formula, null, factory);

        Assert.Equal(expected, factory.Area.HasTwoCorners);
    }

    [Theory]
    [InlineData("R1C1", false)]
    [InlineData("RC", false)]
    [InlineData("C1", false)]
    [InlineData("R[1]", false)]
    [InlineData("C1:C1", true)]
    [InlineData("R1C1:R1C1", true)]
    [InlineData("[1]Sheet1!R1C1", false)]
    [InlineData("[1]Sheet1!R1C1:R1C1", true)]
    [InlineData("[1]a:b!C1", false)]
    public void Reference_of_a_formula_in_R1C1_says_if_it_was_written_with_two_corners(string formula, bool expected)
    {
        var factory = new AreaFactory();
        FormulaParser<object, object, object?>.CellFormulaR1C1(formula, null, factory);

        Assert.Equal(expected, factory.Area.HasTwoCorners);
    }

    [Fact]
    public void References_to_the_same_cells_are_equal_however_they_are_written()
    {
        var cell = new RowCol(Relative, 1, Relative, 1, A1);
        var single = new ReferenceArea(cell);
        var twoCorners = new ReferenceArea(cell, cell);

        Assert.False(single.HasTwoCorners);
        Assert.True(twoCorners.HasTwoCorners);
        Assert.Equal(single, twoCorners);
        Assert.Equal(single.GetHashCode(), twoCorners.GetHashCode());
    }

    [Theory]
    [MemberData(nameof(DisplayStringA1))]
    public void DisplayStringA1_displays_reference_in_A1_style(ReferenceArea reference, string expectedString)
    {
        Assert.Equal(expectedString, reference.GetDisplayStringA1());
        Assert.Equal(reference, ReferenceParser.ParseA1(expectedString));
    }

    [Theory]
    [MemberData(nameof(DisplayStringR1C1))]
    public void DisplayStringR1C1_displays_reference_in_R1C1_style(ReferenceArea reference, string expectedString)
    {
        Assert.Equal(expectedString, reference.GetDisplayStringR1C1());
        Assert.Equal(reference, References.ReadCorners(TokenParser.R1C1Style, expectedString));
    }

    public static IEnumerable<object[]> DisplayStringA1
    {
        get
        {
            // When both corners are same, only one is rendered.
            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 1, Relative, 1, A1), new RowCol(Relative, 1, Relative, 1, A1)),
                "A1"
            };

            // When both corners are same, only one is rendered.
            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 1, Relative, 1, A1), new RowCol(Relative, 5, Relative, 3, A1)),
                "A1:C5"
            };

            // Row span
            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 6, None, 0, A1), new RowCol(Relative, 6, None, 0, A1)),
                "6:6"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 6, None, 0, A1), new RowCol(Relative, 8, None, 0, A1)),
                "6:8"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 65, None, 0, A1), new RowCol(Absolute, 745, None, 0, A1)),
                "$65:$745"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 79, None, 0, A1), new RowCol(Absolute, 999, None, 0, A1)),
                "79:$999"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 79, None, 0, A1), new RowCol(Relative, 999, None, 0, A1)),
                "$79:999"
            };

            // Col span
            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 5, A1), new RowCol(None, 0, Relative, 5, A1)),
                "E:E"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 2, A1), new RowCol(None, 0, Relative, 4, A1)),
                "B:D"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Absolute, 27, A1), new RowCol(None, 0, Absolute, 53, A1)),
                "$AA:$BA"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 96, A1), new RowCol(None, 0, Absolute, 6663, A1)),
                "CR:$IVG"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Absolute, 96, A1), new RowCol(None, 0, Relative, 6663, A1)),
                "$CR:IVG"
            };
        }
    }

    public static IEnumerable<object[]> DisplayStringR1C1
    {
        get
        {
            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 7, Absolute, 1, R1C1), new RowCol(Absolute, 7, Absolute, 1, R1C1)),
                "R7C1"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 7, Absolute, 1, R1C1), new RowCol(Relative, 0, None, 0, R1C1)),
                "R7C1:R"
            };

            // Row span
            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 6, None, 0, R1C1), new RowCol(Relative, 6, None, 0, R1C1)),
                "R[6]"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 6, None, 0, R1C1), new RowCol(Relative, 8, None, 0, R1C1)),
                "R[6]:R[8]"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 65, None, 0, R1C1), new RowCol(Absolute, 745, None, 0, R1C1)),
                "R65:R745"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Relative, 79, None, 0, R1C1), new RowCol(Absolute, 999, None, 0, R1C1)),
                "R[79]:R999"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(Absolute, 79, None, 0, R1C1), new RowCol(Relative, 999, None, 0, R1C1)),
                "R79:R[999]"
            };

            // Col span
            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 2, R1C1), new RowCol(None, 0, Relative, 2, R1C1)),
                "C[2]"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 2, R1C1), new RowCol(None, 0, Relative, 4, R1C1)),
                "C[2]:C[4]"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Absolute, 27, R1C1), new RowCol(None, 0, Absolute, 53, R1C1)),
                "C27:C53"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Relative, 96, R1C1), new RowCol(None, 0, Absolute, 663, R1C1)),
                "C[96]:C663"
            };

            yield return new object[]
            {
                new ReferenceArea(new RowCol(None, 0, Absolute, 96, R1C1), new RowCol(None, 0, Relative, 663, R1C1)),
                "C96:C[663]"
            };
        }
    }

    private sealed class AreaFactory : NoOpFactory, IAstFactory<object, object, object?>
    {
        public ReferenceArea Area { get; private set; }

        public new object Reference(object? context, SymbolRange range, ReferenceArea reference) => Keep(reference);

        public new object SheetReference(object? context, SymbolRange range, string sheet, ReferenceArea reference) => Keep(reference);

        public new object BangReference(object? context, SymbolRange range, ReferenceArea reference) => Keep(reference);

        public new object Reference3D(object? context, SymbolRange range, string firstSheet, string lastSheet, ReferenceArea reference) => Keep(reference);

        public new object ExternalSheetReference(object? context, SymbolRange range, int workbookIndex, string sheet, ReferenceArea reference) => Keep(reference);

        public new object ExternalReference3D(object? context, SymbolRange range, int workbookIndex, string firstSheet, string lastSheet, ReferenceArea reference) => Keep(reference);

        private object Keep(ReferenceArea reference)
        {
            Area = reference;
            return Node;
        }
    }
}
