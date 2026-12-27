using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The window of Beeline, split in two parts. The upper part is what the commands show, which scrolls (with the scrollback);
/// the commands typed are also shown there, in green, so it reads as before. The lower part is the line typed, in green,
/// with the lines above the prompt (settings "infoline" and "pathline") and a line across the window (setting "separator")
/// between the two parts. The names say what each part holds, not where: the lower part is at the bottom of the window, and
/// with the setting "prompttop" at the top (the lines first, the prompt, and the line across under them), with the upper
/// part under it. Two terminals of AsciiCanvas share the canvas: Output for the upper part, Input for the row of the prompt.
/// Behind the text, the window paints a texture (settings "texture" ..., WindowTexture)
/// </summary>
internal sealed class SplitWindow : IDisposable
{
    // When a command that works is shown on the way the first time: not so soon that one that takes a moment (a large file
    // read) is more than one picture
    private const int FirstShownAfter = 120; // In milliseconds

    private const int ListMargin = 2; // The cells of the line across after the last list
    private const int ListLeft = 20; // The cells of the line across that are always before the list
    private const int ListLeast = 14; // Less room than this: the list is not shown

    /// <summary>
    /// The line typed, and the commands typed as the upper part shows them
    /// </summary>
    private static readonly CellStyle InputStyle = new(CellColor.BrightGreen);

    /// <summary>
    /// The line across the window and the lines with the prompt
    /// </summary>
    private static readonly CellStyle LineStyle = new(CellColor.BrightBlack);

    /// <summary>
    /// The messages of what went wrong ("Unknown command ..."), so they are seen among the other lines
    /// </summary>
    internal static readonly CellStyle ErrorStyle = new(CellColor.BrightYellow);

    // The mark of a line found, in a color no other part of a peek has in the margin, so it is easy to see
    // (a color of the 256: the magenta of the 16 colors is too dark to stand out. A scheme has its own for it)
    internal static readonly CellStyle MarkStyle = new(CellColor.FromIndex(ColorSchemes.MarkIndex));

    // The thumb of the bar of a peek, in the yellow of the markers that tell there is more of the file
    private static readonly CellStyle BarThumbStyle = new(CellColor.Yellow);

    // The color of the line across the window and the lines above the prompt, inverted (settings separatorinvert,
    // infolineinvert and pathlineinvert): that color behind, and the color of the background for the text. After LineStyle,
    // which it is made from
    private static readonly CellStyle InvertedLineStyle = LineStyle with { Attributes = CellAttributes.Reverse };

    private readonly CellCanvas _canvas;
    private IReadOnlyList<string> _lines = [];
    private string _list = string.Empty; // The last list, told at the right of the line across
    private int _height = 1; // The rows of the lower part: the line across, the lines above the prompt and the line typed
    private bool _top; // The lower part at the top of the window (setting "prompttop"), as the window has it now
    // The row the prompt was put on last (SetMargins), so a prompt that moves at the top is taken along. At the bottom it may
    // be that of a window before it was made larger or smaller: the canvas keeps the prompt on the last row itself
    private int _promptRow;
    // The row of the prompt as it was when the key being read was awaited, at the top (Shown): null when no key is read
    private CellGrid? _promptShown;
    private string? _progress; // How far a long task is ("search: 1200/4380"), shown while it runs (null: none)
    private VimMode _mode = VimMode.Insert; // The mode of the line typed, shown at the start of the info line
    private (int Columns, int Rows)? _grid; // The settings columns and rows the window was sized for last

    // While a command works, what is written is shown as one picture when the next key is awaited, and not at each write:
    // a peek drawn line by line flickers. A command that takes longer is shown on the way (ShownEvery)
    private readonly Timer _showing;

    internal SplitWindow(CellCanvas canvas)
    {
        _canvas = canvas;
        Output = new TextTerminal(canvas);
        Input = new TextTerminal(canvas) { Pen = InputStyle };
        Errors = new StyledWriter(Output, ErrorStyle);
        // (the window made larger or smaller: told when a key is read, on the thread of the shell)
        Input.Resized += Draw;
        // (the lower part at the bottom, one row high, until the settings and the lines come)
        SetMargins();
        _showing = new Timer(_ => canvas.Present());
    }

    /// <summary>
    /// How often what a command writes is shown while it works, in milliseconds (a test gives its own). The first time
    /// after FirstShownAfter
    /// </summary>
    internal int ShownEvery { get; init; } = 30;

    /// <summary>
    /// Something read from the user (a key, a line), with all that is written shown first. What is written from here to
    /// the next read is held back, and shown as one picture (or on the way, when it takes longer)
    /// </summary>
    internal T Shown<T>(Func<T> read)
    {
        Show();
        // (the row of the prompt as it is drawn now, at the top: a window made lower than that row cuts it before the window
        // can take it along, SetHeight)
        _promptShown = _top && _promptRow < _canvas.Rows ? _canvas.Capture(new CellRect(0, _promptRow, _canvas.Columns, 1)) : null;
        var value = read();
        // (only for a window made larger or smaller while the key is read: after it the row is that of a line typed before,
        // which the next prompt must not bring back)
        _promptShown = null;
        (Output.AutoPresent, Input.AutoPresent) = (false, false);
        _showing.Change(Math.Max(FirstShownAfter, ShownEvery), ShownEvery);
        return value;
    }

    /// <summary>
    /// All that is written shown, and what is written from here at once
    /// </summary>
    internal void Show()
    {
        _showing.Change(Timeout.Infinite, Timeout.Infinite);
        (Output.AutoPresent, Input.AutoPresent) = (true, true);
        _canvas.Present();
    }

    /// <summary>
    /// Nothing is shown on the way from here (the window is closed)
    /// </summary>
    public void Dispose() => _showing.Dispose();

    // What is drawn shown, unless it is held back while a command works
    private void Present()
    {
        if (Output.AutoPresent) _canvas.Present();
    }

    /// <summary>
    /// What is typed, read from the row of the prompt, as it is read by line (setting "completion" off): shown first, as for a key
    /// </summary>
    internal TextReader Reader => field ??= new ShownReader(this);

    private sealed class ShownReader(SplitWindow window) : TextReader
    {
        public override string? ReadLine() => window.Shown(window.Input.In.ReadLine);
    }

    /// <summary>
    /// The upper part: what the commands show
    /// </summary>
    internal TextTerminal Output { get; }

    /// <summary>
    /// The row of the prompt and the line typed: the last row, or at the top under the lines above the prompt
    /// </summary>
    internal TextTerminal Input { get; }

    /// <summary>
    /// Where the messages of what went wrong are written: in the upper part, in yellow
    /// </summary>
    internal TextWriter Errors { get; }

    /// <summary>
    /// The size of the upper part, for the pages of a long output
    /// </summary>
    internal (int Width, int Height) OutputSize => (OutputColumns, Math.Max(1, _canvas.Rows - _height));

    // The columns of the upper part where text goes: the width of the window less the gutter (setting "gutter")
    private int OutputColumns => Math.Max(1, _canvas.Columns - Output.MarginLeft);

    /// <summary>
    /// The lines above the prompt (the info line, the path line), shown in the lower part with the line across the window.
    /// The lower part grows or shrinks with them: what the upper part shows moves away from it (up, or down when the lower
    /// part is at the top), so nothing of it is covered. They come whole, and
    /// are cut to the width of the window each time they are drawn
    /// </summary>
    internal void ShowLines(IReadOnlyList<string> lines)
    {
        _lines = [.. lines];
        ApplySettings();
        // (one step: a window made larger or smaller meanwhile would leave a part of it among the text)
        _canvas.Update(() =>
        {
            ApplyLayout();
            SetHeight();
            DrawLower();
        });
        Present();
    }

    // The first row of the lower part: under the upper part, or the top row (setting "prompttop")
    private int LowerTop => _top ? 0 : Math.Max(0, _canvas.Rows - _height);

    // The first row of the upper part: the top row, or under the lower part (setting "prompttop")
    private int UpperTop => _top ? Math.Min(_height, _canvas.Rows - 1) : 0;

    // The row of the prompt and the line typed
    private int PromptRow => PromptRowAt(_height);

    // The row of the prompt with a lower part this high: the last row, or at the top the last row of the lower part, above
    // the line across
    private int PromptRowAt(int height) => _top ? Math.Max(0, height - 1 - (SeparatorShownAt(height) ? 1 : 0)) : _canvas.Rows - 1;

    // The parts where the setting "prompttop" has them: what the upper part shows goes with it, and the lower part is drawn
    // again in its place. Both parts keep their rows, so the upper part shows the same lines
    private void ApplyLayout()
    {
        if (_top == Shell.PromptTop) return;
        var columns = _canvas.Columns;
        var rows = Math.Max(0, _canvas.Rows - _height);
        var shown = rows > 0 ? _canvas.Capture(new CellRect(0, UpperTop, columns, rows)) : null;
        var row = Output.CursorRow - UpperTop;
        var column = Output.CursorColumn;
        // (a row the canvas kept aside, in a window no higher than the lower part, is dropped with the rows emptied here: a
        // line written in part then is not brought back)
        _canvas.Clear();
        _top = Shell.PromptTop;
        _canvas.ScrollbackPinnedAtTop = _top;
        SetMargins();
        if (shown is not null) _canvas.Blit(shown, 0, UpperTop);
        Output.SetCursorPosition(column, UpperTop + Math.Max(0, row));
    }

    // The rows of the two terminals, and the rows that stay in place while the view is scrolled back: the lower part. It
    // can draw: fewer pinned rows give room again to a row the canvas kept aside, which it puts back, so it comes after
    // anything that scrolls or empties rows (SetHeight)
    private void SetMargins()
    {
        if (_top)
        {
            // (the height, not UpperTop: the terminal keeps a row for itself in a window of one row, and a window made larger
            // again keeps the height while SetHeight has nothing to change, which a row taken from the window would not)
            (Output.MarginTop, Output.MarginBottom) = (_height, 0);
            // (one row: that of the prompt, under the lines at the top)
            (Input.MarginTop, Input.MarginBottom) = (PromptRow, int.MaxValue);
        }
        else
        {
            (Output.MarginTop, Output.MarginBottom) = (0, _height);
            (Input.MarginTop, Input.MarginBottom) = (int.MaxValue, 0);
        }

        _canvas.ScrollbackPinnedRows = _height;
        _promptRow = PromptRow;
    }

    // The lower part as high as the lines in it need, and the prompt on its row. At the top the prompt also moves when the line
    // across comes or goes in place of a line above the prompt, with the height the same
    private void SetHeight()
    {
        var height = Math.Min((Shell.Separator ? 1 : 0) + _lines.Count + 1, Math.Max(1, _canvas.Rows - 1));
        // (at the bottom the prompt is always on the last row, which the canvas keeps itself: nothing to do for the height
        // the same)
        if (height == _height && (!_top || PromptRowAt(height) == _promptRow)) return;
        // (the cursor of the window on the prompt, as while a line is typed, and not in what the commands show, as at a pause
        // of a long output: it stays where it is)
        var onPrompt = _canvas.CursorRow == Input.CursorRow && _canvas.CursorColumn == Input.CursorColumn;
        var rows = _canvas.Rows;
        var row = Output.CursorRow;
        var column = Output.CursorColumn;
        // (at the top, the prompt and the line typed are taken along to the row the prompt moves to: a window made larger or
        // smaller while a line is typed keeps it, as the line is drawn again only at the next key)
        // (a window made lower than the row of the prompt, while a key is read, has cut that row: the copy made when the read
        // began)
        var prompt = !_top ? null : _promptRow < _canvas.Rows ? _canvas.Capture(new CellRect(0, _promptRow, _canvas.Columns, 1)) : _promptShown;
        _promptShown = null;
        if (_top)
        {
            row = MoveUpperPart(height, row);
        }
        else if (height > _height)
        {
            // (only as far as the last line written needs: an upper part with room below its text stays as it is)
            var grow = Math.Max(0, row + 1 - (rows - height));
            if (grow > 0) _canvas.Scroll(new CellRect(0, 0, _canvas.Columns, rows - _height), 0, -grow);
            row -= grow;
        }
        else if (height < _height)
        {
            _canvas.Fill(new CellRect(0, rows - _height, _canvas.Columns, _height - height));
        }

        _height = height;
        SetMargins();
        if (prompt is not null) _canvas.Blit(prompt, 0, _promptRow);
        // (no prompt to take along, as when a window made lower cut its row while no key was read: the row it moves to is
        // emptied, so nothing of the lower part before stays there as if it were the prompt)
        else if (_top) _canvas.Fill(new CellRect(0, _promptRow, _canvas.Columns, 1));
        Output.SetCursorPosition(column, Math.Max(UpperTop, row));
        if (onPrompt) Input.SetCursorPosition(Input.CursorColumn, _promptRow);
    }

    // The lower part at the top made higher or lower: the upper part under it moves down or up, and the row it was written
    // to comes back. Made higher, the top rows of the upper part go into the scrollback first, as far as the last line
    // written needs: the canvas still has the rows pinned as before, so a scroll from right under them keeps the rows that
    // leave it (SetMargins sets the new height after this). Made lower, the rows the lower part had are taken by the upper
    // part, and none of them goes into the scrollback
    private int MoveUpperPart(int height, int row)
    {
        var rows = _canvas.Rows;
        var columns = _canvas.Columns;
        if (height > _height)
        {
            var grow = height - _height;
            var area = new CellRect(0, _height, columns, rows - _height);
            var up = Math.Max(0, row + 1 + grow - rows);
            // (from the top of the upper part: these rows go into the scrollback)
            if (up > 0) _canvas.Scroll(area, 0, -up);
            _canvas.Scroll(area, 0, grow);
            row += grow - up;
        }
        else if (height < _height)
        {
            var shrink = _height - height;
            _canvas.Scroll(new CellRect(0, height, columns, rows - height), 0, -shrink);
            row -= shrink;
        }

        return row;
    }

    /// <summary>
    /// What the last list is ("list: recent (20)"), shown at the right of the line across the window (setting
    /// "listline"), when the lower part is drawn next
    /// </summary>
    internal void ShowList(string text) => _list = text;

    /// <summary>
    /// How far a long task is, shown while it runs: in place of the last list on the line across the window, or, without
    /// that line, at the start of the row of the prompt, before the prompt. Null: done, and the window is as it was
    /// </summary>
    internal void ShowProgress(string? text, string prompt)
    {
        _progress = text;
        _canvas.Update(() =>
        {
            if (SeparatorShown) DrawLower();
            else
            {
                // (the row of the line typed: the line typed comes there again at the next prompt)
                var row = PromptRow;
                _canvas.Fill(new CellRect(0, row, _canvas.Columns, 1));
                if (text is not null)
                {
                    var shown = text + "  ";
                    _canvas.Write(0, row, TextMetrics.StartPart(shown, _canvas.Columns), LineStyle);
                    var x = TextMetrics.WidthOf(shown);
                    if (x < _canvas.Columns) _canvas.Write(x, row, TextMetrics.StartPart(prompt, _canvas.Columns - x), InputStyle);
                }
            }
        });
    }

    // The line across the window is there (setting separator, and room for it)
    private bool SeparatorShown => SeparatorShownAt(_height);

    // The line across the window is there with a lower part this high: there is a row for it besides the prompt
    private bool SeparatorShownAt(int height) => Shell.Separator && height > 1 && _canvas.Rows > 1;

    /// <summary>
    /// The last list as it is set in the line across a window, with a blank at each side: cut ("…") when it is too long,
    /// and empty when there is no room for it
    /// </summary>
    internal static string ListPart(string text, int columns)
    {
        var room = columns - ListMargin - ListLeft - 2;
        if (text.Length == 0 || room < ListLeast) return string.Empty;
        return " " + (TextMetrics.WidthOf(text) <= room ? text : TextMetrics.StartPart(text, room - 1) + "…") + " ";
    }

    /// <summary>
    /// A line typed (the prompt with it), shown in the upper part after Enter
    /// </summary>
    internal void ShowTyped(string line) => Output.WriteLine(line, InputStyle);

    /// <summary>
    /// A command typed at the prompt, before it is shown: with the lower part at the top (setting "prompttop"), what the
    /// commands before it showed goes into the scrollback, so the command and what it shows start right under the lower part,
    /// where they are read. At the bottom the lines go on as in a terminal
    /// </summary>
    internal void StartCommand()
    {
        if (!_top) return;
        _canvas.Update(() =>
        {
            var top = UpperTop;
            // (the row of the cursor counts when something is written on it: not by the column, which is still that of a
            // gutter made smaller)
            var used = Output.CursorRow - top + (RowHasText(Output.CursorRow) ? 1 : 0);
            if (used <= 0) return;
            // (from the top of the upper part: the rows go into the scrollback)
            _canvas.Scroll(new CellRect(0, top, _canvas.Columns, _canvas.Rows - top), 0, -used);
            Output.SetCursorPosition(Output.MarginLeft, top);
        });
    }

    // Something written on a row of the canvas
    private bool RowHasText(int row)
    {
        for (var x = 0; x < _canvas.Columns; x++)
        {
            if (_canvas.GetCell(x, row).Rune.Value is not (0 or ' ')) return true;
        }

        return false;
    }

    /// <summary>
    /// "clear": the upper part emptied, and the rows that can be scrolled back to with it, so it starts clean, as clear
    /// does in a terminal
    /// </summary>
    internal void Clear()
    {
        _canvas.Update(() =>
        {
            Output.Clear();
            _canvas.ClearScrollback();
            // (with the view at the end again, also while a command works: not the text before for a moment)
            _canvas.Present();
        });
    }

    /// <summary>
    /// The settings of the window: the colors, the texture behind the text, the frame, the font and its size, the gutter at
    /// the left of the upper part, the rows kept to scroll back to, and the columns and rows (only when changed: the window opens at
    /// them). At the start, when the settings are read, and at each prompt, so a setting changed with "set" shows there (the canvas does nothing when it is the
    /// same). A font made larger or smaller keeps the window as large: it gets fewer or more columns and rows
    /// </summary>
    internal void ApplySettings()
    {
        // (in the tone of the setting monochrome: the same palette while the settings stay, so nothing is drawn again)
        _canvas.Palette = Monochrome.Applied(ColorSchemes.Current.Palette);
        _canvas.Texture = WindowTexture.Current();
        // (the frame: that of the operating system, or one drawn in cells around the grid; the window keeps its size)
        _canvas.Frame = FrameOf(Shell.Frame, Shell.FrameStyle, ColorSchemes.Current, Shell.FrameTitle);
        _canvas.FontSize = Shell.FontSize;
        _canvas.FontName = Shell.FontName(Shell.Font);
        // (the lines written after it start after the gutter; those written before stay where they are)
        Output.MarginLeft = Shell.Gutter;
        // (fewer rows than kept now: the oldest go; 0: none kept)
        _canvas.ScrollbackLimit = Shell.Scrollback;
        // (the settings columns and rows: the window opened at that size; changed with "set", it is sized again. Not
        // otherwise, so a window resized by hand keeps its size)
        var grid = (Shell.Columns, Shell.Rows);
        if (_grid is { } applied && applied != grid) _canvas.RequestGridSize(grid.Columns, grid.Rows);
        // (the cursor of the settings, also when no line editor shows the mode: completion off)
        ApplyCursor(Shell.Completion ? _mode : VimMode.Insert);
        _grid = grid;
    }

    /// <summary>
    /// The frame of the settings "frame", "framestyle" and "frametitle": null for the frame of the operating system, or a
    /// frame drawn in the cells around the grid (AsciiCanvas draws it), its lines in the color the scheme has for it (gray in
    /// classic) and the title green, as the line typed is, or no title
    /// </summary>
    internal static CellFrame? FrameOf(string frame, string style, ColorSchemes.Scheme scheme, bool title = true) => frame == Shell.DrawnFrame
        ? new CellFrame
        {
            Style = style switch
            {
                "bar" => CellFrameStyle.Bar,
                "line" => CellFrameStyle.Line,
                _ => CellFrameStyle.Box
            },
            LineStyle = new CellStyle(scheme.Frame),
            TitleStyle = InputStyle,
            ShowsTitle = title
        }
        : null;

    /// <summary>
    /// The directory of the prompt, in the title of the frame drawn in the cells: "Beeline – C:/../Harbour Lights" (setting
    /// frametitle; the window keeps "Beeline" for the taskbar when it is off). The frame of the system shows "Beeline" alone
    /// </summary>
    internal void ShowDirectory(string directory) =>
        // English: the name of the program is the same in all languages
        _canvas.Title = WindowTitle(directory);

    /// <summary>
    /// The title of the window as the settings frame and frametitle have it
    /// </summary>
    internal static string WindowTitle(string directory) =>
        Shell.Frame == Shell.DrawnFrame && Shell.FrameTitle ? TitleOf(directory) : DialogText.ApplicationName;

    /// <summary>
    /// The title of the window: the program and the directory, in which a control character (a name can have one on
    /// Linux and macOS) is shown as "?"
    /// </summary>
    internal static string TitleOf(string directory) =>
        DialogText.ApplicationName + " – " + ShellSession.OnOneLine(directory);

    /// <summary>
    /// The mode of the line typed (setting "editmode" vim): a bar for a cursor in Insert mode and a block in Normal and
    /// Visual mode (a block always without the keys of Vim), and the part selected in Visual mode shown in reverse
    /// </summary>
    internal void ShowLineMode(VimMode mode, (int From, int To)? selected)
    {
        ApplyCursor(mode);
        _canvas.Update(() => DrawMode(mode, selected));
        Present();
    }

    // The cursor of a mode as the settings have it: the shape (cursorbar), the color (cursornormal, cursorinsert) and
    // whether it blinks (cursorblink). Also at each prompt (ApplySettings): a line read whole, with the setting completion
    // off, has no modes, and gets the cursor of Insert mode
    private void ApplyCursor(VimMode mode)
    {
        var vim = Shell.EditMode == Shell.VimEditMode;
        // (Insert mode in the shape of the setting cursorbar: a thin bar, a thick one, a line along the bottom, or the full cell)
        var shape = vim && mode == VimMode.Insert ? CursorColors.Bars[CursorColors.Bar] : CursorShape.Block;
        // (the colors of the settings cursornormal and cursorinsert: without the keys of Vim, that of Insert mode)
        var color = CursorColors.Colors[!vim || mode == VimMode.Insert ? CursorColors.Insert : CursorColors.Normal];
        // (a shape or a color changed shows at the next Present, as a cell changed: presented here, not at the next key)
        if (_canvas.CursorShape != shape) _canvas.CursorShape = shape;
        // (setting cursorblink: off, the cursor stays lit)
        if (_canvas.CursorBlinks != CursorColors.Blink) _canvas.CursorBlinks = CursorColors.Blink;
        if (_canvas.CursorColor != color) _canvas.CursorColor = color;
    }

    private void DrawMode(VimMode mode, (int From, int To)? selected)
    {
        // (the mode at the start of the info line, drawn again when it changed)
        if (mode != _mode)
        {
            _mode = mode;
            if (ModeRow() is { } modeRow) DrawMode(modeRow, Shell.InfoLineInvert ? InvertedLineStyle : LineStyle);
        }

        if (selected is { } part)
        {
            var row = PromptRow;
            for (var x = part.From; x < Math.Min(part.To, _canvas.Columns); x++)
            {
                var cell = _canvas.GetCell(x, row);
                _canvas.SetCell(x, row, cell.Rune, cell.Style with { Attributes = cell.Style.Attributes | CellAttributes.Reverse });
            }
        }
    }

    /// <summary>
    /// A line of a file that a peek shows, in the upper part: its text colored by the styles (setting "syntaxcolors";
    /// the margin with the number stays plain), and a line wider than the window broken at a blank, with the rows after
    /// the first lined up under the text (setting "peekwrap"). A row of help is always broken so, under what the command
    /// does (StyledLine.Hanging)
    /// </summary>
    internal void ShowStyledLine(StyledLine line)
    {
        line = line.Drawn;
        var columns = OutputColumns;
        IReadOnlyList<(int Start, int End)> rows = Shell.PeekWrap || line.AlwaysWraps ? line.Rows(columns) : [(line.TextStart, line.Text.Length)];
        var indent = new string(' ', line.Indent(columns));
        for (var r = 0; r < rows.Count; r++)
        {
            WriteMargin(r == 0 ? line.Text[..line.TextStart] : indent, r < line.Bar.Length ? line.Bar[r] : null, r == 0 && line.Match);
            var (start, end) = rows[r];
            // (runs of chars with the same style written together)
            for (var at = start; at < end;)
            {
                var style = line.Styles is { } styles ? styles[at - line.TextStart] : SyntaxStyle.None;
                var next = at + 1;
                while (next < end && (line.Styles is null || line.Styles[next - line.TextStart] == style)) next++;
                var part = line.Text[at..next];
                if (style == SyntaxStyle.None) Output.Write(part);
                // (a word not in the dictionaries of spell: underlined too, as spell checkers mark one)
                else Output.Write(part, new CellStyle(ColorOf(style), CellColor.Default, style switch
                {
                    SyntaxStyle.Misspelled => CellAttributes.Underline,
                    // (the selection in reverse colors: the text in the color of the background, on the color of the text)
                    SyntaxStyle.Selected => CellAttributes.Reverse,
                    _ => CellAttributes.None
                }));
                at = next;
            }

            Output.WriteLine();
        }
    }

    // What goes before a row of a peek, with the bar in the first column: the mark of a line found goes one column to the
    // right, before the number (without numbers there is no room for both: the mark alone). A row without a margin (a
    // very narrow window) has no bar
    // "match": another line with what was searched for, its mark gray
    private void WriteMargin(string margin, char? bar, bool match)
    {
        var marked = margin.StartsWith('>');
        var style = MarkStyle;
        if (match && !marked && margin.Length > 2)
        {
            (marked, style) = (true, LineStyle);
        }

        if (bar is not { } row || margin.Length < 2 || (marked && margin.Length < 3))
        {
            if (marked) Output.Write(">", style);
            Output.Write(marked ? margin[1..] : margin);
            return;
        }

        Output.Write(row.ToString(), row == PeekBar.Thumb ? BarThumbStyle : LineStyle);
        if (marked) Output.Write(">", style);
        Output.Write(marked ? margin[2..] : margin[1..]);
    }

    // The color of a style: the colors of the Default scheme of Blyant (its Syntax 1 to 12), with green a shade darker
    // than the green of the commands typed, so text in quotes and code are not read as a command
    private static CellColor ColorOf(SyntaxStyle style) => style switch
    {
        // Syntax 1: the words of a language, tags and selectors; bold and list marks
        SyntaxStyle.Keyword or SyntaxStyle.Bold or SyntaxStyle.ListMarker or SyntaxStyle.DiffFile => CellColor.BrightCyan,
        // 2: the names of attributes and properties; italic
        SyntaxStyle.Name or SyntaxStyle.Italic => CellColor.BrightYellow,
        // 3: text in quotes and values; code. 5: links
        SyntaxStyle.String or SyntaxStyle.Code or SyntaxStyle.CodeBlock or SyntaxStyle.Link => CellColor.Green,
        // 4: numbers
        SyntaxStyle.Number => CellColor.BrightMagenta,
        // 7 to 12: the headings of Markdown; a comparison in the colors of headings 1, 5 and 4
        SyntaxStyle.Heading1 or SyntaxStyle.DiffRemoved => CellColor.BrightRed,
        SyntaxStyle.Heading2 => CellColor.BrightMagenta,
        SyntaxStyle.Heading3 => CellColor.BrightYellow,
        SyntaxStyle.Heading4 or SyntaxStyle.DiffPart => CellColor.BrightCyan,
        SyntaxStyle.Heading5 or SyntaxStyle.DiffAdded => CellColor.Green,
        SyntaxStyle.Heading6 => CellColor.BrightBlue,
        // The markers of a peek: the top of the file blue, the end red, more lines above or below yellow
        SyntaxStyle.PeekTop => CellColor.BrightBlue,
        SyntaxStyle.PeekEnd => CellColor.BrightRed,
        // (the yellow of the palette: its bright yellow is too pale to tell from white)
        SyntaxStyle.PeekMore => CellColor.Yellow,
        // A word found, in the color of the mark of a line found
        SyntaxStyle.Match => MarkStyle.Foreground,
        // A word not in the dictionaries of spell, red (and underlined)
        SyntaxStyle.Misspelled => CellColor.BrightRed,
        // The selection: the color of the text, drawn in reverse
        SyntaxStyle.Selected => CellColor.Default,
        // 6: comments, quotes, web addresses and rules
        _ => CellColor.BrightBlack
    };

    // The lower part, drawn again: after the lines changed, or the window was made larger or smaller (the canvas keeps the
    // pinned rows in place itself, at the bottom or at the top; the line across is drawn again for the new width)
    private void Draw()
    {
        ApplySettings();
        // (the height again: a window made lower than the lower part cut it, and made higher it has room for it all)
        _canvas.Update(() =>
        {
            SetHeight();
            DrawLower();
        });
        Present();
    }

    private void DrawLower()
    {
        var columns = _canvas.Columns;
        var y = LowerTop;
        // (at the bottom: the line across first, over the lines; at the top: the lines first, and the line across under the
        // prompt, so it still parts the lower part from what the commands show)
        if (!_top && SeparatorShown)
        {
            DrawSeparator(y);
            y++;
        }

        var promptRow = PromptRow;
        var modeRow = ModeRow();
        for (var i = 0; i < _lines.Count; i++)
        {
            if (y >= promptRow) break;
            var line = _lines[i];
            // (the info line is the first, when there is one, and the path line after it; inverted, settings
            // infolineinvert and pathlineinvert: the whole row)
            var isInfoLine = i == 0 && Shell.InfoLine.Count > 0;
            var style = (isInfoLine ? Shell.InfoLineInvert : Shell.PathLineInvert) ? InvertedLineStyle : LineStyle;
            if (style == LineStyle) _canvas.Fill(new CellRect(0, y, columns, 1));
            else _canvas.Fill(new CellRect(0, y, columns, 1), ' ', style);
            if (y == modeRow)
            {
                // (the mode first, then the info line, cut to the room left)
                var x = DrawMode(y, style);
                _canvas.Write(x, y, TextMetrics.StartPart(line, Math.Max(0, columns - x)), style);
            }
            else
            {
                // (cut here, to the width the window has now: the path at the start, so the folder you are in stays)
                _canvas.Write(0, y, isInfoLine ? TextMetrics.StartPart(line, columns) : ShellSession.PathLineOf(line, columns), style);
            }

            y++;
        }

        if (_top && SeparatorShown) DrawSeparator(promptRow + 1);
    }

    // The line across the window, with the last list on it (setting "listline"), or how far a long task is while it runs
    private void DrawSeparator(int y)
    {
        var columns = _canvas.Columns;
        // (inverted, setting separatorinvert: a bar in the color of the line, the list on it in the color of the
        // background)
        var lineStyle = Shell.SeparatorInvert ? InvertedLineStyle : LineStyle;
        if (Shell.SeparatorInvert) _canvas.Fill(new CellRect(0, y, columns, 1), ' ', lineStyle);
        else _canvas.HLine(0, y, columns, BoxStyle.SingleLine, lineStyle);
        // (how far a long task is, while it runs, in place of the last list)
        if ((_progress ?? (Shell.ListLine ? _list : null)) is { } shown && ListPart(shown, columns) is { Length: > 0 } part)
        {
            _canvas.Write(columns - ListMargin - TextMetrics.WidthOf(part), y, part, lineStyle);
        }
    }

    // The row of the info line, where the mode of the line typed is shown (the keys of Vim, setting "editmode" vim):
    // null without the keys of Vim (also with the setting completion off) or the info line, or when the window has no room for
    // it
    private int? ModeRow()
    {
        if (!Shell.Completion || Shell.EditMode != Shell.VimEditMode || Shell.InfoLine.Count == 0 || _lines.Count == 0) return null;
        // (the first line above the prompt: the top row, or under the line across at the bottom; when there is room for it)
        var row = _top ? 0 : LowerTop + (SeparatorShown ? 1 : 0);
        return row < PromptRow ? row : null;
    }

    // The mode at the start of a row, in its colors, and a blank after it: where the rest of the row starts
    private int DrawMode(int row, CellStyle lineStyle)
    {
        var (label, style) = ModeLabel(_mode);
        _canvas.Write(0, row, label, style);
        _canvas.Write(label.Length, row, " ", lineStyle);
        return label.Length + 1;
    }

    // The name of a mode as Vim shows it (English, as in Vim: the names of the modes are the same in all languages),
    // all as wide, so a mode is written over the one before, and its colors: Normal and Insert those of the cursor in
    // them (settings cursornormal and cursorinsert, blue and green), Visual yellow
    private static (string Label, CellStyle Style) ModeLabel(VimMode mode) => mode switch
    {
        VimMode.Normal => (" NORMAL ", new CellStyle(CellColor.Black, CursorColors.Colors[CursorColors.Normal])),
        VimMode.Visual => (" VISUAL ", new CellStyle(CellColor.Black, CellColor.BrightYellow)),
        VimMode.VisualLine => (" V-LINE ", new CellStyle(CellColor.Black, CellColor.BrightYellow)),
        _ => (" INSERT ", new CellStyle(CellColor.Black, CursorColors.Colors[CursorColors.Insert]))
    };
}
