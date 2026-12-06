// Taken from Blyant 1.6.3 (Blyant/Format/Core/Texts.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Core/Texts.cs).
// English: its messages are technical, and shown inside a translated sentence
namespace Beeline.Format.Core;

/// <summary>What the messages of the checks share: a text quoted in a message.</summary>
internal static class Texts
{
    /// <summary>
    /// The text cut to at most <paramref name="max"/> characters, with "…" after it when it was longer. A character of two
    /// UTF-16 units (an emoji) is not cut in two: the cut is made before it
    /// </summary>
    public static string Shorten(string text, int max)
    {
        if (text.Length <= max) return text;
        var end = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
        return text[..end] + "…";
    }
}
