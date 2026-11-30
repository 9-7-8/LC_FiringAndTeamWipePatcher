using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace FiringTeamWipePatcher
{
    // roster.json, which explains what each part means. This file doesn't use the game, so tools/plan_test can test it.

    internal class Roster
    {
        public Dictionary<string, RosterMod> Mods { get; set; }
        public List<RosterLine> Lines { get; set; }
        /// <summary>For each event, whether switching off every supported mod has been tested.</summary>
        [JsonProperty("normal_game")] public Dictionary<string, string> NormalGame { get; set; }

        internal static Roster Read(string json) => JsonConvert.DeserializeObject<Roster>(json);
    }

    internal class RosterMod
    {
        public string Plugin { get; set; }
        public string Harmony { get; set; }
        public string Page { get; set; }
        /// <summary>"tested" if its patches have been switched off and put back in a game test.</summary>
        public string Off { get; set; }
    }

    internal class RosterLine
    {
        public string Id { get; set; }
        public string When { get; set; }
        public string Label { get; set; }
        public string Kind { get; set; }
        public List<RosterChoice> Choices { get; set; } = new List<RosterChoice>();
        public List<RosterEntry> By { get; set; } = new List<RosterEntry>();

        internal bool IsChoice => Kind == "choice";
        internal IEnumerable<RosterEntry> Entries => IsChoice ? Choices.SelectMany(c => c.By) : By;
    }

    internal class RosterChoice
    {
        public string Id { get; set; }
        public string Text { get; set; }
        [JsonProperty("normal_game")] public bool NormalGame { get; set; }
        public List<RosterEntry> By { get; set; } = new List<RosterEntry>();
    }

    internal class RosterEntry
    {
        public string Mod { get; set; }
        public RosterFix Fix { get; set; }
        public string Status { get; set; }
        public string Text { get; set; }
        public string Value { get; set; }
        public string Unit { get; set; }
        public string Start { get; set; }
        public Dictionary<string, string> Set { get; set; } = new Dictionary<string, string>();
        public List<RosterSetting> Settings { get; set; } = new List<RosterSetting>();
        public List<RosterExtra> And { get; set; } = new List<RosterExtra>();

        internal bool Blocked => Status == "blocked";
    }

    /// <summary>With that other mod installed, this only works with our fix, and only for these exact plugin versions.</summary>
    internal class RosterFix
    {
        public string With { get; set; }
        public string Version { get; set; }
        public string Other { get; set; }
    }

    internal class RosterSetting
    {
        public string At { get; set; }
        public string Unit { get; set; }
        public string Label { get; set; }
        public string Note { get; set; }
        /// <summary>From reading its code, it's used when the event happens, so a change works in the lobby.</summary>
        public bool Live { get; set; }
        /// <summary>Methods (Type|Method) whose transpilers read it, so they have to be rebuilt after a change.</summary>
        public string[] Rebuild { get; set; } = new string[0];
    }

    /// <summary>More text for a result, if another setting changes it.</summary>
    internal class RosterExtra
    {
        public string At { get; set; }
        public string Is { get; set; }
        public string Not { get; set; }
        public string Unit { get; set; }
        public string Text { get; set; }
    }

    /// <summary>What happens to one thing. The choice is null if we can't tell.</summary>
    internal class Outcome
    {
        public RosterChoice Choice;
        public RosterEntry Entry;
        public string Text;
    }

    /// <summary>How to get a choice: which mod decides (null is the normal game), its settings, and what else would change.</summary>
    internal class Plan
    {
        public string Mod, Text;
        public Dictionary<string, string> Set;
        public List<string> Changes;
        /// <summary>How much else would change. Losing a choice completely costs much more than a small difference in it.</summary>
        public int Cost;
    }

    /// <summary>Works out what happens to each thing in one event, and how to change one without changing the others. One mod
    /// decides each event. A choice works if a mod that's ready can do it, or it doesn't affect that thing and the normal game
    /// can. A change to anything else is always listed, so it can't happen without being agreed to.</summary>
    internal class Planner
    {
        internal readonly List<RosterLine> Lines;
        readonly List<string> leaders;
        readonly Func<string, string, string> read;
        readonly Func<string, string, string, string> tidy;
        readonly Func<RosterEntry, bool> ready, works;
        readonly bool normalReady, unsure;

        /// <summary>The mod that's deciding now, or null for the normal game. Not used if we can't tell.</summary>
        readonly string deciding;
        internal readonly Dictionary<RosterLine, Outcome> Now;

        /// <param name="leaders">The mods that can decide this event, in their default order.</param>
        /// <param name="unsure">What to say if we can't tell what will happen, or null if we can.</param>
        /// <param name="read">A setting's value (mod, section|key), or null if it isn't there.</param>
        /// <param name="tidy">A value (mod, section|key, value) as that setting would write it, or null if it can't be that.</param>
        /// <param name="ready">Whether an entry has been tested.</param>
        /// <param name="works">False if another installed mod breaks it, and we can't fix that.</param>
        /// <param name="normalReady">Whether every supported mod can be switched off.</param>
        internal Planner(Roster roster, string when, IEnumerable<string> leaders, string deciding, string unsure,
            Func<string, string, string> read, Func<string, string, string, string> tidy, Func<RosterEntry, bool> ready, Func<RosterEntry, bool> works, bool normalReady)
        {
            Lines = roster.Lines.Where(l => l.When == when && l.IsChoice).ToList();
            this.leaders = leaders.ToList();
            this.deciding = deciding;
            this.read = read;
            this.tidy = tidy;
            this.ready = e => ready(e) && works(e);
            this.works = works;
            this.normalReady = normalReady;
            this.unsure = unsure != null;
            Now = unsure == null ? Outcomes(deciding, new Dictionary<string, string>())
                : Lines.ToDictionary(l => l, l => new Outcome { Text = unsure });
        }

        static List<(RosterChoice choice, RosterEntry entry)> EntriesOf(RosterLine line, string mod) =>
            line.Choices.SelectMany(c => c.By.Where(e => e.Mod == mod && !e.Blocked).Select(e => (c, e))).ToList();

        string Value(string mod, string at, Dictionary<string, string> set) => set.TryGetValue(at, out string v) ? v : read(mod, at);

        bool Matches(string mod, string at, string wanted, Dictionary<string, string> set)
        {
            string value = Value(mod, at, set), want = tidy(mod, at, wanted);
            return value != null && want != null && value == want;
        }

        /// <summary>What would happen with this mod deciding, if these settings were changed.</summary>
        Dictionary<RosterLine, Outcome> Outcomes(string mod, Dictionary<string, string> set) => Lines.ToDictionary(l => l, l => OutcomeOf(l, mod, set));

        Outcome OutcomeOf(RosterLine line, string mod, Dictionary<string, string> set)
        {
            var entries = mod == null ? new List<(RosterChoice choice, RosterEntry entry)>() : EntriesOf(line, mod);
            if (entries.Count == 0)
            {
                var normal = line.Choices.Single(c => c.NormalGame);
                return new Outcome { Choice = normal, Text = normal.Text };
            }
            // if more than one fits, use the one that says the most about its settings
            var (choice, entry) = entries.Where(x => x.entry.Set.All(s => Matches(mod, s.Key, s.Value, set)))
                .OrderByDescending(x => x.entry.Set.Count).FirstOrDefault();
            if (entry != null && !works(entry)) return new Outcome { Text = "Not sure: another mod might be stopping it" };
            return entry == null ? new Outcome { Text = "Not sure: it depends on the mod's other settings" }
                : new Outcome { Choice = choice, Entry = entry, Text = Describe(choice, entry, set) };
        }

        /// <summary>The choice's text, with the mod's real values.</summary>
        internal string Describe(RosterChoice choice, RosterEntry entry, Dictionary<string, string> set)
        {
            string text = entry.Text ?? choice.Text;
            if (entry.Value != null) text = text.Replace("{value}", Show(Value(entry.Mod, entry.Value, set), entry.Unit));
            foreach (var extra in entry.And)
            {
                string value = extra.At == null ? "" : Value(entry.Mod, extra.At, set);
                if (value == null || (extra.Is != null && !Matches(entry.Mod, extra.At, extra.Is, set))
                    || (extra.Not != null && Matches(entry.Mod, extra.At, extra.Not, set))) continue;
                text += extra.Text.Replace("{value}", Show(value, extra.Unit));
            }
            return text;
        }

        internal static string Show(string value, string unit)
        {
            if (value == null) return "?";
            if (unit == null || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return value;
            return Math.Round(unit == "fraction" ? n * 100 : n, 2).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>The way to get this choice that changes the least of everything else, or null if there isn't one that's ready.
        /// If there's a tie, it keeps the mod that's already deciding, then goes by the default order.</summary>
        internal Plan For(RosterLine line, RosterChoice choice)
        {
            var mods = leaders.OrderBy(m => m == deciding ? 0 : 1).Select(m => m).ToList(); // a stable sort
            if (normalReady) mods.Insert(deciding == null ? 0 : mods.Count, null);
            return mods.Select(m => Try(m, line, choice)).Where(p => p != null).OrderBy(p => p.Cost).FirstOrDefault();
        }

        Plan Try(string mod, RosterLine line, RosterChoice choice)
        {
            var set = new Dictionary<string, string>();
            var entries = mod == null ? new List<(RosterChoice choice, RosterEntry entry)>() : EntriesOf(line, mod);
            if (entries.Count == 0)
            {
                if (!choice.NormalGame) return null;
            }
            else
            {
                var entry = entries.FirstOrDefault(x => x.choice == choice && ready(x.entry)).entry;
                if (entry == null || !Add(set, mod, entry.Set)) return null;
                // its amount might make it a different choice (a 100% chance is "all of it is saved"), so start from one that doesn't
                if (entry.Start != null && OutcomeOf(line, mod, set).Choice != choice)
                    if (!Add(set, mod, new Dictionary<string, string> { [entry.Value] = entry.Start })) return null;
            }
            if (OutcomeOf(line, mod, set).Choice != choice) return null;

            var changes = Changed(line, mod, set);
            foreach (var other in changes.ToList())
            {
                var entry = mod == null || Now[other].Choice == null ? null
                    : EntriesOf(other, mod).FirstOrDefault(x => x.choice == Now[other].Choice && ready(x.entry)).entry;
                var more = new Dictionary<string, string>(set);
                if (entry == null || !Add(more, mod, entry.Set) || OutcomeOf(line, mod, more).Choice != choice) continue;
                var fewer = Changed(line, mod, more);
                if (Cost(fewer, mod, more) >= Cost(changes, mod, set) || fewer.Except(changes).Any()) continue;
                set = more;
                changes = fewer;
            }
            // every result has to be ready, not just the one that was picked, unless it's staying exactly as it is
            foreach (var l in Lines)
            {
                var after = OutcomeOf(l, mod, set);
                bool same = mod == deciding && !unsure && after.Text == Now[l].Text && after.Choice == Now[l].Choice;
                if (!same && (after.Choice == null || (after.Entry != null && !ready(after.Entry)))) return null;
            }
            return new Plan
            {
                Cost = Cost(changes, mod, set), Mod = mod, Set = set.Where(s => read(mod, s.Key) != s.Value).ToDictionary(s => s.Key, s => s.Value), Text = OutcomeOf(line, mod, set).Text,
                Changes = changes.Select(l => $"{l.Label}: {OutcomeOf(l, mod, set).Text}").ToList(),
            };
        }

        /// <summary>What would change if the mod that's deciding had this setting changed, apart from the line it's inside.</summary>
        internal List<string> ChangedBy(string at, string value, string except)
        {
            var set = new Dictionary<string, string> { [at] = value };
            return unsure ? new List<string>() : Lines.Where(l => l.Id != except && OutcomeOf(l, deciding, set).Text != Now[l].Text)
                .Select(l => $"{l.Label}: {OutcomeOf(l, deciding, set).Text}").ToList();
        }

        /// <summary>The other lines that would be different. It compares their text, so a different amount counts too.</summary>
        List<RosterLine> Changed(RosterLine line, string mod, Dictionary<string, string> set) =>
            Lines.Where(l => l != line && OutcomeOf(l, mod, set).Text != Now[l].Text).ToList();

        int Cost(List<RosterLine> changes, string mod, Dictionary<string, string> set) =>
            changes.Sum(l => OutcomeOf(l, mod, set).Choice == Now[l].Choice ? 1 : 100);

        /// <summary>Adds the settings something needs. False if one isn't there, can't be that, or already has to be something else.</summary>
        bool Add(Dictionary<string, string> set, string mod, Dictionary<string, string> wanted)
        {
            foreach (var s in wanted)
            {
                string now = read(mod, s.Key), value = tidy(mod, s.Key, s.Value);
                if (now == null || value == null || (set.TryGetValue(s.Key, out string already) && already != value)) return false;
                set[s.Key] = value; // even if it's that already, so nothing else can change it
            }
            return true;
        }
    }
}
