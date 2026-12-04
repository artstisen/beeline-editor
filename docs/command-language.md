# Beeline command language (draft)

**Status: a draft for discussion. Nothing of it is built yet.** It describes a short form language for Beeline: one-letter commands that can be typed together in one word, as `o10p1l20`, and that Beeline turns into its verbose commands before it runs them.

## Why a short language
Beeline has verbose commands for everything it does: `open 10`, `p 1-20`, `recent`, `input +12`. They are easy to read and to remember, but slow to type when you work on a text for hours. The short language gives the commands used the most one letter each, so that a whole step of work is a few keys: `o10p1l20` opens row 10 of the last list and shows lines 1 to 20.

Beeline is inspired by line editors such as `ed`, but the short language is designed for Beeline: it takes no syntax from `ed` as a model.

## Principles
1. **Verbose commands are the base.** Every feature is a verbose command first, with a fixed form for its arguments (its signature). The short language only gives a short way to type a verbose command, and never does anything a verbose command cannot do.
2. **Short programs are turned into verbose commands, then run.** `o10p1l20` becomes `open 10` and `p 1-20`, and those run as if typed. So undo, the log, the questions before deleting, `$file` and `$line`, and the protection of Beeline's own files work as always.
3. **One letter is one command.** A letter is easy to type and to remember; a few letters change the command before them (see [Modifiers](#modifiers)).
4. **A letter never changes meaning once released**, so typing habits and scripts keep working. Letters are added; they are not moved.
5. **Nothing is guessed.** A program that cannot be read from start to end is not run, and Beeline tells where reading stopped.
6. **You can see what a program does.** `explain o10p1l20` shows the verbose commands without running them.

## How a line is read
1. When the first word is a verbose command (or one of the short forms of today, as `a`, `pb`, `hist`), the line runs as now.
2. Otherwise, when the first word reads as a short program from start to end, the program runs.
3. Otherwise Beeline says where reading stopped, and runs nothing: `o10x3: x is not a command letter (at 4)`.

Verbose names come first, so `cd`, `ls` or `help` are never read as letters. There is no separate input mode: a short program is typed at the same prompt as any command.

## Grammar
```
line      = program [ " " text ]
program   = step { step }
step      = verb [ address ] { modifier }
verb      = a letter or sign of the verb table
address   = number [ "-" number ] { "," number [ "-" number ] }
          | "+" number                (a line, after a row: o10+5)
          | "@" | "%" | "$" name
modifier  = "l" number                (how many lines)
text      = everything after the first blank: the text of the last step
```

- **A number ends at the next letter**: in `o10p1l20` the 10 belongs to `o`, the 1 to `p` and the 20 to `l`.
- **A number is what the verb takes**: after `o` a row of the last list, after `p` a line of `$file`, after `u` how many steps. The signature of the verbose command decides, so the short language and the verbose command never disagree.
- **Text comes last**, after one blank, and belongs to the last step: `a12 The ferry was late.` and `s teh the`. So a program stays one word, and a text can have any char in it.

## Verb table (first draft)
| Letter | Verbose command | A number is | Example | Runs |
|---|---|---|---|---|
| `o` | `open` | a row of the last list | `o10`, `o10+5` | `open 10`, `open 10 +5` |
| `v` | `peek` (view) | a row of the last list | `v3` | `peek 3` |
| `p` | `p` | a line of `$file` | `p`, `p12`, `p1l20` | `p`, `p 12`, `p 1-20` |
| `r` | `recent` | (none) | `r` | `recent` |
| `d` | `ls`, or `cd` with a row | a row of the last list | `d`, `d2` | `ls`, `cd 2` |
| `f` | `find` | (none: the name after a blank) | `f *.md` | `find *.md` |
| `a` | `input` | a line of `$file` | `a12 text` | `input +12 text` |
| `i` | `input before` | a line of `$file` | `i12` | `i +12` |
| `c` | `c` | a line or lines of `$file` | `c4-6` | `c 4-6` |
| `g` | `get` | a line or lines of `$file` | `g20-37` | `get 20-37` |
| `s` | `replace` | (none: old and new after a blank) | `s teh the` | `replace % teh the` |
| `e` | `buffer` | a row of the last list | `e3` | `buffer 3` |
| `w` | `write` | (none) | `w` | `write` |
| `u` | `undo` | how many steps | `u`, `u3` | `undo`, `undo 3` |
| `U` | `redo` | how many steps | `U` | `redo` |
| `b` | `peek back` | a row of the saved windows | `b`, `b2` | `peek back`, `peek back 2` |

The signs of today stay as they are: `.` shows the window again, `+` and `-` move it, `/text` searches the file peeked, and `&` repeats the last change.

## Modifiers
A modifier changes the step before it:

| Letter | What it does | Example | Runs |
|---|---|---|---|
| `l` | how many lines, from the line given | `p1l20` | `p 1-20` |

## Running a program
- The steps run from left to right, as the verbose commands they are turned into.
- The program stops at the first step that fails, and says which one.
- A step that asks (deleting, writing over a file) asks as the verbose command does. A no stops the program.
- Each step is a step of `undo`, as each verbose command is. (Open question: one step for the whole program.)
- `Up` and `again` bring back the program as typed. The log names the verbose commands, by name only.

## Safe by design
- Commands that change or remove whole files (`delete`, `rename`, `move`, `drop`) get no letter in the first version: they stay verbose. When they get one, they still ask first, as the verbose command does.
- The short language reads only what it knows. A letter that is not in the table, a number where the verb takes none, or a text in the middle of a program stops reading, and nothing runs.

## Adding a feature
1. Make the verbose command, with a signature: the name, the arguments by kind (a row, a line or lines, a file, a register, a text, a number, options), whether it changes files, and whether it asks.
2. Give it help rows, completion, the guide and the changelog, as every command has now.
3. Only when it is used often enough: give it a letter in the verb table, with tests that the letter becomes the right verbose command.
4. Never give a letter that is in the table another meaning.

## Preparing Beeline for it
1. **Signatures**: `Commands.cs` grows from a list of names into a table of signatures. Tests check that every command has one, and that help and completion agree with it. No command changes what it does.
2. **Translator**: reads a program and gives the verbose command lines, or where reading stopped. `explain` shows them. Tests check each letter of the table, and that no verbose command name is read as a program.
3. **At the prompt**: the reading of a line as above.
4. **Short forms of today**: `JoinedCommand` (`a%+6` read as `a % +6`), `pb`, `ps`, `pr`, `hist`, `rec` and the others become part of the language over time. What works now goes on working.

## Open questions
1. **`l` as a modifier**: listing files then needs another letter (`d` above). Is `d` right, and should `d2` go into row 2 (`cd 2`)?
2. **Uppercase letters**: as the reverse of a command (`u` and `U`), or for other commands? `G` is already the bottom of a peek (from Vim).
3. **`h`**: help (as now), or history?
4. **Taking lines out**: no verbose command takes lines out of a file now (`lines ... > place cut` moves them). It needs a verbose command first (for example `lines file 4-6 delete`), and then a letter (`x4-6`).
5. **Undo**: one step for each step of a program, or one for the whole program?
6. **`explain`**: a command, or a setting that shows the verbose commands of each program before it runs?
7. **Today's peek keys** (`j`, `k`, `jj`, `kk`, `gg`, `G`): keep them as they are, or give the letters other meanings in the language?

## Examples
| Typed | Runs |
|---|---|
| `r` | `recent` |
| `o3` | `open 3` |
| `o3p1l20` | `open 3`, then `p 1-20` |
| `o3+40` | `open 3 +40` |
| `d2d` | `cd 2`, then `ls` |
| `a12 The ferry was late.` | `input +12 The ferry was late.` |
| `c4-6` | `c 4-6` |
| `e3g10-12` | `buffer 3`, then `get 10-12` |
| `u3` | `undo 3` |
| `s teh the` | `replace % teh the` |
