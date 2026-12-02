# Firing & Team Wipe Patcher

**A patch for modpacks, not a stand-alone mod.** Lethal Company has lots of mods that change what's kept or lost when **your
whole team dies** or **you're fired**. With several installed, they often conflict. This is a multi-mod patcher that gets them
working together, and lets you choose what happens at the ship's terminal.

**It does nothing on its own.** Install it alongside other firing or team wipe mods. They do the work, and this keeps them from
getting in each other's way. **If you want what another mod does, you still need that mod.**

> ## ⚠️ Read this first
> **This hasn't been tested with more than one player.** It's passed lots of automated game tests, but they all had just one player. In
> multiplayer, players might see different results. For example, some might see items or furniture that others don't, or
> go to a different moon after being fired. Settings might not match for everyone, and something you chose to keep could be lost.
>
> - **Back up your saves before you use it,** especially in multiplayer. They're in
>   `%USERPROFILE%\AppData\LocalLow\ZeekerssRBLX\Lethal Company`.
> - **Everyone should have this mod,** with the same versions of it and their other mods.
> - **If something goes wrong,** or everything works, please [open an issue](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher/issues/new)
>   and tell us your mods and how many players you had. It really helps.

## How it works
1. At the ship's terminal, type `firing`.
2. Pick **What happens when you team wipe** or **What happens when you're fired**. There's a line for everything that your
   installed mods affect, even if only one mod affects it.
3. Choose **what happens**, not which mod does it. For example, if one mod saves all your scrap and another saves about half,
   you can pick "All of it is saved", "Each piece has about a 50% chance of being saved", or the normal game's result.

- **You don't need to restart for these choices.** They change in your current lobby, but not while you're being fired or the ship is leaving.
- **No surprises.** If a choice changes anything else in these two sections, the menu lists it and asks first. If the result isn't
  what it said, it tries to undo it, and tells you if it can't.
- **It only switches off the patches that get in the way,** and only while the game is running. It never changes other mods' files,
  apart from their settings (see below).
- **Only choices that have passed a game test can be picked.** The rest say "not ready yet".
- **Until you choose,** if two or more supported mods do the same job, it uses the one that's meant to keep the most. With
  only one, it leaves that mod alone.
- **More settings from your mods** has other settings that might be about this. They're found by their wording, or because their mod patches this
  code, so some might not be related, and some might need a restart.
- **If it can't start properly, it turns itself off** and tells you. Your other mods keep working as usual, so they might conflict.

### Who can make changes
By default, only the host can, with no PIN. In `BepInEx/config/nine78.firingteamwipepatcher.cfg`, you can let everyone make
changes, turn off changes at the terminal, ask for a PIN (`0000` by default, so change it), or only allow changes at the start of a run.

### Other mods' settings
It only changes another mod's settings when someone picks a choice that needs it, or changes a setting at the terminal. Before
each file is changed for the first time, it's copied to `BepInEx/config/FiringTeamWipePatcher-backups`. The original values
are also in `original-values.json` there. Uninstalling this mod doesn't change them back. Some of the host's settings are also
[used in guests' games](#settings-for-guests) while they're in the lobby, but guests' own values are put back.

## Choices
**Each mod has the exact Thunderstore version we checked, and how we checked it.** Other versions haven't been checked. Every game
test was automated and had **one player**, with Lethal Company v81 and BepInEx 5.4.23.5. Other versions, mod combinations and
settings might work differently.

| How we checked it | What it means |
|---|---|
| **In game** | We ran it, used every choice we offer for it, and checked what was really left afterward. Its other settings might not be tested |
| **Partly in game** | We ran it, but only tested some of it. See "What we tested" |
| **In game (it broke)** | We ran it, and it went wrong. Its choices can't be used |
| **Installed only** | It was installed and loaded during game tests, but what it does after a team wipe or being fired wasn't tested |
| **Early tests only** | We only ran it with an early version of this mod, not the current one |
| **Code and scan** | **We never ran it.** We read some or all of its code, and scanned its patches for game code that's gone. A scan can't show that a mod works |
| **Code only** | **We never ran it.** We read some or all of its code. The scan didn't find any patches it could check |

The [other mods in the tests](#other-mods-in-the-tests) were only installed. The fixes and separate choices below each say what was
tested in the game. [Settings for guests](#settings-for-guests) have only been tested with one player.

### When you team wipe
| Mod | Version | How we checked it | What you can choose | What we tested |
|---|---|---|---|---|
| [NoDeathDespawn](https://thunderstore.io/c/lethal-company/p/RaspberryProgramming/NoDeathDespawn/) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [KeepScrap](https://thunderstore.io/c/lethal-company/p/Dammsugare/KeepScrap/) by Dammsugare | 1.0.0 | **In game** | All scrap is saved | All of these |
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [DontLoseAllScrap](https://thunderstore.io/c/lethal-company/p/Jacobmpp/DontLoseAllScrap/) (deprecated) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [Lethal Company Enhancer](https://thunderstore.io/c/lethal-company/p/Mom_Llama/Lethal_Company_Enhancer/) (deprecated) | 1.0.4 | **In game** | All, about half or none of the scrap is saved | All of these |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) | 1.5.4 | **In game** | Scrap: all, none, a chance for each piece, or only the cheapest. You can also have a chance of losing each piece of gear. Its Bug Mafia is left alone | All of these |
| [ScrapLossBalancer](https://thunderstore.io/c/lethal-company/p/ascendtv/ScrapLossBalancer/) | 1.0.0 | **Partly in game** | Some of the scrap's value is lost, in total or for each player | Its choice to save no scrap hasn't been tested |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) | 2.1.1 | **In game** | Only scrap from earlier rounds is saved, in small lobbies (solo by default) | All of these |
| [PreventLoosingScrap](https://thunderstore.io/c/lethal-company/p/neahyu_friends/PreventLoosingScrap/) | 1.0.2 | **Partly in game** | Nothing. Its settings can't be read, but it can be switched off so it doesn't conflict | Only switching it off |

### When you're fired
| Mod | Version | How we checked it | What you can choose | What we tested |
|---|---|---|---|---|
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL | 1.0.0 | **In game** | Furniture, suits, ship upgrades, scrap and gear are kept (see [Separate choices](#separate-choices)) | All of these |
| [KeepUnlocks](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/KeepUnlocks/) | 1.0.5 | **In game** | Furniture, suits and ship upgrades, each kept or lost. By default, kept furniture goes in storage | All of these |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) (deprecated) | 1.0.0 | **Partly in game** | Keeps most of the base game's furniture, and the green, hazard, pajama and purple suits | Its choice to lose furniture hasn't been tested |

### Other lines
These mods have settings in the menu, but don't decide what happens to everything. They keep working whichever mod decides. If it says
"not tested" in the last column, that part only comes from reading the mod's code or its settings, even if other parts were tested in the game.

| Mod | Version | How we checked it | What's in the menu | What we tested |
|---|---|---|---|---|
| [Company R&D](https://thunderstore.io/c/lethal-company/p/9_7_8/CompanyRnD/) | 0.5.3 | **Partly in game** | Fired: research, active gear effects, items stored at the Company, and unfinished research. [Pegasus in a Jar](https://thunderstore.io/c/lethal-company/p/9_7_8/PegasusInAJar/) (0.1.0 is the newest, but none has been tested) also follows its stored items setting | Yes: each setting only changed its own thing |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | 3.14.3 | **Partly in game** | Fired: whether its upgrades are kept. Team wipe: Scrap Keeper | Keeping upgrades: yes, with one upgrade. Scrap Keeper: not tested |
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | 1.5.5 | **Partly in game** | Fired: which furniture stays where it was, and remembering suits. Team wipe: extra quota money | Furniture: yes, without a restart. The rest: not tested |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) | 4.7.5 | **Partly in game** | Fired: the starting moon (the menu shows it, but can't change it yet). Team wipe: scrap worth nothing, and scrap on a list | The moon: yes. The rest: not tested. See the warning below |
| [LethalWashing](https://thunderstore.io/c/lethal-company/p/Snowlance/LethalWashing/) | 1.4.1 | **Partly in game** | Team wipe: scrap worth nothing | Its default, yes. Changing it: not tested |
| [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) | 1.0.3 | **Partly in game** | Team wipe: its price. If the crew has bought it, it still works | It works: yes, but the tests turned it on without buying it. The price: not tested |
| [Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) | 1.5.3 | **Installed only** | Team wipe: whether its smart cupboard keeps its list of items | Not tested |
| [ShipInventory](https://thunderstore.io/c/lethal-company/p/WarperSan/ShipInventory/) (deprecated) | 1.2.6 | **Code and scan** | What's kept in its storage | Not tested |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | **Code and scan** | What's kept in its storage after a team wipe. It always loses everything in it when you're fired | Not tested |
| [Remnants](https://thunderstore.io/c/lethal-company/p/KawaiiBone/Remnants/) | 1.4.4 | **Code and scan** | Team wipe: whether the items it adds are lost | Not tested |
| [NoQuota](https://thunderstore.io/c/lethal-company/p/AlexTheDragonnn/NoQuota/) | 1.0.1 | **Installed only** | Says that missing the quota doesn't get you fired. It has no settings | Installed in the tests, but missing a quota wasn't tested |
| [CupboardWipeProtection](https://thunderstore.io/c/lethal-company/p/TheWilczur/CupboardWipeProtection/) | 1.2.0 | **Code and scan** | Team wipe: what it protects in the cupboard, and the most that can be worth | **Not supported yet.** Its settings are shown, but it might conflict |
| [SimpleTeamLives](https://thunderstore.io/c/lethal-company/p/Rudeman/SimpleTeamLives/) | 1.5.1 | **Code only** | Team wipe: team lives, and whether scrap is saved | **Not supported yet.** Its settings are shown, but it might conflict |

**With any other mod that can change this, the host gets a warning if we find one.** Its patches are left alone, and the menu says
that results might be wrong. We tested this with a small pretend mod. Not every mod can be found, such as ones that
remove items in an unusual way. Fines aren't included, because the game charges them whenever anyone dies.

## Fixes
Some mods break each other, or put things in the wrong place. These fixes don't add any rules of their own. **They only work with the exact
versions listed.** With other versions, choices that need a fix can't be picked. If a known problem affects your mods, the host gets a warning.

| Mods | The problem | The fix | Tested in the game? |
|---|---|---|---|
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) 1.0.0 and [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) 1.0.3 (the game shows it as 1.0.2) | Scrap Insurance changes the code LCNoPropsLost looks for, so LCNoPropsLost saves nothing | LCNoPropsLost's patch runs first | Yes: it saves all the scrap. It saves it all with insurance too, so this doesn't show that insurance still works with it |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) 2.1.1 and [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) 1.0.3 (the game shows it as 1.0.2) | Scrap Insurance changes the code SafeSoloScrap looks for, so SafeSoloScrap saves nothing | SafeSoloScrap's patch runs first | Yes: it only saves the older scrap, and insurance still saves it all |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) 1.5.4 and [LethalWashing](https://thunderstore.io/c/lethal-company/p/Snowlance/LethalWashing/) 1.4.1 | LethalWashing protects everything worth nothing, and that includes gear. So Save Our Loot can't make you lose any | After a team wipe, LethalWashing only protects scrap if Save Our Loot decides what's lost | Yes: with a 100% chance of losing gear, it was all lost, and LethalWashing still saved scrap worth nothing |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) 1.0.0 | When you're fired, kept furniture that you've never moved ends up outside the ship | That furniture stays where the game puts it | Yes: an unmoved TV and table stayed inside the ship, and a TV that had been moved went back to its spot |

### Warning: ScienceBird Tweaks and Self Sorting Storage
[ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) 4.7.5 can't finish loading with
[Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) 1.5.3 if any of these ScienceBird
settings are on: Keep Worthless Scrap, Keep Specific Scrap, or SSS Smart Cupboard + Mrov Terminal Stock (with TerminalFormatter).
**Many of its tweaks stay off, even without this mod.** We don't have a fix, but the host should get a warning (not tested). In our
tests, it loaded fully after Keep Worthless Scrap and the terminal stock setting were turned off before starting the game. Keep
Specific Scrap was already off. The main tests were run again with it fully loaded, and they all passed.

## Separate choices
Some mods decide several things at once. This lets you choose them one at a time, but **you still need the mod that does it.**

| Mod | What you can choose separately | Tested in the game? |
|---|---|---|
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL 1.0.0 | Scrap and gear. KeepFurniture, KeepUnlocks, PersistentPurchasesRewritten or the normal game can decide the rest | Yes: 13 combinations, with items on a table |
| KeepFurniture by PixL 1.0.0, while it decides | Furniture, suits and ship upgrades too. Furniture that comes with the ship always stays | Yes: 9 combinations, including what was saved. The save wasn't reloaded, and furniture and suits from mods weren't tested |

In the game, items on furniture are lost if that furniture is removed. While something is chosen separately, kept items are moved to the
floor first. Items in Self Sorting Storage's smart cupboard haven't been tested, and one can stand for a whole stack. If our code
hits an error while deciding whether to keep an item that's about to be removed, the item is kept.

## Settings for guests
The host decides. **Everyone should have this mod, and the same versions of their other mods.** Most of these mods' settings are only used by the host, or their own
mod sends them to guests. Every player's game uses its own copy of the settings below, so the host's are sent when someone
joins and whenever they change. They're only used in that lobby, and guests get their own back when they leave. After
a crash, they're put back the next time the game opens. If a guest can't use one, they keep their own, and both players should get a warning.

| Mod | Settings |
|---|---|
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) 1.5.5 | Which furniture stays where it was when you're fired, and whether players' suits are remembered |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) 4.7.5 | The moon you start at after being fired. Without this, players could go to different moons |

**None of this has been tested between two players.** With one player, we tested using the settings, refusing bad ones, not saving the host's
values to the config, and putting the player's own settings back, including after a pretend crash. If we don't know how a
mod uses a setting, the menu says it might not change for guests.

## Mods that can't be used
The menu never offers these mods' choices.

| Mod | Version | How we checked it | Why |
|---|---|---|---|
| [ConfigurableWipe](https://thunderstore.io/c/lethal-company/p/Exund/ConfigurableWipe/) | 0.1.0 | **In game (it broke)** | Version 0.1.0 uses game code that's gone. In our test, **the round never finished** after everyone died. Any round can get stuck, because its patch runs at the end of all of them. **This mod finds the problem, keeps that patch off and warns the host** (tested). If you turn this mod off, that patch comes back, so we suggest removing ConfigurableWipe |
| [Keep Scrap](https://thunderstore.io/c/lethal-company/p/Bob123/Keep_Scrap/) (deprecated) and [LethalCompanyKeepScrap](https://thunderstore.io/c/lethal-company/p/Bob123/LethalCompanyKeepScrap/) (deprecated), both by Bob123 | 1.0.1 | **Code and scan** | They use game code that's gone. This should be found, with a warning for the host, but that's only been checked outside the game. They also share a plugin ID with Dammsugare's KeepScrap, so BepInEx only loads one of the three |
| [SaveShipItemsOnDeath](https://thunderstore.io/c/lethal-company/p/Kirpichyov/SaveShipItemsOnDeath/) | 1.0.2 | **Code and scan** | It might write to the wrong place in the game's memory, so we haven't run it |
| [LethalUtilities](https://thunderstore.io/c/lethal-company/p/kyxino/LethalUtilities/) (deprecated) | 1.2.21 | **Code and scan** | From reading its code: if it's set to lose nothing, it tells the game that nobody died, and never changes that back. The scan also found game code that's gone in its teleporter patch |
| [PersistentPurchases](https://thunderstore.io/c/lethal-company/p/TheBeeTeam/PersistentPurchases/) (deprecated) | 1.2.0 | **Early tests only** | It breaks the code that resets your save when the game starts, so other mods' patches on that code can't be switched. We suggest using PersistentPurchasesRewritten or KeepUnlocks instead |

Before a supported mod can decide, this mod checks whether its patches use game code that's gone. If they do, they're kept off.
For mods it doesn't support, the host only gets a warning (that part isn't tested). It only checks each patch's own code.

## Other mods in the tests
**Installed only:** we didn't test what these do. Not every test had all of them, and most are only there because other mods need
them. Being listed doesn't mean we support them.

- [Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/) 1.3.3
- [ButteryFixes](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/ButteryFixes/) 1.17.26
- [PersistentShipObjects](https://thunderstore.io/c/lethal-company/p/VivianGreen/PersistentShipObjects/) 0.2.1
- [DestroyItemInSlotFix](https://thunderstore.io/c/lethal-company/p/JacobG5/DestroyItemInSlotFix/) 1.0.0
- [ConfigurableCompany](https://thunderstore.io/c/lethal-company/p/AMRV/ConfigurableCompany/) 3.7.0
- [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) 0.9.27
- [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/) 1.2.0
- [CSync](https://thunderstore.io/c/lethal-company/p/Sigurd/CSync/) 5.0.1
- [FixPluginTypesSerialization](https://thunderstore.io/c/lethal-company/p/Evaisa/FixPluginTypesSerialization/) 1.1.4
- [LethalCompany InputUtils](https://thunderstore.io/c/lethal-company/p/Rune580/LethalCompany_InputUtils/) 0.7.14
- [SnowyLib](https://thunderstore.io/c/lethal-company/p/Snowlance/SnowyLib/) 1.28.0
- [PathfindingLib](https://thunderstore.io/c/lethal-company/p/Zaggy1024/PathfindingLib/) 2.4.2
- [MonkeyInjectionLibrary](https://thunderstore.io/c/lethal-company/p/mattymatty/MonkeyInjectionLibrary/) 1.0.3
- [MonoDetour](https://thunderstore.io/c/lethal-company/p/MonoDetour/MonoDetour/) 0.7.1900
- [MonoDetour BepInEx 5](https://thunderstore.io/c/lethal-company/p/MonoDetour/MonoDetour_BepInEx_5/) 0.7.1900
- [HookGenPatcher](https://thunderstore.io/c/lethal-company/p/Evaisa/HookGenPatcher/) 0.0.5
- [AutoHookGenPatcher](https://thunderstore.io/c/lethal-company/p/Hamunii/AutoHookGenPatcher/) 1.1.1
- [DetourContext Dispose Fix](https://thunderstore.io/c/lethal-company/p/Hamunii/DetourContext_Dispose_Fix/) 1.0.9
- [TypeLoadExceptionFixer](https://thunderstore.io/c/lethal-company/p/Hamunii/TypeLoadExceptionFixer/) 1.0.4

## What it needs
[Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/) (tested with 1.3.3).

Optional: [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) shows every setting in its in-game menu (from 0.1.1; built against 1.4.6, **not tested in the game yet**). Without it, nothing changes.

## We'd love to see it in a video!
**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher/issues/new)
and leave us a comment with the link, so we can watch it.

## Building
You need the game, plus a mod profile with Interactive Terminal API. Change the folders in the `.csproj` to match yours, then run
`dotnet build -c Release src/FiringTeamWipePatcher`.

- **`roster.json`** (next to the code) is the list of everything that can happen and which mods affect it. Run
  `tools/check_roster.py` and `tools/plan_test` after changing it, and `tools/check_readme.py` after changing it or this README.
- **`tools/health_test`** looks for missing game code in mods, without running them. Use it before running any new mod.
- **`tools/selftest.sh`** runs the game tests. It only uses its own `FTWP-` test profiles, backs up all your saves first, and puts them
  back once the game closes.

## Licence
GPL-3.0. The source code is [on GitHub](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher). It contains nothing from the game or other
mods, and it isn't connected to the game's developer or the makers of the mods listed here. Most of it was made with Claude, an AI by Anthropic.
