using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// Lines made a Markdown list, or a list made another kind ("lines notes.md 4-9 bullets", "numbers", "tasks"), or the
/// markers taken off ("unlist"). Any task box stays (only unlist takes it off). A line that is a list item already has the marker replaced; a blank line is left as it
/// is; the indent of each line is kept, and "numbers" counts each indent on its own, as Markdown reads a list with items
/// under items. Pure: it does not touch a file or the console
/// </summary>
internal static partial class MarkdownLists
{
    /// <summary>
    /// The words of "lines" for lists
    /// </summary>
    internal static readonly string[] Kinds = ["bullets", "numbers", "tasks", "unlist"];

    /// <summary>
    /// The largest number of an item: Markdown takes at most 9 digits
    /// </summary>
    internal const int MaxNumber = 999_999_999;

    // A list item: the indent, the marker ("-", "*", "+", "1." or "1)"), any task box ("[ ]", "[x]") and the text
    [GeneratedRegex(@"^(?<indent>\s*)(?:[-*+]|[0-9]{1,9}[.)])(?:[ \t]+|$)(?:\[(?<box>[ xX])\](?:[ \t]+|$))?(?<text>.*)$")]
    private static partial Regex ItemPattern();

    /// <summary>
    /// The lines as the kind of list ("bullets", "numbers", "tasks" or "unlist"), the numbers from "start" at the first
    /// indent and from 1 under an item
    /// </summary>
    internal static List<string> Listed(IReadOnlyList<string> lines, string kind, int start = 1)
    {
        List<string> listed = [];
        // (the indents of the numbers counted, the outer first, each with the next number; the start number is given once,
        // to the first indent counted)
        List<(int Indent, int Next)> counts = [];
        var started = false;
        foreach (var line in lines)
        {
            if (line.Trim().Length == 0)
            {
                listed.Add(line);
                continue;
            }

            // (bullets and numbers keep any task box, "1. [x] item", so nothing ticked is lost, and the same word twice
            // changes nothing)
            var (indent, box, text) = Parts(line);
            var item = kind switch
            {
                "bullets" => indent + "- " + box + text,
                "tasks" => indent + "- " + (box.Length > 0 ? box : "[ ] ") + text,
                "numbers" => indent + NextNumber(indent.Length).ToString(CultureInfo.InvariantCulture) + ". " + box + text,
                _ => indent + text
            };
            // (an item with no text ends at its marker or box: "- [ ]", not "- [ ] ")
            listed.Add(text.Length == 0 && kind != "unlist" ? item.TrimEnd(' ') : item);
        }

        return listed;

        // The number of an item at an indent: on from the last item at that indent, and the deeper indents counted again
        int NextNumber(int indent)
        {
            counts.RemoveAll(count => count.Indent > indent);
            var at = counts.FindIndex(count => count.Indent == indent);
            if (at < 0)
            {
                counts.Add((indent, started ? 1 : start));
                started = true;
                at = counts.Count - 1;
            }

            // (past 9 digits the number stays: Markdown would not read it as an item)
            var number = counts[at].Next;
            counts[at] = (indent, Math.Min(number + 1, MaxNumber));
            return number;
        }
    }

    /// <summary>
    /// The place of the mark in the task box of a list item ("- [ ] Milk": the place of the blank), or -1 when the line
    /// has no task box. The same item as the lists take: shift! ticks it there
    /// </summary>
    internal static int TaskBoxAt(string line) =>
        ItemPattern().Match(line) is { Success: true } match && match.Groups["box"] is { Success: true } box ? box.Index : -1;

    // A line as its indent, any task box ("[ ] " or "[x] ", as it is; empty for none) and the text without the marker or
    // the box. A line that is no item has no box: "[ ] text" without a marker is text
    private static (string Indent, string Box, string Text) Parts(string line)
    {
        var match = ItemPattern().Match(line);
        if (match.Success)
        {
            var box = match.Groups["box"].Success ? "[" + match.Groups["box"].Value + "] " : string.Empty;
            return (match.Groups["indent"].Value, box, match.Groups["text"].Value);
        }

        var indent = line[..^line.TrimStart().Length];
        return (indent, string.Empty, line[indent.Length..]);
    }
}
