using System.Text.RegularExpressions;

namespace Beeline.Tests;

/// <summary>
/// Beeline runs in a window of its own (AsciiCanvas), not in a terminal: the shell writes on the lines of the
/// window and reads its keys, and takes nothing from the command line. The source is read for what would go to the
/// console of the system instead
/// </summary>
public class WindowTests
{
    private static string SourceDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Beeline.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "Beeline");
    }

    // Console.Out, Console.ReadKey ... (TerminalConsole, the console of the window, and the types ConsoleKeyInfo,
    // ConsoleKey and ConsoleModifiers are not the console of the system)
    private static readonly Regex SystemConsole = new(@"(?<![\w.])(System\.)?Console\s*\.");

    [Fact]
    public void TheProgram_NeverUsesTheConsoleOfTheSystem()
    {
        var found = new List<string>();
        foreach (var file in Directory.GetFiles(SourceDirectory(), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) ||
                file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = lines[i].Split("//")[0];
                if (SystemConsole.IsMatch(code)) found.Add(Path.GetFileName(file) + ":" + (i + 1) + ": " + lines[i].Trim());
            }
        }

        Assert.True(found.Count == 0, "Write on the window (the TextWriter of ShellSession), not the console:\n" +
                                      string.Join("\n", found));
    }

    [Fact]
    public void Main_TakesFilesFromTheCommandLine_AndNothingElse()
    {
        // (the words go to StartFiles alone: no options)
        var program = File.ReadAllText(Path.Combine(SourceDirectory(), "Program.cs"));
        Assert.Matches(@"static int Main\(string\[\] args\)", program);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(program, @"\bargs\b").Skip(1));
        Assert.Contains("StartFiles.Parse(args, ", program);
        Assert.DoesNotContain("GetCommandLineArgs", program);
    }
}
