# Beeline command language (draft)

**Status: a draft. The choices made so far are in [Decisions](#decisions). Built in Beeline 0.4.5: the verbose commands and the signatures, the translator with `explain`, programs typed at the prompt with the changes to the short forms of today, and every short form read by the interpreter: the code that runs the commands knows only verbose names.** It describes a short form language for Beeline: one-letter commands that can be typed together in one word, as `o10p1l20`, and that Beeline turns into its verbose commands before it runs them.

## Why a short language
Beeline has verbose commands for everything it does: `open 10`, `p 1-20`, `recent`, `input +12`. They are easy to read and to remember, but slow to type when you work on a text for hours. The short language gives the commands used the most one letter each, so that a whole step of work is a few keys: `o10p1l20` opens row 10 of the last list and shows lines 1 to 20.

Beeline is inspired by line editors such as `ed`, but the short language is designed for Beeline: it takes no syntax from `ed` as a model.

## Principles
1. **Verbose commands are the base.** Every feature is a verbose command first, with a fixed form for its arguments (its signature). The short language only gives a short way to type a verbose command, and never does anything a verbose command cannot do.
2. **Every short form has a verbose form.** A letter, a sign or a short name (`p`, `&`, `hist`) is always the short way to type a verbose command that has a name of its own (`print`, `repeat`, `history`), so it can be looked up in `help`, written out in a script and shown by `explain`.
3. **All short forms go one way: through the interpreter.** The short forms of today (`a`, `hist`, `pb`, `&`, `+12 text`, `!3`, `a%+6` ...) and the language of this draft are read by the same interpreter, which turns them into verbose commands. The code that runs commands knows only verbose names, so no short form can skip the interpreter, and `explain` can show every one of them.
4. **Short programs are turned into verbose commands, then run.** `o10p1l20` becomes `open 10` and `p 1-20`, and those run as if typed. So undo, the log, the questions before deleting, `$file` and `$line`, and the protection of Beeline's own files work as always.
5. **One letter is one command.** A letter is easy to type and to remember; a few letters change the command before them (see [Modifiers](#modifiers)). Lowercase and uppercase letters are different commands, so there are 52 of them; where it fits, a letter and its capital do related things (`u` undo, `U` redo).
6. **A letter never changes meaning once released**, so typing habits and scripts keep working. Letters are added; they are not moved.
7. **Nothing is guessed.** A program that cannot be read from start to end is not run, and Beeline tells where reading stopped.
8. **You can see what a program does.** `explain o10p1l20` (or `exp o10p1l20`) shows the verbose commands without running them.

## How a line is read
1. When the first word is a verbose command, the line runs as typed.
2. Anything else goes to the interpreter: a short name (`hist`, `pb`), a letter or a sign (`a`, `&`, `+`), a line command (`+12 text`), a command typed again (`!3`), a command typed without blanks (`a%+6`), or a short program (`o10p1l20`). The interpreter turns it into verbose command lines, which run as in 1.
3. When the interpreter cannot read it from start to end, Beeline says where reading stopped, and runs nothing: `o10x3: x is not a command letter (at 4)`.

Verbose names come first, so `cd`, `ls` or `help` are never read as letters. There is no separate input mode: a short program is typed at the same prompt as any command.

## Grammar
```
line      = program [ " " text ]
program   = step { step }
step      = verb [ address ] { modifier }
verb      = a letter (a to z, A to Z) or sign of the verb table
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
| `p` | `print` (new name) | a line of `$file` | `p`, `p12`, `p1l20` | `print`, `print 12`, `print 1-20` |
| `r` | `recent` | (none) | `r` | `recent` |
| `d` | `ls`, or `cd` with a row | a row of the last list | `d`, `d2` | `ls`, `cd 2` |
| `h` | `history` | (none) | `h` | `history` |
| `f` | `find` | (none: the name after a blank) | `f *.md` | `find *.md` |
| `a` | `input` | a line of `$file` | `a12 text` | `input +12 text` |
| `i` | `input before` | a line of `$file` | `i12` | `i +12` |
| `c` | `retype` (new name) | a line or lines of `$file` | `c4-6` | `retype 4-6` |
| `g` | `get` | a line or lines of `$file` | `g20-37` | `get 20-37` |
| `x` | `clip lines ... cut` (new) | a line or lines of `$file` | `x4-6` | `clip lines % 4-6 cut` |
| `s` | `replace` | (none: old and new after a blank) | `s teh the` | `replace % teh the` |
| `e` | `buffer` | a row of the last list | `e3` | `buffer 3` |
| `w` | `write` | (none) | `w` | `write` |
| `u` | `undo` | how many steps | `u`, `u3` | `undo`, `undo 3` |
| `U` | `redo` | how many steps | `U` | `redo` |
| `b` | `peek back` | a row of the saved windows | `b`, `b2` | `peek back`, `peek back 2` |

The signs of today stay as they are: `.` shows the window again, `+`, `++`, `-` and `--` move it, `/text` searches the file peeked, and `&` repeats the last change (`repeat`, a new name). Two signs are new:

| Sign | What it does | Example | Runs |
|---|---|---|---|
| `^` | the top of the file peeked, alone or after `v` | `^`, `v3^` | `peek top`, `peek 3`, then `peek top` |
| `_` | the bottom of the file peeked, alone or after `v` | `_`, `v3_` | `peek bottom`, `peek 3`, then `peek bottom` |

`x` cuts: the lines are copied to the clipboard (`$clip`) and taken out of the file, as `clip words ... cut` does with words. It needs the verbose command `clip lines ... cut` first, which takes lines out the same way.

## Modifiers
A modifier changes the step before it:

| Letter | What it does | Example | Runs |
|---|---|---|---|
| `l` | how many lines, from the line given | `p1l20` | `p 1-20` |

## Running a program
- The steps run from left to right, as the verbose commands they are turned into.
- The program stops at the first step that fails, and says which one.
- A step that asks (deleting, writing over a file) asks as the verbose command does. A no stops the program.
- Each step is a step of `undo`, as each verbose command is: `u` after `o3x4-6` puts the lines back, and `u2` would undo the step before too.
- `Up` and `again` bring back the program as typed. The log names the verbose commands, by name only.

## Safe by design
- Commands that change or remove whole files (`delete`, `rename`, `move`, `drop`) get no letter in the first version: they stay verbose. When they get one, they still ask first, as the verbose command does.
- The short language reads only what it knows. A letter that is not in the table, a number where the verb takes none, or a text in the middle of a program stops reading, and nothing runs.

## Adding a feature
1. Make the verbose command, with a signature: the name, the arguments by kind (a row, a line or lines, a file, a register, a text, a number, options), whether it changes files, and whether it asks.
2. Give it help rows, completion, the guide and the changelog, as every command has now.
3. Only when it is used often enough: give it a letter in the verb table, with tests that the letter becomes the right verbose command. Every short form, a letter, a sign or a short name, goes in the table of the interpreter, never in the code that runs commands.
4. Never give a letter that is in the table another meaning.

## Preparing Beeline for it
1. **Verbose commands the table needs** (done in 0.4.5): `clip lines ... cut` (for `x`), and names for the short forms that have none: `print` (`p`), `retype` (`c`) and `repeat` (`&`). `c` with a text after the lines (`c +12 New text`) is `change`, and stays so.
2. **Signatures** (done in 0.4.5): `Commands.cs` grows from a list of names into a table of signatures. Tests check that every command has one, and that help and completion agree with it. No command changes what it does.
3. **Translator** (done in 0.4.5, `CommandLanguage`): reads a program and gives the verbose command lines, or where reading stopped. `explain` shows them. Tests check each letter of the table, and that no verbose command name is read as a program.
4. **At the prompt** (done in 0.4.5): the reading of a line as above, and the changes to the commands of today.
5. **All short forms of today through the interpreter** (done in 0.4.5): every short form in [Short forms of today](#short-forms-of-today) moves into the table of the interpreter, and the code that runs commands (`RunCommand`) keeps only verbose names: no `case "a":` beside `case "input":`. `ShortFormsOf`, `PlusCommand` (`+12 text`), `JoinedCommand` (`a%+6`) and the numbers of `again` (`!3`, `!!`) become parts of the interpreter. The list of short forms that `help` shows comes from the same table. Tests check that `RunCommand` has no short form, that every short form of the table becomes a verbose command, and that `explain` shows it. Apart from the [changes to the commands of today](#changes-to-the-commands-of-today), what works now goes on working.

## Decisions
1. **`d` is the directory**: `d` lists it (`ls`), and `d2` goes into row 2 of the last list (`cd 2`). So `l` is free for the number of lines.
2. **Lowercase and uppercase letters** are different commands, which doubles the letters there are.
3. **`h` is history** (`history`). Help is the verbose `help` alone: it gets no letter.
4. **`x` cuts lines**: `x4-6` copies lines 4 to 6 to the clipboard and takes them out of the file. The verbose command comes first: `clip lines ... cut`.
5. **Undo takes back one step of a program at a time**, as each step is a verbose command.
6. **`explain`**, with the short form `exp`, shows what a program runs, without running it.
7. **`^` and `_` are the top and the bottom of a peek**, alone or after `v` (`v3_` peeks row 3 at the bottom).
8. **The keys of the peek that come from Vim go**: `j`, `jj`, `k`, `kk`, `gg` and `G`. Each does what a verbose command or a sign does already, so the letters are free for the language:

| Today | Instead |
|---|---|
| `j`, `jj` | `+`, `++` (down: a step, a big step) |
| `k`, `kk` | `-`, `--` (up) |
| `gg` | `^` in the language, or `peek top` |
| `G` | `_` in the language, or `peek bottom` |

9. **Every short form has a verbose form**: `p` is `print`, `c` is `retype` (type new lines in place of lines; `change` without a text deletes lines, so it is not the same command), and `&` is `repeat`.

## Short forms of today
Every short form Beeline has now, and the verbose command the interpreter turns it into. All of them go through the interpreter:

| Short form | Verbose command |
|---|---|
| `hist` | `history` |
| `rec` | `recent` |
| `hot` | `hotlist` |
| `del` | `delete` |
| `cls` | `clear` |
| `q`, `quit` | `exit` |
| `a` | `input` |
| `i` | `input before` |
| `c` | `retype` (with a text after the lines: `change`) |
| `g` | `get` |
| `p` | `print` |
| `e` | `buffer` |
| `w` | `write` |
| `pb`, `ps`, `pr` | `peek back`, `peek save`, `peek recall` |
| `&` | `repeat` |
| `+`, `++`, `-`, `--` | `peek +`, `peek ++`, `peek -`, `peek --` |
| `.` | `peek` (the last window again) |
| `/text`, `?text`, `/`, `?` | `peek /text`, `peek ?text`, and the next or the one before |
| `+12`, `+4-6` | `open % +12`, `peek % 4-6` |
| `+12 text` | `insert % +12 text` |
| `+12! text` | `change % +12 text` |
| `+12= old new`, `+12> text`, `+12< text` | `lines % 12 replace old new`, `lines % 12 end text`, `lines % 12 start text` |
| `+12/text`, `+12#` | `words % +12 /text`, `words % +12` |
| `+. ...` | the same, with `$line` in the place of the number |
| `!!`, `!3` | `again`, `again 3` |
| `a%+6`, `g+12/text` ... | the same with blanks: `input % +6`, `get +12 /text` |
| `h` | `help` today; `history` in the language |
| `j`, `jj`, `k`, `kk`, `gg`, `G` | `peek +`, `peek ++`, `peek -`, `peek --`, `peek top`, `peek bottom` today; they go (see [Decisions](#decisions)) |

## Changes to the commands of today
When the language is built, some short forms of today change, so that they fit it. Each is told in the changelog of that version:
- `h` is `history`, no longer `help`
- `j`, `jj`, `k`, `kk`, `gg` and `G` are no commands of their own: the letters are read as the language reads them
- `a`, `i`, `c`, `g`, `p`, `e` and `w` stay, and do the same in the language as at the prompt. `p` becomes the short form of `print`, `c` of `retype`, and `&` of `repeat`
- `pb`, `ps`, `pr`, `hist`, `rec`, `hot`, `del`, `cls` and `q` stay, as short names the interpreter reads

## Open questions
1. **Order of the work**: the signatures and `clip lines ... cut` can come first, without changing anything at the prompt; the short forms of today change only when the language is built.

## Examples
| Typed | Runs |
|---|---|
| `r` | `recent` |
| `o3` | `open 3` |
| `o3p1l20` | `open 3`, then `print 1-20` |
| `o3+40` | `open 3 +40` |
| `d2d` | `cd 2`, then `ls` |
| `a12 The ferry was late.` | `input +12 The ferry was late.` |
| `c4-6` | `retype 4-6` |
| `e3g10-12` | `buffer 3`, then `get 10-12` |
| `o3x4-6` | `open 3`, then `clip lines % 4-6 cut` |
| `h` | `history` |
| `v3_` | `peek 3`, then `peek bottom` |
| `u3` | `undo 3` |
| `s teh the` | `replace % teh the` |
