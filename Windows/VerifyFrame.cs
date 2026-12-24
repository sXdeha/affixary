#if VERIFY_UI
using System.Reflection;
using System.Runtime.InteropServices;
namespace Lens;

/// <summary>What stands around a page: its scroll bar, the strip under the dock and the name above a tile.</summary>
internal static class VerifyFrame
{
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
    static bool Has(Control c, int bar) => (GetWindowLongW(c.Handle, -16) & bar) != 0;

    internal static void Run(string root, string look, Action<bool, string> check)
    {
        bool? motion = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        foreach (var (language, dpi) in new[] { ("tr", 96), ("en", 120) }) foreach (bool small in new[] { false, true })
        {
            string where = $"{look} {language} {dpi}{(small ? " compact" : "")}";
            var state = new State { UiLanguage = language, ReplyLanguage = language, ChatMode = true, UseApi = false, AutoTrack = true, ShowOverlay = false, ReplySound = false, Theme = look, CompactView = small };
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

            var dock = home.TestDock; string cut = "";
            for (int i = 0; i < 10; i++)
            {
                dock.TestPointer(dock.TestMiddle(i), GearDock.FullHeight - 40);
                var (room, need) = dock.TestName; if (need > room) cut += $" {i}:{need:0.0}>{room:0.0}";
            }
            check(cut == "", "the name above a tile is never cut " + where + cut);
        }
        // Low letters keep their tails in a line that is a little too short for them.
        using (var tight = new Bitmap(200, 60)) using (var roomy = new Bitmap(200, 60)) using (var face = Obsidian.CreateFont(13))
        {
            using (var g = Graphics.FromImage(tight)) { g.Clear(Color.Black); Theme.Draw(g, "\u015Fgyp", face, new(10, 22, 180, 16), Color.White); }
            using (var g = Graphics.FromImage(roomy)) { g.Clear(Color.Black); Theme.Draw(g, "\u015Fgyp", face, new(10, 10, 180, 40), Color.White); }
            int Ink(Bitmap b) { int n = 0; for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (b.GetPixel(x, y).G > 60) n++; return n; }
            if (look == Orb.Id) check(Ink(tight) == Ink(roomy) && Ink(roomy) > 40, $"low letters are not cut {look} {Ink(tight)} of {Ink(roomy)}");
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
            check(below == 0 && Lit() > 100, $"the title of a page does not appear behind the dock {look} {below}");
        }
        ActionButton.MotionOverride = motion;
    }
}
#endif
