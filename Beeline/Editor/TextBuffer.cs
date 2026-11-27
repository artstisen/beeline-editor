namespace Beeline;

/// <summary>
/// Text as the shell works on it: lines that end in "\n", whatever line endings the file has (TextFile keeps those,
/// to write the file with them)
/// </summary>
internal static class TextBuffer
{
    internal const char NewLine = '\n';

    /// <summary>
    /// The text with its line endings made "\n" ("\r\n" and a lone "\r" too)
    /// </summary>
    internal static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return text.Contains('\r') ? text.Replace("\r\n", "\n").Replace('\r', NewLine) : text;
    }
}
