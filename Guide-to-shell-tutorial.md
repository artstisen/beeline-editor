# Tutorial
Beeline is a line editor: you type a command at the prompt, at the bottom of the window, and Beeline writes the answer above it. It finds files, looks into them, copies and moves them, adds lines and ticks off tasks, without leaving the line you type on, and runs scripts of commands kept in registers or files.

Beeline keeps the file and the line you are at (`@`), and you change lines and words by number, and type lines into a file with `input`.

New to Beeline? Begin with [First steps](#first-steps): create a file, write lines in the file, change the lines, and delete the file. After that, this tutorial goes through a day of work on a small novel project, one task at a time. Each part shows what you type after the prompt, and what Beeline writes back. The last part, [Practice](#practice), has fourteen short steps to try on two new files, ending with editing in a window and `undo`. The [guide to the line editor](Guide-to-shell.md) describes all the commands in detail.

The project used in the examples is made up, so read along, or try the commands on files you have. [First steps](#first-steps) and [Practice](#practice) make the files they use, so you can type every command there. The project is in `~/novel` (`/home/anna/novel`):

```
novel/
  chapters/
    01-attic.md
    02-storm.md
  notes/
    places.md
  plot.md
  todo.md
```

## Start Beeline
Start Beeline (`Beeline.exe` on Windows, `./Beeline` on Linux and macOS): the window of Beeline opens, with the prompt at the bottom. Everything is typed there. Started with a file (`Beeline plot.md +12`, or "Open with" in the file manager), Beeline opens the file at that line (see [Open files with Beeline](Guide-to-installation.md#open-files-with-beeline)). The novel is in `~/novel`, so the first command goes there:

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
~/../Beeline> cd ~/novel
~/novel>
```

`set splash false` leaves the splash screen out.

The prompt shows where you are: `~` is your home directory, and a deeper folder is shown by name after `..` (`~/../chapters`).

- `set prompt mode` shows a short prompt (`>`, or the mode of the line typed with the keys of Vim, `[N]>`), `set prompt full` the whole path, and `set prompt short` goes back to the prompt Beeline starts with
- Beeline starts plain, with nothing else around the prompt: [Configuring Beeline](Guide-to-configuring.md) shows how to add a line across the window, the info line, the keys of Vim and a texture. The info line tells where you are: the file and the line (`@`, `line`), the cursor (`*`), the selection (`~`), how many files are grabbed (`grab`) and the lines of a split (`split`). These come later in this tutorial, and the examples here leave the info line out
- `help` shows the help overview, `help commands` lists the commands, `help shift` explains one command, `help -t start` finds the rows of `help` with _start_ in them, and `exit` (or `Ctrl+D`) leaves Beeline
- `set language de` switches Beeline to German (`en`, `da`, `nb`, `sv`, `es`, `fr`, `it`, `pl`, `nl` and `fi` are also available); the commands stay the same

The setting `startdir` is the directory Beeline starts in: `set startdir ~/novel`, or `set startdir last` to start where you left off. `open plot.md +12` makes `plot.md` the file you work on, at line 12, and shows the lines there.

## First steps
Five minutes with Beeline: create a file, write lines in the file, change the lines, and delete the file. The first steps work with `input` and `peek`; Beeline can also be used with `insert` and `print`, one command for each line, or by editing at the cursor: put the cursor in a line, and put a text in there (see [Three ways of working](Guide-to-shell.md#three-ways-of-working)). Make a folder to practice in first, and go into it (wherever you are, `home` takes you to your home directory):

```
~/../Beeline> home
~> mkdir letters
Made: /home/anna/letters
~> cd letters
```

**Create a file.** `new` makes an empty file. A name without an extension gets `.md` (Markdown, a plain text file):

```
~/letters> new letter
Made: /home/anna/letters/letter.md
```

The new file is the one you work on. Beeline calls it `$file`, and the info line (`set infoline true`) shows it after `@`.

**Write in it.** `input` lets you type lines, one after another. The prompt shows the number of the line you type. A line with only a `.` ends the typing:

```
~/letters> input
$file:1> Dear Marit,
$file:2> The boat comes on Friday.
$file:3> .
/home/anna/letters/letter.md: lines 1-2 put in
```

There is nothing to save: each line is written to the file when you press `Enter`.

**Look at it.** `peek` shows the lines, with line numbers. You use the numbers to change lines:

```
~/letters> peek letter.md
-> letter.md
  1  Dear Marit,
  2  The boat comes on Friday.
<- lines 1-2 of 2
```

**Change it.** Type `+`, the number of a line, and what to do with that line:

```
~/letters> +3 Anna
/home/anna/letters/letter.md: line 3 put in
~/letters> +2> Bring a coat.
  2  The boat comes on Friday. Bring a coat.
/home/anna/letters/letter.md: line 2 changed
~/letters> +2= Friday Sunday
  2  The boat comes on Sunday. Bring a coat.
/home/anna/letters/letter.md: line 2 changed
~/letters> +1! Dear Jon,
/home/anna/letters/letter.md: line 1 changed
```

| Typed | What it does |
|---|---|
| `+3 Anna` | Puts a new line in as line 3 |
| `+2> Bring a coat.` | Adds the text at the end of line 2 (`+2<` adds it at the start) |
| `+2= Friday Sunday` | Replaces _Friday_ with _Sunday_ in line 2 |
| `+1! Dear Jon,` | Replaces all of line 1 |

**Take a change back.** `undo` takes back the last change, and `peek` alone shows the same lines again:

```
~/letters> undo
Undone: change $file +1 Dear Jon,
~/letters> peek
-> letter.md
  1  Dear Marit,
  2  The boat comes on Sunday. Bring a coat.
  3  Anna
<- lines 1-3 of 3
```

`redo` makes the change again.

**Delete a line.** `change` without a text deletes the line. Beeline shows the line and asks first:

```
~/letters> change +3
-^ letter.md
  3  Anna
<- lines 3-3 of 3
Delete lines: Delete line 3 of letter.md?
  Y Yes  N No*: y
/home/anna/letters/letter.md: line 3 deleted
```

The `*` marks the answer `Enter` gives, here No.

**Rename the file, and delete it.** `delete` moves the file to the trash. It asks first, and only `yes` typed in full deletes:

```
~/letters> rename letter.md boat.md
Renamed: /home/anna/letters/boat.md
~/letters> delete boat.md
Delete file: Move "boat.md" to the trash?
  It can be found again in the trash (trash in the data directory)
  Type Yes to go ahead (anything else: no): yes
Moved to the trash: /home/anna/letters/boat.md
```

- To work on a file that is there already, type `ls` to list the folder, and `open 2` to open row 2 of the list
- A mistake on the line you type: `Backspace`, or the arrow keys. `Up` brings back the command you typed before
- `help` shows the parts of help (`help commands`, `help short`, `help all` ...), `help +12` the commands that start with a line, and `exit` leaves Beeline

The rest of this tutorial shows more of each step.

## Editing the line you type
The line you type is edited with the usual keys: `Left` and `Right`, `Ctrl+Left` and `Ctrl+Right` a word at a time, `Home` and `End`, and `Up` and `Down` for the commands typed before. `set editmode vim` gives the line the keys of Vim: the line starts in Insert mode, where you type as usual. `Esc` goes to Normal mode, where keys move on the line and change it, and the info line (when it is on) shows `NORMAL`:

- `b` and `w` go a word back and on, `0` and `$` to the start and the end
- `cw` changes a word, `dw` deletes it, `x` deletes a char, and `u` takes the change back
- `i` and `a` go back to Insert mode, before or after the cursor
- `k` and `j` bring back the commands you typed before
- `Enter` runs the line in any mode

So a long command with a slip in it is fixed without typing it again: `Esc`, `b` to the word, `cw`, the right word, and `Enter`. `help keys` lists all the keys, and `set editmode plain` goes back to the usual keys.

## Getting around
`ls` lists the directory you are in: the folders first, then the files, each with a number:

```
~/novel> ls
/home/anna/novel
  1  chapters/
  2  notes/
  3  plot.md
  4  todo.md
```

The numbers are the key to Beeline. A number given to a command means that row of the last list shown, so you seldom need to type a name. With `set separator true`, the line across the window tells what the last list is (`list: ls novel (4)`), and `status` tells it too (`list`). The list is kept until another list is shown, or a command works on a file (`open`, `peek`, `insert`, `copy` ...: that file then becomes the list, as row 1); `cd` into a directory, `clip` and `reg` leave the list as it is. See [Prompt and lists](Guide-to-shell.md#prompt-and-lists) for the details:

```
~/novel> cd 1
~/../chapters> ls
/home/anna/novel/chapters
  1  01-attic.md
  2  02-storm.md
~/../chapters> up
~/novel>
```

- `cd 1` goes into row 1, `cd chapters` does the same by name, and `cd ../other` or `cd ~/letters` take a path
- `up` goes to the directory above, `home` (or `cd` alone) to your home directory, and `pwd` shows where you are
- `cd -` goes back to the directory you were in before, as in bash, and `cd -` again takes you back: handy after `cd 3` on a file. Beeline keeps that directory as `$prev`, a name Beeline sets (see [Registers](#registers))
- `ls -a` also lists hidden files, which `ls` leaves out: names starting with `.` (such as `.gitignore`), and files marked hidden
- `ls -d` shows when each file was last changed, and `ls -s` how large it is: `ls -d -s` shows both. `ls -` and `Tab` offers the options
- `Tab` completes what you type: `cd ch` and `Tab` gives `cd chapters/`, and `Tab` again continues inside that directory. A hidden name is offered once you type the start (`.g` and `Tab` gives `.gitignore`). `Up` and `Down` bring back the commands you typed before
- `again` lists the commands you typed, numbered, and `again 3` (or `!3`) runs number 3 again; `!!` runs the last one. `!3` and `Tab` puts the command on the line, so you can change it first. The last 50 are also kept for the next time you start Beeline (`set commandhistory` changes the number); a command typed with a blank in front is not kept
- `Ctrl+Left` and `Ctrl+Right` move a word at a time on the line (`Option+Left` and `Option+Right` on macOS), and `Ctrl+A` and `Ctrl+E` to the start and the end. A long command can also be fixed in a file, with `again edit` (see [Scripts](#scripts))
- `open ` and `Tab` with nothing typed gives the file you changed last in this directory, and `Tab` again the one before it: a quick way to switch between the files you are working on. `open chapters/*storm*` and `Tab` gives `open chapters/02-storm.md`: `*` stands for any characters, and `?` for one
- `cd` on a file goes to the directory the file is in, and makes the file the last list, so `open 1` opens it:

```
~/novel> cd chapters/02-storm.md
In /home/anna/novel/chapters (the directory of 02-storm.md)
~/../chapters> up
```

A list longer than the window comes in pages: `Enter` or `Space` gives the next page, and `q` stops it.

## Looking into a file
`peek` shows the numbered lines of a text file (and never changes the file):

```
~/novel> peek plot.md
-> plot.md
  1  # Plot
  2  
  3  Anna finds a letter in the attic.
  4  The storm comes that night.
<- lines 1-4 of 4
```

- The lines come between two markers: the name of the file above them, and where the lines are in the file below them, so you can tell where a peek starts and ends. `->` and `<-` show that the top and the end of the file are shown; `-^` and `-v` show that the file has more lines above or below (`set markers false` leaves the markers out)
- `peek plot.md 40` shows the first 40 lines (as many as fit in the window when no number is given: `set peeklines 25` makes it 25), and `peek plot.md 100-120` lines 100 to 120
- `peek +` moves the last peek 1 line further down, and `peek ++` 5 lines (`set peekstep 2` and `set peekbigstep 10` change the steps); `peek -` and `peek --` go back up. Each one moves from the last window, so `peek +`, `peek +` goes on down the file. Shorter still: `+`, `++`, `-` and `--` alone on the line, also after a change to the file in between. `^` and `_` go to the top and the end of the file
- `+ 20` moves the window 20 steps (20 lines, unless the setting `peekstep` is changed), and `peek bottom`, `peek top`, `peek middle` or `peek 75%` move the window to that place in the file peeked last
- `peek all` shows the whole file peeked last, in pages, and leaves the window where it was: `.` and `+` go on from there
- `.` (or `peek` alone) shows the last peek again, as the file is now: a window into the lines you are changing. With the setting `autopeek` on (`set autopeek true`), it is shown again by itself after each change to that file
- Beeline keeps what `peek` showed last as `$peek`, a name Beeline sets: [Registers](#registers) shows how to put the lines in another file
- `peek save` keeps the window you are at, and `peek back` brings you back to it after you have moved around the file (`peek save storm` keeps one under a name, and `peek saved` lists them). `ps` and `pb` are short for them: `ps storm`, then `pb storm`. When you start Beeline again, `.` shows the last peek again
- `Enter` on an empty line right after a peek moves the window 2 lines further down, so you can read on in the file, and `Shift+Enter` moves it up (`set enterstep 10` takes bigger steps)
- The bar at the left of a peek tells where in the file you are: the thick part is the lines shown. After a search (`peek plot.md /storm`) the line found has a `>` in a bright color, the other lines with the text a gray one, and the text found is in color in each line
- To read a text without the line numbers, `set peeknumbers false` shows the lines alone, and `peek -n` shows the numbers again for one peek
- `peek chapters/02-storm.md +3 2` shows 2 lines from line 3. The file then becomes the last list, at that line, so `open 1` opens the file right there:

```
~/novel> peek chapters/02-storm.md +3 2
-^ 02-storm.md
  3  The storm came at night.
  4  The lights went out.
<- lines 3-4 of 4
~/novel> open 1
```

`info plot.md` shows the size and dates of a file, and for a text file the number of characters, words and lines, the encoding and the line endings.

## Finding files
`find` searches the directory you are in and the directories below it, by name, by a text in the files, or both:

```
~/novel> find storm
  1  chapters/02-storm.md
~/novel> find -t storm
  1  plot.md:4  The storm comes that night.
  2  chapters/02-storm.md:3  The storm came at night.
~/novel> find *.md -t attic
  1  plot.md:3  Anna finds a letter in the attic.
  2  chapters/01-attic.md:4  Anna climbed to the attic.
```

In a directory with many folders the paths get long: `find -b storm` shows the names only, and `find -f storm` the folder and the name. `info 2` then shows the full path of row 2.

```
~/novel> find -b storm
  1  storm.md (part-1/drafts)
  2  storm.md (scenes/drafts)
```

The results are a list like any other: `peek 2` shows the lines around the line found (marked with `>`), and `open 2` opens the file at that line.

After working on other things, `find` alone shows the last search again, from wherever you are, with the same row numbers. `find -r` searches again for the same, in the same directory, to see what is there now. In one file, `peek plot.md /storm` goes to the first line with "storm", and `/` to the next.

## Opening a file
`open` makes a file the one you work on (`$file`), and shows the lines, as `peek` does:

```
~/novel> open plot.md +3
-^ plot.md
  3  Anna finds a letter in the attic.
  4  The storm comes that night.
<- lines 3-4 of 4
```

`+3` shows the file from line 3, and makes line 3 the line you are at (`@`). In a file with fewer lines, it is the last line. Without a line, `open` shows the file you work on from the line you are at, and another file from the top. If the file does not exist, Beeline says so: `new` makes it.

`open` alone shows the file you work on, from the line you are at. Here `insert` puts a line in the file (see [Adding and changing lines](#adding-and-changing-lines)), and `open` then shows the file at that line:

```
~/novel> insert chapters/02-storm.md bottom She opened the letter.
/home/anna/novel/chapters/02-storm.md: line 5 put in
~/novel> open
-^ 02-storm.md
  5  She opened the letter.
<- lines 5-5 of 5
```

Here `open` shows `02-storm.md` at the line just put in. `open +2` would show it from line 2. The next day, `recent` lists the files you changed and the peeks you read last (see [History and hotlist](#history-and-hotlist)): `open 1` takes you back.

To switch between files, `<` goes back to the file you worked on before, at the line you were at, and `>` goes forward again. `nav` lists those files, the newest first. To see both files at once, `split` shows the file you are at above the file you worked on before it. See [Back and forward between files](Guide-to-shell.md#back-and-forward-between-files) and [Two files at once](Guide-to-shell.md#two-files-at-once).

After moving around in the file (`+`, `/text`), `pr` brings back the window `open` showed, and `pr` again goes back to where you were. `p` shows the line you are at, with the line number, and `p 4-6` shows lines 4 to 6 of `$file`: the window of the last peek stays as it was. `pp` prints the same lines again, as the file is now. `p_` (`print bottom`) shows the end of `$file`, as many lines as fit in the window, `p*` (`print all`) all lines, and `p/storm` (`print /storm`) every line with _storm_.

## Making, copying and moving
Beeline keeps your files safe: nothing is overwritten, and what is deleted goes to the trash.

```
~/novel> new scenes
Made: /home/anna/novel/scenes.md
~/novel> mkdir old
Made: /home/anna/novel/old
~/novel> copy plot.md old
Copied to /home/anna/novel/old/plot.md
~/novel> rename scenes.md scene-list.md
Renamed: /home/anna/novel/scene-list.md
~/novel> move scene-list.md notes
Moved to /home/anna/novel/notes/scene-list.md
```

- `new` makes an empty file (`.md` when no extension is given), and `mkdir` a directory. A new file shows up in `recent` at once
- `copy` and `move` take what to copy or move, and the directory to put it in; `rename` takes what to rename, and the new name. Rows work too: `copy 3 1` copies row 3 into row 1
- Afterwards the new place is the last list, so `open 1` opens it
- Several rows at once: `move 1-3 old` moves rows 1 to 3 of the last list (it shows them and asks first), and `copy 2,4 old` copies rows 2 and 4
- Put a name with blanks in quotes: `rename "old notes.md" notes.md`

`delete` asks first, and for a directory tells what is in it. Type the answer in full to go ahead:

```
~/novel> delete old
Delete directory: Move "old" to the trash?
  With all its content (files: 1, directories: 0). It can be found again in the trash
  (trash in the data directory)
  Type Yes to go ahead (anything else: no): Yes
Moved to the trash: /home/anna/novel/old
```

The trash is the folder `trash` in the data directory: `data`, then `cd trash` and `ls`. In the trash, the date and time of the delete are put in front of the name (`2026-11-15 14.02.11 old`), and `trash.txt` lists where each one was. To put a file back, `move` it to where it was, and `rename` the file to the old name.

## Adding and changing lines
`insert` adds a line of text to a file, for quick notes: at the `top`, at the `bottom`, or as line 12 (`+12`). The text is everything after the place, as you type it:

```
~/novel> insert plot.md bottom Then the phone rings.
/home/anna/novel/plot.md: line 5 put in
~/novel> insert plot.md +4 The letter is from her sister.
/home/anna/novel/plot.md: line 4 put in
~/novel> peek plot.md
-> plot.md
  1  # Plot
  2  
  3  Anna finds a letter in the attic.
  4  The letter is from her sister.
  5  The storm comes that night.
  6  Then the phone rings.
<- lines 1-6 of 6
```

`change` replaces a line (`+4`) or several lines (`4-6`, which become one line) with a text. Without a text, the lines are shown, and deleted when you answer yes:

```
~/novel> change plot.md +4 The letter is from her mother.
/home/anna/novel/plot.md: line 4 changed
~/novel> change plot.md 6
-^ plot.md
  6  Then the phone rings.
<- lines 6-6 of 6
Delete lines: Delete line 6 of plot.md?
  Y Yes  N No*: y
/home/anna/novel/plot.md: line 6 deleted
```

`lines` changes the text of lines but keeps what is already there: `start` puts a text at the start of a line, and `end` at the end:

```
~/novel> lines plot.md 4 start Draft:
  4  Draft: The letter is from her mother.
/home/anna/novel/plot.md: line 4 changed
~/novel> lines plot.md 4 unstart Draft:
  4  The letter is from her mother.
/home/anna/novel/plot.md: line 4 changed
```

- `start` and `end` put a blank between the text and the line. For a text that must touch the line, write it in quotes: `lines plot.md 4 end "!"`
- `unstart` and `unend` take the text off again, and `lines plot.md 3-5 replace letter note` replaces a word in lines 3 to 5
- `lines plot.md 3-5 remove " (draft)"` takes a text out of lines 3 to 5, and `lines plot.md 4 at 5 "old "` puts a text in at column 5 of line 4 (`words` shows the column each word starts at). In quotes, `""` is a quote: `lines plot.md 4 remove """"` takes every `"` out of line 4
- `lines plot.md 3-5 sort` sorts lines 3 to 5 A to Z (`sort -d`: Z to A), and `lines plot.md 1 upper` makes line 1 UPPERCASE (`lower`: lowercase)
- A text in quotes is put in exactly as written, with no blank added: `lines todo.md 5-7 start "> "` makes lines 5 to 7 a quote
- `lines todo.md 5-7 tasks` makes lines 5 to 7 tasks (`- [ ] `), and `bullets` and `numbers` make other Markdown lists; `unlist` takes the markers off

To write several lines at once, `input` takes the lines you type and puts them in after the line you are at, until a line with only a `.`:

```
~/novel> peek plot.md +4 1
-^ plot.md
  4  The letter is from her mother.
-v lines 4-4 of 5
~/novel> input
$file:5> The ferryman knows.
$file:6> He has always known.
$file:7> .
/home/anna/novel/plot.md: lines 5-6 put in
```

- Each line is written when you press `Enter`, and `undo` takes them all back in one step
- `input plot.md` puts the lines at the end of that file instead, after the last line (`input plot.md top` and `input plot.md +12` put them at the top or as line 12)
- `a` is short for `input`, and `i` (`input before`) puts the lines in before the line you are at
- A text after the place is the first line, at the prompt to change: `a +5 The ferryman knows.`
- With the keys of Vim (`set editmode vim`), `Esc` twice asks before dropping a line you do not want (`Drop this line? (y/n)`), and at an empty prompt before ending `input`. With the usual keys, `Esc` empties the line, and `Ctrl+C` leaves it. See [Leaving a line](Guide-to-shell.md#leaving-a-line)
- `input -e plot.md +4` puts line 4 at the prompt to change, and the lines you type after it go in below it. With a text, the cursor starts there: `a-e+4/letter` is `input -e +4 /letter`
- `c plot.md 4-5` (`retype`) shows lines 4 and 5, and the lines you type then take the place of those lines: one line can become several. With a text after the lines, `c` is `change` (`c plot.md +4 New text`)
- The commands that start with a line, from [First steps](#first-steps), work on any line of `$file`. `+.` is the line you are at: `+.> Again.` adds to the end of that line. `+4#` numbers the words of line 4, and `+4` shows the file from there (see [Commands that start with a line](Guide-to-shell.md#commands-that-start-with-a-line))
- `+_ The end.` puts a line in after the last line of `$file`, and `+^ # Notes` before the first. Inside a line, `select /mother` selects the word, `~! aunt` types over it, `*! " Mary"` puts a text after it at the cursor, and `pp` prints the lines printed last again, as they are now (see [Cursor and selection](Guide-to-shell.md#cursor-and-selection))
- After that, `peek plot.md /storm` also puts the cursor on _storm_, `*e` (`cursor wordend`) takes the cursor to the end of the word, and `~b` (`select to back`) selects back to the start of the word: the peek and `print` mark what is selected with a line of `^`
- `&` (`repeat`) repeats the last `insert`, `change`, `retype`, `word`, `lines` or `cursor put` with a new text: after `insert plot.md bottom Then the phone rings.`, `& Nobody answers.` goes in below that line
- The line commands can also be typed without blanks: `a+4` is `a +4`, and `peek%` is `peek %`
- Text copied in another program can be pasted at the prompt of `input`: each line of the text goes in as a line, so a whole paragraph goes in at once. A pasted line that is only `.` ends `input`, so look for one first. `clip lines plot.md 4-9` copies lines the other way, to the clipboard, to paste somewhere else (see [Clipboard](#clipboard)). See [Pasting lines in](Guide-to-shell.md#pasting-lines-in)
- `blank 3` puts in three blank lines after the line you are at, to make room, and `lines plot.md 1-200 squeeze` turns each run of blank lines into one blank line
- `lines plot.md 4 join` puts line 5 at the end of line 4, with a blank between, as `J` in Vim; `lines plot.md 4-7 join` makes lines 4 to 7 one line
- `lines plot.md 4 break from` breaks line 4 in two the other way: _from her mother_ starts a new line 5 (`word ... break` does it by the number of a word, below)
- `..` in place of `.` ends the typing and peeks the lines you typed, in the middle of the window, with the lines around them
- A typo in the line you just typed: `.u` alone on the next line brings the line back without the last word, `.e` brings the whole line back to change, and `.d` deletes the line. A typo further up: `.p` shows the lines typed, numbered, and `.e 13` brings line 13 back (`.d 13` deletes it); or `.k` goes back up a line at a time, and `.j` down. `.?` lists the dot commands
- `lines plot.md 4 dup` copies line 4 right below it (`lines plot.md 3-5 dup 2`: two copies of lines 3 to 5), and `lines plot.md 3-5 > plot.md bottom` copies them to the end of the same file

To change one word, without typing the line again, see the words of the line numbered, and change a word by number:

```
~/novel> words plot.md 4
-> plot.md, line 4
  #1:1 The  #2:5 letter  #3:12 is  #4:15 from  #5:20 her  #6:24 mother
<- 6 words
~/novel> word @ 6 replace aunt
   4  The letter is from her aunt.
/home/anna/novel/plot.md: line 4 changed
-> plot.md, line 4
  #1:1 The  #2:5 letter  #3:12 is  #4:15 from  #5:20 her  #6:24 aunt
<- 6 words
```

- `@` is the file and the line of the last command: after `words plot.md 4`, `word @ 6 replace aunt` is `word plot.md 4 6 replace aunt`
- In a long line, `words @ /aunt` colors the words you look for, and tells the numbers: `<- 6 words, found: #6`
- `word @ 5 before rich` puts a word in front of word 5, `after` after it, and `delete` takes it out
- `word @ 1-2 upper` makes words 1 and 2 UPPERCASE (`lower`, `title` too)
- `word @ 4 break` breaks the line in two before word 4: _from her aunt._ starts a new line, with the words numbered (after a break, `@` is the new line: `words plot.md 4` goes back to line 4), so `word @ 3 break` breaks that one again
- `word @ 6 move before 2` moves word 6 before word 2, with the numbers `words` showed, and `clip words @ 2-3` copies words 2 and 3 to the clipboard and `$clip` (see [Clipboard](#clipboard)), to put in elsewhere (`word @ 6 after $clip`). `clip words @ 2-3 cut` also takes them out of the line, to move them to another line or file
- `shift` moves lines (more in [Todo list](#todo-list)): `shift @ up` moves the line up one, and `@` follows, so `shift @ up` again moves the line further. `shift -s plot.md Ideas down` moves a whole section, with the heading
- The full stop after `mother` stays where it is: punctuation is not part of a word. With `-p` a word is all between blanks, so `word -p @ 6 replace aunt!` takes the full stop too, and the line ends with `her aunt!`. Use `-p` on both or on neither: `words -p` can number the words differently (a `-` alone is a word with `-p` only), and Beeline refuses `word` without `-p` after `words -p` of the same line when the numbers differ

`undo` takes back the last change of the text in a file (`insert`, `input`, `get`, `change`, `c`, `lines`, `word`, `replace` ...) while Beeline is running. `redo` makes the change again, and `changes` lists the changes. `peek` first to be sure of the line numbers. The line endings and any byte order mark of a file stay as they were, and these commands never change Beeline's own files (the settings, the lists, the registers).

To replace a name everywhere in a file, use `replace`. With `-n` it first shows what would change, and asks: `y` replaces, and `Enter` alone (No) leaves the file as it is. `undo` takes a replace back:

```
~/novel> replace -n plot.md Anna Maren
-^ plot.md
  3  Maren finds a letter in the attic.
-v 1 line of 7
/home/anna/novel/plot.md: 1 would be replaced, in line 3
Replace: Replace them in plot.md?
  Y Yes  N No*: y
/home/anna/novel/plot.md: 1 replaced, in line 3
```

`replace plot.md Anna Maren` (without `-n`) replaces at once, without asking.

`replace -i` replaces in any letter case (`anna`, `ANNA`).

## Changing lines in place
`get` (`g` for short) brings lines to the prompt one by one, with the text, to change where they are. After the `replace` above, `plot.md` is the file you work on, so `g +3` brings line 3:

```
~/novel> g +3
$file:3> Maren finds a letter in the attic, under a loose board.
/home/anna/novel/plot.md: line 3 changed
```

The line came as `Maren finds a letter in the attic.`, and the end was typed before `Enter`. `g 3-6` brings lines 3 to 6, one after another: `Enter` on a line you leave as it is writes nothing. With the keys of Vim, `k` and `j` go up and down the lines, and `o` puts in a new line below.

What a command wrote can be taken back to the prompt too. `get $out` brings the lines the last command wrote, one by one: after `find -t storm`, `get $out +3` brings line 3 of what `find` wrote, and `Enter` puts it at the prompt, to change and run. With the keys of Vim, `j` goes down the lines and `yiw` copies a word. Nothing is written by `get $out`.

In a long line, give a text to start at: `g+3/letter` brings line 3 with the cursor on _letter_, and the text around it in view (see [Editing a part of a long line](Guide-to-shell.md#editing-a-part-of-a-long-line)).

`Shift+Enter` breaks the line in two at the cursor, also while you type lines with `input`: the second part comes to the prompt, to go on in (see [Breaking a line](Guide-to-shell.md#breaking-a-line)).

## Editing at the cursor
The third way of working puts the cursor in a line and changes the text there, without typing the line again. `+3:15` puts the cursor at column 15 of line 3, on _letter_, and `*! "faded "` puts a text in there: the cursor goes after it, as when typing:

```
~/novel> +3:15
  3  Maren finds a letter in the attic, under a loose board.
                   ^
~/novel> *! "faded "
  3  Maren finds a faded letter in the attic, under a loose board.
                         ^
/home/anna/novel/plot.md: line 3 changed
```

`~e` selects from the cursor to the end of the word, and `~! note` types over it:

```
~/novel> ~e
  3  Maren finds a faded letter in the attic, under a loose board.
                         ^^^^^^
~/novel> ~! note
  3  Maren finds a faded note in the attic, under a loose board.
                             ^
/home/anna/novel/plot.md: line 3 changed
```

- `*w`, `*e` and `*b` move the cursor by words, `*d` and `*u` by lines, and `*/text` to the next place with a text. `peek plot.md /storm` also puts the cursor on _storm_
- `&` puts another text in at the cursor, after the one before: `*! "old "`, then `& "small "`
- `*20! -` puts a text in 20 times, `*p` puts in what you copied (`$clip`), and `*\` breaks the line at the cursor
- `undo` takes a change back, and puts the cursor and the selection back where they were. Type `undo` twice here: the first takes _note_ back, with _letter_ selected again, and the second takes _faded_ back, with the cursor on _letter_. Line 3 is then as it was, for the next steps
- See [Cursor and selection](Guide-to-shell.md#cursor-and-selection) for all of it

## Short programs
Many commands also have a letter, and letters typed together in one word run one after another: a short program. `o4p1l3` opens row 4 of the last list and prints lines 1 to 3. `explain` shows what a program runs, without running it:

```
~/novel> ls
~/novel> o4p1l3                  open 4, then print 1-3
~/novel> explain o4x2-3
o4x2-3 runs:
  open 4
  clip lines % 2-3 cut
```

- `x` cuts lines, and `%` is `$file`, the file worked on: `o4x2-3` would open row 4 and cut lines 2 to 3 of that file
- Each command of a program is a step of `undo`, and the first that fails, or that you answer no, stops the program
- A program has a number or a sign in it: a word of letters alone (`dir`) is no program, so `dir`, typed out of habit from another program, runs nothing
- `help short` lists the letters, each with the verbose command the letter runs (see [Short programs](Guide-to-shell.md#short-programs), and [Grammar of short programs](Guide-to-shell.md#grammar-of-short-programs) for what each part of a program is)

## Working in a buffer
To change a file and write it only when you are done, read it into the buffer. The changes go to the buffer, and `write` writes the file once:

```
~/novel> buffer plot.md
$buffer: 7 lines from /home/anna/novel/plot.md, which is not changed until write
~/novel> c +3
-^ $buffer
  3  Maren finds a letter in the attic, under a loose board.
-v lines 3-3 of 7
$buffer:3> Maren finds the letter under the floor.
$buffer:4> .
$buffer: line 3 changed
~/novel [$buffer*]> write
$buffer written to /home/anna/novel/plot.md (7 lines)
```

- While you work on the buffer it is `$file`, so `%`, `@`, `a`, `c` and `&` work on it, and `plot.md` is not touched before `write`
- The prompt shows `[$buffer*]` while the buffer has changes not written, and `exit` asks before leaving (the close button of the window does not ask). Nothing is lost: the buffer is kept for the next start
- `undo` after `write` takes back the typing in the buffer first, and then the write: the file is as it was
- `diff` alone shows what `write` would change in the file, as `git diff` does, before you write it, and `diff plot.md old/plot.md` shows the lines that differ between two files
- `drop` throws the buffer and the changes away. `buffer new` (`e new`) starts an empty buffer, and `write chapter-2.md` gives it a file
- When Beeline starts and there is no buffer, it makes an empty one, as a scratchpad for a quick note. The buffer is `$file` at the start: `a` types lines into it, and `write notes.md` writes them to a file
- `e` and `w` are short for `buffer` and `write`

## Todo list
![A task added with insert, and ticked and moved under Done with shift!](docs/screenshots/shell-todo.png)

`todo.md` is a list of tasks under headings:

```
~/novel> peek todo.md
-> todo.md
   1  # Week 46
   2  
   3  ## Todo
   4  
   5  - [ ] Rewrite chapter two
   6  - [ ] Check the dates
   7  - [ ] Call the editor
   8  
   9  ## Done
  10  
  11  - [x] Outline
<- lines 1-11 of 11
```

`shift` moves lines to another place in the same file, such as under a heading. `shift!` also ticks any task boxes on the lines it moves. Once the dates are checked:

```
~/novel> shift! todo.md 6 Done
  10  - [x] Check the dates
/home/anna/novel/todo.md: line moved to line 10
Task boxes ticked or unticked: 1
```

A text from the line finds it, so you don't need to look up the line number:

```
~/novel> shift! todo.md "Call the editor" Done
  9  - [x] Call the editor
/home/anna/novel/todo.md: line moved to line 9
Task boxes ticked or unticked: 1
~/novel> peek todo.md
-> todo.md
   1  # Week 46
   2  
   3  ## Todo
   4  
   5  - [ ] Rewrite chapter two
   6  
   7  ## Done
   8  
   9  - [x] Call the editor
  10  - [x] Check the dates
  11  - [x] Outline
<- lines 1-11 of 11
```

- The lines go right under the heading, so the newest come first. `Done+` puts them at the end of the section instead: `shift! todo.md Rewrite Done+`
- `shift!` on a ticked line unticks it, so a task moved back is open again: `shift! todo.md Outline Todo`
- Several lines move together, in the same order: `shift todo.md 5-7 Done`, `shift todo.md 5,8,10 Done`
- Other places: `+3` (before line 3), `top` and `bottom`
- `shift` without `!` moves the lines as they are, for any kind of list: scenes in an outline, items in a shopping list
- `Tab` after the lines completes the headings of the file

At the end of the week the finished tasks go to a separate file. `lines` copies lines to another file, and with `cut` moves them there:

```
~/novel> new done
Made: /home/anna/novel/done.md
~/novel> lines todo.md 9-11 > done.md bottom cut
  1  - [x] Call the editor
  2  - [x] Check the dates
  3  - [x] Outline
/home/anna/novel/done.md: lines 1-3 put in
/home/anna/novel/todo.md: 3 lines taken out
```

- Without `cut` the lines are copied, and stay where they were
- The places are the same as for `shift` (`top`, `bottom`, `+12`, a heading or `Heading+`), but in the other file. The lines are given the same way too, also `+9 3` (3 lines from line 9)

You don't have to type the file and the line each time. `@` stands for the file and the line the last command worked on, so you can find a line once and go on with it:

```
~/novel> peek todo.md /Rewrite
-> todo.md
  1  # Week 46
  2
  3  ## Todo
  4
> 5  - [ ] Rewrite chapter two
  6
  7  ## Done
  8
<- match 1 of 1, lines 1-8 of 8
~/novel> insert @ - [ ] Check the map
/home/anna/novel/todo.md: line 6 put in
~/novel> lines @ end (chapter 4)
  6  - [ ] Check the map (chapter 4)
/home/anna/novel/todo.md: line 6 changed
~/novel> shift @ up
  5  - [ ] Check the map (chapter 4)
/home/anna/novel/todo.md: line moved to line 5
~/novel> echo $file $line
/home/anna/novel/todo.md 5
~/novel> shift! @ Done
  9  - [x] Check the map (chapter 4)
/home/anna/novel/todo.md: line moved to line 9
Task boxes ticked or unticked: 1
```

- The search makes line 5 `@`. `insert @` puts the new task after it, and `@` goes on to the line put in
- `lines @ end` adds a text to that line, and `shift @ up` moves the line one line up, and `@` goes with the line, to line 5
- `$file` and `$line` are the two parts of `@`, so `echo $file $line` shows where it is
- `shift! @ Done` ticks the task and moves it under _Done_
- `@` also works with `words` and `word` (see [Adding and changing lines](#adding-and-changing-lines)), `change` and `peek`. `line 3` points it at line 3 of `$file`, and after `new` it is the top of the new file, so `insert @` writes the first line. More examples are in the guide to the line editor: [Working on one line](Guide-to-shell.md#working-on-one-line)

## Registers
A register keeps a path or a text under a name, and `$name` puts it in any command. Registers are kept until you remove them, even when Beeline is started again.

Use `.` to keep the directory you are in, and `#` to keep a row of the last list:

```
~/novel> cd chapters
~/../chapters> reg chap .
  $chap = /home/anna/novel/chapters
~/../chapters> up
~/novel> ls
/home/anna/novel
  1  chapters/
  2  notes/
  3  done.md
  4  plot.md
  5  todo.md
~/novel> reg plot #4
  $plot = /home/anna/novel/plot.md
```

Or keep a text, everything after the name:

```
~/novel> reg note Check the dates in chapter two
  $note = Check the dates in chapter two
~/novel> reg
  $chap /home/anna/novel/chapters
  $note Check the dates in chapter two
  $plot /home/anna/novel/plot.md
Set by Beeline:
  ...
  $pwd  /home/anna/novel
  ...
```

Then use them anywhere:

```
~/novel> copy $plot $chap
Copied to /home/anna/novel/chapters/plot.md
~/novel> insert todo.md +5 - [ ] $note
/home/anna/novel/todo.md: line 5 put in
~/novel> cd $chap
~/../chapters>
```

A register is also the way to keep a second file at hand. `$file` follows the file the last command worked on, so it moves as you work, but a register stays as you set it:

```
~/novel> peek notes/places.md 1-2
-> places.md
  1  # Places
  2  The lighthouse keeper hums.
-v lines 1-2 of 5
~/novel> file chapters/02-storm.md > $other
  $other = /home/anna/novel/chapters/02-storm.md
~/novel> lines notes/places.md 2 > $other bottom
  6  The lighthouse keeper hums.
/home/anna/novel/chapters/02-storm.md: line 6 put in
```

`file chapters/02-storm.md > $other` keeps the full path of chapter 2 in `$other`, and leaves `$file` as it is (`places.md`). `lines` then puts line 2 of the notes at the end of chapter 2, which becomes `$file`. `$other` is chapter 2 until you change it. `file 3 > $other` keeps a row of the last list, and `reg other $file` the file you are working on.

- `reg -d note` removes a register, and `reg -d all` removes every register
- `reg -t storm` finds the registers with _storm_ in the name or the value, when there are many
- `calc 22 * 3500 > $words` keeps a result under a name, so several can be kept (`$calc` holds only the last)
- `forget` clears what Beeline keeps (the commands typed, also those kept for the next start, `$clip`, `$peek`, the last peek and the recent peeks, `$out`, `$calc`, what `&` repeats, the last search, the undo steps, the cursor and the selection), after asking; the registers and the peeks saved with `peek save` stay
- Put a path with blanks in quotes: `reg docs "~/my docs"`
- `Tab` completes the names of the registers after a `$` and after `reg`
- `status` shows everything at a glance: where you are, the registers, the values set by Beeline, the tags, the saved peeks, the macros, the hotlist, and the languages and spell files
- A register of several lines gives one line with an index: `find -t storm > $hits` keeps the paths of the files found, and `open $hits[2]` opens the second, also after other lists. `$notes[2-4]` is lines 2 to 4
- A register makes a scratchpad for quick notes: `reg scratch += Call Anna` adds a line each time, and `reg scratch` shows them. The registers are kept in `registers.txt` in the data directory, so the notes are there the next day
- A register can collect lines from several places: `peek plot.md 3-4`, then `reg notes += $peek`, and `lines todo.md 6 >> $notes` adds a line from another file. `insert ideas.md bottom $notes` puts all the lines in a file
- Beeline sets some names itself: `$pwd` is the directory you are in, `$file` the file the last command worked on, `$calc` the result of the last `calc` (`calc 1250 * 1.25`, then `insert budget.md bottom Total: $calc`), and `$date`, `$time` and `$now` the time now. `insert todo.md bottom $date Called the editor` puts in a line with the date, and `peek plot.md` then `insert $file bottom The end` adds to the file you looked at

## Clipboard
`clip` copies paths, names, lines, words and whole files to the clipboard:

```
~/novel> ls
...
~/novel> clip 4
Copied to the clipboard
  /home/anna/novel/plot.md
~/novel> clip name 4
Copied to the clipboard
  plot.md
```

- `clip .` copies the path of the directory you are in, `clip text plot.md` the whole text of a file, `clip lines plot.md +3 2` two lines from line 3, and `clip $note` the value of a register
- The copy goes to the clipboard of your system, the paste bin file, or both, as the settings `clipboard` and `pastebin` say. The paste bin keeps what was copied, one copy after another: `set pastebin true` turns it on

`$clip` puts what you copied last in a command, as a register does. Copied lines go in as lines:

```
~/novel> clip lines plot.md +3 2
Copied to the clipboard
  Lines 3-4 of /home/anna/novel/plot.md
~/novel> new ideas
Made: /home/anna/novel/ideas.md
~/novel> insert ideas.md bottom $clip
/home/anna/novel/ideas.md: lines 1-2 put in
```

- `$clip` is kept until Beeline ends: it is not read from the clipboard of your system. To paste text copied in another program, use `Ctrl+V`
- `reg` lists `$clip` after the registers, and `reg clip` shows the whole text

## History and hotlist
Beeline keeps the files you made or changed, and the directories you want to go back to:

```
~/novel> recent
  1  plot.md      2026-11-15 14:02
  2  02-storm.md  2026-11-15 13:40
Peeks:
  3  02-storm.md  1-18
@ 02-storm.md:5   list: recent (3)
$nav 2   $grab 0   $split 0
~/novel> hot add
Added to the hotlist: /home/anna/novel
```

- `hist` (or `h`) lists the files you have made or changed (newest first), and `recent` (or `rec`, `r`) the latest nine. `help short` lists all the short forms. `open 1`, `peek 1` and `cd 1` work in each list
- `recent -t storm` shows only the latest files with _storm_ in a line, and the line, as `find -t` does; `recent -t *` shows the first line of each file, a quick look at what the files hold. `hist` takes `-t` too
- `recent -s` adds the size of each file, `recent -f` shows the folder before the name (`novel/plot.md`), and `recent -n` sorts the list by name. They work together (`recent -n -f -s`), and with `hist` too
- The lists show names only. `info 1` tells where the file of row 1 is and shows the size and dates, and the list stays, so `info 2` and `open 2` work after it. `hist -l` shows the full paths
- Under the peeks, `recent` tells where you are: the file and the line `@` is at, the last list, and how many files `$nav`, `$grab` and `$split` hold
- `recent` also lists the latest peeks, after the files: `open 3` brings you back to the lines you were reading in the file of row 3. `recent -p` lists the peeks alone, the file you are peeking first, so `recent -p`, then `open 2`, goes back to the file you peeked before this one. Each file has one row
- `hot` lists the directory hotlist, and `cd 2` goes to row 2. `hot add` adds the directory you are in, and `hot remove 2` takes row 2 off

## Tags
Give files a tag to find them again, wherever they are: `tag add` and the tag, then `tag` and the tag lists them, numbered:

```
~/novel> tag add plot.md draft
Tagged draft: /home/anna/novel/plot.md
~/novel> tag add chapters/02-storm.md draft
Tagged draft: /home/anna/novel/chapters/02-storm.md
~/novel> tag draft
  1  plot.md
  2  02-storm.md
~/novel> open 2
```

- A file can have several tags: `tag add plot.md ferry`. `tags` lists the tags, and `tags -f` the tagged files and the tags of each. `tags -t storm` finds the tagged files with _storm_ in a line, `tags filter chapter` those with _chapter_ in the path, and `tag draft -t storm` searches only the files tagged `draft`
- `tag add 2,4 draft` gives rows 2 and 4 of the last list the tag, and `tag add @ draft` the file you work on
- `$tag` is the tag you work with, and `tag` alone lists the files of `$tag`. `$tag` changes when you work on a file that has other tags (Beeline says so: `$tag = ferry`), so check `$tag` with `echo $tag` before you use the tag
- `tag remove plot.md draft` takes the tag off, and `tag rename draft final` renames it on all files. A file keeps the tags when you rename or move it, and a copy gets the same tags
- For a list you need only while you work, `grab 1,3` grabs rows of a list, and `grab` lists them: see [A quick list with grab](Guide-to-shell.md#a-quick-list-with-grab)

## Tidying files
`trim` removes blank space at the end of the lines of a file:

```
~/novel> trim plot.md
/home/anna/novel/plot.md: No blank space at line ends
~/novel> trim notes/places.md
/home/anna/novel/notes/places.md: Lines trimmed: 4
```

In a Markdown file, two spaces at the end of a line of text are a line break, and `trim` keeps them; `trim!` removes those too. `undo` puts the file back.

`format page.html` puts the indents and the line breaks of an HTML, CSS or XML file in order, after a question, and `undo` puts it back (see [Formatting HTML, CSS and XML](Guide-to-shell.md#formatting-html-css-and-xml)).

## Checking the spelling
`spell` lists the words of a file that are not in the dictionary, numbered, with suggestions. It uses the spell files of Vim and Neovim: copy `en.utf-8.spl` into the folder `spell` of the data directory first (see [Languages and spell files](Guide-to-shell.md#languages-and-spell-files)). Make a file with two typos, and check it:

```
~/novel> new typos
~/novel> insert typos.md top The harbur was quiet at nigth.
~/novel> spell typos.md
  1  1 #2  harbur  harbor, harbour, Harbor
  2  1 #6  nigth  night, ninth, nigh
2 misspelled words in typos.md (en): spell 1 fixes row 1, spell -a goes through them
~/novel> spell 1 2
   1  The harbour was quiet at nigth.
/home/anna/novel/typos.md: line 1 changed
~/novel> spell 2
  1  The harbour was quiet at nigth.
Spelling: nigth in line 1
  1 night  2 ninth  3 nigh  4 neath  5 neigh  6 nifty  s skip*  a add: 1
   1  The harbour was quiet at night.
/home/anna/novel/typos.md: line 1 changed
```

- A row is the line and the number of the word in the line (`1 #6`: line 1, word 6)
- `spell 1 2` takes suggestion 2 of row 1. `spell 2` shows the line and asks: a number takes a suggestion, `s` or `Enter` skips the word, and `a` adds it to your word list
- `spell add Maren` adds a name to your word list, so it is not listed again
- The peeks of the file show the words in red, underlined, until `spell off`, and `undo` takes a fix back
- `spell da,en` checks in Danish and English, and the setting `spelllang` keeps the languages for the next time
- `delete typos.md` deletes the file again

## Settings
`set` shows all settings or one setting, or changes one:

```
~/novel> set peeklines
  peeklines = auto
~/novel> set peeklines 30
  peeklines = 30
~/novel> set startdir ~/novel
  startdir = ~/novel
```

`reset` puts all the settings back to the defaults (it asks first). Your files and lists are kept. `set name value` changes one setting.

The window has settings too:

- `set fontsize 22` makes the text larger, and `set font 2` takes the other font built in (Cascadia Mono in place of JetBrains Mono)
- `set columns 120` and `set rows 40` give the window that size
- `set colorscheme nord` changes all the colors (`dracula`, `tokyonight`, `nord`, `monokai`, `ayu`, or `classic` back), and `set monochrome green` shows them in one color tone (`off` back)
- `set texture true` puts a texture behind the text, and `set texturecolor teal` gives it another color
- `set frame canvas` draws the frame of the window in the cells, as a box with the title in the top line (`set framestyle bar` or `line` for a title row)
- `Alt+Enter` or `F11` switches to full screen and back, and the mouse wheel or `Shift+PageUp` scrolls back to what was shown before

Presets change many settings at once. `preset` lists them, and three looks are built in. Try one, and go back if you do not like it:

```
~/novel> preset dusk
dusk: 10 settings changed (preset back undoes it)
~/novel> preset back
preset back: 10 settings changed (preset back undoes it)
```

A built-in look changes the font, the frame, the colors and the texture, and nothing else. `preset save mine` keeps all your settings as a preset, `preset mine` loads it, and `preset mine look` takes only the look (see [Presets](Guide-to-shell.md#presets)).

You can also change settings in the settings file itself. `data` goes to the data directory of Beeline, where the file is (`~/beeline/data` when Beeline is in `~/beeline`). When you edit it in another program, `reload` uses what you saved, without starting Beeline again:

```
~/novel> data
~/../data> reload
Settings and registers read again
```

The registers are kept in the same directory, in `registers.txt` (a name, a tab, and the value on each line). When you edit that file, Beeline reads it again automatically before the next command.

## Scripts
A register can hold commands, one per line, and `run` runs them: a small script you keep (`run weekly.txt` runs the commands of a file). `reg note` writes the value of a register, and `echo $note` writes the value inside a line you write (`echo $file was changed on $date`): a quick way to see a value, or what a command will get. Write `$$date` for a date that is put in when the script runs, not when it is kept:

```
~/novel> reg tidy = trim plot.md
  $tidy = trim plot.md
~/novel> reg tidy += insert done.md bottom - [x] Tidied on $$date
  $tidy = trim plot.md ...  (2 lines)
~/novel> run $tidy
trim plot.md
/home/anna/novel/plot.md: No blank space at line ends
insert done.md bottom - [x] Tidied on $date
/home/anna/novel/done.md: line 4 put in
```

- Each command is written out before it runs, and `run` stops at the first one that fails
- `run weekly.txt` runs the commands of a file in the same way: one per line, and a line starting with `#` is a comment
- `!!` after `run $tidy` runs the whole script again, and `run -r 3 $tidy` runs it three times in a row
- Commands you have just typed become a script with `again`: `again` lists the commands, the newest first, and `again 2-3 > $tidy` keeps numbers 2 and 3 in `$tidy`, the oldest first, as they were typed
- A long command with a slip in it is easier to fix in a file: `again edit` puts the last command in a file, `$cmd`, `replace $cmd old new` fixes the slip, and `run $cmd` shows what will run and asks first (run, edit or cancel; `run -y $cmd` runs at once). `$file` stays the file you work on

## Make your own script
A script is a register with one command on each line. `run` runs the lines one after another, and each command is done before the next one starts, so a command can work on what the one before it showed. Here the script lists the latest files with sizes, and then shows the details of the first file:

```
~/novel> reg check = recent -s
  $check = recent -s
~/novel> reg check += info 1
  $check = recent -s ...  (2 lines)
~/novel> reg check
recent -s
info 1
~/novel> run $check
recent -s
  1  plot.md      2026-11-17 09:12     1.2 kB
  2  02-storm.md  2026-11-16 21:40     4.8 kB
  3  todo.md      2026-11-16 18:05  312 bytes
Peeks:
  4  02-storm.md  1-18
info 1
  Name:          plot.md
  Type:          MD file
  Size:          1.2 kB
  ...
```

1. `reg check = recent -s` makes the register with the first command
2. `reg check += info 1` adds the second command as a new line. Add one line for each command
3. `reg check` shows the lines, so you can check that each command is on a separate line
4. `run $check` runs them. `info 1` takes row 1 of the list `recent -s` showed just before

Keep each command on a separate line. Two commands typed on one line are one command: the first command takes the second as extra words, and refuses them:

```
~/novel> reg check recent -s info 1
  $check = recent -s info 1
~/novel> run $check
recent -s info 1
Not taken: info 1 (-l full paths, -s sizes, -f folder/name, -n by name, -p peeks)
run stopped at line 1 of $check: recent -s info 1
```

To start again, set the register anew with `reg check = recent -s`, and add the other lines with `+=`.

Other ways to put commands on separate lines:

- Type the commands once at the prompt, and keep them: `again` lists them, newest first, and `again 1-2 > $check` keeps the last two in `$check`, oldest first
- Write them in a text file, one per line, and run the file: `run check.txt`. A line starting with `#` is a comment
- In a text editor a script file is easy to change and to read

A script can also take words when it runs: write `$1` where the first word goes, `$2` for the second:

```
~/novel> reg show = words $1 $2
  $show = words $1 $2
~/novel> run $show plot.md 4
words plot.md 4
-> plot.md, line 4
  #1:1 The  #2:5 letter  #3:12 is  #4:15 from  #5:20 her  #6:24 aunt
<- 6 words
```

A register of one line can be the start of a command, like a short name: after `reg w words`, `$w plot.md 4` does the same.

## Macros
A command you use often can go on a number key: `macro 1 = run $tidy` keeps the command for the number 1, and `1` typed alone at the prompt, then `Enter`, runs it:

```
~/novel> macro 1 = run $tidy
Macro 1 = run $tidy
~/novel> macro 2 = peek plot.md +4
~/novel> 2
peek plot.md +4
```

- `macro` lists the numbers 1 to 64 and the command kept for each, in pages, `macro filter pb` lists the macros with `pb` in the command, and `macro -d 1` takes one off
- The command is kept as typed: a `$name` in it is put in each time it runs (see [Macros](Guide-to-shell.md#macros))

## Practice
Fourteen steps to practice the commands of this tutorial on two new files. Type each command after the prompt: what Beeline writes back is shown under it. To keep the practice files separate, first make a directory for them, and go into it:

```
~/novel> home
~> mkdir practice
Made: /home/anna/practice
~> cd practice
```

**1. Create a file.** `new` makes an empty file, and gives it `.md` when the name has no extension:

```
~/practice> new file1
Made: /home/anna/practice/file1.md
```

**2. Insert the text "File 1" at the top of the file.** Everything after `top` is the text:

```
~/practice> insert file1.md top File 1
/home/anna/practice/file1.md: line 1 put in
```

**3. Peek at the change.** `peek` shows the lines of the file, numbered:

```
~/practice> peek file1.md
-> file1.md
  1  File 1
<- lines 1-1 of 1
```

**4. Insert another line below the first.** `bottom` puts it after the last line. First turn on the setting `autopeek` (off by default): the file was peeked last, so the window is then shown again after each change, as the file is now:

```
~/practice> set autopeek true
  autopeek = true
~/practice> insert file1.md bottom A second line
/home/anna/practice/file1.md: line 2 put in
-> file1.md (peek again)
  1  File 1
  2  A second line
<- lines 1-2 of 2
```

**5. Move the first line below the second.** `shift` moves lines within a file, here line 1 to the `bottom`. The line is shown at the new place:

```
~/practice> shift file1.md 1 bottom
  2  File 1
/home/anna/practice/file1.md: line moved to line 2
-> file1.md (peek again)
  1  A second line
  2  File 1
<- lines 1-2 of 2
```

**6. Create a second file:**

```
~/practice> new file2
Made: /home/anna/practice/file2.md
```

**7. Copy line 2 of file1 into file2.** `lines` takes the file and the lines, a `>`, and the other file and the place in that file. Line 2 of `file1.md` is now "File 1":

```
~/practice> lines file1.md 2 > file2.md top
  1  File 1
/home/anna/practice/file2.md: line 1 put in
```

**8. Change the line in file2 into "File 2".** `change` takes the line (`+1`) and the new text:

```
~/practice> change file2.md +1 File 2
/home/anna/practice/file2.md: line 1 changed
~/practice> peek file2.md
-> file2.md
  1  File 2
<- lines 1-1 of 1
```

**9. Copy the whole text of file2.** `clip text` copies the text of the file to the clipboard, and keeps the text as `$clip`:

```
~/practice> clip text file2.md
Copied to the clipboard
  /home/anna/practice/file2.md (7 characters)
```

**10. Insert it at the bottom of file1.** `$clip` puts in what was copied last:

```
~/practice> insert file1.md bottom $clip
/home/anna/practice/file1.md: line 3 put in
~/practice> peek file1.md
-> file1.md
  1  A second line
  2  File 1
  3  File 2
<- lines 1-3 of 3
```

That is a full round: making files, adding, moving, copying and changing lines, all from the prompt. `peek file1.md all` shows the whole result.

The last four steps use a peek as a window into the file while you change it, and then take a change back.

**11. Find a line.** `/` after the file name searches the file: the window goes to the first line with the text, marked with `>`:

```
~/practice> peek file1.md /file 2
-> file1.md
  1  A second line
  2  File 1
> 3  File 2
<- match 1 of 1, lines 1-3 of 3
```

**12. Change it, and see the change.** The window is shown again, as the file is now: the setting `autopeek`, turned on in step 4, shows it after each change (`.` shows it at any time):

```
~/practice> change file1.md +3 File 2, changed
/home/anna/practice/file1.md: line 3 changed
-> file1.md (peek again)
  1  A second line
  2  File 1
  3  File 2, changed
<- lines 1-3 of 3
```

**13. Add a line.** The window follows each change to the file peeked last, also a line put in (`set autopeek false` turns that off):

```
~/practice> insert file1.md bottom File 3
/home/anna/practice/file1.md: line 4 put in
-> file1.md (peek again)
  1  A second line
  2  File 1
  3  File 2, changed
  4  File 3
<- lines 1-4 of 4
```

**14. Take it back, and do it again.** `undo` puts the file back as it was before the last change, `redo` does the change again, and `changes` lists what `undo` can take back, the newest first (changes you made before the practice come after these):

```
~/practice> undo
Undone: insert file1.md bottom File 3
-> file1.md (peek again)
  1  A second line
  2  File 1
  3  File 2, changed
<- lines 1-3 of 3
~/practice> redo
Redone: insert file1.md bottom File 3
-> file1.md (peek again)
  1  A second line
  2  File 1
  3  File 2, changed
  4  File 3
<- lines 1-4 of 4
~/practice> changes
  1  insert file1.md bottom File 3
  2  change file1.md +3 File 2, changed
  3  insert file1.md bottom $clip
  4  change file2.md +1 File 2
  5  lines file1.md 2 > file2.md top
  6  shift file1.md 1 bottom
  7  insert file1.md bottom A second line
  8  insert file1.md top File 1
```

To try again, `delete file1.md` and `delete file2.md` (they go to the trash), or start over in another directory. See [Editing in a window](Guide-to-shell.md#editing-in-a-window) in the guide to the line editor for more.
