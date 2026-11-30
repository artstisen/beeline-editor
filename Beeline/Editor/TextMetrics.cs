using System.Globalization;
using System.Text;
using AsciiCanvas;

namespace Beeline;

/// <summary>
/// Helpers for working with text as it is seen on screen: a "text element" is what the user perceives
/// as one character (it can be several chars, like a letter with combining marks or an emoji), and its
/// width is the number of terminal cells it occupies.
/// </summary>
internal static class TextMetrics
{
    // Chars below this value are never combined with the char before them
    private const char FirstCombiningChar = '̀';

    /// <summary>
    /// The length (in chars) of the text element starting at index
    /// </summary>
    internal static int ElementLength(string s, int index)
    {
        if (s[index] < FirstCombiningChar && (index + 1 == s.Length || s[index + 1] < FirstCombiningChar))
        {
            return 1;
        }

        return StringInfo.GetNextTextElementLength(s, index);
    }

    /// <summary>
    /// Where the text element a char is in starts
    /// </summary>
    internal static int ElementStart(string s, int index)
    {
        var start = 0;
        while (start < index && start + ElementLength(s, start) is var next && next <= index) start = next;
        return start;
    }

    /// <summary>
    /// The length (in chars) of the text element ending just before index
    /// </summary>
    internal static int PreviousElementLength(string s, int index)
    {
        if (index <= 0) return 0;
        if (s[index - 1] < FirstCombiningChar) return 1;
        // Go back to a char that is known to start an element and walk forward from there
        var start = index - 1;
        while (start > 0 && s[start] >= FirstCombiningChar)
        {
            start--;
        }

        while (start < index)
        {
            var length = ElementLength(s, start);
            if (start + length >= index) return index - start;
            start += length;
        }

        return 1;
    }

    /// <summary>
    /// The number of terminal cells used by the text element at index
    /// </summary>
    internal static int Width(string s, int index, int length)
    {
        if (length == 1 && s[index] < FirstCombiningChar) return 1; // Control characters are displayed as a blank space
        // (the window writes the characters of an element one after the other, each as wide as it is)
        var cells = 0;
        foreach (var rune in s.AsSpan(index, length).EnumerateRunes()) cells += CharWidth.Of(rune);
        return cells;
    }

    /// <summary>
    /// The length (in chars) of the start of a text element that fits in a number of cells: at least one character, with
    /// those that take no cell after it
    /// </summary>
    internal static int StartLength(string s, int index, int length, int cells)
    {
        var (taken, used) = (0, 0);
        foreach (var rune in s.AsSpan(index, length).EnumerateRunes())
        {
            var width = CharWidth.Of(rune);
            if (taken > 0 && used + width > cells) break;
            used += width;
            taken += rune.Utf16SequenceLength;
        }

        return taken;
    }

    /// <summary>
    /// The number of terminal cells used by the chars from start and up to (not including) end
    /// </summary>
    internal static int WidthOfRange(string s, int start, int end)
    {
        var cells = 0;
        while (start < end)
        {
            var length = ElementLength(s, start);
            cells += Width(s, start, length);
            start += length;
        }

        return cells;
    }

    /// <summary>
    /// How many rows a text takes in a window "width" cells wide, going on where a row is full (a character of two cells
    /// with one left goes on the next row)
    /// </summary>
    internal static int RowsOf(string s, int width)
    {
        var (rows, column) = (1, 0);
        foreach (var rune in s.EnumerateRunes())
        {
            var cells = Rune.IsControl(rune) ? 1 : CharWidth.Of(rune);
            if (column + cells > width && column > 0) (rows, column) = (rows + 1, 0);
            column += cells;
        }

        return rows;
    }

    internal static int WidthOf(string s)
    {
        return WidthOfRange(s, 0, s.Length);
    }

    /// <summary>
    /// A text (a path) that fits in a number of terminal cells: as it is, or its end with "..." in front of it.
    /// Wide characters count as two cells, and a character (or emoji) is never split
    /// </summary>
    internal static string KeepEnd(string s, int cells)
    {
        // For the screen: control characters are blank spaces
        if (WidthOf(s) <= cells) return ControlsAsBlanks(s);
        var dots = cells > 3 ? "..." : string.Empty;
        return dots + ControlsAsBlanks(EndPart(s, cells - dots.Length));
    }

    /// <summary>
    /// The start of a text that fits in a number of terminal cells (a character is never split)
    /// </summary>
    internal static string StartPart(string s, int cells)
    {
        var end = 0;
        var used = 0;
        while (end < s.Length)
        {
            var length = ElementLength(s, end);
            var width = Width(s, end, length);
            if (used + width > cells) break;
            used += width;
            end += length;
        }

        return s[..end];
    }

    /// <summary>
    /// The end of a text that fits in a number of terminal cells (a character is never split)
    /// </summary>
    internal static string EndPart(string s, int cells)
    {
        var start = s.Length;
        var used = 0;
        while (start > 0)
        {
            var length = PreviousElementLength(s, start);
            var width = Width(s, start - length, length);
            if (used + width > cells) break;
            used += width;
            start -= length;
        }

        return s[start..];
    }

    /// <summary>
    /// The column (from 0) a part of a line ends at, with a tab going on to the next tab stop ("tabSize" apart,
    /// counted from the start of the line) and the other characters as wide as they are shown
    /// </summary>
    private static int ColumnAt(string s, int end, int tabSize)
    {
        var column = 0;
        for (var i = 0; i < end;)
        {
            var length = ElementLength(s, i);
            column += s[i] == '\t' ? tabSize - column % tabSize : Width(s, i, length);
            i += length;
        }

        return column;
    }

    /// <summary>
    /// The column (from 0) at each place of a line (from 0 to its length), as ColumnAt gives it: counted once, for a
    /// line measured many times (the line reader). A place inside a character of two chars has the column of its start
    /// </summary>
    internal static int[] Columns(string s, int tabSize)
    {
        var columns = new int[s.Length + 1];
        var column = 0;
        for (var i = 0; i < s.Length;)
        {
            var length = ElementLength(s, i);
            for (var j = i; j < i + length; j++) columns[j] = column;
            column += s[i] == '\t' ? tabSize - column % tabSize : Width(s, i, length);
            i += length;
        }

        columns[s.Length] = column;
        return columns;
    }

    // How a part of a line is written with its tabs up to the tab stops: as it is shown (the other control characters
    // as a blank), as it is stored (the rest as it is), or with the blank space marked ("peek -w")
    private enum TabView
    {
        Shown,
        Stored,
        Marked
    }

    // A part of a line (start to end) with each tab as blanks up to the next tab stop, counted from the start of the line
    // ("tabSize" apart), the rest as the view says. Each character keeps its width, so nothing after it moves
    private static string Expanded(string s, int start, int end, int tabSize, TabView view)
    {
        var builder = new StringBuilder(end - start + 8);
        var column = ColumnAt(s, start, tabSize);
        for (var i = start; i < end;)
        {
            var length = ElementLength(s, i);
            var width = s[i] == '\t' ? tabSize - column % tabSize : Width(s, i, length);
            if (s[i] == '\t')
            {
                builder.Append(view == TabView.Marked ? '>' : ' ').Append(' ', width - 1);
            }
            else if (view == TabView.Stored)
            {
                builder.Append(s, i, length);
            }
            else if (view == TabView.Marked && char.IsWhiteSpace(s[i]))
            {
                // (a space as ".", other blank space, as a no-break space, as "·": as wide as it is)
                builder.Append(s[i] == ' ' ? '.' : '·').Append(' ', Math.Max(0, width - 1));
            }
            else
            {
                builder.Append(ControlsAsBlanks(s, i, i + length));
            }

            column += width;
            i += length;
        }

        return builder.ToString();
    }

    /// <summary>
    /// A part of a line as it is shown: each tab as blanks up to the next tab stop (counted from the start of the line,
    /// "tabSize" apart), the other control characters as a blank
    /// </summary>
    internal static string TabsAsBlanks(string s, int start, int end, int tabSize) =>
        s.IndexOf('\t', start, end - start) < 0
            ? ControlsAsBlanks(s, start, end)
            : Expanded(s, start, end, tabSize, TabView.Shown);

    /// <summary>
    /// A whole line as it is shown, its tabs as blanks up to the tab stops
    /// </summary>
    internal static string TabsAsBlanks(string s, int tabSize) => TabsAsBlanks(s, 0, s.Length, tabSize);

    /// <summary>
    /// A line with the tabs from start to end made blanks up to the next tab stop (counted from the start of the line,
    /// "tabSize" apart), the rest as it is: the line as it is put in a file. The tabs before start and after end stay
    /// </summary>
    internal static string TabsToBlanks(string s, int start, int end, int tabSize) =>
        s.IndexOf('\t', start, end - start) < 0
            ? s
            : s[..start] + Expanded(s, start, end, tabSize, TabView.Stored) + s[end..];

    /// <summary>
    /// A line with each tab made blanks up to the next tab stop, the rest as it is
    /// </summary>
    internal static string TabsToBlanks(string s, int tabSize) => TabsToBlanks(s, 0, s.Length, tabSize);

    /// <summary>
    /// A line with its blank space shown ("peek -w"): a space as ".", a tab as ">" and blanks up to the next tab stop
    /// (counted from the start of the line, "tabSize" apart), other blank space (a no-break space ...) as "·", and the
    /// end of the line as "$" ("lineBreak": a last line without a line break has none). Each mark takes the place of
    /// what it marks, so nothing moves; other control characters are a blank
    /// </summary>
    internal static string BlanksMarked(string s, int tabSize, bool lineBreak = true) =>
        Expanded(s, 0, s.Length, tabSize, TabView.Marked) + (lineBreak ? "$" : string.Empty);

    /// <summary>
    /// The text to write to the terminal (control characters are shown as blank spaces): a text that comes from
    /// outside (a file name, text yanked from a file) must never send its own escape codes to the terminal
    /// </summary>
    internal static string ControlsAsBlanks(string s) => ControlsAsBlanks(s, 0, s.Length);

    /// <summary>
    /// The text to write to the terminal for a part of a line (control characters are shown as blank spaces)
    /// </summary>
    internal static string ControlsAsBlanks(string s, int start, int end)
    {
        var needsReplacing = false;
        for (var i = start; i < end; i++)
        {
            if (!char.IsControl(s[i])) continue;
            needsReplacing = true;
            break;
        }

        if (!needsReplacing) return s.Substring(start, end - start);
        var builder = new StringBuilder(end - start);
        for (var i = start; i < end; i++)
        {
            builder.Append(char.IsControl(s[i]) ? ' ' : s[i]);
        }

        return builder.ToString();
    }

}
