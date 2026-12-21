namespace Beeline.Tests;

[Collection("Static state")]
public class SettingsTests : IDisposable
{
    private readonly string _originalDirectory = Directory.GetCurrentDirectory();

    private readonly string _workDirectory =
        Path.Combine(Path.GetTempPath(), "beeline-tests-" + Guid.NewGuid().ToString("N"));

    private string SettingsFile => Path.Combine(_workDirectory, "data", "settings.ini");

    // A settings file as written by Marbles v1.0.1.x, including the key mapping and the data file that no longer
    // exist
    private const string LegacySettings = @"; Last modified 2024-03-15 09:55:06
[SETTINGS]

; DIMENSIONS
linewidth=100
linecount=30

; KEY MAPPING
kbtrigger=W
kbsave=E
kbsavexit=Q
kbrepeat=K
kbnxtword=L
kbpreword=N
kbselect=O

; OPTIONAL

; STYLING
asciistyle=1
logo=7
logotxt=a=b text
(clpreset)=5
color1=2
color2=4
color3=1
color4=14
color5=12
color6=14
color7=12
color8=0
color9=10
color10=15
color11=4
color12=0

; FILES
subdir=
file=notes.mbls
backup=
";

    public SettingsTests()
    {
        Directory.CreateDirectory(Path.Combine(_workDirectory, "data"));
        Directory.SetCurrentDirectory(_workDirectory);
        // (the data directory of the test, also before a settings file is in it)
        FileIo.DataDirectoryOverride = Path.Combine(_workDirectory, "data");
        Init.UsingDefaultSettings = false;
    }

    public void Dispose()
    {
        FileIo.ApplyDefaultSettings();
        FileIo.DataDirectoryOverride = null;
        Directory.SetCurrentDirectory(_originalDirectory);
        Directory.Delete(_workDirectory, true);
    }

    [Fact]
    public void ASettingThatIsInTheFileTwice_IsChangedWhereItIsTaken()
    {
        FileIo.SaveSettings();
        var path = SettingsFile;
        File.AppendAllText(path, "peekstep=3\n");
        FileIo.SaveSettingValues([("peekstep", "7")]);
        Assert.Equal("7", FileIo.ParseSettings(File.ReadAllText(path))["peekstep"]);
    }

    [Theory]
    [InlineData("peekstep = 5\n")]
    [InlineData("PEEKSTEP=5\n")]
    [InlineData("peekstep=4\n  peekstep  =5\n")]
    [InlineData("peekstep=5\n;peekstep=6\n")]
    public void ASettingWrittenWithBlanks_IsChangedWhereItIsTaken(string lines)
    {
        FileIo.SaveSettings();
        File.AppendAllText(SettingsFile, lines);
        FileIo.SaveSettingValues([("peekstep", "7")]);
        var text = File.ReadAllText(SettingsFile);
        Assert.Equal("7", FileIo.ParseSettings(text)["peekstep"]);
        Assert.Equal(lines.Contains(';'), text.Contains(";peekstep=6", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("frame=canvas\nframestyle=line\n", "canvas", "line", true)]
    [InlineData("frame=canvas\nframetitle=false\n", "canvas", Shell.DefaultFrameStyle, false)]
    [InlineData("frame=nonsense\nframestyle=nonsense\nframetitle=nonsense\n", Shell.DefaultFrame, Shell.DefaultFrameStyle, true)]
    [InlineData("", Shell.DefaultFrame, Shell.DefaultFrameStyle, true)]
    public void TheFrame_IsReadBeforeTheWindowOpens(string settings, string frame, string style, bool title)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, settings);
        Assert.Equal((frame, style, title), FileIo.WindowFrame());
    }

    [Fact]
    public void ASettingsFileThatCannotBeRead_IsKeptAsACopy_BeforeItIsWritten()
    {
        File.WriteAllText(SettingsFile, LegacySettings);
        // Held open by another program (a sync client) while Beeline starts
        using (new FileStream(SettingsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(FileIo.LoadSettings());
        }

        Assert.Equal(DialogText.Success, FileIo.WriteSettingsFile("linewidth=90"));
        Assert.Equal(LegacySettings, File.ReadAllText(SettingsFile + FileIo.UnreadSettingsExtension));
        Assert.Equal("linewidth=90", File.ReadAllText(SettingsFile));
        // Only the first time: the copy is not replaced by the settings written since
        Assert.Equal(DialogText.Success, FileIo.WriteSettingsFile("linewidth=95"));
        Assert.Equal(LegacySettings, File.ReadAllText(SettingsFile + FileIo.UnreadSettingsExtension));
    }

    [Fact]
    public void ANumberInOtherDigits_IsNotASetting()
    {
        // Arabic-Indic digits are digits to \d, but not to a number of a setting
        File.WriteAllText(SettingsFile, "[SETTINGS]\npeeklines=٨٠\npeekstep=3\n");
        Assert.True(FileIo.LoadSettings());
        Assert.Equal(Shell.DefaultPeekLines, Shell.PeekLines);
        Assert.Equal(3, Shell.PeekStep);
    }

    [Fact]
    public void ParseSettings_SplitsOnLineBreaksOnly()
    {
        // (a path on Linux can hold a form feed or a line separator: it is kept whole)
        var settings = FileIo.ParseSettings("lastfile=/home/a/x\fy\u2028z.md\r\npaging=false\rpeeklines=9\n");
        Assert.Equal("/home/a/x\fy\u2028z.md", settings["lastfile"]);
        Assert.Equal("false", settings["paging"]);
        Assert.Equal("9", settings["peeklines"]);
    }

    [Fact]
    public void SettingsFromEarlierVersions_AreLoaded_AndTheirUnknownNamesSkipped()
    {
        File.WriteAllText(SettingsFile, LegacySettings + "\npeeklines=30\n");

        Assert.True(FileIo.LoadSettings());
        Assert.False(Init.UsingDefaultSettings);
        Assert.Equal((false, 30), (Shell.PeekLinesAuto, Shell.PeekLines));
    }

    [Fact]
    public void TheProjectsFolderOfEarlierVersions_IsLeftOut()
    {
        // projectsdir and projectsask are no longer settings: read without them, and not written again
        File.WriteAllText(SettingsFile, LegacySettings + "\nprojectsdir=" + _workDirectory + "\nprojectsask=true\n");
        Assert.True(FileIo.LoadSettings());
        FileIo.SaveSettings();
        var saved = FileIo.ParseSettings(File.ReadAllText(SettingsFile));
        Assert.False(saved.ContainsKey("projectsdir"));
        Assert.False(saved.ContainsKey("projectsask"));
    }

    [Fact]
    public void TheInvertedSeparatorInfoLineAndPathLine_AreLoadedAndSaved()
    {
        try
        {
            File.WriteAllText(SettingsFile, LegacySettings + "\nseparatorinvert=true\ninfolineinvert=true\npathlineinvert=true\n");
            Assert.True(FileIo.LoadSettings());
            Assert.True(Shell.SeparatorInvert);
            Assert.True(Shell.InfoLineInvert);
            Assert.True(Shell.PathLineInvert);
            FileIo.SaveSettings();
            var saved = FileIo.ParseSettings(File.ReadAllText(SettingsFile));
            Assert.Equal(("true", "true", "true"), (saved["separatorinvert"], saved["infolineinvert"], saved["pathlineinvert"]));
            // (off unless turned on)
            File.WriteAllText(SettingsFile, LegacySettings + "\nseparatorinvert=yes\n");
            Assert.True(FileIo.LoadSettings());
            Assert.False(Shell.SeparatorInvert);
            Assert.False(Shell.InfoLineInvert);
            Assert.False(Shell.PathLineInvert);
        }
        finally
        {
            (Shell.SeparatorInvert, Shell.InfoLineInvert, Shell.PathLineInvert) = (false, false, false);
        }
    }

    [Fact]
    public void TheKindOfNewFiles_IsLoadedAndSaved()
    {
        File.WriteAllText(SettingsFile, LegacySettings + "\nfiletype=txt\n");
        Assert.True(FileIo.LoadSettings());
        Assert.Equal(".txt", FileOperations.DefaultExtension);
        FileIo.SaveSettings();
        var saved = FileIo.ParseSettings(File.ReadAllText(SettingsFile));
        Assert.Equal("txt", saved["filetype"]);
        // Not a kind of the list: Markdown
        File.WriteAllText(SettingsFile, LegacySettings + "\nfiletype=docx\n");
        Assert.True(FileIo.LoadSettings());
        Assert.Equal(".md", FileOperations.DefaultExtension);
        FileOperations.DefaultExtension = ".html";
        FileIo.ApplyDefaultSettings();
        Assert.Equal(".md", FileOperations.DefaultExtension);
    }

    [Fact]
    public void Clipboard_IsOnUnlessTurnedOff_AndTheOldNameOsc52IsRead_AndSavedAsClipboard()
    {
        File.WriteAllText(SettingsFile, LegacySettings + "\nclipboard=false\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(SystemClipboard.UseClipboard);
        // (a file of Beeline 0.3 and before: osc52, kept when the file has no clipboard line, and saved as clipboard)
        File.WriteAllText(SettingsFile, LegacySettings + "\nosc52=false\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(SystemClipboard.UseClipboard);
        FileIo.SaveSettings();
        var saved = FileIo.ParseSettings(File.ReadAllText(SettingsFile));
        Assert.Equal("false", saved["clipboard"]);
        Assert.False(saved.ContainsKey("osc52"));
        // (clipboard wins over an osc52 left in the file)
        File.WriteAllText(SettingsFile, LegacySettings + "\nosc52=false\nclipboard=true\n");
        Assert.True(FileIo.LoadSettings());
        Assert.True(SystemClipboard.UseClipboard);
    }

    [Fact]
    public void DeleteToTrash_IsOnUnlessTurnedOff_AndSaved()
    {
        File.WriteAllText(SettingsFile, LegacySettings);
        Assert.True(FileIo.LoadSettings());
        Assert.True(FileOperations.DeleteToTrash);
        File.WriteAllText(SettingsFile, LegacySettings + "\ndeletetotrash=false\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(FileOperations.DeleteToTrash);
        FileIo.SaveSettings();
        Assert.Equal("false", FileIo.ParseSettings(File.ReadAllText(SettingsFile))["deletetotrash"]);
        FileIo.ApplyDefaultSettings();
        Assert.True(FileOperations.DeleteToTrash);
    }

    [Fact]
    public void SavedSettings_AreThoseOfTheShell_AndLoadAgain()
    {
        File.WriteAllText(SettingsFile, LegacySettings);
        FileIo.LoadSettings();
        FileIo.SaveSettings();

        var saved = File.ReadAllText(SettingsFile);
        // (no setting of the old key mapping: their names started with "kb")
        Assert.DoesNotContain(saved.Split('\n'), line => line.StartsWith("kb", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("KEY MAPPING", saved);
        var settings = FileIo.ParseSettings(saved);
        // The settings of the full screen of Blyant, and of the data files of Marbles, are gone
        foreach (var gone in new[] { "linewidth", "linecount", "autosize", "logo", "logotxt", "startshell",
                     "file", "subdir", "favoritelist", "modulejump", "indent", "clipboardyank" })
        {
            Assert.False(settings.ContainsKey(gone), gone);
        }

        Assert.Equal(64, settings.Count);
        Assert.Equal("en", settings["language"]);
        // (spelllang of Blyant is a setting of Beeline too: the languages of spell)
        Assert.Equal("en", settings["spelllang"]);
        Assert.Equal("md", settings["filetype"]);
        Assert.Equal("system", settings["newlineendings"]);
        Assert.Equal("true", settings["deletetotrash"]);
        Assert.Equal("true", settings["clipboard"]);
        Assert.Equal("false", settings["pastebin"]);
        Assert.Equal("false", settings["pastebinappend"]);
        Assert.Equal("paste-bin.txt", settings["pastebinfile"]);
        // A long output is paged unless that is turned off
        Assert.Equal("true", settings["paging"]);
        // Tab completes unless that is turned off
        Assert.Equal("true", settings["completion"]);
        // Tab offers the files changed last first unless that is turned off
        Assert.Equal("true", settings["recentfirst"]);
        // The window of a peek is shown again after a change to its file only when that is turned on
        Assert.Equal("false", settings["autopeek"]);
        // peek and words show the lines between markers unless that is turned off, and peek shows 15 lines
        Assert.Equal("true", settings["markers"]);
        // peek shows the numbers of the lines unless that is turned off
        Assert.Equal("true", settings["peeknumbers"]);
        // The short prompt unless it is turned off; the info line and the path line when they are turned on
        Assert.Equal("false", settings["infoline"]);
        Assert.Equal("short", settings["prompt"]);
        Assert.Equal("false", settings["pathline"]);
        // The line across above them when it is turned on
        Assert.Equal("false", settings["separator"]);
        Assert.Equal("true", settings["listline"]);
        // (not inverted unless that is turned on)
        Assert.Equal("false", settings["separatorinvert"]);
        Assert.Equal("false", settings["infolineinvert"]);
        Assert.Equal("false", settings["pathlineinvert"]);
        // (the prompt at the bottom unless prompttop is turned on)
        Assert.Equal("false", settings["prompttop"]);
        Assert.Equal("true", settings["peekbar"]);
        Assert.Equal("true", settings["peekcarets"]);
        // An empty buffer made at the start unless that is turned off
        Assert.Equal("true", settings["startbuffer"]);
        Assert.Equal("auto", settings["peeklines"]);
        // Beeline starts with the splash screen unless that is turned off
        Assert.Equal("true", settings["splash"]);
        // peek + moves 1 line, and ++ 5, unless set otherwise
        Assert.Equal("1", settings["peekstep"]);
        Assert.Equal("5", settings["peekbigstep"]);
        // Enter after a peek moves the window on, 2 lines, unless set otherwise
        Assert.Equal("true", settings["peekenter"]);
        Assert.Equal("2", settings["enterstep"]);
        // Tab in input puts in blanks to tab stops 4 apart, and a tab of a file is shown so, unless set otherwise
        Assert.Equal("4", settings["tabspaces"]);
        // undo goes back through 50 changes unless set otherwise
        Assert.Equal("50", settings["undosteps"]);
        // The last 50 commands typed are kept in commandhistory.txt unless set otherwise
        Assert.Equal("50", settings["commandhistory"]);
        // Beeline starts in the directory it is started in, unless another is set
        Assert.Equal(string.Empty, settings["startdir"]);
        Assert.Equal(string.Empty, settings["lastdir"]);
        Assert.Equal(string.Empty, settings["lastfile"]);
        Assert.Equal(string.Empty, settings["lastline"]);
        // The window colors the lines of a peek by the kind of file, and breaks a long line at a blank
        Assert.Equal("true", settings["syntaxcolors"]);
        Assert.Equal("true", settings["peekwrap"]);
        // The line typed has the editing keys alone unless editmode is vim
        Assert.Equal("plain", settings["editmode"]);
        // The frame of the operating system, and a box when the frame is drawn in the cells
        Assert.Equal("system", settings["frame"]);
        Assert.Equal("box", settings["framestyle"]);
        // The font of the window at 18 points unless set otherwise
        Assert.Equal("18", settings["fontsize"]);
        // The first of the fonts built in, Cascadia Mono, unless set otherwise
        Assert.Equal("1", settings["font"]);
        // One blank column at the left of what the commands show unless set otherwise
        Assert.Equal("1", settings["gutter"]);
        // 1000 rows kept to scroll back to unless set otherwise
        Assert.Equal("1000", settings["scrollback"]);
        // The window opens with 100 columns and 32 rows unless set otherwise
        Assert.Equal("100", settings["columns"]);
        Assert.Equal("32", settings["rows"]);
        // The cursor blue in Normal mode and green in Insert mode unless set otherwise
        Assert.Equal("blue", settings["cursornormal"]);
        Assert.Equal("green", settings["cursorinsert"]);
        // The cursor of Insert mode fills the whole cell unless set otherwise
        Assert.Equal("full", settings["cursorbar"]);
        // The window in the colors of the scheme, not in one tone, unless set otherwise
        Assert.Equal("off", settings["monochrome"]);
        // The cursor blinks unless set otherwise
        Assert.Equal("true", settings["cursorblink"]);
        // The colors of Windows Terminal unless set otherwise
        Assert.Equal("classic", settings["colorscheme"]);
        // No texture unless it is turned on; when on, in gray, strength 7, fading out over 60 % of the width, dithered, behind all rows
        Assert.Equal("false", settings["texture"]);
        Assert.Equal("gray", settings["texturecolor"]);
        Assert.Equal("7", settings["texturestrength"]);
        Assert.Equal("60", settings["texturefade"]);
        Assert.Equal("true", settings["texturedither"]);
        Assert.Equal("all", settings["texturerows"]);

        Shell.PeekLines = 3;
        Assert.True(FileIo.LoadSettings());
        Assert.Equal(15, Shell.PeekLines);
    }

    [Fact]
    public void SettingsCanBeInAnyOrder_AndMissingOnesGetDefaults()
    {
        File.WriteAllText(SettingsFile, "# comment\nmarkers=false\n\nnot a setting\nPEEKSTEP=4\npeeklines=nonsense\ntabspaces=9\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(Shell.Markers);
        Assert.Equal(4, Shell.PeekStep);
        Assert.Equal((true, Shell.DefaultPeekLines), (Shell.PeekLinesAuto, Shell.PeekLines));
        // (tabspaces is 1 to 8)
        Assert.Equal(Shell.DefaultTabSpaces, Shell.TabSpaces);
    }

    [Fact]
    public void MissingSettingsFile_UsesDefaults()
    {
        Assert.True(FileIo.LoadSettings());
        Assert.True(Init.UsingDefaultSettings);
    }

    // Guide-to-settings-file.md has a row for each setting Beeline writes, and no row for one it does not
    [Fact]
    public void TheGuideToTheSettingsFile_HasARowForEverySetting()
    {
        var guide = File.ReadAllText(Path.Combine(TestPaths.Root, "Guide-to-settings-file.md"));
        var documented = System.Text.RegularExpressions.Regex.Matches(guide, @"^\| `([a-z0-9]+)` \|",
            System.Text.RegularExpressions.RegexOptions.Multiline).Select(match => match.Groups[1].Value).ToList();
        var written = FileIo.ParseSettings(FileIo.SettingsText()).Keys.ToList();
        Assert.Equal(documented.Count, documented.Distinct().Count());
        Assert.Empty(written.Except(documented));
        Assert.Empty(documented.Except(written));
    }

    // A setting added is in a look, in a preset saved, or in none: this list says which, so it is decided for a new one
    [Fact]
    public void EverySetting_IsInALook_InAPresetSaved_OrInNone()
    {
        string[] saved =
        [
            "language", "spelllang", "filetype", "newlineendings", "deletetotrash", "clipboard", "pastebin", "pastebinappend",
            "pastebinfile", "paging", "completion", "recentfirst", "autopeek", "infoline", "infolineinvert", "separator", "separatorinvert", "listline",
            "prompt", "pathline", "pathlineinvert", "prompttop", "startbuffer", "markers", "peeknumbers", "splash", "peeklines", "peekstep",
            "peekbigstep", "peekenter", "enterstep", "tabspaces", "undosteps", "commandhistory", "startdir", "columns",
            "rows", "gutter", "scrollback", "syntaxcolors", "peekwrap", "peekbar", "peekcarets", "editmode", "cursorblink", "monochrome"
        ];
        string[] all = [.. saved, .. Presets.Look, .. Presets.NotSaved];
        Assert.Equal(all.Order(StringComparer.Ordinal), FileIo.ParseSettings(FileIo.SettingsText()).Keys.Order(StringComparer.Ordinal));
        // The built-in presets have the settings of a look, all of them and no other
        foreach (var preset in Presets.All())
        {
            Assert.Null(preset.Path);
            Assert.Equal(Presets.Look.Order(StringComparer.Ordinal), Presets.Read(preset, out _)!.Keys.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Beeline_StartsPlain_AndTrueTurnsOnEachPart()
    {
        // No line across, no info line, no texture, and the usual keys on the line typed
        FileIo.ApplyDefaultSettings();
        Assert.False(Shell.Separator);
        Assert.Empty(Shell.InfoLine);
        Assert.False(WindowTexture.On);
        Assert.Equal(Shell.PlainEditMode, Shell.EditMode);

        // A settings file without them starts plain too; one with them turns each on (infoline true: @ line * ~ grab split)
        File.WriteAllText(SettingsFile, "[SETTINGS]\nfontsize=18\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(Shell.Separator);
        Assert.Empty(Shell.InfoLine);
        File.WriteAllText(SettingsFile, "[SETTINGS]\nseparator=true\ninfoline=true\ntexture=true\neditmode=vim\n");
        Assert.True(FileIo.LoadSettings());
        Assert.True(Shell.Separator);
        Assert.Equal(["@", "line", "*", "~", "grab", "split"], Shell.InfoLine);
        Assert.True(WindowTexture.On);
        Assert.Equal(Shell.VimEditMode, Shell.EditMode);
    }

    [Fact]
    public void TextureSettings_AreRead_AndValuesTheyCannotHaveGetDefaults()
    {
        File.WriteAllText(SettingsFile, "[SETTINGS]\ntexture=false\ntexturecolor=AMBER\ntexturestrength=3\ntexturefade=100\n" +
            "texturedither=false\ntexturerows=upper\n");
        Assert.True(FileIo.LoadSettings());
        Assert.False(WindowTexture.On);
        Assert.Null(WindowTexture.Current());
        Assert.Equal("amber", WindowTexture.Color);
        Assert.Equal(3, WindowTexture.Strength);
        Assert.Equal(100, WindowTexture.Fade);
        Assert.False(WindowTexture.Dither);
        Assert.Equal("upper", WindowTexture.Rows);

        File.WriteAllText(SettingsFile, "[SETTINGS]\ntexture=true\ntexturecolor=plaid\ntexturestrength=9\ntexturefade=5\ntexturerows=some\n");
        Assert.True(FileIo.LoadSettings());
        var texture = WindowTexture.Current();
        Assert.NotNull(texture);
        Assert.Equal(0xFFFFFFu, texture.Tint);
        Assert.Equal(WindowTexture.DefaultStrength, texture.Strength);
        Assert.Equal(WindowTexture.DefaultFade, texture.Fade);
        Assert.True(texture.Dither);
        Assert.True(texture.CoverPinnedRows);
    }

    [Theory]
    [InlineData("gray")]
    [InlineData("green")]
    [InlineData("amber")]
    [InlineData("blue")]
    [InlineData("darkblue")]
    [InlineData("purple")]
    [InlineData("magenta")]
    [InlineData("pink")]
    [InlineData("red")]
    [InlineData("teal")]
    [InlineData("cyan")]
    [InlineData("aurora")]
    [InlineData("ocean")]
    [InlineData("sunset")]
    [InlineData("ember")]
    [InlineData("frost")]
    public void TextureColor_EveryNamedColor_IsTaken(string name)
    {
        Assert.Equal(name, WindowTexture.ParseColor(" " + name.ToUpperInvariant() + " "));
        Assert.Contains(name, WindowTexture.Names);
    }

    [Fact]
    public void TextureColor_AMix_GivesTheTextureTwoTints()
    {
        (WindowTexture.On, WindowTexture.Color) = (true, "aurora");
        try
        {
            var texture = WindowTexture.Current()!;

            Assert.Equal(0x33FF66u, texture.Tint);
            Assert.Equal(0x9955FFu, texture.SecondTint);
            WindowTexture.Color = "cyan";
            Assert.Null(WindowTexture.Current()!.SecondTint);
        }
        finally
        {
            WindowTexture.SetDefaults();
        }
    }

    [Theory]
    [InlineData("22", 22)]
    [InlineData(" 8 ", 8)]
    [InlineData("40", 40)]
    [InlineData("7", Shell.DefaultFontSize)]
    [InlineData("41", Shell.DefaultFontSize)]
    [InlineData("big", Shell.DefaultFontSize)]
    [InlineData("", Shell.DefaultFontSize)]
    public void FontSize_IsAWholeNumberFrom8To40_ElseTheDefault(string value, int size)
    {
        Assert.Equal(size, Shell.ParseFontSize(value));
    }

    [Theory]
    [InlineData("canvas", "BOX", "canvas", "box")]
    [InlineData(" Canvas ", "line", "canvas", "line")]
    [InlineData("system", "bar", "system", "bar")]
    [InlineData("other", "round", "system", "box")]
    [InlineData("", "", "system", "box")]
    public void Frame_IsSystemOrCanvas_AndTheStyleBoxBarOrLine(string frame, string style, string parsedFrame, string parsedStyle)
    {
        Assert.Equal(parsedFrame, Shell.ParseFrame(frame));
        Assert.Equal(parsedStyle, Shell.ParseFrameStyle(style));
    }

    [Fact]
    public void FrameOf_GivesTheFrameDrawnInTheCells_OnlyForCanvas()
    {
        Assert.Null(SplitWindow.FrameOf("system", "box", ColorSchemes.All[0]));
        Assert.Equal(AsciiCanvas.CellFrameStyle.Box, SplitWindow.FrameOf("canvas", "box", ColorSchemes.All[0])?.Style);
        Assert.Equal(AsciiCanvas.CellFrameStyle.Bar, SplitWindow.FrameOf("canvas", "bar", ColorSchemes.All[0])?.Style);
        Assert.Equal(AsciiCanvas.CellFrameStyle.Line, SplitWindow.FrameOf("canvas", "line", ColorSchemes.All[0])?.Style);
    }

    [Theory]
    [InlineData("1", 1, "JetBrains Mono")]
    [InlineData(" 2 ", 2, "Cascadia Mono")]
    [InlineData("3", 1, "JetBrains Mono")]
    [InlineData("", 1, "JetBrains Mono")]
    public void Font_IsOneOrTwo_ElseJetBrainsMono(string value, int font, string name)
    {
        Assert.Equal(font, Shell.ParseFont(value));
        Assert.Equal(name, Shell.FontName(Shell.ParseFont(value)));
    }

    [Theory]
    [InlineData("120", "40", 120, 40)]
    [InlineData("40", "10", 40, 10)]
    [InlineData("400", "200", 400, 200)]
    [InlineData("39", "9", Shell.DefaultColumns, Shell.DefaultRows)]
    [InlineData("401", "201", Shell.DefaultColumns, Shell.DefaultRows)]
    [InlineData("wide", "", Shell.DefaultColumns, Shell.DefaultRows)]
    public void ColumnsAndRows_AreWholeNumbersInTheirRange_ElseTheDefaults(string columns, string rows, int expectedColumns, int expectedRows)
    {
        Assert.Equal((expectedColumns, expectedRows), (Shell.ParseColumns(columns), Shell.ParseRows(rows)));
    }

    [Fact]
    public void WindowScheme_IsReadFromTheSettingsFile_BeforeTheWindowOpens()
    {
        File.WriteAllText(SettingsFile, "[SETTINGS]\ncolorscheme=AYU\n");

        Assert.Equal("ayu", FileIo.WindowScheme().Name);
        File.Delete(SettingsFile);
        Assert.Equal("classic", FileIo.WindowScheme().Name);
    }

    [Fact]
    public void WindowSize_IsReadFromTheSettingsFile_BeforeTheWindowOpens()
    {
        File.WriteAllText(SettingsFile, "[SETTINGS]\ncolumns=120\nrows=40\nfontsize=22\n");

        Assert.Equal((120, 40, 22, 1), FileIo.WindowSize());
        File.Delete(SettingsFile);
        Assert.Equal((Shell.DefaultColumns, Shell.DefaultRows, Shell.DefaultFontSize, Shell.DefaultFont), FileIo.WindowSize());
    }

    [Theory]
    [InlineData("5000", 5000)]
    [InlineData("0", 0)]
    [InlineData("10000", 10000)]
    [InlineData("10001", Shell.DefaultScrollback)]
    [InlineData("-1", Shell.DefaultScrollback)]
    [InlineData("lots", Shell.DefaultScrollback)]
    public void Scrollback_IsAWholeNumberFrom0To10000_ElseTheDefault(string value, int rows)
    {
        Assert.Equal(rows, Shell.ParseScrollback(value));
    }
}
