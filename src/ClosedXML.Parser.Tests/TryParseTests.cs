namespace XLibur.Parser.Tests;

/// <summary>
/// The <c>Try</c> methods report a refused formula as a result. They say the same thing as the exception of the
/// method they are the pair of.
/// </summary>
public class TryParseTests
{
    private static readonly FormulaModifier Identity = new();

    /// <summary>
    /// One formula or more for each reason the parser refuses a formula.
    /// </summary>
    public static TheoryData<string> RefusedFormulas => new()
    {
        "",
        " ",
        "1+",
        "1+\"abc",
        "1+#NOTANERROR",
        "1+2)",
        "(1",
        "(A1",
        "1+Sheet1!",
        "Sheet1:Sheet2!name",
        "[1]!1",
        "[1]Sheet1!",
        "!TRUE",
        "Sheet1!'item'",
        "Table1[[#Data], ]",
        "[[#Data], ]",
        "[1]Table1[[#Data], ]",
        "R1[Column]",
        "'a?b'!A1",
        "'a?b:c'!A1",
        "SUM(1",
        "SUM(1,",
        "SUM(1 2)",
        "SUM(MAX(1,MIN(2,",
        "{1,2;3}",
        "{1,-}",
        "{+A1}",
        "{A1}",
        "{1",
        "{1;2;",
        "A1:",
        "A1,",
        "@",
        "-",
    };

    [Theory]
    [MemberData(nameof(RefusedFormulas))]
    public void Refusal_says_what_the_exception_says(string formula)
    {
        AssertSameRefusal(
            () => FormulaParser<object, object, object?>.CellFormulaA1(formula, null, NoOpFactory.Instance),
            FormulaParser<object, object, object?>.TryCellFormulaA1(formula, null, NoOpFactory.Instance, out var a1Node, out var error), a1Node, error);
        AssertSameRefusal(
            () => FormulaParser<object, object, object?>.CellFormulaR1C1(formula, null, NoOpFactory.Instance),
            FormulaParser<object, object, object?>.TryCellFormulaR1C1(formula, null, NoOpFactory.Instance, out var r1C1Node, out error), r1C1Node, error);
        AssertSameRefusal(
            () => FormulaConverter.ToR1C1(formula, 1, 1),
            FormulaConverter.TryToR1C1(formula, 1, 1, out var text, out error), text, error);
        AssertSameRefusal(
            () => FormulaConverter.ToA1(formula, 1, 1),
            FormulaConverter.TryToA1(formula, 1, 1, out text, out error), text, error);
        AssertSameRefusal(
            () => FormulaConverter.ModifyA1(formula, "Sheet1", 1, 1, Identity),
            FormulaConverter.TryModifyA1(formula, "Sheet1", 1, 1, Identity, out text, out error), text, error);
        AssertSameRefusal(
            () => FormulaConverter.ModifyR1C1(formula, "Sheet1", 1, 1, Identity),
            FormulaConverter.TryModifyR1C1(formula, "Sheet1", 1, 1, Identity, out text, out error), text, error);
    }

    [Fact]
    public void Formula_that_parses_gives_the_result_and_no_error()
    {
        Assert.True(FormulaParser<object, object, object?>.TryCellFormulaA1("SUM(A1,2)", null, NoOpFactory.Instance, out var node, out var error));
        Assert.Same(NoOpFactory.Node, node);
        Assert.Equal(default, error);

        Assert.True(FormulaConverter.TryToR1C1("SUM($A$1,2)", 1, 1, out var r1C1, out error));
        Assert.Equal("SUM(R1C1,2)", r1C1);
        Assert.Equal(default, error);

        Assert.True(FormulaConverter.TryToA1("SUM(R1C1,2)", 1, 1, out var a1, out _));
        Assert.Equal("SUM($A$1,2)", a1);

        Assert.True(FormulaConverter.TryModifyA1("SUM(A1,2)", "Sheet1", 1, 1, Identity, out var modified, out _));
        Assert.Equal("SUM(A1,2)", modified);

        Assert.True(FormulaConverter.TryModifyR1C1("SUM(RC,2)", "Sheet1", 1, 1, Identity, out modified, out _));
        Assert.Equal("SUM(RC,2)", modified);
    }

    /// <summary>
    /// The parser unwinds through every rule it is in once a formula is refused, so a rule that read on instead of
    /// returning would run without an end or descend until the stack runs out.
    /// </summary>
    [Theory]
    [InlineData("(")]
    [InlineData("-")]
    [InlineData("@")]
    [InlineData("SUM(")]
    [InlineData("SUM(1,")]
    [InlineData("(A1,")]
    public void Formula_that_nests_too_deep_is_refused(string opening)
    {
        var formula = string.Concat(Enumerable.Repeat(opening, 5_000)) + "1";

        Assert.False(FormulaConverter.TryToR1C1(formula, 1, 1, out _, out var error));
        Assert.Contains("nests deeper", error.Message);
    }

    /// <summary>
    /// The factory sees the parts before the error, and nothing that the parser makes up while it gives up.
    /// </summary>
    [Fact]
    public void Factory_is_not_called_after_the_error()
    {
        var factory = new CountingFactory();

        Assert.False(FormulaParser<object, object, object?>.TryCellFormulaA1("SUM(1,MAX(2,3 4", null, factory, out _, out _));

        Assert.Equal([1d, 2d, 3d], factory.Numbers);
        Assert.Equal(0, factory.Functions);
    }

    [Fact]
    public void Exception_of_the_factory_reaches_the_caller()
    {
        Assert.Throws<NotSupportedException>(
            () => FormulaParser<object, object, object?>.TryCellFormulaA1("1+", null, new ThrowingFactory(), out _, out _));
    }

    [Fact]
    public void Fault_in_the_call_is_an_exception()
    {
        Assert.Throws<ArgumentNullException>(() => FormulaConverter.TryToR1C1(null!, 1, 1, out _, out _));
        Assert.Throws<ArgumentNullException>(() => FormulaConverter.TryModifyA1("A1", "Sheet1", 1, 1, null!, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => FormulaConverter.TryToR1C1("A1", 0, 1, out _, out _));
    }

    [Fact]
    public void Refusal_leaves_nothing_for_the_next_formula()
    {
        Assert.False(FormulaConverter.TryToR1C1("SUM(1,MAX(2,", 1, 1, out _, out _));

        Assert.True(FormulaConverter.TryToR1C1("SUM($A$1,2)", 1, 1, out var converted, out _));
        Assert.Equal("SUM(R1C1,2)", converted);
    }

    private static void AssertSameRefusal(Action throwing, bool parsed, object? result, ParsingError error)
    {
        var exception = Assert.Throws<ParsingException>(throwing);

        Assert.False(parsed);
        Assert.Null(result);
        Assert.Equal(exception.Message, error.Message);
        Assert.Equal(exception.Position, error.Position);
    }

    private sealed class CountingFactory : NoOpFactory
    {
        public List<double> Numbers { get; } = [];

        public int Functions { get; private set; }

        public override object NumberNode(object? context, SymbolRange range, double value)
        {
            Numbers.Add(value);
            return Node;
        }

        public override object Function(object? context, SymbolRange range, ReadOnlySpan<char> functionName, IReadOnlyList<object> arguments)
        {
            Functions++;
            return Node;
        }
    }

    private sealed class ThrowingFactory : NoOpFactory
    {
        public override object NumberNode(object? context, SymbolRange range, double value) => throw new NotSupportedException();
    }
}
