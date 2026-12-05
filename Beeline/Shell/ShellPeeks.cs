using System.Globalization;

namespace Beeline;

/// <summary>
/// "peek save", "peek back" and "peek saved": windows of peek kept to come back to (see PeekMarks), and the window of
/// the last peek kept for the next shell
/// </summary>
internal sealed partial class ShellSession
{
    // The words after peek that save, show again and list the windows kept (taken as these, not as files: a file of
    // that name is "./save")
    internal static readonly string[] PeekMarkWords = ["save", "back", "saved", "recall"];

    // The window a look at the file peeked now started with ("open plot.md +40", "peek plot.md", "peek back", a row of
    // recent or find -t), as its height was then; "pr" goes back to it. Moving the window ("+", "G", "/storm") keeps it,
    // and a peek of another file starts a new one. In memory only (null: none)
    private (string Path, int First, int Count, PeekSize Size)? _peekRecalled;

    // The command running now starts a look at a file: the window it shows is the one "pr" goes back to
    private bool _lookStarts;

    // The window of the last peek of this shell, as PeekMarks keeps it (null: none)
    private PeekMarks.Window? LastPeekWindow =>
        _lastPeek is { } last ? new PeekMarks.Window(last.Path, last.First, last.Count) : null;

    // A window kept for the next shell that was as high as the window of Beeline had room for (peeklines auto): from its
    // first line to the end (the most lines peeks.txt takes from there)
    private static int AutoCount(int first) => int.MaxValue - first + 1;

    /// <summary>
    /// The window of the last peek, as it is kept for the next shell: one as high as there was room for is kept as that,
    /// so it is as high as the window of the next shell has room for
    /// </summary>
    internal PeekMarks.Window? LastPeekKept =>
        LastPeekWindow is not { } window ? null
        : _peekSize == PeekSize.Auto ? window with { Count = AutoCount(window.First) }
        : window with { Rows = _peekSize == PeekSize.Rows };

    /// <summary>
    /// The window of the last peek was changed in this shell (a peek, forget): it is kept for the next shell when it is
    /// left. A window taken from the shell left before, and not changed, is left in peeks.txt as it is, also when its
    /// file was not there when this shell started (a drive not plugged in)
    /// </summary>
    internal bool LastPeekChanged => _lastPeekChanged;

    private bool _lastPeekChanged;

    // The windows of the files peeked in this shell and left for another, the newest first: in memory, until they are
    // written at the next prompt (see KeepPeeksLeft). Moving around in a file is not leaving it, so it writes nothing
    private List<PeekMarks.Window> _peeksLeft = [];

    // One of them was added since they were written
    private bool _peeksUnwritten;

    // The last line the last peek showed, as it was shown (null: none, or a peek of the shell before, not shown yet)
    private int? _peekLast;

    // The last peek as "recent" lists it, with the last line it showed. Null: none, one that showed no lines, the buffer
    // (which is no file), or a file no longer there (renamed in another window: it is listed there by the new name)
    private PeekMarks.Window? PeekListed =>
        LastPeekKept is { } kept && _peekLast is { } last && !Buffers.IsBufferPath(kept.Path) && File.Exists(kept.Path)
            ? kept with { LastShown = last }
            : null;

    // Another file is peeked: the window of the one before it is where it was left
    private void PeekLeft()
    {
        // (a window from the shell before, not shown here: another shell may have peeked the file since. Listed only when
        // the file is not listed yet)
        if (!_lastPeekChanged && LastPeekWindow is { } restored)
        {
            PeekMarks.Load();
            if (PeekMarks.Recent.Any(recent => FileOperations.SamePath(recent.Path, restored.Path)) || ShownWindow() is not { } shown) return;
            _peekLast = (int)Math.Min((long)shown.First + shown.Count - 1, int.MaxValue);
        }

        if (PeekListed is not { } window) return;
        _peeksLeft = PeekMarks.Latest([window], _peeksLeft);
        _peeksUnwritten = true;
    }

    // At the prompt: the windows of the files left since the last one, written at once (a script that peeks many files
    // is one write)
    private void KeepPeeksLeft()
    {
        if (!_peeksUnwritten) return;
        _peeksUnwritten = !PeekMarks.Add(_peeksLeft);
        if (_peeksUnwritten) return;
        // (written: another window of Beeline can put newer ones before them. Not written, they stay in memory, and so do
        // those with a path the file cannot keep)
        _peeksLeft.RemoveAll(window => FileOperations.FitsOnALine(window.Path, true));
    }

    /// <summary>
    /// The windows not written yet when the shell is left, the newest first: the last peek too
    /// </summary>
    internal IReadOnlyList<PeekMarks.Window> PeeksToKeep =>
        PeekMarks.Latest(PeekListed is { } window ? [window] : [], _peeksLeft);

    // The rows "recent" has for peeks: the latest of each file, the newest first, the file peeked now at the top, at the
    // window shown now (so it can be brought back from the list after other commands)
    private List<PeekMarks.Window> RecentPeeks()
    {
        PeekMarks.Load();
        List<PeekMarks.Window> now = PeekShownNow() is { } shown ? [shown] : [];
        return [.. PeekMarks.Latest(now, PeekMarks.Latest(_peeksLeft, PeekMarks.Recent)).Take(RecentFiles)];
    }

    // The last peek as "recent" lists it, with the last line it showed: also one of the shell before, not shown here yet
    // (the lines it would show). Null as for PeekListed: none, the buffer, or a file no longer there
    private PeekMarks.Window? PeekShownNow()
    {
        if (PeekListed is { } listed) return listed;
        if (LastPeekKept is not { } kept || Buffers.IsBufferPath(kept.Path) || !File.Exists(kept.Path) || ShownWindow() is not { } shown) return null;
        return kept with { LastShown = (int)Math.Min((long)shown.First + shown.Count - 1, int.MaxValue) };
    }

    // The windows of the files left follow a file renamed or moved
    private void PeeksLeftFollow(string from, string to) =>
        _peeksLeft = PeekMarks.Followed(_peeksLeft, from, to);

    // A window of "recent" shown again, as the file is now ("open 10", "peek 10"): as high as it was. One that was as
    // high as the room there was is as high as the setting peeklines tells now
    private void PeekRecent(PeekMarks.Window window)
    {
        var auto = window.Count == AutoCount(window.First);
        PeekLinesFrom(window.Path, window.First, auto ? Shell.PeekLines : window.Count,
            sized: window.Rows ? PeekSize.Rows : auto ? DefaultPeekSize : PeekSize.Lines);
    }

    // The window of the last peek as it was shown
    private PeekMarks.Window? ShownWindow()
    {
        // (the lines shown, when there was no room for all of the window)
        var kept = LastPeekWindow;
        if (_peekShownLines is { } shownLines) kept = kept! with { Count = shownLines };
        else if (kept is not null && _peekSize == PeekSize.Auto) kept = kept with { Count = HeightNow(kept.Path, kept.Count) };
        // (never past the end of the file: those lines are not there)
        if (kept is not null && LineCount(kept.Path).Count is { } there && (long)kept.First + kept.Count - 1 > there)
        {
            kept = kept with { Count = Math.Max(1, there - kept.First + 1) };
        }

        return kept;
    }

    // The window of the last peek of the shell left last, when its file is there (a shell typed in at a terminal)
    private void RestoreLastPeek()
    {
        PeekMarks.Load();
        if (PeekMarks.Last is not { } window || !File.Exists(window.Path)) return;
        _lastPeek = (window.Path, window.First, window.Count, StampOf(window.Path), HashOf(window.Path));
        // (as high as the room there was: as high as the setting peeklines is now)
        var auto = window.Count == AutoCount(window.First);
        if (auto) _lastPeek = _lastPeek.Value with { Count = Shell.PeekLines };
        _peekSize = window.Rows ? PeekSize.Rows : auto ? DefaultPeekSize : PeekSize.Lines;
    }

    // A hash of the text of a file, as the last peek keeps it for autopeek (0 when it cannot be read, or the
    // setting is off: the file is then not read when the shell starts)
    private static int HashOf(string path)
    {
        if (!Shell.AutoPeek) return 0;
        try
        {
            return FileOperations.FileLength(path) > AutoPeekReadLimit ? 0 : TextFile.Load(path).Text.GetHashCode();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return 0;
        }
    }

    // "peek save", "peek save intro", "peek save -d intro", "peek back", "peek back intro", "peek back 2", "peek saved"
    // ("filter storm", "-t harbour"). False when the words are not these (a peek of a file)
    private bool PeekMark(List<string> words, string argument)
    {
        var kind = words[0].ToLowerInvariant();
        if (!PeekMarkWords.Contains(kind)) return false;
        switch (kind)
        {
            case "saved":
                ListSavedPeeks(AfterWords(argument, 1));
                return true;
            case "save":
                SavePeek([.. words.Skip(1)]);
                return true;
            case "recall":
                PeekRecall(words.Count);
                return true;
            default:
                PeekBack([.. words.Skip(1)]);
                return true;
        }
    }

    // "peek recall" ("pr"): the window the file peeked now was opened with, shown again as the file is now (at the end of a
    // file that got shorter). The window it leaves is then the one to go back to: "pr" again goes there
    private void PeekRecall(int words)
    {
        if (words > 1)
        {
            Error(Lang.T("peek recall takes nothing after it (pr goes back to where you opened the file)"));
            return;
        }

        // (always of the file peeked now: a peek of another file keeps that one. A buffer dropped is no file to go back to)
        if (_peekRecalled is not { } recalled || _lastPeek is not { } now || (Buffers.IsBufferPath(recalled.Path) && !File.Exists(recalled.Path)))
        {
            Error(Lang.T("Nothing to go back to: open or peek a file first, then pr brings back that window"));
            return;
        }

        var left = (now.Path, now.First, now.Count, _peekSize);
        PeekLinesFrom(recalled.Path, recalled.First, recalled.Count, sized: recalled.Size);
        if (_lastPeek is { } shown && FileOperations.SamePath(shown.Path, recalled.Path)) _peekRecalled = left;
    }

    // A window of peek shown: the one "pr" goes back to, when it starts a look, or is of another file
    private void KeepRecalled()
    {
        if (_lastPeek is not { } shown || (!_lookStarts && _peekRecalled is { } kept && FileOperations.SamePath(kept.Path, shown.Path))) return;
        _peekRecalled = (shown.Path, shown.First, shown.Count, _peekSize);
    }

    // "peek save [name]": the window of the last peek kept; "peek save -d [name]": a window kept deleted
    private void SavePeek(List<string> words)
    {
        var delete = words.Count > 0 && words[0] == "-d";
        if (delete) words.RemoveAt(0);
        if (words.Count > 1 || (words.Count == 1 && words[0].StartsWith('-')))
        {
            Error(Lang.T("Give one name, or none: peek save, peek save intro, peek save -d intro"));
            return;
        }

        var name = words.Count == 1 ? words[0] : string.Empty;
        if (name.Length > 0 && !PeekMarks.IsName(name))
        {
            Error(Lang.F("Not a name for a saved peek: {0} (a letter first, then letters, digits, - and _)", name));
            return;
        }

        if (delete)
        {
            if (!PeekMarks.Remove(name, out var removed))
            {
                Error(name.Length > 0
                    ? Lang.F("No saved peek named {0} (peek saved lists them)", name)
                    : Lang.T("No peek saved without a name (peek saved lists them)"));
                return;
            }

            if (Failed(removed)) return;
            // (the window deleted: no longer one to go back to on the info line)
            if (_lastWindow == PeekMarks.KeyOf(name)) _lastWindow = null;
            EventLog.Add(DialogText.LogShell + ": peek save -d"); // English: the log (never the name or the path)
            Line(name.Length > 0 ? Lang.F("Saved peek {0} deleted", PeekMarks.KeyOf(name)) : Lang.T("Saved peek deleted"));
            return;
        }

        if (ShownWindow() is not { } window)
        {
            Error(Lang.T("No file peeked yet: peek a file first (peek plot.md)"));
            return;
        }

        // (a window kept is a file and its lines: the buffer is written to a file first)
        if (Buffers.IsBufferPath(window.Path))
        {
            Error(Lang.T("A window of $buffer is not kept: write notes.md, then peek it and save the window"));
            return;
        }

        // (a tab or a line break in the path, as Linux and macOS allow: it would break the line of peeks.txt)
        if (!FileOperations.FitsOnALine(window.Path, true))
        {
            Error(Lang.F("A path with a tab or a line break cannot be saved: {0}", window.Path));
            return;
        }

        if (Failed(PeekMarks.Set(name, window))) return;
        _lastWindow = PeekMarks.KeyOf(name);
        EventLog.Add(DialogText.LogShell + ": peek save"); // English: the log (never the name or the path)
        var lines = RangeText(window);
        Line(name.Length > 0
            ? Lang.F("Saved as {0}: lines {1} of {2} (peek back {0})", PeekMarks.KeyOf(name), lines, window.Path)
            : Lang.F("Saved: lines {0} of {1} (peek back)", lines, window.Path));
    }

    // "peek back", "peek back intro", "peek back 2" (row 2 of peek saved): the window kept shown again, as the file is
    // now; it is then the last peek, so "+" and "." go on from it
    private void PeekBack(List<string> words)
    {
        if (words.Count > 1)
        {
            Error(Lang.T("Give one name or row, or none: peek back, peek back intro, peek back 2"));
            return;
        }

        if (!PeeksRead()) return;
        var saved = PeekMarks.Saved;
        PeekMarks.Window? window;
        string name;
        // (a number is a row: a name starts with a letter)
        if (words is [{ Length: > 0 } only] && only.All(char.IsAsciiDigit))
        {
            var row = IsNumber(words[0], out var number) ? number : 0;
            if (row < 1 || row > saved.Count)
            {
                Error(saved.Count == 0
                    ? Lang.T("No peeks saved yet: peek save keeps the window of the last peek")
                    : Lang.F("No saved peek {0}: {1} are saved (peek saved lists them)", words[0], saved.Count));
                return;
            }

            window = saved[row - 1].Window;
            name = saved[row - 1].Name;
        }
        else
        {
            name = words.Count == 1 ? words[0] : string.Empty;
            // ("peek back" with no window saved without a name: the one saved or brought back last, as the info line
            // shows it, or else the last of "peek saved")
            if (name.Length == 0 && saved.Count > 0 && PeekMarks.Get(name) is null)
            {
                name = saved.Any(entry => entry.Name == _lastWindow) ? _lastWindow! : saved[^1].Name;
            }

            window = PeekMarks.Get(name);
            if (window is null)
            {
                Error(name.Length > 0
                    ? Lang.F("No saved peek named {0} (peek saved lists them)", name)
                    : Lang.T("No peeks saved yet: peek save keeps the window of the last peek"));
                return;
            }
        }

        if (!File.Exists(window.Path))
        {
            Error(Lang.F("Not found: {0}", window.Path));
            return;
        }

        // (the window to go back to, on the info line)
        _lastWindow = PeekMarks.KeyOf(name);
        _lookStarts = true;
        // (as the window of the last peek is shown again: at the end of a file that got shorter)
        PeekLinesFrom(window.Path, window.First, window.Count, sized: PeekSize.Lines);
    }

    // The windows kept, read from the file now; false (and told) when it cannot be read: what is saved is not known
    private bool PeeksRead()
    {
        PeekMarks.Load();
        return ListRead(PeekMarks.IsUnreadable, PeekMarks.FileName);
    }

    // A list of Beeline's own just read: false (and told) when its file was there but could not be read
    private bool ListRead(bool unreadable, string fileName)
    {
        if (unreadable) Error(Lang.F("{0}: {1}", fileName, DialogText.ErrorReadingFile));
        return !unreadable;
    }

    // "peek saved": the windows kept, numbered for "peek back 2": the name ("-" for the one without a name), the lines
    // and the file, marked "(missing)" when it is not there. "filter storm": those with a text in the name or the path
    // (or a pattern that fits the name or the name of the file: "ch*"); "-t harbour": those with a text in the lines
    // of the window, as the file is now, with the first line found ("chapter-3.md:43  The harbour lights"). Both can
    // be given; the rows keep the numbers of the whole list
    private void ListSavedPeeks(string rest)
    {
        var (before, search) = TextOption(rest);
        before = before.Trim();
        string? filter = null;
        if (before.Length > 0)
        {
            if (!CommandLine.Name(before).Equals("filter", StringComparison.OrdinalIgnoreCase))
            {
                Error(Lang.T("After peek saved: filter text, -t text, or both"));
                return;
            }

            var typed = Rest(before).Trim();
            filter = Unquoted(typed) ?? typed;
        }

        if (filter is { Length: 0 } || search is { Length: 0 })
        {
            Error(Lang.T("Give a text: peek saved filter storm, peek saved -t harbour"));
            return;
        }

        if (!PeeksRead()) return;
        var saved = PeekMarks.Saved;
        if (saved.Count == 0)
        {
            Line(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"));
            return;
        }

        var pattern = search is not null ? FileSearch.WildcardText(search) : null;
        var rows = new List<(int Number, string Name, PeekMarks.Window Window, (int Line, string Text)? Found)>();
        for (var i = 0; i < saved.Count; i++)
        {
            var (name, window) = saved[i];
            if (filter is not null && !Fits(filter, window.Path, name)) continue;
            (int, string)? found = null;
            if (pattern is not null)
            {
                found = FirstLineInWindow(window, pattern);
                if (found is null) continue;
            }

            rows.Add((i + 1, name, window, found));
        }

        if (rows.Count == 0)
        {
            Line(search is null ? Lang.F("No saved peeks with {0} in the name or path", filter!)
                : filter is null ? Lang.F("No saved peeks with {0} in the lines", search)
                : Lang.F("No saved peeks with {0} in the name or path and {1} in the lines", filter, search));
            return;
        }

        _otherList = "peek saved";
        var width = saved.Count.ToString(CultureInfo.InvariantCulture).Length;
        var nameWidth = rows.Max(row => Math.Max(row.Name.Length, 1));
        var placeWidth = rows.Max(row => Place(row.Window, row.Found).Length);
        foreach (var (number, name, window, found) in rows)
        {
            var shown = found is { } line
                ? Place(window, found).PadRight(placeWidth) + "  " + line.Text
                : Place(window, null).PadRight(placeWidth) + "  " + window.Path +
                  (File.Exists(window.Path) ? string.Empty : " " + Lang.T("(missing)"));
            Row(number, width, (name.Length > 0 ? name : "-").PadRight(nameWidth) + "  " + shown);
        }

        // The lines of a window ("40-49"), or the file and the line found in it ("chapter-3.md:43")
        static string Place(PeekMarks.Window window, (int Line, string Text)? found) =>
            found is { } line
                ? Path.GetFileName(window.Path) + ":" + line.Line.ToString(CultureInfo.InvariantCulture)
                : RangeText(window);
    }

    // The lines of a window, as "40-49" (in long: a window read from a file edited by hand can end past int)
    private static string RangeText(PeekMarks.Window window) =>
        window.First.ToString(CultureInfo.InvariantCulture) + "-" +
        ((long)window.First + window.Count - 1).ToString(CultureInfo.InvariantCulture);

    // The first line of a window with a text, as the file is now: its number and its text (trimmed). Null when none
    // has it, or the file is gone or cannot be read
    private static (int Line, string Text)? FirstLineInWindow(PeekMarks.Window window, System.Text.RegularExpressions.Regex pattern)
    {
        List<string> lines;
        try
        {
            if (!File.Exists(window.Path)) return null;
            lines = LinesOfText(TextFile.Load(window.Path).Text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }

        // (the lines peek back shows: at the end of a file that got shorter, the last lines, as many)
        var last = (int)Math.Min((long)window.First + window.Count - 1, lines.Count);
        var first = window.First;
        if ((long)window.First + window.Count - 1 > lines.Count) first = Math.Max(1, last - window.Count + 1);
        for (var number = first; number <= last; number++)
        {
            if (FileSearch.Matches(pattern, lines[number - 1])) return (number, lines[number - 1].Trim());
        }

        return null;
    }
}
