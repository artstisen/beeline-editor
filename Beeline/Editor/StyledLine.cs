namespace Beeline;

/// <summary>
/// A line written with the styles of its chars: a line of a file as a peek shows it ("  12  text", the margin and the
/// text of the file), or a row of help. The text written, where the styled text starts in it (after the margin), and
/// the style of each char from there (null: none). The window of Beeline colors the text by the styles (for a peek:
/// setting "syntaxcolors") and wraps a long line at a blank (setting "peekwrap"; a row of help always), with the rows
/// after the first lined up under the text; the text written is the same with or without the window
/// </summary>
internal sealed record StyledLine(string Text, int TextStart, SyntaxStyle[]? Styles)
{
    /// <summary>
    /// The bar of a peek beside the line, a char for each of its rows (PeekBar): the window draws it in the first column
    /// of the margin, and it is no part of the text. Empty: none
    /// </summary>
    internal string Bar { get; init; } = string.Empty;

    /// <summary>
    /// A line of a peek with what was searched for last in it, other than the line found: the window marks it with a gray
    /// ">" in the margin, which is no part of the text
    /// </summary>
    internal bool Match { get; init; }

    /// <summary>
    /// A cursor after the last char of the line, with no line of "^" under it: the window draws a blank in reverse colors
    /// after the text, which is no part of the text, and counts it in the rows (Drawn)
    /// </summary>
    internal bool MarkAfter { get; init; }

    /// <summary>
    /// The line as the window draws it: with MarkAfter, a blank in the style of the selection after the text
    /// </summary>
    internal StyledLine Drawn => MarkAfter
        ? this with { Text = Text + " ", Styles = [.. Styles ?? new SyntaxStyle[Text.Length - TextStart], SyntaxStyle.Selected], MarkAfter = false }
        : this;

    /// <summary>
    /// A row of help: the char where what the command does starts, after the command and the blanks that line it up.
    /// The row is always broken at a blank when it is wider than the window, and the rows after the first are lined up
    /// under that char. In a window with less than HangingRoom cells for it, the command has the first row alone, and
    /// what it does goes on below it, 2 blanks further in. Null: a line of a peek
    /// </summary>
    internal int? Hanging { get; init; }

    /// <summary>
    /// The fewest cells beside the command for what a row of help tells (see Hanging)
    /// </summary>
    private const int HangingRoom = 20;

    // How much further in than the command what it does goes on, in a narrow window (see Hanging)
    private const int HangingIndent = 2;

    /// <summary>
    /// Broken at blanks whatever the setting: a row of help
    /// </summary>
    internal bool AlwaysWraps => Hanging is not null;

    /// <summary>
    /// The rows of the line in a window "width" cells wide: the start and end (chars of Text) of each, from TextStart
    /// on (the first row also has the margin before it). Rows after the first start with as many blanks as the margin
    /// is wide (Indent), so the text is lined up; a line is broken after the last blank that fits, or else where the
    /// row is full
    /// </summary>
    internal IReadOnlyList<(int Start, int End)> Rows(int width)
    {
        var margin = Indent(width);
        var first = Math.Max(1, width - TextMetrics.WidthOfRange(Text, 0, TextStart));
        // (a row of help in a narrow window: the command alone, then what it does below it)
        if (Hanging is { } hanging && !HangsBeside(width))
        {
            var command = Text[..hanging].TrimEnd().Length;
            var room = Math.Max(1, width - margin);
            if (command <= TextStart) return Broken(hanging, room, room, Text.Length);
            // (a command wider than the window too: broken at a blank)
            return [.. Broken(TextStart, first, room, command), .. Broken(hanging, room, room, Text.Length)];
        }

        return Broken(TextStart, first, Math.Max(1, width - margin), Text.Length);
    }

    // The text from "start" up to "stop" broken into rows: "first" cells in the first, "rest" in the others
    private List<(int Start, int End)> Broken(int start, int first, int rest, int stop)
    {
        List<(int, int)> rows = [];
        var room = first;
        while (true)
        {
            // The chars that fit in the room of the row, and the end of the last blank among them
            var (end, used, afterBlank) = (start, 0, -1);
            while (end < stop)
            {
                var length = TextMetrics.ElementLength(Text, end);
                var cells = TextMetrics.Width(Text, end, length);
                if (used + cells > room) break;
                used += cells;
                end += length;
                if (Text[end - 1] == ' ') afterBlank = end;
            }

            if (end >= stop)
            {
                rows.Add((start, stop));
                return rows;
            }

            // (an element wider than the room, as several emoji joined: broken between its characters, as the window
            // writes it. At least one char a row, also a char wider than the room)
            if (end == start) end += TextMetrics.StartLength(Text, end, TextMetrics.ElementLength(Text, end), room);
            else if (afterBlank > start) end = afterBlank;
            rows.Add((start, end));
            start = end;
            room = rest;
        }
    }

    // A row of help with room enough beside the command for what it tells
    private bool HangsBeside(int width) =>
        Hanging is { } hanging && width - TextMetrics.WidthOfRange(Text, 0, hanging) >= HangingRoom;

    /// <summary>
    /// How many rows the line takes in a window "width" cells wide: broken at blanks (wrap), or where a row is full
    /// </summary>
    internal int RowCount(int width, bool wrap) =>
        MarkAfter ? Drawn.RowCount(width, wrap) : wrap || AlwaysWraps ? Rows(width).Count : TextMetrics.RowsOf(Text, width);

    /// <summary>
    /// The line cut to a number of rows, with "…" at the end of the last of them (the line as it is when it fits)
    /// </summary>
    internal StyledLine CutTo(int rows, int width, bool wrap)
    {
        wrap |= AlwaysWraps;
        if (RowCount(width, wrap) <= rows) return this;
        // (a line that fits without the blank after it: whole, without the blank, rather than cut)
        if (MarkAfter && (this with { MarkAfter = false }).RowCount(width, wrap) <= rows) return this with { MarkAfter = false };
        // The places it can be cut at, between the chars as they are shown (a char of several stays whole): from the
        // end of what fits, back to where there is room for the "…"
        var (from, to) = wrap ? Rows(width)[rows - 1] : (TextStart, Text.Length);
        List<int> ends = [];
        var cells = TextMetrics.WidthOfRange(Text, 0, from);
        for (var end = from; end < to && (wrap || cells <= rows * width);)
        {
            ends.Add(end);
            var length = TextMetrics.ElementLength(Text, end);
            cells += TextMetrics.Width(Text, end, length);
            end += length;
        }

        if (wrap) ends.Add(to);
        for (var i = ends.Count - 1; i > 0; i--)
        {
            var cut = Cut(ends[i]);
            if (cut.RowCount(width, wrap) <= rows) return cut;
        }

        return Cut(from);

        StyledLine Cut(int end) => new(Text[..end] + "…", TextStart,
            Styles is null ? null : [.. Styles[..(end - TextStart)], SyntaxStyle.Comment])
        // (a row of help cut before the column of what the command does: no longer a row with one)
        { Bar = Bar, Match = Match, Hanging = Hanging is { } hanging && hanging <= end ? Hanging : null };
    }

    /// <summary>
    /// The blanks before the rows after the first: as wide as the margin, but none in a window too narrow for that
    /// (where the margin would take half the row or more). A row of help: up to what the command does, or, in a narrow
    /// window, 2 blanks further in than the command (see Hanging)
    /// </summary>
    internal int Indent(int width)
    {
        var margin = TextMetrics.WidthOfRange(Text, 0, Hanging is { } hanging && HangsBeside(width) ? hanging : TextStart);
        if (Hanging is not null && !HangsBeside(width)) margin += HangingIndent;
        return margin * 2 < width || (Hanging is not null && HangsBeside(width)) ? margin : 0;
    }

    /// <summary>
    /// A line of a file with its blank space shown ("peek -w", TextMetrics.BlanksMarked), the marks styled as a comment,
    /// so the window shows them gray and a "." of the text stays apart from a space marked "."
    /// </summary>
    /// <param name="margin">What goes before the text: the number of the line, or blanks</param>
    /// <param name="line">The line of the file</param>
    /// <param name="tabSize">How far apart the tab stops are</param>
    /// <param name="lineBreak">True when the line ends with a line break, marked "$"</param>
    internal static StyledLine BlanksMarked(string margin, string line, int tabSize, bool lineBreak)
    {
        var shown = TextMetrics.BlanksMarked(line, tabSize, lineBreak);
        var columns = TextMetrics.Columns(line, tabSize);
        List<SyntaxStyle> styles = new(shown.Length);
        for (var i = 0; i < line.Length;)
        {
            var length = TextMetrics.ElementLength(line, i);
            // (as BlanksMarked: a tab up to the next tab stop, other blank space as wide as it is, the rest as it is)
            var (count, style) = line[i] == '\t'
                ? (tabSize - columns[i] % tabSize, SyntaxStyle.Comment)
                : char.IsWhiteSpace(line[i])
                    ? (Math.Max(1, TextMetrics.Width(line, i, length)), SyntaxStyle.Comment)
                    : (length, SyntaxStyle.None);
            styles.AddRange(Enumerable.Repeat(style, count));
            i += length;
        }

        if (lineBreak) styles.Add(SyntaxStyle.Comment);
        // (a line it does not count the same way, as a blank space of several chars: shown without the gray)
        return new StyledLine(margin + shown, margin.Length, styles.Count == shown.Length ? [.. styles] : null);
    }

    /// <summary>
    /// A line of a file as a peek shows it, with the styles of its text: the styles of the line (one for each char,
    /// from SyntaxHighlighter) are taken along to the text shown, where a tab is blanks up to the next tab stop
    /// </summary>
    /// <param name="margin">What goes before the text: the number of the line, or blanks</param>
    /// <param name="line">The line of the file</param>
    /// <param name="shown">The line as it is shown (its tabs as blanks, TextMetrics.TabsAsBlanks)</param>
    /// <param name="styles">The style of each char of the line, or null</param>
    /// <param name="tabSize">How far apart the tab stops are</param>
    internal static StyledLine Of(string margin, string line, string shown, SyntaxStyle[]? styles, int tabSize)
    {
        if (styles is null || styles.Length != line.Length) return new StyledLine(margin + shown, margin.Length, null);
        if (shown.Length == line.Length) return new StyledLine(margin + shown, margin.Length, styles);
        // (each blank of a tab gets the style of the tab: as many as the tab takes up to the next tab stop)
        var columns = TextMetrics.Columns(line, tabSize);
        var spread = new SyntaxStyle[shown.Length];
        var at = 0;
        for (var i = 0; i < line.Length && at < shown.Length; i++)
        {
            var count = line[i] == '\t' ? tabSize - columns[i] % tabSize : 1;
            count = Math.Min(count, shown.Length - at);
            Array.Fill(spread, styles[i], at, count);
            at += count;
        }

        return new StyledLine(margin + shown, margin.Length, spread);
    }
}
