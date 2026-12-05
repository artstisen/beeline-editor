using System.Globalization;
using System.Text;

namespace Beeline;

/// <summary>
/// The macros: a command kept for each of the keys 1 to 9 ("macro 3 = peek notes.md +40"), run by typing the number
/// alone at the prompt ("3"). The command is kept as typed, so a $name in it is put in each time it runs.
///
/// The macros are kept in the file "macros.txt" in the data directory, one on each line: the number, a tab character,
/// and the command (so they can be edited by hand). Lines that are not that are skipped.
///
/// This class does not touch the console: the macros are listed and run by the shell (macro).
/// </summary>
internal static class Macros
{
    internal const string FileName = "macros.txt";

    /// <summary>
    /// The keys: 1 to Count
    /// </summary>
    internal const int Count = 9;

    private static readonly string?[] Commands = new string?[Count];

    /// <summary>
    /// The file with the macros. It can be set to another file than the one in the data directory (for testing)
    /// </summary>
    internal static string? FilePathOverride { get; set; }

    internal static string FilePath =>
        FilePathOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), FileName);

    // The file was there, but could not be read
    private static bool _unreadable;

    /// <summary>
    /// The file was there, but could not be read: what is kept in it is not known
    /// </summary>
    internal static bool IsUnreadable => _unreadable;

    /// <summary>
    /// A key of a macro: a number from 1 to 9, typed as one digit
    /// </summary>
    internal static bool IsKey(string text, out int key)
    {
        key = text.Length == 1 && text[0] is >= '1' and <= '9' ? text[0] - '0' : 0;
        return key > 0;
    }

    /// <summary>
    /// Read the macros from the file
    /// </summary>
    internal static void Load()
    {
        _unreadable = false;
        if (FileIo.ReadList(FilePath, out _) is { } text) Parse(text);
        else
        {
            Clear();
            _unreadable = true;
        }
    }

    internal static void Parse(string text)
    {
        Clear();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var tab = line.IndexOf('\t');
            if (tab < 0 || !IsKey(line[..tab].Trim(), out var key)) continue;
            var command = line[(tab + 1)..].Trim();
            if (command.Length > 0) Commands[key - 1] = command;
        }
    }

    internal static string Serialize()
    {
        var text = new StringBuilder();
        for (var key = 1; key <= Count; key++)
        {
            if (Commands[key - 1] is { } command) text.Append(key.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(command).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Write the macros to the file
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string Save() => _unreadable ? DialogText.ListNotRead : FileIo.SaveList(FilePath, Serialize());

    /// <summary>
    /// The command of a key (1 to 9), or null when it has none
    /// </summary>
    internal static string? Get(int key) => key is >= 1 and <= Count ? Commands[key - 1] : null;

    /// <summary>
    /// Keep a command for a key (1 to 9), in the place of the one it had; null takes it off
    /// </summary>
    internal static void Set(int key, string? command)
    {
        if (key is >= 1 and <= Count) Commands[key - 1] = command is { Length: > 0 } ? command : null;
    }

    /// <summary>
    /// The keys with a command, in order
    /// </summary>
    internal static IReadOnlyList<(int Key, string Command)> All() =>
        [.. Enumerable.Range(1, Count).Where(key => Commands[key - 1] is not null).Select(key => (key, Commands[key - 1]!))];

    /// <summary>
    /// Take the commands off all keys (in memory)
    /// </summary>
    internal static void Clear() => Array.Clear(Commands);
}
