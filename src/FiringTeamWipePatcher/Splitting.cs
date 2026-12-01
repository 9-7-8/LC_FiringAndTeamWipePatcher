using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FiringTeamWipePatcher
{
    /// <summary>KeepFurniture (PixL) skips the game's whole reset when you're fired, so it keeps furniture, suits, ship upgrades,
    /// scrap and gear together. This lets scrap and gear be chosen separately, while another mod, or the normal game, decides
    /// the rest. It has no rules of its own: things are only kept the way KeepFurniture keeps them, so it has to be installed, or
    /// lost the way the normal game loses them. Its patches are only on while something is chosen separately.</summary>
    internal static class Splitting
    {
        const string Owner = "PixL.KeepFurniture", Version = "1.0.0.0", HarmonyId = Plugin.Guid + ".split";
        internal const string Scrap = "fired.scrap", Gear = "fired.gear", Kept = "kept", Lost = "lost";

        static readonly MethodBase Despawn = AccessTools.Method(typeof(NetworkObject), nameof(NetworkObject.Despawn), new[] { typeof(bool) });

        /// <summary>For guests: whether scrap and gear on lost furniture have to be moved off it. Null if neither does.</summary>
        internal static bool[] FromHost;

        static bool failed;

        /// <summary>The game is resetting the ship, and what was chosen separately hasn't been changed.</summary>
        static bool resetting;

        static Decider KeepFurniture => Deciders.All.First(d => d.Owner == Owner);

        static bool KeepFurnitureIsOn => Deciders.On(When.Fired).Contains(KeepFurniture);

        /// <summary>Only with the version whose code we've read. It doesn't have to be the one deciding.</summary>
        internal static bool CanWork => Settings.Enabled.Value && !failed && Deciders.Supported(KeepFurniture)
            && Deciders.PluginOf(KeepFurniture)?.Metadata.Version.ToString() == Version;

        /// <summary>What's chosen separately (line, choice), or nothing if it can't work.</summary>
        internal static Dictionary<string, string> Chosen(When when)
        {
            var chosen = new Dictionary<string, string>();
            if (when != When.Fired || !CanWork) return chosen;
            foreach (string part in Settings.Separately.Value.Split(','))
            {
                var pair = part.Split('=').Select(p => p.Trim()).ToArray();
                if (pair.Length == 2 && (pair[0] == Scrap || pair[0] == Gear) && (pair[1] == Kept || pair[1] == Lost)) chosen[pair[0]] = pair[1];
            }
            return chosen;
        }

        internal static string Write(Dictionary<string, string> chosen) => string.Join(",", chosen.OrderBy(c => c.Key).Select(c => c.Key + "=" + c.Value));

        /// <summary>Checks Harmony's own list, not just our record of it.</summary>
        internal static bool IsOn => IsOurs(Deciders.Furniture, i => i.Prefixes) && IsOurs(Deciders.Furniture, i => i.Postfixes)
            && IsOurs(Deciders.Furniture, i => i.Finalizers) && IsOurs(Despawn, i => i.Prefixes);

        static bool IsOurs(MethodBase method, Func<Patches, IEnumerable<Patch>> kind) => Harmony.GetPatchInfo(method) is Patches info && kind(info).Any(p => p.owner == HarmonyId);

        static bool AnyOn => IsOurs(Deciders.Furniture, i => i.Prefixes.Concat(i.Postfixes).Concat(i.Finalizers)) || IsOurs(Despawn, i => i.Prefixes);

        static HarmonyMethod Ours(string name, int priority = Priority.Normal) => new HarmonyMethod(typeof(Splitting), name) { priority = priority };

        /// <summary>It's fine to call this more than once.</summary>
        internal static void Apply(bool on)
        {
            bool needed = on && Chosen(When.Fired).Count > 0;
            if (needed ? IsOn : !AnyOn) return;
            var harmony = new Harmony(HarmonyId);
            try
            {
                if (needed)
                {
                    harmony.Patch(Despawn, prefix: Ours(nameof(BeforeDespawn)));
                    harmony.Patch(Deciders.Furniture, prefix: Ours(nameof(BeforeReset), Priority.First), postfix: Ours(nameof(AfterReset), Priority.Last), finalizer: Ours(nameof(Done)));
                }
                else harmony.UnpatchSelf();
                Plugin.Log.LogInfo(needed ? $"When you're fired, these are chosen separately: {Settings.Separately.Value}" : "When you're fired, nothing is chosen separately now");
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError($"Couldn't change how scrap and gear are chosen separately: {e}");
                Support.Warn("Couldn't change how scrap and gear are chosen separately when you're fired, so those choices might not work. Restart the game, and check the log.");
                if (!needed) return;
                try { harmony.UnpatchSelf(); }
                catch (Exception e2) { Plugin.Log.LogError($"Some of its patches couldn't be taken out again: {e2}"); }
            }
        }

        static bool Keeps(string line) => Chosen(When.Fired).TryGetValue(line, out string choice) ? choice == Kept : KeepFurnitureIsOn;

        // the self-test makes this fail on purpose, so it can't be built into BeforeDespawn
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Keeps(GrabbableObject item) => item.itemProperties != null && Keeps(item.itemProperties.isScrap ? Scrap : Gear);

        // ---------------- the reset. Only the host removes items ----------------

        static void BeforeReset(StartOfRound __instance, bool despawnProps)
        {
            // an error here leaves this off, so the mods and the game do what they normally would
            resetting = false;
            Safety.Try("starting the ship's reset", () => resetting = despawnProps && __instance.IsServer && __instance.firingPlayersCutsceneRunning);
        }

        /// <summary>If KeepFurniture skipped the reset, the game hasn't removed any items. So if one kind should be lost, this
        /// uses the game's own code to remove it. BeforeDespawn protects the other kind.</summary>
        static void AfterReset()
        {
            if (resetting) Safety.Try("removing what's lost", () =>
            {
                if (KeepFurnitureIsOn && (!Keeps(Scrap) || !Keeps(Gear))) RoundManager.Instance.DespawnPropsAtEndOfRound(despawnAllItems: true);
            });
        }

        static void Done() => resetting = false;

        /// <summary>While the ship is being reset, stops a kept item from being removed. True lets the game remove it. If there's an
        /// error, it's kept, because losing something that should have been kept is worse. Anything that isn't an item is always removed.</summary>
        static bool BeforeDespawn(NetworkObject __instance)
        {
            if (!resetting || !__instance.TryGetComponent(out GrabbableObject item)) return true;
            try { return item.deactivated || !Keeps(item); }
            catch (Exception e)
            {
                Safety.Failed("deciding whether to keep an item", e);
                return false;
            }
        }

        // ---------------- items on furniture. This runs on everyone's game ----------------

        /// <summary>Host only. What guests need to know (see FromHost).</summary>
        internal static bool[] ToMove
        {
            get
            {
                if (Chosen(When.Fired).Count == 0 || !IsOn || KeepFurnitureIsOn) return null;
                var kept = new[] { Keeps(Scrap), Keeps(Gear) };
                return kept.Any(k => k) ? kept : null;
            }
        }

        /// <summary>Items on furniture are its children in Unity, so they'd be destroyed along with it. This moves kept ones to the
        /// floor just as the furniture starts being pulled out, which happens at the same point on everyone's game. Players have
        /// dropped everything by then, and the furniture isn't removed for another 8 seconds. It doesn't use any patches.</summary>
        internal static IEnumerator Watch()
        {
            bool before = false;
            while (true)
            {
                yield return null;
                var ship = StartOfRound.Instance;
                bool now = ship != null && ship.suckingFurnitureOutOfShip;
                if (now && !before) Safety.Try("moving items off furniture", () =>
                {
                    var kept = Settings.IsHost ? ToMove : FromHost;
                    if (kept != null && kept.Length == 2) MoveItems(ship, kept[0], kept[1]);
                });
                before = now;
            }
        }

        static void MoveItems(StartOfRound ship, bool scrap, bool gear)
        {
            foreach (var placed in Object.FindObjectsOfType<PlaceableShipObject>())
            {
                if (placed.parentObject == null || placed.unlockableID < 0 || placed.unlockableID >= ship.unlockablesList.unlockables.Count) continue;
                // the same furniture that the game removes. Even if a mod keeps it, it's removed and then bought again
                var unlockable = ship.unlockablesList.unlockables[placed.unlockableID];
                if (unlockable.alreadyUnlocked || !unlockable.spawnPrefab) continue;
                var furniture = placed.parentObject.transform;
                var items = furniture.GetComponentsInChildren<GrabbableObject>()
                    .Where(i => i.transform != furniture && i.itemProperties != null && (i.itemProperties.isScrap ? scrap : gear)).ToList();
                if (items.Count == 0) continue;
                // turn off the furniture's colliders for a moment, so the floor check doesn't find the furniture itself
                var colliders = furniture.GetComponentsInChildren<Collider>().Where(c => c.enabled && c.GetComponentInParent<GrabbableObject>() == null).ToList();
                foreach (var c in colliders) c.enabled = false;
                try { foreach (var item in items) MoveToFloor(ship, item); }
                finally { foreach (var c in colliders) c.enabled = true; }
                Plugin.Log.LogInfo($"{unlockable.unlockableName}: moved {items.Count} kept items to the floor");
            }
        }

        static void MoveToFloor(StartOfRound ship, GrabbableObject item)
        {
            item.transform.SetParent(ship.elevatorTransform, true);
            item.startFallingPosition = item.transform.localPosition;
            item.targetFloorPosition = ship.elevatorTransform.InverseTransformPoint(item.GetItemFloorPosition());
            item.fallTime = 0f;
            item.hasHitGround = false;
        }
    }
}
