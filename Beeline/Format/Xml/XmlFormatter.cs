// Taken from Blyant 1.6.3 (Blyant/Format/Xml/XmlFormatter.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Xml/XmlFormatter.cs).
// English: its messages are technical, and shown inside a translated sentence
using System.Text;
using Beeline.Format.Core;

namespace Beeline.Format.Xml;

/// <summary>
/// XML formatter. Elements whose content is only elements (and comments and processing instructions) get their
/// children on lines of their own, indented: only whitespace between elements changes. Kept exactly as written: an
/// element with text in it (a "loc", a "title", mixed content) or with only whitespace in it, everything under
/// xml:space="preserve", SVG text ("text", "tspan", "textPath"), and XHTML (an element that declares the XHTML
/// namespace, as Atom's xhtml content), where whitespace between elements shows. Tags are kept as written, apart from
/// runs of whitespace between attributes made one space. Comments, CDATA sections, the XML declaration and the
/// doctype are kept. A file that is not well-formed, or nested deeper than <see cref="MaxDepth"/>, is not formatted.
/// </summary>
internal sealed class XmlFormatter : IFormatter
{
    public bool CanFormat(DocumentKind kind) => kind == DocumentKind.Xml;

    /// <summary>How deep elements may be nested to be formatted (the writing recurses).</summary>
    public const int MaxDepth = 512;

    public string Format(SourceDocument document, FormatOptions options)
    {
        // How deep first: a file nested very deep is refused at once, without the validator reading it (which takes
        // long on such a file). The source reader takes any text, well-formed or not
        var root = XmlSourceReader.Read(document.Content, out var depth);
        if (depth > MaxDepth)
            // English: a technical message, shown inside a translated sentence
            throw new Core.FormatException($"Elements are nested more than {MaxDepth} deep.");

        var errors = XmlValidator.Validate(document.Path, document.Content)
            .FirstOrDefault(d => d.Code == "xml.not-well-formed");
        if (errors is not null)
            // English: a technical message, shown inside a translated sentence
            throw new Core.FormatException($"{errors.Message} (line {errors.Start.Line})");

        var newline = options.NewLine ?? document.DetectNewLine();
        List<string> lines = [];
        WriteChildren(document.Content, root.Children, 0, options.IndentUnit, lines, preserveBlankLines: true);
        return lines.Count == 0 ? string.Empty : string.Join(newline, lines.Select(l => LineBreaks.Normalize(l, newline))) + newline;
    }

    private static void WriteChildren(string source, List<SourceNode> children, int depth, string indentUnit, List<string> lines,
        bool preserveBlankLines)
    {
        var indent = string.Concat(Enumerable.Repeat(indentUnit, depth));
        var blank = false;
        var first = true;
        foreach (var child in children)
        {
            if (child is SourceText { IsWhitespace: true } space)
            {
                // One empty line in the source between two children is kept
                if (preserveBlankLines && !first && LineBreaks.Count(space.Raw) >= 2) blank = true;
                continue;
            }

            if (blank) lines.Add(string.Empty);
            blank = false;
            first = false;

            switch (child)
            {
                case SourceElement element:
                    WriteElement(source, element, depth, indentUnit, lines);
                    break;
                default:
                    lines.Add(indent + child.Raw);
                    break;
            }
        }
    }

    private static void WriteElement(string source, SourceElement element, int depth, string indentUnit, List<string> lines)
    {
        var indent = string.Concat(Enumerable.Repeat(indentUnit, depth));
        var start = NormalizeTag(element.StartTag);
        if (element.SelfClosing)
        {
            lines.Add(indent + start);
            return;
        }

        var elementOnly = !element.KeptAsWritten &&
                          element.Children.Any(c => c is SourceElement) &&
                          element.Children.All(c => c is SourceElement or SourceComment or SourceInstruction || c is SourceText { IsWhitespace: true }) &&
                          !LooksInline(element);
        if (!elementOnly)
        {
            // Text in it (or only whitespace, or text where whitespace between elements shows): kept as written
            lines.Add(indent + start + source[element.ContentStart..element.ContentEnd] + element.EndTag);
            return;
        }

        lines.Add(indent + start);
        WriteChildren(source, element.Children, depth + 1, indentUnit, lines, preserveBlankLines: true);
        lines.Add(indent + element.EndTag);
    }

    /// <summary>
    /// True when the children look like inline markup in a text, where a line break between two of them would show
    /// as a space: two children written next to each other with no whitespace between them, and child elements that
    /// hold text only ("&lt;string&gt;&lt;b&gt;Bold&lt;/b&gt;&lt;i&gt;it&lt;/i&gt;&lt;/string&gt;" of Android, "&lt;para&gt;&lt;emphasis&gt;a&lt;/emphasis&gt;&lt;emphasis&gt;b&lt;/emphasis&gt;&lt;/para&gt;" of
    /// DocBook). Such an element is kept as written. XML does not say whether whitespace matters, so a compact data
    /// element ("&lt;url&gt;&lt;loc&gt;…&lt;/loc&gt;&lt;lastmod&gt;…&lt;/lastmod&gt;&lt;/url&gt;") is kept on its line too: it cannot be told from
    /// markup. An element whose children hold elements ("&lt;urlset&gt;&lt;url&gt;&lt;loc&gt;…") is data, and is formatted
    /// </summary>
    private static bool LooksInline(SourceElement element)
    {
        if (!element.Children.OfType<SourceElement>().All(c => c.Children.All(n => n is not SourceElement))) return false;
        for (var i = 1; i < element.Children.Count; i++)
            if (element.Children[i - 1] is not SourceText && element.Children[i] is not SourceText) return true;
        return false;
    }

    // A tag with runs of whitespace outside the attribute values made one space (and none before ">" or "/>" but the
    // one kept before "/>")
    private static string NormalizeTag(string tag)
    {
        var result = new StringBuilder(tag.Length);
        char? quote = null;
        var space = false;
        foreach (var c in tag)
        {
            if (quote is not null)
            {
                result.Append(c);
                if (c == quote) quote = null;
                continue;
            }

            if (c is ' ' or '\t' or '\n' or '\r')
            {
                space = true;
                continue;
            }

            // (no space is kept before ">"; one before "/>" is kept)
            if (space && c != '>') result.Append(' ');
            space = false;
            if (c is '"' or '\'') quote = c;
            result.Append(c);
        }

        return result.ToString();
    }
}

// A lightweight tree of the XML source, which keeps the source text of every part (as the HTML formatter's)
internal abstract class SourceNode
{
    public string Raw { get; init; } = string.Empty;
}

internal sealed class SourceText : SourceNode
{
    public bool IsWhitespace => Raw.All(c => c is ' ' or '\t' or '\n' or '\r');
}

internal sealed class SourceComment : SourceNode;

/// <summary>A processing instruction or the XML declaration.</summary>
internal sealed class SourceInstruction : SourceNode;

/// <summary>A CDATA section or a doctype.</summary>
internal sealed class SourceVerbatim : SourceNode;

internal sealed class SourceElement : SourceNode
{
    public string StartTag { get; init; } = string.Empty;
    public string EndTag { get; set; } = string.Empty;
    public bool SelfClosing { get; init; }
    /// <summary>The content is kept exactly as written: xml:space="preserve", SVG text, XHTML (and inside them).</summary>
    public bool KeptAsWritten { get; set; }
    public List<SourceNode> Children { get; } = [];
    public int ContentStart { get; init; }
    public int ContentEnd { get; set; }
}

/// <summary>Reads well-formed XML into an <see cref="SourceElement"/> tree with the source text of every part.</summary>
internal static class XmlSourceReader
{
    /// <param name="depth">How deep elements are nested at most.</param>
    public static SourceElement Read(string s, out int depth)
    {
        depth = 0;
        var root = new SourceElement();
        var stack = new Stack<SourceElement>();
        stack.Push(root);
        var i = 0;
        while (i < s.Length)
        {
            var current = stack.Peek();
            if (s[i] != '<')
            {
                var end = s.IndexOf('<', i);
                if (end < 0) end = s.Length;
                current.Children.Add(new SourceText { Raw = s[i..end] });
                i = end;
                continue;
            }

            // (the reader also takes text that is not well-formed, to find how deep it is nested before it is validated:
            // what is never closed runs to the end of the text)
            int close;
            if (At(s, i, "<!--"))
            {
                close = After(s, s.IndexOf("-->", i + 4, StringComparison.Ordinal), 3);
                current.Children.Add(new SourceComment { Raw = s[i..close] });
            }
            else if (At(s, i, "<![CDATA["))
            {
                close = After(s, s.IndexOf("]]>", i, StringComparison.Ordinal), 3);
                current.Children.Add(new SourceVerbatim { Raw = s[i..close] });
            }
            else if (At(s, i, "<?"))
            {
                close = After(s, s.IndexOf("?>", i, StringComparison.Ordinal), 2);
                current.Children.Add(new SourceInstruction { Raw = s[i..close] });
            }
            else if (At(s, i, "<!"))
            {
                close = DoctypeEnd(s, i);
                current.Children.Add(new SourceVerbatim { Raw = s[i..close] });
            }
            else if (At(s, i, "</"))
            {
                close = After(s, s.IndexOf('>', i), 1);
                current.EndTag = s[i..close];
                current.ContentEnd = i;
                if (stack.Count > 1) stack.Pop();
            }
            else
            {
                close = TagEnd(s, i) + 1;
                var tag = s[i..close];
                var selfClosing = tag.EndsWith("/>", StringComparison.Ordinal);
                var element = new SourceElement { StartTag = tag, SelfClosing = selfClosing, ContentStart = close };
                // (xml:space="default" ends a preserve of an element around it)
                var spaceDefault = tag.Contains("xml:space", StringComparison.Ordinal) && !tag.Contains("preserve", StringComparison.Ordinal);
                element.KeptAsWritten = IsKeptAsWritten(tag) || current.KeptAsWritten && !spaceDefault;
                current.Children.Add(element);
                if (!selfClosing) stack.Push(element);
                depth = Math.Max(depth, stack.Count - 1);
            }

            i = close;
        }

        return root;
    }

    private static readonly string[] SvgText = ["text", "tspan", "textPath"];

    // An element whose content is kept exactly as written: xml:space="preserve", SVG text, or one that declares the
    // XHTML namespace (whitespace between elements is shown there)
    private static bool IsKeptAsWritten(string tag)
    {
        if (tag.Contains("xml:space", StringComparison.Ordinal) && tag.Contains("preserve", StringComparison.Ordinal)) return true;
        if (tag.Contains("http://www.w3.org/1999/xhtml", StringComparison.Ordinal)) return true;
        var end = 1;
        while (end < tag.Length && tag[end] is not (' ' or '\t' or '\n' or '\r' or '/' or '>')) end++;
        var name = tag[1..end];
        var colon = name.IndexOf(':');
        return SvgText.Contains(colon < 0 ? name : name[(colon + 1)..], StringComparer.Ordinal);
    }

    // The offset after a mark found (of the length given), or the end of the text when it was not found
    private static int After(string s, int found, int length) => found < 0 ? s.Length : found + length;

    /// <summary>
    /// The offset after the "&gt;" that ends a doctype. A "&gt;" or "]" inside a quoted string (a system id, the value of
    /// an entity), a comment or a processing instruction of the internal subset does not end it
    /// </summary>
    private static int DoctypeEnd(string s, int start)
    {
        var inSubset = false;
        for (var i = start + 2; i < s.Length; i++)
        {
            var c = s[i];
            if (c is '"' or '\'')
            {
                i = After(s, s.IndexOf(c, i + 1), 1) - 1;
            }
            else if (inSubset && At(s, i, "<!--"))
            {
                i = After(s, s.IndexOf("-->", i + 4, StringComparison.Ordinal), 3) - 1;
            }
            else if (inSubset && At(s, i, "<?"))
            {
                i = After(s, s.IndexOf("?>", i + 2, StringComparison.Ordinal), 2) - 1;
            }
            else if (c == '[')
            {
                inSubset = true;
            }
            else if (c == ']')
            {
                inSubset = false;
            }
            else if (c == '>' && !inSubset)
            {
                return i + 1;
            }
        }

        return s.Length;
    }

    private static bool At(string s, int i, string text) => string.CompareOrdinal(s, i, text, 0, text.Length) == 0;

    // The ">" that ends a tag (not one inside a quoted attribute value)
    private static int TagEnd(string s, int start)
    {
        char? quote = null;
        for (var i = start + 1; i < s.Length; i++)
        {
            var c = s[i];
            if (quote is not null)
            {
                if (c == quote) quote = null;
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return i;
            }
        }

        return s.Length - 1;
    }
}
