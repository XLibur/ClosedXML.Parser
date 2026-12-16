namespace XLibur.Parser;

/// <summary>
/// The strings a thread recently made of names in formulas. A workbook names the same few sheets,
/// tables and columns over and over, so a name read again comes back as the string made the first
/// time instead of a new copy of it.
/// </summary>
internal static class StringCache
{
    internal const int SlotCount = 64;

    /// <summary>
    /// The longest text kept. A sheet name is at most 31 characters, and a longer text is rarely
    /// a name used again.
    /// </summary>
    private const int MaxLength = 64;

    [ThreadStatic]
    private static string?[]? t_slots;

    /// <summary>
    /// A string equal to <paramref name="text"/>.
    /// </summary>
    internal static string Get(ReadOnlySpan<char> text)
    {
        if (text.Length is 0 or > MaxLength)
            return text.ToString();

        var slots = t_slots ??= new string?[SlotCount];
        var slot = SlotOf(text);
        var cached = slots[slot];
        if (cached is not null && text.SequenceEqual(cached.AsSpan()))
            return cached;

        var created = text.ToString();
        slots[slot] = created;
        return created;
    }

    internal static int SlotOf(ReadOnlySpan<char> text) => (text.Length * 31 + text[0] * 7 + text[text.Length - 1]) & (SlotCount - 1);
}
