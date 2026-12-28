using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XLibur.Parser.Rolex;
using JetBrains.Annotations;

namespace XLibur.Parser;

/// <summary>
/// A parser of Excel formulas, with main purpose of creating an abstract syntax tree.
/// </summary>
/// <remarks>
/// An implementation is a recursive descent parser, based on the ANTLR grammar.
/// </remarks>
/// <typeparam name="TScalarValue">Type of a scalar value used across expressions.</typeparam>
/// <typeparam name="TNode">Type of a node used in the AST.</typeparam>
/// <typeparam name="TContext">A context of the parsing. It's passed to every factory method and can contain global info that doesn't belong individual nodes.</typeparam>
[PublicAPI]
public class FormulaParser<TScalarValue, TNode, TContext>
{
    private const string REF_ERROR = "#REF!";

    /// <summary>
    /// The most arguments the buffer can have room for and still be kept for the next parse. One
    /// huge formula shouldn't pin a large array for the life of a thread.
    /// </summary>
    private const int MaxKeptArguments = 256;

    /// <summary>
    /// A parser the thread keeps for its next parse, so a parse doesn't allocate a parser, a token
    /// list and an argument buffer. It is null while a parse is using it, so a factory that parses
    /// another formula while it builds a node gets a parser of its own.
    /// </summary>
    [ThreadStatic]
    private static FormulaParser<TScalarValue, TNode, TContext>? t_parser;

    private readonly List<Token> _tokens = new();

    /// <summary>
    /// The arguments of the function calls being parsed. A call nested in an argument puts its
    /// arguments above those of its caller and takes them off once it is read, so one buffer serves
    /// every call of the formula.
    /// </summary>
    private readonly List<TNode> _args = new();

    private string _input = string.Empty;
    private IAstFactory<TScalarValue, TNode, TContext> _factory = null!;
    private TContext _context = default!;

    /// <summary>
    /// Reads the tokens and the references of the formula, in the style it is written in.
    /// </summary>
    private IReferenceStyle _style = null!;
    private Token _tokenSource;
    private int _tokenIndex;

    // Current lookahead token index
    private int _la;

    /// <summary>
    /// The most levels of nesting a formula can have, e.g. braces within braces or an argument
    /// of an argument. The parser descends by recursion, so a formula nesting deeper than this
    /// runs out the stack, and a <c>StackOverflowException</c> can't be caught: it takes down
    /// the whole process, not just the parse. Excel accepts at most 64 levels of nested
    /// functions, so this leaves room to spare over any formula a workbook can hold.
    /// </summary>
    private const int MaxNestingDepth = 256;

    /// <summary>
    /// How many levels of nesting the parser is inside right now, e.g. braces within braces
    /// or an argument of an argument.
    /// </summary>
    private int _nestingDepth;

    /// <summary>
    /// Why the formula is refused, once the parser knows that it is. See <see cref="Refuse(int, string)"/>.
    /// </summary>
    private ParsingError? _error;

    /// <summary>
    /// The lookahead of a refused formula. No rule takes it, so each one ends as soon as it looks.
    /// </summary>
    private const int RefusedSymbolId = -3;

    private FormulaParser()
    {
    }

    private static TNode Parse(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory, IReferenceStyle style)
    {
        if (!TryParse(formula, context, factory, style, out var node, out var error))
            throw new ParsingException(error.Message, error.Position);

        return node;
    }

    private static bool TryParse(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory,
        IReferenceStyle style, [MaybeNullWhen(false)] out TNode node, out ParsingError error)
    {
        var parser = t_parser ?? new FormulaParser<TScalarValue, TNode, TContext>();
        t_parser = null;
        try
        {
            parser.Start(formula, context, factory, style);
            node = parser.Formula();
            error = parser._error.GetValueOrDefault();
            return parser._error is null;
        }
        finally
        {
            parser.Finish();
            t_parser = parser;
        }
    }

    /// <summary>
    /// Set the parser up to read a formula. Nothing of a parse before it, finished or thrown out of,
    /// is left.
    /// </summary>
    /// <param name="formula">Formula text that will be parsed.</param>
    /// <param name="context">Context that is going to be passed to every method of the <paramref name="factory"/>.</param>
    /// <param name="factory">Factory to create nodes of AST tree.</param>
    /// <param name="style">The reference style of the formula. The DFA table and the reference reader
    /// have to be of the same style, so both come from one adapter instead of deciding the style twice.</param>
    private void Start(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory, IReferenceStyle style)
    {
        // Trim the end, so ref_intersection_expression that tried to parse SPACE as an operator
        // doesn't recognize spaces at the end of formula as operators. The control tokens of
        // the formula have whitespaces around them (unlike params), so the whitespaces should
        // be consumed by control tokens (e.g. ` IF ( A1 ) ` will be split into `IF ( `, `A1` and ` ) `)
        // but to avoid the whitespace at the end, trim it.
        var trimmedFormula = formula.AsSpan().TrimEnd();
        _input = formula;
        _context = context;
        _style = style;
        RolexLexer.GetTokens(trimmedFormula, _style.Dfa, _tokens);
        if (ReferenceEquals(_style, TokenParser.A1Style))
            SplitNameBeforeCell(trimmedFormula);
        _factory = factory;
        _error = null;
        _args.Clear();
        _nestingDepth = 0;
        _tokenIndex = -1;
        Consume();
    }

    /// <summary>
    /// The lexer reads the longest token, so <c>r:A3</c> comes out as the column span <c>r:A</c> and the
    /// number <c>3</c>. A column span needs a column after the colon, never a cell, so when a number
    /// follows straight on, the text can only be a name, a colon and a cell: a <c>LET</c> name or a
    /// <c>LAMBDA</c> parameter that is also a valid column, as an operand of the range operator.
    /// Split the tokens that way.
    /// </summary>
    private void SplitNameBeforeCell(ReadOnlySpan<char> formula)
    {
        var firstSpan = IndexOfColumnSpan();
        if (firstSpan < 0)
            return;

        var splits = 0;
        for (var i = firstSpan; i + 1 < _tokens.Count; i++)
        {
            if (IsNameBeforeCell(formula, i, out _))
                splits++;
        }

        if (splits == 0)
            return;

        // Every split turns two tokens into three. Grow the list once and fill it from the back,
        // so each token moves once, however many splits there are.
        var read = _tokens.Count - 1;
        for (var i = 0; i < splits; i++)
            _tokens.Add(default);

        for (var write = _tokens.Count - 1; read >= 0; read--)
        {
            // The loop meets the number before the span, so look one token back for a split.
            if (read > 0 && write > read && IsNameBeforeCell(formula, read - 1, out var colon))
            {
                var span = _tokens[read - 1];
                var number = _tokens[read];
                _tokens[write - 2] = new Token(Token.NAME, span.StartIndex, colon);
                _tokens[write - 1] = new Token(Token.COLON, span.StartIndex + colon, 1);
                _tokens[write] = new Token(Token.A1_CELL, span.StartIndex + colon + 1, span.Length - colon - 1 + number.Length);
                write -= 3;
                read--;
            }
            else
            {
                _tokens[write--] = _tokens[read];
            }
        }
    }

    private int IndexOfColumnSpan()
    {
        var tokens = CollectionsMarshal.AsSpan(_tokens);
        for (var i = 0; i < tokens.Length; i++)
        {
            if (tokens[i].SymbolId == Token.A1_SPAN_REFERENCE)
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Is the token at <paramref name="index"/> the column span of a name, a colon and a cell, with the
    /// number that completes the cell next to it? Only the original tokens are looked at.
    /// </summary>
    /// <param name="formula">The formula the tokens were read from.</param>
    /// <param name="index">Index of the token in the token list.</param>
    /// <param name="colon">Index of the colon in the text of the span.</param>
    private bool IsNameBeforeCell(ReadOnlySpan<char> formula, int index, out int colon)
    {
        colon = 0;
        var span = _tokens[index];
        var number = _tokens[index + 1];
        if (span.SymbolId != Token.A1_SPAN_REFERENCE ||
            number.SymbolId != Token.NUMERICAL_CONSTANT ||
            number.StartIndex != span.StartIndex + span.Length)
            return false;

        // A sheet prefix owns the span after it (`Sheet1!A:B`), so there is no name to split off.
        if (index > 0 && _tokens[index - 1].SymbolId is Token.SINGLE_SHEET_PREFIX or Token.SHEET_RANGE_PREFIX or Token.BOOK_PREFIX)
            return false;

        var text = formula.Slice(span.StartIndex, span.Length);
        colon = text.IndexOf(':');
        if (!IsLetters(text.Slice(0, colon)) || !IsLetters(text.Slice(colon + 1)))
            return false;

        // The row must be plain digits that the lexer reads as a cell together with the column.
        var cellLength = span.Length - colon - 1 + number.Length;
        var cell = formula.Slice(span.StartIndex + colon + 1, cellLength);
        var (cellSymbol, cellTokenLength) = RolexLexer.GetToken(cell, 0, _style.Dfa);
        return cellSymbol == Token.A1_CELL && cellTokenLength == cellLength;
    }

    private static bool IsLetters(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (!char.IsAsciiLetter(c))
                return false;
        }

        return text.Length > 0;
    }

    /// <summary>
    /// Let go of the formula, so the parser the thread keeps holds on to nothing the caller passed.
    /// </summary>
    private void Finish()
    {
        _input = string.Empty;
        _context = default!;
        _factory = null!;
        _error = null;

        // A parse that throws or is refused leaves the arguments it had read in the buffer.
        _args.Clear();
        if (_args.Capacity > MaxKeptArguments)
            _args.Capacity = 0;

        _tokens.Clear();
        if (_tokens.Capacity > RolexLexer.MaxKeptTokens)
            _tokens.Capacity = 0;
    }

    /// <summary>
    /// Parse a formula using A1 semantic for references. 
    /// </summary>
    /// <param name="formula">Formula text that will be parsed.</param>
    /// <param name="context">Context that is going to be passed to every method of the <paramref name="factory"/>.</param>
    /// <param name="factory">Factory to create nodes of AST tree.</param>
    /// <exception cref="ParsingException">If the formula doesn't satisfy the grammar.</exception>
    public static TNode CellFormulaA1(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory)
    {
        return Parse(formula, context, factory, TokenParser.A1Style);
    }

    /// <summary>
    /// Parse a formula using R1C1 semantic for references. 
    /// </summary>
    /// <param name="formula">Formula text that will be parsed.</param>
    /// <param name="context">Context that is going to be passed to every method of the <paramref name="factory"/>.</param>
    /// <param name="factory">Factory to create nodes of AST tree.</param>
    /// <exception cref="ParsingException">If the formula doesn't satisfy the grammar.</exception>
    public static TNode CellFormulaR1C1(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory)
    {
        return Parse(formula, context, factory, TokenParser.R1C1Style);
    }

    /// <summary>
    /// Parse a formula using A1 semantic for references. A formula that doesn't satisfy the grammar is reported
    /// through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <remarks>
    /// The <paramref name="factory"/> can be called for the parts before the error, as it is by
    /// <see cref="CellFormulaA1"/>. An exception it throws reaches the caller.
    /// </remarks>
    /// <param name="formula">Formula text that will be parsed.</param>
    /// <param name="context">Context that is going to be passed to every method of the <paramref name="factory"/>.</param>
    /// <param name="factory">Factory to create nodes of AST tree.</param>
    /// <param name="node">The node of the whole formula, when it was parsed.</param>
    /// <param name="error">Why the formula was refused, when it was.</param>
    /// <returns><c>true</c> if the formula satisfies the grammar.</returns>
    public static bool TryCellFormulaA1(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory,
        [MaybeNullWhen(false)] out TNode node, out ParsingError error)
    {
        return TryParse(formula, context, factory, TokenParser.A1Style, out node, out error);
    }

    /// <summary>
    /// Parse a formula using R1C1 semantic for references. A formula that doesn't satisfy the grammar is reported
    /// through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <inheritdoc cref="TryCellFormulaA1"/>
    public static bool TryCellFormulaR1C1(string formula, TContext context, IAstFactory<TScalarValue, TNode, TContext> factory,
        [MaybeNullWhen(false)] out TNode node, out ParsingError error)
    {
        return TryParse(formula, context, factory, TokenParser.R1C1Style, out node, out error);
    }

    private TNode Formula()
    {
        if (_tokens[_tokens.Count - 1].SymbolId == Token.ErrorSymbolId)
        {
            var index = _tokens[_tokens.Count - 1].StartIndex;
            return RefuseAsIs(index, $"Unable to determine token for '{_input}' at index {index}.");
        }

        if (_la == Token.SPACE)
            Consume();
        var expression = Expression(false, out _);
        if (_error is null && _la != Token.EofSymbolId)
        {
            var parsedPart = _input.Substring(0, _tokenSource.StartIndex);
            var remainder = _input.Substring(_tokenSource.StartIndex);
            return RefuseAsIs(_tokenSource.StartIndex, $"The formula `{_input}` wasn't parsed correctly. The expression `{parsedPart}` was parsed, but the rest `{remainder}` wasn't.");
        }

        return expression;
    }

    private TNode Expression(bool skipRangeUnion, out bool isPureRef)
    {
        return BinaryExpression(LowestBinaryLevel, skipRangeUnion, out isPureRef);
    }

    /// <summary>
    /// The binary operators of the grammar by precedence, from <c>expression</c> (comparison) down to
    /// <c>pow_expression</c>.
    /// </summary>
    /// <param name="skipRangeUnion">Is the expression in the first level of an argument list?</param>
    /// <param name="isPureRef">Is the expression of the node a reference expression?</param>
    private TNode BinaryExpression(int minLevel, bool skipRangeUnion, out bool isPureRef)
    {
        var start = _tokenSource.StartIndex;
        var leftNode = PercentExpression(skipRangeUnion, out isPureRef);
        while (true)
        {
            var level = BinaryLevel(_la, out var op);
            if (level < minLevel)
                return leftNode;

            Consume();
            isPureRef = false;
            var rightNode = BinaryExpression(level + 1, skipRangeUnion, out _);
            leftNode = _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), op, leftNode, rightNode);
        }
    }

    private const int NotBinaryOperator = 0;

    private const int LowestBinaryLevel = 1;

    private static int BinaryLevel(int symbolId, out BinaryOperation op)
    {
        switch (symbolId)
        {
            case Token.GREATER_OR_EQUAL_THAN: op = BinaryOperation.GreaterOrEqualThan; return 1;
            case Token.LESS_OR_EQUAL_THAN: op = BinaryOperation.LessOrEqualThan; return 1;
            case Token.LESS_THAN: op = BinaryOperation.LessThan; return 1;
            case Token.GREATER_THAN: op = BinaryOperation.GreaterThan; return 1;
            case Token.NOT_EQUAL: op = BinaryOperation.NotEqual; return 1;
            case Token.EQUAL: op = BinaryOperation.Equal; return 1;
            case Token.CONCAT: op = BinaryOperation.Concat; return 2;
            case Token.PLUS: op = BinaryOperation.Addition; return 3;
            case Token.MINUS: op = BinaryOperation.Subtraction; return 3;
            case Token.MULT: op = BinaryOperation.Multiplication; return 4;
            case Token.DIV: op = BinaryOperation.Division; return 4;
            case Token.POW: op = BinaryOperation.Power; return 5;
            default: op = default; return NotBinaryOperator;
        }
    }

    private TNode PercentExpression(bool skipRangeUnion, out bool isPureRef)
    {
        var start = _tokenSource.StartIndex;
        var prefixAtomNode = PrefixAtomExpression(skipRangeUnion, out isPureRef);
        var percentNode = prefixAtomNode;
        while (_la == Token.PERCENT)
        {
            Consume();
            isPureRef = false;
            percentNode = _factory.Unary(_context, new SymbolRange(start, _tokenSource.StartIndex), UnaryOperation.Percent, percentNode);
        }

        return percentNode;
    }

    /// <summary>
    /// Parser for two rules unified into a single method.
    /// <para>
    /// <c>
    /// prefix_atom_expression
    ///     : (PLUS | MINUS) prefix_atom_expression
    ///     | atom_expression
    ///     ;
    /// </c>
    /// 
    /// <c>
    /// arg_prefix_atom_expression
    ///     : (PLUS | MINUS) arg_prefix_atom_expression
    ///     | arg_atom_expression
    ///     ;     
    /// </c>
    /// </para>
    /// </summary>
    /// <param name="skipRangeUnion">Does the method represent <c>prefix_atom_expression</c> (<c>false</c>) or <c>arg_prefix_atom_expression</c> (<c>true</c>)</param>
    /// <param name="isPureRef">Is the expression of the node a reference expression?</param>
    /// <returns></returns>
    private TNode PrefixAtomExpression(bool skipRangeUnion, out bool isPureRef)
    {
        var start = _tokenSource.StartIndex;
        UnaryOperation op;
        switch (_la)
        {
            case Token.PLUS:
                op = UnaryOperation.Plus;
                break;
            case Token.MINUS:
                op = UnaryOperation.Minus;
                break;
            case Token.INTERSECT:
                // ref_expression in the grammar: the implicit intersection can be a reference, so a union can follow it.
                var node = ImplicitIntersection(skipRangeUnion);
                isPureRef = true;
                return skipRangeUnion || _la != Token.COMMA ? node : RefExpression(new ReadAtom(node, start));
            default:
                return AtomExpression(skipRangeUnion, out isPureRef);
        }

        Consume();
        isPureRef = false;
        if (!EnterNesting())
            return default!;

        var neutralAtom = PrefixAtomExpression(skipRangeUnion, out _);
        _nestingDepth--;
        return _factory.Unary(_context, new SymbolRange(start, _tokenSource.StartIndex), op, neutralAtom);
    }

    /// <summary>
    /// <code>
    /// implicit_operand
    ///     : (PLUS | MINUS) (prefix_atom_expression | arg_prefix_atom_expression)
    ///     | INTERSECT implicit_operand
    ///     | ref_intersection_expression
    ///     | constant | expression_call | OPEN_BRACE expression CLOSE_BRACE | function_call
    ///     ;
    /// </code>
    /// The <c>@</c> and its operand. When a reference starts the operand, the operand is the rest of the
    /// intersection. Otherwise it is one atom, e.g. <c>@SEQUENCE(2)</c>, and a range or an intersection can't follow:
    /// Excel refuses <c>@1 A1</c>. A sign after <c>@</c> reads its operand as anywhere else, so <c>@-A1,B1</c> is
    /// <c>@(-(A1,B1))</c> outside of an argument list.
    /// </summary>
    private TNode ImplicitIntersection(bool skipRangeUnion)
    {
        var start = _tokenSource.StartIndex;
        Consume();
        if (!EnterNesting())
            return default!;

        var operand = _la switch
        {
            Token.INTERSECT => ImplicitIntersection(skipRangeUnion),
            Token.PLUS or Token.MINUS => PrefixAtomExpression(skipRangeUnion, out _),
            _ => AtomExpression(true, out _),
        };
        _nestingDepth--;
        return _factory.Unary(_context, new SymbolRange(start, _tokenSource.StartIndex), UnaryOperation.ImplicitIntersection, operand);
    }

    /// <summary>
    /// An atom, followed by the argument lists that call it: <c>LAMBDA(x,x)(3)</c> or <c>(f)(3)</c>. Only
    /// a call of a reference function such as <c>IF</c> or of a user function, or an expression in braces can be called, and the brace of an argument list
    /// must follow it without whitespace, because <c>(A1) (B1)</c> is an intersection.
    /// A call can return a reference, the same as a reference function, so the parser goes on as ref_expression
    /// with it: Excel takes <c>LAMBDA(x,x)(A1):B3</c> and <c>foo(A1):B3</c>.
    /// </summary>
    private TNode AtomExpression(bool skipRangeUnion, out bool isPureRef)
    {
        var start = _tokenSource.StartIndex;
        if (_la == Token.REF_FUNCTION_LIST)
        {
            isPureRef = true;
            return CallAsRefExpression(LocalFunctionCall(), start, skipRangeUnion);
        }

        if (IsUserFunctionCall())
        {
            isPureRef = true;
            return CallAsRefExpression(PrimaryAtomExpression(skipRangeUnion, out _), start, skipRangeUnion);
        }

        var callable = _la == Token.OPEN_BRACE;
        var node = PrimaryAtomExpression(skipRangeUnion, out isPureRef);
        if (!callable || isPureRef || _la != Token.OPEN_BRACE || IsSpaceAfterPreviousToken())
            return node;

        isPureRef = true;
        return CallAsRefExpression(node, start, skipRangeUnion);
    }

    /// <summary>
    /// The calls of the <paramref name="callee"/>, if any follow it, as the first atom of a <c>ref_expression</c>.
    /// </summary>
    /// <remarks>
    /// Not part of <see cref="AtomExpression"/>, which recurses once for each level of braces: its stack frame
    /// would grow by the locals of this one, and a formula within the nesting limit would run the stack out.
    /// </remarks>
    private TNode CallAsRefExpression(TNode callee, int start, bool skipRangeUnion)
    {
        var readAtom = new ReadAtom(CallSuffixes(callee, start), start);
        return skipRangeUnion ? RefImplicitExpression(true, readAtom) : RefExpression(readAtom);
    }

    private TNode CallSuffixes(TNode node, int start)
    {
        while (_la == Token.OPEN_BRACE && !IsSpaceAfterPreviousToken())
        {
            Consume();
            var args = ArgumentList();
            node = _factory.ExpressionCall(_context, new SymbolRange(start, _tokenSource.StartIndex), node, args);
        }

        return node;
    }

    private TNode PrimaryAtomExpression(bool skipRangeUnion, out bool isPureRef)
    {
        switch (_la)
        {
            // Constant
            case Token.NONREF_ERRORS:
            case Token.LOGICAL_CONSTANT:
            case Token.NUMERICAL_CONSTANT:
            case Token.STRING_CONSTANT:
            case Token.OPEN_CURLY:
                isPureRef = false;
                var constantNode = Constant();
                return constantNode;

            // '(' expression ')'
            case Token.OPEN_BRACE:
                {
                    var start = _tokenSource.StartIndex;
                    Consume();
                    if (!EnterNesting())
                    {
                        isPureRef = false;
                        return default!;
                    }

                    var expression = Expression(false, out isPureRef);
                    _nestingDepth--;
                    Match(Token.CLOSE_BRACE);
                    var nestedNode = _factory.Nested(_context, new SymbolRange(start, _tokenSource.StartIndex), expression);

                    // This is the point of an ambiguity. Atom should be a value, but it can
                    // be determined by calling an expression inside the braces or
                    // it can go through ref_expression path that also has an ref_expression
                    // in braces. The second option should be seriously rare, so parser
                    // tracks whether expression is a ref_expression and if it is, we 'backtrack'
                    // through patching to the correct path of the 'ref_expression' below.
                    // Example: '(A1) A1:B2' <- the '(A1)' should be detected as ref_expression
                    // and thus the ' ' intersection operator be valid. Of course, braces can be
                    // very nested '(((A1))) A1:B2' and when we are entering the brace, there is
                    // no way to detect whether it is ref_expression or expression.
                    // An argument list right after the brace makes it a call, as in expression_call: Excel
                    // takes `(A1)(2)` and `(@LAMBDA(x,x))(1)`.
                    if (isPureRef && (_la != Token.OPEN_BRACE || IsSpaceAfterPreviousToken()))
                    {
                        // Incorrect expectation, backtrack to the ref_expression. The node is passed
                        // on with the index it starts at, because the parser has read past it.
                        var readAtom = new ReadAtom(nestedNode, start);
                        if (skipRangeUnion)
                            return RefImplicitExpression(true, readAtom);

                        return RefExpression(readAtom);
                    }

                    isPureRef = false;
                    return nestedNode;
                }

            // function_call
            case Token.CELL_FUNCTION_LIST:
                {
                    isPureRef = false;
                    if (TokenParser.IsFunctionNamedLikeCell(_input.AsSpan(), _tokenSource))
                        return LocalFunctionCall();

                    var start = _tokenSource.StartIndex;
                    var cellReference = _style.ParseCellFunction(_input.AsSpan(), _tokenSource);
                    Consume();
                    var args = ArgumentList();
                    var range = new SymbolRange(start, _tokenSource.StartIndex);
                    return _factory.CellFunction(_context, range, cellReference, args);
                }

            case Token.USER_DEFINED_FUNCTION_NAME:
                isPureRef = false;
                return LocalFunctionCall();

            default:
                // function_call : SINGLE_SHEET_PREFIX (USER_DEFINED_FUNCTION_NAME | REF_FUNCTION_LIST) argument_list
                if (_la == Token.SINGLE_SHEET_PREFIX && LL(1) is Token.USER_DEFINED_FUNCTION_NAME or Token.REF_FUNCTION_LIST)
                {
                    isPureRef = false;
                    var start = _tokenSource.StartIndex;
                    var prefix = SheetPrefix.ReadSingle(_input.AsSpan(), _tokenSource);
                    Consume();
                    var functionName = TokenParser.ParseFunctionName(_input.AsSpan(), _tokenSource);
                    Consume();
                    var args = ArgumentList();
                    var range = new SymbolRange(start, _tokenSource.StartIndex);
                    return prefix.BookIndex is null
                        ? _factory.Function(_context, range, prefix.FirstSheet!, functionName, args)
                        : _factory.ExternalFunction(_context, range, prefix.BookIndex.Value, prefix.FirstSheet!, functionName, args);
                }

                // function_call : BOOK_PREFIX (USER_DEFINED_FUNCTION_NAME | REF_FUNCTION_LIST) argument_list
                if (_la == Token.BOOK_PREFIX && LL(1) is Token.USER_DEFINED_FUNCTION_NAME or Token.REF_FUNCTION_LIST)
                {
                    isPureRef = false;
                    var start = _tokenSource.StartIndex;
                    var wbIndex = SheetPrefix.ReadBookPrefix(_input.AsSpan(), _tokenSource);
                    Consume();
                    var functionName = TokenParser.ParseFunctionName(_input.AsSpan(), _tokenSource);
                    Consume();
                    var args = ArgumentList();
                    var range = new SymbolRange(start, _tokenSource.StartIndex);
                    return _factory.ExternalFunction(_context, range, wbIndex, functionName, args);
                }

                // ref_expression
                if (skipRangeUnion)
                {
                    isPureRef = true;
                    return RefImplicitExpression(true);
                }

                isPureRef = true;
                return RefExpression();
        }
    }

    private TNode RefExpression(ReadAtom? readAtom = null)
    {
        var start = readAtom?.Start ?? _tokenSource.StartIndex;
        var leftNode = RefImplicitExpression(false, readAtom);
        while (_la == Token.COMMA)
        {
            Consume();
            var rightNode = RefImplicitExpression(false);
            leftNode = _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), BinaryOperation.Union, leftNode, rightNode);
        }

        return leftNode;
    }

    /// <summary>
    /// <code>
    /// ref_implicit_expression
    ///        : INTERSECT implicit_operand
    ///        | ref_intersection_expression
    ///        ;
    /// </code>
    /// The <c>@</c> binds looser than the range and the intersection operators, so its operand is the rest of the
    /// intersection, e.g. <c>@A1:A10 A5</c> is <c>@(A1:A10 A5)</c>.
    /// </summary>
    /// <param name="skipRangeUnion">Is the expression in the first level of an argument list, where a comma separates the arguments?</param>
    /// <param name="readAtom">The atom read before the parser backtracked.</param>
    private TNode RefImplicitExpression(bool skipRangeUnion, ReadAtom? readAtom = null)
    {
        // The atom was read before the parser backtracked, so an '@' after it can't be its prefix.
        if (readAtom is null && _la == Token.INTERSECT)
            return ImplicitIntersection(skipRangeUnion);

        return RefIntersectionExpression(skipRangeUnion, readAtom);
    }

    /// <summary>
    /// <code>
    /// ref_intersection_expression
    ///     : ref_range_expression ((SPACE | {space at end of previous token}?) ref_range_expression)* ref_implicit_tail?
    ///     ;
    ///
    /// ref_implicit_tail
    ///     : {space before @ or at end of previous token}? INTERSECT implicit_operand
    ///     | COLON INTERSECT implicit_operand
    ///     ;
    /// </code>
    /// An implicit intersection ends the intersection: it takes the rest of it, or an operand that is no reference,
    /// and Excel refuses <c>A1:@1 B1</c>. After the range operator, its left operand is the last range.
    /// </summary>
    private TNode RefIntersectionExpression(bool skipRangeUnion, ReadAtom? readAtom)
    {
        var start = readAtom?.Start ?? _tokenSource.StartIndex;
        var leftNode = RefRangeExpression(skipRangeUnion, readAtom, out var endsWithImplicit);

        // The lexer puts the whitespace after an operator into its token, so the space of `(A1) B2` is the end of
        // the `) ` CLOSE_BRACE token and there is no SPACE token for the operator. The space is the operator only
        // when a ref_atom_expression follows, e.g. the space of `(A1) + B2` belongs to no operator.
        while (!endsWithImplicit && (_la == Token.SPACE || ((StartsRefAtomExpression(_la) || IsUserFunctionCall()) && IsSpaceAfterPreviousToken())))
        {
            if (_la == Token.SPACE)
                Consume();

            var rightNode = RefRangeExpression(skipRangeUnion, null, out endsWithImplicit);
            leftNode = _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), BinaryOperation.Intersection, leftNode, rightNode);
        }

        // The lexer puts the space before '@' into the INTERSECT token, or into the `) ` or `# ` token before it, so the
        // space is the intersection operator too.
        if (!endsWithImplicit && _la == Token.INTERSECT && (TokenParser.IsSpaceBeforeAt(_input.AsSpan(), _tokenSource) || IsSpaceAfterPreviousToken()))
        {
            var rightNode = ImplicitIntersection(skipRangeUnion);
            leftNode = _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), BinaryOperation.Intersection, leftNode, rightNode);
        }

        return leftNode;
    }

    /// <summary>
    /// <code>
    /// ref_range_expression
    ///     : ref_spill_expression (COLON ref_spill_expression)*
    ///     ;
    /// </code>
    /// The range can end with <c>COLON INTERSECT implicit_operand</c> of <c>ref_implicit_tail</c>.
    /// </summary>
    private TNode RefRangeExpression(bool skipRangeUnion, ReadAtom? readAtom, out bool endsWithImplicit)
    {
        var start = readAtom?.Start ?? _tokenSource.StartIndex;
        var leftNode = RefSpillExpression(readAtom);
        endsWithImplicit = false;
        while (_la == Token.COLON)
        {
            Consume();
            if (_la == Token.INTERSECT)
            {
                endsWithImplicit = true;
                var implicitNode = ImplicitIntersection(skipRangeUnion);
                return _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), BinaryOperation.Range, leftNode, implicitNode);
            }

            var rightNode = RefSpillExpression();
            leftNode = _factory.BinaryNode(_context, new SymbolRange(start, _tokenSource.StartIndex), BinaryOperation.Range, leftNode, rightNode);
        }

        return leftNode;
    }

    /// <summary>
    /// Parser of the following node.
    /// <c>
    /// ref_spill_expression
    ///     : ref_atom_expression SPILL?
    ///     ;
    /// </c>
    /// </summary>
    private TNode RefSpillExpression(ReadAtom? readAtom = null)
    {
        var start = readAtom?.Start ?? _tokenSource.StartIndex;
        var refAtomNode = RefAtomExpression(readAtom);
        if (_la == Token.SPILL)
        {
            Consume();
            return _factory.Unary(_context, new SymbolRange(start, _tokenSource.StartIndex), UnaryOperation.SpillRange, refAtomNode);
        }

        return refAtomNode;
    }

    private TNode RefAtomExpression(ReadAtom? readAtom = null)
    {
        // A backtracking of an incorrect detection whether an expression in a braces is value expression or ref expression.
        if (readAtom is not null)
            return readAtom.Value.Node;

        // expression_call
        if (IsExpressionCall())
        {
            var start = _tokenSource.StartIndex;
            var callee = _la == Token.REF_FUNCTION_LIST ? LocalFunctionCall() : PrimaryAtomExpression(false, out _);
            return CallSuffixes(callee, start);
        }

        // function_call of a user function
        if (IsUserFunctionCall())
            return PrimaryAtomExpression(false, out _);

        switch (_la)
        {
            // REF_CONSTANT (a1_reference | REF_CONSTANT)?
            // -> REF_CONSTANT
            // -> REF_CONSTANT REF_CONSTANT
            // -> REF_CONSTANT A1_CELL
            // -> REF_CONSTANT A1_CELL COLON A1_CELL
            // -> REF_CONSTANT A1_SPAN_REFERENCE
            // Happens when sheet is deleted, e.g. `#REF!A1`. Note that #REF is actually a valid
            // name of a sheet, but it must be escaped to be usable ('#REF'!B3) because of '#'.
            case Token.REF_CONSTANT:
                return RefConstantAtom();

            case Token.OPEN_BRACE:
                {
                    var start = _tokenSource.StartIndex;
                    Consume();
                    if (!EnterNesting())
                        return default!;

                    var refExpression = RefExpression();
                    _nestingDepth--;
                    Match(Token.CLOSE_BRACE);
                    return _factory.Nested(_context, new SymbolRange(start, _tokenSource.StartIndex), refExpression);
                }
            // cell_reference has been inlined into this switch

            // cell_reference:
            //     (A1_CELL | A1_CELL COLON A1_CELL | A1_SPAN_REFERENCE) -- inlined a1_reference
            case Token.A1_CELL:
            case Token.A1_SPAN_REFERENCE:
                {
                    var start = _tokenSource.StartIndex;
                    var area = A1Reference()!.Value;
                    return _factory.Reference(_context, new SymbolRange(start, _tokenSource.StartIndex), area);
                }

            // cell_reference:
            //     BANG_REFERENCE
            case Token.BANG_REFERENCE:
                {
                    var start = _tokenSource.StartIndex;
                    var isReference = TokenParser.TryParseBangReference(_style, _input.AsSpan(), _tokenSource, out var reference);
                    Consume();
                    var range = new SymbolRange(start, _tokenSource.StartIndex);
                    return isReference
                        ? _factory.BangReference(_context, range, reference)
                        : _factory.ErrorNode(_context, range, REF_ERROR.AsSpan());
                }

            // name_reference: BANG_NAME
            case Token.BANG_NAME:
                {
                    if (!TokenParser.TryParseBangName(_input.AsSpan(), _tokenSource, out var name))
                        return Refuse($"A name can't be TRUE or FALSE, so '!{name}' is not a bang name.");

                    var start = _tokenSource.StartIndex;
                    Consume();
                    return _factory.BangName(_context, new SymbolRange(start, _tokenSource.StartIndex), name);
                }

            // external_cell_reference: SHEET_RANGE_PREFIX (A1_CELL | A1_CELL COLON A1_CELL | A1_SPAN_REFERENCE)
            case Token.SHEET_RANGE_PREFIX:
                {
                    var start = _tokenSource.StartIndex;
                    var prefix = SheetPrefix.ReadRange(_input.AsSpan(), _tokenSource);
                    if (!CheckSheetName(prefix.FirstSheet!, start) || !CheckSheetName(prefix.LastSheet!, start))
                        return default!;

                    Consume();

                    var area = A1Reference();
                    if (area is null)
                        return RefuseToken(Token.A1_CELL, Token.A1_SPAN_REFERENCE);

                    var end = _tokenSource.StartIndex;
                    return prefix.BookIndex is not null
                        ? _factory.ExternalReference3D(_context, new SymbolRange(start, end), prefix.BookIndex.Value, prefix.FirstSheet!, prefix.LastSheet!, area.Value)
                        : _factory.Reference3D(_context, new SymbolRange(start, end), prefix.FirstSheet!, prefix.LastSheet!, area.Value);
                }

            // ref_function_call
            case Token.REF_FUNCTION_LIST:
                return LocalFunctionCall();

            // name_reference | structure_reference - all variants are expanded from the grammar.

            // Either defined name or table name for a structure reference
            case Token.NAME:
                return NameAtom();

            // reference to another workbook or to an item of a DDE link
            case Token.BOOK_PREFIX:
                return BookPrefixAtom();
            // name_reference: SINGLE_SHEET_PREFIX NAME
            // external_cell_reference: SINGLE_SHEET_PREFIX (A1_CELL | A1_CELL COLON A1_CELL | A1_SPAN_REFERENCE | REF_CONSTANT)
            // dde_reference: SINGLE_SHEET_PREFIX DDE_ITEM
            case Token.SINGLE_SHEET_PREFIX:
                return SheetPrefixAtom();

            // structure_reference - only for formulas directly in the table, e.g. totals row.
            case Token.INTRA_TABLE_REFERENCE:
                {
                    var start = _tokenSource.StartIndex;
                    if (!ReadIntraTableReference(out var specifics, out var firstColumn, out var lastColumn))
                        return default!;

                    Consume();
                    var range = new SymbolRange(start, _tokenSource.StartIndex);
                    return _factory.StructureReference(_context, range, specifics, firstColumn, lastColumn ?? firstColumn);
                }
        }

        return RefuseToken();
    }

    private TNode RefConstantAtom()
    {
        // In all cases, it is a #REF! error from AST PoV, just with weird tokens.
        var start = _tokenSource.StartIndex;
        var errorToken = GetCurrentToken();
        Span<char> normalizedError = stackalloc char[errorToken.Length];
        errorToken.ToUpperInvariant(normalizedError);
        Match(Token.REF_CONSTANT);

        if (_la == Token.REF_CONSTANT)
        {
            // -> REF_CONSTANT REF_CONSTANT
            Match(Token.REF_CONSTANT);
        }
        else if (_la == Token.A1_CELL)
        {
            // -> REF_CONSTANT A1_CELL
            Match(Token.A1_CELL);
            if (_la == Token.COLON && LL(1) == Token.A1_CELL)
            {
                // -> REF_CONSTANT A1_CELL COLON A1_CELL
                Match(Token.COLON);
                Match(Token.A1_CELL);
            }
        }
        else if (_la == Token.A1_SPAN_REFERENCE)
        {
            // -> REF_CONSTANT A1_SPAN_REFERENCE
            Match(Token.A1_SPAN_REFERENCE);
        }

        return _factory.ErrorNode(_context, new SymbolRange(start, _tokenSource.StartIndex), normalizedError);
    }

    private TNode NameAtom()
    {
        var start = _tokenSource.StartIndex;
        var localName = TokenParser.ParseName(_input.AsSpan(), _tokenSource);
        Consume();
        if (_la == Token.INTRA_TABLE_REFERENCE)
        {
            if (!CheckTableName(localName, start))
                return default!;

            if (!ReadIntraTableReference(out var specifics, out var firstColumn, out var lastColumn))
                return default!;

            Consume();
            var range = new SymbolRange(start, _tokenSource.StartIndex);
            return _factory.StructureReference(_context, range, localName, specifics, firstColumn, lastColumn ?? firstColumn);
        }

        // 3D reference
        if (_la == Token.COLON && LL(1) == Token.SINGLE_SHEET_PREFIX)
        {
            var firstSheetName = localName;
            Consume(); // COLON

            // TODO: Decouple book prefix from single sheet prefix
            var lastPrefix = SheetPrefix.ReadSingle(_input.AsSpan(), _tokenSource);
            if (lastPrefix.BookIndex is not null)
                return Refuse("External workbook not expected.");

            var lastSheetName = lastPrefix.FirstSheet!;
            if (!CheckSheetName(firstSheetName, start) || !CheckSheetName(lastSheetName, _tokenSource.StartIndex))
                return default!;

            Consume(); // SINGLE_SHEET_PREFIX

            // After prefix, there must be A1Reference
            var area = A1Reference();
            if (area is null)
                return RefuseToken(Token.A1_CELL, Token.A1_SPAN_REFERENCE);

            var end = _tokenSource.StartIndex;
            return _factory.Reference3D(_context, new SymbolRange(start, end), firstSheetName, lastSheetName, area.Value);
        }

        return _factory.Name(_context, new SymbolRange(start, _tokenSource.StartIndex), localName);
    }

    private TNode BookPrefixAtom()
    {
        var start = _tokenSource.StartIndex;
        var bookPrefix = SheetPrefix.ReadBookPrefix(_input.AsSpan(), _tokenSource);
        Consume();

        // dde_reference: BOOK_PREFIX DDE_ITEM
        if (_la == Token.DDE_ITEM)
        {
            var item = TokenParser.ParseDdeItem(_input.AsSpan(), _tokenSource);
            Consume();
            return _factory.ExternalDynamicDataExchange(_context, new SymbolRange(start, _tokenSource.StartIndex), bookPrefix, item);
        }

        var externalNameToken = _tokenSource;
        if (!Match(Token.NAME))
            return default!;

        var externalName = TokenParser.ParseName(_input.AsSpan(), externalNameToken);
        if (_la == Token.INTRA_TABLE_REFERENCE)
        {
            if (!CheckTableName(externalName, start))
                return default!;

            if (!ReadIntraTableReference(out var specifics, out var firstColumn, out var lastColumn))
                return default!;

            Consume();
            var range = new SymbolRange(start, _tokenSource.StartIndex);
            return _factory.ExternalStructureReference(_context, range, bookPrefix, externalName, specifics, firstColumn, lastColumn ?? firstColumn);
        }

        return _factory.ExternalName(_context, new SymbolRange(start, _tokenSource.StartIndex), bookPrefix, externalName);
    }

    private TNode SheetPrefixAtom()
    {
        var start = _tokenSource.StartIndex;
        var sheetPrefix = _tokenSource;
        var prefix = SheetPrefix.ReadSingle(_input.AsSpan(), sheetPrefix);
        var sheetName = prefix.FirstSheet!;
        Consume();

        // The prefix of a DDE reference is an application and a topic rather than a
        // sheet, and only the token after it says which this is.
        if (_la != Token.DDE_ITEM && !CheckSheetName(sheetName, start))
            return default!;

        var area = A1Reference();
        if (area is not null)
        {
            var end = _tokenSource.StartIndex;
            return prefix.BookIndex is null
                ? _factory.SheetReference(_context, new SymbolRange(start, end), sheetName, area.Value)
                : _factory.ExternalSheetReference(_context, new SymbolRange(start, end), prefix.BookIndex.Value, sheetName, area.Value);
        }

        if (_la == Token.REF_CONSTANT)
        {
            var error = GetCurrentToken(); // Sheet1!#REF! is a valid
            Consume();
            return _factory.SheetErrorNode(_context, new SymbolRange(start, _tokenSource.StartIndex), prefix.BookIndex, sheetName, error);
        }

        // The prefix of a displayed DDE formula is the application and the topic of the link, e.g. `Sdemo123|tik!`.
        // A sheet name can contain `|` too, but only a DDE link is followed by a quoted item.
        if (_la == Token.DDE_ITEM)
        {
            if (!prefix.TryGetDdeLink(out var application, out var topic))
                return Refuse($"A dynamic data exchange item must follow a book prefix or an 'application|topic' prefix, but the prefix is '{_input.Substring(sheetPrefix.StartIndex, sheetPrefix.Length)}'.");

            var item = TokenParser.ParseDdeItem(_input.AsSpan(), _tokenSource);
            Consume();
            return _factory.DynamicDataExchange(_context, new SymbolRange(start, _tokenSource.StartIndex), application, topic, item);
        }

        // name_reference
        var nameToken = _tokenSource;
        if (!Match(Token.NAME))
            return default!;

        var name = TokenParser.ParseName(_input.AsSpan(), nameToken);
        var range = new SymbolRange(start, _tokenSource.StartIndex);
        return prefix.BookIndex is null
            ? _factory.SheetName(_context, range, sheetName, name)
            : _factory.ExternalSheetName(_context, range, prefix.BookIndex.Value, sheetName, name);
    }

    /// <summary>
    /// <code>
    /// a1_reference
    ///     : A1_CELL
    ///     | A1_CELL COLON A1_CELL
    ///     | A1_SPAN_REFERENCE
    ///     ;
    /// </code>
    /// </summary>
    private ReferenceArea? A1Reference()
    {
        var index = _tokenIndex;
        if (!TokenParser.TryReadReference(_style, _input.AsSpan(), _tokens, ref index, out var area))
            return null;

        // Continue at the token after the reference.
        _tokenIndex = index - 1;
        Consume();
        return area;
    }

    private TNode ErrorNode()
    {
        var start = _tokenSource.StartIndex;
        var errorToken = GetCurrentToken();
        Span<char> normalizedError = stackalloc char[errorToken.Length];
        errorToken.ToUpperInvariant(normalizedError);
        Consume();
        return _factory.ErrorNode(_context, new SymbolRange(start, _tokenSource.StartIndex), normalizedError);
    }

    private TNode Constant()
    {
        var start = _tokenSource.StartIndex;
        switch (_la)
        {
            case Token.NONREF_ERRORS:
                return ErrorNode();

            case Token.LOGICAL_CONSTANT:
                var logical = ConvertLogical();
                Consume();
                return _factory.LogicalNode(_context, new SymbolRange(start, _tokenSource.StartIndex), logical);

            case Token.NUMERICAL_CONSTANT:
                var number = ConvertNumber();
                Consume();
                return _factory.NumberNode(_context, new SymbolRange(start, _tokenSource.StartIndex), number);

            case Token.STRING_CONSTANT:
                var text = ConvertText();
                Consume();
                return _factory.TextNode(_context, new SymbolRange(start, _tokenSource.StartIndex), text);

            case Token.OPEN_CURLY:
                Consume();
                var arrayElements = ConstantListRows(out var rows, out var columns);
                Match(Token.CLOSE_CURLY);
                return _factory.ArrayNode(_context, new SymbolRange(start, _tokenSource.StartIndex), rows, columns, arrayElements);

            default:
                return RefuseToken();
        }
    }

    private List<TScalarValue> ConstantListRows(out int rows, out int columns)
    {
        // First use list with doubling strategy
        var elements = new List<TScalarValue>();
        var rowSize = ConstantListRow(elements);
        var height = 1;
        while (_la == Token.SEMICOLON)
        {
            Consume();
            var nextRowSize = ConstantListRow(elements);
            if (nextRowSize != rowSize)
                Refuse("Rows of an array don't have same size.");

            height++;
        }

        rows = height;
        columns = rowSize;
        return elements;
    }

    private int ConstantListRow(List<TScalarValue> arrayElements)
    {
        var origSize = arrayElements.Count;
        var arrayElement = ArrayConstant();
        arrayElements.Add(arrayElement);
        while (_la == Token.COMMA)
        {
            Consume();
            var nextElement = ArrayConstant();
            arrayElements.Add(nextElement);
        }

        return arrayElements.Count - origSize;
    }

    private TScalarValue ArrayConstant()
    {
        TScalarValue value;
        SymbolRange symbolRange;
        var start = _tokenSource.StartIndex;
        switch (_la)
        {
            case Token.REF_CONSTANT:
            case Token.NONREF_ERRORS:
                // Convert to upper case on stack, because length of an error is limited to ~20
                var errorToken = GetCurrentToken();
                Span<char> normalizedError = stackalloc char[errorToken.Length];
                errorToken.ToUpperInvariant(normalizedError);
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.ErrorValue(_context, symbolRange, normalizedError);
                break;

            case Token.LOGICAL_CONSTANT:
                var logicalValue = GetTokenLogicalValue();
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.LogicalValue(_context, symbolRange, logicalValue);
                break;
            case Token.MINUS:
                Consume();
                if (_la != Token.NUMERICAL_CONSTANT)
                {
                    RefuseToken(Token.NUMERICAL_CONSTANT);
                    return default!;
                }

                var negativeNumberValue = -ParseNumber(GetCurrentToken());
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.NumberValue(_context, symbolRange, negativeNumberValue);
                break;

            case Token.PLUS:
                Consume();
                if (_la != Token.NUMERICAL_CONSTANT)
                {
                    RefuseToken(Token.NUMERICAL_CONSTANT);
                    return default!;
                }

                var positiveNumberValue = ParseNumber(GetCurrentToken());
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.NumberValue(_context, symbolRange, positiveNumberValue);
                break;

            case Token.NUMERICAL_CONSTANT:
                var numberValue = ParseNumber(GetCurrentToken());
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.NumberValue(_context, symbolRange, numberValue);
                break;

            case Token.STRING_CONSTANT:
                var text = ReadText(GetCurrentToken());
                Consume();
                symbolRange = new SymbolRange(start, _tokenSource.StartIndex);
                value = _factory.TextValue(_context, symbolRange, text);
                break;

            default:
                RefuseToken();
                return default!;
        }

        return value;
    }

    private IReadOnlyList<TNode> ArgumentList()
    {
        // The arguments of this call go above those of the calls it is nested in.
        var first = _args.Count;
        ReadArguments();
        return TakeArguments(first);
    }

    /// <summary>
    /// Read the arguments of a call and its closing brace, and put the arguments on top of the buffer.
    /// </summary>
    private void ReadArguments()
    {
        // A special case, there are no arguments
        if (_la == Token.CLOSE_BRACE)
        {
            Consume();
            return;
        }

        while (true)
        {
            // At the start of the loop, previous argument
            // should have been consumed with a comma.
            if (_la == Token.COMMA)
            {
                // If there is a comma, it means there are
                // two commas in a row and thus a blank argument.
                var start = _tokenSource.StartIndex;
                Consume();
                _args.Add(_factory.BlankNode(_context, new SymbolRange(start, start)));
            }
            else if (_la == Token.CLOSE_BRACE)
            {
                // if there is a brace, it means the previous
                // comma is immediately followed by a brace `,)`
                // thus there is a blank node and end of args.
                var start = _tokenSource.StartIndex;
                Consume();
                _args.Add(_factory.BlankNode(_context, new SymbolRange(start, start)));
                return;
            }
            else
            {
                // Path for a non-blank argument.
                if (!EnterNesting())
                    return;

                var arg = Expression(true, out _);
                _nestingDepth--;
                _args.Add(arg);
                if (_la == Token.CLOSE_BRACE)
                {
                    Consume();
                    return;
                }

                // Each argument must be followed by a comma.
                if (!Match(Token.COMMA))
                    return;
            }
        }
    }

    /// <summary>
    /// Take the arguments of a call off the top of the buffer, into an array of their count. The
    /// factory is free to keep the array, so it can't be the buffer.
    /// </summary>
    /// <param name="first">Where the arguments of the call start in the buffer.</param>
    private TNode[] TakeArguments(int first)
    {
        var args = CollectionsMarshal.AsSpan(_args).Slice(first).ToArray();
        _args.RemoveRange(first, args.Length);
        return args;
    }

    /// <returns><c>false</c> if the formula is refused, because it has another token here.</returns>
    private bool Match(int expected)
    {
        if (_la != expected)
        {
            RefuseToken(expected);
            return false;
        }

        Consume();
        return true;
    }

    private void Consume()
    {
        Debug.Assert(_error is null, "A rule read on after the formula was refused.");
        _tokenSource = _tokens[++_tokenIndex];
        _la = _tokenSource.SymbolId;
    }

    private int LL(int lookAhead)
    {
        var idx = _tokenIndex + lookAhead;
        return idx < _tokens.Count ? _tokens[idx].SymbolId : Token.EofSymbolId;
    }

    /// <summary>
    /// Does the token before the current one end with a space? A caller has read at least one token, so there
    /// always is a token before the current one.
    /// </summary>
    private bool IsSpaceAfterPreviousToken()
    {
        return TokenParser.IsSpaceAtEnd(_input.AsSpan(), _tokens[_tokenIndex - 1]);
    }

    /// <summary>
    /// Does an argument list follow the function call or the expression in braces that starts at the current token,
    /// with no whitespace before its brace? It is the predicate of <c>expression_call</c>.
    /// </summary>
    private bool IsExpressionCall()
    {
        var index = _tokenIndex;
        if (IsUserFunctionCall())
        {
            if (_la is Token.SINGLE_SHEET_PREFIX or Token.BOOK_PREFIX)
                index++;
        }
        else if (_la is not (Token.OPEN_BRACE or Token.REF_FUNCTION_LIST))
        {
            return false;
        }

        var depth = 0;
        for (; index < _tokens.Count; index++)
        {
            switch (_tokens[index].SymbolId)
            {
                case Token.OPEN_BRACE:
                case Token.USER_DEFINED_FUNCTION_NAME:
                case Token.REF_FUNCTION_LIST:
                case Token.CELL_FUNCTION_LIST:
                    depth++;
                    break;
                case Token.CLOSE_BRACE:
                    if (--depth == 0)
                    {
                        return index + 1 < _tokens.Count && _tokens[index + 1].SymbolId == Token.OPEN_BRACE &&
                               !TokenParser.IsSpaceAtEnd(_input.AsSpan(), _tokens[index]);
                    }

                    break;
            }
        }

        return false;
    }

    /// <summary>
    /// Does a call of a user function start at the current token? Excel 16 takes it as an operand of a reference
    /// operator and calls its result, the same as a call of a reference function. A function behind a sheet or a
    /// book prefix is a defined name, so it is a user function whatever its name.
    /// </summary>
    private bool IsUserFunctionCall()
    {
        return _la switch
        {
            Token.USER_DEFINED_FUNCTION_NAME or Token.CELL_FUNCTION_LIST => TokenParser.IsUserFunction(_input.AsSpan(), _tokenSource),
            Token.SINGLE_SHEET_PREFIX or Token.BOOK_PREFIX => LL(1) is Token.USER_DEFINED_FUNCTION_NAME or Token.REF_FUNCTION_LIST,
            _ => false,
        };
    }

    /// <summary>
    /// Can the token start a <c>ref_atom_expression</c>, i.e. does <see cref="RefAtomExpression"/> accept it?
    /// </summary>
    private static bool StartsRefAtomExpression(int symbolId)
    {
        switch (symbolId)
        {
            case Token.REF_CONSTANT:
            case Token.OPEN_BRACE:
            case Token.A1_CELL:
            case Token.A1_SPAN_REFERENCE:
            case Token.BANG_REFERENCE:
            case Token.BANG_NAME:
            case Token.SHEET_RANGE_PREFIX:
            case Token.REF_FUNCTION_LIST:
            case Token.NAME:
            case Token.BOOK_PREFIX:
            case Token.SINGLE_SHEET_PREFIX:
            case Token.INTRA_TABLE_REFERENCE:
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// The most digits an integer can have and always be exact as a <see cref="double"/>.
    /// </summary>
    private const int MaxExactDigits = 15;

    private static double ParseNumber(ReadOnlySpan<char> number)
    {
        if (TryParseInteger(number, out var integer))
            return integer;

        return double.Parse(
            number,
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Read a number written with digits only, as most numbers in formulas are. It is several times
    /// faster than <see cref="double.Parse(ReadOnlySpan{char}, NumberStyles, IFormatProvider)"/>.
    /// </summary>
    private static bool TryParseInteger(ReadOnlySpan<char> number, out long integer)
    {
        integer = 0;
        if (number.Length > MaxExactDigits)
            return false;

        foreach (var c in number)
        {
            if (!char.IsAsciiDigit(c))
                return false;

            integer = integer * 10 + (c - '0');
        }

        return true;
    }

    private bool ConvertLogical()
    {
        return GetTokenLogicalValue();
    }

    private bool GetTokenLogicalValue()
    {
        return _input[_tokenSource.StartIndex] is 'T' or 't';
    }

    private double ConvertNumber()
    {
        return ParseNumber(GetCurrentToken());
    }

    private string ConvertText() => ReadText(GetCurrentToken());

    /// <summary>
    /// The text of a <c>STRING_CONSTANT</c> token, without the enclosing quotes and with each doubled quote
    /// written once.
    /// </summary>
    private static string ReadText(ReadOnlySpan<char> token)
    {
        var text = token.Slice(1, token.Length - 2);
        var indexOfDQuote = text.IndexOf('"');
        if (indexOfDQuote < 0)
            return text.ToString();

        Span<char> buffer = text.Length <= TokenParser.MaxStackAllocChars
            ? stackalloc char[TokenParser.MaxStackAllocChars]
            : new char[text.Length];
        var tail = buffer;
        var quoteCount = 0;
        do
        {
            var quoteText = text.Slice(0, indexOfDQuote + 1);
            quoteText.CopyTo(tail);
            tail = tail.Slice(indexOfDQuote + 1);
            text = text.Slice(indexOfDQuote + 2);
            indexOfDQuote = text.IndexOf('"');
            quoteCount++;
        } while (indexOfDQuote >= 0);

        text.CopyTo(tail);
        return buffer.Slice(0, token.Length - 2 - quoteCount).ToString();
    }

    private TNode LocalFunctionCall()
    {
        var start = _tokenSource.StartIndex;
        var functionName = TokenParser.ParseFunctionName(_input.AsSpan(), _tokenSource);
        Consume();
        var first = _args.Count;
        ReadArguments();
        var range = new SymbolRange(start, _tokenSource.StartIndex);

        // A factory that parses another formula gets another parser, so nothing adds to the buffer
        // while the factory reads the span.
        var node = _factory.FunctionSpan(_context, range, functionName, CollectionsMarshal.AsSpan(_args).Slice(first));
        _args.RemoveRange(first, _args.Count - first);
        return node;
    }

    /// <summary>
    /// Refuse a sheet prefix naming a sheet no workbook could hold. Such a name has no spelling the
    /// formula can be written back in - it needs quotes, and a quoted name holding a <c>?</c> reads
    /// back as a DDE item - so it must not reach a node.
    /// </summary>
    /// <param name="sheet">The name the prefix gives the sheet.</param>
    /// <param name="startIndex">Where the prefix holding the name starts, which the parser may have
    /// read past by the time it knows the prefix names a sheet.</param>
    private bool CheckSheetName(string sheet, int startIndex)
    {
        if (NameUtils.IsSheetNameValid(sheet.AsSpan()))
            return true;

        Refuse(startIndex, $"A sheet name is 1 to 31 characters long and holds none of * / : ? [ \\ ], so '{sheet}' doesn't name a sheet.");
        return false;
    }

    /// <summary>
    /// Refuse a structured reference to a table no workbook could hold, one whose name starts like an
    /// R1C1 reference. A table name can't be quoted, so the reference couldn't be written in R1C1.
    /// </summary>
    /// <param name="table">The table name the reference gives.</param>
    /// <param name="startIndex">Where the reference starts.</param>
    private bool CheckTableName(string table, int startIndex)
    {
        if (NameUtils.IsTableNameValid(table.AsSpan()))
            return true;

        Refuse(startIndex, $"A table name doesn't start like an R1C1 reference (R, C, RC, R1, C2x), so '{table}' doesn't name a table.");
        return false;
    }

    private TNode RefuseToken(params int[] expectedToken)
    {
        // The lookahead of a formula refused before has no name.
        return _error is null
            ? Refuse($"Unexpected token {GetLaTokenName()}, expected one of {string.Join(",", expectedToken.Select(GetTokenName))}.")
            : default!;
    }

    private TNode RefuseToken()
    {
        return _error is null ? Refuse($"Unexpected token {GetLaTokenName()}.") : default!;
    }

    /// <summary>
    /// Descend one level of nesting, refusing a formula that nests deeper than
    /// <see cref="MaxNestingDepth"/>, or deeper than the stack left to the parser can hold.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every caller pairs this with a decrement once the nested part is parsed. A factory that
    /// throws in between leaves the count standing, which costs nothing: <see cref="Start"/> sets
    /// it back to zero before the parser reads another formula.
    /// </para>
    /// <para>
    /// The limit counts levels, not bytes of stack. A level of a Debug build takes more stack than
    /// one of Release, and the caller's thread can be small or nearly spent, so 256 levels don't
    /// always fit.
    /// </para>
    /// </remarks>
    /// <returns><c>false</c> if the formula is refused, because it nests too deep. The caller must not
    /// descend.</returns>
    private bool EnterNesting()
    {
        if (++_nestingDepth > MaxNestingDepth)
        {
            Refuse($"the formula nests deeper than the {MaxNestingDepth} levels a formula can have.");
            return false;
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            Refuse("the formula nests deeper than the stack of the thread can hold.");
            return false;
        }

        return true;
    }

    private bool ReadIntraTableReference(out StructuredReferenceArea area, out string? firstColumn, out string? lastColumn)
    {
        if (TokenParser.TryParseIntraTableReference(_input.AsSpan(), _tokenSource, out area, out firstColumn, out lastColumn))
            return true;

        var start = _tokenSource.StartIndex;
        RefuseAsIs(start, $"A structured reference at position {start} has an item with no column or keyword in it.");
        return false;
    }

    private TNode Refuse(string message) => Refuse(_tokenSource.StartIndex, message);

    /// <summary>
    /// Refuse the formula. The parser doesn't throw, it runs out of rules to apply: no rule takes the lookahead
    /// from here on, and the factory of the caller is not called again. A method that would read on without
    /// looking at the lookahead has to return.
    /// </summary>
    /// <returns>A node that never reaches the caller of the parser.</returns>
    private TNode Refuse(int startIndex, string message)
    {
        return RefuseAsIs(startIndex, $"Error at char {startIndex} of '{_input}': {message}");
    }

    /// <summary>
    /// <see cref="Refuse(int, string)"/> with a message that says where the error is.
    /// </summary>
    private TNode RefuseAsIs(int startIndex, string message)
    {
        // Only the first error is the reason, the ones after it come from giving up.
        _error ??= new ParsingError(message, startIndex);
        _factory = RefusedFactory<TScalarValue, TNode, TContext>.Instance;
        _la = RefusedSymbolId;
        return default!;
    }

    private ReadOnlySpan<char> GetCurrentToken()
    {
        return _input.AsSpan(_tokenSource.StartIndex, _tokenSource.Length);
    }

    private static string GetTokenName(int tokenType) => Token.GetSymbolName(tokenType);

    private string GetLaTokenName() => GetTokenName(_la);

    /// <summary>
    /// An atom the parser has already read, when an expression in braces turns out to be a reference
    /// expression and the parser backtracks. It carries the index the atom starts at, because the
    /// parser has read past the atom and can no longer tell where it began.
    /// </summary>
    private readonly struct ReadAtom
    {
        internal ReadAtom(TNode node, int start)
        {
            Node = node;
            Start = start;
        }

        internal TNode Node { get; }

        internal int Start { get; }
    }
}