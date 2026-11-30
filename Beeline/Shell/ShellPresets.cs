namespace Beeline;

/// <summary>
/// "preset": the presets of the settings listed, loaded, saved, shown and deleted, and the settings as they were before
/// the last load (see Presets)
/// </summary>
internal sealed partial class ShellSession
{
    // "preset": the list, numbered; "preset lush", "preset 2": loaded; "preset mine look": its look alone; "preset save
    // mine", "preset delete mine", "preset show mine", "preset back". A number is a row of "preset", whatever the last
    // list is, and "preset" leaves the last list as it was
    private void Preset(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            ListPresets();
            return;
        }

        var word = words[0].ToLowerInvariant();
        switch (word)
        {
            case "save" when words.Count == 2:
                SavePreset(words[1]);
                return;
            case "delete" when words.Count == 2:
                DeletePreset(words[1]);
                return;
            case "back" when words.Count == 1:
                PresetBack();
                return;
            case "show" when words.Count == 2 || (words.Count == 3 && IsLookWord(words[2])):
                ShowPreset(words[1], words.Count == 3);
                return;
        }

        if (Presets.Words.Contains(word) || words.Count > 2 || (words.Count == 2 && !IsLookWord(words[1])))
        {
            Error(Lang.T("preset lists them: preset lush, preset mine look, preset save mine, preset back"));
            return;
        }

        if (PresetOf(words[0], words.Count == 2) is { } found) LoadSettings(found.Preset.Name, found.Settings);
    }

    private static bool IsLookWord(string word) => word.Equals(Presets.LookWord, StringComparison.OrdinalIgnoreCase);

    // The presets, numbered for "preset 2": the built-in ones with what they look like, then those saved
    private void ListPresets()
    {
        var presets = Presets.All();
        _otherList = "preset";
        var width = DigitsOf(presets.Count);
        var nameWidth = presets.Max(preset => preset.Name.Length);
        for (var i = 0; i < presets.Count; i++)
        {
            var preset = presets[i];
            var about = preset.Name switch
            {
                _ when preset.Saved is { } saved => Lang.F("saved {0}", IsoDateTime.Local(saved, HistoryTime)),
                "classic" => Lang.T("built in: the look Beeline starts with"),
                "lush" => Lang.T("built in: colors of ayu, a box as frame, larger text"),
                "dusk" => Lang.T("built in: colors of Tokyo Night, a line on top, Cascadia Mono"),
                _ => string.Empty
            };
            Row(i + 1, width, preset.Name.PadRight(nameWidth) + "  " + about);
        }
    }

    // A preset by its name or its row, or null (and told)
    private Presets.Preset? FindPreset(string word)
    {
        var presets = Presets.All();
        if (word.All(char.IsAsciiDigit))
        {
            if (IsNumber(word, out var row) && row >= 1 && row <= presets.Count) return presets[row - 1];
        }
        else if (presets.FirstOrDefault(preset => preset.Name == Presets.KeyOf(word)) is { } found)
        {
            return found;
        }

        Error(Lang.F("No preset {0} (preset lists them)", word));
        return null;
    }

    // A preset and its settings (look: those of a look alone), or null (and told)
    private (Presets.Preset Preset, Dictionary<string, string> Settings)? PresetOf(string word, bool look)
    {
        if (FindPreset(word) is not { } preset) return null;
        if (Presets.Read(preset, out var problem) is not { } settings)
        {
            Error(Lang.F("{0} cannot be read: {1}", preset.Name, problem));
            return null;
        }

        // (an empty file, or one of something else)
        if (!settings.Keys.Any(FileIo.ParseSettings(FileIo.SettingsText()).ContainsKey))
        {
            Error(Lang.F("{0} has no settings: settings unchanged", preset.Name));
            return null;
        }

        if (look) settings = settings.Where(setting => IsLookSetting(setting.Key)).ToDictionary(StringComparer.OrdinalIgnoreCase);
        return (preset, settings);
    }

    private static bool IsLookSetting(string name) => Presets.Look.Contains(name, StringComparer.OrdinalIgnoreCase);

    // The settings a load would change: known ones with another value than now, by their names in the settings file. A
    // setting that is not in the preset (one saved by an earlier version) stays as it is
    private static Dictionary<string, string> ChangesTo(Dictionary<string, string> now, Dictionary<string, string> settings) =>
        now.Where(setting => settings.TryGetValue(setting.Key, out var value) && !IsSettingNow(setting.Key, setting.Value, value))
            .ToDictionary(setting => setting.Key.ToLowerInvariant(), setting => settings[setting.Key].Trim(), StringComparer.OrdinalIgnoreCase);

    // The settings as they are in use: not those of the settings file, which can have a value Beeline could not take, or
    // one changed by hand and not read yet. Null (and told) when the file is there and cannot be read
    private Dictionary<string, string>? SettingsNow()
    {
        if (FileIo.ReadSettingsFile(out var problem) is not null || problem == DialogText.FileNotFound)
        {
            return FileIo.ParseSettings(FileIo.SettingsText());
        }

        Error(Lang.F("{0}: {1}", problem, FileIo.SettingsFileName));
        return null;
    }

    // What a load changes: the settings it gives another value, with the value as Beeline writes it, and those left out,
    // as they cannot be used here. What is shown, asked about and loaded is this
    private static (Dictionary<string, string> Changes, List<string> Left) PlanOf(Dictionary<string, string> now,
        Dictionary<string, string> settings)
    {
        var changes = ChangesTo(now, settings);
        // (a path that is not there, as in a preset from another computer)
        List<string> left = [.. changes.Where(change => !IsPathThere(change.Key, change.Value)).Select(change => change.Key)];
        // (any language is taken: one without a file is kept, and told; but not an empty one)
        if (changes.TryGetValue("language", out var language) && language.Length == 0) left.Add("language");
        var tried = FileIo.TrySettings(now, changes.Where(change => change.Key != "language").ToDictionary());
        left.AddRange(changes.Where(change => change.Key != "language" && !left.Contains(change.Key) &&
                                              !IsSettingNow(change.Key, tried[change.Key], change.Value)).Select(change => change.Key));
        // (a paste bin is not turned on, or made to write over, for another file than the one the preset was saved with)
        if (left.Contains("pastebinfile") && Tools.TrimToLower(left.Contains("pastebin") ? now["pastebin"]
                : changes.GetValueOrDefault("pastebin", now["pastebin"])) == DialogText.BTrue)
        {
            left.AddRange([.. ((string[])["pastebin", "pastebinappend"]).Where(setting => changes.ContainsKey(setting) && !left.Contains(setting))]);
        }

        return (changes.Where(change => !left.Contains(change.Key)).ToDictionary(change => change.Key,
            change => change.Key == "language" ? Tools.TrimToLower(change.Value) : tried[change.Key], StringComparer.OrdinalIgnoreCase), left);
    }

    // "preset show mine": what loading it would change
    private void ShowPreset(string word, bool look)
    {
        if (PresetOf(word, look) is not { } found || SettingsNow() is not { } now) return;
        var (changes, left) = PlanOf(now, found.Settings);
        if (changes.Count == 0)
        {
            Line(left.Count == 0
                ? Lang.F("{0}: the settings are like this now", found.Preset.Name)
                : Lang.F("{0}: no settings changed", found.Preset.Name));
        }
        else
        {
            var width = changes.Keys.Max(name => name.Length) + 1;
            foreach (var (name, value) in changes)
            {
                TextLine("  " + name.PadRight(width) + "= " + ValueShown(now[name]) + " -> " + ValueShown(value));
            }
        }

        if (left.Count > 0) Line(Lang.F("Not taken, as they cannot be used here: {0}", string.Join(", ", left)));
    }

    // "preset save mine": the settings as they are, kept as a preset
    private void SavePreset(string name)
    {
        if (Presets.IsReserved(name))
        {
            Error(Lang.F("{0} is a name of Beeline: give the preset another name", name));
            return;
        }

        if (!Presets.IsName(name))
        {
            Error(Lang.F("Not a name for a preset: {0} (a letter first, then letters, digits, - and _)", name));
            return;
        }

        var key = Presets.KeyOf(name);
        if (Presets.IsThere(key) &&
            !ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Replace preset {0}?", key), string.Empty, true))
        {
            Line(Lang.F("Preset {0} unchanged", key));
            return;
        }

        if (Failed(Presets.Save(key, out var count))) return;
        EventLog.Add(DialogText.LogShell + ": preset save"); // English: the log
        Line(Lang.F("Preset {0} saved: {1} settings", key, count));
    }

    private void DeletePreset(string word)
    {
        if (FindPreset(word) is not { } preset) return;
        if (preset.Path is not { } path)
        {
            Error(Lang.F("{0} is built in, and cannot be deleted", preset.Name));
            return;
        }

        if (!ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Delete preset {0}?", preset.Name), string.Empty, true))
        {
            Line(Lang.F("Preset {0} unchanged", preset.Name));
            return;
        }

        if (Failed(Presets.Delete(path))) return;
        EventLog.Add(DialogText.LogShell + ": preset delete"); // English: the log
        Line(Lang.F("Preset {0} deleted", preset.Name));
    }

    // "preset back": the settings the last load changed, as they were before it. What it changes is kept the same way, so
    // "preset back" again goes forward. Settings changed with set since, which the load did not touch, stay
    private void PresetBack()
    {
        if (Presets.ReadBack(out var problem) is not { } settings)
        {
            Error(Lang.F("{0} cannot be read: {1}", "preset back", problem));
            return;
        }

        if (settings.Count == 0) Error(Lang.T("No preset loaded yet (preset lists them)"));
        else LoadSettings("preset back", settings);
    }

    // The settings given put on top of those now: asked first when one can cost the user something, the ones changed kept
    // for "preset back", and a value that is not one the setting can have left out, as set leaves it
    private void LoadSettings(string name, Dictionary<string, string> settings)
    {
        if (SettingsNow() is not { } now) return;
        var (changes, left) = PlanOf(now, settings);
        var canLose = Presets.CanLose(now, changes);
        if (canLose.Count > 0 && !ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Load {0}? It also changes:", name),
                string.Join(", ", WithPasteBinFile(canLose, changes, now).Select(setting =>
                    OnOneLine(setting + " = " + ValueShown(changes.GetValueOrDefault(setting, now[setting]))))), true))
        {
            Line(Lang.T("Settings unchanged"));
            return;
        }

        // (written first: when that fails, nothing is changed)
        if (Write(now, changes, settings.Keys.Where(setting => !left.Contains(setting, StringComparer.OrdinalIgnoreCase)), out var written) is { } problem)
        {
            Error(problem);
            return;
        }

        if (changes.Count > 0)
        {
            FileIo.ApplySettingChanges(now, changes);
            EventLog.Add(DialogText.LogShell + ": preset loaded"); // English: the log
        }

        Line(changes.Count switch
        {
            0 when written => Lang.F("{0}: no settings changed (the settings file was not like this: written)", name),
            0 => Lang.F("{0}: no settings changed", name),
            1 => Lang.F("{0}: 1 setting changed (preset back undoes it)", name),
            _ => Lang.F("{0}: {1} settings changed (preset back undoes it)", name, changes.Count)
        });
        if (changes.ContainsKey("language") && Lang.Missing is { } missing)
        {
            Error(Lang.F("The language file {0} was not found: English is used.", missing + ".txt"));
        }

        if (left.Count > 0) Error(Lang.F("Not taken, as they cannot be used here: {0}", string.Join(", ", left)));
    }

    // The settings of a load written in the settings file, where it has other values (as after a change by hand that was
    // not read) or lacks some, its other lines as they are, and those changed kept for "preset back" as they were. Null,
    // or what went wrong, with the settings file as it was
    private static string? Write(Dictionary<string, string> now, Dictionary<string, string> changes, IEnumerable<string> loaded, out bool written)
    {
        written = false;
        var inFile = FileIo.SettingsOnDisk();
        var wanted = new HashSet<string>(loaded, StringComparer.OrdinalIgnoreCase);
        List<(string Name, string Value)> values =
        [
            .. now.Where(setting => !inFile.TryGetValue(setting.Key, out var value) || changes.ContainsKey(setting.Key) ||
                                    (wanted.Contains(setting.Key) && !IsSettingNow(setting.Key, setting.Value, value)))
                .Select(setting => (setting.Key, changes.GetValueOrDefault(setting.Key, setting.Value)))
        ];
        if (values.Count == 0) return null;
        var backBefore = Presets.ReadBack(out _);
        var result = DialogText.Success;
        if (changes.Count > 0) result = Presets.SaveBack(now.Where(setting => changes.ContainsKey(setting.Key)));
        if (result != DialogText.Success) return result;
        result = FileIo.WriteSettingValues(values);
        written = result == DialogText.Success;
        if (written) return null;
        if (changes.Count > 0 && backBefore is not null) _ = Presets.SaveBack(backBefore);
        return result;
    }

    // The settings to ask about, with the file of the paste bin when one of them turns the paste bin on, or lets it write
    // the file over: the question tells which file it is
    private static IEnumerable<string> WithPasteBinFile(IReadOnlyList<string> settings, Dictionary<string, string> changes,
        Dictionary<string, string> now) =>
        settings.Any(setting => setting is "pastebin" or "pastebinappend") && !settings.Contains("pastebinfile") &&
        Tools.TrimToLower(changes.GetValueOrDefault("pastebin", now["pastebin"])) == DialogText.BTrue
            ? settings.Append("pastebinfile")
            : settings;

    // A setting that is a path: the directory it needs is there (the setting of another kind: true)
    private static bool IsPathThere(string name, string value)
    {
        try
        {
            return name switch
            {
                "startdir" => value.Length == 0 || value.Equals("last", StringComparison.OrdinalIgnoreCase) ||
                              System.IO.Directory.Exists(Shell.FromHome(value)),
                "pastebinfile" => Path.GetDirectoryName(SystemClipboard.FullPath(value)) is { } folder &&
                                  System.IO.Directory.Exists(folder),
                _ => true
            };
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
