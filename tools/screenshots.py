"""Screenshots of Beeline for the README and the guides, as PNG images of the window of Beeline.

    python tools/screenshots.py [--program PATH] [scene ...]

Beeline is copied from its build (publish/win-x64, made by publish.ps1 win-x64, unless --program gives another
folder) into a folder of its own in the temp folder, with a data directory made for the screenshots, so nothing of the
user's is shown or changed. The demo project is a made-up writing project in C:\\Writing. Each scene starts the window
in the project, types the commands (pasted, so the layout of the keyboard does not matter) and keys, and saves the
window as a PNG in docs/screenshots, each in another look (LOOK_OF). Run it again
after a change of the screens. Leave the computer alone meanwhile: the window must stay in front while it is typed in
and taken.

Needs Windows, and the Python package Pillow (pip install pillow). The texts of the demo project are made up for it.
"""
import argparse
import ctypes
import ctypes.wintypes as wt
import os
import re
import shutil
import sys
import tempfile
import time

from PIL import Image, ImageDraw, ImageGrab

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'docs', 'screenshots')
WRITING = r'C:\Writing'
PROJECT = os.path.join(WRITING, 'Harbour Lights')
MARKER = os.path.join(WRITING, '.beeline-demo')
# The screenshot tool of Blyant makes the same demo in the same place, with its own marker: either marker tells the
# demo, and both are written, so each tool can make the demo again after the other
MARKERS = {MARKER: 'Beeline', os.path.join(WRITING, '.blyant-demo'): 'Blyant'}
COLS, ROWS = 100, 30

# ---------------------------------------------------------------------------------------------------------------
# The demo project (made up for the screenshots)

CHAPTER_1 = """# Chapter 1: The Lamp Room

The ferry was late, as it always was in October, and Maren Holt stood at the
rail with her collar up and watched the island come out of the rain.

It was smaller than she remembered. The lighthouse sat on its rock like a
pencil someone had forgotten on a table, and the keeper's cottage beside it
had lost half its whitewash to the wind.

> "Nobody keeps a light any more," the ferryman said. "The lamp keeps itself."

She did not answer. Her grandfather had kept that light for forty-one years,
and he had never once let it keep itself.

## The key

The key was where the letter said it would be: under the third stone of the
wall, wrapped in oilcloth, with a label in his square handwriting.

*For Maren. Wind the clock first.*

She wound the clock first.
"""

CHAPTER_2 = """# Chapter 2: Low Water

The tide tables were pinned to the kitchen wall, a year out of date. Maren
copied the new times into the margin in pencil, the way he used to.

At low water the causeway showed itself, a grey spine of stones running to the
mainland. At high water it was gone, and the island was an island again.

- Low water: 06:12 and 18:40
- High water: 12:25
- Sunset: 17:58

She walked out as far as the third marker and turned back.
"""

CHAPTER_3_LINES = [
    "# Chapter 3: The Logbook",
    "",
    "The logbook was in the drawer of the chart table, under a tin of matches and",
    "a pair of reading glasses with one arm mended in wire.",
    "",
    "Maren opened it at the last page. The entries stopped in **March**, in the",
    "middle of a sentence, and the harbour lights were listed one by one down the",
    "margin, each with a tick beside it.",
    "",
    "## The entries",
    "",
    "- *Harbour mouth:* steady green, all night",
    "- *North pier:* red, flashing every four seconds",
    "- *The Teeth:* white, two flashes, then dark",
    "",
    "She read them twice. The Teeth had been dark for years; the harbour board had",
    "said so in a letter she still had somewhere. But her grandfather had ticked",
    "it every night until March.",
    "",
    "> Saw the Teeth again tonight. Two flashes. Nobody on the rocks.",
    "",
    "She closed the book and listened to the clock.",
    "",
]
for n in range(1, 9):
    CHAPTER_3_LINES += [
        "## Night %d" % n if n > 1 else "## The first night",
        "",
        "The wind came round to the east after midnight and the windows of the lamp",
        "room hummed like a glass rubbed with a wet finger. Maren sat on the iron",
        "steps with the logbook on her knees and watched the harbour lights.",
        "",
        "Steady green. Red, every four seconds. And out past the north pier, where the",
        "chart showed nothing but broken water, two white flashes, then dark.",
        "",
        "She wrote the time in the margin: **%02d:%02d**." % (1 + n % 4, (n * 13) % 60),
        "",
    ]
CHAPTER_3_LINES += [
    "## Morning",
    "",
    "In the morning she rang the harbour office. See the [notes on the call]",
    "(../research/interview-notes.txt) for what the clerk said.",
    "",
]
CHAPTER_3 = "\n".join(CHAPTER_3_LINES)

FILES = {
    'chapter-01.md': CHAPTER_1,
    'chapter-02.md': CHAPTER_2,
    'chapter-03.md': CHAPTER_3,
    'chapter-04.md': "# Chapter 4: The Teeth\n\n(To be written: Maren rows out at low water.)\n",
    'outline.md': """# Harbour Lights: outline

1. The Lamp Room: Maren arrives, finds the key
2. Low Water: the causeway, the tide tables
3. The Logbook: the lights he ticked every night
4. The Teeth: the light that should be dark
5. The Harbour Board: what the letter did not say
""",
    'characters.md': """# Characters

**Maren Holt**: thirty-four, a surveyor, the keeper's granddaughter.
**Elias Holt**: the keeper, forty-one years on the island.
**Jon Arvik**: the ferryman, who knows more than he says.
""",
    'todo.md': """# To do

## Now

- [ ] Check the tide times in chapter 2 against the tables
- [ ] Give the ferryman a reason to stay on the island
- [ ] Read chapter 3 aloud

## Done

- [x] Move the logbook scene to chapter 3
""",
    os.path.join('research', 'tides.md'): """# Tides

Spring tides near the full and the new moon; neap tides between.
The causeway is dry for about two hours either side of low water.
Use the times for the second week of October.
""",
    os.path.join('research', 'lighthouse-history.md'): """# The lighthouse

Built of granite, first lit with an oil lamp, later converted to electric.
Keepers lived on the rock until the light was automated.
The clock drove the lens; it had to be wound every four hours.
""",
    os.path.join('research', 'interview-notes.txt'): """Notes from a call with the harbour office (made up for the story)

- The light on the Teeth was taken out of service years ago
- No one has asked about it since
- "If you see it flashing, it is not ours"
""",
    os.path.join('drafts', 'chapter-03-first.md'): "# Chapter 3 (first draft)\n\nThe logbook was in the drawer.\n",
    os.path.join('drafts', 'opening-lines.md'): "# Openings to try\n\n- The ferry was late.\n- The lamp keeps itself.\n",
}

# Code next to the book, for the colors of a peek: a tool that counts words, and the page of the book
TOOLS = os.path.join(WRITING, 'Tools')
SITE = os.path.join(WRITING, 'Website')

OTHER_PROJECTS = {
    os.path.join(TOOLS, 'WordCount.cs'): '// Counts the words of each chapter of a book, and the words of the whole book\nusing System.Text.RegularExpressions;\n\nnamespace HarbourLights.Tools;\n\ninternal static partial class WordCount\n{\n    // A word: letters and digits, with an apostrophe inside ("keeper\'s")\n    [GeneratedRegex(@"[\\p{L}\\p{N}]+(?:\'[\\p{L}]+)?")]\n    private static partial Regex Word();\n\n    private static int Main(string[] args)\n    {\n        var folder = args.Length > 0 ? args[0] : ".";\n        var total = 0;\n        foreach (var path in Directory.GetFiles(folder, "chapter-*.md").Order())\n        {\n            var count = Word().Count(File.ReadAllText(path));\n            total += count;\n            Console.WriteLine($"{Path.GetFileName(path),-16} {count,6:N0}");\n        }\n\n        Console.WriteLine($"{"Total",-16} {total,6:N0}");\n        return total > 0 ? 0 : 1;\n    }\n}\n',
    os.path.join(SITE, 'index.html'): '<!DOCTYPE html>\n<html lang="en">\n<head>\n  <meta charset="utf-8">\n  <title>Harbour Lights: a novel</title>\n  <link rel="stylesheet" href="style.css">\n</head>\n<body>\n  <!-- The page of the book: the cover, the first lines and the chapters -->\n  <header>\n    <h1>Harbour Lights</h1>\n    <p class="byline">A novel in five chapters</p>\n  </header>\n  <main>\n    <blockquote>\n      The ferry was late, as it always was in October.\n    </blockquote>\n    <ol class="chapters">\n      <li><a href="chapter-01.html">The Lamp Room</a></li>\n      <li><a href="chapter-02.html">Low Water</a></li>\n      <li><a href="chapter-03.html">The Logbook</a></li>\n      <li><a href="chapter-04.html" class="soon">The Teeth</a></li>\n    </ol>\n  </main>\n  <footer>&copy; 2026 Harbour Lights</footer>\n</body>\n</html>\n',
    os.path.join(WRITING, 'Short Stories', 'the-salt-road.md'):
        "# The Salt Road\n\nThey carried salt over the hills in the dry months, two donkeys and a boy.\n",
    os.path.join(WRITING, 'Short Stories', 'winter-orchard.md'):
        "# Winter Orchard\n\nThe apples that nobody picked hung on the bare trees like lanterns.\n",
    os.path.join(WRITING, 'Blog', 'on-revising.md'):
        "# On revising\n\nThe second draft is where the story finds out what it is about.\n",
}


def hide(path):
    # Hidden on Windows: the marker is not listed by ls
    ctypes.windll.kernel32.SetFileAttributesW(path, 0x02)


def make_demo():
    """The demo project in C:\\Writing (made again each time; a C:\\Writing that is not the demo is left alone)"""
    if os.path.exists(WRITING) and not any(os.path.exists(marker) for marker in MARKERS):
        sys.exit(WRITING + ' is there and is not the demo of this script: nothing was changed')
    if os.path.exists(WRITING):
        shutil.rmtree(WRITING)
    os.makedirs(WRITING)
    for marker in MARKERS:
        with open(marker, 'w', encoding='utf-8') as f:
            f.write('Made by tools/screenshots.py of Beeline (or of Blyant). It is made again each time the script '
                    'runs.\n')
        hide(marker)
    for i, (name, text) in enumerate(FILES.items()):
        path = os.path.join(PROJECT, name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        # (when each file was last changed: the same each time, a few hours apart, as ls -d and find -d show it)
        when = time.mktime((2026, 11, 18, 21, 0, 0, 0, 0, -1)) - i * (7 * 3600 + 23 * 60)
        os.utime(path, (when, when))
    for path, text in OTHER_PROJECTS.items():
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
    # An old letter in Windows-1252, with CRLF (for convert: Beeline changes files in UTF-8 only)
    with open(os.path.join(PROJECT, 'research', 'old-letter.txt'), 'wb') as f:
        f.write('Letter from the harbour board, 1987\r\n\r\nDear Mr Holt,\r\n'
                'the light on the Teeth is taken out of service in March.\r\n'
                'Ask for Søren at the office in Ærøskøbing.\r\n'.encode('cp1252'))
    # A picture (only its name and size are shown)
    with open(os.path.join(PROJECT, 'research', 'harbour-map.png'), 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + bytes(4096))


# ---------------------------------------------------------------------------------------------------------------
# The data directory of the demo: settings and lists

def p(*parts):
    return os.path.join(PROJECT, *parts)


SETTINGS = {
    'language': 'en', 'filetype': 'md', 'newlineendings': 'system', 'deletetotrash': 'true', 'clipboard': 'true',
    'pastebin': 'false', 'pastebinappend': 'false', 'pastebinfile': 'paste-bin.txt', 'paging': 'true',
    'completion': 'true', 'recentfirst': 'true', 'autopeek': 'false', 'markers': 'true',
    'splash': 'false', 'peeklines': '15', 'peekstep': '1', 'peekbigstep': '5', 'tabspaces': '4',
    'undosteps': '50', 'commandhistory': '50', 'startdir': '', 'lastdir': '', 'lastfile': '',
    'lastline': '',
    # (the lines above the prompt left out, as in the examples of the guides: they take two rows a command, and the
    # scenes show more commands than the window would hold with them; shell-infoline shows them. No buffer made at the
    # start: the scenes that use the buffer make one)
    'infoline': 'false', 'separator': 'false', 'startbuffer': 'false',
    # (the keys of Vim, as some scenes show the modes of the line typed)
    'editmode': 'vim',
    # (the window: as many columns and rows as the scenes were made for, at a font size that keeps the pictures small)
    'columns': str(COLS), 'rows': str(ROWS), 'fontsize': '16',
}

HISTORY = """2026-10-27 21:40\t14:1\t{c3}
2026-10-27 20:12\t1:1\t{outline}
2026-10-27 19:55\t5:1\t{c2}
2026-10-27 18:30\t3:1\t{tides}
2026-10-27 17:02\t1:1\t{characters}
2026-10-27 16:45\t2:1\t{salt}
2026-10-26 22:03\t1:1\t{c1}
2026-10-26 21:10\t1:1\t{todo}
""".format(c3=p('chapter-03.md'), outline=p('outline.md'), c2=p('chapter-02.md'), c1=p('chapter-01.md'),
           tides=p('research', 'tides.md'), characters=p('characters.md'), todo=p('todo.md'),
           salt=os.path.join(WRITING, 'Short Stories', 'the-salt-road.md'))

def make_data(work, settings):
    data = os.path.join(work, 'data')
    if os.path.exists(data):
        shutil.rmtree(data)
    os.makedirs(data)
    values = dict(SETTINGS, **settings)
    lines = ['; Beeline screenshots', '[SETTINGS]'] + ['%s=%s' % item for item in values.items()]
    files = {'settings.ini': '\n'.join(lines) + '\n', 'history.txt': HISTORY,
             'hotlist.txt': p('research') + '\n' + PROJECT + '\n'}
    for name, text in files.items():
        with open(os.path.join(data, name), 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)


# ---------------------------------------------------------------------------------------------------------------
# Running Beeline in its window: the commands pasted, the keys pressed, the window taken as a picture

user32 = ctypes.WinDLL('user32', use_last_error=True)
kernel32 = ctypes.WinDLL('kernel32', use_last_error=True)
dwmapi = ctypes.WinDLL('dwmapi')
# (the pixels of the screen, not scaled: the picture is the window as it is drawn)
try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except (AttributeError, OSError):
    pass

kernel32.GlobalAlloc.restype = wt.HGLOBAL
kernel32.GlobalAlloc.argtypes = [wt.UINT, ctypes.c_size_t]
kernel32.GlobalLock.restype = ctypes.c_void_p
kernel32.GlobalLock.argtypes = [wt.HGLOBAL]
kernel32.GlobalUnlock.argtypes = [wt.HGLOBAL]
user32.SetClipboardData.restype = wt.HANDLE
user32.SetClipboardData.argtypes = [wt.UINT, wt.HANDLE]
user32.GetForegroundWindow.restype = wt.HWND
user32.OpenClipboard.argtypes = [wt.HWND]
CF_UNICODETEXT, GMEM_MOVEABLE = 13, 0x0002
KEYEVENTF_KEYUP = 0x0002
VK = {'<Enter>': 0x0D, '<Esc>': 0x1B, '<Tab>': 0x09, '<BS>': 0x08, '<Up>': 0x26, '<Down>': 0x28, '<Left>': 0x25,
      '<Right>': 0x27, '<Home>': 0x24, '<End>': 0x23}
VK_CONTROL, VK_MENU, VK_V = 0x11, 0x12, 0x56


def set_clipboard(text):
    data = (text + '\0').encode('utf-16-le')
    for _ in range(20):
        if user32.OpenClipboard(None):
            break
        time.sleep(0.05)
    else:
        sys.exit('The clipboard could not be opened')
    try:
        user32.EmptyClipboard()
        handle = kernel32.GlobalAlloc(GMEM_MOVEABLE, len(data))
        pointer = kernel32.GlobalLock(handle)
        ctypes.memmove(pointer, data, len(data))
        kernel32.GlobalUnlock(handle)
        user32.SetClipboardData(CF_UNICODETEXT, handle)
    finally:
        user32.CloseClipboard()


def press(vk, ctrl=False):
    if ctrl:
        user32.keybd_event(VK_CONTROL, 0, 0, 0)
    user32.keybd_event(vk, 0, 0, 0)
    user32.keybd_event(vk, 0, KEYEVENTF_KEYUP, 0)
    if ctrl:
        user32.keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, 0)


def window_of(pid, seconds=15):
    """The main window of a process, once it is shown"""
    found = []
    proc = ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)

    def each(hwnd, _):
        owner = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and user32.IsWindowVisible(hwnd) and user32.GetWindowTextLengthW(hwnd) > 0:
            found.append(hwnd)
        return True

    end = time.time() + seconds
    while time.time() < end:
        found.clear()
        user32.EnumWindows(proc(each), 0)
        if found:
            return found[0]
        time.sleep(0.2)
    sys.exit('The window of Beeline was not shown')


def to_front(hwnd):
    # (Alt pressed and let go: Windows lets a program bring another window to the front after a key)
    user32.keybd_event(VK_MENU, 0, 0, 0)
    user32.keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, 0)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.3)
    if user32.GetForegroundWindow() != hwnd:
        sys.exit('The window of Beeline is not in front: leave the computer alone while the script runs')


def grab(hwnd):
    """The window as it is on the screen"""
    rect = wt.RECT()
    # (DWMWA_EXTENDED_FRAME_BOUNDS: the window without its invisible border)
    dwmapi.DwmGetWindowAttribute(hwnd, 9, ctypes.byref(rect), ctypes.sizeof(rect))
    return ImageGrab.grab(bbox=(rect.left, rect.top, rect.right, rect.bottom), all_screens=True)


def without_behind(image):
    """The picture without what is behind the window: Windows draws the border of one pixel half transparent, and the
    corners round. The border is painted, and the corners outside it are transparent"""
    scale = 8
    size = image.width * scale, image.height * scale
    radius = 8

    def rounded(inset):
        mask = Image.new('L', size, 0)
        box = [inset * scale, inset * scale, size[0] - 1 - inset * scale, size[1] - 1 - inset * scale]
        ImageDraw.Draw(mask).rounded_rectangle(box, (radius - inset) * scale, fill=255)
        return mask.resize(image.size, Image.Resampling.BOX)

    framed = Image.new('RGB', image.size, (63, 63, 63))
    # (a pixel more than the border at the corners, where it is mixed with what is behind)
    framed.paste(image.convert('RGB'), (0, 0), rounded(1).point(lambda value: 255 if value == 255 else 0))
    framed.putalpha(rounded(0))
    return framed


def picture(hwnd, path):
    to_front(hwnd)
    time.sleep(0.5)
    without_behind(grab(hwnd)).save(path, optimize=True)


def run(work, steps, path, project=PROJECT, take=picture):
    """Start Beeline in a project, type the steps, and take the window"""
    import subprocess
    proc = subprocess.Popen([os.path.join(work, 'Beeline.exe')], cwd=project)
    try:
        hwnd = window_of(proc.pid)
        # (time for the window to take keys: a command pasted sooner is lost, as happened on a busy computer after a long
        # run, and the picture shows the commands after it without it)
        time.sleep(7)
        for step in steps:
            to_front(hwnd)
            for part in re.split(r'(<[^>]+>)', step):
                if part == '<wait>':
                    time.sleep(1)
                elif part in VK:
                    press(VK[part])
                    time.sleep(0.3)
                elif part:
                    set_clipboard(part)
                    press(VK_V, ctrl=True)
                    time.sleep(0.4)
            time.sleep(1.2)
        time.sleep(1.5)
        take(hwnd, path)
    finally:
        proc.kill()
        proc.wait()
# ---------------------------------------------------------------------------------------------------------------
# The scenes: a name, a title, the settings, the arguments of Beeline, the keys, and if the cursor is drawn

# A setting of a scene that is not a setting of Beeline: the directory Beeline runs in, with its data directory (else
# one in the temporary folder of the system)
WORK_IN = '(work)'

SCENES = [
    # Commands typed at a prompt, lists numbered, in the colors of the terminal
    # The start: the splash screen (splash; left out of the others, which show more commands than the window would
    # hold with it)
    ('shell-start', 'Beeline started, with the splash screen',
     {'splash': 'true'},
     [PROJECT], ['<wait>', 'ls<Enter>'], True),
    ('shell', 'Beeline: commands typed at the prompt and numbered lists', {},
     [PROJECT], ['<wait>', 'ls<Enter>', 'peek 3 +3 4<Enter>', 'find -t keeper<Enter>', 'reg ch .<Enter>'],
     True),
    ('shell-todo', 'Beeline: a todo list kept with insert and shift!', {},
     [PROJECT], ['<wait>', 'insert todo.md +8 - [ ] Ask the harbour master<Enter>',
                            'shift! todo.md "tide times" Done<Enter>', 'peek todo.md<Enter>'], True),
    # A peek as a window into a file being changed: a search, a change shown again by itself (autopeek), undo
    ('shell-window', 'Beeline: a window into a chapter: search, change, the window again, undo',
     {'autopeek': 'true'},
     [PROJECT], ['<wait>', 'peek chapter-01.md 1-6<Enter>', 'clear<Enter>',
                            'peek chapter-01.md /wound the clock<Enter>',
                            'change chapter-01.md +22 She wound the clock, then the lamp.<Enter>',
                            'undo<Enter>'], True),
    # calc: a word target worked out, put in the outline, and a task made from it with $calc
    ('shell-calc', 'Beeline: calculations kept in $calc and put in files',
     {},
     [PROJECT], ['<wait>', 'calc 22 * 3500<Enter>', 'insert outline.md bottom Target: $calc words<Enter>',
                            'calc $calc / 70<Enter>', 'insert todo.md +8 - [ ] Write $calc words a day<Enter>',
                            'peek todo.md 3-9<Enter>'], True),
    # words and word: the words of a line numbered, one replaced, picked by number, without typing the line again
    ('shell-words', 'Beeline: words of a line numbered, and word 10 replaced with another word',
     {},
     [PROJECT], ['<wait>', 'words todo.md 5<Enter>', 'word todo.md 5 #10 replace almanac<Enter>',
                            'peek todo.md 3-7<Enter>'], True),
    # lines ... join: the sentences of a note on separate lines made one paragraph, as J in Vim
    ('shell-join', 'Beeline: three lines of a note joined into one with lines ... join',
     {},
     [PROJECT], ['<wait>', 'peek research/tides.md<Enter>', 'lines research/tides.md 3-5 join<Enter>',
                            'peek research/tides.md<Enter>'], True),
    # ls -d -s and find -d: when each file was last changed (and its size), lined up after the names
    ('shell-dates', 'Beeline: ls and find with the date each file was last changed',
     {},
     [PROJECT], ['<wait>', 'ls -d -s<Enter>', 'find -d chapter*<Enter>'], True),
    # Tags: files given a tag, listed by it, and $tag following a file with another tag
    ('shell-tags', 'Beeline: files given tags and listed by a tag',
     {},
     [PROJECT], ['<wait>', 'tag add chapter-02.md draft<Enter>', 'tag add chapter-04.md draft<Enter>',
                            'tag add research/tides.md research<Enter>', 'tag draft<Enter>',
                            'peek research/tides.md 1-2<Enter>', 'tags -f<Enter>'], True),
    # replace -n: the lines a replace would change, the question, and the replace done
    ('shell-replace', 'Beeline: replace -n shows what would change, and asks',
     {},
     [PROJECT], ['<wait>', '<wait>', 'replace -n chapter-01.md Maren Marit<Enter>', 'y<Enter>', 'undo<Enter>'], True),
    # @: a line found once, then insert, lines and shift go on with it without the file and the line typed again
    ('shell-at', 'Beeline: @ is the file and the line worked on last',
     {},
     [PROJECT], ['<wait>', 'peek todo.md /ferryman<Enter>', 'insert @ - [ ] Ask the harbour master<Enter>',
                            'lines @ end (chapter 4)<Enter>', 'shift @ up<Enter>', 'echo $file $line<Enter>',
                            'shift! @ Done<Enter>'], True),
    # again edit: a command typed wrong put in $cmd, fixed with replace, and run after the question. The data
    # directory is in the demo (WORK_IN): the path of $cmd is shown, and must be a made-up one
    ('shell-again', 'Beeline: a command typed wrong fixed in $cmd and run after a question',
     {WORK_IN: os.path.join(WRITING, 'Beeline')},
     [PROJECT], ['<wait>', 'insrt todo.md +8 - [ ] Ask the harbur master about the tides<Enter>',
                            'again edit<Enter>', 'replace $cmd insrt insert<Enter>',
                            'replace $cmd harbur harbour<Enter>', 'run $cmd<Enter>', '<Enter>'], True),
    # Saved peeks: a window kept, the file read elsewhere, and the window shown again; then the windows kept, listed.
    # (the data directory in the demo, as for shell-again: peeks.txt is written there)
    ('shell-peeks', 'Beeline: a window of peek kept, and shown again after moving around the file',
     {WORK_IN: os.path.join(WRITING, 'Beeline')},
     [PROJECT], ['<wait>', 'peek chapter-01.md +3 2<Enter>', 'peek save opening<Enter>',
                            'peek chapter-02.md +6 2<Enter>', 'peek save causeway<Enter>',
                            'peek chapter-01.md +21 2<Enter>',
                            'peek back opening<Enter>', 'peek saved<Enter>'], True),
    # input: lines typed into a file one after another, ended by a line with a dot
    ('shell-input', 'Beeline: lines typed into the outline with input',
     {},
     [PROJECT], ['<wait>', 'peek outline.md<Enter>', 'input outline.md<Enter>',
                            '6. The Crossing: Maren rows out to the Teeth<Enter>',
                            '7. Low Light: the lamp lit again<Enter>', '.<Enter>', 'peek outline.md<Enter>'], True),
    # The dot commands of input: a typo fixed with .u (the line back without its last word), the lines shown with .p
    ('shell-fix-line', 'Beeline: a line typed with input fixed with .u, and the lines shown with .p',
     {},
     [PROJECT], ['<wait>', 'input outline.md<Enter>',
                            '6. The Crossing: Maren rows out to the Teeth<Enter>',
                            '7. Low Light: the lamp lit agian<Enter>', '.u<Enter>', 'again<Enter>',
                            '.p<Enter>', '.<Enter>'], True),
    # word ... break: a long line of a note broken in two before a word, by the number words shows
    ('shell-break', 'Beeline: a long line of a note broken in two before a word',
     {},
     [PROJECT], ['<wait>', 'peek research/tides.md<Enter>', 'words research/tides.md 4<Enter>',
                            'word @ 9 break<Enter>', 'peek research/tides.md<Enter>'], True),
    # replace -x: a regular expression with groups, shown first and asked
    ('shell-regex', 'Beeline: replace -x with a regular expression and groups, shown first and asked',
     {},
     [PROJECT], ['<wait>', 'replace -x -n outline.md "^(\\d)\\. ([^:]+):" "\\1. **\\2**:"<Enter>', 'y<Enter>',
                            'peek outline.md<Enter>'], True),
    # convert: an old letter in Windows-1252 made UTF-8 with LF, the lines outside ASCII shown first
    ('shell-convert', 'Beeline: an old letter in Windows-1252 converted to UTF-8, and its line endings to LF',
     {},
     [PROJECT], ['<wait>', 'insert research/old-letter.txt bottom P.S.<Enter>', 'convert research/old-letter.txt utf8<Enter>',
                            'y<Enter>', 'convert research/old-letter.txt lf<Enter>', 'y<Enter>'], True),
    # input -e: a line of the outline at the prompt to change, and a line typed below it
    ('shell-edit-line', 'Beeline: a line of the outline edited with input -e, and a line typed below it',
     {},
     [PROJECT], ['<wait>', 'peek outline.md<Enter>', 'input -e outline.md +4<Enter>', ', the storm<Enter>',
                            '   - Maren waits out the storm in the lamp room<Enter>', '.<Enter>',
                            'peek outline.md<Enter>'], True),
    # The buffer: the outline read into it, a line typed in place of line 6 with c, the mark of the prompt, and write
    ('shell-buffer', 'Beeline: the outline changed in the buffer with c, and written once with write',
     {},
     [PROJECT], ['<wait>', 'buffer outline.md<Enter>', 'c +6<Enter>',
                            '4. The Teeth: a light where there should be none<Enter>', '.<Enter>', 'peek %<Enter>',
                            'write<Enter>'], True),
    # &: a task put in with insert, and two more with & and a new text, each after the one before
    ('shell-repeat', 'Beeline: three tasks put in with insert and &',
     {},
     [PROJECT], ['<wait>', 'insert todo.md +6 - [ ] Ask the harbour master<Enter>', '& - [ ] Find the old charts<Enter>',
                            '& - [ ] Write the storm scene<Enter>', 'peek todo.md<Enter>'], True),
    # The lines above the prompt: the separator, the info line (@, pb and & as the commands set them) and the path line,
    # with the short prompt of the mode alone ([I]>), and a frame drawn in the cells without the title
    ('shell-infoline', 'Beeline: the info line above the prompt tells what @, pb and & stand for',
     {'infoline': '@ pb &', 'separator': 'true', 'pathline': 'true', 'prompt': 'mode', 'frametitle': 'false'},
     [PROJECT], ['<wait>', 'peek chapter-01.md +3 2<Enter>', 'peek save opening<Enter>',
                            'insert todo.md +6 - [ ] Ask the harbour master<Enter>', 'cd research<Enter>'], True),
    # Enter after a peek: the window moved on, two lines at a time, to read on in the chapter
    ('shell-peek-enter', 'Beeline: a chapter read on with Enter after a peek',
     {'peeklines': '4'},
     [PROJECT], ['<wait>', 'peek chapter-01.md +3 4<Enter>', '<Enter>', '<Enter>', '<Enter>'], True),
    # The colors of a peek for code: C# (a window without a texture) and HTML
    ('shell-csharp', 'Beeline: a C# file peeked, in the colors of C#',
     {'peeklines': '22'},
     [PROJECT], ['<wait>', 'cd ../Tools<Enter>', 'peek WordCount.cs<Enter>'], True),
    ('shell-html', 'Beeline: an HTML page peeked, in the colors of HTML',
     {'peeklines': '22'},
     [PROJECT], ['<wait>', 'cd ../Website<Enter>', 'peek index.html<Enter>'], True),
    # Insert and print inside a line, in short forms: the cursor put in a line, a word selected and grown by a word, the
    # lines printed with the selection marked by ^, the selection typed over, and the lines printed again with pp. With the
    # info line alone above the arrow prompt, which tells the line, the cursor and the selection
    ('shell-select', 'Beeline: a part of a line selected, printed with the selection marked, and typed over',
     {'infoline': 'true', 'prompt': 'arrow', 'pathline': 'false', 'separator': 'false', 'editmode': 'plain'},
     [PROJECT], ['<wait>', 'file chapter-01.md 6<Enter>', '+6:41<Enter>', '~+1w<Enter>', '~+1w<Enter>', 'p 6-8<Enter>',
                            '~! beacon stood<Enter>', 'pp<Enter>'], True),
    # Editing at the cursor: the cursor put at a word by a search, a text put in there, the cursor to the end of the word,
    # a text put in after it, and undo with the cursor back where it was. With the info line, which tells the cursor
    ('shell-cursor', 'Beeline: the cursor put at a word, a text put in at the cursor, and the change undone',
     {'infoline': 'true', 'prompt': 'arrow', 'pathline': 'false', 'separator': 'false', 'editmode': 'plain'},
     [PROJECT], ['<wait>', 'file chapter-01.md 6<Enter>', '*/lighthouse<Enter>', '*! "old "<Enter>', '*e<Enter>',
                            '*! ", white and tall,"<Enter>', 'undo<Enter>', '*<Enter>'], True),
    # The dot commands further up: .k at the prompt brings the line above back, .k typed after it goes up again,
    # where a typo is fixed; the lines shown with .p
    ('shell-fix-lines', 'Beeline: a typo two lines up fixed with .k, and the lines shown with .p',
     {},
     [PROJECT], ['<wait>', 'input outline.md<Enter>',
                            '6. The Crossing: Maren rows out to the Teeht<Enter>',
                            '7. Low Light: the lamp lit again<Enter>', '.k<Enter>', '.k<Enter>',
                            '<BS><BS>th<Enter>', '8. The Keeper: a letter in the clock<Enter>', '.p<Enter>',
                            '.<Enter>'], True),
]


# ---------------------------------------------------------------------------------------------------------------
# The look of the window: a different one in each picture, so they show what the settings can do. Each picture has another
# pair of color scheme and frame, and two pictures after each other differ in the scheme, the frame and the color of the
# texture. The font is a little smaller than in the presets, so the pictures stay small. To give a scene another look,
# change LOOK_OF (the settings of the scene, in SCENES, come first)

# The color of the cursor in Insert mode that goes with a scheme
CURSORS = {
    'ayu': 'green',
    'tokyonight': 'yellow',
    'classic': 'green',
    'dracula': 'magenta',
    'nord': 'cyan',
    'monokai': 'yellow',
}


def look(scheme, frame, color, font=1, strength=8, fade=80, dither=False, texture=True, monochrome='off'):
    """The settings of a look: the frame is 'system', or the style of a frame drawn in cells; monochrome a tone, or off"""
    return {'font': str(font), 'fontsize': '16', 'frame': 'system' if frame == 'system' else 'canvas',
            'framestyle': 'box' if frame == 'system' else frame, 'colorscheme': scheme, 'cursornormal': 'blue',
            'cursorinsert': CURSORS[scheme], 'texture': 'true' if texture else 'false', 'texturecolor': color,
            'texturestrength': str(strength),
            'texturefade': str(fade), 'texturedither': 'true' if dither else 'false', 'texturerows': 'all',
            'monochrome': monochrome}


# The look Beeline starts with (the built-in preset classic): the colors of classic, black, the frame of the system, no
# texture, and the font at the size it starts with
DEFAULT_LOOK = {'font': '1', 'fontsize': '18', 'frame': 'system', 'framestyle': 'box', 'frametitle': 'true',
                'colorscheme': 'classic', 'cursornormal': 'blue', 'cursorinsert': 'green', 'cursorbar': 'full',
                'texture': 'false', 'monochrome': 'off'}


# In the order the pictures have in the tutorial and the guide
LOOK_OF = {
    'shell-todo': look('ayu', 'box', 'ocean', fade=100),
    'shell': look('tokyonight', 'line', 'sunset', font=2),
    'shell-start': look('classic', 'system', 'gray', dither=True),
    'shell-infoline': look('dracula', 'bar', 'magenta'),
    'shell-dates': look('nord', 'box', 'frost'),
    'shell-peek-enter': look('monokai', 'line', 'ember', font=2, dither=True, fade=100),
    # (three in one color tone, to show monochrome: never the pictures of the colors of code)
    'shell-peeks': look('ayu', 'bar', 'amber', monochrome='green'),
    'shell-repeat': look('tokyonight', 'box', 'blue'),
    'shell-convert': look('classic', 'line', 'green', dither=True),
    'shell-join': look('dracula', 'system', 'purple', font=2),
    'shell-replace': look('nord', 'bar', 'cyan', fade=100),
    'shell-regex': look('monokai', 'box', 'green', dither=True),
    'shell-words': look('ayu', 'system', 'teal', monochrome='orange'),
    'shell-break': look('tokyonight', 'bar', 'purple', font=2),
    'shell-input': look('classic', 'box', 'frost', dither=True),
    'shell-edit-line': look('dracula', 'line', 'pink', fade=100),
    'shell-fix-line': look('nord', 'system', 'darkblue'),
    'shell-fix-lines': look('monokai', 'bar', 'aurora', font=2, dither=True),
    'shell-at': look('ayu', 'line', 'ember'),
    'shell-buffer': look('tokyonight', 'system', 'aurora', monochrome='blue'),
    'shell-window': look('classic', 'bar', 'cyan', dither=True, fade=100),
    'shell-tags': look('dracula', 'box', 'sunset', font=2),
    'shell-calc': look('nord', 'line', 'teal'),
    'shell-again': look('monokai', 'system', 'red', dither=True),
    # (the colors of code: C# without a texture, the window plain)
    'shell-csharp': look('tokyonight', 'box', 'blue', texture=False),
    'shell-html': look('ayu', 'line', 'sunset'),
    # (the cursor and the selection in the look Beeline starts with)
    'shell-select': DEFAULT_LOOK,
    'shell-cursor': look('dracula', 'line', 'teal', font=2),
}


def install(program, work):
    """Beeline copied into a folder of its own (its data directory is the folder data next to it)"""
    if os.path.exists(work):
        shutil.rmtree(work)
    shutil.copytree(program, work)


def add_program(parser):
    """The argument of the folder with the build of Beeline"""
    parser.add_argument('--program', default=os.path.join(ROOT, 'publish', 'win-x64'),
                        help='the folder of a build of Beeline for Windows (Beeline.exe and the files next to it)')


def check_program(program):
    if not os.path.exists(os.path.join(program, 'Beeline.exe')):
        sys.exit('Beeline is not there: ' + program + ' (run publish.ps1 win-x64, or give --program)')


def main():
    parser = argparse.ArgumentParser(description='Screenshots of Beeline as PNG images of the window')
    add_program(parser)
    parser.add_argument('scenes', nargs='*', help='the scenes to make (all when none is given)')
    options = parser.parse_args()
    check_program(options.program)
    without = [scene[0] for scene in SCENES if scene[0] not in LOOK_OF]
    if without:
        sys.exit('Give a look in LOOK_OF to: ' + ', '.join(without))
    os.makedirs(OUT, exist_ok=True)
    work = os.path.join(tempfile.gettempdir(), 'beeline-screenshots')
    for name, title, settings, args, steps, show_cursor in SCENES:
        if options.scenes and name not in options.scenes:
            continue
        # (the demo made again for each scene: a scene that changes a file does not change the next one)
        make_demo()
        settings = {**LOOK_OF[name], **settings}
        here = settings.pop(WORK_IN, work)
        install(options.program, here)
        make_data(here, settings)
        run(here, steps, os.path.join(OUT, name + '.png'))
        print(name)


if __name__ == '__main__':
    main()
