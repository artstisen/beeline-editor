# Guide to the line editor
![Beeline: a directory listed, a file peeked into, a search by text and a register](docs/screenshots/shell.png)

Beeline is a line editor in a window: you type a command at the prompt, at the bottom of the window, and Beeline writes the answer as lines of text above it.

Beeline keeps a file and a line you are at (`$file` and `$line`, together `@`), and commands work on lines and words by number. They put lines in (`insert`, and `input` for as many lines as you type), change and move them (`change`, `lines`, `shift`), and change single words (`word`). See [Typing lines in](#typing-lines-in) and [Working on one line](#working-on-one-line).

You can also make your own commands. Keep a command for a key with `macro 2 = peek chapter-3.md +40`, and `2` typed alone at the prompt, then `Enter`, runs it. A script of several commands goes in a register or a file, and `run` runs it. See [Macros](#macros) and [Running commands](#running-commands).

Start `Beeline` (`Beeline.exe` on Windows): the window of Beeline opens, with the prompt at the bottom. Everything is typed at the prompt, and `exit` (or the close button of the window) leaves Beeline. Started with a file (`Beeline notes.md`, or "Open with" in the file manager), Beeline opens it (see [Open files with Beeline](Guide-to-installation.md#open-files-with-beeline)).

A first session: list the files, show one, change a line, and take the change back:

```
~/novel> ls
~/novel> open plot.md
~/novel> +3! Anna finds an old letter in the attic.
~/novel> undo
```

New to Beeline? The [tutorial](Guide-to-shell-tutorial.md) starts with [first steps](Guide-to-shell-tutorial.md#first-steps), which create, change and delete a file one command at a time, and then goes through a day of work with Beeline, task by task: getting around, looking into files, copying and moving, adding lines, a todo list, registers and the clipboard. This guide describes every command.

## Starting Beeline
When Beeline starts, it shows the splash screen, a bee seen from above (as on the icon) and the name Beeline in letters of lines, and then how to go on:

![Beeline started: the splash screen, and a directory listed](docs/screenshots/shell-start.png)

```
 ._\ /_.   ___ ___ ___ _    ___ _  _ ___
 \_|"|_/  | _ ) __| __| |  |_ _| \| | __|
 /_|=|_\  | _ \ _|| _|| |__ | || .` | _|
   \_/    |___/___|___|____|___|_|\_|___|
Line Editor v0.5.4
help             Help overview
set              List settings
set prompt mode  Change a setting
exit             Leave Beeline
```

- The commands are in a column, in the color `help` gives commands, and what they do is beside them
- `set splash false` leaves it out, and Beeline starts with one line: `Beeline v0.5.4: help shows the help overview, exit leaves`
- A window with fewer than 42 columns for the text (43 with the blank column of the setting `gutter`) leaves out the bee and the letters, as broken rows could not be read

## Three ways of working
Beeline has three ways of working with a file: **input and peek**, **insert and print**, and **editing at the cursor**. They mix freely, and many commands come in pairs: `input` and `insert` put lines in, and `peek` and `print` show lines. Inside a line, `*! text` puts a text in at the cursor and `~! text` types over the selection.

**Input and peek.** You look at the file through a window, `peek`, and type lines in with `input` (`a`), one after another, until a line with only `.`. The window moves through the file (`+`, `-`, `/text`), `.` shows it again as the file is now, and with `set autopeek true` it is shown again after each change. It is close to writing on a page, with a view that follows you:

```
~/trip> peek notes.md
-> notes.md
  1  Day one.
<- lines 1-1 of 1
~/trip> a
$file:2> They left before dawn.
$file:3> The road was empty.
$file:4> .
/home/anna/trip/notes.md: lines 2-3 put in
~/trip> .
-> notes.md
  1  Day one.
  2  They left before dawn.
  3  The road was empty.
<- lines 1-3 of 3
```

**Insert and print.** Each change is one command on a line of the file: `insert`, or a short form such as `+12 text`, `+_ text` (after the last line), `+12! text`, `+12> text` and `+12= old new`, and `&` repeats the last with a new text. `print` (`p`) shows the lines, numbered and plain, and `pp` shows them again, while the window of the last peek stays as it was. Every change is a command you can see, repeat, `undo`, or keep in a macro or a script:

```
~/trip> +_ The sea was calm.
/home/anna/trip/notes.md: line 4 put in
~/trip> & The ferry was late.
/home/anna/trip/notes.md: line 5 put in
~/trip> p 4-5
  4  The sea was calm.
  5  The ferry was late.
~/trip> +5= late early
  5  The ferry was early.
/home/anna/trip/notes.md: line 5 changed
~/trip> pp
  4  The sea was calm.
  5  The ferry was early.
```

**Editing at the cursor.** Put the cursor at a place in a line and change the text there, without typing the line again. `+12:9` puts the cursor at column 9 of line 12, `*/storm` at the next _storm_, and `peek notes.md /storm` at what the peek found (when there is no cursor yet, or the cursor is in that file). `*w`, `*e`, `*b`, `*d` and `*u` move it by words and lines. `*! text` puts a text in at the cursor, and the cursor goes after it, as when typing, so the next `*!` or `&` goes on from there; `*20! -` puts a text in 20 times, `*p` puts in `$clip`, and `*\` breaks the line. From the cursor, `~e`, `~w` and `~/text` select a part, and `~x` cuts it, `~y` copies it and `~! text` types over it. `print` and `peek` mark the cursor and the selection with a line of `^`, and `undo` puts them back where they were:

```
~/trip> +3:5
  3  The road was empty.
         ^
~/trip> *! "long "
  3  The long road was empty.
              ^
/home/anna/trip/notes.md: line 3 changed
~/trip> *e
  3  The long road was empty.
                  ^
~/trip> *! ", dusty,"
  3  The long road, dusty, was empty.
                          ^
/home/anna/trip/notes.md: line 3 changed
```

![The cursor put at a word with */lighthouse, a text put in before it with *!, the cursor taken to the end of the word with *e, a text put in after it, and the change undone, with the cursor shown back where it was and the info line above the prompt >](docs/screenshots/shell-cursor.png)

| | Input and peek | Insert and print | Editing at the cursor |
|---|---|---|---|
| Writing | `input` (`a`): lines typed one after another, until `.` | `insert`, `+12 text`, `+_ text`: one command for each line | `*! text` puts a text in at the cursor, `*20! -` puts a text in 20 times, `*p` puts in `$clip`, `*\` breaks the line |
| Changing | `get` (`g`) brings a line to the prompt to edit; while you type, `.k` (or `k` with the keys of Vim) goes back up to a line | `+12! text`, `+12> text`, `+12= old new`; `&` repeats with a new text | `+12:9` puts the cursor in a line, `*w`, `*d` or `*/text` move it; `~e` or `select` (`+12:9-20`) selects a part, and `~x`, `~p` or `~! text` change it; `&` repeats a put |
| Looking | `peek`: a window that moves (`+`, `-`, `/text`, `.`), and with `autopeek` comes back after a change | `print` (`p 12-24`): the numbered lines, plain; `pp` again. `.` shows the last peek again and `pp` the last print: neither changes the other | `*` shows the line with the cursor, `~` the selection; `print` and `peek` mark them with a line of `^` |
| Good for | Drafts and longer passages of text | Exact changes, todo lists, notes added during the day, scripts and macros, and learning line editing | Words and phrases inside long lines, links and code, and changes you find by searching |

- Mix them as you like: draft a passage with `input`, then fix a word with `+12= old new` and check it with `pp`; or find a line with `peek /text`, then change it with `+.! text`
- Editing at the cursor works with the other two: a peek shows the cursor, and places it when there is no cursor yet or the cursor is in that file: `peek notes.md /boat` then `select word` selects _boat_, and `~! ship` types over it; `print` and `pp` show the lines with the cursor marked
- [Typing lines in](#typing-lines-in) and [Peeking into a file](#peeking-into-a-file) tell the rest of input and peek, [Working on one line](#working-on-one-line) and [Changing text with short forms](#changing-text-with-short-forms) the rest of insert and print, and [Cursor and selection](#cursor-and-selection) the rest of editing at the cursor

## Window
The window has two parts. What the commands show scrolls in the upper part, and the line you type stays at the bottom:

```
~/novel> peek plot.md 3-4                                upper part
-^ plot.md
  3  Anna finds a letter in the attic.
  4  The storm comes that night.
<- lines 3-4 of 4
~/novel>                                                 line you type
```

Beeline starts with these two parts alone. More can go with the line you type, one setting at a time, as [Configuring Beeline](Guide-to-configuring.md) shows (here at the bottom, as Beeline starts):

```
─────────────────────────────────── list: plot.md ──     line across
 INSERT  @ plot.md:3 | line 3 | * -- | ~ -- | grab -- …  info line
~/novel>                                                 line you type
```

- The line across the window (`set separator true`) sets the two parts apart, and tells what the last list is: where a row number (`open 3`) is taken from
- The info line (`set infoline true`) tells where you are: the file and the line, the cursor, the selection, how many files are grabbed and the lines of a split. With the keys of Vim (`set editmode vim`) the info line starts with the mode of the line you type: `INSERT`, `NORMAL`, `VISUAL` or `V-LINE` (see [Prompt and lists](#prompt-and-lists) and [Editing the line with Vim keys](#editing-the-line-with-vim-keys))
- `set prompttop true` puts the line you type and the lines with it at the top of the window, and what the commands show under them (see [Prompt and lists](#prompt-and-lists)). In this guide the upper part is the part where the commands show, also when it is under the prompt
- The mouse wheel, or `Shift+PageUp` and `Shift+PageDown`, scrolls back to what was shown before. The line you type and the lines with it stay in place, and the next key you type brings the view back
- Text in the window is not selected with the mouse: `clip` copies paths, lines, words and whole files to the clipboard, `clip $peek` the lines of the last peek, and `get $out` brings what the last command wrote to the prompt, to copy a part. `Ctrl+V` (`Cmd+V` on macOS, or `Shift+Insert`) pastes
- `Alt+Enter` or `F11` (`Ctrl+Cmd+F` on macOS) switches to full screen and back
- `set fontsize 22` and `set font 2` change the text at once, and `set columns 120` and `set rows 40` the size of the window
- `set colorscheme nord` changes all the colors at once (`classic`, `dracula`, `tokyonight`, `nord`, `monokai`, `ayu`). The colors named in this guide are those of `classic`
- `set monochrome green` shows the window in one color tone (`blue`, `green`, `orange`, `purple`, or `off`), on top of any color scheme: each color keeps its brightness and takes the tone
- `preset lush` changes the whole look: the font, the frame, the colors and the texture. `preset classic` is the look Beeline starts with (see [Presets](#presets))
- `set texture true` puts a texture behind the text, and `set frame canvas` draws the frame of the window in the cells, with the title and the directory at the top of the frame (`set frametitle false` leaves them out)
- After a change of the font, the font size or the frame, the window is made to fit whole rows and columns, so no strip is left at the right and the bottom. A maximized window, full screen, or a window the system has placed in a part of the screen keeps the size
- All the settings of the window are in [Window](Guide-to-settings-file.md#window) in the guide to the settings file

## Start directory
Beeline starts in the directory it was started in (started with a double-click, usually the folder of the program; a shortcut can set another), unless the setting `startdir` names another:

- `set startdir ~/projects` (or a full path): Beeline starts there. `~` is your home directory
- `set startdir last`: Beeline starts where you left it last time (kept as `lastdir`)
- `set startdir .`: the directory you are in now, kept as a full path

If the start directory is not there (moved, or on a drive that was taken out), Beeline says so and starts in the directory it was started in.

Started with a file (`Beeline notes.md`, or "Open with"), Beeline starts in the folder of that file, whatever `startdir` says.

## Prompt and lists
![A chapter peeked, the window saved as opening, a task put in and cd research: the info line above each prompt shows @, pb and & as they change, with the path line below it, the prompt shows only the mode of the line typed (set prompt mode), and the frame drawn in the cells has no title (set frametitle false)](docs/screenshots/shell-infoline.png)

The prompt shows the directory you are in, from `~` in your home directory, with only the last folder of a deeper directory (`~/../novel` for `~/projects/novel`). The short prompt uses `/` on every system (`set prompt full` shows the whole path, with the separator of the system):

```
~/../novel> ls
/home/anna/projects/novel
   1  chapters/
   2  notes/
   3  outline.md
   4  plot.md
~/../novel> peek 4
```

With `set infoline @ pb &`, the info line above the prompt tells what `@`, `pb` and `&` stand for: the file and the line of `@` (see [Working on one line](#working-on-one-line)), the window of `peek` saved or brought back last (see [Come back to a peek](#come-back-to-a-peek)), and the command `&` repeats, without the text typed (see [Text and settings](#text-and-settings)):

```
──────────────────────── list: ls novel (4) ──
@ plot.md:4 | pb storm | & insert todo.md +7
~/../novel>
```

- Before there is a file, it says `@ --`, before a window is saved or brought back `pb --`, and before there is a command for `&`, `& --`. The buffer is `@ $buffer:12`, and the window saved without a name `pb (default)`
- `pb` in the info line reminds you of the window you were at: `pb storm` brings it back. See [Come back to a peek](#come-back-to-a-peek) for what `pb` alone does
- The setting `infoline` takes the parts to show, in the order you give them: `@` (the file and the line), `&` (what `&` repeats), `pb` (the window saved or brought back last) and `tag` (`$tag`, the tag you work with), and five parts that show numbers, never paths: `line` (`$line`, `line 43`), `*` (`$cursor`, `* 12:9`), `~` (`$selection`, `~ 12:9-20`), `grab` (how many files are grabbed, `grab 3`) and `split` (a line of each file of the last `split`, the upper first, `split 12 40`: the line you are at in that file; when you gave `split` lines, or one file twice, the first line the split showed). `cursor` and `selection` can be typed for `*` and `~`. `*` and `~` show places in `$file`: with the cursor or the selection in another file, they show `--`
- `set infoline @ tag &` shows `@`, `tag` and `&`, `set infoline true` shows `@ line * ~ grab split`, and `set infoline false`, as Beeline starts, leaves the line out
- `set prompt full` shows the whole path in the prompt (`~/projects/novel>`), and `set pathline true` shows the whole path on a separate line, below the info line; in a narrow window the start of the path is cut (`...`), so the folder you are in stays. With `set frame canvas` the title at the top of the frame shows the directory too (`set frametitle false` leaves it out); the frame of the system shows `Beeline` alone
- A shorter prompt leaves more room for the line you type: `set prompt mode` shows the mode of the line (`[N]>` in Normal mode, `[I]>` in Insert mode, `[V]>` and `[L]>` in Visual mode; with `set editmode plain` or `set completion false`, `>`), `set prompt arrow` shows `>` alone, and `set prompt none` nothing but the cursor. `[$buffer*]` (changes not written) and `[unprotected]` stay in each (`[N][$buffer*]>`), and the commands shown in the window after Enter have the prompt as it is set
- `set prompt short`, the prompt Beeline starts with, shows the directory (`~/../novel>`)
- `set separator true` puts a line across the window above these lines, to set them apart from what the commands show: Beeline starts without it. `set separatorinvert true` turns the line across into a bar, with the last list on it in the color of the background (with `separator` on). `set infolineinvert true` and `set pathlineinvert true` make the info line and the path line bars from edge to edge, the info line with the mode of the line typed in the colors of the mode
- `set prompttop true` puts the prompt, these lines and the line across at the top of the window, with the line across under the prompt. What the commands show is then under the prompt. Each command you type starts right under the prompt and any line across, so you read the command and what it shows from the top of the window, and what the commands before it showed goes into the scrollback, as many rows as the setting `scrollback` keeps: `Shift+PageUp` or the mouse wheel shows it. Lines you type in input mode, and answers to questions, go on under what the command showed. `set prompttop false`, as Beeline starts, puts them back at the bottom
- An info line or a path line wider than the window is cut, so each takes one row. The examples leave the info line out

Every list a command shows is numbered, and a number given to the next command is a row of that list: `peek 4` shows the lines of `plot.md`, `cd 1` goes to `chapters`. A path works too (`peek plot.md`, `cd ../other`), and a relative path starts from the directory you are in. A file or directory that is not there is marked `(missing)`.

The history (`hist` and `recent`) shows the names of the files, not the paths, so a list is quick to read. When two rows have the same name, each gets the folder after the name (`README.md (novel)`), and more folders when those are alike too (`storm.md (part-1/drafts)`, `storm.md (scenes/drafts)`). `info 3` gives the rest for row 3: full path, size, dates and, for a text, words and lines. `-l` shows a list with the full paths (`hist -l`, `recent -l`, and `ls -l`, `find -l`). The hotlist shows paths.

The last list stays until another command replaces the list, however long that takes, but only while Beeline runs (the next start has no last list):

- A list of files or directories replaces it: `ls`, `hist`, `recent`, `hot`, `tag`, `tags -f` and `find` (`tags` alone lists tags, and leaves it as it was), and so does `spell` (the words not in the dictionary: `peek 3` goes to the line of row 3)
- So does the file or directory a command worked on, as a list of one row (`open 1` shows it again): `open`, `peek`, `words`, `insert`, `input`, `blank`, `change`, `retype`, `get`, `word`, `replace`, `shift`, `trim` and `format` (the file, at the line worked on, when something was changed or put in), `lines` (the other file, at the lines put in), `undo` and `redo` (the files written), `clip words ... cut` (the file), `buffer` with a file or `new` (the buffer), `write` (the file written), `new`, `mkdir`, `copy`, `move` and `rename` (the new place), and `cd` on a file (the file)
- Other commands leave it as it was: `info` (so `ls`, `info 3`, `info 4` and `open 4` work), `cd` into a directory, `up`, `home`, `data`, `pwd`, `delete`, `clip` (except `clip words ... cut`), `path`, `name`, `diff`, `echo`, `reg`, `set`, `changes`, `help`, `about`, `clear`, `line`, `print`, `convert`, and `file` (it changes only `$file`). The rows are full paths, so `hist`, then `cd` somewhere else, and `open 3` still opens row 3 of the history
- A row deleted since (`delete 3`) stays in the list, and is reported as missing. After `peek 2` the last list is that file, with one row. To use another row of the list before it, show that list again (`ls`, `recent`)
- With the line across the window on (`set separator true`), the window tells what the last list is, at the right of the line: `list: ls novel (9)` after `ls` (the folder listed, also after `cd` somewhere else, and how many rows), `list: recent (12)` (files and peeks), `list: recent -p (3)`, `list: find (4)`, `list: tag draft (2)`, the name of the file after a command that worked on a file (`list: plot.md`), and `list: none` before there is a list. What you searched for is not shown. `set listline false` leaves the last list off the line
- `peek saved`, `again`, `changes` and `preset` number the rows too, but the rows are not files, and the last list stays as it was: after `ls` and `again`, `open 1` still opens row 1 of `ls`. Use a row with the command of that list: `peek back 1`, `again 1`, `preset 2`. When the last list has no row of that number, Beeline tells which command takes it

A control character of a file (an escape sequence, a carriage return in the middle of a line) is shown as `?`, so what is shown is always the text. When a command fails unexpectedly, Beeline says so (`The command failed: ...`) and goes on.

## Long lists
Output longer than the upper part of the window is shown in pages: when it is full, Beeline waits, with `-- More: Enter or Space next page, q stop --` on the last row.

- `Enter` or `Space` (or another key) shows the next page
- `q`, `Esc` or `Ctrl+C` stops: the rest is not shown, and the prompt comes back
- A line wider than the window takes the rows it needs, and the window size is checked again for each page
- Keys typed while Beeline waits are kept: the first shows the next page (or stops), and the rest goes to a question that follows, or to the prompt

To get all output at once, turn the pages off: `set paging false`, or `paging=false` in the settings file (`settings.ini` in the data directory).

## Commands
[Commands at a glance](Guide-to-commands.md) lists all the commands and short forms on one page, as `help all` shows the rows. In the table, `[...]` can be left out, `|` is "or", and `n` is the number of a row in the last list. Commands that work on lines also work without a file: the file is then `$file`, the one you are working on (see [Leaving out the file](#leaving-out-the-file)). The shortest way to change a line is to start with the line: `+12 text` (see [Commands that start with a line](#commands-that-start-with-a-line)).

Some commands have a short form, which does the same:

- `hist` and `h` (`history`), `rec` and `r` (`recent`), `hot` (`hotlist`), `del` (`delete`), `cls` (`clear`), `exp` (`explain`), `q` and `quit` (`exit`)
- `a` (`input`), `i` (`input before`), `c` (`retype`, see [Typing lines in place of lines](#typing-lines-in-place-of-lines)), `g` (`get`, see [Editing lines in place](#editing-lines-in-place)), `p` (`print`), `&` (`repeat`)
- `<` and `>` (`nav back` and `nav forward`), `pb` (`peek back`), `ps` (`peek save`), `pr` (`peek recall`), `e` (`buffer`), `w` (`write`)
- `1` to `64` (`macro 1` to `macro 64`, see [Macros](#macros))

`help short` lists the short forms, each with the verbose command the short form runs, and `help rec` shows the row of `rec` with the rows of `recent` below it. `Tab` offers the full names only. After a short form or a letter of a short program, `Tab` completes as for the verbose command: `h -` as `history -`, `o plo` as `open plot.md`. After `input`, `Tab` offers `before` too.

| Command | What it does |
|---|---|
| `pwd` | Show the directory you are in |
| `ls [-a] [-l] [-d] [-s] [dir\|n]` | List the folders, then the files, of a directory (by name). Hidden files are left out (names that start with `.`, and files marked hidden: on Windows, and in the Finder on macOS); `ls -a` lists them too, and `ls -l` the full paths. `ls -d` shows when each file was last changed, and `ls -s` the size of each file, lined up after the names (a folder has neither; a link: the file it points to): `ls -d -s` shows both. The options go before the directory, and a directory named as an option is `ls ./-d` |
| `cd [dir\|file\|n]` | Go to a directory; `cd` alone goes to your home directory, `cd ~/notes` to a directory in it. A file (a row of `hist`, `find` ...) goes to the directory it is in, and the file is then the last list: `open 1` opens it |
| `cd -` | Go back to the directory you were in before, and show it, as in bash; `cd -` a second time goes back to the first directory. Any command that took you to another directory counts (`cd`, `up`, `home`, `data`, a row of `hot` ...), not a directory renamed or moved while you are in it. `$prev` is that directory, also after it is renamed or moved; when the directory is gone, Beeline says so and stays. A directory named `-` is `cd ./-` |
| `up` | Go to the directory above (`cd ..`) |
| `home` | Go to your home directory (as `cd` alone) |
| `data` | Go to Beeline's [data directory](Guide-to-installation.md#good-to-know), with the settings, lists and log. `cd data` goes to a directory here named _data_ |
| `protect [on\|off]` | `protect off` lets the commands change, rename, move and delete Beeline's own files (the settings, the lists, the data directory), until Beeline ends or `protect on`; it asks first, and is never saved. The prompt shows `[unprotected]` meanwhile, and `protect` alone tells whether the files are protected. For testing and tweaking Beeline. See [Good to know](Guide-to-installation.md#good-to-know) |
| `open file\|n [+line]` | Make a file `$file`, and show the lines there, as `peek` shows them: at the line given (`open plot.md +12`; past the end: the last line), else at the line of the row (a line found by `find -t`, the window of a recent peek), else at `$line` when the file is `$file` already. On a directory, go to it. A file that is not there is told: `new` makes it |
| `open [+line]` | Show `$file` again, at `$line`: `open` alone goes back to where you are, also after other lists and in another directory, and `open +12` goes to line 12 |
| `peek file\|n [lines]` | Show the lines of a text file, numbered: from the top, as many as fit (the setting `peeklines`), `peek plot.md 40` the first 40, `peek plot.md 100-120` lines 100 to 120, `peek plot.md +100` as many as fit from line 100, and `peek plot.md +100 30` 30 lines from line 100. Read-only. After a peek from a line, `open 1` shows the file at that line again. See [Peeking into a file](#peeking-into-a-file) |
| `peek [file\|n] top\|middle\|bottom\|50%` | Put the window of the last peek (same number of lines) at the top, in the middle, at the end, or at a point in the file (`peek 50%`: from halfway). Without a file: the file peeked last. See [Peeking into a file](#peeking-into-a-file) |
| `peek [file\|n] all` | Show the whole file, in pages when it is longer than the window. The window of the last peek stays where it was, as large, so `.` and `+` go on from there. See [Peeking into a file](#peeking-into-a-file) |
| `peek +120` | The file peeked last, from line 120, with the same window size (a file named _+120_ is peeked instead, if there is one) |
| `+ 20`, `- 20`, `++ 3`, `-- 3` | Move the window of the last peek by that many steps: `+ 20` 20 lines down (with `peekstep` 1), `++ 3` 3 big steps |
| `peek -w [file\|n] [lines]` | Show blank space in a peek: a space as `.`, a tab as `>`, other blank space as `·` and the end of a line as `$`, so blanks at the end of a line and tabs can be seen. Only that peek. See [Peeking into a file](#peeking-into-a-file) |
| `peek -n [file\|n] [lines]` | Show the line numbers for this peek, when the setting `peeknumbers` is off (`set peeknumbers false` shows the text of the lines alone). See [Peeking into a file](#peeking-into-a-file) |
| `peek += n`, `peek -= n`, `peek = n`, `peek =` | Make the window of the last peek n lines taller or shorter (`peek += 1`), n lines high (`peek = 20`), or as high as the setting `peeklines` (`peek =`). Only this window, and the setting stays: `peek save` keeps the window as it is, to come back to with `peek back`. See [Peeking into a file](#peeking-into-a-file) |
| `peek [file\|n] /text` | Move the window to the first line containing a text, marked with `>` (`peek notes.md /storm`; without a file: the file peeked last). `/` alone goes to the next line with the text, `?` to the previous one. See [Peeking into a file](#peeking-into-a-file) |
| `peek -x [file\|n] /pattern` | The same with a regular expression: `peek -x /^#+\s` goes to the first heading, and `/` and `?` go on with it. With `-x` a word starting with `/` is always the pattern, also when a folder of that name is there (`/tmp`). See [Regular expressions](#regular-expressions) |
| `peek` (or `.`) | Show the last peek again: the same lines of the same file, as it is now (after `insert`, `change`, `lines` or another program). See [Peeking into a file](#peeking-into-a-file) |
| `peek save [name]`, `peek back [name\|n]`, `peek saved` | Keep the window of the last peek, show it again later, and list the windows kept (`peek save -d name` deletes one). `peek saved filter storm` lists those with the text in the name or the path, and `peek saved -t harbour` those with the text in the lines of the window. See [Come back to a peek](#come-back-to-a-peek) |
| `peek recall` (`pr`) | Go back to the window you opened the file with (`open`, `peek` with a file), after moving around in it; `pr` again goes back to where you were. See [Come back to a peek](#come-back-to-a-peek) |
| `peek unmark` (`.!`) | Show the last peek again without the marks of a search (the gray `>` and the matches in color). The next search marks again. A file named _unmark_ is peeked as `peek ./unmark` |
| `peek [file\|n] +\|++\|-\|--` | Move the window of the last peek: `+` 1 line further down, `++` 5, `-` and `--` up again (the settings `peekstep` and `peekbigstep`: `set peekstep 2`; 1 to 1000, and `reset` puts back 1 and 5), with the same number of lines (`peek plot.md +`, then `peek +`: the file peeked last; `+`, `++`, `-` or `--` alone on the line do the same, also after other commands; a number after them is a count of steps: `+ 20`). The lines shown are `$peek`. A file other than the one peeked last starts from the top (`peek other.md +`: from line 2); at the end the last lines are shown |
| `Shift+Enter` | While you type lines with `input` (`a`, `i`) or `retype` (`c`), or edit lines with `get`: break the line in two at the cursor. See [Breaking a line](#breaking-a-line) |
| `Enter`, `Shift+Enter` | On an empty line right after a peek: move the window down or up, 2 lines (the setting `enterstep`; `set peekenter false` turns it off). See [Peeking into a file](#peeking-into-a-file) |
| `find [-l\|-f\|-b\|-d\|-h] [name] [-t text]` | Find files here and in the directories below, by name and by text they contain (see [Files](#files)). `Esc` stops a long search. The rows show the path from here; `find -l` gives the full paths, `find -f` the folder and the name, and `find -b` the name only. `find -d` shows when each file was last changed. `find -h` searches here only, not in the directories below: `find -h *.md`, `find -h -t TODO` |
| `find -x [pattern] [-t pattern]` | Find files by regular expressions: the name (`find -x "^chapter-\d+\.md$"`, the whole name), the text in them (`find -x -t "^- \[ \]"`), or both. See [Regular expressions](#regular-expressions) |
| `find [-l\|-f\|-b\|-d]`, `find -r` | `find` alone shows the last search again, as it was found, from wherever you are (`find -b`: with the names only); `find -r` searches again for the same, in the directory where it was searched |
| `find\|recent\|hist ... > $name` | Show the list, and keep the full paths of the rows shown (of `recent` those of the files) in a register, one per line (`find -t TODO > $open`); `>> $name` adds them. See [Results in a register](#results-in-a-register) |
| `new name` | Make a new, empty file here (`new ideas` makes `ideas.md`: without an extension, the kind of new files is used). The new file is added to the latest files at once: `recent` lists the file, and `Tab` with nothing typed offers the file first |
| `buffer [file\|n\|new]` | Read a file into the buffer, to change the text there and write the file when you are done, or make an empty buffer (`e` for short). The buffer is then `$file`. See [Buffer](#buffer) |
| `write [file]` | Write the buffer to the file the buffer came from, or to another (`w`). See [Buffer](#buffer) |
| `drop` | Throw the buffer away (asks first when it has changes not written). See [Buffer](#buffer) |
| `mkdir name` | Make a new directory here |
| `rename file\|n name` | Give a file or directory a new name. A renamed file is added to the latest files, as with `new`. `Tab` after the file gives the name it has now, to change: `rename chapter-1.md ` and `Tab` gives `rename chapter-1.md chapter-1.md` |
| `copy file\|n dir\|n` | Copy a file or directory into a directory (`copy notes.md .`: a copy here, `notes-copy.md`). A copied file is added to the latest files, as with `new` |
| `move file\|n dir\|n` | Move a file or directory into a directory. A moved file is added to the latest files, as with `new` |
| `move\|copy rows dir\|n` | Move or copy several rows of the last list into a directory: `move 1-5 drafts`, `copy 2,4,7 backup` (also `copy 2, 4 backup`). `move` shows the rows and asks first. See [Moving several files](#moving-several-files) |
| `delete file\|n` (`del`) | Delete a file or directory: to the trash, after asking |
| `info [file\|n]` | Describe a file or directory (alone: the one you are in): kind, size, dates and path, and for a text file characters, words, lines, encoding (`UTF-8 (BOM)` for a file with a byte order mark) and line endings. The last list stays as it was |
| `split` | Show the file you are at and the one you worked on before it, one above the other, each around the line you were at; after `split` with two files, the same two files again. See [Two files at once](#two-files-at-once) |
| `split file\|n [lines] [file\|n [lines]]` | Show two files one above the other, each in half the window: `split notes.md 4-40 plan.md +12`. A file alone goes under the file you are at |
| `diff [-w] file\|n file\|n` | Compare two files, and show the lines that differ as `git diff` does: `-` a line only in the first file, `+` a line only in the second. `-w` leaves blank space out. See [Comparing files](#comparing-files) |
| `diff [-w]` | Compare the file of `$buffer` with the buffer: what `write` would change |
| `convert file\|n [utf8\|bom on\|bom off\|lf\|crlf]` | Show how a file is stored (`convert notes.md`: the encoding, any byte order mark and the line endings), or change it on purpose: `utf8` converts a file in UTF-16, UTF-32 or Windows-1252 to UTF-8, `bom on` and `bom off` add or remove a byte order mark, and `lf` and `crlf` make all the line endings one kind. Asks first. See [Encodings and line endings](#encodings-and-line-endings) |
| `input [+line\|top\|bottom [text]]` | Type lines into a file: alone, after `$line` (as `insert @` puts a line); each line you type goes in after the one before, and a line with only `.` ends the input. `input +12`: as line 12 of `$file`, and `input top` and `input bottom` at the top or the bottom of `$file`. A text after the place is the first line, at the prompt to change: `a +12 The ferry was late.` `a` for short. `Shift+Enter` breaks the line at the cursor. See [Typing lines in](#typing-lines-in) |
| `input file\|n [top\|bottom\|+line [text]]` | Type lines into a file at a place: after the last line (a file alone: `input notes.md`), before the first line, or as line 12 (`+12`) |
| `input before [file\|n] [top\|bottom\|+line [text]]` | Type lines into a file before `$line`, or before the place given: the line you are at moves down. `i` for short. See [Typing lines in](#typing-lines-in) |
| `input -e [+line\|file\|n [top\|bottom\|+line]]` | Edit a line at the prompt first, then type lines after it: `input -e` takes `$line`, `input -e +12` line 12 of `$file`, and `input -e notes.md` the last line of that file. At the prompt only, not in a script for `run`. See [Editing a line, then typing on](#editing-a-line-then-typing-on) |
| `..` | While you type lines with `input`: end as `.` does, and show the lines typed as a peek, with those lines in the middle. See [Typing lines in](#typing-lines-in) |
| `.u`, `.e`, `.d`, `.p`, `.?` | While you type lines with `input`: bring the last line back without the last word (`.u`) or whole (`.e`), delete it (`.d`), show the lines typed (`.p`), or list these commands (`.?`). See [Fixing a line while you type](#fixing-a-line-while-you-type) |
| `.e n`, `.d n`, `.u n`, `.k`, `.j` | While you type lines with `input`: change or delete line 13 of the lines typed (`.e 13`, `.d 13`, `.u 13`, the numbers `.p` shows), or go up a line at a time with `.k` and down with `.j`. See [Fixing a line while you type](#fixing-a-line-while-you-type) |
| `insert [file\|n] top\|bottom\|+line [text]` | Put a line of text in a file: before the first line, after the last, or as line 12 (`+12`); without a text, a blank line. See [Text and settings](#text-and-settings) |
| `insert @ text` | Put a line of text in `$file` after the line you are at (`$line`), and go on from the line put in. See [Working on one line](#working-on-one-line) |
| `+12` | Show `$file` from line 12, as `open +12`; `+4-6` shows those lines. See [Commands that start with a line](#commands-that-start-with-a-line) |
| `+12 text` | Put the text in `$file` as line 12, as `insert +12 text` |
| `+_ text`, `+^ text` | Put the text in `$file` after the last line, or before the first, as `insert bottom text` and `insert top text`. In an empty file, both put in line 1 |
| `+12! text`, `+4-6! text`, `+4,7! text` | Put the text in place of the line or lines, as `change +12 text`; with a list, in place of each line in the list |
| `+12= old new`, `+4-6= old new` | Replace a text in the line or lines, as `lines +12 replace old new` |
| `+12> text`, `+12< text` | Put the text at the end or the start of the line, as `lines +12 end text` and `start`. A blank line gets the text alone, so `+12> text` also fills an empty line. Past the last line of `$file` it is refused, and Beeline tells you `+_ text` instead, which puts in a new line after the last |
| `+20-36> text`, `+4,7,9< text` | Put the text at the end or the start of each of the lines: lines 20 to 36, or lines 4, 7 and 9. Blank lines among them are left blank. `=` takes ranges and lists too (`+4,7= old new`) |
| `+12#` | Show the words of the line, numbered, as `words +12` |
| `+12/text` | Show the words of the line, with the words found in color, as `words +12 /text` |
| `+.`, `+. text`, `+.! text` ... | The same on the line you are at (`$line`) |
| `blank [+line] [n]` | Put in blank lines after `$line`, to make room: `blank 3` puts in three, and `blank +12 3` puts them in as line 12 of `$file`. `blank notes.md +12 3` and `blank notes.md bottom` take a file and a place, as `insert` does. See [Text and settings](#text-and-settings) |
| `change [file\|n] +line\|from-to [text]` | Replace a line (`+12`) or lines (`12-15`) of a file with a text, or delete them when no text is given (asks first). A list of lines and ranges (`change notes.md 42,50,58 text`, `4-6,9`): each line or range becomes the text (without a text, all of them are deleted, after the question), in one step of `undo`. See [Text and settings](#text-and-settings) |
| `retype [file\|n] [+line\|from-to] [text]` | Type new lines in place of lines, up to a line with only `.` (`c` for short). `c` alone takes `$line`, `c +12` and `c 4-6` lines of `$file`, `c notes.md 4-6` lines of a file. With a text after the lines it is `change`. It never deletes lines by itself: `.` at once leaves them as they were. `Shift+Enter` breaks the line you type. See [Typing lines in place of lines](#typing-lines-in-place-of-lines) |
| `get [file\|n] [+line\|from-to]` (`g`) | Edit lines at the prompt, one by one: each comes with the text, `Enter` writes it and brings the next, and after the last one `get` ends. `get` alone takes `$line`, `get 20-37` lines of `$file`, and `get notes.md 20-37` lines of a file. With the keys of Vim, `k` and `j` go up and down the lines, and `o` and `O` put in a blank line below or above. `Shift+Enter` breaks the line at the cursor. See [Editing lines in place](#editing-lines-in-place) |
| `get [+line] /text` (`g+12/text`) | Edit one line at the prompt, with the cursor on the text. A line of another file: `get notes.md +12 /text`. `input -e [file] [+line] /text` does the same, and goes on with lines typed after it. See [Editing a part of a long line](#editing-a-part-of-a-long-line) |
| `get $out [+line\|from-to]` | Bring the lines the last command wrote to the prompt one by one, to take from them: `Enter` puts the line at the prompt, to change and run, and with the keys of Vim `y` copies a part for `p`. Nothing is written. See [Editing lines in place](#editing-lines-in-place) |
| `repeat text` | Run the last `insert`, `change`, `retype`, `word`, `lines` or `cursor put` that ended with a text again, with a new text (`&` for short): `insert $file +25 some text`, then `& some other text` puts it after that line. See [Text and settings](#text-and-settings) |
| `shift [file\|n] lines place` | Move lines in a file: under a heading (`shift todo.md 4-6 Done`), at the end of the section under the heading (`Done+`), before a line (`+12`), to the `top` or the `bottom`. See [Moving lines](#moving-lines) |
| `shift! [file\|n] lines place` | Move lines as `shift` does, and tick any task boxes (`- [ ]` to `- [x]`), or untick any that are ticked |
| `shift [file\|n] lines up\|down [n]` | Move lines up or down, by a line or by n lines: `shift notes.md 12 up`, `shift notes.md 12-15 down 3`. See [Moving lines](#moving-lines) |
| `shift -s [file\|n] heading place` | Move a section (a heading and what is under it) up or down past the sections of the same level, or to a place: `shift -s notes.md Ideas up`. See [Moving a section](#moving-a-section) |
| `lines [file\|n] lines > file\|n place [copy\|cut]` | Copy lines to another file (`lines notes.md 4-6 > plan.md bottom`), or with `cut` move them there. A copy can also go to another place of the same file (`lines notes.md 4-6 > notes.md Ideas`). See [Moving lines](#moving-lines) |
| `lines [file\|n] lines dup [n]` | Copy lines to just below the last line given: `lines notes.md 12 dup`, `lines notes.md 4-6 dup 3` (three copies). See [Moving lines](#moving-lines) |
| `lines [file\|n] lines >\|>> $name [copy\|cut]` | Keep lines in a register (`lines notes.md 4-6 > $notes`), or add them at the end with `>>`; with `cut`, also take them out of the file. A register that holds a path is not written over: give the place in that file (`> $plan bottom`). See [Registers](#registers) |
| `lines [file\|n] lines start\|end text` | Put a text at the start or the end of lines, keeping the rest (`lines todo.md 4 start Remember this:`). **A blank is put between the text and the line**: in quotes the text is put as typed, with no blank (`lines notes.md 48 end ", and more"`). See [Text in lines](#text-in-lines) |
| `lines [file\|n] lines unstart\|unend text` | Take a text off the start or the end of the lines that have it |
| `lines [file\|n] lines replace old new` | Replace a text in lines, keeping the rest (`lines notes.md 5-9 replace draft final`) |
| `lines [file\|n] lines at column text` | Put a text in lines before a column, as typed, with no blank added (`lines notes.md 34 at 10 "big "`). `words` shows the column of each word. A line without that column is told, and no line is changed |
| `lines [file\|n] lines remove text` | Take a text out of lines, wherever it is in them (`lines notes.md 5-9 remove " (draft)"`). A `"` is written `""""`: see [Quotes in a text](#quotes-in-a-text) |
| `lines [file\|n] lines replace -x pattern new`, `remove -x pattern` | Replace or take out what a regular expression matches in lines, `\1` a group in the new text: `lines notes.md 1-9 replace -x "^(\w+):" "**\1**:"`. See [Regular expressions](#regular-expressions) |
| `replace [-n] [-i] [-x] [file\|n] old new` | Replace a text everywhere in a file (`replace chapter-3.md Maren Marit`); `-i` in any letter case, `-n` shows what would change and then asks, `-x` takes the old text as a regular expression (`\1` a group in the new text). `undo` takes it back. See [Replacing in a file](#replacing-in-a-file) |
| `lines [file\|n] lines sort [-a\|-d]` | Sort lines A to Z (`-a`, the default) or Z to A (`-d`): `lines notes.md 3-20 sort`. The order is by the value of the characters, so capital letters come before small ones. Lines given apart (`1,5,9`) are sorted among those places |
| `lines [file\|n] lines squeeze` | Make each run of blank lines among the lines one blank line: `lines notes.md 1-200 squeeze` |
| `lines [file\|n] lines join` | Join lines into one, as `J` in Vim: `lines notes.md 4 join` joins line 4 with the line below it, and `lines notes.md 4-7 join` lines 4 to 7 into line 4. See [Text in lines](#text-in-lines) |
| `lines [file\|n] lines break text` | Break lines in two before a text, which starts the new line: `lines notes.md 12 break However,`. See [Text in lines](#text-in-lines) |
| `lines [file\|n] lines upper\|lower\|title` | Make lines UPPERCASE, lowercase or Title Case (each word with a capital first letter): `lines notes.md 1 upper` |
| `lines [file\|n] lines bullets\|numbers\|tasks` | Make lines a Markdown list: `- item`, `1. item` or `- [ ] item`. `numbers 5` counts from 5. See [Text in lines](#text-in-lines) |
| `lines [file\|n] lines unlist` | Take the list markers, and any task boxes, off lines |
| `words [-p] [file\|n] [line]` | Show the words of a line, numbered, for `word`, and the column each word starts at (`#9:32 want`): `words notes.md 12`; with `-p` a word is all between blanks, punctuation too. See [Words in a line](#words-in-a-line) |
| `spell [file\|n] [lang]` | List the words of a file that are not in the dictionary, numbered, with suggestions, and show them in red in the peeks of the file: `spell`, `spell notes.md`; `spell da,en` checks in Danish and English (setting `spelllang`). See [Spelling](#spelling) |
| `spell n [m]` | Fix row n of the list: pick a suggestion, skip the word, or add it to your word list; `spell 3 1` takes suggestion 1. `spell -a [file\|n]` checks the file and goes through the words, one at a time |
| `spell add word`, `spell off` | Add a word to your word list (in the folder `spell`, for the first language); show the peeks without the colors of spell |
| `words [-p] [file\|n] [line] /text` | Show the words of a line with those that have a text in color, and tell the numbers of the words found: `words @ /keep*` (`*` and `?`: the whole word). `/` alone: the text searched for last with `peek`. See [Words in a line](#words-in-a-line) |
| `word [file\|n] line n\|n-m action [text]` | Change words of a line by number: `replace`, `before`, `after` and `delete` (`word notes.md 12 9 replace wish`), `upper`, `lower` and `title`, or `move before` and `move after` another word of the line (`word notes.md 12 9 move before 6`). `break` breaks the line in two before the word: `word notes.md 12 9 break`. See [Words in a line](#words-in-a-line) |
| `cursor line:column` (`+12:9`) | Put the cursor at a place of `$file`: `cursor 12:9`, `cursor end`, `cursor /text`; `cursor put text` (`*! text`) puts a text at the cursor. See [Cursor and selection](#cursor-and-selection) |
| `select line:column-column` (`+12:9-20`) | Select a part of `$file`: `select 12:9-20`, `select 12:9-14:3` over lines, `select 12-14`, `select /text`, `select word`, `select 12 #3-5`; `select grow 3`, `select shrink 2w` and `select to end` make it larger or smaller. See [Cursor and selection](#cursor-and-selection) |
| `selection cut\|copy\|paste\|put text` (`~x`, `~y`, `~p`, `~! text`) | Cut or copy the selection, or put `$clip` or a text in place of the selection (at the cursor when nothing is selected); `selection delete`, `upper`, `lower` and `title` too, and `selection clear` (`~c`) selects nothing. `~` shows it |
| `@` | The file and the line the last command worked on, in place of the file and the line: `words notes.md 12`, then `word @ 9 replace wish`. See [Working on one line](#working-on-one-line) |
| `format [file\|n]` | Format an HTML, CSS or XML file: the indents and where the lines break, after a question that tells how many lines change; `undo` puts it back (see [Formatting HTML, CSS and XML](#formatting-html-css-and-xml)) |
| `trim [file\|n]` | Remove blank space at the end of lines; two spaces or more before a line of text are a line break of Markdown, and a Markdown file keeps them. `trim!` removes those too (see [Text and settings](#text-and-settings)) |
| `set [name [value]]` | Show the settings (`set`), one setting (`set peeklines`), or change one (`set peeklines 30`, also `set peeklines=30` as in the settings file). See the [guide to the settings file](Guide-to-settings-file.md) |
| `preset` | List the presets, numbered: the built-in looks, and the settings you saved. See [Presets](#presets) |
| `preset name\|n [look]` | Load a preset: `preset lush`, `preset 2`. With `look`, only the font, frame, colors and texture change: `preset mine look` |
| `preset save name` | Save all the settings as a preset (asks before it replaces one) |
| `preset show name\|n [look]` | Show what loading a preset would change |
| `preset delete name\|n` | Delete a preset you saved (asks first) |
| `preset back` | Undo the last load of a preset; again: redo it |
| `reset` | Put all the settings back to the defaults (asks first). The language stays as it is. It takes nothing after it: `set name value` changes one setting |
| `reload` | Read the settings file and the registers again, after you have edited them in another program (see [Text and settings](#text-and-settings)) |
| `forget` | Forget the commands typed (`again`, `Up`), also those kept in `commandhistory.txt`, and what Beeline keeps only while it runs: `$clip`, `$peek`, the recent peeks (kept in `peeks.txt` too), `$out`, `$calc`, the last search, what `&` repeats, the undo steps, and the cursor and the selection, after asking. The registers, the settings, `$file`, `$tag`, the directory you are in, the last list, the list of `nav` and the files grabbed stay |
| `reg [name [text\|.\|#n]]` | Keep a text or a path in a register, show one, or list them (see [Registers](#registers)) |
| `$name[n]`, `$name[n-m]` | Line n of a register, or lines n to m, numbered from 1: `open $hits[3]`, `echo $notes[2-4]`. An index past the end is refused. See [Lines of a register](#lines-of-a-register) |
| `reg -t text` | Find the registers with a text in the name or in the value (`reg -t storm`, `reg -t chap*`), the names set by Beeline too |
| `reg name = text`, `reg name += text` | Keep a text in a register (as `reg name text`), or add it at the end, as lines (`reg notes += $peek`) |
| `reg -d name\|all` | Take away one register, or all |
| `echo text` | Write a text with the `$names` put in: `echo $file`, `echo $pwd $date`, `echo $peek` (all the lines). Use it to see a value, or what a command will get (`echo insert $file bottom $date Done`; a command that takes paths gets a value with blanks in quotes). See [Registers](#registers) |
| `calc expression` | Calculate, and keep the result in `$calc`: `calc 1250 * 1.25 + 80` writes `1642.5`, and `insert budget.md bottom Total: $calc` puts it in a file. See [Calculating](#calculating) |
| `calc expression > $name` | Also keep the result in a register (`calc 22 * 3500 > $words`); `>> $name` adds it as a line. See [Results in a register](#results-in-a-register) |
| `file [file\|n [line]]` | Make a file from a list `$file` without showing it: `recent`, then `file 2`; or name the file (`file plot.md`). The last list stays, so `file 3` or `open 4` still use it. `file` alone shows `$file`. `file plot.md > $other` keeps the full path in a register instead, and leaves `$file` as it is. `file plot.md 12` also makes line 12 `$line`, for `@`. See [Registers](#registers) |
| `line [n\|top\|bottom]` | Set `$line`, the line of `$file` that `@` stands for, without peeking the file: `line 3`, `line bottom` (the last line). `line` alone shows it, with how many lines the file has and how long the line is: `$line: 43 of 120 (notes.md, 58 characters)`. See [Working on one line](#working-on-one-line) |
| `print [lines\|@]` | Show the line you are at (`$line` of `$file`), with the line number (`p` for short): `p`. `p 12`, `p 4-6`, `p 4,7` and `p @` show those lines of `$file`. Not a peek: the last peek, `$peek`, the last list and `$line` stay as they were. See [Working on one line](#working-on-one-line) |
| `print file\|n lines` | Show lines of another file, or of a row of the last list: `p notes.md 4-6`. `$file` stays as it was |
| `print [file] top\|middle\|bottom\|all` | Show as many lines as there is room for in the window, at the top, in the middle or at the bottom of `$file` (or of a file given first), or all lines (`p^`, `p:`, `p_`, `p*`) |
| `print [file] /text` | Show every line with the text, with the line numbers: `p /storm`, `p notes.md /storm` (`p/storm`) |
| `print again` (`pp`) | Show the lines of the last print again, as the file is now: the same file, and the same line numbers, place (`p_`) or search (`p /storm`) |
| `clip [path\|name] file\|dir\|n\|.` | Copy the full path of a file or directory (`clip 3`: row 3 of the last list; `clip .`: the directory you are in), or the name, to the clipboard (see [Clipboard](#clipboard)) |
| `clip text [file\|n]` | Copy the text of a file to the clipboard |
| `clip lines [file\|n] lines` | Copy lines of a file to the clipboard, given as for `lines` (`40`, `4-6`, `4,7,9-10`, `+100 30`, a text in the line). See [Line numbers](#line-numbers) |
| `clip lines [file\|n] lines cut` | Copy the lines, and then take them out of the file: `clip lines notes.md 4-6 cut`. `undo` puts them back, and `$clip` keeps them. See [Clipboard](#clipboard) |
| `clip words [-p] [file\|n] line n\|n-m` | Copy words of a line, by the numbers `words` shows (`clip words notes.md 12 6-9`, `clip words @ #9:32`), as they are in the line. With `cut` last, also take them out of the line: `clip words @ 6-9 cut`. See [Clipboard](#clipboard) |
| `clip $name` | Copy the value of a register to the clipboard |
| `clip $name[n-m]`, `clip lines $name lines`, `clip text $name` | Copy lines of a register: `clip $notes[2-4]`, or as from a file, `clip lines $notes 2-4` (also `4,7`, `+3 5`, a text in the line); `clip text $notes` is the whole value. See [Clipboard](#clipboard) |
| `path [file\|n]`, `name [file\|n]` | Copy the full path, or the name, of the file you worked on last (`$file`), or of a given file or row: `path 3`, `name plot.md`. See [Clipboard](#clipboard) |
| `$clip` | The text `clip` copied last, used in a command like a register (`insert plan.md bottom $clip`: the lines copied) |
| `$out` | The lines the last command wrote, as text (`$out[3]` is line 3); in a script for `run`, the lines the command before wrote, and after the run all it wrote. See [Editing lines in place](#editing-lines-in-place) |
| `history [-l] [-s] [-f] [-n]` (`hist`, `h`) | List the files made or changed by a command, by name, newest first, with the time each was changed. A file only looked at (`open`, `peek`) is not added. The options are those of `recent` |
| `history [-l] filter text` | Show the files of the history with a text in the path (`hist filter chapter`), or whose name fits a pattern (`hist filter *.typ`), numbered as in the whole history, so `open 7` is row 7 of `hist`. The options of `recent` go before `filter` (`hist -n -f filter chapter`) |
| `recent [-l] [-s] [-f] [-n]` (`rec`) | List the latest files (the first nine of the history), by name. `-l` shows the full paths, `-s` the size of each file (`-` for a file that is gone), `-f` the folder and the name (`Book/chapter-3.md`; two rows alike get the folder above it: `Book/a.md (novel)`), and `-n` sorts the rows by name, A to Z, numbered as shown, so `open 3` opens row 3. The options go in any order: `recent -n -f -s`. After the files come the latest peeks, at most nine: `open 10` shows the one of row 10 again. Two lines under them tell where you are (`@`, the last list, and how many files `$nav`, `$grab` and `$split` hold). See [Recent peeks](#recent-peeks) |
| `recent -p [-l] [-f] [-n]` | List the latest peeks alone, numbered from 1, the file you are peeking first (`recent -p`, then `open 2` goes back to the file before). See [Recent peeks](#recent-peeks) |
| `recent\|hist ... -t text` | Only the files of the list with the text in a line, and the first line with it, instead of the date: `recent -t storm` shows `02-storm.md:3  The storm came at night.` The text is taken as `find -t` takes it (letter case alike, `*` and `?`), and goes last, after the other options and a filter (`hist -n -t storm`, `hist filter draft -t storm`). The rows are numbered as in the whole list, and `open 4` opens row 4 at the line found. Directories and files that are not text are left out. `recent -t *` shows the first line of each file, and `recent -t "# *"` the first heading |
| `nav` | List the files you worked on, the newest first, each with the line you were at, and mark the file you are at: `open 2` opens row 2 at that line. See [Back and forward between files](#back-and-forward-between-files) |
| `nav back [n]`, `nav forward [n]` (`<`, `>`) | Go to the file you worked on before, at the line you were at, or forward again: `<` and `>`, `<3` for three files back. A file that is gone is skipped |
| `grab [+=] file\|rows\|@`, `grab` | Grab files for a quick list while Beeline runs (`grab 1,3`), and list them: `open 2` opens one. `grab remove @` and `grab clear` let them go, and `$grab` holds the paths. See [A quick list with grab](#a-quick-list-with-grab) |
| `tag name`, `tag` | List the files with a tag, or with `$tag` (see [Tags](#tags)) |
| `tag add file\|n name` | Give files a tag (`tag add 2,4 draft`) |
| `tag remove file\|n [name]` | Take a tag off files, or every tag without a name |
| `tag -l [name]` | List the files of a tag with the full paths |
| `tag rename name new`, `tag clear name` | Rename a tag, or take a tag off all files |
| `tags clear` | Take all tags off all files |
| `tags [-f]` | List the tags, or the files with tags (`-f`) |
| `tags filter\|-t text`, `tag [name] filter\|-t text` | Search the files with any tag, or with a tag: a text in the path (`filter`) or in a line (`-t`) |
| `hotlist` (`hot`) | List the directory hotlist |
| `hotlist filter text` | Show the directories of the hotlist with a text in the name or the path (`hot filter novel`), or that match a pattern, numbered as in the whole hotlist |
| `hot add\|remove [dir\|n]` | Add a directory to the hotlist (`hot add` alone: the one you are in), or take a directory off the hotlist |
| `log [n]` | Show the last lines of the log (20, or as many as you give): what Beeline did with files, and the commands by name, never the text of a file. It is also `log.txt` in the data directory |
| `clear` (`cls`) | Clear the upper part of the window and the rows to scroll back to (the setting `scrollback` sets how many are kept); the prompt stays where it is |
| `status` | Show the values Beeline keeps, at a glance: where you are (the directory, `@`, the last list, `&`, `pb` and the buffer), your registers, the values set by Beeline, the tags and the files that have them, the saved peeks, the macros, the hotlist, the languages and the spell files. See [Values at a glance](#values-at-a-glance) |
| `version` | Show the version of Beeline |
| `about [license]` | Show the bee and the name of the splash screen, the version of Beeline, the commands to go on with (`help`, `help -t`, `about license`, `exit`) in a column, as on the splash screen, and that the guides tell more; `about license` shows the license |
| `undo [n]` | Put back the last change a command made to a file (`insert`, `input`, `blank`, `change`, `retype`, `get`, `shift`, `lines`, `word`, `replace`, `trim`, `format`, `spell`, `convert`, `write`, and `cut` of `clip lines` and `clip words`), or the last `n`. See [Undo](#undo) |
| `redo [n]` | Do again what `undo` put back |
| `changes` | List the changes `undo` goes back through, the newest first, and those `redo` does again |
| `again filter text` | Show the commands you typed that contain a text (`again filter lines`), or that match a pattern (`again filter peek*`), with the numbers: `!7` runs the one numbered 7 |
| `again [n]` | List the commands you typed, the newest first, or run one again by number (`again 3`; also `!3`, and `!!` for the last). A range is kept in a register: `again 3-5 > $tidy`. See [Typing a command](#typing-a-command) |
| `again edit [n\|n-m]` | Put the command typed last, or those with the numbers, in a file, `$cmd`, to change with the commands of Beeline, and run it with `run $cmd`; `$file` stays the file you work on. See [Fix a command and run it](#fix-a-command-and-run-it) |
| `again n\|n-m > $name` | Keep commands you typed in a register, as typed and the oldest first, for `run` (`again 3-5 > $tidy`); `>> $name` adds them. See [Running commands](#running-commands) |
| `run $name\|file` | Run the commands of a register or of a file, one per line, each written out first; it stops at the first that fails. See [Running commands](#running-commands) |
| `run -r n $name\|file` | Run the commands n times in a row (1 to 1000): `run -r 3 $tidy`. A command that fails, or a question answered no, stops the rounds. See [Running commands](#running-commands) |
| `run [-y] $cmd` | Show the commands of `again edit` and ask first: run them, edit them more, or cancel (`$cmd` is deleted). `run -y $cmd` runs them at once. See [Fix a command and run it](#fix-a-command-and-run-it) |
| `run $name\|file words` | Run it with the words put in where the commands have `$1`, `$2` ... (`$*`: all the words): `run $check $file 12`. A script of one command without `$1` gets the words added at the end. See [Script with words](#script-with-words) |
| `macro` | List the macros: the command kept for each of the keys 1 to 64, in pages. See [Macros](#macros) |
| `macro filter text` | List the macros with a text in the command: `macro filter Do-Work` (or a pattern: `macro filter run *.txt`) |
| `macro n = command` | Keep a command for the key n (1 to 64): `macro 1 = pb intro`. The number typed alone runs it: `1` |
| `macro n` | Run the command of the key n: `3` alone does the same |
| `macro -d n` | Take the command off the key n |
| `$name words` | A register of one line as the start of a command: after `reg w words`, `$w $file 12` runs `words` with the file and the line. See [Script with words](#script-with-words) |
| `help` | Show the help overview: how to find commands, search help text and list groups, then the groups of short forms and of commands, each group with a number (`1 Places`, `2 Lines of $file` ... and `1 Directories`, `2 Looking into files` ...). The overview ends, as `about` does, with where to read more: the Markdown and PDF guides |
| `help command` | Tell what a command or a short form does: `help peek`, `help $line`, `help +12` (the commands that start with a line), `help ctrl+d` (a key). `help` with a short form shows the row of that short form, then the rows of the verbose command: `help c`, `help @`, `help ^`, `help !3` (`help p` also shows `p*`, `p/text` and `pp`, and `help *` and `help ~` every form of the cursor and the selection). What a command does is in a column beside the command, and a text wider than the window goes on under that column. In a window too narrow for two columns, the text is shown under the command |
| `help -t text` | Search help text: the rows of all of `help` with the text in the command or in the description (the names set by Beeline and the keys too: `help -t time`), short forms included: `help -t start` finds the commands that take `start`. Letter case does not matter, and `*` and `?` work as in the other searches (`help -t peek*top`); the descriptions are searched in the language Beeline uses |
| `help short\|commands [n]` | Show the short forms or the commands, each group under a number and a heading, or only group `n`: `help commands 2` shows the commands that look into files, `help short 5` the short forms of `print`. The short forms (`@`, `%`, `+12 text`, `/text`, `h`, `hist` ... and the letters of short programs) are each with the verbose command that runs; the commands come after a line that tells how the rows are written (`[...]` can be left out, `a\|b` is a or b, `n` is a row of the last list) |
| `help keys\|vim\|names\|all` | `help keys` shows the keys of the line you type and of the window, and the keys of Vim (`help vim` the keys of Vim alone), `help names` the names set by Beeline (`$file`, `$line`, `$date` ...), and `help all` all of help: the short forms, the commands, the keys and the names. [Commands at a glance](Guide-to-commands.md) has all of help, as tables |
| `explain program` (`exp`) | Show the verbose commands a short program stands for, one on each line, without running them: `explain o10p1l20` shows `open 10` and `print 1-20`. A verbose command (`explain cd 2`) is told so, and a program that cannot be read tells where reading stopped. The letters are in [Short programs](#short-programs) |
| `exit` (`quit`, `q`) | Leave Beeline |

### Typing a command
The line you type is read key by key:

- `Tab` completes the word you are typing. `Tab` again gives the next match, and after the last match what you typed. `Shift+Tab` goes back
  - The name of a command: `fo` to `forget`
  - The words that follow a command: `add` and `remove` after `hot`, `top` and `bottom` after `insert`, the actions of `word` and `lines`, the options of `find` and `ls`
  - The names of the settings after `set`, and then the values of a setting that has a few to choose from (`true` and `false`, `vim` and `plain`, the languages)
  - The headings of the file, as the place for `shift` and `lines`, also from a pattern
  - The names of files and directories after a command that takes a path: `open pl` to `open plot.md`. `cd` and `ls`, and the directory of `copy` and `move`, take directories only
- The words are completed also when the file is left out: `lines +20 re` and `Tab` gives `lines +20 replace`
- A directory gets `/` after it, and when it is the only name that fits, `Tab` again goes on into it: `cd pr` to `cd projects/`, then `cd projects/Article/`
- `Tab` puts a name with a blank in quotes. A hidden name is offered only when you have typed the start of the name (`.` for `.git`, `App` for `AppData` on Windows)
- At the prompt of `input`, where you type lines of text, `Tab` puts in a tab instead, which becomes blanks when you press `Enter` (see [Typing lines in](#typing-lines-in))
- With nothing typed after a command that takes a file (`open ` and `Tab`), the files you changed last that are in that directory come first, the last changed first: `Tab`, `Tab` goes between the files you are working on. The other names follow, sorted by name. It works after a directory too (`open drafts/` and `Tab`), and for a directory (`cd ` and `Tab`) the directories that have those files come first. Once you have typed a letter, the names are sorted by name. The files changed last are those of `recent` and `hist`. To have all names sorted by name, turn the setting `recentfirst` off (`set recentfirst false`, or `recentfirst=false` in the settings file)
- A name with `*` (any characters) or `?` (one character) in it is a pattern: `open *151*` and `Tab` gives `open Beeline-v151.md`, and `Tab` again the next name that matches (ignoring letter case). It works in the name, also after a directory (`open drafts/*151*`), but not in the directories before it. Hidden names match only a pattern that starts with `.`. Without `Tab`, `*` and `?` are taken literally: `open *151*` looks for a file of that name
- `Up` and `Down` bring back the commands you typed before, on Windows, Linux and macOS alike; they bring back only commands that start with what you have typed (`pe` and `Up`: the last `peek`)
- `forget` clears what Beeline keeps, for a clean slate without leaving: the commands typed (and deletes `commandhistory.txt`, see below), `$clip`, `$peek` (and the window of the last peek and the recent peeks, also for the next start; the windows saved with `peek save` stay), `$out`, `$calc`, the last search of `find` and of `peek`, what `&` repeats, the undo and redo steps, and the cursor and the selection. It asks first, with how many commands and undo steps there are. What is saved stays: the registers, the settings, `$file`, `$tag`, the directory you are in, the last list, the list of `nav` and the files grabbed.
- `again` lists the commands you typed, numbered, the newest first, and `again 3` (or `!3`) runs number 3 again, as it was typed: it is written out, then run. `!!` runs the last one. `!3` and `Tab` puts the command on the line instead, to be changed before `Enter` (another line number, another file). A command run again becomes the newest, number 1, and `again` itself is not kept. When the list grows long, `again filter lines` shows only the commands that contain _lines_ (or `again filter peek*`, a pattern), numbered as in the whole list. The list of `again` does not replace the last list: `open 3` is still a row of the list shown before it
- The last 50 commands you typed are kept in `commandhistory.txt` in the data directory, so the next start has them too, for `Up`, `Down` and `again`. A command typed again is kept once, as the newest. `set commandhistory 100` keeps more (at most 200), and `set commandhistory 0` keeps none in the file, and deletes the file kept before: then the last 50 are kept while Beeline runs. The commands of a `run` are not kept
- A command can contain a file name or a text from a file (`insert notes.md bottom ...`), and the file is plain text. **A command typed with a blank in front is not kept**, as in bash: ` insert notes.md bottom private` leaves no trace in `again`, `Up` or the file. `forget` deletes the file and the commands typed. When you run Beeline in several windows, all add to the same file, and Beeline reads the file when it starts
- `Left`, `Right`, `Home` and `End` move on the line, `Ctrl+Left` and `Ctrl+Right` a word at a time (`Option+Left` and `Option+Right` on macOS), and `Ctrl+A` and `Ctrl+E` to the start and the end, as in bash. `Backspace` and `Delete` delete, `Ctrl+U` deletes the line before the cursor, `Ctrl+W` the word before it. `Esc` goes to Normal mode, where the keys of Vim edit the line (see [Editing the line with Vim keys](#editing-the-line-with-vim-keys)); with `set editmode plain`, `Esc` empties the line. A line wider than the window scrolls sideways, and stays on one row
- `Ctrl+C` drops what you have typed, and `Ctrl+D` on an empty line leaves, as `exit` does (`Ctrl+Z` does not: in other programs it is the key of undo)
- The close button of the window (or `Alt+F4`, `Cmd+Q`) leaves as `exit` does. At the prompt, a question or a pause, the window closes at once; while a command runs, the command ends first, so a directory copied or moved is never left half done
- `Alt+Enter` or `F11` switches to full screen and back, at any time; on macOS `Ctrl+Cmd+F` does it, as for any window. In full screen the window has more rows and columns, and the line you type stays in place
- Some commands are a letter apart, or take words that look alike. When the words fit the other command, Beeline says which one to use, and does nothing:

  | Typed | Meant |
  |---|---|
  | `line $file +4 replace old new` | `lines $file +4 replace old new` |
  | `line notes.md 3` | `file notes.md 3` (the file and the line) |
  | `words notes.md 12 9 replace wish` | `word notes.md 12 9 replace wish` |
  | `word notes.md 12` | `words notes.md 12` |
  | `replace notes.md 2-5 old new` | `lines notes.md 2-5 replace old new` (`replace` works on the whole file) |
  | `tags draft` | `tag draft` |
  | `tag notes.md draft` | `tag add notes.md draft` |

  `change notes.md 4 replace old new` puts _replace old new_ in place of line 4, as a line can start with such a word, and then tells you that `lines` changes a text in a line: `undo` takes the change back

`set completion false` (or `completion=false` in the settings file) reads the line whole after `Enter`, with the plain keys to edit it (`Left`, `Right`, `Home`, `End`, `Backspace`, `Up` and `Down` for the lines typed before). `Tab` and the keys of Vim then do nothing, the info line does not show the mode, and `Shift+Enter` is the same as `Enter`.

### Editing the line with Vim keys
With `set editmode vim`, the line you type has the modes of Vim (Beeline starts with `plain`, the editing keys alone). The line starts in Insert mode, where you type as usual, and `Esc` goes to Normal mode, where the keys of Vim move the cursor and change the text. `Enter` runs the line in any mode.

- In the window, the cursor fills the cell in Insert mode and in Normal mode by default. The setting `cursorbar` gives Insert mode a `thin` or `thick` bar, or an `underline`, a line under the character, and `cursorblink false` keeps the cursor from blinking
- The cursor is green in Insert mode and blue in Normal mode by default (settings `cursorinsert` and `cursornormal`; a preset can change the colors)
- The part selected in Visual mode is shown in reverse
- The mode is shown at the start of the info line, in colors: `INSERT` and `NORMAL` in the colors of the cursor, `VISUAL` and `V-LINE` yellow (with the info line on, see [Prompt and lists](#prompt-and-lists))

`help vim` lists the keys of Vim in short, `help keys` lists the keys of the line and the window and then the keys of Vim, and `help all` lists all the keys after the commands.

| Keys | What they do |
|---|---|
| `h`, `l`, `0`, `^`, `$` | Left, right, the start, the first char that is not a blank, the end |
| `w`, `b`, `e` (`W`, `B`, `E`) | The next word, the word before, the end of the word (`W` ...: words parted by blanks only) |
| `f`, `F`, `t`, `T` and a char; `;`, `,` | To the char, to the right or the left (`t`, `T`: next to the char); `;` again, `,` the other way |
| `i`, `a`, `I`, `A` | Insert mode: before the cursor, after it, at the start, at the end |
| `x`, `X`, `r`, `~` | Delete the char (`X`: the one before), replace it with the char typed next, switch the letter case |
| `d`, `c`, `y` and a motion | Delete, change (delete and Insert mode) or yank (copy): `dw`, `c$`, `yb`, `dt,`, `cw` (to the end of the word) |
| `dd`, `cc`, `yy`, `D`, `C`, `s`, `S` | The whole line; `D` and `C` to the end; `s` the char and Insert mode; `S` the whole line and Insert mode |
| `iw`, `aw`, `i"`, `a"`, `i(`, `a(` ... | After `d`, `c`, `y` or in Visual mode: the word (`aw`: with the blank after it), the text in quotes or brackets (`a"`: with them); also `'`, `` ` ``, `[`, `{`, `<`, `b` and `B` |
| `p`, `P` | Put what was taken last after the cursor, or before it: what `y` copied or `clip` copied (`$clip`), or what `d`, `c`, `x` or `s` took, whichever came last |
| `u`, `Ctrl+R` | Undo, redo (what was typed in Insert mode is one change, also before the first `Esc`). The changes are those of the line at the prompt: `undo` takes back what a command wrote |
| `o`, `O` | While you edit lines with `get` or `input`: a blank line below or above the line, to type in (see [Editing lines in place](#editing-lines-in-place)). `Shift+Enter` breaks the line at the cursor (see [Breaking a line](#breaking-a-line)) |
| `v`, `V` | Visual mode: select from the cursor (`viw` selects a word), or the whole line; then `d`, `c`, `y`, `p`, `r`, `~`, `u`, `U`, and `o` for the other end |
| `k`, `j` | The command typed before, and after it, as `Up` and `Down`. While you type lines with `input` or edit lines with `get`: the line above and below (see [Moving between the lines with k and j](#moving-between-the-lines-with-k-and-j)) |
| A number | The count: `3w`, `2dw`, `d3w`, `5x` |

- `Esc` in Normal mode drops a command not finished (`d` alone), ends Visual mode, and with nothing to drop empties the line, as `Esc` does without the keys of Vim, and goes to Insert mode (`u` in Normal mode brings it back). On a line of text (`input`, `a`, `i`, `c`, `get`) it asks before you leave the line: see [Leaving a line](#leaving-a-line)
- `Left`, `Right`, `Home`, `End`, `Backspace` and `Delete` work in Normal mode too (as `h`, `l`, `0`, `$`, `h` and `x`), and `Up` and `Down` as `k` and `j`. `Tab` completes in Insert mode only
- `y` also puts what it copies in `$clip`, as `clip` does, so there is one text copied for the line and the commands: `clip lines notes.md 4` and then `p` puts that line on the line you type (line breaks become blanks, as the line has one row), and what `y` copied can go in a command as `$clip`. What `d`, `c`, `x` and `s` take is kept apart, as in Vim, so deleting a letter never replaces `$clip`; `p` puts in what `d`, `c`, `x` or `s` took when that came after the last copy to `$clip`. `y` does not write the system clipboard: `clip` does that
- `Ctrl+V` pastes the system clipboard in any mode: in Normal mode the text goes in after the cursor, as with `a`, and you are in Insert mode, so pasted text is never taken for the keys of Vim. A line break in it ends the line, as in Insert mode
- It works at the prompt of `input`, `c` and `get` too, for the lines you type in, the lines `get` brings and the line `input -e` gives you to edit, and there `k` and `j` go up and down the lines (see [Moving between the lines with k and j](#moving-between-the-lines-with-k-and-j)). It edits a line, not a file as Vim does: there are no `:` commands, Vim macros (`q`) or marks, and `.` does not repeat a change
- `set editmode plain`, as Beeline starts, leaves out the keys of Vim: `Esc` empties the line, and there is no Normal mode

### Quotes in a text
A word or a text with blanks in it is written in double quotes: `rename "old notes.md" notes.md`, `lines todo.md 5-9 start "- [ ] "`. To put in a double quote itself, write it twice inside the quotes:

```
lines notes.md 1 remove """"                every " taken out of line 1
lines notes.md 1 replace """" ""            the same, with replace
lines notes.md 4 end """"                   a " at the end of line 4, no blank
replace notes.md "say ""hi""" "say hello"   say "hi" made say hello
```

- `""""` is one `"`: the outer two are the quotes, and the two in between are the quote. `""` alone is an empty text
- It works wherever a text is written in quotes: `lines`, `replace`, `word`, `reg`, and the search texts (`find -t`, `-t` of the lists)
- A text taken as typed, without quotes around the whole text, keeps a `"` as it is: `insert notes.md bottom She said "hi"`, `lines notes.md 4 end said "hi"`
- A `$name` in a text in quotes is put in before the quotes are read: a `""` in the value of a register is a quote then (`reg q a""b`, then `lines notes.md 4 end "$q"` puts in `a"b`)
- A path with a `"` in the name (Linux and macOS allow it) is written in quotes with the `"` doubled, and Beeline does so itself where it puts in a path: `Tab`, `$file` and `@`

### Commands typed without blanks
The commands that work on the lines of a file can also be typed without blanks between the parts after the name: `a%+6` is `a % +6`. Beeline puts in the blanks before it runs the command, so `Up` and `again` show the command with them.

| Typed | Read as | What it is |
|---|---|---|
| `a+6` | `a +6` | a line with `+` (line 6 of `$file`) |
| `a%+6` | `a % +6` | `%` (`$file`), then a line |
| `a-e` | `a -e` | an option of the command |
| `a-e@` | `a -e @` | an option, then `@` (the file and the line you are at) |
| `a-e%+12` | `a -e % +12` | an option, `$file`, a line |
| `i@` | `i @` | `@` |
| `peek%` | `peek %` | `$file` |
| `peek+120` | `peek +120` | a line |
| `peek-w%` | `peek -w %` | an option, then `$file` |
| `peek++` | `peek ++` | a step of the window (`+`, `++`, `-`, `--`) |
| `peek+=2` | `peek += 2` | `+=`, `-=` and `=` with a number |
| `words%+3` | `words % +3` | `$file`, then a line |
| `change%2-4` | `change % 2-4` | after a file (`%`, `@`, a `$name`), a line or lines without `+` |
| `c+12` | `c +12` | a line of `$file`, to type in place of |
| `change%+4-6` | `change % +4-6` | the lines 4 to 6, with `+` |
| `open$notes+3` | `open $notes +3` | a register, then a line |
| `g+12/some text` | `g +12 /some text` | a text to start at, after the line |

- The commands: `a`, `i`, `input`, `insert`, `blank`, `peek`, `print`, `open`, `file`, `line`, `words`, `word`, `change`, `c`, `retype`, `shift`, `shift!`, `lines`, `clip`, `get` and `g`. Not `delete`, `rename`, `move`, `copy`, `convert`, `replace`, `trim`, `format` and `tag`, which change files as a whole, and not `cd` and `ls`: there a name typed wrong would do something else
- The parts that can be joined: `@`, `%`, a `$name`, a line with `+` (`+12`, or the lines `+4-6`), an option the command takes (`-e`, `-w`, `-x`, `-n`, `-p`, `-s`), the steps `+`, `++`, `-` and `--`, and `+=`, `-=` and `=` with a number. After a file (`%`, `@` or a `$name`) also lines without `+`: `change%2-4`, `lines%4,7 upper`
- After the parts, `get`, `g` and `words`, and `a` and `input` with `-e`, take a text that starts with `/`: `g+12/would like`, `a-e+12/would like`, `words+3/storm`. `a-e/would` edits the line you are at (`a -e @ /would`). The text goes to the end of the line. `g/would` has no part before the text and is not read apart: type `g /would`. After a `$name` alone, `/` goes on with a path (`$dir/notes.md`), and nothing is read apart
- Only the first word is read this way. What comes after a blank is read as usual: `insert%+2 New line`, `shift%2 bottom`
- A number without `+` right after the command is not read apart: `a6` is a short program, `input +6` (see [Short programs](#short-programs)), and `a+6` is `a +6` (`+12` is always line 12). A letter after the command (`anotes.md`) or an option the command does not take (`open-x`) is not read apart either: the line is refused
- The blanks make no difference to what is done: `a%+6` and `a % +6` do the same

### Short programs
Many commands also have a letter, and letters can be typed together in one word, a short program: `o10p1l20` opens row 10 of the last list and prints lines 1 to 20. Beeline turns a program into the verbose commands it stands for (the commands written out by name: `open 10`, `print 1-20`), and runs them one after another, as if they were typed:

```
~/novel> ls
~/novel> o3p1l2                          open 3, then print 1-2
~/novel> c4 The ferry was late.          retype +4 The ferry was late.
~/novel> x6-7                            clip lines % 6-7 cut
~/novel> u                               undo
~/novel> explain o3x6-7                  shows what it runs, without running it
o3x6-7 runs:
  open 3
  clip lines % 6-7 cut
```

| Letter | Command | A number after it is |
|---|---|---|
| `o` | `open` | a row of the last list (`o10`, and `o10+5` at line 5) |
| `v` | `peek` | a row of the last list (`v3`, and `v3+5` from line 5) |
| `p` | `print` | a line or lines (`p12`, `p4-6`, `p4,7`, `p@`); `l` and a number: so many lines (`p1l20`). Right after `p`: `*` all lines, `^` the top, `:` the middle, `_` the bottom, `/text` the lines with the text. `l` goes after a line, not after a sign (`p^l20` is refused). A file after a blank: `p10-25 notes.md`, `p^ notes.md` |
| `r` | `recent` | |
| `d` | `ls` (also with options: `d -a`), and `cd` with a row (`d2`), a directory (`d notes`) or `-` | a row |
| `h` | `history` | |
| `f` | `find` | (the name after a blank: `f *.md`) |
| `a`, `i` | `input`, `input before` | a line: the line typed becomes that line (`a12 The ferry`), or goes before it (`i12`) |
| `c` | `retype` | a line or lines (`c4-6`) |
| `g` | `get` | a line or lines (`g20-37`) |
| `x` | `clip lines % ... cut` | a line or lines of `$file` (`x4-6`; not `@`) |
| `s` | `replace %` | (the old and the new text after a blank, in quotes when a text has blanks: `s teh the`, `s "in to" into`) |
| `e` | `buffer` | a row (`e3`) |
| `w` | `write` | |
| `u`, `U` | `undo`, `redo` | how many (`u3`) |
| `b` | `peek back` | a row of the saved windows (`b2`) |
| `.`, `+`, `++`, `-`, `--` | `peek`, and the window moved | |
| `.!` | `peek unmark`: the last peek again, without the marks of a search | |
| `pp` | `print again`: the lines printed last, again | |
| `+12:9`, `+12:9-20`, `+12:9-14:3` | `cursor 12:9`, `select 12:9-20`, `select 12:9-14:3` (`+.:9` on `$line`) | |
| `~`, `~x`, `~y`, `~p`, `~c`, `~! text` | `selection`, `selection cut`, `copy`, `paste`, `clear`, `put text` | |
| `~+3`, `~-2w`, `~<+1w`, `~+l` | `select grow end 3`, `select shrink end 2w`, `select grow start 1w`, `select grow end 1l` (`~>+3` is the same as `~+3`) | |
| `~$`, `~^`, `~^^`, `~_` | `select to end`, `select to start`, `select to top`, `select to bottom` | |
| `~w`, `~b`, `~e`, `~2e` | `select to word 1`, `select to back 1`, `select to wordend 1`, `select to wordend 2` (`~W`, `~B`, `~E`: with `-p`) | |
| `~/text`, `~/` | `select to /text`, `select to /` | |
| `*` | `cursor` | |
| `*12`, `*12:9`, `*12^`, `*12$`, `*.` | `cursor 12`, `cursor 12:9`, `cursor 12 start`, `cursor 12 end`, `cursor .` | |
| `*^^`, `*:`, `*_` | `cursor top`, `cursor middle`, `cursor bottom` | |
| `*^`, `*$` | `cursor start`, `cursor end` | |
| `*+3`, `*-2w`, `*+1W`, `*+l` | `cursor +3`, `cursor -2w`, `cursor +1W`, `cursor +1l` (no number: one) | |
| `*u`, `*d`, `*l`, `*r`, `*3d` | `cursor up 1`, `cursor down 1`, `cursor left 1`, `cursor right 1`, `cursor down 3` | |
| `*w`, `*b`, `*e`, `*W`, `*B`, `*E` | `cursor word 1`, `cursor back 1`, `cursor wordend 1`, and the same with `-p` | |
| `*/text`, `*?text`, `*/`, `*?` | `cursor /text`, `cursor ?text`, `cursor /`, `cursor ?` | |
| `*12/text`, `*./text` | `cursor 12/text`, `cursor ./text` | |
| `*! text`, `*20! text` | `cursor put text`, `cursor repeat 20 text` | |
| `*p`, `*\` | `cursor paste`, `cursor break` | |
| `^`, `_` | `peek top`, `peek bottom` | |
| `/text`, `/`, `?` | `peek / text`, and the next match or the one before (`peek /`, `peek ?`) | (the rest of the line) |
| `&` | `repeat` | (the text after a blank) |

- A letter with a blank after it is the short form (`a +6`, `p 4-6`); with the number right after the letter, the word is a program (`a6`, `p4-6`), which runs the same command
- A number ends at the next letter, and is what the letter takes: in `o10p1l20` the 10 is a row, the 1 a line and the 20 how many lines
- A text after the first blank goes with the last letter: `a12 The ferry was late.` After `p` it is a file: `p10-25 notes.md`. With `a`, `i` and `c` without a line, also after another letter (`o3c New text`), the text goes at the line you are at (`@`)
- A capital is another letter: `u` is `undo`, and `U` is `redo`. A command is typed in any letter case (`HELP`), but a letter alone as it is: `A2` is not the program `a2`
- A command comes first: `cd`, `ls`, `hist` and the other commands, typed alone or with a blank after the name, are never read as letters
- **A short program can clash with a command typed without the blank.** The name of a command and the number after it need a blank between them (`grab 1`, `cd 2`): written together, the word is no command, so Beeline reads the word as a short program, letter by letter. `grab1` typed for `grab 1` runs `get`, `recent`, `input` and `peek back 1` (the letters `g`, `r`, `a` and `b1`), and `get` brings `$line` to the prompt to edit. `cd2` runs `retype`, then `cd 2`. Type the verbose command with the blank, and when a command does something you did not expect, `explain grab1` shows what the word runs, without running it
- `/` takes the rest of the line as the text to find, so it comes last: `v3/storm` peeks row 3 at the first line with _storm_
- A sign right after `p` goes with `print`: `p^` prints the top of `$file`, and `p/storm` the lines with _storm_. After lines it is a separate step: `p4^` prints line 4, then shows the top of the file peeked last
- `+12` in a program is a line, not a step of the window: only `o` and `v` take it (`o3+12`), and `p1+` is refused. `p4++` prints line 4, then moves the window
- The letters `o`, `v`, `d`, `x`, `u`, `U` and `b` take the number after a blank too: `u 2` is `u2`, and `x 3-4` is `x3-4`. A letter that is also the short form of a command keeps the blank: `a 6` is `input 6`, the file in row 6 of the last list, and `a6` is line 6
- After a step that takes no text, a text is refused: `g4 extra` and `^ notes` run nothing, so a note typed at the prompt is never run. Lines are written first line first: `p3-1` and `p1-2-3` are refused
- A program has a number or a sign in it: a word of two or more letters alone (`dir`, `head`, `grep`) is no program, and is told as an unknown command, so a command of another program typed by habit edits nothing
- Each command of a program is a step of `undo`, and the first that fails, or that you answer no, stops the program: the rest is not run, and Beeline tells which. `Up` and `again` bring back the program as typed
- A register can hold a program, and typing the name of the register runs the program: after `reg op = o3p1l20`, `$op` opens row 3 and prints lines 1 to 20
- A program that cannot be read runs nothing, and Beeline tells where reading stopped: `o10y3` is told as an unknown command, with `Read as a short program: y is not a command letter (at 4)`
- `explain` (`exp`) shows the commands of a program without running them, and also of the other short ways to type a command: `explain hist -n` shows `history -n`, `explain +12 text` shows `insert $file +12 text`, `explain !!` shows `again 1`. `help` with a letter tells the command it runs (`help x`)

### Grammar of short programs
Beeline reads a short program by a few rules, a grammar. The grammar names the parts of what you type, so you can tell what each letter, number and sign does:

```
line     = program [ " " text ]
program  = step { step }
step     = verb [ address ] [ "+" number ] [ "l" number ]
         | "p" place
         | sign
address  = lines | "@"
lines    = number [ "-" number ] { "," number [ "-" number ] }
place    = "*" | "^" | ":" | "_" | "/" text
sign     = "." | "+" | "++" | "-" | "--" | "^" | "_" | "/" [ text ] | "?"
```

How to read the rules: `=` means "is made of", `|` means "or", a part in `[ ]` can be left out, a part in `{ }` can come any number of times, and what is in quotes is typed as it is written. A number is one or more digits.

| Part | What it is | Example |
|---|---|---|
| Line | Everything typed at the prompt: a program, and any text after the first blank | `a12 The ferry was late.` |
| Program | The first word of the line: one or more steps, typed without blanks | `o10p1l20` |
| Step | One command of the program. Each step becomes one verbose command, and runs as one | `o10` is `open 10`, `p1l20` is `print 1-20` |
| Verb | The letter that starts a step, and tells which command the step runs (see the table of [Short programs](#short-programs)) | `o` (`open`), `p` (`print`), `x` (`clip lines % ... cut`) |
| Address | The number right after the verb: what the step works on. The verb decides the kind: a row of the last list after `o`, `v`, `d`, `e` and `b`; one line of `$file` after `a` and `i`; a line or lines from-to after `c` and `g`, and also lines with commas after `x` and `p`; how many steps after `u` and `U`. `@` after `p` is the line you are at | `10` in `o10`, `4-6` in `x4-6`, `4,7` in `p4,7`, `3` in `u3` |
| `+` and a number | After `o` and `v`: the line to show the file at | `o10+5` opens row 10 at line 5 |
| Modifier | `l` and a number, after `p` and one line: how many lines, from that line | `p1l20` prints 20 lines from line 1 |
| Place | A sign right after `p`: the part of the file to print | `p*` all lines, `p^` the top, `p:` the middle, `p_` the bottom, `p/storm` the lines with _storm_ |
| Sign | A step without a letter: it moves the window of the file peeked, or searches it | `+`, `--`, `^`, `_`, `/storm`, `?` |
| Text | What comes after the first blank. It goes with the last step: a line to put in, a file after `p`, a name to find, or the old and the new text after `s` | `a12 The ferry`, `p^ notes.md`, `f *.md`, `s teh the` |

Some programs, read part by part:

| Typed | Steps | Runs |
|---|---|---|
| `o10p1l20` | `o10`: verb `o`, address 10 (a row). `p1l20`: verb `p`, address 1, modifier `l20` | `open 10`, then `print 1-20` |
| `v3_` | `v3`: verb `v`, address 3. `_`: a sign | `peek 3`, then `peek bottom` |
| `o3x4-6` | `o3`: verb `o`, address 3. `x4-6`: verb `x`, address 4-6 (lines) | `open 3`, then `clip lines % 4-6 cut` |
| `a12 The ferry was late.` | `a12`: verb `a`, address 12 (a line), and the text | `input +12 The ferry was late.` |
| `p^ notes.md` | `p^`: verb `p`, place `^`, and the text (a file) | `print notes.md top` |

The rules in [Short programs](#short-programs) tell more: where a number ends, which step takes the text, and what is refused.

## Line numbers
The commands that work on the lines of a file take line numbers in a few ways. A plain number is a line to work on; a `+` before it is a place in the file, or the first line of a range counted from there:

| Written | Means | Taken by |
|---|---|---|
| `12` | line 12 | `change`, `c`, `get`, `shift`, `lines`, `clip lines`, `words`, `word`, `print` |
| `4-6` | lines 4 to 6 | `change`, `c`, `get`, `shift`, `lines`, `clip lines`, `peek`, `print` |
| `4,7,9-10` | those lines, in the order of the file, each once | `change`, `shift`, `lines`, `clip lines`, `print` |
| `"Get pencils and paper"` | the one line with that text in it | `shift`, `lines`, `clip lines` |
| `+100 20` | 20 lines from line 100 | `peek`, `lines`, `clip lines` |
| `+`, `++`, `-`, `--` | the window of the last peek moved: 1 or 5 lines down, or up (as set) | `peek`, and alone on the line (`+` is `peek +`) |
| `+12` as a place | at line 12, before the line that is there | `insert`, `blank`, `input` (`a`, `i`), `shift` and `lines` (after the `>`); for `open`, the line the file is shown from |
| `+12 /text` | the text in line 12 | `words`, `get` (`g`), `input -e` (`a -e`) |
| `+12 text`, `+12! text`, `+4-6> text` ... | a command that starts with a line of `$file` | alone on the line (see [Commands that start with a line](#commands-that-start-with-a-line)) |

- The `+` marks a place where the word could also be something else: `top`, `bottom` or a heading (a heading can be named _12_), and in `open notes.md +12` the line to go to, as in other editors (`vim +12 notes.md`)
- Only `peek` takes a plain number as a count of lines to show: `peek notes.md 40` shows the first 40 lines, since `peek` only shows lines. Everywhere else `40` is line 40 (`blank 3` and `dup 3` are how many lines are put in)
- `change notes.md +12` is line 12 too: for `change` the `+` can be left out
- A range past the end stops at the last line, and the numbers are those of the file as it is, as `peek` shows them
- Without a file, write one line with `+`: `lines +12 upper`, `c +12`, `get +12`. A plain number would be a row of the last list (`print` and `line` take a line of `$file`: `p 12`, `line 3`). A range needs no `+`: `lines 4-6 upper`

| Typed | What it does |
|---|---|
| `lines notes.md 12 upper` | makes line 12 of `notes.md` upper case |
| `lines +12 upper` | makes line 12 of `$file` upper case |
| `lines 3 12 upper` | makes line 12 of the file in row 3 of the last list upper case |
| `+12 A new line` | puts in a new line 12 in `$file` |

## Files
Beeline works on files by these rules:

- A name with blanks in it is written in double quotes: `rename "old notes.md" notes.md`
- When you rename, move or delete the directory you are in (`rename . drafts`, `delete ..`), Beeline goes with it, or to the directory above it
- `hot remove` also removes a directory that is gone
- `copy` and `move` never overwrite a file or directory of the same name: Beeline says so and does nothing. A copy made in the same directory gets a new name (`plot-copy.md`)
- `delete` asks first, telling what would be deleted with a directory, and you type the answer in full (`Yes`) to go ahead. It goes to the trash (`trash` in the data directory: `data`, then `cd trash`), unless the setting `deletetotrash` is off. Something that cannot be moved to the trash is deleted for good only if you say so
- The files and directories Beeline uses (the data directory, the settings, the lists, the presets, the log) cannot be renamed, moved or deleted (see [Good to know](Guide-to-installation.md#good-to-know))
- The history, the hotlist, the tags and the windows of peek follow what is renamed or moved, and what is deleted is removed from the tags
- `find` searches the directory you are in and the directories below it. Hidden files are left out (as for `ls`), and at most 5000 files are found. Files and directories that cannot be read are counted below the rows: `(files that could not be read: 2)`
- `find plot` finds the names with _plot_ in them, `find *.md` the names that match (`*` and `?`), `find -t storm` the text files with _storm_ in a line (with the line), and `find *.md -t storm` both
- The text takes `*` and `?` too: `find -t storm*night` finds a line with _storm_ and then _night_, and `find -t st?rm` finds _storm_ and _starm_. A `*` is always a wildcard, also in `**` for bold, so such a search can find more lines
- `open` on a file found with `-t` shows it from that line, and `peek` shows the window around it
- A search that takes a moment shows how far it is: a search by name shows the files found so far (`search: 1200 files`), and a search by text first counts the files to read (`search: 4380 files`), then shows how many it has read (`search: 1200/4380`). The count is at the right of the line across the window, where the name of the last list is, or, with that line off (`set separator false`), at the start of the row of the prompt
- `Esc` (or `Ctrl+C`) stops the search: the files found so far are listed, with `(the search was stopped)` after them, also when `find` alone shows the search again. A search by text stopped before reading a file has found nothing yet
- A search by text lists at most 100000 files to read: past 100000 files Beeline says so, and a search in a subdirectory finds the rest
- Keys typed while a search runs are kept for the prompt
- `find -h` searches the directory you are in only, not the directories below it: `find -h *.md`, `find -h -t TODO`. It goes with the other options, and is kept with the search: `find` alone shows `-h` in front of what was searched for, and `find -r` searches again in the directory where it was searched, and not below it
- In a large tree the paths get long. `find -f storm` shows the folder and the name (`drafts/storm.md`), and `find -b storm` the name only (`storm.md`); a name that more rows have gets as many folders after it as tell the rows apart (`storm.md (part-1/drafts)`). The rows are the same with each option, so `open 2`, `info 2` (the full path, size and dates) and `path 2` (the full path copied) work on the same file. The options go before the name, in any order (`find -b -t storm`), and `-l` wins over the others. A name that starts with `-` is written in quotes (`find "-draft"`)

![ls with the date and the size of each file, and find with the date each chapter was last changed](docs/screenshots/shell-dates.png)

- `find -d` shows when each file was last changed, after the name, as `recent` shows when a file was changed. The dates are lined up after the names, and a folder has none (the date of a folder changes with the files in it); a link has the date of the file it points to. It goes with the other options (`find -b -d *.md`; after the full paths of `-l` the dates are not lined up). After a search by text the date comes after the line number, before the text of the line:

```
~/novel> find -d *.md
  1  plot.md                 2026-11-18 14:02
  2  chapters/01-harbour.md  2026-11-15 09:40
  3  chapters/02-storm.md    2026-11-18 20:31
~/novel> find -d -t storm
  1  chapters/02-storm.md:3  2026-11-18 20:31  The storm came at night.
```

- `find` alone shows the last search again: the same rows with the same numbers, the path from the directory that was searched, and a line above that tells what was searched for, where, and when (`Last search: -t storm in /home/anna/novel (14:02)`). No new search is made, so `find` alone is quick, and works from any directory: `open 2` and `info 2` take the rows again. A file deleted or moved since is marked `(missing)`. `find -b` and `find -f` show it with the names only, or the folder and the name, and `find -d` with the dates of the files as they are now, so you see what was changed since. The last search is kept while Beeline runs
- `find -r` searches again for the same name and text, in the directory where the last search was made, and shows what is there now (`Search again: storm in /home/anna/novel`). It is the last search then
- After `new`, `mkdir`, `rename`, `copy` and `move`, the new place is the last list: `open 1` opens it. `move` and `copy` take several rows too (`move 1-5 drafts`): see [Moving several files](#moving-several-files)

To duplicate a file, copy it to the directory it is in, `.`: the copy gets `-copy` in the name, and a second copy `-copy2`. A copy in another directory keeps the name:

```
~/notes> copy todo.md .
Copied to /home/anna/notes/todo-copy.md
~/notes> copy todo.md .
Copied to /home/anna/notes/todo-copy2.md
~/notes> copy todo.md drafts
Copied to /home/anna/notes/drafts/todo.md
~/notes> open 1
```

`open 1` opens the copy made last (it is the last list), and the copy is the newest of the latest files (`recent`), also after `rename`. `copy` takes a directory, not a new name: rename the copy afterwards (`rename todo-copy.md plan.md`).

### Moving several files
`move` and `copy` take several rows of the last list, given as for `tag add`: `1-5` (rows 1 to 5), `2,4,7`, or both (`1-3,7`):

```
~/novel> ls
  1  drafts/
  2  01-harbour.md
  3  02-storm.md
  4  03-night.md
~/novel> move 2-4 drafts
  /home/anna/novel/01-harbour.md
  /home/anna/novel/02-storm.md
  /home/anna/novel/03-night.md
Move: Move the 3 rows above to /home/anna/novel/drafts?
  Y Yes  N No*: y
Moved to /home/anna/novel/drafts/01-harbour.md
Moved to /home/anna/novel/drafts/02-storm.md
Moved to /home/anna/novel/drafts/03-night.md
Moved 3 of 3 to /home/anna/novel/drafts
```

- `move` shows the rows and asks first; `copy` does not ask, as it changes nothing that is there. In a script for `run` the question is answered no
- Beeline moves the rows one at a time, and tells each one. A row that cannot be moved (a name there already, a file of Beeline, a file that is gone, the directory itself) is told, and the rest go on. Nothing is written over
- The files moved are then the last list: `open 1` opens the first file moved
- When a file or directory here is named `1-5`, `move 1-5 drafts` moves that file, not rows 1 to 5

## Peeking into a file
![A chapter peeked at line 3, then read on with Enter, two lines at a time](docs/screenshots/shell-peek-enter.png)

`peek` shows the lines of a text file, numbered. It only reads: nothing is changed, and the file is not put in the latest files.

Three commands pick a file to work on (`$file`), and differ in what they do with `$line`, the line you are at:

| Command | Shows | The line you are at |
|---|---|---|
| `peek plot.md` | the lines from the top, or those you ask for | stays, when you already work on the file: a peek is a look. In another file it is the first line shown |
| `open plot.md +12` | the lines from line 12 | becomes line 12 |
| `open plot.md` | the lines from where you are in the file | stays, when you already work on the file |
| `open` | `$file` again, from where you are, also after other lists and in another directory | stays |
| `file plot.md 12` | nothing | becomes line 12 |

Near the end of the file, `open` also shows lines above the line, so the window is full. The line you are at is the same: in a file of 300 lines, `open plot.md +290` can show lines 276 to 300, and `$line` is 290. `peek plot.md +290` shows the lines from 290 only.

```
peek chapter-3.md                        the first lines, as many as fit
peek chapter-3.md 40                     the first 40 lines
peek chapter-3.md 10-12                  lines 10 to 12
peek chapter-3.md +20                    as many as fit, from line 20
peek chapter-3.md +20 3                  3 lines from line 20
peek 2                                   row 2 of the last list (ls, hist ...)
peek chapter-3.md +                      the window 1 line further down
+                                        the same, in the file peeked last
++                                       5 lines further down
-                                        1 line up (-- 5 lines up)
+ 20                                     20 lines down (- 20 up; ++ 3: 3 steps)
^, _                                     the top and the end of the file (a short program)
peek top                                 the window at the top of the file
peek middle                              around the middle
peek bottom                              at the end: the last lines
peek 75%                                 from three quarters into the file
peek all                                 the whole file; the window stays as it was
peek +120                                from line 120, in the file peeked last
peek chapter-3.md bottom                 the last lines of a file
.                                        the same window again, the file as now
peek chapter-3.md /storm                 at the first line with "storm" in it
/                                        the next line with it (? before)
```

The lines come between two markers, so a peek stands out from the commands and the other output around it: the name of the file above them, and where the lines are in the file below them. The marker also shows whether the file goes on past the lines:

| Marker | Where | What it tells |
|---|---|---|
| `->` | above the lines | the first line of the file is shown |
| `-^` | above the lines | the file has more lines above them |
| `<-` | below the lines | the last line of the file is shown |
| `-v` | below the lines | the file has more lines below them |

In the window the markers have colors, so the ends of a file stand out: `->` blue, `<-` red, and `-^` and `-v` yellow.

```
~/novel> peek chapter-3.md 10-12
-^ chapter-3.md
  10  The storm came in from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v lines 10-12 of 30
~/novel> +
-^ chapter-3.md
  11  Anna closed the shutters.
  12  Then the lights went out.
  13  Nobody spoke.
-v lines 11-13 of 30
~/novel> open 1
```

Use it as a window into the part of the file you are working on: peek, change, and `.` (or `peek` alone) shows the same lines again, as they are now:

```
~/novel> peek chapter-3.md 10-12
-^ chapter-3.md
  10  The storm came in from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v lines 10-12 of 30
~/novel> change chapter-3.md +11 Anna closed the shutters, one by one.
/home/anna/novel/chapter-3.md: line 11 changed
~/novel> .
-^ chapter-3.md
  10  The storm came in from the west.
  11  Anna closed the shutters, one by one.
  12  Then the lights went out.
-v lines 10-12 of 30
```

- `set markers false` leaves the markers out, and shows the lines alone. Where they are in the file is then written below them as `(lines 10-12 of 30)`, and left out when the lines reach the end of the file, except after `bottom`, a step, or a window moved to the end
- Without lines, `peek` shows as many as the window of Beeline has room for (the setting `peeklines`, `auto` by default), also from a line (`peek chapter-3.md +20`). The height is worked out at each peek, so it follows the size of the window and the font
- `set peeklines 15` makes a peek 15 rows high (1 to 1000), or as high as there is room for when that is less, and `set peeklines auto` fills the window again
- A peek counts rows on the screen: a long line that wraps takes several rows, and what there is no room for is cut, with `…` at the end. So a peek never goes past the window, and you can move around the file without a pause (`-- More --`). Only when a message leaves little room below it, as with `autopeek` in a low window, Beeline waits for a key, and the peek gets a page for itself. `+`, `-` and `Enter` move by lines, not by rows. At the end of the file the last line is shown whole, and so is a line found, unless the line alone takes more rows than there are: `peek chapter-3.md +40 1` shows all of line 40
- In the window a bar at the left of a peek tells where in the file you are: the bar is the whole file, and the thick part, in yellow, the lines shown. The thick part is at the top only when the first line is shown, and at the bottom only when the last line is. A whole file, `peek all` and a peek of fewer than three rows have no bar, and `set peekbar false` turns the bar off. It is drawn by the window only: `$peek`, `$out` and scripts get the lines without the bar
- Lines you give (`peek chapter-3.md 10-30`, `+100 30`) and `all` are shown whole, in pages when they are many. Shown again or moved (`.`, `+`), those lines get all the room there is in the window. In a script for `run` a peek counts lines, so `$peek` is the same in any window
- A plain number is how many lines to show, from the top (`peek chapter-3.md 40`), since `peek` only shows lines. With a `+` it is the line to start at (see [Line numbers](#line-numbers))
- `+`, `++`, `-` and `--` move the window of the last peek, with the same number of lines: 1 or 5 lines (the settings `peekstep` and `peekbigstep`), or as many steps as the number after the sign (`+ 20`). At the top and the end of the file the window stops
- Alone on the line, they go on in the file peeked last, also after other commands, so you can read, edit and read on. A file other than the one peeked last starts from the top (`peek other.md +` shows it from line 2)
- Enter on an empty line, right after a command that shows lines of a file (`peek`, `.`, `+`, `_`, `pb`, `/text`, `open`, `+12`, `..` after lines typed, `Enter` itself, or the peek of `autopeek` after a change), moves the window on, 2 lines (the setting `enterstep`), so you can read on in the file, and at the end says `The end of notes.md`. After any other command, Enter does nothing. `set peekenter false` turns it off. At the prompt only, not in a script for `run`
- `Shift+Enter` there moves the window up again, also 2 lines (`enterstep`), and at the top says `The top of notes.md`. With a command on the line, or with the setting `completion` off, `Shift+Enter` is the same as `Enter`. While you type or edit lines it breaks the line (see [Breaking a line](#breaking-a-line))
- `peek -w notes.md` shows the blank space of the lines: a space as `.`, a tab as `>` (with blanks up to the tab stop), other blank space (a no-break space) as `·`, and the end of a line as `$`. `Some text..$` has two blanks at the end, and `>   Indented` starts with a tab. A last line without a line break has no `$`
- Each mark takes the place of one character, so nothing moves. In the window the marks are gray, so a `.` of the text is told apart from a space
- `-w` is for that peek alone: `peek`, `.` and `+` show the plain text again, and `peek -w` alone shows the last peek with the marks. `$peek` keeps the lines as they are
- Without line numbers: `set peeknumbers false` shows the text of the lines alone, after two blanks, to read a text as it is. `peek -n` shows the numbers for one peek (`peek -n notes.md +120`, also with `-w`), and the next peek is without them again. It goes for `open` and what moves a peek too (`+`, `^`, `peek back`, `/text`), and the line found keeps the `>`. The lines that `change` and `c` show first, and those of `.p` while you type, keep the numbers: there the number is how you check that they are the right lines
- `peek += 1` makes the window of the last peek one line taller, `peek -= 5` five lines shorter, `peek = 20` makes it 20 lines high, and `peek =` as high as the setting `peeklines`. The first line stays, but at the end of the file the window starts earlier. A window has 1 to 1000 lines
- `+`, `-`, `/text` and `.` keep the height. It is for this window alone, while Beeline runs: the next file has the height of `peeklines`
- To come back later to a window with that height, keep it: `peek notes.md 43-57`, then `peek save intro`, and later `peek back intro` (see [Come back to a peek](#come-back-to-a-peek))
- `^` and `_` go to the top and the end, as short programs (see [Short programs](#short-programs)). A place alone after `peek` (`top`, `middle`, `bottom`, `all`, `50%`, `+`, `-`) is always a place in the file peeked last: a file with such a name is peeked as `peek ./bottom`
- `top`, `middle`, `bottom` and a percentage (`50%`, `0%` to `100%`) put the window of the last peek there, with the same number of lines (3 after `peek chapter-3.md 10-12`). After a file (`peek chapter-3.md bottom`) they put a window there in that file: the size of the last peek if it was of that file, otherwise as many as fit (the setting `peeklines`). `peek +120` alone goes to line 120 in the file peeked last; `+ 20` and `- 20` move the window 20 steps from where it is, and `++ 3` and `-- 3` 3 big steps. At the ends the window stops, as it does for `+` and `-`. `Tab` after `peek` completes `top`, `middle`, `bottom` and `all`
- `all` shows the whole file (`peek chapter-3.md all`, or `peek all` for the file peeked last), in pages when it is longer than the window. It is a look at the whole file, and the window stays as it was: after `peek chapter-3.md 40-42` and `peek all`, `.` shows lines 40 to 42 again, and `+` goes on to 41-43. In a file not peeked before, the window starts at the top, as high as `peeklines` makes it, so `+` goes on from line 2. `$peek` holds the whole file, and `open 1` opens it at the top. `autopeek` shows the window after a change, not the whole file

To find a place, search: the window goes to the first line with the text, with two lines above it, and the line found is marked with `>`. `/` goes on to the next match, and `?` back:

```
~/novel> peek chapter-3.md 1-5
...
~/novel> peek chapter-3.md /storm
-^ chapter-3.md
   8  The ferry was late.
   9  Maren stood at the rail.
> 10  The storm came in from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v match 1 of 3, lines 8-12 of 30
~/novel> /
-^ chapter-3.md
  18  The rain stopped at midnight.
  19  The harbour was quiet.
> 20  Only the storm lantern still burned.
  21  Maren went down.
  22  The door was open.
-v match 2 of 3, lines 18-22 of 30
```

- The text is part of a line, ignoring letter case, as for `find -t`: `*` and `?` work as there (`peek chapter-3.md /storm*night`), and the text is everything after the `/` (`peek notes.md /the storm came`). Without a file, `peek /storm` searches the file peeked last, and so does `/storm` alone. A text with `/` in it, or one that names a file or folder (`/and/or`, `/Users`), is taken as a path after `peek`: search for it with `/and/or` alone, or with a blank after the `/` (`peek / and/or`)
- `/` and `?` alone (`peek /` and `peek ?` in full) go to the next and the previous line with the last text searched, in the file peeked last. At the end they wrap around and say so: `(from the top again)`, `(from the end again)`
- The line found is `$line` (and the file `$file`, so together `@`): `c`, `words` or `insert @ text` work on the line found at once, and `g /` brings the line to the prompt with the cursor on the text (see [Editing a part of a long line](#editing-a-part-of-a-long-line)). `/` and `?` go on from `$line`: after `line 2`, or after work on another line, the next match is the one after that line
- In the window the line found has a bright `>`, and the other lines with the text a gray one, so you see what `/` goes to. The gray marks stay when you move the window (`+`, `++`, `.`, `autopeek`), and follow the text as it is now. They end when you search for something else, peek the file again (`peek chapter-3.md`) or peek another file, and `.!` (`peek unmark`) takes them off at once: it shows the same window again without the marks. `/` and `?` after it search again, and mark again. With `peeknumbers` false there is no room for the marks
- The text found is in the color of the bright `>`, each match in every line, so a word is easy to spot in a long line: the whole part a wildcard (`storm*night`) or a regular expression (`-x`) matched, over the colors of the kind of file, and also with `syntaxcolors` false. With `peek -w` the text stays gray, as the blank space is shown. Only the window adds these colors: `$out` and scripts get the `>` of the line found alone
- The window has the size of the last one in that file (as high as `peeklines` makes it for another file; a window of 1 or 2 lines starts at the line found). `open 1` opens the file at the line found, and `.`, `+` and `-` go on from the window. `/storm` alone, typed as a command, searches the file peeked last too
- A word starting with `/` that is a file or directory, or that has another `/` in it, is a path: `peek /home/anna/notes.md /storm` searches that file, and a mistyped path is reported as not found instead of being searched. A file other than the one searched last is searched from the top
- A row of `find -t` (a line found in a file) is peeked at that line: `find -t storm`, then `peek 2` shows the window around the line found, marked, as `open 2` opens it there. When the file was changed since, the line with the text nearest to it is marked

- `.` and `peek` alone show the window of the last peek again: the same file, the same first line and as many lines, read again. A window that reached past the end of the file is moved up, so it is full. It is the window you peeked, whatever the commands after it worked on (`$file` can be another file by then). A line put in above the window moves the text in the window down. Before the first peek, Beeline says there is nothing to show
- With the setting `autopeek` (off by default; `set autopeek true` turns it on), the window is shown again automatically after each command that changed the file (`insert`, `input`, `+12 text`, `word`, `lines`, `undo` ...). The first marker says so: `-> chapter-3.md (peek again)` (without the markers, `(peek again: chapter-3.md)` is written above the lines). A command that changed another file, or nothing, shows nothing more
- After a peek, `open 1` opens the file at the first line shown, and `$file` is the file. The lines shown are `$peek`: `insert plan.md bottom $peek` puts them in another file (see [Registers](#registers))
- Control characters of a file are shown as `?`, and a file that is not text (an image, a program) is not shown

### Colors and long lines in the window
Beeline shows the lines of a peek in colors by the kind of file: the headings, code and links of Markdown, the tags of HTML, the words, strings and comments of C#, Python, PowerShell, JavaScript, CSS and other languages. A line wider than the window is broken at a blank, and the rows after the first start under the text, not under the number:

```
~/novel> peek chapter-3.md 14-14
-^ chapter-3.md
  14  The storm had come in from the west long before
      anyone in the house was awake to hear it.
-v lines 14-14 of 30
```

- The window does both: the lines are the same as without them, so `$peek`, `clip` and a peek copied give the text of the file, not the rows
- The colors of a line can depend on the lines above it (a block of code, a comment over several lines): the file is read from the top for them, also when the peek starts further down
- `set syntaxcolors false` shows the lines without colors, and `set peekwrap false` lets a long line go on at the start of the next row (see [Window](Guide-to-settings-file.md#window))
- With `peek -w`, which shows the blank space, the marks (`.`, `>`, `·` and `$`) are gray and the text has no other colors, so a `.` of the text is told apart from a space

![A C# tool that counts the words of the chapters, peeked in the colors of C#: the keywords, strings, comments and the regular expression, in a window without a texture](docs/screenshots/shell-csharp.png)

![The HTML page of the book, peeked in the colors of HTML: the tags, the attributes with the values, and a comment](docs/screenshots/shell-html.png)

### Come back to a peek
![A window of chapter 1 kept with peek save, a window of chapter 2 kept as causeway, the end of chapter 1 peeked, and peek back showing the first window again; peek saved lists both](docs/screenshots/shell-peeks.png)

While you move around a file with `+`, `-` and `_`, `peek save` keeps the window you are at, and `peek back` brings you back to it:

```
peek chapter-3.md +40 10                    lines 40 to 49
peek save                                   keep this window
++                                          move around the file ...
peek back                                   lines 40 to 49 again
peek save storm                             keep a window under a name
peek back storm                             show it again
peek saved                                  the windows kept, numbered
peek back 2                                 the window of row 2
peek saved filter chapter-3                 a text in the name or the path
peek saved -t harbour                       a text in the lines, and the line found
peek save -d storm                          delete it (-d alone: the one unnamed)
```

- A window kept is the file, the first line and how many lines, never the text: `peek back` shows the lines as the file is now. Lines put in above the window move the text down, so `peek back` shows the same line numbers, not the same text
- After `peek back` the window is the last peek, so `+`, `.` and `_` go on from it
- `ps` is short for `peek save` and `pb` for `peek back`: `ps storm`, then `pb storm`; `pb` alone, `pb 2` and `ps -d storm` work as the long forms do, and `Tab` offers the names after `pb`
- With `pb` in the info line (`set infoline @ pb &`), the info line shows the window saved or brought back last: `pb storm`, or `pb (default)` for the window saved without a name
- `pb` alone brings back the window saved without a name, also after another window was saved or brought back: type the name to go to that window (`pb storm`)
- When no window is saved without a name, `pb` alone brings back the window saved or brought back last (the one `pb` shows in the info line): `ps storm`, then `pb`. Before there is one (after a start), it is the last row of `peek saved`

```
~/novel> peek plot.md +3 2
~/novel> ps                              @ plot.md:3 | pb (default) | & --
~/novel> peek plot.md +6 2
~/novel> ps storm                        @ plot.md:3 | pb storm | & --
~/novel> ^                               the top of the file
~/novel> pb                              lines 3-4: the window without a name
~/novel> pb storm                        lines 6-7 again
```

- `peek saved filter text` lists the windows kept with the text in the name or the path, letter case alike (`peek saved filter chapter-3`: those of that file); a pattern (`li*`, `ch?.md`) fits the name or the name of the file. `peek saved -t text` lists those with the text in the lines of the window, read from the file as it is now (not the rest of the file), with the first line found: `2  lights  chapter-3.md:43  the harbour lights`. `*` and `?` work as for `find -t`. Both can be given (`peek saved filter ch -t sea`), the rows keep the numbers of the whole list (`peek back 2`), and `Tab` after `peek saved` offers `filter` and `-t`
- A name starts with a letter, followed by letters, digits, `-` and `_` (a number is a row of `peek saved`). Saving under a name that is kept already replaces it, and `peek save` without a name replaces the window without a name
- The windows are kept in `peeks.txt` in the data directory, also when Beeline is closed, and they follow a file that is renamed or moved. A file deleted since is marked `(missing)` in `peek saved`, and `peek back` says it is not found
- `save`, `back`, `saved` and `recall` are taken as these words right after `peek`: a file with one of these names is peeked as `peek ./save`. `Tab` completes them, and the names after `peek back`

The window of the last peek is also kept when you leave Beeline (`exit`, or closing the window): the next start has it, so `.` shows it and `+` goes on from it, as `$file` is kept for the next start too. `forget` clears it, also for the next start.

### Back to where you opened the file
`open` and `peek` with a file keep the window they show, and `pr` (`peek recall`) brings you back to it after moving around the file, without `peek save`:

```
open chapter-3.md +40                       the window at line 40
_                                           the end of the file
/harbour                                    a search, and more moving
pr                                          the window at line 40 again
pr                                          back to the line found
```

- `pr` goes back to the window shown by the command that brought you to the file: `open`, `peek` with a file or a row (`peek 3`, `peek notes.md bottom`, `peek notes.md /storm`), `peek back`, and a row of `recent` or `find -t`. `open` in the same file with a line (`open +80`) starts again from there
- Moving the window keeps it: `+`, `-`, `_`, `^`, `/text`, `Enter`, `peek = 20`, `peek bottom`, and a peek shown again by `autopeek`
- `pr` again goes back to the window you left, so you can go between the two
- Beeline keeps one such window, for the file you are peeking. When you peek another file, `pr` goes back in that file, and the place you left in the file before is a row of `recent`. It is kept as lines, not as the text: in a file that got shorter the window is at the end. It follows a file renamed, and is not kept when Beeline ends
- `pr` is a look: `$line` stays where it was, as with `peek`

### Recent peeks
Beeline remembers where you were in the files you peeked or opened, without `peek save`. `recent` lists the nine latest peeks after the latest files, the newest first, and `open` with the number of a row brings you back:

```
~/novel> recent
  1  chapter-3.md  2026-12-01 14:02
  2  plot.md       2026-12-01 11:40
Peeks:
  3  plot.md       20-39
  4  notes.md      120-139
@ chapter-3.md:52   list: recent (4)
$nav 6   $grab 0   $split 2
~/novel> open 4
```

- `open 4` shows the window of row 4, and `$line` is the first line of the window. `peek 4` shows the window too, and keeps `$line` when the file is `$file` already. `open 4 +12` opens the file at line 12, and the other commands take the file of the row (`info 4`, `tag add 4 draft`)
- Each file has one row: the latest peek. Moving the window (`+`, `-`, `_`, `/text`) changes that row, so the list stays short however much you move around
- The file you are peeking is the first row of the peeks, at the window shown now, so you can bring it back from the list after other commands (`.` shows it too). `$buffer` and `$cmd` are never in the list
- A file can be in both parts: the row of the file opens the file, and the row of the peek shows the place you were reading
- Under the peeks, two lines tell where you are, useful when the line across and the info line are off (`set separator false`, `set infoline false`): the file and the line `@` is at, the last list as the line across shows it, and how many files `$nav`, `$grab` and `$split` hold. `recent -p`, `-t` and `filter` leave them out, and so does `hist`
- `recent -p` lists the peeks alone, numbered from 1: `open 1` is the file you are peeking, and `open 2` goes back to the file before this one. It takes `-l`, `-f` and `-n` too
- `recent -n` sorts the files and the peeks separately. `recent -s` shows the size of the files, `recent -t text` lists only files, and `recent > $files` keeps only the paths of the files (`recent -p > $files` those of the peeks)
- As with a saved peek, the lines are kept, not the text: in a file that got shorter, the window is at the end. A file deleted since is marked `(missing)`
- The recent peeks are kept in `peeks.txt` with the saved ones, also when Beeline is closed, and they follow a file that is renamed or moved. They are written when you peek another file and when you leave Beeline, not while you move around in a file. `forget` clears them

## Back and forward between files
Beeline keeps the files you work on in the order you worked on them, with the line you were at in each. `<` goes back to the file before, at that line, and `>` goes forward again, as the back and forward buttons of a browser do. To switch between two files, type `<` and `>`:

```
~/novel> open plot.md +12
~/novel> open chapters/02-storm.md +40
~/novel> <                             back to plot.md, at line 12
~/novel> >                             forward to 02-storm.md, at line 40
~/novel> nav
  1  02-storm.md:40  (you are here)
  2  plot.md:12
```

- A file is added each time a command makes another file `$file`: `open`, a peek of a file, `file`, `insert other.md ...`, `buffer` and `write new.md`. Directories are never added: `cd` and `ls` add nothing
- `<` and `>` are the short forms of `nav back` and `nav forward`. `<3` (or `< 3`) goes three files back, and `>2` two forward
- A step back or forward adds nothing. When you go back and then work on another file, the files you went back from are let go, and the file you work on is the newest
- `nav` lists the files, the newest first, each with the line you were at, and marks the file you are at. It is a numbered list: `open 2` opens row 2 at that line
- `$nav` holds the full paths, the newest first, one on each line: `$nav[1]` is the newest file and `$nav[2]` the one before it, so `diff $nav[2] $nav[1]` compares them and `open $nav[3]` goes there. Beeline sets `$nav`: `reg` does not change it
- A file that is gone is skipped, and Beeline tells how many were skipped. The list follows a file that is renamed or moved
- At most 50 files are kept: past 50, the oldest is let go. The list is kept in `nav.txt` in the data directory, so `<` goes back to the files of the day before too. With `startbuffer` on, the buffer you start in is in the list as `$buffer`
- At the oldest file `<` tells you there is no file before it, and at the newest `>` tells you there is none after it. `<3` with fewer files before you goes nowhere: it does not stop at the oldest
- In a script, a macro or a short program, each command that makes another file `$file` adds it, in the order they run, and `run` itself adds nothing: after `run tidy.txt`, `<` goes back through the files the script worked on
- `open 2` on a row of `nav` is working on a file, not a step: the file is added again as the newest, and the files ahead of you are let go. To go forward again, use `>`
- `forget` leaves the list as it is. To empty it, delete `nav.txt` in the data directory

## Two files at once
`split` shows two files one above the other, each in half the upper part of the window, so you can read one while you change the other. `split` alone shows the file you are at and the one you worked on before it (see [Back and forward between files](#back-and-forward-between-files)), each around the line you were at:

```
~/novel> open plot.md +3
~/novel> open chapter-3.md +4
~/novel> split
-> chapter-3.md  lines 1-5 of 5
  1  ## Chapter 3
  2  The wind rose after dark.
  3  Anna held the letter.
  4  She did not open it.
  5  Outside, the ferry horn sounded.
-> plot.md  lines 1-6 of 6
  1  # Plot
  2  Anna finds a letter in the attic.
  3  The storm comes that night.
  4  Marit reads the letter aloud.
  5  The ferry is cancelled.
  6  They wait for the morning.
```

`split` only shows: the file you are at stays `$file` and `@`, so the next change goes into it, and `split` again shows both files as they are now:

```
~/novel> +4> She waited.
  4  She did not open it. She waited.
/home/anna/novel/chapter-3.md: line 4 changed
~/novel> split
-> chapter-3.md  lines 1-5 of 5
  ...
  4  She did not open it. She waited.
  ...
```

| Typed | What it shows |
|---|---|
| `split` | The two files of the last `split` with files, again; else the file you are at, and the one you worked on before it, each around the line you were at |
| `split notes.md` | The file you are at, and `notes.md` under it |
| `split notes.md 4-40 plan.md +12` | Lines 4 to 40 of `notes.md`, and `plan.md` from line 12 |
| `split 2 5`, `split 2,5` | Rows 2 and 5 of the last list |
| `split % $nav[3]`, `split @ $nav[3]` | The file you are at, and the third file of `$nav` |

- After `split` with two files (`split 2,5`, `split notes.md plan.md`), `split` alone shows those two files again, as they are now, as long as you work on one of the two files or on the file you were at when you typed that `split`. Work on another file, and `split` alone shows that file and the file you worked on before it
- A file is shown at the lines given after it: a range (`4-40`) or a line to start from (`+12`). A file given without lines is shown around the line you were at in that file (`$line` for the file you are at, the line `nav` keeps for another file), or from the top
- Each file gets half the rows of the upper part, less a heading with the name and the lines shown. A heading wider than the window is cut to one row, with `…` at the end. A long line takes several rows, as in a peek, so fewer lines fit. Lines given that do not fit are cut at the end: `split notes.md 4-40` shows as many of them as there is room for
- A line that needs more rows than the half of the window has is cut, with `…` at the end, so the other file stays in view: `peek` shows the whole line
- `$split` holds the two files the last `split` showed, the upper first: `open $split[2]` opens the lower one. It follows a file renamed or moved, and is kept while Beeline runs. When one of the two files is deleted or gone (the buffer dropped, or made again for another kind of file), `$split` is emptied. A `split` that cannot show both files does not change `$split`
- The lines are in the colors of the kind of file, with the words `spell` found marked, as `print` shows them. `$file`, `@`, the last list and the last peek stay as they were
- In a script, and where there is no window, each file gets half the lines of the setting `peeklines`
- `split notes.md` before any file is open (no `$file` yet) is refused: open a file first. `split` alone needs a file you worked on before the one you are at

## Text and settings
`trim` removes the blank space (spaces and tabs) at the end of the lines of a file: `trim notes.md`. In a Markdown file (`.md`), two spaces or more at the end of a line of text followed by another line of text are a line break, and `trim` keeps them; `trim!` removes those too. The file is saved only when the text changed, keeping the line endings and byte order mark as they were, and Beeline reports it with the path of the file: `/home/anna/poems/poem.md: Lines trimmed: 3`, `Trimmed: 2, line breaks kept: 1 (trim! all)`, or `No blank space at line ends`.

- Only files in UTF-8 are changed: a file in another encoding (Windows-1252, say) is left as it is
- A file with more than one kind of line endings (some lines CRLF, some LF) is left as it is too: saving it would give every line the same kind. `insert`, `change`, `shift` and `lines` also leave such a file as it is, and never change the files Beeline uses
- A file changed by `trim` is saved at once; `undo` puts it back, while Beeline runs (see [Undo](#undo))

`insert` puts a line of text in a file, like jotting down a quick note: `insert todo.md bottom Get pencils and paper`, `insert notes.md top # Monday`, `insert 3 +12 A new line` (a row of the last list). In the file you work on, `+12 A new line` does the same (see [Commands that start with a line](#commands-that-start-with-a-line)).

- The text is all that follows the place, as you type it (blanks and quotes too), and is one line; `$clip` holding copied lines puts in those lines
- `+12` makes the text line 12, before the line that was there, and a line past the end puts the text after the last line
- The file keeps the line endings and any byte order mark, and is then the last list, at the line put in: `open 1` opens the file there
- As for `trim`, only a file in UTF-8 is changed, the files Beeline uses are not, and `undo` puts the file back
- `insert notes.md +12` without a text puts in a blank line; `insert notes.md +12 ""` puts in the two characters `""`, because `insert` takes all the text as typed. For several blank lines, use `blank`

`blank` puts in blank lines, to make room between paragraphs, or for text to come:

- `blank` puts in one after `$line`, and `blank 3` three. `blank +12 3` puts in three as line 12 of `$file`
- With a file and a place, as `insert`: `blank notes.md +12 3`, `blank notes.md bottom 2`
- `$line` is then the last blank line: after `blank 2`, `a` types a new paragraph below both blank lines, and `i` types between the two
- At most 500 at once, all one step of `undo`
- The blank lines get the line endings of the file, or those of the setting `newlineendings` when the file has no line break (see [Settings file](Guide-to-settings-file.md))
- To tidy up afterwards, `lines notes.md 1-200 squeeze` makes each run of blank lines one blank line (see [Text in lines](#text-in-lines))

`change` replaces lines of a file with a text: `change notes.md +12 A new line` (line 12), `change notes.md 12-15 One line instead` (lines 12 to 15 become one line). In the file you work on, `+12! A new line` does the same for line 12. `replace` replaces a text with another wherever the text is; `change` works on whole lines.

- The text is all that follows the lines, as you type it, and is one line (`$clip` holding copied lines: those lines)
- Without a text, the lines are deleted: `change notes.md 12-15` shows the lines, between the markers of `peek`, and asks first (No is selected: deleted lines are back only with `undo`, while Beeline runs)
- A range past the end stops at the last line
- As for `insert`, the file keeps the line endings and any byte order mark, only a file in UTF-8 is changed and not the files Beeline uses, and the file is then the last list at the place changed (`open 1`)

![A task put in the todo list with insert, two more with & and a new text, each below the one before, and the list peeked](docs/screenshots/shell-repeat.png)

`&` (`repeat` in full) runs the last `insert`, `change`, `retype`, `word`, `lines` or `cursor put` that ended with a text again, with a new text, so the file and the place need not be typed again:

```
insert $file +25 some text        line 25
& some other text                 line 26: after the line put in last
change notes.md 4-6 One line      lines 4 to 6 made one line, line 4
& Another line                    line 4 again, with the new text
word notes.md 12 3 replace grey   the third word of line 12
& silver                          the same word
lines todo.md 4-6 end (Friday)    the text at the end of lines 4 to 6
& (Monday)                        the same lines
```

- `insert` goes on after the line put in last, so the lines come in the order you type them. The others work on the same place again: `&` after `change` corrects the text you just wrote
- It takes `insert`, `change` and `c` with a text, `word` with `replace`, `before` or `after`, `lines` with `start`, `end`, `at` or `break`, and `cursor put` and `cursor repeat` (`*! text`, `*20! text`: at the cursor, which is after the text put in last unless the cursor was moved; with no cursor, `&` is refused and tells you to put the cursor again). `+12 text`, `+12! text`, `+12> text` and `+12< text` run as these commands, so `&` repeats them too. Not `replace` and `lines ... replace`, which take two texts, nor `lines` with `remove`, `unstart` or `unend`
- A command is kept for `&` only when it changed a file, with the full path of the file: `&` works on that file also after a `peek` of another file, or `cd`. A command that changed nothing (refused, or failed) leaves nothing for `&`, and neither does one of these commands without a text (an empty line put in, lines deleted, `word … replace` with no word, `c` with lines typed), so `&` never repeats an older command on another file. `cursor put` and `cursor repeat` are the exception: `&` puts the text at the cursor, in the file the cursor is in then, as long as the line of the cursor is unchanged. For the other commands, when the file has changed since the command `&` repeats (lines put in above it, an `undo`, another change), `&` is refused and says so, as the lines of the file can have moved: give the command again. `drop` and another file read into the buffer forget an `&` into the buffer
- The text is taken as in the command: `$date` is put in. `&` alone says which command it repeats
- Each `&` is one step of `undo`, and `again` and `Up` bring back `& ...` as typed. `forget` forgets what `&` repeats, and it is not kept when Beeline is left

`set` shows the settings as they are in the settings file (`settings.ini` in the data directory), under the same headings (General, Clipboard and paste bin, Prompt and lists, Typing, Peek, Window, Texture, Kept by Beeline), with the values in colors, and changes one: `set peeklines 30`, `set paging false`, `set language de`. The setting is read again at once, as Beeline reads it when it starts, and `set startdir ""` empties a setting. An invalid value is reported, and the setting stays as it was: `peekstep cannot be 0: it stays 1`. When settings are missing from the file, `set` writes the file whole first, so every setting can be shown and changed.

`reset` puts all the settings back to the defaults (`paging` on, `startdir` empty ...): your lists and files are kept, and the language stays as it is. It asks first, and only `y` (or `Yes`) goes ahead: `Enter` alone answers no. `reset` takes nothing after it: `set name value` changes one setting. The names and values are those of the settings file: [Settings file](Guide-to-settings-file.md) lists them all, with the defaults and what each does.

`reload` reads the settings file again after you have edited it in another program (or with the commands of Beeline after `protect off`: `data`, then `lines settings.ini ...`), and uses it as Beeline does when it starts: `Settings and registers read again`. An invalid value is reported (`paging cannot be often: it is true`), and the setting gets the default, as when Beeline starts. The language changes at once. The directory you are in, the last list and the commands typed before stay as they were. `reload` also reads the registers again.

### Presets
A preset keeps settings under a name. Three are built in, and change only the look of the window. Those you save have all the settings, so you can switch between two ways of working:

```
~/novel> preset
  1  classic  built in: the look Beeline starts with
  2  lush     built in: colors of ayu, a box as frame, larger text
  3  dusk     built in: colors of Tokyo Night, a line on top, Cascadia Mono
~/novel> preset lush
lush: 8 settings changed (preset back undoes it)
~/novel> preset save mine
Preset mine saved: 59 settings
```

| Look | Colors | Font | Frame | Texture | Cursor (Insert) |
|---|---|---|---|---|---|
| `classic` | classic | JetBrains Mono, 18 | that of the system | none | green |
| `lush` | ayu | JetBrains Mono, 20 | an orange box around the window | ocean (blue and teal), fading out over the whole width | green |
| `dusk` | tokyonight | Cascadia Mono, 18 | a blue line at the top | sunset (amber and magenta) | yellow |

- A look is the settings `font`, `fontsize`, `frame`, `framestyle`, `frametitle`, `colorscheme`, `cursornormal`, `cursorinsert`, `cursorbar`, and those of the texture (`lush` and `dusk` turn the texture on, and `classic` leaves it off, as Beeline starts). Loading a built-in look changes no other setting
- `preset mine` loads all the settings of a preset you saved, and `preset mine look` only the look. `monochrome` is not part of a look: a built-in look and `preset mine look` leave it as it is, and `preset mine` loads it with the other settings. `preset show mine` tells first what would change: `peekstep = 1 -> 4`
- `preset back` puts back what the last load changed, also the next day, and leaves other settings you have changed since. `preset back` again loads the preset again, so you can compare the two
- A number is a row of `preset`, whatever the last list is: `preset 2` works at any time, and `open 2` takes a row of the last list. `preset delete mine` deletes a preset you saved, after asking
- A preset has all the settings except `lastdir`, `lastfile` and `lastline`, which tell where you were. A setting that is missing from a preset stays as it is, and so does one whose value cannot be used (a directory that is not there): Beeline tells which. When the file of the paste bin cannot be used, `pastebin` and `pastebinappend` stay as they are too, so another file is not written over
- When a preset you saved changes a setting that can cost you something, Beeline shows it and asks first: `deletetotrash` off, fewer commands, undo steps or rows kept, or text copied going to a paste bin file
- The name is a letter first, then letters, digits, `-` and `_`. The presets are files in the folder `presets` of the data directory (`mine.ini`, with lines as in the settings file), so one can be copied to another computer. A name has at most 40 characters. The names of the built-in looks, the words of the command (`save`, `delete`, `show`, `back`, `look`) and the names Windows keeps for devices (`con`, `com1`) cannot be used

## Encodings and line endings
![An old letter in Windows-1252 refused by insert, converted to UTF-8 after a look at the lines outside ASCII, and the line endings made LF](docs/screenshots/shell-convert.png)

A text file is stored in an encoding (how the characters are written as bytes), with a kind of line endings, and sometimes with a byte order mark (BOM): three bytes (`EF BB BF`) at the very start that mark a file as UTF-8. UTF-8 does not need one, and most programs do without it. Some Windows programs add it (Notepad before 2019, Excel when it saves CSV) or want it, while a script that starts with `#!` does not run with one on Linux and macOS, and some tools read the three bytes as part of the first word or heading.

How Beeline reads and writes files:

- **Reading**: UTF-8, with or without a byte order mark; UTF-16 and UTF-32, by the byte order mark; anything else as Windows-1252 (which also reads ISO-8859-1). A byte order mark is not part of the text, so it is never seen as odd characters
- **Changing**: the commands that change text (`insert`, `input`, `change`, `lines`, `word`, `replace`, `shift`, `trim` ...) change files in UTF-8 with one kind of line endings only. A file in another encoding, or with mixed line endings, is refused, and Beeline names the `convert` command that makes the file one these commands can change
- **Saving**: a file is saved as it was: with a byte order mark if it had one, without one if it had none, and with the line endings it had (CRLF, LF). No command adds or takes away a byte order mark, or changes the line endings, by itself; only `convert` does, when you ask
- **New files** have no byte order mark, which is best for Markdown and Typst (Pandoc, Typst and Git all work without one), and the line endings of the setting `newlineendings` (see [Settings file](Guide-to-settings-file.md))
- **Beeline's own files** (the settings, the lists) are read with or without a byte order mark, so a file edited in Notepad works, and are written without a byte order mark. A file of commands is read the same way

`info notes.md` shows the encoding and the line endings with the other facts of a file (`UTF-8 (BOM)`, `CRLF`), and `convert notes.md` shows them alone. `convert` also changes them, as a separate step that you ask for:

```
convert notes.md              how it is stored: UTF-8 (BOM), CRLF
convert notes.md utf8         from UTF-16, UTF-32 or Windows-1252 to UTF-8
convert notes.md bom on       UTF-8 with a byte order mark
convert notes.md bom off      UTF-8 without one
convert notes.md lf           all the line endings LF (Linux, macOS)
convert notes.md crlf         all the line endings CRLF (Windows)
```

```
~/notes> convert old.md utf8
/home/anna/notes/old.md: Windows-1252, CRLF -> UTF-8, CRLF
  Lines with characters outside ASCII, as they will be written:
  3  Blåbærsyltetøy
Convert: Convert old.md?
  Y Yes  N No*: y
/home/anna/notes/old.md: now UTF-8, CRLF
```

- `convert` shows what would change, and asks first. No is first: `Enter` alone changes nothing
- **Check the lines before you answer** when converting to UTF-8. A file without a byte order mark that is not UTF-8 is read as Windows-1252, which is a guess: the lines with characters outside ASCII (`æøå`, `é`, `“ ”`) are shown as they will be written, so a wrong guess shows as odd characters, and you can answer no. A file with only ASCII characters is the same in every encoding
- `bom on`, `bom off`, `lf` and `crlf` take a file in UTF-8: `convert notes.md utf8` first for another. A file with mixed line endings (some CRLF, some LF) is made one kind by `lf` or `crlf`; converting it to UTF-8 makes it the kind most lines of the file have, and Beeline says so first
- A file converted to UTF-8 from UTF-16 or UTF-32 has no byte order mark: `bom on` adds one
- When the file is as asked already, Beeline says so (`Nothing to do: notes.md is UTF-8, LF`), and nothing is written
- `undo` puts the file back exactly as it was, bytes and all. The log gets the path, never the text, and the files Beeline uses are not converted (see [Good to know](Guide-to-installation.md#good-to-know))
- `Tab` completes `utf8`, `bom`, `lf` and `crlf` after the file, and `on` and `off` after `bom`

## Moving lines
`shift` moves lines to another place in the same file, as items are moved from _Todo_ to _Done_:

```
peek todo.md                                 the lines, numbered
shift todo.md 5 Done                         line 5 under the heading Done
shift todo.md 5-7 Done                       lines 5 to 7
shift todo.md 5,8,10-11 Done                 lines apart, in file order
shift todo.md "Get pencils and paper" Done   the line with that text in it
shift todo.md 5 Done+                        at the end of the section of Done
shift todo.md 12 +3                          before line 3
shift todo.md 12 top                         to the top (or bottom)
shift todo.md 12 up                          one line up
shift todo.md 12-14 down 3                   lines 12 to 14, three lines down
shift! todo.md "Get pencils and paper" Done  moved, and the task box ticked
```

- The numbers are those of the file as it is, as `peek` shows them
- A place that is not `top`, `bottom` or `+12` is a heading: `Done` is `## Done` (any level, ignoring letter case; `"## Done"` and `"Done today"` in quotes also do). The lines go right under the heading (after a blank line below it), so the newest come first; `Done+` puts them after the last line of the section, before the next heading of the same or a higher level. In a Typst file (`.typ`) the headings are `= Done`. Headings in a code block do not count
- A heading is named by the whole text first. When no heading has it, the one heading that starts with it is taken (`Done` for `##### Done herunder`), and `*` and `?` make a pattern that matches the whole heading (`"*herunder"`, `"Chap*"`, also `"Chap*+"` for the end of the section). When several headings start with it or match it, they are shown with the line numbers and nothing is moved: give more of the name, or the line (`+12`). A heading with `*` or `?` in it (`## What?`) is found by the whole text, as written
- `Tab` after the lines completes `top`, `bottom`, `up`, `down` and the headings of the file, also from a pattern (`*herunder` and `Tab`), and also when the file is a row (`shift 3 5 Do`) or `$file`
- A text in place of the lines finds the one line that has it (ignoring letter case). When several lines have it, they are shown with the line numbers and nothing is moved (give the line number); when none has it, Beeline says so; the same goes when no heading has the name, or two do (then the headings are shown)
- `shift!` also ticks any task boxes in the lines moved (`- [ ] Milk` to `- [x] Milk`, also in a numbered list), and unticks any that are ticked: `shift! todo.md Milk Done` when it is done, `shift! todo.md Milk Todo` to move it back. A box counts after a list marker (`-`, `*`, `+`, `1.`, `1)`), with a blank or a tab after the marker and after the box. A line without a box is moved as it is, and so is `[ ] text` without a marker
- The place cannot be in the lines moved (the heading moved, or `+5` with line 5 moved). Lines already at the place are left there
- `up` and `down` move the lines by one line, or by as many as given (`down 3`), and stop at the top and the bottom of the file. Lines given apart (`5,8`) are put together. A heading named _Up_ or _Down_ is written in quotes (`"Up"`)
- The lines moved are shown at the new place, and the file is then the last list there (`open 1`). As for `insert`, the file keeps the line endings and any byte order mark, only a file in UTF-8 is changed and not the files Beeline uses, and `undo` puts it back; a move loses nothing, so there is no question first

`lines` copies lines to another file, or moves them there with `cut` last. A copy can also go to another place of the same file, and `dup` copies lines right below them:

```
lines notes.md 4-6 > plan.md bottom          lines 4 to 6 copied to the end
lines notes.md 4-6 > notes.md Ideas          a copy under Ideas, in the same file
lines notes.md 12 dup                        line 12 copied right below it
lines notes.md 4-6 dup 3                     three copies of lines 4 to 6, below 6
lines notes.md +10 5 > plan.md top           5 lines from line 10, as peek
lines todo.md "Get pencils and paper" > done.md Done+ cut
                                             that line moved to the end of Done
```

- The lines are given as for `shift` (`4`, `4-6`, `4,7,9-10`, a text), or as `+10 5`: 5 lines from line 10. After the `>` come the other file and the place in it, as for `shift`: `top`, `bottom`, `+12`, a heading, or `Heading+`
- `copy` is the default, and can be written too. `cut` removes the lines from the first file after they are in the other: when something goes wrong, they are in both files, never in neither. The first file is not changed if it was changed by something else since it was read (the lines are then only copied, and Beeline says so). A heading named _Cut_ is written in quotes (`"Cut"`), as the place
- The lines put in are shown, and the other file is then the last list there (`open 1`). Both files keep the line endings and any byte order mark, only files in UTF-8 are changed and not the files Beeline uses, and nothing is asked: no line is lost. To move lines within one file, use `shift`
- `Tab` completes the other file after the `>`, then the headings of that file (also from a pattern, and of a row or `$file`), then `copy` and `cut`. A heading is found by the whole text, the start or a pattern, as for `shift`
- In the same file, `>` makes a copy at the place given; `cut` is refused there, as moving lines in a file is what `shift` does
- `dup` copies the lines to just below the last line given: one copy, or as many as given (`dup 3`, at most 500). Lines given apart (`4,7`) are copied as one block below the last line given, in the order of the file. The copies are shown, the file is the last list at the first copy, and `$line` is the last copy, so `lines @ dup` copies that line again. `undo` takes all the copies back in one step

### Moving a section
`shift -s` moves a whole section: a heading, with the text and the headings under it, up to the next heading of the same level or above. Chapters and scenes change places without counting lines:

```
shift -s notes.md Ideas up                   above the section before it
shift -s notes.md Ideas down 2               below the two sections after it
shift -s notes.md Ideas top                  to the top (or bottom, +12, a heading)
shift -s notes.md +40 up                     the section of the heading on line 40
```

- `up` and `down` pass whole sections of the same level under the same heading: a `##` section passes the `##` sections, never into the middle of one, and a `###` section stays under the `##` heading above it. At the first or the last section of that level, nothing is moved, and Beeline says so
- The heading is named as a place is (the whole name, the start, or a pattern; `Tab` completes it), or given by a line in the section: `+40` takes the section line 40 is in, so `shift -s @ up` moves the section of the line you work on
- Blank lines stay as they were: when the sections have a blank line between them, they have one after the move too, and the blank lines at the end of the file stay at the end (`bottom` puts the section before them)
- A place (`top`, `bottom`, `+12`, a heading) takes the section there, as lines go; it cannot be in the section itself
- The heading is shown at the new place, with how many lines the section has. `shift! -s` ticks any task boxes in the section, and `undo` takes a move back

## Text in lines
`lines` also changes the text in lines, keeping what is there: it puts a text at the start or end, takes it off again, replaces a text, joins lines into one, or breaks a line in two. The word after the lines says which:

```
lines todo.md 4 start Remember this:      "Remember this: This is some task"
lines todo.md 4 end (by Friday)           "This is some task (by Friday)"
lines todo.md 5-9 start "- [ ] "          lines 5 to 9 made task items
lines code.md 12 end ";"                  a ";" at the end, no blank before it
lines notes.md 48 end ", and more"        "Some text, and more": no blank
lines todo.md 4 unstart Remember this:    taken off again
lines todo.md 5-9 unstart "- [ ] "        the task boxes taken off
lines notes.md 5-9 replace draft final    "draft" in lines 5 to 9 made "final"
lines notes.md 5-9 replace " (draft)" ""  " (draft)" taken out of the lines
lines notes.md 5-9 remove " (draft)"      the same: remove takes a text out
lines notes.md 1 remove """"              every " taken out of line 1
lines notes.md 12 at 32 "really "         "really " put in before column 32
lines notes.md 1-200 squeeze              each run of blank lines made one
lines notes.md 4 join                     lines 4 and 5 made one line
lines notes.md 4-7 join                   lines 4 to 7 made one line
lines notes.md 12 break However,          "However," starts a new line 13
```

**`start` and `end` put a blank between the text and the line.** `lines notes.md 48 end , and more` gives _Some text , and more_. When the text must touch the line, as a comma or a full stop does, write it in quotes: `lines notes.md 48 end ", and more"` gives _Some text, and more_. The quotes also keep any blanks in them (`start "- [ ] "`).

Here a todo list is made into task items, given a date, changed and tidied again, one step at a time. Each step shows the lines it changed:

```
~/notes> peek todo.md
-> todo.md
  1  # Todo
  2
  3  Get pencils and paper
  4  Call Anna
  5  Write chapter 3 (draft)
<- lines 1-5 of 5
~/notes> lines todo.md 3-4 start "- [ ] "
  3  - [ ] Get pencils and paper
  4  - [ ] Call Anna
/home/anna/notes/todo.md: 2 lines changed
~/notes> lines todo.md 5 end (by Friday)
  5  Write chapter 3 (draft) (by Friday)
/home/anna/notes/todo.md: line 5 changed
~/notes> lines todo.md 5 replace "(draft)" "(final)"
  5  Write chapter 3 (final) (by Friday)
/home/anna/notes/todo.md: line 5 changed
~/notes> lines todo.md 5 unend (by Friday)
  5  Write chapter 3 (final)
/home/anna/notes/todo.md: line 5 changed
~/notes> lines todo.md 3 unstart "- [ ] "
  3  Get pencils and paper
/home/anna/notes/todo.md: line 3 changed
```

- The lines are given as for `shift` and the other forms of `lines`: `4`, `4-6`, `4,7,9-10`, `+10 5` (5 lines from line 10), or a text that finds one line (`lines todo.md "some task" start Note:`). Every line given is changed
- `start` and `end` put the text with a blank between it and the line. In quotes it is put as it is: no blank, or the blanks in the quotes (`"- [ ] "`). Among several lines, a blank line is left as it is; a blank line given alone (`lines notes.md 12 end text`, `+12> text`) gets the text, after any blanks in the line
- `start` and `end` change lines that are there: for a line past the end of `$file`, Beeline tells you how to put in a new line after the last (`e.md has 3 lines: +_ text puts it in after the last line`)
- `unstart` and `unend` take the text off the lines that start or end with it, with the blank `start` and `end` put there (in quotes: the text only), so they undo `start` and `end`. The other lines are left as they are
- `replace old new` replaces the text everywhere in the lines, with the letter case as typed (`draft`, not `Draft`). A text with blanks is written in quotes, and `""` is an empty text: what is replaced is removed
- `remove text` takes the text out everywhere in the lines, with the letter case as typed. The text is all that follows `remove`, as for `start`; in quotes it is taken as written, blanks too. A `"` is written `""""` in quotes (see [Quotes in a text](#quotes-in-a-text)), or alone: `lines notes.md 1 remove "`
- A text is found as whole characters: `remove e` leaves the e of é as it is, also when é is written as e and an accent. The same goes for `replace`, `unstart` and `unend`
- `at 32 text` puts the text in before column 32 of each line: the text then starts at column 32. The columns are counted from 1, and `words` shows the column each word starts at (`#9:32 want`). The text is put in as typed, with no blank added: write it in quotes to keep a blank at the start or the end of the text (`"really "`). A column one past the end of a line puts the text at the end. When a line has no such column (it is shorter), Beeline says which line, and no line is changed. A blank line is left as it is, as `start` and `end` leave it
- `squeeze` takes out the blank lines that follow another blank line, among the lines given: each run of blank lines becomes one, and the text and a single blank line stay. A line of only blanks counts as blank, and the first blank line of a run is kept as it is. Only lines given next to each other are a run (`4,5`, not `4,6`)
- `join` puts lines together into one line, as `J` in Vim does: one line given is joined with the line below it, and lines given (`4-7`) are joined into the first line. The blanks at the start of each line joined are taken off, and one blank is put between, but none after a line that is empty or ends in a blank; a blank line adds nothing. The lines must follow each other (`4,7` is refused), and the last line of the file alone has nothing to join. The line joined is shown, and it is `$line`, so `lines @ join` again joins the next line to it too
- `break text` breaks a line in two before the text, which then starts the new line below: `lines notes.md 12 break However,`. To break before a word by number, use `word ... break` (see [Words in a line](#words-in-a-line))
- The text of `break` is found with the letter case as typed, and a text in quotes is taken as written, blanks too. The text can be a part of a word (`break a` breaks _came_ before the _a_), so give a whole word, or a word and a blank before it (`" a "`)
- The line is broken at the first place of the text that has something before it: a text at the start of the line is passed over (alone, Beeline says `Nothing changed: ... is at the start of the lines`). The blanks at the break are taken off, and the new line gets the indent of the line broken
- Each line given that has the text is broken, and the other lines are left as they are. The lines broken are shown, and the new line is `$line`, so `lines @ break However,` breaks the rest again at the next _However,_
- `bullets`, `numbers` and `tasks` make the lines a Markdown list, and `unlist` takes the markers off again:

```
~/notes> lines shopping.md 1-5 numbers
  1  1. Milk
  2  2. Bread
  3    1. Rye
  5  3. Eggs
/home/anna/notes/shopping.md: 4 lines changed
~/notes> lines shopping.md 1-5 tasks
  1  - [ ] Milk
  ...
```

- When a line is a list item already, the marker is replaced, so `numbers` turns a list of bullets into a numbered list. Any task box stays, also with `bullets` and `numbers` (`1. [x] Milk`), and `tasks` puts an empty one (`- [ ]`) where there is none. An item with no text is the marker alone, or the marker and the box (`- [ ]`). A blank line is left as it is, and each line keeps the indent
- `numbers` counts each indent separately, as Markdown reads a list with items under items: 1, 2, 3 at the first indent, and 1, 2 under an item. `numbers 5` starts the first indent at 5, to go on from a list above. Markdown reads a number of at most 9 digits, so the count stops at 999999999
- `unlist` takes off any marker of a list (`-`, `*`, `+`, `1.`, `1)`) and any task box. A text that only looks like a marker is kept: `1.5 kg` and `-dash` are not items
- After the lines, `Tab` completes `start`, `end`, `unstart`, `unend`, `replace`, `remove`, `at`, `dup`, `sort`, `upper`, `lower`, `title`, `squeeze`, `join`, `break`, `bullets`, `numbers`, `tasks`, `unlist` and `>`, after `sort` it completes `-a` and `-d`, and after `replace` and `remove` `-x`. A `>` or one of these words later on is part of the text: `lines notes.md 3 start ">"` makes line 3 a quote
- `$name` and `$clip` put in the value: `lines todo.md 4 end $note`
- The lines changed are shown, and the file is then the last list, at the first line changed (`open 1`). When no line changes, nothing is written, and Beeline says so. As for `insert`, the file keeps the line endings and any byte order mark, only a file in UTF-8 is changed and not the files Beeline uses, and `undo` puts it back; nothing is asked, as no line is lost

![The three lines of a note on tides joined into one line with lines 3-5 join, and the note peeked again](docs/screenshots/shell-join.png)

## Replacing in a file
![replace -n showing the lines of a chapter it would change, the question answered with y, and undo taking it back](docs/screenshots/shell-replace.png)

`replace` replaces a text everywhere in a file: `replace chapter-3.md Maren Marit`. It shows the lines it changed, and how many it replaced in how many lines, and `undo` puts the file back as it was:

```
~/novel> replace chapter-3.md Maren Marit
-> chapter-3.md
   1  Marit stood at the rail.
  12  "Anna!" Marit called. Marit, at last.
-v 2 lines of 30
/home/anna/novel/chapter-3.md: 3 replaced, in 2 lines
~/novel> undo
Undone: replace chapter-3.md Maren Marit
```

| Command | What it does |
|---|---|
| `replace file\|n old new` | Replace the text everywhere in the file, with the letter case as typed |
| `replace -i file\|n old new` | The same in any letter case: `replace -i chapter-3.md maren Marit` replaces `Maren`, `MAREN` and `maren`. The new text is put in as typed |
| `replace -x file\|n pattern new` | Take the old text as a regular expression, and put in the groups of the pattern with `\1`, `\2` ... in the new text: `replace -x notes.md "(\d+)-(\d+)" "\1 to \2"` makes `4-6` `4 to 6`. See [Regular expressions](#regular-expressions) |
| `replace -n file\|n old new` | Show what would change (the lines as they would be, and how many would be replaced), then ask whether to replace them. No is first: `Enter` alone changes nothing |

- The text is exact text, not a pattern (with `-x` a regular expression), and a text with blanks is written in quotes: `replace notes.md "the storm" "the gale"`. `""` as the new text takes the old text out, and `""""` is a `"`: `replace notes.md """" ""` takes all the double quotes out of the file (see [Quotes in a text](#quotes-in-a-text))
- The file is given as a name, a row of the last list, `$file` or `@` (the file worked on). It is then the last list, at the first line changed: `open 1` opens it there, and `peek @` shows it
- The text is replaced in each line, from the left; what replaced it is not searched again. A text with a line break in it cannot be typed, so a text is never replaced across two lines
- At most as many lines are shown as the setting `peeklines` gives (15 with `auto`), then `(and 12 more lines)`. Above them, `->` tells that line 1 of the file was changed, and `-^` that it was not; below them, `<-` tells that the last line of the file was changed, and `-v` that it was not
- When the text is not in the file, Beeline says so (`No Maren in chapter-3.md`), and nothing is written. As with `change` and `lines`, only a file in UTF-8 is changed and not the files Beeline uses, the line endings and byte order mark are kept, and the log gets the path, never the texts
- Typed at the prompt, `replace -n` shows the lines and then asks; `y` replaces them as shown, and `Enter` alone (No) leaves the file as it is:

```
~/novel> replace -n chapter-3.md Maren Marit
-> chapter-3.md
   1  Marit stood at the rail.
  12  "Anna!" Marit called. Marit, at last.
-v 2 lines of 30
/home/anna/novel/chapter-3.md: 3 would be replaced, in 2 lines
Replace: Replace them in chapter-3.md?
  Y Yes  N No*: y
/home/anna/novel/chapter-3.md: 3 replaced, in 2 lines
```

- One `replace` is one step of `undo`, however many it replaced. Try a large replace with `-n` first: you see the lines, and `y` replaces them as shown. When the file was changed while the question waited (by another program), nothing is written, and Beeline asks you to run `replace` again
- `lines notes.md 5-9 replace old new` replaces in some lines only (see [Text in lines](#text-in-lines))

## Formatting HTML, CSS and XML
`format page.html` formats an HTML, CSS or XML file: the indents (two spaces for each level) and where the lines break, for the whole file. The text, the tags and the values stay as they are, and so does blank space that shows: in `<pre>` and `<textarea>`, in scripts and strings, and between words and inline elements (`<b>a</b> <i>b</i>`). Beeline asks first, and tells how many lines change (`Enter` answers yes: `undo` puts the file back):

```
~/site> format page.html
Format: 38 of 52 lines of page.html change: format it?
  The indents and line breaks change, and undo puts the file back
  Y Yes*  N No: y
/home/anna/site/page.html: formatted
```

- `format` alone formats `$file`, and `format 3` the file in row 3 of the last list
- The kind of file is taken from the name: `.html` and `.htm`, `.css`, and `.xml`, `.svg`, `.rss`, `.atom` and `.xhtml` (XML; an XHTML page with the namespace of XHTML is left as it is). Other files (Markdown, Typst, C# ...) are not formatted
- A file that cannot be formatted safely is left as it is, and Beeline says why, and on which line: a block that is never closed, a `<pre>` or a comment that is never closed, or XML that is not well-formed. A file already formatted is told so, and not written
- In XML, elements written next to each other with text alone in them (`<b>Bold</b><i>it</i>`) stay on one line, as they can be words of a sentence; in HTML, `<?php ... ?>` is kept as written
- In CSS a missing `;` at the end of a rule is put in, `;;` becomes `;`, and `<!--` and `-->` are left out: the rules mean the same
- Blank space that only a style makes show (`white-space: pre` on a `<div>`) is not known to `format`: such a part is formatted as any other
- The file is saved with the line endings and any byte order mark it had (a file without a line break gets those of the setting `newlineendings`), and `undo` puts it back. As for `trim`, only a file in UTF-8 is changed, and the files Beeline uses are not. A file changed in another program while the question is open is not written over: run `format` again

## Comparing files
`diff` compares two files line by line, and shows the lines that differ as `git diff` shows them (a unified diff). Nothing is changed:

```
~/novel> diff chapter-3.md drafts/chapter-3.md
--- chapter-3.md
+++ drafts/chapter-3.md
@@ -10,7 +10,8 @@
 The harbour was empty.
 Nobody came down to the boats.

-The storm came at night.
+The storm came late at night,
+and the lamps went out one by one.
 Anna woke at four.
 She lit the lamp.
 The wind had turned.
Changes: 1, lines added: 2, removed: 1
```

- `---` and `+++` name the two files: the first is the old one, and the second the new one. A file is named by the path from the directory you are in, or by the whole path when it is elsewhere, and the buffer as `$buffer`. A line with `-` in front is only in the first file, a line with `+` only in the second, and the lines with a blank in front are in both
- `@@ -10,7 +10,8 @@` starts each part: the part is lines 10 to 16 of the first file (7 lines), and lines 10 to 17 of the second (8 lines). Each part has the lines that differ, and three lines that are the same before and after them. Parts close together are one
- At the end Beeline tells how many changes there are, and how many lines were added and removed
- `diff -w a.md b.md` leaves blank space out of the lines, as `git diff -w` does: lines that differ only in blanks and tabs are the same (`if (x)` and `if(x)`). Below the diff Beeline writes `Blank space is not compared (-w)`, and files that differ only in blank space are told as `The files are the same, except for blank space`
- `diff` alone compares the file of the buffer with the buffer: what `write` would change in the file. The file is the first (`---`) and `$buffer` the second (`+++`). A buffer with no file yet is refused (`diff old.md new.md` compares two files), and so is a file that is gone (`write` makes it again). See [Buffer](#buffer)
- The files can be rows of the last list: after `ls drafts`, `diff 2 3` compares rows 2 and 3
- Two files that are alike are told as `The files are the same`. Line endings, encodings and a line break at the end of a file are not compared as lines: when they differ, Beeline names them below the diff (`Line endings: CRLF in a.md, LF in b.md`, `No line break at the end of b.md`). When only they differ, Beeline says `The lines are the same`, then names them
- In the window the lines are in the colors of a diff file: the names of the files, the parts, the lines removed and the lines added. Only the window adds the colors: `$out` and scripts get the text of the diff
- When more than 2000 lines differ (removed and added together), Beeline says `Too many differences to show (more than 2000 lines)` and shows nothing. Lines that are only added, or only removed, have no limit: `diff empty.md long.md` shows them all

## Regular expressions
![replace -x -n making the chapter titles of an outline bold with two groups, the question answered with y, and the outline peeked](docs/screenshots/shell-regex.png)

A regular expression is a pattern for text: `\d+` is one digit or more, `^#` a `#` at the start of a line. Without `-x`, Beeline takes a text as it is (a search can have the wildcards `*` and `?`), so `.`, `(` and `*` in a text are never a surprise. With `-x` the text is a regular expression:

```
find -x "^chapter-\d+\.md$"                   files as chapter-12.md
find -x -t "^- \[ \]"                         files with an open task box
peek -x /^#+\s                                the first heading (/ the next)
replace -x -n notes.md "\s+$" ""              blanks at line ends, then ask
replace -x notes.md "(\d+)-(\d+)" "\1 to \2"  "4-6" becomes "4 to 6"
lines notes.md 1-20 replace -x "^(\w+):" "**\1**:"
lines notes.md 1-50 remove -x " \(draft\)$"
```

What is most used:

| Pattern | Matches |
|---|---|
| `.` | Any character |
| `\d`, `\w`, `\s` | A digit, a letter or digit (or `_`), a blank |
| `*`, `+`, `?` | The character before: any number of times, once or more, or not at all |
| `^`, `$` | The start and the end of a line |
| `\b` | Where a word starts or ends: `\bstorm\b` is the word _storm_, not _storms_ |
| `[abc]`, `[^abc]`, `[a-z]` | One of the characters, one that is not, one in a range |
| `(...)`, `a\|b` | A group (`\1` in the new text of `replace -x`), one or the other |
| `\.`, `\(`, `\[`, `\\` | The character itself: a `\` before a character that has a meaning |

- A pattern is matched within one line: `^` and `$` are the start and the end of each line, and a match never spans two lines
- In searches (`find -x`, `peek -x`) the letter case does not matter, as in the other searches; `(?-i)` at the start of the pattern makes it matter. In `replace -x` and `lines ... -x` it matters, as for the text without `-x`; `replace -x -i` matches in any letter case
- In the new text of `replace -x` and `lines ... replace -x`, `\0` is what matched and `\1` to `\9` the groups of the pattern (`\10` is group 1 and a `0`), and `\\` is a `\`. A group the pattern does not have is refused before anything is written. Write a group as `\1`, never `$1`: `$1` and `$name` are values Beeline puts in before the command runs, and any other `$` in the new text stays as typed
- A pattern with blanks, or with `"`, is written in quotes (see [Quotes in a text](#quotes-in-a-text))
- `lines ... replace -x` and `remove -x` take no `-i`: put `(?i)` at the start of the pattern to match any letter case
- When a pattern is not a valid regular expression, Beeline says so before anything is done (`Not a regular expression: ...`, with the reason in English)
- A pattern that takes more than a second on a line is stopped: `peek -x` says at which line when no line is found, `find -x -t` leaves the file out and says how many files it left out, and a replace writes nothing and says at which line
- With `find -x` the whole name must match only when the pattern says so (`^...$`), as with any regular expression; `find -r` repeats a search made with `-x`, as a regular expression again, and `peek 3` of a row found by `find -x -t` marks the line the pattern matches
- `replace -x -n` shows what would change, and asks first: try a pattern on a file that way, and `undo` takes a replace back
- Beeline uses the regular expressions of .NET: the [full reference](https://learn.microsoft.com/dotnet/standard/base-types/regular-expression-language-quick-reference) has everything they can do

## Words in a line
![The words of a todo line numbered, and word 10 replaced with another word](docs/screenshots/shell-words.png)

`words` shows the words of one line, numbered, and `word` changes a word, or several, by number, without typing the line again:

```
~/novel> words notes.md 12
-> notes.md, line 12
  #1:1 This  #2:6 is  #3:9 a  #4:11 line  #5:16 of  #6:19 text  #7:25 that
  #8:30 I  #9:32 want  #10:37 to  #11:40 change  #12:48 with  #13:53 a
  #14:55 few  #15:59 commands
<- 15 words
~/novel> word notes.md 12 9 replace wish
  12  This is a line of text, that I wish to change, with a few commands...
/home/anna/novel/notes.md: line 12 changed
-> notes.md, line 12
  #1:1 This  #2:6 is  #3:9 a  #4:11 line  #5:16 of  #6:19 text  #7:25 that
  #8:30 I  #9:32 wish  #10:37 to  #11:40 change  #12:48 with  #13:53 a
  #14:55 few  #15:59 commands
<- 15 words
```

| Command | What it does |
|---|---|
| `word file line n replace text` | Put the text in place of the word: `word notes.md 12 9 replace wish` |
| `word file line n before text` | Put the text in front of the word, with a blank: `word notes.md 12 14 before handful of` |
| `word file line n after text` | Put the text after the word, with a blank: `word notes.md 12 6 after or two` |
| `word file line n delete` | Take the word out, with one of the blanks around it |
| `word file line n move before m`, `move after m` | Move the word in the line, before or after word _m_: `word notes.md 12 9 move before 6` |
| `word file line n upper`, `lower`, `title` | Make the word UPPERCASE, lowercase or Title Case (the first letter capital, the rest as it is: `NASA` stays `NASA`) |
| `word file line n break` | Break the line in two before the word, which starts the new line: `word notes.md 12 9 break` |

- A word is letters and digits, and a `'` or `-` between two letters belongs to the word (`don't`, `well-known`). Punctuation and the marks of Markdown are not part of a word, and stay where they are: `text,` replaced by `note` is `note,`, and `**bold**` made upper case is `**BOLD**`. A dash or a mark alone is not a word, and has no number: _Well - she said:_ has the words `Well`, `she` and `said`
- `delete` takes the word out with the marks around it that open and close each other (`**bold**`, `(see)` and `"why"` go whole). A mark that opens or closes something else stays (`(see chapter 3)` without `see` is `(chapter 3)`), and so does punctuation after the word (`the end.` without `end` is `the.`). One of the blanks around the word goes with it, and none is left at the start or the end of the line
- An accent belongs to the letter it is on, also when it is stored as a separate character, as in files from macOS
- Several words are given as `5-7`: `replace` puts the text in place of all those words, and `before` and `after` go in front of the first and after the last
- `move` takes the words out as `delete` does, with what is between them and any marks around them (`**bold**`), and puts them in before or after another word of the same line, with a blank, outside any marks around that word (`x **bold**`, not `**x bold**`). **All the numbers are those `words` showed before the move**, so you read them off one list: `word @ 9 move before 6` makes _a line of text, that I want to_ into _a line of want text, that I to_, and `word @ 6-7 move after 11` moves _text, that_ after _change_. Punctuation after the word given stays where it is: the words go right after the word, before a comma that follows it. Moving words before or after one of the words moved is refused, and the letter case is kept (`word ... lower` after it)
- The line is given as `12` or `+12`, and the file as a name, a row of the last list or `$file`. After `words`, `@` is the file and the line, so the next command can be `word @ 9 ...` (see [Working on one line](#working-on-one-line))
- In the window the numbers and columns (`#2:6`) have a color, so they stand apart from the words
- A phrase after the line finds words: `words notes.md 12 /want` colors the words with "want" in them (the color of the mark at a line found), and tells the numbers under the words: `<- 15 words, found: #9`. With wildcards the whole word must fit: `/ch*` is the words that start with "ch", `/c?t` is `cat` and `cut`. Several words are found next to each other: `/few com*` gives `found: #14-#15`. Letter case does not matter, and with `-p` the punctuation is part of the words
- `words /storm` takes the line you are at (`words @ /storm`), and `words /` the text you last searched for with `peek`: after `peek notes.md /storm`, the words of the line found, with those that were found in color. A `*` in a search of `peek` is anything in the line, so there the words it covers are found. Alone after `words`, a word with `/` first is a file when the word has another `/` in it, or names a file that is there: to look for such a text, give the line (`words @ /and/or`)
- The words come between two markers: `-> notes.md, line 12` above them, and `<- 15 words` below them (as for `peek`, `set markers false` leaves them out)
- The numbers have `#` before them (`#9:32 want`), so a word that is a number (`2`, `v1`) is not taken for the number of a word. `word` takes the numbers with `#` or without it: `word @ #9 replace wish`, `word @ #5-#7 delete` and `word @ 5-7 delete` are the same
- After the `:` is the column the word starts at, counted from 1 (a wide character, as in Chinese, is two columns, and a tab one column, though `peek` shows it up to the tab stop): `#9:32 want` starts at column 32. `lines notes.md 12 at 32 "really "` puts a text in there (see [Text in lines](#text-in-lines)). `word` also takes the number as shown, with the column: `word @ #9:32 replace wish`. A column given is checked: when the line has changed since `words` showed it, and word 9 starts at another column now, Beeline says so and changes nothing. Give `-p` to both `words` and the command after it, or to neither: see [Use -p on both, or on neither](#use--p-on-both-or-on-neither)
- After a change the line is shown, with the words numbered again, as the numbers after a word put in or taken out move
- `break` breaks the line in two before one word, which starts the new line below it. Marks that open before the word go with it to the new line (`**bold**`, `(see`), the blanks at the break are taken off, and the new line gets the indent of the line. Both lines are shown, and the words of the new line are numbered: it is then the line `@` points at, so `word @ 5 break` breaks it again. On word 1, `break` changes nothing (`Nothing changed: the line starts with that word`). To break before a text instead of a number, use `lines ... break text` (see [Text in lines](#text-in-lines))
- The text is all that follows `replace`, `before` or `after`, as typed; in quotes it is put in exactly as written. `$name` puts in a value
- `undo` takes a change back. A file Beeline uses, or one that is not UTF-8, is not changed, and the line endings and byte order mark of the file are kept, as with `lines`
- `lines notes.md 3-9 title` makes whole lines Title Case, as `upper` and `lower` do: the first letter of each word capital, the rest as it is. Code in backticks, the address of a link (`[text](address)`, `<address>`) and web addresses are left as they are

```
~/novel> word notes.md 12 6 break
  12  The storm came at night.
  13  However, nobody woke.
/home/anna/novel/notes.md: line 12 broken into lines 12 and 13
-> notes.md, line 13
  #1:1 However  #2:10 nobody  #3:17 woke
<- 3 words
```

![The words of a line of a note numbered, the line broken in two before word 9, and the note peeked](docs/screenshots/shell-break.png)

With `-p` before the file, a word is all between blanks, with the punctuation and the marks around it, so a change takes them too, without counting characters:

```
~/novel> words -p notes.md 12
-> notes.md, line 12
  #1:1 This  #2:6 is  #3:9 a  #4:11 line  #5:16 of  #6:19 text,  #7:25 that
  #8:30 I  #9:32 want  #10:37 to  #11:40 change,  #12:48 with  #13:53 a
  #14:55 few  #15:59 commands...
<- 15 words
~/novel> word -p notes.md 12 6 replace note:
~/novel> word -p notes.md 12 15 replace commands.
```

- `text,` becomes `note:` and `commands...` becomes `commands.`; without `-p` the comma and the dots stay
- `title` makes the first letter capital, after any marks: `**bold**` becomes `**Bold**`, and `"why?"` becomes `"Why?"`

### Moving words to another place
`word ... move` moves words in the same line. To move them to another line, another file or a new line, cut them with `clip words ... cut`, and put `$clip` in where they go:

```
clip words @ 2-3 cut          cut words 2 and 3 of the line ($clip)
word @ 5 after $clip          after word 5 of the line, numbered again
word plan.md 3 2 after $clip  or after word 2 of line 3 of another file
insert notes.md +20 $clip     or as a new line 20
```

- The cut copies what it takes out: the words, what is between them, and any pair of marks around them (`**`, `_`, quotes), so `**very** dark` goes whole, and comes back whole where `$clip` is put in
- After the cut, the line is shown with the words numbered again, so `word @ ...` takes the numbers as they are now
- Each step is a step of `undo`: `undo` after `word ... after $clip` takes the words out of the new place, and `undo` again puts them back where they were

### Use -p on both, or on neither
`words -p` and `words` can number the words of a line differently, so give `word` the same `-p` as `words`. A mark alone between blanks (`-`, `...`) is a word with `-p` only, and `a/b` is one word with `-p` but two without:

```
~/novel> words -p notes.md 4
-> notes.md, line 4
  #1:1 Well  #2:6 -  #3:8 she  #4:12 said:  #5:18 try  #6:22 a/b  #7:26 first.
<- 7 words
~/novel> words notes.md 4
-> notes.md, line 4
  #1:1 Well  #2:8 she  #3:12 said  #4:18 try  #5:22 a  #6:24 b  #7:26 first
<- 7 words
```

Word 6 is `a/b` with `-p`, and only `b` without it. So `word @ 6 upper` after `words -p` would change another word than the one you saw. Beeline catches this: when `word` counts a line another way than the last `words` of that line, and the numbers you give point at other words, nothing is changed:

```
~/novel> words -p notes.md 4
-> notes.md, line 4
  #1:1 Well  #2:6 -  #3:8 she  #4:12 said:  #5:18 try  #6:22 a/b  #7:26 first.
<- 7 words
~/novel> word @ 6 upper
words -p numbered line 4, and without -p the numbers differ: give -p to word too
~/novel> word -p @ 6 upper
   4  Well - she said: try A/B first.
/home/anna/novel/notes.md: line 4 changed
-> notes.md, line 4
  #1:1 Well  #2:6 -  #3:8 she  #4:12 said:  #5:18 try  #6:22 A/B  #7:26 first.
<- 7 words
```

- Where the numbers are the same words both ways (`Well` is word 1 either way), `word` does what it is told, with `-p` or without
- Only the line numbered last is checked: the line of the last `words`, or of the last change by `word`, also in a `run`. Other lines are not checked, and neither is this line once another command has changed the file (`insert`, `shift`, `undo` ...), as the line can have moved: run `words` (or `words -p`) again to see the numbers

## Spelling
`spell` checks the spelling of a file and lists the words that are not in the dictionary, numbered, with the first suggestions. You fix them one at a time at the prompt, by the number of the row:

```
~/novel> spell
  1  12 #5  teh  the, tea, ted
  2  31 #9  harbur  harbor, harbour, Harbor
  3  57 #2  nigth  night, ninth, nigh
3 misspelled words in chapter-3.md (en): spell 1 fixes row 1, spell -a goes through them
~/novel> spell 1
  12  The ferry was late, teh harbour empty
Spelling: teh in line 12
  1 the  2 tea  3 ted  4 tee  5 tel  6 ten  s skip*  a add: 1
  12  The ferry was late, the harbour empty
/home/anna/novel/chapter-3.md: line 12 changed
```

- `spell` checks `$file`, and `spell notes.md` another file. A row of the list is the line and the number of the word, as `words` numbers them (`12 #5`), so `word chapter-3.md 12 5 replace the` changes it too
- `spell 3` shows the line with the word in color, and asks: a number takes that suggestion, `a` adds the word to your word list, and `s` or `Enter` skips it. `spell 3 1` takes suggestion 1 without asking
- `spell -a` checks `$file` (`spell -a notes.md` another file) and asks about each word in turn, and `q` stops. Each word changed is saved right away, `undo` takes back all the changes of one `spell -a` together, and at the end Beeline tells how many words were changed, added and skipped
- A word typed with a curly apostrophe (`don’t`) keeps the apostrophe when a suggestion is taken
- In a file with very many words not in the dictionary, the list comes at once: after 2 seconds the rows are listed without suggestions, Beeline tells from which row, and `spell 40` shows them for row 40
- `spell add Anna` adds a word to your word list, so it is not listed again, and the rows with it are done. The list is in the folder `spell` of the data directory, for the first language of `spelllang` (`en.utf-8.add`), one word on each line, as Neovim keeps it: you can edit it by hand. A file named `add` or `off` is written `./add` or `./off`
- After `spell` the peeks of the file show the words not in the dictionary in red, underlined, also when you move the window. `spell off`, or a peek of another file, ends it
- A number after `spell` is a row of the list of `spell`, until another list is shown (`ls`, `find`, `recent`): then `spell 3` checks the file in row 3 of that list. `peek 3` and `open 3` go to the line of row 3 with the word marked, as for a row of `find -t`
- A word that has changed since the list (the file was edited) is not changed: run `spell` again to check the file as it is now. After `undo` the word is back, and the row can be fixed again
- What is checked: in Markdown, Typst, HTML, XML and plain text the text, but not code (`` `code` `` and blocks of code), web addresses, tags with the attributes, what is in `<script>` and `<style>`, and in Typst the functions with the arguments (`#set text(lang: "da")`); in code (C#, Python ...) the comments and the strings. Single letters, words with digits, and web and e-mail addresses are never checked

### Languages and spell files
`spell` uses the spell files of Vim and Neovim, in the folder `spell` of the data directory: `en.utf-8.spl` for English, `da.utf-8.spl` for Danish, and so on. Beeline does not come with them: copy them from Vim or Neovim (the folder `spell` of the Vim runtime, or of your Neovim configuration), or download them from the [Vim spell file archive](https://ftp.nluug.nl/pub/vim/runtime/spell/). Only UTF-8 files can be used.

- `spell da` checks in Danish, and `spell da,en` in Danish and English: a word is right when one of the languages has it. The languages are kept in the setting `spelllang` for the next time (`en` until you change it)
- `spell notes.md da` checks another file in Danish
- A language without a spell file is told, with the folder the file goes in and the address of the Vim spell file archive to copy it from

## Typing lines in
![The outline peeked, two lines typed in at the end with input and a line with a dot, and the outline peeked again](docs/screenshots/shell-input.png)

`input` puts in the lines you type, one after another. The prompt shows `$file` (the file the lines go in) and the number the next line gets. A line with only `.` ends `input`:

```
~/novel> peek notes.md +12 1
-^ notes.md
  12  The ferry was late.
-v lines 12-12 of 40
~/novel> input
$file:13> Maren waited at the rail.
$file:14> The island came out of the rain.
$file:15>
$file:16> .
/home/anna/novel/notes.md: lines 13-15 put in
```

- `input` alone puts the lines in after `$line`, as `insert @` puts a line (see [Working on one line](#working-on-one-line)). In a file or buffer with no lines they go at the top, as `input top` puts them
- A peek of the file you work on leaves `$line` where it was. To go on after line 12 in any case, use `line 12` first, or `input notes.md +13`
- A file can be given, with a place: `input notes.md top`, `input notes.md +12`, `input notes.md bottom`. Without a place, the lines go at the bottom: `input notes.md`
- `input top` and `input bottom` are the top and the bottom of `$file` (unless a file of that name is in the directory)
- `input +12` starts at line 12 of `$file`, the file you are working on: the lines go in as line 12, 13 ..., and the line that was 12 goes down below them. Past the end of the file they go at the bottom. `a +12` and `i +12` do the same. `+12` makes the first line typed line 12, for `a` and `i` alike: to go on after line 12, use `a +13`, or `line 12` and then `a`
- `a` is short for `input`, and `i` is short for `input before`: `i` puts the lines in before `$line`, and the line you are at moves down below them. `a` and `i` also take a file and a place, as `input` does (`i notes.md +12`). With a file and no place, `a` puts the lines at the bottom, as `input` does, and `i` at the top, before the first line (`i notes.md`)
- A text after the place is the first line, put at the prompt to change before `Enter` puts it in: `a +12 The ferry was late.` starts with `$file:12> The ferry was late.`, and `Ctrl+C` clears it. `a @ text`, `i @ text`, `a bottom text` and `input notes.md +12 text` work the same way
- Give the place before the text: without one, the first word is read as a file. The values of any `$name` in the text are put in, as in `insert`
- In a script for `run`, and when the command is pasted, the text is put in as the first line, and the lines after the command follow, up to the `.`
- `input -e` takes no first text: it brings the line that is in the file (a word that starts with `/` is a text to find in the line, see [Editing a part of a long line](#editing-a-part-of-a-long-line))
- The prompt always shows `$file`, never the name of the file, so it stays short: `input other.md` makes `other.md` the `$file` at once, and `echo $file` tells the path
- Each line is written when you press `Enter`, so nothing is lost when the window is closed. All the lines of one `input` are one step of `undo`. If the file is changed meanwhile (by another program) or deleted, the line is not put in and `input` stops, so nothing is written over
- The lines go in as you type them: blanks, quotes and `$5` stay as they are (`$date` stays `$date`: no value is put in), and an empty line is a blank line. They are not kept with the commands typed (`Up`, `again`, `commandhistory.txt`), nor written to the log
- A line with only `..` ends `input` as `.` does, and shows the lines you typed, as a peek with those lines in the middle. Near the top or the end of the file the window stops there, and when the lines do not all fit, the last ones are shown
- After `..` the window is the last peek, so `.`, `+`, `Enter` (down) and `Shift+Enter` (up) go on from it, also in a file you had not peeked before. `$line` is the last line typed (after `get`, the first line edited)
- `..` works in `c`, `get` and `input -e` too. Only typed: in a script for `run`, and in text you paste, `..` is a line of text. To type a line of only `..`, use `insert @ ..`
- A line with only `.` ends `input` (blanks after it too; a line that starts with a blank, ` .`, is put in), and so does `Ctrl+D` on an empty line. `Ctrl+C` drops the line you are typing, and you go on with the next one. A line of only `.` cannot be put in this way: use `insert` for it
- `Up` does nothing while you type a line, as the lines are text, not commands. With the keys of Vim, `k` and `j` in Normal mode (`Esc`) go up and down the lines you typed instead: see [Moving between the lines with k and j](#moving-between-the-lines-with-k-and-j)
- `Tab` puts in a tab, shown up to the next tab stop, 4 columns apart (the setting `tabspaces`, 1 to 8: `set tabspaces 2`). When you press `Enter`, the tabs you typed or pasted are made blanks up to those tab stops, so the file gets the line as you saw it, with blanks, not tab characters. A line taken back to edit (`input -e`, `.e`) keeps the tabs it had: only the part you changed gets blanks, so a file indented with tabs (a Makefile) keeps them. Lines of a script for `run` are put in as they are, tabs too
- A tab typed or pasted at the prompt always becomes blanks. To put a tab character in a new line, give the line in a script for `run`
- A tab that is in a file is shown up to the next tab stop, counted from the start of the line, in `peek` and the other lines shown
- When `input` ends, Beeline tells how many lines were put in. `$line` is the last line put in, so another `input` goes on after it, and the file is the last list at the first line put in (`open 1`)
- In a script for `run`, `input` takes the lines after it, up to the line with `.`: a block of text put in a file in one go. The words given to `run` are not put in these lines: `$1` and `$*` in them stay as they are
- If `input` is refused in a script (the file is missing, or the place is not `top`, `bottom` or `+12`), or stops halfway (the file was changed meanwhile, or could not be written), `run` stops there and says so: no line of the text is run as a command, and nothing after it is run
- As for `insert`, the file keeps the line endings and any byte order mark, only a file in UTF-8 is changed, and the files Beeline uses are refused

### Editing a line, then typing on
![The outline peeked, line 4 put at the prompt with input -e and given more text, a line typed below it, and the outline peeked again](docs/screenshots/shell-edit-line.png)

`input -e` puts a line that is in the file at the prompt, with the text, so you can change it, and then goes on as `input` does: the lines you type go in below it, and the lines after them move down.

```
~/novel> input -e notes.md +12
$file:12> The ferry was late, as always.
$file:13> Maren waited at the rail.
$file:14> .
/home/anna/novel/notes.md: line 12 changed
/home/anna/novel/notes.md: line 13 put in
```

- `input -e` alone takes `$line`, and `input -e +12` line 12 of `$file`. A file and a line can be given: `input -e notes.md +12`, and `top` and `bottom` take the first and the last line. A file alone takes the last line, as `input notes.md` goes on at the bottom: `input -e notes.md` edits the last line and then types on below it. `input -e top` and `input -e bottom` alone take the first and the last line of `$file`
- The line comes with the line number in the prompt, and the cursor at the end. `Enter` writes it in place of the old line (nothing is written when it is the same), and `Ctrl+C` leaves it as it was. Then you type the next lines
- In a long line, give a text to start at: `input -e +12 /storm` (or `a-e+12/storm`) puts the cursor on _storm_, in the middle of the row, with the text around it in view. See [Editing a part of a long line](#editing-a-part-of-a-long-line)
- To end at once, press `Ctrl+C` and then type `.`: a `.` typed after the text of the line is part of the line
- The dot commands work as in any `input`: `.e` and `.u` bring back the last line typed, or the line edited when no line was typed after it (or all were deleted), and `.d` deletes only the lines typed, not the line that was there before. `a -e` works as `input -e` (`a` is `input`), and `Tab` offers `-e` after both; `i -e` is refused: `i` puts lines in before a line, and after `-e` the lines typed go in below the line edited. `undo` takes back the change and the lines in one step
- At the prompt only: in a script for `run` it is refused, and the script stops there. Use `change notes.md +12 New text` and then `input` in the script instead. Without line editing (`set completion false`), the line is shown as a line of output: type it again, or press `Enter` alone to keep it

### Editing lines in place
`get` (`g` for short) brings lines of a file to the prompt one by one, with the text, so you change them where they are: the lines of a paragraph, a list, a part of a chapter. `Enter` writes the line and brings the next, and after the last line `get` ends and tells which lines changed.

```
~/novel> g 20-22
$file:20> The ferry was late
$file:21> Maren waited at the rail.
$file:22> The island came out of the rain.
/home/anna/novel/notes.md: lines 20-22 changed
```

Line 20 came as `The ferry was laet` and was fixed before `Enter`; `Enter` on lines 21 and 22 left them as they were.

- `get 20-37` takes lines 20 to 37 of `$file`, the file the info line shows after `@`, and `get notes.md 20-37` those of another file (or a row of the last list: `get 3 20-37`). `get +20` is one line, and `get` alone is `$line`, the line of `@`. A number alone (`get 20`) is refused, as it could be a row of the last list: a line is given with `+`
- `get` typed without blanks works too: `g+20`, `g+20-37`, `g%20-37` (see [Commands typed without blanks](#commands-typed-without-blanks))
- `Enter` on a line left as it was writes nothing. A line of only `.` ends `get` at once, with the line as it was (clear the line first, with `Ctrl+U`, or with `cc` in Normal mode, as a `.` typed after the text is part of the line), and so does `Ctrl+C`. The lines already changed stay changed
- With the keys of Vim, `k` and `j` in Normal mode go up and down the lines, and keep the line you leave as you changed it, as in `input` (see [Moving between the lines with k and j](#moving-between-the-lines-with-k-and-j)). `j` at the last line stays there and says so, so you stay in the edit: `Enter` there (or `.`) ends `get`
- `o` in Normal mode puts in a blank line below the line, and `O` above it, and you type in it at once (in Insert mode). The line you leave is kept as changed. The blank line becomes one of the lines of `get`, so `Enter` goes on to the next line. To leave a blank line empty, press `Enter` on it
- `undo` takes back the whole `get` in one step
- At the prompt only: in a script for `run`, `get` is refused. There, use `change notes.md +20 New text`
- `get` takes only lines that are there. To type new lines after them, give the place: after `get 20-22`, `a +23` goes on below line 22 (`$line` is the first of the lines edited, so `a` alone would go on below that one)
- `get $out` brings the lines the last command wrote (`$out`) to the prompt the same way, to take from them: a path in a message, a row of a list, a line of `help`. Nothing is written. With the keys of Vim, `k` and `j` go up and down the lines, and `y` copies a part to `$clip` (`yiw`, `y$`), for the key `p` in Normal mode at the prompt afterwards. `Enter` ends it with the line at the prompt, as it is then, to edit and run; `Ctrl+C`, or `Esc` in Normal mode and then `y`, ends it with nothing there. `get $out +30` starts at line 30, and `get $out 3-5` takes lines 3 to 5. At the prompt only: in a script for `run`, use `$out[3]`

### Editing a part of a long line
A line wider than the window is shown in part, and `input -e` and `get` start at the end. To go right to the words you want to change, give a text after the line:

```
get +12 /would                       line 12, with the cursor on "would"
g+12/would                           the same, shorter
a-e+12/would                         the same, then type lines below it
g /would                             the line you are at
```

```
~/novel> g+12/would
$file:12> example text that I would like to edit a
```

- The row shows the part of the line around the text. The rest of the line is still there: move the cursor (`Left`, `Right`, `w`, `b`) to see it. `Enter` writes the whole line
- The text is found as `words` finds it: a part of a word, several words (`g+12/would like`), or with wildcards the whole word (`/ed*`). Letter case does not matter. The first place is taken, and the cursor is at the start of the word. A text with punctuation (`/part of,`) is found too, with the cursor where the text starts
- `/` alone is the text you searched for last with `peek`: after `peek notes.md /storm`, `g /` edits the line found, at the word
- A text that is not in the line is told, and no line is brought. It goes with one line: `g 12-15 /text` is refused
- In another file, `get` takes the line too: `get notes.md +12 /would`. `input -e notes.md /would` takes the last line of the file
- A word with `/` first can also be a file: one that is there, or one with a line after it (`get /home/anna/plan.md 12`). After `input -e`, so is a word with another `/` in it. To look for such a text, give the line: `g+12/and/or`, `a-e+12/and/or`
- You start in Insert mode, so what you type goes in before the text. To change a word with the keys of Vim, press `Esc`, then `l` (as `Esc` moves the cursor one character left, except at the start of the line), and then `cw`

### Breaking a line
`Shift+Enter` breaks the line you type or edit in two at the cursor. It works in `input`, `a`, `i`, `c` and `get`, for a new line and for one brought to the prompt:

```
~/novel> g +20
$file:20> The ferry was late. Maren waited.
```

With the cursor on the _M_, `Shift+Enter` gives:

```
$file:20> The ferry was late.
$file:21> Maren waited.
```

- Both lines are written, and the second one is at the prompt with the cursor at the start, to type in or to break again. `Enter` keeps the line and goes on as always: to the next line of `get`, or to a new line of `input`
- The blanks at the break are left out, and the second line gets the indent of the first, as `lines ... break` breaks a line
- At the start of the line, `Shift+Enter` puts a blank line above. At the end of a line brought to the prompt, it puts a blank line below, at the prompt to type in (`Ctrl+C` at the blank line takes it away again). At the end of a new line it is the same as `Enter`
- In Normal mode the character the cursor is on goes to the second line
- `Ctrl+C` at the second line leaves the line as it is after the break. `undo` takes back the whole `input` or `get`
- To join lines again, use `lines 20-21 join`
- With `set completion false`, and for the lines of `get $out`, `Shift+Enter` is the same as `Enter`

### Typing lines in place of lines
`retype` (`c` for short) shows lines of a file, and the lines you type then take the place of those lines, up to a line with only `.`. Use it to write a line or a paragraph again: one line can become several, and several lines one.

```
~/novel> c notes.md 12-13
-^ notes.md
  12  The ferry was late.
  13  Maren waited.
-v lines 12-13 of 40
$file:12> The ferry was late, as always, and Maren waited at the rail.
$file:13> .
/home/anna/novel/notes.md: line 12 changed
```

- `c` alone takes `$line` (as `c @`), `c +12` line 12 of `$file` and `c 4-6` lines 4 to 6 of `$file`. A file can be given: `c notes.md +12`, `c notes.md 4-6`, or a row of the last list (`c 3 +12`). A number alone (`c 12`) is refused, as it could be a row of the last list: a line is given with `+`
- With a text after the lines it is `change`: `c +12 The ferry was late` puts the text in place of line 12, and `c @ New text` in place of `$line`
- `c` never deletes lines by itself: a `.` typed at once (nothing typed) leaves the lines as they were. To delete lines, use `change` without a text, which asks first
- Each line you type is written when you press `Enter`, before the old lines, and the old lines are taken out when you end with `.`. If the window is closed halfway, the lines typed are in the file and the old lines are still there: nothing is lost
- The dot commands work as in any `input` (`.u`, `.e`, `.d`, `.p`), on the lines you type. `undo` takes back the whole `c` in one step: the old lines come back
- `$line` is then the last line typed, so `a` goes on after it
- In a script for `run`, `c` without a text takes the lines after it, up to the line with `.`, as `input` does. If `c` is refused, the script stops there, and none of the text is run
- `c` typed without blanks works too: `c+12`, `c%4-6` (see [Commands typed without blanks](#commands-typed-without-blanks))

### Fixing a line while you type
![Two lines typed into the outline with input, a typo in the second fixed with .u, the lines shown with .p, and a dot that ends](docs/screenshots/shell-fix-line.png)

A line is written when you press `Enter`. To fix it, type a dot command alone on the next line:

```
$file:14> The ferry was laet
$file:15> .u
$file:14> The ferry was late
$file:15> .
```

After `.u`, `The ferry was ` is back at the prompt, and you type only `late`.

| Command | What it does |
|---|---|
| `.u` | Bring the last line typed back to the prompt, at the same line number, without the last word: type the rest again |
| `.e` | Bring the whole last line typed back to the prompt, to change with `Left`, `Right`, `Backspace` and `Ctrl+W` |
| `.d` | Delete the last line typed: you go on at that line number. `.d` again deletes the line before |
| `.p` | Show the lines typed in this `input`, numbered |
| `.e 13`, `.d 13`, `.u 13` | The same for line 13, as `.p` numbers it: bring it back whole or without the last word, or delete it (the lines below move up). A line that is not one of this input is refused, with the lines that are |
| `.k` | Bring the last line typed back, as `.e`. At a line brought back, `.k` goes one line up and `.j` one line down. With the keys of Vim, `Esc` and `k` or `j` do the same, and keep the line you changed (see [Moving between the lines with k and j](#moving-between-the-lines-with-k-and-j)) |
| `..` | End, as `.` does, and peek the lines typed, in the middle of the window |
| `.?` | List the dot commands |

- After `.u` or `.e`, `Enter` writes the line in place of the old one, and `Ctrl+C` leaves it as it was. A `.` alone there ends `input`, with the line as it was: clear the line first (`Ctrl+U`, or `cc` in Normal mode), as a `.` typed after the text is part of the line
- The dot commands work at the line brought back too: `.u` takes off another word, `.e` brings all of the line back again, and `.d` deletes it. Type them after the line as it is, or alone on the line. `.d` typed right after the text, with no blank, is taken as text (`Next.d` stays a line): type a blank before it (`Next .d`) to delete the line
- After a line is changed or deleted further up, you go on typing at the end of the lines typed:

```
$file:14> The ferry was laet
$file:15> Maren waited at the rail.
$file:16> .k
$file:15> Maren waited at the rail..k
$file:14> The ferry was late
$file:16> .
```

`.k` brings line 15 back, `.k` typed after it goes up to line 14, where `laet` is fixed, and `Enter` writes it. Typing goes on at line 16.

![Two lines typed into the outline, a typo in the first fixed with .k and .k again, a third line typed, and the lines shown with .p](docs/screenshots/shell-fix-lines.png)

`.u 9` at line 9, where the line is being changed already, takes off another word, as `.u` alone does there. `.e 9` brings the whole line back as it is in the file:

```
$file:9> Maren waited by the old rail
$file:10> The ferry was late
$file:11> .u 9
$file:9> Maren waited by the old .u 9
$file:9> Maren waited by the .e 9
$file:9> Maren waited by the old rail
$file:11> .
```

The first `.u 9` brings line 9 back without _rail_, and `.u 9` typed after the words kept takes off _old_ too. `.e 9` brings the line back whole, `Enter` keeps it as it was, and typing goes on at line 11.

- Without line editing (`set completion false`) the line brought back is shown as a line of output. After `.u`, what you type goes after the words kept; after `.e`, you type the line again. `Enter` alone keeps the line as shown
- The dot commands work only on the lines typed in this `input`, never on the lines that were in the file before. `undo` still takes back the whole `input` in one step
- A dot command is a dot and one letter (`.e`, `.d` and `.u` with a line number too: `.e 13`), or `..`, alone on the line, or at a line brought back after the text: `.unity`, `...` and ` .u` are text. To put in a line that is only `.u` or `.`, use `insert` afterwards. Typed at the prompt only: in a script for `run`, the lines after `input` are text up to the `.`

### Moving between the lines with k and j
With the keys of Vim (`set editmode vim`), `k` and `j` in Normal mode move between the lines you type with `input`, `a`, `i`, `c` and `input -e`, and the lines you edit with `get`, as `.k` and `.j` do, but without typing a dot command. Press `Esc` and `k` to go up a line, `j` to go down. The line you go to is at the prompt in Normal mode, with the cursor in the same column, so `kkk` walks up the lines, and `x`, `cw`, `ciw` or `i` change the line there.

```
$file:14> The ferry was laet
$file:15> Maren waited at the rail
```

Here `Maren waited at the rail` is typed, but not yet put in. `Esc` and `k` put it in as line 15, as `Enter` would, and bring line 14 to the prompt. `$` goes to the end of the line, `ciw` takes out `laet`, and `late` is typed instead. `Esc` and `j` write line 14 and go down to line 15, and `j` again goes to the prompt for line 16, where `i` or `a` starts typing again.

- **What you change is kept**: going to another line with `k` or `j` writes the line you leave, as `Enter` would (nothing is written when it is the same). A line typed at the prompt is put in before going up. `undo` takes back the whole `input`, changes and all, in one step
- A count goes that many lines: `3k` three lines up. Past the first line of this `input` you stay at the first, and `k` there says so; past the last line, `j` goes to the prompt for a new line, in Normal mode (with `get`, which takes no new lines, `j` stays at the last line and says so)
- `Up` and `Down` in Normal mode do the same as `k` and `j`. In Insert mode they do nothing
- `Enter` on a line you went to writes it and goes back to the prompt for a new line, at the end of the lines typed
- Only the lines of this `input` are reached, as with the dot commands; the lines of the file around them are not
- With `set editmode plain` there is no Normal mode: use `.k` and `.j`

### Leaving a line
`Esc` in Normal mode (so `Esc` twice from Insert mode) asks before it leaves a line of `input`, `a`, `i`, `c` or `get`, and one key answers:

```
Leave this line as it was? (y/n)
```

- A line brought back to edit (`get`, `input -e`, `.e`, `k`): `y` leaves it as it was, and nothing is written. `input` goes on at the prompt for a new line, and `get` ends (`get $out` with nothing at the prompt). A blank line opened with `o` or `O` is taken out again
- A new line with text: `Drop this line? (y/n)`, and `y` gives an empty prompt
- An empty prompt: `End input? (y/n)`, and `y` ends it, as `.` does
- Any other key than `y` (`Esc` and `Enter` too) stays on the line, in Normal mode, with the text and the undo history as they were
- The lines already written stay, and `undo` takes back the whole `input`. `Ctrl+C` leaves a line at once, without a question
- With `set editmode plain`, `Esc` empties the line and asks nothing

### Pasting lines in
Text copied in another program can be pasted while `input` runs, with `Ctrl+V` (`Cmd+V` on macOS, or `Shift+Insert`). Each line of the text goes in as a line you typed, so a paragraph, a list or a part of another file goes in at once:

```
~/novel> input notes.md
$file:41> Maren waited at the rail.
$file:42>
$file:43>     The island came out of the rain.
$file:44> .
/home/anna/novel/notes.md: lines 41-43 put in
```

Here three lines were pasted, an empty one among them, and `.` typed after them.

- The lines go in as they are: empty lines and the blanks at the start of a line are kept, and a tab becomes blanks up to the next tab stop, as a tab typed does (the setting `tabspaces`). A line break pasted as CR or as CR LF (as some programs on Windows copy it) is one line break
- Copy the text with the line break after the last line, or press `Enter` after pasting, so the last line goes in too. Then type `.` to end `input`, or go on typing
- **A pasted line that is only `.` ends `input`**, as a typed one does, and the lines pasted after it are then read as commands. A line that is a dot command (`.u`, `.e`, `.d`, `.p`, `.?`) does what the command does instead of going in. (`..` is put in as text when it is pasted, and a key pasted at the question of [Leaving a line](#leaving-a-line) is text too.) Look through the text for such lines before you paste it
- Check that the command is right before you paste lines with it: when `input` is refused (a file that is not there, `a` with a first text of more than one line), the lines pasted after it are read as commands
- Each line is written as it comes, as a typed line is, and all the lines of one `input` are one step of `undo`
- To copy lines the other way, out of a file to paste in another program, use `clip lines` (`clip lines notes.md 41-43`) or `clip text` for the whole file. See [Clipboard](#clipboard)

## Working on one line
`@` stands for the file and the line the last command worked on, so the next command takes the file and the line without typing them again. After `words notes.md 12`, for example, `@` is line 12 of `notes.md`, and the info line shows `@ notes.md:12`:

```
words notes.md 12                            the words of line 12
word @ 9 replace wish                        = word notes.md 12 9 replace wish
word @ 3 upper
insert @ A new line after it                 after line 12: @ is then line 13
shift @ up                                   line 13 one line up, and @ with it
shift @ up                                   ... and up again
```

- `@` goes in the place of the file and the line: in `words`, `word`, `change`, `retype`, `get`, `clip words`, `peek`, `print`, `shift` (the lines, or with `-s` the heading), `lines` (the lines), and `open` (the lines shown from that line). With `insert`, `input`, `a` and `blank` the lines go after the line, and with `i` before it
- It follows the line: after `shift @ up` it is the line at the new place, and after `insert` the last line put in (with several lines, as from `$clip`, the next `insert @` goes after them all). After `lines ... > plan.md` it is the other file, at the last line put in. A section moved with `shift -s` is followed by the heading
- The line is that of the last command that worked on a line: `words`, `word`, `insert`, `input`, `blank`, `change`, `retype`, `get`, `replace`, `shift`, `lines` (the other file, at the lines put in) and `spell` (the line of the word fixed). `format` numbers the lines anew, so `$file` has no line after it (`line 12` gives one). A peek of the same file is a look, and leaves it; a search with peek (`peek notes.md /storm`) makes the line found `@`, and a peek of another file the first line shown (a peek past the end of a file sets no line). `trim` keeps it. `undo` puts `@` back where it was before the change, and `redo` where it was after it (unless that was in a buffer that is gone). `open` at a line makes that line `@`
- `@` is checked against the file as it is now: a line past the end (the file got shorter in another program) is refused, not taken as the end
- `$file` and `$line` are the two parts: `echo $file $line` shows where `@` is
- With `line 3` you set the line: `file test1.html`, `line 3`, then `insert @ <p>&nbsp;</p>` puts the text in after line 3. `line top` and `line bottom` are the first and the last line, and `file test1.html 3` sets both at once. `line` alone shows the line, with how many lines the file has and how long the line is (the columns too when they differ from the characters, as with an emoji). Nothing is written, and a line that is not in the file is refused
- `print` (`p` for short) shows the line you are at, with the line number: `p 12`, `p 4-6` and `p 4,7` show those lines of `$file` (for `p` a number alone is a line, not a row of the last list), and `p @` is the same as `p`. It is not a peek: the last peek (`.`), `$peek`, the last list and `$line` stay as they were, so it is a quick look at where you are before `insert @` or `c`:

```
~/novel> p
  43  The harbour lights went out one by one.
~/novel> p 41-43
  41  The ferry was late.
  42  Nobody waited on the quay.
  43  The harbour lights went out one by one.
```

- `p top`, `p middle` and `p bottom` (`p^`, `p:`, `p_`) show as many lines of `$file` as there is room for in the upper part of the window, below the command, and `p all` (`p*`) shows all the lines (a page at a time, with the setting `paging`). In a script they show as many lines as the setting `peeklines`. The lines of `^` under the cursor and the selection count as rows, so the lines printed fit the window
- `p /storm` (`p/storm`) shows every line with _storm_, with the line numbers, and in the window _storm_ in color, as a search with `peek` shows it. The text is found as `peek` finds it: in any letter case, with `*` and `?` as wildcards. It can have blanks (`p /chapter 3`). A word with `/` first is a path when it has another `/` in it (`p /home/anna/notes.md 4-6`) or is a file that is there; else it is the text, also where a folder has the name (`p /tmp` searches _tmp_). To search for a text with `/` in it, put a blank after the first `/` (`p / and/or`). A search with a regular expression is for `peek -x`
- A file first prints from another file, and `$file` stays as it was: `p notes.md 10-25`, `p notes.md bottom`, `p $draft /storm`. In a short program the file comes after a blank, in quotes when the name has blanks: `p10-25 notes.md`, `p_ "my notes.md"`. A file alone is refused: give the lines or a place after it
- `pp` (`print again`) shows the lines of the last print again, read from the file as it is now, so you see what you typed or changed since. It is the same file, also after `$file` has become another, and the same line numbers: after `p 12-24`, `pp` shows lines 12 to 24 again, also when lines were put in above them. After `p` alone, `pp` shows that line number again, and after `p /storm`, `pp` searches for _storm_ again. `pp` follows a file that is renamed or moved

```
~/novel> p 41-42
  41  The ferry was late.
  42  Nobody waited on the quay.
~/novel> +42> Not even the dog.
  42  Nobody waited on the quay. Not even the dog.
/home/anna/novel/chapter-3.md: line 42 changed
~/novel> pp
  41  The ferry was late.
  42  Nobody waited on the quay. Not even the dog.
```

- `line` alone tells the length too: `$line: 2 of 3 (notes.md, empty)`, `$line: 1 of 1 (notes.md, 5 characters, 6 columns)` for a line with an emoji
- `line` only sets the line, and `lines` changes the text in lines. As the names are a letter apart, `line` given a file or a word of `lines` (`line $file +4 replace old new`) does nothing, and tells you to use `lines`
- A file you pick before any command has worked on a line in that file (`recent`, then `file 2`; `file plot.md`) has no line until a command works on one, and `@` says so (`peek` it, `line 12`, or give the line: `file plot.md 12`)
- `%` alone, in the place of a file, is `$file`, as in Vim: `peek %`, `copy % backup`, `lines % 4-6 dup`, `tag add % draft`, `cd %` (the directory of the file). Where a command takes a line too, `@` is still the file and the line together. In a text `%` stays as it is (`insert notes.md bottom 100% done`), and so does `peek notes.md 50%`; a file named `%` is written `./%`
- With `set startbuffer false`, `$line` is kept with `$file` when you leave Beeline, so Beeline goes on at that line the next time you start it: `input` and `insert @` put lines in after that line. If the file has fewer lines by then, there is no `$line` until a command works on one
- After `new`, `@` is the top of the empty file (`$line` is 0), as in any empty file: after `new scene`, `insert @ The ferry was late.` writes the first line, and each `insert @` after that adds a line below the last. Before the first line, `insert` puts a line at the top, and `open` and `peek` show the file from line 1; `word` and the other commands have no line to work on
- In an empty file, `@` is always the top, also when no command has set a line in it (after `file scene.md`, or, with `startbuffer` false, the next time you start Beeline): `a`, `input` and `insert @` put the first line there. A file with lines that you pick with `file` has no line until a command works on one (`@ has no line in plot.md yet`): `line 12` or `file plot.md 12` gives one
- `Tab` after `@` goes on as after a file and a line: `word @ 2 re` and `Tab` gives `replace`, and `lines @ st` gives `start`
- `@` counts only alone in the place of the file. In a text it stays as it is (`insert @ Ask @anna`), and a file named _@_ is written in quotes (`peek "@"`)

### With insert, lines and shift
![A task put in after the line found with peek, given a text at the end, moved up and then ticked under Done, all with @](docs/screenshots/shell-at.png)

A todo list, worked on line by line. The search finds the line once, and `@` follows it from command to command:

```
peek todo.md /dates                  the line with "dates": @ is line 6
insert @ - [ ] Check the map         a task after it, as line 7: @ is line 7
lines @ end (chapter 4)              a text at the end of line 7
shift @ up                           one line up, above "dates": @ is line 6
echo $file $line                     /home/anna/novel/todo.md 6
shift! @ Done                        the task ticked, and moved under Done
```

`$file` and `$line` are the two parts of `@`. Write them out where `@` does not fit: a place before the line, or more lines than one:

```
insert $file +$line - [ ] First       before the line (insert @: after it)
lines $file $line-7 > plan.md bottom  from the line to line 7, to plan.md (a file that is there)
shift $file $line Done+               the same as shift @ Done+
```

After `lines ... > plan.md`, `@` is `plan.md`, at the last line put in, so `insert @` goes on there. A new file starts at the top:

```
new scene                            an empty file: @ is the top (line 0)
insert @ The ferry was late.         line 1
insert @ Nobody waited on the quay.  line 2, after it
shift @ up                           line 2 to the top
```

And a whole section, from any line in it:

```
peek chapter-3.md /Rain              a line in the section "The storm"
shift -s @ up                        the section above "The quay"
```

### Leaving out the file
Leave out the file, and the command works on `$file`, the file in the info line after `@`:

```
trim                                 = trim $file
replace draft final                  = replace $file draft final
change 4-6 New text                  = change $file 4-6 New text
lines 4-6 upper                      = lines $file 4-6 upper
shift +12 Done                       = shift $file +12 Done
insert bottom Buy milk               = insert $file bottom Buy milk
blank top                            = blank $file top
words 12                             = words $file 12
word 12 9 replace wish               = word $file 12 9 replace wish
word 9 replace wish                  = word @ 9 replace wish ($line)
clip text, clip lines 4-6            = clip text $file, clip lines $file 4-6
clip words 12 6-9                    = clip words $file 12 6-9
open, open +12                       = open $file, open $file +12
```

- A plain number is a row of the last list (`lines 3 4-6 upper` is row 3), so a single line of `$file` is written with `+`: `lines +12 upper`, `shift +12 up`. A range as `4-6` is always lines. `words 12` and `word 12 9 ...` are lines, as the words after them tell
- Shorter still: `+12! New text` is `change +12 New text` (see [Commands that start with a line](#commands-that-start-with-a-line))
- A word that is a file here is the file: with a file named `top`, `insert top ...` is that file. `replace notes.md draft` (the new text left out) tells that the new text is missing, and is not taken as a `replace` of `notes.md` in `$file`
- `c`, `get`, `input` and `blank` take `$file` the same way (see [Typing lines in](#typing-lines-in))
- Not left out: `rename`, `copy`, `move` and `delete` (they take directories too, so give `%`), `info` (alone: the directory you are in), `peek` and `find` (they take a file first), and `shift -s` (a heading can be several words)

### Commands that start with a line
A line that starts with `+` and a number is a command on that line of `$file`. The sign after the number tells what to do:

| Typed | Runs | What it does |
|---|---|---|
| `+12` | `open $file +12` | Shows the file from line 12, which becomes `$line` |
| `+4-6` | `peek $file 4-6` | Shows lines 4 to 6 (`$line` stays) |
| `+12 text` | `insert $file +12 text` | Puts the text in as line 12. The line that was there goes down |
| `+12! text` | `change $file +12 text` | Puts the text in place of line 12. `+4,7,9! text` puts it in place of each of lines 4, 7 and 9 |
| `+4-6! text` | `change $file +4-6 text` | Puts one line in place of lines 4 to 6 |
| `+12= old new` | `lines $file 12 replace old new` | Replaces a text in line 12 |
| `+4-6= old new` | `lines $file 4-6 replace old new` | Replaces a text in lines 4 to 6 |
| `+12> text` | `lines $file 12 end text` | Puts the text at the end of line 12, after a blank; a blank line gets the text alone |
| `+20-36> text` | `lines $file 20-36 end text` | Puts the text at the end of each line from 20 to 36 |
| `+4,7,9> text` | `lines $file 4,7,9 end text` | Puts the text at the end of lines 4, 7 and 9 |
| `+12< text` | `lines $file 12 start text` | Puts the text at the start of line 12, with a blank after it (`+20-36< text` and `+4,7< text` do the same for each of the lines) |
| `+12#` | `words $file +12` | Shows the words of line 12, numbered for `word` |
| `+12/text` | `words $file +12 /text` | Shows the words of line 12, with the words found in color |
| `+. text` | `insert $file +12 text` (with `$line` 12) | `+.` is the line you are at (`$line`), with any of the signs: `+.`, `+.! text`, `+.= old new`, `+.> text`, `+.#` ... |
| `+_ text` | `insert $file bottom text` | Puts the text in after the last line, also in an empty file. `+^ text` puts it in before the first line (`insert $file top text`). `+_` and `+^` take only a text after a blank (no `!`, `>` or `=`), and are refused without a text |

After `open chapter-3.md`, the file is `$file`:

```
~/novel> +11 The first drops hit the glass.
/home/anna/novel/chapter-3.md: line 11 put in
~/novel> & Anna looked up.
/home/anna/novel/chapter-3.md: line 12 put in
~/novel> +11= "first drops" rain
  11  The rain hit the glass.
/home/anna/novel/chapter-3.md: line 11 changed
~/novel> +12! Anna closed the shutters.
/home/anna/novel/chapter-3.md: line 12 changed
~/novel> undo
Undone: change $file +12 Anna closed the shutters.
```

To mark several lines at once, give a range or a list of lines:

```
~/novel> +20-22> (check)
  20  She waited by the door. (check)
  21  Nobody came. (check)
  22  The rain went on. (check)
/home/anna/novel/chapter-3.md: 3 lines changed
~/novel> +4,9< TODO:
  4  TODO: Anna finds the letter.
  9  TODO: The storm comes.
/home/anna/novel/chapter-3.md: 2 lines changed
```

- Beeline runs the whole command, so the rules are the same: a text with blanks is in quotes after `=` (and `-x` takes a regular expression), `$name` puts in a value, and `&`, `undo` and `changes` work as after the whole command. `Up` and `again` show the line as you typed it. For another file, use the whole command
- The sign is right after the number: `+12! text` and `+12!text` are the same
- With a blank before the sign and one after it, as in `+12 = old new` or `+12 < text`, or before `/` (`+12 /text`), Beeline changes nothing and tells you so: it can be a slip. To put in such a text, use `insert +12 = old new`
- A sign right after `!` (`+12!!`, `+12!= old new`, `+12!#plan`) is refused too. With a blank, `+12! #plan`, it is text
- `!`, `=`, `>` and `<` take a range, or a list with ranges in it: `+4-6! text`, `+4,7,9-12> text`, `+4,7! text`. A new line (`+12 text`), `/` and `#` take one line: `+4-6 text` and `+4,7 text` are refused
- Past the end of the file, `+12 text` puts the text in after the last line, and `+12` shows the last line. With a sign (`+12!`, `+12=` ...) the command is refused; `+12>` and `+12<` also tell you to use `+_ text`, which puts in a new line after the last
- A number alone (`+12 20`) is not put in either, as it can be a slip: after `peek`, `+12 20` is 20 lines from line 12. `insert +12 20` puts it in
- A Markdown quote or heading is put in as any text: `+12 > A quote` and `+12 # A heading` are new lines. Without the blank, `+12> text` goes at the end of line 12, and `+12# text` is refused
- `+12> text` and `+12< text` add a blank between the text and the line, as `lines` does. In quotes the text is put as typed: `+12> ", and more"`. `+12> $notes` puts the value of the register at the end of the line (one line); to keep the line in the register, use `lines +12 > $notes`
- `+. text` puts the text in at the line you are at, and that line goes down. `insert @ text` puts it after the line. After either command, `& text` goes on below
- `+12!` without a text, also with a register that is empty, does nothing: `change +12` deletes the line (it asks first)
- `+ 12`, with a blank after the `+`, moves the window of the last peek 12 steps down (see [Peeking into a file](#peeking-into-a-file))
- `help +12` lists these commands

## Changing text with short forms
The short forms change the lines of `$file` with a few keys: a `+`, the lines, a sign and the text. Each one runs a whole command, so `undo`, `&` and `explain` work as they do after that command typed in full. Open a file first, and it is `$file`:

```
~/trip> open notes.md
~/trip> p*
  1  The ferry leaves at nine.
  2  Anna packs the bags.
  3  Marit calls about the maps.
  4  The storm comes in the night.
  5  Nobody sleeps.
```

**Add text at the end or the start of lines.** `>` puts the text at the end, `<` at the start. Give one line, a range or a list of lines:

```
~/trip> +2-3> (check)
  2  Anna packs the bags. (check)
  3  Marit calls about the maps. (check)
/home/anna/trip/notes.md: 2 lines changed
~/trip> +1,4< NOTE:
  1  NOTE: The ferry leaves at nine.
  4  NOTE: The storm comes in the night.
/home/anna/trip/notes.md: 2 lines changed
```

**Replace a text in lines.** `=` takes the old text and the new one, in quotes when a text has blanks. An empty new text (`""`) takes the old text out:

```
~/trip> +4= storm rain
  4  NOTE: The rain comes in the night.
/home/anna/trip/notes.md: line 4 changed
~/trip> +2-3= " (check)" ""
  2  Anna packs the bags.
  3  Marit calls about the maps.
/home/anna/trip/notes.md: 2 lines changed
```

**Put in, change and add to lines.** A text after a blank is a new line, `!` puts a line in place of the line, and `+.` is the line you are at (`@`):

```
~/trip> +5! Everyone sleeps well.
/home/anna/trip/notes.md: line 5 changed
~/trip> +6 They leave at dawn.
/home/anna/trip/notes.md: line 6 put in
~/trip> +.> Finally.
  6  They leave at dawn. Finally.
/home/anna/trip/notes.md: line 6 changed
~/trip> undo
Undone: lines $file 6 end Finally.
```

What to type for each change:

| To | Type | Runs |
|---|---|---|
| Add a text at the end of line 12 | `+12> text` | `lines $file 12 end text` |
| Add it at the end of lines 12 to 24 | `+12-24> text` | `lines $file 12-24 end text` |
| Add it at the end of lines 4, 7 and 9 | `+4,7,9> text` | `lines $file 4,7,9 end text` |
| Add a text at the start of lines | `+12-24< text`, `+4,9< text` | `lines $file 12-24 start text` |
| Replace a text in lines | `+12-24= old new`, `+4,9= old new` | `lines $file 12-24 replace old new` |
| Take a text out of lines | `+12-24= old ""` | `lines $file 12-24 replace old ""` |
| Put in a new line 12 | `+12 text` | `insert $file +12 text` |
| Put in a line after the last, or before the first | `+_ text`, `+^ text` | `insert $file bottom text`, `insert $file top text` |
| Put a line in place of line 12, or of lines 12 to 14 | `+12! text`, `+12-14! text` | `change $file +12 text` |
| Put a line in place of each of lines 4, 7 and 9 | `+4,7,9! text` | `change $file +4,7,9 text` |
| The same at the line you are at | `+.> text`, `+.! text` ... | the same, with `$line` |
| Replace a text in all lines | `s old new` | `replace % old new` |
| Cut lines 4 to 6 (to paste with `clip`) | `x4-6` | `clip lines % 4-6 cut` (the lines go out whole; `select 4-6` then `~x` leaves an empty line) |
| Type lines in as line 12 and on (the line there goes down) | `a12` | `input +12` |

- A text is put in with a blank between it and the line. In quotes it is put as typed: `+12> ", and more"`
- `&` does the same again with another text: after `+2-3> (check)`, `& (done)` adds _(done)_ to lines 2 and 3 too
- `explain +12-24> text` shows what runs, without running it. See [Commands that start with a line](#commands-that-start-with-a-line) for all the forms, and [Short programs](#short-programs) for the letters

## Cursor and selection
A cursor and a selection let you work inside lines: editing at the cursor, the third way of working (see [Three ways of working](#three-ways-of-working)). Put the cursor at a place, put a text in there, or select a part of a line or of several lines, and cut, copy, paste or type over it, one command at a time. A peek shows the cursor and the selection, and can place the cursor. It is another way to do what `words` and `word` do, by columns and texts instead of word numbers.

![A word of a line selected with +6:41 and ~+1w twice, the lines printed with the selection marked by ^, the selection typed over with ~!, and the lines printed again with pp, with the info line above the prompt >](docs/screenshots/shell-select.png)

In the picture the info line above the prompt (`set infoline true`, with `set prompt arrow`) tells where the cursor is after the selection was typed over (`* 6:53`), and that nothing is selected (`~ --`).

The cursor is a place in `$file`, given as a line and a column: `12:9` is column 9 of line 12. The selection goes from one place to another: `12:9-20` is columns 9 to 20 of line 12, and `12:9-14:3` goes from column 9 of line 12 to column 3 of line 14. `print` shows them: a line of `^` under each line marks the selection, or the cursor, and in the window the selection is in reverse colors. `peek` shows them the same way, with the line of `^` in the window.

```
~/trip> select 3:5-9
  3  The storm came at night.
         ^^^^^
~/trip> ~+1w
  3  The storm came at night.
         ^^^^^^^^^^
~/trip> ~! wind and rain
  3  The wind and rain at night.
                      ^
/home/anna/trip/notes.md: line 3 changed
~/trip> select /night
  3  The wind and rain at night.
                          ^^^^^
~/trip> ~y
Copied to the clipboard
  night
~/trip> select 2 #4
  2  They left before dawn.
                      ^^^^
~/trip> ~p
  2  They left before night.
                           ^
/home/anna/trip/notes.md: line 2 changed
```

| Command | What it does |
|---|---|
| `cursor` (`*`) | Show the line with the cursor. With no cursor yet, the cursor is put at what the last search of `peek` found in `$file` (`peek notes.md /storm`, then `*e` goes to the end of _storm_), else at the start of `$line` (the first line when there is no `$line` yet), and the moves start there too. A search of `peek` in the file of the cursor also moves the cursor to what it found, while nothing is selected: after `peek notes.md /boat`, `select word` selects _boat_ |
| `cursor 12:9` (`+12:9`, `*12:9`) | Put the cursor at column 9 of line 12 of `$file`. `cursor .:9` is column 9 of `$line` |
| `cursor 12`, `cursor 12 end` (`*12`, `*12$`) | Put the cursor at the start or the end of line 12 of `$file` (`*12^` is the start too). `cursor .` and `*.` are the start of `$line` |
| `cursor top`, `cursor middle`, `cursor bottom` (`*^^`, `*:`, `*_`) | The cursor to the start of the first line of `$file`, the middle line or the last line (`*1` is the top too). `*^` alone is the start of the line the cursor is in |
| `cursor start`, `cursor end` (`cursor ^`, `cursor $`, `*^`, `*$`) | The cursor to the start or the end of the line it is in |
| `cursor +3`, `cursor -2w`, `cursor +1W` (`*+3`, `*-2w`, `*+W`) | Move the cursor 3 characters on, or 2 words back, also past the end of a line into the next. `W` counts all between blanks as a word: a link or a piece of code is one |
| `cursor down`, `cursor up 2` (`*d`, `*2u`) | The cursor a line down, or two up, at the same column (at the end of a shorter line). The column is kept over a shorter line: from column 30, down over a line of 5 and down again goes back to column 30. Another move of the cursor forgets it. `cursor +1l` and `cursor -2l` do the same |
| `cursor right 3`, `cursor left 2` (`*3r`, `*2l`) | The cursor 3 columns on, or 2 back, in the line it is in: it stops at the start and the end of the line. `cursor += 3` and `cursor -= 2` do the same |
| `cursor word`, `cursor back`, `cursor wordend` (`*w`, `*b`, `*e`) | The cursor to the start of the next word, to the start of the word before (or of the word it is in), or to the end of the word (at the end of a word, to the end of the next), on over the lines. A number moves so many words: `cursor word 3` (`*3w`) |
| `cursor word -p`, `cursor back -p`, `cursor wordend -p` (`*W`, `*B`, `*E`) | The same, with all between blanks as a word: `https://example.com/a?b=c` and `list.Add(x);` are one word each |
| `cursor /text` (`*/text`) | The cursor to the next place with the text in `$file`, after the cursor (the text as typed, `*` and `?` as plain characters, in any letter case; a register in the text as it is, blanks and quotes too; from the top again after the last line) |
| `cursor /` (`*/`) | The cursor to the next place of the text searched for last, by `cursor`, `select` or a search of `peek` without `*` or `?`: type it again for the match after that |
| `cursor ?` (`*?`) | The cursor to the place before, with the text searched for last. With no place before the cursor, it goes on from the end of the file. `cursor ?text` (`*?text`) searches back for a text |
| `cursor 12/text` (`*12/text`) | The cursor to the next place with the text in `$file`, from the start of line 12. `cursor ./text` searches from the start of `$line` |
| `cursor put text` (`*! text`) | Put the text at the cursor, and the cursor after it. `*! $date` puts a register |
| `cursor repeat 20 text` (`*20! text`) | Put the text at the cursor 20 times: `*20! -` for a line across, `*4! " "` for four blanks (from 1 to 1000 times) |
| `cursor paste` (`*p`) | Put `$clip` at the cursor |
| `cursor break` (`*\`) | Break the line at the cursor: the rest of the line goes to a new line, with the cursor at the start of the new line |
| `select 12:9-20` (`+12:9-20`) | Select columns 9 to 20 of line 12 |
| `select 12:9-14:3` | Select from column 9 of line 12 to column 3 of line 14 |
| `select 12-14` | Select lines 12 to 14 |
| `select 12:9 5` | Select 5 characters from column 9 |
| `select /text` | Select the next place with the text in `$file`, after the selection or after the cursor (the text as typed, `*` and `?` as plain characters, in any letter case; a register in the text as it is, blanks and quotes too; from the top again after the last line). `select /` alone selects the next place of the text searched for last |
| `select word` | Select the word the cursor is in, or the word that ends at the cursor (after `*e`) |
| `select word -p` | Select all between blanks where the cursor is: a link, a path or a piece of code as one word |
| `select 12`, `select 12 #3-5` | Select line 12, or words 3 to 5 of the line, numbered as `words` shows them. `select .` is the line of `$line`, and `select .:9-20` columns of it |
| `select grow 3`, `select shrink 2w`, `select grow 1l` (`~+3`, `~-2w`, `~+1l`) | Make the selection larger or smaller at the end: 3 characters, 2 words, or a line. Without a number it is one: `~+w` is a word more, and `~+W` all up to the next blank |
| `select grow start 1w`, `select shrink start 2` (`~<+1w`, `~<-2`) | The same at the start of the selection (`~>+3` is the end, the same as `~+3`) |
| `select to end`, `select to start` (`~$`, `~^`) | Take the end of the selection to the end of the line, or the start to the start of the line |
| `select to top`, `select to bottom` (`~^^`, `~_`) | Take the start of the selection to the top of the file, or the end to the end of the file |
| `select to wordend`, `select to word`, `select to back` (`~e`, `~w`, `~b`) | `select to wordend` takes the end of the selection to the end of the word; when the selection already ends at the end of a word, to the end of the next word. `select to word` takes the end to the start of the next word, the blank included. `select to back` takes the start back to the start of the word. A number goes so many words (`select to wordend 2`, `~2e`), and `-p` (`~E`, `~W`, `~B`) takes all between blanks as a word: a link or a piece of code |
| `select to /text` (`~/text`) | Take the end of the selection to the end of the next place with the text, the text included, also over lines: `cursor 4:1`, then `~/dawn` selects from there up to and with _dawn_. `~/` alone uses the text searched for last |
| `selection` (`~`), `select` | Show the lines with the selection |
| `selection cut`, `selection copy` (`~x`, `~y`) | Cut or copy the selection, to `$clip` and the clipboard |
| `selection paste` (`~p`) | Put `$clip` in place of the selection, or at the cursor when nothing is selected |
| `selection put text` (`~! text`) | Put the text in place of the selection, or at the cursor |
| `selection delete`, `selection upper`, `selection lower`, `selection title` | Take the selection out, or make the selection UPPERCASE, lowercase or Title Case (the first letter of each word capital, as `lines … title` makes it) |
| `selection clear` (`~c`), `select none` | Select nothing (the two are the same): the text stays as it is, and the cursor at the start of what was selected |

- Columns are counted as `words` shows them: from 1, with a wide character (an emoji, a Chinese character) two columns. A column in the middle of a wide character is refused. A tab counts as one column, as `words` counts it, though the window shows it to the next tab stop
- `select` puts the cursor at the start of the selection, and putting the cursor somewhere (`cursor 12:9`) selects nothing. Growing with nothing selected starts at the cursor, and with no cursor yet (also for `select word`) where `cursor` would put it (at what a search of `peek` found, else at the start of `$line`): `cursor 12:9`, then `~$` selects from there to the end of the line, and `~+w` the word that starts there
- `cursor put`, `repeat`, `paste` and `break` (`*! text`, `*20! text`, `*p`, `*\`) put in at the cursor and take nothing out. The cursor goes after what was put in, as when typing, so `*! one`, then `*! " two"` puts in _one two_, and `& " three"` goes on after it. In quotes a text keeps blanks at the start and the end. `*! $name` puts in the text of a register as it is, also with blanks and quotes in it (`*4! $sp` puts in blanks), and a `$name` that is no register stays as typed, as in `insert`. With something selected, the text goes in at the cursor, at the start of the selection, and nothing is selected after it: `~! text` puts a text in place of the selection
- After a cut, a paste or a text put in, nothing is selected, and the cursor is after the text put in, so `~p` again puts `$clip` in once more. `selection upper`, `lower` and `title` keep the text selected
- Growing by words takes the end of the selection to the end of the next word, on into the next lines when the line has no more, and the start to the start of the word before. Shrinking by words takes off the last word (or the first) and the blanks next to it. Growing by lines takes the end to the end of the next line, and the start to the start of the line above; shrinking by lines goes the other way. By characters, the line break between two lines counts as one character. The selection is never empty, and stops at the start and the end of the file
- A selection over lines holds the line breaks: a cut takes them out and joins what is left, and `select 12-14` then `~x` leaves an empty line where the lines were (`x12-14` takes the lines out whole). `~p` puts `$clip` in at the cursor, and each line break in it breaks the line there, so the last line of `$clip` goes on with the rest of the line. To move whole lines, select them with the line break after them (`select 12-14`, then `~+1`), cut them, and paste at the start of a line
- An empty line inside a selection gets one `^`, for the line break selected. To select up to an empty line, end the selection at the line break before it: `select 10:1-12:0`
- A cut, a paste or a text put in that takes lines out or puts lines in tells the lines before and after: `notes.md: lines 1-3 changed into line 1`
- `select grow` (`~+w`) counts characters, words or lines from an edge of the selection; `select to` (`~e`, `~w`, `~b`) moves an edge the way `*e`, `*w` and `*b` move the cursor. `~+W` grows by a word between blanks, while `~W` takes the end to the start of the next word between blanks
- `-p` after a word command and `W` in place of `w` in a short form both count all between blanks as one word: `*W` is `cursor word -p`, and `*+1W` is `cursor +1W`
- `help *` and `help ~` list every form of the cursor and the selection. A form that is none (`*U`) is told as an unknown command, also by `explain`
- The cursor and the selection belong to the file they were set in, while Beeline runs: they stay when `$file` becomes another file, and `cursor`, `select` and `selection` still work in the file they were set in, which Beeline names above the lines it shows ("In /home/anna/trip/notes.md"). A change through the selection or at the cursor (`~x`, `~p`, `~!`, `*!`, `*p`, `*\`) is made in that file, and makes it `$file` again, as a change of a file does: the message of the change names the file. `cursor /text` and `select /text` search `$file`, so they move the cursor and the selection to `$file`. The cursor and the selection follow the file they were set in when the file is renamed or moved, and are cleared when that file is deleted
- The selection keeps the text it selected. If that text has changed since (another command changed the line, or lines were put in above it), the selection is let go, and Beeline tells you to select again, rather than change the wrong text. Only the text selected counts: a change elsewhere in the line keeps the selection
- The cursor keeps the text of the line where the cursor is, in the same way: when another command changes that line, or puts lines in or takes lines out above it, the cursor is let go, and Beeline tells you to put the cursor again, rather than move in another line. When the selection is let go, the cursor at the start of the selection is let go too. After `~c` the cursor stays, and keeps the text of the line as it is at that moment. `undo` puts the cursor and the selection back where they were before the change, and `redo` where they were after it: after `~x` and `undo` the text is selected again, after `*! text` and `undo` the cursor is where the text started, and after `redo` it is after the text again. The cursor and the selection always come back together, and when the cursor comes back in another file than `$file`, Beeline says so (`The cursor is back in /home/anna/trip/notes.md`). When there was no cursor before the change, any cursor in the file is let go, and the next `*` starts a new one. A file changed in another way since leaves them as they are: when their lines changed, they are let go and told
- `$cursor` is the place of the cursor (`12:9`), `$selection` the place of the selection (`12:9-20`), and `$selected` the text selected: `find -t $selected`, `insert todo.md bottom $selected`
- From the end of a line, `cursor +3` goes over the line break into the next line, while `cursor += 3` stays at the end: use `+n` to move through the text, and `+= n` to stay in the line
- An example of `~p` with lines copied: with `$clip` "abc def" and "xyz" (`clip lines notes.md 1-2`) and the cursor at 1:4 of "abc def", `~p` makes line 1 "abcabc def", then "xyz def"
- `undo` takes back a change made with `selection`, as any other change. `forget` clears the cursor and the selection. When the buffer is dropped (`drop`) or another buffer is made (`buffer`), a cursor and a selection in the buffer are cleared
- `cursor word` goes to where the next word starts, and `cursor wordend` to just after the word ends, so `~! text` there adds to the end of the word. `cursor +1w` also goes to the end of a word, and `cursor back` is `cursor -1w`
- A peek marks the cursor and the selection in reverse colors, and in the window a line of `^` under them, as `print` writes it. The line of `^` takes a row, so the peek shows one line of the file fewer. `set peekcarets false` leaves the line of `^` out, and the colors alone show the cursor and the selection. The line of `^` is drawn by the window only: `$peek`, `$out` and scripts get the lines of the file without it. A peek with the blank space shown (`peek -w`) and a `split` have no line of `^`
- A line wider than the window is broken by the window, and then shows the selection in colors only, without the line of `^`, in a peek and in `print`. A cursor after the last character of the line shows as a blank in colors after the line

## Buffer
![The outline read into the buffer, line 6 typed again with c, the prompt marked [$buffer*], the buffer peeked, and written once with write](docs/screenshots/shell-buffer.png)

Beeline writes each change to the file at once. To work on a text before it goes into a file, or to change a file and write it only when you are done, use the buffer:

```
buffer notes.md                notes.md read into the buffer, not changed
c 4-6                          lines typed in place of lines 4 to 6, in the buffer
insert % bottom One more line  in the buffer too
write                          the buffer written to notes.md, once
```

Or a text that has no file yet:

```
buffer new                        an empty buffer
a                                 $buffer:1> The first line
                                  $buffer:2> .
write chapter-4                   written to a new file, chapter-4.md
```

`e new` is short for `buffer new`, and `a` then types lines into the empty buffer, so you can type a note right away and write it to a file when you know where it belongs:

```
~/novel> e new
$buffer: an empty buffer, with no file yet (write notes.md gives it one)
~/novel [$buffer]> a
$buffer:1> Ask Anna about the ferry times
$buffer:2> .
~/novel [$buffer*]> write notes/ferry
```

- When the buffer has changes not written, `buffer new` asks first: write them to the file of the buffer, throw them away, or cancel. A buffer without a file has no file to write to: cancel, and write it with `write notes.md`. In a script for `run`, `buffer new` is refused while the buffer has changes not written
- `buffer notes.md` (`e notes.md` for short) reads a file into the buffer, and `buffer new` makes an empty one. The buffer is then `$file`, at the last line, so `%`, `@`, `a`, `i`, `c`, `&` and `$line` work on it. `$buffer` names it in the place of a file (`peek $buffer`, `lines notes.md 2-4 > $buffer bottom`), and `file $buffer` makes it `$file` again after you worked on another file
- The line commands work on the buffer as on a file: `peek`, `open`, `insert`, `input`, `c`, `get`, `blank`, `change`, `shift`, `lines`, `words`, `word`, `replace`, `trim`, `clip`, `run`, `&`, and `undo` and `redo`. The messages name it `$buffer`, and the prompt of `input` is `$buffer:14> `. The lines of a file, registers, `$clip` and `$peek` are shown as they are
- A cursor or a selection in the file read goes with the text into the buffer, so `*! text` and `~! text` then change the buffer, and the file only when you `write`
- `$buffer[3]` is line 3 of the buffer, and `$buffer[2-4]` lines 2 to 4, as for a register (see [Lines of a register](#lines-of-a-register))
- `write` (`w`) writes the buffer to the file it came from, once, safely. Without changes, nothing is written (the time of the file stays). A file deleted meanwhile is made again, and Beeline tells you
- If another program has changed that file meanwhile (Beeline compares the content, not the time), nothing is written. `write other.md` keeps your work in another file
- `write chapter.md` writes to another file: a new one is made, and one that is there is replaced only after you type `yes`. `undo` can take back a write over a file (see [Undo](#undo))
- After `write` the buffer goes on, with that file, and is still `$file`: the next `a` or `c` changes the buffer, not the file written
- `drop` throws the buffer away. With changes not written it asks first, and only `yes` typed in full throws them away
- When Beeline starts and there is no buffer, it makes an empty one, ready as a scratchpad. A buffer that is already there is kept as it is. Either way the buffer is `$file` and `@` when Beeline starts, at the last line, so `a` alone types lines into it, `insert @ ...` puts in one, and `write notes.md` writes it to a file when you know where the text belongs. `file plot.md` makes a file `@` instead. Started with a file (`Beeline notes.md`), that file is `$file`. `set startbuffer false` makes no buffer at the start, and `$file` is the file you worked on last; a buffer kept from the last time stays, but is not `$file`. Right after the start:

```
~/novel> a
$buffer:1> Call the printer about the proofs
$buffer:2> .
$buffer: line 1 put in
~/novel [$buffer*]> a
$buffer:2> Ask about the cover
$buffer:3> .
$buffer: line 2 put in
~/novel [$buffer*]> write today.md
$buffer written to /home/anna/novel/today.md (2 lines)
```

- `buffer` alone tells what the buffer is: how many lines, the file it is written to, and whether it has changes not written. While it has changes not written, the prompt shows it: `~/novel [$buffer*]>`
- `buffer other.md` with changes not written asks what to do: write them to the file of the buffer first, throw them away, or cancel. In a script for `run` it is refused: `write` or `drop` first
- Nothing typed is lost: the buffer is kept in the folder `buffers` in the data directory (`$buffer.md`, and `buffer.info` with the file it is written to), written safely after each change, also when Beeline is closed. Two Beelines at once see the same buffer, and each reads it again when the other has changed it. `exit` (and `Ctrl+D`) asks first when the buffer has changes not written, and `Ctrl+D` a second time leaves. The close button of the window does not ask. Either way the changes are kept, and the next start tells you about them
- The commands that work on files as a whole refuse the buffer: `rename`, `move`, `copy`, `delete`, `convert` (alone it shows the encoding), `tag`, `path`, `name` and `cd`. `write` gives it a file first. A window of the buffer is not kept with `peek save`
- The buffer is in `recent` and `hist` only as the file it is written to
- A file read into the buffer must be in UTF-8 with one kind of line endings, as for the other commands that change a file, and `write` keeps the line endings and byte order mark of that file. An empty buffer gets the line endings of the setting `newlineendings`

## Undo
The commands that change the text of a file (`insert`, `input`, `get`, `blank`, `change`, `retype`, `shift`, `lines`, `word`, `replace`, `trim`, `format`, `spell`, `convert`, `clip lines ... cut`, `clip words ... cut`, and `write` over a file) keep what the file was before, so `undo` puts it back:

```
~/notes> change todo.md +3 Get pencils and paper
/home/anna/notes/todo.md: line 3 changed
~/notes> undo
Undone: change todo.md +3 Get pencils and paper
~/notes> redo
Redone: change todo.md +3 Get pencils and paper
~/notes> changes
  1  change todo.md +3 Get pencils and paper
  2  insert todo.md bottom Call Anna
```

- One command is one step: `lines a.md 4-6 > b.md bottom cut` changed two files, and one `undo` puts both back. Each command in a `run` is a separate step
- `undo 3` puts back the 3 newest steps, one after another. `redo` does again what `undo` put back, the last first, until a new change is made: then there is nothing more to redo (except a write undone, see below)
- `changes` lists the steps, numbered as `undo 3` counts them, and below them the steps undone, which `redo` does again
- A file is put back exactly as it was: line endings and byte order mark too. After `undo` and `redo`, the files written are the last list (`open 1`)
- A step is only undone while the files are as the step left them. If a file was changed since (by another program), Beeline says so and writes none of the step: your change is never written over
- The last 50 steps are kept (the setting `undosteps`, 10 to 200: `set undosteps 100`), while Beeline runs: they are never written to a file, so no copy of your text stays on the disk
- A command that works on a file larger than 2 MB (or on a file that could not be read first) cannot be undone: Beeline says so, and what was undone before it can no longer be redone. A change that leaves a file as it was is not a step. All steps together keep at most 32 MB: beyond that, the oldest are dropped
- When the files of a step are no longer there (renamed, moved, deleted), Beeline says so. When a file or a folder is made again with that name (`write`, `new`, `rename`, `move`, `copy`), the older changes of that file, or of the files in that folder, are let go, and Beeline says so: `undo` then goes on with the changes before them. A write undone that has the only copy of the text stays in `redo`, and is written over the file made again. When a file cannot be written, the files of the step written already are put back, so the step stays whole
- The changes of a buffer that is gone (`drop`, or `buffer` with another file) are taken out of the steps, so `undo` goes on with the changes before them. Lines that were moved from the buffer to a file stay in the file, and older changes of that file can then not be undone (Beeline says so). Lines moved from a file to the buffer can still be put back in the file. What `redo` can do again is kept: it writes the files as the step left them
- `lines a.md 4-6 > $notes cut` is undone in `a.md`; the register keeps the lines (`reg -d notes` takes it away)
- `write` over a file that is there is a step too. `undo` first takes back the changes you made in the buffer, the newest first, as in an editor after a save: the file stays as written. Then `undo` takes back the write (`Undone: write notes.md`): the file is as it was before, and after that the older changes of the file can be undone. `redo` writes it again. Below, `undo` takes back the line in the buffer, `undo 2` the write too, and `undo 3` the change of `notes.md` too:

```
~/notes> change notes.md +1 # Notes
~/notes> buffer notes.md
~/notes> insert $buffer bottom Call Anna
~/notes [$buffer*]> write
~/notes> changes
  1  insert $buffer bottom Call Anna
  2  write notes.md
  3  change notes.md +1 # Notes
```

- A new change empties `redo`, with one exception: a write undone whose text is in no file and not in the buffer (another file was read into the buffer since) stays in `redo`, so the text is not lost. `redo` then writes it over the file as the file is then, and `undo` puts the file back
- After `write other.md` over another file, undoing the write gives that file back what it had, and the buffer is again written to the file it had before. A new file written is not taken away by `undo`
- When a write was undone and the buffer has the only copy of the text, the buffer has changes not written, so `drop` and `buffer` with another file ask first. When the file is read into the buffer again after the `undo`, `write` does not write over the file: `redo` first, or `write other.md`
- What `redo` can write again is never dropped because of a buffer that is gone: after `undo` of a write and `drop`, `redo` still puts the text in the file
- `new`, `copy`, `rename`, `move` and `delete` are not undone, also for several rows (`move 1-5 drafts`): they change files, not the text in files (`delete` goes to the trash)

## Editing in a window
A peek is a window into the part of a file you are working on: find the place, change the lines, and look again. `undo` takes a change back.

![A window into a chapter: a search, a change shown again by itself, and undo](docs/screenshots/shell-window.png)

**Find the place.** A window of 5 lines first, then a search moves it to the line, marked with `>`:

```
~/novel> peek chapter-3.md 1-5
...
~/novel> peek chapter-3.md /storm came
-^ chapter-3.md
   8  ## The storm
   9
> 10  The storm came from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v match 1 of 1, lines 8-12 of 14
```

**Change the lines, and see them change.** `change`, `insert`, `shift` and `lines` change the file. With the setting `autopeek` on (`set autopeek true`), the window is shown again after each change, as the file is now:

```
~/novel> change chapter-3.md +10 The storm came in from the west.
/home/anna/novel/chapter-3.md: line 10 changed
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v lines 8-12 of 14
~/novel> insert chapter-3.md +11 The first drops hit the glass.
/home/anna/novel/chapter-3.md: line 11 put in
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  The first drops hit the glass.
  12  Anna closed the shutters.
-v lines 8-12 of 15
```

**Take a change back.** `undo` puts the file back as it was before the last change, and `redo` does the change again:

```
~/novel> undo
Undone: insert chapter-3.md +11 The first drops hit the glass.
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  Anna closed the shutters.
  12  Then the lights went out.
-v lines 8-12 of 14
~/novel> redo
Redone: insert chapter-3.md +11 The first drops hit the glass.
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  The first drops hit the glass.
  12  Anna closed the shutters.
-v lines 8-12 of 15
```

**Go on changing.** The window follows each command that changed the file, so `.` is not needed (it shows the window again at any time):

```
~/novel> change chapter-3.md +12 Anna closed the shutters, one by one.
/home/anna/novel/chapter-3.md: line 12 changed
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  The first drops hit the glass.
  12  Anna closed the shutters, one by one.
-v lines 8-12 of 15
~/novel> shift chapter-3.md 14 +12
  12  Somewhere a door banged.
/home/anna/novel/chapter-3.md: line moved to line 12
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  The first drops hit the glass.
  12  Somewhere a door banged.
-v lines 8-12 of 15
```

**See what can be taken back.** `changes` lists the changes, the newest first, and `undo 2` takes back the two newest:

```
~/novel> changes
  1  shift chapter-3.md 14 +12
  2  change chapter-3.md +12 Anna closed the shutters, one by one.
  3  insert chapter-3.md +11 The first drops hit the glass.
  4  change chapter-3.md +10 The storm came in from the west.
~/novel> undo 2
Undone: shift chapter-3.md 14 +12
Undone: change chapter-3.md +12 Anna closed the shutters, one by one.
-^ chapter-3.md (peek again)
   8  ## The storm
   9
  10  The storm came in from the west.
  11  The first drops hit the glass.
  12  Anna closed the shutters.
-v lines 8-12 of 15
```

- The window keeps the place and the size: a line put in above the window moves the lines in the window down, as you see. `+`, `-`, `top`, `bottom` and a new search move it, and right after the window is shown, `Enter` on an empty line moves it down and `Shift+Enter` up (see [Peeking into a file](#peeking-into-a-file))
- `autopeek` is off by default: a change shows only the message, and `.` shows the window when you want it. `set autopeek true` turns it on, also for the next time Beeline starts (it is kept in the settings file, see [Settings file](Guide-to-settings-file.md)), and `set autopeek false` turns it off again
- `undo` keeps the last 50 changes while Beeline runs (the setting `undosteps`, 10 to 200), and never writes over a change made since by another program (see [Undo](#undo))

## Tags
![Two chapters given the tag draft and a research note the tag research, the files of draft listed, $tag following the note when it is peeked, and the tagged files with the tags of each](docs/screenshots/shell-tags.png)

A tag is a name you give files, to find them again: `tag add chapter-3.md draft`, and later `tag draft` lists the files with that tag, numbered, so `open 2` and `peek 2` take them at once. A file can have several tags, and a tag several files, in any folders:

```
~/novel> tag add chapter-3.md draft
Tagged draft: /home/anna/novel/chapter-3.md
~/novel> find chapter-*
  1  chapter-1.md
  2  chapter-2.md
  3  chapter-3.md
  4  chapter-4.md
~/novel> tag add 1,4 draft
Tagged draft: 2 files
~/novel> tag add notes/ferry.md research
Tagged research: /home/anna/novel/notes/ferry.md
~/novel> tag draft
  1  chapter-3.md
  2  chapter-1.md
  3  chapter-4.md
~/novel> tags
  draft     3 files
  research  1 file
```

| Command | What it does |
|---|---|
| `tag add file\|n name` | Give a file the tag: a name, a row of the last list, `$file` or `@` (the file worked on). Several rows at once: `tag add 2,4,7 draft`, `tag add 2-5 draft` |
| `tag name` | List the files with the tag, numbered, in the order they got it: the last list (`open 2`). The tag is then `$tag` |
| `tag` | List the files of `$tag` (`tag -l`: with the full paths) |
| `tag remove file\|n [name]` | Take the tag off the file, or every tag of the file without a name. A file that is not there any more can be given |
| `tag rename old new` | Give the files of a tag another name (`tag rename draft final`) |
| `tag clear name` | Take the tag off all files (asked first: it cannot be undone) |
| `tags` | List the tags, and how many files have each |
| `tags -f` | List the files with tags, and the tags of each, numbered (`open 2`) |
| `tags clear` | Take all tags off all files (asked first) |
| `tags filter text` | The files with any tag that have the text in the path (`tags filter chapter`), or whose name fits a pattern (`tags filter ch*.md`) |
| `tags -t text` | The files with any tag that have the text in a line, with the first line found (`tags -t storm`) |
| `tag name filter text`, `tag name -t text` | The same, in the files of one tag (`tag draft -t storm`); without a name, in those of `$tag` (`tag -t storm`) |

To find a file among the tagged ones, search them: by name with `filter`, by the text in them with `-t`, or both:

```
~/novel> tags filter chapter
  1  chapter-3.md  draft
  2  chapter-1.md  draft
  3  chapter-4.md  draft
~/novel> tags -t storm
  1  chapter-3.md:8  ## The storm
~/novel> tag research -t twice
  1  ferry.md:2  Jon Arvik runs it twice a day.
```

- `filter` finds the text in the path of a file, in any letter case, or a pattern for the file name (`*.md`), as `hist filter` does. `-t` finds the text in a line, in any letter case and with `*` and `?`, as `recent -t` does; only text files are read
- The rows keep the numbers of the whole list, so `open 4` opens row 4, at the line found. `filter` and `-t` together find the files that have both: `tags filter chapter -t storm`
- `tag draft filter ...` and `tag draft -t ...` make `draft` the `$tag`, as `tag draft` does; `tags ...` leaves `$tag` as it is
- A tag is letters, digits, `-` and `_` (`draft`, `chapter-3`, `to_check`), without blanks, and starts with a letter or a digit (a word starting with `-` is an option, as `-l`). The letter case does not matter: `Draft` is `draft`. `add`, `remove`, `rename`, `clear` and `filter` are not tags, and `tag rename draft draft` is refused
- On Linux and macOS a file name can have a tab or a line break in it: such a file cannot have tags, as it would break the line of `tags.txt`
- `tag add` leaves the last list as it was, so you can give more rows of the list a tag (`tag add 2 draft`, then `tag add 5 draft`)
- The files keep the tags when you rename or move them, and a copy gets the tags of what was copied (a directory copied: the tags of the files in it). A file you delete loses the tags
- The tags are kept in `tags.txt` in the data directory, a line for each file: the path, a tab, and the tags. You can change it in another program (or with the commands of Beeline after `protect off`), but it cannot be renamed, moved or deleted, as the other files Beeline uses
- `Tab` completes `add`, `remove`, `rename`, `clear` and the tags after `tag`, the file after `tag add` and `tag remove`, and the tags after it

### $tag: the tag you work with
`$tag` is the tag you work with, as `$file` is the file. `tag` alone lists the files of `$tag`, and `echo $tag` shows it. **It changes as you work, so check it before you use it**:

- `tag add` and `tag draft` set it: that is how you set it yourself
- When a command works on another file (`open`, `peek`, `file 2`, `rename` ...) and that file has tags, but not `$tag`, `$tag` becomes the tag the file got last, and Beeline says so: `  $tag = research` (above the lines of a peek)
- A file with `$tag` among the tags leaves `$tag` as it is, so `$tag` stays while you go through the files of a tag. A file without tags leaves it too

```
~/novel> tag draft
  1  chapter-3.md
  2  chapter-1.md
  3  chapter-4.md
~/novel> peek notes/ferry.md
  $tag = research
-> ferry.md
  1  # The ferry
  2  Jon Arvik runs it twice a day.
<- lines 1-2 of 2
~/novel> tag
  1  ferry.md
```

`$tag` is kept while Beeline runs. As Beeline sets `$tag`, no register can have the name `tag`: `reg tag x` is refused.

### A list of files to work through
A tag makes a list of files to come back to: pick the files from a search (or any list), work on them one at a time, and take each off the list when it is done. Here the letters with an old address are to be updated:

```
~/work> find -t "harbour road"
  1  letters/jon.md:1  Harbour Road 4 is old.
  2  letters/marit.md:1  Write to Harbour Road 4.
~/work> tag add 1,2 update
Tagged update: 2 files
~/work> tag update
  1  jon.md
  2  marit.md
~/work> open 2
-> marit.md
  1  Write to Harbour Road 4.
<- lines 1-1 of 1
~/work> +1= "Harbour Road 4" "Pier Street 9"
  1  Write to Pier Street 9.
/home/anna/work/letters/marit.md: line 1 changed
~/work> tag remove @ update
Tag update taken off: /home/anna/work/letters/marit.md
~/work> tag
  1  jon.md
```

- Give the rows as for `copy`: `tag add 1,4,7 update`, `tag add 2-5 update`. Files from more searches can get the same tag, so the list grows as you find them
- `tag update` lists the files again, numbered, from any directory: `open 2` opens one. After `tag update`, `$tag` is _update_, and `tag` alone lists the files tagged _update_
- After `open`, the last list is the file opened, so take the tag off the file you work on with `@` (or `%`): `tag remove @ update`. Then `tag` shows what is left
- The list is kept in `tags.txt`, also when Beeline is closed, and follows a file that is renamed or moved. `tag update -t text` searches only those files, and `tag clear update` takes the tag off all the files at once

### A quick list with grab
For a quick edit, `grab` keeps a list of files while Beeline runs, without a tag: grab rows of a list, work through them, and let each go when it is done. The list is not kept on the disk, so it is empty the next time you start Beeline. Use a tag for a list you want to keep:

```
~/work> find -t "harbour road"
  1  letters/anna.md:1  Harbour Road, she wrote.
  2  letters/jon.md:1  Harbour Road 4 is old.
  3  letters/marit.md:1  Write to Harbour Road 4.
~/work> grab 1,3
Grabbed: 2 files
~/work> grab
  1  anna.md
  2  marit.md
~/work> open 2
-> marit.md
  1  Write to Harbour Road 4.
<- lines 1-1 of 1
~/work> +1= "Harbour Road 4" "Pier Street 9"
  1  Write to Pier Street 9.
/home/anna/work/letters/marit.md: line 1 changed
~/work> grab remove @
Let go: /home/anna/work/letters/marit.md
~/work> grab
  1  anna.md
```

| Command | What it does |
|---|---|
| `grab 1,3`, `grab += 1,3` | Grab rows of the last list. `grab` always adds, so `grab += 1,3` is the same as `grab 1,3`. Give the rows as for `copy` (`1,3`, `2-5`, `1-3,7`), also with a blank after a comma (`1, 3`) or apart (`grab 1 3`), or files (`grab notes.md plan.md`, `grab %`). A file grabbed already is not added again. Only files are grabbed: a directory, and `$buffer` before it has a file, are refused |
| `grab` | List the files grabbed, numbered in the order they were grabbed. It is the last list: `open 2`, `split 1,2`, `diff 1 2`, `copy 1-3 backup` |
| `grab remove 2`, `grab remove @` | Let a file go. After `open` the last list is the file opened, so let it go with `@` |
| `grab clear` | Let all the files go |
| `$grab` | The full paths, one on each line, in the order they were grabbed: `open $grab[2]`, `split $grab[1] $grab[2]`. Beeline sets it: `reg` does not change it |

- The list follows a file that is renamed or moved, and a file deleted is let go
- `grab` is for the files of one sitting; a tag keeps the files in `tags.txt` until you take it off (see [A list of files to work through](#a-list-of-files-to-work-through))

## Registers
A register keeps a text or a path under a name, and `$name` puts it in any command:

```
reg docs ~/projects/novel/docs      a path (or a text: all after the name)
reg here .                          the directory you are in
reg plot #3                         the full path of row 3 of the last list
file plot.md > $plot                the full path of a file you name
reg note Buy more ink
copy plot.md $docs                  $docs is ~/projects/novel/docs
cd $here
insert todo.md bottom $note
```

`$file` follows the file the last command worked on, so it changes as you work. To keep a second file at hand while you work on another, put it in a register: the register keeps the path until you change it, whatever the commands do, and also after a restart:

```
peek notes.md                       $file is notes.md
file chapter-3.md > $other          chapter 3 in $other, $file still notes.md
lines notes.md 2 > $other bottom    line 2 of the notes put at the end of chapter 3
insert $other bottom The end.       and a line you type
```

- `file chapter-3.md > $other` keeps the full path, so `$other` works from any directory. The file must be there: a name typed wrong gets a message, and nothing is kept
- `file 3 > $other` keeps row 3 of the last list, and `reg other $file` the file you are working on
- A file name after `reg` is kept as the text you typed (`reg other chapter-3.md` keeps `chapter-3.md`, which works only in that directory): use `file ... > $other` for a file
- `reg -d other` takes the register away when you are done. Any name works: keep as many files as you need (`$draft`, `$outline`)

A register can also hold lines, collected from several places of a file, or from several files:

```
reg notes = First idea              set (the same as "reg notes First idea")
peek plot.md 12-14
reg notes += $peek                  the lines peek showed, added at the end
lines chapter-2.md 40-42 >> $notes  lines of a file added at the end
lines todo.md 7 >> $notes cut       ... and taken out of todo.md
reg notes += Remember the attic     a line added
insert ideas.md bottom $notes       all the notes put in a file
lines plot.md 3-5 > $notes          ">": the register is those lines alone
```

- `+=` and `>>` add to the end of a register, as lines (a missing register is created); `=`, `>` and `reg name text` set it. `$clip`, `$peek` and the other registers can be added (`reg notes += $clip`)
- A register of more than one line is put in as `$clip` and `$peek` are: `insert` and `change` put in all the lines, `reg` keeps them, `clip` copies them, `run` runs each line as a command and `echo` writes each line, and other commands refuse such a register. `reg` lists the first line and the number of lines, and `reg notes` shows all the lines
- In `registers.txt` the lines after the first start with a tab, so the file can still be edited by hand. The lines you collect are kept there until you take the register away (`reg -d notes`): the text of your files is in that file, in the data directory (never in the log)
- A text in quotes is kept without them: `reg docs "~/my docs"` keeps the path, so `copy plot.md $docs` takes it as one
- `reg` lists the registers, `reg docs` shows the value of one (alone on a line), `reg -d docs` takes it away, and `reg -d all` takes away every register
- `reg -t storm` finds the registers with a text in the name or in a line of the value, when there are many: as `find -t` takes a text (letter case alike, `*` and `?`). They are listed as `reg` lists them, and when the text is in a later line than the first, that line is shown under the row (`line 3: The storm came`). The names set by Beeline are searched too, under _Set by Beeline_. `reg -t` only shows: nothing is changed

```
~/novel> reg -t storm
  $chap3 /home/anna/novel/chapters/03-storm.md
  $notes First idea ...  (3 lines)
         line 3: The storm came at night
```

- `echo` writes a text with the `$names` put in, as the other commands put them in: `echo $file` shows the file the last command worked on, `echo $docs has $date` a line you write, with the values in it, and `echo $notes` all the lines of a register. `$$` is a `$`. A `$name` that is not a register is reported, and nothing is written. `echo` changes nothing: no file, not the last list, not `$file`. In a `run`, it writes a line between the steps (`echo Tidying the chapters`)
- A name starts with a letter, and has letters, digits and `_` (`docs`, `draft_2`); letter case does not matter
- `$name` is put in only for a register that is there: anything else stays as typed, so `insert prices.md bottom Ink costs $5` keeps the `$5`. `$$` is a `$`
- A path with a blank in it is put in quotes where a path is taken (`copy plot.md $docs` with _my docs_), and the text of `insert`, `change`, `reg` and `set` gets the value as it is
- `$clip` is the text `clip` copied last (see [Clipboard](#clipboard)): it is put in like a register, but you cannot set it, and it is not kept in the file
- Some names are set by Beeline, and put in as a register is:

  | Name | Value |
  |---|---|
  | `$pwd` | the directory you are in (`copy 3 $pwd`) |
  | `$prev` | the directory you were in before, where `cd -` goes (`copy notes.md $prev`, `ls $prev`). Kept while Beeline runs; before the first `cd` Beeline says there is none |
  | `$cmd` | the file of `again edit`, with the commands to fix and run (`replace $cmd insrt insert`, `run $cmd`). There while Beeline runs, after `again edit` |
  | `$buffer` | the buffer, in the place of a file (`peek $buffer`), and `$buffer[3]` line 3 of the buffer (see [Buffer](#buffer)) |
  | `%` | `$file`, written short, in the place of a file: `peek %`, `copy % backup` (see [Working on one line](#working-on-one-line)) |
  | `$file` | the file the last command worked on: opened, peeked, put lines in, made with `new` ... (`peek plot.md`, then `insert $file bottom Done`). It is kept when you leave Beeline, and with `startbuffer` false it is `$file` again the next time you start it, while the file is there (setting `lastfile`), and `$line` with it (setting `lastline`, while the file has that line). Work in the buffer counts as work on the file the buffer is written to. A list shown (`ls`, `hist`) does not change it. `file 3` makes row 3 of a list `$file` without peeking it, and `open 3` makes it `$file` and shows the lines |
  | `$line` | the line of `$file` the last command worked on (`words notes.md 12` makes it 12), or the line set with `line 12`. `$file` and `$line` together are `@` (see [Working on one line](#working-on-one-line)). Before there is a line, Beeline says that there is none yet |
  | `$cursor` | the place of the cursor, as `12:9` (see [Cursor and selection](#cursor-and-selection)) |
  | `$selection` | the place of the selection, as `12:9-20` |
  | `$selected` | the text selected: `find -t $selected` |
  | `$tag` | the tag you work with: set by `tag add` and `tag draft`, and by a file with tags you work on (see [$tag: the tag you work with](#tag-the-tag-you-work-with)) |
  | `$date` | today, as `2026-11-15` |
  | `$time` | the time now, as `14:05` |
  | `$now` | the date and the time, as `2026-11-15 14:05:33` (ISO 8601, the same in every language) |
  | `$calc` | the result of the last `calc` (see [Calculating](#calculating)) |
  | `$clip` | the text `clip` copied last |
  | `$peek` | the lines `peek` showed last, as they were then: `peek notes.md 4-6`, then `insert plan.md bottom $peek` puts them in another file (`+` and `-` change it, as they move the window) |
  | `$grab` | the files grabbed, in the order they were grabbed, one on each line (see [A quick list with grab](#a-quick-list-with-grab)) |
  | `$split` | the two files the last `split` showed, the upper first: `$split[2]` is the lower one (see [Two files at once](#two-files-at-once)) |
  | `$nav` | the files you worked on, the newest first, one on each line: `$nav[2]` is the file before the newest (see [Back and forward between files](#back-and-forward-between-files)) |
  | `$out` | the lines the last command wrote, as text (without the colors and the wrapping of the window): what it showed and what went wrong, also the lines not shown after `q` at a pause, up to the last 10000. A command that writes nothing (`cd`) leaves it as it was. In a script for `run`, the lines the command before wrote, and after the run all the run wrote. `get $out` brings the lines to the prompt (see [Editing lines in place](#editing-lines-in-place)), and `$out[3]` is line 3 |

  `insert log.md bottom $date Finished chapter 3` puts in a line with the date. The date and the time are written the same in every language. These names are not registers: `reg pwd x` and `reg -d date` are refused, and a line for such a name in `registers.txt` stays there, unused, as a line that is not a register. `reg` lists them after the registers, under _Set by Beeline_, with the values they have now (`$nav`, `$grab` and `$split` show the first file and how many there are: `nav` and `grab` list all the files), and `reg pwd` shows one. `$file` used before any command has worked on a file gets the message that there is no file yet, and `$$date` is the text `$date`
- Where they can be used: every register and name set by Beeline is put in before the command runs, so all commands take them. Only a value of more than one line (`$clip`, `$peek` or `$out` of lines, or a register with lines) is limited: `insert` and `change` put in the lines, `reg` keeps the lines, `clip` copies the lines, `run` runs each line as a command (not `$out`) and `echo` writes the lines, and other commands refuse such a register (nothing is changed):

  | | One line (`$pwd`, `$file`, `$line`, `$cursor`, `$selection`, `$date`, `$time`, `$now`, `$calc`, `$prev`, `$tag`, a register, and `$clip`, `$peek`, `$out` or `$selected` of one line) | More lines (`$clip`, `$peek`, `$out`, `$selected`, a register with lines) |
  |---|---|---|
  | `insert file top\|bottom\|+N $peek` | yes | yes, as lines |
  | `change file 3-5 $peek` | yes | yes: lines 3 to 5 become those lines |
  | `lines file 4 start\|end $date` | yes (`lines todo.md 4 end (done $date)`) | no: start and end add to one line |
  | `lines file 4-6 replace old $peek` | yes | no |
  | `lines $file 4-6 > other.md bottom`, `shift $file 4-6 Done` | yes: the file names and places | |
  | `find -t $peek` | yes: that text is looked for | no |
  | `reg note $peek`, `reg notes += $peek` | yes | yes: a register keeps lines |
  | `clip $peek` | yes | yes: all the lines |
  | `echo $peek` | yes | yes: all the lines are written |

  An empty `$clip`, `$peek` or `$out` is not taken by `change` (no text deletes the lines), and `insert` puts it in as a blank line. A value is put in when the command line starts: after `peek a.md 2-3`, `insert $file bottom $peek` puts the lines back into `a.md`; to put them in another file, give the name of that file (`insert b.md bottom $peek`)
- `Tab` completes the names of the registers after a `$` (and the names set by Beeline that have a value: `$clip` once something is copied, `$file` once a file is worked on), and after `reg`
- The registers are kept in the data directory (`registers.txt`), so they are there the next time. The file can be edited in another program: a line is the name, a tab, and the value. If the file changed since Beeline read it, it is read again before the next command, and `reg` points out lines that are not registers (no tab, or a name a register cannot have): Beeline keeps such lines at the end of the file, so you can correct the lines by hand. `reset` does not take them away (they are not settings), and the log has the names of registers, never the values

### A scratchpad for quick notes
A register makes a handy scratchpad: jot down a thought without leaving what you are doing, and without a file to open. `+=` adds a line at the end of the register (it is made the first time), and the register is kept in `registers.txt` in the data directory, so the notes are still there tomorrow:

```
reg scratch += Ask Anna about ferries    the first note: $scratch is made
reg scr                                  then Tab: reg scratch
reg scratch += Check the tide table      a blank and += after the name
reg scratch += $date: storm at night     $date and other $names put in
reg scratch                              all the notes, a line each
reg -t tide                              find a note, in any register
insert todo.md bottom $scratch           the notes put in a file
reg -d scratch                           done: the scratchpad taken away
```

- `Tab` after `reg` completes the name of a register: `reg scr` and `Tab` gives `reg scratch`, so a long name is quick to type. `Tab` leaves no blank after the name (`Tab` again gives the next register that fits): type the blank before `+=`
- `reg` lists the scratchpad with the first note and the number of lines (`$scratch Ask Anna about ferries ...  (3 lines)`), and `reg scratch` shows all the notes
- The notes are kept in plain text in `registers.txt`, which you can also edit in another program: the first note is on the line with the name, and each note after it on a new line that starts with a tab. Any name works: keep several scratchpads (`$ideas`, `$todo`)

### Results in a register
Some commands put what they find in a register named after `>` at the end, as `lines` does: `>` sets the register, and `>>` adds to the end of the register, as lines.

```
lines notes.md 4-6 > $notes         the lines
file chapter-3.md > $other          the full path of a file
calc 22 * 3500 > $words             a result (in $calc too)
again 3-5 > $tidy                   commands you typed, for run
find -t TODO > $open                the full paths of the rows of a list
insert todo.md bottom $open         ... put in a file, one per line
```

- The lists are `find`, `recent` and `hist` (also `hist filter draft > $h`): the list is shown as always, and the register gets the full path of each row shown, whatever the list shows (`-b`, `-f`). `recent` gives the paths of the files alone, and `recent -p` the paths of the files peeked. An empty list leaves the register as it was
- A name set by Beeline (`$calc`, `$file` ...) cannot be the register: it is refused, and nothing is kept
- The `$` after `>` stays the name: `calc 2 * 3 > $price` keeps 6 in `$price`, whatever `$price` held

### Lines of a register
A register can hold several lines. `$name[2]` puts in line 2 of the register, and `$name[2-4]` lines 2 to 4, numbered from 1 as the lines of a file:

```
find -t storm > $hits               the paths of the rows found, one per line
open $hits[3]                       the third file found, also after other lists
echo $notes[2]                      line 2 of $notes
insert todo.md bottom $notes[2-4]   lines 2 to 4, put in as three lines
```

- It works wherever a `$name` is put in, and for the names set by Beeline too: `$clip[2]` is the second line copied, and `$peek[3]` the third line of the last peek as it was shown (not line 3 of the file)
- An index past the end is refused, and the command is not run: `$notes[5] is past the end: $notes has 3 lines`. So are `$notes[0]` and `$notes[4-2]`, and an index without the `]` (`$notes[2`): the whole register is not put in for it
- Where one line is taken (a path, a line number), `$notes[2]` is one line even when `$notes` has several; `$notes[2-4]` is more than one line, and is taken only by `insert`, `change`, `reg`, `echo` and `clip` (`clip $notes[2-4]` copies them). To run some of the lines, put them in a register first: `reg some $notes[2-4]`, then `run $some`
- `$$notes[2]` is the text `$notes[2]`, as `$$` is a `$`. A `$name` that is no register stays as typed, the index too

### Values at a glance
`status` shows everything Beeline keeps for you, one section after another:

```
~/novel> status
Where you are:
  dir   /home/anna/novel
  @     chapter-3.md:12
  list  find (4)
  &     insert todo.md +7
  pb    storm
  $buffer: 0 lines, with no file yet (write notes.md gives it one)
Registers:
  $note  Buy ink
  $plan  Ask the harbour master ...  (3 lines)
Set by Beeline:
  $clip  --
  $peek  ## The storm ...  (5 lines, the last peek)
  $out   -> chapter-3.md ...  (7 lines, the last output)
  $nav   /home/anna/novel/chapter-3.md ...  (4 files worked on, the newest first, nav)
  $grab  --
  $split --
  $pwd   /home/anna/novel
  $prev  /home/anna
  $file  /home/anna/novel/chapter-3.md
  $line  12
  $cursor --
  $selection --
  $selected --
  $tag   draft
  $cmd   --
  $calc  --
  $date  2026-11-28
  $time  14:05
  $now   2026-11-28 14:05:33
Tags:
  draft  /home/anna/novel/chapter-2.md, /home/anna/novel/chapter-4.md
Saved peeks:
  storm  8-12  /home/anna/novel/chapter-3.md
Macros:
  1  pb storm
Hotlist:
  -  /home/anna/novel/
Languages:
  en  English, built in (in use)
  da  Dansk, 100% translated, next to the program
  de  Deutsch, 100% translated, next to the program
  ...
Spell files:
  dir  /home/anna/.local/share/Beeline/data/spell
  da   da.utf-8.spl
  en   en.utf-8.spl, word list en.utf-8.add (spelllang)
```

- Your own registers and the values Beeline sets (`$file`, `$line`, `$peek`, `$out`, `$clip`, `$date` ...) are in separate sections, so you can tell them apart
- Every name Beeline sets is listed, the same names as in `help names`: one with no value yet shows `--` (`$split` before any `split`). `$buffer` is under _Where you are_
- A value with several lines shows the first line and how many there are: `reg plan` shows it all. `tags -f`, `peek saved` and `hotlist` show each list in full, numbered
- A section with nothing in it says `(none)`
- Languages lists the languages you can pick with `set language`: English, built in, and each language file, with how much is translated and where the file is (next to the program, or in the data directory). Spell files lists the folder of the spell files and each language `spell` can check in, with any word list; `(spelllang)` marks the languages of the setting `spelllang`
- In the window the headings are in the color of the headings of `help`, and the names of the rows in another color, so the sections and the values are easy to tell apart
- While the buffer is `$file`, `status` shows `$file  $buffer`, not the path where Beeline keeps the buffer
- `status` only shows: the rows are not numbered, and `open 3` still takes a row of the list shown before it

## Calculating
![A word target worked out with calc, put in the outline, and a task made from $calc](docs/screenshots/shell-calc.png)

`calc` does simple calculations, and keeps the result in `$calc`, so it can be put in a file:

```
~/novel> calc 1250 * 1.25 + 80
1642.5
~/novel> insert budget.md bottom Total: $calc
~/novel> calc $calc / 12
136.875
```

- The signs are `+`, `-`, `*`, `/`, `%` (the remainder: `17 % 5` is `2`) and `^` (a power: `2 ^ 10` is `1024`), with parentheses: `(2 + 3) * 4`. `*`, `/` and `%` are calculated before `+` and `-`, and `^` before them all (`-2 ^ 2` is `-4`). Blanks do not matter: `calc 2+3*4` is `14`
- A number takes `.` or `,` as the decimal point (`1.5` or `1,5`; there are no thousands separators). The result is written with `.`, the same on every computer, and with at most 10 decimals: `10 / 3` is `3.3333333333`, `10 / 4` is `2.5`
- The calculation is exact for decimals: `0.1 + 0.2` is `0.3`. Only a power whose exponent is not a whole number, such as `2 ^ 0.5` (or a whole number above a billion), is as near as it comes
- `$calc` and the registers can be used in a calculation: `calc $calc * 2`, `calc $price * 3`. Each value counts as one number, as if in parentheses: with `$calc` at `-3`, `calc $calc ^ 2` is `9`, and a register holding `1 + 2` counts as `3`
- `calc 22 * 3500 > $words` keeps the result in `$words` too, so several results can be kept (`calc $words / 70 > $perday`), and `>> $results` adds it as a line
- `calc` alone shows `$calc`. It is kept while Beeline runs, as `$clip`, and is not a register: `reg` lists it with the names set by Beeline, but cannot set it or take it away
- At most 200 parentheses or signs can be inside each other (`((1))`, `--1`)
- When something cannot be calculated, `calc` says what and where (the place is counted after the `$names` are put in): `Not understood: 12x (position 3)`, `Division by zero`, `A ) is missing`. `$calc` then stays as it was

## Clipboard
`clip` copies paths, names, lines, words and whole files to the clipboard:

```
recent
clip 3                      the full path of row 3 (also: clip path 3)
clip name 3                 the name only (plot.md)
clip .                      the directory you are in
clip text todo.md           the whole text of a file
clip lines notes.md +40 10  10 lines from line 40 (also 40, 4-6, 4,7)
clip words notes.md 12 6-9  words 6 to 9 of line 12, as words numbers them
clip words notes.md 12 6-9 cut  the same, and then taken out of the line
clip lines notes.md 4-6 cut  lines 4 to 6, and then taken out of the file
clip $notes                 the value of a register, as it is
clip $notes[2-4]            lines 2 to 4 of the register
clip lines $notes 2-4       the same, as lines of a file (also 4,7, +3 5, a text)
clip text $notes            the whole register, as clip $notes
path                        the full path of $file
name                        the name of $file
```

`path` and `name` are short for `clip path $file` and `clip name $file`: after `peek`, `open`, `insert` or `new`, the file you are working on. Given a file or a row (`path 3`, `name plot.md`), they work as `clip path` and `clip name` on it. Before you have worked on a file, `path` alone says there is none yet.

What `clip` copied last is `$clip`, which puts it in a command, as a register does:

```
clip words notes.md 12 6-9  "text, that I want"
lines notes.md 20 at 15 "$clip "   put in at column 15 of line 20
word plan.md 3 2 after $clip       or after word 2 of a line in another file
clip lines notes.md 4-6     three lines
insert plan.md bottom $clip they go at the end of plan.md
clip name 3
insert todo.md top Read $clip
```

- It goes to the clipboard of the system, through the window, and/or to the paste bin file, as the settings `clipboard` and `pastebin` say (see [Settings file](Guide-to-settings-file.md#clipboard-and-paste-bin)); a text of any length. Beeline tells what was copied: the path, or how much. When another program holds the clipboard, Beeline says the text was not copied there (with the paste bin on, it still goes to the paste bin)
- With both turned off, the text is only kept for `$clip`, and Beeline tells how to turn them on
- `clip words` takes the words by the numbers `words` shows (`9`, `#9`, `#9:32`, `6-9`), and copies them as they are in the line: from the start of the first word to the end of the last, with what is between them (`text, that I want`), and without any punctuation before the first or after the last. With `-p` a word is all between blanks, punctuation too (`text,`), as for `words -p`. The file is a name, a row of the last list, `$file` or `@` (the file and the line worked on: `clip words @ 6-9`). It only reads the file: `$file`, `$line` and the last list stay as they were. It reads any text file, also one that is not UTF-8, which `words` and `word` do not take: count the words of such a line yourself
- `clip lines ... cut` copies the lines and then takes them out of the file, as `clip words ... cut` does with words: the lines are given as for `clip lines` (`4-6`, `4,7`, `+100 30`, a text in one line). The file is then `$file`, at the line after them. `undo` puts them back, and `$clip` keeps them. `clip lines notes.md cut` alone is the line with "cut" in it, copied
- `clip words ... cut` copies the words and then takes them out of the line, as `word ... delete` does: what is copied is what is taken out, with any pair of marks around the words (`**very** dark`). The line is shown without them, with the words numbered again, and it is then the line `@` points at. As with `word`, the file must be in UTF-8, and Beeline's own files are refused, and `undo` puts the words back; `$clip` keeps them. To put them in elsewhere, see [Moving words to another place](#moving-words-to-another-place)
- A register is copied as a file is: `clip $notes[2]` and `clip $notes[2-4]` copy those lines (an index past the end is refused, as everywhere), and `clip lines $notes ...` takes the lines as `clip lines` takes them from a file, a text in the line too (`clip lines $notes storm`). `clip text $notes` copies the whole register. `$file`, `$buffer` and the other names set by Beeline that are files stand for the file here, not for a register: `clip lines $file 4-6` copies lines 4 to 6 of `$file`
- `text`, `lines` and `words` take text files only. Lines copied are joined by line breaks, without one after the last
- `$clip` is kept in Beeline, not taken from the clipboard of the system: text copied in another program is pasted on the line with `Ctrl+V`. `$clip` is there until Beeline ends, and the next `clip` replaces it. Before the first `clip`, a command with `$clip` says that nothing is copied yet
- Lines copied, and the text of a file (`clip text`), are put in as lines by `insert` and `change` (`change plan.md 3-5 $clip`), blank lines and trailing blanks too. Other commands take one line, and refuse `$clip` when it has more. `change` does not take an empty `$clip` (a file of one blank line), as no text deletes the lines
- `reg` lists `$clip` after the registers, with the first line and the number of lines, and `reg clip` shows it all. `$clip` is not a register: `reg clip text` and `reg -d clip` are refused, and a line `clip` in `registers.txt` is kept there as a line that is not a register
- The log tells only that something was copied, and what kind (`clip: path`), never the text

## Questions
Beeline asks a question on one line, with the answers below:

```
Delete lines: Delete line 3 of letter.md?
  Y Yes  N No*: y
```

Type the letter or the number of an answer, or the answer itself. `Enter` alone takes the one with the star. Deleting a file or a directory, `write` over another file, `drop` with changes not written, `tag clear` and `tags clear` ask you to type `yes` in full, so a key typed by mistake cannot answer them.

## Running commands
`run` runs the commands of a register, or of a file, one after another, as if you typed them: a small script you keep and run again.

```
reg tidy = trim notes.md                        a register of commands, one a line
reg tidy += trim! page.md
reg tidy += insert log.md bottom $$date Tidied
run $tidy                                       runs the three, in order
run weekly.txt                                  the commands of a file
```

Commands you have typed can go in a register as they are: `again` lists them, the newest first, and `again 3-5 > $tidy` keeps numbers 3 to 5, the oldest first, so `run $tidy` runs them in the order you typed them. A `$date` in them is kept as typed, and put in when the register runs. `again 6 >> $tidy` adds one more at the end. This is the quickest way to make a script: do it once by hand, then keep it.

- One command on each line: each is done before the next one starts, so `info 1` after `recent -s` takes row 1 of that list. Two commands typed on one line are one command (`reg check recent -s info 1` gives `recent` the words `info 1`): add each with `reg check += ...`, or keep them with `again 1-2 > $check`. See [Make your own script](Guide-to-shell-tutorial.md#make-your-own-script) in the tutorial
- Each command is written out before it runs, as `again` does, so you see what is done. `run` stops at the first command that fails, and tells at which line: the commands after it are not run
- Questions are asked as for any command, except where a command says otherwise (`move` of rows is answered no in a script): `delete` and `change` without a text ask first
- A `$name` in a command is put in when that command runs. When you set the register, a `$name` is put in at once: write `$$date` to keep `$date` in the register, so that it is the date of each run (`reg tidy` shows what the register holds)
- A line starting with `#` is a comment, and blank lines are left out, in a register and in a file for `run`. The lines of text after `input` are the exception: they are put in as they are (see [Typing lines in](#typing-lines-in))
- `echo` in a register or file writes a line while it runs (`echo Tidied on $date`), to tell what was done
- In a script, `$out` is what the command before wrote, so `$out[3]` takes line 3 of it; after the run, `$out` is all the run wrote
- A file for `run` is a text file of commands, one a line. A register or file can run another (`run $more` in it); one that runs itself is stopped at 10 runs deep
- `run file` takes a path as other commands do: `run weekly.txt`, `run $pwd/weekly.txt`, `run $file` (the file the last command worked on) or a register that holds a path (`run $docs/weekly.txt`). `run $tidy` runs the lines of the register `tidy` itself
- `exit` in a run ends the run, not Beeline. `again 3`, `!3` and `!!` are not run in a run (`!!` would run the run again): Beeline says so, and the run stops there. `again` alone lists the commands there too
- `again` keeps `run $tidy`, not the commands it ran, so `!!` runs them all again
- `run -r 3 $tidy` runs the script 3 times in a row, from the first line each time, with the same words for `$1`, `$2` ... (`run -r 3 $check notes.md`). A command that fails stops all the rounds, and Beeline tells the line and the round (`run stopped at line 2 of $tidy, round 2 of 3`); a question answered no stops the rounds after it. The number can be a register (`run -r $n $tidy`), and a `run -r` in a script that runs with `-r` is refused, as the rounds would multiply. The number goes from 1 to 1000, as a script that runs cannot be stopped from the keyboard, and the options go before the register or the file, in any order (`run -r 3 -y $cmd`)

### Macros
`macro` keeps a command under a number from 1 to 64, and that number typed alone at the prompt, then `Enter`, runs it: a quick way to go back to a place in a file, or to repeat a change you make often.

```
~/novel> ps intro                         keep the window of a peek
~/novel> macro 1 = pb intro               the key 1 brings it back
~/novel> macro 2 = peek chapter-3.md +40
~/novel> macro 3 = run -r 3 $tidy
~/novel> macro 12 = run Do-Work.txt
~/novel> macro                            lists each key and the command kept for it
~/novel> macro filter do-work             lists the macros with do-work in the command
~/novel> 2                                runs macro 2: peek chapter-3.md +40
~/novel> macro -d 3                       takes the command off the key 3
```

- A key holds one command line, any command: a verbose command, a short form, a short program (`o3p1l20`), or `run $tidy` for a script of several commands
- The command is kept as typed: a `$name` in it is put in each time it runs, so `macro 4 = peek $file +1` peeks the top of the file you work on
- The command is written out, then runs as if you typed it: `undo` takes back what it changed, questions are asked, and `again` keeps the number you typed
- `explain 2` shows the command of the key 2, and `status` shows the macros too
- `macro` lists all 64 keys, with `-` for a key without a command. The list is longer than most windows, so it comes in pages, as any long output does (setting `paging`): `Enter` or `Space` shows the next page, and `q` stops. Before any macro is kept, `macro` says `No macros yet` instead of the list. `Tab` after `macro` offers `filter` and `-d`
- `macro filter text` lists only the macros with the text in the command, in any letter case, so a macro is easy to find by the file it uses: `macro filter Do-Work` finds `macro 12 = run Do-Work.txt`. A text with `*` or `?` is a pattern for the whole command: `macro filter run *.txt`
- The number takes nothing after it: `2 notes.md` is refused. Put `$file` or another `$name` in the command kept, and it is put in when the macro runs
- A macro cannot run another macro, so none runs itself, and `!!`, `!3` and `again` are refused in a macro (they would run the macro itself). `exit` in a macro does not leave Beeline, and says so. There is no macro `0`, `07` or `65`: the keys are 1 to 64, written without a `0` first
- In a script, a macro runs as a line of that script: `get` and `input -e` are refused there, and the lines after it are commands of the script, not text for `input`. `exit` in a script that a macro runs ends that script, as in any run
- The macros are kept in `macros.txt` in the data directory, one on each line: the number, a tab and the command. `forget` leaves them. The file can be edited by hand: blanks after the number do as the tab, and lines that are no macro are kept as they are. When a key has two lines, the first is used, and `macro 3 = ...` or `macro -d 3` takes both

### Fix a command and run it
A long command with a mistake at the start is easier to fix as a line in a file than on the prompt. `again edit` puts the command you typed last in a file, `$cmd`, and shows it. Fix it with the commands that change lines and words, and run it with `run $cmd`. `$file`, `$line`, `@` and the last list stay the file you work on, so you can go on with it after the command has run:

```
~/novel> insrt notes.md bottom The ferry came late, as it alwyas did in Octobr
Unknown command: insrt (help commands lists the commands)
~/novel> again edit
-> beeline-commands-4711.txt
  1  insrt notes.md bottom The ferry came late, as it alwyas did in Octobr
<- lines 1-1 of 1
~/novel> replace $cmd insrt insert
-> beeline-commands-4711.txt
  1  insert notes.md bottom The ferry came late, as it alwyas did in Octobr
<- 1 line of 1
/home/anna/beeline/data/temp/beeline-commands-4711.txt: 1 replaced, in line 1
~/novel> replace $cmd alwyas always
...
~/novel> replace $cmd Octobr October
...
~/novel> run $cmd
-> beeline-commands-4711.txt
  1  insert notes.md bottom The ferry came late, as it always did in October
<- lines 1-1 of 1
Run: Run these commands?
  R Run*  E Edit  C Cancel: r
insert notes.md bottom The ferry came late, as it always did in October
/home/anna/novel/notes.md: line 12 put in
```

![A command typed wrong put in $cmd with again edit, fixed with replace, and run after the question](docs/screenshots/shell-again.png)

- `run $cmd` shows the commands and asks before it runs them. `Enter` (or `r`) runs them. `e` (Edit) runs nothing and keeps `$cmd`, so you can change it further and `run $cmd` again. `c` (Cancel) runs nothing and deletes `$cmd`. `Esc` runs nothing either, and keeps `$cmd`
- `run -y $cmd` runs the commands at once, without the question. Other files and registers (`run tidy.txt`, `run $tidy`) are never asked about
- `again edit 3` takes command 3 of `again`, and `again edit 3-5` commands 3 to 5, the oldest first, a command on each line. `run $cmd` runs them one after the other (after the question), and stops at the first that fails
- Everything that changes a file works on `$cmd`, with the line given: `replace $cmd old new`, `words $cmd 1` and `word $cmd 1 11 replace always`, `change $cmd +1 ...` (the whole line), `lines $cmd 2 ...`, `insert` and `shift`, and `undo`. `peek $cmd` shows the file again
- What you do with `$cmd` leaves `$file`, `$line`, `@`, the last list, `$tag`, `$peek` and the window of peek (`.`, `+`) as they were, and the file is not put in the latest files. The commands that `run $cmd` runs work as typed, and change `$file` as they would at the prompt
- The file is in the folder `temp` in the data directory: `beeline-commands-` and the number of the running Beeline, so two Beelines at a time have a file each. A new `again edit` writes over it, and it is deleted when you leave Beeline (`exit`): what you typed stays on the disk only while Beeline runs. A file left behind when Beeline stops without `exit` (the computer turned off) is deleted the next time you leave Beeline. Before `again edit`, or after you leave Beeline, `$cmd` is not there, and Beeline says so
- `again edit` is for the commands typed at the prompt: in a `run` it is refused
- `$cmd` is changed with the commands of Beeline: `open $cmd` is refused. `delete $cmd` deletes it for good (not to the trash), as Cancel does. Undo goes on past the changes of a `$cmd` that is gone or written anew, so the changes to your files before it can still be undone

### Script with words
A script can take words when it runs, as a command does: write `$1` where the first word goes, `$2` for the second, and `$*` for all the words, and give the words after the register or file:

```
reg check = words $1 $2                 a script that takes a file and a line
run $check $file 12                     runs: words <the file> 12
reg tidy = trim $1
reg tidy += insert $1 bottom Tidied on $$date
run $tidy notes.md                      both commands on notes.md
run weekly.txt chapter-3.md             a file of commands takes words too
```

- `$1` stays as typed when the register is set (a name starts with a letter, so `$1` is never a register), and is put in when the script runs. A script whose commands take `$1` is refused without words, so `new $1` cannot make a file named `$1`; a `reg` line keeps `$1` as text, for a script that makes another (`reg check words $1 $2`)
- A script of one command without `$1` gets the words added at the end: after `reg test open`, `run $test $file` opens the file
- The words must fit: a script with `$1` and `$2` takes two words, and with `$*` at least as many as the highest `$n`. A script of several commands without `$1` takes no words. `$$1` is a `$1` as it is
- A word with blanks is put in as one, in quotes: `run $check "my notes.md" 3`. `$names` in the words are put in first, as `$file` above

A register of one line can also be the start of a command, like a short name you choose:

```
reg w words
$w $file 12                             runs: words <the file> 12
reg op open
$op plot.md                             runs: open plot.md
```

When the register starts with a command, the rest of the line is added after the command.

- A command typed without blanks (`a%+6`), a short program (`o3p1l20`), a letter of a short program alone (`u`) and a form of the cursor or the selection (`*e`, `~w`) count as commands too, and `!!` runs them again. A letter with words after it (`x 2`, `u turn`) is a note, and is never run
- A register that holds a path (`file x > $r`) or a text is no command: put the register in a command (`open $r`). A register of several lines is run with `run`
- A register with `+12!` can be the start of a command too (`reg w = +12!`, then `$w New text`). A register that already has the text (`+1 for the plan`) is not run when the name is typed alone, as the register can be a note: `run $r` runs it
- A name set by Beeline (`$file`, `$clip` ...) is not a command
- The words given to a script are put in once: a `$` in them stays a `$`, and a word with blanks and quotes in it cannot be given (the word would be split)
