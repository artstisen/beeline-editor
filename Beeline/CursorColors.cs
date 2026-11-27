using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The colors of the cursor of the window (settings "cursornormal" and "cursorinsert"): the block in Normal and Visual
/// mode, and the bar in Insert mode (also the block of the keys of a terminal, setting "editmode" plain). The label of
/// the mode at the start of the info line has the same color. Only in the settings file, or with "set"
/// </summary>
internal static class CursorColors
{
    internal const string DefaultNormal = "blue";
    internal const string DefaultInsert = "green";

    /// <summary>
    /// The colors a cursor can have, by the name of the settings
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, CellColor> Colors = new Dictionary<string, CellColor>
    {
        ["blue"] = CellColor.BrightBlue,
        ["green"] = CellColor.BrightGreen,
        ["cyan"] = CellColor.BrightCyan,
        ["yellow"] = CellColor.BrightYellow,
        ["magenta"] = CellColor.BrightMagenta,
        ["red"] = CellColor.BrightRed,
        ["white"] = CellColor.BrightWhite,
        ["gray"] = CellColor.White
    };

    /// <summary>
    /// The color of the cursor in Normal and Visual mode
    /// </summary>
    internal static string Normal { get; set; } = DefaultNormal;

    /// <summary>
    /// The color of the cursor in Insert mode, and of the cursor without the keys of Vim
    /// </summary>
    internal static string Insert { get; set; } = DefaultInsert;

    internal static void SetDefaults()
    {
        Normal = DefaultNormal;
        Insert = DefaultInsert;
    }

    /// <summary>
    /// The color of a setting: one of the names of Colors, or the default given
    /// </summary>
    internal static string Parse(string value, string fallback)
    {
        var name = Tools.TrimToLower(value);
        return Colors.ContainsKey(name) ? name : fallback;
    }
}
