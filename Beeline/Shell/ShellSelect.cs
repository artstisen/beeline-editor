using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The cursor and the selection, to work inside lines the insert and print way. "cursor 12:9" puts the cursor at column 9
/// of line 12 of $file (columns as words counts them, a wide character two), "select 12:9-20" selects columns 9 to 20,
/// "select 12:9-14:3" from column 9 of line 12 to column 3 of line 14, and "select 12-14" lines 12 to 14. "selection
/// cut|copy|paste|put text|delete|upper|lower|title" works on the selection (paste and put at the cursor when nothing is
/// selected), and "selection clear" selects nothing. "cursor put text", "cursor repeat 20 text", "cursor paste" and
/// "cursor break" put a text, $clip or a line break in at the cursor, which goes after it. "select grow" and "select shrink" make the selection larger or
/// smaller, at the end or the start, by characters, words or lines, and "select to end|start" takes it to the end or the
/// start of the line (from the cursor when nothing is selected); "select to top|bottom|word|back|wordend|/text" to the
/// file, a word or a text. Both belong to the file they were set in, while Beeline runs. The selection keeps the text
/// selected, and the cursor the line it is in: each is let go when that has changed. print shows them with a line of "^"
/// under each line, and the window in reverse colors, also in peek (ShellCarets). $cursor, $selection and $selected hold
/// them. The places themselves (steps, words, columns, searches) are worked out in ShellPlaces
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
        _selection is { } selection && FileOperations.SamePath(selection.Path, cursor.Path) && selection.Start == cursor.At && Holds(selection, lines);

    // A selection is still there in the lines of its file: both ends in the lines, at the start of a character, with the
    // text it selected between them (the one check of a selection: commands, values, print and peek)
    private static bool Holds(Selection selection, IReadOnlyList<string> lines) =>
        // (the start before the end, as a selection is always made: never a slice from the end back)
        selection.Start.CompareTo(selection.End) <= 0 && IsIn(lines, selection.Start) && IsIn(lines, selection.End) &&
        TextBetween(lines, selection.Start, selection.End) == selection.Text;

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
    // with "\n")
    private sealed record Selection(string Path, Place Start, Place End, string Text);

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
    private string? CursorValue() => CursorPlace(LinesNow);

    // $cursor for the info line: in $file only, from the lines read last while the file is unchanged
    private string? CursorShown() => _cursor is { } cursor && InFile(cursor.Path) ? CursorPlace(KeptLines) : null;

    private string? CursorPlace(Func<string, List<string>?> read) => _cursor is { } cursor && read(cursor.Path) is { } lines && IsAt(lines, cursor)
        ? Number(cursor.At.Line) + ":" + Number(LineWords.ColumnOf(lines[cursor.At.Line - 1], cursor.At.Index))
        : null;

    private string? SelectionValue() => SelectionPlace(SelectionNow(LinesNow));

    // $selection for the info line: in $file only, from the lines read last while the file is unchanged
    private string? SelectionShown() => _selection is { } selection && InFile(selection.Path) ? SelectionPlace(SelectionNow(KeptLines)) : null;

    // A file is $file
    private bool InFile(string path) => _file is not null && FileOperations.SamePath(path, _file);

    private static string? SelectionPlace((Selection Selection, List<string> Lines)? now)
    {
        if (now is not ({ } selection, var lines)) return null;
        var (start, end) = (selection.Start, selection.End);
        var to = end.Index == 0 ? 0 : LineWords.ColumnOf(lines[end.Line - 1], end.Index) - 1;
        return Number(start.Line) + ":" + Number(LineWords.ColumnOf(lines[start.Line - 1], start.Index)) + "-" +
               (end.Line == start.Line ? string.Empty : Number(end.Line) + ":") + Number(to);
    }

    private string? SelectedValue() => SelectionNow(LinesNow)?.Selection.Text;

    // The selection, when the text selected is still there in the file, with the lines of the file
    private (Selection Selection, List<string> Lines)? SelectionNow(Func<string, List<string>?> read) =>
        _selection is { } selection && read(selection.Path) is { } lines && Holds(selection, lines) ? (selection, lines) : null;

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

    // The lines the info line read last, with the size and the time the file was written then, and how often Beeline had
    // written that file
    private (string Path, long Length, DateTime Written, long Writes, List<string> Lines)? _keptLines;

    // The lines of a file for the info line, which shows the cursor and the selection at every prompt: those read last while
    // the file keeps its size and the time it was written, and Beeline has not written it since, so a large file (or one on
    // a slow drive) is not read at each prompt, nor twice for the cursor and the selection. The size and the time are those of
    // the file a link points to, taken before it is read (a write meanwhile reads it again next time). Only for showing: the
    // commands read the file as it is (LinesNow)
    private List<string>? KeptLines(string path)
    {
        try
        {
            if (!FileOperations.IsFileThere(path)) return null;
            var linked = FileOperations.LinkedFile(path);
            var file = new FileInfo(linked);
            var (length, written, writes) = (file.Length, file.LastWriteTimeUtc, FileIo.WritesOf(linked));
            if (_keptLines is { } kept && kept.Path == path && (kept.Length, kept.Written, kept.Writes) == (length, written, writes))
                return kept.Lines;
            var lines = LinesOfText(TextFile.Load(path).Text);
            _keptLines = (path, length, written, writes, lines);
            return lines;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    // "cursor": the line with the cursor marked; "cursor 12:9", "cursor .:9", "cursor 12 [start|end]", "cursor start|end"
    // (or ^ and $), "cursor top|middle|bottom"; "cursor /text", "cursor ?text" (the next place with the text after the
    // cursor, or the one before; / and ? alone: the text searched for last), "cursor 12/text" (from a line); "cursor +3",
    // "cursor -2w", "cursor +1W" (characters, words or words between blanks, on over the lines), "cursor +1l" (lines, at
    // the same column), "cursor += 3", "cursor -= 2" (columns, on the line the cursor is in), "cursor up|down|left|right
    // [n]", "cursor word|back|wordend [-p] [n]"; "cursor put text", "cursor repeat 20 text", "cursor paste", "cursor break"
    // (PutAtCursor)
    private void CursorCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (CurrentCursor() is { } shown) ShowMarked(shown.Item.Path, shown.File.Text, shown.Lines, shown.At.Line, shown.At.Line);
            return;
        }

        if (words[0].ToLowerInvariant() is var put && put is "put" or "repeat" or "paste" or "break")
        {
            PutAtCursor(put, argument, words);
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

        if (words.Count == 1 && word is "start" or "end" or "^" or "$" or "top" or "middle" or "bottom")
        {
            MoveCursor(word);
            return;
        }

        // (a step as typed: +2W, words between blanks, is not +2w)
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

    // "cursor put text", "cursor repeat 20 -", "cursor paste", "cursor break": a text put in at the cursor (once, or so many
    // times), $clip, or the line broken there; the cursor goes after it, as when typing. Nothing is taken out: with something
    // selected the text goes in at the cursor, at the start of the selection, and the selection is let go, as its text moved
    // (a put or a repeat refused: nothing for &, which would else repeat the put before; paste and break, which & does not
    // repeat, leave it as it is)
    private void PutAtCursor(string action, string argument, List<string> words)
    {
        string? text;
        switch (action)
        {
            case "put":
                text = PutText(argument, 1);
                if (text is null)
                {
                    _repeat = null;
                    Error(Lang.T("Give the text: cursor put new text (*! new text)"));
                }
                else if (text.Length > MostRepeated)
                {
                    _repeat = null;
                    Error(Lang.F("The text is more than {0} characters: put a shorter text", MostRepeated));
                    return;
                }

                break;
            case "repeat":
                // ("cursor repeat 20 -": the text 20 times, as a line across or a row of blanks: cursor repeat 4 " ")
                // (the text can be a register of blanks alone, gone from the words: PutText has it)
                if (words.Count < 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var times) ||
                    times is < 1 or > MostRepeats)
                {
                    _repeat = null;
                    Error(Lang.F("Give how many times, from 1 to {0}, and the text: cursor repeat 20 - (*20! -)", MostRepeats));
                    return;
                }

                if (PutText(argument, 2) is not { } once)
                {
                    _repeat = null;
                    Error(Lang.T("Give the text: cursor repeat 20 - (*20! -)"));
                    return;
                }

                // (a large register many times: refused before it is made, rather than run out of memory)
                if ((long)once.Length * times > MostRepeated)
                {
                    _repeat = null;
                    Error(Lang.F("{0} times the text is more than {1} characters: put it fewer times", times, MostRepeated));
                    return;
                }

                text = string.Concat(Enumerable.Repeat(once, times));
                break;
            default:
                if (words.Count > 1)
                {
                    Error(Lang.F("{0} takes nothing after it", "cursor " + action));
                    return;
                }

                text = action == "break" ? "\n" : TextToPut("paste", argument);
                break;
        }

        if (text is null || CurrentCursor(true) is not { } at) return;
        var selected = _selection is not null;
        Replaced(at.Item, at.File, at.Lines, at.At, at.At, text, "cursor " + action);
        if (selected) Line(Lang.T("Nothing is selected now: the text went in at the cursor, at the start of the selection"));
    }

    // How many times cursor repeat puts a text in at most, and how long the text put in may be at most
    private const int MostRepeats = 1000;
    private const int MostRepeated = 1_000_000;

    // The text "cursor /text", "cursor ?text", "cursor 12/text", "select /text" and "select to /text" search for, the
    // line as typed: the quotes typed taken off first, then the registers put in as they are. Null: none
    private string? _searchText;

    private static string? SearchTextOf(string name, string argument)
    {
        if (SearchWord(name, Words(argument)) is not { } before) return null;
        var typed = AfterWords(argument, before).Trim();
        if (LineSearch().Match(typed) is { Success: true } fromLine) typed = fromLine.Groups[2].Value;
        typed = typed[1..].Trim();
        var text = Unquoted(typed) ?? typed;
        return text.Length > 0 ? ShellRegisters.Expand(text, 0) : null;
    }

    // The word with a text to search for, which a register is put in as it is: "cursor /text", "cursor ?text", "cursor
    // 12/text", "select /text", "select to /text"; null for none
    private static int? SearchWord(string name, List<string> words) => (name, words) switch
    {
        ("cursor", [var word, ..]) when word.StartsWith('/') || word.StartsWith('?') || LineSearch().IsMatch(word) => 0,
        ("select", [var word, ..]) when word.StartsWith('/') => 0,
        ("select", [var to, var word, ..]) when to.Equals("to", StringComparison.OrdinalIgnoreCase) && word.StartsWith('/') => 1,
        _ => null
    };

    // The text "cursor put", "cursor repeat 20", "selection put" (and "&" after cursor put) put in, the line as typed: the
    // quotes typed around it taken off first, then the registers put in as they are, so the blanks and quotes of a value
    // stay ("~! $b" with " x " in $b puts " x " in). Null: no such command, or no text
    private string? _putText;

    private string? PutTextOf(string name, string argument)
    {
        var words = Words(argument);
        int? count = name switch
        {
            "cursor" => TextWordsOf(name, words),
            "selection" => words is [var put, _, ..] && put.Equals("put", StringComparison.OrdinalIgnoreCase) ? 1 : null,
            "repeat" => _repeat is { Name: "cursor" } ? 0 : null,
            _ => null
        };
        if (count is not { } before || TextAfter(argument, before) is not { } typed) return null;
        return ShellRegisters.Expand(typed, 0);
    }

    // The text put in: as worked out from the line typed (PutTextOf), else the text after the first words (a command run
    // by another, with the registers put in already); null for none
    private string? PutText(string argument, int words)
    {
        var text = _putText is { Length: > 0 } typed ? typed : TextAfter(argument, words);
        _putText = null;
        return text;
    }

    // The text after the first words of a command, as typed (in quotes as it is, so blanks are kept: " "); null for none
    private static string? TextAfter(string argument, int words)
    {
        var typed = AfterWords(argument, words).Trim();
        var text = Unquoted(typed) ?? typed;
        return text.Length > 0 ? text : null;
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

    // "cursor start|end|^|$", "cursor top|middle|bottom", "cursor +3", "cursor -2w", "cursor +1W", "cursor +1l": the cursor
    // moved from where it is
    private void MoveCursor(string word)
    {
        if (CurrentCursor() is not { } now) return;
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
        if (CurrentCursor() is not { } now) return;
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
        if (CurrentCursor() is not { } now) return;
        var columns = int.Parse(step.Groups[2].Value, CultureInfo.InvariantCulture);
        SetCursor(now.Item, now.File, now.Lines, ColumnsOn(now.Lines[now.At.Line - 1], now.At, step.Groups[1].Value == "+", columns));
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
        if (_selection is { } selection && SelectionNow(LinesNow) is null)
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
        if (CurrentCursor() is not { } at) return;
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
        // (from the line as typed when it is there, SearchTextOf: a register with blanks or quotes at the ends as it is)
        var text = _searchText is { Length: > 0 } search ? search : Unquoted(typed) ?? typed;
        _searchText = null;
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
            return CurrentCursor() is { } at ? new Edges(at.Item, at.File, at.Lines, at.At, at.At, true) : null;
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
            if (CurrentCursor(true) is { } at) Replaced(at.Item, at.File, at.Lines, at.At, at.At, text, action);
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
                    _ => string.Join("\n", now.Selection.Text.Split('\n').Select(LineWords.TitleLine))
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
                if (PutText(argument, 1) is { } text) return text;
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
        var done = action.StartsWith("cursor ", StringComparison.Ordinal) ? "Edit at cursor (" + action[7..] + ")" : "Edit selection (" + action + ")";
        if (!SavedEdit(file, JoinedAs(file, lines), done, where)) return;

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

    // The file of the cursor or the selection, with its lines: null (and told) when it is gone, or cannot be read
    // ("editable": to be changed)
    private (Item Item, TextFile File, List<string> Lines)? PlacedFile(string path, bool editable)
    {
        if (!FileOperations.IsFileThere(path))
        {
            Error(Lang.F("{0} is not there", path));
            return null;
        }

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
            // (its cursor goes with it)
            LetSelectionGo(true);
            Error(Lang.F("{0} is not there: the selection is let go", selection.Path));
            return null;
        }

        if (PlacedFile(selection.Path, editable) is not { } file) return null;
        if (!Holds(selection, file.Lines))
        {
            LetSelectionGo(true);
            Error(Lang.F("The selection in {0} has changed: select it again", selection.Path));
            return null;
        }

        return (file.Item, file.File, file.Lines, selection);
    }

    // The cursor, checked against its file: the line is there, long enough, and the cursor at the start of a character.
    // Null (and told) when it is not. With no cursor yet, one is started in $file (StartOfCursor: at what a search of peek
    // found, else at the start of $line, or of the first line when $file has no line yet)
    private (Item Item, TextFile File, List<string> Lines, Place At)? CurrentCursor(bool editable = false)
    {
        if (_cursor is null)
        {
            // (with no file, "No file yet" tells what to do, as a file that is gone or cannot be read tells)
            if (CurrentFile() is not { } here || PlacedFile(here, false) is not { } start) return null;
            if (start.Lines.Count == 0)
            {
                Error(Lang.F("{0} is empty: there is no line for the cursor yet", Buffers.Shown(Path.GetFileName(start.Item.Path))));
                return null;
            }

            _cursor = CursorAt(start.Item.Path, start.Lines, StartOfCursor(start.Item.Path, start.Lines));
        }

        var cursor = _cursor.Value;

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

    // A search of peek in the file of the cursor: the cursor to what it found, the place just looked at (as a cursor
    // started there would be), so the next *e or select word works on it. Not while something is selected: a search
    // only looks, and does not let a selection go
    // ("line": the line found, given before the peek is shown, so the peek marks the cursor where it is now)
    private void CursorToSearch(string path, int line)
    {
        // (a selection that holds: kept as it is)
        if (SelectionNow(LinesNow) is not null || _cursor is not { } cursor || !FileOperations.SamePath(cursor.Path, path) || LinesNow(path) is not { Count: > 0 } lines) return;
        // (a selection that has changed: let go, as the cursor of it moves on; an undo can then not bring it back apart from
        // its cursor)
        _selection = null;
        _cursor = CursorAt(path, lines, StartOfCursor(path, lines, line));
    }

    // Where a cursor starts in a file that has none yet: at what the last search of peek found in the file (peek /storm,
    // /storm), else at the start of $line, or of the first line when the file has no line yet
    // ("at": the line to start at, else $line)
    private Place StartOfCursor(string path, List<string> lines, int? at = null)
    {
        var here = Math.Clamp(at ?? FileLine ?? 1, 1, lines.Count);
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
        // (where it starts: the line given; for select, the end of a selection that holds; after the cursor (the place the
        // cursor is at was found already); else the start of $line. Back: from the cursor, or $line)
        var start = new Place(FileLine ?? 1, 0);
        Place? cursorAt = _cursor is { } cursor && Here(cursor.Path) && IsAt(file.Lines, cursor) ? cursor.At : null;
        Place? selectionEnd = !forCursor && _selection is { } selection && Here(selection.Path) && Holds(selection, file.Lines) ? selection.End : null;
        var found = back
            ? FoundBefore(file.Lines, cursorAt ?? start, text)
            : FoundAfter(file.Lines, fromLine ?? selectionEnd ?? (cursorAt is { } at ? at with { Index = at.Index + 1 } : start), text);
        if (found is { } place) return (file.Item, file.File, file.Lines, place.Start, place.End);

        Error(Lang.F("No line with {0} in {1}", text, file.Item.Path));
        return null;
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
