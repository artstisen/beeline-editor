namespace Beeline.Tests;

[Collection("Static state")]
public class EventLogTests
{
    public EventLogTests()
    {
        EventLog.Clear();
    }

    [Fact]
    public void TheLog_IsWrittenToAFile_WithTheDate_IncludingWhatCameBefore()
    {
        var directory = Path.Combine(Path.GetTempPath(), "beeline_log_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            EventLog.StopFile();
            EventLog.Add("before the file");
            var path = Path.Combine(directory, EventLog.FileName);
            EventLog.StartFile(path);
            EventLog.Add("after");
            var lines = File.ReadAllLines(path);
            Assert.Equal(2, lines.Length);
            Assert.Matches(@"^\d{4}-\d\d-\d\d \[\d\d:\d\d:\d\d\] before the file$", lines[0]);
            Assert.EndsWith("] after", lines[1]);
            EventLog.StopFile();

            // A large file is kept as log.old.txt, and a new one begun
            File.WriteAllText(path, new string('x', (int)EventLog.MaxFileSize + 1));
            EventLog.StartFile(path);
            EventLog.Add("new");
            Assert.True(File.Exists(Path.Combine(directory, EventLog.OldFileName)));
            // The new file tells it, after the lines that came before
            lines = File.ReadAllLines(path);
            Assert.Equal(2, lines.Length);
            Assert.Contains("File: Rename: ", lines[0]);
            Assert.EndsWith("] new", lines[1]);
        }
        finally
        {
            EventLog.StopFile();
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void Lines_HaveTheTime_AndAreKeptOnOneLine()
    {
        EventLog.Add("one\ntwo");
        Assert.Single(EventLog.All);
        Assert.Matches(@"^\[\d\d:\d\d:\d\d\] one two$", EventLog.All[0]);
    }

    [Fact]
    public void TheLog_HasALimit()
    {
        for (var i = 0; i < EventLog.MaxLines + 250; i++)
        {
            EventLog.Add("line " + i);
        }

        Assert.Equal(EventLog.MaxLines, EventLog.All.Count);
        // The oldest lines are removed
        Assert.EndsWith(" line 250", EventLog.All[0]);
        Assert.EndsWith(" line " + (EventLog.MaxLines + 249), EventLog.All[^1]);
        // Long lines are cut
        EventLog.Add(new string('x', 5000));
        Assert.True(EventLog.All[^1].Length < 500);
    }

    [Theory]
    [InlineData("pwd", "pwd")]
    [InlineData("trim! notes.md", "trim! ...")]
    [InlineData("peek diary.md", "peek ...")]
    [InlineData("new My secret title", "new ...")]
    [InlineData("NEW Title", "new ...")]
    [InlineData("/secret words", "/")]
    [InlineData("12", "(number)")]
    [InlineData("+", "+")]
    [InlineData("--", "--")]
    [InlineData("+5", "+")]
    [InlineData("+12 delete the scene", "+")]
    [InlineData("+12! delete the scene", "+")]
    [InlineData("+12=delete remove", "+")]
    [InlineData("+12/delete", "+")]
    [InlineData("+. delete the scene", "+")]
    [InlineData("+.>delete", "+")]
    [InlineData("+\u0662 delete secret", "+")]
    [InlineData("+12\tdelete it", "+")]
    [InlineData("+12> delete it", "+")]
    [InlineData("+12<delete it", "+")]
    [InlineData("+12#delete", "+")]
    [InlineData("+4-6! open door", "+")]
    [InlineData("+12delete the scene", "+")]
    [InlineData("lines a.md 3 start secret", "lines ...")]
    [InlineData("mypassword123", "(not a command)")]
    [InlineData("secret words here", "(not a command)")]
    [InlineData("  ", "")]
    public void Commands_AreLoggedByNameOnly(string command, string expected)
    {
        Assert.Equal(expected, EventLog.CommandName(command));
    }

}
