#if VERIFY_UI
using System.Diagnostics;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>The two looks of the window: black stays exactly what it was, Obsidian can be read in every accent, and the change between them never flashes.</summary>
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
        try { Colors(check); Readable(folder, check); Change(folder, at, check); VerifyOrb.Run(folder, at + "-orb", check); foreach (string look in new[] { Orb.Id, forced ?? Orb.BlackId }.Distinct()) VerifyFrame.Run(at + "-" + look, look, check); }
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
        check(!Orb.On && Obsidian.Void.ToArgb() == Color.Black.ToArgb() && Obsidian.Ink.ToArgb() == Color.FromArgb(244, 243, 241).ToArgb() && Obsidian.Equip.ToArgb() == Color.FromArgb(128, 214, 167).ToArgb() && Obsidian.Sell.ToArgb() == Color.FromArgb(255, 146, 134).ToArgb(), "the usual look is black with its own colors");
        var gold = Obsidian.ItemGold;
        Obsidian.Dress(new State { Theme = "something new" });
        check(!Orb.On, "a look this version does not know stays black");
        Obsidian.Dress(new State { Theme = Orb.Id, Accent = "gold", OrbAccent = "cyan" });
        check(Orb.On && Obsidian.ItemGold != gold, "Obsidian has its own accent");
        Obsidian.Dress(new State());
        check(!Orb.On && Obsidian.ItemGold == gold, "black comes back with the accent it had");
    }

    // The metal takes the accent, so every accent is measured on the light it throws itself.
    static void Readable(string folder, Action<bool, string> check)
    {
        var lines = new List<string>();
        foreach (var accent in Obsidian.Accents)
        {
            Obsidian.Dress(new State { Theme = Orb.Id, OrbAccent = accent.Id });
            var ground = Backdrop.Shade(Obsidian.ItemGold, .2f);
            double ink = Contrast(Obsidian.Ink, ground), muted = Contrast(Obsidian.InkMuted, ground), mark = Contrast(Obsidian.ItemGold, ground);
            lines.Add($"{accent.Id}: ink {ink:0.0} muted {muted:0.0} accent {mark:0.0}");
            check(ink >= 5.5 && muted >= 4.5 && mark >= 3.7, "text can be read in " + lines[^1]);
            // Lines, frames and quiet text have the hue of the accent. Silver has none.
            foreach (var (name, c) in new[] { ("frame", Orb.Gilt.At(.72f)), ("shadow", Orb.Bronze.At(.78f)), ("line", Obsidian.LineBright), ("muted text", Obsidian.InkMuted), ("fire", Orb.Hot.At(.55f)) })
            {
                float off = Math.Abs(c.GetHue() - Obsidian.ItemGold.GetHue()); off = Math.Min(off, 360 - off);
                check(accent.Id == "silver" ? c.GetSaturation() < .16f : off < 26, $"the {name} of {accent.Id} has the color of the accent: {c.R},{c.G},{c.B}, {off:0} degrees off");
            }
            check(Obsidian.Equip.GetHue() is > 80 and < 150 && Obsidian.Sell.GetHue() is < 25 or > 345, "green and red keep their meaning in " + accent.Id);
        }
        Obsidian.Dress(new State { Theme = Orb.Id, OrbAccent = "violet" }); Obsidian.Dress(new State { Theme = Orb.Id });
        check(Orb.Gilt.At(.72f).ToArgb() == Color.FromArgb(171, 135, 78).ToArgb() || Math.Abs(Orb.Gilt.At(.72f).R - 172) < 3 && Math.Abs(Orb.Gilt.At(.72f).B - 79) < 3, "gold comes back as it was " + Orb.Gilt.At(.72f));
        // The face of the letters belongs to the look until the player asks for the other one.
        Obsidian.Dress(new State { Theme = Orb.Id }); check(Obsidian.Booked, "Obsidian has its book letters");
        Obsidian.Dress(new State { Theme = Orb.Id, Face = "sans" }); using (var plain = Obsidian.CreateFont(14)) check(!Obsidian.Booked && plain.Name.StartsWith("Segoe"), "Obsidian can have the plain letters");
        Obsidian.Dress(new State()); check(!Obsidian.Booked, "black has its plain letters");
        Obsidian.Dress(new State { Face = "book" }); using (var book = Obsidian.CreateFont(14)) check(Obsidian.Booked && book.Name == Obsidian.Book, "black can have the book letters");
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
        check(home.SetTheme(Orb.Id) && Orb.On && state.Theme == Orb.Id && home.Bounds == size && home.TestMorph is { Moving: true }, "the window passes into Obsidian without moving");
        if (home.TestMorph is not { } morph) return;
        morph.TestPause();
        using (var sheet = new Bitmap(6 * 320, 250))
        {
            var seen = new List<double>(); bool still = true; int n = 0;
            using (var g = Graphics.FromImage(sheet)) for (int ms = 0; ms <= 420; ms += 21)
            {
                var (window, picture) = morph.TestAt(ms);
                using (picture)
                {
                    seen.Add(Glow(picture)); still &= window == size;
                    if (ms % 84 == 0) g.DrawImage(picture, new Rectangle(n++ * 320, 0, 316, picture.Height * 316 / picture.Width));
                }
            }
            sheet.Save(Path.Combine(folder, "looks-change.png"));
            double low = Math.Min(seen[0], seen[^1]) - 1, high = Math.Max(seen[0], seen[^1]) + 1;
            check(seen.All(v => v >= low && v <= high) && still, "the light never leaves the range of the two looks, nothing flashes and nothing moves " + string.Join(" ", seen.Select(v => v.ToString("0.0"))));
        }
        morph.TestResume();
        check(Until(() => home.TestMorph == null, 3000), "the change ends");
        Until(() => !MotionClock.Active, 2000);
        check(!MotionClock.Active, "nothing runs after the change");
        check(new Store(at).Load().Theme == Orb.Id, "the look is saved");
        home.ClientSize = new(928, 520); Until(() => false, 350);
        var scroll = home.Controls.OfType<GlassBar>().SingleOrDefault();
        check(scroll is { Visible: true } && scroll.TestThumb.Height > 20, "a long page has a bar of its own");
        if (scroll != null)
        {
            int top = (int)scroll.TestThumb.Y;
            scroll.TestDrag(top + 6, top + 70);
            check(scroll.TestThumb.Y > top + 50 && home.TestBody.Top < 0, "the bar can be pulled and the page follows");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5000); int down = home.TestBody.Top;
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5100);
            check(scroll.TestThumb.Bottom <= scroll.Height && home.TestBody.Top == down, "the bar stops at the end");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, -500);
        }
        home.Bounds = size; Until(() => false, 350);
        // Pressed again in the middle, it turns back from the picture on screen.
        home.SetTheme(Orb.BlackId); Until(() => false, 90); home.SetTheme(Orb.Id); home.SetTheme(Orb.BlackId);
        check(Until(() => home.TestMorph == null, 3000) && !Orb.On && state.Theme == Orb.BlackId && state.Accent == "gold", "quick presses end on the last choice");
        Until(() => !MotionClock.Active, 2000);
        check(!home.Controls.OfType<GlassBar>().Any(b => b.Visible), "black keeps the bar of Windows");
        using (var again = Shot(home)) check(Same(black, again), "black looks exactly as before");
        ActionButton.MotionOverride = false;
        home.SetTheme(Orb.Id);
        check(home.TestMorph == null && Orb.On, "without animation effects the look changes at once");
        home.Go(0); home.Go(7); home.SetCompact(true);
        check(home.TestMorph == null && Orb.On && home.Page == 7, "the pages and the compact view follow");
        home.SetTheme(Orb.BlackId);
        home.Close();
    }
}
#endif
