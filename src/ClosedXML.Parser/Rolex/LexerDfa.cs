namespace XLibur.Parser.Rolex;

/// <summary>
/// A lexer DFA in a form fast to step through. The table Rolex emits finds a transition by searching
/// the ranges of a state one by one, and the start state alone has 78 of them. Formulas are nearly all
/// ASCII, so an ASCII char steps through a dense table instead: a char maps to its class, the chars
/// every state treats alike, and a state and a class to the next state. Any other codepoint searches
/// the ranges as before.
/// </summary>
internal sealed class LexerDfa
{
    private const int AsciiCount = 128;

    internal static LexerDfa A1 => A1Holder.Dfa;

    internal static LexerDfa R1C1 => R1C1Holder.Dfa;

    /// <summary>
    /// The table in the flat layout Rolex emits. A state starts at an offset and holds its accept
    /// symbol (-1 for none), its transition count, then each transition as a destination offset, a
    /// range count and that many (min, max) pairs, sorted by min. The start state is at offset 0.
    /// </summary>
    private readonly int[] _table;

    /// <summary>
    /// The offset of each state in <see cref="_table"/>, by state number. States are numbered in the
    /// order they lie in the table, so the offsets are sorted.
    /// </summary>
    private readonly int[] _offsets;

    private readonly int[] _accepts;

    private readonly byte[] _asciiClass = new byte[AsciiCount];

    private readonly int _classCount;

    /// <summary>
    /// The state number a state and an ASCII class lead to, at <c>state * _classCount + class</c>,
    /// or -1 when no transition takes the class.
    /// </summary>
    private readonly short[] _asciiNext;

    internal LexerDfa(int[] table)
    {
        _table = table;
        _offsets = ReadStateOffsets(table);
        _accepts = new int[_offsets.Length];
        for (var state = 0; state < _offsets.Length; state++)
            _accepts[state] = table[_offsets[state]];

        var columns = new short[AsciiCount][];
        for (var c = 0; c < AsciiCount; c++)
        {
            var column = new short[_offsets.Length];
            for (var state = 0; state < _offsets.Length; state++)
                column[state] = (short)SearchTransition(state, c);

            columns[c] = column;
        }

        var classColumns = new List<short[]>();
        for (var c = 0; c < AsciiCount; c++)
        {
            var classId = classColumns.FindIndex(column => column.AsSpan().SequenceEqual(columns[c]));
            if (classId < 0)
            {
                classId = classColumns.Count;
                classColumns.Add(columns[c]);
            }

            _asciiClass[c] = checked((byte)classId);
        }

        _classCount = classColumns.Count;
        _asciiNext = new short[_offsets.Length * _classCount];
        for (var state = 0; state < _offsets.Length; state++)
        {
            for (var classId = 0; classId < _classCount; classId++)
                _asciiNext[state * _classCount + classId] = classColumns[classId][state];
        }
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
        if ((uint)codepoint < AsciiCount)
            return _asciiNext[state * _classCount + _asciiClass[codepoint]];

        return SearchTransition(state, codepoint);
    }

    private int SearchTransition(int state, int codepoint)
    {
        var table = _table;
        var offset = _offsets[state];
        var transitionCount = table[offset + 1];
        var pos = offset + 2;
        for (var t = 0; t < transitionCount; ++t)
        {
            var destination = table[pos];
            var rangeCount = table[pos + 1];
            pos += 2;
            for (var r = 0; r < rangeCount; ++r)
            {
                // Ranges of a transition are sorted, so a char below this one is below the rest.
                if (codepoint < table[pos])
                {
                    pos += (rangeCount - r) * 2;
                    break;
                }

                if (codepoint <= table[pos + 1])
                    return Array.BinarySearch(_offsets, destination);

                pos += 2;
            }
        }

        return -1;
    }

    /// <summary>
    /// Each table is in a class of its own, so a process that reads only A1 formulas doesn't build the R1C1 table.
    /// </summary>
    private static class A1Holder
    {
        internal static readonly LexerDfa Dfa = new(RolexA1Dfa.DfaTable);
    }

    private static class R1C1Holder
    {
        internal static readonly LexerDfa Dfa = new(RolexR1C1Dfa.DfaTable);
    }

    private static int[] ReadStateOffsets(int[] table)
    {
        var offsets = new List<int>();
        for (var pos = 0; pos < table.Length;)
        {
            offsets.Add(pos);
            var transitionCount = table[pos + 1];
            pos += 2;
            for (var t = 0; t < transitionCount; t++)
                pos += 2 + table[pos + 1] * 2;
        }

        return offsets.ToArray();
    }
}
