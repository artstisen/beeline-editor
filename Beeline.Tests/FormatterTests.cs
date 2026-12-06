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
    private static string Formatted(IFormatter formatter, string text) =>
        formatter.Format(new SourceDocument(text), new FormatOptions { NewLine = "\n" });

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
        Assert.Equal(expected, Formatted(new HtmlFormatter(), text));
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
        Assert.Equal(expected, Formatted(new HtmlFormatter(), text));
    }

    [Fact]
    public void Html_KeepsTheContentOfPreScriptAndStyle_AsWritten_ApartFromTheCssOfStyle()
    {
        var pre = "<pre>  one\n    two  three\n</pre>";
        var script = "<script>if(a){  b();\n      c( 1,2 );}</script>";
        var text = "<div>" + pre + script + "<p>" + Long + "</p></div>\n";
        var formatted = Formatted(new HtmlFormatter(), text);
        Assert.Contains(pre, formatted);
        Assert.Contains(script, formatted);
        // (the CSS of a style element is formatted as CSS, and only its blank space changes)
        var style = Formatted(new HtmlFormatter(), "<style>a{color:red}</style>\n");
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
        Assert.Equal(expected, Formatted(new CssFormatter(), text));
    }

    [Fact]
    public void Xml_PutsChildElementsOnLines_AndKeepsElementsWithText_AsWritten()
    {
        var text = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                   "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"><url><loc>https://example.com/</loc>" +
                   "<lastmod>2026-11-10</lastmod></url><url><loc>https://example.com/a.html</loc></url></urlset>\n";
        var expected = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                       "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n" +
                       // (children written next to each other, with text only, may be markup in a text: kept as written)
                       "  <url><loc>https://example.com/</loc><lastmod>2026-11-10</lastmod></url>\n" +
                       "  <url>\n" +
                       "    <loc>https://example.com/a.html</loc>\n" +
                       "  </url>\n" +
                       "</urlset>\n";
        Assert.Equal(expected, Formatted(new XmlFormatter(), text));
    }

    [Fact]
    public void Xml_KeepsTheContentUnderXmlSpacePreserve_AsWritten()
    {
        var text = "<a><b xml:space=\"preserve\"><c/>  <d/></b><e/></a>\n";
        var formatted = Formatted(new XmlFormatter(), text);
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
        var once = Formatted(FormatterOf(kind), text);
        Assert.NotEqual(text, once);
        Assert.Equal(once, Formatted(FormatterOf(kind), once));
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void Formatting_ChangesOnlyBlankSpace(string fileName, string text)
    {
        var kind = SourceDocument.DetectKind(fileName);
        Assert.Equal(WithoutBlanks(text), WithoutBlanks(Formatted(FormatterOf(kind), text)));
    }

    [Fact]
    public void Formatting_WritesTheLineEndingsGiven_OrThoseOfTheText()
    {
        var crlf = new CssFormatter().Format(new SourceDocument("a{color:red;}\r\nb{color:blue;}\r\n"),
            new FormatOptions());
        Assert.Equal("a {\r\n  color: red;\r\n}\r\nb {\r\n  color: blue;\r\n}\r\n", crlf);
        var lf = Formatted(new CssFormatter(), "a{color:red;}\r\n");
        Assert.DoesNotContain('\r', lf);
    }

    [Fact]
    public void Css_WithABlockThatIsNeverClosed_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<FormatRefusal>(() =>
            Formatted(new CssFormatter(), "a{color:red;}\n\nb{color:blue;\n"));
        Assert.Equal(RefusalReason.UnclosedBlock, error.Reason);
        Assert.Equal(3, error.Line);
    }

    [Fact]
    public void Xml_ThatIsNotWellFormed_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<FormatRefusal>(() =>
            Formatted(new XmlFormatter(), "<a>\n  <b>\n</a>\n"));
        Assert.Equal(RefusalReason.NotWellFormed, error.Reason);
        Assert.Equal(3, error.Line);
        Assert.NotEqual(string.Empty, error.Detail);
    }

    [Fact]
    public void Html_ThatEndsInsideATag_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<FormatRefusal>(() =>
            Formatted(new HtmlFormatter(), "<div>\n<p>One</p>\n<a href=\"x"));
        Assert.Equal(RefusalReason.QuoteNeverClosed, error.Reason);
        Assert.Equal(3, error.Line);
        // (the file ends inside a tag, the quote closed)
        error = Assert.Throws<FormatRefusal>(() => Formatted(new HtmlFormatter(), "<div>\n<p>One</p>\n<a href=\"x\""));
        Assert.Equal(RefusalReason.EndInsideTag, error.Reason);
        Assert.Equal(3, error.Line);
    }

    // The text formatted, checked to be the same when formatted again
    private static string FormattedTwice(IFormatter formatter, string text)
    {
        var once = Formatted(formatter, text);
        Assert.Equal(once, Formatted(formatter, once));
        return once;
    }

    [Theory]
    [InlineData("<object data=x.svg>Image of a <b>cat</b>s here</object>")]
    [InlineData("<video src=a.mp4>Your browser cannot play <a href=a.mp4>the video</a>, sorry</video>")]
    [InlineData("<map name=m><a href=1>One</a>|<a href=2>Two</a></map>")]
    public void Html_ContainerWithText_KeepsItsChildrenInTheLine(string element)
    {
        Assert.Equal("<div>" + element + "</div>\n", FormattedTwice(new HtmlFormatter(), "<div>" + element + "</div>\n"));
    }

    [Fact]
    public void Html_ContainerWithoutText_PutsItsChildrenOnLines()
    {
        var formatted = FormattedTwice(new HtmlFormatter(), "<div>a <video><source src=a.mp4><source src=a.webm></video> b</div>\n");
        Assert.Equal("<div>\n  a <video>\n    <source src=a.mp4>\n    <source src=a.webm>\n  </video> b\n</div>\n", formatted);
    }

    [Fact]
    public void Html_InlineElementHoldingABlock_IsKeptInTheLine_WhereItTouchesText()
    {
        var formatted = FormattedTwice(new HtmlFormatter(), "<div>Click<button><div>x</div></button>now</div>\n");
        Assert.Equal("<div>\n  Click<button><div>x</div></button>now\n</div>\n", formatted);
    }

    [Fact]
    public void Html_ScriptWithAScriptTagInAComment_EndsAtTheRightEndTag()
    {
        var script = "<script><!--\nx(\"<script></script>\"); var a = \"a   b\";\n--></script>";
        var formatted = FormattedTwice(new HtmlFormatter(), "<div>" + script + "<p>One</p></div>\n");
        Assert.Equal("<div>\n  " + script + "\n  <p>One</p>\n</div>\n", formatted);
    }

    [Fact]
    public void Html_ProcessingInstruction_IsReadToTheQuestionMark_AndKeptAsWritten()
    {
        var php = "<?php echo $o->name; $s = \"a    b\"; ?>";
        var formatted = FormattedTwice(new HtmlFormatter(), "<div><p>" + php + "</p></div>\n");
        Assert.Equal("<div>\n  <p>" + php + "</p>\n</div>\n", formatted);
    }

    [Theory]
    [InlineData("<div>\n<pre>  one\n  two\n", "pre", 2)]
    [InlineData("<p>One</p>\n<script>\nvar a = 1;\n", "script", 2)]
    [InlineData("<style>\na{color:red}\n", "style", 1)]
    [InlineData("<form>\n\n<textarea>text\n", "textarea", 3)]
    [InlineData("<title>A page\n", "title", 1)]
    [InlineData("<div><pre>one\n</div>\n", "pre", 1)]
    public void Html_ElementKeptAsWritten_ThatIsNeverClosed_IsRefused_WithTheLine(string text, string name, int line)
    {
        var error = Assert.Throws<FormatRefusal>(() => Formatted(new HtmlFormatter(), text));
        Assert.Equal(RefusalReason.NeverClosed, error.Reason);
        Assert.Equal(name, error.What);
        Assert.Equal(line, error.Line);
    }

    [Fact]
    public void Html_Plaintext_IsKeptAsWritten_ToTheEnd()
    {
        var formatted = FormattedTwice(new HtmlFormatter(), "<div>\n<p>One</p>\n<plaintext>  a   b\n\n  c\n");
        Assert.Equal("<div>\n  <p>One</p>\n  <plaintext>  a   b\n\n  c\n", formatted);
    }

    [Fact]
    public void Css_WithACommentThatIsNeverClosed_IsRefused_WithTheLine()
    {
        var error = Assert.Throws<FormatRefusal>(() =>
            Formatted(new CssFormatter(), "a{color:red;}\n/* open\n"));
        Assert.Equal(RefusalReason.UnclosedComment, error.Reason);
        Assert.Equal(2, error.Line);
    }

    [Fact]
    public void Xml_DoctypeWithABracketInAString_IsKeptAsWritten()
    {
        var doctype = "<!DOCTYPE a [<!ENTITY x \"]>\"><!-- ] > --><!ENTITY y '>'>]>";
        var formatted = FormattedTwice(new XmlFormatter(), doctype + "<a><b>&x;</b>\n<c>&y;</c></a>\n");
        Assert.Equal(doctype + "\n<a>\n  <b>&x;</b>\n  <c>&y;</c>\n</a>\n", formatted);
    }

    [Fact]
    public void Xml_NestedVeryDeep_IsRefused_Fast()
    {
        var text = string.Concat(Enumerable.Repeat("<a>", 100_000)) + string.Concat(Enumerable.Repeat("</a>", 100_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var error = Assert.Throws<FormatRefusal>(() => Formatted(new XmlFormatter(), text));
        Assert.Equal(RefusalReason.TooDeep, error.Reason);
        Assert.Equal(1, error.Line);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Took {watch.Elapsed}");
    }

    [Theory]
    [InlineData("<resources>\n<string name=\"x\"><b>Bold</b><i>it</i></string>\n</resources>\n",
        "<resources>\n  <string name=\"x\"><b>Bold</b><i>it</i></string>\n</resources>\n")]
    [InlineData("<section><para><emphasis>a</emphasis><emphasis>b</emphasis></para></section>\n",
        "<section>\n  <para><emphasis>a</emphasis><emphasis>b</emphasis></para>\n</section>\n")]
    [InlineData("<a><b>1</b><c>2</c></a>\n", "<a><b>1</b><c>2</c></a>\n")]
    [InlineData("<urlset><url><loc>https://x/</loc></url></urlset>\n", "<urlset>\n  <url>\n    <loc>https://x/</loc>\n  </url>\n</urlset>\n")]
    [InlineData("<a><b>1</b> <c>2</c></a>\n", "<a>\n  <b>1</b>\n  <c>2</c>\n</a>\n")]
    public void Xml_ChildElementsWrittenNextToEachOther_WithTextOnly_AreKeptAsWritten(string text, string expected)
    {
        Assert.Equal(expected, FormattedTwice(new XmlFormatter(), text));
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
    [InlineData("notes.md", "Unknown")]
    [InlineData("index.php", "Unknown")]
    [InlineData("README", "Unknown")]
    public void DetectKind_TellsTheKindOfFile_ByTheName(string fileName, string expected)
    {
        // (the kind by its name: DocumentKind is internal, and a test method is public)
        Assert.Equal(Enum.Parse<DocumentKind>(expected), SourceDocument.DetectKind(fileName));
    }

    [Theory]
    [InlineData("a{color:red;}\nb{color:blue;\n", "UnclosedBlock", 2, "")]
    [InlineData("a{color:red;}\n}\n", "UnexpectedClose", 2, "")]
    [InlineData("a{color:rgb(1,2;}\n", "UnclosedParenthesis", 1, "rgb(")]
    [InlineData("a{\ncontent:\"x\n}\n", "UnclosedString", 2, "")]
    public void Css_ThatCannotBeFormattedSafely_IsRefused_WithTheReasonAndTheLine(string text, string reason, int line, string what)
    {
        var error = Assert.Throws<FormatRefusal>(() => Formatted(new CssFormatter(), text));
        Assert.Equal(Enum.Parse<RefusalReason>(reason), error.Reason);
        Assert.Equal(line, error.Line);
        Assert.Equal(what, error.What);
    }

    [Fact]
    public void Css_NestedTooDeep_IsRefused()
    {
        var text = "a{b:" + string.Concat(Enumerable.Repeat("(", 300)) + string.Concat(Enumerable.Repeat(")", 300)) + "}\n";
        Assert.Equal(RefusalReason.TooDeep, Assert.Throws<FormatRefusal>(() => Formatted(new CssFormatter(), text)).Reason);
    }

    [Theory]
    [InlineData("<a>\n<b>&</b></a>\n", "BareAmpersand", 2, "")]
    [InlineData("<a>\n<b>&nbsp;</b></a>\n", "UndeclaredEntity", 2, "nbsp")]
    public void Xml_WithACommonMistake_IsRefused_WithTheReasonAndTheLine(string text, string reason, int line, string what)
    {
        var error = Assert.Throws<FormatRefusal>(() => Formatted(new XmlFormatter(), text));
        Assert.Equal(Enum.Parse<RefusalReason>(reason), error.Reason);
        Assert.Equal(line, error.Line);
        Assert.Equal(what, error.What);
    }

    [Fact]
    public void Xml_WithAnUndeclaredEntity_AndAnExternalDtd_IsFormatted()
    {
        // (the entity may be declared in the DTD, which is never read)
        var text = "<!DOCTYPE a SYSTEM \"a.dtd\">\n<a><b>&nbsp;</b> <c/></a>\n";
        Assert.Equal("<!DOCTYPE a SYSTEM \"a.dtd\">\n<a>\n  <b>&nbsp;</b>\n  <c/>\n</a>\n", FormattedTwice(new XmlFormatter(), text));
    }

    [Theory]
    [InlineData("<p/ class=x>One</p>", "<p/ class=x>One</p>")]
    [InlineData("<p/class=x>One</p>", "<p/ class=x>One</p>")]
    [InlineData("<img src=\"a\" / alt=\"b\">", "<img src=\"a\" / alt=\"b\">")]
    [InlineData("<a */ b>x</a>", "<a */ b>x</a>")]
    [InlineData("<span/ >x</span>", "<span/ >x</span>")]
    [InlineData("<br //>", "<br //>")]
    public void Html_SlashInsideAStartTag_IsKeptAsWritten(string tag, string expected)
    {
        Assert.Contains(expected, FormattedTwice(new HtmlFormatter(), "<div>\n" + tag + "\n</div>\n"));
    }
}
