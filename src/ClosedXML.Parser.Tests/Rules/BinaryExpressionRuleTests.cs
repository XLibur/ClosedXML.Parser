namespace XLibur.Parser.Tests.Rules;

/// <summary>
/// Excel's binary operators from the loosest to the tightest: comparison, <c>&amp;</c>, <c>+ -</c>, <c>* /</c>,
/// then <c>^</c>. Every one of them associates to the left, <c>^</c> included. A sign and <c>%</c> bind tighter
/// than all of them.
/// </summary>
public class BinaryExpressionRuleTests
{
    [Theory]
    [InlineData("1+2*3", "(1+(2*3))")]
    [InlineData("1*2+3", "((1*2)+3)")]
    [InlineData("1+2&3*4", "((1+2)&(3*4))")]
    [InlineData("1<2&3", "(1<(2&3))")]
    [InlineData("1&2<3", "((1&2)<3)")]
    [InlineData("1=2+3^4", "(1=(2+(3^4)))")]
    [InlineData("1^2*3-4&5>=6", "(((((1^2)*3)-4)&5)>=6)")]
    [InlineData("1>=2&3-4*5^6", "(1>=(2&(3-(4*(5^6)))))")]
    [InlineData("1+2*3^4-5", "((1+(2*(3^4)))-5)")]
    public void Operators_group_by_precedence(string formula, string grouping)
    {
        AssertFormula.SameTreeInBothParsers(formula, grouping);
    }

    [Theory]
    [InlineData("1-2-3", "((1-2)-3)")]
    [InlineData("8/4/2", "((8/4)/2)")]
    [InlineData("2^3^2", "((2^3)^2)")]
    [InlineData("1&2&3", "((1&2)&3)")]
    [InlineData("1=2=3", "((1=2)=3)")]
    [InlineData("1>=2<>3<=4", "(((1>=2)<>3)<=4)")]
    [InlineData("1+2-3+4", "(((1+2)-3)+4)")]
    public void Operators_of_one_level_associate_to_the_left(string formula, string grouping)
    {
        AssertFormula.SameTreeInBothParsers(formula, grouping);
    }

    [Theory]
    [InlineData("2*50%^2", "(2*([50]%^2))")]
    [InlineData("(1+2)*3", "((1+2)*3)")]
    [InlineData("A1 B1+1", "((A1 B1)+1)")]
    [InlineData("SUM(1+2*3,4^5^6)", "SUM((1+(2*3));((4^5)^6))")]
    public void Tighter_constructs_are_operands(string formula, string grouping)
    {
        AssertFormula.SameTreeInBothParsers(formula, grouping);
    }
}
