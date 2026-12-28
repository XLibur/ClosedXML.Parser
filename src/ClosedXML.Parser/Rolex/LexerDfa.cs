namespace XLibur.Parser.Rolex;

/// <summary>
/// A lexer DFA in a form fast to step through. A codepoint maps to its class, the codepoints every state
/// treats alike, and a state and a class to the next state. The tables are finished ones, copied from
/// <see cref="LexerTables"/>.
/// </summary>
/// <remarks>
/// The lexer reads arrays and not the constant spans of <see cref="LexerTables"/>, because it lexes about 10%
/// slower through the spans on .NET 10.
/// </remarks>
internal sealed class LexerDfa
{
    private const int AsciiCount = 128;

    internal static LexerDfa A1 => A1Holder.Dfa;

    internal static LexerDfa R1C1 => R1C1Holder.Dfa;

    private readonly sbyte[] _accepts;

    private readonly byte[] _asciiClass;

    /// <summary>
    /// The first codepoint of each run of non-ASCII codepoints that every state treats alike, sorted. A
    /// run ends where the next one starts. The grammar tells few non-ASCII codepoints apart, so there
    /// is only a handful of runs.
    /// </summary>
    private readonly int[] _runStarts;

    /// <summary>
    /// The class of each run in <see cref="_runStarts"/>.
    /// </summary>
    private readonly byte[] _runClass;

    private readonly int _classCount;

    /// <summary>
    /// The state number a state and a class lead to, at <c>state * _classCount + class</c>, or -1 when
    /// no transition takes the class.
    /// </summary>
    private readonly short[] _next;

    private LexerDfa(ReadOnlySpan<sbyte> accepts, ReadOnlySpan<byte> asciiClass, ReadOnlySpan<int> runStarts,
        ReadOnlySpan<byte> runClass, ReadOnlySpan<short> next, int classCount)
    {
        _accepts = accepts.ToArray();
        _asciiClass = asciiClass.ToArray();
        _runStarts = runStarts.ToArray();
        _runClass = runClass.ToArray();
        _next = next.ToArray();
        _classCount = classCount;
    }

    internal const int StartState = 0;

    /// <summary>
    /// The symbol a state accepts, or -1 for none.
    /// </summary>
    internal int Accept(int state) => _accepts[state];

    /// <summary>
    /// The state that <paramref name="codepoint"/> leads to from <paramref name="state"/>, or -1 if no
    /// transition takes it.
    /// </summary>
    internal int Next(int state, int codepoint)
    {
        var classId = (uint)codepoint < AsciiCount ? _asciiClass[codepoint] : _runClass[RunOf(codepoint)];
        return _next[state * _classCount + classId];
    }

    private int RunOf(int codepoint)
    {
        var run = _runStarts.Length - 1;
        while (codepoint < _runStarts[run])
            run--;

        return run;
    }

    /// <summary>
    /// Each table is in a class of its own, so a process that reads only A1 formulas doesn't copy the R1C1 table.
    /// </summary>
    private static class A1Holder
    {
        internal static readonly LexerDfa Dfa = new(LexerTables.A1.Accepts, LexerTables.A1.AsciiClass,
            LexerTables.A1.RunStarts, LexerTables.A1.RunClass, LexerTables.A1.Next, LexerTables.A1.ClassCount);
    }

    private static class R1C1Holder
    {
        internal static readonly LexerDfa Dfa = new(LexerTables.R1C1.Accepts, LexerTables.R1C1.AsciiClass,
            LexerTables.R1C1.RunStarts, LexerTables.R1C1.RunClass, LexerTables.R1C1.Next, LexerTables.R1C1.ClassCount);
    }
}
