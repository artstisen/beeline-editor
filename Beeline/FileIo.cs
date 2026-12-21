using System.Collections.Concurrent;
using System.Text;

namespace Beeline;

/// <summary>
/// The files of Beeline itself: the data directory (with the settings and the lists: the history, the hotlist, the
/// tags, the registers ...), writing a file safely, and the settings file
/// </summary>
internal static class FileIo
{
    private const string DataDirectoryName = "data"; // The name of the data directory -DO NOT CHANGE

    // The folder of Beeline in the user's application data, when the program folder cannot be written to ("Beeline/data").
    // Apart from the name shown (DialogText.ApplicationName), so a new name of the program never moves the data
    private const string ApplicationDataFolder = "Beeline";

    /// <summary>
    /// The data directory: "data" in the directory Beeline is started in, if there is one there, else "data" next to
    /// the program, so the same data is used wherever Beeline is started from. If the program directory cannot be
    /// written to (a program installed for all users), "Beeline/data" in the user's application data is used.
    /// It is chosen once (for each directory Beeline runs in): a folder "data" made later in the directory Beeline
    /// was started in does not take the place of the one in use
    /// </summary>
    private static string DataDirectory
    {
        get
        {
            if (DataDirectoryOverride is not null) return DataDirectoryOverride;
            var current = Environment.CurrentDirectory;
            if (_chosenIn != current)
            {
                // Only Beeline's own: a folder "data" of something else (a web site, a program) in the directory
                // Beeline is started in is not filled with its settings and lists
                _localData = File.Exists(Path.Combine(DataDirectoryName, SettingsFileName));
                _chosenIn = current;
            }

            return _localData ? DataDirectoryName : ProgramDataDirectory;
        }
    }

    private static string? _chosenIn; // The directory Beeline ran in when the data directory was chosen
    private static bool _localData; // The data directory is "data" in that directory

    // How often Beeline has written each file, by its full path (WritesOf)
    private static readonly ConcurrentDictionary<string, long> _writes = new(FileOperations.NameComparer);

    /// <summary>
    /// The data directory, for tests (so nothing is written to the data directory of the program)
    /// </summary>
    internal static string? DataDirectoryOverride { get; set; }

    private static string ProgramDataDirectory => field ??= FindProgramDataDirectory();

    private static string FindProgramDataDirectory()
    {
        var nextToProgram = Path.Combine(AppContext.BaseDirectory, DataDirectoryName);
        // (one that is there must be writable by this user: one made when Beeline was run as root, with sudo, is not
        // used by the user, whose settings, copies and trash could not be written there)
        var exists = Directory.Exists(nextToProgram);
        if (exists ? CanWriteIn(nextToProgram) : CanWriteIn(AppContext.BaseDirectory))
        {
            return nextToProgram;
        }

        var instead = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), ApplicationDataFolder, DataDirectoryName);
        // (told in the log: the settings and lists of the one next to the program are not used)
        if (exists)
        {
            LogFile("Data directory next to the program cannot be written: " + nextToProgram + ", using " + instead);
        }

        return instead;
    }

    // True if a file can be made in a directory (it is made and deleted again)
    private static bool CanWriteIn(string directory)
    {
        try
        {
            var test = Path.Combine(directory, ".beeline-" + Guid.NewGuid().ToString("N"));
            using (File.Create(test, 1, FileOptions.DeleteOnClose))
            {
            }

            LogFile("Test file (made and deleted at once): " + Path.GetFullPath(test));
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal const string SettingsFileName = "settings.ini";

    internal static string GetDataDirectoryName()
    {
        return DataDirectory;
    }

    // Why the data directory could not be made (empty: it could)
    internal static string DirectoryCheckErrorMessage { get; private set; } = string.Empty;

    internal static bool CheckDataDirectory()
    {
        try
        {
            DirectoryCheckErrorMessage = string.Empty;
            if (!Directory.Exists(DataDirectory))
            {
                // Create data folder
                Init.DataDirectoryCreated = true;
                CreateDirectory(DataDirectory);
                // Exit as data is the only directory
            }

            return true;
        }
        catch (Exception e)
        {
            DirectoryCheckErrorMessage = e.Message;
            return false;
        }
    }

    // Every change Beeline makes by itself to files and directories goes through these methods (or through
    // WriteAllBytesSafe), so the log tells them all: what was made, written, added to, renamed, copied or deleted,
    // and why it failed. The operations of rename, copy, move and delete (FileOperations) are logged by the shell, as a whole
    // (AGENTS.md). Only paths are logged, never what is written

    private static void LogFile(string text)
    {
        EventLog.Add(DialogText.LogFile + text);
    }

    // Do an operation, and log it (or why it failed, before the error goes on to the caller)
    private static void Logged(string text, Action operation)
    {
        try
        {
            operation();
        }
        catch (Exception e)
        {
            LogFile(text + " - FAILED: " + e.Message);
            throw;
        }

        LogFile(text);
    }

    /// <summary>
    /// Read a list kept in the data directory (history.txt, tags.txt ...): its text, empty when the file is not there,
    /// or null when it cannot be read (it may only be locked for a moment, as by a virus scanner): then the list is
    /// empty, and the file is not written over until it is read
    /// </summary>
    /// <param name="path">The file of the list</param>
    /// <param name="error">Why it could not be read (empty when it was)</param>
    internal static string? ReadList(string path, out string error)
    {
        error = string.Empty;
        try
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : string.Empty;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>
    /// Write a list kept in the data directory as a whole and safely, in UTF-8 without a byte order mark, making the
    /// directory it is in when it is not there
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string SaveList(string path, string text)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (directory is not null) CreateDirectory(directory);
            WriteAllBytesSafe(path, new UTF8Encoding(false).GetBytes(text));
            return DialogText.Success;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Make a directory, and the directories it is in, if they are not there (each one made is logged)
    /// </summary>
    internal static void CreateDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        if (Directory.Exists(full)) return;
        // The directories that are not there, the outermost first
        var missing = new List<string>();
        for (var directory = full; !string.IsNullOrEmpty(directory) && !Directory.Exists(directory);
             directory = Path.GetDirectoryName(directory))
        {
            missing.Insert(0, directory);
        }

        foreach (var directory in missing) Logged("New directory: " + directory, () => Directory.CreateDirectory(directory));
    }

    /// <summary>
    /// Make a new, empty file. It must not be there: a file that has come since it was looked for is not emptied
    /// </summary>
    internal static void CreateNewFile(string path)
    {
        Written(path);
        Logged("New: " + Path.GetFullPath(path), () => new FileStream(path, FileMode.CreateNew).Dispose());
    }

    /// <summary>
    /// How many times Beeline has replaced or made a file with WriteAllBytesSafe or CreateNewFile: what is kept of the file
    /// read before (the lines the info line shows) is read again after it, also when its size and time stay the same. Other
    /// files written (the lists, the settings) do not count
    /// </summary>
    internal static long WritesOf(string path) => _writes.GetValueOrDefault(Path.GetFullPath(path));

    private static void Written(string path) => _writes.AddOrUpdate(Path.GetFullPath(path), 1, (_, count) => count + 1);

    /// <summary>
    /// Delete a file of Beeline's own (if it is there)
    /// </summary>
    internal static void DeleteFile(string path)
    {
        if (!File.Exists(path)) return;
        Logged("Delete: " + Path.GetFullPath(path), () => File.Delete(path));
    }

    /// <summary>
    /// Give a file another name or place
    /// </summary>
    internal static void MoveFile(string source, string target, bool overwrite)
    {
        Logged("Rename: " + Path.GetFullPath(source) + " -> " + Path.GetFullPath(target),
            () => File.Move(source, target, overwrite));
    }

    /// <summary>
    /// Copy a file
    /// </summary>
    internal static void CopyFile(string source, string target, bool overwrite)
    {
        Logged("Copy: " + Path.GetFullPath(source) + " -> " + Path.GetFullPath(target),
            () => File.Copy(source, target, overwrite));
    }

    /// <summary>
    /// Add text to the end of a file (it is made if it is not there): what is in it is not written again
    /// </summary>
    internal static void AppendText(string path, string text)
    {
        var verb = File.Exists(path) ? "Append: " : "New: ";
        Logged(verb + Path.GetFullPath(path), () => File.AppendAllText(path, text, new UTF8Encoding(false)));
    }

    private const string TempFileNameExtension = ".tmp";

    /// <summary>
    /// Write the content to a temporary file and then replace the target file with it,
    /// so an interrupted save can never leave a half written file behind.
    /// The file keeps the time it was created (where the system has one that can be set), its permissions (Linux,
    /// macOS) or attributes (Windows). A link is followed: the file it points to is written, and the link stays.
    /// </summary>
    internal static void WriteAllBytesSafe(string path, byte[] content)
    {
        path = FileOperations.LinkedFile(path);
        Written(path);
        Logged((File.Exists(path) ? "Write: " : "New: ") + Path.GetFullPath(path), () => WriteSafe(path, content));
    }

    // True if this user may write the file (Linux, macOS): it is opened for writing and closed at once, unchanged
    private static bool MayWrite(string path)
    {
        try
        {
            using (File.OpenHandle(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
            {
            }

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            // (another reason, as the file being gone: the save tells it)
            return true;
        }
    }

    private static void WriteSafe(string path, byte[] content)
    {
        // A name of its own (in the same directory, so the file is replaced in one step): never a file of the user
        var tempPath = path + "." + Guid.NewGuid().ToString("N")[..8] + TempFileNameExtension;
        // The file that replaces the target is a new file: remember when the target was created, and its permissions
        DateTime? created = null;
        UnixFileMode? mode = null;
        FileAttributes? attributes = null;
        try
        {
            if (File.Exists(path))
            {
                created = File.GetCreationTimeUtc(path);
                if (OperatingSystem.IsWindows())
                {
                    // Read-only stays on the target, so the replacing fails as it should
                    attributes = File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System);
                }
                else
                {
                    mode = File.GetUnixFileMode(path);
                }
            }
        }
        catch
        {
            // Saving matters more than the time and permissions
        }

        // A file that this user may not write (chmod -w, or a file of another user) is not replaced: the replacing
        // would only need the directory to be writable, so it is refused here, as Windows refuses a read-only file.
        // The system is asked (opening it for writing changes nothing in it), so groups and other users count too
        if (mode is not null && !MayWrite(path))
        {
            throw new UnauthorizedAccessException(Lang.F("{0} is read only: it is not written", Path.GetFileName(path)));
        }

        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None
            };
            if (mode is { } createMode && !OperatingSystem.IsWindows()) options.UnixCreateMode = createMode;
            using (var stream = new FileStream(tempPath, options))
            {
                stream.Write(content, 0, content.Length);
                stream.Flush(true); // Make sure the content is on the disk before replacing the target file
            }

            // (The umask can have taken permissions away when it was created.) Only where it can be: a memory stick
            // with FAT or exFAT, and some network folders, refuse it, and the file is saved all the same
            if (mode is { } unixMode && !OperatingSystem.IsWindows())
            {
                try
                {
                    File.SetUnixFileMode(tempPath, unixMode);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // The permissions the file system gives
                }
            }

            File.Move(tempPath, path, true);
        }
        catch
        {
            try
            {
                File.Delete(tempPath);
            }
            catch
            {
                // Nothing more to do. The original error is the one to report
            }

            throw;
        }

        // The file is saved: the attributes and the time are kept where they can be
        try
        {
            if (attributes is { } kept && kept != 0) File.SetAttributes(path, File.GetAttributes(path) | kept);
        }
        catch
        {
            // Saving matters more than the attributes
        }

        RestoreCreationTime(path, created);
    }

    // Give a file that has replaced another the time the other was created. Only where the time can be set:
    // on Linux there is none to set (and setting it would change the time the file was last written)
    private static void RestoreCreationTime(string path, DateTime? created)
    {
        if (created is null || !(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())) return;
        try
        {
            File.SetCreationTimeUtc(path, created.Value);
        }
        catch
        {
            // The file is saved: the time is not worth failing for
        }
    }

    private static string GetSettingsFolderAndFileName()
    {
        return
            Path.Combine(DataDirectory,
                SettingsFileName); // Will insert the correct path separator char according to OS/platform (like using the Path.DirectorySeparatorChar)
    }

    internal static void SaveSettings()
    {
        TellIfNotSaved(WriteSettingsFile(SettingsText()));
    }

    // A settings file that could not be written is told (the shell tells it on a line)
    private static void TellIfNotSaved(string status)
    {
        if (status == DialogText.Success) return;
        if (Shell.Current is { } shell) shell.Tell(Lang.F("{0}: {1}", DialogText.CaptionsSettings, status));
        else Init.Errors.WriteLine(Lang.F("{0}: {1}", DialogText.CaptionsSettings, status));
    }

    /// <summary>
    /// The categories of the settings, by the comment before each in the settings file ("; PEEK"), in their order:
    /// "set" lists the settings under them
    /// </summary>
    internal static readonly string[] SettingCategories =
        ["GENERAL", "CLIPBOARD AND PASTE BIN", "PROMPT AND LISTS", "TYPING", "PEEK", "WINDOW", "TEXTURE", "KEPT BY BEELINE"];

    /// <summary>
    /// The settings as Beeline writes them in the settings file, with their values now (all the settings of this
    /// version: a file written by an earlier one can lack some)
    /// </summary>
    internal static string SettingsText()
    {
        // (the settings in categories, each after a comment with its name: "set" lists them under these, see
        // SettingCategories)
        // Collect settings data
        // Section start
        var settings = "; Last modified " + IsoDateTime.GetDateTimeNow() + '\n';
        settings += "[SETTINGS]" + '\n';
        settings += '\n';
        settings += "; GENERAL" + '\n';
        // The language of the texts (en, da, de, nb, sv, es, fr, it, pl, nl, fi): the one set, also when its file is
        // missing (English is used until it is there again)
        settings += "language=" + (Lang.Missing ?? Lang.Current) + '\n';
        // The languages spell checks a file in: the names of the spell files in the folder "spell" of the data
        // directory, by commas (en, da,en)
        settings += "spelllang=" + Shell.SpellLanguages + '\n';
        // The kind of new files: the extension a name without one gets (md, txt, html ...)
        settings += "filetype=" + FileOperations.DefaultExtension.TrimStart('.') + '\n';
        // The line endings of new files: system, lf or crlf
        settings += "newlineendings=" + TextFile.NewFileLineEndings + '\n';
        // "delete" moves to the trash ("trash" in the data directory); false: deleted for good
        settings += "deletetotrash=" + (FileOperations.DeleteToTrash ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The directory Beeline starts in (a path, "last", or empty: the one it is started in)
        settings += "startdir=" + Shell.StartSetting + '\n';
        // An empty buffer made at the start at a terminal, when there is none (off: none until "buffer new")
        settings += "startbuffer=" + (Shell.StartBuffer ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // How many changes of files "undo" can go back through
        settings += "undosteps=" + Shell.UndoSteps + '\n';
        // How many commands typed are kept in commandhistory.txt for the next start (0: none)
        settings += "commandhistory=" + Shell.HistoryCount + '\n';
        settings += '\n';
        settings += "; CLIPBOARD AND PASTE BIN" + '\n';
        // "clip": to the system clipboard and/or the paste bin (added to, or written over), and the paste
        // bin file
        settings += "clipboard=" + (SystemClipboard.UseClipboard ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += "pastebin=" + (SystemClipboard.PasteBin ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += "pastebinappend=" + (SystemClipboard.PasteBinAppend ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += "pastebinfile=" + SystemClipboard.PasteBinFile + '\n';
        settings += '\n';
        settings += "; PROMPT AND LISTS" + '\n';
        // What the prompt shows: none, arrow (">"), mode ("[N]>"), short ("~/../Folder>") or full (the whole path)
        settings += "prompt=" + Shell.PromptForm + '\n';
        // The parts of the line above the prompt: @, &, pb, tag ("false": no line)
        settings += "infoline=" + Shell.InfoLineText(Shell.InfoLine) + '\n';
        // The info line inverted: the color of the line behind the text
        settings += "infolineinvert=" + (Shell.InfoLineInvert ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // A line of "_" above the lines above the prompt (off: none)
        settings += "separator=" + (Shell.Separator ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // That line inverted: a bar in the color of the line
        settings += "separatorinvert=" + (Shell.SeparatorInvert ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The last list told at the right of that line
        settings += "listline=" + (Shell.ListLine ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // A line above the prompt with the whole path of the directory (on: shown)
        settings += "pathline=" + (Shell.PathLine ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The path line inverted: the color of the line behind the path
        settings += "pathlineinvert=" + (Shell.PathLineInvert ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The prompt and the lines with it at the top of the window (off: at the bottom)
        settings += "prompttop=" + (Shell.PromptTop ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The splash screen when Beeline starts at a terminal (off: the first line alone, as for a screen reader)
        settings += "splash=" + (Shell.Logo ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // A long output in pages
        settings += "paging=" + (Shell.Paging ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += '\n';
        settings += "; TYPING" + '\n';
        // How the line typed is edited: vim (Normal, Insert and Visual mode) or plain (the keys of a terminal)
        settings += "editmode=" + Shell.EditMode + '\n';
        // The line read key by key, with Tab and Up (off: read as a whole line)
        settings += "completion=" + (Shell.Completion ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // Tab with nothing typed offers the files changed last first (off: all names in order)
        settings += "recentfirst=" + (Shell.RecentFirst ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // How far apart the tab stops are: Tab typed in input puts in blanks, and a tab of a file is shown so wide
        settings += "tabspaces=" + Shell.TabSpaces + '\n';
        settings += '\n';
        settings += "; PEEK" + '\n';
        // How many lines peek shows when none are given
        settings += "peeklines=" + (Shell.PeekLinesAuto ? Shell.AutoPeekLines : Shell.PeekLines) + '\n';
        // How many lines "peek +" and "peek ++" move the window (and "-", "--" back)
        settings += "peekstep=" + Shell.PeekStep + '\n';
        settings += "peekbigstep=" + Shell.PeekBigStep + '\n';
        // Enter on an empty line right after a peek moves the window on, and Shift+Enter up, by enterstep lines (off: nothing)
        settings += "peekenter=" + (Shell.PeekEnter ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += "enterstep=" + Shell.EnterStep + '\n';
        // peek shows the number of each line (off: the text alone; peek -n shows them for one peek)
        settings += "peeknumbers=" + (Shell.PeekNumbers ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // peek and words show the lines between "->" and "<-" (off: the lines alone)
        settings += "markers=" + (Shell.Markers ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The window of the last peek shown again after a change of its file
        settings += "autopeek=" + (Shell.AutoPeek ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The lines a peek shows colored by the kind of file (off: plain), and a long line broken at a blank, the rows
        // after the first under the text (off: where the row is full)
        settings += "syntaxcolors=" + (Shell.SyntaxColors ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += "peekwrap=" + (Shell.PeekWrap ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // A bar beside a peek that tells where in the file it is
        settings += "peekbar=" + (Shell.PeekBarShown ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // A line of "^" under the cursor or the selection in a peek
        settings += "peekcarets=" + (Shell.PeekCarets ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += '\n';
        settings += "; WINDOW" + '\n';
        // The font: 1 JetBrains Mono, 2 Cascadia Mono (the two built in)
        settings += "font=" + Shell.Font + '\n';
        // The size of the font, in points (8 to 40): the window keeps its size, and gets fewer or more rows
        settings += "fontsize=" + Shell.FontSize + '\n';
        // The columns and rows the window opens with, at the size of the font (resized by hand, it keeps the new size
        // until Beeline is left)
        settings += "columns=" + Shell.Columns + '\n';
        settings += "rows=" + Shell.Rows + '\n';
        // Blank columns at the left of what the commands show (0 to 4)
        settings += "gutter=" + Shell.Gutter + '\n';
        // The rows that can be scrolled back to, the oldest dropped when there are more (0: none)
        settings += "scrollback=" + Shell.Scrollback + '\n';
        // The frame of the window: system (that of the operating system) or canvas (drawn in the cells), and how the one
        // drawn looks: box, bar or line
        settings += "frame=" + Shell.Frame + '\n';
        settings += "framestyle=" + Shell.FrameStyle + '\n';
        // The title and the directory in the top of the frame drawn (off: the lines and the buttons alone)
        settings += "frametitle=" + (Shell.FrameTitle ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // The colors of the window: classic, dracula, tokyonight, nord, monokai or ayu
        settings += "colorscheme=" + ColorSchemes.Current.Name + '\n';
        // The window in one color tone: off, blue, green, orange or purple
        settings += "monochrome=" + Monochrome.Tone + '\n';
        // The color of the cursor in Normal mode (a block) and in Insert mode (a bar): blue, green, cyan, yellow,
        // magenta, red, white or gray
        settings += "cursornormal=" + CursorColors.Normal + '\n';
        settings += "cursorinsert=" + CursorColors.Insert + '\n';
        // The shape of the cursor in Insert mode: thin (a bar), thick (a bar twice as wide), underline or full (a block)
        settings += "cursorbar=" + CursorColors.Bar + '\n';
        // The cursor blinks (false: it stays lit)
        settings += "cursorblink=" + (CursorColors.Blink ? DialogText.BTrue : DialogText.BFalse) + '\n';
        settings += '\n';
        settings += "; TEXTURE" + '\n';
        // A texture of dark shades behind the text, strongest at the right edge and fading out to the left (off: none)
        settings += "texture=" + (WindowTexture.On ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // Its color: gray, green, amber, blue, darkblue, purple, magenta, pink, red, teal or cyan, or a mix of two:
        // aurora, ocean, sunset, ember or frost
        settings += "texturecolor=" + WindowTexture.Color + '\n';
        // How strong it is at the right edge (1 to 8), and the part of the width it fades out over (10 to 100 %)
        settings += "texturestrength=" + WindowTexture.Strength + '\n';
        settings += "texturefade=" + WindowTexture.Fade + '\n';
        // A fine grain between the shades (off: bands)
        settings += "texturedither=" + (WindowTexture.Dither ? DialogText.BTrue : DialogText.BFalse) + '\n';
        // Behind all the rows, or the upper part only
        settings += "texturerows=" + WindowTexture.Rows + '\n';
        settings += '\n';
        settings += "; KEPT BY BEELINE" + '\n';
        // The directory Beeline was left in (for startdir=last)
        settings += "lastdir=" + Shell.LastDirectory + '\n';
        // $file when Beeline was left, and $line, the line of that file (empty: none)
        settings += "lastfile=" + Shell.LastFile + '\n';
        settings += "lastline=" + (Shell.LastLine?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty) + '\n';
        return settings;
    }

    /// <summary>
    /// All the settings back to their defaults (not the language), and saved
    /// </summary>
    internal static void ApplyDefaultSettings()
    {
        FileOperations.DefaultExtension = FileOperations.MarkdownExtension;
        TextFile.NewFileLineEndings = "system";
        FileOperations.DeleteToTrash = true;
        SystemClipboard.SetDefaults();
        Shell.Paging = true;
        Shell.Completion = true;
        Shell.RecentFirst = true;
        Shell.AutoPeek = false;
        Shell.InfoLine = Shell.DefaultInfoLine;
        Shell.PromptForm = Shell.DefaultPromptForm;
        Shell.SpellLanguages = Shell.DefaultSpellLanguages;
        Shell.PathLine = Shell.DefaultPathLine;
        Shell.Separator = Shell.DefaultSeparator;
        Shell.SeparatorInvert = Shell.DefaultSeparatorInvert;
        Shell.PromptTop = Shell.DefaultPromptTop;
        Shell.InfoLineInvert = Shell.DefaultInfoLineInvert;
        Shell.PathLineInvert = Shell.DefaultPathLineInvert;
        Shell.ListLine = Shell.DefaultListLine;
        Shell.StartBuffer = Shell.DefaultStartBuffer;
        Shell.Markers = Shell.DefaultMarkers;
        Shell.PeekNumbers = Shell.DefaultPeekNumbers;
        Shell.Logo = Shell.DefaultLogo;
        Shell.PeekLines = Shell.DefaultPeekLines;
        Shell.PeekLinesAuto = true;
        Shell.PeekStep = Shell.DefaultPeekStep;
        Shell.PeekBigStep = Shell.DefaultPeekBigStep;
        Shell.PeekEnter = Shell.DefaultPeekEnter;
        Shell.EnterStep = Shell.DefaultEnterStep;
        Shell.TabSpaces = Shell.DefaultTabSpaces;
        Shell.UndoSteps = Shell.DefaultUndoSteps;
        Shell.HistoryCount = Shell.DefaultHistoryCount;
        Shell.StartSetting = string.Empty;
        Shell.LastDirectory = string.Empty;
        Shell.LastFile = string.Empty;
        Shell.LastLine = null;
        Shell.SyntaxColors = Shell.DefaultSyntaxColors;
        Shell.PeekWrap = Shell.DefaultPeekWrap;
        Shell.PeekBarShown = Shell.DefaultPeekBarShown;
        Shell.PeekCarets = Shell.DefaultPeekCarets;
        Shell.EditMode = Shell.DefaultEditMode;
        Shell.Frame = Shell.DefaultFrame;
        Shell.FrameStyle = Shell.DefaultFrameStyle;
        Shell.FrameTitle = Shell.DefaultFrameTitle;
        Shell.FontSize = Shell.DefaultFontSize;
        Shell.Font = Shell.DefaultFont;
        Shell.Columns = Shell.DefaultColumns;
        Shell.Rows = Shell.DefaultRows;
        Shell.Gutter = Shell.DefaultGutter;
        Shell.Scrollback = Shell.DefaultScrollback;
        CursorColors.SetDefaults();
        Monochrome.Tone = Monochrome.Off;
        ColorSchemes.SetDefaults();
        WindowTexture.SetDefaults();
        SaveSettings();
    }

    /// <summary>
    /// The extension of the copy kept of a settings file that could not be read ("settings.ini.bad")
    /// </summary>
    internal const string UnreadSettingsExtension = ".bad";

    // True when the settings file could not be read at startup: before it is written for the first time, a copy of
    // it is kept (settings.ini.bad), so the settings in it are not lost
    private static bool _keepUnreadSettings;

    internal static string WriteSettingsFile(string content)
    {
        try
        {
            if (CheckDataDirectory())
            {
                var path = GetSettingsFolderAndFileName();
                if (_keepUnreadSettings)
                {
                    // Not written at all when the copy cannot be made
                    if (File.Exists(path)) CopyFile(path, path + UnreadSettingsExtension, true);
                    _keepUnreadSettings = false;
                }

                WriteAllBytesSafe(path, new UTF8Encoding(false).GetBytes(content));
                return DialogText.Success;
            }
            else
            {
                return DialogText.StatusUnableToSave;
            }
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Load the settings file. The settings are read by name, so they can be in any order.
    /// Missing or invalid settings get their default value and unknown settings (as those
    /// of earlier versions) are ignored.
    /// </summary>
    /// <returns>False if the settings file could not be read</returns>
    internal static bool LoadSettings()
    {
        _keepUnreadSettings = false;
        if (CheckDataDirectory())
        {
            try
            {
                var content = ReadSettingsFile(out var problem);
                if (content is null && problem != DialogText.FileNotFound)
                {
                    _keepUnreadSettings = true;
                    return false;
                }

                var settings = ParseSettings(content ?? string.Empty);
                if (settings.Count > 0)
                {
                    ApplySettings(settings);
                    return true;
                }
            }
            catch (Exception e)
            {
                // Why it could not be read is in the log
                EventLog.Add(DialogText.LogFile + "Settings not read: " + e.Message);
                _keepUnreadSettings = true;
                return false;
            }
        }

        Init.UsingDefaultSettings = true;
        return true; // Must be true because a new settings file will be created if none exist
    }

    /// <summary>
    /// Use the settings of a text of the settings file, read by the caller (the shell's "reload"), as when Beeline starts
    /// </summary>
    /// <returns>False if the text has no settings (nothing is changed)</returns>
    internal static bool ApplySettingsText(string content)
    {
        var settings = ParseSettings(content);
        if (settings.Count == 0) return false;
        _keepUnreadSettings = false;
        ApplySettings(settings);
        return true;
    }

    /// <summary>
    /// Use some settings with other values, the rest as they are in use (nothing is written)
    /// </summary>
    /// <param name="now">The settings in use</param>
    /// <param name="changes">Those that change</param>
    internal static void ApplySettingChanges(IReadOnlyDictionary<string, string> now, IReadOnlyDictionary<string, string> changes) =>
        ApplySettings(now.ToDictionary(setting => setting.Key, setting => changes.GetValueOrDefault(setting.Key, setting.Value),
            StringComparer.OrdinalIgnoreCase), changes);

    /// <summary>
    /// The settings as they would be in use with some of them changed: a value a setting cannot have is not taken. They are
    /// in use as before when this returns
    /// </summary>
    internal static Dictionary<string, string> TrySettings(IReadOnlyDictionary<string, string> now,
        IReadOnlyDictionary<string, string> changes)
    {
        var pasteBinFile = SystemClipboard.PasteBinFile;
        try
        {
            ApplySettingChanges(now, changes);
            return ParseSettings(SettingsText());
        }
        finally
        {
            ApplySettingChanges(now, new Dictionary<string, string>());
            SystemClipboard.PasteBinFile = pasteBinFile;
        }
    }

    /// <summary>
    /// Get the "name=value" pairs of a settings file. Sections, comments and blank lines are skipped.
    /// </summary>
    internal static Dictionary<string, string> ParseSettings(string content)
    {
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // (on CR and LF only: a path can hold another of the characters ReplaceLineEndings takes, as a form feed)
        foreach (var rawLine in content.Replace("\r\n", "\n").Split('\n', '\r'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] is '[' or ';' or '#') continue;
            // Split on the first "=" only, as values (paths) may contain the character
            var separator = line.IndexOf('=');
            if (separator <= 0) continue;
            settings[line[..separator].Trim()] = line[(separator + 1)..];
        }

        return settings;
    }

    private static void ApplySettings(Dictionary<string, string> settings, IReadOnlyDictionary<string, string>? changes = null)
    {
        string Get(string name) => settings.GetValueOrDefault(name, string.Empty);
        // (a setting of true or false: on unless "false", or off unless "true")
        bool OnUnlessOff(string name) => !Tools.IsOff(Get(name));
        bool OffUnlessOn(string name) => Tools.TrimToLower(Get(name)) == DialogText.BTrue;

        var language = Tools.TrimToLower(Get("language"));
        // (some settings changed: the files of those that are not are not looked at again, as they can be gone by now)
        if (changes?.ContainsKey("language") != false)
        {
            Lang.Missing = null;
            if (!Lang.Set(language) && language.Length > 0) Lang.Missing = language;
        }

        Shell.SpellLanguages = Shell.ParseSpellLanguages(Get("spelllang"));
        // The kind of new files (Markdown unless another of the list is set)
        FileOperations.DefaultExtension = FileOperations.ParseFileType(Get("filetype")) ?? FileOperations.MarkdownExtension;
        var lineEndings = Tools.TrimToLower(Get("newlineendings"));
        TextFile.NewFileLineEndings = lineEndings is "lf" or "crlf" ? lineEndings : "system";
        // Deleting to the trash: on unless turned off
        FileOperations.DeleteToTrash = OnUnlessOff("deletetotrash");
        // The clipboard (on unless turned off, the paste bin off unless turned on). "osc52", the name of the setting
        // in a file written by Beeline 0.3 and before, is read when there is no "clipboard": the next save writes it as
        // "clipboard"
        SystemClipboard.UseClipboard = OnUnlessOff(settings.ContainsKey("clipboard") ? "clipboard" : "osc52");
        SystemClipboard.PasteBin = OffUnlessOn("pastebin");
        SystemClipboard.PasteBinAppend = OffUnlessOn("pastebinappend");
        var pasteBinFile = Get("pastebinfile").Trim();
        // (one of Beeline's own files, written in the settings file by hand, is not used)
        if (changes?.ContainsKey("pastebinfile") != false)
        {
            SystemClipboard.PasteBinFile = pasteBinFile.Length > 0 && SystemClipboard.PasteBinProblem(pasteBinFile) is null
                ? pasteBinFile
                : SystemClipboard.DefaultPasteBinFile;
        }

        Shell.Paging = OnUnlessOff("paging");
        Shell.Completion = OnUnlessOff("completion");
        Shell.RecentFirst = OnUnlessOff("recentfirst");
        Shell.AutoPeek = OffUnlessOn("autopeek");
        // (the parts of the info line; a value that is not parts: the default ones)
        Shell.InfoLine = Shell.ParseInfoLine(Get("infoline")) ?? Shell.DefaultInfoLine;
        // ("shortprompt", true or false, written by Beeline 0.4.3 and before, read when there is no "prompt": the next save
        // writes it as "prompt")
        Shell.PromptForm = Shell.ParsePromptForm(settings.GetValueOrDefault("prompt"), settings.GetValueOrDefault("shortprompt"));
        Shell.PathLine = OffUnlessOn("pathline");
        Shell.Separator = OffUnlessOn("separator");
        Shell.SeparatorInvert = OffUnlessOn("separatorinvert");
        Shell.InfoLineInvert = OffUnlessOn("infolineinvert");
        Shell.PathLineInvert = OffUnlessOn("pathlineinvert");
        Shell.PromptTop = OffUnlessOn("prompttop");
        Shell.ListLine = OnUnlessOff("listline");
        Shell.StartBuffer = OnUnlessOff("startbuffer");
        Shell.Markers = OnUnlessOff("markers");
        Shell.PeekNumbers = OnUnlessOff("peeknumbers");
        Shell.Logo = OnUnlessOff("splash");
        // (auto, and what is not a number it can have: the default)
        Shell.PeekLinesAuto = Shell.ParsePeekStep(Get("peeklines"), 0) == 0;
        Shell.PeekLines = Shell.ParsePeekStep(Get("peeklines"), Shell.DefaultPeekLines);
        Shell.PeekStep = Shell.ParsePeekStep(Get("peekstep"), Shell.DefaultPeekStep);
        Shell.PeekBigStep = Shell.ParsePeekStep(Get("peekbigstep"), Shell.DefaultPeekBigStep);
        Shell.PeekEnter = OnUnlessOff("peekenter");
        Shell.EnterStep = Shell.ParsePeekStep(Get("enterstep"), Shell.DefaultEnterStep);
        Shell.TabSpaces = Shell.ParseTabSpaces(Get("tabspaces"));
        Shell.UndoSteps = Shell.ParseUndoSteps(Get("undosteps"));
        Shell.HistoryCount = Shell.ParseHistoryCount(Get("commandhistory"));
        Shell.StartSetting = Get("startdir").Trim();
        Shell.LastDirectory = Get("lastdir").Trim();
        Shell.LastFile = Get("lastfile").Trim();
        Shell.LastLine = Shell.ParseLastLine(Get("lastline"));
        Shell.SyntaxColors = OnUnlessOff("syntaxcolors");
        Shell.PeekWrap = OnUnlessOff("peekwrap");
        Shell.PeekBarShown = OnUnlessOff("peekbar");
        Shell.PeekCarets = OnUnlessOff("peekcarets");
        Shell.EditMode = Shell.ParseEditMode(Get("editmode"));
        Shell.Frame = Shell.ParseFrame(Get("frame"));
        Shell.FrameStyle = Shell.ParseFrameStyle(Get("framestyle"));
        Shell.FrameTitle = OnUnlessOff("frametitle");
        Shell.FontSize = Shell.ParseFontSize(Get("fontsize"));
        Shell.Font = Shell.ParseFont(Get("font"));
        Shell.Columns = Shell.ParseColumns(Get("columns"));
        Shell.Rows = Shell.ParseRows(Get("rows"));
        Shell.Gutter = Shell.ParseGutter(Get("gutter"));
        Shell.Scrollback = Shell.ParseScrollback(Get("scrollback"));
        CursorColors.Normal = CursorColors.Parse(Get("cursornormal"), CursorColors.DefaultNormal);
        CursorColors.Insert = CursorColors.Parse(Get("cursorinsert"), CursorColors.DefaultInsert);
        CursorColors.Bar = CursorColors.ParseBar(Get("cursorbar"));
        CursorColors.Blink = OnUnlessOff("cursorblink");
        ColorSchemes.Current = ColorSchemes.Parse(Get("colorscheme"));
        Monochrome.Tone = Monochrome.Parse(Get("monochrome"));
        WindowTexture.On = OffUnlessOn("texture");
        WindowTexture.Color = WindowTexture.ParseColor(Get("texturecolor"));
        WindowTexture.Strength = WindowTexture.ParseStrength(Get("texturestrength"));
        WindowTexture.Fade = WindowTexture.ParseFade(Get("texturefade"));
        WindowTexture.Dither = OnUnlessOff("texturedither");
        WindowTexture.Rows = WindowTexture.ParseRows(Get("texturerows"));
    }

    /// <summary>
    /// Change some settings in the settings file as it is: their lines are written with these values (or added at the
    /// end), and the other lines are left as they are, so a change made by hand meanwhile is kept. When there is no
    /// file yet, or it cannot be read, all the settings are written (SaveSettings)
    /// </summary>
    internal static void SaveSettingValues(IReadOnlyList<(string Name, string Value)> values) =>
        TellIfNotSaved(WriteSettingValues(values));

    /// <summary>
    /// As SaveSettingValues, without telling what went wrong
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string WriteSettingValues(IReadOnlyList<(string Name, string Value)> values)
    {
        string? text = null;
        try
        {
            var path = GetSettingsFolderAndFileName();
            if (!_keepUnreadSettings && File.Exists(path)) text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            text = null;
        }

        var lines = (text ?? SettingsText()).Replace("\r\n", "\n").Split('\n').ToList();
        foreach (var (name, value) in values)
        {
            var line = name + "=" + value;
            // (a setting that is there twice: the last is the one taken)
            var at = lines.FindLastIndex(l => ParseSettings(l).ContainsKey(name));
            if (at >= 0) lines[at] = line;
            // (before the empty piece after the last line break)
            else lines.Insert(lines.Count > 0 && lines[^1].Length == 0 ? lines.Count - 1 : lines.Count, line);
        }

        return WriteSettingsFile(string.Join("\n", lines));
    }

    /// <summary>
    /// The settings of the settings file, read before the window opens (empty: no file, or it cannot be read)
    /// </summary>
    internal static Dictionary<string, string> SettingsOnDisk() => ParseSettings(ReadSettingsFile(out _) ?? string.Empty);

    /// <summary>
    /// The frame of the window in the settings file ("frame", "framestyle" and "frametitle"), read before the window opens,
    /// so it opens with it
    /// </summary>
    internal static (string Frame, string Style, bool Title) WindowFrame(IReadOnlyDictionary<string, string>? settings = null)
    {
        settings ??= SettingsOnDisk();
        return (Shell.ParseFrame(settings.GetValueOrDefault("frame")), Shell.ParseFrameStyle(settings.GetValueOrDefault("framestyle")),
            !Tools.IsOff(settings.GetValueOrDefault("frametitle")));
    }

    /// <summary>
    /// The colors of the window in the settings file, read before it opens, so it opens in them
    /// </summary>
    internal static ColorSchemes.Scheme WindowScheme(IReadOnlyDictionary<string, string>? settings = null) =>
        ColorSchemes.Parse((settings ?? SettingsOnDisk()).GetValueOrDefault("colorscheme"));

    /// <summary>
    /// The color tone of the window in the settings file (setting monochrome), read before it opens, so it opens in it
    /// </summary>
    internal static string WindowTone(IReadOnlyDictionary<string, string>? settings = null) =>
        Monochrome.Parse((settings ?? SettingsOnDisk()).GetValueOrDefault("monochrome"));

    /// <summary>
    /// The size of the window in the settings file (columns, rows, the size of the font and the font), read before the
    /// window opens, so it opens at that size: only these settings are read, and nothing is written. The defaults when
    /// the file is not there or cannot be read
    /// </summary>
    internal static (int Columns, int Rows, int FontSize, int Font) WindowSize(IReadOnlyDictionary<string, string>? settings = null)
    {
        settings ??= SettingsOnDisk();
        string? Get(string name) => settings.GetValueOrDefault(name);
        return (Shell.ParseColumns(Get("columns")), Shell.ParseRows(Get("rows")), Shell.ParseFontSize(Get("fontsize")),
            Shell.ParseFont(Get("font")));
    }

    /// <summary>
    /// The text of the settings file, with "\n" between the lines, or null when it is not there or cannot be read
    /// </summary>
    /// <param name="problem">Why there is no text: DialogText.FileNotFound or DialogText.ErrorReadingFile</param>
    internal static string? ReadSettingsFile(out string problem)
    {
        problem = string.Empty;
        var path = GetSettingsFolderAndFileName();
        if (!File.Exists(path))
        {
            problem = DialogText.FileNotFound;
            return null;
        }

        try
        {
            return string.Join("\n", File.ReadAllLines(path));
        }
        catch (Exception)
        {
            problem = DialogText.ErrorReadingFile;
            return null;
        }
    }
}

internal static class FileSizeFormatter
{
    // Load all suffixes in an array  
    private static string[] Suffixes => [" " + Lang.T("bytes"), " kB", " MB", " GB", " TB", " PB"];

    internal static string FormatSize(long bytes)
    {
        try
        {
            var counter = 0;
            var number = (decimal)bytes;
            // 1023 bytes stay bytes ("1 kB" from 513 bytes up was rounded)
            var suffixes = Suffixes;
            while (number >= 1024 && counter < suffixes.Length - 1)
            {
                number = number / 1024;
                counter++;
            }

            // Shown with one decimal: 1023.97 kB would be "1024.0 kB"
            if (counter > 0 && Math.Round(number, 1) >= 1024 && counter < suffixes.Length - 1)
            {
                number = number / 1024;
                counter++;
            }

            return bytes < 1024 ? $"{number:n0}{suffixes[counter]}" : $"{number:n1}{suffixes[counter]}";
        }
        catch
        {
            return DialogText.NotAvailable;
        }
    }
}
