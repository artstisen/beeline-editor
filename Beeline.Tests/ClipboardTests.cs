namespace Beeline.Tests;

/// <summary>
/// Yanks to the system clipboard ("+y, or every yank), and the paste bin (:pb, :pbappend, :pbread, :pbclear, :pbpath)
/// </summary>
[Collection("Static state")]
public class ClipboardTests : IDisposable
{
    private readonly string _directory;
    private readonly string _savedFile = SystemClipboard.PasteBinFile;
    private readonly bool _savedClipboard = SystemClipboard.UseClipboard;
    private readonly bool _savedPasteBin = SystemClipboard.PasteBin;

    public ClipboardTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "beeline_clipboard_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        SystemClipboard.PasteBinFile = Path.Combine(_directory, "paste-bin.txt");
    }

    public void Dispose()
    {
        SystemClipboard.PasteBinFile = _savedFile;
        SystemClipboard.UseClipboard = _savedClipboard;
        SystemClipboard.PasteBin = _savedPasteBin;
        Directory.Delete(_directory, true);
    }

    // The text of the paste bin, with "\n" between lines and without the line break at the end
    private static string PasteBinText() =>
        File.ReadAllText(SystemClipboard.PasteBinFile).Replace("\r\n", "\n").TrimEnd('\n');

    // A clipboard that another program holds: writing it fails
    private sealed class HeldClipboard : AsciiCanvas.ICanvasClipboard
    {
        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<string?>(null);

        public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default) =>
            ValueTask.FromException(new System.Runtime.InteropServices.ExternalException("held"));
    }

    [Fact]
    public void ACopyThatCouldNotBeWritten_IsToldAsNotCopied_AndThePasteBinStillGetsIt()
    {
        var (window, overriding) = (SystemClipboard.Window, SystemClipboard.WriteOverride);
        try
        {
            SystemClipboard.Window = () => new HeldClipboard();
            SystemClipboard.WriteOverride = null;
            SystemClipboard.UseClipboard = true;

            SystemClipboard.PasteBin = false;
            var (message, isError) = SystemClipboard.Copy("text", true);
            Assert.True(isError);
            Assert.Equal(Lang.T("Not copied: the clipboard could not be written (another program may hold it)"), message);

            SystemClipboard.PasteBin = true;
            (message, isError) = SystemClipboard.Copy("text", true);
            Assert.True(isError);
            Assert.Equal(Lang.T("Copied to the paste bin only: the clipboard could not be written"), message);
            Assert.Equal("text", PasteBinText());
        }
        finally
        {
            (SystemClipboard.Window, SystemClipboard.WriteOverride) = (window, overriding);
        }
    }

    [Fact]
    public void ThePasteBin_IsWrittenAddedToAndRead()
    {
        Assert.False(File.Exists(SystemClipboard.PasteBinFile));
        Assert.Equal(DialogText.Success, SystemClipboard.WritePasteBin("one\ntwo", false));
        Assert.Equal(DialogText.Success, SystemClipboard.WritePasteBin("three", true));
        Assert.Equal("one" + Environment.NewLine + "two" + Environment.NewLine + "three" + Environment.NewLine,
            File.ReadAllText(SystemClipboard.PasteBinFile));
        Assert.Equal("one\ntwo\nthree", PasteBinText());
        Assert.Equal(DialogText.Success, SystemClipboard.WritePasteBin("new", false));
        Assert.Equal("new", PasteBinText());
    }

    [Fact]
    public void Copy_RespectsTheSettings()
    {
        SystemClipboard.UseClipboard = false;
        SystemClipboard.PasteBin = false;
        Assert.Equal((DialogText.ClipboardAllOff, true), SystemClipboard.Copy("x", true));
        Assert.Equal((string.Empty, false), SystemClipboard.Copy("x", false));
        Assert.False(File.Exists(SystemClipboard.PasteBinFile));
        SystemClipboard.PasteBin = true;
        Assert.Equal((DialogText.CopiedToPasteBin, false), SystemClipboard.Copy("from a file", true));
        Assert.Equal("from a file", PasteBinText());
    }

    [Fact]
    public void ThePasteBin_IsInTheDataDirectory_UnlessAFullPathIsGiven()
    {
        var data = Path.GetFullPath(FileIo.GetDataDirectoryName());
        Assert.Equal(Path.Combine(data, "paste-bin.txt"), SystemClipboard.FullPath("paste-bin.txt"));
        Assert.Equal(Path.Combine(data, "clips", "pb.txt"), SystemClipboard.FullPath(Path.Combine("clips", "pb.txt")));
        var full = Path.Combine(_directory, "pb.txt");
        Assert.Equal(full, SystemClipboard.FullPath(full));
        SystemClipboard.PasteBinFile = "paste-bin.txt";
        Assert.Equal(Path.Combine(data, "paste-bin.txt"), SystemClipboard.PasteBinPath);
    }

    [Fact]
    public void Osc52_IsTheTextInBase64()
    {
        Assert.Equal("\u001b]52;c;w6Z4w7g=\u0007", SystemClipboard.Osc52Sequence("æxø"));
    }
}
