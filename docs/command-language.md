# Beeline command language

This document describes a short form language for Beeline: one-letter commands that can be typed together in one word, as `o10p1l20`, and that Beeline turns into verbose commands before it runs them. The choices behind it are in [Decisions](#decisions), and how to use it is in [Short programs](../Guide-to-shell.md#short-programs) and [Grammar of short programs](../Guide-to-shell.md#grammar-of-short-programs) of the guide to the line editor.

## Why a short language
Beeline has verbose commands for everything it does: `open 10`, `print 1-20`, `recent`, `input +12`. They are easy to read and to remember, but slow to type when you work on a text for hours. The short language gives the commands used the most one letter each, so that a whole step of work is a few keys: `o10p1l20` opens row 10 of the last list and shows lines 1 to 20.

The short language is designed for Beeline, and takes no syntax from another editor as a model.

## Principles
1. **Verbose commands are the base.** Every feature is a verbose command first, with a fixed form for the arguments (the signature of the command). The short language only gives a short way to type a verbose command, and never does anything a verbose command cannot do.
2. **Every short form has a verbose form.** A letter, a sign or a short name (`p`, `&`, `hist`) is always the short way to type a verbose command with a name (`print`, `repeat`, `history`), so it can be looked up in `help`, written out in a script and shown by `explain` (`*w` is `cursor word 1`).
3. **All short forms go one way: through the interpreter.** The short forms (`a`, `hist`, `pb`, `&`, `+12 text`, `!3`, `a%+6` ...) and the short programs are read by the same interpreter, which turns them into verbose commands. The code that runs commands knows only verbose names, so no short form can skip the interpreter, and `explain` can show every short form.
4. **Short programs are turned into verbose commands, then run.** `o10p1l20` becomes `open 10` and `print 1-20`, and those run as if typed. So undo, the log, the questions before deleting, `$file` and `$line`, and the protection of Beeline's own files work as always.
5. **One letter is one command.** A letter is easy to type and to remember; `l` changes the command before it (see [Modifiers](#modifiers)). Lowercase and uppercase letters are different commands, so there are 52 letters; where it fits, a letter and its capital do related things (`u` undo, `U` redo).
6. **A letter keeps its meaning**, so typing habits and scripts keep working. Letters and signs are added; they are not moved.
7. **Nothing is guessed.** A program that cannot be read from start to end is not run, and Beeline tells where reading stopped.
8. **You can see what a program does.** `explain o10p1l20` (or `exp o10p1l20`) shows the verbose commands without running them.

## How a line is read
1. When the first word is a verbose command, the line runs as typed.
2. Anything else goes to the interpreter: a short name (`hist`, `pb`), a letter or a sign (`a`, `&`, `+`), a line command (`+12 text`), a command typed again (`!3`), a command typed without blanks (`a%+6`), or a short program (`o10p1l20`). The interpreter turns it into verbose command lines, which run as in 1.
3. When the interpreter cannot read it from start to end, Beeline says where reading stopped, and runs nothing: `o10y3` is told as `y is not a command letter (at 4)`.

Verbose names come first, so `cd`, `ls` or `help` are never read as letters. A command name counts only when the name stands alone or has a blank after it: written together with a number, a command name is no command, and the word is read as a program. `grab1`, typed for `grab 1`, is the program `g`, `r`, `a`, `b1` (`get`, `recent`, `input`, `peek back 1`), and `cd2` is `c`, `d2` (`retype`, `cd 2`). The verbose notation, the name and a blank before the arguments, never clashes with a program. There is no separate input mode: a short program is typed at the same prompt as any command.

## Grammar
```
line      = program [ " " text ]
program   = step { step }
step      = verb [ address ] [ "+" number ] [ modifier ]
          | "p" place
          | sign
verb      = a letter of the verb table (a to z, A to Z)
address   = lines | "@"           (@: the line you are at, after p: p@)
lines     = number [ "-" number ] { "," number [ "-" number ] }
modifier  = "l" number            (how many lines, after p and one line: p1l20)
place     = "*" | "^" | ":" | "_" | "/" text   (after p: all, top, middle, bottom, a search)
sign      = "." | "+" | "++" | "-" | "--" | "^" | "_" | "/" [ text ] | "?"
text      = everything after the first blank: the text of the last step (after p: a file, p10-25 notes.md)
```

`=` means "is made of", `|` means "or", a part in `[ ]` can be left out, a part in `{ }` can come any number of times, and what is in quotes is typed as written. `"+" number` is a line in the file of the row, and comes only after `o` and `v` (`o10+5` opens row 10 at line 5).

Some short forms are typed alone and are not steps of a program: `*` and the forms that start with `*`, `.!`, `pp`, `~` and the forms that start with `~`, `+12:9`, `<` and `>`, the macro keys `1` ... `64`, `!!` and `!3`, and the line commands (`+12 text`). See [Short forms](#short-forms).

| Part | What it is | Example |
|---|---|---|
| line | everything typed at the prompt | `a12 The ferry was late.` |
| program | the first word of the line: one or more steps | `o10p1l20` |
| step | one command of the program, turned into one verbose command | `o10`, `p1l20` |
| verb | the letter that starts a step and names the command | `o`, `p`, `x` |
| address | what the step works on: a row, a line or lines, or how many | `10`, `4-6`, `4,7`, `@` |
| modifier | changes the step before it | `l20` |
| place | a part of the file, right after `p` | `^`, `*`, `/storm` |
| sign | a step without a letter: moves or searches the window of peek | `+`, `_`, `/storm` |
| text | the words after the first blank, for the last step | `notes.md`, `teh the` |

- **A number ends at the next letter**: in `o10p1l20` the 10 belongs to `o`, the 1 to `p` and the 20 to `l`.
- **A number is what the verb takes**: after `o` a row of the last list, after `p` a line of `$file`, after `u` how many steps. The interpreter has a table of the letters, with what each takes, and tests check that every letter becomes a verbose command of the table of commands (`Commands.cs`), with a signature.
- **Text comes last**, after one blank, and belongs to the last step: `a12 The ferry was late.` and `s teh the`. So a program stays one word, and a text can have any char in it. The letters `o`, `v`, `d`, `x`, `u`, `U` and `b` also take the number after a blank: `u 2` is `u2`. A letter that is also the short form of a command keeps the blank (`a 6` is `input 6`, the file in row 6).

## Verb table
| Letter | Verbose command | A number is | Example | Runs |
|---|---|---|---|---|
| `o` | `open` | a row of the last list | `o10`, `o10+5` | `open 10`, `open 10 +5` |
| `v` | `peek` (view) | a row of the last list | `v3` | `peek 3` |
| `p` | `print` | a line of `$file` | `p`, `p12`, `p1l20`, `p10-25 notes.md` | `print`, `print 12`, `print 1-20`, `print notes.md 10-25` |
| `r` | `recent` | (none) | `r` | `recent` |
| `d` | `ls`, or `cd` with a row, a directory or `-` | a row of the last list | `d`, `d -a`, `d2`, `d notes` | `ls`, `ls -a`, `cd 2`, `cd notes` |
| `h` | `history` | (none) | `h` | `history` |
| `f` | `find` | (none: the name after a blank) | `f *.md` | `find *.md` |
| `a` | `input` | a line of `$file` | `a12 text` | `input +12 text` |
| `i` | `input before` | a line of `$file` | `i`, `i12` | `input before`, `input before +12` |
| `c` | `retype` | a line or lines of `$file` | `c4-6` | `retype 4-6` |
| `g` | `get` | a line or lines of `$file` | `g20-37` | `get 20-37` |
| `x` | `clip lines ... cut` | a line or lines of `$file` | `x4-6` | `clip lines % 4-6 cut` |
| `s` | `replace` | (none: the old and the new text after a blank, exactly two) | `s teh the` | `replace % teh the` |
| `e` | `buffer` | a row of the last list | `e3` | `buffer 3` |
| `w` | `write` | (none) | `w` | `write` |
| `u` | `undo` | how many steps | `u`, `u3` | `undo`, `undo 3` |
| `U` | `redo` | how many steps | `U` | `redo` |
| `b` | `peek back` | a row of the saved windows | `b`, `b2` | `peek back`, `peek back 2` |

The signs: `.` shows the window again, `+`, `++`, `-` and `--` move it, `/text` searches the file peeked (`/` and `?` alone go to the next match and the one before), and `&` repeats the last change (`repeat`). `^` and `_` go to the top and the bottom:

| Sign | What it does | Example | Runs |
|---|---|---|---|
| `^` | the top of the file peeked, alone or after `v` | `^`, `v3^` | `peek top`, `peek 3`, then `peek top` |
| `_` | the bottom of the file peeked, alone or after `v` | `_`, `v3_` | `peek bottom`, `peek 3`, then `peek bottom` |

Right after `p`, a sign tells what to print, from `$file` (or from a file after a blank: `p^ notes.md`):

| Sign | What it prints | Example | Runs |
|---|---|---|---|
| `*` | all lines | `p*` | `print all` |
| `^` | the lines that fit in the window, at the top | `p^` | `print top` |
| `:` | the lines that fit in the window, in the middle | `p:` | `print middle` |
| `_` | the lines that fit in the window, at the bottom | `p_` | `print bottom` |
| `/text` | every line with the text (the rest of the line) | `p/storm` | `print / storm` |

`x` cuts: the lines are copied to the clipboard (`$clip`) and taken out of the file, as `clip words ... cut` does with words.

## Modifiers
A modifier changes the step before it:

| Letter | What it does | Example | Runs |
|---|---|---|---|
| `l` | how many lines, from the line given | `p1l20` | `print 1-20` |

## Running a program
- The steps run from left to right, as the verbose commands they are turned into.
- The program stops at the first step that fails, and says which one.
- A step that asks (deleting, writing over a file) asks as the verbose command does. A no, or cancel, stops the program too: Beeline tells the steps not run as a line, not as an error.
- Each step is a step of `undo`, as each verbose command is: `u` after `o3x4-6` puts the lines back, and `u2` would undo the step before too.
- `Up` and `again` bring back the program as typed. The log names the verbose commands, by name only.

## Safe by design
- Commands that change or remove whole files (`delete`, `rename`, `move`, `drop`) get no letter: they stay verbose, and ask first.
- A word of two or more letters alone (`dir`, `head`, `grep`) is no program: a program has a number or a sign in it. So a command of another program, typed by habit, never runs letters that edit lines (`dir` would be `ls`, `input before`, `recent`).
- The short language reads only what it knows. A letter that is not in the table, a number where the verb takes none, a text in the middle of a program, or a text after a step that takes none (`v3_ notes`), stops reading, and nothing runs. So does a range that is no lines (`p3-1`, `p1-2-3`).

## Adding a feature
1. Make the verbose command, with a signature: the name, the arguments by kind (a row, a line or lines, a file, a register, a text, a number, options), whether it changes files, and whether it asks.
2. Give it help rows, completion, the guide and the changelog, as every command has.
3. Only when it is used often enough: give it a letter in the verb table, with tests that the letter becomes the right verbose command. Every short form, a letter, a sign or a short name, goes in the table of the interpreter, never in the code that runs commands.
4. Never give a letter that is in the table another meaning.

## How it is built
1. **Verbose commands for the table**: `clip lines ... cut` (for `x`), and a name for every short form: `print` (`p`), `retype` (`c`) and `repeat` (`&`). `c` with a text after the lines (`c +12 New text`) is `change`.
2. **Signatures**: `Commands.cs` is a table of signatures. Tests check that every command has one, and that help and completion agree with it.
3. **Interpreter** (`CommandLanguage`): reads a program and gives the verbose command lines, or where reading stopped. `explain` shows them. Tests check each letter of the table, and that no verbose command name is read as a program.
4. **At the prompt**: a line is read as in [How a line is read](#how-a-line-is-read).
5. **All short forms through the interpreter**: every short form in [Short forms](#short-forms) is in the table of the interpreter, and the code that runs commands (`RunCommand`) knows only verbose names. Tests check that `RunCommand` has no short form, that every short form becomes a verbose command with a signature, and that `explain` shows it.

## Decisions
1. **`d` is the directory**: `d` lists it (`ls`), and `d2` goes into row 2 of the last list (`cd 2`). So `l` is free for the number of lines.
2. **Lowercase and uppercase letters** are different commands, which doubles the letters there are.
3. **`h` is history** (`history`). Help is the verbose `help` alone: it gets no letter.
4. **`x` cuts lines**: `x4-6` copies lines 4 to 6 to the clipboard and takes them out of the file. The verbose command comes first: `clip lines ... cut`.
5. **Undo takes back one step of a program at a time**, as each step is a verbose command.
6. **`explain`**, with the short form `exp`, shows what a program runs, without running it.
7. **`^` and `_` are the top and the bottom of a peek**, alone or after `v` (`v3_` peeks row 3 at the bottom).
8. **Signs move the peek, not letters**: `+`, `++`, `-`, `--`, `^` and `_` move it, so the letters stay free for the language. For Vim users:

| Keys | Use |
|---|---|
| `j`, `jj` | `+`, `++` (down: a step, a big step) |
| `k`, `kk` | `-`, `--` (up) |
| `gg` | `^` in the language, or `peek top` |
| `G` | `_` in the language, or `peek bottom` |

9. **Every short form has a verbose form**: `p` is `print`, `c` is `retype` (type new lines in place of lines; `change` without a text deletes lines, so it is not the same command), and `&` is `repeat`.

## Short forms
Every short form, and the verbose command the interpreter turns it into (`explain` shows it):

| Short form | Verbose command |
|---|---|
| `hist`, `h` | `history` |
| `rec`, `r` | `recent` |
| `hot` | `hotlist` |
| `del` | `delete` |
| `cls` | `clear` |
| `q`, `quit` | `exit` |
| `exp` | `explain` |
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
| `.!` | `peek unmark` (the last window again, without the marks of a search; alone) |
| `pp` | `print again` (the lines printed last, again; alone) |
| `<`, `>`, `<3` | `nav back`, `nav forward`, `nav back 3` (alone) |
| `/text`, `/`, `?` | `peek / text`, `peek /`, `peek ?` |
| `+12`, `+4-6` | `open $file +12`, `peek $file 4-6` |
| `+12 text` | `insert $file +12 text` |
| `+12! text` | `change $file +12 text` (a list too: `+4,7! text`) |
| `+12= old new`, `+12> text`, `+12< text` | `lines $file 12 replace old new`, `lines $file 12 end text`, `lines $file 12 start text` |
| `+20-36> text`, `+4,7,9< text` | `lines $file 20-36 end text`, `lines $file 4,7,9 start text` (also with `=`) |
| `+12/text`, `+12#` | `words $file +12 /text`, `words $file +12` |
| `+. ...` | the same, with `$line` in the place of the number |
| `+_ text`, `+^ text` | `insert $file bottom text`, `insert $file top text` |
| `+12:9`, `+12:9-20` | `cursor 12:9`, `select 12:9-20` (`+.:9` on `$line`) |
| `~`, `~x`, `~y`, `~p`, `~c`, `~! text` | `selection`, `selection cut`, `selection copy`, `selection paste`, `selection clear`, `selection put text` |
| `~+3`, `~-2w`, `~<+1w`, `~+l` | `select grow end 3`, `select shrink end 2w`, `select grow start 1w`, `select grow end 1l` (no number: one) |
| `~$`, `~^`, `~^^`, `~_` | `select to end`, `select to start`, `select to top`, `select to bottom` |
| `~w`, `~b`, `~e`, `~2e`, `~W`, `~B`, `~E` | `select to word 1`, `select to back 1`, `select to wordend 1`, `select to wordend 2`, and the same with `-p` |
| `~/text`, `~/` | `select to /text` (the text included), `select to /` (the text searched for last) |
| `*` | `cursor` (with no cursor yet: put at what a search of peek found, or at `$line`) |
| `*12`, `*12:9`, `*12^`, `*12$`, `*.` | `cursor 12`, `cursor 12:9`, `cursor 12 start`, `cursor 12 end`, `cursor .` (`.`: `$line`) |
| `*^^`, `*:`, `*_` | `cursor top`, `cursor middle`, `cursor bottom` (`*^` is the start of the line) |
| `*^`, `*$` | `cursor start`, `cursor end` |
| `*+3`, `*-2w`, `*+1W`, `*+l` | `cursor +3`, `cursor -2w`, `cursor +1W`, `cursor +1l` (no number: one) |
| `*u`, `*d`, `*l`, `*r`, `*3d` | `cursor up 1`, `cursor down 1`, `cursor left 1`, `cursor right 1`, `cursor down 3` |
| `*w`, `*b`, `*e`, `*W`, `*B`, `*E` | `cursor word 1`, `cursor back 1`, `cursor wordend 1`, and the same with `-p` (`W`: all between blanks is a word) |
| `*/text`, `*?text`, `*/`, `*?` | `cursor /text`, `cursor ?text`, `cursor /` (the next place of the text searched for last), `cursor ?` (the place before) |
| `*12/text`, `*./text` | `cursor 12/text`, `cursor ./text` (searched for from the start of the line) |
| `*! text`, `*20! text` | `cursor put text`, `cursor repeat 20 text` (the text at the cursor, once or 20 times) |
| `*p`, `*\` | `cursor paste`, `cursor break` (`$clip` at the cursor, or the line broken there) |
| `!!`, `!3` | `again 1`, `again 3` |
| `a%+6`, `g+12/text` ... | the same with blanks: `input % +6`, `get +12 /text` |
| `1` ... `64` | `macro 1` ... `macro 64` |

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
