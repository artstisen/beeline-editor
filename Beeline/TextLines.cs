namespace Beeline;

/// <summary>
/// Changes to the lines of a text that the shell makes without a screen: "trim" and "trim!" (the blank space at line
/// ends), the lines sorted ("lines ... sort") and joined ("lines ... join"). A text has lines ending in "\n" (TextBuffer.Normalize). It does
/// not touch the console, so it can be tested
/// </summary>
internal static class TextLines
{
    /// <summary>
    /// The most copies "lines ... dup" and "blank" make at once
    /// </summary>
    internal const int MaxCopies = 500;

    /// <summary>
    /// The most characters in the name of a tag or of a window of peek
    /// </summary>
    internal const int MaxNameLength = 40;

    /// <summary>
    /// A name of a tag or of a window of peek: letters, digits, "-" and "_", at most MaxNameLength, starting with a
    /// letter (or also a digit, for a tag: a window's name must not be read as a row number)
    /// </summary>
    internal static bool IsName(string name, bool digitFirst) =>
        name.Length is > 0 and <= MaxNameLength && (char.IsLetter(name[0]) || (digitFirst && char.IsDigit(name[0]))) &&
        name.All(c => char.IsLetterOrDigit(c) || c is '-' or '_');

    /// <summary>
    /// The most characters put in a file at once
    /// </summary>
    internal const long MaxPutLength = 10_000_000;

    /// <summary>
    /// True for a Markdown file, by the extension of its name ("trim" keeps the line breaks of Markdown)
    /// </summary>
    internal static bool IsMarkdown(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() is ".md" or ".markdown" or ".mdown" or ".mkd";

    // The extensions of files of text (the file is not read to tell)
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".markdown", ".mdown", ".mkd", ".txt", ".log", ".csv", ".tsv", ".yaml", ".yml", ".toml", ".tex", ".bib",
        ".rst", ".adoc", ".org", ".typ", ".html", ".htm", ".xhtml", ".css", ".js", ".mjs", ".cjs", ".cs", ".csx",
        ".php", ".phtml", ".json", ".xml", ".xsd", ".xsl", ".xslt", ".svg", ".xaml", ".rss", ".atom", ".plist",
        ".csproj", ".props", ".targets", ".resx", ".diff", ".patch", ".macro", ".ini", ".cfg", ".conf",
        ".editorconfig", ".cpp", ".cc", ".cxx", ".c++", ".hpp", ".hh", ".hxx", ".c", ".h", ".rs", ".py", ".pyw",
        ".pyi", ".ps1", ".psm1", ".psd1", ".bat", ".cmd", ".sh", ".bash", ".zsh", ".ksh", ".bashrc", ".bash_profile",
        ".profile", ".zshrc"
    };

    /// <summary>
    /// True if a file is text, as told by the extension of its name (the file is not read)
    /// </summary>
    internal static bool IsTextFile(string fileName) => TextExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>
    /// The text with the blank space (spaces and tabs) at the end of the lines removed. In Markdown, two spaces or
    /// more at the end of a line of text followed by another is a line break: it is kept, unless "all" ("trim!").
    /// The message tells what was done
    /// </summary>
    internal static string Trimmed(string text, bool markdown, bool all, out string message)
    {
        var lines = text.Split(TextBuffer.NewLine);
        var keepBreaks = markdown && !all;
        var trimmed = 0;
        var kept = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var end = TrailingBlankStart(line);
            if (end == line.Length) continue;
            if (keepBreaks && IsMarkdownLineBreak(line, end, i + 1 < lines.Length ? lines[i + 1] : null))
            {
                kept++;
                continue;
            }

            lines[i] = line[..end];
            trimmed++;
        }

        message = trimmed == 0 && kept == 0 ? Lang.T("No blank space at line ends")
            : kept == 0 ? Lang.F("Lines trimmed: {0}", trimmed)
            : Lang.F("Trimmed: {0}, line breaks kept: {1} (trim! all)", trimmed, kept);
        return string.Join(TextBuffer.NewLine, lines);
    }

    /// <summary>
    /// Where the blank space (spaces and tabs) at the end of a line starts (the length of the line if there is none)
    /// </summary>
    private static int TrailingBlankStart(string line)
    {
        var end = line.Length;
        while (end > 0 && line[end - 1] is ' ' or '\t') end--;
        return end;
    }

    // Two spaces or more (no tab) after text, with a line of text after it: a line break of Markdown
    private static bool IsMarkdownLineBreak(string line, int end, string? next) =>
        end > 0 && line.Length - end >= 2 && line.IndexOf('\t', end) < 0 && next is not null && next.Trim().Length > 0;

    /// <summary>
    /// Lines joined into one, as J in Vim joins them: the blank space at the start of each line after the first is
    /// taken off, and a space is put between, but not after a line that is empty or ends in a blank, and not for a
    /// line that is blank (it adds nothing)
    /// </summary>
    internal static string Joined(IReadOnlyList<string> lines)
    {
        var joined = lines[0];
        foreach (var line in lines.Skip(1))
        {
            var next = line.TrimStart(' ', '\t');
            if (next.Length == 0) continue;
            joined += joined.Length == 0 || joined[^1] is ' ' or '\t' ? next : " " + next;
        }

        return joined;
    }

    /// <summary>
    /// Lines sorted by the value of their characters ("ignoreCase": upper and lower case alike), or the other way
    /// ("reverse")
    /// </summary>
    internal static List<string> SortedLines(IReadOnlyList<string> lines, bool reverse, bool ignoreCase)
    {
        var comparer = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var sorted = lines.Order(comparer).ToList();
        if (reverse) sorted.Reverse();
        return sorted;
    }
}
