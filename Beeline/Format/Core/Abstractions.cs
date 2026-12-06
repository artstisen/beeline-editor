// Taken from Blyant 1.6.3 (Blyant/Format/Core/Abstractions.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Core/Abstractions.cs).
namespace Beeline.Format.Core;

/// <summary>The kinds of documents that can be formatted.</summary>
internal enum DocumentKind
{
    Unknown,
    Html,
    Css,

    /// <summary>XML files (.xml), sitemaps and feeds among them, and SVG files (.svg), which are XML.</summary>
    Xml,
}

/// <summary>A document to format.</summary>
/// <param name="Content">The full text of the document.</param>
internal sealed record SourceDocument(string Content)
{
    public static DocumentKind DetectKind(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" or ".htm" => DocumentKind.Html,
            ".css" => DocumentKind.Css,
            // (XHTML is XML: checked for well-formedness, not by the rules of HTML's syntax)
            ".xml" or ".svg" or ".rss" or ".atom" or ".xhtml" => DocumentKind.Xml,
            _ => DocumentKind.Unknown,
        };

    /// <summary>
    /// The line ending the document mostly uses: CRLF, LF or CR (old Mac files). A tie goes to CRLF, then LF; a
    /// document without line breaks gets LF
    /// </summary>
    public string DetectNewLine()
    {
        int crlf = 0, lf = 0, cr = 0;
        for (var i = 0; i < Content.Length; i++)
        {
            if (Content[i] == '\n')
            {
                lf++;
            }
            else if (Content[i] == '\r')
            {
                if (i + 1 < Content.Length && Content[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
        }

        if (crlf > 0 && crlf >= lf && crlf >= cr) return "\r\n";
        return cr > lf ? "\r" : "\n";
    }
}

/// <summary>Options shared by all formatters.</summary>
internal sealed record FormatOptions
{
    /// <summary>One level of indent: two spaces.</summary>
    public const string IndentUnit = "  ";

    /// <summary>Elements whose content fits within this width are kept on one line (HTML).</summary>
    public const int LineWidth = 100;

    /// <summary>Line ending to write. Null keeps the line ending the document already uses.</summary>
    public string? NewLine { get; init; }
}

/// <summary>Re-indents and normalises the layout of a document without changing its meaning.</summary>
internal interface IFormatter
{
    /// <exception cref="FormatRefusal">The document has errors that make formatting unsafe.</exception>
    string Format(SourceDocument document, FormatOptions options);
}
