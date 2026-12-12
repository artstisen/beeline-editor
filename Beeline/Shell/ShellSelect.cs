using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The cursor and the selection, to work inside lines the insert and print way. "cursor 12:9" puts the cursor at column 9
/// of line 12 of $file (columns as words counts them, a wide character two), "select 12:9-20" selects columns 9 to 20,
/// "select 12:9-14:3" from column 9 of line 12 to column 3 of line 14, and "select 12-14" lines 12 to 14.
/// "selection cut|copy|paste|put text|delete|upper|lower" works on the selection (paste and put at the cursor when nothing
/// is selected). "select grow" and "select shrink" make the selection larger or smaller, at the end or the start, by
/// characters, words or lines, and "select to end|start" takes it to the end or the start of the line (from the cursor
/// when nothing is selected). Both belong to the file they were set in, while Beeline runs. The selection keeps the text
/// selected, and is let go when that text has changed. print shows them: in the window the selection in reverse colors,
/// and a line of "^" under each line of it; peek shows the colors ($cursor, $selection, $selected)
/// </summary>
internal sealed partial class ShellSession
{
    // A place in a file: a line (from 1) and the index of a char in it (the length of the line: the end of it)
    private readonly record struct Place(int Line, int Index);

    // The cursor: the file, the place, and the column there, as words counts them
    private (string Path, Place At, int Column)? _cursor;

    // The selection: the file, where it starts and where it ends (the end not in it), the text selected (lines joined
    // with "\n"), and the first and the last column of it (the last 0: the line break before the end line)
    private (string Path, Place Start, Place End, string Text, int From, int To)? _selection;

    // "12:9", "+12:9", ".:9" (the line of $line): a line and a column
    [GeneratedRegex(@"^\+?(\d{1,9}|\.):(\d{1,9})$")]
    private static partial Regex PlacePattern();

    // "12:9-20": a line, and the first and last column of a part of it; "12:9-14:3": from a place to a place
    [GeneratedRegex(@"^\+?(\d{1,9}|\.):(\d{1,9})-(?:(\d{1,9}):)?(\d{1,9})$")]
    private static partial Regex SpanPattern();

    // "12-14": lines
    [GeneratedRegex(@"^\+?(\d{1,9})-(\d{1,9})$")]
    private static partial Regex LinesPattern();

    // "+3", "-2w", "+1l": how many chars, words or lines, forward or back
    [GeneratedRegex(@"^([+-])(\d{1,9})([wl]?)$", RegexOptions.IgnoreCase)]
    private static partial Regex StepPattern();

    // "+= 3", "-=2": how many columns on, or back, on the line
    [GeneratedRegex(@"^([+-])=\s*(\d{1,9})$")]
    private static partial Regex ColumnStepPattern();

    // "3", "2w", "1l": how many chars, words or lines
    [GeneratedRegex(@"^(\d{1,9})([wl]?)$", RegexOptions.IgnoreCase)]
    private static partial Regex CountPattern();

    // $cursor: "12:9"; $selection: "12:9-20", or "12:9-14:3" over lines; $selected: the text selected (null: none)
    private string? CursorValue() => _cursor is { } cursor ? Number(cursor.At.Line) + ":" + Number(cursor.Column) : null;

    private string? SelectionValue() => _selection is { } selection
        ? Number(selection.Start.Line) + ":" + Number(selection.From) + "-" +
          (selection.End.Line == selection.Start.Line ? string.Empty : Number(selection.End.Line) + ":") + Number(selection.To)
        : null;

    private string? SelectedValue() => _selection?.Text;

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    // "cursor": the line with the cursor marked; "cursor 12:9", "cursor .:9", "cursor start|end" (or ^ and $), "cursor /text"
    // (the next text after the cursor), "cursor +3", "cursor -2w", "cursor +1l" (characters, words or lines, on over the
    // lines), "cursor += 3", "cursor -= 2" (columns, on the line the cursor is in)
    private void CursorCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentCursor() is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.At.Line, shown.At.Line);
            return;
        }

        var usage = Lang.T("Give a place: cursor 12:9 (line 12, column 9), cursor end, cursor /text, cursor +3");
        // ("cursor += 3", "cursor -=2": columns on the line the cursor is in)
        if (ColumnStepPattern().Match(argument.Trim()) is { Success: true } columnStep)
        {
            if (CurrentCursor() is not { } now) return;
            var line = now.Lines[now.At.Line - 1];
            var columns = int.Parse(columnStep.Groups[2].Value, CultureInfo.InvariantCulture);
            var column = Math.Clamp(LineWords.ColumnOf(line, now.At.Index) + (columnStep.Groups[1].Value == "+" ? columns : -columns), 1,
                LineWords.ColumnOf(line, line.Length));
            // (a column in the middle of a wide character: the start of it)
            while (column > 1 && LineWords.IndexOfColumn(line, column) is null) column--;
            SetCursor(now.Item, now.File, now.Lines, now.At with { Index = LineWords.IndexOfColumn(line, column) ?? 0 });
            return;
        }

        var word = words[0];
        if (word.StartsWith('/'))
        {
            if (TextAfterSlash(argument) is not { } text) return;
            if (FileLines() is not { } file) return;
            var from = _cursor is { } c && FileOperations.SamePath(c.Path, file.Item.Path) ? c.At with { Index = c.At.Index + 1 }
                : new Place(FileLine ?? 1, 0);
            if (FoundAfter(file.Lines, from, text) is not { } found)
            {
                Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
                return;
            }

            SetCursor(file.Item, file.File, file.Lines, found.Start);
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

            SetCursor(at.Item, at.File, at.Lines, new Place(at.Line, index));
            return;
        }

        // ("cursor ^" and "cursor $": the start and the end of the line, as ~^ and ~$ take the selection there)
        if (word.ToLowerInvariant() is "start" or "end" or "^" or "$" || StepPattern().IsMatch(word))
        {
            if (CurrentCursor() is not { } now) return;
            var to = word.ToLowerInvariant() switch
            {
                "start" or "^" => now.At with { Index = 0 },
                "end" or "$" => now.At with { Index = now.Lines[now.At.Line - 1].Length },
                _ => Stepped(now.Lines, now.At, StepPattern().Match(word))
            };
            SetCursor(now.Item, now.File, now.Lines, to);
            return;
        }

        Error(usage);
    }

    // "select": the lines with the selection marked; "select 12:9-20" (columns 9 to 20 of line 12), "select 12:9-14:3"
    // (from a place to a place), "select 12:9 5" (5 characters from column 9), "select 12-14" (lines), "select /text" (the
    // next text, after the selection or from the cursor), "select word" (the word at the cursor), "select 12" (a line),
    // "select 12 #3-5" (words of it, as words numbers them), "select grow|shrink [start|end] 3|2w|1l", "select to
    // end|start", "select none"
    private void SelectCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentSelection(false) is { } shown) ShowSelected(shown.Item.Path, shown.File.Text, shown.Lines);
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

        if (first == "to")
        {
            if (words.Count != 2 || words[1].ToLowerInvariant() is not ("end" or "start"))
            {
                Error(Lang.T("Give where to: select to end, select to start (of the line)"));
                return;
            }

            ToLineEdge(words[1].Equals("start", StringComparison.OrdinalIgnoreCase));
            return;
        }

        if (words[0].StartsWith('/'))
        {
            if (TextAfterSlash(argument) is not { } text) return;
            if (FileLines() is not { } file) return;
            var from = _selection is { } s && FileOperations.SamePath(s.Path, file.Item.Path) ? s.End
                : _cursor is { } c && FileOperations.SamePath(c.Path, file.Item.Path) ? c.At
                : new Place(FileLine ?? 1, 0);
            if (FoundAfter(file.Lines, from, text) is not { } found)
            {
                Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
                return;
            }

            SetSelection(file.Item, file.File, file.Lines, found.Start, found.End);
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
            var line = at.Lines[at.At.Line - 1];
            // (the word the cursor is in, or the one it is at the start of)
            if (LineWords.Find(line).FirstOrDefault(w => at.At.Index >= w.Start && at.At.Index < w.Start + w.Length) is not { Length: > 0 } word)
            {
                Error(Lang.T("No word at the cursor: cursor 12:9 puts it on one"));
                return;
            }

            SetSelection(at.Item, at.File, at.Lines, at.At with { Index = word.Start }, at.At with { Index = word.Start + word.Length });
            return;
        }

        if (SpanPattern().Match(words[0]) is { Success: true } span && words.Count == 1)
        {
            SelectSpan(span);
            return;
        }

        if (LinesPattern().Match(words[0]) is { Success: true } range && words.Count == 1)
        {
            if (LineOf(range.Groups[2].Value) is not { } last) return;
            var from = int.Parse(range.Groups[1].Value, CultureInfo.InvariantCulture);
            if (from < 1 || from > last.Line)
            {
                Error(Lang.F("Lines from the first to the last: {0}-{1}", Math.Min(from, last.Line), Math.Max(from, last.Line)));
                return;
            }

            SetSelection(last.Item, last.File, last.Lines, new Place(from, 0), new Place(last.Line, last.Lines[last.Line - 1].Length));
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

            var from = new Place(at.Line, start);
            SetSelection(at.Item, at.File, at.Lines, from, Stepped(at.Lines, from, StepPattern().Match("+" + count.Value)));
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

                SetSelection(at.Item, at.File, at.Lines, new Place(at.Line, 0), new Place(at.Line, line.Length));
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

            SetSelection(at.Item, at.File, at.Lines, new Place(at.Line, found[firstWord - 1].Start),
                new Place(at.Line, found[lastWord - 1].Start + found[lastWord - 1].Length));
            return;
        }

        Error(usage);
    }

    // "select 12:9-20" and "select 12:9-14:3": from the first column to the last, which ends where the column after it
    // starts. A last column of 0 is the line break before that line (as $selection shows a selection that ends there)
    private void SelectSpan(Match span)
    {
        if (LineOf(span.Groups[1].Value) is not { } at) return;
        var endLine = span.Groups[3].Success ? int.Parse(span.Groups[3].Value, CultureInfo.InvariantCulture) : at.Line;
        var from = int.Parse(span.Groups[2].Value, CultureInfo.InvariantCulture);
        var to = int.Parse(span.Groups[4].Value, CultureInfo.InvariantCulture);
        if (endLine < at.Line || (endLine == at.Line && to < from))
        {
            Error(endLine == at.Line ? Lang.F("Columns from the first to the last: {0}:{1}-{2}", at.Line, to, from)
                : Lang.F("Lines from the first to the last: {0}-{1}", endLine, at.Line));
            return;
        }

        if (endLine > at.Lines.Count)
        {
            Error(HasLines(at.Item.Path, at.Lines.Count));
            return;
        }

        var line = at.Lines[at.Line - 1];
        if (from > LastColumn(line) + (endLine > at.Line ? 1 : 0) || LineWords.IndexOfColumn(line, from) is not { } start)
        {
            Error(NoColumn(at.Line, line, from, endLine > at.Line));
            return;
        }

        var last = at.Lines[endLine - 1];
        int? end = to == 0 && endLine > at.Line ? 0 : to > LastColumn(last) ? null : LineWords.IndexOfColumn(last, to + 1);
        if (end is null)
        {
            Error(NoColumn(endLine, last, to, false));
            return;
        }

        var startPlace = new Place(at.Line, start);
        var endPlace = new Place(endLine, end.Value);
        if (Compare(endPlace, startPlace) <= 0)
        {
            Error(Lang.T("The selection would be empty: shrink it less, or select none"));
            return;
        }

        SetSelection(at.Item, at.File, at.Lines, startPlace, endPlace);
    }

    // "select grow|shrink [start|end] 3|2w|1l": the end (or the start) of the selection moved out or in, by characters,
    // words or lines; the selection is never empty, and the file ends it. Growing with nothing selected starts at the
    // cursor
    private void GrowOrShrink(bool grow, List<string> words)
    {
        var atStart = words.Count == 2 && words[0].Equals("start", StringComparison.OrdinalIgnoreCase);
        if (words.Count == 2 && !atStart && !words[0].Equals("end", StringComparison.OrdinalIgnoreCase)) words = [];
        if (words.Count is < 1 or > 2 || CountPattern().Match(words[^1]) is not { Success: true } count)
        {
            Error(Lang.T("Give how much: select grow 3, select shrink 2w, select grow start 1w"));
            return;
        }

        if (Edges(grow) is not { } now) return;
        var (start, end) = (now.Start, now.End);
        // (a step out is forward at the end and back at the start; a step in the other way)
        var forward = grow != atStart;
        var moved = Stepped(now.Lines, atStart ? start : end, StepPattern().Match((forward ? "+" : "-") + count.Value), !grow, atStart);
        if (atStart) start = moved;
        else end = moved;
        ChangeSelection(now, start, end, atStart);
    }

    // "select to end", "select to start": the end of the selection to the end of its line, or the start to the start of
    // the line (from the cursor when nothing is selected)
    private void ToLineEdge(bool atStart)
    {
        if (Edges(true) is not { } now) return;
        var start = atStart ? now.Start with { Index = 0 } : now.Start;
        var end = atStart ? now.End : now.End with { Index = now.Lines[now.End.Line - 1].Length };
        ChangeSelection(now, start, end, atStart);
    }

    // The selection, or, when nothing is selected and it is to grow, an empty one at the cursor; null (and told): none
    private (Item Item, TextFile File, List<string> Lines, Place Start, Place End, bool Empty)? Edges(bool grow)
    {
        if (_selection is null && grow && _cursor is not null)
        {
            if (CurrentCursor() is not { } at) return null;
            return (at.Item, at.File, at.Lines, at.At, at.At, true);
        }

        if (CurrentSelection(false) is not { } now) return null;
        return (now.Item, now.File, now.Lines, now.Selection.Start, now.Selection.End, false);
    }

    // The selection made the new size, when it is not empty and has changed (told when not)
    private void ChangeSelection((Item Item, TextFile File, List<string> Lines, Place Start, Place End, bool Empty) now, Place start,
        Place end, bool atStart)
    {
        if (Compare(end, start) <= 0)
        {
            Error(Lang.T("The selection would be empty: shrink it less, or select none"));
            return;
        }

        if (!now.Empty && start == now.Start && end == now.End)
        {
            Line(atStart ? Lang.T("Nothing changed: the selection starts at the start of the line")
                : Lang.T("Nothing changed: the selection ends at the end of the line"));
            return;
        }

        SetSelection(now.Item, now.File, now.Lines, start, end);
    }

    // "selection": the lines with the selection marked; "selection cut|copy|paste|delete|upper|lower", "selection put text"
    // (paste and put at the cursor when nothing is selected)
    private void SelectionCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentSelection(false) is { } shown) ShowSelected(shown.Item.Path, shown.File.Text, shown.Lines);
            return;
        }

        var action = words[0].ToLowerInvariant();
        if (action is not ("cut" or "copy" or "paste" or "put" or "delete" or "upper" or "lower" or "title" or "clear"))
        {
            Error(Lang.F("Not taken: {0} (cut, copy, paste, put, delete, upper, lower, title or clear)", words[0]));
            return;
        }

        // ("selection clear", ~c: nothing selected, as select none; the text as it is, and the cursor at the start of it)
        if (action == "clear")
        {
            if (words.Count > 1)
            {
                Error(Lang.F("Nothing goes after {0}: selection {0}", action));
                return;
            }

            _selection = null;
            Line(Lang.T("Nothing selected"));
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

            // (lines of $clip become lines of the file)
            text = clip.ReplaceLineEndings("\n");
        }

        // (paste and put: in place of the selection, or at the cursor when nothing is selected)
        if (action is "paste" or "put" && _selection is null)
        {
            if (CurrentCursor(true) is not { } at) return;
            Replaced(at.Item, at.File, at.Lines, at.At, at.At, text, action);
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
            case "title":
                // (Title Case as lines ... title makes it, line by line: the first letter of each word capital)
                text = action switch
                {
                    "upper" => selected.ToUpperInvariant(),
                    "lower" => selected.ToLowerInvariant(),
                    _ => string.Join("\n", selected.Split('\n').Select(LineWords.TitleLine))
                };
                if (text == selected)
                {
                    Line(action switch
                    {
                        "upper" => Lang.T("Nothing changed: no lowercase letters in the lines"),
                        "lower" => Lang.T("Nothing changed: no uppercase letters in the lines"),
                        _ => Lang.T("Nothing changed: the words start with capitals already")
                    });
                    return;
                }

                break;
        }

        Replaced(now.Item, now.File, now.Lines, now.Selection.Start, now.Selection.End, text, action);
    }

    // The text from a place to a place given another text (none: taken out; lines in it become lines of the file), written
    // as the commands write (undo takes it back), and the lines shown: the text put in stays selected after upper, lower
    // and title, and the cursor goes after it after the others
    private void Replaced(Item item, TextFile file, List<string> lines, Place start, Place end, string text, string action)
    {
        var joined = lines[start.Line - 1][..start.Index] + text + lines[end.Line - 1][end.Index..];
        var parts = joined.Split('\n');
        lines.RemoveRange(start.Line - 1, end.Line - start.Line + 1);
        lines.InsertRange(start.Line - 1, parts);
        // (the path, what was done and the lines, never the text)
        var first = start.Line;
        var last = start.Line + parts.Length - 1;
        var where = item.Path + ":" + Number(first) + (last > first ? "-" + Number(last) : string.Empty);
        if (!SavedEdit(file, JoinedAs(file, lines), "Edit selection (" + action + ")", where)) return;

        LastList = [new(item.Path, false, (first, 1))];
        var breaks = text.Count(c => c == '\n');
        var after = new Place(start.Line + breaks, breaks == 0 ? start.Index + text.Length : text.Length - text.LastIndexOf('\n') - 1);
        if (action is "upper" or "lower" or "title") Selected(item.Path, lines, start, after);
        else
        {
            _selection = null;
            _cursor = (Path.GetFullPath(item.Path), after, LineWords.ColumnOf(lines[after.Line - 1], after.Index));
        }

        ShowMarked(item.Path, JoinedAs(file, lines), lines, first, last);
        Line(last > first ? Lang.F("{0}: lines {1}-{2} changed", item.Path, first, last) : Lang.F("{0}: line {1} changed", item.Path, first));
    }

    // The cursor put at a place (nothing selected then: a selection starts at the cursor), and the line shown with it
    private void SetCursor(Item item, TextFile file, List<string> lines, Place at)
    {
        _selection = null;
        _cursor = (Path.GetFullPath(item.Path), at, LineWords.ColumnOf(lines[at.Line - 1], at.Index));
        ShowMarked(item.Path, file.Text, lines, at.Line, at.Line);
    }

    // The text from a place to a place selected (and the cursor at the start of it), and the lines shown with it
    private void SetSelection(Item item, TextFile file, List<string> lines, Place start, Place end)
    {
        Selected(item.Path, lines, start, end);
        ShowSelected(item.Path, file.Text, lines);
    }

    private void Selected(string path, List<string> lines, Place start, Place end)
    {
        var full = Path.GetFullPath(path);
        _selection = (full, start, end, TextBetween(lines, start, end), LineWords.ColumnOf(lines[start.Line - 1], start.Index),
            LineWords.ColumnOf(lines[end.Line - 1], end.Index) - 1);
        _cursor = (full, start, LineWords.ColumnOf(lines[start.Line - 1], start.Index));
    }

    // The lines of the selection shown, as print shows them
    private void ShowSelected(string path, string text, List<string> lines)
    {
        if (_selection is { } selection) ShowMarked(path, text, lines, selection.Start.Line, selection.End.Line);
    }

    // Lines shown as print shows them, with the cursor or the selection marked (see Marked)
    private void ShowMarked(string path, string text, List<string> lines, int first, int last) =>
        PrintNumbered(path, text, lines, [.. Enumerable.Range(first, last - first + 1)]);

    // The text from a place to a place, the lines joined with "\n"
    private static string TextBetween(List<string> lines, Place start, Place end) => start.Line == end.Line
        ? lines[start.Line - 1][start.Index..end.Index]
        : string.Join("\n", [lines[start.Line - 1][start.Index..], .. lines.GetRange(start.Line, end.Line - start.Line - 1),
            lines[end.Line - 1][..end.Index]]);

    // A place is before another (less than 0), the same (0), or after it
    private static int Compare(Place a, Place b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Index.CompareTo(b.Index);

    // A place is in the lines
    private static bool IsIn(List<string> lines, Place at) => at.Line >= 1 && at.Line <= lines.Count && at.Index <= lines[at.Line - 1].Length;

    // The selection, checked against its file: the text selected is still there. Null (and told) when there is none, or
    // it is let go: its file is gone, or the text has changed. "editable": the file is to be changed
    private (Item Item, TextFile File, List<string> Lines, (string Path, Place Start, Place End, string Text, int From, int To) Selection)?
        CurrentSelection(bool editable)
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
        if (!IsIn(lines, selection.Start) || !IsIn(lines, selection.End) || TextBetween(lines, selection.Start, selection.End) != selection.Text)
        {
            _selection = null;
            Error(Lang.F("The selection in {0} has changed: select it again", selection.Path));
            return null;
        }

        return (file.Item, file.File, lines, selection);
    }

    // The cursor, checked against its file: the line is there, and long enough. Null (and told) when it is not
    private (Item Item, TextFile File, List<string> Lines, Place At)? CurrentCursor(bool editable = false)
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
        if (!IsIn(lines, cursor.At))
        {
            _cursor = null;
            Error(Lang.F("The line of the cursor in {0} has changed: put the cursor again", cursor.Path));
            return null;
        }

        return (file.Item, file.File, lines, cursor.At);
    }

    // A file of the cursor or the selection, read (or to be changed: editable)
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

            lineWord = Number(here);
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

    // The next place a text is in the lines, from a place (letter case alike), on to the end, then from the top; null for
    // none
    private static (Place Start, Place End)? FoundAfter(List<string> lines, Place from, string text)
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
            if (index >= 0) return (new Place(number, index), new Place(number, index + text.Length));
        }

        return null;
    }

    // A place moved by a step: "+3", "-3" characters (a character as it is seen: an emoji, a letter with an accent; the
    // line break between two lines is one), "+2w" and "-2w" words (forward to the end of a word, back to the start of one,
    // on over the lines), "+1l" and "-1l" lines (forward to the end of a line, back to the start of one; "atStart": the
    // start of a selection, which moves to the start of a line both ways, as the end moves to the end). "inward" (a
    // selection made smaller): with a word, the blanks next to it too. The start and the end of the file stop it
    private static Place Stepped(List<string> lines, Place at, Match step, bool inward = false, bool atStart = false)
    {
        var forward = step.Groups[1].Value == "+";
        var count = int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture);
        var unit = step.Groups[3].Value.ToLowerInvariant();
        if (unit == "l")
        {
            var line = Math.Clamp(forward ? at.Line + count : at.Line - count, 1, lines.Count);
            return new Place(line, atStart ? 0 : lines[line - 1].Length);
        }

        for (var i = 0; i < count; i++)
        {
            var next = unit == "w" ? WordStep(lines, at, forward, inward) : CharStep(lines, at, forward);
            if (next == at) break;
            at = next;
        }

        return at;
    }

    // A place one character on or back: the line break between two lines is one character
    private static Place CharStep(List<string> lines, Place at, bool forward)
    {
        var line = lines[at.Line - 1];
        if (forward)
        {
            if (at.Index < line.Length) return at with { Index = at.Index + TextMetrics.ElementLength(line, at.Index) };
            return at.Line < lines.Count ? new Place(at.Line + 1, 0) : at;
        }

        if (at.Index > 0) return at with { Index = at.Index - TextMetrics.PreviousElementLength(line, at.Index) };
        return at.Line > 1 ? new Place(at.Line - 1, lines[at.Line - 2].Length) : at;
    }

    // A place a word on (to the end of the next word, or of the word the place is in) or back (to the start of the word
    // before, or of the word the place is in), over the lines; "inward": and the blanks after it (on) or before it (back)
    private static Place WordStep(List<string> lines, Place at, bool forward, bool inward)
    {
        if (forward)
        {
            for (var number = at.Line; number <= lines.Count; number++)
            {
                var line = lines[number - 1];
                var from = number == at.Line ? at.Index : -1;
                if (LineWords.Find(line).FirstOrDefault(word => word.Start + word.Length > from) is not { Length: > 0 } next) continue;
                var index = next.Start + next.Length;
                if (inward) while (index < line.Length && char.IsWhiteSpace(line[index])) index++;
                return new Place(number, index);
            }

            return at;
        }

        for (var number = at.Line; number >= 1; number--)
        {
            var line = lines[number - 1];
            var before = number == at.Line ? at.Index : line.Length + 1;
            if (LineWords.Find(line).LastOrDefault(word => word.Start < before) is not { Length: > 0 } word) continue;
            var index = word.Start;
            if (inward) while (index > 0 && char.IsWhiteSpace(line[index - 1])) index--;
            return new Place(number, index);
        }

        return at;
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

    // The part of a line print and peek mark: the part of the selection in it, or else the cursor (a length of 0); null
    // for none in the line, and for a line of the selection with nothing of it (an empty line among the lines). Only as it
    // is: a line whose part of the selection has changed is not marked
    private (int Start, int Length)? Marked(string path, int number, string line)
    {
        if (_selection is { } selection && number >= selection.Start.Line && number <= selection.End.Line &&
            FileOperations.SamePath(selection.Path, path))
        {
            var start = number == selection.Start.Line ? selection.Start.Index : 0;
            var end = number == selection.End.Line ? selection.End.Index : line.Length;
            if (end > line.Length || start > end) return null;
            var expected = selection.Text.Split('\n')[number - selection.Start.Line];
            return end > start && line[start..end] == expected ? (start, end - start) : null;
        }

        if (_cursor is { } cursor && cursor.At.Line == number && FileOperations.SamePath(cursor.Path, path) && cursor.At.Index <= line.Length)
        {
            return (cursor.At.Index, 0);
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

    // The styles of a line with the selection, or the character at the cursor, in the style of the selection (reverse
    // colors in the window); the styles as they are for a line without them
    private SyntaxStyle[]? WithSelection(string path, int number, string line, SyntaxStyle[]? styles)
    {
        if (Marked(path, number, line) is not { } part || part.Start >= line.Length) return styles;
        var length = part.Length > 0 ? part.Length : TextMetrics.ElementLength(line, part.Start);
        return Painted(line, styles, [(part.Start, part.Start + length)], SyntaxStyle.Selected);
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
