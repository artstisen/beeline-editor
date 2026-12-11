using AsciiCanvas;

namespace Beeline.Tests;

[Collection("Static state")]
public class MonochromeTests
{
    [Fact]
    public void Tinted_KeepsTheBrightness_AndTakesTheTone()
    {
        // White is the color of the tone, black stays black, and a darker color a darker shade of the same tone
        Assert.Equal(Monochrome.Tones.Single(tone => tone.Name == "orange").Color, Monochrome.Tinted(0xFFFFFF, "orange"));
        Assert.Equal(0x000000u, Monochrome.Tinted(0x000000, "orange"));
        var gray = Monochrome.Tinted(0x808080, "blue");
        Assert.True(Brightness(gray) < Brightness(Monochrome.Tones.Single(tone => tone.Name == "blue").Color));
        Assert.True((gray & 0xFF) > (gray >> 16 & 0xFF), "blue more than red");
        // (green is seen as brighter than blue, so in one tone it is the brighter shade)
        Assert.True(Brightness(Monochrome.Tinted(0x00FF00, "green")) > Brightness(Monochrome.Tinted(0x0000FF, "green")));
        // Off: as it is
        Assert.Equal(0x123456u, Monochrome.Tinted(0x123456, Monochrome.Off));
    }

    [Fact]
    public void Applied_TintsEveryColorOfThePalette_KeepsItWhenOff_AndGivesTheSamePaletteForTheSameSettings()
    {
        var palette = ColorSchemes.Parse("dracula").Palette;

        var tinted = Monochrome.Applied(palette, "purple");

        Assert.Same(palette, Monochrome.Applied(palette, Monochrome.Off));
        Assert.Same(tinted, Monochrome.Applied(palette, "purple"));
        Assert.All(Enumerable.Range(0, 256), i => Assert.Equal(Monochrome.Tinted(palette[i], "purple"), tinted[i]));
        Assert.Equal(Monochrome.Tinted(palette.DefaultBackground, "purple"), tinted.DefaultBackground);
        Assert.Equal(Monochrome.Tinted(palette.DefaultForeground, "purple"), tinted.DefaultForeground);
    }

    [Fact]
    public void TheSetting_IsOffUnlessSet_TakesTheTones_AndTheWindowAndTheTextureFollowIt()
    {
        Assert.Equal(Monochrome.Off, Monochrome.Parse(null));
        Assert.Equal("green", Monochrome.Parse(" Green "));
        Assert.Equal(Monochrome.Off, Monochrome.Parse("pink"));
        Assert.Equal(["off", "blue", "green", "orange", "purple"], Monochrome.Values);
        using var canvas = new CellCanvas(40, 6);
        using var window = new SplitWindow(canvas);
        var (tone, on) = (Monochrome.Tone, WindowTexture.On);
        try
        {
            (Monochrome.Tone, WindowTexture.On) = (Monochrome.Off, true);
            var plain = WindowTexture.Current()!.Tint;
            Monochrome.Tone = "green";
            window.ApplySettings();
            Assert.Equal(Monochrome.Tinted(ColorSchemes.Current.Palette[2]), canvas.Palette[2]);
            Assert.Equal(Monochrome.Tinted(plain), WindowTexture.Current()!.Tint);
            Monochrome.Tone = Monochrome.Off;
            window.ApplySettings();
            Assert.Same(ColorSchemes.Current.Palette, canvas.Palette);
        }
        finally
        {
            (Monochrome.Tone, WindowTexture.On) = (tone, on);
        }
    }

    private static double Brightness(uint rgb) =>
        0.2126 * (rgb >> 16 & 0xFF) + 0.7152 * (rgb >> 8 & 0xFF) + 0.0722 * (rgb & 0xFF);
}
