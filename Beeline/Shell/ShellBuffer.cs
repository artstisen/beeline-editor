namespace Beeline;

/// <summary>
/// The buffer ($buffer, see Buffers): "buffer" (e) reads a file into it or makes an empty one, "write" (w)
/// writes it to a file, and "drop" throws it away. While a buffer is worked on it is $file, so "%", "@", a, i, c, &amp;
/// and the other line commands work on it; its file is in the data directory, and Beeline names it "$buffer"
/// </summary>
internal sealed partial class ShellSession
{
    // The mark of the prompt while the buffer has changes not written ("~/novel [$buffer*]> ")
    private static string BufferMark => Buffers.Of(Buffers.Main) is { } buffer && Buffers.HasChanges(buffer, true)
        ? " [$" + buffer.Name + "*]"
        : string.Empty;

    // "buffer": what the buffer is; "buffer new": an empty buffer; "buffer notes.md": the file read into it (the file
    // itself not touched until write). A buffer with changes not written is not thrown away without asking: write
    // them first, throw them away, or cancel
    private void BufferCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count == 0)
        {
            TellBuffer();
            return;
        }

        if (words.Count > 1)
        {
            Error(Lang.T("Give one file, or new: buffer notes.md, buffer new"));
            return;
        }

        // ("new" alone is an empty buffer; a file named "new" here is that file)
        var empty = words[0].Equals("new", StringComparison.OrdinalIgnoreCase) && !File.Exists(PathOf(words[0]));
        string? source = null;
        if (!empty)
        {
            if (Existing(words[0]) is not { } found) return;
            source = Path.GetFullPath(found.Path);
            if (Buffers.IsBufferPath(source))
            {
                Error(Lang.T("That is the buffer: buffer shows it"));
                return;
            }

            // (the info of the buffer is lines: a name with a line break, as Linux and macOS allow, would break it)
            if (!FileOperations.FitsOnALine(source, false))
            {
                Error(Lang.F("{0} has a line break in its name: it cannot be read into the buffer", source));
                return;
            }

            // (as the commands that change a file take it: in UTF-8, one kind of line endings, not one Beeline uses;
            // refused before the question, so nothing is asked for a file that cannot be read in)
            if (EditableFile(source) is null) return;
        }

        if (!BufferMayGo()) return;

        // (the file read after the question: "write them first" may have written it)
        byte[] content = [];
        var count = 0;
        if (source is not null)
        {
            if (EditableFile(source) is not { } editable) return;
            content = editable.File.GetBytes(editable.File.Text);
            count = LinesOfText(editable.File.Text).Count;
        }

        var extension = source is null ? FileOperations.DefaultExtension : Path.GetExtension(source);
        var result = Buffers.Make(Buffers.Main, extension, content, source);
        FileRules.LogFileOperation("Buffer", source ?? "(new)", result);
        if (Failed(result) || Buffers.Of(Buffers.Main) is not { } buffer) return;

        // (the changes of the buffer before are not undone any more, and a cursor or selection in it is let go: the new
        // buffer has the same path, and another text)
        ForgetBufferSteps();
        ForgetSelectionOf(buffer.Path);
        ForgetRepeatIn(buffer.Path);
        // (a cursor or selection in the file read goes with the text into the buffer, the same text, so what is put at the
        // cursor goes into the buffer, and the file is changed only by write)
        if (source is not null) FollowSelection(source, buffer.Path);
        // ($file is the buffer, at its last line: "a" goes on at the end, "c" takes the last line)
        _file = buffer.Path;
        _line = count;
        LastList = [new(buffer.Path, false)];
        Line(source is null ? Lang.T("$buffer: an empty buffer, with no file yet (write notes.md gives it one)")
            : count == 1 ? Lang.F("$buffer: 1 line from {0}, which is not changed until write", source)
            : Lang.F("$buffer: {0} lines from {1}, which is not changed until write", count, source));
    }

    // What the buffer is: its lines, its file, and whether it has changes not written
    private void TellBuffer()
    {
        foreach (var line in BufferLines()) Line(line);
    }

    // What the buffer is, as buffer alone tells it (and status): its lines and the file it is written to, and any
    // changes not written
    private List<string> BufferLines()
    {
        if (Buffers.Of(Buffers.Main) is not { } buffer) return [DialogText.NoBuffer];
        var count = LineCount(buffer.Path).Count ?? 0;
        List<string> lines =
        [
            buffer.Source is { } source
                ? count == 1 ? Lang.F("$buffer: 1 line, to be written to {0}", source) : Lang.F("$buffer: {0} lines, to be written to {1}", count, source)
                : count == 1 ? Lang.T("$buffer: 1 line, with no file yet (write notes.md gives it one)")
                : Lang.F("$buffer: {0} lines, with no file yet (write notes.md gives it one)", count)
        ];
        if (Buffers.HasChanges(buffer)) lines.Add(Lang.T("It has changes not written: write writes them, drop throws them away"));
        return lines;
    }

    // The buffer may be replaced: it has no changes not written, or the user chose to write them first (to its file)
    // or to throw them away. False: cancelled (in a script, a file or a pipe: refused, nothing asked)
    private bool BufferMayGo()
    {
        if (Buffers.Of(Buffers.Main) is not { } buffer || !Buffers.HasChanges(buffer)) return true;
        if (!Terminal || _runNext is not null)
        {
            Error(Lang.T("$buffer has changes not written: write or drop them first"));
            return false;
        }

        List<string> choices = [Lang.T("Throw them away"), Lang.T("Cancel")];
        List<string> keys = ["D", "C"];
        if (buffer.Source is { } source)
        {
            choices.Insert(0, Lang.F("Write them to {0} first", Path.GetFileName(source)));
            keys.Insert(0, "W");
        }

        var picked = ChoiceBox.Pick(DialogText.CaptionBuffer, Lang.T("$buffer has changes not written"),
            buffer.Source is not null
                ? Lang.T("Write them, throw them away, or keep the buffer as it is")
                : Lang.T("It has no file yet: cancel, then write notes.md writes it to a file"), choices, keys, choices.Count - 1);
        var choice = picked < 0 ? "C" : keys[picked];
        if (choice == "W") return WriteBuffer(buffer, null);
        if (choice == "D") return true;
        // (cancelled: a short program stops here, as at a no)
        Declined++;
        Line(Lang.T("The buffer is as it was"));
        return false;
    }

    // "write": the buffer written to its file, once, with the safe write (refused when that file was changed
    // meanwhile, so nothing is written over); "write notes.md": to that file (a new one is made; one that is there
    // only replaced after a question), which is then the file of the buffer
    private void WriteCommand(string argument)
    {
        if (Buffers.Of(Buffers.Main) is not { } buffer)
        {
            Error(Lang.T("No buffer to write: buffer new makes one, buffer notes.md reads a file into it"));
            return;
        }

        var words = Words(argument);
        if (words.Count > 1)
        {
            Error(Lang.T("Give one file, or nothing: write, write notes.md"));
            return;
        }

        string? target = null;
        if (words.Count == 1)
        {
            var word = words[0];
            target = RowOf(word)?.Path ?? PathOf(word);
            // ("write notes": notes.md, as new names a file, unless "notes" is there)
            if (!File.Exists(target) && !System.IO.Directory.Exists(target))
            {
                target = PathOf(FileOperations.WithDefaultExtension(word));
            }
        }

        WriteBuffer(buffer, target);
    }

    // The buffer written to a file (null: its own file); false, and told, when it was not
    private bool WriteBuffer(Buffers.Buffer buffer, string? target)
    {
        target = target is null ? buffer.Source : Path.GetFullPath(target);
        if (target is null)
        {
            Error(Lang.T("$buffer has no file yet: write notes.md gives it one"));
            return false;
        }

        // (the info of the buffer is lines: a name with a line break, as Linux and macOS allow, would break it)
        if (!FileOperations.FitsOnALine(target, false))
        {
            Error(Lang.F("{0} has a line break in its name: write it to another name", target));
            return false;
        }

        if (Buffers.IsBufferPath(target) || System.IO.Directory.Exists(target))
        {
            Error(Lang.F("Not a file to write to: {0}", target));
            return false;
        }

        if (FileRules.ProtectionOf(target, false) is { } why)
        {
            Error(Lang.F("{0}: {1}", why, target));
            return false;
        }

        // (written, it would be a file in place of the link)
        if (FileOperations.IsLinkToNothing(target))
        {
            Error(Lang.F("{0} is a link to a file that is not there: write to another name", target));
            return false;
        }

        var exists = File.Exists(target);
        var own = buffer.Source is { } source && FileOperations.SameFile(source, target);
        // (its own file, changed meanwhile by another program: not written over)
        if (own && exists && !Buffers.SourceIsAsKept(buffer))
        {
            Error(Lang.F("{0} was changed meanwhile: nothing is written (write other.md keeps $buffer in another file)", target));
            return false;
        }

        // (its own file, as the buffer is: not written again, so its time stays, and sync tools see no change)
        if (own && exists && !Buffers.HasChanges(buffer))
        {
            Line(Lang.F("Nothing to write: {0} is as $buffer", target));
            return true;
        }

        if (exists && !own && !ChoiceBox.ConfirmGuarded(Lang.T("Write"), Lang.F("Replace {0} with $buffer?", target),
                Lang.T("What is in the file now is written over")))
        {
            Line(Lang.T("Nothing written"));
            return false;
        }

        byte[] content = [];
        (byte[]? Content, bool TooLarge) before = (null, false);
        string result;
        var made = false;
        var written = false;
        try
        {
            content = File.ReadAllBytes(buffer.Path);
            if (exists)
            {
                before = KeptForUndo(target);
            }
            else
            {
                // (a new file is made first: one that has come since it was looked for is not emptied)
                FileIo.CreateNewFile(target);
                made = true;
            }

            FileIo.WriteAllBytesSafe(target, content);
            made = false;
            written = true;
            result = Buffers.Written(buffer, target, content);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = e.Message;
        }

        // (the new file made, then not written: taken away again, so no empty file is left)
        if (made && new FileInfo(target) is { Exists: true, Length: 0 })
        {
            try
            {
                FileIo.DeleteFile(target);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Error(Lang.F("{0} cannot be deleted: {1}", target, e.Message));
            }
        }

        // (the path, never the text)
        FileRules.LogFileOperation("Write buffer", target, result);
        // (also when only the info of the buffer could not be written: the file is)
        if (written && exists) AddWriteStep(Path.GetFullPath(target), before, content, buffer);
        else if (written) ForgetMadeAgain(target);

        if (Failed(result)) return false;
        FileRules.AddToHistory(target);
        // (the file written is the last list, "open 1"; $file and $line stay the buffer, which goes on after write)
        var (file, line) = (_file, _line);
        LastList = [new(target, false)];
        (_file, _line) = (file, line);
        // (its own file was deleted meanwhile, by another program or Beeline: it is made again, and told)
        if (own && !exists) Line(Lang.F("{0} was not there: made again", target));
        var lines = LinesOfText(TextFile.Read(content).Text).Count;
        // ($file written over with fewer lines: $line past the end is no line, as after undo of a write)
        if (_file is not null && FileOperations.SamePath(_file, target) && _line > lines) _line = null;
        Line(lines == 1 ? Lang.F("$buffer written to {0} (1 line)", target) : Lang.F("$buffer written to {0} ({1} lines)", target, lines));
        return true;
    }

    // "drop": the buffer thrown away (with changes not written: asked first, only "yes" typed in full). $file is then
    // the file it came from, if there is one
    private void DropCommand(string argument)
    {
        if (argument.Trim().Length > 0)
        {
            Error(Lang.T("drop takes nothing after it"));
            return;
        }

        if (Buffers.Of(Buffers.Main) is not { } buffer)
        {
            Line(Lang.T("No buffer to drop"));
            return;
        }

        if (Buffers.HasChanges(buffer) && !ChoiceBox.ConfirmGuarded(DialogText.CaptionBuffer,
                Lang.T("Throw away $buffer, with changes not written?"), Lang.T("They are in no file, and cannot be undone")))
        {
            Line(Lang.T("The buffer is as it was"));
            return;
        }

        var result = Buffers.Drop(buffer);
        FileRules.LogFileOperation("Drop buffer", buffer.Source ?? "(new)", result);
        // (also when only its info could not be deleted: the buffer is gone)
        if (!File.Exists(buffer.Path))
        {
            ForgetBufferSteps();
            // (a split and a cursor or selection in the buffer let it go, as for a file deleted)
            ForgetSplitOf(buffer.Path);
            ForgetSelectionOf(buffer.Path);
            ForgetRepeatIn(buffer.Path);
            if (_lastList.Exists(item => FileOperations.SamePath(item.Path, buffer.Path)))
            {
                // (a row that is gone keeps the number, so the rows below it keep theirs)
                _lastList = _lastList.Count == 1 ? [] : [.. _lastList.Select(item => FileOperations.SamePath(item.Path, buffer.Path) ? item with { Path = string.Empty } : item)];
                if (_lastList.Count == 0) _listName = null;
            }
        }

        if (Failed(result)) return;
        if (IsFile(buffer.Path))
        {
            _file = buffer.Source is { } source && File.Exists(source) ? source : null;
            _line = null;
        }

        Line(Lang.T("$buffer dropped"));
    }

    // Leaving Beeline at a terminal with changes not written in the buffer: asked first (they are kept for the next
    // start all the same). From a script, a file or a pipe: left without asking
    private bool MayLeave()
    {
        if (!Terminal || _runNext is not null || Buffers.Of(Buffers.Main) is not { } buffer || !Buffers.HasChanges(buffer))
        {
            return true;
        }

        return ChoiceBox.Confirm(DialogText.CaptionBuffer, Lang.T("$buffer has changes not written: leave all the same?"),
            Lang.T("They are kept for the next start: write writes them, drop throws them away"), true);
    }

    // At the start, with the setting startbuffer: an empty buffer when there is none, ready as a scratchpad (a buffer
    // there is left as it is). The buffer is $file, at the last line, so "a" alone goes on in it (in an empty buffer at
    // the top). Without the setting, $file stays the file worked on last
    private void StartBuffer()
    {
        if (!Shell.StartBuffer) return;
        if (Buffers.Of(Buffers.Main) is null)
        {
            var result = Buffers.Make(Buffers.Main, FileOperations.DefaultExtension, [], null);
            FileRules.LogFileOperation("Buffer", "(new, at the start)", result);
            if (Failed(result)) return;
        }

        if (Buffers.Of(Buffers.Main) is not { } buffer) return;
        _file = buffer.Path;
        _line = LineCount(buffer.Path).Count ?? 0;
    }

    // At the start: a buffer with changes not written, from the last time
    private void TellBufferAtStart()
    {
        if (Buffers.Of(Buffers.Main) is { } buffer && Buffers.HasChanges(buffer))
        {
            Line(Lang.T("$buffer has changes not written: buffer shows it, write writes them, drop throws them away"));
        }
    }

    // The buffer given to a command that works on files as a whole (rename, move, copy, delete, convert ...): told,
    // and true
    private bool RefusedBuffer(string path)
    {
        if (!Buffers.IsBufferPath(path)) return false;
        Error(Lang.T("$buffer is a buffer, not a file: write notes.md gives it a file"));
        return true;
    }
}
