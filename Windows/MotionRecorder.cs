#if VERIFY_UI
using System.Diagnostics;
using System.Drawing.Imaging;
namespace Lens;

/// <summary>
/// Records real 60fps live WinForms frames of Affixary's interactive flows
/// (Page & Build transitions, Settings live toggles & preview crossfade,
/// Decision Surface item comparisons, and Overlay F8 / content swap / GearNotice)
/// for visual inspection via encoded MP4 video. Never compiled in production builds.
/// </summary>
internal static class MotionRecorder
{
    public static void Run(string rootFolder)
    {
        Directory.CreateDirectory(rootFolder);
        bool? prevOverride = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            RecordPagesAndBuild(Path.Combine(rootFolder, "01-pages-build"));
            RecordSettings(Path.Combine(rootFolder, "02-settings"));
            RecordItemComparisons(Path.Combine(rootFolder, "03-items"));
            RecordOverlay(Path.Combine(rootFolder, "04-overlay"));
            File.WriteAllText(Path.Combine(rootFolder, "ok.txt"), "RECORDED 4 LIVE 60FPS CLIPS");
        }
        finally
        {
            ActionButton.MotionOverride = prevOverride;
        }
    }

    static Session MakeDemoSession(string dir)
    {
        Directory.CreateDirectory(dir);
        var state = new State { ChatMode = true, ShowOverlay = true, PanelScale = 100 };
        var p = state.Active;
        p.Name = "Aangully"; p.Class = "Monk"; p.Ascendancy = "Acolyte of Chayula"; p.Level = 48; p.Set = "I";
        p.Plan = "Blade of Night / Chaos dagger"; p.PlanPending = false;
        p.Totals["Fire res"] = 17; p.Totals["Cold res"] = 77; p.Totals["Lightning res"] = 75; p.Totals["Chaos res"] = 60;
        p.Totals["Dex"] = 70;
        var wornBoots = Reader.Parse("Item Class: Boots\nRarity: Rare\nDragon Stride\nVelvet Slippers\n--------\nEnergy Shield: 24\n--------\nItem Level: 44\n--------\n+42 to maximum Life\n10% increased Movement Speed\n+8% to Cold Resistance\n+6 to Dexterity");
        p.Record("Boots", wornBoots);
        var p2 = new Profile { Name = "Vespera", Class = "Ranger", Ascendancy = "Deadeye", Level = 62, Set = "I", Plan = "Lightning Arrow", PlanPending = false };
        p2.Totals["Fire res"] = 75; p2.Totals["Cold res"] = 78; p2.Totals["Lightning res"] = 76; p2.Totals["Chaos res"] = 45;
        state.Profiles.Add(p2);

        var app = new Session(new Store(dir), state, () => "") { TestBridge = true };
        var r1 = new LootReply("Storm Trail", "AL", "Movement Speed ve Cold Resistance artışı belirgin; bütçene uyuyorsa al.",
            "+15% Movement Speed, +22% Cold Resistance", "-12 Life")
        { Slot = "Boots", Candidate = 1, Price = "1.250 Gold", Milliseconds = 1400 };
        var r2 = new LootReply("Soul Stinger", "KONTROL", "Weapon DPS ciddi artar ancak satıcı fiyatını kontrol et.",
            "+40,9 Weapon DPS, +9 Intelligence", "-9 Dexterity")
        { Slot = "Off I", Candidate = 2, Price = "", Milliseconds = 1400 };
        var r3 = new LootReply("Iron Loop", "SAT", "Bu Ring için Gold harcama; Fire Resistance açığını kapatmıyor.",
            "+14 Mana", "-18% Fire Resistance")
        { Slot = "Ring R", Candidate = 3, Price = "830 Gold", Milliseconds = 1400 };
        app.Replies.AddRange([r1, r2, r3]);
        app.AnswerText = "GPT  /  Storm Trail  /  Demo";
        return app;
    }

    /// <summary>
    /// Plays every movement in shown windows and writes, for each one, how long the action blocked the interface,
    /// how much time had passed before its first frame, how many frames it got and the longest pause between two.
    /// </summary>
    public static void Time(string target)
    {
        var lines = new List<string>();
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-motion-" + Guid.NewGuid().ToString("N"));
        void Wait(int ms) { for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); } }
        string at = "";
        void Try(string name, Action act, int ms = 520)
        {
            var log = MotionClock.Log = [];
            double begun = MotionClock.NowMs;
            act();
            double block = MotionClock.NowMs - begun;
            Wait(ms);
            MotionClock.Log = null;
            foreach (var one in log.GroupBy(x => x.Who))
            {
                var frames = one.Where(x => !x.Start).ToArray();
                double from = one.Where(x => x.Start).Select(x => x.At).DefaultIfEmpty(begun).First();
                if (frames.Length == 0) { lines.Add($"{at} | {name} | {one.Key} | NO FRAME"); continue; }
                double gap = frames.Zip(frames.Skip(1)).Select(p => p.Second.At - p.First.At).DefaultIfEmpty(0).Max();
                lines.Add($"{at} | {name} | {one.Key} | block {block:F0} | lost {frames[0].At - from:F0} | frames {frames.Length} | gap {gap:F0} | cost {frames.Max(x => x.Cost):F1}");
            }
        }
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            foreach (var (w, h) in new[] { (928, 624), (2560, 1400) })
            {
                // LENS_SIZE=928 or 2560 measures one window size alone.
                if (Environment.GetEnvironmentVariable("LENS_SIZE") is { Length: > 0 } one && one != w.ToString()) continue;
                using var app = MakeDemoSession(Path.Combine(root, w.ToString()));
                using var home = ShowRealHome(app, 0, w, h);
                app.Window = home;
                Wait(400);
                for (int round = 1; round <= (w < 1000 ? 2 : 1); round++)
                {
                    at = $"{w} r{round}";
                    // Something new on a page that is open: a verdict, the gear in a slot, the next goal.
                    var usual = app.Replies.ToArray();
                    LootReply News(string name, bool wear) => new(name, wear ? "TAK" : "KORU", "Movement Speed ve Cold Resistance artıyor.", "+15% Movement Speed, +22% Cold Resistance", "-12 Life") { Slot = "Boots", Candidate = 1 };
                    void Tell(LootReply one) { app.Replies.Clear(); app.Replies.Add(one); home.RefreshPage(); }
                    Try("news verdict", () => Tell(News("Trail " + round, true)), 900);
                    Try("news next", () => Tell(News("Step " + round, false)), 900);
                    home.OpenSlot("Boots"); Wait(700);
                    Try("news gear", () => { app.P.Record("Boots", Reader.Parse($"Item Class: Boots\nRarity: Rare\nNew Trail {round}{w}\nVelvet Slippers\n--------\nEnergy Shield: 2{round}\n--------\nItem Level: 44\n--------\n+4{round} to maximum Life")); home.RefreshPage(); }, 1100);
                    app.Replies.Clear(); app.Replies.AddRange(usual); home.Go(0, fromKeyboard: false); Wait(500);
                    if (Environment.GetEnvironmentVariable("LENS_ONLY") == "news") continue;
                    Try("build page", () => home.Go(7, fromKeyboard: false), 900);
                    Try("character", () => app.SwitchProfile(round % 2), 700);
                    Try("history page", () => home.Go(8, fromKeyboard: false));
                    Try("home page", () => home.Go(0, fromKeyboard: false));
                    home.ExerciseOfferFlow((a, _) => Try("item", a));
                    var dock = home.TestDock;
                    Try("dock hover", () => dock.TestPointer(dock.Width / dock.TestUnit / 2, GearDock.FullHeight - 40));
                    Try("dock leave", dock.TestLeave);
                    Try("dock slot", () => { var t = dock.Tiles[2]; dock.TestClick(t.Left + t.Size / 2, GearDock.FullHeight - 40); });
                    home.Go(0, fromKeyboard: false); Wait(500);
                    Try("compact", () => home.SetCompact(true));
                    Try("full", () => { home.SetCompact(false); });
                    AnimatedMenu? menu = null;
                    Try("menu", () => { var m = new AnimatedMenu { AutoClose = false }; menu = m; m.Items.Add("a"); m.Items.Add("b"); m.Closed += (_, _) => home.BeginInvoke(m.Dispose); m.Show(home, 40, 60); }, 400);
                    menu?.Close();
                    Try("settings page", () => home.Go(4, fromKeyboard: false));
                    int n = 0;
                    home.ExerciseSettingsFlow((a, _) => Try("settings " + ++n, a));
                    home.Go(0, fromKeyboard: false); Wait(400);
                    var cards = Session.DemoCards();
                    using var pop = new Popup(app, null, "GPT  /  ", cards) { TestOffscreen = true, TestAnimation = true, Demo = true };
                    Try("panel opens", pop.Display);
                    Try("panel F8", pop.ToggleDetails);
                    Try("panel F8 back", pop.ToggleDetails);
                    Try("panel next", () => pop.Turn(1));
                    Try("panel closes", pop.DismissPanel, 300);
                    var notice = new GearNotice("Boots", "Dragon Stride", "Storm Trail", "Aangully", Words.GearUpdatedTitle, Words.GearReplacedDetail("Storm Trail", "Dragon Stride"), false, false, false);
                    using (var told = new Popup(app, null, "") { Notice = notice, TestOffscreen = true, TestAnimation = true }) Try("notice", told.Display, 400);
                    using (var wait = new Popup(app, null, Popup.Pending) { TestOffscreen = true, TestAnimation = true })
                    {
                        wait.Display(); Wait(400);
                        // The light of a running request, seen as the moments at which it stands somewhere else.
                        var seen = new List<double>(); float last = -1;
                        var cpu = Process.GetCurrentProcess().TotalProcessorTime;
                        for (double end = MotionClock.NowMs + 700; MotionClock.NowMs < end;)
                        {
                            Application.DoEvents(); Thread.Sleep(1);
                            if (wait.TracePhase != last) { last = wait.TracePhase; seen.Add(MotionClock.NowMs); }
                        }
                        lines.Add($"{at} | request light | Popup | block 0 | lost 0 | frames {seen.Count} | gap {seen.Zip(seen.Skip(1)).Select(p => p.Second - p.First).DefaultIfEmpty(0).Max():F0} | cost 0 | cpu {(Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds:F0}");
                    }
                    if (w < 1000)
                    {
                        home.ClientSize = new(w, 460); home.Go(7, fromKeyboard: false); Wait(600);
                        Try("glide", () => home.TestGlide(400));
                        home.ClientSize = new(w, h);
                    }
                }
                home.Close();
            }
        }
        catch (Exception e) { lines.Add(e.ToString()); }
        ActionButton.MotionOverride = old;
        File.WriteAllLines(target, lines);
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    /// <summary>Writes what happens between a press and the first pictures of the answer to it, step by step.</summary>
    public static void Waits(string target)
    {
        var lines = new List<string>();
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-waits-" + Guid.NewGuid().ToString("N"));
        void Wait(int ms) { for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); } }
        void Try(string name, Action act, int ms = 600)
        {
            GC.Collect(); Wait(30);
            var marks = MotionClock.Marks = [];
            double begun = MotionClock.NowMs;
            act();
            double block = MotionClock.NowMs - begun;
            Wait(ms);
            MotionClock.Marks = null;
            // The long steps by name, the frames as one row of gaps.
            var shown = marks.Where(m => m.Name == "shown").Select(m => m.At - begun).ToArray();
            var gaps = shown.Prepend(0).Zip(shown).Select(p => p.Second - p.First).ToArray();
            lines.Add($"{name} | block {block:F0} | first frame {shown.FirstOrDefault():F0} | longest gap after it {gaps.Skip(1).DefaultIfEmpty().Max():F0} | frames {shown.Length}");
            lines.Add("   gaps: " + string.Join(" ", gaps.Take(26).Select(g => g.ToString("F0"))));
            // What the frames of the movement itself are made of.
            var sums = new Dictionary<string, (double Ms, int N)>(); var open = new Dictionary<string, double>();
            foreach (var m in marks)
            {
                if (m.Name.EndsWith(" end")) { var k = m.Name[..^4]; if (open.Remove(k, out double at)) { var s = sums.GetValueOrDefault(k); sums[k] = (s.Ms + m.At - at, s.N + 1); } }
                else if (m.Name == "ticked") { if (open.Remove("tick", out double at)) { var s = sums.GetValueOrDefault("all ticks"); sums["all ticks"] = (s.Ms + m.At - at, s.N + 1); } open["present"] = m.At; }
                else if (m.Name == "shown") { if (open.Remove("present", out double at)) { var s = sums.GetValueOrDefault("all paints"); sums["all paints"] = (s.Ms + m.At - at, s.N + 1); } }
                else open[m.Name] = m.At;
            }
            lines.Add("   parts: " + string.Join(", ", sums.OrderByDescending(s => s.Value.Ms).Select(s => $"{s.Key} {s.Value.N}x{s.Value.Ms / s.Value.N:F1}={s.Value.Ms:F0}")));
            double was = begun; var steps = new List<string>();
            foreach (var m in marks.Where(m => m.At - begun < 420)) { if (m.At - was >= 2.5 && m.Name is not ("tick")) steps.Add($"{m.Name} +{m.At - was:F0} @{m.At - begun:F0}"); was = m.At; }
            lines.Add("   steps: " + string.Join(" | ", steps.Take(40)));
            // Everything of the first moment and of the longest wait after it, a run of the same name as one.
            string Told(double a, double b)
            {
                var row = new List<string>(); string last = ""; int runs = 0; double at = a, from = a;
                foreach (var m in marks.Where(m => m.At >= a && m.At <= b).Append((At: b, Name: "")))
                {
                    string k = m.Name.EndsWith(" end") ? m.Name[..^4] : m.Name;
                    if (k != last) { if (last != "") row.Add($"{last}{(runs > 2 ? "x" + runs / 2 : "")} +{at - from:F1} @{at - begun:F0}"); last = k; runs = 0; from = at; }
                    runs++; at = m.At;
                }
                return string.Join(" | ", row);
            }
            lines.Add("   early: " + Told(begun, begun + 110));
            foreach (int i in Enumerable.Range(4, Math.Max(0, gaps.Length - 4)).Where(i => gaps[i] > 17).OrderByDescending(i => gaps[i]).Take(2))
                lines.Add($"   wait of {gaps[i]:F0}: " + Told(begun + shown[i - 1], begun + shown[i]));
        }
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            foreach (var (w, h) in new[] { (928, 624), (2560, 1400) })
            {
                if (Environment.GetEnvironmentVariable("LENS_SIZE") is { Length: > 0 } one && one != w.ToString()) continue;
                using var app = MakeDemoSession(Path.Combine(root, w.ToString()));
                using var home = ShowRealHome(app, 0, w, h);
                app.Window = home;
                Warmup.Start(); Wait(3000);
                for (int round = 1; round <= 2; round++)
                {
                    lines.Add($"==== {w} round {round}");
                    if (Environment.GetEnvironmentVariable("LENS_ONLY") == "settings")
                    {
                        home.Go(4, fromKeyboard: false); Wait(600); int k = 0;
                        home.ExerciseSettingsFlow((a, _) => Try("settings " + ++k, a));
                        home.Go(0, fromKeyboard: false); Wait(500);
                        continue;
                    }
                    // The small things of a page: what folds out, menus, the wheel, tabs, an entry of the history and a second window.
                    if (Environment.GetEnvironmentVariable("LENS_ONLY") == "rest")
                    {
                        ActionButton Press(params string[] starts) => home.Everything.OfType<ActionButton>().First(b => starts.Any(s => b.Text.StartsWith(s, StringComparison.Ordinal)));
                        void Menu(string name, params string[] starts)
                        {
                            Try(name, () => Press(starts).Exercise(), 350);
                            if (AnimatedMenu.TestUp.LastOrDefault(m => m.Visible) is { } open) Try(name + " closes", () => open.Close(), 250);
                        }
                        PageHost Host() => home.Controls.OfType<PageHost>().First(h => h.Visible);
                        var wheel = typeof(PageHost).GetMethod("OnMouseWheel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                        void Roll(string name, int notches) => Try(name, () => { for (int i = 0; i < Math.Abs(notches); i++) { wheel.Invoke(Host(), [new HandledMouseEventArgs(MouseButtons.None, 0, 200, 200, -120 * Math.Sign(notches))]); Wait(40); } }, 500);
                        home.Go(0, fromKeyboard: false); Wait(600);
                        Try("all changes", () => Press("Tüm farklar").Exercise());
                        Try("fewer changes", () => Press("Daha az").Exercise());
                        Menu("menu", "Diğer");
                        Try("next card", () => home.TestBody.Controls.OfType<ActionButton>().Last(b => b.Text == "›").Exercise()); Try("previous card", () => home.TestBody.Controls.OfType<ActionButton>().First(b => b.Text == "‹").Exercise());
                        home.Go(5, fromKeyboard: false); Wait(700); Roll("wheel down", 5); Roll("wheel up", -5);
                        home.Go(12, fromKeyboard: false); Wait(700);
                        home.Go(8, fromKeyboard: false); Wait(700);
                        Try("history tab 2", () => Press("Değişimler").Exercise());
                        Try("history tab 1", () => Press("Tümü").Exercise());
                        if (home.TestBody.Controls.OfType<ActionButton>().FirstOrDefault(b => b.Entry.Name != null) is { } entry) Try("history entry", () => entry.Exercise());
                        home.Go(0, fromKeyboard: false); Wait(600);
                        Home? second = null;
                        Try("second window", () => second = ShowRealHome(app, 0, w, h), 700);
                        second?.Close(); Wait(300);
                        continue;
                    }
                    if (Environment.GetEnvironmentVariable("LENS_ONLY") == "size") { Fly("compact", true); Fly("full", false); continue; }
                    if (Environment.GetEnvironmentVariable("LENS_ONLY") == "pages")
                    {
                        Try("build page", () => home.Go(7, fromKeyboard: false), 900);
                        Try("history page", () => home.Go(8, fromKeyboard: false));
                        Try("home page", () => home.Go(0, fromKeyboard: false));
                        var tiles = home.TestDock;
                        Try("dock slot 2", () => { var t = tiles.Tiles[5]; tiles.TestClick(t.Left + t.Size / 2, GearDock.FullHeight - 40); });
                        home.Go(0, fromKeyboard: false); Wait(500);
                        continue;
                    }
                    Try("build page", () => home.Go(7, fromKeyboard: false), 900);
                    Try("character", () => app.SwitchProfile(round % 2), 900);
                    Try("history page", () => home.Go(8, fromKeyboard: false));
                    Try("settings page", () => home.Go(4, fromKeyboard: false));
                    int n = 0;
                    home.ExerciseSettingsFlow((a, _) => Try("settings " + ++n, a));
                    Try("home page", () => home.Go(0, fromKeyboard: false));
                    var dock = home.TestDock;
                    Try("dock slot", () => { var t = dock.Tiles[2]; dock.TestClick(t.Left + t.Size / 2, GearDock.FullHeight - 40); });
                    Try("dock slot 2", () => { var t = dock.Tiles[5]; dock.TestClick(t.Left + t.Size / 2, GearDock.FullHeight - 40); });
                    home.Go(0, fromKeyboard: false); Wait(500);
                    void Fly(string name, bool on)
                    {
                        Try(name, () => home.SetCompact(on), 900);
                        if (home.TestBeats.ToArray() is { Length: > 1 } beats)
                        {
                            int first = Array.FindIndex(beats, b => b.Window != beats[0].Window);
                            lines.Add($"   flight: beats {beats.Length}, first {beats[0].At - home.TestPress:F0}, first that moves {(first < 0 ? -1 : beats[first].At - home.TestPress):F0}, longest gap {beats.Zip(beats.Skip(1)).Max(p => p.Second.At - p.First.At):F0}");
                        }
                    }
                    Fly("compact", true); Fly("full", false);
                }
                home.Close();
            }
        }
        catch (Exception e) { lines.Add(e.ToString()); }
        ActionButton.MotionOverride = old; MotionClock.Marks = null;
        File.WriteAllLines(target, lines);
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    /// <summary>Draws the change to the compact window and back at fixed moments, on one sheet.</summary>
    public static void Compact(string target)
    {
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-compact-" + Guid.NewGuid().ToString("N"));
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            using var app = MakeDemoSession(root);
            using var home = ShowRealHome(app, 0, 928, 624);
            app.Window = home;
            for (double end = MotionClock.NowMs + 500; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); }
            int[] moments = [0, 30, 60, 100, 150, 220, 419];
            using var sheet = new Bitmap(moments.Length * 480, 2 * 330);
            using var g = Graphics.FromImage(sheet);
            g.Clear(Color.FromArgb(50, 60, 70)); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            for (int row = 0; row < 2; row++)
            {
                home.SetCompact(row == 0);
                home.TestFlight!.TestPause();
                for (int i = 0; i < moments.Length; i++)
                {
                    var (at, picture) = home.TestFlight.TestAt(moments[i]);
                    using (picture) g.DrawImage(picture, new Rectangle(i * 480, row * 330, picture.Width / 2, picture.Height / 2));
                }
                home.TestFlight.TestResume();
                for (double end = MotionClock.NowMs + 700; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); }
            }
            sheet.Save(target);
            home.Close();
        }
        catch (Exception e) { File.WriteAllText(target + ".txt", e.ToString()); }
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    /// <summary>Draws the pages, the menu and a change of tab for a look at them.</summary>
    public static void Looks(string folder)
    {
        bool? old = ActionButton.MotionOverride;
        string root = Path.Combine(Path.GetTempPath(), "lens-looks-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (string lang in new[] { "tr", "en" })
            {
                using var app = MakeDemoSession(Path.Combine(root, lang));
                app.S.UiLanguage = app.S.ReplyLanguage = lang; Words.Apply(app.S);
                app.Capture.PreviewListening();
                using (var home = new Home(app, 1)) { home.Preview(Path.Combine(folder, $"slot-{lang}.png"), 928, 624, 1, 1); }
                app.AskWarning = true; app.LastDiagnosticCode = "rate_limited"; app.AskStatus = "";
                using (var home = new Home(app, 0)) { home.Preview(Path.Combine(folder, $"home-{lang}.png"), 928, 624, 0, 1); }
                app.S.CompactView = true;
                using (var home = new Home(app, 0)) { home.Preview(Path.Combine(folder, $"compact-{lang}.png"), 928, 624, 0, 1); }
                app.S.CompactView = false; app.AskWarning = false;
                foreach (int dpi in new[] { 96, 144 })
                {
                    using var menu = Home.BuildMenu(_ => { }, lang == "tr" ? ["Panodan incele", "Satıcı eşyalarını karşılaştır", "Oturum özeti"] : ["Inspect clipboard", "Compare vendor items", "Session summary"], dpi, 120 * dpi / 96);
                    menu.PerformLayout(); _ = menu.Handle;
                    menu.Items[1].Select();
                    using var shot = new Bitmap(menu.Width, menu.Height);
                    menu.DrawToBitmap(shot, new(Point.Empty, menu.Size));
                    shot.Save(Path.Combine(folder, $"menu-{lang}-{dpi}.png"));
                }
            }
            ActionButton.MotionOverride = true;
            using var live = MakeDemoSession(Path.Combine(root, "live"));
            using var real = ShowRealHome(live, 0, 928, 624);
            live.Window = real;
            void Rest(int ms) { for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); } }
            Rest(500);
            using var sheet = new Bitmap(928, 12 * 70);
            using var g = Graphics.FromImage(sheet);
            for (int step = 0; step < 2; step++)
            {
                double start = MotionClock.NowMs;
                real.Go(step == 0 ? 7 : 8, fromKeyboard: false);
                int[] at = [0, 25, 60, 110, 180, 320];
                for (int i = 0; i < at.Length; i++)
                {
                    while (MotionClock.NowMs < start + at[i]) { Application.DoEvents(); Thread.Sleep(1); }
                    using var shot = new Bitmap(real.ClientSize.Width, real.ClientSize.Height);
                    real.DrawToBitmap(shot, new(0, 0, shot.Width, shot.Height));
                    g.DrawImage(shot, new Rectangle(0, (step * 6 + i) * 70, 928, 68), new Rectangle(0, 0, 928, 68), GraphicsUnit.Pixel);
                }
                Rest(500);
            }
            sheet.Save(Path.Combine(folder, "tabs.png"));
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    /// <summary>Lets the panel perform on the real screen and writes how evenly it was painted.</summary>
    // What one frame of the large orb costs, with and without the direct way into the pixels.
    internal static void OrbTime(string file){
        Obsidian.Dress(new State());
        var lines=new List<string>();
        foreach(var (word,cue,ink) in new[]{("Equip",1,Obsidian.Equip),("Skip",3,Obsidian.Sell),("Salvage",24,Obsidian.Sell)})foreach(int r in new[]{96,132}){
            var place=new OrbPlace(505,300,r); var scene=new OrbScene(word,cue,ink); var old=new OrbScene("Skip",3,Obsidian.Sell);
            Orb.Warm(scene,r);Orb.Warm(old,r);
            var show=new OrbShow(OrbShow.Act.Tell,scene,place,new OrbShow(OrbShow.Act.Rest,old,place).At(0));
            using var canvas=new Canvas(1010,620);
            foreach(bool direct in new[]{false,true}){
                var cost=new double[6];var count=new int[6];
                for(int turn=0;turn<4;turn++)for(float ms=0;ms<1200;ms+=7){
                    using var g=Graphics.FromImage(canvas.Image);g.Clear(Color.Black);
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    Orb.Onto(direct?canvas:null,g);show.Paint(g,ms,0,0);Orb.Onto(null,null);g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                    if(turn==0)continue;
                    cost[(int)(ms/200)]+=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;count[(int)(ms/200)]++;
                }
                lines.Add($"{word} {r} {(direct?"direct":"gdi+  ")} | "+string.Join(" | ",cost.Select((c,i)=>$"{i*200,4}: {c/count[i],5:0.0}")));
            }
            using var far=new Canvas(1010,620);
            foreach(float ms in new[]{260f,520f}){
                using(var g=Graphics.FromImage(canvas.Image)){g.Clear(Color.Black);show.Paint(g,ms,0,0);}
                using(var g=Graphics.FromImage(far.Image)){g.Clear(Color.Black);Orb.Onto(far,g);show.Paint(g,ms,0,0);Orb.Onto(null,null);}
                int most=0;long sum=0;for(int y=0;y<620;y++){var a=canvas.Row(y);var b=far.Row(y);for(int x=0;x<1010;x++)for(int c=0;c<24;c+=8){int d=Math.Abs((int)(a[x]>>c&255)-(int)(b[x]>>c&255));most=Math.Max(most,d);sum+=d;}}
                lines.Add($"   at {ms}: largest difference {most}, mean {sum/(1010*620*3d):0.000}");
            }
            if(r==132){using var two=new Bitmap(1010,620);using(var g=Graphics.FromImage(two)){g.DrawImageUnscaled(canvas.Image.Clone(new Rectangle(155,0,505,620),System.Drawing.Imaging.PixelFormat.Format32bppRgb),0,0);g.DrawImageUnscaled(far.Image.Clone(new Rectangle(155,0,505,620),System.Drawing.Imaging.PixelFormat.Format32bppRgb),505,0);}two.Save(Path.ChangeExtension(file,word+".png"));}
        }
        File.WriteAllLines(file,lines);
    }
    public static void PanelTime(string target)
    {
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-panel-" + Guid.NewGuid().ToString("N"));
        var lines = new List<string>();
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            using var app = MakeDemoSession(root);
            var cards = Session.DemoCards();
            Popup Make(bool waiting) => new(app, null, waiting ? Popup.Pending : "GPT  /  ", waiting ? null : cards) { TestOffscreen = true, TestGhost = true, TestAnimation = true, Demo = !waiting, TestPaints = [] };
            void Try(string name, Popup pop, Action act, int ms)
            {
                pop.TestPaints!.Clear(); var marks = MotionClock.Marks = [];
                var cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; long bytes = GC.GetAllocatedBytesForCurrentThread();
                double start = MotionClock.NowMs; act(); double block = MotionClock.NowMs - start;
                while (MotionClock.NowMs < start + ms) { Application.DoEvents(); Thread.Sleep(1); }
                double used = (System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
                var seen = pop.TestPaints.ToArray(); MotionClock.Marks = null; double worst = 0, from = start; string busy = "";
                // What filled the longest wait between two pictures.
                for (int i = 1; i < seen.Length; i++) if (seen[i].At - seen[i - 1].At > worst) { worst = seen[i].At - seen[i - 1].At; from = seen[i - 1].At; }
                string Told(double a, double b) { double last = a; var text = new System.Text.StringBuilder(); foreach (var m in marks) if (m.At >= a && m.At <= b) { text.Append($"{m.Name} +{m.At - last:0.0} | "); last = m.At; } return text.ToString(); }
                busy = $"\n     block: {Told(start, start + block)}\n     wait of {worst:0} at {from - start:0}: {Told(from, from + worst)}";
                var gaps = seen.Zip(seen.Skip(1)).Select(p => p.Second.At - p.First.At).DefaultIfEmpty().ToArray();
                lines.Add($"{name,-9} block {block,5:0} | paints {seen.Length,3} | gap avg {gaps.Average(),5:0.0} max {gaps.Max(),5:0.0} | over 17 ms {gaps.Count(g => g > 17)} | cost avg {seen.Select(s => s.Cost).DefaultIfEmpty().Average(),4:0.0} max {seen.Select(s => s.Cost).DefaultIfEmpty().Max(),4:0.0} | cpu {used,4:0} ms in {ms} | {(GC.GetAllocatedBytesForCurrentThread() - bytes) / 1024} KB" + busy);
            }
            Warmup.Start(); for (double end = MotionClock.NowMs + 4000; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(5); }
            for (int round = 1; round <= 2; round++)
            {
                var wait = Make(true); Try("wait", wait, wait.Display, 1000);
                var pop = Make(false); pop.GrowFrom(wait);
                Try("grow", pop, () => { pop.Display(); wait.Close(); }, 1200);
                Try("turn", pop, () => pop.Turn(1), 900);
                Try("unfold", pop, pop.ToggleDetails, 600);
                Try("rest", pop, () => { }, 500);
                Try("close", pop, pop.DismissPanel, 300);
                var direct = Make(false); Try("arrive", direct, direct.Display, 1200); direct.Close();
                lines.Add("");
            }
        }
        catch (Exception e) { lines.Add(e.ToString()); }
        File.WriteAllLines(target, lines);
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    /// <summary>Draws the panel at fixed moments: waiting, a verdict that grows out of it, the next card, unfolding, a new item, going away.</summary>
    public static void Panel(string target)
    {
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-panel-" + Guid.NewGuid().ToString("N"));
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            using var app = MakeDemoSession(root);
            if (int.TryParse(Environment.GetEnvironmentVariable("LENS_PANEL_SCALE"), out int scale)) app.S.PanelScale = scale;
            var cards = Session.DemoCards();
            (string Name, float[] At)[] rows = [("arrive", [20, 90, 130, 180, 240, 320, 420, 560, 700, 900]), ("wait", [20, 90, 130, 180, 240, 320, 420, 560, 700, 900]),
                ("next", [20, 60, 100, 140, 190, 250, 330, 430, 560, 720]), ("unfold", [20, 60, 100, 140, 190, 250, 330, 430, 560, 720]), ("salvage", [40, 90, 120, 150, 190, 240, 320, 420, 560, 800]), ("notice", [40, 90, 120, 150, 190, 240, 320, 420, 560, 800]), ("back", [20, 60, 100, 140, 190, 250, 330, 430, 560, 720]), ("loading", [0, .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .9f])];
            int cw = 500, ch = 420;
            for (int r = 0; r < rows.Length; r++)
            {
                using var sheet = new Bitmap(cw * 5, ch * 2);
                using var g = Graphics.FromImage(sheet);
                g.Clear(Color.FromArgb(46, 54, 62));
                var card = rows[r].Name == "salvage" ? new LootReply("Wrath Coat", "KORU", "Mevcut zırh daha iyi. Rune ve Socket geri kazanmak için Salvage et.", "", "42 Life") { Out = new("SALVAGE", "", false) } : cards[0];
                using var wait = new Popup(app, null, Popup.Pending) { TestOffscreen = true, TestAnimation = true };
                using var pop = rows[r].Name == "notice"
                    ? new Popup(app, null, "") { Notice = new GearNotice("Boots", "Dragon Stride", "Storm Trail", "Aangully", Words.GearUpdatedTitle, Words.GearReplacedDetail("Storm Trail", "Dragon Stride"), false, false, false), TestOffscreen = true, TestAnimation = true }
                    : new Popup(app, null, "GPT  /  ", rows[r].Name == "salvage" ? [card] : cards) { TestOffscreen = true, TestAnimation = true, Demo = true };
                if (rows[r].Name == "wait") { wait.Display(); Rest(500); pop.GrowFrom(wait); }
                if (rows[r].Name == "loading")
                {
                    wait.Display(); Rest(1200);
                    for (int i = 0; i < 10; i++) { using var shot = wait.CaptureProgressFrame(1, rows[r].At[i]); g.DrawImageUnscaled(shot, i % 5 * cw + (cw - shot.Width) / 2, i / 5 * ch + 12); }
                    sheet.Save(Path.Combine(Path.GetDirectoryName(target)!, "panel-loading.png"));
                    continue;
                }
                pop.Display();
                if (rows[r].Name is "next" or "unfold" or "back") { Rest(1600); if (rows[r].Name == "next") pop.Turn(1); else if (rows[r].Name == "back") pop.Turn(-1); else pop.ToggleDetails(); }
                if (pop.TestShow == null) { File.AppendAllText(target + ".txt", rows[r].Name + " has no show\n"); continue; }
                pop.TestHold();
                for (int i = 0; i < rows[r].At.Length; i++)
                {
                    pop.TestBounds(rows[r].At[i]);
                    using var shot = pop.TestAt(rows[r].At[i]);
                    g.DrawImageUnscaled(shot, i % 5 * cw + (cw - shot.Width) / 2, i / 5 * ch + 12);
                }
                sheet.Save(Path.Combine(Path.GetDirectoryName(target)!, "panel-" + rows[r].Name + ".png"));
                pop.Close();
            }
        }
        catch (Exception e) { File.WriteAllText(target + ".txt", e.ToString()); }
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
        static void Rest(int ms) { for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(1); } }
    }

    /// <summary>Presses the dock like a hand does: the pointer rests on a tile, presses, lets go and drifts on.</summary>
    public static void Press(string target)
    {
        var lines = new List<string>();
        bool? old = ActionButton.MotionOverride;
        ActionButton.MotionOverride = true;
        string root = Path.Combine(Path.GetTempPath(), "lens-press-" + Guid.NewGuid().ToString("N"));
        try
        {
            Words.Apply(new State { UiLanguage = "tr", ReplyLanguage = "tr" });
            foreach (var (w, h) in new[] { (928, 624), (2560, 1400) })
            {
                using var app = MakeDemoSession(Path.Combine(root, w.ToString()));
                using var home = ShowRealHome(app, 0, w, h);
                app.Window = home;
                var dock = home.TestDock;
                float px = 0, y = GearDock.FullHeight - 40;
                void Wait(int ms, float drift = 0)
                {
                    for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;)
                    {
                        Application.DoEvents(); Thread.Sleep(1);
                        if (drift != 0) { px += drift; dock.TestPointer(px, y); }
                    }
                }
                Wait(500);
                foreach (var (name, page, tile) in new[] { ("home > helmet", 0, 2), ("helmet > boots", 1, 5), ("boots > ring", 1, 8), ("build > boots", 7, 5), ("boots > belt", 1, 6), ("belt > helmet", 1, 2) })
                {
                    if (page != 1) { home.Go(page, fromKeyboard: false); Wait(600); }
                    dock.TestLeave(); Wait(300);
                    var t = dock.Tiles[tile]; px = t.Left + t.Size / 2;
                    dock.TestPointer(px, y); Wait(400);
                    var marks = MotionClock.Marks = [];
                    dock.TestDown(px, y); Wait(70);
                    double up = MotionClock.NowMs;
                    dock.TestUp(px, y);
                    double block = MotionClock.NowMs - up;
                    Wait(700, .02f);
                    MotionClock.Marks = null;
                    var paints = marks.Where(m => m.Name == "dock" && m.At >= up - 20).Select(m => m.At).ToArray();
                    string Around(double a, double b) => string.Join(" ", marks.Where(m => m.At >= a - .01 && m.At <= b + .01).Select(m => $"{m.Name}@{m.At - a:F0}"));
                    foreach (var (a, b) in paints.Zip(paints.Skip(1)).Where(p => p.Second - p.First > 14)) lines.Add($"      at {a - up:F0} for {b - a:F0}: {Around(a, b)}");
                    var gaps = paints.Zip(paints.Skip(1)).Select(p => p.Second - p.First).ToArray();
                    double Longest(string n) { double worst = 0, a = 0; foreach (var m in marks) { if (m.Name == n) a = m.At; else if (m.Name == n + " end") worst = Math.Max(worst, m.At - a); } return worst; }
                    lines.Add($"{w} | {name} | block {block:F0} | dock frames {paints.Length} | gaps over 14 ms: {string.Join(" ", gaps.Where(g => g > 14).Select(g => g.ToString("F0")))} | dock paint {Longest("dock"):F1} | stage paint {Longest("stage"):F1}");
                }
                home.Close();
            }
        }
        catch (Exception e) { lines.Add(e.ToString()); }
        ActionButton.MotionOverride = old; MotionClock.Marks = null;
        File.WriteAllLines(target, lines);
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    static void CaptureForm(Home form, string path, int w, int h)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        form.RenderLiveFrame(bmp);
        bmp.Save(path, ImageFormat.Png);
    }

    static int PumpAndCapture(Home form, string folder, int frameIdx, int durationMs, int width, int height)
    {
        var sw = Stopwatch.StartNew();
        double nextTarget = 0;
        const double step = 1000.0 / 60.0;
        while (sw.Elapsed.TotalMilliseconds < durationMs)
        {
            Application.DoEvents();
            double now = sw.Elapsed.TotalMilliseconds;
            if (now >= nextTarget)
            {
                CaptureForm(form, Path.Combine(folder, $"f{frameIdx:D4}.png"), width, height);
                frameIdx++;
                nextTarget += step;
            }
            else Thread.Sleep(2);
        }
        return frameIdx;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    // Windows paints nothing for a window outside every screen, so timing needs one that stands on a screen.
    // It is almost fully transparent and lets every click through.
    internal static Home ShowRealHome(Session app, int startPage, int w, int h)
    {
        var home = new Home(app, startPage) { StartPosition = FormStartPosition.Manual, FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, Opacity = .01 };
        LetThrough(home);
        home.Show();
        for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(10); }
        home.Location = Screen.PrimaryScreen!.Bounds.Location;
        home.ClientSize = new Size(w, h);
        Application.DoEvents();
        return home;
    }

    // The mouse reaches what lies below, and the keyboard stays where it is.
    internal static void LetThrough(Home home) { home.TestQuiet = true; SetWindowLongW(home.Handle, -20, GetWindowLongW(home.Handle, -20) | 0x20); }

    // The invented record, written the way the app writes it.
    internal static void Seed(string dir) { using var app = MakeDemoSession(dir); new Store(dir).Save(app.S); }

    static Home ShowOffscreenHome(Session app, int startPage, int w, int h)
    {
        var home = new Home(app, startPage);
        home.StartPosition = FormStartPosition.Manual;
        home.FormBorderStyle = FormBorderStyle.None;
        home.Location = new Point(-4000, 100);
        home.ClientSize = new Size(w, h);
        home.Show();
        for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(10); }
        home.Location = new Point(-4000, 100);
        home.ClientSize = new Size(w, h);
        Application.DoEvents();
        return home;
    }

    static void RecordPagesAndBuild(string folder)
    {
        Directory.CreateDirectory(folder);
        using var app = MakeDemoSession(Path.Combine(folder, "_data"));
        const int W = 928, H = 624;
        using var home = ShowOffscreenHome(app, 0, W, H);
        int f = 0;
        f = PumpAndCapture(home, folder, f, 300, W, H);
        // Click Build -> whole-page directional slide (235ms) + choreographed Resistance bar & number count-up (190..460ms)
        home.Go(7, fromKeyboard: false);
        f = PumpAndCapture(home, folder, f, 680, W, H);
        // Switch character -> bars & numbers morph smoothly from 17/77/75/60 to 75/78/76/45!
        app.SwitchProfile(1);
        home.Go(7, fromKeyboard: false);
        f = PumpAndCapture(home, folder, f, 520, W, H);
        // Click History -> whole-page directional slide
        home.Go(8, fromKeyboard: false);
        f = PumpAndCapture(home, folder, f, 440, W, H);
        // Mid-flight interruption: go Home, wait 95ms (40% into transition), immediately redirect to Build!
        home.Go(0, fromKeyboard: false);
        f = PumpAndCapture(home, folder, f, 95, W, H);
        home.Go(7, fromKeyboard: false);
        f = PumpAndCapture(home, folder, f, 640, W, H);
        home.Close();
    }

    static void RecordSettings(string folder)
    {
        Directory.CreateDirectory(folder);
        using var app = MakeDemoSession(Path.Combine(folder, "_data"));
        const int W = 928, H = 624;
        using var home = ShowOffscreenHome(app, 4, W, H);
        int f = 0;
        f = PumpAndCapture(home, folder, f, 280, W, H);
        // Switch to Overlay category (sliding underline + content crossfade)
        home.ExerciseSettingsFlow((action, waitMs) =>
        {
            action();
            f = PumpAndCapture(home, folder, f, waitMs, W, H);
        });
        home.Close();
    }

    static void RecordItemComparisons(string folder)
    {
        Directory.CreateDirectory(folder);
        using var app = MakeDemoSession(Path.Combine(folder, "_data"));
        const int W = 928, H = 624;
        using var home = ShowOffscreenHome(app, 0, W, H);
        int f = 0;
        f = PumpAndCapture(home, folder, f, 320, W, H);
        home.ExerciseOfferFlow((action, waitMs) =>
        {
            action();
            f = PumpAndCapture(home, folder, f, waitMs, W, H);
        });
        home.Close();
    }

    static void RecordOverlay(string folder)
    {
        Directory.CreateDirectory(folder);
        using var app = MakeDemoSession(Path.Combine(folder, "_data"));
        const int CW = 600, CH = 430;
        int f = 0;

        void CapturePopupFrame(Popup? pop, int baseX, int baseY)
        {
            using var canvas = new Bitmap(CW, CH, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(canvas);
            // Subtle dark gameplay-like grid backdrop so overlay lift, shadow/border, and alpha fade are clearly visible
            g.Clear(Color.FromArgb(14, 16, 20));
            using (var gridPen = new Pen(Color.FromArgb(24, 27, 34)))
            {
                for (int gx = 0; gx < CW; gx += 36) g.DrawLine(gridPen, gx, 0, gx, CH);
                for (int gy = 0; gy < CH; gy += 36) g.DrawLine(gridPen, 0, gy, CW, gy);
            }
            if (pop != null && !pop.IsDisposed && pop.IsHandleCreated)
            {
                float alpha = pop.CurrentOpacity / 255f;
                if (alpha > 0.01f)
                {
                    using var live = pop.CaptureLiveComposite();
                    int ox = 84 + (pop.Left - baseX);
                    int oy = 24 + (pop.Top - baseY);
                    using var attrs = new ImageAttributes();
                    attrs.SetColorMatrix(new ColorMatrix { Matrix33 = alpha }, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                    g.DrawImage(live, new Rectangle(ox, oy, live.Width, live.Height), 0, 0, live.Width, live.Height, GraphicsUnit.Pixel, attrs);
                }
            }
            canvas.Save(Path.Combine(folder, $"f{f:D4}.png"), ImageFormat.Png);
            f++;
        }

        void PumpPopup(Popup? pop, int baseX, int baseY, int durationMs)
        {
            var sw = Stopwatch.StartNew();
            double nextTarget = 0;
            const double step = 1000.0 / 60.0;
            while (sw.Elapsed.TotalMilliseconds < durationMs)
            {
                Application.DoEvents();
                double now = sw.Elapsed.TotalMilliseconds;
                if (now >= nextTarget) { CapturePopupFrame(pop, baseX, baseY); nextTarget += step; }
                else Thread.Sleep(2);
            }
        }

        // 1. Live Overlay entrance -> F8 expand -> F8 collapse -> Turn next item -> Mid-close interrupt -> Clean exit
        var cards = Session.DemoCards();
        using (var pop = new Popup(app, null, "GPT  /  ", cards) { TestOffscreen = true, TestAnimation = true, Demo = true })
        {
            pop.Display();
            int baseX = pop.Left;
            int baseY = pop.Top - (int)Math.Round(10 * pop.PanelDpi / 96d);
            PumpPopup(pop, baseX, baseY, 360);
            // F8 Expand
            pop.ToggleDetails();
            PumpPopup(pop, baseX, baseY, 380);
            // F8 Collapse
            pop.ToggleDetails();
            PumpPopup(pop, baseX, baseY, 340);
            // Content swap to next item (directional crossfade)
            pop.Turn(1);
            PumpPopup(pop, baseX, baseY, 360);
            // Interruptible close -> reverse back open
            pop.DismissPanel();
            PumpPopup(pop, baseX, baseY, 65);
            pop.Append(cards);
            PumpPopup(pop, baseX, baseY, 320);
            // Clean asymmetric exit
            pop.DismissPanel();
            PumpPopup(pop, baseX, baseY, 220);
        }

        // 2. Live GearNotice confirmation sweep & dwell progress
        var notice = new GearNotice("Boots", "Dragon Stride", "Storm Trail", "Aangully",
            Words.GearUpdatedTitle, Words.GearReplacedDetail("Storm Trail", "Dragon Stride"), false, false, false);
        using (var gn = new Popup(app, null, "") { Notice = notice, TestOffscreen = true, TestAnimation = true })
        {
            gn.Display();
            int baseX = gn.Left;
            int baseY = gn.Top - (int)Math.Round(10 * gn.PanelDpi / 96d);
            PumpPopup(gn, baseX, baseY, 620);
            gn.DismissPanel();
            PumpPopup(gn, baseX, baseY, 220);
        }
    }
}
#endif
