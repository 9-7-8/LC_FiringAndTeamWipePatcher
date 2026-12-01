"""python -I tools/package_release.py
Builds the Thunderstore package release/Firing_And_Team_Wipe_Patcher-<version>.zip. It never posts anything. Build the mod first:
dotnet build -c Release src/FiringTeamWipePatcher

The store page is README.md, with badges and a YouTube note added, so the two always match."""
import glob
import json
import os
import re
import struct
import subprocess
import sys
import zipfile

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NAME, REPO = 'Firing_And_Team_Wipe_Patcher', 'https://github.com/9-7-8/LC_FiringAndTeamWipePatcher'
WARNING = "**This hasn't been tested with more than one player.**"


def at(*parts):
    return os.path.join(R, *parts)


def read(*parts):
    with open(at(*parts), encoding='utf8') as f:
        return f.read()


def need(ok, why):
    if not ok:
        sys.exit('NOT PACKAGED: ' + why)


src = at('src', 'FiringTeamWipePatcher')
version = re.search(r'<Version>([0-9.]+)</Version>', read('src', 'FiringTeamWipePatcher', 'FiringTeamWipePatcher.csproj')).group(1)
need(f'Version = "{version}"' in read('src', 'FiringTeamWipePatcher', 'Plugin.cs'), 'Plugin.cs has another version')
need(re.search(rf'^## {re.escape(version)}$', read('release', 'CHANGELOG.md'), re.M), 'no changelog entry for ' + version)
need('c.Bind("General", "Enabled", true,' in read('src', 'FiringTeamWipePatcher', 'Plugin.cs'), "it's off by default")
r = subprocess.run([sys.executable, '-I', at('tools', 'check_readme.py')], capture_output=True, text=True, encoding='utf8')
need(r.returncode == 0, 'check_readme.py failed:\n' + r.stdout)

# ---- the store page
readme = read('README.md')
need(readme.startswith('# Firing & Team Wipe Patcher\n\n'), 'the README starts differently')
need(WARNING in readme[:2500], 'the multiplayer warning has to be near the top of the README')
need("isn't released yet" not in readme, "the README still says it isn't released")
style = 'style=flat-square&labelColor=1d1f24'
badges = '\n'.join((
    f'![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-3f9b57?{style})',
    f'![players: only tested with one](https://img.shields.io/badge/players-only%20tested%20with%20one-c9822b?{style})',
    f'[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-3f9b57?{style})](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)',
    f'[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-3f9b57?{style})]({REPO}/blob/HEAD/LICENSE)'))
page = readme.replace('# Firing & Team Wipe Patcher\n\n', f'# Firing & Team Wipe Patcher\n\n{badges}\n\n', 1)
# players don't need to build it
start, end = page.index('\n## Building\n'), page.index('\n## Licence\n')
page = page[:start] + page[end:]

manifest = {
    'name': NAME,
    'version_number': version,
    'website_url': REPO,
    'description': "For modpacks: gets firing and team wipe mods working together, and lets you choose what's kept or lost at the terminal. Does nothing on its own. Only tested with one player.",
    'dependencies': ['BepInEx-BepInExPack-5.4.2305', 'WhiteSpike-Interactive_Terminal_API-1.3.3'],
}
need(len(manifest['description']) <= 250, f"the description has {len(manifest['description'])} characters")
with open(at('release', 'icon.png'), 'rb') as f:
    need(struct.unpack('>II', f.read(24)[16:24]) == (256, 256), 'the icon must be 256x256')

dll = os.path.join(src, 'bin', 'Release', 'netstandard2.1', 'FiringTeamWipePatcher.dll')
for f in glob.glob(os.path.join(src, '*.cs')) + glob.glob(os.path.join(src, '*.csproj')) + [os.path.join(src, 'roster.json')]:
    need(os.path.getmtime(dll) >= os.path.getmtime(f), f'build again: {os.path.basename(f)} is newer than the DLL')

out = at('release', f'{NAME}-{version}.zip')
inside = 'BepInEx/plugins/FiringTeamWipePatcher/FiringTeamWipePatcher.dll'
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('manifest.json', json.dumps(manifest, indent=2))
    z.writestr('README.md', page)
    z.write(at('release', 'icon.png'), 'icon.png')
    z.write(at('release', 'CHANGELOG.md'), 'CHANGELOG.md')
    z.write(at('LICENSE'), 'LICENSE')
    z.write(dll, inside)
problems = []
with zipfile.ZipFile(out) as z:
    if set(z.namelist()) != {'manifest.json', 'README.md', 'icon.png', 'CHANGELOG.md', 'LICENSE', inside}:
        problems.append(f'the wrong files are in it: {z.namelist()}')  # nothing from the game or other mods
    for i in z.infolist():
        data = z.read(i).lower()
        for word in ('is' + 'abe', 'ix' + 'ora', 'herr' + 'ick'):
            if word.encode() in data or word.encode('utf-16-le') in data:
                problems.append(f'{i.filename} has a private name in it')
        print('  ', i.filename, i.file_size)
if problems:
    os.remove(out)
    need(False, '; '.join(problems))
print(f"PACKAGE {out} ({os.path.getsize(out) // 1024} KB). The description has {len(manifest['description'])} characters, and there are no private names")
