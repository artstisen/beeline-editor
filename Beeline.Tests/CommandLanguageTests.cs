namespace Beeline.Tests;

// (the texts compared are of the language set: other classes of the collection change it)
[Collection("Static state")]
public class CommandLanguageTests
{
    [Theory]
    [InlineData("r", "recent")]
    [InlineData("o3", "open 3")]
    [InlineData("o3p1l20", "open 3|print 1-20")]
    [InlineData("o3+40", "open 3 +40")]
    [InlineData("o notes.md", "open notes.md")]
    [InlineData("d", "ls")]
    [InlineData("d2d", "cd 2|ls")]
    [InlineData("d notes", "cd notes")]
    [InlineData("h", "history")]
    [InlineData("a", "input")]
    [InlineData("a12 The ferry was late.", "input +12 The ferry was late.")]
    [InlineData("a The ferry", "input @ The ferry")]
    [InlineData("i", "input before")]
    [InlineData("d -a", "ls -a")]
    [InlineData("d -", "cd -")]
    [InlineData("i12", "input before +12")]
    [InlineData("c4-6", "retype 4-6")]
    [InlineData("c4", "retype +4")]
    [InlineData("c4 New text", "retype +4 New text")]
    [InlineData("c New text", "retype @ New text")]
    [InlineData("e3g10-12", "buffer 3|get 10-12")]
    [InlineData("g12", "get +12")]
    [InlineData("u", "undo")]
    [InlineData("u3", "undo 3")]
    [InlineData("U2", "redo 2")]
    [InlineData("s teh the", "replace % teh the")]
    [InlineData("o3x4-6", "open 3|clip lines % 4-6 cut")]
    [InlineData("x4,7", "clip lines % 4,7 cut")]
    [InlineData("v3_", "peek 3|peek bottom")]
    [InlineData("v3^", "peek 3|peek top")]
    [InlineData("^", "peek top")]
    [InlineData("v.++--+-", "peek|peek|peek ++|peek --|peek +|peek -")]
    [InlineData("/storm night", "peek / storm night")]
    [InlineData("v3/storm", "peek 3|peek / storm")]
    [InlineData("v3/and/or", "peek 3|peek / and/or")]
    [InlineData("/Users", "peek / Users")]
    [InlineData("/", "peek /")]
    [InlineData("?", "peek ?")]
    [InlineData("& New text", "repeat New text")]
    [InlineData("f *.md", "find *.md")]
    [InlineData("b", "peek back")]
    [InlineData("b2", "peek back 2")]
    [InlineData("w", "write")]
    [InlineData("p", "print")]
    [InlineData("p@", "print @")]
    [InlineData("p4,7", "print 4,7")]
    [InlineData("p12l1", "print 12")]
    [InlineData("e3w", "buffer 3|write")]
    [InlineData("v3-", "peek 3|peek -")]
    [InlineData("p*", "print all")]
    [InlineData("p^", "print top")]
    [InlineData("p:", "print middle")]
    [InlineData("p_", "print bottom")]
    [InlineData("o3p^", "open 3|print top")]
    [InlineData("p_v3", "print bottom|peek 3")]
    [InlineData("p4^", "print 4|peek top")]
    [InlineData("p^ notes.md", "print notes.md top")]
    [InlineData("p10-25 notes.md", "print notes.md 10-25")]
    [InlineData("p1l20 $file", "print $file 1-20")]
    [InlineData("p/storm night", "print / storm night")]
    [InlineData("o3p/and/or", "open 3|print / and/or")]
    public void AProgram_IsReadAsTheVerboseCommandsItRuns(string program, string commands)
    {
        // (as a program also where the first word is a command of today, as "a" and "p": that one runs as typed)
        var reading = CommandLanguage.ReadProgram(program);
        Assert.Null(reading.Problem);
        Assert.False(reading.IsCommand);
        Assert.Equal(commands, string.Join("|", reading.Commands));
        Assert.Equal(Commands.IsKnown(program.Split(' ')[0]), CommandLanguage.Read(program).IsCommand);
    }

    [Theory]
    [InlineData("o10y3", "{0} is not a command letter (at {1})", "y", 4)]
    [InlineData("p😀", "{0} is not a command letter (at {1})", "😀", 2)]
    [InlineData("pl20", "l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", 1, null)]
    [InlineData("p1l", "l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", 3, null)]
    [InlineData("p4-6l2", "l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", 1, null)]
    [InlineData("x", "x takes the lines to cut: x4-6 (at {0})", 1, null)]
    [InlineData("s", "{0} needs a text after a blank, and comes last (at {1})", "s", 1)]
    [InlineData("so3 a b", "{0} needs a text after a blank, and comes last (at {1})", "s", 1)]
    [InlineData("u4-6", "{0} does not take {1} (at {2})", "u", "4-6")]
    [InlineData("c4,7", "{0} does not take {1} (at {2})", "c", "4,7")]
    [InlineData("x@", "{0} does not take {1} (at {2})", "x", "@")]
    [InlineData("o@", "{0} does not take {1} (at {2})", "o", "@")]
    [InlineData("p0", "Not a number of a line or a row: {0} (at {1})", "0", 2)]
    [InlineData("o3+12", null, null, null)]
    [InlineData("+12", "{0} with a number is a line: only o and v take one (o10+5) (at {1})", "+", 1)]
    [InlineData("v3-2", "{0} does not take {1} (at {2})", "v", "3-2")]
    [InlineData("?storm", "{0} takes nothing after it: peek notes.md /storm, then {0}", "?", null)]
    [InlineData("p2147483647l2", "l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", 12, null)]
    [InlineData("d2+5", "{0} with a number is a line: only o and v take one (o10+5) (at {1})", "+", 3)]
    [InlineData("e3+5", "{0} with a number is a line: only o and v take one (o10+5) (at {1})", "+", 3)]
    public void AProgramThatCannotBeRead_RunsNothing_AndTellsWhere(string program, string? text, object? first, object? second)
    {
        var reading = CommandLanguage.ReadProgram(program);
        if (text is null)
        {
            Assert.Null(reading.Problem);
            return;
        }

        Assert.Empty(reading.Commands);
        // (the third value of "does not take": where the address starts, after the letter)
        var expected = text.Contains("{2}") ? Lang.F(text, first!, second!, 2) : Lang.F(text, first!, second!);
        Assert.Equal(expected, reading.Problem);
    }

    [Fact]
    public void AText_GoesWithTheLastStep_AndOnlyWithLettersThatTakeOne()
    {
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", 'r', "now"), CommandLanguage.Read("o3r now").Problem);
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", 'g', "x"), CommandLanguage.Read("o3g2 x").Problem);
        // (a text after a place of print that is not last: for no step)
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", 'r', "x"), CommandLanguage.Read("p^r x").Problem);
        Assert.Equal(Lang.F("p/ takes a text: p/storm prints every line with storm (at {0})", 2), CommandLanguage.Read("p/").Problem);
        // (p takes one file: a note is never run, and @ is a line of $file alone)
        var oneFile = "p takes one file after a blank, in quotes when the name has blanks: p10-25 notes.md (not {0})";
        Assert.Equal(Lang.F(oneFile, "call Anna"), CommandLanguage.Read("p: call Anna").Problem);
        Assert.Equal(Lang.F(oneFile, "my notes.md"), CommandLanguage.Read("p4 my notes.md").Problem);
        Assert.Equal(["print \"my notes.md\" 4"], CommandLanguage.Read("p4 \"my notes.md\"").Commands);
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", "p@", "notes.md"), CommandLanguage.Read("p@ notes.md").Problem);
        Assert.Equal(["open 3", "input +2 text"], CommandLanguage.Read("o3a2 text").Commands);
        Assert.Equal(Lang.T("Give a program: o10p1l20 opens row 10 and prints lines 1 to 20"), CommandLanguage.Read(" ").Problem);
    }

    [Fact]
    public void ACommandOrAShortFormOfToday_IsNeverReadAsLetters()
    {
        foreach (var name in Commands.All())
        {
            var reading = CommandLanguage.Read(name + " 3");
            Assert.True(reading.IsCommand, name);
            Assert.Equal([name + " 3"], reading.Commands);
        }
    }

    [Fact]
    public void EveryLetter_RunsAVerboseCommand_ThatHasASignature()
    {
        foreach (var letter in CommandLanguage.LetterNames)
        {
            // (the letter alone, with a line, or with a text, or two: the first that is read)
            var reading = new[] { letter.ToString(), letter + "1", letter + " text", letter + " old new" }.Select(CommandLanguage.ReadProgram)
                .First(read => read.Problem is null);
            Assert.All(reading.Commands, command => Assert.NotNull(Commands.SignatureOf(command.Split(' ')[0])));
        }
    }
}
