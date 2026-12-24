#if VERIFY_UI
using System.Diagnostics;
using System.Drawing.Drawing2D;
namespace Lens;

/// <summary>One picture with every part of the orb look, for looking at it while it is being drawn.</summary>
internal static class OrbSheet
{
    static readonly string[] names = ["main-hand", "off-hand", "helmet", "body", "gloves", "boots", "belt", "amulet", "ring-left", "ring-right"];
    internal static void Run(string file)
    {
        Obsidian.Dress(new State { Theme = Orb.Id });
        var log = new List<string>();
        using var page = new Bitmap(1640, 1180); using var g = Graphics.FromImage(page); g.Clear(Color.Black);
        for (int i = 0; i < names.Length; i++)
        {
            long t = Stopwatch.GetTimestamp();
            g.DrawImageUnscaled(Orb.Gear(names[i], 150), 10 + i % 5 * 160, 10 + i / 5 * 160);
            log.Add(names[i] + " " + Stopwatch.GetElapsedTime(t).TotalMilliseconds.ToString("0.0"));
            g.DrawImageUnscaled(Orb.Gear(names[i], 40), 820 + i * 46, 10);
            g.DrawImageUnscaled(Orb.Gear(names[i], 28), 820 + i * 46, 60);
            g.DrawImageUnscaled(Orb.Gear(names[i], 50, Obsidian.Equip), 820 + i * 54, 100);
            g.DrawImageUnscaled(Orb.Gear(names[i], 50, Obsidian.Sell), 820 + i * 54, 160);
            g.DrawImageUnscaled(Orb.Gear(names[i], 64), 820 + i % 6 * 70, 220 + i / 6 * 70);
        }
        void One(int cx, int cy, int r, Color ink, string word, int size, bool skull, double time, float swirl = 0)
        {
            long t = Stopwatch.GetTimestamp();
            var glass = new Orb.Glass(r); double made = Stopwatch.GetElapsedTime(t).TotalMilliseconds; t = Stopwatch.GetTimestamp();
            var ramp = Orb.Smoke(ink);
            g.DrawImageUnscaled(glass.Render(new(time, swirl, ramp, ramp)), cx - glass.N / 2, cy - glass.N / 2);
            double drawn = Stopwatch.GetElapsedTime(t).TotalMilliseconds; t = Stopwatch.GetTimestamp();
            for (int i = 0; i < 40; i++) glass.Render(new(time + i, swirl, ramp, Orb.RedSmoke, .5f));
            log.Add($"r {r} made {made:0.0} drawn {drawn:0.0} frame {Stopwatch.GetElapsedTime(t).TotalMilliseconds / 40:0.00}");
            t = Stopwatch.GetTimestamp();
            var hoop = Orb.Hoop(r, 1, skull); g.DrawImageUnscaled(hoop, cx - hoop.Width / 2, cy - hoop.Height / 2);
            log.Add($"hoop {Stopwatch.GetElapsedTime(t).TotalMilliseconds:0.0}"); t = Stopwatch.GetTimestamp();
            if (word != "") { var w = Orb.Cast(word, size, ink); Orb.Print(g, w, cx - w.Width / 2, cy + size * .33f); log.Add($"word {Stopwatch.GetElapsedTime(t).TotalMilliseconds:0.0}"); }
        }
        One(170, 520, 124, Obsidian.Equip, "Equip", 74, true, 0); One(500, 520, 124, Obsidian.Sell, "Salvage", 58, true, 3);
        One(820, 520, 124, Obsidian.ItemGold, "", 0, true, 9); One(1130, 520, 124, Obsidian.Equip, "", 0, false, 0, 4); One(1440, 520, 124, Obsidian.Info, "Equipped", 48, true, 20);
        One(80, 780, 42, Obsidian.Equip, "", 0, false, 0); One(230, 780, 42, Obsidian.Sell, "", 0, false, 0); One(380, 780, 64, Obsidian.Brass, "", 0, false, 5);
        g.DrawImageUnscaled(Orb.Gear("boots", 50, Obsidian.Equip), 55, 755); g.DrawImageUnscaled(Orb.Gear("body", 50, Obsidian.Sell), 205, 755); g.DrawImageUnscaled(Orb.Gear("helmet", 80), 340, 740);
        g.DrawImageUnscaled(Orb.Skull(120), 520, 700);
        Orb.Caps(g, "Storm Trail", Orb.Book(27, true), new(720, 700, 300, 40), Obsidian.ItemGold, name: true);
        Orb.Caps(g, "Home", Orb.Book(17, true), new(720, 750, 100, 40), Obsidian.Ink); Orb.Caps(g, "Build", Orb.Book(17, false), new(820, 750, 100, 40), Obsidian.InkMuted); Orb.Caps(g, "History", Orb.Book(17, false), new(920, 750, 100, 40), Obsidian.InkMuted);
        page.Save(file); File.WriteAllLines(Path.ChangeExtension(file, ".txt"), log);
    }
}
#endif
