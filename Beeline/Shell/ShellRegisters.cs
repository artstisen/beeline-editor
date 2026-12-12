using System.Text;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The registers of the shell: named values ("docs", "note") that a command line uses with $name ("copy plot.md
/// $docs"). A value is a text, a path, or lines (collected with "reg notes += $peek"; in the file the lines after
/// the first start with a tab), and the names set by Beeline ($clip, $peek, $pwd, $file, $date ...) are put in too. They are kept in the
/// data directory between sessions (registers.txt: a line "name", a tab, and the value). A name starts with a letter,
/// and has letters, digits and "_" (letter case alike: kept in lowercase). This class does not touch the console
/// </summary>
internal static partial class ShellRegisters
{
    internal const string FileName = "registers.txt";

    /// <summary>
    /// The file of the registers, for tests (null: in the data directory)
    /// </summary>
    internal static string? FilePathOverride { get; set; }

    internal static string FilePath => FilePathOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), FileName);

    private static readonly SortedDictionary<string, string> Values = new(StringComparer.Ordinal);

    /// <summary>
    /// The registers, by name
    /// </summary>
    internal static IReadOnlyDictionary<string, string> All => Values;

    /// <summary>
    /// The name of $clip: the text the shell's "clip" copied last. It is not a register a user can set, and is kept in
    /// Beeline only (not in the file, and not read from the clipboard of the system)
    /// </summary>
    internal const string ClipName = "clip";

    /// <summary>
    /// $clip: the text "clip" copied last in this Beeline (null: nothing yet). It may have more than one line
    /// </summary>
    internal static string? Clip
    {
        get;
        set
        {
            field = value;
            ClipVersion++;
        }
    }

    /// <summary>
    /// Counts the times $clip was set, so p on the line typed (the keys of Vim) can tell whether $clip was copied after
    /// the line's last delete
    /// </summary>
    internal static long ClipVersion { get; private set; }

    /// <summary>
    /// True for the name of $clip (letter case alike)
    /// </summary>
    internal static bool IsClip(string name) => name.Equals(ClipName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The names set by Beeline, not registers: $clip (the text clip copied last), $peek (the lines peek showed last), $out
    /// (the lines the last command wrote), $nav (the files worked on), $grab (the files grabbed), $split (the files of the
    /// last split), $pwd (the directory the shell is
    /// in), $file (the file the last command worked on), $line (the line of it), $calc (the result of the last calc), $date, $time and $now,
    /// and $buffer (the buffer: in the place of a file it is the buffer, and $buffer[3] is line 3 of its text).
    /// They cannot be set or taken away, and a line of one of them in the file is kept as a line that is not a register
    /// </summary>
    internal static readonly string[] Reserved = [ClipName, PeekName, OutName, NavName, GrabName, SplitName, "pwd", "prev", "file", "line", CursorName, SelectionName, SelectedName, "tag", "cmd", CalcName, "date", "time", "now", Buffers.Main];

    /// <summary>
    /// The name of $nav: the files of the navigation, the newest first (nav)
    /// </summary>
    internal const string NavName = "nav";

    /// <summary>
    /// The files of the navigation, for $nav, the newest first and one on each line (null: none yet; set by the shell)
    /// </summary>
    internal static Func<string?>? NavSource { get; set; }

    /// <summary>
    /// The name of $grab: the files grabbed, in the order they were grabbed (grab)
    /// </summary>
    internal const string GrabName = "grab";

    /// <summary>
    /// The files grabbed, for $grab, one on each line (null: none; set by the shell)
    /// </summary>
    internal static Func<string?>? GrabSource { get; set; }

    /// <summary>
    /// The name of $split: the two files the last split showed, the upper first (split)
    /// </summary>
    internal const string SplitName = "split";

    /// <summary>
    /// The files of the last split, for $split, one on each line (null: no split yet; set by the shell)
    /// </summary>
    internal static Func<string?>? SplitSource { get; set; }

    /// <summary>
    /// The names of $cursor ("12:9"), $selection ("12:9-20") and $selected (the text selected): cursor and select
    /// </summary>
    private const string CursorName = "cursor";

    private const string SelectionName = "selection";

    internal const string SelectedName = "selected";

    /// <summary>
    /// The cursor, the selection and the text selected, for $cursor, $selection and $selected (null: none; set by the shell)
    /// </summary>
    internal static Func<string?>? CursorSource { get; set; }

    internal static Func<string?>? SelectionSource { get; set; }

    internal static Func<string?>? SelectedSource { get; set; }

    /// <summary>
    /// The name of $calc: the result of the last "calc"
    /// </summary>
    internal const string CalcName = "calc";

    /// <summary>
    /// $calc: the result of the last "calc" of this Beeline ("1642.5"; null: none yet). Kept in Beeline only, as $clip
    /// </summary>
    internal static string? Calc { get; set; }

    /// <summary>
    /// The name of $peek: the lines the last peek showed
    /// </summary>
    internal const string PeekName = "peek";

    /// <summary>
    /// $peek: the lines the last peek of this Beeline showed, as they were then (null: none yet). It may have more than
    /// one line
    /// </summary>
    internal static string? Peek { get; set; }

    /// <summary>
    /// The name of $out: the lines the last command wrote
    /// </summary>
    internal const string OutName = "out";

    /// <summary>
    /// $out: the lines of text the last command that wrote any wrote, as they were then (null: none yet): what it showed
    /// and what went wrong, without the colors and the wrapping of the window. "get $out" brings them to the prompt
    /// </summary>
    internal static string? Out { get; set; }

    /// <summary>
    /// True for a name set by Beeline that holds lines, as a register can: $clip, $peek, $out, $nav, $grab and $split (letter case
    /// alike).
    /// The others hold one value (a path, a line, a date)
    /// </summary>
    internal static bool HoldsLines(string name) => IsClip(name) || name.ToLowerInvariant() is PeekName or OutName or NavName or GrabName or SplitName or SelectedName;

    /// <summary>
    /// True for a name set by Beeline (letter case alike)
    /// </summary>
    /// <summary>
    /// The names set by Beeline that are paths ($file, $pwd ...): a command that takes a file takes them as that file
    /// </summary>
    internal static readonly string[] PathNames = ["file", "pwd", "prev", "cmd", Buffers.Main];

    internal static bool IsReserved(string name) => Reserved.Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The directory the shell is in, for $pwd (set by the shell that runs)
    /// </summary>
    internal static Func<string>? DirectorySource { get; set; }

    /// <summary>
    /// The file the last command worked on, for $file (null: none yet; set by the shell that runs)
    /// </summary>
    internal static Func<string?>? FileSource { get; set; }

    /// <summary>
    /// The line of $file the last command worked on, for $line (null: none; set by the shell that runs)
    /// </summary>
    internal static Func<int?>? LineSource { get; set; }

    /// <summary>
    /// The tag worked with, for $tag (null: none yet; set by the shell that runs)
    /// </summary>
    internal static Func<string?>? TagSource { get; set; }

    /// <summary>
    /// The directory the shell was in before the one it is in, for $prev (null: none yet; set by the shell that runs)
    /// </summary>
    internal static Func<string?>? PreviousSource { get; set; }

    /// <summary>
    /// The file of "again edit", for $cmd (null: none now; set by the shell that runs)
    /// </summary>
    internal static Func<string?>? CommandsSource { get; set; }

    /// <summary>
    /// The time now, for $date, $time and $now (another for tests): taken in UTC, written in local time
    /// </summary>
    internal static Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

    // The value of a name set by Beeline (null: none now: nothing copied, no file yet)
    private static string? ReservedValue(string name) => name.ToLowerInvariant() switch
    {
        ClipName => Clip,
        PeekName => Peek,
        OutName => Out,
        NavName => NavSource?.Invoke(),
        GrabName => GrabSource?.Invoke(),
        SplitName => SplitSource?.Invoke(),
        "pwd" => DirectorySource?.Invoke(),
        "file" => FileSource?.Invoke(),
        "line" => LineSource?.Invoke()?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        CursorName => CursorSource?.Invoke(),
        SelectionName => SelectionSource?.Invoke(),
        SelectedName => SelectedSource?.Invoke(),
        "tag" => TagSource?.Invoke(),
        "prev" => PreviousSource?.Invoke(),
        "cmd" => CommandsSource?.Invoke(),
        CalcName => Calc,
        // (the file of the buffer: the commands take it as a file, and Beeline shows it as "$buffer")
        Buffers.Main => Buffers.Of(Buffers.Main)?.Path,
        // (ISO 8601, the same in every language)
        "date" => IsoDateTime.Local(Clock(), "yyyy-MM-dd"),
        "time" => IsoDateTime.Local(Clock(), "HH:mm"),
        _ => IsoDateTime.Local(Clock(), "yyyy-MM-dd HH:mm:ss")
    };

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]*$")]
    private static partial Regex NamePattern();

    /// <summary>
    /// A line with each $name that has a value put in parentheses, for "calc": "$calc ^ 2" with $calc -3 is
    /// "($calc) ^ 2", so 9 and not -9, and a register "1 + 2" is one number in "$x * 2". "$$" and a $name without a
    /// value stay as typed
    /// </summary>
    internal static string Parenthesized(string line) => DollarsOrName().Replace(line, match =>
        match.Groups[1].Success && Get(match.Groups[1].Value) is not null ? "(" + match.Value + ")" : match.Value);

    // ("$x[2]": with the index, so "($x[2])")
    [GeneratedRegex(@"\$\$|\$([A-Za-z][A-Za-z0-9_]*)(\[\d+(?:-\d+)?\])?")]
    private static partial Regex DollarsOrName();

    // The index after a $name: "[5]" (line 5 of the value) or "[2-4]" (lines 2 to 4), from where the name ends
    [GeneratedRegex(@"\G\[(\d{1,9})(?:-(\d{1,9}))?\]")]
    private static partial Regex LineIndex();

    // What starts as an index but is not one: "[1" (no "]"), "[2-]", "[2-4x]"; a "[" without a number after it is text
    [GeneratedRegex(@"\G\[(\d[\d-]*)(\])?")]
    private static partial Regex StartOfIndex();

    /// <summary>
    /// A $name of a command line, as Expand finds it, with the lines of any index after it: "$notes" (all of it),
    /// "$notes[5]" (line 5, First and Last 5), "$notes[2-4]" (lines 2 to 4). Index is the index as typed ("5", "2-4").
    /// Unclosed: an index without its "]" ("$notes[1"), which puts in nothing
    /// </summary>
    internal readonly record struct Reference(string Name, int? First, int? Last, string Index, bool Unclosed = false);

    /// <summary>
    /// The value a $name puts in: of the register, or of the name set by Beeline, and with an index only those lines
    /// of it (numbered from 1). Null when there is none, or the index is not lines of it
    /// </summary>
    internal static string? ValueOf(Reference reference)
    {
        if (reference.Unclosed || Get(reference.Name) is not { } value) return null;
        if (reference.First is not { } first || reference.Last is not { } last) return value;
        // (numbered as the lines of a file are: peek and change number them so)
        var lines = ShellSession.LinesOfText(TextOf(reference.Name) ?? value);
        return first >= 1 && last >= first && last <= lines.Count ? string.Join('\n', lines.GetRange(first - 1, last - first + 1)) : null;
    }

    /// <summary>
    /// The text the lines of an index are taken from: the value, or for $buffer the text of the buffer ($buffer alone
    /// is the buffer, as a file)
    /// </summary>
    internal static string? TextOf(string name)
    {
        if (!name.Equals(Buffers.Main, StringComparison.OrdinalIgnoreCase)) return Get(name);
        if (Buffers.Of(Buffers.Main) is not { } buffer) return null;
        try
        {
            return TextFile.Load(buffer.Path).Text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// The names set by Beeline that a line of the file has as the name of a register (a register "calc" kept before
    /// $calc came): told by "reg", as such a line is not a register any more
    /// </summary>
    internal static IEnumerable<string> ReservedInFile => Kept.Select(line => line.Split('\t', 2)[0].Trim())
        .Where(name => name.Length > 0 && IsReserved(name)).Select(name => name.ToLowerInvariant()).Distinct();

    /// <summary>
    /// True for a name a register can have ("docs", "draft_2"; not "2", "my docs")
    /// </summary>
    internal static bool IsName(string name) => NamePattern().IsMatch(name);

    /// <summary>
    /// The lines of the file that are not registers (no name, no tab, or not a name a register can have): told by
    /// "reg", and kept in the file when it is written, so a line mistyped by hand can be put right
    /// </summary>
    internal static int Skipped => Kept.Count;

    private static readonly List<string> Kept = [];

    // The text of the file as it was read or written last ("": no file), to tell when it was changed by hand. Null: it
    // could not be read, so it is not written over until it has been read
    private static string? _text;

    /// <summary>
    /// Read the registers from their file (none: no registers)
    /// </summary>
    internal static void Load()
    {
        if (Read() is { } text)
        {
            Take(text);
            return;
        }

        Values.Clear();
        Kept.Clear();
        _text = null;
    }

    /// <summary>
    /// Read the registers again when their file has been changed since (edited by hand, or by another Beeline): before
    /// each command of the shell. The text of the file is compared (a time of a file can be too coarse: 2 seconds on
    /// FAT drives). A file that cannot be read now (another program saving it) leaves them as they are. Every change
    /// made in the shell is written at once, so none is lost
    /// </summary>
    /// <returns>True if they were read again</returns>
    internal static bool Refresh()
    {
        if (Read() is not { } text || text == _text) return false;
        Take(text);
        return true;
    }

    // The text of the file ("": it is not there), or null when it cannot be read
    private static string? Read()
    {
        try
        {
            return File.Exists(FilePath) ? File.ReadAllText(FilePath) : string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // The registers of a text of the file (the lines that are not registers kept as they are)
    private static void Take(string text)
    {
        Values.Clear();
        Kept.Clear();
        _text = text;
        // (the register a line starting with a tab goes on: a register of several lines)
        string? current = null;
        foreach (var line in TextBuffer.Normalize(text).Split('\n'))
        {
            if (current is not null && line.StartsWith('\t'))
            {
                Values[current] += "\n" + line[1..];
                continue;
            }

            current = null;
            if (line.Trim().Length == 0) continue;
            var tab = line.IndexOf('\t');
            // (a line "clip", "pwd" ... is kept as it is: those are set by Beeline)
            if (tab <= 0 || !IsName(line[..tab]) || IsReserved(line[..tab]))
            {
                Kept.Add(line);
                continue;
            }

            current = line[..tab].ToLowerInvariant();
            Values[current] = line[(tab + 1)..];
        }
    }

    /// <summary>
    /// Write the registers to their file (as a whole, safely)
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Save()
    {
        try
        {
            // A file that could not be read is not written over: its registers would be lost
            if (_text is null)
            {
                // Read now: its registers, with the changes made since on top of them (none is lost)
                if (Read() is not { } now) return Lang.F("{0} could not be read: the registers are not written", FileName);
                var changed = new Dictionary<string, string>(Values);
                Take(now);
                foreach (var (name, value) in changed) Values[name] = value;
            }

            // The lines that are not registers first, as they were (after a register, one starting with a tab would
            // be read as one of its lines), then the registers (one of several lines: its next lines start with a tab)
            var text = string.Concat(Kept.Select(line => line + "\n")) +
                       string.Concat(Values.Select(pair => pair.Key + "\t" + pair.Value.Replace("\n", "\n\t") + "\n"));
            FileIo.WriteAllBytesSafe(FilePath, new UTF8Encoding(false).GetBytes(text));
            // (written here: not read again for it)
            _text = text;
            return DialogText.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// The value of a register, or of a name set by Beeline ("clip", "pwd" ...), or null
    /// </summary>
    internal static string? Get(string name) =>
        IsReserved(name) ? ReservedValue(name) : Values.GetValueOrDefault(name.ToLowerInvariant());

    /// <summary>
    /// Give a register a value: a text, or lines (kept in the file as lines that start with a tab after the first)
    /// </summary>
    internal static void Set(string name, string value) =>
        Values[name.ToLowerInvariant()] = TextBuffer.Normalize(value);

    /// <summary>
    /// Add a text to the end of a register, as lines after those it has (a register that is not there: made)
    /// </summary>
    internal static void Add(string name, string value) =>
        Set(name, Values.TryGetValue(name.ToLowerInvariant(), out var before) && before.Length > 0
            ? before + "\n" + value
            : value);

    /// <summary>
    /// Take a register away (false: there is none of that name)
    /// </summary>
    internal static bool Remove(string name) => Values.Remove(name.ToLowerInvariant());

    /// <summary>
    /// Take all the registers away
    /// </summary>
    internal static void Clear() => Values.Clear();

    /// <summary>
    /// A command line with $name put in for the value of each register of that name ("$$" for a "$"; a $name that is
    /// not a register is left as typed, so "$5" stays). In the first words (paths), a value with a blank in it, in a
    /// word that is not in quotes, puts the word in quotes, so it is still one word ("copy plot.md $docs"); after them
    /// the text is the value as it is (the text of "insert": no quotes in it)
    /// </summary>
    /// <param name="line">The command line</param>
    /// <param name="words">The words (the command first) in which a value with blanks is quoted; after them, as it is</param>
    internal static string Expand(string line, int words)
    {
        if (!line.Contains('$')) return line;
        var result = new StringBuilder();
        var i = 0;
        var count = 0;
        while (i < line.Length)
        {
            // The blank between words, as it is
            var start = i;
            while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
            result.Append(line, start, i - start);
            if (i >= line.Length) break;
            if (count >= words)
            {
                // The rest: the values as they are
                result.Append(Replace(line[i..]));
                break;
            }

            // A word (with its parts in quotes)
            start = i;
            var quoted = false;
            while (i < line.Length && (quoted || !char.IsWhiteSpace(line[i])))
            {
                if (line[i] == '"') quoted = !quoted;
                i++;
            }

            var word = line[start..i];
            var replaced = Replace(word);
            var hasQuote = word.Contains('"');
            // (a value with a blank or a quote in it is one word in quotes, a quote in it doubled: a path on Linux and
            // macOS can have one)
            result.Append(!hasQuote && replaced != word && ShellSession.NeedsQuotes(replaced)
                ? ShellSession.Quoted(replaced)
                : replaced);
            count++;
        }

        return result.ToString();
    }

    /// <summary>
    /// The $names of a command line, as Expand finds them (not "$$name"), in their order: registers, names set by
    /// Beeline, and names that are neither
    /// </summary>
    internal static List<string> NamesIn(string line) => [.. ReferencesIn(line).Select(reference => reference.Name)];

    /// <summary>
    /// The $names of a command line, as Expand finds them (not "$$name"), in their order, with any index after them
    /// ("$notes[5]", "$notes[2-4]")
    /// </summary>
    internal static List<Reference> ReferencesIn(string line)
    {
        var references = new List<Reference>();
        for (var i = 0; i + 1 < line.Length; i++)
        {
            if (line[i] != '$') continue;
            if (line[i + 1] == '$')
            {
                i++;
                continue;
            }

            if (!char.IsAsciiLetter(line[i + 1])) continue;
            var end = i + 1;
            while (end < line.Length && (char.IsAsciiLetterOrDigit(line[end]) || line[end] == '_')) end++;
            var reference = ReferenceAt(line, i + 1, end);
            references.Add(reference.Reference);
            i = reference.End - 1;
        }

        return references;
    }

    // The $name from start to end (after the "$"), with an index right after it: the reference, and where it ends
    private static (Reference Reference, int End) ReferenceAt(string text, int start, int end)
    {
        var name = text[start..end];
        var index = LineIndex().Match(text, end);
        if (!index.Success)
        {
            // ("$notes[1": the "]" missing, so nothing is put in, and the command is refused; "$notes[2-]": with the
            // "]", lines that are not lines, refused as "[0]" is; "$notes[a]" and "$notes [1]" are text)
            var begun = StartOfIndex().Match(text, end);
            if (!begun.Success) return (new(name, null, null, string.Empty), end);
            var typed = begun.Groups[1].Value;
            return (begun.Groups[2].Success ? new(name, 0, 0, typed) : new(name, null, null, typed, true),
                end + begun.Length);
        }

        var first = int.Parse(index.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var last = index.Groups[2].Success
            ? int.Parse(index.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)
            : first;
        return (new(name, first, last, index.Value[1..^1]), end + index.Length);
    }

    /// <summary>
    /// True if a command line has $name in it (as Expand finds it: not "$$name", and not "$names")
    /// </summary>
    internal static bool Mentions(string line, string name) =>
        NamesIn(line).Any(found => found.Equals(name, StringComparison.OrdinalIgnoreCase));

    // $name for the value of the register (a name not of a register: as typed), and $$ for $
    private static string Replace(string text)
    {
        var result = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '$' || i + 1 >= text.Length)
            {
                result.Append(text[i]);
                continue;
            }

            if (text[i + 1] == '$')
            {
                result.Append('$');
                i++;
                continue;
            }

            var end = i + 1;
            if (!char.IsAsciiLetter(text[end]))
            {
                result.Append('$');
                continue;
            }

            while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_')) end++;
            // ("$notes[5]": line 5 of the value, "$notes[2-4]" lines 2 to 4; an index that is not lines of it is
            // refused before, see ShellSession.ExpansionProblem: here it stays as typed)
            var (reference, referenceEnd) = ReferenceAt(text, i + 1, end);
            if (ValueOf(reference) is { } value)
            {
                result.Append(value);
                i = referenceEnd - 1;
            }
            else
            {
                result.Append('$');
            }
        }

        return result.ToString();
    }
}
