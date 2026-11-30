using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Unity.Netcode;

namespace FiringTeamWipePatcher
{
    /// <summary>One line in the terminal menu, as it's sent to guests.</summary>
    internal class Shown
    {
        public string Id, Section, Label, Value, Note = "";
        public string[] Choices = new string[0];
        /// <summary>How much each step changes a number. Empty if it isn't a number that can be changed.</summary>
        public double[] Steps = new double[0];
    }

    internal class Ask { public string Id, Value, Pin; }

    /// <summary>What the terminal can change, and who can change it. Only the host decides: guests ask, and their game only
    /// shows what the host sent. The PIN is never sent to guests.</summary>
    internal static class Options
    {
        internal const string InCharge = "Who's in charge";
        const int MaxTries = 5;
        static readonly Dictionary<ulong, int> wrongPins = new Dictionary<ulong, int>();

        /// <summary>For guests: what the host sent, or null if the host doesn't have this mod.</summary>
        internal static List<Shown> FromHost;
        internal static string LastAnswer = "";

        internal static void NewLobby()
        {
            wrongPins.Clear();
            FromHost = null;
            Deciders.FromHost = null;
            LastAnswer = "";
        }

        class Line { public Shown Shown; public When? When; public Found Found; }

        /// <summary>Host only.</summary>
        static List<Line> All()
        {
            var lines = new List<Line>();
            foreach (When when in Enum.GetValues(typeof(When)))
            {
                var mods = Deciders.For(when);
                if (mods.Count == 0) continue;
                lines.Add(new Line
                {
                    When = when,
                    Shown = new Shown
                    {
                        Id = "in charge|" + when, Section = InCharge, Label = when == When.Fired ? "When you're fired" : "When everyone dies",
                        Value = !Settings.Enabled.Value ? "off in this mod's config" : Deciders.InCharge(when).Name,
                        Choices = Settings.Enabled.Value && mods.Count > 1 ? mods.Select(m => m.Name).ToArray() : new string[0],
                        Note = mods.Count > 1 ? "" : "It's the only supported mod that can be in charge, so there's nothing to switch.",
                    },
                });
            }
            // which events each mod can be in charge of, including mods whose patches are switched off
            var deciders = Deciders.All.Where(Deciders.Installed).SelectMany(d => d.Methods.SelectMany(m => Deciders.PatchesOn(m)).Select(p => p.patch)
                .Concat(Deciders.SwitchedOff.Select(s => s.patch)).Where(p => p.owner == d.Owner).Select(OtherMods.PluginOf)
                .Where(p => p != null).Select(p => (guid: p.Metadata.GUID, d))).Distinct().ToLookup(x => x.guid, x => x.d);
            foreach (var f in OtherMods.Find().OrderBy(f => f.Mod.Metadata.Name))
            {
                string note;
                var theirs = deciders[f.Mod.Metadata.GUID].ToList();
                if (theirs.Any(Deciders.HasPatchesOff)) note = "NOT IN USE: another mod is in charge.";
                else if (f.Known != null) note = "In use. From reading the mod's code, changes should work right away.";
                else if (theirs.Any(Deciders.Supported)) note = "This mod is in charge. It's not confirmed that changing this works without a restart.";
                else note = "This might not be about team deaths or being fired. It's not confirmed that changing it works without a restart.";
                var shown = new Shown { Id = "setting|" + f.Id, Section = f.Mod.Metadata.Name, Label = f.Entry.Definition.Key, Value = f.Entry.GetSerializedValue(), Note = note };
                Describe(f.Entry, shown);
                lines.Add(new Line { Found = f, Shown = shown });
            }
            return lines;
        }

        static void Describe(ConfigEntryBase e, Shown shown)
        {
            var type = e.SettingType;
            if (type == typeof(bool)) shown.Choices = new[] { "true", "false" };
            else if (type.IsEnum) shown.Choices = Attribute.IsDefined(type, typeof(FlagsAttribute)) ? new string[0] : Enum.GetNames(type);
            else if (type == typeof(int)) shown.Steps = new double[] { -100, -10, -1, 1, 10, 100 };
            else if (type == typeof(float) || type == typeof(double)) shown.Steps = new[] { -10, -1, -0.1, -0.01, 0.01, 0.1, 1, 10 };
        }

        internal static List<Shown> ForMenu() => Settings.IsHost ? All().Select(l => l.Shown).ToList() : FromHost;

        /// <summary>Why this player can't change anything, or null if they can. Only the host's answer counts.</summary>
        static string Refuse(ulong player, string pin)
        {
            if (Safety.Off != null) return Safety.Off;
            bool host = player == NetworkManager.ServerClientId;
            if (Settings.Terminal.Value == Access.Off) return "Changes at the terminal are turned off.";
            if (Settings.Terminal.Value == Access.HostOnly && !host) return "Only the host can change these.";
            if (Settings.Busy) return "You can't change these right now.";
            if (Settings.OnlyAtStartOfRun.Value && !Settings.StartOfRun) return "These can only be changed at the start of a run.";
            if (!Settings.RequirePin.Value) return null;
            wrongPins.TryGetValue(player, out int tries);
            if (tries >= MaxTries) return "Too many wrong PINs. You can try again in a new lobby.";
            if (string.IsNullOrEmpty(pin)) return "PIN needed.";
            if (pin == Settings.Pin.Value.Trim()) { wrongPins.Remove(player); return null; }
            wrongPins[player] = tries + 1;
            return "Wrong PIN.";
        }

        /// <summary>Host only. Makes a change, and returns what to tell the player.</summary>
        internal static string Change(ulong player, Ask ask)
        {
            string no = Refuse(player, ask.Pin);
            if (no != null) return no;
            var line = All().FirstOrDefault(l => l.Shown.Id == ask.Id);
            if (line == null || ask.Value == null) return "That can't be changed here.";
            string answer = line.When != null ? PutInCharge(line, ask.Value) : SetOther(line, ask.Value);
            Net.SendChoices();
            return answer;
        }

        static string PutInCharge(Line line, string name)
        {
            if (!line.Shown.Choices.Contains(name)) return "That can't be changed here.";
            var when = line.When.Value;
            var mod = Deciders.For(when).FirstOrDefault(d => d.Name == name);
            if (mod == null) return "That mod isn't supported.";
            Settings.InCharge(when).Value = mod.Owner; // this also switches the patches
            // check what really happened, not just the setting
            bool right = Deciders.InCharge(when) == mod && !Deciders.HasPatchesOff(mod)
                && Deciders.For(when).Where(d => d != mod).All(d => d.Methods.All(m => Deciders.PatchesOn(m).All(p => p.patch.owner != d.Owner)))
                && !Deciders.Failed.Any(f => Deciders.All.Any(d => d.When == when && d.Owner == f.owner));
            return right ? $"{mod.Name} is now in charge." : "It didn't switch properly, so mods might conflict. See the log.";
        }

        static string SetOther(Line line, string value)
        {
            var entry = line.Found.Entry;
            if (line.Shown.Choices.Length > 0) { if (!line.Shown.Choices.Contains(value)) return "That can't be changed here."; }
            else if (line.Shown.Steps.Length == 0 || (value = Number(entry, value)) == null) return "That can't be changed here.";
            string problem = OtherMods.Set(line.Found, value);
            string now = entry.GetSerializedValue();
            if (problem != null) return $"There was a problem: {problem}. It's now {now}. See the log.";
            return $"It's now {now}. {line.Shown.Note}";
        }

        /// <summary>The number as its config file would write it, inside the setting's own limits, or null if it isn't one.</summary>
        static string Number(ConfigEntryBase entry, string text)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || double.IsNaN(n) || double.IsInfinity(n)) return null;
            object value;
            try { value = Convert.ChangeType(entry.SettingType == typeof(int) ? Math.Round(n) : Math.Round(n, 4), entry.SettingType, CultureInfo.InvariantCulture); }
            catch (OverflowException) { return null; }
            if (value is float f && float.IsInfinity(f)) return null;
            var limits = entry.Description?.AcceptableValues;
            if (limits != null) value = limits.Clamp(value);
            return TomlTypeConverter.ConvertToString(value, entry.SettingType);
        }
    }
}
