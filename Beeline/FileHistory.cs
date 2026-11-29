using System.Text;

namespace Beeline;

/// <summary>
/// The history: the files made or changed by a command (new, copy, rename, move, and the commands that change lines),
/// the last first. A file changed again moves to the top. The list holds at most MaxCount files: when it is full, the
/// file changed longest ago is dropped. A file only looked at (open, peek) is not added.
///
/// The list is kept in the file "history.txt" in the data directory, with one line for each file: the time it
/// was last changed (yyyy-MM-dd HH:mmZ, in UTC; without the Z, as Blyant wrote it at first, in local time), a tab
/// character and the path. A line written by Blyant can have the place of the cursor of its editor before the path
/// ("12:5" and a tab, "12:5|40:1" for a split): it is skipped when read.
/// </summary>
internal static class FileHistory
{
    internal const string FileName = "history.txt";

    /// <summary>
    /// The most files in the list
    /// </summary>
    internal const int MaxCount = 100;

    private const string TimeFormat = "yyyy-MM-dd HH:mm";

    // The place of the cursor of Blyant's editor before a path: "12:5" and a tab, "12:5|40:1" in a split
    private static readonly System.Text.RegularExpressions.Regex Caret =
        new(@"^[0-9]{1,9}:[0-9]{1,9}(\|<?[0-9]{1,9}:[0-9]{1,9})?\t");

    /// <summary>
    /// A file of the list: its path, and when it was last changed (Opened, the name Blyant gave it)
    /// </summary>
    internal sealed record Entry(string Path, DateTime Opened);

    private static readonly List<Entry> List = [];

    /// <summary>
    /// The files, the last changed first
    /// </summary>
    internal static IReadOnlyList<Entry> Items => List;

    /// <summary>
    /// The file with the list. It can be set to another file than the one in the data directory (for testing)
    /// </summary>
    internal static string? FilePathOverride { get; set; }

    internal static string FilePath =>
        FilePathOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), FileName);

    /// <summary>
    /// Read the list from the file
    /// </summary>
    internal static void Load()
    {
        List.Clear();
        _unreadable = false;
        if (FileIo.ReadList(FilePath, out _) is { } text) Parse(text);
        else _unreadable = true;
    }

    // The file was there, but could not be read
    private static bool _unreadable;

    internal static void Parse(string text)
    {
        List.Clear();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var tab = line.IndexOf('\t');
            if (tab < 0) continue;
            var path = line[(tab + 1)..];
            path = FileOperations.ListedPath(path[Caret.Match(path).Length..]);
            // (a path of another system, from a data directory moved between them, is skipped: "C:\x.md" on Linux)
            if (!FileOperations.IsListedPath(path) || List.Any(entry => FileOperations.SamePath(entry.Path, path))) continue;
            if (!IsoDateTime.TryParseStored(line[..tab], TimeFormat, out var opened)) opened = DateTime.MinValue;

            List.Add(new Entry(path, opened));
            if (List.Count == MaxCount) break;
        }
    }

    internal static string Serialize()
    {
        var text = new StringBuilder();
        foreach (var entry in List)
        {
            text.Append(IsoDateTime.Stored(entry.Opened, TimeFormat)).Append('\t').Append(entry.Path).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Write the list to the file
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string Save()
    {
        if (_unreadable) return DialogText.ListNotRead;
        return FileIo.SaveList(FilePath, Serialize());
    }

    /// <summary>
    /// Put a file at the top of the list (moving it there if it is in the list). The oldest is dropped if the
    /// list is full
    /// </summary>
    internal static void Add(string path, DateTime opened)
    {
        // A path with a line break would break the lines of the file
        if (!FileOperations.FitsOnALine(path, false)) return;
        path = Path.GetFullPath(path);
        List.RemoveAll(entry => FileOperations.SamePath(entry.Path, path));
        List.Insert(0, new Entry(path, opened));
        if (List.Count > MaxCount) List.RemoveRange(MaxCount, List.Count - MaxCount);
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

        return changed;
    }

    /// <summary>
    /// Empty the list
    /// </summary>
    internal static void Clear()
    {
        List.Clear();
    }
}
