namespace XLibur.Parser.Tests;

public class ConstantParsingTests
{
    [Theory]
    [InlineData("1")]
    [InlineData("10.5")]
    [InlineData("10.5E5")]
    [InlineData(".1E-4")]
    public void Number_is_parsed(string formula)
    {
        AssertFormula.CstParsed(formula);
    }

    /// <summary>
    /// A number with digits only takes a path of its own, up to the 15 digits a double always holds exactly.
    /// </summary>
    [Theory]
    [InlineData("0", 0d)]
    [InlineData("7", 7d)]
    [InlineData("0042", 42d)]
    [InlineData("1048576", 1048576d)]
    [InlineData("999999999999999", 999999999999999d)]
    [InlineData("000000000000000123", 123d)]
    [InlineData("1000000000000001", 1000000000000001d)]
    [InlineData("9007199254740993", 9007199254740992d)]
    [InlineData("123456789012345678901234567890", 123456789012345678901234567890d)]
    [InlineData("10.5", 10.5d)]
    [InlineData(".5", 0.5d)]
    [InlineData("1E3", 1000d)]
    [InlineData("1E-3", 0.001d)]
    public void Number_has_the_value_it_is_written_with(string number, double expected)
    {
        Assert.Equal(expected, Parse(number));

        var factory = new NumberFactory();
        FormulaParser<object, object, object?>.CellFormulaA1("{" + number + ",-" + number + "}", null, factory);
        Assert.Equal(new[] { expected, -expected }, factory.ArrayNumbers);
    }

    private static object Parse(string formula) =>
        FormulaParser<object, object, object?>.CellFormulaA1(formula, null, new NumberFactory());

    private sealed class NumberFactory : NoOpFactory
    {
        public List<double> ArrayNumbers { get; } = new();

        public override object NumberNode(object? context, SymbolRange range, double value) => value;

        public override object NumberValue(object? context, SymbolRange range, double value)
        {
            ArrayNumbers.Add(value);
            return Node;
        }
    }

    [Theory]
    [InlineData("#REF!")]
    [InlineData("#VALUE!")]
    public void Error_is_parsed(string formula)
    {
        AssertFormula.CstParsed(formula);
    }
}
