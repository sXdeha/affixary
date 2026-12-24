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
        new("Storm Trail", "TAK", "More speed and life, and it closes most of the Fire gap.", "+15% Movement Speed, +34 Life, +16% Fire Resistance", "24 Evasion Rating") { Slot = "Boots", Candidate = 1, Milliseconds = 640 },
        new("Wrath Coat", "KORU", "Your coat has more life, and this one costs you Lightning Resistance. Salvage it to recover the quality and socket.", "+61 Evasion Rating", "42 Life, 31% Lightning Resistance") { Slot = "Body", Candidate = 2, Milliseconds = 580, Out = new("SALVAGE", "", false) },
        new("Iron Loop", "KORU", "Weaker than Frost Coil in every stat you use.", "+14 Mana", "28% Cold Resistance") { Slot = "Ring R", Candidate = 3, Milliseconds = 560, Out = new("SELL", "", false) }];

    static Bitmap Panel(Session app, LootReply card, float scale)
    {
        using var pop = new Popup(app, null, "GPT  /  ", [card]) { TestOffscreen = true, Demo = true };
        return pop.TestPicture((int)(96 * scale));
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
        return app;
    }

    static Bitmap PairPanel(Session app, bool open)
    {
        using var pop = new Popup(app, null, "GPT  /  ", app.Replies) { TestOffscreen = true };
        pop.TestPicture(96).Dispose();
        if (pop.Expanded != open) pop.ToggleDetails();
        var image = pop.TestPicture(144);
        // "See why" belongs to the clickable window above the card.
        pop.ClientSize = image.Size;
        using var tools = new OverlayClose(pop);
        tools.Bounds = tools.TargetBoundsFor(new Rectangle(Point.Empty, image.Size)); tools.Shape();
        using var bar = new Bitmap(tools.Width, tools.Height);
        using (var g = Graphics.FromImage(bar)) tools.RenderTools(g);
        using (var g = Graphics.FromImage(image))
        using (var button = tools.Region!.Clone())
        {
            button.Intersect(new Rectangle(0, tools.Height / 2, tools.Width, tools.Height));
            button.Translate(tools.Left, tools.Top); g.Clip = button;
            g.DrawImageUnscaled(bar, tools.Location);
        }
        return image;
    }

    // Two pictures side by side, centred on the same line.
    static void Beside(Bitmap a, Bitmap b, string path, Color light)
    {
        int tall = Math.Max(a.Height, b.Height);
        using var stage = Stage(a.Width + b.Width + 220, tall + 150, light);
        using (var g = Graphics.FromImage(stage))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Lay(g, a, new Rectangle(80, 66 + (tall - a.Height) / 2, a.Width, a.Height), 18); Lay(g, b, new Rectangle(140 + a.Width, 66 + (tall - b.Height) / 2, b.Width, b.Height), 18);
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

    static Bitmap Stage(int w, int h, Color warm)
    {
        var image = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image);
        g.Clear(Color.FromArgb(22, 24, 29));
        using var ring = new GraphicsPath(); ring.AddEllipse(-w / 4, -h / 2, w * 3 / 2, h * 3 / 2);
        using var glow = new PathGradientBrush(ring) { CenterPoint = new PointF(w / 2f, h * .3f), CenterColor = Color.FromArgb(150, warm), SurroundColors = [Color.FromArgb(0, warm)] };
        g.FillRectangle(glow, 0, 0, w, h);
        return image;
    }

    static void Save(Bitmap image, string path) => image.Save(path, ImageFormat.Png);

    // Every page and card in one look, as plain pictures without a frame around them.
    // The windows as Windows itself puts them together, with everything that lies on top of each other. They stand beside the screen.
    internal static void Real(string folder, string look)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-real-" + Guid.NewGuid().ToString("N"));
        bool? old = ActionButton.MotionOverride;
        try
        {
            using var app = Make(Path.Combine(root, "data"));
            app.S.Theme = look; Obsidian.Dress(app.S);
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
            home.TestPalette(); Rest(500);
            foreach (var form in Application.OpenForms.OfType<CommandPalette>().ToArray()) { Take(form.Handle, form.Width, form.Height, "palette"); form.Close(); }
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

    internal static void Pages(string folder, string look)
    {
        Directory.CreateDirectory(folder);
        string root = Path.Combine(Path.GetTempPath(), "affixary-pages-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Make(Path.Combine(root, "data"));
            app.S.Theme = look; Obsidian.Dress(app.S);
            app.Replies.AddRange(Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            void Page(string name, int page, int tab, int w = 1010, int h = 680)
            {
                using var home = new Home(app, page) { TestDpi = 120 };
                if (page == 1) home.TestSlot("Gloves");
                home.Preview(Path.Combine(folder, name + ".png"), w, h, page, tab);
            }
            Page("home", 0, 0); Page("build", 7, 0); Page("slot", 1, 0); Page("profile", 3, 0, 1010, 760); Page("settings", 4, 0, 1010, 760); Page("ai", 4, 1); Page("game", 4, 2); Page("overlay", 4, 3);
            Page("history", 8, 0); Page("memory", 7, 1); Page("wide", 0, 0, 1500, 860);
            app.S.CompactView = true; Page("compact", 0, 0, 720, 520); app.S.CompactView = false;
            var cards = Replies();
            for (int i = 0; i < cards.Length; i++) { using var card = Panel(app, cards[i], 1.5f); card.Save(Path.Combine(folder, "card" + i + ".png"), ImageFormat.Png); }
            app.Replies.Clear(); app.AnswerText = ""; Page("empty", 0, 0);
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
            // What a new player sees: the look of a new installation.
            app.S.Theme = Orb.Id; Obsidian.Dress(app.S);
            app.Replies.AddRange(Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
            Bitmap Page(int page, int tab, int w = 1010, int h = 680)
            {
                string file = Path.Combine(root, Guid.NewGuid() + ".png");
                using (var home = new Home(app, page) { TestDpi = 120 }) home.Preview(file, w, h, page, tab);
                using var read = new Bitmap(file); return new Bitmap(read);
            }
            Color warm = Color.FromArgb(74, 66, 92);
            void Shot(string name, Bitmap page, Color light)
            {
                using (page)
                using (var stage = Stage(page.Width + 160, page.Height + 150, light))
                {
                    using (var g = Graphics.FromImage(stage)) { g.SmoothingMode = SmoothingMode.AntiAlias; Lay(g, page, new Rectangle(80, 66, page.Width, page.Height), 18); }
                    Save(stage, Path.Combine(folder, name + ".png"));
                }
            }
            Shot("home", Page(0, 0), Color.FromArgb(52, 92, 72));
            Shot("build", Page(7, 0), warm);
            Shot("settings", Page(4, 0, 1010, 760), warm);
            app.S.CompactView = true; Shot("compact", Page(0, 0, 720, 520), warm); app.S.CompactView = false;
            var cards = Replies();
            using (var a = Panel(app, cards[0], 1.5f))
            using (var b = Panel(app, cards[1], 1.5f))
                Beside(a, b, Path.Combine(folder, "panel.png"), Color.FromArgb(58, 70, 84));
            using var pair = Pair(Path.Combine(root, "pair"));
            pair.S.Theme = Orb.Id; Obsidian.Dress(pair.S);
            using (var a = PairPanel(pair, false))
            using (var b = PairPanel(pair, true))
                Beside(a, b, Path.Combine(folder, "pair.png"), Color.FromArgb(52, 92, 72));
            // The other looks come last, so that they cannot touch the other pictures.
            Words.Apply(app.S); app.S.Theme = Aero.Plain; Obsidian.Dress(app.S);
            using var black = Page(0, 0);
            app.S.Theme = Aero.Id; Obsidian.Dress(app.S);
            using var aero = Page(0, 0);
            Beside(black, aero, Path.Combine(folder, "looks.png"), Color.FromArgb(38, 74, 100));
            app.S.Theme = Aero.Plain; Obsidian.Dress(app.S);
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(folder, "error.txt"), e.ToString()); }
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
#endif
