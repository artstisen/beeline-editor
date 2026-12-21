# Configuring Beeline
Beeline starts plain: a background without a texture, what the commands show right above the prompt, and the usual keys on the line you type. This guide shows how to turn on the other parts one at a time, so you can choose what you want around the prompt.

Each change is a `set` typed at the prompt. It is shown at once and kept in the settings file, so Beeline starts the same way next time. `set` alone lists all the settings, and `help set` the ways to change them. The settings are described one by one in the [guide to the settings file](Guide-to-settings-file.md).

## Line across the window
```
~/novel> set separator true
```

A line across the window separates what the commands show from the line you type. At the right end it tells what the last list is: where a row number is taken from, so you know what `open 3` opens:

```
~/novel> ls
/home/anna/novel
  1  chapters/
  2  plot.md
  3  todo.md
──────────────────────────────── list: ls novel (3) ──
~/novel>
```

- `set separatorinvert true` turns the line into a bar, with the name of the last list in the color of the background
- `set listline false` leaves the last list off the line
- Without the line, `status` and `recent` tell the last list too (`list` in `status`, and `list:` under `recent`)

## Info line
```
~/novel> set infoline true
```

The info line goes above the prompt, and tells where you are: the file and the line (`@`, `line`), the place of the cursor (`*`) and of the selection (`~`) in that file, how many files are grabbed (`grab`), and a line of each file of the last split (`split`: the line you are at in that file; when you gave `split` lines, or one file twice, the first line the split showed):

```
─────────────────────────────────────── list: ls novel (3) ──
@ plot.md:4 | line 4 | * 4:9 | ~ 4:9-13 | grab 2 | split 4 12
~/novel>
```

- A part without a value shows `--`: `@ --` before there is a file, `* --` before there is a cursor, and the others the same way
- `set infoline @ pb &` shows the parts you give, in the order you give them: here the file and the line, the window of `peek` saved or brought back last (`pb storm`), and the command `&` repeats (`& insert todo.md +7`). The other parts are `tag` (`$tag`, the tag you work with), `line`, `*`, `~`, `grab` and `split`. `set infoline false` leaves the line out
- `set infolineinvert true` turns the info line into a bar from edge to edge
- `set pathline true` adds a line below the info line with the whole path of the directory you are in, and `set pathlineinvert true` makes it a bar too
- `set prompt mode` shows a shorter prompt (`>`, or the mode of the line with the Vim keys), when the path line or the frame tells where you are. `set prompt short` is the prompt Beeline starts with (`~/../novel>`)

## Prompt at the top
```
~/novel> set prompttop true
```

The prompt goes to the top of the window, with any info line and path line above it, and any line across under it. What the commands show goes under them. Each command you type starts right under the prompt and any line across, so you read the command and what it shows from the top of the window:

```
@ plot.md:4 | line 4 | * -- | ~ -- | grab -- | split --
~/novel>
─────────────────────────────────────── list: ls novel (3) ──
~/novel> ls
/home/anna/novel
  1  chapters/
  2  plot.md
  3  todo.md
```

- What earlier commands showed goes into the scrollback, as many rows as the setting `scrollback` keeps (with 0, none): `Shift+PageUp` or the mouse wheel shows it
- Lines you type in input mode, and answers to questions, go on under what the command showed
- `set prompttop false`, as Beeline starts, puts the prompt back at the bottom

## Vim keys
```
~/novel> set editmode vim
```

The line you type gets the modes of Vim. It starts in Insert mode, where you type as usual. `Esc` goes to Normal mode, where keys move the cursor on the line and change the line:

- `w` and `b` go a word forward and back, `0` and `$` to the start and the end
- `x` deletes the character, `dw` the word, `cw` changes the word, and `u` takes back the last change
- `i` and `a` go back to Insert mode, before or after the cursor
- `Enter` runs the line in any mode

With the info line on, the info line starts with the mode (`INSERT`, `NORMAL`, `VISUAL` or `V-LINE`). The cursor has a color for each mode (`set cursorinsert yellow`, `set cursornormal cyan`). `set cursorbar thin` gives Insert mode a thin bar instead of the whole cell.

While you type lines into a file (`input`, `a`, `get`), `k` and `j` in Normal mode go up and down the lines, and `Esc` in Normal mode asks before it gives up the line you are typing (see [Leaving a line](Guide-to-shell.md#leaving-a-line)). `help keys` lists all the keys, and [Editing the line with Vim keys](Guide-to-shell.md#editing-the-line-with-vim-keys) in the guide to the line editor tells the rest. `set editmode plain` goes back to the usual keys.

## Texture
```
~/novel> set texture true
```

A texture goes behind the text: shades that grow stronger toward the right edge of the window. It does not change the text, only the background.

- `set texturecolor teal` gives the shades another color: `gray`, `green`, `amber`, `blue`, `darkblue`, `purple`, `magenta`, `pink`, `red`, `teal` or `cyan`, or a mix of two (`aurora`, `ocean`, `sunset`, `ember`, `frost`)
- `set texturestrength 4` makes the texture fainter (1 to 8), and `set texturefade 100` lets the texture reach the left edge (10 to 100 percent of the width)
- `set texturedither false` gives the shades in bands instead of a fine grain
- `set texturerows upper` keeps it behind what the commands show only, not behind the prompt and the lines with it

## Colors, font and frame
- `set colorscheme nord` changes all the colors at once: `classic`, `dracula`, `tokyonight`, `nord`, `monokai` or `ayu`
- `set monochrome green` shows the window in one color tone (`blue`, `green`, `orange`, `purple`, or `off`), on top of any color scheme
- `set font 2` and `set fontsize 22` change the text, and `set columns 120` and `set rows 40` the size of the window
- `set frame canvas` draws the frame of the window in the cells, with the title and the directory you are in at the top (`set framestyle line` for another style)
- `preset lush` and `preset dusk` change the whole look at once: the font, the frame, the colors and the texture. `preset classic` is the look Beeline starts with

## Keep your setup
```
~/novel> preset save mine
~/novel> preset mine
```

- `preset save mine` keeps all your settings as a preset named _mine_, and `preset mine` loads it again. `preset mine look` takes only the font, the frame, the colors and the texture from it
- `preset` alone lists the presets, the three built-in looks and those you saved
- `reset` puts every setting back as Beeline starts, after a question: a plain window again, to set up anew
- The settings file is `settings.ini` in the data directory, and can be changed in any text editor as well
