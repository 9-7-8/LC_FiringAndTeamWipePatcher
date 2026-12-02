# Firing & Team Wipe Patcher: every test run

These are our own automated checks: the mod's test mode (only in Debug builds) drove the game by itself. None of them was hand play, and all of them had one player. Multiplayer hasn't been tested. What the tests check, and what they don't, is in the README's [Testing](README.md#testing) section.

FTWP-All is described in the README's [Testing](README.md#testing) section: 37 other mods at release. It had Company R&D 0.5.2 until 20:25 on 2026-11-30, then 0.5.3. Times are local.

| Date | Mod version | Game | Players | Other mods installed | What was done | Result |
|---|---|---|---|---|---|---|
| 2026-11-30 11:32 | earlier design | v81 | 1 | Old test profile (33 plugins) | Every mod, with our patches off: what they do by themselves | All passed (10) |
| 2026-11-30 11:36 | earlier design | v81 | 1 | Old test profile (33 plugins) | Earlier design (since removed): its own rules on | All passed (48): not a clean pass: two patches failed to switch off and the checks missed it |
| 2026-11-30 11:46 | earlier design | v81 | 1 | Old test profile (33 plugins) | Earlier design (since removed): its own rules on | All passed (66) |
| 2026-11-30 12:14 | 0.1.0 (before release) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
| 2026-11-30 12:20 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every mod, with our patches off: what they do by themselves | All passed (12) |
| 2026-11-30 12:24 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every mod, each one put in charge in turn | 2 failed, 104 passed: LCNoPropsLost and SafeSoloScrap saved nothing with Scrap Insurance |
| 2026-11-30 12:43 | 0.1.0 (before release) | v81 | 1 | FTWP-NoInsurance: FTWP-All without Scrap Insurance | LCNoPropsLost and SafeSoloScrap in charge, without Scrap Insurance | All passed (31) |
| 2026-11-30 12:47 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every mod, each one put in charge in turn | 3 failed, 104 passed: Scrap Insurance problem confirmed; one leftover test folder |
| 2026-11-30 13:05 | 0.1.0 (before release) | v81 | 1 | FTWP-All | LCNoPropsLost and SafeSoloScrap in charge, before and after insurance is bought | All passed (50) |
| 2026-11-30 13:43 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal | 2 failed, 64 passed: LethalWashing kept gear Save Our Loot should lose |
| 2026-11-30 13:59 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal | 1 failed, 74 passed: a mistake in the test's reading of random rolls |
| 2026-11-30 14:15 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal | All passed (75) |
| 2026-11-30 14:32 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal | All passed (122) |
| 2026-11-30 14:44 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal | All passed (87) |
| 2026-11-30 15:03 | 0.1.0 (before release) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
| 2026-11-30 15:06 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal (strict) | All passed (87) |
| 2026-11-30 15:24 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal (strict) | All passed (123) |
| 2026-11-30 15:39 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired | 3 failed, 212 passed: PersistentPurchasesRewritten put unmoved furniture outside the ship |
| 2026-11-30 15:54 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired | All passed (281) |
| 2026-11-30 16:09 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired (strict) | All passed (281) |
| 2026-11-30 16:24 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal (strict) | 8 failed, 125 passed: the test's expectations were out of date |
| 2026-11-30 16:35 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal (strict) | All passed (163) |
| 2026-11-30 16:48 | 0.1.0 (before release) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
| 2026-11-30 16:56 | 0.1.0 (before release) | v81 | 1 | FTWP-All | A made-up guest using the host's settings | 6 failed, 30 passed: ScienceBird Tweaks didn't finish loading |
| 2026-11-30 17:02 | 0.1.0 (before release) | v81 | 1 | FTWP-All | A made-up guest using the host's settings | All passed (37) |
| 2026-11-30 17:06 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal (strict) | All passed (88) |
| 2026-11-30 17:24 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal (strict) | All passed (164) |
| 2026-11-30 17:36 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired (strict) | All passed (282) |
| 2026-11-30 17:51 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every mod, each one put in charge in turn | All passed (97) |
| 2026-11-30 18:06 | 0.1.0 (before release) | v81 | 1 | FTWP-All | LCNoPropsLost and SafeSoloScrap in charge, before and after insurance is bought | All passed (48) |
| 2026-11-30 18:12 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every mod, with our patches off: what they do by themselves | All passed (12) |
| 2026-11-30 18:16 | 0.1.0 (before release) | v81 | 1 | FTWP-NoInsurance: FTWP-All without Scrap Insurance | LCNoPropsLost and SafeSoloScrap in charge, without Scrap Insurance | All passed (29) |
| 2026-11-30 18:20 | 0.1.0 (before release) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
| 2026-11-30 18:25 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Company R&D's and Lategame Upgrades' fired settings | All passed (64) |
| 2026-11-30 18:33 | 0.1.0 (before release) | v81 | 1 | FTWP-All | The real ship terminal, who can make changes, and the PIN | All passed (47) |
| 2026-11-30 18:36 | 0.1.0 (before release) | v81 | 1 | FTWP-All plus a small pretend mod | A mod we don't know, and an error in our own code | All passed (27) |
| 2026-11-30 18:40 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Our own startup failing partway | All passed (18) |
| 2026-11-30 18:45 | 0.1.0 (before release) | v81 | 1 | FTWP-More: FTWP-All plus Enhancer, ConfigurableWipe, DontLoseAllScrap | Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap | Stopped: ConfigurableWipe froze the round |
| 2026-11-30 18:58 | 0.1.0 (before release) | v81 | 1 | FTWP-More: FTWP-All plus Enhancer, ConfigurableWipe, DontLoseAllScrap | Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap | 2 failed, 8 passed: the new check didn't find ConfigurableWipe's missing code |
| 2026-11-30 19:01 | 0.1.0 (before release) | v81 | 1 | FTWP-More: FTWP-All plus Enhancer, ConfigurableWipe, DontLoseAllScrap | Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap | All passed (41) |
| 2026-11-30 19:10 | 0.1.0 (before release) | v81 | 1 | FTWP-One: NoDeathDespawn, KeepFurniture (and what they need) | NoDeathDespawn and KeepFurniture only | All passed (69) |
| 2026-11-30 19:19 | 0.1.0 (before release) | v81 | 1 | FTWP-Two: NoDeathDespawn, Enhancer, KeepUnlocks (and what they need) | NoDeathDespawn, Lethal Company Enhancer and KeepUnlocks only | All passed (52): the profile was missing a library CSync needs |
| 2026-11-30 19:29 | 0.1.0 (before release) | v81 | 1 | FTWP-Two: NoDeathDespawn, Enhancer, KeepUnlocks (and what they need) | NoDeathDespawn, Lethal Company Enhancer and KeepUnlocks only | All passed (52) |
| 2026-11-30 19:42 | 0.1.0 (before release) | v81 | 1 | FTWP-One: NoDeathDespawn, KeepFurniture (and what they need) | Furniture, suits and ship upgrades lost separately, and the save | All passed (221) |
| 2026-11-30 19:54 | 0.1.0 (before release) | v81 | 1 | FTWP-One: NoDeathDespawn, KeepFurniture (and what they need) | Furniture, suits and ship upgrades lost separately, and the save (strict) | 1 failed, 227 passed: the test's setup |
| 2026-11-30 20:06 | 0.1.0 (before release) | v81 | 1 | FTWP-One: NoDeathDespawn, KeepFurniture (and what they need) | Furniture, suits and ship upgrades lost separately, and the save (strict) | All passed (229) |
| 2026-11-30 20:21 | 0.1.0 (before release) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
| 2026-11-30 20:25 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every team wipe choice, picked as at the terminal (strict) | All passed (88) |
| 2026-11-30 20:43 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Every fired choice, picked as at the terminal (strict) | All passed (164) |
| 2026-11-30 20:55 | 0.1.0 (before release) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired (strict) | 1 failed, 281 passed: a wrong expectation in the test |
| 2026-11-30 21:11 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Scrap and gear chosen separately when fired (strict) | All passed (308) |
| 2026-11-30 21:26 | 0.1.0 (release build) | v81 | 1 | FTWP-More: FTWP-All plus Enhancer, ConfigurableWipe, DontLoseAllScrap | Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap (strict) | All passed (41) |
| 2026-11-30 21:33 | 0.1.0 (release build) | v81 | 1 | FTWP-One: NoDeathDespawn, KeepFurniture (and what they need) | NoDeathDespawn and KeepFurniture only (strict) | All passed (69) |
| 2026-11-30 21:42 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Company R&D's and Lategame Upgrades' fired settings (strict) | All passed (64) |
| 2026-11-30 21:48 | 0.1.0 (release build) | v81 | 1 | FTWP-All | A made-up guest using the host's settings (strict) | All passed (37) |
| 2026-11-30 21:51 | 0.1.0 (release build) | v81 | 1 | FTWP-All plus a small pretend mod | A mod we don't know, and an error in our own code (strict) | All passed (27) |
| 2026-11-30 21:55 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Our own startup failing partway (strict) | All passed (18) |
| 2026-11-30 21:59 | 0.1.0 (release build) | v81 | 1 | FTWP-All | LCNoPropsLost and SafeSoloScrap in charge, before and after insurance is bought (strict) | All passed (48) |
| 2026-11-30 22:05 | 0.1.0 (release build) | v81 | 1 | FTWP-NoInsurance: FTWP-All without Scrap Insurance | LCNoPropsLost and SafeSoloScrap in charge, without Scrap Insurance (strict) | All passed (29) |
| 2026-11-30 22:09 | 0.1.0 (release build) | v81 | 1 | FTWP-All | The real ship terminal, who can make changes, and the PIN (strict) | All passed (47) |
| 2026-11-30 22:11 | 0.1.0 (release build) | v81 | 1 | FTWP-Two: NoDeathDespawn, Enhancer, KeepUnlocks (and what they need) | NoDeathDespawn, Lethal Company Enhancer and KeepUnlocks only (strict) | All passed (52) |
| 2026-11-30 22:21 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Every mod, each one put in charge in turn (strict) | 3 failed, 94 passed: the test can't be run strict: PreventLoosingScrap's choice isn't marked as tested |
| 2026-11-30 22:36 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Every mod, each one put in charge in turn | All passed (97) |
| 2026-11-30 22:51 | 0.1.0 (release build) | v81 | 1 | FTWP-All | Every mod, with our patches off: what they do by themselves | All passed (12) |
| 2026-11-30 22:55 | 0.1.0 (release build) | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game (strict) | All passed (18) |
| 2026-12-01 23:08 | 0.1.1 | v81 | 1 | FTWP-Alone: Interactive Terminal API, InputUtils | Only this mod: team wipe and being fired, as in the normal game | All passed (18) |
