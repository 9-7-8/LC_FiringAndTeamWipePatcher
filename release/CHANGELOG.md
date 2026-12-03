# Changelog

## 0.1.2

- Test code is no longer included in the release build. No changes to how the mod plays.

## 0.1.1

- **New: LethalConfig support.** With LethalConfig installed, every setting shows in its in-game menu with the right control (sliders, dropdowns, checkboxes) and its description. Nothing changes without it, and no setting was renamed, so your settings file keeps working. Turning it on or off and the terminal settings apply straight away; the rest need a restart.
- New icon (the shared patcher icon with "Firing & Team Wipe" on it).

## 0.1.0

First release, made for Lethal Company v81. **It's only been tested with one player.** Please read the warning on the store page first.

- Gets firing and team wipe mods working together, and does nothing on its own
- Type `firing` at the ship's terminal to choose what happens, line by line, without restarting
- Fixes for mods that break each other, and separate choices for mods that decide several things at once
- Warns the host about unsupported mods it finds, and keeps ConfigurableWipe's broken patch off so it can't get a round stuck
