namespace Beeline;

/// <summary>
/// One argument of a form of a command: the choices it takes, and whether it can be left out. A choice is a kind in
/// angle brackets ("&lt;file&gt;"), a word typed as it is ("top", "-w", "+"), or a word before a kind ("/&lt;text&gt;": a text
/// typed after "/"). In the text of a form the choices are joined with "|", and an argument that can be left out is in
/// square brackets: "&lt;file&gt;|&lt;row&gt; [&lt;line&gt;]"
/// </summary>
internal sealed record CommandArgument(IReadOnlyList<string> Choices, bool Optional)
{
    // The kinds by their names in a form
    private static readonly Dictionary<string, ArgumentKind> KindNames = new(StringComparer.Ordinal)
    {
        ["file"] = ArgumentKind.File,
        ["dir"] = ArgumentKind.Directory,
        ["row"] = ArgumentKind.Row,
        ["rows"] = ArgumentKind.Rows,
        ["line"] = ArgumentKind.Line,
        ["lines"] = ArgumentKind.Lines,
        ["number"] = ArgumentKind.Number,
        ["name"] = ArgumentKind.Name,
        ["text"] = ArgumentKind.Text,
        ["pattern"] = ArgumentKind.Pattern,
        ["register"] = ArgumentKind.Register,
        ["command"] = ArgumentKind.Command
    };

    /// <summary>
    /// The kinds the argument takes, in the order of the choices
    /// </summary>
    internal IReadOnlyList<ArgumentKind> Kinds => [.. Choices.Select(KindOf).OfType<ArgumentKind>()];

    /// <summary>
    /// The words the argument takes as they are typed (the choices that are no kind)
    /// </summary>
    internal IReadOnlyList<string> Words => [.. Choices.Where(choice => KindOf(choice) is null)];

    /// <summary>
    /// The kind of a choice ("&lt;file&gt;", "/&lt;text&gt;"), or null for a word typed as it is
    /// </summary>
    /// <exception cref="FormatException">An angle bracket that is not a known kind</exception>
    internal static ArgumentKind? KindOf(string choice)
    {
        var open = choice.IndexOf('<');
        if (open < 0 && !choice.Contains('>', StringComparison.Ordinal)) return null;
        // (">" and ">>" alone are words: "lines ... > file", "lines ... >> $name")
        if (open < 0 && choice.Trim('>').Length == 0) return null;
        // ("<number>%": a number with a sign after it, peek 50%)
        if (choice.EndsWith(">%", StringComparison.Ordinal)) choice = choice[..^1];
        if (open < 0 || !choice.EndsWith('>') || !KindNames.TryGetValue(choice[(open + 1)..^1], out var kind))
        {
            throw new FormatException("Not a kind of argument: " + choice);
        }

        return kind;
    }

    /// <summary>
    /// The arguments of the text of a form, in order: "&lt;file&gt;|&lt;row&gt; [&lt;line&gt;]" is a file or a row, and then any
    /// line. Square brackets can be nested ("[&lt;line&gt; [&lt;text&gt;]]"); an argument inside them can be left out
    /// </summary>
    /// <exception cref="FormatException">Brackets that do not close, an empty choice, or a kind that is not known</exception>
    internal static IReadOnlyList<CommandArgument> Parse(string form)
    {
        List<CommandArgument> arguments = [];
        var depth = 0;
        foreach (var token in form.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var opens = token.TakeWhile(c => c == '[').Count();
            var closes = token.Reverse().TakeWhile(c => c == ']').Count();
            var word = token[opens..^closes];
            depth += opens;
            string[] choices = word.Split('|');
            if (choices.Any(choice => choice.Length == 0)) throw new FormatException("An empty choice: " + form);
            foreach (var choice in choices) KindOf(choice);
            arguments.Add(new CommandArgument(choices, depth > 0));
            depth -= closes;
            if (depth < 0) throw new FormatException("A bracket closed that was not opened: " + form);
        }

        if (depth != 0) throw new FormatException("A bracket that is not closed: " + form);
        return arguments;
    }
}
