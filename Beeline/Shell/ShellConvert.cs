using System.Globalization;

namespace Beeline;

/// <summary>
/// "convert": how a text file is stored shown (the encoding, any byte order mark, the line endings), or changed on
/// purpose: "utf8" (from UTF-16, UTF-32 or Windows-1252), "bom on", "bom off", "lf" and "crlf". The other commands never
/// change how a file is stored: they keep it as it was, and change files in UTF-8 with one kind of line endings only.
/// What would change is shown, with the lines that have characters outside ASCII for a conversion to UTF-8 (the
/// encoding of a file without a byte order mark is a guess), and it is asked first, No first; in a script of the
/// tests only with yes. One step for undo, which puts the bytes back as they were; the path logged, never the text
/// </summary>
internal sealed partial class ShellSession
{
    // What convert makes of a file, after the file (Tab completes "bom", then "on" or "off")
    internal static readonly string[] ConvertTargets = ["utf8", "bom on", "bom off", "lf", "crlf"];

    // "convert notes.md": how it is stored; "convert notes.md utf8" ...: changed, after the question
    private void Convert(string argument)
    {
        var words = Words(argument);
        if (words.Count is < 1 or > 3)
        {
            Error(Lang.T("Give a file, and what to make it: convert notes.md utf8 (bom on, bom off, lf, crlf)"));
            return;
        }

        var target = string.Join(' ', words.Skip(1)).ToLowerInvariant();
        if (target.Length > 0 && !ConvertTargets.Contains(target))
        {
            Error(Lang.F("Not taken: {0} (utf8, bom on, bom off, lf or crlf)", string.Join(' ', words.Skip(1))));
            return;
        }

        if (FileWord(words[0]) is not { } fileWord || Existing(fileWord) is not { } item) return;
        // (only shown: any text file, also one Beeline uses)
        if (target.Length == 0)
        {
            if (ReadableFile(item) is not { } shown) return;
            Line(Lang.F("{0}: {1}", item.Path, StoredAs(shown)));
            Line(Lang.T("convert file utf8, bom on, bom off, lf or crlf changes it (asks first)"));
            return;
        }

        if (Protected(item) || ReadableFile(item) is not { } file) return;
        // The BOM and the line endings of a file not in UTF-8: made UTF-8 first (saving it would make it UTF-8 too)
        if (!file.IsUtf8 && target != "utf8")
        {
            Error(Lang.F("{0} is not in UTF-8 ({1}): convert {2} utf8 first", item.Path, file.EncodingName,
                PathTyped(item.Path)));
            return;
        }

        // (what the question is about: written only when the file is still these bytes)
        byte[] read;
        try
        {
            read = File.ReadAllBytes(item.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error(Lang.F("{0} cannot be read: {1}", item.Path, e.Message));
            return;
        }

        var bom = target switch
        {
            "bom on" => true,
            "bom off" => false,
            _ => file.HasUtf8Bom
        };
        var ending = target switch
        {
            "lf" => "\n",
            "crlf" => "\r\n",
            _ => file.LineEnding
        };
        var (crlf, lf, cr) = file.LineEndingCounts;
        var breaks = crlf + lf + cr > 0;
        var nothing = target switch
        {
            "utf8" => file.IsUtf8,
            "bom on" or "bom off" => file.HasUtf8Bom == bom,
            // (a file without a line break has no line endings to change)
            _ => !breaks || (!file.MixedLineEndings && file.LineEnding == ending)
        };
        if (nothing)
        {
            Line(Lang.F("Nothing to do: {0} is {1}", Path.GetFileName(item.Path), StoredAs(file)));
            return;
        }

        var after = StoredAs("UTF-8" + (bom ? " (BOM)" : string.Empty), breaks ? TextFile.EndingLabel(ending) : null);
        Line(Lang.F("{0}: {1} -> {2}", item.Path, StoredAs(file), after));
        // A conversion to UTF-8: the lines with characters outside ASCII, as they will be written (the encoding of a
        // file without a byte order mark is a guess: they show whether it was right)
        if (target == "utf8") ShowNotAscii(file);
        if (file.MixedLineEndings && target is not ("lf" or "crlf"))
        {
            Line("  " + Lang.F("(the line endings become one kind: {0})", TextFile.EndingLabel(ending)));
        }

        if (!ChoiceBox.Confirm(Lang.T("Convert"), Lang.F("Convert {0}?", Path.GetFileName(item.Path)), string.Empty, true))
        {
            Line(Lang.T("Nothing was changed"));
            return;
        }

        if (ChangedSince(item.Path, read))
        {
            Error(Lang.F("{0} was changed meanwhile: nothing written (run convert again)", item.Path));
            return;
        }

        file.StoreAs(bom, ending);
        // (the path and what it was made, never the text)
        if (!SavedEdit(file, file.Text, "Convert (" + target + ")", item.Path)) return;
        LastList = [new(item.Path, false)];
        Line(Lang.F("{0}: now {1}", item.Path, after));
    }

    // The file is not these bytes any more (or cannot be read now): another program changed it, also only its byte
    // order mark or line endings, which the text read does not show
    private static bool ChangedSince(string path, byte[] read)
    {
        try
        {
            return !File.ReadAllBytes(path).AsSpan().SequenceEqual(read);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    // How a file is stored, as convert shows it: "UTF-8 (BOM), CRLF", "Windows-1252, LF", "UTF-8, mixed line endings
    // (CRLF 10, LF 3, CR 0)", "UTF-8, no line breaks"
    private static string StoredAs(TextFile file)
    {
        var (crlf, lf, cr) = file.LineEndingCounts;
        return file.MixedLineEndings
            ? file.EncodingLabel + ", " + Lang.F("mixed line endings (CRLF {0}, LF {1}, CR {2})", crlf, lf, cr)
            : StoredAs(file.EncodingLabel, crlf + lf + cr > 0 ? file.LineEndingLabel : null);
    }

    // The encoding and the line endings ("CRLF"; null: the file has no line breaks)
    private static string StoredAs(string encoding, string? endings) =>
        encoding + ", " + (endings ?? Lang.T("no line breaks"));

    // The lines with characters outside ASCII, as they are read (at most as many as peek shows), or that there are
    // none: the text is then the same in every encoding
    private void ShowNotAscii(TextFile file)
    {
        var lines = LinesOfText(file.Text);
        var found = Enumerable.Range(1, lines.Count).Where(i => lines[i - 1].Any(c => c > 127)).ToList();
        if (found.Count == 0)
        {
            Line("  " + Lang.T("(only ASCII characters: the text stays as it is)"));
            return;
        }

        Line("  " + Lang.T("Lines with characters outside ASCII, as they will be written:"));
        var shown = found.Take(Shell.PeekLines).ToList();
        var width = shown[^1].ToString(CultureInfo.InvariantCulture).Length;
        foreach (var number in shown) Row(number, width, lines[number - 1]);
        if (found.Count > shown.Count) Line("  " + Lang.F("(and {0} more lines)", found.Count - shown.Count));
    }
}
