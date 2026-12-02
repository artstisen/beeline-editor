using System.Globalization;

namespace Beeline;

/// <summary>
/// The files Beeline is started with, as a program that opens files is: "Beeline notes.md" (from "Open with", a file
/// dropped on the program, or a terminal), "Beeline notes.md +12" at line 12 (also "+12 notes.md", as in Vim). Nothing
/// else is taken from the command line: no options. Several files: the first is opened, and all of them are the last
/// list ("open 2")
/// </summary>
internal static class StartFiles
{
    /// <summary>
    /// What Beeline is started with: the full paths of the files (empty: none), and the line to open the first at
    /// </summary>
    internal sealed record Start(IReadOnlyList<string> Files, int? Line);

    /// <summary>
    /// The words of the command line: files, relative to the directory Beeline is started in, and "+12", a line (a file
    /// of that name there is that file). The last line given counts
    /// </summary>
    internal static Start Parse(IReadOnlyList<string> words, string current)
    {
        List<string> files = [];
        int? line = null;
        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word)) continue;
            string path;
            try
            {
                path = Path.GetFullPath(word, current);
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // (a name no file can have: open tells it, as typed)
                files.Add(word);
                continue;
            }

            if (IsLine(word, out var number) && !File.Exists(path) && !Directory.Exists(path))
            {
                line = number;
                continue;
            }

            files.Add(path);
        }

        // (a file given twice is opened once, and is one row)
        return new Start([.. files.Distinct(FileOperations.NameComparer)], line);
    }

    // "+12": a line (from 1)
    private static bool IsLine(string word, out int number)
    {
        number = 0;
        return word.Length > 1 && word[0] == '+' && word[1..].All(char.IsAsciiDigit) &&
               int.TryParse(word.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
               number >= 1;
    }
}
