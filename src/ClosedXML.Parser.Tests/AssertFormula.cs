using Antlr4.Runtime;
using Antlr4.Runtime.Atn;

namespace XLibur.Parser.Tests;

internal static class AssertFormula
{
    /// <summary>
    /// Assert that a formula is parsed into a single childless node.
    /// </summary>
    public static void SingleNodeParsed<TNode>(string formula, TNode expectedNode)
        where TNode : AstNode
    {
        var node = (TNode)FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
        Assert.Equal(expectedNode, node);
    }

    /// <summary>
    /// Assert that the recursive descent parser groups the operators of the formula as expected, and that the ANTLR
    /// parser accepts the formula and builds the same tree. In the grouping, a binary operator and its operands are in
    /// round braces, e.g. <c>(A1,B1)</c>, and the operand of a unary operator is in square braces, e.g. <c>@[A1]</c>.
    /// </summary>
    public static void SameTreeInBothParsers(string formula, string expectedGrouping)
    {
        var node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
        Assert.Equal(expectedGrouping, Grouping(node));
        CstParsed(formula);
        var cstNode = CstTree.Parse(formula);
        Assert.Equal(expectedGrouping, Grouping(cstNode));
        Assert.Equal(node, cstNode);
    }

    /// <summary>
    /// Assert that both parsers refuse the formula.
    /// </summary>
    public static void NotParsedByEitherParser(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
        CstNotParsed(formula);
    }

    private static string Grouping(AstNode node) => node switch
    {
        UnaryNode { Operation: UnaryOperation.Percent } unary => $"[{Grouping(unary.Children[0])}]%",
        UnaryNode { Operation: UnaryOperation.SpillRange } unary => $"[{Grouping(unary.Children[0])}]#",
        UnaryNode { Operation: UnaryOperation.ImplicitIntersection } unary => $"@[{Grouping(unary.Children[0])}]",
        UnaryNode unary => $"{unary.GetDisplayString(A1)}[{Grouping(unary.Children[0])}]",
        BinaryNode binary => $"({Grouping(binary.Children[0])}{BinarySymbol(binary)}{Grouping(binary.Children[1])})",
        ExpressionCallNode call => $"call[{string.Join(";", call.Children.Select(Grouping))}]",
        FunctionNode function => $"{function.GetDisplayString(A1)}({string.Join(";", function.Children.Select(Grouping))})",
        _ => node.GetDisplayString(A1),
    };

    private static string BinarySymbol(BinaryNode node) => node.Operation switch
    {
        BinaryOperation.Union => ",",
        BinaryOperation.Intersection => " ",
        BinaryOperation.Range => ":",
        _ => node.GetDisplayString(A1),
    };

    public static void CheckParses(string formula)
    {
        FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
    }

    public static void CheckParsingErrorContains(string formula, string errorSubstring)
    {
        var ex = Assert.Throws<ParsingException>(() => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F()));
        Assert.True(ex.Message.Contains(errorSubstring), $"Error message '{ex.Message}' doesn't contain '{errorSubstring}'.");
    }

    /// <summary>
    /// Assert that text is recognized as a single token of a token type.
    /// </summary>
    /// <param name="tokenText">Text that should contain a single token.</param>
    /// <param name="tokenType">Expected token type, from <see cref="FormulaLexer"/> const .</param>
    public static void AssertTokenType(string tokenText, int tokenType)
    {
        var commonTokenStream = new CommonTokenStream(new FormulaLexer(new AntlrInputStream(tokenText)));
        commonTokenStream.Fill();
        Assert.Equal(2, commonTokenStream.Size);
        Assert.Equal(tokenType, commonTokenStream.Get(0).Type);
        Assert.Equal(FormulaLexer.Eof, commonTokenStream.Get(1).Type);
    }

    /// <summary>
    /// Assert that ANTLR lexer and parser accept the formula.
    /// </summary>
    /// <remarks>
    /// The parser recovers from an error in a nested rule without an exception in the top rule, so the error has
    /// to be caught by a listener.
    /// </remarks>
    public static void CstParsed(string formula)
    {
        var inputStream = new AntlrInputStream(formula);
        var lexer = new FormulaLexer(inputStream);
        var listener = new LexerErrorListener();
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(listener);
        var commonTokenStream = new CommonTokenStream(lexer);
        var parser = new FormulaParser(commonTokenStream, TextWriter.Null, TextWriter.Null)
        {
            Interpreter = { PredictionMode = PredictionMode.SLL }
        };
        var parserListener = new ParserErrorListener();
        parser.RemoveErrorListeners();
        parser.AddErrorListener(parserListener);

        var res = parser.formula();

        Assert.True(listener.ErrorStartIndex is null, $"{formula}  {listener.ErrorStartIndex}");
        Assert.True(res.exception is null, $"{formula} {res.exception}");
        Assert.False(parserListener.HasError, $"ANTLR parser recovered from an error in {formula}.");
    }

    /// <summary>
    /// Assert that ANTLR lexer accepts the formula, but ANTLR parser rejects it.
    /// </summary>
    /// <remarks>
    /// <see cref="CstParsed"/> can't be negated for this, because it also fails when the lexer rejects the formula.
    /// </remarks>
    public static void CstNotParsed(string formula)
    {
        var lexer = new FormulaLexer(new AntlrInputStream(formula));
        var lexerListener = new LexerErrorListener();
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(lexerListener);
        var parser = new FormulaParser(new CommonTokenStream(lexer), TextWriter.Null, TextWriter.Null)
        {
            Interpreter = { PredictionMode = PredictionMode.SLL }
        };
        var parserListener = new ParserErrorListener();
        parser.RemoveErrorListeners();
        parser.AddErrorListener(parserListener);

        parser.formula();

        Assert.True(lexerListener.ErrorStartIndex is null, $"{formula} has a lexer error at {lexerListener.ErrorStartIndex}, the parser isn't what rejects it.");
        Assert.True(parserListener.HasError, $"ANTLR parser accepted {formula}.");
    }

    /// <summary>
    /// Get tokens from ANTLR lexer. If there is an error in the <paramref name="formula"/>, insert error token.
    /// </summary>
    public static IReadOnlyList<Token> GetAntlrTokens(string formula)
    {
        var lexer = new FormulaLexer(new CodePointCharStream(formula), TextWriter.Null, TextWriter.Null);
        var listener = new LexerErrorListener();
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(listener);
        var tokens = lexer.GetAllTokens().Select(x => new Token(x.Type, x.StartIndex, x.StopIndex - x.StartIndex + 1)).ToList();
        if (listener.ErrorStartIndex is not null)
        {
            // Lexer tries to recover. That is good in most cases, but in our case, it's not very
            // compatible with Rolex lexer. Remove the tokens after recovery.
            var errorStartIndex = listener.ErrorStartIndex.Value;
            var tokensWithError = tokens
                .Where(t => t.StartIndex < errorStartIndex)
                .Append(new Token(Token.ErrorSymbolId, errorStartIndex, 0)).ToList();
            return tokensWithError;
        }

        tokens.Add(Token.EofSymbol(formula.Length));
        return tokens;
    }

    private class LexerErrorListener : IAntlrErrorListener<int>
    {
        internal int? ErrorStartIndex { get; private set; }

        public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e)
        {
            // Params don't provide access to the stream char index property directly, so pass it through 
            ErrorStartIndex ??= ((Lexer)recognizer).TokenStartCharIndex;
        }
    }

    private class ParserErrorListener : IAntlrErrorListener<IToken>
    {
        internal bool HasError { get; private set; }

        public void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e)
        {
            HasError = true;
        }
    }
}