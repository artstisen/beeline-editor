using System.Globalization;

namespace Beeline;

/// <summary>
/// "preset": the presets of the settings listed, loaded, saved, shown and deleted, and the settings as they were before
/// the last load (see Presets)
/// </summary>
internal sealed partial class ShellSession
{
    // "preset": the list, numbered; "preset harbor", "preset 2": loaded; "preset mine look": its look alone; "preset save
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
            Error(Lang.T("preset lists them: preset harbor, preset mine look, preset save mine, preset back"));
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
        var width = presets.Count.ToString(CultureInfo.InvariantCulture).Length;
        var nameWidth = presets.Max(preset => preset.Name.Length);
        for (var i = 0; i < presets.Count; i++)
        {
            var preset = presets[i];
            var about = preset.Name switch
            {
                _ when preset.Saved is { } saved => Lang.F("saved {0}", IsoDateTime.Local(saved, HistoryTime)),
                "classic" => Lang.T("built in: the look Beeline starts with"),
                "harbor" => Lang.T("built in: the colors of Dracula, a box around the window, larger text"),
                _ => Lang.T("built in: the colors of Tokyo Night, a line at the top, Cascadia Mono")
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
            if (int.TryParse(word, out var row) && row >= 1 && row <= presets.Count) return presets[row - 1];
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

        if (look) settings = settings.Where(setting => IsLookSetting(setting.Key)).ToDictionary(StringComparer.OrdinalIgnoreCase);
        return (preset, settings);
    }

    private static bool IsLookSetting(string name) => Presets.Look.Contains(name, StringComparer.OrdinalIgnoreCase);

    // The settings a load would change: known ones with another value than now, by their names in the settings file. A
    // setting that is not in the preset (one saved by an earlier version) stays as it is
    private static Dictionary<string, string> ChangesTo(Dictionary<string, string> now, Dictionary<string, string> settings) =>
        now.Where(setting => settings.TryGetValue(setting.Key, out var value) && !IsSettingNow(setting.Key, setting.Value, value))
            .ToDictionary(setting => setting.Key.ToLowerInvariant(), setting => settings[setting.Key].Trim(), StringComparer.OrdinalIgnoreCase);

    // A setting has a value (also one written another way: "infoline=true" is the parts it stands for)
    private static bool IsSettingNow(string name, string now, string wanted) => SameSetting(now, wanted) ||
        (name == "infoline" && Shell.ParseInfoLine(wanted) is { } parts && Shell.InfoLineText(parts) == now.Trim());

    // The settings file as it is now, written whole first when settings are missing in it. Null (and told) when it cannot
    // be read or written
    private Dictionary<string, string>? SettingsNow(out string content)
    {
        if (FileIo.ReadSettingsFile(out var problem) is not { } text)
        {
            content = string.Empty;
            Error(Lang.F("{0}: {1}", problem, FileIo.SettingsFileName));
            return null;
        }

        content = text;
        var settings = FileIo.ParseSettings(content);
        if (FileIo.ParseSettings(FileIo.SettingsText()).Keys.All(settings.ContainsKey)) return settings;
        content = FileIo.SettingsText();
        return Failed(FileIo.WriteSettingsFile(content)) ? null : FileIo.ParseSettings(content);
    }

    // "preset show mine": what loading it would change
    private void ShowPreset(string word, bool look)
    {
        if (PresetOf(word, look) is not { } found || SettingsNow(out _) is not { } now) return;
        var changes = ChangesTo(now, found.Settings);
        if (changes.Count == 0)
        {
            Line(Lang.F("{0}: the settings are like this now", found.Preset.Name));
            return;
        }

        var width = changes.Keys.Max(name => name.Length) + 1;
        foreach (var (name, value) in changes)
        {
            TextLine("  " + name.PadRight(width) + "= " + ValueShown(now[name]) + " -> " + ValueShown(value));
        }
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
        if (Presets.All().Any(preset => preset.Name == key) &&
            !ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Replace preset {0}?", key), string.Empty, true))
        {
            Line(Lang.F("Preset {0} unchanged", key));
            return;
        }

        if (Failed(Presets.Save(key, out var count))) return;
        EventLog.Add(DialogText.LogShell + ": preset save"); // English: the log (never the name)
        Line(Lang.F("Preset {0} saved: {1} settings", key, count));
    }

    private void DeletePreset(string word)
    {
        if (FindPreset(word) is not { } preset) return;
        if (preset.Path is null)
        {
            Error(Lang.F("{0} is built in, and cannot be deleted", preset.Name));
            return;
        }

        if (!ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Delete preset {0}?", preset.Name), string.Empty, true))
        {
            Line(Lang.F("Preset {0} unchanged", preset.Name));
            return;
        }

        if (Failed(Presets.Delete(preset))) return;
        EventLog.Add(DialogText.LogShell + ": preset delete"); // English: the log (never the name)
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
        if (SettingsNow(out var content) is not { } now) return;
        var changes = ChangesTo(now, settings);
        // (a path that is not there, as in a preset from another computer)
        List<string> left = [.. changes.Where(change => !IsPathThere(change.Key, change.Value)).Select(change => change.Key)];
        foreach (var setting in left) changes.Remove(setting);

        if (changes.Count > 0)
        {
            var canLose = Presets.CanLose(now, changes);
            if (canLose.Count > 0 && !ChoiceBox.Confirm(DialogText.CaptionsSettings, Lang.F("Load {0}? It also changes:", name),
                    string.Join(", ", canLose.Select(setting => OnOneLine(setting + " = " + ValueShown(changes[setting])))), true))
            {
                Line(Lang.T("Settings unchanged"));
                return;
            }

            // (what "preset back" goes back to now, put back when nothing was changed after all)
            var backBefore = Presets.ReadBack(out _) ?? [];
            if (Failed(Presets.SaveBack(now.Where(setting => changes.ContainsKey(setting.Key))))) return;
            if (Failed(WriteAndLoad(content, changes))) return;
            var after = FileIo.ParseSettings(FileIo.ReadSettingsFile(out _) ?? FileIo.SettingsText());
            List<string> refused =
                [.. changes.Keys.Where(setting => !IsSettingNow(setting, after.GetValueOrDefault(setting, string.Empty), changes[setting]))];
            if (refused.Count > 0)
            {
                foreach (var setting in refused) changes.Remove(setting);
                left.AddRange(refused);
                if (Failed(WriteAndLoad(content, changes))) return;
                _ = Presets.SaveBack(changes.Count > 0 ? now.Where(setting => changes.ContainsKey(setting.Key)) : backBefore);
            }

            EventLog.Add(DialogText.LogShell + ": preset loaded"); // English: the log (never the name)
        }

        Line(changes.Count switch
        {
            0 => Lang.F("{0}: no settings changed", name),
            1 => Lang.F("{0}: 1 setting changed (preset back undoes it)", name),
            _ => Lang.F("{0}: {1} settings changed (preset back undoes it)", name, changes.Count)
        });
        if (left.Count > 0) Error(Lang.F("Not taken, as they cannot be used here: {0}", string.Join(", ", left)));
    }

    // The lines of some settings changed in the text of the settings file, the settings read again, and written as Beeline
    // writes them
    private static string WriteAndLoad(string content, Dictionary<string, string> changes)
    {
        var lines = content.Split('\n').Select(line =>
        {
            var separator = line.IndexOf('=');
            var name = separator > 0 ? line[..separator].Trim().ToLowerInvariant() : string.Empty;
            return changes.TryGetValue(name, out var value) ? name + "=" + value : line;
        });
        var result = FileIo.WriteSettingsFile(string.Join("\n", lines) + "\n");
        if (result != DialogText.Success) return result;
        FileIo.LoadSettings();
        FileIo.SaveSettings();
        return result;
    }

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
