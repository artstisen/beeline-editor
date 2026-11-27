using System.Text.RegularExpressions;

namespace Beeline.Tests;

[Collection("Static state")]
public class CommandTests
{
    private static string Source(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Beeline.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory.FullName, "Beeline", file)).Replace("\r\n", "\n");
    }

    // The text from a line of code to the first line after it that ends another
    private static string Part(string file, string from, string to)
    {
        var source = Source(file);
        var start = source.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, file + ": not found: " + from);
        var end = source.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end >= 0, file + ": not found after \"" + from + "\": " + to);
        return source[start..end];
    }

    private static string Method(string file, string name)
    {
        return Part(file, " " + name + "(string ", "\n    }\n");
    }

    // The commands compared with in a piece of code: case "name":, is "name" or "other", == "name", the arm of a
    // switch expression ("name" => ...), command.Equals("name") ...
    private static SortedSet<string> Compared(params string[] code)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var line in string.Join("\n", code).Split('\n'))
        {
            if (!Regex.IsMatch(line, "(case |is |is not \\(|== |!= |or |StartsWith\\(|command\\.Equals\\()\"") &&
                !Regex.IsMatch(line, "^\\s*\"[a-z]+!?\"\\s*(or\\s|=>)")) continue;
            foreach (Match match in Regex.Matches(line, "\"([a-z]+!?)[ \"]"))
            {
                names.Add(match.Groups[1].Value);
            }
        }

        return names;
    }

    private static void AssertSame(SortedSet<string> inCode, params string[] notCompared)
    {
        var table = new SortedSet<string>(Commands.All(), StringComparer.Ordinal);
        inCode.UnionWith(notCompared);
        Assert.True(table.SetEquals(inCode),
            "The table of commands (Commands.cs) and the code that runs them differ. Only in the table: " +
            string.Join(" ", table.Except(inCode)) + ". Only in the code: " + string.Join(" ", inCode.Except(table)));
    }

    [Fact]
    public void TheTables_HaveTheCommandsOfTheShell()
    {
        // ("+", "++", "-", "--", "." and "&" are not names of letters, and "G" is a capital: not found in the code by
        // Compared)
        AssertSame(Compared(Method("Shell/ShellCommands.cs", "RunCommand")), "+", "++", "-", "--",
            ".", "/", "?", "&", "G");
    }

    [Fact]
    public void TheCommandsCompletedTo_AreWholeWords()
    {
        var names = Commands.Names();
        Assert.Equal(names.OrderBy(name => name, StringComparer.Ordinal), names);
        Assert.All(names, name => Assert.Matches("^[a-z]{2,}!?$", name));
        Assert.All(names, name => Assert.True(Commands.IsKnown(name)));

        Assert.False(Commands.IsKnown("mypassword"));
        Assert.False(Commands.IsKnown("favorites"));
        // The commands of the notes of Marbles are gone
        Assert.False(Commands.IsKnown("logout"));
        Assert.False(Commands.IsKnown("password"));
    }
}
