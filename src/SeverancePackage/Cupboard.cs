using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using HarmonyLib;
using SelfSortingStorage.Cupboard;
using SelfSortingStorage.Utils;
using UnityEngine;

namespace SeverancePackage
{
    /// <summary>Self Sorting Storage's Smart Cupboard (host only). One visible item can stand for a whole stack, so each item
    /// in the stack gets its own roll. Only use this class through Cupboard, which first checks that the mod is installed.</summary>
    internal static class CupboardInside
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(Harmony harmony)
        {
            // The mod's own version clears the whole list when fired, even when its setting says not to
            harmony.Patch(AccessTools.Method(typeof(RoundManagerPatch), nameof(RoundManagerPatch.EndOfRoundCupboardEffects)),
                prefix: new HarmonyMethod(typeof(Cupboard), nameof(Cupboard.InsteadOfEndOfRound)) { priority = Priority.First });
            harmony.Patch(AccessTools.Method(typeof(StartOfRoundPatch), nameof(StartOfRoundPatch.ResetSmartCupboard)),
                prefix: new HarmonyMethod(typeof(Cupboard), nameof(Cupboard.InsteadOfReset)) { priority = Priority.First });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<GrabbableObject> Shown()
        {
            var cupboard = Object.FindObjectOfType<SmartCupboard>();
            return cupboard == null ? new List<GrabbableObject>() : cupboard.placedItems.Values.Where(i => i != null).ToList();
        }

        /// <summary>The cupboard's place in the list of unlockables if there's anything in it, or -1.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int IdIfUsed()
        {
            var cupboard = Object.FindObjectOfType<SmartCupboard>();
            if (cupboard == null || SmartMemory.Instance == null || SmartMemory.Instance.Size == 0 || cupboard.parentObject == null) return -1;
            var placeable = cupboard.parentObject.GetComponentInChildren<PlaceableShipObject>();
            return placeable == null ? -1 : placeable.unlockableID;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Roll()
        {
            var cupboard = Object.FindObjectOfType<SmartCupboard>();
            var memory = SmartMemory.Instance;
            if (cupboard == null || memory == null) return;
            var changed = new List<int>();
            int place = -1;
            foreach (var row in memory.ItemList)
                foreach (var data in row)
                {
                    place++;
                    if (!data.IsValid()) continue;
                    // if the visible item is missing, leave the stack alone
                    if (!cupboard.placedItems.TryGetValue(place, out var shown) || shown == null) continue;
                    int before = data.Quantity;
                    for (int i = before - 1; i >= 0; i--) // backwards, so removing one doesn't move those still to come
                    {
                        if (!Items.RollOne(shown)) continue;
                        RemoveAt(data.Values, i);
                        RemoveAt(data.Saves, i);
                        RemoveAt(data.States, i);
                        data.Quantity--;
                    }
                    data.States.Clear();
                    data.States.AddRange(Enumerable.Repeat(true, data.Quantity)); // as the mod does for what it keeps
                    if (data.Quantity == before) continue;

                    // always replace the visible item: it might be one that was lost, and that also updates the number shown
                    cupboard.placedItems.Remove(place);
                    Items.Remove(shown);
                    if (data.Quantity == 0)
                    {
                        data.Id = "INVALID";
                        memory.Size--;
                    }
                    changed.Add(place);
                }
            if (changed.Count > 0) StartOfRound.Instance.StartCoroutine(ShowAgain(cupboard, memory, changed));
        }

        static void RemoveAt<T>(List<T> list, int i) { if (i < list.Count) list.RemoveAt(i); }

        /// <summary>Later, so that the new visible items aren't rolled for as well.</summary>
        static IEnumerator ShowAgain(SmartCupboard cupboard, SmartMemory memory, List<int> places)
        {
            yield return null;
            if (cupboard == null || !cupboard.IsSpawned) yield break;
            cupboard.SetSizeClientRpc(memory.Size);
            var all = memory.ItemList.SelectMany(row => row).ToList();
            foreach (int place in places)
            {
                if (all[place].IsValid()) cupboard.SpawnItem(all[place], place, true);
                else cupboard.UpdateDisplayedQuantityClientRpc(place, 0);
            }
        }
    }

    internal static class Cupboard
    {
        static bool Installed => Chainloader.PluginInfos.ContainsKey("zigzag.SelfSortingStorage");

        internal static void Patch(Harmony harmony)
        {
            if (!Installed) return;
            try { CupboardInside.Patch(harmony); }
            catch (System.Exception e) { Plugin.Log.LogError($"Self Sorting Storage has changed, so its cupboard can't follow these rules: {e}"); }
        }

        internal static List<GrabbableObject> Shown() => Installed ? CupboardInside.Shown() : new List<GrabbableObject>();
        internal static int IdIfUsed() => Installed ? CupboardInside.IdIfUsed() : -1;

        internal static bool InsteadOfEndOfRound()
        {
            if (!Items.Active) return true;
            CupboardInside.Roll();
            return false;
        }

        internal static bool InsteadOfReset() => !Furniture.Firing;
    }
}
