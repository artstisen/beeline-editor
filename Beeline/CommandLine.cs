namespace Beeline;

/// <summary>
/// The parts of a command typed: its name (the first word) and what follows it
/// </summary>
internal static class CommandLine
{
    /// <summary>
    /// The first word of a command ("peek" for "peek notes.md")
    /// </summary>
    internal static string Name(string command)
    {
        var space = command.IndexOf(' ');
        return space < 0 ? command : command[..space];
    }

    /// <summary>
    /// The text after the first word of a command ("notes.md" for "peek notes.md")
    /// </summary>
    internal static string Argument(string command)
    {
        var space = command.IndexOf(' ');
        return space < 0 ? string.Empty : command[(space + 1)..].Trim();
    }
}
