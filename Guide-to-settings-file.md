# Settings file
Beeline keeps the settings in `settings.ini`, a text file in the data directory (see [Good to know](Guide-to-installation.md#good-to-know)). The command `data` goes to the data directory, and `set` shows and changes the settings. You can also read and change the file in another program.

## Reading and changing the file
The file starts with `[SETTINGS]`, and has one setting per line, `name=value`. A line starting with `;` is a comment: Beeline writes the time of the last change and a heading above each group of settings as comments.

```
; Last modified 2026-11-15 14:05:33
[SETTINGS]

; GENERAL
language=en
filetype=md
```

- `set` lists the settings as they are in the file, `set peeklines 30` changes one, and `set startdir ""` empties one (see the [guide to the line editor](Guide-to-shell.md#text-and-settings)). `reload` reads the file again after another program has changed it
- `true` and `false` turn a setting on and off. In the file, a setting with an invalid value gets the default, and so does a setting that is missing (a language whose file is missing is kept). `set` refuses an invalid value, and the setting stays as it is
- `set` and `reset` write the whole file: comments and lines you added are not kept, and unknown names are left out. `preset` changes only the lines of the settings it changes. When you leave Beeline, only the lines of `lastdir`, `lastfile` and `lastline` are changed
- `preset save mine` keeps all the settings under a name, in `presets/mine.ini` in the data directory, and `preset mine` loads them (see [Presets](Guide-to-shell.md#presets))
- `reset` puts the settings back to the defaults, after asking. The language stays as it is, and so do your lists and files. `reset` takes nothing after it (`set name value` changes one)
- A file that cannot be read when Beeline starts is kept as `settings.ini.bad` before a new one is written, so the settings in it are not lost

The tables below list each setting, the values it takes (the default in bold), and what it does. In the file, each group of settings is under a heading, `; PEEK` for the settings of peek, and `set` lists them under the same headings, with the values in colors.

## General
| Setting | Values | What it is |
|---|---|---|
| `language` | **en**, de, da, nb, sv, es, fr, it, pl, nl, fi | The language of help and messages (`set language de`). If the language file is missing, the setting is kept and English is used until the file is back |
| `spelllang` | **en**, language codes separated by commas (`da,en`): each is the start of the name of a spell file (`da` for `da.utf-8.spl`) | The languages `spell` checks a file in: the spell files `en.utf-8.spl`, `da.utf-8.spl` ... in the folder `spell` of the data directory. Beeline does not come with spell files: see [Languages and spell files](Guide-to-shell.md#languages-and-spell-files). `spell da,en` changes it, and so does `set spelllang da,en`; a language without a spell file is told when `spell` runs (see [Spelling](Guide-to-shell.md#spelling)) |
| `filetype` | **md**, typ, txt, html, css, js, json, xml, cs, php, ini | The file type that `new` gives a name without an extension |
| `newlineendings` | **system**, lf, crlf | The line endings of new files, and of a file without line breaks that lines are put in |
| `deletetotrash` | **true**, false | `delete` moves to the trash (`trash` in the data directory); false: deleted for good |
| `startdir` | **empty**, a path (`~/notes`), last | The directory Beeline starts in: empty is the directory Beeline is started in (a shortcut to Beeline can set another); `last` is the directory Beeline was left in. A directory that is not there is told, and Beeline starts where it was started. In `set startdir`, a relative path is taken from the directory you are in (`set startdir .` is that directory, written as a full path); a directory that is not there is refused, and `last`, `~` and `~/notes` are kept as typed |
| `startbuffer` | **true**, false | When Beeline starts and there is no buffer, an empty one is made, ready as a scratchpad (`$buffer`); a buffer that is already there is kept as it is. The buffer is `$file` and `@` at the start, at the last line, so `a` alone types into it. false: no buffer until `buffer new`, and `$file` is the file worked on last. Changed with `set startbuffer false` (see [Buffer](Guide-to-shell.md#buffer)) |
| `undosteps` | **50**, 10 to 200 | How many file changes (`insert`, `change`, `lines` ...) `undo` can go back through while Beeline runs (see [Undo](Guide-to-shell.md#undo)) |
| `commandhistory` | **50**, 0 to 200 | How many commands typed are kept in `commandhistory.txt` in the data directory, so the next start has them for `Up`, `Down` and `again`. 0 keeps none in the file, only the last 50 while Beeline runs, and deletes the file kept before. A command typed with a blank in front is not kept, and `forget` deletes the file (see [Typing a command](Guide-to-shell.md#typing-a-command)) |

## Clipboard and paste bin
`clip` copies to the clipboard of the system and/or to a text file, the paste bin, which keeps what was copied (see [Clipboard](Guide-to-shell.md#clipboard)).

| Setting | Values | What it is |
|---|---|---|
| `clipboard` | **true**, false | Text copied goes to the clipboard of the system |
| `pastebin` | **false**, true | Text copied is written to the paste bin file |
| `pastebinappend` | **false**, true | Text copied is added to the end of the paste bin file, instead of replacing what is in it |
| `pastebinfile` | **paste-bin.txt**, a path | The paste bin file: a path that is not a full path is in the data directory, and `~` is the home directory |

## Prompt and lists
What the prompt and the lines above it show, where they are, and how long lists are shown (see [Prompt and lists](Guide-to-shell.md#prompt-and-lists) in the guide to the line editor).

| Setting | Values | What it is |
|---|---|---|
| `prompt` | **short**, full, mode, arrow, none | What the prompt shows. short: the directory from `~` or the root, with only the last folder of a deeper directory, `~/../novel>`, with `/` on every system (also on Windows: the prompt is not a path to copy, and `/` is how a path is typed in Beeline); full: the whole path, with the separator of the system; mode: the mode of the line typed, `[N]>` (Normal, Insert, Visual, Visual line: `N`, `I`, `V`, `L`; with `editmode` plain or `completion` false, `>`); arrow: `>` alone; none: nothing but the cursor. `[$buffer*]` and `[unprotected]` stay in each. Changed with `set prompt mode` (see [Prompt and lists](Guide-to-shell.md#prompt-and-lists)) |
| `infoline` | **false**, true, the parts `@`, `&`, `pb`, `tag`, `line`, `*`, `~`, `grab` and `split` in any order | A line above the prompt with the parts given, in the order you give them; true gives `@ line * ~ grab split`, as `@ notes.md:43 \| line 43 \| * 43:9 \| ~ 43:9-13 \| grab 2 \| split 43 12`. `@` is the file and the line you are at, `&` what `&` repeats (`& insert todo.md +7`), `pb` the window of `peek` saved or brought back last (`pb storm`), `tag` the tag you work with, `line` is `$line`, `*` the place of the cursor and `~` the place of the selection (in `$file`; `--` in another file), `grab` how many files are grabbed, and `split` a line of each file of the last split (the line you are at in each file; when you gave `split` lines, or one file twice, the first line the split showed). `cursor` and `selection` are taken for `*` and `~`. Each part shows `--` until it has a value; false: no line. Changed with `set infoline true`, `set infoline @ * ~` or `set infoline false` (see [Prompt and lists](Guide-to-shell.md#prompt-and-lists)) |
| `infolineinvert` | **false**, true | The info line inverted: the whole row in the color of the line, with the text in the color of the background. The mode of the line typed (`NORMAL`, `INSERT`) keeps the colors of the cursor. Changed with `set infolineinvert true`, shown at once |
| `separator` | **false**, true | A line across the window, between what the commands show and the prompt with the lines above it. Changed with `set separator true` (see [Prompt and lists](Guide-to-shell.md#prompt-and-lists)) |
| `separatorinvert` | **false**, true | The line across the window inverted: a bar in the color of the line, with the last list (`listline`) on it in the color of the background. No effect without that line (`separator` false). Changed with `set separatorinvert true`, shown at once |
| `listline` | **true**, false | The last list, at the right of the line across the window: what a row number is taken from (`list: recent (12)`). No effect without that line (`separator` false), and not shown in a window too narrow for it. Changed with `set listline false`, shown at once |
| `pathline` | **false**, true | A line above the prompt shows the whole path of the directory you are in (from `~` in the home directory), below the info line; in a narrow window the start of the path is cut (`...`), so the folder you are in stays. Changed with `set pathline true` (see [Prompt and lists](Guide-to-shell.md#prompt-and-lists)) |
| `pathlineinvert` | **false**, true | The path line inverted: the whole row in the color of the line, with the path in the color of the background. Changed with `set pathlineinvert true`, shown at once |
| `prompttop` | **false**, true | The prompt, with any info line and path line above it and any line across the window under it, at the top of the window, and what the commands show under them; false: at the bottom. With `prompttop` on, each command typed starts right under the prompt, and what the commands before it showed is in the scrollback (as many rows as `scrollback` keeps; with 0, none). Changed with `set prompttop true`, shown at the next prompt (see [Prompt at the top](Guide-to-configuring.md#prompt-at-the-top)) |
| `splash` | **true**, false | Beeline starts with the splash screen (the bee and the name in letters of lines, the version, and four commands to start with, in a column), unless the window is narrower than the letters; false: one line with the version, and how to get help (see [Starting Beeline](Guide-to-shell.md#starting-beeline)) |
| `paging` | **true**, false | Long output is shown a page at a time |

## Typing
How the line you type is edited and completed (see [Editing the line with Vim keys](Guide-to-shell.md#editing-the-line-with-vim-keys)).

| Setting | Values | What it is |
|---|---|---|
| `editmode` | **plain**, vim | How the line you type is edited: plain, with the editing keys alone (`Left`, `Ctrl+W`, `Esc` empties the line); vim, with Insert, Normal and Visual mode, `Esc` going to Normal mode, and `Esc` in Normal mode asking before it gives up the line you are typing (see [Editing the line with Vim keys](Guide-to-shell.md#editing-the-line-with-vim-keys)). Changed with `set editmode vim` |
| `completion` | **true**, false | `Tab` and the editing keys of the line; off: the line is read whole after `Enter`, with the plain keys to edit it (`Shift+Enter` is then the same as `Enter`) |
| `recentfirst` | **true**, false | `Tab` with nothing typed offers first the files made or changed last (as `recent` lists them); false: all names in order |
| `tabspaces` | **4**, 1 to 8 | How far apart the tab stops are. In a line you type in with `input`, the tabs typed or pasted become blanks up to the next tab stop when you press `Enter`, and a tab in a file is shown up to the next one. Change it with `set tabspaces 2` (see [Typing lines in](Guide-to-shell.md#typing-lines-in)) |

## Peek
How `peek` shows the lines of a file (see [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)).

| Setting | Values | What it is |
|---|---|---|
| `peeklines` | **auto**, 1 to 1000 | Lines that `peek` shows when no lines are given. auto: as many rows as the window has room for, worked out at each peek (15 lines in a script). A number: at most that many rows, where a line that wraps takes several. Changed with `set peeklines 15` (`peek += n` and `peek = n` change the last window only, not this setting) |
| `peekstep` | **1**, 1 to 1000 | Lines that `+` and `-` move the window of the last peek |
| `peekbigstep` | **5**, 1 to 1000 | Lines that `++` and `--` move the window |
| `peekenter` | **true**, false | Enter on an empty line right after a peek moves the window on, `enterstep` lines, so you can read on in the file; at the end of the file it says so. Shift+Enter moves it up. false: the keys do nothing. Changed with `set peekenter false` (see [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)) |
| `enterstep` | **2**, 1 to 1000 | How many lines Enter (down) and Shift+Enter (up) move the window after a peek (`set enterstep 10`) |
| `peeknumbers` | **true**, false | `peek` shows the number of each line in front of the line; false: the text of the lines alone, after two blanks, and `peek -n` shows the numbers for one peek. Also `open` and what moves a peek; the lines `change`, `retype` (`c`) and `.p` show keep the numbers. Changed with `set peeknumbers false` (see [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)) |
| `markers` | **true**, false | `peek` and `words` show the lines of a file between two markers: `-> notes.md` above the lines (`-^`: more lines above), and `<- lines 46-60 of 60` below (`-v`: more lines below); false: the lines alone (see [Peeking into a file](Guide-to-shell.md#peeking-into-a-file)) |
| `autopeek` | true, **false** | After a command that changed the file of the last peek (`insert`, `change`, `undo` ...), the peek window is shown again, as `.` shows it (see [Editing in a window](Guide-to-shell.md#editing-in-a-window)) |
| `syntaxcolors` | **true**, false | The lines a peek shows are colored by the kind of file (Markdown, HTML, CSS, JavaScript, JSON, XML, C#, PHP, INI, C/C++, Rust, Python, PowerShell, batch files, shell scripts, Typst, diffs); false: plain. Changed with `set syntaxcolors false` |
| `peekwrap` | **true**, false | A line of a peek wider than the window is broken at a blank, and the rows after the first start under the text; false: the line goes on at the start of the next row, where the row is full. Changed with `set peekwrap false` |
| `peekbar` | **true**, false | A bar at the left of a peek, as long as the file, with a thumb where the lines shown are in it. Not shown for a whole file, or a peek of fewer than three rows. Changed with `set peekbar false` |
| `peekcarets` | **true**, false | A line of `^` under the cursor or the selection in a peek, as `print` shows it. Not in `peek -w` or `split`, and not under a line wider than the window, where the colors alone show it (a cursor after the last character shows as a blank in colors after the line). Changed with `set peekcarets false` |

## Window
These settings change the window (see [Window](Guide-to-shell.md#window) in the guide to the line editor for what the parts are). The window shows the lines of a peek in colors by the kind of file, the text a search found in color, and the words `spell` lists in red, underlined, and breaks a long line of a peek at a blank (see [Colors and long lines in the window](Guide-to-shell.md#colors-and-long-lines-in-the-window)). A change made with `set` shows at the next prompt.

| Setting | Values | What it is |
|---|---|---|
| `font` | **1**, 2 | The font of the window, one of the two built in: 1 JetBrains Mono, 2 Cascadia Mono. Both are monospaced and have bold and italic. Changed with `set font 2`, shown at once: the window keeps the size (less the part of a row or column that does not fit), and gets the columns and rows there is room for |
| `fontsize` | **18**, 8 to 40 | The size of the font of the window, in points. The window keeps the size (less the part of a row or column that does not fit): a larger font gives it fewer columns and rows, a smaller one more. Changed with `set fontsize 22`, shown at once |
| `columns` | **100**, 40 to 400 | The columns the window opens with: it is made just wide enough for them at the size of the font. Resized by hand, or with another `fontsize`, the window gets other columns, and the setting stays as it is. Changed with `set columns 120`: the window is sized again at once (from maximized or full screen, it comes back first) |
| `rows` | **32**, 10 to 200 | The rows the window opens with, as `columns` for the width: `set rows 40` |
| `gutter` | **1**, 0 to 4 | Blank columns at the left of what the commands show, so the text does not touch the edge. The prompt and the lines with it (the line across, the info line, the line you type) start at the edge. Changed with `set gutter 2`: the lines shown after it start after the new gutter, and those shown before stay where they are |
| `scrollback` | **1000**, 0 to 10000 | The rows that have scrolled out of the part where the commands show (and, with `prompttop`, the rows of earlier commands), which can be scrolled back to with the mouse wheel or `Shift+PageUp`; when there are more, the oldest go. 0 keeps none. Changed with `set scrollback 5000`, at once (fewer than kept now: the oldest go). `clear` empties them |
| `frame` | **system**, canvas | The frame of the window: system, the title bar and border of the operating system; canvas, a frame drawn in the cells of the window, in the style of `framestyle`, with the title (Beeline and the directory you are in, unless `frametitle` is false) and buttons to minimize, maximize and close. Drag the title to move the window, and double-click the title to maximize the window; the edges resize the window. Full screen (`F11`) hides the frame. A very narrow window (under 16 columns) has no room for the buttons: `Alt+F4` or `exit` closes it. Changed with `set frame canvas`, shown at once: the window is made to fit the whole rows and columns |
| `framestyle` | **box**, bar, line | How the frame drawn in the cells looks (with `frame` canvas): box, a box around the window with the title in the top line; bar, a plain title row; line, a title row drawn as a line across. Changed with `set framestyle line`, shown at once |
| `frametitle` | **true**, false | The frame drawn in the cells (`frame` canvas) shows the title and the directory you are in at the top: `Beeline – ~/../novel`; false: the lines and the buttons alone. The frame of the system always shows `Beeline` alone. Changed with `set frametitle false`, shown at once |
| `colorscheme` | **classic**, dracula, tokyonight, nord, monokai, ayu | The colors of the window: the background, all the text, and the frame drawn in the cells (see [Color schemes](#color-schemes)). Changed with `set colorscheme nord`, shown at once, also in the text shown before |
| `monochrome` | **off**, blue, green, orange, purple | Shows the window in one color tone: every color of `colorscheme` and of the texture keeps its brightness and takes the tone, so the background stays dark and bright text is the brightest of the tone. Colors that differ only in hue can look alike; those that differ in brightness stay apart. A built-in look (`preset`) and `preset mine look` leave it as it is, and a preset you save keeps it. Changed with `set monochrome green`, shown at once |
| `cursornormal` | **blue**, green, cyan, yellow, magenta, red, white, gray | The color of the cursor in Normal and Visual mode (a block), and of `NORMAL` at the start of the info line. Changed with `set cursornormal cyan` |
| `cursorinsert` | **green**, blue, cyan, yellow, magenta, red, white, gray | The color of the cursor in Insert mode (the whole cell, or the shape `cursorbar` sets), and of `INSERT` at the start of the info line; with `editmode` plain, the color of the cursor (a block). Changed with `set cursorinsert yellow` |
| `cursorbar` | **full**, thin, thick, underline | The shape of the cursor in Insert mode (with `editmode` vim): full, the whole cell, as wide as the cursor of Normal mode (in the color of `cursorinsert`); thin, a bar at the left of the character; thick, a bar twice as wide; underline, a line along the bottom of the character. Normal and Visual mode have a block, and so has `editmode` plain. A built-in look (`preset`) makes it full. Changed with `set cursorbar thin`, at the next prompt; `reset` makes it full again |
| `cursorblink` | **true**, false | Whether the cursor blinks: false keeps it lit. A built-in look (`preset`) leaves it as it is, and a preset you save keeps it. Changed with `set cursorblink false`, at the next prompt |

### Color schemes
`set colorscheme dracula` changes all the colors of the window at once. The frame follows when it is drawn in the cells (`set frame canvas`).

| Scheme | Background | Frame |
|---|---|---|
| classic | near black | gray |
| dracula | dark purple-gray, with pink, purple and green | purple |
| tokyonight | deep blue, with soft blue and violet | blue |
| nord | slate blue, muted and calm | light blue |
| monokai | warm dark gray, with vivid yellow, pink and green | gray |
| ayu | blue-black, with orange and gold (the dark variant) | orange |

- The colors of the cursor (`cursornormal`, `cursorinsert`) and of the texture are separate settings. The cursor colors are those of the scheme (`magenta` is pink in `dracula`)
- The built-in looks have a scheme each: `classic` has classic, `lush` ayu and `dusk` tokyonight (see [Presets](Guide-to-shell.md#presets)). `set colorscheme` afterwards gives a look another scheme
- The schemes follow these works, with some colors changed so that the gray text is seen well, and colors that stand side by side are told apart: [Dracula](https://draculatheme.com), [Tokyo Night](https://github.com/enkia/tokyo-night-vscode-theme) by Enkia, [Nord](https://www.nordtheme.com) by Sven Greb, Monokai by Wimer Hazenberg, and [ayu](https://github.com/dempfi/ayu) by Ike Ku. Thanks to the authors. Beeline is not made or endorsed by them

## Texture
The window paints a texture of dark shades behind the text: a still pattern, strongest at the right edge and fading out to the left, in steps one character wide. The texture belongs to the window, not to the text: the texture stays in place while the text scrolls, and what the commands write is the same with or without a texture.

| Setting | Values | What it is |
|---|---|---|
| `texture` | **false**, true | The texture behind the text; false: a plain background. Changed with `set texture true` |
| `texturecolor` | **gray**, green, amber, blue, darkblue, purple, magenta, pink, red, teal, cyan; or a mix of two colors: aurora (green and purple), ocean (blue and teal), sunset (amber and magenta), ember (red and amber), frost (cyan and white) | The color of the shades, mixed from the background toward it: `set texturecolor amber`. A mix shows the two colors in soft patches, where one takes over from the other: `set texturecolor aurora` |
| `texturestrength` | **7**, 1 to 8 | How strong the texture is at the right edge: 1 is faint, 8 the strongest. Behind a color scheme other than classic it is painted a little weaker, so the text is read as well |
| `texturefade` | **60**, 10 to 100 | How much of the width, in percent from the right edge, the texture fades out over: 100 reaches the left edge |
| `texturedither` | **true**, false | A fine grain of checkered steps between the shades; false: the shades in bands |
| `texturerows` | **all**, upper | all: behind all the rows; upper: behind what the commands show only, not behind the prompt, the lines above it and the line across the window |

## Kept by Beeline
Beeline writes these itself, when you leave it: you do not need to set them.

| Setting | Values | What it is |
|---|---|---|
| `lastdir` | a path | With `startdir=last`, the directory Beeline was left in: saved when you leave Beeline (`exit`, or closing the window). In `set lastdir`, a relative path is taken from the directory you are in, written as a full path, and a directory that is not there is refused |
| `lastfile` | a path | `$file` when Beeline was left, saved the same way as `lastdir` (whatever `startdir` is): with `startbuffer` false it is `$file` again the next time Beeline starts, if the file still exists (with `startbuffer` true, the buffer is `$file` at the start). Work in the buffer counts as work on the file the buffer is written to (a buffer without a file leaves `lastfile` as it was). In `set lastfile`, a relative path is taken from the directory you are in, written as a full path, and a file that is not there is refused |
| `lastline` | a line number, or empty | `$line` when Beeline was left, the line of `lastfile`, saved with it: it is `$line` again the next time, with `lastfile`, while the file has that line. Empty when no line was worked on |
