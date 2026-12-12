namespace Beeline;

/// <summary>
/// The presets of the settings ("preset"). The built-in ones are looks: they have the settings of Look alone, so what a
/// user has chosen otherwise stays. A preset saved has all the settings but those of NotSaved, in a file in the folder
/// "presets" of the data directory ("mine.ini", in the format of settings.ini). "$back.ini" there has the settings the
/// last load changed, as they were before it (a name of a preset has no "$")
/// </summary>
internal static class Presets
{
    private const string FolderName = "presets";
    private const string Extension = ".ini";

    // The name of the file of "preset back"
    private const string BackName = "$back";

    /// <summary>
    /// The words after "preset" that are not names
    /// </summary>
    internal static readonly string[] Words = ["save", "delete", "show", "back"];

    /// <summary>
    /// After the name of a preset: its look alone
    /// </summary>
    internal const string LookWord = "look";

    /// <summary>
    /// The settings of a look: what a built-in preset changes, and "preset mine look"
    /// </summary>
    internal static readonly string[] Look =
    [
        "font", "fontsize", "frame", "framestyle", "frametitle", "colorscheme", "cursornormal", "cursorinsert", "cursorbar", "texture", "texturecolor",
        "texturestrength", "texturefade", "texturedither", "texturerows"
    ];

    /// <summary>
    /// The settings no preset has: where Beeline was left, not how it is set
    /// </summary>
    internal static readonly string[] NotSaved = ["lastdir", "lastfile", "lastline"];

    /// <summary>
    /// A preset: the name, and for one saved the path of the file and the time it was saved (null: a built-in one)
    /// </summary>
    internal sealed record Preset(string Name, string? Path, DateTime? Saved);

    private static (string Name, (string Name, string Value)[] Settings)[] BuiltIn => field ??=
    [
        // (the look Beeline starts with)
        ("classic", LookOf(Shell.DefaultFont, Shell.DefaultFontSize, Shell.DefaultFrame, Shell.DefaultFrameStyle,
            ColorSchemes.Default, CursorColors.DefaultInsert, WindowTexture.DefaultOn, WindowTexture.DefaultColor, WindowTexture.DefaultStrength,
            WindowTexture.DefaultFade, WindowTexture.DefaultDither)),
        ("lush", LookOf(1, 20, Shell.DrawnFrame, "box", "ayu", "green", texture: true, "ocean", 8, 100, false)),
        ("dusk", LookOf(2, Shell.DefaultFontSize, Shell.DrawnFrame, "line", "tokyonight", "yellow", texture: true, "sunset", 8, 80, false))
    ];

    private static (string Name, string Value)[] LookOf(int font, int fontSize, string frame, string frameStyle,
        string scheme, string cursorInsert, bool texture, string color, int strength, int fade, bool dither) =>
    [
        ("font", Text(font)), ("fontsize", Text(fontSize)), ("frame", frame), ("framestyle", frameStyle), ("frametitle", DialogText.BTrue), ("colorscheme", scheme),
        ("cursornormal", CursorColors.DefaultNormal), ("cursorinsert", cursorInsert), ("cursorbar", CursorColors.DefaultBar), ("texture", texture ? DialogText.BTrue : DialogText.BFalse),
        ("texturecolor", color), ("texturestrength", Text(strength)), ("texturefade", Text(fade)),
        ("texturedither", dither ? DialogText.BTrue : DialogText.BFalse), ("texturerows", WindowTexture.DefaultRows)
    ];

    private static string Text(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The folder of the presets saved ("presets" in the data directory)
    /// </summary>
    internal static string Folder => Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), FolderName);

    private static string BackPath => Path.Combine(Folder, BackName + Extension);

    /// <summary>
    /// A name a preset saved can have: a letter first, then letters, digits, "-" and "_" (a number is a row of
    /// "preset"), and not a word of the command, a built-in preset, or a name Windows keeps for devices
    /// </summary>
    internal static bool IsName(string name) => TextLines.IsName(name, false) && !IsReserved(name) &&
                                                Tools.FileNameProblem(name) is null;

    /// <summary>
    /// A name of Beeline's own: a built-in preset, or a word of the command
    /// </summary>
    internal static bool IsReserved(string name)
    {
        var key = KeyOf(name);
        return key == LookWord || Words.Contains(key) || BuiltIn.Any(preset => preset.Name == key);
    }

    /// <summary>
    /// A name as it is kept and compared: in lower case
    /// </summary>
    internal static string KeyOf(string name) => name.ToLowerInvariant();

    /// <summary>
    /// The presets: the built-in ones, then those saved, by name. A file put there by hand is one too, when its name can
    /// be that of a preset
    /// </summary>
    internal static IReadOnlyList<Preset> All()
    {
        List<Preset> presets = [.. BuiltIn.Select(preset => new Preset(preset.Name, null, null))];
        try
        {
            if (Directory.Exists(Folder))
            {
                // (names that differ only in case, on Linux, are one preset: the first)
                presets.AddRange(Directory.EnumerateFiles(Folder)
                    .Where(file => Path.GetExtension(file).Equals(Extension, StringComparison.OrdinalIgnoreCase) &&
                                   IsName(Path.GetFileNameWithoutExtension(file)))
                    .Order(StringComparer.Ordinal)
                    .Select(file => new Preset(KeyOf(Path.GetFileNameWithoutExtension(file)), file, File.GetLastWriteTimeUtc(file)))
                    .DistinctBy(preset => preset.Name)
                    .OrderBy(preset => preset.Name, StringComparer.Ordinal));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // English: the log
            EventLog.Add(DialogText.LogFile + "Presets not read: " + e.Message);
        }

        return presets;
    }

    /// <summary>
    /// The settings of a preset, without those no preset has; null (and why) when its file cannot be read
    /// </summary>
    internal static Dictionary<string, string>? Read(Preset preset, out string error)
    {
        error = string.Empty;
        return preset.Path is null
            ? BuiltIn.First(builtIn => builtIn.Name == preset.Name).Settings.ToDictionary(setting => setting.Name, setting => setting.Value)
            : ReadFile(preset.Path, out error);
    }

    /// <summary>
    /// The settings "preset back" goes back to (empty: none)
    /// </summary>
    internal static Dictionary<string, string>? ReadBack(out string error) => ReadFile(BackPath, out error);

    private static Dictionary<string, string>? ReadFile(string path, out string error)
    {
        if (FileIo.ReadList(path, out error) is not { } text) return null;
        var settings = FileIo.ParseSettings(text);
        foreach (var name in NotSaved) settings.Remove(name);
        return settings;
    }

    /// <summary>
    /// Save the settings as they are as a preset. One of that name is replaced
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Save(string name, out int count)
    {
        var settings = FileIo.ParseSettings(FileIo.SettingsText()).Where(setting => !NotSaved.Contains(setting.Key)).ToList();
        count = settings.Count;
        return Write(PathOf(name), settings);
    }

    // The file of a preset: the one that is there, or the one it would be saved in
    private static string PathOf(string name) =>
        All().FirstOrDefault(preset => preset.Name == KeyOf(name))?.Path ?? Path.Combine(Folder, KeyOf(name) + Extension);

    /// <summary>
    /// True when a preset of that name is there (also in a folder that cannot be listed)
    /// </summary>
    internal static bool IsThere(string name) => FileOperations.IsFileThere(PathOf(name));

    /// <summary>
    /// Keep the settings a load changes, as they were before it
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string SaveBack(IEnumerable<KeyValuePair<string, string>> settings) => Write(BackPath, settings);

    private static string Write(string path, IEnumerable<KeyValuePair<string, string>> settings) =>
        FileIo.SaveList(path, "[SETTINGS]\n" + string.Concat(settings.Select(setting => setting.Key + "=" + setting.Value + "\n")));

    /// <summary>
    /// Delete a preset saved
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Delete(string path)
    {
        try
        {
            FileIo.DeleteFile(path);
            return DialogText.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// The settings among those changed that can cost the user something: files deleted for good, commands and changes
    /// kept no longer, the rows to scroll back to, a paste bin file written over
    /// </summary>
    internal static IReadOnlyList<string> CanLose(IReadOnlyDictionary<string, string> now, IReadOnlyDictionary<string, string> wanted)
    {
        // (a value that is not a number is no setting: it is not taken)
        bool Less(string name) => ShellSession.IsNumber(wanted[name].Trim(), out var to) && now.TryGetValue(name, out var before) &&
                                  ShellSession.IsNumber(before.Trim(), out var from) && to < from;
        var pasteBin = wanted.TryGetValue("pastebin", out var bin) ? bin : now.GetValueOrDefault("pastebin", string.Empty);
        return
        [
            .. wanted.Keys.Where(name => name switch
            {
                "deletetotrash" => Tools.TrimToLower(wanted[name]) == DialogText.BFalse,
                "commandhistory" or "undosteps" or "scrollback" => Less(name),
                // (a file that is there: written over when the paste bin is turned on later)
                "pastebinfile" when File.Exists(SystemClipboard.FullPath(wanted[name])) => true,
                "pastebin" or "pastebinappend" or "pastebinfile" => Tools.TrimToLower(pasteBin) == DialogText.BTrue,
                _ => false
            })
        ];
    }
}
