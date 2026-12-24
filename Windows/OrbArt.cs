using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using static Lens.Theme;

namespace Lens;

// The pictures of the orb look: equipment, the ring around the glass, the small skull and the letters. Every one of them is a
// few outlines that are pressed into metal at the size they are needed, so they stay sharp on every monitor.
internal static partial class Orb
{
    // "M x y L x y C x y x y x y Q x y x y Z", the way a drawing program writes an outline.
    internal static GraphicsPath Outline(string text, bool mirror = false)
    {
        var path = new GraphicsPath(FillMode.Alternate);
        void Run(bool flip)
        {
            var parts = text.Split((char[])[' ', ',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
            int i = 0; char mode = 'M'; PointF at = default;
            float N() => float.Parse(parts[i++], CultureInfo.InvariantCulture);
            PointF P() { float x = N(), y = N(); return new(flip ? 100 - x : x, y); }
            while (i < parts.Length)
            {
                if (char.IsLetter(parts[i][0])) { mode = parts[i][0]; i++; if (mode == 'Z') { path.CloseFigure(); continue; } }
                switch (mode)
                {
                    case 'M': path.StartFigure(); at = P(); mode = 'L'; break;
                    case 'L': { var to = P(); path.AddLine(at, to); at = to; break; }
                    case 'C': { var a = P(); var b = P(); var to = P(); path.AddBezier(at, a, b, to); at = to; break; }
                    case 'Q': { var c = P(); var to = P(); path.AddBezier(at, new(at.X + (c.X - at.X) * 2 / 3, at.Y + (c.Y - at.Y) * 2 / 3), new(to.X + (c.X - to.X) * 2 / 3, to.Y + (c.Y - to.Y) * 2 / 3), to); at = to; break; }
                }
            }
        }
        Run(false); if (mirror) Run(true);
        return path;
    }

    enum Stuff { Plate, Dark, Trim, Hide, Gem }
    // One plate of a picture. A width makes it a line instead of a surface.
    readonly record struct Piece(Stuff Of, string Shape, float Line = 0, bool Twin = false, float High = 1);
    static Piece P(Stuff of, string shape, float line = 0, bool twin = false, float high = 1) => new(of, shape, line, twin, high);
    static string Disc(float x, float y, float r)
    {
        float k = r * .5523f;
        return FormattableString.Invariant($"M {x - r} {y} C {x - r} {y - k} {x - k} {y - r} {x} {y - r} C {x + k} {y - r} {x + r} {y - k} {x + r} {y} C {x + r} {y + k} {x + k} {y + r} {x} {y + r} C {x - k} {y + r} {x - r} {y + k} {x - r} {y} Z");
    }
    static string Discs(params (float X, float Y, float R)[] all) => string.Join(" ", all.Select(d => Disc(d.X, d.Y, d.R)));

    static readonly Dictionary<string, (Piece[] Pieces, float Turn)> pictures = new()
    {
        ["helmet"] = ([
            P(Stuff.Dark, "M 22 40 C 22 30 78 30 78 40 L 76 78 L 50 90 L 24 78 Z"),
            P(Stuff.Plate, "M 50 7 C 27 7 15 24 15 46 C 15 63 19 77 28 85 C 33 89 39 92 45 94 L 46 63 L 50 55 L 54 63 L 55 94 C 61 92 67 89 72 85 C 81 77 85 63 85 46 C 85 24 73 7 50 7 Z M 23 49 C 29 43 40 44 45 53 C 39 60 28 59 23 49 Z M 77 49 C 71 43 60 44 55 53 C 61 60 72 59 77 49 Z"),
            P(Stuff.Trim, "M 23 49 C 29 43 40 44 45 53 C 39 60 28 59 23 49", 2.2f, true),
            P(Stuff.Trim, "M 15.5 41 C 27 31 42 33 50 42 C 58 33 73 31 84.5 41", 4.2f),
            P(Stuff.Trim, "M 50 2 L 55.5 11 L 53.4 40 L 50 55 L 46.6 40 L 44.5 11 Z", 0, false, 1.4f),
            P(Stuff.Trim, "M 45.6 66 L 44 93", 2.2f, true),
            P(Stuff.Trim, Discs((26f, 70f, 2f), (29f, 78f, 2f), (35f, 84f, 2f)), 0, true)], 0),
        ["body"] = ([
            P(Stuff.Dark, "M 36 12 L 64 12 L 60 30 L 40 30 Z"),
            P(Stuff.Plate, "M 32 17 L 42 24 C 46 27 54 27 58 24 L 68 17 L 75 34 C 73 48 74 56 71 66 L 50 73 L 29 66 C 26 56 27 48 25 34 Z"),
            P(Stuff.Plate, "M 29 65 L 50 72 L 71 65 L 70 74 L 50 82 L 30 74 Z"),
            P(Stuff.Plate, "M 30 74 L 50 82 L 70 74 L 67 84 L 50 94 L 33 84 Z"),
            P(Stuff.Plate, "M 34 13 C 22 13 11 20 8 32 L 13 47 C 22 46 31 40 34 29 Z", 0, true, 1.3f),
            P(Stuff.Trim, "M 13 46 C 22 45 30 39 33.5 28", 2.6f, true),
            P(Stuff.Trim, "M 33 15 L 42 23 C 46 26 54 26 58 23 L 67 15", 3),
            P(Stuff.Trim, "M 50 27 L 50 40 M 50 56 L 50 71 M 29.5 66 L 50 73 L 70.5 66", 1.8f),
            P(Stuff.Trim, "M 50 38 L 58 47.5 L 50 58 L 42 47.5 Z"),
            P(Stuff.Gem, "M 50 41.5 L 55 47.5 L 50 54 L 45 47.5 Z")], 0),
        ["gloves"] = ([
            P(Stuff.Dark, "M 32 34 L 70 34 L 70 64 L 32 64 Z"),
            P(Stuff.Plate, "M 31 13 C 31 9 38.5 9 38.5 13 L 39.5 37 L 31.5 37 Z M 41.5 7 C 41.5 3 49 3 49 7 L 49 36 L 41.5 36 Z M 52 8 C 52 4 59.5 4 59.5 8 L 58.5 36 L 51.5 36 Z M 62.5 15 C 62.5 11 69.5 11 69.5 15 L 68.5 37 L 61.5 37 Z"),
            P(Stuff.Dark, "M 30 23 L 40 23 M 41 19 L 50 19 M 51 20 L 60 20 M 61 25 L 70 25", 1.7f),
            P(Stuff.Plate, "M 33 47 L 20 35 C 14 30 9 37 13 42 L 26 60 L 36 64 Z"),
            P(Stuff.Plate, "M 30 38 C 40 33 60 33 70 38 L 71 58 C 60 64 40 64 31 60 Z", 0, false, 1.3f),
            P(Stuff.Plate, "M 33 60 C 42 64 60 64 69 59 L 78 88 C 62 95 38 95 23 88 Z"),
            P(Stuff.Trim, "M 23.5 87 C 38 94 62 94 77.5 87", 3.4f),
            P(Stuff.Trim, "M 33 61.5 C 42 65.5 60 65.5 69 60.5", 3),
            P(Stuff.Trim, "M 50 41 L 56.5 48.5 L 50 56 L 43.5 48.5 Z"),
            P(Stuff.Gem, "M 50 44 L 53.7 48.5 L 50 53 L 46.3 48.5 Z"),
            P(Stuff.Trim, Discs((37f, 78f, 1.9f), (50f, 81f, 1.9f), (63f, 78f, 1.9f)))], 0),
        ["boots"] = ([
            P(Stuff.Dark, "M 24 83 L 92 83 L 92 92 L 62 92 L 58 88 L 45 88 L 43 93 L 24 93 Z"),
            P(Stuff.Hide, "M 28 12 L 59 12 L 57 50 C 60 60 70 62 80 67 C 88 71 92 77 92 85 L 25 85 C 25 72 31 60 30 46 Z"),
            P(Stuff.Plate, "M 58 52 C 63 60 71 62 80 67 C 88 71 92 77 92 85 L 72 85 C 71 74 64 66 52 63 Z"),
            P(Stuff.Plate, "M 52 62 C 64 65 71 74 72 85 L 55 85 C 54 77 49 71 40 69 Z"),
            P(Stuff.Plate, "M 38 17 L 60 17 L 58 50 L 50 60 L 40 50 Z", 0, false, 1.3f),
            P(Stuff.Trim, "M 58 52 C 63 60 71 62 80 67 C 88 71 92 77 92 84.5", 2),
            P(Stuff.Trim, "M 26 9 L 61 7 L 61 16 L 27 18 Z"),
            P(Stuff.Trim, "M 49 24 L 49 53", 1.8f),
            P(Stuff.Trim, "M 27.5 66 C 34 62 42 62 48 66", 3.4f),
            P(Stuff.Trim, Discs((36f, 64f, 3.6f))),
            P(Stuff.Trim, "M 26 85 L 92 85", 2.2f)], 0),
        ["belt"] = ([
            P(Stuff.Hide, "M 2 38 C 22 45 78 45 98 38 L 98 61 C 78 68 22 68 2 61 Z"),
            P(Stuff.Trim, "M 2 39.5 C 22 46.5 78 46.5 98 39.5 M 2 59.5 C 22 66.5 78 66.5 98 59.5", 1.8f),
            P(Stuff.Trim, Discs((9f, 51f, 2.6f), (18f, 53.4f, 2.6f)), 0, true),
            P(Stuff.Plate, "M 50 20 L 63 30 L 78 34 L 74 53 L 78 72 L 63 76 L 50 86 L 37 76 L 22 72 L 26 53 L 22 34 L 37 30 Z"),
            P(Stuff.Trim, "M 50 21 L 62.5 31 L 76.5 34.5 L 73 53 L 76.5 71.5 L 62.5 75 L 50 85 L 37.5 75 L 23.5 71.5 L 27 53 L 23.5 34.5 L 37.5 31 Z", 3),
            P(Stuff.Trim, "M 50 35 L 65 53 L 50 71 L 35 53 Z"),
            P(Stuff.Gem, "M 50 41 L 60 53 L 50 65 L 40 53 Z")], 0),
        ["amulet"] = ([
            P(Stuff.Trim, "M 12 5 C 15 26 28 42 45 47 M 88 5 C 85 26 72 42 55 47", 2.2f),
            P(Stuff.Trim, Discs((13f, 12f, 3f), (17f, 22f, 3f), (23.5f, 31f, 3f), (32f, 39f, 3f), (41f, 44.6f, 3f)), 0, true),
            P(Stuff.Plate, "M 50 41 L 60 50 L 74 60 L 63 76 L 50 97 L 37 76 L 26 60 L 40 50 Z"),
            P(Stuff.Trim, "M 50 42.5 L 59.5 51.5 L 72 60.5 L 62 75 L 50 95 L 38 75 L 28 60.5 L 40.5 51.5 Z", 3),
            P(Stuff.Trim, "M 50 51 L 63 64 L 50 85 L 37 64 Z"),
            P(Stuff.Gem, "M 50 55.5 L 59 64.5 L 50 79 L 41 64.5 Z"),
            P(Stuff.Trim, Discs((50f, 43f, 4f)))], 0),
        // A cut stone in four claws.
        ["gem"] = ([
            P(Stuff.Dark, "M 22 50 L 50 94 L 78 50 L 74 76 L 50 99 L 26 76 Z"),
            P(Stuff.Gem, "M 50 3 L 77 23 L 81 50 L 50 90 L 19 50 L 23 23 Z", 0, false, 1.5f),
            P(Stuff.Gem, "M 50 17 L 66 29 L 68 48 L 50 71 L 32 48 L 34 29 Z", 0, false, 1.3f),
            P(Stuff.Trim, "M 50 100 C 30 92 15 76 10 50 L 20 41 L 24 54 C 28 68 38 80 50 86 Z", 0, true, 1.3f),
            P(Stuff.Trim, "M 17 13 L 32 14 L 28 25 L 21 34 L 14 27 Z", 0, true, 1.2f),
            P(Stuff.Trim, "M 50 80 L 56 90 L 50 100 L 44 90 Z", 0, false, 1.4f)], 0),
        ["ring-left"] = (Ring(), -20), ["ring-right"] = (Ring(), 20),
        ["main-hand"] = ([
            P(Stuff.Plate, "M 50 -14 L 57.5 0 L 56.5 58 L 43.5 58 L 42.5 0 Z"),
            P(Stuff.Dark, "M 50 6 L 50 54", 2.4f),
            P(Stuff.Hide, "M 45.6 66 L 54.4 66 L 53.6 92 L 46.4 92 Z"),
            P(Stuff.Trim, "M 46 72 L 54 75 M 46 79 L 54 82 M 46 86 L 54 89", 1.7f),
            P(Stuff.Trim, "M 25 53 C 30 60 40 58 50 57 C 60 58 70 60 75 53 L 77 60 C 72 69 60 68 50 69 C 40 68 28 69 23 60 Z", 0, false, 1.3f),
            P(Stuff.Trim, Discs((50f, 98f, 7.5f)), 0, false, 1.3f),
            P(Stuff.Gem, "M 50 57.5 L 55 63 L 50 68.5 L 45 63 Z"),
            P(Stuff.Gem, Discs((50f, 98f, 3.2f)))], 45),
        ["off-hand"] = ([
            P(Stuff.Trim, "M 50 4 C 62 12 77 15 91 14 C 93 48 81 78 50 97 C 19 78 7 48 9 14 C 23 15 38 12 50 4 Z", 0, false, 1.2f),
            P(Stuff.Dark, "M 50 10.5 C 62 17.5 74 20 85 20 C 86 48 76 72 50 90 C 24 72 14 48 15 20 C 26 20 38 17.5 50 10.5 Z"),
            P(Stuff.Plate, "M 48 14 C 38 20 28 22.5 18 22.5 C 18 32 19 38 21 44 L 48 44 Z M 21.5 48 C 27 64 35 74 48 84 L 48 48 Z", 0, true),
            P(Stuff.Trim, "M 50 12 L 50 88 M 18 46 L 82 46", 3.2f),
            P(Stuff.Trim, "M 50 29 L 66 46 L 50 66 L 34 46 Z", 0, false, 1.4f),
            P(Stuff.Gem, "M 50 36 L 59 46 L 50 58 L 41 46 Z"),
            P(Stuff.Trim, Discs((26f, 28f, 2.2f), (32f, 58f, 2.2f)), 0, true)], 0)
    };
    static Piece[] Ring() => [
        P(Stuff.Trim, Disc(50, 64, 31) + " " + Disc(50, 65, 21), 0, false, 1.6f),
        P(Stuff.Dark, "M 26 78 C 33 91 67 91 74 78", 1.4f),
        P(Stuff.Plate, "M 33 27 L 67 27 L 60 43 L 40 43 Z"),
        P(Stuff.Trim, "M 31 20 L 38 38 M 69 20 L 62 38 M 40 41 L 60 41", 4),
        P(Stuff.Gem, "M 40 5 L 60 5 L 69 18 L 50 38 L 31 18 Z", 0, false, 1.5f)];

    // A skill gem is no slot, but it lies in the glass like a piece of equipment. The last letter is what it asks for most.
    const string GemMark = "Gem:";
    internal static string GemSlot(string needs)
    {
        char most = 'N'; int high = 0;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(needs, @"(\d{1,4}) (Str|Dex|Int)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)))
            if (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) is var n && n > high) { high = n; most = m.Groups[2].Value[0]; }
        return GemMark + most;
    }
    static Color Stone(string slot) => slot[^1] switch { 'S' => Color.FromArgb(226, 74, 58), 'D' => Color.FromArgb(92, 200, 104), 'I' => Color.FromArgb(92, 148, 246), _ => Color.FromArgb(214, 214, 224) };
    internal static string? Picture(string slot) => slot switch
    {
        _ when slot.StartsWith(GemMark, StringComparison.Ordinal) => "gem",
        "Gloves" => "gloves", "Boots" => "boots", "Helmet" => "helmet", "Body" => "body", "Belt" => "belt", "Amulet" => "amulet",
        "Ring L" => "ring-left", "Ring R" => "ring-right",
        _ when slot.StartsWith("Main", StringComparison.Ordinal) => "main-hand",
        _ when slot.StartsWith("Off", StringComparison.Ordinal) => "off-hand",
        _ => null
    };
    /// <summary>One piece of equipment. With an ink the metal takes on its color, the way glass does with what lies in it.</summary>
    internal static Bitmap Gear(string name, int px, Color? ink = null, Color? stone = null)
    {
        var gem = stone ?? ink ?? Obsidian.ItemGold;
        return Keep(("gear", name, px, ink?.ToArgb() ?? 0, gem.ToArgb()), () => Forge(name, px, ink, gem));
    }
    static Bitmap Forge(string name, int px, Color? ink, Color gem)
    {
        var (pieces, turn) = pictures[name];
        var image = new Bitmap(Math.Max(1, px), Math.Max(1, px), PixelFormat.Format32bppPArgb);
        // Small pictures need fuller lines, or the gold in them turns into dust.
        float s = px / 100f * .92f, bold = Math.Clamp(1.55f - px / 110f, 1, 1.4f);
        void Place(Graphics g)
        {
            g.TranslateTransform(px / 2f, px / 2f); g.ScaleTransform(s, s);
            if (name.StartsWith("ring", StringComparison.Ordinal)) { g.RotateTransform(turn); g.TranslateTransform(-50, -50); }
            else if (turn != 0) { g.RotateTransform(turn); g.TranslateTransform(-50, -46); }
            else g.TranslateTransform(-50, -50);
        }
        using var to = Graphics.FromImage(image);
        to.SmoothingMode = SmoothingMode.AntiAlias; to.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var tint = ink is Color c ? Metal(c) : null;
        foreach (var p in pieces)
        {
            using var shape = Outline(p.Shape, p.Twin);
            float line = p.Line * bold;
            // The shade a plate throws on the one below it also keeps their edges apart.
            var state = to.Save(); Place(to);
            foreach (var (wide, dark) in new[] { (5.5f, 46), (3.2f, 90), (1.6f, 150) })
            {
                using var shade = new Pen(Color.FromArgb(dark, 0, 0, 0), line + wide) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                to.DrawPath(shade, shape);
            }
            to.Restore(state);
            var ramp = p.Of switch
            {
                Stuff.Plate => tint ?? Steel, Stuff.Dark => tint ?? Iron, Stuff.Hide => tint ?? Hide,
                Stuff.Gem => Metal(gem), _ => tint == null ? Gilt : tint
            };
            var cut = p.Of switch
            {
                Stuff.Dark => new Cut(.8f, 1.2f, .5f, 3, .6f, .2f, .10f, .34f, .12f),
                Stuff.Gem => new Cut(1.1f, 1, .5f, 3.4f, 1.2f, 0, .46f, .62f, .9f, 10),
                Stuff.Trim => new Cut(1.15f * p.High, 1, .6f, 2.6f, 1, .06f, .40f, .72f, .62f, 14),
                _ => new Cut(1.05f * p.High, 1.2f, .5f, 4.2f, 1.1f, .22f, tint == null ? .30f : .34f, .60f, .42f, 16)
            };
            using var made = Relief(px, px, Math.Max(.28f, s), g =>
            {
                Place(g);
                if (line > 0) { using var pen = new Pen(Color.White, line) { LineJoin = LineJoin.Miter, StartCap = LineCap.Flat, EndCap = LineCap.Flat }; g.DrawPath(pen, shape); }
                else { using var fill = new SolidBrush(Color.White); g.FillPath(fill, shape); }
            }, ramp, cut);
            to.DrawImageUnscaled(made, 0, 0);
            if (p.Of != Stuff.Gem) continue;
            // Two cut faces and a point of light make the stone.
            state = to.Save(); Place(to);
            to.SetClip(shape, CombineMode.Intersect);
            var b = shape.GetBounds();
            using (var light = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) to.FillPolygon(light, (PointF[])[new(b.Left, b.Top + b.Height * .45f), new(b.Left + b.Width * .5f, b.Top), new(b.Left + b.Width * .5f, b.Top + b.Height * .45f)]);
            using (var deep = new SolidBrush(Color.FromArgb(76, 0, 0, 0))) to.FillPolygon(deep, (PointF[])[new(b.Right, b.Top + b.Height * .45f), new(b.Left + b.Width * .5f, b.Bottom), new(b.Left + b.Width * .5f, b.Top + b.Height * .45f)]);
            using (var spark = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) to.FillEllipse(spark, b.Left + b.Width * .27f, b.Top + b.Height * .22f, b.Width * .15f, b.Width * .15f);
            to.Restore(state);
        }
        return image;
    }

    // ---- The ring --------------------------------------------------------------------------------------------------

    /// <summary>How far the ring and its points reach beyond the glass.</summary>
    internal const float Reach = 1.26f;
    internal static Bitmap Hoop(int r, float u, bool skull)
    {
        int half = (int)MathF.Ceiling(r * Reach) + 2;
        return Keep(("hoop", r, skull, (int)(u * 100)), () =>
        {
            var image = new Bitmap(half * 2, half * 2, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(image);
            Smooth(g);
            // The glass sits in the ring, so its edge is dark.
            for (int i = 0; i < 4; i++) { using var pen = new Pen(Color.FromArgb(40 + i * 26, 0, 0, 0), Math.Max(1.4f, r * (.085f - i * .018f))); g.DrawEllipse(pen, half - r, half - r, r * 2, r * 2); }
            float px = Math.Max(.6f, r / 124f);
            using (var made = Relief(half * 2, half * 2, px, to =>
            {
                to.TranslateTransform(half, half);
                using var thick = new Pen(Color.White, Math.Max(1.7f * u, r * .024f)); to.DrawEllipse(thick, -r * 1.012f, -r * 1.012f, r * 2.024f, r * 2.024f);
                using var thin = new Pen(Color.White, Math.Max(.9f * u, r * .009f)); to.DrawEllipse(thin, -r * 1.09f, -r * 1.09f, r * 2.18f, r * 2.18f);
                using var fill = new SolidBrush(Color.White);
                for (int i = 0; i < 4; i++)
                {
                    if (skull && i == 1) continue;
                    var state = to.Save();
                    to.RotateTransform(i * 90); to.TranslateTransform(r * 1.09f, 0);
                    float s = Math.Max(3.6f * u, r * .062f);
                    to.FillPolygon(fill, (PointF[])[new(s * 2.3f, 0), new(0, s * .72f), new(-s * 1.15f, 0), new(0, -s * .72f)]);
                    to.Restore(state);
                }
                // Small beads between the points.
                if (r > 40 * u) for (int i = 0; i < 12; i++) if (i % 3 != 0)
                {
                    var (sin, cos) = MathF.SinCos(i * MathF.Tau / 12); float b = r * .014f;
                    to.FillEllipse(fill, cos * r * 1.09f - b, sin * r * 1.09f - b, b * 2, b * 2);
                }
            }, Bronze, new Cut(1, .8f, .6f, 2, 1, .05f, .42f, .74f, .6f, 14)))
                g.DrawImageUnscaled(made, 0, 0);
            if (skull)
            {
                int s = Math.Max(10, (int)MathF.Round(r * .185f)); var head = Skull(s);
                g.DrawImageUnscaled(head, half - head.Width / 2, (int)(half + r * 1.075f - head.Height / 2f));
            }
            return image;
        });
    }
    internal static Bitmap Skull(int s) => Keep(("skull", s), () =>
    {
        int w = (int)(s * 1.5f), h = (int)(s * 1.7f);
        var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image); Smooth(g);
        void Place(Graphics t) { t.TranslateTransform(w / 2f, h / 2f - s * .06f); t.ScaleTransform(s, s); }
        using (var made = Relief(w, h, s / 34f, t =>
        {
            Place(t);
            using var white = new SolidBrush(Color.White);
            t.FillEllipse(white, -.47f, -.62f, .94f, .92f);
            t.FillPolygon(white, (PointF[])[new(-.39f, .0f), new(-.34f, .24f), new(-.24f, .31f), new(-.21f, .52f), new(-.08f, .58f), new(.08f, .58f), new(.21f, .52f), new(.24f, .31f), new(.34f, .24f), new(.39f, 0)]);
            using var hole = new SolidBrush(Color.Black); using var half = new SolidBrush(Color.FromArgb(90, 90, 90));
            foreach (int k in new[] { -1, 1 }) { var at = t.Save(); t.TranslateTransform(k * .19f, .02f); t.RotateTransform(k * 14); t.FillEllipse(hole, -.14f, -.125f, .28f, .25f); t.Restore(at); }
            t.FillPolygon(hole, (PointF[])[new(0, .11f), new(.07f, .27f), new(-.07f, .27f)]);
            for (int i = -2; i <= 2; i++) t.FillRectangle(half, i * .082f - .013f, .37f, .026f, .19f);
        }, Bronze, new Cut(.95f, .8f, .6f, 2.9f, 1.3f, .08f, .36f, .66f, .5f)))
        {
            using var dark = new Bitmap(made);
            for (int i = 0; i < 3; i++) Lay(g, Shadow(made), 0, s * .04f * i, .5f);
            g.DrawImageUnscaled(made, 0, 0);
        }
        return image;
    });
    // The same outline in black.
    static Bitmap Shadow(Bitmap of)
    {
        var image = new Bitmap(of.Width, of.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image); using var black = new ImageAttributes();
        black.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0 });
        g.DrawImage(of, new(0, 0, of.Width, of.Height), 0, 0, of.Width, of.Height, GraphicsUnit.Pixel, black);
        return image;
    }

    // ---- Letters ---------------------------------------------------------------------------------------------------

    // English words of the game keep their own capitals in a Turkish sentence.
    static readonly HashSet<string> english = new(StringComparer.OrdinalIgnoreCase) { "build", "builds", "disenchant", "equip", "identify", "spirit", "life", "lightning", "unique", "rarity", "api", "sockets", "limited", "vendor", "salvage", "history", "api-key", "decision", "equipped", "ring", "main", "item", "items", "tier", "resistance", "cooldown", "critical", "armour", "evasion", "witch", "affixary", "gemini", "claude", "openai" };
    internal static string Capitals(string text, bool name = false)
    {
        if (name || Words.English) return text.ToUpperInvariant();
        return string.Join(' ', text.Split(' ').Select(w => english.Contains(w.Trim('.', ',', '?', '!', ':')) ? w.ToUpperInvariant() : w.ToUpper(Words.Culture)));
    }
    internal const float Small = .80f;
    /// <summary>Which letters are full capitals. The others are set smaller, as in an old book.</summary>
    static IEnumerable<(string Text, bool Big)> Split(string text, bool name)
    {
        string up = Capitals(text, name);
        if (up.Length != text.Length) { yield return (up, false); yield break; }
        for (int i = 0; i < text.Length;)
        {
            bool big = !char.IsLower(text[i]) && text[i] != ' '; int from = i;
            while (i < text.Length && (!char.IsLower(text[i]) && text[i] != ' ') == big) i++;
            yield return (up[from..i], big);
        }
    }
    const TextFormatFlags Tight = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform;
    static readonly Dictionary<(string, int, int), Font> faces = [];
    internal static Font Book(int px, bool strong) { lock (faces) { var key = (Family, px, strong ? 1 : 0); return faces.TryGetValue(key, out var f) ? f : faces[key] = new Font(Family, px, strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); } }
    internal static string Family => Obsidian.Serif;
    internal static int CapsWide(string text, Font face, bool name = false)
    {
        int w = 0; var low = Book(Math.Max(8, (int)MathF.Round(face.Size * Small)), face.Bold);
        foreach (var (part, big) in Split(text, name)) w += TextRenderer.MeasureText(part, big ? face : low, Size.Empty, Tight).Width;
        return w;
    }
    /// <summary>One line in small capitals. It gets shorter with dots when the room is not enough.</summary>
    internal static void Caps(Graphics g, string text, Font face, Rectangle box, Color ink, bool right = false, bool center = false, bool name = false)
    {
        int wide = CapsWide(text, face, name);
        if (wide > box.Width) { while (text.Length > 1 && CapsWide(text + "…", face, name) > box.Width) text = text[..^1]; text = text.TrimEnd() + "…"; wide = CapsWide(text, face, name); }
        var low = Book(Math.Max(8, (int)MathF.Round(face.Size * Small)), face.Bold);
        float line = Ascent(face); int x = right ? box.Right - wide : center ? box.X + (box.Width - wide) / 2 : box.X;
        // Centered on the height of the capitals, not on the empty room for tails.
        int bottom = (int)MathF.Round(box.Y + box.Height / 2f + face.Size * .345f);
        foreach (var (part, big) in Split(text, name))
        {
            var f = big ? face : low; int w = TextRenderer.MeasureText(part, f, Size.Empty, Tight).Width;
            TextRenderer.DrawText(g, part, f, new Point(x, bottom - (int)MathF.Round(big ? line : Ascent(low))), ink, Tight);
            x += w;
        }
    }
    static float Ascent(Font f) { var family = f.FontFamily; return f.Size * family.GetCellAscent(f.Style) / family.GetEmHeight(f.Style); }

    /// <summary>One letter of a verdict, in metal, and the same letter still glowing from the fire.</summary>
    internal readonly record struct Letter(Bitmap Cold, Bitmap Hot, float X, float Y, float W);
    internal sealed record Lettering(Letter[] Letters, float Width, float Height);
    static readonly Dictionary<(string, int, int, bool), Lettering> words = [];
    /// <summary>A verdict in relief. The place is the left end of the ground line.</summary>
    internal static Lettering Cast(string text, int px, Color ink, bool name = false)
    {
        var key = (text, px, ink.ToArgb(), name);
        lock (words)
        {
            if (words.TryGetValue(key, out var ready)) return ready;
            if (words.Count > 40) words.Clear();
            var list = new List<Letter>(); float x = 0;
            foreach (var (part, big) in Split(text, name)) foreach (char ch in part)
            {
                var one = Form(ch, big, px, ink);
                if (ch == ' ') { x += Math.Max(one.W, px * .24f); continue; }
                list.Add(one with { X = x + one.X, W = one.W + px * .022f });
                x += one.W + px * .022f;
            }
            return words[key] = new([.. list], x - px * .022f, px);
        }
    }
    static readonly Dictionary<(char, bool, int, int), Letter> forms = [];
    /// <summary>One letter, cast once and used in every word of that size.</summary>
    static Letter Form(char ch, bool big, int px, Color ink)
    {
        lock (words)
        {
            var key = (ch, big, px, ink.ToArgb());
            if (forms.TryGetValue(key, out var ready)) return ready;
            if (forms.Count > 120) forms.Clear();
            var cut = new Cut(.82f, .5f, .7f, Math.Max(1.1f, px * .028f), 1.1f, .05f, .42f, .66f, .36f);
            var face = Book(Math.Max(8, (int)MathF.Round(big ? px : px * Small)), true);
            using var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
            using var probe = Graphics.FromHwnd(IntPtr.Zero);
            float w = probe.MeasureString(ch.ToString(), face, 4096, format).Width, pad = MathF.Ceiling(px * .16f), up = Ascent(face);
            if (ch == ' ') return forms[key] = new(null!, null!, 0, 0, w);
            Bitmap Make(Ramp metal) => Relief((int)MathF.Ceiling(w + pad * 2), (int)MathF.Ceiling(px * 1.5f), 1, g =>
            {
                using var white = new SolidBrush(Color.White);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.DrawString(ch.ToString(), face, white, pad, px * 1.06f - up, format);
            }, metal, cut);
            return forms[key] = new(Make(Metal(ink)), Make(Hot), -pad, -px * 1.06f, w);
        }
    }
    /// <summary>Draws a cast word. Heat and place may differ from letter to letter while it is being told.</summary>
    internal static void Print(Graphics g, Lettering word, float left, float ground, Func<int, (float Show, float Heat, float Dy, float Scale)>? of = null)
    {
        left = MathF.Round(left); ground = MathF.Round(ground);
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < word.Letters.Length; i++)
        {
            var l = word.Letters[i]; var (show, heat, dy, scale) = of?.Invoke(i) ?? (1, 0, 0, 1);
            if (show <= .004f) continue;
            float x = MathF.Round(left + l.X), y = MathF.Round(ground + l.Y);
            // A letter grows from its foot, not from the middle of its picture.
            y += dy - l.Cold.Height * (scale - 1) * .1f;
            if (pass == 0)
            {
                // The shade lies under the whole word, never on a neighbour.
                var dark = Keep(("shade", l.Cold), () => Soft(l.Cold));
                Lay(g, dark, x - 6, y - 4, show * .85f, scale);
                continue;
            }
            Lay(g, l.Cold, x, y, show, scale);
            if (heat > .01f) Lay(g, l.Hot, x, y, show * heat, scale);
        }
    }
    // A black cloud in the shape of a letter.
    static unsafe Bitmap Soft(Bitmap of)
    {
        const int pad = 6; int w = of.Width + pad * 2, h = of.Height + pad * 2;
        var mask = new byte[w * h];
        var data = of.LockBits(new(0, 0, of.Width, of.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < of.Height; y++) for (int x = 0; x < of.Width; x++) mask[(y + pad) * w + x + pad] = ((byte*)data.Scan0 + (long)y * data.Stride)[x * 4 + 3];
        of.UnlockBits(data);
        var soft = Blur(mask, w, h, 2.6f);
        var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var to = image.LockBits(new(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) ((uint*)((byte*)to.Scan0 + (long)y * to.Stride))[x] = (uint)Math.Min(255, soft[y * w + x] * 1.5f) << 24;
        image.UnlockBits(to);
        return image;
    }
}
