using AsciiCanvas;

namespace Beeline.Tests;

/// <summary>
/// The window of Beeline: what clear and the setting scrollback do to the rows to scroll back to
/// </summary>
[Collection("Static state")]
public class SplitWindowTests
{
    [Fact]
    public void Clear_EmptiesTheScreen_AndTheRowsToScrollBackTo()
    {
        using var canvas = new CellCanvas(20, 6);
        canvas.ScrollbackLimit = 100;
        using var window = new SplitWindow(canvas);
        for (var i = 0; i < 20; i++) window.Output.WriteLine("line " + i);
        Assert.True(canvas.ScrollbackCount > 0);

        window.Clear();

        Assert.Equal(0, canvas.ScrollbackCount);
    }

    [Fact]
    public void ClosedWhileACommandRuns_TheCommandEndsFirst_ThenBeelineEnds_AndKeysTypedAheadStay()
    {
        using var canvas = new CellCanvas(20, 6);
        var going = Shell.WithCloseHeld(canvas, () =>
        {
            // (what the window posts while the command runs: a key typed ahead, and the close button)
            canvas.Input.Post(new KeyEvent(Key.A));
            canvas.Input.Post(new CloseRequestedEvent());
            canvas.Input.Post(new KeyEvent(Key.B));
            return true;
        });

        Assert.False(going);
        Assert.True(canvas.Input.TryRead(out var first) && first is KeyEvent { Key: Key.A });
        Assert.True(canvas.Input.TryRead(out var second) && second is KeyEvent { Key: Key.B });
        Assert.False(canvas.Input.TryRead(out _));
        // (not closed: the shell goes on)
        Assert.True(Shell.WithCloseHeld(canvas, () => true));
    }

    [Fact]
    public void TheTitleAndTheFrame_AreGivenToTheCanvas()
    {
        using var canvas = new CellCanvas(20, 6);
        using var window = new SplitWindow(canvas);
        (Shell.Frame, Shell.FrameStyle) = (Shell.DrawnFrame, "line");
        try
        {
            window.ShowDirectory("C:/Writing");
            window.ApplySettings();

            Assert.EndsWith("C:/Writing", canvas.Title);
            Assert.Equal(CellFrameStyle.Line, canvas.Frame?.Style);
            Shell.Frame = Shell.DefaultFrame;
            window.ApplySettings();
            Assert.Null(canvas.Frame);
        }
        finally
        {
            (Shell.Frame, Shell.FrameStyle) = (Shell.DefaultFrame, Shell.DefaultFrameStyle);
        }
    }

    [Fact]
    public void TheSettingScrollback_SetsTheRowsKept()
    {
        using var canvas = new CellCanvas(20, 6);
        canvas.ScrollbackLimit = 100;
        using var window = new SplitWindow(canvas);
        Shell.Scrollback = 3;
        try
        {
            window.ApplySettings();
            for (var i = 0; i < 20; i++) window.Output.WriteLine("line " + i);

            Assert.Equal(3, canvas.ScrollbackLimit);
            Assert.True(canvas.ScrollbackCount <= 3);
        }
        finally
        {
            Shell.Scrollback = Shell.DefaultScrollback;
        }
    }
}
