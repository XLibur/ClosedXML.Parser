namespace XLibur.Parser.Rolex;

/// <summary>
/// A lexer DFA in a form fast to step through. The table Rolex emits finds a transition by searching
/// the ranges of a state one by one, and the start state alone has 78 of them. The DFA steps through a
/// dense table instead: a codepoint maps to its class, the codepoints every state treats alike, and a
/// state and a class to the next state.
/// </summary>
internal sealed class LexerDfa
{
    private const int AsciiCount = 128;

    internal static LexerDfa A1 => A1Holder.Dfa;

    internal static LexerDfa R1C1 => R1C1Holder.Dfa;

    private readonly int[] _accepts;

    private readonly byte[] _asciiClass = new byte[AsciiCount];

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

    /// <param name="table">
    /// The table in the flat layout Rolex emits. A state starts at an offset and holds its accept
    /// symbol (-1 for none), its transition count, then each transition as a destination offset, a
    /// range count and that many (min, max) pairs, sorted by min. The start state is at offset 0.
    /// </param>
    internal LexerDfa(int[] table)
    {
        // States are numbered in the order they lie in the table, so the offsets are sorted.
        var offsets = ReadStateOffsets(table);
        _accepts = new int[offsets.Length];
        for (var state = 0; state < offsets.Length; state++)
            _accepts[state] = table[offsets[state]];

        _runStarts = ReadRunStarts(table, offsets);
        _runClass = new byte[_runStarts.Length];
        var columns = ReadColumns(table, offsets);
        var classColumns = new List<short[]>();
        for (var i = 0; i < columns.Length; i++)
        {
            var column = columns[i];
            var classId = classColumns.FindIndex(other => other.AsSpan().SequenceEqual(column));
            if (classId < 0)
            {
                classId = classColumns.Count;
                classColumns.Add(column);
            }

            if (i < AsciiCount)
                _asciiClass[i] = checked((byte)classId);
            else
                _runClass[i - AsciiCount] = checked((byte)classId);
        }

        _classCount = classColumns.Count;
        _next = JoinColumns(classColumns, offsets.Length);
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
    /// The state each state goes to, or -1: a column for each ASCII char, then one for each run.
    /// </summary>
    private short[][] ReadColumns(int[] table, int[] offsets)
    {
        var columns = new short[AsciiCount + _runStarts.Length][];
        for (var i = 0; i < columns.Length; i++)
        {
            columns[i] = new short[offsets.Length];
            columns[i].AsSpan().Fill(-1);
        }

        for (var state = 0; state < offsets.Length; state++)
        {
            var pos = offsets[state] + 2;
            for (var t = 0; t < table[offsets[state] + 1]; t++)
            {
                var next = (short)Array.BinarySearch(offsets, table[pos]);
                var rangesEnd = pos + 2 + table[pos + 1] * 2;
                for (pos += 2; pos < rangesEnd; pos += 2)
                {
                    var last = ColumnOf(table[pos + 1]);
                    for (var i = ColumnOf(table[pos]); i <= last; i++)
                        columns[i][state] = next;
                }
            }
        }

        return columns;

        int ColumnOf(int codepoint) => codepoint < AsciiCount ? codepoint : AsciiCount + RunOf(codepoint);
    }

    private static short[] JoinColumns(List<short[]> columns, int stateCount)
    {
        var rows = new short[stateCount * columns.Count];
        for (var classId = 0; classId < columns.Count; classId++)
        {
            var column = columns[classId];
            for (var state = 0; state < column.Length; state++)
                rows[state * columns.Count + classId] = column[state];
        }

        return rows;
    }

    /// <summary>
    /// A run can only start where a range of some transition starts, or right after one ends.
    /// </summary>
    private static int[] ReadRunStarts(int[] table, int[] offsets)
    {
        var starts = new List<int> { AsciiCount };
        foreach (var offset in offsets)
        {
            var pos = offset + 2;
            for (var t = 0; t < table[offset + 1]; t++)
            {
                var rangesEnd = pos + 2 + table[pos + 1] * 2;
                for (pos += 2; pos < rangesEnd; pos += 2)
                {
                    AddStart(table[pos]);
                    AddStart(table[pos + 1] + 1);
                }
            }
        }

        starts.Sort();
        return starts.ToArray();

        void AddStart(int codepoint)
        {
            if (codepoint > AsciiCount && !starts.Contains(codepoint))
                starts.Add(codepoint);
        }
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
