using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Unity.Netcode;

namespace SeverancePackage
{
    /// <summary>One line in the terminal menu, as it's sent to guests.</summary>
    internal class Shown
    {
        public string Id, Section, Label, Value;
        /// <summary>What it can be set to. Empty if it can only be changed in its config file.</summary>
        public string[] Choices = new string[0];
    }

    internal class Ask { public string Id, Value, Pin; }

    /// <summary>What the terminal can change, and who can change it. Only the host decides: guests ask, and their game only
    /// shows what the host sent. The PIN is never sent to guests.</summary>
    internal static class Options
    {
        internal const string Died = "When everyone dies", Fired = "When you're fired", Others = "Other mods", NotConfirmed = "Other mods (not confirmed live)";
        const int MaxTries = 5;

        static readonly string[] Percent = { "0", "5", "10", "20", "25", "30", "40", "50", "60", "70", "75", "80", "90", "100" };
        static readonly string[] YesNo = { "true", "false" };
        static readonly Dictionary<ulong, int> wrongPins = new Dictionary<ulong, int>();

        /// <summary>For guests: what the host sent, or null if the host doesn't have this mod.</summary>
        internal static List<Shown> FromHost;
        internal static string LastAnswer = "";

        internal static void NewLobby() { wrongPins.Clear(); FromHost = null; LastAnswer = ""; }

        class Entry { public Shown Shown; public ConfigEntryBase Config; public string OtherId; }

        static Entry Own(string section, string label, ConfigEntryBase e, string[] choices) => new Entry
        {
            Config = e, Shown = new Shown { Id = "own|" + e.Definition.Section + "|" + e.Definition.Key, Section = section, Label = label, Value = e.GetSerializedValue(), Choices = choices },
        };

        /// <summary>Host only.</summary>
        static List<Entry> All()
        {
            var list = new List<Entry>();
            foreach (bool fired in new[] { false, true })
            {
                string section = fired ? Fired : Died;
                foreach (Kind kind in Enum.GetValues(typeof(Kind)))
                    list.Add(Own(section, "Chance to lose: " + (kind == Kind.ShipUpgrades ? "ship upgrades" : kind.ToString().ToLower()) + " %", Rules.Chance(fired, kind), Percent));
                if (fired)
                {
                    list.Add(Own(section, "Chance to lose: the Cruiser %", Rules.CruiserLoss, Percent));
                    list.Add(Own(section, "Credits you keep %", Rules.CreditsKept, Percent));
                }
                else
                {
                    list.Add(Own(section, "How much of the fine to pay %", Rules.Fine, Percent));
                    list.Add(Own(section, "LGU's Scrap Keeper can save scrap", Rules.ScrapKeeperHelps, YesNo));
                }
            }
            foreach (var k in OtherMods.Known.Where(k => k.Choices != null && OtherMods.Find(k) != null))
            {
                // if we're not managing other mods, our value for this isn't the one that's used
                var choices = Rules.ChangeOtherMods.Value ? k.Choices : new string[0];
                var e = Own(Others, k.Label, Rules.Other(k), choices);
                e.Shown.Value = OtherMods.Find(k).GetSerializedValue();
                list.Add(e);
            }
            foreach (var (mod, entry) in OtherMods.Discover())
            {
                string id = mod.Metadata.GUID + "|" + entry.Definition.Section + "|" + entry.Definition.Key;
                var type = entry.SettingType;
                list.Add(new Entry
                {
                    Config = entry, OtherId = id,
                    Shown = new Shown
                    {
                        Id = "found|" + id, Section = NotConfirmed, Label = mod.Metadata.Name + ": " + entry.Definition.Key, Value = entry.GetSerializedValue(),
                        Choices = type == typeof(bool) ? YesNo : type.IsEnum ? Enum.GetNames(type) : new string[0],
                    },
                });
            }
            return list;
        }

        internal static List<Shown> ForMenu() => Rules.IsHost ? All().Select(e => e.Shown).ToList() : FromHost;

        /// <summary>Why this player can't change anything, or null if they can. Only the host's answer counts.</summary>
        static string Refuse(ulong player, string pin)
        {
            bool host = player == NetworkManager.ServerClientId;
            if (Rules.Terminal.Value == Access.Off) return "Changes at the terminal are turned off.";
            if (Rules.Terminal.Value == Access.HostOnly && !host) return "Only the host can change these.";
            if (Rules.Busy) return "You can't change these right now.";
            if (Rules.OnlyAtStartOfRun.Value && !Rules.StartOfRun) return "These can only be changed at the start of a run.";
            if (!Rules.RequirePin.Value) return null;
            wrongPins.TryGetValue(player, out int tries);
            if (tries >= MaxTries) return "Too many wrong PINs. You can try again in a new lobby.";
            if (string.IsNullOrEmpty(pin)) return "PIN needed.";
            if (pin == Rules.Pin.Value.Trim()) { wrongPins.Remove(player); return null; }
            wrongPins[player] = tries + 1;
            return "Wrong PIN.";
        }

        /// <summary>Host only. Makes a change, and returns what to tell the player.</summary>
        internal static string Change(ulong player, Ask ask)
        {
            string no = Refuse(player, ask.Pin);
            if (no != null) return no;
            var e = All().FirstOrDefault(o => o.Shown.Id == ask.Id);
            if (e == null || !e.Shown.Choices.Contains(ask.Value)) return "That can't be changed here.";
            string problem = null;
            if (e.OtherId != null) problem = OtherMods.Set(e.Config, e.OtherId, ask.Value, new (Type, string)[0]);
            else e.Config.SetSerializedValue(ask.Value); // for a setting we know, this also changes the other mod
            string now = All().FirstOrDefault(o => o.Shown.Id == ask.Id)?.Shown.Value;
            Net.SendOptions();
            if (problem != null || now != ask.Value) return $"It didn't change properly ({problem ?? "it's still " + now}). See the log.";
            return e.OtherId != null ? "Changed, but this mod might need a restart to notice." : "Changed.";
        }
    }
}
