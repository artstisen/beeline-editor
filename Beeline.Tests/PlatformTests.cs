using System.Text.RegularExpressions;

namespace Beeline.Tests;

/// <summary>
/// What Beeline does for Linux and macOS terminals, tested where it can be on any system: the bright colors on a
/// terminal of 8 colors (the text console of a Raspberry Pi), Esc and a key that come as one, names of copies and
/// of the trash that every file system takes, and the terminals that drop the clipboard sequence
/// </summary>
public class PlatformTests
{
    [Theory]
    [InlineData("chapter 1.md", "chapter 1.md")]
    [InlineData("a:b?.md", "a_b_.md")]
    [InlineData("what*is\"it\".txt", "what_is_it_.txt")]
    [InlineData("back\\slash|pipe<>.md", "back_slash_pipe__.md")]
    [InlineData("ends with dot.", "ends with dot")]
    [InlineData("...", "_")]
    public void AStoredName_CanBeMadeOnEveryFileSystem(string name, string expected)
    {
        Assert.Equal(expected, FileOperations.StoredName(name));
    }

    [Fact]
    public void AStoredName_IsShortEnoughForATimeOrACodeToBeAdded()
    {
        var stored = FileOperations.StoredName(new string('a', 250) + ".md");
        Assert.Equal(180, stored.Length);
        // Counted in bytes, as Linux and macOS count a name: "ø" takes two, and no character is split
        var danish = FileOperations.StoredName(new string('ø', 150) + ".md");
        Assert.Equal(90, danish.Length);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount("2026-10-24 10.00.00 " + danish) <= 255);
        var emoji = FileOperations.StoredName(new string('a', 179) + "😀");
        Assert.Equal(179, emoji.Length);
    }

    // A static field or property set by a call to a method of its own class: the static initializers run in the
    // order they are written, so the method can see the fields below it still unset (null). That stopped Beeline at
    // startup on Linux, where SystemClipboard.TerminalWithoutClipboard was set so; on Windows the call was skipped,
    // so only reading the source finds it here. Every kind: a field (readonly or not) and a property with an
    // initializer (get, set, init), not a property computed each time ("=>")
    private static readonly Regex StaticInitializer = new(
        @"\bstatic\b[^=;(){}]*?(\{\s*get;[^}]*\}\s*=|\s=)(?![=>])([^;]*);",
        RegexOptions.Singleline);

    private static readonly Regex OwnCall =
        new(@"(?<![\.\w]|new\s)\b([A-Z]\w*)\s*\(");

    // The strings and comments of the code, which are not looked in for calls
    private static readonly Regex StringOrComment =
        new(@"@?""(?:\\.|""""|[^""\\])*""|'(?:\\.|[^'\\])'|//[^\n]*");

    [Fact]
    public void StaticInitializers_DoNotCallAMethodOfTheirOwnClass()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Beeline.sln"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var root = Path.Combine(directory.FullName, "Beeline");
        var found = new List<string>();
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) ||
                path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
            foreach (Match match in StaticInitializer.Matches(File.ReadAllText(path)))
            {
                if (OwnCall.Match(StringOrComment.Replace(match.Groups[2].Value, "\"\"")) is { Success: true } call)
                {
                    found.Add(Path.GetRelativePath(root, path) + ": " + call.Groups[1].Value + "(...) in " +
                              match.Value.Split('\n')[0].Trim());
                }
            }
        }

        Assert.True(found.Count == 0, "Find the value when it is first asked for (a property with ??=):\n" +
                                      string.Join("\n", found));
    }
}
