"""Draws the icon of Beeline.exe: a bee seen from above, in pixels, in the colors of the Default scheme (teal wings, a
yellow body with slate stripes) on a dark terminal square. The bee is drawn on a grid of 32 pixels (and a simpler one
of 16 for the smallest sizes), without smoothing, and made bigger without smoothing, so the pixels stay sharp.

    python tools/icon.py [directory]

writes Beeline/Beeline.ico (16 to 256 pixels), and Beeline/Beeline.svg (the icon of 32 pixels as SVG, for a web site
or print). With a directory given, it writes them there, with the sizes as PNG and a preview of them all.
Needs Pillow (pip install pillow): only to draw the icon, not to build Beeline.
"""
import math
import os
import sys
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = sys.argv[1] if len(sys.argv) > 1 else None
if OUT:
    os.makedirs(OUT, exist_ok=True)

# Windows Terminal's "Campbell" colors, which the Default scheme is seen in on Windows
BG = (16, 20, 24, 255)
BG_EDGE = (52, 62, 70, 255)
CYAN = (97, 214, 214, 255)
CYAN_LIGHT = (160, 236, 236, 255)
CYAN_DARK = (40, 150, 160, 255)
YELLOW = (249, 241, 165, 255)
YELLOW_DARK = (214, 196, 96, 255)  # The sides of the body and the stinger: the same yellow, darker
HEAD = (62, 76, 86, 255)  # The head, the thorax and the stripes: a slate a little lighter than the edge
HEAD_LIGHT = (98, 116, 128, 255)  # The eyes and the light on the thorax
GRAY = (204, 204, 204, 255)  # The antennae
CLEAR = (0, 0, 0, 0)


def square(n):
    """The dark terminal square of n pixels, the corners cut in steps, with a lighter edge of one pixel (from 32)"""
    img = Image.new('RGBA', (n, n), CLEAR)
    cut = max(1, n // 10)
    for y in range(n):
        for x in range(n):
            if max(0, cut - x, x - (n - 1 - cut)) + max(0, cut - y, y - (n - 1 - cut)) <= cut:
                img.putpixel((x, y), BG)
    if n >= 32:
        inside = img.copy()
        for y in range(n):
            for x in range(n):
                if inside.getpixel((x, y))[3] and any(
                        not (0 <= x + a < n and 0 <= y + b < n) or inside.getpixel((x + a, y + b))[3] == 0
                        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                    img.putpixel((x, y), BG_EDGE)
    return img


def inside(x, y, cx, cy, rx, ry, angle):
    """True for a pixel (its middle) inside an ellipse turned by an angle (degrees)"""
    a = math.radians(angle)
    px, py = x + 0.5 - cx, y + 0.5 - cy
    u = px * math.cos(a) + py * math.sin(a)
    v = -px * math.sin(a) + py * math.cos(a)
    return (u / rx) ** 2 + (v / ry) ** 2 <= 1


def wing(img, cx, cy, rx, ry, angle):
    """A wing on the left half: light teal, darker on the lower side, with a dark teal edge"""
    n = img.width
    a = math.radians(angle)
    for y in range(n):
        for x in range(n // 2):
            if not inside(x, y, cx, cy, rx, ry, angle):
                continue
            if any(not inside(x + i, y + j, cx, cy, rx, ry, angle) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                img.putpixel((x, y), CYAN_DARK)
            else:
                v = -(x + 0.5 - cx) * math.sin(a) + (y + 0.5 - cy) * math.cos(a)
                img.putpixel((x, y), CYAN if v > ry * 0.25 else CYAN_LIGHT)


def bee32():
    """The bee on 32 pixels: the left half drawn, and mirrored to the right"""
    n = 32
    half = Image.new('RGBA', (n, n), CLEAR)
    # The wings, from the body out: the front pair big and rising to the tip, the back pair smaller and falling
    wing(half, 8.2, 9.8, 6.0, 3.1, 30)
    wing(half, 9.4, 17.4, 4.4, 2.3, -22)
    # The abdomen: a yellow oval down to the stinger, darker at the sides, with two slate stripes across it
    for y in range(n):
        for x in range(n // 2):
            if inside(x, y, 16, 22.2, 4.7, 6.8, 0):
                if y in (19, 20, 24, 25):
                    half.putpixel((x, y), HEAD)
                elif not inside(x - 1, y, 16, 22.2, 4.7, 6.8, 0):
                    half.putpixel((x, y), YELLOW_DARK)
                else:
                    half.putpixel((x, y), YELLOW)
    half.putpixel((15, 29), YELLOW_DARK)
    # The thorax, where the wings sit: a slate circle with light on the top
    for y in range(n):
        for x in range(n // 2):
            if inside(x, y, 16, 12.8, 4.0, 3.4, 0):
                half.putpixel((x, y), HEAD)
    half.putpixel((14, 10), HEAD_LIGHT)
    half.putpixel((15, 10), HEAD_LIGHT)
    # The head: a smaller slate circle in front, with an eye at each side
    for y in range(n):
        for x in range(n // 2):
            if inside(x, y, 16, 6.4, 3.0, 2.5, 0):
                half.putpixel((x, y), HEAD)
    half.putpixel((14, 6), HEAD_LIGHT)
    half.putpixel((14, 7), HEAD_LIGHT)
    # An antenna, bent out, with a yellow tip
    half.putpixel((14, 3), GRAY)
    half.putpixel((13, 2), GRAY)
    half.putpixel((12, 1), YELLOW)
    bee = half.copy()
    flipped = half.transpose(Image.FLIP_LEFT_RIGHT)
    for y in range(n):
        for x in range(n // 2, n):
            bee.putpixel((x, y), flipped.getpixel((x, y)))
    img = square(n)
    img.alpha_composite(bee)
    return img


def bee16():
    """The bee on 16 pixels: the same bee, simpler"""
    rows = [
        "......g..g......",
        ".dd....hh....dd.",
        "dCCd..hhhh..dCCd",
        "dCCCd.hhhh.dCCCd",
        ".dCcCdhhhhdCcCd.",
        "..dccdhhhhdccd..",
        "...dd.yyyy.dd...",
        "..dCcdhhhhdcCd..",
        ".dCcd.yyyy.dcCd.",
        ".ddd..hhhh..ddd.",
        "......yyyy......",
        ".......yy.......",
    ]
    colors = {'d': CYAN_DARK, 'C': CYAN_LIGHT, 'c': CYAN, 'y': YELLOW, 'h': HEAD, 'g': GRAY}
    img = square(16)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in colors:
                img.putpixel((x, y + 2), colors[ch])
    return img


def svg(img):
    """The icon as SVG: a rectangle for each run of pixels of one color in a row, on a grid of 32"""
    n = img.width
    out = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="512" height="512" '
           'shape-rendering="crispEdges">' % (n, n), '<title>Beeline</title>']
    for y in range(n):
        x = 0
        while x < n:
            color = img.getpixel((x, y))
            run = 1
            while x + run < n and img.getpixel((x + run, y)) == color:
                run += 1
            if color[3]:
                out.append('<rect x="%d" y="%d" width="%d" height="1" fill="#%02x%02x%02x"/>' % (
                    x, y, run, *color[:3]))
            x += run
    out += ['</svg>', '']
    return '\n'.join(out)


big = bee32()
small = bee16()
# 256, 128, 64 and 32 are whole multiples of the bee of 32, and 48 and 16 of the bee of 16: every pixel the same
# size. 24 has no grid that fits: it is the bee of 32 made smaller, as evenly as it can be
sizes = [256, 128, 64, 48, 32, 24, 16]
frames = []
for size in sizes:
    if size == 24:
        frames.append(big.resize((size, size), Image.BOX))
    else:
        frames.append((small if size in (16, 48) else big).resize((size, size), Image.NEAREST))
ico = os.path.join(OUT, 'Beeline.ico') if OUT else os.path.join(ROOT, 'Beeline', 'Beeline.ico')
frames[0].save(ico, sizes=[(s, s) for s in sizes], append_images=frames[1:])
print('Written:', os.path.normpath(ico))
vector = os.path.join(os.path.dirname(ico), 'Beeline.svg')
with open(vector, 'w', encoding='utf-8', newline='\n') as file:
    file.write(svg(big))
print('Written:', os.path.normpath(vector))
if not OUT:
    sys.exit(0)
big.resize((1024, 1024), Image.NEAREST).save(os.path.join(OUT, 'beeline-1024.png'))
for f in frames:
    f.save(os.path.join(OUT, 'beeline-%d.png' % f.size[0]))

# A preview of all the sizes side by side, on a light and a dark background, at their real size and enlarged
sheet = Image.new('RGBA', (1400, 760), (255, 255, 255, 255))
d = ImageDraw.Draw(sheet)
d.rectangle([0, 380, 1400, 760], fill=(32, 32, 32, 255))
for y in (40, 420):
    x = 20
    for f in frames:
        sheet.alpha_composite(f, (x, y))
        x += f.size[0] + 16
    # The small ones enlarged 4 times, as pixels
    x = 900
    for f in frames[-3:]:
        e = f.resize((f.size[0] * 4, f.size[1] * 4), Image.NEAREST)
        sheet.alpha_composite(e, (x, y + 160))
        x += e.size[0] + 16
sheet.save(os.path.join(OUT, 'preview.png'))
