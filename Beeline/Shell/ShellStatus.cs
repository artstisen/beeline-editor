using System.Globalization;

namespace Beeline;

/// <summary>
/// "status": the values Beeline keeps, at a glance: where you are (the directory, @, &amp;, pb and the buffer), the
/// registers, the values set by Beeline, the tags and their files, the saved peeks, the macros and the hotlist
/// </summary>
internal sealed partial class ShellSession
{
    // "status": one section after another, a row for each value, the rows not numbered: status only shows, and leaves
    // the last list as it was (open 3 still takes a row of the list before it). A register with several lines shows
    // the first and the count, as reg does; reg name shows it all. In the window the headings are in the color of the
    // headings of help, the names of the rows yellow and "(none)" gray: the text written is the same
    private void Status(string argument)
    {
        if (argument.Trim().Length > 0)
        {
            Error(Lang.T("status takes nothing after it"));
            return;
        }

        // Where you are: the directory, and what @, & and pb stand for, as the info line shows them, and the buffer
        HeadingLine(Lang.T("Where you are:"));
        // (English: the names of the values are the same in all languages)
        StatusRows([
            ("dir", Directory),
            ("@", AtShown()),
            ("&", RepeatShown()),
            ("pb", _lastWindow is null ? "--" : _lastWindow.Length == 0 ? Lang.T("(default)") : _lastWindow)
        ]);
        foreach (var line in BufferLines()) TextLine("  " + line);

        // The registers you made, then the values Beeline sets, apart from them
        HeadingLine(Lang.T("Registers:"));
        var width = ShellRegisters.All.Keys.Concat(Listed).DefaultIfEmpty("$").Max(key => key.Length) + 1;
        if (ShellRegisters.All.Count == 0) StatusNone();
        foreach (var (key, value) in ShellRegisters.All) NamedRow("  $" + key.PadRight(width) + RegisterShown(value), key.Length + 1);
        HeadingLine(Lang.T("Set by Beeline:"));
        foreach (var (name, row) in ReservedRows(width)) NamedRow(row, name.Length + 1);
        foreach (var reserved in Listed.Where(reserved => !ShellRegisters.HoldsLines(reserved)))
        {
            if (ShellRegisters.Get(reserved) is { } value) NamedRow("  $" + reserved.PadRight(width) + value, reserved.Length + 1);
        }

        // The tags, each with the files it is on
        HeadingLine(Lang.T("Tags:"));
        FileTags.Load();
        StatusRows([.. FileTags.All().Select(tag =>
            (tag.Tag, string.Join(", ", FileTags.FilesWith(tag.Tag).Select(path => Shown(path, false)))))]);

        // The windows of peek kept: the name ("-" for the one without a name), the lines and the file
        HeadingLine(Lang.T("Saved peeks:"));
        PeekMarks.Load();
        StatusRows([.. PeekMarks.Saved.Select(saved =>
            (saved.Name.Length > 0 ? saved.Name : "-", RangeText(saved.Window) + "  " + Shown(saved.Window.Path, false)))]);

        // The macros: the command of each key
        HeadingLine(Lang.T("Macros:"));
        Macros.Load();
        StatusRows([.. Macros.All().Select(macro => (macro.Key.ToString(CultureInfo.InvariantCulture), ControlsAsMarks(macro.Command)))]);

        // The directories of the hotlist, with any name
        HeadingLine(Lang.T("Hotlist:"));
        DirectoryHotlist.Load();
        StatusRows([.. DirectoryHotlist.Items.Select(entry =>
            (entry.Name.Length > 0 ? entry.Name : "-", Shown(entry.Path, true)))]);
    }

    // The rows of a section: a name and a value, the values lined up; "(none)" for a section with none
    private void StatusRows(IReadOnlyList<(string Name, string Value)> rows)
    {
        if (rows.Count == 0)
        {
            StatusNone();
            return;
        }

        var width = rows.Max(row => row.Name.Length) + 2;
        foreach (var (name, value) in rows) NamedRow("  " + name.PadRight(width) + value, name.Length);
    }

    // A row of status, "  name  value": in the window the name yellow, as the names of a language are; a value too
    // long for the window goes on under it
    private void NamedRow(string row, int nameLength)
    {
        const int indent = 2;
        // (a path with a line break in it, as Linux and macOS allow)
        row = row.Replace('\n', '?');
        StyledTextLine(new StyledLine(row, indent, Styled(row.Length - indent, nameLength, SyntaxStyle.Name)));
    }

    // "(none)" for a section with nothing in it: in the window gray, as a comment is
    private void StatusNone()
    {
        var text = "  " + Lang.T("(none)");
        StyledTextLine(new StyledLine(text, 2, Styled(text.Length - 2, text.Length - 2, SyntaxStyle.Comment)));
    }
}
