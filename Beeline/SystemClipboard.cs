using System.Text;
using AsciiCanvas;

namespace Beeline;

/// <summary>
/// Text copied with "clip" sent out of Beeline: to the system clipboard, through the window of Beeline, and/or to
/// a text file, the paste bin. The settings (clipboard, pastebin, pastebinappend, pastebinfile) are kept in the
/// settings file
/// </summary>
internal static class SystemClipboard
{
    internal const string DefaultPasteBinFile = "paste-bin.txt";

    /// <summary>
    /// Text copied goes to the system clipboard (setting "clipboard", on unless turned off)
    /// </summary>
    internal static bool UseClipboard { get; set; } = true;

    /// <summary>
    /// Text copied is written to the paste bin file (setting "pastebin")
    /// </summary>
    internal static bool PasteBin { get; set; }

    /// <summary>
    /// Text written to the paste bin is added to the end of it, else it replaces it (setting "pastebinappend")
    /// </summary>
    internal static bool PasteBinAppend { get; set; }

    /// <summary>
    /// The paste bin file (setting "pastebinfile"). A path that is not a full path is in the data directory, with the
    /// settings
    /// </summary>
    internal static string PasteBinFile { get; set; } = DefaultPasteBinFile;

    /// <summary>
    /// The full path of the paste bin file
    /// </summary>
    internal static string PasteBinPath => FullPath(PasteBinFile);

    /// <summary>
    /// The full path of a paste bin file: one that is not a full path is in the data directory, "~" is the home
    /// directory, and on Windows a path from "\" without a drive takes the drive of the data directory (never the one
    /// Beeline was started on)
    /// </summary>
    internal static string FullPath(string file) =>
        Path.GetFullPath(Shell.FromHome(file), Path.GetFullPath(FileIo.GetDataDirectoryName()));

    /// <summary>
    /// Why a path cannot be the paste bin (null if it can): it is a directory, or a file in the data directory that
    /// Beeline uses (the settings, the lists ...), which every copy would replace. The paste bin made by Beeline
    /// (paste-bin.txt) and files that are not there yet can be used
    /// </summary>
    internal static string? PasteBinProblem(string file)
    {
        try
        {
            // (the links in the paths followed, as the protection of Beeline's files follows them)
            var full = FileOperations.RealPath(FullPath(file));
            if (Directory.Exists(full)) return Lang.T("That is a directory: type the path of a file");
            var dataDirectory = FileOperations.RealPath(FileIo.GetDataDirectoryName());
            var inData = FileOperations.IsInside(full, dataDirectory);
            if (inData && File.Exists(full) &&
                !FileOperations.SamePath(full, Path.Combine(dataDirectory, DefaultPasteBinFile)))
            {
                return Lang.T("Beeline uses this file: pick another for the paste bin");
            }

            // (a file in the folder of the presets would be taken for a preset)
            return FileOperations.IsInside(full, FileOperations.RealPath(Presets.Folder))
                ? Lang.T("Beeline uses this file: pick another for the paste bin")
                : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return e.Message;
        }
    }

    internal static void SetDefaults()
    {
        UseClipboard = true;
        PasteBin = false;
        PasteBinAppend = false;
        PasteBinFile = DefaultPasteBinFile;
    }

    /// <summary>
    /// The escape sequence that puts text on the system clipboard of the terminal (OSC 52): the text in base64
    /// </summary>
    internal static string Osc52Sequence(string text)
    {
        return "\u001b]52;c;" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text)) + "\u0007";
    }

    /// <summary>
    /// Send text on, as set: to the system clipboard and/or the paste bin
    /// </summary>
    /// <param name="text">The text copied</param>
    /// <param name="asked">A message is given if nothing is turned on</param>
    /// <param name="terminal">The output goes to a terminal (false: to a file or a program, where the clipboard
    /// sequence would end up in the output: only the paste bin is used)</param>
    /// <returns>The message that tells where it went (empty: none), and if it is an error</returns>
    internal static (string Message, bool IsError) Copy(string text, bool asked, bool terminal = true)
    {
        var toClipboard = UseClipboard && terminal;
        if (!toClipboard && !PasteBin)
        {
            return asked ? (DialogText.ClipboardAllOff, true) : (string.Empty, false);
        }

        // (the clipboard of the system could not be written: another program holds it. Of any length: the window has
        // no limit, as a terminal had)
        var failed = toClipboard && !WriteClipboard(text);
        if (PasteBin)
        {
            var result = WritePasteBin(text, PasteBinAppend);
            if (result != DialogText.Success) return (result, true);
        }

        if (failed)
        {
            return PasteBin
                ? (Lang.T("Copied to the paste bin only: the clipboard could not be written"), true)
                : (Lang.T("Not copied: the clipboard could not be written (another program may hold it)"), true);
        }

        return (toClipboard && PasteBin ? DialogText.CopiedToBoth : toClipboard ? DialogText.CopiedToClipboard
            : DialogText.CopiedToPasteBin, false);
    }

    /// <summary>
    /// Write text to the paste bin: added to the end of it (on a line of its own), or replacing it
    /// </summary>
    /// <returns>DialogText.Success or an error message</returns>
    internal static string WritePasteBin(string text, bool append)
    {
        try
        {
            var path = PasteBinPath;
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && !Directory.Exists(directory)) return DialogText.DirectoryNotFound;
            // The line endings of the system, as other programs expect them
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (!lines.EndsWith('\n')) lines += "\n";
            lines = lines.Replace("\n", Environment.NewLine);
            if (append && File.Exists(path))
            {
                var existing = File.ReadAllText(path, Encoding.UTF8);
                if (existing.Length > 0 && !existing.EndsWith('\n')) lines = Environment.NewLine + lines;
                // Added to the end: what is in it is not written again, so it cannot be lost
                FileIo.AppendText(path, lines);
            }
            else
            {
                // Replaced safely: a write that is interrupted leaves the paste bin as it was
                FileIo.WriteAllBytesSafe(path, new UTF8Encoding(false).GetBytes(lines));
            }

            return DialogText.Success;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// For tests: takes the clipboard sequence instead of the terminal (null: written to the terminal)
    /// </summary>
    internal static Action<string>? WriteOverride { get; set; }

    /// <summary>
    /// The clipboard of the window, looked up when text is copied: the window gives it once it is shown (set by
    /// Shell.Run; null without a window, as in the tests)
    /// </summary>
    internal static Func<ICanvasClipboard?>? Window { get; set; }

    // The most time the shell waits for the clipboard of the system
    private static readonly TimeSpan ClipboardWait = TimeSpan.FromSeconds(5);

    // Put the text on the system clipboard through the window: false when it could not be written (another program
    // holds the clipboard, it did not answer in time, or there is no window). The sequence (OSC 52) is only made for the
    // tests, which take it instead (WriteOverride)
    private static bool WriteClipboard(string text)
    {
        if (WriteOverride is not null)
        {
            WriteOverride(Osc52Sequence(text));
            return true;
        }

        try
        {
            // (the clipboard is the window's: the shell waits for it, as it waited for the terminal)
            return Window?.Invoke() is { } clipboard && clipboard.SetTextAsync(text).AsTask().Wait(ClipboardWait);
        }
        catch (Exception)
        {
            // (ExternalException, AggregateException ...: told by the message of Copy)
            return false;
        }
    }
}
