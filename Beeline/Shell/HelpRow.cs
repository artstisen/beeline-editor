namespace Beeline;

/// <summary>
/// A row of help: a command (or a short form, a key, a name) and what it does. The row of a short form tells first
/// the verbose command it runs, and Code is the length of that command at the start of the text ("history: List the
/// files changed ..."): help shows the verbose command in the color of the commands
/// </summary>
internal readonly record struct HelpRow(string Command, string Text, int Code = 0)
{
    /// <summary>
    /// The verbose command a short form runs ("history"), or empty
    /// </summary>
    internal string Runs => Text[..Code];

    /// <summary>
    /// What the row does, without the verbose command before it ("List the files changed ...")
    /// </summary>
    internal string Does => Code > 0 ? Text[(Code + 2)..] : Text;
}
