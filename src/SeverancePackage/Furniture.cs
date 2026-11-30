using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SeverancePackage
{
    /// <summary>Keeps or loses furniture, ship upgrades, suits, the Cruiser and credits. When the crew is fired, the host rolls
    /// as soon as it starts and tells everyone. That's about 14 s before anything is sucked out of the ship.</summary>
    internal static class Furniture
    {
        static Plan plan;
        static readonly HashSet<int> kept = new HashSet<int>();
        static readonly List<Collider> turnedOff = new List<Collider>();

        static StartOfRound Ship => StartOfRound.Instance;
        static List<UnlockableItem> All => Ship.unlockablesList.unlockables;

        /// <summary>There's a plan, and this is really the crew being fired. Leaving the lobby partway through also resets the
        /// list of unlockables, which is shared with the next lobby, so nothing can be kept then.</summary>
        internal static bool Firing => plan != null && Ship != null && Ship.firingPlayersCutsceneRunning && !GameNetworkManager.Instance.isDisconnecting;
        internal static bool CruiserLost => Firing && plan.CruiserLost;

        static bool Starting(UnlockableItem u) => u.alreadyUnlocked && !u.spawnPrefab;

        static Kind KindOf(UnlockableItem u) =>
            u.unlockableType == 0 ? Kind.Suits : u.alwaysInStock && !Starting(u) ? Kind.ShipUpgrades : Kind.Decor;

        static bool Keeps(bool fired, UnlockableItem u) => Random.Range(0, 100) >= Rules.Chance(fired, KindOf(u)).Value;

        /// <summary>The Smart Cupboard, if it has to be kept because of what's in it, or -1.</summary>
        static int CupboardToKeep(bool fired) =>
            Rules.Chance(fired, Kind.Scrap).Value == 100 && Rules.Chance(fired, Kind.Gear).Value == 100 ? -1 : Cupboard.IdIfUsed();

        internal static void Use(Plan p)
        {
            plan = p;
            kept.Clear();
            kept.UnionWith(p.Kept);
        }

        static void Forget() { plan = null; kept.Clear(); turnedOff.Clear(); }

        /// <summary>Items on furniture are its children in Unity, so they'd be destroyed along with it. This puts them on the
        /// floor instead. It has to run on everyone's game before the furniture goes.</summary>
        static void SaveItemsOn(Transform furniture)
        {
            var items = furniture.GetComponentsInChildren<GrabbableObject>();
            if (items.Length == 0) return;
            // turn off the furniture's colliders for a moment, so the floor check doesn't find the furniture itself
            var off = furniture.GetComponentsInChildren<Collider>().Where(c => c.enabled && c.GetComponentInParent<GrabbableObject>() == null).ToList();
            foreach (var c in off) c.enabled = false;
            foreach (var item in items)
            {
                item.transform.SetParent(Ship.elevatorTransform, true);
                item.startFallingPosition = item.transform.localPosition;
                item.targetFloorPosition = Ship.elevatorTransform.InverseTransformPoint(item.GetItemFloorPosition());
                item.fallTime = 0f;
                item.hasHitGround = false;
            }
            foreach (var c in off) c.enabled = true;
        }

        // ---------------- everyone died ----------------

        /// <summary>Host only. The furniture the ship started with is never lost this way.</summary>
        internal static void AfterEveryoneDied()
        {
            int cupboard = CupboardToKeep(false);
            var ids = Ship.SpawnedShipUnlockables.Where(p => p.Value != null && !All[p.Key].alreadyUnlocked && All[p.Key].spawnPrefab)
                .Select(p => p.Key).Where(i => i != cupboard && !Keeps(false, All[i])).ToArray();
            if (ids.Length == 0) return;
            Net.SendLost(ids);
            LoseNow(ids);
            Ship.StartCoroutine(RemoveSoon(ids));
        }

        internal static void LoseNow(int[] ids)
        {
            if (Ship == null) return;
            foreach (var p in Object.FindObjectsOfType<PlaceableShipObject>())
                if (ids.Contains(p.unlockableID) && p.parentObject != null) SaveItemsOn(p.parentObject.transform);
            foreach (int i in ids) Clear(All[i]);
        }

        // the same values the game resets when the crew is fired
        static void Clear(UnlockableItem u)
        {
            u.hasBeenUnlockedByPlayer = false;
            if (u.unlockableType != 1) return;
            u.placedPosition = u.placedRotation = Vector3.zero;
            u.hasBeenMoved = u.inStorage = false;
        }

        /// <summary>Gives everyone's game time to move the items off first.</summary>
        static IEnumerator RemoveSoon(int[] ids)
        {
            yield return new WaitForSeconds(1.5f);
            foreach (int i in ids)
            {
                if (!Ship.SpawnedShipUnlockables.TryGetValue(i, out var thing)) continue;
                Ship.SpawnedShipUnlockables.Remove(i);
                if (thing != null && thing.TryGetComponent<NetworkObject>(out var net) && net.IsSpawned) net.Despawn();
            }
        }

        // ---------------- fired ----------------

        [HarmonyPatch(typeof(StartOfRound), "playersFiredGameOver")]
        static class StartPatch
        {
            static void Prefix(StartOfRound __instance)
            {
                if (!__instance.IsServer || __instance.isChallengeFile) return;
                var terminal = Object.FindObjectOfType<Terminal>();
                int cupboard = CupboardToKeep(true);
                Use(new Plan
                {
                    Kept = Enumerable.Range(0, All.Count).Where(i => i == cupboard || Keeps(true, All[i])).ToArray(),
                    Credits = terminal == null ? 0 : (int)(terminal.groupCredits * (long)Rules.CreditsKept.Value / 100),
                    CruiserLost = Random.Range(0, 100) < Rules.CruiserLoss.Value,
                });
                Net.SendPlan(plan);
            }
        }

        [HarmonyPatch(typeof(AutoParentToShip), nameof(AutoParentToShip.StartSuckingOutOfShip))]
        static class SuckedOutPatch
        {
            static bool Prefix(AutoParentToShip __instance)
            {
                if (!Firing) return true;
                var placeable = __instance.GetComponentInChildren<PlaceableShipObject>();
                int id = placeable != null ? placeable.unlockableID : __instance.unlockableID;
                if (id < 0) return true;
                if (!kept.Contains(id))
                {
                    // starting furniture comes back by itself, so its items can stay on it
                    if (!Starting(All[id])) SaveItemsOn(__instance.transform);
                    return true;
                }
                // straight after this, the game turns off the colliders of anything that was bought
                turnedOff.AddRange(__instance.GetComponentsInChildren<Collider>().Where(c => c.enabled));
                return false;
            }
        }

        /// <summary>The game resets this list two or more times while firing the crew, so put the kept ones back each time.</summary>
        [HarmonyPatch(typeof(GameNetworkManager), nameof(GameNetworkManager.ResetUnlockablesListValues))]
        static class ResetListPatch
        {
            internal class Saved { public UnlockableItem U; public bool Unlocked, Moved, Stored; public Vector3 Position, Rotation; }

            [HarmonyPriority(Priority.First)]
            static void Prefix(out List<Saved> __state)
            {
                __state = !Firing ? null : kept.Where(i => i < All.Count).Select(i => All[i]).Select(u => new Saved
                {
                    U = u, Unlocked = u.hasBeenUnlockedByPlayer, Moved = u.hasBeenMoved, Stored = u.inStorage,
                    Position = u.placedPosition, Rotation = u.placedRotation,
                }).ToList();
            }

            [HarmonyPriority(Priority.Last)]
            static void Postfix(List<Saved> __state)
            {
                if (__state == null) return;
                // GeneralImprovements can stop the game from resetting these, so reset the lost ones here too
                for (int i = 0; i < All.Count; i++) if (!kept.Contains(i)) Clear(All[i]);
                foreach (var s in __state)
                {
                    s.U.hasBeenUnlockedByPlayer = s.Unlocked;
                    s.U.hasBeenMoved = s.Moved;
                    s.U.inStorage = s.Stored;
                    s.U.placedPosition = s.Position;
                    s.U.placedRotation = s.Rotation;
                }
            }
        }

        [HarmonyPatch(typeof(ShipBuildModeManager), nameof(ShipBuildModeManager.ResetShipObjectToDefaultPosition))]
        static class DefaultPositionPatch
        {
            static bool Prefix(PlaceableShipObject placeableObject) => !Firing || !kept.Contains(placeableObject.unlockableID);
        }

        [HarmonyPatch(typeof(StartOfRound), "ResetShipFurniture")]
        static class ResetFurniturePatch
        {
            internal class State { public List<UnlockableItem> Marked; public List<KeyValuePair<int, GameObject>> Losing; public bool Magnet; }

            [HarmonyPriority(Priority.First)]
            static void Prefix(StartOfRound __instance, out State __state)
            {
                __state = null;
                if (!Firing) return;
                // the game doesn't remove things it thinks every ship starts with
                var marked = kept.Where(i => i < All.Count).Select(i => All[i]).Where(u => u.spawnPrefab && !u.alreadyUnlocked).ToList();
                var losing = __instance.SpawnedShipUnlockables
                    .Where(p => !kept.Contains(p.Key) && p.Value != null && All[p.Key].spawnPrefab && !All[p.Key].alreadyUnlocked).ToList();
                foreach (var u in marked) u.alreadyUnlocked = true;
                // Buttery Fixes only deletes the Cruiser if the magnet is on
                bool magnet = __instance.IsServer && __instance.magnetOn && !plan.CruiserLost;
                if (magnet) __instance.magnetOn = false;
                __state = new State { Marked = marked, Losing = losing, Magnet = magnet };
            }

            // a finalizer, so it runs after every other mod's postfix, and even if something went wrong
            [HarmonyPriority(Priority.Last)]
            static void Finalizer(StartOfRound __instance, State __state, System.Exception __exception)
            {
                if (__state == null) return;
                // usually the game has already removed all of these
                if (__instance.IsServer && __exception == null)
                    foreach (var p in __state.Losing)
                    {
                        if (p.Value == null) continue;
                        if (__instance.SpawnedShipUnlockables.TryGetValue(p.Key, out var now) && now == p.Value) __instance.SpawnedShipUnlockables.Remove(p.Key);
                        if (p.Value.TryGetComponent<NetworkObject>(out var net) && net.IsSpawned) net.Despawn();
                    }
                foreach (var u in __state.Marked) u.alreadyUnlocked = false;
                if (__state.Magnet) __instance.magnetOn = true;
                foreach (var c in turnedOff) if (c != null) c.enabled = true;
                turnedOff.Clear();
                // the game takes starting furniture out of storage, so put it back there if it's kept
                foreach (var p in Object.FindObjectsOfType<PlaceableShipObject>())
                    if (p.parentObject != null && kept.Contains(p.unlockableID) && All[p.unlockableID].inStorage) p.parentObject.disableObject = true;
                // without Buttery Fixes, the game keeps a Cruiser that's on the magnet
                var car = __instance.attachedVehicle;
                if (__instance.IsServer && plan.CruiserLost && car != null && car.NetworkObject != null && car.NetworkObject.IsSpawned)
                {
                    __instance.isObjectAttachedToMagnet = false;
                    car.NetworkObject.Despawn();
                }
            }
        }

        [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.ResetShip))]
        static class CreditsPatch
        {
            [HarmonyPriority(Priority.Last)]
            static void Postfix()
            {
                if (!Firing) return;
                var terminal = Object.FindObjectOfType<Terminal>();
                if (terminal != null) terminal.groupCredits = Mathf.Max(terminal.groupCredits, plan.Credits); // never less than a new crew gets
            }
        }

        [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.EndPlayersFiredSequenceClientRpc))]
        static class DonePatch
        {
            // this also runs on the host when it's only sending the message, so wait until the firing is really over
            static void Postfix(StartOfRound __instance) { if (!__instance.firingPlayersCutsceneRunning) Forget(); }
        }

        [HarmonyPatch(typeof(StartOfRound), "Awake")]
        static class NewLobbyPatch { static void Postfix() { Forget(); Fines.EveryoneDied = false; Options.NewLobby(); } }
    }

    /// <summary>The fine for dead players, after everyone has died. Each player's game works this out for itself.</summary>
    internal static class Fines
    {
        /// <summary>The game forgets that everyone died before it works out the fine, so it's saved earlier.</summary>
        internal static bool EveryoneDied;

        [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.DespawnPropsAtEndOfRound))]
        static class RememberPatch
        {
            static void Prefix(bool despawnAllItems) { if (!despawnAllItems) EveryoneDied = Rules.EveryoneDied; }
        }

        [HarmonyPatch(typeof(HUDManager), nameof(HUDManager.ApplyPenalty))]
        static class FinePatch
        {
            static void Prefix(out int __state) => __state = Object.FindObjectOfType<Terminal>().groupCredits;

            [HarmonyPriority(Priority.Last)]
            static void Postfix(HUDManager __instance, int __state)
            {
                if (!EveryoneDied || Net.Fine == 100) return;
                EveryoneDied = false;
                var terminal = Object.FindObjectOfType<Terminal>();
                int fine = (int)((__state - terminal.groupCredits) * (long)Net.Fine / 100);
                terminal.groupCredits = __state - fine;
                __instance.statsUIElements.penaltyTotal.text = $"DUE: ${fine}";
            }
        }
    }
}
