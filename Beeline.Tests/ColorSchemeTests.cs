using AsciiCanvas;

namespace Beeline.Tests;

[Collection("Static state")]
public class ColorSchemeTests
{
    // The colors Beeline shows text in, beside the text itself
    private static readonly CellColor[] Used =
    [
        CellColor.Green, CellColor.Yellow, CellColor.BrightBlack, CellColor.BrightRed, CellColor.BrightGreen,
        CellColor.BrightYellow, CellColor.BrightBlue, CellColor.BrightMagenta, CellColor.BrightCyan, CellColor.BrightWhite,
        CellColor.FromIndex(ColorSchemes.MarkIndex)
    ];

    public static TheoryData<string> Names => [.. ColorSchemes.All.Select(scheme => scheme.Name)];

    // (classic has the colors of Windows Terminal as they are: its bright magenta is darker)
    public static TheoryData<string> Others => [.. ColorSchemes.All.Skip(1).Select(scheme => scheme.Name)];

    // The contrast of two colors as WCAG measures it, 1 to 21
    private static double Contrast(uint one, uint other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(uint color)
    {
        double Part(int shift)
        {
            var value = ((color >> shift) & 0xFF) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Part(16)) + (0.7152 * Part(8)) + (0.0722 * Part(0));
    }

    [Theory]
    [MemberData(nameof(Others))]
    public void EveryColor_IsSeenOnTheBackground(string name)
    {
        var palette = ColorSchemes.Parse(name).Palette;
        foreach (var color in Used)
        {
            var contrast = Contrast(palette.Resolve(color, true), palette.DefaultBackground);
            Assert.True(contrast >= 4, name + " " + color.Index + ": " + contrast);
        }

        Assert.True(Contrast(palette.DefaultForeground, palette.DefaultBackground) >= 8, name);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheTexture_LeavesTheTextReadable(string name)
    {
        var scheme = ColorSchemes.Parse(name);
        var texture = new CanvasTexture { Tint = 0xFFFFFF, Strength = scheme.MaxTexture };
        // (at the right edge, in white, the strongest)
        var background = texture.ColorOf(scheme.MaxTexture, scheme.Palette.DefaultBackground);
        var contrast = Contrast(scheme.Palette.DefaultForeground, background);
        Assert.True(contrast >= 4.3, name + ": " + contrast);
    }

    [Theory]
    [MemberData(nameof(Others))]
    public void TheMode_IsReadOnItsColor(string name)
    {
        var palette = ColorSchemes.Parse(name).Palette;
        foreach (var color in CursorColors.Colors.Values)
        {
            var contrast = Contrast(palette.Resolve(color, true), palette.Resolve(CellColor.Black, true));
            Assert.True(contrast >= 4, name + " " + color.Index + ": " + contrast);
        }
    }

    // The colors that stand side by side are told apart
    [Theory]
    [MemberData(nameof(Names))]
    public void Colors_ThatStandTogether_AreToldApart(string name)
    {
        var palette = ColorSchemes.Parse(name).Palette;
        var mark = CellColor.FromIndex(ColorSchemes.MarkIndex);
        foreach (var (one, other) in ((CellColor, CellColor)[])
                 [
                     // (code and what is typed; the thumb of the bar and the bar; errors and the thumb; the mark of a line
                     // found, the gray one, and the numbers of words)
                     (CellColor.Green, CellColor.BrightGreen), (CellColor.Yellow, CellColor.BrightBlack),
                     (CellColor.Yellow, CellColor.BrightYellow), (mark, CellColor.BrightBlack), (mark, CellColor.BrightCyan),
                     (CellColor.BrightRed, CellColor.BrightYellow), (CellColor.BrightBlue, CellColor.BrightRed)
                 ])
        {
            var (a, b) = (palette.Resolve(one, true), palette.Resolve(other, true));
            double Part(int shift) => Math.Pow((double)((a >> shift) & 0xFF) - ((b >> shift) & 0xFF), 2);
            var distance = Math.Sqrt(Part(16) + Part(8) + Part(0));
            Assert.True(distance >= 35, name + " " + one.Index + " " + other.Index + ": " + distance);
        }
    }

    [Fact]
    public void Parse_TakesTheNames_AndGivesClassicForAnother()
    {
        Assert.Equal(["classic", "dracula", "tokyonight", "nord", "monokai", "ayu"], ColorSchemes.All.Select(scheme => scheme.Name));
        Assert.Equal("nord", ColorSchemes.Parse(" Nord ").Name);
        Assert.Equal("classic", ColorSchemes.Parse("pink").Name);
        Assert.Equal("classic", ColorSchemes.Parse(null).Name);
        Assert.Same(ColorPalette.Campbell, ColorSchemes.All[0].Palette);
    }

    [Fact]
    public void TheFrame_HasTheColorOfTheScheme()
    {
        Assert.Equal(CellColor.BrightBlue, SplitWindow.FrameOf("canvas", "box", ColorSchemes.Parse("dracula"))!.LineStyle.Foreground);
        Assert.Equal(CellColor.BrightBlack, SplitWindow.FrameOf("canvas", "box", ColorSchemes.Parse("classic"))!.LineStyle.Foreground);
        Assert.Null(SplitWindow.FrameOf("system", "box", ColorSchemes.Parse("dracula")));
    }

    [Fact]
    public void TheWindow_GetsTheScheme_AndTheTextureItCanHave()
    {
        using var canvas = new CellCanvas(60, 12);
        using var window = new SplitWindow(canvas);
        try
        {
            ColorSchemes.Current = ColorSchemes.Parse("nord");
            (WindowTexture.On, WindowTexture.Strength) = (true, 8);
            window.ApplySettings();
            Assert.Same(ColorSchemes.Current.Palette, canvas.Palette);
            Assert.Equal(5, canvas.Texture!.Strength);
            WindowTexture.Strength = 2;
            window.ApplySettings();
            Assert.Equal(1, canvas.Texture!.Strength);
        }
        finally
        {
            ColorSchemes.Current = ColorSchemes.All[0];
            WindowTexture.SetDefaults();
        }
    }
}
