using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SeverancePackage
{
    internal class Runner : MonoBehaviour { }

    /// <summary>The automated game test (--severance-selftest). It hosts a LAN lobby on its own save, then checks what's
    /// really left after team deaths and being fired. With --severance-control too, none of our patches are used, to show
    /// what the other mods do by themselves. It quits when it's done.</summary>
    internal static class SelfTest
    {
        const string SaveName = "SeveranceSelfTest";
        const string ScrapName = "Metal sheet", GearName = "Shovel";

        static bool HasFlag(string flag) => Environment.GetCommandLineArgs().Contains(flag);
        internal static bool Wanted => HasFlag("--severance-selftest");
        internal static bool Control => Wanted && HasFlag("--severance-control");

        static readonly List<string> results = new List<string>(), errors = new List<string>();
        static int passed, failed;
        static string ResultsFile => Path.Combine(Paths.BepInExRootPath, "Severance-selftest.txt");
        static string SaveFile => Path.Combine(Application.persistentDataPath, SaveName);

        static StartOfRound Ship => StartOfRound.Instance;
        static List<UnlockableItem> Unlockables => Ship.unlockablesList.unlockables;

        internal static void Start()
        {
            // in the control run too. If this can't be done, the exception stops the test from starting
            var harmony = new HarmonyLib.Harmony(Plugin.Guid + ".selftest");
            var skip = new HarmonyLib.HarmonyMethod(typeof(SelfTest), nameof(Skip)) { priority = HarmonyLib.Priority.First };
            foreach (var (type, method) in new[] { (typeof(HUDManager), "SetPlayerLevel"), (typeof(GameNetworkManager), "SaveLocalPlayerValues") })
                harmony.Patch(HarmonyLib.AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method), prefix: skip);

            var go = new GameObject("SeverancePackage.SelfTest") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            var runner = go.AddComponent<Runner>();
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Exception && (text + stack).Contains("SeverancePackage")) errors.Add(text + "\n" + stack);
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
            Check("no Severance Package exceptions in the log", () => errors.Count == 0 ? null : $"{errors.Count}; the first: {errors[0]}");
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
            File.WriteAllLines(ResultsFile, new[] { head + (Control ? " [control: our patches are off]" : "") }.Concat(results));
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
            GameNetworkManager.Instance.lobbyHostSettings = new HostSettings("Severance self-test", false);
            GameNetworkManager.Instance.StartHost();
            yield return Until(() => Ship?.localPlayerController != null && Ship.inShipPhase && TimeOfDay.Instance != null, 120f);
            Check("in the ship as host, on the test save", () => Ship?.localPlayerController == null ? "not in the ship"
                : !Rules.IsHost ? "not the host" : GameNetworkManager.Instance.currentSaveFileName != SaveName ? GameNetworkManager.Instance.currentSaveFileName : null);
            if (failed > 0) yield break;
            yield return new WaitForSecondsRealtime(10f);
            Note("mods that rewrite or can skip the same game code, and aren't on our lists: "
                + string.Join(", ", Conflicts.NotKnown().Select(n => n.owner + " (" + n.method + ")")));

            if (Control) yield return ControlRun();
            else yield return RulesRun();
        }

        // ---------------- setting things up ----------------

        static List<GrabbableObject> Aboard(string name) => Object.FindObjectsOfType<GrabbableObject>()
            .Where(g => g.IsSpawned && g.itemProperties.itemName == name && (g.isInShipRoom || g.transform.IsChildOf(Ship.elevatorTransform))).ToList();

        static string Counts() => $"{Aboard(ScrapName).Count} scrap, {Aboard(GearName).Count} gear";

        /// <summary>Clears any left over from earlier, then puts this many of each in the ship.</summary>
        static IEnumerator Stock(int each)
        {
            foreach (var old in Aboard(ScrapName).Concat(Aboard(GearName))) old.NetworkObject.Despawn();
            yield return new WaitForSecondsRealtime(1f);
            foreach (string name in new[] { ScrapName, GearName })
            {
                var item = Ship.allItemsList.itemsList.FirstOrDefault(i => i != null && i.itemName == name);
                if (item == null) { Check("find the item " + name, () => "there's no such item"); continue; }
                for (int n = 0; n < each; n++)
                {
                    var at = Ship.elevatorTransform.position + Ship.elevatorTransform.rotation * new Vector3(-2f + n % 8 * 0.4f, 1f, -6f + n / 8 * 0.3f);
                    var g = Object.Instantiate(item.spawnPrefab, at, Quaternion.identity, Ship.elevatorTransform).GetComponent<GrabbableObject>();
                    g.fallTime = 0f;
                    g.isInShipRoom = g.isInElevator = true;
                    g.NetworkObject.Spawn();
                    if (item.isScrap) g.SetScrapValue(10);
                }
            }
            yield return new WaitForSecondsRealtime(3f);
            Check($"set up: {each} scrap and {each} gear in the ship, of the right kinds", () =>
                Aboard(ScrapName).Count != each || Aboard(GearName).Count != each ? Counts()
                : !Aboard(ScrapName)[0].itemProperties.isScrap || Aboard(GearName)[0].itemProperties.isScrap ? "they're the wrong kinds" : null);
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
            Check(what + ": back in orbit, and alive", () => Ship.inShipPhase && !Ship.localPlayerController.isPlayerDead ? null : "no");
            Note($"{what}: {before} before, {Counts()} after");
        }

        static IEnumerator GetFired(string what)
        {
            FullDeadline();
            string before = Counts();
            Ship.ManuallyEjectPlayersServerRpc();
            yield return new WaitForSecondsRealtime(3f);
            Check(what + ": being fired has started", () => Ship.firingPlayersCutsceneRunning ? null : "it hasn't");
            Check(what + ": the rules can't be changed now", () => Control ? null
                : Set(true, Kind.Scrap, Rules.Chance(true, Kind.Scrap).Value.ToString()) == "You can't change these right now." ? null : "they can");
            yield return Until(() => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase, 120f);
            yield return new WaitForSecondsRealtime(10f);
            Check(what + ": it's over, and the quotas are reset", () => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase && TimeOfDay.Instance.timesFulfilledQuota == 0 ? null : "no");
            Note($"{what}: {before} before, {Counts()} after");
        }

        static IEnumerator Buy(int id)
        {
            if (Ship.SpawnedShipUnlockables.ContainsKey(id)) yield break;
            var terminal = Object.FindObjectOfType<Terminal>();
            terminal.groupCredits = Mathf.Max(terminal.groupCredits, 5000);
            Ship.BuyShipUnlockableServerRpc(id, terminal.groupCredits - 1);
            yield return new WaitForSecondsRealtime(3f);
        }

        static List<PlaceableShipObject> Copies(int id) => Object.FindObjectsOfType<PlaceableShipObject>().Where(p => p.unlockableID == id && p.parentObject != null).ToList();

        /// <summary>Changes a rule through the same code as the terminal. Returns the answer the player would see.</summary>
        static string Set(bool fired, Kind kind, string value) =>
            Options.Change(NetworkManager.ServerClientId, new Ask { Id = "own|" + Rules.Chance(fired, kind).Definition.Section + "|" + kind + "LossChance", Value = value });

        static void Change(bool fired, string scrap, string gear)
        {
            Check($"change the rules in this lobby: {(fired ? "fired" : "everyone dies")}, scrap {scrap}%, gear {gear}%", () =>
            {
                string a = Set(fired, Kind.Scrap, scrap), b = Set(fired, Kind.Gear, gear);
                return a == "Changed." && b == "Changed." ? null : a + " / " + b;
            });
        }

        // ---------------- the tests ----------------

        /// <summary>Our patches are off. This only notes what happens, for comparing with the other run.</summary>
        static IEnumerator ControlRun()
        {
            yield return Stock(10);
            yield return EveryoneDies("control, everyone dies");
            Note("the normal game would leave 0 scrap and 10 gear. Anything else is another mod's doing");
            yield return Stock(10);
            yield return GetFired("control, fired");
            Note("the normal game would leave 0 of both");
        }

        static IEnumerator RulesRun()
        {
            Rules.Fine.ConfigFile.SaveOnConfigSet = false; // rule changes here aren't kept for the next launch
            Check("everything is kept by default", () =>
                Enum.GetValues(typeof(Kind)).Cast<Kind>().All(k => (int)Rules.Chance(false, k).DefaultValue == 0 && (int)Rules.Chance(true, k).DefaultValue == 0) ? null : "it isn't");
            Note("patches switched off in: " + string.Join(", ", Conflicts.SwitchedOff));

            // Run 2 (2026-11-30) passed even though no settings had changed and two patches couldn't be switched off
            var known = new[] { ("butterystancakes.lethalcompany.keepunlocks", "ResetSavedGameValues"), ("PersistentPurchases", "ResetSavedGameValues") };
            foreach (var (owner, method) in Conflicts.Failed) Note($"couldn't switch off: {owner} on {method}");
            Check("nothing failed to switch off, except the two patches PersistentPurchases is known to block", () =>
            {
                bool broken = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("PersistentPurchases");
                var others = Conflicts.Failed.Where(f => !broken || !known.Contains(f)).ToList();
                return others.Count == 0 ? null : string.Join(", ", others);
            });
            var installed = OtherMods.Known.Where(k => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(k.Guid)).ToList();
            Check("settings to check in all 6 supported mods", () => installed.Select(k => k.Guid).Distinct().Count() == 6 ? null
                : string.Join(", ", installed.Select(k => k.Guid).Distinct()));
            foreach (var k in installed)
                Check($"{k.Id} is {k.Default}", () => { var e = OtherMods.Find(k); return e == null ? "it wasn't found" : e.GetSerializedValue() == k.Default ? null : "it's " + e.GetSerializedValue(); });
            Check("the settings that changed were backed up first", () =>
            {
                var saved = OtherMods.Originals();
                var missing = installed.Where(k => OtherMods.Find(k) is var e && e != null && !Equals(e.BoxedValue, e.DefaultValue) && !saved.ContainsKey(k.Id)).ToList();
                return saved.Count == 0 ? "nothing was backed up" : missing.Count > 0 ? string.Join(", ", missing.Select(k => k.Id)) : null;
            });
            foreach (var s in OtherMods.Originals()) Note($"backed up: {s.Key} was {s.Value}");
            var found = OtherMods.Discover();
            foreach (var (mod, entry) in found) Note($"found by its wording: {mod.Metadata.Name}: {entry.Definition.Key} = {entry.GetSerializedValue()}");
            Check("it finds other mods' settings, such as KeepUnlocks' or LethalWashing's", () => found.Count > 0 ? null : "none");
            Check("the menu shows Company R&D's and LGU's settings", () =>
            {
                var labels = Options.ForMenu().Where(o => o.Section == Options.Others).Select(o => o.Label).ToList();
                return labels.Any(l => l.StartsWith("Company R&D")) && labels.Any(l => l.StartsWith("Lategame")) ? null : string.Join(", ", labels);
            });

            // ---- everyone dies
            Change(false, "0", "0");
            yield return Stock(10);
            yield return EveryoneDies("0%");
            Check("everyone dies, 0%: all kept", () => Counts() == "10 scrap, 10 gear" ? null : Counts());

            Change(false, "100", "100");
            yield return Stock(10);
            yield return EveryoneDies("100%");
            Check("everyone dies, 100%, changed in this lobby: all lost", () => Counts() == "0 scrap, 0 gear" ? null : Counts());

            Change(false, "0", "100");
            yield return Stock(10);
            yield return EveryoneDies("scrap 0%, gear 100%");
            Check("everyone dies: scrap and gear follow their own chances", () => Counts() == "10 scrap, 0 gear" ? null : Counts());

            // with 40 of each, there's less than a 1 in a million chance of 4 or fewer, or 36 or more, if the rolls are fair
            Change(false, "50", "50");
            yield return Stock(40);
            yield return EveryoneDies("50%");
            Check("everyone dies, 50%: some of each are lost", () =>
            {
                int s = Aboard(ScrapName).Count, g = Aboard(GearName).Count;
                return s > 4 && s < 36 && g > 4 && g < 36 ? null : Counts();
            });

            // ---- turning ChangeOtherMods off and on, in the same lobby
            var off = Conflicts.SwitchedOff;
            Rules.ChangeOtherMods.Value = false;
            Check("turning ChangeOtherMods off puts the patches back", () => Conflicts.SwitchedOff.Count == 0 ? null : string.Join(", ", Conflicts.SwitchedOff));
            Rules.ChangeOtherMods.Value = true;
            Check("turning it on again switches off the same ones", () => Conflicts.SwitchedOff.OrderBy(o => o).SequenceEqual(off.OrderBy(o => o)) ? null
                : $"before: {string.Join(", ", off)}; now: {string.Join(", ", Conflicts.SwitchedOff)}");

            // ---- fired, keeping everything
            int tv = Unlockables.FindIndex(u => u.unlockableName == "Television");
            Check("find the television", () => tv >= 0 ? null : "there isn't one");
            if (tv < 0) yield break;
            yield return Buy(tv);
            Check("bought one television", () => Copies(tv).Count == 1 && Ship.SpawnedShipUnlockables.ContainsKey(tv) ? null : $"there are {Copies(tv).Count}");
            int colliders = Copies(tv).Sum(p => p.parentObject.GetComponentsInChildren<Collider>().Count(c => c.enabled));
            Check("the television has colliders to check", () => colliders > 0 ? null : "none are on");
            Change(true, "0", "0");
            yield return Stock(10);
            yield return GetFired("fired, 0%");
            Check("fired, 0%: all the scrap and gear is kept", () => Counts() == "10 scrap, 10 gear" ? null : Counts());
            Check("fired, 0%: still exactly one television, and it's unlocked", () =>
                Copies(tv).Count == 1 && Ship.SpawnedShipUnlockables.ContainsKey(tv) && Unlockables[tv].hasBeenUnlockedByPlayer && !Unlockables[tv].alreadyUnlocked ? null
                : $"{Copies(tv).Count} of them, listed {Ship.SpawnedShipUnlockables.ContainsKey(tv)}, unlocked {Unlockables[tv].hasBeenUnlockedByPlayer}, always unlocked {Unlockables[tv].alreadyUnlocked}");
            Check("fired, 0%: the television's colliders are back on", () =>
            {
                int now = Copies(tv).Sum(p => p.parentObject.GetComponentsInChildren<Collider>().Count(c => c.enabled));
                return now == colliders ? null : $"{now} are on, and it was {colliders}";
            });

            // ---- fired, losing everything, changed in the same lobby
            Change(true, "100", "100");
            Check("change furniture to 100% in this lobby", () => { string a = Set(true, Kind.Decor, "100"); return a == "Changed." ? null : a; });
            yield return Stock(10);
            yield return GetFired("fired, 100%");
            Check("fired, 100%: all the scrap and gear is lost", () => Counts() == "0 scrap, 0 gear" ? null : Counts());
            Check("fired, 100%: the television is lost", () => Copies(tv).Count == 0 && !Ship.SpawnedShipUnlockables.ContainsKey(tv) && !Unlockables[tv].hasBeenUnlockedByPlayer ? null
                : $"{Copies(tv).Count} of them, listed {Ship.SpawnedShipUnlockables.ContainsKey(tv)}, unlocked {Unlockables[tv].hasBeenUnlockedByPlayer}");
        }
    }
}
