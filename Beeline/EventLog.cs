namespace Beeline;

/// <summary>
/// The log of what has happened since Beeline was started: startup, commands and file operations.
/// It is kept in memory, holding a limited number of lines (the oldest are removed when it is full), and is also
/// written to the file log.txt in the data directory, with the date, so it can be read after Beeline is closed.
/// When that file has grown large it is renamed log.old.txt at startup, and a new one is begun.
///
/// The log can be read by anyone at the screen (":log", and the file). For that reason the commands are logged by
/// name only: search texts and other things typed after a command are left out, and so is the text of files.
/// </summary>
internal static class EventLog
{
    /// <summary>
    /// The largest number of lines kept
    /// </summary>
    internal const int MaxLines = 1000;

    /// <summary>
    /// The file the log is written to, in the data directory
    /// </summary>
    internal const string FileName = "log.txt"; // English: the name of a file

    /// <summary>
    /// The earlier log, when the file had grown larger than MaxFileSize
    /// </summary>
    internal const string OldFileName = "log.old.txt"; // English: the name of a file

    internal const long MaxFileSize = 1024 * 1024;

    private const int MaxLineLength = 400;
    private static readonly List<string> Lines = [];

    // The file written to (null until the data directory is known), and the lines added before that
    private static string? _filePath;
    private static readonly List<string> Unwritten = [];

    // (a line can be added from another thread: the one that runs when Beeline is asked to stop, on Linux and macOS)
    private static readonly Lock Gate = new();

    internal static IReadOnlyList<string> All
    {
        get
        {
            // (a copy: a line can be added meanwhile, from the thread of a signal)
            lock (Gate) return [.. Lines];
        }
    }

    /// <summary>
    /// Add a line to the log (with the time)
    /// </summary>
    internal static void Add(string text)
    {
        text = text.Replace('\r', ' ').Replace('\n', ' ');
        if (text.Length > MaxLineLength) text = text[..MaxLineLength] + "...";
        // (taken in UTC, written in local time: the log is read by people)
        var now = IsoDateTime.Local(DateTime.UtcNow);
        var line = "[" + now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "] " + text;
        lock (Gate)
        {
            Write(now.ToString("yyyy-MM-dd ", System.Globalization.CultureInfo.InvariantCulture) + line);
            Lines.Add(line);
            if (Lines.Count > MaxLines) Lines.RemoveRange(0, Lines.Count - MaxLines);
        }
    }

    /// <summary>
    /// Write the log to a file from now on (log.txt in the data directory), beginning with the lines added
    /// before. A file that has grown larger than MaxFileSize is kept as log.old.txt (replacing the one before),
    /// and a new file is begun
    /// </summary>
    internal static void StartFile(string path)
    {
        lock (Gate) StartFileLocked(Path.GetFullPath(path));
    }

    private static void StartFileLocked(string path)
    {
        if (_filePath is not null && FileOperations.SamePath(_filePath, path)) return;
        _filePath = path;
        string? renamed = null;
        var old = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, OldFileName);
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length > MaxFileSize)
            {
                // (not through FileIo, which would log it before the lines that came before it)
                File.Move(path, old, true);
                renamed = "Rename: " + path + " -> " + old;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The log goes on in the file as it is
            renamed = "Rename: " + path + " -> " + old + " - FAILED: " + e.Message;
        }

        var earlier = new List<string>(Unwritten);
        Unwritten.Clear();
        foreach (var line in earlier) Write(line);
        if (renamed is not null) Add(DialogText.LogFile + renamed);
    }

    /// <summary>
    /// Stop writing the log to a file (for tests)
    /// </summary>
    internal static void StopFile()
    {
        lock (Gate)
        {
            _filePath = null;
            Unwritten.Clear();
        }
    }

    // Add a line (with the date) to the file, or keep it until there is one
    private static void Write(string line)
    {
        if (_filePath is null)
        {
            Unwritten.Add(line);
            if (Unwritten.Count > MaxLines) Unwritten.RemoveAt(0);
            return;
        }

        try
        {
            // (LF on all systems, as the other lists: a data directory used on two systems gets no mixed line ends)
            File.AppendAllText(_filePath, line + "\n", new System.Text.UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The log is still kept in memory
        }
    }

    /// <summary>
    /// What is logged for a command: its name only, without the lines it works on and what follows it.
    /// Search texts and the text of a replace command are never logged
    /// </summary>
    /// <param name="command">The command as typed, without the ":"</param>
    internal static string CommandName(string command)
    {
        command = command.Trim();
        // "+", "++", "-", "--" alone or with a number of steps ("+ 20"): the steps of peek in the shell (not lines);
        // "." the last peek again
        var first = command.Split(' ', 2)[0];
        // ("/storm": a search in the shell, never the text searched)
        if (first.Length > 1 && first[0] == '/' && Commands.IsKnown("/")) return "/";
        if (first is "+" or "++" or "-" or "--" or "." or "/" or "?" && Commands.IsKnown(first)) return first;
        // ("^" and "_": the top and the end of a peek, short programs)
        if (first is "^" or "_") return first;
        // ("+12 text", "+12! text" ...: a line of $file, never the text. "+5", "+12text" and "+. text" too)
        if (first.Length > 1 && first[0] == '+' && first != "++" && !char.IsLetter(first[1])) return "+";
        // The lines a command works on come first ("%", "2,5", "'<,'>")
        var start = 0;
        while (start < command.Length && !char.IsLetter(command[start])) start++;
        if (start >= command.Length) return command.Length > 0 ? "(number)" : string.Empty;
        var end = start;
        while (end < command.Length && (char.IsLetter(command[end]) || command[end] == '!')) end++;
        var name = command[start..end].ToLowerInvariant();
        // A command followed directly by its text, as in "s/old/new/"
        if (end < command.Length && !char.IsWhiteSpace(command[end])) name = name[..1];
        // Only the names of commands are logged: anything else typed on a command line (by mistake,
        // it could be text of a file) is not
        if (!Commands.IsKnown(name)) return "(not a command)";
        return name + (end < command.Length ? " ..." : string.Empty);
    }

    /// <summary>
    /// Log a command by its name
    /// </summary>
    /// <param name="where">Where the command was given (DialogText.LogShell)</param>
    /// <param name="command">The command as typed, without the ":"</param>
    internal static void AddCommand(string where, string command)
    {
        var name = CommandName(command);
        if (name.Length > 0) Add(where + ": :" + name);
    }

    internal static void Clear()
    {
        Lines.Clear();
    }

}
