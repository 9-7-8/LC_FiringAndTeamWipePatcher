using System.Collections.Generic;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SeverancePackage
{
    /// <summary>Decides which items are lost (host only). The game's own code for this isn't changed, because Lategame
    /// Upgrades' Scrap Keeper rewrites it. Instead, each item is rolled once, when something tries to remove it. Anything the
    /// game left behind that should be lost is removed afterwards.</summary>
    internal static class Items
    {
        static bool active, firing;
        internal static bool Active => active;
        /// <summary>The Smart Cupboard's visible items. Cupboard rolls for each item in their stacks instead.</summary>
        static readonly HashSet<GrabbableObject> inCupboard = new HashSet<GrabbableObject>();
        static readonly Dictionary<GrabbableObject, bool> lost = new Dictionary<GrabbableObject, bool>();

        static void Begin(bool fired)
        {
            lost.Clear();
            firing = fired;
            FindOtherMods();
            inCupboard.Clear();
            inCupboard.UnionWith(Cupboard.Shown());
            // Scrap Insurance ends in a postfix, before the clean-up, so check it now
            insured = !fired && Ask(insurance);
            active = true;
        }
        static void End() { active = false; lost.Clear(); }

        /// <summary>Rolls once for each item, so asking again gives the same answer.</summary>
        static bool Lost(GrabbableObject item)
        {
            if (lost.TryGetValue(item, out bool known)) return known;
            return lost[item] = !inCupboard.Contains(item) && Roll(item);
        }

        /// <summary>One roll for one item in a cupboard stack. It isn't remembered, so each item gets its own.</summary>
        internal static bool RollOne(GrabbableObject shown) => Roll(shown);

        /// <summary>Removes an item now, whatever it rolled.</summary>
        internal static void Remove(GrabbableObject item)
        {
            lost[item] = true;
            if (item.IsSpawned) item.NetworkObject.Despawn();
        }

        static bool Roll(GrabbableObject item)
        {
            if (item.deactivated) return true; // used up, like a key
            // the same check as the game's: things left outside are lost. In orbit, when fired, everything is aboard
            if (!firing && !item.isHeld && !item.isInShipRoom) return true;
            // it would be destroyed with the Cruiser anyway
            var car = StartOfRound.Instance.attachedVehicle;
            if (firing && Furniture.CruiserLost && car != null && item.transform.IsChildOf(car.transform)) return true;
            string name = item.itemProperties.itemName;
            if (Rules.Lists(Rules.AlwaysKeep, name)) return false;
            if (Rules.Lists(Rules.AlwaysLose, name)) return true;
            int chance = Rules.Chance(firing, item.itemProperties.isScrap ? Kind.Scrap : Kind.Gear).Value;
            if (Random.Range(0, 100) >= chance) return false; // 0 to 99, so 0 never loses anything and 100 always does
            return firing || !((insured && item.itemProperties.isScrap) || ScrapKeeperSaves(item));
        }

        static bool looked, insured;
        static System.Reflection.MethodInfo scrapKeeper, insurance;

        /// <summary>Other mods have all loaded by the time this first runs. If one is installed but has changed, say so.</summary>
        static void FindOtherMods()
        {
            if (looked) return;
            looked = true;
            scrapKeeper = Find("com.malco.lethalcompany.moreshipupgrades", "MoreShipUpgrades.UpgradeComponents.TierUpgrades.Items.ScrapKeeper", "CanKeepScrapBasedOnChance");
            insurance = Find("com.github.WhiteSpike.ScrapInsurance", "ScrapInsurance.Misc.ScrapInsuranceBehaviour", "GetScrapInsuranceStatus");
        }

        /// <summary>Asks another mod's method. If it goes wrong, that's logged and the answer is no, because an error here
        /// would stop the round from ending.</summary>
        static bool Ask(System.Reflection.MethodInfo method, params object[] with)
        {
            if (method == null) return false;
            try { return (bool)method.Invoke(null, with); }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"{method.DeclaringType}.{method.Name} went wrong, so it can't save scrap: {e.InnerException ?? e}");
                return false;
            }
        }

        static System.Reflection.MethodInfo Find(string guid, string type, string method)
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out var info)) return null;
            var found = info.Instance.GetType().Assembly.GetType(type)?.GetMethod(method,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (found == null) Plugin.Log.LogWarning($"{info.Metadata.Name} {info.Metadata.Version}: couldn't find {type}.{method}, so it can't save scrap");
            return found;
        }

        /// <summary>Asks Lategame Upgrades directly. An item that's still here isn't proof that Scrap Keeper saved it: some
        /// mods tell the game that nobody died, which saves everything.</summary>
        static bool ScrapKeeperSaves(GrabbableObject item) => scrapKeeper != null && Rules.ScrapKeeperHelps.Value
            && item.itemProperties.isScrap && Ask(scrapKeeper, item);

        /// <summary>Removes items that rolled "lose" but are still here, whichever mod saved them. The
        /// game never takes gear then, so gear is always removed here.</summary>
        static void RemoveTheRest()
        {
            foreach (var item in Object.FindObjectsOfType<GrabbableObject>())
            {
                if (item == null || !item.IsSpawned || !Lost(item)) continue;
                item.NetworkObject.Despawn();
            }
        }

        [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.DespawnPropsAtEndOfRound))]
        static class EndOfRoundPatch
        {
            // __state: this call started the rolls, so it has to end them. When fired, FiredPatch does both
            [HarmonyPriority(Priority.First)]
            static void Prefix(RoundManager __instance, bool despawnAllItems, out bool __state)
            {
                var ship = StartOfRound.Instance;
                __state = !active && __instance.IsServer && !despawnAllItems && Rules.EveryoneDied && !ship.isChallengeFile;
                if (__state) Begin(false);
            }

            // The very last step: ScienceBird Tweaks can stop things being removed until its own finalizer has run
            [HarmonyPriority(Priority.Last)]
            static void Finalizer(bool __state, System.Exception __exception)
            {
                if (!__state) return;
                try
                {
                    if (__exception != null) return; // something went wrong, so don't remove anything else
                    RemoveTheRest();
                    Furniture.AfterEveryoneDied();
                }
                finally { End(); }
            }
        }

        /// <summary>This covers all of ResetShipFurniture, because Buttery Fixes also removes what's in the Cruiser after it.</summary>
        [HarmonyPatch(typeof(StartOfRound), "ResetShipFurniture")]
        static class FiredPatch
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(StartOfRound __instance, bool despawnProps, out bool __state)
            {
                __state = !active && __instance.IsServer && despawnProps && __instance.firingPlayersCutsceneRunning && !__instance.isChallengeFile;
                if (__state) Begin(true);
            }

            // also removes what's left if another mod stopped the game's own reset from running
            [HarmonyPriority(Priority.Last)]
            static void Finalizer(bool __state, System.Exception __exception)
            {
                if (!__state) return;
                try { if (__exception == null) RemoveTheRest(); }
                finally { End(); }
            }
        }

        [HarmonyPatch(typeof(NetworkObject), nameof(NetworkObject.Despawn))]
        static class DespawnPatch
        {
            static bool Prefix(NetworkObject __instance)
            {
                if (!active || !__instance.TryGetComponent<GrabbableObject>(out var item) || Lost(item)) return true;
                item.scrapPersistedThroughRounds = true; // as the game does for what it keeps
                return false;
            }
        }
    }
}
