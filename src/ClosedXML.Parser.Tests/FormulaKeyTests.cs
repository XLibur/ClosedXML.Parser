namespace XLibur.Parser.Tests;

/// <summary>
/// A <see cref="FormulaKey"/> of two cells is equal only when the cells hold one formula, filled down or right. A key
/// that is equal for two different formulas makes a caller read the wrong cells, so that is what these tests look for.
/// A key that differs for one formula costs the caller a parse.
/// </summary>
public class FormulaKeyTests
{
    [Theory]
    [InlineData("A1+$B$1", "B4+$B$1")]
    [InlineData("SUM(A$1:$C5)*2", "SUM(B$1:$C8)*2")]
    [InlineData("SUM(A:A)", "SUM(B:B)")]
    [InlineData("SUM(1:1,$1:$1)", "SUM(4:4,$1:$1)")]
    [InlineData("'My Sheet'!A1&\"A1\"", "'My Sheet'!B4&\"A1\"")]
    [InlineData("[1]Sheet1:Sheet3!A1", "[1]Sheet1:Sheet3!B4")]
    [InlineData("!A1:B2+!$A1", "!B4:C5+!$A4")]
    [InlineData("LOG10(A1)", "LOG10(B4)")]
    [InlineData("Table1[[#This Row],[A1]]*A1", "Table1[[#This Row],[A1]]*B4")]
    [InlineData("A1  ", "B4  ")]
    [InlineData("a1", "B4")]
    public void Formula_filled_to_another_cell_has_the_same_key(string formula, string filled)
    {
        Assert.Equal(Key(formula, 10, 5), Key(filled, 13, 6));
    }

    [Theory]
    [InlineData("A1", "A2")]
    [InlineData("A1", "$A1")]
    [InlineData("A1", "A1:A1")]
    [InlineData("A1:B2", "A1:B3")]
    [InlineData("A1", "\"A1\"")]
    [InlineData("SUM(A1)", "MAX(A1)")]
    [InlineData("A1+1", "A1+2")]
    [InlineData("Sheet1!A1", "Sheet2!A1")]
    [InlineData("A:A", "1:1")]
    [InlineData("!A1", "A1")]
    public void Different_formulas_in_a_cell_have_different_keys(string formula, string other)
    {
        Assert.NotEqual(Key(formula, 10, 5), Key(other, 10, 5));
    }

    /// <summary>
    /// The same text in another cell is another formula when it has a relative reference.
    /// </summary>
    [Theory]
    [InlineData("A1")]
    [InlineData("$A1:$A$3")]
    [InlineData("1:1")]
    [InlineData("Sheet1!A1")]
    [InlineData("!A1")]
    [InlineData("!A1:B2")]
    public void Same_text_in_another_row_has_a_different_key(string formula)
    {
        Assert.NotEqual(Key(formula, 10, 5), Key(formula, 11, 5));
    }

    [Theory]
    [InlineData("$A$1+Name*Table1[Price]")]
    [InlineData("SUM($A:$B)")]
    public void Same_text_without_a_relative_reference_has_the_same_key(string formula)
    {
        Assert.Equal(Key(formula, 10, 5), Key(formula, 11, 7));
    }

    /// <summary>
    /// The offsets reach the whole sheet, and none of them is taken for another one.
    /// </summary>
    [Fact]
    public void Offsets_of_the_corners_of_a_sheet_differ()
    {
        string[] references = ["A1", "XFD1", "A1048576", "XFD1048576", "A65537", "$A$1048576", "$A1048576", "A$1048576"];
        (int Row, int Col)[] cells = [(1, 1), (1, 16384), (1048576, 1), (1048576, 16384)];
        var formulas = from reference in references from cell in cells select (reference, cell);

        foreach (var same in formulas.GroupBy(x => Key(x.reference, x.cell.Row, x.cell.Col)))
            Assert.Single(same.Select(x => FormulaConverter.ToR1C1(x.reference, x.cell.Row, x.cell.Col)).Distinct());
    }

    [Theory]
    [InlineData("A1(5)")]
    [InlineData("LET(r,1,r:A3)")]
    [InlineData("1+\"abc")]
    [InlineData("\"\u0001\"&A1")]
    [InlineData("\"\u0002\"&A1")]
    public void Formula_without_a_key(string formula)
    {
        Assert.False(FormulaKey.TryWriteA1(formula, 10, 5, new char[FormulaKey.GetMaxLength(formula.Length)], out var length));
        Assert.Equal(0, length);
    }

    /// <summary>
    /// The parser refuses the formula, but the key is made by the lexer alone.
    /// </summary>
    [Fact]
    public void Key_does_not_say_that_the_formula_is_valid()
    {
        Assert.Equal(Key("A1+", 10, 5), Key("A2+", 11, 5));
    }

    /// <summary>
    /// A wrong share of a key would be a wrong value in a workbook, so ask it of real formulas in many cells.
    /// </summary>
    [Fact]
    public void Formulas_of_the_data_set_with_the_same_key_have_the_same_R1C1_text()
    {
        var texts = new Dictionary<string, string>();
        var shared = 0;
        var i = 0;
        foreach (var formula in DataSets.ReadCsv("data/euses/formulas.csv").Take(20_000))
        {
            for (var cell = 0; cell < 3; cell++)
            {
                var row = 200 + i++ % 7;
                var col = 30 + i % 3;
                if (!FormulaConverter.TryToR1C1(formula, row, col, out var r1C1, out _))
                    r1C1 = "refused";

                if (texts.TryAdd(Key(formula, row, col), r1C1))
                    continue;

                shared++;
                Assert.Equal(texts[Key(formula, row, col)], r1C1);
            }
        }

        Assert.True(shared > 1_000, $"Only {shared} keys were found again.");
    }

    [Fact]
    public void Faults_in_the_call_are_argument_errors()
    {
        Assert.Throws<ArgumentException>("key", () => FormulaKey.TryWriteA1("A1", 1, 1, new char[5], out _));
        Assert.Throws<ArgumentOutOfRangeException>("row", () => FormulaKey.TryWriteA1("A1", 0, 1, new char[6], out _));
        Assert.Throws<ArgumentOutOfRangeException>("col", () => FormulaKey.TryWriteA1("A1", 1, 16385, new char[6], out _));
        Assert.Throws<ArgumentOutOfRangeException>("formulaLength", () => FormulaKey.GetMaxLength(-1));
    }

    [Fact]
    public void Writing_a_key_allocates_nothing()
    {
        var key = new char[100];
        FormulaKey.TryWriteA1("SUM(A1:B2)+Sheet1!$C3", 5, 5, key, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1_000; i++)
            FormulaKey.TryWriteA1("SUM(A1:B2)+Sheet1!$C3", 5, 5, key, out _);

        // The first calls after a start can allocate a little in the runtime.
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1_000);
    }

    private static string Key(string formula, int row, int col)
    {
        var key = new char[FormulaKey.GetMaxLength(formula.Length)];
        Assert.True(FormulaKey.TryWriteA1(formula, row, col, key, out var length));
        return new string(key, 0, length);
    }
}
