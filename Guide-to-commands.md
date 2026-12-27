# Commands at a glance
All of help in Beeline (`help all`) as tables, in the same order and groups: the short forms first, then all the commands, the keys of the line you type and of the window, the keys of Vim, and the names set by Beeline. In Beeline, `help` shows how to find commands, search help text and list groups, `help commands 2` one group, `help peek` the rows of one command, `help p` the rows of a short form and of the verbose command, and `help -t text` the rows that contain a text. The [guide to the line editor](Guide-to-shell.md) tells more about each command.

## Short forms
The short way to type a command, and the verbose command that runs. A line typed with a short form runs as the verbose command.

### Places
| Short form | What it does |
|---|---|
| `@` | File and line you are at: $file at $line (word @ 3 delete) |
| `%` | $file, in the place of a file: peek %, copy % backup |
| `+12, 16-24` | Line 12, or lines 16 to 24, in any command: open notes.md +12 |
| `a%+6` | Line commands also work without blanks: a%+6 is input % +6 |

### Lines of $file
| Short form | What it does |
|---|---|
| `+12` | Show $file from line 12 (+4-6: those lines) |
| `+12 text` | Put the text in $file as line 12 (as insert) |
| `+_ text` | Put the text in $file after the last line (+^ text: before the first) |
| `+12! text` | Put the text in place of line 12 (+4-6!, +4,7! too; as change) |
| `+12= old new` | Replace a text in line 12 (+4-6=, +4,7= too; as lines) |
| `+12/text` | Show the words of line 12, those with the text in color |
| `+12> text` | Put the text at the end of line 12, also a blank line (+12<: at the start; +4-6>, +4,7,9> too) |
| `+12#` | Number the words of line 12 (as words) |
| `+.` | $line in the place of the number: +. text, +.! text, +.#, +.:9 |

### Input
| Short form | Runs | What it does |
|---|---|---|
| `a` | `input` | Type lines into a file after $line; a line with . ends |
| `i` | `input before` | Type lines into a file before $line; a line with . ends |
| `c` | `retype` | Type lines in place of the lines (alone: $line) |
| `g` | `get` | Edit the lines at the prompt, one by one (alone: $line) |
| `&` | `repeat` | The last insert, change, retype, word, lines or cursor put again, with a new text |

### Peek
| Short form | Runs | What it does |
|---|---|---|
| `v` | `peek` | Show the lines of a file (as many as fit, 40, 100-120, or +100 30) |
| `+, ++, -, --` | `peek +\|++\|-\|--` | Show 1 line further down (++: 5), or up (-, --) |
| `+ n, - n, ++ n, -- n` |  | Move the window n steps (+ 20) |
| `.` | `peek` | Show the last peek again, as the file is now |
| `.!` | `peek unmark` | Show the last peek again without the marks of a search |
| `^, _` | `peek top\|bottom` | Show the top or end of the file peeked last |
| `/, ?` |  | Next match (/), or the one before (?) |
| `/text` |  | Search the file peeked last (peek / text) |
| `ps` | `peek save` | Keep the window of the last peek, to come back to |
| `b, pb` | `peek back` | Show a window kept again (peek saved lists the windows kept) |
| `pr` | `peek recall` | Back to the window the file was opened with (again: back) |

### Print
| Short form | Runs | What it does |
|---|---|---|
| `p` | `print` | Print the line you are at, or lines of $file: p 4-6, p 4,7 (and p\*, p\_, p/text, pp) |
| `p*, p^, p:, p_` | `print all\|top\|middle\|bottom` | Print all of $file, or the lines that fit at the top, middle or bottom |
| `p/text` | `print /text` | Print every line of $file with the text, with the numbers |
| `pp` | `print again` | Print the lines printed last again, as the file is now |

### Cursor and selection
| Short form | Runs | What it does |
|---|---|---|
| `+12:9, +12:9-20` | `cursor 12:9, select 12:9-20` | Put the cursor at column 9 of line 12, or select columns 9 to 20 |
| `*` | `cursor` | Show the line with the cursor; with no cursor yet, put it at what peek found, or at $line |
| `*12, *12:9, *12^, *12$` | `cursor line[:column] [start\|end]` | Put the cursor at the start of line 12, at column 9, or at the start or the end of the line (\*.: $line) |
| `*^^, *:, *_` | `cursor top\|middle\|bottom` | The cursor to the start of the first, the middle or the last line of the file |
| `*^, *$` | `cursor start\|end` | The cursor to the start or the end of the line |
| `*+3, *-2w, *+1W, *+l` | `cursor +n\|-n` | The cursor n characters on or back (w: words, W: words between blanks, l: lines) |
| `*u, *d, *l, *r` | `cursor up\|down\|left\|right` | The cursor a line up or down, or a column left or right (\*3d: three lines) |
| `*w, *b, *e` | `cursor word\|back\|wordend` | The cursor to the start of the next word, back to the start of the word, or to the end of the word (\*W, \*B, \*E: -p) |
| `*/text, *?text, */, *?` | `cursor /text\|?text\|/\|?` | The cursor to the next place with the text, or the one before (\*/, \*?: the text searched for last) |
| `*12/text` | `cursor line/text` | The cursor to the text, searched for from the start of line 12 (\*./text: $line) |
| `*! text, *20! text` | `cursor put\|repeat` | Put a text at the cursor, or the text 20 times (\*20! -); the cursor goes after it |
| `*p, *\` | `cursor paste\|break` | Put $clip at the cursor, or break the line at the cursor |
| `~, ~x, ~y, ~p` | `selection [cut\|copy\|paste]` | Show, cut or copy the selection, or put $clip in place of the selection |
| `~! text` | `selection put` | Put a text in place of the selection, or at the cursor |
| `~c` | `selection clear` | Select nothing |
| `~+3, ~-3, ~<+2w` | `select grow\|shrink` | Grow or shrink the selection at the end (< at the start; w: words, W: words between blanks, l: lines) |
| `~w, ~b, ~e` | `select to word\|back\|wordend` | The selection to the start of the next word, back to the start of the word, or to the end of the word (~W, ~B, ~E: -p) |
| `~$, ~^, ~^^, ~_` | `select to end\|start\|top\|bottom` | The selection to the end or the start of the line, or of the file |
| `~/text, ~/` | `select to /text` | The selection to the end of the next text, the text included (~/: the text searched for last) |

### Files
| Short form | Runs | What it does |
|---|---|---|
| `o` | `open` | Make a file $file and show the lines (from +line) |
| `e` | `buffer` | Work on a copy of a file, or a new text: $buffer |
| `w` | `write` | Write the buffer to the file the buffer came from, or to another |
| `d` | `ls` | List the directory (d -a: hidden ones too); d2, d notes and d - are cd 2, cd notes and cd - |
| `f` | `find` | Find files here and below, by name (\*.md) and by text |
| `r, rec` | `recent` | List the latest files (-s sizes, -f folder/name, -n by name) |
| `h, hist` | `history` | List the files changed, options as for recent |
| `hot` | `hotlist` | List the directory hotlist |
| `del` | `delete` | Delete a file or directory, to the trash |
| `<, >` | `nav back\|forward` | Go to the file worked on before, or after (<3: three back) |

### Replace and undo
| Short form | Runs | What it does |
|---|---|---|
| `s` | `replace` | Replace a text everywhere in a file (undo takes the change back) |
| `x` | `clip lines ... cut` | Copy the lines, then take the lines out of the file |
| `u` | `undo` | Undo the last change of a file (insert, change, write ...) |
| `U` | `redo` | Undo the last undo |

### Running commands
| Short form | Runs | What it does |
|---|---|---|
| `!!, !n` | `again 1\|n` | Run the last command typed again, or command n |
| `1 ... 64` | `macro 1 ... 64` | Run the command kept for the key (macro 1 = pb intro keeps one) |
| `o10p1l20` |  | A short program: letters typed together, here open 10 and print 1-20 |
| `l` |  | In a short program, after p: the number of lines (p1l20) |
| `exp` | `explain` | Show the commands a short program runs, without running the commands (exp o10p1l20) |
| `cls` | `clear` | Clear the screen and the rows to scroll back to |
| `q, quit` | `exit` | Leave Beeline |

## Commands
[...] can be left out, a\|b is a or b, and n is a row of the last list (open 3, cd 2).

### Directories
| Command | What it does |
|---|---|
| `pwd` | Show the directory you are in |
| `ls [-a] [-l] [-d] [-s] [dir\|n]` | List a directory (-a: hidden ones too, -l: full paths) |
| `ls -d, ls -s` | Show when each file was last changed, and the size |
| `cd [dir\|file\|n]` | Go to a directory, or the directory of a file (alone: home) |
| `cd -` | Go back to the directory before this one ($prev) |
| `up` | Go to the directory above |
| `home` | Go to your home directory |
| `data` | Go to Beeline's data directory (settings, lists, log) |
| `protect [on\|off]` | Let the commands change Beeline's own files, until Beeline ends (off) |
| `protect` | Tell whether Beeline's own files are protected |

### Looking into files
| Command | What it does |
|---|---|
| `open file\|n [+line]` | Make a file $file and show the lines (from +line) |
| `open [+line]` | Show $file again, at the line you are at (or from +line) |
| `print [lines\|@]` | Print the line you are at, or lines of $file (p 4-6): a plain print, not a peek |
| `print file\|n lines` | Print lines of another file: $file stays the same (p notes.md 4-6) |
| `print [file] top\|middle\|bottom` | Print the lines that fit in the window at the top, middle or bottom |
| `print [file] all` | Print all lines of a file |
| `print [file] /text` | Print every line with the text, with the numbers (print / a/b: a text with /) |
| `print again` | Print the lines printed last again, as the file is now (pp) |
| `peek file\|n [lines]` | Show the lines of a file (as many as fit, 40, 100-120, or +100 30) |
| `peek [file\|n] +\|++\|-\|--` | Show 1 line further down (++: 5), or up (-, --) |
| `peek -w [file\|n] [lines]` | Show blank space: a space as ., a tab as >, a line end as $ |
| `peek -n [file\|n] [lines]` | Show the line numbers for this peek (set peeknumbers false hides the numbers) |
| `peek += n, peek -= n` | Make the last peek n lines taller or shorter (this window only) |
| `Enter` | After a peek: move the window on, enterstep lines (set peekenter false: off) |
| `Shift+Enter` | After a peek: move the window up, enterstep lines |
| `peek = n, peek =` | Make the peek n lines high, or as peeklines; peek save keeps the window |
| `peek [file\|n] top\|middle\|bottom\|n%` | Show the top, middle, end, or from n% down |
| `peek [file\|n] all` | Show the whole file; the window stays the same |
| `peek save [name]` | Keep the window of the last peek, to come back to (ps) |
| `peek save -d [name]` | Delete a window kept |
| `peek saved filter\|-t text` | List windows kept: a text in the name or path, or the lines |
| `peek back [name\|n]` | Show a window kept again (pb; peek saved lists the windows kept) |
| `peek recall` | Back to the window the file was opened with (pr; again: back) |
| `peek unmark` | Last peek again without the marks of a search (.!) |
| `peek +line` | Peek the last file again from a line (peek +120) |
| `peek, .` | Show the last peek again, as the file is now |
| `peek [file\|n] /text` | Show the first line with the text |
| `peek -x [file\|n] /pattern` | Show the first line a regular expression matches |
| `find [-l\|-f\|-b\|-d] [name] [-t text]` | Find files here and below, by name (\*.md) and by text |
| `find -f, find -b` | Show the folder and name, or the name only |
| `find -d` | Show when each file was last changed |
| `find -h [name] [-t text]` | Find files here only, not in the directories below |
| `find [-l\|-f\|-b\|-d]` | Show the last search again, as found |
| `find -r` | Search again for the same, in the same place |
| `find -x [pattern] [-t pattern]` | Find by regular expressions: the name, the text |
| `find\|recent\|hist ... >\|>> $name` | Keep the paths of the rows shown in a register (>>: add to the register) |
| `info [file\|n]` | Describe a file or directory (alone: this one) |
| `split` | Show the last split again, or the file you are at and the file before, one above the other |
| `split file\|n [lines] [file\|n [lines]]` | Show two files one above the other: split notes.md 4-40 plan.md +12 |
| `diff [-w] file\|n file\|n` | Compare two files, as git diff does (-w: blank space not compared) |
| `diff [-w]` | Compare the file of $buffer with the buffer: what write would change |

### Files and directories
| Command | What it does |
|---|---|
| `new name` | Make a new, empty file here (.md if no extension) |
| `mkdir name` | Make a new directory here |
| `rename file\|n name` | Give a file or directory a new name |
| `copy file\|n dir\|n` | Copy a file or directory into a directory |
| `move file\|n dir\|n` | Move a file or directory into a directory |
| `move\|copy 1-5\|2,4,7 dir\|n` | Move or copy rows of the last list (move asks first) |
| `delete file\|n` | Delete a file or directory, to the trash (del) |
| `convert file\|n` | Show the encoding, byte order mark and line endings of a file |
| `convert file\|n utf8` | Convert to UTF-8 (from UTF-16, UTF-32, Windows-1252), asked first |
| `convert file\|n bom on\|off` | Save with a byte order mark, or without one, asked first |
| `convert file\|n lf\|crlf` | Make all line endings LF or CRLF, asked first |

### Buffer
| Command | What it does |
|---|---|
| `buffer [file\|n\|new]` | Work on a copy of a file, or a new text (e): $buffer |
| `write [file]` | Write the buffer to the file the buffer came from, or to another (w) |
| `drop` | Throw the buffer away (asks when the buffer has changes not written) |
| `set startbuffer false` | No empty buffer made when Beeline starts |

### Changing lines
| Command | What it does |
|---|---|
| `[file\|n]` | Left out: $file (a line alone with +: lines +12 upper) |
| `insert [file\|n] top\|bottom\|+line [text]` | Put a line of text in a file |
| `insert @ [text]` | Put a line of text after the line you are at |
| `blank [+line] [n]` | Put in blank lines after $line, to make room (n: that many) |
| `blank [file\|n] top\|bottom\|+line [n]` | Put in blank lines at a place in a file |
| `input [+line\|top\|bottom [text]]` | Type lines into a file after $line; a line with . ends |
| `input file\|n [top\|bottom\|+line [text]]` | Type lines into a file: at the bottom (i: top), or as line +line |
| `input before [file\|n] [top\|bottom\|+line [text]]` | Type lines into a file before $line; a line with . ends |
| `input -e [+line\|file\|n [top\|bottom\|+line]]` | Edit a line at the prompt, then type lines after the line (a -e too) |
| `input -e [file\|n] [+line] /text` | The same, with the cursor on the text in the line |
| `input ..` | While typing lines: end as . does, and peek the lines typed |
| `input .u\|.e\|.d\|.p\|.?` | While typing lines: last word off, edit or delete last line, show the lines typed |
| `input .e n\|.d n\|.u n\|.k\|.j` | While typing lines: edit or delete line n, take the last word off line n, edit line above, go up, down |
| `input: Esc, k, j` | While typing lines: go up and down the lines typed; changes are kept |
| `input: Shift+Enter` | While typing or editing lines: break the line at the cursor |
| `change [file\|n] +line\|from-to [text]` | Replace lines of a file with text, or delete the lines |
| `change [file\|n] 42,50,58 [text]` | A list of lines and ranges (4-6,9): each becomes the text, or all are deleted |
| `retype [file\|n] [+line\|from-to]` | Type lines in place of the lines (alone: $line) |
| `retype ... text` | With a text after the lines: as change |
| `retype: Shift+Enter` | While typing or editing lines: break the line at the cursor |
| `get [file\|n] [+line\|from-to]` | Edit the lines at the prompt, one by one (g; alone: $line) |
| `get [file\|n] [+line] /text` | Edit the line at the prompt, with the cursor on the text |
| `get: Esc, o, O` | While editing lines: o, O put in a blank line below or above |
| `get: Shift+Enter` | While typing or editing lines: break the line at the cursor |
| `get $out [+line\|from-to]` | The lines the last command wrote: y copies, Enter to the prompt |
| `repeat text` | The last insert, change, retype, word, lines or cursor put again, with a new text |
| `shift [file\|n] lines place` | Move lines in a file: under a heading, +line, top or bottom |
| `shift! [file\|n] lines place` | Move lines, and tick or untick any task boxes |
| `shift [-s] [file\|n] lines up\|down [n]` | Move lines up or down: by a line, or by n lines |
| `shift -s file\|n heading place` | Move a section: a heading and the lines under the heading |
| `lines [file\|n] lines > file\|n place [copy\|cut]` | Copy lines to top, bottom, +line or under a heading, also in the same file (cut: move) |
| `lines [file\|n] lines dup [n]` | Copy lines, and put the copy right below (n: that many copies) |
| `lines [file\|n] lines >\|>> $name [copy\|cut]` | Keep lines in a register (>>: add to the register) |
| `lines [file\|n] lines start\|end text` | Put a text at the start or end of lines, with a blank |
| `lines [file\|n] lines end ", text"` | In quotes: the text as typed, no blank added |
| `lines [file] lines unstart\|unend text` | Take a text off the start or the end of lines |
| `lines [file\|n] lines replace old new` | Replace a text in lines, the rest kept |
| `lines [file\|n] lines remove text` | Remove a text from lines, wherever the text is |
| `lines ... replace\|remove -x` | The text is a regular expression, and \\1 in the new text is a group |
| `lines [file\|n] lines remove """"` | In quotes, "" is a quote: this removes every " |
| `lines [file\|n] lines at column text` | Put a text in lines at a column (words shows the columns) |
| `lines [file\|n] lines sort [-a\|-d]` | Sort lines: -a A to Z, capitals first (default), -d Z to A |
| `lines [file\|n] lines upper\|lower\|title` | Make lines UPPERCASE, lowercase or Title Case |
| `lines [file\|n] lines bullets\|numbers\|tasks` | Make lines a Markdown list: - item, 1. item, - [ ] item (numbers 5 counts from 5) |
| `lines [file\|n] lines unlist` | Take the list markers and any task boxes off lines |
| `lines [file\|n] lines squeeze` | Make each run of blank lines one blank line |
| `lines [file\|n] lines join` | Join lines into one, a blank between (one line: with the next) |
| `lines [file\|n] lines break text` | Break lines in two: the text starts the new line |
| `replace [-n] [-i] [-x] [file\|n] old new` | Replace a text everywhere in a file (undo takes the change back) |
| `replace -n` | Show what would change, and ask |
| `replace -i` | Replace in any letter case |
| `replace -x` | The old text is a regular expression, and \\1 in the new text is a group |
| `trim [file\|n]` | Remove blank space at line ends (not Markdown line breaks) |
| `trim! [file\|n]` | Remove blank space at line ends, Markdown line breaks too |
| `format [file\|n]` | Format an HTML, CSS or XML file: the indents and line breaks, after a question |
| `undo [n]` | Undo the last change of a file (insert, change, write ...) |
| `redo [n]` | Undo the last undo |
| `changes` | List the changes undo goes back through |

### Words and spelling
| Command | What it does |
|---|---|
| `words [-p] [file\|n] [line]` | Show the words of a line: #number:column, for word |
| `words [file\|n] [line] /text` | Show the words, those with a text in color (keep, keep\*; / alone: text of peek) |
| `words -p, word -p` | A word is all between blanks: give -p to both |
| `word [file\|n] [line] n\|n-m action [text]` | Change words by number: replace, before, after, delete |
| `word ... upper\|lower\|title` | Make words UPPERCASE, lowercase or Title Case |
| `word ... move before\|after n` | Move the words in the line, before or after word n |
| `word file\|n line n break` | Break the line in two: word n starts the new line |
| `word @ n action` | @ is the file and line worked on last |
| `spell [file\|n] [lang]` | List the words not in the dictionary (in color in peek): spell da,en sets the languages |
| `spell n [m]` | Fix row n of the list: pick a suggestion, skip, or add the word (m: suggestion m) |
| `spell -a [file\|n]` | Go through the words not in the dictionary, one at a time |
| `spell add word` | Add a word to the word list of the first language in spelllang |
| `spell off` | Show peeks without the colors of spell |

### Cursor and selection
| Command | What it does |
|---|---|
| `cursor [line:column]` | Show the cursor, or put the cursor at a place of $file: cursor 12:9 (+12:9) |
| `cursor line [start\|end]` | Put the cursor at the start or the end of a line of $file: cursor 12, cursor 12 end (\*12, \*12$) |
| `cursor top\|middle\|bottom` | The cursor to the start of the first, the middle or the last line of $file (\*^^, \*:, \*\_) |
| `cursor start\|end, ^, $` | The cursor to the start or the end of the line it is in (\*^, \*$) |
| `cursor +n\|-n` | The cursor n characters on or back, over the lines (+2w: words, +2W: words between blanks, +1l: lines) |
| `cursor += n, -= n` | The cursor n columns on or back in the line: it stops at the start and the end of the line |
| `cursor up\|down\|left\|right [n]` | The cursor n lines up or down, at the same column, or n columns left or right in the line |
| `cursor word\|back\|wordend [-p] [n]` | The cursor to the start of the next word, back to the start of the word, or to the end of the word (-p: words between blanks) |
| `cursor /text\|?text, /, ?` | The cursor to the next place with the text, or the one before (/ and ? alone: the text searched for last; \*/text, \*?text) |
| `cursor line/text` | The cursor to the text, searched for from the start of a line: cursor 12/storm (\*12/text, cursor ./text from $line) |
| `cursor put text` | Put a text at the cursor, and the cursor after it (\*! text; \*! $date puts the date, & repeats) |
| `cursor repeat n text` | Put a text at the cursor n times: cursor repeat 20 - (\*20! -), cursor repeat 4 " " for blanks |
| `cursor paste\|break` | Put $clip at the cursor, or break the line at the cursor (\*p, \*\\) |
| `select line:col-col` | Select a part of a line of $file: select 12:9-20 (+12:9-20), select 12:9 5 |
| `select line:col-line:col, lines` | Select over lines: select 12:9-14:3 to column 3 of line 14, select 12-14 whole lines |
| `select line [#n-m]` | Select a line of $file, or words of a line, numbered as words shows them (select 12 #3-5) |
| `select word [-p]` | Select the word at the cursor (-p: all between blanks, a link or a piece of code as one word) |
| `select /text` | Select the next place with the text, after the selection or after the cursor (/ alone: the text searched for last) |
| `select grow\|shrink [start\|end] n` | Make the selection larger or smaller at the end or the start (2w: words, 1l: lines; ~+3, ~<-2w) |
| `select to end\|start\|top\|bottom` | The selection to the end or the start of the line, or of the file, from the cursor when nothing is selected (~$, ~^, ~^^, ~\_) |
| `select to word\|back\|wordend [-p] [n]` | The selection to the start of the next word, back to the start of the word, or to the end of the word (-p: words between blanks) |
| `select to /text` | The selection to the end of the next place with the text, the text included (/ alone: the text searched for last) |
| `select none` | Select nothing (the same as selection clear, ~c) |
| `selection` | Show the line with the selection marked (~) |
| `selection cut\|copy\|paste` | Cut or copy the selection to $clip, or put $clip in place of the selection (~x, ~y, ~p) |
| `selection put text` | Put a text in place of the selection, or at the cursor (~! text) |
| `selection delete\|upper\|lower\|title` | Take the selection out, or make the selection UPPERCASE, lowercase or Title Case |
| `selection clear` | Select nothing, and leave the text unchanged (~c; also select none) |

### Settings
| Command | What it does |
|---|---|
| `set [name [value]]` | Show the settings, or change one |
| `preset` | List presets: built-in looks and settings you saved |
| `preset name\|n [look]` | Load a preset (look: the font, frame, colors and texture alone) |
| `preset save name` | Save all settings as a preset |
| `preset show name\|n [look]` | Show what loading a preset would change |
| `preset delete name\|n` | Delete a preset you saved (asks first) |
| `preset back` | Undo the last load of a preset (again: redo the load) |
| `reset` | Reset all settings to the defaults (asks first) |
| `reload` | Read the settings file and the registers again, after you edit the files |
| `set tabspaces 4` | Tab stops: a tab typed in input becomes blanks to the next stop (1 to 8) |
| `set commandhistory 50` | Commands kept for the next start (0: none; at most 200) |
| `set infoline @ line * ~ grab split` | The parts of the line above the prompt, in the order given (false: no line) |
| `set prompt short\|full\|mode\|arrow\|none` | The prompt: last folder, whole path, [N]> mode, > alone, or nothing |
| `set pathline true` | The whole path of the directory above the prompt |
| `set separator true` | A line across the window, with the name of the last list |
| `set prompttop true` | The prompt and the lines with it at the top, and what the commands show under them |
| `set texture true` | A texture behind the text (texturecolor, texturestrength ...) |
| `set font 2, set fontsize 22` | Font (1 or 2), and size of the text (8 to 40) |
| `set frame canvas` | A frame drawn in the window (system: the frame of the system) |
| `set colorscheme nord` | Colors of the window: classic, dracula, tokyonight, nord, monokai, ayu |
| `set monochrome green` | Window in one color tone: off, blue, green, orange, purple |
| `set editmode vim` | The keys of Vim on the line: Normal mode with w, b, ciw, dd, v, u ... |
| ` command` | A blank in front: the command is not kept |

### Registers and the clipboard
| Command | What it does |
|---|---|
| `clip [path\|name] file\|dir\|n\|.` | Copy a path, or a name, to the clipboard |
| `clip text [file\|n]` | Copy the text of a file to the clipboard |
| `clip lines [file\|n] lines` | Copy lines of a file (4, 4-6, 4,7, +100 20) |
| `clip words [-p] [file\|n] line n\|n-m` | Copy words of a line, by the numbers words shows |
| `clip lines ... cut` | Copy the lines, then take the lines out of the file |
| `clip words ... cut` | Copy the words, then take the words out of the line |
| `clip $name` | Copy the value of a register to the clipboard |
| `clip $name[n-m]` | Copy lines of a register (clip $notes[2-4]) |
| `clip lines\|text $name ...` | Lines or all of a register, as of a file (clip lines $notes 2-4) |
| `clip ... $clip` | The text copied last, in a command |
| `path [file\|n], name [file\|n]` | Copy the path, or name, of $file (or of a file) |
| `reg [name [text\|.\|#n]]` | Keep a text or a path in a register: $name puts the value in a command |
| `reg name += text` | Add a text to a register, as lines (reg notes += $peek) |
| `reg -d name\|all` | Take away one register, or all |
| `reg -t text` | Find registers with a text in the name or value (\*, ?) |
| `$name[n], $name[n-m]` | Line n of a register, or lines n to m (from 1): echo $notes[2] |
| `echo text` | Write a text, with $names put in (echo $file) |
| `calc expression` | Calculate: + - \* / % ^ ( ), the result kept in $calc |
| `calc expression > $name` | Also keep the result in a register (>>: add to the register) |
| `file [file\|n [line]]` | Set $file to a file or row (file 3), or show $file |
| `line [n\|top\|bottom]` | Set $line, the line of $file for @ (line 3), or show $line and the length of the line |
| `file file\|n > $name` | Keep the full path of a file in a register |

### Lists
| Command | What it does |
|---|---|
| `history [-l] [-s] [-f] [-n]` | List the files changed (hist, h), options as for recent |
| `history [-l\|-s\|-f\|-n] filter text [-t text]` | Show the files changed with a text in the path (or \*.md) |
| `recent [-l] [-s] [-f] [-n]` | List the latest files (-s sizes, -f folder/name, -n by name) |
| `recent -p [-l] [-f] [-n]` | List the latest peeks alone (in recent: after the files) |
| `recent\|hist ... -t text` | Only the files with a text in a line, and the line (-t \*: line 1) |
| `nav` | List the files worked on, the newest first: open 3 opens row 3 |
| `nav back\|forward [n]` | Go to the file worked on before, or after (< and >, <3) |
| `tag name` | List the files with a tag (tag alone: the files of $tag) |
| `tag -l [name]` | The files of a tag with the full paths |
| `tag [name] filter\|-t text` | Files of a tag with a text in the path, or in a line |
| `tag add file\|n\|2,4\|2-5 name` | Give files a tag (@: the file worked on) |
| `tag remove file\|n [name]` | Take a tag off files (no name: all tags) |
| `tag rename name new, tag clear name` | Rename a tag, or take the tag off all files |
| `tags [-f]` | List the tags, or the files with tags (-f) |
| `tags clear` | Take all tags off all files |
| `tags filter\|-t text` | Files with any tag: a text in the path, or in a line |
| `hotlist` | List the directory hotlist (hot) |
| `hotlist filter text` | Show the directories with a text in the path |
| `hotlist add\|remove [dir\|n]` | Add a directory to the hotlist (this one), or take a directory off |
| `grab [+=] file\|rows ...` | Grab files for a quick list while Beeline runs: grab 1,3 (rows of the last list) |
| `grab` | List the files grabbed: open 2 opens one. $grab holds the paths |
| `grab remove file\|rows, grab clear` | Let grabbed files go: grab remove @; grab clear lets all go |

### Commands typed before
| Command | What it does |
|---|---|
| `again [n]` | List the commands typed, or run one again (!n, !!) |
| `again filter text` | Show the commands typed that contain a text |
| `again edit [n\|n-m]` | Put commands in a file to change, then run $cmd |
| `again n\|n-m > $name` | Keep commands typed in a register, for run (>>: add) |
| `run $name\|file` | Run commands from a register or file, one per line |
| `run $name\|file words` | Run the commands with words for $1, $2 ... ($\*: all the words) |
| `run -r n $name\|file` | Run the commands n times in a row (1 to 1000), until a command fails or is answered no |
| `run [-y] $cmd` | Show the commands of again edit and ask: run, edit or cancel (-y: run) |
| `macro` | List macros: commands kept for the keys 1 to 64 |
| `macro filter text` | List the macros with a text in the command (or \*.txt) |
| `macro n = command` | Keep a command for the key n, 1 to 64 (macro 1 = pb intro) |
| `macro n` | Run the command of macro n (3 alone runs macro 3) |
| `macro -d n` | Take the command off the key n |
| `$name words` | A register of one line as the start of a command |

### Beeline
| Command | What it does |
|---|---|
| `log [n]` | Show the last lines of the log (20) |
| `clear` | Clear the screen and the rows to scroll back to (also cls) |
| `status` | Show the values kept: where you are, registers, tags, saved peeks, macros, hotlist, languages, spell files |
| `forget` | Forget commands typed, recent peeks, $clip, $peek, last search, undo ... (asks) |
| `version` | Show the version of Beeline |
| `about [license]` | Show the version and where to read more, or the license |
| `help` | How to find commands, search help text, and list groups |
| `help command` | Tell what a command or a short form does: help peek, help p |
| `help -t text` | Search help text (help -t start) |
| `help short\|commands [n]` | Show the short forms or the commands, or one group by number (help commands 2) |
| `help keys\|vim\|names\|all` | Show the keys (vim: the keys of Vim alone), the names set by Beeline, or all of help |
| `explain program` | Show the commands a short program runs, without running the commands (exp o10p1l20) |
| `exit` | Leave Beeline (also quit, q) |

## Keys of the line and the window
Keys for the line you type, also with the keys of Vim on, and for the window (`help keys` shows these rows and the keys of Vim).

| Keys | What they do |
|---|---|
| `Tab, Shift+Tab` | Complete the word typed: again the next match, Shift+Tab the one before |
| `Up, Down` | Bring back the commands typed before that start with what is typed |
| `Left, Right, Home, End` | Move on the line (Ctrl+A, Ctrl+E: the start, the end) |
| `Ctrl+Left, Ctrl+Right` | A word to the left or right (also Alt+B, Alt+F; on macOS Option+Left, Option+Right) |
| `Backspace, Delete` | Delete the char before the cursor, or at the cursor |
| `Ctrl+U, Ctrl+W` | Delete the line before the cursor, or the word before the cursor |
| `Esc` | Empty the line; with set editmode vim: go to Normal mode |
| `Ctrl+C` | Drop the line typed |
| `Ctrl+D` | On an empty line: leave Beeline, as exit |
| `Ctrl+V, Shift+Insert` | Paste (Cmd+V on macOS) |
| `Space, q` | In a long list: the next page (Enter too), or stop (Esc, Ctrl+C too) |
| `Shift+PageUp, Shift+PageDown` | Scroll back to what was shown before (the mouse wheel too) |
| `Alt+Enter, F11` | Full screen and back (Ctrl+Cmd+F on macOS) |

## Editing the line with the keys of Vim
With `set editmode vim`, these keys edit the line you type, as in Vim (`help vim` shows the same rows).

| Keys | What they do |
|---|---|
| `Esc` | Normal mode (again: empties the line; in input, get: asks to leave) |
| `i, a, I, A` | Insert mode: before or after the cursor, at the start, at the end |
| `h, l, 0, ^, $` | Left, right, the start, the first word, the end |
| `w, b, e (W, B, E)` | The next word, the word before, the end of the word (W ...: between blanks) |
| `f, F, t, T + char; ;, ,` | To a char, right or left (t, T: next to the char); ; again, , back |
| `x, X, r, ~` | Delete the char (X: the one before), replace the char, switch the case |
| `d, c, y + motion` | Delete, change (and Insert mode) or yank: dw, c$, yb, dt, |
| `dd, cc, yy, D, C, s, S` | The whole line; D, C to the end; s, S and Insert mode |
| `iw, aw, i", a", i(, a(` | After d, c, y or in Visual mode: the word, in quotes, in brackets |
| `p, P` | Put what was taken or copied last ($clip), after or before |
| `u, Ctrl+R` | Undo, redo |
| `v, V, o` | Visual mode: select (viw), the whole line; o: the other end |
| `k, j` | The commands typed before; in input and get: the lines |
| `o, O` | In input and get: a blank line below or above |
| `3w, 2dw` | A number first: that many times |
| `Ctrl+V` | Paste (in Normal mode as text, after the cursor) |

## Names set by Beeline
Put a name in any command, and Beeline puts in the value (`reg` lists the names with the values).

| Name | What it holds |
|---|---|
| `$pwd` | The directory you are in |
| `$prev` | The directory you were in before (cd - goes there) |
| `$file` | The file worked on last (opened, peeked, changed) |
| `$grab` | The files grabbed, in the order of grabbing ($grab[2]: the second) |
| `$split` | The two files the last split showed ($split[2]: the lower one) |
| `$nav` | The files worked on, the newest first ($nav[2]: the second newest) |
| `$line` | The line of $file worked on last; $file and $line together are @ |
| `$cursor` | The line and column of the cursor, as 12:9 (set by cursor) |
| `$selection` | The line and columns of the selection, as 12:9-20 (set by select) |
| `$selected` | The text selected |
| `$tag` | The tag you work with (set by tag draft) |
| `$date` | Today, as 2026-11-15 |
| `$time` | The time now, as 14:05 |
| `$now` | The date and the time now, as 2026-11-15 14:05:33 |
| `$clip` | The text clip copied last |
| `$peek` | The lines peek showed last |
| `$out` | The lines the last command wrote (get $out brings the lines to the prompt) |
| `$calc` | The result of the last calc |
| `$cmd` | The file of again edit, with the commands to fix and run |
| `$buffer` | The buffer, in the place of a file; $buffer[3] is line 3 of the buffer |
