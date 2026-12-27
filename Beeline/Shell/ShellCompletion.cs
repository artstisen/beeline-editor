namespace Beeline;

/// <summary>
/// What Tab completes to on the line of the shell: the name of a command, the words that can follow some of them (the
/// names of the settings after "set", "add" and "remove" after "hot", the tags after "tag" ...), and the
/// names of files and directories after the commands that take a path ("open pl" to "open plot.md"; "cd" and the
/// directory of "copy" and "move" take directories only). Tab again gives the next name that fits, and after the last
/// of them what was typed; Shift+Tab goes back. A name that is the only one that fits is taken: Tab then goes on from
/// it (into a directory: "Draft/"). A name with "*" or "?" in it is a pattern ("*151*" to "Beeline-v151.md"), and with
/// nothing typed the files changed last come first (setting "recentfirst"). This class does not touch the console
/// </summary>
internal sealed class ShellCompletion
{
    private readonly Func<string> _directory;
    private readonly Func<string, string> _fullPath;
    private string _shown = string.Empty; // What the last completion gave: another text starts over
    private string _before = string.Empty; // The text in front of the word completed
    private string _typed = string.Empty; // The word as it was typed
    private List<string> _matches = [];
    private int _index = -1; // The match shown (-1: what was typed)
    private bool _active;
    private List<string> _words = []; // The words after the command, as typed

    private bool _inputTyped; // The command was typed as "input" (not "a" or "i"): "before" can follow it

    private bool _letterTyped; // The command was typed as a letter of a short program ("x", "s"), not a short form

    /// <summary>
    /// The file a word typed stands for, as the commands take it (a row of the last list, $file ...): for the headings
    /// of "shift" and "lines". Without it, the word is a path
    /// </summary>
    internal Func<string, string>? FileOf { get; init; }

    /// <param name="directory">The directory the shell is in</param>
    /// <param name="fullPath">A path typed as a full path (as the shell takes it: from its directory, "~")</param>
    internal ShellCompletion(Func<string> directory, Func<string, string> fullPath)
    {
        _directory = directory;
        _fullPath = fullPath;
    }

    // What follows a command: a path (a file or a directory), a directory, or words
    private enum Kind
    {
        None,
        Path,
        Directory,
        Words,
        PathOrWords,
        PathThenWords,
        QuotedWords,
        DirectoryOrOptions, // A directory; a word that starts with "-": the options, then the directories that fit
        PathOrOptions, // A file or directory; a word that starts with "-": the options, then the names that fit
        Names // Words, or those a pattern fits ("chapter-*" to "chapter-1.md"), in quotes with a blank in them
    }

    // What "clip" copies
    private static readonly string[] ClipKinds = ["path", "name", "text", "lines", "words"];

    // What can follow a tag: a search in the names of its files, or in their lines
    private static readonly string[] TagSearchWords = ["filter", "-t"];

    // Where "peek" puts its window
    // (print takes them too, after a file also)
    private static readonly string[] PeekPlaces = ["top", "middle", "bottom", "all"];

    /// <summary>
    /// The line after Tab (forward) or Shift+Tab: the word at its end completed, or the line as it was
    /// </summary>
    internal string Next(string text, bool forward)
    {
        if (!_active || !string.Equals(text, _shown, StringComparison.Ordinal))
        {
            _active = false;
            _index = -1;
            if (!Start(text)) return text;
            _active = true;
        }

        var count = _matches.Count + 1;
        _index = (_index + 1 + (forward ? 1 : count - 1)) % count - 1;
        _shown = _before + (_index < 0 ? _typed : _matches[_index]);
        // The only name that fits is taken: Tab goes on from it
        if (_matches.Count == 1) _active = false;
        return _shown;
    }

    // Find the words that fit the word at the end of the line (false: none)
    private bool Start(string text)
    {
        // "!3", "!!", "again 3": the command it runs, put on the line to be changed before Enter
        // ("again x": no number, completed as words: "again filter")
        if (ShellSession.AgainNumber(text) is { } number && number != 0)
        {
            var kept = CommandHistory.Of();
            if (number < 1 || number > kept.Count) return false;
            _before = string.Empty;
            _typed = text;
            _matches = [kept[number - 1]];
            return true;
        }

        var (before, word) = LastWord(text);
        _before = before;
        _typed = word;
        // $name: the names of the registers, anywhere on the line
        if (word.StartsWith('$') && !word.Contains('"'))
        {
            // (the file edited by hand since the last command: its names)
            ShellRegisters.Refresh();
            // ($clip when clip has copied a text)
            // (and those set by Beeline that have a value now: $clip when something is copied, $file ...)
            var names = ShellRegisters.All.Keys.Concat(ShellRegisters.Reserved.Where(name => ShellRegisters.Get(name) is not null));
            _matches = Fitting(names.Order(StringComparer.Ordinal).Select(name => "$" + name), word);
            return _matches.Count > 0;
        }

        var words = ShellSession.Words(before);
        if (words.Count == 0)
        {
            // The name of a command (not a word in quotes)
            if (word.StartsWith('"')) return false;
            _matches = Fitting(Commands.Names(), word);
            return _matches.Count > 0;
        }

        // ("+12= " and Tab: as after "lines $file 12 replace ")
        if (words[0] is ['+', .., '='] && PlusCommand.Is(words[0])) words = ["lines", "$file", words[0][1..^1], "replace", .. words.Skip(1)];
        // (a letter alone as typed, a capital is another letter; a short form completes as the verbose command it runs: "h -"
        // as "history -", "pb storm" as "peek back storm", "i " as "input before ")
        // ("p^ pl", "p10-25 pl": a short program of print, with a file after a blank, completes the file as trim does: a
        // path, and nothing after it)
        if (words[0].Length > 1 && words[0][0] == 'p' && !Commands.IsKnown(words[0]) &&
            CommandLanguage.ReadProgram(words[0]).Commands is [var printed] && printed.StartsWith("print ", StringComparison.Ordinal))
        {
            words = ["trim", .. words.Skip(1)];
        }

        var command = words[0].Length == 1 ? words[0] : words[0].ToLowerInvariant();
        List<string> leading = [];
        // (a letter of the short language too: "o plo" as "open plo", "s " as "replace % ")
        if ((ShellSession.ShortFormsOf.FirstOrDefault(form => form.Short == command).Command ??
             (command.Length == 1 ? CommandLanguage.LetterCommand(command[0]) : null)) is { } verbose)
        {
            var parts = verbose.Split(' ');
            command = parts[0];
            leading = [.. parts.Skip(1)];
        }

        // (the words as typed: the file of shift is read by its name, in its letter case. "input before notes.md" as "i
        // notes.md": before is read off, as the short form puts it)
        _words = [.. words.Skip(1)];
        _inputTyped = words[0].Equals("input", StringComparison.OrdinalIgnoreCase);
        _letterTyped = words[0].Length == 1 && ShellSession.ShortFormsOf.All(form => form.Short != words[0]) &&
                       CommandLanguage.LetterCommand(words[0][0]) is not null;
        if (_inputTyped && _words is [var first, ..] && first.Equals("before", StringComparison.OrdinalIgnoreCase))
        {
            leading = ["before"];
            _words.RemoveAt(0);
        }
        // ("word @ 2 " and Tab: "@" is the file and the line, so it counts as two words, as "word notes.md +12 2 ")
        if (ShellSession.TakesAt.Contains(command))
        {
            var file = _words.FindIndex(w => w is not ("-p" or "-s") && !(command is "input" or "a" && w == "-e"));
            if (file >= 0 && _words[file] == "@") _words.Insert(file + 1, "+0");
        }

        // ("lines +20 " and Tab: the file left out is $file, as the command takes it, so the words after it are counted
        // as after "lines $file +20 ")
        if (FileLeftOutAt(command, _words) is { } leftOut) _words.Insert(leftOut, "$file");

        List<string> lowered = [.. leading, .. _words.Select(w => w.ToLowerInvariant())];
        var (kind, choices) = After(command, lowered);
        _matches = kind switch
        {
            Kind.Path => PathsFitting(word, false),
            Kind.Directory => PathsFitting(word, true),
            // (a word that is no option after the paths: "input bef" is before)
            Kind.PathOrOptions => word.StartsWith('-')
                ? [.. Fitting(choices, word), .. PathsFitting(word, false)]
                : [.. PathsFitting(word, false), .. Fitting(choices.Where(choice => !choice.StartsWith('-')), word)],
            Kind.DirectoryOrOptions => word.StartsWith('-')
                ? [.. Fitting(choices, word), .. PathsFitting(word, true)]
                : PathsFitting(word, true),
            Kind.Words => Fitting(choices, word),
            Kind.PathOrWords => [.. Fitting(choices, word), .. PathsFitting(word, false)],
            Kind.PathThenWords => [.. PathsFitting(word, false), .. Fitting(choices, word)],
            // (a word with a blank in it in quotes: fitting what is typed after a quote)
            Kind.QuotedWords => [.. Fitting(choices, word.TrimStart('"')).Select(w => ShellSession.NeedsQuotes(w) ? ShellSession.Quoted(w) : w)],
            Kind.Names => [.. NamesFitting(choices, word.TrimStart('"')).Select(w => ShellSession.NeedsQuotes(w) ? ShellSession.Quoted(w) : w)],
            _ => []
        };
        return _matches.Count > 0;
    }

    /// <summary>
    /// Where the file is left out in the words typed after a command (those before the word being completed), as the
    /// command takes it (ShellSession.WithAt and FileLeftOut): lines first ("lines +20", "change 4-6", "shift +12",
    /// "c 4-6", "get 20-37"), a place first ("insert top", "blank bottom", "input +12", "input -e +12"), a line and
    /// the words first ("word 12 9", not "word 9 replace", the words of $line), and the lines of "clip lines" and "clip
    /// words". A word that is a file here is that file. Null when the file is given, or not left out
    /// </summary>
    internal int? FileLeftOutAt(string command, IReadOnlyList<string> words)
    {
        bool NotFile(string word) => !File.Exists(_fullPath(word.Trim('"')));
        bool LinesAt(int at) => words.Count > at && ShellSession.IsLinesWord(words[at]) && NotFile(words[at]);
        bool PlaceAt(int at) => words.Count > at &&
                                (ShellSession.IsPlusLine(words[at], out _) || ShellSession.IsEndWord(words[at])) &&
                                NotFile(words[at]);
        // (one line, "12" or "+12", as word and clip words take it)
        bool LineAt(int at) => words.Count > at && ShellSession.IsOneLineWord(words[at]) && NotFile(words[at]);
        var blanks = words.Count > 0 && words[0] == "-p" ? 1 : 0;
        return command switch
        {
            "lines" or "change" or "shift" or "shift!" or "retype" or "get" when LinesAt(0) => 0,
            "insert" or "blank" when PlaceAt(0) => 0,
            "input" when words.Count > 0 && words[0] == "-e" => PlaceAt(1) ? 1 : null,
            "input" when PlaceAt(0) => 0,
            "word" when words.Count >= blanks + 2 && LineAt(blanks) &&
                !ShellSession.WordActions.Contains(words[blanks + 1].ToLowerInvariant()) => blanks,
            "clip" when words.Count > 0 && words[0].ToLowerInvariant() == "lines" && LinesAt(1) => 1,
            "clip" when words.Count > 0 && words[0].ToLowerInvariant() == "words" =>
                words.Count > 1 && words[1] == "-p" ? LineAt(2) ? 2 : null : LineAt(1) ? 1 : null,
            _ => null
        };
    }

    // What the word after a command and the words after it (lowercase) can be
    private (Kind Kind, IEnumerable<string> Words) After(string command, IReadOnlyList<string> after)
    {
        var none = Enumerable.Empty<string>();
        var position = after.Count;
        // (x and s take lines or texts of $file, never a file or an option: "x 4-6 " offers no cut, x cuts)
        if (_letterTyped && command is "clip" or "replace") return (Kind.None, none);
        switch (command)
        {
            case "cd":
                return (position == 0 ? Kind.Directory : Kind.None, none);
            case "ls":
                // ("ls -a -l notes": the directory after the options; "ls -" and Tab: the options not given yet. The
                // words as typed: "-D" is not an option, as ls takes them)
                return _words.All(word => word is "-a" or "-l" or "-d" or "-s")
                    ? (Kind.DirectoryOrOptions, new[] { "-a", "-l", "-d", "-s" }.Except(_words))
                    : (Kind.None, none);
            case "open":
            case "edit":
                return (position == 0 ? Kind.Path : Kind.None, none);
            // ("protect off", "protect on")
            case "protect":
                return position == 0 ? (Kind.Words, ["on", "off"]) : (Kind.None, none);
            // ("buffer notes.md", "buffer new"; "write draft.md")
            case "buffer":
                return position == 0 ? (Kind.PathThenWords, ["new"]) : (Kind.None, none);
            case "write":
                return (position == 0 ? Kind.Path : Kind.None, none);
            // ("p @": the line you are at, "p top"; "p notes.md bottom": a file first. Numbers are typed)
            case "print":
                return position switch
                {
                    0 => (Kind.PathThenWords, ["@", .. PeekPlaces, "again"]),
                    // (after a file or a row alone: not after a place, @, lines or a text, "p top", "p 4-6")
                    1 when after[0] is not "@" && (!after[0].StartsWith('/') || after[0].IndexOfAny(['/', '\\'], 1) > 0) && !PeekPlaces.Contains(after[0], StringComparer.OrdinalIgnoreCase) &&
                           (after[0].All(char.IsAsciiDigit) || !after[0].All(c => char.IsAsciiDigit(c) || c is '-' or ',' or '+')) =>
                        (Kind.Words, PeekPlaces),
                    _ => (Kind.None, none)
                };
            case "peek":
                // ("peek bottom": the file peeked last; "peek plot.md middle"; the files first, as with nothing typed
                // the files changed last come first)
                // ("peek back intro": the names of the peeks saved)
                if (position == 1 && after[0].Equals("back", StringComparison.OrdinalIgnoreCase))
                {
                    PeekMarks.Load();
                    return (Kind.Words, PeekMarks.Saved.Select(entry => entry.Name).Where(name => name.Length > 0));
                }

                if (position == 1 && after[0].Equals("save", StringComparison.OrdinalIgnoreCase))
                    return (Kind.Words, ["-d"]);
                // ("peek recall": nothing after it)
                if (position >= 1 && after[0].Equals("recall", StringComparison.OrdinalIgnoreCase)) return (Kind.None, none);
                // ("peek save -d storm": the names of the peeks saved)
                if (position == 2 && after[0].Equals("save", StringComparison.OrdinalIgnoreCase) && after[1] == "-d")
                {
                    PeekMarks.Load();
                    return (Kind.Words, PeekMarks.Saved.Select(entry => entry.Name).Where(name => name.Length > 0));
                }

                if (position == 1 && after[0].Equals("saved", StringComparison.OrdinalIgnoreCase))
                    return (Kind.Words, ["filter", "-t"]);
                // ("peek saved filter ch -t": -t after the text of filter)
                if (position == 3 && after[0].Equals("saved", StringComparison.OrdinalIgnoreCase) &&
                    after[1].Equals("filter", StringComparison.OrdinalIgnoreCase))
                    return (Kind.Words, ["-t"]);
                // ("peek -w notes.md", "peek -x notes.md /...", "peek -n notes.md": the file after -w, -x or -n)
                if (position == 1 && after[0] is "-w" or "-x" or "-n") return (Kind.PathThenWords, PeekPlaces);
                if (position == 2 && after[0] is "-w" or "-x" or "-n") return (Kind.Words, PeekPlaces);
                return position switch
                {
                    0 => (Kind.PathThenWords, PeekPlaces.Concat(ShellSession.PeekMarkWords).Append("unmark").Append("-w").Append("-x").Append("-n")),
                    1 => (Kind.Words, PeekPlaces),
                    _ => (Kind.None, none)
                };
            case "file":
                // ("file plot.md > $other": ">" after the file; $ and Tab the registers; "file plot.md bottom": at
                // the last line)
                if (position == 1) return (Kind.Words, [">", "top", "bottom"]);
                return (position == 0 ? Kind.Path : Kind.None, none);
            case "line":
                return (position == 0 ? Kind.Words : Kind.None, ["top", "bottom"]);
            case "convert":
                // The file, then what it is made: utf8, bom (on, off), lf, crlf
                // (the first word of each target, then the second after it: "bom", then "on" or "off")
                if (position == 1)
                    return (Kind.Words, ShellSession.ConvertTargets.Select(target => target.Split(' ')[0]).Distinct());
                if (position == 2)
                {
                    return (Kind.Words, ShellSession.ConvertTargets.Where(target =>
                            target.StartsWith(_words[1] + " ", StringComparison.OrdinalIgnoreCase))
                        .Select(target => target.Split(' ')[1]));
                }

                return (position == 0 ? Kind.Path : Kind.None, none);
            case "path":
            case "name":
            case "info":
            case "delete":
            case "format":
            case "trim":
            case "trim!":
            case "change":
            case "retype":
            case "get":
                return (position == 0 ? Kind.Path : Kind.None, none);
            case "rename":
                // The new name: the name it has now, to change ("rename file1.md " and Tab: "file1.md")
                if (position == 1) return (Kind.QuotedWords, NameOf(_words[0]));
                return (position == 0 ? Kind.Path : Kind.None, none);
            // ("spell notes.md", "spell -a", "spell add", "spell off", the languages; then the languages after a file)
            case "spell":
                return position switch
                {
                    0 => (Kind.PathThenWords, ["-a", "add", "off", .. SpellChecker.AvailableLanguages(ShellSession.SpellDirectory)]),
                    1 when after[0] is not ("-a" or "add" or "off") && !after[0].All(char.IsAsciiDigit) =>
                        (Kind.Words, SpellChecker.AvailableLanguages(ShellSession.SpellDirectory)),
                    1 when after[0] == "-a" => (Kind.Path, none),
                    _ => (Kind.None, none)
                };
            case "words":
            case "word":
                {
                    // ("-p" first: words between blanks) The file, the line and the words (typed), then what is done
                    var p = position > 0 && _words[0] == "-p" ? 1 : 0;
                    if (position == 0) return (Kind.PathOrWords, ["-p"]);
                    if (command == "word" && position == p + 3)
                        return (Kind.Words, ShellSession.WordActions);
                    // ("move before 6", "move after 11")
                    if (command == "word" && position == p + 4 && _words.Count > p + 3 &&
                        _words[p + 3].Equals("move", StringComparison.OrdinalIgnoreCase))
                        return (Kind.Words, ["before", "after"]);
                    return (position == p ? Kind.Path : Kind.None, none);
                }
            // ("grab r" and Tab: remove; then the file)
            // ("select grow end 3", "selection cut", "cursor end")
            case "select":
                return position == 0 ? (Kind.Words, ["grow", "shrink", "to", "word", "none"])
                    : position == 1 && after[0].ToLowerInvariant() is "grow" or "shrink" ? (Kind.Words, ["start", "end"])
                    : position == 1 && after[0].ToLowerInvariant() == "to" ? (Kind.Words, ["end", "start", "top", "bottom", "word", "back", "wordend"])
                    : position == 2 && after[0].ToLowerInvariant() == "to" && after[1].ToLowerInvariant() is "word" or "back" or "wordend" ? (Kind.Words, ["-p"])
                    : position == 1 && after[0].ToLowerInvariant() == "word" ? (Kind.Words, ["-p"]) : (Kind.None, none);
            case "selection":
                return position == 0 ? (Kind.Words, ["cut", "copy", "paste", "put", "delete", "upper", "lower", "title", "clear"]) : (Kind.None, none);
            case "cursor":
                return position == 0 ? (Kind.Words, ["start", "end", "top", "middle", "bottom", "up", "down", "left", "right", "word", "back", "wordend", "put", "repeat", "paste", "break"])
                    : position == 1 && after[0].ToLowerInvariant() is "word" or "back" or "wordend" ? (Kind.Words, ["-p"]) : (Kind.None, none);
            case "grab":
                return position == 0 ? (Kind.PathThenWords, ["remove", "clear"]) : (Kind.Path, none);
            // (a file, lines, the other file and lines: the files completed)
            case "split":
                return (position <= 3 ? Kind.Path : Kind.None, none);
            // ("diff -w", then the two files)
            case "diff":
                return position switch
                {
                    0 => (Kind.PathThenWords, ["-w"]),
                    1 or 2 => (Kind.Path, none),
                    _ => (Kind.None, none)
                };
            case "copy":
            case "move":
                return position switch
                {
                    0 => (Kind.Path, none),
                    1 => (Kind.Directory, none),
                    _ => (Kind.None, none)
                };
            case "shift":
            case "shift!":
                {
                    // ("-s" first: a section) The file, the lines (typed) or the heading of the section, and the place:
                    // a heading of the file, top, bottom, up or down
                    var section = position > 0 && _words[0] == "-s" ? 1 : 0;
                    if (position == 0) return (Kind.PathOrWords, ["-s"]);
                    if (section == 1 && position == 2) return (Kind.Names, HeadingsOf(_words[1]));
                    if (position == section) return (Kind.Path, none);
                    return position - section == 2
                        ? (Kind.Names, HeadingsOf(_words[section]).Concat(["top", "bottom", "up", "down"]))
                        : (Kind.None, none);
                }
            case "lines":
                {
                    // The file, the lines (typed), ">" (typed), the other file, the place in it, and copy or cut; or ">" or
                    // ">>" and a register, and copy or cut (no place: a register has none). The arrow is where lines takes
                    // it, after the lines (LinesForm), not a ">" in a text
                    var arrow = ShellSession.LinesForm(after).Arrow;
                    if (position == 0) return (Kind.Path, none);
                    // After the lines (or "+10 5"): ">" for a copy, or what is done to the text in them
                    if (arrow < 0)
                    {
                        // ("sort -a", "sort -d": after "sort" as the word of what is done, not in a text)
                        var edit = ShellSession.LinesForm(after).Edit;
                        if (edit >= 0 && after[edit] == "sort" && position == edit + 1)
                            return (Kind.Words, ["-a", "-d"]);
                        // ("replace -x", "remove -x": a regular expression)
                        if (edit >= 0 && after[edit] is "replace" or "remove" && position == edit + 1)
                            return (Kind.Words, ["-x"]);
                        var what = position == 2 || (position == 3 && after[1].StartsWith('+'));
                        return (what ? Kind.Words : Kind.None,
                            [">", .. ShellSession.LineEdits]);
                    }

                    // (">>" adds to a register alone: no file offered; a register is typed with $, offered as names are)
                    var adds = after[arrow] == ">>";
                    if (position == arrow + 1) return (adds ? Kind.None : Kind.Path, none);
                    // (a register as lines takes it: a name of your own; a name set by Beeline, $file, is a file)
                    if (after.Count > arrow + 1 && after[arrow + 1] is ['$', .. var register] && ShellRegisters.IsName(register) &&
                        !ShellRegisters.IsReserved(register))
                        return (position == arrow + 2 ? Kind.Words : Kind.None, ["copy", "cut"]);
                    if (adds) return (Kind.None, none);
                    if (position == arrow + 2)
                        return (Kind.Names, new[] { "top", "bottom" }.Concat(HeadingsOf(_words[arrow + 1])));
                    return (position == arrow + 3 ? Kind.Words : Kind.None, ["copy", "cut"]);
                }
            // ("input before notes.md top", also "i notes.md top": as input, one word on)
            case "input" when after is ["before", ..]:
                return position switch
                {
                    1 => (Kind.Path, none),
                    2 => (Kind.Words, ["top", "bottom"]),
                    _ => (Kind.None, none)
                };
            // ("a -e" as "input -e": a is input)
            case "input" when _words.Count > 0 && _words[0] == "-e" && position > 0:
                return position switch
                {
                    1 => (Kind.Path, none),
                    // ("input -e +3": the line given; a place only after a file)
                    2 when !ShellSession.IsLine(_words[1]) => (Kind.Words, ["top", "bottom"]),
                    _ => (Kind.None, none)
                };
            case "input" when position == 0:
                return (Kind.PathOrOptions, _inputTyped ? ["-e", "before"] : ["-e"]);
            case "insert":
            case "blank":
            case "input":
                return position switch
                {
                    0 => (Kind.Path, none),
                    1 => (Kind.Words, ["top", "bottom"]),
                    _ => (Kind.None, none)
                };
            case "history":
            case "recent":
                {
                    // The options not given yet, after the options only ("recent -s -n", "hist -l filter draft")
                    if (after.Take(position).Any(word => !word.StartsWith('-'))) return (Kind.None, none);
                    var options = new[] { "-l", "-s", "-f", "-n" }.Except(after.Take(position));
                    if (command != "recent") return (Kind.Words, options.Append("filter"));
                    // (the peeks alone have no sizes)
                    if (after.Take(position).Contains("-p")) return (Kind.Words, options.Where(option => option != "-s"));
                    return (Kind.Words, after.Take(position).Contains("-s") ? options : options.Append("-p"));
                }
            case "tag":
                {
                    // "tag " and Tab: what tag does, then the tags; after add and remove a file, then the tags; after
                    // rename and clear the tags
                    FileTags.Load();
                    var tags = FileTags.All().Select(pair => pair.Tag);
                    if (position == 0)
                    {
                        return (Kind.Words, new[] { "add", "remove", "rename", "clear", "-l", "filter", "-t" }.Concat(tags));
                    }

                    // ("tag -l " and Tab: the tags; after a tag, "filter" and "-t")
                    var first = after[0] == "-l" ? 1 : 0;
                    if (position == first) return (Kind.Words, tags);
                    if (position == first + 1 && !TagSearchWords.Contains(after[first]) &&
                        !ShellSession.TagActions.Contains(after[first]))
                    {
                        return (Kind.Words, TagSearchWords);
                    }

                    var action = after[0];
                    if (action is "add" or "remove") return position == 1 ? (Kind.Path, none) : position == 2 ? (Kind.Words, tags) : (Kind.None, none);
                    return action is "rename" or "clear" && position == 1 ? (Kind.Words, tags) : (Kind.None, none);
                }
            case "replace":
                // ("replace -n -i notes.md ...": the file after the options; "replace -" and Tab: the options)
                return _words.All(ShellSession.ReplaceOptions.Contains)
                    ? (Kind.PathOrOptions, ShellSession.ReplaceOptions.Except(_words))
                    : (Kind.None, none);
            case "tags":
                return (position == 0 ? Kind.Words : Kind.None, ["-f", "clear", "filter", "-t"]);
            // ("nav b" and Tab: back)
            case "nav":
                return (position == 0 ? Kind.Words : Kind.None, ["back", "forward"]);
            case "hotlist":
                if (position == 0) return (Kind.Words, ["add", "remove", "filter"]);
                return (position == 1 && after[0] is "add" or "remove" ? Kind.Directory : Kind.None, none);
            case "set":
                // The names of the settings, then the values the setting can have, when it has a few to choose from
                if (position == 0) return (Kind.Words, FileIo.ParseSettings(FileIo.SettingsText()).Keys);
                return position == 1 && SettingValues(after[0]) is { } values ? (Kind.Words, values) : (Kind.None, none);
            case "preset":
                // The words and the names; after show and delete the names, and "look" after a name
                if (position == 0) return (Kind.Words, Presets.Words.Concat(Presets.All().Select(preset => preset.Name)));
                if (after[0] == "delete") return (position == 1 ? Kind.Words : Kind.None, Presets.All().Where(preset => preset.Path is not null).Select(preset => preset.Name));
                if (after[0] == "show" && position == 1) return (Kind.Words, Presets.All().Select(preset => preset.Name));
                return (position == (after[0] == "show" ? 2 : 1) && after[0] is not ("save" or "back" or Presets.LookWord) ? Kind.Words : Kind.None, [Presets.LookWord]);
            case "clip":
                // The kind, or a path ("clip 3" copies the path)
                if (position == 0) return (Kind.PathOrWords, ClipKinds);
                // ("clip words -p notes.md": the file after -p)
                if (after[0] == "words" && position == 1) return (Kind.PathOrWords, ["-p"]);
                if (after[0] == "words" && position == 2 && after[1] == "-p") return (Kind.Path, none);
                // ("clip words notes.md 12 6-9 cut": the words taken out too; "clip words @ 6-9 cut": @ is the file
                // and the line)
                if (after[0] == "words" && after.Count > 1)
                {
                    var file = after[1] == "-p" ? 2 : 1;
                    if (after.Count > file && position == file + (after[file] == "@" ? 2 : 3))
                        return (Kind.Words, ["cut"]);
                }
                // ("clip lines notes.md 4-6 cut", "clip lines notes.md +100 20 cut": the lines taken out too)
                // (also after "+100", one line, where a number of lines can follow too: a number is no word to complete)
                if (after[0] == "lines" && position is 3 or 4 && !after[^1].Equals("cut", StringComparison.OrdinalIgnoreCase))
                    return (Kind.Words, ["cut"]);
                return (position == 1 && ClipKinds.Contains(after[0]) ? Kind.Path : Kind.None, none);
            case "reg":
                if (position == 0) return (Kind.Words, new[] { "-d", "-t" }.Concat(ShellRegisters.All.Keys));
                // ("reg notes = ...", "reg notes += ...")
                if (position == 1 && after[0] != "-d") return (Kind.Words, ["=", "+="]);
                return (position == 1 && after[0] == "-d" ? Kind.Words : Kind.None,
                    new[] { "all" }.Concat(ShellRegisters.All.Keys));
            case "again":
                return (position == 0 ? Kind.Words : Kind.None, ["filter", "edit"]);
            case "find":
                {
                    // The options not given yet, before the name ("find -f -t storm"); after -t the text
                    if (after.Take(position).Any(word => !word.StartsWith('-') || word == "-t")) return (Kind.None, none);
                    // (-h is for a search made now, -r makes the last one again: not both)
                    var given = after.Take(position).ToList();
                    var options = new[] { "-l", "-f", "-b", "-d", "-h", "-r", "-x", "-t" }.Except(given);
                    if (given.Contains("-h") || given.Contains("-x")) options = options.Except(["-r"]);
                    if (given.Contains("-r")) options = options.Except(["-h", "-x", "-t"]);
                    return (Kind.Words, options);
                }
            case "run":
                {
                    // (a file of commands, after the options -y and -r n; $ and Tab the registers; "run -" and Tab: -y,
                    // -r. After -r a number: nothing to complete)
                    List<string> given = [];
                    for (var i = 0; i < _words.Count; i++)
                    {
                        if (_words[i] == "-y")
                        {
                            given.Add("-y");
                        }
                        else if (_words[i] == "-r" && i + 1 < _words.Count && _words[i + 1].Length > 0 &&
                                 (_words[i + 1].All(char.IsAsciiDigit) || _words[i + 1].StartsWith('$')))
                        {
                            given.Add("-r");
                            i++;
                        }
                        else
                        {
                            return (Kind.None, none);
                        }
                    }

                    return (Kind.PathOrOptions, new[] { "-y", "-r" }.Except(given));
                }
            case "macro":
                // ("macro -" and Tab: -d; "macro f": filter)
                return (position == 0 ? Kind.Words : Kind.None, ["-d", "filter"]);
            case "about":
                return (position == 0 ? Kind.Words : Kind.None, ["license"]);
            case "help":
                // ("help -" and Tab: -t, to search the rows of help; "help sh": short, a part of help)
                return (position == 0 ? Kind.Words : Kind.None, ["-t", .. ShellSession.HelpParts, .. Commands.Names()]);
            default:
                return (Kind.None, none);
        }
    }

    // The words that start with what is typed, or that a pattern typed fits ("*ch*"), as they are written; a pattern
    // that fits none is a start of a word, as for files
    private static List<string> NamesFitting(IEnumerable<string> words, string typed)
    {
        var list = words.ToList();
        if (!IsPattern(typed)) return Fitting(list, typed);
        var fitting = list.Where(word => PatternFits(typed, word.TrimEnd('/'))).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return fitting.Count > 0 ? fitting : Fitting(list, typed);
    }

    // The name of a file or directory as typed (a row of the last list, $file, a path), for "rename"; none for a
    // path with characters a path cannot have
    private IEnumerable<string> NameOf(string typed)
    {
        try
        {
            var path = FileOf?.Invoke(typed) ?? _fullPath(typed.Trim('"'));
            var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            return name.Length > 0 ? [name] : [];
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return [];
        }
    }

    // The names of the headings of a file (for "shift"); none if it cannot be read
    private IEnumerable<string> HeadingsOf(string typed)
    {
        try
        {
            var path = FileOf?.Invoke(typed) ?? _fullPath(typed.Trim('"'));
            if (!File.Exists(path) || FileOperations.FileLength(path) > TextFile.MaxSize) return [];
            return [.. ShellSession.Headings(TextBuffer.Normalize(File.ReadAllText(path)), ShellSession.IsTypst(path)).Select(h => h.Name)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [];
        }
    }

    // The words that start with what is typed (not the word itself), as they are written
    private static List<string> Fitting(IEnumerable<string> words, string typed) =>
        [.. words.Where(word => word.StartsWith(typed, StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(word, typed, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    // The files and directories (or directories only) whose names start with the end of the word typed, in the
    // directory of the word ("Draft/no" in "Draft"), by name (letter case alike). A directory gets "/" after it, and a
    // name with a blank in it is put in quotes. Hidden ones (as ls leaves them out) only when the start of the name is
    // typed ("." for .git, "App" for AppData on Windows, "Lib" for Library on macOS), or a pattern starting with ".".
    // A name with "*" or "?"
    // is a pattern ("*151*", "plot?.md"; in the name only, not in the directories before it). With nothing typed, the
    // files changed last that are in the directory come first, the last changed first (directories: those the files are
    // in), then the others by name (setting "recentfirst")
    private List<string> PathsFitting(string word, bool directoriesOnly)
    {
        var typed = word.Trim('"');
        // ("\" is a separator on Windows only: on Linux and macOS it can be part of a name)
        var cut = OperatingSystem.IsWindows() ? Math.Max(typed.LastIndexOf('/'), typed.LastIndexOf('\\')) : typed.LastIndexOf('/');
        var folder = cut >= 0 ? typed[..(cut + 1)] : string.Empty;
        var start = typed[(cut + 1)..];
        var pattern = IsPattern(start);
        try
        {
            var directory = folder.Length == 0 ? _directory() : _fullPath(folder);
            if (!Directory.Exists(directory)) return [];
            var info = new DirectoryInfo(directory);
            var recent = start.Length == 0 && Shell.RecentFirst ? RecentIn(directory, directoriesOnly) : null;
            var hidden = start.StartsWith('.') || (start.Length > 0 && !pattern);
            var entries = info.EnumerateDirectories().Where(d => hidden || !FileOperations.IsHidden(d))
                .Select(d => (d.Name, IsDirectory: true))
                .Concat(directoriesOnly
                    ? []
                    : info.EnumerateFiles().Where(f => hidden || !FileOperations.IsHidden(f))
                        .Select(f => (f.Name, IsDirectory: false)))
                .ToList();
            var fitting = entries.Where(entry => pattern
                ? PatternFits(start, entry.Name)
                : entry.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase)).ToList();
            // (a pattern that fits nothing is a name typed: on Linux and macOS "notes?.md" can be one)
            if (pattern && fitting.Count == 0)
            {
                fitting = [.. entries.Where(entry => entry.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase))];
            }

            var names = fitting
                .OrderBy(entry => recent is null ? 0 : Rank(recent, entry.Name))
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(entry => folder + entry.Name + (entry.IsDirectory ? "/" : string.Empty))
                .Where(path => !string.Equals(path, typed, StringComparison.Ordinal))
                .Select(path => ShellSession.NeedsQuotes(path) ? ShellSession.Quoted(path) : path)
                .ToList();
            return names;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
                                       System.Security.SecurityException)
        {
            return [];
        }
    }

    /// <summary>
    /// True for a name with "*" (any characters) or "?" (one character) in it: a pattern for Tab
    /// </summary>
    internal static bool IsPattern(string name) => name.IndexOfAny(['*', '?']) >= 0;

    /// <summary>
    /// A filter fits a text (a command of again or of a macro): a pattern ("run *.txt") fits the whole text, and another
    /// filter is in it, letter case alike
    /// </summary>
    internal static bool TextFits(string filter, string text) =>
        IsPattern(filter) ? PatternFits(filter, text) : text.Contains(filter, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A pattern ("*" any characters, "?" one) fits a whole text, letter case alike. A "\" in it is the character
    /// itself (as in a path on Windows, or a name on Linux), not the escape character of .NET's patterns
    /// </summary>
    internal static bool PatternFits(string pattern, string text) =>
        System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern.Replace("\\", "\\\\"), text);

    // Where a name is in the files changed last (0: the last changed), after them all when it is not one of them
    private static int Rank(List<string> recent, string name)
    {
        var index = recent.FindIndex(r => FileOperations.NameComparer.Equals(r, name));
        return index < 0 ? int.MaxValue : index;
    }

    // The names in a directory of the files changed last (the last changed first): the files that are in it, or, for a
    // directory to complete, its directories that have them (in them or below)
    private static List<string> RecentIn(string directory, bool directoriesOnly)
    {
        FileHistory.Load();
        var names = new List<string>();
        foreach (var entry in FileHistory.Items)
        {
            string? name;
            if (directoriesOnly)
            {
                // ("~/novel" for "~/novel/chapters/02.md": "chapters")
                if (!FileOperations.IsInside(entry.Path, directory)) continue;
                var relative = Path.GetRelativePath(directory, entry.Path);
                var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                name = first.Length < relative.Length ? first : null;
            }
            else
            {
                name = FileOperations.SamePath(Path.GetDirectoryName(entry.Path) ?? string.Empty, directory)
                    ? Path.GetFileName(entry.Path)
                    : null;
            }

            // (letter case as the file system has it: "Notes.md" is not "notes.md" on Linux)
            if (name is not null && !names.Contains(name, FileOperations.NameComparer)) names.Add(name);
        }

        return names;
    }

    /// <summary>
    /// The text in front of the last word of a line, and that word: after the last blank, or from a double quote that
    /// is not closed ("open \"my no" gives "\"my no")
    /// </summary>
    internal static (string Before, string Word) LastWord(string text)
    {
        var quoted = false;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '"')
            {
                // (in quotes, "" is a quote: the word goes on)
                if (quoted && i + 1 < text.Length && text[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                if (!quoted) start = i;
                quoted = !quoted;
            }
            else if (char.IsWhiteSpace(text[i]) && !quoted)
            {
                start = i + 1;
            }
        }

        return (text[..start], text[start..]);
    }

    /// <summary>
    /// The values a setting can have, for Tab after "set name": true and false for a setting that is on or off, and the
    /// words of a setting that takes one of a few (editmode, texturecolor, newlineendings ...), and the common sizes for
    /// columns and rows. Null for another setting of a number, a path or a text
    /// </summary>
    internal static IReadOnlyList<string>? SettingValues(string name)
    {
        name = name.ToLowerInvariant();
        IReadOnlyList<string>? values = name switch
        {
            "editmode" => [Shell.PlainEditMode, Shell.VimEditMode],
            "frame" => [Shell.SystemFrame, Shell.DrawnFrame],
            "framestyle" => [.. Shell.FrameStyles],
            "colorscheme" => [.. ColorSchemes.All.Select(scheme => scheme.Name)],
            "texturecolor" => [.. WindowTexture.Names],
            "spelllang" => [.. SpellChecker.AvailableLanguages(ShellSession.SpellDirectory)],
            "cursornormal" or "cursorinsert" => [.. CursorColors.Colors.Keys],
            "cursorbar" => [.. CursorColors.Bars.Keys],
            "monochrome" => [.. Monochrome.Values],
            "gutter" => ["0", "1", "2", "3", "4"],
            "font" => ["1", "2"],
            "peeklines" => [Shell.AutoPeekLines],
            "prompt" => Shell.PromptForms,
            "scrollback" => ["1000", "5000", "10000", "0"],
            "columns" => ["80", "100", "120", "160"],
            "rows" => ["24", "32", "40", "50"],
            "texturerows" => ["all", "upper"],
            "newlineendings" => ["system", "lf", "crlf"],
            "filetype" => [.. FileOperations.FileTypes.Select(type => type.Extension.TrimStart('.'))],
            "language" => ["en", .. Lang.Available.Select(language => language.Code).Where(code => code != "en").Order(StringComparer.Ordinal)],
            "infoline" => [DialogText.BTrue, DialogText.BFalse],
            _ => null
        };
        if (values is not null) return values;
        // (a setting written as true or false is on or off)
        return FileIo.ParseSettings(FileIo.SettingsText()).TryGetValue(name, out var value) &&
               Tools.TrimToLower(value) is DialogText.BTrue or DialogText.BFalse
            ? [DialogText.BTrue, DialogText.BFalse]
            : null;
    }
}
