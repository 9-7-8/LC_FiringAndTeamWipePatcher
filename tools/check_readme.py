"""Checks that the README links to every mod the code handles. Run it before each commit.

    python -I tools/check_readme.py [Thunderstore list .json]

With Thunderstore's list, it also checks that every mod link is real, and that deprecated mods are marked.
When the code starts handling another mod, add its ID here and its link to the README."""
import json
import os
import re
import sys

sys.stdout.reconfigure(encoding='utf8')
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LINK = 'https://thunderstore.io/c/lethal-company/p/'
# the ID the code uses (a plugin ID or Harmony name) -> every mod on Thunderstore that uses it
MODS = {
    'nine78.companyrnd': ['9_7_8/CompanyRnD', '9_7_8/PegasusInAJar'],  # pegasi use Company R&D's setting
    'com.malco.lethalcompany.moreshipupgrades': ['malco/Lategame_Upgrades'],
    'ShaosilGaming.GeneralImprovements': ['ShaosilGaming/GeneralImprovements'],
    'ScienceBird.ScienceBirdTweaks': ['ScienceBird/ScienceBird_Tweaks'],
    'zigzag.SelfSortingStorage': ['Zigzag/SelfSortingStorage'],
    'MrHydralisk.SaveOurLoot': ['MrHydralisk/SaveOurLoot'],
    'com.github.WhiteSpike.ScrapInsurance': ['WhiteSpike/Scrap_Insurance'],
    'com.github.raspberryprogramming.NoDeathDespawn': ['RaspberryProgramming/NoDeathDespawn'],
    'KeepScrap': ['Dammsugare/KeepScrap'],
    'Bob123.LCM_KeepScrap': ['Bob123/Keep_Scrap', 'Bob123/LethalCompanyKeepScrap'],
    'ascendtv.lethal.ScrapLossBalancer': ['ascendtv/ScrapLossBalancer'],
    'Kirpichyov.SaveShipItemsOnDeath': ['Kirpichyov/SaveShipItemsOnDeath'],
    'PreventLoosingScrap': ['neahyu_friends/PreventLoosingScrap'],
    'LCNoPropsLost': ['guy7cc/LCNoPropsLost'],
    'butterystancakes.lethalcompany.safesoloscrap': ['ButteryStancakes/SafeSoloScrap'],
    'PixL.KeepFurniture': ['PixL/KeepFurniture'],
    'butterystancakes.lethalcompany.keepunlocks': ['ButteryStancakes/KeepUnlocks'],
    'PersistentPurchases': ['TheBeeTeam/PersistentPurchases'],
    'PersistentPurchasesRewritten': ['Skydust/PersistentPurchasesRewritten'],
    'WhiteSpike.InteractiveTerminalAPI': ['WhiteSpike/Interactive_Terminal_API'],
}
# handled without using an ID: Furniture.cs works around its Cruiser clean-up
NO_ID = ['ButteryStancakes/ButteryFixes']


def read(*parts):
    with open(os.path.join(ROOT, *parts), encoding='utf8') as f:
        return f.read()


def ids_in_code():
    found = {}

    def take(name, pattern):
        got = set(re.findall(pattern, read('src', 'SeverancePackage', name)))
        for g in got:
            found.setdefault(g, name)
        return got

    counts = {
        'other mods\' settings': take('OtherMods.cs', r'\b(?:RnD|Lgu|ScienceBird|Storage|GI|SaveOurLoot) = "([^"]+)"'),
        'conflicting patches': take('Conflicts.cs', r'\["([^"]+)"\] = new\[\]'),
        'mods it asks': take('Items.cs', r'\bFind\("([^"]+)"'),
        'mods it needs or can use': take('Plugin.cs', r'BepInDependency\("([^"]+)"'),
    }
    for what, got in counts.items():
        if not got:
            problems.append(f"found no IDs for {what}: the code has changed, so this check needs updating")
    return found


problems = []
readme = read('README.md')
linked = set(re.findall(re.escape(LINK) + r'([^/)\s]+/[^/)\s]+)/', readme))
code = ids_in_code()
for mod_id, where in sorted(code.items()):
    if mod_id not in MODS:
        problems.append(f"{mod_id} ({where}) isn't in this script's list")
    for page in MODS.get(mod_id, []):
        if page not in linked:
            problems.append(f"{mod_id} ({where}): the README doesn't link to {page}")
for mod_id in MODS:
    if mod_id not in code:
        problems.append(f"{mod_id}: the code doesn't use this any more")
for page in NO_ID:
    if page not in linked:
        problems.append(f"the README doesn't link to {page}")
if len(sys.argv) > 1:
    with open(sys.argv[1], encoding='utf8') as f:
        real = {p['package_url'].split('/p/')[1].strip('/'): p for p in json.load(f)}
    for page in sorted(linked):
        if page not in real:
            problems.append(f"{page} isn't on Thunderstore")
        elif real[page]['is_deprecated'] and not any(page + '/' in row and 'deprecated' in row for row in readme.splitlines()):
            problems.append(f"{page} is deprecated, but the README doesn't say so")
    print('links checked against Thunderstore:', len(linked))

for p in problems:
    print('PROBLEM:', p)
print(f'{len(code)} IDs in the code, {len(linked)} mods linked: ' + (f'{len(problems)} PROBLEM(S)' if problems else 'ALL GOOD'))
sys.exit(1 if problems else 0)
