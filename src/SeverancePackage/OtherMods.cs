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

namespace SeverancePackage
{
    /// <summary>A setting in another mod that we know how to change while the game is running.</summary>
    internal class KnownSetting
    {
        public string Guid, Key, Label;
        /// <summary>What it's set to on first launch, as written in its config file.</summary>
        public string Default;
        /// <summary>What the menu offers. Null if our own rules replace this setting, so it always stays at Default.</summary>
        public string[] Choices;
        /// <summary>Game methods that the mod's transpilers change using this setting. They have to be rebuilt to notice a new value.</summary>
        public (Type type, string method)[] Rebuild = new (Type, string)[0];
        public string Id => Guid + "|" + Key;
    }

    /// <summary>Changes other mods' settings so they work straight away, without restarting the game or the lobby. Most mods
    /// read their setting when it's needed, so changing it is enough. Some read it in a transpiler, which only runs when a
    /// method is patched: see Refresh. Every change is backed up first.</summary>
    internal static class OtherMods
    {
        const string RnD = "nine78.companyrnd", Lgu = "com.malco.lethalcompany.moreshipupgrades",
            ScienceBird = "ScienceBird.ScienceBirdTweaks", Storage = "zigzag.SelfSortingStorage", GI = "ShaosilGaming.GeneralImprovements",
            SaveOurLoot = "MrHydralisk.SaveOurLoot";
        static readonly string[] YesNo = { "true", "false" };

        // Company R&D's KeepCosmetics is left out because the mod never reads it.
        internal static readonly KnownSetting[] Known =
        {
            new KnownSetting { Guid = RnD, Key = "KeepUpgrades", Label = "Company R&D: keep research when fired", Default = "true", Choices = YesNo },
            new KnownSetting { Guid = RnD, Key = "KeepGear", Label = "Company R&D: keep gear effects when fired", Default = "true", Choices = YesNo },
            new KnownSetting { Guid = RnD, Key = "KeepScrap", Label = "Company R&D: keep stored items when fired", Default = "true", Choices = YesNo },
            new KnownSetting { Guid = RnD, Key = "ResearchInProgress", Label = "Company R&D: unfinished research when fired", Default = "Keep", Choices = new[] { "Keep", "Restart", "Delete" } },
            new KnownSetting { Guid = Lgu, Key = "Keep upgrades after quota failure", Label = "Lategame Upgrades: keep upgrades when fired", Default = "true", Choices = YesNo },
            // our own rules replace these
            new KnownSetting { Guid = ScienceBird, Key = "Keep Worthless Scrap", Default = "false" },
            new KnownSetting { Guid = ScienceBird, Key = "Keep Specific Scrap", Default = "false" },
            // with these, it has nothing to remove after a team death, so it doesn't list items as lost that our rules kept.
            // Its Bug Mafia isn't about team deaths, so it's left alone
            new KnownSetting { Guid = SaveOurLoot, Key = "SaveAllChance", Default = "0" },
            new KnownSetting { Guid = SaveOurLoot, Key = "SaveEachChance", Default = "1" },
            new KnownSetting { Guid = SaveOurLoot, Key = "ValueSaveEnabled", Default = "false" },
            new KnownSetting { Guid = SaveOurLoot, Key = "EquipmentLossEnabled", Default = "false" },
            new KnownSetting { Guid = Storage, Key = "Prevent memory reset on death", Default = "true" },
            new KnownSetting
            {
                Guid = GI, Key = "SaveShipFurniturePlaces", Default = "None",
                Rebuild = new[] { (typeof(GameNetworkManager), "ResetSavedGameValues"), (typeof(StartOfRound), "ResetShipFurniture") },
            },
        };

        static string Folder => Path.Combine(Paths.ConfigPath, "SeverancePackage-backups");
        static string OriginalsFile => Path.Combine(Folder, "original-values.json");

        internal static ConfigEntryBase Find(KnownSetting k)
        {
            if (!Chainloader.PluginInfos.TryGetValue(k.Guid, out var info) || info.Instance is null) return null; // see Discover
            var found = Entries(info.Instance.Config).Where(e => e.Definition.Key == k.Key).ToList();
            if (found.Count == 1) return found[0];
            // the mod may have renamed it. Never guess which one it is
            Plugin.Log.LogWarning($"{info.Metadata.Name} {info.Metadata.Version}: found {found.Count} settings called \"{k.Key}\" instead of 1, so it wasn't changed");
            return null;
        }

        static List<ConfigEntryBase> Entries(ConfigFile file) => file.Keys.ToList().Select(d => file[d]).ToList();

        /// <summary>Backs up and changes a setting, then makes sure its mod will notice. Returns null if it worked, or what
        /// went wrong. Only call this at the main menu or while hosting: a guest's files are never changed.</summary>
        internal static string Set(ConfigEntryBase entry, string id, string value, (Type type, string method)[] rebuild)
        {
            string before = entry.GetSerializedValue();
            if (before == value) return null;
            try { Backup(entry, id, before); }
            catch (Exception e) { return $"it couldn't be backed up, so it wasn't changed ({e.Message})"; }

            entry.SetSerializedValue(value); // the mod's own SettingChanged handlers run here
            // BepInEx only logs a warning if it can't read the value, so check that it changed
            if (entry.GetSerializedValue() != value) return $"it's still {entry.GetSerializedValue()}";
            if (!entry.ConfigFile.SaveOnConfigSet) entry.ConfigFile.Save();

            string problem = null;
            foreach (var (type, method) in rebuild) problem = Refresh(type, method) ?? problem;
            Plugin.Log.LogInfo($"{id}: {before} -> {value}{(problem == null ? "" : $", but {problem}")}");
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
            try
            {
                harmony.Patch(method, prefix: new HarmonyMethod(empty));
                return null;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't rebuild {type.Name}.{name}: {e}");
                return $"{type.Name}.{name} couldn't be rebuilt";
            }
            finally
            {
                try { harmony.Unpatch(method, empty); }
                catch (Exception e) { Plugin.Log.LogError($"Couldn't remove the empty patch from {type.Name}.{name}: {e}"); }
            }
        }

        static void Empty() { }

        // ---------------- settings we don't know ----------------

        // "Fired" by itself would also match things like "shells fired per burst"
        static readonly Regex AboutLosing = new Regex(
            @"\b(get|gets|getting|got|being|been|be|are|is|after|when|you're)\s+fired\b|\b(all|every)\s*(the\s+)?(players?|crew)\s+(are\s+|is\s+|have\s+|has\s+)?(dead|dies?|died)\b|\beverybody\s+dies\b|\beveryone\s+(dies|is\s+dead)\b|\bfull\s+crew\s+dies\b|\b(team|squad|crew)\s*wipe\b|\bquota\s+failure\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Other mods' settings that seem to be about being fired or everyone dying. They're only shown, and never
        /// changed unless someone picks one: we can't know what they mean, or if changing them works straight away.</summary>
        internal static List<(PluginInfo mod, ConfigEntryBase entry)> Discover()
        {
            var known = new HashSet<string>(Known.Select(k => k.Id));
            var found = new List<(PluginInfo, ConfigEntryBase)>();
            foreach (var info in Chainloader.PluginInfos.Values)
            {
                // Never "== null" here. The game destroys the object that plugins are on (unless BepInEx hides it), so Unity
                // says they're all null. Their code and settings still work
                if (info.Instance is null || info.Metadata.GUID == Plugin.Guid) continue;
                foreach (var e in Entries(info.Instance.Config))
                {
                    if (known.Contains(info.Metadata.GUID + "|" + e.Definition.Key)) continue;
                    // Company R&D's section is called "Getting fired", but nothing reads KeepCosmetics
                    if (info.Metadata.GUID == RnD && e.Definition.Key == "KeepCosmetics") continue;
                    if (AboutLosing.IsMatch($"{e.Definition.Section}\n{e.Definition.Key}\n{e.Description?.Description}")) found.Add((info, e));
                }
            }
            return found;
        }
    }
}
