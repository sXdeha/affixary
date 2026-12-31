#if VERIFY_UI
using System.Reflection;
using System.Runtime.InteropServices;
namespace Lens;

/// <summary>What stands around a page: its scroll bar, the strip under the dock and the name above a tile.</summary>
internal static class VerifyFrame
{
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] keys); // Only for this thread.
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
    static bool Has(Control c, int bar) => (GetWindowLongW(c.Handle, -16) & bar) != 0;

    internal static void Run(string root, Action<bool, string> check)
    {
        bool? motion = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        foreach (var (language, dpi) in new[] { ("tr", 96), ("en", 120) }) foreach (bool small in new[] { false, true })
        {
            string where = $"{language} {dpi}{(small ? " compact" : "")}";
            var state = new State { UiLanguage = language, ReplyLanguage = language, ChatMode = true, UseApi = false, AutoTrack = true, ShowOverlay = false, ReplySound = false, CompactView = small };
            Words.Apply(state); Obsidian.Dress(state);
            using var app = new Session(new Store(Path.Combine(root, "frame-" + where.Replace(' ', '-'))), state, () => "not an item") { TestBridge = true };
            typeof(GameCopy).GetProperty("Listening", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(app.Capture, true);
            using var home = new Home(app, 4) { TestDpi = dpi, StartPosition = FormStartPosition.Manual, Location = new(-6000, 100), ShowInTaskbar = false };
            app.Window = home; home.Show(); home.Location = new(-6000, 100);
            check(VerifyPolish.Until(() => home.TestBody is { Parent: not null }, 3000), "the window opens " + where);
            var host = (Control)home.TestBody.Parent!;
            bool across = false; string tall = "", wide = "";
            foreach (int page in new[] { 0, 7, 8, 1, 3, 4, 0 })
            {
                home.Go(page);
                VerifyPolish.Until(() => { across |= Has(host, 0x00100000); return home.TestStage is { IsAnimating: true }; }, 200);
                VerifyPolish.Until(() => { across |= Has(host, 0x00100000); return !home.TestStage.IsAnimating; }, 2500);
                if (page is 0 or 7 or 8 or 1 && Has(host, 0x00200000)) tall += $" {page}:{home.TestBody.Bottom}>{host.Height}";
                if (home.TestBody.Right > host.ClientSize.Width || home.TestBody.Left < 0) wide += $" {page}:{home.TestBody.Bounds} in {host.ClientSize}";
            }
            check(!across, "no page shows the bar at its lower edge " + where);
            check(tall == "", "the first pages fit without scrolling " + where + tall);
            check(wide == "", "no page lies under its scroll bar " + where + wide);

            // The page glides over the light. The picture of it is the page, and the page itself is already where it will stand.
            var page5 = (PageHost)host; var glide = page5.Glide!;
            home.Go(5); VerifyPolish.Until(() => home.TestStage is { IsAnimating: true }, 400);
            check(!home.TestDock.Visible || !home.TestStage.Visible || home.Controls.GetChildIndex(home.TestStage) > home.Controls.GetChildIndex(home.TestDock), "a page change stays under the dock " + where);
            VerifyPolish.Until(() => !home.TestStage.IsAnimating && !MotionClock.Active, 4000);
            check(Has(host, 0x00200000), "the long page scrolls " + where);
            glide.To(70, PageScroll.Wheel);
            check(glide.Active && glide.Goal == 70 && page5.AutoScrollPosition.Y == -70 && glide.TestAt < 70, $"a turn of the wheel starts a glide {where} {glide.TestAt}");
            // Windows can ask the window to paint while its page is printed. It gets its own light then.
            using (var calm = new Bitmap(60, 40)) using (var busy = new Bitmap(60, 40))
            {
                using (var g = Graphics.FromImage(calm)) Backdrop.Under(g, home.TestDock, Color.Black);
                Backdrop.Flat = (home.TestBody, Color.White);
                try { using var g = Graphics.FromImage(busy); Backdrop.Under(g, home.TestDock, Color.Black); } finally { Backdrop.Flat = null; }
                bool same = true; for (int y = 0; y < 40; y += 3) for (int x = 0; x < 60; x += 3) same &= calm.GetPixel(x, y) == busy.GetPixel(x, y);
                check(same, "only the printed page loses its light " + where);
            }
            // Laid straight on a window the light is the same picture as the drawn one, past its end and in one part of it too.
            {
                Bitmap Lit(bool straight, Rectangle? part)
                {
                    var face = new Bitmap(home.ClientSize.Width + 160, home.ClientSize.Height + 120, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    using var g = Graphics.FromImage(face); g.Clear(Color.Crimson); IntPtr dc = g.GetHdc();
                    try { using var on = Graphics.FromHdc(dc); if (part is { } p) on.SetClip(p); home.Light!.Paint(on, new(-80, -60), straight: straight); } finally { g.ReleaseHdc(dc); }
                    return face;
                }
                foreach (var part in new Rectangle?[] { null, new(33, 41, 300, 170) })
                {
                    using var drawn = Lit(false, part); using var laid = Lit(true, part);
                    check(VerifyLooks.Same(drawn, laid), $"the light laid straight is the drawn one {where} {(part == null ? "whole" : "in one part")}");
                }
            }
            glide.To(130, 0);
            var lens = glide.Bounds;
            using (var shown = glide.TestFrame()) using (var real = home.TestStage.Shoot(host, lens, home.Light, live: false, tall: true))
            {
                int most = 0; long sum = 0; for (int y = 0; y < shown.Height; y += 3) for (int x = 0; x < shown.Width; x += 3) { var p = shown.GetPixel(x, y); var q = real!.Image.GetPixel(x, y); int d = Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))); most = Math.Max(most, d); sum += d; }
                double mean = sum / (shown.Width * shown.Height / 9d);
                check(most <= 48 && mean < .8, $"the gliding page is the real page {where} {most} {mean:0.00}");
                // The page goes on below its area, so its last row is only light, in the glide as in the page that stands.
                using var light = TransitionStage.Ground(lens, home.Light); int low = lens.Height - 1, off = 0;
                for (int x = 0; x < lens.Width; x++) { var p = light.Image.GetPixel(x, low); foreach (var q in new[] { shown.GetPixel(x, low), real!.Image.GetPixel(x, low) }) off = Math.Max(off, Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)))); }
                check(off <= 2, $"no line of the page is cut in half at its lower edge {where} {off}");
                check(PageEdge.Cover(0, 0, 96) == 0 && PageEdge.Cover(0, 200, 96) == 256 && PageEdge.Cover(0, 6, 96) is > 0 and < 80 && PageEdge.Cover(29, 200, 96) < 4 && PageEdge.Cover(31, 200, 96) == 0, "the end of a page is not covered");
            }
            check(VerifyPolish.Until(() => !glide.Active, 2000) && page5.AutoScrollPosition.Y == -130 && !glide.Visible, "the glide ends at its goal " + where);
            // The first button of the page has the focus, as after a click on it. Scrolling away from it holds, a layout does not bring it back.
            var first = home.TestBody.Controls.OfType<ActionButton>().OrderBy(b => b.Top).First(b => b.CanSelect);
            glide.To(0, 0); VerifyPolish.Until(() => !glide.Active, 2000);
            home.ActiveControl = first; int far = first.Bottom + home.TestBody.Top + 20;
            glide.To(far, PageScroll.Wheel); VerifyPolish.Until(() => !glide.Active, 2000); home.PerformLayout(); page5.PerformLayout();
            check(page5.AutoScrollPosition.Y == -far, $"the page stays where it was scrolled to {where} {-page5.AutoScrollPosition.Y} of {far}");
            home.RefreshPage(); VerifyPolish.Until(() => !home.TestStage.IsAnimating, 2500);
            check(page5.AutoScrollPosition.Y == -far, $"a refresh keeps the place {where} {-page5.AutoScrollPosition.Y} of {far}");
            // The keyboard still finds its button.
            first = home.TestBody.Controls.OfType<ActionButton>().OrderBy(b => b.Top).First(b => b.CanSelect);
            var last = home.TestBody.Controls.OfType<ActionButton>().OrderBy(b => b.Top).Last(b => b.CanSelect);
            home.ActiveControl = last; var keys = new byte[256]; keys[9] = 0x80; SetKeyboardState(keys);
            try { home.ActiveControl = first; } finally { SetKeyboardState(new byte[256]); }
            check(page5.ClientRectangle.Contains(page5.RectangleToClient(first.RectangleToScreen(first.ClientRectangle))), "a key brings the focused button into view " + where);
            home.Go(0); VerifyPolish.Until(() => !home.TestStage.IsAnimating, 2500);

            var dock = home.TestDock; string cut = "";
            for (int i = 0; i < 10; i++)
            {
                dock.TestPointer(dock.TestMiddle(i), GearDock.FullHeight - 40);
                var (room, need) = dock.TestName; if (need > room) cut += $" {i}:{need:0.0}>{room:0.0}";
            }
            check(cut == "", "the name above a tile is never cut " + where + cut);
        }
        // What is opaque stays, what is empty shows the light, also in the few pixels beside the wide steps.
        {
            uint[] row = new uint[37], sky = new uint[37], black = new uint[37], white = new uint[37];
            for (int i = 0; i < 37; i++) { sky[i] = 0xFF204060u + (uint)i; black[i] = i % 2 == 0 ? 0xFFAA5511u : 0xFF000000u; white[i] = i % 2 == 0 ? 0xFFAA5511u : 0xFFFFFFFFu; }
            PageScroll.Lay(row, sky, black, white); bool right = true;
            for (int i = 0; i < 37; i++) right &= row[i] == (i % 2 == 0 ? black[i] : sky[i]);
            check(right, "a page is laid over the light exactly");
        }
        // The window may be painted while its next light is still being made.
        using (var light = new Backdrop()) using (var face = new Bitmap(300, 200))
        {
            light.Set(Color.FromArgb(40, 30, 10), 96, new(150, 100), 300, 200); int asked = 0; bool whole = true;
            Backdrop.TestMaking = b => { asked++; try { using var g = Graphics.FromImage(face); b.Paint(g, Point.Empty, true); } catch (ArgumentException) { whole = false; } };
            try { light.Set(Color.FromArgb(10, 30, 40), 96, new(160, 120), 320, 240); light.Set(Color.FromArgb(10, 60, 40), 96, new(160, 120), 320, 240); } finally { Backdrop.TestMaking = null; }
            check(whole && asked == 2, $"the light stays whole while the next one is made {asked}");
        }
        // A dialog has one light from edge to edge.
        {
            var state = new State { UiLanguage = "en", ReplyLanguage = "en" }; Words.Apply(state); Obsidian.Dress(state);
            using var app = new Session(new Store(Path.Combine(root, "frame-guide")), state, () => "") { TestBridge = true };
            using var guide = new BuildGuideDialog(app, null, false) { StartPosition = FormStartPosition.Manual, Location = new(-6000, 100), ShowInTaskbar = false };
            guide.Show(); guide.Location = new(-6000, 100); Application.DoEvents();
            using var shot = new Bitmap(guide.ClientSize.Width, guide.ClientSize.Height);
            var panel = guide.Controls.OfType<PageHost>().Single(); panel.DrawToBitmap(shot, panel.Bounds);
            var page = panel.Controls[0]; int jump = 0;
            for (int y = page.Bottom - 14; y < page.Bottom - 2; y += 2) { var p = shot.GetPixel(page.Left - 2, y); var q = shot.GetPixel(page.Left + 1, y); jump = Math.Max(jump, Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)))); }
            check(jump <= 6, $"the light of a dialog has no edge {jump}");
            guide.Close();
        }
        // Low letters keep their tails in a line that is a little too short for them.
        using (var tight = new Bitmap(200, 60)) using (var roomy = new Bitmap(200, 60)) using (var face = Obsidian.CreateFont(13))
        {
            using (var g = Graphics.FromImage(tight)) { g.Clear(Color.Black); Theme.Draw(g, "\u015Fgyp", face, new(10, 22, 180, 16), Color.White); }
            using (var g = Graphics.FromImage(roomy)) { g.Clear(Color.Black); Theme.Draw(g, "\u015Fgyp", face, new(10, 10, 180, 40), Color.White); }
            int Ink(Bitmap b) { int n = 0; for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (b.GetPixel(x, y).G > 60) n++; return n; }
            check(Ink(tight) == Ink(roomy) && Ink(roomy) > 40, $"low letters are not cut {Ink(tight)} of {Ink(roomy)}");
        }
        // A part of a page shows what lies there and not what stands at the top of the page.
        using (var sheet = new Sheet(96, Color.Black) { W = 300, Size = new(300, 400) })
        using (var part = new Bitmap(300, 60))
        {
            sheet.Center("TITLE", 0, 0, 300, 38, 28, Color.White, true); sheet.Txt("TITLE", 0, 0, 300, 28, Color.White, true, 38);
            int Lit() { int n = 0; for (int y = 0; y < part.Height; y++) for (int x = 0; x < part.Width; x++) if (part.GetPixel(x, y).G > 90) n++; return n; }
            using (var g = Graphics.FromImage(part)) { g.Clear(Color.Black); sheet.PaintPart(g, new(0, -300), new(0, 300, 300, 60)); }
            int below = Lit();
            using (var g = Graphics.FromImage(part)) { g.Clear(Color.Black); sheet.PaintPart(g, new(0, 0), new(0, 0, 300, 60)); }
            check(below == 0 && Lit() > 100, $"the title of a page does not appear behind the dock {below}");
        }
        ActionButton.MotionOverride = motion;
    }
}
#endif
