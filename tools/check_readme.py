"""Checks that the README links to every mod we support, and matches the roster. Run it before each commit.

    python -I tools/check_readme.py [Thunderstore list .json]

1. Every mod in roster.json, and every mod this one needs, is linked.
2. In the first two tables, every mod with a tested choice is listed as "Tested", and no others are.
3. Every fix is in the fixes section, with both versions. Every mod that can be split up and every mod whose settings are sent
   to guests is in its section, and every mod whose choices are all blocked is in the section for mods that can't be used.
With Thunderstore's list, it also checks that every mod link is real, and that deprecated mods are marked."""
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding='utf8')
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LINK = 'https://thunderstore.io/c/lethal-company/p/'
# mods that aren't in the roster -> their pages
NEEDED = {'WhiteSpike.InteractiveTerminalAPI': 'WhiteSpike/Interactive_Terminal_API'}
CHOICES, FIXES, SPLIT, GUESTS, BROKEN = '## Choices', '## Fixes', '## Separate choices', '## Settings for guests', "## Mods that can't be used"
problems = []


def read(*parts):
    with open(os.path.join(ROOT, *parts), encoding='utf8') as f:
        return f.read()


def section(title):
    """That heading's text, up to the next heading of the same size."""
    at = readme.find('\n' + title)
    if at < 0:
        problems.append(f'there\'s no "{title}" heading')
        return ''
    end = readme.find('\n## ', at + 4)
    return readme[at:end if end > 0 else None]


def has(text, mod):
    return f"{LINK}{mods[mod]['page']}/" in text


readme = read('README.md')
roster = json.loads(read('src', 'FiringTeamWipePatcher', 'roster.json'))
mods, lines = roster['mods'], roster['lines']
linked = set(re.findall(re.escape(LINK) + r'([^/)\s]+/[^/)\s]+)/', readme))
entries = [(line, e) for line in lines for e in (line['by'] if line['kind'] == 'extras' else [e for c in line['choices'] for e in c['by']])]

# 1
for name, m in mods.items():
    if m['page'] not in linked:
        problems.append(f"{name}: the README doesn't link to {m['page']}")
needed = set(re.findall(r'BepInDependency\("([^"]+)"', read('src', 'FiringTeamWipePatcher', 'Plugin.cs')))
if needed != set(NEEDED):
    problems.append(f'the mods it needs have changed: {sorted(needed ^ set(NEEDED))}')
for page in NEEDED.values():
    if page not in linked:
        problems.append(f"the README doesn't link to {page}")

# 2
tested = {e['mod'] for line, e in entries if line['kind'] == 'choice' and e['status'] == 'tested'}
rows = [row for row in section(CHOICES).splitlines() if row.startswith('| [')]
marked = {name for name in mods for row in rows if has(row, name) and row.rstrip().endswith('Tested |')}
for name in sorted(tested - marked):
    problems.append(f'{name}: its choices are tested, but it isn\'t listed as "Tested" under {CHOICES}')
for name in sorted(marked - tested):
    problems.append(f'{name}: the README says "Tested" under {CHOICES}, but none of its choices are')

# 3
fixes = section(FIXES)
for line, e in entries:
    name = e['mod']
    if 'fix' in e:
        fix = e['fix']
        for row in [[r for r in fixes.splitlines() if has(r, name) and fix['version'] in r
                     and ('with' not in fix or (has(r, fix['with']) and fix['other'] in r))]]:
            if not row:
                problems.append(f"{name}: its fix ({', '.join(str(v) for v in fix.values())}) isn't under {FIXES}, with both versions")
    if 'split' in e and not has(section(SPLIT), name):
        problems.append(f"{name}: it can be split up, but it isn't under {SPLIT}")
    if any(s.get('guests') == 'send' for s in e.get('settings', [])) and not has(section(GUESTS), name):
        problems.append(f"{name}: its settings are sent to guests, but it isn't under {GUESTS}")
for name in mods:
    if all(e['status'] == 'blocked' for _, e in entries if e['mod'] == name) and not has(section(BROKEN), name):
        problems.append(f"{name}: it's always blocked, but it isn't under {BROKEN}")

if len(sys.argv) > 1:
    with open(sys.argv[1], encoding='utf8') as f:
        real = {p['package_url'].split('/p/')[1].strip('/'): p for p in json.load(f)}
    for page in sorted(linked):
        if page not in real:
            problems.append(f"{page} isn't on Thunderstore")
        elif real[page]['is_deprecated'] and not any(page + '/' in row and 'deprecated' in row for row in readme.splitlines()):
            problems.append(f"{page} is deprecated, but the README doesn't say so")
    print('links checked against Thunderstore:', len(linked))

for p in dict.fromkeys(problems):
    print('PROBLEM:', p)
print(f'{len(mods)} mods in the roster, {len(tested)} with tested choices, {len(linked)} linked: '
      + (f'{len(set(problems))} PROBLEM(S)' if problems else 'ALL GOOD'))
sys.exit(1 if problems else 0)
