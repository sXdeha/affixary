#if VERIFY_UI
using System.Diagnostics;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>The two looks of the window: black stays exactly what it was, Aero can be read everywhere, and the change between them never flashes.</summary>
internal static class VerifyLooks
{
    static double Light(Color c)
    {
        static double Part(int v) { double x = v / 255d; return x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
        return .2126 * Part(c.R) + .7152 * Part(c.G) + .0722 * Part(c.B);
    }
    static double Contrast(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
    // The brightest place of the size of a letter.
    static Point where;
    static Color Brightest(Bitmap image, Rectangle part)
    {
        var worst = Color.Black; where = Point.Empty;
        for (int y = part.Top; y + 8 <= part.Bottom; y += 6) for (int x = part.Left; x + 8 <= part.Right; x += 6)
        {
            int r = 0, g = 0, b = 0;
            for (int v = 0; v < 8; v += 2) for (int h = 0; h < 8; h += 2) { var p = image.GetPixel(x + h, y + v); r += p.R; g += p.G; b += p.B; }
            var mean = Color.FromArgb(r / 16, g / 16, b / 16);
            if (Light(mean) > Light(worst)) { worst = mean; where = new(x, y); }
        }
        return worst;
    }
    static bool Same(Bitmap a, Bitmap b)
    {
        if (a.Size != b.Size) return false;
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }
    static Bitmap Shot(Home home) { var shot = new Bitmap(home.ClientSize.Width, home.ClientSize.Height); using var page = new Bitmap(home.Width, home.Height); home.DrawToBitmap(page, new(0, 0, home.Width, home.Height)); var at = home.PointToScreen(Point.Empty); using var g = Graphics.FromImage(shot); g.DrawImageUnscaled(page, home.Left - at.X, home.Top - at.Y); return shot; }

    internal static void Run(string folder, Action<bool, string> check)
    {
        string? forced = Environment.GetEnvironmentVariable("LENS_LOOK");
        Environment.SetEnvironmentVariable("LENS_LOOK", null);
        bool? old = ActionButton.MotionOverride;
        string at = Path.Combine(folder, "looks-" + Guid.NewGuid().ToString("N"));
        try { Colors(check); Readable(folder, check); Change(folder, at, check); VerifyOrb.Run(folder, at + "-orb", check); foreach (string look in new[] { Orb.Id, forced ?? Aero.Plain }.Distinct()) VerifyFrame.Run(at + "-" + look, look, check); }
        finally
        {
            Environment.SetEnvironmentVariable("LENS_LOOK", forced);
            ActionButton.MotionOverride = old;
            Obsidian.Dress(new State());
            foreach (string made in new[] { at, at + "-orb" }) if (Directory.Exists(made)) Directory.Delete(made, true);
        }
    }

    static void Colors(Action<bool, string> check)
    {
        Obsidian.Dress(new State());
        check(!Aero.On && Obsidian.Void.ToArgb() == Color.Black.ToArgb() && Obsidian.Ink.ToArgb() == Color.FromArgb(244, 243, 241).ToArgb() && Obsidian.Equip.ToArgb() == Color.FromArgb(128, 214, 167).ToArgb() && Obsidian.Sell.ToArgb() == Color.FromArgb(255, 146, 134).ToArgb(), "the usual look is black with its own colors");
        var gold = Obsidian.ItemGold;
        Obsidian.Dress(new State { Theme = "something new" });
        check(!Aero.On, "a look this version does not know stays black");
        Obsidian.Dress(new State { Theme = Aero.Id, Accent = "gold", AeroAccent = "cyan" });
        check(Aero.On && Obsidian.Void.ToArgb() != Color.Black.ToArgb() && Obsidian.ItemGold != gold, "Aero has its own accent");
        Obsidian.Dress(new State());
        check(!Aero.On && Obsidian.ItemGold == gold, "black comes back with the accent it had");
    }

    // Text is measured against the brightest place it can stand on, not against an average.
    static void Readable(string folder, Action<bool, string> check)
    {
        Obsidian.Dress(new State { Theme = Aero.Id });
        var lines = new List<string>();
        foreach (var (w, h, dpi) in new[] { (1010, 680, 96), (720, 520, 96), (1500, 860, 96), (1392, 936, 144) })
            foreach (var view in new[] { Aero.View.Meadow, Aero.View.Shore, Aero.View.Quiet, Aero.View.Still })
            {
                float u = dpi / 96f;
                using var scene = Aero.Ground(new(w, h), dpi, Backdrop.Shade(Obsidian.Equip, .2f), new(w / 2f, h * .38f), new(1040 * u, 660 * u), view);
                // The dock and the horizon begin below the last line of a page.
                int bottom = view <= Aero.View.Shore ? (int)(h - (GearDock.Reserve + 34) * u) : view == Aero.View.Quiet ? (int)(h - 34 * u) : h, side = (int)(w * .17f);
                var worst = Brightest(scene.Image, Rectangle.FromLTRB(side, (int)(60 * u), w - side, bottom));
                double ink = Contrast(Obsidian.Ink, worst), muted = Contrast(Obsidian.InkMuted, worst), least = new[] { Obsidian.Equip, Obsidian.Sell, Obsidian.Brass, Obsidian.ItemGold }.Min(c => Contrast(c, worst));
                lines.Add($"{w}x{h} {dpi} {view}: ink {ink:0.0} muted {muted:0.0} verdict {least:0.0} on {worst.R},{worst.G},{worst.B} at {where.X},{where.Y}");
                check(ink >= 5.5 && muted >= 4.5 && least >= 3.7, "text can be read on the sky " + lines[^1]);
            }
        foreach (var (h, view) in new[] { (300, Aero.View.Card), (420, Aero.View.Card), (180, Aero.View.Plain) })
        {
            using var card = Aero.Ground(new(440, h), 96, Backdrop.Shade(Obsidian.Equip, .19f), new(220, 100), new(550, 330), view);
            var worst = Brightest(card.Image, Rectangle.FromLTRB(view == Aero.View.Card ? 84 : 24, 40, view == Aero.View.Card ? 356 : 416, h - 16));
            double muted = Contrast(Obsidian.InkMuted, worst), least = new[] { Obsidian.Equip, Obsidian.Sell }.Min(c => Contrast(c, worst));
            lines.Add($"card {h}: muted {muted:0.0} verdict {least:0.0} on {worst.R},{worst.G},{worst.B} at {where.X},{where.Y}");
            check(muted >= 4.5 && least >= 3.7, "text can be read on the card " + lines[^1]);
        }
        check(Contrast(Obsidian.Void, Obsidian.ItemGold) >= 4.5, "the main button can be read");
        // What a window costs while its size is pulled.
        var times = new List<double>();
        for (int i = 0; i < 12; i++)
        {
            long start = Stopwatch.GetTimestamp();
            using var one = Aero.Ground(new(1400 + i, 900), 96, Color.FromArgb(20, 40, 30), new(700, 300), new(1040, 660), Aero.View.Meadow);
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort(); lines.Add($"a new sky of 1400x900: median {times[6]:0.0} ms, worst {times[^1]:0.0} ms");
        check(times[6] < 90, "a new sky is quick " + lines[^1]);
        File.WriteAllLines(Path.Combine(folder, "looks.txt"), lines);
    }

    static void Change(string folder, string at, Action<bool, string> check)
    {
        ActionButton.MotionOverride = true;
        var state = new State { ShowOverlay = false, QuickChecks = false, ReplySound = false, UiLanguage = "en", ReplyLanguage = "en", Accent = "gold" };
        Words.Apply(state); state.Active.Level = state.Active.SheetLevel = 48;
        Obsidian.Dress(state);
        var store = new Store(at);
        using var app = new Session(store, state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
        using var home = new Home(app, 4) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Opacity = .01 };
        app.Window = home; home.Show(); Until(() => false, 700);
        using var black = Shot(home);
        var size = home.Bounds;
        check(home.SetTheme(Aero.Id) && Aero.On && state.Theme == Aero.Id && home.Bounds == size && home.TestMorph is { Moving: true }, "the window passes into Aero without moving");
        if (home.TestMorph is not { } morph) return;
        morph.TestPause();
        using (var sheet = new Bitmap(6 * 320, 250))
        {
            double last = -1; bool rising = true, still = true; int n = 0;
            using (var g = Graphics.FromImage(sheet)) for (int ms = 0; ms <= 420; ms += 21)
            {
                var (window, picture) = morph.TestAt(ms);
                using (picture)
                {
                    double glow = Glow(picture); rising &= glow >= last - 1; last = glow; still &= window == size;
                    if (ms % 84 == 0) g.DrawImage(picture, new Rectangle(n++ * 320, 0, 316, picture.Height * 316 / picture.Width));
                }
            }
            sheet.Save(Path.Combine(folder, "looks-change.png"));
            check(rising && still, "the light only rises on the way, nothing flashes and nothing moves");
        }
        morph.TestResume();
        check(Until(() => home.TestMorph == null, 3000), "the change ends");
        Until(() => !MotionClock.Active, 2000);
        check(!MotionClock.Active, "nothing runs after the change");
        check(new Store(at).Load().Theme == Aero.Id, "the look is saved");
        using (var aero = Shot(home)) check(Glow(aero) > Glow(black) * 3, "the page stands on the sky");
        home.ClientSize = new(928, 520); Until(() => false, 250);
        var scroll = home.Controls.OfType<GlassBar>().SingleOrDefault();
        check(scroll is { Visible: true } && scroll.TestThumb.Height > 20, "a long page has a bar of glass");
        if (scroll != null)
        {
            using (var strip = new Bitmap(scroll.Width, scroll.Height))
            {
                // A window printed as a whole shows what lies below, so the bar is asked on its own.
                scroll.DrawToBitmap(strip, new(0, 0, strip.Width, strip.Height));
                var sky = strip.GetPixel(1, strip.Height / 2); var pill = strip.GetPixel(strip.Width / 2, (int)scroll.TestThumb.Y + 12);
                check(sky.B > 90 && Light(pill) > Light(sky) * 2 && home.Controls.GetChildIndex(scroll) < home.Controls.IndexOf(home.TestBody.Parent!), "the sky is seen behind the bar, which lies above the one of Windows");
            }
            int top = (int)scroll.TestThumb.Y;
            scroll.TestDrag(top + 6, top + 70);
            check(scroll.TestThumb.Y > top + 50 && home.TestBody.Top < 0, "the bar can be pulled and the page follows");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5000); int down = home.TestBody.Top;
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5100);
            check(scroll.TestThumb.Bottom <= scroll.Height && home.TestBody.Top == down, "the bar stops at the end");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, -500);
        }
        home.Bounds = size; Until(() => false, 250);
        // Pressed again in the middle, it turns back from the picture on screen.
        home.SetTheme(Aero.Plain); Until(() => false, 90); home.SetTheme(Aero.Id); home.SetTheme(Aero.Plain);
        check(Until(() => home.TestMorph == null, 3000) && !Aero.On && state.Theme == Aero.Plain && state.Accent == "gold", "quick presses end on the last choice");
        Until(() => !MotionClock.Active, 2000);
        check(!home.Controls.OfType<GlassBar>().Any(b => b.Visible), "black keeps the bar of Windows");
        using (var again = Shot(home)) check(Same(black, again), "black looks exactly as before");
        ActionButton.MotionOverride = false;
        home.SetTheme(Aero.Id);
        check(home.TestMorph == null && Aero.On, "without animation effects the look changes at once");
        home.Go(0); home.Go(7); home.SetCompact(true);
        check(home.TestMorph == null && Aero.On && home.Page == 7, "the pages and the compact view follow");
        home.SetTheme(Aero.Plain);
        home.Close();
    }
}
#endif
