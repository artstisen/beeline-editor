namespace Beeline.Tests;

public class PlusCommandTests
{
    [Theory]
    [InlineData("+12", "open $file +12")]
    [InlineData("+12 ", "open $file +12")]
    [InlineData("+4-6", "peek $file 4-6")]
    [InlineData("+12 some text", "insert $file +12 some text")]
    [InlineData("+12 12 men = a dozen!", "insert $file +12 12 men = a dozen!")]
    [InlineData("+12 !important", "insert $file +12 !important")]
    [InlineData("+12! text", "change $file +12 text")]
    [InlineData("+12!text", "change $file +12 text")]
    [InlineData("+12! 20", "change $file +12 20")]
    [InlineData("+4-6! text", "change $file +4-6 text")]
    [InlineData("+12= old new", "lines $file 12 replace old new")]
    [InlineData("+12=old \"new text\"", "lines $file 12 replace old \"new text\"")]
    [InlineData("+4-6= -x a+ b", "lines $file 4-6 replace -x a+ b")]
    [InlineData("+12> (Friday)", "lines $file 12 end (Friday)")]
    [InlineData("+12>\", and more\"", "lines $file 12 end \", and more\"")]
    [InlineData("+4-6> text", "lines $file 4-6 end text")]
    [InlineData("+12< - [ ]", "lines $file 12 start - [ ]")]
    [InlineData("+4-6< >", "lines $file 4-6 start >")]
    [InlineData("+12#", "words $file +12")]
    [InlineData("+12 > a quote", "insert $file +12 > a quote")]
    [InlineData("+12 # A heading", "insert $file +12 # A heading")]
    [InlineData("+12/storm", "words $file +12 /storm")]
    [InlineData("+12/ few com*", "words $file +12 /few com*")]
    [InlineData("+12/", "words $file +12 /")]
    [InlineData("+12! !", "change $file +12 !")]
    [InlineData("+12= $pair", "lines $file 12 replace $pair")]
    [InlineData("+12\ttext", "insert $file +12 text")]
    public void ALineThatStartsWithPlusAndANumber_IsACommandOnThatLine(string typed, string run)
    {
        Assert.Equal(run, PlusCommand.Of(typed)!.Value.Command);
        Assert.Equal(PlusCommand.Slip.None, PlusCommand.Of(typed)!.Value.Slip);
    }

    [Theory]
    [InlineData("+1 for the plan", true)]
    [InlineData("+1! text", true)]
    [InlineData("+1= one two", true)]
    [InlineData("+1> text", true)]
    [InlineData("+.< text", true)]
    [InlineData("+1 20", true)]
    [InlineData("+1!", false)]
    [InlineData("+1", false)]
    [InlineData("+1/text", false)]
    [InlineData("+1#", false)]
    [InlineData("open a.md", false)]
    public void HasText_IsALineThatWouldChangeTheFile(string line, bool expected) => Assert.Equal(expected, PlusCommand.HasText(line));

    [Theory]
    [InlineData("+0", nameof(PlusCommand.Slip.NotLines))]
    [InlineData("+6-4! text", nameof(PlusCommand.Slip.NotLines))]
    [InlineData("+99999999999 text", nameof(PlusCommand.Slip.NotLines))]
    [InlineData("+4-6 text", nameof(PlusCommand.Slip.OneLine))]
    [InlineData("+4-6/text", nameof(PlusCommand.Slip.OneLine))]
    [InlineData("+12!", nameof(PlusCommand.Slip.NoText))]
    [InlineData("+12=", nameof(PlusCommand.Slip.NoTexts))]
    [InlineData("+12= old", nameof(PlusCommand.Slip.NoTexts))]
    [InlineData("+12 20", nameof(PlusCommand.Slip.Number))]
    [InlineData("+12>", nameof(PlusCommand.Slip.NoTextAdded))]
    [InlineData("+12< ", nameof(PlusCommand.Slip.NoTextAdded))]
    [InlineData("+.>", nameof(PlusCommand.Slip.NoTextAdded))]
    [InlineData("+12# A heading", nameof(PlusCommand.Slip.NoHeading))]
    [InlineData("+4-6#", nameof(PlusCommand.Slip.OneLine))]
    [InlineData("+. 20", nameof(PlusCommand.Slip.Number))]
    [InlineData("+12 < text", nameof(PlusCommand.Slip.Blank))]
    [InlineData("+12!<x", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12!/x", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12!>x", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12!#x", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12!!", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12!= old new", nameof(PlusCommand.Slip.TwoSigns))]
    [InlineData("+12 !\ttext", nameof(PlusCommand.Slip.Blank))]
    [InlineData("+12 ! text", nameof(PlusCommand.Slip.Blank))]
    [InlineData("+12 = old new", nameof(PlusCommand.Slip.Blank))]
    [InlineData("+12 /text", nameof(PlusCommand.Slip.Blank))]
    public void ASlip_IsNotRun(string typed, string slip)
    {
        Assert.Equal(slip, PlusCommand.Of(typed)!.Value.Slip.ToString());
        Assert.Empty(PlusCommand.Of(typed)!.Value.Command);
    }

    [Theory]
    [InlineData("+")]
    [InlineData("++")]
    [InlineData("+ 12")]
    [InlineData("+12th of May")]
    [InlineData("+12,14")]
    [InlineData("+12-")]
    [InlineData("+=2")]
    [InlineData("+..")]
    [InlineData("+.5")]
    [InlineData("+.-6")]
    [InlineData("+12>> $notes")]
    [InlineData("+12<< text")]
    [InlineData("12 text")]
    [InlineData("a +12 text")]
    public void AnotherLine_IsNotTakenForOne(string typed) => Assert.Null(PlusCommand.Of(typed));
}
