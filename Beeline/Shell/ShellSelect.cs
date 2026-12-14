using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The cursor and the selection, to work inside lines the insert and print way. "cursor 12:9" puts the cursor at column 9
/// of line 12 of $file (columns as words counts them, a wide character two), "select 12:9-20" selects columns 9 to 20,
/// "select 12:9-14:3" from column 9 of line 12 to column 3 of line 14, and "select 12-14" lines 12 to 14. "selection
/// cut|copy|paste|put text|delete|upper|lower|title" works on the selection (paste and put at the cursor when nothing is
/// selected), and "selection clear" selects nothing. "select grow" and "select shrink" make the selection larger or
/// smaller, at the end or the start, by characters, words or lines, and "select to end|start" takes it to the end or the
/// start of the line (from the cursor when nothing is selected). Both belong to the file they were set in, while Beeline
/// runs. The selection keeps the text selected, and is let go when that text has changed. print shows them with a line of
/// "^" under each line, and the window in reverse colors, also in peek. $cursor, $selection and $selected hold them
/// </summary>
internal sealed partial class ShellSession
{
    // A place in a file: a line (from 1) and the index of a char in it (the length of the line: the end of it)
    private readonly record struct Place(int Line, int Index) : IComparable<Place>
    {
        public int CompareTo(Place other) => Line != other.Line ? Line.CompareTo(other.Line) : Index.CompareTo(other.Index);
    }

    // The cursor: the file, the place, the text of the line it is in (a line changed since lets the cursor go, as the
    // selection is let go; null for the cursor at the start of a selection, which the selection keeps right), and the
    // column up and down keep ("Column": while the cursor moves up and down; any other cursor is made without it)
    private readonly record struct Cursor(string Path, Place At, string? Line, int? Column = null);

    // A cursor at a place of the lines of a file
    private static Cursor CursorAt(string path, List<string> lines, Place at, int? column = null) =>
        new(Path.GetFullPath(path), at, lines[at.Line - 1], column);

    // The cursor is where it was put: its line is there, with the text it had; the cursor at the start of a selection, while
    // the selection holds, with the text selected
    private bool IsAt(List<string> lines, Cursor cursor) =>
        IsIn(lines, cursor.At) && (cursor.Line is { } line ? lines[cursor.At.Line - 1] == line : SelectionHolds(lines, cursor));

    // The selection the cursor is at the start of is still there, with the text it selected
    private bool SelectionHolds(List<string> lines, Cursor cursor) =>
        _selection is { } selection && FileOperations.SamePath(selection.Path, cursor.Path) && selection.Start == cursor.At &&
        IsIn(lines, selection.Start) && IsIn(lines, selection.End) && TextBetween(lines, selection.Start, selection.End) == selection.Text;

    // Nothing selected: the cursor at the start of the selection keeps the line it is in from then on, as a cursor put
    // there does; a selection that has changed lets that cursor go too
    private void LetSelectionGo(bool changed)
    {
        if (_selection is { } selection && _cursor is { Line: null } cursor && FileOperations.SamePath(selection.Path, cursor.Path))
        {
            _cursor = !changed && LinesNow(cursor.Path) is { } lines && SelectionHolds(lines, cursor) ? cursor with { Line = lines[cursor.At.Line - 1] } : null;
        }

        _selection = null;
    }

    // The selection: the file, where it starts and where it ends (the end not in it), and the text selected (lines joined
    // with "\n", and the parts of it in each line)
    private sealed record Selection(string Path, Place Start, Place End, string Text)
    {
        internal string[] Parts { get; } = Text.Split('\n');
    }

    // The selection, or an empty one at the cursor to grow from, with the file and its lines
    private readonly record struct Edges(Item Item, TextFile File, List<string> Lines, Place Start, Place End, bool Empty);

    private Cursor? _cursor;

    // The text cursor /text or select /text searched for last, for cursor / and select / alone
    private string? _textSearched;

    private Selection? _selection;

    // "12:9", "+12:9", ".:9" (the line of $line): a line and a column
    [GeneratedRegex(@"^\+?([0-9]{1,9}|\.):([0-9]{1,9})$")]
    private static partial Regex PlacePattern();

    // "12:9-20": a line, and the first and last column of a part of it; "12:9-14:3": from a place to a place
    [GeneratedRegex(@"^\+?([0-9]{1,9}|\.):([0-9]{1,9})-(?:([0-9]{1,9}):)?([0-9]{1,9})$")]
    private static partial Regex SpanPattern();

    // "12-14": lines
    [GeneratedRegex(@"^\+?([0-9]{1,9})-([0-9]{1,9})$")]
    private static partial Regex LinesPattern();

    // "+3", "-2w", "+1l": how many chars, words or lines (at least one), forward or back
    [GeneratedRegex(@"^([+-])([1-9][0-9]{0,8})([wWlL]?)$")]
    private static partial Regex StepPattern();

    // "12/text", "./text": a text searched for from a line (cursor 12/text)
    [GeneratedRegex(@"^([0-9]{1,9}|\.)(/.*)$")]
    private static partial Regex LineSearch();

    // "12", ".": a line alone (cursor 12; "cursor +1" is a step)
    [GeneratedRegex(@"^([0-9]{1,9}|\.)$")]
    private static partial Regex LineAlone();

    // "+= 3", "-=2": how many columns on, or back, on the line
    [GeneratedRegex(@"^([+-])=\s*([0-9]{1,9})$")]
    private static partial Regex ColumnStepPattern();

    // "3", "2w", "1l": how many chars, words or lines (at least one)
    [GeneratedRegex(@"^([1-9][0-9]{0,8})([wWlL]?)$")]
    private static partial Regex CountPattern();

    // $cursor: "12:9"; $selection: "12:9-20", or "12:9-14:3" over lines (the last column the last one the selection
    // covers; 0: it ends with the line break before that line); $selected: the text selected. The columns of the lines as
    // they are now; null for none, and for a text another command has changed (as the commands of the selection let it go)
    private string? CursorValue() => _cursor is { } cursor && LinesNow(cursor.Path) is { } lines && IsAt(lines, cursor)
        ? Number(cursor.At.Line) + ":" + Number(LineWords.ColumnOf(lines[cursor.At.Line - 1], cursor.At.Index))
        : null;

    private string? SelectionValue()
    {
        if (SelectionNow() is not ({ } selection, var lines)) return null;
        var (start, end) = (selection.Start, selection.End);
        var to = end.Index == 0 ? 0 : LineWords.ColumnOf(lines[end.Line - 1], end.Index) - 1;
        return Number(start.Line) + ":" + Number(LineWords.ColumnOf(lines[start.Line - 1], start.Index)) + "-" +
               (end.Line == start.Line ? string.Empty : Number(end.Line) + ":") + Number(to);
    }

    private string? SelectedValue() => SelectionNow()?.Selection.Text;

    // The selection, when the text selected is still there in the file, with the lines of the file
    private (Selection Selection, List<string> Lines)? SelectionNow() =>
        _selection is { } selection && LinesNow(selection.Path) is { } lines && IsIn(lines, selection.Start) && IsIn(lines, selection.End) &&
        TextBetween(lines, selection.Start, selection.End) == selection.Text
            ? (selection, lines)
            : null;

    // The lines of a file as they are now, read without telling why they cannot be (null then)
    private static List<string>? LinesNow(string path)
    {
        try
        {
            return FileOperations.IsFileThere(path) ? LinesOfText(TextFile.Load(path).Text) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    // "cursor": the line with the cursor marked; "cursor 12:9", "cursor .:9", "cursor 12 [start|end]", "cursor start|end" (or ^ and $), "cursor /text"
    // (the next text after the cursor), "cursor +3", "cursor -2w", "cursor +1W" (characters, words or words between
    // blanks, on over the lines), "cursor +1l" (lines, at the same column), "cursor += 3", "cursor -= 2" (columns, on the
    // line the cursor is in), "cursor up|down|left|right [n]", "cursor word|back|wordend [-p] [n]"
    private void CursorCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentCursor(orStart: true) is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.At.Line, shown.At.Line);
            return;
        }

        if (ColumnStepPattern().Match(argument.Trim()) is { Success: true } columnStep)
        {
            MoveCursorByColumns(columnStep);
            return;
        }

        if (words[0].StartsWith('/'))
        {
            if (NextText(argument, true) is { } found) SetCursor(found.Item, found.File, found.Lines, found.Start);
            return;
        }

        // ("cursor ?": the place before the cursor with the text searched for last; "cursor ?text" with a text)
        if (words[0].StartsWith('?'))
        {
            if (NextText(argument, true, back: true) is { } found) SetCursor(found.Item, found.File, found.Lines, found.Start);
            return;
        }

        // ("cursor 12/text": the next place with the text from the start of line 12)
        if (LineSearch().Match(argument.Trim()) is { Success: true } lineSearch)
        {
            if (FileLineOf(lineSearch.Groups[1].Value) is { } at && NextText(lineSearch.Groups[2].Value, true, new Place(at.Line, 0)) is { } found)
            {
                SetCursor(found.Item, found.File, found.Lines, found.Start);
            }

            return;
        }

        var word = words[0].ToLowerInvariant();
        if (words.Count == 1 && PlacePattern().Match(word) is { Success: true } place)
        {
            SetCursorAt(place);
            return;
        }

        // ("cursor 12", "cursor 12 end", "cursor . start": at the start or the end of a line)
        if (words.Count <= 2 && LineAlone().IsMatch(word) && (words.Count == 1 || words[1].ToLowerInvariant() is "start" or "end" or "^" or "$"))
        {
            if (FileLineOf(word) is { } at)
            {
                var end = words.Count == 2 && words[1].ToLowerInvariant() is "end" or "$";
                SetCursor(at.Item, at.File, at.Lines, new Place(at.Line, end ? at.Lines[at.Line - 1].Length : 0));
            }

            return;
        }

        // (a step as typed: +2W, words between blanks, is not +2w)
        if (words.Count == 1 && word is "start" or "end" or "^" or "$" or "top" or "middle" or "bottom")
        {
            MoveCursor(word);
            return;
        }

        if (words.Count == 1 && StepPattern().IsMatch(words[0]))
        {
            MoveCursor(words[0]);
            return;
        }

        if (word is "up" or "down" or "left" or "right" or "word" or "back" or "wordend")
        {
            MoveCursorTo(word, [.. words.Skip(1)]);
            return;
        }

        Error(Lang.T("Give a place: cursor 12:9 (line 12, column 9), cursor end, cursor /text, cursor +3, cursor down"));
    }

    // "cursor 12:9": the cursor at a place, also after the last character of the line
    private void SetCursorAt(Match place)
    {
        if (FileLineOf(place.Groups[1].Value) is not { } at) return;
        var line = at.Lines[at.Line - 1];
        var column = int.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture);
        if (StartOfColumn(line, column) is not { } index)
        {
            Error(NoColumn(at.Line, line, column, true));
            return;
        }

        SetCursor(at.Item, at.File, at.Lines, new Place(at.Line, index));
    }

    // "cursor start|end|^|$", "cursor +3", "cursor -2w", "cursor +1W", "cursor +1l": the cursor moved from where it is
    private void MoveCursor(string word)
    {
        if (CurrentCursor(orStart: true) is not { } now) return;
        if (StepPattern().Match(word) is { Groups: [_, var sign, var count, { Value: "l" or "L" }] })
        {
            var (place, column) = UpOrDown(now, sign.Value == "+", int.Parse(count.Value, CultureInfo.InvariantCulture));
            SetCursor(now.Item, now.File, now.Lines, place, column);
            return;
        }

        var line = now.Lines[now.At.Line - 1];
        var to = word switch
        {
            "start" or "^" => now.At with { Index = 0 },
            "end" or "$" => now.At with { Index = line.Length },
            // (the start of the first line, the middle line or the last line of the file)
            "top" => new Place(1, 0),
            "middle" => new Place((now.Lines.Count + 1) / 2, 0),
            "bottom" => new Place(now.Lines.Count, 0),
            _ => Stepped(now.Lines, now.At, StepPattern().Match(word))
        };
        SetCursor(now.Item, now.File, now.Lines, to);
    }

    // "cursor up|down|left|right [n]" (lines, at the same column, or columns on the line), "cursor word|back|wordend [-p]
    // [n]" (to the start of the next word, the start of the word before, the end of the word; -p: words between blanks)
    private void MoveCursorTo(string where, List<string> words)
    {
        if (CountOf("cursor " + where, where, words) is not { } step) return;
        var (count, blanks) = step;
        if (CurrentCursor(orStart: true) is not { } now) return;
        if (where is "up" or "down")
        {
            var (place, column) = UpOrDown(now, where == "down", count);
            SetCursor(now.Item, now.File, now.Lines, place, column);
            return;
        }

        var to = where is "left" or "right"
            ? ColumnsOn(now.Lines[now.At.Line - 1], now.At, where == "right", count)
            : WordMoved(now.Lines, now.At, where, count, blanks);
        SetCursor(now.Item, now.File, now.Lines, to);
    }

    // How many words, lines or columns a command goes ("cursor down 3", "select to word 2 -p": one without a number), and
    // whether a word is all between blanks (-p, with word, back and wordend alone). Null (and told) when it cannot be read
    private (int Count, bool Blanks)? CountOf(string command, string where, List<string> words)
    {
        var blanks = words.Remove("-p") | words.Remove("-P");
        var count = 1;
        if (words.Count > 1 || (words is [var number] && (!number.All(char.IsAsciiDigit) || !int.TryParse(number, CultureInfo.InvariantCulture, out count) || count < 1)))
        {
            Error(Lang.F("Give how many, or nothing for one: {0} 3", command));
            return null;
        }

        if (blanks && where is not ("word" or "back" or "wordend"))
        {
            Error(Lang.T("-p (words between blanks) goes with word, back and wordend"));
            return null;
        }

        return (count, blanks);
    }

    // A place moved by words: "word" to the start of the next word, "wordend" to the end of the word, "back" to the start
    // of the word (or of the word before), so many times ("blanks": all between blanks is a word)
    private static Place WordMoved(List<string> lines, Place at, string where, int count, bool blanks)
    {
        // (the words of each line found once for all the steps)
        var words = new WordsOfLines(lines, blanks);
        return where switch
        {
            "word" => Repeated(at, count, place => WordStart(words, place)),
            "wordend" => Repeated(at, count, place => WordStep(words, place, true, false)),
            _ => Repeated(at, count, place => WordStep(words, place, false, false))
        };
    }

    // The words of the lines of a file, each line read once ("blanks": all between blanks is a word), so many steps over
    // a long line do not read the line again for every word
    private sealed class WordsOfLines(List<string> lines, bool blanks)
    {
        private readonly Dictionary<int, List<(int Start, int Length)>> _found = [];

        internal List<string> Lines => lines;

        internal List<(int Start, int Length)> Of(int number)
        {
            if (!_found.TryGetValue(number, out var words)) _found[number] = words = LineWords.Find(lines[number - 1], blanks);
            return words;
        }
    }

    // The first of the words (in order, so their starts and their ends grow) for which "past" is true, found by halves;
    // the count of the words for none
    private static int FirstWord(List<(int Start, int Length)> words, Func<(int Start, int Length), bool> past)
    {
        var (low, high) = (0, words.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (past(words[middle])) high = middle;
            else low = middle + 1;
        }

        return low;
    }

    // A step taken so many times, or until it moves no more (the start or the end of the file)
    private static Place Repeated(Place at, int count, Func<Place, Place> step)
    {
        for (var i = 0; i < count; i++)
        {
            var next = step(at);
            if (next == at) break;
            at = next;
        }

        return at;
    }

    // The start of the next word after a place, over the lines ("blanks": all between blanks is a word); the place itself
    // when no word comes after it
    private static Place WordStart(WordsOfLines words, Place at)
    {
        for (var number = at.Line; number <= words.Lines.Count; number++)
        {
            var after = number == at.Line ? at.Index : -1;
            var inLine = words.Of(number);
            if (FirstWord(inLine, word => word.Start > after) is var next && next < inLine.Count) return new Place(number, inLine[next].Start);
        }

        return at;
    }

    // The cursor moved by lines (cursor up|down, +1l): the place, at the column the cursor had when it first moved up or
    // down (kept in the cursor), so a short line on the way does not change it, or at the end of a shorter line (the start
    // of a wide character it would fall in the middle of); and that column, for the cursor to keep
    private (Place Place, int Column) UpOrDown((Item Item, TextFile File, List<string> Lines, Place At) now, bool forward, int count)
    {
        var column = _cursor?.Column ?? LineWords.ColumnOf(now.Lines[now.At.Line - 1], now.At.Index);
        // (in long: a count as large as an int does not go round)
        var number = (int)Math.Clamp(forward ? (long)now.At.Line + count : (long)now.At.Line - count, 1, now.Lines.Count);
        return (new Place(number, IndexAtColumn(now.Lines[number - 1], column)), column);
    }

    // "cursor += 3", "cursor -= 2": the cursor moved by columns, on the line it is in, and stopped at its start and end
    private void MoveCursorByColumns(Match step)
    {
        if (CurrentCursor(orStart: true) is not { } now) return;
        var columns = int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture);
        SetCursor(now.Item, now.File, now.Lines, ColumnsOn(now.Lines[now.At.Line - 1], now.At, step.Groups[1].Value == "+", columns));
    }

    // A place moved by columns on the line, stopped at the start and the end of the line
    private static Place ColumnsOn(string line, Place at, bool forward, int columns)
    {
        // (in long: a count as large as an int does not go round; the line stops it anyway)
        var column = (int)Math.Clamp(LineWords.ColumnOf(line, at.Index) + (forward ? (long)columns : -(long)columns), 0, int.MaxValue);
        return at with { Index = IndexAtColumn(line, column, forward) };
    }

    // The place of a column in a line: the end for a column past it, the start for one before it, and for a column in the
    // middle of a wide character the start of it, or ("forward", the cursor moved on) the character after it, so the
    // cursor gets past it
    private static int IndexAtColumn(string line, int column, bool forward = false)
    {
        var end = LineWords.ColumnOf(line, line.Length);
        column = Math.Clamp(column, 1, end);
        while (StartOfColumn(line, column) is null && (forward ? column < end : column > 1)) column += forward ? 1 : -1;
        return StartOfColumn(line, column) ?? 0;
    }

    // Where the character at a column starts, also one of no width there (a zero-width space, a mark of its own), or the
    // end of the line for the column after the last; null for a column past that, or in the middle of a wide character
    private static int? StartOfColumn(string line, int column)
    {
        if (column < 1) return null;
        var cells = 0;
        var i = 0;
        while (cells + 1 < column)
        {
            if (i >= line.Length) return null;
            var length = TextMetrics.ElementLength(line, i);
            cells += TextMetrics.Width(line, i, length);
            i += length;
        }

        return cells + 1 == column ? i : null;
    }

    // "select": the lines with the selection marked; "select 12:9-20", "select 12:9-14:3" (from a place to a place),
    // "select 12:9 5" (5 characters from column 9), "select 12-14" (lines), "select /text" (the next text, after the
    // selection or from the cursor), "select word" (the word at the cursor), "select 12" (a line), "select 12 #3-5" (words
    // of it, as words numbers them), "select grow|shrink [start|end] 3|2w|1l", "select to end|start", "select none"
    private void SelectCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentSelection(false) is { } shown) ShowSelected(shown.Item.Path, shown.File.Text, shown.Lines);
            return;
        }

        var first = words[0].ToLowerInvariant();
        switch (first)
        {
            case "none" when words.Count == 1:
                SelectNothing();
                return;
            case "grow" or "shrink":
                GrowOrShrink(first == "grow", [.. words.Skip(1)]);
                return;
            case "to":
                SelectTo([.. words.Skip(1)], argument.Trim()[2..].Trim());
                return;
            case "word" when words is [_] or [_, "-p" or "-P"]:
                SelectWord(words.Count == 2);
                return;
        }

        if (words[0].StartsWith('/'))
        {
            if (NextText(argument, false) is { } found) SetSelection(found.Item, found.File, found.Lines, found.Start, found.End);
            return;
        }

        if (words.Count == 1 && SpanPattern().Match(words[0]) is { Success: true } span) SelectSpan(span);
        else if (words.Count == 1 && LinesPattern().Match(words[0]) is { Success: true } range) SelectLines(range);
        else if (words.Count == 2 && PlacePattern().Match(words[0]) is { Success: true } place && CountPattern().Match(words[1]) is
        { Success: true } count && count.Groups[2].Length == 0) SelectCount(place, count);
        else if (words.Count <= 2 && words[0].TrimStart('+') is { Length: > 0 } number && (number == "." || number.All(char.IsAsciiDigit)))
            SelectLineOrWords(number, words.Count == 2 ? words[1] : null);
        else Error(Lang.T("Give what to select: select 12:9-20, select /text, select word, select 12 #3-5, select grow 3"));
    }

    // "select none" and "selection clear" (~c): nothing selected; the text as it is, and the cursor at the start of what
    // was selected
    private void SelectNothing()
    {
        // (a selection that has changed: told, and its cursor let go with it)
        if (_selection is { } selection && SelectionNow() is null)
        {
            Line(FileOperations.IsFileThere(selection.Path)
                ? Lang.F("The selection in {0} has changed: select it again", selection.Path)
                : Lang.F("{0} is not there: the selection is let go", selection.Path));
            LetSelectionGo(true);
        }
        else
        {
            LetSelectionGo(false);
        }

        Line(Lang.T("Nothing selected"));
    }

    // "select word": the word the cursor is in, or the one it is at the start of, or else the one that ends at the cursor
    // (after *e or cursor wordend); "select word -p": all between blanks
    private void SelectWord(bool blanks)
    {
        if (CurrentCursor(orStart: true) is not { } at) return;
        var line = at.Lines[at.At.Line - 1];
        // (the word the cursor is in, or else the one that ends at the cursor: after *e or cursor wordend)
        var words = LineWords.Find(line, blanks);
        if ((words.FirstOrDefault(w => at.At.Index >= w.Start && at.At.Index < w.Start + w.Length) is { Length: > 0 } inWord
                ? inWord
                : words.FirstOrDefault(w => at.At.Index == w.Start + w.Length)) is not { Length: > 0 } word)
        {
            Error(Lang.T("No word at the cursor: put the cursor on a word (cursor 12:9, *w)"));
            return;
        }

        SetSelection(at.Item, at.File, at.Lines, at.At with { Index = word.Start }, at.At with { Index = word.Start + word.Length });
    }

    // "select 12-14": the lines, from the start of the first to the end of the last
    private void SelectLines(Match range)
    {
        if (FileLineOf(range.Groups[2].Value) is not { } last) return;
        var from = int.Parse(range.Groups[1].Value, CultureInfo.InvariantCulture);
        if (from < 1 || from > last.Line)
        {
            Error(Lang.F("Lines from the first to the last: {0}-{1}", Math.Min(from, last.Line), Math.Max(from, last.Line)));
            return;
        }

        // (one empty line has nothing to select, as select 12 tells)
        if (from == last.Line && last.Lines[from - 1].Length == 0)
        {
            Error(Lang.F("Line {0} is empty: nothing to select", from));
            return;
        }

        SetSelection(last.Item, last.File, last.Lines, new Place(from, 0), new Place(last.Line, last.Lines[last.Line - 1].Length));
    }

    // "select 12:9 5": so many characters from a column, on over the line breaks
    private void SelectCount(Match place, Match count)
    {
        if (FileLineOf(place.Groups[1].Value) is not { } at) return;
        var line = at.Lines[at.Line - 1];
        var column = int.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture);
        // (the end of the line too: the line break after it is then the first character)
        if (StartOfColumn(line, column) is not { } start)
        {
            Error(NoColumn(at.Line, line, column, true));
            return;
        }

        var from = new Place(at.Line, start);
        var end = Stepped(at.Lines, from, StepPattern().Match("+" + count.Value));
        if (end.CompareTo(from) <= 0)
        {
            Error(Lang.T("Nothing to select: the place is at the end of the file"));
            return;
        }

        SetSelection(at.Item, at.File, at.Lines, from, end);
    }

    // "select 12", "select .": the line; "select 12 #3-5": words of it, as words numbers them
    private void SelectLineOrWords(string number, string? wordsWord)
    {
        if (FileLineOf(number) is not { } at) return;
        var line = at.Lines[at.Line - 1];
        if (wordsWord is null)
        {
            if (line.Length == 0)
            {
                Error(Lang.F("Line {0} is empty: nothing to select", at.Line));
                return;
            }

            SetSelection(at.Item, at.File, at.Lines, new Place(at.Line, 0), new Place(at.Line, line.Length));
            return;
        }

        if (!WordNumbers(wordsWord, out var firstWord, out var lastWord, out _))
        {
            Error(Lang.F("Not words: {0} (as 9, or 5-7)", wordsWord));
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
    }

    // "select 12:9-20" and "select 12:9-14:3": from the first column to the last, the character that starts there or covers
    // it in full. A last column of 0 is the line break before that line (as $selection shows a selection that ends there)
    private void SelectSpan(Match span)
    {
        if (FileLineOf(span.Groups[1].Value) is not { } at) return;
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

        // (over lines, the start can be the end of its line: the line break after it is selected)
        var line = at.Lines[at.Line - 1];
        if (StartOfColumn(line, from) is not { } start || (start == line.Length && endLine == at.Line))
        {
            Error(NoColumn(at.Line, line, from, endLine > at.Line));
            return;
        }

        var last = at.Lines[endLine - 1];
        if ((to == 0 && endLine > at.Line ? 0 : EndOfColumn(last, to)) is not { } end)
        {
            // (an empty last line has no column to end at: the line break before it is the end, column 0)
            Error(last.Length == 0 && endLine > at.Line
                ? Lang.F("Line {0} is empty: {0}:0 ends the selection with the line break before it", endLine)
                : NoColumn(endLine, last, to, false));
            return;
        }

        SetSelection(at.Item, at.File, at.Lines, new Place(at.Line, start), new Place(endLine, end));
    }

    // Where the character that covers a column ends (a wide character covers two), or null past the last character
    private static int? EndOfColumn(string line, int column)
    {
        var cells = 0;
        for (var i = 0; i < line.Length;)
        {
            var length = TextMetrics.ElementLength(line, i);
            cells += TextMetrics.Width(line, i, length);
            i += length;
            if (cells < column) continue;
            // (and the characters of no width after it, which take no column of their own)
            while (i < line.Length && TextMetrics.Width(line, i, TextMetrics.ElementLength(line, i)) == 0) i += TextMetrics.ElementLength(line, i);
            return i;
        }

        return null;
    }

    // "select grow|shrink [start|end] 3|2w|1l": the end (or the start) of the selection moved out or in, by characters,
    // words or lines; the selection is never empty, and the file ends it. Growing with nothing selected starts at the
    // cursor
    private void GrowOrShrink(bool grow, List<string> words)
    {
        var edge = words.Count == 2 ? words[0].ToLowerInvariant() : "end";
        if (words.Count is < 1 or > 2 || edge is not ("start" or "end") || CountPattern().Match(words[^1]) is not { Success: true } count)
        {
            Error(Lang.T("Give how much: select grow 3, select shrink 2w, select grow start 1w"));
            return;
        }

        if (EdgesNow(grow) is not { } now) return;
        var atStart = edge == "start";
        // (a step out is forward at the end and back at the start; a step in the other way)
        var forward = grow != atStart;
        var moved = Stepped(now.Lines, atStart ? now.Start : now.End, StepPattern().Match((forward ? "+" : "-") + count.Value), !grow, atStart);
        var (start, end) = atStart ? (moved, now.End) : (now.Start, moved);
        var unchanged = !grow ? Lang.T("Nothing changed: no word to take off the selection")
            : atStart ? Lang.T("Nothing changed: nothing more before the selection")
            : Lang.T("Nothing changed: nothing more after the selection");
        var empty = !grow ? Lang.T("The selection would be empty: shrink it less, or select none")
            : atStart ? Lang.T("Nothing to select: nothing more before the cursor")
            : Lang.T("Nothing to select: nothing more after the cursor");
        ChangeSelection(now, start, end, unchanged, empty);
    }

    // "select to end|start|top|bottom", "select to word|back|wordend [-p] [n]", "select to /text": the selection made larger
    // to a place ("after": what follows "to", for the text)
    private void SelectTo(List<string> words, string after)
    {
        var where = words.Count > 0 ? words[0].ToLowerInvariant() : string.Empty;
        if (where.StartsWith('/'))
        {
            GrowToText(after);
            return;
        }

        switch (where)
        {
            case "end" or "start" when words.Count == 1:
                ToLineEdge(where == "start");
                return;
            case "top" or "bottom" when words.Count == 1:
                ToFileEdge(where == "top");
                return;
            case "word" or "back" or "wordend":
                ToWord(where, [.. words.Skip(1)]);
                return;
        }

        Error(Lang.T("Give where to: select to end|start (of the line), top|bottom (of the file), word|back|wordend, /text"));
    }

    // "select to top", "select to bottom": the start of the selection to the start of the file, or the end to the end of it
    private void ToFileEdge(bool atTop)
    {
        if (EdgesNow(true) is not { } now) return;
        var start = atTop ? new Place(1, 0) : now.Start;
        var end = atTop ? now.End : new Place(now.Lines.Count, now.Lines[^1].Length);
        ChangeSelection(now, start, end,
            atTop ? Lang.T("Nothing changed: the selection starts at the top of the file") : Lang.T("Nothing changed: the selection ends at the end of the file"),
            atTop ? Lang.T("Nothing to select: the cursor is at the top of the file") : Lang.T("Nothing to select: the cursor is at the end of the file"));
    }

    // "select to wordend" (~e): the end of the selection to the end of the word; "select to word" (~w): to the start of
    // the next word, with the blanks after the word; "select to back" (~b): the start to the start of the word. -p: all
    // between blanks is a word; a number: so many words
    private void ToWord(string where, List<string> words)
    {
        if (CountOf("select to " + where, where, words) is not { } step) return;
        var (count, blanks) = step;
        if (EdgesNow(true) is not { } now) return;
        var start = where == "back" ? WordMoved(now.Lines, now.Start, where, count, blanks) : now.Start;
        var end = where == "back" ? now.End : WordMoved(now.Lines, now.End, where, count, blanks);
        ChangeSelection(now, start, end,
            where == "back" ? Lang.T("Nothing changed: nothing more before the selection") : Lang.T("Nothing changed: nothing more after the selection"),
            where == "back" ? Lang.T("Nothing to select: nothing more before the cursor") : Lang.T("Nothing to select: nothing more after the cursor"));
    }

    // "select to /text" (~/text): the end of the selection to the end of the next place with the text, the text included
    // ("/" alone: the text searched for last)
    private void GrowToText(string after)
    {
        if (SearchedText(after, Lang.T("Give a text: select to /storm makes the selection larger up to the next storm")) is not { } text) return;
        if (EdgesNow(true) is not { } now) return;
        // (the first place with the text that ends after the selection, also one that starts in it; FoundAfter goes on from
        // the top again, and a place found there is before the start and ends the search)
        var from = now.Start;
        while (FoundAfter(now.Lines, from, text) is { } found && found.Start.CompareTo(from) >= 0)
        {
            if (found.End.CompareTo(now.End) > 0)
            {
                ChangeSelection(now, now.Start, found.End, Lang.T("Nothing changed: nothing more after the selection"), Lang.T("Nothing to select: nothing more after the cursor"));
                return;
            }

            from = found.Start with { Index = found.Start.Index + 1 };
        }

        Error(now.Empty ? Lang.F("No {0} after the cursor in {1}", text, now.Item.Path) : Lang.F("No {0} after the selection in {1}", text, now.Item.Path));
    }

    // The text to search for after "/" or "?" (quoted or not), or, with none, the text searched for last; kept as the
    // text searched for last. Null (and told with "give"): no text
    private string? SearchedText(string argument, string give)
    {
        var typed = argument.Trim()[1..].Trim();
        var text = Unquoted(typed) ?? typed;
        if (text.Length == 0 && _textSearched is { } last) text = last;
        if (text.Length == 0)
        {
            Error(give);
            return null;
        }

        _textSearched = text;
        return text;
    }

    // "select to end", "select to start": the end of the selection to the end of its line, or the start to the start of
    // the line (from the cursor when nothing is selected)
    private void ToLineEdge(bool atStart)
    {
        if (EdgesNow(true) is not { } now) return;
        var start = atStart ? now.Start with { Index = 0 } : now.Start;
        var end = atStart ? now.End : now.End with { Index = now.Lines[now.End.Line - 1].Length };
        ChangeSelection(now, start, end,
            atStart ? Lang.T("Nothing changed: the selection starts at the start of the line") : Lang.T("Nothing changed: the selection ends at the end of the line"),
            atStart ? Lang.T("Nothing to select: the cursor is at the start of the line") : Lang.T("Nothing to select: the cursor is at the end of the line"));
    }

    // The selection, or, when nothing is selected and it is to grow, an empty one at the cursor; null (and told): none
    private Edges? EdgesNow(bool grow)
    {
        // (with no cursor yet, one is put where cursor puts it: at what a search of peek found, or at $line)
        if (_selection is null && grow)
        {
            return CurrentCursor(orStart: true) is { } at ? new Edges(at.Item, at.File, at.Lines, at.At, at.At, true) : null;
        }

        return CurrentSelection(false) is { } now ? new Edges(now.Item, now.File, now.Lines, now.Selection.Start, now.Selection.End, false) : null;
    }

    // The selection made the new size, when it is not empty ("empty": told then) and has changed ("unchanged": told then)
    private void ChangeSelection(Edges now, Place start, Place end, string unchanged, string empty)
    {
        if (end.CompareTo(start) <= 0)
        {
            Error(now.Empty && start == now.Start && end == now.End ? empty : Lang.T("The selection would be empty: shrink it less, or select none"));
            return;
        }

        if (!now.Empty && start == now.Start && end == now.End)
        {
            Line(unchanged);
            return;
        }

        SetSelection(now.Item, now.File, now.Lines, start, end);
    }

    // "selection": the lines with the selection marked; "selection cut|copy|paste|delete|upper|lower|title|clear",
    // "selection put text" (paste and put at the cursor when nothing is selected)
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

        if (action != "put" && words.Count > 1)
        {
            Error(Lang.F("Nothing goes after {0}: selection {0}", action));
            return;
        }

        if (action == "clear")
        {
            SelectNothing();
            return;
        }

        if (TextToPut(action, argument) is not { } text) return;
        // (paste and put: in place of the selection, or at the cursor when nothing is selected)
        if (action is "paste" or "put" && _selection is null)
        {
            if (CurrentCursor(true, orStart: true) is { } at) Replaced(at.Item, at.File, at.Lines, at.At, at.At, text, action);
            return;
        }

        if (CurrentSelection(action != "copy") is not { } now) return;
        var selected = now.Selection.Text;
        switch (action)
        {
            case "copy":
                CopyClip("selection", selected, selected);
                return;
            case "cut" when !CopyClip("selection", selected, selected):
                return;
            case "upper" or "lower" or "title":
                // (Title Case as lines ... title makes it, line by line: the first letter of each word capital)
                text = action switch
                {
                    "upper" => selected.ToUpperInvariant(),
                    "lower" => selected.ToLowerInvariant(),
                    _ => string.Join("\n", now.Selection.Parts.Select(LineWords.TitleLine))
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

    // The text an action puts in: the text typed after put (in quotes as it is), $clip for paste (its lines become lines
    // of the file), none for the others; null (and told) for put without a text, or paste with nothing copied
    private string? TextToPut(string action, string argument)
    {
        switch (action)
        {
            case "put":
                var typed = AfterWords(argument, 1).Trim();
                var text = Unquoted(typed) ?? typed;
                if (text.Length > 0) return text;
                Error(Lang.T("Give the text: selection put new text (~! new text)"));
                return null;
            case "paste":
                if (ShellRegisters.Clip is { Length: > 0 } clip) return clip.ReplaceLineEndings("\n");
                Error(Lang.T("Nothing copied yet: clip copies a text for $clip"));
                return null;
            default:
                return string.Empty;
        }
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
            _cursor = CursorAt(item.Path, lines, after);
        }

        ShowMarked(item.Path, JoinedAs(file, lines), lines, first, last);
        // (lines taken out or put in: the lines before and the lines now)
        if (last - first != end.Line - start.Line)
        {
            // (each a whole text, as word order and the forms of the words differ in other languages)
            Line(first == last ? Lang.F("{0}: lines {1}-{2} changed into line {3}", item.Path, start.Line, end.Line, first)
                : start.Line == end.Line ? Lang.F("{0}: line {1} changed into lines {2}-{3}", item.Path, start.Line, first, last)
                : Lang.F("{0}: lines {1}-{2} changed into lines {3}-{4}", item.Path, start.Line, end.Line, first, last));
            return;
        }

        TellChanged(item.Path, first, last);
    }

    // The cursor put at a place (nothing selected then: a selection starts at the cursor), and the line shown with it
    // ("column": the column an up or down move keeps; any other move forgets it)
    private void SetCursor(Item item, TextFile file, List<string> lines, Place at, int? column = null)
    {
        _selection = null;
        _cursor = CursorAt(item.Path, lines, at, column);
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
        _selection = new Selection(full, start, end, TextBetween(lines, start, end));
        // (the cursor at the start of the selection: the selection tells when its text has changed, and the rest of the
        // line may change, so the cursor keeps no line of its own)
        _cursor = new Cursor(full, start, null);
    }

    // The lines of the selection shown, as print shows them
    private void ShowSelected(string path, string text, List<string> lines)
    {
        if (_selection is { } selection) ShowMarked(path, text, lines, selection.Start.Line, selection.End.Line);
    }

    // Lines shown as print shows them, with the cursor or the selection marked (see Marked), and a line of "^" under them
    // (in another file than $file, the file named first: the cursor and the selection stay in the file they were set in)
    private void ShowMarked(string path, string text, List<string> lines, int first, int last)
    {
        if (!IsFile(path)) Line(Lang.F("In {0}", Buffers.Shown(path)));
        PrintNumbered(path, text, lines, [.. Enumerable.Range(first, last - first + 1)], carets: true);
    }

    // The text from a place to a place, the lines joined with "\n"
    private static string TextBetween(List<string> lines, Place start, Place end) => start.Line == end.Line
        ? lines[start.Line - 1][start.Index..end.Index]
        : string.Join("\n", [lines[start.Line - 1][start.Index..], .. lines.GetRange(start.Line, end.Line - start.Line - 1),
            lines[end.Line - 1][..end.Index]]);

    // A place where a character starts, or the end of the line
    private static bool IsBoundary(string line, int index) => index == line.Length || TextMetrics.ElementStart(line, index) == index;

    // A place is in the lines, at the start of a character (never in the middle of an emoji, or of a letter with an accent)
    private static bool IsIn(List<string> lines, Place at) =>
        at.Line >= 1 && at.Line <= lines.Count && at.Index <= lines[at.Line - 1].Length &&
        IsBoundary(lines[at.Line - 1], at.Index);

    // The file of the cursor or the selection, with its lines: null (and told) when it is gone, or cannot be read
    // ("editable": to be changed)
    private (Item Item, TextFile File, List<string> Lines)? PlacedFile(string path, bool editable)
    {
        if (!FileOperations.IsFileThere(path)) return null;
        (Item Item, TextFile File)? file = editable ? EditableFile(path) : Existing(path) is { } item && ReadableFile(item) is { } read ? (item, read) : null;
        return file is { } found ? (found.Item, found.File, LinesOfText(found.File.Text)) : null;
    }

    // The selection, checked against its file: the text selected is still there. Null (and told) when there is none, or
    // it is let go: its file is gone, or the text has changed. "editable": the file is to be changed
    private (Item Item, TextFile File, List<string> Lines, Selection Selection)? CurrentSelection(bool editable)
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

        if (PlacedFile(selection.Path, editable) is not { } file) return null;
        if (!IsIn(file.Lines, selection.Start) || !IsIn(file.Lines, selection.End) ||
            TextBetween(file.Lines, selection.Start, selection.End) != selection.Text)
        {
            LetSelectionGo(true);
            Error(Lang.F("The selection in {0} has changed: select it again", selection.Path));
            return null;
        }

        return (file.Item, file.File, file.Lines, selection);
    }

    // The cursor, checked against its file: the line is there, long enough, and the cursor at the start of a character.
    // Null (and told) when it is not. "orStart" (cursor alone, and moved): with no cursor yet, one is put at the start of
    // $line of $file, or of the first line when $file has no line yet
    private (Item Item, TextFile File, List<string> Lines, Place At)? CurrentCursor(bool editable = false, bool orStart = false)
    {
        // (with no file, "No file yet" tells what to do: there is no line for a cursor)
        if (_cursor is null && orStart && CurrentFile() is null) return null;
        if (_cursor is null && orStart && _file is not null && PlacedFile(_file, false) is { } start)
        {
            if (start.Lines.Count == 0)
            {
                Error(Lang.F("{0} is empty: there is no line for the cursor yet", Buffers.Shown(Path.GetFileName(start.Item.Path))));
                return null;
            }

            _cursor = CursorAt(start.Item.Path, start.Lines, StartOfCursor(start.Item.Path, start.Lines));
        }

        if (_cursor is not { } cursor)
        {
            Error(Lang.T("No cursor yet: cursor 12 (*12) puts it at the start of line 12 of $file, cursor 12:9 (*12:9) at column 9"));
            return null;
        }

        if (!FileOperations.IsFileThere(cursor.Path))
        {
            _cursor = null;
            Error(Lang.F("{0} is not there: the cursor is let go", cursor.Path));
            return null;
        }

        if (PlacedFile(cursor.Path, editable) is not { } file) return null;
        // (a line changed since the cursor was put, also by lines put in or taken out above it: the cursor is let go, as
        // the selection is, rather than move in a line it was not put in)
        if (!IsAt(file.Lines, cursor))
        {
            // (the cursor at the start of a selection: the selection has changed, and both are let go, as a command of the
            // selection lets them go)
            if (cursor.Line is null && _selection is not null)
            {
                LetSelectionGo(true);
                Error(Lang.F("The selection in {0} has changed: select it again", cursor.Path));
                return null;
            }

            _cursor = null;
            Error(Lang.F("The line of the cursor in {0} has changed: put the cursor again", cursor.Path));
            return null;
        }

        return (file.Item, file.File, file.Lines, cursor.At);
    }

    // Where a cursor starts in a file that has none yet: at what the last search of peek found in the file (peek /storm,
    // /storm), else at the start of $line, or of the first line when the file has no line yet
    private Place StartOfCursor(string path, List<string> lines)
    {
        var here = Math.Clamp(FileLine ?? 1, 1, lines.Count);
        // (only while $line is the line found: after line 40, the cursor starts at line 40)
        if (_lastSearch is { } search && FileOperations.SamePath(search.Path, path) && search.Line == here &&
            FileSearch.SearchPattern(search.Text, search.Expression, out _) is { } pattern)
        {
            var line = lines[here - 1];
            try
            {
                if (pattern.Match(line) is { Success: true } found && IsBoundary(line, found.Index)) return new Place(here, found.Index);
            }
            catch (RegexMatchTimeoutException)
            {
                // (a search that takes too long: the start of the line found)
            }
        }

        return new Place(here, 0);
    }

    // $file (null, and told: no file yet)
    private string? CurrentFile()
    {
        if (_file is null) Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
        return _file;
    }

    // A line of $file ("12", "+12", ".": $line), with the file and its lines (null, and told: none)
    private (Item Item, TextFile File, List<string> Lines, int Line)? FileLineOf(string lineWord)
    {
        if (CurrentFile() is not { } file) return null;
        if (lineWord == ".")
        {
            if (FileLine is not { } here || here < 1)
            {
                Error(Lang.F("{0} has no line yet: line 3 sets one", Buffers.Shown(Path.GetFileName(file))));
                return null;
            }

            lineWord = Number(here);
        }

        return LineOf(file, lineWord, Lang.T("Give a line and a column: 12:9"), true);
    }

    // "cursor /text", "select /text": the next place a text is in $file (as typed, letter case alike, from the top again
    // after the last line): after the selection, or else after the character the cursor is at (cursor /text and select
    // /text alike), or from $line; null (and told) for none
    // "/" alone: the text searched for last ("fromLine": from the start of a line, cursor 12/text)
    // ("back": the place before the cursor, cursor ?)
    private (Item Item, TextFile File, List<string> Lines, Place Start, Place End)? NextText(string argument, bool forCursor, Place? fromLine = null,
        bool back = false)
    {
        if (SearchedText(argument, Lang.T("Give a text: select /storm selects the next storm, cursor /storm puts the cursor at it")) is not { } text) return null;
        if (CurrentFile() is not { } path || PlacedFile(path, false) is not { } file) return null;
        bool Here(string other) => FileOperations.SamePath(other, file.Item.Path);
        var start = new Place(FileLine ?? 1, 0);
        var found = back
            ? FoundBefore(file.Lines, _cursor is { } here && Here(here.Path) && IsAt(file.Lines, here) ? here.At : start, text)
            : FoundAfter(file.Lines, fromLine ?? (forCursor
                ? _cursor is { } c && Here(c.Path) && IsAt(file.Lines, c) ? c.At with { Index = c.At.Index + 1 } : start
                : SelectionNow() is { Selection: var s } && Here(s.Path) ? s.End
                // (after the cursor, as cursor /text: the place the cursor is at was found already)
                : _cursor is { } at && Here(at.Path) && IsAt(file.Lines, at) ? at.At with { Index = at.At.Index + 1 }
                : start), text);
        if (found is { } place) return (file.Item, file.File, file.Lines, place.Start, place.End);

        Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
        return null;
    }

    // The next place a text is in the lines, from a place (letter case alike), on to the end, then from the top: back on
    // the line it started at, a match that starts before the place and goes on over it is found too
    private static (Place Start, Place End)? FoundAfter(List<string> lines, Place from, string text)
    {
        if (lines.Count == 0) return null;
        var first = Math.Clamp(from.Line, 1, lines.Count);
        for (var i = 0; i <= lines.Count; i++)
        {
            var number = (first - 1 + i) % lines.Count + 1;
            var line = lines[number - 1];
            var start = i == 0 ? Math.Min(from.Index, line.Length) : 0;
            var end = i == lines.Count ? Math.Min(from.Index + text.Length - 1, line.Length) : line.Length;
            // (a match of whole characters: not the "e" of an "e" with an accent written as two chars)
            for (var at = start; end - at >= text.Length; at++)
            {
                var index = line.IndexOf(text, at, end - at, StringComparison.OrdinalIgnoreCase);
                if (index < 0) break;
                if (IsBoundary(line, index) && IsBoundary(line, index + text.Length)) return (new Place(number, index), new Place(number, index + text.Length));
                at = index;
            }
        }

        return null;
    }

    // The place before a place where a text is in the lines (letter case alike), back to the top, then from the end; on
    // the line it started at, a match after the place is found last
    private static (Place Start, Place End)? FoundBefore(List<string> lines, Place before, string text)
    {
        if (lines.Count == 0) return null;
        var first = Math.Clamp(before.Line, 1, lines.Count);
        for (var i = 0; i <= lines.Count; i++)
        {
            var number = ((first - 1 - i) % lines.Count + lines.Count) % lines.Count + 1;
            var line = lines[number - 1];
            // (on the line it started at: first the matches before the place, at last those at it or after it)
            var low = i == lines.Count ? before.Index : 0;
            var high = i == 0 ? before.Index : int.MaxValue;
            (Place, Place)? last = null;
            for (var at = 0; at + text.Length <= line.Length; at++)
            {
                var index = line.IndexOf(text, at, StringComparison.OrdinalIgnoreCase);
                if (index < 0 || index >= high) break;
                if (index >= low && IsBoundary(line, index) && IsBoundary(line, index + text.Length))
                {
                    last = (new Place(number, index), new Place(number, index + text.Length));
                }

                at = index;
            }

            if (last is { } found) return found;
        }

        return null;
    }

    // A place moved by a step: "+3", "-3" characters (a character as it is seen: an emoji, a letter with an accent; the
    // line break between two lines is one), "+2w" and "-2w" words (forward to the end of a word, back to the start of one,
    // on over the lines; "+2W": all between blanks is a word), "+1l" and "-1l" lines (the end of a selection to the end of a line, its start to the start of
    // one: "atStart"). "inward" (a selection made smaller): with a word, the blanks next to it too. The start and the end of
    // the file stop it
    private static Place Stepped(List<string> lines, Place at, Match step, bool inward = false, bool atStart = false)
    {
        var forward = step.Groups[1].Value == "+";
        var count = int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture);
        var unit = step.Groups[3].Value;
        if (unit is "l" or "L")
        {
            // (an end at the start of a line, after the line break, counts from the line before it)
            var from = !atStart && at is { Index: 0, Line: > 1 } ? at.Line - 1 : at.Line;
            var target = forward ? from + count : from - count;
            // (made smaller by more lines than there are on that side: nothing is left, as told then)
            if (inward && (target < 1 || target > lines.Count)) return atStart ? new Place(lines.Count, lines[^1].Length) : new Place(1, 0);
            var line = Math.Clamp(target, 1, lines.Count);
            return new Place(line, atStart ? 0 : lines[line - 1].Length);
        }

        var words = new WordsOfLines(lines, unit == "W");
        return Repeated(at, count, place => unit.Length > 0 ? WordStep(words, place, forward, inward) : CharStep(lines, place, forward));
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
    // before, or of the word the place is in), over the lines; "inward": and the blanks after it (on) or before it (back);
    // "blanks": all between blanks is a word
    private static Place WordStep(WordsOfLines words, Place at, bool forward, bool inward)
    {
        var lines = words.Lines;
        if (forward)
        {
            for (var number = at.Line; number <= lines.Count; number++)
            {
                var line = lines[number - 1];
                var from = number == at.Line ? at.Index : -1;
                var inLine = words.Of(number);
                if (FirstWord(inLine, word => word.Start + word.Length > from) is var found && found == inLine.Count) continue;
                var next = inLine[found];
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
            var inLine = words.Of(number);
            // (the last word that starts before: the one before the first that does not)
            if (FirstWord(inLine, word => word.Start >= before) is var found && found == 0) continue;
            var index = inLine[found - 1].Start;
            if (inward) while (index > 0 && char.IsWhiteSpace(line[index - 1])) index--;
            return new Place(number, index);
        }

        return at;
    }

    // A column not in a line: told with the columns it has ("cursor": also the one after the last character), or as in the
    // middle of a wide character when it is in the line
    private static string NoColumn(int number, string line, int column, bool cursor)
    {
        var cells = LineWords.ColumnOf(line, line.Length) - 1;
        var last = cursor ? cells + 1 : cells;
        if (cells == 0 && !cursor) return Lang.F("Line {0} is empty: nothing to select", number);
        return column >= 1 && column <= last
            ? Lang.F("Column {0} of line {1} is in the middle of a wide character", column, number)
            : Lang.F("No column {0} in line {1}: it has columns 1 to {2}", column, number, last);
    }

    // The part of a line print and peek mark: the part of the selection in it, or else the cursor (a length of 0); null
    // for none in the line, and for a line of the selection with nothing of it (an empty line among the lines). Only as it
    // is: a line whose part of the selection has changed is not marked
    // ("held": the whole selection is still there in the lines shown, SelectionHoldsIn, worked out once for all of them:
    // a selection that has changed marks no line, also not the lines of it that are as they were)
    private (int Start, int Length)? Marked(string path, int number, string line, bool held)
    {
        if (held && _selection is { } selection && number >= selection.Start.Line && number <= selection.End.Line &&
            FileOperations.SamePath(selection.Path, path))
        {
            var start = number == selection.Start.Line ? selection.Start.Index : 0;
            var end = number == selection.End.Line ? selection.End.Index : line.Length;
            if (end > line.Length || start > end) return null;
            // (only the line break after a line of the selection, the first one or an empty one among them: one ^ after it)
            if (start == end && start == line.Length && selection.End.Line > number) return (start, 0);
            return end > start && line[start..end] == selection.Parts[number - selection.Start.Line] ? (start, end - start) : null;
        }

        // (the cursor at the start of a selection has no line of its own: the selection marks that line while it holds)
        if (_cursor is { Line: { } kept } cursor && cursor.At.Line == number && FileOperations.SamePath(cursor.Path, path) &&
            cursor.At.Index <= line.Length && line == kept)
        {
            return (cursor.At.Index, 0);
        }

        return null;
    }

    // Where a line of "^" goes under the cursor or the selection in a file: in a peek, in the window only (setting
    // "peekcarets"), or in print, always ("Print")
    // ("Held": the selection holds in the lines, SelectionHoldsIn)
    private readonly record struct CaretRows(string Path, bool Print, bool Held);

    // Where the lines of "^" go in the lines of a file, with whether the selection holds in them, worked out once
    private CaretRows CaretsIn(string path, IReadOnlyList<string> lines, bool print) => new(path, print, SelectionHoldsIn(path, lines));

    // The selection is in the file, and each line of it still has the part it selected: once for the lines shown, so a
    // selection that has changed marks none of them
    private bool SelectionHoldsIn(string path, IReadOnlyList<string> lines)
    {
        if (_selection is not { } selection || !FileOperations.SamePath(selection.Path, path) || selection.End.Line > lines.Count) return false;
        for (var number = selection.Start.Line; number <= selection.End.Line; number++)
        {
            var line = lines[number - 1];
            var start = number == selection.Start.Line ? selection.Start.Index : 0;
            var end = number == selection.End.Line ? selection.End.Index : line.Length;
            if (end > line.Length || start > end || line[start..end] != selection.Parts[number - selection.Start.Line]) return false;
            // (the ends at the start of a character, as the other checks take them: not half a letter with an accent)
            if ((number == selection.Start.Line && !IsBoundary(line, start)) || (number == selection.End.Line && !IsBoundary(line, end))) return false;
        }

        return true;
    }

    // The line of "^" under a line with the cursor or the selection: in a peek not with the blank space shown, and never
    // under a line wider than the window (CaretLine); "cutLast": the last line of a window, cut, which has none. Null: none
    private StyledLine? CaretUnder(CaretRows? carets, IReadOnlyList<string> lines, int number, int width, bool numbered, bool cutLast = false)
    {
        if (cutLast || carets is not { } of || (!of.Print && (!Shell.PeekCarets || ShowStyledLine is null || _blanksShown))) return null;
        var line = lines[number - 1];
        return Marked(of.Path, number, line, of.Held) is { } marked ? CaretLine(line, number, width, marked, numbered) : null;
    }

    // The rows of the line of "^" under a line: one or none
    private int CaretRowsOf(CaretRows? carets, IReadOnlyList<string> lines, int number, int width, bool numbered, bool cutLast = false) =>
        CaretUnder(carets, lines, number, width, numbered, cutLast) is null ? 0 : 1;

    // The line of "^" print writes under a line with the selection (under each character of it) or the cursor (under the
    // character there, a tab as wide as it is shown; one past the end of the line), after the margin of the numbers. Null
    // when the line, or the carets, are wider than the window, which breaks them: the colors alone show them there
    private StyledLine? CaretLine(string line, int number, int width, (int Start, int Length) marked, bool numbered = true)
    {
        var margin = NumberMargin(number, width, numbered).Length;
        var end = marked.Length > 0 ? marked.Start + marked.Length
            : marked.Start < line.Length ? marked.Start + TextMetrics.ElementLength(line, marked.Start)
            : marked.Start;
        var before = TextMetrics.WidthOf(TabsShown(line[..marked.Start]));
        var carets = new string('^', Math.Max(1, TextMetrics.WidthOf(TabsShown(line[..end])) - before));
        if (Terminal && WindowSize?.Invoke() is { Width: > 0 } size &&
            margin + Math.Max(TextMetrics.WidthOf(TabsShown(line)), before + carets.Length) > size.Width)
        {
            return null;
        }

        // (without the window a tab of the line stays a tab, so under it a tab too: the carets stay under the part, as
        // wide as tabs are shown where the text is read)
        var pad = Terminal ? new string(' ', before) : PadOf(line[..marked.Start]);
        return StyledLine.Of(new string(' ', margin) + pad, carets, carets, [.. Enumerable.Repeat(SyntaxStyle.Match, carets.Length)],
            Shell.TabSpaces);
    }

    // Blanks as wide as a part of a line, with its tabs as they are
    private static string PadOf(string part)
    {
        var pad = new System.Text.StringBuilder();
        for (var i = 0; i < part.Length; i += TextMetrics.ElementLength(part, i))
        {
            if (part[i] == '\t') pad.Append('\t');
            else pad.Append(' ', TextMetrics.Width(part, i, TextMetrics.ElementLength(part, i)));
        }

        return pad.ToString();
    }

    // The styles of a line with the part marked (the selection, or the character at the cursor) in the style of the
    // selection, reverse colors in the window; the styles as they are without a part
    private static SyntaxStyle[]? WithSelection(string line, SyntaxStyle[]? styles, (int Start, int Length)? marked)
    {
        if (marked is not { } part || part.Start >= line.Length) return styles;
        var length = part.Length > 0 ? part.Length : TextMetrics.ElementLength(line, part.Start);
        return Painted(line, styles, [(part.Start, part.Start + length)], SyntaxStyle.Selected);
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

    // A file deleted (or the directory it is in), or the buffer dropped or made anew: the cursor and the selection in it
    // are let go
    private void ForgetSelectionOf(string path)
    {
        if (_cursor is { } cursor && (FileOperations.SamePath(cursor.Path, path) || FileOperations.IsInside(cursor.Path, path))) _cursor = null;
        if (_selection is { } selection && (FileOperations.SamePath(selection.Path, path) || FileOperations.IsInside(selection.Path, path))) _selection = null;
    }
}
