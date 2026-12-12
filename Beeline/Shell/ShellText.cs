namespace Beeline;

/// <summary>
/// The commands of the shell that work on the whole text of a file (trim), tell about a file (info), and show or
/// change the settings (set)
/// </summary>
internal sealed partial class ShellSession
{
    // "trim notes.md", "trim! notes.md": the blank space at line ends removed (see TextLines.Trimmed), and the file
    // saved when it changed (its line endings and byte order mark kept). Only a file in UTF-8
    private void ChangeText(string argument, string command)
    {
        var words = Words(argument);
        if (words.Count != 1)
        {
            Error(Lang.F("Give one file: {0} 3", command));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;

        // (Markdown keeps its line breaks)
        var text = TextLines.Trimmed(file.Text, TextLines.IsMarkdown(item.Path), command == "trim!", out var message);
        if (text == file.Text)
        {
            LastList = [item];
            Line(Lang.F("{0}: {1}", item.Path, message));
            return;
        }

        if (!SavedEdit(file, text, "Trim", item.Path)) return;

        LastList = [item];
        Line(Lang.F("{0}: {1}", item.Path, message));
    }

    // "insert notes.md top Buy milk", "insert 3 bottom - one more", "insert notes.md +12 A new line": a line of text put
    // in a file without opening it: before the first line, after the last, or as line 12 (before the line that was
    // there; past the end: after the last). The text is all that follows the place, as typed. The file is saved with
    // its line endings and byte order mark; only a file in UTF-8, and not one Beeline uses. The file is then the last
    // list, at the line put in ("open 1")
    private void Insert(string argument)
    {
        // The file (a word, or in quotes), the place, and the rest of the line as the text
        var words = Words(argument);
        if (words.Count < 2)
        {
            Error(Lang.T("Give a file, where, and the text: insert notes.md bottom Buy milk"));
            return;
        }

        var rest = AfterWords(argument, 2);
        var at = InsertPlace(words[1]);
        if (at is null)
        {
            Error(Lang.F("Not a place in a file: {0} (top, bottom or +12)", words[1]));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;

        // (more than one line: $clip of lines copied)
        var added = LinesPutIn(rest);
        var count = added.Count;
        var (text, number) = WithLinesAt(file.Text, added, at.Value - 1);
        // (the path, never the text)
        if (!SavedEdit(file, text, "Insert", item.Path + ":" + number)) return;

        LastList = [new(item.Path, false, (number, 1))];
        // ("open 1" at the first line put in; @ at the last, so the next "insert @" goes after them)
        _line = number + Math.Max(count, 1) - 1;
        TellPutIn(item.Path, number, count);
    }

    // "blank", "blank 3", "blank notes.md +12 3", "blank notes.md bottom": blank lines put in (1, or as many as given,
    // at most as many as dup makes), to make room: alone (or "@"), after $line, as insert @ puts a line (see WithAt);
    // with a file and a place, as insert takes them. $line is then the last of them, so input goes on after them, and
    // the file is the last list at the first. As insert: the line endings of the file kept (a file without any: those
    // of the setting newlineendings), and its byte order mark; only a file in UTF-8, and not one Beeline uses
    private void Blank(string argument)
    {
        var words = Words(argument);
        var place = words.Count is 2 or 3 ? InsertPlace(words[1]) : null;
        var count = 1;
        if (place is null || (words.Count == 3 && (!IsNumber(words[2], out count) || count is < 1 or > TextLines.MaxCopies)))
        {
            Error(Lang.F("Give a file and where, or nothing, and how many (1 to {0}): blank, blank 3, blank notes.md +12 3",
                TextLines.MaxCopies));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;
        var (text, first) = WithLinesAt(file.Text, [.. Enumerable.Repeat(string.Empty, count)], place.Value - 1);
        // (the path, the line and how many)
        if (!SavedEdit(file, text, "Blank lines", item.Path + ":" + first + " x" + count)) return;

        // (the last list sets $file; $line the last of them)
        LastList = [new(item.Path, false, (first, 1))];
        _line = first + count - 1;
        TellPutIn(item.Path, first, count);
    }

    // What was put in told: "notes.md: line 5 put in", "notes.md: lines 5-7 put in"
    private void TellPutIn(string path, int first, int count) =>
        Line(count <= 1
            ? Lang.F("{0}: line {1} put in", path, first)
            : Lang.F("{0}: lines {1}-{2} put in", path, first, first + count - 1));

    // The place insert and input take: "top" (line 1), "bottom" (after the last), "+12" (as line 12); null for another
    private static int? InsertPlace(string word)
    {
        var where = word.ToLowerInvariant();
        return where switch
        {
            "top" => 1,
            "bottom" => int.MaxValue,
            _ => IsPlusLine(where, out var line) ? line : null
        };
    }

    // A number written with digits only ("12"; not "+12", " 12" or "1,2", which int.Parse takes too; null: none)
    internal static bool IsNumber(string? text, out int number) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
            out number);

    // "+12": a line written with digits ("+0" too), and its number: int.MaxValue for one too large for a number, which
    // is past the end of any file (the last line, or the bottom). False for another word ("++12", "+ 12", "+-1")
    internal static bool IsLine(string word, out int line)
    {
        line = 0;
        if (word.Length < 2 || word[0] != '+' || !word[1..].All(char.IsAsciiDigit)) return false;
        line = IsNumber(word[1..], out var number) ? number : int.MaxValue;
        return true;
    }

    internal static bool IsLine(string word) => IsLine(word, out _);

    // "+12": line 12 (from 1), as IsLine takes it, but not "+0"
    internal static bool IsPlusLine(string word, out int line) => IsLine(word, out line) && line > 0;

    // "top" or "bottom", an end of a file in the place of a line (any letter case). The commands and Tab take the same
    // words: a change here is a change of both
    internal static bool IsEndWord(string word) => word.ToLowerInvariant() is "top" or "bottom";

    // One line, "12" or "+12", as words, word and clip words take it (not a range "4-6"); the same for the commands and
    // for Tab
    internal static bool IsOneLineWord(string word) =>
        LinesToChange(word, out var first, out var last) && first == last && !word.Contains('-');

    // "-e" first, as written ("input -e notes.md +12"): a line edited first; "-e" in quotes is a name of a file
    internal static bool HasEditOption(string argument) =>
        Words(argument) is ["-e", ..] && argument.TrimStart().StartsWith("-e", StringComparison.Ordinal);

    // A dot command typed after the text of a line brought back to the prompt, left as it is ("start"): after a blank any
    // ("The ferry .u" takes off another word, "Next .d" deletes the line); right after the text all but .d ("The ferry was
    // late.k" goes a line up), so "Next.d" is text, never the line deleted
    private static (char Command, int? Line)? AppendedDot(string edited, string start)
    {
        if (start.Length == 0 || !edited.StartsWith(start, StringComparison.Ordinal)) return null;
        var added = edited[start.Length..];
        var appended = InputDot(added.TrimStart());
        return appended is { Command: 'd' } && added is not [' ' or '\t', ..] && !char.IsWhiteSpace(start[^1]) ? null : appended;
    }

    // The line that ends input: only "." (blanks after it too; one before it is text: " ." is put in)
    private static bool IsInputEnd(string line) => line.TrimEnd() == ".";

    // A dot command typed in input: ".u", ".e", ".d", ".p", ".?", ".k" or ".j" alone on the line (blanks after it
    // too), and the line it is given: ".e 13", ".d 13", ".u 13" (as .p numbers them), none for the others; null for a
    // line of text (".unity", "...", " .u")
    internal static (char Command, int? Line)? InputDot(string line)
    {
        var typed = line.TrimEnd();
        if (typed.Length < 2 || typed[0] != '.' || typed[1] is not ('u' or 'e' or 'd' or 'p' or '?' or 'k' or 'j')) return null;
        if (typed.Length == 2) return (typed[1], null);
        // (".e 13": a blank, then the number of the line. A number that is no line, 0, -1 or too big, is line 0: refused
        // as out of reach, never put in as text)
        if (typed[1] is not ('u' or 'e' or 'd') || typed[2] != ' ') return null;
        var given = typed[3..].Trim();
        if (IsNumber(given, out var number) && number > 0) return (typed[1], number);
        var digits = given.StartsWith('-') ? given[1..] : given;
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) ? (typed[1], 0) : null;
    }

    // A line without its last word (the words between blanks), and with the blanks before it, so the next word typed
    // goes after them: "Some text" is "Some ", "Some" is ""
    internal static string WithoutLastWord(string line)
    {
        var text = line.TrimEnd();
        var blank = text.LastIndexOfAny([' ', '\t']);
        return blank < 0 ? string.Empty : text[..(blank + 1)];
    }

    // "input", "input @", "input +12" (in $file), "input notes.md bottom", "input notes.md +12": the lines typed put
    // in the file one after another: alone (or "@"; "a" for short), after $line, as insert @
    // puts a line; "input before" ("i" for short) before $line, which goes down; "+12" as line 12 (see WithAt). A line
    // with only "." ends it, and so does the end of the input (Ctrl+D). Each line is written when it is typed, so none is lost; all are one
    // step of undo. The file is $file from the start, and the prompt is "$file" and the number the next line gets
    // ("$file:14> ": short, whatever the name of the file; "echo $file" tells the path). The lines are put in as
    // typed: no $name, and kept nowhere else (not in the commands typed, nor in the log). In a run, the lines after
    // "input" in the script; from a file or a pipe, the lines after it. As insert: the line endings and byte order mark
    // of the file kept, only a file in UTF-8, and not one Beeline uses; the file is then the last list, at the first
    // line put in, and $line is the last. "replacing" (c, see ChangeTyped): the lines typed go in before those lines,
    // which are taken out when input ends
    private void Input(string argument, string name, (int First, int Last)? replacing = null, (int First, int Last)? getting = null)
    {
        (string Path, int First, int Last)? shown;
        _breaksLines = true;
        try
        {
            shown = InputLines(argument, replacing, getting);
        }
        finally
        {
            _breaksLines = false;
        }

        // (".." ended it: the lines typed are shown, with $line and the last list as input left them)
        if (shown is { } typed) PeekTyped(typed.Path, typed.First, typed.Last);
    }

    // "..": the window of a peek with the lines typed in the middle (by the rows they take in the window; the odd row below
    // them), or moved on to the last line typed when they do not all fit. It is the last peek, and $peek
    private void PeekTyped(string path, int first, int last)
    {
        var (list, name, shown, other, line) = (_lastList, _listName, _listShown, _otherList, _line);
        // (without a window to tell the rows: by the lines a peek has)
        var count = last - first + 1;
        var from = count <= Shell.PeekLines ? Math.Max(1, first - (Shell.PeekLines - count) / 2) : last - Shell.PeekLines + 1;
        PeekLinesFrom(path, from, Shell.PeekLines, sized: DefaultPeekSize, around: (first, last));
        (_lastList, _listName, _listShown, _otherList, _line) = (list, name, shown, other, line);
    }

    // The lines of input, get and c: the file and the lines typed, when ".." ended them (null: not to be shown)
    private (string Path, int First, int Last)? InputLines(string argument, (int First, int Last)? replacing,
        (int First, int Last)? getting)
    {
        // ("input" alone, "input @", "i" and "input +12" are "$file +line", put in before: see WithAt)
        var words = Words(argument);
        // "input -e notes.md +12" ("input -e" alone: $line): line 12 at the prompt to edit first, then the lines typed
        // after it, as always. Only at a terminal: a line cannot be put before you to change in a script or a pipe.
        // "a -e" is the same ("a" is input, after the line); not "i", which is "input before": a line edited goes on
        // after it
        var edit = HasEditOption(argument);
        if (edit && _inputBefore)
        {
            Error(Lang.F("{0} -e is not taken: input -e edits a line, then goes on after it", "input before"));
            return null;
        }

        if (edit)
        {
            if (!Terminal || _runNext is not null)
            {
                Error(Lang.T("input -e edits a line at the prompt only: in a script, use change, then input"));
                return null;
            }

            words = [.. words.Skip(1)];
        }

        // A file without a place: "input notes.md" and "a notes.md" at the bottom, "i notes.md" at the top (before the
        // first line), and "input -e notes.md" the last line, to edit. (A word that starts with "+" is a line written
        // wrong, and "before" goes with input only: "input ++2" and "a before" are refused, not taken as files)
        if (words is [var fileOnly] && !fileOnly.StartsWith('+') &&
            !fileOnly.Equals("before", StringComparison.OrdinalIgnoreCase))
        {
            words.Add(_inputBefore ? "top" : "bottom");
        }

        // "a +45 some text", "input notes.md +12 some text": a text after the place is the first line, put at the prompt
        // to edit before Enter puts it in (in a script, a file or a pipe it is put in as it is). Not with -e, which
        // brings the line that is there, and not for c and get, which come here without one
        string? firstText = null;
        if (!edit && replacing is null && getting is null && words.Count > 2 && InsertPlace(words[1]) is not null)
        {
            firstText = AfterWords(argument, 2);
            words = [words[0], words[1]];
        }

        var place = words.Count == 2 ? InsertPlace(words[1]) : null;
        if (place is null)
        {
            Error(edit
                ? Lang.T("input -e takes a line: input -e, input -e +12, input -e notes.md, input -e notes.md +12")
                : Lang.T("Give a file and where, or nothing: input, input notes.md, input notes.md +12"));
            return null;
        }

        if (EditableFile(words[0]) is not { } editable) return null;
        var (item, file) = editable;
        var fileLines = LinesOfText(file.Text);
        var lineCount = fileLines.Count;
        // (the line to edit: "top" the first, "bottom" the last; one past the end is not there, also one too large for
        // a number)
        var editLine = 0;
        if (edit)
        {
            editLine = words[1].Equals("bottom", StringComparison.OrdinalIgnoreCase) ? lineCount : place.Value;
            if (editLine < 1 || editLine > lineCount)
            {
                var asked = words[1].Equals("bottom", StringComparison.OrdinalIgnoreCase) ? "1" : words[1].TrimStart('+');
                Error(lineCount switch
                {
                    0 => Lang.F("{0} has no lines to edit", item.Path),
                    1 => Lang.F("{0} has no line {1} to edit: it has one line", item.Path, asked),
                    _ => Lang.F("{0} has no line {1} to edit: it has {2} lines", item.Path, asked, lineCount)
                });
                return null;
            }
        }

        // (where the cursor is in the first line brought to the prompt; a text that is not there: no line is brought)
        int? cursorAt = null;
        if (_phrase is { } phrase)
        {
            var number = getting?.First ?? editLine;
            cursorAt = PlaceOfText(phrase, fileLines[number - 1], number);
            if (cursorAt is null) return null;
        }

        // (the lines of text after it are read here: from a file or a pipe they are not skipped, see SkipInputText)
        _inputExpected = false;
        // (the file keeps its ending: a line break at the end of the text only when it had one, or the last line is
        // blank)
        var endsWithBreak = file.Text.Length == 0 || TextBuffer.Normalize(file.Text).EndsWith('\n');
        var next = edit ? editLine + 1 : (int)Math.Min(place.Value, lineCount + 1L);
        // (the file the lines go in is $file, at the line before them, from the start: the prompt names $file)
        // ($cmd: not a file worked on, also when nothing is put in: $file and $line are put back when the command ends)
        var lineBefore = IsFile(item.Path) ? FileLine : null;
        if (IsCommandsFile(Path.GetFullPath(item.Path))) _commandsTouched = true;
        _file = Path.GetFullPath(item.Path);
        _line = next - 1;
        // The lines of this input are first to next - 1: with -e the line edited first, then the lines typed (.d takes
        // out only those: the line edited was there before)
        var first = edit ? editLine : next;
        var count = edit ? 1 : 0;
        // (a line was typed and deleted with .d: "no lines left", not "no line typed yet")
        var deleted = false;
        // (".." was typed: the lines are shown when input ends)
        var peekAfter = false;
        var firstTyped = edit ? first + 1 : first;
        // (.d takes out the lines typed, from this one: not the rest of a line that was there, broken with Shift+Enter)
        var firstTakenOut = firstTyped;
        var editedBefore = edit ? fileLines[editLine - 1] : null;
        // (get: the lines of the file from first to last are those of this input, each brought to the prompt in turn,
        // and no line is typed after them. The file as it was, to tell whether any of them changed)
        var textBefore = file.Text;
        if (getting is { } got)
        {
            first = got.First;
            next = got.Last + 1;
            count = next - first;
            firstTyped = next;
            firstTakenOut = next;
        }
        // (the dot commands only typed at a terminal: from a script, a file or a pipe the lines are text, up to ".")
        var dots = _runNext is null && Terminal;
        // English: "$file" is the name of the shell, the same in all languages
        // ("$buffer:14> " for the buffer)
        var promptName = Buffers.NameOf(item.Path) is { } bufferName ? "$" + bufferName : "$file";
        string PromptAt(int line) => promptName + ":" + line.ToString(System.Globalization.CultureInfo.InvariantCulture) + "> ";

        // The file written with a text: not when it was changed meanwhile by another program, or is
        // gone (then nothing is written over, it is told, and input stops)
        bool Written(string text, int line)
        {
            // (the path and the line, never the text)
            if (!Changed(item.Path, file) && SavedEdit(file, EndedAs(text, endsWithBreak), "Input", item.Path + ":" + line))
            {
                return true;
            }

            if (Changed(item.Path, file))
            {
                Error(Lang.F("{0} was changed meanwhile: the line is not put in, and input stops", item.Path));
            }

            // (from a file of commands or a pipe, the rest of the text is skipped, up to the ".": none of it is run
            // as a command)
            _inputExpected = !Terminal && _runNext is null;
            return false;
        }

        // (the keys of Vim: the prompt for a new line read in Normal mode at this column, after j went back to it)
        int? normalAt = null;
        // The line opened with o or O that is at the prompt (0: none)
        var openedLine = 0;
        // (-e: the line at the prompt first, as .e brings it; Ctrl+C leaves it, "." ends)
        bool ended;
        if (getting is not null)
        {
            // (get: the lines from the first, and it ends after the last: Enter goes on to the next line)
            DotCommand('e', first);
            ended = true;
        }
        else
        {
            ended = edit && !DotCommand('e');
        }
        // (the line read is text, whatever it reads as)
        var asText = false;
        // The next line: the text given after the place first, at the prompt to edit (Ctrl+C clears it, and the prompt
        // is empty; without line editing it is shown above the prompt, and Enter alone keeps it), then the lines typed
        string? ReadInputLine()
        {
            asText = false;
            if (firstText is not { } given) return ReadText(PromptAt(next), normalAt);
            firstText = null;
            // (in a script, and when the command was pasted with the lines after it, the text is a line as it is: also
            // ".", and no line after it is typed on to it)
            if (!dots || KeyPasted?.Invoke() == true)
            {
                asText = true;
                if (dots) ShowTyped?.Invoke(PromptAt(next) + given);
                return given;
            }

            var read = ReadAtPrompt(PromptAt(next), true, given, out var dropped, normalAt);
            if (dropped) return ReadText(PromptAt(next));
            return !LineEditing && read is (null or "") ? given : read;
        }

        while (!ended && ReadInputLine() is { } typed)
        {
            normalAt = null;
            // k and j in Normal mode (the keys of Vim): the line typed is put in, as Enter puts it, and input goes up
            // to the lines typed, as .k does; below the prompt there is no line, so j stays
            var move = dots && !asText ? LineMove : null;
            var open = dots && !asText ? LineOpen : null;
            var at = next;
            // ("." and ".." end input when Enter ended the line: left with o or O they are lines of text, as at a line
            // changed, or what is typed next would be read as a command)
            var entered = move is null && open is null && !asText;
            if (entered && IsInputEnd(typed)) break;
            if (entered && IsPeekEnd(typed))
            {
                peekAfter = true;
                break;
            }

            if (entered && dots && InputDot(typed) is { } command)
            {
                if (!DotCommand(command.Command, command.Line)) break;
                continue;
            }

            // O in Normal mode (the keys of Vim) at the prompt for a new line: the line typed is put in, and a blank line
            // above it, to type in at once (o puts in the line as Enter does, and the prompt for the next is below it)
            var openAbove = move is null && open is false;
            // Shift+Enter: the line broken at the cursor, both put in, and the second brought to the prompt to go on in
            var broken = move is null && open is null && dots && !asText ? _lineBreak : null;
            // (with a move: nothing typed is not a line, and "." or a dot command is not put in as text)
            if (move is null || (typed.Length > 0 && !IsInputEnd(typed) && InputDot(typed) is null))
            {
                List<string> added = openAbove ? [string.Empty, typed] : broken is { } parts ? [parts.First, parts.Second] : [typed];
                var (text, number) = WithLinesAt(file.Text, added, next - 1);
                if (!Written(text, number))
                {
                    if (broken is { } lost) ShowLost(number + 1, lost.Second);
                    break;
                }

                count += added.Count;
                next = number + added.Count;
                if (openAbove)
                {
                    openedLine = number;
                    if (!DotCommand('e', number)) break;
                    continue;
                }

                if (broken is { } second)
                {
                    cursorAt = second.Cursor;
                    if (!DotCommand('e', next - 1)) break;
                    continue;
                }
            }

            if (move is not { } moved) continue;
            if (moved.Lines > 0 || count == 0)
            {
                if (count == 0) NoLineTyped();
                normalAt = moved.Column;
                continue;
            }

            if (!DotCommand('e', Math.Max(first, at + moved.Lines), moved.Column)) break;
        }

        // A dot command: ".u" the last line typed back at the prompt, without its last word; ".e" all of it; ".d" the
        // last line typed taken out; ".p" the lines typed shown; ".?" the commands told. With a number ".e 13", ".u 13",
        // ".d 13": that line, as .p numbers it. ".k" the line above the prompt (the last typed, as .e), and at a line
        // being changed ".k" and ".j" go one line up and down. Only the lines of this input: those typed, and with -e
        // the line edited first (which .d leaves, as it was there before), never other lines of the file. After a line
        // changed, typing goes on at the end of the input. False when input ends (at the end of the input, or "."
        // while a line is changed, the line as it was; or the file changed meanwhile)
        bool DotCommand(char command, int? at = null, int? column = null)
        {
            if (command == '?')
            {
                Line(Lang.T(".u word off, .e edit, .d delete (.e 13: line 13), .k .j up, down, .p show, . ends, .. ends and peeks"));
                return true;
            }

            if (count == 0)
            {
                NoLineTyped();
                return true;
            }

            var last = next - 1;
            // (".k" at the prompt: the line above it, the last typed; ".j": none below the prompt)
            if (command == 'j')
            {
                Line(Lang.T("No line below: .k edits the last line typed"));
                return true;
            }

            if (command == 'k') command = 'e';
            var target = at ?? last;
            if (!Reachable(command, target)) return true;
            var lines = LinesOfText(file.Text);
            switch (command)
            {
                case 'p':
                    Rows(lines, first, last);
                    return true;
                case 'd':
                    if (!Written(WithLinesChanged(file.Text, target, target, null).Text, target)) return false;
                    Line(Lang.F("{0}: line {1} taken out", item.Path, target));
                    deleted = true;
                    count--;
                    next--;
                    return true;
                default:
                    {
                        // ('e', 'u': the line at the prompt, its number in the prompt. Enter writes it, Ctrl+C leaves it
                        // as it was, and the dot commands work there too: ".u" another word off, ".e" all of it back, ".d"
                        // the line deleted, ".k" and ".j" the line above and below, ".e 12" another line. Without line
                        // editing it is shown above the prompt: after .u what is typed goes after it, after .e it is typed
                        // again, and Enter alone keeps what is shown)
                        var line = lines[target - 1];
                        var adding = command == 'u';
                        var start = adding ? WithoutLastWord(line) : line;
                        // (gone to with k or j: in Normal mode, the cursor in the column it was in)
                        var normalColumn = column;
                        while (true)
                        {
                            var edited = ReadEdited(PromptAt(target), start, out var dropped, normalColumn, cursorAt);
                            cursorAt = null;
                            normalColumn = null;
                            if (edited is null)
                            {
                                // (a line opened with o or O, and left again: it was not there before)
                                if (dropped && target == openedLine)
                                {
                                    if (!Written(WithLinesChanged(file.Text, target, target, null).Text, target)) return false;
                                    count--;
                                    next--;
                                    if (target < firstTakenOut) firstTakenOut--;
                                }

                                openedLine = 0;
                                return dropped;
                            }

                            var openedHere = openedLine;
                            openedLine = 0;
                            // k and j in Normal mode (the keys of Vim): the line kept as it is now, as Enter keeps it,
                            // then the line above or below; below the last line, the prompt for a new line
                            if (LineMove is { } move)
                            {
                                if (edited != line && !Written(WithLinesChanged(file.Text, target, target, edited).Text, target))
                                {
                                    return false;
                                }

                                var other = Math.Max(first, target + move.Lines);
                                if (other > next - 1)
                                {
                                    // (input: the prompt for a new line. get: no line is typed after its lines, so j stays
                                    // at the last one, and says so; Enter there ends get)
                                    if (getting is null)
                                    {
                                        normalAt = move.Column;
                                        return true;
                                    }

                                    other = next - 1;
                                    if (other == target) Line(Lang.T("No line below: this is the last line of get (Enter ends it)"));
                                }
                                else if (other == target)
                                {
                                    Line(Lang.T("No line above: this is the first line of the input"));
                                }
                                Bring(other);
                                normalColumn = move.Column;
                                continue;
                            }

                            // o and O in Normal mode (the keys of Vim): the line kept, as Enter keeps it, and a blank line
                            // put in below it or above it, at the prompt to type in (in Insert mode)
                            if (LineOpen is { } below)
                            {
                                if (edited != line && !Written(WithLinesChanged(file.Text, target, target, edited).Text, target))
                                {
                                    return false;
                                }

                                var (opened, number) = WithLinesAt(file.Text, [string.Empty], below ? target : target - 1);
                                if (!Written(opened, number)) return false;
                                count++;
                                next++;
                                // (get: no line of the file is one that was typed)
                                if (getting is not null || number < firstTakenOut) firstTakenOut++;
                                Bring(number);
                                openedLine = number;
                                continue;
                            }

                            // Shift+Enter: the line broken at the cursor, and the second line brought to the prompt
                            if (_lineBreak is { } parts)
                            {
                                var above = parts.First == line ? file.Text : WithLinesChanged(file.Text, target, target, parts.First).Text;
                                var (text, number) = WithLinesAt(above, [parts.Second], target);
                                if (!Written(text, number))
                                {
                                    ShowLost(number, parts.Second);
                                    return false;
                                }

                                count++;
                                next++;
                                // (the rest of a line of the file is one that is not taken out, and a line put in above one
                                // moves it down)
                                if (getting is not null || number < firstTakenOut || (number == firstTakenOut && parts.Second.Length > 0)) firstTakenOut++;
                                Bring(number);
                                // (a blank line put in below, and left again: it was not there before)
                                openedLine = parts.Second.Length == 0 ? number : 0;
                                cursorAt = parts.Cursor;
                                continue;
                            }

                            // (Enter on the line as it is keeps it, also a line that reads as "." or a dot command: ".p" in
                            // a file, edited with -e, or "." left below a break)
                            var unchanged = LineEditing && edited == start;
                            if (!unchanged && IsInputEnd(edited)) return false;
                            if (!unchanged && IsPeekEnd(edited))
                            {
                                peekAfter = true;
                                return false;
                            }

                            // (a dot command typed alone, or after the text at the prompt left as it is)
                            if (!unchanged && (InputDot(edited) ?? AppendedDot(edited, start)) is { } again)
                            {
                                if (again.Command == 'd')
                                {
                                    // (a line .d cannot take out: the line stays at the prompt)
                                    var gone = again.Line ?? target;
                                    if (!Reachable('d', gone)) continue;
                                    return DotCommand('d', gone);
                                }
                                if (again.Command is 'p' or '?')
                                {
                                    DotCommand(again.Command);
                                    // (a blank line opened is still one to leave)
                                    openedLine = openedHere;
                                    continue;
                                }

                                // (another line: ".k" and ".j" one up and down, ".e 12" and ".u 12" that line)
                                var other = again.Command switch
                                {
                                    'k' => target - 1,
                                    'j' => target + 1,
                                    _ => again.Line ?? target
                                };
                                if (other != target)
                                {
                                    if (again.Command is 'k' or 'j' && (other < first || other > next - 1))
                                    {
                                        Line(other < first
                                            ? Lang.T("No line above: this is the first line of the input")
                                            : Lang.T("No line below: this is the last line of the input"));
                                        continue;
                                    }

                                    if (!Reachable(again.Command, other)) continue;
                                    Bring(other);
                                }

                                if (again.Command == 'e') (start, adding) = (line, false);
                                else if (again.Command == 'u') (start, adding) = (WithoutLastWord(start), true);
                                continue;
                            }

                            if (!LineEditing) edited = edited.Length == 0 ? start : adding ? start + edited : edited;
                            if (edited != line && !Written(WithLinesChanged(file.Text, target, target, edited).Text, target))
                            {
                                return false;
                            }

                            // (get: Enter goes on to the next line of the range, and after the last one get ends)
                            if (getting is null || target >= next - 1) return true;
                            Bring(target + 1);
                        }

                        // A line brought to the prompt, as it is in the file now
                        void Bring(int number)
                        {
                            lines = LinesOfText(file.Text);
                            target = number;
                            line = lines[target - 1];
                            start = line;
                            adding = false;
                        }
                    }
            }
        }

        // The part of a line below a break that was not written: shown as the part above it was, so nothing typed is gone from
        // the screen
        void ShowLost(int number, string part) => ShowTyped?.Invoke(PromptAt(number) + part);

        // No line for a dot command: none typed yet, or all the lines typed deleted
        void NoLineTyped() => Line(deleted
            ? Lang.T("No lines left: the lines typed in this input are deleted")
            : Lang.T("No line typed yet: the dot commands work on the lines typed in this input"));

        // A line a dot command can reach: one of this input (.d: one typed, not the line edited first with -e); told
        // when it is not
        bool Reachable(char command, int line)
        {
            var lowest = command == 'd' ? firstTakenOut : first;
            var highest = next - 1;
            if (line >= lowest && line <= highest) return true;
            // (.d with -e before a line is typed, or after all are deleted: none it can take out)
            if (lowest > highest) NoLineTyped();
            else Line(lowest == highest
                ? Lang.F("Only line {0} can be changed here", lowest)
                : Lang.F("Lines {0} to {1} can be changed here", lowest, highest));
            return false;
        }

        // "..": ends, and the lines are shown. Only typed at a terminal: from a script or a pipe, and pasted among other
        // lines (the lines after it would be read as commands), it is a line of text
        bool IsPeekEnd(string line) => dots && line.TrimEnd() == ".." && KeyPasted?.Invoke() != true;

        (string Path, int First, int Last)? shown =
            peekAfter ? (Path.GetFullPath(item.Path), first, Math.Max(first, next - 1)) : null;

        // (get: the lines told as changed, the range as it is now, with the blank lines put in)
        if (getting is not null)
        {
            // (also when nothing is changed, so $line is the line it was asked for, not the one before)
            if (file.Text == textBefore)
            {
                _line = first;
                Line(Lang.T("Nothing changed: the lines are as they were"));
                return shown;
            }

            LastList = [new(item.Path, false, (first, 1))];
            TellChanged(item.Path, first, next - 1);
            return shown;
        }

        // (c: the lines typed are in, before the old lines, which go now. Nothing typed: the file is as it was)
        if (replacing is { } old)
        {
            if (count == 0)
            {
                _line = old.First;
                Line(Lang.T("Nothing typed: the lines are as they were"));
                return shown;
            }

            var (from, to) = (old.First + count, old.Last + count);
            // (the last line typed, also when the old lines cannot be taken out)
            _line = first + count - 1;
            if (Changed(item.Path, file))
            {
                Error(Lang.F("{0} was changed meanwhile: the lines typed are in, and the old lines are kept", item.Path));
                return shown;
            }

            // (the path and the lines, never the text)
            var without = WithLinesChanged(file.Text, from, to, null).Text;
            if (!SavedEdit(file, EndedAs(without, endsWithBreak), "Change lines", item.Path + ":" + from + "-" + to)) return shown;
            LastList = [new(item.Path, false, (first, 1))];
            _line = first + count - 1;
            TellChanged(item.Path, first, first + count - 1);
            return shown;
        }

        // (-e: the line edited is told as changed, when it was, and the lines typed after it as put in)
        var changed = edit && LinesOfText(file.Text)[first - 1] != editedBefore;
        var typedCount = edit ? count - 1 : count;
        if (typedCount == 0 && !changed)
        {
            // ($line as it was, or the line before the place in a file with lines: 0 is the top of an empty one)
            if (!edit) _line = lineBefore ?? Math.Max(next - 1, Math.Min(1, LinesOfText(file.Text).Count));
            Line(Lang.T("Nothing put in"));
            return shown;
        }

        LastList = [new(item.Path, false, (first, 1))];
        // (@ at the last line put in, so the next "input" goes on after it)
        _line = first + count - 1;
        if (changed) Line(Lang.F("{0}: line {1} changed", item.Path, first));
        if (typedCount > 0) TellPutIn(item.Path, firstTyped, typedCount);
        return shown;
    }

    // "get 20-37", "get +20", "get notes.md 20-37" ("g" for short; alone: $line, as "get @"; lines alone: of $file, as
    // c takes them): the lines brought to the prompt one by one, with their text, to change, as input -e brings a line.
    // Enter writes the line (nothing when it is the same) and brings the next, and after the last one get ends; "."
    // ends it at once, Ctrl+C leaves the line at the prompt as it was and ends. With the keys of Vim, k and j go up and
    // down the lines, o and O put in a blank line below or above, and the line left is kept as changed. At a terminal
    // only: the lines cannot be put before you in a script. All of it is one step of undo
    private void Get(string argument)
    {
        // ("get $out": as typed, before $out is put in)
        if (Words(_typedArgument ?? argument) is [var named, .. var range] && named.Equals("$" + ShellRegisters.OutName, StringComparison.OrdinalIgnoreCase))
        {
            GetOut(range);
            return;
        }

        var words = Words(argument);
        // ("g 20": a number alone could be a row of the last list; a line is given with +)
        if (words is [var number] && number.All(char.IsAsciiDigit))
        {
            Error(Lang.F("A line is given with +: g +{0}", number));
            return;
        }

        // ("get % /text": the line you are at)
        if (_phrase is not null && words is [var alone] && _file is not null && FileLine is > 0 and var here &&
            (alone == "%" || FileOperations.SamePath(PathOf(alone), _file)))
        {
            words.Add("+" + here.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (words.Count != 2)
        {
            Error(Lang.T("Give the lines: g, g +12, g 20-37, g notes.md 20-37"));
            return;
        }

        if (!Terminal || _runNext is not null)
        {
            Error(Lang.T("get edits lines at the prompt only: in a script, use change"));
            return;
        }

        if (!LinesToChange(words[1], out var first, out var last))
        {
            Error(Lang.F("Not lines: {0} (as +12, or 12-15)", words[1]));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;
        var count = LinesOfText(file.Text).Count;
        if (first > count)
        {
            Error(count == 0 ? Lang.F("{0} has no lines to edit", item.Path) : HasLines(item.Path, count));
            return;
        }

        if (_phrase is not null && last > first)
        {
            Error(Lang.T("A text goes with one line: g +12 /text"));
            return;
        }

        last = Math.Min(last, count);
        Input(PathTyped(item.Path) + " +" + first.ToString(System.Globalization.CultureInfo.InvariantCulture), "get", null, (first, last));
    }

    // "get $out", "get $out +30", "get $out 3-5": the lines the last command wrote brought to the prompt one by one, as get
    // brings the lines of a file, but to read and take from: nothing is written. With the keys of Vim, k and j go up and
    // down the lines (a line changed stays so while get $out runs), and y copies a part to $clip, for p at the prompt.
    // Enter ends it with the line as it is now at the prompt, to edit and run; an empty line or Ctrl+C ends it with
    // nothing there. $out stays as it was
    private void GetOut(List<string> range)
    {
        // (also when it is refused: what it tells is not the lines of a command. Typed at the prompt only: in a run, the
        // lines of the run are $out)
        _keepOut = _runDepth == 0;
        if (range.Count > 1)
        {
            Error(Lang.T("Give the lines: get $out, get $out +30, get $out 3-5"));
            return;
        }

        if (ShellRegisters.Out is not { } text)
        {
            Error(Lang.T("Nothing written yet: $out has the lines the last command wrote"));
            return;
        }

        if (!Terminal || _runNext is not null)
        {
            Error(Lang.T("get $out works at the prompt only: in a script, use $out[3]"));
            return;
        }

        var lines = LinesPutIn(text);
        var (first, last) = (1, lines.Count);
        if (range is [var given] && !LinesToChange(given, out first, out last))
        {
            Error(Lang.F("Not lines: {0} (as +12, or 12-15)", given));
            return;
        }

        if (first > lines.Count)
        {
            Error(HasLines("$" + ShellRegisters.OutName, lines.Count));
            return;
        }

        last = Math.Min(last, lines.Count);
        var at = first;
        int? column = null;
        while (true)
        {
            var edited = ReadEdited("$" + ShellRegisters.OutName + " " + at.ToString(System.Globalization.CultureInfo.InvariantCulture) + "> ",
                lines[at - 1], out _, column);
            column = null;
            if (edited is null) return;
            // (k and j in Normal mode, the keys of Vim: the line above or below, in the same column)
            if (LineMove is { } move)
            {
                lines[at - 1] = edited;
                var other = Math.Clamp(at + move.Lines, first, last);
                if (other == at)
                {
                    Line(move.Lines > 0
                        ? Lang.T("No line below: this is the last line of $out (Enter takes it to the prompt)")
                        : Lang.T("No line above: this is the first line of $out"));
                }

                at = other;
                column = move.Column;
                continue;
            }

            // (o and O: no line is put in $out; the line stays at the prompt)
            if (LineOpen is not null)
            {
                lines[at - 1] = edited;
                continue;
            }

            // (without the blanks in front of a row of a list or a peek: a line typed with a blank in front is not kept for
            // Up and again)
            if (edited.Trim().Length > 0) _nextLine = edited.TrimStart();
            return;
        }
    }

    // "c": the lines typed, up to ".", take the place of lines. "c" alone and "c @" are
    // $line, "c +12" and "c 4-6" lines of $file (see WithAt), "c notes.md 4-6" lines of a file. The lines are shown,
    // then each line typed goes in before them, written at once, as input writes it; the old lines are taken out only
    // when input ends, so a stop halfway (the terminal closed) loses nothing. "." at once leaves the file as it was:
    // unlike change, c never deletes lines by itself. With a text after the lines it is change ("c @ New line"). All of
    // it is one step of undo
    private void ChangeTyped(string argument)
    {
        if (ChangeHasText(argument))
        {
            ChangeLines(argument);
            return;
        }

        var words = Words(argument);
        // ("c 9": a number alone could be a row of the last list; c takes the line with +)
        if (words is [var number] && number.All(char.IsAsciiDigit))
        {
            Error(Lang.F("A line is given with +: c +{0}", number));
            return;
        }

        if (words.Count != 2)
        {
            Error(Lang.T("Give the lines: c, c +12, c 4-6, c notes.md 4-6 (a text after them: as change)"));
            return;
        }

        if (!LinesToChange(words[1], out var first, out var last))
        {
            Error(Lang.F("Not lines: {0} (as +12, or 12-15)", words[1]));
            return;
        }

        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;
        var lines = LinesOfText(file.Text);
        var count = lines.Count;
        if (first > count)
        {
            Error(count == 0 ? Lang.F("{0} has no lines to edit", item.Path) : HasLines(item.Path, count));
            return;
        }

        last = Math.Min(last, count);
        // The lines the lines typed take the place of, between the markers of peek (the setting markers)
        if (Shell.Markers) MarkerLine((first > 1 ? AboveMarker : TopMarker) + Path.GetFileName(item.Path));
        Rows(lines, first, last);
        if (Shell.Markers) MarkerLine((last < count ? BelowMarker : EndMarker) + Lang.F("lines {0}-{1} of {2}", first, last, count));
        Input(PathTyped(item.Path) + " +" + first.ToString(System.Globalization.CultureInfo.InvariantCulture), "c", (first, last));
    }

    // "change notes.md +12 A new line", "change notes.md 12-15 One line instead": the lines become the text (one line;
    // more with $clip of lines copied);
    // "change notes.md 12-15" without a text: the lines are deleted, after they are shown and the question is
    // answered yes (No selected; in a script of the tests only with yes). As insert: the line endings and byte order mark of the
    // file are kept, only a file in UTF-8 and not one Beeline uses, and the file is then the last list at the place
    private void ChangeLines(string argument)
    {
        var words = Words(argument);
        if (words.Count < 2)
        {
            Error(Lang.T("Give a file, the lines, and the text: change notes.md 12-15 New line"));
            return;
        }

        // ("change notes.md 42,50,58 text": a list of lines and ranges)
        if (words[1].Contains(','))
        {
            ChangeList(words[0], words[1], AfterWords(argument, 2));
            return;
        }

        if (!LinesToChange(words[1], out var first, out var last))
        {
            Error(Lang.F("Not lines: {0} (as +12, or 12-15)", words[1]));
            return;
        }

        var text = AfterWords(argument, 2);
        if (EditableFile(words[0]) is not { } editable) return;
        var (item, file) = editable;

        var lines = LinesOfText(file.Text);
        var count = lines.Count;
        if (first > count)
        {
            Error(HasLines(item.Path, count));
            return;
        }

        last = Math.Min(last, count);
        var delete = text.Length == 0;
        if (delete)
        {
            // The lines that would go, and the question (they are back only with undo, while Beeline runs). Between the
            // markers of peek (the setting markers)
            if (Shell.Markers) MarkerLine((first > 1 ? AboveMarker : TopMarker) + Path.GetFileName(item.Path));
            Rows(lines, first, last);
            if (Shell.Markers) MarkerLine((last < count ? BelowMarker : EndMarker) + Lang.F("lines {0}-{1} of {2}", first, last, count));
            var question = first == last
                ? Lang.F("Delete line {0} of {1}?", first, Path.GetFileName(item.Path))
                : Lang.F("Delete lines {0}-{1} of {2}?", first, last, Path.GetFileName(item.Path));
            if (!ChoiceBox.Confirm(Lang.T("Delete lines"), question, string.Empty, true))
            {
                Line(Lang.T("Nothing was deleted"));
                return;
            }

            // (changed by another program while the question was asked: the lines shown may not be those now)
            if (Changed(item.Path, file))
            {
                Error(Lang.F("{0} was changed meanwhile: nothing was deleted", item.Path));
                return;
            }
        }

        var (changed, at) = WithLinesChanged(file.Text, first, last, delete ? null : text);
        // (the path and the lines, never the text)
        if (!SavedEdit(file, changed, delete ? "Delete lines" : "Change lines", item.Path + ":" + first + "-" + last)) return;

        LastList = [new(item.Path, false, (at, 1))];
        if (delete)
        {
            Line(first == last
                ? Lang.F("{0}: line {1} deleted", item.Path, first)
                : Lang.F("{0}: lines {1}-{2} deleted", item.Path, first, last));
        }
        else
        {
            TellChanged(item.Path, first, last);
            // ("change notes.md 4 replace old new": lines was meant, most likely, as the names are near. Done, as a
            // line can start with such a word, but told)
            if (LinesMeantByChange(text)) Line(Lang.T("change puts the text in place of the whole line: lines changes a text in it (undo takes it back)"));
        }
    }

    // "change notes.md 42,50,58 New line", "change notes.md 4-6,9 One line": each line or range of the list becomes the
    // text, as change makes one; "change notes.md 42,50,58" without a text: all of them deleted, after they are shown and
    // the question is answered yes. A line given twice is refused, and all is one step of undo
    private void ChangeList(string fileWord, string listWord, string text)
    {
        List<(int First, int Last)> parts = [];
        foreach (var part in listWord.TrimStart('+').Split(','))
        {
            if (!LinesToChange(part, out var first, out var last))
            {
                Error(Lang.F("Not lines: {0} (as 12, 12-15, or 42,50,58)", listWord));
                return;
            }

            parts.Add((first, last));
        }

        parts.Sort();
        for (var i = 1; i < parts.Count; i++)
        {
            if (parts[i].First > parts[i - 1].Last) continue;
            Error(Lang.F("Line {0} is given twice: give each line once", parts[i].First));
            return;
        }

        if (EditableFile(fileWord) is not { } editable) return;
        var (item, file) = editable;
        var lines = LinesOfText(file.Text);
        if (parts[^1].First > lines.Count)
        {
            Error(HasLines(item.Path, lines.Count));
            return;
        }

        parts = [.. parts.Select(part => (part.First, Math.Min(part.Last, lines.Count)))];
        var shown = string.Join(", ", parts.Select(part => part.First == part.Last
            ? part.First.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : part.First.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + part.Last.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var delete = text.Length == 0;
        if (delete)
        {
            // (the lines that would go, part by part, and the question: they are back only with undo, while Beeline runs)
            foreach (var (first, last) in parts) Rows(lines, first, last);
            if (!ChoiceBox.Confirm(Lang.T("Delete lines"), Lang.F("Delete lines {0} of {1}?", shown, Path.GetFileName(item.Path)), string.Empty, true))
            {
                Line(Lang.T("Nothing was deleted"));
                return;
            }

            if (Changed(item.Path, file))
            {
                Error(Lang.F("{0} was changed meanwhile: nothing was deleted", item.Path));
                return;
            }
        }

        // (from the last part to the first, so the numbers of the parts before stay as given)
        var changed = file.Text;
        for (var i = parts.Count - 1; i >= 0; i--) changed = WithLinesChanged(changed, parts[i].First, parts[i].Last, delete ? null : text).Text;
        // (the path and the lines, never the text)
        if (!SavedEdit(file, changed, delete ? "Delete lines" : "Change lines", item.Path + ":" + shown)) return;

        LastList = [new(item.Path, false, (parts[0].First, 1))];
        Line(delete ? Lang.F("{0}: lines {1} deleted", item.Path, shown) : Lang.F("{0}: lines {1} changed", item.Path, shown));
        if (!delete && LinesMeantByChange(text)) Line(Lang.T("change puts the text in place of the whole line: lines changes a text in it (undo takes it back)"));
    }

    // The words of lines that take a text after them
    private static readonly string[] LinesTextEdits = ["start", "end", "unstart", "unend", "replace", "remove", "at"];

    /// <summary>
    /// True when the text of change starts with a word of lines that takes a text, in lower case as lines is typed,
    /// with more after it ("replace old new", "end (by Friday)"): lines was meant, most likely
    /// </summary>
    internal static bool LinesMeantByChange(string text)
    {
        var trimmed = text.TrimStart();
        var blank = trimmed.IndexOfAny([' ', '\t']);
        if (blank <= 0 || !LinesTextEdits.Contains(trimmed[..blank], StringComparer.Ordinal)) return false;
        var rest = Words(trimmed[blank..]);
        // ("at 10 text" and "replace old new" only in the form lines takes, so "at last, peace" or "replace the
        // window" are lines of text; start, end, unstart, unend and remove take any text)
        return trimmed[..blank] switch
        {
            "at" => rest is [{ Length: > 0 } at, _, ..] && at.All(char.IsAsciiDigit),
            "replace" => rest.Count == 2,
            _ => rest.Count > 0
        };
    }

    // The text of a file found (not a directory), as it is on the disk: null, and told, when it cannot be read
    private TextFile? ReadableFile(Item item)
    {
        if (item.IsDirectory)
        {
            Error(Lang.F("Not a file: {0}", item.Path));
            return null;
        }

        try
        {
            return TextFile.Load(item.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Error(Lang.F("{0} cannot be read: {1}", item.Path, e.Message));
            return null;
        }
    }

    // The text file of a word (a row of the last list, or a path) to change: there, in UTF-8 (the commands write
    // UTF-8, so a file in another encoding is not changed by them), with one kind of line endings, and not one
    // Beeline uses. Null (and told) if not
    private (Item Item, TextFile File)? EditableFile(string word)
    {
        // (the buffer is in the data directory, and is changed as a file: see Buffers)
        if (Existing(word) is not { } item || (!Buffers.IsBufferPath(item.Path) && Protected(item)) ||
            ReadableFile(item) is not { } file)
        {
            return null;
        }

        if (!file.IsUtf8)
        {
            Error(Lang.F("{0} is not in UTF-8 ({1}): Beeline changes files in UTF-8 only (convert {2} utf8)", item.Path,
                file.EncodingName, PathTyped(item.Path)));
            return null;
        }

        // (saved, every line would get the one kind most lines have: the file is not as it was, also after undo)
        if (file.MixedLineEndings)
        {
            Error(Lang.F("{0} has mixed line endings: Beeline changes files with one kind only (convert {1} lf, or crlf)",
                item.Path, PathTyped(item.Path)));
            return null;
        }

        return (item, file);
    }

    // The file is not as it was read (or cannot be read now)
    private static bool Changed(string path, TextFile file)
    {
        try
        {
            return TextFile.Load(path).Text != file.Text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return true;
        }
    }

    /// <summary>
    /// The lines change works on: "+12" (line 12) or "12-15" (also "+12-15")
    /// </summary>
    internal static bool LinesToChange(string text, out int first, out int last)
    {
        first = last = 0;
        if (text.StartsWith('+')) text = text[1..];
        var dash = text.IndexOf('-');
        if (dash < 0) return IsNumber(text, out first) && first > 0 && (last = first) > 0;
        return IsNumber(text[..dash], out first) && IsNumber(text[(dash + 1)..], out last) && first > 0 &&
               last >= first;
    }

    // The lines of a text (lines end in "\n"; the last line break does not start another line)
    internal static List<string> LinesOfText(string text)
    {
        text = TextBuffer.Normalize(text);
        if (text.Length == 0) return [];
        return [.. (text.EndsWith('\n') ? text[..^1] : text).Split('\n')];
    }

    /// <summary>
    /// A text with the lines first to last (from 1; there) changed into a line, or taken out (null), and the line the
    /// change is at now. A text that ends with a line break keeps it
    /// </summary>
    internal static (string Text, int Line) WithLinesChanged(string text, int first, int last, string? line)
    {
        text = TextBuffer.Normalize(text);
        var endsWithBreak = text.EndsWith('\n');
        var lines = LinesOfText(text);
        lines.RemoveRange(first - 1, last - first + 1);
        if (line is not null) lines.InsertRange(first - 1, LinesPutIn(line));
        if (lines.Count == 0) return (string.Empty, 1);
        return (JoinedLines(lines, endsWithBreak), Math.Min(first, lines.Count));
    }

    /// <summary>
    /// Lines joined into a text with "\n", with a line break at the end when the text had one, and always when the
    /// last line is blank: without it, the blank line would only be the break the line before it ends with, and lost
    /// </summary>
    private static string JoinedLines(IReadOnlyList<string> lines, bool endsWithBreak) =>
        string.Join("\n", lines) + (endsWithBreak || (lines.Count > 0 && lines[^1].Length == 0) ? "\n" : string.Empty);

    /// <summary>
    /// A text that ends as its file did: without the line break at its end when the file had none, unless its last
    /// line is blank, which needs it (see JoinedLines). Input writes a file many times: a blank line typed last gives
    /// the text a line break at its end, which is not kept when lines come after it, or it is deleted
    /// </summary>
    internal static string EndedAs(string text, bool endsWithBreak) =>
        endsWithBreak || !text.EndsWith('\n') || text == "\n" || text.EndsWith("\n\n", StringComparison.Ordinal)
            ? text
            : text[..^1];

    /// <summary>
    /// The lines a text put in a file becomes: one, or the lines of a text of more than one line ($clip), each line
    /// break starting a line, so blank lines at its end are lines too ($clip of a whole file has no line break at its
    /// end: clip leaves it out)
    /// </summary>
    internal static List<string> LinesPutIn(string text) => [.. TextBuffer.Normalize(text).Split('\n')];

    // "notes.md: line 12 changed", "notes.md: lines 12-15 changed"
    private void TellChanged(string path, int first, int last) =>
        Line(first == last
            ? Lang.F("{0}: line {1} changed", path, first)
            : Lang.F("{0}: lines {1}-{2} changed", path, first, last));

    // "notes.md has 12 lines", "notes.md has one line": how many lines a file or a value has, in a message
    private static string HasLines(string name, int count) =>
        count == 1 ? Lang.F("{0} has one line", name) : Lang.F("{0} has {1} lines", name, count);

    // What follows the first words of a text (words in quotes as one), as typed (one blank after them left out)
    private static string AfterWords(string text, int count)
    {
        var i = 0;
        for (var word = 0; word < count; word++)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            var quoted = false;
            while (i < text.Length && (quoted || !char.IsWhiteSpace(text[i])))
            {
                if (text[i] == '"') quoted = !quoted;
                i++;
            }
        }

        if (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        return i < text.Length ? text[i..] : string.Empty;
    }

    // "info 3": the name, kind, size, dates and path of a file or directory, and for a
    // text file its characters, words and lines, its encoding and line endings
    private void Info(string argument)
    {
        var words = Words(argument);
        var item = words.Count == 0 ? new Item(Directory, true) : words.Count == 1 ? Existing(words[0]) : null;
        if (words.Count > 1) Error(Lang.T("Give one file or directory: info 3"));
        if (item is null) return;
        List<(string Label, string Value)> rows;
        try
        {
            var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(item.Path));
            rows = FileRules.InfoRows(name.Length > 0 ? name : item.Path, item.Path, item.IsDirectory,
                item.IsDirectory ? 0 : FileOperations.FileLength(item.Path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error(Lang.F("{0} cannot be read: {1}", item.Path, e.Message));
            return;
        }

        if (!item.IsDirectory && TextLines.IsTextFile(Path.GetFileName(item.Path)))
        {
            try
            {
                var file = TextFile.Load(item.Path);
                // (before the path, the last row)
                rows.InsertRange(Math.Max(0, rows.Count - 1),
                [
                    (Lang.T("Characters:"), Tools.CharacterCount(file.Text).ToString()),
                    (Lang.T("Words:"), Tools.WordCount(file.Text).ToString()),
                    (Lang.T("Lines:"), LinesOfText(file.Text).Count.ToString()),
                    (Lang.T("Encoding:"), file.EncodingLabel),
                    (Lang.T("Line endings:"), file.LineEndingLabel)
                ]);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Not read as text (too large, or not text): the rest is shown
            }
        }

        // (the last list is kept: "ls", "info 3", "info 4", then "open 4")
        var width = rows.Max(row => row.Label.Length) + 2;
        foreach (var (label, value) in rows) Line("  " + label.PadRight(width) + value);
    }

    // "reset": all the settings back to their defaults (the language, the lists and the files are kept). Asked first,
    // No selected; in a script of the tests only with yes
    private void Reset()
    {
        if (!ChoiceBox.Confirm(DialogText.CaptionsSettings, DialogText.ResetSettingsQuestion, string.Empty, true))
        {
            Line(Lang.T("Settings unchanged"));
            return;
        }

        FileIo.ApplyDefaultSettings();
        // English: the log
        EventLog.Add(DialogText.LogShell + ": settings reset");
        Line(Lang.T("Settings reset to the defaults"));
    }

    // "reg": the registers; "reg docs": the value of one (alone on its line, as a script reads it); "reg note Buy ink":
    // a text; "reg here .": the directory the shell is in; "reg plot #3": the full path of row 3 of the last list;
    // "reg -d note", "reg -d all": taken away. Kept in the data directory. Only the names are logged, never the values
    private void Register(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            if (ShellRegisters.All.Count == 0) Line(Lang.T("No registers (reg name text keeps one)"));
            var width = ShellRegisters.All.Keys.Concat(Listed).Max(key => key.Length) + 1;
            foreach (var (key, value) in ShellRegisters.All) TextLine("  $" + key.PadRight(width) + RegisterShown(value));
            SkippedRegisters();
            // The names set by Beeline that have a value now
            Line(Lang.T("Set by Beeline:"));
            foreach (var (_, row) in ReservedRows(width)) TextLine(row);
            // (the others than those of several lines, as $clip and $nav: one line each)
            foreach (var reserved in Listed.Where(reserved =>
                         !ShellRegisters.HoldsLines(reserved)))
            {
                if (ShellRegisters.Get(reserved) is { } value) Line("  $" + reserved.PadRight(width) + ControlsAsMarks(value));
            }

            return;
        }

        // "reg -t storm": the registers with a text in the name or the value
        if (words[0] == "-t")
        {
            var sought = AfterWords(argument, 1).Trim();
            sought = Unquoted(sought) ?? sought;

            if (sought.Length == 0)
            {
                Error(Lang.T("Give a text: reg -t storm (or chap*)"));
                return;
            }

            SearchRegisters(sought);
            return;
        }

        if (words[0] == "-d")
        {
            if (words.Count != 2)
            {
                Error(Lang.T("Give the register to take away: reg -d note (or all)"));
                return;
            }

            if (ShellRegisters.IsReserved(words[1]))
            {
                Error(ReservedRefused(words[1]));
                return;
            }

            if (words[1].Equals("all", StringComparison.OrdinalIgnoreCase)) ShellRegisters.Clear();
            else if (!ShellRegisters.Remove(words[1]))
            {
                Error(Lang.F("No register named {0} (reg lists them)", words[1]));
                return;
            }

            // English: the log (the name only)
            EventLog.Add(DialogText.LogShell + ": register taken away: " + words[1].ToLowerInvariant());
            SaveRegisters(words[1].Equals("all", StringComparison.OrdinalIgnoreCase)
                ? Lang.T("All registers taken away")
                : Lang.F("Register {0} taken away", "$" + words[1].ToLowerInvariant()));
            return;
        }

        var name = words[0];
        if (!ShellRegisters.IsName(name))
        {
            Error(Lang.F("Not a name for a register: {0} (a letter first, then letters, digits or _)", name));
            return;
        }

        // "reg notes = text" (as "reg notes text"), "reg notes += text": added at its end, as lines
        var adds = words.Count > 1 && words[1] == "+=";
        var equals = adds || (words.Count > 1 && words[1] == "=");
        var text = AfterWords(argument, equals ? 2 : 1);
        if ((text.Length > 0 || equals) && ShellRegisters.IsReserved(name))
        {
            Error(ReservedRefused(name));
            return;
        }

        // (nothing typed after "=" or "+="; an empty $peek or $clip is a blank line, and goes in)
        if (equals && AfterWords(_typedArgument ?? argument, 2).Trim().Length == 0)
        {
            Error(Lang.F("Give the text: reg {0} {1} Buy ink (or $peek, $clip ...)", name, words[1]));
            return;
        }

        if (text.Length == 0 && !equals)
        {
            // The value alone on its line ("reg clip": the text clip copied last, all its lines)
            // (a line at a time: a long value comes in pages)
            if (ShellRegisters.Get(name) is { } value)
            {
                foreach (var line in value.Split('\n')) TextLine(line);
            }
            else Error(Lang.F("No register named {0} (reg lists them)", name));
            return;
        }

        string kept;
        if (text.Trim() == ".")
        {
            kept = Directory;
        }
        else if (text.Trim() is ['#', .. var row] && row.Length > 0 && row.All(char.IsAsciiDigit))
        {
            if (!IsNumber(row, out var number) || number < 1 || number > LastList.Count ||
                LastList[number - 1].Path.Length == 0)
            {
                Error(NoRow(row));
                return;
            }

            kept = Path.GetFullPath(LastList[number - 1].Path);
        }
        else
        {
            // (a text typed in quotes, as a path with blanks is: without them, so $docs is one path again)
            var trimmed = text.Trim();
            kept = Unquoted(trimmed) ?? text;
        }

        if (adds) ShellRegisters.Add(name, kept);
        else ShellRegisters.Set(name, kept);
        // English: the log (the name only, never the value)
        EventLog.Add(DialogText.LogShell + (adds ? ": register added to: " : ": register set: ") + name.ToLowerInvariant());
        SaveRegisters("  $" + name.ToLowerInvariant() + " = " + RegisterShown(ShellRegisters.Get(name) ?? string.Empty));
    }

    // The names set by Beeline that reg lists, with a value now (the column is as wide as they need). Not $buffer: it
    // stands for the buffer, whose file is in the data directory ("buffer" shows it)
    private static IEnumerable<string> Listed =>
        ShellRegisters.Reserved.Where(name => name != Buffers.Main && ShellRegisters.Get(name) is not null);

    // "reg -t storm", "reg -t chap*": the registers, and the names set by Beeline, with the text in the name or in a
    // line of the value (as find -t takes a text: letter case alike, * and ?), as "reg" lists them; when it is in a
    // later line than the first, that line is shown under the row. Shows only: nothing is changed
    private void SearchRegisters(string text)
    {
        var pattern = FileSearch.WildcardText(text);
        var width = ShellRegisters.All.Keys.Concat(Listed).Max(key => key.Length) + 1;
        var found = 0;
        foreach (var (key, value) in ShellRegisters.All)
        {
            if (RegisterFound(key, value, pattern, width)) found++;
        }

        var setByBeeline = false;
        foreach (var reserved in Listed)
        {
            if (ShellRegisters.Get(reserved) is not { } value || !RegisterFits(reserved, value, pattern)) continue;
            if (!setByBeeline) Line(Lang.T("Set by Beeline:"));
            setByBeeline = true;
            RegisterFound(reserved, value, pattern, width);
            found++;
        }

        if (found == 0) Line(Lang.F("No register with {0} in the name or the value", text));
    }

    // The text is in the name of a register or in a line of the value
    private static bool RegisterFits(string name, string value, System.Text.RegularExpressions.Regex pattern) =>
        FileSearch.Matches(pattern, name) || LinesPutIn(value).Any(line => FileSearch.Matches(pattern, line));

    // A register the text is in, as "reg" lists it, and the line found under it when that is not the first (true:
    // shown)
    private bool RegisterFound(string name, string value, System.Text.RegularExpressions.Regex pattern, int width)
    {
        if (!RegisterFits(name, value, pattern)) return false;
        // (a value set by Beeline, a path, as a message; a register, $clip and $peek as they are)
        var row = "  $" + name.PadRight(width) + RegisterShown(value);
        if (ShellRegisters.IsReserved(name) && !ShellRegisters.HoldsLines(name)) Line(row);
        else TextLine(row);
        var lines = LinesPutIn(value);
        if (FileSearch.Matches(pattern, name) || FileSearch.Matches(pattern, lines[0])) return true;
        var at = lines.FindIndex(line => FileSearch.Matches(pattern, line));
        if (at > 0)
        {
            TextLine(new string(' ', width + 3) +
                 Lang.F("line {0}: {1}", at + 1, TextMetrics.StartPart(ControlsAsMarks(lines[at]).Replace('\t', ' ').Trim(), 60)));
        }

        return true;
    }

    // A value as the list of the registers shows it: as it is, or the first line of lines (cut) and how many lines
    private static string RegisterShown(string value)
    {
        if (!value.Contains('\n')) return value;
        var (shown, lines) = FirstLine(value);
        return Lang.F("{0}  ({1} lines)", shown, lines);
    }

    // The first line of a value, as a row shows it (control characters as "?", tabs as blanks, cut so the row fits
    // the screen: "..." where it is cut, " ..." after a whole first line when more lines follow), and how many lines
    private static (string Shown, int Lines) FirstLine(string value)
    {
        var lines = LinesPutIn(value);
        var first = ControlsAsMarks(lines[0]).Replace('\t', ' ');
        var shown = TextMetrics.StartPart(first, 40);
        if (shown.Length < first.Length) shown += "...";
        else if (lines.Count > 1) shown += " ...";
        return (shown, lines.Count);
    }

    // Why a name set by Beeline is not set or taken away by "reg"
    private static string ReservedRefused(string name) => ShellRegisters.IsClip(name)
        ? Lang.T("$clip is the text clip copied last: it cannot be set or taken away")
        : Lang.F("${0} is set by Beeline: it is not a register to set or take away", name.ToLowerInvariant());

    // The names set by Beeline that hold lines ($clip, $peek, $out, $nav, $grab, $split) in the list of the registers (and in
    // status): the first line of each, and how many lines it has. Those that have no value are left out
    private static IEnumerable<(string Name, string Row)> ReservedRows(int width)
    {
        if (ShellRegisters.Clip is { } clip)
        {
            var (shown, lines) = FirstLine(clip);
            yield return RowOf(ShellRegisters.ClipName, lines == 1
                ? Lang.F("{0}  (the last clip)", shown)
                : Lang.F("{0}  ({1} lines, the last clip)", shown, lines));
        }

        if (ShellRegisters.Peek is { } peek)
        {
            var (shown, lines) = FirstLine(peek);
            yield return RowOf(ShellRegisters.PeekName, lines == 1
                ? Lang.F("{0}  (the last peek)", shown)
                : Lang.F("{0}  ({1} lines, the last peek)", shown, lines));
        }

        if (ShellRegisters.Out is { } written)
        {
            var (shown, lines) = FirstLine(written);
            yield return RowOf(ShellRegisters.OutName, lines == 1
                ? Lang.F("{0}  (the last output)", shown)
                : Lang.F("{0}  ({1} lines, the last output)", shown, lines));
        }

        // (the files of nav, grab and split: the first, and how many; nav and grab list them all)
        if (FilesRow(ShellRegisters.NavName, ShellRegisters.NavSource,
                shown => Lang.F("{0}  (the file worked on, nav)", shown),
                (shown, count) => Lang.F("{0}  ({1} files worked on, the newest first, nav)", shown, count)) is { } nav)
            yield return nav;
        if (FilesRow(ShellRegisters.GrabName, ShellRegisters.GrabSource,
                shown => Lang.F("{0}  (the file grabbed, grab)", shown),
                (shown, count) => Lang.F("{0}  ({1} files grabbed, grab)", shown, count)) is { } grab)
            yield return grab;
        if (FilesRow(ShellRegisters.SplitName, ShellRegisters.SplitSource,
                shown => Lang.F("{0}  (2 files, the last split)", shown),
                (shown, _) => Lang.F("{0}  (2 files, the last split)", shown)) is { } split)
            yield return split;

        (string, string) RowOf(string name, string value) => (name, "  $" + name.PadRight(width) + value);

        // A name that holds files: its row with the first file, or null when it has none (the texts whole, for the
        // languages)
        (string, string)? FilesRow(string name, Func<string?>? source, Func<string, string> one, Func<string, int, string> many)
        {
            if (source?.Invoke() is not { } files) return null;
            // (the buffer by its name, $buffer, as $file shows it)
            var (shown, count) = FirstLine(Buffers.Shown(files));
            return RowOf(name, count == 1 ? one(shown) : many(shown, count));
        }
    }

    // Lines of the file of the registers that are not registers (edited by hand): told, so a register mistyped there is
    // not taken for gone
    private void SkippedRegisters()
    {
        if (ShellRegisters.Skipped == 0) return;
        Line(ShellRegisters.Skipped == 1
            ? Lang.F("(1 line of {0} is not a register: a name, a tab, and the value)", ShellRegisters.FileName)
            : Lang.F("({0} lines of {1} are not registers: a name, a tab, and the value)", ShellRegisters.Skipped,
                ShellRegisters.FileName));
        // (a register named as one Beeline sets now, as "calc" from before $calc)
        foreach (var name in ShellRegisters.ReservedInFile)
        {
            Line(Lang.F("(${0} in {1} is set by Beeline now: give that register another name)", name,
                ShellRegisters.FileName));
        }
    }

    // "reload": the settings file read again, and applied as when Beeline starts (after editing it by hand), and the
    // registers. A value a setting cannot have is told: the setting has its default, as when Beeline starts
    private void Reload(string argument)
    {
        if (argument.Trim().Length > 0)
        {
            Error(Lang.T("reload takes nothing after it"));
            return;
        }

        if (FileIo.ReadSettingsFile(out var problem) is not { } content)
        {
            Error(Lang.F("{0}: {1}", problem, FileIo.SettingsFileName));
            return;
        }

        // (the text read once: what is used is what is compared below)
        if (!FileIo.ApplySettingsText(content))
        {
            Error(Lang.F("{0} has no settings: settings unchanged", FileIo.SettingsFileName));
            return;
        }

        ShellRegisters.Load();
        // English: the log
        EventLog.Add(DialogText.LogShell + ": settings and registers read again");
        // The values in the file that were not taken (as Beeline writes them now)
        var now = FileIo.ParseSettings(FileIo.SettingsText());
        foreach (var (name, value) in FileIo.ParseSettings(content))
        {
            if (!now.TryGetValue(name, out var taken) || IsSettingNow(name, taken, value)) continue;
            Error(Lang.F("{0} cannot be {1}: it is {2}", name, value.Trim(), taken));
        }

        Line(Lang.T("Settings and registers read again"));
        SkippedRegisters();
    }

    // A value of a setting read is the one written, as Beeline writes it (letter case alike, "02" is 2)
    private static bool SameSetting(string now, string wanted) =>
        string.Equals(now.Trim(), wanted.Trim(), StringComparison.OrdinalIgnoreCase) ||
        (IsNumber(now.Trim(), out var a) && IsNumber(wanted.Trim(), out var b) && a == b);

    // A setting has a value (also one written another way: "infoline=true" is the parts it stands for). A path is the same
    // in the same letter case alone: on Linux another case is another directory
    private static bool IsSettingNow(string name, string now, string wanted) => name.ToLowerInvariant() switch
    {
        "startdir" or "pastebinfile" when !wanted.Trim().Equals("last", StringComparison.OrdinalIgnoreCase) =>
            string.Equals(now.Trim(), wanted.Trim(), StringComparison.Ordinal),
        "infoline" when Shell.ParseInfoLine(wanted) is { } parts && Shell.InfoLineText(parts) == now.Trim() => true,
        // ("EN, xx" is written en,xx)
        "spelllang" => Shell.ParseSpellLanguages(wanted) == now.Trim(),
        _ => SameSetting(now, wanted)
    };

    // The registers written to their file: what was done is told, or why they could not be kept
    private void SaveRegisters(string done)
    {
        var result = ShellRegisters.Save();
        // (a register's value in it, as typed: not renamed)
        if (result == DialogText.Success) TextLine(done);
        else Error(result);
    }

    // "set": the settings, as in the settings file; "set peeklines": one of them; "set peeklines 30": a
    // setting changed. A value the setting cannot have is told, and the setting stays as it was
    private void Set(string argument)
    {
        if (FileIo.ReadSettingsFile(out var problem) is not { } content)
        {
            Error(Lang.F("{0}: {1}", problem, FileIo.SettingsFileName));
            return;
        }

        // A file written by an earlier version can lack settings of this one: it is written whole first, so every
        // setting can be shown and changed
        if (FileIo.ParseSettings(FileIo.SettingsText()).Keys.Any(key => !FileIo.ParseSettings(content).ContainsKey(key)))
        {
            // (the values of the file first: one changed by hand meanwhile, without reload, is kept)
            FileIo.LoadSettings();
            var written = FileIo.WriteSettingsFile(FileIo.SettingsText());
            if (Failed(written)) return;

            content = FileIo.ReadSettingsFile(out _) ?? content;
        }

        var settings = FileIo.ParseSettings(content);
        var trimmed = argument.Trim();
        if (trimmed.Length == 0)
        {
            ListSettings(settings);
            return;
        }

        // ("set language=de" as in the settings file, also "set language = de")
        var equals = trimmed.IndexOf('=');
        if (equals > 0 && !trimmed[..equals].Trim().Contains(' '))
        {
            trimmed = trimmed[..equals].Trim() + " " + trimmed[(equals + 1)..].Trim();
        }

        var parts = trimmed.Split(' ', 2);
        var name = parts[0].ToLowerInvariant();
        // ("set shortprompt false", as Beeline 0.4.3 and before took it: the setting prompt, full or short)
        // (also when its line is still in the file, edited by hand: the next save leaves it out)
        if (name == "shortprompt")
        {
            name = "prompt";
            // (true or false: another value is refused, as for prompt)
            if (parts.Length == 2)
            {
                parts[1] = Tools.TrimToLower(parts[1]) == DialogText.BTrue ? Shell.ShortPromptForm
                    : Tools.IsOff(parts[1]) ? Shell.FullPromptForm
                    : parts[1];
            }
        }

        if (!settings.TryGetValue(name, out var before))
        {
            Error(Lang.F("No setting named {0} (set lists them)", parts[0]));
            return;
        }

        if (parts.Length == 1)
        {
            Line("  " + name + " = " + before);
            return;
        }

        // The line of the setting changed, the settings read again (and written as Beeline writes them)
        var wanted = parts[1].Trim();
        // (in quotes: without them; set startdir "" empties the setting)
        wanted = Unquoted(wanted) ?? wanted;
        // A directory or file of a setting: taken from the directory you are in ("." is it), and there now. The
        // settings file edited by hand is read as it is, and a directory not there is told when Beeline starts
        if (name is "startdir" or "lastdir" or "lastfile")
        {
            if (PathSettingValue(name, wanted) is not { } path)
            {
                Error(name == "lastfile"
                    ? Lang.F("{0} cannot be {1}: no file there (it stays {2})", name, wanted, ValueShown(before))
                    : Lang.F("{0} cannot be {1}: no directory there (it stays {2})", name, wanted, ValueShown(before)));
                return;
            }

            wanted = path;
        }

        var lines = content.Split('\n').Select(line =>
        {
            var separator = line.IndexOf('=');
            return separator > 0 && string.Equals(line[..separator].Trim(), name, StringComparison.OrdinalIgnoreCase)
                ? name + "=" + wanted
                : line;
        });
        var result = FileIo.WriteSettingsFile(string.Join("\n", lines) + "\n");
        if (Failed(result)) return;

        FileIo.LoadSettings();
        FileIo.SaveSettings();
        var now = FileIo.ParseSettings(FileIo.ReadSettingsFile(out _) ?? string.Empty).TryGetValue(name, out var found) ? found : string.Empty;
        // English: the log (the name only, never the value)
        EventLog.Add(DialogText.LogShell + ": setting " + name);
        if (IsSettingNow(name, now, wanted))
        {
            Line("  " + name + " = " + now);
            return;
        }

        // Not a value it can have: the settings as they were
        var restored = FileIo.WriteSettingsFile(content.EndsWith('\n') ? content : content + "\n");
        FileIo.LoadSettings();
        Error(restored == DialogText.Success
            ? Lang.F("{0} cannot be {1}: it stays {2}", name, wanted, ValueShown(before))
            : Lang.F("{0} cannot be {1}, and the settings file could not be written back: {2}", name, wanted, restored));
    }

    // "set": the settings of the file, under the categories of Beeline's order of them, in colors as a peek of the
    // settings file shows them (the window shows them so; elsewhere the text alone). A setting of the file that is not in
    // a category last
    private void ListSettings(IReadOnlyDictionary<string, string> settings)
    {
        var width = settings.Keys.Max(key => key.Length) + 1;
        List<(string? Category, List<string> Keys)> groups = [(null, [])];
        foreach (var line in FileIo.SettingsText().Split('\n'))
        {
            if (line.StartsWith("; ", StringComparison.Ordinal) && FileIo.SettingCategories.Contains(line[2..]))
            {
                groups.Add((line[2..], []));
            }
            else if (line.IndexOf('=') is > 0 and var equals && settings.ContainsKey(line[..equals]))
            {
                groups[^1].Keys.Add(line[..equals]);
            }
        }

        groups.Add((null, [.. settings.Keys.Where(key => !groups.Exists(group => group.Keys.Contains(key, StringComparer.OrdinalIgnoreCase)))]));
        var first = true;
        foreach (var ((category, keys), at) in groups.Select((group, at) => (group, at)).Where(group => group.group.Keys.Count > 0))
        {
            // (a line of the file that is no setting of this version, edited by hand or kept from another program: last)
            if (category is not null || at == groups.Count - 1)
            {
                if (!first) Line(string.Empty);
                HeadingLine(category is null ? Lang.T("Not used by Beeline") : CategoryTitle(category));
            }

            first = false;
            foreach (var key in keys)
            {
                var row = key.PadRight(width) + "= " + settings[key];
                // (as a peek: without colors when the setting syntaxcolors is off)
                var styles = Shell.SyntaxColors ? SyntaxHighlighter.Highlight(SyntaxType.Ini, row, 0, out _) : null;
                StyledTextLine(new StyledLine("  " + row, 2, styles));
            }
        }
    }

    // The title of a category of the settings, as "set" shows it
    private static string CategoryTitle(string category) => category switch
    {
        "GENERAL" => Lang.T("General"),
        "CLIPBOARD AND PASTE BIN" => Lang.T("Clipboard and paste bin"),
        "PROMPT AND LISTS" => Lang.T("Prompt and lists"),
        "TYPING" => Lang.T("Typing"),
        "PEEK" => Lang.T("Peek"),
        "WINDOW" => Lang.T("Window"),
        "TEXTURE" => Lang.T("Texture"),
        _ => Lang.T("Kept by Beeline")
    };

    // A value of a setting as a message names it: an empty one as "(empty)", not as nothing
    private static string ValueShown(string value) => value.Trim().Length > 0 ? value : Lang.T("(empty)");

    /// <summary>
    /// The value a path setting is set to with "set": empty as it is, "last" for startdir as it is, and a directory
    /// (startdir, lastdir) or a file (lastfile) as a full path, taken from the directory the shell is in ("." is it,
    /// "notes" is below it), when it is there. "~" and "~/notes" stay so for startdir: the home directory of whoever
    /// starts Beeline. Null when it is not there, or cannot be a path on a line of the settings file
    /// </summary>
    private string? PathSettingValue(string name, string wanted)
    {
        // (blanks only: empty, as "")
        if (wanted.Trim().Length == 0) return string.Empty;
        if (name == "startdir" && wanted.Equals("last", StringComparison.OrdinalIgnoreCase)) return wanted;
        string full;
        try
        {
            full = Path.GetFullPath(Shell.FromHome(wanted), Directory);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        // (IsFileThere: on Linux and macOS File.Exists is true for a link to a file that is gone)
        var there = name == "lastfile" ? FileOperations.IsFileThere(full) : System.IO.Directory.Exists(full);
        if (!there || !FileOperations.FitsOnALine(full, false)) return null;
        var fromHome = wanted == "~" || wanted.StartsWith("~/", StringComparison.Ordinal) ||
                       wanted.StartsWith("~" + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        return name == "startdir" && fromHome ? wanted : full;
    }
}
