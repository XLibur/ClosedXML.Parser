namespace XLibur.Parser.Tests.Rules;

public class PrefixAtomExpressionRuleTests
{
    [Theory]
    [InlineData("++1", UnaryOperation.Plus)]
    [InlineData("--1", UnaryOperation.Minus)]
    [InlineData("@@1", UnaryOperation.ImplicitIntersection)]
    public void Multiple_unary_operators(string formula, UnaryOperation op)
    {
        var expectedNode = new UnaryNode(op)
        {
            Children = new AstNode[]
            {
                new UnaryNode(op)
                {
                    Children = new AstNode[]
                    {
                        new ValueNode(1.0)
                    }
                }
            }
        };

        AssertFormula.SingleNodeParsed(formula, expectedNode);
        AssertFormula.CstParsed(formula);
    }

    /// <summary>
    /// Excel 16 takes <c>@</c> before any operand, not only before a reference: <c>=@SEQUENCE(2)</c> is 1,
    /// <c>=@{1,2}</c> is 1 and <c>=@-{5,6}</c> is -5. A file stores each as <c>_xlfn.SINGLE(...)</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(OperandsOfImplicitIntersection))]
    public void Implicit_intersection_can_precede_any_operand(string formula, AstNode operand)
    {
        AssertFormula.SingleNodeParsed(formula, new UnaryNode(UnaryOperation.ImplicitIntersection, operand));
        AssertFormula.CstParsed(formula);
    }

    public static TheoryData<string, AstNode> OperandsOfImplicitIntersection => new()
    {
        { "@SEQUENCE(2)", new FunctionNode("SEQUENCE") { Children = new AstNode[] { new ValueNode(2.0) } } },
        { "@_xlfn.SEQUENCE(2)", new FunctionNode("_xlfn.SEQUENCE") { Children = new AstNode[] { new ValueNode(2.0) } } },
        { "@{1,2}", new ArrayNode(1, 2, new ScalarValue[] { new("Number", 1.0), new("Number", 2.0) }) },
        { "@1", new ValueNode(1.0) },
        { "@\"x\"", new ValueNode("Text", "x") },
        { "@-1", new UnaryNode(UnaryOperation.Minus, new ValueNode(1.0)) },
        { "@(1+2)", new BinaryNode(BinaryOperation.Addition) { Children = new AstNode[] { new ValueNode(1.0), new ValueNode(2.0) } } },
        {
            "@LAMBDA(x,x)(3)",
            new ExpressionCallNode
            {
                Children = new AstNode[]
                {
                    new FunctionNode("LAMBDA") { Children = new AstNode[] { new NameNode("x"), new NameNode("x") } },
                    new ValueNode(3.0)
                }
            }
        },
    };

    [Fact]
    public void Implicit_intersection_binds_tighter_than_binary_operators()
    {
        var expectedNode = new BinaryNode(BinaryOperation.Addition)
        {
            Children = new AstNode[]
            {
                new UnaryNode(UnaryOperation.ImplicitIntersection,
                    new FunctionNode("SEQUENCE") { Children = new AstNode[] { new ValueNode(2.0) } }),
                new ValueNode(1.0)
            }
        };
        AssertFormula.SingleNodeParsed("@SEQUENCE(2)+1", expectedNode);
        AssertFormula.CstParsed("@SEQUENCE(2)+1");
    }

    [Fact]
    public void Implicit_intersection_of_a_function_can_be_an_argument()
    {
        var expectedNode = new FunctionNode("SUM")
        {
            Children = new AstNode[]
            {
                new UnaryNode(UnaryOperation.ImplicitIntersection,
                    new FunctionNode("SEQUENCE") { Children = new AstNode[] { new ValueNode(3.0) } }),
                new ValueNode(1.0)
            }
        };
        AssertFormula.SingleNodeParsed("SUM(@SEQUENCE(3), 1)", expectedNode);
        AssertFormula.CstParsed("SUM(@SEQUENCE(3), 1)");
    }

    /// <summary>
    /// The implicit intersection of a reference is a reference, so a union can follow it in braces.
    /// </summary>
    [Fact]
    public void Union_can_follow_implicit_intersection_of_reference()
    {
        var expectedNode = new BinaryNode(BinaryOperation.Union)
        {
            Children = new AstNode[]
            {
                new UnaryNode(UnaryOperation.ImplicitIntersection,
                    new ReferenceNode(new ReferenceArea(new RowCol(1, 1, A1), new RowCol(3, 1, A1)))),
                new ReferenceNode(new ReferenceArea(1, 2, A1))
            }
        };
        AssertFormula.SingleNodeParsed("(@A1:A3,B1)", expectedNode);
        AssertFormula.CstParsed("(@A1:A3,B1)");
    }

    /// <summary>
    /// Excel 16 takes <c>=SUM((@-A1,B1))</c> and <c>=SUM((@+A1,B1))</c>, and gives <c>#VALUE!</c> for each.
    /// </summary>
    [Theory]
    [InlineData("(@-A1,B1)", UnaryOperation.Minus)]
    [InlineData("(@+A1,B1)", UnaryOperation.Plus)]
    public void Union_can_follow_implicit_intersection_of_signed_reference(string formula, UnaryOperation sign)
    {
        var expectedNode = new BinaryNode(BinaryOperation.Union)
        {
            Children = new AstNode[]
            {
                new UnaryNode(UnaryOperation.ImplicitIntersection,
                    new UnaryNode(sign, new ReferenceNode(new ReferenceArea(1, 1, A1)))),
                new ReferenceNode(new ReferenceArea(1, 2, A1))
            }
        };
        AssertFormula.SingleNodeParsed(formula, expectedNode);
        AssertFormula.CstParsed(formula);
    }

    /// <summary>The operand of <c>@</c> takes one spill operator, and the grammar allows no second.</summary>
    [Fact]
    public void Implicit_intersection_of_reference_takes_one_spill_operator()
    {
        AssertFormula.CheckParsingErrorContains("@A1##", "the rest `#` wasn't.");
        AssertFormula.CstNotParsed("@A1##");
    }

    [Fact]
    public void Conversion_keeps_implicit_intersection_of_a_function()
    {
        Assert.Equal("@SEQUENCE(RC[1])", FormulaConverter.ToR1C1("@SEQUENCE(B1)", 1, 1));
        Assert.Equal("SUM(@SEQUENCE(B1))", FormulaConverter.ToA1("SUM(@SEQUENCE(RC[1]))", 1, 1));
    }
}
