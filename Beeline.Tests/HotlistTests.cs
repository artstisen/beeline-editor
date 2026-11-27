namespace Beeline.Tests;

/// <summary>
/// The directory hotlist: the file it is kept in, adding, moving and removing directories,
/// and directories that are renamed or moved
/// </summary>
[Collection("Static state")]
public class HotlistTests : IDisposable
{
    private readonly string _directory;

    public HotlistTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "beeline-hotlist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        DirectoryHotlist.FilePathOverride = Path.Combine(_directory, DirectoryHotlist.FileName);
        DirectoryHotlist.Clear();
    }

    public void Dispose()
    {
        DirectoryHotlist.FilePathOverride = null;
        DirectoryHotlist.Clear();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private string In(string name) => Path.GetFullPath(Path.Combine(_directory, name));

    private static IEnumerable<string> Paths() => DirectoryHotlist.Items.Select(entry => entry.Path);

    [Fact]
    public void Directories_AreAddedAtTheEnd_Once()
    {
        Assert.Equal(DirectoryHotlist.AddResult.Added, DirectoryHotlist.Add(In("a")));
        Assert.Equal(DirectoryHotlist.AddResult.Added, DirectoryHotlist.Add(In("b")));
        Assert.Equal(DirectoryHotlist.AddResult.AlreadyThere, DirectoryHotlist.Add(In("a")));
        Assert.Equal([In("a"), In("b")], Paths());
    }

    [Fact]
    public void TheList_HasAtMostMaxCount()
    {
        for (var i = 0; i < DirectoryHotlist.MaxCount; i++) DirectoryHotlist.Add(In("d" + i));
        Assert.Equal(DirectoryHotlist.AddResult.Full, DirectoryHotlist.Add(In("one more")));
        Assert.Equal(DirectoryHotlist.MaxCount, DirectoryHotlist.Items.Count);
    }

    [Fact]
    public void TheList_IsSavedAndReadAgain_AsOnePathOnEachLine()
    {
        DirectoryHotlist.Add(In("a"));
        DirectoryHotlist.Add(In("b c"));
        Assert.Equal(DialogText.Success, DirectoryHotlist.Save());
        Assert.Equal(In("a") + "\n" + In("b c") + "\n", File.ReadAllText(DirectoryHotlist.FilePath));
        DirectoryHotlist.Clear();
        DirectoryHotlist.Load();
        Assert.Equal([In("a"), In("b c")], Paths());
        // Edited by hand: blank lines, spaces around and a directory twice are not used
        DirectoryHotlist.Parse("\r\n  " + In("x") + "  \r\n\r\n" + In("x") + "\n" + In("y"));
        Assert.Equal([In("x"), In("y")], Paths());
    }

    [Fact]
    public void ADirectory_IsTakenOut_ByItsPlace()
    {
        foreach (var name in new[] { "a", "b", "c" }) DirectoryHotlist.Add(In(name));
        DirectoryHotlist.RemoveAt(1);
        DirectoryHotlist.RemoveAt(7);
        Assert.Equal([In("a"), In("c")], Paths());
    }

    [Fact]
    public void ANameThatBlyantGave_IsReadAfterATab_AndKept()
    {
        DirectoryHotlist.Parse(In("a") + "\tProject docs\n" + In("b") + "\n");
        Assert.Equal(new DirectoryHotlist.Entry(In("a"), "Project docs"), DirectoryHotlist.Items[0]);
        Assert.Equal(In("a") + "\tProject docs\n" + In("b") + "\n", DirectoryHotlist.Serialize());
        // The name stays when the directory is renamed
        DirectoryHotlist.PathChanged(In("a"), In("c"));
        Assert.Equal(new DirectoryHotlist.Entry(In("c"), "Project docs"), DirectoryHotlist.Items[0]);
    }

    [UnixFact]
    public void BlankSpaceAtTheEndsOfAPath_IsKept_WhenTheDirectoryHasIt()
    {
        // Linux and macOS allow a directory name that ends with blank space (Windows does not)
        var spaced = In("notes ");
        Directory.CreateDirectory(spaced);
        DirectoryHotlist.Parse(spaced + "\n  " + In("other") + "  \n");
        Assert.Equal([spaced, In("other")], Paths());
    }

    [Fact]
    public void ARenamedOrMovedDirectory_IsFollowed_WithTheDirectoriesInIt()
    {
        DirectoryHotlist.Add(In("work"));
        DirectoryHotlist.Add(In(Path.Combine("work", "notes")));
        DirectoryHotlist.Add(In("other"));
        Assert.True(DirectoryHotlist.PathChanged(In("work"), In("job")));
        Assert.Equal([In("job"), In(Path.Combine("job", "notes")), In("other")], Paths());
        // A directory with a name that starts the same is not in it
        Assert.False(DirectoryHotlist.PathChanged(In("oth"), In("x")));
    }
}
