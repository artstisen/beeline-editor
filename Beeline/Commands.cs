namespace Beeline;

/// <summary>
/// The commands of the shell, each with its signature: the forms it is typed in, and whether it can change files and
/// ask (see CommandSignature). The table is what Tab completes from on the command line, what the log knows as
/// commands, and what the short forms are turned into before they run (CommandLanguage, docs/command-language.md).
/// A command that is added, renamed or removed where the commands are run must be changed here as well:
/// the tests compare the table with the code that runs the commands (CommandTests).
/// </summary>
internal static class Commands
{
    // The verbose commands, by what they do. A form is the arguments after the name: "<kind>" an argument of that kind
    // (CommandArgument), a word as it is typed, "|" between choices, "[...]" what can be left out. No forms: the command
    // takes nothing
    private static readonly CommandSignature[] Table =
    [
        // Directories
        new("pwd", []),
        new("ls", ["[-a] [-l] [-d] [-s] [<dir>|<row>]"]),
        new("cd", ["[<dir>|<file>|<row>]", "-"]),
        new("up", []),
        new("home", []),
        new("data", []),
        new("protect", ["[on|off]"], Asks: true),

        // Looking into files
        new("open", ["<file>|<row> [<line>]", "[<line>]"]),
        new("print", ["[<lines>|@]", "again", "<file>|<row> <lines>", "[<file>|<row>] top|middle|bottom|all", "[<file>|<row>] /<text>", "/ <text>"]),
        new("peek", ["<file>|<row> [<lines>]", "[<file>|<row>] +|++|-|-- [<number>]", "-w|-n [<file>|<row>] [<lines>]",
            "+=|-=|= [<number>]", "[<file>|<row>] top|middle|bottom|all|<number>%", "[<file>|<row>] /<text>", "/ [<text>]", "?",
            "-x [<file>|<row>] /<pattern>", "save [-d] [<name>]", "back [<name>|<row>]", "recall", "unmark", "saved [filter|-t] [<text>]",
            "[<line>]"]),
        new("find", ["[-l|-f|-b|-d|-h|-r] [<name>] [-t <text>] [>|>> <register>]", "-x [<pattern>] [-t <pattern>] [>|>> <register>]"]),
        new("info", ["[<file>|<dir>|<row>]"]),
        new("grab", ["", "[+=] <file>|<rows>|@ [<file>|<rows> ...]", "remove <file>|<rows>|@", "clear"]),
        new("split", ["", "<file>|<row> [<lines>]", "<file>|<row> [<lines>] <file>|<row> [<lines>]"]),
        new("diff", ["[-w] <file>|<row> <file>|<row>", "[-w]"]),
        new("words", ["[-p] [<file>|<row>|@] [<line>] [/<text>]"]),
        new("spell", ["[<file>|<row>] [<name>]", "<row> [<number>]", "-a [<file>|<row>]", "add <text>", "off"], ChangesFiles: true,
            Asks: true),
        new("path", ["[<file>|<dir>|<row>]"]),
        new("name", ["[<file>|<dir>|<row>]"]),

        // Files and directories
        new("new", ["<name>"], ChangesFiles: true),
        new("mkdir", ["<name>"], ChangesFiles: true),
        new("rename", ["<file>|<dir>|<row> <name>"], ChangesFiles: true),
        new("copy", ["<file>|<dir>|<row>|<rows> <dir>|<row>"], ChangesFiles: true),
        new("move", ["<file>|<dir>|<row>|<rows> <dir>|<row>"], ChangesFiles: true, Asks: true),
        new("delete", ["<file>|<dir>|<row>"], ChangesFiles: true, Asks: true),
        new("convert", ["<file>|<row> [utf8|bom|lf|crlf] [on|off]"], ChangesFiles: true, Asks: true),

        // The buffer
        new("buffer", ["[<file>|<row>|new]"], Asks: true),
        new("write", ["[<file>]"], ChangesFiles: true, Asks: true),
        new("drop", [], Asks: true),

        // Changing lines
        new("insert", ["[<file>|<row>] top|bottom|<line> [<text>]", "@ [<text>]"], ChangesFiles: true),
        new("input", ["[<line>|top|bottom [<text>]]", "<file>|<row> [top|bottom|<line> [<text>]]", "before [<line>|top|bottom [<text>]]",
            "before <file>|<row> [top|bottom|<line> [<text>]]",
            "-e [<line>|<file>|<row> [top|bottom|<line>]]", "-e [<file>|<row>] [<line>] /<text>"], ChangesFiles: true),
        new("blank", ["[<line>] [<number>]", "[<file>|<row>] top|bottom|<line> [<number>]"], ChangesFiles: true),
        new("change", ["[<file>|<row>|@] <lines> [<text>]"], ChangesFiles: true, Asks: true),
        new("retype", ["[<file>|<row>|@] [<lines>] [<text>]"], ChangesFiles: true),
        new("get", ["[<file>|<row>|@] [<lines>]", "[<file>|<row>] [<line>] /<text>", "<register> [<lines>]"], ChangesFiles: true),
        new("repeat", ["<text>"], ChangesFiles: true),
        new("replace", ["[-n] [-i] [-x] [<file>|<row>] <text> <text>"], ChangesFiles: true, Asks: true),
        new("shift", ["[-s] [<file>|<row>|@] <lines> top|bottom|<line>|<text>", "[-s] [<file>|<row>|@] <lines> up|down [<number>]"],
            ChangesFiles: true),
        new("shift!", ["[-s] [<file>|<row>|@] <lines> top|bottom|<line>|<text>", "[-s] [<file>|<row>|@] <lines> up|down [<number>]"],
            ChangesFiles: true),
        new("lines", ["[<file>|<row>|@] <lines> > <file>|<row> top|bottom|<line>|<text> [copy|cut]", "[<file>|<row>|@] <lines> >|>> <register> [copy|cut]",
            "[<file>|<row>|@] <lines> dup [<number>]",
            "[<file>|<row>|@] <lines> start|end|unstart|unend|remove|break <text> [-x]",
            "[<file>|<row>|@] <lines> replace <text> <text> [-x]", "[<file>|<row>|@] <lines> at <number> <text>",
            "[<file>|<row>|@] <lines> sort [-a|-d]", "[<file>|<row>|@] <lines> upper|lower|title|squeeze|join",
            "[<file>|<row>|@] <lines> bullets|tasks|unlist", "[<file>|<row>|@] <lines> numbers [<number>]"],
            ChangesFiles: true),
        new("word", ["[-p] [<file>|<row>|@] [<line>] <number> replace|before|after|delete|upper|lower|title|break [<text>]",
            "[-p] [<file>|<row>|@] [<line>] <number> move before|after <number>"], ChangesFiles: true),
        new("cursor", ["", "<text>", "start|end|^|$", "/<text>", "+=|-= <number>", "up|down|left|right [<number>]", "word|back|wordend [-p] [<number>]", "<line> [start|end]", "top|middle|bottom", "put <text>", "repeat <number> <text>", "paste|break"], ChangesFiles: true),
        new("select", ["", "<text> [<number>]", "/<text>", "word [-p]", "none", "<line> [<text>]", "grow|shrink [start|end] <text>", "to end|start|top|bottom", "to word|back|wordend [-p] [<number>]", "to /<text>"]),
        new("selection", ["", "cut|copy|paste|delete|upper|lower|title|clear", "put <text>"], ChangesFiles: true),
        new("trim", ["[<file>|<row>]"], ChangesFiles: true),
        new("format", ["[<file>|<row>]"], ChangesFiles: true, Asks: true),
        new("trim!", ["[<file>|<row>]"], ChangesFiles: true),
        new("undo", ["[<number>]"], ChangesFiles: true),
        new("redo", ["[<number>]"], ChangesFiles: true),
        new("changes", []),

        // Settings
        new("set", ["[<name> [<text>]]"]),
        new("preset", ["[<name>|<row>] [look]", "save <name>", "show <name>|<row> [look]", "delete <name>|<row>", "back"],
            Asks: true),
        new("reset", [], Asks: true),
        new("reload", []),

        // Registers, the clipboard and calculations
        new("reg", ["[<name> [<text>]]", "<name> +=|= <text>", "-d <name>|all", "-t <text>"]),
        new("clip", ["[path|name] <file>|<dir>|<row>", "text [<file>|<row>]", "lines [<file>|<row>] <lines> [cut]",
            "words [-p] [<file>|<row>|@] <line> <number> [cut]", "<register>", "lines|text <register> [<lines>]"],
            ChangesFiles: true),
        new("echo", ["<text>"]),
        new("calc", ["<text> [>|>> <register>]"]),
        new("file", ["[<file>|<row> [<line>]]", "<file>|<row> > <register>"]),
        new("line", ["[<line>|top|bottom]"]),

        // Lists
        new("nav", ["", "back [<number>]", "forward [<number>]"]),
        new("history", ["[-l] [-s] [-f] [-n] [-t <text>] [>|>> <register>]", "[-l] [-s] [-f] [-n] filter <text> [-t <text>] [>|>> <register>]"]),
        new("recent", ["[-l] [-s] [-f] [-n] [-p] [-t <text>] [>|>> <register>]"]),
        new("hotlist", ["", "filter <text>", "add|remove [<dir>|<row>]"]),
        new("tag", ["[<name>]", "-l [<name>]", "[<name>] filter|-t <text>", "add <file>|<row>|<rows>|@ <name>",
            "remove <file>|<row>|@ [<name>]", "rename <name> <name>", "clear <name>"], Asks: true),
        new("tags", ["[-f]", "clear", "filter|-t <text>"], Asks: true),

        // Commands typed before, and scripts
        new("again", ["[<number>]", "filter <text>", "edit [<number>|<rows>]", "<rows> >|>> <register>"], ChangesFiles: true, Asks: true),
        new("run", ["[-y] [-r <number>] <register>|<file> [<text>]"], ChangesFiles: true, Asks: true),
        new("macro", ["", "filter <text>", "<number>", "<number> = <text>", "-d <number>"], ChangesFiles: true, Asks: true),
        new("forget", [], Asks: true),

        // Beeline
        new("log", ["[<number>]"]),
        new("clear", []),
        new("status", []),
        new("version", []),
        new("about", ["[license]"]),
        new("help", ["", "short|commands [<number>]", "keys|vim|names|all", "<command>", "-t <text>"]),
        new("explain", ["<text>"]),
        new("exit", [], Asks: true)
    ];

    // The signatures by name
    private static readonly Dictionary<string, CommandSignature> ByName = Table.ToDictionary(signature => signature.Name, StringComparer.Ordinal);

    // The commands that are completed to, in alphabetical order
    private static readonly string[] Offered = [.. Table.Select(signature => signature.Name).Order(StringComparer.Ordinal)];

    // With the short forms that are not offered
    private static readonly HashSet<string> Known =
        new(Offered.Concat("hist rec hot h r q quit del cls a i c g p pb ps pr e w exp & + ++ - -- . / ? 1 2 3 4 5 6 7 8 9".Split(' ')), StringComparer.Ordinal);

    /// <summary>
    /// The commands that Tab completes to, in alphabetical order (without the short forms)
    /// </summary>
    internal static IReadOnlyList<string> Names() => Offered;

    /// <summary>
    /// All the commands, with the short forms
    /// </summary>
    internal static IReadOnlyCollection<string> All() => Known;

    /// <summary>
    /// True if the name is a command (or the short form of one)
    /// </summary>
    internal static bool IsKnown(string name) => Known.Contains(name);

    /// <summary>
    /// The signatures of the verbose commands, in the order of the table
    /// </summary>
    internal static IReadOnlyList<CommandSignature> Signatures() => Table;

    /// <summary>
    /// The signature of a verbose command, or null for a name that is not one (a short form, or no command)
    /// </summary>
    internal static CommandSignature? SignatureOf(string name) => ByName.GetValueOrDefault(name);
}
