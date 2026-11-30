using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace FiringTeamWipePatcher
{
    /// <summary>A mod that can be in charge of one event.</summary>
    internal class Decider
    {
        /// <summary>The name it gives Harmony. This often isn't its plugin ID.</summary>
        public string Owner, Name;
        public When When;
        /// <summary>The methods whose patches decide what's lost. It must patch all of them, or it's a version we don't know.</summary>
        public MethodBase[] Methods;
        /// <summary>It has passed a game test as the mod in charge, with the other mods installed. Until then, it isn't supported, and its patches are left alone.</summary>
        public bool Tested;
    }

    /// <summary>Picks which mod is in charge of each event, and switches off the other mods' patches for it. They can be put
    /// back without a restart. If fewer than two supported mods can decide an event, nothing changes for it. The mods for team
    /// deaths and for being fired patch different methods, so each event can have its own mod in charge.</summary>
    internal static class Deciders
    {
        internal static readonly MethodBase
            EndOfRound = AccessTools.Method(typeof(RoundManager), "DespawnPropsAtEndOfRound"),
            Furniture = AccessTools.Method(typeof(StartOfRound), "ResetShipFurniture"),
            ResetShip = AccessTools.Method(typeof(StartOfRound), "ResetShip"),
            FiredSequence = AccessTools.Method(typeof(StartOfRound), "playersFiredGameOver"),
            SavedValues = AccessTools.Method(typeof(GameNetworkManager), "ResetSavedGameValues"),
            Unlockables = AccessTools.Method(typeof(GameNetworkManager), "ResetUnlockablesListValues"),
            DeleteKey = AccessTools.Method(typeof(ES3), "DeleteKey", new[] { typeof(string), typeof(string) });

        static Decider Died(string owner, string name) => new Decider { Owner = owner, Name = name, When = When.EveryoneDied, Methods = new[] { EndOfRound } };
        static Decider Fired(string owner, string name, params MethodBase[] methods) => new Decider { Owner = owner, Name = name, When = When.Fired, Methods = methods };

        /// <summary>For each event, the mods meant to keep the most are first, going by their default settings. Before adding one
        /// here, read its patches. Before marking one as tested, test it in the game.
        /// Left out: SaveShipItemsOnDeath (it might write to the wrong place in the game's memory), PersistentPurchases (it breaks
        /// ResetSavedGameValues at startup), Bob123's mods (they call a game method that's gone), and LethalUtilities
        /// (if it's set to lose nothing, it tells the game that nobody died and never changes that back).</summary>
        internal static readonly Decider[] All =
        {
            Died("com.github.raspberryprogramming.NoDeathDespawn", "NoDeathDespawn"),
            Died("KeepScrap", "KeepScrap (Dammsugare)"),
            Died("LCNoPropsLost", "LCNoPropsLost"),
            Died("Jacobmpp.DontLoseAllScrap", "DontLoseAllScrap"),
            Died("Exund.ConfigurableWipe", "ConfigurableWipe"), // its keep chances are 100% by default
            Died("ascendtv.lethal.ScrapLossBalancer", "ScrapLossBalancer"),
            Died("LethalCompany.MrHydralisk.SaveOurLoot", "Save Our Loot"),
            Died("butterystancakes.lethalcompany.safesoloscrap", "Safe Solo Scrap"),
            Died("PreventLoosingScrap", "PreventLoosingScrap"), // these two save no scrap by default
            Died("mom.llama.enhancer", "Lethal Company Enhancer"),
            Fired("PixL.KeepFurniture", "KeepFurniture (PixL)", Furniture, Unlockables, DeleteKey),
            Fired("PersistentPurchasesRewritten", "PersistentPurchasesRewritten", FiredSequence, ResetShip),
            Fired("butterystancakes.lethalcompany.keepunlocks", "KeepUnlocks", SavedValues, ResetShip),
        };

        internal enum Kind { Prefix, Postfix, Transpiler, Finalizer }

        class Removed { public MethodBase Method; public Patch Patch; public Kind Kind; }

        static readonly List<Removed> removed = new List<Removed>();
        static readonly HashSet<(string owner, string method)> failed = new HashSet<(string, string)>();

        /// <summary>Patches that couldn't be switched off or put back. Harmony might not list them any more, even if they're
        /// still running, so the mod can't be trusted until the game restarts. PersistentPurchases causes this on ResetSavedGameValues.</summary>
        internal static IEnumerable<(string owner, string method)> Failed => failed;

        /// <summary>For guests: the host's choices. Null if the host doesn't have this mod, so nothing is switched off.</summary>
        internal static Dictionary<When, string> FromHost;

        internal static IEnumerable<(Patch patch, Kind kind)> PatchesOn(MethodBase method)
        {
            var info = method == null ? null : Harmony.GetPatchInfo(method);
            if (info == null) return Enumerable.Empty<(Patch, Kind)>();
            return info.Prefixes.Select(p => (p, Kind.Prefix)).Concat(info.Postfixes.Select(p => (p, Kind.Postfix)))
                .Concat(info.Transpilers.Select(p => (p, Kind.Transpiler))).Concat(info.Finalizers.Select(p => (p, Kind.Finalizer)));
        }

        /// <summary>Every patch we've switched off, so its mod can still be found.</summary>
        internal static IEnumerable<(MethodBase method, Patch patch, Kind kind)> SwitchedOff => removed.Select(r => (r.Method, r.Patch, r.Kind));

        static bool Has(Decider d, MethodBase m) => m != null
            && (PatchesOn(m).Any(p => p.patch.owner == d.Owner) || removed.Any(r => r.Method == m && r.Patch.owner == d.Owner));

        /// <summary>At least one of its patches is there, or we've switched it off.</summary>
        internal static bool Installed(Decider d) => d.Methods.Any(m => Has(d, m));

        /// <summary>It's installed, it has every patch we expect, none of them have failed to switch, and it has been tested.</summary>
        internal static bool Supported(Decider d) => (d.Tested || SelfTest.Wanted)
            && d.Methods.All(m => Has(d, m)) && !failed.Any(f => f.owner == d.Owner);

        internal static List<Decider> For(When when) => All.Where(d => d.When == when && Supported(d)).ToList();

        /// <summary>Which mod is in charge on this PC, or null if none of the supported ones can be.</summary>
        internal static Decider InCharge(When when)
        {
            var mods = For(when);
            return mods.FirstOrDefault(d => d.Owner == Settings.InCharge(when).Value) ?? mods.FirstOrDefault();
        }

        internal static bool HasPatchesOff(Decider d) => removed.Any(r => r.Patch.owner == d.Owner);

        /// <summary>Switches patches to match who's in charge. It's fine to call this more than once.</summary>
        internal static void Apply()
        {
            if (Safety.Off != null || Settings.Busy) return;
            foreach (var method in All.SelectMany(d => d.Methods).Where(m => m != null).Distinct())
                foreach (var kind in PatchesOn(method).GroupBy(p => p.kind, p => p.patch))
                    PatchOrder.Remember(method, kind.Key.ToString(), kind);
            bool guest = Settings.InLobby && !Settings.IsHost;
            bool on = Settings.Enabled.Value && (!guest || FromHost != null);
            foreach (When when in Enum.GetValues(typeof(When)))
            {
                var mods = For(when);
                string chosen = InCharge(when)?.Owner;
                // with the host's choice, even a guest with only one of the others has to switch it off
                bool switching = on && mods.Count > 1;
                if (guest && on)
                {
                    FromHost.TryGetValue(when, out chosen);
                    switching = !string.IsNullOrEmpty(chosen);
                }
                // put patches back first. If that goes wrong, more than one mod might be in charge, but never none
                foreach (var d in mods.Where(d => !switching || d.Owner == chosen)) PutBack(d);
                if (switching && (guest || For(when).Any(d => d.Owner == chosen && !HasPatchesOff(d))))
                    foreach (var d in mods.Where(d => d.Owner != chosen)) TakeOut(d);
            }
            Connections.Apply(on && !guest);
        }

        static void TakeOut(Decider d)
        {
            foreach (var method in d.Methods)
                foreach (var (patch, kind) in PatchesOn(method).Where(p => p.patch.owner == d.Owner).ToList())
                {
                    try
                    {
                        new Harmony(d.Owner).Unpatch(method, patch.PatchMethod);
                        removed.Add(new Removed { Method = method, Patch = patch, Kind = kind });
                        Plugin.Log.LogInfo($"{d.Name}: switched off its {kind} on {method.Name}, because another mod is in charge");
                    }
                    catch (Exception e) { Fail(d, method, "switch off", kind, e); }
                }
        }

        static void PutBack(Decider d)
        {
            foreach (var r in removed.Where(r => r.Patch.owner == d.Owner).ToList())
            {
                // Harmony would put it after every other patch with the same priority, which can break both mods
                var patch = PatchOrder.PutBack(r.Method, r.Kind.ToString(), r.Patch);
                try
                {
                    new Harmony(d.Owner).Patch(r.Method,
                        prefix: r.Kind == Kind.Prefix ? patch : null, postfix: r.Kind == Kind.Postfix ? patch : null,
                        transpiler: r.Kind == Kind.Transpiler ? patch : null, finalizer: r.Kind == Kind.Finalizer ? patch : null,
                        ilmanipulator: null); // without this, it picks an obsolete version of Patch
                    removed.Remove(r);
                    Plugin.Log.LogInfo($"{d.Name}: put back its {r.Kind} on {r.Method.Name}");
                }
                catch (Exception e) { Fail(d, r.Method, "put back", r.Kind, e); }
            }
        }

        internal static void Fail(Decider d, MethodBase method, string what, Kind kind, Exception e)
        {
            failed.Add((d.Owner, method.Name));
            Plugin.Log.LogError($"{d.Name}: couldn't {what} its {kind} on {method.Name}: {e}");
            Support.Warn($"Couldn't {what} one of {d.Name}'s patches ({method.Name}), so mods might conflict. Restart the game, and check the log.");
        }
    }
}
