# Installing and running Beeline
Beeline is a line editor in a window. There is a build for each platform, with the .NET runtime built into the program, so nothing else has to be installed. On Windows there is also an installer. Each build is a folder that can be put anywhere and run from there.

The home of Beeline is [beeline-editor.com](https://beeline-editor.com), and the source is on [GitHub](https://github.com/artstisen/beeline-editor).

## Download and run Beeline
Download the latest Beeline archive for your platform from the [releases page](https://github.com/artstisen/beeline-editor/releases), and unpack it in a directory of your choice: the archive holds a folder _Beeline_ with the program, `Beeline` (`Beeline.exe` on Windows), and the files the program needs.

Keep the folder _lang_ next to the program: it holds the languages other than English.

Next to the program is also the user manual, _Beeline-User-Manual.md_ (all the guides of Beeline in one file). The manual is also on the releases page as a PDF (`Beeline-User-Manual-0.5.3.pdf`), to read or print.

_LICENSE.txt_ there is the license of Beeline (MIT), and _THIRD-PARTY-NOTICES.txt_ has the licenses of the software that comes with Beeline: AsciiCanvas, the fonts, Avalonia, Skia, HarfBuzz, .NET and the color schemes.

| Platform | Download |
|---|---|
| Windows (most PCs) | `Beeline-0.5.3-win-x64-setup.exe` (installer) or `Beeline-0.5.3-win-x64.zip` |
| Windows on ARM | `Beeline-0.5.3-win-arm64-setup.exe` (installer) or `Beeline-0.5.3-win-arm64.zip` |
| Linux (most PCs) | `Beeline-0.5.3-linux-x64.tar.gz` |
| Linux on 64-bit ARM (Raspberry Pi with a 64-bit system) | `Beeline-0.5.3-linux-arm64.tar.gz` |
| Linux on 32-bit ARM (Raspberry Pi with a 32-bit system) | `Beeline-0.5.3-linux-arm.tar.gz` |
| macOS on Apple silicon (M1 and later) | `Beeline-0.5.3-osx-arm64.tar.gz` |
| macOS on Intel | `Beeline-0.5.3-osx-x64.tar.gz` |

On Linux and macOS, unpack the archive with ```tar -xzf Beeline-0.5.3-linux-x64.tar.gz``` (use the name of the file you downloaded): the program is then ready to run.

### Installer for Windows
Run `Beeline-0.5.3-win-x64-setup.exe` (`win-arm64` on Windows on ARM). It installs Beeline for you, without administrator rights, or for all users, if you choose that in the first dialog. It adds Beeline to the start menu, and to the desktop if you want, and Beeline can be uninstalled in the settings of Windows (Apps).

- Started from the start menu or the desktop, Beeline starts in your Documents folder (unless the setting `startdir` names another)
- Two choices, both ticked: _Add Beeline to the PATH_, so `Beeline notes.md` works in a terminal opened after the installation, and _Add Beeline to "Open with"_ for text and Markdown files (`.txt`, `.md`, `.markdown`), so a right-click on a file in Explorer offers Beeline. The files still open with the program they had, until you choose Beeline there (see [Open files with Beeline](#open-files-with-beeline)). Uninstalling takes both away
- Installed for you, Beeline keeps the data in the folder `data` next to the program; installed for all users, in "Beeline/data" in your application data (see [Good to know](#good-to-know)). Uninstalling leaves the data, your settings and lists
- The installer is not signed, so Windows may warn that it comes from an unknown publisher: choose _More info_, then _Run anyway_. To check that the file is the one released, compare the checksum (see [Check the download](#check-the-download))

### Run Beeline
Start the program in the folder _Beeline_:

- **Windows**: double-click `Beeline.exe`, or type ```.\Beeline``` in a terminal in that folder
- **Linux and macOS**: type ```./Beeline``` in a terminal in that folder, or open it from your file manager. If you unpacked it with something other than `tar` (some programs drop the permission to run it), make it executable once with ```chmod +x Beeline```. On macOS the program is not signed: if macOS refuses to open it, type ```xattr -dr com.apple.quarantine .``` once in the folder (the libraries next to the program need it too)

The window of Beeline opens, and everything is typed at the prompt there. To start it from anywhere, make a shortcut to the program, or put the folder on your `PATH`. The installer for Windows puts it there for you, and on Linux `install-desktop.sh` makes a link in `~/.local/bin` (see [Open files with Beeline](#open-files-with-beeline)).

### Check the download
The releases page also has `Beeline-0.5.3-checksums.txt`: the SHA256 checksum of each file in the release. With it you can check that a file arrived whole and unchanged. Put it in the folder with your download, and:

- **Linux**: `sha256sum -c Beeline-0.5.3-checksums.txt --ignore-missing` checks the files you downloaded, and says `OK` for each
- **macOS**: `shasum -a 256 -c Beeline-0.5.3-checksums.txt --ignore-missing` does the same
- **Windows**: `Get-FileHash Beeline-0.5.3-win-x64.zip` in PowerShell shows the checksum: compare it with the line for that file in `Beeline-0.5.3-checksums.txt` (upper or lower case does not matter)

## Good to know
Beeline keeps the settings and lists (the history, the hotlist, the tags, the registers, the macros, the commands typed ...) in a directory named "data", next to the program, so the folder of Beeline can be moved, or put on a USB stick, and the settings go with it. If the directory Beeline is started in has a directory "data" with Beeline's settings in it (`settings.ini`), that one is used instead (a folder "data" that belongs to something else, such as a web site, is left alone). Type `data` at the prompt to go to the data directory.

Keep the program in a separate folder, not with your writing: then none of your texts are lost when the program folder is replaced or removed.

To update Beeline, close it and unpack the new archive over the old folder (or run the new installer). Keep the folder `data`: it has your settings and lists. To have the same settings on another computer, copy `data` there.

If the program directory cannot be written to (as for a program installed for all users), or the "data" directory there was made by another user (when Beeline was run once with `sudo`), the data directory is "Beeline/data" in your application data (`~/.local/share` on Linux, `~/Library/Application Support` on macOS, `AppData\Local` on Windows).

What is in the data directory:

- `settings.ini`: the settings (see the [guide to the settings file](Guide-to-settings-file.md))
- `history.txt`: the files made or changed by a command (`recent`, `history`)
- `hotlist.txt`, `tags.txt` and `registers.txt`: the hotlist, the tags and the registers
- `peeks.txt`: the windows of `peek` kept to come back to, and the recent peeks
- `nav.txt`: the files you worked on, for `<`, `>` and `nav`
- `commandhistory.txt`: the commands typed, for `Up` and `again` at the next start
- `macros.txt`: the commands kept for the keys 1 to 64 (`macro`)
- `presets`: the presets you saved, and the settings `preset back` goes back to
- `log.txt`: the log, with what Beeline did with files (never what is in them)
- `buffers`: the buffer, `$buffer`, and where it came from
- `trash`: the trash, where `delete` puts what it deletes
- `temp`: the file that `again edit` puts commands in
- `paste-bin.txt`: the paste bin, when `clip` writes to it
- `lang`: any language files you add (see [Language files](#language-files))
- `spell`: the spell files that `spell` checks with (`en.utf-8.spl`, `da.utf-8.spl` ...: the spell files of Vim and Neovim, which do not come with Beeline), and your word list (`en.utf-8.add`). Download them from the [Vim spell file archive](https://ftp.nluug.nl/pub/vim/runtime/spell/); `status` shows the folder and the spell files found. See [Languages and spell files](Guide-to-shell.md#languages-and-spell-files)

Beeline does not let `rename`, `move` or `delete` touch the data directory, the folders in it (`buffers`, `presets`, `trash`, `temp`, `lang`, `spell`) or the files there, and the commands that change text (`insert`, `input`, `change`, `lines` ...) do not change those files: the settings, the lists and `log.txt`. The same goes for the presets, the file that tells where the buffer came from (`buffers/buffer.info`) and the list of the trash (`trash/trash.txt`), also when reached through a symbolic link. The paste bin is your text, and is not protected, nor are the files in `trash`, `temp`, `lang` and `spell`.

To test Beeline, or to change Beeline's files with the commands, type `protect off` at the prompt (it asks first): until Beeline ends, or `protect on`, the settings, the lists and the data directory can be changed, renamed, moved and deleted like any other file, and the prompt shows `[unprotected]`. `protect off` is never saved, so Beeline starts protected again. Beeline keeps writing these files while it runs, so a change can be written over: `set` saves the settings, a file changed is added to the history, and the commands typed are saved as you go. `registers.txt` is read again before each command, and `reload` reads the settings file after you have changed it.

The languages other than English are files in the folder "lang" next to the program (see [Language files](#language-files)).

## First start
Start Beeline, and the window opens with the prompt at the bottom. Everything is typed there, and `exit` (or the close button of the window) leaves it.

- Beeline starts in the directory it was started in (started with a double-click, usually the folder of the program; a shortcut can set another), unless the setting `startdir` names another: `set startdir ~/projects`, or `set startdir last` to go on where you left it (see [Start directory](Guide-to-shell.md#start-directory))
- `cd`, `open` and `peek` take you to the directory and the file you want, and `open` alone shows the file you work on (`$file`); `recent` and `hot` list the files and directories you used last, and `open 1` goes back to the file of row 1
- At the start the buffer is the file you work on (`$file` and `@`): `a` types a note into it, and `write notes.md` writes it to a file. `set startbuffer false` starts with the file you worked on last instead (see [Buffer](Guide-to-shell.md#buffer))
- The size of the window, the font, the font size and the colors are settings: `set columns 120`, `set fontsize 22`, `set font 2`, `set colorscheme nord` (see [Window](Guide-to-settings-file.md#window)). `preset lush` changes the whole look at once (see [Presets](Guide-to-shell.md#presets))
- `Alt+Enter` or `F11` switches the window to full screen and back (on macOS `Ctrl+Cmd+F`)
- Beeline starts plain: no line across the window, no info line, no texture, and the usual keys on the line you type. [Configuring Beeline](Guide-to-configuring.md) shows how to turn on each one: the line across the window, the info line, the prompt at the top, the texture and the keys of Vim

The [guide to the line editor](Guide-to-shell.md) describes the commands, and the [tutorial](Guide-to-shell-tutorial.md) shows how to work with Beeline.

### Open files with Beeline
Beeline opens the files it is started with, as other editors do: from "Open with" in the file manager, a file dropped on the program, or a terminal:

```
Beeline notes.md            open notes.md, as "open notes.md" at the prompt
Beeline notes.md +12        at line 12 (also Beeline +12 notes.md)
Beeline a.md b.md c.md      open a.md: the three are the last list, so "open 2" opens b.md
```

- The file is `$file`, shown as `open` shows it, and Beeline is in the folder of the file, so `ls` and `peek other.md` work at once. `pr` goes back to the line the file was opened at
- A relative path is taken from the directory Beeline is started in. Beeline tells when the file is not there (`new` makes it), and goes to a directory given in place of a file
- Beeline takes only files from the command line, no options: a word that starts with `-` is taken as the name of a file. `+12` is a line, unless a file of that name is there
- Each file opened from the file manager starts a new window of Beeline. Two windows of Beeline can be open at once: they share the buffer and the lists, and neither loses changes

**Windows.** The installer adds Beeline to the `PATH` and to "Open with" (see [Installer for Windows](#installer-for-windows)). Right-click a `.md` or `.txt` file, choose _Open with_, then Beeline; _Choose another app_ there, with _Always_, makes Beeline the program for those files. With the zip, choose _Open with_ → _Choose another app_ → _Choose an app on your PC_, and pick `Beeline.exe` in the folder of Beeline. To type `Beeline` in any terminal, add that folder to your `PATH`: search for _environment variables_ in the start menu, open _Edit environment variables for your account_, and add the folder to `Path`.

**Linux.** Run `install-desktop.sh` once in the folder of Beeline (`./install-desktop.sh`). It needs no root, and makes Beeline a program of your desktop:

- Beeline is in the menu of programs, with the icon of Beeline, and starts there with a click, without a terminal, in the folder of Beeline
- The file manager offers it for text and Markdown files: right-click a file, then _Open With_. There you can also make Beeline the program for such files, so a double-click opens them in Beeline
- `beeline notes.md` works in a terminal: the script makes a link in `~/.local/bin` (most systems have it on the `PATH`; the script tells when yours does not)

The script writes `~/.local/share/applications/beeline.desktop` with the path of the folder of Beeline. After moving the folder, run the script again there. `./install-desktop.sh --remove` takes Beeline out of the menu, "Open With" and `~/.local/bin` again, and leaves the folder of Beeline as it is.

**macOS.** Start Beeline with a file in a terminal, in the folder of Beeline: `./Beeline notes.md`. A file opened from the Finder does not reach Beeline: open it at the prompt.

## Specifications
The numbers and limits of Beeline 0.5.3, in one place. A value that a setting changes is given with the name of the setting, the default and the range (see the [guide to the settings file](Guide-to-settings-file.md)); the others are fixed.

### Program
| | |
|---|---|
| Builds | Windows (x64, ARM64), Linux (x64, ARM64, ARM) and macOS (Intel, Apple silicon) |
| Requirements | None: each build is self-contained, with the .NET 10 runtime in the program file |
| Downloads | A zip for Windows, with an installer next to it, and a tar.gz for Linux and macOS. Each download has a SHA256 checksum (see [Check the download](#check-the-download)) |
| Data directory | `data` in the directory Beeline is started in, when that has a `settings.ini`; else `data` next to the program; else "Beeline/data" in your application data, when the program folder cannot be written to |
| Languages | English built in, and ten languages as files in the folder `lang` (see [Language files](#language-files)) |
| Settings | 62 settings in `settings.ini`. A settings file that cannot be read is kept as `settings.ini.bad`, and Beeline starts with the defaults |

### Files
| | |
|---|---|
| Largest file | 10 MB. A larger file is not opened or changed, and Beeline says so |
| Encodings read | UTF-8 (with or without a byte order mark), UTF-16 and UTF-32 (by the byte order mark), and Windows-1252 for anything else. A file with a NUL byte and no byte order mark is not a text file, and is refused |
| Encoding written | UTF-8. A byte order mark is kept when the file had one. A file read as UTF-16, UTF-32 or Windows-1252 is written as UTF-8 (`convert` shows how a file is stored before you change it) |
| Line endings | A file keeps the kind of line endings it has. New files get the setting `newlineendings` (**system**: CRLF on Windows, LF on Linux and macOS; or lf, crlf). A file with mixed line endings is refused by the commands that change lines, until `convert notes.md lf` (or crlf) makes them one kind |
| Safe writing | A file is never left empty or half written. A file that is there is written to a temporary file next to it (`notes.md.1a2b3c4d.tmp`), which is flushed to the disk and then put in the place of the file in one step; if anything fails, the file is as it was. A new file is made only if no file of that name is there. The lists that only grow (the log, the list of the trash, the paste bin when added to) are added to at the end. The creation time, and the hidden attribute on Windows or the permissions on Linux and macOS, are kept. A read-only file is not written |
| Trash | `delete` moves files and directories to the folder `trash` in the data directory (setting `deletetotrash`, **true**), with the date and time in front of the name, and only after "yes" typed in full. Beeline never empties the trash: delete what is in it yourself when you no longer need it |
| Buffer | One buffer, `$buffer`, kept in the folder `buffers` of the data directory with the file it is written to, so nothing typed in it is lost when Beeline is closed |

### Log
| | |
|---|---|
| What is logged | Each command by name, and each file operation by path, with the date and time. Never the text of a file, and never a text searched for. `log` shows the last 20 lines, and `log 50` the last 50 |
| Lines | The last 1000 lines are kept while Beeline runs. A line longer than 400 characters is cut |
| Log files | `log.txt` in the data directory, added to at the end. When Beeline starts and `log.txt` is larger than 1 MB, it becomes `log.old.txt` (in place of an older one), and a new `log.txt` is begun. So the log takes at most about 2 MB, also over a long time |

### Undo
| | |
|---|---|
| Steps | 50 commands back (setting `undosteps`, **50**, 10 to 200). One command is one step; in a short program, each command is a step |
| Largest file | 2 MB: a command that changes a larger file cannot be undone, and Beeline says so |
| All steps together | At most 32 MB of text; past that, the oldest steps go |
| What is undone | The text of files: the commands that put in, change, move and take out lines and words, `format`, `trim`, `spell`, `convert`, and `write` over a file. Not `new`, `copy`, `rename`, `move` and `delete` (`delete` moves to the trash, so a file can be taken back from there) |
| Kept | While Beeline runs. A step is not undone when the file was changed since by another program |

### Lists
| What | How many | File in the data directory |
|---|---|---|
| Commands typed (`Up`, `again`) | 50 (setting `commandhistory`, **50**, 0 to 200; 0 keeps none on disk) | `commandhistory.txt` |
| Files made or changed (`history`) | 100, the newest first | `history.txt` |
| Files changed last (`recent`) | 9 | `history.txt` |
| Peeks read last (`recent`) | 10 | `peeks.txt` |
| Files worked on (`nav`, `<` and `>`) | 50, the oldest go first | `nav.txt` |
| Files grabbed (`grab`) | No limit | Kept while Beeline runs |
| Files of the last split (`$split`) | 2 | Kept while Beeline runs |
| Saved peeks (`peek save`) | No limit (a name of at most 40 characters) | `peeks.txt` |
| Directories of the hotlist | 100 | `hotlist.txt` |
| Tags | No limit (a name of at most 40 characters) | `tags.txt` |
| Registers | No limit | `registers.txt` |
| Macros | 64, the numbers 1 to 64 | `macros.txt` |
| What a command wrote (`$out`) | The last 10,000 lines | (kept while Beeline runs) |
| Scrollback of the window | 1000 rows (setting `scrollback`, **1000**, 0 to 10000) | (kept while Beeline runs) |

### Commands
| | |
|---|---|
| `diff` | At most 2000 lines that differ (removed and added together); lines that are only added or only removed have no limit. Three lines that are the same around each change |
| `find` | At most 5000 results. A line found is shown cut to 200 characters. Hidden files and directories are skipped, and links to directories are not followed. `find -t` reads text files up to 10 MB, and lists at most 100000 files to read. A pattern gets at most 1 second for each line |
| `run` | At most 10 runs inside each other, so a script that runs itself stops. `run -r` runs a script 1 to 1000 times |
| `lines ... dup`, `blank` | 1 to 500 copies |
| `lines ... numbers` | Numbers up to 999999999 (9 digits, as Markdown reads them) |
| `format` | HTML, CSS and XML (also SVG), with an indent of two spaces. A file nested deeper than 512 levels (256 in CSS) is left as it is |
| `spell` | The spell files of Vim and Neovim (`en.utf-8.spl` ...) in the folder `spell` of the data directory; Beeline does not come with them. Three suggestions in the list, six in the question. Suggestions are looked for during 2 seconds; the rows after that have none, and `spell 40` finds them for row 40 |
| `calc` | At most 10 decimals in a result |
| `clip` | Beeline waits up to 5 seconds for the clipboard of the system |
| `autopeek` | A file up to 4 MB is read again to see whether it has changed |

## Language files
English is built into Beeline. The other languages are text files in a folder named `lang` next to the Beeline program: `de.txt` (German), `da.txt` (Danish), `nb.txt` (Norwegian), `sv.txt` (Swedish), `es.txt` (Spanish), `fr.txt` (French), `it.txt` (Italian), `pl.txt` (Polish), `nl.txt` (Dutch) and `fi.txt` (Finnish). `set language de` uses one, and `set language en` goes back to English. `status` lists the languages, how much of each is translated, and where each file is.

The language files come with Beeline; keep the folder next to the program when you copy or move the program. If the folder is missing, those languages cannot be used (and if one of them was chosen, Beeline starts in English and keeps the choice for when the file is back).

The language files can also be downloaded separately, as the **language file pack** on the [releases page](https://github.com/artstisen/beeline-editor/releases) (`Beeline-languages-0.5.3.zip`): the folder `lang` with the language files, a read-me and the license. Unzip it next to the Beeline program to put the folder `lang` in place. In the source, the files are in `Beeline/Lang/External`, and `./publish.ps1 languages` makes the pack in _publish/languages_.

Beeline also looks for a folder `lang` in the data directory, and uses it first. A language file there (or next to the program):

- **Changes a translation**: copy the file into the folder in the data directory, and edit the translations: your copy is used instead of the file next to the program, which a new version of Beeline replaces
- **Adds a language**: a file named after the language code (`pt.txt`, `cs.txt`, `pt-br.txt`, in any letter case: `PT-BR.txt`) is found automatically, and `set language pt` uses it. The first line gives the name of the language: `# Beeline: Português (pt)`

The files are UTF-8 text, with each text in English and the translation below it:

```
en: "Delete file"
pl: "Usuń plik"
```

A translation left empty, or missing, is shown in English. Keep the placeholders (`{0}`) and the commands as they are. In the source, `python tools/langfile.py pl path/to/pl.txt` makes a file with all the texts of Beeline (or brings one up to date, keeping the translations), and `python tools/checklang.py pl path/to/pl.txt` checks it.

## Building from source
With the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), Git and PowerShell installed, get AsciiCanvas (the grid of characters the window is drawn on) and build:

```
./tools/get-asciicanvas.ps1
dotnet build Beeline.sln -c Release
```

The program files are then in _Beeline/bin/Release/net10.0_.

To build programs that include the .NET runtime (so nothing has to be installed to run them), run ```./publish.ps1``` with PowerShell. It creates a build for each platform in the directory _publish_.

It also packs each build for a release in _publish/release_: a zip for Windows, and a tar.gz for Linux and macOS (where the program is marked as executable), each with a folder _Beeline_. The installers for Windows, the user manual as a PDF, the language file pack (`Beeline-languages-0.5.3.zip`) and the checksums go there too. `./publish.ps1 win-x64,languages` builds only the ones named.

`publish.ps1` needs PowerShell 7.3 or later, Python and Typst (for the user manual), and Inno Setup 6 on Windows (for the installers). It runs the tests first, and publishes nothing if one fails (`-SkipTests` leaves them out, but for the test that checks the guide to the commands against `help`); the version must be the same in `Beeline.csproj` (`Version`, `AssemblyVersion`, `FileVersion`) and in `DialogText.ApplicationVersion`.

When a build is published again, the archives in _publish/release_ are replaced, so only the new ones are there.
