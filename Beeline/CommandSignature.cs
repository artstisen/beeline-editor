namespace Beeline;

/// <summary>
/// What a command takes, and what it does besides showing: the forms it is typed in (each the text of its arguments,
/// see CommandArgument), whether it can change files of the user (not Beeline's own lists and settings), and whether it
/// can ask before it does. The short language (docs/command-language.md) turns a letter into a verbose command by its
/// signature
/// </summary>
internal sealed record CommandSignature(string Name, IReadOnlyList<string> Forms, bool ChangesFiles = false, bool Asks = false)
{
    /// <summary>
    /// The arguments of each form, in the order of the forms
    /// </summary>
    internal IReadOnlyList<IReadOnlyList<CommandArgument>> Arguments { get; } = [.. Forms.Select(CommandArgument.Parse)];
}
