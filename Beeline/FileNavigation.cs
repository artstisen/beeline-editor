using System.Globalization;
using System.Text;

namespace Beeline;

/// <summary>
/// The navigation: the files worked on ($file), in the order they were worked on, each with the line it was at, and
/// where you are among them, for "nav back" and "nav forward" ("&lt;" and "&gt;") and $nav. A file is added when a
/// command makes another file $file; a step back or forward adds none. Going back, then working on another file, lets
/// the files ahead go, as in a browser. The list holds at most MaxCount files: the oldest goes first.
///
/// The list is kept in the file "nav.txt" in the data directory, the newest first, one file on each line: the line of
/// the file (empty for none), a tab and the path. The file you are at has a "&gt;" before the line. Other lines are
/// skipped. This class does not touch the console: the shell lists the files and moves between them.
/// </summary>
internal static class FileNavigation
{
    internal const string FileName = "nav.txt";

    /// <summary>
    /// The most files in the list
    /// </summary>
    internal const int MaxCount = 50;

    /// <summary>
    /// A file of the list: the path, and the line it was at (null: none)
    /// </summary>
    internal sealed record Entry(string Path, int? Line);

    // The files, the oldest first, and where you are among them (-1: none yet)
    private static readonly List<Entry> List = [];

    /// <summary>
    /// The files, the oldest first
    /// </summary>
    internal static IReadOnlyList<Entry> Items => List;

    /// <summary>
    /// The places of the files in Items, the newest first (as nav lists them and $nav holds them)
    /// </summary>
    internal static IEnumerable<int> NewestFirst => Enumerable.Range(0, List.Count).Reverse();

    /// <summary>
    /// The line kept for a file, the newest place of it in the list as last read (Load) (null: none, or the file is not in
    /// the list)
    /// </summary>
    internal static int? LineOf(string path) =>
        NewestFirst.Select(i => List[i]).FirstOrDefault(entry => FileOperations.SamePath(entry.Path, path))?.Line;

    /// <summary>
    /// Where you are in the list (the index in Items), or -1 for an empty list
    /// </summary>
    internal static int Position { get; private set; } = -1;

    /// <summary>
    /// The file with the list. It can be set to another file than the one in the data directory (for testing)
    /// </summary>
    internal static string? FilePathOverride { get; set; }

    internal static string FilePath =>
        FilePathOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), FileName);

    // The file was there, but could not be read: what is kept in it is not known, so it is not written over
    private static bool _unreadable;

    /// <summary>
    /// Read the list from the file
    /// </summary>
    internal static void Load()
    {
        _unreadable = false;
        if (FileIo.ReadList(FilePath, out _) is { } text) Parse(text);
        else
        {
            Clear();
            _unreadable = true;
        }
    }

    internal static void Parse(string text)
    {
        Clear();
        var here = -1;
        // (written the newest first: read in that order, and turned around at the end)
        List<Entry> newestFirst = [];
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var tab = line.IndexOf('\t');
            if (tab < 0) continue;
            var number = line[..tab];
            var marked = number.StartsWith('>');
            if (marked) number = number[1..];
            var path = FileOperations.ListedPath(line[(tab + 1)..]);
            // (a path of another system, from a data directory moved between them, is skipped: "C:\x.md" on Linux)
            if (!FileOperations.IsListedPath(path)) continue;
            int? at = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;
            if (number.Length > 0 && at is null) continue;
            if (marked && here < 0) here = newestFirst.Count;
            newestFirst.Add(new Entry(path, at));
            if (newestFirst.Count == MaxCount) break;
        }

        newestFirst.Reverse();
        List.AddRange(newestFirst);
        // (the one marked, or the newest)
        Position = List.Count == 0 ? -1 : here < 0 ? List.Count - 1 : List.Count - 1 - here;
    }

    internal static string Serialize()
    {
        var text = new StringBuilder();
        for (var i = List.Count - 1; i >= 0; i--)
        {
            if (i == Position) text.Append('>');
            if (List[i].Line is { } line) text.Append(line.ToString(CultureInfo.InvariantCulture));
            text.Append('\t').Append(List[i].Path).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Write the list to the file
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string Save() => _unreadable ? DialogText.ListNotRead : FileIo.SaveList(FilePath, Serialize());

    /// <summary>
    /// Work went from one file to another ("from" null: from none): the file left keeps the line it was at, and the file
    /// worked on now is added after where you are, as the newest. The file left comes first when the list is not at it (the
    /// first file worked on after the start)
    /// </summary>
    internal static void Visit(string? from, int? fromLine, string to, int? toLine)
    {
        if (from is not null) Note(from, fromLine);
        Note(to, toLine);
    }

    /// <summary>
    /// The file you are at, with the line: the one where you are in the list gets the line, and another file is added as
    /// the newest (the files ahead of where you are go)
    /// </summary>
    internal static void Note(string path, int? line)
    {
        // A path with a line break would break the lines of the file
        if (!FileOperations.FitsOnALine(path, true)) return;
        path = Path.GetFullPath(path);
        // (the top of an empty file, line 0, is no line)
        if (line is < 1) line = null;
        if (Position >= 0 && FileOperations.SamePath(List[Position].Path, path))
        {
            List[Position] = List[Position] with { Line = line };
            return;
        }

        if (Position < List.Count - 1) List.RemoveRange(Position + 1, List.Count - Position - 1);
        List.Add(new Entry(path, line));
        Position = List.Count - 1;
        if (List.Count <= MaxCount) return;
        var dropped = List.Count - MaxCount;
        List.RemoveRange(0, dropped);
        Position -= dropped;
    }

    /// <summary>
    /// The place a number of steps back (negative) or forward from where you are, over the files that are gone (Gone:
    /// how many), or null when the list has no file there
    /// </summary>
    internal static (int Index, int Gone)? StepFrom(int steps, Func<string, bool> isThere)
    {
        var index = Position;
        var gone = 0;
        var left = Math.Abs(steps);
        var step = Math.Sign(steps);
        while (left > 0)
        {
            index += step;
            if (index < 0 || index >= List.Count) return null;
            if (!isThere(List[index].Path))
            {
                gone++;
                continue;
            }

            left--;
        }

        return (index, gone);
    }

    /// <summary>
    /// Be at a place of the list (after a step back or forward)
    /// </summary>
    internal static void GoTo(int index)
    {
        if (index >= 0 && index < List.Count) Position = index;
    }

    /// <summary>
    /// A file or directory has a new path (renamed or moved): the files of the list follow it
    /// </summary>
    /// <returns>True if the list was changed</returns>
    internal static bool PathChanged(string oldPath, string newPath)
    {
        var changed = false;
        for (var i = 0; i < List.Count; i++)
        {
            if (FileOperations.FollowedPath(List[i].Path, oldPath, newPath) is not { } path) continue;
            List[i] = List[i] with { Path = path };
            changed = true;
        }

        // (a file renamed onto the path of the file next to it in the list, one deleted before: one file, so one place, the
        // newer, where you are when you were at either)
        for (var i = List.Count - 1; i > 0; i--)
        {
            if (!FileOperations.SamePath(List[i].Path, List[i - 1].Path)) continue;
            List.RemoveAt(i - 1);
            if (Position >= i) Position--;
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Empty the list (in memory)
    /// </summary>
    internal static void Clear()
    {
        List.Clear();
        Position = -1;
    }
}
