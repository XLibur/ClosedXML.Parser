namespace XLibur.Parser.Tests;

/// <summary>
/// A thread reuses the buffers of a modification for the next one. These tests prove that no text of
/// one modification gets into another.
/// </summary>
public class ModificationReuseTests
{
    /// <summary>
    /// The outer formula has replacements before and after the inner modification runs, so sharing
    /// the buffers would mix the two.
    /// </summary>
    [Fact]
    public void Modifier_can_convert_another_formula_during_a_modification()
    {
        var modifier = new FuncModifier(sheet =>
        {
            Assert.Equal("RC+R[1]C[1]+R[2]C[2]", FormulaConverter.ToR1C1("A1+B2+C3", 1, 1));
            return sheet + "_new";
        });

        var modified = FormulaConverter.ModifyA1("One!A1+SUM(Two!B2,Three!C3)", "Sheet", 1, 1, modifier);

        Assert.Equal("One_new!A1+SUM(Two_new!B2,Three_new!C3)", modified);
    }

    [Fact]
    public void Modification_after_a_failed_one_starts_afresh()
    {
        var modifier = new FuncModifier(static sheet => sheet + "_new");
        Assert.Throws<ParsingException>(() => FormulaConverter.ModifyA1("One!A1+Two!B2+", "Sheet", 1, 1, modifier));

        Assert.Equal("Three_new!C3", FormulaConverter.ModifyA1("Three!C3", "Sheet", 1, 1, modifier));
    }

    [Fact]
    public void Modification_after_one_too_large_to_keep_starts_afresh()
    {
        var modifier = new FuncModifier(static sheet => sheet + "_new");
        var formula = string.Join("+", Enumerable.Repeat("One!A1", 1000));
        var expected = string.Join("+", Enumerable.Repeat("One_new!A1", 1000));

        Assert.Equal(expected, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, modifier));
        Assert.Equal("Two_new!B2", FormulaConverter.ModifyA1("Two!B2", "Sheet", 1, 1, modifier));
    }

    private sealed class FuncModifier(Func<string, string?> modifySheet) : FormulaModifier
    {
        protected override string? ModifySheet(ModContext ctx, string sheetName) => modifySheet(sheetName);
    }
}
