# Changes

## v0.4.6 (not released)

- **`format page.html`** formats an HTML, CSS or XML file: the indents and where the lines break; the text, the tags and blank space that shows stay as they are. Beeline asks first, with how many lines change, and `undo` puts the file back. A file that cannot be formatted safely (a block never closed, XML that is not well-formed) is left as it is, with the line told. The formatters are those of Blyant. See [Formatting HTML, CSS and XML](Guide-to-shell.md#formatting-html-css-and-xml)

- **Spell checking**: `spell` checks a file with the spell files of Vim and Neovim, and lists the words that are not in the dictionary, numbered, with suggestions; the peeks of the file show them in red, underlined. `spell 3` fixes row 3: pick a suggestion, skip it, or add the word to your word list (`spell add Anna`), and `spell -a` goes through them all, one at a time, as one step of `undo`. Code, web addresses and tags are not checked, and in code only the comments and the strings. `spell da,en` checks in Danish and English, kept in the new setting `spelllang`. The spell files go in the folder `spell` of the data directory. See [Spelling](Guide-to-shell.md#spelling)

- **The text a search found is in color** in the window: in a peek after `peek notes.md /storm`, `/`, `?` or a row of `find -t`, every match in every line, as `words` colors the words found, so a word is easy to spot in a long line. Also in `print /storm`. A wildcard (`storm*night`) or a regular expression (`-x`) colors the whole part it matched. Only the window adds the color: `$peek`, `clip` and scripts get the same text. See [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)

- **`print` shows more of a file**: `print top`, `print middle` and `print bottom` show as many lines as there is room for in the window, `print all` all lines, and `print /storm` every line with _storm_, with the line numbers. A file first prints from another file, and `$file` stays as it was: `print notes.md 10-25`. In short programs: `p^`, `p:`, `p_`, `p*`, `p/storm`, and `p10-25 notes.md`. A sign right after `p` now goes with `print`: `p^` prints the top of `$file`, where it printed the line you are at and then showed the top of the file peeked last (`p@^` does that). A word after a short program of `p` is a file: `p4 notes.md` prints line 4 of notes.md, where `p4 extra` was refused. See [Working on one line](Guide-to-shell.md#working-on-one-line)

## v0.4.5 (2026-12-05)

- **Macros**: `macro 2 = peek chapter-3.md +40` keeps a command for the key 2, and `2` typed alone at the prompt runs it. The keys 1 to 9 each hold one command line, kept as typed, so a `$name` in it is put in when it runs. `macro` lists them, `macro -d 2` takes one off, `explain 2` shows what it runs, and `status` lists them. `!!` and `again` are refused in a macro, `exit` in it is told, and a macro in a script stays in the script. They are kept in `macros.txt` in the data directory, which can be edited by hand. See [Macros](Guide-to-shell.md#macros)
- **`run -r 3 $tidy`** runs a script 3 times in a row (1 to 1000), with the same words for `$1`, `$2` ... each time. A command that fails stops all the rounds, told with the line and the round, and a question answered no stops the rounds after it. The number can be a register, and a `run -r` in another is refused. See [Running commands](Guide-to-shell.md#running-commands)
- **`help` starts with the short forms**: `@`, `%`, the commands that start with a line (`+12 text`), the signs of `peek` and `again`, the short names and the letters of short programs, each with the command it runs (`h, hist  history: ...`). Then come all the commands, after a line that tells how they are written (`[...]`, `|` and `n`), the keys of the line typed, and the names set by Beeline. What a command does is in a column, and the window breaks a long text under that column, at any width; to `$out` and `clip` a row is one line. `help` with a short form shows its row first, then the rows of the command it runs (`help c`, `help @`, `help ^`). See [Commands](Guide-to-shell.md#commands)
- **The splash screen and `about` show the commands in a column**, in the color `help` gives commands, with what they do beside them (`set prompt mode  Change a setting`), so they are easy to tell from the text
- **`recent` lists the file you are peeking** as the first of the peeks, at the window shown now, so it can be brought back from the list after other commands. `recent -p`, then `open 2`, goes back to the file before. See [Recent peeks](Guide-to-shell.md#recent-peeks)
- **`clip lines ... cut`** copies lines to the clipboard and takes them out of the file, as `clip words ... cut` does with words: `clip lines notes.md 4-6 cut`. `undo` puts them back. See [Clipboard](Guide-to-shell.md#clipboard)
- **`print`, `retype` and `repeat`** are the full names of `p`, `c` and `&`, so every short form is the short way to type a command with a name: `help print`, `retype 4-6`, `repeat new text`. `c` is listed as the short form of `retype`, which types lines in place of lines, as `c` does; with a text after the lines it changes them, as `change` does
- **Short programs**: the commands used the most have a letter, and letters typed together in one word run one after another: `o10p1l20` opens row 10 of the last list and prints lines 1 to 20, `c4 New text` retypes line 4, `x4-6` cuts lines 4 to 6, `u` undoes and `U` redoes. `r` is `recent`, `h` is `history` (no longer `help`), and `d` lists the directory (`d -a`) or goes into a row (`d2`). A program has a number or a sign in it: a word of two or more letters alone (`dir`, `head`, `gg`) is no program, so a command of another program typed by habit edits nothing, and a text after a step that takes none is refused. `u 2` and `x 3-4` are the same as `u2` and `x3-4`. Each command is a step of `undo`, the first that fails or is answered no stops the program, and `Up` brings back the program as typed. A register can hold a program: `$op` runs it. See [Short programs](Guide-to-shell.md#short-programs)
- **`explain`** (`exp`) shows the commands a short program runs, without running them: `explain o10p1l20` shows `open 10` and `print 1-20`. `help x` tells the command a letter runs
- **One interpreter for every short form**: `hist`, `pb`, `a`, `i`, `&`, `+ 20`, `/storm`, `+12 text`, `!3` and `a%+6` are turned into the verbose command they are short for before it runs, as the short programs are, and `Tab` completes them as that command (`h -` as `history -`, `o plo` as `open plo`), so `explain` shows any of them (`explain hist -n` shows `history -n`, `explain !!` shows `again 1`). `peek + 20`, `peek / storm`, `peek /` and `peek ?` are the full forms of `+ 20`, `/storm`, `/` and `?` (`peek / and/or` searches a text that `peek /and/or` takes as a path), and `input before notes.md` of `i notes.md`
- **The keys of Vim that moved a peek are no longer commands**: `j`, `jj`, `k`, `kk`, `gg` and `G`. `+`, `++`, `-` and `--` move the window, and `^` and `_` go to the top and the end (`peek top`, `peek bottom`). The letters are free for the short programs
- **A place alone after `peek`** (`peek bottom`, `peek all`, `peek +`) is always a place in the file peeked last, also with a file of that name in the directory: that file is `peek ./bottom`
- **A letter alone is read as typed**: a capital is another letter (`U` is `redo`, `G` is no command). A command of more letters is read in any letter case, as before (`HELP`)
- **The commands have signatures**: the table of commands (`Commands.cs`) tells the forms each command takes, by the kind of each argument, and whether it can change files or ask. It is the base for a short command language, described in [docs/command-language.md](docs/command-language.md)
- **The line typed, in a window made narrower**, leaves nothing of the longer row it was drawn over: the prompt is shortened, and the row is written over to the last column

## v0.4.4 (2026-12-02)

- **`cursorbar`**: the cursor of Insert mode as a thin bar (as before), a thick bar, or a line along the bottom of the character: `set cursorbar thick`. See [Window](Guide-to-settings-file.md#window)
- **`p` shows the line you are at**, with its number: `p`, and `p 12`, `p 4-6` or `p @` for lines of `$file`. It is not a peek: the last peek, `$peek`, the last list and `$line` stay as they were. See [Working on one line](Guide-to-shell.md#working-on-one-line)
- **`frametitle`**: `set frametitle false` leaves the title and the directory out of the frame drawn in the cells (`frame` canvas), which then has the lines and the buttons alone. The frame of the system shows `Beeline` alone, without the directory
- **The icon of the window** comes back in the title bar after `set frame system`, when the frame was drawn in the cells (`frame` canvas) before
- **Settings in groups**: the settings file has its settings under headings (General, Clipboard and paste bin, Prompt and lists, Typing, Peek, Window, Texture, Kept by Beeline), and `set` lists them under the same headings, with the values in colors, as a peek of the file shows them. The guide to the settings file follows the same groups, and the splash screen tells about `set`. See [Settings file](Guide-to-settings-file.md)
- **A shorter prompt**: the setting `prompt` takes `short` (`~/../novel>`, as before), `full` (the whole path), `mode` (`[N]>`, the mode of the line typed), `arrow` (`>`) and `none` (the cursor alone). `[$buffer*]` and `[unprotected]` stay in each. It takes the place of `shortprompt`: `shortprompt=false` is read as `prompt=full`, and `set shortprompt false` still works. See [Prompt and lists](Guide-to-shell.md#prompt-and-lists)
- **Open files with Beeline**: Beeline opens the files it is started with, as other editors do: `Beeline notes.md`, `Beeline notes.md +12`, or "Open with" in the file manager. The installer for Windows adds Beeline to the `PATH` and to "Open with" for text and Markdown files, and on Linux `install-desktop.sh` puts Beeline in the menu of programs and in "Open With". See [Open files with Beeline](Guide-to-installation.md#open-files-with-beeline)
- **No portable version**: `Beeline-x-portable.zip`, which needed .NET installed and was started with `dotnet Beeline.dll`, is no longer made. The builds for Windows, Linux and macOS need nothing installed, and run from any folder. On other platforms, build Beeline from source (see [Building from source](Guide-to-installation.md#building-from-source))
- **`recent` lists the latest peeks** after the files: one row for each file, the newest first, and `open 10` (or `peek 10`) shows the window of row 10 again. `recent -p` lists the peeks alone, from row 1. They are kept for the next start, and written only when you peek another file or leave Beeline. See [Recent peeks](Guide-to-shell.md#recent-peeks)
- **`open` near the end of a file** fills the window: lines above the line are shown too, where only the last few lines were shown. `$line` stays the line
- **`pr` (`peek recall`) goes back to where you opened the file**: `open` and `peek` with a file keep the window they show, and after moving around in the file `pr` brings it back; `pr` again goes back to where you were. See [Back to where you opened the file](Guide-to-shell.md#back-to-where-you-opened-the-file)
- **Move or copy several files**: `move 1-5 drafts` and `copy 2,4,7 backup` take rows of the last list, as `tag add` does. `move` shows the rows and asks first; each row is told, and one that cannot be moved does not stop the rest. See [Moving several files](Guide-to-shell.md#moving-several-files)
- **Copy lines of a register**: `clip $notes[2-4]` copies lines 2 to 4 of a register, and `clip lines $notes 2-4` and `clip text $notes` take a register as they take a file. They were refused, or taken as a path. See [Clipboard](Guide-to-shell.md#clipboard)
- **`undo` takes back `write`**: a write over a file is a step, below what you typed in the buffer, so `undo` still takes back the typing first. Older changes of the file can be undone after it, where they were stopped with "has changed since". A file replaced with `write other.md` can be brought back. A write undone whose text is in no file stays in `redo` after other changes
- **`undo` past a file made again**: when a file or folder was deleted or renamed, and one is made with that name again (`write`, `new`, `rename`, `move`, `copy`), the older changes of that file (or of the files in that folder) are let go and told (a write undone that has the only copy of its text stays in `redo`), so `undo` goes on with the changes before them. It stopped there
- **`redo` keeps what you typed** when a buffer is dropped: the changes undone are redone from the files as they are
- **`words` on a long line** is fast: a line of 10,000 words took several seconds
- **Two Beelines at once**: the file and the line kept for the next start are always of the same Beeline. The line of one file could be kept with the file of the other
- **`set` on a settings file of an earlier version** keeps a value you changed by hand meanwhile (without `reload`)
- **`write` to a link to a file that is not there** is refused: on Linux and macOS it put a file in place of the link
- **`open` after the file was made shorter** by another program shows the last line, and `$line` is that line. `$line` could be past the end

## v0.4.3 (2026-12-01)

- **`Shift+Enter` breaks a line** while you type lines (`input`, `a`, `i`, `c`) or edit them (`get`, `input -e`): the line is broken in two at the cursor, and the second part comes to the prompt. See [Breaking a line](Guide-to-shell.md#breaking-a-line)
- **`.d` in `get` and `input -e`** never takes out a line of the file, also after a blank line was put in with `o` or `O`
- **Vim keys**: the cursor is never inside an emoji or an accented letter, so `x` does not damage it
- **Edit a part of a long line**: `g+12/text` (`get +12 /text`) and `a-e+12/text` (`input -e +12 /text`) bring the line to the prompt with the cursor on the text, in the middle of the row. `get` and `g` can be typed without blanks too (`g+12`). See [Editing a part of a long line](Guide-to-shell.md#editing-a-part-of-a-long-line)
- **Calmer output**: what a command shows is drawn as one picture, not line by line, so moving through a peek does not flicker. A command that takes longer is shown on the way
- **Preset `lush`**: a green cursor in Insert mode, and a texture in soft patches (without dither) that fades out over the whole width of the window
- **`Shift+Enter` moves a peek up**: on an empty line right after a peek, `Enter` moves the window down and `Shift+Enter` moves it up, both by `enterstep` lines
- **`..` has the lines typed in the middle**: the peek after `..` (`input`, `a`, `i`, `c`, `get`) shows the lines you typed with as many rows above as below, not at the top of the window. Near the top or the end of the file the window is full, and when the lines do not all fit, the last ones are shown
- **`again edit`**: `get`, `a` and `c` on `$cmd` that change nothing leave `$file` and `$line` as they were
- **`undo` after `drop`**: `undo` goes past the changes of a buffer that is gone, and takes back the changes to files before them
- **`$line` after nothing is changed**: after `get` with no line changed, and after `c` ended at once, `$line` is the first of the lines, not the line above. `i` and `a` ended at once leave `$line` as it was
- **`$tag` is told above a peek**: when `$tag` changes with the file, the line comes before the lines of the file, so the peek fits in the window
- **Resizing the window**: fixed rare errors that could end Beeline or stop it when the window was made smaller while a command wrote, and lines that were lost or mixed on the screen then

## v0.4.2 (2026-11-30)

- **First steps**: the tutorial begins with a short session: create a file, write in it, change it, and delete it. See [First steps](Guide-to-shell-tutorial.md#first-steps)
- **Commands that start with a line**: `+12 text` puts a line in `$file` as line 12, `+12! text` replaces the line, `+12= old new` replaces a text in the line, `+12> text` and `+12< text` add a text at the end and the start, `+12/text` finds words, `+12#` numbers the words, and `+12` alone shows the file from there. `+4-6`, `+4-6!`, `+4-6=`, `+4-6>` and `+4-6<` take several lines, and `+.` is the line you are at (`+. text`, `+.> text`). See [Commands that start with a line](Guide-to-shell.md#commands-that-start-with-a-line)
- **`pb` alone goes to a named peek**: when no window is saved without a name, `peek back` (`pb`) shows the one saved or brought back last, so `ps storm` and then `pb` works. See [Come back to a peek](Guide-to-shell.md#come-back-to-a-peek)
- **Color schemes**: `set colorscheme` changes all the colors of the window at once: `classic` (as before), `dracula`, `tokyonight`, `nord`, `monokai` or `ayu`. A frame drawn in the cells gets a color of the scheme, and the built-in looks have a scheme each
- **Presets**: `preset` lists three built-in looks, `classic`, `lush` and `dusk`, which change the font, frame, colors and texture alone. `preset save mine` keeps all your settings, `preset mine` loads them, and `preset mine look` only the look. `preset show` tells what would change, and `preset back` undoes the last load
- **The window fits the text**: after a change of the font, the font size or the frame (also with a preset), the window gets as large as the whole rows and columns in it, so no strip is left at the bottom and the right. A maximized window and full screen stay as they are
- **The last char of a long line**: a line wider than the window shows the char the cursor is on, also at the end in Normal mode, where the last char could be hidden
- **`open` alone**: `open` without a file shows `$file`, where you are in it, also after another list or in another directory. `open +12` shows it from line 12

## v0.4.1 (2026-11-29)

- **`..` ends input and peeks**: while you type lines (`input`, `a`, `i`, `c`, `get`), a line with only `..` ends as `.` does, and shows the lines typed as a peek, also in a new file and with `autopeek` off. In scripts and pasted text `..` is a line of text. See [Typing lines in](Guide-to-shell.md#typing-lines-in)
- **Find words in a line**: `words @ /keep*` shows the words of the line with the words found in color, and tells which they are (`found: #10`), ready for `word`. `words /` uses the last search of `peek`. See [Words in a line](Guide-to-shell.md#words-in-a-line)
- **Colors for `words`**: the numbers and columns of the words (`#2:6`) are cyan, so they stand apart from the words
- **All the matches of a search**: after `peek notes.md /storm`, the other lines with the text have a gray `>`, also when you move the window, so you see what `/` goes to. `/` and `?` go on from `$line`, the line found or the line you have worked on since, so they are right also after lines are put in above. See [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)
- **A bar beside a peek**: at the left of a peek that shows a part of a file, a bar tells where in the file you are, as a scroll bar does. Only the window draws it, so `$peek` and scripts are the same. `set peekbar false` turns it off. The mark `>` of a line found is magenta, so it is easy to see. See [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)
- **The last list, always in sight**: at the right of the line across the window, `list: recent (9)`, `list: ls novel (9)` or `list: plot.md` tells what a row number (`open 3`) is taken from. `set listline false` turns it off. See [Prompt and lists](Guide-to-shell.md#prompt-and-lists)
- **A row number after `peek saved`, `again` or `changes`**: when there is no such row to open or peek, the message says which command takes a row of that list (`peek back 1`, `again 1`)
- **A peek counts rows**: a long line that wraps takes several of the rows of a peek, and what there is no room for is cut, with `…` at the end, so a peek never stops at `-- More --` while you move around the file. `$peek` has the lines whole, lines you give (`peek notes.md 10-30`) are shown whole, and a script counts lines. See [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)
- **A peek fills the window**: `peeklines` is `auto` from the start, so a peek is as high as the window has room for, and follows the size of the window and the font. `set peeklines 15` gives a peek of at most 15 rows
- **`status`**: the values Beeline keeps, at a glance: where you are (the directory, `@`, `&`, `pb` and the buffer), your registers, the values set by Beeline in a separate section, the tags and their files, the saved peeks and the hotlist, the headings and the names in colors. See [Values at a glance](Guide-to-shell.md#values-at-a-glance)
- **A frame drawn in the cells**: `set frame canvas` replaces the title bar and border of the system with a frame drawn in the cells of the window, with the title (Beeline and the directory you are in) and buttons to minimize, maximize and close. `framestyle` chooses how it looks: `box` (a box around the window, the default), `bar` (a plain title row) or `line` (a title row drawn as a line). Drag the title to move the window; full screen hides the frame. See [Window](Guide-to-settings-file.md#window)
- **`input` with a first line**: a text after the place is the first line, put at the prompt to change before `Enter` puts it in: `a +45 some text` gives `$file:45> some text`. It works with `a`, `i` and `input`, after `+line`, `@`, `top`, `bottom` or a file and a place; in a script it is put in as the first line. See [Typing lines in](Guide-to-shell.md#typing-lines-in)
- **`autopeek` is off from the start**: a change shows only its message, and `.` shows the window when you want it. `set autopeek true` shows the window again after each change
- **JetBrains Mono is the font from the start**: the fonts have changed numbers, so `font 1` is JetBrains Mono and `font 2` Cascadia Mono (`set font 2` gives Cascadia Mono). A settings file of v0.4.0 keeps the number, so the font it shows is the other one
- **Texture in two colors**: `texturecolor` also takes five mixes of two colors, shown in soft patches where one color takes over from the other: `aurora` (green and purple), `ocean` (blue and teal), `sunset` (amber and magenta), `ember` (red and amber) and `frost` (cyan and white). `set texturecolor aurora` shows it at once. See [Window](Guide-to-settings-file.md#window)
- **Leave a line with `Esc`**: in `input`, `a`, `i`, `c` and `get`, `Esc` in Normal mode asks before it leaves the line (as it was), drops a new line, or ends `input` at an empty prompt. See [Leaving a line](Guide-to-shell.md#leaving-a-line)
- **The guide to the line editor** has a part on the [window](Guide-to-shell.md#window), and tells `peek`, `open` and `file` apart
- **Licenses in every download**: `LICENSE.txt`, and `THIRD-PARTY-NOTICES.txt` with the licenses of the software that comes with Beeline

**Fixed**
- `u` in Normal mode takes back also what was typed before the first `Esc`, in `input` and `get` too, and brings back a line emptied with `Esc`
- `Alt+F4` closes the window, as the close button does
- While you type lines, `.` left with `Esc` and `o` or `O` is a line of text: it ended the input, and what was typed next was read as a command
- Linux and macOS: a link in a linked folder, with `..` in it, writes the file the system opens, and an edit through a link can be undone
- A directory is not copied or moved into itself under another name: through a link, a junction or a drive letter made with `subst`
- `lines ... cut` to the same file under another name (a junction) is refused before the lines are copied
- `info` of a link tells the size and the dates of the file
- A setting written with a blank before `=` in the settings file is changed by `set`
- `$buffer` counts as changed while another program has it locked, so `drop` and `exit` still ask
- `write` asks before it replaces a file whose name differs in letter case only, on a drive that tells the two apart
- A damaged line in a list file is skipped
- `Enter` after a peek of a few lines skips no line, and tells the end of the file after `peek all` of a new file
- `/` goes on from a row of `find -t`, and after the file is renamed. A range mistyped (`peek notes.md 5-3`) leaves the marks of the search
- Emoji of several characters, flags and Devanagari are measured as wide as the window draws them
- `peek -w` of a line with thousands of tabs is quick
- `set frame canvas`: a click or a drag on the frame stays there, the buttons can be pressed almost to the edge of the window, and a title with wide characters is cut before the buttons
- `..` with nothing typed leaves the last list as it was
- The keys of Vim on the line: `Ctrl+R` in Visual mode could end Beeline, `cw` on an empty line goes to Insert mode, Insert mode left with nothing typed is no step of undo, and tabs pasted in Normal mode are kept
- `peek save` at the end of a file keeps no lines that are not there, and a window of lines given (`peek notes.md 3-8`) stays one when Beeline is started again
- The bar beside a peek is whole with `peekwrap` off, and a peek fits very narrow windows and long file names too
- With `set completion false`, a command pasted with lines after it keeps the first text, and a pasted `..` is text

## v0.4.0 (2026-11-28)

The first version of Beeline: a line editor in a window. You change files by typing commands at the prompt, and Beeline writes lines of text above it.

**Window**
- **A split window**: what the commands show scrolls in the upper part, and the line you type stays on the last row, in green. Between them are a line across the window (the setting `separator`), the info line (the setting `infoline`) and, if you want it, the path line (`pathline`), in gray. They stay in place when you scroll back and when the window is made larger or smaller. Each command typed is shown in the upper part after Enter, in green, so you can read back what you typed; so is the answer to a question. See [Prompt and lists](Guide-to-shell.md#prompt-and-lists)
- **The prompt** is the directory you are in, with only the last folder of a deeper directory (`~/../novel>`), so the line you type has room. `set shortprompt false` shows the whole path
- **The info line** tells the mode of the line you type (`INSERT`, `NORMAL`, `VISUAL`, `V-LINE`, in colors) and what `@`, `pb` and `&` stand for: `@ notes.md:43 | pb storm | & insert todo.md +7`
- **Scrolling back**: 1000 rows to scroll back to, with the mouse wheel or `Shift+PageUp` (the setting `scrollback`, 0 to 10000); `clear` (`cls`) empties them
- **Colored peeks**: the lines of a peek are shown in colors by the kind of file (Markdown, HTML, CSS, JavaScript, C#, Python, PowerShell, shell scripts, Typst and more), and a long line is broken at a blank, the rows after the first under the text. The markers have colors too: `->` blue, `<-` red, `-^` and `-v` yellow. The settings `syntaxcolors` and `peekwrap` turn them off. See [Colors and long lines in the window](Guide-to-shell.md#colors-and-long-lines-in-the-window)
- **Colors for help and for what went wrong**: `help` shows the headings and the commands in colors, and the messages of what went wrong are yellow
- **A texture behind the text**: a still pattern of dark shades, strongest at the right edge and fading out to the left. The settings `texture`, `texturecolor` (gray, green, amber, blue, darkblue, purple, magenta, pink, red, teal, cyan), `texturestrength`, `texturefade`, `texturedither` and `texturerows` change it. See [Window](Guide-to-settings-file.md#window)
- **The size and the font**: the settings `columns` and `rows` (100 and 32 from the start) give the size the window opens with; `set fontsize 22` (8 to 40) and `set font 2` (JetBrains Mono; `1` is Cascadia Mono) change the font at once. `set gutter 0` to `4` sets the blank columns at the left of the upper part
- **Full screen**: `Alt+Enter` or `F11` (on macOS `Ctrl+Cmd+F`), at any time
- **Closing the window**: the close button ends Beeline, as `exit` does. While a command runs, it ends first, so a directory copied or moved is never left half done

**Line you type**
- **The keys of Vim**: Insert, Normal and Visual mode (setting `editmode`, `vim` from the start). `Esc` goes to Normal mode, with the motions of Vim (`w`, `b`, `e`, `f`, `t`, `0`, `$` ...), `d`, `c` and `y` with a motion or a text object (`dw`, `ciw`, `yi"`), `x`, `r`, `~`, `p`, `u`, `v`, `viw`, `V` and counts; `k` and `j` bring back the commands typed. The cursor is a blue block in Normal mode and a green bar in Insert mode (settings `cursornormal` and `cursorinsert`). `help keys` lists the keys. See [Editing the line with Vim keys](Guide-to-shell.md#editing-the-line-with-vim-keys)
- **`p` puts what `clip` copied**: `y` also puts what it copies in `$clip`, and `p` puts `$clip` when it was copied after the last delete. `Ctrl+V` pastes, also in Normal mode
- **`Tab`** completes commands, files, the words after a command, and the values of a setting (`set editmode ` and `Tab` gives `vim`, then `plain`)

**Editing lines**
- **`get` (`g`) edits lines in place**: `g 20-37` brings lines 20 to 37 of `$file` to the prompt one by one, with their text; `Enter` writes a line and brings the next. `k` and `j` move between the lines, and `o` and `O` put in a blank line below or above, also while typing lines with `input`. See [Editing lines in place](Guide-to-shell.md#editing-lines-in-place)
- **`$out` and `get $out`**: `$out` holds the lines the last command wrote. `get $out` brings them to the prompt one by one, to take from them: `y` copies a part for `p`, and `Enter` takes the line to the prompt, to edit and run
- **`autopeek`**: after a command that changed the file peeked last (`insert`, `change`, `shift`, `undo` ...), the window of the peek is shown again, as the file is now. `set autopeek false` turns it off. See [Editing in a window](Guide-to-shell.md#editing-in-a-window)
- **The file left out is `$file`**: `trim`, `replace draft final`, `change 4-6 text`, `lines 4-6 upper`, `lines 1,3 upper`, `shift +12 Done`, `insert bottom text`, `words 12`, `word 12 9 replace wish` and `clip lines 4-6` work on `$file`, the file in the info line. See [Leaving out the file](Guide-to-shell.md#leaving-out-the-file)
- **`help`** starts with the commands used the most, and `help -t` finds a text in all of `help`

**Files and data**
- **An installer for Windows** (x64 and ARM64), beside the zip files: for the user without administrator rights, or for all users, with a start menu entry and an uninstaller. Every file of a release has a SHA256 checksum in `Beeline-0.4.0-checksums.txt`
- **Portable**: the settings and lists are kept in a `data` folder next to the program, so the folder of Beeline can be moved and run anywhere with the data. When the program folder cannot be written to, they are kept in "Beeline/data" in the user's application data
- **Beeline's own files are protected**: the data directory, the folders in it, the settings, the lists and the log cannot be renamed, moved, deleted or changed by the commands, also through a link; `protect off` allows it until Beeline ends
- **`clip`** puts a text of any length on the clipboard of the system and/or in the paste bin (the settings `clipboard` and `pastebin`); when another program holds the clipboard, Beeline says so
- **A search with a pattern that takes too long** (`find -x`, `peek -x`, `help -t`) gives up after a second for the whole command
- **On Windows, Linux and macOS** alike: on macOS, `Option` with a letter or digit types the character of the keyboard layout (`@`, `$`, `[` on many layouts), and `Option+Left` and `Option+Right` move a word; `Ctrl+Z` never closes the window
