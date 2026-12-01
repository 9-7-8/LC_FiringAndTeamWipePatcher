# Firing & Team Wipe Patcher

**A patch for modpacks, not a stand-alone mod.** Lethal Company has lots of mods that change what's kept or lost when
**everyone dies** or **you're fired**, and they often conflict. Firing & Team Wipe Patcher patches several of these mods so they work
together, and puts their settings in one place: the ship's terminal.

**It's meant to do nothing on its own.** You need to install it alongside other mods that change what happens when everyone
dies or you're fired. They do the work, and Firing & Team Wipe Patcher keeps them from getting in each other's way.

> **This isn't released or ready to use.** Testing has only just started, and some of this may not work yet. It could delete
> items or furniture from a save. It also changes other mods' settings (see below).
>
> **The current code still uses the old name, Severance Package, and doesn't match this plan yet.** It still has its own rules for what's kept and lost, and uses them even
> without any other mods. By default, they keep everything.

## It doesn't replace other mods
**If you want what another mod does, you still need that mod.** For example, to protect what's in the ship's cupboard, use
[CupboardWipeProtection](https://thunderstore.io/c/lethal-company/p/TheWilczur/CupboardWipeProtection/) (not supported yet).
At the ship's terminal, you'll choose **what happens**, not which mod does it. For example, if one mod saves half your scrap
after a team wipe and another saves all of it, you'll pick how much is saved. There's a line for everything your installed mods
affect, even if only one mod does. **This is in the new version, and has only been tested with one player.** Choices that haven't passed a game test say "not ready yet".

## What the current code is meant to do
This is being changed to match the plan above, so some of it may be removed.

- **Set the chance of losing things**, from 0% to 100%, with separate chances for team deaths and being fired. Each piece
  of scrap, gear, decor, ship upgrade and suit gets its own roll. By default, you keep them all.
- **Always keep or always lose** the items you list.
- **When you're fired**, choose the chance of losing the Cruiser and how many credits you keep. **After a team death**,
  choose how much of the fine to pay.
- **Change the rules at the ship's terminal** with the `severance` command. You shouldn't need to restart the game or the
  lobby. By default, only the host can change them. You can let everyone change them, add a PIN, only allow changes at the
  start of a run, or turn off changes at the terminal.
- **Show other mods' settings** about team deaths and being fired. It looks for them by their wording, so it can't find
  them all. They may need a restart if you change them, and they're marked "not confirmed live".

## Supported mods
**"Tested" means a few automated tests by one player, with all these mods installed at once, except where a note says
otherwise.** It doesn't mean that a mod was tested by itself, or with other players.

### Settings it changes
It backs up each config file first.

| Mod | What Firing & Team Wipe Patcher does | Tested in the game? |
|---|---|---|
| [Company R&D](https://thunderstore.io/c/lethal-company/p/9_7_8/CompanyRnD/) | Lets you choose what happens to research, gear effects and stored items when you're fired | Yes, with one player: each setting was changed in the menu, and only changed its own thing after being fired |
| [Pegasus in a Jar](https://thunderstore.io/c/lethal-company/p/9_7_8/PegasusInAJar/) | Nothing directly. With Company R&D, pegasi left at the Company follow its stored items setting | Not yet |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | Lets you choose whether to keep upgrades when you're fired. Scrap Keeper can still save scrap | Yes, with one player: with the setting changed in the menu, an upgrade was lost or kept after being fired |
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | Turns off its saved furniture places, because these rules replace them | Not yet |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) | Turns off its two settings for keeping scrap, because these rules replace them | Not yet |
| [Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) | Turns on its memory setting, and gives each item in a stack its own roll | Not yet |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) | Changes four settings so that it doesn't remove items after a team death. Bug Mafia is left alone | Not yet |

### Conflicting patches it switches off
Only the patches that conflict are switched off, while the game is running. Their files aren't changed, and the rest of each
mod is left alone.

| Mod | What it usually does | Tested in the game? |
|---|---|---|
| [NoDeathDespawn](https://thunderstore.io/c/lethal-company/p/RaspberryProgramming/NoDeathDespawn/) | Keeps scrap after a team death | Yes |
| [KeepScrap](https://thunderstore.io/c/lethal-company/p/Dammsugare/KeepScrap/) by Dammsugare | Keeps scrap after a team death | Yes |
| [ScrapLossBalancer](https://thunderstore.io/c/lethal-company/p/ascendtv/ScrapLossBalancer/) | Loses some of the scrap after a team death, based on its value | Yes |
| [DontLoseAllScrap](https://thunderstore.io/c/lethal-company/p/Jacobmpp/DontLoseAllScrap/) (deprecated) | Keeps scrap after a team death | Yes, in the new version |
| [Lethal Company Enhancer](https://thunderstore.io/c/lethal-company/p/Mom_Llama/Lethal_Company_Enhancer/) (deprecated) | Can keep all, about half or none of the scrap after a team death | Yes, in the new version: all three |
| [PreventLoosingScrap](https://thunderstore.io/c/lethal-company/p/neahyu_friends/PreventLoosingScrap/) | Changes how much scrap is lost after a team death | Yes |
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) | Keeps scrap after a team death | Yes |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) | Keeps some scrap after a team death (solo by default) | Partly: its own patch didn't work with these mods |
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL | Keeps furniture when you're fired | Yes |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) (deprecated) | Buys back furniture and suits when you're fired | Yes |
| [KeepUnlocks](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/KeepUnlocks/) | Buys back some things when you're fired (only suits by default) | Partly: with PersistentPurchases installed, one of its patches couldn't be switched off |
| [PersistentPurchases](https://thunderstore.io/c/lethal-company/p/TheBeeTeam/PersistentPurchases/) (deprecated) | Buys back furniture and suits when you're fired | Partly: one of its patches couldn't be switched off. See below |
| [Keep Scrap](https://thunderstore.io/c/lethal-company/p/Bob123/Keep_Scrap/) by Bob123 (deprecated) | Keeps scrap after a team death | Not yet |
| [LethalCompanyKeepScrap](https://thunderstore.io/c/lethal-company/p/Bob123/LethalCompanyKeepScrap/) by Bob123 (deprecated) | Keeps scrap after a team death | Not yet |
| [SaveShipItemsOnDeath](https://thunderstore.io/c/lethal-company/p/Kirpichyov/SaveShipItemsOnDeath/) | Keeps scrap after a team death, but lowers its value | No. It might write to the wrong place in the game's memory, so it hasn't been run |

- **PersistentPurchases** breaks part of the game's code at startup, even without Firing & Team Wipe Patcher's rules. Until you
  restart the game without it, some patches on that code can't be changed. We suggest removing it. If any patches can't be
  switched off, the terminal lists them.
- **BepInEx can only load one of these three:** Dammsugare's KeepScrap, and Bob123's Keep Scrap and LethalCompanyKeepScrap.
  They all use the same plugin ID.

### Other mods it works with
| Mod | What Firing & Team Wipe Patcher does | Tested in the game? |
|---|---|---|
| [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) | If you've bought insurance, it can still save scrap after a team death | Installed in the tests, but insurance wasn't bought |
| [Buttery Fixes](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/ButteryFixes/) | Can stop it from removing a Cruiser you're keeping, or kept items inside it, when you're fired | Installed in the tests, but there wasn't a Cruiser |

### Fixes for mods that break each other
These are in the new version, which is still being built. They don't change what either mod does. They only let both work at once.

| Mods | The problem | The fix | Tested in the game? |
|---|---|---|---|
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) 1.0.0 and [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) (plugin version 1.0.2) | Scrap Insurance changes the code LCNoPropsLost looks for, so LCNoPropsLost saves nothing | LCNoPropsLost's patch runs first | Yes: it saves all the scrap again. It saves it all with insurance too, so this doesn't show that insurance still works |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) 2.1.1 and Scrap Insurance (plugin version 1.0.2) | Scrap Insurance changes the code SafeSoloScrap looks for, so SafeSoloScrap saves nothing | SafeSoloScrap's patch runs first | Yes: it saves only the old scrap, and insurance still saves it all. The test turned insurance on with Scrap Insurance's own code, not by buying it at the terminal |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) 1.5.4 and [LethalWashing](https://thunderstore.io/c/lethal-company/p/Snowlance/LethalWashing/) 1.4.1 | LethalWashing protects everything worth nothing, and that includes gear. So Save Our Loot can't make you lose any | After a team wipe, LethalWashing only protects scrap if Save Our Loot decides what's lost | Yes: with a 100% chance of losing gear, it was all lost, and LethalWashing still saved scrap worth nothing |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) 1.0.0 | When you're fired, it puts kept furniture that you've never moved outside the ship | That furniture stays where the game puts it | Yes: the unmoved TV and table stayed inside the ship, and a TV that had been moved went back to where it was |

**ScienceBird Tweaks and Self Sorting Storage:** [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) 4.7.5 can't finish loading with
[Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) 1.5.3 if any of these ScienceBird settings are on: Keep Worthless Scrap, Keep Specific Scrap,
or SSS Smart Cupboard + Mrov Terminal Stock (with TerminalFormatter). Many of its tweaks stay off. We don't have a fix yet, but the new version warns the host.
In our test, turning Keep Worthless Scrap and the terminal stock setting off before starting the game let it finish loading, with Keep Specific Scrap already off.
Our earlier tests with all the mods had this problem, so they didn't include those parts of ScienceBird Tweaks. They're being run again.

### Choices it separates
This is also in the new version. Some mods decide several things at once, so this lets you choose them one at a time. **You still
need the mod that does it.**

| Mod | The problem | What you can choose | Tested in the game? |
|---|---|---|---|
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL 1.0.0 | When you're fired, it keeps furniture, suits, ship upgrades, scrap and gear all together | Scrap and gear, each kept or lost separately. Another mod, such as KeepUnlocks or PersistentPurchasesRewritten, or the normal game can decide the rest. Kept items on furniture that's removed are moved to the floor first | Yes, with one player: 12 combinations, with items on a table that was removed. Moving items in other players' games needs a second player to test |
| KeepFurniture by PixL 1.0.0, while it decides | Without a mod like KeepUnlocks, losing furniture also loses suits and ship upgrades | Furniture, suits and ship upgrades, each kept or lost separately. Furniture that comes with the ship always stays | Yes, with one player: 9 combinations. It also checked what was saved, but didn't reload the save |

### Settings it shares with guests
This is also in the new version. Most of these mods only use the host's settings, or already send them to guests. For the ones
below, every player's game uses its own, so the host's settings are sent to guests when they join and whenever they change. They're
only used in that lobby. They shouldn't be left in guests' config files, and guests get their own settings back when they leave.
If the game crashes, they're put back the next time it opens. Guests need the same version of the mod.

| Mod | Settings | Tested in the game? |
|---|---|---|
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | Which furniture stays where it was when you're fired, and whether players' suits are remembered | Partly, with one player: the furniture setting changed without a restart. Suits haven't been tested |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) | The moon you start at after being fired. Without this, players could go to different moons | Partly, with one player: it changed without a restart, and the ship went there after being fired |

**Sending settings between players needs a second player to test.** If we don't know how a mod uses a setting, the terminal
says it might not change for guests.

### Mods that don't work with this version of the game
[ConfigurableWipe](https://thunderstore.io/c/lethal-company/p/Exund/ConfigurableWipe/) 0.1.0 uses game code that's gone. In our test, the round **never finished after everyone died.** Other rounds can get stuck
too, because its patch runs at the end of every round. The new version looks for patches that use missing code. It's meant to switch off ConfigurableWipe's patch and tell the host, and to warn the host about mods
it doesn't know. **In a game test, it found ConfigurableWipe's problem before the first round, kept its patch off and warned the host.** Rounds then finished normally. The warning for mods it
doesn't know hasn't been tested yet. If our mod is turned off, ConfigurableWipe's patch is back on, so we suggest removing it.

### Not supported yet
- [CupboardWipeProtection](https://thunderstore.io/c/lethal-company/p/TheWilczur/CupboardWipeProtection/): its code has been
  partly read, but it hasn't been tested with Firing & Team Wipe Patcher.

If you use another mod that changes what's lost, the terminal might list its settings or patches. That doesn't mean it's
supported. Some mods can't be found or switched off, such as ones that delete items in an unusual way or add things back later.

## Before you use it
**It changes other mods' settings the first time you run it.** It backs up each config file first, in
`BepInEx/config/SeverancePackage-backups`. Turning off `ChangeOtherMods` puts conflicting patches back if it can, and stops it
from changing any more settings. It doesn't change settings back: their old values are in `original-values.json` in that folder.

The host's rules are used. Everyone needs the mod for furniture, credits and fines to match. It needs
[Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/).

## Building
You need the game, plus a mod profile with Interactive Terminal API and Self Sorting Storage (it's only needed for building).
Change the folders in the `.csproj` to match yours, then run `dotnet build -c Release src/SeverancePackage`.
