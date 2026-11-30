using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace FiringTeamWipePatcher
{
    /// <summary>The "firing" command at the ship's terminal.</summary>
    internal class Menu : InteractiveTerminalApplication<CursorElement>
    {
        const int PerPage = 9;
        string pin = "";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<Menu>("firing", false);

        public override void Initialization()
        {
            Options.LastAnswer = "";
            Main(0);
        }

        static CursorElement Line(string name, Action action) => CursorElement.Create(name, "", action);

        void Show(string title, ITextElement text, List<CursorElement> lines)
        {
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(title, new[] { text, TextElement.Create(" "), menu }), menu, false);
        }

        void Show(string title, string text, List<CursorElement> lines) => Show(title, TextElement.Create(text), lines);

        /// <summary>One page of a list, with the lines for the other pages.</summary>
        static List<CursorElement> Page(List<CursorElement> all, int page, Action<int> show)
        {
            var lines = all.Skip(page * PerPage).Take(PerPage).ToList();
            if ((page + 1) * PerPage < all.Count) lines.Add(Line("More", () => show(page + 1)));
            if (page > 0) lines.Add(Line("Earlier", () => show(page - 1)));
            return lines;
        }

        void Main(int page)
        {
            var leave = Line("Leave", () => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject));
            var options = Safety.Off != null ? null : Options.ForMenu();
            if (options == null || options.Count == 0)
            {
                Show(Plugin.Name, Safety.Off ?? (options == null ? "The host doesn't have this mod." : "There's nothing to change. This mod needs other mods that change what happens when everyone dies or you're fired."),
                    new List<CursorElement> { leave });
                return;
            }
            var lines = Page(options.Select(o => o.Section).Distinct().Select(s => Line(s, () => Section(s, 0))).ToList(), page, Main);
            lines.Add(Line("Enter the PIN", () => { pin = ""; EnterPin(); }));
            lines.Add(leave);
            string warnings = Settings.IsHost ? string.Join("\n", Support.Warnings.Select(w => "! " + w)) : "";
            Show(Plugin.Name, (warnings == "" ? "" : warnings + "\n\n") + "Pick which mod is in charge, or change another mod's settings.", lines);
        }

        static List<Shown> In(string section) => (Options.ForMenu() ?? new List<Shown>()).Where(o => o.Section == section).ToList();

        void Section(string section, int page)
        {
            var all = In(section).Select(o => Line($"{o.Label}: {o.Value}", () => Choose(section, o.Id, page))).ToList();
            var lines = Page(all, page, p => Section(section, p));
            lines.Add(Line("Back", () => Main(0)));
            Show(section, "Pick one to see more or change it.", lines);
        }

        void Choose(string section, string id, int page)
        {
            var option = In(section).FirstOrDefault(o => o.Id == id);
            if (option == null) { Section(section, page); return; }
            var lines = option.Choices.Select(c => Line(c == option.Value ? c + "  (now)" : c, () => Change(option, c, page))).ToList();
            if (double.TryParse(option.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double now))
                lines.AddRange(option.Steps.Select(s => Line((s > 0 ? "+" : "") + s.ToString(CultureInfo.InvariantCulture),
                    () => Change(option, (now + s).ToString("R", CultureInfo.InvariantCulture), page))));
            bool canChange = lines.Count > 0;
            lines.Add(Line("Back", () => Section(section, page)));
            string fixedText = !canChange && section != Options.InCharge ? "\n\nThis can only be changed in its config file." : "";
            Show(section, $"{option.Label}: {option.Value}\n\n{option.Note}{fixedText}", lines);
        }

        void Change(Shown option, string value, int page)
        {
            Options.LastAnswer = "Asking the host...";
            Net.SendAsk(new Ask { Id = option.Id, Value = value, Pin = pin });
            Show(Plugin.Name, new Answer(), new List<CursorElement>
            {
                Line("Change it again", () => Choose(option.Section, option.Id, page)),
                Line("Back", () => Section(option.Section, page)),
            });
        }

        /// <summary>A guest's answer comes from the host a moment later, so read it each time the screen is drawn.</summary>
        class Answer : ITextElement { public string GetText(int length) => TextElement.Create(Options.LastAnswer).GetText(length); }

        void EnterPin()
        {
            var lines = Enumerable.Range(0, 10).Select(n => Line(n.ToString(), () => { if (pin.Length < 12) pin += n; EnterPin(); })).ToList();
            lines.Add(Line("Done", () => Main(0)));
            lines.Add(Line("Clear", () => { pin = ""; EnterPin(); }));
            Show("Enter the PIN", "PIN: " + new string('*', pin.Length) + "\nIt's checked when you change something.", lines);
        }
    }
}
