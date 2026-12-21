using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The shell: Beeline is a line editor. Beeline runs it in a window of its own (AsciiCanvas). A command is
/// typed at a prompt, and what it shows is written as lines of text: no colors, and no cursor moved. The lists are
/// numbered, and the number of a row of the last list can be given to the next command ("open 3"). Files are changed
/// with the commands (insert, input, change, lines ...). See ShellSession
/// </summary>
internal static class Shell
{
    /// <summary>
    /// The shell that runs (null: none yet, while Beeline starts)
    /// </summary>
    internal static ShellSession? Current { get; private set; }

    /// <summary>
    /// A long output comes in pages in a terminal (setting "paging", on unless turned off: only in the settings
    /// file, or with "set paging false" in the shell)
    /// </summary>
    internal static bool Paging { get; set; } = true;

    /// <summary>
    /// In a terminal the line is read key by key: Tab completes, Up and Down bring back the commands typed before
    /// (setting "completion", on unless turned off: off, it is read as a whole line, which some
    /// screen readers read best). Only in the settings file, or with "set completion false"
    /// </summary>
    internal static bool Completion { get; set; } = true;

    /// <summary>
    /// Tab with nothing typed offers the files changed last first, those in the directory completed (setting
    /// "recentfirst", on unless turned off: off, all names in order). Only in the settings file, or with "set"
    /// </summary>
    internal static bool RecentFirst { get; set; } = true;

    /// <summary>
    /// After a command that changed the file of the last peek, its window is shown again (setting "autopeek",
    /// off unless turned on). Only in the settings file, or with "set"
    /// </summary>
    internal static bool AutoPeek { get; set; }

    /// <summary>
    /// peek and words show the lines of a file between two markers: "-&gt; notes.md" above them ("-^": more lines
    /// above), and "&lt;- lines 46-60 of 60" below them ("-v": more lines below) (setting "markers", on unless
    /// turned off).
    /// Only in the settings file, or with "set"
    /// </summary>
    internal static bool Markers { get; set; } = DefaultMarkers;

    internal const bool DefaultMarkers = true;

    /// <summary>
    /// peek shows the number of each line in front of it (setting "peeknumbers", on unless turned off: off, the text
    /// alone, and "peek -n" shows the numbers for one peek). Also open and what moves a peek, which show lines as peek
    /// does; not the lines that change, c and ".p" show before they change them, which keep their numbers. Only in the
    /// settings file, or with "set"
    /// </summary>
    internal static bool PeekNumbers { get; set; } = DefaultPeekNumbers;

    internal const bool DefaultPeekNumbers = true;

    /// <summary>
    /// The parts of the line above the prompt, in their order: "@ notes.md:43 | line 43 | * 43:9 | grab 2" (or with pb and &amp;)
    /// (setting "infoline": the parts, "true" for "@ line * ~ grab split", "false" for none, as unless set). Only in the
    /// settings file, or with "set"
    /// </summary>
    internal static IReadOnlyList<string> InfoLine { get; set; } = DefaultInfoLine;

    /// <summary>
    /// The info line unless set: none, so Beeline starts with few lines around the prompt. A property, so InfoLine above
    /// is set from it whatever the order the fields are set in
    /// </summary>
    internal static IReadOnlyList<string> DefaultInfoLine => [];

    /// <summary>
    /// The parts of the info line "true" gives
    /// </summary>
    private static readonly IReadOnlyList<string> TrueInfoParts = ["@", "line", "*", "~", "grab", "split"];

    /// <summary>
    /// The parts the info line can show: @ (the file and the line), &amp; (what &amp; repeats), pb (the window of peek
    /// saved or brought back last), tag ($tag), line ($line), * ($cursor), ~ ($selection), grab (how many files are
    /// grabbed) and split (the line you are at in each file of the last split)
    /// </summary>
    private static readonly IReadOnlyList<string> AllInfoParts = ["@", "&", "pb", "tag", "line", "*", "~", "grab", "split"];

    // The names of a part that are taken for its sign: "cursor" for *, "selection" for ~
    private static string InfoPartOf(string name) => name switch
    {
        "cursor" => "*",
        "selection" => "~",
        _ => name
    };

    /// <summary>
    /// The parts of the info line a value of the setting gives: nothing, as unless set (none); "true" the parts
    /// "@ line * ~ grab split"; "false" none; else the parts, between blanks or commas, each once ("cursor" and "selection"
    /// for * and ~). Null when it is not such a value
    /// </summary>
    internal static IReadOnlyList<string>? ParseInfoLine(string? text)
    {
        var value = text?.Trim().ToLowerInvariant() ?? string.Empty;
        if (value.Length == 0) return DefaultInfoLine;
        if (value == DialogText.BTrue) return TrueInfoParts;
        if (value == DialogText.BFalse) return [];
        var parts = value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(InfoPartOf).ToArray();
        // (commas or blanks alone are no parts: refused, not taken as none)
        return parts.Length > 0 && parts.All(AllInfoParts.Contains) && parts.Distinct().Count() == parts.Length ? parts : null;
    }

    /// <summary>
    /// The parts of the info line as the settings file has them: "@ line * ~ grab split", or "false" for none
    /// </summary>
    internal static string InfoLineText(IReadOnlyList<string> parts) => parts.Count == 0 ? DialogText.BFalse : string.Join(' ', parts);

    /// <summary>
    /// What the prompt shows (setting "prompt"): the directory shortened to the first part and the last, "~/../Folder&gt;"
    /// (short), the whole path (full), the mode of the line typed, "[N]&gt;" (mode), "&gt;" alone (arrow), or nothing but
    /// the cursor (none). The marks of the buffer with changes not written and of Beeline unprotected stay in each
    /// </summary>
    internal static string PromptForm { get; set; } = DefaultPromptForm;

    internal const string ShortPromptForm = "short";
    internal const string FullPromptForm = "full";
    internal const string ModePromptForm = "mode";
    internal const string ArrowPromptForm = "arrow";
    internal const string NoPromptForm = "none";
    internal const string DefaultPromptForm = ShortPromptForm;

    /// <summary>
    /// The forms of the prompt, as the setting takes them
    /// </summary>
    internal static readonly string[] PromptForms = [NoPromptForm, ArrowPromptForm, ModePromptForm, ShortPromptForm, FullPromptForm];

    /// <summary>
    /// The form of the prompt a value of the setting "prompt" is (null: none). "oldShort", the setting "shortprompt" of a
    /// file written by Beeline 0.4.3 and before, when there is no "prompt": true is short, false is full
    /// </summary>
    internal static string ParsePromptForm(string? value, string? oldShort = null) =>
        value is null && oldShort is not null ? PromptFormOfShort(oldShort) : Tools.OneOf(value, PromptForms, DefaultPromptForm);

    /// <summary>
    /// The form of the prompt of a value of "shortprompt" (Beeline 0.4.3 and before): false is full, anything else short
    /// </summary>
    private static string PromptFormOfShort(string value) => Tools.IsOff(value) ? FullPromptForm : ShortPromptForm;

    /// <summary>
    /// A line above the prompt with the whole path of the directory you are in (setting "pathline", off unless turned
    /// on), below the info line. At a terminal only. Only in the settings file, or with "set"
    /// </summary>
    internal static bool PathLine { get; set; } = DefaultPathLine;

    internal const bool DefaultPathLine = false;

    /// <summary>
    /// A line across the window above the info line (or the path line, without it): it sets the lines above the prompt
    /// apart from what the command before showed (setting "separator", on unless turned off). Only in the
    /// settings file, or with "set"
    /// </summary>
    internal static bool Separator { get; set; } = DefaultSeparator;

    internal const bool DefaultSeparator = false;

    /// <summary>
    /// The line across the window inverted: a bar in the color of the line, with the list told on it in the color of the
    /// background (setting "separatorinvert", off unless turned on). Only in the settings file, or with "set"
    /// </summary>
    internal static bool SeparatorInvert { get; set; } = DefaultSeparatorInvert;

    internal const bool DefaultSeparatorInvert = false;

    /// <summary>
    /// The prompt, the lines above it and the line across the window at the top of the window, and what the commands show
    /// under them (setting "prompttop", off unless turned on: at the bottom). Only in the settings file, or with "set"
    /// </summary>
    internal static bool PromptTop { get; set; } = DefaultPromptTop;

    internal const bool DefaultPromptTop = false;

    /// <summary>
    /// The info line inverted: the whole row in the color of the line, with the text in the color of the background, as
    /// the mode of the line typed is (setting "infolineinvert", off unless turned on). Only in the settings file, or
    /// with "set"
    /// </summary>
    internal static bool InfoLineInvert { get; set; } = DefaultInfoLineInvert;

    internal const bool DefaultInfoLineInvert = false;

    /// <summary>
    /// The path line inverted: the whole row in the color of the line, with the path in the color of the background
    /// (setting "pathlineinvert", off unless turned on). Only in the settings file, or with "set"
    /// </summary>
    internal static bool PathLineInvert { get; set; } = DefaultPathLineInvert;

    internal const bool DefaultPathLineInvert = false;

    /// <summary>
    /// The window colors the lines a peek shows by the kind of file (Markdown, HTML, C#, Python ...), as the editor of
    /// Blyant does (setting "syntaxcolors", on unless turned off). The text is the same. Only in the settings file, or
    /// with "set"
    /// </summary>
    internal static bool SyntaxColors { get; set; } = DefaultSyntaxColors;

    internal const bool DefaultSyntaxColors = true;

    /// <summary>
    /// The languages spell checks a file in (setting "spelllang"): the names of the spell files in the folder "spell" of
    /// the data directory, by commas ("en", "da,en"). "spell da" changes it
    /// </summary>
    internal static string SpellLanguages { get; set; } = DefaultSpellLanguages;

    internal const string DefaultSpellLanguages = "en";

    /// <summary>
    /// The value of the setting spelllang: the names in lowercase, by commas, each name once; a name that cannot be the
    /// name of a file is left out, and none is the default
    /// </summary>
    internal static string ParseSpellLanguages(string value)
    {
        var names = SpellChecker.LanguageNamesOf(value).Where(name => name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'));
        var joined = string.Join(',', names);
        return joined.Length > 0 ? joined : DefaultSpellLanguages;
    }

    /// <summary>
    /// The window breaks a line of a peek that is wider than the window at a blank, and lines up the rows after the
    /// first under the text, not under the number (setting "peekwrap", on unless turned off: off, the line goes on at
    /// the start of the next row, where the row is full). Only in the settings file, or with "set"
    /// </summary>
    internal static bool PeekWrap { get; set; } = DefaultPeekWrap;

    internal const bool DefaultPeekWrap = true;

    /// <summary>
    /// The size of the font of the window, in points (setting "fontsize", 8 to 40). A larger font gives the window fewer
    /// columns and rows, as it keeps its size. Only in the settings file, or with "set"
    /// </summary>
    internal static int FontSize { get; set; } = DefaultFontSize;

    internal const int DefaultFontSize = 18;

    /// <summary>
    /// The rows that have left the top of the window and can be scrolled back to (setting "scrollback", 0 to 10000;
    /// 0: none). The oldest go when there are more. Only in the settings file, or with "set"
    /// </summary>
    internal static int Scrollback { get; set; } = DefaultScrollback;

    internal const int DefaultScrollback = 1000;

    /// <summary>
    /// The scrollback of a setting: a whole number from 0 to 10000, else the default
    /// </summary>
    internal static int ParseScrollback(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var rows) && rows is >= 0 and <= 10000 ? rows : DefaultScrollback;

    /// <summary>
    /// The font of the window, one of the two AsciiCanvas has built in (setting "font"): 1 JetBrains Mono, 2 Cascadia
    /// Mono. Only in the settings file, or with "set"
    /// </summary>
    internal static int Font { get; set; } = DefaultFont;

    internal const int DefaultFont = 1;

    /// <summary>
    /// The font of a setting: 1 or 2, else the default
    /// </summary>
    internal static int ParseFont(string? value) => value?.Trim() switch
    {
        "1" => 1,
        "2" => 2,
        _ => DefaultFont
    };

    /// <summary>
    /// The name of a font of the setting, as AsciiCanvas knows it (English: the names of the fonts)
    /// </summary>
    internal static string FontName(int font) => font == 2 ? "Cascadia Mono" : "JetBrains Mono";

    /// <summary>
    /// The columns and rows the window opens with, at the size of the font (settings "columns", 40 to 400, and "rows",
    /// 10 to 200). The window is made just large enough for them; resized by hand, or with another font size, it gets
    /// other columns and rows, and the settings stay. Changed with "set", the window is sized again at once. Only in the
    /// settings file, or with "set"
    /// </summary>
    internal static int Columns { get; set; } = DefaultColumns;

    internal static int Rows { get; set; } = DefaultRows;

    internal const int DefaultColumns = 100;
    internal const int DefaultRows = 32;

    /// <summary>
    /// The columns of a setting: a whole number from 40 to 400, else the default
    /// </summary>
    internal static int ParseColumns(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var columns) && columns is >= 40 and <= 400 ? columns : DefaultColumns;

    /// <summary>
    /// The rows of a setting: a whole number from 10 to 200, else the default
    /// </summary>
    internal static int ParseRows(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var rows) && rows is >= 10 and <= 200 ? rows : DefaultRows;

    /// <summary>
    /// The blank columns at the left of the upper part of the window, before what the commands show (setting "gutter", 0
    /// to 4). The lower part (the line across, the info line, the line typed) starts at the edge. Only in
    /// the settings file, or with "set"
    /// </summary>
    internal static int Gutter { get; set; } = DefaultGutter;

    internal const int DefaultGutter = 1;

    /// <summary>
    /// The gutter of a setting: a whole number from 0 to 4, else the default
    /// </summary>
    internal static int ParseGutter(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var columns) && columns is >= 0 and <= 4 ? columns : DefaultGutter;

    /// <summary>
    /// The font size of a setting: a whole number from 8 to 40, else the default
    /// </summary>
    internal static int ParseFontSize(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var size) && size is >= 8 and <= 40 ? size : DefaultFontSize;

    /// <summary>
    /// How the line typed is edited (setting "editmode"): "plain" (the default), with the keys of a terminal alone (Left,
    /// Ctrl+W ..., and Esc empties the line); or "vim", with the modes of Vim: Esc goes to Normal mode, where the keys of
    /// Vim move on the line and change it (VimLine). Only in the settings file, or with "set"
    /// </summary>
    internal static string EditMode { get; set; } = DefaultEditMode;

    internal const string PlainEditMode = "plain";
    internal const string VimEditMode = "vim";
    internal const string DefaultEditMode = PlainEditMode;

    /// <summary>
    /// The edit mode of a setting: "vim", or else "plain"
    /// </summary>
    internal static string ParseEditMode(string? value) =>
        Tools.TrimToLower(value ?? string.Empty) == VimEditMode ? VimEditMode : PlainEditMode;

    /// <summary>
    /// The last list is told at the right of the line across the window ("list: recent (20)"; setting "listline", on
    /// unless turned off; without the line, setting "separator", it is not shown). Only in the settings file, or with
    /// "set"; shown at once
    /// </summary>
    internal static bool ListLine { get; set; } = DefaultListLine;

    internal const bool DefaultListLine = true;

    /// <summary>
    /// A peek of a part of a file has a bar that tells where in the file it is (PeekBar; setting "peekbar", on unless
    /// turned off). Only in the settings file, or with "set"
    /// </summary>
    internal static bool PeekBarShown { get; set; } = DefaultPeekBarShown;

    internal const bool DefaultPeekBarShown = true;

    /// <summary>
    /// A line of "^" under the cursor or the selection in a peek, as print writes it (setting "peekcarets", on unless
    /// turned off). Only the window draws it, under a line that fits on one row
    /// </summary>
    internal static bool PeekCarets { get; set; } = DefaultPeekCarets;

    internal const bool DefaultPeekCarets = true;

    /// <summary>
    /// The frame of the window (setting "frame"): "system" (the default), the title bar and border of the operating
    /// system; or "canvas", a frame drawn in the cells of the window, in the style of "framestyle", with the title and
    /// the buttons to minimize, maximize and close. Only in the settings file, or with "set"; shown at once
    /// </summary>
    internal static string Frame { get; set; } = DefaultFrame;

    internal const string SystemFrame = "system";
    internal const string DrawnFrame = "canvas";
    internal const string DefaultFrame = SystemFrame;

    /// <summary>
    /// The frame of a setting: "canvas", or else "system"
    /// </summary>
    internal static string ParseFrame(string? value) =>
        Tools.TrimToLower(value ?? string.Empty) == DrawnFrame ? DrawnFrame : SystemFrame;

    /// <summary>
    /// How the frame drawn in the cells looks (setting "framestyle", with "frame" canvas): "box" (the default), a box
    /// around the window with the title in the top line; "bar", a plain title row; "line", a title row drawn as a line
    /// across. Only in the settings file, or with "set"; shown at once
    /// </summary>
    internal static string FrameStyle { get; set; } = DefaultFrameStyle;

    internal static readonly string[] FrameStyles = ["box", "bar", "line"];
    internal const string DefaultFrameStyle = "box";

    /// <summary>
    /// The frame drawn in the cells shows the title, "Beeline – ~/../novel" (setting "frametitle", on unless turned off:
    /// off, the lines and the buttons alone). The frame of the system shows "Beeline" alone. Shown at once
    /// </summary>
    internal static bool FrameTitle { get; set; } = DefaultFrameTitle;

    internal const bool DefaultFrameTitle = true;

    /// <summary>
    /// The frame style of a setting: "box", "bar" or "line", or else the default
    /// </summary>
    internal static string ParseFrameStyle(string? value) =>
        Tools.OneOf(value, FrameStyles, DefaultFrameStyle);

    /// <summary>
    /// An empty buffer made when Beeline starts at a terminal and there is none (setting "startbuffer", on unless
    /// turned off), ready as a scratchpad: $buffer, e, insert $buffer ... $file and @ stay as they were. A buffer there
    /// (also one with changes not written) is left as it is. Only in the settings file, or with "set"
    /// </summary>
    internal static bool StartBuffer { get; set; } = DefaultStartBuffer;

    internal const bool DefaultStartBuffer = true;

    /// <summary>
    /// The shell starts with the splash screen: the name in letters of lines and the version (setting "splash", on
    /// unless turned off; typed in at a terminal only). Only in the settings file, or with "set"
    /// </summary>
    internal static bool Logo { get; set; } = DefaultLogo;

    internal const bool DefaultLogo = true;

    /// <summary>
    /// How many lines peek shows when none are given (setting "peeklines", 1 to 1000 or auto, the default; only in the
    /// settings file, or with "set")
    /// </summary>
    internal static int PeekLines { get; set; } = DefaultPeekLines;

    internal const int DefaultPeekLines = 15;

    /// <summary>
    /// "peeklines" auto: a peek is as high as the window has room for (PeekLines is then the default, where there is no
    /// window: in a script)
    /// </summary>
    internal static bool PeekLinesAuto { get; set; } = true;

    internal const string AutoPeekLines = "auto";

    /// <summary>
    /// How many lines "peek +" and "peek -" move the window of the last peek (setting "peekstep", 1 to 1000;
    /// only in the settings file, or with "set")
    /// </summary>
    internal static int PeekStep { get; set; } = DefaultPeekStep;

    /// <summary>
    /// How many lines "peek ++" and "peek --" move it (setting "peekbigstep")
    /// </summary>
    internal static int PeekBigStep { get; set; } = DefaultPeekBigStep;

    internal const int DefaultPeekStep = 1;
    internal const int DefaultPeekBigStep = 5;

    /// <summary>
    /// Enter on an empty line, right after a peek, moves the window of the last peek on by EnterStep lines and shows
    /// it, to read a file on, and Shift+Enter moves it up (setting "peekenter", on unless turned off). At a terminal only. Only in the settings
    /// file, or with "set"
    /// </summary>
    internal static bool PeekEnter { get; set; } = DefaultPeekEnter;

    internal const bool DefaultPeekEnter = true;

    /// <summary>
    /// How many lines Enter (and Shift+Enter, up) after a peek moves the window (setting "enterstep", 1 to 1000)
    /// </summary>
    internal static int EnterStep { get; set; } = DefaultEnterStep;

    internal const int DefaultEnterStep = 2;

    /// <summary>
    /// How far apart the tab stops are (setting "tabspaces", 1 to 8): Tab typed in a line of input puts in blanks up to
    /// the next one, and a tab in a file is shown up to the next one
    /// </summary>
    internal static int TabSpaces { get; set; } = DefaultTabSpaces;

    internal const int DefaultTabSpaces = 4;

    /// <summary>
    /// The setting tabspaces from the settings file: a whole number from 1 to 8, else the default
    /// </summary>
    internal static int ParseTabSpaces(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var spaces) && spaces is >= 1 and <= 8 ? spaces : DefaultTabSpaces;

    /// <summary>
    /// A step of peek, or the lines it shows, from the settings file: a whole number from 1 to 1000, else the default
    /// </summary>
    internal static int ParsePeekStep(string? value, int fallback) =>
        ShellSession.IsNumber(value?.Trim(), out var lines) && lines is >= 1 and <= 1000 ? lines : fallback;

    /// <summary>
    /// How many changes of files "undo" can go back through (setting "undosteps", 10 to 200; only in the settings
    /// file, or with "set")
    /// </summary>
    internal static int UndoSteps { get; set; } = DefaultUndoSteps;

    internal const int DefaultUndoSteps = 50;

    /// <summary>
    /// How many commands typed in the shell are kept in commandhistory.txt in the data directory, for the next start
    /// (setting "commandhistory", 0 to 200; 0: none kept in a file, the last 50 while Beeline runs). See ShellHistory
    /// </summary>
    internal static int HistoryCount { get; set; } = DefaultHistoryCount;

    internal const int DefaultHistoryCount = 50;
    private const int MaxHistoryCount = 200;

    /// <summary>
    /// The commands kept from the settings file: a whole number from 0 to 200, else the default
    /// </summary>
    internal static int ParseHistoryCount(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var count) && count <= MaxHistoryCount
            ? count
            : DefaultHistoryCount;

    // The fewest and the most steps the setting takes (all steps together keep at most ShellSession.UndoMaxBytes)
    private const int MinUndoSteps = 10;
    private const int MaxUndoSteps = 200;

    /// <summary>
    /// The steps of undo from the settings file: a whole number from 10 to 200, else the default. 1 to 9, which Blyant
    /// once took (1 to 50), are 10: the fewest steps there are now, not the default
    /// </summary>
    internal static int ParseUndoSteps(string? value) =>
        !ShellSession.IsNumber(value?.Trim(), out var steps) || steps is < 1 or > MaxUndoSteps
            ? DefaultUndoSteps
            : Math.Max(steps, MinUndoSteps);

    /// <summary>
    /// The directory the shell starts in when none is given (setting "startdir"): a path ("~/notes" from the home
    /// directory), "last" (the one it was left in, kept as "lastdir"), or empty: the one Beeline is started in
    /// </summary>
    internal static string StartSetting { get; set; } = string.Empty;

    /// <summary>
    /// The directory the shell was left in (setting "lastdir"), where it starts with startdir=last
    /// </summary>
    internal static string LastDirectory { get; set; } = string.Empty;

    /// <summary>
    /// $file when the shell was left (setting "lastfile"): $file again in the next shell typed in at a terminal,
    /// while the file is there
    /// </summary>
    internal static string LastFile { get; set; } = string.Empty;

    /// <summary>
    /// $line when the shell was left (setting "lastline", with lastfile: the line of that file; empty: none).
    /// $line again in the next shell typed in at a terminal, while the file has that line
    /// </summary>
    internal static int? LastLine { get; set; }

    /// <summary>
    /// The line of lastline from the settings file: a whole number from 0 (the top of an empty file), else none
    /// </summary>
    internal static int? ParseLastLine(string? value) =>
        ShellSession.IsNumber(value?.Trim(), out var line)
            ? line
            : null;

    // The value of startdir for the directory the shell was left in
    private const string Last = "last";

    /// <summary>
    /// The directory the shell starts in when none is given: that of the setting startdir, else the current one. One
    /// that is not there (moved, a drive taken out, a path of another system) is told (note), and the current one is
    /// used: the shell always starts
    /// </summary>
    internal static string StartIn(string current, out string? note)
    {
        note = null;
        var set = StartSetting.Trim();
        var wanted = string.Equals(set, Last, StringComparison.OrdinalIgnoreCase) ? LastDirectory.Trim() : set;
        if (wanted.Length == 0) return current;
        if (FullPath(wanted, current) is { } path && Directory.Exists(path)) return path;
        note = Lang.F("The start directory {0} is not there: Beeline starts here", wanted);
        return current;
    }

    // A path of the setting as a full path ("~" is the home directory), or null if it is not a path
    private static string? FullPath(string path, string current)
    {
        try
        {
            return Path.GetFullPath(FromHome(path), current);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>
    /// A path typed with "~" for the home directory ("~", "~/notes") as a path from it; another path as it is
    /// </summary>
    internal static string FromHome(string path)
    {
        if (path != "~" && !path.StartsWith("~/") && !path.StartsWith("~" + Path.DirectorySeparatorChar)) return path;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return path.Length == 1 ? home : Path.Combine(home, path[2..]);
    }

    /// <summary>
    /// A shell typed in at a terminal is left: with startdir=last the directory it is left in is kept (lastdir),
    /// to start there next time, and $file (lastfile) with $line (lastline: the line of that file, or none),
    /// to be $file and $line again. Saved when one of them changed
    /// </summary>
    internal static void RememberLast(string directory, string? file = null, int? line = null)
    {
        // Only these two lines of the settings file are changed: a setting edited by hand in another program meanwhile
        // (without "reload") is kept. A path with a line break (Linux allows it) would break the file: not kept
        var changed = new List<(string Name, string Value)>();
        if (string.Equals(StartSetting.Trim(), Last, StringComparison.OrdinalIgnoreCase) && LastDirectory != directory &&
            FileOperations.FitsOnALine(directory, false))
        {
            LastDirectory = directory;
            changed.Add(("lastdir", directory));
        }

        // (the buffer is not kept: it is $file at every start with the setting startbuffer, and without it $file is the
        // file worked on last. Work in the buffer is work on the file of the buffer, from no line; a buffer without a file
        // leaves the last file as it was)
        if (Buffers.IsBufferPath(file)) (file, line) = (Buffers.Of(Buffers.Main)?.Source, null);
        // ($line goes with $file: the line of another file is not kept for this one. Both are written, as another Beeline
        // may have written its own file meanwhile)
        if (file is not null && FileOperations.FitsOnALine(file, false) && (LastFile != file || LastLine != line))
        {
            changed.Add(("lastfile", file));
            LastFile = file;
            LastLine = line;
            changed.Add(("lastline", line?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty));
        }

        if (changed.Count > 0) FileIo.SaveSettingValues(changed);
    }

    /// <summary>
    /// Run the shell in the window of Beeline until it is left ("exit", or the window closed)
    /// </summary>
    /// <param name="window">The window (AsciiCanvas), split: what the commands show above, the line typed at the bottom</param>
    /// <param name="directory">The directory it starts in</param>
    /// <param name="note">Told when the shell starts (the start directory is not there ...)</param>
    /// <param name="start">The files Beeline was started with (null: none)</param>
    internal static void Run(SplitWindow window, string directory, string? note = null, StartFiles.Start? start = null)
    {
        var canvas = window.Output.Canvas;
        // The close button (Alt+F4, Cmd+Q) is held, and taken where nothing is done halfway: while a key is awaited (at
        // the prompt, a question, a pause, a line of input) the window closes at once, as the key read takes the request
        // (CloseRequested, which ends the read: OperationCanceledException); while a command runs, the command ends
        // first (WithCloseHeld)
        canvas.InterceptClose = true;
        window.Input.CloseRequested += canvas.Exit;
        // (Beeline asked to stop by the system, SIGTERM on Linux and macOS: as the close button)
        CloseRequest = () => canvas.Input.Post(new CloseRequestedEvent());

        // A key typed in the window, not shown (the shell shows what it takes itself), read by the last row of the
        // window (TerminalConsole is given it). Ctrl+C is a key there. (What is written is shown before it waits)
        ConsoleKeyInfo ReadKey() => window.Shown(() => TerminalConsole.ReadKey(true));

        var session = new ShellSession(window.Reader, window.Output.Out, window.Errors, directory, true)
        {
            AroundCommand = run => WithCloseHeld(canvas, run),
            StartNote = note,
            Started = start,
            Clipboard = true,
            ClearScreen = window.Clear,
            // (read for each page: the window can be made larger or smaller meanwhile, and the pages are the upper part)
            WindowSize = () => window.OutputSize,
            ReadKey = ReadKey,
            PromptOutput = window.Input.Out,
            ShowPromptLines = window.ShowLines,
            ShowDirectory = window.ShowDirectory,
            ShowList = window.ShowList,
            ShowProgress = window.ShowProgress,
            // (Esc or Ctrl+C typed while a long task runs; the keys typed around it are read later, as typed)
            StopRequested = () => window.Input.TakeKey(press =>
                press.Key == Key.Escape ||
                (press.Key == Key.C && (press.Modifiers & KeyModifiers.Control) != 0)),
            ShowTyped = window.ShowTyped,
            StartCommand = window.StartCommand,
            ShowStyledLine = window.ShowStyledLine,
            ShowLineMode = window.ShowLineMode,
            // (also of a line read whole, with the setting completion off)
            KeyPasted = () => window.Input.LastKeyPasted
        };
        SystemClipboard.Window = () => canvas.Clipboard;
        session.ReadLinesWith(ReadKey, () => canvas.Columns > 0 ? canvas.Columns : 80);
        // (Beeline stopped by the system: the file of "again edit" is not left on the disk)
        WatchCloseSignals(ShellSession.DeleteOwnCommandsFile);
        try
        {
            Run(session);
        }
        catch (OperationCanceledException) when (canvas.Closed.IsCancellationRequested)
        {
            // The window was closed while the shell waited for a key: Beeline ends as with "exit"
        }
        finally
        {
            CloseRequest = null;
            RememberLast(session.Directory, session.WorkedFile, session.WorkedLine);
            window.Show();
        }
    }

    // Asks the window to close, as the close button does (null: no window)
    private static Action? CloseRequest { get; set; }

    // A command run while the window holds a close (the close button, Alt+F4): the command ends first, so a directory
    // copied or moved is never left half done, and then Beeline ends, as with "exit" (false). The host would wait for it
    // only a moment. A close taken by a key read within the command (a question, a pause) has closed the window there.
    // What else came meanwhile (keys typed ahead, a resize) is put back in its order, for the next read
    internal static bool WithCloseHeld(CellCanvas canvas, Func<bool> run)
    {
        var going = run();
        List<InputEvent> waiting = [];
        while (canvas.Input.TryRead(out var input)) waiting.Add(input);
        foreach (var input in waiting.Where(input => input is not CloseRequestedEvent)) canvas.Input.Post(input);
        return going && !waiting.Any(input => input is CloseRequestedEvent);
    }

    // What is done when the terminal is closed (SIGHUP) or Beeline is asked to stop (SIGTERM; on Windows logging off or
    // shutting down): the actions may only write files, as the terminal can be gone. Each action once (the signals are
    // registered once)
    private static readonly List<Action> CloseActions = [];
    private static readonly List<System.Runtime.InteropServices.PosixSignalRegistration> Signals = [];

    private static void WatchCloseSignals(Action action)
    {
        lock (CloseActions)
        {
            if (!CloseActions.Contains(action)) CloseActions.Add(action);
        }

        if (Signals.Count > 0) return;
        System.Runtime.InteropServices.PosixSignal[] signals =
            [System.Runtime.InteropServices.PosixSignal.SIGHUP, System.Runtime.InteropServices.PosixSignal.SIGTERM];
        foreach (var signal in signals)
        {
            try
            {
                Signals.Add(System.Runtime.InteropServices.PosixSignalRegistration.Create(signal, context =>
                {
                    // (the window is there: closed as with its close button, so a command that runs ends first, and
                    // Beeline ends as with "exit")
                    if (CloseRequest is { } close && !OperatingSystem.IsWindows())
                    {
                        context.Cancel = true;
                        close();
                        return;
                    }

                    Action[] actions;
                    lock (CloseActions) actions = [.. CloseActions];
                    foreach (var each in actions)
                    {
                        try
                        {
                            each();
                        }
                        catch
                        {
                            // Beeline is stopping: there is nobody to tell
                        }
                    }
                }));
            }
            catch (Exception e) when (e is PlatformNotSupportedException or IOException)
            {
                // Not on this system
            }
        }
    }

    /// <summary>
    /// Run a shell (of the terminal, or of a test) until it is left
    /// </summary>
    internal static int Run(ShellSession session)
    {
        Current = session;
        try
        {
            return session.Run();
        }
        finally
        {
            // (typed in at the prompt: the window of the last peek, for the next shell, when this shell changed it; none
            // when it was forgotten. Also when the window was closed while a key was awaited)
            if (session is { Terminal: true, LastPeekChanged: true }) PeekMarks.SetLast(session.LastPeekKept, session.PeeksToKeep);
            Current = null;
            // (the file of "again edit": its commands are not kept on the disk)
            ShellSession.DeleteCommandsFile();
        }
    }
}
