using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The short command language of Beeline (docs/command-language.md): a program of one-letter steps typed as one word,
/// "o10p1l20", read into the verbose commands it stands for ("open 10", "print 1-20"). Each step is a letter or a sign,
/// with what it takes right after it (a row, a line, lines or a number, by the letter), and a text after the first
/// blank belongs to the last step ("a12 The ferry was late."). A word that is a command of its own ("cd", "hist") is
/// never read as letters. Nothing is guessed: a program that cannot be read from start to end gives no commands, and
/// tells where reading stopped
/// <code>
/// Letter   Runs                         Takes
/// o        open                         a row (o10), and +line after it (o10+5)
/// v        peek                         a row (v3), and +line after it
/// p        print                        a line, lines (4-6, 4,7) or @; l and a number: so many lines (p1l20);
///                                       * all, ^ top, : middle, _ bottom, /text the lines with the text
/// r        recent
/// d        ls, or cd with a row         a row (d2)
/// h        history
/// f        find                         a text (f *.md)
/// a        input                        a line (a12): input +12
/// i        input before                 a line (i12), as input +line
/// c        retype                       a line or lines (c4-6)
/// g        get                          a line or lines (g20-37)
/// x        clip lines % ... cut         a line or lines (x4-6)
/// s        replace %                    the old and the new text (s teh the)
/// e        buffer                       a row (e3)
/// w        write
/// u, U     undo, redo                   how many (u3)
/// b        peek back                    a row of the saved windows (b2)
/// . + ++ - -- ^ _   peek, peek +, peek ++, peek -, peek --, peek top, peek bottom
/// / ?      peek /text, peek ?text       the rest of the line
/// &amp;        repeat                       a text
/// </code>
/// A text after the first blank goes with o, v, p, d, e and b (a file, a directory or a name: "o notes.md"), f, a, i,
/// c, s and &amp;
/// </summary>
internal static partial class CommandLanguage
{
    // "~+3", "~-3", "~>+2w", "~<-1", "~+l", "~+W": the selection grown (+) or shrunk (-) at the end (> or nothing) or the
    // start (<), by characters, words (w), words between blanks (W, a link or code as one) or lines (l); no number is one
    [GeneratedRegex(@"^~([<>]?)([+-])([1-9][0-9]{0,8})?([wWlL]?)$")]
    private static partial Regex SelectStep();

    // The forms of the cursor: "*+3", "*-2w", "*+1W", "*+l" (moved by characters, words, words between blanks or lines);
    // "*2u", "*d", "*3l", "*r" (up, down, left, right); "*w", "*b", "*e" (the start of the next word, the start of the
    // word before, the end of the word; "*W", "*B", "*E" between blanks); "*^", "*$" (the start and the end of the line); "*:", "*_" (the
    // middle line and the last line of the file; the top is *^^)
    [GeneratedRegex(@"^\*(?:([+-])([1-9][0-9]{0,8})?([wWlL]?)|([1-9][0-9]{0,8})?([udlrwbeWBE])|([\^$:_]))$")]
    private static partial Regex CursorForm();

    // "~w", "~b", "~e", "~2W": the selection to the start of the next word, back to the start of the word, to the end of the
    // word (W, B, E: words between blanks)
    [GeneratedRegex(@"^~([1-9][0-9]{0,8})?([wbeWBE])$")]
    private static partial Regex SelectWordForm();

    // "*12/text", "*./text": the cursor to a text searched for from a line
    [GeneratedRegex(@"^\*([0-9]{1,9}|\.)/")]
    private static partial Regex CursorSearchForm();

    // The cursor put at a line: "*12" (the start of it), "*12:9" (column 9), "*12^", "*12$" (the start, the end); "." is $line
    [GeneratedRegex(@"^\*([0-9]{1,9}|\.)(?::([0-9]{1,9})|([\^$]))?$")]
    private static partial Regex CursorPlaceForm();

    // "+12:9", "+.:9" (a place), "+12:9-20" (a part of a line), "+12:9-14:3" (over lines)
    [GeneratedRegex(@"^\+([0-9]{1,9}|\.):[0-9]{1,9}(-([0-9]{1,9}:)?[0-9]{1,9})?$")]
    private static partial Regex PlaceForm();

    // What a letter takes right after it
    private enum Takes
    {
        Nothing,
        Row, // a row of the last list (o10)
        Line, // one line (a12)
        Range, // a line, or lines from-to (c4-6)
        Lines, // a line, lines from-to, lines with commas, or @ (p4,7)
        Count // how many (u3)
    }

    // A letter of the language: the command it runs, what it takes after it, whether a text after the first blank can
    // go with it, and whether it must have one
    private readonly record struct Letter(string Command, Takes Takes, bool Text = false, bool NeedsText = false);

    private static readonly Dictionary<char, Letter> Letters = new()
    {
        ['o'] = new("open", Takes.Row, Text: true),
        ['v'] = new("peek", Takes.Row, Text: true),
        ['p'] = new("print", Takes.Lines, Text: true),
        ['r'] = new("recent", Takes.Nothing),
        ['d'] = new("ls", Takes.Row, Text: true),
        ['h'] = new("history", Takes.Nothing),
        ['f'] = new("find", Takes.Nothing, Text: true, NeedsText: true),
        ['a'] = new("input", Takes.Line, Text: true),
        ['i'] = new("input before", Takes.Line, Text: true),
        ['c'] = new("retype", Takes.Range, Text: true),
        ['g'] = new("get", Takes.Range),
        ['x'] = new("clip lines %", Takes.Lines),
        ['s'] = new("replace %", Takes.Nothing, Text: true, NeedsText: true),
        ['e'] = new("buffer", Takes.Row, Text: true),
        ['w'] = new("write", Takes.Nothing),
        ['u'] = new("undo", Takes.Count),
        ['U'] = new("redo", Takes.Count),
        ['b'] = new("peek back", Takes.Row, Text: true),
        ['&'] = new("repeat", Takes.Nothing, Text: true, NeedsText: true)
    };

    // The signs right after p: the place of the file print shows ("p^"), or the lines with a text ("p/storm")
    private static readonly (char Sign, string Place)[] PrintPlaces = [('*', "all"), ('^', "top"), (':', "middle"), ('_', "bottom"), ('/', "/")];

    // The signs that move the window of peek: a step of their own, which takes nothing (the longest first)
    private static readonly (string Sign, string Command)[] Signs =
    [
        ("++", "peek ++"), ("--", "peek --"), ("+", "peek +"), ("-", "peek -"), (".", "peek"), ("^", "peek top"),
        ("_", "peek bottom")
    ];

    /// <summary>
    /// What a line is read as: the verbose commands of a program (Commands), or why it is not one (Problem). A line
    /// whose first word is a command of its own (also a short form of today, "hist") is no program: IsCommand, and it
    /// runs as typed
    /// </summary>
    internal sealed record Reading(IReadOnlyList<string> Commands, string? Problem, bool IsCommand);

    /// <summary>
    /// The short forms of the commands, each the short way to type a verbose command: the interpreter turns the short
    /// form into the command, and the rest of the line follows it ("hist -n" is "history -n"). Help lists them
    /// </summary>
    internal static readonly (string Short, string Command)[] ShortForms =
    [
        ("hist", "history"), ("rec", "recent"), ("hot", "hotlist"), ("del", "delete"), ("cls", "clear"),
        ("h", "history"), ("r", "recent"), ("q", "exit"), ("quit", "exit"), ("a", "input"), ("i", "input before"), ("c", "retype"), ("p", "print"),
        ("&", "repeat"), ("exp", "explain"), ("pb", "peek back"), ("ps", "peek save"), ("pr", "peek recall"), ("e", "buffer"),
        ("w", "write"), ("g", "get")
    ];

    /// <summary>
    /// The verbose command of a line that starts with a short form, or a sign that moves or searches the window of
    /// peek: "hist -n" is "history -n", "+ 20" is "peek + 20", "/storm" is "peek /storm". Null for any other line. A
    /// short form with what it does not take is a Problem ("+ x", ". notes.md"). A name of more letters is read in any
    /// letter case ("HIST"); a letter alone as typed
    /// </summary>
    internal static (string? Command, string? Problem)? ShortForm(string line)
    {
        line = line.Trim();
        var typed = CommandLine.Name(line);
        var argument = CommandLine.Argument(line).Trim();
        var name = typed.Length > 1 ? typed.ToLowerInvariant() : typed;
        string With(string command) => argument.Length > 0 ? command + " " + argument : command;
        switch (name)
        {
            // ("3": the command kept for the key 3)
            case var key when Macros.IsKey(key, out _):
                return argument.Length == 0 ? ("macro " + name, null) : (null, Lang.F("{0} takes nothing after it: {0} alone runs macro {0}", name));
            // ("+ 20", "-- 3": so many steps)
            case "+" or "++" or "-" or "--":
                return argument.Length == 0 || (int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var steps) && steps >= 1)
                    ? (With("peek " + name), null)
                    : (null, Lang.F("{0} takes a number of steps, or nothing: {0} 20", name));
            case ".":
                return argument.Length == 0 ? ("peek", null) : (null, Lang.T(". takes nothing after it: . alone shows the last peek again"));
            // (".!": the last peek again, without the marks of a search)
            case ".!":
                return argument.Length == 0 ? ("peek unmark", null) : (null, Lang.T(".! takes nothing after it: .! alone shows the last peek again without the marks"));
            // (the forms of the cursor and the selection: CursorOrSelectionForm)
            case ['*' or '~', ..] when CursorOrSelectionForm(line, typed, name, argument) is { } form:
                return form;
            // ("+12:9": the cursor at column 9 of line 12; "+12:9-20": columns 9 to 20 selected; ".:9" on $line)
            case ['+', ..] when PlaceForm().IsMatch(name):
                return argument.Length == 0
                    ? ((name.Contains('-') ? "select " : "cursor ") + name[1..], null)
                    : (null, Lang.F("{0} takes nothing after it", name));
            // ("pp": the lines printed last again)
            case "pp":
                return argument.Length == 0 ? ("print again", null) : (null, Lang.T("pp takes nothing after it: pp alone prints the lines printed last again"));
            // ("<" and ">": a file back and forward, nav; "< 3" and "<3": three files)
            case ['<' or '>', .. var count] when count.All(char.IsAsciiDigit) && (count.Length == 0 || argument.Length == 0):
                var navSteps = count.Length > 0 ? count : argument;
                var way = name[0] == '<' ? "nav back" : "nav forward";
                return navSteps.Length == 0 ? (way, null)
                    : navSteps.All(char.IsAsciiDigit) && navSteps.TrimStart('0').Length > 0 ? (way + " " + navSteps, null)
                    : (null, Lang.F("{0} takes how many files, or nothing: {0} 3", name[0]));
            case "/" or "?":
                return argument.Length == 0 ? ("peek " + name, null) : (null, Lang.F("{0} takes nothing after it: peek notes.md /storm, then {0}", name));
            // ("?storm": ? takes nothing after it; only / takes a text)
            case ['?', ..]:
                return (null, Lang.F("{0} takes nothing after it: peek notes.md /storm, then {0}", "?"));
            // ("/and/or" and "/Users" too: "peek / text" is always a search, "peek /Users" can be a path)
            case ['/', ..]:
                return ("peek / " + line[1..], null);
        }

        // ("a before": before is for input alone, and i is short for it)
        if (name == "a" && CommandLine.Name(argument).Equals("before", StringComparison.OrdinalIgnoreCase))
        {
            return (null, Lang.T("Give a file and where, or nothing: input, input notes.md, input notes.md +12"));
        }

        return ShortForms.FirstOrDefault(form => form.Short == name) is { Command: { } verbose } ? (With(verbose), null) : null;
    }

    // A form of the cursor (*) or the selection (~), with the verbose command it runs or what it does not take; null for
    // a word that starts with * or ~ and is no form of them (told then as an unknown command)
    // "*20!": a text put in at the cursor so many times (the text after it)
    [GeneratedRegex(@"^\*([0-9]+)!$")]
    private static partial Regex CursorRepeatForm();

    private static (string? Command, string? Problem)? CursorOrSelectionForm(string line, string typed, string name, string argument)
    {
        switch (name)
        {
            // ("~": the selection; "~x", "~y", "~p": cut, copy, paste; "~c": nothing selected; "~! text": a text in its place)
            case "~":
                return argument.Length == 0 ? ("selection", null) : (null, Lang.T("~ takes nothing after it: ~! text puts a text in place of the selection"));
            case "~x" or "~y" or "~p" or "~c":
                return argument.Length == 0
                    ? ("selection " + name switch { "~x" => "cut", "~y" => "copy", "~c" => "clear", _ => "paste" }, null)
                    : (null, Lang.F("{0} takes nothing after it", name));
            case "~!":
                return argument.Length > 0 ? ("selection put " + argument, null) : (null, Lang.T("~! takes the text: ~! new text"));
            // ("~+3", "~-3", "~>+2w", "~<-1": the selection grown or shrunk at the end, or at the start; as typed, so W, words
            // between blanks, is not w)
            case var _ when SelectStep().Match(typed) is { Success: true } grown:
                return argument.Length == 0
                    ? ("select " + (grown.Groups[2].Value == "+" ? "grow " : "shrink ") + (grown.Groups[1].Value == "<" ? "start " : "end ") +
                       (grown.Groups[3].Length > 0 ? grown.Groups[3].Value : "1") + StepUnit(grown.Groups[4].Value), null)
                    : (null, Lang.F("{0} takes nothing after it", name));
            // ("*! text": a text put in at the cursor; "*20! -": the text 20 times; "*p": $clip; "*\": the line broken there)
            case "*!":
                return argument.Length > 0 ? ("cursor put " + argument, null) : (null, Lang.T("*! takes the text: *! new text, or *20! - for the text 20 times"));
            case "*p" or "*\\":
                return argument.Length == 0 ? (name == "*p" ? "cursor paste" : "cursor break", null) : (null, Lang.F("{0} takes nothing after it", name));
            case var _ when CursorRepeatForm().Match(typed) is { Success: true } repeat:
                return argument.Length > 0
                    ? ("cursor repeat " + repeat.Groups[1].Value + " " + argument, null)
                    : (null, Lang.T("Give how many times, from 1 to 1000, and the text: cursor repeat 20 - (*20! -)"));
            // ("*": the cursor; "*+3", "*2u", "*w", "*^" ...: moved; as typed, so W, B and E are not w, b and e)
            case "*":
                return argument.Length == 0 ? ("cursor", null) : (null, Lang.T("* takes nothing after it: */text puts the cursor at the next text"));
            // ("*/text", "*12/text", "*./text": the cursor to the next place with the text, from a line; "*/" the next)
            // ("*^^": the top of the file, as ^ is the top of a peek; *^ is the start of the line)
            case "*^^":
                return argument.Length == 0 ? ("cursor top", null) : (null, Lang.F("{0} takes nothing after it", typed));
            case ['*', '/', ..]:
            case ['*', '?', ..]:
            case var _ when CursorSearchForm().IsMatch(typed):
                return ("cursor " + line[1..], null);
            case var _ when CursorPlaceForm().Match(typed) is { Success: true } place:
                return argument.Length == 0
                    ? ("cursor " + place.Groups[1].Value + (place.Groups[2].Success ? ":" + place.Groups[2].Value
                        : place.Groups[3].Success ? (place.Groups[3].Value == "^" ? " start" : " end") : string.Empty), null)
                    : (null, Lang.F("{0} takes nothing after it", typed));
            case var _ when CursorForm().Match(typed) is { Success: true } cursor:
                return argument.Length == 0 ? (CursorCommandOf(cursor), null) : (null, Lang.F("{0} takes nothing after it", typed));
            // ("~$", "~^": the selection to the end or the start of the line, from the cursor when nothing is selected; "~^^",
            // "~_": to the top or the end of the file)
            case "~$" or "~^" or "~^^" or "~_":
                return argument.Length == 0
                    ? ("select to " + name switch { "~$" => "end", "~^" => "start", "~^^" => "top", _ => "bottom" }, null)
                    : (null, Lang.F("{0} takes nothing after it", name));
            // ("~/text": the selection to the end of the next text; "~/" the text searched for last)
            case ['~', '/', ..]:
                return ("select to " + line[1..], null);
            // ("~w", "~e", "~b", "~2w": the selection to the start of the next word, the end of the word, back to the start of
            // the word; as typed, so W, B and E are words between blanks)
            case var _ when SelectWordForm().Match(typed) is { Success: true } toWord:
                return argument.Length == 0
                    ? ("select to " + (char.ToLowerInvariant(toWord.Groups[2].Value[0]) switch { 'w' => "word", 'b' => "back", _ => "wordend" }) + " " +
                       (toWord.Groups[1].Length > 0 ? toWord.Groups[1].Value : "1") + (char.IsUpper(toWord.Groups[2].Value[0]) ? " -p" : string.Empty), null)
                    : (null, Lang.F("{0} takes nothing after it", typed));
        }

        return null;
    }

    // The unit of a step as the commands take it: W (words between blanks) as typed, w and l in small letters
    private static string StepUnit(string unit) => unit == "W" ? unit : unit.ToLowerInvariant();

    // The cursor command of a form of *: "*+2w" is cursor +2w, "*2u" cursor up 2, "*W" cursor word 1 -p, "*^" cursor start
    private static string CursorCommandOf(Match form)
    {
        if (form.Groups[1].Success) return "cursor " + form.Groups[1].Value + (form.Groups[2].Length > 0 ? form.Groups[2].Value : "1") + StepUnit(form.Groups[3].Value);
        if (form.Groups[6].Success)
        {
            return form.Groups[6].Value switch
            {
                "^" => "cursor start",
                "$" => "cursor end",
                ":" => "cursor middle",
                _ => "cursor bottom"
            };
        }

        var count = form.Groups[4].Length > 0 ? form.Groups[4].Value : "1";
        var letter = form.Groups[5].Value;
        var where = char.ToLowerInvariant(letter[0]) switch
        {
            'u' => "up",
            'd' => "down",
            'l' => "left",
            'r' => "right",
            'w' => "word",
            'b' => "back",
            _ => "wordend"
        };
        return "cursor " + where + " " + count + (char.IsUpper(letter[0]) ? " -p" : string.Empty);
    }

    /// <summary>
    /// What a line runs, as explain shows it: the verbose commands of any short way to type them. A command typed
    /// without blanks ("a%+6") is read with them, a command typed before ("!3", "!!") is "again", a command on a line of
    /// $file ("+12 text") the command it stands for, a short form its command, and a program its commands. A verbose
    /// command is IsCommand: it runs as typed
    /// </summary>
    internal static Reading Interpret(string line)
    {
        var spaced = JoinedCommand.Spaced(line.Trim());
        if (ShellSession.AgainNumber(spaced) is { } again && !CommandLine.Name(spaced).Equals("again", StringComparison.OrdinalIgnoreCase))
        {
            return new Reading(["again " + again.ToString(CultureInfo.InvariantCulture)], null, false);
        }

        if (PlusCommand.Is(spaced) && PlusCommand.Of(spaced) is { } plus)
        {
            return ShellSession.SlipProblem(plus) is { } slip ? new Reading([], slip, false) : new Reading([plus.Command], null, false);
        }
        if (ShortForm(spaced) is { } shortForm)
        {
            return shortForm.Problem is { } problem ? new Reading([], problem, false) : new Reading([shortForm.Command!], null, false);
        }

        var name = CommandLine.Name(spaced);
        if (Commands.SignatureOf(name) is not null || (name.Length > 1 && Commands.SignatureOf(name.ToLowerInvariant()) is not null))
        {
            return new Reading([spaced], null, true);
        }

        // ("*U", "~Q": no form of the cursor or the selection, and no program: told as typing it tells it)
        if (name.Length > 0 && name[0] is '*' or '~')
        {
            return new Reading([], Lang.F("Unknown command: {0} (help commands lists the commands)", name), false);
        }

        return spaced != line.Trim() ? new Reading([spaced], null, false) : ReadProgram(spaced);
    }

    /// <summary>
    /// True when a word that starts with this char can be a program: a letter of the language, or a sign that moves the
    /// window ("/" and "?" alone or with a text are the searches of peek, and are read by the shell as before)
    /// </summary>
    internal static bool StartsProgram(char first) =>
        Letters.ContainsKey(first) || Signs.Any(sign => sign.Sign[0] == first);

    /// <summary>
    /// True when a word can be a program: it starts with a letter of the language or a sign that moves the window
    /// </summary>
    internal static bool StartsProgram(string word) => word.Length > 0 && StartsProgram(word[0]);

    /// <summary>
    /// The verbose command a letter of the language runs, by its name alone ("clip" for x, "ls" for d), or null for a
    /// char that is no letter of it. Help tells a letter by this command
    /// </summary>
    internal static string? CommandOf(char letter) =>
        Letters.TryGetValue(letter, out var found) ? found.Command.Split(' ')[0] : null;

    /// <summary>
    /// The verbose command a letter of the language runs, in full ("clip lines %" for x, "peek back" for b), or null for
    /// a char that is no letter of it
    /// </summary>
    internal static string? LetterCommand(char letter) =>
        Letters.TryGetValue(letter, out var found) ? found.Command : null;

    /// <summary>
    /// The letters of the language, as help and the tests list them
    /// </summary>
    internal static IReadOnlyCollection<char> LetterNames => Letters.Keys;

    /// <summary>
    /// Read a line as a program of the language: the verbose commands it stands for, in order, or where reading stopped.
    /// A command of its own, or a short form of today, comes first: it is no program
    /// </summary>
    internal static Reading Read(string line)
    {
        var first = line.Trim().Split([' ', '\t'], 2)[0];
        return first.Length > 0 && Commands.IsKnown(first) ? new Reading([line.Trim()], null, true) : ReadProgram(line);
    }

    /// <summary>
    /// Read a line as a program of the language, also when its first word is a command of today ("a12", "p"): the
    /// verbose commands it stands for, in order, or where reading stopped
    /// </summary>
    internal static Reading ReadProgram(string line)
    {
        line = line.Trim();
        var blank = line.IndexOfAny([' ', '\t']);
        var program = blank < 0 ? line : line[..blank];
        var text = blank < 0 ? string.Empty : line[(blank + 1)..].Trim();
        if (program.Length == 0) return new Reading([], Lang.T("Give a program: o10p1l20 opens row 10 and prints lines 1 to 20"), false);
        // ("u 2", "x 3-4": a letter with the number after a blank is the letter with the number, as "u2" and "x3-4")
        // (only a number of the kind the letter takes: "d 2024-05" is a folder, cd 2024-05)
        if (program.Length == 1 && Letters.TryGetValue(program[0], out var alone) && text.Length > 0 && char.IsAsciiDigit(text[0]) &&
            alone.Takes switch
            {
                Takes.Row or Takes.Line or Takes.Count => text.All(char.IsAsciiDigit),
                Takes.Range => text.All(c => char.IsAsciiDigit(c) || c == '-'),
                Takes.Lines => text.All(c => char.IsAsciiDigit(c) || c is '-' or ','),
                _ => false
            })
        {
            program += text;
            text = string.Empty;
        }
        // ("dir", "head", "gg": a word of letters alone is a command of another program or a typo most likely, and some
        // letters edit lines: never run. A program has a number or a sign in it)
        if (program.Length > 1 && program.All(char.IsLetter))
        {
            return new Reading([], Lang.F("{0} is not run as a program: a program has a number or a sign in it (o10p1l20, v3_)", program), false);
        }

        List<string> commands = [];
        var at = 0;
        // (the text after the blank goes with the last step: one that takes none, a sign too, is told)
        var lastStep = string.Empty;
        var textTaken = false;
        while (at < program.Length)
        {
            var start = at;
            // "/text": the rest of the line is the text to find; "/" and "?" alone: the next match, or the one before
            if (program[at] is '/' or '?')
            {
                var find = (program[(at + 1)..] + (text.Length > 0 ? " " + text : string.Empty)).Trim();
                if (program[at] == '?' && find.Length > 0) return Stopped(Lang.F("{0} takes nothing after it: peek notes.md /storm, then {0}", "?"));
                // ("peek / text": always a search, also of a text that is a path, "v3/and/or")
                commands.Add(find.Length > 0 ? "peek / " + find : "peek " + program[at]);
                return new Reading(commands, null, false);
            }

            if (Signs.FirstOrDefault(sign => program.AsSpan(at).StartsWith(sign.Sign, StringComparison.Ordinal)) is { Sign: not null } found)
            {
                // ("+12" is a line command, not a step of the window: not read here)
                if (found.Sign is "+" or "-" && at + 1 < program.Length && char.IsAsciiDigit(program[at + 1]))
                {
                    return Stopped(Lang.F("{0} with a number is a line: only o and v take one (o10+5) (at {1})", found.Sign, at + 1));
                }

                commands.Add(found.Command);
                lastStep = found.Sign;
                at += found.Sign.Length;
                continue;
            }

            if (!Letters.TryGetValue(program[at], out var letter))
            {
                // (the whole char: an emoji is two chars of a string, and half of one is shown as "?")
                return Stopped(Lang.F("{0} is not a command letter (at {1})", System.Text.Rune.GetRuneAt(program, at), at + 1));
            }

            at++;
            // ("p*", "p^", "p:", "p_": all of the file, or the lines there is room for at the top, in the middle, at the
            // bottom; "p/storm": every line with the text, the rest of the line. A file after a blank: "p^ notes.md")
            if (letter.Command == "print" && at < program.Length && PrintPlaces.FirstOrDefault(place => place.Sign == program[at]) is
                { Place: not null } printPlace)
            {
                at++;
                if (printPlace.Sign == '/')
                {
                    var find = (program[at..] + (text.Length > 0 ? " " + text : string.Empty)).Trim();
                    if (find.Length == 0) return Stopped(Lang.F("p/ takes a text: p/storm prints every line with storm (at {0})", at));
                    commands.Add("print / " + find);
                    return new Reading(commands, null, false);
                }

                // ("p^l20": l counts lines from a line given, p1l20, not from a place)
                if (at < program.Length && program[at] == 'l')
                {
                    return Stopped(Lang.F("l takes the number of lines after a line: p1l20, not {0}l (at {1})", program[start..at], at + 1));
                }

                var end = at >= program.Length;
                if (end && FileProblem(text) is { } fileProblem) return Stopped(fileProblem);
                commands.Add(end && text.Length > 0 ? "print " + text + " " + printPlace.Place : "print " + printPlace.Place);
                lastStep = program[start..at];
                textTaken = end && text.Length > 0;
                continue;
            }

            var address = AddressAt(program, ref at);
            // ("p1-", "a12+", "p1-p2": lines not typed whole, not a step of peek after them. "p4--" and "p4++" are steps,
            // and "p4+5" is told as a line below)
            if (address.Length > 0 && letter.Takes is Takes.Line or Takes.Lines or Takes.Range && at < program.Length && program[at] is '+' or '-' &&
                (at + 1 >= program.Length || (program[at + 1] != program[at] && !char.IsAsciiDigit(program[at + 1]))))
            {
                var example = program[start] + (letter.Takes == Takes.Line ? "12" : "4-6");
                return Stopped(Lang.F("{0} needs a number after it here: {1} (at {2})", program[at], example, at + 1));
            }

            // ("o10+5": a line of the file of the row, after o and v alone)
            var plusLine = string.Empty;
            if (letter.Command is "open" or "peek" && at < program.Length && program[at] == '+' && at + 1 < program.Length &&
                char.IsAsciiDigit(program[at + 1]))
            {
                at++;
                plusLine = "+" + NumberAt(program, ref at);
            }

            // ("p1l20": so many lines from the line given)
            int? count = null;
            if (at < program.Length && program[at] == 'l' && letter.Command == "print")
            {
                var l = at;
                at++;
                // (and never past the largest number of a line: p2147483647l2)
                if (!int.TryParse(NumberAt(program, ref at), NumberStyles.None, CultureInfo.InvariantCulture, out var lines) || lines < 1 ||
                    (int.TryParse(address, NumberStyles.None, CultureInfo.InvariantCulture, out var from) && (long)from + lines - 1 > int.MaxValue))
                {
                    return Stopped(Lang.F("l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", l + 1));
                }

                count = lines;
            }

            if (AddressProblem(program[start], letter, address, count, start) is { } problem) return Stopped(problem);
            var last = at >= program.Length;
            // ("p@ notes.md": @ is the line of $file, in no other file)
            if (last && letter.Command == "print" && address == "@" && text.Length > 0)
            {
                return Stopped(Lang.F("{0} takes no text after it: {1}", "p@", text));
            }

            if (last && letter.Command == "print" && FileProblem(text) is { } printProblem) return Stopped(printProblem);
            if (last && text.Length > 0 && !letter.Text)
            {
                return Stopped(Lang.F("{0} takes no text after it: {1}", program[start], text));
            }

            if (letter.NeedsText && (!last || text.Length == 0))
            {
                return Stopped(Lang.F("{0} needs a text after a blank, and comes last (at {1})", program[start], start + 1));
            }

            // ("s a": replace takes the old text and the new, else the first word would be taken for the file)
            if (letter.Command.StartsWith("replace", StringComparison.Ordinal) && ShellSession.Words(text).Count != 2)
            {
                return Stopped(Lang.F("{0} takes the old text and the new one: s teh the", program[start]));
            }

            commands.Add(CommandOf(program[start], letter, address, count, plusLine, last ? text : string.Empty));
            lastStep = program[start].ToString();
            textTaken = last && text.Length > 0;
        }

        // ("p4. extra", "^ notes.md": the text is for no step)
        if (text.Length > 0 && !textTaken) return Stopped(Lang.F("{0} takes no text after it: {1}", lastStep, text));
        return new Reading(commands, null, false);

        Reading Stopped(string problem) => new([], problem, false);

        // (the text after p is one file: "p^ call Anna" is a note, never run)
        static string? FileProblem(string file) =>
            file.Length > 0 && ShellSession.Words(file).Count != 1
                ? Lang.F("p takes one file after a blank, in quotes when the name has blanks: p10-25 notes.md (not {0})", file)
                : null;
    }

    // The number, the lines (4-6, 4,7,9-10) or @ right after a letter, from "at" on ("" when there is none)
    private static string AddressAt(string program, ref int at)
    {
        if (at < program.Length && program[at] == '@') return program[at++].ToString();
        var start = at;
        while (at < program.Length && (char.IsAsciiDigit(program[at]) ||
                                       (program[at] is '-' or ',' && at > start && at + 1 < program.Length && char.IsAsciiDigit(program[at + 1]))))
        {
            at++;
        }

        return program[start..at];
    }

    // The digits from "at" on
    private static string NumberAt(string program, ref int at)
    {
        var start = at;
        while (at < program.Length && char.IsAsciiDigit(program[at])) at++;
        return program[start..at];
    }

    // What is wrong with what follows a letter, or null: an address of another kind than the letter takes
    private static string? AddressProblem(char name, Letter letter, string address, int? count, int start)
    {
        if (address.Length == 0)
        {
            if (count is not null) return Lang.F("l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", start + 1);
            return name == 'x' ? Lang.F("x takes the lines to cut: x4-6 (at {0})", start + 1) : null;
        }

        var fits = letter.Takes switch
        {
            Takes.Row or Takes.Line or Takes.Count => address.All(char.IsAsciiDigit),
            Takes.Range => !address.Contains(',') && address != "@",
            // (x takes the lines of $file: not @, which is a file and a line)
            Takes.Lines => !(name == 'x' && address == "@"),
            _ => false
        };
        if (!fits) return Lang.F("{0} does not take {1} (at {2})", name, address, start + 2);
        if (count is not null && (address.Contains(',') || address.Contains('-') || address == "@"))
        {
            return Lang.F("l takes the number of lines: p1l20 prints 20 lines from line 1 (at {0})", start + 1);
        }

        if (address.Split(',', '-').Any(part => part != "@" && (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1)))
        {
            return Lang.F("Not a number of a line or a row: {0} (at {1})", address, start + 2);
        }

        // ("1-2-3", "3-1": no lines, as running them tells)
        return address.Split(',').Select(part => part.Split('-')).Any(ends => ends.Length > 2 ||
                (ends.Length == 2 && int.Parse(ends[0], CultureInfo.InvariantCulture) > int.Parse(ends[1], CultureInfo.InvariantCulture)))
            ? Lang.F("Not lines: {0} (4-6 is lines 4 to 6, the first line first) (at {1})", address, start + 2)
            : null;
    }

    // The verbose command of a step
    private static string CommandOf(char name, Letter letter, string address, int? count, string plusLine, string text)
    {
        var lines = count is { } many && int.TryParse(address, NumberStyles.None, CultureInfo.InvariantCulture, out var first)
            ? many == 1 ? address : first.ToString(CultureInfo.InvariantCulture) + "-" + (first + many - 1).ToString(CultureInfo.InvariantCulture)
            : address;
        var command = name switch
        {
            // ("d2" goes into row 2; "d notes" into a directory, "d -" back; "d" alone lists, and "d -a" with options)
            'd' when address.Length > 0 || (text.Length > 0 && (text == "-" || !text.StartsWith('-'))) => "cd",
            _ => letter.Command
        };
        List<string> parts = [command];
        if (lines.Length > 0)
        {
            // (a line of retype, get and input is written with + : "retype 4" would be row 4 of the last list)
            parts.Add(letter.Takes is Takes.Line || (letter.Takes is Takes.Range && !lines.Contains('-')) ? "+" + lines : lines);
        }

        if (plusLine.Length > 0) parts.Add(plusLine);
        // ("p10-25 notes.md": print takes the file first)
        if (name == 'p' && text.Length > 0)
        {
            parts.Insert(1, text);
            return string.Join(' ', parts);
        }

        // ("a The ferry": the text at the line you are at, never a file named "The")
        if (lines.Length == 0 && text.Length > 0 && name is 'a' or 'i' or 'c') parts.Add("@");
        if (name == 'x') parts.Add("cut");
        if (text.Length > 0) parts.Add(text);
        return string.Join(' ', parts);
    }
}
