using AsciiCanvas;

namespace Beeline;

/// <summary>
/// The window in one color tone (setting "monochrome": off, blue, green, orange or purple): every color of the scheme
/// (colorscheme) and of the texture keeps its brightness and takes the tone, so the dark background stays dark and the
/// bright text is the brightest of the tone. Colors that differ only in hue come out alike; those that differ in
/// brightness stay apart. Only the colors given to the window change: the text and what a command writes stay the same
/// </summary>
internal static class Monochrome
{
    internal const string Off = "off";

    /// <summary>
    /// The tones, as the brightest color of each (the color of white text)
    /// </summary>
    internal static readonly IReadOnlyList<(string Name, uint Color)> Tones =
    [
        ("blue", 0x8CC4FF),
        ("green", 0x7DFF9B),
        ("orange", 0xFFB45C),
        ("purple", 0xCDA6FF)
    ];

    // The brightest color of a tone, or null for none (off)
    private static uint? TopOf(string tone) => Tones.FirstOrDefault(each => each.Name == tone) is { Name: not null } found ? found.Color : null;

    /// <summary>
    /// The tone of the setting: "off", or one of Tones
    /// </summary>
    internal static string Tone { get; set; } = Off;

    /// <summary>
    /// The values the setting takes: off and the tones
    /// </summary>
    internal static IReadOnlyList<string> Values => [Off, .. Tones.Select(tone => tone.Name)];

    /// <summary>
    /// The tone of a setting: off or one of the tones, or else off
    /// </summary>
    internal static string Parse(string? value) => Tools.OneOf(value, Values, Off);

    // The palette tinted last, and what it was made from: the window gets the same palette at each prompt, so it is
    // not drawn again for nothing
    private static (ColorPalette From, string Tone, ColorPalette Tinted)? _last;

    /// <summary>
    /// The palette the window shows: the palette of the scheme, in the tone of the setting (as it is with off)
    /// </summary>
    internal static ColorPalette Applied(ColorPalette palette, string? tone = null)
    {
        tone ??= Tone;
        if (TopOf(tone) is null) return palette;
        if (_last is { } last && ReferenceEquals(last.From, palette) && last.Tone == tone) return last.Tinted;
        var standard = new uint[16];
        for (var i = 0; i < standard.Length; i++) standard[i] = Tinted(palette[i], tone);
        var tinted = new ColorPalette(standard, Tinted(palette.DefaultForeground, tone), Tinted(palette.DefaultBackground, tone));
        // (the cube, the grays and the mark of a line found: the other 240)
        for (var i = standard.Length; i < 256; i++) tinted = tinted.With(i, Tinted(palette[i], tone));
        _last = (palette, tone, tinted);
        return tinted;
    }

    /// <summary>
    /// A color (0xRRGGBB) in the tone of the setting: its brightness times the color of the tone (as it is with off)
    /// </summary>
    internal static uint Tinted(uint color, string? tone = null)
    {
        tone ??= Tone;
        if (TopOf(tone) is not { } top) return color;
        // (the brightness as the eye sees it: green bright, blue dark)
        var brightness = (0.2126 * Channel(color, 16) + 0.7152 * Channel(color, 8) + 0.0722 * Channel(color, 0)) / 255;
        return Scaled(top, 16, brightness) << 16 | Scaled(top, 8, brightness) << 8 | Scaled(top, 0, brightness);

        static double Channel(uint rgb, int shift) => (rgb >> shift) & 0xFF;
        static uint Scaled(uint rgb, int shift, double by) => (uint)Math.Clamp(Math.Round(Channel(rgb, shift) * by), 0, 255);
    }
}
