"""Write the notices of the software that comes with Beeline (THIRD-PARTY-NOTICES.txt), for a build that is released.

    python tools/notices.py FILE

publish.ps1 runs it, and puts the file next to the program, with the license of Beeline (LICENSE.txt). The licenses are
taken from what the build is made of: AsciiCanvas (external/AsciiCanvas), the NuGet packages of Beeline/obj/project.assets.json
and the .NET runtime of the builds for a system, in the NuGet folder of this computer. Nothing is downloaded. The notices
of Avalonia are not in its packages: they are kept in tools/notices, for the version of Avalonia that is used. The script
stops when a package, a license or the notices of the version of Avalonia are missing, so a new one is not forgotten.
"""
import glob
import json
import os
import re
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
PACKAGES = os.environ.get('NUGET_PACKAGES') or os.path.join(os.path.expanduser('~'), '.nuget', 'packages')
CANVAS = os.path.join(ROOT, 'external', 'AsciiCanvas')
RULE = '=' * 100

# The packages that are tools of the build, or for systems Beeline has no build for: no part of a release
NOT_RELEASED = ('avalonia.buildservices', 'microsoft.net.illink.tasks',
                'skiasharp.nativeassets.webassembly', 'harfbuzzsharp.nativeassets.webassembly')


def read(path):
    if not os.path.exists(path):
        sys.exit('notices.py: not found: ' + path)
    return open(path, encoding='utf-8-sig').read().replace('\r\n', '\n').strip()


def mit(copyright_line):
    """The MIT License, in the words of the license of Beeline, with the copyright of another program"""
    text = read(os.path.join(ROOT, 'LICENSE'))
    return re.sub(r'(?m)^Copyright .*$', lambda _: copyright_line, text, count=1)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    assets = json.load(open(os.path.join(ROOT, 'Beeline', 'obj', 'project.assets.json'), encoding='utf-8'))
    packages = {key.split('/')[0].lower(): (key.split('/')[0], key.split('/')[1])
                for key, library in assets['libraries'].items() if library['type'] == 'package'}
    left = {name for name in packages if name not in NOT_RELEASED}

    def folder(name):
        if name not in packages:
            sys.exit('notices.py: the package is not used any more: ' + name)
        left.discard(name)
        return os.path.join(PACKAGES, name, packages[name][1].lower())

    def copyright_of(name):
        text = read(os.path.join(folder(name), name + '.nuspec'))
        found = re.search(r'<copyright>([^<]+)</copyright>', text)
        if not found or '<license type="expression">MIT</license>' not in text:
            sys.exit('notices.py: the license of %s is not the one expected' % name)
        return found.group(1)

    parts = []

    def part(title, *texts):
        parts.append(RULE + '\n' + title + '\n' + RULE + '\n\n' + '\n\n'.join(texts))

    part('AsciiCanvas (https://github.com/artstisen/AsciiCanvas)', read(os.path.join(CANVAS, 'LICENSE')))
    fonts = os.path.join(CANVAS, 'src', 'AsciiCanvas.Avalonia', 'Assets', 'Fonts')
    part('Cascadia Mono (https://github.com/microsoft/cascadia-code)', read(os.path.join(fonts, 'OFL-CascadiaMono.txt')))
    part('JetBrains Mono (https://github.com/JetBrains/JetBrainsMono)', read(os.path.join(fonts, 'OFL-JetBrainsMono.txt')))

    avalonia = packages['avalonia'][1]
    for name in [n for n in list(left) if n == 'avalonia' or
                 (n.startswith('avalonia.') and n != 'avalonia.angle.windows.natives')]:
        copyright_of(name)
    part('Avalonia %s (https://github.com/AvaloniaUI/Avalonia)' % avalonia, mit(copyright_of('avalonia')),
         'Avalonia has parts of other programs, with these notices:',
         read(os.path.join(ROOT, 'tools', 'notices', 'Avalonia-%s-NOTICE.md' % avalonia)))
    part('ANGLE (https://chromium.googlesource.com/angle/angle), on Windows',
         read(os.path.join(folder('avalonia.angle.windows.natives'), 'LICENSE')))
    part('MicroCom %s (https://github.com/kekekeks/MicroCom)' % packages['microcom.runtime'][1],
         mit(copyright_of('microcom.runtime')))
    part('Tmds.DBus.Protocol %s (https://github.com/tmds/Tmds.DBus)' % packages['tmds.dbus.protocol'][1],
         mit('Copyright (c) ' + copyright_of('tmds.dbus.protocol')))

    # SkiaSharp and HarfBuzzSharp: one license, and one text with the notices of Skia, HarfBuzz and their parts
    skia, notices = set(), set()
    for name in sorted(n for n in left if n.startswith(('skiasharp', 'harfbuzzsharp'))):
        place = folder(name)
        skia.add(read(os.path.join(place, 'LICENSE.txt')))
        if 'nativeassets' in name:
            notices.add(read(os.path.join(place, 'THIRD-PARTY-NOTICES.txt')))
    part('SkiaSharp %s and HarfBuzzSharp %s (https://github.com/mono/SkiaSharp)' %
         (packages['skiasharp'][1], packages['harfbuzzsharp'][1]), *sorted(skia))
    part('Skia, HarfBuzz and the libraries in them', *sorted(notices))

    # The .NET runtime in the builds for a system: the newest of .NET 10 (the one the builds are made with)
    runtimes = glob.glob(os.path.join(PACKAGES, 'microsoft.netcore.app.runtime.win-x64', '10.*')) + \
        glob.glob(os.path.join(PACKAGES, 'microsoft.netcore.app.runtime.linux-x64', '10.*'))
    newest = max((tuple(map(int, os.path.basename(p).split('.'))) for p in runtimes
                  if re.fullmatch(r'[\d.]+', os.path.basename(p))), default=None)
    if newest is None:
        sys.exit('notices.py: the .NET runtime was not found in ' + PACKAGES)
    version = '.'.join(map(str, newest))
    texts = []
    for rid in ('win-x64', 'linux-x64'):
        place = os.path.join(PACKAGES, 'microsoft.netcore.app.runtime.' + rid, version)
        for file in ('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT'):
            text = read(os.path.join(place, file))
            if text not in texts:
                texts.append(text)
    part('.NET runtime %s (https://github.com/dotnet/runtime), in the builds for a system' % version, *texts)

    # The color schemes (Beeline/ColorSchemes.cs): the colors follow these works, with changes
    part('The color schemes (Beeline has the colors of these works, with changes)',
         'Monokai: the color scheme was created by Wimer Hazenberg.',
         *['%s (%s)\n\n%s' % (name, home, mit(line)) for name, home, line in (
             ('Dracula', 'https://draculatheme.com', 'Copyright (c) 2023 Dracula Theme'),
             ('Tokyo Night', 'https://github.com/enkia/tokyo-night-vscode-theme', 'Copyright (c) 2018-present Enkia'),
             ('Nord', 'https://www.nordtheme.com', 'Copyright (c) 2016-present Sven Greb (https://www.svengreb.de)'),
             ('ayu', 'https://github.com/dempfi/ayu', 'Copyright (c) 2016 Ike Kurghinyan (Ike Ku)'))])

    if left:
        sys.exit('notices.py: no license is told for: ' + ', '.join(sorted(left)))
    head = ('Beeline is made with the software below, which comes with it, and has color schemes that follow the works named\n'
            'last. Beeline itself is under the MIT License, in LICENSE.txt. Each part is under the license that follows the\n'
            'name.')
    with open(sys.argv[1], 'w', encoding='utf-8', newline='\n') as file:
        file.write(head + '\n\n' + '\n\n\n'.join(parts) + '\n')
    print('Written: ' + sys.argv[1] + ' (%d parts)' % len(parts))


if __name__ == '__main__':
    main()
