using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// Places in the lines of a file, for the cursor and the selection: a step of characters, words or lines, the start of the
/// next word, a column and the place of a char at it, a text searched for on or back, and the text between two places.
/// Pure: they take the lines and give a place, and know nothing of the cursor or the selection kept
/// </summary>
internal sealed partial class ShellSession
{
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

    // The text from a place to a place, the lines joined with "\n"
    private static string TextBetween(IReadOnlyList<string> lines, Place start, Place end) => start.Line == end.Line
        ? lines[start.Line - 1][start.Index..end.Index]
        : string.Join("\n", [lines[start.Line - 1][start.Index..], .. lines.Skip(start.Line).Take(end.Line - start.Line - 1),
            lines[end.Line - 1][..end.Index]]);

    // A place where a character starts, or the end of the line
    private static bool IsBoundary(string line, int index) => index == line.Length || TextMetrics.ElementStart(line, index) == index;

    // A place is in the lines, at the start of a character (never in the middle of an emoji, or of a letter with an accent)
    private static bool IsIn(IReadOnlyList<string> lines, Place at) =>
        at.Line >= 1 && at.Line <= lines.Count && at.Index <= lines[at.Line - 1].Length &&
        IsBoundary(lines[at.Line - 1], at.Index);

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
}
