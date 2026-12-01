namespace Beeline;

/// <summary>
/// The mode of the line typed with the keys of Vim (setting "editmode" vim)
/// </summary>
internal enum VimMode
{
    Insert,
    Normal,
    Visual,
    VisualLine
}

/// <summary>
/// What a key of Normal mode asks of the line reader, besides a change of the line
/// </summary>
internal enum VimAction
{
    None,
    HistoryPrevious, // k: the command typed before
    HistoryNext, // j: the command after it
    OpenBelow, // o: a new line below (a line of input)
    OpenAbove // O: a new line above it
}

/// <summary>
/// The keys of Vim for one line (setting "editmode" vim): Normal mode moves on the line and changes it with the keys of
/// Vim, Visual mode selects a part of it (v) or all of it (V). Insert mode is the line reader itself (ShellLineReader):
/// this class gets the line when Esc ends it (Begin), and tells when a key goes back to it (Mode Insert).
/// <para>
/// Normal mode: counts (3w); the motions h l 0 ^ $ w b e W B E f F t T ; ,; x X r ~ D C s S i a I A p P u (Ctrl+R:
/// Redo); the operators d c y with a motion or a text object (iw aw iW aW i" a" i' a' i` a` i( a( ib ab i[ a[ i{ a{ iB
/// aB i&lt; a&lt;), and dd cc yy for the whole line; v and V. In Visual mode the motions and text objects make the
/// selection larger or smaller, o goes to its other end, and d x c s y p ~ act on it.
/// </para>
/// A line knows nothing of the window: the text, the cursor, the mode and the selection are read after each key
/// </summary>
internal sealed class VimLine
{
    private readonly Stack<(string Text, int Cursor)> _undo = new();
    private readonly Stack<(string Text, int Cursor)> _redo = new();
    private int _count; // The count typed (0: none)
    private int _operatorCount; // The count typed before the operator
    private char _operator; // d, c or y waiting for its motion (\0: none)
    private char _awaiting; // f F t T r, or i a for a text object: the key that takes the next char (\0: none)
    private (char Kind, char Target)? _lastFind; // The last f F t T, for ; and ,

    /// <summary>
    /// The text of the line
    /// </summary>
    internal string Text { get; private set; } = string.Empty;

    /// <summary>
    /// The cursor: a char index (in Normal mode on a char of the line, in Insert mode before one, or at the end)
    /// </summary>
    internal int Cursor { get; private set; }

    internal VimMode Mode { get; private set; } = VimMode.Insert;

    /// <summary>
    /// The other end of the selection in Visual mode (the cursor is one end)
    /// </summary>
    private int Anchor { get; set; }

    /// <summary>
    /// What y, d, c, x and s took last, for p and P. Kept from line to line
    /// </summary>
    internal string Register { get; private set; } = string.Empty;

    /// <summary>
    /// The text copied last outside the line ($clip, set by clip and by y) and the count of its changes. With it, y puts
    /// what it takes there too, and p and P put it when it was copied after the last d, c, x or s, so what clip copied
    /// is put with p. Null: the register alone
    /// </summary>
    internal Func<(string? Text, long Version)>? SharedClip { get; init; }

    /// <summary>
    /// Sets the text copied last outside the line (y)
    /// </summary>
    internal Action<string>? SetSharedClip { get; init; }

    // The count of the shared clip when the register was set last
    private long _registerVersion;

    /// <summary>
    /// The count of the last k or j: how many commands (or lines of input) to go back or on
    /// </summary>
    internal int ActionCount { get; private set; } = 1;

    /// <summary>
    /// True while a key waits for the rest of a command (an operator, a count, f and its char ...)
    /// </summary>
    private bool Pending => _count > 0 || _operator != '\0' || _awaiting != '\0';

    /// <summary>
    /// The part selected in Visual mode, as chars from Start up to (not including) End; null in the other modes
    /// </summary>
    internal (int Start, int End)? Selection => Mode switch
    {
        VimMode.VisualLine => (0, Text.Length),
        VimMode.Visual when Text.Length > 0 => (Math.Min(Anchor, Cursor), After(Math.Max(Anchor, Cursor))),
        _ => null
    };

    /// <summary>
    /// A new line: Insert mode, nothing to undo (the register is kept)
    /// </summary>
    internal void Reset(string text, int cursor)
    {
        Text = text;
        Cursor = Math.Clamp(cursor, 0, text.Length);
        Mode = VimMode.Insert;
        _undo.Clear();
        _redo.Clear();
        _insert = (Text, Cursor);
        Cancel();
    }

    /// <summary>
    /// The line emptied (Esc in Normal mode), and Insert mode: u brings it back
    /// </summary>
    internal void Empty()
    {
        Change(() => (Text, Cursor) = (string.Empty, 0));
        Insert(0);
        Cancel();
    }

    // The line as it was when Insert mode started: kept to undo when Insert mode ends and something was typed (so Insert
    // mode left at once is no change). Null in Normal mode, and after c, which has kept the line as it was before it
    private (string Text, int Cursor)? _insert;

    /// <summary>
    /// Esc in Insert mode: Normal mode, on the line as it was typed, the cursor on the char before it (as in Vim)
    /// </summary>
    internal void Begin(string text, int cursor)
    {
        if (_insert is { } before && before.Text != text)
        {
            _undo.Push(before);
            _redo.Clear();
        }

        _insert = null;
        Text = text;
        Mode = VimMode.Normal;
        Cursor = OnChar(cursor > 0 ? cursor - TextMetrics.PreviousElementLength(text, Math.Min(cursor, text.Length)) : 0);
        Cancel();
    }

    /// <summary>
    /// Another line in place of the line (a command brought back with k or j, a line of input gone to): Normal mode, the
    /// cursor at a column (on the last char of a shorter line)
    /// </summary>
    internal void Load(string text, int cursor = 0)
    {
        Text = text;
        Cursor = OnChar(cursor);
        Mode = VimMode.Normal;
        _undo.Clear();
        _redo.Clear();
        _insert = null;
        Cancel();
    }

    /// <summary>
    /// Esc in Normal or Visual mode: a command waiting is dropped, and Visual mode ends. True when there was something
    /// to drop (false: Esc in Normal mode with nothing waiting)
    /// </summary>
    internal bool Escape()
    {
        if (Mode is VimMode.Visual or VimMode.VisualLine)
        {
            Mode = VimMode.Normal;
            Cursor = OnChar(Cursor);
            Cancel();
            return true;
        }

        var pending = Pending;
        Cancel();
        return pending;
    }

    /// <summary>
    /// Ctrl+R: a change undone with u made again (nothing in Visual mode: what is selected is of the line as it is)
    /// </summary>
    internal void Redo()
    {
        Cancel();
        if (Mode is VimMode.Visual or VimMode.VisualLine) return;
        if (_redo.Count == 0) return;
        _undo.Push((Text, Cursor));
        (Text, Cursor) = _redo.Pop();
        Cursor = OnChar(Cursor);
    }

    /// <summary>
    /// A key of Normal or Visual mode (the char it types)
    /// </summary>
    internal VimAction Key(char c)
    {
        if (_awaiting != '\0')
        {
            Awaited(c);
            return VimAction.None;
        }

        // A count: 1-9, then 0-9 (0 alone goes to the start of the line)
        if (c is >= '1' and <= '9' || (c == '0' && _count > 0))
        {
            _count = Math.Min(_count * 10 + (c - '0'), 9999);
            return VimAction.None;
        }

        var visual = Mode is VimMode.Visual or VimMode.VisualLine;
        // (a text object: i or a after an operator, or in Visual mode)
        if (c is 'i' or 'a' && (_operator != '\0' || visual))
        {
            _awaiting = c;
            return VimAction.None;
        }

        if (c is 'f' or 'F' or 't' or 'T' || (c == 'r' && _operator == '\0'))
        {
            _awaiting = c;
            return VimAction.None;
        }

        if (Motion(c, Count()) is { } motion)
        {
            Moved(motion.Target, motion.Inclusive, c);
            return VimAction.None;
        }

        if (visual)
        {
            VisualKey(c);
            return VimAction.None;
        }

        if (_operator != '\0')
        {
            // dd, cc, yy: the whole line; another key drops the operator
            if (c == _operator) Apply(_operator, 0, Text.Length);
            Cancel();
            return VimAction.None;
        }

        return NormalKey(c);
    }

    private VimAction NormalKey(char c)
    {
        var count = Count();
        _count = 0;
        switch (c)
        {
            case 'd' or 'c' or 'y':
                _operator = c;
                _operatorCount = count;
                return VimAction.None;
            case 'x':
                if (Text.Length > 0) Apply('d', Cursor, Forward(Cursor, count));
                break;
            case 'X':
                if (Cursor > 0) Apply('d', Back(Cursor, count), Cursor);
                break;
            case 'D':
                Apply('d', Cursor, Text.Length);
                break;
            case 'C':
                Apply('c', Cursor, Text.Length);
                break;
            case 's':
                if (Text.Length > 0) Apply('c', Cursor, Forward(Cursor, count));
                else Insert(0);
                break;
            case 'S':
                Apply('c', 0, Text.Length);
                break;
            case '~':
                if (Text.Length == 0) break;
                Change(() =>
                {
                    var end = Forward(Cursor, count);
                    Text = Text[..Cursor] + string.Concat(Text[Cursor..end].Select(Toggled)) + Text[end..];
                    Cursor = OnChar(end);
                });
                break;
            case 'i':
                Insert(Cursor);
                break;
            case 'a':
                Insert(Text.Length == 0 ? 0 : After(Cursor));
                break;
            case 'I':
                Insert(FirstNonBlank());
                break;
            case 'A':
                Insert(Text.Length);
                break;
            case 'p' or 'P':
                if (PutText() is not { Length: > 0 } text) break;
                Change(() =>
                {
                    var at = c == 'p' && Text.Length > 0 ? After(Cursor) : Cursor;
                    var put = string.Concat(Enumerable.Repeat(text, count));
                    Text = Text.Insert(at, put);
                    Cursor = OnChar(at + put.Length - 1);
                });
                break;
            case 'u':
                for (var i = 0; i < count && _undo.Count > 0; i++)
                {
                    _redo.Push((Text, Cursor));
                    (Text, Cursor) = _undo.Pop();
                }

                Cursor = OnChar(Cursor);
                break;
            case 'v':
                Mode = VimMode.Visual;
                Anchor = Cursor;
                break;
            case 'V':
                Mode = VimMode.VisualLine;
                Anchor = Cursor;
                break;
            case 'k':
                ActionCount = count;
                return VimAction.HistoryPrevious;
            case 'j':
                ActionCount = count;
                return VimAction.HistoryNext;
            case 'o':
                return VimAction.OpenBelow;
            case 'O':
                return VimAction.OpenAbove;
        }

        return VimAction.None;
    }

    private void VisualKey(char c)
    {
        var (start, end) = Selection ?? (Cursor, Cursor);
        switch (c)
        {
            case 'o':
                (Anchor, Cursor) = (Cursor, OnChar(Anchor));
                break;
            case 'v':
                Mode = Mode == VimMode.Visual ? VimMode.Normal : VimMode.Visual;
                break;
            case 'V':
                Mode = Mode == VimMode.VisualLine ? VimMode.Normal : VimMode.VisualLine;
                break;
            case 'd' or 'x' or 'X' or 'D':
                Mode = VimMode.Normal;
                Apply('d', start, end);
                break;
            case 'c' or 's' or 'C' or 'S':
                Mode = VimMode.Normal;
                Apply('c', start, end);
                break;
            case 'y' or 'Y':
                Mode = VimMode.Normal;
                Apply('y', start, end);
                break;
            case 'p' or 'P':
                if (PutText() is not { Length: > 0 } put) break;
                Mode = VimMode.Normal;
                Change(() =>
                {
                    // (what was selected goes to the register, as in Vim)
                    Took(Text[start..end]);
                    Text = Text[..start] + put + Text[end..];
                    Cursor = OnChar(start + put.Length - 1);
                });
                break;
            case '~' or 'u' or 'U':
                Mode = VimMode.Normal;
                Change(() =>
                {
                    var part = Text[start..end];
                    part = c == '~' ? string.Concat(part.Select(Toggled))
                        : c == 'u' ? part.ToLowerInvariant()
                        : part.ToUpperInvariant();
                    Text = Text[..start] + part + Text[end..];
                    Cursor = OnChar(start);
                });
                break;
        }

        Cancel();
    }

    // The char after f F t T r, or the kind of text object after i and a
    private void Awaited(char c)
    {
        var awaited = _awaiting;
        _awaiting = '\0';
        var count = Count();
        _count = 0;
        if (awaited is 'i' or 'a')
        {
            if (TextObject(awaited == 'a', c) is not { } range)
            {
                Cancel();
                return;
            }

            if (Mode is VimMode.Visual or VimMode.VisualLine)
            {
                Mode = VimMode.Visual;
                Anchor = range.Start;
                Cursor = OnChar(Math.Max(range.Start, range.End - 1));
                Cancel();
                return;
            }

            Apply(_operator, range.Start, range.End);
            Cancel();
            return;
        }

        if (awaited == 'r' && Selection is { } selected)
        {
            // (r in Visual mode: each char selected made the char typed)
            Mode = VimMode.Normal;
            Change(() =>
            {
                // (one char for each char selected: an emoji, two chars of the text, is one)
                Text = Text[..selected.Start] + new string(c, Chars(selected.Start, selected.End)) + Text[selected.End..];
                Cursor = OnChar(selected.Start);
            });
            Cancel();
            return;
        }

        if (awaited == 'r')
        {
            // (an emoji, two chars of the text, is one char replaced: never half of it)
            var end = Forward(Cursor, count);
            // (as in Vim: nothing when the line has fewer chars than the count)
            if (Chars(Cursor, end) == count && Text.Length > 0)
            {
                Change(() =>
                {
                    Text = Text[..Cursor] + new string(c, count) + Text[end..];
                    Cursor = OnChar(Cursor + count - 1);
                });
            }

            Cancel();
            return;
        }

        _lastFind = (awaited, c);
        if (Find(awaited, c, count, false) is { } target) Moved(target, awaited is 'f' or 't', awaited);
        else Cancel();
    }

    // A motion: where the cursor goes, and whether the char there is part of what an operator takes. Null: not a
    // motion (f F t T come through Awaited)
    private (int Target, bool Inclusive)? Motion(char c, int count)
    {
        switch (c)
        {
            case 'h':
                return (Back(Cursor, count), false);
            case 'l' or ' ':
                return (Math.Min(Forward(Cursor, count), _operator != '\0' ? Text.Length : LastChar()), false);
            case '0':
                return (0, false);
            case '^':
                return (FirstNonBlank(), false);
            case '$':
                return (Math.Max(0, Text.Length - 1), true);
            case 'w' or 'W':
                {
                    // (cw changes to the end of the word, as ce: the blanks after it stay)
                    if (_operator == 'c' && Cursor < Text.Length && !char.IsWhiteSpace(Text[Cursor]))
                    {
                        return (WordEnd(Cursor, count, c == 'W', true), true);
                    }

                    var at = Cursor;
                    for (var i = 0; i < count; i++) at = WordStart(at, c == 'W');
                    return (_operator != '\0' ? at : Math.Min(at, LastChar()), false);
                }
            case 'b' or 'B':
                {
                    var at = Cursor;
                    for (var i = 0; i < count; i++) at = WordBack(at, c == 'B');
                    return (at, false);
                }
            case 'e' or 'E':
                return (WordEnd(Cursor, count, c == 'E', false), true);
            case ';' or ',':
                if (_lastFind is not { } last) return (Cursor, false);
                var kind = c == ';' ? last.Kind : last.Kind switch { 'f' => 'F', 'F' => 'f', 't' => 'T', _ => 't' };
                return Find(kind, last.Target, count, true) is { } found ? (found, kind is 'f' or 't') : (Cursor, false);
            default:
                return null;
        }
    }

    // The cursor moved by a motion: with an operator waiting, the operator takes the chars from the cursor to there
    private void Moved(int target, bool inclusive, char motion)
    {
        if (_operator != '\0')
        {
            var start = Math.Min(Cursor, target);
            var end = Math.Max(Cursor, target);
            // (an exclusive motion that stays where it is takes nothing)
            if (inclusive && Text.Length > 0) end = After(Math.Min(end, Text.Length - 1));
            // (c goes to Insert mode also with nothing to take, when it is a motion that can: cw on an empty line, c0)
            if (end > start || (_operator == 'c' && motion is ('w' or 'W' or 'e' or 'E' or '0' or '^' or '$' or 'l' or ' ')))
            {
                Apply(_operator, start, end);
            }
            // (y with a motion back: the cursor goes to the start of what was taken)
            else if (motion is 'h' or 'b' or 'B' or '0' or '^') Cursor = OnChar(start);
            Cancel();
            return;
        }

        Cursor = Mode == VimMode.Insert ? target : OnChar(target);
        _count = 0;
    }

    // An operator on the chars from start up to end: d deletes them, c deletes them and goes to Insert mode, y copies
    // them. Each puts them in the register
    private void Apply(char op, int start, int end)
    {
        start = Math.Clamp(start, 0, Text.Length);
        end = Math.Clamp(end, start, Text.Length);
        if (op == 'y')
        {
            if (end > start)
            {
                // (y: also the text copied last outside the line, $clip)
                SetSharedClip?.Invoke(Text[start..end]);
                Took(Text[start..end]);
            }

            Cursor = OnChar(start);
            return;
        }

        // (c with nothing to take, as S on an empty line or ci( in "()": what is typed is still one change to undo)
        if (op == 'c' && end == start)
        {
            Insert(start);
            return;
        }

        Change(() =>
        {
            if (end > start) Took(Text[start..end]);
            Text = Text.Remove(start, end - start);
            Cursor = start;
        });
        if (op == 'c')
        {
            Mode = VimMode.Insert;
            return;
        }

        Cursor = OnChar(Cursor);
    }

    // The register set, and when: after the shared clip as it is now
    private void Took(string text)
    {
        Register = text;
        _registerVersion = SharedClip?.Invoke().Version ?? 0;
    }

    // What p and P put: the shared clip when it was copied after the register was set (what clip copied, or y), its
    // line breaks as blanks, as the line has one row; else the register
    private string PutText()
    {
        if (SharedClip?.Invoke() is { Text: { Length: > 0 } clip, Version: var version } && version > _registerVersion)
        {
            return clip.TrimEnd('\r', '\n').ReplaceLineEndings(" ");
        }

        return Register;
    }

    // Insert mode, the cursor at a place in the line (what is typed until Esc is undone with u as one change)
    private void Insert(int at)
    {
        _insert = (Text, Cursor);
        Cursor = Math.Clamp(at, 0, Text.Length);
        Mode = VimMode.Insert;
    }

    // A change of the line, kept to undo
    private void Change(Action change)
    {
        var before = (Text, Cursor);
        change();
        if (Text == before.Text) return;
        _undo.Push(before);
        _redo.Clear();
    }

    // The text object of a kind ("w", "W", a quote, a bracket or its letter) around the cursor: the chars inside it, or
    // with "around" also the blanks after a word or the quotes and brackets themselves. Null when there is none
    private (int Start, int End)? TextObject(bool around, char kind)
    {
        if (Text.Length == 0) return null;
        switch (kind)
        {
            case 'w' or 'W':
                {
                    var big = kind == 'W';
                    var at = Math.Min(Cursor, Text.Length - 1);
                    var type = Class(Text[at], big);
                    var (start, end) = (at, at + 1);
                    while (start > 0 && Class(Text[start - 1], big) == type) start--;
                    while (end < Text.Length && Class(Text[end], big) == type) end++;
                    if (!around || type == 0) return (start, end);
                    // (with the blanks after the word, or else the blanks before it)
                    var after = end;
                    while (after < Text.Length && char.IsWhiteSpace(Text[after])) after++;
                    if (after > end) return (start, after);
                    while (start > 0 && char.IsWhiteSpace(Text[start - 1])) start--;
                    return (start, end);
                }
            case '"' or '\'' or '`':
                {
                    // The quotes in pairs from the start of the line: the pair around the cursor, or else the next one
                    var quotes = Enumerable.Range(0, Text.Length).Where(i => Text[i] == kind).ToList();
                    for (var i = 0; i + 1 < quotes.Count; i += 2)
                    {
                        var (open, close) = (quotes[i], quotes[i + 1]);
                        if (close < Cursor) continue;
                        return around ? (open, close + 1) : (open + 1, close);
                    }

                    return null;
                }
            default:
                {
                    var (open, close) = kind switch
                    {
                        '(' or ')' or 'b' => ('(', ')'),
                        '[' or ']' => ('[', ']'),
                        '{' or '}' or 'B' => ('{', '}'),
                        '<' or '>' => ('<', '>'),
                        _ => ('\0', '\0')
                    };
                    if (open == '\0') return null;
                    // The open bracket before the cursor that is not closed before it, and the bracket that closes it
                    var start = -1;
                    var depth = 0;
                    for (var i = Math.Min(Cursor, Text.Length - 1); i >= 0; i--)
                    {
                        if (Text[i] == close && i != Cursor) depth++;
                        else if (Text[i] == open && depth-- == 0)
                        {
                            start = i;
                            break;
                        }
                    }

                    if (start < 0) return null;
                    depth = 0;
                    for (var i = start + 1; i < Text.Length; i++)
                    {
                        if (Text[i] == open) depth++;
                        else if (Text[i] == close && depth-- == 0) return around ? (start, i + 1) : (start + 1, i);
                    }

                    return null;
                }
        }
    }

    // f F t T: the place of the count-th char after (f, t) or before (F, T) the cursor; t and T stop next to it. "again":
    // ; and , (t and T do not stay on the char next to the cursor). Null when it is not there
    private int? Find(char kind, char target, int count, bool again)
    {
        var forward = kind is 'f' or 't';
        var at = Cursor;
        // (; after t: the char right after the cursor is the one found before)
        if (again && kind is 't' or 'T') at += forward ? 1 : -1;
        for (var i = 0; i < count; i++)
        {
            var next = forward ? Text.IndexOf(target, Math.Min(at + 1, Text.Length)) : at > 0 ? Text.LastIndexOf(target, at - 1) : -1;
            if (next < 0) return null;
            at = next;
        }

        return kind switch
        {
            't' => at - 1,
            'T' => at + 1,
            _ => at
        };
    }

    // The start of the next word (w; W: words are parted by blanks only)
    private int WordStart(int at, bool big)
    {
        if (at >= Text.Length) return Text.Length;
        var type = Class(Text[at], big);
        if (type != 0)
        {
            while (at < Text.Length && Class(Text[at], big) == type) at++;
        }

        while (at < Text.Length && char.IsWhiteSpace(Text[at])) at++;
        return at;
    }

    // The start of the word before (b, B)
    private int WordBack(int at, bool big)
    {
        at = Math.Min(at, Text.Length);
        while (at > 0 && char.IsWhiteSpace(Text[at - 1])) at--;
        if (at == 0) return 0;
        var type = Class(Text[at - 1], big);
        while (at > 0 && Class(Text[at - 1], big) == type) at--;
        return at;
    }

    // The end of the word (e, E: the last char of it; from the end of a word, the end of the next). "fromHere": cw,
    // where the word the cursor is on counts
    private int WordEnd(int at, int count, bool big, bool fromHere)
    {
        if (Text.Length == 0) return 0;
        for (var i = 0; i < count; i++)
        {
            if (!(fromHere && i == 0)) at++;
            while (at < Text.Length && char.IsWhiteSpace(Text[at])) at++;
            if (at >= Text.Length) return Text.Length - 1;
            var type = Class(Text[at], big);
            while (at + 1 < Text.Length && Class(Text[at + 1], big) == type) at++;
        }

        return at;
    }

    // The kind of a char for the words of Vim: 0 a blank, 1 a letter, digit or _ (or, for W, any other char), 2 other chars
    private static int Class(char c, bool big) =>
        char.IsWhiteSpace(c) ? 0 : big || char.IsLetterOrDigit(c) || c == '_' ? 1 : 2;

    private static char Toggled(char c) => char.IsUpper(c) ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c);

    private int FirstNonBlank()
    {
        var at = 0;
        while (at < Text.Length && char.IsWhiteSpace(Text[at])) at++;
        return OnChar(at);
    }

    // The count of a command: 1 when none was typed, and the count before an operator times the one after it. It
    // stays until the command is done (a key that is not a motion still has it)
    private int Count() => Math.Max(1, _count) * Math.Max(1, _operatorCount);

    private void Cancel()
    {
        _count = 0;
        _operatorCount = 0;
        _operator = '\0';
        _awaiting = '\0';
    }

    // The place after the char at "at" (a char of two chars, as an emoji, counted whole)
    private int After(int at) => Math.Min(Text.Length, at + (at < Text.Length ? TextMetrics.ElementLength(Text, at) : 1));

    private int Forward(int at, int count)
    {
        for (var i = 0; i < count && at < Text.Length; i++) at = After(at);
        return at;
    }

    // How many chars there are from one place to another (an emoji, two chars of the text, counted as one)
    private int Chars(int start, int end)
    {
        var chars = 0;
        for (var at = start; at < end; at = After(at)) chars++;
        return chars;
    }

    private int Back(int at, int count)
    {
        for (var i = 0; i < count && at > 0; i++) at -= TextMetrics.PreviousElementLength(Text, at);
        return at;
    }

    // The last char of the line (0 for an empty line)
    private int LastChar() => Text.Length == 0 ? 0 : Text.Length - TextMetrics.PreviousElementLength(Text, Text.Length);

    // A place on a char of the line, as the cursor is in Normal mode (not after the end, and at the start of a letter with
    // accents or an emoji, never inside it)
    private int OnChar(int at) => Text.Length == 0 ? 0 : TextMetrics.ElementStart(Text, Math.Clamp(at, 0, LastChar()));
}
