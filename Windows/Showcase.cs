#if VERIFY_UI
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace Lens;
// Pictures for the project page. Invented character, invented items, real windows.
internal static class Showcase
{
    static string Text(string kind, string name, string basis, string props, int level, string mods) =>
        $"Item Class: {kind}\nRarity: Rare\n{name}\n{basis}\n--------\n{props}\n--------\nRequires: Level {level}\n--------\nItem Level: {level + 6}\n--------\n{mods}";

    internal static Session Make(string dir)
    {
        Directory.CreateDirectory(dir);
        var state = new State { UiLanguage = "en", ReplyLanguage = "en", ChatMode = true, UseApi = true, ProviderId = "google", PanelScale = 100, ReplySound = false };
        Words.Apply(state);
        var p = state.Active;
        p.Name = "Maren"; p.Class = "Ranger"; p.Ascendancy = "Deadeye"; p.Level = p.SheetLevel = 62; p.SheetAt = DateTimeOffset.UtcNow; p.Set = "I";
        p.Plan = "Lightning Arrow"; p.PlanPending = false;
        p.Totals["Fire res"] = 62; p.Totals["Cold res"] = 78; p.Totals["Lightning res"] = 76; p.Totals["Chaos res"] = 21;
        void Wear(string slot, string raw) => p.Record(slot, Reader.Parse(raw));
        Wear("Main I", Text("Bows", "Storm Reach", "Warmonger Bow", "Physical Damage: 48-92\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.25", 58, "Adds 12 to 148 Lightning Damage\n14% increased Attack Speed"));
        Wear("Helmet", Text("Helmets", "Raven Brow", "Hunter Hood", "Evasion Rating: 214", 52, "+61 to maximum Life\n+24% to Cold Resistance"));
        Wear("Body", Text("Body Armours", "Dusk Shelter", "Pathfinder Coat", "Evasion Rating: 486", 55, "+88 to maximum Life\n+31% to Lightning Resistance"));
        Wear("Gloves", Text("Gloves", "Hollow Grasp", "Stalking Bracers", "Evasion Rating: 96", 50, "+42 to maximum Life\n10% increased Attack Speed"));
        Wear("Boots", Text("Boots", "Old Trail", "Laced Boots", "Evasion Rating: 121", 44, "15% increased Movement Speed\n+38 to maximum Life\n+12% to Fire Resistance"));
        Wear("Belt", Text("Belts", "Ash Cord", "Heavy Belt", "Charm Slots: 2", 48, "+74 to maximum Life\n+18% to Fire Resistance"));
        Wear("Amulet", Text("Amulets", "Glimmer Knot", "Lapis Amulet", "Quality: +10%", 50, "+22 to Dexterity\n+35 to maximum Life"));
        Wear("Ring L", Text("Rings", "Morbid Loop", "Topaz Ring", "Quality: +5%", 45, "+26% to Lightning Resistance\n+30 to maximum Life"));
        Wear("Ring R", Text("Rings", "Frost Coil", "Sapphire Ring", "Quality: +5%", 45, "+28% to Cold Resistance\n+24 to maximum Life"));
        state.Profiles.Add(new Profile { Name = "Vespera", Class = "Monk", Ascendancy = "Acolyte of Chayula", Level = 38, Plan = "Ice Strike", PlanPending = false });
        var app = new Session(new Store(dir), state, () => "") { TestBridge = true };
        app.Capture.PreviewListening();
        app.SaveCredential("google", DecisionModel.Id, "synthetic-test-token", false); app.LoadRoute(); app.ResumeSending();
        return app;
    }

    internal static LootReply[] Replies() => [
        new("Storm Trail", "TAK", "More speed and life, and it closes most of the Fire gap.", "+15% Movement Speed, +34 Life, +16% Fire Resistance", "24 Evasion") { Slot = "Boots", Candidate = 1, Milliseconds = 640 },
        new("Wrath Coat", "KORU", "Your coat has more life, and this one costs you Lightning Resistance. Salvage it to recover the quality and socket.", "+61 Evasion", "42 Life, 31% Lightning Resistance") { Slot = "Body", Candidate = 2, Milliseconds = 580, Out = new("SALVAGE", "", false) },
        new("Iron Loop", "KORU", "Weaker than Frost Coil in every stat you use.", "+14 Mana", "28% Cold Resistance") { Slot = "Ring R", Candidate = 3, Milliseconds = 560, Out = new("SELL", "", false) }];

    static Bitmap Panel(Session app, LootReply card, float scale)
    {
        using var pop = new Popup(app, null, "GPT  /  ", [card]) { TestOffscreen = true };
        return pop.Whole((int)(96 * scale));
    }

    // A ring and boots that only work together, judged by the real session with a played model.
    static Session Pair(string dir)
    {
        var state = new State { UiLanguage = "en", ReplyLanguage = "en", ChatMode = true, UseApi = true, ProviderId = "google", ShowOverlay = false, PanelScale = 100, QuickChecks = false, ReplySound = false };
        Words.Apply(state);
        var p = state.Active;
        p.Name = "Maren"; p.Class = "Ranger"; p.Ascendancy = "Deadeye"; p.Level = p.SheetLevel = 62; p.SheetAt = DateTimeOffset.UtcNow; p.Set = "I";
        p.Plan = Profile.Plans[2];
        void Wear(string slot, string raw) => p.Record(slot, Reader.Parse(raw));
        Wear("Boots", Text("Boots", "Old Trail", "Laced Boots", "Evasion Rating: 121", 44, "+45 to maximum Life\n+20% to Cold Resistance\n20% increased Movement Speed"));
        Wear("Ring L", Text("Rings", "Morbid Loop", "Ruby Ring", "Quality: +5%", 45, "+30% to Fire Resistance\n+40 to maximum Life"));
        Wear("Ring R", Text("Rings", "Frost Coil", "Sapphire Ring", "Quality: +5%", 45, "+30% to Cold Resistance\n+90 to maximum Life"));
        foreach (string k in Item.Res) p.Totals[k] = 75;
        p.Totals["Lightning res"] = 52; p.Totals["Chaos res"] = 21; p.Totals["Life"] = 2040; p.SheetDerived = false;
        var boots = Reader.Parse(Text("Boots", "Storm Trail", "Laced Boots", "Evasion Rating: 121", 50, "+30 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed"));
        var ring = Reader.Parse(Text("Rings", "Bright Loop", "Topaz Ring", "Quality: +5%", 52, "+95 to maximum Life\n+24% to Lightning Resistance"));
        static bool Booted(string text) => text.Contains("Fire Resistance 107%") || text.Contains("Fire Resistance 77%");
        static bool Ringed(string text) => text.Contains("Lightning Resistance 76%");
        var model = new HttpClient(new VerifyTools.Oracle((name, worn) => name switch { "Bright Loop" => Booted(worn) ? .86 : .3, "Storm Trail" => Ringed(worn) ? .82 : .35, "Morbid Loop" => Booted(worn) ? .14 : .7, _ => Ringed(worn) ? .18 : .65 }));
        string clip = "";
        var app = new Session(new Store(dir), state, () => clip) { TestBridge = true };
        app.Capture.PreviewListening();
        app.SaveCredential("google", DecisionModel.Id, "synthetic-test-token", false); app.LoadRoute(); app.Simulation = model;
        if (!app.AutoAsk) app.ToggleAsk();
        foreach (var item in new[] { boots, ring })
        {
            clip = item.Raw; app.AutoInspect(null); app.Queue.ClearWaiting(); app.Queue.Add(item, 0, false);
            var work = app.SimulateRequest(app.Queue.Take(1, false));
            for (long until = Environment.TickCount64 + 5000; !work.IsCompleted && Environment.TickCount64 < until; Thread.Sleep(2)) Application.DoEvents();
            work.GetAwaiter().GetResult();
        }
        if (app.Replies is not [{ Verdict: "TAK", With: not null }]) throw new InvalidOperationException("The pair was not found.");
        // The played model answers at once. A real one takes about this long.
        app.Replies[0] = app.Replies[0] with { Milliseconds = 640 };
        return app;
    }

    static Bitmap PairPanel(Session app, bool open)
    {
        using var pop = new Popup(app, null, "GPT  /  ", app.Replies) { TestOffscreen = true };
        pop.TestPicture(96).Dispose();
        if (pop.Expanded != open) pop.ToggleDetails();
        return pop.Whole(144);
    }

    // One card turning into the next and back to the first, so it can run without an end.
    static void Moving(Session app, LootReply[] cards, string path)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        try
        {
            app.S.PanelScale = 125;
            using var pop = new Popup(app, null, "GPT  /  ", cards) { TestOffscreen = true, TestAnimation = true, TestPointed = false };
            pop.Display(); pop.TestRest();
            var shots = new List<(Bitmap Image, int Ms)>();
            for (int i = 0; i < cards.Length; i++)
            {
                pop.Turn(1); pop.TestHold();
                for (int ms = 0; ms <= 1240; ms += 40) { pop.TestBounds(ms); shots.Add((pop.TestAt(ms), 40)); }
                pop.TestRest(); shots.Add((pop.CaptureLiveComposite(), 2400));
            }
            const int w = 1000; int tall = shots.Max(s => s.Image.Height), h = tall + 72;
            using var stage = Stage(w, h, Color.FromArgb(58, 44, 26));
            using var film = new MovingPicture(w, h);
            // It starts with a card at rest. Where moving pictures are not shown, that card is what remains.
            foreach (var (image, ms) in shots.TakeLast(1).Concat(shots.SkipLast(1)))
            {
                using var frame = new Bitmap(stage);
                using (var g = Graphics.FromImage(frame)) g.DrawImage(image, new Rectangle((w - image.Width) / 2, 36, image.Width, image.Height), new Rectangle(Point.Empty, image.Size), GraphicsUnit.Pixel);
                film.Add(frame, ms);
            }
            foreach (var (image, _) in shots) image.Dispose();
            film.Save(path);
        }
        finally { ActionButton.MotionOverride = old; app.S.PanelScale = 100; }
    }

    // Pictures side by side on one stage, centred on the same line. Every stage has the same width, so the page has two straight edges.
    const int Wide = 1680;
    static void Beside(string path, Color light, params Bitmap[] parts)
    {
        int tall = parts.Max(p => p.Height), free = (Wide - parts.Sum(p => p.Width)) / (parts.Length + 1), x = free;
        using var stage = Stage(Wide, tall + 150, light);
        using (var g = Graphics.FromImage(stage))
        {
            Orb.Smooth(g);
            foreach (var part in parts) { Lay(g, part, new Rectangle(x, 68 + (tall - part.Height) / 2, part.Width, part.Height), 18); x += part.Width + free; }
        }
        Save(stage, path);
    }

    // Rounded, softly lit from above, with a quiet shadow, so that a black window stands out on a dark page.
    static void Lay(Graphics g, Image image, Rectangle at, int radius)
    {
        for (int i = 14; i > 0; i--)
        {
            using var shade = Theme.Round(new RectangleF(at.X - i * 3, at.Y - i * 3 + 18, at.Width + i * 6, at.Height + i * 6), radius + i * 3);
            using var ink = new SolidBrush(Color.FromArgb(9, 0, 0, 0)); g.FillPath(ink, shade);
        }
        using var fitted = new Bitmap(image, at.Size);
        using var fill = new TextureBrush(fitted); fill.TranslateTransform(at.X, at.Y);
        using var shape = Theme.Round(at, radius);
        g.FillPath(fill, shape);
        using var rim = new Pen(Color.FromArgb(46, 255, 255, 255), 1.4f); g.DrawPath(rim, shape);
    }

    // Black glass with the light of the card behind it and the thin metal of the application around it. The corners are open, so it stands on a white page as well.
    static Bitmap Stage(int w, int h, Color warm)
    {
        var image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image); Orb.Smooth(g);
        var whole = new RectangleF(2, 2, w - 4, h - 4);
        using var shape = Orb.Notch(whole, 26);
        using (var body = new LinearGradientBrush(whole, Color.FromArgb(17, 15, 13), Color.FromArgb(7, 6, 5), 90f)) g.FillPath(body, shape);
        g.SetClip(shape);
        Orb.Light(g, w / 2f, h * .36f, w * .62f, h * .8f, warm, 150);
        Orb.Light(g, w / 2f, h, w * .5f, h * .3f, Color.FromArgb(150, 92, 34), 46);
        g.ResetClip();
        using var edge = new LinearGradientBrush(whole, Color.FromArgb(190, 170, 128, 66), Color.FromArgb(120, 84, 62, 34), 90f);
        using var pen = new Pen(edge, 2.2f); g.DrawPath(pen, shape);
        return image;
    }

    static void Save(Bitmap image, string path) => image.Save(path, ImageFormat.Png);

    // Every page and card, as plain pictures without a frame around them.
    // The windows as Windows itself puts them together, with everything that lies on top of each other. They stand beside the screen.
    internal static void Real(string folder)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-real-" + Guid.NewGuid().ToString("N"));
        bool? old = ActionButton.MotionOverride;
        try
        {
            using var app = Make(Path.Combine(root, "data"));
            Obsidian.Dress(app.S);
            app.Replies.AddRange(Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            void Rest(int ms) { for (double end = MotionClock.NowMs + ms; MotionClock.NowMs < end;) { Application.DoEvents(); Thread.Sleep(2); } }
            void Take(IntPtr window, int w, int h, string name)
            {
                using var shot = new Bitmap(w, h);
                using (var g = Graphics.FromImage(shot)) { var hdc = g.GetHdc(); PrintWindow(window, hdc, 2); g.ReleaseHdc(hdc); }
                shot.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
            using var home = new Home(app, 4) { StartPosition = FormStartPosition.Manual, Location = new(-6000, 100), ShowInTaskbar = false };
            app.Window = home; home.Show(); home.Location = new(-6000, 100); home.ClientSize = new(928, 560); Rest(700);
            Take(home.Handle, home.Width, home.Height, "settings");
            home.Go(0, fromKeyboard: false);
            for (int i = 0; i < 4; i++) { Rest(55); Take(home.Handle, home.Width, home.Height, "change" + i); }
            Rest(900); Take(home.Handle, home.Width, home.Height, "home");
            using (var menu = Home.BuildMenu(_ => { }, ["Inspect clipboard", "Compare vendor items", "Session summary"], 96))
            { menu.AutoClose = false; menu.Show(home, new Point(330, 200)); Rest(500); Take(menu.Handle, menu.Width, menu.Height, "menu"); menu.Close(); }
            using (var pop = new Popup(app, null, "GPT  /  ", app.Replies) { TestOffscreen = true, TestAnimation = true, Demo = true })
            {
                pop.Display(); Rest(1600);
                Take(pop.Handle, pop.Width, pop.Height, "panel");
                foreach (var tools in Application.OpenForms.OfType<OverlayClose>().ToArray()) Take(tools.Handle, tools.Width, tools.Height, "tools");
                pop.Close();
            }
            home.Close();
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr hdc, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
    struct Box { public int Left, Top, Right, Bottom; }

    // Skills, a guide, a history and an evening, so that no page of the pictures is empty. All invented.
    internal static void Fill(Session app, string dir)
    {
        var p = app.P;
        foreach (var gem in new[] { new Gem("Lightning Arrow", 17, false, "Level 58, 112 Dex"), new Gem("Lightning Rod", 15, false, "Level 52, 98 Dex"), new Gem("Barrage", 12, false, "Level 45, 86 Dex"), new Gem("Scattershot", 0, true, ""), new Gem("Martial Tempo", 0, true, "") }) p.Track(gem);
        p.PrimarySkill = "Lightning Arrow";
        p.CopiedGems.Add(new Gem("Tornado Shot", 14, false, "Level 49, 104 Dex"));
        p.TargetBuild = new BuildBlueprint
        {
            Title = "Lightning Arrow Deadeye", Class = "Ranger", Ascendancy = "Deadeye", PrimarySkills = ["Lightning Arrow", "Lightning Rod"], SupportGems = ["Scattershot", "Martial Tempo"],
            DamageScaling = ["Lightning Damage", "Attack Speed"], StatPriorities = ["Life", "Dexterity", "Elemental Resistances"], DefensiveRequirements = ["75% Elemental Resistances", "Evasion"],
            LevelingGoal = "Keep Resistances up while you level.", EndgameGoal = "Reach the bow and quiver combination.", AvoidStats = ["Mana Regeneration"], Verified = true, AnalyzedAt = DateTimeOffset.UtcNow, SourceKind = "manual", GameVersion = "0.4"
        };
        var rows = new List<ReviewEntry>();
        void Seen(string name, string kind, string verdict, string gains, string losses, string slot, double hours, string build = "") =>
            rows.Add(new(Guid.NewGuid(), build == "" ? ReviewLog.BuildKey(p) : build, "", 1, DateTimeOffset.UtcNow.AddHours(-hours), new(name, verdict, "", gains, losses) { Slot = slot, Certainty = .86 }) { Kind = kind });
        Seen("Storm Trail", "Boots", "TAK", "+15% Movement Speed, +34 Life", "24 Evasion", "Boots", .2);
        Seen("Wrath Coat", "Body Armours", "KORU", "+61 Evasion", "42 Life, 31% Lightning Resistance", "Body", .4);
        Seen("Iron Loop", "Rings", "KORU", "+14 Mana", "28% Cold Resistance", "Ring R", .7);
        Seen("Viper Coil", "Rings", "TAK", "+18% Fire Resistance, +21 Life", "9 Dexterity", "Ring L", 1.1, build: "earlier");
        Seen("Ember Touch", "Gloves", "KORU", "+12% Fire Resistance", "10% Attack Speed, 20 Life", "Gloves", 3, build: "earlier");
        Seen("Grim Crest", "Helmets", "TAK", "+22 Life, +14% Fire Resistance", "", "Helmet", 5, build: "earlier");
        Seen("Hollow Cord", "Belts", "KORU", "+8 Strength", "50 Life", "Belt", 26, build: "earlier");
        Seen("Pale Charm of the Wandering Star", "Amulets", "KORU", "+14 Spirit", "35 Life, 22 Dexterity", "Amulet", 28, build: "earlier");
        Seen("Gale Hold", "Bows", "TAK", "+42 Weapon DPS", "6% Attack Speed", "Main I", 31, build: "earlier");
        Seen("Rust Band", "Rings", "KORU", "+9 Life", "28% Cold Resistance", "Ring R", 50, build: "earlier");
        File.WriteAllText(Path.Combine(dir, $"reviews-{p.MemoryId:N}.json"), System.Text.Json.JsonSerializer.Serialize(rows));
    }
    internal static void Pages(string folder, string fit = "")
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-pages-" + Guid.NewGuid().ToString("N")), dir = Path.Combine(root, "data");
        try
        {
            using var app = Make(dir);
            Fill(app, dir); app.TestReviews();
            // The same pages in the other letters: LENS_FACE=sans
            if (Environment.GetEnvironmentVariable("LENS_FACE") is { Length: > 0 } letters) app.S.Face = letters;
            Obsidian.Dress(app.S);
            app.Replies.AddRange(Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            var cuts = new List<string>();
            var steps = new List<string>(); var edges = new List<string>();
            void Look(string name)
            {
                foreach (string cut in Theme.Cuts!) cuts.Add(name + "  |  " + cut);
                Theme.Cuts.Clear();
                foreach (var page in Theme.Stood!.GroupBy(t => t.On))
                {
                    var all = page.DistinctBy(t => (t.Text, t.Left, t.Foot)).ToArray();
                    for (int i = 0; i < all.Length; i++) for (int j = i + 1; j < all.Length; j++)
                    {
                        int off = all[j].Foot - all[i].Foot;
                        if (off is 0 or > 3 or < -3 || all[i].Right > all[j].Left && all[j].Right > all[i].Left) continue;
                        steps.Add($"{name}  |  {off:+0;-0}  |  {all[i].Text}  |  {all[j].Text}");
                    }
                }
                Theme.Stood.Clear();
            }
            // Edges that almost meet: what looks like one line of the page but is a few points off it.
            void Edges(string name, Control root)
            {
                var found = new List<(string What, Rectangle At)>();
                void Walk(Control c, int x, int y)
                {
                    if (c is Sheet s) foreach (var f in s.Frames) found.Add(("frame", new(x + f.X, y + f.Y, f.Width, f.Height)));
                    foreach (Control k in c.Controls)
                    {
                        if (k is not Sheet and not PageHost) found.Add((k.GetType().Name + " " + (k.Text.Length > 0 ? k.Text : k.AccessibleName), new(x + k.Left, y + k.Top, k.Width, k.Height)));
                        Walk(k, x + k.Left, y + k.Top);
                    }
                }
                Walk(root, 0, 0);
                foreach (bool right in new[] { false, true })
                    for (int i = 0; i < found.Count; i++) for (int j = i + 1; j < found.Count; j++)
                    {
                        int off = right ? found[j].At.Right - found[i].At.Right : found[j].At.X - found[i].At.X;
                        if (off is 0 or > 5 or < -5) continue;
                        edges.Add($"{name}  |  {(right ? "right" : "left")} {off:+0;-0}  |  {found[i].What} {found[i].At}  |  {found[j].What} {found[j].At}");
                    }
            }
            Theme.Cuts = []; Theme.Stood = [];
            void Page(string name, int page, int tab, int w = 928, int h = 624, int dpi = 96)
            {
                using var home = new Home(app, page) { TestDpi = dpi };
                if (page == 1) home.TestSlot("Gloves");
                home.PageCheck = (sheet, room) => { if (dpi == 96) Edges(name, sheet); if (sheet.Bottom > room) edges.Add($"{name}  |  scrolls {sheet.Bottom - room}  |  {sheet.Bottom} of {room}, orb {sheet.GlobeBand}, {sheet.Flex}"); };
                home.Preview(name[0] == '.' ? "" : Path.Combine(folder, name + ".png"), w, h, page, tab);
                Theme.CutLabels(home); Look(name);
            }
            // The windows of their own. They are drawn from their sheet, nothing is shown.
            void Dialog(string name, Form view, Action layout)
            {
                using (view)
                {
                    _ = view.Handle; layout();
                    var found = view.Controls.OfType<Sheet>().FirstOrDefault() ?? view.Controls[0].Controls.OfType<Sheet>().First();
                    var parent = found.Parent!; parent.Controls.Remove(found); found.CreateControl();
                    using (var shot = new Bitmap(found.Width, found.Height)) { found.DrawToBitmap(shot, found.ClientRectangle); shot.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
                        // Letters on the last two lines of the picture have lost their tails.
                        int low = 0; for (int x = 0; x < shot.Width; x++) for (int up = 1; up <= 2; up++) if (shot.GetPixel(x, shot.Height - up).G > 80) low++;
                        if (low > 4) cuts.Add(name + "  |  the last line is cut below"); }
                    Theme.CutLabels(found); Look(name); Edges(name, found); parent.Controls.Add(found);
                }
            }
            void Dialogs(string tag)
            {
                foreach (var provider in Provider.All)
                {
                    var state = State.Fresh(); state.UiLanguage = state.ReplyLanguage = app.S.UiLanguage; state.ProviderId = provider.Id;
                    var first = new FirstRun(state); Dialog(tag + "first-" + provider.Id, first, first.LayoutForm);
                    var key = new ApiSetup(provider, "", "", (_, _, _) => Task.FromResult(new ModelList(ApiError.None, []))); Dialog(tag + "key-" + provider.Id, key, key.LayoutView);
                }
                var guide = new BuildGuideDialog(app, app.P.TargetBuild, false); Dialog(tag + "guide-import", guide, guide.LayoutView);
                guide = new(app, app.P.TargetBuild, true); Dialog(tag + "guide-edit", guide, guide.LayoutView);
                guide = new(app, app.P.TargetBuild, false); Dialog(tag + "guide-browser", guide, () => guide.PreviewState(0, true, false));
                guide = new(app, app.P.TargetBuild, false); Dialog(tag + "guide-text", guide, () => guide.PreviewState(1, false, false));
            }
            void Set(string tag, int w, int h, int dpi = 96)
            {
                foreach (var (name, page, tab, high) in new[] { ("home", 0, 0, 0), ("build", 7, 0, 0), ("skills", 12, 0, 0), ("guide", 13, 0, 0), ("gaps", 5, 0, 1000), ("person", 3, 0, 0), ("slot", 1, 0, 0), ("history", 8, 0, 0), ("changes", 8, 1, 0), ("session", 9, 0, 0),
                    ("set0", 4, 0, 0), ("set1", 4, 1, 0), ("set2", 4, 2, 0), ("set3", 4, 3, 0), ("set4", 4, 4, 0), ("set5", 4, 5, 0), ("health", 10, 0, 0) }) Page(tag + name, page, tab, w, high > 0 ? high : h, dpi);
            }
            // As the settings do it, so what the application has said until then follows.
            void Speak(string language) { app.S.UiLanguage = app.S.ReplyLanguage = language; app.LocaleChanged(); }
            // The pages of a large window: LENS_WIDE=1920x1040
            if (Environment.GetEnvironmentVariable("LENS_WIDE") is { Length: > 0 } size)
            {
                Speak("tr"); var to = size.Split('x').Select(int.Parse).ToArray(); Set("wide-", to[0], to[1], to.Length > 2 ? to[2] : 96); return;
            }
            // Every page in every size of Windows, only measured.
            if (fit != "")
            {
                foreach (string language in fit.Split(',')) foreach (bool small in new[] { false, true }) foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
                {
                    app.S.CompactView = small; Speak(language);
                    Set($".{language}{(small ? "-small" : "")}-{dpi}-", small ? 700 : 928, small ? 540 : 624, dpi);
                }
                File.WriteAllLines(Path.Combine(folder, "fit.txt"), edges.Where(e => e.Contains("scrolls")).Concat(steps.Distinct()).Concat(cuts.Distinct().Select(c => "cut  |  " + c)));
                return;
            }
            Set("en-", 928, 624); Dialogs("en-");
            Speak("tr"); Set("tr-", 928, 624); Dialogs("tr-");
            app.S.CompactView = true; Set("compact-", 700, 540); Speak("en"); Set("compact-en-", 700, 540); Speak("tr"); app.S.CompactView = false; Set("tr120-", 928, 624, 120);
            var cards = Replies();
            for (int i = 0; i < cards.Length; i++) { using var card = Panel(app, cards[i], 1.5f); card.Save(Path.Combine(folder, "card" + i + ".png"), ImageFormat.Png); Look("card" + i); }
            foreach (string language in new[] { "en", "tr" })
            {
                Speak(language);
                using var pop = new Popup(app, null, "GPT  /  ", [BuildHealth.Analyze(app.P).Card()]) { TestOffscreen = true };
                using var card = pop.Whole(144); card.Save(Path.Combine(folder, "card-check-" + language + ".png"), ImageFormat.Png); Look("card-check-" + language);
            }
            app.Replies.Clear(); app.AnswerText = ""; Page("empty", 0, 0); app.P.Skills.Clear(); app.P.CopiedGems.Clear(); app.P.TargetBuild = null; Page("noskills", 12, 0); Page("noguide", 13, 0);
            // A weapon for both hands takes two items off, and its changes have the longest names.
            Speak("en");
            string Blade(string kind, string name, int hit) => $"Item Class: {kind}\nRarity: Rare\n{name}\nTest Blade\n--------\nPhysical Damage: {hit}-{hit * 2}\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.50\n--------\nItem Level: 50\n--------\n+9 to Strength";
            string both = "Main " + app.P.Set; app.P.Record(both, Reader.Parse(Blade("Daggers", "Pale Fang", 30))); app.P.Record("Off " + app.P.Set, Reader.Parse(Blade("Daggers", "Dusk Fang", 28)));
            var great = Reader.Parse(Blade("Two Hand Swords", "Dire Edge", 90));
            var heavy = new LootReply("Dire Edge", "KORU", "", "+108 Weapon DPS, +5 Life per Enemy hit", "10% Base Critical Hit Chance, 27 Life per Enemy killed") { Slot = both, Candidate = 1, Certainty = .98, Out = new("DISENCHANT", "Regal Shard", false) };
            using (var pop = new Popup(app, Compare.All(app.P, great).First(r => r.Slot == both), "GPT  /  ", [heavy]) { TestOffscreen = true })
            using (var card = pop.Whole(144)) card.Save(Path.Combine(folder, "card-both.png"), ImageFormat.Png);
            var longer = new LootReply("Dire Edge", "KORU", "", "+20% Spell chance for 2 extra Projectiles", "15% Skill Movement Penalty reduction, 12% Cold Resistance") { Slot = both, Candidate = 1, Certainty = .98, Out = new("DISENCHANT", "Regal Shard", false) };
            using (var pop = new Popup(app, Compare.All(app.P, great).First(r => r.Slot == both), "GPT  /  ", [longer]) { TestOffscreen = true })
            using (var card = pop.Whole(144)) card.Save(Path.Combine(folder, "card-long.png"), ImageFormat.Png);
            Look("card-both");
            File.WriteAllLines(Path.Combine(folder, "cuts.txt"), cuts.Distinct()); File.WriteAllLines(Path.Combine(folder, "steps.txt"), steps.Distinct()); File.WriteAllLines(Path.Combine(folder, "edges.txt"), edges.Distinct());
            Theme.Stood = null; Theme.Cuts = null;
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    // Every control in every state it can have, side by side: at rest, under the pointer, pressed, reached with the keyboard and switched off.
    internal static void States(string folder)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-states-" + Guid.NewGuid().ToString("N"));
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = false;
        try
        {
            using var app = Make(Path.Combine(root, "data")); Obsidian.Dress(app.S);
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            void Call(Control c, string name, object with) => typeof(Control).GetMethod(name, hidden)!.Invoke(c, [with]);
            foreach (int dpi in new[] { 96, 144 })
            {
                using var form = new Form { BackColor = Theme.Black, ClientSize = new(1080 * dpi / 96, 900 * dpi / 96) };
                var s = new Sheet(dpi, Theme.Black) { W = 1040, Bounds = new(0, 0, form.ClientSize.Width, form.ClientSize.Height) };
                form.Controls.Add(s);
                string[] states = ["rest", "over", "pressed", "keyboard", "off"];
                var over = new List<Control>(); var held = new List<Control>();
                for (int i = 0; i < states.Length; i++) s.Txt(states[i], 130 + i * 185, 8, 170, 12, Theme.Muted);
                int y = 34;
                void Row(string name, int high, Func<int, Control> make)
                {
                    s.Txt(name, 10, y + 4, 116, 12, Theme.Muted);
                    for (int i = 0; i < states.Length; i++)
                    {
                        var c = make(130 + i * 185);
                        if (i is 1 or 2) over.Add(c); if (i == 2) held.Add(c); if (i == 3) c.Tag = "ring"; if (i == 4) c.Enabled = false;
                    }
                    y += high;
                }
                Row("button", 44, x => s.Button("Add skill", x, y, 130, () => { }, "", 32));
                Row("main", 52, x => s.Button("Save profile", x, y, 150, () => { }, "primary", 38));
                Row("quiet", 44, x => s.Button("Test sound", x, y, 110, () => { }, "quiet", 28));
                Row("picker", 44, x => s.Button("Near pointer   ▾", x, y, 160, () => { }, "", 30));
                Row("tool", 44, x => { var b = s.Button("", x, y, 34, () => { }, "tool", 34); b.Symbol = "\uE713"; return b; });
                Row("toggle", 44, x => s.Button("Auto-send", x, y, 130, () => { }, "toggleOn", 30));
                Row("switch", 40, x => s.Add(new ObsidianSwitch { Checked = true }, x, y, 60, 28));
                Row("switch off", 40, x => s.Add(new ObsidianSwitch(), x, y, 60, 28));
                Row("check", 36, x => s.Check("I verified these", true, x, y, 150));
                Row("check off", 36, x => s.Check("I verified these", false, x, y, 150));
                Row("swatch", 40, x => s.Add(new AccentSwatch(Theme.Gold, false, "Gold", () => { }), x, y, 28, 28));
                Row("swatch on", 40, x => s.Add(new AccentSwatch(Theme.Gold, true, "Gold", () => { }), x, y, 28, 28));
                Row("offer", 66, x => { var b = s.Button("Storm Trail", x, y, 170, () => { }, "offer", 54); b.Symbol = "Boots"; b.IndexTag = "Buy"; b.OfferColor = Theme.Good; return b; });
                Row("offer on", 66, x => { var b = s.Button("Storm Trail", x, y, 170, () => { }, "offerOn", 54); b.Symbol = "Boots"; b.IndexTag = "Buy"; b.OfferColor = Theme.Good; return b; });
                Row("choice", 44, x => s.Choices("a" + x, x, y, 170, ["English", "Türkçe"], 0, _ => { }, 32)[1]);
                Row("choice on", 44, x => s.Choices("b" + x, x, y, 170, ["English", "Türkçe"], 0, _ => { }, 32)[0]);
                Row("line", 68, x => { var b = s.Button("", x, y, 175, () => { }, "entry", 58); b.Symbol = "Boots"; b.Entry = ("Storm", "Equip", "14:24", default); b.IndexTag = "+34 Life"; b.OfferColor = Theme.Good; return b; });
                form.CreateControl(); _ = form.Handle; foreach (Control c in s.Controls) _ = c.Handle;
                foreach (var c in over) Call(c, "OnMouseEnter", EventArgs.Empty);
                foreach (var c in held) Call(c, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 4, 4, 0));
                // Each control is drawn on its own, because only one can be reached with the keyboard.
                using var shot = new Bitmap(s.Width, s.Height); s.DrawToBitmap(shot, s.ClientRectangle);
                using (var g = Graphics.FromImage(shot)) foreach (Control c in s.Controls)
                {
                    Theme.Ringed = c.Tag is "ring" ? c : null; using var one = new Bitmap(c.Width, c.Height); c.DrawToBitmap(one, c.ClientRectangle); g.DrawImage(one, c.Left, c.Top, c.Width, c.Height);
                }
                Theme.Ringed = null; shot.Save(Path.Combine(folder, $"states-{dpi}.png"), ImageFormat.Png);
                using var menu = Home.BuildMenu(_ => { }, ["Near pointer", "Top right", "Top left", "Bottom right", "Bottom left"], dpi, current: 2);
                menu.Items[1].Select(); menu.Size = menu.GetPreferredSize(Size.Empty); menu.CreateControl(); _ = menu.Handle; menu.PerformLayout();
                using var list = new Bitmap(menu.Width, menu.Height); menu.DrawToBitmap(list, menu.ClientRectangle); list.Save(Path.Combine(folder, $"menu-{dpi}.png"), ImageFormat.Png);
            }
            // The menu of the icon beside the clock, as it is filled when it opens.
            var tray = (ContextMenuStrip)typeof(Session).GetField("menu", hidden)!.GetValue(app)!;
            void Opened(ToolStripDropDown list, string name)
            {
                typeof(ToolStripDropDown).GetMethod("OnOpening", hidden)!.Invoke(list, [new System.ComponentModel.CancelEventArgs()]);
                list.CreateControl(); _ = list.Handle; list.PerformLayout(); list.Size = list.GetPreferredSize(Size.Empty);
                if (list.Items.Count > 1) list.Items[1].Select();
                using var seen = new Bitmap(list.Width, list.Height); list.DrawToBitmap(seen, list.ClientRectangle); seen.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
            Opened(tray, "tray");
            foreach (var part in tray.Items.OfType<ToolStripMenuItem>().Where(i => i.HasDropDownItems || i.Text == "Build").ToArray())
            {
                typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow", hidden)?.Invoke(part, [EventArgs.Empty]);
                Opened(part.DropDown, "tray-" + (part.Text == "Build" ? "build" : "tools"));
            }
            // The small text beside the pointer.
            using (var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, Location = new(-5000, -5000) })
            {
                home.Show();
                var hints = (ToolTip)typeof(Home).GetField("hints", hidden)!.GetValue(home)!;
                hints.SetToolTip(home, "Settings   Ctrl+,"); hints.Show("Settings   Ctrl+,", home, 40, 40, 4000);
                for (int i = 0; i < 40; i++) { Application.DoEvents(); Thread.Sleep(10); }
                nint tip = (nint)typeof(ToolTip).GetProperty("Handle", hidden)!.GetValue(hints)!;
                GetWindowRect(tip, out var at);
                using var small = new Bitmap(Math.Max(1, at.Right - at.Left), Math.Max(1, at.Bottom - at.Top));
                using (var g = Graphics.FromImage(small)) { var hdc = g.GetHdc(); PrintWindow(tip, hdc, 2); g.ReleaseHdc(hdc); }
                small.Save(Path.Combine(folder, "tip.png"), ImageFormat.Png);
            }
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        ActionButton.MotionOverride = old;
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    // Two pictures for a post, large enough to be read on a phone: the cards over the game and the window with the glass.
    internal static void Post(string folder)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-post-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Make(Path.Combine(root, "data"));
            Fill(app, Path.Combine(root, "data")); app.TestReviews(); Obsidian.Dress(app.S);
            var cards = Replies();
            using var pair = Pair(Path.Combine(root, "pair")); Obsidian.Dress(pair.S);
            const int w = 1600, gap = 44;
            using (var main = Panel(app, cards[0], 2.5f))
            using (var left = Panel(app, cards[1], 1.68f))
            using (var both = new Popup(pair, null, "GPT  /  ", pair.Replies) { TestOffscreen = true })
            using (var right = both.Whole((int)(96 * 1.68f)))
            {
                int top = 236, low = top + main.Height + gap, tall = Math.Max(left.Height, right.Height);
                using var stage = Stage(w, low + tall + 72, Color.FromArgb(22, 70, 48));
                using (var g = Graphics.FromImage(stage))
                {
                    Orb.Smooth(g);
                    var word = Orb.Cast("Is it an upgrade?", 104, Theme.Gold); Orb.Print(g, word, (w - word.Width) / 2, 132);
                    using var font = Obsidian.CreateFont(40, false, false, true); using var ink = new SolidBrush(Color.FromArgb(214, 202, 182));
                    using var mid = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString("Press Ctrl+C on the item. The answer appears over the game.", font, ink, new RectangleF(0, 156, w, 60), mid);
                    Lay(g, main, new Rectangle((w - main.Width) / 2, top, main.Width, main.Height), 18);
                    int side = (w - left.Width - right.Width) / 3;
                    Lay(g, left, new Rectangle(side, low, left.Width, left.Height), 18);
                    Lay(g, right, new Rectangle(w - side - right.Width, low, right.Width, right.Height), 18);
                }
                Save(stage, Path.Combine(folder, "reddit-1.png"));
            }
            app.Replies.AddRange(cards); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            string file = Path.Combine(root, "home.png");
            using (var home = new Home(app, 0) { TestDpi = 192 }) home.Preview(file, 860, 640, 0, 0);
            using (var page = new Bitmap(file))
            using (var stage = Stage(page.Width + 96, page.Height + 96, Color.FromArgb(22, 70, 48)))
            {
                using (var g = Graphics.FromImage(stage)) { Orb.Smooth(g); Lay(g, page, new Rectangle(48, 44, page.Width, page.Height), 18); }
                Save(stage, Path.Combine(folder, "reddit-2.png"));
            }
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
    internal static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-show-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Make(Path.Combine(root, "data"));
            Fill(app, Path.Combine(root, "data")); app.TestReviews();
            // What a new player sees: the look of a new installation.
            Obsidian.Dress(app.S);
            app.Replies.AddRange(Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            Bitmap Page(int page, int tab, int w = 1010, int h = 680)
            {
                string file = Path.Combine(root, Guid.NewGuid() + ".png");
                using (var home = new Home(app, page) { TestDpi = 120 }) home.Preview(file, w, h, page, tab);
                using var read = new Bitmap(file); return new Bitmap(read);
            }
            Color ember = Color.FromArgb(74, 52, 24), jade = Color.FromArgb(22, 70, 48);
            void Shot(string name, Color light, params Bitmap[] pages)
            {
                Beside(Path.Combine(folder, name + ".png"), light, pages);
                foreach (var page in pages) page.Dispose();
            }
            // The name of the application, cast from the same metal as a verdict.
            using (var stage = Stage(Wide, 470, ember))
            {
                using (var g = Graphics.FromImage(stage))
                {
                    Orb.Smooth(g);
                    var crest = Orb.Crest(176); g.DrawImage(crest, (Wide - 176) / 2, 44, 176, 176);
                    var word = Orb.Cast("Affixary", 118, Theme.Gold);
                    Orb.Print(g, word, (Wide - word.Width) / 2, 352);
                    Orb.Rule(g, Wide / 2 - 420, Wide / 2 + 420, 400, 2, 1, true);
                }
                Save(stage, Path.Combine(folder, "banner.png"));
            }
            Shot("home", jade, Page(0, 0));
            Shot("build", ember, Page(5, 0, 1010, 836));
            var cards = Replies();
            // A guide item that is not good enough yet, for the third colour a verdict can have.
            var raise = new LootReply("Viper Coil", "KORU", "It has the Fire Resistance you lack and room for one more modifier.", "+18% Fire Resistance, +21 Life", "9 Dexterity") { Slot = "Ring L", Candidate = 1, Milliseconds = 610, Out = new("UPGRADE", "Exalted Orb", false) };
            Moving(app, [cards[0], cards[1], raise], Path.Combine(folder, "verdict.png"));
            // Vendor mode with three offers.
            LootReply Offer(string name, string verdict, string why, string gains, string losses, string slot, string price, int n) => new(name, verdict, why, gains, losses) { Slot = slot, Candidate = n, Price = price, Milliseconds = 700, TopPick = n == 1 };
            app.Replies.Clear();
            app.Replies.AddRange([Offer("Storm Trail", "BUY", "Closes most of your Fire gap, and the speed is worth the price.", "+15% Movement Speed, +34 Life, +16% Fire Resistance", "24 Evasion", "Boots", "1,250 Gold", 1),
                Offer("Iron Loop", "PASS", "Frost Coil is better in every stat you use.", "+14 Mana", "28% Cold Resistance", "Ring R", "830 Gold", 2),
                Offer("Raw Brow", "PASS", "It costs more Life than the Resistance is worth.", "+9% Fire Resistance", "41 Life", "Helmet", "960 Gold", 3)]);
            app.VendorMode = true; Shot("vendor", jade, Page(0, 0)); app.VendorMode = false;
            using var pair = Pair(Path.Combine(root, "pair"));
            Obsidian.Dress(pair.S);
            Shot("pair", jade, PairPanel(pair, false), PairPanel(pair, true));
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
#endif
