namespace Beeline;

/// <summary>
/// The commands of the shell. The table is what Tab completes from on the command line and what the log knows as
/// commands.
/// A command that is added, renamed or removed where the commands are run must be changed here as well:
/// the tests compare the table with the code that runs the commands (CommandTests).
/// </summary>
internal static class Commands
{
    // The commands that are completed to, in alphabetical order
    private static readonly string[] Offered =
        [.. ("pwd ls cd up home data protect open peek find new buffer write drop mkdir rename copy move delete info convert insert input blank change get replace shift shift! lines words word trim trim! set preset reset reload reg clip history " +
         "recent hotlist tag tags log clear status version about again undo redo changes run echo calc forget path name file line help exit quit")
        .Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];

    // With the short forms that are not offered
    private static readonly HashSet<string> Known =
        new(Offered.Concat("hist rec hot h q del cls a i c g p pb ps pr e w & + ++ - -- . / ? j jj k kk gg G".Split(' ')), StringComparer.Ordinal);

    /// <summary>
    /// The commands that Tab completes to, in alphabetical order (without the short forms)
    /// </summary>
    internal static IReadOnlyList<string> Names() => Offered;

    /// <summary>
    /// All the commands, with the short forms
    /// </summary>
    internal static IReadOnlyCollection<string> All() => Known;

    /// <summary>
    /// True if the name is a command (or the short form of one)
    /// </summary>
    internal static bool IsKnown(string name) => Known.Contains(name);
}
