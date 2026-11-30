using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace FiringTeamWipePatcher
{
    /// <summary>Code that lets mods work together when one would break the other. It only changes how they fit together: what's
    /// kept or lost always comes from those mods or the normal game. Each one is only for versions whose code we've read, is
    /// only used while both mods' patches are on, and is undone when it isn't needed.</summary>
    internal static class Connections
    {
        /// <summary>One mod's transpiler has to run before another's, because the other changes code that it looks for.</summary>
        class RunFirst
        {
            public string Owner, Version, Before, BeforeVersion;
            public MethodBase Method;
        }

        const string ScrapInsurance = "com.github.WhiteSpike.ScrapInsurance";

        /// <summary>Scrap Insurance adds its check straight after allPlayersDead. Both of these look for the game's own code there,
        /// so if Scrap Insurance goes first, they don't find it and do nothing. If it goes last, it still finds allPlayersDead.
        /// Found in game tests on 2026-11-30: both mods failed with Scrap Insurance, and worked without it, using the same build.</summary>
        static readonly RunFirst[] All =
        {
            new RunFirst { Owner = "LCNoPropsLost", Version = "1.0.0", Before = ScrapInsurance, BeforeVersion = "1.0.2", Method = Deciders.EndOfRound },
            new RunFirst { Owner = "butterystancakes.lethalcompany.safesoloscrap", Version = "2.1.1", Before = ScrapInsurance, BeforeVersion = "1.0.2", Method = Deciders.EndOfRound },
        };

        static List<Patch> TranspilersOf(string owner, MethodBase method) =>
            Deciders.PatchesOn(method).Where(p => p.kind == Deciders.Kind.Transpiler && p.patch.owner == owner).Select(p => p.patch).ToList();

        static string VersionOf(Patch patch) => OtherMods.PluginOf(patch)?.Metadata.Version.ToString();

        /// <summary>False if another installed mod breaks this one, and we don't know how to connect these versions.</summary>
        internal static bool CanWork(Decider d) => All.Where(link => link.Owner == d.Owner && TranspilersOf(link.Before, link.Method).Count > 0)
            .All(link => Deciders.PluginOf(d)?.Metadata.Version.ToString() == link.Version && TranspilersOf(link.Before, link.Method).All(p => VersionOf(p) == link.BeforeVersion));

        /// <summary>Whether every connection this mod needs is being used now.</summary>
        internal static bool Working(Decider d) => All.Where(link => link.Owner == d.Owner && TranspilersOf(link.Before, link.Method).Count > 0)
            .All(link => RunsFirst(link.Owner, link.Before));

        /// <summary>Uses each connection that's needed, and undoes the others. It's fine to call this more than once. Call it
        /// after patches have been switched, because a patch that's put back doesn't keep its connection.</summary>
        internal static void Apply(bool on)
        {
            foreach (var link in All)
            {
                var decider = Deciders.All.First(d => d.Owner == link.Owner);
                var others = TranspilersOf(link.Before, link.Method);
                foreach (var patch in TranspilersOf(link.Owner, link.Method))
                {
                    bool needed = on && others.Count > 0 && Deciders.Supported(decider);
                    if (needed && !CanWork(decider))
                    {
                        Support.Warn($"{decider.Name} {VersionOf(patch)} with Scrap Insurance {VersionOf(others[0])} isn't supported, so {decider.Name} might not work. We only know how to connect {link.Version} and {link.BeforeVersion}.");
                        needed = false;
                    }
                    Move(decider, link, patch, needed);
                }
            }
        }

        static void Move(Decider decider, RunFirst link, Patch patch, bool first)
        {
            string kind = Deciders.Kind.Transpiler.ToString();
            var wanted = PatchOrder.PutBack(link.Method, kind, patch, first ? link.Before : null);
            if (new HashSet<string>(patch.before).SetEquals(wanted.before) && new HashSet<string>(patch.after).SetEquals(wanted.after)) return;
            var harmony = new Harmony(link.Owner);
            try
            {
                harmony.Unpatch(link.Method, patch.PatchMethod);
                harmony.Patch(link.Method, null, null, wanted, null, null);
                Plugin.Log.LogInfo($"{decider.Name}: its transpiler on {link.Method.Name} {(first ? "now runs before" : "is back in its usual place with")} {link.Before}'s");
            }
            catch (Exception e)
            {
                Deciders.Fail(decider, link.Method, first ? "connect" : "move back", Deciders.Kind.Transpiler, e);
            }
        }

        /// <summary>True if this mod's transpilers run before the other mod's, in the order Harmony really uses.</summary>
        internal static bool RunsFirst(string owner, string before)
        {
            var info = Harmony.GetPatchInfo(Deciders.EndOfRound);
            var all = info.Transpilers.ToArray();
            var order = PatchProcessor.GetSortedPatchMethods(Deciders.EndOfRound, all).Select(m => all.First(p => p.PatchMethod == m).owner).ToList();
            return order.Contains(owner) && order.Contains(before) && order.LastIndexOf(owner) < order.IndexOf(before);
        }
    }
}
