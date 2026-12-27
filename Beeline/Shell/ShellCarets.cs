namespace Beeline;

/// <summary>
/// The marks of the cursor and the selection in the lines print and peek show: the part of a line marked, the line of "^"
/// under it, and the styles of the window, with whether the selection still holds in the lines (worked out once for them)
/// </summary>
internal sealed partial class ShellSession
{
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
            // (only the line break after a line of the selection, the first one or an empty one among them: one ^ after it;
            // the last line ending at column 0: nothing of it)
            if (start == end) return start == line.Length && selection.End.Line > number ? (start, 0) : null;
            return (start, end - start);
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
    // ("Rows": false in a split, which marks the cursor and the selection in colors alone, with no line of "^")
    private readonly record struct CaretRows(string Path, bool Print, bool Held)
    {
        internal bool Rows { get; init; } = true;
    }

    // Where the lines of "^" go in the lines of a file, with whether the selection holds in them, worked out once
    private CaretRows CaretsIn(string path, IReadOnlyList<string> lines, bool print) => new(path, print, SelectionHoldsIn(path, lines));

    // The selection is in the file, and each line of it still has the part it selected: once for the lines shown, so a
    // selection that has changed marks none of them
    private bool SelectionHoldsIn(string path, IReadOnlyList<string> lines) =>
        _selection is { } selection && FileOperations.SamePath(selection.Path, path) && Holds(selection, lines);

    // The line of "^" under a line with the cursor or the selection: in a peek not with the blank space shown, and never
    // under a line wider than the window (CaretLine); "cutLast": the last line of a window, cut, which has none. Null: none
    private StyledLine? CaretUnder(CaretRows? carets, IReadOnlyList<string> lines, int number, int width, bool numbered, bool cutLast = false)
    {
        if (cutLast || carets is not { } of || !of.Rows || (!of.Print && (!Shell.PeekCarets || ShowStyledLine is null || _blanksShown))) return null;
        var line = lines[number - 1];
        return Marked(of.Path, number, line, of.Held) is { } marked ? CaretLine(line, number, width, marked, numbered) : null;
    }

    // A cursor after the last character of a line, or the line break of a selection there, in the window, with no line of
    // "^" under the line (wider than the window, peekcarets off, or a split): no character of the line can be shown in
    // reverse colors, so a blank after the line is (PeekLine), and the place shows also there
    private bool MarkAfterEnd(string line, (int Start, int Length)? marked, bool caretShown) =>
        ShowStyledLine is not null && !_blanksShown && !caretShown && marked is { Length: 0 } at && at.Start == line.Length;

    // The part of a line marked, where the lines of "^" go (CaretRows): null for none
    private (int Start, int Length)? MarkedIn(CaretRows? carets, IReadOnlyList<string> lines, int number) =>
        carets is { } of ? Marked(of.Path, number, lines[number - 1], of.Held) : null;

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
}
