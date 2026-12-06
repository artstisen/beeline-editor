// Taken from Blyant 1.6.3 (Blyant/Format/Html/Parsing/HtmlReader.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Html/Parsing/HtmlReader.cs): the reading of the tree, without the checks of the validator.
using System.Collections.Frozen;

namespace Beeline.Format.Html.Parsing;

internal sealed class HtmlParseResult(HElement root, int endInsideTagAt, int quoteNeverClosedAt, int tooDeepAt)
{
    /// <summary>The document; its children are the top-level nodes.</summary>
    public HElement Root { get; } = root;

    /// <summary>The offset of a tag the file ends inside, or -1.</summary>
    public int EndInsideTagAt { get; } = endInsideTagAt;

    /// <summary>The offset of a quoted attribute value that the file ends inside, or -1.</summary>
    public int QuoteNeverClosedAt { get; } = quoteNeverClosedAt;

    /// <summary>
    /// The offset of the first element nested too deep, or -1. The formatter walks the tree recursively, so such a
    /// tree is not formatted (it would overflow the stack)
    /// </summary>
    public int TooDeepAt { get; } = tooDeepAt;
}

/// <summary>
/// Reads HTML into an <see cref="HElement"/> tree, as the HTML standard reads it (simplified). It never fails: it
/// knows the end tags that may be left out (<c>li</c>, <c>p</c>, <c>td</c> …), keeps end tags without a start tag,
/// and records the source text of everything, so the formatter can write it back.
/// </summary>
internal sealed class HtmlReader
{
    private static readonly StringComparer Ci = StringComparer.OrdinalIgnoreCase;

    /// <summary>Start tags that close an open <c>p</c>.</summary>
    private static readonly FrozenSet<string> ClosesParagraph = new[]
    {
        "address", "article", "aside", "blockquote", "center", "details", "dialog", "dir", "div", "dl",
        "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header",
        "hgroup", "hr", "main", "menu", "nav", "ol", "p", "pre", "search", "section", "table", "ul",
        "listing", "xmp", "plaintext", "li", "dd", "dt", "summary",
    }.ToFrozenSet(Ci);

    /// <summary>
    /// The elements that may be in head. Another start tag, or text, ends a head whose end tag is left out (the
    /// content then goes in the body, whose start tag may be left out too)
    /// </summary>
    private static readonly FrozenSet<string> HeadContent = new[]
    {
        "base", "basefont", "bgsound", "link", "meta", "noframes", "noscript", "script", "style", "template", "title",
    }.ToFrozenSet(Ci);

    // How deep elements may be nested to be formatted (as deep as browsers build them)
    private const int MaxDepth = 512;

    private readonly string _s;
    private readonly List<HElement> _stack = [];
    private int _pos;
    private int _endInsideTagAt = -1;
    private int _quoteNeverClosedAt = -1;
    private int _tooDeepAt = -1;

    private HtmlReader(string source)
    {
        _s = source;
        _stack.Add(new HElement("#root") { ContentStart = 0 });
    }

    public static HtmlParseResult Read(string source)
    {
        var reader = new HtmlReader(source);
        reader.Run();
        return new HtmlParseResult(reader._stack[0], reader._endInsideTagAt, reader._quoteNeverClosedAt, reader._tooDeepAt);
    }

    private HElement Current => _stack[^1];

    // In SVG or MathML, but not in an HTML integration point (svg foreignObject, desc, title; MathML annotation-xml),
    // whose content is HTML again
    private bool InForeignContent => Current.IsForeign && !HtmlNames.IsIntegrationPoint(Current);

    // HTML's whitespace: space, tab, line feed, form feed, carriage return. Not a no-break space or other Unicode space,
    // which are characters of a name or an unquoted value
    private static bool IsHtmlSpace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r';

    // The file ends inside the tag that starts at the offset
    private void EndInsideTag(int start)
    {
        if (_endInsideTagAt < 0) _endInsideTagAt = start;
    }

    private void Run()
    {
        while (_pos < _s.Length)
        {
            if (_s[_pos] == '<' && IsMarkupStart(_pos))
            {
                ReadMarkup();
                continue;
            }

            var start = _pos;
            _pos++;
            while (_pos < _s.Length && !(_s[_pos] == '<' && IsMarkupStart(_pos))) _pos++;
            var text = _s[start.._pos];
            if (Current.Lower == "head" && !Current.IsForeign && text.AsSpan().IndexOfAnyExcept(" \t\n\r\f") is var solid and >= 0)
            {
                // Text ends a head whose end tag is left out: the whitespace before it stays in the head
                Current.Children.Add(new HText(text[..solid]) { Start = start });
                CloseHead(start + solid);
                start += solid;
                text = text[solid..];
            }

            Current.Children.Add(new HText(text) { Start = start });
        }

        foreach (var open in _stack) open.ContentEnd = _s.Length;
    }

    private bool IsMarkupStart(int p)
    {
        if (p + 1 >= _s.Length) return false;
        var c = _s[p + 1];
        if (char.IsAsciiLetter(c) || c is '!' or '?') return true;
        return c == '/' && p + 2 < _s.Length && char.IsAsciiLetter(_s[p + 2]);
    }

    private void ReadMarkup()
    {
        var start = _pos;
        if (At("<!--"))
        {
            ReadComment(start);
            return;
        }

        if (At("<![CDATA["))
        {
            var end = _s.IndexOf("]]>", _pos, StringComparison.Ordinal);
            _pos = end < 0 ? _s.Length : end + 3;
            Current.Children.Add(new HVerbatim(_s[start.._pos], false) { Start = start });
            return;
        }

        if (_s[_pos + 1] is '!' or '?')
        {
            // "<?" ... "?>" is read as a whole (PHP and the like, whose code can hold a ">": "$o->name"), so it is kept
            // as written. Browsers end it at the first ">", but what is between is code for a server, not HTML
            var question = _s[_pos + 1] == '?' ? _s.IndexOf("?>", _pos + 2, StringComparison.Ordinal) : -1;
            var end = question >= 0 ? question + 1 : _s.IndexOf('>', _pos);
            _pos = end < 0 ? _s.Length : end + 1;
            var raw = _s[start.._pos];
            var isDoctype = raw.StartsWith("<!doctype", StringComparison.OrdinalIgnoreCase);
            Current.Children.Add(new HVerbatim(raw, isDoctype) { Start = start });
            return;
        }

        if (_s[_pos + 1] == '/')
        {
            ReadEndTag();
            return;
        }

        ReadStartTag();
    }

    private void ReadComment(int start)
    {
        if (At("<!-->") || At("<!--->"))
        {
            _pos += At("<!-->") ? 5 : 6;
            Current.Children.Add(new HVerbatim(_s[start.._pos], false) { Start = start });
            return;
        }

        var close = _s.IndexOf("-->", _pos + 4, StringComparison.Ordinal);
        var searchEnd = close < 0 ? _s.Length : close + 3;
        var bangClose = _s.IndexOf("--!>", _pos + 4, searchEnd - (_pos + 4), StringComparison.Ordinal);
        if (bangClose >= 0 && (close < 0 || bangClose < close)) _pos = bangClose + 4;
        else _pos = close < 0 ? _s.Length : close + 3;
        Current.Children.Add(new HVerbatim(_s[start.._pos], false) { Start = start });
    }

    private bool At(string text) => string.CompareOrdinal(_s, _pos, text, 0, text.Length) == 0;

    private void ReadEndTag()
    {
        var start = _pos;
        _pos += 2;
        var nameStart = _pos;
        while (_pos < _s.Length && !IsHtmlSpace(_s[_pos]) && _s[_pos] is not ('>' or '/')) _pos++;
        var name = _s[nameStart.._pos];
        var end = _s.IndexOf('>', _pos);
        if (end < 0) EndInsideTag(start);
        _pos = end < 0 ? _s.Length : end + 1;
        var raw = _s[start.._pos];

        var lower = name.ToLowerInvariant();
        if (lower == "br")
        {
            Current.Children.Add(new HStrayEndTag(raw) { Start = start });
            return;
        }

        for (var k = _stack.Count - 1; k > 0; k--)
        {
            if (_stack[k].Lower != lower) continue;
            PopTo(k, start);
            var element = _stack[k];
            element.EndTag = raw;
            element.ContentEnd = start;
            _stack.RemoveAt(k);
            return;
        }

        Current.Children.Add(new HStrayEndTag(raw) { Start = start });
    }

    /// <summary>Closes the elements above index <paramref name="k"/>, which have no end tag.</summary>
    private void PopTo(int k, int at)
    {
        while (_stack.Count - 1 > k)
        {
            _stack[^1].ContentEnd = at;
            _stack.RemoveAt(_stack.Count - 1);
        }
    }

    private void ReadStartTag()
    {
        var start = _pos;
        _pos++;
        var nameStart = _pos;
        while (_pos < _s.Length && !IsHtmlSpace(_s[_pos]) && _s[_pos] is not ('>' or '/')) _pos++;
        var name = _s[nameStart.._pos];
        var lower = name.ToLowerInvariant();
        var foreign = InForeignContent || lower is "svg" or "math";
        var element = new HElement(name) { Start = start, IsForeign = foreign };

        var closed = false;
        while (_pos < _s.Length)
        {
            var hadSpace = SkipWhitespace();
            if (_pos >= _s.Length) break;
            var c = _s[_pos];
            if (c == '>')
            {
                _pos++;
                closed = true;
                break;
            }

            if (c == '/' && _pos + 1 < _s.Length && _s[_pos + 1] == '>')
            {
                element.SelfClosing = true;
                element.SpaceBeforeSlash = hadSpace;
                _pos += 2;
                closed = true;
                break;
            }

            if (c == '/')
            {
                // A "/" that does not end the tag: browsers ignore it, and it is kept as written
                element.Attributes.Add(HAttribute.StraySlash(hadSpace));
                _pos++;
                continue;
            }

            var attrStart = _pos;
            _pos++;
            while (_pos < _s.Length && !IsHtmlSpace(_s[_pos]) && _s[_pos] is not ('>' or '/' or '=')) _pos++;
            var attrName = _s[attrStart.._pos];

            string? value = null;
            var save = _pos;
            SkipWhitespace();
            if (_pos < _s.Length && _s[_pos] == '=')
            {
                _pos++;
                SkipWhitespace();
                value = ReadAttributeValue(_pos);
            }
            else
            {
                _pos = save;
            }

            element.Attributes.Add(new HAttribute(attrName, value));
        }

        if (!closed) EndInsideTag(start);

        element.ContentStart = _pos;
        CloseImplied(lower, start);
        Current.Children.Add(element);

        if (element.SelfClosing || element.IsVoid) return;

        if (lower == "plaintext")
        {
            element.RawContent = _s[_pos..];
            _pos = _s.Length;
            element.ContentEnd = _pos;
            return;
        }

        if (HtmlNames.RawText.Contains(lower) && !(lower == "title" && InForeignContent))
        {
            ReadRawContent(element);
            return;
        }

        _stack.Add(element);
        if (_stack.Count - 1 > MaxDepth && _tooDeepAt < 0) _tooDeepAt = element.Start;
    }

    private string ReadAttributeValue(int start)
    {
        if (_pos >= _s.Length) return "";
        var quote = _s[_pos];
        if (quote is '"' or '\'')
        {
            var end = _s.IndexOf(quote, _pos + 1);
            if (end < 0 && _quoteNeverClosedAt < 0) _quoteNeverClosedAt = start;
            _pos = end < 0 ? _s.Length : end + 1;
            return _s[start.._pos];
        }

        while (_pos < _s.Length && !IsHtmlSpace(_s[_pos]) && _s[_pos] != '>') _pos++;
        return _s[start.._pos];
    }

    private bool SkipWhitespace()
    {
        var start = _pos;
        while (_pos < _s.Length && IsHtmlSpace(_s[_pos])) _pos++;
        return _pos > start;
    }

    /// <summary>Reads the text of a script, style, textarea … up to its end tag.</summary>
    private void ReadRawContent(HElement element)
    {
        var end = element.Lower == "script" ? FindScriptEnd(_pos) : FindEndTag(element.Lower, _pos);
        if (end < 0)
        {
            element.RawContent = _s[_pos..];
            element.ContentEnd = _s.Length;
            _pos = _s.Length;
            return;
        }

        element.RawContent = _s[_pos..end];
        element.ContentEnd = end;
        var close = _s.IndexOf('>', end);
        if (close < 0) EndInsideTag(end);
        _pos = close < 0 ? _s.Length : close + 1;
        element.EndTag = _s[end.._pos];
    }

    /// <summary>
    /// The offset of the end tag of a script, as the HTML standard finds it (script data, escaped and double escaped
    /// states): after "&lt;!--", a "&lt;script" starts a part where "&lt;/script" does not end the script, but ends
    /// that part, up to "--&gt;". -1 when the script is never closed
    /// </summary>
    private int FindScriptEnd(int from)
    {
        const int data = 0, escaped = 1, doubleEscaped = 2;
        var state = data;
        for (var i = from; i < _s.Length; i++)
        {
            if (_s[i] == '-' && state != data && string.CompareOrdinal(_s, i, "-->", 0, 3) == 0)
            {
                state = data;
                i += 2;
                continue;
            }

            if (_s[i] != '<') continue;
            if (state == data && string.CompareOrdinal(_s, i, "<!--", 0, 4) == 0)
            {
                state = escaped;
                // ("<!--" and "-->" can share their dashes: "<!-->" ends the escape at once)
                i += 1;
                continue;
            }

            if (IsScriptTag(i + 1))
            {
                if (state == escaped) state = doubleEscaped;
                continue;
            }

            if (_s.Length > i + 1 && _s[i + 1] == '/' && IsScriptTag(i + 2))
            {
                if (state == doubleEscaped) state = escaped;
                else return i;
            }
        }

        return -1;
    }

    // "script" at the offset, followed by a blank, "/" or ">"
    private bool IsScriptTag(int at)
    {
        var after = at + 6;
        return after < _s.Length &&
               string.Compare(_s, at, "script", 0, 6, StringComparison.OrdinalIgnoreCase) == 0 &&
               (IsHtmlSpace(_s[after]) || _s[after] is '>' or '/');
    }

    private int FindEndTag(string name, int from)
    {
        var p = from;
        while (true)
        {
            var i = _s.IndexOf("</", p, StringComparison.Ordinal);
            if (i < 0) return -1;
            var after = i + 2 + name.Length;
            if (after <= _s.Length &&
                string.Compare(_s, i + 2, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) == 0 &&
                (after == _s.Length || IsHtmlSpace(_s[after]) || _s[after] is '>' or '/'))
                return i;
            p = i + 2;
        }
    }

    /// <summary>Closes elements whose end tag may be left out, as a new start tag implies (simplified from the HTML standard).</summary>
    private void CloseImplied(string name, int at)
    {
        switch (name)
        {
            case "li":
                CloseUpTo(["li"], ["ul", "ol", "menu"], at);
                break;
            case "dt" or "dd":
                CloseUpTo(["dt", "dd"], ["dl"], at);
                break;
            case "tr":
                CloseUpTo(["tr", "colgroup", "caption"], ["table", "thead", "tbody", "tfoot"], at);
                break;
            case "colgroup":
                CloseUpTo(["colgroup", "caption"], ["table"], at);
                break;
            case "col":
                CloseUpTo(["caption"], ["table", "colgroup"], at);
                break;
            case "td" or "th":
                CloseUpTo(["td", "th"], ["tr", "table"], at);
                break;
            case "thead" or "tbody" or "tfoot":
                CloseUpTo(["thead", "tbody", "tfoot", "colgroup", "caption"], ["table"], at);
                break;
            case "option":
                CloseUpTo(["option"], ["select", "datalist", "optgroup"], at);
                break;
            case "optgroup":
                CloseUpTo(["option", "optgroup"], ["select"], at);
                break;
            case "rt" or "rp":
                CloseUpTo(["rt", "rp"], ["ruby"], at);
                break;
            case "body":
                CloseUpTo(["head"], ["html"], at);
                break;
            default:
                // Any other start tag ends a head whose end tag is left out
                if (!HeadContent.Contains(name) && Current.Lower == "head" && !Current.IsForeign) CloseHead(at);
                break;
        }

        if (ClosesParagraph.Contains(name))
        {
            for (var k = _stack.Count - 1; k > 0; k--)
            {
                var lower = _stack[k].Lower;
                if (lower == "p")
                {
                    PopTo(k - 1, at);
                    return;
                }

                if (HtmlNames.Block.Contains(lower) || HtmlNames.Container.Contains(lower) || lower == "button") return;
            }
        }
    }

    // Ends the head (its end tag may be left out)
    private void CloseHead(int at)
    {
        Current.ContentEnd = at;
        _stack.RemoveAt(_stack.Count - 1);
    }

    private void CloseUpTo(string[] targets, string[] boundaries, int at)
    {
        for (var k = _stack.Count - 1; k > 0; k--)
        {
            var lower = _stack[k].Lower;
            if (targets.Contains(lower))
            {
                PopTo(k - 1, at);
                return;
            }

            if (boundaries.Contains(lower)) return;
        }
    }
}
