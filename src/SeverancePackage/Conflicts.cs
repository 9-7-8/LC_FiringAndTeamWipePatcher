using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SeverancePackage
{
    /// <summary>Some mods that keep scrap or furniture have no setting to turn that off. This takes out only the patches that
    /// conflict with our rules, and leaves the rest of each mod alone. It can put them back without a restart. Nothing on
    /// disk changes.</summary>
    internal static class Conflicts
    {
        static readonly MethodBase EndOfRound = AccessTools.Method(typeof(RoundManager), "DespawnPropsAtEndOfRound"),
            Furniture = AccessTools.Method(typeof(StartOfRound), "ResetShipFurniture"),
            ResetShip = AccessTools.Method(typeof(StartOfRound), "ResetShip"),
            Fired = AccessTools.Method(typeof(StartOfRound), "playersFiredGameOver"),
            SavedValues = AccessTools.Method(typeof(GameNetworkManager), "ResetSavedGameValues"),
            Unlockables = AccessTools.Method(typeof(GameNetworkManager), "ResetUnlockablesListValues"),
            DeleteKey = AccessTools.Method(typeof(ES3), "DeleteKey", new[] { typeof(string), typeof(string) });

        /// <summary>Which patches to take out, by the name each mod gives Harmony. Each one was checked by reading the mod's
        /// code (2026-11-30). Scrap Insurance isn't here, because the crew pays for it: Items asks it instead.</summary>
        static readonly Dictionary<string, MethodBase[]> Known = new Dictionary<string, MethodBase[]>
        {
            // these tell the game that nobody died, so all the scrap is kept
            ["com.github.raspberryprogramming.NoDeathDespawn"] = new[] { EndOfRound },
            ["KeepScrap"] = new[] { EndOfRound }, // by Dammsugare. Its end screen changes are left alone
            ["ascendtv.lethal.ScrapLossBalancer"] = new[] { EndOfRound }, // it also removes scrap afterwards
            ["Kirpichyov.SaveShipItemsOnDeath"] = new[] { EndOfRound }, // it also lowers what the scrap is worth
            // these replace or rewrite the game's check
            ["Bob123.LCM_KeepScrap"] = new[] { EndOfRound },
            ["PreventLoosingScrap"] = new[] { EndOfRound },
            ["LCNoPropsLost"] = new[] { EndOfRound },
            ["butterystancakes.lethalcompany.safesoloscrap"] = new[] { EndOfRound },
            // this one skips the whole furniture reset, including clearing the items
            ["PixL.KeepFurniture"] = new[] { Furniture, Unlockables, DeleteKey },
            // these give back furniture after it's been lost, so anything we'd already kept would be doubled
            ["butterystancakes.lethalcompany.keepunlocks"] = new[] { SavedValues, ResetShip },
            ["PersistentPurchases"] = new[] { SavedValues, ResetShip },
            ["PersistentPurchasesRewritten"] = new[] { Fired, ResetShip },
        };

        enum Type { Prefix, Postfix, Transpiler, Finalizer }

        class Removed { public MethodBase Method; public Patch Patch; public Type Type; }

        static readonly List<Removed> removed = new List<Removed>();
        static readonly HashSet<(string owner, string method)> failed = new HashSet<(string, string)>();

        /// <summary>Patches that couldn't be switched off, so they may still be running. Harmony doesn't list them afterwards,
        /// so they can't be tried again or put back until the game restarts. One known cause is PersistentPurchases: its patch
        /// breaks ResetSavedGameValues at startup, and after that, patches on that method can't be changed.</summary>
        internal static IEnumerable<(string owner, string method)> Failed => failed;

        static IEnumerable<(Patch patch, Type type)> PatchesOn(MethodBase method)
        {
            var info = method == null ? null : Harmony.GetPatchInfo(method);
            if (info == null) return Enumerable.Empty<(Patch, Type)>();
            return info.Prefixes.Select(p => (p, Type.Prefix)).Concat(info.Postfixes.Select(p => (p, Type.Postfix)))
                .Concat(info.Transpilers.Select(p => (p, Type.Transpiler))).Concat(info.Finalizers.Select(p => (p, Type.Finalizer)));
        }

        /// <summary>Takes out the patches that conflict, or puts them back. It's fine to call this more than once.</summary>
        internal static void Set(bool off)
        {
            if (off) TakeOut();
            else PutBack();
        }

        static void TakeOut()
        {
            foreach (var known in Known)
                foreach (var method in known.Value)
                    foreach (var (patch, type) in PatchesOn(method).Where(p => p.patch.owner == known.Key).ToList())
                    {
                        try
                        {
                            new Harmony(known.Key).Unpatch(method, patch.PatchMethod);
                            removed.Add(new Removed { Method = method, Patch = patch, Type = type });
                            Plugin.Log.LogInfo($"{known.Key}: switched off its {type} on {method.Name}, because it conflicts with these rules");
                        }
                        catch (Exception e)
                        {
                            failed.Add((known.Key, method.Name));
                            Plugin.Log.LogError($"{known.Key}: couldn't switch off its {type} on {method.Name}, so it may still be running: {e}");
                        }
                    }
        }

        static void PutBack()
        {
            foreach (var r in removed.ToList())
            {
                // the same order and priority as before
                var patch = new HarmonyMethod(r.Patch.PatchMethod) { priority = r.Patch.priority, before = r.Patch.before, after = r.Patch.after };
                try
                {
                    new Harmony(r.Patch.owner).Patch(r.Method,
                        prefix: r.Type == Type.Prefix ? patch : null, postfix: r.Type == Type.Postfix ? patch : null,
                        transpiler: r.Type == Type.Transpiler ? patch : null, finalizer: r.Type == Type.Finalizer ? patch : null,
                        ilmanipulator: null); // without this, it picks an obsolete version of Patch
                    removed.Remove(r);
                    Plugin.Log.LogInfo($"{r.Patch.owner}: put back its {r.Type} on {r.Method.Name}");
                }
                catch (Exception e) { Plugin.Log.LogError($"{r.Patch.owner}: couldn't put back its {r.Type} on {r.Method.Name}: {e}"); }
            }
        }

        /// <summary>The mods that have had patches switched off, for the menu.</summary>
        internal static List<string> SwitchedOff => removed.Select(r => r.Patch.owner).Distinct().ToList();

        /// <summary>Mods we don't know that rewrite one of these methods, or can stop it from running. That doesn't mean they
        /// conflict, so they're only listed. Other kinds of patch can cause problems too, but most are harmless.</summary>
        internal static List<(string owner, string method)> NotKnown() =>
            new[] { EndOfRound, Furniture, ResetShip, Fired, SavedValues, Unlockables }.Where(m => m != null)
                .SelectMany(m => PatchesOn(m)
                    .Where(p => p.type == Type.Transpiler || (p.type == Type.Prefix && p.patch.PatchMethod.ReturnType == typeof(bool)))
                    .Where(p => !p.patch.owner.StartsWith(Plugin.Guid) && !Known.ContainsKey(p.patch.owner) && !Understood.Contains(p.patch.owner))
                    .Select(p => (p.patch.owner, m.Name)))
                .Distinct().ToList();

        /// <summary>Their patches on these methods have been read, and our rules already allow for them.</summary>
        static readonly HashSet<string> Understood = new HashSet<string>
        {
            "com.malco.lethalcompany.moreshipupgrades", "com.github.WhiteSpike.ScrapInsurance",
            "ShaosilGaming.GeneralImprovements", "LethalCompany.MrHydralisk.SaveOurLoot",
        };
    }
}
