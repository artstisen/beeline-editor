using System.Text;
using AsciiCanvas;

namespace Beeline;

/// <summary>
/// A writer of the window that writes all its text in one style: the messages of what went wrong ("Unknown command"),
/// in yellow (SplitWindow.Errors). The text is the same as written to any other writer
/// </summary>
internal sealed class StyledWriter : TextWriter
{
    private readonly TextTerminal _terminal;
    private readonly CellStyle _style;

    internal StyledWriter(TextTerminal terminal, CellStyle style)
    {
        _terminal = terminal;
        _style = style;
        // (a line break as the terminal of the window takes it)
        NewLine = "\n";
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) => _terminal.Write(value.ToString(), _style);

    public override void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value)) _terminal.Write(value, _style);
    }

    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));
}
