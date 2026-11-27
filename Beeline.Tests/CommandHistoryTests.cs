namespace Beeline.Tests;

/// <summary>
/// The commands typed before at the prompt, brought back with Up and Down: the newest first, at most
/// CommandHistory.ShellMaxCount
/// </summary>
[Collection("Static state")]
public class CommandHistoryTests : IDisposable
{
    public CommandHistoryTests()
    {
        CommandHistory.Clear();
    }

    public void Dispose()
    {
        CommandHistory.Clear();
    }

    [Fact]
    public void Commands_AreKept_TheNewestFirst_AndOnce()
    {
        CommandHistory.Add("copy");
        CommandHistory.Add(" info ");
        CommandHistory.Add("copy");
        CommandHistory.Add("  ");

        Assert.Equal(["copy", "info"], CommandHistory.Of());
    }

    [Fact]
    public void TheOldest_AreForgotten_AndAllWhenCleared()
    {
        for (var i = 0; i < CommandHistory.ShellMaxCount + 5; i++) CommandHistory.Add("cd " + i);
        var kept = CommandHistory.Of();
        Assert.Equal(CommandHistory.ShellMaxCount, kept.Count);
        Assert.Equal("cd " + (CommandHistory.ShellMaxCount + 4), kept[0]);

        CommandHistory.Clear();
        Assert.Empty(CommandHistory.Of());
    }

    [Fact]
    public void UpAndDown_GoThroughTheCommands_AndBackToWhatWasTyped()
    {
        CommandHistory.Add("delete");
        CommandHistory.Add("copy");
        CommandHistory.Add("color");
        var recall = new CommandRecall();

        Assert.Null(recall.Next());
        Assert.Equal("color", recall.Previous(""));
        Assert.Equal("copy", recall.Previous("color"));
        Assert.Equal("delete", recall.Previous("copy"));
        Assert.Null(recall.Previous("delete"));
        Assert.Equal("copy", recall.Next());
        Assert.Equal("color", recall.Next());
        Assert.Equal("", recall.Next());
    }

    [Fact]
    public void WhatIsTyped_ChoosesTheCommandsThatStartWithIt()
    {
        CommandHistory.Add("copy");
        CommandHistory.Add("delete");
        CommandHistory.Add("Color");
        var recall = new CommandRecall();

        Assert.Equal("Color", recall.Previous("co"));
        Assert.Equal("copy", recall.Previous("Color"));
        Assert.Null(recall.Previous("copy"));
        Assert.Equal("Color", recall.Next());
        Assert.Equal("co", recall.Next());

        // Changed by hand: Up starts from the new text
        recall.Reset();
        Assert.Equal("delete", recall.Previous("d"));
    }

}
