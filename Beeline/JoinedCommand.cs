using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// A command typed without blanks between its parts, read as if the blanks were there: "a%+6" is "a % +6". The shell
/// gives a line typed to Spaced first (ShellSession.Execute), so everything after it (the history, again, the log,
/// $names, @ and %) sees the line with the blanks: Up after "a%+6" shows "a % +6".
/// <para>
/// What is read, and how ("Guide-to-shell.md", "Commands typed without blanks", has the same table):
/// </para>
/// <code>
/// Typed        Read as         What it is
/// a+6          a +6            a line with + (line 6 of $file)
/// a%+6         a % +6          % ($file), then a line
/// a-e          a -e            an option of the command
/// a-e@         a -e @          an option, then @ (the file and the line you are at)
/// a-e%+12      a -e % +12      an option, $file, a line
/// i@           i @             @
/// peek%        peek %          $file
/// peek+120     peek +120       a line
/// peek-w%      peek -w %       an option, then $file
/// peek++       peek ++         a step of the window (+, ++, -, --)
/// peek+=2      peek += 2       peek +=, -= and = with a number
/// words%+3     words % +3      $file, then a line
/// change%2-4   change % 2-4    after a file (%, @, $name), a line or lines without +
/// c+12         c +12           a line of $file, to type lines in place of (c)
/// change%+4-6 change % +4-6   the lines 4 to 6, with + (one part, never "+4", "-" and "6")
/// open$notes+3 open $notes +3  a register, then a line
/// g+12/some text  g +12 /some text  a text to start at, after the line
/// </code>
/// <para>
/// The rules, so that a line that works now never changes meaning, and a wrong guess never changes files:
/// </para>
/// <list type="number">
/// <item>Only the first word is read this way, and only when it is not a command already. What follows the first
/// blank stays as it is: "a%+6 notes" is "a % +6 notes".</item>
/// <item>The first word starts with one of the commands of Joinable: commands that work on the lines of a file. Not
/// the commands that change files as a whole (delete, rename, move, copy, convert, replace, trim, tag), nor cd and
/// ls.</item>
/// <item>The rest of the word is made of these parts only: @, %, a $name, a line with + (+12, or the lines +4-6), an
/// option the command
/// takes (-e), a step (+, ++, -, --), +=, -= or = with a number, and after a file (%, @ or a $name) also lines
/// without + (2, 2-4, 2,5), and a text at the end (below). Anything else (a letter of a name or a text) and nothing is
/// read apart: the line is
/// run as typed, and refused as before.</item>
/// <item>No number without + right after the command: "a6" is not read apart here, but as a short program (input +6,
/// CommandLanguage). The + makes a line clear ("+12 is always line 12").</item>
/// <item>After the parts, a text to look for, with the commands that take one (TakesText): "g+12/some text" is
/// "g +12 /some text", and "a-e/some text" is "a -e @ /some text". Not right after a $name, where "/" goes on with a
/// path:
/// "open$d/notes.md".</item>
/// <item>A capital is another letter in the short language (docs/command-language.md), so "G+12" is not "g +12", and
/// "A+6" not "a +6".</item>
/// </list>
/// </summary>
internal static partial class JoinedCommand
{
    // The commands that may be typed joined, and the options each takes (the letters after -). Longest first, so
    // "lines%" is lines and "input+3" input, not line and i. ("i -e" is refused by input, which tells why)
    private static readonly (string Name, string Options)[] Joinable =
    [
        .. new (string Name, string Options)[]
        {
            ("a", "e"), ("i", "e"), ("input", "e"), ("insert", ""), ("blank", ""), ("peek", "wxn"), ("open", ""),
            ("file", ""), ("line", ""), ("words", "p"), ("word", "p"), ("change", ""), ("c", ""), ("retype", ""), ("shift", "s"), ("shift!", "s"),
            ("lines", ""), ("clip", ""), ("get", ""), ("g", ""), ("print", "")
        }.OrderByDescending(command => command.Name.Length)
    ];

    // One part of a joined word, from where the last one ended: a file (@, %, $name), +=, -= or = with a number, a
    // line with +, an option, a step, or lines without + (only after a file)
    [GeneratedRegex(@"\G(?:(?<file>[@%]|\$[A-Za-z][A-Za-z0-9_]*)|(?<set>[+-]?=)(?<count>\d+)|(?<line>\+\d+(?:-\d+)?)|(?<option>-[A-Za-z]+)|(?<step>\+\+|\+|--|-)|(?<lines>\d+(?:[-,]\d+)*))")]
    private static partial Regex Part();

    /// <summary>
    /// The line with blanks between the parts of a joined first word ("a%+6" is "a % +6"), or the line as it is when
    /// its first word is a command, or is not one of the joined commands as the rules above take them
    /// </summary>
    internal static string Spaced(string line)
    {
        var first = CommandLine.Name(line);
        var rest = line[first.Length..];
        if (Commands.IsKnown(first) || Commands.IsKnown(first.ToLowerInvariant())) return line;
        foreach (var (name, options) in Joinable)
        {
            if (first.Length <= name.Length || !first.StartsWith(name, StringComparison.OrdinalIgnoreCase)) continue;
            // (the longest name that starts the word decides: "lines4" is not read as "line s4". A letter alone as typed:
            // a capital is another letter in the short language, so "G+12" and "A+6" are not g +12 and a +6)
            if (name.Length == 1 && first[0] != name[0]) return line;
            var joined = first[name.Length..];
            // ("g/storm": a text right after the command, with no line, as get /storm)
            var slash = joined.IndexOf('/');
            var text = slash >= 0 ? joined[slash..] : string.Empty;
            if (Parts(joined[..^text.Length], options) is not { } parts) return line;
            if (text.Length > 0)
            {
                if (!TakesText(name, parts.Contains("-e")) || (parts.Count > 0 && parts[^1].StartsWith('$'))) return line;
                // (after a line or a file, the text is never taken for a path)
                if (parts is ["-e"] or ["-p"]) parts.Add("@");
                parts.Add(text);
            }

            return first[..name.Length] + " " + string.Join(' ', parts) + rest;
        }

        return line;
    }

    /// <summary>
    /// The commands that take a text to look for, after the line: "g +12 /some text", "input -e /some text"
    /// </summary>
    internal static bool TakesText(string name, bool edit) =>
        name is "words" or "get" or "g" || (edit && name is ("input" or "a"));

    // The parts of what follows the command in a joined word, or null when something in it is not a part
    private static List<string>? Parts(string text, string options)
    {
        List<string> parts = [];
        var afterFile = false;
        var at = 0;
        while (at < text.Length)
        {
            var part = Part().Match(text, at);
            if (!part.Success || part.Length == 0) return null;
            if (part.Groups["file"].Success)
            {
                afterFile = true;
                parts.Add(part.Value);
            }
            else if (part.Groups["set"].Success)
            {
                parts.Add(part.Groups["set"].Value);
                parts.Add(part.Groups["count"].Value);
            }
            else if (part.Groups["option"].Success)
            {
                // (one letter the command takes: "-notes" of "peek-notes.md" is no option, and nothing is read apart)
                if (part.Length != 2 || !options.Contains(part.Value[1])) return null;
                parts.Add(part.Value);
            }
            else if (part.Groups["lines"].Success)
            {
                // ("a6": 6 would be a row of the last list; after a file, "change%2-4", it is the lines of that file)
                if (!afterFile) return null;
                parts.Add(part.Value);
            }
            else
            {
                parts.Add(part.Value);
            }

            at += part.Length;
        }

        return parts;
    }
}
