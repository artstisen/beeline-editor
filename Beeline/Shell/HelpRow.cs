namespace Beeline;

/// <summary>
/// A row of help: a command (or a short form, a key, a name) and what it does. The row of a short form also tells the
/// verbose command it runs (Runs), which help shows before what it does, in the color of the commands: "history: List
/// the files changed ..."
/// </summary>
internal readonly record struct HelpRow(string Command, string Does, string Runs = "")
{
    /// <summary>
    /// What help shows beside the command: the verbose command a short form runs and what it does, or what it does
    /// </summary>
    internal string Text => Runs.Length > 0 ? Runs + ": " + Does : Does;
}
