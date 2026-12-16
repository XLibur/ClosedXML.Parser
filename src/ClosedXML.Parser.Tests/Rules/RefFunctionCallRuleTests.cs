namespace XLibur.Parser.Tests.Rules;

public class RefFunctionCallRuleTests
{
    [Fact]
    public void Ref_functions_are_recognized()
    {
        var expected = new FunctionNode("IF") { Children = new AstNode[] { new ValueNode("Logical", true) } };
        AssertFormula.SingleNodeParsed("IF(TRUE)", expected);
    }

    [Fact]
    public void Ref_functions_can_have_whitespaces_around_braces()
    {
        var expected = new FunctionNode("CHOOSE") { Children = new AstNode[] { new ValueNode("Logical", true), new ValueNode("Number", 5.0) } };
        AssertFormula.SingleNodeParsed("CHOOSE(  TRUE, 5  )", expected);
    }

    /// <summary>
    /// A function that can return a reference can be an operand of a reference operator. Excel 16 stores a future
    /// function with the <c>_xlfn.</c> prefix and <c>A1#</c> as <c>_xlfn.ANCHORARRAY(A1)</c>.
    /// </summary>
    [Theory]
    [InlineData("SUM(XLOOKUP(1,A1:A3,B1:B3):XLOOKUP(3,A1:A3,B1:B3))", "SUM((XLOOKUP(1;A1:A3;B1:B3):XLOOKUP(3;A1:A3;B1:B3)))")]
    [InlineData("SUM(TAKE(A1:B3,1):DROP(A1:B3,2,1))", "SUM((TAKE(A1:B3;1):DROP(A1:B3;2;1)))")]
    [InlineData("SUM(XLOOKUP(2,A1:A3,A1:B3) B1:B3)", "SUM((XLOOKUP(2;A1:A3;A1:B3) B1:B3))")]
    [InlineData("SUM(_xlfn.XLOOKUP(1,A1:A3,B1:B3):_xlfn.XLOOKUP(3,A1:A3,B1:B3))", "SUM((_xlfn.XLOOKUP(1;A1:A3;B1:B3):_xlfn.XLOOKUP(3;A1:A3;B1:B3)))")]
    [InlineData("_xlfn.ANCHORARRAY(A1) _xlfn.SINGLE(B1)", "(_xlfn.ANCHORARRAY(A1) _xlfn.SINGLE(B1))")]
    [InlineData("(ifs(TRUE,A1),switch(1,1,A1),trimrange(A1),let(x,A1,x),lambda(x,x),reduce(0,A1,lambda(a,x,x)),single(A1))",
        "(((((((IFS(TRUE;A1),SWITCH(1;1;A1)),TRIMRANGE(A1)),LET(x;A1;x)),LAMBDA(x;x)),REDUCE(0;A1;LAMBDA(a;x;x))),SINGLE(A1)))")]
    public void Function_that_can_return_a_reference_is_a_reference_operand(string formula, string grouping)
    {
        AssertFormula.SameTreeInBothParsers(formula, grouping);
    }

    /// <summary>
    /// Excel 16 refuses a function that returns no reference as an operand of a reference operator, e.g.
    /// <c>FILTER(A1:A3,A1:A3>1):B3</c> and <c>(SEQUENCE(1),B3)</c>.
    /// </summary>
    [Theory]
    [InlineData("FILTER(A1:A3,A1:A3>1):B3")]
    [InlineData("A1:CHOOSECOLS(A1:B3,1)")]
    [InlineData("IFERROR(A1,A2) B1:B3")]
    [InlineData("(SEQUENCE(1),B3)")]
    [InlineData("ANCHORARRAY(A1):B3")]
    public void Function_that_returns_no_reference_is_no_reference_operand(string formula)
    {
        AssertFormula.NotParsedByEitherParser(formula);
    }
}