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
    public void TheCodeThatRunsTheCommands_KnowsTheVerboseCommandsAlone()
    {
        // (the short forms are turned into the verbose commands before, by the interpreter: CommandLanguage.ShortForm)
        var inCode = Compared(Method("Shell/ShellCommands.cs", "RunCommand"));
        var names = new SortedSet<string>(Commands.Names(), StringComparer.Ordinal);
        Assert.True(names.SetEquals(inCode),
            "RunCommand and the verbose commands of the table differ. Only in the table: " + string.Join(" ", names.Except(inCode)) +
            ". Only in the code: " + string.Join(" ", inCode.Except(names)));
    }

    [Fact]
    public void EveryShortForm_IsTurnedIntoAVerboseCommand_ThatHasASignature()
    {
        foreach (var form in Commands.All().Except(Commands.Names()))
        {
            var reading = CommandLanguage.ShortForm(form);
            Assert.NotNull(reading);
            Assert.Null(reading.Value.Problem);
            Assert.NotNull(Commands.SignatureOf(CommandLine.Name(reading.Value.Command!)));
            // (and explain shows it)
            Assert.Equal([reading.Value.Command!], CommandLanguage.Interpret(form).Commands);
        }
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

    [Fact]
    public void EveryCommand_HasOneSignature_AndEachFormOfItIsRead()
    {
        var signatures = Commands.Signatures();
        Assert.Equal(signatures.Count, signatures.Select(signature => signature.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Commands.Names(), signatures.Select(signature => signature.Name).Order(StringComparer.Ordinal));
        Assert.All(Commands.Names(), name => Assert.Equal(name, Commands.SignatureOf(name)?.Name));
        // (the forms are read when the table is made: a form that cannot be read stops Beeline at once)
        Assert.All(signatures, signature => Assert.Equal(signature.Forms.Count, signature.Arguments.Count));
        // A short form has no signature: it is the short way to type a command that has one
        Assert.All(Commands.All().Except(Commands.Names()), name => Assert.Null(Commands.SignatureOf(name)));
        Assert.All(ShellSession.ShortFormsOf, form => Assert.NotNull(Commands.SignatureOf(form.Command.Split(' ')[0])));
    }

    [Theory]
    [InlineData("<file>|<row> [<line>]", "file row|line", "False True")]
    [InlineData("[<line>|top|bottom [<text>]]", "line|text", "True True")]
    [InlineData("save [-d] [<name>]", "||name", "False True True")]
    [InlineData("[<file>|<row>] /<text>|?<text>", "file row|text text", "True False")]
    [InlineData("<lines> >|>> <file>", "lines||file", "False False False")]
    public void AForm_IsReadAsItsArguments(string form, string kinds, string optional)
    {
        var arguments = CommandArgument.Parse(form);
        Assert.Equal(kinds, string.Join("|", arguments.Select(argument => string.Join(" ", argument.Kinds.Select(Kind)))));
        Assert.Equal(optional, string.Join(" ", arguments.Select(argument => argument.Optional)));

        static string Kind(ArgumentKind kind) => kind.ToString().ToLowerInvariant();
    }

    [Theory]
    [InlineData("<files>")]
    [InlineData("[<file>")]
    [InlineData("<file>]")]
    [InlineData("<file>||<row>")]
    [InlineData("<file")]
    [InlineData("a>b")]
    public void AFormThatCannotBeRead_IsRefused(string form)
    {
        Assert.Throws<FormatException>(() => CommandArgument.Parse(form));
    }

    [Fact]
    public void EveryCommand_HasHelpRows()
    {
        // (each command of a row: "path [file|n], name [file|n]" is path and name; "quit" is exit, and has its help)
        var helped = ShellSession.HelpRows().SelectMany(row => row.Command.Split(", ").Select(part => part.Split(' ', ':')[0]))
            .ToHashSet(StringComparer.Ordinal);
        var shortForms = ShellSession.ShortFormsOf.Select(form => form.Short).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(Commands.Names(), name => !helped.Contains(name) && !shortForms.Contains(name));
    }

    [Fact]
    public void TheCompletion_OfTheFirstArgument_FitsTheSignature()
    {
        // What Tab offers for the first word after the command, and what the signature takes there: a directory is
        // completed as a directory or a path (cd takes a file too, but completes directories), a file as a path, and a
        // command that takes nothing completes nothing
        var completion = new ShellCompletion(() => Path.GetTempPath(), typed => Path.GetFullPath(typed, Path.GetTempPath()));
        var after = typeof(ShellCompletion).GetMethod("After", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        List<string> wrong = [];
        foreach (var signature in Commands.Signatures())
        {
            var result = after.Invoke(completion, [signature.Name, new List<string>()])!;
            var kind = result.GetType().GetField("Item1")!.GetValue(result)!.ToString()!;
            // (the kinds the first word can be: of the arguments up to the first that cannot be left out, in any form)
            var first = signature.Arguments.SelectMany(arguments => arguments.TakeWhile(argument => argument.Optional)
                .Concat(arguments.SkipWhile(argument => argument.Optional).Take(1))).SelectMany(argument => argument.Kinds).ToHashSet();
            var fits = signature.Forms.Count == 0 ? kind == "None"
                : first.Contains(ArgumentKind.Directory) ? kind.StartsWith("Directory", StringComparison.Ordinal) || kind.StartsWith("Path", StringComparison.Ordinal)
                : first.Contains(ArgumentKind.File) ? kind.StartsWith("Path", StringComparison.Ordinal)
                : true;
            if (!fits) wrong.Add(signature.Name + ": " + kind + " (" + string.Join(" ", first) + ")");
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
