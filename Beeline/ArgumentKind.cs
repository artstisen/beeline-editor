namespace Beeline;

/// <summary>
/// What an argument of a command is (in the form of a command, the name in angle brackets: "&lt;file&gt;")
/// </summary>
internal enum ArgumentKind
{
    /// <summary>A file, by its path or name ("&lt;file&gt;")</summary>
    File,

    /// <summary>A directory ("&lt;dir&gt;")</summary>
    Directory,

    /// <summary>A row of the last list ("&lt;row&gt;": open 3)</summary>
    Row,

    /// <summary>Rows of the last list ("&lt;rows&gt;": 1-5, 2,4,7)</summary>
    Rows,

    /// <summary>A line of a file ("&lt;line&gt;": +12, 12)</summary>
    Line,

    /// <summary>Lines of a file ("&lt;lines&gt;": 4-6, 4,7, +100 20, or a text in them)</summary>
    Lines,

    /// <summary>A number that is no row or line: how many ("&lt;number&gt;": undo 3)</summary>
    Number,

    /// <summary>A name: of a setting, a tag, a preset, a register to set, or of a file or directory to make ("&lt;name&gt;")</summary>
    Name,

    /// <summary>A text, to the end of the line or as one word ("&lt;text&gt;")</summary>
    Text,

    /// <summary>A pattern: a regular expression ("&lt;pattern&gt;")</summary>
    Pattern,

    /// <summary>A register: one that is there, or one to make after "&gt;" or "&gt;&gt;" ("&lt;register&gt;": $notes)</summary>
    Register,

    /// <summary>A command of Beeline ("&lt;command&gt;": help peek)</summary>
    Command
}
