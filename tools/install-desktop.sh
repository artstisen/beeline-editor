#!/bin/sh
# Beeline as a program of the desktop of Linux, for the user who runs it (no root): in the menu of programs with its
# icon, in "Open with" of the file manager for text and Markdown files, and "beeline notes.md" in a terminal (a link in
# ~/.local/bin). Run it in the folder of Beeline, next to the program, once, and again after the folder is moved:
#
#   ./install-desktop.sh            add Beeline
#   ./install-desktop.sh --remove   take it away again (the folder of Beeline stays)
#
# It writes ~/.local/share/applications/beeline.desktop with the path of this folder, and the link
# ~/.local/bin/beeline. Nothing else is changed: the file manager opens files with the program chosen for them, until
# Beeline is chosen there
set -eu

# (CDPATH empty: with it, cd writes the folder, and it would be in the path twice)
folder=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
apps="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
bin="$HOME/.local/bin"
desktop="$apps/beeline.desktop"

# ~/.local/bin/beeline is a link to a program Beeline (of this folder or another), as this script makes it. Another
# program of that name (the beeline of Apache Hive) is left as it is
ours() {
    [ -L "$bin/beeline" ] && [ "$(basename -- "$(readlink -- "$bin/beeline")")" = Beeline ]
}

case "${1:-}" in
    --remove)
        rm -f "$desktop"
        # (only a link to Beeline: a file or link of that name made otherwise is left)
        if ours; then rm -f "$bin/beeline"; fi
        update-desktop-database "$apps" 2>/dev/null || true
        echo "Beeline is taken out of the menu, Open with and ~/.local/bin"
        exit 0
        ;;
    "")
        ;;
    *)
        echo "Usage: ./install-desktop.sh (add Beeline), ./install-desktop.sh --remove (take it away)" >&2
        exit 2
        ;;
esac

if [ ! -x "$folder/Beeline" ]; then
    echo "Run it in the folder of Beeline: the program Beeline is not next to it ($folder)" >&2
    exit 1
fi

mkdir -p "$apps" "$bin"
# The path in Exec, in quotes: a blank in it stays, and \, ", \`, $ and % are written as the desktop file wants them (a
# backslash first: four of them, as the file reads two as one, and a quoted argument two as one again)
program=$(printf '%s' "$folder/Beeline" | sed -e 's/\\/\\\\\\\\/g' -e 's/["`$]/\\\\&/g' -e 's/%/%%/g')
# (the path in Icon and Path is a string: a backslash written as two)
plain=$(printf '%s' "$folder" | sed -e 's/\\/\\\\/g')
cat > "$desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Beeline
GenericName=Text Editor
Comment=A line editor in a window
Exec="$program" %F
Path=$plain
Icon=$plain/beeline.png
Terminal=false
MimeType=text/plain;text/markdown;text/x-markdown;
Categories=Utility;TextEditor;
StartupWMClass=Beeline
EOF
# (a file, folder or link of that name made otherwise is left, as --remove leaves it)
if { [ -e "$bin/beeline" ] || [ -L "$bin/beeline" ]; } && ! ours; then
    echo "$bin/beeline is there already, and is not a link to Beeline: left as it is" >&2
else
    ln -sfn "$folder/Beeline" "$bin/beeline"
fi
update-desktop-database "$apps" 2>/dev/null || true

echo "Beeline is in the menu of programs, and in Open with for text and Markdown files"
case ":$PATH:" in
    *":$bin:"*) echo "In a terminal: beeline notes.md" ;;
    *) echo "In a terminal: ~/.local/bin/beeline notes.md (or add ~/.local/bin to your PATH)" ;;
esac
