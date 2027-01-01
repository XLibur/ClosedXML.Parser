using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using LexerDfa = XLibur.Parser.Rolex.LexerDfa;
using RolexLexer = XLibur.Parser.Rolex.RolexLexer;

/// <summary>
/// Tells the spill operator from the start of an error value. It asks the lexer of the recursive descent parser, so
/// both lexers decide the same way.
/// </summary>
public partial class FormulaLexer
{
    /// <summary>
    /// Emit a <c>SPACE</c> token for the space of <c>A1 #REF!</c>, and read the <c>#</c> again as the start of the error.
    /// </summary>
    public override IToken Emit()
    {
        if (Type == SPILL)
        {
            var input = (ICharStream)InputStream;
            var rest = input.GetText(new Interval(TokenStartCharIndex, input.Size - 1));
            if (RolexLexer.IsSpaceBeforeError(rest.AsSpan(), 0, LexerDfa.A1))
            {
                Type = SPACE;
                input.Seek(input.Index - 1);
                Column--;
            }
        }

        return base.Emit();
    }
}
