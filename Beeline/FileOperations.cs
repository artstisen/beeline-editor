namespace Beeline;

/// <summary>
/// The file management of the shell: creating directories, and renaming, copying, moving and deleting
/// files and directories. The methods return DialogText.Success or an error message, and never touch the console.
/// Nothing is overwritten: an operation is refused when the target exists. Files moved to the trash can be found
/// again there; deleted files cannot be recovered.
/// </summary>
internal static class FileOperations
{
    /// <summary>
    /// The size of a file in bytes; of a link, the size of the file it points to (not of the link itself, which is 0
    /// on Windows and the length of the path on Linux and macOS)
    /// </summary>
    internal static long FileLength(string path)
    {
        return new FileInfo(LinkedFile(path)).Length;
    }

    /// <summary>
    /// The file a link points to (through all links), or the path itself when it is not a link (or the link is broken).
    /// On Linux and macOS from the directory the link really is in: ".." in a link goes up from there, and not from a
    /// linked directory the path goes through
    /// </summary>
    internal static string LinkedFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.LinkTarget is null) return path;
            var target = OperatingSystem.IsWindows() ? info.ResolveLinkTarget(true)?.FullName : RealPath(path);
            // (File.Exists is true for a link that leads nowhere on Linux and macOS: not one of a loop)
            return target is not null && File.Exists(target) && new FileInfo(target).LinkTarget is null ? target : path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return path;
        }
    }

    /// <summary>
    /// Markdown, the kind of new files from the start
    /// </summary>
    internal const string MarkdownExtension = ".md";

    /// <summary>
    /// The kinds a new file can be (setting "filetype"): Markdown, plain text, and the kinds Blyant colored, kept so
    /// its settings file is read the same. The extension, and the name
    /// </summary>
    internal static readonly IReadOnlyList<(string Extension, string Name)> FileTypes =
    [
        (MarkdownExtension, "Markdown"), (".typ", "Typst"), (".txt", PlainText), (".html", "HTML"), (".css", "CSS"),
        (".js", "JavaScript"), (".json", "JSON"), (".xml", "XML"), (".cs", "C#"), (".php", "PHP"), (".ini", "INI")
    ];

    // The name of plain text in FileTypes
    private const string PlainText = "Plain text";

    /// <summary>
    /// The extension of a kind in the setting "filetype" ("md", or ".md"), or null if it is not one of the list
    /// </summary>
    internal static string? ParseFileType(string value)
    {
        var extension = "." + value.Trim().TrimStart('.').ToLowerInvariant();
        return FileTypes.Any(type => type.Extension == extension) ? extension : null;
    }

    /// <summary>
    /// The extension a new file gets when its name has none: Markdown, unless
    /// another kind is set (setting "filetype")
    /// </summary>
    internal static string DefaultExtension { get; set; } = MarkdownExtension;

    /// <summary>
    /// The name of a new file: a name without an extension gets the one of the kind set (".md": "chapter 1" is
    /// "chapter 1.md"). A name that starts with a dot (".gitignore") or ends with one (which is not a name to use)
    /// is left as it is
    /// </summary>
    internal static string WithDefaultExtension(string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name.StartsWith('.') || name.EndsWith('.') || Path.HasExtension(name)) return name;
        return name + DefaultExtension;
    }

    private const string CopySuffix = "-copy";

    /// <summary>
    /// True where names of files are the same in upper and lower case ("Notes.md" is "notes.md"): Windows, macOS
    /// </summary>
    internal static bool NamesIgnoreCase => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    /// <summary>
    /// Names of files compared as the file system compares them: letter case alike on Windows and macOS, not on Linux
    /// </summary>
    internal static StringComparer NameComparer => NamesIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static StringComparison PathComparison =>
        NamesIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string Trimmed(string path)
    {
        var full = Path.GetFullPath(path);
        // The root ("C:\" or "/") keeps its separator
        return full.Length > (Path.GetPathRoot(full)?.Length ?? 0)
            ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : full;
    }

    /// <summary>
    /// True if two paths are the same file or directory
    /// </summary>
    internal static bool SamePath(string a, string b)
    {
        return a.Length > 0 && b.Length > 0 && string.Equals(Trimmed(a), Trimmed(b), PathComparison);
    }

    /// <summary>
    /// True if a path is somewhere inside a directory
    /// </summary>
    internal static bool IsInside(string path, string directory) => PartInside(path, directory) is not null;

    /// <summary>
    /// The part of a path after a directory it is inside ("notes/plot.md"), as the path has it, or null. The names
    /// compared as the file system compares them (letter case alike on Windows and macOS), so it is never a path that
    /// goes up out of the directory and back ("../../users/anna/notes")
    /// </summary>
    internal static string? PartInside(string path, string directory)
    {
        if (path.Length == 0 || directory.Length == 0) return null;
        var parent = Trimmed(directory);
        if (!parent.EndsWith(Path.DirectorySeparatorChar)) parent += Path.DirectorySeparatorChar;
        var full = Trimmed(path);
        return full.StartsWith(parent, PathComparison) && full.Length > parent.Length ? full[parent.Length..] : null;
    }

    /// <summary>
    /// The path of a file or directory after its path, or the path of a directory it is in, was changed (null: neither)
    /// </summary>
    internal static string? FollowedPath(string path, string oldPath, string newPath)
    {
        if (SamePath(path, oldPath)) return Path.GetFullPath(newPath);
        return IsInside(path, oldPath)
            ? Path.GetFullPath(Path.Combine(newPath, Path.GetRelativePath(Path.GetFullPath(oldPath), Path.GetFullPath(path))))
            : null;
    }

    /// <summary>
    /// True if two paths are the same file: names that differ in letter case only are two files on a drive that tells
    /// them apart (as one of macOS can) when both are there
    /// </summary>
    internal static bool SameFile(string a, string b)
    {
        if (!SamePath(a, b)) return false;
        var (name, other) = (Path.GetFileName(Trimmed(a)), Path.GetFileName(Trimmed(b)));
        if (name == other) return true;
        try
        {
            // (on a drive that takes them alike only one of the names is in the directory, and leads to the file)
            return File.Exists(a) && File.Exists(b) &&
                   Directory.EnumerateFiles(Path.GetDirectoryName(Trimmed(b)) ?? string.Empty)
                       .Count(file => Path.GetFileName(file) is var there && (there == name || there == other)) < 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// A path as a list file can have it: full, and of this system (a damaged line can have anything in it)
    /// </summary>
    internal static bool IsListedPath(string path) =>
        path.Length <= LongestPath && !path.Contains('\0') && Path.IsPathFullyQualified(path);

    // (Windows takes no longer path, and Linux and macOS much shorter ones)
    private const int LongestPath = 32000;

    // A directory put into itself, or into a directory in it, also through a link (a junction on Windows)
    private static bool IsIntoItself(string source, string targetDirectory, bool moved)
    {
        // (a link moved is the link, and not what is in the directory it points to)
        var real = moved && IsLink(source)
            ? Path.Combine(LinksFollowed(Path.GetDirectoryName(Trimmed(source)) ?? source), Path.GetFileName(Trimmed(source)))
            : LinksFollowed(source);
        var target = LinksFollowed(targetDirectory);
        return SamePath(target, real) || IsInside(target, real) ||
               SamePath(targetDirectory, source) || IsInside(targetDirectory, source);
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>
    /// A hidden file or directory, which ls, find and Tab leave out, the same on every system: a name that starts with
    /// "." (".git"), or one with the attribute Hidden or System (Windows; on macOS one hidden in the Finder)
    /// </summary>
    internal static bool IsHidden(FileSystemInfo entry) =>
        entry.Name.StartsWith('.') || (entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;

    private static readonly char[] LineBreaks = ['\r', '\n'];
    private static readonly char[] TabAndLineBreaks = ['\t', '\r', '\n'];

    /// <summary>
    /// A path that fits on a line of a list in the data directory: without a line break (Linux and macOS allow one in
    /// a name), and without a tab where a tab ends the path on the line (tags.txt, peeks.txt)
    /// </summary>
    internal static bool FitsOnALine(string path, bool tabEnds) =>
        path.IndexOfAny(tabEnds ? TabAndLineBreaks : LineBreaks) < 0;

    /// <summary>
    /// A file, or a link to a file that is there. (File.Exists is true for a link to a file that is not there on
    /// Linux and macOS, where it looks at the link itself, and false on Windows: the target is looked at)
    /// </summary>
    /// <summary>
    /// A link whose file is not there (on Linux and macOS File.Exists is true for it, on Windows false)
    /// </summary>
    internal static bool IsLinkToNothing(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget is not null && !IsFileThere(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static bool IsFileThere(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            var info = new FileInfo(path);
            return info.LinkTarget is null || LinkedFile(path) != path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// A path with the links in it followed, so the same place is written the same way: on Linux and macOS a
    /// directory can be a link to another (on macOS "/var" and "/tmp" are links into "/private"), and the current
    /// directory is told with the links followed. The parts that are not there are kept as they are. On Windows,
    /// the full path
    /// </summary>
    internal static string RealPath(string path) =>
        OperatingSystem.IsWindows() ? Path.GetFullPath(path) : LinksFollowed(path);

    /// <summary>
    /// A path with all the links in it followed, on Windows too (RealPath leaves them there): the links of directories
    /// (junctions) and of files. Part by part, as the system does it: ".." in a link goes up from the directory reached,
    /// also one reached through another link. The full path when the links go round in a loop
    /// </summary>
    internal static string LinksFollowed(string path)
    {
        var full = Path.GetFullPath(path);
        try
        {
            var current = Path.GetPathRoot(full) ?? string.Empty;
            var parts = new Stack<string>(Parts(full, current).Reverse());
            // (as many links as the systems follow)
            var links = 0;
            while (parts.TryPop(out var part))
            {
                if (part == ".") continue;
                if (part == "..")
                {
                    current = Path.GetDirectoryName(current) ?? current;
                    continue;
                }

                var next = Path.Combine(current, part);
                FileSystemInfo item = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
                if (!item.Exists) return Path.GetFullPath(Path.Combine([next, .. parts]));
                if (item.LinkTarget is not { } target)
                {
                    current = next;
                    continue;
                }

                if (++links > 40) return full;
                var root = Path.GetPathRoot(target) ?? string.Empty;
                // (a target that starts at the root of the drive, without the drive, is on the drive of the link)
                if (Path.IsPathRooted(target)) current = Path.IsPathFullyQualified(target) ? root : Path.GetPathRoot(current)!;
                foreach (var of in Parts(target, root).Reverse()) parts.Push(of);
            }

            return current;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return full;
        }

        static string[] Parts(string path, string root) => path[root.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// A path as written in a list file (the history, the hotlist, the tags): without blank space at its ends,
    /// unless a file or directory has those in its name (Linux and macOS allow it) and is there
    /// </summary>
    internal static string ListedPath(string written)
    {
        var path = written.Trim();
        // (Windows has no names ending with blank space, and finds "notes.txt " as "notes.txt")
        if (OperatingSystem.IsWindows()) return path;
        return path.Length > 0 && written != path && Exists(written) ? written : path;
    }

    // A link to a file or directory (the link is deleted or moved, never what it points to)
    private static bool IsLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// The number of files and directories in a directory (all levels), as far as they can be read
    /// </summary>
    internal static (int Files, int Directories) Count(string directory)
    {
        var files = 0;
        var directories = 0;
        if (IsLink(directory)) return (0, 0);
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.None
            };
            foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos("*", options))
            {
                if ((entry.Attributes & FileAttributes.Directory) != 0)
                {
                    directories++;
                }
                else
                {
                    files++;
                }
            }
        }
        catch
        {
            // The number is only for information
        }

        return (files, directories);
    }

    /// <summary>
    /// Create a directory in a directory
    /// </summary>
    internal static string CreateDirectory(string parent, string name, out string newPath)
    {
        newPath = string.Empty;
        name = name.Trim();
        var problem = Tools.FileNameProblem(name);
        if (problem is not null) return problem;
        var path = Path.Combine(parent, name);
        if (Exists(path)) return DialogText.NameExists;
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e)
        {
            return e.Message;
        }

        newPath = path;
        return DialogText.Success;
    }

    /// <summary>
    /// Give a file or directory a new name
    /// </summary>
    internal static string Rename(string path, string newName, out string newPath)
    {
        newPath = string.Empty;
        newName = newName.Trim();
        var problem = Tools.FileNameProblem(newName);
        if (problem is not null) return problem;
        var directory = Path.GetDirectoryName(Trimmed(path));
        if (directory is null) return DialogText.InvalidFileName;
        var target = Path.Combine(directory, newName);
        var oldName = Path.GetFileName(Trimmed(path));
        if (oldName == newName)
        {
            newPath = target;
            return DialogText.Success;
        }

        // Only the case of the name can differ ("notes.txt" to "Notes.txt") where names are not case sensitive
        var caseOnly = SamePath(path, target) && string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase);
        if (!caseOnly && Exists(target)) return DialogText.NameExists;
        try
        {
            if (Directory.Exists(path) && !File.Exists(path))
            {
                if (caseOnly)
                {
                    // A directory cannot be moved to itself: go by another name
                    var temporary = UniquePath(directory, newName + "-" + Guid.NewGuid().ToString("N")[..8]);
                    Directory.Move(path, temporary);
                    Directory.Move(temporary, target);
                }
                else
                {
                    Directory.Move(path, target);
                }
            }
            else
            {
                File.Move(path, target);
            }
        }
        catch (Exception e)
        {
            return e.Message;
        }

        newPath = target;
        return DialogText.Success;
    }

    /// <summary>
    /// A path in a directory that is not in use: the name itself, or "name-copy", "name-copy2" ...
    /// </summary>
    private static string UniquePath(string directory, string name)
    {
        var path = Path.Combine(directory, name);
        if (!Exists(path)) return path;
        var isDirectory = Directory.Exists(path);
        var stem = isDirectory ? name : Path.GetFileNameWithoutExtension(name);
        var extension = isDirectory ? string.Empty : Path.GetExtension(name);
        for (var number = 1; ; number++)
        {
            path = Path.Combine(directory, stem + CopySuffix + (number == 1 ? string.Empty : number.ToString()) +
                                           extension);
            if (!Exists(path)) return path;
        }
    }

    /// <summary>
    /// Copy a file or directory to a directory. A copy made in the directory where the original is
    /// (a duplicate) gets a new name.
    /// </summary>
    /// <param name="source">The file or directory</param>
    /// <param name="targetDirectory">The directory to copy it to</param>
    /// <param name="newPath">The path of the copy</param>
    /// <param name="progress">Called with the name of each file before it is copied. Returns false to cancel</param>
    internal static string Copy(string source, string targetDirectory, out string newPath,
        Func<string, bool>? progress = null)
    {
        newPath = string.Empty;
        var name = Path.GetFileName(Trimmed(source));
        var isDirectory = Directory.Exists(source) && !File.Exists(source);
        if (!isDirectory && !File.Exists(source)) return DialogText.FileNotFound;
        if (!Directory.Exists(targetDirectory)) return DialogText.DirectoryNotFound;
        if (isDirectory && IsIntoItself(source, targetDirectory, false))
        {
            return DialogText.FileIntoItself;
        }

        var sourceDirectory = Path.GetDirectoryName(Trimmed(source)) ?? string.Empty;
        var target = SamePath(sourceDirectory, targetDirectory)
            ? UniquePath(targetDirectory, name)
            : Path.Combine(targetDirectory, name);
        if (Exists(target)) return DialogText.ErrorFileAlreadyExist;
        try
        {
            if (!isDirectory)
            {
                File.Copy(source, target, false);
            }
            else if (!CopyTree(source, target, progress))
            {
                // Canceled: remove what was copied
                Directory.Delete(target, true);
                return DialogText.FileCanceled;
            }
        }
        catch (Exception e)
        {
            // Do not leave half a copy of a directory
            try
            {
                if (isDirectory && Directory.Exists(target)) Directory.Delete(target, true);
            }
            catch
            {
                // The error of the copy is the one to show
            }

            return e.Message;
        }

        newPath = target;
        return DialogText.Success;
    }

    // A directory copied to a new one. Not into itself under another name that no path tells (a drive letter for a folder
    // with subst, a share of it, a drive mounted twice): it would be copied without end, and a move would then delete the
    // copy with the original. The new directory gets a mark, which must not be found in the directory to copy
    private static bool CopyTree(string source, string target, Func<string, bool>? progress)
    {
        Directory.CreateDirectory(target);
        var mark = ".beeline-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.Combine(target, mark));
        try
        {
            var inIt = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            if (Directory.EnumerateDirectories(source, mark, inIt).Any()) throw new IOException(DialogText.FileIntoItself);
        }
        finally
        {
            Directory.Delete(Path.Combine(target, mark));
        }

        return CopyDirectory(source, target, progress);
    }

    private static bool CopyDirectory(string source, string target, Func<string, bool>? progress)
    {
        Directory.CreateDirectory(target);
        var info = new DirectoryInfo(source);
        foreach (var file in info.EnumerateFiles())
        {
            if (progress is not null && !progress(file.Name)) return false;
            // On Linux and macOS a link to a file is copied as a link, as cp -a does (a link to a file that is not
            // there cannot be copied as a file). Windows makes links only for an administrator or in developer
            // mode: there the file it points to is copied
            if (file.LinkTarget is not null && !OperatingSystem.IsWindows())
            {
                File.CreateSymbolicLink(Path.Combine(target, file.Name), file.LinkTarget);
            }
            else
            {
                file.CopyTo(Path.Combine(target, file.Name), false);
            }
        }

        foreach (var directory in info.EnumerateDirectories())
        {
            var copy = Path.Combine(target, directory.Name);
            if (directory.LinkTarget is not null)
            {
                // A link is copied as a link: what it points to is not followed
                Directory.CreateSymbolicLink(copy, directory.LinkTarget);
            }
            else if (!CopyDirectory(directory.FullName, copy, progress))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Move a file or directory to another directory
    /// </summary>
    /// <param name="source">The file or directory</param>
    /// <param name="targetDirectory">The directory to move it to</param>
    /// <param name="newPath">The new path</param>
    /// <param name="progress">Called with the name of each file when the files have to be copied (to another
    /// drive). Returns false to cancel</param>
    internal static string Move(string source, string targetDirectory, out string newPath,
        Func<string, bool>? progress = null)
    {
        newPath = string.Empty;
        var name = Path.GetFileName(Trimmed(source));
        var isDirectory = Directory.Exists(source) && !File.Exists(source);
        if (!isDirectory && !File.Exists(source)) return DialogText.FileNotFound;
        if (!Directory.Exists(targetDirectory)) return DialogText.DirectoryNotFound;
        var sourceDirectory = Path.GetDirectoryName(Trimmed(source)) ?? string.Empty;
        if (SamePath(sourceDirectory, targetDirectory)) return DialogText.FileAlreadyThere;
        if (isDirectory && IsIntoItself(source, targetDirectory, true))
        {
            return DialogText.FileIntoItself;
        }

        var target = Path.Combine(targetDirectory, name);
        if (Exists(target)) return DialogText.ErrorFileAlreadyExist;
        try
        {
            if (!isDirectory)
            {
                File.Move(source, target, false);
            }
            else
            {
                try
                {
                    Directory.Move(source, target);
                }
                catch (IOException e) when (!IsLink(source) && !Directory.Exists(target) &&
                                            IsOtherDrive(e, source, targetDirectory))
                {
                    // To another drive: copy the directory, and remove the original when all of it is copied.
                    // Only then: a directory that cannot be moved for another reason (a file in it is open) is
                    // left as it is, and the error is told
                    var result = Copy(source, targetDirectory, out _, progress);
                    if (result != DialogText.Success) return result;
                    Directory.Delete(source, true);
                }
            }
        }
        catch (Exception e)
        {
            return e.Message;
        }

        newPath = target;
        return DialogText.Success;
    }

    // A directory move that failed because the target is on another drive: Windows checks the drives first (or
    // tells ERROR_NOT_SAME_DEVICE). On Linux and macOS .NET tells EXDEV (18) with an IOException without the number
    // (the HResult of IOException itself), where other errors carry theirs: only such an error counts, and only when
    // the directory the source is in and the target are on different mounts. (Not the source itself: a directory that
    // is a mount point cannot be moved, and copying it would empty the drive mounted there)
    internal static bool IsOtherDrive(IOException error, string source, string targetDirectory)
    {
        if (!OperatingSystem.IsWindows())
        {
            const int ioError = unchecked((int)0x80131620); // COR_E_IO
            if ((error.HResult & 0xFFFF) == 18) return true;
            if (error.HResult != ioError) return false;
            var parent = Path.GetDirectoryName(Path.GetFullPath(Trimmed(source))) ?? source;
            return !string.Equals(MountPointOf(parent), MountPointOf(targetDirectory), StringComparison.Ordinal);
        }

        const int notSameDevice = unchecked((int)0x80070011);
        return error.HResult == notSameDevice || !string.Equals(Path.GetPathRoot(Path.GetFullPath(source)),
            Path.GetPathRoot(Path.GetFullPath(targetDirectory)), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The mount point a path is on, on Linux and macOS: the longest of the mounted directories that the path is in
    /// ("/" when none can be read). Links in the path are not followed
    /// </summary>
    internal static string MountPointOf(string path)
    {
        var full = Path.GetFullPath(path).TrimEnd('/');
        var found = "/";
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                var root = drive.RootDirectory.FullName.TrimEnd('/');
                if (root.Length < found.Length || root.Length == 0) continue;
                if (full == root || full.StartsWith(root + "/", StringComparison.Ordinal)) found = root;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The mounts cannot be read: all is taken as one
        }

        return found;
    }

    /// <summary>
    /// The trash: the directory "trash" in the data directory, for all that "delete" deletes. It goes with the data
    /// directory when Beeline is copied or backed up
    /// </summary>
    private const string TrashName = "trash"; // English: the name of a directory

    /// <summary>
    /// The trash directory, for tests
    /// </summary>
    internal static string? TrashOverride { get; set; }

    /// <summary>
    /// The trash directory (it is made when the first file is moved to it)
    /// </summary>
    internal static string TrashDirectory =>
        Path.GetFullPath(TrashOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), TrashName));

    /// <summary>
    /// "delete" moves to the trash (setting "deletetotrash", on unless turned off). Off: the
    /// files are deleted at once and cannot be recovered
    /// </summary>
    internal static bool DeleteToTrash { get; set; } = true;

    /// <summary>
    /// The list in the trash of what was moved there: one line for each, with its name in the trash, when it was
    /// deleted and where it was
    /// </summary>
    internal const string TrashListName = "trash.txt"; // English: the name of a file

    /// <summary>
    /// True if a file or directory can be moved to the trash: not the trash itself, something in it (deleting
    /// there is for good), or a directory the trash is in
    /// </summary>
    internal static bool CanTrash(string path, string trashDirectory)
    {
        return !SamePath(path, trashDirectory) && !IsInside(path, trashDirectory) && !IsInside(trashDirectory, path);
    }

    // The part of a directory copied before the copying stopped
    // (logged here: the shell logs that the move failed, and this tells what was left of it)
    private static void RemovePartialCopy(string target)
    {
        if (!Directory.Exists(target)) return;
        try
        {
            Directory.Delete(target, true);
            EventLog.Add(DialogText.LogFile + "Partial copy removed from the trash: " + target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left in the trash: it can be deleted there
            EventLog.Add(DialogText.LogFile + "Partial copy left in the trash: " + target + " (" + e.Message + ")");
        }
    }

    /// <summary>
    /// A name for a file Beeline keeps of a file of the user (in the trash): one that can be made on
    /// every file system, also FAT and exFAT on a memory stick (no : ? * " &lt; &gt; | \ / or control
    /// characters, no blank space or dot at the end), and short enough to have a time or a code added: at most
    /// maxBytes in UTF-8, as Linux and macOS count a name (255 bytes; a letter like "ø" takes two), never splitting
    /// a character. The real name is kept in the list of the trash, and in the copy
    /// </summary>
    internal static string StoredName(string name, int maxBytes = 180)
    {
        var chars = name.Select(c => c is ':' or '?' or '*' or '"' or '<' or '>' or '|' or '\\' or '/' ||
                                     char.IsControl(c)
            ? '_'
            : c).ToArray();
        var stored = new string(chars);
        var end = 0;
        var bytes = 0;
        while (end < stored.Length)
        {
            var length = char.IsSurrogatePair(stored, end) ? 2 : 1;
            var size = System.Text.Encoding.UTF8.GetByteCount(stored.AsSpan(end, length));
            if (bytes + size > maxBytes) break;
            bytes += size;
            end += length;
        }

        stored = stored[..end].TrimEnd(' ', '.');
        return stored.Length > 0 ? stored : "_";
    }

    /// <summary>
    /// Move a file or directory to the trash, under a name of its own there that starts with the time
    /// ("2026-10-22 14.03.11 chapter 1.md"), and add where it was to the list in the trash. The trash is made if
    /// it is not there
    /// </summary>
    /// <param name="path">The file or directory</param>
    /// <param name="trashDirectory">The trash</param>
    /// <param name="trashedPath">Where it is in the trash</param>
    /// <param name="progress">Called with the name of each file when the files have to be copied (the trash is
    /// on another drive). Returns false to cancel</param>
    internal static string MoveToTrash(string path, string trashDirectory, out string trashedPath,
        Func<string, bool>? progress = null)
    {
        trashedPath = string.Empty;
        var isDirectory = Directory.Exists(path) && !File.Exists(path);
        if (!isDirectory && !File.Exists(path)) return DialogText.FileNotFound;
        if (!CanTrash(path, trashDirectory)) return DialogText.TrashNotPossible;
        // (taken in UTC; the name of the file in the trash and trash.txt are read by people: local time)
        var deleted = DateTime.UtcNow;
        var name = IsoDateTime.Local(deleted, "yyyy-MM-dd HH.mm.ss ") +
                   StoredName(Path.GetFileName(Trimmed(path)));
        try
        {
            FileIo.CreateDirectory(trashDirectory);
            var target = UniquePath(trashDirectory, name);
            if (!isDirectory)
            {
                // (to another drive the file is copied, and the original removed)
                File.Move(path, target, false);
            }
            else
            {
                try
                {
                    Directory.Move(path, target);
                }
                catch (IOException e) when (!IsLink(path) && !Directory.Exists(target) &&
                                            IsOtherDrive(e, path, trashDirectory))
                {
                    // As when it is moved to another drive: the original is removed when all of it is copied. A
                    // copy that stops (a file that cannot be read, a full disk) is removed again: the original stays
                    bool copied;
                    try
                    {
                        copied = CopyTree(path, target, progress);
                    }
                    catch
                    {
                        RemovePartialCopy(target);
                        throw;
                    }

                    if (!copied)
                    {
                        RemovePartialCopy(target);
                        return DialogText.FileCanceled;
                    }

                    Directory.Delete(path, true);
                }
            }

            trashedPath = target;
        }
        catch (Exception e)
        {
            return e.Message;
        }

        try
        {
            // LF on all systems, as the other lists. The list is only for finding where it was
            var list = Path.Combine(trashDirectory, TrashListName);
            var line = Path.GetFileName(trashedPath) + "\t" +
                       IsoDateTime.Local(deleted, "yyyy-MM-dd HH:mm:ss") +
                       "\t" + Path.GetFullPath(path) + "\n";
            if (!File.Exists(list))
            {
                // English: the list is read by people, in any language
                line = "# Beeline: what was moved to the trash (name in the trash, when, where it was)\n" + line;
            }

            FileIo.AppendText(list, line);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It is in the trash: the list is only a help to find where it came from
        }

        return DialogText.Success;
    }

    /// <summary>
    /// Delete a file, or a directory with all its content. This cannot be undone
    /// </summary>
    internal static string Delete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            else if (Directory.Exists(path))
            {
                // Only the link is removed if it is a link to a directory
                Directory.Delete(path, !IsLink(path));
            }
            else
            {
                return DialogText.FileNotFound;
            }
        }
        catch (Exception e)
        {
            return e.Message;
        }

        return DialogText.Success;
    }
}
