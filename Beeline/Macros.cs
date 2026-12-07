using System.Globalization;
using System.Text;

namespace Beeline;

/// <summary>
/// The macros: a command kept for each of the keys 1 to 64 ("macro 3 = peek notes.md +40"), run by typing the number
/// alone at the prompt ("3"). The command is kept as typed, so a $name in it is put in each time it runs.
///
/// The macros are kept in the file "macros.txt" in the data directory, one on each line: the number, a tab character,
/// and the command (so they can be edited by hand; blanks after the number are taken as the tab). Other lines are not
/// used, but kept in the file as they are when it is written again; a second line of a key too, until that key is set
/// or taken off.
///
/// This class does not touch the console: the macros are listed and run by the shell (macro).
/// </summary>
internal static class Macros
{
    internal const string FileName = "macros.txt";

    /// <summary>
    /// The keys: 1 to Count
    /// </summary>
    internal const int Count = 64;

    private static readonly string?[] Kept = new string?[Count];

    // The lines of the file that are no macro, kept as they are (a line edited by hand is never lost)
    private static readonly List<string> Other = [];

    /// <summary>
    /// The file with the macros. It can be set to another file than the one in the data directory (for testing)
    /// </summary>
    internal static string? FilePathOverride { get; set; }

    internal static string FilePath =>
        FilePathOverride ?? Path.Combine(FileIo.GetDataDirectoryName(), FileName);

    /// <summary>
    /// The file was there, but could not be read: what is kept in it is not known
    /// </summary>
    internal static bool IsUnreadable { get; private set; }

    /// <summary>
    /// A key of a macro: a number from 1 to 64, typed as digits without a 0 first ("7", "12"; not "07")
    /// </summary>
    internal static bool IsKey(string text, out int key)
    {
        key = text is [>= '1' and <= '9', ..] && text.All(char.IsAsciiDigit) &&
              int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number <= Count
            ? number
            : 0;
        return key > 0;
    }

    // The key a line of the file starts with, and the command after it: "12<tab>peek notes.md" (blanks after the number
    // are taken as the tab). Null for a line that is no macro
    private static (int Key, string Command)? MacroOf(string line)
    {
        var digits = line.TakeWhile(char.IsAsciiDigit).Count();
        if (digits == 0 || digits >= line.Length || !char.IsWhiteSpace(line[digits]) || !IsKey(line[..digits], out var key)) return null;
        var command = line[digits..].Trim();
        return command.Length > 0 ? (key, command) : null;
    }

    /// <summary>
    /// Read the macros from the file
    /// </summary>
    internal static void Load()
    {
        IsUnreadable = false;
        if (FileIo.ReadList(FilePath, out _) is { } text) Parse(text);
        else
        {
            Clear();
            IsUnreadable = true;
        }
    }

    internal static void Parse(string text)
    {
        Clear();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            // ("3<tab>peek notes.md", also "3  peek notes.md" from an editor that turns a tab into blanks)
            if (MacroOf(line) is { } macro && Kept[macro.Key - 1] is null) Kept[macro.Key - 1] = macro.Command;
            else if (line.Trim().Length > 0) Other.Add(line);
        }
    }

    internal static string Serialize()
    {
        var text = new StringBuilder();
        for (var key = 1; key <= Count; key++)
        {
            if (Kept[key - 1] is { } command) text.Append(key.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(command).Append('\n');
        }

        foreach (var line in Other) text.Append(line).Append('\n');
        return text.ToString();
    }

    /// <summary>
    /// Write the macros to the file
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string Save() => IsUnreadable ? DialogText.ListNotRead : FileIo.SaveList(FilePath, Serialize());

    /// <summary>
    /// The command of a key (1 to 64), or null when it has none
    /// </summary>
    internal static string? Get(int key) => key is >= 1 and <= Count ? Kept[key - 1] : null;

    /// <summary>
    /// Keep a command for a key (1 to 64), in the place of the one it had; null takes it off
    /// </summary>
    internal static void Set(int key, string? command)
    {
        if (key is < 1 or > Count) return;
        Kept[key - 1] = command is { Length: > 0 } ? command : null;
        // (a second line of the key, edited by hand, goes too: else it would come back as the key when read again)
        Other.RemoveAll(line => MacroOf(line)?.Key == key);
    }

    /// <summary>
    /// The keys with a command, in order
    /// </summary>
    internal static IReadOnlyList<(int Key, string Command)> All() =>
        [.. Enumerable.Range(1, Count).Where(key => Kept[key - 1] is not null).Select(key => (key, Kept[key - 1]!))];

    /// <summary>
    /// Take the commands off all keys (in memory)
    /// </summary>
    internal static void Clear()
    {
        Array.Clear(Kept);
        Other.Clear();
    }
}
