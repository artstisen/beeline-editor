namespace Beeline.Tests;

public class MarkdownListsTests
{
    private static readonly string[] Lines = ["Milk", "Bread", "  Rye", "  Spelt", "", "- [x] Eggs", "* Coffee", "3) Tea"];

    [Fact]
    public void Numbers_CountEachIndentOnItsOwn_LeaveBlankLines_AndReplaceAnyMarker()
    {
        Assert.Equal(["1. Milk", "2. Bread", "  1. Rye", "  2. Spelt", "", "3. Eggs", "4. Coffee", "5. Tea"],
            MarkdownLists.Listed(Lines, "numbers"));
        // (from a number given, at the first indent; under an item from 1)
        Assert.Equal(["4. Milk", "5. Bread", "  1. Rye"], MarkdownLists.Listed(Lines[..3], "numbers", 4));
        // (an item under another, then back: the outer numbers go on, the inner start again)
        Assert.Equal(["1. a", "  1. b", "2. c", "  1. d"], MarkdownLists.Listed(["a", "  b", "c", "  d"], "numbers"));
    }

    [Fact]
    public void Bullets_Tasks_AndUnlist_KeepTheIndent_AndATickInATask()
    {
        Assert.Equal(["- Milk", "- Bread", "  - Rye", "  - Spelt", "", "- Eggs", "- Coffee", "- Tea"], MarkdownLists.Listed(Lines, "bullets"));
        Assert.Equal(["- [ ] Milk", "- [ ] Bread", "  - [ ] Rye", "  - [ ] Spelt", "", "- [x] Eggs", "- [ ] Coffee", "- [ ] Tea"],
            MarkdownLists.Listed(Lines, "tasks"));
        Assert.Equal(["Milk", "Bread", "  Rye", "  Spelt", "", "Eggs", "Coffee", "Tea"], MarkdownLists.Listed(Lines, "unlist"));
    }

    [Theory]
    [InlineData("-dash", "- -dash")]
    [InlineData("2026-12-11 meeting", "- 2026-12-11 meeting")]
    [InlineData("1.5 kg flour", "- 1.5 kg flour")]
    [InlineData("**bold**", "- **bold**")]
    public void ATextThatOnlyLooksLikeAMarker_IsKept_AsTheTextOfTheItem(string line, string bullet) =>
        Assert.Equal([bullet], MarkdownLists.Listed([line], "bullets"));
}
