using System.Globalization;
using System.Text;

namespace Beeline;

/// <summary>
/// Spell checking with one or more languages. Each language is a Vim/Neovim spell file (like "da.utf-8.spl") in a
/// directory of spell files. Words added by the user are kept in a text file with one word per line (like
/// "da.utf-8.add", as used by Neovim).
///
/// The class finds the words of a line of text, tells which are not in the dictionaries, gives suggestions and adds
/// words. It knows nothing about the shell or the window: which languages are in use, and where the spell files
/// are, is kept by the caller.
/// </summary>
internal sealed class SpellChecker
{
    private const string FileNameEnd = ".utf-8.spl";
    private const string AddFileNameEnd = ".utf-8.add";
    private const int MinWordLength = 2; // Single letters are not checked
    private const int MaxChecked = 50000; // The words checked before that are kept, at most

    private readonly List<SpellDictionary> _dictionaries = [];
    private readonly HashSet<string> _addedWords = new(StringComparer.Ordinal);
    private readonly HashSet<string> _wrongWords = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _checked = new(StringComparer.Ordinal); // Words checked before
    private string _midWordChars = string.Empty;
    private string _addFilePath = string.Empty;

    private SpellChecker()
    {
    }

    /// <summary>
    /// The languages of the spell checker, separated by commas
    /// </summary>
    internal string LanguageNames { get; private set; } = string.Empty;

    /// <summary>
    /// The languages there is a spell file for in a directory (in alphabetical order)
    /// </summary>
    internal static List<string> AvailableLanguages(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return [];
            return
            [
                .. Directory.GetFiles(directory)
                    .Where(file => Path.GetFileName(file).EndsWith(FileNameEnd, StringComparison.OrdinalIgnoreCase))
                    .Select(file => Path.GetFileName(file)[..^FileNameEnd.Length].ToLowerInvariant())
                    // Not the files of added words ("en.utf-8.add.spl")
                    .Where(name => name.Length > 0 && !name.Contains('.') && Tools.FileNameProblem(name) is null)
                    .Distinct().OrderBy(name => name, StringComparer.Ordinal)
            ];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>
    /// The names of languages written by commas ("da, EN,da"): in lowercase, each once, in the order written
    /// </summary>
    internal static List<string> LanguageNamesOf(string languages) =>
        [
            .. languages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(name => name.ToLowerInvariant()).Distinct()
        ];

    /// <summary>
    /// The path of a spell file in a directory: the name in lowercase, as Vim writes it, or the file of that name in
    /// another letter case (on Linux "EN.utf-8.spl" is another file; listed as en, it is the one used)
    /// </summary>
    internal static string SpellFile(string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);
        if (File.Exists(path) || !Directory.Exists(directory)) return path;
        try
        {
            return Directory.GetFiles(directory).FirstOrDefault(file =>
                Path.GetFileName(file).Equals(fileName, StringComparison.OrdinalIgnoreCase)) ?? path;
        }
        catch (Exception)
        {
            return path;
        }
    }

    /// <summary>
    /// Create a spell checker for one or more languages
    /// </summary>
    /// <param name="languages">The names of the languages, separated by commas ("en" or "da,en")</param>
    /// <param name="directory">The directory with the spell files</param>
    /// <param name="error">Why the spell checker could not be created</param>
    internal static SpellChecker? Load(string languages, string directory, out string error)
    {
        error = string.Empty;
        var checker = new SpellChecker();
        var names = new List<string>();
        foreach (var name in LanguageNamesOf(languages))
        {
            if (Tools.FileNameProblem(name) is not null)
            {
                error = Lang.F("Spell file not found: {0}", name);
                return null;
            }

            var path = SpellFile(directory, name + FileNameEnd);
            if (!File.Exists(path))
            {
                error = Lang.F("Spell file not found: {0}", path);
                return null;
            }

            try
            {
                checker._dictionaries.Add(SpellDictionary.Load(path));
            }
            catch (Exception e)
            {
                error = $"{name}{FileNameEnd}: {e.Message}";
                return null;
            }

            names.Add(name);
            checker.ReadAddedWords(SpellFile(directory, name + AddFileNameEnd));
        }

        if (names.Count == 0)
        {
            error = Lang.T("No language given");
            return null;
        }

        // Words are added to the list of the first language
        checker._addFilePath = Path.Combine(directory, names[0] + AddFileNameEnd);
        checker.LanguageNames = string.Join(",", names);
        var midWordChars = string.Concat(checker._dictionaries.Select(d => d.MidWordChars)).Distinct().ToArray();
        if (midWordChars.Length > 0) checker._midWordChars = new string(midWordChars);
        return checker;
    }

    // The file has one word per line. A word followed by "/!" is a wrong word, lines starting with "#" are
    // comments, and other things after a "/" are ignored
    private void ReadAddedWords(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var slash = line.IndexOf('/');
                // As the words checked: with the plain apostrophe
                var word = Normalize(slash < 0 ? line : line[..slash]);
                if (word.Length == 0) continue;
                if (slash >= 0 && line[slash..].Contains('!'))
                {
                    _wrongWords.Add(word);
                }
                else
                {
                    _addedWords.Add(word);
                }
            }
        }
        catch (Exception)
        {
            // A word list that cannot be read is not used
        }
    }

    /// <summary>
    /// Add a word to the word list of the user
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal string AddWord(string word)
    {
        // Kept with the plain apostrophe, as the words checked ("O’Brien" is "O'Brien")
        word = Normalize(word.Trim());
        if (word.Length == 0 || word.Any(char.IsWhiteSpace) || word.Contains('/')) return Lang.T("No word to add");
        if (_addedWords.Contains(word)) return DialogText.Success;
        try
        {
            // Make sure the word starts on a separate line
            var needsNewLine = false;
            if (File.Exists(_addFilePath))
            {
                var content = File.ReadAllBytes(_addFilePath);
                needsNewLine = content.Length > 0 && content[^1] != (byte)'\n';
            }
            else
            {
                FileIo.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_addFilePath))!);
            }

            // (the word is not logged: only that the file was added to)
            FileIo.AppendText(_addFilePath, (needsNewLine ? "\n" : string.Empty) + word + "\n");
        }
        catch (Exception e)
        {
            return e.Message;
        }

        _addedWords.Add(word);
        _checked.Clear();
        return DialogText.Success;
    }

    // A word of the list written in lowercase is also good when capitalized or in capital letters
    private bool IsAddedWord(string word)
    {
        if (_addedWords.Contains(word)) return true;
        var lower = word.ToLowerInvariant();
        if (lower == word || !_addedWords.Contains(lower)) return false;
        return word == word.ToUpperInvariant() ||
               word == char.ToUpperInvariant(lower[0]) + lower[1..];
    }

    /// <summary>
    /// True if a word is spelled correctly in one of the languages
    /// </summary>
    internal bool IsCorrect(string word)
    {
        word = Normalize(word);
        if (_checked.TryGetValue(word, out var known)) return known;
        var correct = CheckWord(word);
        if (_checked.Count > MaxChecked) _checked.Clear();
        _checked[word] = correct;
        return correct;
    }

    private bool CheckWord(string word)
    {
        if (_wrongWords.Contains(word)) return false;
        if (IsAddedWord(word)) return true;
        var correct = false;
        foreach (var dictionary in _dictionaries)
        {
            var result = dictionary.Check(word);
            if (result is null) return false; // Marked as wrong in a dictionary
            if (result == true) correct = true;
        }

        return correct;
    }

    // The typographic apostrophe is the same as the plain one
    // A word as it is checked: with the plain apostrophe, and in the composed form of Unicode ("e" and a combining accent
    // is "é", as the dictionaries have it)
    private static string Normalize(string word)
    {
        word = WithPlainApostrophe(word);
        return word.IsNormalized() ? word : word.Normalize();
    }

    private static string WithPlainApostrophe(string text) => text.Contains('’') ? text.Replace('’', '\'') : text;

    private bool IsMidWordChar(char c) => _midWordChars.Contains(c) || (c == '’' && _midWordChars.Contains('\''));

    private static bool IsWordChar(char c) =>
        char.IsLetter(c) || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark;

    /// <summary>
    /// The words of a line: the start and end (not included) of each word that is to be checked.
    /// Not included are single letters, words next to digits or underscores (like "x86" and "my_name"), and
    /// words in web addresses, e-mail addresses and file paths.
    /// </summary>
    internal List<(int Start, int End)> FindWords(string line) =>
        [.. FindTokens(line).Where(token => token.Check).Select(token => (token.Start, token.End))];

    // Can a word end at a position of a line?
    private bool IsWordEnd(string line, int pos)
    {
        if (pos >= line.Length) return true;
        if (IsWordChar(line[pos]) || char.IsDigit(line[pos])) return false;
        return !(IsMidWordChar(line[pos]) && pos + 1 < line.Length && IsWordChar(line[pos + 1]));
    }

    // All the words of a line, with a mark on the ones that are to be checked
    private List<(int Start, int End, bool Check)> FindTokens(string line)
    {
        var words = new List<(int, int, bool)>();
        var lastChunk = (-1, -1, false);
        var i = 0;
        while (i < line.Length)
        {
            if (!IsWordChar(line[i]))
            {
                i++;
                continue;
            }

            // A word: letters, and characters like "'" when they are between letters
            var start = i;
            while (i < line.Length &&
                   (IsWordChar(line[i]) ||
                    (IsMidWordChar(line[i]) && i + 1 < line.Length && IsWordChar(line[i + 1]))))
            {
                i++;
            }

            var end = i;
            var check = end - start >= MinWordLength &&
                        !(start > 0 && (char.IsDigit(line[start - 1]) || line[start - 1] == '_')) &&
                        !(end < line.Length && (char.IsDigit(line[end]) || line[end] == '_')) &&
                        !IsInAddress(line, start, end, ref lastChunk);
            words.Add((start, end, check));
        }

        return words;
    }

    // Is the word part of something that looks like a web address, an e-mail address or a file path? The part
    // of the line between blank spaces is kept in "last": the next words in it are not looked at again (a line
    // with a long address of many words would else take a time growing with the square of its length)
    private static bool IsInAddress(string line, int start, int end, ref (int Start, int End, bool Address) last)
    {
        if (start >= last.Start && end <= last.End) return last.Address && !(last.Start == start && last.End == end);
        var chunkStart = start;
        while (chunkStart > 0 && !char.IsWhiteSpace(line[chunkStart - 1])) chunkStart--;
        var chunkEnd = end;
        while (chunkEnd < line.Length && !char.IsWhiteSpace(line[chunkEnd])) chunkEnd++;
        var chunk = line.AsSpan(chunkStart, chunkEnd - chunkStart);
        var address = chunk.Contains("://".AsSpan(), StringComparison.Ordinal) || chunk.Contains('@') ||
                      chunk.Contains('\\') || chunk.StartsWith("www.".AsSpan(), StringComparison.OrdinalIgnoreCase);
        last = (chunkStart, chunkEnd, address);
        // A word that is all of the part is a word
        return address && chunkEnd - chunkStart != end - start;
    }

    /// <summary>
    /// The misspelled words of a line: the start and end (not included) of each
    /// </summary>
    internal List<(int Start, int End)> FindMisspelled(string line)
    {
        var misspelled = new List<(int, int)>();
        // (the plain apostrophe alone, as the dictionaries have it: the line keeps its length, so the places of the words
        // are the same in both; the composed form of Unicode is taken word by word, in IsCorrect)
        var normalized = WithPlainApostrophe(line);
        var skipTo = 0;
        foreach (var (start, end, check) in FindTokens(line))
        {
            if (start < skipTo) continue;
            if (end < line.Length && !char.IsWhiteSpace(line[end]))
            {
                // The word can be the start of a longer one in a dictionary, like "f.eks."
                var longer = 0;
                foreach (var dictionary in _dictionaries)
                {
                    longer = Math.Max(longer,
                        dictionary.MatchBeyond(normalized, start, end, pos => IsWordEnd(normalized, pos)));
                }

                if (longer > end)
                {
                    skipTo = longer;
                    continue;
                }
            }

            if (check && !IsCorrect(line[start..end])) misspelled.Add((start, end));
        }

        return misspelled;
    }

    /// <summary>
    /// Suggest spellings for a word: the best first
    /// </summary>
    internal List<string> Suggest(string word, int maxCount)
    {
        word = Normalize(word);
        var scores = new Dictionary<string, int>(StringComparer.Ordinal);
        var lower = word.ToLowerInvariant();
        var isAllCap = word.Length > 1 && word == word.ToUpperInvariant() && word != lower;
        var isOneCap = !isAllCap && char.IsUpper(word[0]);
        var maxEdits = word.Length <= 3 ? 1 : 2;

        void Add(string suggestion, int score)
        {
            // Capitalize the suggestion like the word
            if (isAllCap)
            {
                suggestion = suggestion.ToUpperInvariant();
            }
            else if (isOneCap && char.IsLower(suggestion[0]))
            {
                suggestion = char.ToUpperInvariant(suggestion[0]) + suggestion[1..];
            }

            if (suggestion == word) return;
            var suggestionLower = suggestion.ToLowerInvariant();
            // Words starting with the same letter are more likely
            if (suggestionLower[0] != lower[0]) score += 5;
            score += Math.Abs(suggestion.Length - word.Length);
            // Names and abbreviations are less likely than plain words
            var plain = isAllCap ? suggestion
                : isOneCap ? char.ToUpperInvariant(suggestionLower[0]) + suggestionLower[1..]
                : suggestionLower;
            if (suggestion != plain) score += 8;
            // Common mistakes: a letter that is to be doubled (or not), and letters in the wrong order
            if (WithoutDoubles(suggestionLower) == WithoutDoubles(lower) ||
                WithoutAccents(suggestionLower) == WithoutAccents(lower))
            {
                score -= 4;
            }
            else if (suggestionLower.Length == lower.Length &&
                     suggestionLower.Order().SequenceEqual(lower.Order()))
            {
                score -= 3;
            }

            if (!scores.TryGetValue(suggestion, out var best) || score < best) scores[suggestion] = score;
        }

        foreach (var dictionary in _dictionaries)
        {
            dictionary.Suggest(word, maxEdits, Add);
        }

        // The words added by the user that are close
        foreach (var added in _addedWords)
        {
            var distance = EditDistance(added.ToLowerInvariant(), lower, maxEdits);
            if (distance <= maxEdits) Add(added, distance * SpellDictionary.ScorePerEdit);
        }

        return
        [
            .. scores.OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .Take(maxCount).Select(pair => pair.Key)
        ];
    }

    // A word with letters that are repeated removed ("spelling" -> "speling")
    private static string WithoutDoubles(string word)
    {
        var result = new StringBuilder(word.Length);
        foreach (var c in word)
        {
            if (result.Length == 0 || result[^1] != c) result.Append(c);
        }

        return result.ToString();
    }

    // A word with the letters that are often written without an accent replaced ("prøve" -> "prove")
    private static string WithoutAccents(string word)
    {
        const string accented = "øöóòôåäáàâæéèêëüúùûíìîïñç";
        const string plain = "oooooaaaaaaeeeeuuuuiiiinc";
        var result = new StringBuilder(word.Length);
        foreach (var c in word)
        {
            var index = accented.IndexOf(c);
            result.Append(index < 0 ? c : plain[index]);
        }

        return result.ToString();
    }

    // The number of letters to add, remove or replace to get from one word to another (up to a maximum)
    private static int EditDistance(string a, string b, int max)
    {
        if (Math.Abs(a.Length - b.Length) > max) return max + 1;
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1),
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
