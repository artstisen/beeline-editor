// Taken from Blyant 1.6.3 (Blyant/Format/Core/LineMap.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Core/LineMap.cs).
namespace Beeline.Format.Core;

/// <summary>Maps offsets in a text to 1-based line numbers.</summary>
internal sealed class LineMap
{
    private readonly List<int> _lineStarts = [0];

    public LineMap(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            if (c is '\n' or '\r' or '\f') _lineStarts.Add(i + 1);
        }
    }

    /// <summary>The line of an offset in the text.</summary>
    public int LineOf(int offset)
    {
        var index = _lineStarts.BinarySearch(offset);
        return (index < 0 ? ~index - 1 : index) + 1;
    }
}
