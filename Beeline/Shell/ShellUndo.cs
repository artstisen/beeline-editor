namespace Beeline;

/// <summary>
/// Undo and redo of the changes the commands of the shell make to the text of files ("insert", "change", "shift",
/// "lines", "format", "trim"): before a command writes a file, its content is kept, and after it the content written.
/// "undo" puts the content back, "redo" the change again, and "changes" lists them. One command is one step ("lines ...
/// cut" changes two files: undone together), the last 50 steps are kept (setting undosteps, 10 to 200; at most
/// UndoMaxBytes in all), while Beeline runs only (never in a file: no copy of the text stays on the disk). A step is
/// undone only while its files are as it left them: a change made since (by another program) is never
/// written over. A command whose files cannot all be kept (one larger than UndoMaxSize, or not read) is no step: it
/// cannot be undone, and it is told. "write" over a file that is there is a step too, below the newer changes of the
/// buffer: they are undone first, and then the write, so the older changes of the file can be undone
/// </summary>
internal sealed partial class ShellSession
{
    // The largest file kept for undo (its content before and after)
    internal const long UndoMaxSize = 2 * 1024 * 1024;

    // The most bytes all the steps keep: the oldest are let go past it
    private const long UndoMaxBytes = 32 * 1024 * 1024;

    // A change: the command, and the files it changed, each with its content before and after
    // (and where $file and $line were before the command and after it: undo and redo put "@" back there)
    private sealed record UndoStep(string Command, List<(string Path, byte[] Before, byte[] After)> Files,
        (string? File, int? Line) Was, (string? File, int? Line) Now, bool NoRedo = false, WriteStep? Written = null)
    {
        // When the step was made, among the others: the oldest is let go first, wherever it is in the list
        internal long Made { get; init; }

        // The cursor and the selection before the command and after it: undo and redo put them back there, in the files
        // of the step (MarksBack)
        internal Marks MarksWas { get; init; }
        internal Marks MarksNow { get; init; }

        internal long Bytes => Files.Sum(file => (long)file.Before.Length + file.After.Length);
    }

    // The cursor and the selection at a moment (null: none)
    private readonly record struct Marks(Cursor? Cursor, Selection? Selection);

    // "write": the buffer (by its id), the file it was written to before and after, and each time the hash kept of the content
    private sealed record WriteStep(string Id, (string? Source, string Baseline) Was, (string? Source, string Baseline) Now);

    private readonly List<UndoStep> _undo = []; // The newest last
    private readonly List<UndoStep> _redo = []; // The step undone last, last
    private long _stepsMade;

    // The files the command running now has changed (null: none yet), and whether one of them could not be kept
    private List<(string Path, byte[] Before, byte[] After)>? _changing;
    private bool _changingLost;

    // The files told in the command running now as ones that cannot be undone (told once: input writes each line)
    private readonly HashSet<string> _lostTold = new(FileOperations.NameComparer);

    // A change that cannot be undone has been made in this shell (told when there is nothing to undo)
    private bool _changeLost;

    // A file of a command saved with the text, its content before and after kept for undo. A file larger than
    // UndoMaxSize, or one that cannot be read first, makes the command one that cannot be undone (told)
    private string SaveEdit(TextFile file, string text)
    {
        var (before, tooLarge) = KeptForUndo(file.Path);
        var result = file.Save(text);
        if (result != DialogText.Success) return result;
        _changedFiles.Add(Path.GetFullPath(file.Path));
        var after = file.GetBytes(text);
        var path = Path.GetFullPath(file.Path);
        if (before is null || after.Length > UndoMaxSize)
        {
            if (_lostTold.Add(path))
            {
                TellNotUndone(file.Path, tooLarge || after.Length > UndoMaxSize);
            }

            _changingLost = true;
            return result;
        }

        // A file written again in the same step (input writes each line): one entry, as it was before the first
        // write and after the last, so undo finds the file as the step left it
        var at = _changing?.FindIndex(entry => FileOperations.SamePath(entry.Path, path)) ?? -1;
        if (at >= 0)
        {
            var first = _changing![at].Before;
            if (first.AsSpan().SequenceEqual(after)) _changing.RemoveAt(at);
            else _changing[at] = (path, first, after);
            return result;
        }

        // (written as it was: nothing to undo)
        if (before.AsSpan().SequenceEqual(after)) return result;
        (_changing ??= []).Add((path, before, after));
        return result;
    }

    // The content of a file before it is written over, for undo (null: too large, which is told by its length, or it cannot
    // be read)
    private static (byte[]? Content, bool TooLarge) KeptForUndo(string path)
    {
        try
        {
            return FileOperations.FileLength(path) > UndoMaxSize ? (null, true) : (File.ReadAllBytes(path), false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, false);
        }
    }

    private void TellNotUndone(string path, bool tooLarge) =>
        Line(tooLarge
            ? Lang.F("(this cannot be undone: {0} is larger than 2 MB)", Path.GetFileName(path))
            : Lang.F("(this cannot be undone: {0} could not be read first)", Path.GetFileName(path)));

    // A file of a command written with a text (one step for undo), and the operation logged with what it tells (the
    // path and the lines, never the text): false, and told, when it could not be
    private bool SavedEdit(TextFile file, string text, string operation, string logged)
    {
        var result = SaveEdit(file, text);
        FileRules.LogFileOperation(operation, logged, result);
        if (result == DialogText.Success) return true;
        // (with the file: the message of the system can leave it out, "Access to the path is denied")
        Error(result.Contains(file.Path, StringComparison.Ordinal) ? result : Lang.F("{0}: {1}", file.Path, result));
        return false;
    }

    // The lines of a file joined again as the file ends: with a line break at the end when it had one
    private static string JoinedAs(TextFile file, IEnumerable<string> lines) =>
        JoinedLines([.. lines], TextBuffer.Normalize(file.Text).EndsWith('\n'));

    // The files a command has changed are the newest of the latest files ("recent", "hist"): to find them
    // again. $file last, so it is the newest ("lines ... cut" changes two files)
    private void LatestChanged()
    {
        if (_changedFiles.Count == 0) return;
        // (not the file of "again edit": not a file worked on)
        var files = _changedFiles.Where(path => !IsCommandsFile(path)).Distinct(FileOperations.NameComparer)
            .OrderBy(path => _file is not null && FileOperations.NameComparer.Equals(path, _file)).ToList();
        if (files.Count > 0) FileRules.AddToHistory(files);
    }

    // A change was made: what was undone can no longer be redone, as in any editor. But for a write undone whose text is
    // in no file and not in the buffer (the buffer it came from replaced since): it stays, and is redone over its file as
    // the file is then (undo puts that back). One that can no longer be kept (its file too large, or not read) goes
    private void ClearRedo()
    {
        var buffer = Buffers.Of(Buffers.Main) is { } kept ? KeptForUndo(kept.Path).Content : null;
        Dictionary<string, byte[]> now = new(FileOperations.NameComparer);
        for (var i = _redo.Count - 1; i >= 0; i--)
        {
            if (_redo[i] is not { Written: not null, Files: [var file] } step)
            {
                _redo.RemoveAt(i);
                continue;
            }

            var key = FileOperations.LinksFollowed(file.Path);
            // (a file gone since: redo makes it again, from nothing)
            var content = now.TryGetValue(key, out var known) ? known
                : !File.Exists(file.Path) && !System.IO.Directory.Exists(file.Path) ? [] : KeptForUndo(file.Path).Content;
            if (content is null || content.AsSpan().SequenceEqual(file.After) || (buffer is not null && buffer.AsSpan().SequenceEqual(file.After)))
            {
                _redo.RemoveAt(i);
                continue;
            }

            // (made anew: it is newer than the changes made since, so it is not let go before them, see LetGo)
            _redo[i] = step with { Files = [(file.Path, content, file.After)], Made = ++_stepsMade };
            now[key] = file.After;
        }
    }

    // A command starts: the files it changes are one step (the step of a command it runs in, "run", is kept aside)
    private (List<(string Path, byte[] Before, byte[] After)>? Files, bool Lost) StartStep()
    {
        var outer = (_changing, _changingLost);
        _changing = null;
        _changingLost = false;
        _lostTold.Clear();
        return outer;
    }

    // A command has run: what it changed is the newest step, and the steps undone can no longer be redone (also after
    // a change that cannot be undone). The step of a command it ran in goes on
    private void EndStep(string command, (List<(string Path, byte[] Before, byte[] After)>? Files, bool Lost) outer,
        (string? File, int? Line) was, Marks marksWas)
    {
        if (_changingLost)
        {
            ClearRedo();
            _changeLost = true;
        }
        else if (_changing is { Count: > 0 } files)
        {
            _undo.Add(new UndoStep(command, files, was, (_file, _line))
            {
                Made = ++_stepsMade,
                MarksWas = KeptOf(marksWas, files),
                MarksNow = KeptOf(new Marks(_cursor, _selection), files)
            });
            // (a change of $cmd alone leaves what can be redone in the files worked on)
            if (!files.All(file => IsCommandsFile(file.Path))) ClearRedo();
            LetGo();
        }

        (_changing, _changingLost) = outer;
    }

    // The changes of the file of "again edit" taken out of undo and redo, when it is deleted or written anew. Lines moved from
    // it are only a copy of the commands typed, so they can be taken out of the other file again
    private void ForgetCommandsSteps() => ForgetSteps(IsCommandsFile, true);

    // The changes of the buffer taken out of undo and redo, when it is dropped or another takes its place: told by undo
    // when there is nothing else to undo
    private void ForgetBufferSteps()
    {
        var (any, others) = ForgetSteps(Buffers.IsBufferPath, false);
        _changeLost |= any;
        if (others == 0) return;
        Line(others == 1
            ? Lang.T("(1 older change cannot be undone now: lines of that file came from $buffer)")
            : Lang.F("({0} older changes cannot be undone now: lines of those files came from $buffer)", others));
    }

    // A file that is not there was made again with that name ("write", "new"): its older changes are taken out of undo and
    // redo, and told. Undo would stop at them, as the file is another now, and the steps before them could not be undone.
    // A write undone stays in redo: the text it wrote may be nowhere else (see ClearRedo). It is redone over the file as
    // it is now, and undo puts that back
    private void ForgetMadeAgain(string path, bool directory = false)
    {
        var key = FileOperations.LinksFollowed(path);
        // (a directory: the changes of the files in it)
        bool Made(string file) => FileOperations.NameComparer.Equals(FileOperations.LinksFollowed(file), key) ||
                                  (directory && FileOperations.IsInside(FileOperations.LinksFollowed(file), key));
        var writes = _redo.Where(step => step is { Written: not null, Files: [var file] } && Made(file.Path)).ToList();
        _redo.RemoveAll(writes.Contains);
        var before = _undo.Count;
        var (any, _) = ForgetSteps(Made, false);
        _changeLost |= any;
        _redo.InsertRange(0, writes.Select(step => step.Files[0] is var (file, _, after) &&
                                                   (File.Exists(file) ? KeptForUndo(file).Content : []) is { } now
            ? step with { Files = [(file, now, after)], Made = ++_stepsMade }
            : step));
        var gone = before - _undo.Count;
        if (gone == 0) return;
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        Line(directory
            ? gone == 1
                ? Lang.F("(1 older change of a file in {0} cannot be undone now: the folder was made again)", name)
                : Lang.F("({0} older changes of files in {1} cannot be undone now: the folder was made again)", gone, name)
            : gone == 1
                ? Lang.F("(1 older change of {0} cannot be undone now: the file was made again)", name)
                : Lang.F("({0} older changes of {1} cannot be undone now: the file was made again)", gone, name));
    }

    // The changes of some files that are gone taken out of undo and redo: undo would stop at them, and the steps before
    // them could not be undone. A step that moved lines between such a file and another goes whole, as half of it would
    // take the lines away and put them nowhere, and with it the steps that come after it in the list and need the other file
    // as it was. Not one that took the lines from the other file: undo puts them back there (and cannot redo it).
    // "copies": the lines of the file that is gone are copies, so taking them away loses nothing. In redo such a step goes,
    // and the steps after it in those files are redone from the files as they are (see Rebase). A place in a file that is gone
    // is no place to go back to. Any: there were some to undo; Others: how many steps to undo went with them
    private (bool Any, int Others) ForgetSteps(Func<string, bool> gone, bool copies)
    {
        var (any, others) = (false, 0);
        // (redo: a step with such a file is not redone, and the files of it stay as they are)
        Dictionary<string, byte[]> left = new(FileOperations.NameComparer);
        for (var i = _redo.Count - 1; i >= 0; i--)
        {
            var kept = _redo[i].Files.Where(file => !gone(file.Path)).ToList();
            // (lines of copies put in a file: they are put in again)
            if (kept.Count == _redo[i].Files.Count || (copies && kept.Count > 0 && kept.TrueForAll(file => file.After.Length > file.Before.Length)))
            {
                _redo[i] = _redo[i] with { Files = kept };
                Rebase(i, left);
                continue;
            }

            foreach (var file in kept) left.TryAdd(FileOperations.LinksFollowed(file.Path), file.Before);
            _redo.RemoveAt(i);
        }

        Dictionary<string, byte[]> blocked = new(FileOperations.NameComparer);
        for (var i = _undo.Count - 1; i >= 0; i--)
        {
            var files = _undo[i].Files.Where(file => !gone(file.Path)).ToList();
            var touched = files.Count < _undo[i].Files.Count;
            var needsOther = files.Exists(file => blocked.ContainsKey(FileOperations.LinksFollowed(file.Path)));
            if (!touched && !needsOther) continue;
            any = true;
            // (the file gets the lines back)
            var putsBack = files.TrueForAll(file => file.Before.Length > file.After.Length);
            if (files.Count > 0 && !needsOther && (putsBack || copies))
            {
                _undo[i] = _undo[i] with { Files = files, NoRedo = putsBack };
                continue;
            }

            if (!touched) others++;
            foreach (var file in files) blocked.TryAdd(FileOperations.LinksFollowed(file.Path), file.After);
            _undo.RemoveAt(i);
        }

        foreach (var steps in new[] { _undo, _redo })
        {
            for (var i = 0; i < steps.Count; i++)
            {
                if (steps[i].Was.File is { } was && gone(was)) steps[i] = steps[i] with { Was = (null, null) };
                if (steps[i].Now.File is { } now && gone(now)) steps[i] = steps[i] with { Now = (null, null) };
            }
        }

        return (any, others);
    }

    // Half of a step was undone, and cannot be redone: what was undone before it in those files found them as the step left
    // them. Those steps are redone from the files as they are now, so nothing typed is lost: redo writes the files as the
    // step left them (the lines the half step put back are then out of the file again, and undo puts them back)
    private void ForgetRedoAfter(UndoStep half)
    {
        Dictionary<string, byte[]> blocked = new(FileOperations.NameComparer);
        foreach (var file in half.Files) blocked[FileOperations.LinksFollowed(file.Path)] = file.Before;
        for (var i = _redo.Count - 1; i >= 0 && blocked.Count > 0; i--) Rebase(i, blocked);
    }

    // A step of redo, in files whose steps before it are not redone ("blocked", with the content each file has then): redone
    // from that content, so what was typed is never lost. Redo writes the files as the step left them, so a line the steps
    // not redone took out can come back, and undo takes the step back
    private void Rebase(int at, Dictionary<string, byte[]> blocked)
    {
        if (blocked.Count == 0) return;
        _redo[at] = _redo[at] with
        {
            Files = [.. _redo[at].Files.Select(file =>
                blocked.Remove(FileOperations.LinksFollowed(file.Path), out var now) ? (file.Path, now, file.After) : file)]
        };
    }

    // "write" has written the buffer over a file: a step, put below the newest steps that changed the buffer alone (those that
    // can be undone: the buffer is as they left it), and above all others. So undo takes back what was typed in the buffer
    // first, as in an editor after a save, and then the write
    private void AddWriteStep(string target, (byte[]? Content, bool TooLarge) before, byte[] after, Buffers.Buffer was)
    {
        if (before.Content is { } same && same.AsSpan().SequenceEqual(after)) return;
        if (before.Content is not { } content || after.Length > UndoMaxSize)
        {
            TellNotUndone(target, before.TooLarge || after.Length > UndoMaxSize);
            _changingLost = true;
            return;
        }

        // (a change of a file undone before cannot be redone now, as after any change; a change of the buffer can)
        if (_redo.Exists(step => step.Files.Exists(file => !Buffers.IsBufferPath(file.Path)))) ClearRedo();
        var at = _undo.Count;
        for (var left = after; at > 0 && _undo[at - 1] is { Files: [var file] } && Buffers.IsBufferPath(file.Path) &&
                               file.After.AsSpan().SequenceEqual(left); at--)
        {
            left = file.Before;
        }

        var now = Buffers.Of(Buffers.Main) ?? was;
        _undo.Insert(at, new UndoStep("write " + Path.GetFileName(target), [(target, content, after)], (null, null), (null, null),
            Written: new WriteStep(now.Id, (was.Source, was.Baseline), (now.Source, now.Baseline)))
        { Made = ++_stepsMade });
        LetGo();
    }

    // The file the buffer is written to, and the hash of the content, after a write was undone or redone (null: they stay).
    // The buffer that was written is written to the file it had before (or after), with the content that file has then, so
    // the next write is not refused as one over a file changed meanwhile. Not when it was written elsewhere since. Another
    // buffer of that file (read from it later, or by another Beeline) has not read what it gets now: that buffer has changes
    // not written, and write does not write over the file
    private static (string? Source, string Baseline)? PlaceAfter(UndoStep step, Buffers.Buffer buffer, bool redo)
    {
        if (step.Written is not { } write) return null;
        var (target, before, after) = step.Files[0];
        var (from, to) = redo ? (write.Was, write.Now) : (write.Now, write.Was);
        return buffer.Id == write.Id && (buffer.Source, buffer.Baseline) == from ? to
            : buffer.Source is { } source && FileOperations.SameFile(source, target) && buffer.Baseline == Buffers.Hash(redo ? before : after)
                ? (source, string.Empty)
                : null;
    }

    // Before a step is undone or redone: the buffer is said to have changes not written, when it can have the only copy of the
    // text the step takes out of a file, or is written to another file after it. So when Beeline is stopped in between, or
    // the rest cannot be written, no text is taken for written that is in no file. The buffer marked, and the place it has
    // after the step (null: not marked, no buffer, or one with another text). Problem: what went wrong, nothing is to be done
    private static ((Buffers.Buffer Buffer, string? Source, string Baseline)? Marked, string? Problem) MarkBuffer(UndoStep step, bool redo)
    {
        if (Buffers.InfoProblem(Buffers.Main) is { } problem) return (null, Lang.F("{0} cannot be read: {1}", Buffers.InfoPath(Buffers.Main), problem));
        if (Buffers.Of(Buffers.Main) is not { } buffer) return (null, null);
        var (content, tooLarge) = KeptForUndo(buffer.Path);
        var place = PlaceAfter(step, buffer, redo);
        var touched = content is null ? !tooLarge
            : content.Length > 0 && step.Files.Exists(file => !Buffers.IsBufferPath(file.Path) &&
                (content.AsSpan().SequenceEqual(file.Before) || content.AsSpan().SequenceEqual(file.After)));
        if (place is null && !touched) return (null, null);
        var after = place ?? (buffer.Source, buffer.Baseline);
        var result = Buffers.Put(buffer, buffer.Source, string.Empty);
        if (result == DialogText.Success) return ((buffer, after.Source, after.Baseline), null);
        Buffers.Put(buffer, buffer.Source, buffer.Baseline);
        return (null, result);
    }

    // And after it: the place the buffer has then. With changes not written when the file does not have the text (asked from
    // the disk: two paths can lead to one file), and with none when it has
    private static (string? Source, string Baseline) SettleBuffer((Buffers.Buffer Buffer, string? Source, string Baseline) marked)
    {
        var (buffer, source, baseline) = marked;
        var (content, tooLarge) = KeptForUndo(buffer.Path);
        // (too large for undo, so it is none of the texts taken out; not read: it may be the only copy)
        if (content is null) baseline = tooLarge ? baseline : string.Empty;
        else if (source is not null && IsNow(source, content)) baseline = Buffers.Hash(content);
        else if (content.Length > 0 && baseline == Buffers.Hash(content)) baseline = string.Empty;
        // (not written: the mark stays in the info, and the next start asks before the buffer is thrown away)
        Buffers.Put(buffer, source, baseline);
        return (source, baseline);
    }

    // The oldest steps let go: past the setting (also made smaller meanwhile), or past UndoMaxBytes in all (the
    // newest step is kept). By when they were made: a write is below older changes of the buffer, and is not let go before
    // them. A write undone is not let go: the text it wrote may be nowhere else
    private void LetGo()
    {
        while (_undo.Count > Shell.UndoSteps) _undo.Remove(_undo.MinBy(step => step.Made) ?? _undo[0]);
        while (_undo.Count > 1 && _undo.Sum(step => step.Bytes) + _redo.Sum(step => step.Bytes) > UndoMaxBytes)
        {
            _undo.Remove(_undo.MinBy(step => step.Made) ?? _undo[0]);
        }

        while (_redo.Count > Shell.UndoSteps && _redo[0].Written is null) _redo.RemoveAt(0);
    }

    // A file of a step that is not as the step left it (undo) or found it (redo), told: then nothing of the step is
    // written (null: all are)
    private static string? Changed(UndoStep step, bool redo)
    {
        foreach (var (path, before, after) in step.Files)
        {
            if (IsNow(path, redo ? before : after)) continue;
            // (a write kept in redo for a file gone since: made again)
            if (redo && step.Written is not null && before.Length == 0 && !File.Exists(path) && !System.IO.Directory.Exists(path)) continue;
            return !File.Exists(path)
                ? redo
                    ? Lang.F("{0} is no longer there: {1} is not redone", path, step.Command)
                    : Lang.F("{0} is no longer there: {1} is not undone", path, step.Command)
                : redo
                    ? Lang.F("{0} has changed since it was undone: {1} is not redone", path, step.Command)
                    : Lang.F("{0} has changed since: {1} is not undone", path, step.Command);
        }

        return null;
    }

    // The files of a step written as it found them (undo) or left them (redo), the last file first ("lines ... cut" put
    // the lines in, then took them out): each file with what it had. A file that cannot be written: the files of the step
    // written already are put back as they were, and the buffer marked, so the step stays whole (null, and told)
    private List<(string Path, byte[] Was)>? WriteFilesOf(UndoStep step, bool redo, (Buffers.Buffer Buffer, string? Source, string Baseline)? marked)
    {
        var written = new List<(string Path, byte[] Was)>();
        foreach (var (path, before, after) in Enumerable.Reverse(step.Files))
        {
            try
            {
                FileIo.WriteAllBytesSafe(path, redo ? after : before);
                written.Add((path, redo ? before : after));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Error(Lang.F("{0} cannot be written: {1}", path, e.Message));
                if (marked is { } kept) Buffers.Put(kept.Buffer, kept.Buffer.Source, kept.Buffer.Baseline);
                foreach (var (back, was) in written)
                {
                    try
                    {
                        FileIo.WriteAllBytesSafe(back, was);
                    }
                    catch (Exception again) when (again is IOException or UnauthorizedAccessException)
                    {
                        Error(Lang.F("{0} cannot be written: {1}", back, again.Message));
                    }
                }

                return null;
            }
        }

        return written;
    }

    // "undo", "undo 3": the newest step put back, or the newest 3, one after another (stops at one that cannot be)
    private void Undo(string argument, bool redo)
    {
        var steps = 1;
        if (argument.Trim().Length > 0 && !(IsNumber(argument.Trim(), out steps) && steps >= 1))
        {
            Error(redo ? Lang.T("Give how many: redo, redo 2") : Lang.T("Give how many: undo, undo 3 (changes lists them)"));
            return;
        }

        LetGo();
        var from = redo ? _redo : _undo;
        if (from.Count == 0)
        {
            Line(redo
                ? Lang.T("Nothing to redo")
                : _redo.Count > 0
                    ? Lang.T("Nothing more to undo (redo does it again)")
                    : _changeLost
                        ? Lang.T("Nothing to undo: the changes made here cannot be undone")
                        : Lang.T("Nothing to undo: no file has been changed since Beeline started"));
            return;
        }

        var changed = new List<Item>();
        var here = (_file, _line);
        UndoStep? done = null;
        var unwritten = false;
        for (var i = 0; i < steps && from.Count > 0; i++)
        {
            var step = from[^1];
            var problem = Changed(step, redo);
            (Buffers.Buffer Buffer, string? Source, string Baseline)? marked = null;
            if (problem is null) (marked, problem) = MarkBuffer(step, redo);
            if (problem is not null)
            {
                Error(problem);
                Finish(changed);
                return;
            }

            if (WriteFilesOf(step, redo, marked) is not { } written)
            {
                Finish(changed);
                return;
            }

            changed.AddRange(written.Select(file => new Item(file.Path, false)));
            _changedFiles.AddRange(written.Select(file => Path.GetFullPath(file.Path)));
            from.RemoveAt(from.Count - 1);
            (string? Source, string Baseline)? settled = marked is { } waiting ? SettleBuffer(waiting) : null;
            // ("write" left $file and $line as they were, and so does undoing it)
            if (step.Written is not { } write)
            {
                done = step;
            }
            else
            {
                unwritten = true;
                // (the place the buffer has now, for the other way to find: it can have been given changes not written)
                if (settled is { } place && marked!.Value.Buffer.Id == write.Id)
                {
                    step = step with { Written = redo ? write with { Now = place } : write with { Was = place } };
                }
            }

            // (half of a step that a buffer had a part in: not redone)
            if (step.NoRedo) ForgetRedoAfter(step);
            // (done again or put back now: the newest step, so a step done long before is let go first, not this one)
            else (redo ? _undo : _redo).Add(step with { Made = ++_stepsMade });
            // English: the log (the command by name only)
            EventLog.Add(DialogText.LogShell + (redo ? ": redo: " : ": undo: ") + EventLog.CommandName(step.Command));
            Line(redo ? Lang.F("Redone: {0}", step.Command) : Lang.F("Undone: {0}", step.Command));
        }

        Finish(changed);

        // The files written are the last list ("open 1"), the first of them $file. $file and $line ("@") go back
        // where they were before the step undone last, or where the step redone last left them
        void Finish(List<Item> files)
        {
            if (files.Count > 0) LastList = [.. files.DistinctBy(item => item.Path)];
            // (the cursor and the selection where they were before the command undone last, or after the command redone last)
            if (done is not null) MarksBack(files, redo ? done.MarksNow : done.MarksWas, here._file);
            if (done is null) (_file, _line) = here;
            // (no $file before the command: the line it left is no line of the file as it is now)
            else if ((redo ? done.Now : done.Was) is { File: { } file } place)
            {
                _file = file;
                _line = place.Line;
            }
            else _line = null;

            // (a write undone or redone: the line can be past the end of the file now)
            if (unwritten && _file is not null && _line > (LineCount(_file).Count ?? 0)) _line = null;
        }
    }

    // After undo or redo: the cursor and the selection, as a pair, as they were before the command (undo) or after it
    // (redo), in the files undone or redone, which are as they were then again: an undone put leaves the cursor where the
    // text started, an undone cut the text selected again, a redone put the cursor after the text. When nothing was kept
    // there (no cursor yet before a put), any cursor and selection in those files are let go, so the next * starts a new
    // cursor; what was kept but does not fit the files now (changed meanwhile) leaves them as they are, told at the next
    // use. A cursor back in another file than the one worked on is told
    // ("files": the files undone or redone; "worked": $file before undo or redo)
    private void MarksBack(List<Item> files, Marks marks, string? worked)
    {
        bool Undone(string path) => files.Any(file => FileOperations.SamePath(file.Path, path));
        // (the cursor or the selection now in a file undone: they go, and the ones kept come back, also from another file)
        var goes = (_cursor is { } now && Undone(now.Path)) || (_selection is { } held && Undone(held.Path));
        if (marks.Cursor is { } at && (Undone(at.Path) || goes) && LinesNow(at.Path) is { } lines)
        {
            var (selection, cursor) = (_selection, _cursor);
            _selection = marks.Selection is { } was && FileOperations.SamePath(was.Path, at.Path) && Holds(was, lines) ? was : null;
            // (a cursor at the start of a selection: with the selection alone, IsAt)
            if (IsAt(lines, at))
            {
                _cursor = at;
                if (worked is null || !FileOperations.SamePath(worked, at.Path)) Line(Lang.F("The cursor is back in {0}", Buffers.Shown(at.Path)));
                return;
            }

            (_selection, _cursor) = (selection, cursor);
            // (kept in a file undone, but it does not fit the file now, changed meanwhile: left as they are, and told at the
            // next use)
            if (Undone(at.Path)) return;
        }

        if (goes)
        {
            _cursor = null;
            _selection = null;
        }
    }

    // The marks a step keeps: a selection only in a file of the step, as its text can be large; the cursor is kept, a line
    // at most (undo can put it back also in a file the step did not change). The cursor of a selection not kept gets the
    // line it is in, so it can come back alone
    private Marks KeptOf(Marks marks, List<(string Path, byte[] Before, byte[] After)> files)
    {
        if (marks.Selection is not { } selection || files.Any(file => FileOperations.SamePath(file.Path, selection.Path))) return marks;
        var cursor = marks.Cursor is { Line: null } at && LinesNow(at.Path) is { } lines && at.At.Line <= lines.Count
            ? at with { Line = lines[at.At.Line - 1] }
            : marks.Cursor;
        return new Marks(cursor, null);
    }

    // The file has this content now (its length first, so a file that grew is not read)
    private static bool IsNow(string path, byte[] content)
    {
        try
        {
            return File.Exists(path) && FileOperations.FileLength(path) == content.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(content);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // "changes": the steps undo goes back through, the newest first and numbered ("undo 3" undoes the 3 newest), and
    // those redo does again
    private void ListChanges()
    {
        LetGo();
        if (_undo.Count == 0 && _redo.Count == 0)
        {
            Line(_changeLost
                ? Lang.T("Nothing to undo: the changes made here cannot be undone")
                : Lang.T("No changes to undo: no file has been changed since Beeline started"));
            return;
        }

        if (_undo.Count > 0) _otherList = "changes";
        var width = Math.Max(_undo.Count, 1).ToString().Length;
        for (var i = 0; i < _undo.Count; i++)
        {
            Row(i + 1, width, _undo[^(i + 1)].Command);
        }

        if (_redo.Count == 0) return;
        Line(Lang.T("Undone (redo does them again):"));
        for (var i = 0; i < _redo.Count; i++) Line("    " + _redo[^(i + 1)].Command);
    }
}
