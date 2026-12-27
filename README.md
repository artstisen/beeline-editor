# Beeline
Beeline is a modern line editor, drawn on a fluid character-cell canvas. There is no text area to move around in, just command input and text output: simple and powerful. You edit and manage files with commands and scripts, in a way of working inspired by line editors. The workflow is fast and precise. A _beeline_ is the straightest way to a place.

The window is drawn with [AsciiCanvas](https://github.com/artstisen/AsciiCanvas), a grid of characters, and works as an embedded console. This makes almost everything in the window configurable, from the font and the colors to the frame and the texture. Beeline starts plain, and [Configuring Beeline](Guide-to-configuring.md) shows how to set it up the way you like it.

Home: [beeline-editor.com](https://beeline-editor.com). Source and releases: [github.com/artstisen/beeline-editor](https://github.com/artstisen/beeline-editor).

![Beeline: the start, a search in a chapter with the lines found marked, and the words of the line found, numbered](docs/screenshots/hero.png)

Beeline comes with a comprehensive user manual with a tutorial, so you can dive into the wonderful concept of line editing. It is a Markdown file next to the program, which you can open in Beeline, and a PDF on the [releases page](https://github.com/artstisen/beeline-editor/releases).

The project began in 2022, with the application architecture and codebase written by hand. In later versions, I've used agentic tools to refine, rewrite, test, and conduct code reviews (see [CSharp Coding Kit](https://github.com/artstisen/csharp-coding-kit)). All assisted code has been carefully reviewed and thoroughly tested.

## Why a line editor

Beeline is a line-oriented editor by design, as are `ed`, `ex` and `edlin`. TECO, TECOC and SciTECO are character-oriented editors, while Vi, Vim, Blyant and Emacs are screen-oriented.

- **Lines, not a screen.** The commands write plain lines of text, which scroll as in a conversation: the window adds colors to show what the lines are, but never a full screen to move around in. `$out`, `$peek` and `clip` give the text as the commands wrote it.
- **Everything is a command.** All input goes through one line, the prompt, and is carried by commands: `peek` to look, `input` to write, `word`, `lines` and `replace` to change. The line you type is edited with the usual keys, or with the keys of Vim (Normal, Insert and Visual mode, `set editmode vim`). Short programs save typing: the commands used the most have a letter each (`o10p1l20`), but you never need them.
- **Minimal on purpose, precise in use.** The tools are simple, powerful and exact: a word by the number, a line by a text in the line, a section by the heading, a pattern with `-x`, and `undo` for every change. There are only your text and the commands, and editing becomes an immersive experience.

## Three ways of working
Beeline has three ways of working with a file, and they mix freely:

| | Input and peek | Insert and print | Editing at the cursor |
|---|---|---|---|
| Writing | `input` (`a`): lines typed one after another, until `.` | `insert`, `+12 text`, `+_ text`: one command for each line | `*! text` puts a text in at the cursor, `*20! -` 20 times |
| Changing | `get` brings a line to the prompt to edit | `+12! text`, `+12> text`, `+12= old new`, and `&` repeats | `+12:9` or `*/text` puts the cursor, `*w` and `*d` move it; `~e` selects a part, and `~! text` types over it |
| Looking | `peek`: a window on the file that moves (`+`, `-`, `/text`) | `print` (`p 12-24`): the numbered lines, plain; `pp` again | `print` and `peek` mark the cursor and the selection with `^` |

Input and peek is close to writing on a page, with a view that follows you. Insert and print changes the file one line at a time: every change is a command you can see, repeat, `undo`, or keep in a macro or a script. Editing at the cursor changes words and phrases inside a line without typing the line again: put the cursor at a place, and put a text in there, or select a part and type over it. Draft a passage with `input`, fix a word with `+12= old new`, add a phrase after a word with `*/road`, `*e` and `*! ", dusty,"`, and check it with `pp`. See [Three ways of working](Guide-to-shell.md#three-ways-of-working) in the guide.

## Key features

**A line editor**
- `@` is the file and the line you are at (`$file` and `$line`): `input` adds the lines you type below it (text pasted at the prompt goes in line by line), `insert @ text` puts in one line, and a line with only `.` ends the typing. While you type, the dot commands fix a line: `.u` takes the last word off, `.e 13` brings line 13 back to change, and `.k` goes back up a line at a time
- `get 20-37` brings lines to the prompt one by one, to change in place, and `g+12/text` brings line 12 with the cursor on the text. `Shift+Enter` breaks the line at the cursor, also while you type; `get $out` brings the lines a command wrote, to take a part of one
- Change lines by number, or by a text in them: `change`, `lines` (start, end, replace, remove, sort, join, break, upper case, Markdown lists ...), `word` (by the numbers `words` shows; `break` breaks a line before a word), `replace`, `shift` (move lines under a heading), `trim`, and `format` (HTML, CSS and XML, after a question); `-x` for regular expressions in `find`, `peek`, `replace` and `lines`
- `peek` shows lines of a file, in colors by the kind of file, and `+`, `-`, `^`, `_` and `/text` move through it (`Enter` reads on, `Shift+Enter` goes back); with `set autopeek true` the window is shown again after a change; `peek -w` shows the blank space (`.`, `>`, `·`, `$`), and `set peeknumbers false` the text without line numbers. A peek fills the window, a bar at the left tells where in the file you are, and the lines a search found are marked, with the text found in color. `pr` brings back the window of the file as you opened it, and `p` shows the line you are at
- `print` shows lines of a file without moving the peek: `print top`, `print bottom`, `print all`, `print /storm` (every line with _storm_), and `print notes.md 10-25` from another file (`p^`, `p_`, `p*`, `p/storm`)
- `spell` lists the words of a file that are not in the dictionary (with the spell files of Vim and Neovim, put in the folder `spell` of the data directory), in red in the peeks of the file, and `spell 3` fixes one by number: a suggestion, or the word added to your word list
- Editing at the cursor: `+12:9`, `*/storm` or a peek search puts the cursor at a place, and `*w`, `*e` and `*d` move it. `*! text` puts a text in there, with the cursor after it, so the next `*!` or `&` goes on from there (`*20! -` puts a text in 20 times, `*p` puts in `$clip`, `*\` breaks the line). A selection grows from the cursor (`~w`, `~$`, `~/text`, or `select 12:9-20` and `select /storm`), and `~x` cuts it, `~y` copies it, `~p` pastes over it and `~! text` types over it. `print` and `peek` mark the cursor and the selection with a line of `^`, and `undo` puts them back where they were
- `+12 text` puts in a line as line 12 (`+_ text` after the last line), `+12! text` replaces that line, `+12= old new` replaces a text, and `+12> text` adds to the end (`help +12` lists them all). `c` types new lines in place of lines, and `&` repeats the last change with a new text
- The buffer: `buffer notes.md` reads a file into it, the changes go to the buffer, and `write` writes the file once, when you are done. `e new` starts a new buffer for a quick note, and when Beeline starts, the buffer is the file you work on, so `a` alone types into it
- The line commands can also be typed without blanks: `a%+6` is `a % +6`, and `g+12` is `g +12`
- Short programs: the commands used the most have a letter, and letters typed together run one after another: `o10p1l20` opens row 10 of the last list and prints lines 1 to 20, `x4-6` cuts lines 4 to 6, `u` undoes. `explain` shows what a program runs, and a word of letters alone (`dir`) is no program, so nothing runs by mistake. See [Short programs](Guide-to-shell.md#short-programs)
- `undo` and `redo` for every change, and `changes` lists them
- Commands typed are kept for `Up`, `again` and `!3`; `Tab` completes commands, files, words and the values of settings
- `..` ends the typing and shows the lines typed, and with the keys of Vim, `Esc` in Normal mode asks before dropping the line you are typing
- The info line above the prompt (`set infoline true`) tells where you are: the file and the line, the cursor, the selection, how many files are grabbed and the lines of a split, and with the keys of Vim the mode of the line typed. The prompt keeps to the last folder (`~/../novel>`), or shows only the mode of the line typed (`set prompt mode`, `[N]>`)

**For writing and code**
- Beeline edits any text file: prose and notes in Markdown or Typst, web pages, source code, scripts and configuration files
- `peek` shows the lines in colors by the kind of file (syntax highlighting): Markdown, Typst, HTML, CSS, JavaScript, C#, C and C++, Rust, PHP, Python, PowerShell, Bash and other shell scripts, batch files, JSON, XML (also SVG, XAML and project files), INI and other configuration files, and diffs. A script without an extension is known by the first line (`#!/usr/bin/env python3`)
- The same commands work on a chapter and on a source file: `find -t` searches the text of a whole project, `replace` and `lines` change many lines at once (`-x` for regular expressions), and `words` and `word` change single words by number

**A file manager**
- `ls`, `cd`, `find` (by name or by text), `new`, `mkdir`, `rename`, `copy`, `move`, `delete` (to the trash) and `info`
- `diff` compares two files and shows the lines that differ as `git diff` does, and `diff` alone shows what `write` would change in the file of the buffer
- `convert` shows how a file is stored, and when you ask, converts it to UTF-8, adds or removes a byte order mark, or makes the line endings LF or CRLF
- Every list is numbered: `open 3`, `peek 3` and `cd 2` take a row of the last list shown, and `move 1-5 drafts` moves rows 1 to 5 (after asking)
- The files made or changed last and the places you were reading (`recent`), all files changed (`history`), a directory hotlist (`hotlist`) and tags on files (`tag`)
- Back and forward between the files you work on, at the line you were at (`<` and `>`), and a list of those files (`nav`, `$nav`)
- A quick list of files while Beeline runs (`grab 1,3` from a list, then `grab` to list the files and `open 2`), and tags for the lists you keep from one start to the next
- Two files at once, one above the other (`split`): the file you are at and the one before it, or any two files at the lines you give (`split notes.md 4-40 plan.md +12`)

**Scripts, macros and registers**
- Registers keep a text or a path: `reg note Buy ink`, then `$note` in any command, and `$notes[2]` is line 2 of a register
- `run` takes commands from a register or a file, with words for `$1`, `$2` ..., and `run -r 3 $tidy` runs a script three times; `again edit` puts a command in a file to fix it before it runs
- Make your own commands with macros: `macro 2 = peek chapter-3.md +40` keeps a command for the key 2, and `2` typed alone at the prompt, then `Enter`, runs it. The keys 1 to 64 can each hold a command, a short program, or `run $tidy` for a whole script, and `macro filter` finds a macro by a text in the command. See [Macros](Guide-to-shell.md#macros)
- `status` shows everything Beeline keeps for you: where you are, registers, tags, saved peeks, macros, the hotlist, and the languages and spell files
- `calc`, `echo`, `clip` (to the clipboard, or a paste bin) and `$date`, `$time`, `$now`

**Window**
- The size of the window, the font (two built in), the font size, the colors and the shape of the cursor, and the color of the texture (eleven colors, and five mixes of two) are settings; `Alt+Enter` or `F11` gives full screen
- A frame drawn in the cells of the window, in place of the frame of the system: a retro box with the title in the top line, a title bar or a line (`set frame canvas`)
- Six color schemes: the classic colors, and schemes after Dracula, Tokyo Night, Nord, Monokai and ayu (`set colorscheme nord`), and any of them in one color tone (`set monochrome green`)
- Presets: three built-in looks to pick from (`preset lush`), and your own settings saved under a name (`preset save mine`)
- The line across the window (`set separator true`) tells what the last list is, so you know which list a row number (`open 3`) is taken from. The line across, the info line and the path line can be inverted into bars (`set separatorinvert true`)
- The prompt at the top of the window, with each command and what it shows right under it (`set prompttop true`), or at the bottom, as Beeline starts
- 1000 rows to scroll back to (the setting `scrollback`), with the mouse wheel or `Shift+PageUp`
- English built in, and ten more languages as files that can be changed or added to (`set language de`)
- Runs on Windows, Linux (also Raspberry Pi) and macOS, with nothing else to install
- Your files are ordinary text files, written safely: a file is never left empty or half written

See the [guide to the line editor](Guide-to-shell.md) and the [tutorial](Guide-to-shell-tutorial.md).

## Screenshots
The screenshots are from a made-up writing project.

| | |
|---|---|
| ![A C# tool peeked in the colors of C#](docs/screenshots/shell-csharp.png) | ![An HTML page peeked in the colors of HTML](docs/screenshots/shell-html.png) |
| `peek` on a C# file: keywords, strings, comments and a regular expression in color | `peek` on an HTML page: tags, attributes, values and a comment in color |

![A word of a line selected with +6:41 and ~+1w twice, the lines printed with the selection marked by ^, the selection typed over with ~!, and the lines printed again with pp, with the info line above the prompt >](docs/screenshots/shell-select.png)

The cursor put in line 6 with `+6:41`, the selection grown a word at a time with `~+1w`, the lines printed with the selection marked by `^` (`p 6-8`), the selection typed over with `~! beacon stood`, and the lines printed again with `pp`. The info line above the prompt tells the place of the cursor (`* 6:53`) and of any selection (`~`)

| | |
|---|---|
| ![A todo list kept with insert and shift!](docs/screenshots/shell-todo.png) | ![Lines typed in with input](docs/screenshots/shell-input.png) |
| A task added with `insert`, and ticked and moved to _Done_ with `shift!` | `input`: lines typed in after `@` |
| ![The words of a line, numbered](docs/screenshots/shell-words.png) | ![Peeks kept to come back to](docs/screenshots/shell-peeks.png) |
| `words` and `word`: the words of a line numbered, and changed by number | `peek save` and `peek back`: windows of files kept to come back to |
| ![The outline changed in the buffer](docs/screenshots/shell-buffer.png) | ![Tasks put in with insert and &](docs/screenshots/shell-repeat.png) |
| The buffer: a file changed in Beeline, and written once with `write` | `&`: the last change again, with a new text |
| ![replace -x with a regular expression and groups](docs/screenshots/shell-regex.png) | ![An old letter converted to UTF-8](docs/screenshots/shell-convert.png) |
| `replace -x`: a regular expression with groups, shown first and asked | `convert`: an old file made UTF-8, after a look at the lines outside ASCII |
| ![The info line above the prompt](docs/screenshots/shell-infoline.png) | ![A typo two lines up fixed with .k](docs/screenshots/shell-fix-lines.png) |
| The info line: what `@`, `pb` and `&` stand for, above each prompt | `.k` while typing: back up to a line, fix it, and type on |

## Getting started
1. Download the build for your platform from the [releases page](https://github.com/artstisen/beeline-editor/releases), and unpack it into a directory of your choice. On Windows you can also run the installer, `Beeline-0.5.4-win-x64-setup.exe`.
2. Start `Beeline` (`Beeline.exe` on Windows). The window of Beeline opens, and everything is typed at the prompt there. Started with a file (`Beeline notes.md`, or "Open with"), Beeline opens it.
3. Type `help` for the help overview, `help commands` to list the commands, `help peek` to see what one does, and `exit` to leave.
4. Create a file, write in it, and change it:

```
~> new letter
~> input
$file:1> Dear Marit,
$file:2> The boat comes on Friday.
$file:3> .
~> peek letter.md
~> +2> Bring a coat.
~> undo
```

The [first steps](Guide-to-shell-tutorial.md#first-steps) of the tutorial explain each command, and how to delete a file again.

See the [guide to installation](Guide-to-installation.md) for the builds and the details.

## Changing text with short forms
The short forms change lines of the file you work on with a few keys: a `+`, the lines, a sign and the text.

```
~/trip> open notes.md
~/trip> +2-3> (check)              "(check)" at the end of lines 2 and 3
~/trip> +1,4< NOTE:                "NOTE:" at the start of lines 1 and 4
~/trip> +4= storm rain             "storm" replaced with "rain" in line 4
~/trip> +5! Everyone sleeps well.  line 5 replaced with that text
~/trip> +6 They leave at dawn.     a new line 6
~/trip> undo                       the last change taken back
```

`>` and `<` add a text at the end or the start of lines, and `=` replaces a text. They take one line (`+12`), a range (`+12-24`) or a list (`+4,7,9`). `explain +12-24> text` shows the command that runs. See [Changing text with short forms](Guide-to-shell.md#changing-text-with-short-forms) in the guide.

## Guides
- [Download and installation](Guide-to-installation.md)
- [Configuring Beeline](Guide-to-configuring.md): the window and the line you type, set up one part at a time
- [Line editor](Guide-to-shell.md), and a [tutorial](Guide-to-shell-tutorial.md)
- [Commands at a glance](Guide-to-commands.md): all the commands and short forms, as `help all` lists them
- [Settings file](Guide-to-settings-file.md): every setting, with the values and the default
- [Changes](CHANGELOG.md)

The guides are also put together as a **user manual**, in two forms:
- **Markdown** (`Beeline-User-Manual.md`), in every release archive next to the program
- **PDF** (`Beeline-User-Manual-0.5.4.pdf`), made with [Typst](https://typst.app), with a contents page and page numbers: a separate download on the [releases page](https://github.com/artstisen/beeline-editor/releases), to read or print

## Specifications
| | |
|---|---|
| Supported platforms | Windows, Linux and macOS |
| Requirements | None: the .NET runtime is included in the program |
| Application type | A window of lines of text (an embedded console, no full screen) |
| Core code base | Agnostic: no OS-specific logic, .NET handles the differences between the platforms |
| Text encoding | UTF-8 |
| Syntax highlighting | Markdown, Typst, HTML, CSS, JavaScript, C#, C/C++, Rust, PHP, Python, PowerShell, shell scripts, batch files, JSON, XML, INI and diffs |
| Languages | English built in; German, Danish, Norwegian (bokmål), Swedish, Spanish, French, Italian, Polish, Dutch and Finnish as language files that can be changed, and more can be added (the commands are the same in all languages). The language files are also a separate download on the releases page (`Beeline-languages-0.5.4.zip`) |
| Date/time format | ISO 8601 |
| Limits | Files up to 10 MB, 50 steps of `undo` (up to 200), 64 macros, a log of at most about 2 MB, and every file written safely: all the numbers are in [Specifications](Guide-to-installation.md#specifications) |
| Software license | [MIT](LICENSE). The licenses of the software that comes with Beeline are in `THIRD-PARTY-NOTICES.txt`, next to the program |

## Building from source
Beeline has one dependency besides .NET: [AsciiCanvas](https://github.com/artstisen/AsciiCanvas), which draws the window (with the Avalonia packages it brings). Clone it into the source folder first:

```
./tools/get-asciicanvas.ps1
dotnet build Beeline.sln
dotnet test Beeline.sln
dotnet run --project Beeline
```

`publish.ps1` builds self-contained executables (with the .NET runtime included) for Windows, Linux and macOS.

`AGENTS.md` has the rules for working on the code (for people and for coding agents).

## Tools used
- Written in C#, a window drawn with AsciiCanvas on Avalonia
- CLI tools: JetBrains Command Line Tools, .NET CLI compiler, PowerShell, and GitHub CLI
- Coding guidelines: [CSharp Coding Kit](https://github.com/artstisen/csharp-coding-kit)
- Agentic tools: Claude Opus 5.5 (scripting/testing/code review)
- Programming language: C# 14
- Framework: .NET 10
