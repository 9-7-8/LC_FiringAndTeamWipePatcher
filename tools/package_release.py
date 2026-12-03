"""python -I tools/package_release.py
Builds the mod in Release, checks the DLL has no test code, then makes the Thunderstore package
release/Firing_And_Team_Wipe_Patcher-<version>.zip. It never posts anything. With --check it stops before making the zip.

The store page is README.md, with badges added, the Building section left out, and the Testing section cut down to a short note that
links to TESTING.md (no test tables on Thunderstore)."""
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
TESTING_NOTE = f"""
## Testing
**Nobody has played it by hand yet, and multiplayer hasn't been tested.** So far there are only our own automated checks, each with
one player on Lethal Company v81: 66 game runs on 2026-11-30 and 2026-12-01. They put each supported mod in charge in turn, picked
every team wipe and firing choice as at the terminal, and counted what was left in the ship and the save. The tables above say how
each mod was checked. Every run is listed in [TESTING.md on GitHub]({REPO}/blob/main/TESTING.md).
"""
# test code that must never be in a release build (Runner is the plugin's own coroutine host, not test code)
TEST_WORDS = ('SelfTest', 'TestLog')
# and in the decompiled code: the game test's command-line flags, messages and the helpers only it uses
TEST_CODE = r'SelfTest|TestLog|--ftwp-|self-test|ForgetLikeACrash|IsChange|\bDifference\(|\bGuestSettings\.Count\b'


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
# no test tables on Thunderstore: a short note instead, with a link to every run on GitHub
start, end = page.index('\n## Testing\n'), page.index('\n## Other mods in the tests\n')
page = page[:start] + TESTING_NOTE + page[end:]
need('<details>' not in page and 'Every test run' not in page and '### Checks' not in page, 'the store page still has a test table')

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
need(subprocess.run(['dotnet', 'build', '-c', 'Release', src, '-v', 'q', '-nologo']).returncode == 0, 'the Release build failed')
for f in glob.glob(os.path.join(src, '*.cs')) + glob.glob(os.path.join(src, '*.csproj')) + [os.path.join(src, 'roster.json')]:
    need(os.path.getmtime(dll) >= os.path.getmtime(f), f'build again: {os.path.basename(f)} is newer than the DLL')

# no test harness in a release build (Thunderstore's rule): the game test is only in Debug builds
ilspy = os.path.join(os.path.expanduser('~'), '.dotnet', 'tools', 'ilspycmd')
listing = subprocess.run([ilspy, '-l', 'c', dll], capture_output=True, text=True, check=True).stdout
classes = [line.split(None, 1)[1] for line in listing.splitlines() if line.startswith('Class ')]
need('FiringTeamWipePatcher.Plugin' in classes, 'ilspycmd listed no classes: ' + listing)
test_code = [c for c in classes if any(w in c for w in TEST_WORDS)]
need(not test_code, 'the release DLL has test code: ' + ', '.join(test_code))
code = subprocess.run([ilspy, dll], capture_output=True, text=True, encoding='utf8')
need(code.returncode == 0 and 'class Plugin' in code.stdout, 'ilspycmd could not decompile the DLL: ' + code.stderr[-300:])
found = sorted({m.group(0) for m in re.finditer(TEST_CODE, code.stdout)})
need(not found, 'the release DLL has test code in it: ' + ', '.join(found))
print(f'no test code in the release DLL ({len(classes)} classes)')
if '--check' in sys.argv:
    print(page[page.index('\n## Testing\n'):page.index('\n## Other mods in the tests\n')])
    sys.exit(0)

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
