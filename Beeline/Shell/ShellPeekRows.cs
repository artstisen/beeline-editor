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
    // the peek then has for itself
    private int? PeekRoom(string top, out bool fresh)
    {
        fresh = false;
        if (!Terminal || _runDepth > 0 || WindowSize?.Invoke() is not { Width: > 0, Height: > 2 } size) return null;
        // (below the lines where they are, "match 1 of 2, lines 3-17 of 40": in a narrow window on more than one row)
        var around = (BelowWidth + size.Width - 1) / size.Width + (Shell.Markers ? TextMetrics.RowsOf(TopMarker + top, size.Width) : 0);
        // (the last row is left for the pause, as for other output)
        var room = size.Height - 1 - around;
        fresh = Math.Max(1, _rows) > room / 2;
        return Math.Max(1, fresh ? room - 1 : room - Math.Max(1, _rows));
    }

    // The room kept for the line below a peek, also in a language with longer words
    private const int BelowWidth = 60;

    // A line of a peek: the margin with the number, and the text as it is shown. The line found has ">" in the margin.
    // Without numbers (the setting peeknumbers off) the text is after two blanks, so it is still told apart from the lines
    // around it
    private StyledLine PeekLine(IReadOnlyList<string> lines, string text, int number, int width, bool numbered, bool marked,
        SyntaxStyle[]? styles)
    {
        var margin = numbered ? number.ToString().PadLeft(width + 2) + "  " : "  ";
        if (marked) margin = ">" + margin[1..];
        var line = lines[number - 1];
        // (a last line without a line break has no "$"; the window shows the marks gray)
        return _blanksShown
            ? StyledLine.BlanksMarked(margin, line, Shell.TabSpaces, number < lines.Count || text.EndsWith('\n'))
            : StyledLine.Of(margin, line, TabsShown(line), styles, Shell.TabSpaces);
    }

    // The rows each line of a peek takes in the window ("cut": the rows of the last, when it is cut)
    private int[] RowsShown(IReadOnlyList<string> lines, string text, int first, int last, int width, bool numbered, int? cut)
    {
        if (WindowSize?.Invoke() is not { Width: > 0 } size) return [];
        var rows = new int[last - first + 1];
        for (var i = first; i <= last; i++)
        {
            var line = PeekLine(lines, text, i, width, numbered, false, null);
            line = line with { Text = ControlsAsMarks(line.Text) };
            if (i == last && cut is { } most) line = line.CutTo(most, size.Width, WrapsAtBlanks);
            rows[i - first] = line.RowCount(size.Width, WrapsAtBlanks);
        }

        return rows;
    }

    // The lines of a window of peek that there are rows for, from "first" (moved up to the end of the file when it is
    // past it, or on so a line found is in it): the first and the last, the rows of the last when it is cut, whether
    // there is more of the file below, and the last line seen to its end. Null: no line there
    private (int First, int Last, int? Cut, bool Below, int? Seen)? FitPeek(IReadOnlyList<string> lines, string text,
        int rows, int asked, int first, int mark, bool numbered, bool movable, bool bottom, bool middle)
    {
        if (WindowSize?.Invoke() is not { Width: > 0 } size) return null;
        // (the numbers as wide as the last of the lines can be, also when the window is moved on to the mark or the middle)
        var width = Math.Min(lines.Count, (long)Math.Max(first, Math.Max(mark, middle ? (lines.Count + 1) / 2 : 0)) + asked)
            .ToString().Length;
        Dictionary<int, int> counted = [];

        // (the first line of the window that ends at the end of the file, whole)
        var end = Above(lines.Count, rows - RowsTaken(lines.Count), Math.Max(1, lines.Count - asked + 1));
        if (bottom || (movable && first > end)) first = end;
        if (first > lines.Count) return null;
        if (middle) first = Math.Max(first, Above((lines.Count + 1) / 2, rows / 2, 1));
        if (mark >= first) first = Math.Max(first, Above(mark, rows - RowsTaken(mark), 1));

        var last = first;
        var used = RowsTaken(first);
        var most = Math.Min((long)first + asked - 1, lines.Count);
        while (last < most && used < rows) used += RowsTaken(++last);
        int? cut = used > rows ? rows - (used - RowsTaken(last)) : null;
        var below = last < lines.Count || (cut is not null && first < end);
        return (first, last, cut, below, below && cut is not null ? last - 1 : last);

        int RowsTaken(int number)
        {
            if (!counted.TryGetValue(number, out var count))
            {
                var line = PeekLine(lines, text, number, width, numbered, false, null);
                count = (line with { Text = ControlsAsMarks(line.Text) }).RowCount(size.Width, WrapsAtBlanks);
                counted[number] = count;
            }

            return count;
        }

        // The first line of those above a line (and not before "from") that fit in the room, the line included
        int Above(int line, int space, int from)
        {
            while (line > from && (space -= RowsTaken(line - 1)) >= 0) line--;
            return line;
        }
    }
}
