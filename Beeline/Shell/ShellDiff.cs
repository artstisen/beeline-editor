namespace Beeline;

/// <summary>
/// "diff": two files compared line by line, written as a unified diff, as git diff writes one (LineDiff)
/// </summary>
internal sealed partial class ShellSession
{
    // "diff old.md new.md": what differs between the lines of two files, as a unified diff: "---" and "+++" name the
    // files, "@@ -12,7 +12,8 @@" tells where each part is in each file, "-" is a line only in the first and "+" a line
    // only in the second, with three lines that are the same around them. "diff" alone: the file of $buffer and the
    // buffer (what write would change). -w: lines that differ in blank space alone are the same. Only shows: no file is
    // changed. In the window the lines are in the colors of a diff
    private void Diff(string argument)
    {
        var words = Words(argument);
        var ignoreSpace = words is ["-w", ..];
        if (ignoreSpace) words = [.. words.Skip(1)];
        string oldPath;
        string newPath;
        switch (words)
        {
            case []:
                if (Buffers.Of(Buffers.Main) is not { } buffer)
                {
                    Error(DialogText.NoBuffer);
                    return;
                }

                if (buffer.Source is not { } source)
                {
                    Error(Lang.T("$buffer has no file yet: diff old.md new.md compares two files"));
                    return;
                }

                // (also a link to a file that is gone: on Linux and macOS File.Exists is true for it)
                if (!FileOperations.IsFileThere(source))
                {
                    Error(Lang.F("{0} is not there: write makes it again from $buffer", source));
                    return;
                }

                (oldPath, newPath) = (source, buffer.Path);
                break;
            case [var first, var second] when !first.StartsWith('-') || File.Exists(PathOf(first)):
                if (FileToWorkOn(first, "diff") is not { } firstPath || FileToWorkOn(second, "diff") is not { } secondPath) return;
                (oldPath, newPath) = (firstPath, secondPath);
                break;
            default:
                Error(Lang.T("diff takes two files, or nothing for the file of $buffer and the buffer: diff old.md new.md"));
                return;
        }

        if (ReadableFile(new Item(oldPath, false)) is not { } oldFile || ReadableFile(new Item(newPath, false)) is not { } newFile) return;
        var (oldLines, newLines) = (LinesOfText(oldFile.Text), LinesOfText(newFile.Text));
        if (LineDiff.Compare(oldLines, newLines, ignoreSpace) is not { } lines)
        {
            Error(Lang.F("Too many differences to show (more than {0} lines)", LineDiff.MaxDifferences));
            return;
        }

        var (oldName, newName) = (DiffName(oldPath), DiffName(newPath));
        var notes = DiffNotes(oldFile, oldName, newFile, newName);
        if (lines.TrueForAll(line => line.Kind == LineDiff.Kind.Same))
        {
            // (with -w, "except for blank space" only when some line differs in it)
            var spaceDiffers = ignoreSpace && lines.Exists(line => oldLines[line.Old] != newLines[line.New]);
            Line((notes.Count > 0, spaceDiffers) switch
            {
                (true, true) => Lang.T("The lines are the same, except for blank space"),
                (true, false) => Lang.T("The lines are the same"),
                (false, true) => Lang.T("The files are the same, except for blank space"),
                _ => Lang.T("The files are the same")
            });
            foreach (var note in notes) Line(note);
            return;
        }

        var unified = LineDiff.Format(lines, oldName, newName);
        // (in the window in the colors of a diff file, the setting syntaxcolors)
        var colored = ShowStyledLine is not null && Shell.SyntaxColors;
        var state = 0;
        foreach (var row in unified.Text.Split('\n'))
        {
            var styles = colored ? SyntaxHighlighter.Highlight(SyntaxType.Diff, row, state, out state) : null;
            // (a tab as blanks up to the next tab stop at a terminal, as a peek shows it: the window breaks the row and
            // counts it for the pages as it is drawn; to a file and $out the tab stays)
            StyledTextLine(StyledLine.Of(string.Empty, row, TabsShown(row), styles, Shell.TabSpaces));
        }

        Line(Lang.F("Changes: {0}, lines added: {1}, removed: {2}", unified.Changes.Count, unified.Added, unified.Removed));
        if (ignoreSpace) Line(Lang.T("Blank space is not compared (-w)"));
        foreach (var note in notes) Line(note);
    }

    // A file as diff names it: the path from the directory, when the file is in it, else the whole path ($buffer for
    // the buffer)
    private string DiffName(string path)
    {
        var relative = Path.GetRelativePath(Directory, path);
        // (".." alone or as the first folder is outside the directory; a file named "..notes.md" is in it)
        var outside = relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                      relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative);
        // (a name with a line break, as Linux and macOS allow, is one line: the break shown as "?")
        return Buffers.Shown(outside ? path : relative).Replace('\n', '?');
    }

    // What the lines do not tell: the line endings and the encodings of the files, when they differ, and a line break
    // at the end of one file alone
    private static List<string> DiffNotes(TextFile oldFile, string oldName, TextFile newFile, string newName)
    {
        List<string> notes = [];
        static bool HasBreaks(string text) => text.AsSpan().IndexOfAny('\n', '\r') >= 0;
        if (HasBreaks(oldFile.Text) && HasBreaks(newFile.Text) && oldFile.LineEndingLabel != newFile.LineEndingLabel)
        {
            notes.Add(Lang.F("Line endings: {0} in {1}, {2} in {3}", oldFile.LineEndingLabel, oldName, newFile.LineEndingLabel, newName));
        }

        if (oldFile.EncodingLabel != newFile.EncodingLabel)
        {
            notes.Add(Lang.F("Encodings: {0} in {1}, {2} in {3}", oldFile.EncodingLabel, oldName, newFile.EncodingLabel, newName));
        }

        static bool EndsWithBreak(string text) => text[^1] is '\n' or '\r';
        if (oldFile.Text.Length > 0 && newFile.Text.Length > 0 && EndsWithBreak(oldFile.Text) != EndsWithBreak(newFile.Text))
        {
            notes.Add(Lang.F("No line break at the end of {0}", EndsWithBreak(oldFile.Text) ? newName : oldName));
        }

        return notes;
    }
}
