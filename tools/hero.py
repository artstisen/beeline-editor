"""The hero image of the README (docs/screenshots/hero.png): Beeline started, a peek with a search, and words.

    python tools/hero.py [--program PATH] [--out FILE]

What the image shows is at the top of this script: the settings, the text of the file, and the commands typed. Change it
there and run the script again, also after a release (the splash shows the version). Beeline is copied from its build
(publish/win-x64, unless --program gives another folder) into a temporary folder with a data directory and a project
made for the image, which is removed afterwards, so nothing of the user's is shown or changed. The commands are pasted,
so the clipboard is used. Leave the computer alone meanwhile: the window must stay in front. Look at the image before
it is committed: the script does not see if the logo has scrolled out.

Needs Windows, and the Python package Pillow (pip install pillow). The story is made up for the image.
"""
import argparse
import os
import shutil
import sys
import tempfile
import time

from PIL import ImageChops

import screenshots

# ---------------------------------------------------------------------------------------------------------------
# What the image shows

SETTINGS = {
    # The look of the window
    'frame': 'canvas', 'framestyle': 'box', 'cursorinsert': 'magenta',
    'texture': 'true', 'texturecolor': 'ocean', 'texturestrength': '8', 'texturefade': '80', 'texturedither': 'true',
    'texturerows': 'all',
    # The lines above the prompt, and the prompt
    'separator': 'true', 'infoline': '@ pb &', 'pathline': 'false', 'shortprompt': 'true',
    # What the commands show
    'splash': 'true', 'peekbar': 'true', 'peeklines': '15',
    # The size: the rows must hold the whole logo and all that the commands write
    'columns': '92', 'rows': '33', 'fontsize': '18',
}

# The folder of the prompt, and the file in it
PROJECT = 'The Unlit Stacks'
FILE = 'chapter-01.md'

# The text: the line searched for has a few words (they are numbered below), and is the first with the text
TEXT = """# Chapter 1: The Wrong Letter

It rained on the last evening before the inventory, and the reading room had
emptied early. Ellen Vask wanted a mystery for the bus home, nothing more.

She typed the title at the old terminal by the stairs, with one letter wrong.

## A shelf that is not there

The screen took its time. Then it answered, in green:

- *Title:* **On the Reckoning of Drowned Stars**
- *Shelf:* 000.7, the unlit stacks, below the map room
- *Loan:* borrower **1147**, returned every night at 03:12

Ellen had worked here for nineteen years. There was **nothing** below the map
room, and the library gave each borrower a number of six digits, never four.

See the [floor plan](plans/1911.md): a stair, drawn once and *crossed out*.

## Twelve past three

She turned off the lamps and sat down behind the atlases to wait. The clock in
the hall struck three. Somewhere under the floor, a key was turned.

Light came up between the boards, thin as a page, and the borrower of shelf
zero began to read aloud, in a language that Ellen knew only from stones.
"""

COMMANDS = ['peek %s /borrower' % FILE, 'words @ /borrow*']

# ---------------------------------------------------------------------------------------------------------------


def take(hwnd, path):
    """The window with the cursor shown: it blinks, so a few pictures are taken, and one with the cursor is kept"""
    screenshots.to_front(hwnd)
    time.sleep(0.5)
    shots = []
    for _ in range(10):
        shots.append(screenshots.grab(hwnd))
        time.sleep(0.2)
    screenshots.to_front(hwnd)
    best = max(shots, key=cursor_pixels)
    if cursor_pixels(best) == min(map(cursor_pixels, shots)):
        print('hero.py: the cursor was not seen to blink: look if it is in the image')
    # (the pictures differ in the cursor only: anything else was something in front of the window)
    for shot in shots:
        box = ImageChops.difference(best.convert('RGB'), shot.convert('RGB')).getbbox()
        if box and (box[2] - box[0] > 60 or box[3] - box[1] > 60):
            sys.exit('hero.py: something changed in the window while the picture was taken: run it again')
    best.save(path, optimize=True)


def cursor_pixels(image):
    """The magenta pixels in the last rows, where the line is typed"""
    part = image.convert('RGB').crop((0, image.height * 9 // 10, image.width, image.height))
    red, green, blue = part.split()
    high = red.point(lambda value: 255 if value > 120 else 0), blue.point(lambda value: 255 if value > 120 else 0)
    mask = ImageChops.multiply(ImageChops.multiply(*high), green.point(lambda value: 255 if value < 110 else 0))
    return mask.histogram()[255]


def main():
    parser = argparse.ArgumentParser(description='The hero image of the README')
    parser.add_argument('--program', default=os.path.join(screenshots.ROOT, 'publish', 'win-x64'),
                        help='the folder of a build of Beeline for Windows (Beeline.exe and the files next to it)')
    parser.add_argument('--out', default=os.path.join(screenshots.OUT, 'hero.png'), help='the image to write')
    options = parser.parse_args()
    if not os.path.exists(os.path.join(options.program, 'Beeline.exe')):
        sys.exit('Beeline is not there: ' + options.program + ' (run publish.ps1 win-x64, or give --program)')
    work = tempfile.mkdtemp(prefix='beeline-hero-')
    try:
        program, project = os.path.join(work, 'program'), os.path.join(work, PROJECT)
        screenshots.install(options.program, program)
        screenshots.make_data(program, SETTINGS)
        os.makedirs(project)
        with open(os.path.join(project, FILE), 'w', encoding='utf-8', newline='\n') as file:
            file.write(TEXT)
        steps = ['<wait>'] + [command + '<Enter>' for command in COMMANDS]
        screenshots.run(program, steps, options.out, project, take)
    finally:
        shutil.rmtree(work, ignore_errors=True)
        if os.path.exists(work):
            print('hero.py: the copy could not be removed: ' + work)
    print('Written: ' + options.out)


if __name__ == '__main__':
    main()
