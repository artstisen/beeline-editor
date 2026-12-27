using System.Globalization;
using System.Text.RegularExpressions;

namespace Beeline;

/// <summary>
/// The commands of the shell (the table in Commands.cs). Each takes what it works on as its argument: a
/// path, a name, or the number of a row of the last list shown
/// </summary>
internal sealed partial class ShellSession
{
    /// <summary>
    /// The rows of help of the commands, in groups by what they do, each under a heading (looked up when shown: the
    /// language can change). The rows that start with a line or a sign of peek ("+12 text", "/text") are in the groups
    /// too, and help lists them with the short forms
    /// </summary>
    internal static List<HelpGroup> CommandGroups() =>
    [
        new(Lang.T("Directories"),
        [
            new("pwd", Lang.T("Show the directory you are in")),
            new("ls [-a] [-l] [-d] [-s] [dir|n]", Lang.T("List a directory (-a: hidden ones too, -l: full paths)")),
            new("ls -d, ls -s", Lang.T("Show when each file was last changed, and the size")),
            new("cd [dir|file|n]", Lang.T("Go to a directory, or the directory of a file (alone: home)")),
            new("cd -", Lang.T("Go back to the directory before this one ($prev)")),
            new("up", Lang.T("Go to the directory above")),
            new("home", Lang.T("Go to your home directory")),
            new("data", Lang.T("Go to Beeline's data directory (settings, lists, log)")),
            new("protect [on|off]", Lang.T("Let the commands change Beeline's own files, until Beeline ends (off)")),
            new("protect", Lang.T("Tell whether Beeline's own files are protected"))
        ]),
        new(Lang.T("Looking into files"),
        [
            new("open file|n [+line]", Lang.T("Make a file $file and show the lines (from +line)")),
            new("open [+line]", Lang.T("Show $file again, at the line you are at (or from +line)")),
            new("print [lines|@]", Lang.T("Print the line you are at, or lines of $file (p 4-6): a plain print, not a peek")),
            new("print file|n lines", Lang.T("Print lines of another file: $file stays the same (p notes.md 4-6)")),
            new("print [file] top|middle|bottom", Lang.T("Print the lines that fit in the window at the top, middle or bottom")),
            new("print [file] all", Lang.T("Print all lines of a file")),
            new("print [file] /text", Lang.T("Print every line with the text, with the numbers (print / a/b: a text with /)")),
            new("print again", Lang.T("Print the lines printed last again, as the file is now (pp)")),
            new("peek file|n [lines]", Shell.PeekLinesAuto
                ? Lang.T("Show the lines of a file (as many as fit, 40, 100-120, or +100 30)")
                : Shell.PeekLines == 1
                ? Lang.T("Show the lines of a file (the first line, 40, 100-120, or +100 30)")
                : Lang.F("Show the lines of a file (the first {0}, 40, 100-120, or +100 30)", Shell.PeekLines)),
            new("peek [file|n] +|++|-|--", PeekStepText()),
            new("peek -w [file|n] [lines]", Lang.T("Show blank space: a space as ., a tab as >, a line end as $")),
            new("peek -n [file|n] [lines]", Lang.T("Show the line numbers for this peek (set peeknumbers false hides the numbers)")),
            new("peek += n, peek -= n", Lang.T("Make the last peek n lines taller or shorter (this window only)")),
            new("Enter", Lang.T("After a peek: move the window on, enterstep lines (set peekenter false: off)")),
            new("Shift+Enter", Lang.T("After a peek: move the window up, enterstep lines")),
            new("peek = n, peek =", Lang.T("Make the peek n lines high, or as peeklines; peek save keeps the window")),
            new("peek [file|n] top|middle|bottom|n%", Lang.T("Show the top, middle, end, or from n% down")),
            new("peek [file|n] all", Lang.T("Show the whole file; the window stays the same")),
            new("peek save [name]", Lang.T("Keep the window of the last peek, to come back to (ps)")),
            new("peek save -d [name]", Lang.T("Delete a window kept")),
            new("peek saved filter|-t text", Lang.T("List windows kept: a text in the name or path, or the lines")),
            new("peek back [name|n]", Lang.T("Show a window kept again (pb; peek saved lists the windows kept)")),
            new("peek recall", Lang.T("Back to the window the file was opened with (pr; again: back)")),
            new("peek unmark", Lang.T("Last peek again without the marks of a search (.!)")),
            new("peek +line", Lang.T("Peek the last file again from a line (peek +120)")),
            new("+ n, - n, ++ n, -- n", Lang.T("Move the window n steps (+ 20)")),
            new("peek, .", Lang.T("Show the last peek again, as the file is now")),
            new("peek [file|n] /text", Lang.T("Show the first line with the text")),
            new("peek -x [file|n] /pattern", Lang.T("Show the first line a regular expression matches")),
            new("/, ?", Lang.T("Next match (/), or the one before (?)")),
            new("/text", Lang.T("Search the file peeked last (peek / text)")),
            new("find [-l|-f|-b|-d] [name] [-t text]", Lang.T("Find files here and below, by name (*.md) and by text")),
            new("find -f, find -b", Lang.T("Show the folder and name, or the name only")),
            new("find -d", Lang.T("Show when each file was last changed")),
            new("find -h [name] [-t text]", Lang.T("Find files here only, not in the directories below")),
            new("find [-l|-f|-b|-d]", Lang.T("Show the last search again, as found")),
            new("find -r", Lang.T("Search again for the same, in the same place")),
            new("find -x [pattern] [-t pattern]", Lang.T("Find by regular expressions: the name, the text")),
            new("find|recent|hist ... >|>> $name", Lang.T("Keep the paths of the rows shown in a register (>>: add to the register)")),
            new("info [file|n]", Lang.T("Describe a file or directory (alone: this one)")),
            new("split", Lang.T("Show the last split again, or the file you are at and the file before, one above the other")),
            new("split file|n [lines] [file|n [lines]]", Lang.T("Show two files one above the other: split notes.md 4-40 plan.md +12")),
            new("diff [-w] file|n file|n", Lang.T("Compare two files, as git diff does (-w: blank space not compared)")),
            new("diff [-w]", Lang.T("Compare the file of $buffer with the buffer: what write would change"))
        ]),
        new(Lang.T("Files and directories"),
        [
            new("new name", Lang.T("Make a new, empty file here (.md if no extension)")),
            new("mkdir name", Lang.T("Make a new directory here")),
            new("rename file|n name", Lang.T("Give a file or directory a new name")),
            new("copy file|n dir|n", Lang.T("Copy a file or directory into a directory")),
            new("move file|n dir|n", Lang.T("Move a file or directory into a directory")),
            new("move|copy 1-5|2,4,7 dir|n", Lang.T("Move or copy rows of the last list (move asks first)")),
            new("delete file|n", Lang.T("Delete a file or directory, to the trash (del)")),
            new("convert file|n", Lang.T("Show the encoding, byte order mark and line endings of a file")),
            new("convert file|n utf8", Lang.T("Convert to UTF-8 (from UTF-16, UTF-32, Windows-1252), asked first")),
            new("convert file|n bom on|off", Lang.T("Save with a byte order mark, or without one, asked first")),
            new("convert file|n lf|crlf", Lang.T("Make all line endings LF or CRLF, asked first"))
        ]),
        new(Lang.T("Buffer"),
        [
            new("buffer [file|n|new]", Lang.T("Work on a copy of a file, or a new text (e): $buffer")),
            new("write [file]", Lang.T("Write the buffer to the file the buffer came from, or to another (w)")),
            new("drop", Lang.T("Throw the buffer away (asks when the buffer has changes not written)")),
            new("set startbuffer false", Lang.T("No empty buffer made when Beeline starts"))
        ]),
        new(Lang.T("Changing lines"),
        [
            new("[file|n]", Lang.T("Left out: $file (a line alone with +: lines +12 upper)")),
            new("insert [file|n] top|bottom|+line [text]", Lang.T("Put a line of text in a file")),
            new("insert @ [text]", Lang.T("Put a line of text after the line you are at")),
            new("+12", Lang.T("Show $file from line 12 (+4-6: those lines)")),
            new("+12 text", Lang.T("Put the text in $file as line 12 (as insert)")),
            new("+_ text", Lang.T("Put the text in $file after the last line (+^ text: before the first)")),
            new("+12! text", Lang.T("Put the text in place of line 12 (+4-6!, +4,7! too; as change)")),
            new("+12= old new", Lang.T("Replace a text in line 12 (+4-6=, +4,7= too; as lines)")),
            new("+12/text", Lang.T("Show the words of line 12, those with the text in color")),
            new("+12> text", Lang.T("Put the text at the end of line 12, also a blank line (+12<: at the start; +4-6>, +4,7,9> too)")),
            new("+12#", Lang.T("Number the words of line 12 (as words)")),
            new("+.", Lang.T("$line in the place of the number: +. text, +.! text, +.#, +.:9")),
            new("blank [+line] [n]", Lang.T("Put in blank lines after $line, to make room (n: that many)")),
            new("blank [file|n] top|bottom|+line [n]", Lang.T("Put in blank lines at a place in a file")),
            new("input [+line|top|bottom [text]]", Lang.T("Type lines into a file after $line; a line with . ends")),
            new("input file|n [top|bottom|+line [text]]", Lang.T("Type lines into a file: at the bottom (i: top), or as line +line")),
            new("input before [file|n] [top|bottom|+line [text]]", Lang.T("Type lines into a file before $line; a line with . ends")),
            new("input -e [+line|file|n [top|bottom|+line]]", Lang.T("Edit a line at the prompt, then type lines after the line (a -e too)")),
            new("input -e [file|n] [+line] /text", Lang.T("The same, with the cursor on the text in the line")),
            new("input ..", Lang.T("While typing lines: end as . does, and peek the lines typed")),
            new("input .u|.e|.d|.p|.?", Lang.T("While typing lines: last word off, edit or delete last line, show the lines typed")),
            new("input .e n|.d n|.u n|.k|.j", Lang.T("While typing lines: edit or delete line n, take the last word off line n, edit line above, go up, down")),
            // (the keys of Vim, setting editmode: k and j in Normal mode, as .k and .j)
            new("input: Esc, k, j", Lang.T("While typing lines: go up and down the lines typed; changes are kept")),
            new("input: Shift+Enter", Lang.T("While typing or editing lines: break the line at the cursor")),
            new("change [file|n] +line|from-to [text]", Lang.T("Replace lines of a file with text, or delete the lines")),
            new("change [file|n] 42,50,58 [text]", Lang.T("A list of lines and ranges (4-6,9): each becomes the text, or all are deleted")),
            new("retype [file|n] [+line|from-to]", Lang.T("Type lines in place of the lines (alone: $line)")),
            new("retype ... text", Lang.T("With a text after the lines: as change")),
            new("retype: Shift+Enter", Lang.T("While typing or editing lines: break the line at the cursor")),
            new("get [file|n] [+line|from-to]", Lang.T("Edit the lines at the prompt, one by one (g; alone: $line)")),
            new("get [file|n] [+line] /text", Lang.T("Edit the line at the prompt, with the cursor on the text")),
            // (the keys of Vim, setting editmode: o and O in Normal mode, while editing lines with get or input)
            new("get: Esc, o, O", Lang.T("While editing lines: o, O put in a blank line below or above")),
            new("get: Shift+Enter", Lang.T("While typing or editing lines: break the line at the cursor")),
            new("get $out [+line|from-to]", Lang.T("The lines the last command wrote: y copies, Enter to the prompt")),
            new("repeat text", Lang.T("The last insert, change, retype, word, lines or cursor put again, with a new text")),
            new("shift [file|n] lines place", Lang.T("Move lines in a file: under a heading, +line, top or bottom")),
            new("shift! [file|n] lines place", Lang.T("Move lines, and tick or untick any task boxes")),
            new("shift [-s] [file|n] lines up|down [n]", Lang.T("Move lines up or down: by a line, or by n lines")),
            new("shift -s file|n heading place", Lang.T("Move a section: a heading and the lines under the heading")),
            new("lines [file|n] lines > file|n place [copy|cut]", Lang.T("Copy lines to top, bottom, +line or under a heading, also in the same file (cut: move)")),
            new("lines [file|n] lines dup [n]", Lang.T("Copy lines, and put the copy right below (n: that many copies)")),
            new("lines [file|n] lines >|>> $name [copy|cut]", Lang.T("Keep lines in a register (>>: add to the register)")),
            new("lines [file|n] lines start|end text", Lang.T("Put a text at the start or end of lines, with a blank")),
            new("lines [file|n] lines end \", text\"", Lang.T("In quotes: the text as typed, no blank added")),
            new("lines [file] lines unstart|unend text", Lang.T("Take a text off the start or the end of lines")),
            new("lines [file|n] lines replace old new", Lang.T("Replace a text in lines, the rest kept")),
            new("lines [file|n] lines remove text", Lang.T("Remove a text from lines, wherever the text is")),
            new("lines ... replace|remove -x", Lang.T("The text is a regular expression, and \\1 in the new text is a group")),
            new("lines [file|n] lines remove \"\"\"\"", Lang.T("In quotes, \"\" is a quote: this removes every \"")),
            new("lines [file|n] lines at column text", Lang.T("Put a text in lines at a column (words shows the columns)")),
            new("lines [file|n] lines sort [-a|-d]", Lang.T("Sort lines: -a A to Z, capitals first (default), -d Z to A")),
            new("lines [file|n] lines upper|lower|title", Lang.T("Make lines UPPERCASE, lowercase or Title Case")),
            new("lines [file|n] lines bullets|numbers|tasks", Lang.T("Make lines a Markdown list: - item, 1. item, - [ ] item (numbers 5 counts from 5)")),
            new("lines [file|n] lines unlist", Lang.T("Take the list markers and any task boxes off lines")),
            new("lines [file|n] lines squeeze", Lang.T("Make each run of blank lines one blank line")),
            new("lines [file|n] lines join", Lang.T("Join lines into one, a blank between (one line: with the next)")),
            new("lines [file|n] lines break text", Lang.T("Break lines in two: the text starts the new line")),
            new("replace [-n] [-i] [-x] [file|n] old new", Lang.T("Replace a text everywhere in a file (undo takes the change back)")),
            new("replace -n", Lang.T("Show what would change, and ask")),
            new("replace -i", Lang.T("Replace in any letter case")),
            new("replace -x", Lang.T("The old text is a regular expression, and \\1 in the new text is a group")),
            new("trim [file|n]", Lang.T("Remove blank space at line ends (not Markdown line breaks)")),
            new("trim! [file|n]", Lang.T("Remove blank space at line ends, Markdown line breaks too")),
            new("format [file|n]", Lang.T("Format an HTML, CSS or XML file: the indents and line breaks, after a question")),
            new("undo [n]", Lang.T("Undo the last change of a file (insert, change, write ...)")),
            new("redo [n]", Lang.T("Undo the last undo")),
            new("changes", Lang.T("List the changes undo goes back through"))
        ]),
        new(Lang.T("Words and spelling"),
        [
            new("words [-p] [file|n] [line]", Lang.T("Show the words of a line: #number:column, for word")),
            new("words [file|n] [line] /text", Lang.T("Show the words, those with a text in color (keep, keep*; / alone: text of peek)")),
            new("words -p, word -p", Lang.T("A word is all between blanks: give -p to both")),
            new("word [file|n] [line] n|n-m action [text]", Lang.T("Change words by number: replace, before, after, delete")),
            new("word ... upper|lower|title", Lang.T("Make words UPPERCASE, lowercase or Title Case")),
            new("word ... move before|after n", Lang.T("Move the words in the line, before or after word n")),
            new("word file|n line n break", Lang.T("Break the line in two: word n starts the new line")),
            new("word @ n action", Lang.T("@ is the file and line worked on last")),
            new("spell [file|n] [lang]", Lang.T("List the words not in the dictionary (in color in peek): spell da,en sets the languages")),
            new("spell n [m]", Lang.T("Fix row n of the list: pick a suggestion, skip, or add the word (m: suggestion m)")),
            new("spell -a [file|n]", Lang.T("Go through the words not in the dictionary, one at a time")),
            new("spell add word", Lang.T("Add a word to the word list of the first language in spelllang")),
            new("spell off", Lang.T("Show peeks without the colors of spell"))
        ]),
        new(Lang.T("Cursor and selection"),
        [
            new("cursor [line:column]", Lang.T("Show the cursor, or put the cursor at a place of $file: cursor 12:9 (+12:9)")),
            new("cursor line [start|end]", Lang.T("Put the cursor at the start or the end of a line of $file: cursor 12, cursor 12 end (*12, *12$)")),
            new("cursor top|middle|bottom", Lang.T("The cursor to the start of the first, the middle or the last line of $file (*^^, *:, *_)")),
            new("cursor start|end, ^, $", Lang.T("The cursor to the start or the end of the line it is in (*^, *$)")),
            new("cursor +n|-n", Lang.T("The cursor n characters on or back, over the lines (+2w: words, +2W: words between blanks, +1l: lines)")),
            new("cursor += n, -= n", Lang.T("The cursor n columns on or back in the line: it stops at the start and the end of the line")),
            new("cursor up|down|left|right [n]", Lang.T("The cursor n lines up or down, at the same column, or n columns left or right in the line")),
            new("cursor word|back|wordend [-p] [n]", Lang.T("The cursor to the start of the next word, back to the start of the word, or to the end of the word (-p: words between blanks)")),
            new("cursor /text|?text, /, ?", Lang.T("The cursor to the next place with the text, or the one before (/ and ? alone: the text searched for last; */text, *?text)")),
            new("cursor line/text", Lang.T("The cursor to the text, searched for from the start of a line: cursor 12/storm (*12/text, cursor ./text from $line)")),
            new("cursor put text", Lang.T("Put a text at the cursor, and the cursor after it (*! text; *! $date puts the date, & repeats)")),
            new("cursor repeat n text", Lang.T("Put a text at the cursor n times: cursor repeat 20 - (*20! -), cursor repeat 4 \" \" for blanks")),
            new("cursor paste|break", Lang.T("Put $clip at the cursor, or break the line at the cursor (*p, *\\)")),
            new("select line:col-col", Lang.T("Select a part of a line of $file: select 12:9-20 (+12:9-20), select 12:9 5")),
            new("select line:col-line:col, lines", Lang.T("Select over lines: select 12:9-14:3 to column 3 of line 14, select 12-14 whole lines")),
            new("select line [#n-m]", Lang.T("Select a line of $file, or words of a line, numbered as words shows them (select 12 #3-5)")),
            new("select word [-p]", Lang.T("Select the word at the cursor (-p: all between blanks, a link or a piece of code as one word)")),
            new("select /text", Lang.T("Select the next place with the text, after the selection or after the cursor (/ alone: the text searched for last)")),
            new("select grow|shrink [start|end] n", Lang.T("Make the selection larger or smaller at the end or the start (2w: words, 1l: lines; ~+3, ~<-2w)")),
            new("select to end|start|top|bottom", Lang.T("The selection to the end or the start of the line, or of the file, from the cursor when nothing is selected (~$, ~^, ~^^, ~_)")),
            new("select to word|back|wordend [-p] [n]", Lang.T("The selection to the start of the next word, back to the start of the word, or to the end of the word (-p: words between blanks)")),
            new("select to /text", Lang.T("The selection to the end of the next place with the text, the text included (/ alone: the text searched for last)")),
            new("select none", Lang.T("Select nothing (the same as selection clear, ~c)")),
            new("selection", Lang.T("Show the line with the selection marked (~)")),
            new("selection cut|copy|paste", Lang.T("Cut or copy the selection to $clip, or put $clip in place of the selection (~x, ~y, ~p)")),
            new("selection put text", Lang.T("Put a text in place of the selection, or at the cursor (~! text)")),
            new("selection delete|upper|lower|title", Lang.T("Take the selection out, or make the selection UPPERCASE, lowercase or Title Case")),
            new("selection clear", Lang.T("Select nothing, and leave the text unchanged (~c; also select none)"))
        ]),
        new(Lang.T("Settings"),
        [
            new("set [name [value]]", Lang.T("Show the settings, or change one")),
            new("preset", Lang.T("List presets: built-in looks and settings you saved")),
            new("preset name|n [look]", Lang.T("Load a preset (look: the font, frame, colors and texture alone)")),
            new("preset save name", Lang.T("Save all settings as a preset")),
            new("preset show name|n [look]", Lang.T("Show what loading a preset would change")),
            new("preset delete name|n", Lang.T("Delete a preset you saved (asks first)")),
            new("preset back", Lang.T("Undo the last load of a preset (again: redo the load)")),
            new("reset", Lang.T("Reset all settings to the defaults (asks first)")),
            new("reload", Lang.T("Read the settings file and the registers again, after you edit the files")),
            new("set tabspaces 4", Lang.T("Tab stops: a tab typed in input becomes blanks to the next stop (1 to 8)")),
            new("set commandhistory 50", Lang.T("Commands kept for the next start (0: none; at most 200)")),
            new("set infoline @ line * ~ grab split", Lang.T("The parts of the line above the prompt, in the order given (false: no line)")),
            new("set prompt short|full|mode|arrow|none", Lang.T("The prompt: last folder, whole path, [N]> mode, > alone, or nothing")),
            new("set pathline true", Lang.T("The whole path of the directory above the prompt")),
            new("set separator true", Lang.T("A line across the window, with the name of the last list")),
            new("set prompttop true", Lang.T("The prompt and the lines with it at the top, and what the commands show under them")),
            new("set texture true", Lang.T("A texture behind the text (texturecolor, texturestrength ...)")),
            new("set font 2, set fontsize 22", Lang.T("Font (1 or 2), and size of the text (8 to 40)")),
            new("set frame canvas", Lang.T("A frame drawn in the window (system: the frame of the system)")),
            new("set colorscheme nord", Lang.F("Colors of the window: {0}", string.Join(", ", ColorSchemes.All.Select(scheme => scheme.Name)))),
            new("set monochrome green", Lang.F("Window in one color tone: {0}", string.Join(", ", Monochrome.Values))),
            // (the keys of Vim on the line typed, setting editmode)
            new("set editmode vim", Lang.T("The keys of Vim on the line: Normal mode with w, b, ciw, dd, v, u ...")),
            new(" command", Lang.T("A blank in front: the command is not kept"))
        ]),
        new(Lang.T("Registers and the clipboard"),
        [
            new("clip [path|name] file|dir|n|.", Lang.T("Copy a path, or a name, to the clipboard")),
            new("clip text [file|n]", Lang.T("Copy the text of a file to the clipboard")),
            new("clip lines [file|n] lines", Lang.T("Copy lines of a file (4, 4-6, 4,7, +100 20)")),
            new("clip words [-p] [file|n] line n|n-m", Lang.T("Copy words of a line, by the numbers words shows")),
            new("clip lines ... cut", Lang.T("Copy the lines, then take the lines out of the file")),
            new("clip words ... cut", Lang.T("Copy the words, then take the words out of the line")),
            new("clip $name", Lang.T("Copy the value of a register to the clipboard")),
            new("clip $name[n-m]", Lang.T("Copy lines of a register (clip $notes[2-4])")),
            new("clip lines|text $name ...", Lang.T("Lines or all of a register, as of a file (clip lines $notes 2-4)")),
            new("clip ... $clip", Lang.T("The text copied last, in a command")),
            new("path [file|n], name [file|n]", Lang.T("Copy the path, or name, of $file (or of a file)")),
            new("reg [name [text|.|#n]]", Lang.T("Keep a text or a path in a register: $name puts the value in a command")),
            new("reg name += text", Lang.T("Add a text to a register, as lines (reg notes += $peek)")),
            new("reg -d name|all", Lang.T("Take away one register, or all")),
            new("reg -t text", Lang.T("Find registers with a text in the name or value (*, ?)")),
            new("$name[n], $name[n-m]", Lang.T("Line n of a register, or lines n to m (from 1): echo $notes[2]")),
            new("echo text", Lang.T("Write a text, with $names put in (echo $file)")),
            new("calc expression", Lang.T("Calculate: + - * / % ^ ( ), the result kept in $calc")),
            new("calc expression > $name", Lang.T("Also keep the result in a register (>>: add to the register)")),
            new("file [file|n [line]]", Lang.T("Set $file to a file or row (file 3), or show $file")),
            new("line [n|top|bottom]", Lang.T("Set $line, the line of $file for @ (line 3), or show $line and the length of the line")),
            new("file file|n > $name", Lang.T("Keep the full path of a file in a register"))
        ]),
        new(Lang.T("Lists"),
        [
            new("history [-l] [-s] [-f] [-n]", Lang.T("List the files changed (hist, h), options as for recent")),
            new("history [-l|-s|-f|-n] filter text [-t text]", Lang.T("Show the files changed with a text in the path (or *.md)")),
            new("recent [-l] [-s] [-f] [-n]", Lang.T("List the latest files (-s sizes, -f folder/name, -n by name)")),
            new("recent -p [-l] [-f] [-n]", Lang.T("List the latest peeks alone (in recent: after the files)")),
            new("recent|hist ... -t text", Lang.T("Only the files with a text in a line, and the line (-t *: line 1)")),
            new("nav", Lang.T("List the files worked on, the newest first: open 3 opens row 3")),
            new("nav back|forward [n]", Lang.T("Go to the file worked on before, or after (< and >, <3)")),
            new("tag name", Lang.T("List the files with a tag (tag alone: the files of $tag)")),
            new("tag -l [name]", Lang.T("The files of a tag with the full paths")),
            new("tag [name] filter|-t text", Lang.T("Files of a tag with a text in the path, or in a line")),
            new("tag add file|n|2,4|2-5 name", Lang.T("Give files a tag (@: the file worked on)")),
            new("tag remove file|n [name]", Lang.T("Take a tag off files (no name: all tags)")),
            new("tag rename name new, tag clear name", Lang.T("Rename a tag, or take the tag off all files")),
            new("tags [-f]", Lang.T("List the tags, or the files with tags (-f)")),
            new("tags clear", Lang.T("Take all tags off all files")),
            new("tags filter|-t text", Lang.T("Files with any tag: a text in the path, or in a line")),
            new("hotlist", Lang.T("List the directory hotlist (hot)")),
            new("hotlist filter text", Lang.T("Show the directories with a text in the path")),
            new("hotlist add|remove [dir|n]", Lang.T("Add a directory to the hotlist (this one), or take a directory off")),
            new("grab [+=] file|rows ...", Lang.T("Grab files for a quick list while Beeline runs: grab 1,3 (rows of the last list)")),
            new("grab", Lang.T("List the files grabbed: open 2 opens one. $grab holds the paths")),
            new("grab remove file|rows, grab clear", Lang.T("Let grabbed files go: grab remove @; grab clear lets all go"))
        ]),
        new(Lang.T("Commands typed before"),
        [
            new("again [n]", Lang.T("List the commands typed, or run one again (!n, !!)")),
            new("again filter text", Lang.T("Show the commands typed that contain a text")),
            new("again edit [n|n-m]", Lang.T("Put commands in a file to change, then run $cmd")),
            new("again n|n-m > $name", Lang.T("Keep commands typed in a register, for run (>>: add)")),
            new("run $name|file", Lang.T("Run commands from a register or file, one per line")),
            new("run $name|file words", Lang.T("Run the commands with words for $1, $2 ... ($*: all the words)")),
            new("run -r n $name|file", Lang.F("Run the commands n times in a row (1 to {0}), until a command fails or is answered no", MaxRunTimes)),
            new("run [-y] $cmd", Lang.T("Show the commands of again edit and ask: run, edit or cancel (-y: run)")),
            new("macro", Lang.F("List macros: commands kept for the keys 1 to {0}", Macros.Count)),
            new("macro filter text", Lang.T("List the macros with a text in the command (or *.txt)")),
            new("macro n = command", Lang.F("Keep a command for the key n, 1 to {0} (macro 1 = pb intro)", Macros.Count)),
            new("macro n", Lang.T("Run the command of macro n (3 alone runs macro 3)")),
            new("macro -d n", Lang.T("Take the command off the key n")),
            new("$name words", Lang.T("A register of one line as the start of a command"))
        ]),
        new(Lang.T("Beeline"),
        [
            new("log [n]", Lang.T("Show the last lines of the log (20)")),
            new("clear", Lang.T("Clear the screen and the rows to scroll back to (also cls)")),
            new("status", Lang.T("Show the values kept: where you are, registers, tags, saved peeks, macros, hotlist, languages, spell files")),
            new("forget", Lang.T("Forget commands typed, recent peeks, $clip, $peek, last search, undo ... (asks)")),
            new("version", Lang.T("Show the version of Beeline")),
            new("about [license]", Lang.T("Show the version and where to read more, or the license")),
            // (the forms used most first: help alone, a command, and a search)
            new("help", Lang.T("How to find commands, search help text, and list groups")),
            new("help command", Lang.T("Tell what a command or a short form does: help peek, help p")),
            new("help -t text", Lang.T("Search help text (help -t start)")),
            new("help short|commands [n]", Lang.T("Show the short forms or the commands, or one group by number (help commands 2)")),
            new("help keys|vim|names|all", Lang.T("Show the keys (vim: the keys of Vim alone), the names set by Beeline, or all of help")),
            new("explain program", Lang.T("Show the commands a short program runs, without running the commands (exp o10p1l20)")),
            new("o10p1l20", Lang.T("A short program: letters typed together, here open 10 and print 1-20")),
            new("exit", Lang.T("Leave Beeline (also quit, q)"))
        ])
    ];

    // The rows of help of the commands, one after another (the groups without the headings)
    internal static IEnumerable<HelpRow> HelpRows() => CommandGroups().SelectMany(group => group.Rows);

    /// <summary>
    /// Run a line typed (a command and what follows it)
    /// </summary>
    /// <returns>False when the shell is to be left</returns>
    internal bool Execute(string line)
    {
        line = line.Trim();
        // (a line starting with "#": a comment, in a file of commands and a register run)
        if (line.Length == 0 || line.StartsWith('#')) return true;
        // "a%+6" is "a % +6": a command typed without blanks between its parts, read with them (JoinedCommand tells
        // which commands and parts). First, so the history, again and the log keep it with the blanks
        line = JoinedCommand.Spaced(line);
        var typedLine = line;
        if (WithRegister(line) is not { } withRegister) return true;
        // (a register that holds a command typed without blanks, "g/storm": read with them, as typed)
        line = JoinedCommand.Spaced(withRegister);

        // "!!", "!3", "again 3": a command typed before, written out and run again (as typed then)
        var again = AgainNumber(line);
        if (again is { } number)
        {
            var kept = CommandHistory.Of();
            // (in a run, the last command kept is the run itself: it would run again and again; in a macro, the number
            // typed for the macro)
            var refused = _runDepth > 0
                ? Lang.T("again, !n and !! are refused in a run: it would repeat itself")
                : _inMacro
                ? Lang.T("again, !n and !! are refused in a macro: they would run the macro itself")
                : number >= 1 && number <= kept.Count
                    ? null
                    // ("again 3-5": a range is kept in a register, not run)
                    : number == 0 && CommandLine.Argument(line).Contains('-')
                    ? Lang.T("again runs one command (again 3): a range of them is kept in a register, again 3-5 > $tidy")
                    : kept.Count == 0
                        ? Terminal
                            ? NoCommandsYet
                            : Lang.T("No commands typed: in a script they are not kept")
                        : kept.Count == 1
                            ? Lang.F("No command {0}: 1 is kept (again lists it)", number)
                            : Lang.F("No command {0}: {1} are kept (again lists them)", number, kept.Count);
            if (refused is not null)
            {
                // English: the log (by name, as other commands)
                EventLog.AddCommand(DialogText.LogShell, "again");
                NewPage();
                Error(refused);
                return true;
            }

            typedLine = kept[number - 1];
            NewPage();
            Line(typedLine);
            // ("$w X" as it was typed: the register put in)
            if (WithRegister(typedLine) is not { } keptLine) return true;
            // (a register set since then: not another command typed before)
            if (AgainNumber(keptLine) is not null)
            {
                Error(Lang.T("again, !n and !! are refused in a run: it would repeat itself"));
                return true;
            }

            // (a command kept typed without blanks, from a register: read with them, as when it was typed)
            line = JoinedCommand.Spaced(keptLine);
        }

        // Typed at the prompt: kept for Up and Down and for "again" (the command an "again" ran, not the "again";
        // "$w notes.md 12" as typed)
        if (_typed && !_notKept && !CommandLine.Name(again is null ? line : typedLine).Equals("again", StringComparison.OrdinalIgnoreCase))
        {
            CommandHistory.Add(typedLine);
            // (and in commandhistory.txt, for the next start)
            ShellHistory.Add(typedLine);
        }

        // By name only (never what follows it: a path, a name, the value of a register)
        EventLog.AddCommand(DialogText.LogShell, line);
        // "+12 text": insert $file +12 text (PlusCommand tells which commands)
        PlusCommand.Read? plus = null;
        if (PlusCommand.Is(line))
        {
            NewPage();
            plus = PlusOf(line);
            if (plus is null)
            {
                // (a change refused: nothing for &, which would else repeat the one before)
                if (PlusCommand.IsChange(line)) _repeat = null;
                return true;
            }

            line = plus.Value.Command;
        }

        // A short form ("hist -n", "a", "pb", "+ 20", "/storm"): the verbose command it is short for, which runs as if
        // typed (CommandLanguage.ShortForm). Then RunCommand knows only verbose names. Undo names the step as typed
        var stepName = line;
        if (plus is null && CommandLanguage.ShortForm(line) is { } shortForm)
        {
            if (shortForm.Problem is { } refused)
            {
                NewPage();
                Error(refused);
                // (from a file of commands or a pipe, the lines of text of an input refused, "a before", are skipped)
                var refusedName = CommandLine.Name(line);
                // (a put at the cursor refused, "*!" or "*3!" without a text: nothing for &, which would else repeat the one
                // before)
                if (refusedName.StartsWith('*') && refusedName.EndsWith('!')) _repeat = null;
                _inputExpected = !Terminal && _runNext is null &&
                                 ReadsLines(refusedName.Length == 1 ? refusedName : refusedName.ToLowerInvariant(), CommandLine.Argument(line));
                return true;
            }

            line = shortForm.Command!;
        }

        // "o10p1l20": a program of the short language, its verbose commands run one after another (CommandLanguage). A
        // command runs as typed
        if (plus is null && ProgramOf(line) is { } program) return RunProgram(program);

        // (the file of the registers edited by hand since: read again, so $name and reg use what is in it)
        ShellRegisters.Refresh();
        // $name: the value of the register, or of a name set by Beeline ($clip, $peek, $pwd, $file, $date ...): in the
        // paths a value with blanks is one word; the text of insert, change, reg and set, and what find and
        // run take, as it is. ("help $clip" tells of it: nothing is put in after help)
        var typed = CommandLine.Name(line);
        // (a command in any letter case, "HELP"; a letter alone, or a word with more than letters that is no command, as
        // typed: a capital is another letter in the short language, so "G" is not g, and "A2" not the program a2)
        var name = typed.Length == 1 || (!typed.All(char.IsLetter) && !Commands.IsKnown(typed.ToLowerInvariant()))
            ? typed
            : typed.ToLowerInvariant();
        var argument = CommandLine.Argument(line);
        // ("input before ...", the short form i: before $line, or at the top of a file given without a place. The word
        // read off, and kept as a flag for WithAt and input)
        _inputBefore = name == "input" && Words(argument) is ["before", ..];
        if (_inputBefore) argument = AfterWords(argument, 1).Trim();
        // (an input from a file of commands or a pipe: until it reads its lines of text, they are skipped if it is
        // refused; in a run the script stops)
        _inputExpected = !Terminal && _runNext is null && ReadsLines(name, argument);
        // ("word @ 9 replace wish": @ is $file at $line)
        // ("words @ /storm", "get +12 /text": the text to look for is apart from the file and the line)
        _phrase = null;
        if (JoinedCommand.TakesText(name, HasEditOption(argument))) (argument, _phrase) = PhraseOf(name, argument);
        if (WithAt(name, argument) is not { } atPutIn)
        {
            NewPage();
            return true;
        }

        argument = atPutIn;
        // (what was typed, before the $names are put in: "run $tidy" is a register, "run $pwd/t.txt" a file; "reg
        // notes += $peek" of an empty $peek is not "reg notes +=" with nothing)
        _typedArgument = _phrase is null ? argument : argument + " " + _phrase;
        // (a "> $name" at the end as typed: one in a value put in, or "> $$name", is text)
        _typedTarget = TakesTarget.Contains(name) && TypedTarget().IsMatch(argument);
        var help = name is "help";
        // ("lines a.md 4-6 > $notes": the register the lines go to, not its value: kept as the name)
        if (name == "lines") argument = ProtectRegisterTarget(argument);
        // ("file plot.md > $other", "calc 2 * 3 > $x", "again 3 > $tidy", "find -t TODO >> $open": the register the
        // result goes to, kept as the name)
        if (TakesTarget.Contains(name)) argument = ProtectTargetAtEnd(argument);
        // ("calc $calc ^ 2": each value one number, in parentheses)
        if (name == "calc") argument = ShellRegisters.Parenthesized(argument);
        // ("get $out": $out is not put in, get takes its lines itself, also more than one)
        var getOut = name is "get" && Words(argument) is [var named, ..] &&
                     named.Equals("$" + ShellRegisters.OutName, StringComparison.OrdinalIgnoreCase);
        // (a macro is kept as typed: a $name in it is put in when it runs)
        var problem = help || getOut || name == "macro" ? null : ExpansionProblem(name, line, _phrase is null ? argument : _typedArgument);
        if (problem is not null)
        {
            NewPage();
            Error(problem);
            // (a command & repeats, refused: nothing for &, which would else repeat the one before)
            if (TextWordsOf(name, Words(argument)) is not null) _repeat = null;
            return true;
        }

        // Put in after the line is split into the command and what follows it, so a value is not trimmed: the blank
        // lines and blanks at the end of $clip stay. ("clip $note" alone copies the value as it is: not put in first,
        // where it would be taken as a path)
        // (a program of the short language is explained as typed: a $name in it is put in when it runs)
        _putText = null;
        _searchText = null;
        if (!help && !getOut && !IsClipOfRegister(line) && name is not ("explain" or "macro"))
        {
            // (the text a command puts in at the cursor or over the selection, and the text it searches for: worked out
            // from the line as typed)
            _putText = PutTextOf(name, argument);
            _searchText = SearchTextOf(name, argument);
            argument = ShellRegisters.Expand(argument, name switch
            {
                // ("c @ text": after @, as change)
                // (input: the text after the place, the first line typed)
                "insert" or "change" or "retype" or "input" when !IsInput(name) || !HasEditOption(argument) => 2,
                // (the text of "repeat new text": the values as they are, as in the text of the command it repeats)
                "repeat" => 0,
                // (the text of "word notes.md 12 9 replace ..." as it is)
                "word" => 4,
                "reg" or "set" => 1,
                // ("run $tidy": its lines as they are)
                // ("echo $file and $date": the values as they are)
                // ("calc $calc * 2": the value as it is)
                "find" or "run" or "echo" or "calc" => 0,
                // (the text of "lines todo.md 4 start ..." as it is)
                "lines" => LinesWords(argument),
                // (the text of "cursor put ...", "cursor repeat 20 ..." and "selection put ..." as it is, as in insert)
                "cursor" or "selection" => TextWordsOf(name, Words(argument)) ?? (name == "selection" && Words(argument) is [var put, ..] &&
                    put.Equals("put", StringComparison.OrdinalIgnoreCase) ? 1 : SearchWord(name, Words(argument)) ?? int.MaxValue),
                // (the text of "select /text" and "select to /text" as it is)
                "select" => SearchWord(name, Words(argument)) ?? int.MaxValue,
                // (the texts of "replace notes.md old new" as they are)
                "replace" => ReplaceWords(argument),
                _ => int.MaxValue
            });
            // (the text of "words 12 /the $name": the values as they are)
            if (_phrase is not null) _phrase = ShellRegisters.Expand(_phrase, 0);
        }

        // (the line of the command typed is the first row of its page)
        NewPage();
        // ("+12! $name" without a value: not a line deleted, as change without a text does)
        if (plus is { Sign: "!" } replaced && AfterWords(argument, 2).Length == 0)
        {
            _repeat = null;
            Error(NoTextFor(replaced.Lines));
            return true;
        }

        // (a command shows a peek window, or not: Enter on an empty line after it moves the window on, or does nothing)
        _peekShown = false;
        // (the files the command changes: one step for undo, named by the line as typed, or by the command a line as
        // "+12 text" is)
        var outer = StartStep();
        // (where $file and $line were: undo puts them back there, redo where the command left them; and the cursor and the
        // selection)
        var was = (_file, _line);
        var marksWas = new Marks(_cursor, _selection);
        // (the directory before the command: when the command goes to another, that is the one "cd -" goes back to)
        var directoryBefore = Directory;
        // (kept for the command it runs in: a "run" that renamed the directory the shell is in, then ran more)
        var outerFollowed = _directoryFollowed;
        _directoryFollowed = false;
        var outerChanged = _changedFiles;
        // (the words numbered before the command: one it numbered itself, as "clip words ... cut" does, is kept)
        var wordsBefore = _wordsShown;
        _changedFiles = [];
        // (a command on the file of "again edit": $file and $line put back when it ends)
        var outerTouched = _commandsTouched;
        _commandsTouched = false;
        var outerCommand = _command;
        _command = (true, was._file);
        var commandsBefore = _commandsRun;
        // (the text the command puts in, worked out from the line as typed: & keeps the command also when the text is blanks
        // alone from a register, gone from the words)
        var putTyped = _putText is { Length: > 0 };
        bool going;
        try
        {
            going = RunCommand(name, argument);
        }
        finally
        {
            _command = outerCommand;
            if (_commandsTouched) (_file, _line) = was;
            _commandsTouched = outerTouched;
            EndStep(stepName, outer, was, marksWas);
            // ($tag follows the file worked on, when it has tags)
            TagFollowsFile(was._file, name);
            // (a command that makes another file $file adds it to the navigation, nav; a command that ran others, as run or a
            // macro, leaves it to them, so each file is noted once and in the order they were worked on)
            if (++_commandsRun == commandsBefore + 1) NoteVisit(was._file, was._line);
            if (!_directoryFollowed && !FileOperations.SamePath(directoryBefore, Directory)) _previousDirectory = directoryBefore;
            _directoryFollowed |= outerFollowed;
            // (the line "words" numbered can have moved: insert, shift, change, undo ...)
            if (name is not ("word" or "words") && _wordsShown is { } shown && Equals(_wordsShown, wordsBefore) &&
                _changedFiles.Any(path => FileOperations.NameComparer.Equals(path, shown.Path)))
            {
                _wordsShown = null;
            }

            LatestChanged();
            // (a command that changed a file with a text: what "&" repeats with another text)
            KeepForRepeat(name, argument, putTyped);
            _changedFiles = outerChanged;
        }

        // (setting autopeek: the window of the last peek again, when the command changed its file; the commands of a run
        // not each: once, after the run)
        if (going && _runDepth == 0) AutoPeek(name);
        return going;
    }

    // "$op $file": a register of one line that starts with a command ("reg op open") as the start of the command, the rest
    // after it. First, so "$a" with "again 3" is again; the registers read again before. Another line as it is; null (and
    // told) when the register cannot be run so
    private string? WithRegister(string line)
    {
        if (CommandLine.Name(line) is not ['$', .. var start] || !ShellRegisters.IsName(start) ||
            ShellRegisters.IsReserved(start))
        {
            return line;
        }

        ShellRegisters.Refresh();
        if (ShellRegisters.Get(start) is not { } value) return line;
        start = start.ToLowerInvariant();
        if (value.Contains('\n'))
        {
            NewPage();
            Error(Lang.F("${0} has more than one line: run ${0} runs it", start));
            return null;
        }

        value = value.Trim();
        var first = CommandLine.Name(value);
        var rest = CommandLine.Argument(line);
        // (a path or a text in a register is not a command: "$r" of "file x > $r" is not run, and neither is "$r" alone of
        // a text that starts as "+1 for the plan")
        // (a program, or a command typed without blanks, "p2", "o3p1l20", "a%+6": with more than letters in its first word, so
        // a note of words, "do it", is never run; "+1 a note" is told above)
        // (a letter alone as typed: "P 4" is no command)
        // (a form of the cursor or the selection, "*e", "~w": a register holds them as a macro does)
        if (Commands.IsKnown(first.Length == 1 ? first : first.ToLowerInvariant()) || first.StartsWith('!') ||
            // (but not a search of a path, "~/notes/plan.md": a path is no command, as below)
            // (a path is no search: another separator in it, "~/notes/plan.md", or a "." after "~/", "~/plan.md", as only ~
            // starts a home path; "*/end." is a search)
            (first is ['*' or '~', ..] && !(first is [_, '/' or '?', ..] && first.IndexOfAny(['/', '\\'], 2) >= 0) &&
             !(first is ['~', '/', ..] && first.IndexOf('.', 2) >= 0) &&
             CommandLanguage.ShortForm((value + " " + rest).Trim()) is { Problem: null }) ||
            // (a letter of the short language alone, "u", "s" with "$r teh the" typed: never a letter with words, which can be
            // a note, "x 2", "u turn")
            (value.Trim().Length == 1 && CommandLanguage.LetterCommand(first[0]) is not null &&
             CommandLanguage.Interpret((value + " " + rest).Trim()) is { Problem: null, Commands.Count: > 0 }) ||
            (PlusCommand.Is(value) && (rest.Length > 0 || !PlusCommand.HasText(value))) ||
            // (a program and a command typed without blanks start with a letter: a path, "/home/anna/p.md", is no search)
            (char.IsLetter(first[0]) && !first.All(char.IsLetter) && !PlusCommand.Is(value) && CommandLanguage.Interpret(value) is { Problem: null, Commands.Count: > 0 }))
        {
            return (value + (rest.Length > 0 ? " " + rest : string.Empty)).Trim();
        }

        NewPage();
        Error(Lang.F("${0} does not start with a command: put it in one (open ${0})", start));
        return null;
    }

    // The verbose commands of a line that is a program of the short language, or null: a command (or a short form of
    // one, in any letter case, as "HELP"; a letter alone as typed), or a word that does not start with a letter of the language, which is run
    // and told as before. A program that cannot be read is told as an unknown command, and where reading stopped when
    // the word has more than letters in it ("o10y3": a typo of a command, "pek", is told as before), and is an empty
    // list: nothing runs
    private IReadOnlyList<string>? ProgramOf(string line)
    {
        var name = CommandLine.Name(line);
        if (name.Length == 0 || Commands.IsKnown(name) || (name.Length > 1 && Commands.IsKnown(name.ToLowerInvariant())) ||
            !CommandLanguage.StartsProgram(name))
        {
            return null;
        }

        var reading = CommandLanguage.Read(line);
        if (reading.Problem is not { } problem) return reading.Commands;
        NewPage();
        // (a letter of the language alone, "x": why it is not read; a word of letters, a typo of a command most likely, as an
        // unknown command, and why when it has more than letters in it, "o10y3")
        if (name.Length == 1)
        {
            Error(problem);
            return [];
        }

        Error(Lang.F("Unknown command: {0} (help commands lists the commands)", name));
        if (!name.All(char.IsLetter)) Error(Lang.F("Read as a short program: {0}", problem));
        return [];
    }

    // The commands of a program, each run as if typed, one after another. Not kept for Up and again (the program is,
    // as typed), and each is a step of undo. The first that fails, or is answered no, stops the program, and the rest is
    // not run (told when there are more). False when the shell is to be left
    private bool RunProgram(IReadOnlyList<string> commands)
    {
        var typedBefore = _typed;
        _typed = false;
        try
        {
            for (var i = 0; i < commands.Count; i++)
            {
                var (failures, declined) = (Failures, Declined);
                if (!RunLine(commands[i])) return false;
                if ((Failures > failures || Declined > declined) && i + 1 < commands.Count)
                {
                    // (a question answered no or cancelled is your choice: told as a line, a failure as what went wrong)
                    var stopped = Lang.F("The program stopped at {0}: {1} not run", commands[i], string.Join(", ", commands.Skip(i + 1)));
                    if (Failures > failures) Error(stopped);
                    else Line(stopped);
                    // (from a file of commands or a pipe, the lines of text of each command that reads them and did not,
                    // "o9a1a2", are skipped, so none of them runs as a command: the command that stopped, when it
                    // was refused before its lines, and each one not run)
                    var blocks = (_inputExpected ? 1 : 0) +
                                 commands.Skip(i + 1).Count(command => ReadsLines(CommandLine.Name(command), CommandLine.Argument(command)));
                    if (!Terminal && _runNext is null && blocks > 0) (_inputExpected, _inputBlocks) = (true, blocks);
                    return true;
                }
            }
        }
        finally
        {
            _typed = typedBefore;
        }

        return true;
    }

    // "explain o10p1l20" (exp): the verbose commands a program of the short language runs (CommandLanguage), one on
    // each line, without running them. A command typed as it is ("explain cd 2") is told so
    private void Explain(string argument)
    {
        var reading = CommandLanguage.Interpret(argument);
        if (reading.IsCommand)
        {
            // (the name as it runs: "peek%+3" is peek)
            Line(Lang.F("{0} is a command: it runs as it is typed", CommandLine.Name(reading.Commands.Count > 0 ? reading.Commands[0] : argument.Trim())));
            return;
        }

        if (reading.Problem is { } problem)
        {
            Error(problem);
            return;
        }

        Line(Lang.F("{0} runs:", argument.Trim().Split(' ', 2)[0]));
        foreach (var command in reading.Commands)
        {
            TextLine("  " + command);
            // (a macro: the command it holds, below it)
            if (CommandLine.Name(command) == "macro" && Macros.IsKey(CommandLine.Argument(command).Trim(), out var key) && MacrosRead() &&
                Macros.Get(key) is { } held)
            {
                TextLine("    " + ControlsAsMarks(held));
            }
        }
    }

    // The row of help the commands on a line of $file are found by
    private const string PlusHelp = "+12"; // English: a command

    // A line as "+12 text" read (PlusCommand), with the line at $line for "+.", or null (and told) when it is not run
    private PlusCommand.Read? PlusOf(string line)
    {
        if (PlusCommand.Of(line) is not { } plus) return null;
        if (plus.Lines == PlusCommand.Here && _file is not null)
        {
            // (at the top of a file, before line 1, a line can be put in, and the file shown: nothing else, as for "@")
            if (LineOfFile() is not { } here) return null;
            if (here == 0 && plus.Sign.Trim().Length > 0)
            {
                Error(AtTheTop());
                return null;
            }

            plus = PlusCommand.Of(PlusCommand.At(line, Math.Max(1, here)))!.Value;
        }

        if (PlusProblem(plus) is not { } problem) return plus;
        Error(problem);
        return null;
    }

    private static string NoTextFor(string lines) => Lang.F("{0}! takes the new text: {0}! text (change {0} deletes)", lines);

    // Why a line as "+12 text" is not run, or null when it is
    private string? PlusProblem(PlusCommand.Read plus) =>
        SlipProblem(plus) ?? (_file is null ? Lang.T("No file yet: open, peek, insert, new ... give $file") : null);

    /// <summary>
    /// Why a command on a line of $file is refused as typed ("+0", "+12!" without a text), or null when it is not:
    /// explain tells it as running it does
    /// </summary>
    internal static string? SlipProblem(PlusCommand.Read plus) => plus.Slip switch
    {
        PlusCommand.Slip.NotLines => Lang.F("Not lines: {0} (as +12 or +4-6)", plus.Lines),
        PlusCommand.Slip.OneLine => Lang.F("{0} takes one line here, as +12 (the signs ! = > < take several)", plus.Lines),
        PlusCommand.Slip.List => Lang.F("A list of lines, as {0}, goes with the signs ! = > and <: {0}> text", plus.Lines),
        PlusCommand.Slip.NoText => NoTextFor(plus.Lines),
        PlusCommand.Slip.NoTexts => Lang.F("{0}= takes the old text and the new one: {0}= old new", plus.Lines),
        PlusCommand.Slip.NoTextAdded => Lang.F("{0}{1} takes a text: {0}{1} text", plus.Lines, plus.Sign),
        PlusCommand.Slip.NoHeading => Lang.F("{0}# takes nothing after it: {0} # text puts in a heading", plus.Lines),
        PlusCommand.Slip.TwoSigns => Lang.F("Nothing changed: two signs can be a slip ({0}! text, with a blank, takes any text)", plus.Lines),
        PlusCommand.Slip.Number => Lang.F("Nothing put in: a number alone can be a slip (insert {0} {1} puts it in)", PlusCommand.InsertPlace(plus.Lines), plus.Text),
        PlusCommand.Slip.Blank => Lang.F("Nothing put in: leave out the blank before ! = < or / (insert {0} text puts in any text)", PlusCommand.InsertPlace(plus.Lines)),
        _ => null
    };

    /// <summary>
    /// The number of the command a line runs again: "!!" (1, the last), "!3", "again 3"; 0 for "again" with a word
    /// that is not a number (told as no command). Null for any other line ("again" alone lists them)
    /// </summary>
    internal static int? AgainNumber(string line)
    {
        line = line.Trim();
        if (line == "!!") return 1;
        if (line.Length > 1 && line[0] == '!' && line[1..].All(char.IsAsciiDigit))
        {
            return IsNumber(line[1..], out var bang) ? bang : 0;
        }

        if (!CommandLine.Name(line).Equals("again", StringComparison.OrdinalIgnoreCase)) return null;
        var argument = CommandLine.Argument(line);
        // ("again filter lines": a list, as "again" alone; "again 3-5 > $tidy": kept, not run; "again edit 3": put in a
        // file to edit)
        if (argument.Length == 0 || FilterOf(argument) is not null || TargetAtEnd(argument) is not null ||
            CommandLine.Name(argument).Equals("edit", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return IsNumber(argument, out var number) ? number : 0;
    }

    // "filter text" after "hot" or "again" ("hist" reads its options itself): the text (without the quotes it can be
    // written in), or null when it is not a filter. "-l" before it is taken off (Full)
    private static (string Text, bool Full)? FilterOf(string argument)
    {
        var text = argument.Trim();
        var full = false;
        while (text == "-l" || text.StartsWith("-l ", StringComparison.Ordinal))
        {
            full = true;
            text = text[2..].TrimStart();
        }

        if (!text.Split(' ', 2)[0].Equals("filter", StringComparison.OrdinalIgnoreCase)) return null;
        var filter = Rest(text).Trim();
        return (Unquoted(filter) ?? filter, full);
    }

    // The most files "recent" lists
    internal const int RecentFiles = 9;

    // The command that lists the recent peeks alone
    private const string RecentPeeksCommand = "recent -p";

    // No commands typed at the prompt yet (looked up when shown: the setting can change)
    private static string NoCommandsYet => ShellHistory.Kept
        ? Lang.T("No commands typed yet")
        : Lang.T("No commands typed yet (they are kept while Beeline runs)");

    // "again": the commands typed at the prompt, the newest first, numbered for "again 3" and "!3" (not a last list:
    // "open 3" is still a row of the list shown before)
    // "again filter lines": those with a text in them, or that a pattern fits ("lines*"), with their numbers, so "!7"
    // runs the one numbered 7
    private void ListAgain(string argument)
    {
        if (CommandLine.Name(argument).Equals("edit", StringComparison.OrdinalIgnoreCase))
        {
            AgainEdit(CommandLine.Argument(argument).Trim());
            return;
        }

        if (Target(argument) is { } target)
        {
            AgainInto(target.Before, target.Name, target.Adds);
            return;
        }

        string? filter = null;
        if (FilterOf(argument) is { } asked)
        {
            filter = asked.Text;
            if (filter.Length == 0)
            {
                Error(Lang.T("Give a text: again filter lines (or lines*)"));
                return;
            }
        }

        var kept = CommandHistory.Of();
        if (kept.Count == 0)
        {
            Line(NoCommandsYet);
            return;
        }

        var width = kept.Count.ToString().Length;
        var found = 0;
        for (var i = 0; i < kept.Count; i++)
        {
            if (filter is not null && !ShellCompletion.TextFits(filter, kept[i]))
            {
                continue;
            }

            Row(i + 1, width, kept[i]);
            found++;
        }

        if (found > 0) _otherList = "again";
        else Line(Lang.F("No commands with {0} in them", filter ?? string.Empty));
    }

    // The commands that take a value of more than one line: insert and change put in its lines, reg keeps them, run
    // runs them, and echo writes them
    private static readonly string[] TakesLines = ["insert", "change", "reg", "run", "echo"];

    // Why the $names of a command line cannot be put in (null: they can): $clip or $peek that is not there yet, or
    // empty where change would delete the lines; a value of more than one line where one line is taken; $file before
    // a command has worked on a file, and $line before there is a line of it. ("clip $note" alone copies a value as it is)
    private string? ExpansionProblem(string name, string line, string argument)
    {
        var oneLine = !TakesLines.Contains(name) && !IsClipOfRegister(line);
        // "$notes[5]", "$notes[2-4]": lines of the value, numbered from 1. An index that is not lines of it is refused,
        // so nothing is put in for it (a register, or a name set by Beeline that has a value: one that has none is told
        // below)
        foreach (var reference in ShellRegisters.ReferencesIn(argument))
        {
            // ("$notes[1": not the whole value with "[1" after it)
            if (reference.Unclosed && ShellRegisters.Get(reference.Name) is not null)
            {
                return Lang.F("${0}[{1} has no ] at the end: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4",
                    reference.Name.ToLowerInvariant(), reference.Index);
            }

            if (reference.First is not { } first || reference.Last is not { } last ||
                ShellRegisters.TextOf(reference.Name) is not { } whole || ShellRegisters.ValueOf(reference) is not null)
            {
                continue;
            }

            var count = LinesOfText(whole).Count;
            var at = reference.Name.ToLowerInvariant();
            if (first < 1 || last < first) return Lang.F("${0}[{1}] is not lines: ${0}[1] is line 1, ${0}[2-4] lines 2 to 4", at, reference.Index);
            return count switch
            {
                0 => Lang.F("${0}[{1}]: ${0} is empty", at, reference.Index),
                1 => Lang.F("${0}[{1}] is past the end: ${0} has one line", at, reference.Index),
                _ => Lang.F("${0}[{1}] is past the end: ${0} has {2} lines", at, reference.Index, count)
            };
        }

        string[] holdingLines = [ShellRegisters.ClipName, ShellRegisters.PeekName, ShellRegisters.OutName, ShellRegisters.NavName, ShellRegisters.GrabName,
            ShellRegisters.SplitName];
        foreach (var reserved in holdingLines)
        {
            if (!ShellRegisters.Mentions(argument, reserved)) continue;
            // (read only when named: $nav reads nav.txt)
            var value = reserved switch
            {
                ShellRegisters.ClipName => ShellRegisters.Clip,
                ShellRegisters.PeekName => ShellRegisters.Peek,
                ShellRegisters.OutName => ShellRegisters.Out,
                ShellRegisters.NavName => ShellRegisters.NavSource?.Invoke(),
                ShellRegisters.GrabName => ShellRegisters.GrabSource?.Invoke(),
                ShellRegisters.SplitName => ShellRegisters.SplitSource?.Invoke(),
                _ => null
            };
            if (value is null)
            {
                return reserved switch
                {
                    ShellRegisters.ClipName => Lang.T("Nothing copied yet: clip copies a text for $clip"),
                    ShellRegisters.PeekName => Lang.T("Nothing peeked yet: peek shows lines for $peek"),
                    ShellRegisters.NavName => Lang.T("No files worked on yet: open or peek a file, and nav lists it"),
                    ShellRegisters.GrabName => Lang.T("No files grabbed: grab 1,3 grabs rows of a list"),
                    ShellRegisters.SplitName => Lang.T("No split yet: split shows two files for $split"),
                    _ => Lang.T("Nothing written yet: $out has the lines the last command wrote")
                };
            }

            if (value.Length == 0 && name == "change")
            {
                return reserved switch
                {
                    ShellRegisters.ClipName => Lang.T("$clip is empty: change would delete the lines"),
                    ShellRegisters.PeekName => Lang.T("$peek is empty: change would delete the lines"),
                    _ => Lang.T("$out is empty: change would delete the lines")
                };
            }

        }

        // (a value of more than one line where one line is taken: "$notes[3]" is one line of it, "$notes[2-4]" more)
        // (Name: not null is the test of found: a Reference is a struct, and none found is the default, with no name)
        if (oneLine && ShellRegisters.ReferencesIn(argument).FirstOrDefault(reference =>
                ShellRegisters.ValueOf(reference) is { } value && value.Contains('\n')) is { Name: not null } several)
        {
            // (at the cursor and over the selection: cursor paste and selection paste put $clip of several lines in)
            var clip = several is { First: null, Name: var named } && named.Equals(ShellRegisters.ClipName, StringComparison.OrdinalIgnoreCase);
            return clip && name == "cursor" ? Lang.T("$clip has more than one line: *p (cursor paste) puts it at the cursor")
                : clip && name == "selection" ? Lang.T("$clip has more than one line: ~p (selection paste) puts it in place of the selection")
                : MoreThanOneLine(several);
        }

        if (ShellRegisters.Calc is null && ShellRegisters.Mentions(argument, ShellRegisters.CalcName))
        {
            return Lang.T("Nothing calculated yet: calc 2 + 3 gives $calc");
        }

        if (_file is null && ShellRegisters.Mentions(argument, "file"))
        {
            return Lang.T("No file yet: open, peek, insert, new ... give $file");
        }

        if (_previousDirectory is null && ShellRegisters.Mentions(argument, "prev"))
        {
            return Lang.T("No directory before this one yet: cd, up, home ... give $prev");
        }

        if (Buffers.Of(Buffers.Main) is null && ShellRegisters.Mentions(argument, Buffers.Main))
        {
            return DialogText.NoBuffer;
        }

        if (CommandsFileNow is null && ShellRegisters.Mentions(argument, "cmd"))
        {
            return Lang.T("No $cmd yet: again edit puts the commands typed in it");
        }

        return ShellRegisters.Mentions(argument, "line") && FileLine is null
            ? Lang.T("No line yet: words, peek, insert ... give $line")
            : null;

        // (clip and run take the whole register, not some of its lines)
        static string MoreThanOneLine(ShellRegisters.Reference several) => several.First is null
            ? Lang.F("${0} has more than one line: only insert, change, reg, clip, run and echo take it", several.Name.ToLowerInvariant())
            : Lang.F("${0}[{1}] is more than one line: only insert, change, reg and echo take it", several.Name.ToLowerInvariant(), several.Index);
    }

    // What followed the command, as typed: before the $names were put in
    private string? _typedArgument;

    // The text to look for of the command run now ("/storm" of "words @ /storm" and "get +12 /storm"), the $names put in.
    // Null: none
    private string? _phrase;

    // The commands that put their result in a register named at the end ("> $name", ">> $name": added to it)
    private static readonly HashSet<string> TakesTarget =
        ["file", "calc", "again", "find", "recent", "rec", "history", "hist"];

    /// <summary>
    /// The words after a command with the "$" of the register after a ">" or ">>" at the end made "$$", so that it
    /// stays the name ("calc 2 * 3 > $price") and is not put in as its value
    /// </summary>
    internal static string ProtectTargetAtEnd(string argument)
    {
        var match = Regex.Match(argument,
            @"(^|\s)>>?\s+\$(?=[A-Za-z][A-Za-z0-9_]*\s*$)");
        return match.Success
            ? argument[..(match.Index + match.Length - 1)] + "$" + argument[(match.Index + match.Length - 1)..]
            : argument;
    }

    // A "> $name" or ">> $name" at the end of the command as typed (not "$$name")
    [GeneratedRegex(@"(^|\s)>>?\s+\$[A-Za-z][A-Za-z0-9_]*\s*$")]
    private static partial Regex TypedTarget();

    // The command as typed has a register at the end ("calc 2 * 3 > $x"): the handlers take it only then
    private bool _typedTarget;

    // The register at the end of a command, when it was typed there (see TargetAtEnd)
    private (string Before, string Name, bool Adds)? Target(string argument) =>
        _typedTarget ? TargetAtEnd(argument) : null;

    /// <summary>
    /// A register named at the end of what follows a command: "> $name" (set) or ">> $name" (added to it as lines).
    /// What comes before it, the name (lowercase), and if it is added to; null when there is none
    /// </summary>
    internal static (string Before, string Name, bool Adds)? TargetAtEnd(string argument)
    {
        var match = Regex.Match(argument,
            @"(^|\s)(>>?)\s+\$\$?([A-Za-z][A-Za-z0-9_]*)\s*$");
        if (!match.Success) return null;
        return (argument[..match.Index].Trim(), match.Groups[3].Value.ToLowerInvariant(), match.Groups[2].Value == ">>");
    }

    // A value kept in a register named after ">" or ">>" (added to it as lines), saved, and shown as "reg" shows it.
    // The log has the name only
    private void KeepInRegister(string name, string value, bool adds)
    {
        if (adds) ShellRegisters.Add(name, value);
        else ShellRegisters.Set(name, value);
        // English: the log (the name only, never the value)
        EventLog.Add(DialogText.LogShell + (adds ? ": register added to: " : ": register set: ") + name);
        SaveRegisters("  $" + name + " = " + RegisterShown(ShellRegisters.Get(name) ?? string.Empty));
    }

    // A name set by Beeline after ">" is not a register to keep a result in: told (true)
    private bool TargetRefused(string name)
    {
        if (!ShellRegisters.IsReserved(name)) return false;
        Error(ReservedRefused(name));
        return true;
    }

    // The paths of the rows a list shows while a list goes to a register ("find -t TODO > $open"); null: none is
    private List<string>? _shownPaths;

    // A row shown by a list: its full path kept when the list goes to a register
    private void RowShown(Item item)
    {
        if (_shownPaths is not null && item.Path.Length > 0) _shownPaths.Add(Path.GetFullPath(item.Path));
    }

    // "find -t TODO > $open", "recent >> $files", "hist filter draft > $drafts": the list shown as always, and the full
    // paths of its rows (only those shown, after a filter) kept in the register, one on each line, whatever the
    // options show (-b, -f). An empty list, or one that fails, leaves the register as it was
    private void ListInto(string argument, Action<string> list)
    {
        if (Target(argument) is not { } target)
        {
            list(argument);
            return;
        }

        if (TargetRefused(target.Name)) return;
        var failed = Failures;
        _shownPaths = [];
        List<string> paths;
        try
        {
            list(target.Before);
        }
        finally
        {
            paths = _shownPaths;
            _shownPaths = null;
        }

        if (Failures > failed) return;
        if (paths.Count == 0)
        {
            Line(Lang.F("${0} is not changed: the list is empty", target.Name));
            return;
        }

        KeepInRegister(target.Name, string.Join("\n", paths), target.Adds);
    }

    // "file 3", "file plot.md": the file of a row of the last list, or one named, made $file, without peeking or
    // opening it; the last list stays as it was ("file 4", "open 3" go on in it). "file plot.md 12": at line 12 too,
    // for "@" (see LineCommand). "file" alone: $file shown.
    // "file plot.md > $other": the full path kept in a register instead (see FileToRegister)
    private void FileCommand(string argument)
    {
        var words = Words(argument);
        if (words is [_, ">", _] && _typedTarget)
        {
            FileToRegister(words[0], words[2]);
            return;
        }

        if (words is [_, ">>", _] && _typedTarget)
        {
            Error(Lang.T("file keeps one path: file plot.md > $other (lines ... >> $name adds lines)"));
            return;
        }

        if (words.Contains(">"))
        {
            Error(Lang.T("Give a file and a register: file plot.md > $other"));
            return;
        }

        if (words.Count == 0)
        {
            if (_file is null) Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            else Line(Lang.F("$file: {0}", _file));
            return;
        }

        if (words.Count > 2)
        {
            Error(Lang.T("Give a file and any line: file 3, file plot.md 12"));
            return;
        }

        if (Existing(words[0]) is not { } item) return;
        if (item.IsDirectory)
        {
            Error(Lang.F("Not a file: {0} (cd goes to a directory)", item.Path));
            return;
        }

        var path = Path.GetFullPath(item.Path);
        // ("file plot.md 12": the line checked first, so a line that is not there changes nothing)
        int? at = null;
        if (words.Count == 2)
        {
            if (LineIn(path, words[1]) is not { } given) return;
            at = given;
        }

        // (another file: no line yet; the same file keeps it)
        if (_file is null || !FileOperations.NameComparer.Equals(_file, path)) _line = null;
        _file = path;
        if (at is not null) _line = at;
        Line(Lang.F("$file: {0}", _file));
        if (at is not null) Line(Lang.F("$line: {0}", at));
    }

    // How many lines a file has now; null, and why, when it cannot be read or is not a text Beeline opens
    private static (int? Count, string Problem) LineCount(string path)
    {
        try
        {
            return (LinesOfText(TextFile.Load(path).Text).Count, string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return (null, e.Message);
        }
    }

    // A word that is a line as line takes it: "3", "+3", "top", "bottom"
    private static bool IsLineWord(string word)
    {
        var digits = word.StartsWith('+') ? word[1..] : word;
        return (digits.Length > 0 && digits.All(char.IsAsciiDigit)) ||
               word.Equals("top", StringComparison.OrdinalIgnoreCase) || word.Equals("bottom", StringComparison.OrdinalIgnoreCase);
    }

    // "line 3", "line +3", "line top", "line bottom": $line, the line of $file "@" stands for ("insert @ text" puts
    // the text after it), without peeking the file. "line" alone: $line shown. Nothing is written, and the last list
    // stays as it was. "line notes.md +4 replace a b" (a file first, or a word of lines after the line): lines was
    // meant, a letter away; it is told so, and nothing is done
    private void LineCommand(string argument)
    {
        var words = Words(argument);
        if (words.Count > 1)
        {
            var file = File.Exists(PathOf(words[0]));
            // ("line notes.md 3": a file and a line, as file takes them)
            if (file && words.Count == 2 && IsLineWord(words[1]))
                Error(Lang.T("line sets only the line of $file: file notes.md 3 sets the file and the line"));
            else if (file || words.Skip(1).Any(word => word is ">" or ">>" || LineEdits.Contains(word.ToLowerInvariant())))
                Error(Lang.T("line only sets $line: to change lines, use lines (lines notes.md +4 replace old new)"));
            else Error(Lang.T("Give one line: line 3, line top, line bottom"));
            return;
        }

        if (_file is null)
        {
            Error(Lang.T("No file yet: open, peek, insert, new ... give $file"));
            return;
        }

        if (words.Count == 0)
        {
            if (FileLine is { } shown) Line(LineTold(_file, shown));
            else Error(Lang.F("{0} has no line yet: line 3 sets one", Path.GetFileName(_file)));
            return;
        }

        if (LineIn(_file, words[0]) is not { } line) return;
        _line = line;
        Line(LineTold(_file, line));
    }

    // What line tells of a line of a file: the number, how many lines the file has, its name and how long the line is, in
    // characters as they are seen (an emoji, a letter with an accent: one), and in columns when they differ (a wide
    // character two, as cursor and select count them): "$line: 43 of 120 (notes.md, 58 characters)"
    private string LineTold(string path, int number)
    {
        var name = Buffers.Shown(Path.GetFileName(path));
        // (read without telling why it cannot be: the line is told with the number and the name alone then, as at the top
        // of the file, before line 1)
        List<string> lines;
        try
        {
            lines = LinesOfText(TextFile.Load(path).Text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            lines = [];
        }

        if (number < 1 || number > lines.Count) return Lang.F("$line: {0} ({1})", number, name);
        var line = lines[number - 1];
        var characters = StringInfo.ParseCombiningCharacters(line).Length;
        var columns = LineWords.ColumnOf(line, line.Length) - 1;
        return (characters, columns) switch
        {
            (0, _) => Lang.F("$line: {0} of {1} ({2}, empty)", number, lines.Count, name),
            (1, 1) => Lang.F("$line: {0} of {1} ({2}, 1 character)", number, lines.Count, name),
            (1, _) => Lang.F("$line: {0} of {1} ({2}, 1 character, {3} columns)", number, lines.Count, name, columns),
            _ when columns != characters => Lang.F("$line: {0} of {1} ({2}, {3} characters, {4} columns)", number, lines.Count, name, characters, columns),
            _ => Lang.F("$line: {0} of {1} ({2}, {3} characters)", number, lines.Count, name, characters)
        };
    }

    // "p": the line of $file you are at ($line), its number and its text; "p 12", "p 4-6", "p 4,7", "p @": those lines of
    // $file; "p top", "p middle", "p bottom": as many lines as the window has room for there, "p all" every line, and
    // "p /storm" every line with the text. A file first prints from it ("p notes.md 10-25"). Not a peek: the last peek,
    // $peek, the last list and $line stay as they were. In the window the text is in the colors of its kind of file, as
    // a peek has them (setting syntaxcolors)
    private void PrintLines(string argument)
    {
        var words = Words(argument);
        // ("print again", pp: the lines printed last, read again. "p again 4-6" is a file named again)
        if (words.Count == 1 && words[0].Equals("again", StringComparison.OrdinalIgnoreCase))
        {
            PrintAgain();
            return;
        }

        // ("p -x /pattern": a regular expression is for peek)
        if (words.Count > 0 && words[0].Equals("-x", StringComparison.OrdinalIgnoreCase))
        {
            Error(Lang.T("print takes no -x: a search with a regular expression is for peek (peek -x notes.md /pattern)"));
            return;
        }

        // ("p notes.md 4-6", "p $file /storm": a file first, when lines, a place or a text follow it. "/" and "@" are never a
        // file, and a word with "/" first is a path when it has another "/" or is a file: "p /home/anna/notes.md 4-6" is the file, and
        // "p /chapter 3" searches "chapter 3", "p / 12" 12; see IsPathFromTheRoot)
        var fileWord = words.Count >= 2 && words[0] is not ("/" or "@") && (IsPrintPlace(words[1]) || words[1].StartsWith('/')) &&
                       (!words[0].StartsWith('/') || IsPathFromTheRoot(words[0]))
            ? words[0]
            : null;
        var at = fileWord is null ? 0 : 1;
        string? search = null;
        if (words.Count > at && words[at].StartsWith('/') && (fileWord is not null || words[at] == "/" || !IsPathFromTheRoot(words[at])))
        {
            // ("p /the storm", and "p / text": always a search, also of a text with "/" in it, or in quotes, "p / "a b"")
            var typed = AfterWords(argument, words[at] == "/" ? at + 1 : at).Trim();
            search = Unquoted(typed) ?? typed.Trim('"');
            if (words[at] != "/") search = search[1..];
            search = search.Trim();
            if (search.Length == 0)
            {
                Error(Lang.T("Give a text: print /storm prints every line with storm"));
                return;
            }
        }
        else if (words.Count > at + 1 || (fileWord is not null && words[at] == "@"))
        {
            Error(Lang.T("print shows lines of a file: p, p 12, p 4-6, p @, p top, p all, p /storm, p notes.md 4-6"));
            return;
        }

        var word = search is not null || words.Count == at ? "@" : words[at];
        // ("p notes.md": a file alone, with no lines after it; "p Draft": a directory)
        if (fileWord is null && search is null && !IsPrintPlace(word))
        {
            if (System.IO.Directory.Exists(PathOf(word)))
            {
                Error(Lang.F("{0} is a directory: {1} works on a file", PathOf(word), "print"));
                return;
            }

            if (word == "%" || File.Exists(PathOf(word)) || IsPathFromTheRoot(word))
            {
                // (as it can be typed again: in quotes when it has blanks)
                var typed = word.Contains(' ') ? "\"" + word + "\"" : word;
                Error(Lang.F("Give the lines after the file: print {0} 4-6, print {0} top", typed));
                return;
            }
        }

        if (FileToWorkOn(fileWord, "print") is not { } path) return;
        if (search is null && word == "@")
        {
            if (FileLine is not > 0)
            {
                Error(Lang.F("{0} has no line yet: line 3 sets one", Buffers.Shown(Path.GetFileName(path))));
                return;
            }

            // (@ kept as the number of the line: pp prints the same line, also after $line has moved)
            word = FileLine.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (PrintFrom(path, word, search)) _lastPrint = (path, word, search);
    }

    // "print again" (pp): the lines of the last print, read again, so what was typed or changed since shows. The same
    // file and the same line numbers (lines added above them move the text, not the numbers), the same place or text
    private void PrintAgain()
    {
        if (_lastPrint is not { } last)
        {
            Error(Lang.T("Nothing printed yet: pp prints the lines printed last again"));
            return;
        }

        if (!FileOperations.IsFileThere(last.Path))
        {
            Error(Lang.F("{0} is not there: pp prints the lines of the last print", Buffers.Shown(last.Path)));
            return;
        }

        PrintFrom(last.Path, last.Word, last.Search);
    }

    // The lines of a file print shows: the numbers of lines (word), a place (top, all ...) or the lines with a text
    // (search). False, and told, when there are none
    private bool PrintFrom(string path, string word, string? search)
    {
        var name = Buffers.Shown(Path.GetFileName(path));
        if (ReadableFile(new Item(path, false)) is not { } file) return false;
        var text = file.Text;
        var lines = LinesOfText(text);
        List<int> numbers;
        // (what was searched for, in color in the lines, in the window)
        Regex? found = null;
        if (search is not null)
        {
            if (FileSearch.SearchPattern(search, false, out var problem) is not { } pattern)
            {
                Error(problem);
                return false;
            }

            found = ShowStyledLine is not null ? pattern : null;
            numbers = [.. Enumerable.Range(1, lines.Count).Where(i => FileSearch.Matches(pattern, lines[i - 1]))];
            if (numbers.Count == 0)
            {
                Error(Lang.F("No line with {0} in {1}", search, name));
                return false;
            }
        }
        else if (PrintPlace(word.ToLowerInvariant()) is { } place)
        {
            numbers = PrintedAt(path, lines, text, place);
        }
        else if (!LineSet(word.TrimStart('+'), lines.Count, out numbers) || numbers.Count == 0)
        {
            Error(Lang.F("Not lines: {0} (p 12, p 4-6, p 4,7, p @, p top, p all)", word));
            return false;
        }

        if (numbers.Count == 0 || numbers[^1] > lines.Count)
        {
            Error(HasLines(name, lines.Count));
            return false;
        }

        PrintNumbered(path, text, lines, numbers, found, carets: true);
        return true;
    }

    // Lines of a file with the line numbers, in the colors of the kind of file in the window, with the words spell found
    // and what was searched for (found) marked; the numbers as wide as the last
    // ("lastRows": the rows the last line may take, cut with "…" past them: a line longer than a split has room for)
    // ("carets": a line of "^" under a line with the cursor or the selection, as print and select show them; not in a split,
    // which is fitted to the rows it has)
    private void PrintNumbered(string path, string text, List<string> lines, IReadOnlyList<int> numbers, Regex? found = null,
        int? lastRows = null, bool carets = false)
    {
        var syntax = SyntaxOf(path, lines);
        // (the words not in the dictionaries of spell, in color in the window, when spell checked the file)
        var spelled = ShowStyledLine is not null ? SpellMarks(path, text, lines) : null;
        var width = numbers[^1].ToString(CultureInfo.InvariantCulture).Length;
        var state = 0;
        var next = 1;
        // (whether the selection holds in the lines, once for all of them; the lines of "^" print writes)
        var printCarets = CaretsIn(path, lines, true);
        foreach (var number in numbers)
        {
            SyntaxStyle[]? styles = null;
            if (syntax != SyntaxType.None)
            {
                for (; next < number; next++) SyntaxHighlighter.Highlight(syntax, lines[next - 1], state, out state);
                styles = SyntaxHighlighter.Highlight(syntax, lines[number - 1], state, out state);
                next = number + 1;
            }

            if (spelled is not null && spelled.TryGetValue(number, out var wrong)) styles = Painted(lines[number - 1], styles, wrong, SyntaxStyle.Misspelled);
            if (found is not null) styles = WithMatches(lines[number - 1], styles, found);
            // (the selection, or the cursor, in reverse colors in the window, and a line of "^" under the line)
            var marked = Marked(path, number, lines[number - 1], printCarets.Held);
            styles = WithSelection(lines[number - 1], styles, marked);

            // (the line of "^" print writes, as PrintedAt counts it when it fits the lines to the window)
            var caret = carets ? CaretUnder(printCarets, lines, number, width, true) : null;
            StyledTextLine(PeekLine(lines, text, number, width, true, false, styles, MarkAfterEnd(lines[number - 1], marked, caret is not null)),
                number == numbers[^1] ? lastRows : null);
            if (caret is not null) StyledTextLine(caret);
        }
    }

    // A word with "/" first that is a path: with another "/" in it ("/home/anna/notes.md", told as not found when it is
    // not there), or a file that is there. Else it is a text to search for ("/storm"), also where a directory has the name:
    // on Linux and macOS "/run", "/home" and "/Library" are directories, and "p /run" searches run
    private bool IsPathFromTheRoot(string word) =>
        word.Length > 1 && word[0] == '/' && (word.IndexOfAny(['/', '\\'], 1) >= 0 || File.Exists(PathOf(word)));

    // A word that print takes after a file: lines, a place of the file, or @
    private static bool IsPrintPlace(string word) =>
        PrintPlace(word.ToLowerInvariant()) is not null || word == "@" ||
        (word.TrimStart('+').Length > 0 && word.TrimStart('+').All(c => char.IsAsciiDigit(c) || c is '-' or ','));

    // The place of a file a word after print is (top, middle, bottom, all), as peek takes it, or null
    private static PeekPlace? PrintPlace(string word) =>
        PlaceOf(word) is (var place and (PeekPlace.Top or PeekPlace.Middle or PeekPlace.Bottom or PeekPlace.All), _) ? place : null;

    // The lines print shows at a place of a file: all of them, or as many as the window has room for at the top, in the
    // middle or at the bottom, below the command (a long line takes several rows, and the last line is never cut). Not in
    // a window, or in a script: as many as the setting peeklines
    private List<int> PrintedAt(string path, IReadOnlyList<string> lines, string text, PeekPlace place)
    {
        // (an empty file: no line, as told after)
        if (place == PeekPlace.All || lines.Count == 0) return [.. Enumerable.Range(1, lines.Count)];
        int first, last;
        if (Terminal && _runDepth == 0 && WindowSize?.Invoke() is { Width: > 0, Height: > 2 } size &&
            // (print writes a line of "^" under the cursor and the selection, which takes a row too)
            FitPeek(lines, text, Math.Max(1, size.Height - 1 - Math.Max(1, _rows)), lines.Count, new PeekStart(1, false, place, null, 0), true,
                CaretsIn(path, lines, true)) is
            { } fit)
        {
            first = fit.First;
            last = fit.Cut is not null && fit.Last > fit.First ? fit.Last - 1 : fit.Last;
        }
        else
        {
            var count = Math.Min(Shell.PeekLines, lines.Count);
            first = place switch
            {
                PeekPlace.Bottom => lines.Count - count + 1,
                PeekPlace.Middle => Math.Max(1, Math.Min((lines.Count + 1) / 2 - count / 2, lines.Count - count + 1)),
                _ => 1
            };
            last = first + count - 1;
        }

        return [.. Enumerable.Range(first, last - first + 1)];
    }

    // The line of a file a word gives ("3", "+3", "top", "bottom"; top and bottom of an empty file: 0, before its
    // first line, as after "new"). Null (and told) when it is not a line, or the file has fewer lines or cannot be read
    private int? LineIn(string path, string word)
    {
        var (lines, problem) = LineCount(path);
        if (lines is not { } count)
        {
            Error(Lang.F("{0} cannot be read: {1}", path, problem));
            return null;
        }

        var lower = word.ToLowerInvariant();
        if (lower == "top") return Math.Min(1, count);
        if (lower == "bottom") return count;
        var number = word.StartsWith('+') ? word[1..] : word;
        if (!IsNumber(number, out var line) || line < 1)
        {
            Error(Lang.F("Not a line: {0} (line 3, line top, line bottom)", word));
            return null;
        }

        if (line > count)
        {
            Error(HasLines(path, count));
            return null;
        }

        return line;
    }

    // "calc 1250 * 1.25 + 80": the result written, and kept in $calc ("insert budget.md bottom Total: $calc", "calc
    // $calc / 12"); "calc" alone shows it. A calculation that fails leaves $calc as it was. See Calculator
    private void Calc(string expression)
    {
        // "calc 22 * 3500 > $words": also kept in a register ($calc too); ">> $results" adds it as a line
        var target = Target(expression);
        if (target is { } given)
        {
            if (TargetRefused(given.Name)) return;
            expression = given.Before;
            if (expression.Length == 0)
            {
                Error(Lang.T("Give a calculation: calc 2 + 3 * 4"));
                return;
            }
        }

        if (expression.Trim().Length == 0)
        {
            if (ShellRegisters.Calc is { } last) Line(Lang.F("$calc: {0}", last));
            else Error(Lang.T("Give a calculation: calc 2 + 3 * 4"));
            return;
        }

        var (result, error) = Calculator.Calculate(expression);
        if (result is null)
        {
            Error(error ?? string.Empty);
            return;
        }

        ShellRegisters.Calc = result;
        // (with "> $name" the result is in the line of the register; ">>" shows the register as a whole)
        if (target is not { Adds: false }) Line(result);
        if (target is { } keep) KeepInRegister(keep.Name, result, keep.Adds);
    }

    // "file plot.md > $other", "file 3 > $other", "file $file > $other": the full path of a file kept in a register,
    // so it works from any directory and after a restart; the file must be there. $file and the last list stay as
    // they were. A directory is refused, as "file" refuses it ("reg name ." keeps the directory the shell is in)
    private void FileToRegister(string word, string target)
    {
        if (target is not ['$', .. var name] || !ShellRegisters.IsName(name))
        {
            Error(Lang.T("Give a file and a register: file plot.md > $other"));
            return;
        }

        if (ShellRegisters.IsReserved(name))
        {
            Error(ReservedRefused(name));
            return;
        }

        if (Existing(word) is not { } item) return;
        if (item.IsDirectory)
        {
            Error(Lang.F("Not a file: {0} (reg name . keeps the directory you are in)", item.Path));
            return;
        }

        var path = Path.GetFullPath(item.Path);
        name = name.ToLowerInvariant();
        ShellRegisters.Set(name, path);
        // English: the log (the name only, never the value)
        EventLog.Add(DialogText.LogShell + ": register set: " + name);
        SaveRegisters("  $" + name + " = " + path);
    }

    // "again 3 > $tidy", "again 3-5 > $tidy", "again 6 >> $tidy": commands typed (numbered as "again" lists them,
    // the newest first) kept in a register as they were typed, the oldest first, one on each line, so "run $tidy"
    // runs them in the order they were typed; a $name in them is put in when the register runs
    private void AgainInto(string numbers, string name, bool adds)
    {
        if (TargetRefused(name)) return;
        if (CommandsKept(numbers, Lang.T("Give the numbers of the commands: again 3 > $tidy, again 3-5 > $tidy")) is not
            { } commands)
        {
            return;
        }

        KeepInRegister(name, string.Join("\n", commands), adds);
    }

    // The commands typed with the numbers ("3", "3-5"; the numbers count from the newest), the oldest first. Null, and
    // told: not numbers ("usage"), no commands kept, or a number that is not one
    private List<string>? CommandsKept(string numbers, string usage)
    {
        var parts = numbers.Split('-');
        if (parts.Length > 2 || !IsNumber(parts[0], out var first) || !IsNumber(parts[^1], out var last))
        {
            Error(usage);
            return null;
        }

        var kept = CommandHistory.Of();
        if (kept.Count == 0)
        {
            Error(Terminal ? NoCommandsYet : Lang.T("No commands typed: in a script they are not kept"));
            return null;
        }

        var (low, high) = (Math.Min(first, last), Math.Max(first, last));
        if (low < 1 || high > kept.Count)
        {
            var number = low < 1 ? low : high;
            Error(kept.Count == 1
                ? Lang.F("No command {0}: 1 is kept (again lists it)", number)
                : Lang.F("No command {0}: {1} are kept (again lists them)", number, kept.Count));
            return null;
        }

        return [.. Enumerable.Range(low, high - low + 1).Reverse().Select(n => kept[n - 1])];
    }

    // A command worked on the file of "again edit" ($cmd): $file and $line are put back when it ends
    private bool _commandsTouched;

    // The file of "again edit" ($cmd)
    private static bool IsCommandsFile(string path) => FileOperations.SamePath(path, CommandsFile);

    /// <summary>
    /// The file of "again edit" when this shell has written it and it is there, for $cmd (null: not now). A file with
    /// the number of this process left by an earlier Beeline (the number given again) is not $cmd
    /// </summary>
    private static string? CommandsFileNow => _commandsFile is not null && File.Exists(_commandsFile) ? _commandsFile : null;

    // The file "again edit" puts commands in, while Beeline runs: in the folder "temp" of the data directory, with the
    // number of the process in the name (two shells at a time have a file each). Kept as written (the data directory
    // is chosen in the directory Beeline runs in), and deleted when the shell is left
    private static string CommandsFile => _commandsFile ?? Path.Combine(CommandsDirectory, CommandsFilePrefix +
        Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".txt");

    private static string? _commandsFile; // The file of "again edit" written, until the shell is left

    private const string CommandsFilePrefix = "beeline-commands-";

    // English: the name of a directory. The folder of the file of "again edit": "temp" in the data directory
    private const string CommandsDirectoryName = "temp";

    private static string CommandsDirectory =>
        Path.Combine(Path.GetFullPath(FileIo.GetDataDirectoryName()), CommandsDirectoryName);

    /// <summary>
    /// The file of "again edit" of this shell deleted, and nothing else (the terminal is closed: no time to look at the
    /// files of other processes)
    /// </summary>
    internal static void DeleteOwnCommandsFile()
    {
        try
        {
            FileIo.DeleteFile(CommandsFile);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (logged by FileIo; deleted when a shell is left later)
        }
    }

    /// <summary>
    /// The file of "again edit" deleted (the shell is left: exit), and those that a Beeline stopped before it
    /// left the shell (the terminal closed) has left: a file whose process is not a running Beeline. Also a temporary
    /// file of one that was being written (a save that was cut off)
    /// </summary>
    internal static void DeleteCommandsFile()
    {
        var own = CommandsFile;
        _commandsFile = null;
        var files = new List<string> { own };
        try
        {
            if (System.IO.Directory.Exists(CommandsDirectory))
            {
                files.AddRange([.. System.IO.Directory.EnumerateFiles(CommandsDirectory, CommandsFilePrefix + "*")
                    .Where(path => !FileOperations.SamePath(path, own) && ProcessOf(path) is { } id &&
                                   (id == Environment.ProcessId ? IsTemporaryOf(path, own) : !BeelineRunning(id)))]);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (only the file of this shell)
        }

        foreach (var path in files)
        {
            try
            {
                FileIo.DeleteFile(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // (logged by FileIo; tried again when a shell is left)
            }
        }
    }

    // The number of the process of a file of "again edit" ("beeline-commands-4711.txt", or a temporary file of it
    // being written: "beeline-commands-4711.txt.1a2b3c4d.tmp"); null: another name, which is not touched
    private static int? ProcessOf(string path)
    {
        var name = Path.GetFileName(path);
        var rest = name[CommandsFilePrefix.Length..];
        var end = rest.IndexOf(".txt", StringComparison.Ordinal);
        if (end <= 0 || !IsNumber(rest[..end], out var id)) return null;
        var tail = rest[(end + 4)..];
        return tail.Length == 0 || (tail.StartsWith('.') && tail.EndsWith(".tmp", StringComparison.Ordinal)) ? id : null;
    }

    // A temporary file of the file of "again edit" of this process (not the file itself)
    private static bool IsTemporaryOf(string path, string own) =>
        Path.GetFileName(path).StartsWith(Path.GetFileName(own) + ".", StringComparison.Ordinal);

    // A Beeline runs with the number (a process named as this one is): its file of "again edit" is kept. A number not
    // in use, or given to another program since, is not. When the system does not tell (a process of another user,
    // of the system), the file is kept: it is looked at again when a shell is left later
    private static bool BeelineRunning(int id)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(id);
            using var own = System.Diagnostics.Process.GetCurrentProcess();
            return string.Equals(process.ProcessName, own.ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            // Not running
            return false;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return true;
        }
    }

    // "again edit", "again edit 3", "again edit 3-5": the command typed last, or those with the numbers of again, put in
    // a file, a command on each line, and shown; the file is $cmd, to be changed with the commands of the shell
    // ("replace $cmd old new", "word $cmd 1 9 ...") and run with "run $cmd". $file, $line, @ and the last list stay
    // the file worked on: the commands on $cmd leave them. A new "again edit" writes over it
    private void AgainEdit(string numbers)
    {
        if (!Terminal || _runDepth > 0)
        {
            Error(Lang.T("again edit is for the commands typed at the prompt: not in a run"));
            return;
        }

        if (CommandsKept(numbers.Length == 0 ? "1" : numbers,
                Lang.T("Give the numbers of the commands: again edit, again edit 3, again edit 3-5")) is not { } commands)
        {
            return;
        }

        var path = CommandsFile;
        // (the changes of the file before are not undone any more: it is written anew)
        ForgetCommandsSteps();
        try
        {
            FileIo.CreateDirectory(CommandsDirectory);
            // (a link of that name is taken away: the commands are written in the folder, not where it points)
            if (new FileInfo(path).LinkTarget is not null) FileIo.DeleteFile(path);
            if (!File.Exists(path)) FileIo.CreateNewFile(path);
            FileIo.WriteAllBytesSafe(path, new System.Text.UTF8Encoding(false).GetBytes(string.Join("\n", commands) + "\n"));
            _commandsFile = path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error(Lang.F("{0} cannot be written: {1}", path, e.Message));
            return;
        }

        ShowCommands(path, commands);
    }

    // The commands of $cmd, numbered: shown as peek shows lines, but not as a peek ("." and $peek stay those of the file
    // worked on)
    private void ShowCommands(string path, IReadOnlyList<string> commands)
    {
        var width = Math.Max(commands.Count, 1).ToString(CultureInfo.InvariantCulture).Length;
        if (Shell.Markers) MarkerLine(TopMarker + Path.GetFileName(path));
        for (var i = 0; i < commands.Count; i++)
        {
            Row(i + 1, width, commands[i]);
        }

        if (Shell.Markers) MarkerLine(EndMarker + Lang.F("lines {0}-{1} of {2}", 1, commands.Count, commands.Count));
    }

    // "run $cmd" at a terminal: the commands shown, and asked about first. True: run them. Edit (and Esc): $cmd is
    // kept, to change it and run it again; Cancel: $cmd is deleted. Not at a terminal: run, as nothing could answer
    private bool RunCommandsAsked(string path, IReadOnlyList<string> commands)
    {
        if (!Terminal) return true;
        ShowCommands(path, commands);
        var picked = ChoiceBox.Pick(Lang.T("Run"), Lang.T("Run these commands?"), string.Empty,
            [Lang.T("Run"), Lang.T("Edit"), Lang.T("Cancel")], ["R", "E", "C"], 0);
        if (picked == 0) return true;
        if (picked == 2)
        {
            ForgetCommandsSteps();
            DeleteCommandsFile();
            Line(Lang.T("Not run: $cmd is deleted (again edit makes a new one)"));
        }
        else
        {
            Line(Lang.T("Not run: change $cmd, then run $cmd again"));
        }

        return false;
    }

    // "protect off": the commands may change, rename, move and delete Beeline's own files (the settings, the lists,
    // the data directory), until Beeline ends or "protect on"; asked first (in a script of the tests: only with yes).
    // Never saved: the next start is protected. "protect" alone tells which it is; the
    // prompt shows "[unprotected]" while they are not protected
    private void ProtectCommand(string argument)
    {
        switch (argument.Trim().ToLowerInvariant())
        {
            case "":
                Line(FileRules.Unprotected
                    ? Lang.T("Beeline's own files are not protected: protect on protects them again")
                    : Lang.T("Beeline's own files are protected: protect off lets the commands change them"));
                return;
            case "on":
                if (!FileRules.Unprotected)
                {
                    Line(Lang.T("Beeline's own files are protected: protect off lets the commands change them"));
                    return;
                }

                FileRules.Unprotected = false;
                EventLog.Add(DialogText.LogShell + ": protect on"); // English: the log
                Line(Lang.T("Beeline's own files are protected again"));
                return;
            case "off":
                if (FileRules.Unprotected)
                {
                    Line(Lang.T("Beeline's own files are not protected: protect on protects them again"));
                    return;
                }

                if (!ChoiceBox.Confirm(Lang.T("Protection"),
                        Lang.T("Let the commands change, rename, move and delete Beeline's own files?"),
                        Lang.T("The settings, the lists and the data directory, until Beeline ends or protect on (not saved)"), true))
                {
                    Line(Lang.T("Beeline's own files are still protected"));
                    return;
                }

                FileRules.Unprotected = true;
                EventLog.Add(DialogText.LogShell + ": protect off"); // English: the log
                Line(Lang.T("Beeline's own files are not protected until Beeline ends: protect on protects them again"));
                return;
            default:
                Error(Lang.T("Give on or off, or nothing: protect off, protect on, protect"));
                return;
        }
    }

    // "forget": what the shell keeps only while Beeline runs, forgotten after asking (in a script of the tests, the
    // answer is no unless yes is given): the commands typed (again, Up and !n), $clip, $peek and the window of the
    // last peek, $calc, the last search (find alone, find -r), and the undo and redo steps. Saved things stay: the
    // registers, the settings, $file, the directory and the last list
    private void Forget(string argument)
    {
        if (argument.Trim().Length > 0)
        {
            Error(Lang.T("forget takes nothing after it"));
            return;
        }

        // (this command is the newest of the commands typed: not counted; typed with a blank in front, it is not kept)
        var commands = Math.Max(0, CommandHistory.Of().Count - (_typed && !_notKept ? 1 : 0));
        var note = ShellHistory.Kept
            ? Lang.F("Commands typed: {0}, also those kept in commandhistory.txt. Undo steps: {1}. And $clip, $peek, " +
                     "recent peeks, $out, $calc, what & repeats, the last search, the cursor and the selection. Registers, settings, $file and $tag stay.",
                commands, _undo.Count + _redo.Count)
            : Lang.F("Commands typed: {0}. Undo steps: {1}. And $clip, $peek, recent peeks, $out, $calc, what & repeats, the last search, " +
                     "the cursor and the selection. Registers, settings, $file and $tag stay.", commands, _undo.Count + _redo.Count);
        if (!ChoiceBox.Confirm(Lang.T("Memory"), Lang.T("Forget what Beeline keeps?"), note, true))
        {
            Line(Lang.T("Nothing forgotten"));
            return;
        }

        // (the commands kept for the next shell too, first: a file that cannot be deleted leaves all as it was; also
        // when the setting is 0 now, so none are left in it)
        // (and the peeks in peeks.txt: a terminal closed before the shell is left does not keep them)
        if ((Terminal && Failed(PeekMarks.Forget())) || Failed(ShellHistory.Clear())) return;
        CommandHistory.Clear();
        ShellRegisters.Clip = null;
        ShellRegisters.Peek = null;
        ShellRegisters.Out = null;
        ShellRegisters.Calc = null;
        ForgetFind();
        _lastPeek = null;
        _peeksLeft.Clear();
        _peeksUnwritten = false;
        _peekLast = null;
        _peekFilled = false;
        _peekRecalled = null;
        _peekShownLines = null;
        _marked = null;
        _textSearched = null;
        _cursor = null;
        _selection = null;
        _peekSeen = null;
        _peekRows = null;
        // (the window saved or brought back last stays, as "pb" on the info line: the saved windows are kept)
        _lastPeekChanged = true;
        _wordsShown = null;
        _lastSearch = null;
        // (the rows of again and changes are gone; those of peek saved are kept)
        if (_otherList is "again" or "changes") _otherList = null;
        // (what & repeats: a command typed)
        _repeat = null;
        _undo.Clear();
        _redo.Clear();
        _changeLost = false;
        Line(Lang.T("Forgotten: the commands typed, $clip, $peek, recent peeks, $out, $calc, what & repeats, the last search, the undo steps, the cursor and the selection"));
    }

    // "echo $file", "echo Tidied on $date": the text written as typed, with the $names put in ("$$": a "$"), a value
    // of several lines with all its lines. A $name that is no register and no name set by Beeline is told: nothing is
    // written. Changes nothing (no file, no last list, not $file)
    private void Echo(string text)
    {
        var unknown = ShellRegisters.NamesIn(_typedArgument ?? string.Empty)
            .FirstOrDefault(name => ShellRegisters.Get(name) is null && !ShellRegisters.IsReserved(name));
        if (unknown is not null)
        {
            Error(Lang.F("No register named {0} (reg lists them)", unknown));
            return;
        }

        // (a line at a time: a long value comes in pages)
        foreach (var line in text.Split('\n')) TextLine(line);
    }

    private bool RunCommand(string name, string argument)
    {
        _lookStarts = false;
        switch (name)
        {
            case "exit":
                // (in a macro: told, and nothing asked; with changes not written in the buffer: asked first at a terminal)
                // (exit in a script that the macro runs ends that run, as in any run)
                if (_inMacro && _runDepth == _macroRunDepth)
                {
                    Error(Lang.T("exit in a macro does not leave Beeline: type exit"));
                    return true;
                }

                return !MayLeave();
            // The buffer (see Buffers)
            case "buffer":
                BufferCommand(argument);
                break;
            case "write":
                WriteCommand(argument);
                break;
            case "drop":
                DropCommand(argument);
                break;
            case "pwd":
                Line(Directory);
                break;
            case "ls":
                ListDirectory(argument);
                break;
            case "cd":
                ChangeDirectory(argument);
                break;
            case "up":
                ChangeDirectory("..");
                break;
            case "home":
                ChangeDirectory(string.Empty);
                break;
            case "data":
                // (where it is: next to the program, or in the data of the user)
                ChangeDirectory(Path.GetFullPath(FileIo.GetDataDirectoryName()));
                break;
            case "protect":
                ProtectCommand(argument);
                break;
            case "open":
                Open(argument);
                break;
            case "replace":
                Replace(argument);
                break;
            case "tag":
                TagCommand(argument);
                break;
            case "tags":
                TagsCommand(argument);
                break;
            case "nav":
                Nav(argument);
                break;
            case "history":
                ListInto(argument, rest => ListHistory(int.MaxValue, rest));
                break;
            case "recent":
                ListInto(argument, rest => ListHistory(RecentFiles, rest));
                break;
            case "hotlist":
                if (Change(argument) is { } addHot) ChangeHotlist(Rest(argument), addHot);
                else ListHotlist(argument);
                break;
            case "peek":
                Peek(argument);
                break;
            case "find":
                ListInto(argument, Find);
                break;
            case "new":
                NewFile(argument);
                break;
            case "mkdir":
                MakeDirectory(argument);
                break;
            case "rename":
                Rename(argument);
                break;
            case "copy":
                CopyOrMove(argument, false);
                break;
            case "move":
                CopyOrMove(argument, true);
                break;
            case "delete":
                Delete(argument);
                break;
            case "info":
                Info(argument);
                break;
            case "convert":
                Convert(argument);
                break;
            case "insert":
                Insert(argument);
                break;
            case "blank":
                Blank(argument);
                break;
            case "input":
                Input(argument);
                break;
            case "shift":
                Shift(argument, false);
                break;
            case "shift!":
                Shift(argument, true);
                break;
            case "lines":
                Lines(argument);
                break;
            case "change":
                ChangeLines(argument);
                break;
            case "retype":
                ChangeTyped(argument);
                break;
            case "get":
                Get(argument);
                break;
            case "repeat":
                Repeat(argument);
                break;
            case "trim":
                ChangeText(argument, "trim");
                break;
            case "format":
                FormatFile(argument);
                break;
            case "diff":
                Diff(argument);
                break;
            case "split":
                Split(argument);
                break;
            case "grab":
                Grab(argument);
                break;
            case "trim!":
                ChangeText(argument, "trim!");
                break;
            case "set":
                Set(argument);
                break;
            case "preset":
                Preset(argument);
                break;
            case "reset":
                // ("reset separatorinvert" would put back all the settings: refused, set changes one)
                if (argument.Trim().Length > 0)
                {
                    Error(Lang.T("reset takes nothing after it: it puts back all the settings (set name value changes one)"));
                    break;
                }

                Reset();
                break;
            case "reload":
                Reload(argument);
                break;
            case "reg":
                Register(argument);
                break;
            case "clip":
                Clip(argument);
                break;
            case "file":
                FileCommand(argument);
                break;
            case "line":
                LineCommand(argument);
                break;
            case "print":
                PrintLines(argument);
                break;
            // The path or name of $file, or of a file or row given
            case "path":
            case "name":
                ClipPathOrName(name, argument);
                break;
            case "log":
                ShowLog(argument);
                break;
            case "version":
                Line(DialogText.ApplicationName + " " + DialogText.ApplicationVersion);
                break;
            case "about":
                About(argument);
                break;
            case "clear":
                // (in a terminal: else there is no screen, and nothing is done)
                ClearScreen?.Invoke();
                break;
            case "run":
                RunCommands(argument);
                break;
            case "macro":
                Macro(argument);
                break;
            case "echo":
                Echo(argument);
                break;
            case "calc":
                Calc(argument);
                break;
            case "words":
                WordsCommand(argument);
                break;
            case "word":
                WordCommand(argument);
                break;
            case "cursor":
                CursorCommand(argument);
                break;
            case "select":
                SelectCommand(argument);
                break;
            case "selection":
                SelectionCommand(argument);
                break;
            case "spell":
                SpellCommand(argument);
                break;
            case "forget":
                Forget(argument);
                break;
            case "again":
                ListAgain(argument);
                break;
            case "undo":
                Undo(argument, false);
                break;
            case "redo":
                Undo(argument, true);
                break;
            case "status":
                Status(argument);
                break;
            case "changes":
                if (argument.Trim().Length > 0) Error(Lang.T("changes takes nothing after it"));
                else ListChanges();
                break;
            case "help":
                Help(argument);
                break;
            case "explain":
                Explain(argument);
                break;
            default:
                Error(Lang.F("Unknown command: {0} (help commands lists the commands)", name));
                break;
        }

        return true;
    }

    // "add ..." (true) or "remove ..." (false) after "hot", or null for neither
    private static bool? Change(string argument) =>
        argument.TrimStart().Split(' ', 2)[0].ToLowerInvariant() switch
        {
            "add" => true,
            "remove" => false,
            _ => null
        };

    // What follows the first word of what follows a command

    private static string Rest(string argument)
    {
        var parts = argument.TrimStart().Split(' ', 2);
        return parts.Length > 1 ? parts[1] : string.Empty;
    }

    // A row that is not in the last list: told with how many rows it has (a list of one row: the file a command worked on)
    // After a numbered list that is not of files: what takes a row of that list
    private string NoRow(string row) =>
        _otherList == "peek saved" ? Lang.F("No row {0}: peek saved lists windows (peek back {0} shows one)", row)
        : _otherList == "again" ? Lang.F("No row {0}: again lists commands (again {0} runs one)", row)
        : _otherList == "changes" ? Lang.F("No row {0}: changes lists changes (undo takes back the newest)", row)
        : _otherList == "preset" ? Lang.F("No row {0}: preset lists presets (preset {0} loads one)", row)
        : !_listShown ? Lang.F("No row {0}: no list has been shown", row)
        : LastList.Count == 1 ? Lang.F("No row {0}: the last list has 1 row", row)
        : Lang.F("No row {0}: the last list has {1} rows", row, LastList.Count);

    /// <summary>
    /// The path a command is given: the number of a row of the last list, or a path (not full: from the directory
    /// the shell is in; "~": the home directory). Null (and told) for a number that is not a row
    /// </summary>
    private Item? Resolve(string argument, bool wantDirectory)
    {
        // "%" alone in the place of a file is $file, as in Vim ("peek %", "copy % backup"; a file named "%" is "./%")
        if (argument.Trim() == "%")
        {
            if (_file is not null) return new Item(_file, false);
            Error(Lang.T("% is $file, the file worked on last: none yet (peek notes.md)"));
            return null;
        }

        argument = argument.Trim().Trim('"');
        if (argument.Length > 0 && argument.All(char.IsAsciiDigit) && !Exists(PathOf(argument)))
        {
            if (RowOf(argument) is { } item) return item;
            Error(NoRow(argument));
            return null;
        }

        var path = PathOf(argument);
        return new Item(path, wantDirectory || System.IO.Directory.Exists(path));

        static bool Exists(string path) => File.Exists(path) || System.IO.Directory.Exists(path);
    }

    /// <summary>
    /// The file a word typed stands for, as the commands take it, for Tab (the headings of "shift 3 5 Do"): $names put
    /// in, a row of the last list ("3"), or a path. Nothing is told
    /// </summary>
    internal string CompletionFile(string typed)
    {
        // ("shift @ " and "shift % " and Tab: the headings of $file)
        if (typed is "@" or "%" && _file is not null) return _file;
        var word = ShellRegisters.Expand(typed, int.MaxValue).Trim().Trim('"');
        return RowOf(word)?.Path ?? PathOf(word);
    }

    // A path typed, as a full path: "~" is the home directory, and a path that is not full is taken from the
    // directory the shell is in (on Windows "/docs" from its drive, not from the drive Beeline was started on)
    private string PathOf(string typed)
    {
        if (typed.Length == 0) return Directory;
        typed = Shell.FromHome(typed);
        try
        {
            // (with a base path, a path from the root without a drive, "/docs" on Windows, is on the drive of the
            // base path: not on the drive Beeline was started on)
            return Path.GetFullPath(typed, Directory);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return typed;
        }
    }

    // "cd notes", "cd 2": a directory; "cd plot.md", "cd 3" on a file (of the history, a search ...): the
    // directory of the file, which is then the last list ("open 1"), and where it went is told
    private void ChangeDirectory(string argument)
    {
        // "cd -": the directory the shell was in before ($prev), as in bash; again: back (a directory named "-" is "cd ./-")
        if (argument.Trim() == "-")
        {
            if (_previousDirectory is null)
            {
                Error(Lang.T("No directory before this one yet: cd - goes back after cd, up, home, hot ..."));
                return;
            }

            if (!System.IO.Directory.Exists(_previousDirectory))
            {
                Error(Lang.F("{0} is not there any more: Beeline stays here", _previousDirectory));
                return;
            }

            GoTo(_previousDirectory);
            Line(Directory);
            return;
        }

        var item = argument.Trim().Length == 0 ? new Item(PathOf("~"), true) : Resolve(argument, true);
        // (the buffer is no file in a directory to go to)
        if (item is null || RefusedBuffer(item.Path)) return;
        if (!System.IO.Directory.Exists(item.Path) && File.Exists(item.Path) &&
            Path.GetDirectoryName(Path.GetFullPath(item.Path)) is { Length: > 0 } folder)
        {
            GoTo(folder);
            LastList = [new(Path.GetFullPath(item.Path), false, item.At)];
            Line(Lang.F("In {0} (the directory of {1})", Directory, Path.GetFileName(item.Path)));
            return;
        }

        if (!System.IO.Directory.Exists(item.Path))
        {
            Error(Lang.F("Not found: {0}", item.Path));
            return;
        }

        GoTo(item.Path);
    }

    // The directory the shell was in before the one it is in ("cd -", $prev; null: none yet). Kept while Beeline runs,

    private static string? _previousDirectory;

    // The directory followed when the shell went with it (renamed, moved or deleted): the move is not one to go back
    // from with "cd -"
    private bool _directoryFollowed;

    /// <summary>
    /// No directory before this one (a new Beeline, or a test)
    /// </summary>
    internal static void ForgetPreviousDirectory() => _previousDirectory = null;

    /// <summary>
    /// A file or directory has a new path: the directory the shell was in before follows it, when it is the one, or in it
    /// </summary>
    internal static void PreviousFollows(string oldPath, string newPath)
    {
        if (_previousDirectory is { } previous && FileOperations.FollowedPath(previous, oldPath, newPath) is { } path)
        {
            _previousDirectory = path;
        }
    }

    // The directory the shell is in from now on
    private void GoTo(string path)
    {
        Directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (Directory.Length == 0 || !Path.IsPathRooted(Directory)) Directory = Path.GetFullPath(path);
    }

    // "ls", "ls notes", "ls 2": the folders and files of a directory (hidden ones left out: FileOperations.IsHidden);
    // "ls -a": those too
    private void ListDirectory(string argument)
    {
        // "-a": hidden ones too; "-l": the full paths (for scripts); "-d": when each
        // file was last changed, "-s": its size (after the name, as find -d and recent -s show them); before the
        // directory, in any order ("ls -a -l notes"). Another word that starts with "-" ("-x", "-ab", "--") is told,
        // unless a directory here has that name ("ls -x"); a directory named as an option is "ls ./-d"
        var (all, full, dates, sizes) = (false, false, false, false);
        while (argument.TrimStart() is ['-', ..] trimmed)
        {
            var word = trimmed.Split(null, 2)[0];
            if (word is not ("-a" or "-l" or "-d" or "-s"))
            {
                if (System.IO.Directory.Exists(PathOf(word))) break;
                Error(Lang.F("Not taken: {0} (-a hidden ones too, -l full paths, -d dates, -s sizes)", word));
                return;
            }

            if (word == "-a") all = true;
            else if (word == "-l") full = true;
            else if (word == "-d") dates = true;
            else sizes = true;
            argument = trimmed[word.Length..];
        }

        // "ls notes -d": the options go before the directory (a directory whose name has " -d" in it is listed)
        var rest = argument.Trim();
        if (rest.Length > 0 && rest[0] != '"' && !System.IO.Directory.Exists(PathOf(rest)) &&
            Words(rest).Skip(1).Any(word => word is "-a" or "-l" or "-d" or "-s"))
        {
            Error(Lang.T("Give the options before the directory: ls -d notes"));
            return;
        }

        var item = Resolve(argument, true);
        if (item is null) return;
        if (!System.IO.Directory.Exists(item.Path))
        {
            Error(Lang.F("Not found: {0}", item.Path));
            return;
        }

        try
        {
            var info = new DirectoryInfo(item.Path);
            // The folders first, then the files, each by name (letter case alike)
            var rows = info.EnumerateDirectories().Where(Listed).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .Select(d => (new Item(d.FullName, true),
                    full ? Path.TrimEndingDirectorySeparator(d.FullName) + "/" : d.Name + "/"))
                .Concat(info.EnumerateFiles().Where(Listed).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(f => (new Item(f.FullName, false), full ? f.FullName : f.Name)))
                .ToList();
            if (dates || sizes) rows = WithDatesAndSizes(rows, dates, sizes, full);
            Line(item.Path);
            List(rows, Lang.T("(empty)"), "ls " + NameShown(item.Path, true).TrimEnd('/'));
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Error(Lang.F("{0} cannot be read: {1}", item.Path, e.Message));
        }

        bool Listed(FileSystemInfo entry) => all || !FileOperations.IsHidden(entry);
    }

    // The rows of ls with when each file was last changed and its size after the name, lined up (not after full
    // paths: the rows would be wider than the window). A directory has neither: its date changes with the files in it
    private static List<(Item Item, string Text)> WithDatesAndSizes(List<(Item Item, string Text)> rows, bool dates,
        bool sizes, bool full)
    {
        var files = rows.Where(row => !row.Item.IsDirectory).ToList();
        var width = full || files.Count == 0 ? 0 : files.Max(row => TextMetrics.WidthOf(row.Text));
        var sizeTexts = sizes ? files.ToDictionary(row => row.Item.Path, row => SizeOf(row.Item.Path)) : null;
        var sizeWidth = sizeTexts is { Count: > 0 } ? sizeTexts.Values.Max(TextMetrics.WidthOf) : 0;
        return [.. rows.Select(row => row.Item.IsDirectory
            ? row
            : (row.Item, Padded(row.Text, width) +
                         (dates ? "  " + (ChangedOf(row.Item.Path) ?? "-") : string.Empty) +
                         (sizeTexts is not null ? "  " + sizeTexts[row.Item.Path].PadLeft(sizeWidth) : string.Empty)))];
    }

    // What "hist" or "recent" is asked to show: the text of -t, the text of "hist filter", and the options
    private readonly record struct HistoryAsked(string? Search, string? Filter, bool Peeks, bool Full, bool Sizes, bool Folder, bool ByName);

    // The options of "hist" ("history": true) or "recent", and the words after them. Null (and told) when they are not
    // taken
    private HistoryAsked? HistoryAskedOf(bool history, string argument)
    {
        // "recent -t storm": the files with the text in a line, with the line found (as find -t)
        var (before, search) = TextOption(argument);
        if (search == string.Empty)
        {
            Error(history
                ? Lang.T("Give a text after -t: hist -t storm, hist -t *")
                : Lang.T("Give a text after -t: recent -t storm, recent -t *"));
            return null;
        }

        var (options, rest) = LeadingOptions(before);
        // "hist filter draft" ("hist -l -s filter draft": with options)
        string? filter = null;
        if (history && rest.Split(' ', 2)[0].Equals("filter", StringComparison.OrdinalIgnoreCase))
        {
            var typed = Rest(rest).Trim();
            filter = Unquoted(typed) ?? typed;
            if (filter.Length == 0)
            {
                Error(Lang.T("Give a text: hist filter draft (or *.md)"));
                return null;
            }

            rest = string.Empty;
        }

        // "recent -p": the peeks alone, without sizes and lines found
        var peeks = !history && options.Contains("-p");
        if (peeks && (search is not null || options.Contains("-s")))
        {
            Error(Lang.T("recent -p lists peeks: -s and -t are for files (recent -p -f, recent -p -n)"));
            return null;
        }

        var unknown = options.Where(option => option is not ("-l" or "-s" or "-f" or "-n") && !(peeks && option == "-p"))
            .Concat(Words(rest)).ToList();
        if (unknown.Count > 0)
        {
            Error(history
                ? Lang.F("Not taken: {0} (-l full paths, -s sizes, -f folder/name, -n by name)", string.Join(' ', unknown))
                : Lang.F("Not taken: {0} (-l full paths, -s sizes, -f folder/name, -n by name, -p peeks)", string.Join(' ', unknown)));
            return null;
        }

        return new HistoryAsked(search, filter, peeks, options.Contains("-l"), options.Contains("-s"), options.Contains("-f"),
            options.Contains("-n"));
    }

    // "hist", "recent": the files by name and when they were opened. Options before anything else, in any order:
    // "-l" the full paths, "-s" the size of each file, "-f" the folder and the name ("Book/chapter-3.md"), "-n" sorted
    // by name (the rows are numbered as shown, so "open 3" is row 3 of the sorted list)
    private void ListHistory(int most, string argument)
    {
        var history = most == int.MaxValue;
        if (HistoryAskedOf(history, argument) is not var (search, filter, peeks, full, sizes, folder, byName)) return;
        FileHistory.Load();
        var name = history ? "hist" : "recent";
        var entries = peeks ? [] : FileHistory.Items.Take(most).ToList();
        List<PeekMarks.Window> windows = history || search is not null ? [] : RecentPeeks();
        // (the names of the files and the peeks found together: two files with one name get the folder in both parts.
        // With the full paths the folder is in them already)
        List<string> paths = [.. entries.Select(entry => entry.Path).Concat(windows.Select(window => window.Path))
            .Distinct(FileOperations.NameComparer)];
        var shownNames = Names(paths.Select(path => (path, false)).ToList(), full, withFolder: folder && !full);
        var nameOf = paths.Zip(shownNames).ToDictionary(pair => pair.First, pair => pair.Second, FileOperations.NameComparer);
        List<string> names = [.. entries.Select(entry => nameOf[entry.Path])];
        // Sorted by what is shown (letter case alike), and the same names by path, so the order is always the same
        var order = Enumerable.Range(0, entries.Count).ToList();
        if (byName)
        {
            order = [.. order.OrderBy(i => names[i], StringComparer.OrdinalIgnoreCase).ThenBy(i => entries[i].Path, StringComparer.Ordinal)];
        }

        entries = [.. order.Select(i => entries[i])];
        names = [.. order.Select(i => names[i])];
        // (the dates lined up after the names; after full paths not: the rows would be wider than the window)
        var width = full || shownNames.Count == 0 ? 0 : shownNames.Max(TextMetrics.WidthOf);
        var sizeTexts = sizes ? entries.Select(entry => SizeOf(entry.Path)).ToList() : null;
        var sizeWidth = sizeTexts is { Count: > 0 } ? sizeTexts.Max(TextMetrics.WidthOf) : 0;
        var rows = entries.Select((entry, i) => (Item: new Item(entry.Path, false), Text:
            Padded(names[i], width) + "  " +
            // (a time not known, from a line that could not be read: blank)
            (entry.Opened == DateTime.MinValue ? new string(' ', HistoryTime.Length) : IsoDateTime.Local(entry.Opened, HistoryTime)) +
            (sizeTexts is null ? string.Empty : "  " + sizeTexts[i].PadLeft(sizeWidth)))).ToList();
        if (search is not null)
        {
            // The rows with the text: the line found instead of the date ("02-storm.md:3  The storm came"), numbered
            // as in the whole list, so "open 4" opens row 4 at that line
            var (shown, found) = FoundRows([.. entries.Select(entry => entry.Path)], rows, names, search, !full,
                _ => true);
            Filtered(shown, i => found[i] && (filter is null || Fits(filter, entries[i].Path, null)),
                Lang.F("No file has {0} in a line", search), name);
            return;
        }

        if (filter is not null)
        {
            Filtered(rows, i => Fits(filter, entries[i].Path, null), Lang.F("No files with {0} in them", filter), name);
            return;
        }

        // (the length of the name at the start of each row: in the window in the color of the names of status)
        List<int> nameLengths = [.. names.Select(shown => shown.Length)];
        if (windows.Count == 0)
        {
            if (peeks) List([], Lang.T("No recent peeks yet: peek a file"), RecentPeeksCommand);
            else if (rows.Count == 0) List(rows, Lang.T("No files changed yet"), name);
            else ListPeeks(rows, [], false, name, nameLengths);
            if (!history && !peeks) WhereYouAre();
            return;
        }

        // The peeks after the files, sorted as they are
        if (byName)
        {
            windows = [.. windows.OrderBy(window => nameOf[window.Path], StringComparer.OrdinalIgnoreCase)
                .ThenBy(window => window.Path, StringComparer.Ordinal)];
        }

        // (lined up with the files; -p has no files)
        List<(Item Item, string Text)> peekRows = [.. windows.Select(window => (new Item(window.Path, false, Window: window),
            Padded(nameOf[window.Path], width) + "  " + RangeText(window with { Count = (window.LastShown ?? window.First) - window.First + 1 })))];
        ListPeeks(rows, peekRows, peeks, peeks ? RecentPeeksCommand : name,
            [.. nameLengths, .. windows.Select(window => nameOf[window.Path].Length)]);
        if (!peeks) WhereYouAre();
    }

    // Under "recent": where you are in two lines, for a window with the line across and the info line off. The file and
    // the line @ is, the last list as the line across tells it, and how many files $nav, $grab and $split hold (English:
    // the signs and the names are the same in all languages, as on the info line). In the window the signs and the
    // names in the color of the names of status, the values as they are
    private void WhereYouAre()
    {
        var list = ListShown();
        var at = "@ " + OnOneLine(AtShown()) + "   ";
        var first = at + list;
        var styles = new SyntaxStyle[first.Length];
        styles[0] = SyntaxStyle.Name;
        // ("list:" in any language: up to the colon)
        var colon = list.IndexOf(':');
        Array.Fill(styles, SyntaxStyle.Name, at.Length, colon >= 0 ? colon + 1 : 0);
        StyledTextLine(new StyledLine(first, 0, styles));
        FileNavigation.Load();
        (string Name, int Count)[] counts = [("$nav", FileNavigation.Items.Count), ("$grab", _grabbed.Count), ("$split", SplitFiles().Count)];
        var second = string.Join("   ", counts.Select(count => count.Name + " " + count.Count.ToString(CultureInfo.InvariantCulture)));
        styles = new SyntaxStyle[second.Length];
        foreach (var (shownName, _) in counts) Array.Fill(styles, SyntaxStyle.Name, second.IndexOf(shownName, StringComparison.Ordinal), shownName.Length);
        StyledTextLine(new StyledLine(second, 0, styles));
    }

    // The rows of the peeks after those of the files, numbered on. In the window the names in the color of the names of
    // status ("nameLengths": the length of the name at the start of each row, the files first), and "Peeks:" a heading
    private void ListPeeks(List<(Item Item, string Text)> rows, List<(Item Item, string Text)> peekRows, bool peeks, string name,
        IReadOnlyList<int> nameLengths)
    {
        ShowRows([.. rows.Concat(peekRows).Select(row => row.Item)], name);
        var digits = DigitsOf(rows.Count + peekRows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            NamedListRow(i + 1, digits, rows[i].Text, nameLengths[i]);
            RowShown(rows[i].Item);
        }

        // (recent > $files keeps the files alone, so a file is there once)
        if (!peeks && peekRows.Count > 0) HeadingLine(Lang.T("Peeks:"));
        for (var i = 0; i < peekRows.Count; i++)
        {
            NamedListRow(rows.Count + i + 1, digits, peekRows[i].Text, nameLengths[rows.Count + i]);
            if (peeks) RowShown(peekRows[i].Item);
        }
    }

    // The rows of a list that a filter fits, numbered as in the whole list, which is the last list ("open 7" is row 7
    // of the list without the filter); what is told when none does
    private void Filtered(IReadOnlyList<(Item Item, string Text)> rows, Func<int, bool> fits, string none, string name)
    {
        ShowRows([.. rows.Select(row => row.Item)], name);
        var width = rows.Count.ToString().Length;
        var found = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            if (!fits(i)) continue;
            Row(i + 1, width, rows[i].Text);
            RowShown(rows[i].Item);
            found++;
        }

        if (found == 0) Line(none);
    }

    // The rows of files with a text in a line (recent -t, tags -t): the line found instead of the rest of the row
    // ("02-storm.md:3  The storm came"), and the row opens at it ("open 4"); the other rows as they were. "lineUp":
    // the lines found start in one column (not after full paths, which would make the rows wider than the window).
    // "look": the files read (only text files are)
    private static (List<(Item Item, string Text)> Rows, List<bool> Found) FoundRows(IReadOnlyList<string> paths,
        IReadOnlyList<(Item Item, string Text)> rows, IReadOnlyList<string> names, string text, bool lineUp,
        Func<int, bool> look)
    {
        var pattern = FileSearch.WildcardText(text);
        var found = paths.Select((path, i) => look(i) ? FileSearch.FirstLineWith(path, pattern) : null).ToList();
        var width = !lineUp ? 0 : found.Select((line, i) => line is null ? 0 : TextMetrics.WidthOf(names[i]) + 1 +
            (line.Value.Line + 1).ToString(CultureInfo.InvariantCulture).Length).DefaultIfEmpty(0).Max();
        var shown = rows.Select((row, i) => found[i] is { } line
            ? (new Item(paths[i], false, (line.Line + 1, 1), text),
                Padded(names[i] + ":" + (line.Line + 1).ToString(CultureInfo.InvariantCulture), width) + "  " + line.Text)
            : row).ToList();
        return (shown, found.Select(line => line is not null).ToList());
    }

    // A filter fits a path (or a name it has: of a directory of the hotlist): the text is in it (letter case alike),
    // or a pattern ("*.md") fits the name of the file or directory, or the name
    private static bool Fits(string filter, string path, string? name)
    {
        if (ShellCompletion.IsPattern(filter))
        {
            return ShellCompletion.PatternFits(filter, Path.GetFileName(Path.TrimEndingDirectorySeparator(path))) ||
                   (name is { Length: > 0 } && ShellCompletion.PatternFits(filter, name));
        }

        return path.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
               (name is not null && name.Contains(filter, StringComparison.OrdinalIgnoreCase));
    }

    // "hot": the directories of the hotlist; "hot filter notes" those with a text in their name or path
    private void ListHotlist(string argument)
    {
        DirectoryHotlist.Load();
        var entries = DirectoryHotlist.Items.ToList();
        var rows = entries.Select(entry =>
            (new Item(entry.Path, true),
                (entry.Name.Length > 0 ? entry.Name + "  " : string.Empty) + Shown(entry.Path, true))).ToList();
        if (FilterOf(argument) is { } asked)
        {
            var filter = asked.Text;
            if (filter.Length == 0)
            {
                Error(Lang.T("Give a text: hot filter notes"));
                return;
            }

            Filtered(rows, i => Fits(filter, entries[i].Path, entries[i].Name),
                Lang.F("No directories with {0} in them", filter), "hot");
            return;
        }

        List(rows, Lang.T("No directories in the hotlist"), "hot");
    }

    private void ShowLog(string argument)
    {
        // ("log 5" or "log +5": the last 5 lines)
        var count = IsNumber(argument.Trim().TrimStart('+'), out var n) && n > 0 ? n : 20;
        foreach (var line in EventLog.All.Skip(Math.Max(0, EventLog.All.Count - count))) Line(line);
    }

    // "about": Beeline, the version and the author, and where to read more; "about license": the license
    private void About(string argument)
    {
        var what = argument.Trim().ToLowerInvariant();
        if (what.Length > 0 && what != "license")
        {
            Error(Lang.T("Give nothing, or license: about license"));
            return;
        }

        // The columns of the window (0: not a terminal, or one that does not tell its size)
        var width = WindowColumns(0);
        if (what == "license")
        {
            // In a terminal a line wider than the window is broken between words (the paragraphs of the license are
            // one line each); to a file or a program, as it is
            foreach (var line in TextBuffer.Normalize(SoftwareLicense.GetLicenseText()).TrimEnd('\n').Split('\n'))
            {
                if (width == 0 || TextMetrics.WidthOf(line) <= width) Line(line);
                else foreach (var part in Tools.Wrap(line, width)) Line(part);
            }

            return;
        }

        // The bee and the name, as on the splash screen, then the version, how to begin, and where to read more
        ShowLogo();
        var version = DialogText.ApplicationName + " " + DialogText.ApplicationVersion + " " + DialogText.ApplicationBy;
        Line(version);
        // (the commands in a column, in the color of the commands, as help shows them)
        CommandRows(
        [
            new("help", Lang.T("Help overview")),
            new("help -t text", Lang.T("Search help text")),
            new("about license", Lang.T("Show license")),
            new("exit", Lang.T("Leave Beeline"))
        ], string.Empty);
        // (broken between words as wide as the line of the version, or the window when it is narrower)
        GuidesLine(Math.Min(TextMetrics.WidthOf(version), WindowColumns(DefaultColumns)));
    }

    // Where to read more: the guides, as about and the help overview end, broken between words at the width given
    private void GuidesLine(int width) =>
        WrappedLines(Lang.T("See all features, tutorials, and specifications in the accompanying Markdown and PDF guides."), width: width);

    // A heading of help, as WrappedLine: in the window, in the color of a heading
    private void HeadingLine(string text) => WrappedLines(text, style: SyntaxStyle.Heading4);

    // A text as lines no wider than the window (or the width given), broken between words (in a narrow window the
    // terminal would break a line in the middle of a word), each after the indent, in a style (None: plain). Joiner
    // holds words together while the text is broken, and is a blank after
    private void WrappedLines(string text, string indent = "", SyntaxStyle style = SyntaxStyle.None, int width = 0)
    {
        width = width > 0 ? width : WindowColumns(DefaultColumns);
        foreach (var part in Tools.Wrap(text, Math.Max(1, width - indent.Length)))
        {
            var line = indent + part.Replace(Joiner, ' ');
            if (style == SyntaxStyle.None) Line(line);
            else StyledTextLine(new StyledLine(line, indent.Length, Styled(part.Length, part.Length, style)));
        }
    }

    // What holds a name together while a line of help is broken ("3 Input"): a char of the private use area, so the
    // no-break spaces of a language file (French « {0} ») stay as they are
    private const char Joiner = '\uE000';

    // The styles of a row of "length" chars: the first "count" in a style, the rest none
    private static SyntaxStyle[] Styled(int length, int count, SyntaxStyle style)
    {
        var styles = new SyntaxStyle[length];
        Array.Fill(styles, style, 0, Math.Min(count, length));
        return styles;
    }

    // What +, ++, - and -- do to the window of the last peek, with the steps set (peekstep, peekbigstep)
    private static string PeekStepText() => Shell.PeekStep == 1
        ? Lang.F("Show 1 line further down (++: {0}), or up (-, --)", Shell.PeekBigStep)
        : Lang.F("Show {0} lines further down (++: {1}), or up (-, --)", Shell.PeekStep, Shell.PeekBigStep);

    // Rows of a command and what it does, what it does in a column after the widest command, and the command in the color
    // of the commands. A row is written whole: the window breaks a row wider than it at a blank, and lines up the rest
    // under the column, or, in a window with too little room beside the commands, puts what it does below the command
    // (StyledLine.Hanging). To a file, $out and clip a row is one line
    // The verbose command a short form runs is in the color of the commands too ("history: ...", HelpRow.Runs)
    // ("widest": the column of what the rows do, when rows in parts are to line up; 0: after the widest command here)
    private void CommandRows(IReadOnlyList<HelpRow> rows, string indent, int widest = 0)
    {
        widest = widest > 0 ? widest : rows.Max(row => row.Command.Length) + 2;
        foreach (var help in rows)
        {
            var row = indent + help.Command.PadRight(widest) + help.Text;
            var styles = Styled(row.Length - indent.Length, help.Command.Length, SyntaxStyle.Code);
            Array.Fill(styles, SyntaxStyle.Code, widest, help.Runs.Length);
            StyledTextLine(new StyledLine(row, indent.Length, styles) { Hanging = indent.Length + widest });
        }
    }

    private void Help(string argument)
    {
        var rows = HelpRows().ToList();
        // "help -t start": the rows with the text in the command or in what it does (the names set by Beeline too)
        if (TextOption(argument) is { Text: { } search } option)
        {
            HelpSearch([.. ShortFormRows(rows), .. VerboseRows(rows), .. ListedNameRows(),
                .. LineKeyRows(), .. VimKeyRows()], option.Before, search);
            return;
        }

        var name = argument.Trim().ToLowerInvariant();
        // "help short", "help commands 3", "help keys", "help vim", "help names", "help all": a part of help, or a group
        // of a part. The words are no command, short form or name, so a command is never taken for them (HelpGuideTests)
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0 && HelpParts.Contains(words[0]))
        {
            HelpPart(rows, words);
            return;
        }

        // "help $line": the name set by Beeline; $clip, $peek, $calc and $out also with the rows of the command
        if (NameRows().FirstOrDefault(row => row.Command == name) is { Command: not null } named)
        {
            CommandRows([named], string.Empty);
            if (name is not ("$clip" or "$peek" or "$calc" or "$out")) return;
        }

        if (name.Length > 0)
        {
            var letter = argument.Trim();
            // A short form ("help c", "help @", "help ^", "help !3"): its row of the short forms, and below it the rows of
            // the verbose command it runs, in one column (the commands that start with a line together, below: help +12)
            if (!PlusCommand.Is(letter) && ShortFormRowOf(rows, letter.Length == 1 ? letter : name) is { } shortForm)
            {
                CommandRows([shortForm, .. SignRowsOf(rows, letter, shortForm), .. VerboseRowsOf(rows, shortForm)], "  ");
                return;
            }

            // The command, or the long name of a short one ("hist": history)
            // (a letter of the short language: the command it runs, "help x" is clip, "help U" redo, typed as it is)
            var full = ShortFormsOf.FirstOrDefault(form => form.Short == (letter.Length == 1 ? letter : name)).Command ??
                       (letter.Length == 1 && CommandLanguage.CommandOf(letter[0]) is { } runs ? runs : null) ?? name switch
                       {
                           // (one row tells both)
                           "name" => "path",
                           "+" or "++" or "-" or "--" or "." or "/" or "?" or "$peek" => "peek",
                           _ when name.Length > 1 && name[0] == '/' => "peek",
                           ".." => "input",
                           "$clip" => "clip",
                           "$calc" => "calc",
                           "$out" => "get",
                           _ when name.StartsWith('!') => "again",
                           // ("+12", "+12!": the commands on a line of $file)
                           _ when PlusCommand.Is(name) => PlusHelp,
                           _ => name
                       };
            // ("i": input before, told with input)
            full = full.Split(' ')[0];
            // (all the rows of the command: "help clip" tells each of its forms)
            // ("trim!", "shift!": with the command)
            // (the steps "+ n" ... with peek)
            // ("peek, .": the command before a comma)
            // ("get: Esc, o, O", "input: Esc, k, j": the keys of Vim with the command, before a colon)
            // ("help esc", "help enter": the rows of keys are written Esc and Enter)
            // (the commands on a line of $file, "+12 text", with each other: help +12)
            var found = full == PlusHelp ? rows.Where(r => PlusCommand.Is(r.Command)).ToList()
                : [.. rows.Where(r => r.Command.Split(' ')[0].TrimEnd('!', ',', ':').Equals(full.TrimEnd('!'), StringComparison.OrdinalIgnoreCase) ||
                                      (full == "enter" && r.Command == "Shift+Enter") ||
                                      (full == "shift+enter" && r.Command.EndsWith(": Shift+Enter", StringComparison.Ordinal)) ||
                                      (full == "peek" && !PlusCommand.Is(r.Command) && r.Command[0] is '+' or '/')),
                    // ("help ctrl+d", "help shift+tab", "help ctrl+r", "help y": any key of a row of the keys of the line and
                    // the window, or of Vim; not for a command, so "help set" stays the rows of set)
                    .. KeyRowsOf(letter.Length == 1 ? letter : name)];
            if (found.Count == 0)
            {
                Error(Lang.F("Unknown command: {0} (help commands lists the commands)", letter.Length == 1 ? letter : name));
                return;
            }

            CommandRows(found, string.Empty);
            return;
        }

        // "help" alone: the help overview, with what help alone does (the row of help) under the heading, then the other
        // rows of help of help itself, and the groups of short forms and commands
        HeadingLine(Lang.T("Help overview:"));
        WrappedLines(rows.First(row => row.Command == "help").Text);
        CommandRows([.. rows.Where(row => row.Command.StartsWith("help ", StringComparison.Ordinal))], "  ");
        Line();
        HeadingLine(Lang.T("Groups of short forms (help short 5):"));
        NumberedLine(ShortFormGroups(rows).Select(group => group.Heading));
        Line();
        HeadingLine(Lang.T("Groups of commands (help commands 2):"));
        NumberedLine(CommandGroups().Select(group => group.Heading));
        // (and where to read more, as about ends)
        Line();
        GuidesLine(WindowColumns(DefaultColumns));
    }

    /// <summary>
    /// The words of the parts of help: "help short", "help commands", "help keys", "help vim", "help names" and
    /// "help all". The same in all languages, as the commands
    /// </summary>
    internal static readonly string[] HelpParts = ["short", "commands", "keys", "vim", "names", "all"];

    // A part of help: the short forms, the commands, the keys (of the line and the window, and of Vim), the keys of Vim
    // alone, the names or all of help, or a group of the short forms or the commands by number ("help commands 2")
    private void HelpPart(List<HelpRow> rows, string[] words)
    {
        var part = words[0];
        var count = part switch
        {
            "short" => ShortFormGroups(rows).Count,
            "commands" => CommandGroups().Count,
            _ => 0
        };
        int? group = null;
        if (words.Length > 1)
        {
            if (count > 0 && words.Length == 2 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
                number >= 1 && number <= count)
            {
                group = number;
            }
            else
            {
                Error(count > 0
                    ? Lang.F("Give the number of a group, 1 to {0}: help {1} 2", count, part)
                    : Lang.F("Type help {0} alone", part));
                return;
            }
        }

        switch (part)
        {
            case "short":
                ShortFormsPart(rows, group);
                return;
            case "commands":
                CommandsPart(group);
                return;
            case "keys":
                LineAndWindowKeysPart();
                Line();
                VimKeysPart();
                return;
            case "vim":
                VimKeysPart();
                return;
            case "names":
                NamesPart();
                return;
        }

        // "help all": the short forms first, then the verbose commands, the keys of the line typed and of the window,
        // the keys of Vim, and the names set by Beeline
        ShortFormsPart(rows, null);
        Line();
        CommandsPart(null);
        Line();
        LineAndWindowKeysPart();
        Line();
        VimKeysPart();
        Line();
        NamesPart();
    }

    // The short forms, in groups, each under a numbered heading (or the one group asked for), in the same columns
    private void ShortFormsPart(List<HelpRow> rows, int? group)
    {
        HeadingLine(Lang.T("Short forms:"));
        GroupRows(ShortFormGroups(rows), group);
    }

    // The verbose commands, in groups, each under a numbered heading (or the one group asked for), in the same columns
    private void CommandsPart(int? group)
    {
        HeadingLine(Lang.T("Commands:"));
        // (how the rows are written: n is no short form, but a row of a list in the place of a file)
        WrappedLines(Lang.T("[...] can be left out, a|b is a or b, and n is a row of the last list (open 3, cd 2)"));
        GroupRows([.. CommandGroups().Select(found => found with { Rows = VerboseRows(found.Rows) })], group);
    }

    // The names set by Beeline, as help lists them: without %, which is with the short forms (Places)
    internal static List<HelpRow> ListedNameRows() => [.. NameRows().Where(row => row.Command != "%")];

    // The rows of the keys of the line and the window, and of Vim, with a key typed after help ("ctrl+d", "shift+tab",
    // "y"): a key of more than one char in any letter case, a letter as typed (A is not a). None for a command
    private static IEnumerable<HelpRow> KeyRowsOf(string key) =>
        Commands.IsKnown(key)
            ? []
            : LineKeyRows().Concat(VimKeyRows()).Where(row => KeysOf(row.Command).Any(one =>
                one.Equals(key, key.Length == 1 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)));

    // The keys of a row of keys: "Tab, Shift+Tab" is Tab and Shift+Tab, "d, c, y + motion" is d, c and y, "w, b, e (W, B,
    // E)" is w, b, e, W, B and E, "f, F, t, T + char; ;, ," has ; and , too, and "i(, a(" are keys with a bracket. Each
    // part between ", " or "; " gives its first word, and any word in brackets after it
    private static IEnumerable<string> KeysOf(string keys) =>
        keys.Split([", ", "; "], StringSplitOptions.None)
            .SelectMany(part => part.Split(' ') is var words ? words.Take(1).Concat(words.Skip(1).Where(word => word.StartsWith('('))) : [])
            .Select(key => key.StartsWith('(') ? key[1..] : key)
            .Select(key => key.EndsWith(')') && !key.Contains('(') ? key[..^1] : key)
            .Where(key => key.Length > 0);

    // The names set by Beeline, with their heading
    private void NamesPart()
    {
        HeadingLine(Lang.T("Names set by Beeline, put in any command (reg lists the names with the values):"));
        CommandRows(ListedNameRows(), "  ");
    }

    // Groups of rows, each under its number and heading in the color of the headings, and the rows of all groups in the
    // same columns; or the group with the number alone
    private void GroupRows(List<HelpGroup> groups, int? only)
    {
        var widest = groups.SelectMany(found => found.Rows).Max(row => row.Command.Length) + 2;
        for (var i = 0; i < groups.Count; i++)
        {
            if (only is { } number && number != i + 1) continue;
            // (the heading broken between words in a narrow window, as the other lines of help)
            WrappedLines((i + 1).ToString(CultureInfo.InvariantCulture) + " " + groups[i].Heading, "  ", SyntaxStyle.Heading4);

            CommandRows(groups[i].Rows, "  ", widest);
        }
    }

    // Names with their numbers, as lines under a heading: "  1 Places, 2 Lines of $file, ...", broken between the names,
    // never inside one
    private void NumberedLine(IEnumerable<string> names) =>
        WrappedLines(string.Join(", ", names.Select((name, i) => ((i + 1).ToString(CultureInfo.InvariantCulture) + " " + name).Replace(' ', Joiner))), "  ");

    // A row of help that is a short form, shown with the short forms: a command that starts with a line or a sign of
    // peek ("+12 text", "+ n", "/text"), and the short program
    private static bool IsShortFormRow(string command) => command[0] is '+' or '/' || command == "o10p1l20";

    // The rows of the commands, as help lists them after the short forms (and the guide to the commands)
    internal static List<HelpRow> VerboseRows(IEnumerable<HelpRow> rows) =>
        [.. rows.Where(row => !IsShortFormRow(row.Command))];

    // The short forms, as help lists them first, in groups by what they do, each under a heading: the places (@, %, a
    // line), the commands that start with a line, input, peek, print, the cursor and the selection, files, replace and
    // undo, and running commands. The short names and the letters of short programs are by the verbose command they run
    // ("h, hist  history: ..."), in the color of the commands; one that no group names is in the last group, so none is
    // left out. The headings are looked up when shown: the language can change
    internal static List<HelpGroup> ShortFormGroups(List<HelpRow> rows)
    {
        var named = ShortNameRows(rows).ToList();
        var taken = new HashSet<string>(StringComparer.Ordinal) { "print", "ls" };

        // (the rows of the short names that run these commands, in this order)
        IEnumerable<HelpRow> Named(params string[] commands)
        {
            taken.UnionWith(commands);
            return [.. named.Where(row => commands.Contains(row.Runs)).OrderBy(row => Array.IndexOf(commands, row.Runs))];
        }

        List<HelpGroup> groups =
        [
            new(Lang.T("Places"),
            [
                new("@", Lang.T("File and line you are at: $file at $line (word @ 3 delete)")),
                new("%", NameRows().First(row => row.Command == "%").Does),
                new("+12, 16-24", Lang.T("Line 12, or lines 16 to 24, in any command: open notes.md +12")),
                new("a%+6", Lang.T("Line commands also work without blanks: a%+6 is input % +6"))
            ]),
            // ("+_ text" too)
            new(Lang.T("Lines of $file"),
            [
                .. rows.Where(row => row.Command.Length > 1 && row.Command[0] == '+' && (char.IsAsciiDigit(row.Command[1]) || row.Command[1] is '.' or '_'))
            ]),
            new(Lang.T("Input"),
            [
                .. Named("input", "input before", "retype", "get", "repeat")
            ]),
            new(Lang.T("Peek"),
            [
                .. Named("peek"),
                Verbose("+, ++, -, --", "peek +|++|-|--", PeekStepText()),
                .. rows.Where(row => row.Command.StartsWith("+ ", StringComparison.Ordinal)),
                Verbose(".", "peek", Lang.T("Show the last peek again, as the file is now")),
                Verbose(".!", "peek unmark", Lang.T("Show the last peek again without the marks of a search")),
                Verbose("^, _", "peek top|bottom", Lang.T("Show the top or end of the file peeked last")),
                .. rows.Where(row => row.Command[0] == '/'),
                .. Named("peek save", "peek back", "peek recall")
            ]),
            new(Lang.T("Print"),
            [
                Verbose("p", "print", Lang.T("Print the line you are at, or lines of $file: p 4-6, p 4,7 (and p*, p_, p/text, pp)")),
                Verbose("p*, p^, p:, p_", "print all|top|middle|bottom", Lang.T("Print all of $file, or the lines that fit at the top, middle or bottom")),
                Verbose("p/text", "print /text", Lang.T("Print every line of $file with the text, with the numbers")),
                Verbose("pp", "print again", Lang.T("Print the lines printed last again, as the file is now"))
            ]),
            new(Lang.T("Cursor and selection"),
            [
                Verbose("+12:9, +12:9-20", "cursor 12:9, select 12:9-20", Lang.T("Put the cursor at column 9 of line 12, or select columns 9 to 20")),
                Verbose("*", "cursor", Lang.T("Show the line with the cursor; with no cursor yet, put it at what peek found, or at $line")),
                Verbose("*12, *12:9, *12^, *12$", "cursor line[:column] [start|end]", Lang.T("Put the cursor at the start of line 12, at column 9, or at the start or the end of the line (*.: $line)")),
                Verbose("*^^, *:, *_", "cursor top|middle|bottom", Lang.T("The cursor to the start of the first, the middle or the last line of the file")),
                Verbose("*^, *$", "cursor start|end", Lang.T("The cursor to the start or the end of the line")),
                Verbose("*+3, *-2w, *+1W, *+l", "cursor +n|-n", Lang.T("The cursor n characters on or back (w: words, W: words between blanks, l: lines)")),
                Verbose("*u, *d, *l, *r", "cursor up|down|left|right", Lang.T("The cursor a line up or down, or a column left or right (*3d: three lines)")),
                Verbose("*w, *b, *e", "cursor word|back|wordend", Lang.T("The cursor to the start of the next word, back to the start of the word, or to the end of the word (*W, *B, *E: -p)")),
                Verbose("*/text, *?text, */, *?", "cursor /text|?text|/|?", Lang.T("The cursor to the next place with the text, or the one before (*/, *?: the text searched for last)")),
                Verbose("*12/text", "cursor line/text", Lang.T("The cursor to the text, searched for from the start of line 12 (*./text: $line)")),
                Verbose("*! text, *20! text", "cursor put|repeat", Lang.T("Put a text at the cursor, or the text 20 times (*20! -); the cursor goes after it")),
                Verbose("*p, *\\", "cursor paste|break", Lang.T("Put $clip at the cursor, or break the line at the cursor")),
                Verbose("~, ~x, ~y, ~p", "selection [cut|copy|paste]", Lang.T("Show, cut or copy the selection, or put $clip in place of the selection")),
                Verbose("~! text", "selection put", Lang.T("Put a text in place of the selection, or at the cursor")),
                Verbose("~c", "selection clear", Lang.T("Select nothing")),
                Verbose("~+3, ~-3, ~<+2w", "select grow|shrink", Lang.T("Grow or shrink the selection at the end (< at the start; w: words, W: words between blanks, l: lines)")),
                Verbose("~w, ~b, ~e", "select to word|back|wordend", Lang.T("The selection to the start of the next word, back to the start of the word, or to the end of the word (~W, ~B, ~E: -p)")),
                Verbose("~$, ~^, ~^^, ~_", "select to end|start|top|bottom", Lang.T("The selection to the end or the start of the line, or of the file")),
                Verbose("~/text, ~/", "select to /text", Lang.T("The selection to the end of the next text, the text included (~/: the text searched for last)"))
            ]),
            new(Lang.T("Files"),
            [
                .. Named("open", "buffer", "write"),
                // (d is ls, and cd with a row, a directory or -: a row of its own tells both)
                Verbose("d", "ls", Lang.T("List the directory (d -a: hidden ones too); d2, d notes and d - are cd 2, cd notes and cd -")),
                .. Named("find", "recent", "history", "hotlist", "delete"),
                Verbose("<, >", "nav back|forward", Lang.T("Go to the file worked on before, or after (<3: three back)"))
            ]),
            new(Lang.T("Replace and undo"), [.. Named("replace", "clip lines ... cut", "undo", "redo")]),
            new(Lang.T("Running commands"),
            [
                Verbose("!!, !n", "again 1|n", Lang.T("Run the last command typed again, or command n")),
                Verbose(MacroKeys, "macro " + MacroKeys, Lang.T("Run the command kept for the key (macro 1 = pb intro keeps one)")),
                .. rows.Where(row => row.Command == "o10p1l20"),
                new("l", Lang.T("In a short program, after p: the number of lines (p1l20)")),
                .. Named("explain", "clear", "exit")
            ])
        ];
        groups[^1] = groups[^1] with { Rows = [.. groups[^1].Rows, .. named.Where(row => !taken.Contains(row.Runs))] };
        return groups;
    }

    // The short forms, one row after another, without the headings (help -t, help with a short form)
    internal static List<HelpRow> ShortFormRows(List<HelpRow> rows) =>
        [.. ShortFormGroups(rows).SelectMany(group => group.Rows)];

    // The keys of the macros, as help lists them: "1 ... 64"
    private static string MacroKeys => "1 ... " + Macros.Count.ToString(CultureInfo.InvariantCulture);

    // The row of the short forms with a short form in it ("h" and "hist" are in "h, hist", "!3" in "!!, !n"), or null
    private static HelpRow? ShortFormRowOf(List<HelpRow> rows, string form)
    {
        // ("p/" and "p/storm": the row of p/text)
        var again = form.StartsWith('!') && AgainNumber(form) is not null ? "!n"
            : form.StartsWith("p/", StringComparison.Ordinal) ? "p/text"
            : Macros.IsKey(form, out _) ? MacroKeys
            // (the forms of the selection by the row that tells them: "~<+1w" by "~+3", "+.:9" by "+12:9")
            : form == "~!" ? "~! text"
            : form.Length > 1 && form[0] == '*' && form[^1] == '!' && form[1..^1].All(char.IsAsciiDigit) ? (form == "*!" ? "*! text" : "*20! text")
            : form.Length > 1 && form[0] == '~' && form[1] is '+' or '-' or '<' or '>' ? "~+3"
            : form.StartsWith('+') && form.Contains(':') ? "+12:9"
            : form;
        foreach (var row in ShortFormRows(rows))
        {
            if (row.Command.Split(", ").Contains(again, StringComparer.Ordinal)) return row;
        }

        return null;
    }

    // The other rows of the short forms that start with a sign: "/text" for "/", "+ n" for "+". For a letter, the forms
    // of it with a sign after it, and the letter twice: "p*", "p/text" and "pp" for p (none for "pb", and "a%+6" is not a
    // form of a: % is the file)
    private static IEnumerable<HelpRow> SignRowsOf(List<HelpRow> rows, string sign, HelpRow shown) =>
        sign.Length == 0
            ? []
            : ShortFormRows(rows).Where(row => row != shown && row.Command.Split(", ").Any(form =>
                // (* and ~: all the forms of the cursor and the selection, "*12", "~+3", "~/text" too)
                form.Length > sign.Length && form.StartsWith(sign, StringComparison.Ordinal) && (sign is "*" or "~" || (char.IsLetter(sign[0])
                    ? sign.Length == 1 && (form[1] is not '%' && !char.IsLetterOrDigit(form[1]) || form == sign + sign)
                    : form[sign.Length] == ' ' || char.IsLetter(form[sign.Length])))));

    // The rows of help of the verbose command a short form runs ("retype" for c): those that name the short form
    // ("peek, ." for .), or else those with the rest of the command in them ("peek [file|n] top|middle|bottom|n%" for ^,
    // "clip lines ... cut" for x), or else all the rows of the command. None for a short form that runs no command of
    // its own (@, a%+6)
    private static List<HelpRow> VerboseRowsOf(List<HelpRow> rows, HelpRow form)
    {
        if (form.Runs.Length == 0) return [];
        var words = form.Runs.Split(' ');
        var command = rows.Where(row => row.Command.Split(' ')[0].TrimEnd('!', ',', ':').Equals(words[0], StringComparison.Ordinal)).ToList();
        var naming = command.Where(row => row.Command.Split(", ").Intersect(form.Command.Split(", "), StringComparer.Ordinal).Any()).ToList();
        if (naming.Count > 0) return naming;
        // (a word of choices: the whole word, "+|++|-|--", or when no row has it, any of the choices, "top|bottom")
        var rest = words.Skip(1).Where(word => word != "...").ToList();
        // (a word in brackets, "[cut|copy|paste]", as the word in it)
        bool Has(string text, string word) => Holds(text, word.Trim('[', ']'));
        bool Holds(string text, string word) =>
            command.Any(row => row.Command.Contains(word, StringComparison.Ordinal))
                ? text.Contains(word, StringComparison.Ordinal)
                : word.Split('|').Any(choice => text.Contains(choice, StringComparison.Ordinal));
        var narrowed = command.Where(row => rest.All(word => Has(row.Command, word))).ToList();
        return rest.Count > 0 && narrowed.Count > 0 ? narrowed : command;
    }

    // A short form, the verbose command it runs and what that does: "+, ++, -, --  peek +|++|-|--: Show ..."
    private static HelpRow Verbose(string forms, string command, string text) => new(forms, text, command);

    // The short names and the letters of short programs, a row for each verbose command they run ("h, hist  history:"),
    // with the first row of help of that command, in the order of the short forms (a letter before its capital)
    private static IEnumerable<HelpRow> ShortNameRows(List<HelpRow> rows) =>
        ShortFormsOf
            .Concat(CommandLanguage.LetterNames.Where(char.IsLetter).Select(letter => (Short: letter.ToString(), Command: LetterRuns(letter))))
            .GroupBy(form => form.Command)
            .Select(group => (Forms: group.Select(form => form.Short).Distinct().OrderBy(form => form.Length).ThenBy(form => form, StringComparer.Ordinal).ToList(),
                Command: group.Key))
            .OrderBy(group => group.Forms[0].ToLowerInvariant(), StringComparer.Ordinal).ThenBy(group => group.Forms[0], StringComparer.Ordinal)
            .Select(group => Verbose(string.Join(", ", group.Forms), group.Command, WithoutForms(
                rows.First(row => row.Command == group.Command || row.Command.StartsWith(group.Command + " ", StringComparison.Ordinal)).Does,
                group.Forms)));

    // The text of a row of a command without the short forms it names, as the row of the short forms shows them before
    // it: "Keep the window ... (ps)" for ps, "Leave Beeline (also quit, q)" for q, quit, "Show a window kept again (pb;
    // peek saved ...)" for b, pb. A part in brackets (or a part of it before a ";") is left out when it has only the
    // forms, and at most one word of letters (also, auch, aussi: the texts are translated); any other part stays,
    // "(exp o10p1l20)" too
    private static string WithoutForms(string text, IReadOnlyCollection<string> forms) =>
        Regex.Replace(text, @" ?\(([^()]*)\)", found =>
        {
            var kept = found.Groups[1].Value.Split(';').Select(part => part.Trim()).Where(part =>
            {
                var words = part.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
                var others = words.Where(word => !forms.Contains(word)).ToList();
                return !(words.Length > others.Count && (others.Count == 0 || (others.Count == 1 && others[0].All(char.IsLetter))));
            }).ToList();
            return kept.Count == 0 ? string.Empty
                : kept.Count == found.Groups[1].Value.Split(';').Length ? found.Value
                : (found.Value.StartsWith(' ') ? " (" : "(") + string.Join("; ", kept) + ")";
        });

    // The verbose command a letter of a short program runs, as help names it: without the % of $file ("replace" for s),
    // and x as the command that cuts lines
    private static string LetterRuns(char letter) =>
        CommandLanguage.LetterCommand(letter)!.Replace(" %", string.Empty, StringComparison.Ordinal) is var command && command == "clip lines"
            ? "clip lines ... cut"
            : command;

    // The keys of the line typed and of the window, with their heading (help all, and help keys)
    private void LineAndWindowKeysPart()
    {
        HeadingLine(Lang.T("Keys of the line and the window (help keys):"));
        CommandRows(LineKeyRows(), "  ");
    }

    /// <summary>
    /// The keys of the line typed (also with setting "editmode" plain) and of the window: completion, the commands
    /// typed before, moving and deleting on the line, the pages of a long list, scrolling back and full screen. The keys
    /// are the same in all languages
    /// </summary>
    internal static List<HelpRow> LineKeyRows() =>
    [
        new("Tab, Shift+Tab", Lang.T("Complete the word typed: again the next match, Shift+Tab the one before")),
        new("Up, Down", Lang.T("Bring back the commands typed before that start with what is typed")),
        new("Left, Right, Home, End", Lang.T("Move on the line (Ctrl+A, Ctrl+E: the start, the end)")),
        new("Ctrl+Left, Ctrl+Right", Lang.T("A word to the left or right (also Alt+B, Alt+F; on macOS Option+Left, Option+Right)")),
        new("Backspace, Delete", Lang.T("Delete the char before the cursor, or at the cursor")),
        new("Ctrl+U, Ctrl+W", Lang.T("Delete the line before the cursor, or the word before the cursor")),
        new("Esc", Lang.T("Empty the line; with set editmode vim: go to Normal mode")),
        new("Ctrl+C", Lang.T("Drop the line typed")),
        new("Ctrl+D", Lang.T("On an empty line: leave Beeline, as exit")),
        new("Ctrl+V, Shift+Insert", Lang.T("Paste (Cmd+V on macOS)")),
        new("Space, q", Lang.T("In a long list: the next page (Enter too), or stop (Esc, Ctrl+C too)")),
        new("Shift+PageUp, Shift+PageDown", Lang.T("Scroll back to what was shown before (the mouse wheel too)")),
        new("Alt+Enter, F11", Lang.T("Full screen and back (Ctrl+Cmd+F on macOS)"))
    ];

    // The keys of Vim that edit the line typed, with their heading (help all, help keys and help vim)
    private void VimKeysPart()
    {
        HeadingLine(Lang.T("Editing the line with the keys of Vim (help vim; set editmode vim: on):"));
        CommandRows(VimKeyRows(), "  ");
    }

    /// <summary>
    /// The keys of Vim that edit the line typed (setting "editmode" vim): Normal, Insert and Visual mode, the motions,
    /// the changes, and the keys that move between the lines of input and get. The keys are the same in all languages
    /// </summary>
    internal static List<HelpRow> VimKeyRows() =>
    [
        new("Esc", Lang.T("Normal mode (again: empties the line; in input, get: asks to leave)")),
        new("i, a, I, A", Lang.T("Insert mode: before or after the cursor, at the start, at the end")),
        new("h, l, 0, ^, $", Lang.T("Left, right, the start, the first word, the end")),
        new("w, b, e (W, B, E)", Lang.T("The next word, the word before, the end of the word (W ...: between blanks)")),
        new("f, F, t, T + char; ;, ,", Lang.T("To a char, right or left (t, T: next to the char); ; again, , back")),
        new("x, X, r, ~", Lang.T("Delete the char (X: the one before), replace the char, switch the case")),
        new("d, c, y + motion", Lang.T("Delete, change (and Insert mode) or yank: dw, c$, yb, dt,")),
        new("dd, cc, yy, D, C, s, S", Lang.T("The whole line; D, C to the end; s, S and Insert mode")),
        new("iw, aw, i\", a\", i(, a(", Lang.T("After d, c, y or in Visual mode: the word, in quotes, in brackets")),
        new("p, P", Lang.T("Put what was taken or copied last ($clip), after or before")),
        new("u, Ctrl+R", Lang.T("Undo, redo")),
        new("v, V, o", Lang.T("Visual mode: select (viw), the whole line; o: the other end")),
        new("k, j", Lang.T("The commands typed before; in input and get: the lines")),
        new("o, O", Lang.T("In input and get: a blank line below or above")),
        new("3w, 2dw", Lang.T("A number first: that many times")),
        new("Ctrl+V", Lang.T("Paste (in Normal mode as text, after the cursor)"))
    ];

    /// <summary>
    /// The names Beeline sets, as help lists them: each of ShellRegisters.Reserved, and what it holds (looked up when
    /// shown: the language can change)
    /// </summary>
    internal static List<HelpRow> NameRows() =>
    [
        new("$pwd", Lang.T("The directory you are in")),
        new("$prev", Lang.T("The directory you were in before (cd - goes there)")),
        new("$file", Lang.T("The file worked on last (opened, peeked, changed)")),
        new("$grab", Lang.T("The files grabbed, in the order of grabbing ($grab[2]: the second)")),
        new("$split", Lang.T("The two files the last split showed ($split[2]: the lower one)")),
        new("$nav", Lang.T("The files worked on, the newest first ($nav[2]: the second newest)")),
        new("$line", Lang.T("The line of $file worked on last; $file and $line together are @")),
        new("$cursor", Lang.T("The line and column of the cursor, as 12:9 (set by cursor)")),
        new("$selection", Lang.T("The line and columns of the selection, as 12:9-20 (set by select)")),
        new("$selected", Lang.T("The text selected")),
        new("$tag", Lang.T("The tag you work with (set by tag draft)")),
        new("$date", Lang.T("Today, as 2026-11-15")),
        new("$time", Lang.T("The time now, as 14:05")),
        new("$now", Lang.T("The date and the time now, as 2026-11-15 14:05:33")),
        new("$clip", Lang.T("The text clip copied last")),
        new("$peek", Lang.T("The lines peek showed last")),
        new("$out", Lang.T("The lines the last command wrote (get $out brings the lines to the prompt)")),
        new("$calc", Lang.T("The result of the last calc")),
        new("$cmd", Lang.T("The file of again edit, with the commands to fix and run")),
        new("$buffer", Lang.T("The buffer, in the place of a file; $buffer[3] is line 3 of the buffer")),
        // (not a $name: a word alone in the place of a file)
        new("%", Lang.T("$file, in the place of a file: peek %, copy % backup"))
    ];

    // "help -t text": the rows of help with the text in the command or in what it does (letter case alike, "*" and
    // "?" as in the other searches), as help shows them, the short forms too
    private void HelpSearch(List<HelpRow> rows, string before, string text)
    {
        if (text.Length == 0 || before.Trim().Length > 0)
        {
            Error(Lang.T("Give a text after -t: help -t start"));
            return;
        }

        var pattern = FileSearch.WildcardText(text);
        var found = rows.Where(row => FileSearch.Matches(pattern, row.Command) || FileSearch.Matches(pattern, row.Text))
            .ToList();
        if (found.Count == 0)
        {
            Line(Lang.F("Nothing in help has {0}", text));
            return;
        }

        CommandRows(found, "  ");
    }

    /// <summary>
    /// The short forms of the commands, and the commands they stand for (English: the same in all languages, as the
    /// commands are). "help hist" tells history, and help lists them first; each is in the second list of the table of
    /// the shell in Commands.cs
    /// </summary>
    internal static IReadOnlyList<(string Short, string Command)> ShortFormsOf => CommandLanguage.ShortForms;

    // The columns of the window, less the last (Beeline does not write there); "unknown" when it is not a terminal or
    // does not tell its size
    private int WindowColumns(int unknown) =>
        Terminal && WindowSize?.Invoke() is { Width: > 20 } size ? size.Width - 1 : unknown;

    // The columns taken when the window does not tell its size: a window of 80
    private const int DefaultColumns = 79;

    // "open notes.md", "open 3", "open notes.md +12": the file is $file (at the line given, else the line of the row,
    // else $line when it is $file already), and its lines are shown there, as peek shows them. A directory: gone to.
    // "open" alone, "open +12": $file
    private void Open(string argument)
    {
        // (a name in quotes as it is: "a  b.md" keeps its blanks)
        var words = Words(argument);
        // ("open +2" of a file named "+2": that file, as in the other commands)
        if (words is [var only] && IsLine(only) && File.Exists(PathOf(only)))
        {
            if (Resolve(only, false) is { } file) OpenFile(file, null);
            return;
        }

        var line = words.Select(word => IsLine(word, out var n) ? Math.Max(1, n) : (int?)null).LastOrDefault(n => n is not null);
        var name = string.Join(' ', words.Where(word => !IsLine(word)));
        // (an empty name, "open """ or a register without text, is not $file)
        var fileLeftOut = words.Count == 0 ? string.IsNullOrWhiteSpace(_typedArgument)
            : words.All(IsLine) && Words(_typedArgument ?? argument) is var typed &&
              (words.Count == 1 ? typed.Count == 1 : typed.All(IsLine));
        if (fileLeftOut && _file is not null)
        {
            OpenFile(new Item(_file, false), line);
            return;
        }

        if (name.Length == 0)
        {
            Error(Lang.T("Open what? open notes.md, or open 3 (a row of the last list)"));
            return;
        }

        // "open notes.md 12": a line without the +, not a file named "notes.md 12" (when there is no such file or
        // directory). Said here, not as a file that new makes
        string[] named = [.. words.Where(word => !IsLine(word))];
        if (named.Length > 1 && named[^1].All(char.IsAsciiDigit) && !FileOperations.IsFileThere(PathOf(name))
            && !System.IO.Directory.Exists(PathOf(name)))
        {
            var file = string.Join(' ', named[..^1]);
            Error(Lang.F("{0} is not there: to open line {1}, type open {2} +{1}", name, named[^1], PathTyped(file)));
            return;
        }

        if (Resolve(name, false) is { } item) OpenFile(item, line);
    }

    // The files Beeline was started with: the first opened, as "open" opens it, at the line given, in its directory, and all
    // of them the last list ("open 2"). A directory given is gone to. One that is not there is told, as open tells it
    private bool OpenStarted(StartFiles.Start started)
    {
        var first = started.Files[0];
        // English: the log (the command by name only)
        EventLog.Add(DialogText.LogShell + ": open (started with a file)");
        // (in a folder that is not there: new would not make it there, so the whole path is told)
        if (Path.GetDirectoryName(first) is { } parent && !System.IO.Directory.Exists(parent))
        {
            Error(Lang.F("Not found: {0}", first));
            return true;
        }

        if (Path.GetDirectoryName(first) is { } folder && System.IO.Directory.Exists(folder) && !System.IO.Directory.Exists(first))
        {
            Directory = folder;
        }

        OpenFile(new Item(first, System.IO.Directory.Exists(first)), started.Line);
        if (started.Files.Count > 1) LastList = [.. started.Files.Select(file => new Item(file, System.IO.Directory.Exists(file)))];
        return true;
    }

    // A file made $file and peeked at a line (a line given, the line of the row, or $line of that file); a directory:
    // gone to
    private void OpenFile(Item item, int? line)
    {
        if (item.IsDirectory)
        {
            ChangeDirectory(item.Path);
            return;
        }

        // ($cmd is changed with the commands of the shell, and is not $file)
        if (IsCommandsFile(item.Path))
        {
            Error(Lang.T("$cmd is changed with the commands: replace $cmd old new, word $cmd 1 3 replace new"));
            return;
        }

        var path = Path.GetFullPath(item.Path);
        // (a row of recent: a file then, a directory now)
        if (System.IO.Directory.Exists(path))
        {
            Error(Lang.F("Not a file: {0}", path));
            return;
        }

        if (!FileOperations.IsFileThere(path))
        {
            Error(Lang.F("{0} is not there: new {0} makes it", Path.GetFileName(path)));
            return;
        }

        _lookStarts = true;
        // (a peek of recent: its window, and $line its first line)
        if (line is null && item.Window is { } window)
        {
            PeekRecent(window with { Path = path });
            if (_lastPeek is { } shown && LineCount(path).Count is { } lines) _line = Math.Min(shown.First, lines);
            return;
        }

        var sameFile = _file is not null && FileOperations.NameComparer.Equals(_file, path);
        // (a line given is the line worked on, also in $file, where a peek alone keeps $line; past the end of the
        // file it is the last line)
        // (a file that cannot be read now has no line to take: peek tells why)
        var given = line ?? item.At?.Line;
        // ($line past the end, of a file made shorter elsewhere: the last line too)
        if (given is null && sameFile && _line > (LineCount(path).Count ?? int.MaxValue)) given = _line;
        if (given is { } asked) given = LineCount(path).Count is { } count ? Math.Clamp(asked, Math.Min(1, count), count) : null;
        var at = given ?? (sameFile ? _line : null);
        var words = new List<string> { path };
        if (at is { } from) words.Add("+" + Math.Max(1, from).ToString(CultureInfo.InvariantCulture));
        PeekWindow(words, null, 1, false, false, fill: true);
        if (given is not null && _file is not null && FileOperations.NameComparer.Equals(_file, path)) _line = given;
    }

    // The time of a row of "history -d"
    private const string HistoryTime = "yyyy-MM-dd HH:mm";

}
