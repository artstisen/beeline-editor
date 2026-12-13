namespace Beeline;

/// <summary>
/// A group of rows of help under a heading ("Print", "Looking into files"): help numbers the groups, and shows one
/// by number (help short 5, help commands 2)
/// </summary>
internal sealed record HelpGroup(string Heading, IReadOnlyList<HelpRow> Rows);
