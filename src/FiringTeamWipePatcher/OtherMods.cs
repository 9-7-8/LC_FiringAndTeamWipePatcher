using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json;

namespace FiringTeamWipePatcher
{
    /// <summary>A setting whose mod we've read, so we know when it's used.</summary>
    internal class KnownSetting
    {
        public string Guid, Key;
        /// <summary>Methods that the mod's transpilers change using this setting. They have to be rebuilt to notice a new value.</summary>
        public (Type type, string method)[] Rebuild = new (Type, string)[0];
    }

    internal class Found
    {
        public PluginInfo Mod;
        public ConfigEntryBase Entry;
        public KnownSetting Known;
        /// <summary>Includes the file, because a mod can have several files with the same setting names.</summary>
        public string Id => Mod.Metadata.GUID + "|" + Path.GetFileName(Entry.ConfigFile.ConfigFilePath) + "|" + Entry.Definition.Section + "|" + Entry.Definition.Key;
    }

    /// <summary>Finds other mods' settings for team deaths and being fired. It only changes one when someone asks at the
    /// terminal. The first time, it backs up the whole config file and saves the old value.</summary>
    internal static class OtherMods
    {
        const string RnD = "nine78.companyrnd";

        /// <summary>From reading each mod's code (2026-11-30), these are used when the event happens, unless they need rebuilding.
        /// Company R&D's KeepCosmetics isn't here because the mod never reads it.</summary>
        internal static readonly KnownSetting[] Known =
        {
            new KnownSetting { Guid = RnD, Key = "KeepUpgrades" },
            new KnownSetting { Guid = RnD, Key = "KeepGear" },
            new KnownSetting { Guid = RnD, Key = "KeepScrap" },
            new KnownSetting { Guid = RnD, Key = "ResearchInProgress" },
            new KnownSetting { Guid = "com.malco.lethalcompany.moreshipupgrades", Key = "Keep upgrades after quota failure" },
            new KnownSetting { Guid = "ScienceBird.ScienceBirdTweaks", Key = "Keep Worthless Scrap" },
            // these storage mods have their own lists, so they're shown but never switched off
            new KnownSetting { Guid = "ShipInventory", Key = "ChuteSafe" },
            new KnownSetting { Guid = "ShipInventory", Key = "KeepRate" },
            new KnownSetting { Guid = "ShipInventory", Key = "PersistThroughFire" },
            new KnownSetting { Guid = "org.lethalcompanymodding.shipinventoryupdated", Key = "ClearOnWipe" },
            new KnownSetting { Guid = "zigzag.SelfSortingStorage", Key = "Prevent memory reset on death" },
            new KnownSetting
            {
                Guid = "ShaosilGaming.GeneralImprovements", Key = "SaveShipFurniturePlaces",
                Rebuild = new[] { (typeof(GameNetworkManager), "ResetSavedGameValues"), (typeof(StartOfRound), "ResetShipFurniture") },
            },
        };

        // "Fired" by itself would also match things like "shells fired per burst"
        static readonly Regex AboutLosing = new Regex(
            @"\b(get|gets|getting|got|being|been|be|are|is|after|when|you're)\s+fired\b|\b(all|every)\s*(the\s+)?(players?|crew)\s+(are\s+|is\s+|have\s+|has\s+)?(dead|dies?|died)\b|\beverybody\s+dies\b|\beveryone\s+(dies|is\s+dead)\b|\b(full|entire|whole)\s+crew\s+(dies|is\s+lost)\b|\b(team|squad|crew)[\s-]*wipe\b|\bquota\s+failure\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>If a mod that patches this code has more settings than this, most probably aren't about it. Only the ones that match by their wording are shown.</summary>
        const int FewSettings = 20;

        static List<ConfigEntryBase> Entries(ConfigFile file) => file.Keys.ToList().Select(d => file[d]).ToList();

        /// <summary>The plugin's main config file, and any others kept in its main class or in objects that class holds (such as
        /// LethalUtilities' 11 files). Only the main class's static fields are read, because it has already started. Reading another
        /// class's static fields could start its code.</summary>
        static IEnumerable<ConfigFile> FilesOf(BaseUnityPlugin plugin)
        {
            var found = new HashSet<ConfigFile> { plugin.Config };
            foreach (var value in FieldsOf(plugin, true))
            {
                if (value is ConfigFile file) found.Add(file);
                else if (value is ConfigEntryBase entry) found.Add(entry.ConfigFile);
                // Unity objects can have been destroyed, and they aren't where settings are kept
                else if (!(value is UnityEngine.Object) && value.GetType().Assembly == plugin.GetType().Assembly)
                    foreach (var inside in FieldsOf(value, false))
                    {
                        if (inside is ConfigFile f) found.Add(f);
                        else if (inside is ConfigEntryBase e) found.Add(e.ConfigFile);
                    }
            }
            return found.Where(f => f != null);
        }

        static IEnumerable<object> FieldsOf(object of, bool statics)
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly | (statics ? BindingFlags.Static : 0);
            foreach (var field in of.GetType().GetFields(flags))
            {
                object value;
                try { value = field.GetValue(of); }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Couldn't read {field.DeclaringType}.{field.Name} while looking for settings: {e.Message}");
                    continue;
                }
                if (!(value is null)) yield return value;
            }
        }

        /// <summary>The plugin a patch comes from. Harmony names can't be used for this: they often don't match plugin IDs, and some are random.</summary>
        internal static PluginInfo PluginOf(Patch patch)
        {
            var assembly = patch.PatchMethod?.DeclaringType?.Assembly;
            // Never "== null" on a plugin. The game destroys the object they're on (unless BepInEx hides it), so Unity says they're all null. They still work
            return assembly == null ? null : Chainloader.PluginInfos.Values.FirstOrDefault(i => !(i.Instance is null) && i.Instance.GetType().Assembly == assembly);
        }

        /// <summary>Settings that are, or might be, about team deaths or being fired: the ones we know, ones that match by their
        /// wording, and all of them from small mods that patch the code that decides what's lost. It can't find settings
        /// that aren't in a BepInEx config file, or in files its main class doesn't hold (see FilesOf).</summary>
        internal static List<Found> Find()
        {
            var patching = new HashSet<string>(
                new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.Unlockables }.SelectMany(m => Deciders.PatchesOn(m)).Select(p => p.patch)
                .Concat(Deciders.All.SelectMany(d => d.Methods.SelectMany(m => Deciders.PatchesOn(m)).Select(p => p.patch).Where(p => p.owner == d.Owner)))
                .Concat(Deciders.SwitchedOff.Select(s => s.patch))
                .Select(PluginOf).Where(p => p != null).Select(p => p.Metadata.GUID));
            var found = new List<Found>();
            foreach (var mod in Chainloader.PluginInfos.Values)
            {
                if (mod.Instance is null || mod.Metadata.GUID == Plugin.Guid) continue;
                var entries = FilesOf(mod.Instance).SelectMany(Entries).ToList();
                bool all = patching.Contains(mod.Metadata.GUID) && entries.Count <= FewSettings;
                foreach (var e in entries)
                {
                    if (mod.Metadata.GUID == RnD && e.Definition.Key == "KeepCosmetics") continue;
                    var known = Known.FirstOrDefault(k => k.Guid == mod.Metadata.GUID && k.Key == e.Definition.Key);
                    if (known != null || all || AboutLosing.IsMatch($"{e.Definition.Section}\n{e.Definition.Key}\n{e.Description?.Description}"))
                        found.Add(new Found { Mod = mod, Entry = e, Known = known });
                }
            }
            return found;
        }

        static string Folder => Path.Combine(Paths.ConfigPath, "FiringTeamWipePatcher-backups");
        static string OriginalsFile => Path.Combine(Folder, "original-values.json");

        /// <summary>Host only. Backs up and changes a setting, then makes sure its mod will notice, if we know how. Returns null
        /// if it worked, or what went wrong.</summary>
        internal static string Set(Found found, string value)
        {
            var entry = found.Entry;
            string before = entry.GetSerializedValue();
            if (before == value) return null;
            try { Backup(entry, found.Id, before); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"{found.Id} couldn't be backed up, so it wasn't changed: {e}");
                return "it couldn't be backed up, so it wasn't changed";
            }

            entry.SetSerializedValue(value); // the mod's own SettingChanged handlers run here
            // BepInEx only logs a warning if it can't read the value, so check that it changed
            string now = entry.GetSerializedValue();
            if (now != value) return "it's still " + now;
            if (!entry.ConfigFile.SaveOnConfigSet) entry.ConfigFile.Save();

            string problem = null;
            if (found.Known != null)
                foreach (var (type, method) in found.Known.Rebuild) problem = Refresh(type, method) ?? problem;
            Plugin.Log.LogInfo($"{found.Id}: {before} -> {value}{(problem == null ? "" : $", but {problem}")}");
            return problem;
        }

        static void Backup(ConfigEntryBase entry, string id, string value)
        {
            Directory.CreateDirectory(Folder);
            string source = entry.ConfigFile.ConfigFilePath;
            // the same folders as in BepInEx/config, so two files with the same name can't get mixed up
            string relative = Path.GetRelativePath(Paths.ConfigPath, source);
            if (relative.StartsWith("..") || Path.IsPathRooted(relative)) relative = Path.Combine("elsewhere", Path.GetFileName(source));
            string copy = Path.Combine(Folder, relative);
            if (!File.Exists(copy)) // the first copy is the original, so it's never replaced
            {
                if (!File.Exists(source)) entry.ConfigFile.Save();
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(source, copy);
            }
            var originals = Originals();
            if (originals.ContainsKey(id)) return;
            originals[id] = value;
            // write a new file first, so a crash partway through can't lose the saved values
            string temp = OriginalsFile + ".new";
            File.WriteAllText(temp, JsonConvert.SerializeObject(originals, Formatting.Indented));
            if (File.Exists(OriginalsFile)) File.Replace(temp, OriginalsFile, null);
            else File.Move(temp, OriginalsFile);
        }

        /// <summary>Each changed setting's value from before we first changed it. Fails if the file can't be read, so that a
        /// damaged file is never replaced with an empty one.</summary>
        internal static Dictionary<string, string> Originals() => File.Exists(OriginalsFile)
            ? JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(OriginalsFile)) ?? throw new InvalidDataException("original-values.json is empty")
            : new Dictionary<string, string>();

        /// <summary>Makes other mods' transpilers on a method run again, so they read their settings again. When a method's
        /// patches change, HarmonyX rebuilds it from the game's original code and runs every transpiler on it. Adding and
        /// removing an empty patch is enough. It can't add a patch that a mod decided not to add at startup.</summary>
        static string Refresh(Type type, string name)
        {
            MethodBase method = AccessTools.Method(type, name);
            if (method == null) return $"{type.Name}.{name} doesn't exist any more";
            var empty = AccessTools.Method(typeof(OtherMods), nameof(Empty));
            var harmony = new Harmony(Plugin.Guid + ".refresh");
            string problem = null;
            try { harmony.Patch(method, prefix: new HarmonyMethod(empty)); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't rebuild {type.Name}.{name}: {e}");
                problem = $"{type.Name}.{name} couldn't be rebuilt, so the game needs a restart";
            }
            try { harmony.Unpatch(method, empty); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't remove the empty patch from {type.Name}.{name}: {e}");
                problem = problem ?? $"{type.Name}.{name} wasn't rebuilt properly, so the game needs a restart";
            }
            return problem;
        }

        static void Empty() { }
    }
}
