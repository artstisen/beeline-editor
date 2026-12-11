namespace Beeline.Tests;

public class MarkdownListsTests
{
    private static readonly string[] Lines = ["Milk", "Bread", "  Rye", "  Spelt", "", "- [x] Eggs", "* Coffee", "3) Tea"];

    [Fact]
    public void Numbers_CountEachIndentOnItsOwn_LeaveBlankLines_AndReplaceAnyMarker()
    {
        Assert.Equal(["1. Milk", "2. Bread", "  1. Rye", "  2. Spelt", "", "3. [x] Eggs", "4. Coffee", "5. Tea"],
            MarkdownLists.Listed(Lines, "numbers"));
        // (from a number given, at the first indent; under an item from 1)
        Assert.Equal(["4. Milk", "5. Bread", "  1. Rye"], MarkdownLists.Listed(Lines[..3], "numbers", 4));
        // (an item under another, then back: the outer numbers go on, the inner start again)
        Assert.Equal(["1. a", "  1. b", "2. c", "  1. d"], MarkdownLists.Listed(["a", "  b", "c", "  d"], "numbers"));
    }

    [Fact]
    public void Bullets_Tasks_AndUnlist_KeepTheIndent_AndATickInATask()
    {
        Assert.Equal(["- Milk", "- Bread", "  - Rye", "  - Spelt", "", "- [x] Eggs", "- Coffee", "- Tea"], MarkdownLists.Listed(Lines, "bullets"));
        // (the same word twice changes nothing, also for a text that starts as a box would)
        foreach (var kind in MarkdownLists.Kinds)
        {
            var once = MarkdownLists.Listed(["[ ] box only", "[ ]", "- [x] done", "1.", "plain"], kind);
            Assert.Equal(once, MarkdownLists.Listed(once, kind));
        }
        Assert.Equal(["- [ ] Milk", "- [ ] Bread", "  - [ ] Rye", "  - [ ] Spelt", "", "- [x] Eggs", "- [ ] Coffee", "- [ ] Tea"],
            MarkdownLists.Listed(Lines, "tasks"));
        Assert.Equal(["Milk", "Bread", "  Rye", "  Spelt", "", "Eggs", "Coffee", "Tea"], MarkdownLists.Listed(Lines, "unlist"));
    }

    [Fact]
    public void Numbers_StopAtNineDigits_AndTheTaskBoxIsFoundAsTheListsReadIt()
    {
        Assert.Equal(["999999999. a", "999999999. b"], MarkdownLists.Listed(["a", "b"], "numbers", MarkdownLists.MaxNumber));
        Assert.Equal(3, MarkdownLists.TaskBoxAt("- [ ] Milk"));
        Assert.Equal(6, MarkdownLists.TaskBoxAt("  1. [x] Milk"));
        Assert.Equal(-1, MarkdownLists.TaskBoxAt("- Milk"));
        Assert.Equal(-1, MarkdownLists.TaskBoxAt("[ ] Milk"));
        // (numbers 5 on a first line deeper than a later one: 5 once, at the first indent counted)
        Assert.Equal(["  5. a", "1. b"], MarkdownLists.Listed(["  a", "b"], "numbers", 5));
        // (an item with no text ends at its marker or box)
        Assert.Equal(["- [ ]", "2. [x]", "-"], [.. MarkdownLists.Listed(["- [ ]"], "tasks"), .. MarkdownLists.Listed(["1. a", "- [x]"], "numbers").Skip(1), .. MarkdownLists.Listed(["-"], "bullets")]);
        // (shift! ticks it there)
        Assert.Equal("-\t[x] Milk", ShellSession.Ticked("-\t[ ] Milk"));
        Assert.Equal("1) [ ] Milk", ShellSession.Ticked("1) [X] Milk"));
    }

    [Theory]
    [InlineData("-dash", "- -dash")]
    [InlineData("2026-12-11 meeting", "- 2026-12-11 meeting")]
    [InlineData("1.5 kg flour", "- 1.5 kg flour")]
    [InlineData("**bold**", "- **bold**")]
    public void ATextThatOnlyLooksLikeAMarker_IsKept_AsTheTextOfTheItem(string line, string bullet) =>
        Assert.Equal([bullet], MarkdownLists.Listed([line], "bullets"));
}
