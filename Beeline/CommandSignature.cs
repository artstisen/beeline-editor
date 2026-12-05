namespace Beeline;

/// <summary>
/// What a command takes, and what it does besides showing: the forms it is typed in (each the text of its arguments,
/// see CommandArgument), whether it can change files of the user (not Beeline's own lists and settings), and whether it
/// can ask a question before it does (ChoiceBox: yes or no, or a choice; not a line typed, which Esc leaves). The
/// short forms are turned into the verbose commands of these signatures (CommandLanguage.ShortForm), and CommandTests
/// checks that each has one
/// </summary>
internal sealed record CommandSignature(string Name, IReadOnlyList<string> Forms, bool ChangesFiles = false, bool Asks = false)
{
    /// <summary>
    /// The arguments of each form, in the order of the forms
    /// </summary>
    internal IReadOnlyList<IReadOnlyList<CommandArgument>> Arguments { get; } = [.. Forms.Select(CommandArgument.Parse)];
}
