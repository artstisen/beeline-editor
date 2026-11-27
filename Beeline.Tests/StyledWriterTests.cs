using AsciiCanvas;

namespace Beeline.Tests;

/// <summary>
/// The writer of the window for the messages of what went wrong: the text as written, in its color
/// </summary>
public class StyledWriterTests
{
    [Fact]
    public void ALineWritten_IsInTheStyleOfTheWriter()
    {
        using var canvas = new CellCanvas(20, 3);
        var terminal = new TextTerminal(canvas);
        var writer = new StyledWriter(terminal, SplitWindow.ErrorStyle);

        writer.WriteLine("No file");
        writer.Write("x");

        Assert.Equal('N', (char)canvas.GetCell(0, 0).Rune.Value);
        Assert.Equal(CellColor.BrightYellow, canvas.GetCell(0, 0).Style.Foreground);
        Assert.Equal('x', (char)canvas.GetCell(0, 1).Rune.Value);
        Assert.Equal(CellColor.BrightYellow, canvas.GetCell(0, 1).Style.Foreground);
    }
}
