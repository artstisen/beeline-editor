using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// A line that starts with + and a line number: a short form of a command on that line of $file, run as the whole
/// command (so undo, &amp; and the rules of the command are the same):
/// <code>
/// +12              open $file +12
/// +4-6             peek $file 4-6
/// +12 text         insert $file +12 text
/// +12! text        change $file +12 text               (+4-6! text too)
/// +12= old new     lines $file 12 replace old new      (+4-6= old new too)
/// +12> text        lines $file 12 end text             (+4-6> text too)
/// +12&lt; text        lines $file 12 start text           (+4-6&lt; text too)
/// +4,7,9&gt; text     lines $file 4,7,9 end text          (a list of lines: with ! = &gt; and &lt; alone)
/// +12/text         words $file +12 /text
/// +12#             words $file +12
/// +. text          $line in the place of the number, with any of these
/// +_ text          insert $file bottom text             (+^ text: insert $file top text)
/// </code>
/// The sign is right after the number: "+ 12" is 12 steps of the peek. What looks like a slip is refused, as what is
/// typed goes in a file: a text that is only a number, or that starts with a sign
/// after a blank ("&gt; a quote" and "# a heading" are texts of Markdown, and are put in).
/// </summary>
internal static partial class PlusCommand
{
    internal enum Slip
    {
        None,
        NotLines, // "+0", "+6-4", "+4,0"
        OneLine, // "+4-6 text", "+4-6/text"
        List, // "+4,7", "+4,7 text", "+4,7! text"
        NoText, // "+12!"
        NoTexts, // "+12=", "+12= old"
        NoTextAdded, // "+12>", "+12<"
        NoHeading, // "+12# text"
        TwoSigns, // "+12!!", "+12!= old new"
        Number, // "+12 20"
        Blank // "+12 ! text", "+12 = old new", "+12 < text", "+12 /text"
    }

    /// <summary>
    /// What a line is run as, or why it is not (then the lines as typed, "+12", the sign and the text after them)
    /// </summary>
    internal readonly record struct Read(string Command, Slip Slip, string Lines, string Sign, string Text);

    /// <summary>
    /// The lines of "+. text": the line at $line, which is put in before the line is run (At)
    /// </summary>
    internal const string Here = "+.";

    /// <summary>
    /// The lines of "+_ text" and "+^ text": a line put in after the last line of $file, or before the first, as the
    /// signs _ and ^ are the bottom and the top for peek and print
    /// </summary>
    internal const string Bottom = "+_";

    internal const string Top = "+^";

    /// <summary>
    /// Where insert puts a line for the lines of such a command: "bottom" and "top" for "+_" and "+^", else the lines
    /// </summary>
    internal static string InsertPlace(string lines) => lines switch
    {
        Bottom => "bottom",
        Top => "top",
        _ => lines
    };

    // ("+_ text", "+^ text": a blank, then the text; "+_" alone, or a sign after it ("+_! x"), is refused: it takes a text)
    [GeneratedRegex(@"^(\+[_^])(\s+.*|[^\s].*)?$", RegexOptions.Singleline)]
    private static partial Regex EndPattern();

    // (the lines: a line, a range or a list of them, "+4,7-9"; what follows is nothing, a blank or a sign: "+12th" is
    // no command; ">>" is not a sign: it adds to a register in other commands)
    [GeneratedRegex(@"^(\+(?:[0-9]+(?:-[0-9]+)?(?:,[0-9]+(?:-[0-9]+)?)*|\.))(?:([\s!=/#]|>(?!>)|<(?!<))(.*))?$", RegexOptions.Singleline)]
    private static partial Regex Pattern();

    /// <summary>
    /// True for a line that is such a command (also one that is refused)
    /// </summary>
    internal static bool Is(string line) => Pattern().IsMatch(line) || EndPattern().IsMatch(line);

    /// <summary>
    /// True for a line with a text that changes the file ("+12 text", "+12! text", "+12= old new" ...)
    /// </summary>
    internal static bool HasText(string line) => Of(line) is { Text.Length: > 0, Sign: not "/" };

    /// <summary>
    /// True for a line that is a change of the file, also one that is refused as it has no text ("+12!")
    /// </summary>
    internal static bool IsChange(string line) => HasText(line) || Of(line) is { Sign: "!" or "=" or ">" or "<" };

    /// <summary>
    /// "+. text" with a line in the place of the "."
    /// </summary>
    internal static string At(string line, int at) =>
        "+" + at.ToString(System.Globalization.CultureInfo.InvariantCulture) + line[Here.Length..];

    /// <summary>
    /// A line read as such a command, or null for another line
    /// </summary>
    internal static Read? Of(string line)
    {
        // (no blank after the sign: no text, as "+_" alone)
        if (EndPattern().Match(line) is { Success: true } end)
        {
            var after = end.Groups[2].Value;
            return AtAnEnd(end.Groups[1].Value, after.Length > 0 && !char.IsWhiteSpace(after[0]) ? string.Empty : after.Trim());
        }

        var match = Pattern().Match(line);
        if (!match.Success) return null;
        var lines = match.Groups[1].Value;
        var text = match.Groups[3].Value.Trim();
        // ("+12 " is "+12")
        var sign = text.Length == 0 && match.Groups[2].Value is [var c, ..] && char.IsWhiteSpace(c) ? string.Empty : match.Groups[2].Value;
        if (lines != Here && lines[1..].Split(',').Any(part => !ShellSession.LinesToChange(part, out _, out _))) return Refused(Slip.NotLines);
        var range = lines.Contains('-');
        // (a list of lines: for the signs that change each line, as lines does; the others take a line or a range)
        if (lines.Contains(',') && sign is not ("!" or "=" or ">" or "<")) return Refused(Slip.List);
        return sign switch
        {
            "" => new Read(range ? "peek $file " + lines[1..] : "open $file " + lines, Slip.None, lines, sign, text),
            "!" when text.Length == 0 => Refused(Slip.NoText),
            // (a sign right after it: not typed for a text of the file)
            "!" when match.Groups[3].Value[0] is '!' or '=' or '<' or '>' or '/' or '#' => Refused(Slip.TwoSigns),
            "!" => Run("change $file " + lines + " " + text),
            // (one word with a $name can be both texts: lines tells when it is not)
            "=" when ShellSession.Words(text) is [] || (ShellSession.Words(text) is [var only] && !only.Contains('$')) => Refused(Slip.NoTexts),
            "=" => Run("lines $file " + lines[1..] + " replace " + text),
            ">" or "<" when text.Length == 0 => Refused(Slip.NoTextAdded),
            ">" => Run("lines $file " + lines[1..] + " end " + text),
            "<" => Run("lines $file " + lines[1..] + " start " + text),
            _ when range => Refused(Slip.OneLine),
            "/" => Run("words $file " + lines + " /" + text),
            "#" => text.Length > 0 ? Refused(Slip.NoHeading) : Run("words $file " + lines),
            _ when text.All(char.IsAsciiDigit) => Refused(Slip.Number),
            _ when text[0] == '/' || text.Split(null, 2)[0] is "!" or "=" or "<" => Refused(Slip.Blank),
            _ => Run("insert $file " + lines + " " + text)
        };

        Read Run(string command) => new(command, Slip.None, lines, sign, text);
        Read Refused(Slip slip) => new(string.Empty, slip, lines, sign, text);
    }

    // "+_ text" and "+^ text": the text put in at the bottom or the top of $file, refused as "+12 text" is when it looks
    // like a slip (a number alone, or a sign after the blank)
    private static Read AtAnEnd(string lines, string text)
    {
        if (text.Length == 0) return new Read(string.Empty, Slip.NoTextAdded, lines, string.Empty, text);
        if (text.All(char.IsAsciiDigit)) return new Read(string.Empty, Slip.Number, lines, string.Empty, text);
        if (text[0] == '/' || text.Split(null, 2)[0] is "!" or "=" or "<") return new Read(string.Empty, Slip.Blank, lines, string.Empty, text);
        return new Read("insert $file " + InsertPlace(lines) + " " + text, Slip.None, lines, string.Empty, text);
    }
}
