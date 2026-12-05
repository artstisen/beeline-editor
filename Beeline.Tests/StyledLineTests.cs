namespace Beeline.Tests;

/// <summary>
/// The lines of a peek as the window of Beeline shows them: broken at a blank, the rows after the first under the
/// text, and the styles of the colors in the place of the chars they color
/// </summary>
public class StyledLineTests
{
    // The text of each row as the window shows it: the margin before the first, the indent before the others
    private static List<string> Shown(StyledLine line, int width)
    {
        var indent = new string(' ', line.Indent(width));
        return [.. line.Rows(width).Select((row, i) => (i == 0 ? line.Text[..line.TextStart] : indent) + line.Text[row.Start..row.End])];
    }

    [Fact]
    public void ALineThatFits_IsOneRow()
    {
        var line = new StyledLine("  1  Short line", 5, null);

        Assert.Equal(["  1  Short line"], Shown(line, 40));
    }

    [Fact]
    public void ALongLine_IsBrokenAfterABlank_AndTheRowsAfterAreUnderTheText()
    {
        var line = new StyledLine("  12  The letter is dated 1953 and addressed to nobody", 6, null);

        Assert.Equal(["  12  The letter is dated ", "      1953 and addressed ", "      to nobody"], Shown(line, 26));
    }

    [Fact]
    public void AWordLongerThanTheRow_IsBrokenWhereTheRowIsFull()
    {
        var line = new StyledLine("  1  abcdefghijklmnop", 5, null);

        Assert.Equal(["  1  abcdefghij", "     klmnop"], Shown(line, 15));
    }

    [Fact]
    public void InANarrowWindow_TheRowsAfterTheFirstStartAtTheEdge()
    {
        // (a margin of half the row or more leaves too little room: no indent)
        var line = new StyledLine("  1  one two three", 5, null);

        Assert.Equal(["  1  one ", "two three"], Shown(line, 9));
    }

    [Fact]
    public void ARowOfHelp_IsBrokenUnderWhatTheCommandDoes_AlwaysWrapped()
    {
        // ("  undo [n]" and the blanks up to the column, then what it does)
        var line = new StyledLine("  undo [n]   Undo the last change of a file", 2, null) { Hanging = 13 };

        Assert.True(line.AlwaysWraps);
        Assert.Equal(["  undo [n]   Undo the last change of a ", "             file"], Shown(line, 40));
        Assert.Equal(2, line.RowCount(40, false));
        Assert.Equal(["  undo [n]   Undo the last change of a file"], Shown(line, 80));
    }

    [Fact]
    public void ARowOfHelp_InANarrowWindow_HasTheCommandAlone_AndWhatItDoesBelow()
    {
        // (less than 20 cells beside the command: what it does goes on below it, 2 blanks further in)
        var line = new StyledLine("  undo [n]   Undo the last change of a file", 2, null) { Hanging = 13 };

        Assert.Equal(["  undo [n]", "    Undo the last change of a ", "    file"], Shown(line, 30));
        // (a command wider than the window: broken at a blank too)
        var wide = new StyledLine("  input -e [+line|file|n [top|bottom|+line]]  Edit a line", 2, null) { Hanging = 46 };
        Assert.Equal(["  input -e [+line|file|n ", "    [top|bottom|+line]]", "    Edit a line"], Shown(wide, 29));
        // (a row without a command: what it does alone)
        var alone = new StyledLine("             of a file, then more", 2, null) { Hanging = 13 };
        Assert.Equal(["  of a file, then more"], Shown(alone, 24).Select(row => row.TrimEnd()).ToList()[..1]);
    }

    [Fact]
    public void ARowOfHelp_CutBeforeItsColumn_IsNoRowOfHelp()
    {
        var line = new StyledLine("  undo [n]   Undo the last change of a file", 2, null) { Hanging = 13 };

        var cut = line.CutTo(1, 8, false);

        Assert.Null(cut.Hanging);
        Assert.NotEmpty(cut.Rows(8));
    }

    [Fact]
    public void WideCharacters_TakeTwoCellsOfTheRow()
    {
        var line = new StyledLine("  1  日本語の文", 5, null);

        Assert.Equal(["  1  日本語", "     の文"], Shown(line, 11));
    }

    [Fact]
    public void TheStylesOfATab_AreGivenToItsBlanks()
    {
        SyntaxStyle[] styles = [SyntaxStyle.Keyword, SyntaxStyle.Comment, SyntaxStyle.String];

        var line = StyledLine.Of("  1  ", "a\tb", TextMetrics.TabsAsBlanks("a\tb", 4), styles, 4);

        Assert.Equal("  1  a   b", line.Text);
        Assert.Equal([SyntaxStyle.Keyword, SyntaxStyle.Comment, SyntaxStyle.Comment, SyntaxStyle.Comment, SyntaxStyle.String],
            line.Styles);
    }

    [Fact]
    public void BlanksMarked_TheMarksAreGray_AndADotOfTheTextIsNot()
    {
        var line = StyledLine.BlanksMarked("  1  ", "a.\tb ", 4, true);

        Assert.Equal("  1  a.> b.$", line.Text);
        Assert.Equal(
            [SyntaxStyle.None, SyntaxStyle.None, SyntaxStyle.Comment, SyntaxStyle.Comment, SyntaxStyle.None, SyntaxStyle.Comment, SyntaxStyle.Comment],
            line.Styles);
    }

    [Fact]
    public void BlanksMarked_ALastLineWithoutALineBreak_HasNoEndMark()
    {
        var line = StyledLine.BlanksMarked("  1  ", "x y", 4, false);

        Assert.Equal("  1  x.y", line.Text);
        Assert.Equal([SyntaxStyle.None, SyntaxStyle.Comment, SyntaxStyle.None], line.Styles);
    }

    [Fact]
    public void ALineWithoutStyles_IsTheMarginAndTheText()
    {
        var line = StyledLine.Of(">  3  ", "text", "text", null, 4);

        Assert.Equal(">  3  text", line.Text);
        Assert.Equal(6, line.TextStart);
        Assert.Null(line.Styles);
    }

    [Fact]
    public void Markdown_AHeadingAndALineInABlockOfCode_AreStyled()
    {
        var heading = SyntaxHighlighter.Highlight(SyntaxType.Markdown, "# Plot", 0, out var state);
        SyntaxHighlighter.Highlight(SyntaxType.Markdown, "```", state, out state);
        var code = SyntaxHighlighter.Highlight(SyntaxType.Markdown, "x = 1", state, out _);

        Assert.NotNull(heading);
        Assert.All(heading, style => Assert.Equal(SyntaxStyle.Heading1, style));
        Assert.NotNull(code);
        Assert.All(code, style => Assert.Equal(SyntaxStyle.CodeBlock, style));
    }

    [Theory]
    [InlineData("notes.md", "Markdown")]
    [InlineData("page.html", "Html")]
    [InlineData("Program.cs", "CSharp")]
    [InlineData("script.py", "Python")]
    [InlineData("plain.txt", "None")]
    public void TheKindOfAFile_IsToldByItsName(string name, string type)
    {
        Assert.Equal(type, SyntaxHighlighter.TypeOfFile(name, null).ToString());
    }
}
