using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FiringTeamWipePatcher
{
    /// <summary>The automated game test (--ftwp-selftest). It hosts a LAN lobby on its own save, then checks what's really left
    /// after team deaths and being fired, and quits. During a test, mods that haven't passed yet can also be put in charge.
    /// --ftwp-alone: with no other firing or team death mods, the results have to match the normal game.
    /// --ftwp-control: our patches are off, so it shows what the other mods do by themselves.
    /// Otherwise, it puts each installed mod in charge, one at a time, in one lobby.
    /// --ftwp-transpilers: the same, but only the two mods whose transpilers look for code that another mod might change.
    /// --ftwp-connect: those two with Scrap Insurance installed, before and after it's bought.</summary>
    internal static class SelfTest
    {
        const string SaveName = "FiringTeamWipeSelfTest", ScrapName = "Metal sheet", GearName = "Shovel";

        static bool HasFlag(string flag) => Environment.GetCommandLineArgs().Contains(flag);
        internal static readonly bool Wanted = HasFlag("--ftwp-selftest");
        internal static readonly bool Control = Wanted && HasFlag("--ftwp-control");
        static readonly bool Alone = Wanted && HasFlag("--ftwp-alone"), Connect = Wanted && HasFlag("--ftwp-connect"),
            Transpilers = Connect || (Wanted && HasFlag("--ftwp-transpilers"));

        static readonly List<string> results = new List<string>(), errors = new List<string>();
        static int passed, failed;
        static string ResultsFile => Path.Combine(Paths.BepInExRootPath, "FiringTeamWipe-selftest.txt");
        static string SaveFile => Path.Combine(Application.persistentDataPath, SaveName);
        static string BackupsFolder => Path.Combine(Paths.ConfigPath, "FiringTeamWipePatcher-backups");

        static StartOfRound Ship => StartOfRound.Instance;
        static List<UnlockableItem> Unlockables => Ship.unlockablesList.unlockables;

        // ---------------- running the test ----------------

        internal static void Start(MonoBehaviour runner)
        {
            // XP is in LCGeneralSaveData, which every save shares. If this can't be done, the exception stops the test from starting
            var harmony = new Harmony(Plugin.Guid + ".selftest");
            var skip = new HarmonyMethod(typeof(SelfTest), nameof(Skip)) { priority = Priority.First };
            foreach (var (type, method) in new[] { (typeof(HUDManager), "SetPlayerLevel"), (typeof(GameNetworkManager), "SaveLocalPlayerValues") })
                harmony.Patch(AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method), prefix: skip);
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Exception && (text + stack).Contains("FiringTeamWipePatcher")) errors.Add(text + "\n" + stack);
            };
            runner.StartCoroutine(Guard());
            runner.StartCoroutine(Watchdog());
        }

        /// <summary>Test deaths mustn't change the player's real XP.</summary>
        static bool Skip() => false;

        static IEnumerator Watchdog()
        {
            yield return new WaitForSecondsRealtime(1500f);
            Check("finished in time", () => "it took more than 25 minutes");
            Finish();
        }

        /// <summary>Runs the test, and reports an exception as a failure instead of stopping without a result.</summary>
        static IEnumerator Guard()
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(Run());
            while (stack.Count > 0)
            {
                object next;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    next = stack.Peek().Current;
                }
                catch (Exception e) { Check("no exceptions in the test", () => e.ToString()); break; }
                if (next is IEnumerator inner) stack.Push(inner);
                else yield return next;
            }
            Check("no exceptions from this mod", () => errors.Count == 0 ? null : $"{errors.Count}; the first: {errors[0]}");
            Finish();
        }

        static void Check(string name, Func<string> test)
        {
            string problem;
            try { problem = test(); } catch (Exception e) { problem = e.ToString(); }
            if (problem == null) passed++; else failed++;
            results.Add(problem == null ? "pass  " + name : $"FAIL  {name}: {problem}");
            Plugin.Log.LogInfo("[SELFTEST] " + results[results.Count - 1]);
        }

        static void Note(string text) { results.Add("NOTE  " + text); Plugin.Log.LogInfo("[SELFTEST] NOTE " + text); }

        static void Finish()
        {
            string head = failed > 0 ? $"{failed} FAILED, {passed} passed" : passed == 0 ? "1 FAILED: nothing was checked" : $"ALL PASSED ({passed})";
            File.WriteAllLines(ResultsFile, new[] { head + (Control ? " [control: our patches are off]" : Alone ? " [alone]" : "") }.Concat(results));
            if (File.Exists(SaveFile)) File.Delete(SaveFile);
            Application.Quit();
        }

        static IEnumerator Until(Func<bool> ok, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !ok() && Time.realtimeSinceStartup < end;) yield return null;
        }

        static IEnumerator Run()
        {
            PreInitSceneScript pre = null;
            yield return Until(() => (pre = Object.FindObjectOfType<PreInitSceneScript>()) != null, 90f);
            if (pre == null) { Check("launch screen", () => "it never appeared"); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            pre.ChooseLaunchOption(false); // LAN
            MenuManager menu = null;
            yield return Until(() => (menu = Object.FindObjectOfType<MenuManager>()) != null && !menu.isInitScene && GameNetworkManager.Instance != null, 90f);
            yield return new WaitForSecondsRealtime(3f);

            // its own save, never one of the player's
            if (File.Exists(SaveFile)) File.Delete(SaveFile);
            GameNetworkManager.Instance.currentSaveFileName = SaveName;
            GameNetworkManager.Instance.lobbyHostSettings = new HostSettings("Firing and team wipe self-test", false);
            GameNetworkManager.Instance.StartHost();
            yield return Until(() => Ship?.localPlayerController != null && Ship.inShipPhase && TimeOfDay.Instance != null, 120f);
            Check("in the ship as host, on the test save", () => Ship?.localPlayerController == null ? "not in the ship"
                : !Settings.IsHost ? "not the host" : GameNetworkManager.Instance.currentSaveFileName != SaveName ? GameNetworkManager.Instance.currentSaveFileName : null);
            if (failed > 0) yield break;
            yield return new WaitForSecondsRealtime(12f);
            Check("this mod could be set up", () => Safety.Off);

            if (Alone) yield return AloneRun();
            else if (Control) yield return ControlRun();
            else yield return EachInCharge();
        }

        // ---------------- setting things up ----------------

        static List<GrabbableObject> Aboard(string name) => Object.FindObjectsOfType<GrabbableObject>()
            .Where(g => g.IsSpawned && g.itemProperties.itemName == name && (g.isInShipRoom || g.transform.IsChildOf(Ship.elevatorTransform))).ToList();

        static string Counts() => $"{Aboard(ScrapName).Count} scrap, {Aboard(GearName).Count} gear";

        /// <summary>Clears any left over from earlier, then puts 10 of each in the ship. Each piece of scrap is worth 10. The
        /// first few pieces of scrap are old, as if they were already on the ship before this round.</summary>
        static IEnumerator Stock(int old = 0)
        {
            foreach (var item in Aboard(ScrapName).Concat(Aboard(GearName))) item.NetworkObject.Despawn();
            yield return new WaitForSecondsRealtime(1f);
            foreach (string name in new[] { ScrapName, GearName })
            {
                var item = Ship.allItemsList.itemsList.FirstOrDefault(i => i != null && i.itemName == name);
                if (item == null) { Check("find the item " + name, () => "there's no such item"); continue; }
                for (int n = 0; n < 10; n++)
                {
                    var at = Ship.elevatorTransform.position + Ship.elevatorTransform.rotation * new Vector3(-2f + n % 5 * 0.4f, 1f, -6f + n / 5 * 0.3f);
                    var g = Object.Instantiate(item.spawnPrefab, at, Quaternion.identity, Ship.elevatorTransform).GetComponent<GrabbableObject>();
                    g.fallTime = 0f;
                    g.isInShipRoom = g.isInElevator = true;
                    g.NetworkObject.Spawn();
                    if (!item.isScrap) continue;
                    g.SetScrapValue(10);
                    g.scrapPersistedThroughRounds = n < old;
                }
            }
            yield return new WaitForSecondsRealtime(3f);
            Check("set up: 10 scrap and 10 gear in the ship, of the right kinds", () => Counts() != "10 scrap, 10 gear" ? Counts()
                : !Aboard(ScrapName)[0].itemProperties.isScrap || Aboard(GearName)[0].itemProperties.isScrap ? "they're the wrong kinds"
                : Aboard(ScrapName).Count(g => g.scrapPersistedThroughRounds) != old ? $"{Aboard(ScrapName).Count(g => g.scrapPersistedThroughRounds)} pieces are old, not {old}" : null);
        }

        static void FullDeadline()
        {
            TimeOfDay.Instance.timeUntilDeadline = TimeOfDay.Instance.totalTime * TimeOfDay.Instance.quotaVariables.deadlineDaysAmount;
            TimeOfDay.Instance.UpdateProfitQuotaCurrentTime();
        }

        /// <summary>Lands, then kills the only player, and lets the game do the rest.</summary>
        static IEnumerator EveryoneDies(string what)
        {
            FullDeadline(); // so the days that pass don't get the crew fired
            int moon = Array.FindIndex(Ship.levels, l => l.sceneName == "Level1Experimentation");
            if (Ship.currentLevelID != moon)
            {
                Ship.ChangeLevelServerRpc(moon, Object.FindObjectOfType<Terminal>().groupCredits);
                yield return new WaitForSecondsRealtime(12f);
            }
            Ship.currentLevel.currentWeather = LevelWeatherType.None;
            Ship.StartGameServerRpc();
            yield return Until(() => Ship.shipHasLanded, 180f);
            Check(what + ": landed", () => Ship.shipHasLanded ? null : "it didn't land");
            yield return new WaitForSecondsRealtime(4f);
            string before = Counts();
            bool died = false;
            Ship.allowLocalPlayerDeath = true;
            Ship.localPlayerController.KillPlayer(Vector3.zero);
            yield return Until(() => died = Ship.allPlayersDead, 10f);
            Check(what + ": everyone really died", () => died ? null : "the game doesn't think so");
            yield return Until(() => Ship.inShipPhase && !Ship.localPlayerController.isPlayerDead, 180f);
            yield return new WaitForSecondsRealtime(12f);
            Check(what + ": the round finished, and the player is alive in orbit", () => Ship.inShipPhase && !Ship.localPlayerController.isPlayerDead ? null : "no");
            Note($"{what}: {before} before, {Counts()} after");
        }

        static IEnumerator GetFired(string what)
        {
            FullDeadline();
            string before = Counts();
            Ship.ManuallyEjectPlayersServerRpc();
            yield return new WaitForSecondsRealtime(3f);
            Check(what + ": being fired has started", () => Ship.firingPlayersCutsceneRunning ? null : "it hasn't");
            if (!Control && !Alone)
                Check(what + ": who's in charge can't be changed now", () => Ask("in charge|" + When.Fired, "anything") == "You can't change these right now." ? null : "it can");
            yield return Until(() => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase, 120f);
            yield return new WaitForSecondsRealtime(12f);
            Check(what + ": it's over, and the quotas are reset", () => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase && TimeOfDay.Instance.timesFulfilledQuota == 0 ? null : "no");
            Note($"{what}: {before} before, {Counts()} after");
        }

        static int Find(string name) => Unlockables.FindIndex(u => u.unlockableName == name);

        static int Copies(int id) => Unlockables[id].unlockableType == 0
            ? Object.FindObjectsOfType<UnlockableSuit>().Count(s => s.syncedSuitID.Value == id)
            : Object.FindObjectsOfType<PlaceableShipObject>().Count(p => p.unlockableID == id && p.parentObject != null);

        static IEnumerator Buy(int id)
        {
            if (Copies(id) == 0)
            {
                var terminal = Object.FindObjectOfType<Terminal>();
                terminal.groupCredits = Mathf.Max(terminal.groupCredits, 5000);
                Ship.BuyShipUnlockableServerRpc(id, terminal.groupCredits - 1);
                yield return new WaitForSecondsRealtime(4f);
            }
            Check($"set up: one {Unlockables[id].unlockableName}, unlocked", () => Copies(id) == 1 && Unlockables[id].hasBeenUnlockedByPlayer ? null
                : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}");
        }

        /// <summary>Uses the same code as the terminal. Returns the answer the player would see.</summary>
        static string Ask(string id, string value) => Options.Change(NetworkManager.ServerClientId, new Ask { Id = id, Value = value });

        static bool PatchesOn(Decider d) => d.Methods.All(m => Deciders.PatchesOn(m).Any(p => p.patch.owner == d.Owner));
        static bool AnyPatchOn(Decider d) => d.Methods.Any(m => Deciders.PatchesOn(m).Any(p => p.patch.owner == d.Owner));

        const string InsuranceId = "com.github.WhiteSpike.ScrapInsurance";

        static object Insurance(string method) => BepInEx.Bootstrap.Chainloader.PluginInfos[InsuranceId].Instance.GetType().Assembly
            .GetType("ScrapInsurance.Misc.ScrapInsuranceBehaviour", true).GetMethod(method).Invoke(null, null);

        static bool Insured() => (bool)Insurance("GetScrapInsuranceStatus");

        // ---------------- the tests ----------------

        /// <summary>It has to do nothing by itself.</summary>
        static IEnumerator AloneRun()
        {
            Check("alone: no mods that can be in charge, and nothing switched off", () =>
                Deciders.All.Any(Deciders.Installed) ? "found " + Deciders.All.First(Deciders.Installed).Name : Deciders.SwitchedOff.Any() ? "patches are off" : null);
            Check("alone: none of our patches are on the methods that decide what's lost", () =>
            {
                var ours = new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.ResetShip, Deciders.FiredSequence, Deciders.SavedValues, Deciders.Unlockables, Deciders.DeleteKey }
                    .Where(m => Deciders.PatchesOn(m).Any(p => p.patch.owner.StartsWith(Plugin.Guid))).Select(m => m.Name).ToList();
                return ours.Count == 0 ? null : string.Join(", ", ours);
            });
            Check("alone: no warnings, no settings in the menu, and no backup folder", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings)
                : Options.ForMenu().Count > 0 ? string.Join("; ", Options.ForMenu().Select(o => o.Section + ": " + o.Label)) : Directory.Exists(BackupsFolder) ? "there's a backup folder" : null);
            yield return Stock(5);
            yield return EveryoneDies("alone, everyone dies");
            Check("alone: a team death loses all the scrap and keeps the gear, as in the normal game", () => Counts() == "0 scrap, 10 gear" ? null : Counts());
            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            yield return Buy(tv);
            yield return Buy(suit);
            yield return Stock();
            yield return GetFired("alone, fired");
            Check("alone: being fired loses everything, as in the normal game", () => Counts() == "0 scrap, 0 gear" && Copies(tv) == 0 && Copies(suit) == 0 ? null
                : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits");
        }

        static IEnumerator ControlRun()
        {
            foreach (var d in Deciders.All.Where(Deciders.Installed)) Note($"installed: {d.Name} ({d.When}), all its patches are there: {PatchesOn(d)}");
            yield return Stock(5);
            yield return EveryoneDies("control, everyone dies");
            int tv = Find("Television"), suit = Find("Hazard suit");
            if (tv >= 0) yield return Buy(tv);
            if (suit >= 0) yield return Buy(suit);
            yield return Stock();
            yield return GetFired("control, fired");
            if (tv >= 0 && suit >= 0) Note($"control, fired: {Copies(tv)} televisions and {Copies(suit)} hazard suits left");
            Note("the normal game leaves 0 scrap and 10 gear after a team death, and nothing after being fired. Anything else is another mod's doing");
        }

        static IEnumerator EachInCharge()
        {
            foreach (var d in Deciders.All) Note($"{d.When}: {d.Name}: {(Deciders.Supported(d) ? "can be in charge" : Deciders.Installed(d) ? "installed, but can't be in charge" : "not installed")}");
            foreach (string w in Support.Warnings) Note("warning: " + w);
            Check("nothing failed to switch at the start", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: before anyone picks, the first mod on the list is in charge", () =>
                {
                    var mods = Deciders.For(when);
                    return mods.Count < 2 ? $"only {mods.Count} can be in charge, so this doesn't test anything" : OnlyThisIsOn(mods[0]);
                });
            Check("there's no backup folder, because no settings have changed", () => Directory.Exists(BackupsFolder) ? "there is one" : null);
            foreach (var f in OtherMods.Find()) Note($"found: {f.Mod.Metadata.Name}: {f.Entry.Definition.Key} = {f.Entry.GetSerializedValue()}");

            var died = Deciders.For(When.EveryoneDied).ToList();
            if (Transpilers)
            {
                bool insurance = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.github.WhiteSpike.ScrapInsurance");
                Check(Connect ? "Scrap Insurance is installed" : "Scrap Insurance isn't installed", () => insurance == Connect ? null : "that's wrong, so this doesn't test anything");
                died = died.Where(d => d.Owner == "LCNoPropsLost" || d.Owner == "butterystancakes.lethalcompany.safesoloscrap").ToList();
                Check("both mods are here to test", () => died.Count == 2 ? null : string.Join(", ", died.Select(d => d.Name)));
            }
            foreach (var d in died)
            {
                PutInCharge(d);
                if (d.Owner == "LethalCompany.MrHydralisk.SaveOurLoot")
                {
                    // also shows that a setting changed in the lobby is used straight away. Its rolls can't change these results
                    foreach (string each in new[] { "0", "1" })
                    {
                        SetOther("MrHydralisk.SaveOurLoot", "SaveAllChance", "0");
                        SetOther("MrHydralisk.SaveOurLoot", "SaveEachChance", each);
                        yield return Stock(5);
                        yield return EveryoneDies($"{d.Name}, SaveEachChance {each}");
                        Check($"{d.Name} in charge, with SaveEachChance changed to {each} in this lobby", () => Counts() == (each == "0" ? "0 scrap, 10 gear" : "10 scrap, 10 gear") ? null : Counts());
                    }
                    continue;
                }
                if (Connect)
                {
                    Check($"{d.Name}: its transpiler runs before Scrap Insurance's", () => Connections.RunsFirst(d.Owner, InsuranceId) ? null : "it doesn't");
                    Check($"{d.Name}: insurance isn't on", () => Insured() ? "it is" : null);
                }
                yield return Stock(5);
                yield return EveryoneDies(d.Name);
                Check($"{d.Name} in charge: its own rule decided what was left", () =>
                {
                    int scrap = Aboard(ScrapName).Count, gear = Aboard(GearName).Count;
                    switch (d.Owner)
                    {
                        case "ascendtv.lethal.ScrapLossBalancer": // 12.5% of 100 by default, taking whole items worth 10
                            return (scrap == 8 || scrap == 9) && gear == 10 ? null : Counts();
                        case "butterystancakes.lethalcompany.safesoloscrap": // keeps only the old scrap
                            return scrap == 5 && Aboard(ScrapName).All(g => g.scrapPersistedThroughRounds) && gear == 10 ? null : Counts();
                        case "PreventLoosingScrap": // loses it all by default
                        case "mom.llama.enhancer":
                            return scrap == 0 && gear == 10 ? null : Counts();
                        default:
                            return scrap == 10 && gear == 10 ? null : Counts();
                    }
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
                if (!Connect) continue;
                // Safe Solo Scrap would only save 5, so all 10 can only be saved by the insurance
                yield return Stock(5);
                Check($"{d.Name}: insurance turns on, as if it had been bought", () => { Insurance("TurnOnScrapInsurance"); return Insured() ? null : "it didn't"; });
                yield return EveryoneDies(d.Name + ", insured");
                Check($"{d.Name} in charge, insured: all the scrap is saved", () => Counts() == "10 scrap, 10 gear" ? null : Counts());
                Check($"{d.Name}: the insurance was used up", () => Insured() ? "it's still on" : null);
            }

            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            foreach (var d in Transpilers ? new List<Decider>() : Deciders.For(When.Fired).ToList())
            {
                PutInCharge(d);
                yield return Buy(tv);
                yield return Buy(suit);
                yield return Stock();
                yield return GetFired(d.Name);
                yield return new WaitForSecondsRealtime(6f); // these can buy things back a few seconds later
                Note($"{d.Name}: {Copies(tv)} televisions, {Copies(suit)} hazard suits");
                Check($"{d.Name} in charge: its own rule decided what was left, with nothing doubled", () =>
                {
                    // PixL's skips the part that removes items too. KeepUnlocks only keeps suits by default
                    string items = d.Owner == "PixL.KeepFurniture" ? "10 scrap, 10 gear" : "0 scrap, 0 gear";
                    int tvs = d.Owner == "butterystancakes.lethalcompany.keepunlocks" ? 0 : 1;
                    return Counts() == items && Copies(tv) == tvs && Copies(suit) == 1 ? null
                        : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits; expected {items}, {tvs}, 1";
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
            }

            // turned off and on again, in the same lobby
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // only for this run
            Settings.Enabled.Value = false;
            Check("turning it off puts every patch back", () => Deciders.SwitchedOff.Any() ? "some are still off"
                : Deciders.All.Where(Deciders.Supported).FirstOrDefault(d => !PatchesOn(d))?.Name);
            Check("and they're all in their original order", PatchOrder.Difference);
            if (Connect) Check("turning it off undoes both connections", () => new[] { "LCNoPropsLost", "butterystancakes.lethalcompany.safesoloscrap" }
                .FirstOrDefault(o => Connections.RunsFirst(o, InsuranceId)));
            Settings.Enabled.Value = true;
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: turning it on again leaves only the mod in charge on", () => OnlyThisIsOn(Deciders.InCharge(when)));
            Check("nothing failed to switch during the test", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        /// <summary>Checks Harmony's own list of patches, not just our record of them.</summary>
        static string OnlyThisIsOn(Decider chosen)
        {
            if (chosen == null) return "no mod is in charge";
            if (Deciders.InCharge(chosen.When) != chosen) return $"{Deciders.InCharge(chosen.When)?.Name} is in charge";
            if (!PatchesOn(chosen)) return $"some of {chosen.Name}'s patches are off";
            var others = Deciders.For(chosen.When).Where(d => d != chosen && AnyPatchOn(d)).Select(d => d.Name).ToList();
            return others.Count == 0 ? null : "also on: " + string.Join(", ", others);
        }

        static void PutInCharge(Decider d)
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // who's in charge isn't kept for the next run
            Check($"put {d.Name} in charge, in this lobby", () =>
            {
                string answer = Ask("in charge|" + d.When, d.Name);
                return answer == $"{d.Name} is now in charge." ? null : answer;
            });
            Check($"{d.Name}: it's the only one on", () => OnlyThisIsOn(d));
        }

        static void SetOther(string guid, string key, string value) => Check($"change {key} to {value} in this lobby", () =>
        {
            var found = OtherMods.Find().FirstOrDefault(f => f.Mod.Metadata.GUID == guid && f.Entry.Definition.Key == key);
            if (found == null) return "it wasn't found";
            string before = found.Entry.GetSerializedValue(), answer = Ask("setting|" + found.Id, value), now = found.Entry.GetSerializedValue();
            if (now != value) return $"it's {now}. The answer was: {answer}";
            return before == value || OtherMods.Originals().ContainsKey(found.Id) ? null : "it wasn't backed up";
        });
    }
}
