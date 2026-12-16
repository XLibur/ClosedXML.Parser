namespace XLibur.Parser.Tests;

/// <summary>
/// Formula modification through its public interface, a <see cref="FormulaModifier"/> passed to
/// <see cref="FormulaConverter.ModifyA1"/> or <see cref="FormulaConverter.ModifyR1C1"/>.
/// </summary>
public class FormulaModifierTests
{
    [Theory]
    [InlineData("SUM(Sheet!A1:B2, 'Jane''s'!C3) + [1]Other!Name")]
    [InlineData("IF( A1 > 5 , \"Yes\" ,  {1,2;3,4} )  ")]
    [InlineData("(A1),B2")]
    [InlineData("SUM((A1):B2)")]
    [InlineData("SUM((Total_Cost Jan):(Total_Cost Apr.))")]
    // Quotes a sheet name doesn't need are kept, and quotes it would be written with aren't added.
    [InlineData("'Wk2'!C5")]
    [InlineData("592101500!D11")]
    [InlineData("'Jan:Dec'!A1")]
    // Written before #62, a reference-shaped sheet name is bare, and it still reads.
    [InlineData("R5Z!A1")]
    [InlineData("A1!A1")]
    // An area of one cell isn't collapsed, because nothing changed it.
    [InlineData("'Org Chart'!D5:D5")]
    [InlineData("SUBTOTAL(9,G10:G10)")]
    [InlineData("A1 : B2")]
    // The whitespace around and inside a formula is text like any other.
    [InlineData("      6:6")]
    [InlineData(" NOW()")]
    [InlineData("Sheet! A1")]
    // A structured reference keeps the braces it was written with.
    [InlineData("Table1[[#All]]")]
    [InlineData("[[#Headers]]")]
    // A call of an expression.
    [InlineData("LAMBDA(x, x*2)(3)")]
    [InlineData("(LAMBDA(x,x))( 3 , 4 )")]
    [InlineData("LAMBDA(x,x)()")]
    // A name that is also a column, then a colon and a cell (#870 in XLibur).
    [InlineData("LET(r,A1,SUM(r:A3))")]
    [InlineData("LET(ab,A1,SUM(A$1:ab:C3))")]
    [InlineData("LAMBDA(x,x:B3)(A1)")]
    public void Modifier_that_changes_nothing_writes_the_formula_as_it_was(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new FormulaModifier()));
    }

    [Theory]
    [InlineData("#REF!$T$5", "#REF!")]
    [InlineData("#REF!B2", "#REF!")]
    [InlineData("#REF!#REF!", "#REF!")]
    [InlineData("SUM(#REF!A1:B5)", "SUM(#REF!)")]
    public void A_ref_error_that_swallowed_a_reference_is_always_written_as_a_ref_error(string formula, string modifiedFormula)
    {
        // The one part a modification writes again although nothing changed it: the sheet is gone, and
        // Excel saves such a reference as a plain #REF!.
        Assert.Equal(modifiedFormula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new FormulaModifier()));
    }

    [Fact]
    public void Hooks_see_where_the_formula_is()
    {
        var modifier = new ContextRecordingModifier();

        FormulaConverter.ModifyA1("Other!A1", "Home", 7, 3, modifier);

        Assert.NotNull(modifier.Context);
        Assert.Equal("Home", modifier.Context!.Sheet);
        Assert.Equal(7, modifier.Context.Row);
        Assert.Equal(3, modifier.Context.Col);
        Assert.True(modifier.Context.IsA1);
    }

    #region ModifySheet

    [Theory]
    [InlineData("Old!B7:$D$10", "Old", "New", "New!B7:$D$10")]
    [InlineData("Old!B7:$D$10", "Old", "New sheet", "'New sheet'!B7:$D$10")]
    [InlineData("'Old Mike''s sheet'!B7:$D$10", "Old Mike's sheet", "New Mike's sheet", "'New Mike''s sheet'!B7:$D$10")]
    // A name that starts with an R1C1 reference has to be quoted, or Excel refuses the file (#62).
    [InlineData("Old!B7:$D$10", "Old", "R5Z", "'R5Z'!B7:$D$10")]
    [InlineData("Old!B7:$D$10", "Old", "C05A", "'C05A'!B7:$D$10")]
    // A name that is a reference is quoted too, as Excel stores it.
    [InlineData("Old!B7:$D$10", "Old", "A1", "'A1'!B7:$D$10")]
    [InlineData("Old!B7:$D$10", "Old", "RC", "'RC'!B7:$D$10")]
    [InlineData("Old!B7:$D$10", "Old", "A1B", "A1B!B7:$D$10")]
    public void ModifySheet_can_rename_sheet_name(string formula, string oldSheetName, string newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// A call of an expression is written back from its parts, so a change in the target or in an
    /// argument must keep both the target and every set of braces.
    /// </summary>
    /// <summary>
    /// A LET name that is also a valid column reads as a name when a cell follows the colon: the lexer
    /// reads <c>r:A</c> as a column span, but a span needs a column after the colon, not a cell.
    /// </summary>
    [Theory]
    [InlineData("LET(r,A1,SUM(r:A3))", "LET(r,Z9,SUM(r:A3))")]
    [InlineData("LET(r,A1,SUM(r:B3))", "LET(r,Z9,SUM(r:D5))")]
    [InlineData("LAMBDA(x,x:B3)(A1)", "LAMBDA(x,x:D5)(Z9)")]
    public void Modify_reads_a_name_that_is_a_column_before_a_colon_and_a_cell(string formula, string modifiedFormula)
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { "A1", "Z9" }, { "B3", "D5" } } };
        Assert.Equal(modifiedFormula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, modifier));
    }

    [Theory]
    [InlineData("LET(x,A1,x:A1)")]
    [InlineData("LET(x,A1,SUM(x:A1,B2,x:A2,x:A3)+x:B4)")]
    [InlineData("LET(x,A1,x:A1+SUM(A:B)+x:A2)")]
    [InlineData("LET(x,A1,SUM(x:A1,1,x:A2,2,x:A3,3,x:A4)&\"x:A1\")")]
    public void Several_names_before_a_colon_and_a_cell_in_one_formula_are_all_read(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new FormulaModifier()));
    }

    /// <summary>
    /// The split only happens for a name, a colon and a cell. Every other shape stays as it was.
    /// </summary>
    [Theory]
    [InlineData("A:B")]
    [InlineData("SUM(A:B)")]
    public void A_column_span_is_not_split_when_no_cell_follows(string formula)
    {
        Assert.Equal(formula, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new FormulaModifier()));
    }

    [Theory]
    [InlineData("SUM(A:B3.5)")]
    [InlineData("Sheet1!A:B3")]
    [InlineData("SUM(A:B 3)")]
    public void A_column_span_with_something_else_after_it_is_refused(string formula)
    {
        Assert.Throws<ParsingException>(() => FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, new FormulaModifier()));
    }

    [Theory]
    [InlineData("LAMBDA(x,Old!A1)(3)", "LAMBDA(x,New!A1)(3)")]
    [InlineData("LAMBDA(x,x)(Old!B1)", "LAMBDA(x,x)(New!B1)")]
    [InlineData("LAMBDA(x,Old!A1)(Old!B1,2)", "LAMBDA(x,New!A1)(New!B1,2)")]
    [InlineData("LAMBDA(x,Old!A1)()", "LAMBDA(x,New!A1)()")]
    [InlineData("LAMBDA(x,Old!A1)( )", "LAMBDA(x,New!A1)( )")]
    [InlineData("LAMBDA(x,LAMBDA(y,Old!A1))(1)(Old!B1)", "LAMBDA(x,LAMBDA(y,New!A1))(1)(New!B1)")]
    [InlineData("LAMBDA(x,LAMBDA(y,x))(Old!A1)(2)", "LAMBDA(x,LAMBDA(y,x))(New!A1)(2)")]
    [InlineData("(LAMBDA(x,Old!A1))( Old!B1 , 2 )", "(LAMBDA(x,New!A1))( New!B1 , 2 )")]
    [InlineData("IF(Old!A1,LAMBDA(x,x),LAMBDA(x,-x))(3)", "IF(New!A1,LAMBDA(x,x),LAMBDA(x,-x))(3)")]
    [InlineData("1+SUM(LAMBDA(x,Old!A1)(Old!B1),4)*2", "1+SUM(LAMBDA(x,New!A1)(New!B1),4)*2")]
    public void ModifySheet_changes_the_parts_of_a_called_expression(string formula, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { "Old", "New" } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Old!#REF!", "Old", "New", "New!#REF!")]
    [InlineData("'Old sheet'!#REF!", "Old sheet", "New", "New!#REF!")]
    [InlineData("'Old sheet'!#REF!", "Old sheet", "New sheet", "'New sheet'!#REF!")]
    [InlineData("Old! #REF!", "Old", "New", "New!#REF!")]
    public void ErrorNode_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// A sheet error names a sheet whose area is gone. Delete that sheet as well and there is nothing
    /// left to name, so the whole part is a plain <c>#REF!</c>, the way Excel saves it - not the
    /// <c>#REF!#REF!</c> that writing the error behind a deleted prefix would give.
    /// </summary>
    [Theory]
    [InlineData("Old!#REF!", "Old", "#REF!")]
    [InlineData("'Old sheet'!#REF!", "Old sheet", "#REF!")]
    [InlineData("Old! #REF!", "Old", "#REF!")]
    [InlineData("SUM(Old!#REF!,A1)", "Old", "SUM(#REF!,A1)")]
    public void A_sheet_error_whose_sheet_is_deleted_is_a_ref_error(string formula, string deletedSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { deletedSheetName, null } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("'[1]Old sheet'!#REF!", "Old sheet", "New", "'[1]Old sheet'!#REF!")]
    [InlineData("[1]Old!#REF!", "Old", null, "[1]Old!#REF!")]
    public void ErrorNode_leaves_sheet_of_another_workbook(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Old!B$5", "Old", null, "#REF!")]
    [InlineData("Old!B:D", "Old", "Shiny", "Shiny!B:D")]
    public void SheetReference_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Old!F(5)", "Old", null, "#REF!")]
    [InlineData("Old!F(7)", "Old", "Shiny", "Shiny!F(7)")]
    [InlineData("Old!F()", "Old", "Shiny", "Shiny!F()")]
    [InlineData("Old!F(Old!A1, B1)", "Old", null, "#REF!")]
    [InlineData("SUM(Old!F(Old!A1), Old!B2, 3)", "Old", null, "SUM(#REF!, #REF!, 3)")]
    [InlineData("Old!F(Old!A1, Old!B1)", "Old", "Shiny", "Shiny!F(Shiny!A1, Shiny!B1)")]
    public void SheetFunction_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", null, "#REF!")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", "New sheet", "'New sheet:Sheet5'!A1")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet5", "Sheet9", "Sheet1:Sheet9!A1")]
    public void Reference3D_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// A bare <c>first:last!</c> is read as a name, a colon and a single sheet prefix, so a first
    /// sheet that is also a cell has to be quoted to be read back. The last sheet stands after the
    /// colon, where a cell-like name reads as a sheet, but Excel quotes it there as well (#62).
    /// </summary>
    [Theory]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", "PWD1", "'PWD1:Sheet5'!A1")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", "LOG10", "'LOG10:Sheet5'!A1")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet5", "PWD1", "'Sheet1:PWD1'!A1")]
    [InlineData("[1]Sheet1:Sheet5!A1", "Sheet1", "PWD1", "[1]Sheet1:Sheet5!A1")]
    public void Reference3D_quotes_a_first_sheet_that_is_also_a_cell(string formula, string oldSheetName, string newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// The hook that gets both ends of a 3D reference at once defaults to asking
    /// <c>ModifySheet</c> about each end on its own, so a modifier that doesn't override it answers
    /// exactly as it did before the hook existed.
    /// </summary>
    [Theory]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", null, "#REF!")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet5", null, "#REF!")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet1", "New", "New:Sheet5!A1")]
    [InlineData("Sheet1:Sheet5!A1", "Sheet5", "New", "Sheet1:New!A1")]
    public void ModifySheetRange_defaults_to_asking_about_each_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// Deleting the sheet at one end of a 3D reference narrows it rather than breaking it, the way
    /// Excel does. The parser reads a formula rather than a workbook, so it takes the narrowed pair
    /// from a modifier that knows tab order.
    /// </summary>
    [Theory]
    [InlineData("SUM(Sheet1:Sheet3!A1)", new[] { "Sheet1" }, "SUM(Sheet2:Sheet3!A1)")]
    [InlineData("SUM(Sheet1:Sheet3!A1)", new[] { "Sheet3" }, "SUM(Sheet1:Sheet2!A1)")]
    [InlineData("SUM(Sheet1:Sheet3!$A$1)", new[] { "Sheet1" }, "SUM(Sheet2:Sheet3!$A$1)")]
    // A sheet standing between the two ends leaves the reference as it was written.
    [InlineData("SUM(Sheet1:Sheet3!A1)", new[] { "Sheet2" }, "SUM(Sheet1:Sheet3!A1)")]
    // One sheet left of the span is still a pair, and every sheet gone is a #REF!.
    [InlineData("SUM(Sheet1:Sheet3!A1)", new[] { "Sheet1", "Sheet2" }, "SUM(Sheet3:Sheet3!A1)")]
    [InlineData("SUM(Sheet1:Sheet3!A1)", new[] { "Sheet1", "Sheet2", "Sheet3" }, "SUM(#REF!)")]
    public void ModifySheetRange_can_narrow_a_3D_reference(string formula, string[] deletedSheets, string modifiedFormula)
    {
        var modifier = new TabOrderModifier(new[] { "Sheet1", "Sheet2", "Sheet3" }, deletedSheets);
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Fact]
    public void ModifySheetRange_can_delete_the_whole_reference()
    {
        var modifier = new SheetRangeModifier { Sheets = null };
        AssertModifiedA1("Sheet1:Sheet5!A1", modifier, "#REF!");
    }

    [Fact]
    public void ModifySheetRange_quotes_the_sheets_it_answers_with()
    {
        var modifier = new SheetRangeModifier { Sheets = new SheetRange("First sheet", "Last") };
        AssertModifiedA1("Sheet1:Sheet5!A1", modifier, "'First sheet:Last'!A1");
    }

    /// <summary>
    /// Both ends of the answer are held to the rule a single sheet name is held to, because both
    /// are written back into the formula.
    /// </summary>
    [Theory]
    [InlineData("a?", "Sheet5")]
    [InlineData("Sheet1", "a?")]
    public void ModifySheetRange_cant_answer_with_a_name_no_workbook_could_hold(string firstSheet, string lastSheet)
    {
        var modifier = new SheetRangeModifier { Sheets = new SheetRange(firstSheet, lastSheet) };

        var ex = Assert.Throws<InvalidOperationException>(() => FormulaConverter.ModifyA1("Sheet1:Sheet5!A1", "Sheet", 1, 1, modifier));
        Assert.Contains("a?", ex.Message);
    }

    /// <summary>
    /// A 3D reference with no sheets left is answered with <c>null</c>, so a range that names no
    /// sheets - a <c>default</c> one - is a fault in the call rather than a null reference from
    /// inside the writer.
    /// </summary>
    [Fact]
    public void ModifySheetRange_cant_answer_with_a_range_that_names_no_sheets()
    {
        var modifier = new SheetRangeModifier { Sheets = default(SheetRange) };

        var ex = Assert.Throws<InvalidOperationException>(() => FormulaConverter.ModifyA1("Sheet1:Sheet5!A1", "Sheet", 1, 1, modifier));
        Assert.Contains("names no sheets", ex.Message);
    }

    /// <summary>
    /// The name rule holds at both ends even when the sheet at the other end is deleted. The part
    /// comes out as <c>#REF!</c> either way, but a rename to a name no workbook could hold is a
    /// fault in the call, and it is caught wherever it is answered.
    /// </summary>
    [Theory]
    [InlineData("Old:Last!A1", "Old", "Last")]
    [InlineData("First:Old!A1", "Old", "First")]
    public void A_rename_in_a_3D_reference_is_checked_when_the_other_sheet_is_deleted(string formula, string renamedSheet, string deletedSheet)
    {
        var modifier = new SheetModifier { SheetMap = { { renamedSheet, "a?" }, { deletedSheet, null } } };

        var ex = Assert.Throws<InvalidOperationException>(() => FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, modifier));
        Assert.Contains("a?", ex.Message);
    }

    /// <summary>
    /// Only a 3D reference of this workbook spans sheets a modification may change, so nothing else
    /// asks the hook.
    /// </summary>
    [Theory]
    [InlineData("Sheet1!A1")]
    [InlineData("[1]Sheet1:Sheet5!A1")]
    [InlineData("'[1]Sheet1:Sheet5'!A1")]
    public void ModifySheetRange_is_asked_about_a_3D_reference_of_this_workbook(string formula)
    {
        var modifier = new SheetRangeModifier { Sheets = new SheetRange("First", "Last") };
        AssertModifiedA1(formula, modifier, formula);
    }

    [Fact]
    public void A_sheet_range_holds_two_sheets()
    {
        Assert.Throws<ArgumentNullException>(() => new SheetRange(null!, "Last"));
        Assert.Throws<ArgumentNullException>(() => new SheetRange("First", null!));
    }

    /// <summary>
    /// A sheet behind a book prefix is a sheet of another workbook, so a sheet of this workbook with the same
    /// name being renamed or deleted doesn't change it.
    /// </summary>
    [Theory]
    [InlineData("'[1]Old sheet:Other'!A1", "Old sheet", "New", "'[1]Old sheet:Other'!A1")]
    [InlineData("[1]Old:Other!A1", "Old", null, "[1]Old:Other!A1")]
    [InlineData("[1]First:Old!A1", "Old", "New", "[1]First:Old!A1")]
    [InlineData("'[1]Old sheet'!A1", "Old sheet", "New", "'[1]Old sheet'!A1")]
    [InlineData("[1]Old!Name", "Old", null, "[1]Old!Name")]
    [InlineData("[1]Old!F(1)", "Old", "New", "[1]Old!F(1)")]
    public void Sheet_of_another_workbook_is_not_modified(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Sheet!Name", "Sheet", null, "#REF!")]
    [InlineData("Sheet!Name", "Sheet", "New Sheet", "'New Sheet'!Name")]
    public void SheetName_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// A modification writes the sheet prefix again, so a rename to a name no workbook could hold
    /// would put text in the formula that the library can't read back: the name needs quotes, and a
    /// quoted name holding a <c>?</c> reads as a DDE item. The modifier is the caller's code, so
    /// this is a fault in the call rather than in the formula.
    /// </summary>
    [Theory]
    [InlineData("Old!A1", "Old", "a?")]
    [InlineData("Old!A1:B2", "Old", "a/b")]
    [InlineData("Old!Name", "Old", "a]b")]
    [InlineData("Old!#REF!", "Old", "a?")]
    [InlineData("Old!F(1)", "Old", "a?")]
    [InlineData("Old:Last!A1", "Old", "a?")]
    [InlineData("First:Old!A1", "Old", "a?")]
    [InlineData("Old!A1", "Old", "")]
    public void A_sheet_cant_be_renamed_to_a_name_no_workbook_could_hold(string formula, string oldSheetName, string newSheetName)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };

        var ex = Assert.Throws<InvalidOperationException>(() => FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, modifier));
        Assert.Contains(newSheetName, ex.Message);
    }

    [Fact]
    public void A_sheet_cant_be_renamed_to_a_name_longer_than_a_sheet_name_may_be()
    {
        var modifier = new SheetModifier { SheetMap = { { "Old", new string('a', 32) } } };

        Assert.Throws<InvalidOperationException>(() => FormulaConverter.ModifyA1("Old!A1", "Sheet", 1, 1, modifier));
    }

    /// <summary>
    /// The rule is about a rename, so the two answers that are not one are untouched: <c>null</c>
    /// still deletes the sheet, and a name at the 31 character limit is still a name.
    /// </summary>
    [Theory]
    [InlineData("Old!A1", "Old", null, "#REF!")]
    [InlineData("Old!A1", "Old", "New Sheet", "'New Sheet'!A1")]
    [InlineData("Old!A1", "Old", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!A1")]
    public void A_rename_to_a_name_a_workbook_could_hold_is_untouched(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Sdemo123|tik!'item'", "Sdemo123|tik", "New", "Sdemo123|tik!'item'")]
    [InlineData("Sdemo123|tik!'item'", "Sdemo123|tik", null, "Sdemo123|tik!'item'")]
    [InlineData("'My App|Topic 1'!'item'", "My App|Topic 1", "New", "'My App|Topic 1'!'item'")]
    public void DynamicDataExchange_prefix_is_not_a_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("Old!R1C1", "Old", "New", "New!R1C1")]
    [InlineData("SUM(Old!R1C1,R[2]C)", "Old", "New sheet", "SUM('New sheet'!R1C1,R[2]C)")]
    [InlineData("'Old sheet'!R[1]C", "Old sheet", null, "#REF!")]
    public void ModifyR1C1_can_modify_sheet(string formula, string oldSheetName, string? newSheetName, string modifiedFormula)
    {
        var modifier = new SheetModifier { SheetMap = { { oldSheetName, newSheetName } } };
        Assert.Equal(modifiedFormula, FormulaConverter.ModifyR1C1(formula, "Sheet", 1, 1, modifier));
    }

    #endregion

    #region ModifyRef

    [Theory]
    [InlineData("A1+B2", "B2", "C3", "A1+C3")]
    [InlineData("SUM(Sheet!B2:C3)", "B2:C3", "$B$2:$D$9", "SUM(Sheet!$B$2:$D$9)")]
    [InlineData("A1+B2", "B2", null, "A1+#REF!")]
    public void ModifyRef_can_shift_reference(string formula, string reference, string? replacement, string modifiedFormula)
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { reference, replacement } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Theory]
    [InlineData("5 + !$B1", "$B1", "$7:$9", "5 + !$7:$9")]
    [InlineData("5 + !$B1", "$B1", null, "5 + !#REF!")]
    public void Bang_references_is_modified(string formula, string reference, string? replacement, string modifiedFormula)
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { reference, replacement } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    /// <summary>
    /// Changing an argument of a call is not a reason to write the part before it again. The sheet, the
    /// book index, the name and the called cell are parts of their own, and nothing changed them.
    /// </summary>
    [Theory]
    [InlineData("'Wk2'!F(A1)", "'Wk2'!F(B2)")]
    [InlineData("Sheet! F( A1 )", "Sheet! F( B2 )")]
    [InlineData("[1]Sheet1!F(A1)", "[1]Sheet1!F(B2)")]
    [InlineData("[1]!F(A1)", "[1]!F(B2)")]
    [InlineData("'[1]Wk2'!F(A1)", "'[1]Wk2'!F(B2)")]
    [InlineData("b3(A1)", "b3(B2)")]
    [InlineData("SUM( A1 )", "SUM( B2 )")]
    public void Changing_an_argument_leaves_the_call_as_written(string formula, string modifiedFormula)
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { "A1", "B2" } } };
        AssertModifiedA1(formula, modifier, modifiedFormula);
    }

    [Fact]
    public void ModifyCellFunction_can_shift_called_cell()
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { "B$3", "C$4" } } };
        AssertModifiedA1("B$3(5)", modifier, "C$4(5)");
    }

    [Fact]
    public void Log10_is_not_interpreted_as_cell_function()
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { "LOG10", "A1" } } };
        AssertModifiedA1("LOG10(LOG10)", modifier, "LOG10(A1)");
    }

    [Theory]
    [InlineData("R1C1+R[1]C", "R[1]C", "R[5]C", "R1C1+R[5]C")]
    [InlineData("SUM(R[1]C:R[2]C)", "R[1]C:R[2]C", null, "SUM(#REF!)")]
    public void ModifyR1C1_can_shift_reference(string formula, string reference, string? replacement, string modifiedFormula)
    {
        var modifier = new ShiftReferenceModifier { ReferenceMap = { { reference, replacement } } };
        Assert.Equal(modifiedFormula, FormulaConverter.ModifyR1C1(formula, "Sheet", 1, 1, modifier));
    }

    #endregion

    private static void AssertModifiedA1(string formula, FormulaModifier modifier, string expected)
    {
        Assert.Equal(expected, FormulaConverter.ModifyA1(formula, "Sheet", 1, 1, modifier));
    }

    private sealed class ContextRecordingModifier : FormulaModifier
    {
        public ModContext? Context { get; private set; }

        protected override string? ModifySheet(ModContext ctx, string sheetName)
        {
            Context = ctx;
            return sheetName;
        }
    }

    private sealed class SheetModifier : FormulaModifier
    {
        public Dictionary<string, string?> SheetMap { get; } = new();

        protected override string? ModifySheet(ModContext ctx, string sheetName)
        {
            return SheetMap.GetValueOrDefault(sheetName, sheetName);
        }
    }

    /// <summary>
    /// Deletes sheets from a workbook whose tab order it knows, the way Excel does: a 3D reference
    /// keeps the sheets of its span that are left, and is a <c>#REF!</c> once none are.
    /// </summary>
    private sealed class TabOrderModifier : FormulaModifier
    {
        private readonly string[] _tabOrder;
        private readonly string[] _deletedSheets;

        public TabOrderModifier(string[] tabOrder, string[] deletedSheets)
        {
            _tabOrder = tabOrder;
            _deletedSheets = deletedSheets;
        }

        protected override string? ModifySheet(ModContext ctx, string sheetName)
        {
            return _deletedSheets.Contains(sheetName) ? null : sheetName;
        }

        protected override SheetRange? ModifySheetRange(ModContext ctx, string firstSheet, string lastSheet)
        {
            var first = Array.IndexOf(_tabOrder, firstSheet);
            var last = Array.IndexOf(_tabOrder, lastSheet);
            var spanned = _tabOrder[first..(last + 1)].Except(_deletedSheets).ToList();
            return spanned.Count > 0 ? new SheetRange(spanned[0], spanned[^1]) : null;
        }
    }

    /// <summary>
    /// Answers with <see cref="Sheets"/> for every 3D reference, whatever it spans.
    /// </summary>
    private sealed class SheetRangeModifier : FormulaModifier
    {
        public SheetRange? Sheets { get; init; }

        protected override SheetRange? ModifySheetRange(ModContext ctx, string firstSheet, string lastSheet)
        {
            return Sheets;
        }
    }

    /// <summary>
    /// Replaces a reference written as a key of <see cref="ReferenceMap"/>, in the reference style of the formula.
    /// </summary>
    private sealed class ShiftReferenceModifier : FormulaModifier
    {
        public Dictionary<string, string?> ReferenceMap { get; } = new();

        protected override ReferenceArea? ModifyRef(ModContext ctx, ReferenceArea reference)
        {
            var written = ctx.IsA1 ? reference.GetDisplayStringA1() : reference.GetDisplayStringR1C1();
            if (!ReferenceMap.TryGetValue(written, out var replacement))
                return reference;

            if (replacement is null)
                return null;

            if (ctx.IsA1)
                return ReferenceParser.ParseA1(replacement);

            Assert.True(ReferenceParser.TryParseR1C1(replacement, out var area));
            return area;
        }

        protected override RowCol? ModifyCellFunction(ModContext ctx, RowCol cell)
        {
            if (ReferenceMap.TryGetValue(cell.GetDisplayStringA1(), out var replacement))
                return replacement is not null ? ReferenceParser.ParseA1(replacement).First : null;

            return cell;
        }
    }
}
