using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The texture behind the text of the window (settings "texture", "texturecolor", "texturestrength", "texturefade",
/// "texturedither" and "texturerows"): a still pattern in dark shades, strongest at the right edge and fading out to the
/// left. The window paints it behind the cells (AsciiCanvas, CellCanvas.Texture), so what the commands write stays plain
/// text. Only in the settings file, or with "set"
/// </summary>
internal static class WindowTexture
{
    internal const bool DefaultOn = false;
    internal const string DefaultColor = "gray";
    internal const int DefaultStrength = 7;
    internal const int DefaultFade = 60;
    internal const bool DefaultDither = true;
    internal const string DefaultRows = "all";

    /// <summary>
    /// The colors the shades are mixed toward, by the name of the setting "texturecolor"
    /// </summary>
    private static readonly IReadOnlyDictionary<string, uint> Colors = new Dictionary<string, uint>
    {
        ["gray"] = 0xFFFFFF,
        ["green"] = 0x33FF66,
        ["amber"] = 0xFFB000,
        ["blue"] = 0x3399FF,
        ["darkblue"] = 0x3344FF,
        ["purple"] = 0x9955FF,
        ["magenta"] = 0xFF33FF,
        ["pink"] = 0xFF77BB,
        ["red"] = 0xFF3333,
        ["teal"] = 0x22CCBB,
        ["cyan"] = 0x22DDEE,
    };

    /// <summary>
    /// The mixes of two colors, by the name of the setting "texturecolor": the two tints AsciiCanvas mixes in soft patches
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (uint First, uint Second)> Mixes =
        new Dictionary<string, (uint First, uint Second)>
        {
            ["aurora"] = (0x33FF66, 0x9955FF),
            ["ocean"] = (0x3399FF, 0x22CCBB),
            ["sunset"] = (0xFFB000, 0xFF33FF),
            ["ember"] = (0xFF3333, 0xFFB000),
            ["frost"] = (0x22DDEE, 0xFFFFFF),
        };

    /// <summary>
    /// The values of the setting "texturecolor": the colors, then the mixes
    /// </summary>
    internal static IEnumerable<string> Names => Colors.Keys.Concat(Mixes.Keys);

    internal static bool On { get; set; } = DefaultOn;

    internal static string Color { get; set; } = DefaultColor;

    internal static int Strength { get; set; } = DefaultStrength;

    internal static int Fade { get; set; } = DefaultFade;

    internal static bool Dither { get; set; } = DefaultDither;

    /// <summary>
    /// "all": the texture behind all the rows; "upper": behind the upper part only, not behind the line across the window,
    /// the lines under it and the line typed
    /// </summary>
    internal static string Rows { get; set; } = DefaultRows;

    internal static void SetDefaults()
    {
        On = DefaultOn;
        Color = DefaultColor;
        Strength = DefaultStrength;
        Fade = DefaultFade;
        Dither = DefaultDither;
        Rows = DefaultRows;
    }

    /// <summary>
    /// The texture of the settings for the window, or null when it is off
    /// </summary>
    internal static CanvasTexture? Current() => On
        ? new CanvasTexture
        {
            // (in the tone of the setting monochrome, as the colors of the scheme)
            Tint = Monochrome.Tinted(Mixes.TryGetValue(Color, out var mix) ? mix.First : Colors[Color]),
            SecondTint = Mixes.ContainsKey(Color) ? Monochrome.Tinted(mix.Second) : null,
            // (a scheme with a lighter background has a weaker texture, so the text is read as well)
            Strength = Math.Max(1, (int)Math.Round(Strength * ColorSchemes.Current.MaxTexture / (double)CanvasTexture.MaxStrength)),
            Fade = Fade,
            Dither = Dither,
            CoverPinnedRows = Rows == "all"
        }
        : null;

    /// <summary>
    /// The color of a setting: one of the names of Colors or Mixes, or the default
    /// </summary>
    internal static string ParseColor(string value)
    {
        var name = Tools.TrimToLower(value);
        return Colors.ContainsKey(name) || Mixes.ContainsKey(name) ? name : DefaultColor;
    }

    /// <summary>
    /// The rows of a setting: "all" or "upper", or the default
    /// </summary>
    internal static string ParseRows(string value) => Tools.TrimToLower(value) is "upper" ? "upper" : DefaultRows;

    /// <summary>
    /// The strength of a setting: 1 (faint) to 8, or the default
    /// </summary>
    internal static int ParseStrength(string value) =>
        ShellSession.IsNumber(value.Trim(), out var strength) && strength is >= 1 and <= CanvasTexture.MaxStrength
            ? strength
            : DefaultStrength;

    /// <summary>
    /// The fade of a setting: the percent of the width, from the right edge, 10 to 100, or the default
    /// </summary>
    internal static int ParseFade(string value) =>
        ShellSession.IsNumber(value.Trim(), out var fade) && fade is >= 10 and <= 100 ? fade : DefaultFade;
}
