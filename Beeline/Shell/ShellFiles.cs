using System.Diagnostics;
using System.Globalization;

namespace Beeline;

/// <summary>
/// The commands of the shell that work on files: new, mkdir, rename, copy, move, delete, peek and find, and adding to
/// and taking off the hotlist. They keep the rules of FileRules (ProtectionOf, ConfirmDeleteOf, PathMoved ...), and
/// every file operation is logged
/// </summary>
internal sealed partial class ShellSession
{
    /// <summary>
    /// The words of what follows a command: separated by blanks, or between double quotes ("my notes.md")
    /// </summary>
    internal static List<string> Words(string text)
    {
        var words = new List<string>();
        var word = new System.Text.StringBuilder();
        var quoted = false;
        var started = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                // (in quotes, "" is a quote: "say ""hi""" is say "hi", and """" is ")
                if (quoted && i + 1 < text.Length && text[i + 1] == '"')
                {
                    word.Append('"');
                    i++;
                    continue;
                }

                quoted = !quoted;
                started = true;
                continue;
            }

            if (char.IsWhiteSpace(c) && !quoted)
            {
                if (started) words.Add(word.ToString());
                word.Clear();
                started = false;
                continue;
            }

            word.Append(c);
            started = true;
        }

        if (started) words.Add(word.ToString());
        return words;
    }

    /// <summary>
    /// A text written in quotes, as one word: a quote in it is doubled ("my ""best"" notes.md"), so Words and Unquoted
    /// give it back as it is
    /// </summary>
    internal static string Quoted(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";

    /// <summary>
    /// A text that is one word only in quotes: with a blank in it, or a quote (a name on Linux and macOS can have one)
    /// </summary>
    internal static bool NeedsQuotes(string text) => text.Any(char.IsWhiteSpace) || text.Contains('"');

    /// <summary>
    /// A path as a command takes it: in quotes when it needs them ("convert {0} utf8" in a hint)
    /// </summary>
    internal static string PathTyped(string path) => NeedsQuotes(path) ? Quoted(path) : path;

    // The word of a file a command is given, with "@" the file worked on ($file): null, and told, when "@" is none yet
    // (replace, convert, tag: they take the file only, not the line "@" also stands for)
    private string? FileWord(string word)
    {
        if (word != "@") return word;
        if (_file is null) Error(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"));
        return _file;
    }

    /// <summary>
    /// A text that is all in one pair of quotes: the text in them, with "" in them made one quote ("""" is ", and
    /// "say ""hi""" is say "hi"). Null when it is not ("a" "b", "a"b, a text without quotes): it is then taken as typed
    /// </summary>
    internal static string? Unquoted(string text)
    {
        if (text.Length < 2 || text[0] != '"' || text[^1] != '"') return null;
        var inner = new System.Text.StringBuilder();
        for (var i = 1; i < text.Length - 1; i++)
        {
            if (text[i] == '"')
            {
                // (a quote alone closes the quotes before the end)
                if (i + 1 >= text.Length - 1 || text[i + 1] != '"') return null;
                i++;
            }

            inner.Append(text[i]);
        }

        return inner.ToString();
    }

    // The file or directory of a word (a row of the last list, or a path), which must be there: null (and told) if not
    private Item? Existing(string word)
    {
        var item = Resolve(word, false);
        if (item is null) return null;
        var isDirectory = System.IO.Directory.Exists(item.Path);
        // (File.Exists: a link to a file that is not there is found too, on Linux and macOS, so delete, rename and move
        // take the link itself)
        if (isDirectory || File.Exists(item.Path)) return item with { IsDirectory = isDirectory };
        Error(Lang.F("Not found: {0}", item.Path));
        return null;
    }

    // The file a command works on (print, spell, format): the one given (a file, a row of the last list, a $name), else
    // $file. Null, and told: no file yet, one not there, or a directory
    private string? FileToWorkOn(string? word, string command)
    {
        if (word is null)
        {
            if (_file is null) Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            return _file;
        }

        if (Existing(word) is not { } item) return null;
        if (!item.IsDirectory) return item.Path;
        Error(Lang.F("{0} is a directory: {1} works on a file", item.Path, command));
        return null;
    }

    // Told and false when Beeline uses the file or directory (its settings, its lists)
    // ("itself": renamed, moved or deleted, so a link is the link, not what it points to)
    private bool Protected(Item item, bool itself = false)
    {
        // (the buffer: not renamed, moved, deleted or converted; write gives it a file)
        if (RefusedBuffer(item.Path)) return true;
        if (FileRules.ProtectionOf(item.Path, item.IsDirectory, itself) is not { } why) return false;
        Error(Lang.F("{0}: {1}", why, item.Path));
        return true;
    }

    // A result that is not DialogText.Success: told, and true (the command stops there)
    private bool Failed(string result)
    {
        if (result == DialogText.Success) return false;
        Error(result);
        return true;
    }

    // What a file operation came to: shown when it was done (the new place as the last list: "open 1"), else told
    private void Done(string result, string message, string? path)
    {
        if (Failed(result)) return;

        Line(message);
        if (path is not null) LastList = [new(path, System.IO.Directory.Exists(path))];
    }

    // "new notes": a new, empty file in the directory you are in (without an extension: that of new files, .md)
    private void NewFile(string argument)
    {
        var words = Words(argument);
        if (words.Count != 1)
        {
            Error(Lang.T("Give one name: new notes.md"));
            return;
        }

        var name = FileOperations.WithDefaultExtension(words[0].Trim());
        if (Tools.FileNameProblem(name) is { } problem)
        {
            Error(problem);
            return;
        }

        var path = Path.Combine(Directory, name);
        if (File.Exists(path) || System.IO.Directory.Exists(path))
        {
            Error(Lang.F("{0}: {1}", DialogText.NameExists, path));
            return;
        }

        string result;
        try
        {
            // Only a new file: one that has come since it was looked for is not emptied
            FileIo.CreateNewFile(path);
            result = DialogText.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = e.Message;
        }

        FileRules.LogFileOperation("New file", path, result);
        // (in the latest files at once, as one opened: "recent" and Tab with nothing typed offer it)
        if (result == DialogText.Success) FileRules.AddToHistory(path);
        Done(result, Lang.F("Made: {0}", path), path);
        // (@ at the top of the empty file: "insert @ text" writes its first line, and @ goes on from there)
        if (result == DialogText.Success) _line = 0;
        if (result == DialogText.Success) ForgetMadeAgain(path);
    }

    // "mkdir drafts": a new directory in the directory you are in
    private void MakeDirectory(string argument)
    {
        var words = Words(argument);
        if (words.Count != 1)
        {
            Error(Lang.T("Give one name: mkdir drafts"));
            return;
        }

        var result = FileOperations.CreateDirectory(Directory, words[0], out var path);
        FileRules.LogFileOperation("New directory", Path.Combine(Directory, words[0]), result);
        Done(result, Lang.F("Made: {0}", path), result == DialogText.Success ? path : null);
    }

    // "rename 3 ending.md": a new name, in the same directory. The lists follow it
    private void Rename(string argument)
    {
        var words = Words(argument);
        if (words.Count != 2)
        {
            Error(Lang.T("Give what and its new name: rename 3 ending.md"));
            return;
        }

        if (Existing(words[0]) is not { } item || Protected(item, itself: true)) return;
        var result = FileOperations.Rename(item.Path, words[1], out var path);
        FileRules.LogFileOperation("Rename", item.Path + " -> " + words[1], result);
        if (result == DialogText.Success) Moved(item, path);
        if (result == DialogText.Success) LatestFile(item, path);
        Done(result, Lang.F("Renamed: {0}", path), result == DialogText.Success ? path : null);
        if (result == DialogText.Success) MadeAgain(item, path);
    }

    // "copy 3 drafts", "move 3 ../old": into a directory (a copy in the same directory gets a new name). A file of
    // that name in the directory is never overwritten. What is moved is followed by the lists. "move 1-5 drafts",
    // "copy 2,4,7 drafts": rows of the last list, each on its own (see CopyOrMoveRows)
    private void CopyOrMove(string argument, bool move)
    {
        // ("copy 1, 3 backup" as "copy 1,3 backup")
        var words = WordsWithRows(argument);
        if (words.Count != 2)
        {
            Error(move ? Lang.T("Give what and where to: move 3 drafts, move 1-5 drafts") : Lang.T("Give what and where to: copy 3 drafts, copy 1-5 drafts"));
            return;
        }

        var (isRows, rows) = RowsWord(words[0]);
        if (isRows && rows is null) return;
        Item? item = null;
        if (rows is null)
        {
            if (Existing(words[0]) is not { } one || (move ? Protected(one, itself: true) : RefusedBuffer(one.Path))) return;
            item = one;
        }
        if (Resolve(words[1], true) is not { } target) return;
        if (!System.IO.Directory.Exists(target.Path))
        {
            Error(Lang.F("Not a directory: {0}", target.Path));
            return;
        }

        if (rows is not null)
        {
            CopyOrMoveRows(rows, target.Path, move);
            return;
        }

        var result = CopyOrMoveOne(item!, target.Path, move, out var path);
        // (a name there already: which file is in the way)
        if (result == DialogText.ErrorFileAlreadyExist) result = Lang.F("{0}: {1}", result, InTheWay(result, item!, target.Path));
        Done(result, move ? Lang.F("Moved to {0}", path) : Lang.F("Copied to {0}", path),
            result == DialogText.Success ? path : null);
        if (result == DialogText.Success) MadeAgain(item!, path);
    }

    // The path a failure of copy or move is about: the file of that name in the directory, when one is in the way, else the
    // file copied or moved
    private static string InTheWay(string result, Item item, string target) =>
        result == DialogText.ErrorFileAlreadyExist ? Path.Combine(target, Path.GetFileName(Path.TrimEndingDirectorySeparator(item.Path))) : item.Path;

    // One file or directory copied or moved into a directory, and the lists follow it: DialogText.Success or what went wrong
    private string CopyOrMoveOne(Item item, string target, bool move, out string path)
    {
        var result = move
            ? FileOperations.Move(item.Path, target, out path)
            : FileOperations.Copy(item.Path, target, out path);
        FileRules.LogFileOperation(move ? "Move" : "Copy", item.Path + " -> " + target, result);
        if (result != DialogText.Success) return result;
        if (move) Moved(item, path);
        // (a copy has the tags of what was copied)
        else FileTags.FollowCopy(item.Path, path);
        LatestFile(item, path);
        return result;
    }

    // "move 1-5 drafts", "copy 2,4,7 drafts": the rows of the last list into the directory, each on its own and told. One
    // that cannot be (a name there already, a file of Beeline, one gone, the directory itself) is told, and the rest go on.
    // Moving asks first, with the rows shown (in a script, it is refused unless yes is given). The files in their new
    // place are then the last list
    private void CopyOrMoveRows(List<int> rows, string target, bool move)
    {
        List<Item> items = [.. rows.Select(row => LastList[row - 1]).Where(item => item.Path.Length > 0)
            .DistinctBy(item => item.Path, FileOperations.NameComparer)];
        if (move)
        {
            foreach (var item in items) TextLine("  " + item.Path);
            var question = items.Count == 1
                ? Lang.F("Move the row above to {0}?", target)
                : Lang.F("Move the {0} rows above to {1}?", items.Count, target);
            if (!ChoiceBox.Confirm(Lang.T("Move"), question, string.Empty, true))
            {
                Line(Lang.T("Nothing moved"));
                return;
            }
        }

        List<Item> done = [];
        foreach (var item in items)
        {
            if (move ? Protected(item, itself: true) : RefusedBuffer(item.Path)) continue;
            var result = CopyOrMoveOne(item, target, move, out var path);
            if (result != DialogText.Success)
            {
                Error(Lang.F("{0}: {1}", result, InTheWay(result, item, target)));
                continue;
            }

            Line(move ? Lang.F("Moved to {0}", path) : Lang.F("Copied to {0}", path));
            done.Add(new Item(path, System.IO.Directory.Exists(path)));
            MadeAgain(item, path);
        }

        Line(move ? Lang.F("Moved {0} of {1} to {2}", done.Count, items.Count, target) : Lang.F("Copied {0} of {1} to {2}", done.Count, items.Count, target));
        if (done.Count > 0) LastList = done;
    }

    // A file put where one was before (renamed, moved or copied there): the older changes of that file are let go. Not the
    // file itself, renamed in letter case only
    private void MadeAgain(Item item, string path)
    {
        if (!FileOperations.SamePath(item.Path, path)) ForgetMadeAgain(path, item.IsDirectory);
    }

    // "delete 3": to the trash (unless deleting to the trash is turned off), after asking: the name is typed to go
    // ahead. One that cannot be moved to the trash is deleted for good only if you say so
    private void Delete(string argument)
    {
        var words = Words(argument);
        if (words.Count != 1)
        {
            Error(Lang.T("Give one file or directory: delete 3"));
            return;
        }

        if (Existing(words[0]) is not { } item || Protected(item, itself: true)) return;
        var trash = FileOperations.TrashDirectory;
        // ($cmd: deleted for good, as when the shell is left: what was typed is not kept in the trash)
        var commands = !item.IsDirectory && IsCommandsFile(item.Path);
        var toTrash = !commands && FileOperations.DeleteToTrash && FileOperations.CanTrash(item.Path, trash);
        if (!FileRules.ConfirmDeleteOf(item.Path, item.IsDirectory, toTrash))
        {
            Line(Lang.T("Nothing was deleted"));
            return;
        }

        var kind = item.IsDirectory ? "Delete directory" : "Delete";
        if (toTrash)
        {
            var result = FileOperations.MoveToTrash(item.Path, trash, out var trashedPath);
            FileRules.LogFileOperation(kind + " (to the trash)",
                item.Path + (trashedPath.Length > 0 ? " -> " + trashedPath : string.Empty), result);
            if (result == DialogText.Success)
            {
                Deleted(item);
                Line(Lang.F("Moved to the trash: {0}", item.Path));
                return;
            }

            if (result == DialogText.FileNotFound ||
                !ChoiceBox.ConfirmGuarded(item.IsDirectory ? DialogText.DeleteDirectory : DialogText.DeleteFile,
                    Lang.F("\"{0}\" could not be moved to the trash. Delete it for good?",
                        Tools.TruncateString(Path.GetFileName(item.Path), 40, true)), result))
            {
                Error(result);
                return;
            }
        }

        var deleted = FileOperations.Delete(item.Path);
        FileRules.LogFileOperation(kind, item.Path, deleted);
        if (deleted == DialogText.Success) Deleted(item);
        if (deleted == DialogText.Success && commands) ForgetCommandsSteps();
        Done(deleted, Lang.F("Deleted: {0}", item.Path), null);
    }

    // A file or directory renamed or moved: the lists follow it (the last peek too, see LastPeekFollows), and so does
    // the shell when it is in it ("rename . d2")
    private void Moved(Item item, string path)
    {
        FileRules.PathMoved(item.Path, path, item.IsDirectory);
        // (a session that is not the shell that runs, as in a test: followed here)
        if (Shell.Current != this) FollowMoved(item.Path, path);
        if (item.IsDirectory && In(item.Path))
        {
            Directory = Path.GetFullPath(Path.Combine(path, Path.GetRelativePath(item.Path, Directory)));
            _directoryFollowed = true;
        }
    }

    // A file copied, renamed or moved is the newest of the latest files, as one made with "new": to work on it next
    // ("recent", and Tab with nothing typed, offer it first). A directory is not put there
    private static void LatestFile(Item item, string path)
    {
        if (!item.IsDirectory) FileRules.AddToHistory(path);
    }

    // The shell is in the directory, or in one below it
    private bool In(string directory) =>
        FileOperations.SamePath(Directory, directory) || FileOperations.IsInside(Directory, directory);

    // A file or directory deleted: off the lists, and the shell in it ("delete .") goes to the directory above it
    private void Deleted(Item item)
    {
        FileRules.PathDeleted(item.Path);
        if (!item.IsDirectory || !In(item.Path)) return;
        var above = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(item.Path));
        while (above is not null && !System.IO.Directory.Exists(above)) above = Path.GetDirectoryName(above);
        if (above is null) return;
        Directory = above;
        _directoryFollowed = true;
        Line(Lang.F("In {0}", Directory));
    }

    // The peek running now shows blank space ("peek -w")
    private bool _blanksShown;

    // "peek -n": the numbers of the lines shown for this peek, also when the setting peeknumbers is off
    private bool _numbersShown;

    // The peek running now searches with a regular expression ("peek -x /...")
    private bool _expressionSearch;

    // "peek 3", "peek notes.md 40", "peek notes.md 100-120", "peek notes.md +100", "peek notes.md +100 30": the lines of
    // a text file, numbered (as many as fit if no lines are given, setting peeklines; from a line: as many, or as
    // many as given), between the markers "->" and "<-" (setting markers). The file is
    // then the last list, at the first line shown: "open 1" opens it there. Only read, never written. A place after
    // the file (or alone: the file peeked last) puts a window as large as the last one there: "+", "++", "-", "--"
    // (steps from it; "+ 20": steps, given as "count"), "top", "middle", "bottom", "50%"; "all" shows the whole file
    // and keeps the window as it was; "peek +120" alone is the
    // file peeked last from line 120. A word alone that is the name of a file here is that file (but unmark, which is
    // always the word: ./unmark is the file)
    private void Peek(string argument, int count = 1)
    {
        var words = Words(argument);
        // "peek -w notes.md", "peek -w" (the last peek again): blank space shown (a space as ".", a tab as ">", the end
        // of a line as "$"), for this peek only; "peek -x /^#+ ": the text after "/" a regular expression; "peek -n":
        // the numbers of the lines shown, for this peek only, when the setting peeknumbers is off. In any order, before
        // the rest (a file named "-w", "-x" or "-n" here is that file)
        if (words.Count > 0 && words[0] is "-w" or "-x" or "-n" && !File.Exists(PathOf(words[0])) &&
            !System.IO.Directory.Exists(PathOf(words[0])))
        {
            var (blanks, expression, numbers) = (_blanksShown, _expressionSearch, _numbersShown);
            if (words[0] == "-w") _blanksShown = true;
            else if (words[0] == "-n") _numbersShown = true;
            else _expressionSearch = true;
            try
            {
                Peek(AfterWords(argument, 1).Trim(), count);
            }
            finally
            {
                (_blanksShown, _expressionSearch, _numbersShown) = (blanks, expression, numbers);
            }

            return;
        }

        // "peek unmark" (.! in short): the last peek again, without the marks of a search (the gray > and the matches in
        // color), which stay off until the next search, when / and ? mark again. Always the word, so .! does what it says:
        // a file named "unmark" is peeked as ./unmark
        if (words is [var unmark] && unmark.Equals("unmark", StringComparison.OrdinalIgnoreCase))
        {
            _marked = null;
            Peek(string.Empty, count);
            return;
        }

        // "peek + 20", "peek -- 3" (+ 20): so many steps of the window of the last peek; "peek /" and "peek ?" (/ and ?):
        // the next line with the text searched last, or the one before
        if (words is [var sign, var many] && PeekStep(sign) != 0 && IsNumber(many, out var steps) && steps >= 1)
        {
            Peek(sign, steps);
            return;
        }

        if (words is ["/" or "?"])
        {
            SearchAgain(words[0] == "/" ? 1 : -1);
            return;
        }

        // "peek / storm" ("/storm" in short): the text after "/" searched in the file peeked last, also one with "/" in it
        // or that names a file or folder ("/and/or", "/Users"), which "peek /and/or" takes as a path
        if (words is ["/", _, ..])
        {
            var typed = AfterWords(argument, 1).Trim();
            SearchLastPeek(Unquoted(typed) ?? typed.Trim('"'));
            return;
        }

        // "peek" alone (and "."): the window of the last peek again, as the file is now
        if (words.Count == 0)
        {
            PeekAgain();
            return;
        }

        // "peek save", "peek back", "peek saved": windows kept to come back to
        if (PeekMark(words, argument)) return;

        // "peek += 1", "peek -= 5", "peek = 20", "peek =": the height of the window of the last peek
        if (words[0] is "+=" or "-=" or "=")
        {
            PeekHeight(words);
            return;
        }

        // "peek notes.md /storm", "peek /storm" (the file peeked last): the window at the first line with the text.
        // A word that starts with "/" alone is a path when it is there, or has another "/" in it (a path mistyped is
        // told as not found, not searched)
        // (with -x the word is a regular expression unless it is a file that is there: it can have "/" and "\" in it,
        // and be a folder that is there, "peek -x /\d+", "peek -x /tmp"; a file by its full path is the file, "peek -x
        // /home/anna/notes.md /^#")
        var searchAt = words[0].Length > 1 && words[0][0] == '/' &&
                       (_expressionSearch
                           ? !File.Exists(PathOf(words[0]))
                           : words[0].IndexOfAny(['/', '\\'], 1) < 0 &&
                             !File.Exists(PathOf(words[0])) && !System.IO.Directory.Exists(PathOf(words[0])))
            ? 0
            : words is [_, ['/', ..], ..] ? 1 : -1;
        if (searchAt >= 0)
        {
            // ("/storm", or in quotes: "/say ""hi""" searches say "hi")
            var typed = AfterWords(argument, searchAt).Trim();
            var text = (Unquoted(typed) ?? typed.Trim('"'))[1..];
            if (searchAt == 0)
            {
                SearchLastPeek(text);
                return;
            }

            _lookStarts = true;
            PeekSearch(words[0], text, 0, _expressionSearch);
            return;
        }

        // A row of "find -t": the window around the line found, marked (looked up without telling: a number that is
        // not a row is told by the peek below)
        if (words.Count == 1 && RowOf(words[0]) is { Found: { } searched, At: { } found } row)
        {
            _lookStarts = true;
            PeekFound(row.Path, searched, found.Line, row.Expression);
            return;
        }

        // A peek of "recent": its window
        if (words.Count == 1 && RowOf(words[0]) is { Window: { } recent } peeked)
        {
            PeekRecent(recent with { Path = peeked.Path });
            return;
        }

        var place = words.Count is 1 or 2 ? PlaceOf(words[^1]) : null;
        // (a place alone, "peek bottom", "peek +", is always a place in the file peeked last, as the short language
        // gives it ("_", "+"): a file named so here is peeked as "peek ./bottom")
        var alone = words.Count == 1 && (place is not null || (!File.Exists(PathOf(words[0])) && !System.IO.Directory.Exists(PathOf(words[0]))));
        // "peek +120": the file peeked last, from line 120, its window as large
        var fromLine = alone && place is null && IsLine(words[0]);
        if (alone && (place is not null || fromLine))
        {
            if (_lastPeek is not { } previous)
            {
                Error(Lang.T("No file peeked yet: peek a file first (peek plot.md)"));
                return;
            }

            words = fromLine
                ? [previous.Path, words[0], previous.Count.ToString(CultureInfo.InvariantCulture)]
                : [previous.Path, words[0]];
        }
        else
        {
            // (a file named: a look at it starts)
            _lookStarts = true;
        }

        if (place is null && (words.Count > 3 || (words.Count == 3 && !words[1].StartsWith('+'))))
        {
            Error(Lang.T("Give a file, and the lines if you want: peek 3 10-30, peek 3 +100 30, peek 3 bottom"));
            return;
        }

        PeekWindow(words, place, count, false, false, sized: fromLine && alone ? _peekSize : null);
    }

    // "peek += 1", "peek -= 5": the window of the last peek that many lines taller or shorter; "peek = 20": that many
    // lines high; "peek =": as high as the setting peeklines. 1 to 1000 lines, from the same first line, shown again.
    // Only this window, in memory: the setting stays, the next file peeked has its height, and "peek save" keeps the
    // window as it is, to come back to with "peek back"
    private void PeekHeight(List<string> words)
    {
        var usage = Lang.T("Give how many lines: peek += 1, peek -= 5, peek = 20 (peek = alone: peeklines)");
        var lines = 0;
        if (words.Count > 2 || (words.Count == 2 && !IsNumber(words[1], out lines)) ||
            (words.Count == 1 && words[0] != "="))
        {
            Error(usage);
            return;
        }

        if (_lastPeek is not { } previous)
        {
            Error(Lang.T("No file peeked yet: peek a file first (peek plot.md)"));
            return;
        }

        var now = HeightNow(previous.Path, previous.Count);
        long height = words[0] switch
        {
            "+=" => (long)now + lines,
            "-=" => (long)now - lines,
            _ => words.Count == 1 ? Shell.PeekLines : lines
        };
        var count = (int)Math.Clamp(height, 1, 1000);
        if (count != height) Line(Lang.F("(a window has 1 to 1000 lines: {0} now)", count));
        // The line a search marked stays marked, while the file is as it was then (a line put in above it moves it).
        // "again": a window past the end of the file is fitted to the end, as "+" and "bottom" fit it
        var mark = _lastPeekMark > 0 && TextHashOf(previous.Path) == previous.Hash ? _lastPeekMark : 0;
        PeekLinesFrom(previous.Path, previous.First, count, mark: mark, sized: words.Count == 1 ? DefaultPeekSize
            : words[0] != "=" && _peekSize == PeekSize.Lines ? PeekSize.Lines : PeekSize.Rows, into: mark > 0 ? 0 : OpenedLine);
    }

    // The last peek is of a file opened near the end, and was moved up, so it is full: the line opened is not the first
    private bool _peekFilled;

    // The line worked on in that file, which stays in the window when it is shown again (with a line added at the end, or
    // less high). 0: none
    private int OpenedLine =>
        _peekFilled && _lastPeek is { } last && IsFile(last.Path) ? FileLine ?? 0 : 0;

    // How high the last peek is: the rows it was given, when there was no room for all the lines asked for (and the room
    // there is, when it was as high as that in the shell before)
    private int HeightNow(string path, int count) =>
        _peekRows is { } rows ? Math.Min(rows, count)
        : _peekSize == PeekSize.Auto && PeekRoom(Path.GetFileName(path), out _) is { } room ? room
        : count;

    // The line the last peek marked (a line found), 0 for none
    private int _lastPeekMark;

    // A hash of the text of a file as it is now, as the last peek keeps it (null when it cannot be read)
    private static int? TextHashOf(string path)
    {
        try
        {
            return TextFile.Load(path).Text.GetHashCode();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    // A window of a peek shown from a line, as "peek notes.md +100 30" (the words as they would be typed, given as words:
    // a path with a quote in it is one word)
    private void PeekLinesFrom(string path, int first, int count, bool auto = false, int mark = 0,
        (int Number, int Count)? match = null, string? loaded = null, PeekSize? sized = null,
        (int First, int Last)? around = null, int into = 0) =>
        PeekWindow(
        [
            path, "+" + first.ToString(CultureInfo.InvariantCulture), count.ToString(CultureInfo.InvariantCulture)
        ], null, 1, true, auto, mark, match, loaded, sized, around, into);

    // The window of a peek shown: the file (words[0]) and its lines or place. "again": the window of the last peek
    // (moved to the last lines when the file got shorter); "auto": shown again by the setting autopeek, which
    // leaves the last list, $file and $peek as the command before it left them, and tells nothing that goes wrong
    // "mark": a line marked with ">" (a line found), and "open 1" opens the file there; "match": which line found of
    // how many, told under the lines; "loaded": the text of the file, read already; "sized": what the height of the
    // window is, when the words do not tell; "around": lines the window is put around, with them in the middle; "into": a
    // line that must be in the window; "fill": a window that goes past the end of the file is moved up, so it is full
    // (open: the file is at the line asked for, not at the first line shown)
    private void PeekWindow(List<string> words, (PeekPlace Place, int Value)? place, int count, bool again, bool auto,
        int mark = 0, (int Number, int Count)? match = null, string? loaded = null, PeekSize? sized = null,
        (int First, int Last)? around = null, int into = 0, bool fill = false)
    {
        Item item;
        if (auto)
        {
            item = new Item(Path.GetFullPath(words[0]), false);
        }
        else
        {
            if (Existing(words[0]) is not { } found) return;
            item = found;
        }

        if (item.IsDirectory)
        {
            Error(Lang.F("Not a file: {0}", item.Path));
            return;
        }

        if (place is null && words.Count >= 2 && !LinesOf(words[1], words.Count == 3 ? words[2] : null, out _, out _))
        {
            Error(Lang.F("Not lines: {0} (as 40, 100-120, or +100 30)", string.Join(' ', words.Skip(1))));
            return;
        }

        string text;
        try
        {
            text = loaded ?? TextFile.Load(item.Path).Text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (!auto) Error(Lang.F("{0} cannot be read: {1}", item.Path, e.Message));
            return;
        }

        // The window it is moved from: the last peek of this file, as large; for another file the first lines
        // (a step from its top: "peek other.md +" from line 2)
        var path = Path.GetFullPath(item.Path);
        var same = _lastPeek is { } last1 && FileOperations.SamePath(last1.Path, path);
        // What the height is: lines given (shown whole, in pages when there are many), the window it is moved from or
        // shown again as, or the setting peeklines. And the rows there is room for (null: lines only, as in a script)
        var given = sized is null && !again && place is null &&
                    (words.Count == 3 || (words.Count == 2 && !words[1].StartsWith('+')));
        var kind = sized ?? (given ? PeekSize.Lines : same && (again || place is not null) ? _peekSize : DefaultPeekSize);
        var top = auto ? Lang.F("{0} (peek again)", Path.GetFileName(item.Path)) : Path.GetFileName(item.Path);
        // ($tag, when it follows the file, is told above the lines: below them it would be a row too many)
        var tagRows = auto ? 0 : TagFollowsPeek(path);
        var fresh = false;
        var room = given || place is { Place: PeekPlace.All } || IsCommandsFile(path) ? null : PeekRoom(top, out fresh);
        // (as high as the room, and no room to fit, as in a script: the lines of the setting, the same in any window)
        var size = kind == PeekSize.Auto && !given ? room ?? Shell.PeekLines
            : same ? _lastPeek!.Value.Count
            : Shell.PeekLines;
        var (first, last) = (1, kind == PeekSize.Auto && room is not null ? size : Shell.PeekLines);
        if (place is { Place: PeekPlace.Step } step)
        {
            var from = (same ? _lastPeek!.Value.First : 1) + (long)step.Value * count;
            first = (int)Math.Clamp(from, 1, int.MaxValue);
            last = (int)Math.Min((long)first + size - 1, int.MaxValue);
        }
        else if (place is null && words.Count >= 2)
        {
            LinesOf(words[1], words.Count == 3 ? words[2] : null, out first, out last);
        }

        // (auto: as many lines as there are rows, from the line asked for)
        if (kind == PeekSize.Auto && !given)
        {
            first = Math.Min(first, int.MaxValue - size);
            last = first + size - 1;
        }

        // (a peek made anew, or of another file: the marks of the search before it end)
        if (!auto && !IsCommandsFile(path) &&
            ((!again && place is null && sized is null) || (_marked is { } marked && !FileOperations.SamePath(marked.Path, path))))
        {
            _marked = null;
        }

        // (a peek of another file: the words of spell are no longer marked)
        if (!auto && !IsCommandsFile(path) && _spellMarked is { } spelling && !FileOperations.SamePath(spelling, path)) _spellMarked = null;

        // (counted as change, shift and clip count them: the last line break does not start a line)
        var lines = LinesOfText(text);
        // (a line no longer there is not marked)
        if (mark > lines.Count) mark = 0;
        // The whole file ("all": the window is kept, below), the top, the middle, the bottom, or a part of the file
        // ("50%": from halfway)
        var all = place is { Place: PeekPlace.All };
        if (all)
        {
            first = 1;
            last = lines.Count;
        }
        else if (place is { Place: not PeekPlace.Step } at)
        {
            long start = at.Place switch
            {
                PeekPlace.Middle => (lines.Count - size) / 2 + 1,
                PeekPlace.Bottom => lines.Count - size + 1,
                PeekPlace.Percent => 1 + (long)Math.Max(0, lines.Count - 1) * at.Value / 100,
                _ => 1
            };
            first = (int)Math.Clamp(start, 1, int.MaxValue - size + 1);
            last = first + size - 1;
        }

        // The size of the window asked for: kept, also where the file has fewer lines
        var asked = (int)Math.Min((long)last - first + 1, int.MaxValue);
        var firstAsked = first;
        int? shownLines = null;
        // Moved past the end (or the file got shorter): the last lines, as many as the window
        var moved = (place is not null || again || (fill && first > 1)) && last > lines.Count && lines.Count > 0;
        if (moved)
        {
            last = lines.Count;
            first = Math.Max(1, last - asked + 1);
        }

        // (no rows to fit, as in a script)
        if (room is null && into > last && into <= lines.Count) (first, last) = (Math.Max(1, into - asked + 1), into);

        // As many lines as there are rows for: a line that wraps takes several, and the last is cut
        var numbered = Shell.PeekNumbers || _numbersShown;
        int? cut = null;
        var below = false;
        int? seen = null;
        int? rowsGiven = null;
        int? digits = null;
        if (room is { } rowsThere && lines.Count > 0)
        {
            var rows = kind == PeekSize.Rows ? Math.Min(rowsThere, asked) : rowsThere;
            rowsGiven = rows;
            // (past the end is told by the rows: a window of few lines that wrap is not at the end yet)
            if (moved) first = firstAsked;
            var start = new PeekStart(first, place is not null || again || fill, place?.Place, around, Math.Max(mark, into));
            if (FitPeek(lines, text, rows, asked, start, numbered, CaretsIn(item.Path, lines, false)) is { } fitted)
            {
                // (a window shorter than asked for, by the rows: kept so by peek save)
                var whole = (int)Math.Min((long)fitted.First + asked - 1, lines.Count);
                shownLines = fitted.Last < whole ? fitted.Last - fitted.First + 1 : null;
                (first, last, cut, below, seen, digits) = fitted;
            }
        }

        // (kept for "peek +" and ".": the file, the window asked for, and the file as it was, for the setting
        // autopeek; also when it shows no lines, so the next one goes on from it)
        // "all" keeps the window of the file as it was (where it was, as large), so "." and "+" go on from there; a
        // file not peeked before has a window at its top, of as many lines as the setting peeklines
        // $cmd is shown, but is not the last peek: "." and $peek stay those of the file worked on
        var commands = IsCommandsFile(path);
        if (!commands)
        {
            if (!same) PeekLeft();
            _lastPeekChanged = true;
            // (again: the window opened, shown again)
            _peekFilled = !all && (fill ? first < firstAsked : into > 0 && again && _peekFilled);
            if (!all || !same) _peekLast = first <= lines.Count ? Math.Min(all ? size : last, lines.Count) : null;
            if (!all || !same) _peekSize = kind;
            if (!all) (_peekShownLines, _peekSeen, _peekRows) = (shownLines, seen, rowsGiven);
            // (all of a file is seen: Enter tells that it is the end)
            else if (!same) (_peekShownLines, _peekSeen, _peekRows) = (null, Math.Max(1, lines.Count), null);
            // (the line marked, for "peek += 1": the window as high, the same line marked; shown again by autopeek
            // after a change, the line may have moved: none)
            _lastPeekMark = auto ? 0 : mark;
            _lastPeek = !all ? (path, first, asked, StampOf(item.Path), text.GetHashCode())
                : same ? _lastPeek!.Value with { Stamp = StampOf(item.Path), Hash = text.GetHashCode() }
                : (path, 1, size, StampOf(item.Path), text.GetHashCode());
            KeepRecalled();
            // (a window shown: Enter on an empty line next moves it on, the setting peekenter. Not after a peek that
            // failed: a file not there, a directory)
            _peekShown = true;
        }

        // (from a line: "open 1" opens the file there)
        if (!auto)
        {
            var opened = mark > 0 ? mark : fill ? Math.Clamp(firstAsked, 1, Math.Max(1, lines.Count)) : first;
            // (@ is the line worked on: a window of the same file is a look and keeps it, a line found is the line,
            // and another file is at the first line shown)
            // (a window past the end of the file: no line there to take; an empty file is at its top)
            var kept = _file is not null && FileOperations.NameComparer.Equals(_file, Path.GetFullPath(item.Path)) ? FileLine : null;
            LastList = [opened > 1 ? item with { At = (opened, 1) } : item];
            _line = mark == 0 && kept is not null ? kept
                : opened <= lines.Count ? opened
                : lines.Count == 0 ? 0
                : kept;
        }
        last = Math.Min(last, lines.Count);
        if (first > last)
        {
            Line(HasLines(item.Path, lines.Count));
            return;
        }

        // (too little room was left below what is written already: a page with the peek alone, after a pause. Not for the line
        // that tells $tag alone)
        if (fresh && PageSize() is { } page)
        {
            if (_rows - tagRows > 1 && !Pause(page.Width)) _stopped = true;
            _rows = 0;
        }

        // (the setting markers: the name of the file above the lines, and where they are below them, so a peek is
        // told apart from the lines around it. Lines of the file always start with a blank)
        if (Shell.Markers)
        {
            MarkerLine((first > 1 ? AboveMarker : TopMarker) + top);
        }

        ShowPeekLines(item.Path, lines, text, (first, last), mark, numbered, cut, all, below, digits ?? DigitsOf(last));
        // $peek: the lines shown, as they are now (to put them in another file: insert plan.md bottom $peek)
        if (!auto && !commands) ShellRegisters.Peek = string.Join("\n", lines.GetRange(first - 1, last - first + 1));
        // (where the window is: also at the end, when it was put or moved there; with the markers always)
        if (Shell.Markers)
        {
            MarkerLine((last < lines.Count || below ? BelowMarker : EndMarker) + (match is { } found
                ? Lang.F("match {0} of {1}, lines {2}-{3} of {4}", found.Number, found.Count, first, last, lines.Count)
                : Lang.F("lines {0}-{1} of {2}", first, last, lines.Count)));
        }
        else if (match is { } told)
        {
            Line(Lang.F("(match {0} of {1}, lines {2}-{3} of {4})", told.Number, told.Count, first, last, lines.Count));
        }
        else if (last < lines.Count || below || place is not null || moved)
        {
            Line(Lang.F("(lines {0}-{1} of {2})", first, last, lines.Count));
        }
    }

    // The kind of text of a file, for the colors of the window (setting "syntaxcolors"): None without them
    private SyntaxType SyntaxOf(string path, List<string> lines) =>
        ShowStyledLine is not null && Shell.SyntaxColors
            ? SyntaxHighlighter.TypeOfFile(path, lines.Count > 0 ? lines[0] : null)
            : SyntaxType.None;

    // $file is that file
    private bool IsFile(string path) => _file is not null && FileOperations.SamePath(_file, path);

    // The lines of a window of peek: numbered, colored, with the bar and the marks of the window beside them ("cut": the
    // rows of the last line, when it is cut; "all": the whole file, which has no bar; "below": more of it below; "width":
    // how wide the numbers are)
    private void ShowPeekLines(string path, List<string> lines, string text, (int First, int Last) shown, int mark, bool numbered,
        int? cut, bool all, bool below, int width)
    {
        // The kind of text, for the colors of the window (setting "syntaxcolors"): the lines above the
        // window are read for the state the first line starts in (inside a block of code, a comment ...). Not with
        // the blank space shown, where the marks take the place of the blanks
        var syntax = _blanksShown ? SyntaxType.None : SyntaxOf(path, lines);
        var state = 0;
        if (syntax != SyntaxType.None)
        {
            for (var i = 1; i < shown.First; i++) SyntaxHighlighter.Highlight(syntax, lines[i - 1], state, out state);
        }

        // The bar of the window: the rows of each line, and the part of the bar beside them
        // (with peekwrap off a line goes on at the left edge of the window, where there is no bar: a part for each line)
        var carets = CaretsIn(path, lines, false);
        var rowsOf = ShowStyledLine is null || !Shell.PeekBarShown || all ? []
            : !WrapsAtBlanks ? [.. Enumerable.Range(shown.First, shown.Last - shown.First + 1)
                .Select(i => 1 + CaretRowsOf(carets, lines, i, width, numbered, i == shown.Last && cut is not null))]
            : RowsShown(lines, text, shown.First, shown.Last, width, numbered, cut, carets);
        var bar = PeekBar.Of(rowsOf.Sum(), shown.First, shown.Last, lines.Count, shown.Last < lines.Count || below);
        var barAt = 0;
        var matches = ShowStyledLine is not null && _marked is { } search && FileOperations.SamePath(search.Path, path)
            ? search.Pattern
            : null;
        var spelled = ShowStyledLine is not null && !_blanksShown ? SpellMarks(path, text, lines) : null;
        for (var i = shown.First; i <= shown.Last; i++)
        {
            var styles = syntax != SyntaxType.None ? SyntaxHighlighter.Highlight(syntax, lines[i - 1], state, out state) : null;
            // (the words not in the dictionaries of spell, and what was searched for, in color in the line: not with the
            // blank space shown, which is gray alone)
            if (spelled is not null && spelled.TryGetValue(i, out var wrong)) styles = Painted(lines[i - 1], styles, wrong, SyntaxStyle.Misspelled);
            if (matches is not null && !_blanksShown) styles = WithMatches(lines[i - 1], styles, matches);
            // (the selection, or the cursor, in reverse colors, and a line of "^" under it: the rows the window was fitted to
            // count it, but not under the last line when it is cut)
            var marked = Marked(path, i, lines[i - 1], carets.Held);
            if (ShowStyledLine is not null && !_blanksShown) styles = WithSelection(lines[i - 1], styles, marked);
            var caret = CaretUnder(carets, lines, i, width, numbered, i == shown.Last && cut is not null);
            var line = PeekLine(lines, text, i, width, numbered, i == mark, styles, MarkAfterEnd(lines[i - 1], marked, caret is not null));
            // (the other lines with what was searched for, in the window; without numbers the margin has no room)
            if (numbered && i != mark && matches is not null && FileSearch.Matches(matches, lines[i - 1]))
            {
                line = line with { Match = true };
            }

            if (bar.Length > 0)
            {
                // (the rows of the line, and the row of "^" under it)
                var rows = rowsOf[i - shown.First] - (caret is null ? 0 : 1);
                line = line with { Bar = bar.Substring(barAt, rows) };
                if (caret is not null) caret = caret with { Bar = bar.Substring(barAt + rows, 1) };
                barAt += rowsOf[i - shown.First];
            }

            StyledTextLine(line, i == shown.Last ? cut : null);
            // (the line of "^" is drawn by the window alone: not in $out, as a script has none)
            if (caret is not null) StyledTextLine(caret, kept: false);
        }
    }

    // When a file was last changed ("2026-11-18 14:02", local time, as recent shows when it was opened), for find -d
    // and ls -d; null for a file that is gone or cannot be read. A link: the file it points to, as for its size
    // (FileOperations.FileLength), so a link is the same on all systems and a broken link has no date (on Linux and
    // macOS FileInfo of a broken link is there, with the date of the link)
    private static string? ChangedOf(string path)
    {
        try
        {
            var file = new FileInfo(FileOperations.LinkedFile(path));
            return file is { Exists: true, LinkTarget: null }
                ? IsoDateTime.Local(file.LastWriteTimeUtc, "yyyy-MM-dd HH:mm")
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
                                       NotSupportedException)
        {
            return null;
        }
    }

    // The markers of peek and words (the setting markers), the same in all languages: above the lines, the top of
    // the file shown ("->"), or lines of the file above them ("-^"); below them, the end of the file shown ("<-"), or
    // lines of the file below them ("-v")
    internal const string TopMarker = "-> ";
    internal const string AboveMarker = "-^ ";
    internal const string EndMarker = "<- ";
    internal const string BelowMarker = "-v ";

    // Where a window of peek is put: a step from the last window, the top, the middle, the bottom, or a part of the
    // file
    private enum PeekPlace
    {
        Step,
        Top,
        Middle,
        Bottom,
        Percent,
        All
    }

    // The last command showed a peek window: Enter on an empty line moves it on (setting peekenter)
    private bool _peekShown;

    // Enter on an empty line right after a peek: the window of the last peek moved on by enterstep lines, as "+" moves
    // it, to read a file on. At the end of the file: told, nothing shown again
    private void PeekOn()
    {
        if (_lastPeek is not { } last) return;
        if (LineCount(last.Path).Count is { } lines && (_peekSeen ?? (long)last.First + last.Count - 1) >= lines)
        {
            Line(Lang.F("The end of {0}", Path.GetFileName(last.Path)));
            return;
        }

        // (never past a line not seen yet: a window of long lines can show fewer lines than a step)
        var step = (int)Math.Clamp((_peekSeen ?? (long)last.First + last.Count - 1) - last.First + 1, 1, Shell.EnterStep);
        PeekWindow([last.Path, "+"], (PeekPlace.Step, step), 1, false, false);
    }

    // Shift+Enter there: the window of the last peek moved up by enterstep lines, as "-" moves it. At the top of the file:
    // told, nothing shown again
    private void PeekBackUp()
    {
        if (_lastPeek is not { } last) return;
        if (last.First <= 1)
        {
            Line(Lang.F("The top of {0}", Path.GetFileName(last.Path)));
            return;
        }

        // (the line above the window is in the next one, also when lines that wrap leave room for a few, and when the step
        // is larger than the window: none is skipped)
        PeekWindow([last.Path, "-"], (PeekPlace.Step, -Math.Min(Shell.EnterStep, last.Count)), 1, false, false, into: last.First - 1);
    }

    // The place a word after peek is ("+": a step of 1 line, as set; "50%": 50), or null
    private static (PeekPlace Place, int Value)? PlaceOf(string word)
    {
        if (PeekStep(word) is var step && step != 0) return (PeekPlace.Step, step);
        switch (word.ToLowerInvariant())
        {
            case "top":
                return (PeekPlace.Top, 0);
            case "middle":
                return (PeekPlace.Middle, 0);
            case "bottom":
                return (PeekPlace.Bottom, 0);
            case "all":
                return (PeekPlace.All, 0);
        }

        return word.Length is > 1 and <= 4 && word[^1] == '%' &&
               IsNumber(word[..^1], out var percent) && percent <= 100
            ? (PeekPlace.Percent, percent)
            : null;
    }

    // The file searched last by peek, the text (a regular expression: Expression) and the line found ("/" and "?" go on
    // from it, in the file peeked last)
    private (string Path, string Text, int Line, bool Expression)? _lastSearch;

    // The file of the last print, and the lines as numbers, a place (top, all ...) or a text ("print again", pp)
    private (string Path, string Word, string? Search)? _lastPrint;

    // The file whose peeks mark the lines with what was searched for last ("/storm", a row of find -t), and the pattern:
    // as long as the windows of that search are moved or shown again. Null: none
    private (string Path, System.Text.RegularExpressions.Regex Pattern)? _marked;

    // "peek /storm", "/storm" alone: a search in the file peeked last
    private void SearchLastPeek(string text)
    {
        if (_lastPeek is not { } peeked)
        {
            Error(Lang.T("No file peeked yet: peek a file first (peek plot.md)"));
            return;
        }

        PeekSearch(peeked.Path, text, 0, _expressionSearch);
    }

    // A row of the last list that a word is (a number), or null: nothing told
    private Item? RowOf(string word) =>
        IsNumber(word, out var row) && !File.Exists(PathOf(word)) && !System.IO.Directory.Exists(PathOf(word)) &&
        row >= 1 && row <= LastList.Count && LastList[row - 1].Path.Length > 0
            ? LastList[row - 1]
            : null;

    // A line found by find -t: the window around it, marked. When the file changed since, the line with the text
    // nearest to it is marked; when none has it, the window is at the line, with no mark
    private void PeekFound(string path, string searched, int line, bool expression)
    {
        if (ReadableFile(new Item(path, false)) is not { } file) return;
        var text = file.Text;
        var lines = LinesOfText(text);
        // (a regular expression of find -x: as it was found; one that cannot be made now marks no line)
        var pattern = FileSearch.SearchPattern(searched, expression, out _);
        _marked = pattern is null ? null : (Path.GetFullPath(path), pattern);
        if (pattern is null)
        {
            PeekAtLine(path, line, false, null, text);
            return;
        }

        var found = Enumerable.Range(1, lines.Count).Where(i => FileSearch.Matches(pattern, lines[i - 1])).ToList();
        var target = found.Count == 0 ? 0 : found.MinBy(i => Math.Abs(i - line));
        if (target > 0) _lastSearch = (Path.GetFullPath(path), searched, target, expression);
        // (the cursor to what was found first, so the peek shows the cursor there)
        if (target > 0) CursorToSearch(path, target);
        PeekAtLine(path, target > 0 ? target : line, target > 0, null, text);
    }

    // The window of a peek around a line (two lines of it above; the line at the top of a window of 1 or 2 lines),
    // as large as the last window of the file (for another, the setting peeklines), the line marked
    private void PeekAtLine(string path, int line, bool mark, (int Number, int Count)? match, string text)
    {
        var same = _lastPeek is { } before && FileOperations.SamePath(before.Path, path);
        // (as high as the room there is, or as the last window)
        var size = (same ? _peekSize : DefaultPeekSize) == PeekSize.Auto && PeekRoom(Path.GetFileName(path), out _) is { } room ? room
            : same ? _lastPeek!.Value.Count
            : Shell.PeekLines;
        var first = size < 3 ? line : Math.Max(1, line - 2);
        PeekLinesFrom(path, first, size, mark: mark ? line : 0, match: match, loaded: text);
    }

    // "peek notes.md /storm": the window at the first line with the text in it (letter case alike; "*" and "?" as
    // find -t takes them: "storm*night"), two lines of it above, the line marked. "direction" 1 ("/"): the next line
    // with it after the one found last, -1 ("?"): the one before; at the end the search goes round, and it is told
    private void PeekSearch(string fileWord, string text, int direction, bool expression)
    {
        if (text.Trim().Length == 0)
        {
            Error(Lang.T("Give a text: peek notes.md /storm"));
            return;
        }

        // ("-x": a regular expression, letter case alike)
        if (FileSearch.SearchPattern(text, expression, out var problem) is not { } pattern)
        {
            Error(problem);
            return;
        }

        if (Existing(fileWord) is not { } item || ReadableFile(item) is not { } file) return;
        var lines = LinesOfText(file.Text);
        var found = new List<int>();
        // (the first line a regular expression took too long on: told, when no line is found)
        var slow = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (FileSearch.Matches(pattern, lines[i], out var tooSlow)) found.Add(i + 1);
            else if (tooSlow && slow == 0) slow = i + 1;
        }

        var path = Path.GetFullPath(item.Path);
        if (found.Count == 0)
        {
            Error(slow > 0
                ? Lang.F("-x: the regular expression took too long at line {0}", slow)
                : Lang.F("No line with {0} in {1}", text, Path.GetFileName(path)));
            return;
        }

        // From the line worked on ($line: the line found last, unless it was moved or a command worked on another line),
        // when the same text was searched for in this file before; or from the top
        var from = direction != 0 && _lastSearch is { } last && last.Text == text && last.Expression == expression &&
                   FileOperations.SamePath(last.Path, path)
            ? IsFile(path) && FileLine is { } worked ? worked : last.Line
            : 0;
        int target;
        if (direction > 0)
        {
            target = found.FirstOrDefault(line => line > from);
            if (target == 0)
            {
                target = found[0];
                Line(Lang.T("(from the top again)"));
            }
        }
        else if (direction < 0)
        {
            target = found.LastOrDefault(line => line < from);
            if (target == 0)
            {
                target = found[^1];
                Line(Lang.T("(from the end again)"));
            }
        }
        else
        {
            target = found[0];
        }

        _lastSearch = (path, text, target, expression);
        // (a search of peek is the text cursor / and select / go on with: not a regular expression, and not a text with the
        // wildcards * and ?, which cursor and select take as they are)
        if (!expression && text.IndexOfAny(['*', '?']) < 0) _textSearched = text;
        _marked = (path, pattern);
        // (the cursor to what was found first, so the peek shows the cursor there)
        CursorToSearch(path, target);
        PeekAtLine(path, target, true, (found.IndexOf(target) + 1, found.Count), file.Text);
    }

    // "/" and "?" alone: the next line with the text searched last, or the one before, from $line, in the file peeked last
    private void SearchAgain(int direction)
    {
        if (_lastSearch is not { } searched || _lastPeek is not { } peeked)
        {
            Error(Lang.T("Nothing searched yet: peek notes.md /storm"));
            return;
        }

        PeekSearch(peeked.Path, searched.Text, direction, searched.Expression);
    }

    // The last peek of this shell: the file, its first line and how many lines (for "peek +" and "."), and when the
    // file was last written, how long it was and a hash of its text then (for the setting autopeek)
    private (string Path, int First, int Count, (DateTime, long)? Stamp, int Hash)? _lastPeek;

    // The largest file whose text autopeek reads after a command to tell a change its time and length miss
    private const long AutoPeekReadLimit = 4 * 1024 * 1024;

    // "." and "peek" alone: the window of the last peek shown again, the same lines of the same file, read as it is
    // now (after a change made to it: insert, change, lines, another program ...); at its end when it got shorter
    private void PeekAgain(bool auto = false)
    {
        if (_lastPeek is not { } previous)
        {
            Error(Lang.T("No file peeked yet: peek a file first (peek plot.md)"));
            return;
        }

        PeekLinesFrom(previous.Path, previous.First, previous.Count, auto, into: OpenedLine);
    }

    // When a file was last written, and how long it is (null: it is not there, or cannot be read)
    private static (DateTime, long)? StampOf(string path)
    {
        try
        {
            var info = new FileInfo(FileOperations.LinkedFile(path));
            return info.Exists ? (info.LastWriteTimeUtc, info.Length) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
                                       NotSupportedException)
        {
            return null;
        }
    }

    // The setting autopeek: after a command that changed the file of the last peek (insert, change, lines,
    // shift, trim, undo, or another program), its window is shown again, with its
    // name above it. A change is told by the time the file was written and its length, or else by its text (a change
    // of the same length within the time the file system tells apart)
    private void AutoPeek(string command)
    {
        if (!Shell.AutoPeek || _lastPeek is not { } previous ||
            command is "peek" or "." or "+" or "++" or "-" or "--" or "/" or "?" || command.StartsWith('/'))
        {
            return;
        }

        var now = StampOf(previous.Path);
        if (now is null) return;
        if (now == previous.Stamp)
        {
            if (now.Value.Item2 > AutoPeekReadLimit) return;
            try
            {
                if (TextFile.Load(previous.Path).Text.GetHashCode() == previous.Hash) return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return;
            }
        }

        // (with the markers, the first of them names the file)
        if (!Shell.Markers) Line(Lang.F("(peek again: {0})", Path.GetFileName(previous.Path)));
        PeekAgain(true);
    }

    /// <summary>
    /// A file or directory renamed or moved: the last peek of the shell that runs follows it
    /// </summary>
    internal static void LastPeekFollows(string from, string to) => Shell.Current?.PeekFollows(from, to);

    /// <summary>
    /// A file or directory renamed or moved: what the shell that runs keeps of it follows, the last peek, $file in a
    /// directory renamed, the files grabbed, the files of the last split and the file of the last print
    /// </summary>
    internal static void SessionFollows(string from, string to) => Shell.Current?.FollowMoved(from, to);

    private void FollowMoved(string from, string to)
    {
        PeekFollows(from, to);
        // ($file in a directory renamed: the same file at the new path, so @ goes on in it. The file itself renamed is the last
        // list, and becomes $file without a line, as rename makes it)
        if (_file is not null && FileOperations.IsInside(_file, from) && FileOperations.FollowedPath(_file, from, to) is { } file) _file = file;
        FollowGrabbed(from, to);
        FollowLastSplit(from, to);
        if (_lastPrint is { } print && FileOperations.FollowedPath(print.Path, from, to) is { } printed) _lastPrint = print with { Path = printed };
        FollowSelection(from, to);
    }

    // The last peek follows its file when it is renamed or moved (or the directory it is in), so "." and "+" go on in
    // it
    private void PeekFollows(string from, string to)
    {
        // (the search too, so "/" goes on from the line found)
        if (_lastSearch is { } last && FileOperations.FollowedPath(last.Path, from, to) is { } searched)
        {
            _lastSearch = last with { Path = searched };
        }

        PeeksLeftFollow(from, to);
        if (_lastPeek is { } previous && FileOperations.FollowedPath(previous.Path, from, to) is { } path)
        {
            _lastPeek = previous with { Path = path };
            if (_peekRecalled is { } recalled && FileOperations.SamePath(recalled.Path, previous.Path)) _peekRecalled = recalled with { Path = path };
            if (_marked is { } search && FileOperations.SamePath(search.Path, previous.Path)) _marked = search with { Path = path };
        }
    }

    // How far "+", "++", "-" and "--" move the window of peek (settings peekstep and peekbigstep; 0:
    // another word)
    private static int PeekStep(string word) => word switch
    {
        "+" => Shell.PeekStep,
        "++" => Shell.PeekBigStep,
        "-" => -Shell.PeekStep,
        "--" => -Shell.PeekBigStep,
        _ => 0
    };

    // "40": the first 40 lines; "100-120": those lines; "+100": the lines from line 100 (setting peeklines), and
    // "+100" "30": 30 of them
    internal static bool LinesOf(string text, string? count, out int first, out int last)
    {
        first = 1;
        last = 0;
        if (text.StartsWith('+'))
        {
            var many = Shell.PeekLines;
            // (a line too large for a number is past the end, as open and insert take it)
            if (!IsLine(text, out first) || first < 1 ||
                (count is not null && (!IsNumber(count, out many) || many < 1)))
            {
                return false;
            }

            last = (int)Math.Min((long)first + many - 1, int.MaxValue);
            return true;
        }

        if (count is not null) return false;
        var dash = text.IndexOf('-');
        if (dash < 0) return IsNumber(text, out last) && last > 0;
        return IsNumber(text[..dash], out first) && IsNumber(text[(dash + 1)..], out last) && first > 0 && last >= first;
    }

    // The last search of this Beeline ("find" alone shows it again, "find -r" makes it again): where, what was looked
    // for, when, and what was found. Kept while Beeline runs, as $peek is
    private sealed record FindSearch(string Directory, FileSearch.Options Options, DateTime When, FileSearch.Outcome Outcome);

    private static FindSearch? _lastFind;

    /// <summary>
    /// Forget the last search (a new Beeline, or a test)
    /// </summary>
    internal static void ForgetFind() => _lastFind = null;

    // "find plot", "find *.md", "find -t storm", "find *.md -t the storm": files in the directory you are in and the
    // directories in it, by name (a part of it, or with * and ?), and by a text in them (after -t). Hidden files are
    // left out, and only text files are searched for text. The rows show the path
    // from the directory searched; options before the name, in any order: "-l" the full paths (for scripts), "-f" the folder and the name ("drafts/storm.md"), "-b" the name only ("storm.md"),
    // with the folder after a name two rows have, "-d" when each file was last changed (after the name). The rows are
    // the same in each: "open 3", "info 3" take row 3. "-h": here only, not in the directories in it (kept with the
    // search, so "find -r" makes it here only again).
    // "find" alone (or with -l, -f, -b, -d only) shows the last search again, as it was found, from wherever you are;
    // "find -r" searches again for the same in the directory of the last search
    private void Find(string argument)
    {
        var (full, folder, bare, dates, repeat, here) = (false, false, false, false, false, false);
        var expression = false;
        argument = argument.TrimStart();
        while (argument.StartsWith('-'))
        {
            var word = argument.Split(null, 2)[0];
            // ("-t": the text, read below)
            if (word == "-t") break;
            if (word is not ("-l" or "-f" or "-b" or "-d" or "-h" or "-r" or "-x"))
            {
                Error(Lang.F("Not taken: {0} (-l full paths, -f folder/name, -b names only, -d dates, -h here only, -r again, -x regular expressions, -t text)",
                    word));
                return;
            }

            if (word == "-l") full = true;
            else if (word == "-f") folder = true;
            else if (word == "-b") bare = true;
            else if (word == "-d") dates = true;
            else if (word == "-h") here = true;
            else if (word == "-x") expression = true;
            else repeat = true;
            argument = argument[word.Length..].TrimStart();
        }

        // ("-h" is for a search made now: the last search shown or made again is as it was made)
        if (here && (repeat || argument.Trim().Length == 0))
        {
            Error(Lang.T("find -h needs a name or a text: find -h *.md, find -h -t storm"));
            return;
        }

        // (-x too: "find -r" makes a search with regular expressions again as it was made)
        if (expression && (repeat || argument.Trim().Length == 0))
        {
            Error(Lang.T("find -x needs a name or a text: find -x \"^chapter-\\d+\\.md$\", find -x -t \"^- \\[ \\]\""));
            return;
        }

        // "find", "find -b": the last search shown again; "find -r": made again where it was made
        if (argument.Trim().Length == 0 && (_lastFind is not null || repeat))
        {
            if (_lastFind is not { } last)
            {
                Error(Lang.T("No search yet: find plot, find -t storm"));
                return;
            }

            if (repeat)
            {
                if (!System.IO.Directory.Exists(last.Directory))
                {
                    Error(Lang.F("{0} is not there any more: the search is not made again", last.Directory));
                    return;
                }

                Line(Lang.F("Search again: {0} in {1}", Searched(last.Options), last.Directory));
                MakeSearch(last.Directory, last.Options, full, folder, bare, dates);
                return;
            }

            Line(Lang.F("Last search: {0} in {1} ({2})", Searched(last.Options), last.Directory,
                IsoDateTime.Local(last.When, "HH:mm")));
            ShowSearch(last, full, folder, bare, dates);
            return;
        }

        if (repeat)
        {
            Error(Lang.T("find -r makes the last search again: give no name or text after it"));
            return;
        }

        var text = string.Empty;
        var at = argument.IndexOf("-t ", StringComparison.Ordinal);
        if (argument.TrimEnd().EndsWith("-t", StringComparison.Ordinal) && at < 0) at = argument.TrimEnd().Length - 2;
        if (at >= 0 && (at == 0 || char.IsWhiteSpace(argument[at - 1])))
        {
            text = argument.Length > at + 3 ? argument[(at + 3)..].Trim() : string.Empty;
            // (in quotes: without them, "find -t "# *"", as the lists take -t)
            text = Unquoted(text) ?? text;
            argument = argument[..at];
        }

        // ("*" and "?" in the name, and in the text: "find -t storm*night")
        // ("-x": the name and the text are regular expressions, letter case alike)
        var options = new FileSearch.Options
        {
            Name = argument.Trim().Trim('"'),
            Text = text,
            Subfolders = !here,
            TextWildcards = true,
            IsRegex = expression
        };
        var problem = FileSearch.Validate(options);
        if (problem != DialogText.Success)
        {
            Error(Lang.F("{0} (find plot, find *.md, find -t storm)", problem));
            return;
        }

        MakeSearch(Directory, options, full, folder, bare, dates);
    }

    // What a search looked for, as typed: "storm", "-t storm", "*.md -t attic", "-h *.md" (here only)
    private static string Searched(FileSearch.Options options) =>
        (options.Subfolders ? string.Empty : "-h ") + (options.IsRegex ? "-x " : string.Empty) +
        (options.Text.Length == 0 ? options.Name
            : options.Name.Length == 0 ? "-t " + options.Text
            : options.Name + " -t " + options.Text);

    // A search made in a directory and its directories (or only in it: -h), kept as the last search, and shown
    private void MakeSearch(string directory, FileSearch.Options options, bool full, bool folder, bool bare, bool dates)
    {
        // English: the log
        FileRules.LogFileOperation("Search", directory + (options.Subfolders ? " (with subfolders)" : " (here only)"),
            DialogText.Success);
        var search = new FindSearch(directory, options, DateTime.UtcNow, Searched(directory, options));
        _lastFind = search;
        ShowSearch(search, full, folder, bare, dates);
    }

    // A search made, with how far it is shown on the window while it runs, and Esc to stop it
    private FileSearch.Outcome Searched(string directory, FileSearch.Options options)
    {
        if (ShowProgress is null && StopRequested is null) return FileSearch.Search(directory, options);
        var watch = Stopwatch.StartNew();
        var next = 0L;
        var shown = false;
        try
        {
            return FileSearch.Search(directory, options, progress =>
            {
                if (watch.ElapsedMilliseconds < next) return true;
                next = watch.ElapsedMilliseconds + ProgressEvery;
                if (StopRequested?.Invoke() == true) return false;
                if (watch.ElapsedMilliseconds < ProgressAfter) return true;
                ShowProgress?.Invoke(progress.Total > 0
                    ? Lang.F("search: {0}/{1}", progress.Read, progress.Total)
                    : Lang.F("search: {0} files", progress.Found), PromptShown(Prompt()));
                shown = true;
                return true;
            });
        }
        finally
        {
            if (shown) ShowProgress?.Invoke(null, string.Empty);
        }
    }

    // The rows of a search, numbered, as the last list: the path from the directory searched (or as the options
    // say), the line found after a search by text, and "(missing)" after a file gone since. "dates": when each file
    // was last changed, read now (a directory has none: its date changes with the files in it), lined up after the
    // names (not after full paths: the rows would be wider than the window), and before the line found
    private void ShowSearch(FindSearch search, bool full, bool folder, bool bare, bool dates)
    {
        var outcome = search.Outcome;
        var text = search.Options.Text;
        // "-f" and "-b": as recent and fav show them (with "-l" the full paths win)
        var names = !full && (folder || bare)
            ? Names([.. outcome.Results.Select(result => (result.Path, result.IsDirectory))], false, folder)
            : null;
        var missing = " " + DialogText.FavoriteMissing;
        var shownNames = outcome.Results.Select((result, i) =>
        {
            // The name or path, then "(missing)" (not with -l: the full paths for scripts), as recent shows them
            var name = names is not null
                ? names[i].EndsWith(missing, StringComparison.Ordinal) ? names[i][..^missing.Length] : names[i]
                : (full ? result.Path : Path.GetRelativePath(search.Directory, result.Path)) +
                  (result.IsDirectory ? "/" : string.Empty);
            return name + (!full && Gone(result) ? missing : string.Empty);
        }).ToList();
        var changed = dates
            ? outcome.Results.Select(result => result.IsDirectory ? null : ChangedOf(result.Path)).ToList()
            : null;
        var width = changed is null || full
            ? 0
            : outcome.Results.Select((result, i) => result.Line < 0 && changed[i] is not null ? TextMetrics.WidthOf(shownNames[i]) : 0)
                .DefaultIfEmpty(0).Max();
        var rows = outcome.Results.Select((result, i) =>
        {
            var shown = shownNames[i];
            var date = changed?[i] is { } when ? "  " + when : string.Empty;
            return result.Line >= 0
                ? (new Item(result.Path, result.IsDirectory, (result.Line + 1, 1), text, search.Options.IsRegex),
                    shown + ":" + (result.Line + 1) + date + "  " + result.LineText.Trim())
                : (new Item(result.Path, result.IsDirectory), date.Length > 0 ? Padded(shown, width) + date : shown);
        }).ToList();
        List(rows, Lang.T("Nothing found"), "find");
        if (outcome.Capped) Line(Lang.F("(the first {0}: the search stopped there)", FileSearch.MaxResults));
        if (outcome.Stopped) Line(Lang.T("(the search was stopped)"));
        if (outcome.ListCapped) Line(Lang.F("(the first {0} files were searched: search a directory further down for the rest)", FileSearch.MaxListed));
        if (outcome.Unreadable > 0) Line(Lang.F("(directories that could not be read: {0})", outcome.Unreadable));
        if (outcome.UnreadableFiles > 0) Line(Lang.F("(files that could not be read: {0})", outcome.UnreadableFiles));
        // (-x: a file the regular expression took too long on is left out, and counted)
        if (outcome.TooSlow > 0) Line(Lang.F("(files where the regular expression took too long: {0})", outcome.TooSlow));

        static bool Gone(FileSearch.Result result) =>
            result.IsDirectory ? !System.IO.Directory.Exists(result.Path) : !FileOperations.IsFileThere(result.Path);
    }

    // "hot add" (the directory you are in), "hot add 2", "hot remove 3": a directory added to the hotlist, or taken
    // off it
    private void ChangeHotlist(string argument, bool add)
    {
        var words = Words(argument);
        if (words.Count > 1 || (!add && words.Count == 0))
        {
            Error(add ? Lang.T("Give a directory, or none for this one: hot add 2") : Lang.T("Give what to take off: hot remove 3"));
            return;
        }

        // (one that is gone can be taken off)
        var item = words.Count == 0 ? new Item(Directory, true) : add ? Existing(words[0]) : Resolve(words[0], true);
        if (item is null) return;
        if (!item.IsDirectory || (!add && File.Exists(item.Path)))
        {
            Error(Lang.F("Not a directory: {0}", item.Path));
            return;
        }

        DirectoryHotlist.Load();
        if (add)
        {
            var added = DirectoryHotlist.Add(item.Path);
            if (added == DirectoryHotlist.AddResult.AlreadyThere)
            {
                Line(Lang.F("Already in the hotlist: {0}", item.Path));
                return;
            }

            if (added == DirectoryHotlist.AddResult.Full)
            {
                Error(Lang.T("The hotlist is full"));
                return;
            }

            EventLog.Add(DialogText.LogFile + "Hotlist add: " + item.Path);
            Done(DirectoryHotlist.Save(), Lang.F("Added to the hotlist: {0}", item.Path), null);
            return;
        }

        var index = DirectoryHotlist.Items.ToList().FindIndex(entry => FileOperations.SamePath(entry.Path, item.Path));
        if (index < 0)
        {
            Line(Lang.F("Not in the hotlist: {0}", item.Path));
            return;
        }

        DirectoryHotlist.RemoveAt(index);
        EventLog.Add(DialogText.LogFile + "Hotlist remove: " + item.Path);
        Done(DirectoryHotlist.Save(), Lang.F("Taken off the hotlist: {0}", item.Path), null);
    }
}
