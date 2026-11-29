using AsciiCanvas;

namespace Beeline.Tests;

/// <summary>
/// Random peeks in a real window (a canvas without a host): the rows counted are the rows written, a peek fits the window
/// and waits for no key, and $peek is the lines shown. The sessions are the same in each run (the number is the seed)
/// </summary>
[Collection("Static state")]
public sealed class PeekFuzzTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "beeline-fuzz-" + Guid.NewGuid().ToString("N"));

    public PeekFuzzTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "work"));
        FileIo.DataDirectoryOverride = Path.Combine(_directory, "data");
        PeekMarks.FilePathOverride = Path.Combine(_directory, "data", PeekMarks.FileName);
        ShellRegisters.FilePathOverride = Path.Combine(_directory, "data", "registers.txt");
        ShellHistory.FilePathOverride = Path.Combine(_directory, "data", ShellHistory.FileName);
        FileHistory.FilePathOverride = Path.Combine(_directory, "data", "history.txt");
    }

    public void Dispose()
    {
        FileIo.ApplyDefaultSettings();
        FileIo.DataDirectoryOverride = null;
        PeekMarks.FilePathOverride = null;
        PeekMarks.Clear();
        ShellRegisters.FilePathOverride = null;
        ShellRegisters.Clear();
        ShellRegisters.Peek = null;
        ShellRegisters.Out = null;
        ShellHistory.FilePathOverride = null;
        ShellHistory.Reset();
        CommandHistory.Clear();
        FileHistory.FilePathOverride = null;
        FileHistory.Parse(string.Empty);
        Directory.Delete(_directory, true);
    }

    private static readonly string[] Commands =
    [
        "+", "-", "++", "--", "peek top", "peek middle", "peek bottom", "peek 50%", "/storm", "/", "?", "", "",
        "peek = 7", "peek += 2", "peek -= 3", "peek =", "peek save", "peek back", ".", "peek -w", "peek -n", "peek +5"
    ];

    private static string Piece(Random random) => random.Next(16) switch
    {
        0 => "\t",
        1 => "漢字",
        2 => "é",
        3 => "\U0001F468‍\U0001F469‍\U0001F467",
        4 => "​",
        5 => "❤️",
        6 => "\U0001F1E9\U0001F1F0",
        7 => "नि",
        8 => "\u0001",
        9 => "　",
        10 => " ",
        11 => new string('x', random.Next(1, 200)),
        12 => "storm ",
        _ => "word "
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void APeek_FitsTheWindow_AndIsCountedAsItIsWritten(int part)
    {
        for (var i = 0; i < 25; i++)
        {
            var seed = part * 1000 + i;
            var problem = Session(seed);
            Assert.True(problem is null, "Seed " + seed + ": " + problem);
        }
    }

    // What went wrong in the session of a seed, or null
    private string? Session(int seed)
    {
        var random = new Random(seed);
        FileIo.ApplyDefaultSettings();
        (Shell.StartBuffer, Shell.Logo, Shell.InfoLine, Shell.PathLine, Shell.Gutter) = (false, false, [], false, 0);
        (int Width, int Height) size = (random.Next(12, 101), random.Next(8, 41));
        (Shell.PeekLinesAuto, Shell.PeekLines) = random.Next(2) == 0 ? (true, 15) : (false, random.Next(1, 45));
        (Shell.Markers, Shell.PeekNumbers, Shell.PeekWrap) = (random.Next(4) > 0, random.Next(3) > 0, random.Next(3) > 0);
        (Shell.PeekBarShown, Shell.PeekEnter, Shell.Paging) = (random.Next(4) > 0, true, true);
        var count = random.Next(10) == 0 ? random.Next(95, 1100) : random.Next(1, 60);
        var file = Path.Combine(_directory, "work", "f.md");
        File.WriteAllText(file, string.Concat(Enumerable.Range(1, count).Select(n =>
            "L" + n + " " + string.Concat(Enumerable.Range(0, random.Next(0, 12)).Select(_ => Piece(random))) + "\n")));
        var lines = ShellSession.LinesOfText(TextFile.Load(file).Text);
        var script = string.Join('\n', Enumerable.Range(0, 20).Select(_ => Commands[random.Next(Commands.Length)]).Prepend("peek f.md")) + "\n";

        using var canvas = new CellCanvas(size.Width, 150);
        var window = new SplitWindow(canvas);
        window.Output.AutoPresent = false;
        List<StyledLine> shown = [];
        List<string> commands = [];
        string? problem = null;
        // (the row a page starts at: after the pause before a peek)
        var top = 0;
        var command = string.Empty;
        var session = new ShellSession(new StringReader(script), window.Output.Out, new StringWriter(),
            Path.Combine(_directory, "work"), true)
        {
            WindowSize = () => size,
            ReadKey = () =>
            {
                // (before the first line of a peek: little room was left below a message, and it gets a page for itself)
                if (shown.Count > 0) Tell("a pause");
                top = window.Output.CursorRow;
                return new ConsoleKeyInfo(' ', ConsoleKey.Spacebar, false, false, false);
            },
            PromptOutput = new StringWriter(),
            ShowPromptLines = _ => { },
            ShowTyped = line => command = line.Split("> ", 2)[^1],
            ShowStyledLine = line =>
            {
                var row = window.Output.CursorRow;
                window.ShowStyledLine(line);
                var written = window.Output.CursorRow - row;
                var counted = line.RowCount(size.Width, Shell.PeekWrap);
                if (written != counted) Tell("counted " + counted + " rows, written " + written);
                if (line.Bar.Length > 0 && line.Bar.Length != (Shell.PeekWrap ? counted : 1)) Tell("the bar is as long as " + line.Bar.Length + " rows");
                if (line.Styles is { } styles && styles.Length != line.Text.Length - line.TextStart) Tell("the styles do not fit");
                shown.Add(line);
            },
            AroundCommand = run =>
            {
                window.Output.Clear();
                shown.Clear();
                top = 0;
                commands.Add(command);
                var going = run();
                var numbers = shown.Count(line => line.TextStart > 0);
                if (numbers > 0 && window.Output.CursorRow - top > size.Height - 1) Tell("more rows than the window has");
                if (numbers > 0 && command != "peek save")
                {
                    var kept = ShellRegisters.Peek!.Split('\n');
                    if (kept.Length != numbers) Tell("$peek has " + kept.Length + " lines, " + numbers + " are shown");
                    if (!lines.Any(line => line == kept[0])) Tell("$peek is not of the file");
                }

                command = string.Empty;
                return going;
            }
        };
        Shell.Run(session);
        return problem;

        void Tell(string what) => problem ??= what + " (" + size + ", auto " + Shell.PeekLinesAuto + " " + Shell.PeekLines + ", wrap " +
            Shell.PeekWrap + ", numbers " + Shell.PeekNumbers + ", markers " + Shell.Markers + ", " + count + " lines) after " +
            string.Join(" | ", commands);
    }
}
