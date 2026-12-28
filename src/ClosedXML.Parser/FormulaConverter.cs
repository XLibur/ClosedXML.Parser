
using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;

namespace XLibur.Parser;

/// <summary>
/// Convert formulas between <em>A1</em> and <em>R1C1</em> style, and modify formulas.
/// </summary>
[PublicAPI]
public static class FormulaConverter
{
    private static readonly ToR1C1Modifier s_toR1C1 = new();
    private static readonly ToA1Modifier s_toA1 = new();

    /// <summary>
    /// Convert a formula in <em>A1</em> form to the <em>R1C1</em> form.
    /// </summary>
    /// <param name="formulaA1">Formula text.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <returns>Formula converted to R1C1.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    public static string ToR1C1(string formulaA1, int row, int col)
    {
        return Modify(formulaA1, string.Empty, row, col, isA1: true, s_toR1C1);
    }

    /// <summary>
    /// Convert a formula in <em>R1C1</em> form to the <em>A1</em> form.
    /// </summary>
    /// <param name="formulaR1C1">Formula text in R1C1.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <returns>Formula converted to A1.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    public static string ToA1(string formulaR1C1, int row, int col)
    {
        return Modify(formulaR1C1, string.Empty, row, col, isA1: false, s_toA1);
    }

    /// <summary>
    /// Modify a formula written in <em>A1</em> style with the passed <paramref name="modifier"/>.
    /// </summary>
    /// <param name="formulaA1">Original formula in A1 style.</param>
    /// <param name="sheet">Name of the sheet where is the formula.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="modifier">Says what changes in the formula.</param>
    /// <returns>The modified formula, in A1 style.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    /// <exception cref="InvalidOperationException">The modifier renamed a sheet to a name
    /// <see cref="NameUtils.IsSheetNameValid"/> rejects, which has no spelling the modified formula
    /// could be written in.</exception>
    public static string ModifyA1(string formulaA1, string sheet, int row, int col, FormulaModifier modifier)
    {
        return Modify(formulaA1, sheet, row, col, isA1: true, modifier ?? throw new ArgumentNullException(nameof(modifier)));
    }

    /// <summary>
    /// Modify a formula written in <em>R1C1</em> style with the passed <paramref name="modifier"/>.
    /// </summary>
    /// <param name="formulaR1C1">Original formula in R1C1 style.</param>
    /// <param name="sheet">Name of the sheet where is the formula.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="modifier">Says what changes in the formula.</param>
    /// <returns>The modified formula, in R1C1 style.</returns>
    /// <exception cref="ParsingException">The formula is not parseable.</exception>
    /// <exception cref="InvalidOperationException">The modifier renamed a sheet to a name
    /// <see cref="NameUtils.IsSheetNameValid"/> rejects, which has no spelling the modified formula
    /// could be written in.</exception>
    public static string ModifyR1C1(string formulaR1C1, string sheet, int row, int col, FormulaModifier modifier)
    {
        return Modify(formulaR1C1, sheet, row, col, isA1: false, modifier ?? throw new ArgumentNullException(nameof(modifier)));
    }

    /// <summary>
    /// Convert a formula in <em>A1</em> form to the <em>R1C1</em> form. A formula that isn't parseable is reported
    /// through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <param name="formulaA1">Formula text.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <param name="formulaR1C1">Formula converted to R1C1.</param>
    /// <param name="error">Why the formula was refused, when it was.</param>
    /// <returns><c>true</c> if the formula was converted.</returns>
    public static bool TryToR1C1(string formulaA1, int row, int col, [NotNullWhen(true)] out string? formulaR1C1, out ParsingError error)
    {
        return TryModify(formulaA1, string.Empty, row, col, isA1: true, s_toR1C1, out formulaR1C1, out error);
    }

    /// <summary>
    /// Convert a formula in <em>R1C1</em> form to the <em>A1</em> form. A formula that isn't parseable is reported
    /// through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <param name="formulaR1C1">Formula text in R1C1.</param>
    /// <param name="row">The row origin of R1C1, from 1 to 1048576.</param>
    /// <param name="col">The column origin of R1C1, from 1 to 16384.</param>
    /// <param name="formulaA1">Formula converted to A1.</param>
    /// <param name="error">Why the formula was refused, when it was.</param>
    /// <returns><c>true</c> if the formula was converted.</returns>
    public static bool TryToA1(string formulaR1C1, int row, int col, [NotNullWhen(true)] out string? formulaA1, out ParsingError error)
    {
        return TryModify(formulaR1C1, string.Empty, row, col, isA1: false, s_toA1, out formulaA1, out error);
    }

    /// <summary>
    /// Modify a formula written in <em>A1</em> style, as <see cref="ModifyA1"/> does. A formula that isn't parseable
    /// is reported through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <param name="formulaA1">Original formula in A1 style.</param>
    /// <param name="sheet">Name of the sheet where is the formula.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="modifier">Says what changes in the formula. An exception it throws reaches the caller.</param>
    /// <param name="modified">The modified formula, in A1 style.</param>
    /// <param name="error">Why the formula was refused, when it was.</param>
    /// <returns><c>true</c> if the formula was modified.</returns>
    /// <exception cref="InvalidOperationException">The modifier renamed a sheet to a name
    /// <see cref="NameUtils.IsSheetNameValid"/> rejects.</exception>
    public static bool TryModifyA1(string formulaA1, string sheet, int row, int col, FormulaModifier modifier,
        [NotNullWhen(true)] out string? modified, out ParsingError error)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        return TryModify(formulaA1, sheet, row, col, isA1: true, modifier, out modified, out error);
    }

    /// <summary>
    /// Modify a formula written in <em>R1C1</em> style, as <see cref="ModifyR1C1"/> does. A formula that isn't
    /// parseable is reported through <paramref name="error"/>, without an exception.
    /// </summary>
    /// <param name="formulaR1C1">Original formula in R1C1 style.</param>
    /// <param name="sheet">Name of the sheet where is the formula.</param>
    /// <param name="row">Row number of formula.</param>
    /// <param name="col">Column number of formula.</param>
    /// <param name="modifier">Says what changes in the formula. An exception it throws reaches the caller.</param>
    /// <param name="modified">The modified formula, in R1C1 style.</param>
    /// <param name="error">Why the formula was refused, when it was.</param>
    /// <returns><c>true</c> if the formula was modified.</returns>
    /// <exception cref="InvalidOperationException">The modifier renamed a sheet to a name
    /// <see cref="NameUtils.IsSheetNameValid"/> rejects.</exception>
    public static bool TryModifyR1C1(string formulaR1C1, string sheet, int row, int col, FormulaModifier modifier,
        [NotNullWhen(true)] out string? modified, out ParsingError error)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        return TryModify(formulaR1C1, sheet, row, col, isA1: false, modifier, out modified, out error);
    }

    private static string Modify(string formula, string sheet, int row, int col, bool isA1, FormulaModifier modifier)
    {
        if (!TryModify(formula, sheet, row, col, isA1, modifier, out var modified, out var error))
            throw new ParsingException(error.Message, error.Position);

        return modified;
    }

    private static bool TryModify(string formula, string sheet, int row, int col, bool isA1, FormulaModifier modifier,
        [NotNullWhen(true)] out string? modified, out ParsingError error)
    {
        var ctx = new ModContext(formula, sheet, row, col, isA1, modifier);
        try
        {
            var parsed = isA1
                ? FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.TryCellFormulaA1(formula, ctx, FormulaModifier.Factory, out _, out error)
                : FormulaParser<TransformedSymbol, TransformedSymbol, ModContext>.TryCellFormulaR1C1(formula, ctx, FormulaModifier.Factory, out _, out error);

            modified = parsed ? ctx.ApplyEdits() : null;
            return parsed;
        }
        finally
        {
            ctx.ReturnBuffers();
        }
    }

    private sealed class ToR1C1Modifier : FormulaModifier
    {
        protected override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToR1C1(ctx.Row, ctx.Col);
        }

        protected override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToR1C1(ctx.Row, ctx.Col);
        }
    }

    private sealed class ToA1Modifier : FormulaModifier
    {
        protected override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            return reference.ToA1OrError(ctx.Row, ctx.Col);
        }

        protected override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            return cell.ToA1OrError(ctx.Row, ctx.Col);
        }
    }
}
