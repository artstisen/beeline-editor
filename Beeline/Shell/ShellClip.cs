namespace Beeline;

/// <summary>
/// "clip": a path, a name, the text of a file, some of its lines or words of a line, or the value of a register, to
/// the clipboard and/or the paste bin, as set (clipboard, pastebin), and to $clip, which the commands take as a
/// register. What is copied is never logged
/// </summary>
internal sealed partial class ShellSession
{
    // "clip 3", "clip path 3": the full path of row 3 of the last list (or of a file or directory typed; "." the one
    // the shell is in); "clip name 3": its name; "clip text 3": the text of the file; "clip lines 3 4-6": lines of it,
    // as "lines" and "shift" take them ("4", "4-6", "4,7,9-10", "+100 20", a text in the line); "clip words 3 12
    // 6-9": words of line 12, by the numbers words shows ("-p": all between blanks); "clip $note": the value of the
    // register, as it is
    private void Clip(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            Error(Lang.T("Give what to copy: clip 3, clip name 3, clip text 3, clip lines 3 +10 5"));
            return;
        }

        var kind = words[0].ToLowerInvariant();
        string text;
        string shown;
        if (IsClipOfRegister("clip " + argument))
        {
            if (!ClipOfRegister(words, out text, out shown)) return;
            kind = "register";
        }
        else
        {
            if (kind is not ("path" or "name" or "text" or "lines" or "words")) kind = "path";
            else words.RemoveAt(0);
            // "clip lines notes.md 4-6 cut": copied, then taken out of the file (a file and lines before it: "clip lines
            // notes.md cut" is the lines with "cut" in them)
            if (kind == "lines" && words.Count >= 3 && words[^1].Equals("cut", StringComparison.OrdinalIgnoreCase))
            {
                words.RemoveAt(words.Count - 1);
                CutLines(words);
                return;
            }

            // "clip words notes.md 12 6-9 cut": copied, then taken out of the line
            if (kind == "words" && words.Count > 0 && words[^1].Equals("cut", StringComparison.OrdinalIgnoreCase))
            {
                words.RemoveAt(words.Count - 1);
                CutWords(words);
                return;
            }

            if (kind == "words" ? !ClipWords(words, out text, out shown) : !ClipText(kind, words, out text, out shown))
                return;
        }

        CopyClip(kind, text, shown);
    }

    // "path", "name": the full path, or the name, of the file worked on last ($file)
    // copied; "path 3", "name plot.md": of that file or directory, as "clip path 3" and "clip name 3"
    private void ClipPathOrName(string kind, string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (_file is null)
            {
                Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
                return;
            }

            // (the buffer has no path or name of a file: write gives it one)
            if (RefusedBuffer(_file)) return;
            // (the path and name are known: copied also when the file was moved or deleted since, as $file shows it)
            var known = kind == "path" ? _file : Path.GetFileName(_file);
            CopyClip(kind, known, known);
            return;
        }

        if (words.Count > 1)
        {
            Error(Lang.F("Give one file or directory: {0} 3", kind));
            return;
        }

        if (!ClipText(kind, words, out var text, out var shown)) return;
        CopyClip(kind, text, shown);
    }

    // A text copied: to $clip, and the clipboard (through the terminal, and/or the paste bin, as set), and told
    // True when it is kept for $clip (also when the clipboard of the system did not take it); false, and told, for
    // an empty text
    private bool CopyClip(string kind, string text, string shown)
    {
        if (text.Length == 0)
        {
            Error(Lang.T("Nothing to copy: it is empty"));
            return false;
        }

        // $clip: kept in Beeline, also without a terminal (a script: "clip lines notes.md 4-6", then "insert plan.md
        // bottom $clip")
        // (the text of a file without the line break that ends its last line: one line is one line, and a blank
        // line at the end is a line)
        ShellRegisters.Clip = kind == "text" && text.EndsWith('\n') ? text[..^1] : text;
        // English: the log (what kind, never the text)
        EventLog.Add(DialogText.LogShell + ": clip: " + kind);
        // Without a terminal (the output to a file or a program) the clipboard sequence would end up in the output:
        // $clip only, and the paste bin if it is turned on
        if (!Clipboard && !SystemClipboard.PasteBin)
        {
            Line(Lang.T("Kept for $clip (no clipboard here)"));
            TextLine("  " + shown.Replace("\n", "\n  "));
            return true;
        }

        if (!SystemClipboard.UseClipboard && !SystemClipboard.PasteBin)
        {
            Line(Lang.T("Kept for $clip (the clipboard is off: set clipboard true, or set pastebin true)"));
            TextLine("  " + shown.Replace("\n", "\n  "));
            return true;
        }

        var (message, isError) = SystemClipboard.Copy(text, true, Clipboard);
        if (isError)
        {
            Error(message);
            return true;
        }

        Line(message);
        TextLine("  " + shown.Replace("\n", "\n  "));
        return true;
    }

    // The text of the kind asked for, and what is told of it (the path or name copied, or the lines). False when it
    // cannot be had (told)
    private bool ClipText(string kind, List<string> words, out string text, out string shown)
    {
        text = shown = string.Empty;
        var lines = kind == "lines";
        if (words.Count == 0 || (!lines && words.Count > 1) || (lines && (words.Count is < 2 or > 3 ||
                                                                         (words.Count == 3 && !words[1].StartsWith('+')))))
        {
            Error(lines
                ? Lang.T("Give a file and the lines: clip lines 3 40, clip lines 3 4-6, clip lines 3 +100 30")
                : Lang.F("Give one file or directory: clip {0} 3", kind));
            return false;
        }

        if (Existing(words[0]) is not { } item) return false;
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(item.Path));
        if (kind is "path" or "name")
        {
            // (the buffer has no path or name of a file: write gives it one)
            if (RefusedBuffer(path)) return false;
            text = kind == "path" ? path : Path.GetFileName(path);
            // (a root, as "C:\" or "/", has no name: its path)
            if (text.Length == 0) text = path;
            shown = text;
            return true;
        }

        if (ReadableFile(item) is not { } file) return false;
        var all = TextBuffer.Normalize(file.Text);
        if (!lines)
        {
            text = all;
            shown = Lang.F("{0} ({1} characters)", path, all.Length);
            return true;
        }

        // The lines as "lines" and "shift" take them: "40" is line 40 (peek shows the first 40, as it only shows them).
        // (the last line break does not start a line)
        var rows = LinesOfText(all);
        if (PickedLines(words[1], words.Count == 3 ? words[2] : null, rows, item.Path) is not { } picked) return false;
        text = string.Join("\n", picked.Select(number => rows[number - 1]));
        shown = LinesPicked(picked, path);
        return true;
    }

    // "clip words notes.md 12 6-9" ("-p" first: a word is all between blanks): the words of the line by their numbers,
    // as words shows them ("#6", "#6:19", "6-9"), from the start of the first to the end of the last, as they are in
    // the line, what is between them too ("text, that I want"). The file is only read: $file, $line and the last list
    // stay as they were. False when the words cannot be had (told)
    private bool ClipWords(List<string> words, out string text, out string shown)
    {
        text = shown = string.Empty;
        if (BlanksOption(words) is not { } blanks) return false;
        var usage = Lang.T("Give a file, a line and the words: clip words notes.md 12 6-9");
        if (words.Count != 3)
        {
            Error(usage);
            return false;
        }

        if (!WordNumbers(words[2], out var first, out var last, out var columns))
        {
            Error(Lang.F("Not words: {0} (as 9, or 5-7)", words[2]));
            return false;
        }

        if (LineOf(words[0], words[1], usage, true) is not { } at) return false;
        var line = at.Lines[at.Line - 1];
        // (the numbers as words showed them, as word takes them)
        if (!WordsAsShown(at.Item.Path, at.Line, line, blanks, [(first, last)], columns)) return false;
        var found = LineWords.Find(line, blanks);
        var number = at.Line;
        var start = found[first - 1].Start;
        text = line[start..(found[last - 1].Start + found[last - 1].Length)];
        var path = Path.GetFullPath(at.Item.Path);
        shown = first == last
            ? Lang.F("Word {0} of line {1} of {2}", first, number, Buffers.Shown(path))
            : Lang.F("Words {0}-{1} of line {2} of {3}", first, last, number, Buffers.Shown(path));
        return true;
    }

    // "clip words notes.md 12 6-9 cut": the words copied as delete takes them out (with the marks around them that open
    // and close each other, "**bold**"), and then taken out of the line, as "word ... delete" does. Copied first, so a
    // failure to write the file leaves them in both, never in neither (as "lines ... cut"). The line is then shown,
    // with the words numbered again, and the file is $file at that line. "undo" puts them back; $clip keeps them
    private void CutWords(List<string> words)
    {
        if (BlanksOption(words) is not { } blanks) return;
        var usage = Lang.T("Give a file, a line and the words: clip words notes.md 12 6-9 cut");
        if (words.Count != 3)
        {
            Error(usage);
            return;
        }

        if (!WordNumbers(words[2], out var first, out var last, out var columns))
        {
            Error(Lang.F("Not words: {0} (as 9, or 5-7)", words[2]));
            return;
        }

        if (LineOf(words[0], words[1], usage) is not { } at) return;
        var line = at.Lines[at.Line - 1];
        if (!WordsAsShown(at.Item.Path, at.Line, line, blanks, [(first, last)], columns)) return;
        var (taken, rest) = LineWords.Cut(line, first, last, blanks);
        var path = Path.GetFullPath(at.Item.Path);
        // (copied first: in $clip whether or not the clipboard took it)
        if (!CopyClip("words", taken, first == last
                ? Lang.F("Word {0} of line {1} of {2}", first, at.Line, Buffers.Shown(path))
                : Lang.F("Words {0}-{1} of line {2} of {3}", first, last, at.Line, Buffers.Shown(path))))
        {
            return;
        }

        at.Lines[at.Line - 1] = rest;
        // (the path and the line, never the text)
        if (!SavedEdit(at.File, JoinedAs(at.File, at.Lines), "Cut words", at.Item.Path + ":" + at.Line)) return;

        LastList = [new(at.Item.Path, false, (at.Line, 1))];
        _wordsShown = (path, at.Line, blanks);
        ShowChangedLine(at.Line, rest);
        Line(first == last
            ? Lang.F("{0}: word {1} taken out of line {2}", at.Item.Path, first, at.Line)
            : Lang.F("{0}: words {1}-{2} taken out of line {3}", at.Item.Path, first, last, at.Line));
        if (LineWords.Find(rest, blanks).Count > 0) ShowWords(at.Item.Path, at.Line, rest, blanks);
    }

    // "clip lines notes.md 4-6 cut" (also 4,7, +100 20 and a text, as clip lines takes them): the lines copied, and then
    // taken out of the file, as "clip words ... cut" does with words. Copied first, so a failure to write the file leaves
    // them in both, never in neither. The file is then $file, at the line after them. "undo" puts them back; $clip keeps
    // them
    private void CutLines(List<string> words)
    {
        if (words.Count is < 2 or > 3 || (words.Count == 3 && !words[1].StartsWith('+')))
        {
            Error(Lang.T("Give a file and the lines: clip lines notes.md 4-6 cut, clip lines notes.md +100 30 cut"));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;
        var rows = LinesOfText(TextBuffer.Normalize(file.Text));
        if (PickedLines(words[1], words.Count == 3 ? words[2] : null, rows, item.Path) is not { } picked) return;
        var path = Path.GetFullPath(item.Path);
        // (copied first: in $clip whether or not the clipboard took it)
        if (!CopyClip("lines", string.Join("\n", picked.Select(number => rows[number - 1])), LinesPicked(picked, path))) return;

        HashSet<int> taken = [.. picked];
        List<string> left = [.. rows.Where((_, at) => !taken.Contains(at + 1))];
        // (the path and the lines, never the text)
        // (all of them: an empty file, not one empty line)
        if (!SavedEdit(file, left.Count == 0 ? string.Empty : JoinedAs(file, left), "Cut lines", item.Path + ":" + picked.Min() + "-" + picked.Max())) return;

        // (the line after them, as it is now; none left: before the first line, as in a new file)
        var at = Math.Min(picked.Min(), left.Count);
        LastList = at > 0 ? [new(item.Path, false, (at, 1))] : [new(item.Path, false)];
        if (at == 0) _line = 0;
        Line(taken.Count == 1
            ? Lang.F("{0}: line {1} taken out", item.Path, picked[0])
            : Lang.F("{0}: {1} lines taken out", item.Path, taken.Count));
    }

    // "clip $note", "clip $note[2-4]", "clip lines $note 2-4", "clip text $note": a register copied, as clip copies a file
    // (its value as it is: not put in the line first, where it would be taken as a path)
    private static bool IsClipOfRegister(string line)
    {
        var words = Words(line);
        if (words.Count < 2 || !words[0].Equals("clip", StringComparison.OrdinalIgnoreCase)) return false;
        var kind = words[1].ToLowerInvariant();
        // (after lines or text: the register, whatever comes after it; too many words or too few are told in ClipOfRegister)
        return words.Count == 2 ? RegisterIn(words[1], true) is not null
            : kind is "text" or "lines" && RegisterIn(words[2], false) is not null;
    }

    // The register a word names ("$note", and alone also "$note[2-4]"), or null: none of that name, or not a name alone.
    // After "lines" and "text" not a name of a path ("clip lines $file 4-6": the lines of that file)
    private static string? RegisterIn(string word, bool alone)
    {
        if (word is not ['$', .. var rest]) return null;
        var name = alone && rest.IndexOf('[') is var at and > 0 && rest.EndsWith(']') ? rest[..at] : rest;
        if (!alone && ShellRegisters.PathNames.Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        return ShellRegisters.IsName(name) && ShellRegisters.Get(name) is not null ? name.ToLowerInvariant() : null;
    }

    // The text of a register to copy: its value, some lines of it ("$note[2-4]", as a command takes them: an index that is
    // not lines of it is refused before), or the lines picked as from a file ("clip lines $note 2-4", "+3 5", a text in the
    // line). False when they cannot be had (told)
    private bool ClipOfRegister(List<string> words, out string text, out string shown)
    {
        text = shown = string.Empty;
        var kind = words.Count == 1 ? null : words[0].ToLowerInvariant();
        var name = RegisterIn(words[kind is null ? 0 : 1], kind is null)!;
        var value = ShellRegisters.Get(name) ?? string.Empty;
        if (kind is null)
        {
            text = ShellRegisters.Expand(words[0], 0);
            shown = "$" + name + (words[0].EndsWith(']') ? words[0][words[0].IndexOf('[')..] : string.Empty);
            return true;
        }

        if (kind == "text" ? words.Count != 2 : words.Count is not (3 or 4))
        {
            Error(Lang.F("Give the lines of the register: clip lines ${0} 2-4, clip text ${0} (all of it)", name));
            return false;
        }

        if (kind == "text")
        {
            text = value;
            shown = Lang.F("{0} ({1} characters)", "$" + name, value.Length);
            return true;
        }

        var rows = value.Split('\n').ToList();
        // (the line was not put in, for the register to stay a name: the other words now, "clip lines $notes $n")
        var (lines, count) = (ShellRegisters.Expand(words[2], 0), words.Count == 4 ? ShellRegisters.Expand(words[3], 0) : null);
        if (PickedLines(lines, count, rows, "$" + name) is not { } picked) return false;
        text = string.Join("\n", picked.Select(number => rows[number - 1]));
        shown = LinesPicked(picked, "$" + name);
        return true;
    }

    // The lines copied, as clip tells them: "Line 4 of notes.md", "Lines 2-4 of $notes", "Lines 2, 4, 7 of ..."
    private static string LinesPicked(List<int> picked, string of) =>
        picked.Count == 1
            ? Lang.F("Line {0} of {1}", picked[0], of)
            : picked[^1] - picked[0] == picked.Count - 1
                ? Lang.F("Lines {0}-{1} of {2}", picked[0], picked[^1], of)
                : Lang.F("Lines {0} of {1}", Numbers(picked), of);
}
