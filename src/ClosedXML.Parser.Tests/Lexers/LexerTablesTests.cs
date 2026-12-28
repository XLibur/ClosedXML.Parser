namespace XLibur.Parser.Tests.Lexers;

/// <summary>
/// The lexer steps through tables that are built from the ones Rolex generates and committed, so a change of
/// the grammar has to reach them too.
/// </summary>
public class LexerTablesTests
{
    [Fact]
    public void Committed_tables_are_built_from_the_Rolex_tables()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Lexers");
        var committed = File.ReadAllText(Path.Combine(directory, "LexerTables.cs")).ReplaceLineEndings("\n");
        var built = LexerTableBuilder.WriteSource();
        if (built == committed)
            return;

        var path = Path.GetFullPath(Path.Combine(directory, "LexerTables.actual.cs"));
        File.WriteAllText(path, built);
        Assert.Fail($"LexerTables.cs isn't built from the committed Rolex tables. Copy {path} over src/ClosedXML.Parser/Rolex/LexerTables.cs.");
    }
}
