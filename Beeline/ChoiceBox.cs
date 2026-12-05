namespace Beeline;

/// <summary>
/// The questions of Beeline (before something is done: deleting a file ...): asked on lines by the shell that runs
/// (Shell.Current). Without a shell (only while Beeline starts) a question gets the safe answer (no)
/// </summary>
internal static class ChoiceBox
{
    /// <summary>
    /// Ask yes or no
    /// </summary>
    /// <param name="caption">What the question is about</param>
    /// <param name="question">The question</param>
    /// <param name="note">Shown below the question (can be empty)</param>
    /// <param name="warning">True for something that cannot be undone: No is the answer when nothing is typed</param>
    /// <returns>True for yes</returns>
    internal static bool Confirm(string caption, string question, string note, bool warning)
    {
        return Answered(Pick(caption, question, note, [DialogText.ChoiceYes, DialogText.ChoiceNo],
            ["Y", "N"], warning ? 1 : 0) == 0);
    }

    /// <summary>
    /// Ask before deleting files, so that text typed by mistake cannot answer yes: only the word for yes typed in
    /// full does
    /// </summary>
    /// <returns>True for yes</returns>
    internal static bool ConfirmGuarded(string caption, string question, string note)
    {
        return Answered(Pick(caption, question, note, [DialogText.ChoiceYes, DialogText.ChoiceNo],
            [string.Empty, string.Empty], 1, true) == 0);
    }

    // A no is counted by the shell that asked, so a short program stops at it (Shell.Declined)
    private static bool Answered(bool yes)
    {
        if (!yes && Shell.Current is { } shell) shell.CountDeclined();
        return yes;
    }

    /// <summary>
    /// Pick one of a few choices
    /// </summary>
    /// <param name="caption">What the question is about</param>
    /// <param name="question">The question</param>
    /// <param name="note">Shown below the question (can be empty)</param>
    /// <param name="choices">The answers</param>
    /// <param name="keys">The key of each answer (empty: its number)</param>
    /// <param name="selected">The answer taken when nothing is typed</param>
    /// <param name="guarded">Only the first choice typed in full picks it</param>
    /// <returns>The number of the choice, or -1 for none</returns>
    internal static int Pick(string caption, string question, string note, IReadOnlyList<string> choices,
        IReadOnlyList<string> keys, int selected, bool guarded = false)
    {
        return Shell.Current is { } shell ? shell.Pick(caption, question, note, choices, keys, selected, guarded) : -1;
    }

}
