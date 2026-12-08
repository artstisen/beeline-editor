namespace Beeline.Tests;

/// <summary>
/// The shell: commands read from lines, and what they show written as lines. The tests run a script of commands
/// and look at what was written, as a script run with "run commands.txt" does
/// </summary>
[Collection("Static state")]
public class ShellTests : IDisposable
{
    private readonly string _directory;
    private readonly string _data;

    public ShellTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "beeline-shell-" + Guid.NewGuid().ToString("N"));
        _data = Path.Combine(_directory, "data");
        Directory.CreateDirectory(Path.Combine(_directory, "work", "Draft"));
        Directory.CreateDirectory(Path.Combine(_directory, "work", "notes"));
        Directory.CreateDirectory(_data);
        File.WriteAllText(In("work", "plot.md"), "Plot\n");
        File.WriteAllText(In("work", "Ending.md"), "End\n");
        FileHistory.FilePathOverride = Path.Combine(_data, "history.txt");
        DirectoryHotlist.FilePathOverride = Path.Combine(_data, "hotlist.txt");
        FileIo.DataDirectoryOverride = _data;
        FileOperations.TrashOverride = Path.Combine(_data, "trash");
        ShellRegisters.FilePathOverride = Path.Combine(_data, ShellRegisters.FileName);
        ShellRegisters.Clear();
        ShellRegisters.Clip = null;
        ShellRegisters.Peek = null;
        ShellRegisters.Out = null;
        ShellRegisters.Calc = null;
        ShellSession.ForgetFind();
        FileTags.FilePathOverride = Path.Combine(_data, FileTags.FileName);
        FileTags.Clear();
        ShellHistory.FilePathOverride = Path.Combine(_data, ShellHistory.FileName);
        ShellHistory.Reset();
        PeekMarks.FilePathOverride = Path.Combine(_data, PeekMarks.FileName);
        Macros.FilePathOverride = Path.Combine(_data, Macros.FileName);
        Macros.Clear();
        PeekMarks.Clear();
        ShellSession.ForgetTag();
        ShellSession.ForgetPreviousDirectory();
        // (the tests written before the markers, the setting peeklines and autopeek on from the start see the output as
        // it was then: the tests of them turn them on)
        Shell.Markers = false;
        Shell.AutoPeek = false;
        Shell.PeekLines = 20;
        Shell.PeekLinesAuto = false;
        Shell.PeekNumbers = Shell.DefaultPeekNumbers;
        // (the lines above the prompt and the short prompt too: the tests written before them see the prompt as it
        // was then, and the tests of them turn them on)
        Shell.InfoLine = [];
        Shell.PromptForm = Shell.FullPromptForm;
        Shell.PathLine = false;
        Shell.Separator = false;
        Shell.ListLine = false;
        // (no buffer made at the start: the tests of the buffer make it as they need it, and the test of it turns it on)
        Shell.StartBuffer = false;
        // (Enter after a peek does nothing: the test of it turns it on)
        Shell.PeekEnter = false;
        // (and the logo left out: the tests of it turn it on)
        Shell.Logo = false;
        FileHistory.Parse(string.Empty);
        DirectoryHotlist.Parse(string.Empty);
    }

    public void Dispose()
    {
        FileHistory.FilePathOverride = null;
        DirectoryHotlist.FilePathOverride = null;
        // (set changes the settings: back to those of the start)
        FileIo.ApplyDefaultSettings();
        FileIo.DataDirectoryOverride = null;
        FileOperations.TrashOverride = null;
        ShellRegisters.FilePathOverride = null;
        ShellRegisters.Clear();
        ShellRegisters.Clip = null;
        ShellRegisters.Peek = null;
        ShellRegisters.Out = null;
        ShellRegisters.Calc = null;
        ShellSession.ForgetFind();
        FileTags.FilePathOverride = null;
        FileTags.Clear();
        ShellHistory.FilePathOverride = null;
        ShellHistory.Reset();
        PeekMarks.FilePathOverride = null;
        PeekMarks.Clear();
        Macros.FilePathOverride = null;
        Macros.Clear();
        ShellSession.ForgetTag();
        ShellSession.ForgetPreviousDirectory();
        CommandHistory.Clear();
        SystemClipboard.WriteOverride = null;
        FileHistory.Parse(string.Empty);
        DirectoryHotlist.Parse(string.Empty);
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private string In(params string[] parts) => Path.GetFullPath(Path.Combine([_directory, .. parts]));

    // Run a script of commands (one a line) in a shell started in "work": what it wrote, what went wrong, and the
    // exit code. Not a terminal unless told (no prompt, questions not asked)
    private (string Output, string Errors, int Code, ShellSession Session) Run(string script, bool terminal = false,
        bool yes = false, bool clipboard = false)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(script), output, errors, In("work"), terminal, yes)
        {
            Clipboard = clipboard
        };
        var code = Shell.Run(session);
        return (output.ToString().Replace("\r\n", "\n"), errors.ToString().Replace("\r\n", "\n"), code, session);
    }

    [Fact]
    public void Ls_ListsTheFoldersThenTheFiles_Numbered_AndCdTakesANumber()
    {
        var (output, errors, code, session) = Run("ls\ncd 2\npwd\nup\npwd\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(0, code);
        var lines = output.Split('\n');
        Assert.Equal(In("work"), lines[0]);
        // The folders first, then the files, each by name (letter case alike)
        Assert.Equal("  1  Draft/", lines[1]);
        Assert.Equal("  2  notes/", lines[2]);
        Assert.Equal("  3  Ending.md", lines[3]);
        Assert.Equal("  4  plot.md", lines[4]);
        Assert.Equal(In("work", "notes"), lines[5]);
        Assert.Equal(In("work"), lines[6]);
        Assert.Equal(In("work"), session.Directory);
    }

    [Fact]
    public void Cd_AloneGoesHome_ToNowhere_IsTold_AndTheExitCodeTellsIt()
    {
        var (_, errors, code, session) = Run("cd missing\ncd 7\ncd\n");
        Assert.Equal(1, code);
        var lines = errors.TrimEnd('\n').Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Contains("missing", lines[0]);
        Assert.Equal(Lang.F("No row {0}: no list has been shown", "7"), lines[1]);
        Assert.Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            Path.GetFullPath(session.Directory));
    }

    [Fact]
    public void ANumberTooLarge_TellsHowManyRowsTheLastListHas()
    {
        var (_, errors, _, _) = Run("ls\ncd 9\n");
        Assert.Equal(Lang.F("No row {0}: the last list has {1} rows", "9", 4) + "\n", errors);
    }

    [Fact]
    public void APathFromTheRoot_IsOnTheDriveOfTheDirectory()
    {
        // ("/" on Windows: the root of the drive the shell is in, not of the drive Beeline was started on)
        var (_, errors, _, session) = Run("cd /\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(Path.GetPathRoot(In("work")), Path.GetPathRoot(session.Directory));
        Assert.Equal(Path.GetFullPath(Path.GetPathRoot(In("work"))!), Path.GetFullPath(session.Directory + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void TheLists_AreNumbered_AndOpenAndCdTakeTheirRows()
    {
        FileHistory.Add(In("work", "Ending.md"), new DateTime(2026, 11, 13, 9, 30, 0));
        FileHistory.Save();
        DirectoryHotlist.Add(In("work", "Draft"));
        DirectoryHotlist.Save();

        var (output, errors, _, session) = Run("hist\nhot\ncd 1\n");
        Assert.Equal(string.Empty, errors);
        // (the history by name; the hotlist with the paths)
        Assert.Contains("  1  Ending.md  2026-11-13 09:30\n", output);
        Assert.Contains("  1  " + Path.TrimEndingDirectorySeparator(In("work", "Draft")) + "/\n", output);
        // "cd 1" went to the row of the hotlist
        Assert.Equal(In("work", "Draft"), session.Directory);
    }

    [Fact]
    public void Help_ListsEveryCommandOfTheTable()
    {
        var (output, _, _, _) = Run("help\n");
        foreach (var name in Commands.Names())
        {
            Assert.True(output.Contains("  " + name) || output.Contains("also " + name) || output.Contains(", " + name) ||
                        output.Contains("(" + name + ")"),
                "not in the help: " + name);
        }
    }

    [Fact]
    public void AnUnknownCommand_IsTold_AndTheShellGoesOn_UntilExit()
    {
        var (output, errors, code, _) = Run("frobnicate\nversion\nexit\nversion\n");
        Assert.Equal(Lang.F("Unknown command: {0} (help lists the commands)", "frobnicate") + "\n", errors);
        // After exit nothing more is run
        Assert.Equal(DialogText.ApplicationName + " " + DialogText.ApplicationVersion + "\n", output);
        Assert.Equal(1, code);
    }

    [Fact]
    public void Commands_AreLoggedByName_NeverWhatFollowsThem()
    {
        Run("ls secret-folder\n");
        // (a command with words after it is logged with "...": what follows is never written)
        Assert.Contains(EventLog.All, line => line.EndsWith(DialogText.LogShell + ": :ls ..."));
        Assert.DoesNotContain(EventLog.All, line => line.Contains("secret-folder"));
    }

    [Fact]
    public void FromAFile_AQuestionIsNotAsked_AndNothingIsDone_UnlessYes()
    {
        // "delete plot.md": Beeline asks first (ChoiceBox, asked on lines while the shell runs). Not asked: told on the
        // error output, nothing done, and the command failed
        var (output, errors, code, _) = Run("delete plot.md\n");
        Assert.True(File.Exists(In("work", "plot.md")));
        Assert.Contains(Lang.T("(not asked: the commands are not typed, so nothing is done)"), errors);
        Assert.DoesNotContain(Lang.T("(not asked: the commands are not typed, so nothing is done)"), output);
        Assert.Equal(1, code);
        // With --yes it is done
        (_, _, code, _) = Run("delete plot.md\n", yes: true);
        Assert.False(File.Exists(In("work", "plot.md")));
        Assert.Equal(0, code);
        // "open new.md": not made (also with --yes): new makes it
        (_, errors, _, _) = Run("open new.md\n", yes: true);
        Assert.False(File.Exists(In("work", "new.md")));
        Assert.Contains(Lang.F("{0} is not there: new {0} makes it", "new.md"), errors);
    }

    [Fact]
    public void JoinedCommands_RunAsWithBlanks_AndARowWithoutPlusIsNotTakenAsALine()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        // "a%+2" is "a % +2", "change%+1" "change % +1", "shift%3 top" "shift % 3 top"
        var (output, errors, _, _) = Run("file n.md\na%+2\nnew\n.\nchange%+1 ONE\nshift%4 top\npeek%\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("three\nONE\nnew\ntwo\n", Text("n.md"));
        Assert.Contains("  1  three", output);
        // "a6" is not read as "a +6": refused as before, and nothing changed
        (_, errors, _, _) = Run("a6\ndelete%\n");
        Assert.NotEqual(string.Empty, errors);
        Assert.Equal("three\nONE\nnew\ntwo\n", Text("n.md"));
        Assert.True(File.Exists(In("work", "n.md")));
    }

    [Fact]
    public void C_TypesLinesInPlaceOfLines_AsInEd_AndWithATextIsChange()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\nfour\n");
        // "c" alone: $line, shown, then the lines typed in its place (more than one, too)
        var (output, errors, _, _) = Run("file n.md 2\nc\nTWO\nTWO-B\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  2  two", output);
        Assert.Equal("one\nTWO\nTWO-B\nthree\nfour\n", Text("n.md"));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} changed", In("work", "n.md"), 2, 3), output);
        // "c 3-4": lines of $file, one line typed for two; "c n.md +1"; "c +1" with a text is change
        Run("file n.md\nc 3-4\nTHREE\n.\nc n.md +1\nONE\n.\nc +4 FOUR\n");
        Assert.Equal("ONE\nTWO\nTHREE\nFOUR\n", Text("n.md"));
        // "." at once: nothing typed, and nothing deleted
        (output, _, _, _) = Run("file n.md\nc 1-4\n.\n");
        Assert.Contains(Lang.T("Nothing typed: the lines are as they were"), output);
        Assert.Equal("ONE\nTWO\nTHREE\nFOUR\n", Text("n.md"));
        // One step of undo: the lines typed out, the old lines back
        Run("file n.md\nc +2\nx\ny\n.\nundo\n");
        Assert.Equal("ONE\nTWO\nTHREE\nFOUR\n", Text("n.md"));
        // A number without + is not taken as a line, and a line past the end is told
        (_, errors, _, _) = Run("file n.md\nc 9\n.\nc +9\n.\n");
        Assert.Contains(Lang.F("A line is given with +: c +{0}", "9"), errors);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "n.md"), 4), errors);
        // Joined: "c%+2" is "c % +2"
        Run("file n.md\nc%+2\nSecond\n.\n");
        Assert.Equal("ONE\nSecond\nTHREE\nFOUR\n", Text("n.md"));
    }

    [Fact]
    public void TheFileLeftOut_IsFile_TheFileOfTheLastCommand()
    {
        File.WriteAllText(In("work", "n.md"), "one  \ntwo\nthree\nfour\n");
        // trim alone, replace with two words, change, lines and shift with lines first
        var (_, errors, _, _) = Run("file n.md\ntrim\nreplace two TWO\nchange +1 ONE\nlines 3-4 upper\nshift +4 top\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("FOUR\nONE\nTWO\nTHREE\n", Text("n.md"));
        // insert at a place, blank at the bottom
        (_, errors, _, _) = Run("file n.md\ninsert bottom five\ninsert +1 zero\nblank bottom\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("zero\nFOUR\nONE\nTWO\nTHREE\nfive\n\n", Text("n.md"));
        // words with a line alone, word with a line and the words, and with the words alone: of $line
        File.WriteAllText(In("work", "w.md"), "a b c\nd e f\n");
        (_, errors, _, _) = Run("file w.md\nwords 2\nwords +1\nword 2 1 replace D\nword 3 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a b c\nD e F\n", Text("w.md"));
        // clip text, lines and words
        (var output, errors, _, _) = Run("file w.md\nclip lines 2\necho [$clip]\nclip words 1 2-3\necho [$clip]\nclip text\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("[D e F]", output);
        Assert.Contains("[b c]", output);
        // No $file yet: told
        (_, errors, _, _) = Run("trim\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        // A word that is a file here is the file: "replace n.md TWO" is the new text left out
        (_, errors, _, _) = Run("file w.md\nreplace n.md TWO\n");
        Assert.Contains(Lang.T("Give the file, the text and what replaces it: replace notes.md draft final"), errors);
        Assert.Equal("a b c\nD e F\n", Text("w.md"));
    }

    [Fact]
    public void Ampersand_RunsTheLastCommandWithATextAgain_WithANewText()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        File.WriteAllText(In("work", "o.md"), "other\n");
        // Nothing to repeat yet
        var (_, errors, _, _) = Run("& text\n");
        Assert.Contains(Lang.T("& repeats the last insert, change, retype, word or lines with a text: none yet"), errors);
        // insert: each text after the line put in last, also after a peek of another file ($file changed)
        (_, errors, _, _) = Run("file n.md\ninsert $file +2 A\npeek o.md\n& B\n& C\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nA\nB\nC\ntwo\nthree\n", Text("n.md"));
        Assert.Equal("other\n", Text("o.md"));
        // change: the one line made of the lines (4-6 is line 4 now); c with a text is change
        Run("change n.md 4-6 X\n& Y\nc n.md +1 uno\n& eins\n");
        Assert.Equal("eins\nA\nB\nY\n", Text("n.md"));
        // word: the same word; lines: the same lines
        Run("word n.md 2 1 replace Alpha\n& Alef\nlines n.md 3-4 end (Fri)\n& (Mon)\n");
        Assert.Equal("eins\nAlef\nB (Fri) (Mon)\nY (Fri) (Mon)\n", Text("n.md"));
        // One step of undo for each &, and the line as typed names it
        var (output, _, _, _) = Run("lines n.md 1 start -\n& +\nundo\n");
        Assert.Contains(Lang.F("Undone: {0}", "& +"), output);
        Assert.Equal("- eins\nAlef\nB (Fri) (Mon)\nY (Fri) (Mon)\n", Text("n.md"));
        // Without a text it tells what it repeats; a command with two texts, or none, is not kept
        (_, errors, _, _) = Run("insert n.md bottom Z\n&\nreplace n.md Z Zed\nlines n.md 1 upper\n& last\n");
        Assert.Contains(Lang.F("& takes the new text: & new text (it repeats {0})", "insert"), errors);
        Assert.EndsWith("Zed\nlast\n", Text("n.md"));
        Assert.StartsWith("- EINS\n", Text("n.md"));
        // forget forgets it
        (_, errors, _, _) = Run("insert n.md bottom Q\nforget\n& R\n", yes: true);
        Assert.Contains(Lang.T("& repeats the last insert, change, retype, word or lines with a text: none yet"), errors);
    }

    [Fact]
    public void Run_TakesTheLinesAfterCAndAJoinedInput_AsText()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // ($1 in the lines typed is text: only the commands of the script get the words of run)
        File.WriteAllText(In("work", "s.txt"), "echo $1\nfile n.md\nc%+1\nCost $1\n.\na%+2\nTax $1\n.\n");
        var (_, errors, _, _) = Run("run s.txt 5\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Cost $1\nTax $1\n", Text("n.md"));
    }

    [Fact]
    public void Buffer_ChangesOnlyTheBuffer_AndWriteWritesTheFileOnce()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // "buffer n.md": $file is the buffer, at its last line; the line commands change it, not n.md
        var (output, errors, _, session) = Run("buffer n.md\na\nthree\n.\nchange % +1 ONE\nlines % 2 upper\necho $buffer[1]\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Assert.Contains("$buffer: line 3 put in\n", output);
        Assert.Contains("$buffer: line 1 changed\n", output);
        Assert.Contains("\nONE\n", output);
        Assert.DoesNotContain(_data, output);
        Assert.Contains("[$buffer*]", session.Prompt());
        // "write": the buffer written to n.md, once; the mark of the prompt gone
        (output, errors, _, session) = Run("write\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\nTWO\nthree\n", Text("n.md"));
        Assert.Contains(Lang.F("$buffer written to {0} ({1} lines)", In("work", "n.md"), 3), output);
        Assert.DoesNotContain("[$buffer*]", session.Prompt());
        // undo works on the buffer: the file is not touched
        Run("e n.md\nchange % +1 uno\nundo\nw\n");
        Assert.Equal("ONE\nTWO\nthree\n", Text("n.md"));
        // After write the buffer goes on as $file: a and % change the buffer, not the file written
        (_, errors, _, session) = Run("e n.md\na\nfour\n.\nw\na\nfive\n.\nchange % +1 one\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\nTWO\nthree\nfour\n", Text("n.md"));
        Assert.Contains("[$buffer*]", session.Prompt());
    }

    [Fact]
    public void Buffer_New_HasNoFile_UntilWrite_AndWriteMakesANewFile()
    {
        // ("write chapter": chapter.md, as new names a file)
        var (_, errors, _, _) = Run("buffer new\na\nDraft line\n.\nwrite\nwrite chapter\n");
        Assert.Contains(Lang.T("$buffer has no file yet: write notes.md gives it one"), errors);
        // (a new buffer has the line endings of the setting newlineendings: those of the system)
        Assert.Equal("Draft line" + Environment.NewLine, Text("chapter.md"));
        // The buffer goes on with that file: w writes to it again
        Run("insert $buffer bottom More\nw\n");
        Assert.Equal("Draft line" + Environment.NewLine + "More" + Environment.NewLine, Text("chapter.md"));
    }

    [Fact]
    public void Write_IsRefusedWhenTheFileWasChangedMeanwhile_AndAsksBeforeReplacingAnotherFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("buffer n.md\nchange % +1 ONE\n");
        // Changed by another program meanwhile: nothing written over
        File.WriteAllText(In("work", "n.md"), "changed elsewhere\n");
        File.SetLastWriteTimeUtc(In("work", "n.md"), DateTime.UtcNow.AddMinutes(5));
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing is written (write other.md keeps $buffer in another file)", In("work", "n.md")), errors);
        Assert.Equal("changed elsewhere\n", Text("n.md"));
        // Another file that is there: asked first (from a script: no, unless --yes)
        var (output, _, _, _) = Run("write plot.md\n");
        Assert.Contains(Lang.T("Nothing written"), output);
        Assert.Equal("Plot\n", Text("plot.md"));
        Run("write plot.md\n", yes: true);
        Assert.Equal("ONE\n", Text("plot.md"));
    }

    [Fact]
    public void Buffer_WithChangesNotWritten_IsNotReplacedOrDroppedWithoutAsking()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("buffer new\ninsert $buffer bottom Kept\n");
        // From a script: refused, and asked for drop (the answer is no)
        var (output, errors, _, _) = Run("buffer n.md\ndrop\nbuffer\n");
        Assert.Contains(Lang.T("$buffer has changes not written: write or drop them first"), errors);
        Assert.Contains(Lang.T("The buffer is as it was"), output);
        Assert.Contains(Lang.T("It has changes not written: write writes them, drop throws them away"), output);
        // At the start they are told; drop with --yes throws them away
        (output, _, _, _) = Run("exit\n", terminal: true);
        Assert.Contains(Lang.T("$buffer has changes not written: buffer shows it, write writes them, drop throws them away"), output);
        // At a terminal, buffer asks: C keeps the buffer as it is, D throws the changes away and reads the file
        (output, _, _, _) = Run("buffer n.md\nC\nbuffer n.md\nD\n", terminal: true);
        Assert.Contains(Lang.T("The buffer is as it was"), output);
        Assert.Contains(Lang.T("$buffer: 1 line from {0}, which is not changed until write").Replace("{0}", In("work", "n.md")), output);
        Run("buffer new\ninsert $buffer bottom Kept\n");
        (output, _, _, _) = Run("drop\nbuffer\n", yes: true);
        Assert.Contains(Lang.T("$buffer dropped"), output);
        Assert.Contains(Lang.T("No buffer: buffer new makes one, buffer notes.md reads a file into it"), output);
        Assert.False(Directory.EnumerateFiles(Path.Combine(_data, "buffers")).Any());
    }

    [Fact]
    public void Star_StartsANewBuffer_AndTypesLinesInIt_AfterAskingWhenTheBufferHasChanges()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        string BufferText() => File.ReadAllText(Buffers.Of(Buffers.Main)!.Path).ReplaceLineEndings("\n");

        // No buffer: one is made, and the lines typed go in it
        var (output, errors, _, session) = Run("*\nFirst\nSecond\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.T("$buffer: an empty buffer, with no file yet (write notes.md gives it one)"), output);
        Assert.Equal("First\nSecond\n", BufferText());
        Assert.Equal(Buffers.Of(Buffers.Main)!.Path, session.WorkedFile);
        // Changes not written: asked; C keeps the buffer, and nothing is typed (the line after it is a command)
        (output, errors, _, _) = Run("*\nC\npwd\n", terminal: true);
        Assert.Contains(Lang.T("$buffer has changes not written"), output);
        Assert.Contains(Lang.T("It has no file yet: cancel, then write notes.md writes it to a file"), output);
        Assert.Contains(Lang.T("The buffer is as it was"), output);
        Assert.Contains(In("work"), output);
        Assert.Equal("First\nSecond\n", BufferText());
        // D throws them away, and the lines go in a new buffer
        Assert.Equal(string.Empty, Run("*\nD\nAnew\n.\n", terminal: true).Errors);
        Assert.Equal("Anew\n", BufferText());
        // A buffer of a file: W writes the changes to it first
        Run("buffer n.md\nD\ninsert $buffer bottom two\n", terminal: true);
        Run("*\nW\nFresh\n.\n", terminal: true);
        Assert.Equal("one\ntwo\n", Text("n.md").ReplaceLineEndings("\n"));
        Assert.Equal("Fresh\n", BufferText());
        // From a script: refused, nothing asked, and nothing typed in the buffer
        (_, errors, _, _) = Run("*\n");
        Assert.Contains(Lang.T("$buffer has changes not written: write or drop them first"), errors);
        Assert.Equal("Fresh\n", BufferText());
        // * takes nothing after it; explain and help tell what it runs
        Assert.Contains(Lang.F("{0} takes nothing after it: {0} alone starts a new buffer to type in", "*"), Run("* notes\n").Errors);
        Assert.Contains("* runs:\n  buffer new\n  input\n", Run("explain *\n").Output);
        Assert.Equal("*", HelpCommands("*")[0]);
        // (*p and ** are told as * with something after it)
        Assert.Contains(Lang.F("{0} takes nothing after it: {0} alone starts a new buffer to type in", "*"), Run("explain *p\n").Errors);
        // A register can hold *, as a program; and status shows the buffer as $buffer
        Run("drop\n", yes: true);
        (output, errors, _, _) = Run("reg st = *\n$st\nFrom a register\n.\nstatus\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("From a register\n", BufferText());
        Assert.Matches(@"\n  \$file +\$buffer\n", output);
    }

    [Fact]
    public void Buffer_IsRefusedByTheCommandsOnWholeFiles()
    {
        Run("buffer new\ninsert $buffer bottom x\n");
        var (_, errors, _, _) = Run("rename $buffer y.md\ndelete $buffer\ncopy $buffer Draft\nmove $buffer Draft\n" +
                                    "convert $buffer lf\ncd $buffer\ntag add $buffer draft\npath $buffer\npeek $buffer\npeek save\n");
        var refused = Lang.T("$buffer is a buffer, not a file: write notes.md gives it a file");
        Assert.Equal(8, errors.Split(refused).Length - 1);
        Assert.Contains(Lang.T("A window of $buffer is not kept: write notes.md, then peek it and save the window"), errors);
        // Not in the latest files: only the file it is written to
        FileHistory.Load();
        Assert.DoesNotContain(FileHistory.Items, entry => entry.Path.Contains("buffers", StringComparison.Ordinal));
        // $buffer before there is a buffer: told
        (_, errors, _, _) = Run("drop\npeek $buffer\n", yes: true);
        Assert.Contains(Lang.T("No buffer: buffer new makes one, buffer notes.md reads a file into it"), errors);
    }

    [Fact]
    public void Buffer_TabCompletesNewAndFiles_AndEAndWAreItsShortForms()
    {
        Assert.Equal("buffer new", Tab(Completion(), "buffer ne"));
        Assert.Equal("e plot.md", Tab(Completion(), "e pl"));
        Assert.Equal("w plot.md", Tab(Completion(), "w pl"));
        Assert.Equal(["e", "buffer [file|n|new]"], HelpCommands("e"));
    }

    // The info of the buffer, in the data directory of the test
    private string BufferInfo => Path.Combine(_data, "buffers", "buffer.info");

    [Fact]
    public void Buffer_FromAFileNamedInfo_IsNotItsOwnInfo_AndAnotherExtensionGoes()
    {
        // (a buffer of "x.info" is "$buffer.info"; its info is "buffer.info")
        File.WriteAllText(In("work", "x.info"), "one\n");
        var (_, errors, _, _) = Run("buffer x.info\nchange % +1 ONE\nwrite\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\n", Text("x.info"));
        // A buffer of a .txt file, then a new one: the file of the one before goes
        File.WriteAllText(In("work", "n.txt"), "t\n");
        Run("buffer n.txt\nbuffer new\n");
        Assert.Equal(["$buffer.md", "buffer.info"],
            Directory.EnumerateFiles(Path.Combine(_data, "buffers")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Buffer_WriteThemFirst_ReadsTheFileAsWritten()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // "buffer n.md" again with a line not written: W writes it, then reads n.md as it is now
        var (output, _, _, _) = Run("buffer n.md\na\ntwo\n.\nbuffer n.md\nW\nbuffer\n", terminal: true);
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.F("$buffer: {0} lines from {1}, which is not changed until write", 2, In("work", "n.md")), output);
        Assert.DoesNotContain(Lang.T("It has changes not written: write writes them, drop throws them away"), output);
    }

    [Fact]
    public void Write_TellsAChangeMeanwhile_ByTheContent_NotTheTime()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var time = File.GetLastWriteTimeUtc(In("work", "n.md"));
        Run("buffer n.md\nchange % +1 ONE\n");
        // Changed by another program to a text as long, with the time it had: still told, nothing written over
        File.WriteAllText(In("work", "n.md"), "two\n");
        File.SetLastWriteTimeUtc(In("work", "n.md"), time);
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing is written (write other.md keeps $buffer in another file)", In("work", "n.md")), errors);
        Assert.Equal("two\n", Text("n.md"));
    }

    [Fact]
    public void Write_WithoutChanges_WritesNothing_AndAFileDeletedMeanwhileIsMadeAgain_AndTold()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var time = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(In("work", "n.md"), time);
        // No changes: nothing written, so the time of the file stays
        var (output, _, _, _) = Run("buffer n.md\nw\n");
        Assert.Contains(Lang.F("Nothing to write: {0} is as $buffer", In("work", "n.md")), output);
        Assert.Equal(time, File.GetLastWriteTimeUtc(In("work", "n.md")));
        // The file deleted meanwhile: made again by write, and told
        File.Delete(In("work", "n.md"));
        (output, _, _, _) = Run("w\n");
        Assert.Contains(Lang.F("{0} was not there: made again", In("work", "n.md")), output);
        Assert.Equal("one\n", Text("n.md"));
    }

    [Fact]
    public void Buffer_IsReadAgain_WhenAnotherBeelineChangedIt_AndOneLeftHalfMadeHasNoFile()
    {
        File.WriteAllText(In("work", "a.md"), "a\n");
        File.WriteAllText(In("work", "b.md"), "b\n");
        Run("buffer a.md\n");
        // Another Beeline made another buffer meanwhile (its info written): this one reads it again
        var info = File.ReadAllText(BufferInfo).Replace(In("work", "a.md"), In("work", "b.md"));
        File.WriteAllText(BufferInfo, info);
        var (output, _, _, _) = Run("buffer\n");
        Assert.Contains(Lang.F("$buffer: 1 line, to be written to {0}", In("work", "b.md")), output);
        // A buffer left "making" (Beeline stopped while it was made): no file to be written to, nothing written
        File.WriteAllText(BufferInfo, info + "making=yes\n");
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains(Lang.T("$buffer has no file yet: write notes.md gives it one"), errors);
        Assert.Equal("a\n", Text("a.md"));
        Assert.Equal("b\n", Text("b.md"));
    }

    [Fact]
    public void Buffer_AChangeAsLong_WithTheSameTime_IsSeen_AlsoByThePromptRightAfterIt()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("buffer n.md\n");
        var buffer = Buffers.Of(Buffers.Main)!;
        Assert.False(Buffers.HasChanges(buffer, true));
        // The file of the buffer changed to a text as long, with the time it had (a file system with coarse times)
        var time = File.GetLastWriteTimeUtc(buffer.Path);
        File.WriteAllText(buffer.Path, "two\n");
        File.SetLastWriteTimeUtc(buffer.Path, time);
        // What is decided hashes again; the prompt too, as the file was written in the last seconds
        Assert.True(Buffers.HasChanges(buffer));
        Assert.True(Buffers.HasChanges(buffer, true));
        var (output, _, _, _) = Run("write\n");
        Assert.DoesNotContain(Lang.F("Nothing to write: {0} is as $buffer", In("work", "n.md")), output);
        Assert.Equal("two\n", Text("n.md"));
    }

    [Fact]
    public void Buffer_Messages_NameIt_AndYourText_IsShownAsItIs()
    {
        File.WriteAllText(In("work", "h.md"), "# A $buffer.md\n");
        var (output, _, _, _) = Run("buffer new\ninsert $buffer bottom x\nreg note The file $$buffer.md here\nreg\nreg note\n" +
                                    "shift -s h.md nothere up\nnew $$buffer.md\n");
        // $file is a value set by Beeline: named $buffer, not by its path in the data directory
        Assert.Matches(@"\n  \$file +\$buffer\n", output);
        Assert.DoesNotContain(Path.Combine(_data, "buffers"), output);
        // A register, the headings of a file, and a file of that name elsewhere: as they are
        Assert.Contains("The file $buffer.md here", output.Split(Lang.T("Set by Beeline:"))[0]);
        Assert.Contains("\nThe file $buffer.md here\n", output);
        Assert.Contains("  1  # A $buffer.md\n", output);
        Assert.Contains(In("work", "$buffer.md"), output);
    }

    [Fact]
    public void InfoLine_ShowsWhatAtAndAmpersandStandFor_AboveThePrompt_AtATerminalOnly()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        try
        {
            Shell.InfoLine = Shell.DefaultInfoLine;
            // Before a file, a window and an &: "--" for each; then the file and the line of @, and the insert of &
            // without its text, the file by its name
            var (output, _, _, _) = Run("insert n.md +2 New line\nexit\n", terminal: true);
            Assert.Contains("@ -- | pb -- | & --\n", output);
            Assert.Contains("@ n.md:2 | pb -- | & insert n.md +3\n", output);
            // The buffer is $buffer; a file without a line, its name alone
            (output, _, _, _) = Run("buffer new\nexit\n", terminal: true);
            Assert.Contains("@ $buffer | pb", output);
            // Not from a file or a pipe
            (output, _, _, _) = Run("insert n.md top x\n");
            Assert.DoesNotContain("@ ", output);
        }
        finally
        {
            Shell.InfoLine = [];
        }
    }

    [Fact]
    public void InfoLine_ShowsThePartsSet_InTheirOrder_AndPbTheWindowSavedOrBroughtBackLast()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        PeekMarks.FilePathOverride = Path.Combine(_data, PeekMarks.FileName);
        PeekMarks.Clear();
        try
        {
            Shell.InfoLine = ["pb", "tag", "@"];
            // pb: the window saved last, "(default)" for the one without a name, "--" when it is deleted; tag: $tag
            var (output, _, _, _) = Run("peek n.md 2\nps intro\nps\ntag add n.md draft\ntag draft\nps -d\nexit\n", terminal: true);
            Assert.Contains("pb -- | tag -- | @ n.md:1\n", output);
            Assert.Contains("pb intro | tag -- | @ n.md:1\n", output);
            Assert.Contains("pb " + Lang.T("(default)") + " | tag -- | @ n.md:1\n", output);
            Assert.Contains("pb " + Lang.T("(default)") + " | tag draft | @ n.md:1\n", output);
            Assert.Contains("pb -- | tag draft | @ n.md:1\n", output);
            // pb: the window brought back last
            (output, _, _, _) = Run("pb intro\nexit\n", terminal: true);
            Assert.Contains("pb intro | tag", output);
        }
        finally
        {
            Shell.InfoLine = [];
        }
    }

    [Fact]
    public void Separator_IsALineOfUnderscores_AsLongAsTheInfoLine_OrThePathLineWithoutIt()
    {
        try
        {
            Shell.InfoLine = Shell.DefaultInfoLine;
            Shell.Separator = true;
            var (output, _, _, _) = Run("exit\n", terminal: true);
            Assert.Contains("\n" + new string('_', "@ -- | pb -- | & --".Length) + "\n@ -- | pb -- | & --\n", "\n" + output);
            // Without the info line: above the path line, as long as it is
            Shell.InfoLine = [];
            Shell.PathLine = true;
            var lines = Run("exit\n", terminal: true).Output.Split('\n');
            var at = Array.FindIndex(lines, line => line.Length > 0 && line.All(c => c == '_'));
            Assert.True(at >= 0);
            Assert.Equal(lines[at + 1].Length, lines[at].Length);
            // Without either: no line of "_"
            Shell.PathLine = false;
            (output, _, _, _) = Run("exit\n", terminal: true);
            Assert.DoesNotContain("__", output);
        }
        finally
        {
            Shell.InfoLine = [];
            Shell.PathLine = false;
            Shell.Separator = false;
        }
    }

    [Fact]
    public void StartBuffer_MakesAnEmptyBuffer_AtATerminal_WhenThereIsNone_AndMakesItFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        try
        {
            Shell.StartBuffer = true;
            Shell.LastFile = In("work", "n.md");
            // From a file or a pipe: none made
            Run("pwd\n");
            Assert.Null(Buffers.Of(Buffers.Main));
            // At a terminal: an empty buffer, with no changes, and it is $file, at the top (not the file worked on last)
            var (_, _, _, session) = Run("exit\n", terminal: true);
            Assert.NotNull(Buffers.Of(Buffers.Main));
            Assert.False(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
            Assert.DoesNotContain("[$buffer*]", session.Prompt());
            Assert.Equal(Buffers.Of(Buffers.Main)!.Path, session.WorkedFile);
            Assert.Equal(0, session.WorkedLine);
            // (so "a" alone types into it)
            Run("a\nFirst\n.\n", terminal: true);
            Assert.Equal("First\n", File.ReadAllText(Buffers.Of(Buffers.Main)!.Path).ReplaceLineEndings("\n"));
            // A buffer there is left as it is, also with changes not written, and is $file at the last line
            Run("insert $buffer bottom Kept\n");
            (_, _, _, session) = Run("exit\n", terminal: true);
            Assert.True(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
            Assert.Equal(Buffers.Of(Buffers.Main)!.Path, session.WorkedFile);
            Assert.Equal(2, session.WorkedLine);
            // Off: $file is the file worked on last, and no buffer is made after drop
            Shell.StartBuffer = false;
            Run("drop\n", yes: true);
            (_, _, _, session) = Run("exit\n", terminal: true);
            Assert.Null(Buffers.Of(Buffers.Main));
            Assert.Equal(In("work", "n.md"), session.WorkedFile);
        }
        finally
        {
            Shell.StartBuffer = false;
            Shell.LastFile = string.Empty;
        }
    }

    [Fact]
    public void Input_Alone_InAFileWithNoLines_PutsTheLinesAtTheTop_AsInputTopDoes()
    {
        File.WriteAllText(In("work", "e.md"), string.Empty);

        // (file e.md sets no line: in an empty file "a" and "input" alone are at the top all the same)
        var (_, errors, _, session) = Run("file e.md\na\nFirst\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("First\n", Text("e.md").ReplaceLineEndings("\n"));
        Assert.Equal(1, session.WorkedLine);
        File.WriteAllText(In("work", "e.md"), string.Empty);
        Assert.Equal(string.Empty, Run("file e.md\ninput\nOne\nTwo\n.\n", terminal: true).Errors);
        Assert.Equal("One\nTwo\n", Text("e.md").ReplaceLineEndings("\n"));
        // (insert @ too; a file with lines and no line set still needs one)
        File.WriteAllText(In("work", "e.md"), string.Empty);
        Assert.Equal(string.Empty, Run("file e.md\ninsert @ Only\n").Errors);
        Assert.Equal("Only\n", Text("e.md").ReplaceLineEndings("\n"));
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "e.md"),
            Run("file e.md\na\nMore\n.\n", terminal: true).Errors);
    }

    [Fact]
    public void Protect_TurnsTheProtectionOfBeelinesOwnFilesOffAndOn_AfterAsking_AndThePromptTellsIt()
    {
        var settings = Path.Combine(_data, FileIo.SettingsFileName);
        try
        {
            // From a file or a pipe: asked, and the answer is no without --yes
            var (output, _, _, _) = Run("protect off\nprotect\n");
            Assert.Contains(Lang.T("Beeline's own files are still protected"), output);
            Assert.Contains(Lang.T("Beeline's own files are protected: protect off lets the commands change them"), output);
            Assert.NotNull(FileRules.ProtectionOf(settings, false));
            // With --yes: off until protect on, and the prompt says so
            (output, _, _, var session) = Run("protect off\nprotect\n", yes: true);
            Assert.Contains(Lang.T("Beeline's own files are not protected until Beeline ends: protect on protects them again"), output);
            Assert.Null(FileRules.ProtectionOf(settings, false));
            Assert.Contains("[unprotected]", session.Prompt());
            (output, var errors, _, session) = Run("protect on\nprotect now\n");
            Assert.Contains(Lang.T("Beeline's own files are protected again"), output);
            Assert.Contains(Lang.T("Give on or off, or nothing: protect off, protect on, protect"), errors);
            Assert.NotNull(FileRules.ProtectionOf(settings, false));
            Assert.DoesNotContain("[unprotected]", session.Prompt());
            Assert.Equal("protect off", Tab(Completion(), "protect of"));
        }
        finally
        {
            FileRules.Unprotected = false;
        }
    }

    [Fact]
    public void PeekEnter_EnterAfterAPeek_MovesTheWindowOnByEnterstep_AndTellsTheEnd()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 8).Select(i => "line " + i + "\n")));
        try
        {
            Shell.PeekEnter = true;
            Shell.EnterStep = 2;
            // Enter after peek: lines 3-5, then 5-7, 7-8 at the end, then the end told
            var (output, _, _, _) = Run("peek n.md 3\n\n\n\n\n", terminal: true);
            Assert.Contains("  3  line 3\n  4  line 4\n  5  line 5\n", output);
            Assert.Contains("  5  line 5\n  6  line 6\n  7  line 7\n", output);
            Assert.Contains(Lang.F("The end of {0}", "n.md"), output);
            // After another command, Enter does nothing; from a file or a pipe neither
            (output, _, _, _) = Run("peek n.md 3\npwd\n\n", terminal: true);
            Assert.DoesNotContain("  4  line 4", output);
            (output, _, _, _) = Run("peek n.md 3\n\n");
            Assert.DoesNotContain("  4  line 4", output);
            // Off: nothing
            Shell.PeekEnter = false;
            (output, _, _, _) = Run("peek n.md 3\n\n", terminal: true);
            Assert.DoesNotContain("  4  line 4", output);
        }
        finally
        {
            Shell.PeekEnter = false;
            Shell.EnterStep = Shell.DefaultEnterStep;
        }
    }

    [Fact]
    public void PeekEnter_AfterAPeekThatFailed_OrALineRefused_DoesNothing()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 8).Select(i => "line " + i + "\n")));
        try
        {
            Shell.PeekEnter = true;
            // (a file not there, a directory, a command again that is not there: the window of n.md stays)
            foreach (var failed in new[] { "peek gone.md", "peek .", "!99" })
            {
                var (output, _, _, _) = Run("peek n.md 3\n" + failed + "\n\n", terminal: true);
                Assert.DoesNotContain("  6  line 6", output);
            }
        }
        finally
        {
            Shell.PeekEnter = false;
        }
    }

    [Theory]
    [InlineData("~/notes", 40, "~/notes")]
    [InlineData("~/abcdefghij", 10, "...defghij")]
    // (wide characters take two cells each: cut by cells, never by characters, and never split)
    [InlineData("~/" + "北京市北京市北京市北京市", 12, "...市北京市")]
    [InlineData("~/" + "北京市北京市北京市北京市", 30, "~/" + "北京市北京市北京市北京市")]
    public void PathLineOf_CutsAtTheStart_ToTheCellsOfTheWindow(string path, int width, string expected)
    {
        Assert.Equal(expected, ShellSession.PathLineOf(path, width));
        Assert.True(TextMetrics.WidthOf(ShellSession.PathLineOf(path, width)) <= width);
    }

    [Fact]
    public void PartInside_IsThePathAfterTheDirectory_AsTheFileSystemComparesNames()
    {
        var directory = In("work");
        Assert.Equal(Path.Combine("a", "b.md"), FileOperations.PartInside(Path.Combine(directory, "a", "b.md"), directory));
        Assert.Equal("a", FileOperations.PartInside(Path.Combine(directory, "a") + Path.DirectorySeparatorChar, directory));
        Assert.Null(FileOperations.PartInside(directory, directory));
        Assert.Null(FileOperations.PartInside(directory + "x", directory));
        Assert.Null(FileOperations.PartInside(Path.Combine(directory, "..", "other"), directory));
        // (letter case alike on Windows and macOS: never "../../WORK/a")
        if (FileOperations.NamesIgnoreCase)
        {
            Assert.Equal("a", FileOperations.PartInside(Path.Combine(directory.ToUpperInvariant(), "a"), directory));
        }
    }

    [Theory]
    [InlineData(",")]
    [InlineData(" , ")]
    [InlineData("@ x")]
    [InlineData("@ @")]
    public void ParseInfoLine_RefusesCommasAlone_UnknownAndTwiceTheSamePart(string value)
    {
        Assert.Null(Shell.ParseInfoLine(value));
    }

    [Fact]
    public void SetInfoline_TakesTheParts_TrueAndFalse_AndRefusesAPartThatIsNot()
    {
        FileIo.SaveSettings();
        try
        {
            var (output, errors, _, _) = Run("set infoline @ tag\nset infoline true\nset infoline false\nset infoline @ when\n");
            Assert.Contains("  infoline = @ tag\n", output);
            Assert.Contains("  infoline = @ pb &\n", output);
            Assert.Contains("  infoline = false\n", output);
            Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "infoline", "@ when", "false"), errors);
            Assert.Empty(Shell.InfoLine);
        }
        finally
        {
            Shell.InfoLine = [];
        }
    }

    [Fact]
    public void ShortPrompt_ShowsTheFirstPartAndTheLastFolder_AndPathLineTheWholePath()
    {
        var separator = Path.DirectorySeparatorChar;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal("~", ShellSession.PromptPath(home));
        Assert.Equal("~/Documents", ShellSession.PromptPath(Path.Combine(home, "Documents")));
        Assert.Equal("~/../Plot", ShellSession.PromptPath(Path.Combine(home, "Documents", "Notes", "Plot")));
        // The root stays as it is, with "/" ("C:/" on Windows)
        var root = Path.GetPathRoot(Path.GetFullPath(_directory))!;
        Assert.Equal(root.Replace(separator, '/'), ShellSession.PromptPath(root));
        try
        {
            Shell.PromptForm = Shell.ShortPromptForm;
            Shell.PathLine = true;
            var (output, _, _, session) = Run("exit\n", terminal: true);
            Assert.Equal(ShellSession.PromptPath(In("work")) + "> ", session.Prompt());
            // The path line: the whole path (from ~ in the home directory), above the prompt
            Assert.Contains(separator + "work\n", output);
        }
        finally
        {
            Shell.PromptForm = Shell.FullPromptForm;
            Shell.PathLine = false;
        }
    }

    [Fact]
    public void Buffer_TheTextOfAFile_IsShownAsItIs_NotRenamed()
    {
        // ("$buffer.md" is the name of the file of the buffer, renamed in messages only)
        File.WriteAllText(In("work", "n.md"), "The file $buffer.md\n");
        var (output, _, _, _) = Run("buffer new\npeek n.md\necho The file $$buffer.md\n");
        Assert.Contains("  1  The file $buffer.md\n", output);
        Assert.Contains("\nThe file $buffer.md\n", output);
    }

    [Fact]
    public void Buffer_ExitAndTheEndOfTheInput_AskWithChangesNotWritten_AndNeverForEver()
    {
        // n: stays; the end of the input then asks once, and the end again leaves
        var (output, _, _, _) = Run("buffer new\ninsert $buffer bottom x\nexit\nn\n", terminal: true);
        Assert.Equal(2, output.Split(Lang.T("$buffer has changes not written: leave all the same?")).Length - 1);
        // y: leaves at once
        (output, _, _, _) = Run("exit\ny\npwd\n", terminal: true);
        Assert.DoesNotContain(In("work") + "\n", output);
    }

    [Fact]
    public void Buffer_LinesPastTheEnd_AreRefused()
    {
        var (_, errors, _, _) = Run("buffer new\necho $buffer[1]\ninsert $buffer bottom one\necho $buffer[2]\n");
        Assert.Contains(Lang.F("${0}[{1}]: ${0} is empty", "buffer", "1"), errors);
        Assert.Contains(Lang.F("${0}[{1}] is past the end: ${0} has one line", "buffer", "2"), errors);
    }

    [UnixFact]
    public void Buffer_AFileWithALineBreakInItsName_IsRefused()
    {
        File.WriteAllText(In("work", "a\nb.md"), "x\n");
        // (ls again before write 3: buffer new makes the buffer the last list)
        var (_, errors, _, _) = Run("ls\nbuffer 3\nbuffer new\nls\nwrite 3\n");
        Assert.Contains(Lang.F("{0} has a line break in its name: it cannot be read into the buffer", In("work", "a\nb.md")), errors);
        Assert.Contains(Lang.F("{0} has a line break in its name: write it to another name", In("work", "a\nb.md")), errors);
    }

    [Fact]
    public void JoinedLines_WithPlus_AreARange_AndAmpersandAfterAFailureRepeatsNothing()
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n4\n5\n6\n7\n");
        // "change%+4-6" is "change % +4-6": lines 4 to 6, not line 4 and a text "- 6"
        Run("file n.md\nchange%+4-6 X\n");
        Assert.Equal("1\n2\n3\nX\n7\n", Text("n.md"));
        // & after a change that was refused: nothing repeated (the insert before it is not)
        var (_, errors, _, _) = Run("insert n.md top A\nchange n.md +99 Y\n& Z\n");
        Assert.Contains(Lang.T("& repeats the last insert, change, retype, word or lines with a text: none yet"), errors);
        Assert.Equal("A\n1\n2\n3\nX\n7\n", Text("n.md"));
        // & after c with typed lines (no text): the command before stays
        Run("insert n.md bottom B\nc n.md +1\nAA\n.\n& C\n");
        Assert.Equal("AA\n1\n2\n3\nX\n7\nB\nC\n", Text("n.md"));
    }

    [Fact]
    public void PeekNumbersOff_WithTheMarkers_ShowsTheTextAfterTwoBlanks_AndTheFoundLineMarked()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\nThe storm grew.\n");
        try
        {
            Shell.PeekNumbers = false;
            Shell.Markers = true;
            var (output, _, _, _) = Run("peek n.md /storm\n");
            Assert.Contains("-> n.md\n  # Notes\n> The storm grew.\n", output);
        }
        finally
        {
            Shell.PeekNumbers = Shell.DefaultPeekNumbers;
            Shell.Markers = false;
        }
    }

    [Fact]
    public void Open_WithANumberWithoutPlus_TellsHowToGiveTheLine_UnlessAFileHasThatName()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "my n.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("open n.md 2\nopen my n.md 2\n");
        Assert.Contains(Lang.F("{0} is not there: to open line {1}, type open {2} +{1}", "n.md 2", "2", "n.md"), errors);
        Assert.Contains(Lang.F("{0} is not there: to open line {1}, type open {2} +{1}", "my n.md 2", "2", "\"my n.md\""), errors);
        Assert.DoesNotContain(Lang.F("{0} is not there: new {0} makes it", "n.md 2"), errors);
        // A file named "n.md 2" is opened, as before
        File.WriteAllText(In("work", "n.md 2"), "x\n");
        (_, errors, _, _) = Run("open n.md 2\n");
        Assert.Empty(errors);
    }

    [Fact]
    public void InATerminal_TheQuestionsAreAnsweredOnALine()
    {
        var session = new ShellSession(new StringReader("y\n2\n\nYes\nyes\nno\n"), new StringWriter(), new StringWriter(),
            In("work"), true);
        string[] choices = [DialogText.ChoiceYes, DialogText.ChoiceNo];
        Assert.Equal(0, session.Pick("", "Go?", "", choices, ["Y", "N"], 1, false));
        Assert.Equal(1, session.Pick("", "Go?", "", choices, ["Y", "N"], 0, false));
        // Enter alone: the choice selected from the start
        Assert.Equal(1, session.Pick("", "Go?", "", choices, ["Y", "N"], 1, false));
        Assert.Equal(0, session.Pick("", "Go?", "", choices, ["Y", "N"], 1, false));
        // Guarded (deleting): only the first choice typed in full is yes
        Assert.Equal(0, session.Pick("", "Delete?", "", choices, ["", ""], 1, true));
        Assert.Equal(-1, session.Pick("", "Delete?", "", choices, ["", ""], 1, true));
        // The end of the input: no
        Assert.Equal(-1, session.Pick("", "Go?", "", choices, ["Y", "N"], 0, false));
    }

    [Fact]
    public void InATerminal_ThePromptShowsTheDirectory()
    {
        var (output, _, _, _) = Run("exit\n", terminal: true);
        Assert.Contains("> ", output);
        Assert.Contains("work> ", output);
    }

    [UnixFact]
    public void OnLinuxAndMacOS_TildeIsTheHomeDirectory_AndSlashTheSeparator()
    {
        var (_, errors, _, session) = Run("cd ~/\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            Path.GetFullPath(session.Directory));
    }

    // ---- Phase 2: the files

    [Fact]
    public void Words_AreSeparatedByBlanks_OrKeptTogetherInQuotes()
    {
        Assert.Equal(new[] { "rename", "my notes.md", "new.md" }, ShellSession.Words("rename \"my notes.md\"  new.md"));
        Assert.Empty(ShellSession.Words("   "));
        Assert.Equal(new[] { "" }, ShellSession.Words("\"\""));
    }

    [Fact]
    public void NewMkdirRenameCopyMove_WorkOnTheFiles_AndTheNewPlaceIsTheLastList()
    {
        var (output, errors, _, session) = Run(
            "new ideas\nmkdir old\ncopy plot.md old\nrename Ending.md \"The end.md\"\nmove 1 old\nls old\n");
        Assert.Equal(string.Empty, errors);
        // (a name without an extension gets that of new files)
        Assert.True(File.Exists(In("work", "ideas.md")));
        Assert.True(File.Exists(In("work", "plot.md")));
        Assert.True(File.Exists(In("work", "old", "plot.md")));
        Assert.False(File.Exists(In("work", "Ending.md")));
        // "move 1": the row of the last list, which was the file renamed
        Assert.True(File.Exists(In("work", "old", "The end.md")));
        Assert.Contains(Lang.F("Moved to {0}", In("work", "old", "The end.md")), output);
        Assert.Equal(2, session.LastList.Count);
    }

    [Fact]
    public void CopyAndMove_NeverOverwrite_AndNamesTakenAreTold()
    {
        Directory.CreateDirectory(In("work", "old"));
        File.WriteAllText(In("work", "old", "plot.md"), "Older\n");
        var (_, errors, code, _) = Run("copy plot.md old\nmove plot.md old\nnew plot.md\nmkdir Draft\n");
        Assert.Equal("Older\n", File.ReadAllText(In("work", "old", "plot.md")));
        Assert.Equal("Plot\n", File.ReadAllText(In("work", "plot.md")));
        Assert.Equal(4, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal(1, code);
    }

    [Fact]
    public void RenameAndMove_AreFollowedByTheHistory()
    {
        FileHistory.Add(In("work", "plot.md"), DateTime.UtcNow);
        FileHistory.Save();
        Run("rename plot.md story.md\n");
        FileHistory.Load();
        Assert.Equal(In("work", "story.md"), FileHistory.Items[0].Path);
    }

    [Fact]
    public void Delete_AsksFirst_AndGoesToTheTrash()
    {
        // From a file: not asked, so nothing is deleted
        var (output, _, _, _) = Run("delete plot.md\n");
        Assert.True(File.Exists(In("work", "plot.md")));
        Assert.Contains(Lang.T("Nothing was deleted"), output);
        // In a terminal: the answer typed in full; a letter is no
        Run("delete plot.md\ny\n", terminal: true);
        Assert.True(File.Exists(In("work", "plot.md")));
        Run("delete plot.md\n" + DialogText.ChoiceYes + "\n", terminal: true);
        Assert.False(File.Exists(In("work", "plot.md")));
        Assert.Single(Directory.GetFiles(Path.Combine(_data, "trash")), path => path.EndsWith("plot.md"));
        // With --yes, from a file: a directory with what is in it
        Run("delete Draft\n", yes: true);
        Assert.False(Directory.Exists(In("work", "Draft")));
    }

    [Fact]
    public void Delete_TellsWhereTheTrashIsOpened_InTheShell()
    {
        var (_, errors, _, _) = Run("delete plot.md\ndelete Draft\n");
        Assert.Contains(Lang.T("It can be found again in the trash (trash in the data directory)"), errors);
    }

    [Fact]
    public void TheFilesOfBeeline_CannotBeRenamedMovedOrDeleted_EvenWithYes()
    {
        File.WriteAllText(Path.Combine(_data, FileIo.SettingsFileName), "x\n");
        var settings = Path.Combine(_data, FileIo.SettingsFileName);
        var (_, errors, _, _) = Run("rename \"" + settings + "\" y.ini\ndelete \"" + _data + "\"\nmove \"" + settings +
                                     "\" Draft\n", yes: true);
        Assert.True(File.Exists(settings));
        Assert.True(Directory.Exists(_data));
        Assert.Equal(3, errors.TrimEnd('\n').Split('\n').Length);
    }

    [Fact]
    public void Peek_ShowsTheLinesNumbered_AndNeverWritesTheFile()
    {
        File.WriteAllText(In("work", "long.md"), string.Join("\n", Enumerable.Range(1, 50).Select(n => "Line " + n)));
        var before = File.GetLastWriteTimeUtc(In("work", "long.md"));
        var (output, errors, _, _) = Run("peek long.md\npeek long.md 10-12\npeek long.md 3\npeek Draft\npeek long.md x\n");
        Assert.Contains("   1  Line 1\n", output);
        Assert.Contains("  20  Line 20\n" + Lang.F("(lines {0}-{1} of {2})", 1, 20, 50), output);
        Assert.Contains("  10  Line 10\n  11  Line 11\n  12  Line 12\n", output);
        Assert.Contains("  3  Line 3\n", output);
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal(before, File.GetLastWriteTimeUtc(In("work", "long.md")));
    }

    [Fact]
    public void Find_FindsByNameAndByText_AndOpenGoesToTheLineFound()
    {
        File.WriteAllText(In("work", "Draft", "storm.md"), "Calm\nThe storm came\n");
        var (output, errors, _, session) = Run("find *.md\nfind -t storm\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("Ending.md", output);
        Assert.Contains("Draft" + Path.DirectorySeparatorChar + "storm.md:2  The storm came", output);
        // The last list: the file found by its text, at the line
        Assert.Equal((2, 1), session.LastList.Single().At);
        // (after a search, "find" alone shows it again: without one it asks for a name)
        ShellSession.ForgetFind();
        var (_, nothing, _, _) = Run("find\n");
        Assert.NotEqual(string.Empty, nothing);
    }

    // ---- Phase 3: the text of files, info, the settings, --run

    [Fact]
    public void Trim_ChangesTheFile_KeepingItsLineEndingsAndByteOrderMark()
    {
        var bom = new byte[] { 0xEF, 0xBB, 0xBF };
        File.WriteAllBytes(In("work", "list.txt"),
            [.. bom, .. System.Text.Encoding.UTF8.GetBytes("one  \r\ntwo\t\r\n")]);
        File.WriteAllText(In("work", "poem.md"), "Roses  \r\nViolets  \r\n\r\nEnd  \r\n");
        var (output, errors, _, _) = Run("trim list.txt\ntrim list.txt\ntrim poem.md\n");
        Assert.Equal(string.Empty, errors);
        var bytes = File.ReadAllBytes(In("work", "list.txt"));
        Assert.Equal(bom, bytes.Take(3));
        Assert.Equal("one\r\ntwo\r\n", System.Text.Encoding.UTF8.GetString([.. bytes.Skip(3)]));
        Assert.Contains(Lang.T("No blank space at line ends"), output);
        // A line break of Markdown (two spaces before a line of text) is kept
        Assert.Equal("Roses  \r\nViolets\r\n\r\nEnd\r\n", File.ReadAllText(In("work", "poem.md")));
        Assert.Contains(Lang.F("Trimmed: {0}, line breaks kept: {1} (trim! all)", 2, 1), output);
        Run("trim! poem.md\n");
        Assert.Equal("Roses\r\nViolets\r\n\r\nEnd\r\n", File.ReadAllText(In("work", "poem.md")));
    }

    [Fact]
    public void Trim_LeavesFilesItCannotChange_AndTellsWhy()
    {
        // Not UTF-8 (Windows-1252), and a directory
        File.WriteAllBytes(In("work", "old.md"), [0x63, 0x61, 0x66, 0xE9, 0x20, 0x20, 0x0A]);
        var before = File.ReadAllBytes(In("work", "old.md"));
        var (_, errors, code, session) = Run("trim old.md\ntrim Draft\ntrim plot.md\n");
        Assert.Equal(before, File.ReadAllBytes(In("work", "old.md")));
        var lines = errors.TrimEnd('\n').Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Contains("UTF-8", lines[0]);
        Assert.Equal(1, code);
        // A file that needs nothing is still the file worked on
        Assert.Equal(In("work", "plot.md"), session.LastList.Single().Path);
    }

    [Fact]
    public void Open_MakesTheFileFile_AtTheLine_AndShowsTheLinesThere()
    {
        File.WriteAllText(In("work", "long.md"), string.Join("\n", Enumerable.Range(1, 50).Select(n => "Line " + n)) + "\n");
        var (output, errors, _, session) = Run("open long.md +30\necho $file:$line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(" 30  Line 30\n", output);
        Assert.DoesNotContain(" 29  Line 29\n", output);
        Assert.Contains(In("work", "long.md") + ":30\n", output);
        Assert.Equal(In("work", "long.md"), session.WorkedFile);
        // Without a line: $line of that file, when it is $file already; a row of a list at its line
        (output, _, _, _) = Run("open long.md\nline 40\nopen long.md\n");
        Assert.Contains(" 40  Line 40\n", output);
        (output, _, _, _) = Run("find -t \"Line 45\"\nopen 1\n");
        Assert.Contains(" 45  Line 45\n", output);
        // A line given in $file is the line, and one past the end is the last line
        (output, _, _, _) = Run("open long.md\nopen long.md +30\necho $line\nopen long.md +999\necho $line\n");
        Assert.Contains("\n30\n", output);
        Assert.EndsWith("\n50\n", output);
        // A directory: gone to; a file that is not there: told, and not made
        (_, _, _, session) = Run("open Draft\n");
        Assert.Equal(In("work", "Draft"), session.Directory);
        (_, errors, _, _) = Run("open new.md\n");
        Assert.Contains(Lang.F("{0} is not there: new {0} makes it", "new.md"), errors);
        Assert.False(File.Exists(In("work", "new.md")));
    }

    [Fact]
    public void Peek_InTheWindow_GivesTheLinesWithTheirStyles_FromTheStateOfTheLinesAbove()
    {
        File.WriteAllText(In("work", "code.md"), "# Plot\n```\nx = 1\n```\n");
        var output = new StringWriter();
        List<StyledLine> shown = [];
        var session = new ShellSession(new StringReader("peek code.md 3-3\n"), output, new StringWriter(), In("work"), false)
        {
            ShowStyledLine = shown.Add
        };

        Shell.Run(session);

        // (the line inside the block of code: the line with ``` above it was read for the state)
        var line = Assert.Single(shown);
        Assert.Equal("  3  x = 1", line.Text);
        Assert.Equal(5, line.TextStart);
        Assert.NotNull(line.Styles);
        Assert.All(line.Styles, style => Assert.Equal(SyntaxStyle.CodeBlock, style));
        // What is told about the lines is a line of the output, as before
        Assert.Equal("(lines 3-3 of 4)\n", output.ToString().Replace("\r\n", "\n"));
    }

    [Fact]
    public void Peek_InTheWindow_GivesTheMarkersTheirStyles_AndTheTextStaysTheSame()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\nd\n");
        List<StyledLine> styled = [];
        var output = new StringWriter();
        // (at a terminal, with the setting markers on, as it is from the start; the tests turn it off)
        var session = new ShellSession(new StringReader("peek n.md 1-2\npeek n.md 3-4\npeek n.md 2-3\n"), output,
            new StringWriter(), In("work"), true)
        {
            ShowStyledLine = styled.Add
        };
        Shell.Markers = true;
        try
        {
            Shell.Run(session);
        }
        finally
        {
            Shell.Markers = false;
        }

        SyntaxStyle MarkerOf(string start) => styled.First(line => line.Text.StartsWith(start, StringComparison.Ordinal)).Styles![0];
        Assert.Equal(SyntaxStyle.PeekTop, MarkerOf("-> n.md"));
        Assert.Equal(SyntaxStyle.PeekEnd, MarkerOf("<- lines 3-4 of 4"));
        Assert.Equal(SyntaxStyle.PeekMore, MarkerOf("-v lines 1-2 of 4"));
        Assert.Equal(SyntaxStyle.PeekMore, MarkerOf("-^ n.md"));
        // (only the marker: the name after it is plain)
        Assert.Equal(SyntaxStyle.None, styled.First(line => line.Text.StartsWith("-> n.md", StringComparison.Ordinal)).Styles![3]);
    }

    [Fact]
    public void Peek_InTheWindow_WithSyntaxColorsOff_GivesTheLinesWithoutStyles()
    {
        File.WriteAllText(In("work", "code.md"), "# Plot\n");
        List<StyledLine> shown = [];
        var session = new ShellSession(new StringReader("peek code.md 1-1\n"), new StringWriter(), new StringWriter(), In("work"), false)
        {
            ShowStyledLine = shown.Add
        };
        Shell.SyntaxColors = false;
        try
        {
            Shell.Run(session);
        }
        finally
        {
            Shell.SyntaxColors = Shell.DefaultSyntaxColors;
        }

        Assert.Null(Assert.Single(shown).Styles);
    }

    [Fact]
    public void Peek_InTheWindow_WithTheBlankSpaceShown_GivesTheLinesNoSyntaxColors()
    {
        // (the marks take the place of the blanks: the colors of the kind of file would be beside the wrong chars)
        File.WriteAllText(In("work", "code.md"), "# Plot\n");
        List<StyledLine> shown = [];
        var session = new ShellSession(new StringReader("peek code.md 1-1\npeek -w code.md 1-1\n"), new StringWriter(), new StringWriter(),
            In("work"), false)
        {
            ShowStyledLine = shown.Add
        };
        Shell.SyntaxColors = true;
        try
        {
            Shell.Run(session);
        }
        finally
        {
            Shell.SyntaxColors = Shell.DefaultSyntaxColors;
        }

        var lines = shown.Where(line => line.Text.Contains("Plot", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, lines.Count);
        // (the color of the heading, and only the marks of the blanks have one with them shown)
        var heading = lines[0].Styles![lines[0].Text.IndexOf('#', StringComparison.Ordinal)];
        Assert.NotEqual(SyntaxStyle.None, heading);
        Assert.DoesNotContain(heading, lines[1].Styles ?? []);
    }

    // The text of the settings file (empty when it is not there)
    private static string SettingsFileText() => FileIo.ReadSettingsFile(out _) ?? string.Empty;

    [Fact]
    public void Info_TellsAboutAFile_WithItsLinesAndEncoding_OrADirectory()
    {
        var (output, errors, _, _) = Run("info plot.md\ninfo Draft\ninfo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.T("Lines:"), output);
        Assert.Contains("UTF-8", output);
        Assert.Contains(DialogText.InfoContent, output);
        Assert.Contains(In("work", "Draft"), output);
        // The lines counted as the commands count them: a last line without a line break is a line
        File.WriteAllText(In("work", "one.md"), "only line");
        File.WriteAllText(In("work", "two.md"), "a\nb\n");
        (output, _, _, _) = Run("info one.md\n");
        Assert.Matches(System.Text.RegularExpressions.Regex.Escape(Lang.T("Lines:")) + @"\s+1\n", output);
        (output, _, _, _) = Run("info two.md\n");
        Assert.Matches(System.Text.RegularExpressions.Regex.Escape(Lang.T("Lines:")) + @"\s+2\n", output);
    }

    [Fact]
    public void Set_ShowsAndChangesTheSettings_AndAValueThatCannotBe_ChangesNothing()
    {
        FileIo.SaveSettings();
        var (output, errors, _, _) = Run("set\nset peekstep 8\nset peekstep 0\nset PEEKSTEP\nset nosuch 1\n");
        Assert.Contains("peekstep", output);
        Assert.Contains("  peekstep = 8\n", output);
        Assert.Equal(8, Shell.PeekStep);
        Assert.Equal("8", FileIo.ParseSettings(SettingsFileText())["peekstep"]);
        var lines = errors.TrimEnd('\n').Split('\n');
        Assert.Equal(Lang.F("{0} cannot be {1}: it stays {2}", "peekstep", "0", "8"), lines[0]);
        Assert.Equal(Lang.F("No setting named {0} (set lists them)", "nosuch"), lines[1]);
        // Logged by name, never with the value
        Assert.Contains(EventLog.All, line => line.EndsWith(DialogText.LogShell + ": setting peekstep"));
    }

    [Fact]
    public void Clear_ClearsTheScreenOfTheTerminal_AndFromAFileDoesNothing()
    {
        var cleared = 0;
        var session = new ShellSession(new StringReader("clear\ncls\n"), new StringWriter(), new StringWriter(),
            In("work"), true)
        { ClearScreen = () => cleared++ };
        Shell.Run(session);
        Assert.Equal(2, cleared);
        // Not a terminal: no screen to clear, and nothing goes wrong
        var (output, errors, code, _) = Run("clear\n");
        Assert.Equal(string.Empty, output + errors);
        Assert.Equal(0, code);
    }

    // ---- Pages: a long output in a terminal waits for a key when the window is full

    // A shell in a terminal of this size, with these keys pressed at the pauses: what it wrote, and how many keys
    // were read
    private (string Output, int KeysRead) Paged(string script, (int Width, int Height)? size, params ConsoleKey[] keys)
    {
        var output = new StringWriter();
        var queue = new Queue<ConsoleKeyInfo>(keys.Select(key => new ConsoleKeyInfo(key == ConsoleKey.C ? '\u0003' : ' ',
            key, false, false, key == ConsoleKey.C)));
        var read = 0;
        var session = new ShellSession(new StringReader(script), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => size,
            ReadKey = () =>
            {
                read++;
                return queue.Count > 0 ? queue.Dequeue() : new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false);
            }
        };
        Shell.Run(session);
        return (output.ToString().Replace("\r\n", "\n"), read);
    }

    // The lines of the file peek shows ("12  Line 12")
    private static int PeekLines(string output) =>
        // (anywhere: in a test nothing echoes the command typed, so the first line follows the prompt, and a line after
        // a pause follows the return that wrote over it)
        System.Text.RegularExpressions.Regex.Matches(output, @"(?<!\d)\d+  Line \d+").Count;

    // ---- 0.4.1: a peek counts rows, and peeklines auto

    // Lines of words that wrap: 20 lines of 70 cells each, three rows or so in a window 30 wide
    private void WrappingFile() => File.WriteAllText(In("work", "wrap.md"),
        string.Concat(Enumerable.Range(1, 20).Select(n => "Line " + n + " " + string.Join(' ', Enumerable.Repeat("word", 14)) + "\n")));

    // The window of Beeline of a size: what it shows, line by line as they are given to it, and the session. A key read
    // at a pause fails the test: a peek that counts rows never waits for one
    private (List<StyledLine> Shown, ShellSession Session, string Output) InWindow(string script, (int Width, int Height) size)
    {
        (Shell.PeekLines, Shell.PeekEnter, Shell.Markers) = (Shell.DefaultPeekLines, true, true);
        List<StyledLine> shown = [];
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(script), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => size,
            ReadKey = () => throw new InvalidOperationException("A pause"),
            ShowStyledLine = line =>
            {
                shown.Add(line);
                output.WriteLine(line.Text);
            }
        };
        Shell.Run(session);
        return (shown, session, output.ToString().Replace("\r\n", "\n"));
    }

    private static int RowsOf(IEnumerable<StyledLine> lines, int width) =>
        lines.Where(line => line.Text.Contains("Line ", StringComparison.Ordinal)).Sum(line => line.RowCount(width, true));

    [Theory]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(30)]
    public void Peek_LinesThatWrap_NeverGoPastTheRows_AndAreNotPaged(int height)
    {
        WrappingFile();
        foreach (var command in new[] { "peek wrap.md", "peek wrap.md bottom", "peek wrap.md middle", "peek wrap.md 50%", "peek wrap.md /15" })
        {
            var (shown, session, output) = InWindow(command + "\n", (30, height));
            Assert.InRange(RowsOf(shown, 30), 1, Math.Min(15, height - 2));
            Assert.DoesNotContain("-- More", output);
            Assert.Equal(0, session.Failures);
        }
    }

    [Fact]
    public void Peek_LinesThatWrap_FillTheRows_TheLastCut_AndPeekHasItWhole()
    {
        WrappingFile();
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Repeat("word ", 400)) + "\nEnd\n");

        var (shown, _, _) = InWindow("peek wrap.md\n", (30, 30));
        Assert.Equal(15, RowsOf(shown, 30));
        InWindow("peek long.md\n", (30, 30));

        Assert.StartsWith(string.Concat(Enumerable.Repeat("word ", 400)), ShellRegisters.Peek);
        (shown, _, _) = InWindow("peek long.md\n", (30, 30));
        Assert.Contains(shown, line => line.Text.EndsWith('…') && line.RowCount(30, true) == 15);
    }

    [Fact]
    public void Peek_AtTheBottom_ShowsTheLastLineWhole_AndEnterTellsTheEnd()
    {
        WrappingFile();

        var (shown, _, output) = InWindow("peek wrap.md bottom\n\n", (30, 30));

        Assert.StartsWith("  20  Line 20 ", shown.Last(line => line.Text.Contains("Line ", StringComparison.Ordinal)).Text);
        Assert.DoesNotContain(shown, line => line.Text.EndsWith('…'));
        Assert.Contains(Lang.F("The end of {0}", "wrap.md"), output);
    }

    [Fact]
    public void Peek_MovedOnLineByLine_ReachesTheEnd_AndEnterSkipsNoLine()
    {
        WrappingFile();
        foreach (var step in new[] { "+", "" })
        {
            var (shown, _, output) = InWindow("peek wrap.md\n" + string.Concat(Enumerable.Repeat(step + "\n", 30)), (30, 12));
            var whole = shown.Where(line => line.Text.Contains("Line ", StringComparison.Ordinal) && !line.Text.EndsWith('…'))
                .Select(line => line.Text.Trim().Split(' ')[0]).Distinct().ToList();
            Assert.Equal(Enumerable.Range(1, 20).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)), whole);
            if (step.Length == 0) Assert.Contains(Lang.F("The end of {0}", "wrap.md"), output);
        }
    }

    [Fact]
    public void Peek_Again_StaysWhereItIs_AlsoNearTheEnd()
    {
        WrappingFile();

        var (shown, _, _) = InWindow("peek wrap.md bottom\npeek -\n.\n", (30, 30));

        // (the marker above each of the three windows)
        var texts = shown.Select(line => line.Text).ToList();
        var starts = Enumerable.Range(0, texts.Count).Where(i => texts[i].StartsWith(ShellSession.AboveMarker, StringComparison.Ordinal)).ToList();
        Assert.Equal(3, starts.Count);
        Assert.Equal(texts[starts[1]..starts[2]], texts[starts[2]..]);
        Assert.NotEqual(texts[starts[0]..starts[1]], texts[starts[2]..]);
    }

    [Fact]
    public void Peek_ALineFound_IsShownWhole_WhenTheLinesAboveItWrap()
    {
        WrappingFile();

        var (shown, _, _) = InWindow("peek wrap.md /15\n", (30, 12));

        Assert.Contains(shown, line => line.Text.StartsWith("> 15  Line 15 ", StringComparison.Ordinal) && !line.Text.EndsWith('…'));
    }

    [Fact]
    public void Peek_LinesGiven_AreShownWhole_AndAgainAsManyAsTheWindowHasRoomFor()
    {
        WrappingFile();

        // (6 lines, 18 rows or so: more than peeklines, and room for them, so they are all shown again)
        var (shown, _, _) = InWindow("peek wrap.md 3-8\n.\n", (30, 60));

        Assert.Equal(12, shown.Count(line => line.Text.Contains("Line ", StringComparison.Ordinal)));
        Assert.DoesNotContain(shown, line => line.Text.EndsWith('…'));
    }

    [Fact]
    public void Peek_InAScript_IsAsManyLinesInAnyWindow()
    {
        WrappingFile();
        File.WriteAllText(In("work", "script.txt"), "peek wrap.md\n");
        Shell.PeekLinesAuto = true;
        Shell.Paging = false;
        try
        {
            InWindow("run script.txt\n", (30, 8));

            Assert.Equal(15, ShellRegisters.Peek!.Split('\n').Length);
        }
        finally
        {
            Shell.PeekLinesAuto = false;
            Shell.Paging = true;
        }
    }

    [Fact]
    public void Peek_Save_KeepsTheLinesShown()
    {
        WrappingFile();

        InWindow("peek wrap.md\npeek save opening\n", (30, 30));

        var window = PeekMarks.Saved.Single(saved => saved.Name == "opening").Window;
        Assert.Equal(1, window.First);
        Assert.InRange(window.Count, 2, 8);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(40)]
    public void PeekLinesAuto_FillsTheWindow_AndFollowsTheSize(int height)
    {
        LongFile();
        Shell.PeekLinesAuto = true;
        try
        {
            var (shown, _, output) = InWindow("peek long.md\n", (80, height));
            var count = RowsOf(shown, 80);
            // (the command, the two markers when they are shown, and the row kept for the pause)
            Assert.InRange(count, height - 5, height - 2);
            Assert.DoesNotContain("-- More", output);
            // A shorter file in full, and "+100" too has the height of the window
            File.WriteAllText(In("work", "short.md"), "Line 1\nLine 2\n");
            Assert.Equal(2, RowsOf(InWindow("peek short.md\n", (80, height)).Shown, 80));
            Assert.Equal(count, RowsOf(InWindow("peek long.md +5\n", (80, height)).Shown, 80));
        }
        finally
        {
            Shell.PeekLinesAuto = false;
        }
    }

    [Fact]
    public void PeekLinesAuto_FollowsAWindowMadeLarger_ForTheSamePeek()
    {
        LongFile();
        Shell.PeekLinesAuto = true;
        var height = 12;
        List<string> shown = [];
        var session = new ShellSession(new StringReader("peek long.md\n.\n"), new StringWriter(), new StringWriter(), In("work"), true)
        {
            WindowSize = () => (80, height),
            ReadKey = () => throw new InvalidOperationException("A pause"),
            ShowStyledLine = line =>
            {
                shown.Add(line.Text);
                if (line.Text.Contains("Line 7", StringComparison.Ordinal)) height = 40;
            }
        };
        try
        {
            Shell.Run(session);

            Assert.Contains(shown, line => line.EndsWith("Line 30", StringComparison.Ordinal));
        }
        finally
        {
            Shell.PeekLinesAuto = false;
        }
    }

    [Fact]
    public void PeekLinesAuto_AWindowKeptForTheNextShell_FollowsTheSize_AndLinesGivenStay()
    {
        LongFile();
        Shell.PeekLinesAuto = true;
        InWindow("peek long.md +5\n", (80, 12));
        var (shown, _, _) = InWindow(".\n", (80, 40));
        Assert.Contains(shown, line => line.Text.EndsWith("Line 5", StringComparison.Ordinal));
        Assert.Contains(shown, line => line.Text.EndsWith("Line 30", StringComparison.Ordinal));

        InWindow("peek long.md 17-22\n", (80, 40));
        (shown, _, _) = InWindow(".\n", (80, 40));
        Assert.Equal(6, RowsOf(shown, 80));

        // (and with a number again, the window kept is as high as that)
        InWindow("peek long.md\n", (80, 40));
        Shell.PeekLinesAuto = false;
        Assert.Equal(15, RowsOf(InWindow(".\n", (80, 40)).Shown, 80));
    }

    [Fact]
    public void PeekLines_TakesAuto_AndANumberAgain()
    {
        FileIo.SaveSettings();
        try
        {
            var (output, errors, _, _) = Run("set peeklines auto\nhelp peek\nset peeklines 20\n");

            Assert.Equal(string.Empty, errors);
            Assert.Contains("peeklines = auto", output);
            Assert.Contains("as many as fit", output);
            Assert.Equal((false, 20), (Shell.PeekLinesAuto, Shell.PeekLines));
        }
        finally
        {
            Shell.PeekLinesAuto = false;
            Shell.PeekLines = Shell.DefaultPeekLines;
            FileIo.SaveSettings();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CutTo_NeverTakesMoreRows_AndSplitsNoCharacter(bool wrap)
    {
        foreach (var text in new[] { "one two three four five six seven", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "日本語の文字がここに並んでいます", "👩‍🚀 👩‍🚀 👩‍🚀 👩‍🚀 👩‍🚀 👩‍🚀" })
        {
            for (var width = 8; width < 20; width++)
            {
                for (var rows = 1; rows < 4; rows++)
                {
                    var line = new StyledLine("  1  " + text, 5, new SyntaxStyle[text.Length]);
                    var cut = line.CutTo(rows, width, wrap);
                    Assert.InRange(cut.RowCount(width, wrap), 1, rows);
                    Assert.Equal(cut.Text.Length - 5, cut.Styles!.Length);
                    if (cut != line) Assert.StartsWith(cut.Text[..^1], line.Text, StringComparison.Ordinal);
                }
            }
        }
    }

    private void LongFile() =>
        File.WriteAllText(In("work", "long.md"), string.Join("\n", Enumerable.Range(1, 60).Select(n => "Line " + n)));

    [Fact]
    public void ALongOutput_ComesInPages_AndQStopsIt()
    {
        LongFile();
        // A window of 10 rows: 9 for the output (the last for the pause), the first of them the command typed
        var (output, read) = Paged("peek long.md 1-60\n", (80, 10), ConsoleKey.Enter, ConsoleKey.Q);
        Assert.Equal(2, read);
        Assert.Equal(8 + 9, PeekLines(output));
        Assert.Equal(2, output.Split(Lang.T("-- More: Enter or Space next page, q stop --")).Length - 1);
        // The next command is shown whole again from its first page
        var (again, _) = Paged("peek long.md 1-60\npeek long.md 1-5\n", (80, 10), ConsoleKey.Q);
        Assert.Equal(8 + 5, PeekLines(again));
    }

    [Fact]
    public void Space_GoesOn_AndCtrlC_StopsAsQ()
    {
        LongFile();
        var (output, _) = Paged("peek long.md 1-30\n", (80, 10), ConsoleKey.Spacebar, ConsoleKey.Spacebar,
            ConsoleKey.Spacebar);
        Assert.Equal(30, PeekLines(output));
        var (stopped, read) = Paged("peek long.md 1-30\n", (80, 10), ConsoleKey.C);
        Assert.Equal(1, read);
        Assert.Equal(8, PeekLines(stopped));
    }

    [Fact]
    public void ALineWiderThanTheWindow_TakesMoreRows()
    {
        // 25 columns in a window of 10: three rows each
        File.WriteAllText(In("work", "wide.md"), string.Join("\n", Enumerable.Range(1, 9).Select(n => "Line " + n + new string('x', 17))));
        var (output, _) = Paged("peek wide.md 1-9\n", (10, 10), ConsoleKey.Q);
        // (8 rows after the command: two lines of three rows)
        Assert.Equal(2, PeekLines(output));
    }

    [Fact]
    public void NothingIsPaged_WithoutAWindowSize_WithPagingOff_OrFromAFile()
    {
        LongFile();
        // A terminal that does not tell its size (or tells 0 rows)
        Assert.Equal((60, 0), (PeekLines(Paged("peek long.md 1-60\n", null).Output), Paged("peek long.md 1-60\n", null).KeysRead));
        Assert.Equal(0, Paged("peek long.md 1-60\n", (80, 0)).KeysRead);
        // Paging turned off (setting "paging")
        Shell.Paging = false;
        var (off, read) = Paged("peek long.md 1-60\n", (80, 10));
        Assert.Equal(60, PeekLines(off));
        Assert.Equal(0, read);
        Shell.Paging = true;
        // Not a terminal: the whole output, no key read (as for a pipe: beeline --run "ls" | less)
        var keys = 0;
        var output = new StringWriter();
        Shell.Run(new ShellSession(new StringReader("peek long.md 1-60\n"), output, new StringWriter(), In("work"), false)
        {
            WindowSize = () => (80, 10),
            ReadKey = () =>
            {
                keys++;
                return new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false);
            }
        });
        Assert.Equal(60, PeekLines(output.ToString()));
        Assert.Equal(0, keys);
    }

    [Fact]
    public void Paging_IsASettingOfTheSettingsFile()
    {
        FileIo.SaveSettings();
        Assert.Equal("true", FileIo.ParseSettings(SettingsFileText())["paging"]);
        Run("set paging false\n");
        Assert.False(Shell.Paging);
        Assert.Equal("false", FileIo.ParseSettings(SettingsFileText())["paging"]);
    }

    [Fact]
    public void Cd_OnAFile_GoesToItsDirectory_AndTheFileIsTheLastList()
    {
        File.WriteAllText(In("work", "Draft", "storm.md"), "Calm\nThe storm came\n");
        FileHistory.Add(In("work", "Draft", "storm.md"), DateTime.UtcNow);
        FileHistory.Save();
        // A row of the history (from another directory), and then "open 1" is the file
        var (output, errors, _, session) = Run("cd ..\nhist\ncd 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "Draft"), session.Directory);
        Assert.Contains(Lang.F("In {0} (the directory of {1})", In("work", "Draft"), "storm.md"), output);
        Assert.Equal(In("work", "Draft", "storm.md"), session.LastList.Single().Path);
        // A path of a file; and a file found by its text keeps its line for "open 1"
        var (_, _, _, byPath) = Run("cd Draft/storm.md\n");
        Assert.Equal(In("work", "Draft"), byPath.Directory);
        var (_, _, _, found) = Run("find -t storm\ncd 1\n");
        Assert.Equal(In("work", "Draft"), found.Directory);
        Assert.Equal((2, 1), found.LastList.Single().At);
    }

    [Fact]
    public void Peek_FromALine_ShowsAsManyLinesAsGiven_AndOpenGoesThere()
    {
        File.WriteAllText(In("work", "long.md"), string.Join("\n", Enumerable.Range(1, 50).Select(n => "Line " + n)));
        var (output, errors, _, session) = Run("peek long.md +45\n");
        Assert.Equal(string.Empty, errors);
        // 20 lines from line 45: as many as there are
        Assert.Contains("  45  Line 45\n", output);
        Assert.Contains("  50  Line 50\n", output);
        Assert.Equal((45, 1), session.LastList.Single().At);
        var (some, _, _, _) = Run("peek long.md +10 3\n");
        Assert.Contains("  10  Line 10\n  11  Line 11\n  12  Line 12\n" + Lang.F("(lines {0}-{1} of {2})", 10, 12, 50), some);
        // A start past the end: how many lines the file has
        var (past, _, _, _) = Run("peek long.md +60\n");
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "long.md"), 50), past);
        // From the first line, the place of the file is as it was (open goes where it was left)
        var (_, _, _, top) = Run("peek long.md\n");
        Assert.Null(top.LastList.Single().At);
    }

    [Theory]
    [InlineData("+0")]
    [InlineData("+10 0")]
    [InlineData("+10 x")]
    [InlineData("40 10")]
    [InlineData("+++")]
    [InlineData("-5")]
    public void Peek_TellsLinesItCannotShow(string lines)
    {
        File.WriteAllText(In("work", "long.md"), "a\nb\n");
        var (_, errors, _, _) = Run("peek long.md " + lines + "\n");
        Assert.NotEqual(string.Empty, errors);
    }

    [Fact]
    public void LinesOf_ReadsTheFormsOfPeek()
    {
        Assert.True(ShellSession.LinesOf("40", null, out var first, out var last));
        Assert.Equal((1, 40), (first, last));
        Assert.True(ShellSession.LinesOf("100-120", null, out first, out last));
        Assert.Equal((100, 120), (first, last));
        Assert.True(ShellSession.LinesOf("+100", null, out first, out last));
        Assert.Equal((100, 119), (first, last));
        Assert.True(ShellSession.LinesOf("+100", "30", out first, out last));
        Assert.Equal((100, 129), (first, last));
        // Very large: not past the largest line number
        Assert.True(ShellSession.LinesOf("+2000000000", "2000000000", out _, out last));
        Assert.Equal(int.MaxValue, last);
    }

    [Theory]
    [InlineData("a\nb\n", 1, "new\na\nb\n", 1)]
    [InlineData("a\nb\n", int.MaxValue, "a\nb\nnew\n", 3)]
    [InlineData("a\nb\n", 2, "a\nnew\nb\n", 2)]
    [InlineData("a\nb\n", 3, "a\nb\nnew\n", 3)]
    [InlineData("a\nb\n", 99, "a\nb\nnew\n", 3)]
    // Without a line break at the end: none after a line put in at the end
    [InlineData("a\nb", int.MaxValue, "a\nb\nnew", 3)]
    [InlineData("a\nb", 1, "new\na\nb", 1)]
    [InlineData("", int.MaxValue, "new\n", 1)]
    [InlineData("", 5, "new\n", 1)]
    public void WithLinesAt_PutsTheLineInItsPlace(string text, int at, string expected, int line)
    {
        Assert.Equal((expected, line), ShellSession.WithLinesAt(text, ShellSession.LinesPutIn("new"), at - 1));
    }

    [Fact]
    public void Insert_PutsALineInAFile_KeepingItsLineEndings_AndOpenGoesThere()
    {
        File.WriteAllText(In("work", "list.md"), "One\r\nTwo\r\n");
        var (output, errors, _, session) = Run(
            "insert list.md top Zero\ninsert list.md bottom   Three, with \"quotes\"\ninsert list.md +3 Two and a half\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Zero\r\nOne\r\nTwo and a half\r\nTwo\r\n  Three, with \"quotes\"\r\n",
            File.ReadAllText(In("work", "list.md")));
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "list.md"), 3), output);
        Assert.Equal((3, 1), session.LastList.Single().At);
        // A file named with blanks, in quotes
        File.WriteAllText(In("work", "my notes.md"), "x\n");
        Run("insert \"my notes.md\" bottom y\n");
        Assert.Equal("x\ny\n", File.ReadAllText(In("work", "my notes.md")));
    }

    [Fact]
    public void Insert_TellsWhatItCannotDo()
    {
        File.WriteAllBytes(In("work", "old.md"), [0x63, 0x61, 0x66, 0xE9, 0x0A]);
        File.WriteAllText(Path.Combine(_data, FileIo.SettingsFileName), "x\n");
        var (_, errors, code, _) = Run("insert plot.md\ninsert plot.md middle x\ninsert plot.md +0 x\ninsert old.md top x\n" +
                                       "insert missing.md top x\ninsert Draft top x\ninsert \"" +
                                       Path.Combine(_data, FileIo.SettingsFileName) + "\" top x\n");
        Assert.Equal(7, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal("Plot\n", File.ReadAllText(In("work", "plot.md")));
        Assert.Equal("x\n", File.ReadAllText(Path.Combine(_data, FileIo.SettingsFileName)));
        Assert.Equal(1, code);
    }

    [Fact]
    public void Insert_NeverLogsTheText()
    {
        Run("insert plot.md bottom secret words\n");
        Assert.DoesNotContain(EventLog.All, line => line.Contains("secret words"));
        Assert.Contains(EventLog.All, line => line.Contains("Insert: " + In("work", "plot.md") + ":2"));
    }

    // ---- The start directory (startdir), and home and data

    [Fact]
    public void StartIn_IsTheDirectorySet_OrTheLastOne_OrHere_AndAGoneOneIsTold()
    {
        var here = In("work");
        // Nothing set: here
        Shell.StartSetting = string.Empty;
        Assert.Equal(here, Shell.StartIn(here, out var note));
        Assert.Null(note);
        // A path
        Shell.StartSetting = In("work", "Draft");
        Assert.Equal(In("work", "Draft"), Shell.StartIn(here, out note));
        Assert.Null(note);
        // "~": the home directory
        Shell.StartSetting = "~";
        Assert.Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            Path.GetFullPath(Shell.StartIn(here, out _)));
        // Gone: here, and told
        Shell.StartSetting = In("work", "gone");
        Assert.Equal(here, Shell.StartIn(here, out note));
        Assert.Equal(Lang.F("The start directory {0} is not there: Beeline starts here", In("work", "gone")), note);
        // "last": the one the shell was left in (nothing yet: here)
        Shell.StartSetting = "LAST";
        Shell.LastDirectory = string.Empty;
        Assert.Equal(here, Shell.StartIn(here, out note));
        Assert.Null(note);
        Shell.LastDirectory = In("work", "notes");
        Assert.Equal(In("work", "notes"), Shell.StartIn(here, out _));
    }

    [Fact]
    public void Review_TheBuffer_IsNeverKeptAsTheLastFile_SoStartBufferOffStartsAtTheFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        try
        {
            Shell.StartSetting = string.Empty;
            Shell.StartBuffer = true;
            Shell.RememberLast(In("work"), In("work", "n.md"), 1);
            // (the start buffer is $file, and left at once: n.md is still the last file)
            var (_, _, _, session) = Run("exit\n", terminal: true);
            Assert.True(Buffers.IsBufferPath(session.WorkedFile));
            Shell.RememberLast(session.Directory, session.WorkedFile, session.WorkedLine);
            Assert.Equal(In("work", "n.md"), Shell.LastFile);
            Assert.Equal(In("work", "n.md"), FileIo.ParseSettings(SettingsFileText())["lastfile"]);
            // (startbuffer off: the next start has n.md as $file)
            Shell.StartBuffer = false;
            Assert.Equal(In("work", "n.md"), Run("exit\n", terminal: true).Session.WorkedFile);
            // (work in the buffer of a file is work on that file: it is kept, without a line)
            File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
            (_, _, _, session) = Run("buffer a.md\n");
            Shell.RememberLast(session.Directory, session.WorkedFile, session.WorkedLine);
            Assert.Equal((In("work", "a.md"), null), (Shell.LastFile, Shell.LastLine));
        }
        finally
        {
            Shell.StartBuffer = false;
            (Shell.LastFile, Shell.LastLine, Shell.StartSetting) = (string.Empty, null, string.Empty);
        }
    }

    [Fact]
    public void Review_AProgramStoppedBeforeInput_SkipsTheLinesOfTextInAScript()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        // (buffer new is refused with changes not written: the lines after * are text, never commands)
        var (_, errors, _, _) = Run("buffer new\ninsert $buffer bottom x\n*\ndelete n.md\npwd\n.\n");

        Assert.Contains(Lang.F("The program stopped at {0}: {1} not run", "buffer new", "input"), errors);
        Assert.Contains(Lang.T("The lines of text after it are skipped, up to the line with only ."), errors);
        Assert.True(File.Exists(In("work", "n.md")));
        Assert.DoesNotContain(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        // (a command refused before the program stopped: its lines are skipped too, and the next command runs)
        Directory.CreateDirectory(In("work", "notes"));
        var (_, _, _, stayed) = Run("a5p1\ncd notes\n.\npwd\n");
        Assert.Equal(In("work"), stayed.Directory);
        // (two commands not run that read lines: two blocks of lines skipped)
        Directory.CreateDirectory(In("work", "Draft"));
        (_, _, _, stayed) = Run("peek n.md\no9a1a2\ncd Draft\n.\ncd notes\n.\npwd\n");
        Assert.Equal(In("work"), stayed.Directory);
        // (the command that stopped was refused before its lines, and one not run reads lines too: two blocks)
        (_, _, _, stayed) = Run("a5a6\ncd Draft\n.\ncd notes\n.\npwd\n");
        Assert.Equal(In("work"), stayed.Directory);
        // (a word that starts with * is no program: told as an unknown command alone)
        var (_, unknown, _, _) = Run("*.md\n");
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "*.md"), unknown);
        Assert.DoesNotContain("Read as a short program", unknown);
    }

    [Fact]
    public void File_IsKeptWhenTheShellIsLeft_AndIsFileAgainInTheNextShellAtATerminal()
    {
        try
        {
            Shell.StartSetting = string.Empty;
            File.WriteAllText(In("work", "kept.md"), "x\n");
            var (_, _, _, session) = Run("peek kept.md\n", terminal: true);
            Shell.RememberLast(session.Directory, session.WorkedFile);
            Assert.Equal(In("work", "kept.md"), Shell.LastFile);
            Assert.Equal(In("work", "kept.md"), FileIo.ParseSettings(SettingsFileText())["lastfile"]);
            // (startdir is not "last": the directory is not kept)
            Assert.Equal(string.Empty, FileIo.ParseSettings(SettingsFileText())["lastdir"]);
            // The next shell at a terminal has it as $file; commands from a file do not
            var (_, errors, _, _) = Run("insert $file bottom more\n", terminal: true);
            Assert.Equal(string.Empty, errors);
            Assert.Equal("x\nmore\n", Text("kept.md"));
            (_, errors, _, _) = Run("insert $file bottom again\n");
            Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
            // A file that is gone is not $file
            File.Delete(In("work", "kept.md"));
            (_, errors, _, _) = Run("peek $file\n", terminal: true);
            Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        }
        finally
        {
            Shell.LastFile = string.Empty;
        }
    }

    [Fact]
    public void Last_KeepsTheDirectoryTheShellIsLeftIn_InTheSettings()
    {
        Shell.StartSetting = "last";
        Shell.RememberLast(In("work", "Draft"));
        Assert.Equal(In("work", "Draft"), Shell.LastDirectory);
        Assert.Equal(In("work", "Draft"), FileIo.ParseSettings(SettingsFileText())["lastdir"]);
        Assert.Equal("last", FileIo.ParseSettings(SettingsFileText())["startdir"]);
        // Not "last": nothing is kept
        Shell.StartSetting = In("work");
        Shell.RememberLast(In("work", "notes"));
        Assert.Equal(In("work", "Draft"), Shell.LastDirectory);
    }

    [Fact]
    public void Set_KnowsTheSettingsOfThisVersion_InAFileOfAnEarlierOne()
    {
        // A settings file without startdir (written before it was there)
        var text = string.Join("\n", FileIo.SettingsText().Split('\n').Where(line => !line.StartsWith("startdir=")));
        FileIo.WriteSettingsFile(text);
        Assert.False(FileIo.ParseSettings(SettingsFileText()).ContainsKey("startdir"));
        var (output, errors, _, _) = Run("set startdir last\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("startdir = last", output);
        Assert.Equal("last", FileIo.ParseSettings(SettingsFileText())["startdir"]);
    }

    [Fact]
    public void ShellDir_IsSetWithSet_AndReadBack()
    {
        FileIo.SaveSettings();
        Run("set startdir ~\n");
        Assert.Equal("~", Shell.StartSetting);
        Run("set startdir last\n");
        Assert.Equal("last", Shell.StartSetting);
    }

    [Fact]
    public void Set_APathSetting_IsTakenFromHere_AndRefusedWhenNotThere()
    {
        FileIo.SaveSettings();
        Directory.CreateDirectory(In("work", "notes"));
        File.WriteAllText(In("work", "notes", "plan.md"), "plan\n");
        // "." and a path from here: the full path, as $pwd gives it
        var (_, errors, _, _) = Run("set startdir .\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work"), Shell.StartSetting);
        Run("set startdir notes\nset lastdir notes\nset lastfile notes/plan.md\n");
        Assert.Equal(In("work", "notes"), Shell.StartSetting);
        Assert.Equal(In("work", "notes"), Shell.LastDirectory);
        Assert.Equal(In("work", "notes", "plan.md"), Shell.LastFile);
        // Not there (or a file for a directory, a directory for a file): refused, the setting stays
        (_, errors, _, _) = Run("set startdir gone\nset startdir notes/plan.md\nset lastdir gone\nset lastfile notes\n");
        Assert.Contains(Lang.F("{0} cannot be {1}: no directory there (it stays {2})", "startdir", "gone", In("work", "notes")), errors);
        Assert.Contains(Lang.F("{0} cannot be {1}: no directory there (it stays {2})", "startdir", "notes/plan.md", In("work", "notes")), errors);
        Assert.Contains(Lang.F("{0} cannot be {1}: no directory there (it stays {2})", "lastdir", "gone", In("work", "notes")), errors);
        Assert.Contains(Lang.F("{0} cannot be {1}: no file there (it stays {2})", "lastfile", "notes", In("work", "notes", "plan.md")), errors);
        Assert.Equal(In("work", "notes"), Shell.StartSetting);
        Assert.Equal(In("work", "notes", "plan.md"), Shell.LastFile);
        // Empty, last and ~ stay as typed
        (_, errors, _, _) = Run("set startdir LAST\nset lastfile \"\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("LAST", Shell.StartSetting);
        Assert.Equal(string.Empty, Shell.LastFile);
        // Blanks only: empty, as ""; an empty value is named in the message
        Run("set startdir \"  \"\n");
        Assert.Equal(string.Empty, Shell.StartSetting);
        (_, errors, _, _) = Run("set lastdir \"\"\nset lastdir gone\n");
        Assert.Contains(Lang.F("{0} cannot be {1}: no directory there (it stays {2})", "lastdir", "gone", Lang.T("(empty)")), errors);
    }

    [UnixFact]
    public void Set_LastFile_RefusesALinkToAFileThatIsGone()
    {
        FileIo.SaveSettings();
        File.CreateSymbolicLink(In("work", "link.md"), In("work", "gone.md"));
        var (_, errors, _, _) = Run("set lastfile link.md\n");
        Assert.Contains(Lang.F("{0} cannot be {1}: no file there (it stays {2})", "lastfile", "link.md", Lang.T("(empty)")), errors);
        Assert.Equal(string.Empty, Shell.LastFile);
    }

    [Fact]
    public void HomeAndData_GoToTheHomeAndTheDataDirectory_AndAFolderNamedSoIsStillACd()
    {
        Directory.CreateDirectory(In("work", "data"));
        Directory.CreateDirectory(In("work", "home"));
        var (_, errors, _, session) = Run("data\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(Path.GetFullPath(_data), Path.GetFullPath(session.Directory));
        var (_, _, _, home) = Run("home\n");
        Assert.Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            Path.GetFullPath(home.Directory));
        // "cd data" and "cd home": the folders of those names
        var (_, _, _, folder) = Run("cd data\n");
        Assert.Equal(In("work", "data"), folder.Directory);
        var (_, _, _, other) = Run("cd home\n");
        Assert.Equal(In("work", "home"), other.Directory);
    }

    [UnixFact]
    public void OnLinuxAndMacOS_TheStartDirectoryTakesTildeAndSlash()
    {
        Shell.StartSetting = "~/";
        Assert.Equal(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            Path.GetFullPath(Shell.StartIn(In("work"), out var note)));
        Assert.Null(note);
        // A path of Windows: not there, told, and here
        Shell.StartSetting = @"C:\Users\nobody\projects";
        Assert.Equal(In("work"), Shell.StartIn(In("work"), out note));
        Assert.NotNull(note);
    }

    [Fact]
    public void Reset_PutsTheSettingsBack_OnlyWhenTheAnswerIsYes()
    {
        FileIo.SaveSettings();
        Run("set peekstep 8\nset startdir last\n");
        Assert.Equal(8, Shell.PeekStep);
        // From a file: not asked, and nothing is reset
        var (kept, _, _, _) = Run("reset\n");
        Assert.Contains(Lang.T("Settings unchanged"), kept);
        Assert.Equal(8, Shell.PeekStep);
        // A word after it is refused, not taken as all the settings (nothing asked)
        var (_, refused, _, _) = Run("reset peekstep\ny\n", terminal: true);
        Assert.Contains(Lang.T("reset takes nothing after it: it puts back all the settings (set name value changes one)"), refused);
        Assert.Equal(8, Shell.PeekStep);
        // In a terminal: No is selected (Enter alone), and "n"
        Run("reset\n\nreset\nn\n", terminal: true);
        Assert.Equal(8, Shell.PeekStep);
        // Yes: all the settings back, and saved
        var (output, errors, _, _) = Run("reset\ny\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.T("Settings reset to the defaults"), output);
        Assert.Equal(Shell.DefaultPeekStep, Shell.PeekStep);
        Assert.Equal(string.Empty, Shell.StartSetting);
        Assert.Equal("1", FileIo.ParseSettings(SettingsFileText())["peekstep"]);
        // With --yes, from a file
        Run("set peekstep 2\n");
        Run("reset\n", yes: true);
        Assert.Equal(Shell.DefaultPeekStep, Shell.PeekStep);
    }

    [Fact]
    public void Reset_KeepsTheLists()
    {
        FileIo.SaveSettings();
        DirectoryHotlist.Add(In("work", "Draft"));
        DirectoryHotlist.Save();
        Run("reset\n", yes: true);
        DirectoryHotlist.Load();
        Assert.Single(DirectoryHotlist.Items);
    }

    // ---- change: lines changed into a text, or deleted

    [Theory]
    [InlineData("a\nb\nc\nd\n", 2, 2, "x", "a\nx\nc\nd\n", 2)]
    [InlineData("a\nb\nc\nd\n", 2, 3, "x", "a\nx\nd\n", 2)]
    [InlineData("a\nb\nc\nd\n", 2, 3, null, "a\nd\n", 2)]
    [InlineData("a\nb\nc\nd\n", 3, 4, null, "a\nb\n", 2)]
    [InlineData("a\nb\nc\nd", 4, 4, "x", "a\nb\nc\nx", 4)]
    [InlineData("a\nb\n", 1, 2, null, "", 1)]
    public void WithLinesChanged_ChangesOrTakesOutTheLines(string text, int first, int last, string? line,
        string expected, int at)
    {
        Assert.Equal((expected, at), ShellSession.WithLinesChanged(text, first, last, line));
    }

    [Theory]
    [InlineData("+12", true, 12, 12)]
    [InlineData("12-15", true, 12, 15)]
    [InlineData("+12-15", true, 12, 15)]
    [InlineData("12", true, 12, 12)]
    [InlineData("15-12", false, 0, 0)]
    [InlineData("+0", false, 0, 0)]
    [InlineData("top", false, 0, 0)]
    public void LinesToChange_ReadsOneLineOrARange(string text, bool ok, int first, int last)
    {
        Assert.Equal(ok, ShellSession.LinesToChange(text, out var from, out var to));
        if (ok) Assert.Equal((first, last), (from, to));
    }

    [Fact]
    public void Change_ChangesLinesIntoAText_KeepingTheLineEndings_AndOpenGoesThere()
    {
        File.WriteAllText(In("work", "list.md"), "One\r\nTwo\r\nThree\r\nFour\r\n");
        var (output, errors, _, session) = Run("change list.md +1 Zero\nchange list.md 2-3 Two and three\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Zero\r\nTwo and three\r\nFour\r\n", File.ReadAllText(In("work", "list.md")));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} changed", In("work", "list.md"), 2, 3), output);
        Assert.Equal((2, 1), session.LastList.Single().At);
        // A range past the end stops at the last line
        Run("change list.md 3-99 End\n");
        Assert.Equal("Zero\r\nTwo and three\r\nEnd\r\n", File.ReadAllText(In("work", "list.md")));
    }

    [Fact]
    public void Change_WithoutAText_DeletesTheLines_OnlyWhenTheAnswerIsYes()
    {
        File.WriteAllText(In("work", "list.md"), "One\nTwo\nThree\nFour\n");
        // From a file: shown, not asked, and nothing is deleted
        var (shown, _, _, _) = Run("change list.md 2-3\n");
        Assert.Contains("  2  Two\n  3  Three\n", shown);
        Assert.Contains(Lang.T("Nothing was deleted"), shown);
        Assert.Equal("One\nTwo\nThree\nFour\n", File.ReadAllText(In("work", "list.md")));
        // In a terminal: Enter alone is no, y is yes
        Run("change list.md 2-3\n\n", terminal: true);
        Assert.Equal("One\nTwo\nThree\nFour\n", File.ReadAllText(In("work", "list.md")));
        var (output, _, _, _) = Run("change list.md 2-3\ny\n", terminal: true);
        Assert.Equal("One\nFour\n", File.ReadAllText(In("work", "list.md")));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} deleted", In("work", "list.md"), 2, 3), output);
        // With --yes, from a file
        Run("change list.md +1\n", yes: true);
        Assert.Equal("Four\n", File.ReadAllText(In("work", "list.md")));
    }

    [Fact]
    public void Change_TellsWhatItCannotDo_AndNeverLogsTheText()
    {
        File.WriteAllText(In("work", "list.md"), "One\nTwo\n");
        var (_, errors, code, _) = Run("change list.md\nchange list.md middle x\nchange list.md 5 x\nchange Draft +1 x\n" +
                                       "change missing.md +1 x\nchange list.md +1 secret words\n");
        Assert.Equal(5, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "list.md"), 2), errors);
        Assert.Equal(1, code);
        Assert.DoesNotContain(EventLog.All, line => line.Contains("secret words"));
        Assert.Contains(EventLog.All, line => line.Contains("Change lines: " + In("work", "list.md") + ":1-1"));
    }

    // ---- Tab, Up and the keys of the line (setting "completion")

    private ShellCompletion Completion() => new(() => In("work"), typed => Path.GetFullPath(typed, In("work")));

    // Tab pressed a number of times on a line (false: Shift+Tab)
    private static string Tab(ShellCompletion completion, string text, params bool[] keys)
    {
        foreach (var forward in keys.Length == 0 ? [true] : keys) text = completion.Next(text, forward);
        return text;
    }

    [Fact]
    public void Tab_CompletesTheNamesOfTheCommands_AndGoesThroughThem()
    {
        var completion = Completion();
        Assert.Equal("forget", Tab(completion, "fo"));
        var names = Commands.Names().Where(name => name.StartsWith('c')).ToList();
        Assert.Equal(names[0], Tab(completion, "c"));
        Assert.Equal(names[1], Tab(completion, "c", true, true));
        // After the last: what was typed; Shift+Tab goes back
        Assert.Equal("c", Tab(completion, "c", [.. Enumerable.Repeat(true, names.Count + 1)]));
        Assert.Equal(names[^1], Tab(completion, "c", false));
        Assert.Equal("xyz", Tab(completion, "xyz"));
    }

    [Fact]
    public void Tab_AfterSetAndAName_CompletesTheValuesOfTheSetting()
    {
        var completion = Completion();
        FileIo.SaveSettings();

        Assert.Equal("set editmode vim", Tab(completion, "set editmode "));
        Assert.Equal("set editmode plain", Tab(completion, "set editmode ", true, true));
        Assert.Equal("set texturecolor amber", Tab(completion, "set texturecolor am"));
        Assert.Equal("set cursornormal cyan", Tab(completion, "set cursornormal c"));
        Assert.Equal("set gutter 0", Tab(completion, "set gutter "));
        Assert.Equal("set font 2", Tab(completion, "set font 2"));
        Assert.Equal("set scrollback 5000", Tab(completion, "set scrollback 5"));
        Assert.Equal("set columns 120", Tab(completion, "set columns 12"));
        Assert.Equal("set paging false", Tab(completion, "set paging f"));
        Assert.Equal("set newlineendings crlf", Tab(completion, "set newlineendings c"));
        // (a number has no values to choose from)
        Assert.Equal("set peeklines 1", Tab(completion, "set peeklines 1"));
    }

    [Fact]
    public void Help_InTheWindow_GivesTheHeadingsAndTheCommandsTheirStyles()
    {
        var output = new StringWriter();
        List<StyledLine> styled = [];
        var session = new ShellSession(new StringReader("help\n"), output, new StringWriter(), In("work"), false)
        {
            ShowStyledLine = styled.Add
        };

        Shell.Run(session);

        var heading = styled.First(line => line.Text == Lang.T("Short forms:"));
        Assert.NotNull(heading.Styles);
        Assert.All(heading.Styles, style => Assert.Equal(SyntaxStyle.Heading4, style));
        // (a row: the short form and the verbose command it runs in the style of the commands, the rest without a style,
        // and what it tells in a column the window breaks it under)
        var row = styled.First(line => line.Text.StartsWith("  h, hist ", StringComparison.Ordinal));
        Assert.Equal(2, row.TextStart);
        var column = row.Hanging!.Value;
        Assert.Equal("history: ", row.Text[column..(column + 9)]);
        Assert.All(row.Styles![..7], style => Assert.Equal(SyntaxStyle.Code, style));
        Assert.Equal(SyntaxStyle.None, row.Styles[7]);
        Assert.All(row.Styles[(column - 2)..(column - 2 + 7)], style => Assert.Equal(SyntaxStyle.Code, style));
        Assert.Equal(SyntaxStyle.None, row.Styles[^1]);
        // (a row of the commands: what it does without a style)
        var command = styled.First(line => line.Text.StartsWith("  pwd ", StringComparison.Ordinal));
        Assert.Equal(SyntaxStyle.Code, command.Styles![0]);
        Assert.Equal(SyntaxStyle.None, command.Styles[command.Hanging!.Value - 2]);
        // Without the window, the same rows are written as lines, whole
        Assert.Contains(row.Text + "\n", Run("help\n").Output);
    }

    [Fact]
    public void Help_TellsTheVimKeys()
    {
        var help = Run("help\n").Output;
        Assert.Contains(Lang.T("Editing the line with the keys of Vim (help keys; set editmode plain: off):"), help);
        Assert.Contains("set editmode plain", Run("help set\n").Output);
        Assert.Contains(Lang.T("While editing lines: o, O put in a blank line below or above"), help);
        Assert.Contains("get: Esc, o, O", Run("help get\n").Output);
        Assert.Contains("input: Esc, k, j", Run("help input\n").Output);
    }

    [Fact]
    public void Help_HasASectionOfTheKeysOfTheLine_AndHelpKeysShowsIt()
    {
        var help = Run("help\n").Output;
        var keys = Run("help keys\n").Output;

        Assert.Contains("Editing the line with the keys of Vim", help);
        Assert.True(help.IndexOf("Editing the line with the keys of Vim", StringComparison.Ordinal) > help.IndexOf("  get, g", StringComparison.Ordinal));
        Assert.Contains("Editing the line with the keys of Vim", keys);
        Assert.Contains("  u, Ctrl+R", keys);
        Assert.Contains("  v, V, o", keys);
        Assert.DoesNotContain("  get, g", keys);
        Assert.Contains("Editing the line with the keys of Vim", Run("help vim\n").Output);
        // help -t finds the rows of the keys too
        Assert.Contains("  u, Ctrl+R", Run("help -t redo\n").Output);
    }

    [Fact]
    public void Tab_WithTheFileLeftOut_CompletesAsWithTheFile()
    {
        var completion = Completion();

        // (as with % or $file: the file left out is $file, so the words after it are in their places)
        Assert.Equal("lines % +20 replace", Tab(completion, "lines % +20 re"));
        Assert.Equal("lines +20 replace", Tab(completion, "lines +20 re"));
        Assert.Equal("lines 4-6 sort", Tab(completion, "lines 4-6 so"));
        Assert.Equal("lines 4-6 sort -a", Tab(completion, "lines 4-6 sort -"));
        Assert.Equal("shift +2 bottom", Tab(completion, "shift +2 b"));
        Assert.Equal("word 12 9 replace", Tab(completion, "word 12 9 re"));
        Assert.Equal("clip words 12 6-9 cut", Tab(completion, "clip words 12 6-9 c"));
        // (a file named as the lines is that file: nothing to complete after its lines yet)
        File.WriteAllText(In("work", "+20"), "a\n");
        Assert.Equal("lines +20 re", Tab(completion, "lines +20 re"));
    }

    [Fact]
    public void Tab_CompletesTheWordsAfterSomeCommands()
    {
        var completion = Completion();
        FileIo.SaveSettings();
        Assert.Equal("set paging", Tab(completion, "set pag"));
        Assert.Equal("hot remove", Tab(completion, "hot r"));
        Assert.Equal("insert plot.md bottom", Tab(completion, "insert plot.md b"));
        Assert.Equal("help peek", Tab(completion, "help pe"));
        // Nothing follows: as it was
        Assert.Equal("version x", Tab(completion, "version x"));
    }

    [Fact]
    public void Tab_CompletesPaths_AndDirectoriesOnlyWhereADirectoryIsWanted()
    {
        var completion = Completion();
        File.WriteAllText(In("work", "Draft", "storm.md"), "x");
        Assert.Equal("open plot.md", Tab(completion, "open pl"));
        Assert.Equal("peek Ending.md", Tab(completion, "peek e"));
        // cd: the directories only, by name, then what was typed
        Assert.Equal("cd Draft/", Tab(completion, "cd "));
        Assert.Equal("cd notes/", Tab(completion, "cd ", true, true));
        Assert.Equal("cd ", Tab(completion, "cd ", true, true, true));
        Assert.Equal("cd pl", Tab(completion, "cd pl"));
        // The only one that fits is taken: Tab goes on into the directory
        var into = Completion();
        var line = Tab(into, "open Dr");
        Assert.Equal("open Draft/", line);
        Assert.Equal("open Draft/storm.md", Tab(into, line));
        // The directory of copy and move
        Assert.Equal("copy plot.md Draft/", Tab(completion, "copy plot.md Dr"));
    }

    [Fact]
    public void Tab_PutsANameWithBlanksInQuotes_AndLeavesHiddenNamesOut()
    {
        File.WriteAllText(In("work", "my notes.md"), "x");
        Directory.CreateDirectory(In("work", ".hidden"));
        var completion = Completion();
        Assert.Equal("open \"my notes.md\"", Tab(completion, "open my"));
        Assert.Equal("open \"my notes.md\"", Tab(completion, "open \"my n"));
        Assert.DoesNotContain(".hidden", Tab(completion, "cd ", true, true, true));
        Assert.Equal("cd .hidden/", Tab(completion, "cd ."));
    }

    [WindowsFact]
    public void Tab_OnWindows_OffersAFileWithTheAttributeHidden_OnlyWhenItsStartIsTyped()
    {
        var secret = In("work", "secret.md");
        File.WriteAllText(secret, "x");
        File.SetAttributes(secret, File.GetAttributes(secret) | FileAttributes.Hidden);
        var completion = Completion();
        // (as AppData: hidden, but reached when its start is typed)
        Assert.Equal("open secret.md", Tab(completion, "open se"));
        Assert.DoesNotContain("secret", Tab(completion, "open ", true, true, true, true, true, true));
        Assert.Equal("open *cret*", Tab(completion, "open *cret*"));
        var (output, _, _, _) = Run("ls\nls -a\n");
        Assert.Single(output.Split('\n'), line => line.EndsWith("secret.md"));
    }

    [Theory]
    [InlineData("open pl", "open ", "pl")]
    [InlineData("open ", "open ", "")]
    [InlineData("fa", "", "fa")]
    [InlineData("open \"my no", "open ", "\"my no")]
    [InlineData("rename \"my notes.md\" ne", "rename \"my notes.md\" ", "ne")]
    public void LastWord_IsAfterTheLastBlank_OrFromAnOpenQuote(string text, string before, string word)
    {
        Assert.Equal((before, word), ShellCompletion.LastWord(text));
    }

    // A reader of the keys given (a text: each char a key; named keys between < and >), in a window this wide
    private static (string? Line, string Output, ShellLineReader Reader) ReadLine(string keys, int width = 80,
        Func<string, bool, string>? complete = null)
    {
        var queue = new Queue<ConsoleKeyInfo>(LineKeys(keys));
        var output = new StringWriter();
        var reader = new ShellLineReader(() => queue.Dequeue(), output, () => width,
            complete ?? ((text, _) => text));
        // (the keys of a terminal alone: Esc empties the line; the keys of Vim are tried in ReadVimLine)
        Shell.EditMode = Shell.PlainEditMode;
        try
        {
            var line = reader.Read("> ");
            return (line, output.ToString(), reader);
        }
        finally
        {
            Shell.EditMode = Shell.DefaultEditMode;
        }
    }

    private static IEnumerable<ConsoleKeyInfo> LineKeys(string keys)
    {
        var named = new Dictionary<string, ConsoleKeyInfo>
        {
            ["CR"] = new('\r', ConsoleKey.Enter, false, false, false),
            ["BS"] = new('\b', ConsoleKey.Backspace, false, false, false),
            ["Del"] = new('\0', ConsoleKey.Delete, false, false, false),
            ["Left"] = new('\0', ConsoleKey.LeftArrow, false, false, false),
            ["Right"] = new('\0', ConsoleKey.RightArrow, false, false, false),
            ["Home"] = new('\0', ConsoleKey.Home, false, false, false),
            ["End"] = new('\0', ConsoleKey.End, false, false, false),
            ["Up"] = new('\0', ConsoleKey.UpArrow, false, false, false),
            ["Down"] = new('\0', ConsoleKey.DownArrow, false, false, false),
            ["Tab"] = new('\t', ConsoleKey.Tab, false, false, false),
            ["Esc"] = new('\u001b', ConsoleKey.Escape, false, false, false),
            ["C-c"] = new('\u0003', ConsoleKey.C, false, false, true),
            ["C-d"] = new('\u0004', ConsoleKey.D, false, false, true),
            ["C-u"] = new('\u0015', ConsoleKey.U, false, false, true),
            ["C-w"] = new('\u0017', ConsoleKey.W, false, false, true),
            ["C-a"] = new('\u0001', ConsoleKey.A, false, false, true),
            ["C-e"] = new('\u0005', ConsoleKey.E, false, false, true),
            ["C-Left"] = new('\0', ConsoleKey.LeftArrow, false, false, true),
            ["C-Right"] = new('\0', ConsoleKey.RightArrow, false, false, true),
            ["M-b"] = new('b', ConsoleKey.B, false, true, false),
            ["M-y"] = new('y', ConsoleKey.Y, false, true, false),
            ["M-f"] = new('f', ConsoleKey.F, false, true, false),
            ["C-r"] = new('', ConsoleKey.R, false, false, true)
        };
        for (var i = 0; i < keys.Length; i++)
        {
            var close = keys[i] == '<' ? keys.IndexOf('>', i) : -1;
            if (close > i && named.TryGetValue(keys[(i + 1)..close], out var key))
            {
                yield return key;
                i = close;
                continue;
            }

            yield return new ConsoleKeyInfo(keys[i], keys[i] == ' ' ? ConsoleKey.Spacebar : ConsoleKey.A, false, false, false);
        }
    }

    [Theory]
    [InlineData("ls<CR>", "ls")]
    [InlineData("lx<BS>s<CR>", "ls")]
    [InlineData("s<Home>l<CR>", "ls")]
    [InlineData("lxs<Left><Left><Del><End> 2<CR>", "ls 2")]
    [InlineData("peek plot.md<C-w>notes.md<CR>", "peek notes.md")]
    [InlineData("rm plot.md<Home><Right><Right><C-u>ls<CR>", "ls plot.md")]
    [InlineData("something<Esc>pwd<CR>", "pwd")]
    [InlineData("half<C-c>", "")]
    [InlineData("<C-d>", null)]
    [InlineData("ls<C-d><CR>", "ls")]
    public void TheKeysOfTheLine_EditIt(string keys, string? line)
    {
        Assert.Equal(line, ReadLine(keys).Line);
    }

    [Fact]
    public void AltGr_TypesItsCharacters_AsCtrlAltDoes()
    {
        // ($ @ { [ \ with AltGr on many keyboards: Windows tells them as Ctrl+Alt)
        var keys = new Queue<ConsoleKeyInfo>(
        [
            new ConsoleKeyInfo('$', ConsoleKey.D4, false, true, true),
            new ConsoleKeyInfo('@', ConsoleKey.D2, false, true, true),
            new ConsoleKeyInfo('{', ConsoleKey.D7, false, true, true),
            // Ctrl+Alt+C is not Ctrl+C: the line is kept
            new ConsoleKeyInfo('c', ConsoleKey.C, false, true, true),
            new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)
        ]);
        var reader = new ShellLineReader(() => keys.Dequeue(), new StringWriter(), () => 80, (text, _) => text);
        Assert.Equal("$@{c", reader.Read("> "));
    }

    // A line read with the keys of Vim (setting editmode vim)
    private static (string? Line, List<VimMode> Modes) ReadVimLine(string keys)
    {
        Shell.EditMode = Shell.VimEditMode;
        try
        {
            var queue = new Queue<ConsoleKeyInfo>(LineKeys(keys));
            List<VimMode> modes = [];
            var reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text)
            {
                ShowMode = (mode, _) => modes.Add(mode)
            };
            return (reader.Read("> "), modes);
        }
        finally
        {
            Shell.EditMode = Shell.DefaultEditMode;
        }
    }

    [Fact]
    public void VimKeys_EscGoesToNormalMode_WhereTheKeysOfVimChangeTheLine()
    {
        var (line, modes) = ReadVimLine("peek plot.md<Esc>3bcwnotes<CR>");

        Assert.Equal("peek notes.md", line);
        Assert.Equal(VimMode.Insert, modes[0]);
        Assert.Contains(VimMode.Normal, modes);
    }

    [Theory]
    [InlineData("peek plot.md<Esc>0dw<CR>", "plot.md")]
    [InlineData("a b c<Esc>2Fax<CR>", "a b ")]
    [InlineData("one two<Esc>0yiwA <Esc>p<CR>", "one two one")]
    [InlineData("one two<Esc>0dwu<C-r><CR>", "two")]
    [InlineData("one two<Esc><Home>x<End>x<CR>", "ne tw")]
    [InlineData("one two<Esc>vb<Del><CR>", "one ")]
    [InlineData("one two<Esc>d<Esc>x<CR>", "one tw")]
    public void VimKeys_EditTheLine(string keys, string expected)
    {
        Assert.Equal(expected, ReadVimLine(keys).Line);
    }

    [Fact]
    public void VimKeys_APasteInNormalMode_GoesInAsText_AfterTheCursor()
    {
        // ("dw" pasted, not typed: put in after the b, not taken for the keys of Vim, which would delete a word)
        var keys = new Queue<(ConsoleKeyInfo Key, bool Pasted)>(
            [.. LineKeys("ab<Esc>").Select(key => (key, false)), .. LineKeys("dw").Select(key => (key, true)), .. LineKeys("<CR>").Select(key => (key, false))]);
        var pasted = false;
        var reader = new ShellLineReader(() =>
        {
            var (key, fromPaste) = keys.Dequeue();
            pasted = fromPaste;
            return key;
        }, new StringWriter(), () => 80, (text, _) => text)
        {
            KeyPasted = () => pasted
        };

        Assert.Equal("abdw", reader.Read("> "));
    }

    [Fact]
    public void VimKeys_P_PutsWhatClipCopied_AndYCopiesToClip()
    {
        ShellRegisters.Clip = "notes.md";
        try
        {
            Assert.Equal("peek notes.md", ReadVimLine("peek <Esc>p<CR>").Line);
            Assert.Equal("open plot.md", ReadVimLine("open plot.md<Esc>0wy$<CR>").Line);
            Assert.Equal("plot.md", ShellRegisters.Clip);
        }
        finally
        {
            ShellRegisters.Clip = null;
        }
    }

    [Fact]
    public void VimKeys_EscWithNothingWaiting_EmptiesTheLine_AndGoesToInsertMode()
    {
        Assert.Equal("ls", ReadVimLine("peek<Esc><Esc>ls<CR>").Line);
    }

    [Fact]
    public void VimKeys_KAndJ_BringBackTheCommandsTyped()
    {
        CommandHistory.Clear();
        CommandHistory.Add("peek plot.md");
        CommandHistory.Add("ls");

        Assert.Equal("peek plot.md", ReadVimLine("<Esc>kk<CR>").Line);
        Assert.Equal("ls", ReadVimLine("<Esc>kkj<CR>").Line);
    }

    [Fact]
    public void WithoutVimKeys_EscStillEmptiesTheLine()
    {
        Assert.Equal("ls", ReadLine("peek<Esc>ls<CR>").Line);
    }

    [Fact]
    public void Tab_AndUp_OnTheLine()
    {
        CommandHistory.Clear();
        Assert.Equal("forget", ReadLine("fo<Tab><CR>", complete: Completion().Next).Line);
        CommandHistory.Add("peek plot.md");
        CommandHistory.Add("ls");
        Assert.Equal("ls", ReadLine("<Up><CR>").Line);
        Assert.Equal("peek plot.md", ReadLine("<Up><Up><CR>").Line);
        // What is typed is what the commands brought back start with
        Assert.Equal("peek plot.md", ReadLine("pe<Up><CR>").Line);
        Assert.Equal("ls", ReadLine("<Up><Up><Down><CR>").Line);
        CommandHistory.Clear();
    }

    [Fact]
    public void ALineWiderThanTheWindow_IsScrolledSideways_OnOneRow()
    {
        var text = string.Concat(Enumerable.Range(0, 6).Select(n => "word" + n + "-------"));
        var (line, output, _) = ReadLine(text + "<CR>", 30);
        Assert.Equal(text, line);
        // Never more than the window on the row, and the end of the line is shown at the end
        Assert.All(output.Split('\r'), row => Assert.True(row.TrimEnd('\n').Length <= 29, row));
        var last = output.Split('\r').Where(row => row.Length > 0).TakeLast(2).First();
        Assert.EndsWith("word5-------", last.TrimEnd());
    }

    [Fact]
    public void Completion_IsASettingOfTheSettingsFile()
    {
        FileIo.SaveSettings();
        Assert.Equal("true", FileIo.ParseSettings(SettingsFileText())["completion"]);
        Run("set completion false\n");
        Assert.False(Shell.Completion);
    }

    // ---- Starting as the shell by the setting (startshell), and --screen

    // ---- Registers: $name in a command

    [Theory]
    // A register put in; one that is not, and "$5", as typed; $$ is $
    [InlineData("cd $docs", "cd C:/notes")]
    [InlineData("peek $docs/plot.md", "peek C:/notes/plot.md")]
    [InlineData("insert x.md bottom Costs $5 and $nothing", "insert x.md bottom Costs $5 and $nothing")]
    [InlineData("insert x.md bottom $$docs", "insert x.md bottom $docs")]
    // A value with blanks in a path: the word in quotes; in the text after the words, as it is
    [InlineData("copy plot.md $space", "copy plot.md \"C:/my notes\"")]
    [InlineData("copy plot.md $space/old", "copy plot.md \"C:/my notes/old\"")]
    [InlineData("copy plot.md \"$space/old\"", "copy plot.md \"C:/my notes/old\"")]
    [InlineData("insert $space bottom $note", "insert \"C:/my notes\" bottom Buy more ink")]
    [InlineData("reg other $note", "reg other Buy more ink")]
    public void Expand_PutsTheValuesInTheLine(string line, string expected)
    {
        ShellRegisters.Set("docs", "C:/notes");
        ShellRegisters.Set("space", "C:/my notes");
        ShellRegisters.Set("Note", "Buy more ink");
        var words = line.StartsWith("insert") ? 3 : line.StartsWith("reg") ? 2 : int.MaxValue;
        Assert.Equal(expected, ShellRegisters.Expand(line, words));
    }

    [Theory]
    [InlineData("docs", true)]
    [InlineData("Draft_2", true)]
    [InlineData("2nd", false)]
    [InlineData("my docs", false)]
    [InlineData("a-b", false)]
    public void IsName_IsALetterThenLettersDigitsOrUnderscore(string name, bool ok)
    {
        Assert.Equal(ok, ShellRegisters.IsName(name));
    }

    [Fact]
    public void Reg_KeepsATextTheDirectoryOrARow_AndShowsIt()
    {
        var (output, errors, _, _) = Run("reg note Buy more ink\nreg here .\nls\nreg plot #4\nreg note\nreg\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Buy more ink", ShellRegisters.Get("note"));
        Assert.Equal(In("work"), ShellRegisters.Get("here"));
        // Row 4 of ls: plot.md (the folders first)
        Assert.Equal(In("work", "plot.md"), ShellRegisters.Get("plot"));
        // The value alone on its line, as a script reads it; and the list
        Assert.Contains("\nBuy more ink\n", output);
        Assert.Contains("  $here ", output);
        // Kept in the data directory, and read again next time
        ShellRegisters.Clear();
        ShellRegisters.Load();
        Assert.Equal("Buy more ink", ShellRegisters.Get("NOTE"));
    }

    [Fact]
    public void Registers_AreUsedByTheCommands_AsPathsAndAsText()
    {
        Directory.CreateDirectory(In("work", "my old"));
        File.WriteAllText(In("work", "todo.md"), "One\n");
        var (_, errors, _, session) = Run("reg old " + In("work", "my old") + "\nreg note Buy more ink\n" +
                                          "copy plot.md $old\ninsert todo.md bottom $note\ncd $old\n");
        Assert.Equal(string.Empty, errors);
        Assert.True(File.Exists(In("work", "my old", "plot.md")));
        Assert.Equal("One\nBuy more ink\n", File.ReadAllText(In("work", "todo.md")));
        Assert.Equal(In("work", "my old"), session.Directory);
    }

    [Fact]
    public void ARegisterWithAnIndex_IsThoseLinesOfIt_AndAnIndexPastTheEndIsRefused()
    {
        File.WriteAllText(In("work", "todo.md"), "One\n");
        // "$l[2]" is line 2, "$l[1-2]" lines 1 and 2; "$$l[2]" is the text
        var (output, errors, _, _) = Run("reg l = alpha\nreg l += beta gamma\nreg l += delta\necho $l[2]\necho $l[3] and $l[1]\n" +
                                         "echo $l[1-2]\necho $$l[2]\ninsert todo.md bottom $l[2-3]\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("\nbeta gamma\ndelta and alpha\nalpha\nbeta gamma\n$l[2]\n", output);
        Assert.Equal("One\nbeta gamma\ndelta\n", Text("todo.md"));
        // One line of a register of several lines is taken where one line is: a path (a name with a blank: one word)
        File.WriteAllText(In("work", "my plan.md"), "Plan\n");
        (_, errors, _, _) = Run("reg files = todo.md\nreg files += my plan.md\ninsert $files[2] bottom Done\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Plan\nDone\n", Text("my plan.md"));
        // calc: the line in parentheses
        (output, _, _, _) = Run("reg n = 7\nreg n += -8\ncalc $n[2] ^ 2\n");
        Assert.Contains("64", output);
        // Refused, and nothing done: past the end, not lines, more than one line where one is taken, an empty value
        (_, errors, _, _) = Run("reg l = alpha\nreg l += beta gamma\nreg l += delta\nreg files = todo.md\nreg files += plan.md\n" +
                                "echo $l[4]\necho $l[0]\necho $l[3-2]\nopen $files[1-2]\n");
        Assert.Contains(Lang.F("${0}[{1}] is past the end: ${0} has {2} lines", "l", "4", 3), errors);
        Assert.Contains(Lang.F("${0}[{1}] is not lines: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4", "l", "0"), errors);
        Assert.Contains(Lang.F("${0}[{1}] is not lines: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4", "l", "3-2"), errors);
        Assert.Contains(Lang.F("${0}[{1}] is more than one line: only insert, change, reg and echo take it", "files", "1-2"), errors);
        Assert.Equal("One\nbeta gamma\ndelta\n", Text("todo.md"));
        (_, errors, _, _) = Run("reg one = single\necho $one[2]\n");
        Assert.Contains(Lang.F("${0}[{1}] is past the end: ${0} has one line", "one", "2"), errors);
        // An index without its "]" is refused too, not the whole value and "[1" after it; another "[" is text
        (output, errors, _, _) = Run("reg one = single\necho $one[1\necho $one[2-\necho $one[a] $one [1]\n");
        Assert.Contains(Lang.F("${0}[{1} has no ] at the end: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4", "one", "1"), errors);
        Assert.Contains(Lang.F("${0}[{1} has no ] at the end: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4", "one", "2-"), errors);
        Assert.DoesNotContain("single[1", output);
        Assert.Contains("single[a] single [1]\n", output);
        // The names set by Beeline too: $clip[2] is the second line copied
        File.WriteAllText(In("work", "c.md"), "first\nsecond\n");
        (output, errors, _, _) = Run("clip lines c.md 1-2\necho $clip[2]\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("second\n", output);
    }

    [Fact]
    public void Reg_TakesRegistersAway_AndTellsWhatItCannotDo()
    {
        var (_, errors, code, _) = Run("reg a one\nreg b two\nreg -d a\nreg -d a\nreg 2nd x\nreg nothing\nreg c #9\nreg -d\n");
        Assert.Null(ShellRegisters.Get("a"));
        Assert.Equal("two", ShellRegisters.Get("b"));
        Assert.Equal(5, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal(1, code);
        Run("reg -d all\n");
        Assert.Empty(ShellRegisters.All);
        // Empty: told how to keep one
        var (empty, _, _, _) = Run("reg\n");
        Assert.Contains(Lang.T("No registers (reg name text keeps one)"), empty);
    }

    [Fact]
    public void Registers_AreNeverLogged_OnlyTheirNames()
    {
        Run("reg secret top secret words\ninsert plot.md bottom $secret\n");
        Assert.DoesNotContain(EventLog.All, line => line.Contains("top secret"));
        Assert.Contains(EventLog.All, line => line.EndsWith(DialogText.LogShell + ": register set: secret"));
    }

    [Fact]
    public void Tab_CompletesTheNamesOfTheRegisters()
    {
        ShellRegisters.Set("docs", "x");
        ShellRegisters.Set("draft", "y");
        // (written, as a command does: they are read again when the file differs)
        ShellRegisters.Save();
        var completion = Completion();
        Assert.Equal("cd $docs", Tab(completion, "cd $do"));
        Assert.Equal("copy plot.md $draft", Tab(completion, "copy plot.md $dr"));
        Assert.Equal("reg -d", Tab(Completion(), "reg -"));
        Assert.Equal("reg -d all", Tab(Completion(), "reg -d a"));
        Assert.Equal("reg docs", Tab(Completion(), "reg do"));
    }

    // ---- clip: to the clipboard and the string memory

    // What "clip" sent to the clipboard of the terminal, by the text in it (the sequence decoded)
    private static List<string> Clipboard()
    {
        var sent = new List<string>();
        SystemClipboard.WriteOverride = sequence =>
        {
            var base64 = sequence["\u001b]52;c;".Length..^1];
            sent.Add(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64)));
        };
        return sent;
    }

    [Fact]
    public void Clip_CopiesThePathTheNameTheTextAndLines()
    {
        File.WriteAllText(In("work", "lines.md"), "one\ntwo\nthree\nfour\nfive\n");
        var sent = Clipboard();
        var (output, errors, _, _) = Run("ls\nclip 3\nclip name 3\nclip text plot.md\nclip lines lines.md +2 3\n" +
                                         "clip lines lines.md 4-9\nclip .\n", clipboard: true);
        Assert.Equal(string.Empty, errors);
        // Row 3 of ls: Ending.md (the folders first, then the files by name)
        Assert.Equal(new[]
        {
            In("work", "Ending.md"), "Ending.md", "Plot\n", "two\nthree\nfour", "four\nfive", In("work")
        }, sent);
        Assert.Contains(DialogText.CopiedToClipboard, output);
    }

    [Fact]
    public void Clip_CopiesTheValueOfARegister_AsItIs()
    {
        var sent = Clipboard();
        var (_, errors, _, _) = Run("reg note Buy more ink\nreg plot #9\nclip $note\nclip name $docs\n", clipboard: true);
        Assert.Equal(new[] { "Buy more ink" }, sent);
        // ($docs is no register: a path that is not there)
        Assert.Contains(In("work", "$docs"), errors);
    }

    [Fact]
    public void Clip_WithoutATerminal_UsesThePasteBinOnly_NeverTheOutput()
    {
        var sent = Clipboard();
        var (output, errors, code, _) = Run("clip plot.md\n");
        Assert.Empty(sent);
        Assert.DoesNotContain("\u001b]52", output);
        // (kept for $clip: a script can put it in)
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.T("Kept for $clip (no clipboard here)"), output);
        Assert.Equal(In("work", "plot.md"), ShellRegisters.Clip);
        Assert.Equal(0, code);

        SystemClipboard.PasteBin = true;
        SystemClipboard.PasteBinFile = Path.Combine(_data, "bin.txt");
        (_, errors, _, _) = Run("clip name plot.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Empty(sent);
        Assert.Equal("plot.md", File.ReadAllText(Path.Combine(_data, "bin.txt")).TrimEnd());
    }

    [Fact]
    public void Clip_TellsWhatItCannotDo_AndNeverLogsTheText()
    {
        File.WriteAllText(In("work", "secret.md"), "top secret words\n");
        var sent = Clipboard();
        var (_, errors, _, _) = Run("clip\nclip text notes\nclip lines secret.md\nclip lines secret.md 9-12\n" +
                                    "clip lines secret.md x\nclip text nothing.md\nclip text secret.md\n", clipboard: true);
        Assert.Equal(6, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal(new[] { "top secret words\n" }, sent);
        Assert.DoesNotContain(EventLog.All, line => line.Contains("top secret"));
        Assert.Contains(EventLog.All, line => line.EndsWith(DialogText.LogShell + ": clip: text"));
    }

    [Fact]
    public void Tab_CompletesWhatClipCopies_AndPaths()
    {
        Assert.Equal("clip text", Tab(Completion(), "clip te"));
        Assert.Equal("clip plot.md", Tab(Completion(), "clip pl"));
        Assert.Equal("clip lines plot.md", Tab(Completion(), "clip lines pl"));
    }

    // ---- shift: lines moved in a file

    private const string Todo = "# Week\n\n## Todo\n\n- [ ] Milk\n- [ ] Ink\n- [ ] Paper\n\n## Done\n\n- [x] Pens\n\n## Notes\nA note\n";

    [Theory]
    [InlineData("4", new[] { 4 })]
    [InlineData("+4", new[] { 4 })]
    [InlineData("4-6", new[] { 4, 5, 6 })]
    [InlineData("9-10,4,7,5", new[] { 4, 5, 7, 9, 10 })]
    public void LineSet_TakesNumbersRangesAndLists(string text, int[] lines)
    {
        Assert.True(ShellSession.LineSet(text, 100, out var found));
        Assert.Equal(lines, found);
    }

    [Theory]
    [InlineData("Milk")]
    [InlineData("4-")]
    [InlineData("0")]
    [InlineData("6-4")]
    public void LineSet_IsFalseForAText(string text)
    {
        Assert.False(ShellSession.LineSet(text, 100, out _));
    }

    [Theory]
    [InlineData("- [ ] Milk", "- [x] Milk")]
    [InlineData("  * [x] Milk", "  * [ ] Milk")]
    [InlineData("1. [X] Milk", "1. [ ] Milk")]
    [InlineData("+ [ ] Milk", "+ [x] Milk")]
    [InlineData("- Milk", "- Milk")]
    [InlineData("[ ] Milk", "[ ] Milk")]
    [InlineData("- [-] Milk", "- [-] Milk")]
    public void Ticked_TicksOrUnticksATaskBox(string line, string expected)
    {
        Assert.Equal(expected, ShellSession.Ticked(line));
    }

    [Fact]
    public void Headings_AreThoseOfMarkdown_NotInCode_OrOfTypst()
    {
        var text = "# One\n```\n# Not\n```\n    # Code\n## Two ##\n#NoSpace\n";
        Assert.Equal(new[] { (1, 1, "One"), (6, 2, "Two") }, ShellSession.Headings(text, false));
        Assert.Equal(new[] { (2, 2, "Done") }, ShellSession.Headings("Text\n== Done\n# not\n", true));
    }

    [Fact]
    public void Shifted_MovesTheLinesBeforeAPlace_UpOrDown()
    {
        // Down: lines 1 and 3 before line 5 (from 0: 4)
        Assert.Equal(("b\nd\na\nc\ne\n", 3, 0), ShellSession.Shifted("a\nb\nc\nd\ne\n", [1, 3], 4, false));
        // Up, and to the end (no line break at the end kept so)
        Assert.Equal(("d\na\nb\nc", 1, 0), ShellSession.Shifted("a\nb\nc\nd", [4], 0, false));
        Assert.Equal(("b\na", 2, 0), ShellSession.Shifted("a\nb", [1], 2, false));
    }

    [Fact]
    public void Shift_MovesLinesUnderAHeading_AndKeepsTheLineEndings()
    {
        File.WriteAllText(In("work", "todo.md"), Todo.Replace("\n", "\r\n"));
        var (output, errors, _, session) = Run("shift todo.md 5-6 done\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Week\n\n## Todo\n\n- [ ] Paper\n\n## Done\n\n- [ ] Milk\n- [ ] Ink\n- [x] Pens\n\n## Notes\nA note\n"
            .Replace("\n", "\r\n"), File.ReadAllText(In("work", "todo.md")));
        Assert.Contains("9  - [ ] Milk\n", output);
        // The file is the last list, at the lines moved
        Assert.Equal((9, 1), session.LastList[0].At);
    }

    [Fact]
    public void ShiftBang_TicksTheBoxes_AndPlusPutsThemAtTheEndOfTheSection()
    {
        File.WriteAllText(In("work", "todo.md"), Todo);
        var (_, errors, _, _) = Run("shift! todo.md Ink \"## Done+\"\nshift! todo.md Pens Todo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Week\n\n## Todo\n\n- [ ] Pens\n- [ ] Milk\n- [ ] Paper\n\n## Done\n\n- [x] Ink\n\n## Notes\nA note\n",
            File.ReadAllText(In("work", "todo.md")));
    }

    [Fact]
    public void Shift_TakesTopBottomAndALine()
    {
        File.WriteAllText(In("work", "list.md"), "a\nb\nc\nd\n");
        var (_, errors, _, _) = Run("shift list.md 4 top\nshift list.md 1,2 bottom\nshift list.md 3 +1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("d\nb\nc\na\n", File.ReadAllText(In("work", "list.md")));
    }

    [Fact]
    public void Shift_TellsWhatItCannotDo_AndChangesNothing()
    {
        File.WriteAllText(In("work", "todo.md"), Todo);
        var (output, errors, _, _) = Run("shift todo.md 5\nshift todo.md 5 Later\nshift todo.md \"[ ]\" Done\n" +
                                         "shift todo.md Nothing Done\nshift todo.md 40 Done\nshift todo.md 2-3 Todo\n" +
                                         "shift todo.md 4-6 +5\nshift todo.md 5 Todo\n");
        Assert.Equal(7, errors.TrimEnd('\n').Split('\n').Length);
        // Line 5 is under Todo already
        Assert.Contains(Lang.T("Nothing moved: the lines are there already"), output);
        Assert.Equal(Todo, File.ReadAllText(In("work", "todo.md")));
        Assert.DoesNotContain(EventLog.All, line => line.Contains("Milk"));
    }

    [Fact]
    public void Tab_CompletesTheHeadingsOfTheFile_AfterTheLines()
    {
        File.WriteAllText(In("work", "todo.md"), Todo + "## Done today\n");
        Assert.Equal("shift todo.md 5 Notes", Tab(Completion(), "shift todo.md 5 No"));
        Assert.Equal("shift todo.md 5 bottom", Tab(Completion(), "shift todo.md 5 bo"));
        var completion = Completion();
        Assert.Equal("shift todo.md 5 Done", Tab(completion, "shift todo.md 5 Do"));
        Assert.Equal("shift todo.md 5 \"Done today\"", completion.Next("shift todo.md 5 Done", true));
    }

    // ---- Review of 1.5.0: the shell made solid

    [Fact]
    public void ACommandThatFails_UnexpectedlyIsTold_AndTheShellGoesOn()
    {
        // (a range as large as this was made into a list of lines, and Beeline ran out of memory)
        File.WriteAllText(In("work", "list.md"), "a\nb\n");
        var (output, errors, code, _) = Run("shift list.md 1-2147483647 top\nshift list.md 2147483647 top\npwd\n");
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "list.md"), 2), errors);
        Assert.Contains(In("work") + "\n", output);
        Assert.Equal(1, code);
    }

    [Fact]
    public void AFileOfCommands_WithAByteOrderMark_Runs()
    {
        var (output, errors, _, _) = Run("\uFEFFpwd\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work") + "\n", output);
    }

    [Fact]
    public void Peek_CountsTheLines_AsChangeShiftAndClipDo()
    {
        File.WriteAllText(In("work", "two.md"), "a\nb\n");
        var (output, errors, _, _) = Run("peek two.md\nchange two.md +3 X\n");
        Assert.DoesNotContain("  3  ", output);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "two.md"), 2), errors);
    }

    [Fact]
    public void RenameMoveAndDeleteOfTheDirectoryItIsIn_TheShellFollows()
    {
        Directory.CreateDirectory(In("work", "d1", "sub"));
        var (_, errors, _, session) = Run("cd d1/sub\nrename .. d2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "d2", "sub"), session.Directory);
        (_, errors, _, session) = Run("cd d2\nmove . ../notes\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "notes", "d2"), session.Directory);
        // (the question not asked is told on the error output)
        (_, _, var code, session) = Run("cd notes/d2/sub\ndelete ..\n", yes: true);
        Assert.Equal(0, code);
        Assert.False(Directory.Exists(In("work", "notes", "d2")));
        Assert.Equal(In("work", "notes"), session.Directory);
    }

    [Fact]
    public void AFileWithMixedLineEndings_IsNotChanged()
    {
        File.WriteAllText(In("work", "mixed.md"), "one\r\ntwo\nthree\r\n");
        var (_, errors, _, _) = Run("insert mixed.md bottom new\nchange mixed.md +1 x\nshift mixed.md 1 bottom\ntrim mixed.md\n");
        Assert.Equal(4, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal("one\r\ntwo\nthree\r\n", File.ReadAllText(In("work", "mixed.md")));
    }

    [Fact]
    public void FormatAndTrim_LeaveTheFilesOfBeeline()
    {
        var settings = Path.Combine(_data, FileIo.SettingsFileName);
        File.WriteAllText(settings, "a=1   \n");
        var (_, errors, _, _) = Run("trim \"" + settings + "\"\n");
        Assert.NotEqual(string.Empty, errors);
        Assert.Equal("a=1   \n", File.ReadAllText(settings));
    }

    [Fact]
    public void Reg_ATextInQuotes_IsKeptWithoutThem()
    {
        Directory.CreateDirectory(In("work", "My Docs"));
        var (_, errors, _, _) = Run("reg docs \"" + In("work", "My Docs") + "\"\ncopy plot.md $docs\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "My Docs"), ShellRegisters.Get("docs"));
        Assert.True(File.Exists(In("work", "My Docs", "plot.md")));
    }

    [Fact]
    public void Shift_AnEmptyText_IsNotTakenForEveryLine()
    {
        File.WriteAllText(In("work", "list.md"), "a\nb\n");
        var (_, errors, _, _) = Run("shift list.md \"\" top\n");
        Assert.Contains(Lang.F("Give a file, the lines and the place: {0} todo.md 4-6 Done", "shift"), errors);
        Assert.Equal("a\nb\n", File.ReadAllText(In("work", "list.md")));
    }

    [Fact]
    public void Open_ANameInQuotes_KeepsItsBlanks()
    {
        File.WriteAllText(In("work", "a  b.md"), "x");
        var (_, errors, _, session) = Run("open \"a  b.md\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "a  b.md"), session.WorkedFile);
    }

    [Fact]
    public void Output_ControlCharactersOfAFile_AreNotWritten()
    {
        File.WriteAllText(In("work", "esc.md"), "Title\u001b]52;c;aGk=\u0007 end\n");
        var (output, _, _, _) = Run("peek esc.md\n");
        // (compared by the characters: a comparison of the culture passes over control characters)
        Assert.DoesNotContain('\u001b', output);
        Assert.DoesNotContain('\u0007', output);
        Assert.Contains("Title?]52;c;aGk=? end", output);
    }

    [Fact]
    public void Set_AValueInQuotes_AndOneWrittenAsBeelineWritesIt()
    {
        FileIo.SaveSettings();
        var (output, errors, _, _) = Run("set startdir ~\nset startdir \"\"\nset peekstep 02\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(string.Empty, Shell.StartSetting);
        Assert.Contains("  peekstep = 2", output);
    }

    [Fact]
    public void AQuestionAfterQAtAPause_IsShown()
    {
        var output = new StringWriter();
        var keys = new Queue<ConsoleKeyInfo>([new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false)]);
        var session = new ShellSession(new StringReader("y\n"), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => (80, 5),
            ReadKey = keys.Dequeue
        };
        for (var i = 0; i < 10; i++) File.WriteAllText(In("work", "f" + i + ".md"), "x");
        Assert.True(session.Execute("ls"));
        Assert.Equal(0, session.Pick("", "Go on?", "", [DialogText.ChoiceYes, DialogText.ChoiceNo], ["Y", "N"], 1, false));
        Assert.Contains("Go on?", output.ToString());
    }

    [Fact]
    public void Unprotected_LetsTheCommandsChangeRenameAndDelete_BeelinesOwnFiles_AndThePromptTellsIt()
    {
        FileIo.SaveSettings();
        var settings = Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName);
        try
        {
            // Protected: refused
            var (_, errors, _, _) = Run("insert " + settings + " bottom ; a note\n");
            Assert.Contains(DialogText.FileUsedByBeeline, errors);
            Assert.DoesNotContain("; a note", File.ReadAllText(settings));
            // After protect off: changed, and the prompt tells it
            FileRules.Unprotected = true;
            var (output, _, _, _) = Run("insert " + settings + " bottom ; a note\nexit\n", terminal: true);
            Assert.Contains("; a note", File.ReadAllText(settings));
            Assert.Contains("[unprotected]", output);
            Assert.Null(FileRules.ProtectionOf(FileIo.GetDataDirectoryName(), true));
        }
        finally
        {
            FileRules.Unprotected = false;
            FileIo.SaveSettings();
        }
    }

    [Fact]
    public void ControlsAsMarks_KeepsLineBreaksAndTabs_AndMarksTheOtherControlCharacters()
    {
        Assert.Equal("a\tb\nc?d?e", ShellSession.ControlsAsMarks("a\tb\nc\u001bd\re"));
    }

    // Keys as a terminal sends text pasted into it: each character a key, a line break as CR (or CR LF)
    private static Queue<ConsoleKeyInfo> Pasted(string text) =>
        new(text.Select(c => new ConsoleKeyInfo(c, c switch
        {
            '\r' => ConsoleKey.Enter,
            '\t' => ConsoleKey.Tab,
            _ => ConsoleKey.A
        }, false, false, false)));

    [Theory]
    [InlineData("one\rtwo\r\r  three\r")]
    [InlineData("one\r\ntwo\r\n\r\n  three\r\n")]
    public void LineReader_TextPasted_GivesItsLinesOneByOne_AlsoWithCrLf(string pasted)
    {
        // (a line typed after the paste: the LF of the last CR LF is taken by it, and skipped)
        var keys = Pasted(pasted + "end\r");
        var reader = new ShellLineReader(keys.Dequeue, new StringWriter(), () => 80, (text, _) => text);
        // (empty lines and the blanks at the start of a line are kept; CR LF is one line break)
        Assert.Equal(new[] { "one", "two", "", "  three", "end" },
            Enumerable.Range(0, 5).Select(_ => reader.Read("> ", true)).ToArray());
        Assert.Empty(keys);
    }

    [Fact]
    public void LineReader_ATab_IsKeptInALineOfText_AndCompletesACommand()
    {
        var keys = Pasted("a\tb\r");
        var reader = new ShellLineReader(keys.Dequeue, new StringWriter(), () => 80, (text, _) => text + "!");
        Assert.Equal("a\tb", reader.Read("> ", true));
        keys = Pasted("a\tb\r");
        reader = new ShellLineReader(keys.Dequeue, new StringWriter(), () => 80, (text, _) => text + "!");
        Assert.Equal("a!b", reader.Read("> "));
    }

    [Theory]
    [InlineData(4, "\tx", "    x")]
    [InlineData(4, "ab\tx", "ab  x")]
    [InlineData(4, "abcd\tx", "abcd    x")]
    [InlineData(2, "a\t\tx", "a   x")]
    [InlineData(8, "\tx", "        x")]
    [InlineData(1, "ab\tx", "ab x")]
    [InlineData(4, "no tab", "no tab")]
    public void TabsToBlanks_PutsBlanksToTheNextTabStop(int tabSpaces, string line, string expected)
    {
        Assert.Equal(expected, TextMetrics.TabsToBlanks(line, tabSpaces));
    }

    [Fact]
    public void Input_AtATerminal_PutsInATabAsBlanks_AndFromAScriptAsItIs()
    {
        var before = Shell.TabSpaces;
        try
        {
            Shell.TabSpaces = 4;
            File.WriteAllText(In("work", "in.md"), "# T\n");
            Run("input in.md\na\tb\n\tc\n.\n", terminal: true);
            Assert.Equal("# T\na   b\n    c\n", Text("in.md"));
            // (from a file of commands, a pipe or --run: the line as it is, a tab too)
            File.WriteAllText(In("work", "in.md"), "# T\n");
            Run("input in.md\na\tb\n.\n");
            Assert.Equal("# T\na\tb\n", Text("in.md"));
        }
        finally
        {
            Shell.TabSpaces = before;
        }
    }

    [Fact]
    public void LineReader_ALineWithATab_IsDrawnWithTheTabToItsStop_AndTheCursorAfterIt()
    {
        var before = Shell.TabSpaces;
        try
        {
            Shell.TabSpaces = 4;
            // (a line taken back to edit, with a tab in it from the file: shown up to the tab stop)
            var queue = new Queue<ConsoleKeyInfo>(LineKeys("<CR>"));
            var output = new StringWriter();
            var reader = new ShellLineReader(() => queue.Dequeue(), output, () => 80, (text, _) => text);
            Assert.Equal("a\tb", reader.Read("> ", true, "a\tb"));
            Assert.Contains("\r> a   b", output.ToString());
            Assert.DoesNotContain("\t", output.ToString());
        }
        finally
        {
            Shell.TabSpaces = before;
        }
    }

    [Theory]
    [InlineData("\tx", 4, "    x")]
    [InlineData("ab\tx", 4, "ab  x")]
    [InlineData("a\tb\tc", 8, "a       b       c")]
    [InlineData("中\tx", 4, "中  x")]
    [InlineData("no tab", 4, "no tab")]
    public void TabsAsBlanks_GoToTheTabStops_FromTheStartOfTheLine(string line, int tabSize, string expected)
    {
        Assert.Equal(expected, TextMetrics.TabsAsBlanks(line, tabSize));
    }

    [Fact]
    public void Peek_AtATerminal_ShowsTabsToTheTabStops_AndToAFileAsTheyAre()
    {
        var before = Shell.TabSpaces;
        try
        {
            File.WriteAllText(In("work", "tabs.md"), "a\tb\n\tindented\n");
            FileIo.SaveSettings();
            Run("set tabspaces 4\n");
            var (output, _, _, _) = Run("peek tabs.md\n", terminal: true);
            Assert.Contains("  1  a   b\n", output);
            Assert.Contains("  2      indented\n", output);
            // (to a file or a program: the text as it is, for a script)
            (output, _, _, _) = Run("peek tabs.md\n");
            Assert.Contains("  1  a\tb\n", output);
            // The setting: 1 to 8
            var (shown, errors, _, _) = Run("set tabspaces 8\nset tabspaces 9\nset tabspaces 0\n");
            Assert.Contains("  tabspaces = 8\n", shown);
            Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "tabspaces", "9", "8"), errors);
            Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "tabspaces", "0", "8"), errors);
            Assert.Equal(8, Shell.TabSpaces);
        }
        finally
        {
            Shell.TabSpaces = before;
        }
    }

    [Fact]
    public void LineReader_ALineFeedTyped_AfterALineEndedWithAFeed_IsAnEmptyLine()
    {
        // (only a LF right after a CR is the pair of it: LF LF is two lines)
        var keys = Pasted("one\n\n");
        var reader = new ShellLineReader(keys.Dequeue, new StringWriter(), () => 80, (text, _) => text);
        Assert.Equal("one", reader.Read("> ", true));
        Assert.Equal("", reader.Read("> ", true));
    }

    [Fact]
    public void LineReader_InANarrowWindow_KeepsToOneRow()
    {
        var keys = new Queue<ConsoleKeyInfo>("hello world".Select(c => new ConsoleKeyInfo(c, ConsoleKey.A, false, false, false))
            .Append(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)));
        var output = new StringWriter();
        var reader = new ShellLineReader(keys.Dequeue, output, () => 12, (text, _) => text);
        Assert.Equal("hello world", reader.Read("~/notes> "));
        // Every row written (between carriage returns) fits in the 11 columns used
        Assert.All(output.ToString().Split('\r', '\n'), row => Assert.True(TextMetrics.WidthOf(row) <= 11, row));
    }

    [Fact]
    public void LineReader_CtrlZ_DoesNotEndTheInput_InTheWindow()
    {
        var keys = new Queue<ConsoleKeyInfo>(
        [
            new ConsoleKeyInfo('\u001a', ConsoleKey.Z, false, false, true),
            new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)
        ]);
        var reader = new ShellLineReader(keys.Dequeue, new StringWriter(), () => 80, (text, _) => text);
        var line = reader.Read("> ");
        // (Ctrl+Z is the key of undo in other programs: it never closes the window, on any system)
        Assert.Equal(string.Empty, line);
    }

    // ---- Files edited by hand: the registers read again, and "reload"

    [Fact]
    public void Registers_EditedByHand_AreReadAgainBeforeTheNextCommand()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        var output = new StringWriter();
        var input = new StringReader(string.Empty);
        var session = new ShellSession(input, output, new StringWriter(), In("work"), false);
        session.Execute("reg note Buy ink");
        // Edited in another program: a value changed, one added, and a line that is not a register
        File.WriteAllText(file, "note\tBuy paper\ndocs\t" + In("work", "Draft") + "\nnot a register\n");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        session.Execute("reg");
        Assert.Contains("  $note Buy paper", output.ToString());
        Assert.Contains(Lang.F("(1 line of {0} is not a register: a name, a tab, and the value)",
            ShellRegisters.FileName), output.ToString());
        session.Execute("cd $docs");
        Assert.Equal(In("work", "Draft"), session.Directory);
    }

    [Fact]
    public void Registers_WrittenByTheShell_AreNotReadAgain_AndNothingIsLost()
    {
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(),
            In("work"), false);
        session.Execute("reg a one");
        session.Execute("reg b two");
        Assert.False(ShellRegisters.Refresh());
        Assert.Equal("one", ShellRegisters.Get("a"));
        Assert.Equal("two", ShellRegisters.Get("b"));
    }

    [Fact]
    public void Reload_ReadsTheSettingsFileAgain_AndTellsAValueNotTaken()
    {
        FileIo.SaveSettings();
        Assert.Equal(Shell.DefaultPeekStep, Shell.PeekStep);
        // Edited by hand: peekstep 2, and a value paging cannot have
        var text = SettingsFileText().Replace("peekstep=" + Shell.DefaultPeekStep, "peekstep=2")
            .Replace("paging=true", "paging=often");
        FileIo.WriteSettingsFile(text);
        File.WriteAllText(Path.Combine(_data, ShellRegisters.FileName), "kept\tyes\n");
        var (output, errors, _, _) = Run("reload\n");
        Assert.Equal(2, Shell.PeekStep);
        Assert.Equal("yes", ShellRegisters.Get("kept"));
        Assert.Contains(Lang.T("Settings and registers read again"), output);
        Assert.Contains("paging", errors);
        Assert.Contains("often", errors);
        Assert.DoesNotContain("peekstep", errors);
    }

    [Fact]
    public void Reload_TakesNothingAfterIt()
    {
        var (_, errors, _, _) = Run("reload now\n");
        Assert.Contains(Lang.T("reload takes nothing after it"), errors);
    }

    [Fact]
    public void About_WritesTheBeeTheVersionAndWhereToReadMore_AndTheLicense()
    {
        var (output, errors, _, _) = Run("about\n");
        Assert.Equal(string.Empty, errors);
        var version = DialogText.ApplicationName + " " + DialogText.ApplicationVersion + " " + DialogText.ApplicationBy;
        Assert.StartsWith(@" ._\ /_.   ___ ___ ___ _    ___ _  _ ___" + "\n", output);
        // (the commands in a column, as help shows them)
        Assert.Contains("|___/___|___|____|___|_|\\_|___|\n" + version + "\n" +
                        "help           " + Lang.T("List commands") + "\n" +
                        "help -t text   " + Lang.T("Search all help text") + "\n" +
                        "about license  " + Lang.T("Show license") + "\n" +
                        "exit           " + Lang.T("Leave Beeline") +
                        "\nSee all features, tutorials, and specifications in\nthe accompanying Markdown and PDF guides.\n", output);
        Assert.EndsWith("Markdown and PDF guides.\n", output);
        // (the commands used the most are at the top of help now)
        Assert.DoesNotContain(Lang.T("The commands used the most:"), output);
        // The screen is 79 columns
        Assert.All(output.TrimEnd('\n').Split('\n'), line => Assert.True(TextMetrics.WidthOf(line) <= 79, line));
        (output, _, _, _) = Run("about license\n");
        Assert.Contains("MIT", output);
        (_, errors, _, _) = Run("about more\n");
        Assert.Contains(Lang.T("Give nothing, or license: about license"), errors);
        Assert.Equal("about license", Tab(Completion(), "about l"));
    }

    [Fact]
    public void HelpT_FindsEachRowOnce_TheShortFormsToo()
    {
        var (output, errors, _, _) = Run("help -t hotlist\n");
        Assert.Equal(string.Empty, errors);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, @"  hot +hotlist: "));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, @"  hotlist filter text "));
        Assert.DoesNotContain(Lang.T("Short forms:"), output);
    }

    // The commands of the rows help shows, in order (the first word of each row, up to two blanks)
    private List<string> HelpCommands(string typed) =>
        [.. Run("help " + typed + "\n").Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(row => row.Trim().Split("  ")[0])];

    [Fact]
    public void Help_WithAShortForm_ShowsItsRow_ThenTheRowsOfTheCommandItRuns()
    {
        // A short form alone, and in a row of several ("h, hist", "^, _", "!!, !n" for !3)
        Assert.Equal(["c", "retype [file|n] [+line|from-to]", "retype ... text", "retype: Shift+Enter"], HelpCommands("c"));
        Assert.Equal(["h, hist", "history [-l] [-s] [-f] [-n]", "history filter text"], HelpCommands("hist"));
        Assert.Equal(HelpCommands("hist"), HelpCommands("h"));
        Assert.Equal("!!, !n", HelpCommands("!3")[0]);
        Assert.Equal(["U", "redo [n]"], HelpCommands("U"));
        // Only the rows of what it runs: x is clip lines ... cut, ^ peek top, . the row that names it
        Assert.Equal(["x", "clip lines ... cut"], HelpCommands("x"));
        Assert.Equal(["^, _", "peek [f] top|middle|bottom|n%"], HelpCommands("^"));
        Assert.Equal(["+, ++, -, --", "+ n, - n, ++ n, -- n", "peek [file|n] +|++|-|--"], HelpCommands("++"));
        // (and the other short forms that start with the sign: /text for /)
        Assert.Equal(["/, ?", "/text"], HelpCommands("/"));
        Assert.Equal([".", "peek, ."], HelpCommands("."));
        Assert.Equal(["i", "input before"], HelpCommands("i"));
        // One that runs no command of its own: its row alone
        Assert.Equal(["@"], HelpCommands("@"));
        Assert.Equal(["a%+6"], HelpCommands("a%+6"));
        Assert.Equal(["l"], HelpCommands("l"));
        // (the commands that start with a line together, as before; a capital that is no letter, unknown)
        Assert.Contains("+12 text", HelpCommands("+12"));
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "G"), Run("help G\n").Errors);
    }

    [Theory]
    [InlineData("set peekstep=2")]
    [InlineData("set peekstep = 2")]
    [InlineData("set peekstep 2")]
    public void Set_TakesNameEqualsValue_AsInTheSettingsFile(string line)
    {
        FileIo.SaveSettings();
        var (output, errors, _, _) = Run(line + "\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  peekstep = 2", output);
    }

    // ---- Review: registers read again by their text, a file that cannot be read, lines kept

    // A shell to run commands in one by one, and what it writes
    private (ShellSession Session, StringWriter Output, StringWriter Errors) Session()
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        return (new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false), output, errors);
    }

    [WindowsFact]
    public void Registers_AFileThatCannotBeReadForAMoment_IsNotWrittenOver_Windows()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\nb\ttwo\n");
        var (session, _, errors) = Session();
        ShellRegisters.Load();
        File.WriteAllText(file, "a\tone\nb\ttwo\nc\tthree\n");
        // Another program has the file open, as while it saves it
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(ShellRegisters.Refresh());
            Assert.Equal("one", ShellRegisters.Get("a"));
        }

        // Read again now: nothing lost
        session.Execute("reg d four");
        Assert.Equal(string.Empty, errors.ToString());
        Assert.Equal("a\tone\nb\ttwo\nc\tthree\nd\tfour\n", File.ReadAllText(file));
    }

    [WindowsFact]
    public void Registers_NeverReadAtTheStart_AreNotWrittenOverTheFile_Windows()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\n");
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ShellRegisters.Load();
            ShellRegisters.Set("b", "two");
            Assert.NotEqual(DialogText.Success, ShellRegisters.Save());
        }

        Assert.Equal("a\tone\n", File.ReadAllText(file));
    }

    [UnixFact]
    public void Registers_AFileThatCannotBeRead_IsNotWrittenOver_Unix()
    {
        if (!OperatingSystem.IsWindows())
        {
            var file = Path.Combine(_data, ShellRegisters.FileName);
            File.WriteAllText(file, "a\tone\n");
            File.SetUnixFileMode(file, UnixFileMode.None);
            try
            {
                // (as root every file can be read: nothing to try then)
                if (Environment.UserName == "root") return;
                ShellRegisters.Load();
                ShellRegisters.Set("b", "two");
                Assert.NotEqual(DialogText.Success, ShellRegisters.Save());
            }
            finally
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            Assert.Equal("a\tone\n", File.ReadAllText(file));
        }
    }

    [Fact]
    public void Registers_LinesThatAreNotRegisters_AreKeptInTheFile()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\nmistyped line\n2b\tbad name\n");
        var (session, output, _) = Session();
        ShellRegisters.Load();
        session.Execute("reg c three");
        Assert.Equal("mistyped line\n2b\tbad name\na\tone\nc\tthree\n", File.ReadAllText(file));
        session.Execute("reg");
        Assert.Contains(Lang.F("({0} lines of {1} are not registers: a name, a tab, and the value)", 2,
            ShellRegisters.FileName), output.ToString());
    }

    [Fact]
    public void Registers_AChangeOfTheSameSizeAndTime_IsSeen()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\n");
        ShellRegisters.Load();
        var time = File.GetLastWriteTimeUtc(file);
        File.WriteAllText(file, "a\ttwo\n");
        File.SetLastWriteTimeUtc(file, time);
        Assert.True(ShellRegisters.Refresh());
        Assert.Equal("two", ShellRegisters.Get("a"));
    }

    [Fact]
    public void Tab_AfterADollar_UsesTheFileEditedByHand()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\n");
        ShellRegisters.Load();
        File.WriteAllText(file, "a\tone\nnotes\t" + In("work") + "\n");
        Assert.Equal("cd $notes", Tab(Completion(), "cd $no"));
    }

    [Fact]
    public void Reload_ASettingsFileWithNoSettings_ChangesNothing()
    {
        FileIo.SaveSettings();
        var before = FileIo.SettingsText().Split('\n').Skip(1).ToList();
        FileIo.WriteSettingsFile("; nothing here\n");
        var (output, errors, _, _) = Run("reload\n");
        Assert.Contains(Lang.F("{0} has no settings: settings unchanged", FileIo.SettingsFileName), errors);
        Assert.DoesNotContain(Lang.T("Settings and registers read again"), output);
        Assert.Equal(before, [.. FileIo.SettingsText().Split('\n').Skip(1)]);
    }

    [Fact]
    public void Ls_LeavesOutHiddenFiles_AndLsDashALists_Them()
    {
        // (a "." starts the name of a hidden file on every system)
        File.WriteAllText(In("work", ".board.txt"), "x");
        var (output, errors, _, _) = Run("ls\n");
        Assert.Equal(string.Empty, errors);
        Assert.DoesNotContain(".board.txt", output);
        (output, _, _, _) = Run("ls -a\nls -a Draft\n");
        Assert.Contains(".board.txt", output);
        Assert.Contains(In("work", "Draft") + "\n", output);
    }

    // ---- $clip: the text clip copied last, as a register

    [Fact]
    public void ClipVariable_PutsInTheLinesCopied_WithInsertAndChange()
    {
        File.WriteAllText(In("work", "lines.md"), "one\ntwo\nthree\nfour\n");
        File.WriteAllText(In("work", "plan.md"), "a\nb\n");
        var (output, errors, _, _) = Run("clip lines lines.md 2-3\ninsert plan.md bottom $clip\n" +
                                         "change plan.md +1 $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("two\nthree\nb\ntwo\nthree\n", File.ReadAllText(In("work", "plan.md")));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "plan.md"), 3, 4), output);
    }

    [Fact]
    public void ClipVariable_TheTextOfAWholeFile_PutsInItsLines()
    {
        File.WriteAllText(In("work", "plan.md"), "a\n");
        var (_, errors, _, _) = Run("clip text Ending.md\ninsert plan.md top $clip\nclip name plot.md\n" +
                                    "insert plan.md bottom See $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("End\na\nSee plot.md\n", File.ReadAllText(In("work", "plan.md")));
    }

    [Fact]
    public void ClipVariable_AsAPath_AndInClipAgain()
    {
        var sent = Clipboard();
        var (output, errors, _, _) = Run("clip Ending.md\npeek $clip\nclip $clip\n", clipboard: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  End", output);
        Assert.Equal(new[] { In("work", "Ending.md"), In("work", "Ending.md") }, sent);
    }

    [Fact]
    public void ClipVariable_NothingCopied_OrLinesWhereOneLineGoes_IsTold()
    {
        var (_, errors, code, _) = Run("insert plot.md bottom $clip\n");
        Assert.Contains(Lang.T("Nothing copied yet: clip copies a text for $clip"), errors);
        Assert.Equal(1, code);
        Assert.Equal("Plot\n", File.ReadAllText(In("work", "plot.md")));

        File.WriteAllText(In("work", "lines.md"), "one\ntwo\n");
        (_, errors, _, _) = Run("clip text lines.md\ncd $clip\nreg note $clip\n");
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        Assert.Contains(Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", "clip"), errors);
        // (a register keeps lines)
        Assert.Equal("one\ntwo", ShellRegisters.Get("note"));
        // ($$clip is the text "$clip")
        (_, errors, _, _) = Run("insert plot.md bottom $$clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Plot\n$clip\n", File.ReadAllText(In("work", "plot.md")));
    }

    [Fact]
    public void ClipVariable_IsNoRegister_ToSetOrTakeAway_AndIsNotWritten()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "clip\tfrom the file\n");
        ShellRegisters.Load();
        Assert.Null(ShellRegisters.Get("clip"));
        var (output, errors, _, _) = Run("reg clip something\nreg -d clip\nclip name plot.md\nreg clip\nreg\nreg a one\n");
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.T("$clip is the text clip copied last: it cannot be set or taken away"), errors);
        Assert.Contains("plot.md\n", output);
        Assert.Contains("  $clip " + Lang.F("{0}  (the last clip)", "plot.md"), output);
        // (the line of the file is kept as it was, $clip is not written)
        Assert.Equal("clip\tfrom the file\na\tone\n", File.ReadAllText(file));
    }

    [Fact]
    public void ClipVariable_InTheList_ShowsTheFirstLineAndHowMany()
    {
        File.WriteAllText(In("work", "lines.md"), new string('x', 60) + "\ntwo\n");
        var (output, _, _, _) = Run("clip text lines.md\nreg\n");
        Assert.Contains("  $clip " + Lang.F("{0}  ({1} lines, the last clip)", new string('x', 40) + "...", 2), output);
        // ($clip is under the names set by Beeline, after the registers)
        Assert.Contains(Lang.T("Set by Beeline:"), output);
        File.WriteAllText(In("work", "lines.md"), "one.\ntwo\n");
        (output, _, _, _) = Run("clip text lines.md\nreg\nhelp $clip\n");
        Assert.Contains("  $clip " + Lang.F("{0}  ({1} lines, the last clip)", "one. ...", 2), output);
        Assert.Contains("clip ... $clip", output);
    }

    [Fact]
    public void Tab_AfterADollar_OffersClip_OnceSomethingIsCopied()
    {
        Assert.Equal("insert plot.md top $cl", Tab(Completion(), "insert plot.md top $cl"));
        ShellRegisters.Clip = "x";
        Assert.Equal("insert plot.md top $clip", Tab(Completion(), "insert plot.md top $cl"));
    }

    [Theory]
    [InlineData("a $clip b", true)]
    [InlineData("a $CLIP", true)]
    [InlineData("a \"$clip/x\"", true)]
    [InlineData("a $$clip", false)]
    [InlineData("a $clips", false)]
    [InlineData("a clip", false)]
    public void Mentions_FindsDollarClip_AsExpandDoes(string line, bool expected)
    {
        Assert.Equal(expected, ShellRegisters.Mentions(line, ShellRegisters.ClipName));
    }

    [Theory]
    [InlineData("a\nb\n", "x\ny", 2, "a\nx\ny\nb\n", 2)]
    // (each line break starts a line: a blank line at the end of $clip is put in)
    [InlineData("a\nb\n", "x\ny\n", 9, "a\nb\nx\ny\n\n", 3)]
    [InlineData("", "x\r\ny", 1, "x\ny\n", 1)]
    public void WithLinesAt_ATextOfLines_PutsInEachLine(string text, string line, int at, string expected, int number)
    {
        Assert.Equal((expected, number), ShellSession.WithLinesAt(text, ShellSession.LinesPutIn(line), at - 1));
    }

    [Fact]
    public void ARowNotInTheList_OfOneRow_IsToldAsOneRow()
    {
        var (_, errors, _, _) = Run("peek plot.md\nopen 3\nreg x #2\nls\nopen 9\n");
        Assert.Contains(Lang.F("No row {0}: the last list has 1 row", 3), errors);
        Assert.Contains(Lang.F("No row {0}: the last list has 1 row", 2), errors);
        // (ls: the rows of the folder of the tests, more than one)
        var rows = new DirectoryInfo(In("work")).EnumerateFileSystemInfos()
            .Count(entry => !FileOperations.IsHidden(entry));
        Assert.Contains(Lang.F("No row {0}: the last list has {1} rows", 9, rows), errors);
    }

    // ---- Tab: the files changed last first, and patterns

    // A folder "tabs" with a.md, b.md, c.md, Beeline-v151.md, notes-151.md, .h151, and the folders sub1 and sub2
    private void TabFolder()
    {
        Directory.CreateDirectory(In("work", "tabs", "sub1"));
        Directory.CreateDirectory(In("work", "tabs", "sub2"));
        foreach (var name in new[] { "a.md", "b.md", "c.md", "Beeline-v151.md", "notes-151.md", ".h151" })
            File.WriteAllText(In("work", "tabs", name), "x\n");
        File.WriteAllText(In("work", "tabs", "sub2", "x.md"), "x\n");
    }

    [Fact]
    public void Tab_WithNothingTyped_OffersTheFilesOpenedLastFirst()
    {
        TabFolder();
        FileHistory.Add(In("work", "tabs", "a.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "tabs", "c.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Add(In("work", "plot.md"), new DateTime(2026, 11, 13, 11, 0, 0));
        FileHistory.Save();
        var completion = Completion();
        // c.md changed last, then a.md; then the others by name (plot.md is in another directory)
        Assert.Equal("open tabs/c.md", Tab(completion, "open tabs/"));
        Assert.Equal("open tabs/a.md", Tab(completion, "open tabs/", true, true));
        Assert.Equal("open tabs/b.md", Tab(completion, "open tabs/", true, true, true));
        // A letter typed: by name, as before
        Assert.Equal("open tabs/a.md", Tab(completion, "open tabs/", true, true));
        Assert.Equal("peek tabs/b.md", Tab(Completion(), "peek tabs/b"));
        // In the directory the shell is in
        Assert.Equal("open plot.md", Tab(Completion(), "open "));
    }

    [Fact]
    public void Tab_ADirectoryWithNothingTyped_OffersThoseOfTheFilesOpenedLastFirst()
    {
        TabFolder();
        FileHistory.Add(In("work", "tabs", "sub2", "x.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Save();
        Assert.Equal("cd tabs/sub2/", Tab(Completion(), "cd tabs/"));
        Assert.Equal("cd tabs/", Tab(Completion(), "cd "));
    }

    [Fact]
    public void Tab_TheFilesOpenedLastFirst_CanBeTurnedOff()
    {
        TabFolder();
        FileHistory.Add(In("work", "tabs", "c.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Save();
        FileIo.SaveSettings();
        Run("set recentfirst false\n");
        Assert.False(Shell.RecentFirst);
        Assert.Equal("open tabs/a.md", Tab(Completion(), "open tabs/"));
    }

    [Fact]
    public void Tab_APatternWithStarOrQuestionMark_CompletesTheNamesItFits()
    {
        TabFolder();
        var completion = Completion();
        Assert.Equal("open tabs/Beeline-v151.md", Tab(completion, "open tabs/*151*"));
        Assert.Equal("open tabs/notes-151.md", Tab(completion, "open tabs/*151*", true, true));
        // After the last: the pattern as typed (a hidden name only for a pattern that starts with ".")
        Assert.Equal("open tabs/*151*", Tab(completion, "open tabs/*151*", true, true, true));
        Assert.Equal("open tabs/a.md", Tab(Completion(), "open tabs/?.MD"));
        Assert.Equal("open tabs/.h151", Tab(Completion(), "open tabs/.*1"));
        Assert.Equal("cd tabs/sub1/", Tab(Completion(), "cd tabs/*1"));
        Assert.Equal("open *151*", Tab(Completion(), "open *151*"));
    }

    // ---- lines: lines copied or cut to another file

    private string Text(string name) => File.ReadAllText(In("work", name));

    [Fact]
    public void Lines_CopiesLinesToAnotherFile_AtThePlace()
    {
        File.WriteAllText(In("work", "notes.md"), "one\ntwo\nthree\nfour\n");
        File.WriteAllText(In("work", "plan.md"), "# Plan\n\n- a\n\n## Done\n\n- b\n");
        var (output, errors, _, _) = Run("lines notes.md 2-3 > plan.md bottom\nlines notes.md 1 > plan.md top copy\n" +
                                         "lines notes.md +3 9 > plan.md Done\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\nthree\nfour\n", Text("notes.md"));
        Assert.Equal("one\n# Plan\n\n- a\n\n## Done\n\nthree\nfour\n- b\ntwo\nthree\n", Text("plan.md"));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "plan.md"), 8, 9), output);
    }

    [Fact]
    public void Lines_Cut_MovesTheLines_ByNumberOrText()
    {
        File.WriteAllText(In("work", "todo.md"), "- [ ] Buy milk\n- [ ] Call Anna\n- [ ] Write\n");
        File.WriteAllText(In("work", "done.md"), "# Done\n\n- x\n");
        var (output, errors, _, _) = Run("lines todo.md \"Call Anna\" > done.md Done+ cut\nlines todo.md 1,2 > done.md +1 CUT\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("", Text("todo.md"));
        Assert.Equal("- [ ] Buy milk\n- [ ] Write\n# Done\n\n- x\n- [ ] Call Anna\n", Text("done.md"));
        Assert.Contains(Lang.F("{0}: line {1} taken out", In("work", "todo.md"), 2), output);
        Assert.Contains(Lang.F("{0}: {1} lines taken out", In("work", "todo.md"), 2), output);
        // The other file is the last list, at the lines put in
        var copied = Run("lines done.md 1-2 > todo.md top\n").Session;
        Assert.Equal(In("work", "todo.md"), copied.LastList.Single().Path);
        Assert.Equal((1, 1), copied.LastList.Single().At);
    }

    [Fact]
    public void Lines_AHeadingNamedCut_InQuotes_IsThePlace()
    {
        File.WriteAllText(In("work", "notes.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "plan.md"), "# Cut\n\n- a\n");
        var (_, errors, _, _) = Run("lines notes.md 1 > plan.md \"Cut\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\n", Text("notes.md"));
        Assert.Equal("# Cut\n\none\n- a\n", Text("plan.md"));
    }

    [Fact]
    public void Lines_TellsWhatItCannotDo_AndChangesNothing()
    {
        File.WriteAllText(In("work", "notes.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "plan.md"), "# Plan\n");
        var (_, errors, code, _) = Run("lines notes.md 1 plan.md bottom\nlines notes.md 1 > notes.md top cut\n" +
                                       "lines notes.md 9 > plan.md top\nlines notes.md 1 > plan.md Nowhere cut\n" +
                                       "lines notes.md 1 > nothing.md top\nlines notes.md 1 3 > plan.md top\n" +
                                       "lines notes.md 1 > plan.md\n");
        Assert.Equal(7, errors.TrimEnd('\n').Split('\n').Count(line => !line.StartsWith("  ")));
        Assert.Contains(Lang.T("The lines are in that file already: shift moves lines in a file"), errors);
        Assert.Equal(1, code);
        Assert.Equal("one\ntwo\n", Text("notes.md"));
        Assert.Equal("# Plan\n", Text("plan.md"));
    }

    [Fact]
    public void Lines_KeepsTheLineEndingsOfEachFile_AndNeverLogsTheText()
    {
        File.WriteAllText(In("work", "notes.md"), "zebrawords one\r\nzebrawords two\r\n");
        File.WriteAllText(In("work", "plan.md"), "a\nb");
        var (_, errors, _, _) = Run("lines notes.md 1 > plan.md bottom cut\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("zebrawords two\r\n", Text("notes.md"));
        Assert.Equal("a\nb\nzebrawords one", Text("plan.md"));
        Assert.DoesNotContain(EventLog.All, line => line.Contains("zebrawords"));
    }

    [Fact]
    public void Tab_AfterLines_CompletesTheOtherFile_ThePlace_AndCut()
    {
        File.WriteAllText(In("work", "plan.md"), "# Plan\n\n## Done later\n");
        var completion = Completion();
        Assert.Equal("lines plot.md", Tab(completion, "lines plo"));
        Assert.Equal("lines plot.md 1 > plan.md", Tab(Completion(), "lines plot.md 1 > pla"));
        Assert.Equal("lines plot.md 1 > plan.md bottom", Tab(Completion(), "lines plot.md 1 > plan.md bo"));
        Assert.Equal("lines plot.md 1 > plan.md \"Done later\"", Tab(Completion(), "lines plot.md 1 > plan.md Do"));
        Assert.Equal("lines plot.md 1 > plan.md top cut", Tab(Completion(), "lines plot.md 1 > plan.md top cu"));
    }

    [Theory]
    [InlineData("a\nb\n", 1, "a\nx\ny\nb\n", 2)]
    [InlineData("a\nb", 2, "a\nb\nx\ny", 3)]
    [InlineData("", 0, "x\ny\n", 1)]
    public void WithLinesAt_PutsInTheLines(string text, int position, string expected, int line)
    {
        Assert.Equal((expected, line), ShellSession.WithLinesAt(text, ["x", "y"], position));
    }

    [Theory]
    [InlineData("a\nb\nc\n", new[] { 2 }, "a\nc\n")]
    [InlineData("a\nb\nc", new[] { 1, 3 }, "b")]
    [InlineData("a\n", new[] { 1 }, "")]
    public void WithoutLines_TakesOutTheLines(string text, int[] taken, string expected)
    {
        Assert.Equal(expected, ShellSession.WithoutLines(text, taken));
    }

    // ---- Lists by name ("-l": full paths), and info keeps the last list

    [Fact]
    public void TheLists_ShowNames_TheFolderOfANameTwice_AndFullPathsWithDashL()
    {
        Directory.CreateDirectory(In("work", "novel"));
        File.WriteAllText(In("work", "novel", "plot.md"), "x\n");
        FileHistory.Add(In("work", "gone.md"), new DateTime(2026, 11, 13, 8, 0, 0));
        FileHistory.Add(In("work", "plot.md"), new DateTime(2026, 11, 13, 8, 30, 0));
        FileHistory.Add(In("work", "Ending.md"), new DateTime(2026, 11, 13, 9, 30, 0));
        FileHistory.Add(In("work", "novel", "plot.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Save();

        var (output, errors, _, _) = Run("hist\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  plot.md (work)", output);
        Assert.Contains("  plot.md (novel)", output);
        Assert.Contains("  gone.md " + DialogText.FavoriteMissing, output);
        (output, _, _, _) = Run("hist -l\nrecent\n");
        Assert.Contains("  " + In("work", "novel", "plot.md") + "  2026-11-13 10:00\n", output);
        // The dates lined up after the names
        Assert.Matches("\n  2  Ending.md {2,}2026-11-13 09:30\n", output);
        Assert.Matches("\n  1  plot.md \\(novel\\) {2,}2026-11-13 10:00\n", output);
    }

    [Fact]
    public void Info_KeepsTheLastList()
    {
        var (output, errors, _, session) = Run("ls\ninfo 4\ninfo 3\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work", "Ending.md"), output);
        Assert.Equal(4, session.LastList.Count);
    }

    [Fact]
    public void Tab_AfterTheLists_CompletesDashL()
    {
        Assert.Equal("hist -l", Tab(Completion(), "hist -"));
    }

    // ---- Review of 1.5.1

    [Fact]
    public void ClipVariable_KeepsBlankLinesAndBlanksAtItsEnd()
    {
        File.WriteAllText(In("work", "src.md"), "a\nb\n\n\nc\nRoses are red,  \nViolets  \n");
        File.WriteAllText(In("work", "dst.md"), "x\n");
        var (_, errors, _, _) = Run("clip lines src.md 2-4\ninsert dst.md bottom $clip\nclip lines src.md 6-7\n" +
                                    "insert dst.md bottom $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("x\nb\n\n\nRoses are red,  \nViolets  \n", Text("dst.md"));
    }

    [Fact]
    public void ClipVariable_ABlankLineOrEmpty_NeverMakesChangeDelete()
    {
        File.WriteAllText(In("work", "src.md"), "a\n\n\nb\n");
        File.WriteAllText(In("work", "blank.md"), "\n");
        File.WriteAllText(In("work", "dst.md"), "x\ny\nz\n");
        // Two blank lines: line 2 becomes two blank lines
        var (_, errors, _, _) = Run("clip lines src.md 2-3\nchange dst.md 2 $clip\n", yes: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("x\n\n\nz\n", Text("dst.md"));
        // The text of a file of one blank line is empty: refused, nothing deleted
        (_, errors, _, _) = Run("clip text blank.md\nchange dst.md 1 $clip\n", yes: true);
        Assert.Contains(Lang.T("$clip is empty: change would delete the lines"), errors);
        Assert.Equal("x\n\n\nz\n", Text("dst.md"));
    }

    [Fact]
    public void ClipVariable_TheTextOfAFileOfOneLine_IsOneLine()
    {
        File.WriteAllText(In("work", "one.txt"), "Draft\n");
        var (output, errors, _, _) = Run("clip text one.txt\ncd $clip\nreg\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  $clip " + Lang.F("{0}  (the last clip)", "Draft"), output);
    }

    // What help shows at a terminal "width" columns wide, tall enough for all of it on one page: the rows broken as the
    // window breaks them
    private string HelpAt(int width, string typed = "help")
    {
        var keys = new Queue<ConsoleKeyInfo>(LineKeys(typed + "<CR>exit<CR>"));
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => (width, 10000)
        };
        session.ReadLinesWith(() => keys.Dequeue(), () => width);
        Shell.Run(session);
        return output.ToString().Replace("\r\n", "\n");
    }

    [Fact]
    public void Help_FitsTheScreen_TheTextsBrokenUnderTheirColumn()
    {
        foreach (var width in new[] { 80, 60 })
        {
            foreach (var typed in new[] { "help", "help lines", "help -t start" })
            {
                var shown = HelpAt(width, typed);
                // (the lines of the prompt left out: the line editor scrolls the line typed sideways)
                Assert.All(shown.Split('\n').Where(line => !line.Contains('\r')), line => Assert.True(TextMetrics.WidthOf(line) < width, line));
            }
        }

        Assert.Contains("lines [file|n] lines > file|n place", HelpAt(80, "help lines"));
        // (p/ alone, and with a text: the row of p/text)
        Assert.Contains("p/text", HelpAt(80, "help p/"));
        Assert.Contains("p/text", HelpAt(80, "help p/storm"));
        // A text that goes on, under its column
        var lines = HelpAt(80).Split('\n');
        var at = Array.FindIndex(lines, line => line.StartsWith("  print [lines|@] ", StringComparison.Ordinal));
        var column = lines[at].IndexOf(Lang.T("Print the line you are at, or lines of $file (p 4-6): a plain print, not a peek")[..5], StringComparison.Ordinal);
        Assert.True(column > 20, lines[at]);
        Assert.Equal(new string(' ', column), lines[at + 1][..column]);
        Assert.NotEqual(' ', lines[at + 1][column]);
        // To a file, $out and clip a row is one line, however long
        Assert.Contains(Run("help\n").Output.Split('\n'), line => TextMetrics.WidthOf(line) > 79);
    }

    // Two files whose names differ only in letter case, where the file system tells them apart (Linux); false
    // where it does not (Windows, macOS)
    private bool TwoNamesByCase(string folder)
    {
        File.WriteAllText(In("work", folder, "Notes.md"), "upper\n");
        File.WriteAllText(In("work", folder, "notes.md"), "lower\n");
        return Directory.GetFiles(In("work", folder)).Length == 2;
    }

    [Fact]
    public void Tab_TheFilesOpenedLast_ByTheLetterCaseOfTheFileSystem()
    {
        Directory.CreateDirectory(In("work", "case"));
        if (!TwoNamesByCase("case")) return;
        FileHistory.Add(In("work", "case", "notes.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Save();
        Assert.Equal("open case/notes.md", Tab(Completion(), "open case/"));
        Assert.Equal("open case/Notes.md", Tab(Completion(), "open case/", true, true));
    }

    [Fact]
    public void Lines_TwoNamesByLetterCase_AreTwoFilesOnlyWhereTheFileSystemSaysSo()
    {
        Directory.CreateDirectory(In("work", "case"));
        var two = TwoNamesByCase("case");
        // (cut: within one file it is refused, so the test tells whether the two names are one file)
        var (_, errors, _, _) = Run("lines case/Notes.md 1 > case/notes.md bottom cut\n");
        if (two)
        {
            Assert.Equal(string.Empty, errors);
            Assert.Equal("lower\nupper\n", Text(Path.Combine("case", "notes.md")));
        }
        else
        {
            Assert.Contains(Lang.T("The lines are in that file already: shift moves lines in a file"), errors);
        }
    }

    [UnixFact]
    public void OnLinuxAndMacOS_APatternThatFitsNothing_CompletesAName()
    {
        Directory.CreateDirectory(In("work", "marks"));
        File.WriteAllText(In("work", "marks", "notes?.md"), "x\n");
        Assert.Equal("open marks/notes?.md", Tab(Completion(), "open marks/notes?"));
    }

    [UnixFact]
    public void OnLinuxAndMacOS_ALinkToAFileThatIsGone_IsMissing_AndLinesFollowsALink()
    {
        File.WriteAllText(In("work", "gone.md"), "x\n");
        File.CreateSymbolicLink(In("work", "link.md"), In("work", "gone.md"));
        File.Delete(In("work", "gone.md"));
        FileHistory.Add(In("work", "link.md"), DateTime.UtcNow);
        FileHistory.Save();
        var (output, _, _, _) = Run("hist\n");
        Assert.Contains("link.md " + DialogText.FavoriteMissing, output);

        File.WriteAllText(In("work", "real.md"), "a\nb\n");
        File.CreateSymbolicLink(In("work", "alias.md"), In("work", "real.md"));
        var (_, errors, _, _) = Run("lines real.md 1 > alias.md bottom cut\n");
        Assert.Contains(Lang.T("The lines are in that file already: shift moves lines in a file"), errors);
        Assert.Equal("a\nb\n", Text("real.md"));
    }

    // ---- lines: start, end, unstart, unend, replace

    [Theory]
    [InlineData("This is some task", "start", "Remember this:", false, "", "Remember this: This is some task")]
    [InlineData("Buy milk", "start", "- [ ] ", true, "", "- [ ] Buy milk")]
    [InlineData("x = 1", "end", ";", true, "", "x = 1;")]
    [InlineData("A task", "end", "(by Friday)", false, "", "A task (by Friday)")]
    [InlineData("   ", "start", "-", false, "", "   ")]
    [InlineData("Remember this: A task", "unstart", "Remember this:", false, "", "A task")]
    [InlineData("- [ ] Buy milk", "unstart", "- [ ] ", true, "", "Buy milk")]
    [InlineData("Other line", "unstart", "Remember this:", false, "", "Other line")]
    [InlineData("A task (by Friday)", "unend", "(by Friday)", false, "", "A task")]
    [InlineData("a draft, a Draft", "replace", "draft", false, "final", "a final, a Draft")]
    [InlineData("one two", "replace", " two", false, "", "one")]
    [InlineData("one two", "remove", " two", false, "", "one")]
    public void EditedLine_PutsInTakesOffOrReplaces(string line, string kind, string text, bool exact, string with,
        string expected)
    {
        Assert.Equal(expected, ShellSession.EditedLine(line, kind, text, exact, with));
    }

    [Fact]
    public void Lines_StartEndAndBack_WorkOnTheLinesPicked_AndKeepTheRest()
    {
        File.WriteAllText(In("work", "todo.md"), "This is some task, I need to complete\r\n\r\nBuy milk\r\nCall Anna\r\n");
        var (output, errors, _, session) = Run("lines todo.md 1 start Remember this:\nlines todo.md 1-4 end \"!\"\n" +
                                               "lines todo.md \"Buy milk\" start \"- [ ] \"\n");
        Assert.Equal(string.Empty, errors);
        // (the blank line left as it is; the line endings of the file kept)
        Assert.Equal("Remember this: This is some task, I need to complete!\r\n\r\n- [ ] Buy milk!\r\nCall Anna!\r\n",
            Text("todo.md"));
        Assert.Contains(Lang.F("{0}: {1} lines changed", In("work", "todo.md"), 3), output);
        Assert.Contains(Lang.F("{0}: line {1} changed", In("work", "todo.md"), 3), output);
        Assert.Equal(3, session.LastList.Single().At?.Line);

        (output, errors, _, _) = Run("lines todo.md 1 unstart Remember this:\nlines todo.md 1-4 unend \"!\"\n" +
                                     "lines todo.md 1-4 unend \"!\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("This is some task, I need to complete\r\n\r\n- [ ] Buy milk\r\nCall Anna\r\n", Text("todo.md"));
        Assert.Contains(Lang.F("Nothing changed: no line ends with {0}", "!"), output);
    }

    [Fact]
    public void Lines_Replace_ChangesATextInTheLinesOnly()
    {
        File.WriteAllText(In("work", "notes.md"), "a draft\nthe draft\nmy draft\n");
        var (output, errors, _, _) = Run("lines notes.md 1-2 replace draft \"final text\"\nlines notes.md +3 1 replace my \"\"\n" +
                                         "lines notes.md 1-3 replace nothing x\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a final text\nthe final text\n draft\n", Text("notes.md"));
        Assert.Contains(Lang.F("Nothing changed: no line has {0} in it", "nothing"), output);
    }

    [Fact]
    public void Lines_ATextWithAnArrowOrAWordOfTheCommands_IsText_AndRegistersAreTheirValue()
    {
        File.WriteAllText(In("work", "notes.md"), "quote\nline\n");
        var (_, errors, _, _) = Run("lines notes.md 1 start >\nreg note Buy more ink\nlines notes.md 2 end $note\n" +
                                    "lines notes.md 2 end start\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("> quote\nline Buy more ink start\n", Text("notes.md"));
    }

    [Fact]
    public void Lines_WhatCannotBeDone_IsTold_AndChangesNothing()
    {
        File.WriteAllText(In("work", "notes.md"), "one\ntwo\n");
        var (_, errors, code, _) = Run("lines notes.md 1 start\nlines notes.md 1 replace x\nlines notes.md 9 end x\n" +
                                       "lines notes.md 1 middle x\nlines notes.md 1 start \"\"\n");
        Assert.Equal(5, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Equal(1, code);
        Assert.Equal("one\ntwo\n", Text("notes.md"));
    }

    [Theory]
    [InlineData("todo.md 4 > plan.md top", 2, -1)]
    [InlineData("todo.md +4 3 > plan.md top", 3, -1)]
    [InlineData("todo.md 4 start x", -1, 2)]
    [InlineData("todo.md +4 3 END x", -1, 3)]
    [InlineData("todo.md 4 end >", -1, 2)]
    [InlineData("todo.md 4 middle x", -1, -1)]
    public void LinesForm_TellsACopyFromAnEdit(string argument, int arrow, int edit)
    {
        Assert.Equal((arrow, edit), ShellSession.LinesForm(ShellSession.Words(argument)));
    }

    [Fact]
    public void Tab_AfterTheLinesOfLines_CompletesWhatIsDone()
    {
        Assert.Equal("lines plot.md 1 start", Tab(Completion(), "lines plot.md 1 st"));
        Assert.Equal("lines plot.md +1 2 unend", Tab(Completion(), "lines plot.md +1 2 une"));
        Assert.Equal("lines plot.md 1 replace", Tab(Completion(), "lines plot.md 1 rep"));
    }

    // ---- Line numbers: clip lines takes the lines as lines and shift do; peek alone takes "40" as how many

    [Fact]
    public void ClipLines_TakesTheLinesAsLinesDoes_AndPeekTheFirstOnes()
    {
        File.WriteAllText(In("work", "five.md"), "one\ntwo\nthree\nfour\nfive\n");
        var sent = Clipboard();
        var (output, errors, _, _) = Run("clip lines five.md 2\nclip lines five.md 1,3-4\nclip lines five.md four\n" +
                                         "clip lines five.md +2 2\npeek five.md 2\n", clipboard: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal(new[] { "two", "one\nthree\nfour", "four", "two\nthree" }, sent);
        Assert.Contains(Lang.F("Line {0} of {1}", 2, In("work", "five.md")), output);
        Assert.Contains(Lang.F("Lines {0} of {1}", "1,3,4", In("work", "five.md")), output);
        // peek: the first 2 lines
        Assert.Contains("five.md\n  1  one\n  2  two\n", output);
    }

    [Fact]
    public void Tab_AfterLsDashAAndDashL_CompletesTheDirectory()
    {
        Assert.Equal("ls -a -l Draft/", Tab(Completion(), "ls -a -l Dr"));
    }

    [Fact]
    public void CopyRenameAndMove_PutTheFileInTheLatestFiles_ButNotADirectory()
    {
        Directory.CreateDirectory(In("work", "drafts"));
        // A file duplicated, and the copy renamed: the copy by its new name is the newest
        var (output, errors, _, _) = Run("copy plot.md .\nrename plot-copy.md plan.md\nrecent\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "plan.md"), FileHistory.Items[0].Path);
        Assert.DoesNotContain(FileHistory.Items, entry => entry.Path == In("work", "plot-copy.md"));
        Assert.Contains("  1  plan.md  ", output);
        (_, errors, _, _) = Run("copy plot.md drafts\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "drafts", "plot.md"), FileHistory.Items[0].Path);
        (_, errors, _, _) = Run("move plan.md drafts\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "drafts", "plan.md"), FileHistory.Items[0].Path);
        Assert.DoesNotContain(FileHistory.Items, entry => entry.Path == In("work", "plan.md"));
        // A directory copied or renamed is not a latest file
        var count = FileHistory.Items.Count;
        (_, errors, _, _) = Run("copy drafts .\nrename drafts old\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(count, FileHistory.Items.Count);
        Assert.Equal(In("work", "old", "plan.md"), FileHistory.Items[0].Path);
        // Not copied (a file of that name is there): not put in the list
        (_, errors, _, _) = Run("copy plot.md old\ncopy plot.md old\n");
        Assert.NotEmpty(errors);
        Assert.Single(FileHistory.Items, entry => entry.Path == In("work", "old", "plot.md"));
    }

    [Fact]
    public void New_PutsTheFileInTheLatestFiles()
    {
        var (output, errors, _, _) = Run("new fresh\nrecent\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "fresh.md"), FileHistory.Items[0].Path);
        Assert.Contains("  1  fresh.md  ", output);
        // A name that is taken: not made, and not put in the list
        (_, errors, _, _) = Run("new plot.md\n");
        Assert.NotEmpty(errors);
        Assert.DoesNotContain(FileHistory.Items, entry => entry.Path == In("work", "plot.md"));
    }

    // ---- again, !3, !!: the commands typed, listed and run again

    [Theory]
    [InlineData("!!", 1)]
    [InlineData("!3", 3)]
    [InlineData("again 12", 12)]
    [InlineData("AGAIN 2", 2)]
    [InlineData("again x", 0)]
    [InlineData("again", null)]
    [InlineData("again filter lines", null)]
    [InlineData("!x", null)]
    [InlineData("ls", null)]
    public void AgainNumber_TellsTheCommandALineRunsAgain(string line, int? expected)
    {
        Assert.Equal(expected, ShellSession.AgainNumber(line));
    }

    [Fact]
    public void Again_ListsTheCommands_AndRunsOneByItsNumber()
    {
        CommandHistory.Clear();
        CommandHistory.Add("peek plot.md");
        CommandHistory.Add("pwd");
        try
        {
            var (output, errors, _, session) = Run("ls\nagain\nagain 2\n!!\nagain x\n!9\n");
            Assert.Contains("  1  pwd\n  2  peek plot.md\n", output);
            // Written out, then run: peek shows plot.md, and pwd the directory
            Assert.Contains("peek plot.md\n  1  Plot\n", output);
            Assert.Contains("pwd\n" + In("work") + "\n", output);
            Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
            Assert.Contains(Lang.F("No command {0}: {1} are kept (again lists them)", 9, 2), errors);
            // From a file nothing is kept: the numbers stay
            Assert.Equal(["pwd", "peek plot.md"], CommandHistory.Of());
            // "again" does not take the place of the last list (peek did)
            Assert.Equal(In("work", "plot.md"), session.LastList.Single().Path);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Again_TheCommandsTypedAtThePrompt_AreKept_AndAgainItselfIsNot()
    {
        CommandHistory.Clear();
        try
        {
            var (output, _, _, _) = Run("pwd\npeek plot.md\n!2\nagain\n", terminal: true);
            Assert.Equal(["pwd", "peek plot.md"], CommandHistory.Of());
            Assert.Contains("  1  pwd\n  2  peek plot.md\n", output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Again_TheShellKeepsFiftyCommands()
    {
        CommandHistory.Clear();
        try
        {
            for (var i = 0; i < 60; i++) CommandHistory.Add("cmd " + i);
            Assert.Equal(CommandHistory.ShellMaxCount, CommandHistory.Of().Count);
            Assert.Equal("cmd 59", CommandHistory.Of()[0]);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Tab_AfterABangOrAgain_PutsTheCommandOnTheLine()
    {
        CommandHistory.Clear();
        CommandHistory.Add("lines todo.md 4 start Note:");
        CommandHistory.Add("pwd");
        try
        {
            Assert.Equal("lines todo.md 4 start Note:", Tab(Completion(), "!2"));
            Assert.Equal("pwd", Tab(Completion(), "!!"));
            Assert.Equal("pwd", Tab(Completion(), "again 1"));
            Assert.Equal("!7", Tab(Completion(), "!7"));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- The names set by Beeline: $pwd, $file, $date, $time, $now

    [Fact]
    public void Pwd_IsTheDirectoryOfTheShell_InPathsAndInText()
    {
        var (_, errors, _, _) = Run("cd Draft\ninsert ../plot.md bottom Here: $pwd\ncopy ../Ending.md $pwd\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Plot\nHere: " + In("work", "Draft") + "\n", Text("plot.md"));
        Assert.True(File.Exists(In("work", "Draft", "Ending.md")));
    }

    [Fact]
    public void File_IsTheFileTheLastCommandWorkedOn_NotARowOfAList()
    {
        var (_, errors, _, _) = Run("insert plot.md bottom $file\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"),
            errors);
        Assert.Equal("Plot\n", Text("plot.md"));
        (_, errors, _, _) = Run("peek plot.md\ninsert $file bottom one\nls\nhist\ninsert $file bottom two\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Plot\none\ntwo\n", Text("plot.md"));
    }

    [Fact]
    public void DateTimeAndNow_AreTheTimeNow_InIso()
    {
        ShellRegisters.Clock = () => new DateTime(2026, 11, 15, 14, 5, 33);
        try
        {
            var (_, errors, _, _) = Run("insert plot.md bottom $date | $time | $now | $$date\n");
            Assert.Equal(string.Empty, errors);
            Assert.Equal("Plot\n2026-11-15 | 14:05 | 2026-11-15 14:05:33 | $date\n", Text("plot.md"));
        }
        finally
        {
            ShellRegisters.Clock = () => DateTime.UtcNow;
        }
    }

    [Fact]
    public void TheNamesSetByBeeline_AreNoRegisters_AndRegListsThem()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "date\tfrom the file\nnote\tBuy ink\n");
        ShellRegisters.Load();
        var (output, errors, _, _) = Run("reg pwd x\nreg -d date\nreg -d now\nreg\nreg pwd\n");
        Assert.Equal(3, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "pwd"), errors);
        Assert.Contains("  $note Buy ink\n", output);
        Assert.Contains(Lang.T("Set by Beeline:") + "\n", output);
        Assert.Contains("  $pwd  " + In("work") + "\n", output);
        Assert.DoesNotContain("  $file ", output);
        Assert.DoesNotContain("from the file\n" + Lang.T("Set by Beeline:"), output);
        Assert.EndsWith(In("work") + "\n", output);
        // (the line of the file is kept as it was, and not used)
        Assert.Equal("date\tfrom the file\nnote\tBuy ink\n", File.ReadAllText(file));
    }

    [Fact]
    public void Tab_AfterADollar_OffersTheNamesSetByBeeline_ThatHaveAValue()
    {
        // (a shell: $pwd is its directory)
        Run("pwd\n");
        Assert.Equal("cd $pwd", Tab(Completion(), "cd $pw"));
        Assert.Equal("insert plot.md top $now", Tab(Completion(), "insert plot.md top $no"));
        Assert.Equal("open $fi", Tab(Completion(), "open $fi"));
    }

    [Fact]
    public void Find_TakesStarAndQuestionMark_InTheNameAndInTheText()
    {
        File.WriteAllText(In("work", "Beeline-v151.md"), "The storm came at night.\nA quiet day.\n");
        File.WriteAllText(In("work", "notes-151.txt"), "Storms and nights\n");
        var (output, errors, _, _) = Run("find *151*\nfind -t storm*night\nfind *.md -t st?rm came\nfind -t qu?et\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  Beeline-v151.md\n", output);
        Assert.Contains("  notes-151.txt\n", output);
        Assert.Contains("Beeline-v151.md:1  The storm came at night.\n", output);
        Assert.Contains("notes-151.txt:1  Storms and nights\n", output);
        Assert.Contains("Beeline-v151.md:2  A quiet day.\n", output);
        // (found once, by "storm*night": "*.md -t" does not search the text file)
        Assert.Equal(2, output.Split("notes-151.txt:1").Length);
    }

    // ---- peek +, ++, -, --: the window of the last peek moved

    [Fact]
    public void Peek_PlusAndMinus_MoveTheWindowOfTheLastPeek()
    {
        // (steps of 5 and 10, set)
        Shell.PeekStep = 5;
        Shell.PeekBigStep = 10;
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        var (output, errors, _, session) = Run("peek long.md\npeek 1 +\npeek +\npeek ++\npeek -\npeek --\n");
        Assert.Equal(string.Empty, errors);
        // 1-20, then 6-25, 11-30, 21-40, 16-35, 6-25
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[] { (1, 20), (6, 25), (11, 30), (21, 40), (16, 35), (6, 25) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 60)), windows);
        // "open 1" opens the file at the top of the window
        Assert.Equal((6, 1), session.LastList.Single().At);
    }

    [Fact]
    public void Peek_Plus_KeepsTheSizeOfTheWindow_AndStopsAtTheEnds()
    {
        Shell.PeekStep = 5;
        Shell.PeekBigStep = 10;
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        var (output, _, _, _) = Run("peek long.md +40 10\npeek ++\npeek ++\npeek ++\npeek -- \npeek long.md --\n");
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[]
        {
            Lang.F("(lines {0}-{1} of {2})", 40, 49, 60), Lang.F("(lines {0}-{1} of {2})", 50, 59, 60),
            Lang.F("(lines {0}-{1} of {2})", 51, 60, 60), Lang.F("(lines {0}-{1} of {2})", 51, 60, 60),
            Lang.F("(lines {0}-{1} of {2})", 41, 50, 60), Lang.F("(lines {0}-{1} of {2})", 31, 40, 60)
        }, windows);
    }

    [Fact]
    public void Peek_Plus_WithNoFilePeekedYet_IsTold_AndAnotherFileStartsAtTheTop()
    {
        Shell.PeekStep = 5;
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        var (output, errors, _, _) = Run("peek +\npeek plot.md\npeek long.md +\n");
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 6, 25, 60), output);
    }

    [Fact]
    public void Peek_Steps_AreOneAndFive_AndCanBeSet_AndReset()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        FileIo.SaveSettings();
        var (output, errors, _, _) = Run("peek long.md +1 5\npeek +\npeek ++\npeek -\nhelp peek\n");
        Assert.Equal(string.Empty, errors);
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        // 1-5, then 1 down, 5 down, 1 up
        Assert.Equal(new[] { (1, 5), (2, 6), (7, 11), (6, 10) }.Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 60)),
            windows);
        Assert.Contains(Lang.F("Show 1 line further down (++: {0}), or up (-, --)", 5), output);

        (output, errors, _, _) = Run("set peekstep 3\nset peekbigstep 0\npeek long.md +1 5\npeek +\nhelp peek\n");
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 4, 8, 60), output);
        Assert.Contains(Lang.F("Show {0} lines further down (++: {1}), or up (-, --)", 3, 5), output);
        Assert.NotEqual(string.Empty, errors);
        Assert.Equal(3, Shell.PeekStep);
        Assert.Equal(5, Shell.PeekBigStep);
        Assert.Equal("3", FileIo.ParseSettings(SettingsFileText())["peekstep"]);

        Run("reset\n", yes: true);
        Assert.Equal(1, Shell.PeekStep);
        Assert.Equal(5, Shell.PeekBigStep);
    }

    [Fact]
    public void Peek_PlusAndMinusAlone_AreStepsOfTheLastPeek()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        var (output, errors, _, _) = Run("+\npeek long.md +40 10\n+\n++\ninsert long.md +50 new\n+\n-\n--\nhelp +\n");
        // "+" before a peek: as "peek +"
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[] { (40, 49, 60), (41, 50, 60), (46, 55, 60), (47, 56, 61), (46, 55, 61), (41, 50, 61) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, w.Item3)), windows);
        // help + tells of peek
        Assert.Contains("peek [file|n] +|++|-|--", output);
    }

    // ---- $peek: the lines the last peek showed

    [Fact]
    public void PeekVariable_PutsTheLinesShownInAnotherFile()
    {
        File.WriteAllText(In("work", "notes.md"), "one\ntwo\nthree\nfour\n");
        File.WriteAllText(In("work", "plan.md"), "# Plan\n");
        var (output, errors, _, _) = Run("insert plan.md bottom $peek\npeek notes.md 2-3\ninsert plan.md bottom $peek\n" +
                                         "+\nchange plan.md +1 $peek\ncd $peek\nreg\nreg peek x\n");
        Assert.Contains(Lang.T("Nothing peeked yet: peek shows lines for $peek"), errors);
        Assert.Contains(Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", "peek"), errors);
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "peek"), errors);
        Assert.Equal(3, errors.TrimEnd('\n').Split('\n').Length);
        // Lines 2-3, then (+) lines 3-4 in place of the heading
        Assert.Equal("three\nfour\ntwo\nthree\n", Text("plan.md"));
        Assert.Contains("  $peek " + Lang.F("{0}  ({1} lines, the last peek)", "three ...", 2), output);
    }

    [Fact]
    public void PeekVariable_OfOneLine_GoesWhereALineGoes_AndTabOffersIt()
    {
        File.WriteAllText(In("work", "notes.md"), "Draft\nother\n");
        var (_, errors, _, _) = Run("peek notes.md 1\ncd $peek\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("insert plot.md top $peek", Tab(Completion(), "insert plot.md top $pe"));
    }

    // ---- Registers of several lines: reg name = / +=, lines ... > $name, >> $name

    [Fact]
    public void Registers_OfSeveralLines_AreKeptInTheFile_AsLinesStartingWithATab()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "docs\tC:\\Writing\\docs\n\tnot of a register\n");
        ShellRegisters.Load();
        Assert.Equal("C:\\Writing\\docs\nnot of a register", ShellRegisters.Get("docs"));
        ShellRegisters.Set("notes", "one\n\n\ttabbed\nlast");
        ShellRegisters.Set("docs", "C:\\Writing\\docs");
        Assert.Equal(DialogText.Success, ShellRegisters.Save());
        Assert.Equal("docs\tC:\\Writing\\docs\nnotes\tone\n\t\n\t\ttabbed\n\tlast\n", File.ReadAllText(file));
        ShellRegisters.Load();
        Assert.Equal("one\n\n\ttabbed\nlast", ShellRegisters.Get("notes"));
        // A line with a tab first and no register before it: kept as it is
        File.WriteAllText(file, "\tlost line\na\tone\n");
        ShellRegisters.Load();
        Assert.Equal(1, ShellRegisters.Skipped);
        Assert.Equal("one", ShellRegisters.Get("a"));
    }

    [Fact]
    public void Reg_EqualsAndPlusEquals_CollectLines()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\nfour\n");
        File.WriteAllText(In("work", "plan.md"), "# Plan\n");
        var (output, errors, _, _) = Run("reg notes = First idea\npeek a.md 2-3\nreg notes += $peek\nreg notes += Last\n" +
                                         "insert plan.md bottom $notes\ncd $notes\nreg\nreg x =\n");
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", "notes"), errors);
        Assert.Equal("First idea\ntwo\nthree\nLast", ShellRegisters.Get("notes"));
        Assert.Equal("# Plan\nFirst idea\ntwo\nthree\nLast\n", Text("plan.md"));
        Assert.Contains("  $notes " + Lang.F("{0}  ({1} lines)", "First idea ...", 4), output);
    }

    [Fact]
    public void Lines_IntoARegister_SetAddAndCut()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\nfour\n");
        File.WriteAllText(In("work", "b.md"), "b1\nb2\n");
        var (output, errors, _, _) = Run("lines a.md 2-3 > $notes\nlines b.md 1 >> $notes\nlines a.md 4 >> $notes cut\n" +
                                         "lines a.md 1 >> b.md bottom\n");
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        Assert.Contains(Lang.T(">> adds lines to a register: lines notes.md 4-6 >> $notes"), errors);
        Assert.Equal("two\nthree\nb1\nfour", ShellRegisters.Get("notes"));
        Assert.Equal("one\ntwo\nthree\n", Text("a.md"));
        Assert.Contains(Lang.F("{0} lines kept in ${1}", 2, "notes"), output);
        Assert.Contains(Lang.F("Line {0} added to ${1}", 1, "notes"), output);
        // > sets it again; a register holding a path, with a place after it, is still the file
        Run("reg plan " + In("work", "b.md") + "\nlines a.md 1 > $notes\nlines a.md 3 > $plan top\n");
        Assert.Equal("one", ShellRegisters.Get("notes"));
        Assert.Equal("three\nb1\nb2\n", Text("b.md"));
    }

    // ---- run $name, run file: the commands of a register or a file

    [Fact]
    public void Run_TheCommandsOfARegister_WithANameKeptForWhenTheyRun()
    {
        File.WriteAllText(In("work", "log.md"), "# Log\n");
        ShellRegisters.Clock = () => new DateTime(2026, 11, 15, 14, 5, 33);
        try
        {
            var (output, errors, _, _) = Run("reg tidy = insert log.md bottom $$date Tidied\nreg tidy += peek log.md\n" +
                                             "run $tidy\n");
            Assert.Equal(string.Empty, errors);
            Assert.Equal("insert log.md bottom $date Tidied\npeek log.md", ShellRegisters.Get("tidy"));
            Assert.Equal("# Log\n2026-11-15 Tidied\n", Text("log.md"));
            // Each command written out, then run
            Assert.Contains("insert log.md bottom $date Tidied\n", output);
            Assert.Contains("peek log.md\n  1  # Log\n  2  2026-11-15 Tidied\n", output);
        }
        finally
        {
            ShellRegisters.Clock = () => DateTime.UtcNow;
        }
    }

    [Fact]
    public void Run_StopsAtTheFirstCommandThatFails()
    {
        File.WriteAllText(In("work", "log.md"), "# Log\n");
        var (_, errors, code, _) = Run("reg bad = peek nothing.md\nreg bad += insert log.md bottom never\nrun $bad\n");
        Assert.Contains(Lang.F("run stopped at line {0} of {1}: {2}", 1, "$bad", "peek nothing.md"), errors);
        Assert.Equal("# Log\n", Text("log.md"));
        Assert.Equal(1, code);
    }

    [Fact]
    public void Run_AFile_WithComments_AndARegisterInIt()
    {
        File.WriteAllText(In("work", "log.md"), "# Log\n");
        File.WriteAllText(In("work", "weekly.txt"), "# The weekly tidy\n\ninsert log.md bottom from the file\nrun $more\n");
        var (_, errors, _, _) = Run("reg more = insert log.md bottom from the register\nrun weekly.txt\n# a comment typed\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Log\nfrom the file\nfrom the register\n", Text("log.md"));
    }

    [Fact]
    public void Run_ARegisterThatRunsItself_IsStopped_AndWhatCannotBeRunIsTold()
    {
        var (_, errors, _, _) = Run("reg loop = run $$loop\nrun $loop\nrun\nrun $nothing\nrun nothing.txt\nrun Draft\n");
        Assert.Contains(Lang.F("run is {0} deep: a register or file that runs itself is stopped", 10), errors);
        Assert.Contains(Lang.T("Give a register or a file: run $tidy, run tidy.txt"), errors);
        Assert.Contains(Lang.F("No register named {0} (reg lists them)", "nothing"), errors);
        Assert.Contains(Lang.F("Not a file: {0}", In("work", "Draft")), errors);
    }

    [Fact]
    public void Run_IsKeptForAgain_NotTheCommandsItRuns()
    {
        CommandHistory.Clear();
        try
        {
            Run("reg two = pwd\nreg two += ls\nrun $two\n", terminal: true);
            Assert.Equal(["run $two", "reg two += ls", "reg two = pwd"], CommandHistory.Of());
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- Review of 1.5.2

    [Fact]
    public void Registers_ALineThatIsNoRegister_StartingWithATab_StaysOutOfTheRegisters()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "\tstray line\nb\tvalue\n");
        ShellRegisters.Load();
        Run("reg c = hello\n");
        ShellRegisters.Load();
        Assert.Equal("hello", ShellRegisters.Get("c"));
        Assert.Equal("value", ShellRegisters.Get("b"));
        Assert.Equal(1, ShellRegisters.Skipped);
        Assert.Equal("\tstray line\nb\tvalue\nc\thello\n", File.ReadAllText(file));
    }

    [WindowsFact]
    public void Registers_UnreadableAtTheStart_AChangeIsWrittenWithThoseOfTheFile_Windows()
    {
        var file = Path.Combine(_data, ShellRegisters.FileName);
        File.WriteAllText(file, "a\tone\n");
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) ShellRegisters.Load();
        ShellRegisters.Set("b", "two");
        Assert.Equal(DialogText.Success, ShellRegisters.Save());
        Assert.Equal("a\tone\nb\ttwo\n", File.ReadAllText(file));
    }

    [Fact]
    public void Reg_PlusEquals_OnAnEmptyRegister_AndAnEmptyPeek()
    {
        File.WriteAllText(In("work", "a.md"), "one\n\nthree\n");
        var (_, errors, _, _) = Run("reg x = \"\"\nreg x += first\npeek a.md +2 1\nreg notes = top\nreg notes += $peek\n" +
                                    "reg notes += end\nreg y +=\n");
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        Assert.Equal("first", ShellRegisters.Get("x"));
        Assert.Equal("top\n\nend", ShellRegisters.Get("notes"));
    }

    [Fact]
    public void Run_AgainInARun_IsNotRun()
    {
        File.WriteAllText(In("work", "a.md"), "one\n");
        CommandHistory.Clear();
        try
        {
            var (_, errors, _, _) = Run("reg r = lines a.md 1 start X\nreg r += !!\nrun $r\n", terminal: true);
            Assert.Equal("X one\n", Text("a.md"));
            Assert.Contains(Lang.T("again, !n and !! are refused in a run: it would repeat itself"), errors);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Run_AFileByAName_PutsTheNameIn()
    {
        Directory.CreateDirectory(In("work", "sub dir"));
        File.WriteAllText(In("work", "sub dir", "t.txt"), "insert ../log.md bottom ran\n");
        File.WriteAllText(In("work", "log.md"), "# Log\n");
        var (_, errors, _, _) = Run("reg d = sub dir\ncd $d\nrun $pwd/t.txt\npeek t.txt\nrun $file\nrun \"" +
                                    In("work", "sub dir", "t.txt") + "\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Log\nran\nran\nran\n", Text("log.md"));
    }

    [Fact]
    public void Run_AFileWithCrlfAndAByteOrderMark()
    {
        File.WriteAllText(In("work", "log.md"), "# Log\n");
        File.WriteAllBytes(In("work", "w.txt"),
        [
            .. System.Text.Encoding.UTF8.GetPreamble()
,
            .. System.Text.Encoding.UTF8.GetBytes("# weekly\r\ninsert log.md bottom one\r\n\r\ninsert log.md bottom two\r\n"),
        ]);
        var (_, errors, _, _) = Run("run w.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Log\none\ntwo\n", Text("log.md"));
    }

    [Fact]
    public void Lines_IntoARegisterThatHoldsAPath_IsRefused_AndAMultiLineRegisterChangesLines()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
        var (_, errors, _, _) = Run("reg plan " + In("work", "plot.md") + "\nlines a.md 1 > $plan\nlines a.md 1 >> $plan\n" +
                                    "lines a.md 2-3 > $more\nchange a.md +1 $more\n");
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.F("${0} holds a path: give the place in that file (> ${0} bottom), or reg -d {0} first", "plan"),
            errors);
        Assert.Equal(In("work", "plot.md"), ShellRegisters.Get("plan"));
        Assert.Equal("two\nthree\ntwo\nthree\n", Text("a.md"));
    }

    [Fact]
    public void Peek_StepsAlone_TakeANumberOrNothing_AndStopAtTheEnds()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("+ x\npeek a.md 1\n-\n--\npeek a.md +2147483647\n+\npeek plot.md -\n");
        Assert.Contains(Lang.F("{0} takes a number of steps, or nothing: {0} 20", "+"), errors);
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        // - and -- at the top: line 1; a peek past the end shows nothing, but is the window: + from it is the last
        // line; another file: its top
        Assert.Equal(new[] { (1, 1, 3), (1, 1, 3), (1, 1, 3), (3, 3, 3), (1, 1, 1) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, w.Item3)), windows);
    }

    [Fact]
    public void Peek_Steps_FromTheSettingsFile_AFaultyValueIsTheDefault()
    {
        Assert.Equal(1, Shell.ParsePeekStep("0", 1));
        Assert.Equal(5, Shell.ParsePeekStep("1001", 5));
        Assert.Equal(5, Shell.ParsePeekStep("x", 5));
        Assert.Equal(5, Shell.ParsePeekStep(null, 5));
        Assert.Equal(1000, Shell.ParsePeekStep(" 1000 ", 5));
    }

    [Fact]
    public void Again_TheMessagesOfNumbersNotKept()
    {
        CommandHistory.Clear();
        CommandHistory.Add("pwd");
        try
        {
            var (_, errors, _, _) = Run("!0\n!5\n");
            Assert.Contains(Lang.F("No command {0}: 1 is kept (again lists it)", 0), errors);
            Assert.Contains(Lang.F("No command {0}: 1 is kept (again lists it)", 5), errors);
            CommandHistory.Clear();
            (_, errors, _, _) = Run("!!\n");
            Assert.Contains(Lang.T("No commands typed: in a script they are not kept"), errors);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Help_OfPeekVariableAndBang_AndListsAndFindWithDashL()
    {
        File.WriteAllText(In("work", ".hidden.md"), "plot here\n");
        if (OperatingSystem.IsWindows()) File.SetAttributes(In("work", ".hidden.md"), FileAttributes.Hidden);
        var (output, errors, _, _) = Run("help $peek\nhelp !!\nhelp !3\nls -l -a\nfind -l -t Plot\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("peek [file|n] +|++|-|--", output);
        Assert.Contains("again [n]", output);
        Assert.Contains("  " + In("work", ".hidden.md") + "\n", output);
        Assert.Contains(In("work", "plot.md") + ":1  Plot", output);
    }

    [Fact]
    public void Tab_AfterRun_AndRegName()
    {
        Assert.Equal("run plot.md", Tab(Completion(), "run plo"));
        Assert.Equal("reg notes +=", Tab(Completion(), "reg notes +"));
    }

    // ---- A filter of the history (1.5.3)

    [Fact]
    public void HistFilter_ShowsTheFilesWithTheText_NumberedAsTheWholeHistory()
    {
        Run("new chapter-1\nnew notes\nnew chapter-2.typ\n");
        var (output, errors, _, session) = Run("hist filter CHAPTER\n");
        Assert.Equal(string.Empty, errors);
        var lines = output.TrimEnd('\n').Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("  1  chapter-2.typ", lines[0]);
        Assert.StartsWith("  3  chapter-1.md", lines[1]);
        // The last list is the whole history: row 2 is notes.md
        Assert.Equal(3, session.LastList.Count);
        Assert.Equal(In("work", "notes.md"), session.LastList[1].Path);
        (output, _, _, _) = Run("hist filter *.typ\nhist -l filter notes\nhist filter nothing\n");
        Assert.Contains("  1  chapter-2.typ", output);
        Assert.Contains("  2  " + In("work", "notes.md") + "  ", output);
        Assert.DoesNotContain("chapter-1.md", output);
        Assert.Contains(Lang.F("No files with {0} in them", "nothing"), output);
        (_, errors, _, _) = Run("hist filter\nrecent filter x\n");
        Assert.Contains(Lang.T("Give a text: hist filter draft (or *.md)"), errors);
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -s sizes, -f folder/name, -n by name, -p peeks)", "filter x"), errors);
    }

    [Fact]
    public void HotFilter_ShowsTheDirectoriesWithTheText()
    {
        foreach (var name in new[] { "novel", "notes", "site" }) Directory.CreateDirectory(In("work", name));
        var (output, errors, _, session) = Run("hot add novel\nhot add notes\nhot add site\nhot filter no*\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  " + In("work", "novel") + "/\n  2  " + In("work", "notes") + "/\n", output);
        Assert.DoesNotContain(In("work", "site") + "/", output);
        Assert.Equal(3, session.LastList.Count);
        (output, _, _, _) = Run("hot filter SITE\nhot filter nothing\n");
        Assert.Contains("  3  " + In("work", "site") + "/\n", output);
        Assert.Contains(Lang.F("No directories with {0} in them", "nothing"), output);
        (_, errors, _, _) = Run("hot filter\n");
        Assert.Contains(Lang.T("Give a text: hot filter notes"), errors);
        Assert.Equal("hot filter", Tab(Completion(), "hot fi"));
        Assert.Equal("hist filter", Tab(Completion(), "hist fi"));
        Assert.Equal("hist -l filter", Tab(Completion(), "hist -l fi"));
    }

    [Fact]
    public void DotAndPeekAlone_ShowTheLastPeekAgain_AsTheFileIsNow()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\nfour\nfive\n");
        var (output, errors, _, session) = Run(".\npeek a.md +2 2\nchange a.md +2 TWO\n.\ninsert a.md top zero\npeek\n. 3\n");
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Contains(Lang.T(". takes nothing after it: . alone shows the last peek again"), errors);
        // The same window (lines 2-3), read again: after the change, and after a line put in above it
        Assert.Contains("  2  TWO\n  3  three\n(lines 2-3 of 5)", output);
        Assert.Contains("  2  one\n  3  TWO\n(lines 2-3 of 6)", output);
        Assert.Equal("one\nTWO", ShellRegisters.Peek);
        Assert.Equal((2, 1), session.LastList.Single().At);
        Assert.Contains("peek, .", Run("help .\n").Output);
    }

    [Fact]
    public void AutoPeek_ShowsTheWindowAgain_AfterACommandChangedItsFile()
    {
        try
        {
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
            File.WriteAllText(In("work", "b.md"), "x\n");
            var (output, errors, _, _) = Run("peek a.md 1-2\ninsert b.md bottom y\nchange a.md +1 ONE\nls\n");
            Assert.Equal(string.Empty, errors);
            var again = Lang.F("(peek again: {0})", "a.md");
            // Once: after the change of a.md, not after b.md was changed, nor after ls
            Assert.Single(output.Split('\n'), line => line == again);
            Assert.Contains(again + "\n  1  ONE\n  2  two\n", output);
            // Off: not shown again
            Shell.AutoPeek = false;
            (output, _, _, _) = Run("peek a.md 1-2\nchange a.md +1 one\n");
            Assert.DoesNotContain(again, output);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void Peek_TopMiddleBottomPercentAndALine_KeepTheSizeOfTheWindow()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "line " + i + "\n")));
        var (output, errors, _, _) = Run("peek long.md 10-12\npeek bottom\npeek top\npeek middle\npeek 50%\n" +
                                               "peek +40\npeek long.md 90%\npeek 100%\npeek 0%\n");
        Assert.Equal(string.Empty, errors);
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[] { (10, 12), (98, 100), (1, 3), (49, 51), (50, 52), (40, 42), (90, 92), (98, 100), (1, 3) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 100)), windows);
        Assert.Equal((98, 1), Run("peek long.md 10-12\npeek bottom\n").Session.LastList.Single().At);
        // Another file: the window of 20 lines
        File.WriteAllText(In("work", "b.md"), string.Concat(Enumerable.Range(1, 50).Select(i => "b " + i + "\n")));
        (output, _, _, _) = Run("peek b.md bottom\n");
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 31, 50, 50), output);
        // Not a place: told
        (_, errors, _, _) = Run("peek long.md 101%\n");
        Assert.Contains(Lang.F("Not lines: {0} (as 40, 100-120, or +100 30)", "101%"), errors);
    }

    [Fact]
    public void PeekAll_ShowsTheWholeFile_AndKeepsTheWindowAsItWas()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "line " + i + "\n")));
        // A window of 3 lines at 40: all shows the whole file, then "." and "+" go on from the window at 40
        var (output, errors, _, _) = Run("peek long.md 40-42\npeek all\n.\n+\npeek long.md all\n++\n");
        Assert.Equal(string.Empty, errors);
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[] { (40, 42), (1, 100), (40, 42), (41, 43), (1, 100), (46, 48) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 100)), windows);
        Assert.Contains("    1  line 1\n", output);
        Assert.Contains("  100  line 100\n", output);
        // $peek: the whole file; the file at its top ("open 1")
        (output, _, _, var session) = Run("peek long.md 40-42\npeek all\necho $peek\n");
        Assert.Contains("line 1\nline 2\n", output);
        Assert.Null(session.LastList.Single().At);
        // A file not peeked before: the window at its top, of peeklines lines (+ goes on from line 1)
        File.WriteAllText(In("work", "b.md"), string.Concat(Enumerable.Range(1, 50).Select(i => "b " + i + "\n")));
        (output, _, _, _) = Run("peek long.md 10-14\npeek b.md all\n+\n");
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 2, 21, 50), output);
        // With the markers: the top and the end of the file
        Shell.Markers = true;
        try
        {
            (output, _, _, _) = Run("peek b.md all\n");
            Assert.Contains(ShellSession.TopMarker + "b.md\n", output);
            Assert.Contains(ShellSession.EndMarker + Lang.F("lines {0}-{1} of {2}", 1, 50, 50), output);
        }
        finally
        {
            Shell.Markers = false;
        }

        // Alone before any peek: told; a file named "all" alone is that file
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), Run("peek all\n").Errors);
        File.WriteAllText(In("work", "all"), "the file\n");
        // (a place alone is a place in the file peeked last: the file named so, with a path)
        Assert.DoesNotContain("the file", Run("peek b.md\npeek all\n").Output);
        Assert.Contains("  1  the file\n", Run("peek b.md\npeek ./all\n").Output);
        Assert.Equal("peek plot.md all", Tab(Completion(), "peek plot.md al"));
        Assert.Contains("peek [file|n] all", Run("help peek\n").Output);
    }

    [Fact]
    public void Peek_StepsWithANumber_MoveAsManySteps()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "line " + i + "\n")));
        var (output, errors, _, _) = Run("peek long.md 10-12\n+ 20\n- 5\n++ 3\n-- 2\n+ 1000\n");
        Assert.Equal(string.Empty, errors);
        var windows = output.Split('\n').Where(l => l.StartsWith('(')).ToList();
        Assert.Equal(new[] { (10, 12), (30, 32), (25, 27), (40, 42), (30, 32), (98, 100) }
            .Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 100)), windows);
        (_, errors, _, _) = Run("++ 0\n-- -2\n");
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
    }

    [Fact]
    public void Peek_APlaceAlone_BeforeAnyPeek_IsTold_AndAFileNamedPlusANumberIsPeeked()
    {
        var (_, errors, _, _) = Run("peek bottom\npeek +40\n");
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        File.WriteAllText(In("work", "+40"), "the file\n");
        File.WriteAllText(In("work", "a.md"), "a\n");
        var (output, _, _, _) = Run("peek a.md\npeek +40\n");
        Assert.Contains("  1  the file\n", output);
        Assert.Contains("+ n, - n, ++ n, -- n", Run("help +\n").Output);
        Assert.Equal("peek bottom", Tab(Completion(), "peek bo"));
        Assert.Equal("peek plot.md middle", Tab(Completion(), "peek plot.md mi"));
    }

    [Fact]
    public void AgainFilter_ShowsTheCommandsWithTheText_WithTheirNumbers()
    {
        CommandHistory.Clear();
        foreach (var command in new[] { "lines a.md 1 start X", "pwd", "peek plot.md", "lines b.md 2 end Y" })
            CommandHistory.Add(command);
        try
        {
            var (output, errors, _, _) = Run("again filter LINES\nagain filter peek*\nagain filter nothing\nagain filter\n");
            Assert.Contains("  1  lines b.md 2 end Y\n  4  lines a.md 1 start X\n", output);
            Assert.Contains("  2  peek plot.md\n", output);
            Assert.DoesNotContain("  3  pwd", output);
            Assert.Contains(Lang.F("No commands with {0} in them", "nothing"), output);
            Assert.Contains(Lang.T("Give a text: again filter lines (or lines*)"), errors);
            Assert.Equal("again filter", Tab(Completion(), "again fi"));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- Review of 1.5.3

    [Fact]
    public void AutoPeek_LeavesTheLastListFileAndPeekOfTheCommand()
    {
        try
        {
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
            File.WriteAllText(In("work", "b.md"), "x\n");
            var (output, errors, _, session) = Run("peek a.md 1-2\nlines a.md 1 > b.md bottom cut\n");
            Assert.Equal(string.Empty, errors);
            Assert.Contains(Lang.F("(peek again: {0})", "a.md"), output);
            // The last list and $file are those of lines: b.md, at the line put in; $peek is still the peek
            Assert.Equal(In("work", "b.md"), session.LastList.Single().Path);
            Assert.Equal(In("work", "b.md"), session.WorkedFile);
            Assert.Equal("one\ntwo", ShellRegisters.Peek);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void AutoPeek_AFileShorterThanTheWindow_ShowsItsLastLines_Once()
    {
        try
        {
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "a.md"), string.Concat(Enumerable.Range(1, 10).Select(i => "line " + i + "\n")));
            var (output, errors, _, _) = Run("peek a.md +8 3\nchange a.md 3-10\nls\npwd\nopen 2\n", yes: true);
            var again = Lang.F("(peek again: {0})", "a.md");
            Assert.Single(output.Split('\n'), line => line == again);
            // The window as large as before, at the end of the shorter file
            Assert.Contains(again + "\n  1  line 1\n  2  line 2\n(lines 1-2 of 2)", output);
            Assert.DoesNotContain(Lang.F("No row {0}: the last list has 1 row", 2), errors);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void Peek_APlace_KeepsTheSizeOfTheWindow_OnAShortFile()
    {
        // The window of 20 lines put at the top of a 5-line file stays 20 lines: with the file grown, "." shows 20
        File.WriteAllText(In("work", "f.md"), "1\n2\n3\n4\n5\n");
        File.WriteAllText(In("work", "g.md"), string.Concat(Enumerable.Range(6, 25).Select(i => i + "\n")));
        var (output, errors, _, _) = Run("peek f.md\npeek top\nlines g.md 1-25 > f.md bottom\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 1, 5, 5), output);
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 1, 20, 30), output);
        // A 2-line window at the bottom of a 3-line file
        File.WriteAllText(In("work", "s.md"), "a\nb\nc\n");
        (output, _, _, _) = Run("peek s.md +2 2\npeek bottom\n");
        Assert.Contains(Lang.F("(lines {0}-{1} of {2})", 2, 3, 3), output);
    }

    [Fact]
    public void Peek_FollowsItsFile_WhenItIsRenamedOrMovedInTheShell()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        Directory.CreateDirectory(In("work", "d"));
        var (output, errors, _, _) = Run("peek a.md 2\nrename a.md b.md\n.\nmove b.md d\n+\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  one\n  2  two\n", output);
    }

    [Fact]
    public void Peek_APlaceAlone_IsAPlace_AFileNamedSoIsPeekedWithAPath_AndAnEmptyFileIsAWindow()
    {
        File.WriteAllText(In("work", "top"), "the file named top\n");
        File.WriteAllText(In("work", "empty.md"), "");
        // (a place alone is a place in the file peeked last, also with a file of that name here)
        var (_, placeErrors, _, _) = Run("peek top\n");
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), placeErrors);
        var (output, errors, _, _) = Run("peek ./top\npeek empty.md\npeek bottom\n");
        Assert.Contains("  1  the file named top\n", output);
        Assert.Equal(string.Empty, errors);
        Assert.Equal(2, output.Split('\n').Count(line => line == Lang.F("{0} has {1} lines", In("work", "empty.md"), 0)));
    }

    [UnixFact]
    public void OnLinuxAndMacOS_DotPeeksAgain_APathWithAQuote()
    {
        Directory.CreateDirectory(In("work", "q"));
        File.WriteAllText(In("work", "q", "my \"draft\".md"), "one\n");
        var (output, errors, _, _) = Run("cd q\nls\npeek 1\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(2, output.Split('\n').Count(line => line == "  1  one"));
    }

    [Fact]
    public void RememberLast_ChangesOnlyItsLines_AndKeepsWhatWasEditedByHand()
    {
        try
        {
            Shell.StartSetting = "last";
            FileIo.SaveSettings();
            var file = Path.Combine(_data, "settings.ini");
            File.WriteAllText(file, File.ReadAllText(file).Replace("peekstep=1", "peekstep=2") +
                                    "; a note of my own\n");
            Shell.RememberLast(In("work"), In("work", "plot.md"));
            var text = File.ReadAllText(file);
            Assert.Contains("peekstep=2\n", text);
            Assert.Contains("; a note of my own\n", text);
            Assert.Equal(In("work", "plot.md"), FileIo.ParseSettings(text)["lastfile"]);
            Assert.Equal(In("work"), FileIo.ParseSettings(text)["lastdir"]);
            // A path with a line break is not kept
            Shell.RememberLast(In("work"), In("work", "a\nb.md"));
            Assert.Equal(In("work", "plot.md"), Shell.LastFile);
        }
        finally
        {
            Shell.StartSetting = string.Empty;
            Shell.LastFile = string.Empty;
            Shell.LastDirectory = string.Empty;
        }
    }

    [Fact]
    public void Patterns_TakeABackslash_AsItself()
    {
        Assert.True(ShellCompletion.PatternFits(@"*C:\Users*", @"open C:\Users\x.md"));
        Assert.True(ShellCompletion.PatternFits(@"a\b*", @"a\b.md"));
        Assert.False(ShellCompletion.PatternFits(@"a\b*", "ab.md"));
        CommandHistory.Clear();
        CommandHistory.Add(@"open C:\Users\x.md");
        CommandHistory.Add("pwd");
        try
        {
            Assert.Contains(@"  2  open C:\Users\x.md", Run("again filter *C:\\Users*\n").Output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Log_StepsWithANumber_AreLoggedAsTheStep()
    {
        Assert.Equal("+", EventLog.CommandName("+ 20"));
        Assert.Equal("--", EventLog.CommandName("-- 3"));
        Assert.Equal(".", EventLog.CommandName("."));
    }

    // ---- Headings by their start or a pattern; Tab with a row or $file

    [Fact]
    public void Shift_AHeading_ByItsStart_OrAPattern_TheWholeNameFirst()
    {
        const string todo = "item\n##### Done herunder\n## Done\n## What?\n";
        foreach (var (place, expected) in new[]
                 {
                     // The whole name first: "Done" is a heading, not the start of "Done herunder"
                     ("Done", "##### Done herunder\n## Done\nitem\n## What?\n"),
                     ("\"Done her\"", "##### Done herunder\nitem\n## Done\n## What?\n"),
                     ("\"*herunder\"", "##### Done herunder\nitem\n## Done\n## What?\n"),
                     // A heading with "?" in it: by its whole name
                     ("\"What?\"", "##### Done herunder\n## Done\n## What?\nitem\n"),
                 })
        {
            File.WriteAllText(In("work", "t.md"), todo);
            var (_, errors, _, _) = Run("shift t.md 1 " + place + "\n");
            Assert.Equal(string.Empty, errors);
            Assert.Equal(expected, Text("t.md"));
        }

        // The start of one heading only, in the command of the report: "shift! $file +35 Done"
        File.WriteAllText(In("work", "u.md"), "- [ ] Buy pencils\n##### Done herunder\n");
        var (_, more, _, _) = Run("peek u.md\nshift! $file +1 Done\n");
        Assert.Equal(string.Empty, more);
        Assert.Equal("##### Done herunder\n- [x] Buy pencils\n", Text("u.md"));
    }

    [Fact]
    public void Shift_AStartOrPatternMoreHeadingsFit_IsTold_AndNothingMoves()
    {
        File.WriteAllText(In("work", "t.md"), "item\n## Chapter 1\n## Chapter 2\n## Notes\n");
        var (output, errors, _, _) = Run("shift t.md 1 Chap\nshift t.md 1 Ch*\nshift t.md 1 Nothing\n");
        Assert.Contains(Lang.F("{0} headings fit {1}: give more of the name, or the line (+12)", 2, "Chap"), errors);
        Assert.Contains(Lang.F("{0} headings fit {1}: give more of the name, or the line (+12)", 2, "Ch*"), errors);
        Assert.Contains(Lang.F("No heading {0} in {1} (or +12, top, bottom)", "Nothing", "t.md"), errors);
        Assert.Contains("  2  ## Chapter 1\n  3  ## Chapter 2\n", output);
        Assert.Equal("item\n## Chapter 1\n## Chapter 2\n## Notes\n", Text("t.md"));
        // The end of a section, by a pattern
        (_, errors, _, _) = Run("shift t.md 1 \"*2+\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("## Chapter 1\n## Chapter 2\nitem\n## Notes\n", Text("t.md"));
    }

    [Fact]
    public void Lines_ToAHeading_ByItsStart()
    {
        File.WriteAllText(In("work", "a.md"), "one\n");
        File.WriteAllText(In("work", "b.md"), "# B\n\n## Done herunder\n");
        var (_, errors, _, _) = Run("lines a.md 1 > b.md Done\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# B\n\n## Done herunder\none\n", Text("b.md"));
    }

    [Fact]
    public void Tab_TheHeadingsOfARowOrOfFile_AlsoFromAPattern()
    {
        File.WriteAllText(In("work", "t.md"), "x\n## Done herunder\n## Chapter 1\n");
        var session = Run("peek t.md\n").Session;
        var completion = new ShellCompletion(() => In("work"), typed => Path.GetFullPath(typed, In("work")))
        {
            FileOf = session.CompletionFile
        };
        Assert.Equal("shift 1 1 \"Done herunder\"", Tab(completion, "shift 1 1 Do"));
        completion = new ShellCompletion(() => In("work"), typed => Path.GetFullPath(typed, In("work")))
        {
            FileOf = session.CompletionFile
        };
        Assert.Equal("shift $file 1 \"Done herunder\"", Tab(completion, "shift $file 1 *herunder"));
        completion = new ShellCompletion(() => In("work"), typed => Path.GetFullPath(typed, In("work")))
        {
            FileOf = session.CompletionFile
        };
        Assert.Equal("lines plot.md 1 > $file \"Chapter 1\"", Tab(completion, "lines plot.md 1 > $file Ch"));
        Assert.Equal(In("work", "t.md"), session.CompletionFile("1"));
        Assert.Equal(In("work", "t.md"), session.CompletionFile("$file"));
    }

    // ---- undo, redo, changes

    [Fact]
    public void Undo_PutsBackTheLastChange_AndRedoDoesItAgain()
    {
        File.WriteAllText(In("work", "t.md"), "one\ntwo\n");
        var (output, errors, _, session) = Run("insert t.md bottom three\nchange t.md +1 ONE\nchanges\nundo\nredo\nundo 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\n", Text("t.md"));
        Assert.Contains("  1  change t.md +1 ONE\n  2  insert t.md bottom three\n", output);
        Assert.Contains(Lang.F("Undone: {0}", "change t.md +1 ONE"), output);
        Assert.Contains(Lang.F("Redone: {0}", "change t.md +1 ONE"), output);
        // The file written is the last list
        Assert.Equal(In("work", "t.md"), session.LastList.Single().Path);
        (output, _, _, _) = Run("undo\nredo\n");
        Assert.Contains(Lang.T("Nothing to undo: no file has been changed since Beeline started"), output);
        Assert.Contains(Lang.T("Nothing to redo"), output);
    }

    [Fact]
    public void Undo_LinesCut_PutsBackBothFiles_InOneStep()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "b.md"), "x\n");
        var (_, errors, _, session) = Run("lines a.md 1 > b.md bottom cut\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\n", Text("a.md"));
        Assert.Equal("x\n", Text("b.md"));
        Assert.Equal(2, session.LastList.Count);
    }

    [Fact]
    public void Undo_AFileChangedSince_IsNotWrittenOver()
    {
        File.WriteAllText(In("work", "t.md"), "one\n");
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("insert t.md bottom two");
        File.WriteAllText(In("work", "t.md"), "changed elsewhere\n");
        session.Execute("undo");
        Assert.Contains(Lang.F("{0} has changed since: {1} is not undone", In("work", "t.md"), "insert t.md bottom two"),
            errors.ToString());
        Assert.Equal("changed elsewhere\n", Text("t.md"));
    }

    [Fact]
    public void Undo_KeepsTheBytes_LineEndingsAndByteOrderMark()
    {
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes("one\r\ntwo\r\n")).ToArray();
        File.WriteAllBytes(In("work", "w.md"), bytes);
        var (_, errors, _, _) = Run("insert w.md top zero  \ntrim w.md\nundo 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(bytes, File.ReadAllBytes(In("work", "w.md")));
    }

    [Fact]
    public void Undo_KeepsAsManyStepsAsSet_AndANewChangeEndsRedo()
    {
        try
        {
            Shell.UndoSteps = 2;
            File.WriteAllText(In("work", "t.md"), "a\n");
            var (output, errors, _, _) = Run("insert t.md bottom b\ninsert t.md bottom c\ninsert t.md bottom d\nchanges\n" +
                                             "undo 5\nredo\ninsert t.md bottom e\nredo\nundo x\n");
            Assert.Contains("  1  insert t.md bottom d\n  2  insert t.md bottom c\n", output);
            Assert.DoesNotContain("  3  insert", output);
            // Two undone (b stays), one done again (c), then a new change: nothing to redo
            Assert.Equal("a\nb\nc\ne\n", Text("t.md"));
            Assert.Contains(Lang.T("Nothing to redo"), output);
            Assert.Contains(Lang.T("Give how many: undo, undo 3 (changes lists them)"), errors);
        }
        finally
        {
            Shell.UndoSteps = Shell.DefaultUndoSteps;
        }
    }

    [Fact]
    public void UndoSteps_FromTheSettingsFile_10To200_Else50()
    {
        Assert.Equal(50, Shell.DefaultUndoSteps);
        Assert.Equal(10, Shell.ParseUndoSteps("10"));
        Assert.Equal(20, Shell.ParseUndoSteps("20"));
        Assert.Equal(200, Shell.ParseUndoSteps(" 200 "));
        Assert.Equal(50, Shell.ParseUndoSteps("201"));
        // 1 to 9, which 1.5.7 took: the fewest there are now
        Assert.Equal(10, Shell.ParseUndoSteps("9"));
        Assert.Equal(10, Shell.ParseUndoSteps("1"));
        Assert.Equal(50, Shell.ParseUndoSteps("0"));
        Assert.Equal(50, Shell.ParseUndoSteps("-20"));
        Assert.Equal(50, Shell.ParseUndoSteps("x"));
        Assert.Equal(50, Shell.ParseUndoSteps(null));
    }

    [Fact]
    public void Undo_KeepsFiftyStepsByDefault()
    {
        Shell.UndoSteps = Shell.DefaultUndoSteps;
        File.WriteAllText(In("work", "f.md"), "a\n");
        var commands = string.Concat(Enumerable.Range(1, 55).Select(i => "insert f.md bottom " + i + "\n"));
        var (output, errors, _, _) = Run(commands + "changes\nundo 60\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(" 50  insert f.md bottom 6\n", output);
        Assert.DoesNotContain("insert f.md bottom 5\n", output);
        // The 50 newest undone: the first 5 lines added stay
        Assert.Equal("a\n1\n2\n3\n4\n5\n", Text("f.md"));
    }

    [Fact]
    public void Undo_InARun_EachCommandIsAStep()
    {
        File.WriteAllText(In("work", "t.md"), "a\n");
        var (output, errors, _, _) = Run("reg r = insert t.md bottom b\nreg r += insert t.md bottom c\nrun $r\nundo\nchanges\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\nb\n", Text("t.md"));
        Assert.Contains("  1  insert t.md bottom b\n", output);
        Assert.Contains("insert t.md bottom c", output.Split(Lang.T("Undone (redo does them again):"))[1]);
    }

    // ---- peek /text, / and ?; peek of a row of find -t

    private void StormFile() =>
        File.WriteAllText(In("work", "s.md"), string.Concat(Enumerable.Range(1, 40).Select(i =>
            i is 10 or 25 ? "line " + i + " the Storm came\n" : i == 33 ? "line 33 storm at night\n" : "line " + i + "\n")));

    [Fact]
    public void PeekSearch_TheWindowAtTheFirstLineWithTheText_MarkedAndCounted()
    {
        StormFile();
        var (output, errors, _, session) = Run("peek s.md 1-5\npeek s.md /storm\n");
        Assert.Equal(string.Empty, errors);
        // Two lines above it, as large as the last window (5 lines), letter case alike
        Assert.Contains("   8  line 8\n   9  line 9\n> 10  line 10 the Storm came\n  11  line 11\n  12  line 12\n", output);
        Assert.Contains(Lang.F("(match {0} of {1}, lines {2}-{3} of {4})", 1, 3, 8, 12, 40), output);
        Assert.Equal((10, 1), session.LastList.Single().At);
    }

    [Fact]
    public void PeekSearch_SlashAndQuestionMark_GoOn_AndGoRound()
    {
        StormFile();
        var (output, errors, _, _) = Run("peek s.md /storm\n/\n/\n/\n?\n");
        Assert.Equal(string.Empty, errors);
        var marked = output.Split('\n').Where(line => line.StartsWith('>')).ToList();
        Assert.Equal(["> 10", "> 25", "> 33", "> 10", "> 33"], marked.Select(line => line[..4]));
        Assert.Contains(Lang.T("(from the top again)"), output);
        Assert.Contains(Lang.T("(from the end again)"), output);
    }

    [Fact]
    public void PeekSearch_InTheFilePeekedLast_AWholeText_AndAPattern()
    {
        StormFile();
        var (output, errors, _, _) = Run("peek s.md\npeek /storm at night\npeek s.md /storm*night\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(2, output.Split('\n').Count(line => line.StartsWith("> 33")));
    }

    [Fact]
    public void PeekSearch_NothingFound_OrNothingSearched_IsTold()
    {
        StormFile();
        var (_, errors, _, _) = Run("/\npeek /storm\npeek s.md /nothing\n?\n/ x\npeek s.md /\n");
        Assert.Contains(Lang.T("Nothing searched yet: peek notes.md /storm"), errors);
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Contains(Lang.F("No line with {0} in {1}", "nothing", "s.md"), errors);
        Assert.Contains(Lang.F("{0} takes nothing after it: peek notes.md /storm, then {0}", "/"), errors);
        Assert.Contains(Lang.T("Give a text: peek notes.md /storm"), errors);
    }

    [Fact]
    public void Peek_ARowOfFindByText_ShowsTheLineFound_Marked()
    {
        StormFile();
        var (output, errors, _, session) = Run("find -t night\npeek 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("> 33  line 33 storm at night\n", output);
        Assert.Contains("  31  line 31\n", output);
        // The file at that line is the last list: open 1 opens it there; peek 1 again is the file as peeked
        Assert.Equal((33, 1), session.LastList.Single().At);
        Assert.Null(session.LastList.Single().Found);
    }

    [UnixFact]
    public void OnLinuxAndMacOS_PeekOfAFullPath_IsNotASearch()
    {
        StormFile();
        var (output, errors, _, _) = Run("peek " + In("work", "s.md") + " 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  line 1\n", output);
    }

    // ---- Review of the heading search, undo and the peek search

    // A file of a size, of lines "line n"
    private void LinesFile(string name, long atLeast)
    {
        var text = new System.Text.StringBuilder();
        for (var i = 1; text.Length < atLeast; i++) text.Append("line ").Append(i).Append('\n');
        File.WriteAllText(In("work", name), text.ToString());
    }

    [Fact]
    public void Undo_ACommandWithAFileTooLarge_IsNoStep_AndEndsRedo()
    {
        LinesFile("big.md", ShellSession.UndoMaxSize + 1000);
        File.WriteAllText(In("work", "small.md"), "x\n");
        File.WriteAllText(In("work", "t.md"), "a\n");
        var (output, errors, _, _) = Run("insert t.md bottom b\nundo\nlines big.md 1 > small.md bottom cut\nundo\nredo\n");
        Assert.Contains(Lang.F("(this cannot be undone: {0} is larger than 2 MB)", "big.md"), output);
        // Nothing to undo: the lines stay in small.md (they are not in big.md any more)
        Assert.Contains(Lang.T("Nothing to undo: the changes made here cannot be undone"), output);
        Assert.Equal("x\nline 1\n", Text("small.md"));
        // The undone insert can no longer be done again
        Assert.Contains(Lang.T("Nothing to redo"), output);
        Assert.Equal("a\n", Text("t.md"));
        Assert.Equal(string.Empty, errors);
    }

    [Fact]
    public void Undo_AChangeThatChangesNothing_IsNoStep_AndTheLastUndoIsToldSo()
    {
        File.WriteAllText(In("work", "t.md"), "a\nb\n");
        var (output, _, _, _) = Run("change t.md +1 a\nchanges\ninsert t.md top z\nundo\nundo\n");
        Assert.Contains(Lang.T("No changes to undo: no file has been changed since Beeline started"), output);
        Assert.Contains(Lang.T("Nothing more to undo (redo does it again)"), output);
    }

    [Fact]
    public void Redo_AFileChangedSinceItWasUndone_IsNotWritten_AndAFileGoneIsTold()
    {
        File.WriteAllText(In("work", "t.md"), "a\n");
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("insert t.md bottom b");
        session.Execute("undo");
        File.WriteAllText(In("work", "t.md"), "edited\n");
        session.Execute("redo");
        Assert.Contains(Lang.F("{0} has changed since it was undone: {1} is not redone", In("work", "t.md"),
            "insert t.md bottom b"), errors.ToString());
        Assert.Equal("edited\n", Text("t.md"));
        session.Execute("insert t.md bottom c");
        File.Delete(In("work", "t.md"));
        session.Execute("undo");
        Assert.Contains(Lang.F("{0} is no longer there: {1} is not undone", In("work", "t.md"), "insert t.md bottom c"),
            errors.ToString());
        Assert.False(File.Exists(In("work", "t.md")));
    }

    [Fact]
    public void Undo_TheCommandsThatChangeText_AllOfThem()
    {
        // (each command changes the file: shift, lines start, lines replace, trim, change that deletes)
        File.WriteAllText(In("work", "t.md"), "a\n## Done\nb \nc\n");
        var (output, _, _, _) = Run("shift t.md 1 Done\nlines t.md 3 start -\nlines t.md 4 replace c C\ntrim t.md\n" +
                                    "change t.md 1-2\nchanges\nundo 5\n", yes: true);
        Assert.Contains("  5  shift t.md 1 Done\n", output);
        Assert.Equal(5, output.Split('\n').Count(line => line.StartsWith(Lang.F("Undone: {0}", string.Empty))));
        Assert.Equal("a\n## Done\nb \nc\n", Text("t.md"));
    }

    [Fact]
    public void Undo_TheWrongWords_AreTold()
    {
        var (_, errors, _, _) = Run("redo x\nchanges x\nundo 0\n");
        Assert.Contains(Lang.T("Give how many: redo, redo 2"), errors);
        Assert.Contains(Lang.T("changes takes nothing after it"), errors);
        Assert.Contains(Lang.T("Give how many: undo, undo 3 (changes lists them)"), errors);
    }

    [Fact]
    public void Undo_TheSettingMadeSmaller_LetsTheOldestGoAtOnce()
    {
        File.WriteAllText(In("work", "t.md"), "a\n");
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), false);
        try
        {
            session.Execute("insert t.md bottom b");
            session.Execute("insert t.md bottom c");
            session.Execute("insert t.md bottom d");
            Shell.UndoSteps = 1;
            session.Execute("changes");
            Assert.Contains("  1  insert t.md bottom d", output.ToString());
            Assert.DoesNotContain("insert t.md bottom c", output.ToString());
        }
        finally
        {
            Shell.UndoSteps = Shell.DefaultUndoSteps;
        }
    }

    [Fact]
    public void Undo_AllTheStepsKeepAtMost32MB()
    {
        LinesFile("big.md", ShellSession.UndoMaxSize - 200_000);
        var commands = string.Concat(Enumerable.Range(1, 10).Select(i => "insert big.md top x" + i + "\n"));
        var (output, _, _, _) = Run(commands + "changes\n");
        var rows = output.Split('\n').Count(line => line.Contains("  insert big.md top x"));
        // Each step keeps the file twice, about 3.6 MB: 8 of them stay under 32 MB, the newest first
        Assert.InRange(rows, 1, 9);
        Assert.Contains("insert big.md top x10", output.Split(Lang.T("Undone (redo does them again):"))[0]);
    }

    [WindowsFact]
    public void Undo_AFileThatCannotBeWritten_PutsBackTheOtherFile_AndTheStepStays_Windows()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "b.md"), "x\n");
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("lines a.md 1 > b.md bottom cut");
        File.SetAttributes(In("work", "a.md"), FileAttributes.ReadOnly);
        try
        {
            session.Execute("undo");
            Assert.NotEmpty(errors.ToString());
            // b.md was put back first, then put back as the step left it: both as after the command
            Assert.Equal("x\none\n", Text("b.md"));
            Assert.Equal("two\n", Text("a.md"));
        }
        finally
        {
            File.SetAttributes(In("work", "a.md"), FileAttributes.Normal);
        }

        session.Execute("undo");
        Assert.Equal("one\ntwo\n", Text("a.md"));
        Assert.Equal("x\n", Text("b.md"));
    }

    [Fact]
    public void AutoPeek_AfterUndo_ShowsTheWindowAgain()
    {
        try
        {
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "t.md"), "a\nb\n");
            var (output, _, _, _) = Run("peek t.md\ninsert t.md top z\nundo\n");
            Assert.Equal(2, output.Split('\n').Count(line => line == Lang.F("(peek again: {0})", "t.md")));
            // (the window of 3 lines at the end of the shorter file, where it was moved)
            Assert.EndsWith("  1  a\n  2  b\n" + Lang.F("(lines {0}-{1} of {2})", 1, 2, 2) + "\n", output);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void PeekSearch_AnotherFile_IsSearchedFromItsTop()
    {
        File.WriteAllText(In("work", "a.md"), string.Concat(Enumerable.Range(1, 30).Select(i => i == 25 ? "storm\n" : "x\n")));
        File.WriteAllText(In("work", "b.md"), "storm here\nx\nx\n");
        var (output, _, _, _) = Run("peek a.md /storm\npeek b.md\n/\n");
        Assert.Contains("> 1  storm here", output);
        Assert.DoesNotContain(Lang.T("(from the top again)"), output);
    }

    [Fact]
    public void PeekSearch_TheEdges_ASmallWindow_TheTop_ALargeWindow_AndTheWords()
    {
        StormFile();
        // A window of 1 line: the line found
        var (output, _, _, _) = Run("peek s.md +5 1\n/\npeek s.md /storm\n");
        Assert.Contains("> 10  line 10 the Storm came\n" + Lang.F("(match {0} of {1}, lines {2}-{3} of {4})", 1, 3, 10, 10, 40),
            output);
        // At the top: from line 1; a window larger than the file: the whole file
        File.WriteAllText(In("work", "top.md"), "storm\nx\n");
        (output, _, _, _) = Run("peek top.md /storm\n");
        Assert.Contains("> 1  storm\n  2  x\n" + Lang.F("(match {0} of {1}, lines {2}-{3} of {4})", 1, 1, 1, 2, 2), output);
        // A text that starts with "/", "?" as one character, an empty file, a directory
        File.WriteAllText(In("work", "slash.md"), "a/b\nstarm\n");
        File.WriteAllText(In("work", "empty.md"), string.Empty);
        Directory.CreateDirectory(In("work", "dir"));
        (output, var errors, _, _) = Run("peek slash.md //b\npeek slash.md /st?rm\npeek empty.md /x\npeek dir /x\n");
        Assert.Contains("> 1  a/b", output);
        Assert.Contains("> 2  starm", output);
        Assert.Contains(Lang.F("No line with {0} in {1}", "x", "empty.md"), errors);
        Assert.Contains(Lang.F("Not a file: {0}", In("work", "dir")), errors);
    }

    [Fact]
    public void PeekSearch_SlashTextAlone_SearchesTheFilePeekedLast_AndIsLoggedAsSlash()
    {
        StormFile();
        var (output, errors, _, _) = Run("peek s.md\n/night\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("> 33  line 33 storm at night", output);
        Assert.Equal("/", EventLog.CommandName("/night"));
        Assert.Equal("/", EventLog.CommandName("/"));
        Assert.Equal("?", EventLog.CommandName("?"));
        Assert.Contains("/text", Run("help /\n").Output);
    }

    [Fact]
    public void Peek_AMistypedPathStartingWithSlash_IsNotFound_NotASearch()
    {
        StormFile();
        var (_, errors, _, _) = Run("peek s.md\npeek /nowhere/notes.md\n");
        Assert.Contains("Not found:", errors);
        Assert.DoesNotContain(Lang.F("No line with {0} in {1}", "nowhere/notes.md", "s.md"), errors);
    }

    [Fact]
    public void Peek_AFindRow_TheFileChangedOrGone_AndAfterACommandOnIt()
    {
        StormFile();
        Run("find -t night\n");
        // The line moved down 2: the line with the text nearest to it is marked
        File.WriteAllText(In("work", "s.md"), "new\nnew\n" + File.ReadAllText(In("work", "s.md")));
        var output = new StringWriter();
        var errors = new StringWriter();
        var shell = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        shell.Execute("find -t night");
        File.WriteAllText(In("work", "s.md"), "new\n" + File.ReadAllText(In("work", "s.md")));
        shell.Execute("peek 1");
        Assert.Contains("> 36  line 33 storm at night", output.ToString());
        // A command on the row: a file again (peek shows its top)
        shell.Execute("find -t night");
        shell.Execute("trim 1");
        shell.Execute("peek 1");
        Assert.DoesNotContain("> 1 ", output.ToString().Split("trim")[^1]);
        // Gone
        shell.Execute("find -t night");
        File.Delete(In("work", "s.md"));
        shell.Execute("peek 1");
        Assert.NotEmpty(errors.ToString());
    }

    [Fact]
    public void Shift_AHeadingEndingInPlus_ATypstHeading_AndAStartWithAQuestionMark()
    {
        foreach (var (file, text, place, expected) in new[]
                 {
                     ("c.md", "item\n## C++\n## C\n", "C++", "## C++\nitem\n## C\n"),
                     ("w.md", "item\n## Why? Because\n", "\"Why?\"", "## Why? Because\nitem\n"),
                     ("t.typ", "item\n= Done herunder\n= Other\n", "Done", "= Done herunder\nitem\n= Other\n"),
                     ("u.typ", "item\n= Done herunder\nx\n= Other\n", "\"*herunder+\"", "= Done herunder\nx\nitem\n= Other\n"),
                     ("v.md", "item\n## Done herunder\nx\n## Other\n", "Done+", "## Done herunder\nx\nitem\n## Other\n"),
                 })
        {
            File.WriteAllText(In("work", file), text);
            var (_, errors, _, _) = Run("shift " + file + " 1 " + place + "\n");
            Assert.Equal(string.Empty, errors);
            Assert.Equal(expected, Text(file));
        }
    }

    [Fact]
    public void CompletionFile_ARegisterWithAPathWithBlanks_AndANumberThatIsNoRow()
    {
        Directory.CreateDirectory(In("work", "my notes"));
        File.WriteAllText(In("work", "my notes", "n.md"), "x\n");
        var session = Run("reg n = " + In("work", "my notes", "n.md") + "\n").Session;
        Assert.Equal(In("work", "my notes", "n.md"), session.CompletionFile("$n"));
        Assert.Equal(In("work", "7"), session.CompletionFile("7"));
    }

    // ---- echo

    [Fact]
    public void Echo_WritesTheText_WithTheNamesPutIn_AndChangesNothing()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        var (output, errors, _, session) = Run("peek a.md 1-2\nls\necho $file was peeked on $date\necho cost $$5\necho\n" +
                                               "echo $peek\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work", "a.md") + " was peeked on " + IsoDateTime.Local(DateTime.UtcNow, "yyyy-MM-dd") + "\n", output);
        Assert.Contains("\ncost $5\n\n", output);
        // A value of several lines: all of them
        Assert.EndsWith("one\ntwo\n", output);
        // The last list is still that of ls, and $file the file peeked
        Assert.True(session.LastList.Count > 1);
        Assert.Equal(In("work", "a.md"), session.WorkedFile);
    }

    [Fact]
    public void Echo_ANameThatIsNoRegister_IsTold_AndNothingIsWritten()
    {
        var (output, errors, _, _) = Run("reg docs = " + In("work") + "\necho $docs and $nothing\necho $clip\n");
        Assert.Contains(Lang.F("No register named {0} (reg lists them)", "nothing"), errors);
        Assert.Contains(Lang.T("Nothing copied yet: clip copies a text for $clip"), errors);
        Assert.DoesNotContain(" and $nothing", output);
        // (by name only: never the text)
        Assert.Equal("echo ...", EventLog.CommandName("echo $docs secret text"));
    }

    [Fact]
    public void Echo_InARun_WritesItsLine()
    {
        File.WriteAllText(In("work", "t.txt"), "echo Tidying in $pwd\n");
        var (output, errors, _, _) = Run("run t.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("Tidying in " + In("work") + "\n", output);
    }

    // ---- path and name

    [Fact]
    public void PathAndName_CopyThoseOfFile_OrOfAFileOrRowGiven()
    {
        File.WriteAllText(In("work", "a.md"), "x\n");
        var sent = Clipboard();
        var (output, errors, _, _) = Run("peek a.md\npath\nname\nfind Ending\npath 1\nname plot.md\n", clipboard: true);
        Assert.Equal(string.Empty, errors);
        // Row 1 of find: Ending.md
        Assert.Equal(new[] { In("work", "a.md"), "a.md", In("work", "Ending.md"), "plot.md" }, sent);
        Assert.Contains(DialogText.CopiedToClipboard, output);
        Assert.Equal("plot.md", ShellRegisters.Clip);
        Assert.Equal("path", EventLog.CommandName("path"));
    }

    [Fact]
    public void PathAndName_BeforeAnyFile_AreTold_AndTabCompletesAFile()
    {
        var (_, errors, _, _) = Run("path\nname a.md b.md\n", clipboard: true);
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        Assert.Contains(Lang.F("Give one file or directory: {0} 3", "name"), errors);
        Assert.Equal("path plot.md", Tab(Completion(), "path plo"));
        Assert.Equal("name plot.md", Tab(Completion(), "name plo"));
        Assert.Contains("path [file|n], name [file|n]", Run("help name\n").Output);
    }

    // ---- file: a file of a list made $file

    [Fact]
    public void File_MakesARowOfTheList_File_AndTheListStays()
    {
        File.WriteAllText(In("work", "a.md"), "x\n");
        var (output, errors, _, _) = Run("file\nfind a.md\nfile 1\nfile\ninsert $file bottom y\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        Assert.Equal(2, output.Split('\n').Count(line => line == Lang.F("$file: {0}", In("work", "a.md"))));
        Assert.Equal("x\ny\n", Text("a.md"));
        // By its name; the list shown stays the last list
        (_, errors, _, var session) = Run("ls\nfile plot.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "plot.md"), session.WorkedFile);
        Assert.True(session.LastList.Count > 1);
    }

    [Fact]
    public void File_ADirectory_TwoWords_AndAFileGone_AreTold()
    {
        Directory.CreateDirectory(In("work", "d"));
        var (_, errors, _, session) = Run("file d\nfile a b c\nfile gone.md\n");
        Assert.Contains(Lang.F("Not a file: {0} (cd goes to a directory)", In("work", "d")), errors);
        Assert.Contains(Lang.T("Give a file and any line: file 3, file plot.md 12"), errors);
        Assert.Contains(Lang.F("Not found: {0}", In("work", "gone.md")), errors);
        Assert.Null(session.WorkedFile);
        Assert.Equal("file plot.md", Tab(Completion(), "file plo"));
        Assert.Contains("file [file|n [line]]", Run("help file\n").Output);
    }

    // ---- Review of 1.5.4

    [Fact]
    public void PathAndName_OfAFileGone_AreThePathAndNameKnown_AndADirectory()
    {
        File.WriteAllText(In("work", "a.md"), "x\n");
        Directory.CreateDirectory(In("work", "d"));
        var sent = Clipboard();
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false)
        {
            Clipboard = true
        };
        session.Execute("peek a.md");
        File.Delete(In("work", "a.md"));
        session.Execute("path");
        session.Execute("name");
        session.Execute("path d");
        Assert.Equal(string.Empty, errors.ToString());
        Assert.Equal(new[] { In("work", "a.md"), "a.md", In("work", "d") }, sent);
        // Without a terminal: kept for $clip
        var (text, _, _, _) = Run("peek plot.md\npath\n");
        Assert.Contains(Lang.T("Kept for $clip (no clipboard here)"), text);
    }

    [Fact]
    public void File_OfAFindRow_AndOfAHistoryRowGone()
    {
        File.WriteAllText(In("work", "a.md"), "storm\n");
        var (_, errors, _, session) = Run("find -t storm\nfile 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "a.md"), session.WorkedFile);
        Run("new gone\n");
        File.Delete(In("work", "gone.md"));
        (_, errors, _, _) = Run("hist\nfile 1\n");
        Assert.Contains(Lang.F("Not found: {0}", In("work", "gone.md")), errors);
    }

    [Fact]
    public void Echo_ANameInQuotes_TwoDollars_AnUnknownNameThroughAgain_AndHelp()
    {
        CommandHistory.Clear();
        try
        {
            var (output, _, _, _) = Run("echo \"$pwd\" $$pwd\n", terminal: true);
            Assert.Contains("\"" + In("work") + "\" $pwd\n", output);
            CommandHistory.Add("echo $nothing");
            var (_, errors, _, _) = Run("!!\n");
            Assert.Contains(Lang.F("No register named {0} (reg lists them)", "nothing"), errors);
            Assert.Contains("echo text", Run("help echo\n").Output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- recent and hist: -s, -f, -n

    // Three files opened: b.md (Drafts) first, then a.md (Notes), then c.md (Notes, gone since)
    private void ThreeOpened()
    {
        Directory.CreateDirectory(In("work", "Notes"));
        Directory.CreateDirectory(In("work", "Drafts"));
        File.WriteAllText(In("work", "Notes", "a.md"), new string('a', 2048));
        File.WriteAllText(In("work", "Drafts", "b.md"), "bb");
        FileHistory.Add(In("work", "Notes", "c.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "Notes", "a.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Add(In("work", "Drafts", "b.md"), new DateTime(2026, 11, 13, 11, 0, 0));
        FileHistory.Save();
    }

    [Fact]
    public void Recent_Sizes_ShowTheSizeOfEachFile_AndADashForOneGone()
    {
        ThreeOpened();
        var (output, errors, _, _) = Run("recent -s\n");
        Assert.Equal(string.Empty, errors);
        var lines = output.TrimEnd('\n').Split('\n');
        Assert.StartsWith("  1  b.md", lines[0]);
        var width = new[] { FileSizeFormatter.FormatSize(2), FileSizeFormatter.FormatSize(2048), "-" }.Max(t => t.Length);
        Assert.EndsWith("2026-11-13 11:00  " + FileSizeFormatter.FormatSize(2).PadLeft(width), lines[0]);
        Assert.EndsWith("2026-11-13 10:00  " + FileSizeFormatter.FormatSize(2048).PadLeft(width), lines[1]);
        Assert.EndsWith("  " + "-".PadLeft(width), lines[2]);
    }

    [Fact]
    public void Recent_Folder_ShowsTheFolderAndTheName_AndFullPathsWin()
    {
        ThreeOpened();
        var (output, _, _, _) = Run("recent -f\n");
        Assert.Contains("  1  Drafts/b.md  ", output);
        Assert.Contains("  2  Notes/a.md   ", output);
        Assert.Contains("  3  Notes/c.md " + DialogText.FavoriteMissing, output);
        (output, _, _, _) = Run("recent -f -l\n");
        Assert.Contains("  1  " + In("work", "Drafts", "b.md") + "  ", output);
        // (not the folder and the name; on Linux and macOS the full path has "Drafts/b.md" at its end)
        Assert.DoesNotContain("  1  Drafts/b.md", output);
    }

    [Fact]
    public void Recent_ByName_SortsTheRows_AndOpenTakesTheRowAsShown()
    {
        ThreeOpened();
        var (output, errors, _, session) = Run("recent -n\n");
        Assert.Equal(string.Empty, errors);
        var lines = output.TrimEnd('\n').Split('\n');
        Assert.StartsWith("  1  a.md", lines[0]);
        Assert.StartsWith("  2  b.md", lines[1]);
        Assert.StartsWith("  3  c.md", lines[2]);
        Assert.Equal(In("work", "Notes", "a.md"), session.LastList[0].Path);
        // With the folder: by what is shown (Drafts/ before Notes/)
        (output, _, _, session) = Run("recent -f -n -s\n");
        lines = output.TrimEnd('\n').Split('\n');
        Assert.StartsWith("  1  Drafts/b.md", lines[0]);
        Assert.StartsWith("  2  Notes/a.md", lines[1]);
        Assert.Equal(In("work", "Drafts", "b.md"), session.LastList[0].Path);
    }

    [Fact]
    public void Hist_TakesTheOptions_AlsoBeforeFilter_AndTellsOneItDoesNotKnow()
    {
        ThreeOpened();
        var (output, errors, _, _) = Run("hist -n -f filter Notes\n");
        Assert.Equal(string.Empty, errors);
        // Numbered as in the whole sorted list: Drafts/b.md is row 1
        Assert.Contains("  2  Notes/a.md", output);
        Assert.Contains("  3  Notes/c.md", output);
        Assert.DoesNotContain("b.md", output);
        (_, errors, _, _) = Run("recent -s -x\nhist -q filter a\n");
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -s sizes, -f folder/name, -n by name, -p peeks)", "-x"), errors);
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -s sizes, -f folder/name, -n by name)", "-q"), errors);
    }

    [Fact]
    public void Tab_AfterRecentAndHist_OffersTheOptionsNotGivenYet()
    {
        Assert.Equal("recent -l", Tab(Completion(), "recent "));
        Assert.Equal("recent -s -l", Tab(Completion(), "recent -s "));
        Assert.Equal("recent -l -s -f -n", Tab(Completion(), "recent -l -s -f -"));
        Assert.Equal("hist -l -s -f -n filter", Tab(Completion(), "hist -l -s -f -n "));
        Assert.Equal("hist -n filter", Tab(Completion(), "hist -n f"));
        Assert.Equal("recent -f", Tab(Completion(), "recent -f"));
        Assert.Equal("recent -p", Tab(Completion(), "recent -p"));
        Assert.Equal("recent -p -l -f -n", Tab(Completion(), "recent -p -l -f -"));
        Assert.Equal("recent -p -s", Tab(Completion(), "recent -p -s"));
        Assert.Equal("recent -l -f -n -p", Tab(Completion(), "recent -l -f -n -p"));
        Assert.Equal("hist -p", Tab(Completion(), "hist -p"));
    }

    // ---- edit, lines sort/upper/lower, fav move into a folder, Tab after rename

    [Fact]
    public void LinesSort_SortsAToZ_OrZToA_AsSortInTheEditor_AndUndoTakesItBack()
    {
        File.WriteAllText(In("work", "fruit.md"), "# List\ncherry\napple\nbanana\nEnd\n");
        var (output, errors, _, _) = Run("lines fruit.md 2-4 sort\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# List\napple\nbanana\ncherry\nEnd\n", File.ReadAllText(In("work", "fruit.md")));
        Assert.Contains("  2  apple\n  3  banana\n  4  cherry\n", output);
        Assert.Contains(Lang.F("{0}: {1} lines sorted", In("work", "fruit.md"), 3), output);
        Run("lines fruit.md 2-4 sort -d\n");
        Assert.Equal("# List\ncherry\nbanana\napple\nEnd\n", File.ReadAllText(In("work", "fruit.md")));
        Run("lines fruit.md 2-4 sort -a\n");
        Assert.Equal("# List\napple\nbanana\ncherry\nEnd\n", File.ReadAllText(In("work", "fruit.md")));
        // By the value of the characters (upper case first)
        Assert.Equal(new[] { "Date", "apple" }, TextLines.SortedLines(["apple", "Date"], false, false));
        (output, _, _, _) = Run("lines fruit.md 2-4 sort\n");
        Assert.Contains(Lang.T("Nothing changed: the lines are in that order already"), output);
        var (_, wrong, _, _) = Run("lines fruit.md 2-4 sort -x\n");
        Assert.Contains(Lang.T("After sort: -a (A to Z, the default) or -d (Z to A)"), wrong);
    }

    [Fact]
    public void LinesSort_OfLinesApart_PutsThemBackInTheirPlaces_AndUndoTakesItBack()
    {
        File.WriteAllText(In("work", "t.md"), "c\nx\nb\ny\na\n");
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), false);
        session.Execute("lines t.md 1,3,5 sort");
        Assert.Equal("a\nx\nb\ny\nc\n", File.ReadAllText(In("work", "t.md")));
        session.Execute("undo");
        Assert.Equal("c\nx\nb\ny\na\n", File.ReadAllText(In("work", "t.md")));
    }

    [Fact]
    public void LinesUpperAndLower_ChangeTheLetterCase_AndTakeNothingAfterThem()
    {
        File.WriteAllText(In("work", "t.md"), "Title one\nsecond Line\n\nÆble og Ørn\n");
        var (output, errors, _, _) = Run("lines t.md 1-2 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("TITLE ONE\nSECOND LINE\n\nÆble og Ørn\n", File.ReadAllText(In("work", "t.md")));
        Assert.Contains(Lang.F("{0}: {1} lines changed", In("work", "t.md"), 2), output);
        Run("lines t.md 1-4 lower\n");
        Assert.Equal("title one\nsecond line\n\næble og ørn\n", File.ReadAllText(In("work", "t.md")));
        (output, _, _, _) = Run("lines t.md 1-4 lower\n");
        Assert.Contains(Lang.T("Nothing changed: no uppercase letters in the lines"), output);
        var (_, wrong, _, _) = Run("lines t.md 1 upper now\nlines t.md 1 sideways\n");
        Assert.Contains(Lang.F("Nothing goes after {0}: lines notes.md 3-20 {0}", "upper"), wrong);
        Assert.Contains(Lang.T("After the lines: > file place, > $name, start, end, unstart, unend, replace, remove, at, dup, sort, upper, lower, title, squeeze, join or break"), wrong);
    }

    [Fact]
    public void Tab_AfterLines_OffersSortUpperLower_AndAfterSortTheOrder()
    {
        File.WriteAllText(In("work", "t.md"), "x\n");
        Assert.Equal("lines t.md 1-2 sort", Tab(Completion(), "lines t.md 1-2 so"));
        Assert.Equal("lines t.md 1-2 upper", Tab(Completion(), "lines t.md 1-2 up"));
        Assert.Equal("lines t.md 1-2 sort -a", Tab(Completion(), "lines t.md 1-2 sort "));
        Assert.Equal("lines t.md 1-2 sort -d", Tab(Completion(), "lines t.md 1-2 sort -", true, true));
    }

    [Fact]
    public void Tab_AfterRenameAndAFile_OffersTheNameItHas()
    {
        File.WriteAllText(In("work", "chapter-1.md"), "x\n");
        File.WriteAllText(In("work", "my notes.md"), "x\n");
        Directory.CreateDirectory(In("work", "drafts"));
        Assert.Equal("rename chapter-1.md chapter-1.md", Tab(Completion(), "rename chapter-1.md "));
        Assert.Equal("rename chapter-1.md chapter-1.md", Tab(Completion(), "rename chapter-1.md ch"));
        Assert.Equal("rename \"my notes.md\" \"my notes.md\"", Tab(Completion(), "rename \"my notes.md\" "));
        Assert.Equal("rename drafts/ drafts", Tab(Completion(), "rename drafts/ "));
        // Nothing after the new name
        Assert.Equal("rename chapter-1.md x.md ", Tab(Completion(), "rename chapter-1.md x.md "));
    }

    // ---- calc and $calc

    [Fact]
    public void Calc_WritesTheResult_KeepsItInCalc_ForTheNextCommands()
    {
        File.WriteAllText(In("work", "budget.md"), "# Budget\n");
        var (output, errors, _, _) = Run("calc 1250 * 1.25 + 80\ninsert budget.md bottom Total: $calc\ncalc $calc / 2\n" +
                                         "echo $calc\ncalc\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("1642.5\n", output);
        Assert.Equal("# Budget\nTotal: 1642.5\n", File.ReadAllText(In("work", "budget.md")));
        Assert.Contains("821.25\n821.25\n", output);
        Assert.Contains(Lang.F("$calc: {0}", "821.25"), output);
        Assert.Equal("821.25", ShellRegisters.Calc);
    }

    [Fact]
    public void Calc_ThatFails_KeepsCalc_AndIsTold()
    {
        var (_, errors, _, _) = Run("calc 6 * 7\ncalc 1 / 0\ncalc 12x\n");
        Assert.Contains(Lang.T("Division by zero"), errors);
        Assert.Contains(Lang.F("Not understood: {0} (position {1})", "12x", 3), errors);
        Assert.Equal("42", ShellRegisters.Calc);
    }

    [Fact]
    public void Calc_BeforeAnyCalculation_IsTold_AndCannotBeSetOrTakenAway()
    {
        var (_, errors, _, _) = Run("calc\necho $calc\ninsert t.md bottom $calc\n");
        Assert.Contains(Lang.T("Give a calculation: calc 2 + 3 * 4"), errors);
        Assert.Contains(Lang.T("Nothing calculated yet: calc 2 + 3 gives $calc"), errors);
        Assert.False(File.Exists(In("work", "t.md")));
        (_, errors, _, _) = Run("reg calc 5\nreg -d calc\n");
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "calc"), errors);
        // Listed with the names set by Beeline
        var (output, _, _, _) = Run("calc 2 + 2\nreg\n");
        Assert.Contains("  $calc", output);
        Assert.Contains("calc expression", Run("help calc\n").Output);
    }

    // ---- resume

    private ShellSession Session(StringWriter errors) =>
        new(new StringReader(string.Empty), new StringWriter(), errors, In("work"), false);

    // ---- Review of 1.5.5

    [Fact]
    public void Tab_AfterAFile_OfChangeDeleteAndTheOthers_OffersNoName_OnlyRenameDoes()
    {
        File.WriteAllText(In("work", "t.md"), "x\n");
        foreach (var command in new[] { "change", "delete", "info", "path", "name", "format", "trim", "trim!", "del" })
        {
            Assert.Equal(command + " t.md ", Tab(Completion(), command + " t.md "));
        }

        Assert.Equal("rename t.md t.md", Tab(Completion(), "rename t.md "));
    }

    [Fact]
    public void Tab_OffersTheOrderOfSort_OnlyAfterSortAsTheWordOfWhatIsDone()
    {
        File.WriteAllText(In("work", "t.md"), "x\n");
        Assert.Equal("lines t.md 1-2 sort -a", Tab(Completion(), "lines t.md 1-2 sort "));
        Assert.Equal("lines t.md 1-2 replace sort ", Tab(Completion(), "lines t.md 1-2 replace sort "));
        Assert.Equal("lines t.md 1-2 start sort ", Tab(Completion(), "lines t.md 1-2 start sort "));
    }

    [Fact]
    public void Calc_PutsANameInParentheses_SoANegativeValueOrAnExpressionIsOneNumber()
    {
        var (output, errors, _, _) = Run("calc 1 - 4\ncalc $calc ^ 2\nreg x 1 + 2\ncalc $x * 2\ncalc $$5 + 1\n");
        Assert.Contains("-3\n9\n", output);
        Assert.Contains("\n6\n", output);
        // ("$$" a "$", which is not a number: told, not put in)
        Assert.Contains(Lang.F("Not understood: {0} (position {1})", "$5", 1), errors);
        Assert.Equal("6", ShellRegisters.Calc);
        Assert.Contains("calc expression", Run("help $calc\n").Output);
    }

    [Fact]
    public void Reg_TellsARegisterNamedAsANameSetByBeeline()
    {
        File.WriteAllText(In("data", ShellRegisters.FileName), "calc\t12\nnotes\tx\n");
        ShellRegisters.Refresh();
        var (output, _, _, _) = Run("reg\n");
        Assert.Contains(Lang.F("(${0} in {1} is set by Beeline now: give that register another name)", "calc",
            ShellRegisters.FileName), output);
        Assert.Contains("$notes", output);
    }

    [Fact]
    public void LinesUpperAndLower_AreUndoneAndRedone()
    {
        File.WriteAllText(In("work", "t.md"), "Title\n");
        var session = Session(new StringWriter());
        session.Execute("lines t.md 1 upper");
        Assert.Equal("TITLE\n", File.ReadAllText(In("work", "t.md")));
        session.Execute("undo");
        Assert.Equal("Title\n", File.ReadAllText(In("work", "t.md")));
        session.Execute("redo");
        Assert.Equal("TITLE\n", File.ReadAllText(In("work", "t.md")));
        session.Execute("lines t.md 1 lower");
        session.Execute("undo");
        Assert.Equal("TITLE\n", File.ReadAllText(In("work", "t.md")));
        // A line without letters: nothing to change
        File.WriteAllText(In("work", "n.md"), "123\n");
        var (output, _, _, _) = Run("lines n.md 1 upper\n");
        Assert.Contains(Lang.T("Nothing changed: no lowercase letters in the lines"), output);
    }

    [Fact]
    public void Recent_SizesWithFullPaths_AndHistSizesWithAFilter()
    {
        ThreeOpened();
        var (output, errors, _, _) = Run("recent -s -l\nhist -s filter Drafts\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  " + In("work", "Drafts", "b.md") + "  2026-11-13 11:00  ", output);
        Assert.Contains(FileSizeFormatter.FormatSize(2048), output);
        // (hist filter: the row of b.md, numbered as in the whole history, with its size at the end)
        var row = output.Split('\n').Single(line => line.StartsWith("  1  b.md", StringComparison.Ordinal));
        Assert.EndsWith(FileSizeFormatter.FormatSize(2), row);
    }

    [Fact]
    public void Recent_Folder_TwoRowsAlike_GetTheFolderAboveThat()
    {
        Directory.CreateDirectory(In("work", "x", "Book"));
        Directory.CreateDirectory(In("work", "y", "Book"));
        File.WriteAllText(In("work", "x", "Book", "a.md"), "x\n");
        File.WriteAllText(In("work", "y", "Book", "a.md"), "y\n");
        FileHistory.Add(In("work", "x", "Book", "a.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "y", "Book", "a.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Save();
        var (output, _, _, _) = Run("recent -f\n");
        Assert.Contains("  1  Book/a.md (y)", output);
        Assert.Contains("  2  Book/a.md (x)", output);
    }

    [Fact]
    public void Names_WithFolder_OfAFileAtTheRoot_IsItsPath()
    {
        // (the root of the drive the tests run on: "C:\" on Windows, "/" on Linux and macOS)
        var root = Path.GetPathRoot(In("work"))!;
        var path = Path.Combine(root, "notes-beeline-test.md");
        Assert.Equal(new[] { path + " " + DialogText.FavoriteMissing },
            ShellSession.Names([(path, false)], false, withFolder: true));
        Assert.Equal(new[] { "work/" + "x.md " + DialogText.FavoriteMissing },
            ShellSession.Names([(In("work", "x.md"), false)], false, withFolder: true));
    }

    [UnixFact]
    public void Recent_Sizes_OfALink_AreTheSizesOfTheFileItPointsTo()
    {
        File.WriteAllText(In("work", "target.md"), new string('t', 3000));
        File.CreateSymbolicLink(In("work", "link.md"), In("work", "target.md"));
        FileHistory.Add(In("work", "link.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Save();
        var (output, _, _, _) = Run("recent -s\n");
        Assert.Contains(FileSizeFormatter.FormatSize(3000), output);
    }

    // ---- file ... > $name

    [Fact]
    public void FileToARegister_KeepsTheFullPath_AndLeavesFileAndTheLastListAsTheyWere()
    {
        Directory.CreateDirectory(In("work", "book"));
        File.WriteAllText(In("work", "book", "chapter-3.md"), "x\n");
        File.WriteAllText(In("work", "notes.md"), "y\n");
        var errors = new StringWriter();
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("peek notes.md");
        // (a register of that name already: its value is not put in, the name is the target)
        session.Execute("reg other something");
        session.Execute("file book/chapter-3.md > $other");
        Assert.Equal(In("work", "book", "chapter-3.md"), ShellRegisters.Get("other"));
        Assert.Contains("  $other = " + In("work", "book", "chapter-3.md"), output.ToString());
        Assert.Equal(In("work", "notes.md"), session.WorkedFile);
        Assert.Equal(In("work", "notes.md"), session.LastList.Single().Path);
        // A row of the last list, and $file
        session.Execute("ls book");
        session.Execute("file 1 > $first");
        Assert.Equal(In("work", "book", "chapter-3.md"), ShellRegisters.Get("first"));
        session.Execute("file $file > $current");
        Assert.Equal(In("work", "notes.md"), ShellRegisters.Get("current"));
        // From another directory it is the same file
        session.Execute("cd book");
        session.Execute("peek $current");
        Assert.Equal(string.Empty, errors.ToString());
    }

    [Fact]
    public void FileToARegister_IsRefused_ForAFileNotThere_ADirectory_AndANameSetByBeeline()
    {
        Directory.CreateDirectory(In("work", "book"));
        File.WriteAllText(In("work", "a.md"), "x\n");
        var (_, errors, _, _) = Run("file nothing.md > $x\nfile book > $x\nfile a.md > $calc\nfile a.md > other\n" +
                                    "file a.md b.md > $x\nfile a.md > $1x\n");
        Assert.Contains(Lang.F("Not found: {0}", In("work", "nothing.md")), errors);
        Assert.Contains(Lang.F("Not a file: {0} (reg name . keeps the directory you are in)", In("work", "book")), errors);
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "calc"), errors);
        Assert.Equal(3, errors.Split(Lang.T("Give a file and a register: file plot.md > $other")).Length - 1);
        Assert.Null(ShellRegisters.Get("x"));
    }

    [Fact]
    public void Tab_AfterFileAndAFile_OffersTheArrow()
    {
        File.WriteAllText(In("work", "a.md"), "x\n");
        Assert.Equal("file a.md >", Tab(Completion(), "file a.md "));
        Assert.Equal("file a.md", Tab(Completion(), "file a."));
        Assert.Contains("file file|n > $name", Run("help file\n").Output);
    }

    // ---- find -f, -b

    // Two storm.md in folders named drafts, one notes.md
    private void StormTree()
    {
        Directory.CreateDirectory(In("work", "novel", "part-1", "drafts"));
        Directory.CreateDirectory(In("work", "novel", "part-2", "scenes", "drafts"));
        File.WriteAllText(In("work", "novel", "part-1", "drafts", "storm.md"), "A calm sea.\nstorm later\n");
        File.WriteAllText(In("work", "novel", "part-2", "scenes", "drafts", "storm.md"), "The storm broke.\n");
        File.WriteAllText(In("work", "novel", "notes.md"), "x\n");
    }

    [Fact]
    public void Find_FolderAndName_AndNamesOnly_ToldApart_AndTheRowsAreTheSame()
    {
        StormTree();
        var (output, errors, _, session) = Run("find -b storm\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  storm.md (part-1/drafts)\n  2  storm.md (scenes/drafts)\n", output);
        Assert.Equal(In("work", "novel", "part-1", "drafts", "storm.md"), session.LastList[0].Path);
        (output, _, _, _) = Run("find -f storm\n");
        Assert.Contains("  1  drafts/storm.md (part-1)\n  2  drafts/storm.md (scenes)\n", output);
        // The default: the path from here
        (output, _, _, _) = Run("find storm\n");
        Assert.Contains("  1  " + Path.Combine("novel", "part-1", "drafts", "storm.md") + "\n", output);
        // A name only one row has: no folder
        (output, _, _, _) = Run("find -b notes\n");
        Assert.EndsWith("  2  notes.md\n", output);
        // -l wins
        (output, _, _, _) = Run("find -b -l storm\n");
        Assert.Contains("  1  " + In("work", "novel", "part-1", "drafts", "storm.md") + "\n", output);
    }

    [Fact]
    public void Find_Options_WithText_InAnyOrder_AndOneNotKnown()
    {
        StormTree();
        var (output, errors, _, session) = Run("find -b -t storm\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  storm.md (part-1/drafts):2  storm later\n", output);
        Assert.Contains("  2  storm.md (scenes/drafts):1  The storm broke.\n", output);
        Assert.Equal((2, 1), session.LastList[0].At);
        (output, _, _, _) = Run("find -f -l -b *.md -t storm\n");
        Assert.Contains(In("work", "novel", "part-1", "drafts", "storm.md") + ":2", output);
        var (_, wrong, _, _) = Run("find -z storm\nfind -b -q\n");
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -f folder/name, -b names only, -d dates, -h here only, -r again, -x regular expressions, -t text)", "-z"), wrong);
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -f folder/name, -b names only, -d dates, -h here only, -r again, -x regular expressions, -t text)", "-q"), wrong);
        // A name that starts with "-", in quotes
        File.WriteAllText(In("work", "-draft.md"), "x\n");
        (output, errors, _, _) = Run("find \"-draft\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("-draft.md", output);
    }

    [Fact]
    public void Tab_AfterFind_OffersTheOptionsNotGivenYet()
    {
        Assert.Equal("find -l", Tab(Completion(), "find "));
        Assert.Equal("find -b", Tab(Completion(), "find -b"));
        Assert.Equal("find -f -l", Tab(Completion(), "find -f "));
        Assert.Equal("find storm ", Tab(Completion(), "find storm "));
        Assert.Equal("find -t ", Tab(Completion(), "find -t "));
    }

    [Fact]
    public void Recent_TwoNamesInFoldersAlike_GetAsManyFoldersAsTellThemApart()
    {
        StormTree();
        FileHistory.Add(In("work", "novel", "part-1", "drafts", "storm.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "novel", "part-2", "scenes", "drafts", "storm.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Save();
        var (output, _, _, _) = Run("recent\n");
        Assert.Contains("  1  storm.md (scenes/drafts)", output);
        Assert.Contains("  2  storm.md (part-1/drafts)", output);
    }

    // ---- > $name after calc, again and the lists

    [Fact]
    public void Calc_ToARegister_KeepsTheResultThereAndInCalc_AndAddsWithTwoArrows()
    {
        var (output, errors, _, _) = Run("calc 22 * 3500 > $words\ncalc $words / 70 > $perday\ncalc 1 + 1 >> $words\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("77000\n2", ShellRegisters.Get("words"));
        Assert.Equal("1100", ShellRegisters.Get("perday"));
        Assert.Equal("2", ShellRegisters.Calc);
        Assert.Contains("  $words = 77000\n", output);
        // (>>: the result shown too, as the register shows only its first line)
        Assert.Contains("\n2\n", output);
        var (_, wrong, _, _) = Run("calc 1 > $file\ncalc > $x\ncalc 1 / 0 > $x\n");
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "file"), wrong);
        Assert.Contains(Lang.T("Give a calculation: calc 2 + 3 * 4"), wrong);
        Assert.Contains(Lang.T("Division by zero"), wrong);
        Assert.Null(ShellRegisters.Get("x"));
    }

    [Fact]
    public void Again_ToARegister_KeepsTheCommandsAsTyped_TheOldestFirst_ForRun()
    {
        CommandHistory.Clear();
        try
        {
            File.WriteAllText(In("work", "log.md"), "# Log\n");
            var errors = new StringWriter();
            var output = new StringWriter();
            var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
            // (as typed at the prompt: newest first in "again", 1 the last)
            foreach (var typed in new[] { "pwd", "insert log.md bottom First $date", "insert log.md bottom Second" })
            {
                CommandHistory.Add(typed);
            }

            session.Execute("again 1-2 > $tidy");
            Assert.Equal("insert log.md bottom First $date\ninsert log.md bottom Second", ShellRegisters.Get("tidy"));
            // The other way round is the same, and >> adds
            session.Execute("again 2-1 > $same");
            Assert.Equal(ShellRegisters.Get("tidy"), ShellRegisters.Get("same"));
            session.Execute("again 3 >> $tidy");
            Assert.EndsWith("\npwd", ShellRegisters.Get("tidy"));
            Assert.Equal(string.Empty, errors.ToString());
            // Run: the $date is put in when it runs
            ShellRegisters.Set("tidy", "insert log.md bottom First $date\ninsert log.md bottom Second");
            session.Execute("run $tidy");
            Assert.Equal("# Log\nFirst " + IsoDateTime.Local(DateTime.UtcNow, "yyyy-MM-dd") + "\nSecond\n", File.ReadAllText(In("work", "log.md")));
            session.Execute("again 9 > $x");
            session.Execute("again 2-x > $x");
            Assert.Contains(Lang.F("No command {0}: {1} are kept (again lists them)", 9, 3), errors.ToString());
            Assert.Contains(Lang.T("Give the numbers of the commands: again 3 > $tidy, again 3-5 > $tidy"), errors.ToString());
            Assert.Null(ShellRegisters.Get("x"));
            // Not run as "again 1"
            Assert.Null(ShellSession.AgainNumber("again 1 > $x"));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Lists_ToARegister_KeepTheFullPathsOfTheRowsShown()
    {
        StormTree();
        var (output, errors, _, _) = Run("find -b storm > $storms\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "novel", "part-1", "drafts", "storm.md") + "\n" +
                     In("work", "novel", "part-2", "scenes", "drafts", "storm.md"), ShellRegisters.Get("storms"));
        // The list is shown too
        Assert.Contains("  1  storm.md (part-1/drafts)", output);
        // History: only the rows a filter shows, and >> adds
        FileHistory.Add(In("work", "novel", "notes.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "novel", "part-1", "drafts", "storm.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Save();
        Run("hist filter notes > $h\nrecent >> $h\n");
        Assert.Equal(In("work", "novel", "notes.md") + "\n" + In("work", "novel", "part-1", "drafts", "storm.md") + "\n" +
                     In("work", "novel", "notes.md"), ShellRegisters.Get("h"));
        // An empty list leaves the register
        (output, _, _, _) = Run("find nothing-at-all > $storms\n");
        Assert.Contains(Lang.F("${0} is not changed: the list is empty", "storms"), output);
        Assert.Contains("part-1", ShellRegisters.Get("storms"));
        var (_, wrong, _, _) = Run("find storm > $calc\nfile novel/notes.md >> $y\n");
        Assert.Contains(Lang.F("${0} is set by Beeline: it is not a register to set or take away", "calc"), wrong);
        Assert.Contains(Lang.T("file keeps one path: file plot.md > $other (lines ... >> $name adds lines)"), wrong);
        Assert.Null(ShellRegisters.Get("y"));
    }

    [Fact]
    public void Target_IsOnlyARegisterAtTheEnd()
    {
        Assert.Equal(("2 * 3", "x", false), ShellSession.TargetAtEnd("2 * 3 > $x"));
        Assert.Equal(("3-5", "tidy", true), ShellSession.TargetAtEnd("3-5 >> $Tidy"));
        Assert.Null(ShellSession.TargetAtEnd("-t a > b"));
        Assert.Null(ShellSession.TargetAtEnd("-t > $x and more"));
        Assert.Equal("a >> $$x", ShellSession.ProtectTargetAtEnd("a >> $x"));
        Assert.Equal("a > $x b", ShellSession.ProtectTargetAtEnd("a > $x b"));
    }

    // ---- find alone, find -r

    [Fact]
    public void Find_Alone_ShowsTheLastSearchAgain_FromAnotherDirectory_AsItWasFound()
    {
        StormTree();
        var errors = new StringWriter();
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("find -t storm");
        session.Execute("cd novel/part-1");
        output.GetStringBuilder().Clear();
        session.Execute("find");
        var shown = output.ToString();
        Assert.StartsWith(Lang.F("Last search: {0} in {1} ({2})", "-t storm", In("work"), IsoDateTime.Local(DateTime.UtcNow, "HH:mm")),
            shown.Replace(IsoDateTime.Local(DateTime.UtcNow.AddMinutes(-1), "HH:mm"), IsoDateTime.Local(DateTime.UtcNow, "HH:mm")));
        // The rows as found: the path from the directory searched, and the line
        Assert.Contains("  1  " + Path.Combine("novel", "part-1", "drafts", "storm.md") + ":2  storm later", shown);
        Assert.Equal(In("work", "novel", "part-1", "drafts", "storm.md"), session.LastList[0].Path);
        Assert.Equal((2, 1), session.LastList[0].At);
        // Shown another way, without a new search
        output.GetStringBuilder().Clear();
        session.Execute("find -b");
        Assert.Contains("  1  storm.md (part-1/drafts):2  storm later", output.ToString());
        // A file gone since: marked
        File.Delete(In("work", "novel", "part-2", "scenes", "drafts", "storm.md"));
        output.GetStringBuilder().Clear();
        session.Execute("find");
        Assert.Contains("storm.md " + DialogText.FavoriteMissing + ":1  The storm broke.", output.ToString());
        Assert.Equal(string.Empty, errors.ToString());
    }

    [Fact]
    public void FindR_SearchesAgain_WhereTheLastSearchWasMade()
    {
        StormTree();
        var errors = new StringWriter();
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("find storm");
        session.Execute("cd novel/part-1");
        File.WriteAllText(In("work", "novel", "storm-notes.md"), "x\n");
        output.GetStringBuilder().Clear();
        session.Execute("find -r -b");
        var shown = output.ToString();
        Assert.StartsWith(Lang.F("Search again: {0} in {1}", "storm", In("work")), shown);
        Assert.Contains("storm-notes.md", shown);
        Assert.Equal(3, session.LastList.Count);
        // It is the last search now
        output.GetStringBuilder().Clear();
        session.Execute("find");
        Assert.Contains("storm-notes.md", output.ToString());
        Assert.Equal(string.Empty, errors.ToString());
    }

    [Fact]
    public void Find_WithoutASearchYet_AndFindRWithAName_AreTold()
    {
        var (_, errors, _, _) = Run("find\nfind -r\n");
        Assert.Contains(Lang.T("Write a name or a text to search for") + " (find plot, find *.md, find -t storm)", errors);
        Assert.Contains(Lang.T("No search yet: find plot, find -t storm"), errors);
        StormTree();
        (_, errors, _, _) = Run("find storm\nfind -r storm\n");
        Assert.Contains(Lang.T("find -r makes the last search again: give no name or text after it"), errors);
        Assert.Equal("find -r", Tab(Completion(), "find -r"));
        Assert.Contains("find -r", Run("help find\n").Output);
    }

    // ---- forget

    // Something kept while Beeline runs: commands typed, $clip, and (in the script) $peek, $calc, a search, an undo step
    private const string Memory = "peek t.md\ncalc 6 * 7\nfind t.md\ninsert t.md bottom two\nreg keep this\n";

    private void MemoryBefore()
    {
        CommandHistory.Clear();
        File.WriteAllText(In("work", "t.md"), "one\n");
        CommandHistory.Add("pwd");
        ShellRegisters.Clip = "copied";
    }

    [Fact]
    public void Forget_AfterYes_ForgetsWhatIsKeptWhileBeelineRuns_AndKeepsWhatIsSaved()
    {
        try
        {
            MemoryBefore();
            var (output, errors, _, session) = Run(Memory + "forget\nfind -r\nundo\n", yes: true);
            Assert.Contains(Lang.T("Forgotten: the commands typed, $clip, $peek, recent peeks, $out, $calc, what & repeats, the last search and the undo steps"),
                output);
            Assert.Empty(CommandHistory.Of());
            Assert.Null(ShellRegisters.Clip);
            Assert.Null(ShellRegisters.Peek);
            Assert.Null(ShellRegisters.Calc);
            // The registers, $file and the file stay
            Assert.Equal("this", ShellRegisters.Get("keep"));
            Assert.Equal(In("work", "t.md"), session.WorkedFile);
            // No search to make again, no step to undo: the line put in stays
            Assert.Contains(Lang.T("No search yet: find plot, find -t storm"), errors);
            Assert.Equal("one\ntwo\n", File.ReadAllText(In("work", "t.md")));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Forget_IsAsked_AndWithoutYesNothingIsForgotten()
    {
        try
        {
            MemoryBefore();
            var (output, errors, _, _) = Run(Memory + "forget\nundo\nforget all\n");
            Assert.Contains(Lang.T("Nothing forgotten"), output);
            Assert.Equal("copied", ShellRegisters.Clip);
            Assert.Equal("42", ShellRegisters.Calc);
            Assert.NotEmpty(CommandHistory.Of());
            // The undo step was kept: undo took the line back
            Assert.Equal("one\n", File.ReadAllText(In("work", "t.md")));
            Assert.Contains(Lang.T("forget takes nothing after it"), errors);
            Assert.Contains("forget", Run("help forget\n").Output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- -t text in recent, hist and fav

    // Three files opened, newest first: c.md (a heading, then storm), b.md (no storm), a.md (storm on line 1)
    private void ThreeWithText()
    {
        File.WriteAllText(In("work", "a.md"), "storm at sea\n");
        File.WriteAllText(In("work", "b.md"), "calm\n");
        File.WriteAllText(In("work", "c.md"), "# Chapter 3\n\nThe storm came.\n");
        FileHistory.Add(In("work", "a.md"), new DateTime(2026, 11, 13, 9, 0, 0));
        FileHistory.Add(In("work", "b.md"), new DateTime(2026, 11, 13, 10, 0, 0));
        FileHistory.Add(In("work", "c.md"), new DateTime(2026, 11, 13, 11, 0, 0));
        FileHistory.Save();
    }

    [Fact]
    public void RecentWithText_ShowsTheFilesWithIt_AndTheLine_NumberedAsTheWholeList()
    {
        ThreeWithText();
        var (output, errors, _, session) = Run("recent -t STORM\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  c.md:3  The storm came.\n", output);
        Assert.Contains("  3  a.md:1  storm at sea\n", output);
        Assert.DoesNotContain("b.md", output);
        // Row 1 opens at the line found
        Assert.Equal((3, 1), session.LastList[0].At);
        Assert.Equal(In("work", "b.md"), session.LastList[1].Path);
        // -t *: the first line of each; a pattern: the first heading
        (output, _, _, _) = Run("recent -t *\n");
        Assert.Contains("  2  b.md:1  calm\n", output);
        (output, _, _, _) = Run("recent -t \"# *\"\n");
        Assert.Contains("  1  c.md:1  # Chapter 3\n", output);
        Assert.DoesNotContain("a.md", output);
        // None
        (output, _, _, _) = Run("recent -t nothing-at-all\n");
        Assert.Contains(Lang.F("No file has {0} in a line", "nothing-at-all"), output);
    }

    [Fact]
    public void HistWithText_TakesTheOtherOptions_AFilter_AndARegister()
    {
        ThreeWithText();
        var (output, errors, _, _) = Run("hist -n -t storm\nhist filter c.md -t storm\nhist -t storm > $stormy\n");
        Assert.Equal(string.Empty, errors);
        // -n: sorted by name, a.md first
        Assert.Contains("  1  a.md:1  storm at sea\n  3  c.md:3  The storm came.\n", output);
        Assert.Equal(3, output.Split("c.md:3  The storm came.").Length - 1);
        Assert.Equal(In("work", "c.md") + "\n" + In("work", "a.md"), ShellRegisters.Get("stormy"));
        var (_, wrong, _, _) = Run("recent -t\n");
        Assert.Contains(Lang.T("Give a text after -t: recent -t storm, recent -t *"), wrong);
    }

    [Fact]
    public void FindWithText_InQuotes_IsTheTextWithoutThem()
    {
        File.WriteAllText(In("work", "h.md"), "# Title\n");
        var (output, errors, _, _) = Run("find -t \"# T*\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("h.md:1  # Title", output);
    }

    [Fact]
    public void TextOption_IsTheLastPart_AfterMinusT()
    {
        Assert.Equal(("-n", "storm"), ShellSession.TextOption("-n -t storm"));
        Assert.Equal(("", "# *"), ShellSession.TextOption("-t \"# *\""));
        Assert.Equal(("filter draft", "a b"), ShellSession.TextOption("filter draft -t a b"));
        Assert.Equal(("-l", ""), ShellSession.TextOption("-l -t"));
        Assert.Equal(("-l filter x-t", (string?)null), ShellSession.TextOption("-l filter x-t"));
    }

    // ---- words, word, lines title

    private const string WordLine = "This is a line of text, that I want to change, with a few commands...";

    [Fact]
    public void Words_ShowsTheWordsOfALineNumbered_AndMakesTheFileTheFileWorkedOn()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\n" + WordLine + "\n");
        var (output, errors, _, session) = Run("words n.md 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  #1:1 This  #2:6 is  #3:9 a  #4:11 line  #5:16 of  #6:19 text  #7:25 that", output);
        Assert.Contains(Lang.F("{0}, line {1}: {2} words", In("work", "n.md"), 2, 15), output);
        Assert.Equal(In("work", "n.md"), session.WorkedFile);
        Assert.Equal((2, 1), session.LastList[0].At);
        (output, _, _, _) = Run("words n.md +1\n");
        Assert.Contains("  #1:3 Notes\n", output);
    }

    [Fact]
    public void Word_ChangesWordsByNumber_KeepsTheFile_AndUndoTakesItBack()
    {
        File.WriteAllBytes(In("work", "n.md"), [.. System.Text.Encoding.UTF8.GetPreamble()
, .. System.Text.Encoding.UTF8.GetBytes("# Notes\r\n" + WordLine + "\r\n")]);
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
        session.Execute("word n.md 2 9 replace wish");
        session.Execute("word $file 2 14 before handful of");
        session.Execute("word $file +2 1-4 title");
        Assert.Equal(string.Empty, errors.ToString());
        var bytes = File.ReadAllBytes(In("work", "n.md"));
        // The byte order mark and the line endings kept
        Assert.True(bytes.Take(3).SequenceEqual(System.Text.Encoding.UTF8.GetPreamble()));
        Assert.Equal("# Notes\r\nThis Is A Line of text, that I wish to change, with a handful of few commands...\r\n",
            System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
        Assert.Contains(Lang.F("{0}: line {1} changed", In("work", "n.md"), 2), output.ToString());
        // The words numbered again after a change
        Assert.Contains("#14:55 handful  #15:63 of  #16:66 few", output.ToString());
        session.Execute("undo");
        session.Execute("undo");
        session.Execute("undo");
        Assert.Contains(WordLine, File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void Word_IsRefused_ForAWordNotThere_AnActionNotKnown_AndATextMissingOrTooMuch()
    {
        File.WriteAllText(In("work", "n.md"), "one two\n");
        var (_, errors, _, _) = Run("word n.md 1 3 delete\nword n.md 1 1 sideways\nword n.md 1 1 replace\n" +
                                    "word n.md 1 1 upper now\nword n.md 5 1 delete\nword n.md 1 x delete\nword n.md 1\n" +
                                    "words n.md\n");
        Assert.Contains(Lang.F("Line {0} has {1} words: {2} is not one", 1, 2, 3), errors);
        Assert.Contains(Lang.F("Not taken: {0} (replace, before, after, delete, move, upper, lower, title or break)", "sideways"), errors);
        Assert.Contains(Lang.F("Give the text: word notes.md 12 9 {0} wish", "replace"), errors);
        Assert.Contains(Lang.F("Nothing goes after {0}: word notes.md 12 9 {0}", "upper"), errors);
        Assert.Contains(Lang.F("{0} has one line", In("work", "n.md")), errors);
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "x"), errors);
        // (word with a file and a line only: words was meant)
        Assert.Contains(Lang.T("To see the words of a line: words notes.md 12 (word changes them)"), errors);
        Assert.Contains(Lang.T("Give a file and a line: words notes.md 12"), errors);
        Assert.Equal("one two\n", File.ReadAllText(In("work", "n.md")));
        var (output, _, _, _) = Run("word n.md 1 1 lower\n");
        Assert.Contains(Lang.T("Nothing changed: the words are so already"), output);
    }

    [Fact]
    public void LinesTitle_AndTab_AfterWordAndLines()
    {
        File.WriteAllText(In("work", "n.md"), "# my notes on the storm\nAlready Title\n");
        var (output, errors, _, _) = Run("lines n.md 1 title\nlines n.md 2 title\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# My Notes On The Storm\nAlready Title\n", File.ReadAllText(In("work", "n.md")));
        Assert.Contains(Lang.T("Nothing changed: the words start with capitals already"), output);
        Assert.Equal("word n.md 1 2 replace", Tab(Completion(), "word n.md 1 2 "));
        Assert.Equal("word n.md 1 2 title", Tab(Completion(), "word n.md 1 2 ti"));
        Assert.Equal("lines n.md 1 title", Tab(Completion(), "lines n.md 1 ti"));
        Assert.Contains("words [-p] [file|n] [line]", Run("help words\n").Output);
    }

    // ---- words -p, word -p

    [Fact]
    public void WordsAndWord_WithP_TakeAllBetweenBlanks()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\n" + WordLine + "\nKeep **bold** and a/b here.\n");
        var (output, errors, _, _) = Run("words -p n.md 2\nword -p n.md 2 6 replace note:\n" +
                                         "word -p n.md 2 15 replace commands.\nword -p n.md 3 2 title\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  #1:1 This  #2:6 is  #3:9 a  #4:11 line  #5:16 of  #6:19 text,  #7:25 that", output);
        Assert.Contains("#15:59 commands...", output);
        Assert.Equal("# Notes\nThis is a line of note: that I want to change, with a few commands.\n" +
                     "Keep **Bold** and a/b here.\n", File.ReadAllText(In("work", "n.md")));
        // Numbered again in the same way after the change
        Assert.Contains("  #1:1 Keep  #2:6 **Bold**  #3:15 and  #4:19 a/b  #5:23 here.", output);
        // Without -p, a/b is two words
        (output, _, _, _) = Run("words n.md 3\n");
        Assert.Contains("#4:19 a  #5:21 b  #6:23 here", output);
        var (_, wrong, _, _) = Run("words -x n.md 3\nword -q n.md 3 1 upper\n");
        Assert.Contains(Lang.F("Not taken: {0} (-p: words between blanks, with punctuation)", "-x"), wrong);
        Assert.Contains(Lang.F("Not taken: {0} (-p: words between blanks, with punctuation)", "-q"), wrong);
        Assert.Equal("word -p n.md 1 2 replace", Tab(Completion(), "word -p n.md 1 2 "));
        Assert.Equal("words -p", Tab(Completion(), "words -"));
    }

    // ---- run with words, a register as the start of a command

    [Fact]
    public void Run_WithWords_PutsThemInForDollarOneAndTwo_AndAddsThemToAScriptOfOneLine()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\nThe letter.\n");
        var (output, errors, _, _) = Run("peek n.md 1\nreg test words\nrun $test $file 2\n" +
                                         "reg check words $1 $2\nrun $check n.md +2\n" +
                                         "reg tidy = word $1 2 1 upper\nreg tidy += word $1 2 2 upper\nrun $tidy n.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("words " + In("work", "n.md") + " 2\n", output);
        Assert.Contains("words n.md +2\n", output);
        Assert.Equal("# Notes\nTHE LETTER.\n", File.ReadAllText(In("work", "n.md")));
        // $* all, a word with blanks as one; and the registers keep $1 as typed
        (output, _, _, _) = Run("reg every echo [$*]\nrun $every one \"two three\"\n");
        Assert.Contains("echo [one \"two three\"]\n", output);
        Assert.Equal("words $1 $2", ShellRegisters.Get("check"));
    }

    [Fact]
    public void Run_WithWordsThatDoNotFit_IsRefused_AndWithoutWordsAScriptIsAsBefore()
    {
        var (_, errors, _, _) = Run("reg check words $1 $2\nrun $check a.md\n");
        Assert.Contains(Lang.F("The script takes {0} words ($1 to ${0}): {1} given", 2, 1), errors);
        (_, errors, _, _) = Run("run $check a.md 2 3\n");
        Assert.Contains(Lang.F("The script takes {0} words ($1 to ${0}): {1} given", 2, 3), errors);
        // Without words: a script with $1 is refused ($* alone is nothing)
        (_, errors, _, _) = Run("reg some echo $1 $*\nrun $some\n");
        Assert.Contains(Lang.F("The script takes 1 word ($1): {0} given", 0), errors);
        (_, errors, _, _) = Run("reg every echo [$*]\nrun $every\n");
        Assert.Equal(string.Empty, errors);
        (_, errors, _, _) = Run("reg two = pwd\nreg two += pwd\nrun $two x\n");
        Assert.Contains(Lang.T("The script has no $1: write $1, $2 ... where the words go (reg tidy = trim $1)"), errors);
        // A file whose name has a blank is still a file
        File.WriteAllText(In("work", "my script.txt"), "pwd\n");
        var (output, wrong, _, _) = Run("run my script.txt\n");
        Assert.Equal(string.Empty, wrong);
        Assert.Contains(In("work") + "\n", output);
        // A file with words
        File.WriteAllText(In("work", "w.txt"), "echo got $1\n");
        (output, _, _, _) = Run("run w.txt here\n");
        Assert.Contains("got here\n", output);
    }

    [Fact]
    public void ARegisterOfOneLine_IsTheStartOfACommand()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\nThe letter.\n");
        var (output, errors, _, _) = Run("reg w words\n$w n.md 2\nreg up word $$file 2 1 upper\npeek n.md\n$up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  #1:1 The  #2:5 letter\n", output);
        Assert.Equal("# Notes\nTHE letter.\n", File.ReadAllText(In("work", "n.md")));
        var (_, wrong, _, _) = Run("reg two = pwd\nreg two += pwd\n$two\n$nothere x\n$file x\n");
        Assert.Contains(Lang.F("${0} has more than one line: run ${0} runs it", "two"), wrong);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "$nothere"), wrong);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "$file"), wrong);
    }

    // ---- reg -t

    [Fact]
    public void RegT_FindsRegistersByNameAndValue_AndShowsALaterLineFound()
    {
        var (output, errors, _, _) = Run("reg notes = First idea\nreg notes += A calm sea\nreg notes += The STORM came\n" +
                                         "reg chap3 C:\\Writing\\03-storm.md\nreg other plain\nreg -t storm\n");
        Assert.Equal(string.Empty, errors);
        // (the rows of reg -t after the lines reg wrote when the registers were set)
        var found = output[output.IndexOf("  $chap3 C:", output.IndexOf("$other = plain", StringComparison.Ordinal), StringComparison.Ordinal)..];
        Assert.Contains("$chap3", found);
        Assert.Contains("$notes", found);
        Assert.Contains(Lang.F("line {0}: {1}", 3, "The STORM came"), found);
        Assert.DoesNotContain("$other", found);
        // By name, with a pattern; the first line found: no line shown under it
        (output, _, _, _) = Run("reg -t chap*\nreg -t first\n");
        Assert.Contains("$chap3", output);
        Assert.DoesNotContain(Lang.F("line {0}: {1}", 1, "First idea"), output);
        Assert.DoesNotContain("$other", output);
    }

    [Fact]
    public void RegT_SearchesTheNamesSetByBeelineToo_AndTellsWhenNoneHasIt()
    {
        var (output, errors, _, _) = Run("calc 6 * 7\nreg -t 42\nreg -t nothing-here\n");
        Assert.Equal(string.Empty, errors);
        // ($pwd can have 42 in it too, as the temporary folder of a test machine: $calc is a row, not the first)
        Assert.Contains(Lang.T("Set by Beeline:") + "\n", output);
        Assert.Matches(@"\n  \$calc +42\n", output);
        Assert.Contains(Lang.F("No register with {0} in the name or the value", "nothing-here"), output);
        var (_, wrong, _, _) = Run("reg -t\n");
        Assert.Contains(Lang.T("Give a text: reg -t storm (or chap*)"), wrong);
        Assert.Equal("reg -t", Tab(Completion(), "reg -t"));
        Assert.Contains("reg -t text", Run("help reg\n").Output);
    }

    // ---- Review of 1.5.6

    [Fact]
    public void Run_AComment_WithDollarTwo_IsLeftAsItIs_AndAScriptThatSetsARegisterKeepsDollarOne()
    {
        File.WriteAllText(In("work", "tidy.txt"), "# $2 is the line\necho got $1\n");
        var (output, errors, _, _) = Run("run tidy.txt a.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("got a.md\n", output);
        // A reg line keeps $1 as text, without words
        File.WriteAllText(In("work", "make.txt"), "reg check words $1 $2\n");
        (_, errors, _, _) = Run("run make.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("words $1 $2", ShellRegisters.Get("check"));
    }

    [Fact]
    public void Run_TheWords_AreNotPutInTwice_AndAWordWithBlanksAndQuotesIsRefused()
    {
        var (output, errors, _, _) = Run("reg s echo [$1]\nrun $s $$date\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("[$date]\n", output);
        File.WriteAllText(In("work", "notes$draft.md"), "x\n");
        (output, errors, _, _) = Run("reg t echo [$1]\nrun $t notes$draft.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("[notes$draft.md]\n", output);
        (_, errors, _, _) = Run("reg v a \"b\" c\nrun $t $v\n");
        Assert.Contains(Lang.F("A word with blanks and quotes cannot be given to a script: {0}", "a \"b\" c"), errors);
    }

    [Fact]
    public void ARegisterAsTheStartOfACommand_MustStartWithACommand_AndIsReadAgainFirst()
    {
        File.WriteAllText(In("work", "plot2.md"), "x\n");
        var (_, errors, _, _) = Run("file plot2.md > $r\n$r\nreg note Buy ink\n$note\n");
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "r"), errors);
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "note"), errors);
        // Edited by hand: the new value
        Run("reg w pwd\n");
        File.WriteAllText(In("data", ShellRegisters.FileName), "w\techo new\n");
        var (output, _, _, _) = Run("$w value\n");
        Assert.Contains("new value\n", output);
    }

    [Fact]
    public void ARegisterThatRunsAgain_IsAgain_AsTyped()
    {
        CommandHistory.Clear();
        try
        {
            var (output, errors) = (new StringWriter(), new StringWriter());
            var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), false);
            CommandHistory.Add("echo hello");
            session.Execute("reg a again 1");
            session.Execute("$a");
            Assert.Equal(string.Empty, errors.ToString());
            Assert.Contains("hello\n", output.ToString().Replace("\r\n", "\n"));
            // again with nothing typed: told so
            CommandHistory.Clear();
            session.Execute("again 1 > $x");
            Assert.Contains(Lang.T("No commands typed: in a script they are not kept"), errors.ToString());
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void ATarget_IsOnlyOneTyped_NotOneInAValueOrWrittenWithTwoDollars()
    {
        File.WriteAllText(In("work", "a.md"), "a > $b\n");
        var (output, errors, _, _) = Run("reg q a > $$b\nfind -t $q\nfind -t a > $$y\n");
        Assert.Equal(string.Empty, errors);
        Assert.Null(ShellRegisters.Get("b"));
        Assert.Null(ShellRegisters.Get("y"));
        Assert.Contains("a.md:1", output);
    }

    [Fact]
    public void HistT_WithoutAText_NamesHist_AndFindTellsAFileGone()
    {
        var (_, errors, _, _) = Run("hist -t\n");
        Assert.Contains(Lang.T("Give a text after -t: hist -t storm, hist -t *"), errors);
        File.WriteAllText(In("work", "gone.md"), "x\n");
        Run("find gone\n");
        File.Delete(In("work", "gone.md"));
        var output = Run("find\nfind -l\n").Output;
        // "(missing)", and with -l the full path alone
        Assert.Contains("gone.md " + DialogText.FavoriteMissing, output);
        Assert.Contains("  1  " + In("work", "gone.md") + "\n", output);
    }

    [Fact]
    public void Names_TwoRowsAlikeUpToTheRoot_DoNotShowTheRootAsAFolder()
    {
        var root = Path.GetPathRoot(In("work"))!;
        var one = Path.Combine(root, "a", "x.md");
        var two = Path.Combine(root, "b", "a", "x.md");
        var names = ShellSession.Names([(one, false), (two, false)], false);
        // ("a" and "b/a" tell them apart: the root is no folder name to show)
        Assert.Equal("x.md (a) " + DialogText.FavoriteMissing, names[0]);
        Assert.Equal("x.md (b/a) " + DialogText.FavoriteMissing, names[1]);
    }

    [Fact]
    public void Words_OneWord_AnEmptyLine_AndATextOfSeveralLines_AreToldPlainly()
    {
        File.WriteAllText(In("work", "w.md"), "Hello\n\n");
        var (output, errors, _, _) = Run("words w.md 1\nword w.md 2 1 upper\nreg two = a\nreg two += b\n" +
                                         "word w.md 1 1 replace $two\n");
        Assert.Contains(Lang.F("{0}, line {1}: 1 word", In("work", "w.md"), 1), output);
        Assert.Contains(Lang.F("Line {0} has no words", 2), errors);
        Assert.Contains(Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", "two"), errors);
        Assert.Equal("Hello\n\n", File.ReadAllText(In("work", "w.md")));
    }

    [UnixFact]
    public void Run_AFileWithQuotesAndBlanksInItsName_IsRefusedAsAWord_NotSplit()
    {
        File.WriteAllText(In("work", "my \"odd\" notes.md"), "x\n");
        var (_, errors, _, _) = Run("reg s echo [$1]\nfind odd\nfile 1\nrun $s $file\n");
        Assert.Contains(Lang.F("A word with blanks and quotes cannot be given to a script: {0}",
            In("work", "my \"odd\" notes.md")), errors);
    }

    [UnixFact]
    public void ARegisterHoldingAPath_IsNotTakenAsAPeekSearch_OnLinuxAndMacOs()
    {
        File.WriteAllText(In("work", "p.md"), "x\n");
        var (output, errors, _, _) = Run("file p.md > $r\n$r\n");
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "r"), errors);
        Assert.DoesNotContain("match", output);
    }

    // ---- 1.5.7: shift up and down, sections, @ and $line, changed files in the history

    private const string Book = "# Book\n\n## A\n\naaa\n\n## B\n\nbbb\n\n## C\n\nccc\n";

    [Theory]
    [InlineData("up", true, 1)]
    [InlineData("Down", false, 1)]
    [InlineData("down 3", false, 3)]
    [InlineData("UP  2", true, 2)]
    [InlineData("up 99999999999", true, int.MaxValue)]
    public void Step_TakesUpAndDownWithACount(string place, bool up, int count)
    {
        Assert.Equal((up, count), ShellSession.Step(place));
    }

    [Theory]
    [InlineData("upper")]
    [InlineData("up 0")]
    [InlineData("up x")]
    [InlineData("down 2 3")]
    [InlineData("Done")]
    public void Step_IsNullForAnotherPlace(string place)
    {
        Assert.Null(ShellSession.Step(place));
    }

    [Fact]
    public void Shift_UpAndDown_MovesLinesByLines_AndStopsAtTheTopAndBottom()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\nthree\nfour\n");
        var (output, errors, _, _) = Run("shift l.md 3 up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nthree\ntwo\nfour\n", File.ReadAllText(In("work", "l.md")));
        Assert.Contains(Lang.F("{0}: line moved to line {1}", In("work", "l.md"), 2), output);
        Run("shift l.md 1-2 down 9\n");
        Assert.Equal("two\nfour\none\nthree\n", File.ReadAllText(In("work", "l.md")));
        Run("shift l.md 4 up 2\n");
        Assert.Equal("two\nthree\nfour\none\n", File.ReadAllText(In("work", "l.md")));
        (output, _, _, _) = Run("shift l.md 1 up\n");
        Assert.Contains(Lang.T("Nothing moved: the lines are there already"), output);
        // ("Up" in quotes: a heading of that name)
        File.WriteAllText(In("work", "h.md"), "x\n## Up\ny\n");
        Run("shift h.md 3 \"Up\"\n");
        Assert.Equal("x\n## Up\ny\n", File.ReadAllText(In("work", "h.md")));
        Run("shift h.md 1 \"Up\"\n");
        Assert.Equal("## Up\nx\ny\n", File.ReadAllText(In("work", "h.md")));
    }

    [Fact]
    public void ShiftSection_UpAndDown_PassesTheSectionsOfItsLevel_AndKeepsTheBlankLines()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        var (output, errors, _, _) = Run("shift -s n.md C up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Book\n\n## A\n\naaa\n\n## C\n\nccc\n\n## B\n\nbbb\n", File.ReadAllText(In("work", "n.md")));
        Assert.Contains(Lang.F("{0}: section {1} ({2} lines) moved to line {3}", In("work", "n.md"), "C", 3, 7), output);
        Run("shift -s n.md A down 5\n");
        Assert.Equal("# Book\n\n## C\n\nccc\n\n## B\n\nbbb\n\n## A\n\naaa\n", File.ReadAllText(In("work", "n.md")));
        // The first of its level under # Book: nothing above it at its level
        (output, _, _, _) = Run("shift -s n.md C up\n");
        Assert.Contains(Lang.F("Nothing moved: no section above {0} at its level", "C"), output);
        (output, _, _, _) = Run("shift -s n.md A down\n");
        Assert.Contains(Lang.F("Nothing moved: no section below {0} at its level", "A"), output);
        Assert.Equal("# Book\n\n## C\n\nccc\n\n## B\n\nbbb\n\n## A\n\naaa\n", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void ShiftSection_TakesItsSubsections_AFileWithoutBlankLines_AndAPlace()
    {
        File.WriteAllText(In("work", "s.md"), "## A\na\n### A1\na1\n## B\nb\n");
        Run("shift -s s.md A down\n");
        Assert.Equal("## B\nb\n## A\na\n### A1\na1\n", File.ReadAllText(In("work", "s.md")));
        // A subsection passes the subsections of its heading only
        var (output, _, _, _) = Run("shift -s s.md A1 up\n");
        Assert.Contains(Lang.F("Nothing moved: no section above {0} at its level", "A1"), output);
        // By the line of the heading ("+3", as @ gives it), and to a place
        Run("shift -s s.md +3 top\n");
        Assert.Equal("## A\na\n### A1\na1\n## B\nb\n", File.ReadAllText(In("work", "s.md")));
        Run("shift -s s.md B +1\n");
        Assert.Equal("## B\nb\n## A\na\n### A1\na1\n", File.ReadAllText(In("work", "s.md")));
    }

    [Fact]
    public void ShiftSection_TellsWhatItCannotDo_AndChangesNothing()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        File.WriteAllText(In("work", "i.md"), "intro\n## A\na\n");
        var (_, errors, _, _) = Run("shift -s i.md 1 down\nshift -s n.md 99 up\nshift -s n.md Nothing up\n" +
                                    "shift -s n.md B\nshift -s n.md B bbb\nshift -s n.md B +9\n");
        Assert.Contains(Lang.F("Line {0} is above the first heading: give a heading (shift -s notes.md Ideas up)", 1),
            errors);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "n.md"), 13), errors);
        Assert.Contains(Lang.F("No heading {0} in {1}", "Nothing", "n.md"), errors);
        Assert.Contains(Lang.F("Give a file, a heading and the place: {0} -s notes.md Ideas up", "shift"), errors);
        Assert.Contains(Lang.F("No heading {0} in {1} (or +12, top, bottom)", "bbb", "n.md"), errors);
        // (into itself)
        Assert.Contains(Lang.F("Target {0} is among the lines moved", "+9"), errors);
        Assert.Equal(Book, File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void ShiftBang_WithASection_TicksItsBoxes()
    {
        File.WriteAllText(In("work", "t.md"), "## Now\n- [ ] a\n## Later\n- [ ] b\n");
        var (output, _, _, _) = Run("shift! -s t.md Later up\n");
        Assert.Equal("## Later\n- [x] b\n## Now\n- [ ] a\n", File.ReadAllText(In("work", "t.md")));
        Assert.Contains(Lang.F("Task boxes ticked or unticked: {0}", 1), output);
    }

    [Fact]
    public void At_IsTheFileAndTheLineWorkedOnLast_AndFollowsTheLine()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("words l.md 2\nword @ 1 replace TWO\ninsert @ new line\nchange @ changed\n" +
                                         "echo $line\nshift @ up\nshift @ up\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("changed\none\nTWO\nthree\n", File.ReadAllText(In("work", "l.md")));
        Assert.Contains("\n3\n", output);
        Assert.EndsWith("\n1\n", output);
        // A section by @: the heading moved, @ on it at its new place
        File.WriteAllText(In("work", "n.md"), Book);
        (_, errors, _, _) = Run("shift -s n.md C up\nshift -s @ up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Book\n\n## C\n\nccc\n\n## A\n\naaa\n\n## B\n\nbbb\n", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void At_InAText_AndInQuotes_IsAsItIs()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "@"), "at\n");
        var (output, errors, _, _) = Run("words l.md 1\ninsert @ Ask @anna\npeek \"@\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nAsk @anna\ntwo\n", File.ReadAllText(In("work", "l.md")));
        Assert.Contains("1  at", output);
    }

    [Fact]
    public void At_WithoutALine_IsRefused_AndTold()
    {
        File.WriteAllText(In("work", "l.md"), "one\n");
        var (_, errors, _, _) = Run("word @ 1 upper\n");
        Assert.Contains(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"), errors);
        (_, errors, _, _) = Run("file l.md\nwords @\nwords l.md 1\nfile l.md\nwords @\nfile plot.md\nwords @\n");
        // (file l.md: no line yet; words l.md 1, then file l.md again: the line kept; another file: none)
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "l.md"), errors);
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "plot.md"),
            errors);
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
    }

    [Fact]
    public void LineCommand_SetsTheLineOfFile_ForAt()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("file l.md\nline 2\necho $line\ninsert @ after two\nline\nline bottom\n" +
                                         "insert @ last\nline top\nline +2\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\nafter two\nthree\nlast\n", File.ReadAllText(In("work", "l.md")));
        Assert.Contains(Lang.F("$line: {0} ({1})", 2, "l.md"), output);
        // (line alone: the line insert put in)
        Assert.Contains(Lang.F("$line: {0} ({1})", 3, "l.md"), output);
        Assert.Contains(Lang.F("$line: {0} ({1})", 4, "l.md"), output);
        Assert.Contains(Lang.F("$line: {0} ({1})", 1, "l.md"), output);
        Assert.EndsWith("\n2\n", output);
    }

    [Fact]
    public void LineCommand_TellsWhatItCannotDo_AndKeepsTheLine()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("line 1\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        var (output, more, _, _) = Run("file l.md\nline\nline 2\nline 9\nline x\nline 0\nline 1 2\necho $line\n");
        Assert.Contains(Lang.F("{0} has no line yet: line 3 sets one", "l.md"), more);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "l.md"), 2), more);
        Assert.Contains(Lang.F("Not a line: {0} (line 3, line top, line bottom)", "x"), more);
        Assert.Contains(Lang.F("Not a line: {0} (line 3, line top, line bottom)", "0"), more);
        Assert.Contains(Lang.T("Give one line: line 3, line top, line bottom"), more);
        Assert.DoesNotContain(Lang.T("line only sets $line: to change lines, use lines (lines notes.md +4 replace old new)"), more);
        Assert.EndsWith("\n2\n", output);
        // An empty file: top and bottom are its top, for insert, as after new
        File.WriteAllText(In("work", "e.md"), string.Empty);
        (_, errors, _, _) = Run("file e.md bottom\ninsert @ first\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("first", File.ReadAllText(In("work", "e.md")).TrimEnd('\r', '\n'));
    }

    [Fact]
    public void FileWithALine_SetsBoth_AndALineNotThereChangesNothing()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("ls\nfile l.md 3\nword @ 1 upper\nfile plot.md 9\necho $file $line\n");
        Assert.Contains(Lang.F("$line: {0}", 3), output);
        Assert.Equal("one\ntwo\nTHREE\n", File.ReadAllText(In("work", "l.md")));
        Assert.Contains(Lang.F("{0} has one line", In("work", "plot.md")), errors);
        Assert.Contains(In("work", "l.md") + " 3\n", output);
        Assert.Equal("file l.md top", Tab(Completion(), "file l.md t"));
        Assert.Equal("line bottom", Tab(Completion(), "line b"));
        Assert.Contains("line [n|top|bottom]", Run("help line\n").Output);
    }

    [Theory]
    [InlineData("word @ 2 re", "word @ 2 replace")]
    [InlineData("word @ 2-3 up", "word @ 2-3 upper")]
    [InlineData("word -p @ 2 de", "word -p @ 2 delete")]
    [InlineData("lines @ st", "lines @ start")]
    [InlineData("lines @ 3 so", "lines @ 3 sort")]
    [InlineData("lines @ sort -", "lines @ sort -a")]
    [InlineData("shift @ do", "shift @ down")]
    [InlineData("shift -s @ u", "shift -s @ up")]
    public void Tab_AtCountsAsTheFileAndTheLine(string typed, string completed)
    {
        Assert.Equal(completed, Tab(Completion(), typed));
    }

    [Theory]
    [InlineData("insert @ t")]
    [InlineData("peek @ t")]
    [InlineData("word @ 2 replace a")]
    public void Tab_AfterAt_OffersNothingWhereATextOrNothingGoes(string typed)
    {
        Assert.Equal(typed, Tab(Completion(), typed));
    }

    [Fact]
    public void Tab_TheFileAfterTheArrowOfLinesAt_AndTheWordsOfAFileWrittenOut_StayAsTheyWere()
    {
        Assert.Equal("lines @ > plot.md", Tab(Completion(), "lines @ > plo"));
        Assert.Equal("word plot.md 1 2 replace", Tab(Completion(), "word plot.md 1 2 rep"));
        Assert.Equal("insert plot.md top", Tab(Completion(), "insert plot.md t"));
    }

    [Fact]
    public void Line_WithoutALine_IsTold_NotWrittenAsItIs()
    {
        File.WriteAllText(In("work", "l.md"), "one\n");
        var (output, errors, _, _) = Run("echo $line\nfile l.md\necho [$line]\n");
        Assert.Contains(Lang.T("No line yet: words, peek, insert ... give $line"), errors);
        Assert.Equal(2, errors.TrimEnd('\n').Split('\n').Length);
        Assert.DoesNotContain("$line", output);
        // ($$line is the text)
        (output, _, _, _) = Run("echo $$line\n");
        Assert.Contains("$line", output);
    }

    [Fact]
    public void At_AfterNew_IsTheTopOfTheFile_ForInsert()
    {
        var (output, errors, _, _) = Run("peek plot.md\nnew fresh\necho $file $line\ninsert @ First line\n" +
                                         "insert @ Second line\nword @ 1 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work", "fresh.md") + " 0\n", output);
        // (an empty file gets the line endings of the system)
        Assert.Equal("First line\nSECOND line\n", File.ReadAllText(In("work", "fresh.md")).Replace("\r\n", "\n"));
        (_, errors, _, _) = Run("new other\nwords @\n");
        Assert.Contains(Lang.F("@ is at the top of {0}, before line 1: insert @ text puts a line there", "other.md"),
            errors);
    }

    [Fact]
    public void At_APeek_KeepsTheLine_ASearchSetsIt_AnotherFileStartsAtTheFirstLineShown()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\nstorm\nfour\n");
        var (output, errors, _, _) = Run("words l.md 2\npeek l.md\necho $line\npeek l.md /storm\necho $line\n" +
                                         "peek plot.md\necho $line\n");
        Assert.Equal(string.Empty, errors);
        var numbers = output.Split('\n').Where(line => line.Length == 1 && char.IsAsciiDigit(line[0])).ToList();
        Assert.Equal(new[] { "2", "3", "1" }, numbers);
    }

    [Fact]
    public void Line_IsSetByBeeline_WithFile()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\n");
        Assert.True(ShellRegisters.IsReserved("line"));
        var (output, _, _, _) = Run("words l.md 2\nreg\n");
        Assert.Matches(@"\n  \$line +2\n", output);
        (_, var errors, _, _) = Run("echo [$line]\n");
        Assert.Contains(Lang.T("No line yet: words, peek, insert ... give $line"), errors);
    }

    [Fact]
    public void ChangedFiles_AreTheNewestOfTheHistory_ALookIsNot()
    {
        File.WriteAllText(In("work", "l.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "o.md"), "x\n");
        Run("insert l.md bottom three\n");
        FileHistory.Load();
        Assert.Equal(In("work", "l.md"), FileHistory.Items[0].Path);
        // A file opened or peeked is only looked at
        Run("open o.md\npeek plot.md\nwords Ending.md 1\n");
        FileHistory.Load();
        Assert.Equal(In("work", "l.md"), FileHistory.Items[0].Path);
        // Two files changed: $file (the other file) the newest
        Run("lines l.md 1 > o.md bottom cut\n");
        FileHistory.Load();
        Assert.Equal(In("work", "o.md"), FileHistory.Items[0].Path);
        Assert.Equal(In("work", "l.md"), FileHistory.Items[1].Path);
        // undo writes the files back: changed too
        var (_, errors, _, _) = Run("shift l.md 1 down\nword l.md 1 1 upper\nundo\n");
        Assert.Equal(string.Empty, errors);
        FileHistory.Load();
        Assert.Equal(In("work", "l.md"), FileHistory.Items[0].Path);
    }

    [Fact]
    public void Tab_ShiftTakesDashSUpDown_AndTheHeadingsOfASection()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        Assert.Equal("shift -s", Tab(Completion(), "shift -"));
        Assert.Equal("shift n.md 2 up", Tab(Completion(), "shift n.md 2 u"));
        Assert.Equal("shift n.md 2 down", Tab(Completion(), "shift n.md 2 do"));
        Assert.Equal("shift -s n.md Book", Tab(Completion(), "shift -s n.md Bo"));
        Assert.Equal("shift -s n.md B down", Tab(Completion(), "shift -s n.md B do"));
        var session = Run("words n.md 7\n").Session;
        var completion = new ShellCompletion(() => In("work"), typed => Path.GetFullPath(typed, In("work")))
        {
            FileOf = session.CompletionFile
        };
        Assert.Equal("shift @ Book", Tab(completion, "shift @ Bo"));
        Assert.Contains("shift -s file|n heading place", Run("help shift\n").Output);
        Assert.Contains("word @ n action", Run("help word\n").Output);
    }

    // ---- Review of 1.5.7

    private const string Ten = "l1\nl2\nl3\nl4\nl5\nl6\nl7\nl8\nl9\nl10\n";

    [Fact]
    public void At_UndoAndRedo_PutTheLineBack()
    {
        File.WriteAllText(In("work", "f.md"), Ten);
        var (output, errors, _, _) = Run("words f.md 4\ninsert @ X\nundo\necho $line\nredo\necho $line\nundo\nchange @ Y\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("\n4\n", output);
        Assert.Contains("\n5\n", output);
        // (after the undo, @ is line 4 again: Y in place of l4, not of l5)
        Assert.Equal(Ten.Replace("l4\n", "Y\n"), File.ReadAllText(In("work", "f.md")));
    }

    [Fact]
    public void At_ALinePastTheEnd_IsRefused_NotTakenAsTheEnd()
    {
        // A peek past the end sets no line
        File.WriteAllText(In("work", "o.md"), "a\nb\n");
        var (_, errors, _, _) = Run("peek o.md +50\ninsert @ x\n");
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "o.md"), errors);
        Assert.Equal("a\nb\n", File.ReadAllText(In("work", "o.md")));
    }

    [Fact]
    public void At_AfterAnInsertOfSeveralLines_IsTheLastOfThem()
    {
        File.WriteAllText(In("work", "f.md"), "a\nb\n");
        var (_, errors, _, _) = Run("reg three 1\nreg three += 2\nreg three += 3\nwords f.md 1\ninsert @ $three\n" +
                                    "insert @ more\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\n1\n2\n3\nmore\nb\n", File.ReadAllText(In("work", "f.md")));
        // Lines copied to another file: @ is that file, at the last line put in
        File.WriteAllText(In("work", "p.md"), "# Plan\nend\n");
        (_, errors, _, _) = Run("lines f.md 2-4 > p.md +2\ninsert @ after\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Plan\n1\n2\n3\nafter\nend\n", File.ReadAllText(In("work", "p.md")));
    }

    [Fact]
    public void At_InAnEmptyFile_IsItsTop()
    {
        File.WriteAllText(In("work", "e.md"), string.Empty);
        var (_, errors, _, _) = Run("peek e.md\nword @ 1 upper\ninsert @ first\ninsert @ second\n");
        Assert.Contains(Lang.F("@ is at the top of {0}, before line 1: insert @ text puts a line there", "e.md"), errors);
        Assert.Single(errors.TrimEnd('\n').Split('\n'));
        Assert.Equal("first\nsecond", File.ReadAllText(In("work", "e.md")).Replace("\r\n", "\n").TrimEnd('\n'));
    }

    [Fact]
    public void At_OfAFileWithBlanksInTheName_IsOneWord()
    {
        File.WriteAllText(In("work", "my notes.md"), "one two\nthree four\n");
        var (_, errors, _, _) = Run("words \"my notes.md\" 2\nword @ 1 upper\nlines @ end !\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one two\nTHREE four !\n", File.ReadAllText(In("work", "my notes.md")));
    }

    [Fact]
    public void At_RunsInLinesPeekChangeAndWordP()
    {
        File.WriteAllText(In("work", "f.md"), "one\ntwo, three\nfour\n");
        File.WriteAllText(In("work", "o.md"), string.Empty);
        var (output, errors, _, _) = Run("words f.md 2\nword -p @ 1 replace 2:\nlines @ start - \npeek @ 1\n" +
                                         "change @ new two\nlines @ > o.md bottom\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nnew two\nfour\n", File.ReadAllText(In("work", "f.md")));
        Assert.Contains("2  - 2: three", output);
        Assert.Equal("new two\n", File.ReadAllText(In("work", "o.md")).Replace("\r\n", "\n"));
    }

    [Fact]
    public void At_FromARegisterAndInAScript_IsTheLineAtTheTime()
    {
        File.WriteAllText(In("work", "f.md"), "a\nb\nc\n");
        File.WriteAllText(In("work", "fix.txt"), "word @ 1 upper\nshift @ up\n");
        var (_, errors, _, _) = Run("reg up word @ 1 upper\nwords f.md 2\n$up\nwords f.md 3\nrun fix.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\nC\nB\n", File.ReadAllText(In("work", "f.md")));
    }

    [Fact]
    public void At_AfterARename_HasNoLine_UntilACommandWorksOnOne()
    {
        File.WriteAllText(In("work", "f.md"), "a\nb\n");
        var (_, errors, _, _) = Run("words f.md 2\nrename f.md g.md\nword @ 1 upper\n");
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "g.md"), errors);
    }

    [Fact]
    public void LineCommand_OnAFileThatCannotBeRead_IsTold()
    {
        File.WriteAllBytes(In("work", "b.md"), [0x61, 0, 0x62, 0, 0, 0x0a]);
        var (_, errors, _, _) = Run("file b.md 1\n");
        Assert.Contains(Lang.F("{0} cannot be read: {1}", In("work", "b.md"), string.Empty).TrimEnd(), errors);
    }

    [UnixFact]
    public void At_APathWithAQuote_IsPutInWithTheQuoteDoubled_OnLinuxAndMacOs()
    {
        // (a name with a quote, as Linux and macOS allow: found by a search, so it is not typed; put in as
        // "say ""hi"".md", which Words takes back as it is)
        File.WriteAllText(In("work", "say \"hi\".md"), "a\n");
        var (_, errors, _, _) = Run("find say\nfile 1 1\nword @ 1 upper\nreg q $file\nlines $q 1 end x\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("A x\n", File.ReadAllText(In("work", "say \"hi\".md")));
    }

    [Fact]
    public void ShiftSection_ToTheEndOfASection_HasOneBlankLine_NotTwo()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        Run("shift -s n.md A B+\n");
        Assert.Equal("# Book\n\n## B\n\nbbb\n\n## A\n\naaa\n\n## C\n\nccc\n", File.ReadAllText(In("work", "n.md")));
        // The last section, which has no blank line after it, to the end of the first section
        File.WriteAllText(In("work", "n.md"), Book);
        Run("shift -s n.md C A+\n");
        Assert.Equal("# Book\n\n## A\n\naaa\n\n## C\n\nccc\n\n## B\n\nbbb\n", File.ReadAllText(In("work", "n.md")));
        // Before a line: +7 is ## B
        File.WriteAllText(In("work", "n.md"), Book);
        Run("shift -s n.md C +7\n");
        Assert.Equal("# Book\n\n## A\n\naaa\n\n## C\n\nccc\n\n## B\n\nbbb\n", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void ShiftSection_PutWhereItIs_IsNoMove_AlsoWhereTheSpacingDiffers()
    {
        const string text = "## A\na\n## B\nb\n\n## C\nc\n";
        File.WriteAllText(In("work", "f.md"), text);
        var (output, _, _, _) = Run("shift -s f.md B A+\n");
        Assert.Contains(Lang.T("Nothing moved: the lines are there already"), output);
        Assert.Equal(text, File.ReadAllText(In("work", "f.md")));
    }

    [Fact]
    public void Shift_AFileWithoutALineBreakAtTheEnd_KeepsItsLines()
    {
        File.WriteAllText(In("work", "f.md"), "# A\na\n\n# B\nb");
        Run("shift -s f.md B up\n");
        Assert.Equal("# B\nb\n\n# A\na", File.ReadAllText(In("work", "f.md")));
        // (a blank line moved last is kept: the file gets a line break at the end, not a line less)
        File.WriteAllText(In("work", "g.md"), "x\n\ny");
        Run("shift g.md 3 top\n");
        Assert.Equal("y\nx\n\n", File.ReadAllText(In("work", "g.md")));
        Assert.Equal(3, ShellSession.LinesOfText(File.ReadAllText(In("work", "g.md"))).Count);
    }

    [Fact]
    public void ShiftSection_AFileEndingWithBlankLines_KeepsThem()
    {
        File.WriteAllText(In("work", "f.md"), "# A\na\n\n# B\nb\n\n\n");
        Run("shift -s f.md B up\n");
        Assert.Equal("# B\nb\n\n# A\na\n\n\n", File.ReadAllText(In("work", "f.md")));
        Run("shift -s f.md A up\n");
        Assert.Equal("# A\na\n\n# B\nb\n\n\n", File.ReadAllText(In("work", "f.md")));
    }

    [Fact]
    public void ShiftSection_KeepsTheLineEndingsAndTheByteOrderMark()
    {
        var bom = new byte[] { 0xEF, 0xBB, 0xBF };
        File.WriteAllBytes(In("work", "w.md"), [.. bom, .. System.Text.Encoding.UTF8.GetBytes("# A\r\na\r\n\r\n# B\r\nb\r\n")]);
        var (_, errors, _, _) = Run("shift -s w.md B up\nshift w.md 2 down\n");
        Assert.Equal(string.Empty, errors);
        var bytes = File.ReadAllBytes(In("work", "w.md"));
        Assert.Equal(bom, bytes.Take(3).ToArray());
        Assert.Equal("# B\r\n\r\nb\r\n# A\r\na\r\n", System.Text.Encoding.UTF8.GetString([.. bytes.Skip(3)]));
    }

    [Fact]
    public void ShiftSection_TypstHeadings_ACodeBlock_AndAnEmptySection()
    {
        File.WriteAllText(In("work", "t.typ"), "= A\na\n== A1\nx\n= B\nb\n");
        Run("shift -s t.typ B up\n");
        Assert.Equal("= B\nb\n= A\na\n== A1\nx\n", File.ReadAllText(In("work", "t.typ")));
        // A "#" line in a block of code does not end the section
        File.WriteAllText(In("work", "c.md"), "## A\n```\n## not\n```\n## B\nb\n");
        Run("shift -s c.md A down\n");
        Assert.Equal("## B\nb\n## A\n```\n## not\n```\n", File.ReadAllText(In("work", "c.md")));
        File.WriteAllText(In("work", "e.md"), "## A\n## B\nb\n");
        Run("shift -s e.md A down\n");
        Assert.Equal("## B\nb\n## A\n", File.ReadAllText(In("work", "e.md")));
    }

    [Fact]
    public void ShiftSection_ByALineInIt_AHugeCount_AndAStartThatFitsTwo()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        var (_, errors, _, _) = Run("shift -s n.md 9 up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Book\n\n## B\n\nbbb\n\n## A\n\naaa\n\n## C\n\nccc\n", File.ReadAllText(In("work", "n.md")));
        // The section of the line @ is on
        File.WriteAllText(In("work", "n.md"), Book);
        (_, errors, _, _) = Run("words n.md 13\nshift -s @ up\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Book\n\n## A\n\naaa\n\n## C\n\nccc\n\n## B\n\nbbb\n", File.ReadAllText(In("work", "n.md")));
        File.WriteAllText(In("work", "n.md"), Book);
        Run("shift -s n.md A down 99999999999\n");
        Assert.Equal("# Book\n\n## B\n\nbbb\n\n## C\n\nccc\n\n## A\n\naaa\n", File.ReadAllText(In("work", "n.md")));
        File.WriteAllText(In("work", "h.md"), "## Ch 1\n## Ch 2\n");
        (_, errors, _, _) = Run("shift -s h.md Ch up\nshift -s h.md +0 up\n");
        Assert.Contains(Lang.F("{0} headings fit {1}: give more of the name, or the line (+12)", 2, "Ch"), errors);
        Assert.Contains(Lang.F("Line {0} is above the first heading: give a heading (shift -s notes.md Ideas up)", 0),
            errors);
    }

    [Fact]
    public void Shift_UpWithLinesApart_PutsThemTogether_AndShiftBangTicks()
    {
        File.WriteAllText(In("work", "f.md"), "a\nb\nc\nd\n");
        Run("shift f.md 2,4 up\n");
        Assert.Equal("b\nd\na\nc\n", File.ReadAllText(In("work", "f.md")));
        File.WriteAllText(In("work", "t.md"), "- [ ] x\n- [ ] y\n");
        Run("shift! t.md 2 up\n");
        Assert.Equal("- [x] y\n- [ ] x\n", File.ReadAllText(In("work", "t.md")));
    }

    [Fact]
    public void ChangedFiles_OfARun_AndOfARedo_AreInTheHistory_ARefusedCommandAddsNone()
    {
        File.WriteAllText(In("work", "a.md"), "a\n");
        File.WriteAllText(In("work", "b.md"), "b\n");
        File.WriteAllText(In("work", "two.txt"), "insert a.md bottom x\ninsert b.md bottom y\n");
        Run("run two.txt\n");
        FileHistory.Load();
        Assert.Equal(In("work", "b.md"), FileHistory.Items[0].Path);
        Assert.Equal(In("work", "a.md"), FileHistory.Items[1].Path);
        Run("insert a.md bottom z\nundo\nfile b.md\nredo\n");
        FileHistory.Load();
        Assert.Equal(In("work", "a.md"), FileHistory.Items[0].Path);
        var count = FileHistory.Items.Count;
        // (refused: the line is not there)
        Run("change b.md +9 nothing\n");
        FileHistory.Load();
        Assert.Equal(count, FileHistory.Items.Count);
        Assert.Equal(In("work", "a.md"), FileHistory.Items[0].Path);
    }

    [Fact]
    public void Tab_TheOptionsAreTakenAsTyped()
    {
        File.WriteAllText(In("work", "n.md"), Book);
        // ("-S" is no option: the command takes it as the file, and so does Tab)
        Assert.Equal("shift -S n.md bottom", Tab(Completion(), "shift -S n.md bo"));
        Assert.Equal("word -P", Tab(Completion(), "word -P"));
    }

    // ---- words -p and word: counted the same way

    [Theory]
    [InlineData("Well - she said: try a/b first.", 1, 1, true)]
    [InlineData("Well - she said: try a/b first.", 2, 2, false)]
    [InlineData("Well - she said: try a/b first.", 6, 6, false)]
    [InlineData("text, more text.", 1, 3, true)]
    [InlineData("**bold** and (this)", 1, 3, true)]
    [InlineData("one two", 3, 3, false)]
    public void SameWords_TellsWhetherANumberIsTheSameWordCountedBothWays(string line, int first, int last, bool same)
    {
        Assert.Equal(same, LineWords.SameWords(line, first, last));
    }

    [Fact]
    public void Word_CountedTheOtherWayThanWords_IsRefused_WhenTheNumbersDiffer()
    {
        File.WriteAllText(In("work", "n.md"), "Well - she said: try a/b first.\n");
        var (_, errors, _, _) = Run("words -p n.md 1\nword @ 6 upper\nwords n.md 1\nword -p @ 6 upper\n");
        Assert.Contains(Lang.F("words -p numbered line {0}, and without -p the numbers differ: give -p to word too", 1),
            errors);
        Assert.Contains(Lang.F("words numbered line {0} without -p, and with -p the numbers differ: leave out -p", 1),
            errors);
        Assert.Equal("Well - she said: try a/b first.\n", File.ReadAllText(In("work", "n.md")));
        // The same way: as asked
        (_, errors, _, _) = Run("words -p n.md 1\nword -p @ 6 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Well - she said: try A/B first.\n", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void Word_CountedTheOtherWay_IsTaken_WhereTheNumbersAreTheSameWords()
    {
        File.WriteAllText(In("work", "n.md"), "Well - she said: try a/b first.\nanother line\n");
        // (word 1 is "Well" both ways; another line has nothing shown to go by; words again counts it as word does)
        var (_, errors, _, _) = Run("words -p n.md 1\nword @ 1 upper\nword n.md 2 1 upper\nwords -p n.md 1\nwords n.md 1\n" +
                                    "word n.md 1 6 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("WELL - she said: try a/B first.\nANOTHER line\n", File.ReadAllText(In("work", "n.md")));
    }

    // ---- Second review of 1.5.7

    [Fact]
    public void ShiftSection_DownAndBottom_KeepTheBlankLinesAtTheEnd()
    {
        const string text = "# A\na\n\n# B\nb\n\n\n";
        File.WriteAllText(In("work", "f.md"), text);
        Run("shift -s f.md A down\n");
        Assert.Equal("# B\nb\n\n# A\na\n\n\n", File.ReadAllText(In("work", "f.md")));
        File.WriteAllText(In("work", "f.md"), text);
        Run("shift -s f.md A bottom\n");
        Assert.Equal("# B\nb\n\n# A\na\n\n\n", File.ReadAllText(In("work", "f.md")));
        // (the last section to the bottom: there already)
        var (output, _, _, _) = Run("shift -s f.md A bottom\n");
        Assert.Contains(Lang.T("Nothing moved: the lines are there already"), output);
    }

    [Fact]
    public void Undo_WithNoFileBefore_LeavesNoLine_NotTheLineOfTheChange()
    {
        File.WriteAllText(In("work", "t.md"), Ten);
        var (_, errors, _, _) = Run("shift t.md 1 bottom\nundo\nword @ 1 upper\n");
        Assert.Contains(Lang.F("@ has no line in {0} yet: peek it, or give the line (insert {0} +5 ...)", "t.md"), errors);
        Assert.Equal(Ten, File.ReadAllText(In("work", "t.md")));
    }

    [Fact]
    public void WordGuard_ComesBeforeTheCount_AndEndsWhenTheFileChanges()
    {
        File.WriteAllText(In("work", "t.md"), "- [ ] Buy milk\n");
        // (word 5 is "milk" with -p; without -p the line has 2 words)
        var (_, errors, _, _) = Run("words -p t.md 1\nword t.md 1 5 upper\n");
        Assert.Contains(Lang.F("words -p numbered line {0}, and without -p the numbers differ: give -p to word too", 1),
            errors);
        // A number words did not show is told by the count
        (_, errors, _, _) = Run("words -p t.md 1\nword t.md 1 9 upper\n");
        Assert.Contains(Lang.F("Line {0} has {1} words: {2} is not one", 1, 2, 9), errors);
        // Another command changed the file: the line can have moved, and is not checked
        File.WriteAllText(In("work", "n.md"), "first\nWell - she said: try a/b first.\n");
        (_, errors, _, _) = Run("words -p n.md 2\ninsert n.md +1 Title\nword n.md 2 1 upper\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Title\nFIRST\nWell - she said: try a/b first.\n", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void At_InAnEmptyFile_PeekTakesTheFile_WordHasNoLine()
    {
        File.WriteAllText(In("work", "e.md"), string.Empty);
        var (output, errors, _, _) = Run("peek e.md\npeek @\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "e.md"), 0), output);
        // (open, edit and peek take the file from line 1: "open @" is "open $file +1")
        Assert.Equal("$file +1", Run("peek e.md\n").Session.WithAt("peek", "@"));
        Assert.Equal("$file +1", Run("peek e.md\n").Session.WithAt("open", "@"));
        Assert.Null(Run("peek e.md\n").Session.WithAt("word", "@ 1 upper"));
    }

    [Fact]
    public void ShiftSection_AFileWithoutHeadings_IsTold()
    {
        File.WriteAllText(In("work", "p.md"), "a\nb\nc\n");
        var (_, errors, _, _) = Run("shift -s p.md 2 up\nshift -s p.md Ideas up\n");
        Assert.Equal(2, errors.Split(Lang.F("{0} has no headings: shift -s moves a section under a heading", "p.md")).Length - 1);
        Assert.Contains("give -p to both", Lang.T("A word is all between blanks: give -p to both"));
        Assert.Contains("words -p, word -p", Run("help words\n").Output);
    }

    // ---- 1.5.8: markers around peek and words, the setting peeklines

    // The markers on and the window of 15 lines, as in a new Beeline (the constructor turns them off for the tests
    // written before them)
    private static void MarkersAsSet()
    {
        Shell.Markers = Shell.DefaultMarkers;
        Shell.PeekLines = Shell.DefaultPeekLines;
    }

    private void SixtyLines() =>
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(i => "Line " + i + "\n")));

    [Fact]
    public void Peek_ShowsFifteenLines_BetweenMarkers()
    {
        MarkersAsSet();
        SixtyLines();
        var (output, errors, _, _) = Run("peek long.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(15, PeekLines(output));
        Assert.Contains(ShellSession.TopMarker + "long.md\n   1  Line 1\n", output);
        // (lines below the window: -v)
        Assert.Contains("  15  Line 15\n" + ShellSession.BelowMarker + Lang.F("lines {0}-{1} of {2}", 1, 15, 60) + "\n", output);
        Assert.DoesNotContain(Lang.F("(lines {0}-{1} of {2})", 1, 15, 60), output);
        // $peek: the lines alone, without the markers
        Assert.Equal(string.Join("\n", Enumerable.Range(1, 15).Select(i => "Line " + i)), ShellRegisters.Peek);
    }

    [Fact]
    public void Peek_WithMarkers_TellsWhereTheLinesAre_AlsoForAWholeFile()
    {
        MarkersAsSet();
        SixtyLines();
        // A whole file: the end marker tells it too (without the markers nothing is told under it)
        var (output, _, _, _) = Run("peek plot.md\npeek long.md +\npeek long.md /Line 30\n");
        Assert.Contains(ShellSession.TopMarker + "plot.md\n  1  Plot\n" + ShellSession.EndMarker + Lang.F("lines {0}-{1} of {2}", 1, 1, 1) + "\n", output);
        // A window in the middle: lines above it (-^) and below it (-v)
        Assert.Contains(ShellSession.AboveMarker + "long.md\n   2  Line 2\n", output);
        Assert.Contains("  16  Line 16\n" + ShellSession.BelowMarker + Lang.F("lines {0}-{1} of {2}", 2, 16, 60) + "\n", output);
        Assert.Contains("> 30  Line 30\n", output);
        Assert.Contains(ShellSession.AboveMarker + "long.md\n  28  Line 28\n", output);
        Assert.Contains(ShellSession.BelowMarker + Lang.F("match {0} of {1}, lines {2}-{3} of {4}", 1, 1, 28, 42, 60) + "\n", output);
        // A window past the end shows no lines, and no markers
        (output, _, _, _) = Run("peek plot.md +5\n");
        Assert.Contains(Lang.F("{0} has one line", In("work", "plot.md")), output);
        Assert.DoesNotContain(ShellSession.TopMarker + "plot.md", output);
        // At the end: lines above it, and the end of the file
        (output, _, _, _) = Run("peek long.md bottom\n");
        Assert.Contains(ShellSession.AboveMarker + "long.md\n  46  Line 46\n", output);
        Assert.Contains("  60  Line 60\n" + ShellSession.EndMarker + Lang.F("lines {0}-{1} of {2}", 46, 60, 60) + "\n", output);
    }

    [Fact]
    public void AutoPeek_WithMarkers_NamesTheFileInTheFirstMarker()
    {
        try
        {
            MarkersAsSet();
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
            var (output, errors, _, _) = Run("peek a.md 1-2\nchange a.md +1 ONE\n");
            Assert.Equal(string.Empty, errors);
            Assert.Contains(ShellSession.TopMarker + Lang.F("{0} (peek again)", "a.md") + "\n  1  ONE\n  2  two\n" +
                            ShellSession.BelowMarker + Lang.F("lines {0}-{1} of {2}", 1, 2, 3) + "\n", output);
            Assert.DoesNotContain(Lang.F("(peek again: {0})", "a.md"), output);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void Words_WithMarkers_ShowTheFileTheLineAndTheCount()
    {
        MarkersAsSet();
        File.WriteAllText(In("work", "w.md"), "one two three\nfour\n");
        var (output, errors, _, _) = Run("words w.md 1\nwords w.md 2\nword w.md 1 2 delete\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(ShellSession.TopMarker + Lang.F("{0}, line {1}", "w.md", 1) + "\n  #1:1 one  #2:5 two  #3:9 three\n" +
                        ShellSession.EndMarker + Lang.F("{0} words", 3) + "\n", output);
        Assert.Contains(ShellSession.TopMarker + Lang.F("{0}, line {1}", "w.md", 2) + "\n  #1:1 four\n" + ShellSession.EndMarker + Lang.T("1 word") + "\n", output);
        // (the markers tell what the line under the words told)
        Assert.DoesNotContain(Lang.F("{0}, line {1}: {2} words", In("work", "w.md"), 1, 3), output);
        // A change: the words numbered again, between the markers
        Assert.Contains(Lang.F("{0}: line {1} changed", In("work", "w.md"), 1) + "\n" +
                        ShellSession.TopMarker + Lang.F("{0}, line {1}", "w.md", 1) + "\n  #1:1 one  #2:5 three\n" + ShellSession.EndMarker + Lang.F("{0} words", 2) + "\n",
            output);
    }

    [Fact]
    public void Markers_Off_ShowTheLinesAsBefore()
    {
        try
        {
            MarkersAsSet();
            SixtyLines();
            FileIo.SaveSettings();
            var (output, errors, _, _) = Run("set markers false\npeek long.md\nwords long.md 2\n");
            Assert.Equal(string.Empty, errors);
            Assert.False(Shell.Markers);
            // (no line starts with a marker)
            Assert.DoesNotContain(output.Split('\n'), line => line.StartsWith("->") || line.StartsWith("-^") ||
                                                              line.StartsWith("<-") || line.StartsWith("-v"));
            Assert.Contains("  15  Line 15\n" + Lang.F("(lines {0}-{1} of {2})", 1, 15, 60) + "\n", output);
            Assert.Contains(Lang.F("{0}, line {1}: {2} words", In("work", "long.md"), 2, 2), output);
            Run("set markers true\n");
            Assert.True(Shell.Markers);
        }
        finally
        {
            MarkersAsSet();
        }
    }

    [Fact]
    public void PeekLines_IsSet_From1To1000()
    {
        try
        {
            MarkersAsSet();
            SixtyLines();
            FileIo.SaveSettings();
            var (output, _, _, _) = Run("set peeklines 30\npeek long.md\nhelp peek\npeek long.md +40\n");
            Assert.Equal(30, Shell.PeekLines);
            Assert.Contains(ShellSession.BelowMarker + Lang.F("lines {0}-{1} of {2}", 1, 30, 60), output);
            // (the help row can be wrapped)
            Assert.Contains("the first 30,", output);
            // "+40": as many lines as set, from line 40
            Assert.Contains(ShellSession.EndMarker + Lang.F("lines {0}-{1} of {2}", 40, 60, 60), output);
            Run("set peeklines 0\n");
            Assert.Equal(30, Shell.PeekLines);
            Assert.Equal(15, Shell.ParsePeekStep("1001", Shell.DefaultPeekLines));
            Assert.Equal(1000, Shell.ParsePeekStep("1000", Shell.DefaultPeekLines));
            // reset: auto, and the markers on again
            Run("set markers false\nreset\n", yes: true);
            Assert.True(Shell.PeekLinesAuto);
            Assert.True(Shell.Markers);
        }
        finally
        {
            MarkersAsSet();
        }
    }

    [Fact]
    public void Change_WithoutAText_ShowsTheLinesBetweenTheMarkers()
    {
        try
        {
            MarkersAsSet();
            File.WriteAllText(In("work", "list.md"), "One\nTwo\nThree\nFour\n");
            var (shown, _, _, _) = Run("change list.md 2-3\nchange list.md 1-4\n");
            // Lines above and below them, then the whole file
            Assert.Contains(ShellSession.AboveMarker + "list.md\n  2  Two\n  3  Three\n" + ShellSession.BelowMarker +
                            Lang.F("lines {0}-{1} of {2}", 2, 3, 4) + "\n", shown);
            Assert.Contains(ShellSession.TopMarker + "list.md\n  1  One\n", shown);
            Assert.Contains("  4  Four\n" + ShellSession.EndMarker + Lang.F("lines {0}-{1} of {2}", 1, 4, 4) + "\n", shown);
            // Off: the lines alone
            Shell.Markers = false;
            (shown, _, _, _) = Run("change list.md 2-3\n");
            Assert.Contains("  2  Two\n  3  Three\n" + Lang.T("Nothing was deleted"), shown);
        }
        finally
        {
            MarkersAsSet();
        }
    }

    [Fact]
    public void FindD_ShowsWhenEachFileWasChanged_LinedUpAfterTheNames()
    {
        File.SetLastWriteTime(In("work", "plot.md"), new DateTime(2026, 11, 18, 14, 2, 0));
        File.SetLastWriteTime(In("work", "Ending.md"), new DateTime(2026, 1, 5, 9, 40, 0));
        var (output, errors, _, _) = Run("find -d *.md\n");
        Assert.Equal(string.Empty, errors);
        // (the names lined up: "Ending.md" is the longest)
        Assert.Contains("Ending.md  2026-01-05 09:40\n", output);
        Assert.Contains("plot.md    2026-11-18 14:02\n", output);
        // A directory has no date; with -b and -f the names are as without -d
        (output, _, _, _) = Run("find -d Draft\nfind -b -d plot\n");
        Assert.Contains("  1  Draft/\n", output);
        Assert.Contains("  1  plot.md  2026-11-18 14:02\n", output);
        // With -t: the date between the line number and the line found
        (output, _, _, _) = Run("find -d -t Plot\n");
        Assert.Contains("plot.md:1  2026-11-18 14:02  Plot\n", output);
        // The last search again, with the dates as they are now
        (output, _, _, _) = Run("find plot\nfind -d\n");
        Assert.Single(output.Split('\n'), line => line.EndsWith("plot.md  2026-11-18 14:02"));
        File.SetLastWriteTime(In("work", "plot.md"), new DateTime(2026, 11, 19, 8, 0, 0));
        (output, _, _, _) = Run("find -d\n");
        Assert.Contains("plot.md  2026-11-19 08:00\n", output);
        // Without -d: no dates
        (output, _, _, _) = Run("find *.md\n");
        Assert.DoesNotContain("2026-", output);
        (_, errors, _, _) = Run("find -z plot\n");
        Assert.Contains(Lang.F("Not taken: {0} (-l full paths, -f folder/name, -b names only, -d dates, -h here only, -r again, -x regular expressions, -t text)", "-z"),
            errors);
        Assert.Contains("find -d", Run("help find\n").Output);
    }

    [Fact]
    public void LsD_AndLsS_ShowTheDatesAndSizesOfTheFiles_LinedUp()
    {
        File.WriteAllText(In("work", "plot.md"), new string('x', 2048));
        File.SetLastWriteTime(In("work", "plot.md"), new DateTime(2026, 11, 18, 14, 2, 0));
        File.SetLastWriteTime(In("work", "Ending.md"), new DateTime(2026, 1, 5, 9, 40, 0));
        var size = FileSizeFormatter.FormatSize(2048);
        var small = FileSizeFormatter.FormatSize(new FileInfo(In("work", "Ending.md")).Length);
        var width = Math.Max(size.Length, small.Length);
        var (output, errors, _, _) = Run("ls -d -s\n");
        Assert.Equal(string.Empty, errors);
        // A folder has neither; the files lined up ("Ending.md" is the longest name)
        Assert.Contains("  1  Draft/\n", output);
        Assert.Contains("Ending.md  2026-01-05 09:40  " + small.PadLeft(width) + "\n", output);
        Assert.Contains("plot.md    2026-11-18 14:02  " + size.PadLeft(width) + "\n", output);
        // One of them, in any order with the others; a directory after them
        (output, _, _, _) = Run("ls -s\nls -a -d .\n");
        Assert.Contains("plot.md    " + size.PadLeft(width) + "\n", output);
        Assert.Contains("plot.md    2026-11-18 14:02\n", output);
        // Without them: the names alone
        (output, _, _, _) = Run("ls\n");
        Assert.DoesNotContain("2026-", output);
        // An option not known is told; a directory with such a name is listed
        (_, errors, _, _) = Run("ls -x\n");
        Assert.Contains(Lang.F("Not taken: {0} (-a hidden ones too, -l full paths, -d dates, -s sizes)", "-x"), errors);
        Directory.CreateDirectory(In("work", "-x"));
        (output, errors, _, _) = Run("ls -x\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work", "-x"), output);
        Assert.Contains("ls -d, ls -s", Run("help ls\n").Output);
    }

    [Fact]
    public void Ls_TabCompletesTheOptions_AndTheDirectories()
    {
        Assert.Equal("ls -a", Tab(Completion(), "ls -"));
        // As typed: "-D" is not an option, so nothing more is offered after it
        Assert.Equal("ls -D ", Tab(Completion(), "ls -D "));
        // The options not given yet
        Assert.Equal("ls -d -a", Tab(Completion(), "ls -d -"));
        Assert.Equal("ls -d -s", Tab(Completion(), "ls -d -", true, true, true));
        // Directories as before, also after the options
        Assert.Equal("ls Draft/", Tab(Completion(), "ls Dr"));
        Assert.Equal("ls -s -d Draft/", Tab(Completion(), "ls -s -d Dr"));
    }

    // ---- Review of 1.5.8

    [Fact]
    public void Ls_OptionsNotKnown_AndOptionsAfterTheDirectory_AreTold()
    {
        foreach (var word in new[] { "-ab", "-", "--" })
        {
            var (_, errors, _, _) = Run("ls " + word + "\n");
            Assert.Contains(Lang.F("Not taken: {0} (-a hidden ones too, -l full paths, -d dates, -s sizes)", word), errors);
        }

        var (_, after, _, _) = Run("ls Draft -d\n");
        Assert.Contains(Lang.T("Give the options before the directory: ls -d notes"), after);
        // A directory named as an option: "ls ./-d" (ls -d is the option)
        Directory.CreateDirectory(In("work", "-d"));
        File.WriteAllText(In("work", "-d", "inside.md"), "x\n");
        var (output, errors2, _, _) = Run("ls -d\nls ./-d\n");
        Assert.Equal(string.Empty, errors2);
        Assert.Contains("inside.md", output);
        Assert.Contains("  1  -d/\n", output);
    }

    [Fact]
    public void Ls_TabOffersTheOptions_ThenADirectoryWhoseNameStartsWithADash()
    {
        Directory.CreateDirectory(In("work", "-x"));
        Assert.Equal("ls -x/", Tab(Completion(), "ls -", true, true, true, true, true));
    }

    [Fact]
    public void LsD_DoesNotReadTheSizes_AndFindD_LinesUpTheFilesOnly()
    {
        File.SetLastWriteTime(In("work", "plot.md"), new DateTime(2026, 11, 18, 14, 2, 0));
        File.WriteAllText(In("work", "notes", "plot-b.md"), "x\n");
        File.SetLastWriteTime(In("work", "notes", "plot-b.md"), new DateTime(2026, 11, 17, 8, 5, 0));
        Directory.CreateDirectory(In("work", "plots"));
        var (output, errors, _, _) = Run("find -d plot\nls -d\n");
        Assert.Equal(string.Empty, errors);
        // The folder without a date and not padded; the files lined up after the longest name of a file
        var folder = Path.Combine("plots") + "/";
        Assert.Contains("  " + folder + "\n", output);
        var longest = Path.Combine("notes", "plot-b.md");
        Assert.Contains(longest + "  2026-11-17 08:05\n", output);
        Assert.Contains("plot.md" + new string(' ', longest.Length - "plot.md".Length) + "  2026-11-18 14:02\n", output);
        // ls -d: the date, and no size after it
        Assert.Contains("plot.md    2026-11-18 14:02\n", output);
    }

    [Fact]
    public void Peek_OfAnEmptyFile_ShowsNoMarkers_AndTheHelpSaysTheFirstLine()
    {
        try
        {
            MarkersAsSet();
            File.WriteAllText(In("work", "empty.md"), string.Empty);
            var (output, _, _, _) = Run("peek empty.md\n");
            Assert.Contains(Lang.F("{0} has {1} lines", In("work", "empty.md"), 0), output);
            Assert.DoesNotContain(ShellSession.TopMarker, output);
            Assert.DoesNotContain(ShellSession.EndMarker, output);
            Shell.PeekLines = 1;
            Assert.Contains("the first line,", Run("help peek\n").Output);
        }
        finally
        {
            MarkersAsSet();
        }
    }

    [UnixFact]
    public void OnLinuxAndMacOS_LsDAndFindD_TakeTheDateOfTheFileALinkPointsTo()
    {
        File.SetLastWriteTime(In("work", "plot.md"), new DateTime(2026, 11, 18, 14, 2, 0));
        File.CreateSymbolicLink(In("work", "alias.md"), In("work", "plot.md"));
        File.WriteAllText(In("work", "gone.md"), "x\n");
        File.CreateSymbolicLink(In("work", "broken.md"), In("work", "gone.md"));
        File.Delete(In("work", "gone.md"));
        var (output, errors, _, _) = Run("ls -d -s\nfind -d alias\nfind -d broken\n");
        Assert.Equal(string.Empty, errors);
        var size = FileSizeFormatter.FormatSize(new FileInfo(In("work", "plot.md")).Length);
        // The link: the date and the size of plot.md; the broken link: neither
        Assert.Matches(@"alias\.md +2026-11-18 14:02 +" + System.Text.RegularExpressions.Regex.Escape(size) + "\n", output);
        Assert.Matches(@"broken\.md +- +-\n", output);
        Assert.Contains("alias.md  2026-11-18 14:02\n", output);
        Assert.DoesNotMatch(@"broken\.md[^\n]*\d{4}-\d\d-\d\d", output);
    }

    // ---- 1.5.9: "#" before the numbers of words

    [Fact]
    public void Words_AreNumberedWithAHash_AndWordTakesTheNumbersAsShown()
    {
        File.WriteAllText(In("work", "v.md"), "Pencil v1 5 8 Shell\n");
        var (output, errors, _, _) = Run("words v.md 1\n");
        Assert.Equal(string.Empty, errors);
        // A word that is a number is told apart from the number of the word
        Assert.Contains("  #1:1 Pencil  #2:8 v1  #3:11 5  #4:13 8  #5:15 Shell\n", output);
        // "#4", "#2-#3" and "#2-3", as typed without "#"
        (_, errors, _, _) = Run("word v.md 1 #4 replace 9\nword v.md 1 #1-2 upper\nword v.md 1 #2-#3 delete\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("PENCIL 9 Shell\n", Text("v.md"));
        (_, errors, _, _) = Run("word v.md 1 ## delete\nword v.md 1 #x delete\n");
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "##"), errors);
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "#x"), errors);
        Assert.True(ShellSession.WordNumbers("#5-#7", out var five, out var seven, out _) && (five, seven) == (5, 7));
        Assert.True(ShellSession.WordNumbers("#5-7", out five, out seven, out _) && (five, seven) == (5, 7));
        Assert.True(ShellSession.WordNumbers("9", out var nine, out _, out _) && nine == 9);
        // Tab goes on after a number with "#" as after one without
        Assert.Equal("word v.md 1 #2 replace", Tab(Completion(), "word v.md 1 #2 re"));
    }

    // ---- 1.5.9: the logo when the shell starts

    // The shell started at a terminal of a width (null: not known), with "exit": what it wrote
    private string StartedAt((int Width, int Height)? size)
    {
        var output = new StringWriter();
        var session = new ShellSession(new StringReader("exit\n"), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => size
        };
        Shell.Run(session);
        return output.ToString().Replace("\r\n", "\n");
    }

    [Fact]
    public void Shell_StartsWithTheSplashScreen_AtATerminal()
    {
        Shell.Logo = true;
        var output = StartedAt((80, 24));
        // The bee and the name in letters of lines, the version, and how to go on, then the prompt: no blank lines
        Assert.StartsWith(" ._\\ /_.   ___ ___ ___ _    ___ _  _ ___\n \\_|\"|_/  | _ ) __| __| |  |_ _| \\| | __|\n" +
                          " /_|=|_\\  | _ \\ _|| _|| |__ | || .` | _|\n   \\_/    |___/___|___|____|___|_|\\_|___|\n" +
                          Lang.F("Line Editor {0}", DialogText.ApplicationVersion) + "\n" +
                          "help             " + Lang.T("List commands") + "\n" +
                          "set              " + Lang.T("List settings") + "\n" +
                          "set prompt mode  " + Lang.T("Change a setting") + "\n" +
                          "exit             " + Lang.T("Leave Beeline") + "\n", output);
        Assert.DoesNotContain("\n\n", output);
        // A window of an unknown width: shown too
        Assert.Contains("|___/___|", StartedAt(null));
    }

    [Fact]
    public void Shell_LeavesOutTheSplashScreen_FromAFile_WhenTurnedOff_AndInANarrowWindow()
    {
        Shell.Logo = true;
        // Commands from a file or a pipe (not a terminal)
        Assert.DoesNotContain("|___/___|", Run("pwd\n").Output);
        // Narrower than the bee and the letters (41 columns, the last column of the window not used)
        Assert.DoesNotContain("|___/___|", StartedAt((41, 24)));
        Assert.Contains("|___/___|", StartedAt((42, 24)));
        // Turned off: the first line alone
        Shell.Logo = false;
        Assert.StartsWith(Lang.F("{0} {1}: help lists the commands, exit leaves", DialogText.ApplicationName,
            DialogText.ApplicationVersion), StartedAt((80, 24)));
    }

    // ---- 1.5.9: j, jj, k, kk, gg and G move a peek

    // The windows a run of commands showed, as "(lines a-b of n)" tells them (markers off, as in these tests)
    private static List<string> Windows(string output) =>
        [.. output.Split('\n').Where(line => line.StartsWith("(lines "))];

    // ---- 1.5.9: tags

    [Fact]
    public void Tag_GivesFilesATag_AndTheTagListsThem_AsTheLastList()
    {
        var (output, errors, _, session) = Run("ls\ntag add 3,4 draft\ntag add plot.md ferry\ntag draft\necho $tag\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Tagged {0}: {1} files", "draft", 2), output);
        Assert.Contains(Lang.F("Tagged {0}: {1}", "ferry", In("work", "plot.md")), output);
        // The rows of the tag, numbered: the last list
        Assert.Contains("  1  Ending.md\n  2  plot.md\n", output);
        Assert.Equal([In("work", "Ending.md"), In("work", "plot.md")], session.LastList.Select(item => item.Path));
        Assert.EndsWith("draft\n", output);
        Assert.Equal(["draft", "ferry"], FileTags.TagsOf(In("work", "plot.md")));
        // Kept in tags.txt
        Assert.Contains(In("work", "plot.md") + "\tdraft ferry", File.ReadAllText(FileTags.FilePath));
        // "tag" alone: those of $tag; "tag -l": the full paths
        (output, _, _, _) = Run("tag\ntag -l ferry\n");
        Assert.Contains("  2  plot.md\n", output);
        Assert.Contains("  1  " + In("work", "plot.md") + "\n", output);
    }

    [Fact]
    public void Tags_ListsTheTags_AndTheFilesWithTags()
    {
        var (output, errors, _, _) = Run("tags\ntag add plot.md draft\ntag add plot.md ferry\ntag add Ending.md draft\ntags\ntags -f\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.T("No tags yet: tag add notes.md draft"), output);
        Assert.Contains("  draft  " + Lang.F("{0} files", 2) + "\n  ferry  " + Lang.T("1 file") + "\n", output);
        Assert.Contains("  1  plot.md    draft, ferry\n  2  Ending.md  draft\n", output);
    }

    [Fact]
    public void TagRemove_Rename_AndClear_ChangeTheTags_ClearAsksFirst()
    {
        Run("tag add plot.md draft\ntag add plot.md ferry\ntag add Ending.md draft\n");
        var (output, errors, _, _) = Run("tag remove plot.md ferry\ntag remove plot.md ferry\ntag rename draft final\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Tag {0} taken off: {1}", "ferry", In("work", "plot.md")), output);
        Assert.Contains(Lang.F("Nothing taken off: no tag {0} there", "ferry"), output);
        Assert.Contains(Lang.F("Tag {0} is now {1}", "draft", "final"), output);
        Assert.Equal(["final"], FileTags.TagsOf(In("work", "Ending.md")));
        // From a file the question is not asked: nothing is changed; with --yes it is
        (output, _, _, _) = Run("tag clear final\n");
        Assert.Contains(Lang.T("Nothing was changed"), output);
        Assert.Equal(2, FileTags.FilesWith("final").Count);
        (output, _, _, _) = Run("tag clear final\n", yes: true);
        Assert.Contains(Lang.F("Tag {0} taken off all files", "final"), output);
        Assert.Empty(FileTags.All());
        Run("tag add plot.md a\ntag add Ending.md b\n");
        (output, _, _, _) = Run("tag remove plot.md\ntags clear\n", yes: true);
        Assert.Contains(Lang.F("Tags taken off: {0}", In("work", "plot.md")), output);
        Assert.Contains(Lang.T("All tags taken off"), output);
        Assert.Empty(FileTags.Tagged());
    }

    [Fact]
    public void Tag_TellsWhatItCannotTake()
    {
        var (_, errors, _, _) = Run("tag\ntag draft\ntag add plot.md two words\ntag add plot.md a/b\ntag add plot.md add\n" +
                                    "tag add Draft x\ntag add missing.md x\nls\ntag add 2-9 x\ntag add @ x\n");
        Assert.Contains(Lang.T("No tag yet: tag add notes.md draft, then tag draft"), errors);
        Assert.Contains(Lang.F("No file has the tag {0} (tags lists them)", "draft"), errors);
        Assert.Contains(Lang.T("Give the files and the tag: tag add notes.md draft (or rows: 2,4 or 2-5)"), errors);
        Assert.Contains(Lang.F("Not a name for a tag: {0} (letters, digits, - and _)", "a/b"), errors);
        Assert.Contains(Lang.F("{0} is a word of the tag command: give the tag another name", "add"), errors);
        Assert.Contains(Lang.F("Not a file: {0}", In("work", "Draft")), errors);
        Assert.Contains("2-9 is past it", errors);
        Assert.Contains(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"), errors);
        Assert.Empty(FileTags.All());
        // (tags with a tag: tag was meant)
        Assert.Contains(Lang.F("tag {0} lists the files with the tag (tags lists the tags)", "x"), Run("tags x\n").Errors);
    }

    [Fact]
    public void DollarTag_FollowsTheFileWorkedOn_WhenItHasTagsButNotDollarTag()
    {
        File.WriteAllText(In("work", "c.md"), "c\n");
        Run("tag add plot.md draft\ntag add plot.md ferry\ntag add Ending.md research\ntag add c.md ferry\n");
        // $tag is ferry (given last); plot.md has it: it stays
        var (output, _, _, _) = Run("tag ferry\npeek plot.md\necho $tag\n");
        Assert.DoesNotContain("$tag =", output);
        Assert.EndsWith("ferry\n", output);
        // Ending.md has research only: $tag follows, and says so
        (output, _, _, _) = Run("peek Ending.md\necho $tag\ntag\n");
        Assert.Contains("  $tag = research\n", output);
        Assert.Contains("research\n  1  Ending.md\n", output);
        // A file without tags leaves it
        File.WriteAllText(In("work", "none.md"), "n\n");
        (output, _, _, _) = Run("peek none.md\necho $tag\n");
        Assert.EndsWith("research\n", output);
        // tag add sets it
        (output, _, _, _) = Run("tag add none.md later\necho $tag\n");
        Assert.EndsWith("later\n", output);
    }

    [Fact]
    public void Tags_FollowAFileCopiedRenamedMovedAndDeleted_AndTagsTxtIsProtected()
    {
        Run("tag add plot.md draft\n");
        var (_, errors, _, _) = Run("copy plot.md Draft\nrename plot.md story.md\nmove Ending.md notes\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(["draft"], FileTags.TagsOf(In("work", "Draft", "plot.md")));
        Assert.Equal(["draft"], FileTags.TagsOf(In("work", "story.md")));
        Assert.Empty(FileTags.TagsOf(In("work", "plot.md")));
        Run("tag add notes/Ending.md x\nrename notes papers\n");
        Assert.Equal(["x"], FileTags.TagsOf(In("work", "papers", "Ending.md")));
        Run("delete story.md\n", yes: true);
        Assert.Empty(FileTags.TagsOf(In("work", "story.md")));
        Assert.Equal(["draft"], FileTags.TagsOf(In("work", "Draft", "plot.md")));
        // A file of Beeline: not deleted nor renamed from the shell
        (_, errors, _, _) = Run("delete " + FileTags.FilePath + "\n", yes: true);
        Assert.Contains(DialogText.FileUsedByBeeline, errors);
        Assert.True(File.Exists(FileTags.FilePath));
    }

    [Fact]
    public void Tag_TabCompletesWhatItDoes_TheFiles_AndTheTags()
    {
        Run("tag add plot.md draft\n");
        Assert.Equal("tag add", Tab(Completion(), "tag a"));
        Assert.Equal("tag draft", Tab(Completion(), "tag dr"));
        Assert.Equal("tag add plot.md", Tab(Completion(), "tag add pl"));
        Assert.Equal("tag add plot.md draft", Tab(Completion(), "tag add plot.md d"));
        Assert.Equal("tag rename draft", Tab(Completion(), "tag rename d"));
        Assert.Equal("tags -f", Tab(Completion(), "tags -"));
        Assert.Contains("tag add file|n|2,4|2-5 name", Run("help tag\n").Output);
        Assert.Contains("tags clear", Run("help tags\n").Output);
        Assert.Equal("tag ...", EventLog.CommandName("tag add plot.md draft"));
    }

    // ---- 1.5.9: replace

    [Fact]
    public void ReplacedIn_ReplacesFromTheLeft_AndCountsThem()
    {
        Assert.Equal(("a-b-c", 2), ShellSession.ReplacedIn("a b c", " ", "-", StringComparison.Ordinal));
        // (what replaced a text is not searched again)
        Assert.Equal(("aaaa", 2), ShellSession.ReplacedIn("aa", "a", "aa", StringComparison.Ordinal));
        Assert.Equal(("x", 0), ShellSession.ReplacedIn("x", "", "y", StringComparison.Ordinal));
        Assert.Equal(("Marit, Marit", 2), ShellSession.ReplacedIn("MAREN, maren", "Maren", "Marit", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(("MAREN, maren", 0), ShellSession.ReplacedIn("MAREN, maren", "Maren", "Marit", StringComparison.Ordinal));
    }

    [Fact]
    public void Replace_ReplacesInTheWholeFile_ShowsTheLines_AndUndoTakesItBack()
    {
        var text = "Maren stood at the rail.\r\nNobody spoke.\r\n\"MAREN!\" Anna called. Maren, Maren.\r\nThe end.\r\n";
        File.WriteAllText(In("work", "r.md"), text);
        var (output, errors, _, session) = Run("replace r.md Maren Marit\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Marit stood at the rail.\r\nNobody spoke.\r\n\"MAREN!\" Anna called. Marit, Marit.\r\nThe end.\r\n",
            File.ReadAllText(In("work", "r.md")));
        Assert.Contains("  1  Marit stood at the rail.\n  3  \"MAREN!\" Anna called. Marit, Marit.\n", output);
        Assert.Contains(Lang.F("{0}: {1} replaced, in {2} lines", In("work", "r.md"), 3, 2), output);
        // The file at the first line changed: open 1, peek @
        Assert.Equal((1, 1), session.LastList.Single().At);
        // undo, in the same shell: the file as it was (line endings too)
        File.WriteAllText(In("work", "r.md"), text);
        (output, _, _, _) = Run("replace r.md Maren Marit\nundo\n");
        Assert.Contains(Lang.F("Undone: {0}", "replace r.md Maren Marit"), output);
        Assert.Equal(text, File.ReadAllText(In("work", "r.md")));
        // Any letter case; one line
        (output, _, _, _) = Run("replace -i r.md maren Marit\n");
        Assert.Contains(Lang.F("{0}: {1} replaced, in {2} lines", In("work", "r.md"), 4, 2), output);
        Assert.DoesNotContain("MAREN", File.ReadAllText(In("work", "r.md")));
        (output, _, _, _) = Run("replace r.md Nobody \"No one\"\nreplace r.md \"stood at\" \"\"\n");
        Assert.Contains(Lang.F("{0}: 1 replaced, in line {1}", In("work", "r.md"), 2), output);
        Assert.StartsWith("Marit  the rail.\r\nNo one spoke.", File.ReadAllText(In("work", "r.md")));
    }

    [Fact]
    public void ReplaceN_OnlyShowsWhatWouldChange()
    {
        File.WriteAllText(In("work", "r.md"), "draft one\ndraft two\n");
        var (output, errors, _, _) = Run("replace -n r.md draft final\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("draft one\ndraft two\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains("  1  final one\n  2  final two\n", output);
        Assert.Contains(Lang.F("{0}: {1} would be replaced, in {2} lines (-n: nothing written)", In("work", "r.md"), 2, 2), output);
        // Nothing to undo in the same shell: nothing was written
        Assert.Contains(Lang.T("Nothing to undo: no file has been changed since Beeline started"), output);
        // "-i -n" in any order
        (output, _, _, _) = Run("replace -i -n r.md DRAFT final\n");
        Assert.Contains(Lang.F("{0}: {1} would be replaced, in {2} lines (-n: nothing written)", In("work", "r.md"), 2, 2), output);
    }

    [Fact]
    public void Replace_ShowsAtMostAPeekOfLines_BetweenTheMarkers()
    {
        try
        {
            MarkersAsSet();
            File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 40).Select(n => "line " + n + " x\n")));
            var (output, _, _, _) = Run("replace long.md x y\n");
            Assert.Contains(ShellSession.TopMarker + "long.md\n   1  line 1 y\n", output);
            Assert.Contains("  15  line 15 y\n  " + Lang.F("(and {0} more lines)", 25) + "\n" + ShellSession.EndMarker +
                            Lang.F("{0} lines of {1}", 40, 40) + "\n", output);
            Assert.DoesNotContain("  16  line 16 y", output);
            File.WriteAllText(In("work", "s.md"), "a\nb x\nc\n");
            (output, _, _, _) = Run("replace s.md x y\n");
            Assert.Contains(ShellSession.AboveMarker + "s.md\n  2  b y\n" + ShellSession.BelowMarker + Lang.F("1 line of {0}", 3), output);
        }
        finally
        {
            MarkersAsSet();
        }
    }

    [Fact]
    public void Replace_TellsWhatItCannotDo_AndNeverLogsTheTexts()
    {
        File.WriteAllText(In("work", "r.md"), "same\n");
        var (output, errors, _, _) = Run("replace r.md\nreplace r.md \"\" x\nreplace -z r.md a b\nreplace r.md secret other\n" +
                                         "replace r.md same same\nreplace @ a b\nreplace Draft a b\n");
        Assert.Contains(Lang.T("Give the file, the text and what replaces it: replace notes.md draft final"), errors);
        Assert.Contains(Lang.F("Not taken: {0} (-n: only show what would change, -i: any letter case, -x: a regular expression)", "-z"), errors);
        Assert.Contains(Lang.F("No {0} in {1}", "secret", "r.md"), output);
        Assert.Contains(Lang.T("Nothing changed: the new text is the same as the old"), output);
        Assert.Contains(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"), errors);
        Assert.Contains(Lang.F("Not a file: {0}", In("work", "Draft")), errors);
        Run("replace r.md same Hidden\n");
        Assert.DoesNotContain("Hidden", string.Join("\n", EventLog.All));
        Assert.DoesNotContain("same", string.Join("\n", EventLog.All.Where(entry => entry.Contains("Replace"))));
        // @: the file worked on
        (_, errors, _, _) = Run("peek r.md\nreplace @ Hidden Shown\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Shown\n", File.ReadAllText(In("work", "r.md")));
    }

    [Fact]
    public void Replace_TabCompletesTheOptionsAndTheFile()
    {
        Assert.Equal("replace -n", Tab(Completion(), "replace -"));
        Assert.Equal("replace -n -i", Tab(Completion(), "replace -n -"));
        Assert.Equal("replace -i plot.md", Tab(Completion(), "replace -i pl"));
        Assert.Contains("replace [-n] [-i] [-x] [file|n] old new", Run("help replace\n").Output);
    }

    // ---- replace -n asks at a terminal

    // Lines read one at a time, and something done before a line is read (the file changed while a question waits)
    private sealed class ReaderWithStep(string text, int before, Action step) : StringReader(text)
    {
        private int _read;

        public override string? ReadLine()
        {
            if (++_read == before) step();
            return base.ReadLine();
        }
    }

    [Fact]
    public void ReplaceN_AtATerminal_AsksAndReplacesOnYes_NoFirst()
    {
        File.WriteAllText(In("work", "r.md"), "draft one\ndraft two\n");
        // Enter alone and n: nothing changed
        var (output, _, _, _) = Run("replace -n r.md draft final\n\nreplace -n r.md draft final\nn\n", terminal: true);
        Assert.Equal("draft one\ndraft two\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains(Lang.F("{0}: {1} would be replaced, in {2} lines", In("work", "r.md"), 2, 2), output);
        Assert.Contains(Lang.F("Replace them in {0}?", "r.md"), output);
        Assert.Equal(2, output.Split(Lang.T("Nothing was changed")).Length - 1);
        Assert.DoesNotContain("(-n:", output);
        // y: replaced as shown, and undo takes it back
        (output, _, _, _) = Run("replace -n r.md draft final\ny\n", terminal: true);
        Assert.Equal("final one\nfinal two\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains(Lang.F("{0}: {1} replaced, in {2} lines", In("work", "r.md"), 2, 2), output);
        (output, _, _, _) = Run("replace -n r.md final draft\ny\nundo\n", terminal: true);
        Assert.Equal("final one\nfinal two\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains(Lang.F("Undone: {0}", "replace -n r.md final draft"), output);
    }

    [Fact]
    public void ReplaceN_FromAFile_NeverAsksNorWrites_NotEvenWithYes()
    {
        File.WriteAllText(In("work", "r.md"), "draft\n");
        var (output, _, _, _) = Run("replace -n r.md draft final\ny\n", yes: true);
        Assert.Equal("draft\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains(Lang.F("{0}: 1 would be replaced, in line {1} (-n: nothing written)", In("work", "r.md"), 1), output);
        Assert.DoesNotContain(Lang.F("Replace them in {0}?", "r.md"), output);
    }

    [Fact]
    public void ReplaceN_WritesNothing_WhenTheFileWasChangedWhileItAsked()
    {
        File.WriteAllText(In("work", "r.md"), "draft\n");
        var output = new StringWriter();
        var errors = new StringWriter();
        // (the answer is the second line read: the file is changed just before it)
        var input = new ReaderWithStep("replace -n r.md draft final\ny\n", 2,
            () => File.WriteAllText(In("work", "r.md"), "draft, changed\n"));
        Shell.Run(new ShellSession(input, output, errors, In("work"), true));
        Assert.Equal("draft, changed\n", File.ReadAllText(In("work", "r.md")));
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing written (run replace again)", In("work", "r.md")),
            errors.ToString().Replace("\r\n", "\n"));
    }

    // ---- Review of 1.5.9

    [Fact]
    public void TagRename_ToTheSameName_IsRefused_AndTheFilesKeepTheTag()
    {
        Run("tag add plot.md draft\n");
        var (_, errors, _, _) = Run("tag rename draft Draft\n");
        Assert.Contains(Lang.F("The tag is called {0} already", "draft"), errors);
        Assert.Equal(["draft"], FileTags.TagsOf(In("work", "plot.md")));
    }

    [Fact]
    public void Tag_TakesNoNameThatStartsWithADash_AndDashLOnlyFirst()
    {
        var (_, errors, _, _) = Run("tag add plot.md -x\n");
        Assert.Contains(Lang.F("Not a name for a tag: {0} (letters, digits, - and _)", "-x"), errors);
        // A file named -l can be given a tag; -l after the tag is not taken for the option
        File.WriteAllText(In("work", "-l"), "x\n");
        (_, errors, _, _) = Run("tag add -l draft\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(["draft"], FileTags.TagsOf(In("work", "-l")));
        Assert.Contains(Lang.T("Give one tag: tag draft (tag add notes.md draft gives a file a tag)"), Run("tag draft -l\n").Errors);
        Assert.Equal("tag -l", Tab(Completion(), "tag -"));
        Assert.Equal("tag -l draft", Tab(Completion(), "tag -l d"));
        Assert.Contains("tag -l [name]", Run("help tag\n").Output);
    }

    [UnixFact]
    public void OnLinuxAndMacOS_AFileWithATabInItsName_CannotHaveTags()
    {
        var odd = In("work", "a\tb.md");
        File.WriteAllText(odd, "x\n");
        var (_, errors, _, _) = Run("ls\ntag add 3 draft\n");
        Assert.Contains(Lang.F("{0} has a tab or a line break in its name: it cannot have tags", odd), errors);
        Assert.Empty(FileTags.All());
    }

    [Fact]
    public void TheTopAndTheBottomOfAPeek_AreOfTheFilePeekedLast_NotAFileNamedBottomOrTop()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        File.WriteAllText(In("work", "bottom"), "not this\n");
        File.WriteAllText(In("work", "top"), "nor this\n");
        var (output, errors, _, _) = Run("_\npeek long.md +10 5\n_\n^\npeek bottom\npeek top\n");
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Equal(new[] { (10, 14), (56, 60), (1, 5), (56, 60), (1, 5) }.Select(w => Lang.F("(lines {0}-{1} of {2})", w.Item1, w.Item2, 60)),
            Windows(output));
        Assert.DoesNotContain("not this", output);
        Assert.DoesNotContain("nor this", output);
        // (the file named so: with a path)
        Assert.Contains("not this", Run("peek ./bottom\n").Output);
        // The keys of Vim are no commands (a word of letters alone is no short program either)
        foreach (var key in new[] { "j", "jj", "k", "kk", "G", "gg" })
        {
            Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", key), Run("peek long.md\n" + key + "\n").Errors);
        }
    }

    [Fact]
    public void ReplaceI_CountsOnlyWhatChanges_AndTellsWhenNothingWould()
    {
        File.WriteAllText(In("work", "r.md"), "Draft draft\nDraft\n");
        var (output, _, _, _) = Run("replace -i r.md draft Draft\n");
        Assert.Contains(Lang.F("{0}: 1 replaced, in line {1}", In("work", "r.md"), 1), output);
        Assert.Equal("Draft Draft\nDraft\n", File.ReadAllText(In("work", "r.md")));
        (output, _, _, _) = Run("replace -i r.md draft Draft\n");
        Assert.Contains(Lang.T("Nothing changed: the new text is the same as the old"), output);
        Assert.Equal(("Draft x", 1), ShellSession.ReplacedIn("draft x", "DRAFT", "Draft", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(("Draft x", 0), ShellSession.ReplacedIn("Draft x", "DRAFT", "Draft", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReplaceN_AnsweredNo_LeavesFileAndLine_AndALoneDashIsAFile()
    {
        File.WriteAllText(In("work", "r.md"), "draft\n");
        var (_, _, _, session) = Run("peek plot.md\nreplace -n r.md draft final\nn\necho $file\n", terminal: true);
        Assert.Equal(In("work", "plot.md"), session.WorkedFile);
        (_, _, _, session) = Run("peek plot.md\nreplace -n r.md draft final\n");
        Assert.Equal(In("work", "plot.md"), session.WorkedFile);
        // (the options and the file take paths; a lone "-" is the file)
        Assert.Equal(3, ShellSession.ReplaceWords("-n -i r.md a b"));
        Assert.Equal(1, ShellSession.ReplaceWords("- a b"));
    }

    [Fact]
    public void Forget_TellsThatDollarTagStays()
    {
        // (the question, and the note under it, at a terminal; Enter: No)
        var (output, _, _, _) = Run("forget\n\n", terminal: true);
        Assert.Contains("$file and $tag", output);
        Assert.Contains(Lang.T("Nothing forgotten"), output);
    }

    // ---- 1.6.0: short forms in help, rec and res

    [Fact]
    public void Help_StartsWithTheShortForms_ThenTheCommandsTheKeysAndTheNames_AndRecIsRecent()
    {
        var output = Run("help\n").Output;
        Assert.StartsWith(Lang.T("Short forms:") + "\n", output);
        Assert.DoesNotContain("A line editor", output);
        // Each short name and letter, with the verbose command it runs and what that does
        foreach (var row in new[] { "h, hist", "r, rec", "hot", "del", "cls", "q, quit", "exp", "b, pb", "U", "u", "x" })
        {
            Assert.Matches(@"\n  " + System.Text.RegularExpressions.Regex.Escape(row) + " +[a-z]+[a-z .]*: ", output);
        }

        Assert.Matches(@"\n  h, hist +history: ", output);
        Assert.Matches(@"\n  q, quit +exit: ", output);
        Assert.Matches(@"\n  x +clip lines \.\.\. cut: ", output);
        // The places and the signs too: @, %, a row, a line, the commands that start with a line, the signs of peek and
        // again, and the short program
        foreach (var row in new[] { "@", "%", "+12, 16-24", "a%+6", "+12 text", "+, ++, -, --", ".", "^, _", "/text", "!!, !n", "o10p1l20", "l" })
        {
            Assert.Matches(@"\n  " + System.Text.RegularExpressions.Regex.Escape(row) + "  ", output);
        }

        // Then the commands, the keys of the line and the names: a short form is not among the commands again, and % is
        // with the short forms
        var commands = output.IndexOf("\n" + Lang.T("Commands:") + "\n", StringComparison.Ordinal);
        var keys = output.IndexOf(Lang.T("Editing the line with the keys of Vim (help keys; set editmode plain: off):"), StringComparison.Ordinal);
        var names = output.IndexOf(Lang.T("Names set by Beeline, put in any command (reg lists them with their values):"), StringComparison.Ordinal);
        Assert.True(commands > 0 && keys > commands && names > keys, output);
        Assert.Contains("\n  pwd ", output[commands..keys]);
        // (n is no short form: how the rows of the commands are written, above them)
        Assert.DoesNotContain("\n  n  ", output);
        // (broken between words, as wide as the window: 79 columns in a script)
        var notation = output[(commands + 1)..output.IndexOf("\n  pwd ", commands, StringComparison.Ordinal)];
        Assert.Equal(Lang.T("Commands:") + " " + Lang.T("[...] can be left out, a|b is a or b, and n is a row of the last list (open 3, cd 2)"),
            notation.Replace('\n', ' '));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, @"\n  \+12 text "));
        Assert.DoesNotContain("\n  %", output[names..]);
        // rec lists what recent lists
        FileHistory.Parse(string.Empty);
        FileRules.AddToHistory(In("work", "plot.md"));
        Assert.Equal(Run("recent\n").Output, Run("rec\n").Output);
        Assert.Contains("recent [-l] [-s] [-f] [-n]", Run("help rec\n").Output);
        // Accepted, but not offered by Tab
        Assert.DoesNotContain("rec", Commands.Names());
        Assert.Equal("rec ...", EventLog.CommandName("rec -s"));
    }

    // ---- 1.6.0: searching the tagged files

    // Three tagged files: two with draft, one with ferry
    private void ThreeTaggedFiles()
    {
        File.WriteAllText(In("work", "chapter-a.md"), "The storm came.\nquiet\n");
        File.WriteAllText(In("work", "chapter-b.md"), "calm\n");
        File.WriteAllText(In("work", "notes-c.md"), "x\nA storm, later.\n");
        Run("tag add chapter-a.md draft\ntag add chapter-b.md draft\ntag add notes-c.md ferry\n");
    }

    [Fact]
    public void TagsFilterAndT_SearchTheNamesAndTheLinesOfAllTaggedFiles()
    {
        ThreeTaggedFiles();
        var (output, errors, _, _) = Run("tags filter chapter\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  chapter-a.md  draft\n  2  chapter-b.md  draft\n", output);
        Assert.DoesNotContain("notes-c.md", output);
        // -t: the line found, numbered as in the whole list, and open 3 opens the file at that line
        (output, errors, _, var session) = Run("tags -t storm\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  chapter-a.md:1  The storm came.\n  3  notes-c.md:2    A storm, later.\n", output);
        Assert.DoesNotContain("chapter-b.md", output);
        Assert.Equal((2, 1), session.LastList[2].At);
        // Both: the name and the line
        (output, _, _, _) = Run("tags filter notes -t storm\n");
        Assert.Contains("  3  notes-c.md:2  A storm, later.\n", output);
        Assert.DoesNotContain("chapter-a.md", output);
        (output, _, _, _) = Run("tags -t nowhere\ntags filter nothing\n");
        Assert.Contains(Lang.F("No file has {0} in a line", "nowhere"), output);
        Assert.Contains(Lang.F("No files with {0} in them", "nothing"), output);
    }

    [Fact]
    public void TagFilterAndT_SearchTheFilesOfATag_AndTheTagIsThenDollarTag()
    {
        ThreeTaggedFiles();
        ShellSession.ForgetTag();
        var (output, errors, _, _) = Run("tag draft filter b\necho $tag\ntag draft -t storm\ntag -t calm\ntag filter a.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  2  chapter-b.md\n", output);
        Assert.Contains("draft\n", output);
        Assert.Contains("  1  chapter-a.md:1  The storm came.\n", output);
        Assert.Contains("  2  chapter-b.md:1  calm\n", output);
        Assert.Contains("  1  chapter-a.md\n", output);
        // Not the files of another tag
        Assert.DoesNotContain("notes-c.md", output);
        // Full paths with -l
        (output, _, _, _) = Run("tag -l draft -t calm\n");
        Assert.Contains(In("work", "chapter-b.md") + ":1  calm", output);
    }

    [Fact]
    public void TagSearch_TellsWhatItNeeds()
    {
        ThreeTaggedFiles();
        var (_, errors, _, _) = Run("tags -t\ntag draft filter\ntag draft other\ntag bad/name -t x\n");
        Assert.Contains(Lang.T("Give a text after -t: tags -t storm, tag draft -t storm"), errors);
        Assert.Contains(Lang.T("Give a text: tags filter chapter, tag draft filter chapter (or *.md)"), errors);
        Assert.Contains(Lang.T("Give one tag: tag draft (tag add notes.md draft gives a file a tag)"), errors);
        Assert.Contains(Lang.F("Not a name for a tag: {0} (letters, digits, - and _)", "bad/name"), errors);
        ShellSession.ForgetTag();
        (_, errors, _, _) = Run("tag -t storm\n");
        Assert.Contains(Lang.T("No tag yet: tag add notes.md draft, then tag draft"), errors);
        Assert.Equal("tags filter", Tab(Completion(), "tags fi"));
        Assert.Equal("tag draft filter", Tab(Completion(), "tag draft fi"));
        Assert.Equal("tag draft -t", Tab(Completion(), "tag draft -"));
        Assert.Contains("tags filter|-t text", Run("help tags\n").Output);
        Assert.Contains("tag [name] filter|-t text", Run("help tag\n").Output);
    }

    // ---- 1.6.0: help -t

    [Fact]
    public void HelpT_ShowsTheRowsWithTheText_InTheCommandOrWhatItDoes()
    {
        var (output, errors, _, _) = Run("help -t start\n");
        Assert.Equal(string.Empty, errors);
        // In the command, and in what it does
        Assert.Contains("lines [file|n] lines start|end text", output);
        Assert.Contains("lines [file] lines unstart|unend text", output);
        Assert.DoesNotContain("  pwd  ", output);
        Assert.DoesNotContain(Lang.T("Short forms:"), output);
        // Letter case alike, and * as in the other searches; the short forms too
        (output, _, _, _) = Run("help -t START\nhelp -t peek*top\nhelp -t hist\n");
        Assert.Contains("lines [file|n] lines start|end text", output);
        Assert.Contains("peek [f] top|middle|bottom|n%", output);
        Assert.Matches(@"  h, hist +history: ", output);
        (output, errors, _, _) = Run("help -t xyzzy\nhelp -t\n");
        Assert.Contains(Lang.F("Nothing in help has {0}", "xyzzy"), output);
        Assert.Contains(Lang.T("Give a text after -t: help -t start"), errors);
        Assert.Contains("help -t text", Run("help help\n").Output);
        Assert.Equal("help -t", Tab(Completion(), "help -"));
    }

    // ---- 1.6.0: cd - and $prev

    [Fact]
    public void CdDash_GoesBackAndForth_AfterAnyCommandThatChangedTheDirectory()
    {
        var (output, errors, _, session) = Run("cd -\ncd Draft\ncd -\necho $prev\ncd -\nup\ncd -\ncd ../plot.md\ncd -\n");
        Assert.Contains(Lang.T("No directory before this one yet: cd - goes back after cd, up, home, hot ..."), errors);
        var lines = output.Split('\n');
        // cd Draft, cd -: back in work, and $prev is Draft; cd - again: Draft
        Assert.Equal(In("work"), lines[0]);
        Assert.Equal(In("work", "Draft"), lines[1]);
        Assert.Equal(In("work", "Draft"), lines[2]);
        // up (from Draft to work), cd -: Draft again
        Assert.Equal(In("work", "Draft"), lines[3]);
        // cd to a file: the directory of the file; cd -: back
        Assert.Equal(In("work", "Draft"), session.Directory);
    }

    [Fact]
    public void CdDash_TellsWhenThePreviousIsGone_AndFollowsARename()
    {
        Directory.CreateDirectory(In("work", "old"));
        var (output, errors, _, _) = Run("cd old\nup\nrename old new\ncd -\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work", "new") + "\n", output);
        // The directory renamed while the shell was in it: the shell goes with it, which is not a move to go back from
        (_, _, _, var session) = Run("cd new\nrename . newer\ncd -\n");
        Assert.Equal(In("work"), session.Directory);
        // Gone
        (_, errors, _, session) = Run("cd newer\nup\ndelete newer\ncd -\n", yes: true);
        Assert.Contains(Lang.F("{0} is not there any more: Beeline stays here", In("work", "newer")), errors);
        Assert.Equal(In("work"), session.Directory);
        Assert.Contains("cd -", Run("help cd\n").Output);
    }

    // ---- 1.6.0: the keys of the line, and again edit

    [Fact]
    public void TheLine_CtrlAAndCtrlE_GoToTheStartAndTheEnd_CtrlArrowsAWordAtATime()
    {
        // Ctrl+A, then a letter at the start; Ctrl+E, then one at the end
        Assert.Equal("Xinsert a b Y", ReadLine("insert a b<C-a>X<C-e> Y<CR>").Line);
        // Ctrl+Left twice: before "b"; Ctrl+Right: after "b"
        Assert.Equal("one two_ three", ReadLine("one two three<C-Left><C-Left><C-Right>_<CR>").Line);
        // Option+Left and Option+Right of macOS (Alt+B, Alt+F): the same, and no letter typed
        Assert.Equal("one two_ three", ReadLine("one two three<M-b><M-b><M-f>_<CR>").Line);
        // Blanks before a word are skipped; at the ends nothing moves
        Assert.Equal("[a  b", ReadLine("a  b<C-Left><C-Left><C-Left>[<CR>").Line);
        Assert.Equal("a  b]", ReadLine("a  b<C-Right><C-Right>]<CR>").Line);
    }

    [Fact]
    public void AgainEdit_PutsTheCommandInAFile_ToChangeAndRun_AndTheFileIsDeleted()
    {
        File.WriteAllText(In("work", "e.md"), "start\n");
        var (output, errors, _, _) = Run("insrt e.md bottom it alwyas did\nagain edit\nreplace $cmd insrt insert\n" +
                                         "replace $cmd alwyas always\nrun $cmd\nr\n", terminal: true);
        Assert.Contains("  1  insrt e.md bottom it alwyas did\n", output);
        Assert.Equal("start\nit always did\n", File.ReadAllText(In("work", "e.md")));
        // In the folder "temp" of the data directory, and deleted when the shell is left
        var temp = Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), "temp");
        Assert.True(Directory.Exists(temp));
        Assert.Contains(Path.Combine(temp, "beeline-commands-" + Environment.ProcessId + ".txt"), output);
        Assert.Empty(Directory.GetFiles(temp));
        // (the command typed wrong was told, and kept for again)
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "insrt"), errors);
    }

    [Fact]
    public void AgainEdit_FilesOfAShellNotLeft_AreDeleted_WhenTheProcessIsNotRunning()
    {
        var temp = Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), "temp");
        Directory.CreateDirectory(temp);
        // A process that is not running (no process has the largest number), and files of other names
        var stopped = Path.Combine(temp, "beeline-commands-" + int.MaxValue + ".txt");
        File.WriteAllText(stopped, "pwd\n");
        File.WriteAllText(Path.Combine(temp, "notes.txt"), "x\n");
        File.WriteAllText(Path.Combine(temp, "beeline-commands-x.txt"), "x\n");
        Run("pwd\n");
        Assert.False(File.Exists(stopped));
        Assert.True(File.Exists(Path.Combine(temp, "notes.txt")));
        Assert.True(File.Exists(Path.Combine(temp, "beeline-commands-x.txt")));
    }

    [Fact]
    public void RunCmd_ShowsTheCommandsAndAsks_RunEditOrCancel_AndRunYRunsAtOnce()
    {
        File.WriteAllText(In("work", "e.md"), "start\n");
        const string typed = "insert e.md bottom one\nagain edit\nundo\n";
        // Enter: run (the first choice); the commands are shown before the question
        var (output, _, _, _) = Run(typed + "run $cmd\n\n", terminal: true);
        Assert.Contains(Lang.T("Run these commands?"), output);
        Assert.Contains("  1  insert e.md bottom one\n", output.Split(Lang.T("Run these commands?"))[^2]);
        Assert.Equal("start\none\n", File.ReadAllText(In("work", "e.md")));
        // Edit: nothing runs, and $cmd is kept to change and run again
        File.WriteAllText(In("work", "e.md"), "start\n");
        (output, _, _, _) = Run(typed + "run $cmd\ne\nreplace $cmd one two\nrun $cmd\nr\n", terminal: true);
        Assert.Contains(Lang.T("Not run: change $cmd, then run $cmd again"), output);
        Assert.Equal("start\ntwo\n", File.ReadAllText(In("work", "e.md")));
        // Cancel: nothing runs, and $cmd is deleted
        File.WriteAllText(In("work", "e.md"), "start\n");
        (output, var errors, _, _) = Run(typed + "run $cmd\nc\necho $cmd\n", terminal: true);
        Assert.Contains(Lang.T("Not run: $cmd is deleted (again edit makes a new one)"), output);
        Assert.Contains(Lang.T("No $cmd yet: again edit puts the commands typed in it"), errors);
        Assert.Equal("start\n", File.ReadAllText(In("work", "e.md")));
        // No answer (the end of the input, as Esc): kept, nothing runs
        (output, _, _, _) = Run(typed + "run $cmd\n", terminal: true);
        Assert.Contains(Lang.T("Not run: change $cmd, then run $cmd again"), output);
        Assert.Equal("start\n", File.ReadAllText(In("work", "e.md")));
        // -y: run at once, without the question
        (output, _, _, _) = Run(typed + "run -y $cmd\n", terminal: true);
        Assert.DoesNotContain(Lang.T("Run these commands?"), output);
        Assert.Equal("start\none\n", File.ReadAllText(In("work", "e.md")));
        // Another file of commands is not asked about, also with -y
        File.WriteAllText(In("work", "c.txt"), "pwd\n");
        (output, errors, _, _) = Run("run c.txt\nrun -y c.txt\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.DoesNotContain(Lang.T("Run these commands?"), output);
        Assert.Contains("run [-y] $cmd", Run("help run\n").Output);
        Assert.Equal("run -y -r", Tab(Completion(), "run -y -"));
        Assert.Equal("run -r 3 -y", Tab(Completion(), "run -r 3 -"));
    }

    // ---- 1.6.0: the findings of the review before the release

    // The folder of the file of "again edit"
    private static string CommandsTemp() => Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), "temp");

    [Fact]
    public void Undo_GoesOnAfterCmd_WasCancelledOrWrittenAnew_AndCmdLeavesRedo()
    {
        File.WriteAllText(In("work", "e.md"), "start\n");
        // A change of $cmd, then Cancel: undo takes back the insert before it (the $cmd step is gone with the file)
        var (_, errors, _, _) = Run("insert e.md bottom one\nagain edit\nreplace $cmd one two\nrun $cmd\nc\nundo\n",
            terminal: true);
        Assert.Equal("start\n", File.ReadAllText(In("work", "e.md")));
        Assert.DoesNotContain("beeline-commands-", errors);
        // A second again edit writes it anew: the same
        File.WriteAllText(In("work", "e.md"), "start\n");
        (_, errors, _, _) = Run("insert e.md bottom one\nagain edit\nreplace $cmd one two\npwd\nagain edit\nundo\n",
            terminal: true);
        Assert.Equal("start\n", File.ReadAllText(In("work", "e.md")));
        Assert.DoesNotContain("beeline-commands-", errors);
        // Deleted with delete: for good (not in the trash), and the same
        File.WriteAllText(In("work", "e.md"), "start\n");
        (_, errors, _, _) = Run("insert e.md bottom one\nagain edit\nreplace $cmd one two\ndelete $cmd\n" +
                                DialogText.ChoiceYes + "\nundo\n",
            terminal: true);
        Assert.Equal("start\n", File.ReadAllText(In("work", "e.md")));
        Assert.DoesNotContain("beeline-commands-", errors);
        Assert.Empty(Directory.GetFiles(CommandsTemp()));
        Assert.False(Directory.Exists(FileOperations.TrashDirectory) &&
                     Directory.EnumerateFiles(FileOperations.TrashDirectory, "beeline-commands-*", SearchOption.AllDirectories).Any());
        // A change of $cmd leaves the redo of the files worked on
        File.WriteAllText(In("work", "e.md"), "start\n");
        Run("insert e.md bottom one\nundo\nagain edit\nreplace $cmd one two\nredo\n", terminal: true);
        Assert.Equal("start\none\n", File.ReadAllText(In("work", "e.md")));
    }

    [Fact]
    public void CommandsFiles_LeftBehind_AreDeleted_WhenNoBeelineRunsWithTheNumber_AndAreNotCmd()
    {
        var temp = CommandsTemp();
        Directory.CreateDirectory(temp);
        // A number of the system (4 on Windows, 1 on Linux and macOS): a process that is not a Beeline, which a user
        // may not open; and a temporary file of a save that was cut off
        var system = Path.Combine(temp, "beeline-commands-" + (OperatingSystem.IsWindows() ? 4 : 1) + ".txt");
        var cut = Path.Combine(temp, "beeline-commands-" + int.MaxValue + ".txt.1a2b3c4d.tmp");
        File.WriteAllText(system, "pwd\n");
        File.WriteAllText(cut, "pwd\n");
        // A file with the number of this process, left by a Beeline before: not $cmd
        File.WriteAllText(Path.Combine(temp, "beeline-commands-" + Environment.ProcessId + ".txt"), "pwd\n");
        var (_, errors, _, _) = Run("echo $cmd\n");
        Assert.Contains(Lang.T("No $cmd yet: again edit puts the commands typed in it"), errors);
        Assert.Empty(Directory.GetFiles(temp));
    }

    [Fact]
    public void OpenAndPeekCmd_LeaveFileThePeekAndTheLatestFiles()
    {
        File.WriteAllText(In("work", "e.md"), "one\ntwo\nthree\n");
        FileHistory.Parse(string.Empty);
        var (output, errors, _, session) = Run("peek e.md 2\nchnage e.md +2 TWO\nagain edit\nopen $cmd\npeek $cmd\n" +
                                               "echo $peek\n.\n", terminal: true);
        Assert.Contains(Lang.T("$cmd is changed with the commands: replace $cmd old new, word $cmd 1 3 replace new"), errors);
        Assert.Equal(In("work", "e.md"), session.WorkedFile);
        // $peek and "." are still those of e.md: its lines, and its window again (1-2, as peek e.md 2 showed it)
        Assert.Contains("> one\ntwo\n", output);
        Assert.Equal(2, output.Split("  1  one\n  2  two\n").Length - 1);
        FileHistory.Load();
        Assert.DoesNotContain(FileHistory.Items, item => item.Path.Contains("beeline-commands-"));
    }

    [Fact]
    public void Tag_FilterIsNotANewName_AndATagNamedFilterBeforeIsStillListed()
    {
        File.WriteAllText(In("work", "plot.md"), "x\n");
        var (_, errors, _, _) = Run("tag add plot.md filter\ntag add plot.md draft\ntag rename draft Filter\n");
        Assert.Equal(2, errors.Split(Lang.F("{0} is a word of the tag command: give the tag another name", "filter"))
            .Length - 1);
        Assert.DoesNotContain(FileTags.All(), pair => pair.Tag == "filter");
        // A tag named filter, given before: tag filter lists it, and it can be renamed
        FileTags.Parse(In("work", "plot.md") + "\tfilter\n");
        FileTags.Save();
        var (output, _, _, _) = Run("tag filter\ntag rename filter old\n");
        Assert.Contains("plot.md", output);
        Assert.Contains(FileTags.All(), pair => pair.Tag == "old");
        // tags filter alone is still a search without a text
        Assert.Contains(Lang.T("Give a text: tags filter chapter, tag draft filter chapter (or *.md)"),
            Run("tags filter\n").Errors);
    }

    [Fact]
    public void Rec_PutsItsListInARegister_AndTabCompletesItsOptions()
    {
        File.WriteAllText(In("work", "plot.md"), "x\n");
        FileHistory.Parse(string.Empty);
        FileHistory.Add(In("work", "plot.md"), DateTime.UtcNow);
        FileHistory.Save();
        var (_, errors, _, _) = Run("rec > $x\necho $x\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("plot.md", ShellRegisters.Get("x"));
        Assert.Equal("rec -l", Tab(Completion(), "rec -"));
    }

    [Fact]
    public void Prev_BeforeAnyCd_IsTold_AndCdDashAfterARunThatRenamedTheDirectory()
    {
        Assert.Contains(Lang.T("No directory before this one yet: cd, up, home ... give $prev"), Run("ls $prev\n").Errors);
        // In d: a run renames it and runs on; the directory before stays work, not the old name of d
        Directory.CreateDirectory(In("work", "d"));
        File.WriteAllText(In("work", "s.txt"), "rename . d2\npwd\n");
        var (output, errors, _, session) = Run("cd d\nrun ../s.txt\necho $prev\ncd -\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(In("work") + "\n", output.Split("echo $prev")[^1]);
        Assert.Equal(In("work"), session.Directory);
    }

    [Fact]
    public void PeekAll_OfAnEmptyFile_AndRunY_WithWordsAndInQuotes()
    {
        File.WriteAllText(In("work", "empty.md"), string.Empty);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "empty.md"), 0), Run("peek empty.md all\n").Output);
        // run -y $cmd with a word: a command of one line gets it at its end; "-y" in quotes is -y too
        var (output, errors, _, _) = Run("echo a\nagain edit\nrun -y $cmd b\nrun \"-y\" $cmd c\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains("a b\n", output);
        Assert.Contains("a c\n", output);
    }

    [Fact]
    public void ShortForms_AreInTheTableOfTheShell_AndHelpTellsTheirCommands()
    {
        var all = Commands.All();
        foreach (var (shortForm, command) in ShellSession.ShortFormsOf)
        {
            Assert.Contains(shortForm, all);
            Assert.Contains(command.Split(' ')[0], Commands.Names());
            // (help with it: its row of the short forms, then rows of the command it runs)
            var shown = HelpCommands(shortForm);
            Assert.Contains(shortForm, shown[0].Split(", "));
            Assert.Matches(@"^  \S.*? +" + System.Text.RegularExpressions.Regex.Escape(command) + ": ", Run("help " + shortForm + "\n").Output);
            Assert.NotEmpty(shown.Skip(1));
            Assert.All(shown.Skip(1), row => Assert.Contains(row, HelpCommands(command.Split(' ')[0])));
        }
    }

    [Fact]
    public void AgainEdit_TakesSeveralCommands_AndIsRefusedInAFile()
    {
        File.WriteAllText(In("work", "e.md"), "x\n");
        var (output, _, _, session) = Run("insert e.md bottom a\ninsert e.md bottom b\nagain edit 2-1\n", terminal: true);
        // The oldest first, a command on each line; $file stays the file worked on
        Assert.Contains("  1  insert e.md bottom a\n  2  insert e.md bottom b\n", output);
        Assert.Equal(In("work", "e.md"), session.WorkedFile);
        var (_, errors, _, _) = Run("again edit\n");
        Assert.Contains(Lang.T("again edit is for the commands typed at the prompt: not in a run"), errors);
        (_, errors, _, _) = Run("pwd\nagain edit x\nagain edit 9\n", terminal: true);
        Assert.Contains(Lang.T("Give the numbers of the commands: again edit, again edit 3, again edit 3-5"), errors);
        Assert.Contains("again edit [n|n-m]", Run("help again\n").Output);
        Assert.Equal("again edit", Tab(Completion(), "again e"));
    }

    [Fact]
    public void Cmd_IsTheFileOfAgainEdit_AndCommandsOnItLeaveFileLineAndTheLastList()
    {
        File.WriteAllText(In("work", "e.md"), "one\ntwo\nthree\n");
        FileHistory.Parse(string.Empty);
        // Working on e.md at line 2; then a command typed wrong, fixed in $cmd
        var (output, _, _, session) = Run(
            "peek e.md 2\nchnage e.md +2 TWO\nagain edit\necho $cmd\nreplace $cmd chnage change\nwords $cmd 1\n" +
            "peek $cmd\necho $file $line\nundo\nreplace $cmd chnage change\nrun -y $cmd\necho $file $line\n", terminal: true);
        Assert.Contains("beeline-commands-", output);
        // While $cmd is changed: $file and $line are still e.md at line 2
        Assert.Contains(In("work", "e.md") + " 2\n", output);
        // run $cmd runs the command, and that command works on e.md as typed
        Assert.Equal("one\nTWO\nthree\n", File.ReadAllText(In("work", "e.md")));
        Assert.Equal(In("work", "e.md"), session.WorkedFile);
        // Not in the latest files
        FileHistory.Load();
        Assert.DoesNotContain(FileHistory.Items, item => item.Path.Contains("beeline-commands-"));
        // After the shell: no $cmd
        Assert.Contains(Lang.T("No $cmd yet: again edit puts the commands typed in it"), Run("echo $cmd\n").Errors);
    }

    // ---- 1.6.1: a quote in a text, and lines remove

    [Theory]
    [InlineData("replace \"\"\"\" \"\"", new[] { "replace", "\"", "" })]
    [InlineData("\"say \"\"hi\"\"\"", new[] { "say \"hi\"" })]
    [InlineData("\"a\"\"b\" c", new[] { "a\"b", "c" })]
    [InlineData("\"\"\"lines\" lines", new[] { "\"lines", "lines" })]
    [InlineData("rename \"my notes.md\" new.md", new[] { "rename", "my notes.md", "new.md" })]
    [InlineData("\"\" \"\"", new[] { "", "" })]
    public void Words_TakeTwoQuotesInQuotes_AsOneQuote(string text, string[] expected)
    {
        Assert.Equal(expected, ShellSession.Words(text));
    }

    [Theory]
    [InlineData("\"\"\"\"", "\"")]
    [InlineData("\"say \"\"hi\"\"\"", "say \"hi\"")]
    [InlineData("\"- [ ] \"", "- [ ] ")]
    [InlineData("\"\"", "")]
    [InlineData("\"a\" \"b\"", null)]
    [InlineData("\"a\"b\"", null)]
    [InlineData("\"a\"\"", null)]
    [InlineData("\"", null)]
    [InlineData("plain", null)]
    public void Unquoted_IsTheTextInOnePairOfQuotes_WithTwoQuotesAsOne(string text, string? expected)
    {
        Assert.Equal(expected, ShellSession.Unquoted(text));
    }

    [Theory]
    [InlineData("lines a.md 1 remove \"say \"\"hi", "lines a.md 1 remove ", "\"say \"\"hi")]
    [InlineData("lines a.md 1 remove \"\"\"\" x", "lines a.md 1 remove \"\"\"\" ", "x")]
    public void LastWord_GoesOnOverTwoQuotesInQuotes(string text, string before, string word)
    {
        Assert.Equal((before, word), ShellCompletion.LastWord(text));
    }

    [Theory]
    [InlineData("a draft, the draft", "draft", "a , the ")]
    [InlineData("\"quoted\" text", "\"", "quoted text")]
    [InlineData("nothing here", "x", "nothing here")]
    public void EditedLine_Remove_TakesTheTextOutWhereverItIs(string line, string text, string expected)
    {
        Assert.Equal(expected, ShellSession.EditedLine(line, "remove", text, false));
    }

    [Fact]
    public void Lines_ReplaceAndRemove_TakeAQuoteWrittenAsTwoInQuotes()
    {
        File.WriteAllText(In("work", "q.md"),
            " * \"lines er en meget powerfull command\"\n\"one\" two\n\"three\"\nsay hi\n");
        var (output, errors, _, _) = Run("lines q.md 1 replace \"\"\"\" \"\"\nlines q.md 2 remove \"\"\"\"\n" +
                                         "lines q.md 3 remove \"\nlines q.md 4 replace hi \"\"\"hi\"\"\"\n" +
                                         "lines q.md 4 end \"\"\"!\"\"\"\nlines q.md 1 remove x\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(" * lines er en meget powerfull command\none two\nthree\nsay \"hi\"\"!\"\n", Text("q.md"));
        Assert.Contains(Lang.F("Nothing changed: no line has {0} in it", "x"), output);
    }

    [Fact]
    public void Lines_Remove_WithBlanks_AndWithoutAText()
    {
        File.WriteAllText(In("work", "r.md"), "Write chapter 3 (draft)\nCall Anna (draft)\n");
        var (_, errors, _, _) = Run("lines r.md 1-2 remove \" (draft)\"\nlines r.md 1 remove\n");
        Assert.Contains(Lang.F("Give the text: lines todo.md 4 {0} Remember this:", "remove"), errors);
        Assert.Equal("Write chapter 3\nCall Anna\n", Text("r.md"));
        Assert.Equal("lines r.md 1 remove", Tab(Completion(), "lines r.md 1 rem"));
        Assert.Contains("lines [file|n] lines remove text", Run("help lines\n").Output);
    }

    [Fact]
    public void ReplaceAndWord_TakeAQuoteWrittenAsTwoInQuotes()
    {
        File.WriteAllText(In("work", "w.md"), "\"Hi\" she said\n");
        var (_, errors, _, _) = Run("replace w.md \"\"\"\" '\nword w.md 1 1 replace \"\"\"Hello\"\"\"\n");
        Assert.Equal(string.Empty, errors);
        // (word 1 is Hi: the ' made of the quotes stay around it)
        Assert.Equal("'\"Hello\"' she said\n", Text("w.md"));
    }

    [Fact]
    public void Line_WithAFileOrAWordOfLines_PointsToLines_AndDoesNothing()
    {
        File.WriteAllText(In("work", "t.md"), "one\ntwo\nthree\nfour text1\n");
        var hint = Lang.T("line only sets $line: to change lines, use lines (lines notes.md +4 replace old new)");
        var (output, errors, _, _) = Run("peek t.md 2\nline $file +4 replace \"text1\" \"text2\"\nline 2 end x\n" +
                                         "line t.md 4\nline 3 > other.md bottom\necho $line\n");
        // ("line t.md 4": a file and a line, as file takes them)
        Assert.Equal(3, errors.Split(hint).Length - 1);
        Assert.Contains(Lang.T("line sets only the line of $file: file notes.md 3 sets the file and the line"), errors);
        Assert.Equal("one\ntwo\nthree\nfour text1\n", Text("t.md"));
        Assert.False(File.Exists(In("work", "other.md")));
        Assert.EndsWith("\n1\n", output);
        // lines does it, and $line is the line changed
        (output, errors, _, _) = Run("lines t.md +4 replace \"text1\" \"text2\"\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\nthree\nfour text2\n", Text("t.md"));
        Assert.EndsWith("\n4\n", output);
    }

    // ---- 1.6.1: commands a letter or a word apart point to the one meant

    [Theory]
    [InlineData("replace three 3", true)]
    [InlineData("end (by Friday)", true)]
    [InlineData("  start - [ ] ", true)]
    [InlineData("End of chapter", false)]
    [InlineData("end", false)]
    [InlineData("the end of it", false)]
    [InlineData("sort -d", false)]
    public void LinesMeantByChange_IsAWordOfLinesWithATextAfterIt(string text, bool meant)
    {
        Assert.Equal(meant, ShellSession.LinesMeantByChange(text));
    }

    [Fact]
    public void Change_WithAWordOfLines_ChangesTheLine_AndTellsOfLines()
    {
        File.WriteAllText(In("work", "c.md"), "one\ntwo\nthree\n");
        var note = Lang.T("change puts the text in place of the whole line: lines changes a text in it (undo takes it back)");
        var (output, errors, _, _) = Run("change c.md 2 replace two 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(note, output);
        Assert.Equal("one\nreplace two 2\nthree\n", Text("c.md"));
        (output, _, _, _) = Run("change c.md 2 End of chapter\n");
        Assert.DoesNotContain(note, output);
    }

    [Fact]
    public void CommandsALetterApart_PointToTheOneMeant_AndDoNothing()
    {
        File.WriteAllText(In("work", "h.md"), "one two\nthree four\n");
        var (_, errors, _, _) = Run("words h.md 2 1 replace x\nword h.md 2\nreplace h.md 2 three 3\n" +
                                    "replace h.md 1-2,4 three 3\ntags draft\ntag h.md draft\n");
        Assert.Contains(Lang.T("To change words: word notes.md 12 9 replace wish (words only shows them)"), errors);
        Assert.Contains(Lang.T("To see the words of a line: words notes.md 12 (word changes them)"), errors);
        Assert.Equal(2, errors.Split(Lang.T("replace works on the whole file: lines notes.md 2-5 replace old new works on lines")).Length - 1);
        Assert.Contains(Lang.F("tag {0} lists the files with the tag (tags lists the tags)", "draft"), errors);
        Assert.Contains(Lang.F("To give a file a tag: tag add {0} {1}", "h.md", "draft"), errors);
        Assert.Equal("one two\nthree four\n", Text("h.md"));
        FileTags.Load();
        Assert.Empty(FileTags.Tagged());
        // The other wrong forms keep the messages they had
        (_, errors, _, _) = Run("words h.md\nword h.md 2 1\nreplace h.md x\ntags a b\n");
        Assert.Contains(Lang.T("Give a file and a line: words notes.md 12"), errors);
        Assert.Contains(Lang.T("Give a file, a line, the words and what to do: word notes.md 12 9 replace wish"), errors);
        Assert.Contains(Lang.T("Give the file, the text and what replaces it: replace notes.md draft final"), errors);
        Assert.Contains(Lang.T("tags lists the tags, tags -f the files with tags, and tags clear takes them all off"), errors);
        // A text that is a number is replaced as before (three words)
        (_, errors, _, _) = Run("replace h.md 2 x\n");
        Assert.Equal(string.Empty, errors);
    }

    // ---- 1.6.1: the commands typed kept in commandhistory.txt

    [Fact]
    public void ShellHistory_Newest_KeepsEachCommandOnce_WhereItWasLast_AndTheNewest()
    {
        Assert.Equal(new[] { "b", "a", "c" }, ShellHistory.Newest(["a", "b", "", "a", " c "], 5));
        Assert.Equal(new[] { "a", "c" }, ShellHistory.Newest(["a", "b", "a", "c"], 2));
        Assert.Empty(ShellHistory.Newest([], 3));
    }

    [Theory]
    [InlineData("50", 50)]
    [InlineData("0", 0)]
    [InlineData("200", 200)]
    [InlineData("201", 50)]
    [InlineData("-1", 50)]
    [InlineData("x", 50)]
    [InlineData("", 50)]
    public void ShellHistory_TheSettingIs0To200_Else50(string value, int expected)
    {
        Assert.Equal(expected, Shell.ParseHistoryCount(value));
    }

    [Fact]
    public void ShellHistory_CommandsTyped_AreKeptForTheNextShell_ButNotOnesWithABlankInFront()
    {
        CommandHistory.Clear();
        try
        {
            Run("pwd\n echo private\nls\n", terminal: true);
            Assert.Equal("pwd\nls\n", File.ReadAllText(ShellHistory.FilePath));
            Assert.DoesNotContain("echo private", CommandHistory.Of());
            // A new Beeline: the commands come from the file
            CommandHistory.Clear();
            ShellHistory.Reset();
            var (output, _, _, _) = Run("again\n", terminal: true);
            Assert.Contains("1  ls\n", output);
            Assert.Contains("2  pwd\n", output);
            // From a file or a pipe: neither read nor added to
            Run("version\n");
            Assert.Equal("pwd\nls\n", File.ReadAllText(ShellHistory.FilePath));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void ShellHistory_IsWrittenAgainWithTheNewest_WhenItHasTooMany()
    {
        CommandHistory.Clear();
        try
        {
            // Read with more than kept: the newest 50, each once
            File.WriteAllText(ShellHistory.FilePath,
                string.Concat(Enumerable.Range(1, 80).Select(i => "echo " + i + "\n")) + "echo 3\n");
            Run("pwd\n", terminal: true);
            var lines = File.ReadAllLines(ShellHistory.FilePath);
            Assert.Equal(Shell.DefaultHistoryCount + 1, lines.Length);
            Assert.Equal(new[] { "echo 80", "echo 3", "pwd" }, lines[^3..]);
            Assert.Equal(Shell.DefaultHistoryCount, CommandHistory.Of().Count);
            Assert.Equal("pwd", CommandHistory.Of()[0]);
            // Grown to twice as many lines as kept: written again with the newest
            Shell.HistoryCount = 3;
            Run("echo a\necho b\necho c\necho d\necho e\necho f\n", terminal: true);
            Assert.True(File.ReadAllLines(ShellHistory.FilePath).Length <= 5);
            Assert.Equal(new[] { "echo d", "echo e", "echo f" }, File.ReadAllLines(ShellHistory.FilePath)[^3..]);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void ShellHistory_Zero_KeepsNoFile_AndForgetDeletesIt_AndItIsProtected()
    {
        CommandHistory.Clear();
        try
        {
            Run("pwd\n", terminal: true);
            Assert.True(File.Exists(ShellHistory.FilePath));
            // A file of Beeline: not deleted from the shell
            var (_, errors, _, _) = Run("delete " + ShellHistory.FilePath + "\n", yes: true);
            Assert.Contains(DialogText.FileUsedByBeeline, errors);
            // forget deletes it
            var (output, _, _, _) = Run("forget\n", yes: true);
            Assert.Contains(Lang.T("Forgotten: the commands typed, $clip, $peek, recent peeks, $out, $calc, what & repeats, the last search and the undo steps"), output);
            Assert.False(File.Exists(ShellHistory.FilePath));
            // 0: the commands are kept while Beeline runs, not in the file
            Shell.HistoryCount = 0;
            (output, _, _, _) = Run("again\nls\nagain\n", terminal: true);
            Assert.Contains(Lang.T("No commands typed yet (they are kept while Beeline runs)"), output);
            Assert.Contains("1  ls\n", output);
            Assert.False(File.Exists(ShellHistory.FilePath));
            Shell.HistoryCount = Shell.DefaultHistoryCount;
            CommandHistory.Clear();
            (output, _, _, _) = Run("again\n", terminal: true);
            Assert.Contains(Lang.T("No commands typed yet"), output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // ---- 1.6.1: lines at a column, and the columns of words

    [Theory]
    [InlineData("Pencil v1", 1, 0)]
    [InlineData("Pencil v1", 8, 7)]
    [InlineData("Pencil v1", 10, 9)]
    [InlineData("Pencil v1", 11, null)]
    [InlineData("", 1, 0)]
    [InlineData("", 2, null)]
    [InlineData("a", 0, null)]
    // (a wide character is two columns: column 3 is after it, column 2 in the middle of it)
    [InlineData("a\u4e2db", 2, 1)]
    [InlineData("a\u4e2db", 3, null)]
    [InlineData("a\u4e2db", 4, 2)]
    public void IndexOfColumn_IsThePlaceOfAColumnAsTheEditorCountsThem(string line, int column, int? index)
    {
        Assert.Equal(index, LineWords.IndexOfColumn(line, column));
        if (index is { } at) Assert.Equal(column, LineWords.ColumnOf(line, at));
    }

    [Theory]
    [InlineData("Some text", "at", "new ", 1, "new Some text")]
    [InlineData("Some text", "at", ",", 5, "Some, text")]
    [InlineData("Some text", "at", "!", 10, "Some text!")]
    [InlineData("Some text", "at", "!", 11, "Some text")]
    public void EditedLine_At_PutsTheTextInBeforeTheColumn(string line, string kind, string text, int column,
        string expected)
    {
        Assert.Equal(expected, ShellSession.EditedLine(line, kind, text, true, column: column));
    }

    [Fact]
    public void LinesAt_PutsATextInAtAColumn_AsWordsShowsIt_InEveryLineOrNone()
    {
        File.WriteAllText(In("work", "a.md"), "Pencil v1 5 8 Shell\nPencil v2 6 9 Shell\nshort\n");
        var (output, errors, _, _) = Run("words a.md 1\nlines a.md 1-2 at 8 \"version \"\necho $line\n" +
                                         "lines a.md 1 at 1 \"# \"\nlines a.md +3 at 6 \"\"\"\"\n");
        Assert.Equal(string.Empty, errors);
        // words shows the column each word starts at
        Assert.Contains("#2:8 v1", output);
        Assert.Equal("# Pencil version v1 5 8 Shell\nPencil version v2 6 9 Shell\nshort\"\n", Text("a.md"));
        Assert.Contains("\n1\n", output);
        // A line without the column: none is changed
        (_, errors, _, _) = Run("lines a.md 1-3 at 9 x\nlines a.md 1 at 0 x\nlines a.md 1 at x y\nlines a.md 1 at 3\n");
        Assert.Contains(Lang.F("Line {0} has no column {1}: nothing changed", 3, 9), errors);
        Assert.Contains(Lang.F("Not a column: {0} (as 10, the column words shows)", "0"), errors);
        Assert.Contains(Lang.F("Not a column: {0} (as 10, the column words shows)", "x"), errors);
        Assert.Contains(Lang.T("Give the column and the text: lines notes.md 34 at 10 text"), errors);
        Assert.Equal("# Pencil version v1 5 8 Shell\nPencil version v2 6 9 Shell\nshort\"\n", Text("a.md"));
        Assert.Equal("lines a.md 1 at", Tab(Completion(), "lines a.md 1 a"));
        Assert.Contains("lines [file|n] lines at column text", Run("help lines\n").Output);
    }

    [Fact]
    public void Word_TakesTheNumbersWithTheColumns_AsWordsShowsThem()
    {
        Assert.True(ShellSession.WordNumbers("#2:8", out var two, out _, out var columns) && two == 2);
        Assert.Equal(new[] { (2, 8) }, columns);
        Assert.True(ShellSession.WordNumbers("#5:20-#7:31", out var five, out var seven, out columns) && (five, seven) == (5, 7));
        Assert.Equal(new[] { (5, 20), (7, 31) }, columns);
        File.WriteAllText(In("work", "v.md"), "Pencil v1 5 8 Shell\n");
        var (_, errors, _, _) = Run("word v.md 1 #2:8 replace v2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Pencil v2 5 8 Shell\n", Text("v.md"));
    }

    // ---- 1.6.1: clip words

    [Fact]
    public void ClipWords_CopiesWordsAsTheyAreInTheLine_AndChangesNothing()
    {
        File.WriteAllText(In("work", "c.md"), "# Notes\n" + WordLine + "\n");
        File.WriteAllText(In("work", "other.md"), "one\n");
        var (output, errors, _, session) = Run("peek other.md\nclip words c.md 2 6-9\necho $clip\nclip words c.md 2 #9:32\n" +
                                               "echo $clip\nclip words -p c.md 2 6\necho $clip\necho $file\n");
        Assert.Equal(string.Empty, errors);
        // From the start of the first word to the end of the last, what is between them too
        Assert.Contains("\ntext, that I want\n", output);
        Assert.Contains("\nwant\n", output);
        // -p: a word is all between blanks, the comma too
        Assert.Contains("\ntext,\n", output);
        Assert.Contains(Lang.F("Words {0}-{1} of line {2} of {3}", 6, 9, 2, In("work", "c.md")), output);
        // The file is only read: $file is still the file peeked
        Assert.EndsWith(In("work", "other.md") + "\n", output);
        Assert.Equal(In("work", "other.md"), session.WorkedFile);
        // Put in elsewhere, at a column and after a word
        (_, errors, _, _) = Run("clip words c.md 2 14-15\nlines other.md 1 at 4 \" $clip\"\nword other.md 1 1 before $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("few commands one few commands\n", Text("other.md"));
    }

    [Fact]
    public void ClipWords_WithAt_TakesTheFileAndTheLineWorkedOn_AndTellsWhatItCannotDo()
    {
        File.WriteAllText(In("work", "c.md"), "# Notes\n" + WordLine + "\n\n");
        var (output, errors, _, _) = Run("words c.md 2\nclip words @ 1-2\necho $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("\nThis is\n", output);
        (_, errors, _, _) = Run("clip words c.md 2\nclip words c.md 2 x\nclip words c.md 2 99\nclip words c.md 3 1\n" +
                                "clip words c.md 9 1\nclip words -q c.md 2 1\n");
        Assert.Contains(Lang.T("Give a file, a line and the words: clip words notes.md 12 6-9"), errors);
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "x"), errors);
        Assert.Contains(Lang.F("Line {0} has {1} words: {2} is not one", 2, 15, 99), errors);
        Assert.Contains(Lang.F("Line {0} has no words", 3), errors);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "c.md"), 3), errors);
        Assert.Contains(Lang.F("Not taken: {0} (-p: words between blanks, with punctuation)", "-q"), errors);
        Assert.Equal("clip words", Tab(Completion(), "clip wo"));
        Assert.Contains("clip words [-p] [file|n] line n|n-m", Run("help clip\n").Output);
    }

    // ---- 1.6.1: word ... move

    [Theory]
    [InlineData("This is a line of text, that I want to change", 9, 9, true, 6, false,
        "This is a line of want text, that I to change")]
    [InlineData("This is a line of text, that I want to change", 6, 7, false, 11, false,
        "This is a line of I want to change text, that")]
    [InlineData("Keep **bold** words here", 2, 2, false, 4, false, "Keep words here **bold**")]
    [InlineData("one two three", 3, 3, true, 1, false, "three one two")]
    [InlineData("one two three", 1, 1, false, 3, false, "two three one")]
    [InlineData("a text, here", 2, 2, true, 1, true, "text, a here")]
    [InlineData("one two three", 2, 3, true, 2, false, null)]
    public void LineWords_Moved_PutsTheWordsBeforeOrAfterAWord_NumberedAsBefore(string line, int first, int last,
        bool before, int target, bool blanks, string? expected)
    {
        Assert.Equal(expected, LineWords.Moved(line, first, last, before, target, blanks));
    }

    [Fact]
    public void WordMove_MovesWordsInTheLine_ByTheNumbersShown_AndUndoTakesItBack()
    {
        File.WriteAllText(In("work", "m.md"), "# Notes\n" + WordLine + "\n");
        var (output, errors, _, _) = Run("words m.md 2\nword @ 9 move before #6:19\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThis is a line of want text, that I to change, with a few commands...\n", Text("m.md"));
        // The line shown with the words numbered again
        Assert.Contains("#6:19 want  #7:24 text", output);
        File.WriteAllText(In("work", "m.md"), "# Notes\n" + WordLine + "\n");
        (_, errors, _, _) = Run("word m.md 2 6-7 move after 11\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThis is a line of I want to change text, that, with a few commands...\n", Text("m.md"));
        // undo in the same shell
        (_, errors, _, _) = Run("word m.md 2 1 move after 2\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThis is a line of I want to change text, that, with a few commands...\n", Text("m.md"));
    }

    [Fact]
    public void WordMove_TellsWhatItCannotDo_AndChangesNothing()
    {
        File.WriteAllText(In("work", "m.md"), "one two three\n");
        var (output, errors, _, _) = Run("word m.md 1 2-3 move before 2\nword m.md 1 2 move before 9\n" +
                                         "word m.md 1 2 move\nword m.md 1 2 move under 1\nword m.md 1 2 move before x\n" +
                                         "word m.md 1 2 move after 1 2\nword m.md 1 2 move after 1\n");
        Assert.Contains(Lang.F("Word {0} is one of the words moved: give a word outside them", 2), errors);
        Assert.Contains(Lang.F("Line {0} has {1} words: {2} is not one", 1, 3, 9), errors);
        Assert.Equal(4, errors.Split(Lang.T("Give where to: word notes.md 12 9 move before 6 (or after 6)")).Length - 1);
        // Where they are already: nothing changed
        Assert.Contains(Lang.T("Nothing changed: the words are so already"), output);
        Assert.Equal("one two three\n", Text("m.md"));
        Assert.Equal("word m.md 1 2 move", Tab(Completion(), "word m.md 1 2 mo"));
        Assert.Equal("word m.md 1 2 move before", Tab(Completion(), "word m.md 1 2 move be"));
        Assert.Contains("word ... move before|after n", Run("help word\n").Output);
    }

    // ---- 1.6.1: saved peeks, and the last peek kept for the next shell

    private void FortyLines() =>
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 40).Select(i => "line " + i + "\n")));

    [Fact]
    public void PeekMarks_Parse_ReadsTheWindows_AndLeavesOutLinesItCannotRead()
    {
        var path = In("work", "long.md");
        PeekMarks.Parse("\t10\t5\t" + path + "\nintro\t1\t15\t" + path + "\n*\t20\t3\t" + path + "\nbad\tx\t5\t" + path +
                        "\n2nd\t1\t1\t" + path + "\nrel\t1\t1\tnotes.md\n");
        Assert.Equal(["", "intro"], PeekMarks.Saved.Select(entry => entry.Name));
        Assert.Equal(new PeekMarks.Window(path, 10, 5), PeekMarks.Saved[0].Window);
        Assert.Equal(new PeekMarks.Window(path, 20, 3), PeekMarks.Last);
        Assert.True(PeekMarks.IsName("intro-2"));
        Assert.False(PeekMarks.IsName("2nd"));
        Assert.False(PeekMarks.IsName("a b"));
    }

    [Fact]
    public void PeekSaveAndBack_KeepAWindow_AndShowItAgainAsTheFileIsNow()
    {
        FortyLines();
        var (output, errors, _, _) = Run("peek long.md +10 5\npeek save\npeek long.md +30 3\npeek save end\n" +
                                         "peek long.md bottom\npeek back\n+\npeek back end\npeek back 1\npeek saved\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Saved: lines {0} of {1} (peek back)", "10-14", In("work", "long.md")), output);
        Assert.Contains(Lang.F("Saved as {0}: lines {1} of {2} (peek back {0})", "end", "30-32", In("work", "long.md")), output);
        // peek back: the window kept; it is the last peek then, so + goes on from it
        Assert.Contains("  15  line 15\n", output);
        Assert.Contains("  32  line 32\n", output);
        // peek saved: numbered, the name ("-" without one), the lines and the file
        Assert.Contains("1  -    10-14  " + In("work", "long.md"), output);
        Assert.Contains("2  end  30-32  " + In("work", "long.md"), output);
        Assert.Equal("\t10\t5\t" + In("work", "long.md") + "\nend\t30\t3\t" + In("work", "long.md") + "\n",
            File.ReadAllText(PeekMarks.FilePath));
        // Saved again by the same name: in its place
        (_, errors, _, _) = Run("peek long.md +2 2\npeek save END\npeek save -d\npeek saved\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("end\t2\t2\t" + In("work", "long.md") + "\n", File.ReadAllText(PeekMarks.FilePath));
    }

    [Fact]
    public void PsAndPb_AreShortForPeekSaveAndPeekBack()
    {
        FortyLines();
        // "ps storm", "ps", "pb storm", "pb", "pb 1", "ps -d storm": as peek save and peek back
        var (output, errors, _, _) = Run("peek long.md +10 2\nps storm\npeek long.md +30 2\nps\npeek long.md 1\n" +
                                         "pb storm\npb\npb 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Saved as {0}: lines {1} of {2} (peek back {0})", "storm", "10-11", In("work", "long.md")), output);
        Assert.Contains(Lang.F("Saved: lines {0} of {1} (peek back)", "30-31", In("work", "long.md")), output);
        // (the peek, pb storm, and pb 1: row 1 of peek saved is storm)
        Assert.Equal(3, output.Split("  10  line 10\n").Length - 1);
        Assert.Contains("  30  line 30\n", output);
        (_, errors, _, _) = Run("ps -d storm\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("\t30\t2\t" + In("work", "long.md") + "\n", File.ReadAllText(PeekMarks.FilePath));
        // Tab: the names of the windows saved after pb, and -d after ps
        Run("peek long.md +5 1\nps intro\n");
        Assert.Equal("pb intro", Tab(Completion(), "pb in"));
        Assert.Equal("ps -d", Tab(Completion(), "ps -"));
    }

    [Fact]
    public void PeekSaveAndBack_TellWhatTheyCannotDo()
    {
        FortyLines();
        var (output, errors, _, _) = Run("peek saved\npeek back\npeek save\npeek long.md 3\npeek save 2x\npeek save a b\n" +
                                         "peek back none\npeek back 9\npeek save -d none\npeek saved x\n");
        Assert.Contains(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"), output);
        Assert.Contains(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"), errors);
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.Contains(Lang.F("Not a name for a saved peek: {0} (a letter first, then letters, digits, - and _)", "2x"), errors);
        Assert.Contains(Lang.T("Give one name, or none: peek save, peek save intro, peek save -d intro"), errors);
        Assert.Contains(Lang.F("No saved peek named {0} (peek saved lists them)", "none"), errors);
        Assert.Contains(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"), errors);
        Assert.Contains(Lang.T("After peek saved: filter text, -t text, or both"), errors);
        // A file gone since: told
        Run("peek long.md 3\npeek save gone\n");
        File.Delete(In("work", "long.md"));
        (output, errors, _, _) = Run("peek back gone\npeek saved\n");
        Assert.Contains(Lang.F("Not found: {0}", In("work", "long.md")), errors);
        Assert.Contains(Lang.T("(missing)"), output);
        Assert.Equal("peek saved", Tab(Completion(), "peek saved"));
        Assert.Equal("peek back gone", Tab(Completion(), "peek back g"));
        Assert.Contains("peek save [name]", Run("help peek\n").Output);
    }

    [Fact]
    public void PeekMarks_FollowAFileRenamedOrMoved_AndPeeksTxtIsProtected()
    {
        FortyLines();
        Run("peek long.md 3\npeek save intro\nrename long.md longer.md\nmove longer.md notes\n");
        Assert.Equal(In("work", "notes", "longer.md"), PeekMarks.Get("intro")!.Path);
        var (_, errors, _, _) = Run("delete " + PeekMarks.FilePath + "\n", yes: true);
        Assert.Contains(DialogText.FileUsedByBeeline, errors);
    }

    [Fact]
    public void TheLastPeek_IsKeptForTheNextShell_TypedInAtATerminal()
    {
        FortyLines();
        Run("peek long.md +20 4\n", terminal: true);
        Assert.Equal(new PeekMarks.Window(In("work", "long.md"), 20, 4), PeekMarks.Last);
        // The next shell goes on from it
        var (output, _, _, _) = Run(".\n+\n", terminal: true);
        Assert.Contains("  20  line 20\n", output);
        Assert.Contains("  24  line 24\n", output);
        // From a file or a pipe: neither taken nor kept
        Run("peek long.md +5 2\n.\n");
        Assert.Equal(new PeekMarks.Window(In("work", "long.md"), 21, 4), PeekMarks.Last);
        // forget: no last peek for the next shell
        Run("forget\n" + DialogText.ChoiceYes + "\n", terminal: true);
        Assert.Null(PeekMarks.Last);
    }

    [Fact]
    public void PeekSaved_FilterAndT_SearchTheNamesPathsAndLines_AndKeepTheNumbers()
    {
        File.WriteAllText(In("work", "ch1.md"), "The storm\nat sea\nthe harbour lights\nfar away\n");
        File.WriteAllText(In("work", "notes.md"), "harbour master\nlist\n");
        var (_, errors, _, _) = Run("peek ch1.md 1-2\npeek save storm\npeek ch1.md 3-4\npeek save lights\n" +
                                    "peek notes.md 2-2\npeek save list\n");
        Assert.Equal(string.Empty, errors);
        var (output, _, _, _) = Run("peek saved filter ch1.md\n");
        Assert.Contains("1  storm   1-2  " + In("work", "ch1.md"), output);
        Assert.Contains("2  lights  3-4  " + In("work", "ch1.md"), output);
        Assert.DoesNotContain("notes.md", output);
        // A pattern fits the name or the name of the file
        (output, _, _, _) = Run("peek saved filter li*\n");
        Assert.Contains("2  lights", output);
        Assert.Contains("3  list", output);
        Assert.DoesNotContain("storm", output);
        Assert.Contains("peek saved filter|-t text", Run("help peek\n").Output);
        // -t: only the lines of the window (notes.md has "harbour" in line 1, outside its window)
        (output, _, _, _) = Run("peek saved -t harbour\n");
        Assert.Contains("2  lights  ch1.md:3  the harbour lights", output);
        Assert.DoesNotContain("list", output);
        // Both, and nothing found
        (output, _, _, _) = Run("peek saved filter notes -t harbour\npeek saved filter none\npeek saved -t none\n");
        Assert.Contains(Lang.F("No saved peeks with {0} in the name or path and {1} in the lines", "notes", "harbour"), output);
        Assert.Contains(Lang.F("No saved peeks with {0} in the name or path", "none"), output);
        Assert.Contains(Lang.F("No saved peeks with {0} in the lines", "none"), output);
        var (_, wrong, _, _) = Run("peek saved filter\npeek saved -t\npeek saved x\n");
        Assert.Equal(2, wrong.Split(Lang.T("Give a text: peek saved filter storm, peek saved -t harbour")).Length - 1);
        Assert.Contains(Lang.T("After peek saved: filter text, -t text, or both"), wrong);
        Assert.Equal("peek saved filter", Tab(Completion(), "peek saved fi"));
    }

    // ---- 1.6.1: the findings of the review before the release

    [Theory]
    [InlineData("+9")]
    [InlineData("9:")]
    [InlineData("9:x")]
    [InlineData("#9:32:1")]
    [InlineData("5-+7")]
    [InlineData("#:5")]
    [InlineData("0")]
    [InlineData("7-5")]
    [InlineData("1-2-3")]
    [InlineData(" 9")]
    public void WordNumbers_TakeOnlyTheFormsWordsShows(string typed)
    {
        Assert.False(ShellSession.WordNumbers(typed, out _, out _, out _));
    }

    [Theory]
    [InlineData("**bold** x", 2, 2, true, 1, false, "x **bold**")]
    [InlineData("x (see)", 1, 1, false, 2, false, "(see) x")]
    [InlineData("(see chapter) end", 3, 3, true, 1, false, "end (see chapter)")]
    [InlineData("a, **b** c", 1, 1, false, 2, false, ", **b** a c")]
    public void LineWords_Moved_PutsTheWordsOutsideTheMarksOfTheTarget(string line, int first, int last, bool before,
        int target, bool blanks, string expected)
    {
        Assert.Equal(expected, LineWords.Moved(line, first, last, before, target, blanks));
    }

    [Fact]
    public void WordMove_TheTargetIsCheckedAgainstTheNumbersWordsShowed()
    {
        File.WriteAllText(In("work", "m.md"), "x a/b y\n");
        var (_, errors, _, _) = Run("words -p m.md 1\nword m.md 1 1 move after 2\n");
        Assert.Contains(Lang.F("words -p numbered line {0}, and without -p the numbers differ: give -p to word too", 1), errors);
        Assert.Equal("x a/b y\n", Text("m.md"));
        // clip words checks them the same way
        (_, errors, _, _) = Run("words -p m.md 1\nclip words m.md 1 2\n");
        Assert.Contains(Lang.F("words -p numbered line {0}, and without -p the numbers differ: give -p to word too", 1), errors);
    }

    [Fact]
    public void WordNumbers_WithAColumn_AreCheckedAgainstTheLineAsItIsNow()
    {
        File.WriteAllText(In("work", "c.md"), "one two three\n");
        var (_, errors, _, _) = Run("word c.md 1 #2:9 upper\nclip words c.md 1 #3:5\nword c.md 1 +2 upper\n" +
                                    "word c.md 1 1 move after #3:3\n");
        Assert.Contains(Lang.F("Word {0} starts at column {1} now, not {2}: words shows the line as it is", 2, 5, 9), errors);
        Assert.Contains(Lang.F("Word {0} starts at column {1} now, not {2}: words shows the line as it is", 3, 9, 5), errors);
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "+2"), errors);
        Assert.Contains(Lang.F("Word {0} starts at column {1} now, not {2}: words shows the line as it is", 3, 9, 3), errors);
        Assert.Equal("one two three\n", Text("c.md"));
    }

    [Fact]
    public void ClipWords_ReadsAFileThatWordCannotChange()
    {
        // (not UTF-8: word refuses it, clip words only reads it)
        File.WriteAllBytes(In("work", "l.md"), [0x63, 0x61, 0x66, 0xE9, 0x20, 0x6E, 0x6F, 0x69, 0x72, 0x0A]);
        var (output, errors, _, _) = Run("clip words l.md 1 2\necho $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("\nnoir\n", output);
    }

    [Fact]
    public void TheLastPeek_FollowsARename_AndIsKeptOnlyWhenTheShellChangedIt()
    {
        File.WriteAllText(In("work", "p.md"), "a\nb\nc\n");
        // The shell that runs follows a rename through the hook every rename and move calls (FileRules.PathMoved)
        var (output, errors, _, _) = Run("peek p.md 2\nrename p.md q.md\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal(2, output.Split("   1  a\n").Length - 1);
        Assert.Equal(new PeekMarks.Window(In("work", "q.md"), 1, 2), PeekMarks.Last);
        // Without a shell that runs, the hook does nothing
        ShellSession.LastPeekFollows(In("work", "q.md"), In("work", "r.md"));
        // A shell that did not change the last peek leaves the window in peeks.txt, also when its file is not there
        File.Move(In("work", "q.md"), In("work", "r.md"));
        Run("pwd\n", terminal: true);
        Assert.Equal(new PeekMarks.Window(In("work", "q.md"), 1, 2), PeekMarks.Last);
    }

    [Fact]
    public void Forget_ClearsTheLastPeekInPeeksTxt_AtOnce()
    {
        File.WriteAllText(In("work", "p.md"), "a\nb\n");
        Run("peek p.md 1\n", terminal: true);
        Assert.NotNull(PeekMarks.Last);
        // (peeks.txt read in the same shell, right after forget: a terminal closed then does not leave the shell)
        var (_, errors, _, _) = Run("forget\n" + DialogText.ChoiceYes + "\nclip text " + PeekMarks.FilePath + "\n", terminal: true);
        Assert.Contains(Lang.T("Nothing to copy: it is empty"), errors);
        PeekMarks.Load();
        Assert.Null(PeekMarks.Last);
    }

    [Fact]
    public void PeekMarks_NumbersPastIntAreLeftOut_AndNamesAreOneInAnyLetterCase()
    {
        var path = In("work", "long.md");
        PeekMarks.Parse("big\t2000000000\t500000000\t" + path + "\nStorm\t1\t2\t" + path + "\n");
        Assert.Equal(["storm"], PeekMarks.Saved.Select(entry => entry.Name));
        File.WriteAllText(path, "one\ntwo\n");
        var (output, errors, _, _) = Run("peek long.md 1\npeek save STORM\npeek saved\npeek back sToRm\n" +
                                         "peek back 99999999999\npeek save -d Storm\n");
        Assert.Contains("1  storm", output);
        Assert.Contains(Lang.F("No saved peek {0}: {1} are saved (peek saved lists them)", "99999999999", 1), errors);
        Assert.Contains(Lang.F("Saved peek {0} deleted", "storm"), output);
    }

    [Fact]
    public void PeekSaved_T_SearchesTheLinesPeekBackShows_InAFileThatGotShorter()
    {
        File.WriteAllText(In("work", "s.md"), string.Concat(Enumerable.Range(1, 10).Select(i => "line " + i + "\n")));
        Run("peek s.md +8 3\npeek save end\n");
        File.WriteAllText(In("work", "s.md"), "one\nstorm here\nthree\n");
        // (a filter that is in no temporary path: on macOS the path of the tests has "x" in it, /var/folders/xx/...)
        var (output, _, _, _) = Run("peek saved -t storm\npeek saved filter qqz -t storm\npeek saved filter \"e\"\"\"\n");
        Assert.Contains("1  end  s.md:2  storm here", output);
        Assert.Contains(Lang.F("No saved peeks with {0} in the name or path and {1} in the lines", "qqz", "storm"), output);
        // A filter in quotes, with "" a quote
        Assert.Contains(Lang.F("No saved peeks with {0} in the name or path", "e\""), output);
        Assert.Equal("peek save -d end", Tab(Completion(), "peek save -d e"));
        Assert.Equal("peek saved filter x -t", Tab(Completion(), "peek saved filter x -"));
    }

    [UnixFact]
    public void PeekSave_APathWithATab_IsTold_OnLinuxAndMacOs()
    {
        File.WriteAllText(In("work", "a\tb.md"), "x\n");
        var (_, errors, _, _) = Run("find a*\npeek 1\npeek save\n");
        Assert.Contains(Lang.F("A path with a tab or a line break cannot be saved: {0}", In("work", "a\tb.md")), errors);
    }

    [Fact]
    public void ShellHistory_SetTo0_DeletesTheFile_AndAFailedReadIsTriedAgain()
    {
        CommandHistory.Clear();
        try
        {
            FileIo.SaveSettings();
            Run("pwd\nls\n", terminal: true);
            Assert.True(File.Exists(ShellHistory.FilePath));
            Run("set commandhistory 0\npwd\n", terminal: true);
            Assert.False(File.Exists(ShellHistory.FilePath));
            // A file with CRLF line endings, as written on Windows, read on another system
            Shell.HistoryCount = Shell.DefaultHistoryCount;
            CommandHistory.Clear();
            ShellHistory.Reset();
            File.WriteAllText(ShellHistory.FilePath, "pwd\r\nls\r\n");
            var (output, _, _, _) = Run("again\n", terminal: true);
            Assert.Contains("1  ls\n", output);
            // A lower setting: no more commands than it keeps, also before the next one
            Shell.HistoryCount = 1;
            Assert.Single(CommandHistory.Of());
            Shell.HistoryCount = Shell.DefaultHistoryCount;
            // forget empties the list, and the next file is written again when it grows
            CommandHistory.Clear();
            Run("forget\n" + DialogText.ChoiceYes + "\npwd\n", terminal: true);
            Assert.Equal("pwd\n", File.ReadAllText(ShellHistory.FilePath));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void ShellHistory_KeepsALineAsTyped_NotAsItRan()
    {
        CommandHistory.Clear();
        try
        {
            Run("reg w pwd\n$w\npwd\n!!\n", terminal: true);
            var lines = File.ReadAllLines(ShellHistory.FilePath);
            Assert.Contains("$w", lines);
            Assert.DoesNotContain("!!", lines);
            // A line typed with a blank in front does not move the numbers of again
            var (output, _, _, _) = Run(" echo secret\nagain\n", terminal: true);
            Assert.Contains("1  pwd\n", output);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Theory]
    [InlineData("at last, peace", false)]
    [InlineData("at 10 text", true)]
    [InlineData("replace the old window", false)]
    [InlineData("replace old new", true)]
    [InlineData("end of part one", true)]
    public void LinesMeantByChange_TakesAtAndReplaceInTheFormLinesTakes(string text, bool meant)
    {
        Assert.Equal(meant, ShellSession.LinesMeantByChange(text));
    }

    [Fact]
    public void Line_WithAFileAndALine_PointsToFile()
    {
        File.WriteAllText(In("work", "f.md"), "a\nb\nc\n");
        var (_, errors, _, _) = Run("line f.md 3\nline f.md bottom\n");
        Assert.Equal(2, errors.Split(Lang.T("line sets only the line of $file: file notes.md 3 sets the file and the line")).Length - 1);
    }

    [Fact]
    public void LinesAt_LeavesBlankLinesAsTheyAre_AndTellsAShortLineInTheMiddle()
    {
        File.WriteAllText(In("work", "b.md"), "first line\n\nthird line\n");
        var (_, errors, _, _) = Run("lines b.md 1-3 at 7 \"big \"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("first big line\n\nthird big line\n", Text("b.md"));
        File.WriteAllText(In("work", "b.md"), "first line\nab\nthird line\n");
        (_, errors, _, _) = Run("lines b.md 1-3 at 7 x\n");
        Assert.Contains(Lang.F("Line {0} has no column {1}: nothing changed", 2, 7), errors);
        Assert.Equal("first line\nab\nthird line\n", Text("b.md"));
    }

    [Theory]
    [InlineData("a\u200Bb", 2, 2)]
    [InlineData("\ud83d\ude00x", 3, 2)]
    [InlineData("e\u0301x", 2, 2)]
    [InlineData("a\tb", 3, 2)]
    public void IndexOfColumn_GoesPastCharactersOfNoWidth_AsTheEditorShowsThem(string line, int column, int index)
    {
        Assert.Equal(index, LineWords.IndexOfColumn(line, column));
    }

    [Fact]
    public void Quoted_DoublesTheQuotes_AndWordsTakeThemBack()
    {
        Assert.Equal("\"say \"\"hi\"\".md\"", ShellSession.Quoted("say \"hi\".md"));
        Assert.Equal(new[] { "say \"hi\".md" }, ShellSession.Words(ShellSession.Quoted("say \"hi\".md")));
        Assert.Equal(("remove ", "\"\""), ShellCompletion.LastWord("remove \"\""));
        // A register with quotes in its value, put in a text in quotes
        File.WriteAllText(In("work", "q.md"), "line\n");
        var (_, errors, _, _) = Run("reg q a\"\"b\nlines q.md 1 end \"$q\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("linea\"b\n", Text("q.md"));
    }

    [Fact]
    public void Filters_AndThePeekSearch_TakeAQuoteWrittenAsTwo()
    {
        File.WriteAllText(In("work", "q.md"), "one\nsay \"hi\"\n");
        var (output, errors, _, _) = Run("peek q.md \"/say \"\"hi\"\"\"\nagain filter \"\"\"\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("2  say \"hi\"", output);
        Assert.Contains("(match 1 of 1", output);
    }

    // ---- 1.6.2: input, lines typed into a file

    [Fact]
    public void Input_PutsTheLinesInAfterLine_AsTyped_UntilALineWithADot()
    {
        File.WriteAllText(In("work", "in.md"), "one\ntwo\nthree\n");
        var (output, errors, _, session) = Run("peek in.md 1\ninput\nThe ferry was late.\n\n  Indented $5 \"quoted\"\n.\n" +
                                               "echo $line\ninput in.md bottom\nlast\n .\n. \n");
        Assert.Equal(string.Empty, errors);
        // After line 1, each line after the one before; as typed: blanks, $5 and quotes kept, a blank line too, and
        // " ." (only a line that starts with the "." ends input)
        Assert.Equal("one\nThe ferry was late.\n\n  Indented $5 \"quoted\"\ntwo\nthree\nlast\n .\n", Text("in.md"));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "in.md"), 2, 4), output);
        Assert.Contains("\n4\n", output);
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "in.md"), 7, 8), output);
        // The file is the last list at the first line put in, and $line the last
        Assert.Equal(7, session.LastList.Single().At?.Line);
    }

    [Fact]
    public void Input_IsOneStepOfUndo_AndTellsWhatItCannotDo()
    {
        File.WriteAllText(In("work", "in.md"), "one\ntwo\n");
        var (output, errors, _, _) = Run("input in.md top\na\nb\nc\n.\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Undone: {0}", "input in.md top"), output);
        Assert.Equal("one\ntwo\n", Text("in.md"));
        (output, errors, _, _) = Run("input\n.\ninput in.md middle\n.\ninput in.md +2\n.\n");
        Assert.Contains(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"), errors);
        Assert.Equal(1, errors.Split(Lang.T("Give a file and where, or nothing: input, input notes.md, input notes.md +12")).Length - 1);
        Assert.Contains(Lang.T("Nothing put in"), output);
        // The end of the input ends it too, with the lines kept
        Run("input in.md bottom\nend\n");
        Assert.Equal("one\ntwo\nend\n", Text("in.md"));
        // A new file: at the top
        (_, errors, _, _) = Run("new fresh\ninput\nFirst line\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("First line\n", File.ReadAllText(In("work", "fresh.md")).Replace("\r\n", "\n"));
        Assert.Equal("input in.md top", Tab(Completion(), "input in.md t"));
        Assert.Contains("input [+line|top|bottom [text]]", Run("help input\n").Output);
    }

    [Fact]
    public void Input_ShowsTheFileAndTheLine_AndKeepsTheLinesOutOfTheCommandsTyped()
    {
        CommandHistory.Clear();
        try
        {
            File.WriteAllText(In("work", "in.md"), "one\ntwo\n");
            var (output, _, _, _) = Run("peek in.md 1\ninput\nsecret text\nmore\n.\n", terminal: true);
            Assert.Contains("$file:2> ", output);
            Assert.Contains("$file:3> ", output);
            Assert.Contains("$file:4> ", output);
            Assert.Contains("input", CommandHistory.Of());
            Assert.DoesNotContain(CommandHistory.Of(), command => command.Contains("secret"));
            Assert.DoesNotContain("secret", File.ReadAllText(ShellHistory.FilePath));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Input_WithATextAfterThePlace_PutsItInAsTheFirstLine_ThenTheLinesAfterIt()
    {
        File.WriteAllText(In("work", "in.md"), "one\ntwo\nthree\n");

        // (a, after a place in $file: the text, then the lines after it up to the "."; i @: before $line, the last line
        // put in; the blanks in the text kept)
        var (_, errors, _, _) = Run("peek in.md 1\na +2 Some  text\nmore\n.\ni @ Before\n.\ninput in.md bottom Last\n.\n");

        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nSome  text\nBefore\nmore\ntwo\nthree\nLast\n", Text("in.md"));
    }

    [Fact]
    public void Input_WithATextAfterThePlace_InARun_TakesTheTextFirst_AndTheLinesAfterIt()
    {
        File.WriteAllText(In("work", "in.md"), "one\n");
        File.WriteAllText(In("work", "script.txt"), "input in.md bottom Two\nThree\n.\necho done\n");

        var (output, errors, _, _) = Run("run script.txt\n");

        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nTwo\nThree\n", Text("in.md"));
        Assert.Contains("\ndone\n", output);
    }

    [Fact]
    public void Input_WithATextAfterThePlace_AtTheLineEditor_PutsItAtThePrompt_ToEditFirst()
    {
        // Enter keeps the text as it is, and what is typed goes after it (the first Enter runs the command)
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        Assert.Equal("one\nDraft\ntwo\n", Text(AtLineEditor("input n.md +2 Draft<CR><CR>.<CR>exit<CR>")));
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Equal("one\nDraft two\nthree\n", Text(AtLineEditor("a n.md bottom Draft<CR> two<CR>three<CR>.<CR>exit<CR>")));
        // Ctrl+C clears it: the prompt is empty, and the line typed there is put in
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Equal("one\nNew\n", Text(AtLineEditor("input n.md bottom Draft<CR><C-c>New<CR>.<CR>exit<CR>")));
    }

    [Fact]
    public void Input_WithEditOption_TakesNoText()
    {
        File.WriteAllText(In("work", "in.md"), "one\n");

        var (_, errors, _, _) = Run("input -e in.md +1 text\n", terminal: true);

        Assert.Contains(Lang.T("input -e takes a line: input -e, input -e +12, input -e notes.md, input -e notes.md +12"), errors);
        Assert.Equal("one\n", Text("in.md"));
    }

    [Fact]
    public void Input_InARun_TakesTheLinesAfterIt_UpToTheDot()
    {
        File.WriteAllText(In("work", "in.md"), "one\n");
        File.WriteAllText(In("work", "script.txt"), "input in.md bottom\nTwo\n  Three\n.\necho done\n");
        var (output, errors, _, _) = Run("run script.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nTwo\n  Three\n", Text("in.md"));
        Assert.Contains("\ndone\n", output);
        // (the lines of the text are not run as commands)
        Assert.DoesNotContain(Lang.F("Unknown command: {0} (help lists the commands)", "two"), output);
    }

    [Fact]
    public void LineReader_ForText_KeepsATab_HasNoUp_AndTellsCtrlCFromABlankLine()
    {
        CommandHistory.Clear();
        try
        {
            CommandHistory.Add("peek notes.md");
            // (Up brings back no command; Tab puts in a tab, not a completion: input makes it blanks)
            var queue = new Queue<ConsoleKeyInfo>(LineKeys("<Up>ab<Tab><CR>"));
            var reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text + "XX");
            Assert.Equal("ab\t", reader.Read("> ", true));
            Assert.False(reader.Dropped);
            queue = new Queue<ConsoleKeyInfo>(LineKeys("abc<C-c>"));
            reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text);
            Assert.Equal(string.Empty, reader.Read("> ", true));
            Assert.True(reader.Dropped);
            queue = new Queue<ConsoleKeyInfo>(LineKeys("<CR>"));
            reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text);
            Assert.Equal(string.Empty, reader.Read("> ", true));
            Assert.False(reader.Dropped);
            // A command: Tab and Up as before
            Assert.Equal("peek notes.md", ReadLine("<Up><CR>").Line);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void Input_MakesTheFileGivenFileDollar_FromTheStart()
    {
        File.WriteAllText(In("work", "a.md"), "a\n");
        File.WriteAllText(In("work", "b.md"), "b\n");
        // (the prompt names $file: a file given is $file at once, also when nothing is typed in)
        var (output, _, _, _) = Run("peek a.md 1\ninput b.md bottom\n.\necho $file $line\n");
        Assert.Contains(In("work", "b.md") + " 1\n", output);
    }

    // ---- 1.6.2: lines dup, and a copy within the same file

    [Fact]
    public void LinesDup_CopiesTheLinesRightBelowThem_AsManyTimesAsAsked()
    {
        File.WriteAllText(In("work", "d.md"), "# T\r\none\r\ntwo\r\nlast\r\n");
        var (output, errors, _, session) = Run("lines d.md 2 dup\nlines d.md 3-4 dup 2\necho $line\n");
        Assert.Equal(string.Empty, errors);
        // (the line endings of the file kept)
        Assert.Equal("# T\r\none\r\none\r\ntwo\r\none\r\ntwo\r\none\r\ntwo\r\nlast\r\n", Text("d.md"));
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "d.md"), 3), output);
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "d.md"), 5, 8), output);
        // $line is the last copy; the file is the last list at the first copy
        Assert.Contains("\n8\n", output);
        Assert.Equal(5, session.LastList.Single().At?.Line);
        // Lines given apart: one block below the last, in their order; @ the line worked on
        File.WriteAllText(In("work", "d.md"), "a\nb\nc\n");
        (_, errors, _, _) = Run("lines d.md 1,3 dup\nlines @ dup\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\nb\nc\na\nc\nc\n", Text("d.md"));
    }

    [Fact]
    public void LinesDup_IsOneStepOfUndo_AndTellsACountItCannotTake()
    {
        File.WriteAllText(In("work", "d.md"), "a\nb\n");
        var (output, errors, _, _) = Run("lines d.md 1-2 dup 3\nundo\nlines d.md 1 dup 0\nlines d.md 1 dup 501\nlines d.md 1 dup x\n");
        Assert.Contains(Lang.F("Undone: {0}", "lines d.md 1-2 dup 3"), output);
        Assert.Equal("a\nb\n", Text("d.md"));
        Assert.Equal(3, errors.Split(Lang.F("After dup: how many copies, 1 to {0} (lines notes.md 4-6 dup 3)", 500)).Length - 1);
        Assert.Equal("lines d.md 1 dup", Tab(Completion(), "lines d.md 1 du"));
        Assert.Contains("lines [file|n] lines dup [n]", Run("help lines\n").Output);
    }

    [Fact]
    public void LinesCopy_GoesToAnotherPlaceOfTheSameFile_ButCutIsShift()
    {
        File.WriteAllText(In("work", "c.md"), "# Notes\none\ntwo\n\n## Ideas\n\nlast\n");
        var (_, errors, _, _) = Run("lines c.md 2 > c.md bottom\nlines c.md 3 > c.md top\n");
        Assert.Equal(string.Empty, errors);
        // (line 3 is "two" after the first copy)
        Assert.Equal("two\n# Notes\none\ntwo\n\n## Ideas\n\nlast\none\n", Text("c.md"));
        (_, errors, _, _) = Run("lines c.md 2 > c.md bottom cut\n");
        Assert.Contains(Lang.T("The lines are in that file already: shift moves lines in a file"), errors);
        Assert.Equal("two\n# Notes\none\ntwo\n\n## Ideas\n\nlast\none\n", Text("c.md"));
    }

    // ---- 1.6.2: the names set by Beeline in help

    [Fact]
    public void Help_ListsTheNamesSetByBeeline_AndTellsOne_AndFindsThem()
    {
        var (output, _, _, _) = Run("help\n");
        Assert.Contains(Lang.T("Names set by Beeline, put in any command (reg lists them with their values):"), output);
        // Every name Beeline sets has a row
        Assert.All(ShellRegisters.Reserved, name => Assert.Contains("  $" + name + " ", output));
        // (and "%", which is $file in the place of a file)
        Assert.Equal(ShellRegisters.Reserved.Length + 1, ShellSession.NameRows().Count);
        Assert.Contains("  %  ", output);
        (output, _, _, _) = Run("help $line\nhelp $CLIP\nhelp -t time\n");
        Assert.Contains("$line  " + Lang.T("The line of $file worked on last; with $file it is @"), output);
        // ($clip, $peek and $calc with their commands too)
        Assert.Contains("clip words [-p] [file|n] line n|n-m", output);
        // (the column of the commands as wide as the widest found: "that many times" of the keys too)
        Assert.Matches(@"\$time +" + System.Text.RegularExpressions.Regex.Escape(Lang.T("The time now, as 14:05")), output);
        Assert.Contains("$now  ", output);
    }

    // ---- 1.6.2: $line kept with $file for the next shell

    [Fact]
    public void Line_IsKeptWithFile_AndIsLineAgainInTheNextShell_WhileTheFileHasIt()
    {
        try
        {
            File.WriteAllText(In("work", "kept.md"), "one\ntwo\nthree\n");
            var (_, _, _, session) = Run("peek kept.md 1\ninput kept.md +2\nnew line\n.\n", terminal: true);
            Assert.Equal(2, session.WorkedLine);
            Shell.RememberLast(session.Directory, session.WorkedFile, session.WorkedLine);
            Assert.Equal("2", FileIo.ParseSettings(SettingsFileText())["lastline"]);
            // The next shell at a terminal goes on at that line: input puts the next line after it
            var (output, _, _, _) = Run("echo $file $line\ninput\nnext\n.\n", terminal: true);
            Assert.Contains(In("work", "kept.md") + " 2\n", output);
            Assert.Equal("one\nnew line\nnext\ntwo\nthree\n", Text("kept.md"));
            // A file made shorter since: the line is not taken
            File.WriteAllText(In("work", "kept.md"), "one\n");
            (output, _, _, _) = Run("echo $line\n", terminal: true);
            Assert.DoesNotContain("\n2\n", output);
            // The line goes with its file: another file without a line keeps none of it
            File.WriteAllText(In("work", "other.md"), "x\n");
            Shell.RememberLast(In("work"), In("work", "other.md"));
            Assert.Null(Shell.LastLine);
            Assert.Equal(string.Empty, FileIo.ParseSettings(SettingsFileText())["lastline"]);
            Assert.Null(Shell.ParseLastLine("x"));
            Assert.Equal(0, Shell.ParseLastLine("0"));
        }
        finally
        {
            Shell.LastFile = string.Empty;
            Shell.LastLine = null;
        }
    }

    // ---- 1.6.2: % is $file in the place of a file

    [Fact]
    public void Percent_IsFile_InThePlaceOfAFile_AndATextKeepsIt()
    {
        File.WriteAllText(In("work", "p.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("peek %\n");
        Assert.Contains(Lang.T("% is $file, the file worked on last: none yet (peek notes.md)"), errors);
        (_, errors, _, _) = Run("peek p.md 1\npeek %\nlines % 1 dup\ninsert % bottom 100% done, %\ncopy % Draft\n");
        Assert.Equal(string.Empty, errors);
        // (a text keeps % as it is, also alone)
        Assert.Equal("one\none\ntwo\n100% done, %\n", Text("p.md"));
        Assert.True(File.Exists(In("work", "Draft", "p.md")));
        // peek 50% is still a place in the file, and help % tells it
        (var output, errors, _, _) = Run("peek p.md 50%\nhelp %\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("%  " + Lang.T("$file, in the place of a file: peek %, copy % backup"), output);
    }

    // ---- 1.6.2: the fixes of the review before the release

    [Fact]
    public void Input_KeepsABlankLine_AtTheEndOfAFileWithoutALineBreak()
    {
        File.WriteAllText(In("work", "nl.md"), "a\nb");
        var (output, errors, _, _) = Run("input nl.md bottom\n\nc\n.\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\nb\n\nc", Text("nl.md").Replace("\r\n", "\n"));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "nl.md"), 3, 4), output);
        Assert.EndsWith("\n4\n", output);
        // A blank line typed last is a line too, and the file now ends with a line break
        File.WriteAllText(In("work", "nl.md"), "a\nb");
        Run("input nl.md bottom\n\n.\n");
        Assert.Equal("a\nb\n\n", Text("nl.md"));
        Assert.Equal(3, ShellSession.LinesOfText(Text("nl.md")).Count);
    }

    [Theory]
    // A blank last line is never only the line break of the line before it
    [InlineData("a\nb", "", 2, "a\nb\n\n")]
    [InlineData("a\nb", "c", 2, "a\nb\nc")]
    [InlineData("a\nb\n", "", 2, "a\nb\n\n")]
    [InlineData("a\nb", "", 1, "a\n\nb")]
    public void LinesPutInAtTheEnd_KeepABlankLine(string text, string line, int position, string expected)
    {
        Assert.Equal(expected, ShellSession.WithLinesAt(text, [line], position).Text);
    }

    [Fact]
    public void LinesTakenOutOrChanged_KeepABlankLastLine()
    {
        // (line 3 taken out of "a", "", "b": the blank line 2 is still a line)
        Assert.Equal("a\n\n", ShellSession.WithoutLines("a\n\nb", [3]));
        Assert.Equal("a\n\n", ShellSession.WithLinesChanged("a\nb", 2, 2, string.Empty).Text);
        File.WriteAllText(In("work", "nl.md"), "a\nb");
        var (_, errors, _, _) = Run("lines nl.md 2 remove b\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(2, ShellSession.LinesOfText(Text("nl.md")).Count);
    }

    [Fact]
    public void Input_InAScript_GetsNoWordsOfTheRun_AndItsTextIsNoCommand()
    {
        File.WriteAllText(In("work", "in.md"), "one\n");
        // "$5" in the text is no word the script takes, nor "$2" and "$*" when it is run with a word
        File.WriteAllText(In("work", "price.txt"), "input in.md bottom\nPrice: $5\n# Heading $1\n.\n");
        var (_, errors, _, _) = Run("run price.txt\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nPrice: $5\n# Heading $1\n", Text("in.md"));
        File.WriteAllText(In("work", "in.md"), "one\n");
        File.WriteAllText(In("work", "file.txt"), "input $1 bottom\nCost $2 and $*\n.\n");
        (_, errors, _, _) = Run("run file.txt in.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nCost $2 and $*\n", Text("in.md"));
    }

    // A reader of the lines typed that changes a file when a line is read: as the file changed by another program,
    // while input waits for a line
    private sealed class ChangingReader(string text, int line, Action change) : TextReader
    {
        private readonly StringReader _lines = new(text);
        private int _read;

        public override string? ReadLine()
        {
            if (++_read == line) change();
            return _lines.ReadLine();
        }
    }

    [Fact]
    public void Input_StopsWhenTheFileWasChangedMeanwhile_AndWritesNothingOverIt()
    {
        File.WriteAllText(In("work", "in.md"), "one\n");
        var reader = new ChangingReader("input in.md bottom\ntwo\nthree\n.\n", 3,
            () => File.WriteAllText(In("work", "in.md"), "one\ntwo\nsaved in the editor\n"));
        var output = new StringWriter();
        var errors = new StringWriter();
        Shell.Run(new ShellSession(reader, output, errors, In("work"), false));
        Assert.Equal("one\ntwo\nsaved in the editor\n", Text("in.md"));
        Assert.Contains(Lang.F("{0} was changed meanwhile: the line is not put in, and input stops", In("work", "in.md")),
            errors.ToString());
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "in.md"), 2), output.ToString());
        // A file deleted meanwhile is not written again
        File.WriteAllText(In("work", "in.md"), "one\n");
        reader = new ChangingReader("input in.md bottom\ntwo\nthree\n.\n", 3, () => File.Delete(In("work", "in.md")));
        Shell.Run(new ShellSession(reader, new StringWriter(), new StringWriter(), In("work"), false));
        Assert.False(File.Exists(In("work", "in.md")));
    }

    [Fact]
    public void Input_IntoAFileTooLargeForUndo_TellsItOnce()
    {
        File.WriteAllText(In("work", "big.md"), new string('x', (int)ShellSession.UndoMaxSize + 10) + "\n");
        var (output, errors, _, _) = Run("input big.md bottom\na\nb\nc\n.\n");
        Assert.Equal(string.Empty, errors);
        var note = Lang.F("(this cannot be undone: {0} is larger than 2 MB)", "big.md");
        Assert.Equal(1, output.Split(note).Length - 1);
    }

    [Fact]
    public void LinesDup_RefusesMoreThanTheEditorPutsInAtOnce()
    {
        File.WriteAllText(In("work", "long.md"), new string('x', 25_000) + "\nend\n");
        var (_, errors, _, _) = Run("lines long.md 1 dup 500\n");
        Assert.Contains(Lang.T("Too much text to insert at once (use a smaller count)"), errors);
        Assert.Equal(new string('x', 25_000) + "\nend\n", Text("long.md"));
        (_, errors, _, _) = Run("lines long.md 2 dup 501\n");
        Assert.Contains(Lang.F("After dup: how many copies, 1 to {0} (lines notes.md 4-6 dup 3)", 500), errors);
    }

    [Theory]
    [InlineData("+12", 12)]
    [InlineData("+1", 1)]
    [InlineData("++12", null)]
    [InlineData("+ 12", null)]
    [InlineData("+-1", null)]
    [InlineData("+0", null)]
    [InlineData("12", null)]
    [InlineData("+1,2", null)]
    public void APlaceWithPlus_IsALineWrittenWithDigits(string word, int? expected)
    {
        Assert.Equal(expected, ShellSession.IsPlusLine(word, out var line) ? line : null);
    }

    [Fact]
    public void InsertAndShift_RefuseAPlaceWithTwoSigns()
    {
        File.WriteAllText(In("work", "n.md"), "x\ny\n");
        var (_, errors, _, _) = Run("insert n.md ++5 hi\nlines n.md 1 > n.md ++2\nchange n.md ++1 z\n");
        Assert.Contains(Lang.F("Not a place in a file: {0} (top, bottom or +12)", "++5"), errors);
        Assert.Equal("x\ny\n", Text("n.md"));
        Assert.Equal(3, errors.TrimEnd('\n').Split('\n').Length);
    }

    [Fact]
    public void AnUnknownTime_StaysUnknown_WhenItIsKept()
    {
        // (DateTime.MinValue: a line whose time could not be read; converted, west of UTC it would be a time)
        Assert.Equal("0001-01-01 00:00Z", IsoDateTime.Stored(DateTime.MinValue, "yyyy-MM-dd HH:mm"));
        Assert.True(IsoDateTime.TryParseStored("0001-01-01 00:00Z", "yyyy-MM-dd HH:mm", out var read));
        Assert.Equal(DateTime.MinValue, read);
        // (and as Beeline wrote it before 1.6.2, in local time)
        Assert.True(IsoDateTime.TryParseStored("0001-01-01 00:00", "yyyy-MM-dd HH:mm", out read));
        Assert.Equal(DateTime.MinValue, read);
    }

    // ---- 1.6.2: a and i, input after and before $line

    [Fact]
    public void A_IsInput_AndI_PutsTheLinesInBeforeLine()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var (output, errors, _, session) = Run("peek n.md 2\nline 2\ni\nbefore two\n.\necho $line\na\nafter it\n.\n" +
                                               "input before\nB\n.\ni @\nC\n.\ni n.md +1\ntop\n.\n");
        Assert.Equal(string.Empty, errors);
        // i: as line 2, and two goes down; $line the last put in, so a goes on after it, and i before it
        Assert.Equal("top\none\nbefore two\nC\nB\nafter it\ntwo\nthree\n", Text("n.md"));
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "n.md"), 2) + "\n2\n", output);
        Assert.Equal(1, session.LastList.Single().At?.Line);
        // In an empty file, at the top
        (_, errors, _, _) = Run("new fresh\ni\nFirst\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("First\n", File.ReadAllText(In("work", "fresh.md")).Replace("\r\n", "\n"));
        // Only input takes "before" (a before is refused)
        (_, errors, _, _) = Run("peek n.md 1\na before\n.\n");
        Assert.Equal(1, errors.Split(Lang.T("Give a file and where, or nothing: input, input notes.md, input notes.md +12")).Length - 1);
    }

    [Fact]
    public void Input_AFileWithoutAPlace_PutsTheLinesAtTheBottom_AndITheTop()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("input n.md\nthree\nfour\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\nthree\nfour\n", Text("n.md"));
        (_, errors, _, _) = Run("a n.md\nfive\n.\ni n.md\nzero\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("zero\none\ntwo\nthree\nfour\nfive\n", Text("n.md"));
        // "input bottom" and "input top" alone: $file at that place
        (_, errors, _, _) = Run("peek n.md 2\ninput bottom\nsix\n.\ninput top\nstart\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("start\nzero\none\ntwo\nthree\nfour\nfive\nsix\n", Text("n.md"));
        // A file named bottom is the file
        File.WriteAllText(In("work", "bottom"), "x\n");
        (_, errors, _, _) = Run("peek n.md 2\ninput bottom\ny\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("x\ny\n", Text("bottom"));
    }

    [Fact]
    public void AAndI_InAScript_TakeTheLinesAfterThem_AndHelpTellsThem()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "s.txt"), "a n.md bottom\nCost $1\n.\ni n.md top\n# Title $2\n.\n");
        var (output, errors, _, _) = Run("run s.txt\nhelp i\nhelp\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Title $2\none\nCost $1\n", Text("n.md"));
        Assert.Contains("input before", output);
        Assert.Matches(@"\n  a +input: ", output);
        Assert.Matches(@"\n  i +input before: ", output);
        Assert.Equal("i n.md top", Tab(Completion(), "i n.md t"));
    }

    // ---- 1.6.2: the dot commands of input (.u, .e, .d, .p, .?)

    [Theory]
    [InlineData(".u", 'u')]
    [InlineData(".e ", 'e')]
    [InlineData(".d", 'd')]
    [InlineData(".p", 'p')]
    [InlineData(".?", '?')]
    [InlineData(".k", 'k')]
    [InlineData(".j", 'j')]
    [InlineData(".e 13", 'e')]
    [InlineData(".unity", null)]
    [InlineData(" .u", null)]
    [InlineData("...", null)]
    [InlineData(".x", null)]
    [InlineData(".", null)]
    public void InputDot_IsADotAndALetter_AloneOnTheLine(string line, char? expected)
    {
        Assert.Equal(expected, ShellSession.InputDot(line)?.Command);
    }

    [Theory]
    [InlineData(".e 13", 'e', 13)]
    [InlineData(".d 2 ", 'd', 2)]
    [InlineData(".u  7", 'u', 7)]
    [InlineData(".k", 'k', null)]
    [InlineData(".p 3", null, null)]
    [InlineData(".k 3", null, null)]
    // (a number that is no line: line 0, refused as out of reach, never text)
    [InlineData(".e 0", 'e', 0)]
    [InlineData(".d -1", 'd', 0)]
    [InlineData(".u 99999999999999999999", 'u', 0)]
    [InlineData(".e -", null, null)]
    [InlineData(".e13", null, null)]
    [InlineData(".e x", null, null)]
    [InlineData(".e 1 2", null, null)]
    public void InputDot_TakesALineNumber_AfterEDAndU(string line, char? command, int? number)
    {
        var dot = ShellSession.InputDot(line);
        Assert.Equal(command, dot?.Command);
        Assert.Equal(number, dot?.Line);
    }

    [Fact]
    public void DotCommands_WithANumber_ChangeThatLineOfTheInput_AndTypingGoesOnAtTheEnd()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (A, B and C are lines 2 to 4; without line editing the line is typed again, and after .u what is typed is
        // added)
        var (output, errors, _, _) = Run("peek n.md 1\ninput\nA\nB\nC\n.e 3\nB2\n.d 4\nD\n.u 2\nAlpha\n.e 1\n.d 9\n.\n",
            terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nAlpha\nB2\nD\ntwo\n", Text("n.md"));
        Assert.Contains("B\n$file:3> ", output);
        Assert.Contains(Lang.F("{0}: line {1} taken out", In("work", "n.md"), 4), output);
        // Only the lines of this input
        Assert.Equal(2, output.Split(Lang.F("Lines {0} to {1} can be changed here", 2, 4)).Length - 1);
        // A number that is no line is refused too, never put in as text
        File.WriteAllText(In("work", "n.md"), "one\n");
        (output, errors, _, _) = Run("input n.md bottom\nA\n.d 0\n.e -1\n.u 99999999999999999999\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nA\n", Text("n.md"));
        Assert.Equal(3, output.Split(Lang.F("Only line {0} can be changed here", 2)).Length - 1);
    }

    [Fact]
    public void DotK_EditsTheLineAbove_AndKAndJGoUpAndDown_InTheLinesOfTheInput()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (output, errors, _, _) = Run("peek n.md 1\ninput\nA\nB\nC\n.j\n.k\n.k\n.k\n.k\nA2\nD\n.k\n.j\n.e 3\nBee\n.\n",
            terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nA2\nBee\nC\nD\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.T("No line below: .k edits the last line typed"), output);
        Assert.Contains("C\n$file:4> ", output);
        Assert.Contains("B\n$file:3> ", output);
        Assert.Contains("A\n$file:2> ", output);
        Assert.Contains(Lang.T("No line above: this is the first line of the input"), output);
        Assert.Contains(Lang.T("No line below: this is the last line of the input"), output);
        // (after A2, D goes at the end)
        Assert.Contains("D\n$file:5> ", output);
    }

    [Theory]
    [InlineData("Some text", "Some ")]
    [InlineData("Some  text  ", "Some  ")]
    [InlineData("Some", "")]
    [InlineData("", "")]
    [InlineData("- [ ] Buy milk", "- [ ] Buy ")]
    public void WithoutLastWord_LeavesTheBlankBeforeIt(string line, string expected)
    {
        Assert.Equal(expected, ShellSession.WithoutLastWord(line));
    }

    [Fact]
    public void DotCommands_TakeBackEditDeleteAndShowTheLinesTyped_AtATerminal()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (without line editing the line taken back is shown above the prompt, and typed again)
        var (output, errors, _, session) = Run("peek n.md 1\ninput\n.u\nSome text\n.u\nwords\nThird linee\n.e\n" +
                                               "Third line!\nGone\n.d\n.p\n.?\nKeep\n.e\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nSome words\nThird line!\nKeep\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.T("No line typed yet: the dot commands work on the lines typed in this input"), output);
        // .u: the line at its number again, without the last word
        Assert.Contains("Some \n$file:2> ", output);
        Assert.Contains("Third linee\n$file:3> ", output);
        Assert.Contains(Lang.F("{0}: line {1} taken out", In("work", "n.md"), 4), output);
        Assert.Contains("  2  Some words\n  3  Third line!\n", output);
        Assert.Contains(Lang.T(".u word off, .e edit, .d delete (.e 13: line 13), .k .j up, down, .p show, . ends"), output);
        // "." while a line is edited ends input, and the line is as it was; one step of undo for all
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "n.md"), 2, 4), output);
        Assert.Equal(2, session.LastList.Single().At?.Line);
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        Run("input n.md +2\nA\nB\n.e\nC\n.d\n.\nundo\n", terminal: true);
        Assert.Equal("one\ntwo\n", Text("n.md"));
    }

    [Fact]
    public void DotCommands_AreText_InAScriptOrAPipe()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (_, errors, _, _) = Run("input n.md bottom\nA line\n.u\n.d\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nA line\n.u\n.d\n", Text("n.md"));
    }

    // ---- 1.6.2: input +12, at a line of $file

    [Fact]
    public void InputWithALine_StartsAtThatLineOfFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var (output, errors, _, session) = Run("peek n.md 1\ninput +3\nX\n.\ni +1\nTop\n.\na +99\nEnd\n.\n");
        Assert.Equal(string.Empty, errors);
        // As line 3 (three goes down), at the top, and past the end at the bottom
        Assert.Equal("Top\none\ntwo\nX\nthree\nEnd\n", Text("n.md"));
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "n.md"), 3), output);
        Assert.Equal(6, session.LastList.Single().At?.Line);
        // Refused: no $file yet, and a line written otherwise than with digits
        (_, errors, _, _) = Run("input +2\n");
        Assert.Contains(Lang.T("A place alone is in $file, the file of the last command: none yet (input notes.md bottom)"), errors);
        (_, errors, _, _) = Run("peek n.md 1\ninput ++2\n.\ninput +0\n.\n");
        Assert.Equal(2, errors.Split(Lang.T("Give a file and where, or nothing: input, input notes.md, input notes.md +12")).Length - 1);
        Assert.Contains("input [+line|top|bottom [text]]", Run("help input\n").Output);
    }

    // ---- 1.6.2: the fixes of the second review of the shell

    [Fact]
    public void ARefusedInput_FromAPipe_SkipsItsText_SoNoLineOfItRunsAsACommand()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (output, errors, _, _) = Run("input gone.md bottom\ndelete n.md\necho inside\n.\necho after\n" +
                                         "i +2\necho inside too\n.\necho last\n");
        Assert.True(File.Exists(In("work", "n.md")));
        Assert.Equal(2, errors.Split(Lang.T("The lines of text after it are skipped, up to the line with only .")).Length - 1);
        Assert.DoesNotContain("inside", output);
        Assert.Contains("after\n", output);
        Assert.EndsWith("last\n", output);
        // An input that reads its lines skips nothing
        (output, errors, _, _) = Run("input n.md bottom\ntwo\n.\necho after\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Assert.EndsWith("after\n", output);
    }

    [Fact]
    public void Input_KeepsTheEndingOfTheFile_WithoutALineBreak()
    {
        File.WriteAllText(In("work", "a.md"), "a");
        // A blank line, then a line after it: no line break at the end, as the file had none
        Run("input a.md bottom\n\nc\n.\n");
        Assert.Equal("a\n\nc", Text("a.md").Replace("\r\n", "\n"));
        // A blank line typed last needs one; deleted again, the file is as it was, and there is nothing to undo
        File.WriteAllText(In("work", "a.md"), "a");
        var (output, _, _, _) = Run("input a.md bottom\n\n.d\n.\nundo\n", terminal: true);
        Assert.Equal("a", Text("a.md"));
        Assert.Contains(Lang.T("Nothing put in"), output);
        Assert.Equal("x\n\n", ShellSession.EndedAs("x\n\n", false));
        Assert.Equal("x", ShellSession.EndedAs("x\n", false));
        Assert.Equal("x\n", ShellSession.EndedAs("x\n", true));
        Assert.Equal("\n", ShellSession.EndedAs("\n", false));
    }

    [Fact]
    public void DotCommands_WorkAtTheLineTakenBack_AndWithoutLineEditing_EnterKeepsIt()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // (a terminal without line editing: the line taken back is shown, and what is typed after .u goes after it)
        Run("input n.md bottom\nThe ferry was laet\n.u\nlate\nAnother line\n.e\n\n.u\n.u\n.u\n.e\n.d\n.\n", terminal: true);
        // .u then "late": the line completed; .e then Enter: as it was; .u three times, .e back, .d: deleted
        Assert.Equal("one\nThe ferry was late\n", Text("n.md"));
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (output, _, _, _) = Run("input n.md bottom\nThe ferry was late\n.u\n.u\n.p\n\n.\n", terminal: true);
        // .u twice: two words off; .p shows the lines and the line is asked again; Enter keeps "The ferry "
        Assert.Equal("one\nThe ferry \n", Text("n.md"));
        Assert.Contains("  2  The ferry was late\n", output);
    }

    [Fact]
    public void DotCommands_DToNothing_AndEWhenTheFileChanged_AndIWithoutAFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (output, _, _, _) = Run("input n.md bottom\nA\nB\n.d\n.d\n.d\n.\nundo\n", terminal: true);
        Assert.Equal("one\n", Text("n.md"));
        Assert.Contains(Lang.T("No lines left: the lines typed in this input are deleted"), output);
        Assert.Contains(Lang.T("Nothing put in"), output);
        // (nothing changed: no step to undo)
        Assert.DoesNotContain(Lang.F("Undone: {0}", "input n.md bottom"), output);
        // The file changed while the line is edited: not written over
        var reader = new ChangingReader("input n.md bottom\nA\n.e\nB\n.\n", 4,
            () => File.WriteAllText(In("work", "n.md"), "saved in the editor\n"));
        var errorsOf = new StringWriter();
        Shell.Run(new ShellSession(reader, new StringWriter(), errorsOf, In("work"), true));
        Assert.Equal("saved in the editor\n", Text("n.md"));
        Assert.Contains(Lang.F("{0} was changed meanwhile: the line is not put in, and input stops", In("work", "n.md")),
            errorsOf.ToString());
        // i and input before without a file worked on
        var (_, errors, _, _) = Run("i\n.\ninput before\n.\n");
        Assert.Equal(2, errors.Split(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)")).Length - 1);
    }

    [Fact]
    public void LineReader_WithAStartText_EditsIt_AndCtrlCDropsIt()
    {
        var queue = new Queue<ConsoleKeyInfo>(LineKeys("<BS>x<CR>"));
        var reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text);
        Assert.Equal("The ferry was latx", reader.Read("> ", true, "The ferry was late"));
        queue = new Queue<ConsoleKeyInfo>(LineKeys("<C-c>"));
        reader = new ShellLineReader(() => queue.Dequeue(), new StringWriter(), () => 80, (text, _) => text);
        Assert.Equal(string.Empty, reader.Read("> ", true, "The ferry"));
        Assert.True(reader.Dropped);
    }

    [Fact]
    public void AScriptOfOneInput_GivenWords_TellsItHasNoDollarOne()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "s.txt"), "input n.md bottom\nhello\n.\n");
        var (_, errors, _, _) = Run("run s.txt word\n");
        Assert.Contains(Lang.T("The script has no $1: write $1, $2 ... where the words go (reg tidy = trim $1)"), errors);
        Assert.Equal("one\n", Text("n.md"));
    }

    [Fact]
    public void HelpOfI_TellsInputBefore_AndInputHasARowForAPlace()
    {
        var output = Run("help i\n").Output;
        Assert.Contains("input before", output);
        Assert.Contains("input file|n [top|bottom|+line [text]]", Run("help input\n").Output);
    }

    [Fact]
    public void DotCommands_AfterTheWordsKept_AtTheLineEditor()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // ("The ferry was laet", .u: "The ferry was " at the prompt; ".u" typed after it: "The ferry ", then "late")
        var keys = new Queue<ConsoleKeyInfo>(LineKeys("input n.md bottom<CR>The ferry was laet<CR>.u<CR>.u<CR>late<CR>.<CR>exit<CR>"));
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true);
        session.ReadLinesWith(() => keys.Dequeue(), () => 80);
        Shell.Run(session);
        Assert.Equal("one\nThe ferry late\n", Text("n.md"));
    }

    [Fact]
    public void DotCommands_AtTheLineEditor_NeverTakeALineThatEndsInDotDOrReadsAsACommand()
    {
        // ".d" typed right after "Next" is text ("Next.d"), not the line deleted; a blank before it deletes it
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Equal("one\nOpen main\nNext.d\n", Text(AtLineEditor("input n.md bottom<CR>Open main<CR>Next<CR>.k<CR>.d<CR>.<CR>exit<CR>")));
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Equal("one\nOpen main\n", Text(AtLineEditor("input n.md bottom<CR>Open main<CR>Next<CR>.k<CR> .d<CR>.<CR>exit<CR>")));
        // A line of the file that reads as a dot command (".p"), edited with -e: Enter keeps it
        File.WriteAllText(In("work", "n.md"), "one\n.p\n");
        Assert.Equal("one\n.p\nX\n", Text(AtLineEditor("input -e n.md +2<CR><CR>X<CR>.<CR>exit<CR>")));
        // .d (after a blank: the line is at the prompt) at the line edited with -e, before a line is typed: none to
        // take out, told so
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var output = new StringWriter();
        AtLineEditor("input -e n.md +2<CR> .d<CR><CR>.<CR>exit<CR>", output);
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.T("No line typed yet: the dot commands work on the lines typed in this input"), output.ToString());
        Assert.DoesNotContain(Lang.F("Lines {0} to {1} can be changed here", 3, 2), output.ToString());
    }

    [Fact]
    public void Help_InANarrowWindow_PutsTheTextUnderTheCommand_BrokenBetweenWords()
    {
        // (30 columns: too narrow for the column of the texts beside the commands)
        var keys = new Queue<ConsoleKeyInfo>(LineKeys("help<CR>exit<CR>"));
        var output = new StringWriter();
        // (tall enough for all of help on one page)
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => (30, 10000)
        };
        session.ReadLinesWith(() => keys.Dequeue(), () => 30);
        Shell.Run(session);
        var shown = output.ToString().Replace("\r\n", "\n");
        Assert.Contains("  help [command]\n    List the commands, or\n    tell what one does\n", shown);
        // (every line of the greeting and of help: the prompts are the line editor, which scrolls the line sideways)
        Assert.Contains(DialogText.ApplicationName + " " + DialogText.ApplicationVersion + ": help lists\nthe commands, exit leaves\n", shown);
        // (a command wider than the window broken too)
        Assert.Contains("  input -e [+line|file|n\n    [top|bottom|+line]]\n", shown);
        var help = shown[shown.IndexOf(Lang.T("Short forms:"), StringComparison.Ordinal)..shown.LastIndexOf('\n')];
        Assert.All(help.Split('\n').Where(line => !line.Contains('\r')), line => Assert.True(TextMetrics.WidthOf(line) <= 29, line));
    }

    // Keys typed at the line editor (a session reading keys, as at a terminal): the file n.md after them
    private string AtLineEditor(string keys, StringWriter? output = null)
    {
        var queue = new Queue<ConsoleKeyInfo>(LineKeys(keys));
        var session = new ShellSession(new StringReader(string.Empty), output ?? new StringWriter(), new StringWriter(), In("work"),
            true);
        session.ReadLinesWith(() => queue.Dequeue(), () => 80);
        Shell.Run(session);
        return "n.md";
    }

    [Fact]
    public void DotKAndJ_AfterTheWholeLine_AtTheLineEditor_GoUpAndDown()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // (.k: "C" at the prompt; ".k" typed after it goes up to "B", ".k" again to "A", ".j" back to "B", which is
        // changed; then "D" goes at the end)
        var keys = new Queue<ConsoleKeyInfo>(LineKeys("input n.md bottom<CR>A<CR>B<CR>C<CR>.k<CR>.k<CR>.k<CR>.j<CR>2<CR>D<CR>.<CR>exit<CR>"));
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true);
        session.ReadLinesWith(() => keys.Dequeue(), () => 80);
        Shell.Run(session);
        Assert.Equal("one\nA\nB2\nC\nD\n", Text("n.md"));
    }

    [Fact]
    public void VimKeys_InInput_KAndJ_GoUpAndDown_KeepingTheLineTyped_AndTheLinesChanged()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        // ("C" typed, then Esc and k: "C" is put in, and "B" is at the prompt in Normal mode; A2 changes it, j keeps it
        // and goes to "C", j again to the prompt for a new line, where "D" is typed)
        var output = new StringWriter();
        AtLineEditor("input n.md bottom<CR>A<CR>B<CR>C<Esc>kA2<Esc>jjiD<CR>.<CR>exit<CR>", output);

        Assert.Equal("one\nA\nB2\nC\nD\n", Text("n.md"));
    }

    [Fact]
    public void VimKeys_InInput_AWordChangedOnALineGoneTo_IsKept_AndJGoesBackToThePrompt()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\n");

        AtLineEditor("input n.md bottom<CR>The ferry was laet<CR>Maren waited at the rail<Esc>k$ciwlate<Esc>jjiThe island<CR>.<CR>exit<CR>");

        Assert.Equal("# Notes\nThe ferry was late\nMaren waited at the rail\nThe island\n", Text("n.md"));
    }

    [Fact]
    public void VimKeys_InInput_ACountGoesThatManyLinesUp()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        AtLineEditor("input n.md bottom<CR>A<CR>B<CR>C<CR><Esc>3krX<CR>.<CR>exit<CR>");

        Assert.Equal("one\nX\nB\nC\n", Text("n.md"));
    }

    [Fact]
    public void VimKeys_InInput_KAtTheFirstLine_StaysThere_AndSaysSo()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var output = new StringWriter();

        AtLineEditor("input n.md bottom<CR>A<CR><Esc>kkrZ<CR>.<CR>exit<CR>", output);

        Assert.Equal("one\nZ\n", Text("n.md"));
        Assert.Contains("No line above: this is the first line of the input", output.ToString());
    }

    [Fact]
    public void VimKeys_InInput_KWithNoLineTyped_StaysAtThePrompt()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var output = new StringWriter();

        AtLineEditor("input n.md bottom<CR><Esc>kiA<CR>.<CR>exit<CR>", output);

        Assert.Equal("one\nA\n", Text("n.md"));
        Assert.Contains("No line typed yet", output.ToString());
    }

    [Fact]
    public void VimKeys_InInput_UpAndDownInNormalMode_GoUpAndDown()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        AtLineEditor("input n.md bottom<CR>A<CR>B<CR><Esc><Up><Up>rX<Down>rY<CR>.<CR>exit<CR>");

        Assert.Equal("one\nX\nY\n", Text("n.md"));
    }

    [Fact]
    public void Get_BringsTheLinesToThePrompt_OneByOne_AndEndsAfterTheLast()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\nd\n");
        var output = new StringWriter();

        AtLineEditor("get n.md 2-3<CR>X<CR><CR>exit<CR>", output);

        Assert.Equal("a\nbX\nc\nd\n", Text("n.md"));
        Assert.Contains("$file:2> b", output.ToString());
        Assert.Contains("$file:3> c", output.ToString());
        Assert.Contains("n.md: lines 2-3 changed", output.ToString());
    }

    [Fact]
    public void G_Alone_GetsTheLineOfAt_AndLinesAlone_AreOfFile()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\nd\n");

        AtLineEditor("peek n.md +2 1<CR>g<CR>!<CR>g 3-4<CR>?<CR>?<CR>exit<CR>");

        Assert.Equal("a\nb!\nc?\nd?\n", Text("n.md"));
    }

    [Fact]
    public void Get_ADotAloneEndsIt_AndNothingChangedIsTold()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        var output = new StringWriter();

        AtLineEditor("get n.md 1-3<CR><CR><C-u>.<CR>exit<CR>", output);

        Assert.Equal("a\nb\nc\n", Text("n.md"));
        Assert.Contains("Nothing changed: the lines are as they were", output.ToString());
    }

    [Fact]
    public void Get_OPutsInABlankLineBelow_AndCapitalOAbove_ToTypeIn()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        AtLineEditor("get n.md 2-2<CR><Esc>oNEW<CR>exit<CR>");
        Assert.Equal("a\nb\nNEW\nc\n", Text("n.md"));

        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        AtLineEditor("get n.md 2-2<CR><Esc>ONEW<CR><CR>exit<CR>");
        Assert.Equal("a\nNEW\nb\nc\n", Text("n.md"));
    }

    [Fact]
    public void Get_JAtTheLastLine_StaysThere_AndSaysSo_AndEnterEndsIt()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        var output = new StringWriter();

        // (j at line 2, the last of get: it stays, the change kept; k goes back up, and Enter at the last line ends get)
        AtLineEditor("get n.md 1-2<CR><Esc>rAjrBjkjrC<CR>exit<CR>", output);

        Assert.Equal("A\nC\nc\n", Text("n.md"));
        Assert.Contains("No line below: this is the last line of get (Enter ends it)", output.ToString());
    }

    [Fact]
    public void Out_HasTheLinesTheLastCommandWrote_AlsoWhatWentWrong()
    {
        var (output, _, _, _) = Run("echo first\necho $out again\nnosuch\necho $out[1]\n");

        Assert.Contains("first\nfirst again\n", output);
        Assert.Contains("\nUnknown command: nosuch", output);
        Assert.Contains("$out", ShellSession.NameRows().Select(row => row.Command));
    }

    [Fact]
    public void GetOut_IsRefusedInAScript_AndBeforeAnythingIsWritten()
    {
        var (_, errors, _, _) = Run("get $out\necho a\nget $out\n");

        Assert.Contains("Nothing written yet: $out has the lines the last command wrote", errors);
        Assert.Contains("get $out works at the prompt only", errors);
    }

    [Fact]
    public void GetOut_EnterTakesTheLineToThePrompt_ToEditAndRun()
    {
        AtLineEditor("echo reg note hello<CR>get $out<CR><CR><CR>exit<CR>");
        Assert.Equal("hello", ShellRegisters.Get("note"));

        // ($out of more lines: j to the second)
        File.WriteAllText(In("work", "n.md"), "reg note one\nreg note two\n");
        AtLineEditor("peek n.md 1-2<CR>echo $peek<CR>get $out<CR><Esc>j<CR><CR>exit<CR>");
        Assert.Equal("two", ShellRegisters.Get("note"));

        // (taken, then changed at the prompt before it is run)
        AtLineEditor("echo reg note hello<CR>get $out<CR><CR><C-u>reg note hi<CR>exit<CR>");
        Assert.Equal("hi", ShellRegisters.Get("note"));
    }

    [Fact]
    public void GetOut_YCopiesAPart_ForPAtThePrompt_AndKAtTheFirstLineSaysSo()
    {
        var output = new StringWriter();

        // (Esc and y leave the line, and get $out ends with nothing at the prompt)
        AtLineEditor("echo alpha beta<CR>get $out<CR><Esc>kwyiw<Esc>yreg w <Esc>p<CR>exit<CR>", output);

        Assert.Equal("beta", ShellRegisters.Get("w"));
        Assert.Contains("No line above: this is the first line of $out", output.ToString());
        Assert.Contains("$out 1> alpha beta", output.ToString());
    }

    [Fact]
    public void BeelinesOwnFiles_TheFoldersInTheDataDirectory_TheLogAndTheBufferInfo_AreProtected_NotThePasteBin()
    {
        var data = FileIo.GetDataDirectoryName();
        Directory.CreateDirectory(Path.Combine(data, "buffers"));
        File.WriteAllText(Path.Combine(data, "buffers", "buffer.info"), "x\n");
        File.WriteAllText(Path.Combine(data, "log.txt"), "a\n");
        File.WriteAllText(Path.Combine(data, SystemClipboard.DefaultPasteBinFile), "clip\n");

        var (_, errors, _, _) = Run("rename " + Path.Combine(data, "buffers") + " other\n" +
                                    "change " + Path.Combine(data, "buffers", "buffer.info") + " +1 y\n" +
                                    "change " + Path.Combine(data, "log.txt") + " +1 b\n");

        Assert.Equal(3, errors.Split('\n').Count(line => line.Contains(DialogText.FileUsedByBeeline)));
        Assert.True(Directory.Exists(Path.Combine(data, "buffers")));
        Assert.Equal("a\n", File.ReadAllText(Path.Combine(data, "log.txt")));
        // (the paste bin is the user's text: it can be changed)
        (_, errors, _, _) = Run("change " + Path.Combine(data, SystemClipboard.DefaultPasteBinFile) + " +1 tidied\n");
        Assert.Equal(string.Empty, errors);
    }

    [Fact]
    public void FindT_ABinaryFile_IsNotCountedAsAFileThatCouldNotBeRead()
    {
        File.WriteAllBytes(In("work", "picture.png"), [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x00]);
        File.WriteAllText(In("work", "storm.md"), "The storm came.\n");

        var (output, _, _, _) = Run("find -t storm\n");

        Assert.Contains("storm.md", output);
        Assert.DoesNotContain(Lang.F("(files that could not be read: {0})", 1), output);
    }

    [Fact]
    public void ADirectoryInTheTrash_CanBeTakenOut_WhileTheTrashItselfIsProtected()
    {
        var trash = Path.Combine(FileIo.GetDataDirectoryName(), "trash");
        Directory.CreateDirectory(Path.Combine(trash, "old notes"));

        var (_, errors, _, _) = Run("move \"" + Path.Combine(trash, "old notes") + "\" " + In("work") + "\n");

        Assert.Equal(string.Empty, errors);
        Assert.True(Directory.Exists(In("work", "old notes")));
        (_, errors, _, _) = Run("rename \"" + trash + "\" bin\n");
        Assert.Contains(DialogText.FileUsedByBeeline, errors);
    }

    [Fact]
    public void GetOutInARun_LeavesOutTheLinesOfTheRun()
    {
        // (get $out is refused in a run, and the run stops there: $out is what the run wrote, not what came before it)
        Run("echo before\nreg s = echo in the run\nreg s += get $out\nrun $s\n");

        Assert.Contains("in the run", ShellRegisters.Out);
    }

    [Fact]
    public void Status_ShowsTheValuesKept_InSections_TheBuiltInApartFromTheRegisters()
    {
        var (_, refused, _, _) = Run("reg note Buy ink\ntag add plot.md draft\ntag add Ending.md draft\npeek plot.md 1-2\n" +
                                     "peek save opening\nhot add notes\n");

        var (all, errors, _, _) = Run("peek plot.md 1-2\nstatus\n");

        Assert.Equal(string.Empty, refused);
        Assert.Equal(string.Empty, errors);
        var output = all[all.IndexOf(Lang.T("Where you are:"), StringComparison.Ordinal)..];
        var sections = new[] { "Where you are:", "Registers:", "Set by Beeline:", "Tags:", "Saved peeks:", "Hotlist:" }
            .Select(heading => output.IndexOf(Lang.T(heading), StringComparison.Ordinal)).ToList();
        Assert.All(sections, at => Assert.True(at >= 0));
        Assert.Equal(sections.Order(), sections);
        // (a register you made is under Registers, and $file, set by Beeline, under its section)
        var registers = output[sections[1]..sections[2]];
        var builtIn = output[sections[2]..sections[3]];
        Assert.Contains("$note", registers);
        Assert.Contains("Buy ink", registers);
        Assert.DoesNotContain("$file", registers);
        Assert.Contains("$file", builtIn);
        Assert.Contains("  dir", output[sections[0]..sections[1]]);
        Assert.Contains(In("work"), output[sections[0]..sections[1]]);
        Assert.Matches(@"draft +.*plot\.md.*Ending\.md|draft +.*Ending\.md.*plot\.md", output[sections[3]..sections[4]]);
        Assert.Matches(@"opening +1-1 +.*plot\.md", output[sections[4]..sections[5]]);
        Assert.Contains(In("work", "notes"), output[sections[5]..]);
    }

    [Fact]
    public void Status_WithNothingKept_SaysNoneInEachSection_AndLeavesTheLastList()
    {
        var (output, _, _, session) = Run("ls\nstatus\n");

        // (registers, tags, saved peeks, macros, the hotlist and the spell files)
        Assert.Equal(6, output.Split('\n').Count(line => line == "  " + Lang.T("(none)")));
        // (ls made the last list: status only shows, and open 3 still takes a row of ls)
        Assert.Equal(4, session.LastList.Count);
    }

    [Fact]
    public void Status_InTheWindow_ColorsTheHeadings_TheNames_AndNone()
    {
        List<StyledLine> styled = [];
        var session = new ShellSession(new StringReader("reg note Buy ink\nstatus\n"), new StringWriter(), new StringWriter(),
            In("work"), false)
        { ShowStyledLine = styled.Add };

        Shell.Run(session);

        // (the headings in the color of the headings of help, the name of a row yellow and its value plain, "(none)" gray)
        Assert.Contains(styled, line => line.Text == Lang.T("Registers:") && line.Styles![0] == SyntaxStyle.Heading4);
        var row = Assert.Single(styled, line => line.Text.StartsWith("  $note", StringComparison.Ordinal));
        Assert.Equal(SyntaxStyle.Name, row.Styles![0]);
        Assert.Equal(SyntaxStyle.Name, row.Styles[4]);
        Assert.Equal(SyntaxStyle.None, row.Styles[^1]);
        Assert.Contains(styled, line => line.Text == "  " + Lang.T("(none)") && line.Styles![0] == SyntaxStyle.Comment);
    }

    [Fact]
    public void Status_ListsTheLanguages_AndTheSpellFiles()
    {
        var folder = Path.Combine(_data, ShellSession.SpellFolderName);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "en.utf-8.spl"), new SpellFileBuilder().Word("storm").Build());
        File.WriteAllBytes(Path.Combine(folder, "da.utf-8.spl"), new SpellFileBuilder().Word("storm").Build());
        File.WriteAllText(Path.Combine(folder, "en.utf-8.add"), "Anna\n");

        var (output, errors, _, _) = Run("status\n");

        Assert.Equal(string.Empty, errors);
        var languages = output[output.IndexOf(Lang.T("Languages:"), StringComparison.Ordinal)..];
        var spell = languages[languages.IndexOf(Lang.T("Spell files:"), StringComparison.Ordinal)..];
        languages = languages[..languages.IndexOf(Lang.T("Spell files:"), StringComparison.Ordinal)];
        // (English built in, and the language files next to the program, each with how much is translated)
        Assert.Contains(Lang.F("{0}, built in", "English"), languages);
        Assert.Contains("  de", languages);
        Assert.Matches(@"  de +Deutsch, \d+% translated, next to the program", languages);
        Assert.Contains(Lang.F("{0} (in use)", Lang.F("{0}, built in", "English")), languages);
        // (the folder, then each language with a spell file, any word list, and the languages of spelllang)
        Assert.Contains("  dir  " + folder, spell.ReplaceLineEndings(string.Empty));
        Assert.Matches(@"\n  da +da\.utf-8\.spl\n", spell);
        Assert.Matches(@"\n  en +" + System.Text.RegularExpressions.Regex.Escape(Lang.F("{0} (spelllang)", Lang.F("{0}, word list {1}", "en.utf-8.spl", "en.utf-8.add"))), spell);
    }

    [Fact]
    public void Status_WithAWordAfterIt_IsRefused()
    {
        var (_, errors, _, _) = Run("status tags\n");

        Assert.Contains(Lang.T("status takes nothing after it"), errors);
    }

    [Fact]
    public void ARowOfAListThatIsNotOfFiles_IsToldWhatTakesIt()
    {
        Run("peek plot.md 1-2\npeek save opening\n");
        // (nothing of it kept: no list shown in these shells)
        foreach (var command in new[] { "peek 1", "open 1", "info 1", "reg here #1" })
        {
            var (_, errors, _, _) = Run("peek saved\n" + command + "\n");
            Assert.Contains(Lang.F("No row {0}: peek saved lists windows (peek back {0} shows one)", "1"), errors);
        }

        CommandHistory.Clear();
        CommandHistory.Add("ls");
        Assert.Contains(Lang.F("No row {0}: again lists commands (again {0} runs one)", "1"), Run("again\nopen 1\n").Errors);
        // (the file changed is the last list, of one row)
        Assert.Contains(Lang.F("No row {0}: changes lists changes (undo takes back the newest)", "2"),
            Run("insert plot.md bottom x\nchanges\nopen 2\n").Errors);
    }

    [Fact]
    public void ARowOfTheLastList_IsTakenAsBefore_AlsoAfterAListThatIsNotOfFiles()
    {
        Run("peek plot.md 1-2\npeek save opening\n");

        var (_, errors, _, session) = Run("ls\npeek saved\nopen 4\n");

        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "plot.md"), session.LastList.Single().Path);
        // A list of files after it: told by that list again
        Assert.Contains(Lang.F("No row {0}: the last list has {1} rows", "9", 4), Run("peek saved\nls\nopen 9\n").Errors);
        Assert.Contains(Lang.F("No row {0}: no list has been shown", "1"), Run("open 1\n").Errors);
    }

    // What the window is told the last list is, at each prompt of a script of commands
    private List<string> ListsShown(string script)
    {
        List<string> lists = [];
        Shell.Run(new ShellSession(new StringReader(script), new StringWriter(), new StringWriter(), In("work"), true)
        {
            ShowList = lists.Add
        });
        return lists;
    }

    [Fact]
    public void TheLastList_IsToldAtEachPrompt()
    {
        Assert.Equal("list: none", ListsShown("pwd\n")[1]);
        Assert.Equal("list: ls work (4)", ListsShown("ls\n")[1]);
        Assert.StartsWith("list: ls notes (", ListsShown("ls notes\n")[1]);
        Assert.Equal("list: hot (1)", ListsShown("hot add notes\nhot\n")[2]);
        Assert.Equal("list: tag draft (2)", ListsShown("tag add plot.md draft\ntag add Ending.md draft\ntag draft\n")[3]);
        Assert.Equal("list: tags (2)", ListsShown("tags -f\n")[1]);
        Assert.StartsWith("list: recent (", ListsShown("recent\n")[1]);
        Assert.StartsWith("list: hist (", ListsShown("hist\n")[1]);
        // (a file a command worked on, and a directory made)
        Assert.Equal("list: plot.md", ListsShown("ls\npeek 4 1-2\n")[2]);
        Assert.Equal("list: scenes/", ListsShown("mkdir scenes\n")[1]);
    }

    [Fact]
    public void TheLastListTold_StaysAfterCommandsThatLeaveIt_AndAfterCd()
    {
        ListsShown("peek plot.md 1-2\npeek save opening\n");

        Assert.Equal(["list: none", .. Enumerable.Repeat("list: ls work (4)", 6)],
            ListsShown("ls\npeek saved\nstatus\ncd notes\npwd\nopen 99\n"));
    }

    [Fact]
    public void TheLastListTold_NeverHasWhatWasSearchedFor()
    {
        var lists = ListsShown("find -t Plot\nfind plot*\nhist filter plot\n");

        Assert.All(lists.Skip(1), list => Assert.DoesNotContain("plot", list, StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("list: find (", lists[1]);
    }

    [Theory]
    [InlineData("list: ls novel (9)", 80, " list: ls novel (9) ")]
    [InlineData("list: ls a-long-name-of-a-folder (9)", 50, " list: ls a-long-name-of-a… ")]
    [InlineData("list: ls novel (9)", 30, "")]
    [InlineData("", 80, "")]
    public void ListPart_IsCut_AndLeftOut_InANarrowWindow(string text, int columns, string shown)
    {
        Assert.Equal(shown, SplitWindow.ListPart(text, columns));
        Assert.True(TextMetrics.WidthOf(shown) <= columns - 22);
    }

    [Fact]
    public void ListPart_WideCharacters_FitTheRoom()
    {
        for (var columns = 30; columns < 80; columns++)
        {
            Assert.True(TextMetrics.WidthOf(SplitWindow.ListPart("list: ls 日本語の文字がここに並んでいます (9)", columns)) <= Math.Max(0, columns - 22));
        }
    }

    [Fact]
    public void ListLine_IsDrawnAtTheRightOfTheSeparator()
    {
        (Shell.Separator, Shell.ListLine) = (true, true);
        using var canvas = new AsciiCanvas.CellCanvas(60, 10);
        using var window = new SplitWindow(canvas);
        window.ShowList("list: recent (20)");
        window.ShowLines([]);
        Assert.Equal(new string('─', 39) + " list: recent (20) " + "──", RowOf(canvas, 8));
        // (a shorter one after it, and none when it is turned off: the line is drawn whole again)
        window.ShowList("list: none");
        window.ShowLines([]);
        Assert.Equal(new string('─', 46) + " list: none " + "──", RowOf(canvas, 8));
        Shell.ListLine = false;
        window.ShowLines([]);
        Assert.Equal(new string('─', 60), RowOf(canvas, 8));
    }

    [Fact]
    public void SeparatorInvert_AndInfoLineInvert_DrawTheRowsInverted_AndTheModeInItsColors()
    {
        (Shell.Separator, Shell.ListLine, Shell.InfoLine, Shell.Completion) = (true, true, Shell.DefaultInfoLine, true);
        using var canvas = new AsciiCanvas.CellCanvas(60, 10);
        using var window = new SplitWindow(canvas);
        window.ShowList("list: none");
        AsciiCanvas.Cell Cell(int x, int y)
        {
            var frame = new AsciiCanvas.CellGrid(1, 1);
            canvas.CopyFrame(frame);
            return frame[x, y];
        }

        bool Inverted(int x, int y) => (Cell(x, y).Style.Attributes & AsciiCanvas.CellAttributes.Reverse) != 0;
        try
        {
            // Off: the line of "─" and the info line as they are
            Shell.EditMode = Shell.PlainEditMode;
            window.ShowLines(["@ notes.md:3 | pb -- | & --", "~/novel"]);
            Assert.Equal('─', (char)Cell(0, 6).Rune.Value);
            Assert.False(Inverted(0, 6));
            Assert.False(Inverted(0, 7));
            // On: a bar of blanks with the list on it, and the whole row of the info line (to the last column), not the
            // path line
            (Shell.SeparatorInvert, Shell.InfoLineInvert) = (true, true);
            window.ShowLines(["@ notes.md:3 | pb -- | & --", "~/novel"]);
            Assert.Equal(new string(' ', 46) + " list: none", RowOf(canvas, 6));
            Assert.All(Enumerable.Range(0, 60), x => Assert.True(Inverted(x, 6)));
            Assert.Equal("@ notes.md:3 | pb -- | & --", RowOf(canvas, 7));
            Assert.All(Enumerable.Range(0, 60), x => Assert.True(Inverted(x, 7)));
            Assert.False(Inverted(0, 8));
            // (with the keys of Vim the mode keeps its colors, and the rest of the row is inverted)
            Shell.EditMode = Shell.VimEditMode;
            window.ShowLines(["@ notes.md:3 | pb -- | & --", "~/novel"]);
            Assert.StartsWith(" INSERT  @ notes.md:3", RowOf(canvas, 7));
            Assert.False(Inverted(1, 7));
            Assert.True(Inverted(8, 7));
            Assert.True(Inverted(9, 7));
            Assert.True(Inverted(59, 7));
            // (only the separator: the info line as it is)
            Shell.InfoLineInvert = false;
            window.ShowLines(["@ notes.md:3 | pb -- | & --", "~/novel"]);
            Assert.True(Inverted(0, 6));
            Assert.False(Inverted(9, 7));
            // The path line: the whole row, apart from the info line; also when it is the only line (no info line)
            Shell.PathLineInvert = true;
            window.ShowLines(["@ notes.md:3 | pb -- | & --", "~/novel"]);
            Assert.False(Inverted(9, 7));
            Assert.Equal("~/novel", RowOf(canvas, 8));
            Assert.All(Enumerable.Range(0, 60), x => Assert.True(Inverted(x, 8)));
            Shell.InfoLine = [];
            window.ShowLines(["~/novel"]);
            Assert.Equal("~/novel", RowOf(canvas, 8));
            Assert.All(Enumerable.Range(0, 60), x => Assert.True(Inverted(x, 8)));
            Shell.PathLineInvert = false;
            window.ShowLines(["~/novel"]);
            Assert.False(Inverted(0, 8));
        }
        finally
        {
            (Shell.SeparatorInvert, Shell.InfoLineInvert, Shell.PathLineInvert, Shell.InfoLine, Shell.ListLine) = (false, false, false, [], false);
            Shell.EditMode = Shell.DefaultEditMode;
        }
    }

    [Theory]
    [InlineData(7, 47, 53, 60, true, "│││││┃│")]
    [InlineData(10, 1, 10, 20, true, "┃┃┃┃┃│││││")]
    [InlineData(10, 11, 20, 20, false, "│││││┃┃┃┃┃")]
    [InlineData(10, 1, 10, 10, false, "")]
    [InlineData(2, 5, 6, 60, true, "")]
    [InlineData(3, 2, 99, 100, true, "│┃│")]
    [InlineData(3, 1, 99, 100, true, "┃┃│")]
    [InlineData(3, 2, 100, 100, false, "│┃┃")]
    [InlineData(4, 1, 1, 1, true, "┃┃┃│")]
    public void PeekBar_IsAsTheFile_WithAThumbForTheLinesShown(int rows, int first, int last, int count, bool below, string bar) =>
        // (one row before the end when the last line is not shown)
        Assert.Equal(bar, PeekBar.Of(rows, first, last, count, below));

    [Fact]
    public void PeekBar_TouchesAnEndOnlyWhenItIsShown_AndNeverMovesBack()
    {
        foreach (var rows in new[] { 3, 4, 7, 24 })
        {
            foreach (var count in new[] { 25, 30, 100, 5000, 2000000 })
            {
                var before = 0;
                for (var first = 1; first <= count - rows + 1; first += Math.Max(1, count / 400))
                {
                    var last = first + rows - 1;
                    var bar = PeekBar.Of(rows, first, last, count, last < count);
                    Assert.Equal(rows, bar.Length);
                    Assert.Equal(first == 1, bar[0] == PeekBar.Thumb);
                    Assert.Equal(last == count, bar[^1] == PeekBar.Thumb);
                    Assert.InRange(bar.IndexOf(PeekBar.Thumb), before, rows - 1);
                    before = bar.IndexOf(PeekBar.Thumb);
                }
            }
        }
    }

    [Fact]
    public void PeekBar_HasACharForEachRow_AndIsNotInTheText()
    {
        WrappingFile();
        foreach (var command in new[] { "peek wrap.md +5", "peek wrap.md 3-9", "peek wrap.md bottom", "peek wrap.md /15", "peek -w wrap.md +5" })
        {
            var (shown, _, output) = InWindow(command + "\n", (30, 40));
            var lines = shown.Where(line => line.Text.Contains("Line", StringComparison.Ordinal) && line.TextStart > 0).ToList();
            Assert.NotEmpty(lines);
            Assert.All(lines, line => Assert.Equal(line.RowCount(30, true), line.Bar.Length));
            Assert.Contains(PeekBar.Thumb, string.Concat(lines.Select(line => line.Bar)));
            Assert.DoesNotContain(PeekBar.Track, output + ShellRegisters.Peek);
            Assert.DoesNotContain(PeekBar.Thumb, output + ShellRegisters.Peek);
        }
    }

    [Fact]
    public void PeekBar_IsNotShown_ForTheWholeFile_PeekAll_OrTurnedOff()
    {
        LongFile();
        File.WriteAllText(In("work", "short.md"), "Line 1\nLine 2\nLine 3\nLine 4\n");
        Shell.Paging = false;
        Assert.All(InWindow("peek short.md\n", (80, 40)).Shown, line => Assert.Empty(line.Bar));
        Assert.All(InWindow("peek long.md all\n", (80, 40)).Shown, line => Assert.Empty(line.Bar));
        Shell.PeekBarShown = false;
        Assert.All(InWindow("peek long.md\n", (80, 40)).Shown, line => Assert.Empty(line.Bar));
        Shell.PeekBarShown = true;
        Assert.Contains(InWindow("peek long.md\n", (80, 40)).Shown, line => line.Bar.Length > 0);
    }

    [Fact]
    public void PeekBar_IsDrawnInTheMargin_AlsoBesideTheRowsOfALongLine_AndAMark()
    {
        using var canvas = new AsciiCanvas.CellCanvas(20, 10);
        using var window = new SplitWindow(canvas);
        window.ShowStyledLine(new StyledLine("  50  one two three four", 6, null) { Bar = "┃│" });
        window.ShowStyledLine(new StyledLine("> 51  five", 6, null) { Bar = "│" });
        window.ShowStyledLine(new StyledLine("  text", 2, null) { Bar = "│" });
        window.ShowStyledLine(new StyledLine("> text", 2, null) { Bar = "│" });
        canvas.Present();

        Assert.Equal("┃ 50  one two three", RowOf(canvas, 0).TrimEnd());
        Assert.Equal("│     four", RowOf(canvas, 1).TrimEnd());
        Assert.Equal("│>51  five", RowOf(canvas, 2).TrimEnd());
        Assert.Equal("│ text", RowOf(canvas, 3).TrimEnd());
        Assert.Equal("> text", RowOf(canvas, 4).TrimEnd());
        // (the mark of a line found magenta, beside the bar and without it, and the number after it plain)
        var magenta = SplitWindow.MarkStyle.Foreground;
        Assert.Equal((magenta, magenta), (canvas.GetCell(1, 2).Style.Foreground, canvas.GetCell(0, 4).Style.Foreground));
        Assert.NotEqual(magenta, canvas.GetCell(2, 2).Style.Foreground);
        Assert.NotEqual(magenta, canvas.GetCell(2, 4).Style.Foreground);
    }

    // A file of 30 lines, "storm" on 5, 7, 15 and 25
    private void FourStorms() => File.WriteAllText(In("work", "s.md"),
        string.Concat(Enumerable.Range(1, 30).Select(n => n is 5 or 7 or 15 or 25 ? "Line " + n + " storm\n" : "Line " + n + "\n")));

    // The numbers of the lines marked as other matches in the peek shown last
    private static List<int> MatchesOf(List<StyledLine> shown)
    {
        var start = shown.FindLastIndex(line => line.Text.StartsWith("-> ", StringComparison.Ordinal) ||
                                                line.Text.StartsWith("-^ ", StringComparison.Ordinal));
        return [.. shown.Skip(start).Where(line => line.Match)
            .Select(line => int.Parse(line.Text.Trim().Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture))];
    }

    [Theory]
    [InlineData("peek s.md /storm", "7,15,25")]
    [InlineData("peek s.md /storm\n/", "5,15,25")]
    [InlineData("peek s.md /storm\n.", "5,7,15,25")]
    [InlineData("peek s.md /storm\n+", "5,7,15,25")]
    [InlineData("peek s.md /storm\npeek all", "5,7,15,25")]
    [InlineData("peek -x s.md /st.rm$", "7,15,25")]
    [InlineData("find -t storm\npeek 1", "7,15,25")]
    [InlineData("peek s.md /storm\nchange s.md +7 calm\n.", "5,15,25")]
    [InlineData("peek s.md /storm\ninsert s.md +1 a storm\n.", "1,6,8,16,26")]
    [InlineData("peek s.md /storm\npeek s.md", "")]
    [InlineData("peek s.md /storm\npeek s.md\n.", "")]
    [InlineData("peek s.md /storm\npeek plot.md\npeek s.md bottom", "")]
    [InlineData("peek s.md /storm\npeek s.md /Line 2", "20,21,22,23,24,25,26,27,28,29")]
    [InlineData("peek s.md /storm\nrename s.md t.md\n.", "5,7,15,25")]
    [InlineData("set peeknumbers false\npeek s.md /storm", "")]
    public void ASearch_MarksTheOtherMatches_AsLongAsItIsOn(string script, string matches)
    {
        // (a window with room for the whole file)
        Shell.PeekLinesAuto = true;
        FourStorms();
        FileIo.SaveSettings();

        var (shown, _, output) = InWindow(script + "\n", (80, 60));

        Assert.Equal(matches, string.Join(',', MatchesOf(shown)));
        // (only the line found is marked in the text)
        Assert.All(shown.Where(line => line.Match), line => Assert.False(line.Text.StartsWith('>')));
        Assert.DoesNotContain("-- More", output);
    }

    [Fact]
    public void ASearch_MarksAgain_AfterAutopeek()
    {
        // (a window with room for the whole file)
        Shell.PeekLinesAuto = true;
        FourStorms();
        Shell.AutoPeek = true;

        var (shown, _, _) = InWindow("peek s.md /storm\nchange s.md +15 calm\n", (80, 60));

        Assert.Equal([5, 7, 25], MatchesOf(shown));
    }

    [Theory]
    [InlineData("/", "7")]
    [InlineData("/\n/", "15")]
    [InlineData("?", "25")]
    [InlineData("line 2\n/", "5")]
    [InlineData("line 20\n?", "15")]
    [InlineData("line 20\n/", "25")]
    [InlineData("+\nG\n/", "7")]
    [InlineData("insert s.md +1 new\n/", "6")]
    [InlineData("insert @ new\n/", "8")]
    [InlineData("/\ninsert @ a\n?", "7")]
    [InlineData("insert plot.md bottom x\n/", "7")]
    public void SearchAgain_GoesOnFromLine_WhereTheWorkIs(string script, string line)
    {
        FourStorms();

        var (output, _, _, _) = Run("peek s.md /storm\n" + script + "\necho at $line\n");

        Assert.Contains("\nat " + line + "\n", output);
    }

    [Fact]
    public void OtherMatches_AreDrawnGray_BesideTheBarAndWithoutIt()
    {
        using var canvas = new AsciiCanvas.CellCanvas(20, 10);
        using var window = new SplitWindow(canvas);
        window.ShowStyledLine(new StyledLine("  50  one two three four", 6, null) { Bar = "┃│", Match = true });
        window.ShowStyledLine(new StyledLine("  51  five", 6, null) { Match = true });
        window.ShowStyledLine(new StyledLine("> 52  six", 6, null) { Bar = "│", Match = true });
        canvas.Present();

        Assert.Equal(("┃>50  one two three", "│     four"), (RowOf(canvas, 0).TrimEnd(), RowOf(canvas, 1).TrimEnd()));
        Assert.Equal("> 51  five", RowOf(canvas, 2).TrimEnd());
        var gray = AsciiCanvas.CellColor.BrightBlack;
        Assert.Equal((gray, gray), (canvas.GetCell(1, 0).Style.Foreground, canvas.GetCell(0, 2).Style.Foreground));
        // (the line found stays magenta)
        Assert.Equal(SplitWindow.MarkStyle.Foreground, canvas.GetCell(1, 3).Style.Foreground);
    }

    [Fact]
    public void Words_InTheWindow_ColorsTheNumbers_AndNotAWordThatLooksLikeOne()
    {
        File.WriteAllText(In("work", "w.md"), "Take #2:6 text, and some more of it to fill the rows\n");

        var (shown, _, output) = InWindow("words -p w.md 1\n", (40, 30));

        // (what is colored of each row, the rest made blank)
        var colored = shown.Where(line => line.Text.StartsWith("  #", StringComparison.Ordinal))
            .Select(line => string.Concat(line.Text[2..].Select((c, i) => line.Styles![i] == SyntaxStyle.ListMarker ? c : ' '))).ToList();
        Assert.True(colored.Count > 1);
        Assert.Equal("#1:1       #2:6       #3:11", colored[0].TrimEnd());
        Assert.All(string.Join(' ', colored).Split(' ', StringSplitOptions.RemoveEmptyEntries),
            part => Assert.Matches(@"^#\d+:\d+$", part));
        // (the text is as before, in the window and without it)
        Assert.Contains("  #1:1 Take  #2:6 #2:6  #3:11 text,", output);
        Assert.Contains("  #1:1 Take  #2:6 #2:6  #3:11 text,", Run("words -p w.md 1\n").Output);
    }

    [Theory]
    [InlineData("words k.md 1 /keep", "found: #4")]
    [InlineData("words k.md 1 /KEEP*", "found: #4")]
    [InlineData("words k.md 1 /keep?", "none found")]
    [InlineData("words k.md 1 /*e", "found: #1 #3 #5 #6")]
    [InlineData("words k.md 1 /keeper's cot*", "found: #4-#5")]
    [InlineData("words k.md 1 \"/keeper's cot*\"", "found: #4-#5")]
    [InlineData("words k.md 1 /\"keeper's cot*\"", "found: #4-#5")]
    [InlineData("words k.md 1 /cottage keeper's", "none found")]
    [InlineData("words k.md 1 /storm", "none found")]
    [InlineData("words -p k.md 1 /(*", "found: #6")]
    [InlineData("words k.md 1 /(*", "none found")]
    [InlineData("words k.md +1 /keep", "found: #4")]
    [InlineData("peek k.md\nwords 1 /keep", "found: #4")]
    [InlineData("peek k.md\nwords /keep", "found: #4")]
    [InlineData("peek k.md\nwords -p /keep", "found: #4")]
    [InlineData("peek k.md\nwords @ /keep", "found: #4")]
    [InlineData("reg who keeper's cot*\nwords k.md 1 /$who", "found: #4-#5")]
    [InlineData("peek k.md /keep\nwords /", "found: #4")]
    [InlineData("peek k.md /keep\nwords @ /", "found: #4")]
    [InlineData("peek k.md /the*cot\nwords @ /", "found: #3-#5")]
    [InlineData("peek -x k.md /x*\nwords @ /", "none found")]
    [InlineData("peek -x k.md /c.tt\nwords @ /", "found: #5")]
    public void Words_WithAPhrase_TellTheWordsFound(string script, string told)
    {
        File.WriteAllText(In("work", "k.md"), "Take in the keeper's cottage (here)\n");

        var (output, errors, _, _) = Run(script + "\n");

        Assert.Equal(string.Empty, errors);
        Assert.Contains("6 words, " + told + "\n", output);
        // (with the markers too)
        Shell.Markers = true;
        Assert.Contains("<- 6 words, " + told + "\n", Run(script + "\n").Output);
    }

    // ---- 0.4.7: diff, two files compared as git diff compares them

    [Fact]
    public void Diff_TwoFiles_WritesTheLinesThatDiffer_AsAUnifiedDiff_AndChangesNothing()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nfour\n");
        File.WriteAllText(In("work", "b.md"), "one\n2\nfour\nfive\n");

        var (output, errors, _, session) = Run("diff a.md b.md\n");

        Assert.Equal(string.Empty, errors);
        Assert.Equal("--- a.md\n+++ b.md\n@@ -1,3 +1,4 @@\n one\n-two\n+2\n four\n+five\n" +
                     Lang.F("Changes: {0}, lines added: {1}, removed: {2}", 2, 2, 1) + "\n", output);
        // (only shows: the files and $file are as they were)
        Assert.Equal("one\ntwo\nfour\n", Text("a.md"));
        Assert.Equal("one\n2\nfour\nfive\n", Text("b.md"));
        Assert.Null(session.WorkedFile);
        // (a file whose name starts with "..", in the directory, by its name)
        File.WriteAllText(In("work", "..a.md"), "one\n");
        Assert.StartsWith("--- ..a.md\n", Run("diff ..a.md b.md\n").Output);
        // (the other way round: "-" and "+" change places; a file in another directory by its path from here)
        Directory.CreateDirectory(In("work", "old"));
        File.WriteAllText(In("work", "old", "a.md"), "one\ntwo\nfour\n");
        Assert.StartsWith("--- b.md\n+++ " + Path.Combine("old", "a.md") + "\n@@ -1,4 +1,3 @@\n one\n-2\n+two\n four\n-five\n" +
                          Lang.F("Changes: {0}, lines added: {1}, removed: {2}", 2, 1, 2), Run("diff b.md old/a.md\n").Output);
    }

    [Fact]
    public void Diff_FilesTheSame_AreTold_AndMinusW_LeavesBlankSpaceOut()
    {
        File.WriteAllText(In("work", "a.md"), "if (x)\n    y = 1;\n");
        File.WriteAllText(In("work", "b.md"), "if  (x)\n\ty = 1;  \n");

        Assert.Equal(Lang.T("The files are the same") + "\n", Run("diff a.md a.md\n").Output);
        // (-w on files with no blank space that differs: the same, with no word of blank space)
        Assert.Equal(Lang.T("The files are the same") + "\n", Run("diff -w a.md a.md\n").Output);
        Assert.Contains("-    y = 1;", Run("diff a.md b.md\n").Output);
        Assert.Equal(Lang.T("The files are the same, except for blank space") + "\n", Run("diff -w a.md b.md\n").Output);
        // (as git diff -w: all blank space is left out, also between words)
        File.WriteAllText(In("work", "c.md"), "if(x)\ny=1;\n");
        Assert.Equal(Lang.T("The files are the same, except for blank space") + "\n", Run("diff -w a.md c.md\n").Output);
        // (a change besides the blank space: shown, and told that blank space is not compared)
        File.WriteAllText(In("work", "b.md"), "if  (x)\n\ty = 2;\n");
        var output = Run("diff -w a.md b.md\n").Output;
        Assert.Contains("-    y = 1;\n+\ty = 2;\n", output);
        Assert.EndsWith(Lang.T("Blank space is not compared (-w)") + "\n", output);
    }

    [Fact]
    public void Diff_TellsWhatTheLinesDoNot_LineEndings_Encodings_AndALineBreakAtTheEnd()
    {
        File.WriteAllText(In("work", "lf.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "crlf.md"), "one\r\ntwo\r\n");
        File.WriteAllText(In("work", "bom.md"), "one\ntwo\n", new System.Text.UTF8Encoding(true));
        File.WriteAllText(In("work", "end.md"), "one\ntwo");

        Assert.Equal(Lang.T("The lines are the same") + "\n" + Lang.F("Line endings: {0} in {1}, {2} in {3}", "LF", "lf.md", "CRLF", "crlf.md") + "\n",
            Run("diff lf.md crlf.md\n").Output);
        Assert.Contains(Lang.F("Encodings: {0} in {1}, {2} in {3}", "UTF-8", "lf.md", "UTF-8 (BOM)", "bom.md"), Run("diff lf.md bom.md\n").Output);
        Assert.Contains(Lang.F("No line break at the end of {0}", "end.md"), Run("diff lf.md end.md\n").Output);
        Assert.Contains(Lang.F("No line break at the end of {0}", "end.md"), Run("diff end.md lf.md\n").Output);
    }

    [Fact]
    public void Diff_Alone_ComparesTheFileOfTheBuffer_WithTheBuffer()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");

        Assert.Contains(DialogText.NoBuffer, Run("diff\n").Errors);
        var (output, errors, _, _) = Run("buffer a.md\ninsert $buffer bottom three\ndiff\n", yes: true);

        Assert.Equal(string.Empty, errors);
        Assert.Contains("--- a.md\n+++ $buffer\n@@ -1,2 +1,3 @@\n one\n two\n+three\n", output);
        Assert.Contains(Lang.T("$buffer has no file yet: diff old.md new.md compares two files"), Run("drop\nbuffer new\ndiff\n", yes: true).Errors);
    }

    [Fact]
    public void Diff_TakesRows_AndRefusesWhatIsNotTwoFiles()
    {
        Directory.CreateDirectory(In("work", "cmp"));
        File.WriteAllText(In("work", "cmp", "a.md"), "one\n");
        File.WriteAllText(In("work", "cmp", "b.md"), "two\n");
        File.WriteAllText(In("work", "a.md"), "one\n");
        File.WriteAllText(In("work", "b.md"), "two\n");
        Directory.CreateDirectory(In("work", "Draft"));

        // (rows of the last list: ls cmp lists a.md and b.md)
        Assert.Contains("--- " + Path.Combine("cmp", "a.md") + "\n+++ " + Path.Combine("cmp", "b.md") + "\n", Run("ls cmp\ndiff 1 2\n").Output);
        var usage = Lang.T("diff takes two files, or nothing for the file of $buffer and the buffer: diff old.md new.md");
        Assert.Contains(usage, Run("diff a.md\n").Errors);
        Assert.Contains(usage, Run("diff a.md b.md c.md\n").Errors);
        Assert.Contains(usage, Run("diff -x a.md\n").Errors);
        Assert.Contains(Lang.F("{0} is a directory: {1} works on a file", In("work", "Draft"), "diff"), Run("diff a.md Draft\n").Errors);
        Assert.NotEqual(string.Empty, Run("diff a.md gone.md\n").Errors);
        // (Tab: the files, and -w first)
        Assert.Equal("diff plot.md", Tab(Completion(), "diff plo"));
        Assert.Equal("diff a.md plot.md", Tab(Completion(), "diff a.md plo"));
        Assert.Equal("diff -w plot.md", Tab(Completion(), "diff -w plo"));
        Assert.Equal("diff -w", Tab(Completion(), "diff -"));
    }

    [UnixFact]
    public void Diff_OnLinuxAndMacOS_NamesAFileWithALineBreakOnOneLine_AndTellsALinkThatIsGone()
    {
        Directory.CreateDirectory(In("work", "nl"));
        File.WriteAllText(In("work", "nl", "a\nb.md"), "one\n");
        File.WriteAllText(In("work", "nl", "c.md"), "two\n");

        // (the name with the line break, a row of ls, is one line of the diff)
        Assert.Contains("--- " + Path.Combine("nl", "a?b.md") + "\n+++ " + Path.Combine("nl", "c.md") + "\n", Run("ls nl\ndiff 1 2\n").Output);
        // (the file of the buffer made a link to a file that is gone: told as not there, write makes it again)
        File.WriteAllText(In("work", "s.md"), "one\n");
        Run("buffer s.md\n");
        File.Delete(In("work", "s.md"));
        File.CreateSymbolicLink(In("work", "s.md"), In("work", "gone.md"));
        Assert.Contains(Lang.F("{0} is not there: write makes it again from $buffer", In("work", "s.md")), Run("diff\n").Errors);
    }

    [UnixFact]
    public void Status_OnLinux_NamesTheSpellFilesAsTheyAre()
    {
        var folder = Path.Combine(_data, ShellSession.SpellFolderName);
        Directory.CreateDirectory(folder);
        // (a file system that tells EN from en: on macOS it usually does not)
        File.WriteAllText(Path.Combine(folder, "case.txt"), string.Empty);
        if (File.Exists(Path.Combine(folder, "CASE.txt"))) return;
        File.WriteAllBytes(Path.Combine(folder, "EN.utf-8.spl"), new SpellFileBuilder().Word("storm").Build());
        File.WriteAllText(Path.Combine(folder, "EN.utf-8.add"), "Anna\n");

        var output = Run("status\n").Output;

        Assert.Matches(@"\n  en +EN\.utf-8\.spl, word list EN\.utf-8\.add", output);
    }

    [Fact]
    public void Diff_InTheWindow_IsInTheColorsOfADiff()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "b.md"), "one\n2\n");
        List<StyledLine> styled = [];
        var session = new ShellSession(new StringReader("diff a.md b.md\n"), new StringWriter(), new StringWriter(), In("work"), false)
        { ShowStyledLine = styled.Add };

        Shell.Run(session);

        Assert.Equal(SyntaxStyle.DiffFile, Assert.Single(styled, line => line.Text == "--- a.md").Styles![0]);
        Assert.Equal(SyntaxStyle.DiffPart, Assert.Single(styled, line => line.Text.StartsWith("@@", StringComparison.Ordinal)).Styles![0]);
        Assert.Equal(SyntaxStyle.DiffRemoved, Assert.Single(styled, line => line.Text == "-two").Styles![0]);
        Assert.Equal(SyntaxStyle.DiffAdded, Assert.Single(styled, line => line.Text == "+2").Styles![0]);
        // (a tab is blanks up to the next tab stop in the window, as in a peek, with the style of the line)
        File.WriteAllText(In("work", "t.md"), "one\n\tx\n");
        styled.Clear();
        session = new ShellSession(new StringReader("diff a.md t.md\n"), new StringWriter(), new StringWriter(), In("work"), true)
        { ShowStyledLine = styled.Add };
        Shell.Run(session);
        var tabbed = Assert.Single(styled, line => line.Text.StartsWith("+ ", StringComparison.Ordinal));
        Assert.Equal("+" + new string(' ', Shell.TabSpaces - 1) + "x", tabbed.Text);
        Assert.All(tabbed.Styles!, style => Assert.Equal(SyntaxStyle.DiffAdded, style));
    }

    // ---- 0.4.6: format, an HTML, CSS or XML file formatted

    private const string Unformatted = "<div><p>One</p><ul><li>a</li><li>b</li></ul></div>\n";

    [Fact]
    public void Format_AsksFirst_FormatsTheFile_AndUndoPutsItBack()
    {
        File.WriteAllText(In("work", "page.html"), Unformatted);
        // (not asked in a script: no, and nothing changes)
        var (_, notAsked, _, _) = Run("format page.html\n");
        Assert.Matches(@"\d+ of \d+ lines of page\.html change: format it\?", notAsked);
        Assert.Equal(Unformatted, File.ReadAllText(In("work", "page.html")));
        // (yes: formatted, two spaces for each level; then already formatted; undo puts it back)
        var (output, _, _, _) = Run("format page.html\nformat page.html\n", yes: true);
        var formatted = File.ReadAllText(In("work", "page.html"));
        Assert.Contains("\n  <p>One</p>\n", formatted);
        Assert.Contains("\n    <li>a</li>\n", formatted);
        Assert.Equal(Unformatted.Replace(" ", string.Empty).Replace("\n", string.Empty),
            formatted.Replace(" ", string.Empty).Replace("\n", string.Empty));
        Assert.Contains(Lang.F("{0}: formatted", In("work", "page.html")), output);
        Assert.Contains(Lang.F("{0}: already formatted", In("work", "page.html")), output);
        File.WriteAllText(In("work", "page.html"), Unformatted);
        Run("format page.html\nundo\n", yes: true);
        Assert.Equal(Unformatted, File.ReadAllText(In("work", "page.html")));
    }

    // A reader of lines that runs something before it gives a line: a file changed while a question is open
    private sealed class ReaderThatChanges(string[] lines, int at, Action change) : TextReader
    {
        private int _next;

        public override string? ReadLine()
        {
            if (_next == at) change();
            return _next < lines.Length ? lines[_next++] : null;
        }
    }

    [Fact]
    public void Format_DoesNotWriteOverAChange_MadeWhileAsked_AndNoChangesNothing()
    {
        File.WriteAllText(In("work", "page.html"), Unformatted);
        // (no: told, and the last list and $file stay as they were)
        var (output, _, _, _) = Run("words plot.md 1\nformat page.html\necho $file\n");
        Assert.Contains(Lang.T("Nothing was changed"), output);
        Assert.EndsWith(In("work", "plot.md") + "\n", output);
        // (the file changed in another program before the answer: not written over)
        var errors = new StringWriter();
        Shell.Run(new ShellSession(new ReaderThatChanges(["format page.html", "y"], 1,
            () => File.WriteAllText(In("work", "page.html"), "<p>Changed</p>\n")), new StringWriter(), errors, In("work"), true));
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing written (run format again)", In("work", "page.html")), errors.ToString());
        Assert.Equal("<p>Changed</p>\n", File.ReadAllText(In("work", "page.html")));
    }

    [Fact]
    public void Format_CountsTheLinesTakenOut_AndLeavesAFileOfBlankSpace()
    {
        // (only blank lines go: still lines that change)
        File.WriteAllText(In("work", "c.css"), "a {\n  color: red;\n}\n\n\n\nb {\n  color: blue;\n}\n");
        var asked = Run("format c.css\n").Errors;
        Assert.Matches(@"[1-9]\d* of \d+ lines of c\.css change", asked);
        // A file of blank space: already formatted, and not written empty
        File.WriteAllText(In("work", "blank.html"), "  \n\n");
        Assert.Contains(Lang.F("{0}: already formatted", In("work", "blank.html")), Run("format blank.html\n", yes: true).Output);
        Assert.Equal("  \n\n", File.ReadAllText(In("work", "blank.html")));
        // $file formatted: its lines are numbered anew, so there is no $line
        File.WriteAllText(In("work", "page.html"), Unformatted);
        Assert.Contains(Lang.F("{0} has no line yet: line 3 sets one", "page.html"), Run("words page.html 1\nformat\np\n", yes: true).Errors);
    }

    [Fact]
    public void Format_TakesFileOrRow_KeepsTheLineEndings_AndTellsWhatItCannotFormat()
    {
        // $file, CSS, and CRLF kept
        File.WriteAllText(In("work", "site.css"), "a,b>c{color:red;margin:0 auto}\r\n");
        Run("words site.css 1\nformat\n", yes: true);
        var css = File.ReadAllText(In("work", "site.css"));
        Assert.Contains("color: red;", css);
        Assert.Contains("\r\n", css);
        Assert.DoesNotContain("\r\r", css);
        Assert.DoesNotMatch("[^\r]\n", css);
        // Not HTML, CSS or XML; a block never closed; no file
        Assert.Contains(Lang.F("{0}: only HTML, CSS and XML files can be formatted (.html, .css, .xml, .svg ...)", "plot.md"),
            Run("format plot.md\n").Errors);
        File.WriteAllText(In("work", "bad.xml"), "<a><b></a>\n");
        Assert.Contains(Lang.F("{0} is not formatted: {1}", In("work", "bad.xml"), string.Empty), Run("format bad.xml\n", yes: true).Errors);
        Assert.Equal("<a><b></a>\n", File.ReadAllText(In("work", "bad.xml")));
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), Run("format\n").Errors);
        Assert.Contains(Lang.T("Give one file: format page.html"), Run("format a.html b.html\n").Errors);
    }

    [Fact]
    public void Format_TellsWhyAFileIsNotFormatted_InWordsOfTheLanguage()
    {
        // Each reason, as the shell tells it, and the file left as it was
        (string Name, string Text, string Why)[] cases =
        [
            ("a.html", "<div>\n<pre>one\n", Lang.F("<{0}> is never closed (line {1})", "pre", 2)),
            ("b.html", "<p>One</p>\n<a href=x", Lang.F("The file ends inside a tag (line {0})", 2)),
            ("c.html", "<p>One</p>\n<a href=\"x", Lang.F("A quote is never closed (line {0})", 2)),
            ("d.html", string.Concat(Enumerable.Repeat("<div>", 600)), Lang.F("Nested too deep to be formatted (line {0})", 1)),
            ("a.css", "a{color:red;}\nb{color:blue;\n", Lang.F("A block is never closed: \"{0}\" is missing (line {1})", "}", 2)),
            ("b.css", "a{color:red;}\n}\n", Lang.F("\"{0}\" has no block to close (line {1})", "}", 2)),
            ("c.css", "a{color:rgb(1,2;}\n", Lang.F("\"{0}\" is never closed (line {1})", "rgb(", 1)),
            ("d.css", "a{color:red;}\n/* open\n", Lang.F("A comment is never closed (line {0})", 2)),
            ("e.css", "a{\ncontent:\"x\n}\n", Lang.F("A string is not closed on the line where it starts (line {0})", 2)),
            ("a.xml", "<a>\n<b>&</b></a>\n", Lang.F("A bare \"{0}\": write \"{1}\" for an ampersand (line {2})", "&", "&amp;", 2)),
            ("b.xml", "<a>\n<b>&nbsp;</b></a>\n", Lang.F("The entity \"{0}\" is not declared (line {1})", "&nbsp;", 2)),
            ("c.svg", string.Concat(Enumerable.Repeat("<g>", 600)), Lang.F("Nested too deep to be formatted (line {0})", 1))
        ];
        foreach (var (name, text, why) in cases)
        {
            File.WriteAllText(In("work", name), text);
            Assert.Contains(Lang.F("{0} is not formatted: {1}", In("work", name), why), Run("format " + name + "\n", yes: true).Errors);
            Assert.Equal(text, File.ReadAllText(In("work", name)));
        }

        // (XML that is not well-formed: what the XML reader says, which is not translated, with the line)
        File.WriteAllText(In("work", "bad.xml"), "<a>\n  <b>\n</a>\n");
        var errors = Run("format bad.xml\n", yes: true).Errors;
        Assert.Contains(Lang.F("{0} is not formatted: {1}", In("work", "bad.xml"), string.Empty), errors);
        Assert.EndsWith("(line 3)\n", errors);
    }

    [Fact]
    public void Format_NamesTheFileOfTheBuffer_AsTheBuffer_AndLeavesAFileOfBlankSpace_UnderAnyKind()
    {
        File.WriteAllText(In("work", "p.html"), Unformatted);
        var asked = Run("buffer p.html\nformat $buffer\n").Errors;
        Assert.Matches(@"\d+ of \d+ lines of \$buffer change: format it\?", asked);
        Assert.DoesNotContain("$buffer.html", asked);
        // (XML of blank space alone is not well-formed, but is left as it is before it is read)
        File.WriteAllText(In("work", "blank.xml"), " \n");
        var (output, errors, _, _) = Run("format blank.xml\n", yes: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0}: already formatted", In("work", "blank.xml")), output);
        Assert.Equal(" \n", File.ReadAllText(In("work", "blank.xml")));
    }

    // ---- 0.4.6: spell, the words not in the dictionaries

    // A spell file of a few words, as en (and another language, xx), in the folder of the spell files, and a file with
    // words that are not in it: in the text, and in code, an address and inline code, which are not checked
    private void WriteSpelling()
    {
        var folder = Path.Combine(_data, ShellSession.SpellFolderName);
        Directory.CreateDirectory(folder);
        var builder = new SpellFileBuilder();
        foreach (var word in new[] { "the", "storm", "came", "at", "night", "see", "and", "here", "all", "good", "words" })
        {
            builder.Word(word);
        }

        File.WriteAllBytes(Path.Combine(folder, "en.utf-8.spl"), builder.Build());
        File.WriteAllBytes(Path.Combine(folder, "xx.utf-8.spl"), new SpellFileBuilder().Word("stomr").Build());
        File.WriteAllText(In("work", "m.md"),
            "# The stomr\nThe storm came at nigth.\n```\nqqq zzz\n```\nSee https://exampel.com and `codde` here.\nAll good words.\n");
    }

    private const string SpellFile = "words m.md 1\n";

    [Fact]
    public void Spell_ListsTheWordsNotInTheDictionary_WithSuggestions_AndNotCodeOrAddresses()
    {
        WriteSpelling();
        var (output, errors, _, _) = Run(SpellFile + "spell\n");
        Assert.Equal(string.Empty, errors);
        // (the row, the line and the number of the word as words shows it, the word and the suggestions)
        Assert.Contains("  1  1 #2  stomr  storm\n", output);
        Assert.Contains("  2  2 #5  nigth  night\n", output);
        foreach (var word in new[] { "qqq", "exampel", "codde" }) Assert.DoesNotContain(word, output);
        Assert.Contains(Lang.F("{0} misspelled words in {1} ({2}): spell 1 fixes row 1, spell -a goes through them", 2, "m.md", "en"), output);
        // A file given, and one with every word in the dictionary
        File.WriteAllText(In("work", "ok.md"), "All good words.\n");
        Assert.Contains(Lang.F("No misspelled words in {0} ({1})", "ok.md", "en"), Run("spell ok.md\n").Output);
        // Told: no file, a directory, no spell file
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), Run("spell\n").Errors);
        Assert.Contains(Lang.F("{0} is a directory: {1} works on a file", In("work", "Draft"), "spell"), Run("spell Draft\n").Errors);
        File.Delete(Path.Combine(_data, ShellSession.SpellFolderName, "en.utf-8.spl"));
        Assert.Contains(Lang.F("The spell files are in {0}: copy the .utf-8.spl files there from the Vim spell file archive, {1}",
            Path.Combine(_data, ShellSession.SpellFolderName), "https://ftp.nluug.nl/pub/vim/runtime/spell/"), Run(SpellFile + "spell\n").Errors);
    }

    [Fact]
    public void Spell_ARowOfTheList_ChangesTheWord_WithASuggestion_AsAStepOfUndo()
    {
        WriteSpelling();
        var (_, errors, _, _) = Run(SpellFile + "spell\nspell 2 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith("# The stomr\nThe storm came at night.\n", File.ReadAllText(In("work", "m.md")));
        // (asked: the first answer, with yes; the row done is told when asked again)
        // (asked: the first answer, with yes; the row changed is told when asked again, and after undo it is fixed again)
        var (_, again, _, _) = Run(SpellFile + "spell\nspell 1\nspell 1\nundo\n", yes: true);
        Assert.Contains(Lang.F("{0} is not in line {1} now: run spell again to check the file as it is now", "stomr", 1), again);
        Assert.StartsWith("# The stomr\n", File.ReadAllText(In("work", "m.md")));
        Assert.Equal(string.Empty, Run(SpellFile + "spell\nspell 1 1\nundo\nspell 1 1\n").Errors);
        Assert.StartsWith("# The storm\n", File.ReadAllText(In("work", "m.md")));
        WriteSpelling();
        // A suggestion that is not there; a word changed since the list
        Assert.Contains(Lang.F("No suggestion {0}: {1} has {2}", 9, "stomr", 1), Run(SpellFile + "spell\nspell 1 9\n").Errors);
        var moved = Run(SpellFile + "spell\nword m.md 1 2 replace Storm\nspell 1 1\n").Errors;
        Assert.Contains(Lang.F("{0} is not in line {1} now: run spell again to check the file as it is now", "stomr", 1), moved);
        // (a row of another list is a file: spell 3 after ls checks the file of row 3)
        WriteSpelling();
        Assert.Contains(Lang.F("1 misspelled word in {0} ({1}): spell 1 fixes it", "Ending.md", "en"), Run(SpellFile + "spell\nls\nspell 3\n").Output);
    }

    [Fact]
    public void Spell_NeverChangesAnotherWord_ThanTheOneOfTheRow()
    {
        WriteSpelling();
        string Told(string word, int line) => Lang.F("{0} is not in line {1} now: run spell again to check the file as it is now", word, line);
        // (lines put in above: the line of the row is another line now)
        File.WriteAllText(In("work", "m.md"), "came nigth\nthe\n");
        Assert.Contains(Told("nigth", 1), Run(SpellFile + "spell\ninsert m.md top nigth at the top\nspell 1 1\n").Errors);
        Assert.Equal("nigth at the top\ncame nigth\nthe\n", File.ReadAllText(In("work", "m.md")));
        // (a row fixed twice: the second time is told, and the other row of the same word is not changed)
        File.WriteAllText(In("work", "m.md"), "nigth came nigth\n");
        Assert.Contains(Told("nigth", 1), Run(SpellFile + "spell\nspell 2 1\nspell 2 1\n").Errors);
        Assert.Equal("nigth came night\n", File.ReadAllText(In("work", "m.md")));
        // (the word changed by hand, also to a longer word that starts with it)
        File.WriteAllText(In("work", "m.md"), "came nigth\n");
        Assert.Contains(Told("nigth", 1), Run(SpellFile + "spell\nword m.md 1 2 replace nigthly\nspell 1 1\n").Errors);
        Assert.Equal("came nigthly\n", File.ReadAllText(In("work", "m.md")));
    }

    [Fact]
    public void Spell_TheKeysOfTheQuestion_AreNeverASuggestion_AndAFixMovesAt()
    {
        // (a suggestion "a" and "add": the key a and the word add still add the word, the key s skips)
        var folder = Path.Combine(_data, ShellSession.SpellFolderName);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "en.utf-8.spl"), new SpellFileBuilder().Word("a").Word("add").Word("s").Word("sat").Build());
        File.WriteAllText(In("work", "m.md"), "aa ad sa\n");
        Run("words m.md 1\nspell\nspell 1\na\nspell 2\nadd\nspell 3\ns\n", terminal: true);
        Assert.Equal("aa ad sa\n", File.ReadAllText(In("work", "m.md")));
        Assert.Equal("aa\nad\n", File.ReadAllText(Path.Combine(folder, "en.utf-8.add")));
        // (a word changed: @ is the line, as after word; p shows it)
        File.WriteAllText(In("work", "plot.md"), "one\n");
        File.WriteAllText(In("work", "m.md"), "x\nsa sat\n");
        Assert.EndsWith("  2  s sat\n", Run("words plot.md 1\nspell m.md\nspell 1 1\np\n").Output);
    }

    [Fact]
    public void Spell_AfterUndo_FixesTheOtherWordsOfTheLine_KeepsTheApostrophe_AndTellsAFileGone()
    {
        WriteSpelling();
        // (undo puts the line back: the next word of the line is where it was found)
        File.WriteAllText(In("work", "m.md"), "tthe nigth stomr\n");
        Assert.Equal(string.Empty, Run(SpellFile + "spell\nspell 1 1\nundo\nspell 2 1\n").Errors);
        Assert.Equal("tthe night stomr\n", File.ReadAllText(In("work", "m.md")));
        // (two words fixed, then one undo, which takes back the second: the third word is found where it is)
        File.WriteAllText(In("work", "m.md"), "stoorm nigght caame\n");
        Assert.Equal(string.Empty, Run(SpellFile + "spell\nspell 1 1\nspell 2 1\nundo\nspell 3 1\n").Errors);
        Assert.Equal("storm nigght came\n", File.ReadAllText(In("work", "m.md")));
        // (the apostrophe typed is kept: the dictionary has the plain one)
        var folder = Path.Combine(_data, ShellSession.SpellFolderName);
        File.WriteAllBytes(Path.Combine(folder, "en.utf-8.spl"), new SpellFileBuilder().Word("don't").Word("see").Word("it").MidWord("'").Build());
        File.WriteAllText(In("work", "m.md"), "I donn’t see it\n");
        Run(SpellFile + "spell\nspell 1 1\n");
        Assert.Equal("I don’t see it\n", File.ReadAllText(In("work", "m.md")));
        // (the file of the list moved since)
        File.WriteAllText(In("work", "m.md"), "nigth\n");
        Assert.Contains(Lang.F("{0} is not there now: run spell again to check the file as it is now", In("work", "m.md")),
            Run(SpellFile + "spell\nmove m.md Draft\nspell 1 1\n", yes: true).Errors);
    }

    [Fact]
    public void Spell_AWordChanged_MovesTheOtherWordsOfTheLine_AndAWordAddedIsDone()
    {
        WriteSpelling();
        File.WriteAllText(In("work", "m.md"), "tthe storm came at nigth\n");
        var (_, errors, _, _) = Run(SpellFile + "spell\nspell 1 1\nspell 2 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("the storm came at night\n", File.ReadAllText(In("work", "m.md")));
        // (a word added: the other rows with it are done)
        File.WriteAllText(In("work", "m.md"), "nigth and nigth\n");
        Assert.Contains(Lang.F("Row {0} is done: the word is no longer misspelled", 2),
            Run(SpellFile + "spell\nspell add nigth\nspell 2 1\n").Errors);
    }

    [Fact]
    public void Spell_TheListEnds_WhenAnotherListIsShown_AndAPeekWithoutASpellFileIsQuiet()
    {
        WriteSpelling();
        var before = File.ReadAllText(In("work", "m.md"));
        // (ls, then a command on one file: spell 2 1 is no row of the list of spell, and changes nothing)
        Assert.Contains(Lang.T("No list of spell: run spell first, then spell 3 1 fixes row 3"),
            Run(SpellFile + "spell\nls\npeek plot.md\nspell 2 1\n").Errors);
        Assert.Equal(before, File.ReadAllText(In("work", "m.md")));
        // A language without its spell file after spell: the peek shows the file, with no error
        FileIo.SaveSettings();
        try
        {
            var (_, session, _) = InWindow(SpellFile + "spell\nset spelllang de\npeek m.md\nprint 1\n", (80, 30));
            Assert.Equal(0, session.Failures);
            Assert.Contains(Lang.F("Spell file not found: {0}", Path.Combine(_data, ShellSession.SpellFolderName, "de.utf-8.spl")),
                Run(SpellFile + "spell de\n").Errors);
        }
        finally
        {
            Shell.SpellLanguages = Shell.DefaultSpellLanguages;
        }

        // set spelllang takes the names as spell writes them; a file named add or off: the command
        Run("set spelllang EN, xx\n");
        Assert.Equal("en,xx", Shell.SpellLanguages);
        Shell.SpellLanguages = Shell.DefaultSpellLanguages;
        File.WriteAllText(In("work", "add"), "x\n");
        Assert.Contains(Lang.F("{0} added to the word list", "stomr"), Run("spell add stomr\n").Output);
    }

    [Fact]
    public void Spell_DoesNotCheckTags_ScriptsStyles_OrTheArgumentsOfTypst()
    {
        WriteSpelling();
        File.WriteAllText(In("work", "h.md"), "All <span class=\"zzqq\">good</span> wordz\n");
        File.WriteAllText(In("work", "x.html"),
            "<p>All good wordz</p>\n<script>\nvar qqq = 1;\n</script>\n<style>p { color: zzqq; }</style>\n<p>here</p>\n");
        File.WriteAllText(In("work", "t.typ"), "#set text(lang: \"zz\")\n#emph(zzqq: 1)[good wordz]\n");
        foreach (var file in new[] { "h.md", "x.html", "t.typ" })
        {
            var output = Run("spell " + file + "\n").Output;
            Assert.Contains(Lang.F("1 misspelled word in {0} ({1}): spell 1 fixes it", file, "en"), output);
            Assert.Contains("  wordz  ", output);
        }
    }

    [Fact]
    public void Spell_GoesThroughTheWords_OneAtATime_AndOneUndoTakesThemAllBack()
    {
        WriteSpelling();
        var before = File.ReadAllText(In("work", "m.md"));
        // (asked, and answered with the first suggestion: told on the error output, as a question in a script is)
        var (output, _, _, _) = Run(SpellFile + "spell -a\n", yes: true);
        Assert.StartsWith("# The storm\nThe storm came at night.\n", File.ReadAllText(In("work", "m.md")));
        Assert.Contains(Lang.F("Spelling: {0} changed, {1} added, {2} skipped", 2, 0, 0), output);
        Run(SpellFile + "spell -a\n", yes: true);
        Run("undo\n");
        // (not asked, in a script without yes: nothing changed, and it stops)
        File.WriteAllText(In("work", "m.md"), before);
        Run(SpellFile + "spell -a\n");
        Assert.Equal(before, File.ReadAllText(In("work", "m.md")));
    }

    [Fact]
    public void Spell_AddsAWord_ToTheWordList_AndTheLanguagesAreTheSetting()
    {
        WriteSpelling();
        var (output, errors, _, _) = Run(SpellFile + "spell add stomr\nspell\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0} added to the word list", "stomr"), output);
        Assert.Equal("stomr\n", File.ReadAllText(Path.Combine(_data, ShellSession.SpellFolderName, "en.utf-8.add")));
        Assert.DoesNotContain("  stomr  ", output);
        Assert.Contains(Lang.T("Give one word: spell add Anna"), Run("spell add\n").Errors);
        // (an option spell does not take: the usage, not a file named -x)
        Assert.Contains(Lang.T("Give a file, a row of the list, or what to do: spell, spell notes.md, spell 3, spell -a, spell add Anna, spell off"),
            Run("spell -x\n").Errors);
        // (a file of that name is the file)
        File.WriteAllText(In("work", "-notes.md"), "All good words.\n");
        Assert.Contains(Lang.F("No misspelled words in {0} ({1})", "-notes.md", "en"), Run("spell -notes.md\n").Output);
        // (print typed without blanks, as peek: print% +1 is print % +1)
        Assert.EndsWith("  1  Plot\n", Run("words plot.md 1\nprint%+1\n").Output);
        // "spell xx": the languages, kept in the setting spelllang
        try
        {
            output = Run(SpellFile + "spell xx\n").Output;
            Assert.Contains("  1  1 #1  The", output);
            Assert.Equal("xx", Shell.SpellLanguages);
            Assert.Equal("xx", FileIo.ParseSettings(SettingsFileText())["spelllang"]);
        }
        finally
        {
            Shell.SpellLanguages = Shell.DefaultSpellLanguages;
        }
    }

    [Fact]
    public void Spell_MarksTheWords_InThePeeksOfTheFile_UntilOffOrAnotherFile()
    {
        WriteSpelling();
        var (shown, _, _) = InWindow(SpellFile + "spell\npeek m.md\n", (80, 30));
        string Marked(StyledLine line) =>
            string.Concat(line.Text[line.TextStart..].Select((c, i) => line.Styles?[i] == SyntaxStyle.Misspelled ? c : '|')).Trim('|');
        Assert.Equal("stomr", Marked(shown.Last(line => line.Text.EndsWith("# The stomr", StringComparison.Ordinal))));
        Assert.Equal("nigth", Marked(shown.Last(line => line.Text.EndsWith("came at nigth.", StringComparison.Ordinal))));
        Assert.Equal(string.Empty, Marked(shown.Last(line => line.Text.EndsWith("`codde` here.", StringComparison.Ordinal))));
        // (print too)
        (shown, _, _) = InWindow(SpellFile + "spell\nprint 1\n", (80, 30));
        Assert.Equal("stomr", Marked(shown.Last(line => line.Text.EndsWith("# The stomr", StringComparison.Ordinal))));
        // spell off, and a peek of another file: none
        foreach (var script in new[] { "spell\nspell off\npeek m.md\n", "spell\npeek plot.md\npeek m.md\n" })
        {
            (shown, _, _) = InWindow(SpellFile + script, (80, 30));
            Assert.Equal(string.Empty, Marked(shown.Last(line => line.Text.EndsWith("# The stomr", StringComparison.Ordinal))));
        }
    }

    // ---- 0.4.6: what a search found, in color in the lines of a peek and of print

    // The parts of each line of a file (by its number) in the color of a match, in the lines shown last for that line
    private static Dictionary<int, string> MatchesShown(List<StyledLine> shown) =>
        shown.Where(line => System.Text.RegularExpressions.Regex.IsMatch(line.Text, @"^[ >]\s*\d+  "))
            .GroupBy(line => int.Parse(line.Text[1..].TrimStart().Split(' ')[0]))
            .ToDictionary(group => group.Key, group =>
            {
                var line = group.Last();
                return line.Styles is null
                    ? string.Empty
                    : string.Concat(line.Text[line.TextStart..].Select((c, i) => line.Styles[i] == SyntaxStyle.Match ? c : '|')).Trim('|');
            });

    private void WriteStorm() =>
        File.WriteAllText(In("work", "storm.md"), "# The storm\nCalm sea\nThe storm came, a STORM at night\nNo night\n");

    [Fact]
    public void ASearch_InTheWindow_ColorsWhatItFound_InEveryLineOfThePeek()
    {
        WriteStorm();
        var (shown, _, _) = InWindow("peek storm.md /storm\n", (80, 30));
        var found = MatchesShown(shown);
        // (over the colors of a heading too; every match of a line, in any letter case; a line without one plain)
        Assert.Equal("storm", found[1]);
        Assert.Equal("storm|||||||||STORM", found[3]);
        Assert.Equal(string.Empty, found[2]);
        Assert.Equal(string.Empty, found[4]);
        // (the rest of the heading keeps the color of a heading)
        var heading = shown.Last(line => line.Text.EndsWith("# The storm", StringComparison.Ordinal));
        Assert.Equal(SyntaxStyle.Heading1, heading.Styles![0]);
        // The text is the same: only the window colors it
        Assert.Contains(shown, line => line.Text == ">  3  The storm came, a STORM at night" || line.Text.EndsWith("3  The storm came, a STORM at night"));
        // A wildcard: the whole part it matched; shown again (.), still in color
        (shown, _, _) = InWindow("peek storm.md /storm*night\n.\n", (80, 30));
        Assert.Equal("storm came, a STORM at night", MatchesShown(shown)[3]);
        // A regular expression (-x)
        (shown, _, _) = InWindow("peek -x storm.md /st.rm\n", (80, 30));
        Assert.Equal("storm|||||||||STORM", MatchesShown(shown)[3]);
        // A peek without a search: none
        (shown, _, _) = InWindow("peek storm.md\n", (80, 30));
        Assert.All(MatchesShown(shown).Values, Assert.Empty);
    }

    [Fact]
    public void ASearch_IsColored_WithSyntaxColorsOff_AndNotWithTheBlankSpaceShown()
    {
        WriteStorm();
        Shell.SyntaxColors = false;
        try
        {
            var (shown, _, _) = InWindow("peek storm.md /storm\n", (80, 30));
            Assert.Equal("storm", MatchesShown(shown)[1]);
        }
        finally
        {
            Shell.SyntaxColors = Shell.DefaultSyntaxColors;
        }

        // (peek -w: the marks gray, and the text without other colors)
        var (blanks, _, _) = InWindow("peek storm.md /storm\npeek -w\n", (80, 30));
        var marked = blanks.Where(line => line.Text.Contains("storm", StringComparison.OrdinalIgnoreCase) && line.Text.EndsWith('$')).ToList();
        Assert.NotEmpty(marked);
        Assert.All(marked, line => Assert.DoesNotContain(SyntaxStyle.Match, line.Styles ?? []));
    }

    [Fact]
    public void PrintAText_InTheWindow_ColorsWhatItFound()
    {
        WriteStorm();
        var (shown, _, _) = InWindow("words storm.md 1\nprint /storm\np/night\n", (80, 30));
        var lines = shown.Where(line => line.Text.Contains("  3  ", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal("storm|||||||||STORM", MatchesShown([lines[0]])[3]);
        Assert.Equal("night", MatchesShown([lines[1]])[3]);
        // (print of lines, not a search: none)
        (shown, _, _) = InWindow("words storm.md 1\nprint 1-4\n", (80, 30));
        Assert.All(MatchesShown(shown).Values, Assert.Empty);
    }

    [Fact]
    public void Words_WithAPhrase_InTheWindow_ColorsTheWords_AndNotTheNumbers()
    {
        File.WriteAllText(In("work", "k.md"), "Take in the keeper's cottage, keeper's and more of it\n");

        var (shown, _, _) = InWindow("words k.md 1 /keep*\n", (40, 30));

        var rows = shown.Where(line => line.Text.StartsWith("  #", StringComparison.Ordinal)).ToList();
        Assert.True(rows.Count > 1);
        var found = string.Concat(rows.Select(line =>
            string.Concat(line.Text[2..].Select((c, i) => line.Styles![i] == SyntaxStyle.Match ? c : ' ')) + " "));
        Assert.Equal(["keeper's", "keeper's"], found.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        // (after a change by word the words are numbered again, without the color)
        (shown, _, _) = InWindow("words k.md 1 /keep*\nword k.md 1 1 replace Bring\n", (200, 30));
        Assert.DoesNotContain(SyntaxStyle.Match, shown.Last(line => line.Text.StartsWith("  #", StringComparison.Ordinal)).Styles!);
    }

    [Fact]
    public void Words_WithAPhrase_WithoutASearchOrALine_AreTold()
    {
        Assert.Contains(Lang.T("Nothing searched yet: peek notes.md /storm"), Run("words plot.md 1 /\n").Errors);
        Assert.Contains(Lang.T("Give a file and a line: words notes.md 12"), Run("words plot.md /storm\n").Errors);
        // (a path stays a path: by "/" in it, or a file that is there)
        Assert.Contains(Lang.F("Not found: {0}", string.Empty).Trim(), Run("words /no/such.md 1\n").Errors);
        // (a phrase that takes long to match is none, and nothing goes wrong)
        File.WriteAllText(In("work", "a.md"), new string('a', 5000) + "\n");
        var (output, errors, _, _) = Run("words a.md 1 /*a*a*a*a*a*a*b\n");
        Assert.Contains("1 word, none found", output);
        Assert.Equal(string.Empty, errors);
    }

    [UnixFact]
    public void Words_AFileByItsFullPath_IsTheFile_WithAPhraseToo()
    {
        File.WriteAllText(In("work", "k.md"), "the keeper\n");

        Assert.Contains("2 words, found: #2", Run("words " + In("work", "k.md") + " 1 /keep\n").Output);
        Assert.Contains("2 words\n", Run("words " + In("work", "k.md") + " 1\n").Output);
    }

    // A terminal without a window: what "input" shows after "..", the markers on
    private string Typed(string script)
    {
        Shell.Markers = true;
        return Run(script, terminal: true).Output;
    }

    [Theory]
    [InlineData("input n.md bottom\nA\nB\n..\n", "  29  Line 29\n  30  Line 30\n  31  A\n  32  B\n<- lines 13-32 of 32")]
    [InlineData("a n.md +10\nA\n.. \n", "-> n.md\n   1  Line 1\n")]
    [InlineData("a n.md +15\nA\nB\n..\n", "-^ n.md\n   6  Line 6\n   7  Line 7\n")]
    [InlineData("a n.md +15\nA\nB\n..\n", "  14  Line 14\n  15  A\n  16  B\n  17  Line 15\n")]
    [InlineData("i n.md\nA\n..\n", "-> n.md\n   1  A\n   2  Line 1")]
    [InlineData("a n.md +10 Text\n\nB\n..\n", "   8  Line 8\n   9  Line 9\n  10  Text\n  11  B\n")]
    [InlineData("c n.md 10-12\nA\n..\n", "   8  Line 8\n   9  Line 9\n  10  A\n  11  Line 13\n")]
    [InlineData("c n.md 10-12\n..\n", "   8  Line 8\n   9  Line 9\n  10  Line 10\n")]
    [InlineData("input n.md +10\n..\n", "   8  Line 8\n   9  Line 9\n  10  Line 10\n")]
    [InlineData("input n.md +10\nA\nB\n.d\n..\n", "   8  Line 8\n   9  Line 9\n  10  A\n  11  Line 10\n")]
    public void InputEndedWithTwoDots_PeeksTheLinesTyped(string script, string shown)
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 30).Select(n => "Line " + n + "\n")));

        var output = Typed(script);

        Assert.Contains(shown, output);
        Assert.DoesNotContain("..", File.ReadAllText(In("work", "n.md")));
    }

    [Fact]
    public void InputEndedWithTwoDots_IsThePeekToGoOnFrom_AndLeavesLineAndTheLastList()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 30).Select(n => "Line " + n + "\n")));

        var (output, errors, _, session) = Run("peek plot.md\na n.md +20\nA\nB\n..\necho at $line of $file\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains("at 21 of " + In("work", "n.md"), output);
        Assert.Equal((In("work", "n.md"), 20), (session.LastList.Single().Path, session.LastList.Single().At?.Line));
        Assert.Contains("\nA\nB\n", ShellRegisters.Peek);
        (output, _, _, _) = Run("a n.md +20\nA\n..\n+\n", terminal: true);
        Assert.Contains("19  ", output[output.LastIndexOf("put in", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void InputEndedWithTwoDots_WithAutopeek_IsShownOnce()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Shell.AutoPeek = true;
        Shell.Markers = true;

        var (output, _, _, _) = Run("peek n.md\ninput n.md bottom\nA\n..\n", terminal: true);

        Assert.Equal(2, output.Split("-> n.md").Length - 1);
        Assert.DoesNotContain(Lang.F("{0} (peek again)", "n.md"), output);
    }

    // The rows above and below the lines typed ("NEW"), in what the last peek shows in a window
    private static (int Above, int Typed, int Below) RowsAround(List<StyledLine> shown, int width)
    {
        // (the lines of the file, not the markers)
        shown = [.. shown.Where(line => line.Text.Contains("Line ", StringComparison.Ordinal))];
        var last = shown.FindLastIndex(line => line.Text.Contains("NEW", StringComparison.Ordinal));
        Assert.True(last >= 0);
        var first = last;
        while (first > 0 && shown[first - 1].Text.Contains("NEW", StringComparison.Ordinal)) first--;
        return (RowsOf(shown[..first], width), RowsOf(shown[first..(last + 1)], width), RowsOf(shown[(last + 1)..], width));
    }

    [Theory]
    [InlineData(false, "auto")]
    [InlineData(false, "9")]
    [InlineData(true, "auto")]
    [InlineData(true, "12")]
    public void InputEndedWithTwoDots_HasTheLinesTypedInTheMiddle_AlsoWhenLinesWrap(bool wraps, string peekLines)
    {
        FileIo.SaveSettings();
        var more = wraps ? string.Concat(Enumerable.Repeat(" word", 21)) : string.Empty;
        foreach (var height in (int[])[18, 25, 40])
        {
            foreach (var count in (int[])[1, 2, 3, 4])
            {
                File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + more + "\n")));
                var typed = string.Concat(Enumerable.Range(1, count).Select(n => "NEW Line " + n + "\n"));

                var (shown, _, _) = InWindow("set peeklines " + peekLines + "\na n.md +100\n" + typed + "..\n", (80, height));

                var (above, rows, below) = RowsAround(shown, 80);
                Assert.Equal(count, rows);
                // (a line that wraps takes two rows: it is above when the window is nearer the middle with it)
                Assert.True(Math.Abs(below - above) <= (wraps ? 2 : 1), height + " " + count + ": " + above + " " + below);
                Assert.True(below >= above - (wraps ? 1 : 0), height + " " + count + ": " + above + " " + below);
                if (peekLines == "9") Assert.Equal(9, above + rows + below);
            }
        }
    }

    [Theory]
    // At the top, and at the end: the window is full
    [InlineData("i n.md", 0)]
    [InlineData("a n.md +2", 1)]
    [InlineData("a n.md", -1)]
    [InlineData("a n.md +200", -1)]
    public void InputEndedWithTwoDots_NearTheEndsOfTheFile_FillsTheWindow(string command, int above)
    {
        Shell.PeekLinesAuto = true;
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + "\n")));
        var middle = RowsAround(InWindow("a n.md +100\nNEW Line x\n..\n", (80, 25)).Shown, 80);
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + "\n")));

        var rows = RowsAround(InWindow(command + "\nNEW Line x\n..\n", (80, 25)).Shown, 80);

        Assert.Equal(middle.Above + middle.Below, rows.Above + rows.Below);
        if (above >= 0) Assert.Equal(above, rows.Above);
        else Assert.InRange(rows.Below, 0, 1);
    }

    [Theory]
    [InlineData("c n.md 100-101\nNEW Line 1\nNEW Line 2\nNEW Line 3\n..\n", 3)]
    [InlineData("a n.md +100 NEW Line 1\n\nNEW Line 2\n..\n", 2)]
    [InlineData("input n.md +100\nNEW Line 1\nNEW Line 2\nNEW Line 3\n.d\n..\n", 2)]
    public void InputEndedWithTwoDots_InTheOtherCommands_HasTheLinesInTheMiddle(string script, int count)
    {
        Shell.PeekLinesAuto = true;
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + "\n")));

        var (above, rows, below) = RowsAround(InWindow(script, (80, 25)).Shown, 80);

        Assert.Equal(count, rows);
        Assert.InRange(below - above, 0, 1);
    }

    [Fact]
    public void InputEndedWithTwoDots_MoreLinesThanFit_ShowsTheLast()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        var (shown, _, output) = InWindow("input n.md bottom\n" + string.Concat(Enumerable.Range(1, 40).Select(n => "Line " + n + "\n")) + "..\n", (80, 20));

        Assert.EndsWith("Line 40", shown.Last(line => line.Text.Contains("Line ", StringComparison.Ordinal)).Text);
        Assert.InRange(RowsOf(shown, 80), 5, 15);
        Assert.DoesNotContain("-- More", output);
    }

    [Fact]
    public void TwoDots_InAScriptOrAPipe_AreText_AndThreeAlways()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "script.txt"), "input n.md bottom\n..\n.\n");

        Run("input n.md bottom\n..\n.\n");
        Assert.Equal("one\n..\n", Text("n.md"));
        Run("run script.txt\n", terminal: true);
        Assert.Equal("one\n..\n..\n", Text("n.md"));
        Run("input n.md bottom\n...\n ..\n.\ninsert n.md bottom ..\n", terminal: true);
        Assert.Equal("one\n..\n..\n...\n ..\n..\n", Text("n.md"));
    }

    [Theory]
    [InlineData(true, "one\n..\n")]
    [InlineData(false, "one\n")]
    public void TwoDots_Pasted_AreText(bool pasted, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var session = new ShellSession(new StringReader("input n.md bottom\n..\n.\n"), new StringWriter(), new StringWriter(), In("work"), true)
        {
            KeyPasted = () => pasted
        };

        Shell.Run(session);

        Assert.Equal(text, Text("n.md"));
    }

    [Fact]
    public void TwoDots_AtALineBroughtBack_EndAndPeek_AndALineThatIsThemStays()
    {
        // (get: the line left as it was; Ctrl+U takes the text at the prompt away)
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var output = new StringWriter();
        Shell.Markers = true;
        AtLineEditor("get n.md 2-3<CR><C-u>..<CR>exit<CR>", output);
        Assert.Equal("one\ntwo\nthree\n", Text("n.md"));
        Assert.Contains("-> n.md", output.ToString());
        // (.e: the line typed stays, and input ends)
        AtLineEditor("input n.md bottom<CR>four<CR>.e<CR><C-u>..<CR>exit<CR>", output);
        Assert.Equal("one\ntwo\nthree\nfour\n", Text("n.md"));
        // (Enter on a line that is ".." in the file keeps it, and input goes on)
        File.WriteAllText(In("work", "n.md"), "..\n");
        AtLineEditor("input -e n.md +1<CR><CR>X<CR>.<CR>exit<CR>");
        Assert.Equal("..\nX\n", Text("n.md"));
    }

    // ---- 0.4.1: findings of the third review

    // The line editor with keys that are pasted or typed, until they end
    private void AtLineEditorPasted(string keys, bool pasted) => AtLineEditorPasted(keys, _ => pasted);

    // (which keys come from a paste, by the number of the key, from 1)
    private void AtLineEditorPasted(string keys, Func<int, bool> pasted)
    {
        var read = 0;
        var queue = new Queue<ConsoleKeyInfo>(LineKeys(keys));
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), true)
        {
            KeyPasted = () => pasted(read)
        };
        session.ReadLinesWith(() =>
        {
            read++;
            return queue.Dequeue();
        }, () => 80);
        Shell.Run(session);
    }

    [Theory]
    [InlineData("reg w two words\na n.md bottom say $w, ok\n.\n", "one\nsay two words, ok\n")]
    [InlineData("reg w two words\na n.md bottom $w\n.\n", "one\ntwo words\n")]
    [InlineData("reg q say \"hi\"\ninput n.md bottom $q\n.\n", "one\nsay \"hi\"\n")]
    [InlineData("reg w two words\npeek n.md\ni @ $w\n.\n", "two words\none\n")]
    [InlineData("reg w two words\ninsert n.md bottom say $w, ok\n", "one\nsay two words, ok\n")]
    public void InputWithAText_PutsTheValuesInAsTheyAre(string script, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        Run(script);

        Assert.Equal(text, Text("n.md"));
    }

    [Theory]
    [InlineData("a n.md bottom .\nmkdir oops\n.\n", "one\n.\nmkdir oops\n")]
    [InlineData("a n.md bottom ..\nmkdir oops\n.\n", "one\n..\nmkdir oops\n")]
    [InlineData("a n.md bottom .u\nmkdir oops\n.\n", "one\n.u\nmkdir oops\n")]
    public void InputWithAText_ThatIsADot_InAScript_IsText(string script, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run(script);
        Assert.Equal(text, Text("n.md"));

        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "script.txt"), script);
        Run("run script.txt\n", terminal: true);
        Assert.Equal(text, Text("n.md"));
        Assert.False(Directory.Exists(In("work", "oops")));
    }

    [Theory]
    [InlineData("a n.md bottom first<CR>second<CR>.<CR>exit<CR>", "one\nfirst\nsecond\n")]
    [InlineData("a n.md bottom first<CR>.<CR>exit<CR>", "one\nfirst\n")]
    [InlineData("a n.md bottom .<CR>second<CR>.<CR>exit<CR>", "one\n.\nsecond\n")]
    public void InputWithAText_Pasted_IsALine_AsInAScript(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        AtLineEditorPasted(keys, true);

        Assert.Equal(text, Text("n.md"));
    }

    [Theory]
    [InlineData("A<CR>..<Esc>omkdir ran<CR>.<CR>", "one\nA\n..\nmkdir ran\n")]
    [InlineData("A<CR>.<Esc>omkdir ran<CR>.<CR>", "one\nA\n.\nmkdir ran\n")]
    [InlineData("A<CR>..<Esc>Omkdir ran<CR>.<CR>", "one\nA\nmkdir ran\n..\n")]
    [InlineData("A<CR>..<Esc>k<CR>.<CR>", "one\nA\n..\n")]
    [InlineData("A<CR>..<CR>", "one\nA\n")]
    public void InputDots_WithTheKeysOfVim_EndOnlyWithEnter(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        AtLineEditor("a n.md bottom<CR>" + keys + "exit<CR>");

        Assert.Equal(text, Text("n.md"));
        Assert.False(Directory.Exists(In("work", "ran")));
    }

    [Fact]
    public void InputWithAText_WithoutLineEditing_IsPutIn_AtTheEndOfTheInput()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");

        Run("a n.md bottom hi\n", terminal: true);

        Assert.Equal("one\nhi\n", Text("n.md"));
    }

    [Fact]
    public void InputWithAText_AFileNamedAsALine_IsThatFile_AsBefore()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "+12"), "a\n");

        Run("peek n.md\ninput +12 bottom\nText\n.\n");

        Assert.Equal(("one\n", "a\nText\n"), (Text("n.md"), Text("+12")));
    }

    [Theory]
    [InlineData("reg k old keep\nwords n.md 1 /the $k\n", "found: #2-#4")]
    [InlineData("reg k old keep\nwords n.md 1 /$k\n", "found: #3-#4")]
    [InlineData("reg f n.md\nwords $f 1 /the $f\n", "none found")]
    public void Words_APhraseWithARegister_IsAsTyped(string script, string told)
    {
        File.WriteAllText(In("work", "n.md"), "in the old keep now\n");

        Assert.Contains("5 words, " + told, Run(script).Output);
    }

    [LinksFact]
    public void ALinkToAFile_IsEditedAndUndone_AsTheFile()
    {
        File.WriteAllText(In("work", "real.md"), "one\ntwo\n");
        File.CreateSymbolicLink(In("work", "link.md"), "real.md");
        var (_, errors, _, _) = Run("file link.md\nchange +1 ONE\nundo\n");
        Assert.Empty(errors);
        Assert.Equal("one\ntwo\n", Text("real.md"));
        Assert.NotNull(new FileInfo(In("work", "link.md")).LinkTarget);
    }

    [Fact]
    public void Buffer_LockedByAnotherProgram_CountsAsChanged()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("buffer n.md\n");
        var buffer = Buffers.Of(Buffers.Main)!;
        Assert.False(Buffers.HasChanges(buffer));
        // (on Linux and macOS a lock keeps only .NET programs out, which this is)
        using (File.Open(buffer.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.True(Buffers.HasChanges(buffer));
        }
    }

    // A script in a window, with peeklines auto, and how many times a page waited for a key
    private (List<StyledLine> Shown, string Output, int Pauses) InAutoWindow(string script, (int Width, int Height) size, bool markers = true)
    {
        (Shell.PeekLines, Shell.PeekLinesAuto, Shell.PeekEnter, Shell.Markers) = (Shell.DefaultPeekLines, true, true, markers);
        List<StyledLine> shown = [];
        var output = new StringWriter();
        var pauses = 0;
        var session = new ShellSession(new StringReader(script), output, new StringWriter(), In("work"), true)
        {
            WindowSize = () => size,
            ReadKey = () =>
            {
                pauses++;
                output.WriteLine("(pause)");
                return new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false);
            },
            ShowStyledLine = line =>
            {
                shown.Add(line);
                output.WriteLine(line.Text);
            }
        };
        try
        {
            Shell.Run(session);
        }
        finally
        {
            Shell.PeekLinesAuto = false;
        }

        return (shown, output.ToString().Replace("\r\n", "\n"), pauses);
    }

    [Fact]
    public void AutoPeek_AfterALongOutput_HasAPageForItself_AfterAPause()
    {
        LongFile();
        Shell.AutoPeek = true;
        // (the message with the path takes most of the rows of so narrow a window)
        var message = (In("work", "long.md") + ": line 3 changed").Length / 14 + 1;
        var (_, output, pauses) = InAutoWindow("peek long.md\nchange long.md +3 CHANGED\n", (14, message + 8));
        Assert.Equal(1, pauses);
        var after = output[output.LastIndexOf("(pause)", StringComparison.Ordinal)..];
        Assert.Contains("CHANGED", after);
        Assert.InRange(after.Split('\n').Count(line => line.Contains("  Line ", StringComparison.Ordinal)), message - 4, message + 4);
    }

    [Fact]
    public void Peek_InAWindowOfFourRows_IsNotPaged()
    {
        LongFile();
        Assert.Equal(0, InAutoWindow("peek long.md\n", (80, 4)).Pauses);
    }

    [Fact]
    public void PeekHeight_StartsFromTheHeightShown()
    {
        LongFile();
        // (20 lines asked for, room for fewer: 5 fewer than those shown)
        var (first, _, _) = InWindow("peek long.md\n", (80, 12));
        var (both, _, _) = InWindow("peek long.md\npeek -= 2\n", (80, 12));
        Assert.Equal(RowsOf(first, 80) * 2 - 2, RowsOf(both, 80));
    }

    [Fact]
    public void Enter_AfterAPeekOfOneLine_SkipsNoLine()
    {
        LongFile();
        (Shell.PeekLines, Shell.PeekEnter) = (5, true);
        var (shown, _, _) = InWindow("peek long.md 5-5\n\n", (80, 30));
        Assert.Contains(shown, line => line.Text.EndsWith("Line 6", StringComparison.Ordinal));
    }

    [Fact]
    public void Enter_AfterPeekAllOfANewFile_TellsTheEnd()
    {
        LongFile();
        var (shown, _, output) = InWindow("peek long.md all\n\n", (80, 90));
        Assert.Equal(60, RowsOf(shown, 80));
        Assert.Contains(Lang.F("The end of {0}", "long.md"), output);
    }

    [Fact]
    public void ASearch_FollowsARenamedFile()
    {
        FourStorms();
        // (after rename, $file is the file renamed, and $line its line 5: "/" goes on from there)
        var (output, errors, _, _) = Run("peek s.md /storm\nrename s.md t.md\n/\necho at $line\n");
        Assert.Empty(errors);
        Assert.Contains("at 7", output);
    }

    [Fact]
    public void APeekMovedInAScript_IsAsHighAsPeekLines_AlsoAfterAWindowAsHighAsTheRoom()
    {
        LongFile();
        File.WriteAllText(In("work", "script.txt"), "peek +\n");
        foreach (var height in new[] { 30, 50 })
        {
            Shell.Paging = false;
            try
            {
                InAutoWindow("peek long.md\nrun script.txt\n", (80, height));
            }
            finally
            {
                Shell.Paging = true;
            }

            Assert.Equal(15, ShellRegisters.Peek!.Split('\n').Length);
        }
    }

    [Fact]
    public void APeekWithLinesMistyped_LeavesTheMarksOfTheSearch()
    {
        FourStorms();
        var (shown, _, _) = InWindow("peek s.md /storm\npeek s.md 5-3\n+\n", (80, 30));
        Assert.Contains(7, MatchesOf(shown));
        Assert.True(InWindow("peek s.md /storm\npeek s.md 5-3\n.\n", (80, 30)).Shown.Count(line => line.Match) >= 4);
    }

    [Fact]
    public void Peek_MovedOnAcrossLine100_CountsTheRowsWithTheNumbersAsWideAsTheyAre()
    {
        // (24 chars fit beside a number of two digits, and take two rows beside one of three)
        var line = new string('x', 24) + "\n";
        File.WriteAllText(In("work", "wide.md"), string.Concat(Enumerable.Repeat(line, 120)));
        var (shown, _, pauses) = InAutoWindow("input wide.md +70\n" + string.Concat(Enumerable.Repeat(line, 36)) + "..\n", (30, 20));
        Assert.Equal(0, pauses);
        Assert.Contains(shown, row => row.Text.StartsWith("  105  ", StringComparison.Ordinal));
        Assert.True(shown.Count(row => row.Text.Contains('x')) <= 9);
    }

    [Fact]
    public void PeekHeight_AfterARestart_StartsFromTheRoom()
    {
        LongFile();
        var (shown, _, _) = InAutoWindow("peek long.md\n", (80, 40));
        var rows = RowsOf(shown, 80);
        (shown, _, _) = InAutoWindow("peek -= 4\n", (80, 40));
        Assert.Equal(rows - 4, RowsOf(shown, 80));
        InAutoWindow("peek long.md\n", (80, 40));
        InAutoWindow("peek save kept\n", (80, 40));
        Assert.Equal(rows, PeekMarks.Saved.Single(saved => saved.Name == "kept").Window.Count);
    }

    [Fact]
    public void APeekOfAHeightInRows_IsThatAfterARestart()
    {
        WrappingFile();
        var (shown, _, _) = InWindow("peek wrap.md\npeek = 5\n", (30, 40));
        var (again, _, _) = InWindow(".\n", (30, 40));
        Assert.Equal(5, RowsOf(again, 30));
        Assert.True(RowsOf(shown, 30) > 5);
        // (in the buffer of the list: an older Beeline skips a name it does not know)
        Assert.Contains(File.ReadAllLines(PeekMarks.FilePath), line => line.StartsWith("*=\t", StringComparison.Ordinal));
    }

    [Fact]
    public void SearchAgain_GoesOnFromARowOfFind()
    {
        FourStorms();
        var (output, errors, _, _) = Run("find -t storm\npeek 1\n/\necho at $line\n");
        Assert.Empty(errors);
        Assert.Contains("at 7", output);
    }

    [Fact]
    public void PeekAtTheEndOfTheNumbers_MovesOn()
    {
        LongFile();
        var (shown, _, _) = InWindow("peek long.md +1 2147483647\n+\n", (80, 90));
        Assert.Contains(shown, line => line.Text.EndsWith("Line 60", StringComparison.Ordinal));
        shown = InAutoWindow("peek long.md +1 2147483647\n+\n", (80, 20)).Shown;
        Assert.Equal(2, shown.Count(line => line.Text.EndsWith("  Line 2", StringComparison.Ordinal)));
        Assert.Single(shown, line => line.Text.EndsWith("  Line 1", StringComparison.Ordinal));
    }

    [Fact]
    public void ACutLastLine_WithoutMarkers_IsToldByWhereTheLinesAre()
    {
        File.WriteAllText(In("work", "cut.md"), "Line 1\n" + string.Concat(Enumerable.Repeat("Line ", 200)));
        Assert.Contains("(lines 1-2 of 2)", InAutoWindow("peek cut.md\n", (30, 12), false).Output);
    }

    [Fact]
    public void PeekBlanks_OfALineOfManyTabs_IsNotSlow()
    {
        var line = new string('\t', 60_000);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotNull(StyledLine.BlanksMarked("", line, 4, true).Styles);
        Assert.Equal(240_000, StyledLine.Of("", line, TextMetrics.TabsAsBlanks(line, 4), new SyntaxStyle[60_000], 4).Styles!.Length);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 3_000);
    }

    [Theory]
    [InlineData("\U0001F468‍\U0001F469‍\U0001F467", 6)]
    [InlineData("\U0001F1E9\U0001F1F0", 2)]
    [InlineData("1️⃣", 1)]
    [InlineData("é", 1)]
    [InlineData("日本", 4)]
    [InlineData("क्षि", 3)]
    public void TheWidthOfAText_IsTheCellsTheWindowWritesItOn(string text, int cells)
    {
        Assert.Equal(cells, TextMetrics.WidthOf(text));
        Assert.Equal(AsciiCanvas.CharWidth.Of(text), TextMetrics.WidthOf(text));
    }

    [Fact]
    public void RowsOfWideChars_AreCountedAsTheWindowBreaksThem()
    {
        // (a wide char that has one cell left goes on the next row)
        Assert.Equal(3, new StyledLine("日本語日本", 0, null).RowCount(5, false));
    }

    [Fact]
    public void Input_EndedWithTwoDots_LeavesTheLastListAsInputLeftIt()
    {
        Assert.Equal(ListsShown("ls\ninput plot.md bottom\nA line\n.\npwd\n")[^1], ListsShown("ls\ninput plot.md bottom\nA line\n..\npwd\n")[^1]);
        Assert.Equal(ListsShown("ls\ninput plot.md bottom\n.\npwd\n")[^1], ListsShown("ls\ninput plot.md bottom\n..\npwd\n")[^1]);
    }

    [Fact]
    public void TheTitle_OfADirectoryWithControlCharacters_IsOnOneLine()
    {
        Assert.Equal("Beeline – a?[31m?b?c", SplitWindow.TitleOf("a\u001b[31m\nb\tc"));
    }

    [Fact]
    public void Forget_AfterAgain_LetsARowBeOneOfTheLastList()
    {
        CommandHistory.Clear();
        CommandHistory.Add("ls");
        var (_, errors, _, _) = Run("ls\nagain\nforget\nopen 9\n", yes: true);
        Assert.Contains(Lang.F("No row {0}: the last list has {1} rows", 9, 4), errors);
    }

    [Theory]
    // What is typed before the first Esc is one change
    [InlineData("hello there<Esc>u<CR>", "")]
    [InlineData("hello there<Esc>u<C-r><CR>", "hello there")]
    [InlineData("hello<Esc>xu<CR>", "hello")]
    [InlineData("hello<Esc>xuu<CR>", "")]
    [InlineData("hello<Esc>A there<Esc>u<CR>", "hello")]
    [InlineData("hello<Esc>A there<Esc>uu<C-r><C-r><CR>", "hello there")]
    [InlineData("hello<Esc>ccnew<Esc>u<CR>", "hello")]
    // Nothing typed is no change
    [InlineData("<Esc>u<CR>", "")]
    // A line emptied with Esc comes back, also after another was typed in its place
    [InlineData("hello<Esc><Esc><Esc>u<CR>", "hello")]
    [InlineData("hello<Esc><Esc>other<Esc>u<CR>", "")]
    [InlineData("hello<Esc><Esc>other<Esc>uu<CR>", "hello")]
    [InlineData("hello<Esc><Esc>other<Esc>uuu<CR>", "")]
    public void Vim_UndoOnTheLine_TakesBackAlsoWhatWasTypedFirst(string keys, string expected) =>
        Assert.Equal(expected, ReadVimLine(keys).Line);

    [Theory]
    // A line brought back: u gives it as it came, and Enter writes nothing else
    [InlineData("input -e n.md +1<CR> more<Esc>u<CR>.<CR>", "one\ntwo\n")]
    [InlineData("input -e n.md +1<CR> more<Esc>u<C-r><CR>.<CR>", "one more\ntwo\n")]
    [InlineData("get n.md +2<CR> more<Esc>u<CR>", "one\ntwo\n")]
    [InlineData("input n.md bottom<CR>three<Esc>uifour<CR>.<CR>", "one\ntwo\nfour\n")]
    // A first text comes back with u as it was given
    [InlineData("input n.md bottom three<CR> more<Esc>u<CR>.<CR>", "one\ntwo\nthree\n")]
    // Gone to with k: the history is that of the line
    [InlineData("input n.md bottom<CR>a<CR>b<Esc>kxu<CR>.<CR>", "one\ntwo\na\nb\n")]
    public void Vim_UndoOnTheLine_WorksInInputAndGet(string keys, string expected)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        AtLineEditor(keys + "exit<CR>");
        Assert.Equal(expected, Text("n.md"));
    }

    [Theory]
    // A line brought back: y leaves it as it was, and input goes on at the prompt for a new line
    [InlineData("input -e n.md +1<CR> more<Esc><Esc>ythree<CR>.<CR>", "one\nthree\ntwo\n")]
    [InlineData("input -e n.md +1<CR><Esc><Esc>y.<CR>", "one\ntwo\n")]
    // n, Enter, Esc and Ctrl+C stay on the line in Normal mode, as it is
    [InlineData("input -e n.md +1<CR> more<Esc><Esc>n<CR>.<CR>", "one more\ntwo\n")]
    [InlineData("input -e n.md +1<CR> more<Esc><Esc><CR><CR>.<CR>", "one more\ntwo\n")]
    [InlineData("input -e n.md +1<CR> more<Esc><Esc><Esc><CR>.<CR>", "one more\ntwo\n")]
    [InlineData("input -e n.md +1<CR> more<Esc><Esc><C-c>x<CR>.<CR>", "one mor\ntwo\n")]
    [InlineData("input -e n.md +1<CR> more<Esc><Esc>nu<CR>.<CR>", "one\ntwo\n")]
    // The whole line taken out, then left: as it was, and never a blank line
    [InlineData("input -e n.md +1<CR><Esc>dd<Esc>y.<CR>", "one\ntwo\n")]
    // A new line: dropped, and the prompt is empty
    [InlineData("input n.md bottom<CR>three<Esc><Esc>yfour<CR>.<CR>", "one\ntwo\nfour\n")]
    [InlineData("input n.md bottom three<CR><Esc><Esc>Yfour<CR>.<CR>", "one\ntwo\nfour\n")]
    // An empty prompt: input ends, and what comes next is a command
    [InlineData("input n.md bottom<CR>three<CR><Esc><Esc>yinsert n.md bottom four<CR>", "one\ntwo\nthree\nfour\n")]
    [InlineData("input n.md bottom<CR>three<CR><Esc><Esc><Esc>ifour<CR>.<CR>", "one\ntwo\nthree\nfour\n")]
    // get: y ends it, the lines already changed stay changed
    [InlineData("get n.md 1-2<CR> more<CR> more<Esc><Esc>yinsert n.md bottom x<CR>", "one more\ntwo\nx\n")]
    // Gone to with k, changed, and left
    [InlineData("input n.md bottom<CR>a<CR>b<Esc>kccX<Esc><Esc>yc<CR>.<CR>", "one\ntwo\na\nb\nc\n")]
    // c: ended at once, the file as it was
    [InlineData("c n.md +1<CR><Esc><Esc>y", "one\ntwo\n")]
    // A command not finished, and Visual mode: dropped first, without a question
    [InlineData("input -e n.md +1<CR><Esc>d<Esc>x<CR>.<CR>", "on\ntwo\n")]
    [InlineData("input -e n.md +1<CR><Esc>v<Esc>x<CR>.<CR>", "on\ntwo\n")]
    public void Input_EscInNormalMode_AsksBeforeTheLineIsLeft(string keys, string expected)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        AtLineEditor(keys + "exit<CR>");
        Assert.Equal(expected, Text("n.md"));
    }

    [Fact]
    public void Input_EscInNormalMode_AsksWhatItWouldDo_AndPlainKeysAskNothing()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        string Asked(string keys)
        {
            var output = new StringWriter();
            AtLineEditor(keys + "exit<CR>", output);
            return output.ToString();
        }

        Assert.Contains("Leave this line as it was? (y/n)", Asked("get n.md +1<CR><Esc><Esc>y"));
        Assert.Contains("Drop this line? (y/n)", Asked("input n.md bottom<CR>x<Esc><Esc>y.<CR>"));
        Assert.Contains("End input? (y/n)", Asked("input n.md bottom<CR><Esc><Esc>y"));
        Shell.EditMode = Shell.PlainEditMode;
        Assert.DoesNotContain("(y/n)", Asked("input n.md bottom<CR>x<Esc>.<CR>"));
        Assert.Equal("one\ntwo\n", Text("n.md"));
    }

    [Theory]
    // Ctrl+R does nothing in Visual mode, also before o goes to the other end of what is selected
    [InlineData("hello<Esc>0Du$v<C-r>o<Esc><CR>", "hello")]
    [InlineData("hello<Esc>0Du$V<C-r>o<Esc><CR>", "hello")]
    [InlineData("hello world<Esc>bDu$v<C-r>o<Esc><CR>", "hello world")]
    // and an operator waiting is dropped by it
    [InlineData("hello world<Esc>xd<C-r>b<CR>", "hello worl")]
    // Insert mode left with nothing typed is no change: no step of undo, and redo stays
    [InlineData("hello<Esc>i<Esc>u<CR>", "")]
    [InlineData("hello<Esc>ui<Esc><C-r><CR>", "hello")]
    [InlineData("hello<Esc>A there<Esc>uA<Esc><C-r><CR>", "hello there")]
    [InlineData("hello there<Esc>bcwx<Esc>u<CR>", "hello there")]
    [InlineData("hello there<Esc>bcw<Esc>u<CR>", "hello there")]
    // c with nothing to take: Insert mode, as in Vim
    [InlineData("<Esc>cwx<CR>", "x")]
    [InlineData("hello<Esc>0c0x<CR>", "xhello")]
    [InlineData("<Esc>c$x<CR>", "x")]
    [InlineData("hello<Esc>0chx<CR>", "ello")]
    public void Vim_Line_RedoInsertAndChange_AsInVim(string keys, string expected) =>
        Assert.Equal(expected, ReadVimLine(keys).Line);

    [Theory]
    // Dropped after j back to the prompt: the next line starts in Insert mode
    [InlineData("input n.md bottom<CR>a<CR><Esc>kjix<Esc><Esc>yfour<CR>.<CR>", "one\ntwo\na\nfour\n")]
    [InlineData("input n.md bottom<CR>a<CR><Esc>kjix<C-c>four<CR>.<CR>", "one\ntwo\na\nfour\n")]
    // A dot command left with o is text
    [InlineData("input n.md bottom<CR>a<CR>.d<Esc>ox<CR>.<CR>", "one\ntwo\na\n.d\nx\n")]
    // A line opened with o or O and left again is taken out
    [InlineData("get n.md 1-2<CR><Esc>onew<Esc><Esc>y", "one\ntwo\n")]
    [InlineData("get n.md 1-2<CR><Esc>Onew<C-c>", "one\ntwo\n")]
    [InlineData("get n.md 1-2<CR><Esc>onew<CR><Esc><Esc>y", "one\nnew\ntwo\n")]
    [InlineData("get n.md 1-2<CR><Esc>o<CR><Esc><Esc>y", "one\n\ntwo\n")]
    [InlineData("input n.md bottom<CR>a<CR>b<Esc>O<Esc><Esc>yc<CR>.<CR>", "one\ntwo\na\nb\nc\n")]
    [InlineData("input n.md bottom<CR>a<CR>b<Esc>kox<Esc><Esc>yc<CR>.<CR>", "one\ntwo\na\nb\nc\n")]
    // Only y is yes: not Alt+Y
    [InlineData("input -e n.md +1<CR><Esc><Esc><M-y>x<CR>.<CR>", "on\ntwo\n")]
    public void Input_AtTheLineEditor_LeavesNoLineThatWasNotTyped(string keys, string expected)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        AtLineEditor(keys + "exit<CR>");
        Assert.Equal(expected, Text("n.md"));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(20)]
    [InlineData(12)]
    public void Input_InANarrowWindow_TheQuestionEndsWithItsAnswers(int width)
    {
        var output = new StringWriter();
        var queue = new Queue<ConsoleKeyInfo>(LineKeys("<Esc><Esc>n<CR>"));
        Shell.EditMode = Shell.VimEditMode;
        var reader = new ShellLineReader(() => queue.Dequeue(), output, () => width, (text, _) => text);
        Assert.Equal("a line", reader.Read("> ", true, "a line", broughtBack: true));
        var asked = output.ToString().Split('\r').Single(part => part.Contains("(y/n)", StringComparison.Ordinal));
        Assert.True(TextMetrics.WidthOf(asked) < width, asked);
    }

    [Fact]
    public void AKeyPastedAtTheQuestion_IsText_AndTabsPastedInNormalModeToo()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var command = "input -e n.md +1<CR><Esc><Esc>";
        var typed = LineKeys(command).Count();
        AtLineEditorPasted(command + "yes<CR>.<CR>exit<CR>", key => key > typed && key <= typed + 3);
        Assert.Equal("oneyes\ntwo\n", Text("n.md"));

        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        command = "input -e n.md +1<CR><Esc>";
        typed = LineKeys(command).Count();
        AtLineEditorPasted(command + "<Tab>x<CR>.<CR>exit<CR>", key => key > typed && key <= typed + 2);
        Assert.Equal("one x\ntwo\n", Text("n.md"));
    }

    [Theory]
    [InlineData("a n.md bottom first\nsecond\n.\n", "one\nfirst\nsecond\n")]
    [InlineData("a n.md bottom\nx\n..\nmkdir ran\n.\n", "one\nx\n..\nmkdir ran\n")]
    public void InputPasted_WithoutLineEditing_IsText(string pasted, string expected)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var session = new ShellSession(new StringReader(pasted), new StringWriter(), new StringWriter(), In("work"), true)
        {
            KeyPasted = () => true
        };
        Shell.Run(session);
        Assert.Equal(expected, Text("n.md"));
        Assert.False(Directory.Exists(In("work", "ran")));
    }

    [Fact]
    public void Write_TheFileOfTheBufferInOtherLetterCase_IsItsOwn_WhereTheDriveTakesThemAlike()
    {
        File.WriteAllText(In("work", "Pl.md"), "one\n");
        if (!File.Exists(In("work", "pl.md"))) return;
        Run("buffer pl.md\nchange +1 two\nwrite Pl.md\n");
        Assert.Equal("two\n", Text("Pl.md"));
        Run("buffer Pl.md\nchange +1 three\nwrite pl.md\n");
        Assert.Equal("three\n", Text("Pl.md"));
    }

    [Fact]
    public void Lines_CutToTheSameFileThroughALink_IsRefusedFirst()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        FileManagementTests.MakeDirectoryLink(In("link"), In("work"));
        try
        {
            Run("lines n.md 1 > " + In("link", "n.md") + " bottom cut\n");
            Assert.Equal("a\nb\nc\n", Text("n.md"));
        }
        finally
        {
            Directory.Delete(In("link"));
        }
    }

    [LinksFact]
    public void Info_OfALink_TellsTheSizeOfTheFile()
    {
        File.WriteAllText(In("work", "real.md"), "12345\n");
        File.CreateSymbolicLink(In("work", "link.md"), "real.md");
        Assert.Contains(FileSizeFormatter.FormatSize(6), Run("info link.md\n").Output);
    }

    [Fact]
    public void Peek_Save_AtTheEndOfTheFile_KeepsNoLinesThatAreNotThere()
    {
        File.WriteAllText(In("work", "s3.md"), "Line 1\nLine 2\nLine 3\n");
        InAutoWindow("peek s3.md\npeek save short\n", (80, 20));
        Assert.Equal((1, 3), PeekMarks.Saved.Where(saved => saved.Name == "short").Select(saved => (saved.Window.First, saved.Window.Count)).Single());
        InWindow("peek s3.md 2-9\npeek save given\n", (80, 20));
        Assert.Equal((2, 2), PeekMarks.Saved.Where(saved => saved.Name == "given").Select(saved => (saved.Window.First, saved.Window.Count)).Single());
        WrappingFile();
        InAutoWindow("peek wrap.md bottom\npeek save end\n", (30, 20));
        var window = PeekMarks.Saved.Single(saved => saved.Name == "end").Window;
        Assert.Equal(ShellSession.LinesOfText(Text("wrap.md")).Count, window.First + window.Count - 1);
    }

    [Fact]
    public void Peek_LinesGiven_AsManyAsPeekLines_AreLinesAfterARestartToo()
    {
        WrappingFile();
        InWindow("peek wrap.md 3-17\n", (30, 90));
        var (shown, _, _) = InWindow(".\n", (30, 90));
        Assert.Equal(15, shown.Count(line => line.Text.Contains("Line ", StringComparison.Ordinal)));
        Assert.True(RowsOf(shown, 30) > 15);
        Assert.Contains(File.ReadAllLines(PeekMarks.FilePath), line => line.StartsWith("*\t", StringComparison.Ordinal));
    }

    [Fact]
    public void PeekBar_WithPeekWrapOff_HasAPartForEachLine()
    {
        WrappingFile();
        Shell.PeekWrap = false;
        var (shown, _, _) = InAutoWindow("peek wrap.md\n", (30, 24));
        var bar = string.Concat(shown.Where(line => line.Text.Contains("Line ", StringComparison.Ordinal)).Select(line => line.Bar[..1]));
        Assert.Contains(PeekBar.Thumb, bar);
        Assert.Contains(PeekBar.Track, bar);
        Assert.All(shown, line => Assert.True(line.Bar.Length <= 1));
    }

    [Theory]
    [InlineData(30, 22)]
    [InlineData(31, 20)]
    [InlineData(40, 12)]
    public void Peek_OfAFileWithALongName_IsNotPaged(int width, int height)
    {
        var name = "aaaaaaaaaaaa bbbbbbbbbbbbbbb cccccccccccccccccc dddddddddddddddddddd eeeeeeeeee.md";
        File.WriteAllText(In("work", name), string.Concat(Enumerable.Range(1, 60).Select(n => "Line " + n + "\n")));
        Assert.Equal(0, InAutoWindow("peek \"" + name + "\"\n", (width, height)).Pauses);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(12)]
    public void AClusterWiderThanTheRow_IsCountedAsTheWindowWritesIt(int width)
    {
        var family = string.Join('‍', Enumerable.Repeat("\U0001F468", 12));
        using var canvas = new AsciiCanvas.CellCanvas(width, 60);
        using var window = new SplitWindow(canvas);
        foreach (var line in new StyledLine[] { new("  " + family, 2, null), new("  ab " + family + " c", 2, null), new(family, 0, null) })
        {
            var before = window.Output.CursorRow;
            window.ShowStyledLine(line);
            Assert.Equal(window.Output.CursorRow - before, line.RowCount(width, true));
        }
    }

    [Fact]
    public void Peek_InAWindowAsNarrowAsTheNumbers_LeavesThemOut()
    {
        LongFile();
        var (shown, _, _) = InAutoWindow("peek long.md +50\n", (6, 30));
        Assert.DoesNotContain(shown, line => line.TextStart >= 5);
    }

    [Fact]
    public void Open_Alone_ShowsFile_AtTheLine()
    {
        File.WriteAllText(In("work", "long.md"), string.Join("\n", Enumerable.Range(1, 80).Select(n => "Line " + n)) + "\n");
        // The file is $file, at $line, also after another list and in another directory
        var (output, errors, _, session) = Run("file long.md 40\nls\ncd Draft\nopen\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(" 40  Line 40\n", output);
        Assert.DoesNotContain(" 39  Line 39\n", output);
        Assert.EndsWith("\n40\n", output);
        Assert.Equal(In("work", "long.md"), session.WorkedFile);
        Assert.Equal(In("work", "long.md"), session.LastList.Single().Path);
        // From a line, which is then $line; joined too
        foreach (var command in (string[])["open +30", "open+30"])
        {
            (output, errors, _, _) = Run("file long.md 40\n" + command + "\necho $line\n");
            Assert.Equal(string.Empty, errors);
            Assert.Contains(" 30  Line 30\n", output);
            Assert.EndsWith("\n30\n", output);
        }

        // A number is still a row of the last list
        (output, _, _, _) = Run("file long.md 40\nls plot*\nls\nopen 999\n");
        Assert.DoesNotContain(" 40  Line 40\n", output);
        // The buffer, when it is $file
        (output, errors, _, _) = Run("buffer new\na\nThe first line\n.\nopen\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(" 1  The first line\n", output);
    }

    [Fact]
    public void Open_Alone_WithoutAFile_OrWithOneThatIsGone_IsTold()
    {
        const string what = "Open what? open notes.md, or open 3 (a row of the last list)";
        foreach (var command in (string[])["open", "open +12", "open \"\""])
            Assert.Contains(what, Run(command + "\n").Errors);
        // An empty name is not $file
        File.WriteAllText(In("work", "gone.md"), "One\n");
        Assert.Contains(what, Run("file gone.md\nopen \"\"\n").Errors);
        Assert.NotEqual(string.Empty, Run("file gone.md\nopen $peek\n").Errors);
        var (_, errors, _, _) = Run("file gone.md\nrename gone.md other.md\nopen\n");
        Assert.Equal(string.Empty, errors);
        File.Delete(In("work", "other.md"));
        File.WriteAllText(In("work", "gone.md"), "One\n");
        // ($file is kept: told, and not made again)
        (_, errors, _, _) = Run("file gone.md\ndelete gone.md\nopen\n", yes: true);
        Assert.Contains("gone.md", errors);
        Assert.False(File.Exists(In("work", "gone.md")));
    }

    private string PresetFile(string name) => Path.Combine(_data, "presets", name + ".ini");

    private static Dictionary<string, string> SettingsNow() => FileIo.ParseSettings(FileIo.SettingsText());

    [Fact]
    public void Preset_ListsTheBuiltInOnesAndThoseSaved_Numbered_AndLeavesTheLastList()
    {
        FileIo.SaveSettings();
        var (output, errors, _, session) = Run("ls\npreset save mine\npreset\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  classic  " + Lang.T("built in: the look Beeline starts with") + "\n", output);
        Assert.Contains("  2  lush     ", output);
        Assert.Contains("  3  dusk     ", output);
        Assert.Contains("  4  mine     saved 2", output);
        Assert.Contains(Lang.F("Preset {0} saved: {1} settings", "mine", SettingsNow().Count - 3), output);
        Assert.Equal(4, session.LastList.Count);
        // A number is a row of preset, also right after another list; one it does not have is told
        (_, errors, _, _) = Run("preset\nopen 99\npreset 99\npreset nothing\n");
        Assert.Contains(Lang.F("No row {0}: preset lists presets (preset {0} loads one)", 99), errors);
        Assert.Contains(Lang.F("No preset {0} (preset lists them)", 99), errors);
        Assert.Contains(Lang.F("No preset {0} (preset lists them)", "nothing"), errors);
        Run("ls\npreset 2\n");
        Assert.Equal("ocean", WindowTexture.Color);
    }

    [Fact]
    public void Preset_ABuiltInOne_ChangesTheLookAlone()
    {
        FileIo.SaveSettings();
        Run("set texture false\nset peeklines 7\nset columns 90\nset autopeek true\nset gutter 2\nset syntaxcolors false\n");
        var before = SettingsNow();
        var (output, errors, code, _) = Run("preset LUSH\n");
        Assert.Equal((string.Empty, 0), (errors, code));
        Assert.Contains(Lang.F("{0}: {1} settings changed (preset back undoes it)", "lush", 8), output);
        var after = SettingsNow();
        Assert.Equal(("canvas", "box", "20", "green"), (after["frame"], after["framestyle"], after["fontsize"], after["cursorinsert"]));
        Assert.Equal("font=1 fontsize=20 frame=canvas framestyle=box frametitle=true colorscheme=ayu cursornormal=blue cursorinsert=green cursorbar=thin texture=true " +
                     "texturecolor=ocean texturestrength=8 texturefade=100 texturedither=false texturerows=all",
            string.Join(' ', Presets.Look.Select(name => name + "=" + after[name])));
        foreach (var name in before.Keys.Except(Presets.Look)) Assert.Equal(before[name], after[name]);
        Assert.Equal("ayu", after["colorscheme"]);
        Assert.Equal("set colorscheme nord", Tab(Completion(), "set colorscheme n"));
        Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "colorscheme", "pink", "ayu"), Run("set colorscheme pink\n").Errors);
        // The settings file is written
        Assert.Equal("ocean", FileIo.ParseSettings(File.ReadAllText(Path.Combine(_data, "settings.ini")))["texturecolor"]);
        Run("preset dusk\n");
        after = SettingsNow();
        Assert.Equal(("2", "18", "line", "sunset", "false", "yellow"),
            (after["font"], after["fontsize"], after["framestyle"], after["texturecolor"], after["texturedither"], after["cursorinsert"]));
        Assert.Equal("tokyonight", after["colorscheme"]);
        // classic is the look of the start
        Run("preset classic\n");
        after = SettingsNow();
        FileIo.ApplyDefaultSettings();
        var defaults = SettingsNow();
        foreach (var name in Presets.Look) Assert.Equal(defaults[name], after[name]);
        Assert.Contains(Lang.F("{0}: no settings changed", "classic"), Run("preset classic\n").Output);
    }

    [Fact]
    public void Preset_Back_UndoesTheLastLoad_AndAgainRedoesIt()
    {
        FileIo.SaveSettings();
        Assert.Contains(Lang.T("No preset loaded yet (preset lists them)"), Run("preset back\n").Errors);
        var before = SettingsNow();
        // A setting changed since, which the load did not touch, stays
        Run("preset lush\nset peekstep 9\npreset back\n");
        before["peekstep"] = "9";
        Assert.Equal(before, SettingsNow());
        Run("preset back\n");
        Assert.Equal("ocean", WindowTexture.Color);
        // A load that changes nothing keeps it
        Run("preset lush\npreset back\n");
        Assert.Equal("gray", WindowTexture.Color);
    }

    [Fact]
    public void Preset_SavedByTheUser_HasAllSettings_ButNotWhereBeelineWasLeft_AndLookTakesTheLookAlone()
    {
        FileIo.SaveSettings();
        Shell.LastFile = In("work", "plot.md");
        Run("set peekstep 4\nset texturecolor teal\nset fontsize 25\npreset save Mine\n");
        var saved = File.ReadAllText(PresetFile("mine"));
        foreach (var name in Presets.NotSaved) Assert.DoesNotContain(name, saved);
        Assert.Contains("peekstep=4\n", saved);
        Run("set peekstep 1\nset texturecolor gray\nset fontsize 18\n");
        var (output, _, _, _) = Run("preset show mine\npreset show mine look\n");
        Assert.Contains("  peekstep     = 1 -> 4\n", output);
        Assert.Equal(2, output.Split("= gray -> teal\n").Length - 1);
        Assert.Equal("1", SettingsNow()["peekstep"]);
        Run("preset mine look\n");
        Assert.Equal(("1", "teal", "25"), (SettingsNow()["peekstep"], SettingsNow()["texturecolor"], SettingsNow()["fontsize"]));
        Assert.Contains(Lang.F("{0}: 1 setting changed (preset back undoes it)", "mine"), Run("preset mine\n").Output);
        Assert.Equal("4", SettingsNow()["peekstep"]);
        Assert.Contains(Lang.F("{0}: the settings are like this now", "mine"), Run("preset show mine\n").Output);
    }

    [Fact]
    public void Preset_WithSettingsThatCanLoseSomething_AsksFirst()
    {
        FileIo.SaveSettings();
        Run("set deletetotrash false\nset commandhistory 0\nset undosteps 10\nset pastebin true\npreset save risky\n");
        FileIo.ApplyDefaultSettings();
        // Not typed: not asked, and nothing done
        var before = SettingsNow();
        var (_, errors, code, _) = Run("preset risky\n");
        Assert.Contains("deletetotrash = false, undosteps = 10, commandhistory = 0, pastebin = true", errors);
        Assert.Equal(1, code);
        Assert.Equal(before, SettingsNow());
        Assert.False(File.Exists(PresetFile("$back")));
        // Enter alone is no
        Assert.Contains(Lang.T("Settings unchanged"), Run("preset risky\n\n", terminal: true).Output);
        Assert.Equal(before, SettingsNow());
        Run("preset risky\ny\n", terminal: true);
        Assert.False(FileOperations.DeleteToTrash);
        // The other way nothing can be lost, and the look alone has none of them
        Assert.DoesNotContain("?", Run("preset back\n").Output);
        Assert.True(FileOperations.DeleteToTrash);
        Run("preset risky look\n");
        Assert.True(FileOperations.DeleteToTrash);
    }

    [Fact]
    public void Preset_FromElsewhere_KeepsTheSettingsItLacks_AndLeavesWhatCannotBeUsed()
    {
        FileIo.SaveSettings();
        Run("set peekstep 3\nset gutter 2\n");
        Directory.CreateDirectory(Path.Combine(_data, "presets"));
        File.WriteAllText(PresetFile("other"), "; a comment\n[SETTINGS]\nGUTTER = 4\npeekstep=never\nnosuch=1\nlastfile=/x\nstartdir=" +
            In("work", "gone") + "\npastebinfile=" + In("work", "gone", "bin.txt") + "\ntexturecolor=red\n");
        var (output, errors, _, _) = Run("preset other\n");
        Assert.Contains(Lang.F("{0}: {1} settings changed (preset back undoes it)", "other", 2), output);
        Assert.Contains(Lang.F("Not taken, as they cannot be used here: {0}", "startdir, pastebinfile, peekstep"), errors);
        var now = SettingsNow();
        Assert.Equal(("4", "3", "red", "", "paste-bin.txt"), (now["gutter"], now["peekstep"], now["texturecolor"], now["startdir"], now["pastebinfile"]));
        Run("preset back\n");
        Assert.Equal(("2", "3", "gray"), (SettingsNow()["gutter"], SettingsNow()["peekstep"], SettingsNow()["texturecolor"]));
        // Nothing that can be used: what preset back goes to stays
        File.WriteAllText(PresetFile("bad"), "peekstep=never\n");
        Run("preset bad\npreset back\n");
        Assert.Equal("4", SettingsNow()["gutter"]);
        // A language without a file here is kept, as set keeps it; a directory there is taken
        File.WriteAllText(PresetFile("there"), "startdir=" + In("work", "notes") + "\n");
        Run("preset there\n");
        Assert.Equal(In("work", "notes"), SettingsNow()["startdir"]);
    }

    [Fact]
    public void Preset_Names_AndWordsAfterIt_AreChecked()
    {
        FileIo.SaveSettings();
        foreach (var name in (string[])["classic", "Lush", "save", "look", "back"])
            Assert.Contains(Lang.F("{0} is a name of Beeline: give the preset another name", name), Run("preset save " + name + "\n").Errors);
        foreach (var name in (string[])["2x", "a/b", "../x", "$back", "con"])
            Assert.Contains(Lang.F("Not a name for a preset: {0} (a letter first, then letters, digits, - and _)", name),
                Run("preset save " + name + "\n").Errors);
        foreach (var words in (string[])["save", "save a b", "delete", "show", "back x", "lush x", "lush look x", "show a b"])
            Assert.Contains(Lang.T("preset lists them: preset lush, preset mine look, preset save mine, preset back"),
                Run("preset " + words + "\n").Errors);
        Assert.False(Directory.Exists(Path.Combine(_data, "presets")));
    }

    [Fact]
    public void Preset_Save_AsksBeforeItReplacesOne_AndDelete_AsksFirst()
    {
        FileIo.SaveSettings();
        Run("preset save mine\nset peekstep 8\n");
        Assert.Contains(Lang.F("Preset {0} unchanged", "mine"), Run("preset save MINE\nn\n", terminal: true).Output);
        Assert.Contains("peekstep=1\n", File.ReadAllText(PresetFile("mine")));
        Run("preset save MINE\ny\n", terminal: true);
        Assert.Contains("peekstep=8\n", File.ReadAllText(PresetFile("mine")));
        Assert.Contains(Lang.F("{0} is built in, and cannot be deleted", "dusk"), Run("preset delete 3\n").Errors);
        Run("preset delete mine\n\n", terminal: true);
        Assert.True(File.Exists(PresetFile("mine")));
        Assert.Contains(Lang.F("Preset {0} deleted", "mine"), Run("preset delete 4\ny\n", terminal: true).Output);
        Assert.False(File.Exists(PresetFile("mine")));
    }

    [Fact]
    public void Preset_FilesAreProtected_AndTabCompletesTheNames()
    {
        FileIo.SaveSettings();
        Run("preset save mine\n");
        Assert.NotNull(FileRules.ProtectionOf(PresetFile("mine"), false));
        Assert.NotNull(FileRules.ProtectionOf(Path.Combine(_data, "presets"), true));
        Assert.Equal("preset lush", Tab(Completion(), "preset l"));
        Assert.Equal("preset mine look", Tab(Completion(), "preset mine l"));
        Assert.Equal("preset show dusk", Tab(Completion(), "preset show d"));
        Assert.Equal("preset delete mine", Tab(Completion(), "preset delete "));
    }

    [Fact]
    public void PlusAndALine_WorkOnThatLineOfTheFile()
    {
        File.WriteAllText(In("work", "my notes.md"), "one\ntwo\nthree\nfour\n");
        // Without a file it is told
        var (_, errors, _, _) = Run("+2 text\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        // Put in, gone on with &, put in place, replaced (the file has a blank in the name)
        (_, errors, _, _) = Run("open \"my notes.md\"\n+2 delete \"it\"\n& B\n+1! uno\n+4-6= o 0\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("uno\ndelete \"it\"\nB\ntw0\nthree\nf0ur\n", Text("my notes.md"));
        // The line is $line then, and lines become one
        (_, errors, _, _) = Run("open \"my notes.md\"\n+2-3! both\ninsert @ after\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("uno\nboth\nafter\ntw0\nthree\nf0ur\n", Text("my notes.md"));
        // undo tells the whole command
        var (output, _, _, _) = Run("open \"my notes.md\"\n+1 first\nundo\n");
        Assert.Contains(Lang.F("Undone: {0}", "insert $file +1 first"), output);
        Assert.StartsWith("uno\n", Text("my notes.md"));
        // Shown: from the line, lines, and the words found
        (output, errors, _, _) = Run("open \"my notes.md\"\n+3\n+1-2\n+2/bo*\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("3  after", output);
        Assert.Contains("found: #1", output);
    }

    [Fact]
    public void PlusAndALine_Refused_ChangesNothing()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("open n.md\n+1!\n+1= one\n+1 20\n+1 = one two\n+1 /one\n+1-2 text\n+0 text\n+ 1 text\n+1! $calc\n+1, text\n");
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.F("{0}! takes the new text: {0}! text (change {0} deletes)", "+1"), errors);
        Assert.Contains(Lang.F("{0}= takes the old text and the new one: {0}= old new", "+1"), errors);
        Assert.Contains(Lang.F("Nothing put in: a number alone can be a slip (insert {0} {1} puts it in)", "+1", "20"), errors);
        Assert.Contains(Lang.F("Nothing put in: leave out the blank before ! = < or / (insert {0} text puts in any text)", "+1"), errors);
        Assert.Contains(Lang.F("{0} takes one line here, as +12 (the signs ! = > < take several)", "+1-2"), errors);
        Assert.Contains(Lang.F("Not lines: {0} (as +12 or +4-6)", "+0"), errors);
    }

    [Fact]
    public void PlusAndALine_InARunAndARegister_AndInHelp()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "c.txt"), "open n.md\n+1 $1\n");
        var (_, errors, _, _) = Run("reg tops +1 =>\nrun c.txt zero\n$tops first\n", yes: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("=> first\nzero\none\n", Text("n.md"));
        // help tells of these together, and the steps of peek with peek
        var (output, _, _, _) = Run("help +12\n");
        Assert.Contains("+12= old new", output);
        Assert.DoesNotContain("+ n, - n", output);
        (output, _, _, _) = Run("help +\n");
        Assert.DoesNotContain("+12= old new", output);
        // Tab has no files to put in a text
        Assert.Equal("+1! n", Tab(Completion(), "+1! n"));
    }

    [Fact]
    public void PlusAndALine_AtTheEndAndTheStart_AndTheWordsNumbered()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("open n.md\n+1> more\n+1> \", and more\"\n& .\n+2-3< -\n+3#\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one more, and more .\n- two\n- three\n", Text("n.md"));
        Assert.Contains("three", output);
        (_, errors, _, _) = Run("open n.md\n+1>\n+1# Plan\n");
        Assert.Contains(Lang.F("{0}{1} takes a text: {0}{1} text", "+1", ">"), errors);
        Assert.Contains(Lang.F("{0}# takes nothing after it: {0} # text puts in a heading", "+1"), errors);
        Assert.Equal("one more, and more .\n- two\n- three\n", Text("n.md"));
    }

    [Fact]
    public void PlusAndADot_WorkOnTheLineYouAreAt()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var (output, errors, _, _) = Run("open n.md +2\n+. put in\n+.! instead\n+.> more\n+.< -\n+.= more less\n+.#\n+./in*\n+.\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\n- instead more\ntwo\nthree\n", Text("n.md"));
        Assert.Contains("found: #1", output);
        // undo names the line it was
        Assert.Contains(Lang.F("Undone: {0}", "lines $file 2 replace more less"), output);
        // +4 makes line 4 $line, and & goes on below the line put in
        Run("open n.md +2\n+4\n+. A\n& B\n");
        Assert.Equal("one\n- instead more\ntwo\nA\nB\nthree\n", Text("n.md"));
        // No file yet, a new file (its first line), and a file made shorter meanwhile
        (_, errors, _, _) = Run("+. text\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), errors);
        (_, errors, _, _) = Run("new empty\n+. first\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("first", Text("empty.md").TrimEnd());
        File.WriteAllText(In("work", "s.md"), "one\ntwo\nthree\n");
        var reader = new ChangingReader("file s.md 3\n+.! text\n", 2, () => File.WriteAllText(In("work", "s.md"), "only\n"));
        var told = new StringWriter();
        Shell.Run(new ShellSession(reader, new StringWriter(), told, In("work"), false));
        Assert.Contains(Lang.F("@ is line {0}, and {1} has one line: line bottom sets the last", 3, "s.md"), told.ToString());
        Assert.Equal("only\n", Text("s.md"));
    }

    private sealed class FailingWriter : StringWriter
    {
        public override void Write(string? value)
        {
            if (value?.Contains("put in") == true) throw new InvalidOperationException("no more");
            base.Write(value);
        }

        public override void WriteLine(string? value)
        {
            if (value?.Contains("put in") == true) throw new InvalidOperationException("no more");
            base.WriteLine(value);
        }
    }

    [Fact]
    public void ACommandThatFails_IsLoggedByItsNameAlone()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\n");
        EventLog.Clear();
        Shell.Run(new ShellSession(new StringReader("open n.md\n+2\ttopsecret words\n"), new FailingWriter(), new StringWriter(), In("work"), false));
        Assert.Contains(EventLog.All, line => line.EndsWith(": + failed: InvalidOperationException"));
        Assert.DoesNotContain(EventLog.All, line => line.Contains("topsecret"));
    }

    [Theory]
    [InlineData("+.! CLOB")]
    [InlineData("+.> CLOB")]
    [InlineData("+.< CLOB")]
    [InlineData("+.= other CLOB")]
    [InlineData("+.#")]
    public void PlusAndADot_BeforeLineOne_IsRefused_AsAtIs(string command)
    {
        // (a new file is before line 1, and another program writes in it)
        var reader = new ChangingReader("new z\n" + command + "\n", 2, () => File.WriteAllText(In("work", "z.md"), "other\nlines\n"));
        var errors = new StringWriter();
        Shell.Run(new ShellSession(reader, new StringWriter(), errors, In("work"), false));
        Assert.Contains(Lang.F("@ is at the top of {0}, before line 1: insert @ text puts a line there", "z.md"), errors.ToString());
        Assert.Equal("other\nlines\n", Text("z.md"));
    }

    [Fact]
    public void PlusAndALine_WithARegister_DeletesNoLine_AndATextInARegisterIsNotRun()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (yes to any question: none is asked)
        var (_, errors, _, _) = Run("reg e = \"\"\nreg w = +2!\nreg p = one uno\nreg t = +1 stolen text\nopen n.md\n+2! $e\n$w $e\n$t\n+1= $p\n", yes: true);
        Assert.Equal("uno\ntwo\n", Text("n.md"));
        Assert.Contains(Lang.F("{0}! takes the new text: {0}! text (change {0} deletes)", "+2"), errors);
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "t"), errors);
        // The line meant by +. is named, so what is told can be typed
        (_, errors, _, _) = Run("open n.md +2\n+. 20\n+.!!\n");
        Assert.Contains(Lang.F("Nothing put in: a number alone can be a slip (insert {0} {1} puts it in)", "+2", "20"), errors);
        Assert.Contains(Lang.F("Nothing changed: two signs can be a slip ({0}! text, with a blank, takes any text)", "+2"), errors);
        Assert.Equal("uno\ntwo\n", Text("n.md"));
        Assert.Equal("+2= -x", Tab(Completion(), "+2= -"));
    }

    [Fact]
    public void PlusAndALine_PastTheEnd_AndRedo_AndCrLf()
    {
        File.WriteAllText(In("work", "n.md"), "one\r\ntwo");
        var (_, errors, _, _) = Run("open n.md\n+99! x\n+99> x\n+99#\n+99= o 0\n");
        Assert.Equal("one\r\ntwo", Text("n.md"));
        Assert.NotEqual(string.Empty, errors);
        (_, errors, _, _) = Run("open n.md\n+1! uno\n& eins\nundo\nredo\n+1-2< -\n& +\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("+ - eins\r\n+ - two", Text("n.md"));
    }

    [Fact]
    public void Open_ARegisterWithoutText_IsNotTheFile_AndAFileNamedAsALineIsThatFile()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\n");
        var (_, errors, _, _) = Run("reg e = \"\"\nopen n.md\nopen $e +2\n");
        Assert.Contains(Lang.T("Open what? open notes.md, or open 3 (a row of the last list)"), errors);
        File.WriteAllText(In("work", "+2"), "named\n");
        var (output, _, _, _) = Run("open n.md\nopen +2\n");
        Assert.Contains("named", output);
    }

    // (a file that may not be written is replaced on Linux and macOS, where the directory decides)
    [WindowsFact]
    public void PresetBack_IsKept_WhenALoadCannotBeWritten()
    {
        FileIo.ApplyDefaultSettings();
        var settings = Path.Combine(_data, "settings.ini");
        Run("preset lush\n");
        var before = File.ReadAllText(settings);
        File.SetAttributes(settings, FileAttributes.ReadOnly);
        var (_, errors, _, _) = Run("preset dusk\n");
        Assert.NotEqual(string.Empty, errors);
        // (nothing is changed, in the file or in the window)
        Assert.Equal(before, File.ReadAllText(settings));
        Assert.Equal("ayu", ColorSchemes.Current.Name);
        File.SetAttributes(settings, FileAttributes.Normal);
        Run("preset back\n");
        Assert.Equal("classic", ColorSchemes.Current.Name);
    }

    [Fact]
    public void PresetBack_GoesBackToTheValuesInUse_AndLeavesTheOtherLinesOfTheFile()
    {
        FileIo.ApplyDefaultSettings();
        var settings = Path.Combine(_data, "settings.ini");
        // (a scheme of another version, taken as classic, and a change by hand that is not read yet)
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("colorscheme=classic", "colorscheme=solarized"));
        FileIo.LoadSettings();
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("peekstep=1", "peekstep=7").Replace("deletetotrash=true", "deletetotrash=false"));
        var text = File.ReadAllText(settings);
        Run("preset show lush\n");
        Assert.Equal(text, File.ReadAllText(settings));
        var (_, errors, _, _) = Run("preset dusk\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("tokyonight", ColorSchemes.Current.Name);
        Assert.Equal(1, Shell.PeekStep);
        (_, errors, _, _) = Run("preset back\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("classic", ColorSchemes.Current.Name);
        var after = FileIo.ParseSettings(File.ReadAllText(settings));
        Assert.Equal("7", after["peekstep"]);
        Assert.Equal("false", after["deletetotrash"]);
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void Preset_AsksWithTheValuesInUse_AndNamesThePasteBin()
    {
        FileIo.ApplyDefaultSettings();
        Directory.CreateDirectory(Presets.Folder);
        var novel = In("work", "novel.md");
        File.WriteAllText(novel, "text\n");
        // A value that is not a number in the settings file: 50 is in use
        var settings = Path.Combine(_data, "settings.ini");
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("undosteps=50", "undosteps=lots"));
        FileIo.LoadSettings();
        File.WriteAllText(Path.Combine(Presets.Folder, "risk.ini"), "[SETTINGS]\nundosteps=10\n");
        File.WriteAllText(Path.Combine(Presets.Folder, "bin.ini"), "[SETTINGS]\npastebinfile=" + novel + "\n");
        File.WriteAllText(Path.Combine(Presets.Folder, "on.ini"), "[SETTINGS]\npastebin=true\n");
        File.WriteAllText(Path.Combine(Presets.Folder, "none.ini"), "");
        var (_, errors, _, _) = Run("preset risk\npreset bin\npreset none\npreset show none\n");
        Assert.Contains("undosteps = 10", errors);
        Assert.Contains("pastebinfile = ", errors);
        Assert.Contains(Lang.F("{0} has no settings: settings unchanged", "none"), errors);
        Assert.Equal(SystemClipboard.DefaultPasteBinFile, SystemClipboard.PasteBinFile);
        (_, errors, _, _) = Run("preset on\n");
        Assert.Contains("pastebin = true, pastebinfile = " + SystemClipboard.DefaultPasteBinFile, errors);
        // A path in another letter case is another path
        Run("set pastebinfile " + novel + "\n");
        File.WriteAllText(Path.Combine(Presets.Folder, "case.ini"), "[SETTINGS]\npastebinfile=" + In("work", "NOVEL.md") + "\n");
        var (output, _, _, _) = Run("preset show case\n");
        Assert.Contains("NOVEL.md", output);
        // A paste bin among the presets would be taken for one
        Assert.NotNull(SystemClipboard.PasteBinProblem(Path.Combine(Presets.Folder, "evil.ini")));
        // A language without a file is told; the words of the command in any letter case
        File.WriteAllText(Path.Combine(Presets.Folder, "lang.ini"), "[SETTINGS]\nlanguage=xx\n");
        (_, errors, _, _) = Run("preset lang\n");
        Assert.Contains("xx.txt", errors);
        Assert.Equal("preset DELETE case", Tab(Completion(), "preset DELETE ca"));
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void PeekBack_WithoutAName_GoesToTheLastNamedPeek_WhenNoneIsSavedWithoutAName()
    {
        File.WriteAllText(In("work", "a.md"), string.Concat(Enumerable.Range(1, 30).Select(n => "A" + n + "\n")));
        // Nothing saved: told
        var (_, errors, _, _) = Run("pb\n");
        Assert.Contains(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"), errors);
        // The one saved last, then the one brought back last
        var (output, _, _, _) = Run("peek a.md 1-2\nps one\npeek a.md 11-12\nps two\npeek a.md 21-22\nclear\npb\n");
        Assert.Contains("A12", output.Split("A22")[^1]);
        (output, errors, _, _) = Run("pb one\npeek a.md 21-22\npeek back\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("A2\n", output.Replace("\r", string.Empty).Split("A22")[^1]);
        // In a new session: the last of peek saved; also when the one brought back last is deleted
        (output, _, _, _) = Run("pb\n");
        Assert.Contains("A12", output);
        (output, _, _, _) = Run("pb two\nps -d two\npeek a.md 21-22\npb\n");
        Assert.Contains("A2\n", output.Replace("\r", string.Empty).Split("A22")[^1]);
        // One saved without a name is first, as before
        (output, _, _, _) = Run("peek a.md 5-6\nps\npb one\npeek a.md 21-22\npb\n");
        Assert.Contains("A6", output.Split("A22")[^1]);
        // A name that is not there is not another one
        (_, errors, _, _) = Run("pb three\n");
        Assert.Contains(Lang.F("No saved peek named {0} (peek saved lists them)", "three"), errors);
    }

    // The settings file has a value of a setting
    private string InSettings(string name) => FileIo.ParseSettings(File.ReadAllText(Path.Combine(_data, "settings.ini"))).GetValueOrDefault(name, "(none)");

    private void PresetFile(string name, string settings)
    {
        Directory.CreateDirectory(Presets.Folder);
        File.WriteAllText(Path.Combine(Presets.Folder, name + ".ini"), "[SETTINGS]\n" + settings);
    }

    [Fact]
    public void Preset_WithAPasteBinFileThatCannotBeUsed_DoesNotTurnThePasteBinOnForAnother()
    {
        FileIo.ApplyDefaultSettings();
        var novel = In("work", "novel.md");
        File.WriteAllText(novel, "NOVEL");
        File.WriteAllText(Path.Combine(_data, "copies.txt"), "copy");
        Run("set pastebinfile " + novel + "\n");
        // (a file in the data directory is refused; also one in a directory that is not there)
        foreach (var file in (string[])["copies.txt", In("nowhere", "x.txt")])
        {
            PresetFile("mine", "pastebin=true\npastebinappend=true\npastebinfile=" + file + "\npeekstep=4\n");
            Run("set peekstep 1\n");
            var (output, _, _, _) = Run("preset show mine\n");
            Assert.DoesNotContain("pastebin ", output);
            Assert.Contains(Lang.F("Not taken, as they cannot be used here: {0}", "pastebinfile, pastebin, pastebinappend"), output);
            var (_, errors, _, _) = Run("preset mine\n", yes: true);
            Assert.Contains("pastebinfile, pastebin, pastebinappend", errors);
            Assert.DoesNotContain(Lang.F("Load {0}? It also changes:", "mine"), errors);
            Assert.False(SystemClipboard.PasteBin);
            Assert.Equal(novel, SystemClipboard.PasteBinFile);
            Assert.Equal(("false", novel, "4"), (InSettings("pastebin"), InSettings("pastebinfile"), InSettings("peekstep")));
        }

        // What is asked is what is taken; turning it off is never left out
        PresetFile("off", "pastebin=false\npastebinfile=copies.txt\n");
        Run("set pastebin true\npreset off\n", yes: true);
        Assert.False(SystemClipboard.PasteBin);
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void Preset_LeavesTheSettingsItDoesNotChange_InMemoryToo()
    {
        FileIo.ApplyDefaultSettings();
        Run("set pastebinfile copies.txt\n");
        // (the file is there now, and would be refused if it was looked at again)
        File.WriteAllText(Path.Combine(_data, "copies.txt"), "copy");
        // (the language in use stays too, also when the file of it is gone by now, and when another is only shown)
        try
        {
            Assert.True(Lang.Set("de"));
            Lang.Missing = "xx";
            PresetFile("lang", "language=yy\n");
            Run("preset show lang\npreset show dusk\npreset dusk\npreset back\n");
            Assert.Equal("de", Lang.Current);
            Assert.Equal("copies.txt", SystemClipboard.PasteBinFile);
            Assert.Equal("copies.txt", InSettings("pastebinfile"));
            Assert.Equal("xx", Lang.Missing);
        }
        finally
        {
            Lang.Missing = null;
            Lang.Set("en");
        }

        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void Preset_KeepsACopyOfASettingsFileThatCouldNotBeRead()
    {
        FileIo.ApplyDefaultSettings();
        var settings = Path.Combine(_data, "settings.ini");
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("colorscheme=classic", "colorscheme=nord").Replace("peekstep=1", "peekstep=9"));
        var text = File.ReadAllText(settings);
        using (File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.False(FileIo.LoadSettings());
        Assert.Equal("classic", ColorSchemes.Current.Name);
        Run("preset show dusk\npreset dusk\n");
        Assert.Equal(text, File.ReadAllText(settings + FileIo.UnreadSettingsExtension));
        // (the file is as the settings in use are: what was not read is in the copy)
        Assert.Equal("1", InSettings("peekstep"));
        Assert.Equal("tokyonight", InSettings("colorscheme"));
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void Preset_WritesTheSettingsFile_WhereItDiffers_IsEmpty_OrIsGone()
    {
        FileIo.ApplyDefaultSettings();
        var settings = Path.Combine(_data, "settings.ini");
        Run("preset lush\npreset save mine\n");
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("colorscheme=ayu", "colorscheme=nord"));
        var (output, _, _, _) = Run("preset mine\n");
        Assert.Contains(Lang.F("{0}: no settings changed (the settings file was not like this: written)", "mine"), output);
        Assert.Equal("ayu", InSettings("colorscheme"));
        // (nothing changed: "preset back" still goes back to what lush changed)
        Run("preset back\n");
        Assert.Equal("classic", ColorSchemes.Current.Name);
        Run("preset back\n");
        (output, _, _, _) = Run("preset mine\n");
        Assert.Contains(Lang.F("{0}: no settings changed", "mine") + "\n", output.Replace("\r", string.Empty));
        // Emptied, or gone: all the settings are in it after a load
        Run("set peekstep 8\n");
        File.WriteAllText(settings, string.Empty);
        Run("preset dusk\n");
        Assert.Equal(("8", "tokyonight"), (InSettings("peekstep"), InSettings("colorscheme")));
        File.Delete(settings);
        var (_, errors, _, _) = Run("preset lush\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(("8", "ayu"), (InSettings("peekstep"), InSettings("colorscheme")));
        // preset back still goes back to what the last load changed
        Run("preset back\n");
        Assert.Equal("tokyonight", ColorSchemes.Current.Name);
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void PresetShow_AndTheLoad_TellTheSame()
    {
        FileIo.ApplyDefaultSettings();
        PresetFile("odd", "peekstep=never\ncolorscheme=solarized\nstartdir=" + In("nowhere") + "\nscrollback= 020 \ncommandhistory=x1\npeekbigstep=07\n");
        var (output, _, _, _) = Run("preset show odd\n");
        Assert.DoesNotContain("never", output);
        Assert.Contains("peekbigstep = 5 -> 7", output.Replace("  ", " "));
        Assert.Contains("startdir", output.Split(Lang.F("Not taken, as they cannot be used here: {0}", string.Empty))[^1]);
        // (a number with blanks around it is compared as a number: fewer rows are asked about)
        var (_, errors, _, _) = Run("preset odd\n");
        Assert.Contains("scrollback = 20", errors);
        Assert.DoesNotContain("commandhistory", errors);
        // Saved over one that is there: asked
        (output, _, _, _) = Run("preset save odd\n");
        Assert.Contains(Lang.F("Preset {0} unchanged", "odd"), output);
        // $back that cannot be written: nothing is changed
        Directory.CreateDirectory(Path.Combine(Presets.Folder, "$back.ini"));
        (_, errors, _, _) = Run("preset dusk\n");
        Assert.NotEqual(string.Empty, errors);
        Assert.Equal(("classic", "classic"), (ColorSchemes.Current.Name, InSettings("colorscheme")));
        Assert.Equal("preset look ", Tab(Completion(), "preset look "));
        // reload takes infoline=true for the parts it stands for
        var settings = Path.Combine(_data, "settings.ini");
        File.WriteAllText(settings, File.ReadAllText(settings).Replace("infoline=" + InSettings("infoline"), "infoline=true"));
        (_, errors, _, _) = Run("reload\n");
        Assert.Equal(string.Empty, errors);
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void Open_TakesALineFromARegister_AndARegisterWithATextIsNotRunAlone()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        var (_, errors, _, _) = Run("open n.md +2\nline 3\nopen +$line\nreg n = +2\nopen $n\nline\n");
        Assert.Equal(string.Empty, errors);
        foreach (var text in (string[])["+1! stolen", "+1= a x", "+1> x", "+1< x", "+1 x"])
        {
            (_, errors, _, _) = Run("reg t = " + text + "\nopen n.md\n$t\n");
            Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "t"), errors);
            Assert.Equal("a\nb\nc\n", Text("n.md"));
        }

        Run("reg t = +1! taken\nopen n.md\nrun $t\n", yes: true);
        Assert.Equal("taken\nb\nc\n", Text("n.md"));
    }

    [Fact]
    public void Again_RunsACommandThatStartedWithARegister()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\n");
        CommandHistory.Clear();
        CommandHistory.Add("$w X");
        try
        {
            var (output, errors, _, _) = Run("reg w = +1!\nopen n.md\n!!\n");
            Assert.Equal(string.Empty, errors);
            Assert.Contains("$w X\n", output);
            Assert.Equal("X\nb\n", Text("n.md"));
            // (the same checks: a text alone is not run)
            CommandHistory.Add("$t");
            (_, errors, _, _) = Run("reg t = +1! stolen\nopen n.md\n!!\n");
            Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "t"), errors);
            Assert.Equal("X\nb\n", Text("n.md"));
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    [Fact]
    public void ARefusedLineCommand_LeavesNothingForAmpersand()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\n");
        foreach (var refused in (string[])["+0 x", "+1!", "+1=", "+1>", "+1!!", "+1! $e"])
        {
            var (_, errors, _, _) = Run("reg e = \"\"\nopen n.md\n+1! one\n" + refused + "\n& two\n");
            Assert.Contains(Lang.T("& repeats the last insert, change, retype, word or lines with a text: none yet"), errors);
            Assert.Equal("one\nb\n", Text("n.md"));
        }
    }

    [Fact]
    public void PeekBack_WithAFileThatCannotBeRead_SaysSo_AndADeletedWindowIsNotTheLast()
    {
        File.WriteAllText(In("work", "a.md"), "A1\nA2\nA3\n");
        Run("peek a.md 1-1\nps one\npeek a.md 3-3\nps two\n");
        // (the window brought back last taken out of peeks.txt by hand)
        var reader = new ChangingReader("pb two\npb\n", 2, () => File.WriteAllLines(PeekMarks.FilePath,
            File.ReadAllLines(PeekMarks.FilePath).Where(line => !line.StartsWith("two"))));
        var output = new StringWriter();
        Shell.Run(new ShellSession(reader, output, new StringWriter(), In("work"), false));
        Assert.Contains("A1", output.ToString());
        using var locked = File.Open(PeekMarks.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
        var (_, errors, _, _) = Run("pb\npeek saved\n");
        Assert.DoesNotContain(Lang.T("No peeks saved yet: peek save keeps the window of the last peek"), errors);
        Assert.Contains(PeekMarks.FileName + ": ", errors);
    }

    [Fact]
    public void Preset_LeavesOutAnEmptyLanguage_AndAnInvalidPasteBin_OnceEach()
    {
        FileIo.ApplyDefaultSettings();
        PresetFile("lang", "language=\n");
        var (output, errors, _, _) = Run("preset show lang\npreset lang\n");
        Assert.Contains(Lang.F("{0}: no settings changed", "lang"), output);
        Assert.DoesNotContain(Lang.F("{0}: the settings are like this now", "lang"), output);
        Assert.EndsWith(Lang.F("Not taken, as they cannot be used here: {0}", "language") + "\n", errors.Replace("\r", string.Empty));
        // pastebin=maybe is not taken, so it is on as before, and is not made to write over
        Run("set pastebinfile " + In("work", "novel.md") + "\nset pastebin true\nset pastebinappend true\n");
        PresetFile("odd", "pastebin=maybe\npastebinappend=false\npastebinfile=" + In("nowhere", "x.txt") + "\n");
        (_, errors, _, _) = Run("preset odd\n", yes: true);
        Assert.EndsWith(Lang.F("Not taken, as they cannot be used here: {0}", "pastebinfile, pastebin, pastebinappend") + "\n", errors.Replace("\r", string.Empty));
        Assert.True(SystemClipboard.PasteBinAppend);
        FileIo.ApplyDefaultSettings();
    }

    [Fact]
    public void ARefusedLineCommand_ThatChangesNothing_KeepsAmpersand_AndOpenTakesOneRegister()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\n");
        Run("open n.md\n+1! one\n+0\n& two\n");
        Assert.Equal("two\nb\nc\n", Text("n.md"));
        var (_, errors, _, _) = Run("open n.md\nreg x = +2\nopen $x +3\n");
        Assert.Contains(Lang.T("Open what? open notes.md, or open 3 (a row of the last list)"), errors);
        // A register set to another again since the line was kept
        CommandHistory.Clear();
        try
        {
            CommandHistory.Add("$b");
            (_, errors, _, _) = Run("reg b = !!\n!!\n");
            Assert.Contains(Lang.T("again, !n and !! are refused in a run: it would repeat itself"), errors);
        }
        finally
        {
            CommandHistory.Clear();
        }
    }

    // The row of the line typed after some keys, and the column of the cursor
    private static (string Row, int Cursor) RowAfter(string start, int width, string keys, int? normalAt = null)
    {
        var queue = new Queue<ConsoleKeyInfo>(keys.Select(KeyOf));
        var output = new StringWriter();
        var reader = new ShellLineReader(() => queue.Count > 0 ? queue.Dequeue() : throw new OperationCanceledException(), output,
            () => width, (line, _) => line);
        Assert.Throws<OperationCanceledException>(() => reader.Read("$file:2> ", true, start, normalAt));
        return RowAndColumn(output);
    }

    // The row drawn last by a line reader, and the column of the cursor (the row written again up to it)
    private static (string Row, int Column) RowAndColumn(StringWriter output)
    {
        var parts = output.ToString().Split('\r');
        return (parts[^2].TrimEnd(), TextMetrics.WidthOf(parts[^1]));
    }

    // The key of a char of a script of keys: "\n" Enter, "^" Shift+Enter, Esc, Ctrl+C and Ctrl+D by the control chars
    private static ConsoleKeyInfo KeyOf(char c) => c switch
    {
        '\n' or '^' => new ConsoleKeyInfo('\r', ConsoleKey.Enter, c == '^', false, false),
        '\u001b' => new ConsoleKeyInfo(c, ConsoleKey.Escape, false, false, false),
        '\u0003' => new ConsoleKeyInfo(c, ConsoleKey.C, false, false, true),
        '\u0004' => new ConsoleKeyInfo(c, ConsoleKey.D, false, false, true),
        _ => new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false)
    };

    [Theory]
    [InlineData("x")]
    [InlineData("\u6f22")]
    public void ALineWiderThanTheWindow_ShowsTheCharTheCursorIsOn(string letter)
    {
        Shell.EditMode = Shell.VimEditMode;
        foreach (var width in Enumerable.Range(20, 60))
        {
            foreach (var length in (int[])[60, 61, 200])
            {
                var text = string.Concat(Enumerable.Repeat(letter, length)) + ".";
                // At the end of the line: the last char is shown, in Normal mode ($, k to the line, Esc) and Insert mode (A)
                foreach (var keys in (string[])["", "\u001b", "\u001b0$", "\u001b0A"]) Assert.EndsWith(".", RowAfter(text, width, keys).Row);
                var (row, cursor) = RowAfter(text, width, string.Empty, text.Length);
                Assert.EndsWith(".", row);
                Assert.Equal(TextMetrics.WidthOf(row) - 1, cursor);
                // And on the way there
                foreach (var steps in (int[])[1, 10, 37, 59])
                {
                    (row, cursor) = RowAfter(text, width, "\u001b0" + new string('l', steps));
                    Assert.True(TextMetrics.WidthOf(row) > cursor, width + " " + length + " " + steps);
                    Assert.True(TextMetrics.WidthOf(row) < width);
                }
            }
        }
    }

    // The keys of a script (KeyOf) at a terminal, in a window
    private (string Output, string Errors, ShellSession Session) Keys(string keys, int height = 12, int width = 80)
    {
        var queue = new Queue<ConsoleKeyInfo>(keys.Select(KeyOf));
        var (output, errors) = (new StringWriter(), new StringWriter());
        (Shell.PeekEnter, Shell.Markers) = (true, true);
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), true) { WindowSize = () => (width, height) };
        session.ReadLinesWith(queue.Dequeue, () => width);
        Shell.Run(session);
        return (output.ToString().Replace("\r\n", "\n"), errors.ToString(), session);
    }

    // The peeks in what was written, by where they are ("lines 8-12 of 40")
    private static List<string> WindowsShown(string output) =>
        [.. System.Text.RegularExpressions.Regex.Matches(output, @"lines (\d+-\d+) of").Select(match => match.Groups[1].Value)];

    [Fact]
    public void ShiftEnter_AfterAPeek_MovesTheWindowUp_AsEnterMovesItDown()
    {
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 5;
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 40).Select(n => "Line " + n + "\n")));
        var (output, errors, _) = Keys("peek n.md +10\n\n\n^^^\n\u0004");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(["10-14", "12-16", "14-18", "12-16", "10-14", "8-12", "10-14"], WindowsShown(output));
        // To the top, and told there (nothing shown again)
        (output, _, _) = Keys("peek n.md +4\n^^^^\n\u0004");
        Assert.Equal(["4-8", "2-6", "1-5", "3-7"], WindowsShown(output));
        Assert.Equal(2, output.Split(Lang.F("The top of {0}", "n.md")).Length - 1);
        // Past a blank, and in Normal mode
        Assert.Equal(["10-14", "8-12", "6-10"], WindowsShown(Keys("peek n.md +10\n  ^\u001b^\u0004").Output));
        // The step of the setting; off; and not after another command
        Shell.EnterStep = 4;
        Assert.Equal(["20-24", "16-20"], WindowsShown(Keys("peek n.md +20\n^\u0004").Output));
        Shell.EnterStep = Shell.DefaultEnterStep;
        Assert.Equal(["20-24"], WindowsShown(Keys("peek n.md +20\npwd\n^\u0004").Output));
        Assert.Equal(["20-24", "18-22"], WindowsShown(Keys("peek n.md +20\n^\u0004").Output));
    }

    [Fact]
    public void ShiftEnter_WithText_IsEnter_AlsoWhileTypingLines()
    {
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 5;
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 40).Select(n => "Line " + n + "\n")));
        var (output, _, _) = Keys("peek n.md +10\nplus^peek n.md +20^\u0004");
        Assert.Equal(["10-14", "20-24"], WindowsShown(output));
        Keys("input n.md +1\nNEW^^more^.^\u0004");
        Assert.StartsWith("NEW\n\nmore\nLine 1\n", Text("n.md"));
    }

    [Fact]
    public void ShiftEnter_SkipsNoLine_WhenLinesWrap()
    {
        Shell.PeekLinesAuto = true;
        Shell.EnterStep = 6;
        var lines = Enumerable.Range(1, 40).Select(n => "Line " + n + string.Concat(Enumerable.Repeat(" word", n % 3 == 0 ? 60 : 5)));
        File.WriteAllText(In("work", "n.md"), string.Concat(lines.Select(line => line + "\n")));
        foreach (var height in (int[])[8, 12, 20])
        {
            var (output, _, _) = Keys("peek n.md +40\n" + new string('^', 45) + "\u0004", height, 60);
            var windows = WindowsShown(output).Select(window => window.Split('-').Select(int.Parse).ToArray()).ToList();
            Assert.Equal(1, windows[^1][0]);
            foreach (var (above, below) in windows.Skip(1).Zip(windows))
            {
                Assert.True(above[0] < below[0], height + ": " + above[0] + " " + below[0]);
                Assert.True(above[1] >= below[0] - 1, height + ": " + above[1] + " " + below[0]);
            }
        }

        Shell.EnterStep = Shell.DefaultEnterStep;
    }

    [Fact]
    public void ShiftEnter_KeepsTheLineWorkedOn_AndHelpTellsOfIt()
    {
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 5;
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 40).Select(n => "Line " + n + "\n")));
        var (output, _, _) = Keys("open n.md +20\n^^insert @ after\n\u0004");
        Assert.Contains("line 21 put in", output);
        Assert.Contains("Shift+Enter", Run("help enter\n").Output);
        Assert.DoesNotContain("peekstep", Run("help enter\n").Output);
    }

    // A window with the shell in it, from the first prompt on: the canvas, the window and the shell, which ends with it.
    // "shownEvery" long: nothing is shown on the way, so the pictures are those of the reads, on a slow computer too
    private async Task InTheWindow(int columns, int rows, Func<AsciiCanvas.CellCanvas, SplitWindow, Task, Task> test, int shownEvery = 30)
    {
        using var canvas = new AsciiCanvas.CellCanvas(columns, rows);
        canvas.ScrollbackLimit = 1000;
        using var window = new SplitWindow(canvas) { ShownEvery = shownEvery };
        AsciiCanvas.TerminalConsole.Attach(window.Input);
        var shell = Task.Run(() => Shell.Run(window, In("work")));
        try
        {
            Assert.True(await Until(() => AtThePrompt(canvas)), RowsOf(canvas));
            await test(canvas, window, shell);
        }
        finally
        {
            canvas.Close();
            // (not thrown from here: it would hide what the test found)
            await Task.WhenAny(shell, Task.Delay(TimeSpan.FromSeconds(20)));
            AsciiCanvas.TerminalConsole.Detach(window.Input);
        }

        Assert.True(shell.IsCompletedSuccessfully);
    }

    private static bool AtThePrompt(AsciiCanvas.CellCanvas canvas) =>
        RowOf(canvas, canvas.Rows - 1).EndsWith("work>", StringComparison.Ordinal);

    private static void TypeLine(AsciiCanvas.CellCanvas canvas, string line)
    {
        canvas.Input.Post(new AsciiCanvas.TextEvent(line));
        canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
    }

    // The pictures a window publishes, each with its rows, from the Enter of a line typed (a line before it is not counted)
    private async Task<List<string>> Pictures(string line, Func<AsciiCanvas.CellCanvas, bool> done, string before = "")
    {
        List<string> pictures = [];
        await InTheWindow(90, 30, async (canvas, _, _) =>
        {
            var counting = false;
            canvas.Presented += () =>
            {
                lock (pictures)
                {
                    if (counting) pictures.Add(RowsOf(canvas));
                }
            };
            if (before.Length > 0)
            {
                canvas.Input.Post(new AsciiCanvas.TextEvent(before));
                Assert.True(await Until(() => RowOf(canvas, 29).EndsWith(before, StringComparison.Ordinal)), RowsOf(canvas));
                canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
                Assert.True(await Until(() => AtThePrompt(canvas)), RowsOf(canvas));
            }

            canvas.Input.Post(new AsciiCanvas.TextEvent(line));
            Assert.True(await Until(() => RowOf(canvas, 29).EndsWith(line, StringComparison.Ordinal)), RowsOf(canvas));
            // (the picture of the line typed is out)
            await Task.Delay(30);
            lock (pictures) counting = true;
            canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
            Assert.True(await Until(() => done(canvas)), RowsOf(canvas));
            await Task.Delay(60);
        }, 60000);
        lock (pictures) return [.. pictures];
    }

    [Theory]
    [InlineData("peek n.md +50")]
    [InlineData("help")]
    public async Task TheWindow_ShowsWhatACommandWrites_AsFewPictures(string command)
    {
        Shell.Paging = false;
        Shell.SyntaxColors = true;
        (Shell.Markers, Shell.PeekLinesAuto) = (true, true);
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line **" + n + "** of `code`\n")));
        var pictures = await Pictures(command, AtThePrompt, command);

        // (the one before the next key is awaited; the prompt is there in each, so none is of a command at work)
        Assert.InRange(pictures.Count, 1, 2);
        Assert.All(pictures, picture => Assert.EndsWith("work>", picture));
    }

    [Fact]
    public async Task TheWindow_ShowsAQuestion_BeforeItWaitsForTheAnswer()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");

        var pictures = await Pictures("change n.md +1", canvas => RowsOf(canvas).Contains("Delete line 1 of n.md?"));

        Assert.Contains("N No", pictures[^1]);
        Assert.Equal("one\ntwo\n", Text("n.md"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheWindow_GivesTextTypedAheadAtAPause_ToTheQuestionAfterIt(bool completion)
    {
        Shell.Paging = true;
        (Shell.Separator, Shell.InfoLine) = (true, Shell.DefaultInfoLine);
        // (with the setting completion off the prompt is read as a line too, from the same queue)
        Shell.Completion = completion;
        try
        {
            // (a small window: the question comes after a pause; "yy" as one text, from an IME or typed fast)
            await InTheWindow(44, 7, async (canvas, _, shell) =>
            {
                TypeLine(canvas, "protect off");
                Assert.True(await Until(() => RowsOf(canvas).Contains("-- More")), RowsOf(canvas));
                canvas.Input.Post(new AsciiCanvas.TextEvent("yy"));
                Assert.True(await Until(() => RowOf(canvas, canvas.Rows - 1).EndsWith(": y", StringComparison.Ordinal)),
                    RowsOf(canvas));
                canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
                Assert.True(await Until(() => FileRules.Unprotected), RowsOf(canvas));
                // (what is told after the answer fills the page too)
                bool Prompted() => RowOf(canvas, canvas.Rows - 1).EndsWith("work [unprotected]>", StringComparison.Ordinal);
                Assert.True(await Until(() => RowsOf(canvas).Contains("-- More") || Prompted()), RowsOf(canvas));
                if (!Prompted()) canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
                // (and nothing of it is left for the prompt)
                Assert.True(await Until(Prompted), RowsOf(canvas));
                TypeLine(canvas, "exit");
                await shell.WaitAsync(TimeSpan.FromSeconds(20));
            });
        }
        finally
        {
            FileRules.Unprotected = false;
            Shell.Completion = true;
        }
    }

    [Fact]
    public async Task TheWindow_ShowsAllOfIt_WhenBeelineEnds()
    {
        await InTheWindow(90, 30, async (canvas, window, shell) =>
        {
            TypeLine(canvas, "exit");
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Contains("> exit", RowsOf(canvas));
            window.Output.WriteLine("at once");
            Assert.Contains("at once", RowsOf(canvas));
        }, 60000);
    }

    [Fact]
    public async Task TheWindow_ShowsThePauseOfALongOutput()
    {
        Shell.Paging = true;

        var pictures = await Pictures("help", canvas => RowsOf(canvas).Contains("-- More"));

        Assert.Contains("-- More", pictures[^1]);
    }

    [Fact]
    public async Task TheWindow_ShowsWhatIsWrittenMeanwhile_WhenACommandTakesLong()
    {
        using var canvas = new AsciiCanvas.CellCanvas(60, 10);
        using var window = new SplitWindow(canvas);
        window.Shown(() => 0);
        window.Output.WriteLine("on the way");
        // (nothing yet: it is held back, and shown a moment later, without another write or a key)
        Assert.True(await Until(() => RowsOf(canvas).Contains("on the way")));
        window.Output.WriteLine("and more");
        Assert.True(await Until(() => RowsOf(canvas).Contains("and more")));
        // Shown at once when asked, and from there at each write
        window.Shown(() => 0);
        window.Output.WriteLine("the end");
        window.Show();
        Assert.Contains("the end", RowsOf(canvas));
        window.Output.WriteLine("after it");
        Assert.Contains("after it", RowsOf(canvas));
        // A read that fails (the window closed) holds nothing back
        Assert.Throws<OperationCanceledException>(() => window.Shown<int>(() => throw new OperationCanceledException()));
        window.Output.WriteLine("closed");
        Assert.Contains("closed", RowsOf(canvas));
    }

    [Fact]
    public async Task TheWindow_ShowsEachPictureWhole()
    {
        (Shell.Markers, Shell.PeekLinesAuto) = (true, true);
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + "\n")));

        var pictures = await Pictures("peek n.md +50", canvas => RowsOf(canvas).Contains("50-") && AtThePrompt(canvas), "peek n.md +50");

        // (no picture with some of the lines alone)
        Assert.Contains("lines 50-", pictures[^1]);
        Assert.All(pictures, picture => Assert.Contains("lines 50-", picture));
    }

    [Fact]
    public async Task TheWindow_WithoutLineEditing_ShowsWhatIsTyped()
    {
        (Shell.Completion, Shell.Paging) = (false, false);
        try
        {
            // (what is typed is shown, and what the command writes is one picture here too, not one for each line; the
            // line read has some too)
            var pictures = await Pictures("echo typed", canvas => RowsOf(canvas).Contains(" typed\n") && AtThePrompt(canvas));
            Assert.EndsWith("work>", pictures[^1]);
            pictures = await Pictures("help", AtThePrompt, "help");
            Assert.InRange(pictures.Count, 1, 8);
        }
        finally
        {
            Shell.Completion = true;
        }
    }

    // The rows of the line at the prompt, as the keys of a script are typed: what is shown, with the cursor as a column
    private (string Row, int Column, string Errors, string Output) AtPrompt(string commands, string keys, int width = 40)
    {
        var queue = new Queue<ConsoleKeyInfo>((commands + keys).Select(KeyOf));
        var (output, errors, prompt) = (new StringWriter(), new StringWriter(), new StringWriter());
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), true) { PromptOutput = prompt };
        session.ReadLinesWith(() => queue.Count > 0 ? queue.Dequeue() : throw new OperationCanceledException(), () => width);
        try
        {
            Shell.Run(session);
        }
        catch (OperationCanceledException)
        {
        }

        var (row, column) = RowAndColumn(prompt);
        return (row, column, errors.ToString(), output.ToString());
    }

    private const string LongLine = "This is some example text that I would like to edit a part of, as it would be too long to see.";

    [Theory]
    [InlineData("get +2 /would", "would like")]
    [InlineData("g+2/would", "would like")]
    [InlineData("a -e +2 /would", "would like")]
    [InlineData("a-e+2/would", "would like")]
    [InlineData("input -e n.md +2 /would", "would like")]
    [InlineData("get n.md +2 /WOULD", "would like")]
    [InlineData("a-e%+2/would like", "would like")]
    [InlineData("g+2/edi*", "edit a")]
    [InlineData("g+2/\"part of\"", "part of")]
    [InlineData("g+2/part of,", "part of,")]
    [InlineData("g+2/ould b", "would be")]
    public void ALineBroughtToThePrompt_HasTheCursorOnTheText(string command, string at)
    {
        File.WriteAllText(In("work", "n.md"), "one\n" + LongLine + "\nthree\n");
        var (row, column, errors, _) = AtPrompt("open n.md\n" + command + "\n", string.Empty);
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith("$file:2> ", row);
        Assert.StartsWith(at, row[column..]);
        // In the middle of the row (30 columns after the prompt)
        if (at == "would like") Assert.Equal("$file:2> ".Length + 15, column);
        Assert.True(row.Length <= 39);
    }

    [Fact]
    public void ALineBroughtToThePrompt_WithAText_IsEditedThere_AndWrittenWhole()
    {
        File.WriteAllText(In("work", "n.md"), "one\n" + LongLine + "\nthree\n");
        AtPrompt("open n.md\n", "g+2/would\nREALLY \n");
        Assert.Equal("one\n" + LongLine.Replace("I would like", "I REALLY would like") + "\nthree\n", Text("n.md"));
        // With the keys of Vim: Esc goes on the char before the cursor, as after any typing
        AtPrompt("open n.md\n", "g+2/REALLY\n\u001bwdw\n");
        Assert.Equal("one\n" + LongLine + "\nthree\n", Text("n.md"));
        // input -e goes on with lines typed below it, at their ends
        AtPrompt("open n.md\n", "a-e+2/some\nSOME \nbelow\n.\n");
        Assert.Equal("one\n" + LongLine.Replace("some", "SOME some") + "\nbelow\nthree\n", Text("n.md"));
        // Without a line: the line you are at
        AtPrompt("open n.md +4\n", "g /ree\nX\na -e /three\nY\n.\n");
        // (the cursor is at the start of the word, also when the text is a part of it)
        Assert.EndsWith("YXthree\n", Text("n.md"));
        // Ctrl+C leaves it
        var before = Text("n.md");
        AtPrompt("open n.md\n", "g+2/would\nXXX\u0003");
        Assert.Equal(before, Text("n.md"));
    }

    [Theory]
    [InlineData("get +2 /nothing")]
    [InlineData("a-e+2/nothing here")]
    public void ATextThatIsNotInTheLine_BringsNoLine(string command)
    {
        File.WriteAllText(In("work", "n.md"), "one\n" + LongLine + "\nthree\n");
        EventLog.Clear();
        // (what is typed next is a command, not text)
        var (_, _, errors, output) = AtPrompt("open n.md\n" + command + "\necho still here\n", string.Empty);
        Assert.Contains("nothing", errors);
        Assert.Contains("still here", output);
        Assert.Equal("one\n" + LongLine + "\nthree\n", Text("n.md"));
        Assert.DoesNotContain(EventLog.All, line => line.Contains("nothing"));
    }

    [Fact]
    public void ATextAfterLines_IsRefusedForMoreThanOne_AndUsesTheLastSearch()
    {
        File.WriteAllText(In("work", "n.md"), "one\n" + LongLine + "\nthree\n");
        Assert.Contains(Lang.T("A text goes with one line: g +12 /text"), AtPrompt("open n.md\ng+1-2/would\n", string.Empty).Errors);
        // "/" alone: the text searched for with peek
        var (row, column, _, _) = AtPrompt("peek n.md /would\ng /\n", string.Empty);
        Assert.StartsWith("would", row[column..]);
        Assert.Contains(Lang.F("The last search finds nothing in line {0}", 1), AtPrompt("peek n.md /would\ng +1 /\n", string.Empty).Errors);
        Assert.Contains(Lang.T("Nothing searched yet: peek notes.md /storm"), AtPrompt("open n.md\ng +1 /\n", string.Empty).Errors);
        // A value put in, and a text of input without -e is text, as before
        (row, column, _, _) = AtPrompt("open n.md\nreg w = like to\ng +2 /$w\n", string.Empty);
        Assert.StartsWith("like to", row[column..]);
        AtPrompt("open n.md\n", "a +2 /text\n\n.\n");
        Assert.Equal("one\n/text\n" + LongLine + "\nthree\n", Text("n.md"));
    }

    [Fact]
    public void TheCursorOnAText_IsInTheMiddleOfTheRow_OrTheRowIsFull()
    {
        Shell.EditMode = Shell.VimEditMode;
        foreach (var width in (int[])[20, 33, 60, 120])
        {
            for (var at = 0; at <= 100; at++)
            {
                var text = string.Concat(Enumerable.Range(0, 100).Select(n => (char)('a' + n % 26)));
                var output = new StringWriter();
                var reader = new ShellLineReader(() => throw new OperationCanceledException(), output, () => width, (line, _) => line);
                Assert.Throws<OperationCanceledException>(() => reader.Read("> ", true, text, cursorAt: at));
                var (row, column) = RowAndColumn(output);
                (row, column, var room) = (row[2..], column - 2, width - 3);
                if (at < 100) Assert.Equal(text[at], row[column]);
                Assert.Equal(Math.Min(100, room - 1), row.Length);
                if (at > room && at < 100 - room) Assert.Equal(room / 2, column);
            }
        }
    }

    [Fact]
    public async Task TheWindow_ShowsThePartOfALongLine_WithTheText()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Repeat("before ", 30)) + "would like " +
            string.Concat(Enumerable.Repeat("after ", 30)));
        var pictures = await Pictures("get n.md +1 /would", canvas => RowOf(canvas, 29).Contains("before would like after"));
        var row = pictures[^1].ReplaceLineEndings("|").Split('|').Last(line => line.Trim().Length > 0)["29: ".Length..];
        var prompt = row.IndexOf('>') + 2;
        Assert.True(row.IndexOf("would", StringComparison.Ordinal) == prompt + ((89 - prompt) / 2), "[" + row + "]");
        Assert.Contains("before would like after", row);
        Assert.InRange(row.TrimEnd().Length, 85, 90);
    }

    [Fact]
    public void ALineBroughtWithAText_GoesBackToTheEnd_WhenBroughtAgain()
    {
        File.WriteAllText(In("work", "n.md"), "one\nsome would like text\nthree\n");
        // (Esc and $ go to the end, a goes on there; .u brings the line back without the last word)
        AtPrompt("open n.md\n", "g+2/would\n\u001b$a .u\nLAST\n");
        Assert.Equal("one\nsome would like LAST\nthree\n", Text("n.md"));
    }

    [Fact]
    public void ATextThatIsAPath_IsTheFile_AndAValueWithBlanksIsPutInAsItIs()
    {
        File.WriteAllText(In("work", "n.md"), "one\n" + LongLine + "\nthree\n");
        foreach (var command in (string[])["a -e /not/there.md", "a -e /gone.md +1", "a -e /gone.md bottom", "get /not/there.md 1", "get /gone.md +1", "get /gone.md 1-2"])
        {
            var errors = AtPrompt("open n.md\n" + command + "\n", string.Empty).Errors;
            Assert.Contains("Not found", errors);
        }

        var (row, column, _, _) = AtPrompt("open n.md\nreg w = to edit\ng +2 /like $w\n", string.Empty);
        Assert.StartsWith("like to edit", row[column..]);
    }

    [Theory]
    [InlineData("say, yes", "peek n.md /,\ng /\n", ", yes")]
    [InlineData("one two", "peek n.md /wo\ng /\n", "two")]
    [InlineData("a ... b", "peek -x n.md /[.]+\ng /\n", "... b")]
    [InlineData("this and/or that", "open n.md\ng /and/or\n", "and/or")]
    [InlineData("this and/or that", "open n.md\na-e/and/or\n", "and/or")]
    [InlineData("in users here", "open n.md\ng /users\n", "users")]
    [InlineData("one two", "open n.md\ng % /two\n", "two")]
    [InlineData("one two", "open n.md\ng%/two\n", "two")]
    [InlineData("one two", "open n.md\nget n.md /two\n", "two")]
    [InlineData("one two", "open n.md\ng+1/\"two\"\n", "two")]
    [InlineData("one /two three", "open n.md\ng +1 /two three\n", "two three")]
    [InlineData("one two", "open n.md\ng /one two\n", "one two")]
    [InlineData("1 12 tea", "open n.md\ng /1 12 tea\n", "1 12 tea")]
    [InlineData("a part OF, b", "open n.md\ng+1/\"part of, \"\n", "part OF,")]
    [InlineData("one two", "peek n.md /two\nopen n.md\ng @ /\" \"\n", "two")]
    [InlineData("like to edit", "open n.md\nreg w = to edit\na -e /like $w\n", "like to edit")]
    public void ATextToLookFor_IsFound(string line, string commands, string at)
    {
        File.WriteAllText(In("work", "n.md"), line + "\n");
        var (row, column, errors, _) = AtPrompt(commands, string.Empty, 60);
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith("$file:1> ", row);
        Assert.StartsWith(at, row[column..]);
    }

    [Fact]
    public void ATextToLookFor_InALineOfAnotherFile_NeedsTheLine_AndOneLine()
    {
        File.WriteAllText(In("work", "n.md"), "see todo.md\n");
        File.WriteAllText(In("work", "other.md"), "one\nsee two\n");
        var usage = Lang.T("Give the lines: g, g +12, g 20-37, g notes.md 20-37");
        Assert.Contains(usage, AtPrompt("open n.md\nget other.md /two\n", string.Empty).Errors);
        // A text in a register is no text to look for (as for words)
        Assert.Contains(usage, AtPrompt("open n.md\nreg x = /todo\ng $x\n", string.Empty).Errors);
        // A range is refused, also when the last line of the file ends it
        Assert.Contains(Lang.T("A text goes with one line: g +12 /text"), AtPrompt("open other.md\ng 2-99 /two\n", string.Empty).Errors);
        // A file in a register that is not there is not taken for a text
        Assert.Contains("Not found", AtPrompt("open n.md\nreg f = /todo.md\nget $f 1\n", string.Empty).Errors);
        Assert.Contains("Not found", AtPrompt("open n.md\nreg f = /todo.md\na -e $f +1\n", string.Empty).Errors);
        Assert.Contains(Lang.T("Unknown command"), AtPrompt("open n.md\nG+1\n", string.Empty).Errors);
        Assert.Equal("see todo.md\n", Text("n.md"));
        // input without -e: a text, with the value of a register as it is
        AtPrompt("reg w = to edit\n", "open n.md\na +1 /like $w\n\n.\n");
        Assert.Equal("/like to edit\nsee todo.md\n", Text("n.md"));
        // (the text of the command before is not that of the next)
        AtPrompt("open n.md\n", "g +1 /like\n\na +1 new\n\n.\n");
        Assert.Equal("new\n/like to edit\nsee todo.md\n", Text("n.md"));
        // A full path that is there is the file
        var path = In("work", "other.md");
        if (Path.GetPathRoot(path) is { Length: > 1 } root) path = "/" + path[root.Length..].Replace('\\', '/');
        Assert.StartsWith("$file:2> ", AtPrompt("open n.md\na -e " + path + " /two\n", string.Empty).Row);
        Assert.Contains(usage, AtPrompt("open n.md\nget " + path + "\n", string.Empty).Errors);
    }

    [Fact]
    public void ATextToLookFor_InTheLastSearch_WithBlanksAlone_IsTold()
    {
        File.WriteAllText(In("work", "n.md"), "one two\nthree\n");
        Assert.Contains(Lang.F("The last search finds nothing in line {0}", 2), AtPrompt("peek n.md /two\ng +2 /\"  \"\n", string.Empty).Errors);
    }

    [Theory]
    [InlineData("flag \U0001F1E9\U0001F1F0 end", "\U0001F1F0")]
    [InlineData("dev \U0001F469\u200D\U0001F4BB end", "\U0001F4BB")]
    [InlineData("cafe\u0301 end", "\u0301")]
    public void ATextInsideACharacter_HasTheCursorBeforeTheCharacter(string line, string text)
    {
        File.WriteAllText(In("work", "n.md"), line + "\n");
        AtPrompt("open n.md\n", "g+1/" + text + "\nX\n");
        var written = Text("n.md").TrimEnd('\n');
        var at = written.IndexOf('X');
        Assert.Equal(line, written.Remove(at, 1));
        Assert.Contains(at, System.Globalization.StringInfo.ParseCombiningCharacters(line));
    }

    [Fact]
    public void ALineBroughtWithAText_StaysInPlace_WhileItIsTyped()
    {
        File.WriteAllText(In("work", "n.md"), LongLine + "\n");
        var (row, column, _, _) = AtPrompt("open n.md\n", "g+1/would\n");
        var (after, next, _, _) = AtPrompt("open n.md\n", "g+1/would\nXX");
        Assert.Equal(column + 2, next);
        Assert.Equal(row[..column], after[..column]);
        // Esc goes one char left, and l is back on the text
        Assert.StartsWith("$file:1> ", row);
        AtPrompt("open n.md\n", "g+1/would\n\u001blcwWILL\n");
        Assert.Equal(LongLine.Replace("would like", "WILL like") + "\n", Text("n.md"));
    }

    [UnixFact]
    public void ATextToLookFor_ThatIsTheNameOfADirectory_IsFound_AndAFullPathIsTheFile_Unix()
    {
        File.WriteAllText(In("work", "n.md"), "in tmp here\n");
        Assert.StartsWith("tmp", AtPrompt("open n.md\ng /tmp\n", string.Empty, 60) is var (row, column, _, _) ? row[column..] : string.Empty);
        var path = In("work", "n.md");
        Assert.StartsWith("here", AtPrompt("get " + path + " 1 /here\n", string.Empty, 60) is var (full, at, _, _) ? full[at..] : string.Empty);
        Assert.StartsWith("here", AtPrompt("a -e " + path + " /here\n", string.Empty, 60) is var (edited, place, _, _) ? edited[place..] : string.Empty);
    }

    [Theory]
    [InlineData(40, 60)]
    [InlineData(40, 37)]
    [InlineData(60, 70)]
    [InlineData(25, 30)]
    public void InputEndedWithTwoDots_MoreLinesThanFit_HasTheLastAtTheBottom_OfTheWholeWindow(int height, int typed)
    {
        FileIo.SaveSettings();
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 200).Select(n => "Line " + n + "\n")));

        var (shown, _, _) = InWindow("set peeklines auto\na n.md +100\n" + string.Concat(Enumerable.Range(1, typed).Select(n => "NEW Line " + n + "\n")) + "..\n", (80, height));

        var lines = shown.Where(line => line.Text.Contains("Line ", StringComparison.Ordinal)).ToList();
        Assert.All(lines, line => Assert.Contains("NEW Line", line.Text));
        Assert.EndsWith("NEW Line " + typed, lines[^1].Text);
        Assert.InRange(lines.Count, height - 8, height);
    }

    [Theory]
    [InlineData(5, "10-14")]
    [InlineData(6, "11-15")]
    [InlineData(7, "12-16")]
    [InlineData(1, "8-12")]
    public void InputEndedWithTwoDots_WithoutAWindow_ShowsTheLastLineTyped(int typed, string window)
    {
        (Shell.PeekLinesAuto, Shell.PeekLines, Shell.Markers) = (false, 5, true);
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 40).Select(n => "Line " + n + "\n")));
        Assert.Equal([window], WindowsShown(Keys("a n.md +10\n" + string.Concat(Enumerable.Repeat("new\n", typed)) + "..\n\u0004", 2).Output));
    }

    [Fact]
    public void InputEndedWithTwoDots_TakesATallLineAbove_WhenTheWindowIsNearerTheMiddleWithIt()
    {
        Shell.Paging = false;
        FileIo.SaveSettings();
        var tall = " " + string.Concat(Enumerable.Repeat("word ", 14));
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "Line " + n + (n % 3 == 0 ? tall : string.Empty) + "\n")));

        var output = InWindow("set peeklines auto\na n.md +8\nNEW Line 1\n..\n", (30, 12)).Output;

        // (the tall line too: the rows above and below are nearer alike with it)
        Assert.Contains("   6  Line 6", output);
        Assert.DoesNotContain("   5  Line 5", output);
        Assert.Contains("   9  Line 8", output);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(12)]
    public void ShiftEnter_WithAStepLargerThanTheWindow_SkipsNoLine(int height)
    {
        (Shell.PeekLinesAuto, Shell.PeekLines, Shell.EnterStep) = (false, 5, 9);
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "Line " + n + "\n")));
        Assert.Equal(["30-34", "25-29", "20-24", "15-19"], WindowsShown(Keys("peek n.md +30\n^^^\u0004", height).Output));
    }

    [Fact]
    public async Task TheWindow_PresentsNothing_WhileACommandWorks_AndNotLongAfterItBegan()
    {
        Shell.InfoLine = Shell.DefaultInfoLine;
        using var canvas = new AsciiCanvas.CellCanvas(60, 10);
        using var window = new SplitWindow(canvas) { ShownEvery = 20 };
        window.ShowLines(["info"]);
        var (pictures, first, watch) = (0, 0L, System.Diagnostics.Stopwatch.StartNew());
        canvas.Presented += () =>
        {
            if (Volatile.Read(ref pictures) == 0) first = watch.ElapsedMilliseconds;
            Interlocked.Increment(ref pictures);
        };
        window.Shown(() =>
        {
            (pictures, first) = (0, 0);
            watch.Restart();
            return 0;
        });
        window.ShowLines(["info", "path"]);
        window.ShowLineMode(VimMode.Normal, null);
        // (a moment only: on a slow computer the first picture on the way may be there)
        var soFar = Volatile.Read(ref pictures);
        if (watch.ElapsedMilliseconds < 100) Assert.Equal(0, soFar);
        window.Output.WriteLine("more");
        Assert.True(await Until(() => Volatile.Read(ref pictures) > 0));
        Assert.True(first >= 100, first + " ms");
        // Shown: nothing comes on its own after it
        window.Show();
        await Task.Delay(60);
        canvas.Write(0, 0, "half");
        await Task.Delay(200);
        Assert.DoesNotContain("half", RowsOf(canvas));
        // Nor after the window is disposed
        window.Shown(() => 0);
        window.Dispose();
        canvas.Write(0, 0, "late");
        await Task.Delay(300);
        Assert.DoesNotContain("late", RowsOf(canvas));
    }

    [Theory]
    [InlineData("drop")]
    [InlineData("buffer other.md")]
    [InlineData("buffer new")]
    public void Undo_GoesPastTheChangesOfABufferThatIsGone(string command)
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "other.md"), "other\n");
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("buffer new\ninsert n.md bottom first\ninsert $buffer bottom a\nwrite b.md\n" + command + "\nchanges\nundo\nredo\nundo\nundo\necho $file\n", yes: true, terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\n", Text("n.md"));
        Assert.DoesNotContain("insert $buffer", output[output.LastIndexOf("  1  ", StringComparison.Ordinal)..]);
        Assert.Contains("Undone: insert n.md bottom first", output);
        Assert.Contains("Redone: insert n.md bottom first", output);
    }

    [Fact]
    public void Undo_OfABufferThatIsGone_IsToldWhenThereIsNothingElse_AndAnotherFileStays()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Shell.StartBuffer = false;
        var (output, _, _, _) = Run("buffer new\ninsert $buffer bottom a\nwrite b.md\ndrop\nundo\n", yes: true, terminal: true);
        Assert.Contains(Lang.T("Nothing to undo: the changes made here cannot be undone"), output);
        // Lines moved from the buffer stay in the file: undone, they would be nowhere
        (output, var errors, _, _) = Run("buffer new\ninsert $buffer bottom a\nlines $buffer 1 > n.md bottom cut\nwrite c.md\ndrop\nundo\nundo\nredo\n", yes: true, terminal: true);
        Assert.Equal((string.Empty, "one\na\n"), (errors, Text("n.md")));
        Assert.DoesNotContain("Undone", output);
        File.WriteAllText(In("work", "n.md"), "one\n");
        // Lines moved to the buffer are put back in the file, and not taken out again
        (output, errors, _, _) = Run("buffer new\nlines n.md 1 > $buffer bottom cut\nwrite e.md\ndrop\nundo\nredo\n", yes: true, terminal: true);
        Assert.Equal((string.Empty, "one\n"), (errors, Text("n.md")));
        Assert.Contains("Undone: lines n.md 1", output);
        Assert.Contains(Lang.T("Nothing to redo"), output);
        // Nor when it was undone before the buffer went
        (output, errors, _, _) = Run("buffer new\nlines n.md 1 > $buffer bottom cut\nundo\ndrop\nredo\n", yes: true, terminal: true);
        Assert.Equal((string.Empty, "one\n"), (errors, Text("n.md")));
        Assert.Contains(Lang.T("Nothing to redo"), output);
        // The step before the buffer was $file: $file is not the buffer that is gone
        (output, errors, _, _) = Run("buffer new\ninsert $buffer bottom a\ninsert n.md bottom x\nwrite d.md\ndrop\nundo\necho file $file\n", yes: true, terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Contains("file " + In("work", "n.md"), output);
    }

    [Theory]
    [InlineData("open n.md\ng 4-5\n\n\n", 4)]
    [InlineData("open n.md +3\ng\n\n", 3)]
    [InlineData("open n.md +3\ng\n\u0003", 3)]
    [InlineData("open n.md +3\nc @\n.\n", 3)]
    [InlineData("open n.md\nc +4-5\n.\n", 4)]
    [InlineData("open n.md\nc +1\n.\n", 1)]
    [InlineData("open n.md\ng 2-3\nX\n\n", 2)]
    [InlineData("open n.md +3\na -e\n\n.\n", 3)]
    public void GetAndC_WithNothingChanged_LeaveTheLineAtTheLine(string keys, int line)
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n4\n5\n6\n");
        Assert.Contains("at " + line + "\n", AtPrompt(keys + "echo at $line\n", string.Empty).Output.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void SomeLinesOfARegister_AreTold_WithTheCommandsThatTakeThem()
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n");
        var (_, errors, _, _) = Run("reg notes = echo a\nreg notes += echo b\npeek $notes[1-2]\npeek $notes\n");
        Assert.Contains(Lang.F("${0}[{1}] is more than one line: only insert, change, reg and echo take it", "notes", "1-2"), errors);
        Assert.Contains(Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", "notes"), errors);
    }

    private static string NumberedLines(int count) => string.Concat(Enumerable.Range(1, count).Select(n => "L" + n + "\n"));

    // A full path with "/" first, on Windows without the drive (the drive of the directory the shell is in)
    private string Rooted(string name) => In("work", name) is var path && Path.GetPathRoot(path) is { Length: > 1 } root
        ? "/" + path[root.Length..].Replace('\\', '/')
        : In("work", name);

    [Theory]
    // $line as it was, or the line asked for in a file not worked on yet
    [InlineData("open n.md +3\ni\n.\n", 3)]
    [InlineData("open n.md +3\ni\n.\ni\n.\n", 3)]
    [InlineData("open n.md +3\na +1\n.\n", 3)]
    [InlineData("open n.md +3\na top\n..\n", 3)]
    [InlineData("open n.md +3\na\n.\n", 3)]
    [InlineData("open n.md +3\na\nx\n.d\n.\n", 3)]
    [InlineData("open n.md +3\na -e +5\n\n.\n", 5)]
    [InlineData("i n.md\n.\n", 1)]
    [InlineData("a n.md\n.\n", 6)]
    [InlineData("a n.md +4\n.\n", 3)]
    public void InputEndedAtOnce_LeavesTheLine(string keys, int line)
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n4\n5\n6\n");
        Assert.Contains("at " + line + "\n", AtPrompt(keys + "echo at $line\n", string.Empty).Output.ReplaceLineEndings("\n"));
        File.WriteAllText(In("work", "empty.md"), string.Empty);
        Assert.Contains("at 0\n", AtPrompt("a empty.md\n.\necho at $line\n", string.Empty).Output.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("g $cmd +1\n\n")]
    [InlineData("g $cmd +1\n\u0003")]
    [InlineData("a $cmd\n.\n")]
    [InlineData("a -e $cmd +1\n\n.\n")]
    [InlineData("c $cmd +1\n.\n")]
    public void TheCommandsFile_IsNoFileWorkedOn_AlsoWhenNothingIsChanged(string keys)
    {
        File.WriteAllText(In("work", "m.md"), "one\ntwo\nthree\n");
        CommandHistory.Clear();
        var output = AtPrompt("open m.md +2\necho x\nagain edit\n" + keys + "echo at $file $line\n", string.Empty).Output;
        Assert.Contains("at " + In("work", "m.md") + " 2", output);
    }

    [Fact]
    public void C_StoppedHalfway_HasTheLineAtTheLastLineTyped()
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n");
        var keys = new Queue<ConsoleKeyInfo>("open n.md\nc +3\nnew\n.\necho at $line\n\u0004".Select(KeyOf));
        var (output, errors) = (new StringWriter(), new StringWriter());
        var session = new ShellSession(new StringReader(string.Empty), output, errors, In("work"), true);
        session.ReadLinesWith(() =>
        {
            // (another program writes the file before the "." is typed)
            if (keys.Count == "\n.\necho at $line\n\u0004".Length - 1) File.AppendAllText(In("work", "n.md"), "other\n");
            return keys.Dequeue();
        }, () => 80);
        Shell.Run(session);
        Assert.Contains("the old lines are kept", errors.ToString());
        Assert.Contains("at 3", output.ToString());
    }

    [Theory]
    [InlineData("buffer new")]
    [InlineData("buffer other.md")]
    [InlineData("drop")]
    public void Undo_NeverPutsThePlaceInAnotherBuffer(string command)
    {
        File.WriteAllText(In("work", "a.md"), NumberedLines(20));
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "other.md"), NumberedLines(30));
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("buffer a.md\ninsert n.md top ZZ\n" + command + "\nopen a.md\nundo\necho at $file\n", yes: true, terminal: true);
        Assert.Equal((string.Empty, "one\n"), (errors, Text("n.md")));
        Assert.Contains("at " + In("work", "n.md"), output);
    }

    [Fact]
    public void Drop_TakesTheBufferOutOfTheLastList_AndTheMessagesNameTheBuffer()
    {
        File.WriteAllText(In("work", "n.md"), "one two three\n");
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("buffer new\ninsert $buffer bottom x\nwrite f.md\ninsert $buffer bottom y\nwrite\npeek $buffer\ndrop\nopen 1\n", yes: true, terminal: true);
        Assert.DoesNotContain("$buffer.md", output + errors);
        Assert.Contains("No row 1", errors + output);
        (output, errors, _, _) = Run("buffer n.md\nclip words $buffer 1 1\nclip words $buffer 1 1-2\nclip words $buffer 1 1 cut\nclip words $buffer 1 1-2 cut\n", yes: true, terminal: true);
        Assert.DoesNotContain("buffers", output + errors);
        Assert.Contains(Lang.F("Word {0} of line {1} of {2}", 1, 1, "$buffer"), output);
    }

    [Fact]
    public void Undo_OfABuffer_TellsWhatThereIs()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Shell.StartBuffer = false;
        var none = Lang.T("Nothing to undo: no file has been changed since Beeline started");
        var lost = Lang.T("Nothing to undo: the changes made here cannot be undone");
        Assert.Contains(none, Run("buffer new\ndrop\nundo\n", yes: true, terminal: true).Output);
        // (all of it undone before)
        Assert.Contains(none, Run("buffer new\ninsert $buffer bottom a\nundo\ndrop\nundo\n", yes: true, terminal: true).Output);
        Assert.Contains(Lang.T("Nothing to redo"), Run("buffer new\ninsert $buffer bottom a\nundo\ndrop\nredo\n", yes: true, terminal: true).Output);
        Assert.Contains(lost, Run("buffer new\ninsert $buffer bottom a\nwrite b.md\ndrop\nbuffer new\ndrop\nundo\n", yes: true, terminal: true).Output);
        // A buffer that is there is a place to go back to
        Assert.Contains("buffers", Run("buffer new\ninsert $buffer bottom a\ninsert n.md bottom b\nundo\necho at $file\n", yes: true, terminal: true).Output.Split("at ")[^1]);
    }

    [Fact]
    public void ASearchThatTakesTooLong_IsToldByTheLine()
    {
        File.WriteAllText(In("work", "n.md"), "aaa\n");
        var (_, _, errors, _) = AtPrompt("peek -x n.md /(a+)+$\nchange +1 " + new string('a', 40) + "!\nget +1 /\n", string.Empty);
        Assert.Contains(Lang.F("-x: the regular expression took too long at line {0}", 1), errors);
        Assert.DoesNotContain("The command failed", errors);
    }

    [Fact]
    public void ALineOfVeryManyWords_IsLookedThroughOnce()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Repeat("word ", 40000)) + "\n");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal((1, 1), LineWords.Covered(string.Concat(Enumerable.Repeat("word ", 40000)), new System.Text.RegularExpressions.Regex("word"))[0]);
        Assert.StartsWith("$file:1> word", AtPrompt("peek n.md /word\ng +1 /\n", string.Empty).Row);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), watch.Elapsed.ToString());
        // (words a match covers, with those it only touches, and none for a match of blanks)
        Assert.Equal([(1, 2), (3, 3)], LineWords.Covered("ab cd ef gh", new System.Text.RegularExpressions.Regex("b c|f")));
        Assert.Equal([(1, 1), (2, 2)], LineWords.Covered("ab cd", new System.Text.RegularExpressions.Regex("a| |c")));
        Assert.Equal([(1, 1)], LineWords.Covered("ab cd", new System.Text.RegularExpressions.Regex("a|b")));
        Assert.Empty(LineWords.Covered("ab cd", new System.Text.RegularExpressions.Regex(" ")));
        Assert.Equal([(1, 1)], LineWords.Covered("ab cd", new System.Text.RegularExpressions.Regex("ab ")));
    }

    [Theory]
    [InlineData("get /nope.md $line")]
    [InlineData("get /nope.md +$line")]
    [InlineData("get /nope.md 4,5")]
    [InlineData("a -e /nope.md $line")]
    [InlineData("get /gone.md 12 /x")]
    [InlineData("input -e /a/b")]
    public void APathThatIsNotThere_IsNotATextToLookFor(string command)
    {
        File.WriteAllText(In("work", "n.md"), "nope.md 2\nnope.md 2\n");
        // (refused as a path, whatever is wrong with it)
        var errors = AtPrompt("open n.md +2\n" + command + "\n", string.Empty).Errors;
        Assert.NotEqual(string.Empty, errors);
        Assert.DoesNotContain("is not in line", errors);
    }

    [Fact]
    public void ATextToLookFor_InTheOddCases()
    {
        var usage = Lang.T("Give the lines: g, g +12, g 20-37, g notes.md 20-37");
        File.WriteAllText(In("work", "n.md"), "ab ,x\n... two\none two\n");
        Assert.Contains("more than one line", AtPrompt("open n.md\nreg two = a\nreg two += b\ng +1 /$two\n", string.Empty).Errors);
        Assert.Contains(usage, AtPrompt("open n.md\nget n.md\n", string.Empty).Errors);
        Assert.Contains(Lang.F("{0} is not in line {1}", "zzz", 1), AtPrompt("open n.md\ng+1/zzz\n", string.Empty).Errors);
        // A match of nothing is none, and a text at the start of the line has no word
        var (row, column, _, _) = AtPrompt("peek -x n.md /,*\ng +1 /\n", string.Empty, 60);
        Assert.StartsWith(",x", row[column..]);
        (row, column, var errors, _) = AtPrompt("open n.md\ng +2 /...\n", string.Empty, 60);
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith("... two", row[column..]);
        // Nothing searched yet: told, and no line brought
        ForgetSearches();
        (row, _, errors, _) = AtPrompt("open n.md\ng +1 /\n", string.Empty);
        Assert.Contains(Lang.T("Nothing searched yet: peek notes.md /storm"), errors);
        Assert.DoesNotContain("$file", row);
        // words: a path, also of a directory, and with a line the text
        Assert.Contains("found: #2", Run("open n.md\nwords -p " + Rooted("n.md") + " 3 /two\n").Output);
        Assert.Contains(Lang.T("Give a file and a line: words notes.md 12"), Run("open n.md\nwords /and/or\n").Errors);
        Assert.Contains(Lang.T("Give a file and a line: words notes.md 12"), Run("open n.md\nwords /" + Rooted("n.md").Split('/')[1] + "\n").Errors);
        Assert.Contains("found: #2", Run("peek n.md /two\nwords -p n.md 3 /\n").Output);
        // Past the end: the lines that are there
        (_, _, errors, var output) = AtPrompt("open n.md\n", "g 2-99\nX\nY\n");
        Assert.Equal((string.Empty, "ab ,x\n... twoX\none twoY\n"), (errors, Text("n.md")));
        Assert.Contains("2-3", output);
    }

    // (the search of a session is the session's: a new one has none)
    private static void ForgetSearches() => ShellRegisters.Peek = null;

    [Fact]
    public void RefusedCommands_AreToldAsTheyAre()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "G+1"), AtPrompt("open n.md\nG+1\n", string.Empty).Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "xyzzy"), Run("XYZZY\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "grep"), Run("GREP\n").Errors);
        Run("reg notes = echo a\nreg notes += echo b\n");
        Assert.Contains("$notes has", Run("cd $NOTES\n").Errors);
        Assert.Contains("$notes[1-2]", Run("cd $NOTES[1-2]\n").Errors);
        Assert.Contains(Lang.F("run takes a whole register, $clip or $peek, not {0}", "$notes[1-2]"), Run("run $notes[1-2]\n").Errors);
        Assert.Contains(Lang.F("run takes a whole register, $clip or $peek, not {0}", "$out"), Run("ls\nhelp echo\nhelp run\nrun $out\n", terminal: true).Errors);
        var (output, errors, _, _) = Run("help ..\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("..", output);
    }

    [Fact]
    public void Peeks_InTheOddCases()
    {
        Shell.PeekLinesAuto = true;
        File.WriteAllText(In("work", "n.md"), NumberedLines(40));
        Assert.Equal(["38-40"], WindowsShown(Keys("peek n.md +38\n\u0004").Output));
        // The middle, with lines that wrap before it
        File.WriteAllText(In("work", "w.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "L" + n + (n <= 30 ? string.Concat(Enumerable.Repeat(" word", 60)) : string.Empty) + "\n")));
        Assert.Contains("L31", Keys("peek w.md middle\n\u0004", 14, 60).Output);
        // Shift+Enter in a file that got shorter meanwhile
        (Shell.PeekLinesAuto, Shell.PeekLines, Shell.PeekEnter, Shell.Markers) = (false, 5, true, true);
        var keys = new Queue<ConsoleKeyInfo>("peek n.md +30\n^\u0004".Select(KeyOf));
        var output = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true) { WindowSize = () => (80, 12) };
        session.ReadLinesWith(() =>
        {
            if (keys.Count == 2) File.WriteAllText(In("work", "n.md"), NumberedLines(10));
            return keys.Dequeue();
        }, () => 80);
        Shell.Run(session);
        Assert.Equal(["30-34", "6-10"], WindowsShown(output.ToString()));
        // A line gone to with k is not put in the middle of the row
        Shell.EditMode = Shell.VimEditMode;
        var (row, column) = RowAfter(string.Concat(Enumerable.Range(0, 100).Select(n => (char)('a' + n % 26))), 40, string.Empty, 25);
        Assert.StartsWith("$file:2> abc", row);
        Assert.Equal(34, column);
    }

    [Fact]
    public void InputEndedWithTwoDots_NeverShowsALineBelow_WhenTheLinesTypedDoNotAllFit()
    {
        FileIo.SaveSettings();
        File.WriteAllText(In("work", "n.md"), NumberedLines(10));
        var output = InWindow("set peeklines 5\na n.md +5\n" + new string('A', 160) + "\n" + new string('B', 160) + "\nCCC\n..\n", (80, 25)).Output;
        Assert.Contains("CCC", output);
        Assert.Equal(["6-7"], WindowsShown(output));
    }

    [Fact]
    public async Task TheWindow_WithoutLineEditing_ShowsNoMode_AndRemembersTheFile()
    {
        Shell.InfoLine = Shell.DefaultInfoLine;
        FileIo.SaveSettings();
        File.WriteAllText(In("work", "n.md"), "one\n");
        await InTheWindow(100, 12, async (canvas, _, shell) =>
        {
            Assert.Contains(" INSERT ", RowsOf(canvas));
            TypeLine(canvas, "set completion false");
            Assert.True(await Until(() => !RowsOf(canvas).Contains(" INSERT ")), RowsOf(canvas));
            TypeLine(canvas, "set completion true");
            Assert.True(await Until(() => RowsOf(canvas).Contains(" INSERT ")), RowsOf(canvas));
            TypeLine(canvas, "open n.md");
            Assert.True(await Until(() => RowsOf(canvas).Contains("n.md:1")), RowsOf(canvas));
            TypeLine(canvas, "exit");
            await shell.WaitAsync(TimeSpan.FromSeconds(20));
        });
        Assert.Equal(In("work", "n.md"), Shell.LastFile);
    }

    [Fact]
    public async Task TheWindow_ResizedWhileTheLowerPartIsDrawn_LeavesNoneOfItAmongTheText()
    {
        Shell.Separator = true;
        Shell.InfoLine = Shell.DefaultInfoLine;
        for (var round = 0; round < 200; round++)
        {
            using var canvas = new AsciiCanvas.CellCanvas(40, 30);
            using var window = new SplitWindow(canvas);
            window.ShowLines(["info"]);
            var resizing = Task.Run(() =>
            {
                Thread.SpinWait(Random.Shared.Next(20000));
                canvas.Resize(40, 50);
            });
            window.ShowLines(["info", "path"]);
            window.ShowLines(["info"]);
            await resizing;
            // (as the resize is told at the next key)
            window.ShowLines(["info"]);
            var rows = Enumerable.Range(0, 50).Select(y => RowOf(canvas, y)).ToList();
            Assert.Equal([48], Enumerable.Range(0, 50).Where(y => rows[y].Contains("info")));
            Assert.Equal([47], Enumerable.Range(0, 50).Where(y => rows[y].Contains("──")));
        }
    }

    [Fact]
    public void TheWindow_Cleared_WhileItIsScrolledBack_ShowsNoneOfTheTextBefore()
    {
        using var canvas = new AsciiCanvas.CellCanvas(40, 10);
        canvas.ScrollbackLimit = 100;
        using var window = new SplitWindow(canvas) { ShownEvery = 60000 };
        for (var i = 0; i < 30; i++) window.Output.WriteLine("line " + i);
        canvas.ScrollBack(5);
        window.Shown(() => 0);
        canvas.ScrollBack(5);
        List<string> pictures = [];
        canvas.Presented += () => pictures.Add(RowsOf(canvas));
        window.Clear();
        Assert.NotEmpty(pictures);
        Assert.All(pictures, picture => Assert.DoesNotContain("line", picture));
    }

    private void TagTwoFiles()
    {
        FileIo.SaveSettings();
        File.WriteAllText(In("work", "a.md"), NumberedLines(60));
        File.WriteAllText(In("work", "b.md"), NumberedLines(60));
        Run("tag add a.md one\ntag add b.md two\n");
    }

    [Theory]
    [InlineData("peek b.md", 80)]
    [InlineData("open b.md", 80)]
    [InlineData("peek b.md /L30", 80)]
    [InlineData("peek b.md bottom", 80)]
    [InlineData("peek b.md", 30)]
    public void DollarTag_IsToldAboveAPeek_WhichFitsTheWindow(string command, int width)
    {
        TagTwoFiles();
        (Shell.Paging, Shell.Markers) = (true, true);
        FileIo.SaveSettings();
        // (a pause would throw: none is needed)
        var output = InWindow("set peeklines auto\ntag one\nclear\n" + command + "\necho at $tag\n", (width, 20)).Output;
        output = output[output.IndexOf("  $tag = two", StringComparison.Ordinal)..];
        Assert.Contains("at two", output);
        Assert.True(output.IndexOf("$tag = two", StringComparison.Ordinal) < output.IndexOf("b.md", StringComparison.Ordinal), output);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, @"\$tag = two"));
        // The command, $tag, the peek with its markers, and the row for the pause: all of the window
        var rows = output[..output.IndexOf("at two", StringComparison.Ordinal)].Split('\n').Count(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"^[ >]+\d+  L\d+"));
        Assert.InRange(rows, width == 80 ? 14 : 12, 16);
    }

    [Fact]
    public void DollarTag_IsToldOnce_AndOnlyWhenItChanges()
    {
        TagTwoFiles();
        int Told(string script) => System.Text.RegularExpressions.Regex.Matches(Run(script, terminal: true).Output, @"\$tag = ").Count;
        Assert.Equal(1, Told("tag one\npeek a.md\npeek b.md\npeek b.md\n"));
        // A peek that is refused or fails tells nothing, and $tag stays
        Assert.Equal(0, Told("tag one\npeek a.md\npeek b.md x-y\n"));
        File.WriteAllBytes(In("work", "bytes.md"), [0, 1, 2, 0, 255, 0]);
        Run("tag add bytes.md three\n");
        Assert.Equal(0, Told("tag one\npeek a.md\npeek bytes.md\n"));
        // A tag set by hand stays while the same file is worked on
        Assert.Equal(0, Told("peek a.md\ntag two\npeek a.md\n"));
        // Without a peek at the end; with input and "..", and in a run
        Assert.Equal(1, Told("tag one\npeek a.md\nfile b.md\n"));
        Assert.Equal(1, Told("tag one\npeek a.md\nreg r = peek b.md\nrun $r\n"));
        Assert.Equal(1, Told("tag one\npeek a.md\ninsert b.md top x\n"));
    }

    [Fact]
    public void DollarTag_IsToldAboveThePeekOfTwoDots()
    {
        TagTwoFiles();
        (Shell.PeekLinesAuto, Shell.Markers) = (true, true);
        var output = Keys("tag one\npeek a.md\na b.md\nnew\n..\n\u0004", 20).Output;
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, @"\$tag = two"));
        Assert.True(output.IndexOf("$tag = two", StringComparison.Ordinal) < output.LastIndexOf("b.md\n", StringComparison.Ordinal), output);
        Assert.DoesNotContain("-- More", output);
    }

    // "^" is Shift+Enter; the keys of Vim are used to go to a place: Esc and then fx
    [Theory]
    // A new line broken in the middle: both are put in, and the second is at the prompt, typing goes on at its start
    [InlineData("a n.md +2\nfirst second\u001bFsi^X\n.\n", "1\nfirst\nXsecond\n2\n3\n")]
    // The blanks at the break go, and the indent comes along
    [InlineData("a n.md +2\n  first   second\u001bFsi^\nthird\n.\n", "1\n  first\n  second\nthird\n2\n3\n")]
    // In Normal mode the char under the cursor goes to the new line
    [InlineData("a n.md +2\nab cd\u001bFc^\n.\n", "1\nab\ncd\n2\n3\n")]
    [InlineData("a n.md +2\n  ab cd\u001bFci^X\n.\n", "1\n  ab\n  Xcd\n2\n3\n")]
    // Several breaks, one after another
    [InlineData("a n.md +2\na b c\u001b0wi^\u001b0wi^\nend\n.\n", "1\na\nb\nc\nend\n2\n3\n")]
    // At the end of a new line: as Enter, also for "." and ".."
    [InlineData("a n.md +2\nnew^more\n.^", "1\nnew\nmore\n2\n3\n")]
    [InlineData("a n.md +2\nnew\n..^", "1\nnew\n2\n3\n")]
    [InlineData("a n.md +2\n^x\n.\n", "1\n\nx\n2\n3\n")]
    // At the start: a blank line above
    [InlineData("a n.md +2\nnew\u001b0i^\n.\n", "1\n\nnew\n2\n3\n")]
    // A dot command is not broken
    [InlineData("a n.md +2\nnew\n.d\u001b0i^x\n.\n", "1\nx\n2\n3\n")]
    // input -e, i and c
    [InlineData("a -e n.md +2\n\u001bA and more\u001bFai^\nx\n.\n", "1\n2\nand more\nx\n3\n")]
    [InlineData("i n.md\nab cd\u001bFci^\n.\n", "ab\ncd\n1\n2\n3\n")]
    [InlineData("c n.md 2\nab cd\u001bFci^\n.\n", "1\nab\ncd\n3\n")]
    // Ctrl+C at the second line leaves it as it was put in
    [InlineData("a n.md +2\nab cd\u001bFci^XX\u0003more\n.\n", "1\nab\ncd\nmore\n2\n3\n")]
    // A line gone back to, and the dot commands after a break
    [InlineData("a n.md +2\nab cd\n.k\n\u001b0wi^\nx\n.\n", "1\nab\ncd\nx\n2\n3\n")]
    [InlineData("a n.md +2\nab cd\u001bFci^\n.d\n.d\nx\n.\n", "1\nx\n2\n3\n")]
    public void ShiftEnter_BreaksALineTyped_AtTheCursor(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "1\n2\n3\n");
        var (_, _, errors, output) = AtPrompt(string.Empty, keys);
        Assert.Equal((string.Empty, text), (errors, Text("n.md")));
        // All of it is one step
        Assert.DoesNotContain("The command failed", output);
    }

    [Theory]
    // get: both lines, then the next of the range; the range grows with them
    [InlineData("g 2-3\n\u001b0wi^\n\n", "one\ntwo\nthree four\nfive six\nseven\n")]
    [InlineData("g 2-3\n\u001b0wi^\n\u001b0wi^\n", "one\ntwo\nthree four\nfive\nsix\nseven\n")]
    [InlineData("g+2/three\n^X\n", "one\ntwo\nXthree four\nfive six\nseven\n")]
    // At the end a blank line below to type in, and left with Ctrl+C it is gone again; at the start one above
    [InlineData("g +2\n^new\n", "one\ntwo three four\nnew\nfive six\nseven\n")]
    [InlineData("g +2\n^\u0003", "one\ntwo three four\nfive six\nseven\n")]
    [InlineData("g +2\n\u001b0i^\n", "one\n\ntwo three four\nfive six\nseven\n")]
    // What was typed before the break is kept, and k goes up to the first part
    [InlineData("g +2\n!\u001b0wi^\u001bkA?\n\n", "one\ntwo?\nthree four!\nfive six\nseven\n")]
    // (a line typed after a blank line left again can be taken out)
    [InlineData("a -e +2\n^\u0003typed\n.d\n.\n", "one\ntwo three four\nfive six\nseven\n")]
    // .j reaches the lines of a break
    [InlineData("a -e +2\n\u001b0wi^\u001bkA\u001bA .j\n!\n.\n", "one\ntwo\nthree four!\nfive six\nseven\n")]
    // "." and the dot commands are never broken
    [InlineData("g +2\n\u001bcc.\u001b0i^", "one\ntwo three four\nfive six\nseven\n")]
    [InlineData("a -e +2\n\u001bA .\u001bcc.k\u001b0i^\n.\n", "one\ntwo three four\nfive six\nseven\n")]
    // No line of the file is taken out with .d, also not after a break or o
    [InlineData("g +2\n\u001b0wi^\u001bA .d\n\u0003", "one\ntwo\nthree four\nfive six\nseven\n")]
    [InlineData("g +2\n\u001bOnew\n\u001bA .d\n\u0003", "one\nnew\ntwo three four\nfive six\nseven\n")]
    [InlineData("a -e +2\n\u001b0wi^\u001bA .d\n\u0003.\n", "one\ntwo\nthree four\nfive six\nseven\n")]
    public void ShiftEnter_BreaksALineEdited_AtTheCursor(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo three four\nfive six\nseven\n");
        var (_, _, errors, _) = AtPrompt("open n.md\n", keys);
        Assert.Equal((string.Empty, text), (errors, Text("n.md")));
    }

    [Fact]
    public void ShiftEnter_InALine_IsOneStepOfUndo_AndTellsTheLines()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo three\nfour\n");
        var (_, _, _, output) = AtPrompt("open n.md\n", "g 2-3\n\u001b0wi^\n\nundo\n");
        Assert.Contains("lines 2-4 changed", output);
        Assert.Equal("one\ntwo three\nfour\n", Text("n.md"));
        (_, _, _, output) = AtPrompt("open n.md\n", "a -e +2\n\u001b0wi^\n.\necho at $line\n");
        Assert.Contains("line 2 changed", output);
        Assert.Contains("line 3 put in", output);
        Assert.Contains("at 3", output);
        // The line shown as typed is the part above the break
        var typed = new List<string>();
        var keys = new Queue<ConsoleKeyInfo>("a n.md +1\nab cd\u001bFci^\n.\n\u0004".Select(KeyOf));
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), true) { ShowTyped = typed.Add };
        session.ReadLinesWith(keys.Dequeue, () => 80);
        Shell.Run(session);
        Assert.Contains("$file:1> ab", typed);
        Assert.Contains("$file:2> cd", typed);
        // But where nothing is broken (a command, the lines of $out), also after an input
        typed.Clear();
        keys = new Queue<ConsoleKeyInfo>("a n.md\nx\n.\necho one two\u001b0w^echo three four\nget $out\n\u001b0w^\u0003\u0004".Select(KeyOf));
        session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), true) { ShowTyped = typed.Add };
        session.ReadLinesWith(() => keys.Count > 0 ? keys.Dequeue() : throw new OperationCanceledException(), () => 80);
        try
        {
            Shell.Run(session);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.Contains(typed, line => line.EndsWith("echo one two", StringComparison.Ordinal));
        Assert.Contains(typed, line => line.EndsWith("$out 1> three four", StringComparison.Ordinal));
    }

    [Fact]
    public void ShiftEnter_InALine_WorksInThePlainMode_AndTabsAndEmojiAreKept()
    {
        File.WriteAllText(In("work", "n.md"), "\tone\ttwo\n");
        Shell.EditMode = Shell.PlainEditMode;
        Shell.TabSpaces = 4;
        // (the tabs of the line that was there stay, and one typed is blanks; Home, then 5 to the right)
        var keys = new Queue<ConsoleKeyInfo>(
        [
            .. "open n.md\na -e +1\n".Select(KeyOf), new ConsoleKeyInfo('\0', ConsoleKey.Home, false, false, false),
            .. Enumerable.Repeat(new ConsoleKeyInfo('\0', ConsoleKey.RightArrow, false, false, false), 5), KeyOf('^'),
            .. "\na\tb\u001b\u001b.\n".Where(c => c != '\u001b').Select(KeyOf), .. "\u0004\u0004".Select(KeyOf)
        ]);
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), errors, In("work"), true);
        session.ReadLinesWith(() => keys.Count > 0 ? keys.Dequeue() : throw new OperationCanceledException(), () => 80);
        try
        {
            Shell.Run(session);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.StartsWith("\tone\n\ttwo\n", Text("n.md"));
        // A tab typed before the break: the place is counted in the line as it is put in
        Shell.EditMode = Shell.VimEditMode;
        File.WriteAllText(In("work", "n.md"), "1\n");
        AtPrompt(string.Empty, "a n.md +1\na\tb cd\u001bFci^\n.\n");
        Assert.Equal("a   b\ncd\n1\n", Text("n.md"));
        File.WriteAllText(In("work", "n.md"), "x\ty\n");
        AtPrompt("open n.md\n", "g +1\n\tz\u001bFyi^\n");
        Assert.Equal("x\n" + "y   z\n", Text("n.md").Replace("\t", string.Empty).Replace("y    z", "y   z"));
        // Never inside an emoji
        File.WriteAllText(In("work", "n.md"), "a\U0001F469\u200D\U0001F4BBb\n");
        AtPrompt("open n.md\n", "g +1\n\u001b0l^\n");
        Assert.Equal("a\n\U0001F469\u200D\U0001F4BBb\n", Text("n.md"));
    }

    [Fact]
    public void ShiftEnter_IsEnter_WhereNoLineOfAFileIsTyped()
    {
        File.WriteAllText(In("work", "n.md"), "one two\n");
        // A command is run whole
        var (_, _, _, output) = AtPrompt("echo one two\u001b0w^", string.Empty);
        Assert.Contains("one two", output);
        // The lines of $out: to the prompt, whole
        (var row, _, var errors, _) = AtPrompt("echo one two\nget $out\n\u001b0w^", string.Empty, 200);
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("one two", row);
        Assert.Equal("one two\n", Text("n.md"));
        // After an input, at the prompt again
        (_, _, _, output) = AtPrompt("a n.md\nx\n.\necho one two\u001b0w^", string.Empty);
        Assert.Contains("one two", output);
        // (a row is broken between words at the width of the window)
        Assert.Contains("break the line at the cursor", System.Text.RegularExpressions.Regex.Replace(Run("help shift+enter\n").Output, @"\s+", " "));
        Assert.Contains("break the line", Run("help get\n").Output);
        Assert.Contains("break the line", Run("help input\n").Output);
    }

    [Fact]
    public async Task TheWindow_BreaksALine_WithShiftEnter()
    {
        File.WriteAllText(In("work", "n.md"), "1\n");
        await InTheWindow(80, 14, async (canvas, _, _) =>
        {
            TypeLine(canvas, "a n.md");
            Assert.True(await Until(() => RowOf(canvas, 13) == "$file:2>"), RowsOf(canvas));
            canvas.Input.Post(new AsciiCanvas.TextEvent("The ferry was late. Maren waited."));
            for (var i = 0; i < 13; i++) canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Left));
            canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter, AsciiCanvas.KeyModifiers.Shift));
            Assert.True(await Until(() => RowOf(canvas, 13) == "$file:3> Maren waited."), RowsOf(canvas));
            Assert.Contains("$file:2> The ferry was late.\n", RowsOf(canvas));
            Assert.Equal("$file:3> ".Length, canvas.CursorColumn);
            TypeLine(canvas, "Then ");
            Assert.True(await Until(() => RowOf(canvas, 13) == "$file:4>"), RowsOf(canvas));
            TypeLine(canvas, ".");
            Assert.True(await Until(() => AtThePrompt(canvas)), RowsOf(canvas));
        });
        Assert.Equal("1\nThe ferry was late.\nThen Maren waited.\n", Text("n.md"));
    }

    [Theory]
    [InlineData("one\n  two\n", "g +2\n\u001b0i^X\n", "one\n\n  Xtwo\n")]
    [InlineData("one\n  two\n", "g +2\n\u001b0li^X\n", "one\n\n  Xtwo\n")]
    [InlineData("one  \ntwo\n", "g +1\n\u001b$i^x\n", "one  \nx\ntwo\n")]
    [InlineData("1\n", "a n.md +1\nab cd\te\u001bFci^\n.\n", "ab\ncd   e\n1\n")]
    [InlineData("a\tb cd\n", "g +1\n\u001bIZ\u001b$Fci^\n", "Za\tb\ncd\n")]
    [InlineData("1\n", "a n.md +1\nnew\n.d ^x\n.\n", "x\n1\n")]
    [InlineData("1\n", "a n.md +1\nnew\n..  \u001b0i^", "new\n1\n")]
    [InlineData("one\ntwo three four\nend\n", "a -e +2\n\u001b0wi^\u001b0wi^\u001bkkA!\n.\n", "one\ntwo!\nthree\nfour\nend\n")]
    [InlineData("one\ntwo three\nend\n", "g +2\n^\u001bA .d\n\u0003", "one\ntwo three\n .d\nend\n")]
    [InlineData("one\ntwo three four\n", "a -e +2\n\u001b0wi^\u001bA .j\n.\n", null)]
    [InlineData("1\n", "a n.md +1\nab cd\n.k\n\u001b0wi^\n.d\n.d\nx\n.\n", "x\n1\n")]
    [InlineData("one\ntwo three four\nend\n", "a -e +2\n\u001b0wi^\u001bA .k\n!\n.\n", "one\ntwo!\nthree four\nend\n")]
    [InlineData("one\ntwo three four\nend\n", "g +2\n\u001b0wi^\u0003", "one\ntwo\nthree four\nend\n")]
    [InlineData("one\n  two three\n", "g +2\n\u001bFti^X\n", "one\n  two\n  Xthree\n")]
    [InlineData("one\ntwo three four\nend\n", "a -e +2\n\u001b0wi^\nnew\n.d 3\n.\n", "one\ntwo\nthree four\nnew\nend\n")]
    [InlineData("1\n", "a n.md +1\nab\n.k\n\u001box\n.d\n.d\ny\n.\n", "y\n1\n")]
    [InlineData("1\n", "a n.md +1\nab cd\u001bFci^\u001bcc.\necho hi\n", "ab\ncd\n1\n")]
    [InlineData("one\ntwo three\nend\n", "g +2\n^.d\n\u0003", "one\ntwo three\n\nend\n")]
    public void ShiftEnter_InTheOddPlaces(string before, string keys, string? text)
    {
        Shell.TabSpaces = 4;
        File.WriteAllText(In("work", "n.md"), before);
        var (_, _, _, output) = AtPrompt("open n.md\n", keys);
        if (text is null) Assert.Contains(Lang.T("No line below: this is the last line of the input"), output);
        else Assert.Equal(text, Text("n.md"));
    }

    [Theory]
    [InlineData("a -e +2\n\u001bOnew\n.d\n.\n", "one\nnew\ntwo three four\nend\n")]
    [InlineData("a -e +2\n\u001b0wi^\n.k\n.k\n^x\n.d\n.\n", "one\ntwo\nx\nthree four\nend\n")]
    [InlineData("a -e +2\n\u001b0wi^\n.k\n.k\n\u001box\n.d\n.\n", "one\ntwo\nx\nthree four\nend\n")]
    [InlineData("a -e +2\n^typed\n.d\n.\n", "one\ntwo three four\nend\n")]
    [InlineData("a -e +2\n\u001b0wi^\n.k\n.k\n^\u0003y\n.d\n.d\n.\n", "one\ntwo\nthree four\nend\n")]
    public void ADotD_InInputE_NeverTakesOutALineOfTheFile(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo three four\nend\n");
        AtPrompt("open n.md\n", keys);
        Assert.Equal(text, Text("n.md"));
    }

    [Fact]
    public void ShiftEnter_BeforeCompletionIsTurnedOff_BreaksNothing()
    {
        File.WriteAllText(In("work", "n.md"), "1\n");
        FileIo.SaveSettings();
        var keys = new Queue<ConsoleKeyInfo>("set completion false^".Select(KeyOf));
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader("a n.md\nab cd ef gh ij kl mn op qr\n.\nexit\n"), new StringWriter(), errors, In("work"), true);
        session.ReadLinesWith(keys.Dequeue, () => 80);
        Shell.Run(session);
        Assert.Equal((string.Empty, "1\nab cd ef gh ij kl mn op qr\n"), (errors.ToString(), Text("n.md")));
    }

    [Fact]
    public void ShiftEnter_InAFileChangedMeanwhile_WritesNothing()
    {
        foreach (var start in (string[])["g +1\n", "a n.md +1\nab cd"])
        {
            File.WriteAllText(In("work", "n.md"), "one two\n");
            var all = "open n.md\n" + start + (start[0] == 'g' ? "\u001b0wi" : "\u001bFci");
            var keys = new Queue<ConsoleKeyInfo>((all + "^XYZ\n.\n\u0004\u0004").Select(KeyOf));
            var errors = new StringWriter();
            var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), errors, In("work"), true);
            session.ReadLinesWith(() =>
            {
                if (keys.Count == "^XYZ\n.\n\u0004\u0004".Length) File.AppendAllText(In("work", "n.md"), "other\n");
                return keys.Count > 0 ? keys.Dequeue() : throw new OperationCanceledException();
            }, () => 80);
            try
            {
                Shell.Run(session);
            }
            catch (OperationCanceledException)
            {
            }

            Assert.Equal("one two\nother\n", Text("n.md"));
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(errors.ToString(), "changed meanwhile"));
        }
    }

    [Fact]
    public void DollarTag_OfAPeek_IsToldAfterARun()
    {
        TagTwoFiles();
        var output = Run("tag one\npeek a.md\nreg r = file a.md\nrun $r\npeek b.md\n", terminal: true).Output;
        Assert.Contains("$tag = two", output);
        output = Run("set autopeek true\ntag one\npeek a.md\ninsert b.md top x\necho at $tag\n", terminal: true).Output;
        Assert.Contains("at two", output);
    }

    [Theory]
    [InlineData("a n.md +1\nnew^.\n", "new\none\ntwo\n")]
    [InlineData("g +2\n\u001bcc..\u001b0i^", "one\ntwo\n")]
    [InlineData("g +2\n\u001bcc..  \u001b0i^", "one\ntwo\n")]
    // A line that is "." below a break, or in the file, is kept by Enter
    [InlineData("a n.md +1\nfoo .\u001bi^\nnext\n.\n", "foo\n.\nnext\none\ntwo\n")]
    // A dot command after the text of a line brought back runs, as with Enter
    [InlineData("a n.md +1\nnew line\n.e\n .d^x\n.\n", "x\none\ntwo\n")]
    [InlineData("a n.md +1\nnew line\n.e\n.u^\n.\n", "new \none\ntwo\n")]
    // The blank line of a break is taken away again, also after .p and .?
    [InlineData("g +1\n^.p\n\u0003", "one\ntwo\n")]
    [InlineData("g +1\n^.?\n\u0003", "one\ntwo\n")]
    public void ShiftEnter_NeverBreaksADotCommand_AndLeavesNoBlankLine(string keys, string text)
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        AtPrompt(string.Empty, "open n.md\n" + keys);
        Assert.Equal(text, Text("n.md"));
    }

    [Theory]
    [InlineData("a\U0001F600\U0001F601 b", "\u001b0e", "a\U0001F600\n\U0001F601 b")]
    [InlineData("\U0001F600 b", "\u001b0ylp", null)]
    [InlineData("\U0001F469\u200D\U0001F4BB b", "\u001b0viw\u001b", null)]
    [InlineData("\U0001F469\u200D\U0001F4BB b", "\u001b0ylpx", null)]
    [InlineData("cafe\u0301 x", "\u001b0e", null)]
    [InlineData("\u0301bc", "\u001b0ix", null)]
    public void TheKeysOfVim_NeverLeaveTheCursorInsideACharacter(string line, string keys, string? text)
    {
        File.WriteAllText(In("work", "n.md"), line + "\n");
        AtPrompt("open n.md\n", "g +1\n" + keys + "^");
        if (text is not null) Assert.Equal(text + "\n", Text("n.md"));
        Assert.DoesNotContain('\uFFFD', Text("n.md"));
        // And going to another line in the same column, in windows of any width
        foreach (var width in (int[])[1, 2, 4, 7, 9, 80])
        {
            File.WriteAllText(In("work", "n.md"), "abcdefgh\n" + line + "\n");
            foreach (var at in (int[])[1, 2, 3, 4])
            {
                var errors = AtPrompt("open n.md\n", "g 1-2\n\u001b0" + new string('l', at) + "j^", width).Errors;
                Assert.Equal(string.Empty, errors);
                Assert.DoesNotContain('\uFFFD', Text("n.md"));
                File.WriteAllText(In("work", "n.md"), "abcdefgh\n" + line + "\n");
            }
        }
    }

    [Theory]
    [InlineData("g +1\n\u001b0wi", "$file:1> one", "$file:2> two")]
    [InlineData("a n.md +1\nab cd\u001bFci", "$file:1> ab", "$file:2> cd")]
    public void ShiftEnter_ThatCannotBeWritten_ShowsBothParts(string start, string first, string second)
    {
        File.WriteAllText(In("work", "n.md"), "one two\n");
        var keys = new Queue<ConsoleKeyInfo>(("open n.md\n" + start + "^").Select(KeyOf));
        List<string> typed = [];
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), true) { ShowTyped = typed.Add };
        session.ReadLinesWith(() =>
        {
            if (keys.Count == 1) File.AppendAllText(In("work", "n.md"), "other\n");
            return keys.Count > 0 ? keys.Dequeue() : throw new OperationCanceledException();
        }, () => 80);
        Assert.Throws<OperationCanceledException>(() => Shell.Run(session));
        Assert.Contains(first, typed);
        Assert.Contains(second, typed);
        Assert.Equal("one two\nother\n", Text("n.md"));
    }

    [Theory]
    [InlineData("drop")]
    [InlineData("buffer other.md")]
    [InlineData("buffer new")]
    public void Undo_GoesPastAFileThatGotLinesOfABufferThatIsGone(string command)
    {
        foreach (var name in (string[])["a", "b", "c", "other"]) File.WriteAllText(In("work", name + ".md"), NumberedLines(5));
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("change c.md +2 X\nchange a.md +1 Y\nreplace a.md L3 Z\nbuffer b.md\nlines $buffer 1 > a.md bottom cut\ninsert c.md top W\nwrite\n" +
                                         command + "\nundo\nundo\nundo\nundo\n", yes: true, terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal(NumberedLines(5), Text("c.md"));
        Assert.Equal("Y\nL2\nZ\nL4\nL5\nL1\n", Text("a.md"));
        Assert.Contains(Lang.F("({0} older changes cannot be undone now: lines of those files came from $buffer)", 2), output);
        Assert.Contains(Lang.F("Undone: {0}", "write b.md"), output);
        Assert.Contains(Lang.T("Nothing more to undo (redo does it again)"), output);
    }

    [Fact]
    public void Redo_IsNeverBlocked_ByAStepWithABufferThatIsGone()
    {
        foreach (var name in (string[])["a", "b", "c"]) File.WriteAllText(In("work", name + ".md"), NumberedLines(5));
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("insert c.md top W\nbuffer b.md\nlines $buffer 1 > a.md bottom cut\ninsert a.md bottom typed\nundo 3\ndrop\nredo\nredo\nredo\n", yes: true, terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("W\n" + NumberedLines(5), Text("c.md"));
        // (the line typed is not lost: the file as that step left it, with the line of the buffer that is gone)
        Assert.Equal(NumberedLines(5) + "L1\ntyped\n", Text("a.md"));
        Assert.Contains(Lang.T("Nothing to redo"), output);
        // One older change is told as one
        (output, _, _, _) = Run("change a.md +1 Y\nbuffer b.md\nlines $buffer 1 > a.md bottom cut\nwrite\ndrop\n", yes: true, terminal: true);
        Assert.Contains(Lang.T("(1 older change cannot be undone now: lines of that file came from $buffer)"), output);
    }

    [Fact]
    public void Undo_TakesBackLinesMovedFromTheCommandsFile()
    {
        File.WriteAllText(In("work", "a.md"), "one\n");
        File.WriteAllText(In("work", "c.md"), NumberedLines(3));
        CommandHistory.Clear();
        var (_, _, _, output) = AtPrompt("echo x\nchange c.md +2 X\nagain edit 2\nlines $cmd 1 > a.md bottom cut\nagain edit 1\nundo\n", string.Empty);
        Assert.Contains("Undone: lines $cmd 1", output);
        Assert.Equal("one\n", Text("a.md"));
        _ = AtPrompt("redo\n", string.Empty);
        // Undone before it is made anew: done again, as the lines are put in
        File.WriteAllText(In("work", "a.md"), "one\n");
        CommandHistory.Clear();
        (_, _, _, output) = AtPrompt("echo x\nagain edit 1\nlines $cmd 1 > a.md bottom cut\nundo\nagain edit 1\nredo\n", string.Empty);
        Assert.Contains("Redone: lines $cmd 1", output);
        Assert.Equal("one\necho x\n", Text("a.md"));
        // But never lines taken out, to a file that is gone
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        CommandHistory.Clear();
        _ = AtPrompt("echo x\nagain edit 1\nlines a.md 1 > $cmd bottom cut\nundo\nagain edit 1\nredo\n", string.Empty);
        Assert.Equal("one\ntwo\n", Text("a.md"));
        // Lines moved to it are put back, and not taken out again
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        CommandHistory.Clear();
        (_, _, _, output) = AtPrompt("echo x\nagain edit 1\nlines a.md 1 > $cmd bottom cut\nagain edit 1\nundo\nredo\n", string.Empty);
        Assert.Equal("one\ntwo\n", Text("a.md"));
        Assert.Contains(Lang.T("Nothing to redo"), output);
    }

    [Fact]
    public void DollarTag_AboveAPeek_IsNoReasonForANewPage()
    {
        TagTwoFiles();
        (Shell.Paging, Shell.Markers) = (true, true);
        FileIo.SaveSettings();
        List<(int Width, int Height, int More)> counts = [];
        foreach (var width in (int[])[20, 44, 80])
        {
            foreach (var height in Enumerable.Range(4, 20))
            {
                int Pauses(string tag)
                {
                    var (pauses, queue) = (0, new Queue<ConsoleKeyInfo>(("set peeklines auto\ntag " + tag + "\nopen b.md\necho at\n\u0004").Select(KeyOf)));
                    var output = new StringWriter();
                    var session = new ShellSession(new StringReader(string.Empty), output, new StringWriter(), In("work"), true)
                    {
                        WindowSize = () => (width, height),
                        ReadKey = () =>
                        {
                            pauses++;
                            return KeyOf(' ');
                        }
                    };
                    session.ReadLinesWith(queue.Dequeue, () => width);
                    Shell.Run(session);
                    return pauses;
                }

                counts.Add((width, height, Pauses("one") - Pauses("two")));
            }
        }
        Assert.DoesNotContain(counts, count => count.More != 0);
    }

    [Theory]
    [InlineData("Line 2 of a.md", "\\s+a", "a.md")]
    [InlineData("one, two", ", t", "two")]
    [InlineData("one, two", "[,]", ", two")]
    public void ASearchWithBlanksOrMarksFirst_HasTheCursorAtTheWord(string line, string pattern, string at)
    {
        File.WriteAllText(In("work", "n.md"), line + "\n");
        var (row, column, errors, _) = AtPrompt("peek -x n.md /" + pattern + "\ng +1 /\n", string.Empty, 60);
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith(at, row[column..]);
    }

    [Fact]
    public void Drop_KeepsTheNumbersOfAListShown()
    {
        Shell.StartBuffer = false;
        var (output, errors, _, _) = Run("buffer new\ncd \"" + Buffers.Folder + "\"\nls\ndrop\ninfo 2\ninfo 1\n", yes: true, terminal: true);
        Assert.Contains("buffer.info", output);
        Assert.Contains("No row 1", errors + output);
        Assert.DoesNotContain("No row 2", errors + output);
    }

    [Fact]
    public void AShiftEnter_IsToldInTheHelpOfC() => Assert.Contains("break the line", System.Text.RegularExpressions.Regex.Replace(Run("help c\n").Output, @"\s+", " "));

    [Fact]
    public void ALineWithTheCursorInsideACharacter_IsDrawn_InAnyWidth()
    {
        Shell.EditMode = Shell.VimEditMode;
        foreach (var line in (string[])["\U0001F469\u200D\U0001F4BB", "\u6f22\u5b57 a\U0001F469\u200D\U0001F4BBb", "\U0001F1E9\U0001F1F0\U0001F1E9\U0001F1F0", "e\u0301\u0301\u0301x"])
        {
            foreach (var width in Enumerable.Range(1, 12))
            {
                foreach (var at in Enumerable.Range(0, line.Length + 1))
                {
                    var reader = new ShellLineReader(() => throw new OperationCanceledException(), new StringWriter(), () => width, (text, _) => text);
                    Assert.Throws<OperationCanceledException>(() => reader.Read("> ", true, line, cursorAt: at));
                }
            }
        }
    }

    // Files of 60 lines, "a1", "a2" ... in a.md
    private void PeekFiles(params string[] names)
    {
        foreach (var name in names) File.WriteAllText(In("work", name + ".md"), string.Concat(Enumerable.Range(1, 60).Select(i => name + i + "\n")));
    }

    // The rows of a list in the output of commands that ended with it
    private static List<string> ListRows(string output) =>
        [.. output.Split('\n').Where(line => line == "Peeks:" || System.Text.RegularExpressions.Regex.IsMatch(line, @"^ {1,3}\d+  \S+\.md"))];

    [Fact]
    public void Recent_ListsThePeeksAfterTheFiles_TheLatestOfEachFile_NewestFirst_TheOnePeekedNowFirst()
    {
        PeekFiles("a", "b", "c");
        var (output, errors, _, session) = Run("new n\npeek a.md +10 5\npeek b.md +20 3\n+\npeek a.md +30 4\npeek c.md 2\nrecent\n");
        Assert.Equal(string.Empty, errors);
        var rows = ListRows(output);
        Assert.StartsWith("  1  n.md  ", rows[0]);
        Assert.Equal(["Peeks:", "  2  c.md  1-2", "  3  a.md  30-33", "  4  b.md  21-23"], rows.Skip(1));
        Assert.Equal(4, session.LastList.Count);
        // The file peeked now is the first peek, at the window shown now: one row for it
        rows = ListRows(Run("peek a.md +30 4\npeek c.md 2\npeek b.md 1\npeek a.md 1\nrecent\n").Output);
        Assert.Equal(["Peeks:", "  2  a.md  1-1", "  3  b.md  1-1", "  4  c.md  1-2"], rows.Skip(1));
        // (moving the window moves the row; $buffer is never in the list)
        Assert.EndsWith("  1  a.md  11-15\n", Run("peek a.md +10 5\n+\nrecent -p\n").Output);
        Assert.EndsWith("  1  a.md  1-1\n", Run("peek a.md 1\nbuffer new\ninsert $buffer bottom x\npeek $buffer\nrecent -p\n").Output);
        // Other lists have none
        Assert.DoesNotContain("Peeks:", Run("peek a.md 1\npeek b.md 1\nhist\nrecent -t *\n").Output);
    }

    [Fact]
    public void Recent_P_ListsThePeeksAlone_FromRow1()
    {
        PeekFiles("a", "b", "c");
        const string peeks = "new n\npeek b.md 2\npeek a.md +3 2\npeek c.md 1\n";
        var (output, errors, _, session) = Run(peeks + "recent -p\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("  1  c.md  1-1\n  2  a.md  3-4\n  3  b.md  1-2\n", output);
        Assert.DoesNotContain("Peeks:", output);
        Assert.Equal(3, session.LastList.Count);
        Assert.EndsWith("  1  a.md  3-4\n  2  b.md  1-2\n  3  c.md  1-1\n", Run(peeks + "peek b.md 2\npeek a.md +3 2\npeek c.md 1\nrec -p -n\n").Output);
        Assert.EndsWith("  1  c.md  1-1\n  2  b.md  1-2\n  3  a.md  3-4\n", Run(peeks + "peek a.md +3 2\npeek b.md 2\npeek c.md 1\nrecent -p\n").Output);
        Assert.EndsWith("  1  a.md  3-4\n  2  b.md  1-2\n  3  c.md  1-1\n", Run(peeks + "peek a.md +3 2\npeek b.md 2\npeek c.md 1\nrecent -p -n\n").Output);
        Assert.EndsWith("  1  " + In("work", "c.md") + "  1-1\n  2  " + In("work", "a.md") + "  3-4\n  3  " + In("work", "b.md") + "  1-2\n",
            Run(peeks + "recent -p -l\n").Output);
        Assert.EndsWith("  1  work/c.md  1-1\n  2  work/a.md  3-4\n  3  work/b.md  1-2\n", Run(peeks + "recent -f -p\n").Output);
        foreach (var wrong in new[] { "recent -p -s", "recent -p -t a", "recent -p -t" })
        {
            Assert.Contains(wrong == "recent -p -t"
                ? Lang.T("Give a text after -t: recent -t storm, recent -t *")
                : Lang.T("recent -p lists peeks: -s and -t are for files (recent -p -f, recent -p -n)"), Run(wrong + "\n").Errors);
        }

        Assert.Contains("-p", Run("hist -p\n").Errors);
        Assert.Contains(Lang.T("No recent peeks yet: peek a file"), Run("recent -p\n").Output);
        // In a register: the files alone, and with -p the peeks
        Run(peeks + "recent > $files\nrecent -p > $peeked\n");
        Assert.Equal(In("work", "n.md"), ShellRegisters.Get("files"));
        Assert.Equal(In("work", "c.md") + "\n" + In("work", "a.md") + "\n" + In("work", "b.md"), ShellRegisters.Get("peeked"));
    }

    [Fact]
    public void Recent_OpenAndPeek_ShowTheWindowOfAPeek_AndTheOtherCommandsTakeTheFile()
    {
        PeekFiles("a", "b");
        const string peeks = "new n\npeek a.md +30 4\npeek b.md 1\nrecent\n";
        var (output, errors, _, session) = Run(peeks + "open 3\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  30  a30\n  31  a31\n  32  a32\n  33  a33\n", output);
        Assert.Equal(In("work", "a.md"), session.WorkedFile);
        Assert.Equal(30, session.WorkedLine);
        // The line before the window was shown is not kept by open, and kept by peek
        Assert.Equal(30, Run("peek a.md +30 4\nline 50\npeek b.md 1\nline 2\nrecent -p\nfile a.md 7\nrecent -p\nopen 2\n").Session.WorkedLine);
        Assert.Equal(7, Run("peek a.md +30 4\nline 50\npeek b.md 1\nfile a.md 7\nrecent -p\npeek 2\n").Session.WorkedLine);
        Assert.Contains("  30  a30\n  31  a31\n  32  a32\n  33  a33\n", Run(peeks + "peek 3\n").Output);
        // After it the row is a file, as after any command on it, and the window is as large for the moves
        Assert.Contains("  31  a31\n  32  a32\n  33  a33\n  34  a34\n", Run(peeks + "peek 3\n+\n").Output);
        Assert.Null(Run(peeks + "peek 3\n").Session.LastList.Single().Window);
        Assert.Null(Run(peeks + "trim 3\n").Session.LastList.Single().Window);
        // A line given, row 1 (a file), and other commands: as always
        Assert.Contains("\n   5  a5\n", "\n" + Run(peeks + "open 3 +5\n").Output.Replace("\n  5", "\n   5"));
        Assert.Equal(5, Run(peeks + "open 3 +5\n").Session.WorkedLine);
        Assert.Contains("$file: " + In("work", "a.md"), Run(peeks + "file 3\n").Output);
        Run(peeks + "tag add 1-2 x\n");
        Assert.Equal(2, FileTags.FilesWith("x").Count);
        Assert.Empty(Run("peek a.md 1\npeek b.md 1\nopen a.md\npeek b.md 1\nrecent\ntag add 1-2 y\n").Errors);
    }

    [Fact]
    public void Recent_APeekOfAFileThatGotShorter_IsFittedToTheEnd_AndOneOfAFileGoneIsTold()
    {
        PeekFiles("a", "b");
        Run("peek a.md +50 5\npeek b.md 1\n", terminal: true);
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
        var (output, _, _, session) = Run("recent -p\nopen 2\n");
        Assert.Contains("  1  one\n  2  two\n  3  three\n", output);
        Assert.Equal(1, session.WorkedLine);
        File.WriteAllText(In("work", "a.md"), "");
        Assert.Equal(0, Run("recent -p\nopen 2\n").Session.WorkedLine);
        File.Delete(In("work", "a.md"));
        var (gone, errors, _, _) = Run("recent -p\nopen 2\n");
        Assert.Contains("a.md " + DialogText.FavoriteMissing + "  50-54", gone);
        Assert.Contains("a.md", errors);
    }

    [Fact]
    public void Recent_KeepsNinePeeks_TheOnePeekedNowFirst_AndTheSameOnesAtTheNextStart()
    {
        string[] names = [.. "abcdefghijkl".Select(c => c.ToString())];
        PeekFiles(names);
        Run(string.Concat(names.Select((name, i) => "peek " + name + ".md +" + (i + 1) + " 2\n")), terminal: true);
        var (output, _, _, session) = Run("recent -p\n", terminal: true);
        Assert.Equal(9, session.LastList.Count);
        Assert.Contains("  1  l.md  12-13\n", output);
        Assert.Contains("\n  9  d.md  4-5\n", output);
        Assert.Equal(new PeekMarks.Window(In("work", "l.md"), 12, 2), PeekMarks.Last);
        Assert.Equal(10, PeekMarks.Recent.Count);
        Assert.Empty(PeekMarks.Saved);
        // (nothing peeked now: nine of the ten kept)
        Assert.Equal(9, Run("recent -p\n").Session.LastList.Count);
        // (the file peeked when Beeline was left comes after the one peeked now)
        Assert.Contains("  2  l.md  12-13\n", Run("peek a.md 1\nrecent -p\n", terminal: true).Output);
    }

    // How often peeks.txt is written while commands run at the prompt (in a file or not at all is the window left to
    // the command given)
    private int PeeksWritten(string script)
    {
        EventLog.Clear();
        Run(script, terminal: true);
        return EventLog.All.Count(line => line.Contains(PeekMarks.FileName));
    }

    [Fact]
    public void RecentPeeks_AreWritten_OnlyWhenAnotherFileIsPeeked()
    {
        PeekFiles("a", "b", "c");
        Run("peek a.md 5\n", terminal: true);
        // (one write when the shell is left, as its last peek changed)
        Assert.Equal(1, PeeksWritten("peek a.md 5\n" + string.Concat(Enumerable.Repeat("+\n++\n-\nG\npeek /a4\n.\n", 20))));
        Assert.Equal(2, PeeksWritten("+\n-\n-\npeek b.md 5\n+\n+\n"));
        Assert.Equal(3, PeeksWritten("+\npeek a.md 5\n+\npeek b.md 5\n+\n"));
        // (a file left where it is kept already is not written again)
        Assert.Equal(1, PeeksWritten("peek c.md 5\n+\n"));
        Assert.Equal(0, PeeksWritten(".\n+\n-\n"));
        // (back in the file Beeline was left in, where it was: only the order changes, and it is written)
        Assert.Equal(2, PeeksWritten("peek a.md +20 3\n.\npeek c.md +2 5\n"));
        PeekMarks.Load();
        Assert.Equal(["c.md", "a.md", "b.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
        // A script of commands is one write, at the prompt after it
        Run("reg many = peek a.md 3\nreg many += peek b.md 3\nreg many += peek c.md 3\nreg many += peek a.md 4\nreg many += peek b.md 7\n");
        Assert.Equal(2, PeeksWritten("run $many\n"));
        Assert.Equal(0, PeeksWritten("pwd\nrecent\nrecent -p\n"));
        // In a script of the tests nothing is written
        var before = File.ReadAllText(PeekMarks.FilePath);
        Run("peek a.md 1\npeek c.md 1\npeek b.md 1\n");
        Assert.Equal(before, File.ReadAllText(PeekMarks.FilePath));
    }

    [Fact]
    public void RecentPeeks_AreOnTheDisk_AsSoonAsAnotherFileIsPeeked()
    {
        PeekFiles("a", "b");
        Run("peek a.md +10 5\npeek b.md 5\nclip text " + PeekMarks.FilePath + "\n", terminal: true);
        // (what peeks.txt had at the second prompt: the paste bin of the test)
        Assert.Contains("+14\t10\t5\t" + In("work", "a.md"), ShellRegisters.Clip);
        Assert.DoesNotContain("b.md", ShellRegisters.Clip);
    }

    [Fact]
    public void RecentPeeks_OfTwoWindows_AreMerged()
    {
        PeekFiles("a", "b", "c", "d");
        Run("peek a.md 1\npeek b.md 1\n", terminal: true);
        PeekMarks.Add([new(In("work", "d.md"), 4, 2, LastShown: 5)]);
        Run("peek c.md 1\n", terminal: true);
        Assert.Equal(["c.md", "d.md", "b.md", "a.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
        // The saved peeks are not touched
        Run("peek a.md +3 2\npeek save intro\npeek b.md 1\npeek c.md 1\n", terminal: true);
        Assert.Equal("intro", Assert.Single(PeekMarks.Saved).Name);
        Assert.Contains("  1  intro  3-4  ", Run("peek saved\n").Output);
    }

    [Fact]
    public void RecentPeeks_ThatCannotBeRead_AreKeptInMemory_AndTheFileIsNotWrittenOver()
    {
        PeekFiles("a", "b");
        File.WriteAllText(PeekMarks.FilePath, "intro\t1\t2\t" + In("work", "a.md") + "\n");
        using (new FileStream(PeekMarks.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Contains("a.md  1-3", Run("peek a.md 3\npeek b.md 2\npwd\nrecent -p\n", terminal: true).Output);
        }

        Assert.Equal("intro\t1\t2\t" + In("work", "a.md") + "\n", File.ReadAllText(PeekMarks.FilePath));
    }

    [Fact]
    public void RecentPeeks_FollowAFileRenamed_InMemoryAndOnTheDisk_AndAreClearedByForget()
    {
        PeekFiles("a", "b", "c");
        Assert.Contains("  2  z.md  1-2", Run("peek a.md 2\npeek b.md 1\nrename a.md z.md\nrecent -p\n").Output);
        Run("peek z.md 2\npeek b.md 1\nrename z.md y.md\n", terminal: true);
        Assert.Contains(PeekMarks.Recent, window => window.Path == In("work", "y.md"));
        Assert.DoesNotContain(PeekMarks.Recent, window => window.Path == In("work", "z.md"));
        // (the name of a file gone, taken by another that was peeked: one row of it)
        File.Delete(In("work", "b.md"));
        Run("peek c.md 1\nrename y.md b.md\n", terminal: true);
        Assert.Single(PeekMarks.Recent, window => window.Path == In("work", "b.md"));
        var output = Run("peek b.md 1\npeek c.md 1\nforget\n" + DialogText.ChoiceYes + "\nrecent -p\n", terminal: true).Output;
        Assert.Contains(Lang.T("No recent peeks yet: peek a file"), output);
        PeekMarks.Load();
        Assert.Empty(PeekMarks.Recent);
        // (those not written yet too)
        Assert.Contains(Lang.T("No recent peeks yet: peek a file"), Run("peek b.md 1\npeek c.md 1\nforget\nrecent -p\n", yes: true).Output);
    }

    [Fact]
    public void RecentPeeks_LeaveOutTheBufferAndTheCommandsFile()
    {
        PeekFiles("a", "b");
        Run("buffer new\ninsert $buffer bottom some text\npeek $buffer\npeek a.md 1\npeek $buffer\npeek a.md 2\n", terminal: true);
        Assert.Equal(["a.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
        var (output, _, _, _) = Run("peek $buffer\necho one\nagain edit\npeek $cmd\npeek a.md 1\npeek b.md 1\n", terminal: true);
        Assert.Contains("  1  some text\n", output);
        Assert.Contains("echo one\n", output);
        Assert.Equal(["b.md", "a.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
    }

    [Fact]
    public void RecentPeeks_FilesOfOneName_HaveTheFolder_AlsoWhenOneIsAFileAndTheOtherAPeek()
    {
        PeekFiles("a", "b");
        Directory.CreateDirectory(In("work", "sub"));
        File.WriteAllText(In("work", "sub", "a.md"), "x\n");
        var rows = ListRows(Run("new sub/q\ninsert sub/a.md bottom y\npeek a.md 2\npeek b.md 1\nrecent\n").Output);
        Assert.Contains(rows, row => row.Contains("a.md (sub)"));
        Assert.Contains(rows, row => row.Contains("a.md (work)  1-2"));
    }

    [Fact]
    public void RecentPeeks_AsHighAsTheWindow_AreShownAsHighAsItIsThen()
    {
        PeekFiles("a", "b");
        Shell.PeekLinesAuto = true;
        Keys("peek a.md +10\npeek b.md\nexit\n", height: 20);
        var kept = PeekMarks.Recent.Single(window => window.Path == In("work", "a.md"));
        Assert.Equal((10, int.MaxValue - 9), (kept.First, kept.Count));
        Assert.InRange(kept.LastShown!.Value, 15, 28);
        // (read again, and shown in a window of another height)
        PeekMarks.Load();
        Assert.Contains(kept, PeekMarks.Recent);
        var (output, errors, _) = Keys("recent -p\nopen 2\nexit\n", height: 12);
        Assert.Equal(string.Empty, errors);
        Assert.Contains("10  a10", output);
        Assert.DoesNotContain("  " + kept.LastShown + "  a" + kept.LastShown, output);
        Assert.Equal(kept with { LastShown = null }, PeekMarks.Last);
        // (peeklines a number now: as many lines)
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 3;
        PeekMarks.Add([kept]);
        Assert.Contains("  12  a12\n-v lines 10-12 of 60\n", Run("peek b.md 1\nrecent -p\nopen 2\n").Output);
        Shell.PeekLinesAuto = true;
        // Rows given: kept as rows
        Keys("peek a.md\npeek = 4\npeek b.md\nexit\n", height: 20);
        Assert.Contains(File.ReadAllLines(PeekMarks.FilePath), line => line.StartsWith("+=4\t1\t4\t", StringComparison.Ordinal));
        PeekMarks.Load();
        Assert.True(PeekMarks.Recent.Single(window => window.Path == In("work", "a.md")).Rows);
        Keys("recent -p\nopen 2\nexit\n", height: 20);
        Assert.Equal(new PeekMarks.Window(In("work", "a.md"), 1, 4, true), PeekMarks.Last);
    }

    [Fact]
    public void RecentPeeks_Parse_LeavesOutLinesItCannotRead()
    {
        var path = In("work", "long.md");
        PeekMarks.Parse("+9\t5\t5\t" + path + "\n+3\t5\t5\t" + path + "2\n+x\t5\t5\t" + path + "3\n+\t5\t5\t" + path + "4\n+=\t5\t5\t" + path +
                        "5\n+=8\t5\t5\t" + path + "6\n+7\t5\t2\t" + path + "\n");
        Assert.Equal([new(path, 5, 5, LastShown: 9), new(path + "6", 5, 5, true, 8)], PeekMarks.Recent);
        Assert.Empty(PeekMarks.Saved);
        Assert.Null(PeekMarks.Last);
    }

    [Fact]
    public void RecentPeeks_OfTheSameFile_AreOne_AlsoBeforeTheFileIsReadAgain()
    {
        PeekMarks.Window a = new(In("work", "a.md"), 1, 2, LastShown: 2), b = new(In("work", "b.md"), 3, 2, LastShown: 4);
        Assert.True(PeekMarks.Add([a, b]));
        Assert.True(PeekMarks.Add([a, b]));
        PeekMarks.Follow(a.Path, b.Path);
        Assert.Equal([a with { Path = b.Path }], PeekMarks.Recent);
        // A path with a tab cannot be kept
        PeekMarks.Add([a with { Path = a.Path + "\tx" }]);
        Assert.Equal([a with { Path = b.Path }], PeekMarks.Recent);
    }

    [Fact]
    public void Recent_LinesUpThePeeksWithTheFiles()
    {
        PeekFiles("a", "b");
        var output = Run("new a-long-name\npeek a.md 2\npeek b.md 1\nrecent\n").Output;
        Assert.Contains("\n  3  a.md            1-2\n", output);
    }

    // The lines of the peeks shown, without the markers
    private static List<StyledLine> Lines(List<StyledLine> shown) =>
        [.. shown.Where(line => line.Text.TrimStart().Length > 0 && char.IsAsciiDigit(line.Text.TrimStart()[0]))];

    [Theory]
    [InlineData("open big.md +290\n", 290)]
    [InlineData("file big.md 290\nopen\n", 290)]
    [InlineData("file big.md 290\nopen big.md\n", 290)]
    [InlineData("find -t \"line 290\"\nopen 1\n", 290)]
    [InlineData("open big.md +290\nopen 1\n", 290)]
    [InlineData("open big.md +300\n", 300)]
    [InlineData("open big.md +999\n", 300)]
    public void Open_NearTheEnd_FillsTheWindow_AndLineStays(string script, int line)
    {
        File.WriteAllText(In("work", "big.md"), string.Concat(Enumerable.Range(1, 300).Select(i => "line " + i + "\n")));
        Shell.PeekLinesAuto = true;
        var (shown, session, _) = InWindow(script, (80, 20));
        Assert.Equal(line, session.WorkedLine);
        Assert.Equal((line, 1), session.LastList.Single().At);
        Assert.Equal("line 300", Lines(shown)[^1].Text.TrimStart().Split("  ")[1]);
        var rows = shown.Count(row => row.Text.Contains("line "));
        Assert.True(rows >= 15, rows.ToString());
        // In lines (a script, the setting peeklines): as many, up to the end
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 20;
        var (output, _, _, script1) = Run(script);
        Assert.Contains("  281  line 281\n", output);
        Assert.DoesNotContain("  280  line 280\n", output);
        Assert.Contains("  300  line 300\n", output);
        Assert.Equal(line, script1.WorkedLine);
    }

    [Fact]
    public void Open_InTheMiddle_IsAtTheLine_AndAFileShorterThanTheWindow_IsShownFromTheTop()
    {
        File.WriteAllText(In("work", "big.md"), string.Concat(Enumerable.Range(1, 300).Select(i => "line " + i + "\n")));
        File.WriteAllText(In("work", "small.md"), "one\ntwo\nthree\n");
        Shell.PeekLinesAuto = true;
        var (shown, _, _) = InWindow("open big.md +100\n", (80, 20));
        Assert.Contains("100  line 100", Lines(shown)[0].Text);
        (shown, var session, _) = InWindow("open small.md +3\n", (80, 20));
        Assert.Contains("1  one", Lines(shown)[0].Text);
        Assert.Equal(3, Lines(shown).Count);
        Assert.Equal(3, session.WorkedLine);
        File.WriteAllText(In("work", "empty.md"), "");
        Assert.Equal(0, Run("open empty.md\n").Session.WorkedLine);
        // (nothing moved: not told)
        Shell.Markers = false;
        Assert.Equal("  1  one\n  2  two\n  3  three\n", Run("open small.md\n").Output);
        Assert.Equal("  1  one\n  2  two\n  3  three\n", Run("open small.md +1\n").Output);
        // peek is at the line asked for
        (shown, _, _) = InWindow("peek big.md +290\n", (80, 20));
        Assert.Contains("290  line 290", Lines(shown)[0].Text);
        // Lines that wrap: the last is seen to its end, and the line is in the window
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 30).Select(i => "P" + i + " " + string.Concat(Enumerable.Repeat("words ", 40)) + "end" + i + "\n")));
        (shown, session, _) = InWindow("open long.md +29\n", (80, 20));
        Assert.Contains(shown, row => row.Text.Contains("29  P29"));
        Assert.Contains("end30", Lines(shown)[^1].Text);
        Assert.Contains(shown, row => row.Text.Contains("27  P27"));
        Assert.Equal(29, session.WorkedLine);
    }

    // The steps of undo, as changes lists them after commands
    private static List<string> Steps(string output) =>
        [.. output.Split('\n').Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"^ +\d+  ")).Select(line => line.Trim().Split("  ", 2)[1])];

    private string BufferText => File.ReadAllText(Buffers.Of(Buffers.Main)!.Path);

    [Fact]
    public void Write_IsAStep_BelowTheChangesOfTheBuffer_AndOlderChangesOfTheFileCanBeUndone()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        const string work = "change n.md +1 ONE\nbuffer n.md\ninsert $buffer bottom two\ninsert $buffer bottom three\nwrite\n";
        Assert.Equal(["insert $buffer bottom three", "insert $buffer bottom two", "write n.md", "change n.md +1 ONE"],
            Steps(Run(work + "changes\n").Output));
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("drop\n", yes: true);
        // The buffer first, as before: the file stays
        var (_, errors, _, _) = Run(work + "undo 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\ntwo\nthree\n", Text("n.md"));
        Assert.Equal("ONE\n", BufferText);
        Run("drop\n", yes: true);
        File.WriteAllText(In("work", "n.md"), "one\n");
        // A change of another file after those of the buffer: the write comes before it
        Assert.Equal(["insert $buffer bottom two", "write n.md", "insert plot.md bottom X", "insert $buffer bottom one"],
            Steps(Run("buffer n.md\ninsert $buffer bottom one\ninsert plot.md bottom X\ninsert $buffer bottom two\nw\nchanges\n").Output));
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("drop\n", yes: true);
        // Then the write, and the older change
        (var output, errors, _, _) = Run(work + "undo 3\nbuffer\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Undone: {0}", "write n.md"), output);
        Assert.Contains(Lang.F("Undone: {0}", "change n.md +1 ONE"), output);
        Assert.DoesNotContain(Lang.T("It has changes not written: write writes them, drop throws them away"), output);
        Assert.Equal("one\n", Text("n.md"));
        // And all again
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("drop\n", yes: true);
        (output, errors, _, _) = Run(work + "undo 4\nredo 4\nwrite\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\ntwo\nthree\n", Text("n.md"));
        Assert.Equal("ONE\ntwo\nthree\n", BufferText);
        Assert.Contains(Lang.F("Nothing to write: {0} is as $buffer", In("work", "n.md")), output);
    }

    [Fact]
    public void Write_Undone_LeavesTheBuffer_AndTheNextWriteIsNotRefused()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (_, errors, _, _) = Run("buffer n.md\nchange $buffer +1 ONE\nwrite\nundo\nundo\nredo\nredo\nchange $buffer +1 TWO\nwrite\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("TWO\n", Text("n.md"));
        // $file and $line stay where they were, as write leaves them
        (_, errors, _, var session) = Run("insert $buffer bottom two\nwrite\ndrop\nfile plot.md 1\nundo\n", yes: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("TWO\n", Text("n.md"));
        Assert.Equal((In("work", "plot.md"), 1), (session.WorkedFile, session.WorkedLine));
        Assert.Equal(In("work", "n.md"), session.LastList.Single().Path);
        // The text written is not lost: redo brings it back
        Assert.Equal("TWO\n", Text("n.md"));
        Run("buffer n.md\ninsert $buffer bottom two\nwrite\ndrop\nundo\nredo\n", yes: true);
        Assert.Equal("TWO\ntwo\n", Text("n.md"));
    }

    [Fact]
    public void Write_OverAnotherFile_CanBeUndone_AndTheBufferIsThenWrittenToTheFileBefore()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "m.md"), "other\n");
        Run("buffer n.md\nwrite m.md\nundo\n", yes: true);
        Assert.Equal("other\n", Text("m.md"));
        Assert.Equal(In("work", "n.md"), Buffers.Of(Buffers.Main)!.Source);
        Assert.False(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        // (kept in buffer.info: the next start has it)
        Assert.Contains("file=" + In("work", "n.md") + "\n", File.ReadAllText(Buffers.InfoPath(Buffers.Main)));
        Run("change $buffer +1 ONE\nwrite\n");
        Assert.Equal(("ONE\n", "other\n"), (Text("n.md"), Text("m.md")));
        // Written elsewhere since: undone in the file, and the buffer stays with the file it has
        Run("write m.md\nwrite new.md\nundo\n", yes: true);
        Assert.Equal("other\n", Text("m.md"));
        Assert.Equal(In("work", "new.md"), Buffers.Of(Buffers.Main)!.Source);
    }

    [Fact]
    public void Write_OfAFileChangedByAnotherProgram_IsNotUndone_AndAnotherBufferIsNotTouched()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "m.md"), "other\n");
        // Another buffer: a write of the buffer before it is undone in the file, and says nothing about this one
        var (_, errors, _, _) = Run("buffer n.md\nchange $buffer +1 ONE\nwrite\nbuffer n.md\nundo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\n", Text("n.md"));
        (_, errors, _, _) = Run("change $buffer +1 TWO\nwrite\n");
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing is written (write other.md keeps $buffer in another file)", In("work", "n.md")), errors);
        Assert.Equal("one\n", Text("n.md"));
        // Changed since: nothing is written over
        Run("drop\n", yes: true);
        var output = WithBetween("buffer n.md\nchange $buffer +1 ONE\nwrite\n", () => File.WriteAllText(In("work", "n.md"), "elsewhere\n"), "undo 2\nredo\nwrite kept.md\n");
        Assert.Contains(Lang.F("{0} has changed since: {1} is not undone", In("work", "n.md"), "write n.md"), output);
        Assert.Equal("elsewhere\n", Text("n.md"));
        Assert.Equal("ONE\n", File.ReadAllText(In("work", "kept.md")));

        // A session with something done between two commands
        string WithBetween(string first, Action between, string then)
        {
            var lines = new Queue<string>((first + "\0\n" + then).Split('\n', StringSplitOptions.RemoveEmptyEntries));
            var written = new StringWriter();
            var run = new ShellSession(new Reader(() =>
            {
                if (lines.TryPeek(out var next) && next == "\0")
                {
                    lines.Dequeue();
                    between();
                }

                return lines.TryDequeue(out var line) ? line : null;
            }), written, written, In("work"), false, true);
            Shell.Run(run);
            return written.ToString();
        }
    }

    private sealed class Reader(Func<string?> next) : TextReader
    {
        public override string? ReadLine() => next();
    }

    [Fact]
    public void Write_OfANewFile_OrOfAFileAsItIs_IsNoStep_AndOneTooLargeIsTold()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "same.md"), "one\n");
        var (none, _, _, _) = Run("buffer n.md\nwrite\nwrite new.md\nwrite same.md\nchanges\n", yes: true);
        Assert.Empty(Steps(none));
        Assert.DoesNotContain("new.md", none.Replace(In("work", "new.md"), string.Empty));
        File.WriteAllText(In("work", "big.md"), new string('x', 2 * 1024 * 1024 + 1) + "\n");
        var (output, _, _, _) = Run("buffer n.md\nwrite big.md\nchanges\n", yes: true);
        Assert.Contains(Lang.F("(this cannot be undone: {0} is larger than 2 MB)", "big.md"), output);
        Assert.Contains(Lang.T("Nothing to undo: the changes made here cannot be undone"), output);
        Assert.Equal("one\n", Text("big.md"));
    }

    [Fact]
    public void Write_LeavesWhatCanBeRedoneInTheBuffer_ButNotInTheFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (_, errors, _, _) = Run("buffer n.md\ninsert $buffer bottom two\ninsert $buffer bottom three\nundo\nwrite\nredo\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(("one\ntwo\n", "one\ntwo\nthree\n"), (Text("n.md"), BufferText));
        Run("drop\n", yes: true);
        // A change of the file undone before the write: nothing to redo, and nothing written over
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (output, _, _, _) = Run("insert n.md bottom lost\nundo\nbuffer n.md\ninsert $buffer bottom two\nwrite\nredo\n");
        Assert.Contains(Lang.T("Nothing to redo"), output);
        Assert.Equal("one\ntwo\n", Text("n.md"));
        Run("drop\n", yes: true);
        // (the buffer not changed in between)
        output = Run("insert plot.md bottom lost\nundo\nbuffer n.md\nwrite plot.md\nredo\n", yes: true).Output;
        Assert.Contains(Lang.T("Nothing to redo"), output);
        output = Run("buffer n.md\ninsert $buffer bottom three\nwrite\nundo 2\nredo\ninsert $buffer bottom X\nwrite plot.md\nredo\n", yes: true).Output;
        Assert.Contains(Lang.T("Nothing to redo"), output);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void UndoAndRedo_GoThroughAllSteps_WhateverIsWrittenFromTheBuffer(int seed)
    {
        // Commands in any order on two files and the buffer, also lines moved between them and some undone on the way: undo
        // goes back to the start, and redo to the end, never stopped, and each write after that is as it should be
        var random = new Random(seed);
        for (var round = 0; round < 3; round++)
        {
            string[] files = [In("work", "a.md"), In("work", "b.md")];
            File.WriteAllText(files[0], "a1\na2\na3\na4\n");
            File.WriteAllText(files[1], "b1\nb2\nb3\nb4\n");
            Run("buffer a.md\n", yes: true);
            List<string> script = [];
            for (var i = 0; i < 25; i++)
            {
                string Name() => random.Next(4) switch { 0 => "a.md", 1 => "b.md", _ => "$buffer" };
                var (from, to) = (Name(), Name());
                script.Add(random.Next(8) switch
                {
                    0 or 1 or 2 => "insert " + Name() + " bottom t" + i,
                    3 => "write",
                    4 => "write " + (random.Next(2) == 0 ? "a.md" : "b.md"),
                    5 when from != to => "lines " + from + " 1 > " + to + " bottom cut",
                    6 => random.Next(2) == 0 ? "undo" : "undo 2",
                    7 => "redo",
                    _ => "change " + Name() + " +1 c" + i
                });
            }

            // (a change at the end: nothing left to redo, so redo ends where the commands did)
            script.Add("insert a.md bottom end");
            string State() => string.Join("|", files.Append(Buffers.Of(Buffers.Main)!.Path).Select(File.ReadAllText));
            string start = State(), end = string.Empty, back = string.Empty;
            var wrong = new StringWriter();
            var step = 0;
            var keptWrites = false;
            var reader = new Reader(() =>
            {
                if (step < script.Count) return script[step++];
                switch (step++ - script.Count)
                {
                    case 0:
                        end = State();
                        // (a write undone whose text is in no file stays in redo after other changes: redo goes on to it)
                        keptWrites = ((System.Collections.ICollection)typeof(ShellSession).GetField("_redo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Shell.Current)!).Count > 0;
                        wrong.GetStringBuilder().Clear();
                        return "undo 200";
                    case 1:
                        back = State();
                        return "redo 200";
                    default:
                        return null;
                }
            });
            Shell.Run(new ShellSession(reader, new StringWriter(), wrong, In("work"), false, true));
            var told = string.Join("\n", script) + "\n" + wrong;
            Assert.True(wrong.ToString().Length == 0, told);
            Assert.True(back == start, told + "\n" + back);
            Assert.True(keptWrites || end == State(), told);
            Run("drop\n", yes: true);
        }
    }

    // A session with something done between the commands (an Action)
    private string Between(bool yes, params object[] items) => Between(yes, false, items);

    private string Between(bool yes, bool terminal, object[] items)
    {
        var queue = new Queue<object>(items);
        var output = new StringWriter();
        Shell.Run(new ShellSession(new Reader(() =>
        {
            while (queue.TryDequeue(out var item))
            {
                if (item is string line) return line;
                ((Action)item)();
            }

            return null;
        }), output, output, In("work"), terminal, yes));
        return output.ToString();
    }

    [Fact]
    public void Write_Undone_IsKeptForRedo_WhenHalfOfAnOlderStepIsUndone()
    {
        // Lines cut to the buffer, and the buffer dropped: undo puts them back in the file, and the text typed and written is
        // only in redo
        foreach (var (first, gone) in new[] { ("buffer n.md", "buffer plot.md"), ("buffer new", "drop") })
        {
            File.WriteAllText(In("work", "n.md"), "n1\n");
            File.WriteAllText(In("work", "m.md"), "m1\nm2\n");
            var output = Between(true, first, "lines m.md 1 > $buffer bottom cut", "insert $buffer bottom LONG", "write m.md", gone, "undo 2",
                () => Assert.Equal("m1\nm2\n", Text("m.md")), "changes", "redo", "undo", "redo");
            Assert.Contains(Lang.F("Redone: {0}", "write m.md"), output);
            Assert.DoesNotContain("is not redone", output);
            Assert.EndsWith("m1\nLONG\n", Text("m.md").Replace("\r\n", "\n"));
            Run("drop\n", yes: true);
        }
    }

    [Fact]
    public void Write_Undone_IsKeptForRedo_WhenTheBufferIsDropped_AndStepsAfterItToo()
    {
        File.WriteAllText(In("work", "m.md"), "m1\nm2\n");
        var output = Between(true, "buffer new", "lines m.md 1 > $buffer bottom cut", "insert $buffer bottom LONG", "insert plot.md bottom P",
            "write m.md", "insert m.md bottom END", "undo 5", () => Assert.Equal("m1\nm2\n", Text("m.md")), "drop", "redo 9");
        Assert.DoesNotContain("is not redone", output);
        Assert.Equal("m1\nLONG\nEND\n", Text("m.md").Replace("\r\n", "\n"));
    }

    [Fact]
    public void Write_IsNotLetGoBeforeOlderSteps_AndTheFileWrittenOverCanBeBroughtBack()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        File.WriteAllText(In("work", "m.md"), "other\n");
        var typed = string.Concat(Enumerable.Range(1, 60).Select(i => "insert $buffer bottom t" + i + "\n"));
        var (output, _, _, _) = Run("buffer n.md\n" + typed + "write m.md\nchanges\nundo 49\nundo\n", yes: true);
        Assert.Equal(50, Steps(output).Count);
        Assert.Equal("write m.md", Steps(output)[^1]);
        Assert.Equal("other\n", Text("m.md"));
        // Typed on: the older lines are let go first
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Run("drop\n", yes: true);
        (output, _, _, _) = Run("buffer n.md\n" + typed + "write m.md\n" + string.Concat(Enumerable.Repeat("insert $buffer bottom x\n", 30)) + "changes\n", yes: true);
        Assert.Equal("write m.md", Steps(output)[^1]);
    }

    [Fact]
    public void Write_IsOnTop_WhenTheBufferIsNotAsItsStepsLeftIt()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        File.WriteAllText(In("work", "m.md"), "other\n");
        var output = Between(true, "buffer n.md", "insert $buffer bottom one",
            () => File.AppendAllText(Buffers.Of(Buffers.Main)!.Path, "elsewhere\n"), "write m.md", "changes", "undo");
        Assert.Equal(["write m.md", "insert $buffer bottom one"], Steps(output));
        Assert.Equal("other\n", Text("m.md"));
    }

    [Fact]
    public void Write_Undone_TheBufferWithTheOnlyCopy_HasChangesNotWritten()
    {
        // Read from the file written
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "buffer n.md", "insert $buffer bottom TYPED", "write", "buffer n.md", "undo");
        Assert.Equal(("n1\n", "n1\nTYPED\n"), (Text("n.md"), BufferText));
        Assert.True(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains(Lang.F("{0} was changed meanwhile: nothing is written (write other.md keeps $buffer in another file)", In("work", "n.md")), errors);
        Run("drop\n", yes: true);
        // (and redone: it has none)
        Between(true, "buffer n.md", "insert $buffer bottom TYPED", "write", "buffer n.md", "undo", "redo");
        Assert.False(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        Assert.Equal("n1\nTYPED\n", Text("n.md"));
        Run("drop\n", yes: true);
        // Written to another file, and the file it came from does not have the text
        File.WriteAllText(In("work", "m.md"), "other\n");
        Between(true, "buffer n.md", () => File.WriteAllText(In("work", "n.md"), "gone\n"), "write m.md", "undo");
        Assert.True(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        Run("drop\n", yes: true);
        // (deleted: nor)
        Between(true, "buffer n.md", () => File.Delete(In("work", "n.md")), "write m.md", "undo");
        Assert.True(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        Run("drop\n", yes: true);
        // (an empty buffer has nothing to lose)
        Between(true, "buffer new", "write m.md", "undo");
        Assert.False(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
        Assert.Equal("other\n", Text("m.md"));
        // (as the file has it: none)
        File.WriteAllText(In("work", "n.md"), "gone\n");
        Run("drop\n", yes: true);
        Between(true, "buffer n.md", "write m.md", "undo");
        Assert.False(Buffers.HasChanges(Buffers.Of(Buffers.Main)!));
    }

    [Fact]
    public void Write_Undone_InOneBeeline_AnotherBufferOfTheFile_IsNotWrittenOverIt()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "buffer n.md", "insert $buffer bottom X", "insert plot.md bottom z", "write", () =>
        {
            // (another Beeline: the buffer read again, with the same file and content)
            var buffer = Buffers.Of(Buffers.Main)!;
            Assert.Equal(DialogText.Success, Buffers.Make(Buffers.Main, ".md", File.ReadAllBytes(buffer.Path), buffer.Source));
            File.AppendAllText(buffer.Path, "Y\n");
        }, "undo");
        Assert.Equal("n1\n", Text("n.md"));
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains("was changed meanwhile", errors);
        Assert.Equal("n1\nX\nY\n", BufferText);
    }

    [Fact]
    public void Write_OfABufferWithoutAnId_FromAnOlderVersion_IsUndoneAsAnother()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Run("buffer n.md\n");
        var info = Buffers.InfoPath(Buffers.Main);
        File.WriteAllLines(info, File.ReadAllLines(info).Where(line => !line.StartsWith("id=", StringComparison.Ordinal)));
        var (_, errors, _, _) = Run("insert $buffer bottom X\nwrite\nundo 2\nredo 2\ninsert $buffer bottom Y\nwrite\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("n1\nX\nY\n", Text("n.md"));
    }

    [Fact]
    public void Write_Undone_WhenTheInfoOrTheFileCannotBeWritten_IsNotHalfUndone()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        IDisposable? locked = null;
        Between(true, "buffer n.md", "insert $buffer bottom X", "write", "insert plot.md bottom z", "undo",
            () => { locked = Blocked(Buffers.InfoPath(Buffers.Main)); }, "undo 2",
            () => locked!.Dispose());
        // (the buffer first: the line typed is undone, and then the write is not)
        Assert.Equal("n1\nX\n", Text("n.md"));
        Run("drop\n", yes: true);
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "buffer n.md", "insert $buffer bottom X", "write", "undo",
            () => { locked = Blocked(In("work", "n.md")); }, "undo",
            () => locked!.Dispose());
        Assert.Equal("n1\nX\n", Text("n.md"));
        // (the info put back as it was: the file is as the buffer knows it)
        Assert.True(Buffers.SourceIsAsKept(Buffers.Of(Buffers.Main)!));
    }

    [Fact]
    public void Write_Undone_LineIsNotPastTheEndOfTheFile()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        var (_, _, _, session) = Run("drop\nbuffer new\ninsert $buffer bottom A\ninsert $buffer bottom B\ninsert plot.md bottom z\nwrite n.md\nfile n.md 2\nundo\n", yes: true);
        Assert.Equal((In("work", "n.md"), (int?)null), (session.WorkedFile, session.WorkedLine));
        (_, _, _, session) = Run("drop\nbuffer new\ninsert $buffer bottom A\ninsert $buffer bottom B\ninsert plot.md bottom z\nwrite n.md\nfile n.md 1\nundo\n", yes: true);
        Assert.Equal(1, session.WorkedLine);
    }

    [LinksFact]
    public void Write_ToALinkToAFileNotThere_LeavesTheLink()
    {
        File.CreateSymbolicLink(In("work", "link.md"), In("work", "nowhere.md"));
        var (_, errors, _, _) = Run("buffer new\ninsert $buffer bottom A\nwrite link.md\nundo\n", yes: true);
        Assert.Contains(Lang.F("{0} is a link to a file that is not there: write to another name", In("work", "link.md")), errors);
        Assert.False(File.Exists(In("work", "nowhere.md")));
        Assert.Equal(In("work", "nowhere.md"), new FileInfo(In("work", "link.md")).LinkTarget);
    }

    [Fact]
    public void Open_NearTheEnd_ALineAdded_AndAWindowLessHigh_ShowTheLineOpened()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "l" + i + "\n")));
        Run("set autopeek true\n");
        foreach (var added in new[] { "insert bottom NEW", "set autopeek false\ninsert bottom NEW\n." })
        {
            foreach (var window in new[] { false, true })
            {
                File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "l" + i + "\n")));
                Shell.AutoPeek = added.StartsWith("insert", StringComparison.Ordinal);
                var script = "open long.md +98\n" + added + "\n";
                var shown = window ? InWindow(script, (80, 24)).Output : Run(script).Output;
                Assert.Contains("101  NEW", shown);
            }
        }

        Shell.AutoPeek = false;
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "l" + i + "\n")));
        var (shownLines, _, _) = InWindow("open long.md +98\npeek = 4\n", (80, 24));
        Assert.Equal(["l95", "l96", "l97", "l98"], Lines(shownLines)[^4..].Select(line => line.Text.Trim().Split("  ")[1]));
        // A look elsewhere is as it was
        (shownLines, _, _) = InWindow("open long.md +98\npeek top\n.\n", (80, 24));
        Assert.DoesNotContain(Lines(shownLines)[^5..], line => line.Text.Contains("l100") || line.Text.Contains("l98"));
        Run("set autopeek false\n");
    }

    [Fact]
    public void Open_AFileMadeShorterElsewhere_IsAtTheLastLine()
    {
        File.WriteAllText(In("work", "long.md"), "1\n2\n3\n4\n5\n");
        ShellSession? session = null;
        Between(true, "file long.md 5", () => File.WriteAllText(In("work", "long.md"), "1\n2\n"), "open long.md", "echo $line", () => { session = Shell.Current; });
        Assert.Equal(2, session!.WorkedLine);
    }

    [Fact]
    public void RecentPeeks_AreTheLinesShown_NotThoseOfTheFileLater()
    {
        File.WriteAllText(In("work", "wide.md"), string.Concat(Enumerable.Repeat(new string('w', 300) + "\n", 40)));
        PeekFiles("b");
        InWindow("peek wide.md\npeek b.md 2\n", (80, 24));
        var kept = PeekMarks.Recent.Single(window => Path.GetFileName(window.Path) == "wide.md");
        Assert.InRange(kept.LastShown!.Value, 2, 8);
        // Restored and left without a look: as it was
        Run("peek wide.md 3\n", terminal: true);
        var text = File.ReadAllText(PeekMarks.FilePath);
        Run("recent\n", terminal: true);
        Assert.Equal(text, File.ReadAllText(PeekMarks.FilePath));
        // A newer place of another window is not put back by a shell that did not show it
        Run("peek wide.md 3\n", terminal: true);
        PeekMarks.Add([new(In("work", "wide.md"), 30, 2, LastShown: 31)]);
        Run("peek b.md 1\n", terminal: true);
        Assert.Equal(30, PeekMarks.Recent.Single(window => Path.GetFileName(window.Path) == "wide.md").First);
        // (from a version without recent peeks: listed)
        File.WriteAllText(PeekMarks.FilePath, "*\t3\t2\t" + In("work", "wide.md") + "\n");
        Run("peek b.md 1\n", terminal: true);
        Assert.Equal((3, 4), PeekMarks.Recent.Where(window => Path.GetFileName(window.Path) == "wide.md").Select(window => (window.First, window.LastShown!.Value)).Single());
    }

    [Fact]
    public void RecentPeeks_LeaveOutAPeekOfNoLines_AndAFileNoLongerThere()
    {
        PeekFiles("a", "b");
        File.WriteAllText(In("work", "empty.md"), string.Empty);
        Run("peek empty.md\npeek b.md 1\npeek a.md +900 3\npeek b.md 1\n", terminal: true);
        Assert.Equal(["b.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
        Between(true, true, ["peek a.md 1", () => File.Move(In("work", "a.md"), In("work", "renamed.md")), "peek b.md 1", "recent -p"]);
        Assert.DoesNotContain(PeekMarks.Recent, window => Path.GetFileName(window.Path) == "a.md");
    }

    [Fact]
    public void RecentPeeks_AFileRenamedToTheNameOfOneGone_HasNotThePlaceOfThatOne()
    {
        PeekFiles("a", "b", "c");
        Run("peek a.md +10 3\npeek b.md +20 4\npeek c.md 1\n", terminal: true);
        File.Delete(In("work", "a.md"));
        Run("rename b.md a.md\n", terminal: true);
        Assert.Equal([("c.md", 1), ("a.md", 20)], PeekMarks.Recent.Select(window => (Path.GetFileName(window.Path), window.First)));
        // (in memory too, and one that was not peeked)
        File.WriteAllText(In("work", "new.md"), "x\n");
        File.Delete(In("work", "a.md"));
        Run("rename new.md a.md\n", terminal: true);
        Assert.Equal(["c.md"], PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
        Assert.Equal([In("work", "x.md")], PeekMarks.Followed([new(In("work", "y.md"), 1, 1)], In("work", "y.md"), In("work", "x.md")).Select(window => window.Path));
    }

    [Fact]
    public void RecentPeeks_NotWritten_AreWrittenAtALaterPrompt_AndLoggedOnce()
    {
        PeekFiles("a", "b");
        Run("peek a.md 1\npeek b.md 1\npeek save\n", terminal: true);
        File.WriteAllText(PeekMarks.FilePath, "\t1\t1\t" + In("work", "a.md") + "\n");
        var locked = Blocked(PeekMarks.FilePath, read: true);
        EventLog.Clear();
        Between(true, true, ["peek a.md 2", "peek b.md 1", "pwd", "pwd",
            () => Assert.Equal(1, EventLog.All.Count(line => line.Contains("Peeks not read"))), () => locked.Dispose(), "pwd",
            () => Assert.Contains("a.md", File.ReadAllText(PeekMarks.FilePath).Split('\n')[1])]);
        PeekMarks.Load();
        Assert.Contains("a.md", PeekMarks.Recent.Select(window => Path.GetFileName(window.Path)));
    }

    [Fact]
    public void Forget_WithPeeksThatCannotBeRead_ForgetsNothing_AndTellsIt()
    {
        PeekFiles("a", "b");
        Run("peek a.md 1\npeek b.md 1\n", terminal: true);
        using (Blocked(PeekMarks.FilePath, read: true))
        {
            var (output, _, _, _) = Run("clip lines a.md 1\nforget\ny\n", terminal: true, yes: true);
            Assert.DoesNotContain(Lang.T("Forgotten: the commands typed, $clip, $peek, recent peeks, $out, $calc, what & repeats, the last search and the undo steps"), output);
            Assert.NotNull(ShellRegisters.Clip);
        }

        // Only recent peeks (no last one): forgotten too
        File.WriteAllText(PeekMarks.FilePath, "+3\t1\t3\t" + In("work", "a.md") + "\n");
        Assert.Equal(DialogText.Success, PeekMarks.Forget());
        Assert.Equal(string.Empty, File.ReadAllText(PeekMarks.FilePath));
    }

    [UnixFact]
    public void RecentPeeks_OfAPathWithATab_AreKeptInMemory()
    {
        PeekFiles("a", "b\tx");
        var (output, _, _, _) = Run("peek \"b\tx.md\" 2\npeek a.md 1\npwd\nrecent -p\n", terminal: true);
        Assert.Contains("1-2", output);
    }

    [Fact]
    public void Recent_ARowThatIsADirectoryNow_IsTold()
    {
        PeekFiles("a", "b");
        var output = Between(true, true, ["peek a.md 1", "peek b.md 1", "recent -p", () =>
        {
            File.Delete(In("work", "a.md"));
            Directory.CreateDirectory(In("work", "a.md"));
        }, "open 2"]);
        Assert.Contains(Lang.F("Not a file: {0}", In("work", "a.md")), output);
        Directory.Delete(In("work", "a.md"));
    }

    [Fact]
    public void Recent_WithTenRowsOrMore_LinesUp_AndAFileInBothPartsIsNamedOnce()
    {
        PeekFiles("a", "b", "c", "d", "e", "f", "a-much-longer-name");
        var script = string.Concat(new[] { "a", "b", "c", "d", "e", "f", "a-much-longer-name" }.Select(name => "insert " + name + ".md bottom x\npeek " + name + ".md 3\n"));
        var (output, errors, _, _) = Run(script + "recent\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        var rows = output.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"^ +\d+  \S+\.md +\d")).ToList();
        Assert.True(rows.Count >= 13, output[^1500..]);
        // (the first row is after the prompt)
        rows = rows[^13..];
        Assert.Single(rows.Select(row => System.Text.RegularExpressions.Regex.Match(row, @"^ +\d+  \S+ +").Length).Distinct());
        Assert.StartsWith("   2  ", rows[0]);
        Assert.EndsWith("  1-3", rows[^1]);
    }

    [Fact]
    public void Words_OfALongLine_AreNumberedOnce_WithTheColumnsOfEachWord()
    {
        var random = new Random(5);
        string[] parts = ["a", "bc", " ", "  ", "é", "e\u0301", "\u0301", "漢", "\U0001F600", "\U0001F468\u200D\U0001F469", "\u200B", "-", "'", "\t", "\r", "\n", ".", "\u00AD", "1"];
        for (var round = 0; round < 3000; round++)
        {
            var line = string.Concat(Enumerable.Range(0, random.Next(30)).Select(_ => parts[random.Next(parts.Length)]));
            foreach (var blanks in new[] { false, true })
            {
                var numbers = LineWords.NumberedRows(line, 60, blanks).SelectMany(row => row.Numbers.Select(number => row.Text.Substring(number.Start, number.Length)));
                Assert.Equal(LineWords.Find(line, blanks).Select((word, n) => "#" + (n + 1) + ":" + LineWords.ColumnOf(line, word.Start)), numbers);
            }
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        LineWords.NumberedRows(string.Concat(Enumerable.Repeat("word ", 20000)), 80);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), clock.Elapsed.ToString());
    }

    [Theory]
    [InlineData(1, 50)]
    [InlineData(2, 50)]
    [InlineData(3, 10)]
    [InlineData(4, 10)]
    [InlineData(5, 200)]
    [InlineData(6, 200)]
    public void Undo_NeverTakesTextOffTheDisk_ThatRedoCannotBringBack_WhateverHappensToTheBuffer(int seed, int steps)
    {
        // Commands in any order, with buffers dropped and read anew: each text typed that undo takes off the disk is in redo,
        // a text written and undone stays in redo after other changes, no step is stopped, and each write over a file can be
        // undone
        var random = new Random(seed);
        var settings = Shell.UndoSteps;
        var redo = typeof(ShellSession).GetField("_redo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var undo = typeof(ShellSession).GetField("_undo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        string[] files = [In("work", "a.md"), In("work", "b.md"), In("work", "c.md")];
        try
        {
            Shell.UndoSteps = steps;
            for (var round = 0; round < 12; round++)
            {
                foreach (var other in Directory.GetFiles(In("work"), "x*.md")) File.Delete(other);
                foreach (var file in files) File.WriteAllText(file, string.Concat(Enumerable.Range(1, 5).Select(i => Path.GetFileName(file)[..1] + i + "\n")));
                Run("drop\nbuffer a.md\n", yes: true);
                List<string> script = [];
                HashSet<string> before = [];
                var told = new StringWriter();
                ShellSession session = null!;
                var reader = new Reader(() =>
                {
                    if (script.Count > 0) Check(script[^1]);
                    told.GetStringBuilder().Clear();
                    if (script.Count == 35) return null;
                    before = [.. Disk(), .. session is null ? [] : InSteps(redo, true)];
                    script.Add(Next(script.Count));
                    return script[^1];
                });
                session = new ShellSession(reader, told, told, In("work"), false, true);
                Shell.Run(session);
                Run("drop\n", yes: true);

                IEnumerable<string> Disk() => Directory.GetFiles(In("work"), "*.md").Append(Buffers.Of(Buffers.Main)?.Path ?? files[0])
                    .Where(File.Exists).SelectMany(file => LinesTyped(File.ReadAllBytes(file)));

                IEnumerable<string> LinesTyped(byte[] content) => System.Text.Encoding.UTF8.GetString(content).Split('\n').Where(line => line.StartsWith('t'));

                void Check(string command)
                {
                    var all = string.Join("\n", script) + "\n" + told;
                    // (a file deleted: told, and the steps before it stay)
                    Assert.False(!told.ToString().Contains("no longer there") && (told.ToString().Contains("is not undone") || told.ToString().Contains("is not redone")), all);
                    // (a buffer thrown away, or a file deleted, loses its text on purpose: asked first)
                    if (command.Split(' ')[0] is "drop" or "buffer" or "delete") return;
                    HashSet<string> kept = [.. Disk(), .. InSteps(redo, false), .. InSteps(undo, false)];
                    Assert.True(before.IsSubsetOf(kept), all + "\nlost: " + string.Join(' ', before.Except(kept)));
                }

                // The texts typed in the steps of undo or redo (written: only those of a write undone, the text of which may be
                // nowhere else; a change undone and then made otherwise is gone from redo, as in any editor)
                IEnumerable<string> InSteps(System.Reflection.FieldInfo field, bool written)
                {
                    foreach (var step in (System.Collections.IEnumerable)field.GetValue(session)!)
                    {
                        object? Of(string name) => step.GetType().GetProperty(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)!.GetValue(step);
                        if (written && Of("Written") is null) continue;
                        foreach (var (_, stepBefore, stepAfter) in (List<(string Path, byte[] Before, byte[] After)>)Of("Files")!)
                        {
                            // (of a write undone, the text it wrote)
                            foreach (var text in (written ? [] : LinesTyped(stepBefore)).Concat(LinesTyped(stepAfter))) yield return text;
                        }
                    }
                }

                string Next(int i)
                {
                    string Name() => random.Next(4) switch { 0 => "a.md", 1 => "b.md", 2 => "c.md", _ => "$buffer" };
                    var (from, to) = (Name(), Name());
                    return random.Next(18) switch
                    {
                        16 => "delete " + Path.GetFileName(files[random.Next(1, 3)]),
                        17 => random.Next(2) == 0 ? "new " + Path.GetFileName(files[random.Next(1, 3)]) : "rename " + Path.GetFileName(files[random.Next(1, 3)]) + " x" + i + ".md",
                        0 or 1 or 2 or 3 => "insert $buffer bottom t" + i,
                        4 => "insert " + Name() + " bottom t" + i,
                        5 or 6 => "write",
                        7 => "write " + Path.GetFileName(files[random.Next(3)]),
                        8 or 9 when from != to => "lines " + from + " 1 > " + to + " bottom cut",
                        10 => "undo",
                        11 or 12 => "undo " + random.Next(2, 6),
                        13 => "redo " + random.Next(1, 4),
                        14 => random.Next(3) switch { 0 => "drop", 1 => "buffer new", _ => "buffer " + Path.GetFileName(files[random.Next(3)]) },
                        _ => "pwd"
                    };
                }
            }
        }
        finally
        {
            Shell.UndoSteps = settings;
        }
    }

    // As at the next start: the buffers are read from the disk
    private static void BuffersReadAnew() =>
        ((System.Collections.IDictionary)typeof(Buffers).GetField("Read", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!).Clear();

    private static Buffers.Buffer TheBuffer => Buffers.Of(Buffers.Main)!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Write_UndoneOrRedone_BeelineStoppedInBetween_TheBufferHasChangesAtTheNextStart(bool redo, bool fileWritten)
    {
        // Stopped after the buffer is marked, before the file is written or after it: the first part is run alone
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "buffer n.md", "insert $buffer bottom X", "write", redo ? "undo 2" : "undo", () =>
        {
            var steps = (System.Collections.IList)typeof(ShellSession).GetField(redo ? "_redo" : "_undo", hidden)!.GetValue(Shell.Current)!;
            typeof(ShellSession).GetMethod("MarkBuffer", hidden)!.Invoke(null, [steps[^1], redo]);
        });
        if (fileWritten) File.WriteAllText(In("work", "n.md"), redo ? "n1\nX\n" : "n1\n");
        BuffersReadAnew();
        Assert.True(Buffers.HasChanges(TheBuffer));
        var (_, errors, _, _) = Run("write\n");
        Assert.Contains("was changed meanwhile", errors);
    }

    [Fact]
    public void Write_Redone_WhenTheInfoCannotBeWritten_IsNotRedone()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        IDisposable? locked = null;
        var output = Between(true, "buffer n.md", "insert $buffer bottom X", "write", "undo 2",
            () => { locked = Blocked(Buffers.InfoPath(Buffers.Main)); }, "redo",
            () => locked!.Dispose(),
            () => Assert.Equal("n1\n", Text("n.md")), () => Assert.True(Buffers.SourceIsAsKept(TheBuffer)), "redo 2");
        Assert.Contains(Lang.F("Redone: {0}", "write n.md"), output);
        Assert.Equal("n1\nX\n", Text("n.md"));
        BuffersReadAnew();
        Assert.False(Buffers.HasChanges(TheBuffer));
    }

    [Fact]
    public void Write_Undone_WhenTheInfoOrTheBufferCannotBeRead_LosesNothing()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        File.WriteAllText(In("work", "m.md"), "m1\n");
        IDisposable? locked = null;
        void Lock(string path) => locked = Blocked(path, read: true);
        Between(true, "buffer n.md", "insert plot.md bottom q", () => File.AppendAllText(TheBuffer.Path, "X\n"), "write",
            () => Lock(Buffers.InfoPath(Buffers.Main)), "undo", () => locked!.Dispose());
        Assert.Equal("n1\nX\n", Text("n.md"));
        Run("drop\n", yes: true);
        Between(true, "buffer n.md", "write m.md", () => File.Delete(In("work", "n.md")), () => Lock(TheBuffer.Path), "undo", () => locked!.Dispose());
        Assert.True(Buffers.HasChanges(TheBuffer));
    }

    [Fact]
    public void Write_Undone_AfterTheBufferWasWrittenElsewhere_TheOnlyCopyIsNotThrownAwayUnasked()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        File.WriteAllText(In("work", "m.md"), "m1\n");
        Between(true, "buffer n.md", "insert $buffer bottom X", "insert plot.md bottom z", "write m.md", "write c.md",
            () => File.Delete(In("work", "c.md")), "undo");
        Assert.Equal("m1\n", Text("m.md"));
        Assert.True(Buffers.HasChanges(TheBuffer));
        Run("drop\n", yes: true);
        // Not only a write: the text of the buffer taken out of the file, and put back
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "insert n.md bottom X", "buffer n.md", "write m.md", "undo 2",
            () => Assert.True(Buffers.HasChanges(TheBuffer)), "redo 2",
            () => Assert.False(Buffers.HasChanges(TheBuffer)));
        Assert.Equal(In("work", "m.md"), TheBuffer.Source);
    }

    [Fact]
    public void Write_Undone_AndRedone_TheBufferOfAnOlderVersion_IsWrittenToTheFileItHad()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        File.WriteAllText(In("work", "m.md"), "m1\n");
        Run("buffer n.md\n");
        var info = Buffers.InfoPath(Buffers.Main);
        File.WriteAllLines(info, File.ReadAllLines(info).Where(line => !line.StartsWith("id=", StringComparison.Ordinal)));
        Between(true, "write m.md", "undo", () => Assert.Equal(In("work", "n.md"), TheBuffer.Source), "redo");
        Assert.Equal(In("work", "m.md"), TheBuffer.Source);
        Assert.Contains("\nid=", File.ReadAllText(info));
        // (the same when the file it had is gone: redo finds the buffer with the changes undo gave it)
        Between(true, "buffer n.md", () => File.Delete(In("work", "n.md")), () => File.WriteAllText(In("work", "m.md"), "m1\n"), "write m.md", "undo", "redo");
        Assert.Equal(In("work", "m.md"), TheBuffer.Source);
        Assert.False(Buffers.HasChanges(TheBuffer));
    }

    [Fact]
    public void Write_OfAFileWithTwoPaths_IsRedone_AndTheOnlyCopyIsKept()
    {
        Directory.CreateDirectory(In("work", "sub"));
        if (OperatingSystem.IsWindows())
        {
            // (a junction needs no rights, as a link does)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", ["/c", "mklink", "/J", In("work", "j"), In("work", "sub")]) { CreateNoWindow = true })!.WaitForExit();
        }
        else
        {
            Directory.CreateSymbolicLink(In("work", "j"), In("work", "sub"));
        }

        var file = Path.Combine(In("work", "sub"), "n.md");
        File.WriteAllText(file, "s1\ns2\n");
        var output = Between(true, "buffer new", "lines sub/n.md 1 > $buffer bottom cut", "insert $buffer bottom LONG", "write j/n.md", "drop",
            "undo 2", () => Assert.Equal("s1\ns2\n", File.ReadAllText(file)), "redo");
        Assert.DoesNotContain("is not redone", output);
        Assert.Contains("LONG", File.ReadAllText(file));
        File.WriteAllText(file, "s1\n");
        Between(true, "buffer sub/n.md", () => File.WriteAllText(file, "other\n"), "write j/n.md", "undo");
        // (the link before the folder it leads to: the folder of the test can be deleted)
        Directory.Delete(In("work", "j"));
        Assert.Equal("other\n", File.ReadAllText(file));
        Assert.True(Buffers.HasChanges(TheBuffer));
    }

    [Fact]
    public void Write_IsNotLetGoForTheMemory_BeforeOlderSteps()
    {
        File.WriteAllText(In("work", "n.md"), string.Concat(Enumerable.Repeat(new string('x', 99) + "\n", 15000)));
        File.WriteAllText(In("work", "m.md"), "m1\n");
        var (output, _, _, _) = Run("buffer n.md\n" + string.Concat(Enumerable.Repeat("insert $buffer bottom x\n", 14)) + "write m.md\nchanges\n", yes: true);
        Assert.Equal("write m.md", Steps(output)[^1]);
        Assert.InRange(Steps(output).Count, 5, 13);
    }

    [Fact]
    public void Undo_OfHalfAStep_LeavesWhatWasTypedInRedo()
    {
        File.WriteAllText(In("work", "n.md"), "n1\nn2\nn3\n");
        File.WriteAllText(In("work", "m.md"), "m1\n");
        (string, string) Both() => (Text("n.md"), Text("m.md"));
        var output = Between(true, "buffer new", "lines n.md 1 > $buffer bottom cut", "lines n.md 1 > m.md bottom cut", "insert m.md bottom Z",
            "insert n.md bottom LONG", "drop", "undo 4", () => Assert.Equal(("n1\nn2\nn3\n", "m1\n"), Both()), "redo 9",
            () => Assert.Equal(("n3\nLONG\n", "m1\nn2\nZ\n"), Both()), "undo 9");
        Assert.DoesNotContain("is not redone", output);
        Assert.DoesNotContain("is not undone", output);
        Assert.Equal(("n1\nn2\nn3\n", "m1\n"), Both());
    }

    [Fact]
    public void Undo_GoesOn_PastAFileMadeAgain_AndTellsIt()
    {
        foreach (var made in new[] { "write n.md", "new n.md", "rename x.md n.md", "copy src/n.md sub", "move src/n.md sub" })
        {
            var dir = made.EndsWith("sub", StringComparison.Ordinal) ? In("work", "sub") : In("work");
            Directory.CreateDirectory(In("work", "sub"));
            Directory.CreateDirectory(In("work", "src"));
            File.WriteAllText(Path.Combine(dir, "n.md"), "n1\n");
            File.WriteAllText(In("work", "x.md"), "x1\n");
            File.WriteAllText(In("work", "src", "n.md"), "s1\n");
            var name = Path.GetRelativePath(In("work"), Path.Combine(dir, "n.md")).Replace('\\', '/');
            var output = Between(true, "insert plot.md bottom P", "insert " + name + " bottom A", "insert " + name + " bottom B",
                () => File.Delete(Path.Combine(dir, "n.md")), "buffer new", made, "undo 9");
            Assert.True(output.Contains(Lang.F("({0} older changes of {1} cannot be undone now: the file was made again)", 2, "n.md")), made + "\n" + output);
            Assert.Contains(Lang.F("Undone: {0}", "insert plot.md bottom P"), output);
            Assert.DoesNotContain("is not undone", output);
            Run("drop\n", yes: true);
            foreach (var folder in new[] { "sub", "src" }) Directory.Delete(In("work", folder), true);
            File.Delete(In("work", "x.md"));
            if (File.Exists(In("work", "n.md"))) File.Delete(In("work", "n.md"));
        }

        // A file renamed in letter case only keeps them
        File.WriteAllText(In("work", "c.md"), "c1\n");
        var (kept, _, _, _) = Run("insert c.md bottom A\nrename c.md C.md\nchanges\n");
        Assert.DoesNotContain("cannot be undone now", kept);
    }

    [Fact]
    public void Open_NearTheEnd_LinesAddedOneAfterAnother_AreAllShown()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 100).Select(i => "l" + i + "\n")));
        var (shown, _, _) = InWindow("open long.md +98\ninsert bottom A\n.\ninsert bottom B\n.\n", (80, 24));
        Assert.Contains("102  B", Lines(shown)[^1].Text);
    }

    [Fact]
    public void RecentPeeks_OfAFileShownWhole_AreTheWindowKept()
    {
        PeekFiles("a", "b");
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 7;
        Run("peek a.md all\npeek b.md 1\n", terminal: true);
        Assert.Equal((1, 7), PeekMarks.Recent.Where(window => Path.GetFileName(window.Path) == "a.md").Select(window => (window.First, window.LastShown!.Value)).Single());
    }

    [Fact]
    public void Redo_TakesTheOnlyCopyOutOfTheFile_TheBufferWithIt_HasChangesNotWritten()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "insert n.md bottom X", "undo", "buffer n.md", () => Assert.False(Buffers.HasChanges(TheBuffer)), "redo");
        Assert.Equal("n1\nX\n", Text("n.md"));
        Assert.True(Buffers.HasChanges(TheBuffer));
    }

    [Fact]
    public void Buffers_Put_LeavesABufferMadeByAnotherBeelineMeanwhile_AsItIs()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Run("buffer n.md\n");
        var old = TheBuffer;
        var other = File.ReadAllText(Buffers.InfoPath(Buffers.Main)).Replace("id=" + old.Id, "id=other");
        File.WriteAllText(Buffers.InfoPath(Buffers.Main), other);
        Assert.Equal(DialogText.Success, Buffers.Put(old, In("work", "m.md"), "X"));
        Assert.Equal(other, File.ReadAllText(Buffers.InfoPath(Buffers.Main)));
        Assert.Equal(("other", In("work", "n.md")), (TheBuffer.Id, TheBuffer.Source));
    }

    // The lines of the last peek shown, by number ("40-49"), in a script (peeklines 10)
    private string LastWindow(string script)
    {
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 10;
        Shell.Markers = true;
        var output = Run(script).Output;
        var shown = System.Text.RegularExpressions.Regex.Matches(output, @"lines (\d+-\d+) of");
        return shown.Count == 0 ? output : shown[^1].Groups[1].Value;
    }

    private void LinesFile(string name = "long.md", int lines = 200) =>
        File.WriteAllText(In("work", name), string.Concat(Enumerable.Range(1, lines).Select(i => "l" + i + "\n")));

    [Fact]
    public void PeekRecall_GoesBackToTheWindowTheFileWasOpenedWith_AfterMovingAround_AndBackAgain()
    {
        LinesFile();
        Shell.Markers = false;
        foreach (var start in new[] { "open long.md +40", "peek long.md +40", "peek long.md 40-49", "open long.md +40\nopen +40" })
        {
            foreach (var moves in new[] { "+", "++\n++\n-", "G", "gg", "peek /l150", "peek bottom", "peek = 4", "peek 70%", "peek +120", "\n" })
            {
                var script = start + "\n" + moves + "\n";
                var moved = LastWindow(script);
                Assert.Equal("40-49", LastWindow(script + "pr\n"));
                // (pr again: where it was moved to)
                Assert.Equal(moved, LastWindow(script + "pr\npr\n"));
                Assert.Equal("40-49", LastWindow(script + "pr\npr\npeek recall\n"));
            }
        }
    }

    [Fact]
    public void PeekRecall_StartsAgain_WithALookAtTheFile_AndAnotherFile()
    {
        LinesFile();
        LinesFile("other.md");
        Shell.Markers = false;
        Assert.Equal("80-89", LastWindow("open long.md +40\n_\nopen +80\n_\npr\n"));
        Assert.Equal("80-89", LastWindow("open long.md +40\n_\nopen long.md +80\n+\npr\n"));
        Assert.Equal("80-89", LastWindow("peek long.md +40\n_\npeek long.md +80\n+\npr\n"));
        Assert.Equal("5-14", LastWindow("peek long.md +40\npeek other.md +5\n_\npr\n"));
        Assert.Equal("1-10", LastWindow("peek long.md +40\npeek other.md\n_\npr\n"));
        // A search in a file named starts a look; one in the file peeked starts none
        Assert.Equal("98-107", LastWindow("peek long.md +40\n_\npeek long.md /l100\n_\npr\n"));
        Assert.Equal("98-107", LastWindow("peek long.md +40\n_\nfind -t l100\npeek 1\n_\npr\n"));
        // (a peek of another file by a command that starts none: that window)
        var typed = LastWindow("peek long.md +40\n_\na other.md +100\nmore\n..\n");
        LinesFile("other.md");
        Assert.Equal(typed, LastWindow("peek long.md +40\n_\na other.md +100\nmore\n..\n_\npr\n"));
        LinesFile("other.md");
        // (a peek that failed starts nothing after it)
        Assert.Equal("40-49", LastWindow("peek long.md +40\npeek nothere.md\n_\npr\n"));
        Assert.Equal("40-49", LastWindow("peek long.md +40\npeek /l100\n_\npr\n"));
        // A row of a list (here, the file of a peek: the last list), and peek back
        Assert.Equal("1-10", LastWindow("peek long.md +40\n_\npeek other.md\nls\npeek long.md\n_\npr\n"));
        Assert.Equal("40-49", LastWindow("peek long.md +40 10\nps\npeek other.md\npb\n_\npr\n"));
        Assert.Equal("40-49", LastWindow("peek long.md +40 10\nps\npeek long.md +80\npb\n_\npr\n"));
        // (and "peek notes.md bottom", a file named)
        Assert.Contains("200", LastWindow("peek long.md +40\npeek other.md bottom\n^\npr\n"));
    }

    [Fact]
    public void PeekRecall_IsTold_WithNothingToGoBackTo_AndKeepsLine()
    {
        // (and nothing is offered after it)
        Assert.Equal("peek recall ", Tab(Completion(), "peek recall "));
        Assert.Equal("pr ", Tab(Completion(), "pr "));
        LinesFile();
        var (output, errors, _, _) = Run("pr\n");
        Assert.Contains(Lang.T("Nothing to go back to: open or peek a file first, then pr brings back that window"), errors);
        (_, errors, _, _) = Run("peek long.md\npr now\n");
        Assert.Contains(Lang.T("peek recall takes nothing after it (pr goes back to where you opened the file)"), errors);
        (_, errors, _, _) = Run("peek long.md\nforget\npr\n", yes: true);
        Assert.Contains(Lang.T("Nothing to go back to: open or peek a file first, then pr brings back that window"), errors);
        // $line stays, as after a peek
        var (_, _, _, session) = Run("open long.md +40\nG\nfile long.md 150\npr\n");
        Assert.Equal(150, session.WorkedLine);
        Assert.Equal(string.Empty, output);
    }

    [Fact]
    public void PeekRecall_InAFileThatGotShorter_IsAtTheEnd_AndFollowsAFileRenamed()
    {
        LinesFile();
        Shell.Markers = false;
        Shell.PeekLinesAuto = false;
        Shell.PeekLines = 10;
        var output = Between(true, "open long.md +150", "gg", () => LinesFile(lines: 100), "pr");
        Assert.Contains("  100  l100", output[output.LastIndexOf("  91  ", StringComparison.Ordinal)..]);
        LinesFile();
        Assert.Equal("40-49", LastWindow("open long.md +40\nG\nrename long.md renamed.md\npr\n"));
    }

    [Fact]
    public void PeekRecall_InTheWindow_IsAsHighAsTheWindowItWent()
    {
        LinesFile();
        Shell.PeekLinesAuto = true;
        var (shown, _, _) = InWindow("open long.md +100\npeek = 3\npr\n", (80, 24));
        var lines = Lines(shown);
        Assert.True(lines.Count > 10, lines.Count.ToString());
        Assert.Contains(lines, line => line.Text.Contains("100  l100"));
    }

    [Fact]
    public void Clip_OfARegister_CopiesLinesOfIt_AsOfAFile()
    {
        const string three = "reg notes = first line\nreg notes += second storm\nreg notes += third line\n";
        foreach (var (command, copied) in new[]
                 {
                     ("clip $notes", "first line\nsecond storm\nthird line"),
                     ("clip $notes[2-3]", "second storm\nthird line"),
                     ("clip $notes[2]", "second storm"),
                     ("clip lines $notes 2-3", "second storm\nthird line"),
                     ("clip lines $notes 1,3", "first line\nthird line"),
                     ("clip lines $notes +2 5", "second storm\nthird line"),
                     ("clip lines $notes storm", "second storm"),
                     ("clip text $notes", "first line\nsecond storm\nthird line"),
                     ("clip lines $NOTES 3", "third line")
                 })
        {
            ShellRegisters.Clip = null;
            var (output, errors, _, _) = Run(three + command + "\n");
            Assert.True(errors.Length == 0, command + ": " + errors);
            Assert.Equal(copied, ShellRegisters.Clip);
            Assert.Contains(Lang.T("Kept for $clip (no clipboard here)"), output);
        }

        Assert.Contains(Lang.F("Lines {0}-{1} of {2}", 2, 3, "$notes"), Run(three + "clip lines $notes 2-3\n").Output);
        Assert.Contains("  $notes[2-3]\n", Run(three + "clip $notes[2-3]\n").Output);
        Assert.Contains(Lang.F("{0} ({1} characters)", "$notes", 34), Run(three + "clip text $notes\n").Output);
        // Lines that are not there are refused, and nothing is copied
        ShellRegisters.Clip = "before";
        foreach (var command in new[] { "clip $notes[5]", "clip lines $notes 5", "clip lines $notes nothing", "clip $notes[2" })
        {
            var (_, errors, _, _) = Run(three + command + "\n");
            Assert.True(errors.Length > 0, command);
            Assert.Equal("before", ShellRegisters.Clip);
        }

        Assert.Contains(Lang.F("{0} has {1} lines", "$notes", 3), Run(three + "clip lines $notes 5\n").Errors);
    }

    [Fact]
    public void Clip_OfANameThatIsAPath_CopiesTheLinesOfTheFile()
    {
        File.WriteAllText(In("work", "f.md"), "one\ntwo\nthree\n");
        ShellRegisters.Clip = null;
        Run("peek f.md\nclip lines $file 2-3\n");
        Assert.Equal("two\nthree", ShellRegisters.Clip);
        Run("peek f.md\nclip text $file\n");
        Assert.Equal("one\ntwo\nthree", ShellRegisters.Clip);
        // (a register that holds a path: the text of the register, as typed after clip)
        Run("reg where = " + In("work", "f.md") + "\nclip text $where\n");
        Assert.Equal(In("work", "f.md"), ShellRegisters.Clip);
        // (and alone, as before: the path)
        Run("peek f.md\nclip $file\n");
        Assert.Equal(In("work", "f.md"), ShellRegisters.Clip);
        // The buffer: its lines, as $buffer[2-3] puts them in
        Run("buffer f.md\nclip $buffer[2-3]\n", yes: true);
        Assert.Equal("two\nthree", ShellRegisters.Clip);
        Run("clip lines $buffer 1\ndrop\n", yes: true);
        Assert.Equal("one", ShellRegisters.Clip);
    }

    [Fact]
    public void Move_SeveralRows_AsksFirst_TellsEach_AndTheRestGoOn()
    {
        // (in a folder alone: ls lists the rows given)
        Directory.CreateDirectory(In("work", "m", "drafts"));
        foreach (var name in new[] { "a.md", "b.md", "c.md" }) File.WriteAllText(In("work", "m", name), name);
        File.WriteAllText(In("work", "m", "drafts", "b.md"), "there");
        // Asked first: no moves nothing
        var (output, _, _, _) = Run("cd m\nls\nmove 2-4 drafts\n");
        Assert.Contains(Lang.T("Nothing moved"), output);
        Assert.True(File.Exists(In("work", "m", "a.md")));
        // Yes: each told, one that cannot be is told, and the rest go on
        var (moved, errors, _, session) = Run("cd m\nls\nmove 2-4 drafts\n", yes: true);
        Assert.Contains(Lang.F("Moved to {0}", In("work", "m", "drafts", "a.md")), moved);
        Assert.Contains(Lang.F("Moved to {0}", In("work", "m", "drafts", "c.md")), moved);
        // (the file in the way is named)
        Assert.Contains(In("work", "m", "drafts", "b.md"), errors);
        Assert.Contains(Lang.F("Moved {0} of {1} to {2}", 2, 3, In("work", "m", "drafts")), moved);
        // (the question of a script, answered by yes given, goes with the messages)
        Assert.Contains(Lang.F("Move the {0} rows above to {1}?", 3, In("work", "m", "drafts")), moved + errors);
        Assert.Equal(("there", "b.md"), (File.ReadAllText(In("work", "m", "drafts", "b.md")), File.ReadAllText(In("work", "m", "b.md"))));
        Assert.Equal([In("work", "m", "drafts", "a.md"), In("work", "m", "drafts", "c.md")], session.LastList.Select(item => item.Path));
        // The rows given as 1,3: those
        File.Move(In("work", "m", "drafts", "a.md"), In("work", "m", "a.md"));
        File.Move(In("work", "m", "drafts", "c.md"), In("work", "m", "c.md"));
        (moved, _, _, _) = Run("cd m\nls\nmove 2,4 drafts\n", yes: true);
        Assert.Contains(Lang.F("Moved {0} of {1} to {2}", 2, 2, In("work", "m", "drafts")), moved);
        Assert.True(File.Exists(In("work", "m", "b.md")));
    }

    [Fact]
    public void Copy_SeveralRows_DoesNotAsk_AndAFileNamedAsRowsIsThatFile()
    {
        Directory.CreateDirectory(In("work", "m", "backup"));
        foreach (var name in new[] { "a.md", "b.md" }) File.WriteAllText(In("work", "m", name), name);
        var (output, errors, _, session) = Run("cd m\nls\ncopy 2-3 backup\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Copied {0} of {1} to {2}", 2, 2, In("work", "m", "backup")), output);
        Assert.True(File.Exists(In("work", "m", "backup", "a.md")) && File.Exists(In("work", "m", "a.md")));
        Assert.Equal(2, session.LastList.Count);
        // Rows not in the list, and a file of that name
        (_, errors, _, _) = Run("cd m\nls\ncopy 2-9 backup\n");
        Assert.Contains(Lang.F("The last list has {0} rows: {1} is past it", 3, "2-9"), errors);
        (_, errors, _, _) = Run("cd m\ncopy 2-9 backup\ncopy 2--9 backup\n");
        Assert.Contains(Lang.F("No list yet, to take rows {0} from: ls, recent or find shows one", "2-9"), errors);
        File.WriteAllText(In("work", "m", "1-2"), "x");
        (output, _, _, _) = Run("cd m\ncopy 1-2 backup\n");
        Assert.Contains(Lang.F("Copied to {0}", In("work", "m", "backup", "1-2")), output);
        // A row twice is copied once, and a row number alone is one row, as before (not asked)
        Directory.CreateDirectory(In("work", "m", "twice"));
        (output, _, _, _) = Run("cd m\nls\ncopy 3,3 twice\n");
        Assert.Contains(Lang.F("Copied {0} of {1} to {2}", 1, 1, In("work", "m", "twice")), output);
        foreach (var i in Enumerable.Range(1, 12)) File.WriteAllText(In("work", "m", "z" + i.ToString("00") + ".md"), "z");
        (output, var asked, _, _) = Run("cd m\nls\nmove 14 twice\n", yes: true);
        Assert.DoesNotContain(Lang.F("Move the {0} rows above to {1}?", 1, In("work", "m", "twice")), output + asked);
        Assert.Contains(Lang.F("Moved to {0}", In("work", "m", "twice", "z09.md")), output);
        // The buffer is refused, and stays
        (_, errors, _, _) = Run("buffer new\nmove 1-1 m/twice\n", yes: true);
        Assert.Contains(Lang.T("$buffer is a buffer, not a file: write notes.md gives it a file"), errors);
        Assert.True(File.Exists(Buffers.Of(Buffers.Main)!.Path));
        Run("drop\n", yes: true);
        // Moved: asked first (here yes), and the new places are the last list
        Directory.CreateDirectory(In("work", "m", "moved"));
        var row = System.Text.RegularExpressions.Regex.Match(Run("cd m\nls\n").Output, @"(\d+)  a\.md").Groups[1].Value;
        (output, _, _, session) = Run("cd m\nls\nmove " + row + "-" + (int.Parse(row) + 1) + " moved\n", yes: true);
        Assert.Contains(Lang.F("Moved {0} of {1} to {2}", 2, 2, In("work", "m", "moved")), output);
        Assert.Equal([In("work", "m", "moved", "a.md"), In("work", "m", "moved", "b.md")], session.LastList.Select(item => item.Path));
    }

    // A shell started with words of the command line, as Beeline is ("Beeline notes.md +12"), and a script after it
    private (string Output, string Errors, ShellSession Session) Started(string[] words, string script, string from = "work")
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var session = new ShellSession(new StringReader(script), output, errors, In("work"), false, true)
        {
            Started = StartFiles.Parse(words, In(from))
        };
        Shell.Run(session);
        return (output.ToString().Replace("\r\n", "\n"), errors.ToString().Replace("\r\n", "\n"), session);
    }

    [Fact]
    public void StartFiles_AreFiles_AndALineWithAPlus_AndNothingElse()
    {
        var current = In("work");
        Assert.Equal(new StartFiles.Start([], null), StartFiles.Parse([], current) with { Files = [] });
        var start = StartFiles.Parse(["notes.md", "+12"], current);
        Assert.Equal([Path.Combine(current, "notes.md")], start.Files);
        Assert.Equal(12, start.Line);
        Assert.Equal(12, StartFiles.Parse(["+12", "notes.md"], current).Line);
        // Options are files: Beeline takes no options
        Assert.Equal([Path.Combine(current, "--version"), Path.Combine(current, "-h")], StartFiles.Parse(["--version", "-h"], current).Files);
        // "+0", "+", "+x" are no lines; a file named "+12" is that file
        Assert.Equal(3, StartFiles.Parse(["+0", "+", "+x"], current).Files.Count);
        File.WriteAllText(In("work", "+12"), "x");
        Assert.Equal([In("work", "+12")], StartFiles.Parse(["+12"], current).Files);
        // An absolute path stays, and blank words are left out
        Assert.Equal([In("work", "a.md")], StartFiles.Parse([In("work", "a.md"), " "], In("work", "..")).Files);
    }

    [Fact]
    public void Started_WithAFile_OpensIt_InItsDirectory_AtTheLine()
    {
        Directory.CreateDirectory(In("work", "book"));
        File.WriteAllText(In("work", "book", "ch.md"), string.Concat(Enumerable.Range(1, 40).Select(i => "c" + i + "\n")));
        var (output, errors, session) = Started([In("work", "book", "ch.md"), "+20"], "pwd\n");
        Assert.Equal(string.Empty, errors);
        Assert.StartsWith("  20  c20\n", output);
        Assert.Equal((In("work", "book", "ch.md"), 20), (session.WorkedFile!, session.WorkedLine!.Value));
        Assert.Equal(In("work", "book"), session.Directory);
        // Relative to the directory Beeline is started in, and the start of a look for pr
        (output, _, session) = Started(["ch.md"], "G\npr\n", "work/book");
        Assert.Equal(In("work", "book", "ch.md"), session.WorkedFile);
        Assert.True(output.LastIndexOf("  1  c1\n", StringComparison.Ordinal) > output.LastIndexOf("  40  c40\n", StringComparison.Ordinal), output);
    }

    [Fact]
    public void Started_WithSeveralFiles_OpensTheFirst_AndAllAreTheLastList()
    {
        File.WriteAllText(In("work", "a.md"), "a\n");
        File.WriteAllText(In("work", "b.md"), "b\n");
        var (output, _, session) = Started([In("work", "a.md"), In("work", "b.md")], "open 2\n");
        Assert.Equal(In("work", "b.md"), session.WorkedFile);
        Assert.Contains("  1  a\n", output);
        Assert.Contains("  1  b\n", output);
    }

    [Fact]
    public void Started_WithAFileNotThere_OrADirectory_IsToldOrGoneTo()
    {
        var (_, errors, session) = Started([In("work", "missing.md")], "pwd\n");
        Assert.Contains(Lang.F("{0} is not there: new {0} makes it", "missing.md"), errors);
        Assert.Null(session.WorkedFile is { } file && file.EndsWith("missing.md", StringComparison.Ordinal) ? file : null);
        Directory.CreateDirectory(In("work", "dir"));
        (_, _, session) = Started([In("work", "dir")], "pwd\n");
        Assert.Equal(In("work", "dir"), session.Directory);
        // (a file of the name of an option, there: opened)
        File.WriteAllText(In("work", "--help"), "help text\n");
        var (output, _, _) = Started(["--help"], "pwd\n");
        Assert.Contains("  1  help text\n", output);
    }

    [Fact]
    public void Prompt_TheFormsOfTheSetting_KeepTheMarks()
    {
        Directory.CreateDirectory(In("work", "a", "b", "c"));
        var editMode = Shell.EditMode;
        try
        {
            string PromptIn(string form, string script = "cd a/b/c\n")
            {
                Shell.PromptForm = form;
                var session = Run(script + "exit\n").Session;
                return ShellLineReader.WithMode(session.Prompt(), VimMode.Normal);
            }

            Shell.EditMode = Shell.VimEditMode;
            Assert.Equal(ShellSession.PromptPath(In("work", "a", "b", "c")) + "> ", PromptIn(Shell.ShortPromptForm));
            Assert.EndsWith("c> ", PromptIn(Shell.FullPromptForm));
            Assert.DoesNotContain("..", PromptIn(Shell.FullPromptForm));
            Assert.Equal("[N]> ", PromptIn(Shell.ModePromptForm));
            Assert.Equal("> ", PromptIn(Shell.ArrowPromptForm));
            Assert.Equal(string.Empty, PromptIn(Shell.NoPromptForm));
            // The marks stay in each form: the buffer with changes not written
            const string changed = "buffer new\ninsert $buffer bottom x\n";
            Assert.Equal("[N][$buffer*]> ", PromptIn(Shell.ModePromptForm, changed));
            Assert.Equal("[$buffer*]> ", PromptIn(Shell.ArrowPromptForm, changed));
            Assert.Equal("[$buffer*] ", PromptIn(Shell.NoPromptForm, changed));
            Assert.EndsWith(" [$buffer*]> ", PromptIn(Shell.ShortPromptForm, changed));
            Run("drop\n", yes: true);
            // Without the keys of Vim the mode is always Insert: not told
            Shell.EditMode = Shell.PlainEditMode;
            Assert.Equal("> ", PromptIn(Shell.ModePromptForm));
        }
        finally
        {
            Shell.EditMode = editMode;
            Shell.PromptForm = Shell.FullPromptForm;
        }

        // The letter of each mode
        var prompt = "[" + ShellLineReader.ModeMark + "]> ";
        Assert.Equal(["[N]> ", "[I]> ", "[V]> ", "[L]> "],
            new[] { VimMode.Normal, VimMode.Insert, VimMode.Visual, VimMode.VisualLine }.Select(mode => ShellLineReader.WithMode(prompt, mode)));
    }

    [Fact]
    public void Prompt_TheSetting_TakesTheFormsByName_AndTheOldShortPrompt()
    {
        Assert.Equal(Shell.ModePromptForm, Shell.ParsePromptForm(" Mode "));
        Assert.Equal(Shell.ShortPromptForm, Shell.ParsePromptForm("sideways"));
        // (shortprompt of Beeline 0.4.3 and before, when there is no prompt)
        Assert.Equal(Shell.FullPromptForm, Shell.ParsePromptForm(null, "false"));
        Assert.Equal(Shell.ShortPromptForm, Shell.ParsePromptForm(null, "true"));
        Assert.Equal(Shell.ArrowPromptForm, Shell.ParsePromptForm("arrow", "false"));
        FileIo.SaveSettings();
        try
        {
            var (output, errors, _, _) = Run("set prompt arrow\nset prompt sideways\n");
            Assert.Contains("  prompt = arrow\n", output);
            Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "prompt", "sideways", "arrow"), errors);
            Assert.Equal(Shell.ArrowPromptForm, Shell.PromptForm);
            // The old name with its values
            (output, _, _, _) = Run("set shortprompt false\n");
            Assert.Contains("  prompt = full\n", output);
            (output, _, _, _) = Run("set shortprompt true\n");
            Assert.Contains("  prompt = short\n", output);
            Assert.Equal(["none", "arrow", "mode", "short", "full"], ShellCompletion.SettingValues("prompt"));
        }
        finally
        {
            Run("set prompt full\n");
        }
    }

    [Fact]
    public void Prompt_AFileOfAnOlderVersion_WithShortPrompt_IsReadAsPrompt()
    {
        FileIo.SaveSettings();
        try
        {
            var text = File.ReadAllText(Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName)).Replace("prompt=full", "shortprompt=false");
            Assert.Contains("shortprompt=false", text);
            File.WriteAllText(Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName), text);
            FileIo.LoadSettings();
            Assert.Equal(Shell.FullPromptForm, Shell.PromptForm);
            FileIo.SaveSettings();
            var saved = File.ReadAllText(Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName));
            Assert.Contains("prompt=full\n", saved.Replace("\r\n", "\n"));
            Assert.DoesNotContain("shortprompt", saved);
        }
        finally
        {
            Shell.PromptForm = Shell.FullPromptForm;
        }
    }

    [Fact]
    public void Set_ListsTheSettingsUnderTheirCategories_InColors()
    {
        FileIo.SaveSettings();
        var output = Run("set\n").Output;
        // Each category, in its order, with its settings below it
        string[] titles = ["General", "Clipboard and paste bin", "Prompt and lists", "Typing", "Peek", "Window", "Texture", "Kept by Beeline"];
        var at = titles.Select(title => output.IndexOf("\n" + Lang.T(title) + "\n", StringComparison.Ordinal)).ToList();
        Assert.True(output.StartsWith(Lang.T("General") + "\n", StringComparison.Ordinal), output[..80]);
        Assert.Equal(at.Skip(1).Order(), at.Skip(1));
        Assert.True(output.IndexOf("  peekstep ", StringComparison.Ordinal) > output.IndexOf("\n" + Lang.T("Peek") + "\n", StringComparison.Ordinal));
        Assert.True(output.IndexOf("  lastfile ", StringComparison.Ordinal) > output.IndexOf("\n" + Lang.T("Kept by Beeline") + "\n", StringComparison.Ordinal));
        Assert.Contains(Lang.T("Window") + "\n  font ", output);
        // Every setting once
        foreach (var key in FileIo.ParseSettings(FileIo.SettingsText()).Keys)
        {
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(output, "\n  " + key + " +="));
        }

        // In the window: the names, the words for on and off, the numbers and the texts in colors
        var (shown, _, _) = InWindow("set\n", (100, 60));
        var row = shown.Single(line => line.Text.StartsWith("  peekstep ", StringComparison.Ordinal));
        Assert.Equal(SyntaxStyle.Name, row.Styles![2]);
        Assert.Equal(SyntaxStyle.Number, row.Styles[^1]);
        Assert.Equal(SyntaxStyle.Keyword, shown.Single(line => line.Text.StartsWith("  paging ", StringComparison.Ordinal)).Styles![^1]);
        Assert.Equal(SyntaxStyle.String, shown.Single(line => line.Text.StartsWith("  language ", StringComparison.Ordinal)).Styles![^1]);
        Assert.Equal(SyntaxStyle.Heading4, shown.Single(line => line.Text == Lang.T("Peek")).Styles![0]);
        // (without syntaxcolors, as a peek: no colors)
        Shell.SyntaxColors = false;
        try
        {
            (shown, _, _) = InWindow("set\n", (100, 60));
            Assert.Null(shown.Single(line => line.Text.StartsWith("  peekstep ", StringComparison.Ordinal)).Styles);
        }
        finally
        {
            Shell.SyntaxColors = true;
        }
    }

    [Fact]
    public void SettingsFile_HasTheSettingsUnderTheCategories_InTheOrderOfThem()
    {
        var comments = FileIo.SettingsText().Split('\n').Where(line => line.StartsWith("; ", StringComparison.Ordinal)).Skip(1).Select(line => line[2..]);
        Assert.Equal(FileIo.SettingCategories, comments);
    }

    [Fact]
    public void Splash_TellsAboutHelpAndSet_WithTheCommandsInAColumn_InTheirColorInTheWindow()
    {
        Shell.Logo = true;
        try
        {
            var output = Run("exit\n", terminal: true).Output;
            Assert.Contains("help             " + Lang.T("List commands") + "\nset              " + Lang.T("List settings") + "\n", output);
            // In the window: the command in the style of the commands, what it does without one (as in help), and the
            // same in about
            foreach (var script in new[] { "exit\n", "about\nexit\n" })
            {
                List<StyledLine> styled = [];
                var session = new ShellSession(new StringReader(script), new StringWriter(), new StringWriter(), In("work"), true)
                {
                    ShowStyledLine = styled.Add
                };
                Shell.Run(session);
                // (the last: about writes its rows after those of the splash screen)
                var row = styled.Last(line => line.Text.StartsWith("help ", StringComparison.Ordinal));
                Assert.Equal(0, row.TextStart);
                Assert.All(row.Styles!.Take(4), style => Assert.Equal(SyntaxStyle.Code, style));
                Assert.Equal(SyntaxStyle.None, row.Styles![^1]);
                // (the rows of help in the color of the commands: one on the splash screen, and two more of about)
                Assert.Equal(script == "exit\n" ? 1 : 3,
                    styled.Count(line => line.Text.StartsWith("help", StringComparison.Ordinal) && line.Styles is [SyntaxStyle.Code, ..]));
            }
        }
        finally
        {
            Shell.Logo = false;
        }
    }

    [Fact]
    public void WindowTitle_InTheFrameDrawn_HasTheDirectory_UnlessFrameTitleIsOff_AndTheSystemFrameBeelineAlone()
    {
        var (frame, title) = (Shell.Frame, Shell.FrameTitle);
        try
        {
            Shell.Frame = Shell.DrawnFrame;
            Shell.FrameTitle = true;
            Assert.Equal(SplitWindow.TitleOf("~/../novel"), SplitWindow.WindowTitle("~/../novel"));
            Assert.True(SplitWindow.FrameOf(Shell.Frame, "box", ColorSchemes.Current, Shell.FrameTitle)!.ShowsTitle);
            Shell.FrameTitle = false;
            Assert.Equal(DialogText.ApplicationName, SplitWindow.WindowTitle("~/../novel"));
            Assert.False(SplitWindow.FrameOf(Shell.Frame, "box", ColorSchemes.Current, Shell.FrameTitle)!.ShowsTitle);
            Shell.Frame = Shell.SystemFrame;
            Shell.FrameTitle = true;
            Assert.Equal(DialogText.ApplicationName, SplitWindow.WindowTitle("~/../novel"));
            Assert.Null(SplitWindow.FrameOf(Shell.Frame, "box", ColorSchemes.Current, Shell.FrameTitle));
        }
        finally
        {
            (Shell.Frame, Shell.FrameTitle) = (frame, title);
        }
    }

    [Fact]
    public async Task FrameTitle_ChangedWithSet_ShowsAtOnce_InTheFrameDrawn()
    {
        FileIo.SaveSettings();
        await InTheWindow(90, 20, async (canvas, _, _) =>
        {
            TypeLine(canvas, "set frame canvas");
            Assert.True(await Until(() => canvas.Title.StartsWith(DialogText.ApplicationName + " – ", StringComparison.Ordinal)), canvas.Title);
            Assert.True(canvas.Frame!.ShowsTitle);
            TypeLine(canvas, "set frametitle false");
            Assert.True(await Until(() => canvas.Title == DialogText.ApplicationName && canvas.Frame is { ShowsTitle: false }), canvas.Title);
            TypeLine(canvas, "set frame system");
            Assert.True(await Until(() => canvas.Frame is null), "frame");
            TypeLine(canvas, "set frametitle true");
            await Task.Delay(300);
            Assert.Equal(DialogText.ApplicationName, canvas.Title);
        });
        Run("set frametitle true\nset frame system\n");
    }

    [Fact]
    public void P_ShowsTheLineYouAreAt_AndLinesOfTheFile_NotAsAPeek()
    {
        File.WriteAllText(In("work", "t.md"), string.Concat(Enumerable.Range(1, 12).Select(i => "line " + i + "\n")));
        var (output, errors, _, session) = Run("words t.md 9\np\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("\n  9  line 9\n", output);
        // Lines of $file, the numbers as wide as the widest
        Assert.EndsWith("\n   8  line 8\n   9  line 9\n  10  line 10\n", Run("words t.md 9\np 8-10\n").Output);
        Assert.EndsWith("\n   2  line 2\n  11  line 11\n", Run("words t.md 9\np 2,11\n").Output);
        Assert.EndsWith("\n  9  line 9\n", Run("words t.md 9\np @\n").Output);
        Assert.EndsWith("\n  4  line 4\n", Run("words t.md 9\np +4\n").Output);
        // Not a peek: the last peek, $peek, the last list and $line stay
        (output, _, _, session) = Run("peek t.md 3-4\nline 9\np 1-2\necho $peek\n.\n");
        Assert.Equal(9, session.WorkedLine);
        Assert.Equal(In("work", "t.md"), session.LastList.Single().Path);
        // (and . shows the window of the peek again)
        Assert.EndsWith("line 3\nline 4\n  3  line 3\n  4  line 4\n(lines 3-4 of 12)\n", output);
    }

    // ---- 0.4.6: print all, top, middle, bottom, the lines with a text, and another file

    // A file of 30 lines, "line 1" to "line 30", as $file
    private const string Thirty = "words t.md 1\n";

    private void WriteThirty() =>
        File.WriteAllText(In("work", "t.md"), string.Join("\n", Enumerable.Range(1, 30).Select(i => "line " + i)) + "\n");

    [Fact]
    public void Print_ShowsAllOfAFile_ItsTopMiddleAndBottom()
    {
        WriteThirty();
        var count = Shell.PeekLines;
        string Printed(int first, int last) => Run(Thirty + "print " + first + "-" + last + "\n").Output;
        Assert.Equal(Printed(1, 30), Run(Thirty + "print all\n").Output);
        Assert.Equal(Printed(1, 30), Run(Thirty + "p*\n").Output);
        // (not in a window: as many lines as the setting peeklines)
        Assert.Equal(Printed(1, count), Run(Thirty + "p^\n").Output);
        Assert.Equal(Printed(31 - count, 30), Run(Thirty + "print bottom\n").Output);
        Assert.Equal(Printed(31 - count, 30), Run(Thirty + "p_\n").Output);
        var middle = Math.Max(1, Math.Min(15 - count / 2, 31 - count));
        Assert.Equal(Printed(middle, middle + count - 1), Run(Thirty + "p:\n").Output);
        Assert.Equal(Printed(middle, middle + count - 1), Run(Thirty + "print MIDDLE\n").Output);
        // A file shorter than the window: all of it
        File.WriteAllText(In("work", "s.md"), "one\ntwo\n");
        Assert.EndsWith(": 1 word\n  1  one\n  2  two\n", Run("words s.md 1\np_\n").Output);
        // Print is no peek: the last peek and $line stay as they were
        var (output, errors, _, _) = Run(Thirty + "line 4\npeek t.md 2-3\np*\nprint\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("  4  line 4\n  2  line 2\n  3  line 3\n(lines 2-3 of 30)\n", output);
    }

    [Fact]
    public void Print_InAWindow_ShowsTheLinesThereIsRoomFor_BelowTheCommand()
    {
        WriteThirty();
        foreach (var (script, first) in new[] { ("p^", 1), ("p_", -1), ("p:", 0) })
        {
            var (output, read) = Paged(Thirty + script + "\n", (80, 10));
            var numbers = System.Text.RegularExpressions.Regex.Matches(output, @"(?<!\d)(\d+)  line \1(?!\d)")
                .Select(match => int.Parse(match.Groups[1].Value)).ToList();
            // (as many as the window has rows for, one after another, with no pause)
            Assert.Equal(0, read);
            Assert.InRange(numbers.Count, 6, 8);
            Assert.Equal(Enumerable.Range(numbers[0], numbers.Count), numbers);
            if (first == 1) Assert.Equal(1, numbers[0]);
            if (first == -1) Assert.Equal(30, numbers[^1]);
            if (first == 0) Assert.InRange(numbers[0] + numbers.Count / 2, 14, 17);
        }

        // An empty file in a window: told, as without one
        File.WriteAllText(In("work", "e.md"), string.Empty);
        foreach (var place in new[] { "top", "middle", "bottom", "all" })
        {
            var errors = new StringWriter();
            Shell.Run(new ShellSession(new StringReader("print e.md " + place + "\n"), new StringWriter(), errors, In("work"), true)
            {
                WindowSize = () => (80, 10)
            });
            Assert.Equal(Lang.F("{0} has {1} lines", "e.md", 0) + "\n", errors.ToString().Replace("\r\n", "\n"));
        }
    }

    [Fact]
    public void Print_TellsThatItTakesNoX_AndThatLGoesAfterALine()
    {
        WriteThirty();
        Assert.Contains(Lang.T("print takes no -x: a search with a regular expression is for peek (peek -x notes.md /pattern)"),
            Run(Thirty + "p -x /line.3\n").Errors);
        Assert.Equal(Lang.F("l takes the number of lines after a line: p1l20, not {0}l (at {1})", "p^", 3),
            CommandLanguage.Read("p^l20").Problem);
    }

    [UnixFact]
    public void Print_AWordWithASlashFirst_ThatIsADirectoryOfTheRoot_IsASearch()
    {
        // (on Linux and macOS /tmp is there: "p /tmp" searches tmp in $file, as "p / tmp" does)
        File.WriteAllText(In("work", "t.md"), "one\nin tmp\n");
        var (output, errors, _, _) = Run("words t.md 1\nprint /tmp\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("  2  in tmp\n", output);
    }

    [Fact]
    public void Print_WithAText_ShowsEveryLineWithIt_Numbered()
    {
        WriteThirty();
        var expected = "   3  line 3\n  13  line 13\n  23  line 23\n  30  line 30\n";
        Assert.EndsWith(expected, Run(Thirty + "print /3\n").Output);
        Assert.EndsWith(expected, Run(Thirty + "p/3\n").Output);
        Assert.EndsWith(expected, Run(Thirty + "print / 3\n").Output);
        // (letter case alike, with a blank and a wildcard, as peek searches)
        Assert.EndsWith("\n  10  line 10\n", Run(Thirty + "p/LINE 1*0\n").Output);
        // (a text with a number, a place or @ after a blank: a search, not a file "/line")
        var (found, notTold, _, _) = Run(Thirty + "print /line 2\n");
        Assert.Equal(string.Empty, notTold);
        Assert.Contains("   2  line 2\n  20  line 20\n", found);
        Assert.EndsWith("  29  line 29\n", found);
        Assert.Contains(Lang.F("No line with {0} in {1}", "line top", "t.md"), Run(Thirty + "print /line top\n").Errors);
        Assert.Contains(Lang.F("No line with {0} in {1}", "line @", "t.md"), Run(Thirty + "print /line @\n").Errors);
        // (a text in quotes, after "/ " too, as peek takes it)
        foreach (var quoted in new[] { "print / \"line 30\"", "p/\"line 30\"", "print \"/line 30\"" })
        {
            var (one, none, _, _) = Run(Thirty + quoted + "\n");
            Assert.Equal(string.Empty, none);
            Assert.EndsWith("ords\n  30  line 30\n", one);
        }
        Assert.Contains(Lang.F("No line with {0} in {1}", "storm", "t.md"), Run(Thirty + "p/storm\n").Errors);
        Assert.Contains(Lang.T("Give a text: print /storm prints every line with storm"), Run(Thirty + "print / \n").Errors);
    }

    [Fact]
    public void Print_TakesAFileFirst_AndTheFileWorkedOnStays()
    {
        WriteThirty();
        File.WriteAllText(In("work", "s.md"), "one\ntwo\nthree\n");
        // (another file: $file stays t.md)
        var (output, errors, _, _) = Run(Thirty + "print s.md 2-3\np2-3 s.md\nprint s.md /thr\np_ s.md\nprint\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  2  two\n  3  three\n  2  two\n  3  three\n  3  three\n  1  one\n  2  two\n  3  three\n  1  line 1\n", output);
        // (a path with a blank, in quotes; $file by its name)
        File.WriteAllText(In("work", "my notes.md"), "a\nb\n");
        Assert.EndsWith("  2  b\n", Run("print \"my notes.md\" 2\n").Output);
        Assert.EndsWith("  2  line 2\n", Run(Thirty + "print $file 2\n").Output);
        // Told: a file that is not there, a directory, @ with a file, a file alone, lines not there
        Assert.Contains(Lang.F("Not found: {0}", In("work", "x.md")), Run("print x.md 2\n").Errors);
        Assert.Contains(Lang.F("{0} is a directory: {1} works on a file", In("work", "Draft"), "print"), Run("print Draft 2\n").Errors);
        Assert.Contains(Lang.T("print shows lines of a file: p, p 12, p 4-6, p @, p top, p all, p /storm, p notes.md 4-6"),
            Run("print s.md @\n").Errors);
        Assert.Contains(Lang.T("print shows lines of a file: p, p 12, p 4-6, p @, p top, p all, p /storm, p notes.md 4-6"),
            Run(Thirty + "print @ top\n").Errors);
        foreach (var alone in new[] { "s.md", "%" })
        {
            Assert.Contains(Lang.F("Give the lines after the file: print {0} 4-6, print {0} top", alone), Run(Thirty + "print " + alone + "\n").Errors);
        }

        // (a name with blanks, in quotes, as it can be typed again; a directory alone)
        Assert.Contains(Lang.F("Give the lines after the file: print {0} 4-6, print {0} top", "\"my notes.md\""),
            Run(Thirty + "print \"my notes.md\"\n").Errors);
        Assert.Contains(Lang.F("{0} is a directory: {1} works on a file", In("work", "Draft"), "print"), Run(Thirty + "print Draft\n").Errors);
        // A path from the root that is not there, or a directory: told, not searched for in $file
        Assert.Contains(Lang.F("Not found: {0}", Path.GetFullPath("/nowhere/x.md", In("work"))), Run(Thirty + "print /nowhere/x.md 4-6\n").Errors);
        Assert.Contains(Lang.F("{0} is a directory: {1} works on a file", In("work", "Draft"), "print"),
            Run(Thirty + "print " + In("work", "Draft").Replace('\\', '/') + " 2\n").Errors);
        // ($file is put in before print reads it: the path)
        Assert.Contains(Lang.F("Give the lines after the file: print {0} 4-6, print {0} top", In("work", "t.md")), Run(Thirty + "print $file\n").Errors);

        Assert.Contains(Lang.F("{0} has {1} lines", "s.md", 3), Run("print s.md 5\n").Errors);
        // A path from the root, as typed on Linux and macOS ("/home/anna/notes.md"): the file, when it is there
        Assert.EndsWith("  2  two\n", Run("print " + In("work", "s.md").Replace('\\', '/') + " 2\n").Output);
        Assert.EndsWith("  3  three\n", Run("print " + In("work", "s.md").Replace('\\', '/') + " /thr\n").Output);
        // A note in a register, "p: call Anna", is not run
        var (printed, noted, _, _) = Run(Thirty + "reg n = p: call Anna\n$n\n");
        Assert.DoesNotContain(Lang.T("print shows lines of a file: p, p 12, p 4-6, p @, p top, p all, p /storm, p notes.md 4-6"), noted);
        Assert.DoesNotContain("  line 15\n", printed);
    }

    [Fact]
    public void P_IsTold_WithoutAFileOrALine_AndLinesNotThere()
    {
        File.WriteAllText(In("work", "t.md"), "one\ntwo\n");
        Assert.Contains(Lang.T("No file yet: open, peek, insert, new ... give $file"), Run("p\n").Errors);
        Assert.Contains(Lang.F("{0} has no line yet: line 3 sets one", "t.md"), Run("file t.md\np\n").Errors);
        Assert.Contains(Lang.F("{0} has {1} lines", "t.md", 2), Run("words t.md 1\np 3\n").Errors);
        Assert.Contains(Lang.F("Not lines: {0} (p 12, p 4-6, p 4,7, p @, p top, p all)", "x"), Run("words t.md 1\np x\n").Errors);
        Assert.Contains(Lang.T("print shows lines of a file: p, p 12, p 4-6, p @, p top, p all, p /storm, p notes.md 4-6"),
            Run("words t.md 1\np 2 x\n").Errors);
        // (an empty file: no line)
        Assert.Contains(Lang.F("{0} has no line yet: line 3 sets one", "e.md"), Run("new e.md\np\n").Errors);
        // The buffer, as it is named
        var (output, _, _, _) = Run("buffer new\ninsert $buffer bottom typed\np\ndrop\n", yes: true);
        Assert.Contains("  1  typed\n", output);
    }

    [Fact]
    public void P_InTheWindow_HasTheColorsOfTheFile()
    {
        File.WriteAllText(In("work", "t.md"), "# Title\n\nText\n");
        var (shown, _, _) = InWindow("words t.md 1\np\n", (80, 24));
        var line = shown.Last(row => row.Text.EndsWith("# Title", StringComparison.Ordinal));
        Assert.NotNull(line.Styles);
        Assert.Contains(line.Styles!, style => style != SyntaxStyle.None);
    }

    [Fact]
    public async Task CursorBar_IsTheShapeOfInsertMode_AndNormalModeHasABlock()
    {
        FileIo.SaveSettings();
        var editMode = Shell.EditMode;
        try
        {
            Shell.EditMode = Shell.VimEditMode;
            await InTheWindow(80, 16, async (canvas, _, _) =>
            {
                foreach (var (bar, shape) in new[] { ("thick", AsciiCanvas.CursorShape.ThickBar), ("underline", AsciiCanvas.CursorShape.Underline), ("thin", AsciiCanvas.CursorShape.Bar) })
                {
                    TypeLine(canvas, "set cursorbar " + bar);
                    Assert.True(await Until(() => canvas.CursorShape == shape), bar + ": " + canvas.CursorShape);
                    canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Escape));
                    Assert.True(await Until(() => canvas.CursorShape == AsciiCanvas.CursorShape.Block), bar + " Normal: " + canvas.CursorShape);
                    canvas.Input.Post(new AsciiCanvas.TextEvent("i"));
                    Assert.True(await Until(() => canvas.CursorShape == shape), bar + " back: " + canvas.CursorShape);
                }
            });
        }
        finally
        {
            Shell.EditMode = editMode;
            Run("set cursorbar thin\n");
        }

        // A value it cannot have is refused, and the values are offered after set cursorbar
        var (_, errors, _, _) = Run("set cursorbar wide\n");
        Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "cursorbar", "wide", "thin"), errors);
        Assert.Equal(["thin", "thick", "underline"], ShellCompletion.SettingValues("cursorbar"));
        Assert.Equal("thin", CursorColors.ParseBar("nonsense"));
        Assert.Equal("thick", CursorColors.ParseBar(" Thick "));
    }

    // A file that cannot be written (read: nor read) for a while, on each system: on Windows a lock; on Linux and macOS
    // its mode, as a lock there does not stop a file from being replaced. Disposed: as it was
    private static IDisposable Blocked(string path, bool read = false)
    {
        if (OperatingSystem.IsWindows()) return new FileStream(path, FileMode.Open, FileAccess.Read, read ? FileShare.None : FileShare.Read);
        var mode = File.GetUnixFileMode(path);
        File.SetUnixFileMode(path, read ? UnixFileMode.None : UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        // (the analyzer does not follow the test of the system into the lambda)
        return new Unblocked(() =>
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, mode);
        });
    }

    private sealed class Unblocked(Action back) : IDisposable
    {
        public void Dispose() => back();
    }

    [Fact]
    public void Write_Undone_StaysInRedo_WhenItsTextIsInNoFile_AfterOtherChanges()
    {
        // The buffer replaced after the write: undo takes the text off the disk, and a change of another file does not take
        // it out of redo
        File.WriteAllText(In("work", "n.md"), "n1\n");
        var output = Between(true, "buffer n.md", "insert $buffer bottom XTEXT", "write", "buffer plot.md", "undo",
            () => Assert.Equal("n1\n", Text("n.md")), "insert plot.md bottom z", "changes", "redo");
        Assert.Contains(Lang.F("Redone: {0}", "write n.md"), output);
        Assert.Equal("n1\nXTEXT\n", Text("n.md"));
        Run("drop\n", yes: true);
        // (also when the file was changed meanwhile: redone over it, and undo puts that back)
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Between(true, "buffer n.md", "insert $buffer bottom XTEXT", "write", "buffer plot.md", "undo", "insert n.md bottom later",
            "redo", () => Assert.Equal("n1\nXTEXT\n", Text("n.md")), "undo");
        Assert.Equal("n1\nlater\n", Text("n.md"));
        Run("drop\n", yes: true);
        // A write whose text is still in the buffer (read from the file after the write) goes from redo, as any change undone
        File.WriteAllText(In("work", "n.md"), "n1\n");
        output = Between(true, "buffer n.md", "insert $buffer bottom XTEXT", "write", "buffer n.md", "undo", "insert plot.md bottom z", "redo");
        Assert.Contains(Lang.T("Nothing to redo"), output);
        Assert.Contains("XTEXT", BufferText);
    }

    [Fact]
    public void Undo_GoesOn_PastAFolderMadeAgain_AndTellsIt()
    {
        Directory.CreateDirectory(In("work", "Draft"));
        File.WriteAllText(In("work", "Draft", "a.md"), "a\n");
        var output = Between(true, "insert plot.md bottom P", "insert Draft/a.md bottom one", "rename Draft Old",
            () => File.AppendAllText(In("work", "Old", "a.md"), "ext\n"), "rename Old Draft", "undo 9");
        Assert.Contains(Lang.F("(1 older change of a file in {0} cannot be undone now: the folder was made again)", "Draft"), output);
        Assert.Contains(Lang.F("Undone: {0}", "insert plot.md bottom P"), output);
        Assert.DoesNotContain("is not undone", output);
    }

    [Fact]
    public void Clip_OfARegister_WithTooFewOrTooManyWords_TellsHow()
    {
        const string two = "reg notes = a\nreg notes += b\nreg n = 2\n";
        var told = Lang.F("Give the lines of the register: clip lines ${0} 2-4, clip text ${0} (all of it)", "notes");
        foreach (var command in new[] { "clip lines $notes", "clip text $notes extra", "clip lines $notes 2 x y" })
        {
            Assert.Contains(told, Run(two + command + "\n").Errors);
        }

        // (a register after the register: put in)
        ShellRegisters.Clip = null;
        Run(two + "clip lines $notes $n\n");
        Assert.Equal("b", ShellRegisters.Clip);
    }

    [Fact]
    public void CopyOrMove_Rows_NamesTheFileInTheWay()
    {
        Directory.CreateDirectory(In("work", "m", "drafts"));
        File.WriteAllText(In("work", "m", "a.md"), "a");
        File.WriteAllText(In("work", "m", "drafts", "a.md"), "x");
        var (_, errors, _, _) = Run("cd m\nls\ncopy 2,2 drafts\nls\ncopy 2 drafts\n");
        Assert.Contains(Lang.F("{0}: {1}", DialogText.ErrorFileAlreadyExist, In("work", "m", "drafts", "a.md")), errors);
        Assert.DoesNotContain(Lang.F("{0}: {1}", DialogText.ErrorFileAlreadyExist, In("work", "m", "a.md")), errors);
        Assert.Equal(2, errors.Split('\n').Count(line => line.Contains(In("work", "m", "drafts", "a.md"))));
    }

    [Fact]
    public void Started_InAFolderNotThere_OrWithALineAlone_IsTold_AndAFileTwiceIsOnce()
    {
        var (_, errors, session) = Started([In("work", "nodir", "x.md")], "pwd\n");
        Assert.Contains(Lang.F("Not found: {0}", In("work", "nodir", "x.md")), errors);
        (_, errors, _) = Started(["+5"], "pwd\n");
        Assert.Contains(Lang.F("+{0} was given without a file: Beeline notes.md +{0}", 5), errors);
        File.WriteAllText(In("work", "a.md"), "a\n");
        Assert.Single(StartFiles.Parse(["a.md", In("work", "a.md")], In("work")).Files);
        Assert.NotNull(session);
    }

    [Fact]
    public void Set_ListsLinesThatAreNoSettings_UnderTheirOwnHeading_AndShortPromptIsAlwaysPrompt()
    {
        FileIo.SaveSettings();
        var path = Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName);
        File.AppendAllText(path, "foo=bar\nshortprompt=true\n");
        try
        {
            var output = Run("set\n").Output;
            Assert.Contains(Lang.T("Not used by Beeline") + "\n  foo ", output);
            Assert.True(output.IndexOf(Lang.T("Not used by Beeline"), StringComparison.Ordinal) > output.IndexOf(Lang.T("Kept by Beeline"), StringComparison.Ordinal));
            File.AppendAllText(path, "shortprompt=true\n");
            Assert.Contains("  prompt = full\n", Run("set shortprompt false\n").Output);
        }
        finally
        {
            Run("set prompt full\n");
        }
    }

    [Fact]
    public void Forget_LeavesNoWindowForPr_AndPromptModeWithoutCompletionHasNoMode()
    {
        File.WriteAllText(In("work", "t.md"), string.Concat(Enumerable.Range(1, 30).Select(i => "l" + i + "\n")));
        var (_, errors, _, _) = Run("open t.md +20\nforget\npr\n", yes: true);
        Assert.Contains(Lang.T("Nothing to go back to: open or peek a file first, then pr brings back that window"), errors);
        var (form, editMode, completion) = (Shell.PromptForm, Shell.EditMode, Shell.Completion);
        try
        {
            (Shell.PromptForm, Shell.EditMode, Shell.Completion) = (Shell.ModePromptForm, Shell.VimEditMode, false);
            Assert.Equal("> ", Run("exit\n").Session.Prompt());
        }
        finally
        {
            (Shell.PromptForm, Shell.EditMode, Shell.Completion) = (form, editMode, completion);
        }
    }

    [Fact]
    public void RecentPeeks_TheLastPeekOfAFileGone_IsNotGivenToAFileRenamedToItsName()
    {
        PeekFiles("a", "b");
        PeekMarks.SetLast(new PeekMarks.Window(In("work", "a.md"), 3, 2), []);
        File.Delete(In("work", "a.md"));
        PeekMarks.Follow(In("work", "b.md"), In("work", "a.md"));
        PeekMarks.Load();
        Assert.Null(PeekMarks.Last);
    }

    [Fact]
    public void Buffers_Put_OfABufferWithoutAnId_LeavesTheBufferOfAnotherBeeline()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Run("buffer n.md\n");
        var info = File.ReadAllText(Buffers.InfoPath(Buffers.Main));
        Assert.Contains("\nid=", info);
        Assert.Equal(DialogText.Success, Buffers.Put(TheBuffer with { Id = string.Empty }, In("work", "m.md"), "X"));
        Assert.Equal(info, File.ReadAllText(Buffers.InfoPath(Buffers.Main)));
    }

    [Theory]
    [InlineData("rename n.md old.md", "rename old.md n.md")]
    [InlineData("delete n.md", "new n.md")]
    [InlineData("delete n.md", "write n.md")]
    public void Write_Undone_WithTheOnlyCopyOfItsText_StaysInRedo_WhenItsFileIsMadeAgain(string away, string again)
    {
        // The buffer replaced after the write: the text is in redo alone, and a file made again with that name does not
        // take it away. Redo writes it over the file made again, and undo puts that file back
        File.WriteAllText(In("work", "n.md"), "n1\n");
        string? made = null;
        var output = Between(true, "buffer n.md", "insert $buffer bottom XTEXT", "write", "buffer plot.md", "undo", away, again, "drop",
            () => { made = Text("n.md"); }, "redo", () => Assert.Contains("XTEXT", Text("n.md")), "undo");
        Assert.DoesNotContain("XTEXT", made);
        Assert.Contains(Lang.F("Redone: {0}", "write n.md"), output);
        Assert.Equal(made, Text("n.md"));
    }

    [Fact]
    public void PeekRecall_AfterTheBufferWasDropped_HasNothingToGoBackTo()
    {
        var (_, errors, _, _) = Run("buffer new\ninsert $buffer bottom a\npeek $buffer\ndrop\npr\n", yes: true);
        Assert.Contains(Lang.T("Nothing to go back to: open or peek a file first, then pr brings back that window"), errors);
        Assert.DoesNotContain("$buffer.md", errors);
    }

    [Fact]
    public void Rows_FarPastTheLastList_AreToldAtOnce()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var (output, errors, _, _) = Run("ls\ncopy 1-2147483647 Draft\n");
        Assert.True(watch.ElapsedMilliseconds < 5000, watch.ElapsedMilliseconds + " ms");
        Assert.Contains("1-2147483647", errors);
        Assert.DoesNotContain(Lang.F("Not rows: {0} (as 2,4,7 or 2-5)", "1-2147483647"), errors);
        Assert.DoesNotContain("Copied", output);
    }

    [Fact]
    public void Set_ListsASettingWrittenInOtherLetterCase_Once()
    {
        FileIo.SaveSettings();
        var path = Path.Combine(_data, FileIo.SettingsFileName);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\nprompt=", "\nPrompt="));
        var (output, _, _, _) = Run("set\n");
        Assert.DoesNotContain(Lang.T("Not used by Beeline"), output);
    }

    [Fact]
    public void Move_OneRow_IsAskedAsOneRow()
    {
        Directory.CreateDirectory(In("work", "away"));
        var (_, errors, _, _) = Run("ls\nmove 1,1 away\n", yes: true);
        Assert.Contains(Lang.F("Move the row above to {0}?", In("work", "away")), errors);
    }

    [Fact]
    public void Write_Redone_IsTheNewestStep_SoAnOlderWriteIsLetGoFirst()
    {
        // A write undone and kept in redo, another write, and then the first one redone: with two steps kept, the change
        // after it lets go of the older write, not of the write redone, so undo takes back the write redone
        File.WriteAllText(In("work", "n.md"), "n1\n");
        var steps = Shell.UndoSteps;
        Shell.UndoSteps = 2;
        try
        {
            var output = Between(true, "buffer n.md", "insert $buffer bottom X", "write", "buffer plot.md", "undo", "buffer n.md",
                "insert $buffer bottom Y", "write", "redo", "insert $buffer bottom Z", "undo 2");
            Assert.DoesNotContain("is not undone", output);
            Assert.EndsWith(Lang.F("Undone: {0}", "write n.md"), output.TrimEnd());
        }
        finally
        {
            Shell.UndoSteps = steps;
        }
    }

    [Fact]
    public void RememberLast_WritesTheFileWithTheLine_AlsoWhenAnotherBeelineWroteItsOwnFile()
    {
        File.WriteAllText(In("work", "x.md"), string.Concat(Enumerable.Range(1, 20).Select(i => "x" + i + "\n")));
        File.WriteAllText(In("work", "y.md"), string.Concat(Enumerable.Range(1, 20).Select(i => "y" + i + "\n")));
        var (file, line) = (Shell.LastFile, Shell.LastLine);
        try
        {
            FileIo.SaveSettings();
            Shell.RememberLast(In("work"), In("work", "x.md"), 5);
            // (the other Beeline leaves with y.md at line 9)
            FileIo.WriteSettingValues([("lastfile", In("work", "y.md")), ("lastline", "9")]);
            Shell.RememberLast(In("work"), In("work", "x.md"), 7);
            var settings = FileIo.ParseSettings(SettingsFileText());
            Assert.Equal("x.md 7", Path.GetFileName(settings["lastfile"].Trim()) + " " + settings["lastline"].Trim());
        }
        finally
        {
            (Shell.LastFile, Shell.LastLine) = (file, line);
        }
    }

    [Fact]
    public void Buffers_AnInfoWithTheLineBreaksOfWindows_IsTheInfoOfThisBuffer()
    {
        File.WriteAllText(In("work", "n.md"), "n1\n");
        Run("buffer n.md\n");
        var info = Buffers.InfoPath(Buffers.Main);
        File.WriteAllText(info, File.ReadAllText(info).Replace("\n", "\r\n"));
        var (_, errors, _, _) = Run("insert $buffer bottom X\nwrite\ninsert $buffer bottom Y\nwrite\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("n1\nX\nY\n", Text("n.md"));
    }

    [Fact]
    public void Set_OnTheSettingsFileOfAnEarlierVersion_KeepsAValueChangedByHand()
    {
        var path = Path.Combine(_data, FileIo.SettingsFileName);
        File.WriteAllText(path, "; Last modified x\nlanguage=en\nshortprompt=false\npaging=true\npeeklines=20\n");
        FileIo.LoadSettings();
        Between(true, () => File.WriteAllText(path, File.ReadAllText(path).Replace("paging=true", "paging=false")), "set peeklines 30");
        var settings = FileIo.ParseSettings(SettingsFileText());
        Assert.Equal(("30", "false", "full"), (settings["peeklines"], settings["paging"], settings["prompt"]));
    }

    [Fact]
    public void Set_ShortPrompt_TakesTrueOrFalse_AndRefusesAnotherValue()
    {
        FileIo.SaveSettings();
        var (_, errors, _, _) = Run("set prompt full\nset shortprompt banana\n");
        Assert.Contains(Lang.F("{0} cannot be {1}: it stays {2}", "prompt", "banana", "full"), errors);
        Assert.Equal(Shell.FullPromptForm, Shell.PromptForm);
        Run("set shortprompt true\n");
        Assert.Equal(Shell.ShortPromptForm, Shell.PromptForm);
        Run("set shortprompt false\n");
        Assert.Equal(Shell.FullPromptForm, Shell.PromptForm);
    }

    [Fact]
    public void Shell_TheSplashScreen_IsBrokenBetweenWords_InANarrowWindow()
    {
        Shell.Logo = true;
        var lines = StartedAt((50, 24)).Split('\n');
        Assert.Contains("|___/___|", lines[3]);
        // (the commands in a column, and what they do beside them, broken between words under the column)
        Assert.Contains("set prompt mode  " + Lang.T("Change a setting"), lines.Skip(4).Take(5));
        Assert.All(lines.Skip(4).Take(5), line => Assert.True(line.Length < 50, line));
    }

    [Fact]
    public void Prompt_AControlCharInTheNameOfAFolder_IsShownAsAMark_NeverAsTheMode()
    {
        foreach (var form in new[] { Shell.ShortPromptForm, Shell.FullPromptForm })
        {
            var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work", "a\u0001b"), true);
            Shell.PromptForm = form;
            try
            {
                var shown = ShellLineReader.WithMode(session.Prompt(), VimMode.Normal);
                Assert.Contains("a?b", shown);
            }
            finally
            {
                Shell.PromptForm = Shell.DefaultPromptForm;
            }
        }
    }

    [Fact]
    public void TheCommandsOfAShortProgram_DoWhatTheLettersSay()
    {
        // (the verbose commands a program becomes, run as typed: % and @ are $file and the line you are at)
        string Ran(string program, string before = "", string after = "") =>
            Run(before + string.Join("\n", CommandLanguage.ReadProgram(program).Commands) + "\n" + after).Errors;
        File.WriteAllText(In("work", "s.md"), "one\ntwo\nthree\nfour\n");
        Assert.Equal(string.Empty, Ran("x2-3", "open s.md\n"));
        Assert.Equal("one\nfour\n", Text("s.md"));
        Assert.Equal(string.Empty, Ran("s four FOUR", "open s.md\n"));
        Assert.Equal("one\nFOUR\n", Text("s.md"));
        Assert.Equal(string.Empty, Ran("c2 Four", "open s.md\n"));
        Assert.Equal("one\nFour\n", Text("s.md"));
        Assert.Equal(string.Empty, Ran("a The ferry", "open s.md +1\n", ".\n"));
        Assert.Equal("one\nThe ferry\nFour\n", Text("s.md"));
        Assert.Equal(string.Empty, Ran("i1 Zero", "open s.md\n", ".\n"));
        Assert.Equal("Zero\none\nThe ferry\nFour\n", Text("s.md"));
        Assert.Equal(string.Empty, Ran("u"));
    }

    [Fact]
    public void Explain_ShowsTheCommandsOfAProgram_WithoutRunningThem()
    {
        File.WriteAllText(In("work", "s.md"), "one\ntwo\n");
        var (output, errors, _, _) = Run("ls\nexplain o1x1-2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0} runs:", "o1x1-2"), output);
        Assert.Contains("  open 1\n  clip lines % 1-2 cut\n", output);
        Assert.Equal("one\ntwo\n", Text("s.md"));
        // A command of its own is no program; a program that cannot be read tells where
        (output, _, _, _) = Run("explain cd 2\n");
        Assert.Contains(Lang.F("{0} is a command: it runs as it is typed", "cd"), output);
        (_, errors, _, _) = Run("exp o1y\nexplain\n");
        Assert.Contains(Lang.F("{0} is not a command letter (at {1})", 'y', 3), errors);
        Assert.Contains(Lang.T("Give a program: o10p1l20 opens row 10 and prints lines 1 to 20"), errors);
        // (the text of a program as typed: a $name in it is not put in first)
        Run("reg x storm\n");
        (output, _, _, _) = Run("explain f $x\n");
        Assert.Contains("  find $x\n", output);
        Assert.Equal(["exp", "explain program"], HelpCommands("exp"));
    }

    [Fact]
    public void AProgram_TypedAtThePrompt_RunsItsCommands_AndIsKeptAsTyped()
    {
        File.WriteAllText(In("work", "p.md"), "one\ntwo\nthree\nfour\n");
        // (o and the row of p.md in ls opens it, p1l2 prints lines 1 and 2)
        var row = Run("ls\n").Output.Split('\n').First(line => line.EndsWith("  p.md", StringComparison.Ordinal)).Trim().Split(' ')[0];
        var program = "o" + row + "p1l2";
        CommandHistory.Clear();
        var (output, errors, _, session) = Run("ls\n" + program + "\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "p.md"), session.WorkedFile);
        // (open shows the file, and print the two lines after it)
        Assert.Contains("  4  four\n  1  one\n  2  two\n", output);
        // (kept for Up and again as typed: the program, not its commands)
        // (the newest first)
        Assert.Equal([program, "ls"], CommandHistory.Of());
        // !! runs the program again (o and a row would take the row of the last list as it is then: p.md alone)
        (output, _, _, _) = Run("open p.md\np1p2\n!!\n", terminal: true);
        // (the window of open, and line 2 printed twice)
        Assert.Equal(3, output.Split('\n').Count(line => line.EndsWith("  2  two", StringComparison.Ordinal)));
        // Each step is a step of undo: u takes back one cut, U (a capital) does it again
        (_, errors, _, _) = Run("open p.md\nx1x1\nu\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("two\nthree\nfour\n", Text("p.md"));
        Run("open p.md\nx1\nu\nU\n");
        Assert.Equal("three\nfour\n", Text("p.md"));
        // h is history; help of a letter tells the command it runs
        Assert.Equal(Run("history\n").Output, Run("h\n").Output);
        Assert.Equal(["x", "clip lines ... cut"], HelpCommands("x"));
        Assert.Equal(["U", "redo [n]"], HelpCommands("U"));
    }

    [Fact]
    public void AProgram_StopsAtTheFirstCommandThatFails_AndAWordThatIsNoProgramIsTold()
    {
        File.WriteAllText(In("work", "p.md"), "one\ntwo\n");
        var (output, errors, _, _) = Run("ls\no99p1\n");
        Assert.Contains(Lang.F("The program stopped at {0}: {1} not run", "open 99", "print 1"), errors);
        Assert.DoesNotContain("   1  one", output);
        // A typo of a command is told as before; a word with more than letters also as a program
        (_, errors, _, _) = Run("pek p.md\n");
        Assert.Equal(Lang.F("Unknown command: {0} (help lists the commands)", "pek") + "\n", errors);
        (_, errors, _, _) = Run("o10y3\n");
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "o10y3"), errors);
        Assert.Contains(Lang.F("Read as a short program: {0}", Lang.F("{0} is not a command letter (at {1})", 'y', 4)), errors);
        // A capital alone is another letter: G is no command, and H is not h
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "G"), Run("G\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "H"), Run("H\n").Errors);
        // (a command in any letter case is still that command)
        Assert.Equal(string.Empty, Run("PWD\n").Errors);
    }

    [Fact]
    public void AProgram_InAScript_TakesTheLinesAfterIt_AsTheLinesItTypes()
    {
        File.WriteAllText(In("work", "p.md"), "one\n");
        File.WriteAllText(In("work", "s.txt"), "open p.md\na1 First\nsecond $1\n.\n");
        var (_, errors, _, _) = Run("run -y s.txt\n");
        Assert.Equal(string.Empty, errors);
        // (a1: the first line typed is line 1, as input +1)
        Assert.Equal("First\nsecond $1\none\n", Text("p.md"));
    }

    [Fact]
    public void TheShortFormsOfToday_RunTheirVerboseCommands_AndExplainShowsThem()
    {
        File.WriteAllText(In("work", "long.md"), string.Concat(Enumerable.Range(1, 60).Select(n => "line " + n + "\n")));
        // + 3 is peek + 3; / and ? are peek / and peek ?
        Assert.Equal(Windows(Run("peek long.md +10 5\n+ 3\n").Output), Windows(Run("peek long.md +10 5\npeek + 3\n").Output));
        Assert.Equal(Run("peek long.md /line 2\n/\n?\n").Output, Run("peek long.md /line 2\npeek /\npeek ?\n").Output);
        // explain: the verbose commands of the short forms, of a line command, of a command typed before, and joined
        var (output, errors, _, _) = Run("explain hist -n\nexplain +12 text\nexplain !!\nexplain a%+6\nexplain i notes.md\nexplain + 20\n");
        Assert.Equal(string.Empty, errors);
        foreach (var command in new[] { "history -n", "insert $file +12 text", "again 1", "input % +6", "input before notes.md", "peek + 20" })
        {
            Assert.Contains("  " + command + "\n", output);
        }

        // (as typed, they are refused as before)
        Assert.Contains(Lang.F("{0} takes a number of steps, or nothing: {0} 20", "+"), Run("+ x\n").Errors);
        Assert.Contains(Lang.T(". takes nothing after it: . alone shows the last peek again"), Run(". x\n").Errors);
        Assert.Contains(Lang.F("{0} takes nothing after it: peek notes.md /storm, then {0}", "?"), Run("? x\n").Errors);
        // (i -e is refused by input, also with no file yet, as before i was input before)
        Assert.Contains(Lang.F("{0} -e is not taken: input -e edits a line, then goes on after it", "input before"), Run("i -e\n").Errors);
    }

    [Fact]
    public void ASearchTypedShort_IsASearch_AlsoOfATextThatIsAPath()
    {
        File.WriteAllText(In("work", "s.md"), "one\nthis and/or that\nthe Users\n");
        // ("/and/or" has a "/" in it, and "/Users" can be a folder at the root: peek / text searches them all the same)
        var (output, errors, _, _) = Run("peek s.md 1\n/and/or\npeek s.md 1\n/Users\nexplain /and/or\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("> 2  this and/or that", output);
        Assert.Contains("> 3  the Users", output);
        Assert.Contains("  peek / and/or\n", output);
        Assert.Contains("> 2  this and/or that", Run("peek s.md 1\npeek / and/or\n").Output);
    }

    [Fact]
    public void AShortFormRefused_SkipsTheLinesOfTextAfterIt()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var errors = Run("file n.md 1\na before\nnew evil.md\n.\n").Errors;
        Assert.Contains(Lang.T("The lines of text after it are skipped, up to the line with only ."), errors);
        Assert.False(File.Exists(In("work", "evil.md")));
    }

    [Fact]
    public void ACapital_IsToldAsTyped_InHelpAndAsACommand()
    {
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "G"), Run("help G\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "A2"), Run("A2\n").Errors);
        // (a capital that is a letter, and a command in any letter case, as before)
        Assert.Equal(string.Empty, Run("help U\nhelp HIST\n").Errors);
    }

    [Fact]
    public void AProgram_StopsAtANo_AndARegisterCanHoldOne()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\nthree\n");
        File.WriteAllText(In("work", "b.md"), "uno\n");
        // (the buffer has changes, and the question before another file is read into it is answered Cancel: the program
        // stops, and get is not run)
        var row = Run("ls\n").Output.Split('\n').Select(line => line.Trim().Split("  ")).First(words => words[^1] == "b.md")[0];
        var stopped = Run("buffer a.md\n+1 changed\nls\ne" + row + "g1\nC\n", terminal: true);
        Assert.Contains(Lang.T("The buffer is as it was"), stopped.Output);
        Assert.Contains(Lang.F("The program stopped at {0}: {1} not run", "buffer " + row, "get +1"), stopped.Output);
        // A register that holds a program runs it
        var (output, errors, _, _) = Run("open a.md\nreg op = p1p3\n$op\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("three", output);
        // (a register with a note of words is not run)
        Assert.Contains(Lang.F("{0} does not start with a command: put it in one (open {0})", "$note"), Run("reg note = do it\n$note\n").Errors);
    }

    [Fact]
    public void RunR_RunsTheScriptSoManyTimes_AndStopsAtACommandThatFails_OrANo()
    {
        File.WriteAllText(In("work", "r.md"), string.Empty);
        var (_, errors, _, _) = Run("reg t = insert r.md bottom line\nrun -r 3 $t\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("line\nline\nline\n", Text("r.md").ReplaceLineEndings("\n"));
        // With words for $1, and the options in any order
        Run("reg w = insert r.md bottom $1\nrun -r 2 -y $w word\n");
        Assert.EndsWith("line\nword\nword\n", Text("r.md").ReplaceLineEndings("\n"));
        // A command that fails stops all the rounds, told with the round
        errors = Run("reg bad = peek nothere.md\nrun -r 3 $bad\n").Errors;
        Assert.Contains(Lang.F("run stopped at line {0} of {1}, round {2} of {3}: {4}", 1, "$bad", 1, 3, "peek nothere.md"), errors);
        // A question answered no stops the rounds after it
        // (delete always asks first: the file stays, and it is not asked about again)
        var asked = Run("reg q = delete r.md\nrun -r 2 $q\nno\n", terminal: true);
        Assert.Contains(Lang.F("run stopped after round {0} of {1}: a question was answered no", 1, 2), asked.Errors);
        Assert.True(File.Exists(In("work", "r.md")));
        // How many: 1 to 1000
        foreach (var wrong in new[] { "run -r 0 $t", "run -r $t", "run -r 1001 $t", "run -r x $t" })
        {
            Assert.Contains(Lang.F("-r takes the number of times to run it, 1 to {0}: run -r 3 $tidy", 1000), Run("reg t = echo x\n" + wrong + "\n").Errors);
        }
    }

    [Fact]
    public void Macro_KeepsACommandForAKey_AndTheNumberAloneRunsIt()
    {
        File.WriteAllText(In("work", "m.md"), "one\ntwo\nthree\n");
        // Kept as typed: a $name is put in when the macro runs
        var (output, errors, _, _) = Run("macro 1 = peek m.md 2\nmacro 2=insert $file bottom four\nmacro\n1\n2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("Macro {0} = {1}", 1, "peek m.md 2"), output);
        Assert.Matches(@"\n  1   peek m\.md 2\n  2   insert \$file bottom four\n  3   -\n", output);
        Assert.Contains("\npeek m.md 2\n", output);
        Assert.Contains("  1  one\n  2  two\n", output);
        Assert.Equal("one\ntwo\nthree\nfour\n", Text("m.md"));
        // In the file, a key and the command on each line, and read again at the next start
        Assert.Equal("1\tpeek m.md 2\n2\tinsert $file bottom four\n", File.ReadAllText(Macros.FilePath));
        Macros.Clear();
        Assert.Contains("  1  one\n", Run("1\n").Output);
        // undo takes back the change of a macro, as of a command typed
        Run("2\nundo\n");
        Assert.Equal("one\ntwo\nthree\nfour\n", Text("m.md"));
        // explain and help tell it
        Assert.Contains("  macro 1\n    peek m.md 2\n", Run("explain 1\n").Output);
        Assert.Equal("1 ... 64", HelpCommands("3")[0]);
        Assert.Contains("macro n = command", HelpCommands("3"));
        Assert.Contains("  1  peek m.md 2", Run("status\n").Output);
        // Taken off; a key without a command, and the ways it is refused
        Assert.Contains(Lang.F("Macro {0} taken off", 2), Run("macro -d 2\n").Output);
        Assert.Null(Macros.Get(2));
        Assert.Contains(Lang.F("Macro {0} holds no command: macro {0} = peek notes.md", 2), Run("2\n").Errors);
        Assert.Contains(Lang.F("{0} takes nothing after it: {0} alone runs macro {0}", "1"), Run("1 x\n").Errors);
        Assert.Contains(Lang.T("Give = before the command: macro 3 = peek notes.md"), Run("macro 3 pwd\n").Errors);
        Assert.Contains(Lang.T("Give a command after =: macro 3 = peek notes.md"), Run("macro 3 =\n").Errors);
        foreach (var wrong in new[] { "macro 0 = pwd", "macro 65 = pwd", "macro 07 = pwd", "macro 100 = pwd", "macro -d", "macro -d x" })
        {
            Assert.Contains(Lang.F("Give a key from 1 to {0}: macro 3 = peek notes.md, macro 3, macro -d 3", 64), Run(wrong + "\n").Errors);
        }

        // A macro in a macro is refused, so none runs itself; 0, 65 and 07 are no macros
        Assert.Contains(Lang.T("A macro cannot run a macro: it could run itself"), Run("macro 5 = 5\n5\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "0"), Run("0\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "65"), Run("65\n").Errors);
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "07"), Run("07\n").Errors);
        // No macros: told
        Run("macro -d 1\nmacro -d 5\n");
        Assert.Contains(Lang.T("No macros yet: macro 1 = pb intro keeps a command for the key 1"), Run("macro\n").Output);
    }

    [Fact]
    public void Macro_KeysGoTo64_TheListHasAllOfThem_AndFilterFindsATextInTheCommands()
    {
        File.WriteAllText(In("work", "m.md"), "one\n");

        // Two digits: kept, run by the number alone, and in the file
        var (output, errors, _, _) = Run("macro 12 = run Do-Work.txt\nmacro 64 = peek m.md\nmacro 3 = pb intro\n64\nmacro\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  one\n", output);
        Assert.Equal("3\tpb intro\n12\trun Do-Work.txt\n64\tpeek m.md\n", File.ReadAllText(Macros.FilePath));
        // (macro lists every key, with "-" for one without a command: 64 rows, the commands lined up)
        var list = output[output.IndexOf("  1   -", StringComparison.Ordinal)..].Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(64, list.Length);
        Assert.Equal("  12  run Do-Work.txt", list[11]);
        Assert.Equal("  64  peek m.md", list[63]);
        // (read again from the file, also a key of two digits written with blanks by an editor)
        File.WriteAllText(Macros.FilePath, "12   run Do-Work.txt\n33\tpwd\n");
        Assert.Contains(In("work"), Run("33\n").Output);
        Assert.Contains("  12  run Do-Work.txt", Run("macro\n").Output);
        // (a number with a letter after it is no key: the line is kept, but no macro)
        Macros.Parse("4x\tpwd\n12x ls\n");
        Assert.Null(Macros.Get(4));
        Assert.Null(Macros.Get(12));
        Assert.Equal("4x\tpwd\n12x ls\n", Macros.Serialize());
        // (set again, the line of the file edited by hand goes, not another key that starts with the same digit)
        File.WriteAllText(Macros.FilePath, "1\tpwd\n12\tls\n12\tsecond\n");
        Run("macro 12 = echo x\n");
        Assert.Equal("1\tpwd\n12\techo x\n", File.ReadAllText(Macros.FilePath));

        // filter: the macros with the text in the command, also as a pattern; told when there is none
        File.WriteAllText(Macros.FilePath, "3\tpb intro\n12\trun Do-Work.txt\n40\trun backup.txt\n");
        Assert.Equal("  12  run Do-Work.txt\n", Run("macro filter do-work\n").Output);
        Assert.Equal("  12  run Do-Work.txt\n  40  run backup.txt\n", Run("macro filter run *.txt\n").Output);
        Assert.Equal(Lang.F("No macros with {0} in them", "storm") + "\n", Run("macro filter storm\n").Output);
        Assert.Contains(Lang.T("Give a text: macro filter notes (or notes*)"), Run("macro filter\n").Errors);
        // (Tab: filter, and -d)
        Assert.Equal("macro filter", Tab(Completion(), "macro f"));
        Assert.Equal("macro -d", Tab(Completion(), "macro -"));
    }

    [Fact]
    public void Macro_TheListOf64_ComesInPages()
    {
        File.WriteAllText(Macros.FilePath, "1\tpwd\n");

        // (a window of 10 rows: the list stops at the pause, and q ends it)
        var (output, read) = Paged("macro\n", (80, 10), ConsoleKey.Q);

        Assert.Equal(1, read);
        Assert.Contains("  1   pwd", output);
        Assert.Single(output.Split(Lang.T("-- More: Enter or Space next page, q stop --")).Skip(1));
        Assert.DoesNotContain("  64  -", output);
    }

    [Fact]
    public void Review_TextAfterASign_IsRefused_AndANoteIsNeverRunAsAProgram()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // The text goes with the last step: a sign takes none
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", ".", "extra"), CommandLanguage.ReadProgram("p4. extra").Problem);
        Assert.Equal(Lang.F("{0} takes no text after it: {1}", "^", "notes.md"), CommandLanguage.ReadProgram("^ notes.md").Problem);
        // (so a note in a register, "i.e. the plan", is not run when its name is typed)
        var (_, errors, _, _) = Run("file n.md 1\nreg n = i.e. the plan\n$n\n");
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "n"), errors);
        Assert.Equal("one\ntwo\n", Text("n.md"));
    }

    [Fact]
    public void Review_ExplainTellsWhatRunningTells_ForASlipAndACapital_AndGSlashIsGet()
    {
        // A command on a line refused as typed: told by explain as by running it
        Assert.Contains(Lang.F("Not lines: {0} (as +12 or +4-6)", "+0"), Run("explain +0\n").Errors);
        // A capital is another letter, also with a line after it
        Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", "A+6"), Run("A+6\n").Errors);
        Assert.Equal("A+6", JoinedCommand.Spaced("A+6"));
        // A text right after g is the text to look for, as get /storm
        Assert.Equal("g /storm", JoinedCommand.Spaced("g/storm"));
        Assert.Contains("  get /storm\n", Run("explain g/storm\n").Output);
    }

    [Fact]
    public void Review_MacrosEditedByHand_KeepBlanksAsTheTab_AndLinesThatAreNoMacro()
    {
        File.WriteAllText(Macros.FilePath, "3    peek notes.md +40\r\n# my keys\r\n3\tpwd\r\nx\ty\r\n");
        Assert.Contains("  3   peek notes.md +40", Run("macro\n").Output);
        // (written again: the macro with a tab, and the other lines as they were)
        Run("macro 5 = ls\n");
        Assert.Equal("3\tpeek notes.md +40\n5\tls\n# my keys\n3\tpwd\nx\ty\n", File.ReadAllText(Macros.FilePath));
    }

    [Fact]
    public void Review_RunR_InARunR_IsRefused_AndTheNumberIsTheWordTyped()
    {
        File.WriteAllText(In("work", "r.md"), string.Empty);
        var errors = Run("reg inner = insert r.md bottom x\nreg outer = run -r 2 $inner\nrun -r 3 $outer\n").Errors;
        Assert.Contains(Lang.T("run -r is refused in a run -r: the rounds would multiply"), errors);
        Assert.Equal(string.Empty, Text("r.md"));
        // (a register that is empty is no number: the script is not taken for it)
        Assert.Contains(Lang.F("-r takes the number of times to run it, 1 to {0}: run -r 3 $tidy", 1000),
            Run("reg n =\nreg t = echo x\nrun -r $n $t\n").Errors);
        var (twice, none, _, _) = Run("reg n = 2\nreg t = echo x\nrun -r $n $t\n");
        Assert.Equal(string.Empty, none);
        Assert.Equal(2, twice.Split('\n').Count(line => line == "x"));
    }

    [Fact]
    public void Review_AMacroInAScript_LeavesTheLinesOfTheScriptToTheScript()
    {
        File.WriteAllText(In("work", "s.md"), "one\n");
        File.WriteAllText(In("work", "s.txt"), "3\necho after\n");
        // (input in the macro does not take "echo after" as a line of text: the script runs it)
        var (output, _, _, _) = Run("macro 3 = input s.md bottom\nrun s.txt\n");
        Assert.Contains("\nafter\n", output);
        Assert.DoesNotContain("echo after", Text("s.md"));
    }

    [Fact]
    public void Review_SWithOneWord_LinesNotWhole_AndAgainOrExitInAMacro_AreTold()
    {
        File.WriteAllText(In("work", "pct.md"), "50% off\n");
        // s takes the old text and the new: one word alone changes nothing
        var (_, errors, _, _) = Run("open pct.md\ns a\n");
        Assert.Contains(Lang.F("{0} takes the old text and the new one: s teh the", 's'), errors);
        Assert.Equal("50% off\n", Text("pct.md"));
        // Lines not typed whole are not a step of peek after them; a row and a step are
        Assert.Equal(Lang.F("{0} needs a number after it here: {1} (at {2})", '-', "p4-6", 3), CommandLanguage.ReadProgram("p1-").Problem);
        Assert.Equal(Lang.F("{0} needs a number after it here: {1} (at {2})", '+', "a12", 4), CommandLanguage.ReadProgram("a12+").Problem);
        Assert.Equal(["peek 3", "peek +"], CommandLanguage.ReadProgram("v3+").Commands);
        // again in a macro would run the macro: refused; exit in a macro is told
        errors = Run("open pct.md\nmacro 1 = !!\n1\n", terminal: true).Errors;
        Assert.Contains(Lang.T("again, !n and !! are refused in a macro: they would run the macro itself"), errors);
        Assert.Contains(Lang.T("exit in a macro does not leave Beeline: type exit"), Run("macro 2 = exit\n2\npwd\n").Errors);
    }

    [Fact]
    public void AWordOfLettersAlone_IsNoProgram_SoDirAndHeadEditNothing()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (dir would be ls, input before and recent: what was typed next would go into $file)
        foreach (var word in new[] { "dir", "head", "grep", "gg", "uu", "where" })
        {
            Assert.Equal(Lang.F("{0} is not run as a program: a program has a number or a sign in it (o10p1l20, v3_)", word),
                CommandLanguage.ReadProgram(word).Problem);
            var (_, errors, _, _) = Run("file n.md 1\n" + word + "\nnew evil.md\n.\n");
            Assert.Contains(Lang.F("Unknown command: {0} (help lists the commands)", word), errors);
            Assert.Equal("one\ntwo\n", Text("n.md"));
        }

        // A letter alone, and a program with a number or a sign, as before
        Assert.Equal(["ls"], CommandLanguage.ReadProgram("d").Commands);
        Assert.Equal(["peek 3", "peek bottom"], CommandLanguage.ReadProgram("v3_").Commands);
        Assert.Equal(["cd 2", "ls"], CommandLanguage.ReadProgram("d2d").Commands);
    }

    [Fact]
    public void Tab_CompletesAShortForm_AsTheVerboseCommandItRuns()
    {
        // (i is input before, h history, r recent: completed as those; a capital is no command)
        Assert.Equal("input before", Tab(Completion(), "input bef"));
        Assert.Equal("input before plot.md", Tab(Completion(), "input before plo"));
        Assert.Equal("i plot.md", Tab(Completion(), "i plo"));
        Assert.Equal("i plot.md top", Tab(Completion(), "i plot.md to"));
        Assert.Equal("h filter", Tab(Completion(), "h fil"));
        Assert.Equal("r -p", Tab(Completion(), "r -p"));
        Assert.Equal("C plo", Tab(Completion(), "C plo"));
        Assert.Equal("c plot.md", Tab(Completion(), "c plo"));
        // (clip lines: no cut where the number of lines goes)
        Assert.Equal("clip lines plot.md +100 cut", Tab(Completion(), "clip lines plot.md +100 c"));
        Assert.Equal("clip lines plot.md 4-6 cut", Tab(Completion(), "clip lines plot.md 4-6 c"));
        // (run -r with a register for the number, then the options left)
        Assert.Equal("run -r $n -y", Tab(Completion(), "run -r $n -"));
    }

    [Fact]
    public void Round2_AMacroInAScript_IsStillInTheScript_AndMacroDTakesASecondLineToo()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (get in a macro run by a script is refused, as get in the script is: it is not edited at the prompt)
        File.WriteAllText(In("work", "s.txt"), "3\n");
        Assert.Contains(Lang.T("get edits lines at the prompt only: in a script, use change"),
            Run("open n.md\nmacro 3 = get +1\nrun s.txt\n", terminal: true).Errors);
        // A second line of a key, edited by hand, goes with macro -d
        File.WriteAllText(Macros.FilePath, "3\tpeek a.md\n3\tpeek b.md\n");
        Run("macro -d 3\n");
        Assert.Contains(Lang.F("Macro {0} holds no command: macro {0} = peek notes.md", 3), Run("3\n").Errors);
    }

    [Fact]
    public void Round2_StepsAfterLines_AJoinedRegister_STabs_AndExitInAMacro()
    {
        // ++ and -- after lines are steps of peek; a single sign without a number is refused, with a line as the example
        Assert.Equal(["print 4", "peek --"], CommandLanguage.ReadProgram("p4--").Commands);
        Assert.Equal(Lang.F("{0} needs a number after it here: {1} (at {2})", '+', "a12", 4), CommandLanguage.ReadProgram("a12+").Problem);
        Assert.Equal(Lang.F("{0} with a number is a line: only o and v take one (o10+5) (at {1})", "+", 3), CommandLanguage.ReadProgram("p4+5").Problem);
        // (s with a tab between the texts, and only two texts)
        Assert.Equal(["replace % teh\tthe"], CommandLanguage.ReadProgram("s teh\tthe").Commands);
        Assert.Equal(Lang.F("{0} takes the old text and the new one: s teh the", 's'), CommandLanguage.ReadProgram("s a b c").Problem);
        // A register that holds a command typed without blanks runs as typed
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("open n.md +1\nreg q a%+3\n$q\nthree\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\ntwo\nthree\n", Text("n.md").ReplaceLineEndings("\n"));
        // exit in a macro is told, and nothing is asked
        File.WriteAllText(In("work", "b.md"), "x\n");
        var asked = Run("buffer b.md\n+1 changed\nmacro 2 = exit\n2\n", terminal: true);
        Assert.Contains(Lang.T("exit in a macro does not leave Beeline: type exit"), asked.Errors);
        // (asked once at most, when the session ends: not by the exit of the macro)
        Assert.True(asked.Output.Split(Lang.T("$buffer has changes not written: leave all the same?")).Length <= 2, asked.Output);
    }

    [Fact]
    public void Round2_ExplainRefusesLinesThatRunningRefuses_AndNamesAJoinedCommandSpaced()
    {
        foreach (var program in new[] { "p1-2-3", "x1-2-3", "p3-1", "x3-1" })
        {
            Assert.NotNull(CommandLanguage.ReadProgram(program).Problem);
        }

        Assert.Contains(Lang.F("{0} is a command: it runs as it is typed", "peek"), Run("explain peek%+3\n").Output);
    }

    [Fact]
    public void Round3_TabAfterInputBeforeAndALine_OffersNoPlace()
    {
        Assert.Equal("input before +12 to", Tab(Completion(), "input before +12 to"));
        Assert.Equal("i +12 to", Tab(Completion(), "i +12 to"));
        Assert.Equal("input before plot.md top", Tab(Completion(), "input before plot.md to"));
    }

    [Fact]
    public void Round3_RunR_OfAFile_StopsInALaterRound_AndTakes1000()
    {
        File.WriteAllText(In("work", "count.md"), "one\n");
        // (the second round fails: the file was renamed by the first)
        File.WriteAllText(In("work", "t.txt"), "rename count.md moved.md\n");
        var errors = Run("run -r 3 t.txt\n").Errors;
        Assert.Contains(Lang.F("run stopped at line {0} of {1}, round {2} of {3}: {4}", 1, In("work", "t.txt"), 2, 3, "rename count.md moved.md"), errors);
        // (1000 is taken, and the log names the script, never its commands)
        EventLog.Clear();
        Assert.Equal(string.Empty, Run("reg t = echo secret\nrun -r 1000 $t\n").Errors);
        Assert.DoesNotContain(EventLog.All, line => line.Contains("secret"));
    }

    [Fact]
    public void Round3_Macros_ANeverLoggedCommand_AndExplainOfAKeyWithNone()
    {
        EventLog.Clear();
        Run("macro 3 = peek secret-file.md\n");
        Assert.DoesNotContain(EventLog.All, line => line.Contains("secret"));
        // (explain of a key with no command: the macro, and nothing below it)
        Assert.EndsWith("  macro 4\n", Run("explain 4\n").Output);
    }

    [WindowsFact]
    public void Round3_MacrosThatCannotBeRead_AreNotWrittenOver_Windows()
    {
        File.WriteAllText(Macros.FilePath, "3\tpwd\n");
        string errors;
        using (new FileStream(Macros.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            errors = Run("macro 5 = ls\n").Errors;
        }

        Assert.Contains(Macros.FileName, errors);
        Assert.Equal("3\tpwd\n", File.ReadAllText(Macros.FilePath));
    }

    [Fact]
    public void Round3_ExitInAScriptOfAMacro_EndsTheRun_AndAgainOfAJoinedRegister_AndABefore()
    {
        // exit in a script that a macro runs ends the run, as in any run: not told as the exit of the macro
        File.WriteAllText(In("work", "x.txt"), "echo one\nexit\necho two\n");
        var (output, errors, _, _) = Run("macro 1 = run x.txt\n1\n");
        Assert.DoesNotContain(Lang.T("exit in a macro does not leave Beeline: type exit"), errors);
        Assert.Contains("\none\n", output);
        Assert.DoesNotContain("\ntwo\n", output);
        // again of a register that holds a command typed without blanks runs it as typed
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var again = Run("open n.md +1\nreg q a%+3\n$q\nthree\n.\n!!\nfour\n.\n", terminal: true);
        Assert.DoesNotContain(Lang.F("{0} is not a command letter (at {1})", '%', 2), again.Errors);
        Assert.Contains("four", Text("n.md"));
        // a is input, which takes no before: Tab does not offer it
        Assert.Equal("a b", Tab(Completion(), "a b"));
        Assert.Equal("input before", Tab(Completion(), "input bef"));
        Assert.Equal("input -e", Tab(Completion(), "input -"));
    }

    [Fact]
    public void Round3_ALetterWithABlank_TabAfterALetter_AndALetterInARegister()
    {
        // A letter with the number after a blank is the letter with the number
        Assert.Equal(["undo 2"], CommandLanguage.ReadProgram("u 2").Commands);
        Assert.Equal(["clip lines % 3-4 cut"], CommandLanguage.ReadProgram("x 3-4").Commands);
        Assert.Equal(["redo 1"], CommandLanguage.ReadProgram("U 1").Commands);
        // Tab after a letter of the short language completes as the command it runs
        Assert.Equal("o plot.md", Tab(Completion(), "o plo"));
        Assert.Equal("v plot.md", Tab(Completion(), "v plo"));
        // A register that holds a letter alone runs, with what is typed after the name; a letter with words is a note
        File.WriteAllText(In("work", "n.md"), "one two\nthree\n");
        var (_, errors, _, _) = Run("open n.md\nreg q = s\n$q two 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one 2\nthree\n", Text("n.md").ReplaceLineEndings("\n"));
        foreach (var note in new[] { "x 2", "u turn", "s ok then", "o well", "d day", "f yes", "b side" })
        {
            Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "q"), Run("open n.md\nreg q = " + note + "\n$q\n").Errors);
            Assert.Equal("one 2\nthree\n", Text("n.md").ReplaceLineEndings("\n"));
        }

        // (a number of the kind the letter takes: d 2024-05 is a folder)
        Assert.Equal(["cd 2024-05"], CommandLanguage.ReadProgram("d 2024-05").Commands);
        // Tab after x and s offers nothing: they take lines and texts of $file
        Assert.Equal("x 4-6 c", Tab(Completion(), "x 4-6 c"));
        Assert.Equal("s plo", Tab(Completion(), "s plo"));
    }

    [Fact]
    public void Round4_TheSplashScreen_NeverWaitsForAKey_InALowWindow()
    {
        Shell.Logo = true;
        Shell.Paging = true;
        try
        {
            // (a pause would read a key: there is none)
            var output = new StringWriter();
            var session = new ShellSession(new StringReader("exit\n"), output, new StringWriter(), In("work"), true)
            {
                WindowSize = () => (60, 6),
                ReadKey = () => throw new InvalidOperationException("A pause")
            };
            Shell.Run(session);
            Assert.DoesNotContain("-- More", output.ToString());
            Assert.Contains(Lang.T("Leave Beeline"), output.ToString());
        }
        finally
        {
            Shell.Logo = false;
        }
    }

    [Fact]
    public void Round4_TheLineTyped_InAWindowMadeNarrower_LeavesNothingOfTheLongerRow()
    {
        var width = 80;
        var queue = new Queue<ConsoleKeyInfo>(LineKeys("abc<CR>"));
        var output = new StringWriter();
        // (the window made narrower as c is typed)
        var reader = new ShellLineReader(() =>
        {
            var key = queue.Dequeue();
            if (key.KeyChar == 'c') width = 20;
            return key;
        }, output, () => width, (text, _) => text);
        Shell.EditMode = Shell.PlainEditMode;
        try
        {
            Assert.Equal("abc", reader.Read("~/a/very/long/path/of/a/folder> "));
        }
        finally
        {
            Shell.EditMode = Shell.DefaultEditMode;
        }

        // (the row with "abc" written over the longer one before it, with blanks up to the last column: 19 in all)
        var rows = output.ToString().Split('\r');
        var row = rows.First(part => part.TrimEnd().EndsWith("abc", StringComparison.Ordinal) && part.Length > part.TrimEnd().Length);
        Assert.Equal(19, TextMetrics.WidthOf(row));
    }

    [Fact]
    public void ARegisterHoldingAPathFromTheRoot_IsNoCommand_OnEverySystem()
    {
        // (/docs/plan.md, as /home/anna/p.md on Linux and macOS, is a path: not the search /text)
        var (output, errors, _, _) = Run("reg r = /docs/plan.md\n$r\n");
        Assert.Contains(Lang.F("${0} does not start with a command: put it in one (open ${0})", "r"), errors);
        Assert.DoesNotContain(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
        Assert.DoesNotContain("match", output);
    }

    [Fact]
    public void Log_WithAPlus_ShowsThatManyLines()
    {
        var (output, _, _, _) = Run("log +3\n");

        Assert.Equal(3, output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [UnixFact]
    public void ALinkToAFileNotThere_CanBeDeleted_AndALinkIntoTheDataDirectoryToo()
    {
        File.CreateSymbolicLink(In("work", "broken.md"), In("work", "gone.md"));
        File.CreateSymbolicLink(In("work", "to-settings"), Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName));
        FileIo.SaveSettings();

        var (_, errors, code, _) = Run("delete broken.md\ndelete to-settings\n", yes: true);

        // (the questions are written to the error output when no terminal answers them: nothing refused is the test)
        Assert.Equal(0, code);
        Assert.DoesNotContain(DialogText.FileUsedByBeeline, errors);
        Assert.False(File.Exists(In("work", "broken.md")) || new FileInfo(In("work", "broken.md")).LinkTarget is not null);
        Assert.False(File.Exists(In("work", "to-settings")) || new FileInfo(In("work", "to-settings")).LinkTarget is not null);
        Assert.True(File.Exists(Path.Combine(FileIo.GetDataDirectoryName(), FileIo.SettingsFileName)));
    }

    [UnixFact]
    public void ALinkToALinkedDataDirectory_IsProtected()
    {
        // (a link to a path that has a link in it: followed all the way, as the system follows it)
        var data = FileIo.GetDataDirectoryName();
        Directory.CreateSymbolicLink(In("work", "data-link"), data);
        Directory.CreateSymbolicLink(In("work", "data-link-2"), In("work", "data-link"));
        FileIo.SaveSettings();

        var (_, errors, _, _) = Run("change " + In("work", "data-link-2", FileIo.SettingsFileName) + " +1 x\n");

        Assert.Contains(DialogText.FileUsedByBeeline, errors);
    }

    [Fact]
    public void GetOut_Refused_LeavesOutAsItWas()
    {
        // (refused in a script, and for lines past the end: $out is still the lines of echo)
        var (output, _, _, _) = Run("echo keep\nget $out\necho $out\n");

        Assert.Contains("keep\nkeep\n", output);
        Assert.Equal("keep", ShellRegisters.Out);
    }

    [Fact]
    public void HelpOfAKey_FindsItsRow_InAnyLetterCase()
    {
        var (output, errors, _, _) = Run("help esc\nhelp Enter\n");

        Assert.Equal(string.Empty, errors);
        Assert.Contains("Esc", output);
        Assert.Contains("Enter", output);
    }

    [Fact]
    public void InputO_PutsInABlankLineAbove_TheLineTyped_ToTypeIn()
    {
        File.WriteAllText(In("work", "n.md"), "a\n");

        // (foo typed, then O: foo is put in, and bar typed in a blank line above it)
        AtLineEditor("input n.md bottom<CR>foo<Esc>Obar<CR>.<CR>exit<CR>");

        Assert.Equal("a\nbar\nfoo\n", Text("n.md"));
    }

    [Fact]
    public void LinesWithAList_AndTheFileLeftOut_AreOfFile()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\nc\nd\n");

        var (_, errors, _, _) = Run("peek n.md\nlines 1,3 upper\nlines 2,4-4 upper\n");

        Assert.Equal(string.Empty, errors);
        Assert.Equal("A\nB\nC\nD\n", Text("n.md"));
        Assert.Equal(0, Completion().FileLeftOutAt("lines", ["1,3"]));
    }

    [Fact]
    public void AutoPeek_AfterARun_ShowsTheWindowOnce_NotAfterEachCommand()
    {
        try
        {
            Shell.AutoPeek = true;
            File.WriteAllText(In("work", "a.md"), "one\ntwo\n");

            var (output, _, _, _) = Run("peek a.md\nreg t = change a.md +1 ONE\nreg t += change a.md +2 TWO\nrun $t\n");

            Assert.Single(output.Split('\n'), line => line == Lang.F("(peek again: {0})", "a.md"));
            Assert.Contains("ONE\n  2  TWO", output);
        }
        finally
        {
            Shell.AutoPeek = false;
        }
    }

    [Fact]
    public void PasteBinPath_TakesTheDriveOfTheDataDirectory_AndTheHomeOfTilde()
    {
        var data = Path.GetFullPath(FileIo.GetDataDirectoryName());

        Assert.Equal(Path.GetPathRoot(data), Path.GetPathRoot(SystemClipboard.FullPath("/clips/pb.txt")));
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "pb.txt"),
            SystemClipboard.FullPath("~/pb.txt"));
        Assert.Equal(Path.Combine(data, "pb.txt"), SystemClipboard.FullPath("pb.txt"));
    }

    [Fact]
    public void Get_IsRefusedInAScript_AndANumberAloneNeedsAPlus()
    {
        File.WriteAllText(In("work", "n.md"), "a\nb\n");

        var (_, errors, _, _) = Run("get n.md 1-2\ng 2\n");

        Assert.Contains("get edits lines at the prompt only", errors);
        Assert.Contains("A line is given with +: g +2", errors);
        Assert.Equal("a\nb\n", Text("n.md"));
    }

    // ---- 1.6.2: blank and lines ... squeeze

    [Fact]
    public void Blank_PutsInBlankLines_AfterLine_OrAtAPlace()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        var (output, errors, _, session) = Run("peek n.md 1\nblank\nblank 2\na\nafter\n.\nblank n.md bottom 2\nblank @ 1\n");
        Assert.Equal(string.Empty, errors);
        // After line 1, then after the blank line; input goes on after them; at the bottom; "@ 1" after the last
        Assert.Equal("one\n\n\n\nafter\ntwo\nthree\n\n\n\n", Text("n.md").Replace("\r\n", "\n"));
        Assert.Contains(Lang.F("{0}: lines {1}-{2} put in", In("work", "n.md"), 3, 4), output);
        Assert.Equal(10, session.LastList.Single().At?.Line);
        // One step of undo each
        Run("blank n.md +1 3\nundo\n");
        Assert.Equal("one\n\n\n\nafter\ntwo\nthree\n\n\n\n", Text("n.md").Replace("\r\n", "\n"));
        Assert.Equal("blank n.md top", Tab(Completion(), "blank n.md t"));
    }

    [Fact]
    public void Blank_RefusesACountItCannotTake_AndNoFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (_, errors, _, _) = Run("peek n.md 1\nblank 0\nblank 501\nblank x\nblank n.md middle\n");
        var usage = Lang.F("Give a file and where, or nothing, and how many (1 to {0}): blank, blank 3, blank notes.md +12 3", 500);
        Assert.Equal(4, errors.Split(usage).Length - 1);
        Assert.Equal("one\n", Text("n.md"));
        (_, errors, _, _) = Run("blank\n");
        Assert.Contains(Lang.T("@ is the file and the line of the last command: none yet (words notes.md 12)"), errors);
    }

    [Theory]
    [InlineData("lf", "\n")]
    [InlineData("crlf", "\r\n")]
    public void Blank_InAFileWithoutLineBreaks_TakesThoseOfTheSetting_AndAFileKeepsItsOwn(string setting, string ending)
    {
        try
        {
            TextFile.NewFileLineEndings = setting;
            File.WriteAllText(In("work", "e.md"), string.Empty);
            File.WriteAllText(In("work", "a.md"), "a");
            Run("blank e.md top 2\nblank a.md bottom\n");
            Assert.Equal(ending + ending, File.ReadAllText(In("work", "e.md")));
            Assert.Equal("a" + ending + ending, File.ReadAllText(In("work", "a.md")));
            // A file with line breaks keeps them, whatever the setting
            var own = ending == "\n" ? "\r\n" : "\n";
            File.WriteAllText(In("work", "o.md"), "x" + own + "y" + own);
            Run("blank o.md +2 2\n");
            Assert.Equal("x" + own + own + own + "y" + own, File.ReadAllText(In("work", "o.md")));
        }
        finally
        {
            TextFile.NewFileLineEndings = "system";
        }
    }

    [Fact]
    public void LinesSqueeze_MakesEachRunOfBlankLinesOne()
    {
        File.WriteAllText(In("work", "s.md"), "a\n\n\n\nb\n  \n\nc\n\nd\n\n\n");
        var (output, errors, _, session) = Run("lines s.md 1-20 squeeze\n");
        Assert.Equal(string.Empty, errors);
        // (a line of only blanks is blank too: the first of a run is kept as it is)
        Assert.Equal("a\n\nb\n  \nc\n\nd\n\n", Text("s.md"));
        Assert.Contains(Lang.F("{0}: {1} blank lines taken out", In("work", "s.md"), 4), output);
        Assert.Equal(1, session.LastList.Single().At?.Line);
        // Only among the lines given, and only those next to each other
        File.WriteAllText(In("work", "s.md"), "a\n\n\n\nb\n\n\nc\n");
        (output, _, _, _) = Run("lines s.md 1-3 squeeze\nlines s.md 5,7 squeeze\n");
        Assert.Equal("a\n\n\nb\n\n\nc\n", Text("s.md"));
        Assert.Contains(Lang.F("{0}: a blank line taken out", In("work", "s.md")), output);
        Assert.Contains(Lang.T("Nothing changed: no blank lines follow each other there"), output);
        (_, errors, _, _) = Run("lines s.md 1-9 squeeze more\nundo\n");
        Assert.Contains(Lang.F("Nothing goes after {0}: lines notes.md 3-20 {0}", "squeeze"), errors);
        Assert.Equal("lines s.md 1-9 squeeze", Tab(Completion(), "lines s.md 1-9 sq"));
    }

    // ---- 0.1.0: lines ... join

    [Theory]
    [InlineData(new[] { "one", "two" }, "one two")]
    [InlineData(new[] { "one", "   two", "\tthree" }, "one two three")]
    [InlineData(new[] { "one  ", "two" }, "one  two")]
    [InlineData(new[] { "", "two" }, "two")]
    [InlineData(new[] { "one", "", "  ", "two" }, "one two")]
    [InlineData(new[] { "  one", "two" }, "  one two")]
    public void Joined_PutsOneBlankBetween_AsJInVim(string[] lines, string expected)
    {
        Assert.Equal(expected, TextLines.Joined(lines));
    }

    [Fact]
    public void LinesJoin_JoinsALineWithTheNext_OrTheLinesGiven_AndUndoTakesItBack()
    {
        File.WriteAllText(In("work", "j.md"), "# Notes\nThe storm\n  came at night.\nOne\ntwo\nthree\nLast\n");
        // One line: it and the line below it
        var (output, errors, _, session) = Run("lines j.md 2 join\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThe storm came at night.\nOne\ntwo\nthree\nLast\n", Text("j.md"));
        Assert.Contains("  2  The storm came at night.\n", output);
        Assert.Contains(Lang.F("{0}: lines {1}-{2} joined into line {1}", In("work", "j.md"), 2, 3), output);
        Assert.Contains("\n2\n", output);
        Assert.Equal(2, session.LastList.Single().At?.Line);
        // Lines given: joined into the first of them; undo puts them back
        (_, errors, _, _) = Run("lines j.md 3-5 join\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThe storm came at night.\nOne two three\nLast\n", Text("j.md"));
        File.WriteAllText(In("work", "j.md"), "# Notes\nThe storm came at night.\nOne\ntwo\nthree\nLast\n");
        Run("lines j.md 3-5 join\nundo\n");
        Assert.Equal("# Notes\nThe storm came at night.\nOne\ntwo\nthree\nLast\n", Text("j.md"));
        // Not the last line alone, not lines apart, and nothing after join
        (_, errors, _, _) = Run("lines j.md 6 join\nlines j.md 3,5 join\nlines j.md 3-4 join more\n");
        Assert.Contains(Lang.F("Nothing to join: line {0} is the last line of {1}", 6, In("work", "j.md")), errors);
        Assert.Contains(Lang.T("Join lines that follow each other: lines notes.md 4-7 join"), errors);
        Assert.Contains(Lang.F("Nothing goes after {0}: lines notes.md 3-20 {0}", "join"), errors);
        Assert.Equal("# Notes\nThe storm came at night.\nOne\ntwo\nthree\nLast\n", Text("j.md"));
        Assert.Equal("lines j.md 3 join", Tab(Completion(), "lines j.md 3 jo"));
    }

    [Fact]
    public void LinesJoin_KeepsTheLineEndings_AndWorksWithAt()
    {
        File.WriteAllText(In("work", "c.md"), "a\r\nb\r\nc\r\n");
        var (_, errors, _, _) = Run("peek c.md /a\nlines @ join\nlines @ join\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a b c\r\n", Text("c.md"));
    }

    // ---- 0.2.2: word ... break, lines ... break

    [Theory]
    [InlineData("The storm came at night.", 3, "The storm|came at night.")]
    [InlineData("It was **very** dark.", 3, "It was|**very** dark.")]
    [InlineData("A note (see chapter 3) here", 3, "A note|(see chapter 3) here")]
    [InlineData("a/b c", 2, "a/|b c")]
    [InlineData("  - one two", 2, "  - one|  two")]
    public void Broken_BeforeAWord_TakesTheMarksAndKeepsTheIndent(string line, int word, string expected)
    {
        var parts = LineWords.Broken(line, LineWords.BreakBefore(line, word));
        Assert.Equal(expected, parts?.First + "|" + parts?.Second);
    }

    [Theory]
    [InlineData("One two", 0)]
    [InlineData("  One two", 2)]
    [InlineData("One two  ", 7)]
    public void Broken_WithOnlyBlanksBeforeOrAfter_IsNothing(string line, int at)
    {
        Assert.Null(LineWords.Broken(line, at));
    }

    [Fact]
    public void WordBreak_StartsANewLineWithTheWord_ShowsItsWords_AndUndoTakesItBack()
    {
        File.WriteAllText(In("work", "b.md"), "# Notes\nThe storm came at night. However, nobody woke.\nLast\n");
        var (output, errors, _, session) = Run("word b.md 2 6 break\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("# Notes\nThe storm came at night.\nHowever, nobody woke.\nLast\n", Text("b.md"));
        Assert.Contains("  2  The storm came at night.\n", output);
        Assert.Contains("  3  However, nobody woke.\n", output);
        Assert.Contains(Lang.F("{0}: line {1} broken into lines {1} and {2}", In("work", "b.md"), 2, 3), output);
        Assert.Contains("#1:1 However", output);
        Assert.Contains("\n3\n", output);
        Assert.Equal(3, session.LastList.Single().At?.Line);
        // @ is the new line, so it breaks again; undo takes back one break at a time
        File.WriteAllText(In("work", "b.md"), "# Notes\nThe storm came at night. However, nobody woke.\nLast\n");
        Run("word b.md 2 6 break\nword @ 2 break\n");
        Assert.Equal("# Notes\nThe storm came at night.\nHowever,\nnobody woke.\nLast\n", Text("b.md"));
        File.WriteAllText(In("work", "b.md"), "# Notes\nThe storm came at night. However, nobody woke.\nLast\n");
        Run("word b.md 2 6 break\nword @ 2 break\nundo\n");
        Assert.Equal("# Notes\nThe storm came at night.\nHowever, nobody woke.\nLast\n", Text("b.md"));
        File.WriteAllText(In("work", "b.md"), "# Notes\nThe storm came at night. However, nobody woke.\nLast\n");
        Run("word b.md 2 6 break\nundo\n");
        Assert.Equal("# Notes\nThe storm came at night. However, nobody woke.\nLast\n", Text("b.md"));
        // Not the first word, not more words, nothing after break
        (output, errors, _, _) = Run("word b.md 2 1 break\nword b.md 2 3-4 break\nword b.md 2 3 break now\n");
        Assert.Contains(Lang.T("Nothing changed: the line starts with that word"), output);
        Assert.Contains(Lang.T("Give the one word the new line starts with: word notes.md 12 9 break"), errors);
        Assert.Contains(Lang.F("Nothing goes after {0}: word notes.md 12 9 {0}", "break"), errors);
        Assert.Equal("# Notes\nThe storm came at night. However, nobody woke.\nLast\n", Text("b.md"));
        Assert.Equal("word b.md 2 6 break", Tab(Completion(), "word b.md 2 6 br"));
    }

    [Theory]
    [InlineData("The **very** dark storm.", 2, 3, "**very** dark", "The storm.")]
    [InlineData("The dark **storm** came.", 2, 3, "dark **storm**", "The came.")]
    [InlineData("A note (see chapter) and more", 3, 5, "(see chapter) and", "A note more")]
    [InlineData("A note (see chapter 3) here", 3, 4, "see chapter", "A note (3) here")]
    [InlineData("The **very dark** storm.", 2, 3, "**very dark**", "The storm.")]
    [InlineData("The end.", 2, 2, "end", "The.")]
    public void Cut_TakesTheMarksThatWrapAWordAtAnEnd_AsDeleteDoes(string line, int first, int last, string taken, string left)
    {
        Assert.Equal((taken, left), LineWords.Cut(line, first, last));
        Assert.Equal(left, LineWords.Change(line, first, last, "delete", string.Empty));
    }

    [Theory]
    [InlineData("\\1 to \\2", "${1} to ${2}")]
    [InlineData("\\10", "${1}0")]
    [InlineData("[\\0]", "[${0}]")]
    [InlineData("a \\\\ b", "a \\ b")]
    [InlineData("cost $5", "cost $$5")]
    [InlineData("**\\1**", "**${1}**")]
    public void Replacement_TakesBackslashGroups_AndKeepsADollar(string typed, string made)
    {
        Assert.Equal(made, FileSearch.Replacement(typed, new System.Text.RegularExpressions.Regex("(a)(b)"), out _));
    }

    [Fact]
    public void Replacement_RefusesAGroupThePatternDoesNotHave()
    {
        Assert.Null(FileSearch.Replacement("[\\5]", new System.Text.RegularExpressions.Regex("(a)"), out var problem));
        Assert.Equal(Lang.F("-x: the pattern has no group {0} (\\{0} in the new text)", 5), problem);
        File.WriteAllText(In("work", "g.md"), "abc\n");
        var (_, errors, _, _) = Run("replace -x g.md \"(a)\" \"[\\5]\"\nlines g.md 1 replace -x \"(a)\" \"[\\5]\"\n");
        Assert.Equal(2, errors.Split(problem).Length - 1);
        Assert.Equal("abc\n", Text("g.md"));
    }

    [Fact]
    public void ReplaceX_ReplacesByARegularExpression_WithGroups_AndRefusesABadOne()
    {
        File.WriteAllText(In("work", "r.md"), "Pages 4-6 and 10-12\nNo numbers\n");
        var (output, errors, _, _) = Run("replace -x r.md \"(\\d+)-(\\d+)\" \"\\1 to \\2\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("Pages 4 to 6 and 10 to 12\nNo numbers\n", Text("r.md"));
        Assert.Contains(Lang.F("{0}: {1} replaced, in line {2}", In("work", "r.md"), 2, 1), output);
        // Letter case as typed, -i any; a pattern that is not one: nothing done
        Run("replace -x r.md ^no NO\nreplace -x -i r.md ^no NO\n");
        Assert.Equal("Pages 4 to 6 and 10 to 12\nNO numbers\n", Text("r.md"));
        (_, errors, _, _) = Run("replace -x r.md \"(\" x\n");
        Assert.Contains(DialogText.SearchInvalidPattern, errors);
        Assert.Equal("replace -n -i -x", Tab(Completion(), "replace -n -i -"));
    }

    [Fact]
    public void LinesReplaceAndRemoveX_WorkOnTheLinesGiven()
    {
        File.WriteAllText(In("work", "l.md"), "Note: one (draft)\nTask: two (draft)\nKeep: three (draft)\n");
        var (_, errors, _, _) = Run("lines l.md 1-2 replace -x \"^(\\w+):\" \"**\\1**:\"\nlines l.md 1-3 remove -x \" \\(draft\\)$\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("**Note**: one\n**Task**: two\nKeep: three\n", Text("l.md"));
        (_, errors, _, _) = Run("lines l.md 1 replace -x \"[\" x\n");
        Assert.Contains(DialogText.SearchInvalidPattern, errors);
    }

    [Fact]
    public void FindX_AndPeekX_SearchByRegularExpressions_AndSlashGoesOn()
    {
        Directory.CreateDirectory(In("work", "x"));
        File.WriteAllText(In("work", "x", "chapter-1.md"), "# One\n- [ ] open\n- [x] done\n- [ ] also open\n");
        File.WriteAllText(In("work", "x", "chapter-a.md"), "- [x] done\n");
        var (_, errors, _, session) = Run("cd x\nfind -x \"^chapter-\\d+\\.md$\"\n");
        Assert.Equal(string.Empty, errors);
        Assert.Single(session.LastList);
        Assert.EndsWith("chapter-1.md", session.LastList[0].Path);
        (var output, errors, _, _) = Run("cd x\nfind -x -t \"^- \\[ \\]\"\npeek 1\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("> 2  - [ ] open", output);
        // peek -x and / and ?: the pattern, also with "\" in it
        (output, errors, _, _) = Run("cd x\npeek -x chapter-1.md /^-\\s\\[\\s\\]\n/\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("match {0} of {1}, lines {2}-{3} of {4}", 1, 2, 1, 4, 4), output);
        Assert.Contains(Lang.F("match {0} of {1}, lines {2}-{3} of {4}", 2, 2, 1, 4, 4), output);
        Assert.Contains("> 4  - [ ] also open", output);
        (_, errors, _, _) = Run("cd x\nfind -x -t \"(\"\npeek -x chapter-1.md /(\n");
        Assert.Equal(2, errors.Split(DialogText.SearchInvalidPattern).Length - 1);
    }

    [Fact]
    public void Convert_ShowsHowAFileIsStored_AndChangesItOnlyWhenAsked()
    {
        var path = In("work", "c.md");
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. "one\r\ntwo\r\n"u8]);
        var (output, errors, _, _) = Run("convert c.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0}: {1}", path, "UTF-8 (BOM), CRLF"), output);
        // From a file of commands: not asked, so nothing is written; with --yes it is
        (_, errors, _, _) = Run("convert c.md bom off\n");
        Assert.Contains(Lang.T("(not asked: the commands are not typed, so nothing is done)"), errors);
        Assert.Equal([0xEF, 0xBB, 0xBF, .. "one\r\ntwo\r\n"u8], File.ReadAllBytes(path));
        (output, _, _, _) = Run("convert c.md bom off\nconvert c.md lf\n", yes: true);
        Assert.Contains(Lang.F("{0}: now {1}", path, "UTF-8, CRLF"), output);
        Assert.Equal("one\ntwo\n"u8.ToArray(), File.ReadAllBytes(path));
        // Typed at a terminal: asked, No first; y writes it, and undo puts the bytes back
        (output, _, _, _) = Run("convert c.md bom on\n\nconvert c.md bom on\ny\nundo\n", terminal: true);
        Assert.Contains(Lang.T("Nothing was changed"), output);
        Assert.Equal("one\ntwo\n"u8.ToArray(), File.ReadAllBytes(path));
        // Nothing to do; and a target it does not know
        (output, errors, _, _) = Run("convert c.md utf8\nconvert c.md lf\nconvert c.md latin1\n", yes: true);
        Assert.Contains(Lang.F("Nothing to do: {0} is {1}", "c.md", "UTF-8, LF"), output);
        Assert.Contains(Lang.F("Not taken: {0} (utf8, bom on, bom off, lf or crlf)", "latin1"), errors);
        Assert.Equal("convert c.md bom", Tab(Completion(), "convert c.md bo"));
        Assert.Equal("convert c.md bom off", Tab(Completion(), "convert c.md bom of"));
    }

    [Fact]
    public void Convert_MakesWindows1252AndUtf16_Utf8_ShowingTheLinesOutsideAscii_AndMixedLineEndingsOneKind()
    {
        var path = In("work", "w.md");
        // "Blåbær" in Windows-1252: the other commands refuse it, and point to convert
        File.WriteAllBytes(path, [.. "# T\nBl"u8, 0xE5, .. "b"u8, 0xE6, .. "r\n"u8]);
        var (_, errors, _, _) = Run("insert w.md bottom more\nconvert w.md bom on\n");
        // (the hint names the path, so it works from any directory)
        Assert.Contains(Lang.F("{0} is not in UTF-8 ({1}): Beeline changes files in UTF-8 only (convert {2} utf8)", path, "Windows-1252", ShellSession.PathTyped(path)), errors);
        Assert.Contains(Lang.F("{0} is not in UTF-8 ({1}): convert {2} utf8 first", path, "Windows-1252", ShellSession.PathTyped(path)), errors);
        var (output, _, _, _) = Run("convert w.md utf8\n", yes: true);
        Assert.Contains(Lang.T("Lines with characters outside ASCII, as they will be written:"), output);
        Assert.Contains("  2  Blåbær\n", output);
        Assert.Equal("# T\nBlåbær\n", File.ReadAllText(path));
        // UTF-16 with its byte order mark: UTF-8 without one
        File.WriteAllBytes(path, [0xFF, 0xFE, .. System.Text.Encoding.Unicode.GetBytes("Æble\n")]);
        Run("convert w.md utf8\n", yes: true);
        Assert.Equal("Æble\n"u8.ToArray(), File.ReadAllBytes(path));
        // Mixed line endings: refused by the others, made one kind by convert
        File.WriteAllText(path, "a\r\nb\nc\r\n");
        (output, errors, _, _) = Run("insert w.md bottom d\nconvert w.md\nconvert w.md crlf\n", yes: true);
        Assert.Contains(Lang.F("{0} has mixed line endings: Beeline changes files with one kind only (convert {1} lf, or crlf)", path, ShellSession.PathTyped(path)), errors);
        Assert.Contains(Lang.F("mixed line endings (CRLF {0}, LF {1}, CR {2})", 2, 1, 0), output);
        Assert.Equal("a\r\nb\r\nc\r\n", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("a\tb", null, "a   b")]
    [InlineData("\tx", "\tx", "\tx")]
    [InlineData("\tx\ty", "\tx", "\tx   y")]
    [InlineData("\tnew \tx", "\tx", "\tnew     x")]
    [InlineData("a\tb", "", "a   b")]
    public void TypedTabsToBlanks_MakesTheNewTabsBlanks_AndKeepsTheTabsALineHad(string line, string? start, string expected)
    {
        var before = Shell.TabSpaces;
        try
        {
            Shell.TabSpaces = 4;
            Assert.Equal(expected, ShellSession.TypedTabsToBlanks(line, start));
        }
        finally
        {
            Shell.TabSpaces = before;
        }
    }

    [Fact]
    public void BlanksMarked_MarksOtherBlankSpace_AndNoEndWithoutALineBreak()
    {
        // (an ideographic space is two columns wide: its mark and a blank)
        Assert.Equal("a·b·c· d$", TextMetrics.BlanksMarked("a\u00a0b\u000bc\u3000d", 4));
        Assert.Equal("no.end", TextMetrics.BlanksMarked("no end", 4, false));
        File.WriteAllText(In("work", "e.md"), "one\nno end");
        var (output, _, _, _) = Run("peek -w e.md\n");
        Assert.Contains("  1  one$\n", output);
        Assert.Contains("  2  no.end\n", output);
    }

    [Fact]
    public void PeekHeight_KeepsTheLineASearchMarked()
    {
        File.WriteAllText(In("work", "m.md"), "a\nbd\nc\n");
        var (output, _, _, _) = Run("peek -x m.md /d\npeek += 1\n");
        Assert.Equal(2, output.Split("> 2  bd").Length - 1);
    }

    [Fact]
    public void PeekX_WithAFileByItsFullPath_PeeksThatFile()
    {
        File.WriteAllText(In("work", "a.md"), "one\ntwo\n");
        File.WriteAllText(In("work", "b.md"), "x\n");
        // (a path from the root, "/home/anna/a.md" on Linux and macOS, "/Users/.../a.md" on Windows)
        var full = In("work", "a.md");
        var rooted = OperatingSystem.IsWindows() ? full[2..].Replace('\\', '/') : full;
        var (output, errors, _, _) = Run("peek b.md\npeek -x " + rooted + " /tw\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("> 2  two", output);
    }

    [Fact]
    public void PeekHeight_ForgetsTheMark_WhenTheFileChanged_AndFitsTheWindowToTheEnd()
    {
        File.WriteAllText(In("work", "m.md"), "a\nbd\nc\n");
        // (a line put in above the line found: line 2 is another line now, not marked)
        var (output, _, _, _) = Run("peek -x m.md /d\ninsert m.md top zero\npeek += 1\n");
        Assert.Contains("> 2  bd", output);
        Assert.DoesNotContain("> 2  a", output);
        Assert.DoesNotContain("> 3  bd", output[output.IndexOf("zero", StringComparison.Ordinal)..]);
        // Near the end: the window as high as asked, its last line the last of the file
        File.WriteAllText(In("work", "ten.md"), string.Concat(Enumerable.Range(1, 10).Select(i => "line " + i + "\n")));
        (output, _, _, _) = Run("peek ten.md 9-10\npeek = 6\n");
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 5, 10, 10), output);
        // 1 to 1000 lines: told when a number is outside
        (output, _, _, _) = Run("peek ten.md\npeek = 0\n");
        Assert.Contains(Lang.F("(a window has 1 to 1000 lines: {0} now)", 1), output);
        (output, _, _, _) = Run("help about\n");
        Assert.Contains(Lang.T("Show the version and where to read more, or the license"), output);
        // (Tab offers -x after replace and remove of lines)
        Assert.Equal("lines ten.md 1 replace -x", Tab(Completion(), "lines ten.md 1 replace -"));
        Assert.Equal("lines ten.md 1 remove -x", Tab(Completion(), "lines ten.md 1 remove -"));
    }

    [Fact]
    public void Convert_OfAnEmptyFile_SaysNoLineBreaks()
    {
        File.WriteAllBytes(In("work", "e.md"), []);
        var (output, _, _, _) = Run("convert e.md bom on\n", yes: true);
        Assert.Contains(Lang.F("{0}: now {1}", In("work", "e.md"), "UTF-8 (BOM), " + Lang.T("no line breaks")), output);
    }

    [Fact]
    public void ARegularExpressionTooSlow_IsToldInASearch()
    {
        File.WriteAllText(In("work", "slow.md"), new string('a', 40) + "!\n");
        var (output, errors, _, _) = Run("peek -x slow.md /(a+)+$\nfind -x -t \"(a+)+$\"\n");
        Assert.Contains(Lang.F("-x: the regular expression took too long at line {0}", 1), errors);
        Assert.Contains(Lang.F("(files where the regular expression took too long: {0})", 1), output);
    }

    [Theory]
    [InlineData("a b", "a.b$")]
    [InlineData("\tx", ">   x$")]
    [InlineData("ab\tx  ", "ab> x..$")]
    [InlineData("", "$")]
    public void BlanksMarked_ShowsSpacesTabsAndTheEnd_WithoutMovingAnything(string line, string expected)
    {
        Assert.Equal(expected, TextMetrics.BlanksMarked(line, 4));
    }

    [Fact]
    public void PeekW_ShowsBlankSpace_ForThisPeekOnly()
    {
        File.WriteAllText(In("work", "b.md"), "# Notes\n\tIndented  \n");
        var (output, errors, _, _) = Run("peek -w b.md\npeek\npeek -w\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("  1  #.Notes$\n", output);
        Assert.Contains("  2  >" + new string(' ', Shell.TabSpaces - 1) + "Indented..$\n", output);
        // (peek again shows the text as it is, and peek -w the last peek with the marks)
        Assert.Contains("  1  # Notes\n", output);
        Assert.Equal(2, output.Split("#.Notes$").Length - 1);
        Assert.Equal("peek -w b.md", Tab(Completion(), "peek -w b."));
    }

    [Fact]
    public void PeekNumbers_Off_ShowsTheTextAlone_AndPeekNShowsTheNumbersForOnePeek()
    {
        File.WriteAllText(In("work", "n.md"), "# Notes\nThe storm grew.\nEnd\n");
        try
        {
            Shell.PeekNumbers = false;
            // The text after two blanks; -n the numbers for this peek only (with -w too); the line found keeps its >
            var (output, errors, _, _) = Run("peek n.md\npeek -n n.md\npeek\npeek -n -w n.md 2\npeek n.md /storm\nopen n.md +3\n");
            Assert.Equal(string.Empty, errors);
            Assert.StartsWith("  # Notes\n  The storm grew.\n  End\n  1  # Notes\n  2  The storm grew.\n  3  End\n" +
                              "  # Notes\n  The storm grew.\n  End\n(lines 1-3 of 3)\n  1  #.Notes$\n  2  The.storm.grew.$\n", output);
            Assert.Contains("> The storm grew.\n", output);
            Assert.EndsWith("  # Notes\n  The storm grew.\n  End\n(lines 1-3 of 3)\n", output);
            // change and c show the lines they change with their numbers
            (output, _, _, _) = Run("file n.md\nc +2\n.\n");
            Assert.Contains("  2  The storm grew.\n", output);
            Assert.Equal("peek -n", Tab(Completion(), "peek -n"));
            Assert.Equal("peek -n n.md", Tab(Completion(), "peek -n n."));
        }
        finally
        {
            Shell.PeekNumbers = Shell.DefaultPeekNumbers;
        }
    }

    [Fact]
    public void PeekHeight_MakesTheWindowTallerOrShorter_ForThisWindowOnly_AndPeekSaveKeepsIt()
    {
        File.WriteAllText(In("work", "h.md"), string.Concat(Enumerable.Range(1, 60).Select(i => "line " + i + "\n")));
        File.WriteAllText(In("work", "other.md"), string.Concat(Enumerable.Range(1, 60).Select(i => "other " + i + "\n")));
        var setting = Shell.PeekLines;
        var (output, errors, _, _) = Run("peek h.md 10-24\npeek += 1\npeek -= 6\npeek = 20\npeek =\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 10, 25, 60), output);
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 10, 19, 60), output);
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 10, 29, 60), output);
        // (peek = alone: as high as the setting peeklines)
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 10, 10 + setting - 1, 60) + ")\n", output[^40..]);
        // + keeps the height; another file has the height of the setting, and the setting stays
        (output, _, _, _) = Run("peek h.md\npeek = 25\npeek +\npeek other.md\n");
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 2, 26, 60), output);
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 1, setting, 60) + ")\n", output[^40..]);
        Assert.Equal(setting, Shell.PeekLines);
        // peek save keeps the window as high as it is, for peek back
        (output, _, _, _) = Run("peek h.md 43-47\npeek += 3\npeek save tall\npeek other.md\npeek back tall\n");
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 43, 50, 60) + ")\n", output[^40..]);
        // 1 to 1000 lines; not a number; nothing peeked yet
        (output, errors, _, _) = Run("peek h.md\npeek -= 100\npeek += x\npeek +=\n");
        Assert.Contains(Lang.F("lines {0}-{1} of {2}", 1, 1, 60), output);
        Assert.Equal(2, errors.Split(Lang.T("Give how many lines: peek += 1, peek -= 5, peek = 20 (peek = alone: peeklines)")).Length - 1);
        (_, errors, _, _) = Run("peek += 1\n");
        Assert.Contains(Lang.T("No file peeked yet: peek a file first (peek plot.md)"), errors);
    }

    [Fact]
    public void ClipWordsCut_CopiesTheWordsWithTheirMarks_TakesThemOut_AndWordAtPutsThemElsewhere()
    {
        File.WriteAllText(In("work", "w.md"), "# T\r\nThe **very** dark storm came at night.\r\n");
        var (output, errors, _, session) = Run("clip words w.md 2 2-3 cut\necho [$clip]\nword @ 3 after $clip\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("   2  The storm came at night.\n", output);
        Assert.Contains(Lang.F("{0}: words {1}-{2} taken out of line {3}", In("work", "w.md"), 2, 3, 2), output);
        Assert.Contains("#1:1 The  #2:5 storm  #3:11 came", output);
        Assert.Contains("[**very** dark]", output);
        // (the words numbered after the cut are the ones word @ takes)
        Assert.Equal("# T\r\nThe storm came **very** dark at night.\r\n", Text("w.md"));
        Assert.Equal(2, session.LastList.Single().At?.Line);
        // undo puts the words back
        File.WriteAllText(In("work", "w.md"), "# T\r\nThe **very** dark storm came at night.\r\n");
        Run("clip words w.md 2 4 cut\nundo\n");
        Assert.Equal("# T\r\nThe **very** dark storm came at night.\r\n", Text("w.md"));
        // As clip words otherwise: the file and the line, the words by number; with -p too
        (_, errors, _, _) = Run("clip words w.md 2 cut\nclip words w.md 2 x cut\nclip words w.md 2 9 cut\n");
        Assert.Contains(Lang.T("Give a file, a line and the words: clip words notes.md 12 6-9 cut"), errors);
        Assert.Contains(Lang.F("Not words: {0} (as 9, or 5-7)", "x"), errors);
        Assert.Contains(Lang.F("Line {0} has {1} words: {2} is not one", 2, 7, 9), errors);
        Assert.Equal("# T\r\nThe **very** dark storm came at night.\r\n", Text("w.md"));
        Run("clip words -p w.md 2 6-7 cut\n");
        Assert.Equal("# T\r\nThe **very** dark storm came\r\n", Text("w.md"));
        Assert.Equal("clip words w.md 2 2-3 cut", Tab(Completion(), "clip words w.md 2 2-3 c"));
        Assert.Equal("clip words @ 2-3 cut", Tab(Completion(), "clip words @ 2-3 c"));
        Assert.Equal("clip words -p @ 2 cut", Tab(Completion(), "clip words -p @ 2 c"));
    }

    [Fact]
    public void ClipLinesCut_CopiesTheLines_TakesThemOut_AndUndoPutsThemBack()
    {
        File.WriteAllText(In("work", "l.md"), "one\r\ntwo\r\nthree\r\nfour\r\n");
        var (output, errors, _, session) = Run("clip lines l.md 2-3 cut\necho [$clip]\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\r\nfour\r\n", Text("l.md"));
        Assert.Contains("[two\nthree]", output);
        Assert.Contains(Lang.F("{0}: {1} lines taken out", In("work", "l.md"), 2), output);
        // ($file at the line after them, as it is now)
        Assert.Equal((In("work", "l.md"), 2), (session.WorkedFile, session.WorkedLine));
        // (the first line after them: lines 1 and 2 cut, line 1 is the line that was 3)
        File.WriteAllText(In("work", "l.md"), "one\r\ntwo\r\nthree\r\nfour\r\n");
        (_, _, _, session) = Run("clip lines l.md 1-2 cut\n");
        Assert.Equal(1, session.WorkedLine);
        // undo puts them back, as they were
        File.WriteAllText(In("work", "l.md"), "one\r\ntwo\r\nthree\r\nfour\r\n");
        Run("clip lines l.md 2-3 cut\nundo\n");
        File.WriteAllText(In("work", "l.md"), "one\r\ntwo\r\nthree\r\nfour\r\n");
        Between(true, "clip lines l.md 2,4 cut", () => Assert.Equal("one\r\nthree\r\n", Text("l.md")), "undo");
        Assert.Equal("one\r\ntwo\r\nthree\r\nfour\r\n", Text("l.md"));
        // One line, $file left out, a count, and the lines with a text: as clip lines takes them
        (output, _, _, _) = Run("open l.md\nclip lines 4 cut\n");
        Assert.Contains(Lang.F("{0}: line {1} taken out", In("work", "l.md"), 4), output);
        Assert.Equal("one\r\ntwo\r\nthree\r\n", Text("l.md"));
        Run("clip lines l.md +1 2 cut\n");
        Assert.Equal("three\r\n", Text("l.md"));
        // (a text: the line that has it, as clip lines takes it)
        File.WriteAllText(In("work", "l.md"), "a\nb cut\nc\n");
        Run("clip lines l.md cut cut\n");
        Assert.Equal("a\nc\n", Text("l.md"));
        File.WriteAllText(In("work", "l.md"), "b\n");
        // (all of them: the file is empty, and $line before the first line)
        (_, _, _, session) = Run("clip lines l.md 1 cut\n");
        Assert.Equal(string.Empty, Text("l.md"));
        Assert.Equal(0, session.WorkedLine);
        // "clip lines l.md cut" is the lines with "cut" in them, copied: nothing is taken out
        File.WriteAllText(In("work", "l.md"), "a cut\nb\n");
        (output, _, _, _) = Run("clip lines l.md cut\necho [$clip]\n");
        Assert.Contains("[a cut]", output);
        Assert.Equal("a cut\nb\n", Text("l.md"));
        // Refused: no lines, lines past the end, Beeline's own files
        (_, errors, _, _) = Run("clip lines l.md 9 cut\nclip lines l.md 1 x cut\n");
        Assert.Contains(Lang.T("Give a file and the lines: clip lines notes.md 4-6 cut, clip lines notes.md +100 30 cut"), errors);
        Assert.Equal("a cut\nb\n", Text("l.md"));
        FileIo.SaveSettings();
        var settings = File.ReadAllText(Path.Combine(_data, FileIo.SettingsFileName));
        (_, errors, _, _) = Run("data\nclip lines settings.ini 1 cut\n");
        Assert.NotEqual(string.Empty, errors);
        Assert.Equal(settings, File.ReadAllText(Path.Combine(_data, FileIo.SettingsFileName)));
        // Tab offers cut after the lines
        Assert.Equal("clip lines l.md 2-3 cut", Tab(Completion(), "clip lines l.md 2-3 c"));
        Assert.Equal("clip lines l.md +2 3 cut", Tab(Completion(), "clip lines l.md +2 3 c"));
    }

    [Fact]
    public void Print_Retype_AndRepeat_AreTheVerboseNamesOf_P_C_AndAmpersand()
    {
        File.WriteAllText(In("work", "v.md"), "one\ntwo\nthree\n");
        Assert.Equal(Run("open v.md\np 2-3\n").Output, Run("open v.md\nprint 2-3\n").Output);
        // retype types lines in place of lines, as c; with a text after the lines it is change
        Run("retype v.md +2\nTWO\n.\n");
        Assert.Equal("one\nTWO\nthree\n", Text("v.md"));
        Run("retype v.md +3 THREE\n");
        Assert.Equal("one\nTWO\nTHREE\n", Text("v.md"));
        // repeat is &: the last change again, with a new text
        Run("insert v.md bottom four\nrepeat five\n");
        Assert.Equal("one\nTWO\nTHREE\nfour\nfive\n", Text("v.md"));
        // In a script, the lines after retype are the lines it types, not commands
        File.WriteAllText(In("work", "s.txt"), "retype v.md +1\nONE costs $1\n.\n");
        var (_, scriptErrors, _, _) = Run("run -y s.txt\n");
        Assert.Equal(string.Empty, scriptErrors);
        // (a line typed is put in as it is: $1 is no word given to the script)
        Assert.Equal("ONE costs $1\nTWO\nTHREE\nfour\nfive\n", Text("v.md"));
        // help tells the verbose names, and the short forms are their short forms
        var (help, _, _, _) = Run("help\n");
        Assert.Contains("print [lines|@]", help);
        Assert.Contains("print file|n lines", help);
        Assert.Contains("retype [file|n] [+line|from-to]", help);
        Assert.Contains("repeat text", help);
        Assert.Matches(@"\n  c +retype: ", help);
        // (help with the short form: its row of the short forms, then the rows of the verbose command)
        foreach (var (form, command) in new[] { ("c", "retype"), ("p", "print"), ("&", "repeat") })
        {
            var shown = Run("help " + form + "\n").Output;
            Assert.Matches(@"^  " + System.Text.RegularExpressions.Regex.Escape(form) + " +" + command + ": ", shown);
            foreach (var row in Run("help " + command + "\n").Output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                Assert.Contains(row.Trim().Split("  ")[0], shown);
            }
        }
        Assert.Equal("print", Tab(Completion(), "prin"));
        // (the places of print, also after a file)
        Assert.Equal("print bottom", Tab(Completion(), "print bot"));
        Assert.Equal("print plot.md middle", Tab(Completion(), "print plot.md mid"));
        // (a short program of print with a file after a blank: the file)
        Assert.Equal("p^ plot.md", Tab(Completion(), "p^ plo"));
        Assert.Equal("p10-25 plot.md", Tab(Completion(), "p10-25 plo"));
        // (no place after a place or lines)
        Assert.Equal("print top mid", Tab(Completion(), "print top mid"));
        Assert.Equal("print 4-6 mid", Tab(Completion(), "print 4-6 mid"));
        // (a row of the last list)
        Assert.Equal("print 3 middle", Tab(Completion(), "print 3 mid"));
        Assert.Equal("retype", Tab(Completion(), "rety"));
    }

    [Fact]
    public void LinesBreak_BreaksBeforeTheText_InEachLineThatHasIt_AndKeepsTheLineEndings()
    {
        File.WriteAllText(In("work", "t.md"), "One. However, two.\r\nNo such text\r\nThree. However, four. However, five.\r\n");
        var (output, errors, _, session) = Run("lines t.md 1-3 break However,\necho $line\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("One.\r\nHowever, two.\r\nNo such text\r\nThree.\r\nHowever, four. However, five.\r\n", Text("t.md"));
        Assert.Contains("  4  Three.\n", output);
        Assert.Contains("  5  However, four. However, five.\n", output);
        Assert.Contains(Lang.F("{0}: {1} lines broken in two", In("work", "t.md"), 2), output);
        Assert.Contains("\n5\n", output);
        Assert.Equal(5, session.LastList.Single().At?.Line);
        // @ is the second part: the next one in it, as the first is at its start
        File.WriteAllText(In("work", "t.md"), "One. However, two.\r\nNo such text\r\nThree. However, four. However, five.\r\n");
        (output, errors, _, _) = Run("lines t.md 1-3 break However,\nlines @ break However,\n");
        Assert.Equal(string.Empty, errors);
        Assert.EndsWith("Three.\r\nHowever, four.\r\nHowever, five.\r\n", Text("t.md"));
        Assert.Contains(Lang.F("{0}: line {1} broken into lines {1} and {2}", In("work", "t.md"), 5, 6), output);
        // In quotes as it is; letter case as typed; at the start only, or not there: nothing changed
        File.WriteAllText(In("work", "q.md"), "a, b and c\n");
        Run("lines q.md 1 break \" and\"\n");
        Assert.Equal("a, b\nand c\n", Text("q.md"));
        (output, _, _, _) = Run("lines q.md 2 break and\nlines q.md 1 break B\n");
        Assert.Contains(Lang.F("Nothing changed: {0} is at the start of the lines", "and"), output);
        Assert.Contains(Lang.F("Nothing changed: no line has {0} in it", "B"), output);
        Assert.Equal("a, b\nand c\n", Text("q.md"));
        (_, errors, _, _) = Run("lines q.md 1 break\n");
        Assert.Contains(Lang.F("Give the text: lines todo.md 4 {0} Remember this:", "break"), errors);
        Assert.Equal("lines q.md 1 break", Tab(Completion(), "lines q.md 1 bre"));
    }

    // ---- 1.6.2: find -h, here only

    [Fact]
    public void FindH_SearchesHereOnly_AndFindRMakesItHereOnlyAgain()
    {
        Directory.CreateDirectory(In("work", "h", "sub"));
        File.WriteAllText(In("work", "h", "a.md"), "TODO here\n");
        File.WriteAllText(In("work", "h", "sub", "b.md"), "TODO below\n");
        var (_, errors, _, session) = Run("cd h\nfind -h *.md\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal(In("work", "h", "a.md"), Path.GetFullPath(session.LastList.Single().Path));
        // Without -h: here and below
        (_, _, _, session) = Run("cd h\nfind *.md\n");
        Assert.Equal(2, session.LastList.Count);
        // Kept with the search: "find" tells it, "find -r" makes it here only again; by text too
        (var output, errors, _, session) = Run("cd h\nfind -h -t TODO\nfind\nfind -r\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains("a.md:1  TODO here", output);
        Assert.DoesNotContain("below", output);
        Assert.Contains(Lang.F("Search again: {0} in {1}", "-h -t TODO", In("work", "h")), output);
        Assert.Single(session.LastList);
        // A name or a text is needed: -h is for a search made now
        (_, errors, _, _) = Run("find -h\nfind -h -r\n");
        Assert.Equal(2, errors.Split(Lang.T("find -h needs a name or a text: find -h *.md, find -h -t storm")).Length - 1);
        Assert.Equal("find -h", Tab(Completion(), "find -h"));
        Assert.Contains("find -h [name] [-t text]", Run("help find\n").Output);
    }

    // ---- 1.6.2: the fixes of the third review of the shell

    [Fact]
    public void AnInputThatStopsHalfway_FromAPipe_SkipsTheRestOfItsText()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        File.WriteAllText(In("work", "keep.md"), "kept\n");
        // (the file changed while "B" is typed: B is not put in, and "delete keep.md" is text, skipped)
        var reader = new ChangingReader("input n.md bottom\nA\nB\ndelete keep.md\n.\necho after\n", 3,
            () => File.WriteAllText(In("work", "n.md"), "saved in the editor\n"));
        var output = new StringWriter();
        var errors = new StringWriter();
        Shell.Run(new ShellSession(reader, output, errors, In("work"), false));
        Assert.True(File.Exists(In("work", "keep.md")));
        Assert.Equal("saved in the editor\n", Text("n.md"));
        Assert.Contains(Lang.T("The lines of text after it are skipped, up to the line with only ."), errors.ToString());
        Assert.EndsWith("after\n", output.ToString().Replace("\r\n", "\n"));
    }

    [Fact]
    public void ALineTooLargeForANumber_IsTheEnd_ForPeekAndInsert()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        Assert.True(ShellSession.IsLine("+99999999999", out var line));
        Assert.Equal(int.MaxValue, line);
        Assert.True(ShellSession.IsLine("+0", out line));
        Assert.Equal(0, line);
        Assert.False(ShellSession.IsPlusLine("+0", out _));
        Assert.False(ShellSession.IsLine("++1"));
        var (output, errors, _, _) = Run("peek n.md +99999999999\ninsert n.md +99999999999 last\n");
        Assert.Equal(string.Empty, errors);
        Assert.Contains(Lang.F("{0} has {1} lines", In("work", "n.md"), 2), output);
        Assert.Equal("one\ntwo\nlast\n", Text("n.md"));
    }

    [Fact]
    public void BlankWithAPlus_IsAsLineOfFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (_, errors, _, session) = Run("peek n.md 1\nblank +2 2\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\n\n\ntwo\n", Text("n.md"));
        Assert.Equal(2, session.LastList.Single().At?.Line);
        (_, errors, _, _) = Run("blank +2\n");
        Assert.Contains(Lang.T("A place alone is in $file, the file of the last command: none yet (input notes.md bottom)"), errors);
    }

    [Fact]
    public void LinesSqueeze_KeepsTheLineEndings_OfACrLfFile()
    {
        File.WriteAllText(In("work", "c.md"), "a\r\n\r\n \r\n\r\nb\r\n");
        var (_, errors, _, _) = Run("lines c.md 1-5 squeeze\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("a\r\n\r\nb\r\n", File.ReadAllText(In("work", "c.md")));
    }

    [Fact]
    public void DotD_AtTheLineBroughtBack_DeletesIt()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        Run("input n.md bottom\nA\nB\n.e\n.d\n.\n", terminal: true);
        Assert.Equal("one\nA\n", Text("n.md"));
    }

    [Fact]
    public void FindTab_OffersNotMinusRAfterMinusH()
    {
        // (all that Tab offers, pressed again and again)
        List<string> Offered(string typed)
        {
            var completion = Completion();
            return [.. Enumerable.Range(1, 9).Select(n => Tab(completion, typed, [.. Enumerable.Repeat(true, n)]))];
        }

        var afterH = Offered("find -h -");
        Assert.Contains("find -h -t", afterH);
        Assert.DoesNotContain("find -h -r", afterH);
        var afterR = Offered("find -r -");
        Assert.Contains("find -r -l", afterR);
        Assert.DoesNotContain("find -r -h", afterR);
        Assert.DoesNotContain("find -r -t", afterR);
        Assert.Contains("find -r", Offered("find -"));
    }

    // ---- 1.6.3: input -e, a line edited first

    [Fact]
    public void InputE_EditsTheLineFirst_ThenTheLinesTypedGoBelowIt()
    {
        File.WriteAllText(In("work", "n.md"), "one\nThe ferry was late.\nthree\n");
        // (a terminal without line editing: the line is shown above the prompt, and typed again)
        var (output, errors, _, session) = Run("peek n.md 1\ninput -e n.md +2\nThe ferry was late, as always.\nMaren waited.\n.\n",
            terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nThe ferry was late, as always.\nMaren waited.\nthree\n", Text("n.md"));
        Assert.Contains("The ferry was late.\n$file:2> ", output);
        Assert.Contains(Lang.F("{0}: line {1} changed", In("work", "n.md"), 2), output);
        Assert.Contains(Lang.F("{0}: line {1} put in", In("work", "n.md"), 3), output);
        Assert.Equal(2, session.LastList.Single().At?.Line);
        // Enter alone keeps the line: nothing changed, nothing put in; one step of undo for a change and the lines
        (output, _, _, _) = Run("input -e n.md +1\n\n.\n", terminal: true);
        Assert.Contains(Lang.T("Nothing put in"), output);
        Run("input -e n.md top\nOne\nTwo\n.\nundo\n", terminal: true);
        Assert.Equal("one\nThe ferry was late, as always.\nMaren waited.\nthree\n", Text("n.md"));
    }

    [Fact]
    public void InputE_TakesLineOrALineOfFile_AndDDeletesOnlyTheLinesTyped()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\nthree\n");
        // "input -e" alone: $line; "input -e +3": line 3 of $file
        Run("peek n.md +2 1\ninput -e\nTWO\n.\ninput -e +3\nTHREE\n.\n", terminal: true);
        Assert.Equal("one\nTWO\nTHREE\n", Text("n.md"));
        // .d takes out the lines typed, not the line edited
        var (output, _, _, _) = Run("input -e n.md bottom\n\nfour\n.d\n.d\n.\n", terminal: true);
        Assert.Equal("one\nTWO\nTHREE\n", Text("n.md"));
        Assert.Contains(Lang.T("No lines left: the lines typed in this input are deleted"), output);
        Assert.Contains(Lang.T("Nothing put in"), output);
    }

    [Fact]
    public void InputE_AFileWithoutALine_EditsTheLastLine_AndTopAndBottomAloneAreOfFile()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var (_, errors, _, _) = Run("input -e n.md\nTWO\nthree\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("one\nTWO\nthree\n", Text("n.md"));
        // "input -e top" and "input -e bottom" alone: the first and the last line of $file
        (_, errors, _, _) = Run("peek n.md 2\ninput -e top\nONE\n.\ninput -e bottom\nTHREE\n.\n", terminal: true);
        Assert.Equal(string.Empty, errors);
        Assert.Equal("ONE\nTWO\nTHREE\n", Text("n.md"));
    }

    [Fact]
    public void InputE_IsRefused_PastTheEnd_AndOutsideATerminal()
    {
        File.WriteAllText(In("work", "n.md"), "one\n");
        var (_, errors, _, _) = Run("input -e n.md +5\n.\ninput -e n.md middle\n.\n", terminal: true);
        Assert.Contains(Lang.F("{0} has no line {1} to edit: it has one line", In("work", "n.md"), "5"), errors);
        Assert.Contains(Lang.T("input -e takes a line: input -e, input -e +12, input -e notes.md, input -e notes.md +12"), errors);
        // From a pipe: refused, and its text skipped, so no line of it runs as a command
        (_, errors, _, _) = Run("input -e n.md +1\ndelete n.md\n.\n");
        Assert.Contains(Lang.T("input -e edits a line at the prompt only: in a script, use change, then input"), errors);
        Assert.True(File.Exists(In("work", "n.md")));
        Assert.Equal("one\n", Text("n.md"));
    }

    [Fact]
    public void InputE_AtTheLineEditor_PutsTheLineAtThePrompt()
    {
        File.WriteAllText(In("work", "n.md"), "one\nThe ferry was late.\n");
        var keys = new Queue<ConsoleKeyInfo>(LineKeys("input -e n.md +2<CR><BS>, as always.<CR>Maren waited.<CR>.<CR>exit<CR>"));
        var session = new ShellSession(new StringReader(string.Empty), new StringWriter(), new StringWriter(), In("work"), true);
        session.ReadLinesWith(() => keys.Dequeue(), () => 80);
        Shell.Run(session);
        Assert.Equal("one\nThe ferry was late, as always.\nMaren waited.\n", Text("n.md"));
        var completion = Completion();
        Assert.Equal("input -e", Tab(completion, "input -"));
        Assert.Equal("input -e n.md top", Tab(Completion(), "input -e n.md t"));
        Assert.Contains("input -e [+line|file|n [top|bottom|+line]]", Run("help input\n").Output);
    }

    // ---- 1.6.3: the fixes of the review of input -e

    [Fact]
    public void InputE_InAnEmptyFile_AndAtTheTop_TellsThereIsNoLine()
    {
        File.WriteAllText(In("work", "e.md"), string.Empty);
        var (_, errors, _, _) = Run("new fresh\ninput -e\ninput -e e.md top\n", terminal: true);
        Assert.Contains(Lang.F("@ is at the top of {0}, before line 1: insert @ text puts a line there", "fresh.md"), errors);
        Assert.Contains(Lang.F("{0} has no lines to edit", In("work", "e.md")), errors);
        Assert.DoesNotContain(Lang.T("input -e takes a line: input -e, input -e +12, input -e notes.md, input -e notes.md +12"), errors);
    }

    [Fact]
    public void InputE_IsForInputAndA_NotI_AndALineTooLargeIsNotTheLast()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // ("a" is input: "a -e" edits a line too; "i" is "input before", which takes no -e)
        var (_, errors, _, _) = Run("peek n.md 1\na -e n.md +1\nONE\n.\ni -e\ninput -e n.md +99999999999\n", terminal: true);
        Assert.Equal("ONE\ntwo\n", Text("n.md"));
        Assert.DoesNotContain(Lang.F("{0} -e is not taken: input -e edits a line, then goes on after it", "a"), errors);
        Assert.Contains(Lang.F("{0} -e is not taken: input -e edits a line, then goes on after it", "input before"), errors);
        Assert.Contains(Lang.F("{0} has no line {1} to edit: it has {2} lines", In("work", "n.md"), "99999999999", 2), errors);
        // "bottom" is the last line; "input -e @" is $line
        // (line 1 sets $line: a peek of the file worked on is a look, and leaves it)
        Run("input -e n.md bottom\nTWO\n.\nline 1\ninput -e @\nONE\n.\n", terminal: true);
        Assert.Equal("ONE\nTWO\n", Text("n.md"));
        // "a -e" alone is $line, "a -e +2" line 2 of $file, as for input; Tab offers -e after a
        Run("peek n.md 1\nline 2\na -e\n2\n.\na -e +1\n1\n.\n", terminal: true);
        Assert.Equal("1\n2\n", Text("n.md"));
        Assert.Equal("a -e", Tab(Completion(), "a -"));
        Assert.Equal("a -e n.md", Tab(Completion(), "a -e n."));
    }

    [Fact]
    public void AFileNamedMinusE_InQuotes_IsAFile_ForInput()
    {
        File.WriteAllText(In("work", "-e"), "x\n");
        var (_, errors, _, _) = Run("input \"-e\" bottom\ny\n.\n");
        Assert.Equal(string.Empty, errors);
        Assert.Equal("x\ny\n", Text("-e"));
        Assert.False(ShellSession.HasEditOption("\"-e\" bottom"));
        Assert.True(ShellSession.HasEditOption("-e notes.md +3"));
    }

    [Fact]
    public void InputE_CtrlCThenDot_LeavesTheLine_AndEBringsTheLineEditedBackWhenTheLinesTypedAreGone()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        // (without line editing: Enter alone keeps the line, as Ctrl+C would; then "." ends)
        var (output, _, _, _) = Run("input -e n.md +1\n\n.\necho $line\n", terminal: true);
        Assert.Contains(Lang.T("Nothing put in"), output);
        // (at a terminal: "echo $line" after its prompt)
        Assert.Contains("> 1\n", output);
        // A line typed, deleted with .d: .e then brings back the line edited
        Run("input -e n.md +2\n\nthree\n.d\n.e\nTWO\n.\n", terminal: true);
        Assert.Equal("one\nTWO\n", Text("n.md"));
    }

    [Fact]
    public void InputE_StopsWhenTheFileChanged_DuringTheFirstEdit()
    {
        File.WriteAllText(In("work", "n.md"), "one\ntwo\n");
        var reader = new ChangingReader("input -e n.md +2\nTWO\n.\n", 2,
            () => File.WriteAllText(In("work", "n.md"), "saved in the editor\n"));
        var errors = new StringWriter();
        Shell.Run(new ShellSession(reader, new StringWriter(), errors, In("work"), true));
        Assert.Equal("saved in the editor\n", Text("n.md"));
        Assert.Contains(Lang.F("{0} was changed meanwhile: the line is not put in, and input stops", In("work", "n.md")),
            errors.ToString());
    }

    [Fact]
    public void AtPastTheEnd_OfAFileOfOneLine_SaysOneLine()
    {
        File.WriteAllText(In("work", "s.md"), "one\ntwo\nthree\n");
        // (@ is line 3, and the file has one line by the next command)
        var reader = new ChangingReader("file s.md 3\nwords @\n", 2, () => File.WriteAllText(In("work", "s.md"), "only\n"));
        var errors = new StringWriter();
        Shell.Run(new ShellSession(reader, new StringWriter(), errors, In("work"), false));
        Assert.Contains(Lang.F("@ is line {0}, and {1} has one line: line bottom sets the last", 3, "s.md"), errors.ToString());
    }

    [Fact]
    public void TabAfterInputE_OffersNoPlaceAfterALine()
    {
        List<string> Offered(string typed)
        {
            var completion = Completion();
            return [.. Enumerable.Range(1, 4).Select(n => Tab(completion, typed, [.. Enumerable.Repeat(true, n)]))];
        }

        Assert.DoesNotContain("input -e +3 top", Offered("input -e +3 "));
        Assert.DoesNotContain("input -e @ top", Offered("input -e @ "));
        File.WriteAllText(In("work", "n.md"), "one\n");
        Assert.Contains("input -e n.md top", Offered("input -e n.md "));
    }

    [Fact]
    public async Task SplitWindow_ShowsThePromptInGreen_OnTheLastRow_UnderTheLineAcross_AndTheCommandsAbove()
    {
        Shell.InfoLine = Shell.DefaultInfoLine;
        Shell.Separator = true;
        await InTheWindow(150, 10, async (canvas, _, shell) =>
        {
            Assert.Equal(new string('─', 150), RowOf(canvas, 7));
            // (the mode of the line typed at the start of the info line: the keys of Vim, Insert mode, in green)
            Assert.StartsWith(" INSERT  @ ", RowOf(canvas, 8));
            Assert.Equal(AsciiCanvas.CellColor.BrightGreen, canvas.GetCell(1, 8).Style.Background);
            Assert.Equal(AsciiCanvas.CellColor.BrightGreen, canvas.GetCell(0, 9).Style.Foreground);
            canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Escape));
            Assert.True(await Until(() => RowOf(canvas, 8).StartsWith(" NORMAL ", StringComparison.Ordinal)), RowsOf(canvas));
            Assert.Equal(AsciiCanvas.CellColor.BrightBlue, canvas.GetCell(1, 8).Style.Background);
            // (the cursor in the same colors: a blue block in Normal mode, a green bar in Insert mode)
            Assert.Equal((AsciiCanvas.CursorShape.Block, AsciiCanvas.CellColor.BrightBlue), (canvas.CursorShape, canvas.CursorColor));
            canvas.Input.Post(new AsciiCanvas.TextEvent("i"));
            Assert.True(await Until(() => RowOf(canvas, 8).StartsWith(" INSERT ", StringComparison.Ordinal)), RowsOf(canvas));
            Assert.Equal((AsciiCanvas.CursorShape.Bar, AsciiCanvas.CellColor.BrightGreen), (canvas.CursorShape, canvas.CursorColor));

            TypeLine(canvas, "echo typed");

            // (both waited for: the command shown and what it wrote are drawn one after the other)
            Assert.True(await Until(() => RowsOf(canvas).Contains("> echo typed") && RowsOf(canvas).Contains(" typed\n")),
                RowsOf(canvas));
            // (after the gutter, one blank column from the start: setting gutter)
            Assert.Equal(" typed", RowOf(canvas, RowIndexOf(canvas, "> echo typed") + 1));
            Assert.Equal(' ', (char)canvas.GetCell(0, RowIndexOf(canvas, "> echo typed")).Rune.Value);
            Assert.Equal(AsciiCanvas.CellColor.BrightGreen, canvas.GetCell(Shell.Gutter, RowIndexOf(canvas, "> echo typed")).Style.Foreground);
            Assert.True(await Until(() => RowOf(canvas, 9).EndsWith("work>", StringComparison.Ordinal)), RowsOf(canvas));
            Assert.Equal(new string('─', 150), RowOf(canvas, 7));

            TypeLine(canvas, "exit");
            // (exit ends the shell)
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
        });
    }

    [Fact]
    public async Task SplitWindow_ClosedWhileAQuestionWaits_ClosesAtOnce_AndNothingIsDone()
    {
        File.WriteAllText(In("work", "gone.md"), "x\n");
        await InTheWindow(100, 10, async (canvas, _, shell) =>
        {
            // (the host closes the window when Beeline asks it to: Exit)
            canvas.ExitRequested += canvas.Close;
            canvas.Input.Post(new AsciiCanvas.TextEvent("delete gone.md"));
            canvas.Input.Post(new AsciiCanvas.KeyEvent(AsciiCanvas.Key.Enter));
            Assert.True(await Until(() => RowsOf(canvas).Contains("to the trash?")), RowsOf(canvas));
            Assert.True(await Until(() => RowOf(canvas, 9).Contains("Yes", StringComparison.Ordinal)), RowsOf(canvas));

            // (the close button while the question waits: the window holds it, and the read of the answer takes it)
            Assert.True(canvas.InterceptClose);
            canvas.Input.Post(new AsciiCanvas.CloseRequestedEvent());

            await shell.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(canvas.Closed.IsCancellationRequested);
            Assert.True(File.Exists(In("work", "gone.md")));
        });
    }

    [Fact]
    public async Task SplitWindow_MadeLargerOrSmaller_KeepsThePromptAndTheLinesAboveItAtTheBottom()
    {
        Shell.InfoLine = Shell.DefaultInfoLine;
        Shell.Separator = true;
        await InTheWindow(150, 10, async (canvas, _, shell) =>
        {
            canvas.Resize(150, 14);

            Assert.True(await Until(() => RowOf(canvas, 13).EndsWith("work>", StringComparison.Ordinal) &&
                                          RowOf(canvas, 11) == new string('─', 150)), RowsOf(canvas));
            Assert.StartsWith(" INSERT  @ ", RowOf(canvas, 12));
            Assert.All(Enumerable.Range(7, 4), y => Assert.Equal(string.Empty, RowOf(canvas, y)));

            canvas.Resize(150, 8);

            Assert.True(await Until(() => RowOf(canvas, 7).EndsWith("work>", StringComparison.Ordinal) &&
                                          RowOf(canvas, 5) == new string('─', 150)), RowsOf(canvas));
            Assert.StartsWith(" INSERT  @ ", RowOf(canvas, 6));

            TypeLine(canvas, "exit");
            // (exit ends the shell)
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
        });
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public async Task SplitWindow_MadeAsLowAsTheLowerPart_WritesNoCommandOverTheSeparator(int rows)
    {
        (Shell.InfoLine, Shell.Separator, Shell.PathLine) = (Shell.DefaultInfoLine, true, false);
        await InTheWindow(60, 12, async (canvas, _, shell) =>
        {
            TypeLine(canvas, "echo one");
            Assert.True(await Until(() => RowsOf(canvas).Contains(" one\n")), RowsOf(canvas));

            canvas.Resize(60, rows);
            await Task.Delay(200);
            TypeLine(canvas, "echo two");
            Assert.True(await Until(() => canvas.ScrollbackCount > 0 && RowsOf(canvas).Contains("work>")), RowsOf(canvas));
            await Task.Delay(200);

            // (no row with the line across and text on it, in the view or in the scrollback)
            var scrolledBack = Enumerable.Range(1, canvas.ScrollbackCount).Select(offset =>
            {
                canvas.ScrollbackOffset = offset;
                return RowOf(canvas, 0);
            }).ToList();
            canvas.ScrollbackOffset = 0;
            Assert.All(scrolledBack, row => Assert.False(row.Contains('─') && row.Any(c => c is not ('─' or ' ')), row));
            TypeLine(canvas, "exit");
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
        });
    }

    [Theory]
    [InlineData(4, true, false)]
    [InlineData(4, false, false)]
    [InlineData(3, true, false)]
    [InlineData(1, true, false)]
    [InlineData(1, false, false)]
    [InlineData(2, true, true)]
    public async Task SplitWindow_MadeLowerThanTheLowerPart_AndHigherAgain_ShowsTheLowerPartOnce_AtTheBottom(int rows, bool waited, bool entered)
    {
        // (the separator, the info line, the path line and the prompt: a lower part of 4 rows)
        Shell.InfoLine = Shell.DefaultInfoLine;
        Shell.Separator = true;
        Shell.PathLine = true;
        await InTheWindow(60, 10, async (canvas, _, shell) =>
        {
            TypeLine(canvas, "echo one");
            TypeLine(canvas, "echo two");
            Assert.True(await Until(() => RowsOf(canvas).Contains(" two\n")), RowsOf(canvas));
            var separator = new string('─', 60);

            canvas.Resize(60, rows);
            // (made larger again before the shell has drawn the lower part for the small window, or after)
            if (waited) Assert.True(await Until(() => RowOf(canvas, rows - 1).EndsWith("work>", StringComparison.Ordinal)), RowsOf(canvas));
            // (a prompt shown in the low window: the lower part made as low as the window, and all of it back when it is
            // made higher, before the next prompt)
            if (entered)
            {
                TypeLine(canvas, "echo low");
                await Task.Delay(300);
            }

            canvas.Resize(60, 12);

            Assert.True(await Until(() => RowOf(canvas, 11).EndsWith("work>", StringComparison.Ordinal) &&
                                          RowOf(canvas, 8) == separator), RowsOf(canvas));
            Assert.StartsWith(" INSERT  @ ", RowOf(canvas, 9));
            Assert.EndsWith("work", RowOf(canvas, 10));
            // (no copy of the lower part in the upper part, nor in the scrollback)
            Assert.All(Enumerable.Range(0, 8), y =>
            {
                Assert.NotEqual(separator, RowOf(canvas, y));
                Assert.DoesNotContain("INSERT", RowOf(canvas, y));
                // (the path line and the prompt; a command shown after the prompt is text of the upper part)
                Assert.False(RowOf(canvas, y).EndsWith("work", StringComparison.Ordinal) ||
                             RowOf(canvas, y).EndsWith("work>", StringComparison.Ordinal), RowOf(canvas, y));
            });
            // (each row of the scrollback, at the top of the view scrolled back)
            var scrolledBack = Enumerable.Range(1, canvas.ScrollbackCount).Select(offset =>
            {
                canvas.ScrollbackOffset = offset;
                return RowOf(canvas, 0);
            }).ToList();
            canvas.ScrollbackOffset = 0;
            Assert.All(scrolledBack, row =>
            {
                Assert.NotEqual(separator, row);
                Assert.DoesNotContain("INSERT", row);
                Assert.False(row.EndsWith("work", StringComparison.Ordinal) || row.EndsWith("work>", StringComparison.Ordinal), row);
            });

            TypeLine(canvas, "exit");
            // (exit ends the shell)
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
        });
    }

    [Fact]
    public async Task SplitWindow_MadeNarrower_AndWiderAgain_ShowsThePathLineAtTheWidth_BeforeTheNextPrompt()
    {
        Shell.PathLine = true;
        await InTheWindow(200, 10, async (canvas, _, shell) =>
        {
            var whole = RowOf(canvas, 8);
            Assert.EndsWith("work", whole);
            Assert.True(TextMetrics.WidthOf(whole) > 24, whole);

            // (cut at the start, so the folder you are in stays)
            canvas.Resize(24, 10);
            Assert.True(await Until(() => RowOf(canvas, 8) == ShellSession.PathLineOf(whole, 24)), RowOf(canvas, 8));
            Assert.StartsWith("...", RowOf(canvas, 8));
            canvas.Resize(200, 10);
            Assert.True(await Until(() => RowOf(canvas, 8) == whole), RowOf(canvas, 8));

            TypeLine(canvas, "exit");
            await shell.WaitAsync(TimeSpan.FromSeconds(10));
        });
    }

    // Waits (at most 20 seconds, for a busy computer) for what the shell in the window shows
    private static async Task<bool> Until(Func<bool> shown)
    {
        for (var i = 0; i < 2000; i++)
        {
            if (shown()) return true;
            await Task.Delay(10);
        }

        return shown();
    }

    // A row as the window shows it (the frame presented last)
    private static string RowOf(AsciiCanvas.CellCanvas canvas, int y)
    {
        var frame = new AsciiCanvas.CellGrid(1, 1);
        canvas.CopyFrame(frame);
        var text = new System.Text.StringBuilder();
        for (var x = 0; x < frame.Columns; x++)
        {
            var rune = frame[x, y].Rune;
            text.Append(rune.Value == 0 ? " " : rune.ToString());
        }

        return text.ToString().TrimEnd();
    }

    private static string RowsOf(AsciiCanvas.CellCanvas canvas) =>
        string.Join("\n", Enumerable.Range(0, canvas.Rows).Select(y => y + ": " + RowOf(canvas, y)));

    private static int RowIndexOf(AsciiCanvas.CellCanvas canvas, string text) =>
        Enumerable.Range(0, canvas.Rows).First(y => RowOf(canvas, y).Contains(text, StringComparison.Ordinal));
}
