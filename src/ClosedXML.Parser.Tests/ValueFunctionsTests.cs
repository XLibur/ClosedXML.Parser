using System.Text.RegularExpressions;

namespace XLibur.Parser.Tests;

public class ValueFunctionsTests
{
    [Fact]
    public void Table_holds_the_built_in_functions_of_the_lexer_grammar_that_return_no_reference()
    {
        // ValueFunctions.Names is a compiled copy of the commented out function lists of the lexer grammar. Nothing
        // rebuilds it, so on a mismatch the message holds the table to paste over it.
        var grammar = File.ReadAllText("Grammars/FormulaLexer.g4");
        var lists = Regex.Match(grammar, @"/\*\s*FUNCTION_LIST(.*?)\*/", RegexOptions.Singleline).Groups[1].Value;
        var expected = Regex.Matches(lists, @"'([A-Z0-9.]+)'")
            .Select(match => match.Groups[1].Value)
            .Where(name => AssertFormula.GetAntlrTokens(name + "(")[0].SymbolId != Token.REF_FUNCTION_LIST)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var table = string.Join(Environment.NewLine, expected.Select(name => $"        \"{name}\","));
        Assert.True(expected.SequenceEqual(ValueFunctions.Names), $"Replace ValueFunctions.Names with:{Environment.NewLine}{table}");
    }

    [Theory]
    [InlineData("SUM")]
    [InlineData("sum")]
    [InlineData("LOG10")]
    [InlineData("_xlfn.XMATCH")]
    [InlineData("_XLFN.xmatch")]
    [InlineData("_xlfn._xlws.FILTER")]
    [InlineData("_xlfn.FORECAST.ETS.STAT")]
    public void A_built_in_function_that_returns_a_value_is_in_the_table(string name)
    {
        Assert.True(ValueFunctions.Contains(name.AsSpan()));
    }

    [Theory]
    [InlineData("foo")]
    [InlineData("myLam")]
    [InlineData("_xludf.SUM")]
    [InlineData("_xlfn.FOO")]
    [InlineData("_xlws.FILTER")]
    [InlineData("INDEX")]
    [InlineData("XLOOKUP")]
    [InlineData("")]
    public void Any_other_function_is_not(string name)
    {
        Assert.False(ValueFunctions.Contains(name.AsSpan()));
    }

    [Fact]
    public void Answers_stay_right_when_names_share_and_evict_cache_slots()
    {
        var namesAndNearMisses = ValueFunctions.Names.SelectMany(name => new[] { name, name.ToLowerInvariant(), name + "X" }).ToList();
        var expected = namesAndNearMisses.Select(name => ValueFunctions.Names.Contains(name.ToUpperInvariant())).ToList();

        var askedFirst = namesAndNearMisses.Select(name => ValueFunctions.Contains(name.AsSpan())).ToList();
        var askedAgain = namesAndNearMisses.Select(name => ValueFunctions.Contains(name.AsSpan())).ToList();

        Assert.Equal(expected, askedFirst);
        Assert.Equal(expected, askedAgain);
    }

    [Theory]
    [InlineData("SUM", true)]
    [InlineData("sum", true)]
    [InlineData("_xlfn.XMATCH", true)]
    [InlineData("foo", false)]
    [InlineData("XLOOKUP", false)]
    public void A_name_asked_twice_in_a_row_gets_its_answer_from_the_cache(string name, bool isValueFunction)
    {
        Assert.Equal(isValueFunction, ValueFunctions.Contains(name.AsSpan()));
        Assert.Equal(isValueFunction, ValueFunctions.Contains(name.AsSpan()));
    }
}
