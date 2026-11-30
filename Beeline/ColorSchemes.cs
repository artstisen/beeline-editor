using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The colors of the window (setting "colorscheme"): the 16 colors, the background and the text, the mark of a line found
/// and the color of the frame drawn in the cells. A cell keeps the number of a color, so a scheme changed shows in all the
/// text, also that shown before. The schemes other than classic follow the color schemes of these names (credited in the
/// guide to the settings file and in THIRD-PARTY-NOTICES.txt), with some colors made lighter or other, so the gray text is
/// seen well and the colors Beeline uses side by side are told apart (ColorSchemeTests)
/// </summary>
internal static class ColorSchemes
{
    internal const string Default = "classic";

    // The color of the palette the mark of a line found has (one of the 256: none of the 16 is used for it alone)
    internal const int MarkIndex = 201;

    /// <summary>
    /// A scheme: its palette, the color of the frame, and the strongest texture behind its text
    /// </summary>
    internal sealed record Scheme(string Name, ColorPalette Palette, CellColor Frame, int MaxTexture)
    {
        internal Scheme(string name, uint text, uint background, uint[] colors, uint mark, CellColor frame, int maxTexture)
            : this(name, new ColorPalette(colors, text, background).With(MarkIndex, mark), frame, maxTexture)
        {
        }
    }

    // The colors in the order of the palette: black, red, green, yellow, blue, magenta, cyan, white, then the bright ones.
    // Beeline uses: green for code, yellow for the thumb of the bar, bright black for gray text and lines, bright red,
    // bright green for what is typed, bright yellow, bright blue, bright magenta, bright cyan, and black on a color
    internal static readonly IReadOnlyList<Scheme> All =
    [
        new(Default, ColorPalette.Campbell, CellColor.BrightBlack, CanvasTexture.MaxStrength),
        // (the frame purple)
        new("dracula", 0xF8F8F2, 0x282A36,
            [
                0x21222C, 0xFF5555, 0x3CCB65, 0xFFB86C, 0xBD93F9, 0xFF79C6, 0x8BE9FD, 0xF8F8F2,
                0x8390BD, 0xFF6E6E, 0x50FA7B, 0xF1FA8C, 0xBD93F9, 0xFF79C6, 0x8BE9FD, 0xFFFFFF
            ], 0xFF4FB8, CellColor.BrightBlue, 6),
        // (the frame blue)
        new("tokyonight", 0xC0CAF5, 0x1A1B26,
            [
                0x15161E, 0xF7768E, 0x41A6B5, 0xFF9E64, 0x7AA2F7, 0xBB9AF7, 0x7DCFFF, 0xA9B1D6,
                0x7580AD, 0xF7768E, 0x9ECE6A, 0xE0AF68, 0x7AA2F7, 0xBB9AF7, 0x7DCFFF, 0xC0CAF5
            ], 0xFF5FA2, CellColor.BrightBlue, 6),
        // (the frame in the light blue of the frost)
        new("nord", 0xD8DEE9, 0x2E3440,
            [
                0x242933, 0xBF616A, 0x8FBCBB, 0xD08770, 0x5E81AC, 0xB48EAD, 0x88C0D0, 0xE5E9F0,
                0x8F9BB3, 0xD57780, 0xA3BE8C, 0xEBCB8B, 0x81A1C1, 0xC6A0BF, 0x88C0D0, 0xECEFF4
            ], 0xE8A2D8, CellColor.BrightCyan, 5),
        new("monokai", 0xFDFFF1, 0x272822,
            [
                0x1E1F1C, 0xF92672, 0x7FB82F, 0xFD971F, 0x66A9EF, 0xAE81FF, 0x66D9EF, 0xFDFFF1,
                0x918E7C, 0xFF5C93, 0xA6E22E, 0xE6DB74, 0x66A9EF, 0xAE81FF, 0x66D9EF, 0xFFFFFF
            ], 0xFF4488, CellColor.BrightBlack, 6),
        // (the frame orange)
        new("ayu", 0xBFBDB6, 0x0B0E14,
            [
                0x11151C, 0xEA6C73, 0x5FB84A, 0xFF8F40, 0x53BDFA, 0xCDA1FA, 0x90E1C6, 0xC7C7C7,
                0x787B80, 0xF07178, 0xAAD94C, 0xFFB454, 0x59C2FF, 0xD2A6FF, 0x95E6CB, 0xFFFFFF
            ], 0xFF6AC1, CellColor.Yellow, 6)
    ];

    /// <summary>
    /// The scheme of the setting
    /// </summary>
    internal static Scheme Current { get; set; } = All[0];

    /// <summary>
    /// The scheme Beeline starts with
    /// </summary>
    internal static void SetDefaults() => Current = Parse(Default);

    /// <summary>
    /// The scheme of a setting: the one of that name, or else classic
    /// </summary>
    internal static Scheme Parse(string? value)
    {
        var name = Tools.TrimToLower(value ?? string.Empty);
        return All.FirstOrDefault(scheme => scheme.Name == name) ?? All[0];
    }
}
