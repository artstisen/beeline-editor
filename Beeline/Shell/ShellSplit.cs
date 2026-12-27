using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// "split": two files shown one above the other, each in half the upper part of the window, so both can be read at once.
/// "split" alone shows the last split given with files again, while you work on one of the two (or on the file you were
/// at then); else the file you are at and the one you worked on before it (nav), each at the line you were at;
/// "split notes.md" that file under $file; "split notes.md 4-40 plan.md +12" two files at the lines given. It only shows:
/// $file, @, the last list and the last peek stay as they are
/// </summary>
internal sealed partial class ShellSession
{
    // A file of a split, and where it is shown: from a line to a line ("4-40"), from a line on ("+12"), around a line (the line
    // you were at in the file), or from the top (all null)
    private readonly record struct SplitPart(string Path, int? From, int? To, int? At);

    // The lines after a file of split: "4-40", "+12"
    [GeneratedRegex(@"^(\+[0-9]+|[0-9]+-[0-9]+)$")]
    private static partial Regex SplitLinesPattern();

    // A file the last split showed: the first line it showed of it (0: an empty file), and whether the info line keeps to that
    // line: for a file given with lines (split notes.md 4-40), or shown twice, the line you are at in that file says nothing of
    // what the split shows
    private readonly record struct SplitShown(string Path, int First, bool Kept);

    // The two files the last split showed, the upper first, for $split and the info line (empty: no split yet)
    private readonly List<SplitShown> _splitShown = [];

    // The last split given with files, and the file you were at then: "split" alone shows it again while you work on one of
    // the two files, or on that file
    private (List<SplitPart> Parts, string? File)? _lastSplit;

    private void Split(string argument)
    {
        // (read once: the files before, and the lines kept for them)
        FileNavigation.Load();
        var words = WordsWithRows(argument);
        // ("split 1,3", "split 1, 3": rows 1 and 3, as "split 1 3"; more rows are refused below)
        if (words is [var only] && only.Contains(',') && RowsWord(only) is (true, var rows))
        {
            if (rows is null) return;
            words = [.. rows.Select(row => row.ToString(CultureInfo.InvariantCulture))];
        }

        List<SplitPart> parts = [];
        if (words.Count == 0)
        {
            if (LastSplitAgain() is { } again) parts = again;
            else if (SplitOfNav() is { } pair) parts = pair;
            else return;
        }
        else
        {
            for (var i = 0; i < words.Count; i++)
            {
                if (SplitLinesPattern().IsMatch(words[i]))
                {
                    Error(Lang.T("split shows two files: split, split notes.md, split notes.md 4-40 plan.md +12"));
                    return;
                }

                // ("@": $file, as "%")
                if (FileToWorkOn(words[i] == "@" ? null : words[i], "split") is not { } path) return;
                int? from = null, to = null;
                if (i + 1 < words.Count && SplitLinesPattern().IsMatch(words[i + 1]))
                {
                    var lines = words[++i];
                    if (lines[0] == '+') from = int.TryParse(lines[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var start) ? start : 0;
                    else if (LinesToChange(lines, out var first, out var last)) (from, to) = (first, last);
                    if (from is not > 0)
                    {
                        Error(Lang.F("Not lines: {0} (split notes.md 4-40 plan.md +12)", lines));
                        return;
                    }
                }

                parts.Add(new SplitPart(path, from, to, from is null ? LineWorkedOn(path) : null));
            }

            // ("split notes.md": that file under the file you are at)
            if (parts.Count == 1)
            {
                if (FileToWorkOn(null, "split") is not { } file) return;
                parts.Insert(0, new SplitPart(file, null, null, LineWorkedOn(file)));
            }

            if (parts.Count != 2)
            {
                Error(Lang.T("split shows two files: split, split notes.md, split notes.md 4-40 plan.md +12"));
                return;
            }

        }

        // Half the upper part of the window for each, less the line typed and a heading for each file. Not in a window, or in
        // a script: half the setting peeklines each
        int? room = Terminal && _runDepth == 0 && WindowSize?.Invoke() is { Width: > 0, Height: > 8 } size
            ? size.Height - 1 - Math.Max(1, _rows) - 2
            : null;
        // (both shown: $split and the split to show again; a file that cannot be read leaves them as they were)
        if (!ShowSplitPart(parts[0], room / 2, out var upper) | !ShowSplitPart(parts[1], room - room / 2, out var lower)) return;
        if (words.Count > 0) _lastSplit = (parts, _file);
        var twice = FileOperations.SamePath(parts[0].Path, parts[1].Path);
        _splitShown.Clear();
        _splitShown.AddRange([new(parts[0].Path, upper, twice || parts[0].From is not null), new(parts[1].Path, lower, twice || parts[1].From is not null)]);
    }

    // "split" alone after a split given with files: the same files again, as they are now (a file shown around a line, around
    // the line you are at in it now), while you work on one of them or on the file you were at then. Null: none, or you
    // work on another file now, or a file is gone
    private List<SplitPart>? LastSplitAgain()
    {
        if (_lastSplit is not { } last) return null;
        var still = _file is null || (last.File is not null && FileOperations.SamePath(last.File, _file)) ||
                    last.Parts.Any(part => FileOperations.SamePath(part.Path, _file));
        if (!still || last.Parts.Any(part => !FileOperations.IsFileThere(part.Path))) return null;
        return [.. last.Parts.Select(part => part.From is null ? part with { At = LineWorkedOn(part.Path) } : part)];
    }

    // "split" alone: the file you are at, and the one you worked on before it (the files of nav, back from where you are,
    // then forward), each at the line you were at
    private List<SplitPart>? SplitOfNav()
    {
        if (_file is null || !FileOperations.IsFileThere(_file))
        {
            Error(Lang.T("split alone shows the file you are at and the one before it: open a file first, or give two files (split notes.md plan.md)"));
            return null;
        }

        var items = FileNavigation.Items;
        var position = FileNavigation.Position;
        var order = Enumerable.Range(0, Math.Max(0, position)).Reverse().Concat(Enumerable.Range(position + 1, Math.Max(0, items.Count - position - 1)));
        foreach (var i in order)
        {
            var entry = items[i];
            if (FileOperations.SamePath(entry.Path, _file) || !FileOperations.IsFileThere(entry.Path)) continue;
            return [new SplitPart(_file, null, null, _line), new SplitPart(entry.Path, null, null, entry.Line)];
        }

        Error(Lang.T("No other file worked on yet (nav): give the other file, split notes.md"));
        return null;
    }

    // The files of the last split for the info line, the upper first ("split 12 40"): the line you are at in each, else the
    // first line the split showed of it; the first line shown for a file given with lines, or shown twice ("--": an empty
    // file, or no split yet)
    private string SplitLinesShown()
    {
        var files = SplitFiles();
        if (files.Count == 0) return "--";
        return string.Join(' ', files.Select(shown =>
        {
            var line = shown.Kept ? shown.First : LineWorkedOn(shown.Path) ?? shown.First;
            return line > 0 ? Number(line) : "--";
        }));
    }

    // The line you were at in a file: $line in $file, else the line nav keeps for it (null: none, the top)
    private int? LineWorkedOn(string path) =>
        _file is not null && FileOperations.SamePath(path, _file) ? _line : FileNavigation.LineOf(path);

    /// <summary>
    /// $split: the two files the last split showed, the upper first, one on each line (null: no split yet)
    /// </summary>
    private string? SplitValue() => SplitFiles() is [] ? null : string.Join("\n", _splitShown.Select(shown => shown.Path));

    // The files of $split, let go when one of them is no longer there (a buffer made again under another name, a file
    // deleted outside Beeline)
    private List<SplitShown> SplitFiles()
    {
        if (_splitShown.Exists(shown => !FileOperations.IsFileThere(shown.Path))) _splitShown.Clear();
        return _splitShown;
    }

    // The files of the last split follow a file or directory renamed or moved
    private void FollowLastSplit(string oldPath, string newPath)
    {
        for (var i = 0; i < _splitShown.Count; i++)
        {
            if (FileOperations.FollowedPath(_splitShown[i].Path, oldPath, newPath) is { } path) _splitShown[i] = _splitShown[i] with { Path = path };
        }

        if (_lastSplit is not { } last) return;
        _lastSplit = ([.. last.Parts.Select(part => FileOperations.FollowedPath(part.Path, oldPath, newPath) is { } path ? part with { Path = path } : part)],
            last.File is not null && FileOperations.FollowedPath(last.File, oldPath, newPath) is { } file ? file : last.File);
    }

    // A file of a split: a heading with the name and the lines shown, and the lines, in as many rows as it has (null: half
    // the setting peeklines)
    // (false: the file could not be shown, and that is told)
    private bool ShowSplitPart(SplitPart part, int? rows, out int shown)
    {
        shown = 0;
        if (ReadableFile(new Item(part.Path, false)) is not { } file) return false;
        var lines = LinesOfText(file.Text);
        var name = Buffers.Shown(Path.GetFileName(part.Path));
        // (the heading with the markers of peek, in the marker colors: also with the setting markers off, as it tells the two
        // files apart)
        if (lines.Count == 0)
        {
            MarkerLine(TopMarker + name + "  " + Lang.T("(empty)"));
            return true;
        }

        var at = part.At is > 0 ? Math.Min(part.At.Value, lines.Count) : (int?)null;
        var from = Math.Min(part.From ?? at ?? 1, lines.Count);
        var to = part.To is { } last ? Math.Min(last, lines.Count) : lines.Count;
        int first, end;
        int? cutTo = null;
        if (rows is { } room)
        {
            var start = part.From is null && at is { } line
                ? new PeekStart(line, false, null, (line, line), line)
                : new PeekStart(from, part.To is null, null, null, 0);
            if (FitPeek(lines, file.Text, Math.Max(1, room), part.To is null ? lines.Count : to - from + 1, start, true, CaretsIn(part.Path, lines, true) with { Rows = false }) is not { } fit)
            {
                Error(HasLines(name, lines.Count));
                return false;
            }

            first = fit.First;
            end = fit.Cut is not null && fit.Last > fit.First ? fit.Last - 1 : fit.Last;
            // (one line longer than the half: shown cut, so the other file stays in view)
            if (fit.Cut is { } cut && fit.Last == fit.First) cutTo = Math.Max(1, cut);
        }
        else
        {
            var count = Math.Max(1, Shell.PeekLines / 2);
            first = part.From is null && at is { } line ? Math.Max(1, Math.Min(line - count / 2, lines.Count - count + 1)) : from;
            end = Math.Min(part.To is null ? lines.Count : to, first + count - 1);
        }

        shown = first;
        // (the heading on one row of the window, cut with … when wider: the room of each half counts it as one)
        var heading = TopMarker + name + "  " + Lang.F("lines {0}-{1} of {2}", first, end, lines.Count);
        if (rows is not null && WindowSize?.Invoke() is { Width: > 1 } size && TextMetrics.WidthOf(heading) > size.Width - 1)
            heading = TextMetrics.StartPart(heading, size.Width - 2) + "…";
        MarkerLine(heading);
        PrintNumbered(part.Path, file.Text, lines, [.. Enumerable.Range(first, end - first + 1)], lastRows: cutTo);
        return true;
    }

    // A file deleted: $split and the split to show again let go of it, as grab does
    private void ForgetSplitOf(string path)
    {
        bool Gone(string shown) => FileOperations.SamePath(shown, path) || FileOperations.IsInside(shown, path);
        if (_splitShown.Any(shown => Gone(shown.Path))) _splitShown.Clear();
        if (_lastSplit is { } last && last.Parts.Any(part => Gone(part.Path))) _lastSplit = null;
    }
}
