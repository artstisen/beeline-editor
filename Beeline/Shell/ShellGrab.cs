namespace Beeline;

/// <summary>
/// "grab": a quick list of files to work on, kept while Beeline runs (not on the disk, as tags are). "grab 1,3" adds rows of
/// the last list (or files), "grab" lists them, numbered in the order they were grabbed, "grab remove 2" and "grab clear"
/// take them off. $grab holds the paths
/// </summary>
internal sealed partial class ShellSession
{
    // The files grabbed, in the order they were grabbed (full paths)
    private readonly List<string> _grabbed = [];

    private void Grab(string argument)
    {
        // ("grab += 2": as "grab 2", which adds too, as "reg name += text" does)
        if (argument.TrimStart().StartsWith("+=", StringComparison.Ordinal)) argument = argument.TrimStart()[2..];
        // ("grab 1, 3" as "grab 1,3"; "grab 1 3" is rows 1 and 3, each a word)
        var words = WordsWithRows(argument);

        switch (words)
        {
            case []:
                ListGrabbed();
                return;
            case [var clear] when clear.Equals("clear", StringComparison.OrdinalIgnoreCase):
                Line(Lang.F("Grabbed files let go: {0}", _grabbed.Count));
                _grabbed.Clear();
                return;
            case [var remove, ..] when remove.Equals("remove", StringComparison.OrdinalIgnoreCase):
                GrabRemove([.. words.Skip(1)]);
                return;
        }

        List<Item> files = [];
        foreach (var word in words)
        {
            if (FilesOf(word, true) is not { } found) return;
            files.AddRange(found);
        }

        var added = 0;
        foreach (var file in files)
        {
            if (_grabbed.Any(path => FileOperations.SamePath(path, file.Path))) continue;
            _grabbed.Add(file.Path);
            added++;
        }

        Line(files.Count == 1
            ? added == 1 ? Lang.F("Grabbed: {0}", files[0].Path) : Lang.F("Grabbed already: {0}", files[0].Path)
            : added == files.Count
                ? Lang.F("Grabbed: {0} files", files.Count)
                : Lang.F("Grabbed: {0} files ({1} grabbed already)", files.Count, files.Count - added));
    }

    // "grab remove 2", "grab remove @": files taken off the list (also one that is not there any more)
    private void GrabRemove(List<string> words)
    {
        if (words.Count != 1)
        {
            Error(Lang.T("Give the files to let go: grab remove 2, grab remove @"));
            return;
        }

        if (FilesOf(words[0], false) is not { } files) return;
        var removed = files.Where(file => _grabbed.RemoveAll(path => FileOperations.SamePath(path, file.Path)) > 0).ToList();
        if (removed.Count == 0)
        {
            Line(Lang.T("Nothing let go: not grabbed"));
            return;
        }

        Line(removed.Count == 1 ? Lang.F("Let go: {0}", removed[0].Path) : Lang.F("Let go: {0} files", removed.Count));
    }

    // "grab": the files grabbed, numbered in the order they were grabbed: the last list, so "open 2" opens one
    private void ListGrabbed()
    {
        var names = Names([.. _grabbed.Select(path => (path, false))], false);
        var rows = _grabbed.Select((path, i) => (Item: new Item(path, false), Text: names[i])).ToList();
        List(rows, Lang.T("No files grabbed: grab 1,3 grabs rows of a list"), "grab");
    }

    /// <summary>
    /// $grab: the files grabbed, one on each line, in the order they were grabbed (null: none)
    /// </summary>
    private string? GrabValue() => _grabbed.Count == 0 ? null : string.Join("\n", _grabbed);

    /// <summary>
    /// A file or directory renamed or moved: $file, the files grabbed and the files of the last split follow it
    /// </summary>
    internal static void SessionPathsFollow(string oldPath, string newPath) => Shell.Current?.FollowSessionPaths(oldPath, newPath);

    /// <summary>
    /// A file or directory deleted: the files grabbed (it, or the files in it) are let go
    /// </summary>
    internal static void SessionPathsGone(string path) => Shell.Current?.LetGoneGo(path);

    private void FollowSessionPaths(string oldPath, string newPath)
    {
        // ($file in a directory renamed: the same file at the new path, so @ goes on in it. The file itself renamed is the last
        // list, and becomes $file without a line, as rename makes it)
        if (_file is not null && FileOperations.IsInside(_file, oldPath) && FileOperations.FollowedPath(_file, oldPath, newPath) is { } file) _file = file;
        for (var i = 0; i < _grabbed.Count; i++)
        {
            if (FileOperations.FollowedPath(_grabbed[i], oldPath, newPath) is { } path) _grabbed[i] = path;
        }

        FollowLastSplit(oldPath, newPath);
    }

    private void LetGoneGo(string path) =>
        _grabbed.RemoveAll(grabbed => FileOperations.SamePath(grabbed, path) || FileOperations.IsInside(grabbed, path));
}
