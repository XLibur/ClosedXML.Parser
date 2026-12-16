namespace XLibur.Parser;

/// <summary>
/// A node of a formula being modified: where it lies in the original formula, and whether anything in it
/// changed. The text of a change is kept by <see cref="ModContext"/>.
/// </summary>
internal readonly struct TransformedSymbol
{
    private TransformedSymbol(SymbolRange range, bool isOriginal)
    {
        OriginalRange = range;
        IsOriginal = isOriginal;
    }

    /// <summary>
    /// Range of the symbol in original formula.
    /// </summary>
    internal SymbolRange OriginalRange { get; }

    internal bool IsOriginal { get; }

    public static TransformedSymbol CopyOriginal(SymbolRange range) => new(range, true);

    public static TransformedSymbol Changed(SymbolRange range) => new(range, false);
}
