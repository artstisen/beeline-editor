using Beeline.Format.Core;
using Beeline.Format.Css;
using Beeline.Format.Html;
using Beeline.Format.Xml;

namespace Beeline.Tests;

/// <summary>
/// The formatters of HTML, CSS and XML (Beeline/Format, taken from Blyant): what they make of a text, that they
/// change only blank space, and that they refuse a text they cannot format safely
/// </summary>
public class FormatterTests
{
    // What the formatter makes of the text, with lines ending in "\n"
    private static string Formatted(IFormatter formatter, string text, DocumentKind kind) =>
        formatter.Format(new SourceDocument(string.Empty, text, kind), new FormatOptions { NewLine = "\n" });

    private static IFormatter FormatterOf(DocumentKind kind) => kind switch
    {
        DocumentKind.Html => new HtmlFormatter(),
        DocumentKind.Css => new CssFormatter(),
        _ => new XmlFormatter()
    };

    // The text without any blank space
    private static string WithoutBlanks(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    // Longer than the width of a line (100): the text of an element gets lines of its own
    private const string Long = "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore";

    [Fact]
    public void Html_IsIndentedByTwoSpaces_PerLevel()
    {
        var text = "<div><p>One</p><ul><li>a</li><li>b</li></ul></div>\n";
        var expected = "<div>\n" +
                       "  <p>One</p>\n" +
                       "  <ul>\n" +
                       "    <li>a</li>\n" +
                       "    <li>b</li>\n" +
                       "  </ul>\n" +
                       "</div>\n";
        Assert.Equal(expected, Formatted(new HtmlFormatter(), text, DocumentKind.Html));
    }

    [Fact]
    public void Html_TextLongerThanTheLine_GetsLinesOfItsOwn()
    {
        var text = "<div><p>" + Long + "</p></div>\n";
        var expected = "<div>\n" +
                       "  <p>\n" +
                       "    " + Long + "\n" +
                       "  </p>\n" +
                       "</div>\n";
        Assert.Equal(expected, Formatted(new HtmlFormatter(), text, DocumentKind.Html));
    }

    [Fact]
    public void Html_KeepsTheContentOfPreScriptAndStyle_AsWritten_ApartFromTheCssOfStyle()
    {
        var pre = "<pre>  one\n    two  three\n</pre>";
        var script = "<script>if(a){  b();\n      c( 1,2 );}</script>";
        var text = "<div>" + pre + script + "<p>" + Long + "</p></div>\n";
        var formatted = Formatted(new HtmlFormatter(), text, DocumentKind.Html);
        Assert.Contains(pre, formatted);
        Assert.Contains(script, formatted);
        // (the CSS of a style element is formatted as CSS, and only its blank space changes)
        var style = Formatted(new HtmlFormatter(), "<style>a{color:red}</style>\n", DocumentKind.Html);
        Assert.Contains("color: red;", style);
        Assert.Equal(WithoutBlanks("<style>a{color:red;}</style>"), WithoutBlanks(style));
    }

    [Fact]
    public void Css_PutsEachDeclarationOnALine_AndIndentsMediaBlocks()
    {
        var text = "a,b>c{color:red;margin:0 auto;}\n@media (min-width:600px){.x{padding:1px 2px;}}\n";
        var expected = "a,\n" +
                       "b>c {\n" +
                       "  color: red;\n" +
                       "  margin: 0 auto;\n" +
                       "}\n" +
                       "@media (min-width:600px) {\n" +
                       "  .x {\n" +
                       "    padding: 1px 2px;\n" +
                       "  }\n" +
                       "}\n";
        Assert.Equal(expected, Formatted(new CssFormatter(), text, DocumentKind.Css));
    }

    [Fact]
    public void Xml_PutsChildElementsOnLines_AndKeepsElementsWithText_AsWritten()
    {
        var text = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                   "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><url><loc>https://example.com/</loc>" +
                   "<lastmod>2026-11-10</lastmod></url><url><loc>https://example.com/a.html</loc></url></urlset>\n";
        var expected = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                       "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n" +
                       "  <url>\n" +
                       "    <loc>https://example.com/</loc>\n" +
                       "    <lastmod>2026-11-10</lastmod>\n" +
                       "  </url>\n" +
                       "  <url>\n" +
                       "    <loc>https://example.com/a.html</loc>\n" +
                       "  </url>\n" +
                       "</urlset>\n";
        Assert.Equal(expected, Formatted(new XmlFormatter(), text, DocumentKind.Xml));
    }

    [Fact]
    public void Xml_KeepsTheContentUnderXmlSpacePreserve_AsWritten()
    {
        var text = "<a><b xml:space=\"preserve\"><c/>  <d/></b><e/></a>\n";
        var formatted = Formatted(new XmlFormatter(), text, DocumentKind.Xml);
        Assert.Contains("<b xml:space=\"preserve\"><c/>  <d/></b>", formatted);
        Assert.Contains("\n  <e/>\n", formatted);
    }

    public static TheoryData<string, string> Texts => new()
    {
        { "page.html", "<!DOCTYPE html><html><head><title>A page</title></head><body><div><p>" + Long +
                       "</p><ul><li>a <b>bold</b> word</li><li>" + Long + "</li></ul></div></body></html>\n" },
        { "site.css", "/* site */\na,b>c{color:red;margin:0 auto;}\n\n@media (min-width:600px){.x{padding:1px 2px;}}\n" },
        { "sitemap.xml", "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><url><loc>https://example.com/</loc></url></urlset>\n" },
        { "logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"><g><rect width=\"1\" height=\"2\"/><text>A  b</text></g></svg>\n" }
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void FormattedText_IsTheSame_WhenFormattedAgain(string fileName, string text)
    {
        var kind = SourceDocument.DetectKind(fileName);
        var once = Formatted(FormatterOf(kind), text, kind);
        Assert.NotEqual(text, once);
        Assert.Equal(once, Formatted(FormatterOf(kind), once, kind));
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void Formatting_ChangesOnlyBlankSpace(string fileName, string text)
    {
        var kind = SourceDocument.DetectKind(fileName);
        Assert.Equal(WithoutBlanks(text), WithoutBlanks(Formatted(FormatterOf(kind), text, kind)));
    }

    [Fact]
    public void Formatting_WritesTheLineEndingsGiven_OrThoseOfTheText()
    {
        var crlf = new CssFormatter().Format(new SourceDocument(string.Empty, "a{color:red;}\r\nb{color:blue;}\r\n", DocumentKind.Css),
            new FormatOptions());
        Assert.Equal("a {\r\n  color: red;\r\n}\r\nb {\r\n  color: blue;\r\n}\r\n", crlf);
        var lf = Formatted(new CssFormatter(), "a{color:red;}\r\n", DocumentKind.Css);
        Assert.DoesNotContain('\r', lf);
    }

    [Fact]
    public void Css_WithABlockThatIsNeverClosed_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<Format.Core.FormatException>(() =>
            Formatted(new CssFormatter(), "a{color:red;}\n\nb{color:blue;\n", DocumentKind.Css));
        Assert.Contains("never closed", error.Message);
        Assert.Contains("(line 3)", error.Message);
    }

    [Fact]
    public void Xml_ThatIsNotWellFormed_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<Format.Core.FormatException>(() =>
            Formatted(new XmlFormatter(), "<a>\n  <b>\n</a>\n", DocumentKind.Xml));
        Assert.Contains("(line 3)", error.Message);
    }

    [Fact]
    public void Html_ThatEndsInsideATag_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<Format.Core.FormatException>(() =>
            Formatted(new HtmlFormatter(), "<div>\n<p>One</p>\n<a href=\"x", DocumentKind.Html));
        Assert.Contains("(line 3)", error.Message);
    }

    [Theory]
    [InlineData("page.html", "Html")]
    [InlineData("PAGE.HTM", "Html")]
    [InlineData("site.css", "Css")]
    [InlineData("sitemap.xml", "Xml")]
    [InlineData("logo.svg", "Xml")]
    [InlineData("feed.rss", "Xml")]
    [InlineData("feed.atom", "Xml")]
    [InlineData("page.xhtml", "Xml")]
    [InlineData("notes.md", "Markdown")]
    [InlineData("index.php", "Unknown")]
    [InlineData("README", "Unknown")]
    public void DetectKind_TellsTheKindOfFile_ByTheName(string fileName, string expected)
    {
        // (the kind by its name: DocumentKind is internal, and a test method is public)
        Assert.Equal(Enum.Parse<DocumentKind>(expected), SourceDocument.DetectKind(fileName));
    }

    [Theory]
    [InlineData("Html")]
    [InlineData("Css")]
    [InlineData("Xml")]
    public void EachFormatter_FormatsOnlyTheKindItIsFor(string name)
    {
        var kind = Enum.Parse<DocumentKind>(name);
        IFormatter[] formatters = [new HtmlFormatter(), new CssFormatter(), new XmlFormatter()];
        Assert.Single(formatters, formatter => formatter.CanFormat(kind));
        Assert.DoesNotContain(formatters, formatter => formatter.CanFormat(DocumentKind.Markdown));
    }
}
