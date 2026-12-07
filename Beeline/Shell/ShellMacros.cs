using System.Globalization;

namespace Beeline;

/// <summary>
/// "macro": a command kept for each of the keys 1 to 64 (Macros), set, listed, searched, taken off and run. A number alone at the
/// prompt ("3") is the short form of "macro 3"
/// </summary>
internal sealed partial class ShellSession
{
    // A macro runs now: a macro in it is refused, as it could run itself
    private bool _inMacro;

    // How deep in runs the macro that runs now started: exit at that depth is the exit of the macro itself
    private int _macroRunDepth;

    // "macro": the keys and their commands; "macro 3 = peek notes.md +40": a command kept for the key 3, as typed (a
    // $name in it is put in each time it runs); "macro 3": the command of the key 3 run; "macro -d 3": taken off
    private void Macro(string argument)
    {
        var typed = (_typedArgument ?? argument).Trim();
        var words = Words(typed);
        if (words.Count == 0)
        {
            ListMacros(null);
            return;
        }

        // "macro filter run": the macros with the text in the command (or a pattern: "run *.txt")
        if (FilterOf(typed) is { Full: false } asked)
        {
            if (asked.Text.Length == 0)
            {
                Error(Lang.T("Give a text: macro filter notes (or notes*)"));
                return;
            }

            ListMacros(asked.Text);
            return;
        }

        if (words[0] == "-d")
        {
            if (words.Count != 2 || !Macros.IsKey(words[1], out var removed))
            {
                Error(KeyRefused);
                return;
            }

            if (!MacrosRead()) return;
            if (Macros.Get(removed) is null)
            {
                Error(Lang.F("Macro {0} holds no command: macro {0} = peek notes.md", removed));
                return;
            }

            Macros.Set(removed, null);
            if (Failed(Macros.Save())) return;
            EventLog.Add(DialogText.LogShell + ": macro -d"); // English: the log (never the command)
            Line(Lang.F("Macro {0} taken off", removed));
            return;
        }

        // ("3 = peek notes.md", also "3=peek notes.md": the key before the "=")
        var equals = typed.IndexOf('=', StringComparison.Ordinal);
        var keyText = (equals < 0 ? words[0] : typed[..equals]).Trim();
        if (!Macros.IsKey(keyText, out var key))
        {
            Error(KeyRefused);
            return;
        }

        if (equals < 0)
        {
            if (words.Count > 1)
            {
                Error(Lang.T("Give = before the command: macro 3 = peek notes.md"));
                return;
            }

            RunMacro(key);
            return;
        }

        var command = typed[(equals + 1)..].Trim();
        if (command.Length == 0)
        {
            Error(Lang.T("Give a command after =: macro 3 = peek notes.md"));
            return;
        }

        if (!MacrosRead()) return;
        Macros.Set(key, command);
        if (Failed(Macros.Save())) return;
        EventLog.Add(DialogText.LogShell + ": macro set"); // English: the log (never the command)
        Line(Lang.F("Macro {0} = {1}", key, ControlsAsMarks(command)));
    }

    // The command of a key, written out and run as if it was typed (each change a step of undo); kept as typed by again
    // as the number. A macro in it is refused
    private void RunMacro(int key)
    {
        if (_inMacro)
        {
            Error(Lang.T("A macro cannot run a macro: it could run itself"));
            return;
        }

        if (!MacrosRead()) return;
        if (Macros.Get(key) is not { } command)
        {
            Error(Lang.F("Macro {0} holds no command: macro {0} = peek notes.md", key));
            return;
        }

        Line(ControlsAsMarks(command));
        var typedBefore = _typed;
        var nextBefore = _runNext;
        _typed = false;
        _inMacro = true;
        _macroRunDepth = _runDepth;
        // (in a script, the lines after the macro are commands of the script: input in the macro does not take them, and
        // the macro still runs in a script, where get and input -e are refused)
        _runNext = nextBefore is null ? null : () => null;
        try
        {
            // ("exit" in a macro ends nothing: told by exit, as Beeline is left by exit typed)
            RunLine(command);
        }
        finally
        {
            _inMacro = false;
            _typed = typedBefore;
            _runNext = nextBefore;
        }
    }

    // What is told for a key that is no key of a macro
    private static string KeyRefused =>
        Lang.F("Give a key from 1 to {0}: macro 3 = peek notes.md, macro 3, macro -d 3", Macros.Count);

    // "macro": the keys 1 to 64 and the command of each ("-" for none), as the rows of help, in pages as a long output
    // is. "macro filter text": only the macros with the text in the command (a pattern with * and ?: the whole command)
    private void ListMacros(string? filter)
    {
        if (!MacrosRead()) return;
        if (Macros.All().Count == 0)
        {
            Line(Lang.T("No macros yet: macro 1 = pb intro keeps a command for the key 1"));
            return;
        }

        if (filter is not null)
        {
            var found = Macros.All().Where(macro => ShellCompletion.IsPattern(filter)
                ? ShellCompletion.PatternFits(filter, macro.Command)
                : macro.Command.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0)
            {
                Line(Lang.F("No macros with {0} in them", filter));
                return;
            }

            CommandRows([.. found.Select(macro => (macro.Key.ToString(CultureInfo.InvariantCulture), ControlsAsMarks(macro.Command)))], "  ");
            return;
        }

        CommandRows([.. Enumerable.Range(1, Macros.Count).Select(key => (key.ToString(CultureInfo.InvariantCulture),
            Macros.Get(key) is { } command ? ControlsAsMarks(command) : "-"))], "  ");
    }

    // The macros, read from the file now; false (and told) when it cannot be read: what is kept is not known
    private bool MacrosRead()
    {
        Macros.Load();
        return ListRead(Macros.IsUnreadable, Macros.FileName);
    }
}
