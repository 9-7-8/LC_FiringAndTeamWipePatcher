using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Netcode;

namespace SeverancePackage
{
    internal enum Access { Off, HostOnly, Everyone }
    internal enum Kind { Scrap, Gear, Decor, ShipUpgrades, Suits }

    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("WhiteSpike.InteractiveTerminalAPI")]
    [BepInDependency("zigzag.SelfSortingStorage", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.severancepackage", Name = "Severance Package", Version = "0.1.0";
        internal static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            Rules.Bind(Config);
            if (SelfTest.Wanted) SelfTest.Start();
            if (SelfTest.Control)
            {
                // none of our patches, and no changes to other mods: the menu and lobby patches make those
                Log.LogInfo($"{Name} {Version} loaded for a control test. Its rules are off");
                return;
            }
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Cupboard.Patch(harmony);
            Menu.Register();
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }

    /// <summary>What's kept and lost, and who can change it. The host's rules are the ones that count.</summary>
    internal static class Rules
    {
        static readonly Dictionary<(bool fired, Kind kind), ConfigEntry<int>> chances = new Dictionary<(bool, Kind), ConfigEntry<int>>();
        static readonly Dictionary<string, ConfigEntry<string>> others = new Dictionary<string, ConfigEntry<string>>();
        internal static ConfigEntry<string> AlwaysKeep, AlwaysLose, Pin;
        internal static ConfigEntry<bool> ScrapKeeperHelps, RequirePin, OnlyAtStartOfRun, ChangeOtherMods;
        internal static ConfigEntry<int> Fine, CreditsKept, CruiserLoss;
        internal static ConfigEntry<Access> Terminal;

        internal static void Bind(ConfigFile c)
        {
            foreach (bool fired in new[] { false, true })
                foreach (Kind kind in Enum.GetValues(typeof(Kind)))
                    chances[(fired, kind)] = c.Bind(fired ? "When you are fired" : "When everyone dies", kind + "LossChance", 0,
                        new ConfigDescription($"The chance of losing each one, in percent ({kind}). 0 keeps them all, and 100 loses them all.", new AcceptableValueRange<int>(0, 100)));
            ScrapKeeperHelps = c.Bind("When everyone dies", "ScrapKeeperHelps", true,
                "With Lategame Upgrades, its Scrap Keeper upgrade can still save scrap that these rules would lose.");
            var percent = new AcceptableValueRange<int>(0, 100);
            Fine = c.Bind("When everyone dies", "FinePercent", 100, new ConfigDescription("How much of the normal fine for dead players to pay, in percent.", percent));
            Fine.SettingChanged += (_, __) => Net.SendFine();
            CreditsKept = c.Bind("When you are fired", "CreditsKeptPercent", 0, new ConfigDescription("How many of your credits you keep, in percent. You never get fewer than a new crew starts with.", percent));
            CruiserLoss = c.Bind("When you are fired", "CruiserLossChance", 0, new ConfigDescription("The chance of losing the Cruiser on the ship's magnet, in percent. Everything in it goes with it.", percent));
            AlwaysKeep = c.Bind("Items", "AlwaysKeep", "", "Items aboard the ship that are never lost, whatever the chances. Use their names, with commas between them. This beats AlwaysLose.");
            AlwaysLose = c.Bind("Items", "AlwaysLose", "", "Items that are always lost, whatever the chances. Use their names, with commas between them.");
            Terminal = c.Bind("Terminal", "Access", Access.HostOnly, "Who can change the rules at the ship's terminal: Off, HostOnly or Everyone.");
            RequirePin = c.Bind("Terminal", "RequirePin", false, "Ask for the PIN before the rules can be changed at the terminal.");
            Pin = c.Bind("Terminal", "Pin", "0000", "The PIN, if RequirePin is on. Digits only. Everyone knows the default, so change it.");
            OnlyAtStartOfRun = c.Bind("Terminal", "OnlyAtStartOfRun", false, "Only let the terminal change the rules at the start of a run: in orbit, before the first day has passed.");
            ChangeOtherMods = c.Bind("Other mods", "ChangeOtherMods", true,
                "Change other mods' settings to match the ones below. Each config file is backed up first, in BepInEx/config/SeverancePackage-backups.");
            ChangeOtherMods.SettingChanged += (_, __) => ApplyToOtherMods();
            foreach (var k in OtherMods.Known.Where(k => k.Choices != null))
            {
                others[k.Id] = c.Bind("Other mods", k.Label.Replace(":", " -"), k.Default,
                    new ConfigDescription("Only used if that mod is installed.", new AcceptableValueList<string>(k.Choices)));
                others[k.Id].SettingChanged += (_, __) => ApplyToOtherMods();
            }
        }

        internal static ConfigEntry<int> Chance(bool fired, Kind kind) => chances[(fired, kind)];

        internal static ConfigEntry<string> Other(KnownSetting k) => others[k.Id];

        internal static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        static bool InLobby => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        /// <summary>Some mods set allPlayersDead to false while items are cleared, and one we don't know could do it before our
        /// code runs. So this also checks how many players are alive.</summary>
        internal static bool EveryoneDied => StartOfRound.Instance.allPlayersDead || StartOfRound.Instance.livingPlayers <= 0;

        /// <summary>The rolls may already have been made, so nothing can change now.</summary>
        internal static bool Busy => StartOfRound.Instance != null && (StartOfRound.Instance.firingPlayersCutsceneRunning || StartOfRound.Instance.shipIsLeaving);

        internal static bool StartOfRun => StartOfRound.Instance != null && StartOfRound.Instance.inShipPhase
            && StartOfRound.Instance.gameStats.daysSpent == 0 && TimeOfDay.Instance != null && TimeOfDay.Instance.timesFulfilledQuota == 0;

        /// <summary>Sets every other mod's setting to our value for it. Never as a guest in someone else's lobby.</summary>
        internal static void ApplyToOtherMods()
        {
            if ((InLobby && !IsHost) || Busy) return; // for guests, see Net
            Conflicts.Set(ChangeOtherMods.Value);
            if (!ChangeOtherMods.Value) return;
            foreach (var k in OtherMods.Known)
            {
                var entry = OtherMods.Find(k);
                if (entry == null) continue;
                var problem = OtherMods.Set(entry, k.Id, k.Choices == null ? k.Default : others[k.Id].Value, k.Rebuild);
                if (problem != null) Plugin.Log.LogWarning($"{k.Id}: {problem}");
            }
        }

        internal static bool Lists(ConfigEntry<string> list, string item) => list.Value.Split(',')
            .Any(n => n.Trim().Length > 0 && string.Equals(n.Trim(), item?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    // Every mod has loaded by the time the main menu opens. The lobby is checked too, in case a setting changed since then.
    [HarmonyPatch(typeof(MenuManager), "Start")]
    internal static class MenuPatch { static void Postfix() => Rules.ApplyToOtherMods(); }

    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class LobbyPatch { static void Postfix() => Rules.ApplyToOtherMods(); }
}
