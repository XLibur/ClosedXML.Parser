using JetBrains.Annotations;

namespace XLibur.Parser;

/// <summary>
/// Why a formula was refused. It says what a <see cref="ParsingException"/> says, for a caller that asked for a
/// result instead of an exception.
/// </summary>
/// <param name="Message">A description of the error, in English.</param>
/// <param name="Position">Zero-based char offset into the formula where parsing stopped. See
/// <see cref="ParsingException.Position"/>.</param>
[PublicAPI]
public readonly record struct ParsingError(string Message, int Position);
