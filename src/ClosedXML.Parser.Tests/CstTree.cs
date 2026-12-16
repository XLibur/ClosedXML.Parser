using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Tree;

namespace XLibur.Parser.Tests;

/// <summary>
/// Builds an AST from the parse tree of the ANTLR parser, so a test can check that the grammar and the recursive
/// descent parser group the operators of a formula the same way. Each operator of the parse tree becomes a node.
/// Each leaf (a constant, a reference, a name, or the name of a function) is parsed on its own by the recursive
/// descent parser.
/// </summary>
internal sealed class CstTree
{
    private readonly string _formula;
    private readonly string[] _ruleNames;

    private CstTree(string formula, string[] ruleNames)
    {
        _formula = formula;
        _ruleNames = ruleNames;
    }

    public static AstNode Parse(string formula)
    {
        var parser = new FormulaParser(new CommonTokenStream(new FormulaLexer(new AntlrInputStream(formula))), TextWriter.Null, TextWriter.Null)
        {
            Interpreter = { PredictionMode = PredictionMode.SLL },
            ErrorHandler = new BailErrorStrategy(),
        };
        return new CstTree(formula, parser.RuleNames).Build(parser.formula());
    }

    private AstNode Build(IParseTree tree)
    {
        var context = (ParserRuleContext)tree;
        switch (_ruleNames[context.RuleIndex])
        {
            case "formula":
                return Build(context.GetChild(0));

            case "expression":
            case "concat_expression":
            case "additive_expression":
            case "multiplying_expression":
            case "pow_expression":
            case "arg_expression":
            case "arg_concat_expression":
            case "arg_additive_expression":
            case "arg_multiplying_expression":
            case "arg_pow_expression":
            case "ref_expression":
                return BinaryChain(context);

            case "percent_expression":
            case "arg_percent_expression":
                {
                    var node = Build(context.GetChild(0));
                    for (var i = 1; i < context.ChildCount; i++)
                        node = new UnaryNode(UnaryOperation.Percent, node);
                    return node;
                }

            case "prefix_atom_expression":
            case "arg_prefix_atom_expression":
            case "ref_implicit_expression":
            case "implicit_operand":
            case "signed_operand":
            case "atom_expression":
            case "arg_atom_expression":
            case "value_atom":
                return PrefixOrAtom(context);

            case "ref_intersection_expression":
                return RefIntersection(context);

            case "ref_range_expression":
                return BinaryChain(context);

            case "ref_spill_expression":
                {
                    var node = Build(context.GetChild(0));
                    return context.ChildCount == 1 ? node : new UnaryNode(UnaryOperation.SpillRange, node);
                }

            case "ref_atom_expression":
                if (context.GetChild(0) is ITerminalNode { Symbol.Type: FormulaParser.OPEN_BRACE })
                    return Build(context.GetChild(1));

                return context.GetChild(0) is ParserRuleContext child && _ruleNames[child.RuleIndex] is "ref_function_call" or "expression_call"
                    ? Build(child)
                    : Leaf(context);

            case "function_call":
            case "ref_function_call":
                return FunctionCall(context);

            case "expression_call":
                return ExpressionCall(context);

            case "constant":
                return Leaf(context);
        }

        throw new NotSupportedException($"Rule {_ruleNames[context.RuleIndex]} is not supported.");
    }

    /// <summary>
    /// A prefix operator and its operand, an expression in braces, or the only rule in the context.
    /// </summary>
    private AstNode PrefixOrAtom(ParserRuleContext context)
    {
        if (context.GetChild(0) is not ITerminalNode terminal)
            return Build(context.GetChild(0));

        var operand = Build(context.GetChild(1));
        return terminal.Symbol.Type switch
        {
            FormulaParser.OPEN_BRACE => operand,
            FormulaParser.PLUS => new UnaryNode(UnaryOperation.Plus, operand),
            FormulaParser.MINUS => new UnaryNode(UnaryOperation.Minus, operand),
            FormulaParser.INTERSECT => new UnaryNode(UnaryOperation.ImplicitIntersection, operand),
            _ => throw new NotSupportedException($"Token {terminal.Symbol.Text} is not supported."),
        };
    }

    /// <summary>
    /// Operands joined by left associative binary operators.
    /// </summary>
    private AstNode BinaryChain(ParserRuleContext context)
    {
        var node = Build(context.GetChild(0));
        for (var i = 1; i < context.ChildCount; i += 2)
        {
            var operation = BinaryOperationOf(((ITerminalNode)context.GetChild(i)).Symbol.Type);
            node = new BinaryNode(operation, node, Build(context.GetChild(i + 1)));
        }

        return node;
    }

    /// <summary>
    /// Ranges joined by the space of an intersection, and an implicit intersection at the end. After the range
    /// operator, the left operand of the implicit intersection is the last range.
    /// </summary>
    private AstNode RefIntersection(ParserRuleContext context)
    {
        var node = Build(context.GetChild(0));
        for (var i = 1; i < context.ChildCount; i++)
        {
            if (context.GetChild(i) is not ParserRuleContext child)
                continue;

            if (_ruleNames[child.RuleIndex] != "ref_implicit_tail")
            {
                node = new BinaryNode(BinaryOperation.Intersection, node, Build(child));
                continue;
            }

            var implicitNode = new UnaryNode(UnaryOperation.ImplicitIntersection, Build(child.GetChild(child.ChildCount - 1)));
            var afterRange = child.GetChild(0) is ITerminalNode { Symbol.Type: FormulaParser.COLON };
            node = (afterRange, node) switch
            {
                (false, _) => new BinaryNode(BinaryOperation.Intersection, node, implicitNode),
                (true, BinaryNode { Operation: BinaryOperation.Intersection } intersection) when i > 1 =>
                    new BinaryNode(BinaryOperation.Intersection, intersection.Children[0], new BinaryNode(BinaryOperation.Range, intersection.Children[1], implicitNode)),
                (true, _) => new BinaryNode(BinaryOperation.Range, node, implicitNode),
            };
        }

        return node;
    }

    private static BinaryOperation BinaryOperationOf(int tokenType) => tokenType switch
    {
        FormulaParser.GREATER_OR_EQUAL_THAN => BinaryOperation.GreaterOrEqualThan,
        FormulaParser.LESS_OR_EQUAL_THAN => BinaryOperation.LessOrEqualThan,
        FormulaParser.LESS_THAN => BinaryOperation.LessThan,
        FormulaParser.GREATER_THAN => BinaryOperation.GreaterThan,
        FormulaParser.NOT_EQUAL => BinaryOperation.NotEqual,
        FormulaParser.EQUAL => BinaryOperation.Equal,
        FormulaParser.CONCAT => BinaryOperation.Concat,
        FormulaParser.PLUS => BinaryOperation.Addition,
        FormulaParser.MINUS => BinaryOperation.Subtraction,
        FormulaParser.MULT => BinaryOperation.Multiplication,
        FormulaParser.DIV => BinaryOperation.Division,
        FormulaParser.POW => BinaryOperation.Power,
        FormulaParser.COMMA => BinaryOperation.Union,
        FormulaParser.COLON => BinaryOperation.Range,
        _ => throw new NotSupportedException($"Token type {tokenType} is no binary operator."),
    };

    private AstNode FunctionCall(ParserRuleContext context)
    {
        var argumentList = (ParserRuleContext)context.GetChild(context.ChildCount - 1);
        var nameEnd = argumentList.Start.StartIndex;
        var function = ParseLeaf(_formula.Substring(context.Start.StartIndex, nameEnd - context.Start.StartIndex) + ")");
        return function with { Children = Arguments(argumentList) };
    }

    private AstNode ExpressionCall(ParserRuleContext context)
    {
        var first = context.GetChild(0);
        var node = first is ITerminalNode ? Build(context.GetChild(1)) : Build(first);
        for (var i = 0; i < context.ChildCount; i++)
        {
            if (context.GetChild(i) is ParserRuleContext arguments && _ruleNames[arguments.RuleIndex] == "expression_call_arguments")
                node = new ExpressionCallNode { Children = Arguments((ParserRuleContext)arguments.GetChild(1)).Prepend(node).ToArray() };
        }

        return node;
    }

    private AstNode[] Arguments(ParserRuleContext argumentList)
    {
        var arguments = new List<AstNode>();
        for (var i = 0; i < argumentList.ChildCount; i++)
        {
            if (argumentList.GetChild(i) is ParserRuleContext argument)
                arguments.Add(Build(argument));
        }

        return arguments.ToArray();
    }

    private AstNode Leaf(ParserRuleContext context)
    {
        var text = _formula.Substring(context.Start.StartIndex, context.Stop.StopIndex - context.Start.StartIndex + 1);
        return ParseLeaf(text.Trim());
    }

    private static AstNode ParseLeaf(string text) => FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(text, new Ctx(), new F());
}
