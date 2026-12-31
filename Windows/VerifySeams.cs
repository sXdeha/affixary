#if VERIFY_UI
using System.Runtime.InteropServices;
using static Lens.Theme;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>Nothing on a page or on the menu may stand in a box of its own: what lies behind a control is seen right up to the control's own shape.</summary>
internal static class VerifySeams
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr to, uint flags);
    static readonly (string Name, int Page, int Tab)[] all =
    [
        ("home", 0, 0), ("gear", 1, 0), ("profile", 3, 0), ("set0", 4, 0), ("set1", 4, 1), ("set2", 4, 2), ("set3", 4, 3), ("set4", 4, 4), ("set5", 4, 5),
        ("gaps", 5, 0), ("skills", 12, 0), ("guide", 13, 0), ("build", 7, 0), ("history", 8, 0), ("changes", 8, 1), ("session", 9, 0), ("health", 10, 0)
    ];
    internal static Bitmap Shot(Home home)
    {
        Application.DoEvents();
        using var whole = new Bitmap(home.Width, home.Height);
        using (var g = Graphics.FromImage(whole)) { var hdc = g.GetHdc(); PrintWindow(home.Handle, hdc, 2); g.ReleaseHdc(hdc); }
        var at = home.PointToScreen(Point.Empty); var shot = new Bitmap(home.ClientSize.Width, home.ClientSize.Height);
        using (var g = Graphics.FromImage(shot)) g.DrawImage(whole, home.Left - at.X, home.Top - at.Y);
        return shot;
    }
    // How many points on the rim of a control differ from the same sheet without its controls.
    static string Boxes(Home home, Sheet sheet, IEnumerable<Control> over)
    {
        var at = home.PointToClient(sheet.PointToScreen(Point.Empty));
        using var bare = new Canvas(sheet.Width, sheet.Height); home.Light.Fill(bare, at);
        using (var g = Graphics.FromImage(bare.Image)) { sheet.PaintPart(g, Point.Empty, new(Point.Empty, sheet.Size), true); PageEdge.Soften(g, sheet); }
        using var full = bare.Clone(); full.Print(sheet, Point.Empty);
        var bad = new List<string>();
        foreach (Control c in over)
        {
            if (!c.Visible || c.Width < 8 || c.Height < 8 || c is TextBoxBase or ListControl or OrbView || c.Focused) continue;
            var box = new Rectangle(home.PointToClient(c.PointToScreen(Point.Empty)), c.Size); box.Offset(-at.X, -at.Y);
            if (c is FrameButton) full.Print(c, box.Location);
            // Plates are cut at their corners. What has no plate shows the ground on its whole rim.
            bool open = c is FrameButton || c is ActionButton { Kind: "nav" or "navOn" or "brand" or "who" or "tool" or "quiet" or "toggle" or "toggleOn" } or ActionButton { Kind: "toolOn" };
            int wrong = 0;
            void Look(int x, int y)
            {
                if (x < 0 || y < 0 || x >= full.W || y >= full.H) return;
                uint a = full.Row(y)[x], b = bare.Row(y)[x]; int off = 0;
                for (int s = 0; s < 24; s += 8) off = Math.Max(off, Math.Abs((int)(a >> s & 255) - (int)(b >> s & 255)));
                if (off > 3) wrong++;
            }
            if (open)
            {
                for (int x = box.Left; x < box.Right; x++) { Look(x, box.Top); Look(x, box.Bottom - 1); }
                for (int y = box.Top + 1; y < box.Bottom - 1; y++) { Look(box.Left, y); Look(box.Right - 1, y); }
            }
            else foreach (var (x, y) in new[] { (box.Left, box.Top), (box.Right - 1, box.Top), (box.Left, box.Bottom - 1), (box.Right - 1, box.Bottom - 1) }) Look(x, y);
            if (wrong > (open ? 2 : 0)) bad.Add($"{(c is ActionButton b2 ? b2.Kind : c.GetType().Name)} \"{c.AccessibleName ?? c.Text}\" {wrong}");
        }
        return string.Join(", ", bad);
    }

    // The light on the bar: it stands in the middle under the name or the sign, ends before the bar does, and the names keep the same distance.
    static string Bar(Home home, int dpi)
    {
        var nav = home.TestNav; float u = dpi / 96f;
        using var bare = new Canvas(nav.Width, nav.Height); home.Light.Fill(bare, Point.Empty);
        using var full = bare.Clone(); full.Print(nav, Point.Empty);
        int Lit(int x, int y) { uint p = full.Row(y)[x]; return (int)Math.Max(p & 255, Math.Max(p >> 8 & 255, p >> 16 & 255)); }
        (int Left, int Right) Ink(Rectangle r, int floor)
        {
            int a = -1, b = -1;
            for (int x = Math.Max(0, r.Left); x < Math.Min(full.W, r.Right); x++) for (int y = Math.Max(0, r.Top); y < Math.Min(full.H, r.Bottom); y++) if (Lit(x, y) > floor) { if (a < 0) a = x; b = x; break; }
            return (a, b);
        }
        var bad = new List<string>();
        var names = nav.Controls.OfType<ActionButton>().Where(b => b.Kind is "nav" or "navOn").OrderBy(b => b.Left).ToArray();
        var open = nav.Controls.OfType<ActionButton>().First(b => b.Kind is "navOn" or "toolOn");
        int line = (int)Math.Round(nav.Height - 5 * u);
        var stone = Ink(new(open.Left - 20, line - 1, open.Width + 40, 3), 200); var name = Ink(open.Bounds, 120);
        float off = (stone.Left + stone.Right - name.Left - name.Right) / 2f;
        if (stone.Left < 0 || Math.Abs(off) > 1.01f) bad.Add($"stone {off} beside the middle");
        int last = 0, where = 0; for (int x = 0; x < full.W; x++) for (int s = 0; s < 24; s += 8) if (last < (last = Math.Max(last, Math.Abs((int)(full.Row(full.H - 1)[x] >> s & 255) - (int)(bare.Row(full.H - 1)[x] >> s & 255))))) where = x;
        if (last > 3) bad.Add($"light cut at the edge {last} at {where} of {stone} {full.Row(full.H - 1)[where]:x} {bare.Row(full.H - 1)[where]:x}");
        var inks = names.Select(b => Ink(b.Bounds, 90)).ToArray();
        int left = inks[1].Left - inks[0].Right, right = inks[2].Left - inks[1].Right;
        if (Math.Abs(left - right) > 4 * u) bad.Add($"names {left} and {right} apart");
        var logo = nav.Controls.OfType<ActionButton>().First(b => b.Kind == "brand"); long red = 0, blue = 0;
        for (int y = logo.Top; y < logo.Bottom; y++) for (int x = Math.Max(0, logo.Left); x < logo.Right; x++) if (Lit(x, y) > 90) { red += full.Row(y)[x] >> 16 & 255; blue += full.Row(y)[x] & 255; }
        if (Gold.R > Gold.B + 60 && red < blue * 1.25) bad.Add($"the logo is not gold {red}/{blue}");
        return string.Join(", ", bad);
    }

    internal static void Run(string folder, Action<bool, string> check)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        string at = Path.Combine(folder, "seams-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (language, small, dpi, accent) in new[] { ("tr", false, 96, "gold"), ("en", true, 120, "cyan"), ("tr", false, 144, "violet") })
            {
                string where = language + (small ? " compact " : " ") + dpi;
                using var app = Showcase.Make(at + where.Replace(' ', '-'));
                var state = app.S; state.UiLanguage = state.ReplyLanguage = language; state.CompactView = small; state.ShowOverlay = false; state.QuickChecks = false;
                state.OrbAccent = accent; Obsidian.Dress(state); Words.Apply(state);
                Fill(app);
                using var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Location = new(-6000, 100), TestDpi = dpi, TestCorner = true };
                app.Window = home; home.Show(); home.Location = new(-6000, 100); Until(() => home.TestDock.Visible, 2000); Until(() => false, 400);
                void Rest() { Until(() => !home.TestStage.IsAnimating && !MotionClock.Active, 4000); }
                foreach (var (name, page, tab) in all)
                {
                    if (home.Page != page) home.Go(page, fromKeyboard: false);
                    if (page == 4) home.OpenSettings(tab);
                    if (page == 8) home.TestHistory(tab == 1);
                    Rest();
                    using (var shot = Shot(home)) shot.Save(Path.Combine(folder, $"seam-{name}-{(small ? "small" : dpi)}.png"));
                    string menu = Boxes(home, home.TestNav, home.TestNav.Controls.Cast<Control>().Concat(home.Corner)), sheet = Boxes(home, home.TestBody, home.TestBody.Controls.Cast<Control>()) + (home.TestRail is { } rail ? Boxes(home, rail, rail.Controls.Cast<Control>()) : "");
                    { string bar = Bar(home, dpi); check(bar == "", $"the light of the bar stands right on {name} {where} {bar}"); }
                    check(menu == "", $"nothing on the menu stands in a box of its own on {name} {where} {menu}");
                    check(sheet == "", $"nothing on the page stands in a box of its own on {name} {where} {sheet}");
                }
                home.Close();
            }
        }
        finally { ActionButton.MotionOverride = old; foreach (string made in Directory.GetDirectories(folder, "seams-*")) Directory.Delete(made, true); }
    }
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint how);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, IntPtr l);
    // What the window really holds. Nothing is painted again for it.
    static Bitmap Held(Home home, Rectangle part)
    {
        var shot = new Bitmap(part.Width, part.Height);
        using var from = Graphics.FromHwnd(home.Handle); using var g = Graphics.FromImage(shot); var a = from.GetHdc(); var b = g.GetHdc();
        BitBlt(b, 0, 0, part.Width, part.Height, a, part.X, part.Y, 0x00CC0020); g.ReleaseHdc(b); from.ReleaseHdc(a); return shot;
    }
    // The pointer runs over the dock while a page is cut off right above it. Beside the tiles and their names nothing may change, not even for one frame.
    internal static void Dock(string folder, Action<bool, string> check)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        string at = Path.Combine(folder, "dock-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (w, h, dpi) in new[] { (1040, 700, 96), (1300, 900, 120) })
            {
                using var app = Showcase.Make(at + dpi); var state = app.S;
                state.UiLanguage = state.ReplyLanguage = "tr"; state.ShowOverlay = false; state.QuickChecks = false; Obsidian.Dress(state); Words.Apply(state);
                for (int i = 0; i < 18; i++) app.P.Skills.Add(new Gem("Skill " + (char)(65 + i), 9 + i));
                using var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Location = new(100, 100), Opacity = .01, TestDpi = dpi, TestCorner = true };
                app.Window = home; home.Show(); home.ClientSize = new(w, h); Until(() => home.TestDock.Visible, 2000);
                var dock = home.TestDock; void Rest() => Until(() => !home.TestStage.IsAnimating && !dock.Moving && !MotionClock.Active, 4000);
                Rest(); home.Go(12, fromKeyboard: false); Rest();
                foreach (int down in new[] { 0, 90, 137, 211, 100000 })
                {
                    home.TestGlide(down); Rest(); Until(() => false, 60);
                    float u = dock.TestUnit; var part = new Rectangle(0, dock.Top - 60, home.ClientSize.Width, dock.Height + 60);
                    using var before = Held(home, part); string wrong = ""; int most = 0; Bitmap? worst = null; int looks = 0;
                    void Look(string when)
                    {
                        using var now = Held(home, part); looks++; int off = 0; string first = "";
                        var tiles = dock.Tiles; var plate = dock.TestPlate; float left = Math.Min(tiles[0].Left - 24, plate.Left - 4) * u, right = Math.Max(tiles[^1].Left + tiles[^1].Size + 24, plate.Right + 4) * u, top = 60 + (dock.TestTop - 52) * u;
                        for (int y = 0; y < part.Height; y++) for (int x = 0; x < part.Width; x += 2)
                        {
                            if (x > left && x < right && y > top) continue;
                            var p = before.GetPixel(x, y); var q = now.GetPixel(x, y);
                            if (Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))) > 4 && off++ == 0) first = $"{x},{y} {p.Name} {q.Name}";
                        }
                        if (off > most) { most = off; worst?.Dispose(); worst = (Bitmap)now.Clone(); wrong = $"{when}: {off} at {first}"; }
                    }
                    for (int i = 0; i < 10; i += 3) { dock.TestPointer(dock.TestMiddle(i), GearDock.FullHeight - 40); double end = MotionClock.NowMs + 130; while (MotionClock.NowMs < end) { Application.DoEvents(); Look("over " + i); } }
                    dock.TestLeave(); double done = MotionClock.NowMs + 700; while (MotionClock.NowMs < done) { Application.DoEvents(); Look("leaving"); }
                    check(most < 6, $"the page above the dock stays as it is {w}x{h} at {down}, {looks} looks {wrong}");
                    if (worst != null && most >= 6) { before.Save(Path.Combine(folder, $"dock-{dpi}-{down}-before.png")); worst.Save(Path.Combine(folder, $"dock-{dpi}-{down}-worst.png")); }
                    worst?.Dispose();
                }
                // The wheel turns the page although the pointer rests on the dock, and the page behind the grown tiles goes along.
                home.TestGlide(40); Rest(); dock.TestPointer(dock.TestMiddle(8), GearDock.FullHeight - 40); Rest();
                int from = home.TestBody.Top; SendMessageW(dock.Handle, 0x020A, -120 << 16, 0); Rest();
                var lower = new Rectangle(0, dock.Top - 60, home.ClientSize.Width, 100);
                using (var over = Held(home, lower))
                {
                    var tiles = dock.Tiles; float edge = (tiles[0].Left - 24) * dock.TestUnit; dock.TestLeave(); Rest(); Until(() => false, 60);
                    using var free = Held(home, lower); int off = 0;
                    for (int y = 0; y < 100; y++) for (int x = 0; x < lower.Width; x++) if (x < edge || x > lower.Width - edge) { var p = over.GetPixel(x, y); var q = free.GetPixel(x, y); if (Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))) > 4) off++; }
                    check(home.TestBody.Top < from && off < 6, $"the wheel turns the page below the dock {w}x{h} {from} to {home.TestBody.Top}, {off} left behind");
                }
                home.Close();
            }
        }
        finally { ActionButton.MotionOverride = old; foreach (string made in Directory.GetDirectories(folder, "dock-*")) Directory.Delete(made, true); }
    }
    // Every change inside a page is a movement: it starts from the picture on screen, ends in the finished page and leaves alone what is the same.
    // The second half looks at what moves between two pages and at a window that fills a large screen.
    internal static void Flow(string folder, Action<bool, string> check, bool between = false)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        string kind = between ? "between-" : "flow-", at = Path.Combine(folder, kind + Guid.NewGuid().ToString("N"));
        try
        {
            using var app = Showcase.Make(at); var state = app.S;
            state.UiLanguage = state.ReplyLanguage = "tr"; state.ShowOverlay = false; state.QuickChecks = false; Obsidian.Dress(state); Words.Apply(state);
            Fill(app);
            using var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Location = new(-6000, 100), TestDpi = 96, TestCorner = true };
            app.Window = home; home.Show(); home.Location = new(-6000, 100); Until(() => home.TestDock.Visible, 2000);
            var stage = home.TestStage;
            void Rest() => Until(() => !stage.IsAnimating && !home.TestDock.Moving && !MotionClock.Active, 4000);
            ActionButton Named(string text) => home.TestBody.Controls.OfType<ActionButton>().First(b => b.Text.StartsWith(text, StringComparison.Ordinal));
            void Change(string name, Action press, bool bar = false)
            {
                Rest(); using var was = Shot(home); press();
                bool made = Until(() => { using var goal = stage.TestGoal(); return goal != null; }, 1500); stage.TestHold();
                check(made, "a change on the page is a movement: " + name); if (!made) return;
                using var first = stage.SampleAt(0)!; using var last = stage.SampleAt((float)stage.Length)!; using var end = stage.TestGoal()!;
                // Several processors and a single one make the same frame.
                foreach (float ms in new[] { 40f, 130, 260 })
                {
                    using var shared = stage.SampleAt(ms)!; Rows.Alone = true;
                    try { using var alone = stage.SampleAt(ms)!; check(Alike(shared, alone), $"every processor makes the same picture: {name} at {ms:0}"); } finally { Rows.Alone = false; }
                }
                using (var sheet = new Bitmap(3 * 620, 2 * 440))
                {
                    using (var g = Graphics.FromImage(sheet)) { g.Clear(Color.DarkRed); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; int i = 0; foreach (float ms in new[] { 0f, 70, 130, 190, 270, (float)stage.Length }) { using var shot = stage.SampleAt(ms)!; g.DrawImage(shot, new Rectangle(i % 3 * 620, i / 3 * 440, 616, shot.Height * 616 / shot.Width)); i++; } }
                    sheet.Save(Path.Combine(folder, "flow-" + name + ".png"));
                }
                string off = "";
                int Apart(Bitmap a, Point at, Bitmap b, Rectangle part, int limit)
                {
                    int wrong = 0; off = "";
                    for (int y = part.Top; y < part.Bottom; y += 2) for (int x = part.Left; x < part.Right; x += 2)
                    {
                        if (stage.Holes.Any(h => h.Contains(x, y)) || x + at.X >= a.Width || y + at.Y >= a.Height) continue;
                        var p = a.GetPixel(x + at.X, y + at.Y); var q = b.GetPixel(x, y);
                        if (Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))) > limit && wrong++ == 0) off = $"at {x},{y} {p.Name} {q.Name}";
                    }
                    return wrong;
                }
                // The dock and the orb lie over the pictures.
                var seen = new Rectangle(0, 0, first.Width, Math.Min(first.Height, (home.TestDock.Visible ? home.TestDock.Top : home.ClientSize.Height) - stage.Top - 40));
                if (bar) check(stage.Top >= home.TestRail.RectangleToScreen(home.TestRail!.Markers[0].Area).Bottom - home.PointToScreen(Point.Empty).Y, "the bar with the choices is not covered " + name);
                if (home.TestBody.Globe == null) { int other = Apart(was, stage.Location, first, seen, 8); check(other < 40, $"it starts from what was on screen: {name} {other} {off}"); }
                int miss = Apart(end, Point.Empty, last, new(Point.Empty, last.Size), 6); check(miss < 12, $"it ends in the finished page: {name} {miss}");
                stage.TestResume(); Rest();
            }
            string spot = "";
            int Apart2(Bitmap a, Point at, Bitmap b, Rectangle part)
            {
                int wrong = 0;
                for (int y = part.Top; y < part.Bottom; y++) for (int x = part.Left; x < part.Right; x++) { var p = a.GetPixel(x + at.X, y + at.Y); var q = b.GetPixel(x, y); if (Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))) > (8) && wrong++ == 0) spot = $"{x},{y} {p.Name} {q.Name}"; }
                return wrong;
            }
            void Changes()
            {
                home.Go(8, fromKeyboard: false);
                Change("changes", () => home.TestTab(1).Exercise(), true); Change("all", () => home.TestTab(0).Exercise(), true);
                Change("next", () => Named(Words.Next).Exercise(), true); Change("back", () => Named(Words.Previous).Exercise(), true);
                home.Go(9, fromKeyboard: false); Rest();
                Change("count", () => { var item = Reader.Parse("Item Class: Boots\nRarity: Rare\nMisty Step\nLeather Boots\n--------\nItem Level: 31\n--------\n+10 to maximum Life"); app.Run!.See(item); app.Run.Decide(item, "TAK"); home.RefreshPage(); });
                Change("again", () => Named(Words.NewSession).Exercise());
                home.Go(7, fromKeyboard: false); Rest();
                // The pages of the build lie beside each other: the bar stays, what is below it goes.
                Change("skills", () => home.TestTab(1).Exercise(), true); Change("guide", () => home.TestTab(2).Exercise(), true); Change("gaps", () => home.TestTab(3).Exercise(), true); Change("next", () => home.TestTab(0).Exercise(), true);
                // The Resistances fill in front of the eye: while the page arrives, without a jump, and on to the finished page.
                void Filled(string name, Action open)
                {
                    Rest(); open();
                    var shots = new List<Bitmap>(); var way = new List<(float Bar, bool Stage)>(); double last = -1000; bool begun = false;
                    Until(() =>
                    {
                        bool on = stage.IsAnimating && stage.TestGoalReady || home.TestBody.TestFilling; begun |= on;
                        if (on) { way.Add((home.TestBody.TestBar, stage.IsAnimating)); if (MotionClock.NowMs - last > 70 && shots.Count < 12) { last = MotionClock.NowMs; shots.Add(Shot(home)); } }
                        return begun && !stage.IsAnimating && !home.TestBody.TestFilling;
                    }, 5000);
                    using (var sheet = new Bitmap(3 * 620, 4 * 300)) { using (var g = Graphics.FromImage(sheet)) { g.Clear(Color.DarkRed); for (int i = 0; i < shots.Count; i++) g.DrawImage(shots[i], new Rectangle(i % 3 * 620, i / 3 * 300, 616, 296), new(0, 60, shots[i].Width, shots[i].Width * 296 / 616), GraphicsUnit.Pixel); } sheet.Save(Path.Combine(folder, "flow-" + name + ".png")); }
                    foreach (var shot in shots) shot.Dispose();
                    float jump = 0, back = 0; for (int i = 1; i < way.Count; i++) { jump = Math.Max(jump, way[i].Bar - way[i - 1].Bar); back = Math.Max(back, way[i - 1].Bar - way[i].Bar); }
                    float goal = way.Count == 0 ? 0 : way[^1].Bar, during = way.Where(w => w.Stage).Select(w => w.Bar).DefaultIfEmpty(0).Max();
                    check(goal > .3f && way[0].Bar < .05f && jump < .2f && back < .001f, $"the bars fill in front of the eye: {name} to {goal:0.00}, widest step {jump:0.00}, {way.Count} looks");
                    if (name == "gaps") check(during > goal * .3f && during < goal * .999f, $"they start while the page arrives and end after it: {name} {during:0.00} of {goal:0.00}");
                }
                {
                    const int page = 5;
                    Filled("gaps", () => home.Go(page, fromKeyboard: false));
                    Rest(); int stood = home.TestBody.Top; home.RefreshPage(); check(home.TestBody.Top == stood, $"the page stays where it was scrolled to {stood} {home.TestBody.Top}"); check(!stage.IsAnimating && !home.TestBody.TestFilling, "the same bars again stay as they are");
                    // The last picture of the change and the page below it say the same.
                    home.Go(0, fromKeyboard: false); Rest(); home.Go(page, fromKeyboard: false);
                    Until(() => stage.TestGoalReady, 1500); stage.TestHold(); Until(() => home.TestBody.TestFilling, 300); Until(() => !home.TestBody.TestFilling, 3000);
                    using (var end = stage.SampleAt((float)stage.Length)!) { stage.Cancel(); using var real = Shot(home); int wrong = Apart2(real, stage.Location, end, new(0, 0, end.Width, 200)); check(wrong < 12, $"the change hands the bars over without a trace {page}: {wrong} {spot}"); }
                    Rest();
                }
                home.Go(3, fromKeyboard: false); Rest();
                Change("more", () => Named(Words.ProfileMore(false)).Exercise()); Change("less", () => Named(Words.ProfileMore(true)).Exercise());
                home.Go(4, fromKeyboard: false); Rest(); home.TestSettings(3); Rest();
                Change("options", () => Named(Words.MoreOptions(false)).Exercise()); Change("fewer", () => Named(Words.MoreOptions(true)).Exercise());
                home.RefreshPage(); check(!stage.IsAnimating, "the same page again moves nothing");
                // From somewhere else straight into a category: one movement, not two.
                home.Go(0, fromKeyboard: false); Rest(); home.OpenSettings(2);
                check(home.TestRail!.Markers.Count > 0 && Until(() => stage.IsAnimating, 1500), "a category opens with the settings"); Rest();
                // A box that is ticked fills up instead of jumping.
                home.Go(3, fromKeyboard: false); Rest();
                var box = home.TestBody.Controls.OfType<ObsidianCheck>().First(); float middle = -1; box.Checked = !box.Checked;
                Until(() => { if (box.TestMark is > .05f and < .95f) middle = box.TestMark; return !MotionClock.Active; }, 1500);
                check(middle > 0 && box.TestMark == 1, $"a tick is written, it does not jump {middle:0.00}");
                home.Go(8, fromKeyboard: false); Rest(); home.TestTab(1).Exercise();
                // A second choice in the middle of the first one goes on from the picture on screen.
                Until(() => { using var goal = stage.TestGoal(); return goal != null; }, 1500); Until(() => false, 60); home.TestTab(0).Exercise();
                check(stage.IsAnimating, "a choice in the middle of a change takes over");
                // In the window itself the real bar is seen between the pictures, with its pill on the way.
                Rest(); home.TestTab(1).Exercise(); float way = -1;
                Until(() => { var pill = home.TestRail!.Markers[0]; way = pill.X; return way > home.TestTab(0).Left + 12 && way < home.TestTab(1).Left - 6; }, 1500);
                using (var real = Shot(home)) real.Save(Path.Combine(folder, "flow-real.png"));
                check(way > home.TestTab(0).Left + 12 && way < home.TestTab(1).Left - 6 && stage.Holes.Count == 0, $"the pill glides between the choices {way:0}");
                Rest(); home.TestTab(0).Exercise(); Rest(); check(Math.Abs(home.TestRail!.Markers[0].X - home.TestTab(0).Left) <= 4 && !MotionClock.Active, "and comes to rest at its place");
            }
            void Between()
            {
                // The page on screen begins to go with the press, while the next one is still being made, and the change goes on from there.
                home.Go(7, fromKeyboard: false); Rest();
                using (var was = Shot(home))
                {
                    home.Go(8, fromKeyboard: false);
                    bool goes = Until(() => stage.Waiting && stage.Lead > 0, 1000); stage.TestHold(); using var now = Shot(home); stage.TestGoOn();
                    var part = new Rectangle(0, 0, was.Width, Math.Min(was.Height, home.TestDock.Top) - stage.Top - 40); int gone = Apart2(was, stage.Location, now.Clone(stage.Bounds, now.PixelFormat), part);
                    check(goes && gone > 400, $"the old page begins to go before the next one is ready {gone}");
                    Until(() => stage.TestGoalReady, 1500); check(stage.TestLead > 0, $"and the change takes it over from there {stage.TestLead:0}"); Rest();
                }
                home.Go(0, fromKeyboard: false); Rest();
                check(home.TestDock.TestLaid() <= 3, $"the tiles of the dock look the same laid as drawn {home.TestDock.TestLaid()}");
                // The dock leaves and returns with the page. It never vanishes or appears within a few frames.
                foreach (var (from, to) in new[] { (7, 8), (8, 0) })
                {
                    home.Go(from, fromKeyboard: false); Rest(); var dock = home.TestDock; int drawn = dock.TestDrawn; home.Go(to, fromKeyboard: false);
                    var shots = new List<Bitmap>(); var path = new List<double>(); double begun = -1, over = -1, shot = -1000; bool early = false;
                    Until(() =>
                    {
                        double now = MotionClock.NowMs, at = dock.TestRisen; bool moves = at > 0 && at < 1;
                        if (stage.Waiting && moves) early = true;
                        if (moves) { if (begun < 0) begun = now; over = now; path.Add(at); if (now - shot > 45 && shots.Count < 12) { shot = now; shots.Add(Shot(home)); } }
                        return begun >= 0 && !moves;
                    }, 3000);
                    using (var sheet = new Bitmap(3 * 620, 4 * 130)) { using (var g = Graphics.FromImage(sheet)) { g.Clear(Color.DarkRed); for (int i = 0; i < shots.Count; i++) g.DrawImage(shots[i], new Rectangle(i % 3 * 620, i / 3 * 130, 616, 126), new(156, shots[i].Height - 126, 616, 126), GraphicsUnit.Pixel); } sheet.Save(Path.Combine(folder, $"flow-dock{to}.png")); }
                    foreach (var s in shots) s.Dispose();
                    double wide = path.Zip(path.Skip(1), (a, b) => Math.Abs(a - b)).DefaultIfEmpty(1).Max(); bool back = path.Zip(path.Skip(1), (a, b) => to == 8 ? b > a : b < a).Any(x => x);
                    check(!early && !back && wide < .13 && over - begun > (to == 8 ? GearDock.GoMs : GearDock.ComeMs) * .85, $"the dock {(to == 8 ? "leaves" : "returns")} with the page {over - begun:0} ms, widest step {wide:0.00}, {path.Count} looks"); Rest();
                    check(dock.Visible == (to != 8), "and is where it belongs " + to);
                    check(dock.TestDrawn - drawn <= path.Count * 2 + dock.Tiles.Length * 2, $"a tile on its way is not drawn anew for every frame {dock.TestDrawn - drawn} for {path.Count}");
                }
                // In a window that fills a large screen the lines are still sorted within a moment, and every step is ready in time.
                home.ClientSize = new(2200, 1240); Until(() => false, 400); Rest();
                foreach (double near in new[] { .5, 1 }) { var (stray, missing) = home.TestDock.TestAmid(near); check(stray == 0 && missing == 0, $"the dock painted during a frame of the page stays out of it at {near}: {stray} strayed, {missing} missing"); }
                double glide = home.TestDock.TestGlide(); check(glide < 9, $"the dock glides evenly in a large window: {glide:0.0} ms for a step");
                foreach (var (name, page, press) in new (string, int, Action)[] { ("changes", 8, () => home.TestTab(1).Exercise()), ("all", 8, () => home.TestTab(0).Exercise()), ("more", 3, () => home.TestBody.Controls.OfType<ActionButton>().First(b => b.Text == Words.ProfileMore(false) || b.Text == Words.ProfileMore(true)).Exercise()),
                    ("build", 7, () => home.TestTab(1).Exercise()) })
                {
                    if (home.Page != page) home.Go(page, fromKeyboard: false); Rest(); press();
                    if (!Until(() => { using var goal = stage.TestGoal(); return goal != null; }, 1500)) { check(false, "a change starts in a large window " + name); continue; }
                    stage.TestHold(); var took = new List<double>();
                    // The middle one counts, another program may hold up a single step.
                    for (float ms = 0; ms < stage.Length; ms += 12) { long from = System.Diagnostics.Stopwatch.GetTimestamp(); stage.TestStep(ms); took.Add(System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds); }
                    took.Sort(); double each = took[took.Count / 2];
                    check(home.TestSettle < 60 && each < 8, $"a change in a large window is ready in time: {name} sorted in {home.TestSettle:0.0} ms, {each:0.0} ms for a step"); stage.TestResume(); Rest();
                }
            }
            if (between) Between(); else Changes();
            home.Close();
        }
        finally { ActionButton.MotionOverride = old; foreach (string made in Directory.GetDirectories(folder, (between ? "between-" : "flow-") + "*")) Directory.Delete(made, true); }
    }
    static unsafe bool Alike(Bitmap a, Bitmap b)
    {
        if (a.Size != b.Size) return false;
        var all = new Rectangle(Point.Empty, a.Size); const System.Drawing.Imaging.PixelFormat f = System.Drawing.Imaging.PixelFormat.Format32bppRgb;
        var p = a.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, f); var q = b.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, f);
        try
        {
            for (int y = 0; y < a.Height; y++)
            {
                uint* s = (uint*)((byte*)p.Scan0 + (long)y * p.Stride), t = (uint*)((byte*)q.Scan0 + (long)y * q.Stride);
                for (int x = 0; x < a.Width; x++) if (((s[x] ^ t[x]) & 0xFFFFFF) != 0) return false;
            }
            return true;
        }
        finally { a.UnlockBits(p); b.UnlockBits(q); }
    }
    // An invented evening: a few answers, a few inspected items and one change.
    internal static void Fill(Session app)
    {
        app.Replies.AddRange(Showcase.Replies()); app.AnswerText = "GPT  /  Storm Trail  /  Demo";
        string Raw(string kind, string name) => $"Item Class: {kind}\nRarity: Rare\n{name}\nLeather Boots\n--------\nItem Level: 31\n--------\n+10 to maximum Life";
        app.P.Changes.Clear();
        foreach (var (slot, was, now) in new[] { ("Boots", "Old Trail", "Storm Trail"), ("Ring R", "Iron Loop", "Frost Coil"), ("Belt", null, "Ash Cord") }) app.P.Changes.Add(new(slot, was, now, DateTime.Now));
        for (int i = 0; i < 9; i++)
        {
            var item = Reader.Parse(Raw(i % 3 == 1 ? "Rings" : "Boots", new[] { "Storm Trail", "Iron Loop", "Doom Grip", "Gale Cord" }[i % 4] + (i > 3 ? " " + i : "")));
            app.Reviews.Record(app.P, [item], [new(item.Name, i % 2 == 0 ? "TAK" : "KORU", i % 2 == 0 ? "More speed and life, and it closes most of the Fire gap." : "Weaker than what you wear in every stat you use.", "+15% Movement Speed", "24 Evasion Rating") { Slot = i % 3 == 1 ? "Ring R" : "Boots", Candidate = 1 }]);
        }
        if (app.Run is not { } run) return;
        foreach (var (kind, name, code) in new[] { ("Boots", "Storm Trail", "TAK"), ("Rings", "Iron Loop", "KORU"), ("Body Armours", "Wrath Coat", "KORU"), ("Gloves", "Doom Grip", "KONTROL"), ("Belts", "Gale Cord", "") })
        {
            var item = Reader.Parse(Raw(kind, name)); run.See(item); if (code != "") run.Decide(item, code);
        }
    }
}
#endif
