#if VERIFY_UI
using static Lens.Theme;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>A sign stands in the middle of its button, the choices of a section stay where they are, and nothing of the menu is cut on the way to another size.</summary>
internal static class VerifyMiddle
{
    // The middle of what is brighter than its ground, counted from the middle of the box.
    static (float X, float Y, bool Any) Off(Bitmap shot, RectangleF box, int least)
    {
        int l = int.MaxValue, t = int.MaxValue, r = -1, b = -1;
        for (int y = Math.Max(0, (int)MathF.Ceiling(box.Top)); y < Math.Min(shot.Height, (int)box.Bottom); y++) for (int x = Math.Max(0, (int)MathF.Ceiling(box.Left)); x < Math.Min(shot.Width, (int)box.Right); x++)
        {
            var p = shot.GetPixel(x, y);
            if (Math.Max(p.R, Math.Max(p.G, p.B)) < least) continue;
            l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y);
        }
        return r < 0 ? (0, 0, false) : ((l + r + 1) / 2f - (box.Left + box.Width / 2), (t + b + 1) / 2f - (box.Top + box.Height / 2), true);
    }
    internal static void Run(string folder, Action<bool, string> check)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = false;
        var log = new List<string>();
        try
        {
            foreach (string sign in new[] { "\uE721", "\uE713", "\uE76C", "\uE76B", "\uE70D", "\uE718", "\uE77A", "\uE896" }) foreach (int size in new[] { 14, 16, 17, 20, 21, 24, 32 })
            {
                using var shot = new Bitmap(size * 3, size * 3); using (var g = Graphics.FromImage(shot)) { g.Clear(Color.Black); Orb.Sign(g, sign, new RectangleF(0, 0, shot.Width, shot.Height), Color.White, size); }
                var (x, y, _) = Off(shot, new(0, 0, shot.Width, shot.Height), 90);
                log.Add($"sign {(int)sign[0]:X} {size}: {x:0.0} {y:0.0}");
                check(Math.Abs(x) <= .5f && Math.Abs(y) <= .5f, $"the sign {(int)sign[0]:X} stands in the middle at {size}: {x:0.0} {y:0.0}");
            }
            foreach (string face in new[] { "", "sans" })
            {
                foreach (int px in new[] { 12, 13, 14, 15, 16, 18, 20 }) foreach (bool bold in new[] { false, true })
                {
                    using var font = Obsidian.CreateFont(px, bold);
                    string line = $"font {font.Name} {px} {(bold ? "bold" : "")}:";
                    foreach (string text in new[] { "H", "x", "Hxg" })
                    {
                        using var shot = new Bitmap(120, 40); using (var g = Graphics.FromImage(shot)) { g.Clear(Color.Black); Draw(g, text, font, new(0, 0, 120, 40), Color.White, false, true); }
                        line += $" {text} {Off(shot, new(0, 0, 120, 40), 90).Y:0.0}";
                    }
                    log.Add(line);
                    using var key = new Bitmap(40, 31); using (var g = Graphics.FromImage(key)) { g.Clear(Color.Black); DrawMiddle(g, "F8", font, new(0, 0, 40, 31), Color.White); }
                    var (x, y, _) = Off(key, new(0, 0, 40, 31), 90); check(Math.Abs(x) <= .5f && Math.Abs(y) <= .5f, $"the letters of a key stand in the middle {font.Name} {px}: {x:0.0} {y:0.0}");
                }
            }
            Card(folder, check, log);
            Pages(folder, check, log);
            Opening(folder, check);
            Menu(folder, check);
        }
        finally { ActionButton.MotionOverride = old; File.WriteAllLines(Path.Combine(folder, "middle.txt"), log); }
    }

    static void Card(string folder, Action<bool, string> check, List<string> log)
    {
        foreach (int dpi in new[] { 96, 120, 144 }) foreach (string face in new[] { "", "modern" })
        {
            string at = Path.Combine(folder, "middle-" + Guid.NewGuid().ToString("N"));
            try
            {
                using var app = Showcase.Make(at); app.S.ShowOverlay = false; app.S.ReplySound = false; Obsidian.Dress(app.S);
                using var pop = new Popup(app, null, "", Session.DemoCards()) { Demo = true };
                foreach (bool pinned in new[] { false, true })
                {
                    if (pinned) pop.TogglePin();
                    using var shot = pop.Whole(dpi, pointed: true);
                    using var tools = new OverlayClose(pop) { Pointed = true, ClientSize = new(shot.Width - (int)Math.Round(20 * dpi / 96d), (int)Math.Round(30 * dpi / 96d)) };
                    foreach (var (name, box, shrink, least) in new[] { ("pin", tools.TestPin, 2, 120), ("key", tools.TestKey, 4, 100), ("cross", tools.TestCross, 4, 90) })
                    {
                        var area = RectangleF.Inflate(box, -shrink * dpi / 96f, -shrink * 1.6f * dpi / 96f); area.Offset((int)Math.Round(10 * dpi / 96d), (int)Math.Round(4 * dpi / 96d));
                        var (x, y, any) = Off(shot, area, least); log.Add($"card {dpi} {name} {pinned}: {x:0.0} {y:0.0}");
                        check(any && Math.Abs(x) <= 1 && Math.Abs(y) <= 1, $"{name} stands in the middle of its place on the card {dpi} {pinned}: {x:0.0} {y:0.0}");
                    }
                    if (face == "") shot.Save(Path.Combine(folder, $"middle-card-{dpi}-{pinned}.png"));
                }
            }
            finally { Directory.Delete(at, true); }
            if (face != "") break;
        }
    }

    static void Pages(string folder, Action<bool, string> check, List<string> log)
    {
        foreach (var (dpi, compact) in new[] { (96, false), (96, true), (120, false) })
        {
            string at = Path.Combine(folder, "middle-" + Guid.NewGuid().ToString("N"));
            try
            {
                using var app = Showcase.Make(at); var state = app.S; state.ShowOverlay = false; state.QuickChecks = false; state.CompactView = compact; Obsidian.Dress(state); Words.Apply(state);
                using var home = new Home(app, 4) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Location = new(-6000, 100), TestDpi = dpi, TestCorner = true };
                app.Window = home; home.Show(); home.Location = new(-6000, 100); Until(() => home.TestRail != null, 2000);
                string where = dpi + (compact ? " compact" : "");
                foreach (int page in new[] { 0, 7, 12, 13, 5, 3, 8, 9, 4, 1 })
                {
                    home.Go(page, fromKeyboard: true); Until(() => false, 60);
                    foreach (Sheet? sheet in new[] { home.TestNav, home.TestRail, home.TestBody }) foreach (var b in sheet?.Controls.OfType<ActionButton>().Where(b => b.Text == "" && b.Kind is not ("toggle" or "toggleOn" or "entry" or "who" or "row") && b.Width < 80) ?? [])
                    {
                        using var shot = new Bitmap(b.Width, b.Height); b.DrawToBitmap(shot, b.ClientRectangle);
                        var box = RectangleF.Inflate(b.ClientRectangle, -b.Width * .14f, -b.Height * .14f); var (x, y, any) = Off(shot, box, 110);
                        log.Add($"page {where} {page} {b.Kind} {b.AccessibleName}: {x:0.0} {y:0.0} {any}");
                        check(!any || Math.Abs(x) <= 1 && Math.Abs(y) <= 1, $"the sign stands in the middle of its button {where} {page} {b.AccessibleName}: {x:0.0} {y:0.0}");
                    }
                }
                home.Go(4, fromKeyboard: true); var bar = home.TestRail!; var holder = home.TestBody.Parent!;
                // The page holder itself is the first stop on the way to what stands in it.
                var next = home.GetNextControl(bar.Controls[^1], true); int over = home.Controls.GetChildIndex(home.TestStage), own = home.Controls.GetChildIndex(bar);
                check(next != null && (next == holder || holder.Contains(next)), $"the Tab key goes from the choices into the page {where}: {next?.GetType().Name} {next?.AccessibleName} {bar.TabIndex} {holder.TabIndex}");
                check(over < own, $"a change of the page covers the choices too {where}: {over} {own}");
                // The wheel moves the page, never the choices above it. Every category has them at the same place.
                ActionButton.MotionOverride = true;
                // The pages fit into the window as it opens, so it is made shorter and they have a way to scroll.
                home.MinimumSize = Size.Empty; home.ClientSize = new(home.ClientSize.Width, home.ClientSize.Height * 3 / 4); Until(() => false, 350);
                home.Go(4, fromKeyboard: true); Until(() => !MotionClock.Active, 2000);
                Rectangle Bar() => home.RectangleToClient(home.TestRail!.RectangleToScreen(home.TestRail.Markers[0].Area));
                var place = Bar(); var host = (PageHost)home.TestBody.Parent!; int moved = 0; string wrong = "";
                for (int i = 0; i < 6; i++)
                {
                    home.TestTab(i).Exercise(); Until(() => !home.TestStage.IsAnimating && !MotionClock.Active, 3000);
                    if (Bar() != place) wrong += $" {i}: {Bar()}";
                    if (host.Top < place.Bottom) wrong += $" {i} the page begins above the end of the bar";
                    host.Glide!.To(60, PageScroll.Wheel); Until(() => !MotionClock.Active, 3000);
                    if (host.AutoScrollPosition.Y < 0) { moved++; if (i < 2) { using var real = Shot(home); real.Save(Path.Combine(folder, $"middle-rail-{where}-{i}.png")); } }
                    if (Bar() != place) wrong += $" {i} scrolled: {Bar()}";
                }
                check(wrong == "" && moved > 0, $"the choices stay at their place while the page scrolls {where}, {moved} pages scrolled{wrong}");
                home.Close();
            }
            finally { ActionButton.MotionOverride = false; Directory.Delete(at, true); }
        }
    }
    // The question at the lower edge of the opened card is not there before the card is.
    static void Opening(string folder, Action<bool, string> check)
    {
        ActionButton.MotionOverride = true; string at = Path.Combine(folder, "middle-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Showcase.Make(at); app.S.ShowOverlay = false; app.S.ReplySound = false; Obsidian.Dress(app.S);
            var card = Session.DemoCards()[0]; app.Replies.Clear(); app.Replies.Add(card);
            using var pop = new Popup(app, null, "", [card]) { TestOffscreen = true, TestAnimation = true, TestRow = true };
            pop.Display(); Until(() => !pop.IsMorphing && !pop.IsSwapping, 3000);
            var tools = pop.Dismiss!; string wrong = ""; int looks = 0; bool on = false;
            for (int turn = 0; turn < 4; turn++)
            {
                pop.ToggleDetails(); bool open = pop.Expanded; if (tools.HasExplain) wrong += $" at once {turn}";
                pop.TestHold();
                for (int ms = 0; ms <= 300; ms += 15)
                {
                    pop.TestBounds(ms); looks++;
                    bool there = pop.Stands && open;
                    if (tools.HasExplain != there) wrong += $" {turn} at {ms}: {tools.HasExplain}";
                    if (tools.HasExplain) { on = true; if (Math.Abs(tools.TestExplainRect.Bottom + tools.Top - (pop.Bottom - pop.PanelDpi * 15 / 96)) > 4) wrong += $" {turn} at {ms} away from the edge"; }
                }
                pop.TestRest(); if (tools.HasExplain != open) wrong += $" {turn} at rest";
            }
            check(wrong == "" && on, $"the question comes with the opened card and only at its lower edge, {looks} looks{wrong}");
            pop.Close();
        }
        finally { ActionButton.MotionOverride = false; Directory.Delete(at, true); }
    }
    // Who is playing goes to the other size as one piece.
    static void Menu(string folder, Action<bool, string> check)
    {
        ActionButton.MotionOverride = true; string at = Path.Combine(folder, "middle-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Showcase.Make(at); var state = app.S; state.ShowOverlay = false; state.QuickChecks = false; Obsidian.Dress(state); Words.Apply(state);
            using var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Location = new(-6000, 100), TestDpi = 96, TestCorner = true };
            app.Window = home; home.Show(); home.Location = new(-6000, 100); Until(() => home.TestDock.Visible, 2000); Until(() => !MotionClock.Active, 3000);
            foreach (bool small in new[] { true, false })
            {
                home.SetCompact(small); var pane = home.TestFlight!; pane.TestPause();
                using var sheet = new Bitmap(4 * 304, 4 * 74);
                using (var g = Graphics.FromImage(sheet)) for (int i = 0; i < 16; i++) { var (_, shot) = pane.TestAt(i * 34); using (shot) g.DrawImage(shot, new Rectangle(i % 4 * 304, i / 4 * 74, 300, 70), new Rectangle(0, 0, 300, 70), GraphicsUnit.Pixel); }
                sheet.Save(Path.Combine(folder, $"middle-menu-{small}.png"));
                pane.TestResume(); check(Until(() => home.TestArrived, 3000), "the window arrives"); Until(() => !MotionClock.Active, 3000);
            }
            home.Close();
        }
        finally { ActionButton.MotionOverride = false; Directory.Delete(at, true); }
    }
    static Bitmap Shot(Home home)
    {
        Application.DoEvents(); using var whole = VerifySeams.Shot(home); return new(whole);
    }
}
#endif
