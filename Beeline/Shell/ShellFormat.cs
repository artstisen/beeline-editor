using Beeline.Format.Core;
using Beeline.Format.Css;
using Beeline.Format.Html;
using Beeline.Format.Xml;

namespace Beeline;

/// <summary>
/// "format": an HTML, CSS or XML file formatted: the indents (two spaces), and where the lines break. Only blank space
/// changes, never the content, and the whole file is formatted. Beeline asks first, with how many lines change, and the
/// file is then saved as any change (its line endings and any byte order mark kept), a step of undo. The formatters are
/// taken from Blyant 1.6.3 (Beeline/Format)
/// </summary>
internal sealed partial class ShellSession
{
    // "format page.html", "format 3", "format" ($file): the file formatted, after a question. A file that cannot be
    // formatted safely (a block never closed, XML that is not well-formed) is left as it is, and why is told, with the line
    private void FormatFile(string argument)
    {
        var words = Words(argument);
        if (words.Count > 1)
        {
            Error(Lang.T("Give one file: format page.html"));
            return;
        }

        if (words.Count == 0 && _file is null)
        {
            Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            return;
        }

        if (EditableFile(words.Count == 1 ? words[0] : _file!) is not { } editable) return;
        var (item, file) = editable;
        var name = Path.GetFileName(item.Path);
        var kind = SourceDocument.DetectKind(name);
        IFormatter? formatter = kind switch
        {
            DocumentKind.Html => new HtmlFormatter(),
            DocumentKind.Css => new CssFormatter(),
            DocumentKind.Xml => new XmlFormatter(),
            _ => null
        };
        if (formatter is null)
        {
            Error(Lang.F("{0}: only HTML, CSS and XML files can be formatted (.html, .css, .xml, .svg ...)", name));
            return;
        }

        string formatted;
        try
        {
            formatted = TextBuffer.Normalize(formatter.Format(new SourceDocument(string.Empty, file.Text, kind), new FormatOptions { NewLine = "\n" }));
        }
        catch (Beeline.Format.Core.FormatException e)
        {
            // (the message of the formatter, with the line)
            Error(Lang.F("{0} is not formatted: {1}", item.Path, e.Message));
            return;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A fault of the formatter: the file is left as it is, and the fault is logged (never the text)
            EventLog.Add(DialogText.LogShell + ": format failed: " + e.GetType().Name);
            Error(Lang.F("{0} is not formatted: {1}", item.Path, e.Message));
            return;
        }

        // (a file of blank space alone is left as it is: never written empty)
        if (formatted == file.Text || file.Text.Trim().Length == 0)
        {
            Line(Lang.F("{0}: already formatted", item.Path));
            return;
        }

        var lines = LinesOfText(formatted).Count;
        if (!ChoiceBox.Confirm(Lang.T("Format"), Lang.F("{1} of {2} lines of {0} change: format it?", name, ChangedLines(file.Text, formatted), lines),
                Lang.T("The indents and line breaks change, and undo puts the file back"), false))
        {
            Line(Lang.T("Nothing was changed"));
            return;
        }

        // (changed by another program while the question was open: not written over)
        if (Changed(item.Path, file))
        {
            Error(Lang.F("{0} was changed meanwhile: nothing written (run format again)", item.Path));
            return;
        }

        if (!SavedEdit(file, formatted, "Format", item.Path)) return;
        // (the file worked on; its lines are numbered anew, so $line is none until a command works on a line)
        LastList = [item];
        if (IsFile(item.Path)) _line = null;
        Line(Lang.F("{0}: formatted", item.Path));
    }

    // How many lines of a text change: the lines taken out or put in, whichever are more (each line counted once, so a
    // line that only moves is not counted). At least 1 when the text changes only at its end (a line break)
    private static int ChangedLines(string before, string after)
    {
        Dictionary<string, int> old = new(StringComparer.Ordinal);
        foreach (var line in LinesOfText(before)) old[line] = old.GetValueOrDefault(line) + 1;
        var added = 0;
        foreach (var line in LinesOfText(after))
        {
            if (old.GetValueOrDefault(line) > 0) old[line]--;
            else added++;
        }

        return Math.Max(1, Math.Max(added, old.Values.Sum()));
    }
}
