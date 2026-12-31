#if VERIFY_UI
using System.Diagnostics;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>Obsidian can be read in every accent and in both faces, and the change between them never flashes.</summary>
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
    internal static bool Same(Bitmap a, Bitmap b, Rectangle aside = default)
    {
        if (a.Size != b.Size) return false;
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) if (!aside.Contains(x, y) && a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }
    static Bitmap Shot(Home home) { var shot = new Bitmap(home.ClientSize.Width, home.ClientSize.Height); using var page = new Bitmap(home.Width, home.Height); home.DrawToBitmap(page, new(0, 0, home.Width, home.Height)); var at = home.PointToScreen(Point.Empty); using var g = Graphics.FromImage(shot); g.DrawImageUnscaled(page, home.Left - at.X, home.Top - at.Y); return shot; }

    internal static void Run(string folder, Action<bool, string> check)
    {
        bool? old = ActionButton.MotionOverride;
        string at = Path.Combine(folder, "looks-" + Guid.NewGuid().ToString("N"));
        try { Colors(check); Readable(folder, check); Change(folder, at, check); VerifyOrb.Run(folder, at + "-orb", check); VerifyFrame.Run(at + "-frame", check); }
        finally
        {
            ActionButton.MotionOverride = old;
            Obsidian.Dress(new State());
            foreach (string made in new[] { at, at + "-orb", at + "-frame" }) if (Directory.Exists(made)) Directory.Delete(made, true);
        }
    }

    static void Colors(Action<bool, string> check)
    {
        Obsidian.Dress(new State());
        var gold = Obsidian.ItemGold;
        check(Obsidian.Void.ToArgb() == Color.Black.ToArgb() && Obsidian.AccentId == "gold" && Obsidian.Booked, "the look is black glass, old gold and book letters");
        Obsidian.Dress(new State { OrbAccent = "cyan" });
        check(Obsidian.ItemGold != gold, "another accent colors the metal");
        Obsidian.Dress(new State { OrbAccent = "a color this version does not know" });
        check(Obsidian.ItemGold == gold, "an unknown accent is gold");
    }

    // The metal takes the accent, so every accent is measured on the light it throws itself.
    static void Readable(string folder, Action<bool, string> check)
    {
        var lines = new List<string>();
        foreach (var accent in Obsidian.Accents)
        {
            Obsidian.Dress(new State { OrbAccent = accent.Id });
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
        Obsidian.Dress(new State { OrbAccent = "violet" }); Obsidian.Dress(new State());
        check(Orb.Gilt.At(.72f).ToArgb() == Color.FromArgb(171, 135, 78).ToArgb() || Math.Abs(Orb.Gilt.At(.72f).R - 172) < 3 && Math.Abs(Orb.Gilt.At(.72f).B - 79) < 3, "gold comes back as it was " + Orb.Gilt.At(.72f));
        // Every size is the one that was asked for, whatever the scale of the main screen is.
        var wrong = new List<string>();
        foreach (int dpi in new[] { 96, 120, 144, 168, 192, 216, 240, 288 }) for (int px = 8; px <= 72; px++) if ((int)Math.Ceiling(dpi * ((px - Obsidian.Hair) * 72f / dpi) / 72) != px) wrong.Add($"{px}@{dpi}");
        foreach (string family in new[] { Obsidian.Book, "Segoe UI" }) for (int px = 8; px <= 72; px++)
        {
            using var font = Obsidian.Exact(family, px); nint made = font.ToHfont(); var log = new LogFace();
            GetObject(made, System.Runtime.InteropServices.Marshal.SizeOf<LogFace>(), ref log); DeleteObject(made); if (log.Height != -px) wrong.Add($"{family} {px}: {log.Height}");
            var said = TextRenderer.MeasureText("Hxg", font, new Size(999, 999), TextFormatFlags.NoPadding); using var near = new Font(family, px - .4f, GraphicsUnit.Pixel);
            if (said != TextRenderer.MeasureText("Hxg", near, new Size(999, 999), TextFormatFlags.NoPadding)) wrong.Add($"{family} {px} measured {said}");
        }
        check(wrong.Count == 0, "letters have the size that was asked for at every scale: " + string.Join(", ", wrong.Take(8)));
        // The player can ask for the plain letters.
        Obsidian.Dress(new State()); using (var book = Obsidian.CreateFont(14)) check(Obsidian.Booked && book.Name == Obsidian.Book, "Obsidian has its book letters");
        Obsidian.Dress(new State { Face = "sans" }); using (var plain = Obsidian.CreateFont(14)) check(!Obsidian.Booked && plain.Name.StartsWith("Segoe"), "the plain letters can be chosen");
        Obsidian.Dress(new State());
        File.WriteAllLines(Path.Combine(folder, "looks.txt"), lines);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    struct LogFace { public int Height, Width, Escapement, Orientation, Weight; public byte Italic, Underline, Strike, Charset, Out, Clip, Quality, Pitch; [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }
    [System.Runtime.InteropServices.DllImport("gdi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetObject(nint made, int size, ref LogFace face);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(nint made);

    static void Change(string folder, string at, Action<bool, string> check)
    {
        ActionButton.MotionOverride = true;
        var state = new State { ShowOverlay = false, QuickChecks = false, ReplySound = false, UiLanguage = "en", ReplyLanguage = "en" };
        Words.Apply(state); state.Active.Level = state.Active.SheetLevel = 48;
        Obsidian.Dress(state);
        var store = new Store(at);
        using var app = new Session(store, state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
        using var home = new Home(app, 4) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Opacity = .01 };
        app.Window = home; home.Show(); Until(() => false, 700);
        using var first = Shot(home);
        var size = home.Bounds;
        check(home.SetFace("sans") && !Obsidian.Booked && state.Face == "sans" && home.Bounds == size && home.TestMorph is { Moving: true }, "the letters change without the window moving");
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
            check(seen.All(v => v >= low && v <= high) && still, "the light never leaves the range of the two pictures, nothing flashes and nothing moves " + string.Join(" ", seen.Select(v => v.ToString("0.0"))));
        }
        morph.TestResume();
        check(Until(() => home.TestArrived, 3000), "the change ends");
        Until(() => !MotionClock.Active, 2000);
        check(!MotionClock.Active, "nothing runs after the change");
        check(Until(() => !app.Unwritten, 1000) && new Store(at).Load().Face == "sans", "the letters are saved");
        // Short enough that the first settings page has a good way to scroll.
        home.MinimumSize = Size.Empty; home.ClientSize = new(928, 390); Until(() => false, 350);
        var scroll = home.Controls.OfType<GlassBar>().SingleOrDefault();
        check(scroll is { Visible: true } && scroll.TestThumb.Height > 20, "a long page has a bar of its own");
        if (scroll != null)
        {
            // From the start to the middle. How far that is depends on the length of the page, which begins below the bar of the sections.
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, -500);
            var rest = scroll.TestThumb; int start = home.TestBody.Top, end = scroll.Height - home.TestBody.Height, hand = (int)(scroll.Height - rest.Height - 2 * rest.Y) / 2;
            scroll.TestDrag((int)rest.Y + 6, (int)rest.Y + 6 + hand);
            check(end < start && hand > 15 && Math.Abs(scroll.TestThumb.Y - rest.Y - hand) <= 2 && Math.Abs(home.TestBody.Top - (start + end) / 2f) <= 4,
                $"the bar can be pulled and the page follows {hand} {rest.Y} {scroll.TestThumb.Y} {start} {home.TestBody.Top} {end}");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5000); int down = home.TestBody.Top;
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, 5100);
            check(scroll.TestThumb.Bottom <= scroll.Height && home.TestBody.Top == down, "the bar stops at the end");
            scroll.TestDrag((int)scroll.TestThumb.Y + 6, -500);
        }
        home.Bounds = size; Until(() => false, 350);
        // Pressed again in the middle, it turns back from the picture on screen.
        home.SetFace("book"); Until(() => false, 90); home.SetFace("sans"); home.SetFace("book");
        check(Until(() => home.TestArrived, 3000) && Obsidian.Booked && state.Face == "book", "quick presses end on the last choice");
        Until(() => !MotionClock.Active, 2000);
        // This kind of picture shows the scroll bar of Windows, which lies under our own in the window. So that has to cover it down to the corner.
        var page = home.TestBody.Parent!; var strip = GlassBar.Of(page) is { Visible: true } glass ? glass.Bounds : Rectangle.Empty;
        check(strip.IsEmpty || strip.Right == page.Right && strip.Bottom == page.Bottom && strip.Top == page.Top, $"our bar covers the one of Windows {strip} {page.Bounds}");
        using (var again = Shot(home)) { bool same = Same(first, again, strip); if (!same) { first.Save(Path.Combine(folder, "letters-first.png")); again.Save(Path.Combine(folder, "letters-again.png")); } check(same, "the first letters come back exactly as they were"); }
        ActionButton.MotionOverride = false;
        home.SetAccent("violet");
        check(home.TestArrived && state.OrbAccent == "violet" && Obsidian.AccentId == "violet", "without animation effects the accent changes at once");
        home.Go(0); home.Go(7); home.SetCompact(true);
        check(home.TestArrived && home.Page == 7, "the pages and the compact view follow");
        home.SetAccent("gold");
        home.Close();
    }
}
#endif
