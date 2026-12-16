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
    /// Each formula as Excel 16 groups it. Excel took each one through <c>Range.Formula2</c>, and the comment is the
    /// formula it saved in the file, where <c>_xlfn.SINGLE(...)</c> holds the operand of each <c>@</c>. The
    /// implicit intersection is a reference even when its operand is none, so a union can follow it and it can be
    /// the operand of a reference operator. A sign after <c>@</c> takes a union outside of an argument list.
    /// </summary>
    [Theory]
    [InlineData("(@1,B1)", "(@[1],B1)")] // (SINGLE(1),B1)
    [InlineData("(@SEQUENCE(2),B1)", "(@[SEQUENCE(2)],B1)")] // (SINGLE(SEQUENCE(2)),B1)
    [InlineData("(@{1,2},A1)", "(@[{1,2}],A1)")] // (SINGLE({1,2}),A1)
    [InlineData("(@\"x\",B1)", "(@[x],B1)")] // (SINGLE("x"),B1)
    [InlineData("(@(1),B1)", "(@[1],B1)")] // (SINGLE((1)),B1)
    [InlineData("(@A1,B1)", "(@[A1],B1)")] // (SINGLE(A1),B1)
    [InlineData("(@(A1),B1)", "(@[A1],B1)")] // (SINGLE((A1)),B1)
    [InlineData("(@A1:A3,B1)", "(@[A1:A3],B1)")] // (SINGLE(A1:A3),B1)
    [InlineData("(@A1#,B1)", "(@[[A1]#],B1)")] // (SINGLE(ANCHORARRAY(A1)),B1)
    [InlineData("(@INDEX(A1:A3,1),B1)", "(@[INDEX(A1:A3;1)],B1)")] // (SINGLE(INDEX(A1:A3,1)),B1)
    [InlineData("@A1,B1", "(@[A1],B1)")] // SINGLE(A1),B1
    [InlineData("@(A1),B1", "(@[A1],B1)")] // SINGLE((A1)),B1
    [InlineData("@1,B1", "(@[1],B1)")] // SINGLE(1),B1
    [InlineData("@SEQUENCE(2),B1", "(@[SEQUENCE(2)],B1)")] // SINGLE(SEQUENCE(2)),B1
    [InlineData("@INDEX(A1:A3,1),B1", "(@[INDEX(A1:A3;1)],B1)")] // SINGLE(INDEX(A1:A3,1)),B1
    [InlineData("@A1,B1 C1", "(@[A1],(B1 C1))")] // SINGLE(A1),B1 C1
    [InlineData("(@1,B1 C1)", "(@[1],(B1 C1))")] // (SINGLE(1),B1 C1)
    [InlineData("(@1,@2)", "(@[1],@[2])")] // (SINGLE(1),SINGLE(2))
    [InlineData("(@1,B1,@2)", "((@[1],B1),@[2])")] // (SINGLE(1),B1,SINGLE(2))
    [InlineData("(A1,@1)", "(A1,@[1])")] // (A1,SINGLE(1))
    [InlineData("(A1,@B1)", "(A1,@[B1])")] // (A1,SINGLE(B1))
    [InlineData("(A1,@SEQUENCE(2))", "(A1,@[SEQUENCE(2)])")] // (A1,SINGLE(SEQUENCE(2)))
    [InlineData("(B1,@A1 A2)", "(B1,@[(A1 A2)])")] // (B1,SINGLE(A1 A2))
    [InlineData("@(A1,B1)", "@[(A1,B1)]")] // SINGLE((A1,B1))
    [InlineData("@(@1,B1)", "@[(@[1],B1)]")] // SINGLE((SINGLE(1),B1))
    [InlineData("@A1 B1", "@[(A1 B1)]")] // SINGLE(A1 B1)
    [InlineData("@A1:A3 B1", "@[(A1:A3 B1)]")] // SINGLE(A1:A3 B1)
    [InlineData("@A1:B2 C3:D4", "@[(A1:B2 C3:D4)]")] // A1:B2 C3:D4, a whole formula keeps no SINGLE
    [InlineData("@A1:B3 @A1:A3", "@[(A1:B3 @[A1:A3])]")] // SINGLE(A1:B3 SINGLE(A1:A3))
    [InlineData("@(A1) B1", "@[(A1 B1)]")] // SINGLE((A1) B1)
    [InlineData("@(A1:B3) A1:A3", "@[(A1:B3 A1:A3)]")] // (A1:B3) A1:A3, a whole formula keeps no SINGLE
    [InlineData("@(@1) A1", "@[(@[1] A1)]")] // SINGLE((SINGLE(1)) A1)
    [InlineData("@INDEX(A1:A3,1):A3", "@[(INDEX(A1:A3;1):A3)]")] // INDEX(A1:A3,1):A3, a whole formula keeps no SINGLE
    [InlineData("@IF(TRUE,A1:A3) B1", "@[(IF(True;A1:A3) B1)]")] // SINGLE(IF(TRUE,A1:A3) B1)
    [InlineData("(@1) C1", "(@[1] C1)")] // (SINGLE(1)) C1
    [InlineData("(@A1) B1", "(@[A1] B1)")] // (SINGLE(A1)) B1
    [InlineData("(@SEQUENCE(2)) B1", "(@[SEQUENCE(2)] B1)")] // (SINGLE(SEQUENCE(2))) B1
    [InlineData("(@1):B1", "(@[1]:B1)")] // (SINGLE(1)):B1
    [InlineData("(@(1)):B1", "(@[1]:B1)")] // (SINGLE((1))):B1
    [InlineData("(@1,B1):C1", "((@[1],B1):C1)")] // (SINGLE(1),B1):C1
    [InlineData("(@1,B1) C1", "((@[1],B1) C1)")] // (SINGLE(1),B1) C1
    [InlineData("A1 @1", "(A1 @[1])")] // A1 SINGLE(1)
    [InlineData("A1 @SEQUENCE(2)", "(A1 @[SEQUENCE(2)])")] // A1 SINGLE(SEQUENCE(2))
    [InlineData("A1 @@B1", "(A1 @[@[B1]])")] // A1 SINGLE(SINGLE(B1))
    [InlineData("A1:@1", "(A1:@[1])")] // A1:SINGLE(1)
    [InlineData("A1:@(1)", "(A1:@[1])")] // A1:SINGLE((1))
    [InlineData("A1:@@1", "(A1:@[@[1]])")] // A1:SINGLE(SINGLE(1))
    [InlineData("A1:@SEQUENCE(2)", "(A1:@[SEQUENCE(2)])")] // A1:SINGLE(SEQUENCE(2))
    [InlineData("A1:@A2", "(A1:@[A2])")] // A1:SINGLE(A2)
    [InlineData("A1:@A2:B1", "(A1:@[A2:B1])")] // A1:SINGLE(A1:B2)
    [InlineData("A1:@A2 B1", "(A1:@[(A2 B1)])")] // A1:SINGLE(A2 B1)
    [InlineData("A1:A2:@A3", "(A1:A2:@[A3])")] // A1:A2:SINGLE(A3)
    [InlineData("A1 B1:@C1", "(A1 (B1:@[C1]))")] // A1 B1:SINGLE(C1)
    [InlineData("A1 B1:@1", "(A1 (B1:@[1]))")] // A1 B1:SINGLE(1)
    [InlineData("(A1 B1):@C1", "((A1 B1):@[C1])")] // (A1 B1):SINGLE(C1)
    [InlineData("A1:@1,B1", "((A1:@[1]),B1)")] // A1:SINGLE(1),B1
    [InlineData("(A1:@1,B1)", "((A1:@[1]),B1)")] // (A1:SINGLE(1),B1)
    [InlineData("SUM(A1:@1)", "SUM((A1:@[1]))")] // SUM(A1:SINGLE(1))
    [InlineData("(@-A1,B1)", "@[-[(A1,B1)]]")] // (SINGLE(-A1,B1))
    [InlineData("(@+A1,B1)", "@[+[(A1,B1)]]")] // (SINGLE(+A1,B1))
    [InlineData("(@-(A1),B1)", "@[-[(A1,B1)]]")] // (SINGLE(-(A1),B1))
    [InlineData("(@(-A1),B1)", "(@[-[A1]],B1)")] // (SINGLE((-A1)),B1)
    [InlineData("(@-1,B1)", "(@[-[1]],B1)")] // (SINGLE(-1),B1)
    [InlineData("@-A1,B1", "@[-[(A1,B1)]]")] // SINGLE(-A1,B1)
    [InlineData("@-A1:A3,B1", "@[-[(A1:A3,B1)]]")] // SINGLE(-A1:A3,B1)
    [InlineData("@-A1 B1", "@[-[(A1 B1)]]")] // SINGLE(-A1 B1)
    [InlineData("(A1,@-B1)", "(A1,@[-[B1]])")] // (A1,SINGLE(-B1))
    [InlineData("(A1,@-B1,C1)", "(A1,@[-[(B1,C1)]])")] // (A1,SINGLE(-B1,C1))
    [InlineData("(A1,@-B1 C1)", "(A1,@[-[(B1 C1)]])")] // (A1,SINGLE(-B1 C1))
    [InlineData("(A1,@-1,C1)", "((A1,@[-[1]]),C1)")] // (A1,SINGLE(-1),C1)
    [InlineData("(A1,@@-B1,C1)", "(A1,@[@[-[(B1,C1)]]])")] // (A1,SINGLE(SINGLE(-B1,C1)))
    [InlineData("A1:@-A2", "(A1:@[-[A2]])")] // A1:SINGLE(-A2)
    [InlineData("A1:@-A2,B1", "(A1:@[-[(A2,B1)]])")] // A1:SINGLE(-A2,B1)
    [InlineData("A1:@-A2:B1", "(A1:@[-[A2:B1]])")] // A1:SINGLE(-A1:B2)
    [InlineData("A1 @-A2,B1", "(A1 @[-[(A2,B1)]])")] // A1 SINGLE(-A2,B1)
    [InlineData("-@A1,B1", "-[(@[A1],B1)]")] // -SINGLE(A1),B1
    [InlineData("-@A1:A3", "-[@[A1:A3]]")] // -A1:A3, a whole formula keeps no SINGLE
    [InlineData("(-@A1,B1)", "-[(@[A1],B1)]")] // (-SINGLE(A1),B1)
    [InlineData("(-@1,B1)", "-[(@[1],B1)]")] // (-SINGLE(1),B1)
    [InlineData("+@1,B1", "+[(@[1],B1)]")] // +SINGLE(1),B1
    [InlineData("@@1,B1", "(@[@[1]],B1)")] // SINGLE(SINGLE(1)),B1
    [InlineData("(@@1,B1)", "(@[@[1]],B1)")] // (SINGLE(SINGLE(1)),B1)
    [InlineData("SUM(@A1,B1)", "SUM(@[A1];B1)")] // SUM(SINGLE(A1),B1)
    [InlineData("SUM(@(A1),B1)", "SUM(@[A1];B1)")] // SUM(SINGLE((A1)),B1)
    [InlineData("SUM(@-A1,B1)", "SUM(@[-[A1]];B1)")] // SUM(SINGLE(-A1),B1)
    [InlineData("SUM(-@A1,B1)", "SUM(-[@[A1]];B1)")] // SUM(-SINGLE(A1),B1)
    [InlineData("SUM(@-A1:A3)", "SUM(@[-[A1:A3]])")] // SUM(SINGLE(-A1:A3))
    [InlineData("SUM(@-(A1,B1))", "SUM(@[-[(A1,B1)]])")] // SUM(SINGLE(-(A1,B1)))
    [InlineData("SUM(A1:@-A2,B1)", "SUM((A1:@[-[A2]]);B1)")] // SUM(A1:SINGLE(-A2),B1)
    [InlineData("SUM((@1,B1))", "SUM((@[1],B1))")] // SUM((SINGLE(1),B1))
    [InlineData("SUM((@A1,B1))", "SUM((@[A1],B1))")] // SUM((SINGLE(A1),B1))
    [InlineData("SUM((@-A1,B1))", "SUM(@[-[(A1,B1)]])")] // SUM((SINGLE(-A1,B1)))
    [InlineData("SUM(@A1:B3 A1:A3)", "SUM(@[(A1:B3 A1:A3)])")] // SUM(SINGLE(A1:B3 A1:A3))
    [InlineData("SUM(@(A1) B1)", "SUM(@[(A1 B1)])")] // SUM(SINGLE((A1) B1))
    [InlineData("@1%", "[@[1]]%")] // SINGLE(1)%
    [InlineData("@A1:A3%", "[@[A1:A3]]%")] // A1:A3%, a whole formula keeps no SINGLE
    [InlineData("@A1:A3+1", "(@[A1:A3]+1)")] // A1:A3+1, a whole formula keeps no SINGLE
    [InlineData("@1&\"x\"", "(@[1]&x)")] // SINGLE(1)&"x"
    [InlineData("(@1,B1)&\"x\"", "((@[1],B1)&x)")] // (SINGLE(1),B1)&"x"
    [InlineData("(@1)(2)", "call[@[1];2]")] // (SINGLE(1))(2)
    [InlineData("(@{1,2})(1)", "call[@[{1,2}];1]")] // (SINGLE({1,2}))(1)
    [InlineData("(@LAMBDA(x,x))(1)", "call[@[LAMBDA(x;x)];1]")] // (SINGLE(LAMBDA(_xlpm.x,_xlpm.x)))(1)
    [InlineData("@LAMBDA(x,x)(1)", "@[call[LAMBDA(x;x);1]]")] // LAMBDA(_xlpm.x,_xlpm.x)(1), a whole formula keeps no SINGLE
    [InlineData("(A1)(2)", "call[A1;2]")] // (A1)(2)
    [InlineData("(A1:A3)(1)", "call[A1:A3;1]")] // (A1:A3)(1)
    public void Both_parsers_group_implicit_intersection_as_excel(string formula, string grouping)
    {
        AssertFormula.SameTreeInBothParsers(formula, grouping);
    }

    /// <summary>
    /// Excel 16 refuses each formula through <c>Range.Formula2</c>. When no reference starts the operand of
    /// <c>@</c>, a range or an intersection can't follow it, and after the range operator, it ends the intersection.
    /// A union needs a reference or an implicit intersection on each side.
    /// </summary>
    [Theory]
    [InlineData("(@1,2)")]
    [InlineData("(@1,B1,2)")]
    [InlineData("(1,B1)")]
    [InlineData("(SEQUENCE(2),B1)")]
    [InlineData("(-1,B1)")]
    [InlineData("(A1,1)")]
    [InlineData("(A1,-B1)")]
    [InlineData("(A1+1,B1)")]
    [InlineData("(@A1+1,B1)")]
    [InlineData("(@1%,B1)")]
    [InlineData("@(1,B1)")]
    [InlineData("@1:A1")]
    [InlineData("@SEQUENCE(2):A1")]
    [InlineData("SUM(@1:A1)")]
    [InlineData("@1 A1")]
    [InlineData("@(1) A1")]
    [InlineData("@SEQUENCE(2) A1")]
    [InlineData("A1:@1:B1")]
    [InlineData("A1 @1 B1")]
    [InlineData("A1:@1 B1")]
    [InlineData("A1:@(1) B1")]
    [InlineData("A1:@SEQUENCE(2) B1")]
    [InlineData("(A1:@1 B1)")]
    [InlineData("SUM(A1:@1 B1)")]
    [InlineData("(A1,@1:B1)")]
    [InlineData("(A1,@1 B1)")]
    [InlineData("(B1,@1 A2)")]
    public void Both_parsers_refuse_what_excel_refuses(string formula)
    {
        AssertFormula.NotParsedByEitherParser(formula);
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
