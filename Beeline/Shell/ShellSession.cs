namespace Beeline;

/// <summary>
/// A shell: the commands read from a reader (the terminal, a file of commands, or a test), and what they show written
/// to a writer, as lines of text. It keeps the directory it is in and the last list shown (its rows are numbered:
/// "open 3"). The commands are run in ShellCommands.cs (Execute, RunCommand), and written in the other parts of this
/// class (ShellFiles, ShellText, ShellLines, ShellRun ...); the questions of Beeline (ChoiceBox) are asked here, on
/// lines
/// </summary>
internal sealed partial class ShellSession
{
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly TextWriter _errors;

    /// <summary>
    /// A row of a list shown: a file or a directory
    /// </summary>
    // (Found: the text a line of it was found by, with find -t: "peek 3" shows that line, marked; Expression: the text
    // is a regular expression, find -x; Window: a peek of recent, shown by "open 10" and "peek 10")
    internal sealed record Item(string Path, bool IsDirectory, (int Line, int Column)? At = null, string? Found = null,
        bool Expression = false, PeekMarks.Window? Window = null);

    /// <summary>
    /// The shell runs in the window (a terminal in the terminal version): a prompt is shown, and questions are asked.
    /// Else the commands are read from a script (the tests): no prompt, and a question gets the safe answer (no), or
    /// yes when the session is made with "yes"
    /// </summary>
    internal bool Terminal { get; }

    /// <summary>
    /// "clip" can send to the system clipboard (through the window). False for a script of the tests: "clip" then
    /// uses the paste bin only
    /// </summary>
    internal bool Clipboard { get; init; }

    private readonly bool _yes;

    /// <summary>
    /// The directory the shell is in (a path that is not full is taken from it)
    /// </summary>
    internal string Directory { get; private set; }

    /// <summary>
    /// The rows of the last list shown (a number given to a command is a row of it, from 1)
    /// </summary>
    internal List<Item> LastList
    {
        get => _lastList;
        private set
        {
            // The file of "again edit" ($cmd): not a file worked on. The last list, $file and $line stay as they
            // were (a $line set by the command is put back when it ends)
            if (value is [{ IsDirectory: false } scratch] && IsCommandsFile(scratch.Path))
            {
                _commandsTouched = true;
                return;
            }

            // (a line found is a row of find -t only: a command that works on the file makes it a file again)
            _lastList = [.. value.Select(item => item.Found is null && item.Window is null ? item : item with { Found = null, Window = null })];
            _listName = null;
            _listShown = true;
            _otherList = null;
            // One file: one a command worked on (peek, insert, new ...): $file, and $line the line it worked on. A
            // command on the same file without a line (format, trim, undo) keeps the line; another file without one
            // (made, copied) has none
            if (value is [{ IsDirectory: false } one])
            {
                var path = Path.GetFullPath(one.Path);
                if (one.At is { } at) _line = at.Line;
                else if (_file is null || !FileOperations.NameComparer.Equals(_file, path)) _line = null;
                _file = path;
            }
        }
    }

    // A list shown (ls, fav, find ...): the last list, but $file stays the file worked on last
    // (with the name of the list: "recent", "ls novel")
    private void ShowRows(List<Item> rows, string name)
    {
        // (another list: a number after spell is no longer a row of the list of spell, which spell sets again after this)
        _spellRows = null;
        _lastList = rows;
        _listName = name;
        _listShown = true;
        _otherList = null;
    }

    // $file: the file the last command worked on (null: none yet)
    private string? _file;

    // $line: the line of $file the last command worked on (null: none, as after "file plot.md"; 0: the top of a file
    // made with "new"). With $file it is "@": "word @ 9 replace wish"
    private int? _line;

    // The line of $file for $line and "@": the line the last command worked on, else none
    private int? FileLine
    {
        get
        {
            if (_file is null) return null;
            return _line;
        }
    }

    /// <summary>
    /// $line as the commands set it (null: none), kept with $file when
    /// the shell is left (lastline)
    /// </summary>
    internal int? WorkedLine => _line;

    // The files the command running now has changed, for the history (see LatestChanged)
    private List<string> _changedFiles = [];

    /// <summary>
    /// $file: the file the last command worked on (null: none yet), kept when the shell is left (lastfile)
    /// </summary>
    internal string? WorkedFile => _file;

    private List<Item> _lastList = [];
    private string? _listName; // The name of the list shown ("ls novel"); null: the files a command worked on
    private bool _listShown; // A list has been shown (its rows can be empty)

    // The command that showed a numbered list since the last list, when its rows are not files ("peek saved", "again",
    // "changes", "preset"; null: none). The rows of the last list are still taken: it only tells what takes a row, when a number is
    // not a row of the last list
    private string? _otherList;

    /// <summary>
    /// Clears the screen of the terminal ("clear"): set by the shell of the terminal (a test, or commands read from a
    /// file, have no screen to clear)
    /// </summary>
    internal Action? ClearScreen { get; init; }

    /// <summary>
    /// Told when the shell starts (the start directory set is not there)
    /// </summary>
    internal string? StartNote { get; init; }

    /// <summary>
    /// The files Beeline was started with ("Beeline notes.md +12"): opened when the shell starts (null: none)
    /// </summary>
    internal StartFiles.Start? Started { get; init; }

    /// <summary>
    /// Where the prompt and the line typed are written, when it is not where the commands write (the window of Beeline:
    /// its last row). Null: the output of the commands
    /// </summary>
    internal TextWriter? PromptOutput { get; init; }

    /// <summary>
    /// Shows the lines above the prompt (the info line, the path line) apart from the output (the window of Beeline: in
    /// its lower part, under the line across it). Null: they are written as lines of the output, with the separator above
    /// </summary>
    internal Action<IReadOnlyList<string>>? ShowPromptLines { get; init; }

    /// <summary>
    /// Shows the directory of the prompt where the window keeps it, in its title, at each prompt (null: nowhere)
    /// </summary>
    internal Action<string>? ShowDirectory { get; init; }

    /// <summary>
    /// Shows what the last list is ("list: recent (20)") where the window keeps it, at each prompt (null: nowhere)
    /// </summary>
    internal Action<string>? ShowList { get; init; }

    /// <summary>
    /// Shows how far a long task is ("search: 1200/4380") where the window has room for it: on the line across it, or
    /// before the prompt (the text, and the prompt). Null text: done. Null: nowhere (what is written is the same)
    /// </summary>
    internal Action<string?, string>? ShowProgress { get; init; }

    /// <summary>
    /// True when a key that stops a long task (Esc, Ctrl+C) was typed meanwhile: it is taken, and the keys typed around it
    /// are left (null: no key stops a task)
    /// </summary>
    internal Func<bool>? StopRequested { get; init; }

    /// <summary>
    /// How often a long task looks for a key that stops it and shows how far it is, and how long it runs before the window
    /// shows it, so a short one shows nothing (in milliseconds; 0 in tests)
    /// </summary>
    internal int ProgressEvery { get; init; } = 100;

    internal int ProgressAfter { get; init; } = 300;

    /// <summary>
    /// Shows a line typed (with its prompt) in the output after Enter, when the prompt is written apart from it
    /// (PromptOutput). Null: the line typed is already there
    /// </summary>
    internal Action<string>? ShowTyped { get; init; }

    /// <summary>
    /// A command typed at the prompt, before it is shown (ShowTyped): the window starts what the command shows under the
    /// prompt when the prompt is at the top (setting prompttop). Null: the lines go on
    /// </summary>
    internal Action? StartCommand { get; init; }

    /// <summary>
    /// Shows a line with the styles of its chars: a line of a file that a peek shows, or a row of help (the window of
    /// Beeline colors the text, and wraps a long line of a peek at a blank, setting "peekwrap"). Null: it is written
    /// as a line of the output, the same text without the colors
    /// </summary>
    internal Action<StyledLine>? ShowStyledLine { get; init; }

    /// <summary>
    /// Shows the mode of the line typed (setting "editmode" vim) and the part of it selected in Visual mode (the window
    /// of Beeline: the shape of the cursor, the selection in reverse). Null: nothing shown
    /// </summary>
    internal Action<VimMode, (int From, int To)?>? ShowLineMode { get; init; }

    /// <summary>
    /// True when the key read last came from a paste, not typed (the window of Beeline), so a paste in Normal mode goes
    /// in as text. Null: a paste is taken as keys
    /// </summary>
    internal Func<bool>? KeyPasted { get; init; }

    /// <summary>
    /// The size of the window of the terminal (columns, rows), for the pages of what a command shows: null (or no
    /// rows) when it is not known, and nothing is paged. Set by the shell of the terminal
    /// </summary>
    internal Func<(int Width, int Height)?>? WindowSize { get; init; }

    /// <summary>
    /// Reads the key at the pause after a page (null: no pages). Set by the shell of the terminal
    /// </summary>
    internal Func<ConsoleKeyInfo>? ReadKey { get; init; }

    private ShellLineReader? _lineReader; // The line read key by key, with Tab and Up (null: a line as typed)

    /// <summary>
    /// Read the lines key by key (setting "completion"): Tab completes, Up and Down bring back the commands typed
    /// before, and Left, Right, Backspace ... edit the line
    /// </summary>
    internal void ReadLinesWith(Func<ConsoleKeyInfo> readKey, Func<int> width)
    {
        var completion = new ShellCompletion(() => Directory, PathOf) { FileOf = CompletionFile };
        _lineReader = new ShellLineReader(readKey, PromptOutput ?? _output, width, completion.Next)
        {
            ShowMode = ShowLineMode,
            KeyPasted = KeyPasted
        };
    }

    private int _rows; // The rows written on the page (since the command was typed, or the last pause)
    private bool _stopped; // "q" at a pause: the rest of what the command shows is not written

    /// <summary>
    /// The number of commands that failed (from a file, the exit code is 1 when there were any)
    /// </summary>
    internal int Failures { get; private set; }

    // The splash screen is written now: not in pages
    private bool _splash;

    /// <summary>
    /// The number of questions answered no (ChoiceBox.Confirm, and Cancel for the buffer): a short program stops at one, as
    /// at a command that failed
    /// </summary>
    internal int Declined { get; private set; }

    /// <summary>
    /// A question was answered no (or cancelled): counted for a short program, which stops at it
    /// </summary>
    internal void CountDeclined() => Declined++;

    internal ShellSession(TextReader input, TextWriter output, TextWriter errors, string directory, bool terminal,
        bool yes = false)
    {
        _input = input;
        _output = output;
        _errors = errors;
        Directory = Path.GetFullPath(directory);
        // $pwd and $file: of this shell
        ShellRegisters.DirectorySource = () => Directory;
        ShellRegisters.FileSource = () => _file;
        ShellRegisters.NavSource = NavValue;
        ShellRegisters.GrabSource = GrabValue;
        ShellRegisters.SplitSource = SplitValue;
        ShellRegisters.LineSource = () => FileLine;
        ShellRegisters.TagSource = () => _tag;
        ShellRegisters.CursorSource = CursorValue;
        ShellRegisters.SelectionSource = SelectionValue;
        ShellRegisters.SelectedSource = SelectedValue;
        ShellRegisters.PreviousSource = () => _previousDirectory;
        ShellRegisters.CommandsSource = () => CommandsFileNow;
        Terminal = terminal;
        _yes = yes;
        // $file of the shell left last, while the file is there (typed in at the prompt: not for a script of the
        // tests, which does only what it says)
        if (terminal && Shell.LastFile.Length > 0 && Path.IsPathFullyQualified(Shell.LastFile) &&
            FileOperations.IsFileThere(Shell.LastFile))
        {
            _file = Path.GetFullPath(Shell.LastFile);
            // $line too, while the file has that line
            if (Shell.LastLine is { } kept && LineCount(_file).Count is { } count && kept <= count) _line = kept;
        }

        // The window of the last peek of the shell left last, so "." and "+" go on from it
        if (terminal) RestoreLastPeek();
    }

    // The splash screen when Beeline starts at a terminal (the setting splash): the name in letters of lines, with no
    // blank lines around it. Not in a window narrower than the letters: their rows are not broken
    private void ShowLogo()
    {
        string[] rows =
        [
            // English: a bee seen from above (as the icon), and the name of the program, drawn
            @" ._\ /_.   ___ ___ ___ _    ___ _  _ ___",
            @" \_|""|_/  | _ ) __| __| |  |_ _| \| | __|",
            @" /_|=|_\  | _ \ _|| _|| |__ | || .` | _|",
            @"   \_/    |___/___|___|____|___|_|\_|___|"
        ];
        // (the last column of the window is not used)
        if (WindowSize?.Invoke() is { } size && size.Width - 1 < rows.Max(TextMetrics.WidthOf)) return;
        foreach (var row in rows) Line(row.TrimEnd());
    }

    /// <summary>
    /// Read and run the commands until "exit", or the end of the input
    /// </summary>
    /// <returns>The exit code: 1 if a command read from a file failed, else 0</returns>
    internal int Run()
    {
        EventLog.Add(DialogText.LogShell + ": started"); // English: the log
        ShellRegisters.Load();
        if (Terminal)
        {
            if (Shell.Logo)
            {
                // (not in pages: the start never waits for a key, also in a low window, where the top is scrolled away)
                _splash = true;
                ShowLogo();
                // (broken between words in a narrow window)
                WrappedLines(Lang.F("Line Editor {0}", DialogText.ApplicationVersion));
                // (the commands in a column, in the color of the commands, as help shows them)
                CommandRows(
                [
                    new("help", Lang.T("Help overview")),
                    new("set", Lang.T("List settings")),
                    new("set prompt mode", Lang.T("Change a setting")),
                    new("exit", Lang.T("Leave Beeline"))
                ], string.Empty);
                _splash = false;
            }
            else
            {
                // (broken between words in a narrow window)
                WrappedLines(Lang.F("{0} {1}: help shows the help overview, exit leaves", DialogText.ApplicationName,
                    DialogText.ApplicationVersion));
            }
        }

        if (StartNote is not null)
        {
            if (Terminal) Line(StartNote);
            else _errors.WriteLine(StartNote);
        }

        // (a buffer with changes not written, from the last time: told; none there: an empty one made, the setting
        // startbuffer)
        if (Terminal)
        {
            TellBufferAtStart();
            StartBuffer();
        }

        if (Started is { Files.Count: > 0 } started) Guarded("open", () => OpenStarted(started));
        // (a line, and no file to open at it)
        else if (Started is { Line: { } line }) Error(Lang.F("+{0} was given without a file: Beeline notes.md +{0}", line));

        // The commands typed in the shells before, for Up, Down and again (only at a terminal: typed)
        if (Terminal) ShellHistory.Load();
        var endedBefore = false;
        while (true)
        {
            // (the info line and the path line above the prompt, at a terminal: on a page of their own, so a "q" at
            // the pause of the command before does not leave them out, and they never bring a pause of their own)
            if (Terminal)
            {
                KeepPeeksLeft();
                NewPage(0);
                PromptLines();
            }

            // (a line taken to the prompt by get $out: there to edit and run; Ctrl+C drops it)
            string? line;
            if (_nextLine is { } next)
            {
                _nextLine = null;
                line = ReadAtPrompt(Prompt(), false, next, out var dropped);
                if (dropped) continue;
            }
            else
            {
                line = ReadAtPrompt(Prompt(), false);
            }

            // (the end of the input: Ctrl+D, the end of the file: leave)
            if (line is null)
            {
                // (with changes not written in the buffer: asked first, as exit asks. The end of the input again,
                // right after, leaves: Ctrl+D twice, or input that has ended, so it is never asked for ever)
                if (endedBefore || MayLeave()) break;
                endedBefore = true;
                continue;
            }

            endedBefore = false;

            // (typed at the prompt: kept for Up and Down, and "again"; read from a file or a pipe: not. Typed with a
            // blank in front: not kept, as in bash)
            _typed = Terminal;
            _notKept = line.Length > 0 && char.IsWhiteSpace(line[0]);
            // (Enter on an empty line right after a peek: the window moved on, and with Shift back up; setting peekenter)
            if (Terminal && line.Trim().Length == 0 && Shell.PeekEnter && _peekShown)
            {
                NewPage();
                if (!KeepingOut(() => AroundCommand(() => Guarded("peek", () =>
                    {
                        if (LineEditing && _lineReader.ShiftEnter) PeekBackUp();
                        else PeekOn();
                        return true;
                    })))) break;
                continue;
            }

            if (!KeepingOut(() => AroundCommand(() => RunLine(line)))) break;
            if (_inputExpected) SkipInputText();
        }

        EventLog.Add(DialogText.LogShell + ": left"); // English: the log
        return !Terminal && Failures > 0 ? 1 : 0;
    }

    // The line run now was typed at the prompt (in a terminal): it is kept for Up and Down, and for "again"
    private bool _typed;

    // The command run is "input before" (or i): before $line, or at the top of a file without a place
    private bool _inputBefore;

    // The most lines $out keeps: the last of them, as the scrollback of the window keeps its last rows
    internal const int OutLines = 10000;

    // The lines written by the command run now, for $out (null: none is run from the prompt)
    private List<string>? _outNow;

    // The command run now is get $out: $out stays as it was, the lines it brings
    private bool _keepOut;

    // A line taken to the prompt by get $out, to edit and run (null: none)
    private string? _nextLine;

    /// <summary>
    /// Runs a command typed at the prompt, and false when the shell ends after it (in the window: closed while the
    /// command ran, which ends it first, so a directory copied or moved is never left half done). Without it the
    /// command is run as it is
    /// </summary>
    internal Func<Func<bool>, bool> AroundCommand { get; init; } = run => run();

    // A command run from the prompt: the lines it writes kept in $out after it, when it writes any (one that writes none,
    // as cd, leaves $out as it was)
    private bool KeepingOut(Func<bool> run)
    {
        _outNow = [];
        _keepOut = false;
        try
        {
            return run();
        }
        finally
        {
            KeptAsOut(_outNow);
            _outNow = null;
        }
    }

    // A command of a script for run: the lines it writes are $out after it, as for a command typed, so the next command
    // of the script takes them ($out[3]); they are also kept for the run as a whole, which is $out after the run
    private bool KeepingOutOfScript(Func<bool> run)
    {
        var (outer, keepOuter) = (_outNow, _keepOut);
        (_outNow, _keepOut) = ([], false);
        try
        {
            return run();
        }
        finally
        {
            var lines = KeptAsOut(_outNow);
            (_outNow, _keepOut) = (outer, keepOuter);
            if (lines is not null) KeepWritten(lines);
        }
    }

    // The lines a command wrote made $out, when it wrote any and was not get $out; the text of them (null: none)
    private string? KeptAsOut(List<string> written)
    {
        if (written.Count == 0) return null;
        var lines = string.Join("\n", written);
        if (!_keepOut) ShellRegisters.Out = lines;
        return lines;
    }

    // A line written, kept for $out (a text of several lines as its lines)
    private void KeepWritten(string text)
    {
        if (_outNow is null) return;
        foreach (var part in text.Split('\n'))
        {
            if (_outNow.Count == OutLines) _outNow.RemoveAt(0);
            _outNow.Add(part.TrimEnd('\r'));
        }
    }

    // In a run: the next line of the script, for input (null: the end of it)
    private Func<string?>? _runNext;

    // A line of text for input: from the script of a run (its lines, as LinesOfText made them), or read as a command
    // is read, but without Tab and Up (it is text) and kept nowhere. Null at the end of the input (Ctrl+D, the end of
    // a file or a pipe, the end of the script)
    // "normalAt": with the keys of Vim, the line starts in Normal mode at that column (input gone back to its prompt
    // with j)
    private string? ReadText(string prompt, int? normalAt = null) =>
        _runNext is not null ? _runNext() : ReadAtPrompt(prompt, true, null, out _, normalAt);

    // The last line of text read ended with o (true: a new line below it) or O (false: above it) in Normal mode (the
    // keys of Vim). Null when it ended otherwise
    private bool? LineOpen =>
        _runNext is null && LineEditing && _lineReader.Opened != 0 ? _lineReader.Opened > 0 : null;

    // The last line of text read ended with k or j in Normal mode (the keys of Vim): the lines to go up (less than 0) or
    // down, and the column of the cursor, for the line gone to. Null when it ended otherwise (Enter)
    private (int Lines, int Column)? LineMove =>
        _runNext is null && LineEditing && _lineReader.Moved != 0 ? (_lineReader.Moved, _lineReader.MovedColumn) : null;

    // Lines of a file are typed or edited (input, c, get): Shift+Enter breaks the line at the cursor. Not while a command is
    // typed, or the lines of $out are brought to the prompt
    private bool _breaksLines;

    // The last line of text read ended with Shift+Enter: the two lines it is broken into at the cursor, and where the
    // cursor is in the second. Null when it ended otherwise
    private (string First, string Second, int Cursor)? _lineBreak;

    // A line broken at the cursor, as "lines ... break" breaks it (no blanks left at the break, the second line with the
    // indent). At the start of the text a blank line goes above it, and at the end (of a line brought to the prompt; a new
    // line just ends there) one below it. "." and the dot commands, also after the text of a line brought back ("start"),
    // are never broken
    private static (string First, string Second, int Cursor)? BrokenAtCursor(string line, int at, bool broughtBack, string? start)
    {
        if (IsInputEnd(line) || line.TrimEnd() == ".." || InputDot(line) is not null) return null;
        if (broughtBack && start is not null && AppendedDot(line, start) is not null) return null;
        if (line[at..].Trim().Length == 0) return broughtBack ? (line, string.Empty, 0) : null;
        var indent = line.Length - line.TrimStart().Length;
        return LineWords.Broken(line, at) is { } parts ? (parts.First, parts.Second, indent) : (string.Empty, line, indent);
    }

    // Nothing read yet (the first line of a file of commands can start with a byte order mark)
    private bool _firstRead = true;

    // An input from a file of commands or a pipe has not read its lines of text: it was refused (no file, a place
    // that is not one)
    private bool _inputExpected;

    // How many blocks of lines of text are skipped then, each up to a line with only "." (more than one after a program
    // stopped before several commands that read lines)
    private int _inputBlocks = 1;

    // The lines of text of an input that was refused, from a file of commands or a pipe, skipped up to the line with
    // only "." (told), so none of them is run as a command. (In a run the script stops at the input refused)
    private void SkipInputText()
    {
        _inputExpected = false;
        Error(Lang.T("The lines of text after it are skipped, up to the line with only ."));
        for (var block = 0; block < _inputBlocks; block++)
        {
            while (ReadText(string.Empty) is { } line && !IsInputEnd(line))
            {
            }
        }

        _inputBlocks = 1;
    }

    // The line reader is used: at a terminal, with the setting completion on (followed at once)
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(_lineReader))]
    private bool LineEditing => _lineReader is not null && Shell.Completion;

    // A line read after a prompt: a command ("text" false: Tab and Up complete and recall), or a line of text for
    // input. With the line reader at a terminal, or from the input (a file, a pipe, or a terminal without it). Ctrl+C
    // drops the line typed, and another is read; null at the end of the input (Ctrl+D, the end of the file)
    private string? ReadAtPrompt(string prompt, bool text) => ReadAtPrompt(prompt, text, null, out _);

    /// <summary>
    /// A line typed with its new tabs made blanks up to the tab stops (setting tabspaces). A line taken back to edit
    /// ("start": input -e, .e) keeps the tabs it had: only the part between what is the same at its start and at its
    /// end, the part changed, has its tabs made blanks, so a tab-indented file (a Makefile) keeps its tabs
    /// </summary>
    /// <param name="line">The line typed</param>
    /// <param name="start">The line it was before (null: a new one)</param>
    /// <param name="before">Only the tabs before this place (a char index; null: all)</param>
    internal static string TypedTabsToBlanks(string line, string? start, int? before = null)
    {
        if (!line.Contains('\t')) return line;
        if (string.IsNullOrEmpty(start)) return TextMetrics.TabsToBlanks(line, 0, before ?? line.Length, Shell.TabSpaces);
        var same = 0;
        while (same < line.Length && same < start.Length && line[same] == start[same]) same++;
        var end = 0;
        while (end < line.Length - same && end < start.Length - same && line[^(end + 1)] == start[^(end + 1)]) end++;
        var until = Math.Min(line.Length - end, before ?? line.Length);
        return until <= same ? line : TextMetrics.TabsToBlanks(line, same, until, Shell.TabSpaces);
    }

    // A line of input taken back to edit (.e, .u): read with the text to start from. Null at the end of the input, or
    // after Ctrl+C ("dropped": the line stays as it was)
    private string? ReadEdited(string prompt, string start, out bool dropped, int? normalAt = null, int? cursorAt = null) =>
        ReadAtPrompt(prompt, true, start, out dropped, normalAt, true, cursorAt);

    // (a line to edit: "start", which Ctrl+C drops, ending the reading; without line editing it is shown above the
    // prompt, to be typed again)
    private string? ReadAtPrompt(string prompt, bool text, string? start, out bool dropped, int? normalAt = null,
        bool broughtBack = false, int? cursorAt = null)
    {
        dropped = false;
        _lineBreak = null;
        while (true)
        {
            string? line;
            if (LineEditing)
            {
                line = _lineReader.Read(prompt, text, start ?? string.Empty, normalAt, broughtBack, cursorAt);
                if (_lineReader.Dropped)
                {
                    // (the line dropped, the next one starts anew, in Insert mode)
                    normalAt = null;
                    if (start is null) continue;
                    dropped = true;
                    return null;
                }

                // (the end of the input: the line reader has ended the line, and took Ctrl+C itself, as a key)
                if (line is null) return null;
            }
            else
            {
                if (Terminal)
                {
                    if (start is not null) _output.WriteLine(start);
                    var promptOutput = PromptOutput ?? _output;
                    promptOutput.Write(PromptShown(prompt));
                    promptOutput.Flush();
                }

                line = _input.ReadLine();
                // (a file of commands saved with a byte order mark, as Notepad and PowerShell save it)
                if (_firstRead && line is not null) line = line.TrimStart('\uFEFF');
            }

            _firstRead = false;
            // A line of text typed at a terminal: the tabs typed or pasted made blanks up to the tab stops (setting
            // tabspaces), as the line reader showed them (without it, setting completion off, the terminal shows a tab
            // itself, often 8 wide). Lines of a script are put in as they are
            if (line is not null && text && Terminal)
            {
                var read = line;
                line = TypedTabsToBlanks(read, start);
                // (the place of the cursor in the line as it is now: the blanks of the tabs before it counted)
                if (_breaksLines && LineEditing && _lineReader.ShiftEnter)
                {
                    var after = TypedTabsToBlanks(read, start, _lineReader.EnteredAt).Length - read.Length;
                    _lineBreak = BrokenAtCursor(line, _lineReader.EnteredAt + after, broughtBack, start);
                }
            }

            // (a command typed, not a line of text or an answer: the window can start what it shows at a new place)
            if (line is not null && Terminal && !text && line.Trim().Length > 0) StartCommand?.Invoke();
            // (broken: the line above the break, as the rest is brought to the prompt)
            if (line is not null && Terminal) ShowTyped?.Invoke(PromptShown(prompt) + (_lineBreak?.First ?? line));
            if (line is not null) return line;
            if (Terminal) _output.WriteLine();
            return null;
        }
    }

    // The line run now was typed with a blank in front: not kept, neither for Up and "again" nor in the file
    private bool _notKept;

    // A command typed, run: one that fails in a way no command expects (a bug) is told, and the shell goes on
    private bool RunLine(string line)
    {
        // (a command shows a peek window, or not; a line refused before it runs neither: Enter after it does nothing)
        _peekShown = false;
        return Guarded(EventLog.CommandName(line), () => Execute(line));
    }

    // Something run at the prompt (a command, Enter after a peek): a failure no command expects (a bug) is told and
    // logged by the name of the command, and the shell goes on
    private bool Guarded(string name, Func<bool> run)
    {
        try
        {
            return run();
        }
        // (not when the window was closed while a key was awaited: Beeline ends, and the commands of a run do not go on)
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Error(Lang.F("The command failed: {0}", e.Message));
            // English: the log (the kind of failure, never what was typed after the command)
            EventLog.Add(DialogText.LogShell + ": " + name + " failed: " + e.GetType().Name);
            return true;
        }
    }

    /// <summary>
    /// The prompt: the directory (in the home directory: from "~"; with the setting shortprompt, the first part and the
    /// last: "~/../Folder"), and "[$buffer*]" while the buffer has changes not written. Nothing before it: the window
    /// tells that it is Beeline, and the line typed has the room
    /// </summary>
    internal string Prompt()
    {
        // (Beeline's own files not protected, protect off: not forgotten. English in all languages, as the rest of the
        // prompt)
        var marks = BufferMark + (FileRules.Unprotected ? " [unprotected]" : string.Empty);
        return Shell.PromptForm switch
        {
            // (a control char in the name of a folder, as Linux and macOS allow, as "?": never the mark of the mode)
            Shell.FullPromptForm => OnOneLine(FromHome(Directory)) + marks + "> ",
            // (the mode, as the line read shows it: with the keys of Vim, else Insert always, and told by nothing)
            // (the keys of Vim, read key by key: with the setting completion off the line is read whole, in Insert mode)
            Shell.ModePromptForm when Shell.EditMode == Shell.VimEditMode && Shell.Completion => "[" + ShellLineReader.ModeMark + "]" + marks.TrimStart() + "> ",
            Shell.ModePromptForm or Shell.ArrowPromptForm => marks.TrimStart() + "> ",
            // (nothing but the cursor, or the marks when there are any)
            Shell.NoPromptForm => marks.Length > 0 ? marks.TrimStart() + " " : string.Empty,
            _ => OnOneLine(PromptPath(Directory)) + marks + "> "
        };
    }

    // The prompt as it was when the line was typed: the mode of the line read in it (setting prompt mode)
    private string PromptShown(string prompt) => ShellLineReader.WithMode(prompt, _lineReader?.Mode ?? VimMode.Insert);

    /// <summary>
    /// A directory as the short prompt shows it: from "~" or the root, and only the last folder after "..", when there
    /// are more ("~/Documents/Notes/Plot" is "~/../Plot"; "~/Documents" and "C:/Writing" stay). With "/" on every
    /// system: it is no path to copy (".." stands for the folders left out), and "/" is how paths are typed in Beeline
    /// everywhere. The whole paths (the path line, the messages) keep the separator of the system
    /// </summary>
    internal static string PromptPath(string path)
    {
        var shown = FromHome(path);
        var separator = Path.DirectorySeparatorChar;
        var (head, rest) = shown == "~" || shown.StartsWith("~" + separator, StringComparison.Ordinal)
            ? ("~", shown[1..])
            : (Path.GetPathRoot(shown) is { Length: > 0 } root ? (root.TrimEnd(separator), shown[root.Length..]) : ("", shown));
        var folders = rest.Split(separator, StringSplitOptions.RemoveEmptyEntries);
        var prompt = folders.Length <= 1 ? shown : head + separator + ".." + separator + folders[^1];
        return prompt.Replace(separator, '/');
    }

    // The lines above the prompt, at a terminal (the settings separator, infoline and pathline): a line of "_", what
    // @ and & stand for, and the whole path of the directory you are in. Each cut to the width of the window, so it
    // takes one row; the window of Beeline gets them whole and cuts them each time it draws them, so a window made
    // narrower or wider shows them at its width at once
    private void PromptLines()
    {
        var width = WindowColumns(DefaultColumns);
        var whole = ShowPromptLines is not null;
        List<string> lines = [];
        // (the parts of the setting infoline, in its order: "@ notes.md:43 | pb intro | & insert todo.md +7")
        if (Shell.InfoLine.Count > 0)
        {
            var info = string.Join(" | ", Shell.InfoLine.Select(InfoPart));
            lines.Add(whole ? info : TextMetrics.StartPart(info, width));
        }

        if (Shell.PathLine)
        {
            var path = FromHome(Directory);
            lines.Add(whole ? path : PathLineOf(path, width));
        }

        ShowList?.Invoke(ListShown());
        // (the title of the window: the directory, also when the prompt does not show it)
        ShowDirectory?.Invoke(Shell.PromptForm == Shell.FullPromptForm ? FromHome(Directory) : PromptPath(Directory));
        // (in the window of Beeline: under the line across it, apart from the output)
        if (ShowPromptLines is not null)
        {
            ShowPromptLines(lines);
            return;
        }

        // (the line of "_" as long as the first of them, the info line when it is shown; none without them)
        if (Shell.Separator && lines.Count > 0) Line(new string('_', TextMetrics.WidthOf(lines[0])));
        foreach (var line in lines) Line(line);
    }

    // The path line: the path, cut at the start to the width of the window, so the folder you are in stays. Cut by
    // the cells of the terminal, so wide characters (Chinese, emoji) take two and are never split
    internal static string PathLineOf(string path, int width) =>
        TextMetrics.WidthOf(path) <= width ? path : "..." + TextMetrics.EndPart(path, Math.Max(1, width - 3));

    // A part of the info line: its name, and what it stands for ("--": nothing yet). Numbers and places only, never
    // paths: the files grabbed are counted, and the files of a split are given by the line you are at in each. The cursor and
    // the selection are places in $file: in another file they show "--", as their numbers would be read as lines of $file
    private string InfoPart(string part) => part switch
    {
        "@" => "@ " + AtShown(),
        "&" => "& " + RepeatShown(),
        "pb" => "pb " + (_lastWindow is null ? "--" : _lastWindow.Length == 0 ? Lang.T("(default)") : _lastWindow),
        // (no line yet, as in an empty buffer: "--", as for the other parts)
        "line" => "line " + (_file is not null && _line is > 0 and var line ? Number(line) : "--"),
        "*" => "* " + (CursorShown() ?? "--"),
        "~" => "~ " + (SelectionShown() ?? "--"),
        "grab" => "grab " + (_grabbed.Count == 0 ? "--" : Number(_grabbed.Count)),
        "split" => "split " + SplitLinesShown(),
        "tag" => "tag " + (ShellRegisters.Get("tag") ?? "--"),
        // (no other part gets past the setting: the name alone, should one come)
        _ => part
    };

    // The window of peek saved or brought back last, by its name ("": the one without a name; null: none yet), for
    // the part "pb" of the info line ("pb intro" goes back to it; pb alone too, when none is saved
    // without a name)
    private string? _lastWindow;

    // The last list, as the window tells it: the command that showed it and how many rows it has, or the file or
    // directory a command worked on. Never what was searched for: it stays on the screen
    private string ListShown() => ListName() is { } name ? Lang.F("list: {0}", name) : Lang.T("list: none");

    // The last list without "list:" ("recent (12)", "plot.md"), as status shows it: null before there is one
    private string? ListName()
    {
        // (a list without a name that has no rows left, as after drop of the buffer listed: none)
        if (!_listShown || _listName is null && _lastList.Count == 0) return null;
        var rows = _lastList.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var name = _listName is not null ? _listName + " (" + rows + ")"
            : _lastList is [var only] ? NameShown(only.Path, only.IsDirectory)
            : Lang.F("{0} files", _lastList.Count);
        // (on one row: a name can have a line break in it on Linux and macOS)
        return OnOneLine(name);
    }

    // The name of a file or directory ("novel/"; the root of a drive has none: its path)
    private static string NameShown(string path, bool isDirectory)
    {
        if (!isDirectory) return FileShown(path);
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return name.Length > 0 ? name + "/" : path;
    }

    // What @ stands for, as the info line shows it: the name of the file and the line ("notes.md:43", "$buffer:12"),
    // the file alone before there is a line, or "--" before there is a file (the same in every language)
    private string AtShown()
    {
        if (_file is null) return "--";
        var name = FileShown(_file);
        return FileLine is > 0 and var line ? name + ":" + line.ToString(System.Globalization.CultureInfo.InvariantCulture) : name;
    }

    // What & repeats, as the info line shows it: the command without its text, the file by its name ("insert
    // todo.md +7"), or "--" (the same in every language)
    private string RepeatShown()
    {
        if (_repeat is not { } repeat) return "--";
        var words = Words(repeat.Head).Select(word => Path.IsPathFullyQualified(word) ? PathTyped(FileShown(word)) : word);
        return repeat.Name + " " + string.Join(' ', words);
    }

    // A file as the info line names it: the buffer as "$buffer", another by its name
    private static string FileShown(string path) => Buffers.NameOf(path) is { } buffer ? "$" + buffer : Path.GetFileName(path);

    // A whole path, in the home directory from "~" ("~/notes/novel")
    private static string FromHome(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length == 0) return path;
        if (FileOperations.SamePath(path, home)) return "~";
        return FileOperations.PartInside(path, home) is { } rest ? "~" + Path.DirectorySeparatorChar + rest : path;
    }

    // A line of what a command shows: a message, in which the file of the buffer is named as the buffer ("$buffer",
    // not its path in the data directory)
    private void Line(string text = "") => TextLine(Buffers.Shown(text));

    // A line of text as it is (of a file, a register, an echo): nothing in it renamed. In a terminal a long output
    // comes in pages (setting "paging"): when the window is full, the shell waits for a key (Enter or Space: the next
    // page, q: the rest is not shown)
    private void TextLine(string text)
    {
        text = ControlsAsMarks(text);
        // (in $out also when q at a pause has stopped the rest from being shown)
        KeepWritten(text);
        ShowText(text);
    }

    // A text shown, in pages (what it adds to $out is kept already)
    private void ShowText(string text)
    {
        if (_stopped) return;
        if (PageSize() is { } size)
        {
            // (a line wider than the window takes more rows; so do the lines of a text of several)
            var rows = text.Split('\n').Sum(part => TextMetrics.RowsOf(part, size.Width));
            if (_rows > 0 && _rows + rows > size.Height - 1 && !Pause(size.Width))
            {
                _stopped = true;
                return;
            }

            _rows += rows;
        }

        _output.WriteLine(text);
    }

    // A line of the markers of a peek, above or below its lines ("-> notes.md", "<- lines 46-60 of 60"): as Line, and in
    // the window the marker in its color: -> blue, <- red, -^ and -v yellow (the text written is the same)
    private void MarkerLine(string text)
    {
        text = Buffers.Shown(text);
        var style = text.StartsWith(TopMarker, StringComparison.Ordinal) ? SyntaxStyle.PeekTop
            : text.StartsWith(EndMarker, StringComparison.Ordinal) ? SyntaxStyle.PeekEnd
            : SyntaxStyle.PeekMore;
        StyledTextLine(new StyledLine(text, 0, Styled(text.Length, 2, style)));
    }

    // A line with the styles of its chars (a line of a peek, a row of help): as TextLine, but to the window when it
    // shows these lines itself (ShowStyledLine), where a long line is wrapped at a blank and so may take more rows than
    // written as a line
    // "rows": at most that many rows of it shown, the last of them cut with "…" (a line of a peek; $out has it whole)
    // ("kept": false for what the window alone shows, which is not in $out)
    private void StyledTextLine(StyledLine line, int? rows = null, bool kept = true)
    {
        // (a control character shown as "?", as TextLine does: one char for one, so the styles stay in place)
        line = line with { Text = ControlsAsMarks(line.Text) };
        if (kept) KeepWritten(line.Text);
        if (rows is { } most && WindowSize?.Invoke() is { Width: > 0 } window) line = line.CutTo(most, window.Width, WrapsAtBlanks);
        if (ShowStyledLine is null)
        {
            // (a row of help at a terminal of a known width: broken as the window breaks it; to a file, $out and clip,
            // the row is one line)
            if (line.AlwaysWraps && WindowColumns(0) is > 0 and var columns)
            {
                var indent = new string(' ', line.Indent(columns));
                ShowText(string.Join("\n", line.Rows(columns).Select((row, i) =>
                    ((i == 0 ? line.Text[..line.TextStart] : indent) + line.Text[row.Start..row.End]).TrimEnd())));
                return;
            }

            ShowText(line.Text);
            return;
        }

        if (_stopped) return;
        if (PageSize() is { } size)
        {
            var taken = line.RowCount(size.Width, WrapsAtBlanks);
            if (_rows > 0 && _rows + taken > size.Height - 1 && !Pause(size.Width))
            {
                _stopped = true;
                return;
            }

            _rows += taken;
        }

        ShowStyledLine(line);
    }

    // The window breaks a long line at a blank (setting "peekwrap"); a line written as text goes on where the row is full
    private bool WrapsAtBlanks => ShowStyledLine is not null && Shell.PeekWrap;

    // The size of a page: in a terminal, with paging on (setting "paging"), in a window of a known size. Null:
    // no pages (from a file or a pipe, paging off, or a terminal that does not tell its size)
    private (int Width, int Height)? PageSize()
    {
        if (_splash || !Terminal || !Shell.Paging || ReadKey is null || WindowSize?.Invoke() is not { } size) return null;
        return size is { Width: > 0, Height: > 2 } ? size : null;
    }

    // The pause after a page, on the last row: true to go on (Enter, Space or another key), false to stop (q, Esc,
    // Ctrl+C). The line of the pause is written over by what comes next
    private bool Pause(int width)
    {
        // (on one row: a narrow window, or a long translation, gets it cut)
        var text = TextMetrics.StartPart(Lang.T("-- More: Enter or Space next page, q stop --"), Math.Max(0, width - 1));
        _output.Write(text);
        _output.Flush();
        var key = ReadKey!();
        _output.Write("\r" + new string(' ', Math.Min(TextMetrics.WidthOf(text), Math.Max(0, width - 1))) + "\r");
        _output.Flush();
        _rows = 0;
        return key.Key is not (ConsoleKey.Q or ConsoleKey.Escape) &&
               !(key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control));
    }

    // A new page starts: a command typed, or an answer (the rows before it have been read)
    private void NewPage(int rows = 1)
    {
        _rows = rows;
        _stopped = false;
    }

    /// <summary>
    /// What went wrong, told by another part of Beeline (a file it could not write) while the shell runs
    /// </summary>
    internal void Tell(string text) => Error(text);

    // What went wrong: a command that failed (on the error output, so a script can tell it from what is shown)
    private void Error(string text)
    {
        Failures++;
        text = ControlsAsMarks(Buffers.Shown(text));
        KeepWritten(text);
        _errors.WriteLine(text);
    }

    /// <summary>
    /// A text as it is written: control characters (of a file shown, a name) as "?", so a file cannot move the cursor,
    /// change the colors or the title, or set the clipboard of the terminal by being shown (escape sequences). Line
    /// breaks and tabs are kept
    /// </summary>
    internal static string ControlsAsMarks(string text)
    {
        if (!text.Any(IsControl)) return text;
        return string.Concat(text.Select(c => IsControl(c) ? '?' : c));

        static bool IsControl(char c) => char.IsControl(c) && c is not ('\n' or '\t');
    }

    /// <summary>
    /// A text shown on one line where a tab has no meaning (the title of the window, the name of a list): its control
    /// characters, line breaks and tabs as "?"
    /// </summary>
    internal static string OnOneLine(string text) => ControlsAsMarks(text).Replace('\n', '?').Replace('\t', '?');

    /// <summary>
    /// Show a list: each row numbered from 1 (the numbers lined up), and kept as the last list
    /// </summary>
    private void List(IReadOnlyList<(Item Item, string Text)> rows, string empty, string name) =>
        Filtered(rows, _ => true, empty, name);

    // Lines first to last of a file, numbered as in the file (line 1 is the first), the numbers as wide as the last
    private void Rows(IReadOnlyList<string> lines, int first, int last)
    {
        var width = last.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        for (var i = first; i <= last; i++) Row(i, width, lines[i - 1]);
    }

    // A numbered row: the number at the right of a column as wide as the largest number and two more, then the text
    // (indented: a folder in a tree)
    private void Row(int number, int width, string text, int indent = 0) =>
        TextLine(new string(' ', indent) + RowText(number, width, TabsShown(text)));

    // The text of a numbered row: the number at the right of a column as wide as the largest number and two more, then
    // the text
    private static string RowText(int number, int width, string text) =>
        number.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(width + 2) + "  " + text;

    // A numbered row as Row writes it, with the name at the start of the text in the window in the color of the names of
    // status (as recent shows the files and the peeks); the text as it is
    private void NamedListRow(int number, int width, string text, int nameLength)
    {
        var shown = TabsShown(text);
        var row = RowText(number, width, shown);
        var start = row.Length - shown.Length;
        // (the name as long as it is shown: a tab in it is blanks)
        var nameShown = TabsShown(text[..Math.Min(nameLength, text.Length)]).Length;
        StyledTextLine(new StyledLine(row, start, Styled(shown.Length, nameShown, SyntaxStyle.Name)));
    }

    /// <summary>
    /// A line of a file as it is shown: at a terminal its tabs as blanks up to the tab stops (setting tabspaces, counted
    /// from the start of the line, so the number in front of it does not move them); to a file or a program as it is,
    /// tabs too
    /// </summary>
    private string TabsShown(string line) => Terminal ? TextMetrics.TabsAsBlanks(line, Shell.TabSpaces) : line;

    /// <summary>
    /// Files and directories as a list shows them: by name ("/" after a directory), with the folder they are in after
    /// a name that two rows have ("README.md (novel)"; more folders when those are alike too: "storm.md
    /// (part-1/drafts)"), and "(missing)" when one is not there. "full": the full paths ("hist -l": for scripts).
    /// "info 3" tells the rest
    /// </summary>
    internal static List<string> Names(IReadOnlyList<(string Path, bool IsDirectory)> entries, bool full,
        bool withFolder = false)
    {
        if (full) return [.. entries.Select(entry => Shown(entry.Path, entry.IsDirectory))];
        // "withFolder": the folder before the name ("Book/chapter-3.md"; "recent -f"); two rows alike then get the
        // folder above that after them ("Book/a.md (novel)")
        var names = entries.Select(entry => withFolder ? FolderAndName(entry.Path) : NameOf(entry.Path)).ToList();
        // The folders after a name that more rows have: as few as tell them apart (names the file system tells
        // apart are not alike: "Plot.md" and "plot.md" on Linux)
        var told = new string?[entries.Count];
        foreach (var group in Enumerable.Range(0, entries.Count)
                     .GroupBy(i => names[i], FileOperations.NameComparer).Where(group => group.Count() > 1))
        {
            // (the folders above the one shown: with "withFolder" the folder before the name is one of them)
            var rows = group.ToList();
            var skip = withFolder ? 1 : 0;
            for (var depth = 1; ; depth++)
            {
                var folders = rows.Select(i => Folders(entries[i].Path, skip, depth)).ToList();
                var distinct = folders.Distinct(FileOperations.NameComparer).Count() == rows.Count;
                // (no more folders above: the folder they are in, whole)
                var ended = rows.All(i => Folders(entries[i].Path, skip, depth + 1) == folders[rows.IndexOf(i)]);
                if (distinct || ended)
                {
                    for (var k = 0; k < rows.Count; k++)
                    {
                        told[rows[k]] = distinct ? folders[k]
                            : Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(entries[rows[k]].Path));
                    }

                    break;
                }
            }
        }

        return [.. entries.Select((entry, i) =>
        {
            var there = entry.IsDirectory ? System.IO.Directory.Exists(entry.Path) : FileOperations.IsFileThere(entry.Path);
            var shown = names[i] + (entry.IsDirectory ? "/" : string.Empty);
            if (told[i] is { Length: > 0 } folders) shown += " (" + folders + ")";
            return shown + (there ? string.Empty : " " + DialogText.FavoriteMissing);
        })];

        // (a root, as "C:\" or "/", has no name: its path)
        static string NameOf(string path)
        {
            var trimmed = Path.TrimEndingDirectorySeparator(path);
            var name = Path.GetFileName(trimmed);
            return name.Length > 0 ? name : trimmed;
        }

        // The names of the folders above a path, "depth" of them after leaving out "skip" of the nearest, from the
        // outer one in, with "/" between ("part-1/drafts"); fewer at the root (whose name is its path)
        static string Folders(string path, int skip, int depth)
        {
            var parts = new List<string>();
            var folder = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
            for (var i = 0; folder is not null && parts.Count < depth; i++)
            {
                var above = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder));
                // (the root, "C:\" or "/", has no name to show: there the whole folder is told instead)
                if (above is null) break;
                if (i >= skip) parts.Insert(0, NameOf(folder));
                folder = above;
            }

            return string.Join("/", parts);
        }

        // "Book/chapter-3.md" (with "/" on all systems); a file at the root of a drive: its path ("C:\notes.md")
        static string FolderAndName(string path)
        {
            var trimmed = Path.TrimEndingDirectorySeparator(path);
            var parent = Path.GetDirectoryName(trimmed);
            var folder = parent is null ? string.Empty : Path.GetFileName(Path.TrimEndingDirectorySeparator(parent));
            return folder.Length > 0 ? folder + "/" + Path.GetFileName(trimmed) : trimmed;
        }
    }

    // A text made as wide as the widest of a column (by the columns it takes on the screen), for what follows it
    private static string Padded(string text, int width) =>
        text + new string(' ', Math.Max(0, width - TextMetrics.WidthOf(text)));

    /// <summary>
    /// "-t text" at the end of what follows a list command ("recent -n -t storm", "fav -t # *"): what comes before it,
    /// and the text (in quotes: without them; "" when -t has none). Null text when there is no -t
    /// </summary>
    internal static (string Before, string? Text) TextOption(string argument)
    {
        var trimmed = argument.TrimEnd();
        var at = trimmed == "-t" || trimmed.StartsWith("-t ", StringComparison.Ordinal) ? 0
            : trimmed.IndexOf(" -t ", StringComparison.Ordinal) is var inside and >= 0 ? inside + 1
            : trimmed.EndsWith(" -t", StringComparison.Ordinal) ? trimmed.Length - 2
            : -1;
        if (at < 0) return (argument, null);
        var text = trimmed.Length > at + 3 ? trimmed[(at + 3)..].Trim() : string.Empty;
        return (trimmed[..at].TrimEnd(), Unquoted(text) ?? text);
    }

    // The words that start with "-" at the start of the words after a command ("-l -s filter draft": "-l" and "-s"),
    // and what follows them
    private static (List<string> Options, string After) LeadingOptions(string argument)
    {
        var options = new List<string>();
        var text = argument.Trim();
        while (text.StartsWith('-'))
        {
            var word = text.Split(' ', 2)[0];
            options.Add(word);
            text = text[word.Length..].TrimStart();
        }

        return (options, text);
    }

    // The size of a file as ls -s shows it ("12.4 kB"), or "-" when it is not there
    private static string SizeOf(string path)
    {
        try
        {
            if (FileOperations.IsFileThere(path)) return FileSizeFormatter.FormatSize(FileOperations.FileLength(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // (not readable: as one that is not there)
        }

        return "-";
    }

    // A file or directory as listed: with "/" after a directory, and "(missing)" when it is not there
    private static string Shown(string path, bool isDirectory)
    {
        // (a link to a file that is gone is missing too: on Linux and macOS File.Exists is true for it)
        var there = isDirectory ? System.IO.Directory.Exists(path) : FileOperations.IsFileThere(path);
        return (isDirectory ? Path.TrimEndingDirectorySeparator(path) + "/" : path) +
               (there ? string.Empty : " " + DialogText.FavoriteMissing);
    }

    // The questions of Beeline (ChoiceBox) while the shell runs: on lines. In a script of the tests nothing
    // is asked: the answer is no (the box closed), or yes when the session is made with "yes"

    /// <summary>
    /// Pick one of a few choices: their numbers (or keys) are shown, and the number, the key or the word typed picks
    /// one; Enter alone the one selected from the start. Guarded (deleting): only the first choice typed in full
    /// answers yes
    /// </summary>
    /// <returns>The number of the choice, or -1 for none (no)</returns>
    internal int Pick(string caption, string question, string note, IReadOnlyList<string> choices,
        IReadOnlyList<string> keys, int selected, bool guarded)
    {
        if (!Terminal)
        {
            // On the error output, as it is not what the command shows: and when nothing is done, the command failed
            var answer = _yes && choices.Count > 0 ? 0 : -1;
            Asked(Question(caption, question), note, answer == 0
                ? Lang.F("(not asked: {0})", choices[0])
                : Lang.T("(not asked: the commands are not typed, so nothing is done)"), answer < 0);
            return answer;
        }

        // (a question after "q" at a pause is shown)
        NewPage(0);
        Line(Question(caption, question));
        if (note.Length > 0) Line("  " + note);

        // "1 Yes  2 No", or with the keys: "Y Yes  N No"; guarded: the word to type
        var shown = guarded
            ? Lang.F("Type {0} to go ahead (anything else: no)", choices[0])
            : string.Join("  ", choices.Select((choice, i) =>
                (keys.Count > i && keys[i].Length > 0 ? keys[i] : (i + 1).ToString()) + " " + choice +
                (i == selected ? "*" : string.Empty)));
        var promptOutput = PromptOutput ?? _output;
        promptOutput.Write("  " + shown + ": ");
        promptOutput.Flush();
        // (in the window, text typed ahead at a pause is in the same queue as the line: AsciiCanvas puts back what a key read
        // did not take, so the answer gets it)
        var reply = _input.ReadLine();
        if (reply is not null) ShowTyped?.Invoke("  " + shown + ": " + reply);
        var typed = reply?.Trim();
        NewPage();
        if (typed is null) return -1;
        if (guarded) return string.Equals(typed, choices[0], StringComparison.CurrentCultureIgnoreCase) ? 0 : -1;
        if (typed.Length == 0) return selected;
        // (the number or the key of a choice first, then the word of a choice with a key, then the word of another: in the
        // question of spell "a" is the key of "add", never the suggestion "a", and "add" the choice, never a suggestion)
        bool HasKey(int i) => keys.Count > i && keys[i].Length > 0;
        for (var i = 0; i < choices.Count; i++)
        {
            if (typed == (i + 1).ToString() || (HasKey(i) && string.Equals(typed, keys[i], StringComparison.OrdinalIgnoreCase))) return i;
        }

        foreach (var keyed in new[] { true, false })
        {
            for (var i = 0; i < choices.Count; i++)
            {
                if (HasKey(i) == keyed && string.Equals(typed, choices[i], StringComparison.CurrentCultureIgnoreCase)) return i;
            }
        }

        return -1;
    }

    // The question (or message) with the caption of its box in front
    private static string Question(string caption, string question) =>
        caption.Length > 0 ? Lang.F("{0}: {1}", caption, question) : question;

    // A question not asked (the commands are read from a file): written on the error output, with what was done
    private void Asked(string question, string note, string answer, bool failed)
    {
        if (failed) Failures++;
        _errors.WriteLine(ControlsAsMarks(question));
        if (note.Length > 0) _errors.WriteLine("  " + ControlsAsMarks(note));
        _errors.WriteLine("  " + answer);
    }

}
