using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using static Lens.Theme;

namespace Lens;

/// <summary>
/// The second look of the application: sky, water, grass and glass, after the interfaces of the late 2000s. The layout, the
/// spacing and every movement stay those of the black look. All of it is drawn here from numbers, there is no picture file.
/// </summary>
internal static class Aero
{
    internal const string Id = "aero", Plain = "black";
    internal static bool On { get; private set; }
    internal static void Apply(string? theme)
    {
        On = Id.Equals(theme, StringComparison.OrdinalIgnoreCase);
        if (!On) Drop();
    }

    // ---- The scene -------------------------------------------------------------------------------------------------

    /// <summary>Meadow stands behind the dock, Shore is the same where a list reaches to the sides. Still is a dialog. Quiet belongs to pages full of text, its horizon lies below the window. Card is the panel in the game, Plain the same without bubbles for a line of text that needs the whole width.</summary>
    internal enum View { Meadow, Shore, Quiet, Still, Card, Plain }
    static readonly Canvas?[] kept = new Canvas?[6];
    static readonly (Size Size, int Dpi)[] keys = new (Size, int)[6];
    static void Drop() { for (int i = 0; i < kept.Length; i++) { kept[i]?.Dispose(); kept[i] = null; } }

    /// <summary>The scene for a window or a card of this size with a light of the given color in it. The caller owns it.</summary>
    internal static Canvas Ground(Size size, int dpi, Color ink, PointF light, SizeF spread, View view)
    {
        size = new(Math.Max(1, size.Width), Math.Max(1, size.Height));
        int at = (int)view;
        // A window that changed its size does not need the other pictures of the old size.
        if (view < View.Still) for (int i = 0; i < (int)View.Still; i++) if (kept[i] != null && keys[i] != (size, dpi)) { kept[i]!.Dispose(); kept[i] = null; }
        if (kept[at] == null || keys[at] != (size, dpi)) { kept[at]?.Dispose(); kept[at] = null; kept[at] = Scene(size.Width, size.Height, dpi / 96f, view); keys[at] = (size, dpi); }
        var made = kept[at]!.Clone();
        Glow(made, ink, light, spread);
        return made;
    }

    // The light of a verdict lies on the sky like on the black look, only softer, because the sky is not black.
    static void Glow(Canvas c, Color ink, PointF at, SizeF spread)
    {
        if (ink.R + ink.G + ink.B == 0) return;
        float rx = spread.Width / 2, ry = spread.Height / 2;
        int x0 = Math.Max(0, (int)(at.X - rx)), x1 = Math.Min(c.W, (int)(at.X + rx) + 1);
        int y0 = Math.Max(0, (int)(at.Y - ry)), y1 = Math.Min(c.H, (int)(at.Y + ry) + 1);
        if (x1 <= x0 || y1 <= y0) return;
        Parallel.For(y0, y1, y => GlowRow(c.Row(y), ink, y, x0, x1, at, rx, ry));
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void GlowRow(Span<uint> row, Color ink, int y, int x0, int x1, PointF at, float rx, float ry)
    {
        float dy = (y + .5f - at.Y) / ry; dy *= dy;
        uint seed = Seed(y + 7919);
        for (int x = x0; x < x1; x++)
        {
            float dx = (x + .5f - at.X) / rx, r = dx * dx + dy;
            if (r >= 1) continue;
            float f = (1 - r) * (1 - r) * .38f, n = Noise(ref seed);
            uint p = row[x];
            row[x] = 0xFF000000 | (uint)Math.Min(255, (p >> 16 & 255) + ink.R * f + n) << 16 | (uint)Math.Min(255, (p >> 8 & 255) + ink.G * f + n) << 8 | (uint)Math.Min(255, (p & 255) + ink.B * f + n);
        }
    }
    static uint Seed(int n) => ((uint)n * 2654435761u ^ 2463534242u) | 1;
    static float Noise(ref uint seed) { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xFFFF) / 65536f; }

    readonly record struct Curtain(float At, float Wave, float Turns, float Phase, float Long, float R, float G, float B, float Power);
    // Every light in the sky keeps away from the middle, where the text is.
    static readonly Curtain[] curtains =
    [
        new(.44f, .085f, 1.15f, .4f, .40f, 40, 225, 150, .44f),
        new(.62f, .070f, 1.6f, 2.5f, .34f, 30, 190, 235, .42f),
        new(.30f, .060f, .9f, 4.4f, .26f, 120, 130, 255, .26f)
    ];
    // Where the sky changes, from the upper edge to the horizon.
    static readonly (float At, float R, float G, float B)[] sky =
        [(0, 6, 44, 104), (.34f, 8, 66, 138), (.66f, 10, 80, 153), (Brim, 11, 89, 160), (.955f, 58, 174, 214), (1, 176, 238, 243)];
    // The bright band over the water has the same height in every window, the text of a page ends above it.
    const float Brim = .90f, Band = 38;
    // Pages of settings and forms reach down to the lower edge.
    static readonly (float At, float R, float G, float B)[] calm =
        [(0, 6, 44, 104), (.34f, 8, 64, 136), (.72f, 10, 80, 152), (1, 12, 90, 160)];
    // The card in the game is small and stands on a moving picture. It keeps to the deep part of the sky.
    static readonly (float At, float R, float G, float B)[] deep =
        [(0, 7, 50, 112), (.40f, 9, 68, 140), (.80f, 10, 82, 154), (1, 13, 94, 164)];

    static float Step(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }

    static Canvas Scene(int w, int h, float u, View view)
    {
        bool small = view >= View.Card;
        // The soft part is worked out on a coarse grid and spread over the picture, so a window can be resized without a wait.
        int cell = small ? 3 : 6;
        int gw = w / cell + 2, gh = h / cell + 2;
        var grid = new float[gw * gh * 3];
        float land = view <= View.Shore ? Math.Min(104 * u, h * .2f) : view == View.Quiet ? Math.Min(34 * u, h * .06f) : 0, horizon = h - land;
        Parallel.For(0, gh, j => Air(grid.AsSpan(j * gw * 3, gw * 3), j * cell, cell, w, horizon, u, view));
        var c = new Canvas(w, h);
        Parallel.For(0, h, y => Spread(c.Row(y), grid, gw, y, cell));
        using (var g = Graphics.FromImage(c.Image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Silk(g, w, horizon, u, small, view is View.Quiet or View.Still);
            if (small)
            {
                // Nothing is written beside the name of the item, so that is where they rise.
                foreach (var (x, y, r) in new[] { (26f, 118f, 9f), (50f, 90f, 4.5f), (15f, 84f, 3.6f), (-30f, 108f, 13f), (-60f, 78f, 5.5f) })
                    if (view == View.Card && y * u < h - 30 * u) Bubble(g, x < 0 ? w + x * u : x * u, y * u, r * u, .85f);
                Lip(g, w, h, u);
            }
            else if (view != View.Meadow)
            {
                if (view == View.Shore) Land(g, w, h, horizon, u); else if (view == View.Quiet) Grass(g, w, h, horizon, u);
                // Only the free edge beside the text has room for them.
                float free = Math.Max(0, (w / u - 1112) / 2 + 16);
                foreach (var (x, y, r) in new[] { (.42f, .62f, .36f), (.70f, .45f, .13f), (.30f, .33f, .10f), (-.46f, .52f, .40f), (-.72f, .70f, .16f), (-.28f, .38f, .11f) })
                    if (free > 20 && view != View.Still) Bubble(g, x < 0 ? w + x * free * u : x * free * u, horizon * y, Math.Min(26, r * free) * u, 1);
            }
            else
            {
                Land(g, w, h, horizon, u);
                foreach (var (x, y, r) in new[] { (38f, .70f, 21f), (88f, .84f, 10f), (24f, .37f, 7f), (118f, .74f, 5f), (30f, .53f, 4.5f), (-48f, .66f, 27f), (-104f, .82f, 12f), (-28f, .83f, 8.5f), (-30f, .33f, 6f), (-24f, .50f, 5f) })
                    if (Math.Abs(x) < w / u * .105f) Bubble(g, x < 0 ? w + x * u : x * u, horizon * y, r * u, 1);
            }
        }
        return c;
    }

    // One line of the grid: the sky, the curtains of light and a few lamps far out of focus.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Air(Span<float> row, int py, int cell, int w, float horizon, float u, View view)
    {
        bool small = view >= View.Card;
        var stops = small ? deep : view >= View.Quiet ? calm : sky;
        float s = Math.Clamp(py / Math.Max(1, horizon), 0, 1), power1 = view is View.Quiet or View.Still ? .55f : 1;
        if (view <= View.Shore)
        {
            float up = (horizon - py) / u, rest = horizon - Band * u;
            s = up < Band ? Math.Min(1, 1 - (1 - Brim) * up / Band) : Brim * py / Math.Max(1, rest);
        }
        int k = 1; while (k < stops.Length - 1 && s > stops[k].At) k++;
        var (a, b) = (stops[k - 1], stops[k]);
        float t = Step(0, 1, (s - a.At) / (b.At - a.At));
        float sr = a.R + (b.R - a.R) * t, sg = a.G + (b.G - a.G) * t, sb = a.B + (b.B - a.B) * t;
        // On a wide page the light ends in a soft bend and not along a straight line. It only ever ends further out than the text needs.
        float bendL = view <= View.Shore ? .055f + .055f * MathF.Sin(s * 6.1f + .4f) : 0, bendR = view <= View.Shore ? .055f + .055f * MathF.Sin(s * 5.3f + 2.1f) : 0;
        for (int i = 0; i < row.Length / 3; i++)
        {
            float px = i * cell, x = px / w, off = Math.Abs(x * 2 - 1), side = Step(small ? .42f : .30f, 1, off);
            // Where text can stand the light of the sky is held back, toward the edges it is free.
            float free = Step(view is View.Quiet or View.Still or View.Plain ? .86f : small ? .58f : .71f + (x < .5f ? bendL : bendR), view >= View.Quiet ? 1.1f : small ? .94f : 1.14f, off), most = 88 + 249 * free;
            // The air is clearer above the middle and deeper at its edges.
            float r = sr, g = sg, bl = sb, dim = 1 - .10f * side * (1 - s);
            r *= dim; g *= dim; bl *= dim;
            foreach (ref readonly var c in curtains.AsSpan())
            {
                float turn = x * MathF.Tau * c.Turns + c.Phase;
                float line = c.At + c.Wave * MathF.Sin(turn) + c.Wave * .4f * MathF.Sin(turn * 2.3f + c.Phase), d = (line - s) / c.Long;
                float f = d > 0 ? MathF.Exp(-d * 2.6f) * (1 - MathF.Exp(-d * 9)) * 1.5f : 0;
                if (f < .004f) continue;
                // Thin rays stand in the curtain.
                float ray = .82f + .18f * MathF.Sin(px / u * .052f + 2.6f * MathF.Sin(px / u * .013f + c.Phase));
                f *= ray * c.Power * power1 * (small ? .10f + .62f * side : .16f + .84f * side);
                r += c.R * f; g += c.G * f; bl += c.B * f;
            }
            if (!small)
            {
                // The sun stands low behind the dock.
                float dx = (px - w * .5f) / (w * .46f), dy = (s - 1.02f) / .10f, sun = view is View.Quiet or View.Still ? 0 : MathF.Exp(-(dx * dx + dy * dy) * 1.7f);
                r += 74 * sun; g += 66 * sun; bl += 40 * sun;
                foreach (var (lx, ly, lr, power) in lamps)
                {
                    float near = Math.Min(u, w / 1000f), cx = lx < 0 ? w + lx * near : lx * near, ex = (px - cx) / (lr * u), ey = (py - ly * horizon) / (lr * u), q = ex * ex + ey * ey;
                    if (q >= 1.1f) continue;
                    float f = power * power1 * Step(1.1f, .82f, q) * (.7f + .3f * q);
                    r += 120 * f; g += 235 * f; bl += 235 * f;
                }
            }
            if (s < Brim || view >= View.Quiet)
            {
                // All three channels give way together, so the light only gets weaker and keeps its color.
                float br = sr * dim, bg = sg * dim, bb = sb * dim, add = g - bg, room = Math.Max(3, most - bg), q = add / room;
                if (q > .05f) { float keep = 1 / MathF.Cbrt(1 + q * q * q); r = br + (r - br) * keep; g = bg + add * keep; bl = bb + (bl - bb) * keep; }
            }
            row[i * 3] = r; row[i * 3 + 1] = g; row[i * 3 + 2] = bl;
        }
    }
    static readonly (float X, float Y, float R, float Power)[] lamps =
        [(70, .20f, 46, .10f), (18, .50f, 58, .10f), (132, .52f, 34, .08f), (-62, .20f, 40, .10f), (-20, .40f, 62, .10f), (-150, .44f, 36, .07f), (-108, .60f, 52, .09f), (100, .72f, 40, .09f)];

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Spread(Span<uint> row, float[] grid, int gw, int y, int cell)
    {
        int j = y / cell; float fy = (y - j * cell) / (float)cell;
        int a = j * gw * 3, b = a + gw * 3;
        uint seed = Seed(y);
        for (int x = 0, i = 0; x < row.Length; i++)
        {
            int at = i * 3;
            float r0 = grid[a + at] + (grid[b + at] - grid[a + at]) * fy, r1 = grid[a + at + 3] + (grid[b + at + 3] - grid[a + at + 3]) * fy;
            float g0 = grid[a + at + 1] + (grid[b + at + 1] - grid[a + at + 1]) * fy, g1 = grid[a + at + 4] + (grid[b + at + 4] - grid[a + at + 4]) * fy;
            float b0 = grid[a + at + 2] + (grid[b + at + 2] - grid[a + at + 2]) * fy, b1 = grid[a + at + 5] + (grid[b + at + 5] - grid[a + at + 5]) * fy;
            for (int n = 0; n < cell && x < row.Length; n++, x++)
            {
                float f = n / (float)cell, d = Noise(ref seed);
                row[x] = 0xFF000000 | (uint)Math.Min(255, r0 + (r1 - r0) * f + d) << 16 | (uint)Math.Min(255, g0 + (g1 - g0) * f + d) << 8 | (uint)Math.Min(255, b0 + (b1 - b0) * f + d);
            }
        }
    }

    // Two sheets of light drawn across the sky, almost nothing in the middle.
    static void Silk(Graphics g, int w, float horizon, float u, bool small, bool calmly)
    {
        void Sheet(float y0, float y1, float bend, float thick, int alpha)
        {
            float a = horizon * y0, b = horizon * y1, d = horizon * bend, t = horizon * thick;
            using var path = new GraphicsPath();
            path.AddBezier(-4, a, w * .32f, a + d, w * .62f, b - d, w + 4, b);
            path.AddBezier(w + 4, b + t * .35f, w * .66f, b - d + t * 1.5f, w * .30f, a + d + t * .9f, -4, a + t);
            path.CloseFigure();
            if (calmly) alpha = alpha * 3 / 5;
            using var brush = new LinearGradientBrush(new RectangleF(-5, 0, w + 10, 1), Color.Empty, Color.Empty, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = [Color.FromArgb(alpha, 190, 245, 255), Color.FromArgb(alpha / 9, 190, 245, 255), Color.FromArgb(alpha / 9, 190, 245, 255), Color.FromArgb(alpha, 200, 250, 255)],
                    Positions = [0, .22f, .78f, 1]
                }
            };
            g.FillPath(brush, path);
        }
        if (small) { Sheet(1.02f, .50f, -.22f, .20f, 34); Sheet(.86f, .78f, .16f, .10f, 26); return; }
        Sheet(.86f, .42f, -.20f, .16f, 34); Sheet(.70f, .74f, .16f, .07f, 26);
    }

    // The lower edge of the card catches the light of the horizon, the upper one that of a window.
    static void Lip(Graphics g, int w, int h, float u)
    {
        var low = new RectangleF(-w * .1f, h - 17 * u, w * 1.2f, 34 * u);
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(low);
            using var glow = new PathGradientBrush(path) { CenterColor = Color.FromArgb(150, 130, 240, 255), SurroundColors = [Color.FromArgb(0, 90, 220, 255)] };
            g.FillPath(glow, path);
        }
        // The curved reflection every pane of that time had.
        using var shine = new GraphicsPath();
        shine.AddLine(0, 0, w, 0); shine.AddLine(w, 0, w, 20 * u); shine.AddBezier(w, 20 * u, w * .66f, 34 * u, w * .34f, 34 * u, 0, 46 * u); shine.CloseFigure();
        using var ink = new LinearGradientBrush(new RectangleF(0, -1, w, 48 * u), Sky(66), Sky(16), 90f);
        g.FillPath(ink, shine);
    }
    // A low meadow at the lower edge, in the shade.
    static void Grass(Graphics g, int w, int h, float y, float u)
    {
        using var path = new GraphicsPath();
        float left = y + 6 * u, right = y + 2 * u;
        path.AddBezier(-2, left, w * .25f, y - 5 * u, w * .55f, y + 22 * u, w + 2, right);
        using (var crest = (GraphicsPath)path.Clone())
        {
            path.AddLine(w + 2, right, w + 2, h + 2); path.AddLine(w + 2, h + 2, -2, h + 2); path.CloseFigure();
            using (var brush = new LinearGradientBrush(new RectangleF(0, y - 6 * u, w, h - y + 8 * u), Color.FromArgb(20, 98, 78), Color.FromArgb(6, 64, 72), 90f)) g.FillPath(brush, path);
            using var rim = new Pen(Color.FromArgb(84, 150, 240, 170), 1.2f * u);
            g.DrawPath(rim, crest);
        }
        uint seed = 4711;
        for (int i = 0; i < (int)(w / u / 4); i++)
        {
            float x = Noise(ref seed) * w, t = x / w, v = 1 - t, foot = v * v * v * left + 3 * v * v * t * (y - 5 * u) + 3 * v * t * t * (y + 22 * u) + t * t * t * right + Noise(ref seed) * 14 * u, tall = (3 + 7 * Noise(ref seed)) * u, lean = (Noise(ref seed) - .45f) * 6 * u;
            using var pen = new Pen(Color.FromArgb(46, 130, 226, 130), Math.Max(1, u)) { EndCap = LineCap.Round };
            g.DrawBezier(pen, x, foot + 1, x + lean * .1f, foot - tall * .5f, x + lean * .5f, foot - tall * .8f, x + lean, foot - tall);
        }
    }

    // Water in the middle, a hill on each side and grass in front.
    static void Land(Graphics g, int w, int h, float y, float u)
    {
        float deepest = h - y;
        using (var water = new LinearGradientBrush(new RectangleF(0, y - 1, w, deepest + 2), Color.FromArgb(196, 246, 248), Color.FromArgb(14, 104, 170), 90f)
            { InterpolationColors = new ColorBlend { Colors = [Color.FromArgb(206, 249, 249), Color.FromArgb(86, 200, 226), Color.FromArgb(24, 136, 196), Color.FromArgb(12, 98, 166)], Positions = [0, .16f, .52f, 1] } })
            g.FillRectangle(water, 0, y, w, deepest + 1);
        uint seed = 90210;
        // Light broken by small waves, longer the closer it is.
        for (int i = 0; i < 46; i++)
        {
            float far = Noise(ref seed), py = y + deepest * (.03f + .55f * far * far), spread = w * (.10f + .30f * far), px = w * .5f + (Noise(ref seed) * 2 - 1) * spread, wide = (10 + 54 * far) * u;
            using var glint = new SolidBrush(Color.FromArgb((int)(120 * (1 - far * .62f)), 255, 255, 255));
            g.FillEllipse(glint, px - wide / 2, py, wide, Math.Max(1, (.8f + 1.5f * far) * u));
        }
        void Hill(float left, float right, float bend, Color top, Color low, Color rim)
        {
            using var path = new GraphicsPath();
            path.AddBezier(-2, left, w * .16f, left - bend, w * .30f, h - 26 * u, w * .47f, h - 14 * u);
            path.AddBezier(w * .47f, h - 14 * u, w * .66f, h - 26 * u, w * .82f, right - bend, w + 2, right);
            using var crest = (GraphicsPath)path.Clone();
            path.AddLine(w + 2, right, w + 2, h + 2); path.AddLine(w + 2, h + 2, -2, h + 2); path.CloseFigure();
            float high = Math.Min(left, right) - bend;
            using var brush = new LinearGradientBrush(new RectangleF(0, high, w, h - high + 3), top, low, 90f);
            g.FillPath(brush, path);
            using var pen = new Pen(rim, 1.4f * u);
            g.DrawPath(pen, crest);
        }
        // The hills behind lie in the haze over the water.
        void Far(float x0, float x1, float top, Color ink)
        {
            using var path = new GraphicsPath();
            path.AddBezier(x0, y + 2 * u, x0 + (x1 - x0) * .3f, y - top * 1.2f, x0 + (x1 - x0) * .62f, y - top, x1, y + 2 * u); path.CloseFigure();
            using var brush = new LinearGradientBrush(new RectangleF(0, y - top * 1.2f, w, top * 1.2f + 4 * u), ink, Color.FromArgb(150, 170, 236, 232), 90f);
            g.FillPath(brush, path);
        }
        Far(-w * .10f, w * .33f, 30 * u, Color.FromArgb(235, 66, 168, 170)); Far(w * .64f, w * 1.12f, 36 * u, Color.FromArgb(235, 58, 160, 168));
        Hill(y + 16 * u, y + 8 * u, 13 * u, Color.FromArgb(150, 220, 74), Color.FromArgb(30, 128, 66), Color.FromArgb(120, 232, 255, 170));
        float nearLeft = y + deepest * .50f, nearRight = y + deepest * .42f;
        Hill(nearLeft, nearRight, 8 * u, Color.FromArgb(186, 236, 84), Color.FromArgb(24, 116, 52), Color.FromArgb(150, 244, 255, 190));
        // Blades on the front crest. They are fixed numbers, so the meadow is the same meadow every time.
        float Crest(float x)
        {
            float t = x < w * .47f ? x / (w * .47f) : (x - w * .47f) / (w * .53f), v = 1 - t, low = h - 14 * u, foot = h - 26 * u;
            return x < w * .47f ? v * v * v * nearLeft + 3 * v * v * t * (nearLeft - 8 * u) + 3 * v * t * t * foot + t * t * t * low
                : v * v * v * low + 3 * v * v * t * foot + 3 * v * t * t * (nearRight - 8 * u) + t * t * t * nearRight;
        }
        int blades = (int)(w / u / 3.1f);
        for (int i = 0; i < blades; i++)
        {
            float x = Noise(ref seed) * w, side = Math.Abs(x / w * 2 - 1);
            if (Noise(ref seed) > .15f + side) continue;
            float down = Noise(ref seed), long_ = (4 + 9 * Noise(ref seed)) * u * (.5f + .5f * side), lean = (Noise(ref seed) - .45f) * 7 * u, foot = Crest(x) + down * 24 * u;
            using var pen = new Pen(down < .35f ? Color.FromArgb(200, 196, 242, 96) : Color.FromArgb(120, 214, 250, 130), Math.Max(1, 1.1f * u)) { EndCap = LineCap.Round };
            g.DrawBezier(pen, x, foot + 1, x + lean * .1f, foot - long_ * .5f, x + lean * .5f, foot - long_ * .8f, x + lean, foot - long_);
        }
    }

    /// <summary>A soap bubble: almost clear in the middle, bright at the rim, with the window in its upper left.</summary>
    internal static void Bubble(Graphics g, float x, float y, float r, float strength)
    {
        Color White(float a) => Color.FromArgb((int)Math.Clamp(a * strength, 0, 255), 255, 255, 255);
        var box = new RectangleF(x - r, y - r, 2 * r, 2 * r);
        using (var ball = new GraphicsPath())
        {
            ball.AddEllipse(box);
            using var skin = new PathGradientBrush(ball)
            {
                CenterPoint = new(x, y),
                InterpolationColors = new ColorBlend { Colors = [Color.FromArgb((int)(150 * strength), 214, 250, 255), Color.FromArgb((int)(62 * strength), 150, 228, 255), White(14), White(6)], Positions = [0, .16f, .46f, 1] }
            };
            g.FillPath(skin, ball);
            using var rim = new Pen(White(118), Math.Max(.7f, r * .035f));
            g.DrawEllipse(rim, box);
        }
        if (r < 4) return;
        var inner = RectangleF.Inflate(box, -r * .11f, -r * .11f);
        void Arc(Color ink, float from, float sweep, float wide) { using var pen = new Pen(ink, Math.Max(.8f, r * wide)) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawArc(pen, inner, from, sweep); }
        Arc(Color.FromArgb((int)(70 * strength), 255, 178, 236), 150, 46, .07f); Arc(Color.FromArgb((int)(74 * strength), 196, 255, 160), 276, 48, .07f);
        Arc(White(130), 28, 46, .07f);
        var saved = g.Save();
        g.TranslateTransform(x - r * .38f, y - r * .45f); g.RotateTransform(-38);
        var pane = new RectangleF(-r * .34f, -r * .17f, r * .68f, r * .34f);
        using (var shine = new LinearGradientBrush(RectangleF.Inflate(pane, 1, 1), White(236), White(60), 90f)) g.FillEllipse(shine, pane);
        g.Restore(saved);
    }

    // ---- Glass -----------------------------------------------------------------------------------------------------

    static readonly Color navy = Color.FromArgb(4, 34, 82);
    // Reflections of the sky are a little blue, pure white would turn the panes gray.
    static Color Sky(float a) => Color.FromArgb((int)Math.Clamp(a, 0, 255), 150, 222, 255);
    static Color Lit(float a) => Color.FromArgb((int)Math.Clamp(a, 0, 255), 255, 255, 255);
    static LinearGradientBrush Down(RectangleF r, Color[] colors, float[] at)
    {
        var brush = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.Empty, Color.Empty, 90f);
        brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = at };
        return brush;
    }
    static void Rims(Graphics g, RectangleF r, float radius, float u, float strength, float light)
    {
        using (var outer = Round(r, radius))
        using (var pen = new Pen(Color.FromArgb((int)(120 * strength), navy), Math.Max(1, u))) g.DrawPath(pen, outer);
        var inside = RectangleF.Inflate(r, -Math.Max(1, u), -Math.Max(1, u));
        if (inside.Width < 3 || inside.Height < 3) return;
        using var inner = Round(inside, Math.Max(1, radius - u));
        using var ink = new LinearGradientBrush(RectangleF.Inflate(inside, 1, 1), Lit((150 + 60 * light) * strength), Lit((46 + 40 * light) * strength), 90f);
        using var line = new Pen(ink, Math.Max(1, u * .9f));
        g.DrawPath(line, inner);
    }

    /// <summary>A quiet button. Dark glass with the light of a window on its upper half; a pointer lights it from below.</summary>
    internal static void Glass(Graphics g, RectangleF r, float radius, float u, float light = 0, float press = 0, float show = 1, Color? tint = null)
    {
        if (show <= .01f || r.Width < 2 || r.Height < 2) return;
        var ground = tint is Color t ? Obsidian.Mix(Color.FromArgb(10, 92, 160), t, .22f) : Color.FromArgb(8, 62, 124);
        using (var shape = Round(r, radius))
        {
            using (var body = new SolidBrush(Color.FromArgb((int)((132 + 24 * press) * show), ground))) g.FillPath(body, shape);
            float top = (74 + 22 * light - 40 * press) * show, mid = (30 + 16 * light - 16 * press) * show;
            using var gloss = Down(r, [Lit(top), Lit(mid), Color.FromArgb((int)(6 * show), 160, 235, 255), Color.FromArgb((int)((36 + 92 * light) * show), 150, 236, 255)], [0, .49f, .51f, 1]);
            g.FillPath(gloss, shape);
        }
        Rims(g, r, radius, u, show, light);
    }

    /// <summary>The main button: colored glass, dark letters.</summary>
    internal static void Jelly(Graphics g, RectangleF r, float radius, float u, Color ink, float light = 0, float press = 0, float show = 1)
    {
        if (r.Width < 2 || r.Height < 2) return;
        Color A(Color c) => Color.FromArgb((int)(255 * show), Obsidian.Mix(c, navy, .16f * press));
        // A soft shadow lifts it off the sky.
        for (int i = 3; i > 0; i--)
            using (var shade = Round(new RectangleF(r.X - i * .6f * u, r.Y + i * .7f * u, r.Width + i * 1.2f * u, r.Height + i * .5f * u), radius + i * .6f * u))
            using (var dark = new SolidBrush(Color.FromArgb((int)(20 * show * (1 - press)), navy))) g.FillPath(dark, shade);
        using (var shape = Round(r, radius))
        using (var body = Down(r, [A(Obsidian.Mix(ink, Color.White, .72f)), A(Obsidian.Mix(ink, Color.White, .30f + .2f * light)), A(Obsidian.Mix(ink, navy, .10f - .08f * light)), A(Obsidian.Mix(ink, Color.White, .34f + .3f * light))], [0, .49f, .51f, 1]))
            g.FillPath(body, shape);
        using (var outer = Round(r, radius))
        using (var pen = new Pen(Color.FromArgb((int)(170 * show), Obsidian.Mix(ink, navy, .62f)), Math.Max(1, u))) g.DrawPath(pen, outer);
        var inside = RectangleF.Inflate(r, -Math.Max(1, u), -Math.Max(1, u));
        if (inside.Width < 3 || inside.Height < 3) return;
        using var inner = Round(inside, Math.Max(1, radius - u));
        using var rim = new Pen(Lit(150 * show), Math.Max(1, u * .9f));
        g.DrawPath(rim, inner);
    }

    /// <summary>A pane that holds text. It darkens the sky behind it, so the words stay easy to read.</summary>
    internal static void Pane(Graphics g, RectangleF r, float radius, float u, Color? edge = null)
    {
        for (int i = 4; i > 0; i--)
            using (var shade = Round(new RectangleF(r.X - i * u, r.Y - i * .3f * u, r.Width + 2 * i * u, r.Height + i * 1.6f * u), radius + i * u))
            using (var pen = new Pen(Color.FromArgb(9, 2, 22, 58), 2 * u)) g.DrawPath(pen, shade);
        using (var shape = Round(r, radius))
        {
            using (var body = Down(r, [Color.FromArgb(150, 6, 48, 106), Color.FromArgb(172, 5, 44, 102)], [0, 1])) g.FillPath(body, shape);
            float lip = Math.Clamp(34 * u / r.Height, .02f, .5f);
            using var gloss = Down(r, [Sky(62), Sky(12), Sky(0), Sky(24)], [0, lip, Math.Min(.96f, lip + .12f), 1]);
            g.FillPath(gloss, shape);
        }
        using (var outer = Round(r, radius))
        using (var pen = new Pen(edge is Color ink ? Color.FromArgb(210, ink) : Color.FromArgb(96, navy), Math.Max(1, u))) g.DrawPath(pen, outer);
        var inside = RectangleF.Inflate(r, -Math.Max(1, u), -Math.Max(1, u));
        if (inside.Width < 3 || inside.Height < 3) return;
        using var inner = Round(inside, Math.Max(1, radius - u));
        using var light = new LinearGradientBrush(RectangleF.Inflate(inside, 1, 1), Lit(132), Lit(34), 90f);
        using var line = new Pen(light, Math.Max(1, u * .9f));
        g.DrawPath(line, inner);
    }

    /// <summary>The bar that holds choices: a groove in the glass, darker above and lighter below.</summary>
    internal static void Groove(Graphics g, RectangleF r, float radius, float u, float show = 1)
    {
        using (var shape = Round(r, radius))
        using (var body = Down(r, [Color.FromArgb((int)(178 * show), 3, 34, 84), Color.FromArgb((int)(128 * show), 8, 60, 122)], [0, 1])) g.FillPath(body, shape);
        using var edge = Round(r, radius);
        using var ink = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb((int)(120 * show), navy), Lit(112 * show), 90f);
        using var pen = new Pen(ink, Math.Max(1, u));
        g.DrawPath(pen, edge);
    }

    /// <summary>A flat well for typed text. Its middle has exactly the color of the text box that stands in it.</summary>
    internal static void Well(Graphics g, RectangleF r, float radius, float u, bool focused)
    {
        using var shape = Round(r, radius);
        using (var body = new SolidBrush(Obsidian.Surface)) g.FillPath(body, shape);
        using var ink = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), focused ? Gold : Color.FromArgb(3, 34, 84), focused ? Gold : Color.FromArgb(118, 188, 228), 90f);
        using var pen = new Pen(ink, focused ? 1.6f * u : Math.Max(1, u));
        g.DrawPath(pen, shape);
    }

    /// <summary>The shelf of the dock. The meadow shines through it.</summary>
    internal static void Shelf(Graphics g, RectangleF r, float radius)
    {
        for (int i = 5; i > 0; i--)
            using (var shade = Round(new RectangleF(r.X - i, r.Y - i * .2f, r.Width + 2 * i, r.Height + i * 1.5f), radius + i))
            using (var pen = new Pen(Color.FromArgb(10, 2, 30, 60), 2)) g.DrawPath(pen, shade);
        using (var shape = Round(r, radius))
        {
            using (var body = new SolidBrush(Color.FromArgb(104, 4, 92, 158))) g.FillPath(body, shape);
            using var gloss = Down(r, [Lit(96), Lit(34), Lit(8), Color.FromArgb(84, 150, 240, 255)], [0, .40f, .42f, 1]);
            g.FillPath(gloss, shape);
        }
        using (var outer = Round(r, radius)) using (var pen = new Pen(Color.FromArgb(120, navy), 1)) g.DrawPath(pen, outer);
        var inside = RectangleF.Inflate(r, -1, -1);
        using var inner = Round(inside, radius - 1);
        using var ink = new LinearGradientBrush(RectangleF.Inflate(inside, 1, 1), Lit(214), Lit(70), 90f);
        using var line = new Pen(ink, 1);
        g.DrawPath(line, inner);
    }

    /// <summary>One tile on the shelf, a drop of colored glass. Near is the pointer, chosen the slot the page is about.</summary>
    internal static void Drop(Graphics g, RectangleF r, float near, float chosen, Color tone, bool worn)
    {
        float radius = r.Width * .27f, faint = worn || chosen > .5f ? 1 : .72f;
        Color Mixed(int red, int green, int blue, float t) => Obsidian.Mix(Obsidian.Mix(Color.FromArgb(red, green, blue), Color.White, .12f * near), tone, t * chosen);
        Color A(Color c) => Color.FromArgb((int)(255 * faint), c);
        using (var shape = Round(r, radius))
        {
            using (var body = Down(r, [A(Mixed(58, 158, 226, .46f)), A(Mixed(20, 104, 184, .30f)), A(Mixed(10, 78, 156, .26f)), A(Mixed(44, 164, 224, .50f))], [0, .46f, .60f, 1])) g.FillPath(body, shape);
            // The reflection of the sky ends in a curve, like on the round icons of that time.
            var saved = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            var arc = new RectangleF(r.X - r.Width * .30f, r.Y - r.Height * .62f, r.Width * 1.6f, r.Height * 1.12f);
            using (var shine = new LinearGradientBrush(new RectangleF(arc.X, r.Y - 1, arc.Width, arc.Bottom - r.Y + 2), Lit(150 + 50 * near), Lit(26 + 16 * near), 90f)) g.FillEllipse(shine, arc);
            g.Restore(saved);
        }
        using (var outer = Round(r, radius))
        using (var pen = new Pen(chosen > .02f ? Obsidian.Mix(Color.FromArgb(150, navy), tone, chosen) : Color.FromArgb(150, navy), 1 + 1.2f * chosen)) g.DrawPath(pen, outer);
        var inside = RectangleF.Inflate(r, -1 - .6f * chosen, -1 - .6f * chosen);
        using var inner = Round(inside, Math.Max(1, radius - 1));
        using var ink = new LinearGradientBrush(RectangleF.Inflate(inside, 1, 1), Lit(205), Lit(66 + 60 * near), 90f);
        using var line = new Pen(ink, 1);
        g.DrawPath(line, inner);
    }

    /// <summary>A verdict in the letters of the time: lighter above, its own color below, on a soft shadow.</summary>
    internal static void Lettering(Graphics g, string text, Font face, RectangleF box, Color ink, float u)
    {
        using var path = new GraphicsPath();
        using var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
        path.AddString(text, face.FontFamily, (int)face.Style, face.Size, PointF.Empty, format);
        if (path.PointCount == 0) return;
        float line = face.FontFamily.GetLineSpacing(face.Style) * face.Size / face.FontFamily.GetEmHeight(face.Style);
        var full = path.GetBounds();
        using var place = new Matrix();
        // A name that is too long gives way a little instead of losing its end.
        float fit = Math.Min(1, box.Width / Math.Max(1, full.Width));
        float rise = face.Size * .07f, top0 = box.Y + (box.Height - line * fit) / 2 - rise;
        place.Translate(box.X + (box.Width - full.Width * fit) / 2 - full.X * fit, top0); place.Scale(fit, fit);
        path.Transform(place);
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var shade = (GraphicsPath)path.Clone())
        {
            using var down = new Matrix(); down.Translate(0, 1.6f * u); shade.Transform(down);
            for (int i = 3; i > 0; i--) { using var soft = new Pen(Color.FromArgb(17, 2, 26, 70), i * 1.8f * u) { LineJoin = LineJoin.Round }; g.DrawPath(soft, shade); }
            using var dark = new SolidBrush(Color.FromArgb(70, 2, 26, 70)); g.FillPath(dark, shade);
        }
        float cap = face.Size * .72f * fit, top = top0 + face.FontFamily.GetCellAscent(face.Style) * face.Size * fit / face.FontFamily.GetEmHeight(face.Style) - cap;
        using (var fill = Down(new RectangleF(box.X, top, box.Width, cap * 1.3f), [Obsidian.Mix(ink, Color.White, .78f), Obsidian.Mix(ink, Color.White, .30f), ink, Obsidian.Mix(ink, Color.White, .12f)], [0, .42f, .56f, 1])) g.FillPath(fill, path);
        g.Restore(saved);
    }

    /// <summary>The round white knob of a switch, with a little sky on it.</summary>
    internal static void Knob(Graphics g, RectangleF r, float u, bool enabled)
    {
        using var shape = Round(r, r.Height / 2);
        Color A(int red, int green, int blue) => Color.FromArgb(enabled ? 255 : 150, red, green, blue);
        using (var body = Down(r, [A(255, 255, 255), A(238, 248, 253), A(204, 226, 240), A(246, 252, 255)], [0, .48f, .52f, 1])) g.FillPath(body, shape);
        using var pen = new Pen(Color.FromArgb(120, 6, 60, 110), Math.Max(.8f, .8f * u));
        g.DrawPath(pen, shape);
    }
}
