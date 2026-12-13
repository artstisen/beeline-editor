namespace Beeline;

/// <summary>
/// The line of the shell in a terminal (setting "completion"): a command typed key by key, with Tab completing
/// it (ShellCompletion), Up and Down for the commands typed before (CommandHistory), and the keys that edit a line:
/// Left, Right, Home, End, Backspace, Delete, Ctrl+U (the line before the cursor), Ctrl+W (the
/// word before it) and Esc (the whole line). The line is written on one row: a line wider than the window is scrolled
/// sideways. Ctrl+C drops the line; Ctrl+D on an empty
/// line ends the input. Only carriage returns and spaces move about on the row: it works the same in every terminal.
/// Text pasted into it comes as keys too: each line break ends a line (CR, or CR LF as one), so lines pasted into
/// input are put in one by one.
/// With the setting "editmode" vim (the default; plain: as above), the line has the modes of Vim: it starts in Insert
/// mode, as above, and Esc goes to Normal mode, where the keys of Vim move on the line and change it (VimLine). Esc in Normal mode with nothing waiting
/// empties a command, and asks before it leaves a line of text (Leave). Enter ends the line in any mode.
/// The keys and the size of the window are given (a test gives its own)
/// </summary>
internal sealed class ShellLineReader
{
    private readonly Func<ConsoleKeyInfo> _readKey;
    private readonly TextWriter _output;
    private readonly Func<int> _width;
    private readonly Func<string, bool, string> _complete;
    // (p puts $clip when it was copied last, by clip or by y: one text copied, for the line and the commands)
    private readonly VimLine _vim = new()
    {
        SharedClip = () => (ShellRegisters.Clip, ShellRegisters.ClipVersion),
        SetSharedClip = text => ShellRegisters.Clip = text
    };

    private string _text = string.Empty;
    private int _cursor; // In _text (a char index)
    private int _scroll; // The first char shown, for a line wider than the window
    private int _drawn; // The columns of the row written the last time, the prompt too (written over with blanks)
    private bool _afterReturn; // The line before ended with a carriage return: a line feed right after it is its pair
    private bool _vimOn; // The setting editmode is vim, for the line read now

    /// <param name="readKey">The next key</param>
    /// <param name="output">Where the line is written</param>
    /// <param name="width">The width of the window</param>
    /// <param name="complete">The line after Tab (true) or Shift+Tab (false)</param>
    internal ShellLineReader(Func<ConsoleKeyInfo> readKey, TextWriter output, Func<int> width,
        Func<string, bool, string> complete)
    {
        _readKey = readKey;
        _output = output;
        _width = width;
        _complete = complete;
    }

    /// <summary>
    /// The last line read was dropped with Ctrl+C (an empty line is given for it)
    /// </summary>
    internal bool Dropped { get; private set; }

    /// <summary>
    /// The last line of text read ended with k or j in Normal mode (or Up and Down there), not Enter: the lines to go up
    /// (less than 0) or down (more than 0), as input moves between its lines; 0 when it ended otherwise
    /// </summary>
    internal int Moved { get; private set; }

    /// <summary>
    /// Where the cursor was on the line when it ended with a move (Moved), so the line gone to has it in the same column
    /// </summary>
    internal int MovedColumn { get; private set; }

    /// <summary>
    /// The last line read ended with Enter while Shift was held (the line is the same: what it means is up to the reader)
    /// </summary>
    internal bool ShiftEnter { get; private set; }

    /// <summary>
    /// Where the cursor was in the line read (a char index) when Enter ended it: where Shift+Enter breaks a line of text
    /// </summary>
    internal int EnteredAt { get; private set; }

    /// <summary>
    /// The last line of text read ended with o (1: a new line below it) or O (-1: above it) in Normal mode, as in Vim;
    /// 0 when it ended otherwise
    /// </summary>
    internal int Opened { get; private set; }

    /// <summary>
    /// Shows the mode of the line after each key (setting "editmode" vim), and the columns of the row selected in
    /// Visual mode (from the start of the row, the prompt too): the window of Beeline shows the mode by the shape of
    /// the cursor, and the selection in reverse. Null: nothing shown (the text of the line is the same)
    /// </summary>
    internal Action<VimMode, (int From, int To)?>? ShowMode { get; init; }

    /// <summary>
    /// In a prompt: the letter of the mode of the line goes there, as it changes ("[N]>", setting prompt mode)
    /// </summary>
    internal const char ModeMark = '\u0001';

    /// <summary>
    /// A prompt with the letter of a mode in the place of ModeMark: N, I, V and L (Visual line)
    /// </summary>
    internal static string WithMode(string prompt, VimMode mode) =>
        prompt.Contains(ModeMark) ? prompt.Replace(ModeMark, mode switch
        {
            VimMode.Normal => 'N',
            VimMode.Visual => 'V',
            VimMode.VisualLine => 'L',
            _ => 'I'
        }) : prompt;

    /// <summary>
    /// The mode of the line read now, or when it was read last
    /// </summary>
    internal VimMode Mode => _vimOn ? _vim.Mode : VimMode.Insert;

    /// <summary>
    /// True when the key read last came from a paste (Ctrl+V ...), not typed (the window of Beeline knows it). A paste
    /// in Normal mode goes in as text: Insert mode after the cursor, as with a. Null: a paste is taken as keys
    /// </summary>
    internal Func<bool>? KeyPasted { get; init; }

    /// <summary>
    /// Read a line after a prompt. "text": a line of text (input), not a command: Tab puts in a tab (shown up to the
    /// next tab stop), and Up and Down do nothing.
    /// "start": the line to start from (a line taken back to edit), the cursor at its end. "normalAt": with the keys of
    /// Vim, the line starts in Normal mode, the cursor at that column (a line of input gone to with k or j).
    /// "broughtBack": a line of text that is there already, brought to the prompt to edit (Esc in Normal mode asks if it is
    /// to be left as it was, and not dropped). "cursorAt": where the cursor is in the line (a char index; the line is shown
    /// with it in the middle of the row), in Insert mode
    /// </summary>
    /// <returns>The line (empty after Ctrl+C), or null at the end of the input (Ctrl+D on an empty line)</returns>
    internal string? Read(string prompt, bool text = false, string start = "", int? normalAt = null, bool broughtBack = false,
        int? cursorAt = null)
    {
        Dropped = false;
        Moved = 0;
        Opened = 0;
        ShiftEnter = false;
        _text = start;
        _cursor = Math.Clamp(cursorAt ?? start.Length, 0, start.Length);
        _scroll = 0;
        _drawn = 0;
        _vimOn = Shell.EditMode == Shell.VimEditMode;
        _vim.Reset(_text, _cursor);
        if (_vimOn && normalAt is { } column)
        {
            _vim.Load(_text, column);
            _cursor = _vim.Cursor;
        }
        var recall = new CommandRecall();
        Draw(prompt, cursorAt is not null);
        var first = true;
        while (true)
        {
            var key = _unread ?? _readKey();
            _unread = null;
            // (a terminal that pastes a line break as CR LF: the LF after the CR that ended the line before is not an
            // empty line)
            var pair = first && _afterReturn && key.KeyChar == '\n';
            first = false;
            _afterReturn = false;
            if (pair) continue;
            // Ctrl alone (Ctrl+Alt is AltGr, which types characters as $ @ { [ \ on many keyboards: they are typed)
            var control = (key.Modifiers & ConsoleModifiers.Control) != 0 && (key.Modifiers & ConsoleModifiers.Alt) == 0;
            // Alt alone (Option on macOS, where Option+Left and Option+Right move a word, as Ctrl+Left and Ctrl+Right do
            // elsewhere; Alt+B and Alt+F as in bash, but not on macOS, where Option with a letter types a character)
            var alt = (key.Modifiers & ConsoleModifiers.Alt) != 0 && (key.Modifiers & ConsoleModifiers.Control) == 0;
            // (a terminal can give Enter, Tab and Backspace as their characters only)
            if (key.Key == ConsoleKey.Enter || key.KeyChar is '\r' or '\n')
            {
                _afterReturn = key.KeyChar == '\r';
                ShiftEnter = (key.Modifiers & ConsoleModifiers.Shift) != 0;
                EnteredAt = _cursor;
                _output.WriteLine();
                return _text;
            }

            if ((control && key.Key == ConsoleKey.C) || key.KeyChar == '\u0003')
            {
                // Ctrl+C: the line is dropped
                _output.WriteLine();
                Dropped = true;
                return string.Empty;
            }

            // (not Ctrl+Z, in the window on any system: it is the key of undo in other programs, and must not close the
            // window)
            if ((control && key.Key == ConsoleKey.D) || key.KeyChar == '\u0004')
            {
                // Ctrl+D: the end of the input, on an empty line
                if (_text.Length > 0) continue;
                _output.WriteLine();
                return null;
            }

            var pressed = key.KeyChar switch
            {
                '\t' => ConsoleKey.Tab,
                '\b' or '\u007f' => ConsoleKey.Backspace,
                _ => key.Key
            };
            // (text pasted in Normal or Visual mode: Insert mode after the cursor, as with a, so it goes in as text and
            // is not taken for the keys of Vim; a line break of the paste ends the line, as it does in Insert mode)
            if (_vimOn && _vim.Mode != VimMode.Insert && KeyPasted?.Invoke() == true &&
                (!char.IsControl(key.KeyChar) || (text && pressed == ConsoleKey.Tab)))
            {
                _vim.Escape();
                _vim.Key('a');
                _text = _vim.Text;
                _cursor = _vim.Cursor;
            }

            // The keys of Vim: Esc in Insert mode goes to Normal mode, and Normal and Visual mode take the keys
            if (_vimOn && (_vim.Mode != VimMode.Insert || pressed == ConsoleKey.Escape))
            {
                // (Esc in Normal mode with nothing to drop, on a line of text: never emptied, as Enter would then write a
                // blank line, but left, when yes is answered)
                if (text && pressed == ConsoleKey.Escape && _vim.Mode != VimMode.Insert)
                {
                    if (_vim.Escape())
                    {
                        _cursor = _vim.Cursor;
                        Draw(prompt);
                        continue;
                    }

                    if (!Leave(prompt, broughtBack)) continue;
                    _output.WriteLine();
                    if (!broughtBack && _text.Length == 0) return null;
                    Dropped = true;
                    return string.Empty;
                }

                var moved = false;
                if (_vim.Mode == VimMode.Insert) _vim.Begin(_text, _cursor);
                else moved = VimKey(key, pressed, control, alt, text, recall);
                _text = _vim.Text;
                _cursor = _vim.Cursor;
                Draw(prompt);
                if (!moved) continue;
                // (a line of text left with k or j: it ends here, as with Enter, and input goes to the line above or below)
                _output.WriteLine();
                return _text;
            }

            switch (pressed)
            {
                case ConsoleKey.Tab when text:
                    // (a line of text: a tab is part of it, typed or pasted, shown up to the next tab stop; input makes
                    // it blanks when it puts the line in)
                    _text = _text.Insert(_cursor, "\t");
                    _cursor++;
                    break;
                case ConsoleKey.UpArrow or ConsoleKey.DownArrow when text:
                    // (a line of text: no commands to bring back)
                    break;
                case ConsoleKey.Tab:
                    _text = _complete(_text, (key.Modifiers & ConsoleModifiers.Shift) == 0);
                    _cursor = _text.Length;
                    recall.Reset();
                    break;
                case ConsoleKey.UpArrow or ConsoleKey.DownArrow:
                    var recalled = key.Key == ConsoleKey.UpArrow ? recall.Previous(_text) : recall.Next();
                    if (recalled is null) break;
                    _text = recalled;
                    _cursor = _text.Length;
                    break;
                case ConsoleKey.LeftArrow when control || alt:
                case ConsoleKey.B when alt:
                    _cursor = WordStartBefore(_text, _cursor);
                    break;
                case ConsoleKey.RightArrow when control || alt:
                case ConsoleKey.F when alt:
                    // A word to the right: to the end of the word after the cursor (blanks before it skipped)
                    while (_cursor < _text.Length && char.IsWhiteSpace(_text[_cursor])) _cursor++;
                    while (_cursor < _text.Length && !char.IsWhiteSpace(_text[_cursor])) _cursor++;
                    break;
                case ConsoleKey.LeftArrow:
                    if (_cursor > 0) _cursor -= TextMetrics.PreviousElementLength(_text, _cursor);
                    break;
                case ConsoleKey.RightArrow:
                    if (_cursor < _text.Length) _cursor += TextMetrics.ElementLength(_text, _cursor);
                    break;
                // (Ctrl+A and Ctrl+E as in bash: the start and the end of the line)
                case ConsoleKey.Home:
                case ConsoleKey.A when control:
                    _cursor = 0;
                    break;
                case ConsoleKey.End:
                case ConsoleKey.E when control:
                    _cursor = _text.Length;
                    break;
                case ConsoleKey.Escape:
                    _text = string.Empty;
                    _cursor = 0;
                    recall.Reset();
                    break;
                case ConsoleKey.Backspace:
                    if (_cursor == 0) break;
                    var back = TextMetrics.PreviousElementLength(_text, _cursor);
                    _text = _text.Remove(_cursor - back, back);
                    _cursor -= back;
                    recall.Reset();
                    break;
                case ConsoleKey.Delete:
                    if (_cursor >= _text.Length) break;
                    _text = _text.Remove(_cursor, TextMetrics.ElementLength(_text, _cursor));
                    recall.Reset();
                    break;
                case ConsoleKey.U when control:
                    // The line before the cursor
                    _text = _text[_cursor..];
                    _cursor = 0;
                    recall.Reset();
                    break;
                case ConsoleKey.W when control:
                    // The word before the cursor (and the blanks after it)
                    var from = WordStartBefore(_text, _cursor);
                    _text = _text.Remove(from, _cursor - from);
                    _cursor = from;
                    recall.Reset();
                    break;
                default:
                    // (Alt with a letter is not a character: Option+B would type b)
                    if (key.KeyChar < ' ' || char.IsControl(key.KeyChar) || (alt && char.IsAsciiLetter(key.KeyChar))) break;
                    _text = _text.Insert(_cursor, key.KeyChar.ToString());
                    _cursor++;
                    recall.Reset();
                    break;
            }

            Draw(prompt);
        }
    }

    private const string LeaveAnswers = "(y/n)"; // English: the keys are the same in all languages

    // The key typed at a question that was pasted: read again, as it is text and no answer
    private ConsoleKeyInfo? _unread;

    // Esc in Normal mode on a line of text: asked on the row of the prompt, answered with one key. Only y is yes, so Esc
    // pressed twice leaves nothing; with another key the line is as it was, in Normal mode
    private bool Leave(string prompt, bool broughtBack)
    {
        var question = broughtBack ? Lang.T("Leave this line as it was? (y/n)")
            : _text.Length > 0 ? Lang.T("Drop this line? (y/n)")
            : Lang.T("End input? (y/n)");
        var width = Math.Max(3, _width() - 1);
        // (in a narrow window the question is cut, and never the answers it takes)
        if (TextMetrics.WidthOf(question) > width - 1)
        {
            question = TextMetrics.StartPart(question, Math.Max(0, width - 2 - LeaveAnswers.Length)).TrimEnd() + " " + LeaveAnswers;
            question = TextMetrics.StartPart(question.TrimStart(), width - 1);
        }

        question += " ";
        var blanks = new string(' ', width);
        _output.Write("\r" + blanks + "\r" + question);
        _output.Flush();
        var key = _readKey();
        var pasted = KeyPasted?.Invoke() == true;
        _output.Write("\r" + blanks);
        _drawn = 0;
        Draw(prompt);
        if (pasted) _unread = key;
        return !pasted && key.KeyChar is ('y' or 'Y') && (key.Modifiers & ConsoleModifiers.Alt) == 0;
    }

    // Write the row: the prompt (its end, in a narrow window) and the part of the line that fits, blanks over what was
    // written before, and the cursor put in its place by writing the row again up to it
    private void Draw(string prompt, bool centered = false)
    {
        prompt = WithMode(prompt, Mode);
        // (the last column of the window is not written: the row would wrap)
        var width = Math.Max(3, _width() - 1);
        // (a prompt that leaves less than 20 columns for the line, or half a narrow window: its end)
        var least = Math.Min(20, width / 2);
        if (TextMetrics.WidthOf(prompt) > width - least) prompt = TextMetrics.KeepEnd(prompt, Math.Max(1, width - least));
        var room = Math.Max(2, width - TextMetrics.WidthOf(prompt));
        // (the columns of a part of the line: a tab goes on to the next tab stop, counted from the start of the line;
        // counted once for the whole line, so a long line pasted is drawn as quickly as a short one)
        var tabs = Shell.TabSpaces;
        var at = TextMetrics.Columns(_text, tabs);
        int Columns(int from, int to) => at[to] - at[from];
        // (the cursor in the middle, or nearer an end of the line where the row would not be full)
        if (centered)
        {
            while (_scroll < _cursor && Columns(_scroll, _cursor) > room / 2 && Columns(_scroll, _text.Length) > room - 1)
            {
                _scroll += TextMetrics.ElementLength(_text, _scroll);
            }
        }

        // The part of the line shown: the cursor in it (the line scrolled sideways)
        if (_cursor < _scroll) _scroll = _cursor;
        // (with the char the cursor is on: it is drawn too, as the last char of the line in Normal mode)
        var shownTo = _cursor < _text.Length ? _cursor + TextMetrics.ElementLength(_text, _cursor) : _cursor;
        while (_scroll < _cursor && Columns(_scroll, shownTo) > room - 1)
        {
            _scroll += TextMetrics.ElementLength(_text, _scroll);
        }

        // (a cursor inside an emoji, as after a letter typed before a combining mark: not scrolled past)
        if (_scroll > _cursor) _scroll = TextMetrics.ElementStart(_text, _cursor);
        var end = _scroll;
        while (end < _text.Length && Columns(_scroll, end + TextMetrics.ElementLength(_text, end)) <= room - 1)
        {
            end += TextMetrics.ElementLength(_text, end);
        }

        var shown = TextMetrics.TabsAsBlanks(_text, _scroll, end, tabs);
        var columns = TextMetrics.WidthOf(prompt) + TextMetrics.WidthOf(shown);
        // (blanks over the whole row written before, up to the last column: a prompt shortened when the window was made
        // narrower leaves nothing of the longer one)
        _output.Write("\r" + prompt + shown + new string(' ', Math.Max(0, Math.Min(_drawn, width) - columns)));
        _output.Write("\r" + prompt + TextMetrics.TabsAsBlanks(_text, _scroll, _cursor, tabs));
        _output.Flush();
        _drawn = columns;
        if (ShowMode is null) return;
        // (the part selected that is shown, in the columns of the row)
        (int From, int To)? selected = null;
        if (_vimOn && _vim.Selection is { } selection)
        {
            var (start, stop) = (Math.Max(selection.Start, _scroll), Math.Min(selection.End, end));
            var left = TextMetrics.WidthOf(prompt);
            if (stop > start) selected = (left + Columns(_scroll, start), left + Columns(_scroll, stop));
        }

        ShowMode(_vimOn ? _vim.Mode : VimMode.Insert, selected);
    }

    // A key in Normal or Visual mode: the keys that move and delete as the keys of Vim (Left as h, Delete as x ...), Up
    // and Down for the commands typed before, as k and j, Ctrl+R to redo, and Esc. The line is VimLine's after it. True
    // when the line ends: k or j (Up, Down) on a line of text, to go to the line above or below it in input (Moved)
    private bool VimKey(ConsoleKeyInfo key, ConsoleKey pressed, bool control, bool alt, bool text, CommandRecall recall)
    {
        var before = _vim.Text;
        var action = VimAction.None;
        if (pressed == ConsoleKey.Escape)
        {
            // (Esc with nothing waiting: the line emptied, as Esc does without the keys of Vim, and Insert mode)
            if (!_vim.Escape()) _vim.Empty();
        }
        else if (control && pressed == ConsoleKey.R)
        {
            _vim.Redo();
        }
        else if (pressed is ConsoleKey.UpArrow or ConsoleKey.DownArrow)
        {
            action = pressed == ConsoleKey.UpArrow ? VimAction.HistoryPrevious : VimAction.HistoryNext;
            if (text)
            {
                Moved = action == VimAction.HistoryPrevious ? -1 : 1;
                MovedColumn = _vim.Cursor;
                return true;
            }
        }
        else if (pressed switch
        {
            ConsoleKey.LeftArrow or ConsoleKey.Backspace => 'h',
            ConsoleKey.RightArrow => 'l',
            ConsoleKey.Home => '0',
            ConsoleKey.End => '$',
            ConsoleKey.Delete => 'x',
            _ => control || alt || key.KeyChar < ' ' || char.IsControl(key.KeyChar) ? '\0' : key.KeyChar
        } is var c and not '\0')
        {
            action = _vim.Key(c);
        }

        // o and O on a line of text (input): the line ends, for a new line below or above it; at the command prompt they
        // do nothing
        if (action is VimAction.OpenBelow or VimAction.OpenAbove)
        {
            if (!text) return false;
            Opened = action == VimAction.OpenBelow ? 1 : -1;
            return true;
        }

        // k and j on a line of text (input): the line ends, to go that many lines up or down
        if (action != VimAction.None && text)
        {
            Moved = (action == VimAction.HistoryPrevious ? -1 : 1) * _vim.ActionCount;
            MovedColumn = _vim.Cursor;
            return true;
        }

        // k and j: the command typed before or after, as Up and Down
        if (action != VimAction.None)
        {
            var recalled = action == VimAction.HistoryPrevious ? recall.Previous(_vim.Text) : recall.Next();
            if (recalled is not null) _vim.Load(recalled);
            return false;
        }

        if (_vim.Text != before) recall.Reset();
        return false;
    }

    // The start of the word before a place in the line (the blanks before the place skipped): where Ctrl+Left goes,
    // and where Ctrl+W deletes from
    private static int WordStartBefore(string text, int at)
    {
        while (at > 0 && char.IsWhiteSpace(text[at - 1])) at--;
        while (at > 0 && !char.IsWhiteSpace(text[at - 1])) at--;
        return at;
    }
}
