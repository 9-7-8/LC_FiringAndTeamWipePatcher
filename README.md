# Severance Package

A Lethal Company mod for choosing what your crew keeps and loses when **everyone dies** and when **you're fired**.

> **This isn't released or ready to use. It hasn't been tested in the game.** Everything below is what it's being built to
> do. Some of it may not work yet, and it could delete items or furniture from a save. It also changes other mods' settings
> (see below).

## What it's being built to do
- **Set the chance of losing things**, from 0% to 100%, with separate chances for team deaths and being fired. Each piece
  of scrap, gear, decor, ship upgrade and suit gets its own roll. By default, you keep them all.
- **Always keep or always lose** the items you list.
- **When you're fired**, choose the chance of losing the Cruiser and how many credits you keep. **After a team death**,
  choose how much of the fine to pay.
- **Change the rules at the ship's terminal** with the `severance` command. You shouldn't need to restart the game or the
  lobby. By default, only the host can change them. You can let everyone change them, add a PIN, only allow changes at the
  start of a run, or turn off changes at the terminal.
- **Work alongside other mods that change the same things**, even with many of them installed at once.

## How it works with other mods
**It changes other mods' settings the first time you run it.** It backs up each config file first, in
`BepInEx/config/SeverancePackage-backups`. Turning off `ChangeOtherMods` stops it from changing any more settings, but doesn't
put the old values back. They're saved in `original-values.json` in that folder.

- **Settings it changes:** Company R&D, Lategame Upgrades, GeneralImprovements, ScienceBird Tweaks, Self Sorting Storage and
  Save Our Loot.
- **Conflicting patches it switches off while the game is running:** NoDeathDespawn, KeepScrap (Dammsugare), Keep Scrap
  (Bob123), ScrapLossBalancer, SaveShipItemsOnDeath, PreventLoosingScrap, LCNoPropsLost, SafeSoloScrap, KeepFurniture (PixL),
  KeepUnlocks, PersistentPurchases and PersistentPurchasesRewritten. The rest of each mod is left alone, its files aren't
  changed, and turning off `ChangeOtherMods` puts the patches back.
- **Lategame Upgrades' Scrap Keeper and Scrap Insurance** can still save scrap after a team death.
- **Other mods' settings** that seem to be about this are listed in the terminal. They only change if you choose to change
  them there, and some may need a restart.

It can't handle everything another mod might do, such as deleting items in an unusual way or adding things back later.

## Who needs it
The host's rules are used. Everyone needs the mod for furniture, credits and fines to match. It needs
[Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/).

## Building
You need the game, plus a mod profile with Interactive Terminal API and Self Sorting Storage (it's only needed for building).
Change the folders in the `.csproj` to match yours, then run `dotnet build -c Release src/SeverancePackage`.
