namespace Beeline;

/// <summary>
/// The commands typed at the prompt, the newest first: Up and Down bring them back, and "again" lists them. They are
/// kept in memory while Beeline runs, and in a file too, as many as the setting commandhistory tells (see ShellHistory),
/// which forget deletes.
/// It does not touch the console, so it can be tested.
/// </summary>
internal static class CommandHistory
{
    /// <summary>
    /// The most commands kept, where "again" lists them and runs one again by its number: as many as are kept in the
    /// file (the setting commandhistory), or 50 when none are
    /// </summary>
    internal static int ShellMaxCount => Shell.HistoryCount > 0 ? Shell.HistoryCount : Shell.DefaultHistoryCount;

    private static readonly List<string> Commands = [];

    /// <summary>
    /// Keep a command typed. Given again, it is moved to the newest
    /// </summary>
    internal static void Add(string command)
    {
        command = command.Trim();
        if (command.Length == 0) return;
        Commands.Remove(command);
        Commands.Insert(0, command);
        var most = ShellMaxCount;
        if (Commands.Count > most) Commands.RemoveRange(most, Commands.Count - most);
    }

    /// <summary>
    /// The commands, the newest first
    /// </summary>
    internal static IReadOnlyList<string> Of()
    {
        // (no more than the setting keeps now, also when it was made lower since the last command)
        var most = ShellMaxCount;
        if (Commands.Count > most) Commands.RemoveRange(most, Commands.Count - most);
        return [.. Commands];
    }

    /// <summary>
    /// Forget all the commands ("forget")
    /// </summary>
    internal static void Clear() => Commands.Clear();
}

/// <summary>
/// Up and Down on one command line: the commands typed, the newest first. When something has been typed,
/// only the commands that start with it are brought back, and going down past the newest gives back what was typed
/// </summary>
internal sealed class CommandRecall
{
    private readonly IReadOnlyList<string> _commands; // As they were when the command line was opened
    private int _index = -1; // The command shown (-1: what was typed)
    private string _typed = string.Empty;

    internal CommandRecall()
    {
        _commands = CommandHistory.Of();
    }

    /// <summary>
    /// The command before the one shown (Up), or null if there is none. The text on the line is what the commands
    /// must start with
    /// </summary>
    internal string? Previous(string current)
    {
        if (_index < 0) _typed = current;
        for (var i = _index + 1; i < _commands.Count; i++)
        {
            if (!Matches(_commands[i])) continue;
            _index = i;
            return _commands[i];
        }

        return null;
    }

    /// <summary>
    /// The command after the one shown (Down); after the newest, what was typed. Null when nothing was brought back
    /// </summary>
    internal string? Next()
    {
        if (_index < 0) return null;
        for (var i = _index - 1; i >= 0; i--)
        {
            if (!Matches(_commands[i])) continue;
            _index = i;
            return _commands[i];
        }

        _index = -1;
        return _typed;
    }

    /// <summary>
    /// The line was changed by hand (typed, deleted, completed): Up starts from it again
    /// </summary>
    internal void Reset()
    {
        _index = -1;
    }

    private bool Matches(string command) => command.StartsWith(_typed, StringComparison.OrdinalIgnoreCase);
}
