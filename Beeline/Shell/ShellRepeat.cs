namespace Beeline;

/// <summary>
/// "&amp; new text": the last command that changed a file with a text, run again with another text. It saves typing
/// the file and the place again:
/// <code>
/// insert $file +25 some text      the line put in as line 25
/// &amp; some other text               after it, as line 26 (insert goes on after the line put in last)
/// change notes.md 4-6 One line    lines 4 to 6 made one line, 4
/// &amp; Another line                  line 4 again, with the new text (to correct it)
/// word notes.md 12 3 replace grey the third word of line 12
/// &amp; silver                        the same word, with the new text
/// lines todo.md 4-6 end (Friday)  the text at the end of lines 4 to 6
/// &amp; (Monday)                      the same lines, with the new text
/// </code>
/// <para>
/// What is kept: insert, change and c with a text, word with replace, before or after, lines with start, end, at
/// or break, and cursor put and cursor repeat (at the cursor, which is after the text put in last): the commands that
/// end with one text. Not the commands with two texts (replace old new, lines ...
/// replace old new), where it would not be clear which text is new. A command is kept only when it changed one file,
/// and with the full path of that file, so &amp; works on it also after $file or the directory changed, or a list
/// was shown. cursor put and cursor repeat go to the cursor, wherever it is when &amp; runs, and are refused when there
/// is none.
/// </para>
/// <para>
/// The text of &amp; is taken as the text of the command is ($date put in, a value with blanks as it is). &amp; is one
/// step of undo,
/// the line typed is kept with the commands typed (Up, again), the log has &amp; by name only, and forget forgets
/// what &amp; repeats. It is kept only while Beeline runs.
/// </para>
/// </summary>
internal sealed partial class ShellSession
{
    // The command & runs, and the words before its text (the file as a full path; for insert the place after the line
    // put in last, for change the lines the text is now)
    private (string Name, string Head)? _repeat;

    // The actions of word that take a text after them
    private static readonly string[] WordTextActions = ["replace", "before", "after"];

    // The actions of lines that take one text after them ("at" a column first)
    private static readonly string[] LinesTextActions = ["start", "end", "at", "break"];

    // A command that ran, with the argument as it ran ($names put in, @ as the file and the line): kept for &, when it
    // changed one file and ends with a text. One of these commands that changed nothing (refused, or failed) leaves
    // nothing for &: it would else repeat the one before, on another file
    // ("putTyped": the command had a text from the line as typed, PutTextOf: "cursor put" and "cursor repeat 4" with a
    // register of blanks alone are kept, though the blanks are gone from the words)
    private void KeepForRepeat(string name, string argument, bool putTyped = false)
    {
        var words = Words(argument);
        var count = TextWordsOf(name, words) is { } kept && AfterWords(argument, kept) is { Length: > 0 } ? kept
            : putTyped && name == "cursor" && words is [var put, ..] ? put.ToLowerInvariant() switch
            {
                "put" => 1,
                "repeat" when words.Count >= 2 => 2,
                _ => (int?)null
            } : null;
        if (count is not { } before)
        {
            // (one of the commands & repeats, without a text: refused, or a change without one, as an empty line or lines
            // deleted. Nothing for &, which would else repeat the one before, on another file)
            if (TakesText(name, words)) _repeat = null;
            return;
        }

        var text = AfterWords(argument, before);
        if (_changedFiles is not [var path])
        {
            _repeat = null;
            return;
        }

        List<string> head = [.. words.Take(before)];
        // (the cursor is in one file already: its words stay as they are)
        if (name != "cursor") head[name == "word" && words[0] == "-p" ? 1 : 0] = PathTyped(path);
        if (name == "insert")
        {
            // (after the line put in last, so the lines come in the order they are typed: as input goes on)
            head[1] = "+" + ((_line ?? 0) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (name == "change" && words[1].Contains(',') && PartsOfLines(words[1], out var parts, out _))
        {
            // (a list: the lines each part is now, each part the lines of the text, the parts after it moved by the lines
            // the parts before gained or lost: "change notes.md 1-2,4 X" leaves X at 1 and 3)
            var lines = LinesPutIn(text).Count;
            var shift = 0;
            List<string> now = [];
            foreach (var (from, to) in parts)
            {
                var at = from + shift;
                now.Add(lines == 1 ? Number(at) : Number(at) + "-" + Number(at + lines - 1));
                shift += lines - (to - from + 1);
            }

            head[1] = string.Join(',', now);
        }
        else if (name is "change" or "c" or "retype" && LinesToChange(words[1], out var first, out _))
        {
            // (the lines the text is now: "change notes.md 4-6 One line" leaves one line, 4)
            var lines = LinesPutIn(text).Count;
            head[1] = lines == 1
                ? "+" + first.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : first.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" +
                  (first + lines - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        _repeat = (name is "c" or "retype" ? "change" : name, string.Join(' ', head));
        // (the file as the command left it: & repeats on it only while it is so, never on a line moved since; at the cursor
        // the cursor keeps its own line)
        _repeatFile = name == "cursor" ? null : (path, TextHashOf(path));
    }

    // The file of the command & repeats, with a hash of its text as the command left it (null: at the cursor)
    private (string Path, int? Hash)? _repeatFile;

    // How many words come before the text of a command & can repeat, or null when it cannot: insert, change and c
    // (the file and the place or lines), word (the file, the line, the words and replace, before or after; "-p" first
    // too), lines (the file, the lines, and start, end or break; at and the column)
    private static int? TextWordsOf(string name, List<string> words)
    {
        switch (name)
        {
            case "insert" or "change" or "c" or "retype":
                return words.Count > 2 ? 2 : null;
            // ("cursor put text", "cursor repeat 20 text": at the cursor, which is after the text put in last)
            case "cursor" when words.Count > 1 && words[0].Equals("put", StringComparison.OrdinalIgnoreCase):
                return 1;
            case "cursor" when words.Count > 2 && words[0].Equals("repeat", StringComparison.OrdinalIgnoreCase):
                return 2;
            case "word":
                {
                    var p = words.Count > 0 && words[0] == "-p" ? 1 : 0;
                    return words.Count > p + 4 && WordTextActions.Contains(words[p + 3].ToLowerInvariant()) ? p + 4 : null;
                }
            case "lines":
                {
                    if (LinesForm(words) is not { Edit: >= 0 } form) return null;
                    var action = words[form.Edit].ToLowerInvariant();
                    if (!LinesTextActions.Contains(action)) return null;
                    return action == "at" ? form.Edit + 2 : form.Edit + 1;
                }
            default:
                return null;
        }
    }

    // A command & repeats in a form that takes a text: insert, change, c and retype (also with lines typed: & does not
    // repeat those); word with replace, before or after;
    // lines with start, end, at or break; cursor put and cursor repeat
    private static bool TakesText(string name, List<string> words)
    {
        switch (name)
        {
            case "insert" or "change" or "c" or "retype":
                return true;
            case "word":
                {
                    var p = words.Count > 0 && words[0] == "-p" ? 1 : 0;
                    return words.Count > p + 3 && WordTextActions.Contains(words[p + 3].ToLowerInvariant());
                }
            case "lines":
                return LinesForm(words) is { Edit: >= 0 } form && LinesTextActions.Contains(words[form.Edit].ToLowerInvariant());
            case "cursor":
                return words is [var first, ..] && first.ToLowerInvariant() is "put" or "repeat";
            default:
                return false;
        }
    }

    // & no longer repeats a command on a file that is gone with the buffer (drop, or a new buffer): it would else tell a
    // path of the data directory
    private void ForgetRepeatIn(string path)
    {
        if (_repeat is { } repeat && Words(repeat.Head).Any(word => FileOperations.SamePath(Unquoted(word) ?? word, path))) _repeat = null;
    }

    // "& new text": the command kept, run again with the new text (as typed), and kept again for the next &
    private void Repeat(string text)
    {
        if (_repeat is not { } last)
        {
            Error(Lang.T("& repeats the last insert, change, retype, word, lines or cursor put with a text: none yet"));
            return;
        }

        // (a text of blanks alone from a register counts: the text worked out from the line as typed, PutTextOf)
        if (text.Trim().Length == 0 && _putText is not { Length: > 0 })
        {
            Error(Lang.F("& takes the new text: & new text (it repeats {0})", RepeatShown()));
            return;
        }

        // (at the cursor: never a cursor started anew in $file, when the cursor it put at was let go)
        if (last.Name == "cursor" && _cursor is null)
        {
            Error(Lang.T("No cursor for & to put the text at: put the cursor again (+12:9)"));
            return;
        }

        // (the file changed since the command, by another command or undo: its lines can have moved, and & would change
        // another line than the one meant)
        if (_repeatFile is { Hash: { } was } file && File.Exists(file.Path) && TextHashOf(file.Path) is { } now && now != was)
        {
            Error(Lang.F("{0} has changed since the command & repeats: give that command again", Buffers.Shown(file.Path)));
            return;
        }

        var argument = last.Head + " " + text;
        // (a text from the line as typed, PutTextOf: a put of blanks alone from a register is kept for & again)
        var putTyped = _putText is { Length: > 0 };
        RunCommand(last.Name, argument);
        KeepForRepeat(last.Name, argument, putTyped);
    }
}
