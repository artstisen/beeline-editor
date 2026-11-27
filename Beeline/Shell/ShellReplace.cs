namespace Beeline;

/// <summary>
/// "replace": a text replaced everywhere in a file ("replace chapter-3.md Maren Marit"), with the letter case as typed,
/// or any letter case ("-i"); "-n" shows what would change, and typed at a terminal asks then whether to replace (No
/// first). In a script of the tests "-n" only shows, and never writes (not even with yes). Within lines: a text
/// with a line break cannot be typed. The lines changed are shown (at most as many as peek shows), and how many were
/// replaced in how many lines.
/// As the other commands that change text: only a file in UTF-8 and not one Beeline uses, the line endings and byte
/// order mark kept, one step for undo, and the paths logged, never the texts
/// </summary>
internal sealed partial class ShellSession
{
    // The options of replace, before the file
    // (internal: Tab completes them)
    internal static readonly string[] ReplaceOptions = ["-n", "-i", "-x"];

    // Lines as lines and shift take them by number: "4", "+4", "4-6", "4,7,9-10" (ASCII digits, as lines takes them)
    [System.Text.RegularExpressions.GeneratedRegex(@"^\+?[0-9]+(-[0-9]+)?(,[0-9]+(-[0-9]+)?)*$")]
    private static partial System.Text.RegularExpressions.Regex LinesNumbers();

    /// <summary>
    /// The words of "replace" in which a $name puts in a path (made one word): the options and the file. The texts
    /// after them are put in as they are
    /// </summary>
    internal static int ReplaceWords(string argument) =>
        Words(argument).TakeWhile(word => word.StartsWith('-') && word.Length > 1).Count() + 1;

    // "replace [-n] [-i] file|n old new"
    private void Replace(string argument)
    {
        var words = Words(argument);
        var (show, anyCase, expression) = (false, false, false);
        while (words.Count > 0 && words[0].StartsWith('-') && words[0].Length > 1)
        {
            if (!ReplaceOptions.Contains(words[0]))
            {
                Error(Lang.F("Not taken: {0} (-n: only show what would change, -i: any letter case, -x: a regular expression)", words[0]));
                return;
            }

            if (words[0] == "-n") show = true;
            else if (words[0] == "-x") expression = true;
            else anyCase = true;
            words.RemoveAt(0);
        }

        if (words.Count != 3 || words[1].Length == 0)
        {
            // ("replace notes.md 2-5 old new": lines given, as lines takes them)
            if (words.Count == 4 && LinesNumbers().IsMatch(words[1]))
                Error(Lang.T("replace works on the whole file: lines notes.md 2-5 replace old new works on lines"));
            else Error(Lang.T("Give the file, the text and what replaces it: replace notes.md draft final"));
            return;
        }

        if (FileWord(words[0]) is not { } fileWord) return;

        var (text, replacement) = (words[1], words[2]);
        // "-x": the text a regular expression (letter case as typed, or any with -i), "\1" its groups in the new text
        System.Text.RegularExpressions.Regex? pattern = null;
        if (expression)
        {
            if (ExpressionAndReplacement(text, replacement, anyCase) is not { } made) return;
            (pattern, replacement) = made;
        }

        if (EditableFile(fileWord) is not { } editable) return;
        var (item, file) = editable;
        var comparison = anyCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var lines = LinesOfText(file.Text);
        if (ReplacedLines(lines, pattern, text, replacement, comparison) is not { } replaced) return;
        var (changed, count) = replaced;

        // (nothing changed: the text is not there, or is as the new text already, "-i")
        if (count == 0 && !lines.Any(line => pattern is not null ? FileSearch.Matches(pattern, line) : line.Contains(text, comparison)))
        {
            Line(Lang.F("No {0} in {1}", text, Path.GetFileName(item.Path)));
            return;
        }

        if (changed.Count == 0)
        {
            Line(Lang.T("Nothing changed: the new text is the same as the old"));
            return;
        }

        var first = changed[0];
        if (!show && !SaveReplaced(item, file, lines, changed)) return;

        // (written: the file at the first line changed, "open 1", "peek @"; only shown, or not written after the question:
        // $file and $line stay where they were)
        if (!show) LastList = [new(item.Path, false, (first, 1))];
        ShowReplaced(item.Path, lines, changed);
        if (show && !Terminal)
        {
            // (not at the prompt: only shown, never asked)
            Line(count == 1 ? Lang.F("{0}: 1 would be replaced, in line {1} (-n: nothing written)", item.Path, first)
                : changed.Count == 1 ? Lang.F("{0}: {1} would be replaced, in line {2} (-n: nothing written)", item.Path, count, first)
                : Lang.F("{0}: {1} would be replaced, in {2} lines (-n: nothing written)", item.Path, count, changed.Count));
            return;
        }

        if (show)
        {
            // Typed at a terminal: asked, No first. What is written is what was shown: not when the file was changed
            // meanwhile (by another program)
            Line(count == 1 ? Lang.F("{0}: 1 would be replaced, in line {1}", item.Path, first)
                : changed.Count == 1 ? Lang.F("{0}: {1} would be replaced, in line {2}", item.Path, count, first)
                : Lang.F("{0}: {1} would be replaced, in {2} lines", item.Path, count, changed.Count));
            if (!ChoiceBox.Confirm(Lang.T("Replace"), Lang.F("Replace them in {0}?", Path.GetFileName(item.Path)),
                    string.Empty, true))
            {
                Line(Lang.T("Nothing was changed"));
                return;
            }

            if (Changed(item.Path, file))
            {
                Error(Lang.F("{0} was changed meanwhile: nothing written (run replace again)", item.Path));
                return;
            }

            if (!SaveReplaced(item, file, lines, changed)) return;
            LastList = [new(item.Path, false, (first, 1))];
        }

        Line(count == 1 ? Lang.F("{0}: 1 replaced, in line {1}", item.Path, first)
            : changed.Count == 1 ? Lang.F("{0}: {1} replaced, in line {2}", item.Path, count, first)
            : Lang.F("{0}: {1} replaced, in {2} lines", item.Path, count, changed.Count));
    }

    // "-x" of replace and lines: the regular expression, and the new text as .NET reads it ("\1" a group). Null, and
    // told, when the pattern is not a regular expression, or the new text names a group it does not have
    private (System.Text.RegularExpressions.Regex Pattern, string Replacement)? ExpressionAndReplacement(string text,
        string replacement, bool anyCase)
    {
        if (FileSearch.Expression(text, anyCase, out var problem) is not { } pattern ||
            FileSearch.Replacement(replacement, pattern, out problem) is not { } made)
        {
            Error(problem);
            return null;
        }

        return (pattern, made);
    }

    // A line with what a regular expression matches replaced (-x; "made" as ExpressionAndReplacement makes it), and how
    // many changed. Null, and told with the line, when the expression took too long: nothing is written then
    private (string Line, int Count)? ReplacedByExpression(System.Text.RegularExpressions.Regex pattern, string line,
        string made, int number)
    {
        if (FileSearch.ReplacedByExpression(pattern, line, made) is { } result) return result;
        Error(Lang.F("-x: the regular expression took too long at line {0}: nothing changed", number));
        return null;
    }

    // The text replaced in the lines (they are changed): the numbers of the lines changed, and how many were replaced.
    // With a regular expression ("pattern", -x) "replacement" is as ExpressionAndReplacement makes it; a match too slow
    // writes nothing (null, and told with the line)
    private (List<int> Changed, int Count)? ReplacedLines(List<string> lines, System.Text.RegularExpressions.Regex? pattern,
        string text, string replacement, StringComparison comparison)
    {
        var changed = new List<int>();
        var count = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            (string Line, int Count) result;
            if (pattern is null) result = ReplacedIn(lines[i], text, replacement, comparison);
            else if (ReplacedByExpression(pattern, lines[i], replacement, i + 1) is { } made) result = made;
            else return null;

            count += result.Count;
            if (result.Line == lines[i]) continue;
            lines[i] = result.Line;
            changed.Add(i + 1);
        }

        return (changed, count);
    }

    // The lines with the text replaced written to the file (one step for undo); false, and told, when it could not be
    // (the path and the lines, never the texts)
    private bool SaveReplaced(Item item, TextFile file, List<string> lines, List<int> changed) =>
        SavedEdit(file, JoinedAs(file, lines), "Replace", item.Path + ":" + Numbers(changed));

    // The lines changed, numbered (as they are after the replace), at most as many as peek shows (the setting
    // peeklines), between the markers of peek: above, whether the first line of the file is among them; below,
    // whether the last is, and how many lines of the file were changed
    private void ShowReplaced(string path, List<string> lines, List<int> changed)
    {
        var shown = changed.Take(Shell.PeekLines).ToList();
        if (Shell.Markers) MarkerLine((changed[0] > 1 ? AboveMarker : TopMarker) + Path.GetFileName(path));
        var width = shown[^1].ToString().Length;
        foreach (var number in shown) Row(number, width, lines[number - 1]);
        if (changed.Count > shown.Count) Line("  " + Lang.F("(and {0} more lines)", changed.Count - shown.Count));
        if (!Shell.Markers) return;
        MarkerLine((changed[^1] < lines.Count ? BelowMarker : EndMarker) + (changed.Count == 1
            ? Lang.F("1 line of {0}", lines.Count)
            : Lang.F("{0} lines of {1}", changed.Count, lines.Count)));
    }

    /// <summary>
    /// A line with a text replaced everywhere in it, from the left, and how many times it changed (a text found is not
    /// searched again in what replaced it; one found in any letter case that is as the new text already, "-i", is not
    /// counted)
    /// </summary>
    internal static (string Line, int Count) ReplacedIn(string line, string text, string replacement,
        StringComparison comparison)
    {
        if (text.Length == 0) return (line, 0);
        var at = line.IndexOf(text, comparison);
        if (at < 0) return (line, 0);
        var result = new System.Text.StringBuilder();
        var from = 0;
        var count = 0;
        while (at >= 0)
        {
            result.Append(line, from, at - from).Append(replacement);
            if (!string.Equals(line.Substring(at, text.Length), replacement, StringComparison.Ordinal)) count++;
            from = at + text.Length;
            at = line.IndexOf(text, from, comparison);
        }

        result.Append(line, from, line.Length - from);
        return (result.ToString(), count);
    }
}
