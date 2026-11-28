namespace Beeline;

/// <summary>
/// The bar beside the lines of a peek: as long as the file, with a thumb where the lines shown are in it, as a scroll bar.
/// Drawn by the window (setting "peekbar"); the text of a peek has no bar in it
/// </summary>
internal static class PeekBar
{
    internal const char Track = '│';
    internal const char Thumb = '┃';

    // Fewer rows than these have no room for a thumb between the ends
    private const int LeastRows = 3;

    /// <summary>
    /// The bar of a peek, a char for each row: the thumb as large a part of it as the lines shown are of the file. It is
    /// at the top only when the first line is shown, and at the bottom only when the last is. Empty when the whole file
    /// is shown, or there are too few rows
    /// </summary>
    /// <param name="rows">The rows the lines shown take</param>
    /// <param name="first">The first line shown</param>
    /// <param name="last">The last line shown</param>
    /// <param name="count">The lines of the file</param>
    /// <param name="below">There is more of the file below (also when the last line shown is cut)</param>
    internal static string Of(int rows, int first, int last, int count, bool below)
    {
        if (rows < LeastRows || (first == 1 && !below)) return string.Empty;
        // (a row of the track is left at each end that is not reached)
        var most = rows - (first > 1 ? 1 : 0) - (below ? 1 : 0);
        var size = Math.Clamp((int)Math.Round((double)rows * (last - first + 1) / count), 1, most);
        var top = first == 1 ? 0
            : !below ? rows - size
            : Math.Clamp((int)Math.Round((double)rows * (first - 1) / count), 1, rows - size - 1);
        return new string(Track, top) + new string(Thumb, size) + new string(Track, rows - top - size);
    }
}
