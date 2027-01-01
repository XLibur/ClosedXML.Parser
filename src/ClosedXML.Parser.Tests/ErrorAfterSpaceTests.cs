using XLibur.Parser.Rolex;

namespace XLibur.Parser.Tests;

/// <summary>
/// The <c>#</c> of an error value after a space is no spill operator. The verdicts are those of Excel 16 for a formula
/// stored in a file: it doesn't let a user type most of the intersections, but it writes them when it deletes the
/// cells of the right operand.
/// </summary>
public class ErrorAfterSpaceTests
{
    public static TheoryData<string, string> Accepted => new()
    {
        { "COUNT(#REF! #REF!)", "COUNT(#REF! #REF!)" },
        { "SUM(A1:B2 #REF!)", "SUM(R1C1:R2C2 #REF!)" },
        { "SUM(A1:B2 #ref!)", "SUM(R1C1:R2C2 #ref!)" },
        { "SUM(#REF!  #REF!)", "SUM(#REF!  #REF!)" },
        { "SUM(#REF! #REF! #REF!)", "SUM(#REF! #REF! #REF!)" },
        { "SUM((A1:B2) #REF!)", "SUM((R1C1:R2C2) #REF!)" },
        { "SUM(A1# #REF!)", "SUM(R1C1# #REF!)" },
        { "SUM(Nm #REF!)", "SUM(Nm #REF!)" },
        { "SUM(A1 #REF!:#REF!)", "SUM(R1C1 #REF!:#REF!)" },
        { "SUM(#REF!:#REF! #REF!)", "SUM(#REF!:#REF! #REF!)" },
        { "SUM(#REF!,#REF! #REF!)", "SUM(#REF!,#REF! #REF!)" },
        { "A1 #REF!", "R1C1 #REF!" },
    };

    /// <summary>
    /// The grammar of the ANTLR parser has no space at the start of a formula and no intersection after the structured
    /// reference of a named table, so it refuses <c> A1</c> and <c>Tab[a] B2</c> too.
    /// </summary>
    public static TheoryData<string> AcceptedByTheLibraryOnly => new()
    {
        "SUM(Tab[a] #REF!)",
        " #REF!",
        " #N/A",
        "  #REF!+1",
        " #DIV/0!",
    };

    public static TheoryData<string> Refused => new()
    {
        "A1 #N/A",
        "SUM(A1:B2 #NULL!)",
        "#REF! #N/A",
        "#N/A #N/A",
        "#N/A #REF!",
    };

    [Theory]
    [MemberData(nameof(Accepted))]
    public void Error_after_a_space_is_an_operand(string a1, string r1c1)
    {
        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(a1, new Ctx(), new F());
        FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1(r1c1, new Ctx(), new F());

        AssertFormula.CstParsed(a1);
        Assert.Equal(node, CstTree.Parse(a1));
    }

    [Theory]
    [MemberData(nameof(AcceptedByTheLibraryOnly))]
    public void Error_after_a_space_the_grammar_does_not_cover_is_an_operand(string formula)
    {
        FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
        FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaR1C1(formula, new Ctx(), new F());
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void Only_a_reference_error_is_an_operand_of_the_intersection(string formula)
    {
        AssertFormula.CstNotParsed(formula);
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
    }

    [Fact]
    public void Space_before_a_reference_error_is_the_intersection_operator()
    {
        var expectedNode =
            new BinaryNode(
                BinaryOperation.Intersection,
                new ReferenceNode(new ReferenceArea(1, 1, A1)),
                new ValueNode("Error", "#REF!"));
        AssertFormula.SingleNodeParsed("A1 #REF!", expectedNode);
    }

    /// <summary>
    /// The space is a token of its own only when a whole error value follows it. Otherwise, the <c>#</c> is the spill
    /// operator and has the whitespace around it, as before.
    /// </summary>
    [Theory]
    [InlineData("A1 #REF!", new[] { Token.A1_CELL, Token.SPACE, Token.REF_CONSTANT })]
    [InlineData("A1 \n #N/A", new[] { Token.A1_CELL, Token.SPACE, Token.NONREF_ERRORS })]
    [InlineData("A1 #", new[] { Token.A1_CELL, Token.SPILL })]
    [InlineData("A1 # B2", new[] { Token.A1_CELL, Token.SPILL, Token.A1_CELL })]
    [InlineData("A1 # #REF!", new[] { Token.A1_CELL, Token.SPILL, Token.REF_CONSTANT })]
    [InlineData("A1 #REF", new[] { Token.A1_CELL, Token.SPILL, Token.NAME })]
    [InlineData("A1\n#REF!", new[] { Token.A1_CELL, Token.SPILL, Token.SINGLE_SHEET_PREFIX })]
    public void Space_is_its_own_token_only_before_a_whole_error(string formula, int[] expected)
    {
        var tokens = RolexLexer.GetTokensA1(formula.AsSpan());

        Assert.Equal(expected, tokens.Where(t => t.SymbolId != Token.EofSymbolId).Select(t => t.SymbolId));
        Assert.Equal(AssertFormula.GetAntlrTokens(formula), tokens);
    }

    [Fact]
    public void Formula_with_deleted_operands_can_be_modified_again()
    {
        const string formula = "SUM(#REF! #REF!,A1 #REF!, B2)";

        Assert.Equal("SUM(#REF! #REF!,R[-1]C[-1] #REF!, RC)", FormulaConverter.ToR1C1(formula, 2, 2));
    }
}
