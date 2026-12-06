using System.Text;

namespace Beeline.Tests;

/// <summary>
/// Writes small spell files in the format of Vim (.spl), so the spell checker can be tested without
/// the real dictionaries
/// </summary>
internal sealed class SpellFileBuilder
{
    internal const int OneCap = 0x02;
    internal const int Banned = 0x10;
    internal const int KeepCap = 0x80;
    internal const int NeedCompound = 0x0200;

    private sealed class Node
    {
        internal readonly SortedDictionary<byte, Node> Children = [];
        internal readonly List<int> WordEnds = []; // The flags of the words ending here
    }

    private readonly Node _fold = new();
    private readonly Node _keep = new();
    private string _midWord = string.Empty;
    private string _compoundRules = string.Empty;
    private int _compoundMinLength;
    private readonly List<(string From, string To)> _replacements = [];

    /// <summary>
    /// Add a word (in lowercase)
    /// </summary>
    /// <param name="word">The word</param>
    /// <param name="flags">The flags of the word</param>
    /// <param name="compoundFlag">The compound flag of the word (a character used in the compound rules)</param>
    internal SpellFileBuilder Word(string word, int flags = 0, char compoundFlag = '\0')
    {
        Add(_fold, word, flags, compoundFlag);
        return this;
    }

    /// <summary>
    /// Add a word that must be written exactly as given (like "iPhone")
    /// </summary>
    internal SpellFileBuilder KeepCaseWord(string word)
    {
        Add(_keep, word, KeepCap, '\0');
        return this;
    }

    internal SpellFileBuilder MidWord(string chars)
    {
        _midWord = chars;
        return this;
    }

    internal SpellFileBuilder Compound(string rules, int minLength)
    {
        _compoundRules = rules;
        _compoundMinLength = minLength;
        return this;
    }

    internal SpellFileBuilder Replacement(string from, string to)
    {
        _replacements.Add((from, to));
        return this;
    }

    private static void Add(Node root, string word, int flags, char compoundFlag)
    {
        if (compoundFlag != '\0') flags |= 0x20 | (compoundFlag << 24);
        var node = root;
        foreach (var b in Encoding.UTF8.GetBytes(word))
        {
            if (!node.Children.TryGetValue(b, out var child))
            {
                child = new Node();
                node.Children[b] = child;
            }

            node = child;
        }

        node.WordEnds.Add(flags);
    }

    internal byte[] Build()
    {
        List<byte> file = [.. "VIMspell"u8, 50];
        if (_midWord.Length > 0) Section(file, 2, Encoding.UTF8.GetBytes(_midWord));
        if (_replacements.Count > 0)
        {
            List<byte> content = [0, (byte)_replacements.Count];
            foreach (var (from, to) in _replacements)
            {
                content.Add((byte)Encoding.UTF8.GetByteCount(from));
                content.AddRange(Encoding.UTF8.GetBytes(from));
                content.Add((byte)Encoding.UTF8.GetByteCount(to));
                content.AddRange(Encoding.UTF8.GetBytes(to));
            }

            Section(file, 4, [.. content]);
        }

        if (_compoundRules.Length > 0)
        {
            // <compmax> <compminlen> <compsylmax> <compoptions> <comppatcount> <compflags>
            List<byte> content = [0, (byte)_compoundMinLength, 0, 0, 0, 0, 0, .. Encoding.Latin1.GetBytes(_compoundRules)];
            Section(file, 8, [.. content]);
        }

        file.Add(255);
        Tree(file, _fold);
        Tree(file, _keep);
        Number(file, 0, 4); // No prefix tree
        return [.. file];
    }

    private static void Number(List<byte> file, int number, int byteCount)
    {
        for (var shift = (byteCount - 1) * 8; shift >= 0; shift -= 8)
        {
            file.Add((byte)(number >> shift));
        }
    }

    private static void Section(List<byte> file, byte id, byte[] content)
    {
        file.Add(id);
        file.Add(0);
        Number(file, content.Length, 4);
        file.AddRange(content);
    }

    private static void Tree(List<byte> file, Node root)
    {
        var nodes = new List<byte>();
        var count = 0;
        if (root.Children.Count > 0) WriteNode(nodes, root, ref count);
        Number(file, count, 4);
        file.AddRange(nodes);
    }

    private static void WriteNode(List<byte> output, Node node, ref int count)
    {
        output.Add((byte)(node.WordEnds.Count + node.Children.Count));
        count += 1 + node.WordEnds.Count + node.Children.Count;
        foreach (var flags in node.WordEnds)
        {
            if (flags == 0)
            {
                output.Add(0);
                continue;
            }

            if ((flags & 0xFF00) != 0)
            {
                output.Add(3);
                output.Add((byte)flags);
                output.Add((byte)(flags >> 8));
            }
            else
            {
                output.Add(2);
                output.Add((byte)flags);
            }

            if ((flags & 0x20) != 0) output.Add((byte)(flags >> 24));
        }

        foreach (var b in node.Children.Keys)
        {
            output.Add(b);
        }

        foreach (var child in node.Children.Values)
        {
            WriteNode(output, child, ref count);
        }
    }
}

/// <summary>
/// The spell checker: the spell files of Vim read (SpellDictionary), and the words of lines checked, suggested and
/// added (SpellChecker). The texts depend on the language (Lang), and words added are logged (EventLog)
/// </summary>
[Collection("Static state")]
public class SpellTests : IDisposable
{
    private readonly string _directory;

    public SpellTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "beeline_spell_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        File.WriteAllBytes(Path.Combine(_directory, "xx.utf-8.spl"), Words().Build());
        File.WriteAllBytes(Path.Combine(_directory, "yy.utf-8.spl"),
            new SpellFileBuilder().Word("hund").Word("kat").Build());
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    private static SpellFileBuilder Words() =>
        new SpellFileBuilder()
            .Word("hello").Word("world").Word("the").Word("this").Word("is").Word("a").Word("word")
            .Word("don't").Word("paris", SpellFileBuilder.OneCap).Word("blå").Word("f.eks.")
            .Word("wrong", SpellFileBuilder.Banned)
            .Word("foot", 0, 'c').Word("ball", 0, 'c')
            .Word("only", SpellFileBuilder.NeedCompound, 'c')
            .KeepCaseWord("iPhone")
            .MidWord("'")
            .Compound("c+", 3)
            .Replacement("f", "ph");

    private static SpellDictionary Dictionary() => SpellDictionary.Read(Words().Build());

    private SpellChecker Checker(string languages = "xx")
    {
        var checker = SpellChecker.Load(languages, _directory, out var error);
        Assert.True(checker is not null, error);
        return checker;
    }

    [Fact]
    public void TheWordsOfTheDictionary_AreFound_AndOthersAreNot()
    {
        var dictionary = Dictionary();
        Assert.True(dictionary.Check("hello"));
        Assert.True(dictionary.Check("blå"));
        Assert.True(dictionary.Check("don't"));
        Assert.False(dictionary.Check("helo"));
        Assert.False(dictionary.Check("hell"));
        Assert.False(dictionary.Check("helloo"));
        Assert.Equal("'", dictionary.MidWordChars);
    }

    [Fact]
    public void AFileThatIsNotASpellFile_OrIsCutShort_IsRefused()
    {
        Assert.Throws<InvalidDataException>(() => SpellDictionary.Read("not a spell file"u8.ToArray()));
        var cut = Words().Build();
        Assert.Throws<InvalidDataException>(() => SpellDictionary.Read(cut[..^20]));
    }

    [Fact]
    public void AWordOfTheDictionary_IsCorrect_InTheCapitalsItAllows()
    {
        var dictionary = Dictionary();
        // A plain word can start with a capital letter or be in capitals
        Assert.True(dictionary.Check("Hello"));
        Assert.True(dictionary.Check("HELLO"));
        Assert.False(dictionary.Check("hEllo"));
        // A name must have the capital letter
        Assert.True(dictionary.Check("Paris"));
        Assert.True(dictionary.Check("PARIS"));
        Assert.False(dictionary.Check("paris"));
        // A keep-case word must be written exactly as it is
        Assert.True(dictionary.Check("iPhone"));
        Assert.False(dictionary.Check("iphone"));
        Assert.False(dictionary.Check("Iphone"));
    }

    [Fact]
    public void ABannedWord_IsWrong_InAllDictionaries()
    {
        Assert.Null(Dictionary().Check("wrong"));
    }

    [Fact]
    public void WordsWithACompoundFlag_AreJoined_AsTheRulesAllow()
    {
        var dictionary = Dictionary();
        Assert.True(dictionary.Check("football"));
        Assert.True(dictionary.Check("ballfoot"));
        Assert.True(dictionary.Check("Football"));
        Assert.True(dictionary.Check("footballfoot"));
        Assert.False(dictionary.Check("footBall"));
        // Words without a compound flag cannot be joined
        Assert.False(dictionary.Check("helloworld"));
        Assert.False(dictionary.Check("foothello"));
        // A word that is only good as part of a compound word
        Assert.False(dictionary.Check("only"));
        Assert.True(dictionary.Check("onlyfoot"));
    }

    [Fact]
    public void ACompoundWord_IsTriedWithTheLongestStartOnly()
    {
        // As in Vim: "footb" is the longest word that can start a compound word, and "all" cannot follow it.
        // The shorter "foot" (+ "ball") is not tried when another word follows
        var dictionary = SpellDictionary.Read(new SpellFileBuilder()
            .Word("foot", 0, 'c').Word("footb", 0, 'c').Word("ball", 0, 'c').Word("xyz", 0, 'c')
            .Compound("c+", 3).Build());
        Assert.False(dictionary.Check("footballxyz"));
        Assert.True(dictionary.Check("footxyz"));
    }

    [Fact]
    public void TheMisspelledWordsOfALine_AreFound()
    {
        var checker = Checker();
        Assert.Empty(checker.FindMisspelled("Hello world, this is the word."));
        Assert.Equal([(0, 4), (11, 16)], checker.FindMisspelled("Helo world wurld"));
        Assert.Equal([(4, 9)], checker.FindMisspelled("the wrong word"));
    }

    [Fact]
    public void TheWordsOfALine_AreFound_WithoutSingleLettersAndWhatIsNotText()
    {
        var checker = Checker();
        Assert.Equal([(0, 5), (6, 11)], checker.FindWords("hello world"));
        Assert.Equal([(0, 5)], checker.FindWords("don't a x86 my_name"));
    }

    [Fact]
    public void AnApostropheBetweenLetters_IsPartOfTheWord_PlainOrTypographic()
    {
        var checker = Checker();
        Assert.Empty(checker.FindMisspelled("don't"));
        Assert.Empty(checker.FindMisspelled("don’t")); // Typographic apostrophe
        Assert.Empty(checker.FindMisspelled("'hello' world"));
        Assert.Equal([(0, 7)], checker.FindMisspelled("hello's"));
    }

    [Fact]
    public void AWordOfTheDictionaryWithOtherCharacters_IsFoundInTheLine()
    {
        var checker = Checker();
        Assert.Empty(checker.FindMisspelled("this is f.eks. a word"));
        Assert.Equal([(2, 5)], checker.FindMisspelled("f.eks"));
    }

    [Fact]
    public void NumbersNamesAddressesAndPaths_AreNotChecked()
    {
        var checker = Checker();
        Assert.Empty(checker.FindMisspelled("x y z 123 abc123 x86 my_name"));
        Assert.Empty(checker.FindMisspelled("https://example.com/qwerty user@qwerty.zz C:\\qwerty\\zzz www.qwerty.zz"));
        Assert.Single(checker.FindMisspelled("qwerty"));
    }

    [Fact]
    public void AWordOfAnyLanguageInUse_IsCorrect()
    {
        Assert.Single(Checker().FindMisspelled("hello hund"));
        var checker = Checker("xx, yy");
        Assert.Equal("xx,yy", checker.LanguageNames);
        Assert.Empty(checker.FindMisspelled("hello hund"));
    }

    [Fact]
    public void ALanguageWithoutASpellFile_OrNoLanguage_GivesAnError()
    {
        Assert.Null(SpellChecker.Load("zz", _directory, out var error));
        Assert.StartsWith(Lang.F("Spell file not found: {0}", string.Empty), error);
        Assert.Contains("zz.utf-8.spl", error);
        Assert.Null(SpellChecker.Load("../xx", _directory, out _));
        Assert.Null(SpellChecker.Load(" , ", _directory, out error));
        Assert.Equal(Lang.T("No language given"), error);
    }

    [Fact]
    public void ASpellFileMadeWrong_IsRefusedWhenRead_NotWhenAWordIsChecked()
    {
        // (a tree deeper than any word: refused, not a stack used up)
        Assert.Throws<InvalidDataException>(() => SpellDictionary.Read(new SpellFileBuilder().Word(new string('a', 400)).Build()));
        // (a node used again that is not in the tree: "VIMspell", version 50, no sections, then a tree of one node whose
        // sibling is a node at 0x7FFFFF, and two empty trees)
        byte[] file = [.. "VIMspell"u8, 50, 255, 0, 0, 0, 2, 1, 1, 0x7F, 0xFF, 0xFF, (byte)'a', 0, 0, 0, 0, 0, 0, 0, 0];
        Assert.Throws<InvalidDataException>(() => SpellDictionary.Read(file));
    }

    [Fact]
    public void AWordInTheDecomposedFormOfUnicode_IsCorrect()
    {
        // ("a" and a combining ring is "å", as the dictionary has it)
        Assert.True(Checker().IsCorrect("blå"));
        Assert.Empty(Checker().FindMisspelled("blå hello"));
        // (decomposed letters before a word with a dot after it: the places of the words are those of the line as it is)
        var line = string.Concat(Enumerable.Repeat("é", 20)) + " xyq.z hello";
        Assert.Contains((line.IndexOf("xyq", StringComparison.Ordinal), line.IndexOf("xyq", StringComparison.Ordinal) + 3), Checker().FindMisspelled(line));
    }

    [Fact]
    public void ASpellFileWithCapitalsInTheName_IsUsed_AndTheNamesOfLanguagesAreReadOneWay()
    {
        // (on Linux "ZZ.utf-8.spl" is another name than "zz.utf-8.spl": listed as zz, and read as zz)
        File.WriteAllBytes(Path.Combine(_directory, "ZZ.utf-8.spl"), Words().Build());
        Assert.Contains("zz", SpellChecker.AvailableLanguages(_directory));
        Assert.NotNull(SpellChecker.Load("zz", _directory, out _));
        Assert.Equal(["da", "en"], SpellChecker.LanguageNamesOf("da, EN,da , "));
    }

    [Fact]
    public void ASpellFileThatCannotBeRead_GivesAnErrorWithTheName()
    {
        File.WriteAllText(Path.Combine(_directory, "zz.utf-8.spl"), "not a spell file");
        Assert.Null(SpellChecker.Load("zz", _directory, out var error));
        Assert.StartsWith("zz.utf-8.spl: ", error);
    }

    [Fact]
    public void Suggestions_AreClose_TheBestFirst_AndCapitalizedAsTheWord()
    {
        var checker = Checker();
        Assert.Equal("hello", checker.Suggest("helo", 9)[0]);
        Assert.Equal("Hello", checker.Suggest("Helo", 9)[0]);
        Assert.Equal("HELLO", checker.Suggest("HELO", 9)[0]);
        Assert.Contains("world", checker.Suggest("wurld", 9));
        Assert.Contains("Paris", checker.Suggest("paris", 9));
        Assert.DoesNotContain("wrong", checker.Suggest("wronk", 9));
        Assert.True(checker.Suggest("helo", 2).Count <= 2);
    }

    [Fact]
    public void AWordAdded_IsCorrect_AndKeptInTheFileOfAddedWords()
    {
        var checker = Checker();
        Assert.Single(checker.FindMisspelled("qwerty hello"));
        Assert.Equal(DialogText.Success, checker.AddWord("qwerty"));
        // Also good when capitalized
        Assert.Empty(checker.FindMisspelled("qwerty Qwerty QWERTY"));
        Assert.Equal(DialogText.Success, checker.AddWord("Beeline"));
        Assert.Single(checker.FindMisspelled("Beeline beeline"));
        Assert.Equal("qwerty\nBeeline\n", File.ReadAllText(Path.Combine(_directory, "xx.utf-8.add")));

        // The words are read with the dictionary
        Assert.Empty(Checker().FindMisspelled("qwerty Beeline"));
        Assert.Contains("qwerty", Checker().Suggest("qwert", 9));
    }

    [Fact]
    public void AWordAdded_StartsOnANewLine_OfAFileWrittenByHand()
    {
        File.WriteAllText(Path.Combine(_directory, "xx.utf-8.add"), "good");
        Assert.Equal(DialogText.Success, Checker().AddWord("qwerty"));
        Assert.Equal("good\nqwerty\n", File.ReadAllText(Path.Combine(_directory, "xx.utf-8.add")));
    }

    [Fact]
    public void AWordWithBlankSpaceOrASlash_IsNotAdded()
    {
        var checker = Checker();
        Assert.Equal(Lang.T("No word to add"), checker.AddWord("two words"));
        Assert.Equal(Lang.T("No word to add"), checker.AddWord("a/b"));
        Assert.Equal(Lang.T("No word to add"), checker.AddWord("  "));
        Assert.False(File.Exists(Path.Combine(_directory, "xx.utf-8.add")));
    }

    [Fact]
    public void AWordWithATypographicApostrophe_IsAdded_WithThePlainOne()
    {
        var checker = Checker();
        Assert.False(checker.IsCorrect("O’Brien"));
        Assert.Equal(DialogText.Success, checker.AddWord("O’Brien"));
        Assert.True(checker.IsCorrect("O’Brien"));
        Assert.True(checker.IsCorrect("O'Brien"));
        Assert.Equal("O'Brien\n", File.ReadAllText(Path.Combine(_directory, "xx.utf-8.add")));

        // A word list written by hand with it
        File.AppendAllText(Path.Combine(_directory, "xx.utf-8.add"), "Ann’s\n");
        Assert.True(Checker().IsCorrect("Ann’s"));
    }

    [Fact]
    public void AWordListOfNeovim_IsRead_WithCommentsAndWrongWords()
    {
        File.WriteAllText(Path.Combine(_directory, "xx.utf-8.add"), "# comment\ngood\nhello/!\nother/=\n");
        var checker = Checker();
        Assert.Equal([(5, 10)], checker.FindMisspelled("good hello other"));
    }

    [Fact]
    public void TheLanguagesThereIsASpellFileFor_AreFound_WithoutTheFilesOfAddedWords()
    {
        var directory = Path.Combine(_directory, "spell");
        Assert.Empty(SpellChecker.AvailableLanguages(directory)); // No directory
        Directory.CreateDirectory(directory);
        foreach (var name in new[] { "en.utf-8.spl", "da.utf-8.spl", "da.utf-8.add", "da.utf-8.add.spl", "readme.txt" })
        {
            File.WriteAllText(Path.Combine(directory, name), "x");
        }

        Assert.Equal(["da", "en"], SpellChecker.AvailableLanguages(directory));
    }
}
