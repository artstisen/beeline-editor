namespace Beeline;

/// <summary>
/// The rows of a peek: how many lines of a file there is room for in the window, where a long line takes several rows,
/// so a peek never goes past the window (and waits there for a key) while you move around the file
/// </summary>
internal sealed partial class ShellSession
{
    // What the height of a window of peek is: at most as many rows (the setting peeklines, "peek = 20"), lines that
    // were given ("peek notes.md 17-22", a window brought back), or the room there is (the setting peeklines auto)
    private enum PeekSize
    {
        Lines,
        Rows,
        Auto
    }

    private static PeekSize DefaultPeekSize => Shell.PeekLinesAuto ? PeekSize.Auto : PeekSize.Rows;

    // What the height of the window of the last peek is
    private PeekSize _peekSize = PeekSize.Lines;

    // The lines the last peek showed, when the rows had no room for all of its window (null: all shown)
    private int? _peekShownLines;

    // The rows the last peek was given (null: not in a window, or lines that were given)
    private int? _peekRows;

    // The last line of the last peek seen to its end (null: the last of its window)
    private int? _peekSeen;

    // The rows there are for the lines of a peek, after what is written already (the command, a message) and its
    // markers. Null: not in a window, or in a script (its peeks are as many lines in any window, and so is $peek)
    // "fresh": little room is left below what is written already (less than half a page): the room of a whole page, which
    // the peek then has for itself.
    private int? PeekRoom(string top, out bool fresh)
    {
        fresh = false;
        if (!Terminal || _runDepth > 0 || WindowSize?.Invoke() is not { Width: > 0, Height: > 2 } size) return null;
        // (below the lines where they are, "match 1 of 2, lines 3-17 of 40": in a narrow window on more than one row)
        // (and above them the name of the file, broken at blanks as the window breaks it)
        var around = TextMetrics.RowsOf(BelowMarker + Lang.F("match {0} of {1}, lines {2}-{3} of {4}", 99999, 99999, 99999, 99999, 99999), size.Width) +
                     (Shell.Markers ? new StyledLine(Buffers.Shown(TopMarker + top), 0, null).RowCount(size.Width, WrapsAtBlanks) : 0);
        // (the last row is left for the pause, as for other output)
        var room = size.Height - 1 - around;
        fresh = Math.Max(1, _rows) > room / 2;
        return Math.Max(1, fresh ? room - 1 : room - Math.Max(1, _rows));
    }

    // The margin before a line of a peek or print: the number, as wide as the widest, and two blanks; two blanks alone
    // without numbers, or in a window as narrow as the numbers, with no room for the text
    private string NumberMargin(int number, int width, bool numbered)
    {
        var margin = numbered ? number.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(width + 2) + "  " : "  ";
        return WindowSize?.Invoke() is { Width: > 0 } size && size.Width < margin.Length + 2 ? "  " : margin;
    }

    // A line of a peek: the margin with the number, and the text as it is shown. The line found has ">" in the margin.
    // Without numbers (the setting peeknumbers off) the text is after two blanks, so it is still told apart from the lines
    // around it
    private StyledLine PeekLine(IReadOnlyList<string> lines, string text, int number, int width, bool numbered, bool marked,
        SyntaxStyle[]? styles, bool markAfter = false)
    {
        var margin = NumberMargin(number, width, numbered);
        if (marked) margin = ">" + margin[1..];
        var line = lines[number - 1];
        // ("markAfter": the window draws a blank after the line in reverse colors, where the cursor is: MarkAfterEnd)

        // (a last line without a line break has no "$"; the window shows the marks gray)
        return _blanksShown
            ? StyledLine.BlanksMarked(margin, line, Shell.TabSpaces, number < lines.Count || text.EndsWith('\n'))
            : StyledLine.Of(margin, line, TabsShown(line), styles, Shell.TabSpaces) with { MarkAfter = markAfter };
    }

    // The styles of a line with what a search found in it painted over them (SyntaxStyle.Match), each match of the line
    // in full ("storm*night" from storm to night), for the window. A line without a match, or one the search took too
    // long on, keeps the styles it has; a match of no chars ("^") colors nothing
    private static SyntaxStyle[]? WithMatches(string line, SyntaxStyle[]? styles, System.Text.RegularExpressions.Regex pattern)
    {
        System.Text.RegularExpressions.Match[] found;
        try
        {
            found = [.. pattern.Matches(line).Where(match => match.Length > 0)];
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
        {
            return styles;
        }

        return found.Length == 0 ? styles : Painted(line, styles, found.Select(match => (match.Index, match.Index + match.Length)), SyntaxStyle.Match);
    }

    // The styles of a line with parts of it (from start to end) painted over them in a style: what a search found, the words
    // not in the dictionaries of spell. A copy: the styles of the highlighter are not changed. A part past the end is left out
    private static SyntaxStyle[] Painted(string line, SyntaxStyle[]? styles, IEnumerable<(int Start, int End)> parts, SyntaxStyle style)
    {
        var painted = styles is { } given && given.Length == line.Length ? (SyntaxStyle[])given.Clone() : new SyntaxStyle[line.Length];
        foreach (var (start, end) in parts)
        {
            if (start >= 0 && end <= line.Length && end > start) Array.Fill(painted, style, start, end - start);
        }

        return painted;
    }

    // The rows each line of a peek takes in the window, and the line of "^" under a line with the cursor or the selection
    // ("cut": the rows of the last, when it is cut, which has no line of "^"; "carets": where the lines of "^" go, null: none)
    private int[] RowsShown(IReadOnlyList<string> lines, string text, int first, int last, int width, bool numbered, int? cut,
        CaretRows? carets)
    {
        if (WindowSize?.Invoke() is not { Width: > 0 } size) return [];
        var rows = new int[last - first + 1];
        for (var i = first; i <= last; i++)
        {
            var caretRows = CaretRowsOf(carets, lines, i, width, numbered, i == last && cut is not null);
            var line = PeekLine(lines, text, i, width, numbered, false, null, MarkAfterEnd(lines[i - 1], MarkedIn(carets, lines, i), caretRows > 0));
            line = line with { Text = ControlsAsMarks(line.Text) };
            if (i == last && cut is { } most) line = line.CutTo(most, size.Width, WrapsAtBlanks);
            rows[i - first] = line.RowCount(size.Width, WrapsAtBlanks) + caretRows;
        }

        return rows;
    }

    // Where a window of a peek goes: from a line ("Movable": it can be moved up to the end of the file), a place of the file
    // (the middle, the bottom), or with some lines in the middle ("Around"). "Into": a line that must be in it (a line
    // found), so it is moved on when the rows before are too many
    private readonly record struct PeekStart(int First, bool Movable, PeekPlace? Place, (int First, int Last)? Around, int Into);

    // The lines of a window of peek that there are rows for, of as many lines as asked for: the first and the last, the
    // rows of the last when it is cut, whether there is more of the file below, the last line seen to its end, and how wide
    // the numbers are: the rows are counted with numbers as wide as they are shown (as a wider margin can take more rows,
    // and in a narrow window fewer). Null: no line there
    // ("carets": where a line of "^" under the cursor or the selection takes a row; null: none)
    private (int First, int Last, int? Cut, bool Below, int? Seen, int Width)? FitPeek(IReadOnlyList<string> lines, string text,
        int rows, int asked, PeekStart start, bool numbered, CaretRows? carets)
    {
        for (var width = DigitsOf(Math.Min(start.First, lines.Count)); ; width++)
        {
            var fit = FitPeek(lines, text, rows, asked, start, numbered, width, carets);
            if (fit is not { } fitted) return null;
            if (DigitsOf(fitted.Last) <= width) return (fitted.First, fitted.Last, fitted.Cut, fitted.Below, fitted.Seen, width);
        }
    }

    private static int DigitsOf(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;

    // (with numbers of a width)
    private (int First, int Last, int? Cut, bool Below, int? Seen)? FitPeek(IReadOnlyList<string> lines, string text,
        int rows, int asked, PeekStart start, bool numbered, int width, CaretRows? carets)
    {
        if (WindowSize?.Invoke() is not { Width: > 0 } size) return null;
        Dictionary<int, int> counted = [];

        var first = start.First;
        var into = Math.Min(start.Into, lines.Count);
        // (the first line of the window that ends at the end of the file, whole)
        var end = Above(lines.Count, rows - RowsTaken(lines.Count), Math.Max(1, lines.Count - asked + 1));
        if (start.Place == PeekPlace.Bottom || (start.Movable && first > end)) first = end;
        if (first > lines.Count) return null;
        if (start.Place == PeekPlace.Middle) first = Math.Max(first, Above((lines.Count + 1) / 2, rows / 2, 1));
        // (the lines in the middle, when they all fit; at the end of the file the window is full. Else the last of them, with
        // none below)
        var most = int.MaxValue;
        if (start.Around is { } around)
        {
            into = Math.Min(around.Last, lines.Count);
            var taken = RowsBetween(around.First, into);
            first = Math.Min(end, Centered(around.First, rows - taken));
            if (taken > rows) most = into;
        }

        if (into >= first) first = Math.Max(first, Above(into, rows - RowsTaken(into), 1));

        var last = first;
        var used = RowsTaken(first);
        most = (int)Math.Min(Math.Min((long)first + asked - 1, lines.Count), most);
        while (last < most && used < rows) used += RowsTaken(++last);
        int? cut = used > rows ? rows - (used - RowsTaken(last)) : null;
        // (a last line with room for the text but not the line of "^" under it, or the blank after it, is shown whole,
        // without them: not cut, so nothing more is told at the end of the file)
        var whole = cut is { } left && left >= TextRows(last);
        var below = last < lines.Count || (cut is not null && !whole && first < end);
        return (first, last, cut, below, below && cut is not null && !whole ? last - 1 : last);

        // (the rows of the text of a line alone)
        int TextRows(int number)
        {
            var line = PeekLine(lines, text, number, width, numbered, false, null);
            return (line with { Text = ControlsAsMarks(line.Text) }).RowCount(size.Width, WrapsAtBlanks);
        }

        int RowsTaken(int number)
        {
            if (!counted.TryGetValue(number, out var count))
            {
                var caretRows = CaretRowsOf(carets, lines, number, width, numbered);
                var line = PeekLine(lines, text, number, width, numbered, false, null, MarkAfterEnd(lines[number - 1], MarkedIn(carets, lines, number), caretRows > 0));
                count = (line with { Text = ControlsAsMarks(line.Text) }).RowCount(size.Width, WrapsAtBlanks) + caretRows;
                counted[number] = count;
            }

            return count;
        }

        // The rows some lines take together (more than there are: as many as tell it)
        int RowsBetween(int from, int to)
        {
            var sum = 0;
            for (var number = from; number <= to && sum <= rows; number++) sum += RowsTaken(number);
            return sum;
        }

        // The first line of a window with a line at the half of the rows left (the odd row below it): one line more above
        // it when that is nearer, as a line above is never cut
        int Centered(int line, int left)
        {
            var top = Above(line, left / 2, 1);
            if (top == 1) return top;
            var above = RowsBetween(top, line - 1);
            var more = above + RowsTaken(top - 1);
            return Math.Abs(left - 2 * more) < Math.Abs(left - 2 * above) ? top - 1 : top;
        }

        // The first line of those above a line (and not before "from") that fit in the room, the line included
        int Above(int line, int space, int from)
        {
            while (line > from && (space -= RowsTaken(line - 1)) >= 0) line--;
            return line;
        }
    }
}
