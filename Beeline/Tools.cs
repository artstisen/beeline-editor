namespace Beeline;

internal static class Tools
{
    /// <summary>
    /// A text cut to a length, for the terminal: control characters (as an escape code in a file name) are blank
    /// spaces, so they are never sent to the terminal
    /// </summary>
    /// <param name="s">The text</param>
    /// <param name="length">The number of terminal cells it may take (a wide character takes two)</param>
    /// <param name="dots">True to end a text that was cut with "..."</param>
    internal static string TruncateString(string s, int length, bool dots)
    {
        if (string.IsNullOrEmpty(s) || length <= 0) return string.Empty;
        s = TextMetrics.ControlsAsBlanks(s);
        if (TextMetrics.WidthOf(s) <= length) return s;
        return dots && length > 3 ? TextMetrics.StartPart(s, length - 3) + "..." : TextMetrics.StartPart(s, length);
    }

    internal static string TrimToLower(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        input = input.Trim();
        input = input.ToLowerInvariant();
        return input;
    }

    /// <summary>
    /// A setting of true or false that is turned off: "false" (in any letter case, with blanks around it)
    /// </summary>
    internal static bool IsOff(string? value) => TrimToLower(value ?? string.Empty) == DialogText.BFalse;

    /// <summary>
    /// A setting that takes one of some names: the name given (trimmed, in lower case), or else the default
    /// </summary>
    internal static string OneOf(string? value, IEnumerable<string> names, string fallback) =>
        TrimToLower(value ?? string.Empty) is var name && names.Contains(name) ? name : fallback;

    // The characters a name of a file cannot contain on Windows. Not used on any platform, so files can be copied
    // between Windows, macOS and Linux
    private const string ReservedFileNameCharacters = "\\/:*?\"<>|";

    // The names Windows keeps for devices, also with an extension ("con.txt")
    private static readonly string[] ReservedFileNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    ];

    /// <summary>
    /// What is wrong with a new name of a file or directory, or null if it can be used. The rules are the same on
    /// all platforms (those of Windows), so the names work everywhere
    /// </summary>
    internal static string? FileNameProblem(string name)
    {
        if (name.Length == 0 || name is "." or "..") return DialogText.InvalidFileName;
        foreach (var c in name)
        {
            if (char.IsControl(c)) return DialogText.NameControlCharacters;
            if (ReservedFileNameCharacters.Contains(c)) return DialogText.NameCharacter(c);
        }

        if (name.EndsWith('.') || name.EndsWith(' ')) return DialogText.NameEnd;
        if (name.Length > 255) return DialogText.NameTooLong;
        var stem = name.Split('.')[0].TrimEnd();
        if (ReservedFileNames.Contains(stem, StringComparer.OrdinalIgnoreCase))
        {
            return DialogText.NameReserved(stem.ToUpperInvariant());
        }

        return null;
    }

    internal static int WordCount(string text)
    {
        int wordCount = 0, index = 0;

        // skip whitespace until first word
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;

        while (index < text.Length)
        {
            // check if current char is part of a word
            while (index < text.Length && !char.IsWhiteSpace(text[index]))
                index++;

            wordCount++;

            // skip whitespace until next word
            while (index < text.Length && char.IsWhiteSpace(text[index]))
                index++;
        }

        return wordCount;
    }

    internal static int CharacterCount(string text)
    {
        int charCount = 0, index = 0;

        // skip whitespace until first word
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;

        while (index < text.Length)
        {
            //check if current char is part of a word
            while (index < text.Length && !char.IsWhiteSpace(text[index]))
            {
                index++;
                charCount++;
            }

            // skip whitespace until next word
            while (index < text.Length && char.IsWhiteSpace(text[index]))
                index++;
        }

        return charCount;
    }

    /// <summary>
    /// Break a text into lines no wider than a width, between words. A word wider than the width (a long path in a
    /// narrow window) is broken where it must be, never cut off: nothing of the text is lost
    /// </summary>
    internal static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var joined = line.Length == 0 ? word : line + " " + word;
            if (TextMetrics.WidthOf(joined) <= width)
            {
                line = joined;
                continue;
            }

            if (line.Length > 0) lines.Add(line);
            line = word;
            while (TextMetrics.WidthOf(line) > width && TextMetrics.StartPart(line, width) is { Length: > 0 } part)
            {
                lines.Add(part);
                line = line[part.Length..];
            }
        }

        if (line.Length > 0 || lines.Count == 0) lines.Add(line);
        return lines;
    }
}
