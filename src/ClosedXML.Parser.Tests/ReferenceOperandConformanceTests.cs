using Xunit.Sdk;

namespace XLibur.Parser.Tests;

/// <summary>
/// Excel 16 decides at parse which calls can be an operand of the range, the intersection and the union operators.
/// <c>data/excel/reference-operands.csv</c> records, for each formula, whether Excel 16 took it and, if it did, the
/// formula Excel stored in the file. Both parsers have to take the formula and the stored formula that Excel took
/// and refuse the ones it refused, except for the formulas in <c>reference-operands-known-diffs.csv</c>: Excel tells a
/// user function from a value built-in, and the parsers don't (#85).
/// </summary>
public class ReferenceOperandConformanceTests
{
    private const string Recorded = "./data/excel/reference-operands.csv";
    private const string KnownDiffs = "./data/excel/reference-operands-known-diffs.csv";

    /// <summary>
    /// Each formula and its verdict. A formula Excel took is checked as typed and as stored.
    /// </summary>
    public static IEnumerable<object[]> Cases() => DataSets.ReadRecords(Recorded)
        .SelectMany(r => r[1] == "accept" ? new[] { r[0], r[2] } : new[] { r[0] }, (r, formula) => (formula, excel: r[1]))
        .Distinct()
        .Select(c => new object[] { c.formula, c.excel });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Both_parsers_take_what_Excel_takes(string formula, string excel)
    {
        var agrees = ParsedByBothParsers(formula) == (excel == "accept");

        if (DataSets.ReadCsv(KnownDiffs).Contains(formula))
            Assert.False(agrees, $"{formula} now agrees with Excel, so its row in {KnownDiffs} is stale. Remove it.");
        else
            Assert.True(agrees, $"Excel 16 does {excel} {formula}, the parsers don't.");
    }

    /// <summary>
    /// Do both parsers take the formula? They have to agree, and to build the same tree.
    /// </summary>
    private static bool ParsedByBothParsers(string formula)
    {
        AstNode? node;
        try
        {
            node = FormulaParser<ScalarValue, AstNode, Ctx>.CellFormulaA1(formula, new Ctx(), new F());
        }
        catch (ParsingException)
        {
            node = null;
        }

        bool cstParsed;
        try
        {
            AssertFormula.CstParsed(formula);
            cstParsed = true;
        }
        catch (XunitException)
        {
            cstParsed = false;
        }

        Assert.True(cstParsed == node is not null, $"Only the {(cstParsed ? "ANTLR" : "recursive descent")} parser takes {formula}.");
        if (node is not null)
            Assert.Equal(node, CstTree.Parse(formula));

        return node is not null;
    }
}
