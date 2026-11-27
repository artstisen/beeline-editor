"""Draws the social preview of the repository on GitHub (Settings, Social preview): 1280 by 640 pixels, in the colors
of the icon, with the splash screen of Beeline (the bee and the name, as ShellSession.ShowLogo draws them),
"LINE EDITOR", what Beeline is, and the link. It is uploaded by hand: GitHub does not read it from the repository.

    python tools/social.py [file]

writes docs/social-preview.png, or the file given.
Needs Pillow (pip install pillow), and a monospace font: Fira Mono if it is installed, else Cascadia Mono or Consolas.
"""
import os
import re
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'docs', 'social-preview.png')
W, H = 1280, 640

# The colors of the icon
BG = (16, 20, 24)
FRAME = (58, 67, 76)
CYAN = (97, 214, 214)
YELLOW = (249, 241, 165)
TEXT = (204, 204, 204)
DIM = (140, 140, 140)

DESCRIPTION = ["Edit and manage files with commands and scripts –",
               "Beeline is a modern line editor in a window."]
PLATFORMS = "Windows  Linux  macOS  \u2013  free and open source"
LINK = "beeline-editor.com"
TITLE = "LINE EDITOR"


def font(size):
    """Fira Mono (the font of the social preview of Blyant Validator), else a monospace font of Windows"""
    names = ['FiraMonoNerdFontMono-Regular.otf', 'FiraMono-Regular.ttf', 'FiraMono-Regular.otf',
             'CascadiaMono.ttf', 'consola.ttf']
    folders = [os.path.join(os.environ.get('LOCALAPPDATA', ''), 'Microsoft', 'Windows', 'Fonts'),
               os.path.join(os.environ.get('WINDIR', r'C:\Windows'), 'Fonts'),
               '/usr/share/fonts/truetype/fira', '/Library/Fonts']
    for name in names:
        for folder in folders:
            path = os.path.join(folder, name)
            if os.path.exists(path):
                return ImageFont.truetype(path, size)
    sys.exit('social.py: no monospace font found (Fira Mono, Cascadia Mono or Consolas)')


def splash():
    """The rows of the splash screen, read from ShellSession.ShowLogo (verbatim strings: "" is one quote)"""
    source = open(os.path.join(ROOT, 'Beeline', 'Shell', 'ShellSession.cs'), encoding='utf-8-sig').read()
    start = source.index('private void ShowLogo()')
    part = source[start:source.index('];', start)]
    rows = [m.group(1).replace('""', '"').rstrip() for m in re.finditer(r'@"((?:[^"]|"")*)"', part)]
    if len(rows) != 4:
        sys.exit('social.py: the rows of the splash screen were not found in ShellSession.cs')
    return rows


def centered(draw, y, text, f, color, spacing=0):
    """A line of text with its middle in the middle of the picture (spacing: extra pixels between the letters)"""
    widths = [draw.textlength(c, font=f) for c in text]
    width = sum(widths) + spacing * (len(text) - 1)
    x = (W - width) / 2
    for c, w in zip(text, widths):
        draw.text((x, y), c, font=f, fill=color)
        x += w + spacing
    return width


def dashed_frame(draw, box, dash=10, gap=6):
    x0, y0, x1, y1 = box
    for x in range(x0 + 8, x1 - 8, dash + gap):
        draw.line([(x, y0), (min(x + dash, x1 - 8), y0)], fill=FRAME, width=2)
        draw.line([(x, y1), (min(x + dash, x1 - 8), y1)], fill=FRAME, width=2)
    for y in range(y0 + 8, y1 - 8, dash + gap):
        draw.line([(x0, y), (x0, min(y + dash, y1 - 8))], fill=FRAME, width=2)
        draw.line([(x1, y), (x1, min(y + dash, y1 - 8))], fill=FRAME, width=2)
    for x, y in ((x0, y0), (x1, y0), (x0, y1), (x1, y1)):
        draw.point((x, y), fill=FRAME)


img = Image.new('RGB', (W, H), BG)
d = ImageDraw.Draw(img)
dashed_frame(d, (48, 43, 1232, 597))

# The splash screen: the bee and the name, in teal, the rows lined up as Beeline shows them
logo = font(27)
rows = splash()
width = max(d.textlength(r, font=logo) for r in rows)
x = (W - width) / 2
for i, row in enumerate(rows):
    d.text((x, 92 + i * 30), row, font=logo, fill=CYAN)

# The title under the name, the letters spaced out (the bee is in the splash screen above it)
centered(d, 234, TITLE, font(40), YELLOW, spacing=18)

# What Beeline is, the systems and the license, and the link
text = font(32)
for i, line in enumerate(DESCRIPTION):
    centered(d, 352 + i * 44, line, text, TEXT)
centered(d, 466, PLATFORMS, font(22), DIM)
centered(d, 508, LINK, font(31), YELLOW)

img.save(OUT)
print('Written:', os.path.normpath(OUT))
