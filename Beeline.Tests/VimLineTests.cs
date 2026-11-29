namespace Beeline.Tests;

/// <summary>
/// The keys of Vim on one line (setting "editmode" vim): Normal mode after Esc, the motions, the operators with a motion
/// or a text object, Visual mode, undo
/// </summary>
public class VimLineTests
{
    // A line in Normal mode, the cursor on the char at "cursor", after the keys given (each char a key)
    private static VimLine Keys(string text, int cursor, string keys)
    {
        var line = new VimLine();
        line.Reset(text, text.Length);
        line.Begin(text, cursor + 1);
        foreach (var c in keys) line.Key(c);
        return line;
    }

    [Fact]
    public void R_OnAnEmoji_ReplacesTheWholeChar_NeverHalfOfIt()
    {
        // ("😀" is two chars of the text: one char for r, and for r in Visual mode)
        Assert.Equal("axb", Keys("a😀b", 1, "rx").Text);
        Assert.Equal("axxb", Keys("a😀😀b", 1, "2rx").Text);
        Assert.Equal("axxb", Keys("a😀😀b", 1, "vlrx").Text);
    }

    [Theory]
    [InlineData("", 0, "S")]
    [InlineData("", 0, "cc")]
    [InlineData("f()", 2, "ci(")]
    public void Change_WithNothingToTake_TheTextTyped_IsUndone(string text, int cursor, string keys)
    {
        var line = Keys(text, cursor, keys);
        foreach (var c in "new") line.Key(c);
        line.Key('\u001b');

        line.Key('u');

        Assert.Equal(text, line.Text);
    }

    [Fact]
    public void Esc_GoesToNormalMode_OnTheCharBeforeTheCursor()
    {
        var line = new VimLine();
        line.Reset("peek plot.md", 12);

        line.Begin("peek plot.md", 12);

        Assert.Equal(VimMode.Normal, line.Mode);
        Assert.Equal(11, line.Cursor);
    }

    [Theory]
    [InlineData("w", 5)]
    [InlineData("2w", 9)]
    [InlineData("2W", 14)]
    [InlineData("e", 3)]
    [InlineData("$", 26)]
    [InlineData("fx", 26)]
    [InlineData("f.", 9)]
    [InlineData("t.", 8)]
    [InlineData("2fo", 15)]
    public void Motions_MoveTheCursor(string keys, int cursor)
    {
        Assert.Equal(cursor, Keys("peek plot.md, notes.md +3 x", 0, keys).Cursor);
    }

    [Theory]
    [InlineData("b", 14)]
    [InlineData("B", 7)]
    [InlineData("0", 0)]
    [InlineData("^", 2)]
    [InlineData("F.", 11)]
    [InlineData("T.", 12)]
    public void Motions_Back_MoveTheCursor(string keys, int cursor)
    {
        Assert.Equal(cursor, Keys("  open plot.md, notes", 15, keys).Cursor);
    }

    [Fact]
    public void SemicolonAndComma_RepeatTheLastFind()
    {
        var line = Keys("a,b,c,d", 0, "f,;");
        Assert.Equal(3, line.Cursor);

        line.Key(',');

        Assert.Equal(1, line.Cursor);
    }

    [Theory]
    [InlineData("dw", "plot.md +3", 0)]
    [InlineData("d2w", ".md +3", 0)]
    [InlineData("2dw", ".md +3", 0)]
    [InlineData("de", " plot.md +3", 0)]
    [InlineData("d$", "", 0)]
    [InlineData("D", "", 0)]
    [InlineData("dd", "", 0)]
    [InlineData("x", "eek plot.md +3", 0)]
    [InlineData("3x", "k plot.md +3", 0)]
    [InlineData("dt+", "+3", 0)]
    [InlineData("df.", "md +3", 0)]
    public void Delete_WithAMotion(string keys, string text, int cursor)
    {
        var line = Keys("peek plot.md +3", 0, keys);

        Assert.Equal(text, line.Text);
        Assert.Equal(cursor, line.Cursor);
        Assert.Equal(VimMode.Normal, line.Mode);
    }

    [Fact]
    public void Cw_ChangesToTheEndOfTheWord_AndGoesToInsertMode()
    {
        var line = Keys("peek plot.md +3", 5, "cw");

        Assert.Equal("peek .md +3", line.Text);
        Assert.Equal(5, line.Cursor);
        Assert.Equal(VimMode.Insert, line.Mode);
        Assert.Equal("plot", line.Register);
    }

    [Theory]
    [InlineData("diw", 7, "peek .md +3")]
    [InlineData("daw", 0, "plot.md +3")]
    [InlineData("ciw", 0, " plot.md +3")]
    [InlineData("diW", 7, "peek  +3")]
    public void TextObjects_OfWords(string keys, int cursor, string text)
    {
        Assert.Equal(text, Keys("peek plot.md +3", cursor, keys).Text);
    }

    [Theory]
    [InlineData("di\"", "insert a \"\" b")]
    [InlineData("da\"", "insert a  b")]
    [InlineData("ci\"", "insert a \"\" b")]
    public void TextObjects_OfQuotes(string keys, string text)
    {
        Assert.Equal(text, Keys("insert a \"two words\" b", 12, keys).Text);
    }

    [Theory]
    [InlineData("di(", "calc ()")]
    [InlineData("da(", "calc ")]
    [InlineData("dib", "calc ()")]
    public void TextObjects_OfBrackets_TakeWhatIsInside_AlsoBracketsInside(string keys, string text)
    {
        Assert.Equal(text, Keys("calc (2 * (3 + 4))", 7, keys).Text);
    }

    [Fact]
    public void YankAndPut_CopyAPartOfTheLine()
    {
        var line = Keys("peek plot.md", 5, "yiw0P");

        Assert.Equal("plotpeek plot.md", line.Text);
        Assert.Equal(3, line.Cursor);
    }

    [Fact]
    public void Undo_TakesBackTheChanges_AndRedoMakesThemAgain()
    {
        var line = Keys("peek plot.md", 0, "dwx");
        Assert.Equal("lot.md", line.Text);

        line.Key('u');
        line.Key('u');
        Assert.Equal("peek plot.md", line.Text);

        line.Redo();
        Assert.Equal("plot.md", line.Text);
    }

    [Fact]
    public void WhatIsTypedInInsertMode_IsOneChangeToUndo()
    {
        var line = Keys("peek", 3, "A");
        Assert.Equal(VimMode.Insert, line.Mode);
        // (the line reader types in Insert mode, and gives the line back with Esc)
        line.Begin("peek plot.md", 12);

        line.Key('u');

        Assert.Equal("peek", line.Text);
    }

    [Theory]
    [InlineData("r!", "!eek")]
    [InlineData("3r-", "---k")]
    [InlineData("~", "Peek")]
    [InlineData("5r-", "peek")]
    public void ReplaceAndCase_ChangeTheCharsAtTheCursor(string keys, string text)
    {
        Assert.Equal(text, Keys("peek", 0, keys).Text);
    }

    [Fact]
    public void Visual_SelectsFromTheCursor_AndDDeletesTheSelection()
    {
        var line = Keys("peek plot.md +3", 5, "ve");
        Assert.Equal((5, 9), line.Selection);

        line.Key('d');

        Assert.Equal("peek .md +3", line.Text);
        Assert.Equal(VimMode.Normal, line.Mode);
        Assert.Null(line.Selection);
    }

    [Fact]
    public void Viw_SelectsTheWord()
    {
        var line = Keys("peek plot.md +3", 6, "viw");

        Assert.Equal(VimMode.Visual, line.Mode);
        Assert.Equal((5, 9), line.Selection);
    }

    [Fact]
    public void VisualLine_SelectsTheWholeLine_AndYYanksIt()
    {
        var line = Keys("peek plot.md", 3, "Vy");

        Assert.Equal("peek plot.md", line.Register);
        Assert.Equal(VimMode.Normal, line.Mode);
    }

    [Fact]
    public void VisualPut_ReplacesTheSelection()
    {
        var line = Keys("peek plot.md", 5, "yiw0vep");

        Assert.Equal("plot plot.md", line.Text);
        Assert.Equal("peek", line.Register);
    }

    [Fact]
    public void Escape_DropsACommandNotFinished_AndTellsWhenThereWasNone()
    {
        var line = Keys("peek", 0, "d");

        Assert.True(line.Escape());
        Assert.False(line.Escape());
        line.Key('w');
        Assert.Equal("peek", line.Text);
    }

    [Fact]
    public void KAndJ_AskForTheCommandsTypedBefore()
    {
        var line = Keys("peek", 0, string.Empty);

        Assert.Equal(VimAction.HistoryPrevious, line.Key('k'));
        Assert.Equal(VimAction.HistoryNext, line.Key('j'));
    }

    [Fact]
    public void AnEmptyLine_TakesTheKeysWithoutFailing()
    {
        var line = Keys(string.Empty, -1, "xXdwDdiwvdpu~r!ee$0bwfx;");

        Assert.Equal(string.Empty, line.Text);
        Assert.Equal(0, line.Cursor);
    }

    // A line with a shared clip, as $clip of the shell: its text and its count of changes
    private sealed class Clip
    {
        public string? Text { get; private set; }
        public long Version { get; private set; }

        public void Set(string text)
        {
            Text = text;
            Version++;
        }
    }

    private static VimLine SharingClip(Clip clip, string text)
    {
        var line = new VimLine { SharedClip = () => (clip.Text, clip.Version), SetSharedClip = clip.Set };
        line.Reset(text, text.Length);
        line.Begin(text, 1);
        return line;
    }

    [Fact]
    public void P_PutsTheSharedClip_WhenItWasCopiedAfterTheLastDelete()
    {
        var clip = new Clip();
        var line = SharingClip(clip, "peek ");
        line.Key('x');
        clip.Set("notes.md");

        line.Key('$');
        line.Key('p');

        Assert.Equal("eek notes.md", line.Text);
    }

    [Fact]
    public void P_PutsTheDeleted_WhenItWasDeletedAfterTheClipWasCopied()
    {
        var clip = new Clip();
        clip.Set("notes.md");
        var line = SharingClip(clip, "peek");

        line.Key('x');
        line.Key('P');

        Assert.Equal("peek", line.Text);
    }

    [Fact]
    public void Y_PutsWhatItTakesInTheSharedClipToo()
    {
        var clip = new Clip();
        var line = SharingClip(clip, "peek plot.md");

        line.Key('y');
        line.Key('w');

        Assert.Equal("peek ", clip.Text);
    }

    [Fact]
    public void P_PutsAClipOfSeveralLines_OnTheLine_WithBlanksForTheLineBreaks()
    {
        var clip = new Clip();
        var line = SharingClip(clip, "x");
        clip.Set("one\ntwo\n");

        line.Key('p');

        Assert.Equal("xone two", line.Text);
    }
}
