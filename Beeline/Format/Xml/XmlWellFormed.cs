// Taken from Blyant 1.6.3 (Blyant/Format/Xml/XmlValidator.cs), which copies it from Blyant Validator 0.6.3 (Blyant.Validator.Xml/XmlValidator.cs): the check of well-formedness alone.
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Beeline.Format.Core;

namespace Beeline.Format.Xml;

/// <summary>
/// Whether XML is well-formed (XML 1.0), with .NET's own XML reader. The internal DTD subset of a file is read, so
/// the entities it declares are known (Adobe Illustrator's SVG uses them), but nothing outside the file is ever
/// loaded: there is no resolver, so a file cannot make the reader read other files or the network (XML external
/// entities), and entities may expand to at most <see cref="MaxEntityCharacters"/> characters (no "billion laughs").
/// </summary>
internal static partial class XmlWellFormed
{
    // How many characters the entities of a file may expand to, in all
    private const long MaxEntityCharacters = 10_000_000;

    /// <summary>
    /// Why the XML is not well-formed, at the first place that is wrong (XML stops there, as browsers do), or null
    /// when it is
    /// </summary>
    public static FormatRefusal? FirstError(string xml)
    {
        var settings = new XmlReaderSettings
        {
            // The internal subset only: without a resolver, an external DTD or entity is never loaded
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = MaxEntityCharacters,
            IgnoreWhitespace = false,
        };

        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            // (loaded as a document: a file without a root element is not well-formed either)
            _ = XDocument.Load(reader);
            return null;
        }
        catch (XmlException e)
        {
            var line = Math.Max(1, e.LineNumber);
            var entity = UndeclaredEntity().Match(e.Message);
            // With an external DTD (not read), an entity may be declared there: an undeclared one is then not a
            // well-formedness error (XML 1.0, 4.1), and the file is formatted
            if (entity.Success && ExternalDtd().IsMatch(xml)) return null;
            if (entity.Success) return new FormatRefusal(RefusalReason.UndeclaredEntity, line, entity.Groups[1].Value);
            if (e.Message.Contains("MaxCharactersFromEntities", StringComparison.Ordinal))
                return new FormatRefusal(RefusalReason.EntitiesTooLarge, line);
            if (e.Message.Contains("parsing EntityName", StringComparison.Ordinal))
                return new FormatRefusal(RefusalReason.BareAmpersand, line);
            // (.NET's message without its own " Line 3, position 7.": the line is told by the shell)
            return new FormatRefusal(RefusalReason.NotWellFormed, line, detail: LinePosition().Replace(e.Message, string.Empty).Trim());
        }
    }

    [GeneratedRegex(@"undeclared entity '([^']+)'")]
    private static partial Regex UndeclaredEntity();

    // A doctype with a public or system identifier: an external DTD
    [GeneratedRegex(@"<!DOCTYPE\s+[^\s>\[]+\s+(PUBLIC|SYSTEM)\s", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalDtd();

    [GeneratedRegex(@"\s*Line [0-9]+, position [0-9]+\.?")]
    private static partial Regex LinePosition();
}
