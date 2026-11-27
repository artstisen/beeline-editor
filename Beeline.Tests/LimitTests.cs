namespace Beeline.Tests;

/// <summary>
/// Limits from a code review: a very long copy is not sent to the terminal, and a file that may not be written is not
/// replaced (Linux, macOS)
/// </summary>
[Collection("Static state")]
public class LimitTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "beeline-limits-" + Guid.NewGuid().ToString("N"));
    private readonly string _savedFile = SystemClipboard.PasteBinFile;
    private readonly bool _savedClipboard = SystemClipboard.UseClipboard;
    private readonly bool _savedPasteBin = SystemClipboard.PasteBin;
    private readonly bool _savedAppend = SystemClipboard.PasteBinAppend;

    public LimitTests()
    {
        Directory.CreateDirectory(_directory);
        SystemClipboard.PasteBinFile = Path.Combine(_directory, "paste-bin.txt");
    }

    public void Dispose()
    {
        SystemClipboard.PasteBinFile = _savedFile;
        SystemClipboard.UseClipboard = _savedClipboard;
        SystemClipboard.PasteBin = _savedPasteBin;
        SystemClipboard.PasteBinAppend = _savedAppend;
        if (Directory.Exists(_directory))
        {
            foreach (var file in Directory.EnumerateFiles(_directory)) File.SetAttributes(file, FileAttributes.Normal);
            if (!OperatingSystem.IsWindows())
            {
                foreach (var file in Directory.EnumerateFiles(_directory))
                {
                    File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }
            }

            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void AVeryLongCopy_GoesToTheClipboard_AsAShortOneDoes()
    {
        // (a terminal took at most about 100 KB; the window takes any length)
        var text = new string('a', 200_000);
        var sent = string.Empty;
        var overriding = SystemClipboard.WriteOverride;
        try
        {
            SystemClipboard.WriteOverride = sequence => sent = sequence;
            SystemClipboard.UseClipboard = true;
            SystemClipboard.PasteBin = false;

            var (message, isError) = SystemClipboard.Copy(text, true);

            Assert.False(isError);
            Assert.Equal(DialogText.CopiedToClipboard, message);
            Assert.Equal(SystemClipboard.Osc52Sequence(text), sent);
        }
        finally
        {
            SystemClipboard.WriteOverride = overriding;
        }
    }

    // (UnixFact skips it on Windows; the attribute tells the analyzer, as File.SetUnixFileMode is not on Windows)
    [UnixFact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void AFileThatMayNotBeWritten_IsNotReplaced()
    {
        var path = Path.Combine(_directory, "locked.md");
        File.WriteAllText(path, "kept");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        Assert.Throws<UnauthorizedAccessException>(() => FileIo.WriteAllBytesSafe(path, "new"u8.ToArray()));
        Assert.Equal("kept", File.ReadAllText(path));
        Assert.Single(Directory.EnumerateFiles(_directory));
    }
}
