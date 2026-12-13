using System.Text;

namespace Beeline.Tests;

/// <summary>
/// Guide-to-commands.md: the rows of help as tables, in the order help shows them, in English and with the default
/// settings. The help of Beeline is where the rows are written, and the guide is made from it: the test fails when the
/// guide is not as help is, and writes it again, to look at and commit
/// </summary>
[Collection("Static state")]
public sealed class HelpGuideTests : IDisposable
{
    // (the language before the test, set again after it)
    private readonly string _language = Lang.Current;

    public HelpGuideTests()
    {
        FileIo.ApplyDefaultSettings();
        Lang.Set(Lang.English);
    }

    public void Dispose()
    {
        FileIo.ApplyDefaultSettings();
        Lang.Set(_language);
    }

    [Fact]
    public void TheGuideToTheCommands_IsTheHelpOfBeeline()
    {
        var path = Path.Combine(TestPaths.Root, "Guide-to-commands.md");
        var guide = Guide();
        var found = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) : string.Empty;
        if (found == guide) return;

        File.WriteAllText(path, guide);
        Assert.Fail("Guide-to-commands.md was not as help is: it is written again from help. Look at the change, and run the tests again");
    }

    // Help tells every word a command takes: each word of the forms in the table of commands (an option, "save", "top")
    // is in a row of help of that command, so a form added to the table and not to help is found
    [Fact]
    public void Help_TellsEveryWordOfTheFormsOfEachCommand()
    {
        var rows = ShellSession.HelpRows().ToList();
        List<string> missing = [];
        foreach (var signature in Commands.Signatures())
        {
            // (the rows of the command, as help finds them: those that start with it or a short name of it, also among others,
            // "move|copy ...", "find|recent|hist ...", "path ..., name ...", shift! with shift, and the signs of peek, "/, ?")
            HashSet<string> names = [signature.Name.TrimEnd('!'), .. ShellSession.ShortFormsOf.Where(form => form.Command == signature.Name).Select(form => form.Short)];
            var told = string.Join("\n", rows.Where(row => row.Command.Split(", ").Any(part =>
                        part.Split(' ')[0].TrimEnd('!', ':').Split('|').Any(names.Contains)) ||
                    (signature.Name == "peek" && (row.Command[0] == '/' || row.Command.StartsWith("+ ", StringComparison.Ordinal))))
                .Select(row => row.Command + " " + row.Text));
            var words = signature.Forms.SelectMany(form => form.Split([' ', '|', '[', ']'], StringSplitOptions.RemoveEmptyEntries))
                .Select(word => System.Text.RegularExpressions.Regex.Replace(word, "<[^>]*>", string.Empty))
                // (@ is a place in any command, told by a row of its own)
                .Where(word => word.Length > 0 && word is not ("..." or "@")).Distinct();
            missing.AddRange(words.Where(word => !Told(told, word)).Select(word => signature.Name + " " + word));
        }

        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    // A word of a form in the rows of help, as a whole word: "all" is not told by "install", nor "top" by "stop" (a
    // sign, "/" or "+=", is found as it is)
    private static bool Told(string told, string word)
    {
        var start = char.IsLetterOrDigit(word[0]) ? @"(?<![\w-])" : string.Empty;
        var end = char.IsLetterOrDigit(word[^1]) ? @"(?![\w-])" : string.Empty;
        return System.Text.RegularExpressions.Regex.IsMatch(told, start + System.Text.RegularExpressions.Regex.Escape(word) + end);
    }

    // Every command and short name Beeline knows has a row in help: the commands, the short names ("hist", "pb"), the
    // letters of short programs, and the signs ("+", "/"); a key of a macro is told by the row "1 ... 64"
    [Fact]
    public void Help_HasARowForEveryNameBeelineKnows()
    {
        var rows = ShellSession.HelpRows().ToList();
        HashSet<string> forms =
        [
            .. ShellSession.ShortFormRows(rows).SelectMany(row => row.Command.Split(", ")).Select(form => form.Split(' ')[0]),
            .. ShellSession.VerboseRows(rows).SelectMany(row => row.Command.Split(", ")).SelectMany(part => part.Split(' ')[0].TrimEnd(':').Split('|'))
        ];
        var missing = Commands.All().Concat(CommandLanguage.LetterNames.Select(letter => letter.ToString()))
            .Where(name => !forms.Contains(name) && !name.All(char.IsAsciiDigit)).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    // Every row of help is shown: a row that starts with a line or a sign of peek ("+12 text", "/text") is taken out
    // of the groups of the commands, and must be in a group of the short forms, so a row added to the groups is never
    // left out of help, help all and this guide
    [Fact]
    public void Help_ShowsEveryRowOfTheGroups_AmongTheShortFormsOrTheCommands()
    {
        var rows = ShellSession.HelpRows().ToList();
        // (by the command and the text: two rows of the same command are two rows)
        HashSet<HelpRow> shown = [.. ShellSession.ShortFormRows(rows), .. ShellSession.VerboseRows(rows)];
        var missing = rows.Where(row => !shown.Contains(row)).Select(row => row.Command).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    // The words of the parts of help ("help short", "help names") are no command, short form, letter, sign or name set
    // by Beeline: "help" with one of them would show the part, and never the rows of the command
    [Fact]
    public void ThePartsOfHelp_AreNoNameBeelineKnows()
    {
        var rows = ShellSession.HelpRows().ToList();
        var known = Commands.All().Concat(CommandLanguage.LetterNames.Select(letter => letter.ToString()))
            .Concat(ShellSession.ShortFormRows(rows).SelectMany(row => row.Command.Split(", ")).Select(form => form.Split(' ')[0]))
            .Concat(ShellRegisters.Reserved).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain(ShellSession.HelpParts, known.Contains);
    }

    // The guide, made from the rows of help
    private static string Guide()
    {
        var rows = ShellSession.HelpRows().ToList();
        var guide = new StringBuilder();
        guide.Append("""
            # Commands at a glance
            All of help in Beeline (`help all`) as tables, in the same order and groups: the short forms first, then all the commands, the keys of the line you type and of the window, the keys of Vim, and the names set by Beeline. In Beeline, `help` shows how to find commands, search help text and list groups, `help commands 2` one group, `help peek` the rows of one command, `help p` the rows of a short form and of the verbose command, and `help -t text` the rows that contain a text. The [guide to the line editor](Guide-to-shell.md) tells more about each command.

            ## Short forms
            The short way to type a command, and the verbose command that runs. A line typed with a short form runs as the verbose command.

            """);
        foreach (var (heading, groupRows) in ShellSession.ShortFormGroups(rows))
        {
            // (the column of the command a short form runs, in a group where one runs a command)
            var runs = groupRows.Any(row => row.Runs.Length > 0);
            guide.Append("\n### ").Append(heading).Append(runs ? "\n| Short form | Runs | What it does |\n|---|---|---|\n" : "\n| Short form | What it does |\n|---|---|\n");
            foreach (var row in groupRows)
            {
                guide.Append("| ").Append(Code(row.Command)).Append(" | ");
                if (runs) guide.Append(row.Runs.Length > 0 ? Code(row.Runs) : string.Empty).Append(" | ");
                guide.Append(Text(row.Does)).Append(" |\n");
            }
        }

        guide.Append("\n## Commands\n").Append(Text(Lang.T("[...] can be left out, a|b is a or b, and n is a row of the last list (open 3, cd 2)")))
            .Append(".\n");
        foreach (var (heading, groupRows) in ShellSession.CommandGroups())
        {
            guide.Append("\n### ").Append(heading).Append("\n| Command | What it does |\n|---|---|\n");
            Table(guide, ShellSession.VerboseRows(groupRows));
        }
        guide.Append("""

            ## Keys of the line and the window
            Keys for the line you type, also with the keys of Vim on, and for the window (`help keys` shows these rows and the keys of Vim).

            | Keys | What they do |
            |---|---|

            """);
        Table(guide, ShellSession.LineKeyRows());
        guide.Append("""

            ## Editing the line with the keys of Vim
            With `set editmode vim`, these keys edit the line you type, as in Vim (`help vim` shows the same rows).

            | Keys | What they do |
            |---|---|

            """);
        Table(guide, ShellSession.VimKeyRows());
        guide.Append("""

            ## Names set by Beeline
            Put a name in any command, and Beeline puts in the value (`reg` lists the names with the values).

            | Name | What it holds |
            |---|---|

            """);
        Table(guide, ShellSession.ListedNameRows());
        return guide.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static void Table(StringBuilder guide, List<HelpRow> rows)
    {
        foreach (var row in rows)
        {
            guide.Append("| ").Append(Code(row.Command)).Append(" | ").Append(Text(row.Text)).Append(" |\n");
        }
    }

    // A command in a cell, as code: a | in it written \| (as the guides write it), so it is no column
    private static string Code(string command) => "`" + command.Replace("|", "\\|", StringComparison.Ordinal) + "`";

    // A text in a cell, with the signs that mean something in Markdown taken as they are: emphasis, code, a column, and
    // < where it could start a tag (<p>, not <3)
    private static string Text(string text)
    {
        var written = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\\' or '`' or '*' or '_' or '|' ||
                (text[i] == '<' && i + 1 < text.Length && (char.IsLetter(text[i + 1]) || text[i + 1] is '/' or '!' or '?'))) written.Append('\\');
            written.Append(text[i]);
        }

        return written.ToString();
    }
}
