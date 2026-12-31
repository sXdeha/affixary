using static Lens.Theme;
namespace Lens;

// Only shown before creating a new store. No clipboard reader, global hotkey or DesktopBridge is active.
internal sealed class FirstRun : Form
{
    readonly State state;
    Sheet? sheet;
    string name = "", cls = "", asc = "", level = "", customPlan = "";
    int plan, position;
    bool overlay = true, details;
    internal bool ConnectRequested;

    internal FirstRun(State state)
    {
        this.state = state;
        Text = "Affixary"; BackColor = Black; ForeColor = White; AutoScaleMode = AutoScaleMode.None;
        AutoScroll = true; StartPosition = FormStartPosition.CenterScreen; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        DarkScroll(this);
        Load += (_, _) => { Dark(this); LayoutForm(); };
        DpiChanged += (_, _) => BeginInvoke(LayoutForm);
    }

    internal void LayoutForm()
    {
        var old = sheet;
        var s = new Sheet(DeviceDpi, Black) { W = 584 }; sheet = s;
        int D(int x) => s.Px(x);
        var area = Screen.FromControl(this).WorkingArea;
        SuspendLayout();
        ClientSize = new(Math.Min(D(648), area.Width - D(32)), Math.Min(D(details ? 532 : 524), area.Height - D(68)));
        old?.Dispose();
        // The last line of the first page ends 8 above the end of its sheet. Without that room its tails were cut.
        s.Bounds = new(D(24), D(18), D(584), D(500)); Controls.Add(s);
        Backdrop.Behind(this, s, details ? 40 : 90);

        void Switch(string code) { state.UiLanguage = state.ReplyLanguage = code; Words.Apply(state); LayoutForm(); }
        s.Choices("first-language", 424, 0, 160, Words.Languages, Words.English ? 0 : 1, i => Switch(i == 0 ? "en" : "tr"), 32);

        if (!details)
        {
            s.Draws(g => g.DrawImage(Orb.Crest(D(60)), D(262), D(11), D(60), D(60)));
            s.Headline(292, 84, 560, 36, ("Affixary", false));
            var steps = Words.FirstSteps;
            s.Card(72, 146, 440, 16 + steps.Length * 34);
            for (int j = 0; j < steps.Length; j++)
            {
                s.Txt((j + 1).ToString(), 94, 156 + j * 34, 22, 16, Gold, true, 28);
                s.Txt(steps[j], 122, 156 + j * 34, 376, 16, White, false, 28);
            }
            s.Center(FocusArt.Caption(Words.PickService), 0, 280, 584, 20, 13, Muted);
            var services = Provider.All.OrderBy(p => p.Id != "google").ToArray();
            s.Choices("first-service", 72, 306, 440, services.Select(p => p.Label).ToArray(), Array.FindIndex(services, p => p.Id == state.ProviderId),
                i => { state.ProviderId = services[i].Id; LayoutForm(); }, 38);
            bool free = state.ProviderId == "google";
            s.Center(FocusArt.Caption(Words.ServiceNote(state.ProviderId)), 0, 352, 584, 20, 13, free ? Mint : Muted);
            void Begin(bool connect) { StartBlank(state); ConnectRequested = connect; DialogResult = DialogResult.OK; }
            var start = s.Button(free ? Words.FreeKey : Words.Begin, 192, 386, 200, () => Begin(free), "primary", 40);
            s.Button(free ? Words.NoKey : Words.ApiSetup, 92, 434, 190, () => Begin(!free), "", 32);
            s.Button(Words.EditLater, 302, 434, 190, () => { details = true; LayoutForm(); }, "", 32);
            // GGG asks that the player knows when an application reads the log of the game.
            s.Center(FocusArt.Caption(Words.ReadsWhat), 0, 474, 584, 18, 12, Muted);
            AcceptButton = start; ResumeLayout(true); if (Visible) s.ReleaseMarkers(); ActiveControl = start; return;
        }
        s.Txt(Words.Welcome, 0, 0, 400, 22, White, true, 32);

        var input = s.Field(Words.Name, name, 0, 58, 268, 32);
        var kind = s.Field("Class", cls, 280, 58, 194, 32);
        var lv = s.Field("Level", level, 486, 58, 98, 3, false, true);
        var mastery = s.Field("Ascendancy", asc, 0, 124, 190, 48);
        input.TextChanged += (_, _) => name = input.Text; kind.TextChanged += (_, _) => cls = kind.Text;
        lv.TextChanged += (_, _) => level = lv.Text; mastery.TextChanged += (_, _) => asc = mastery.Text;

        void Pick(string label, int x, int y, int width, string[] options, int index, Action<int> set)
        {
            s.Label(label, x, y, width);
            var button = s.Button(options[index] + "   ▾", x, y + 22, width, () => { }, "", 30);
            button.AccessibleName = label + "   " + options[index];
            button.Click += (_, _) => Home.Choose(id => { set(id); index = id; button.Text = options[id] + "   ▾"; button.AccessibleName = label + "   " + options[id]; }, options, button, current: index);
        }

        var goal = s.Field(Words.BuildGoal, customPlan == "" ? Profile.Plans[plan] : customPlan, 202, 124, 276, 80);
        goal.TextChanged += (_, _) => customPlan = goal.Text;
        var presetBtn = s.Button((Words.English ? "Presets" : "Şablon") + "  ▾", 488, 146, 96, () => { }, "", 30);
        presetBtn.Click += (_, _) => Home.Choose(id => { plan = id; customPlan = Profile.Plans[id]; goal.Text = customPlan; }, Profile.Plans, presetBtn, current: Array.IndexOf(Profile.Plans, goal.Text.Trim()));

        Pick(Words.PanelPosition, 0, 192, 190, Words.Anchors, position, id => position = id);
        Pick(Words.ReplyLocale, 202, 192, 180, Words.Languages, state.ReplyLanguage == "en" ? 0 : 1, id => state.ReplyLanguage = id == 0 ? "en" : "tr");
        s.Check("Overlay", overlay, 400, 216, 160, v => overlay = v);
        int after = s.CenterText(Words.StartNote, 292, 274, 560, 14, White) + 8;
        after = s.CenterText(Words.HelpBridge(state.ImportKey), 292, after, 560, 13, Soft) + 8;
        s.CenterText(Words.PlanNote, 292, after, 560, 13, Muted);
        s.Button(Words.Back, 0, 446, 92, () => { details = false; LayoutForm(); }, "", 36);

        var error = s.Add(new Label { Font = s.FontAt(12), ForeColor = Warn, BackColor = Color.Transparent, UseMnemonic = false }, 110, 446, 300, 44);
        AcceptButton = s.Button(Words.Start, 431, 446, 153, () =>
        {
            if (!Configure(state, name, cls, asc, level, plan, position, overlay, customPlan)) { error.Text = Words.BadHero; return; }
            ConnectRequested = state.ProviderId == "google"; DialogResult = DialogResult.OK;
        }, "primary", 36);
        ResumeLayout(true); input.Focus();
    }

    internal static void StartBlank(State state)
    {
        var p = state.Active;
        p.Name = Words.GuestName; p.Class = p.Ascendancy = p.Act = "";
        p.Plan = Profile.Plans[2]; p.PlanPending = true;
        state.ChatMode = true; state.UseApi = false;
    }

    internal static bool Configure(State state, string name, string cls, string asc, string level, int plan, int pos, bool overlay, string? customPlan = null)
    {
        int n = 0;
        string chosen = string.IsNullOrWhiteSpace(customPlan) ? ((uint)plan < Profile.Plans.Length ? Profile.Plans[plan] : "") : customPlan.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(cls) || string.IsNullOrWhiteSpace(chosen) || chosen.Length > 80 || chosen.Any(char.IsControl) ||
           level.Trim() != "" && (!int.TryParse(level, out n) || n is < 1 or > 100) ||
           (uint)plan >= Profile.Plans.Length || (uint)pos >= Positions.Length) return false;
        var p = state.Active; p.Name = name.Trim(); p.Class = cls.Trim(); p.Ascendancy = asc.Trim(); p.Level = n;
        // A goal typed over a preset keeps the scoring of that preset. The first two are attack presets too.
        p.PlanKind = Profile.Plans.Contains(chosen) || plan < 2 ? "" : Profile.KindOf(Profile.Plans[plan], "");
        p.Plan = chosen; p.PlanPending = false; p.Act = ""; state.Position = Positions[pos]; state.ShowOverlay = overlay;
        Words.Apply(state); return true;
    }
}
