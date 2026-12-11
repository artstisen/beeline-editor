using AsciiCanvas;
using AsciiCanvas.Avalonia;

namespace Beeline;

internal static class Program
{
    // Beeline takes files from the command line, and nothing else ("Beeline notes.md +12", as "Open with" gives them, see
    // StartFiles): it opens its window, and everything else is typed at the prompt there. The window is a grid of
    // characters (AsciiCanvas), split: the shell writes lines in the upper part, as it did in a terminal, and the line
    // typed stays at the bottom (SplitWindow)
    private static int Main(string[] args)
    {
        // (relative to the directory Beeline is started in)
        var start = StartFiles.Parse(args, Directory.GetCurrentDirectory());
        // (the window opens at the size of the settings columns, rows and fontsize, in the font of "font": read before it
        // opens)
        var settings = FileIo.SettingsOnDisk();
        var (columns, rows, fontSize, font) = FileIo.WindowSize(settings);
        var (frame, frameStyle, frameTitle) = FileIo.WindowFrame(settings);
        var scheme = FileIo.WindowScheme(settings);
        return CanvasApp.Run(canvas => RunAsync(canvas, start), new CanvasAppOptions
        {
            Title = DialogText.ApplicationName,
            Icon = WindowIcon(),
            Columns = columns,
            Rows = rows,
            FontSize = fontSize,
            FontFamily = CanvasFonts.FromName(Shell.FontName(font)),
            // (a frame drawn in the cells, setting "frame" canvas: the window opens with it, not with the frame of the
            // system first)
            CellFrame = SplitWindow.FrameOf(frame, frameStyle, scheme, frameTitle),
            // (the colors of the setting colorscheme, in the tone of the setting monochrome, from the first picture of the window)
            Palette = Monochrome.Applied(scheme.Palette, FileIo.WindowTone(settings)),
            Sizing = CanvasSizing.FillWithCells,
            // (the lines that leave the top can be scrolled back to, with the wheel or Shift+PageUp)
            ScrollbackLines = CanvasApp.DefaultTerminalScrollbackLines,
            // ("exit" closes the window)
            CloseWindowWhenProgramEnds = true,
            // (Alt+Enter, as in the terminals of Windows, and F11, as in most programs of Linux: full screen and back,
            // at any time, also while a long output is paged or a question is asked)
            AllowFullScreenToggle = true,
            // (a font, size or frame changed: the window keeps its size, less the part of a cell left at the edges)
            SnapToCells = true
        });
    }

    // The shell runs on the thread AsciiCanvas gives the program: it reads the keys there and waits for them, as it did
    // at a terminal
    private static Task RunAsync(CellCanvas canvas, StartFiles.Start start)
    {
        using var window = new SplitWindow(canvas);
        // (the keys are read by the last row, where the line is typed)
        TerminalConsole.Attach(window.Input);
        try
        {
            Init.RunInitialization(window.Output.Out);
            // (the size of the font and the texture of the settings, before the first lines are written)
            window.ApplySettings();
            if (Lang.Missing is not null)
            {
                window.Output.Out.WriteLine(Lang.F("The language file {0} was not found: English is used.",
                    Lang.Missing + ".txt"));
            }

            var directory = Shell.StartIn(Directory.GetCurrentDirectory(), out var note);
            Shell.Run(window, directory, note, start);
        }
        finally
        {
            TerminalConsole.Detach(window.Input);
        }

        return Task.CompletedTask;
    }

    // The bee of Beeline.ico, built into the program (empty: the window shows the icon of AsciiCanvas)
    private static byte[] WindowIcon()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("Beeline.ico");
        if (stream is null) return [];
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
