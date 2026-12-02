using System.Security.Cryptography;

namespace Beeline;

/// <summary>
/// The buffers: text worked on in Beeline and written to a file only when asked ("write"), as in the line editor ed.
/// A buffer is kept as a file of its own in the folder "buffers" of the data directory ("$buffer.md": the extension
/// of the file it was read from), so every command that works on the lines of a file works on it as it is, written
/// safely after each change: nothing typed is lost when Beeline is stopped, and the file it was read from is not
/// touched before "write". Beside it, "buffer.info" (without "$", so a buffer read from a file "x.info" cannot be the
/// same file) tells the file it is written to and the hash of the content as read or last written: the buffer has
/// changes not written when it differs from it, and that file was changed meanwhile when its content differs from it.
/// <para>
/// There is one buffer, named "buffer" ($buffer). The names are kept apart everywhere (the file, the info, Of, Shown),
/// so that more buffers can be added later ($buffer2 ...) without changing how one is kept.
/// </para>
/// </summary>
internal static class Buffers
{
    /// <summary>
    /// The name of the buffer: $buffer
    /// </summary>
    internal const string Main = "buffer";

    // The folder of the buffers in the data directory
    private const string FolderName = "buffers";

    // A buffer kept: its name, its file in the data directory, the file it is written to (null: none yet), and the
    // hash of the content as read or last written. The id tells it from another buffer made later (also by another
    // Beeline; empty: kept by a version that gave none)
    internal sealed record Buffer(string Name, string Path, string? Source, string Baseline, string Id);

    // The buffers read, each with the text of its info then: read again when the info has changed (another Beeline
    // may have dropped the buffer, or made another). By the data directory they were read from (the tests change it)
    private static readonly Dictionary<string, (Buffer? Buffer, string Info)> Read = new(StringComparer.Ordinal);
    private static string _readFrom = string.Empty;

    // The hash of the file of a buffer, with the time and length of the file then: the prompt asks at every line
    // whether the buffer has changes, and the file is hashed again only when it has changed
    private static (string Path, long Ticks, long Length, string Hash)? _hashed;

    // The folder of the buffers ("buffers" in the data directory)
    internal static string Folder => Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), FolderName);

    /// <summary>
    /// True for the file of a buffer (a file in the folder of the buffers whose name starts with "$")
    /// </summary>
    internal static bool IsBufferPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            var full = Path.GetFullPath(path);
            return Path.GetFileName(full).StartsWith('$') &&
                   FileOperations.SamePath(Path.GetDirectoryName(full) ?? string.Empty, Folder);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>
    /// The name of the buffer a file is ("buffer" for "$buffer.md"), or null when it is not a buffer
    /// </summary>
    internal static string? NameOf(string? path) =>
        IsBufferPath(path) ? Path.GetFileNameWithoutExtension(path)![1..] : null;

    /// <summary>
    /// The buffer of that name, or null when there is none. Its info is read again when it has changed since
    /// (lookAgain false: as read last, for what is only shown)
    /// </summary>
    internal static Buffer? Of(string name, bool lookAgain = true)
    {
        if (_readFrom != Folder)
        {
            Read.Clear();
            _readFrom = Folder;
        }

        var info = lookAgain || !Read.ContainsKey(name) ? InfoText(name) : null;
        if (Read.TryGetValue(name, out var known) &&
            (info is null || (known.Info == info && (known.Buffer is null || File.Exists(known.Buffer.Path)))))
        {
            return known.Buffer;
        }

        info ??= InfoText(name);
        var buffer = Load(name, info);
        Read[name] = (buffer, info);
        return buffer;
    }

    // The text of the info of a buffer (empty: none)
    private static string InfoText(string name)
    {
        try
        {
            return File.Exists(InfoPath(name)) ? File.ReadAllText(InfoPath(name)) : string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Why the info of a buffer cannot be read now (null: it can, or there is none): the buffer is then not known
    /// </summary>
    internal static string? InfoProblem(string name)
    {
        try
        {
            if (File.Exists(InfoPath(name))) File.ReadAllText(InfoPath(name));
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    // The buffer as kept: its file (the name with any extension) and its info. An info still marked "making" (Beeline
    // was stopped while the buffer was made): the buffer has no file to be written to, so write never puts it in the
    // file of the buffer before
    private static Buffer? Load(string name, string infoText)
    {
        try
        {
            if (!Directory.Exists(Folder)) return null;
            // (an info named "$buffer.info", as the first build of the buffer kept it, beside the buffer: not the
            // buffer; a buffer read from a file "x.info" alone is "$buffer.info")
            var path = Directory.EnumerateFiles(Folder, "$" + name + "*")
                .Where(file => Path.GetFileNameWithoutExtension(file) == "$" + name)
                .OrderBy(file => file.EndsWith(".info", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
            if (path is null) return null;
            var info = InfoValues(infoText);
            return info.ContainsKey("making")
                ? new Buffer(name, path, null, string.Empty, string.Empty)
                : new Buffer(name, path, info.TryGetValue("file", out var source) && FileOperations.IsListedPath(source) ? source : null,
                    info.TryGetValue("content", out var baseline) ? baseline : string.Empty,
                    info.TryGetValue("id", out var id) ? id : string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // The file that tells where a buffer came from ("buffer.info": without "$", so no buffer file has its name)
    internal static string InfoPath(string name) => Path.Combine(Folder, name + ".info");

    /// <summary>
    /// The content of a buffer is not as it was read or last written. Hashed each time, for what is decided by it
    /// (write, drop, a buffer replaced, leaving). quick (the mark of the prompt, at every line): the hash of the file as
    /// it was when last hashed, while its time and length are the same, and it was not written in the last seconds
    /// </summary>
    internal static bool HasChanges(Buffer buffer, bool quick = false)
    {
        try
        {
            var file = new FileInfo(buffer.Path);
            if (!file.Exists) return false;
            // (a time can stay the same for two writes close together, on a file system with coarse times: Linux,
            // HFS+, FAT. A file written in the last seconds is hashed again, as git does with such files)
            var recent = DateTime.UtcNow - file.LastWriteTimeUtc < TimeSpan.FromSeconds(3);
            if (!quick || recent || _hashed is not { } hashed || hashed.Path != buffer.Path ||
                hashed.Ticks != file.LastWriteTimeUtc.Ticks || hashed.Length != file.Length)
            {
                _hashed = hashed = (buffer.Path, file.LastWriteTimeUtc.Ticks, file.Length, Hash(File.ReadAllBytes(buffer.Path)));
            }

            return hashed.Hash != buffer.Baseline;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (it cannot be read now, as while another program has it open: its changes are not given up unasked)
            return true;
        }
    }

    /// <summary>
    /// The file of a buffer has the content it had when the buffer was read from it or written to it: not changed
    /// meanwhile by another program. By its content, not its time: a time can stay the same (coarse on some file
    /// systems, or of a link on Windows). A file that is not there (any more) is not changed
    /// </summary>
    internal static bool SourceIsAsKept(Buffer buffer)
    {
        // (File.Exists: a link to a file that is not there counts as there, and as changed, as it cannot be read: write
        // never puts a file in the place of the link)
        if (buffer.Source is not { } source || !File.Exists(source)) return true;
        try
        {
            return Hash(File.ReadAllBytes(source)) == buffer.Baseline;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Make a buffer with a content: its file (the extension of the file it is read from, or .md), and its info. One
    /// there before is replaced. The source must fit on a line (FileOperations.FitsOnALine): the info is lines
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Make(string name, string extension, byte[] content, string? source)
    {
        try
        {
            var before = Of(name);
            FileIo.CreateDirectory(Folder);
            var path = Path.Combine(Folder, "$" + name + extension);
            // (first the info marked "making": Beeline stopped before the buffer is made leaves one with no file to be
            // written to, never the new text with the file of the buffer before)
            var buffer = new Buffer(name, path, source, Hash(content), NewId());
            WriteInfo(buffer, true);
            if (before is not null && !FileOperations.SamePath(before.Path, path)) FileIo.DeleteFile(before.Path);
            if (!File.Exists(path)) FileIo.CreateNewFile(path);
            FileIo.WriteAllBytesSafe(path, content);
            WriteInfo(buffer, false);
            Read[name] = (buffer, InfoText(name));
            return DialogText.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Read.Remove(name);
            return e.Message;
        }
    }

    /// <summary>
    /// The buffer was written to a file: it has no changes not written, and that file is the file it is written to
    /// next
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Written(Buffer buffer, string target, byte[] content) => Put(buffer, target, Hash(content));

    /// <summary>
    /// The file a buffer is written to, and the hash of the content that file has (write, and undo and redo of it)
    /// </summary>
    /// <returns>DialogText.Success or what went wrong: the info is not written, and this Beeline goes on with the buffer
    /// as put all the same, so the next write is not refused as one over a file changed meanwhile</returns>
    internal static string Put(Buffer buffer, string? source, string baseline)
    {
        // (another Beeline has made another buffer meanwhile: that one keeps the file it is written to)
        var kept = InfoText(buffer.Name);
        // (a buffer kept by an earlier version has no id: any id on the disk is of another buffer, as Put writes none empty)
        if (InfoValues(kept).TryGetValue("id", out var id) && id != buffer.Id)
        {
            Read.Remove(buffer.Name);
            return DialogText.Success;
        }

        buffer = buffer with { Source = source, Baseline = baseline, Id = buffer.Id.Length > 0 ? buffer.Id : NewId() };
        var result = DialogText.Success;
        try
        {
            WriteInfo(buffer, false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = e.Message;
        }

        Read[buffer.Name] = (buffer, InfoText(buffer.Name));
        return result;
    }

    // The values of an info ("file", "content", "id", "making"), with the line breaks of Windows too
    private static Dictionary<string, string> InfoValues(string infoText)
    {
        var info = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in infoText.Split('\n'))
        {
            var equals = line.IndexOf('=');
            if (equals > 0) info[line[..equals]] = line[(equals + 1)..].TrimEnd('\r');
        }

        return info;
    }

    private static string NewId() => Guid.NewGuid().ToString("N");

    // The info of a buffer written: the file it is written to, the hash of the content, the id, and "making" while it is made
    private static void WriteInfo(Buffer buffer, bool making)
    {
        var text = "file=" + buffer.Source + "\ncontent=" + buffer.Baseline + "\nid=" + buffer.Id + "\n" + (making ? "making=yes\n" : string.Empty);
        var infoPath = InfoPath(buffer.Name);
        if (!File.Exists(infoPath)) FileIo.CreateNewFile(infoPath);
        FileIo.WriteAllBytesSafe(infoPath, new System.Text.UTF8Encoding(false).GetBytes(text));
    }

    /// <summary>
    /// Throw a buffer away: its file and its info deleted
    /// </summary>
    /// <returns>DialogText.Success or what went wrong</returns>
    internal static string Drop(Buffer buffer)
    {
        try
        {
            FileIo.DeleteFile(buffer.Path);
            FileIo.DeleteFile(InfoPath(buffer.Name));
            Read[buffer.Name] = (null, string.Empty);
            return DialogText.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// A message as it is shown: the file of a buffer named as the buffer ("$buffer"), not by its path in the data
    /// directory. Only messages: the lines of a file, a register or an echo are shown as they are (ShellSession.TextLine)
    /// </summary>
    internal static string Shown(string text)
    {
        if (!text.Contains('$') || Of(Main, false) is not { } buffer) return text;
        text = text.Replace(buffer.Path, "$" + buffer.Name);
        // (the name alone, as the markers of peek and the questions show it: not the end of another path, a file of
        // that name elsewhere)
        var name = Path.GetFileName(buffer.Path);
        for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            if (at > 0 && text[at - 1] is '/' or '\\') continue;
            text = text[..at] + "$" + buffer.Name + text[(at + name.Length)..];
        }

        return text;
    }

    // The hash of a content: to tell whether a buffer, or the file it is written to, has changed
    internal static string Hash(byte[] content) => Convert.ToHexString(SHA256.HashData(content));
}
