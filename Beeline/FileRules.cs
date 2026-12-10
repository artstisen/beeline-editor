namespace Beeline;

/// <summary>
/// The rules the shell follows when it works on files: Beeline's own files are not renamed, moved or deleted, deleting
/// is asked about first, every file operation is logged, and the lists (the history, the hotlist, the tags and the
/// windows of peek) follow a file or directory that is renamed, moved or deleted
/// </summary>
internal static class FileRules
{
    /// <summary>
    /// "protect off": Beeline's own files can be changed, renamed, moved and deleted, until Beeline ends or "protect on"
    /// (for testing). Never saved
    /// </summary>
    internal static bool Unprotected { get; set; }

    /// <summary>
    /// Why a file or directory cannot be renamed, moved, deleted or changed (it is used by Beeline), or null if it
    /// can (also every file of Beeline after "protect off")
    /// </summary>
    /// <param name="path">The file or directory</param>
    /// <param name="isDirectory">It is a directory</param>
    /// <param name="itself">The path itself is renamed, moved or deleted: a link there is the link, not what it points to
    /// (false: its text is changed, through a link too)</param>
    internal static string? ProtectionOf(string path, bool isDirectory, bool itself = false) =>
        !Unprotected && UsedByBeeline(path, isDirectory, itself) ? DialogText.FileUsedByBeeline : null;

    // True for a file or directory that Beeline uses: the data directory, the directories it is in and those in it (the
    // buffers, the trash), the files in it (the settings, the history, the hotlist, the tags, the registers, the commands
    // typed, the windows of peek, the log; not the paste bin, which is the user's text), the file that tells where each
    // buffer came from, the presets, and the list of the trash. Reached through a link too (on Linux and macOS: the
    // links in the path followed)
    private static bool UsedByBeeline(string path, bool isDirectory, bool itself)
    {
        var dataDirectory = FileOperations.RealPath(FileIo.GetDataDirectoryName());
        // (a link renamed, moved or deleted is the link: only the folders it is in are followed)
        path = itself && Path.GetDirectoryName(Path.GetFullPath(path)) is { } parent
            ? Path.Combine(FileOperations.RealPath(parent), Path.GetFileName(Path.GetFullPath(path)))
            : FileOperations.RealPath(path);
        if (isDirectory)
        {
            // The data directory, the directories it is in, and the folders right in it (the buffers, the trash, temp,
            // lang): what is in those folders (a directory deleted to the trash) is not Beeline's
            return FileOperations.SamePath(path, dataDirectory) || FileOperations.IsInside(dataDirectory, path) ||
                   (Path.GetDirectoryName(path) is { } around && FileOperations.SamePath(around, dataDirectory));
        }

        var folder = Path.GetDirectoryName(path);
        if (folder is not null && FileOperations.SamePath(folder, dataDirectory) &&
            !FileOperations.SamePath(path, FileOperations.RealPath(SystemClipboard.PasteBinPath)))
        {
            return true;
        }

        if (folder is not null && FileOperations.SamePath(folder, FileOperations.RealPath(Buffers.Folder)) &&
            Path.GetExtension(path).Equals(".info", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // (the presets of the settings)
        if (folder is not null && FileOperations.SamePath(folder, FileOperations.RealPath(Presets.Folder))) return true;
        var trashList = Path.Combine(FileOperations.TrashDirectory, FileOperations.TrashListName);
        return FileOperations.SamePath(path, FileOperations.RealPath(trashList)) ||
               FileOperations.SamePath(path, Path.Combine(dataDirectory, FileIo.SettingsFileName)) ||
               FileOperations.SamePath(path, FileHistory.FilePath) ||
               FileOperations.SamePath(path, DirectoryHotlist.FilePath) ||
               FileOperations.SamePath(path, FileTags.FilePath) ||
               FileOperations.SamePath(path, ShellRegisters.FilePath) ||
               FileOperations.SamePath(path, ShellHistory.FilePath) ||
               FileOperations.SamePath(path, PeekMarks.FilePath) ||
               FileOperations.SamePath(path, Macros.FilePath);
    }

    /// <summary>
    /// Ask before deleting a file or directory: what goes with it, and whether it goes to the trash. Only "yes"
    /// typed in full answers yes
    /// </summary>
    internal static bool ConfirmDeleteOf(string path, bool isDirectory, bool toTrash)
    {
        var trashNote = Lang.T("It can be found again in the trash (trash in the data directory)");
        string note;
        if (isDirectory)
        {
            var (files, directories) = FileOperations.Count(path);
            note = files + directories == 0 ? DialogText.DeleteEmptyDirectoryNote
                : toTrash ? Lang.F("With all its content (files: {0}, directories: {1})", files, directories)
                : Lang.F("With all its content (files: {0}, directories: {1}). They cannot be recovered", files,
                    directories);
            if (toTrash) note += ". " + trashNote;
        }
        else
        {
            note = toTrash ? trashNote : DialogText.DeleteFileNote;
        }

        var name = Tools.TruncateString(Path.GetFileName(Path.TrimEndingDirectorySeparator(path)), 40, true);
        return ChoiceBox.ConfirmGuarded(isDirectory ? DialogText.DeleteDirectory : DialogText.DeleteFile,
            (toTrash ? DialogText.TrashNamed : DialogText.DeleteNamed).Replace("{0}", name), note);
    }

    /// <summary>
    /// Add a file operation to the log (the path, never what is written), with what went wrong if it failed
    /// </summary>
    internal static void LogFileOperation(string operation, string detail, string result)
    {
        EventLog.Add(DialogText.LogFile + operation + ": " + detail +
                     (result == DialogText.Success ? string.Empty : " - FAILED: " + result));
    }

    /// <summary>
    /// A file or directory was renamed or moved: the history, the hotlist (a directory), the tags, the windows of peek
    /// and the directory of cd - follow it
    /// </summary>
    internal static void PathMoved(string oldPath, string newPath, bool isDirectory)
    {
        FileHistory.Load();
        if (FileHistory.PathChanged(oldPath, newPath)) FileHistory.Save();
        if (isDirectory)
        {
            DirectoryHotlist.Load();
            if (DirectoryHotlist.PathChanged(oldPath, newPath)) DirectoryHotlist.Save();
        }

        FileTags.Follow(oldPath, newPath);
        FileNavigation.Load();
        if (FileNavigation.PathChanged(oldPath, newPath)) _ = FileNavigation.Save();
        PeekMarks.Follow(oldPath, newPath);
        ShellSession.LastPeekFollows(oldPath, newPath);
        ShellSession.PreviousFollows(oldPath, newPath);
        ShellSession.SessionPathsFollow(oldPath, newPath);
    }

    /// <summary>
    /// A file or directory was deleted: its tags go with it
    /// </summary>
    internal static void PathDeleted(string path)
    {
        FileTags.FollowDelete([path]);
        ShellSession.SessionPathsGone(path);
    }

    /// <summary>
    /// Add a file to the history (one made or changed by a command)
    /// </summary>
    internal static void AddToHistory(string path) => AddToHistory([path]);

    /// <summary>
    /// Several files, the last the newest: the history read and written once (the files a command changed)
    /// </summary>
    internal static void AddToHistory(IReadOnlyList<string> paths)
    {
        // (not the buffer: it is in the data directory, and is in the history when it is written to a file)
        paths = [.. paths.Where(path => !Buffers.IsBufferPath(path))];
        if (paths.Count == 0) return;
        FileHistory.Load();
        foreach (var path in paths) FileHistory.Add(path, DateTime.UtcNow);
        var result = FileHistory.Save();
        if (result != DialogText.Success) EventLog.Add(DialogText.LogFile + "History: " + result);
    }

    /// <summary>
    /// What "info" tells about a file or directory: the name, type, size (a directory: what it contains), when it was
    /// created and changed, and the path. Throws if it cannot be read
    /// </summary>
    internal static List<(string Label, string Value)> InfoRows(string name, string path, bool isDirectory, long size)
    {
        var rows = new List<(string Label, string Value)>();
        FileSystemInfo info = isDirectory ? new DirectoryInfo(path) : new FileInfo(path);
        rows.Add((DialogText.InfoName, name));
        rows.Add((DialogText.InfoType, FileType(isDirectory, info)));
        if (isDirectory)
        {
            var (files, directories) = FileOperations.Count(path);
            rows.Add((DialogText.InfoContent, Lang.F("Files: {0}, directories: {1}", files, directories)));
        }
        else
        {
            rows.Add((DialogText.InfoSize, FileSizeFormatter.FormatSize(size) +
                                           (size >= 1024 ? " (" + Lang.F("{0} bytes", size.ToString("N0")) + ")" : "")));
        }

        // (of a link: the dates of the file, as the size)
        if (!isDirectory) info = new FileInfo(FileOperations.LinkedFile(path));
        rows.Add((DialogText.InfoCreated, IsoDateTime.Local(info.CreationTimeUtc, "yyyy-MM-dd HH:mm:ss")));
        rows.Add((DialogText.InfoChanged, IsoDateTime.Local(info.LastWriteTimeUtc, "yyyy-MM-dd HH:mm:ss")));
        rows.Add((DialogText.InfoPath, path));
        return rows;
    }

    // What kind of file it is, as far as the name tells
    private static string FileType(bool isDirectory, FileSystemInfo info)
    {
        var type = isDirectory ? DialogText.InfoTypeDirectory :
            info.Extension.Length > 1 ? Lang.F("{0} file", info.Extension[1..].ToUpperInvariant()) :
            DialogText.InfoTypeNoExtension;
        if (info.LinkTarget is not null) type += Lang.F(", link to {0}", info.LinkTarget);
        if ((info.Attributes & FileAttributes.ReadOnly) != 0 && !isDirectory) type += DialogText.InfoTypeReadOnly;
        return type;
    }
}
