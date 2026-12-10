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

    internal const string DefaultBar = "full";

    /// <summary>
    /// The shapes the cursor of Insert mode can have (setting "cursorbar"): the full cell (a block, as in Normal mode), a
    /// thin bar, a thick bar, or a line along the bottom of the cell
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, CursorShape> Bars = new Dictionary<string, CursorShape>
    {
        ["full"] = CursorShape.Block,
        ["thin"] = CursorShape.Bar,
        ["thick"] = CursorShape.ThickBar,
        ["underline"] = CursorShape.Underline
    };

    /// <summary>
    /// Whether the cursor blinks (setting "cursorblink", on unless turned off): off, it stays lit
    /// </summary>
    internal static bool Blink { get; set; } = true;

    /// <summary>
    /// The shape of the cursor in Insert mode, with the keys of Vim (setting "cursorbar": thin, thick, underline or full)
    /// </summary>
    internal static string Bar { get; set; } = DefaultBar;

    /// <summary>
    /// The shape of a setting: thin, thick, underline or full, or else the default
    /// </summary>
    internal static string ParseBar(string? value) =>
        Tools.OneOf(value, Bars.Keys, DefaultBar);

    internal static void SetDefaults()
    {
        Blink = true;
        Bar = DefaultBar;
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
