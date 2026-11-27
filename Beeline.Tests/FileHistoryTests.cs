namespace Beeline.Tests;

[Collection("Static state")]
public class FileHistoryTests : IDisposable
{
    private readonly string _root;
    private readonly string? _savedPath = FileHistory.FilePathOverride;

    public FileHistoryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "beeline_history_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        FileHistory.FilePathOverride = Path.Combine(_root, FileHistory.FileName);
        FileHistory.Clear();
    }

    public void Dispose()
    {
        FileHistory.FilePathOverride = _savedPath;
        FileHistory.Clear();
        Directory.Delete(_root, true);
    }

    private string In(string name) => Path.Combine(_root, name);

    private static string Names() =>
        string.Join(" ", FileHistory.Items.Select(entry => Path.GetFileName(entry.Path)));

    [Fact]
    public void Add_PutsTheFileFirst_AndMovesAFileOpenedAgain()
    {
        var time = new DateTime(2026, 10, 10, 20, 45, 0);
        FileHistory.Add(In("a.txt"), time);
        FileHistory.Add(In("b.txt"), time.AddMinutes(1));
        FileHistory.Add(In("c.txt"), time.AddMinutes(2));
        Assert.Equal("c.txt b.txt a.txt", Names());
        FileHistory.Add(In("a.txt"), time.AddMinutes(3));
        Assert.Equal("a.txt c.txt b.txt", Names());
        Assert.Equal(time.AddMinutes(3), FileHistory.Items[0].Opened);
    }

    [Fact]
    public void Add_DropsTheOldest_WhenTheListIsFull()
    {
        for (var i = 0; i < FileHistory.MaxCount + 5; i++)
        {
            FileHistory.Add(In(i + ".txt"), DateTime.UtcNow);
        }

        Assert.Equal(FileHistory.MaxCount, FileHistory.Items.Count);
        Assert.Equal((FileHistory.MaxCount + 4) + ".txt", Path.GetFileName(FileHistory.Items[0].Path));
        Assert.Equal("5.txt", Path.GetFileName(FileHistory.Items[^1].Path));
    }

    // A time as the history keeps it: in UTC, with Z after it
    private static string Stored(DateTime time) => IsoDateTime.Stored(time, "yyyy-MM-dd HH:mm");

    [Fact]
    public void TheList_IsSavedAndReadAgain()
    {
        var time = new DateTime(2026, 10, 10, 20, 45, 0);
        FileHistory.Add(In("a.txt"), time);
        FileHistory.Add(In("my notes.md"), time.AddDays(1));
        Assert.Equal(DialogText.Success, FileHistory.Save());
        FileHistory.Clear();
        FileHistory.Load();
        Assert.Equal("my notes.md a.txt", Names());
        // (kept in UTC, read back as UTC: the same time in local time)
        Assert.Equal(time, IsoDateTime.Local(FileHistory.Items[1].Opened));
        Assert.Equal(DateTimeKind.Utc, FileHistory.Items[1].Opened.Kind);
        Assert.Equal(Stored(time.AddDays(1)) + "\t" + In("my notes.md") + "\n" + Stored(time) + "\t" + In("a.txt") + "\n",
            FileHistory.Serialize());
    }

    [Fact]
    public void Parse_SkipsThePlaceOfTheCursorThatBlyantWrote()
    {
        FileHistory.Parse("2026-10-10 20:45Z\t12:5\t" + In("a.txt") + "\n2026-10-10 20:45Z\t12:5|<40:1\t" + In("b.txt") +
                          "\n2026-10-10 20:45Z\t" + In("1:2 c.txt") + "\n");
        Assert.Equal("a.txt b.txt 1:2 c.txt", Names());
        Assert.DoesNotContain("12:5", FileHistory.Serialize());
    }

    [Fact]
    public void Parse_SkipsAPathOfAnotherSystem()
    {
        // (a data directory moved from another system: "C:\x.md" on Linux, "/home/anna/x.md" on Windows; a path that is
        // not whole, on any system)
        var other = OperatingSystem.IsWindows() ? "/home/anna/x.md" : @"C:\Writing\x.md";
        FileHistory.Parse("2026-10-10 20:45Z\t" + other + "\n2026-10-10 20:45Z\tnotes.md\n2026-10-10 20:45Z\t" + In("a.txt") + "\n");

        Assert.Equal("a.txt", Names());
    }

    [Fact]
    public void Parse_SkipsLinesThatAreNotFiles_AndKeepsAFileWithoutATime()
    {
        FileHistory.Parse("no tab\n\t\nnot a time\t" + In("a.txt") + "\r\n2026-10-10 20:45\t" + In("a.txt") + "\n");
        Assert.Equal("a.txt", Names());
        Assert.Equal(DateTime.MinValue, FileHistory.Items[0].Opened);
    }

    [Fact]
    public void Times_AreKeptInUtc_AndShownInLocalTime_AndOldLocalTimesAreRead()
    {
        var utc = new DateTime(2026, 11, 22, 9, 5, 0, DateTimeKind.Utc);
        // Shown: a UTC time in local time; a local time, or one of no kind, as it is
        Assert.Equal(utc.ToLocalTime(), IsoDateTime.Local(utc));
        Assert.Equal(DateTimeKind.Local, IsoDateTime.Local(utc).Kind);
        var plain = new DateTime(2026, 11, 22, 10, 0, 0);
        Assert.Equal(plain, IsoDateTime.Local(plain));
        Assert.Equal(utc.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), IsoDateTime.Local(utc, "HH:mm"));
        // Kept: in UTC with Z, and read back as UTC
        Assert.Equal("2026-11-22 09:05Z", IsoDateTime.Stored(utc, "yyyy-MM-dd HH:mm"));
        Assert.True(IsoDateTime.TryParseStored("2026-11-22 09:05Z", "yyyy-MM-dd HH:mm", out var read));
        Assert.Equal(utc, read);
        Assert.Equal(DateTimeKind.Utc, read.Kind);
        // A time written before 1.6.2, in local time without Z: read as that local time, kept as UTC
        Assert.True(IsoDateTime.TryParseStored("2026-11-22 10:00", "yyyy-MM-dd HH:mm", out var old));
        Assert.Equal(DateTimeKind.Utc, old.Kind);
        Assert.Equal(plain, IsoDateTime.Local(old));
        Assert.False(IsoDateTime.TryParseStored("not a time", "yyyy-MM-dd HH:mm", out _));
        Assert.False(IsoDateTime.TryParseStored("Z", "yyyy-MM-dd HH:mm", out _));
        // The time now for :ts and $now: local time, as a person reads it
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$", IsoDateTime.GetDateTimeNow());
    }
}
