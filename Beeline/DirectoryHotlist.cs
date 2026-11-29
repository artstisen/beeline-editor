using System.Text;

namespace Beeline;

/// <summary>
/// The directory hotlist: directories kept to go back to ("hot add" adds the directory you are in, "hot" lists them).
/// They are in the order they were added. The list holds at most MaxCount directories.
///
/// The list is kept in the file "hotlist.txt" in the data directory, with the full path of a directory on each
/// line (so it can be edited by hand), and after it a tab character and a name, which Blyant gave (read and kept).
/// Blank lines and a directory that is there twice are not used.
///
/// This class does not touch the console: the list is shown by the shell (hotlist).
/// </summary>
internal static class DirectoryHotlist
{
    internal const string FileName = "hotlist.txt";

    /// <summary>
    /// The most directories in the list
    /// </summary>
    internal const int MaxCount = 100;

    /// <summary>
    /// A directory of the list: its path, and the name Blyant gave it (empty: none), kept in the file
    /// </summary>
    internal sealed record Entry(string Path, string Name = "");

    private static readonly List<Entry> List = [];

    /// <summary>
    /// The directories, in the order of the list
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
            // A directory whose name starts or ends with blank space (Linux and macOS allow it) keeps it
            var path = FileOperations.ListedPath(tab < 0 ? line : line[..tab]);
            var name = tab < 0 ? string.Empty : line[(tab + 1)..].Trim();
            // (a path of another system, from a data directory moved between them, is skipped: "C:\Writing" on Linux)
            if (!FileOperations.IsListedPath(path) || Contains(path)) continue;
            List.Add(new Entry(path, name));
            if (List.Count == MaxCount) break;
        }
    }

    internal static string Serialize()
    {
        var text = new StringBuilder();
        foreach (var entry in List)
        {
            text.Append(entry.Path);
            if (entry.Name.Length > 0) text.Append('\t').Append(entry.Name);
            text.Append('\n');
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

    internal static bool Contains(string path) => List.Exists(item => FileOperations.SamePath(item.Path, path));

    /// <summary>
    /// What adding a directory did
    /// </summary>
    internal enum AddResult
    {
        Added,
        AlreadyThere,
        Full
    }

    /// <summary>
    /// Add a directory at the end of the list (a directory that is there already stays where it is)
    /// </summary>
    internal static AddResult Add(string path)
    {
        path = Path.GetFullPath(path);
        if (Contains(path)) return AddResult.AlreadyThere;
        if (List.Count >= MaxCount) return AddResult.Full;
        List.Add(new Entry(path));
        return AddResult.Added;
    }

    /// <summary>
    /// Take a directory out of the list by its place (the directory itself is not changed)
    /// </summary>
    internal static void RemoveAt(int index)
    {
        if (index >= 0 && index < List.Count) List.RemoveAt(index);
    }

    /// <summary>
    /// Empty the list
    /// </summary>
    internal static void Clear()
    {
        List.Clear();
    }

    /// <summary>
    /// A directory has a new path (renamed or moved): the directories of the list follow it (also those in it)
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
}
