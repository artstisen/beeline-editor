using System.Globalization;

namespace Beeline;

/// <summary>
/// "nav": back and forward through the files worked on ($file), and the list of them (FileNavigation). "&lt;" and "&gt;"
/// are the short forms of "nav back" and "nav forward"
/// </summary>
internal sealed partial class ShellSession
{
    // A step of nav back or forward ran in the command: the file it opens is a place of the list, not a new file
    private bool _navigated;

    // The commands run so far: a command during which others ran (run, a macro, a short program) notes no visit itself
    private long _commandsRun;

    // After a command: a command that made another file $file adds it to the navigation, and the file left keeps
    // the line it was at. A step back or forward adds none
    private void NoteVisit(string? fileBefore, int? lineBefore)
    {
        if (_navigated)
        {
            _navigated = false;
            return;
        }

        if (_file is null || (fileBefore is not null && FileOperations.SamePath(fileBefore, _file)) ||
            !FileOperations.IsFileThere(_file))
        {
            return;
        }

        var left = fileBefore is not null && FileOperations.IsFileThere(fileBefore) ? fileBefore : null;
        // (read again: another Beeline may have changed it meanwhile)
        FileNavigation.Load();
        FileNavigation.Visit(left, lineBefore, _file, _line);
        // (a list that cannot be written, or read, is not told at each command: nav tells it when it is used)
        _ = FileNavigation.Save();
    }

    // "nav": the files worked on, the newest first; "nav back [n]" and "nav forward [n]" (the short forms "<" and ">",
    // "<3"): n files back or forward, over the files that are gone
    private void Nav(string argument)
    {
        var words = Words(argument);
        switch (words)
        {
            case []:
                ListNav();
                return;
            case [var way, .. var rest] when way.ToLowerInvariant() is "back" or "forward" && rest.Count <= 1:
                var steps = 1;
                if (rest is [var count] && (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out steps) || steps < 1))
                {
                    Error(Lang.F("Give how many files: nav {0} 3", way.ToLowerInvariant()));
                    return;
                }

                NavStep(way.Equals("back", StringComparison.OrdinalIgnoreCase) ? -steps : steps);
                return;
            default:
                Error(Lang.T("nav lists the files you worked on: nav, nav back, nav forward (< and >)"));
                return;
        }
    }

    // A number of files back (negative) or forward: the file there opened at the line it was at
    private void NavStep(int steps)
    {
        FileNavigation.Load();
        // (the file you are at first, with the line you are at, so a step back can come back to it: also the first file
        // after the start, as the buffer)
        if (_file is not null && FileOperations.IsFileThere(_file)) FileNavigation.Note(_file, _line);
        if (FileNavigation.StepFrom(steps, FileOperations.IsFileThere) is not var (index, gone))
        {
            _ = FileNavigation.Save();
            Error(steps < 0
                ? Lang.T("No file before this one: nav lists the files you worked on")
                : Lang.T("No file after this one: nav lists the files you worked on"));
            return;
        }

        if (gone > 0) Line(Lang.F("Files that are gone, skipped: {0}", gone));
        var entry = FileNavigation.Items[index];
        _navigated = true;
        OpenFile(new Item(entry.Path, false), entry.Line);
        // (a file that could not be opened, one that is not text now: you stay where you were in the list too)
        if (_file is not null && FileOperations.SamePath(_file, entry.Path)) FileNavigation.GoTo(index);
        _ = Failed(FileNavigation.Save());
    }

    // "nav": the files worked on, the newest first, each with the line it was at; the file you are at is marked. A
    // numbered list: "open 3" opens row 3 at the line
    private void ListNav()
    {
        FileNavigation.Load();
        var items = FileNavigation.Items;
        List<int> newestFirst = [.. FileNavigation.NewestFirst];
        // (named once for each file: the same file twice in the list is not two files with one name)
        List<string> paths = [.. newestFirst.Select(i => items[i].Path).Distinct(FileOperations.NameComparer)];
        var nameOf = paths.Zip(Names([.. paths.Select(path => (path, false))], false)).ToDictionary(pair => pair.First, pair => pair.Second, FileOperations.NameComparer);
        var names = newestFirst.Select(i => nameOf[items[i].Path]).ToList();
        var rows = newestFirst.Select((i, row) =>
        {
            var entry = items[i];
            var name = Buffers.Shown(names[row]) + (entry.Line is { } line ? ":" + line.ToString(CultureInfo.InvariantCulture) : string.Empty);
            return (Item: new Item(entry.Path, false, entry.Line is { } at ? (at, 1) : null),
                Text: i == FileNavigation.Position ? Lang.F("{0}  (you are here)", name) : name);
        }).ToList();
        List(rows, Lang.T("No files worked on yet: open or peek a file, and nav lists it"), "nav");
    }

    /// <summary>
    /// $nav: the files of the navigation, the newest first, one on each line (null: none yet)
    /// </summary>
    private static string? NavValue()
    {
        FileNavigation.Load();
        return FileNavigation.Items.Count == 0
            ? null
            : string.Join("\n", FileNavigation.NewestFirst.Select(i => FileNavigation.Items[i].Path));
    }
}
