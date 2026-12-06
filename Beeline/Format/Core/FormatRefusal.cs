namespace Beeline.Format.Core;

/// <summary>Why a document is not formatted. The shell tells each reason in words of the language</summary>
internal enum RefusalReason
{
    /// <summary>An HTML element whose content is kept as written (pre, script, style …) has no end tag (What: its name).</summary>
    NeverClosed,

    /// <summary>The HTML file ends inside a tag.</summary>
    EndInsideTag,

    /// <summary>The HTML file ends inside a quoted attribute value.</summary>
    QuoteNeverClosed,

    /// <summary>A CSS block is never closed: a "}" is missing.</summary>
    UnclosedBlock,

    /// <summary>A CSS "}" has no block to close.</summary>
    UnexpectedClose,

    /// <summary>A CSS function, "(" or "[" is never closed (What: the text that opens it, as "rgb(").</summary>
    UnclosedParenthesis,

    /// <summary>A CSS comment is never closed.</summary>
    UnclosedComment,

    /// <summary>A CSS string is not closed before the end of the line.</summary>
    UnclosedString,

    /// <summary>Elements, blocks or parentheses are nested too deep to be formatted.</summary>
    TooDeep,

    /// <summary>The XML is not well-formed (Detail: what the XML reader of .NET says, which is not translated).</summary>
    NotWellFormed,

    /// <summary>An XML "&amp;" that starts no reference.</summary>
    BareAmpersand,

    /// <summary>An XML entity that is not declared (What: its name).</summary>
    UndeclaredEntity,

    /// <summary>The entities of an XML file expand to too much text.</summary>
    EntitiesTooLarge,
}

/// <summary>
/// Thrown when a document cannot be formatted safely, e.g. because a block is never closed: why, the line (1-based), and
/// what it is about
/// </summary>
/// <param name="reason">Why the document is not formatted.</param>
/// <param name="line">The line with the problem.</param>
/// <param name="what">The name or text the reason is about, or "".</param>
/// <param name="detail">For <see cref="RefusalReason.NotWellFormed"/>: the message of the XML reader, or "".</param>
internal sealed class FormatRefusal(RefusalReason reason, int line, string what = "", string detail = "")
    : Exception($"{reason}, line {line}")
{
    public RefusalReason Reason { get; } = reason;
    public int Line { get; } = line;
    public string What { get; } = what;
    public string Detail { get; } = detail;
}
