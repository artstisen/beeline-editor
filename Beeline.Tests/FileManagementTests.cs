namespace Beeline.Tests;

[Collection("Static state")]
public class FileManagementTests : IDisposable
{
    private readonly string _root;

    public FileManagementTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "beeline_files_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    private string In(params string[] parts) => Path.Combine([_root, .. parts]);

    private string MakeFile(string text, params string[] parts)
    {
        var path = In(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void ALineWithANul_InAListFile_IsSkipped()
    {
        FileHistory.Parse("2026-11-01T10:00:00Z\t" + In("a\0b.md") + "\n2026-11-01T10:00:00Z\t" + In("c\0d.md") + "\n");
        Assert.Empty(FileHistory.Items);
        DirectoryHotlist.Parse(In("a\0b") + "\n" + In("c\0d") + "\n");
        Assert.Empty(DirectoryHotlist.Items);
        Assert.False(FileOperations.IsListedPath(In("a\0b.md")));
        Assert.True(FileOperations.IsListedPath(In("a.md")));
        // (a path longer than any system takes)
        FileHistory.Parse("2026-11-01 10:00Z\t" + In("a.md") + "\n2026-11-01 10:00Z\t" + In(new string('a', 40000)) + "\n");
        Assert.Single(FileHistory.Items);
        FileHistory.Parse(string.Empty);
    }

    [Fact]
    public void ADirectory_IsNotCopiedOrMovedIntoItself_ThroughALink()
    {
        MakeFile("x", "a", "one.md");
        MakeFile("x", "a", "b", "two.md");
        MakeDirectoryLink(In("link"), In("a", "b"));
        Assert.True(Directory.Exists(In("link")));
        try
        {
            Assert.Equal(DialogText.FileIntoItself, FileOperations.Copy(In("a"), In("link"), out _));
            Assert.Equal(DialogText.FileIntoItself, FileOperations.Move(In("a"), In("link"), out _));
            Assert.True(File.Exists(In("a", "b", "two.md")));
            Assert.False(Directory.Exists(In("a", "b", "a")));
            // A link is moved as a link, also into the directory it points to
            Assert.Equal(DialogText.Success, FileOperations.Move(In("link"), In("a", "b"), out _));
        }
        finally
        {
            foreach (var link in new[] { In("link"), In("a", "b", "link") }.Where(Directory.Exists)) Directory.Delete(link);
        }
    }

    // (a junction on Windows, which needs no rights, as a symbolic link does)
    internal static void MakeDirectoryLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
            ["/c", "mklink", "/J", link, target])
        { CreateNoWindow = true })!;
        made.WaitForExit();
    }

    // A drive letter for a folder (subst): the directory is inside itself under another root
    [Fact]
    public void ADirectory_IsNotCopiedOrMovedIntoItself_ThroughAnotherDriveLetter()
    {
        if (!OperatingSystem.IsWindows()) return;
        var letter = "ZYXWVUTSRQ".FirstOrDefault(c => !Directory.Exists(c + ":\\"));
        if (letter == default) return;
        MakeFile("x", "s", "one.md");
        MakeFile("x", "s", "b", "two.md");
        // (the drive is a folder in the directory, so no part of its path is that of the directory)
        Command("subst", letter + ":", In("s", "b"));
        try
        {
            if (!Directory.Exists(letter + ":\\")) return;
            var copied = 0;
            bool Progress(string name) => ++copied < 50;
            Assert.Equal(DialogText.FileIntoItself, FileOperations.Copy(In("s"), letter + ":\\", out _, Progress));
            Assert.Equal(DialogText.FileIntoItself, FileOperations.Move(In("s"), letter + ":\\", out _, Progress));
            Assert.Equal(0, copied);
            Assert.Equal(["two.md"], Directory.EnumerateFileSystemEntries(In("s", "b")).Select(Path.GetFileName));
            Assert.True(File.Exists(In("s", "one.md")));
            // (another directory of the same drive is copied there, and no mark is left in it)
            MakeFile("y", "t", "three.md");
            Assert.Equal(DialogText.Success, FileOperations.Copy(In("t"), letter + ":\\", out var copy));
            Assert.Equal(["three.md"], Directory.EnumerateFileSystemEntries(copy).Select(Path.GetFileName));
        }
        finally
        {
            Command("subst", letter + ":", "/d");
        }
    }

    private static void Command(params string[] words)
    {
        using var run = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
            ["/c", .. words])
        { CreateNoWindow = true })!;
        run.WaitForExit();
    }

    [UnixFact]
    public void ALinkWithALinkedFolderBeforeTheDots_IsTheFileTheSystemOpens()
    {
        MakeFile("right", "other", "notes.md");
        MakeFile("wrong", "notes.md");
        Directory.CreateDirectory(In("other", "x"));
        Directory.CreateSymbolicLink(In("sub"), In("other", "x"));
        File.CreateSymbolicLink(In("link.md"), "sub/../notes.md");
        Assert.Equal("right", File.ReadAllText(In("link.md")));
        FileIo.WriteAllBytesSafe(In("link.md"), "new"u8.ToArray());
        Assert.Equal("new", File.ReadAllText(In("other", "notes.md")));
        Assert.Equal("wrong", File.ReadAllText(In("notes.md")));
    }

    [UnixFact]
    public void LinksThatPointToEachOther_AreNoFile()
    {
        File.CreateSymbolicLink(In("a.md"), "b.md");
        File.CreateSymbolicLink(In("b.md"), "a.md");
        File.CreateSymbolicLink(In("self.md"), "self.md");
        foreach (var name in new[] { "a.md", "b.md", "self.md" })
        {
            Assert.False(FileOperations.IsFileThere(In(name)));
            Assert.Equal(In(name), FileOperations.LinkedFile(In(name)));
        }
    }

    [UnixFact]
    public void ARelativeLink_InALinkedDirectory_IsTheFileTheSystemOpens()
    {
        MakeFile("right", "real", "notes.md");
        MakeFile("wrong", "notes.md");
        Directory.CreateDirectory(In("real", "sub"));
        File.CreateSymbolicLink(In("real", "sub", "link.md"), "../notes.md");
        Directory.CreateSymbolicLink(In("away"), In("real", "sub"));
        Assert.Equal("right", File.ReadAllText(In("away", "link.md")));
        FileIo.WriteAllBytesSafe(In("away", "link.md"), "new"u8.ToArray());
        Assert.Equal("new", File.ReadAllText(In("real", "notes.md")));
        Assert.Equal("wrong", File.ReadAllText(In("notes.md")));
        Assert.Equal(3, FileOperations.FileLength(In("away", "link.md")));
    }

    [Fact]
    public void AFileOfTheSameName_IsTheSame_UnlessTheDriveTellsTheCaseApart()
    {
        var path = MakeFile("x", "Plot.md");
        var other = In("plot.md");
        // (one file under two names, or two: as the drive is)
        Assert.True(FileOperations.SameFile(path, path));
        Assert.Equal(FileOperations.SameFile(path, other), FileOperations.SameFile(other, path));
        Assert.Equal(File.Exists(other) && FileOperations.NamesIgnoreCase, FileOperations.SameFile(path, other));
    }

    [Fact]
    public void Paths_AreCompared()
    {
        Assert.True(FileOperations.SamePath(In("a"), In("a") + Path.DirectorySeparatorChar));
        Assert.False(FileOperations.SamePath(In("a"), In("b")));
        Assert.True(FileOperations.IsInside(In("a", "b.txt"), In("a")));
        Assert.True(FileOperations.IsInside(In("a", "b", "c"), In("a")));
        Assert.False(FileOperations.IsInside(In("a"), In("a")));
        Assert.False(FileOperations.IsInside(In("ab", "c"), In("a")));
    }

    [Fact]
    public void FollowedPath_IsTheNewPathOfTheFileOrOfTheDirectoryItIsIn()
    {
        Assert.Equal(In("b"), FileOperations.FollowedPath(In("a"), In("a"), In("b")));
        Assert.Equal(In("b"), FileOperations.FollowedPath(In("a") + Path.DirectorySeparatorChar, In("a"), In("b")));
        Assert.Equal(In("b", "c", "d.md"), FileOperations.FollowedPath(In("a", "c", "d.md"), In("a"), In("b")));
        Assert.Equal(In("x", "c"), FileOperations.FollowedPath(In("a", "c"), In("a"), In("x", ".", "y", "..")));
        Assert.Null(FileOperations.FollowedPath(In("ab", "c"), In("a"), In("b")));
        Assert.Null(FileOperations.FollowedPath(In("a"), In("a", "c"), In("b")));
    }

    [Fact]
    public void FollowedPath_TakesLetterCaseAsTheSystemDoes()
    {
        // Windows and macOS: "A" is the directory "a", which was renamed (also when only its case changed)
        // Linux: "A" is another directory, and does not follow
        var followed = FileOperations.FollowedPath(In("A", "x.md"), In("a"), In("b"));
        if (FileOperations.NamesIgnoreCase) Assert.Equal(In("b", "x.md"), followed);
        else Assert.Null(followed);
        Assert.Equal(In("Proj", "x.md"), FileOperations.FollowedPath(In("proj", "x.md"), In("proj"), In("Proj")));
    }

    [UnixFact]
    public void FollowedPath_OnLinux_LeavesADirectoryThatDiffersInCase()
    {
        if (FileOperations.NamesIgnoreCase) return;
        Assert.Null(FileOperations.FollowedPath(In("Draft", "x.md"), In("draft"), In("final")));
        Assert.False(FileOperations.SamePath(In("Draft"), In("draft")));
    }

    [Fact]
    public void CreateDirectory_RefusesBadAndUsedNames()
    {
        Assert.Equal(DialogText.Success, FileOperations.CreateDirectory(_root, " new ", out var path));
        Assert.Equal(In("new"), path);
        Assert.True(Directory.Exists(path));
        Assert.Equal(DialogText.NameExists, FileOperations.CreateDirectory(_root, "new", out _));
        Assert.Equal(DialogText.NameCharacter('/'), FileOperations.CreateDirectory(_root, "a/b", out _));
        Assert.Equal(DialogText.InvalidFileName, FileOperations.CreateDirectory(_root, "..", out _));
        Assert.Equal(DialogText.InvalidFileName, FileOperations.CreateDirectory(_root, " ", out _));
    }

    [Fact]
    public void FileNameProblem_TellsWhatIsWrong_TheSameOnAllPlatforms()
    {
        Assert.Null(Tools.FileNameProblem("notes.md"));
        Assert.Null(Tools.FileNameProblem("my notes (2).txt"));
        Assert.Null(Tools.FileNameProblem(".gitignore"));
        Assert.Null(Tools.FileNameProblem("console.txt"));
        Assert.Equal(DialogText.InvalidFileName, Tools.FileNameProblem(""));
        Assert.Equal(DialogText.InvalidFileName, Tools.FileNameProblem(".."));
        foreach (var c in "\\/:*?\"<>|")
        {
            Assert.Equal(DialogText.NameCharacter(c), Tools.FileNameProblem("a" + c + "b.txt"));
        }

        Assert.Equal(DialogText.NameControlCharacters, Tools.FileNameProblem("a\tb"));
        Assert.Equal(DialogText.NameEnd, Tools.FileNameProblem("notes."));
        Assert.Equal(DialogText.NameEnd, Tools.FileNameProblem("notes "));
        Assert.Equal(DialogText.NameTooLong, Tools.FileNameProblem(new string('a', 256)));
        Assert.Equal(DialogText.NameReserved("CON"), Tools.FileNameProblem("con"));
        Assert.Equal(DialogText.NameReserved("LPT1"), Tools.FileNameProblem("Lpt1.txt"));
        Assert.Equal(DialogText.NameReserved("NUL"), Tools.FileNameProblem("nul.tar.gz"));
    }

    [Fact]
    public void Rename_FilesAndDirectories()
    {
        var file = MakeFile("text", "a.txt");
        Assert.Equal(DialogText.Success, FileOperations.Rename(file, "b.txt", out var renamed));
        Assert.Equal("text", File.ReadAllText(renamed));
        Assert.False(File.Exists(file));

        MakeFile("x", "dir", "inside.txt");
        Assert.Equal(DialogText.Success, FileOperations.Rename(In("dir"), "other", out var directory));
        Assert.True(File.Exists(Path.Combine(directory, "inside.txt")));

        // Nothing is overwritten
        MakeFile("other", "c.txt");
        Assert.Equal(DialogText.NameExists, FileOperations.Rename(renamed, "c.txt", out _));
        Assert.Equal(DialogText.NameExists, FileOperations.Rename(renamed, "other", out _));
        Assert.Equal(DialogText.NameCharacter('/'), FileOperations.Rename(renamed, "a/b", out _));
        Assert.Equal("text", File.ReadAllText(renamed));
    }

    [Fact]
    public void Rename_OnlyTheCase()
    {
        var file = MakeFile("text", "notes.txt");
        Assert.Equal(DialogText.Success, FileOperations.Rename(file, "Notes.txt", out _));
        Assert.Contains("Notes.txt", Directory.GetFiles(_root).Select(Path.GetFileName));
        MakeFile("x", "folder", "f.txt");
        Assert.Equal(DialogText.Success, FileOperations.Rename(In("folder"), "Folder", out _));
        Assert.Contains("Folder", Directory.GetDirectories(_root).Select(Path.GetFileName));
        Assert.True(File.Exists(In("Folder", "f.txt")));
    }

    [Fact]
    public void Copy_ToAnotherDirectory()
    {
        var file = MakeFile("text", "a.txt");
        Directory.CreateDirectory(In("target"));
        Assert.Equal(DialogText.Success, FileOperations.Copy(file, In("target"), out var copy));
        Assert.Equal(In("target", "a.txt"), copy);
        Assert.Equal("text", File.ReadAllText(copy));
        Assert.True(File.Exists(file));
        // Nothing is overwritten
        Assert.Equal(DialogText.ErrorFileAlreadyExist, FileOperations.Copy(file, In("target"), out _));
        Assert.Equal(DialogText.DirectoryNotFound, FileOperations.Copy(file, In("missing"), out _));
        Assert.Equal(DialogText.FileNotFound, FileOperations.Copy(In("missing.txt"), In("target"), out _));
    }

    [Fact]
    public void Copy_InTheSameDirectory_GetsANewName()
    {
        var file = MakeFile("text", "a.txt");
        Assert.Equal(DialogText.Success, FileOperations.Copy(file, _root, out var first));
        Assert.Equal(In("a-copy.txt"), first);
        Assert.Equal(DialogText.Success, FileOperations.Copy(file, _root, out var second));
        Assert.Equal(In("a-copy2.txt"), second);

        MakeFile("x", "dir", "f.txt");
        Assert.Equal(DialogText.Success, FileOperations.Copy(In("dir"), _root, out var directory));
        Assert.Equal(In("dir-copy"), directory);
        Assert.True(File.Exists(In("dir-copy", "f.txt")));
    }

    [Fact]
    public void Copy_Directory_WithAllItsContent()
    {
        MakeFile("1", "dir", "one.txt");
        MakeFile("2", "dir", "sub", "two.txt");
        Directory.CreateDirectory(In("dir", "empty"));
        Directory.CreateDirectory(In("target"));
        var names = new List<string>();
        Assert.Equal(DialogText.Success, FileOperations.Copy(In("dir"), In("target"), out var copy, name =>
        {
            names.Add(name);
            return true;
        }));
        Assert.Equal("1", File.ReadAllText(Path.Combine(copy, "one.txt")));
        Assert.Equal("2", File.ReadAllText(Path.Combine(copy, "sub", "two.txt")));
        Assert.True(Directory.Exists(Path.Combine(copy, "empty")));
        Assert.Equal(["one.txt", "two.txt"], names.OrderBy(n => n));
        // Not into itself
        Assert.Equal(DialogText.FileIntoItself, FileOperations.Copy(In("dir"), In("dir", "sub"), out _));
        Assert.Equal(DialogText.FileIntoItself, FileOperations.Copy(In("dir"), In("dir"), out _));
    }

    [Fact]
    public void Copy_Canceled_LeavesNothing()
    {
        MakeFile("1", "dir", "one.txt");
        MakeFile("2", "dir", "sub", "two.txt");
        Directory.CreateDirectory(In("target"));
        Assert.Equal(DialogText.FileCanceled,
            FileOperations.Copy(In("dir"), In("target"), out _, name => name != "two.txt"));
        Assert.False(Directory.Exists(In("target", "dir")));
        Assert.True(File.Exists(In("dir", "sub", "two.txt")));
    }

    [Fact]
    public void Move_FilesAndDirectories()
    {
        var file = MakeFile("text", "a.txt");
        MakeFile("x", "dir", "sub", "f.txt");
        Directory.CreateDirectory(In("target"));
        Assert.Equal(DialogText.Success, FileOperations.Move(file, In("target"), out var moved));
        Assert.Equal("text", File.ReadAllText(moved));
        Assert.False(File.Exists(file));
        Assert.Equal(DialogText.Success, FileOperations.Move(In("dir"), In("target"), out var directory));
        Assert.True(File.Exists(Path.Combine(directory, "sub", "f.txt")));
        Assert.False(Directory.Exists(In("dir")));

        // Refused: already there, into itself, and a name that is in use
        Assert.Equal(DialogText.FileAlreadyThere, FileOperations.Move(moved, In("target"), out _));
        Assert.Equal(DialogText.FileIntoItself,
            FileOperations.Move(In("target", "dir"), In("target", "dir", "sub"), out _));
        MakeFile("other", "a.txt");
        Assert.Equal(DialogText.ErrorFileAlreadyExist, FileOperations.Move(In("a.txt"), In("target"), out _));
        Assert.Equal("text", File.ReadAllText(moved));
    }

    [Fact]
    public void Delete_AndCount()
    {
        var file = MakeFile("text", "a.txt");
        MakeFile("1", "dir", "one.txt");
        MakeFile("2", "dir", "sub", "two.txt");
        Assert.Equal((2, 1), FileOperations.Count(In("dir")));
        Assert.Equal(DialogText.Success, FileOperations.Delete(file));
        Assert.False(File.Exists(file));
        Assert.Equal(DialogText.Success, FileOperations.Delete(In("dir")));
        Assert.False(Directory.Exists(In("dir")));
        Assert.Equal(DialogText.FileNotFound, FileOperations.Delete(file));
    }

    [Fact]
    public void MoveToTrash_KeepsFilesAndDirectories_AndWhereTheyWere()
    {
        var trash = In("projects", ".trash");
        var file = MakeFile("text", "projects", "novel", "chapter 1.md");
        MakeFile("1", "projects", "novel", "notes", "one.md");
        Assert.Equal(DialogText.Success, FileOperations.MoveToTrash(file, trash, out var trashedFile));
        Assert.False(File.Exists(file));
        Assert.Equal("text", File.ReadAllText(trashedFile));
        Assert.Equal(trash, Path.GetDirectoryName(trashedFile));
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d\.\d\d\.\d\d chapter 1\.md$", Path.GetFileName(trashedFile));
        // The same name again: a name of its own
        MakeFile("again", "projects", "novel", "chapter 1.md");
        Assert.Equal(DialogText.Success, FileOperations.MoveToTrash(file, trash, out var again));
        Assert.NotEqual(trashedFile, again);
        Assert.Equal("again", File.ReadAllText(again));
        // A directory, with its content
        Assert.Equal(DialogText.Success, FileOperations.MoveToTrash(In("projects", "novel", "notes"), trash,
            out var trashedDirectory));
        Assert.Equal("1", File.ReadAllText(Path.Combine(trashedDirectory, "one.md")));
        // The list tells where each was
        var list = File.ReadAllText(Path.Combine(trash, FileOperations.TrashListName));
        Assert.StartsWith("# ", list);
        Assert.Contains(Path.GetFileName(trashedFile) + "\t", list);
        Assert.Contains("\t" + file + "\n", list);
        Assert.Contains("\t" + In("projects", "novel", "notes") + "\n", list);
        Assert.Equal(DialogText.FileNotFound, FileOperations.MoveToTrash(file, trash, out _));
    }

    [Fact]
    public void MoveToTrash_IsRefused_ForTheTrashAndWhatHoldsIt()
    {
        var trash = In("projects", ".trash");
        var inTrash = MakeFile("x", "projects", ".trash", "old.md");
        Assert.False(FileOperations.CanTrash(trash, trash));
        Assert.False(FileOperations.CanTrash(inTrash, trash));
        Assert.False(FileOperations.CanTrash(In("projects"), trash));
        Assert.True(FileOperations.CanTrash(MakeFile("y", "projects", "a.md"), trash));
        Assert.Equal(DialogText.TrashNotPossible, FileOperations.MoveToTrash(inTrash, trash, out _));
        Assert.Equal(DialogText.TrashNotPossible, FileOperations.MoveToTrash(In("projects"), trash, out _));
        Assert.True(File.Exists(inTrash));
    }

    [Fact]
    public void SavingAFile_KeepsTheTimeItWasCreated()
    {
        var file = MakeFile("old text", "note.txt");
        var created = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        File.SetCreationTimeUtc(file, created);
        File.SetLastWriteTimeUtc(file, created);

        FileIo.WriteAllBytesSafe(file, "new text"u8.ToArray());
        Assert.Equal("new text", File.ReadAllText(file));
        // The time it was changed is now
        Assert.True(File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddMinutes(-5));
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            Assert.Equal(created, File.GetCreationTimeUtc(file));
        }

        // A text file saved
        var textFile = TextFile.Load(file);
        Assert.Equal(DialogText.Success, textFile.Save("newer text"));
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            Assert.Equal(created, File.GetCreationTimeUtc(file));
        }

        // A new file is created now
        var other = In("new.txt");
        FileIo.WriteAllBytesSafe(other, "x"u8.ToArray());
        Assert.True(File.GetCreationTimeUtc(other) > DateTime.UtcNow.AddMinutes(-5));
        Assert.False(File.Exists(other + ".tmp"));
    }

    [Fact]
    public void SavingAFile_LeavesAFileWithItsNameAndTmp_AndKeepsItsPermissions()
    {
        // A file of the user's named as a temporary file could be
        var file = MakeFile("old text", "report.md");
        var users = MakeFile("the user's own file", "report.md.tmp");
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.Hidden);
        }
        else
        {
            File.SetUnixFileMode(file, File.GetUnixFileMode(file) | UnixFileMode.UserExecute);
        }

        FileIo.WriteAllBytesSafe(file, "new text"u8.ToArray());
        Assert.Equal("new text", File.ReadAllText(file));
        Assert.Equal("the user's own file", File.ReadAllText(users));
        // Nothing is left behind
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(file)!, "report.md*").Length);
        if (OperatingSystem.IsWindows())
        {
            Assert.True(File.GetAttributes(file).HasFlag(FileAttributes.Hidden));
        }
        else
        {
            Assert.True(File.GetUnixFileMode(file).HasFlag(UnixFileMode.UserExecute));
        }
    }

    [Fact]
    public void MovingADirectoryWithAnOpenFile_OnTheSameDrive_IsNotCopied()
    {
        var file = MakeFile("text", "project", "open.txt");
        MakeFile("more", "project", "other.txt");
        Directory.CreateDirectory(In("target"));
        string result;
        // Open as an editor has it: others can read it, not delete it
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            result = FileOperations.Move(In("project"), In("target"), out _);
        }

        if (OperatingSystem.IsWindows())
        {
            // Windows cannot move it while the file is open: it stays as it was, and nothing is copied
            Assert.NotEqual(DialogText.Success, result);
            Assert.True(File.Exists(In("project", "open.txt")));
            Assert.True(File.Exists(In("project", "other.txt")));
            Assert.False(Directory.Exists(In("target", "project")));
        }
        else
        {
            // Linux and macOS move it all the same
            Assert.Equal(DialogText.Success, result);
            Assert.True(File.Exists(In("target", "project", "open.txt")));
        }
    }

    [Fact]
    public void APathInAListFile_LosesBlankSpaceAtItsEnds_UnlessItIsInTheName()
    {
        var file = MakeFile("x", "notes.txt");
        Assert.Equal(file, FileOperations.ListedPath("  " + file + " "));
        Assert.Equal(file, FileOperations.ListedPath(file));
        // Linux and macOS allow a name ending with a blank space: it is kept when that file is there
        if (!OperatingSystem.IsWindows())
        {
            var spaced = MakeFile("y", "draft ");
            Assert.Equal(spaced, FileOperations.ListedPath(spaced));
        }
    }

    [LinksFact]
    public void SavingALink_WritesTheFileItPointsTo_AndTheLinkStays()
    {
        var target = MakeFile("old text", "real.txt");
        var link = In("link.txt");
        File.CreateSymbolicLink(link, target);

        FileIo.WriteAllBytesSafe(link, "new text"u8.ToArray());
        Assert.Equal("new text", File.ReadAllText(target));
        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.Equal("new text", File.ReadAllText(link));
    }

    [UnixFact]
    public void CopyingADirectory_OnLinuxAndMacOs_CopiesALinkToAFile_AsALink_AlsoOneToAFileNotThere()
    {
        MakeFile("text", "dir", "real.txt");
        File.CreateSymbolicLink(In("dir", "link.txt"), "real.txt");
        File.CreateSymbolicLink(In("dir", "gone.txt"), "missing.txt");
        Directory.CreateDirectory(In("target"));

        Assert.Equal(DialogText.Success, FileOperations.Copy(In("dir"), In("target"), out var copy));
        Assert.Equal("real.txt", new FileInfo(Path.Combine(copy, "link.txt")).LinkTarget);
        Assert.Equal("missing.txt", new FileInfo(Path.Combine(copy, "gone.txt")).LinkTarget);
        Assert.Equal("text", File.ReadAllText(Path.Combine(copy, "link.txt")));
    }

    [UnixFact]
    public void AMoveThatFailed_OnLinuxAndMacOs_IsToAnotherDrive_OnlyForTheErrorOfEXDEV_AndAnotherMount()
    {
        var source = Directory.CreateDirectory(In("dir")).FullName;
        Directory.CreateDirectory(In("target"));
        // (the IOException of .NET for EXDEV has the HResult of IOException itself; other errors carry their number)
        var crossDevice = new IOException("cross-device");
        var denied = new IOException("denied", 13);
        Assert.True(FileOperations.IsOtherDrive(new IOException("EXDEV", 18), source, In("target")));
        Assert.False(FileOperations.IsOtherDrive(denied, source, "/"));
        // The same mount: not another drive
        Assert.False(FileOperations.IsOtherDrive(crossDevice, source, In("target")));
        // A directory that is a mount point itself is on the mount of the directory it is in: moving it within that
        // mount is not to another drive (it would be copied, and the drive mounted there emptied)
        var mounted = DriveInfo.GetDrives().Select(drive => drive.RootDirectory.FullName.TrimEnd('/'))
            .FirstOrDefault(root => root.Length > 0 && Path.GetDirectoryName(root) == "/" &&
                                    FileOperations.MountPointOf("/tmp") == "/" && Directory.Exists(root));
        if (mounted is not null) Assert.False(FileOperations.IsOtherDrive(crossDevice, mounted, "/tmp"));
    }

    [UnixFact]
    public void MountPoint_OnLinuxAndMacOs_IsTheLongestMountedDirectoryThePathIsIn()
    {
        Assert.Equal("/", FileOperations.MountPointOf("/"));
        foreach (var drive in DriveInfo.GetDrives())
        {
            var root = drive.RootDirectory.FullName.TrimEnd('/');
            if (root.Length == 0) continue;
            // (a mount that is in another is the longer: the path is on it)
            Assert.Equal(root, FileOperations.MountPointOf(Path.Combine(root, "beeline-test-name")));
        }
    }

}
