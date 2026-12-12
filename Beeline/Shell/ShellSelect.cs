using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The cursor and the selection, to work inside a line the insert and print way. "cursor 12:9" puts the cursor at column
/// 9 of line 12 of $file (columns as words counts them, a wide character two), "select 12:9-20" selects columns 9 to 20,
/// and "selection cut|copy|paste|put text|delete|upper|lower" works on the selection (paste and put at the cursor when
/// nothing is selected). "select grow" and "select shrink" make the selection larger or smaller, at the end or the start,
/// by characters or words. Both belong to the file they were set in, while Beeline runs. The selection keeps the text
/// selected, and is let go when that text has changed. print shows them: in the window the selection in reverse colors,
/// and a line of "^" under the line ($cursor, $selection, $selected)
/// </summary>
internal sealed partial class ShellSession
{
    // The cursor: the file, the line (from 1), the place in it (the index of a char; the length of the line is the end)
    // and the column there, as words counts them
    private (string Path, int Line, int Index, int Column)? _cursor;

    // The selection: the file, the line, where it starts and how many chars it has, the text selected, and the first and
    // the last column of it
    private (string Path, int Line, int Start, int Length, string Text, int From, int To)? _selection;

    // "12:9", "+12:9", ".:9" (the line of $line): a line and a column
    [GeneratedRegex(@"^\+?(\d{1,9}|\.):(\d{1,9})$")]
    private static partial Regex PlacePattern();

    // "12:9-20": a line, and the first and last column of a part of it
    [GeneratedRegex(@"^\+?(\d{1,9}|\.):(\d{1,9})-(\d{1,9})$")]
    private static partial Regex SpanPattern();

    // "+3", "-2w": how many chars, or words, forward or back
    [GeneratedRegex(@"^([+-])(\d{1,9})(w?)$", RegexOptions.IgnoreCase)]
    private static partial Regex StepPattern();

    // "3", "2w": how many chars, or words
    [GeneratedRegex(@"^(\d{1,9})(w?)$", RegexOptions.IgnoreCase)]
    private static partial Regex CountPattern();

    // $cursor: "12:9"; $selection: "12:9-20"; $selected: the text selected (null: none)
    private string? CursorValue() => _cursor is { } cursor
        ? cursor.Line.ToString(CultureInfo.InvariantCulture) + ":" + cursor.Column.ToString(CultureInfo.InvariantCulture)
        : null;

    private string? SelectionValue() => _selection is { } selection
        ? selection.Line.ToString(CultureInfo.InvariantCulture) + ":" + selection.From.ToString(CultureInfo.InvariantCulture) + "-" +
          selection.To.ToString(CultureInfo.InvariantCulture)
        : null;

    private string? SelectedValue() => _selection?.Text;

    // "cursor": the line with the cursor marked; "cursor 12:9", "cursor .:9", "cursor start|end", "cursor /text" (the next
    // text after the cursor), "cursor +3", "cursor -2w" (characters or words)
    private void CursorCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentCursor() is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.Number);
            return;
        }

        var usage = Lang.T("Give a place: cursor 12:9 (line 12, column 9), cursor end, cursor /text, cursor +3");
        var word = words[0];
        if (word.StartsWith('/'))
        {
            if (TextAfterSlash(argument) is not { } text) return;
            if (FileLines() is not { } file) return;
            var from = _cursor is { } c && FileOperations.SamePath(c.Path, file.Item.Path) ? (c.Line, c.Index + 1) : (FileLine ?? 1, 0);
            if (FoundAfter(file.Lines, from, text) is not { } found)
            {
                Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
                return;
            }

            SetCursor(file.Item, file.File, file.Lines, found.Line, found.Index);
            return;
        }

        if (words.Count > 1)
        {
            Error(usage);
            return;
        }

        if (PlacePattern().Match(word) is { Success: true } place)
        {
            if (LineOf(place.Groups[1].Value) is not { } at) return;
            var line = at.Lines[at.Line - 1];
            var column = int.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture);
            if (LineWords.IndexOfColumn(line, column) is not { } index)
            {
                Error(NoColumn(at.Line, line, column, true));
                return;
            }

            SetCursor(at.Item, at.File, at.Lines, at.Line, index);
            return;
        }

        if (word.ToLowerInvariant() is "start" or "end" || StepPattern().IsMatch(word))
        {
            if (CurrentCursor() is not { } now) return;
            var line = now.Lines[now.Number - 1];
            var index = word.ToLowerInvariant() switch
            {
                "start" => 0,
                "end" => line.Length,
                _ => Stepped(line, now.Index, StepPattern().Match(word))
            };
            SetCursor(now.Item, now.File, now.Lines, now.Number, index);
            return;
        }

        Error(usage);
    }

    // "select": the line with the selection marked; "select 12:9-20" (columns 9 to 20 of line 12), "select 12:9 5" (5
    // characters from column 9), "select /text" (the next text, after the selection or from the cursor), "select word"
    // (the word at the cursor), "select 12" (line 12), "select 12 #3-5" (words 3 to 5 of it, as words numbers them),
    // "select grow|shrink [start|end] 3|2w", "select none"
    private void SelectCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentSelection(false) is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.Number);
            return;
        }

        var usage = Lang.T("Give what to select: select 12:9-20, select /text, select word, select 12 #3-5, select grow 3");
        var first = words[0].ToLowerInvariant();
        if (first == "none")
        {
            _selection = null;
            Line(Lang.T("Nothing selected"));
            return;
        }

        if (first is "grow" or "shrink")
        {
            GrowOrShrink(first == "grow", [.. words.Skip(1)]);
            return;
        }

        if (words[0].StartsWith('/'))
        {
            if (TextAfterSlash(argument) is not { } text) return;
            if (FileLines() is not { } file) return;
            var from = _selection is { } s && FileOperations.SamePath(s.Path, file.Item.Path) ? (s.Line, s.Start + s.Length)
                : _cursor is { } c && FileOperations.SamePath(c.Path, file.Item.Path) ? (c.Line, c.Index)
                : (FileLine ?? 1, 0);
            if (FoundAfter(file.Lines, from, text) is not { } found)
            {
                Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
                return;
            }

            SetSelection(file.Item, file.File, file.Lines, found.Line, found.Index, found.Length);
            return;
        }

        if (first == "word")
        {
            if (words.Count > 1)
            {
                Error(usage);
                return;
            }

            if (CurrentCursor() is not { } at) return;
            var line = at.Lines[at.Number - 1];
            // (the word the cursor is in, or the one it is at the start of)
            if (LineWords.Find(line).FirstOrDefault(w => at.Index >= w.Start && at.Index < w.Start + w.Length) is not { Length: > 0 } word)
            {
                Error(Lang.T("No word at the cursor: cursor 12:9 puts it on one"));
                return;
            }

            SetSelection(at.Item, at.File, at.Lines, at.Number, word.Start, word.Length);
            return;
        }

        if (SpanPattern().Match(words[0]) is { Success: true } span && words.Count == 1)
        {
            if (LineOf(span.Groups[1].Value) is not { } at) return;
            var line = at.Lines[at.Line - 1];
            var from = int.Parse(span.Groups[2].Value, CultureInfo.InvariantCulture);
            var to = int.Parse(span.Groups[3].Value, CultureInfo.InvariantCulture);
            if (to < from)
            {
                Error(Lang.F("Columns from the first to the last: {0}:{1}-{2}", at.Line, to, from));
                return;
            }

            // (the last column: the end of the character there, so up to where the column after it starts)
            if (from > LastColumn(line) || LineWords.IndexOfColumn(line, from) is not { } start)
            {
                Error(NoColumn(at.Line, line, from, false));
                return;
            }

            if (to > LastColumn(line) || LineWords.IndexOfColumn(line, to + 1) is not { } end)
            {
                Error(NoColumn(at.Line, line, to, false));
                return;
            }

            SetSelection(at.Item, at.File, at.Lines, at.Line, start, end - start);
            return;
        }

        if (PlacePattern().Match(words[0]) is { Success: true } place && words.Count == 2 && CountPattern().Match(words[1]) is
            { Success: true, Groups: [_, _, { Length: 0 }] } count)
        {
            if (LineOf(place.Groups[1].Value) is not { } at) return;
            var line = at.Lines[at.Line - 1];
            var column = int.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture);
            if (column > LastColumn(line) || LineWords.IndexOfColumn(line, column) is not { } start)
            {
                Error(NoColumn(at.Line, line, column, false));
                return;
            }

            var end = Stepped(line, start, StepPattern().Match("+" + count.Value));
            if (end <= start)
            {
                Error(usage);
                return;
            }

            SetSelection(at.Item, at.File, at.Lines, at.Line, start, end - start);
            return;
        }

        // ("select 12", "select ." the line; "select 12 #3-5" words of it)
        if (words.Count <= 2 && (words[0] == "." || words[0].TrimStart('+').All(char.IsAsciiDigit)) && words[0].TrimStart('+').Length > 0)
        {
            if (LineOf(words[0] == "." ? "." : words[0].TrimStart('+')) is not { } at) return;
            var line = at.Lines[at.Line - 1];
            if (words.Count == 1)
            {
                if (line.Length == 0)
                {
                    Error(Lang.F("Line {0} is empty: nothing to select", at.Line));
                    return;
                }

                SetSelection(at.Item, at.File, at.Lines, at.Line, 0, line.Length);
                return;
            }

            if (!WordNumbers(words[1], out var firstWord, out var lastWord, out _))
            {
                Error(Lang.F("Not words: {0} (as 9, or 5-7)", words[1]));
                return;
            }

            var found = LineWords.Find(line);
            if (lastWord > found.Count)
            {
                Error(Lang.F("Line {0} has {1} words", at.Line, found.Count));
                return;
            }

            var start = found[firstWord - 1].Start;
            SetSelection(at.Item, at.File, at.Lines, at.Line, start, found[lastWord - 1].Start + found[lastWord - 1].Length - start);
            return;
        }

        Error(usage);
    }

    // "select grow|shrink [start|end] 3|2w": the end (or the start) of the selection moved out or in, by characters or
    // words; the selection is never empty, and a line ends it
    private void GrowOrShrink(bool grow, List<string> words)
    {
        var atStart = words.Count == 2 && words[0].Equals("start", StringComparison.OrdinalIgnoreCase);
        if (words.Count == 2 && !atStart && !words[0].Equals("end", StringComparison.OrdinalIgnoreCase)) words = [];
        if (words.Count is < 1 or > 2 || CountPattern().Match(words[^1]) is not { Success: true } count)
        {
            Error(Lang.T("Give how much: select grow 3, select shrink 2w, select grow start 1w"));
            return;
        }

        if (CurrentSelection(false) is not { } now) return;
        var line = now.Lines[now.Number - 1];
        var (start, end) = (now.Selection.Start, now.Selection.Start + now.Selection.Length);
        // (a step out is forward at the end and back at the start; a step in the other way)
        var forward = grow != atStart;
        var moved = Stepped(line, atStart ? start : end, StepPattern().Match((forward ? "+" : "-") + count.Value), !grow);
        if (atStart) start = moved;
        else end = moved;
        if (end <= start)
        {
            Error(Lang.T("The selection would be empty: shrink it less, or select none"));
            return;
        }

        if (end - start == now.Selection.Length && start == now.Selection.Start)
        {
            Line(atStart ? Lang.T("Nothing changed: the selection starts at the start of the line")
                : Lang.T("Nothing changed: the selection ends at the end of the line"));
            return;
        }

        SetSelection(now.Item, now.File, now.Lines, now.Number, start, end - start);
    }

    // "selection": the line with the selection marked; "selection cut|copy|paste|delete|upper|lower", "selection put text"
    // (paste and put at the cursor when nothing is selected)
    private void SelectionCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentSelection(false) is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.Number);
            return;
        }

        var action = words[0].ToLowerInvariant();
        if (action is not ("cut" or "copy" or "paste" or "put" or "delete" or "upper" or "lower"))
        {
            Error(Lang.F("Not taken: {0} (cut, copy, paste, put, delete, upper or lower)", words[0]));
            return;
        }

        string text;
        if (action == "put")
        {
            text = AfterWords(argument, 1).Trim();
            text = Unquoted(text) ?? text;
            if (text.Length == 0)
            {
                Error(Lang.T("Give the text: selection put new text (~! new text)"));
                return;
            }
        }
        else if (words.Count > 1)
        {
            Error(Lang.F("Nothing goes after {0}: selection {0}", action));
            return;
        }
        else text = string.Empty;

        if (action == "paste")
        {
            if (ShellRegisters.Clip is not { Length: > 0 } clip)
            {
                Error(Lang.T("Nothing copied yet: clip copies a text for $clip"));
                return;
            }

            if (clip.Contains('\n'))
            {
                Error(Lang.T("$clip has several lines: paste puts in a part of one line"));
                return;
            }

            text = clip;
        }

        // (paste and put: in place of the selection, or at the cursor when nothing is selected)
        if (action is "paste" or "put" && _selection is null)
        {
            if (CurrentCursor(true) is not { } at) return;
            Replaced(at.Item, at.File, at.Lines, at.Number, at.Index, 0, text, action);
            return;
        }

        if (CurrentSelection(action != "copy") is not { } now) return;
        var selected = now.Selection.Text;
        switch (action)
        {
            case "copy":
                CopyClip("selection", selected, selected);
                return;
            case "cut":
                if (!CopyClip("selection", selected, selected)) return;
                break;
            case "upper":
            case "lower":
                text = action == "upper" ? selected.ToUpperInvariant() : selected.ToLowerInvariant();
                if (text == selected)
                {
                    Line(action == "upper" ? Lang.T("Nothing changed: no lowercase letters in the lines")
                        : Lang.T("Nothing changed: no uppercase letters in the lines"));
                    return;
                }

                break;
        }

        Replaced(now.Item, now.File, now.Lines, now.Number, now.Selection.Start, now.Selection.Length, text, action);
    }

    // A part of a line given another text (none: taken out), written as the commands write (undo takes it back), and the
    // line shown: the text put in stays selected after upper and lower, and the cursor goes after it after the others
    private void Replaced(Item item, TextFile file, List<string> lines, int number, int start, int length, string text, string action)
    {
        var line = lines[number - 1];
        var changed = line[..start] + text + line[(start + length)..];
        lines[number - 1] = changed;
        // (the path, what was done and the line, never the text)
        if (!SavedEdit(file, JoinedAs(file, lines), "Edit selection (" + action + ")", item.Path + ":" + number)) return;

        LastList = [new(item.Path, false, (number, 1))];
        if (action is "upper" or "lower")
        {
            Selected(item.Path, number, changed, start, text.Length);
        }
        else
        {
            _selection = null;
            _cursor = (Path.GetFullPath(item.Path), number, start + text.Length, LineWords.ColumnOf(changed, start + text.Length));
        }

        ShowMarked(item.Path, JoinedAs(file, lines), lines, number);
        Line(Lang.F("{0}: line {1} changed", item.Path, number));
    }

    // The cursor put at a place, and the line shown with it
    private void SetCursor(Item item, TextFile file, List<string> lines, int number, int index)
    {
        _cursor = (Path.GetFullPath(item.Path), number, index, LineWords.ColumnOf(lines[number - 1], index));
        ShowMarked(item.Path, file.Text, lines, number);
    }

    // A part of a line selected (and the cursor at the start of it), and the line shown with it
    private void SetSelection(Item item, TextFile file, List<string> lines, int number, int start, int length)
    {
        Selected(item.Path, number, lines[number - 1], start, length);
        ShowMarked(item.Path, file.Text, lines, number);
    }

    private void Selected(string path, int number, string line, int start, int length)
    {
        var full = Path.GetFullPath(path);
        _selection = (full, number, start, length, line.Substring(start, length), LineWords.ColumnOf(line, start),
            LineWords.ColumnOf(line, start + length) - 1);
        _cursor = (full, number, start, LineWords.ColumnOf(line, start));
    }

    // A line shown as print shows it, with the cursor or the selection marked (see Marked)
    private void ShowMarked(string path, string text, List<string> lines, int number) => PrintNumbered(path, text, lines, [number]);

    // The selection, checked against its file: the text selected is still there. Null (and told) when there is none, or
    // it is let go: its file is gone, or the text has changed. "editable": the file is to be changed
    private (Item Item, TextFile File, List<string> Lines, int Number,
        (string Path, int Line, int Start, int Length, string Text, int From, int To) Selection)? CurrentSelection(bool editable)
    {
        if (_selection is not { } selection)
        {
            Error(Lang.T("Nothing selected: select 12:9-20, or select /text"));
            return null;
        }

        if (!FileOperations.IsFileThere(selection.Path))
        {
            _selection = null;
            Error(Lang.F("{0} is not there: the selection is let go", selection.Path));
            return null;
        }

        if (FileOf(selection.Path, editable) is not { } file) return null;
        var lines = LinesOfText(file.File.Text);
        if (selection.Line > lines.Count || selection.Start + selection.Length > lines[selection.Line - 1].Length ||
            lines[selection.Line - 1].Substring(selection.Start, selection.Length) != selection.Text)
        {
            _selection = null;
            Error(Lang.F("The selection in {0} has changed: select it again", selection.Path));
            return null;
        }

        return (file.Item, file.File, lines, selection.Line, selection);
    }

    // The cursor, checked against its file: the line is there, and long enough. Null (and told) when it is not
    private (Item Item, TextFile File, List<string> Lines, int Number, int Index)? CurrentCursor(bool editable = false)
    {
        if (_cursor is not { } cursor)
        {
            Error(Lang.T("No cursor yet: cursor 12:9 puts it at column 9 of line 12 of $file"));
            return null;
        }

        if (!FileOperations.IsFileThere(cursor.Path))
        {
            _cursor = null;
            Error(Lang.F("{0} is not there: the cursor is let go", cursor.Path));
            return null;
        }

        if (FileOf(cursor.Path, editable) is not { } file) return null;
        var lines = LinesOfText(file.File.Text);
        if (cursor.Line > lines.Count || cursor.Index > lines[cursor.Line - 1].Length)
        {
            _cursor = null;
            Error(Lang.F("The line of the cursor in {0} has changed: put the cursor again", cursor.Path));
            return null;
        }

        return (file.Item, file.File, lines, cursor.Line, cursor.Index);
    }

    // A file of the cursor or the selection, read (or to be changed: editable), with its lines
    private (Item Item, TextFile File)? FileOf(string path, bool editable)
    {
        if (editable) return EditableFile(path);
        return Existing(path) is { } item && ReadableFile(item) is { } read ? (item, read) : null;
    }

    // $file and its lines (null, and told: no file yet)
    private (Item Item, TextFile File, List<string> Lines)? FileLines()
    {
        if (_file is null)
        {
            Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            return null;
        }

        return FileOf(_file, false) is { } file ? (file.Item, file.File, LinesOfText(file.File.Text)) : null;
    }

    // A line of $file ("12", "+12", ".": $line), with the file and its lines (null, and told: none)
    private (Item Item, TextFile File, List<string> Lines, int Line)? LineOf(string lineWord)
    {
        if (_file is null)
        {
            Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            return null;
        }

        if (lineWord == ".")
        {
            if (FileLine is not { } here || here < 1)
            {
                Error(Lang.F("{0} has no line yet: line 3 sets one", Buffers.Shown(Path.GetFileName(_file))));
                return null;
            }

            lineWord = here.ToString(CultureInfo.InvariantCulture);
        }

        return LineOf(_file, lineWord.TrimStart('+'), Lang.T("Give a line and a column: 12:9"), true);
    }

    // The text after "/" ("/storm", "/ the storm", in quotes as it is); null (and told) for none
    private string? TextAfterSlash(string argument)
    {
        var typed = argument.Trim()[1..].Trim();
        var text = Unquoted(typed) ?? typed;
        if (text.Length > 0) return text;
        Error(Lang.T("Give a text: select /storm selects the next storm"));
        return null;
    }

    // The next place a text is in the lines, from a line and an index in it (letter case alike), on to the end, then from
    // the top; null for none
    private static (int Line, int Index, int Length)? FoundAfter(List<string> lines, (int Line, int Index) from, string text)
    {
        if (lines.Count == 0) return null;
        var first = Math.Clamp(from.Line, 1, lines.Count);
        for (var i = 0; i <= lines.Count; i++)
        {
            var number = (first - 1 + i) % lines.Count + 1;
            var line = lines[number - 1];
            var start = i == 0 ? Math.Min(from.Index, line.Length) : 0;
            var end = i == lines.Count ? Math.Min(from.Index, line.Length) : line.Length;
            if (end - start < text.Length) continue;
            var index = line.IndexOf(text, start, end - start, StringComparison.OrdinalIgnoreCase);
            if (index >= 0) return (number, index, text.Length);
        }

        return null;
    }

    // A place in a line moved by a step: "+3", "-3" characters (a character as it is seen: an emoji, a letter with an
    // accent), "+2w" and "-2w" words: forward to the end of a word, back to the start of one. "inward" (a selection made
    // smaller): back at the end, a word and the blanks before it; forward at the start, a word and the blanks after it.
    // The start and the end of the line stop it
    private static int Stepped(string line, int index, Match step, bool inward = false)
    {
        var forward = step.Groups[1].Value == "+";
        var count = int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture);
        if (step.Groups[3].Length == 0)
        {
            List<int> edges = [.. StringInfo.ParseCombiningCharacters(line), line.Length];
            var at = edges.FindIndex(edge => edge >= index);
            if (at < 0) at = edges.Count - 1;
            return edges[Math.Clamp(forward ? at + count : at - count, 0, edges.Count - 1)];
        }

        var words = LineWords.Find(line);
        for (var i = 0; i < count; i++)
        {
            if (forward)
            {
                // (to the end of the next word, or of the word the place is in; inward: past it and the blanks after it)
                if (words.FirstOrDefault(word => word.Start + word.Length > index) is not { Length: > 0 } next) break;
                index = next.Start + next.Length;
                if (inward) while (index < line.Length && char.IsWhiteSpace(line[index])) index++;
            }
            else
            {
                // (to the start of the word before, or of the word the place is in; inward: and the blanks before it)
                if (words.LastOrDefault(word => word.Start < index) is not { Length: > 0 } before) break;
                index = before.Start;
                if (inward) while (index > 0 && char.IsWhiteSpace(line[index - 1])) index--;
            }
        }

        return index;
    }

    // The last column of a line, where its last character starts (0: an empty line)
    private static int LastColumn(string line) => line.Length == 0 ? 0 : LineWords.ColumnOf(line, StringInfo.ParseCombiningCharacters(line)[^1]);

    // A column not in a line: told with the columns it has ("cursor": also the one after the last character)
    private static string NoColumn(int number, string line, int column, bool cursor)
    {
        var last = cursor ? LineWords.ColumnOf(line, line.Length) : LastColumn(line);
        return last == 0
            ? Lang.F("Line {0} is empty: nothing to select", number)
            : Lang.F("No column {0} in line {1}: it has columns 1 to {2}", column, number, last);
    }

    // The part of a line print marks: the selection, or else the cursor (a length of 0); null for none in the line. Only
    // as it is: a selection whose text has changed is not marked
    private (int Start, int Length)? Marked(string path, int number, string line)
    {
        if (_selection is { } selection && selection.Line == number && FileOperations.SamePath(selection.Path, path) &&
            selection.Start + selection.Length <= line.Length && line.Substring(selection.Start, selection.Length) == selection.Text)
        {
            return (selection.Start, selection.Length);
        }

        if (_cursor is { } cursor && cursor.Line == number && FileOperations.SamePath(cursor.Path, path) && cursor.Index <= line.Length)
        {
            return (cursor.Index, 0);
        }

        return null;
    }

    // The line of "^" print writes under a line with the selection (under each character of it) or the cursor (one, also
    // past the end of the line), after a margin as wide as that of the numbers. Null when the line is wider than the
    // window, which breaks it: the colors alone show the selection there
    private StyledLine? MarkerLine(string line, int margin, (int Start, int Length) marked)
    {
        if (WindowColumns(0) is > 0 and var columns && margin + TextMetrics.WidthOf(TabsShown(line)) + (marked.Length == 0 ? 1 : 0) > columns)
        {
            return null;
        }

        var before = TextMetrics.WidthOf(TabsShown(line[..marked.Start]));
        var width = marked.Length == 0 ? 1 : Math.Max(1, TextMetrics.WidthOf(TabsShown(line[..(marked.Start + marked.Length)])) - before);
        var carets = new string('^', width);
        return StyledLine.Of(new string(' ', margin + before), carets, carets, [.. Enumerable.Repeat(SyntaxStyle.Match, carets.Length)],
            Shell.TabSpaces);
    }

    // The margin print puts before a line, as PeekLine makes it: the numbers as wide as the widest, or two blanks in a window
    // too narrow for them
    private int NumberMargin(int width)
    {
        var margin = width + 4;
        return WindowSize?.Invoke() is { Width: > 0 } size && size.Width < margin + 2 ? 2 : margin;
    }

    // The cursor and the selection follow their file when it is renamed or moved (or the directory it is in)
    private void FollowSelection(string from, string to)
    {
        if (_cursor is { } cursor && FileOperations.FollowedPath(cursor.Path, from, to) is { } cursorPath) _cursor = cursor with { Path = cursorPath };
        if (_selection is { } selection && FileOperations.FollowedPath(selection.Path, from, to) is { } selectionPath)
        {
            _selection = selection with { Path = selectionPath };
        }
    }

    // A file deleted: the cursor and the selection in it are let go
    private void ForgetSelectionOf(string path)
    {
        if (_cursor is { } cursor && FileOperations.SamePath(cursor.Path, path)) _cursor = null;
        if (_selection is { } selection && FileOperations.SamePath(selection.Path, path)) _selection = null;
    }
}
