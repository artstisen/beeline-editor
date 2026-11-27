namespace Beeline.Tests;

/// <summary>
/// Files that must not be written over or lost: Beeline's own files as the paste bin, and the data directory, which
/// is chosen once
/// </summary>
[Collection("Static state")]
public class SafetyFixTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "beeline_safety_" + Guid.NewGuid().ToString("N"));
    private readonly string _originalDirectory = Directory.GetCurrentDirectory();

    public SafetyFixTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        FileIo.DataDirectoryOverride = null;
        Directory.SetCurrentDirectory(_originalDirectory);
        Directory.Delete(_root, true);
    }

    private string In(params string[] parts) => Path.Combine([_root, .. parts]);

    [Fact]
    public void BeelinesOwnFiles_AndDirectories_CannotBeThePasteBin()
    {
        var data = Directory.CreateDirectory(In("data")).FullName;
        FileIo.DataDirectoryOverride = data;
        File.WriteAllText(Path.Combine(data, FileIo.SettingsFileName), "[SETTINGS]");
        File.WriteAllText(Path.Combine(data, "tags.txt"), "x");
        Assert.NotNull(SystemClipboard.PasteBinProblem(FileIo.SettingsFileName));
        Assert.NotNull(SystemClipboard.PasteBinProblem(Path.Combine(data, "tags.txt")));
        Assert.NotNull(SystemClipboard.PasteBinProblem(data));
        Assert.NotNull(SystemClipboard.PasteBinProblem(_root));
        // The paste bin of Beeline, a new file in the data directory, and a file elsewhere can be used
        File.WriteAllText(Path.Combine(data, SystemClipboard.DefaultPasteBinFile), "pasted");
        Assert.Null(SystemClipboard.PasteBinProblem(SystemClipboard.DefaultPasteBinFile));
        Assert.Null(SystemClipboard.PasteBinProblem("clips.txt"));
        Assert.Null(SystemClipboard.PasteBinProblem(In("notes", "clips.txt")));
    }

    [Fact]
    public void TheDataDirectory_IsChosenOnce_AndADataFolderMadeLaterDoesNotTakeItsPlace()
    {
        var work = Directory.CreateDirectory(In("work")).FullName;
        Directory.SetCurrentDirectory(work);
        var chosen = FileIo.GetDataDirectoryName();
        Assert.NotEqual("data", chosen);
        // A folder "data" made later, in the directory Beeline was started in
        Directory.CreateDirectory(Path.Combine(work, "data"));
        Assert.Equal(chosen, FileIo.GetDataDirectoryName());
    }
}
