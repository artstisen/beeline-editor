using System.Diagnostics;
using System.Globalization;

namespace Beeline;

/// <summary>
/// "spell": the spelling of a file, checked with the spell files of Vim and Neovim (SpellChecker) in the folder "spell"
/// of the data directory, in the languages of the setting spelllang. The words that are not in the dictionaries are a
/// numbered list, and in color in the peeks of the file. "spell 3" fixes row 3 of the list: a suggestion, the word added
/// to the word list, or skipped; "spell -a" goes through them all, one at a time. A word is changed in its line as "word"
/// changes words: saved with the file as any change, and a step of undo (a whole "spell -a" is one step)
/// </summary>
internal sealed partial class ShellSession
{
    /// <summary>
    /// The folder of the spell files in the data directory
    /// </summary>
    internal const string SpellFolderName = "spell";

    // The suggestions a row of the list shows, and those the question offers
    private const int SuggestionsListed = 3;
    private const int SuggestionsAsked = 6;

    /// <summary>
    /// The folder of the spell files: "spell" in the data directory, so it goes with the data
    /// </summary>
    internal static string SpellDirectory => Path.Combine(FileIo.GetDataDirectoryName(), SpellFolderName);

    // A word that is not in the dictionaries: the file, the line (from 1), where the word starts in it now (it moves when
    // a word before it in the line is changed) and where it was found, and the word. Done: changed, added or skipped (by
    // spell -a), so it is not asked again
    private sealed class Misspelled(string path, int line, int start, string word)
    {
        internal string Path { get; } = path;
        internal int Line { get; } = line;
        internal int Start { get; set; } = start;
        internal int Found { get; } = start;
        internal string Word { get; } = word;
        internal int End => Start + Word.Length;
        internal bool Done { get; set; }
    }

    // The words of a file that a peek marks, by line, for the text they were found in, and the spell checker
    private sealed record SpellCache(string Path, int Hash, string Key, Dictionary<int, List<(int Start, int End)>> Lines);

    // How long the list looks for suggestions: a file with very many words not in the dictionaries is listed at once,
    // and the rows after are without suggestions (spell 3 shows them)
    private static readonly TimeSpan SuggestionTime = TimeSpan.FromSeconds(2);

    // What became of a word asked about
    private enum SpellAnswer
    {
        Changed,
        Added,
        Skipped,
        Stopped,
        Failed
    }

    // The spell checker of the languages used last, and what it was read from (the languages and the times of the files)
    private SpellChecker? _speller;
    private string _spellerKey = string.Empty;

    // The words of the last check, in the order of the list, and the rows of the list ("spell 3" while it is the last list)
    private List<Misspelled> _misspelled = [];
    private List<Item>? _spellRows;

    // The file whose peeks show the words that are not in the dictionaries (null: none), and those words, by line, for
    // the text of the file they were found in
    private string? _spellMarked;
    private SpellCache? _spellCache;

    // The list of spell is the list a number is a row of: the last list, or no list has been shown since (a command on one
    // file, word or peek, leaves it). Another list shown (ls, find, recent) ends it, for good
    private bool SpellListShown => _spellRows is not null;

    // "spell", "spell notes.md", "spell da,en", "spell notes.md da": the file checked, the list of the words not in the
    // dictionaries; "spell 3": row 3 fixed, "spell 3 1" with suggestion 1; "spell -a": all of them, one at a time; "spell
    // add Anna": a word added to the word list; "spell off": the peeks without the colors
    private void SpellCommand(string argument)
    {
        var words = Words(argument);
        var usage = Lang.T("Give a file, a row of the list, or what to do: spell, spell notes.md, spell 3, spell -a, spell add Anna, spell off");
        switch (words)
        {
            // (also with a file named off or add here: ./off is the file)
            case [var off] when off.Equals("off", StringComparison.OrdinalIgnoreCase):
                _spellMarked = null;
                Line(Lang.T("Peeks show the words not in the dictionary without the colors of spell"));
                return;
            case [var add, ..] when add.Equals("add", StringComparison.OrdinalIgnoreCase):
                if (words.Count != 2)
                {
                    Error(Lang.T("Give one word: spell add Anna"));
                    return;
                }

                if (Speller(Shell.SpellLanguages) is { } speller) AddSpelling(speller, words[1]);
                return;
            case [['-', _, ..] option, ..] when option != "-a":
                Error(usage);
                return;
            case ["-a", ..]:
                if (words.Count > 2)
                {
                    Error(usage);
                    return;
                }

                CheckSpelling(words.Count == 2 ? words[1] : null, null, true);
                return;
            // (a row of the list of spell, while it is the last list: else a row is a file of the last list)
            case [var row] when SpellListShown && IsNumber(row, out var number):
                FixSpelling(number, null);
                return;
            case [var row, var pick] when SpellListShown && IsNumber(row, out var number) && IsNumber(pick, out var suggestion):
                FixSpelling(number, suggestion);
                return;
            // (two numbers and no list of spell: no file in a language named 1)
            case [var row, var pick] when IsNumber(row, out _) && IsNumber(pick, out _):
                Error(Lang.T("No list of spell: run spell first, then spell 3 1 fixes row 3"));
                return;
        }

        switch (words.Count)
        {
            case 0:
                CheckSpelling(null, null, false);
                break;
            // (the languages, when there is no file of that name: "spell da,en")
            case 1 when IsSpellLanguages(words[0]):
                CheckSpelling(null, words[0], false);
                break;
            case 1:
                CheckSpelling(words[0], null, false);
                break;
            case 2:
                CheckSpelling(words[0], words[1], false);
                break;
            default:
                Error(usage);
                break;
        }
    }

    // A word that names languages, and no file or directory here: languages there are spell files for ("da", "da,en"), or
    // names of 2 or 3 letters (a language without its spell file is told as that, not as a file not found)
    private bool IsSpellLanguages(string word) =>
        !File.Exists(PathOf(word)) && !System.IO.Directory.Exists(PathOf(word)) &&
        SpellChecker.LanguageNamesOf(word) is { Count: > 0 } names &&
        SpellChecker.AvailableLanguages(SpellDirectory) is var available &&
        names.All(name => available.Contains(name) || (name.Length is 2 or 3 && name.All(char.IsAsciiLetter)));

    // The spell checker of languages: the one read before, while its files are as they were; else read (told when a
    // spell file is missing or cannot be read, unless "quiet": a peek shows the file without the marks)
    private SpellChecker? Speller(string languages, bool quiet = false)
    {
        var key = SpellerKey(languages);
        if (_speller is not null && key == _spellerKey) return _speller;
        if (SpellChecker.Load(languages, SpellDirectory, out var error) is not { } speller)
        {
            if (quiet) return null;
            Error(error);
            Error(Lang.F("The spell files are in {0}: copy the .utf-8.spl files there from Vim or Neovim (see the guide)", SpellDirectory));
            return null;
        }

        (_speller, _spellerKey) = (speller, key);
        return speller;
    }

    // What a spell checker is read from: the languages, and when their files were last changed and how long they are (a
    // word list edited by hand is read again, also within the 2 seconds a time on a USB stick tells apart)
    private static string SpellerKey(string languages) =>
        languages + "|" + string.Join("|",
            SpellChecker.LanguageNamesOf(languages).SelectMany(name => SpellFileEnds.Select(end => SpellChecker.SpellFile(SpellDirectory, name + end)))
                .Select(path => File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks + ":" + new FileInfo(path).Length : "-"));

    private static readonly string[] SpellFileEnds = [".utf-8.spl", ".utf-8.add"];

    // The file checked ($file, or the one given) in the languages given (they are then the setting spelllang) or of the
    // setting: the list of the words not in the dictionaries, and with "all" each asked about in turn
    private void CheckSpelling(string? fileWord, string? languages, bool all)
    {
        if (FileToWorkOn(fileWord, "spell") is not { } path || ReadableFile(new Item(path, false)) is not { } file) return;
        if (Speller(languages ?? Shell.SpellLanguages) is not { } speller) return;
        // (languages given: the setting, for the next time)
        if (languages is not null && speller.LanguageNames != Shell.SpellLanguages)
        {
            Shell.SpellLanguages = speller.LanguageNames;
            FileIo.SaveSettings();
        }

        path = Path.GetFullPath(path);
        var lines = LinesOfText(file.Text);
        var found = MisspelledIn(speller, path, lines);
        _spellCache = new SpellCache(path, file.Text.GetHashCode(), _spellerKey, found);
        _spellMarked = path;
        _misspelled = [.. found.OrderBy(entry => entry.Key).SelectMany(entry =>
            entry.Value.Select(word => new Misspelled(path, entry.Key, word.Start, lines[entry.Key - 1][word.Start..word.End])))];
        var name = Buffers.Shown(Path.GetFileName(path));
        if (_misspelled.Count == 0)
        {
            _spellRows = null;
            Line(Lang.F("No misspelled words in {0} ({1})", name, speller.LanguageNames));
            return;
        }

        // (a row of the list: peek 3 shows the line with the word marked, open 3 opens the file there)
        ShowRows([.. _misspelled.Select(word => new Item(path, false, (word.Line, word.Start + 1), word.Word))], "spell " + name);
        _spellRows = _lastList;
        if (all)
        {
            GoThroughSpelling(speller);
            return;
        }

        if (ShowMisspelled(speller, lines) is > 0 and var without)
        {
            Line(Lang.F("(row {0} and the rows after it are listed without suggestions, to be quick: spell {0} shows them)", without));
        }

        Line(_misspelled.Count == 1
            ? Lang.F("1 misspelled word in {0} ({1}): spell 1 fixes it", name, speller.LanguageNames)
            : Lang.F("{0} misspelled words in {1} ({2}): spell 3 fixes row 3, spell -a goes through them", _misspelled.Count, name,
                speller.LanguageNames));
    }

    // The rows of the list of spell: the row, the line and the number of the word as words shows it, the word in color, and
    // the first suggestions (found once for each word). The first row listed without suggestions, as they took so long
    // that the rows from it on are listed without them (0: none)
    private int ShowMisspelled(SpellChecker speller, List<string> lines)
    {
        var width = _misspelled.Count.ToString(CultureInfo.InvariantCulture).Length;
        Dictionary<string, List<string>> suggested = new(StringComparer.Ordinal);
        var time = Stopwatch.StartNew();
        var without = 0;
        for (var i = 0; i < _misspelled.Count && !_stopped; i++)
        {
            var word = _misspelled[i];
            var number = WordNumber(lines[word.Line - 1], word.Start);
            var at = "  " + (i + 1).ToString(CultureInfo.InvariantCulture).PadLeft(width) + "  " + word.Line.ToString(CultureInfo.InvariantCulture) +
                     (number > 0 ? " #" + number.ToString(CultureInfo.InvariantCulture) : string.Empty) + "  ";
            if (!suggested.TryGetValue(word.Word, out var suggestions))
            {
                if (without == 0 && time.Elapsed >= SuggestionTime) without = i + 1;
                suggestions = without == 0 ? speller.Suggest(word.Word, SuggestionsListed) : [];
                suggested[word.Word] = suggestions;
            }

            var text = word.Word + (suggestions.Count > 0 ? "  " + string.Join(", ", suggestions) : string.Empty);
            StyledTextLine(new StyledLine(at + text, at.Length, Painted(text, null, [(0, word.Word.Length)], SyntaxStyle.Misspelled)));
        }

        return without;
    }

    // The number of the word a char is in, as words numbers them (0: none)
    private static int WordNumber(string line, int at) =>
        LineWords.Find(line).FindIndex(word => at >= word.Start && at < word.Start + word.Length) + 1;

    /// <summary>
    /// The words not in the dictionaries in the lines of a file, by line (from 1): in text (Markdown, Typst, HTML, XML
    /// and plain text) the text, not code, web addresses, tags and their attributes; in code the comments and the strings
    /// </summary>
    private static Dictionary<int, List<(int Start, int End)>> MisspelledIn(SpellChecker speller, string path, List<string> lines)
    {
        var type = SyntaxHighlighter.TypeOfFile(path, lines.Count > 0 ? lines[0] : null);
        var prose = type is SyntaxType.None or SyntaxType.Markdown or SyntaxType.Typst or SyntaxType.Html or SyntaxType.Xml;
        Dictionary<int, List<(int Start, int End)>> found = [];
        var state = 0;
        var inCode = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var styles = type == SyntaxType.None ? null : SyntaxHighlighter.Highlight(type, line, state, out state);
            var notText = prose ? NotText(line, type == SyntaxType.Typst, ref inCode) : null;
            foreach (var (start, end) in speller.FindMisspelled(line))
            {
                if (styles is { } kinds && kinds.Length == line.Length && !IsSpelled(kinds[start], prose)) continue;
                if (notText is not null && notText[start]) continue;
                if (!found.TryGetValue(i + 1, out var words)) found[i + 1] = words = [];
                words.Add((start, end));
            }
        }

        return found;
    }

    // The chars of a line of text that are no text, whatever the colors tell: tags ("<span class="note">", also in
    // Markdown), what is between <script> and </script> or <style> and </style> ("inCode": a line starts inside them),
    // and in Typst a function and its arguments ("#set text(lang: "da")"), but not the content in brackets
    private static bool[] NotText(string line, bool typst, ref bool inCode)
    {
        var not = new bool[line.Length];
        var i = 0;
        while (i < line.Length)
        {
            if (inCode)
            {
                var close = Math.Min(At("</script"), At("</style"));
                var end = close == int.MaxValue ? line.Length : line.IndexOf('>', close) is var after and >= 0 ? after + 1 : line.Length;
                Array.Fill(not, true, i, end - i);
                inCode = close == int.MaxValue;
                i = end;
                continue;
            }

            if (line[i] == '<' && i + 1 < line.Length && (char.IsLetter(line[i + 1]) || line[i + 1] is '/' or '!' or '?'))
            {
                var end = line.IndexOf('>', i) is var after and >= 0 ? after + 1 : line.Length;
                var tag = line[i..end];
                Array.Fill(not, true, i, end - i);
                inCode = !tag.EndsWith("/>", StringComparison.Ordinal) &&
                         (tag.StartsWith("<script", StringComparison.OrdinalIgnoreCase) || tag.StartsWith("<style", StringComparison.OrdinalIgnoreCase));
                i = end;
                continue;
            }

            if (typst && line[i] == '#' && i + 1 < line.Length && char.IsLetter(line[i + 1]))
            {
                var start = i++;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] is '.' or '-' or '_')) i++;
                Array.Fill(not, true, start, i - start);
                // (a rule, "#set text(lang: "da")", "#let", "#show", "#import": code to the end of the line, but for the
                // content in brackets; else the arguments of a function, to the closing parenthesis)
                var rule = line[(start + 1)..i] is "set" or "let" or "show" or "import" or "include";
                if (rule)
                {
                    for (var brackets = 0; i < line.Length; i++)
                    {
                        if (line[i] == '[') brackets++;
                        else if (line[i] == ']') brackets--;
                        if (brackets == 0) not[i] = true;
                    }
                }
                else if (i < line.Length && line[i] == '(')
                {
                    var (parentheses, brackets) = (0, 0);
                    for (; i < line.Length; i++)
                    {
                        if (line[i] == '[') brackets++;
                        else if (line[i] == ']') brackets--;
                        else if (brackets == 0 && line[i] == '(') parentheses++;
                        else if (brackets == 0 && line[i] == ')' && --parentheses == 0)
                        {
                            not[i++] = true;
                            break;
                        }

                        if (brackets == 0) not[i] = true;
                    }
                }

                continue;
            }

            i++;
        }

        return not;

        int At(string text) => line.IndexOf(text, i, StringComparison.OrdinalIgnoreCase) is var at and >= 0 ? at : int.MaxValue;
    }

    // A part of a line that spell checks, by its style: in text all but code, addresses, tags, names and numbers; in code
    // the comments and the strings
    private static bool IsSpelled(SyntaxStyle style, bool prose) =>
        prose
            ? style is not (SyntaxStyle.Code or SyntaxStyle.CodeBlock or SyntaxStyle.LinkUrl or SyntaxStyle.Keyword or
                SyntaxStyle.Name or SyntaxStyle.String or SyntaxStyle.Number)
            : style is SyntaxStyle.Comment or SyntaxStyle.String;

    // The words not in the dictionaries that a peek of a file marks, by line: those of the file checked last, found again
    // when its text has changed (null: the file is not the one checked, or spell off)
    private Dictionary<int, List<(int Start, int End)>>? SpellMarks(string path, string text, List<string> lines)
    {
        if (_spellMarked is not { } marked || !FileOperations.SamePath(marked, path) || Speller(Shell.SpellLanguages, true) is not { } speller)
        {
            return null;
        }

        var hash = text.GetHashCode();
        if (_spellCache is { } cache && FileOperations.SamePath(cache.Path, path) && cache.Hash == hash && cache.Key == _spellerKey)
        {
            return cache.Lines;
        }

        var found = MisspelledIn(speller, path, lines);
        _spellCache = new SpellCache(Path.GetFullPath(path), hash, _spellerKey, found);
        return found;
    }

    // "spell 3": row 3 of the list asked about; "spell 3 1": changed to suggestion 1
    private void FixSpelling(int row, int? pick)
    {
        if (row < 1 || row > _misspelled.Count)
        {
            Error(Lang.F("No row {0}: the list of spell has {1} rows", row, _misspelled.Count));
            return;
        }

        var word = _misspelled[row - 1];
        if (Speller(Shell.SpellLanguages) is not { } speller) return;
        // (a word added to the word list is done; one changed is told as not there, unless undo put it back)
        if (speller.IsCorrect(word.Word))
        {
            Error(Lang.F("Row {0} is done: the word is in the word list", row));
            return;
        }

        AskSpelling(speller, word, pick, false);
    }

    // "spell -a": each word of the list asked about in turn, until the last or "stop"; then what was done
    private void GoThroughSpelling(SpellChecker speller)
    {
        var (changed, added, skipped) = (0, 0, 0);
        foreach (var word in _misspelled)
        {
            // (changed or skipped in this round, or a word added since)
            if (word.Done || speller.IsCorrect(word.Word)) continue;
            var answer = AskSpelling(speller, word, null, true);
            if (answer is SpellAnswer.Stopped or SpellAnswer.Failed) break;
            if (answer == SpellAnswer.Changed) changed++;
            else if (answer == SpellAnswer.Added) added++;
            else skipped++;
        }

        Line(Lang.F("Spelling: {0} changed, {1} added, {2} skipped", changed, added, skipped));
    }

    // A word asked about: the line with the word marked, and the suggestions to pick, "skip", "add" (to the word list)
    // and with "all" "stop". A suggestion given ("spell 3 1") is taken without asking. The word must still be where it was
    private SpellAnswer AskSpelling(SpellChecker speller, Misspelled word, int? pick, bool all)
    {
        // (the file moved or deleted since the list)
        if (!File.Exists(word.Path))
        {
            Error(Lang.F("{0} is not there now: run spell again to check the file as it is now", word.Path));
            return SpellAnswer.Failed;
        }

        if (EditableFile(word.Path) is not { } editable) return SpellAnswer.Failed;
        var text = editable.File.Text;
        var lines = LinesOfText(text);
        // (where the word is now, or where it was found: undo put the line back as it was)
        bool IsAt(int start) => word.Line <= lines.Count && start + word.Word.Length <= lines[word.Line - 1].Length &&
                                lines[word.Line - 1].AsSpan(start, word.Word.Length).SequenceEqual(word.Word);
        if (!IsAt(word.Start))
        {
            // (undo put back a change of a word before it in the line, or some of the changes: the word nearest to where it
            // was, as a whole word)
            if (NearestWord(lines, word) is not { } start)
            {
                Error(Lang.F("{0} is not in line {1} now: run spell again to check the file as it is now", word.Word, word.Line));
                return SpellAnswer.Failed;
            }

            word.Start = start;
        }

        var suggestions = speller.Suggest(word.Word, SuggestionsAsked);
        string replacement;
        if (pick is { } given)
        {
            if (given < 1 || given > suggestions.Count)
            {
                Error(suggestions.Count == 0
                    ? Lang.F("No suggestions for {0}: spell add {0} adds it to the word list", word.Word)
                    : Lang.F("No suggestion {0}: {1} has {2}", given, word.Word, suggestions.Count));
                return SpellAnswer.Failed;
            }

            replacement = suggestions[given - 1];
        }
        else
        {
            // (the line, with the word in color in the window)
            var width = word.Line.ToString(CultureInfo.InvariantCulture).Length;
            StyledTextLine(PeekLine(lines, text, word.Line, width, true, false,
                Painted(lines[word.Line - 1], null, [(word.Start, word.End)], SyntaxStyle.Misspelled)));
            // (Enter skips the word; with nothing to pick, "skip" comes first, so a script answered yes changes nothing)
            List<string> choices = [.. suggestions, Lang.T("skip"), Lang.T("add")];
            List<string> keys = [.. suggestions.Select(_ => string.Empty), "s", "a"];
            if (all)
            {
                choices.Add(Lang.T("stop"));
                keys.Add("q");
            }

            // (the answers after the suggestions)
            var (skip, add, stop) = (suggestions.Count, suggestions.Count + 1, suggestions.Count + 2);
            var answer = Pick(Lang.T("Spelling"), Lang.F("{0} in line {1}", word.Word, word.Line), string.Empty, choices, keys, skip, false);
            if (answer < 0 || answer == stop) return all ? SpellAnswer.Stopped : SpellAnswer.Skipped;
            if (answer == skip)
            {
                word.Done = true;
                return SpellAnswer.Skipped;
            }

            if (answer == add) return AddSpelling(speller, word.Word) ? SpellAnswer.Added : SpellAnswer.Failed;
            replacement = suggestions[answer];
        }

        // (the suggestions have the plain apostrophe: the one typed is kept, "don’t")
        if (word.Word.Contains('’')) replacement = replacement.Replace('\'', '’');

        var line = lines[word.Line - 1];
        var changed = line[..word.Start] + replacement + line[word.End..];
        lines[word.Line - 1] = changed;
        // (the path, what was done and the line, never the words)
        if (!SavedEdit(editable.File, JoinedAs(editable.File, lines), "Edit words (spell)", word.Path + ":" + word.Line)) return SpellAnswer.Failed;

        word.Done = true;
        // (the other words of the line move with the change)
        var moved = replacement.Length - (word.End - word.Start);
        foreach (var other in _misspelled.Where(other => other != word && other.Line == word.Line && other.Start >= word.End &&
                                                         FileOperations.SamePath(other.Path, word.Path)))
        {
            other.Start += moved;
        }

        ShowChangedLine(word.Line, changed);
        Line(Lang.F("{0}: line {1} changed", word.Path, word.Line));
        return SpellAnswer.Changed;
    }

    // Where in the line a word of the list is now, when it is not where it was: the place of the word in the line, as a
    // whole word, nearest to where it was found. Null: not in the line
    private static int? NearestWord(List<string> lines, Misspelled word)
    {
        if (word.Line > lines.Count) return null;
        var line = lines[word.Line - 1];
        int? nearest = null;
        for (var at = line.IndexOf(word.Word, StringComparison.Ordinal); at >= 0; at = line.IndexOf(word.Word, at + 1, StringComparison.Ordinal))
        {
            var whole = (at == 0 || !char.IsLetterOrDigit(line[at - 1])) &&
                        (at + word.Word.Length == line.Length || !char.IsLetterOrDigit(line[at + word.Word.Length]));
            if (whole && (nearest is null || Math.Abs(at - word.Found) < Math.Abs(nearest.Value - word.Found))) nearest = at;
        }

        return nearest;
    }

    // A word added to the word list of the first language (spell/en.utf-8.add): the rows of the list with the word are
    // done. False (and told) when it could not be added
    private bool AddSpelling(SpellChecker speller, string word)
    {
        if (Failed(speller.AddWord(word))) return false;
        // (the word list changed: the checker is the same, and stays in use)
        _spellerKey = SpellerKey(Shell.SpellLanguages);
        Line(Lang.F("{0} added to the word list", word));
        return true;
    }
}
