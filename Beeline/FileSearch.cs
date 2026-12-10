using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// Search for files in a directory (and the directories in it): by name, and by a text in the files.
/// The class knows nothing about the console: "find" shows the result.
///
/// A name is found if it contains the text given. "*" and "?" stand for any characters and any one
/// character, and then the whole name must match ("*.md"). As a regular expression the name, and a line of
/// the file, must have a match. Hidden files and directories are not searched, links to directories are not
/// followed, and only text files are searched for text.
/// </summary>
internal static class FileSearch
{
    /// <summary>
    /// The largest number of files found (the search stops there)
    /// </summary>
    internal const int MaxResults = 5000;

    /// <summary>
    /// The most files a search by text lists to read: the search stops listing there, and reads those (ListCapped)
    /// </summary>
    internal const int MaxListed = 100_000;

    private const int MaxShownLineLength = 200;
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    internal sealed class Options
    {
        internal string Name = string.Empty; // Empty: all names
        internal string Text = string.Empty; // Empty: the content of the files is not searched
        internal bool IsRegex;
        internal bool MatchCase;
        internal bool Subfolders = true;
        internal bool TextWildcards; // "*" and "?" in the text stand for any characters and any one (the shell's find)
    }

    internal sealed class Result
    {
        internal string Path = string.Empty;
        internal bool IsDirectory;
        internal int Line = -1; // The first line with the text (from 0), when the content was searched
        internal string LineText = string.Empty;
    }

    /// <summary>
    /// How far a search is: the files listed so far (Found), and in a search by text the files read of all of them (Read
    /// and Total, 0 while the files are listed)
    /// </summary>
    internal readonly record struct Progress(int Found, int Read, int Total);

    internal sealed class Outcome
    {
        internal readonly List<Result> Results = [];
        internal bool Stopped; // Stopped by the user
        internal bool Capped; // Stopped at the largest number of files
        internal bool ListCapped; // A search by text listed MaxListed files to read, and stopped listing there
        internal int Unreadable; // Directories that could not be read
        internal int UnreadableFiles; // Files whose text could not be read (find -t)
        internal int TooSlow; // Files where the text pattern took too long on a line, without a match before it
    }

    /// <summary>
    /// Check what is to be searched for
    /// </summary>
    /// <returns>DialogText.Success, or what is wrong</returns>
    internal static string Validate(Options options)
    {
        if (options.Name.Trim().Length == 0 && options.Text.Length == 0) return DialogText.SearchNothing;
        if (!options.IsRegex) return DialogText.Success;
        try
        {
            if (options.Name.Trim().Length > 0) _ = new Regex(options.Name.Trim());
            if (options.Text.Length > 0) _ = new Regex(options.Text);
        }
        catch (ArgumentException e)
        {
            return DialogText.SearchInvalidPattern + e.Message;
        }

        return DialogText.Success;
    }

    /// <summary>
    /// The pattern a name must match: what was written as a regular expression, or made from a text
    /// with "*" and "?" (null: all names)
    /// </summary>
    internal static Regex? NamePattern(Options options)
    {
        var name = options.Name.Trim();
        if (name.Length == 0) return null;
        var regexOptions = RegexOptions.CultureInvariant | (options.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        if (options.IsRegex) return new Regex(name, regexOptions, MatchTimeout);
        // With wildcards the whole name must match
        var wildcards = name.Contains('*') || name.Contains('?');
        var pattern = Escaped(name, wildcards);
        if (wildcards) pattern = "^" + pattern + "$";

        return new Regex(pattern, regexOptions, MatchTimeout);
    }

    private static Regex? TextPattern(Options options)
    {
        if (options.Text.Length == 0) return null;
        var regexOptions = RegexOptions.CultureInvariant | (options.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        if (options.IsRegex) return new Regex(options.Text, regexOptions, MatchTimeout);
        return new Regex(Escaped(options.Text, options.TextWildcards), regexOptions, MatchTimeout);
    }

    // A text as a regular expression of itself; with wildcards, "storm*night": "storm", then anything in the same
    // line, then "night" (a part of a line, as without them), and "?" one character
    internal static string Escaped(string text, bool wildcards)
    {
        var pattern = Regex.Escape(text);
        return wildcards ? pattern.Replace("\\*", ".*").Replace("\\?", ".") : pattern;
    }

    /// <summary>
    /// The text of a search as find -t takes it: a part of a line, letter case alike, "*" any characters and "?" one
    /// ("storm*night": "storm", then anything in the same line, then "night")
    /// </summary>
    internal static Regex WildcardText(string text) =>
        new(Escaped(text, true), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, MatchTimeout);

    /// <summary>
    /// A regular expression typed with "-x" ("find -x", "peek -x /...", "replace -x", "lines ... replace -x"), with the
    /// time a match may take (a match slower than that is stopped). Null, with what is wrong, when it is not one
    /// </summary>
    internal static Regex? Expression(string pattern, bool ignoreCase, out string problem)
    {
        problem = string.Empty;
        try
        {
            return new Regex(pattern, RegexOptions.CultureInvariant | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None),
                MatchTimeout);
        }
        catch (ArgumentException e)
        {
            problem = DialogText.SearchInvalidPattern + e.Message;
            return null;
        }
    }

    /// <summary>
    /// The text of a search: a regular expression ("-x"), or a part of a line with "*" and "?" (letter case alike
    /// either way). Null, with what is wrong, for a regular expression that is not one
    /// </summary>
    internal static Regex? SearchPattern(string text, bool expression, out string problem)
    {
        problem = string.Empty;
        return expression ? Expression(text, true, out problem) : WildcardText(text);
    }

    /// <summary>
    /// The new text of "replace -x" as typed made as .NET reads it: "\0" is what matched and "\1" to "\9" the groups
    /// ("$1" would be put in by the shell as a value), "\\" is a backslash, and "$" is a "$". Null, with what is wrong,
    /// for a group the pattern does not have (nothing is replaced then)
    /// </summary>
    internal static string? Replacement(string typed, Regex pattern, out string problem)
    {
        problem = string.Empty;
        var groups = pattern.GetGroupNumbers();
        var result = new System.Text.StringBuilder(typed.Length + 4);
        for (var i = 0; i < typed.Length; i++)
        {
            if (typed[i] == '\\' && i + 1 < typed.Length && typed[i + 1] is >= '0' and <= '9')
            {
                // ("${1}": "\10" is group 1 and a "0", not group 10)
                var group = typed[++i] - '0';
                if (!groups.Contains(group))
                {
                    problem = Lang.F("-x: the pattern has no group {0} (\\{0} in the new text)", group);
                    return null;
                }

                result.Append("${").Append(group).Append('}');
            }
            else if (typed[i] == '\\' && i + 1 < typed.Length && typed[i + 1] == '\\')
            {
                result.Append('\\');
                i++;
            }
            else if (typed[i] == '$')
            {
                result.Append("$$");
            }
            else
            {
                result.Append(typed[i]);
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// A line with the matches of a regular expression replaced (the replacement as Replacement makes it), and how
    /// many of them changed. Null when a match took too long: the caller writes nothing
    /// </summary>
    internal static (string Line, int Count)? ReplacedByExpression(Regex pattern, string line, string replacement)
    {
        var count = 0;
        try
        {
            var result = pattern.Replace(line, match =>
            {
                var made = match.Result(replacement);
                if (made != match.Value) count++;
                return made;
            });
            return (result, count);
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// A line has the text of a search (a search too slow is no match)
    /// </summary>
    internal static bool Matches(Regex pattern, string line) => Matches(pattern, line, out _);

    /// <summary>
    /// A line has the text of a search; "tooSlow": the match took too long (it is no match then)
    /// </summary>
    internal static bool Matches(Regex pattern, string line, out bool tooSlow)
    {
        // (a pattern that took too long once gives up at once on the lines after it: each command makes its own
        // pattern, so a search over many lines or files waits a second, not a second for each line)
        tooSlow = SlowPatterns.TryGetValue(pattern, out _);
        if (tooSlow) return false;
        try
        {
            return pattern.IsMatch(line);
        }
        catch (RegexMatchTimeoutException)
        {
            SlowPatterns.AddOrUpdate(pattern, pattern);
            tooSlow = true;
            return false;
        }
    }

    // The patterns that took too long (kept only while the pattern is used)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Regex, Regex> SlowPatterns = [];

    private static bool IsMatch(Regex? pattern, string text) => pattern is null || Matches(pattern, text);

    /// <summary>
    /// Search a directory
    /// </summary>
    /// <param name="root">The directory</param>
    /// <param name="options">What to search for (it must be valid)</param>
    /// <param name="progress">Called before each directory is listed and, in a search by text, before each file is read,
    /// with how far the search is. Returns false to stop: the files found so far are kept</param>
    internal static Outcome Search(string root, Options options, Func<Progress, bool>? progress = null, int maxListed = MaxListed)
    {
        var outcome = new Outcome();
        var namePattern = NamePattern(options);
        var textPattern = TextPattern(options);
        // A search by text lists the files first, then reads them, so it can tell how many there are to read. The order is
        // the same: the files of a directory, then the directories in it
        List<string> toRead = [];
        var directories = new Stack<string>();
        directories.Push(root);
        while (directories.Count > 0)
        {
            var directory = directories.Pop();
            if (progress is not null && !progress(new Progress(textPattern is null ? outcome.Results.Count : toRead.Count, 0, 0)))
            {
                outcome.Stopped = true;
                return outcome;
            }

            List<FileSystemInfo> entries;
            try
            {
                entries = [.. new DirectoryInfo(directory).EnumerateFileSystemInfos()
                    .Where(entry => !FileOperations.IsHidden(entry))
                    .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)];
            }
            catch
            {
                outcome.Unreadable++;
                continue;
            }

            var subDirectories = new List<string>();
            foreach (var entry in entries)
            {
                var isDirectory = (entry.Attributes & FileAttributes.Directory) != 0;
                // A link to a directory is not followed, so the search cannot go in circles
                if (isDirectory && options.Subfolders && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    subDirectories.Add(entry.FullName);
                }

                if (!IsMatch(namePattern, entry.Name)) continue;
                if (textPattern is not null)
                {
                    // Only files have text
                    if (!isDirectory) toRead.Add(entry.FullName);
                    if (toRead.Count >= maxListed)
                    {
                        outcome.ListCapped = true;
                        break;
                    }

                    continue;
                }

                outcome.Results.Add(new Result { Path = entry.FullName, IsDirectory = isDirectory });
                if (outcome.Results.Count >= MaxResults)
                {
                    outcome.Capped = true;
                    return outcome;
                }
            }

            // (as many files listed as are read: no more directories)
            if (outcome.ListCapped) break;
            // The directories are searched in the order of their names
            for (var i = subDirectories.Count - 1; i >= 0; i--) directories.Push(subDirectories[i]);
        }

        if (textPattern is null) return outcome;
        for (var i = 0; i < toRead.Count; i++)
        {
            if (progress is not null && !progress(new Progress(toRead.Count, i, toRead.Count)))
            {
                outcome.Stopped = true;
                return outcome;
            }

            var result = new Result { Path = toRead[i], IsDirectory = false };
            if (!FindText(toRead[i], textPattern, result, out var tooSlow, out var unreadable))
            {
                if (tooSlow) outcome.TooSlow++;
                // (told: the search may have missed something)
                if (unreadable) outcome.UnreadableFiles++;
                continue;
            }

            outcome.Results.Add(result);
            if (outcome.Results.Count >= MaxResults)
            {
                outcome.Capped = true;
                return outcome;
            }
        }

        return outcome;
    }

    /// <summary>
    /// The first line of a text file with a text, as find -t finds it (from 0, and the line as shown), for "recent -t"
    /// and the other lists of the shell; null when no line has it, or the file is not a text file that can be read
    /// </summary>
    internal static (int Line, string Text)? FirstLineWith(string path, Regex pattern)
    {
        var result = new Result { Path = path };
        return FindText(path, pattern, result, out _, out _) ? (result.Line, result.LineText) : null;
    }

    // Find the first line of a text file with a match. False if there is none, or the file is not a text file
    // that can be opened (too large, not text)
    // ("tooSlow": a line took too long, and no line before it matched; "unreadable": the file could not be read)
    private static bool FindText(string path, Regex pattern, Result result, out bool tooSlow, out bool unreadable)
    {
        tooSlow = false;
        unreadable = false;
        string text;
        try
        {
            text = TextFile.Load(path).Text;
        }
        catch (InvalidDataException)
        {
            // Not text, or too large (an image, a PDF): not searched, as a file without the text
            return false;
        }
        catch
        {
            unreadable = true;
            return false;
        }

        // A file with a null char is not text (as in peek and :diff): its "lines" would be found as garbage
        if (text.Contains('\0')) return false;

        var lineNumber = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (Matches(pattern, line, out var slow))
            {
                result.Line = lineNumber;
                result.LineText = line.Trim();
                if (result.LineText.Length > MaxShownLineLength) result.LineText = result.LineText[..MaxShownLineLength];
                return true;
            }

            tooSlow |= slow;
            lineNumber++;
        }

        return false;
    }
}
