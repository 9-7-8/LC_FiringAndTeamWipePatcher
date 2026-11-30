using System;
using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace SeverancePackage
{
    /// <summary>The "severance" command at the ship's terminal.</summary>
    internal class Menu : InteractiveTerminalApplication<CursorElement>
    {
        const int PerPage = 9;
        string pin = "";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<Menu>("severance", false);

        public override void Initialization()
        {
            Options.LastAnswer = "";
            Main();
        }

        static CursorElement Line(string name, Action action) => CursorElement.Create(name, "", action);

        void Show(string title, string text, List<CursorElement> lines)
        {
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(title, new ITextElement[] { TextElement.Create(text), TextElement.Create(" "), menu }), menu, false);
        }

        void Main()
        {
            var all = Options.ForMenu();
            if (all == null)
            {
                Show("Severance Package", "The host doesn't have Severance Package, so these rules aren't being used.", new List<CursorElement> { Line("Leave", Leave) });
                return;
            }
            var lines = all.Select(o => o.Section).Distinct().Select(s => Line(s, () => Section(s, 0))).ToList();
            if (Rules.IsHost) lines.Add(Line("Mods that conflict", Conflicting));
            lines.Add(Line("Enter the PIN", () => { pin = ""; EnterPin(); }));
            lines.Add(Line("Leave", Leave));
            Show("Severance Package", "What you keep and what you lose. Changes work right away.", lines);
        }

        void Leave() => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject);

        void Section(string section, int page)
        {
            var options = (Options.ForMenu() ?? new List<Shown>()).Where(o => o.Section == section).ToList();
            var lines = options.Skip(page * PerPage).Take(PerPage).Select(o => Line($"{o.Label}: {o.Value}", () => Choose(o, page))).ToList();
            if ((page + 1) * PerPage < options.Count) lines.Add(Line("More", () => Section(section, page + 1)));
            if (page > 0) lines.Add(Line("Earlier", () => Section(section, page - 1)));
            lines.Add(Line("Back", Main));
            string note = section == Options.NotConfirmed
                ? "These seem to be about the same thing, but we can't be sure. Some need a restart, so they may not work right away." : "Pick one to change it.";
            Show(section, note, lines);
        }

        void Choose(Shown option, int page)
        {
            var lines = option.Choices.Select(c => Line(c == option.Value ? c + "  (now)" : c, () => Change(option, c, page))).ToList();
            lines.Add(Line("Back", () => Section(option.Section, page)));
            Show(option.Section, option.Choices.Length > 0 ? option.Label : $"{option.Label}: {option.Value}\n\nThis can only be changed in its config file.", lines);
        }

        void Change(Shown option, string value, int page)
        {
            Options.LastAnswer = "Asking the host...";
            Net.SendAsk(new Ask { Id = option.Id, Value = value, Pin = pin });
            Answer(option.Section, page);
        }

        void Answer(string section, int page)
        {
            var text = TextElement.Create(Options.LastAnswer);
            var menu = CursorMenu<CursorElement>.Create(0, '>', new[] { Line("Back", () => Section(section, page)) });
            SwitchScreen(BoxedScreen.Create("Severance Package", new ITextElement[] { new Live(), TextElement.Create(" "), menu }), menu, false);
        }

        /// <summary>A guest's answer comes from the host a moment later, so read it each time the screen is drawn.</summary>
        class Live : ITextElement { public string GetText(int length) => TextElement.Create(Options.LastAnswer).GetText(length); }

        void EnterPin()
        {
            var lines = Enumerable.Range(0, 10).Select(n => Line(n.ToString(), () => { if (pin.Length < 12) pin += n; EnterPin(); })).ToList();
            lines.Add(Line("Done", Main));
            lines.Add(Line("Clear", () => { pin = ""; EnterPin(); }));
            Show("Enter the PIN", "PIN: " + new string('*', pin.Length) + "\nIt's checked when you change something.", lines);
        }

        void Conflicting()
        {
            string off = string.Join("\n", Conflicts.SwitchedOff.Select(o => "- " + o));
            string unknown = string.Join("\n", Conflicts.NotKnown().GroupBy(n => n.owner).Take(8).Select(g => "- " + g.Key));
            string failed = string.Join("\n", Conflicts.Failed.Select(f => $"- {f.owner} ({f.method})"));
            Show("Mods that conflict",
                (failed == "" ? "" : "These couldn't be switched off, and may still be running:\n" + failed + "\n\n")
                + (off == "" ? "No conflicting patches are switched off." : "Conflicting patches are switched off in:\n" + off)
                + (unknown == "" ? "" : "\n\nThese also change the same game code. They might not conflict:\n" + unknown),
                new List<CursorElement> { Line("Back", Main) });
        }
    }
}
