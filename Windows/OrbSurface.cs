using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using static Lens.Theme;

namespace Lens;

// The surfaces of the orb look: dark plates in thin frames of old gold. Corners are cut inward, nothing is a pill.
internal static partial class Orb
{
    /// <summary>A plate with small round bites out of its corners.</summary>
    internal static GraphicsPath Notch(RectangleF r, float cut)
    {
        var path = new GraphicsPath();
        cut = Math.Min(cut, Math.Min(r.Width, r.Height) / 2 - .5f);
        if (cut < 1) { path.AddRectangle(r); return path; }
        float d = cut * 2;
        path.AddArc(r.Right - cut, r.Top - cut, d, d, 180, -90);
        path.AddArc(r.Right - cut, r.Bottom - cut, d, d, 270, -90);
        path.AddArc(r.Left - cut, r.Bottom - cut, d, d, 0, -90);
        path.AddArc(r.Left - cut, r.Top - cut, d, d, 90, -90);
        path.CloseFigure();
        return path;
    }
    /// <summary>The corner every rounded shape gets here. Circles and thin bars stay round.</summary>
    internal static GraphicsPath? Shape(RectangleF r, float radius)
    {
        if (radius < 2 || r.Height < 13 || r.Width < 13) return null;
        float half = Math.Min(r.Width, r.Height) / 2;
        if (radius >= half - 1 && Math.Abs(r.Width - r.Height) < 3) return null;
        return Notch(r, Math.Clamp(Math.Min(radius, half) * .34f, 2.5f, half));
    }

    static Color Fade(Color c, float a) => Color.FromArgb((int)Math.Clamp(a, 0, 255), c);
    static LinearGradientBrush Down(RectangleF r, Color top, Color bottom) => new(new RectangleF(r.X - 1, r.Y - 1, Math.Max(1, r.Width) + 2, Math.Max(1, r.Height) + 2), top, bottom, 90f);
    // A frame of metal. The light falls from the upper left, so the right side is the darker one.
    static void Frame(Graphics g, GraphicsPath shape, RectangleF r, float u, float bright, float show, float wide = 1)
    {
        using var metal = new LinearGradientBrush(new RectangleF(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4), Color.Black, Color.Black, 62f)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Fade(Gilt.At(.60f + .32f * bright), 255 * show), Fade(Gilt.At(.42f + .30f * bright), 235 * show), Fade(Bronze.At(.42f + .30f * bright), 220 * show), Fade(Gilt.At(.50f + .30f * bright), 240 * show)],
                Positions = [0, .3f, .72f, 1]
            }
        };
        using var pen = new Pen(metal, Math.Max(1, wide * u));
        g.DrawPath(pen, shape);
    }
    static void Glow(Graphics g, GraphicsPath clip, float cx, float cy, float rx, float ry, Color ink, float a)
    {
        if (a < 1 || rx < 1 || ry < 1) return;
        var state = g.Save(); g.SetClip(clip, CombineMode.Intersect);
        Light(g, cx, cy, rx, ry, ink, a);
        g.Restore(state);
    }
    /// <summary>A soft light without an edge.</summary>
    internal static void Light(Graphics g, float cx, float cy, float rx, float ry, Color ink, float a)
    {
        if (a < 1 || rx < 1 || ry < 1) return;
        if (Straight(g) is { } canvas) { g.Flush(FlushIntention.Sync); Shine(canvas, cx, cy, rx, ry, ink, a); return; }
        using var round = new GraphicsPath(); round.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        using var brush = new PathGradientBrush(round) { CenterPoint = new(cx, cy) };
        brush.InterpolationColors = new ColorBlend
        {
            Colors = [Fade(ink, 0), Fade(ink, a * .07f), Fade(ink, a * .25f), Fade(ink, a * .56f), Fade(ink, a)],
            Positions = [0, .25f, .5f, .75f, 1]
        };
        g.FillPath(brush, round);
    }
    internal static void Lozenge(Graphics g, float cx, float cy, float w, float h, Color ink)
    {
        using var brush = new SolidBrush(ink);
        g.FillPolygon(brush, (PointF[])[new(cx - w, cy), new(cx, cy - h), new(cx + w, cy), new(cx, cy + h)]);
    }

    /// <summary>A button that waits. Light comes up from below when the pointer is near, a press puts it out.</summary>
    internal static void Plate(Graphics g, RectangleF r, float radius, float u, float light = 0, float press = 0, float show = 1, Color? tint = null)
    {
        if (show <= .01f || r.Width < 3 || r.Height < 3) return;
        using var shape = Notch(r, Math.Clamp(Math.Min(radius, r.Height / 2) * .34f, 2.5f * u, 9 * u));
        float k = 1 - .35f * press;
        using (var body = Down(r, Fade(Warm((int)(30 * k + 12 * light), (int)(25 * k + 9 * light), (int)(18 * k + 5 * light)), 238 * show), Fade(Warm((int)(12 * k), (int)(10 * k), (int)(8 * k)), 238 * show))) g.FillPath(body, shape);
        var ink = tint ?? Gold;
        Glow(g, shape, r.X + r.Width / 2, r.Bottom + r.Height * .15f, r.Width * .56f, r.Height * .95f, ink, ((tint == null ? 0 : 44) + 74 * light - 40 * press) * show);
        Frame(g, shape, r, u, (tint == null ? .12f : .55f) + .55f * light - .2f * press, show * (.62f + .38f * Math.Max(light, tint == null ? 0 : 1)));
    }

    /// <summary>The mark of the keyboard: one line of gold on the edge of the plate it stands on.</summary>
    internal static void Ring(Graphics g, RectangleF r, float radius, float u, Color? ink = null)
    {
        if (r.Width < 3 || r.Height < 3) return;
        using var shape = Notch(r, Math.Clamp(Math.Min(radius, r.Height / 2) * .34f, 2.5f * u, 9 * u));
        using var pen = new Pen(ink ?? Gold, Math.Max(1, 1.5f * u)); g.DrawPath(pen, shape);
    }

    /// <summary>The main button: a double frame with a stone on each side and a glow inside that never goes out.</summary>
    internal static void Seal(Graphics g, RectangleF r, float u, Color ink, float light = 0, float press = 0, float show = 1, bool ring = false)
    {
        if (r.Width < 6 || r.Height < 6) return;
        r = RectangleF.FromLTRB(r.Left + 4 * u, r.Top + .5f, r.Right - 4 * u, r.Bottom - .5f);
        float cut = Math.Min(7 * u, r.Height * .2f);
        using var shape = Notch(r, cut);
        using (var body = Down(r, Color.FromArgb((int)(255 * show), Obsidian.Mix(Warm(40, 32, 21), ink, .10f + .10f * light)), Color.FromArgb((int)(255 * show), Obsidian.Mix(Warm(14, 11, 8), ink, .10f * light)))) g.FillPath(body, shape);
        Glow(g, shape, r.X + r.Width / 2, r.Bottom + r.Height * .1f, r.Width * .60f, r.Height * 1.15f, ink, (96 + 84 * light - 60 * press) * show);
        Frame(g, shape, r, u, .62f + .38f * light, show, 1.25f);
        var inside = RectangleF.Inflate(r, -3.2f * u, -3.2f * u);
        if (inside.Height > 12 * u)
        {
            using var second = Notch(inside, cut * .75f);
            using var pen = new Pen(Fade(Gilt.At(.62f), (70 + 60 * light) * show), Math.Max(1, .8f * u)); g.DrawPath(pen, second);
        }
        // The frame is gold already, so the keyboard lights it up. The stones stay on top of the line.
        if (ring) { using var pen = new Pen(Obsidian.Ink, Math.Max(1, 1.5f * u)); g.DrawPath(pen, shape); }
        float cy = r.Y + r.Height / 2, s = Math.Min(4.6f * u, r.Height * .14f);
        foreach (float x in new[] { r.Left, r.Right })
        {
            Lozenge(g, x, cy, s, s * 1.5f, Fade(Color.Black, 255 * show)); Lozenge(g, x, cy, s * .82f, s * 1.24f, Fade(Gilt.At(.80f + .2f * light), 255 * show));
            Lozenge(g, x, cy, s * .42f, s * .66f, Fade(Obsidian.Mix(ink, Color.White, .25f + .6f * light), 255 * show));
        }
    }

    /// <summary>A quiet pane that holds a group of a page.</summary>
    internal static void Pane(Graphics g, RectangleF r, float radius, float u, Color? edge = null)
    {
        if (r.Width < 4 || r.Height < 4) return;
        using var shape = Notch(r, Math.Clamp(radius * .42f, 3 * u, 9 * u));
        using (var body = Down(r, Fade(Warm(26, 21, 15), 120), Fade(Warm(10, 8, 6), 120))) g.FillPath(body, shape);
        if (edge is Color ink) { using var pen = new Pen(Fade(ink, 150), Math.Max(1, u)); g.DrawPath(pen, shape); }
        else Frame(g, shape, r, u, .04f, .62f);
    }

    /// <summary>What a choice bar or a switch slides in.</summary>
    internal static void Groove(Graphics g, RectangleF r, float radius, float u, float show = 1, bool round = false)
    {
        if (r.Width < 3 || r.Height < 3) return;
        using var shape = round ? Plain(r, radius) : Notch(r, Math.Clamp(radius * .34f, 2.5f * u, 8 * u));
        using (var body = Down(r, Fade(Warm(4, 3, 2), 255 * show), Fade(Warm(17, 14, 10), 255 * show))) g.FillPath(body, shape);
        Frame(g, shape, r, u, 0, .60f * show);
    }
    static GraphicsPath Plain(RectangleF r, float radius)
    {
        var path = new GraphicsPath(); float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { path.AddRectangle(r); return path; }
        path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }

    /// <summary>A field that takes text.</summary>
    internal static void Field(Graphics g, RectangleF r, float u, bool focused)
    {
        using var shape = Notch(r, 4 * u);
        using (var body = new SolidBrush(Obsidian.Surface)) g.FillPath(body, shape);
        if (focused) for (int i = 3; i > 0; i--) { using var halo = new Pen(Fade(Gold, 18), i * 2 * u); g.DrawPath(halo, shape); }
        Frame(g, shape, r, u, focused ? .8f : .05f, focused ? 1 : .75f);
    }

    /// <summary>The filled part of a bar. It is lit like a tube of glass.</summary>
    internal static void Vein(Graphics g, RectangleF r, Color ink)
    {
        using var shape = Plain(r, r.Height / 2);
        using var body = Down(r, Obsidian.Mix(ink, Color.White, .38f), Obsidian.Mix(ink, Color.Black, .42f));
        g.FillPath(body, shape);
    }

    // The light at the end of a bar that is filling.
    internal static void Tip(Graphics g, float x, float y, float rx, float ry, Color ink, float show)
    {
        using var area = new GraphicsPath(); area.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
        using var light = new PathGradientBrush(area) { CenterPoint = new(x, y), CenterColor = Color.FromArgb((int)(235 * show), Obsidian.Mix(ink, Color.White, .75f)), SurroundColors = [Color.FromArgb(0, ink)] };
        g.FillPath(light, area);
    }

    // The beads of the switches. They roll, so their smoke turns with the way they have come.
    static readonly Dictionary<int, Glass> beads = [];
    static readonly Ramp Ash = new((0, 8, 8, 8), (.25f, 36, 34, 31), (.5f, 84, 79, 71), (.75f, 142, 134, 120), (1, 226, 216, 196));
    static readonly Ramp Leaf = new((0, 8, 34, 22), (.25f, 24, 96, 58), (.5f, 66, 164, 92), (.75f, 146, 222, 138), (1, 232, 252, 204));
    internal static void Bead(Graphics g, float cx, float cy, float r, float on, float light, float show)
    {
        int size = Math.Max(6, (int)MathF.Round(r));
        if (!beads.TryGetValue(size, out var glass)) { if (beads.Count > 6) beads.Clear(); beads[size] = glass = new Glass(size); }
        glass.Render(new(3 + on * 5, on * 2.2f, Ash, Leaf, on, .12f * light, 1.5f + .5f * light));
        Lay(g, glass.Image, cx - glass.N / 2f, cy - glass.N / 2f, show);
        using var rim = new Pen(Fade(Gilt.At(.55f + .3f * Math.Max(on, light)), 220 * show), Math.Max(1, r * .09f));
        g.DrawEllipse(rim, cx - r, cy - r, r * 2, r * 2);
    }
    internal static void Switch(Graphics g, RectangleF r, float on, float held, float hover, bool enabled, bool focus)
    {
        float u = r.Height / 26f, show = enabled ? 1 : .45f;
        r = RectangleF.Inflate(r, -.5f, -1.5f * u);
        Groove(g, r, r.Height / 2, u, show, true);
        using (var track = Plain(r, r.Height / 2)) if (on > .01f) Glow(g, track, r.X + r.Width * .62f, r.Y + r.Height / 2, r.Width * .62f, r.Height * .9f, Obsidian.Equip, 120 * on * show);
        float size = r.Height / 2 - 3.4f * u + held * .8f * u, from = r.X + r.Height / 2, way = r.Width - r.Height;
        Bead(g, from + way * on, r.Y + r.Height / 2, size, on, hover, show);
        if (!focus) return;
        using var ring = Plain(r, r.Height / 2); using var pen = new Pen(Gold, Math.Max(1, 1.5f * u)); g.DrawPath(pen, ring);
    }

    /// <summary>A thin line that fades at both ends.</summary>
    internal static void Rule(Graphics g, float x0, float x1, float y, float u, float show = 1, bool stone = false)
    {
        if (x1 - x0 < 4) return;
        var line = new RectangleF(x0, y, x1 - x0, Math.Max(1, MathF.Round(u)));
        using (var brush = new LinearGradientBrush(new RectangleF(x0 - 1, y - 1, x1 - x0 + 2, 4), Color.Black, Color.Black, 0f)
        {
            InterpolationColors = new ColorBlend { Colors = [Fade(Gilt.At(.6f), 0), Fade(Gilt.At(.62f), 120 * show), Fade(Gilt.At(.62f), 120 * show), Fade(Gilt.At(.6f), 0)], Positions = [0, .28f, .72f, 1] }
        }) g.FillRectangle(brush, line);
        if (stone) Lozenge(g, (x0 + x1) / 2, y + .5f * u, 4 * u, 4 * u, Fade(Gilt.At(.78f), 255 * show));
    }

    /// <summary>The name of a page in the menu. The one that is open stands above a stone.</summary>
    // How wide the letters of a name on the bar are.
    internal static float TabWide(string text, Font font) => CapsWide(text, Book((int)MathF.Round(font.Size * 1.12f), true));
    internal static void Tab(Graphics g, string text, Font font, Rectangle box, Color ink, bool selected)
    {
        if (!Obsidian.Booked) { Draw(g, text, font, box, ink, false, true); return; }
        int px = (int)MathF.Round(font.Size * 1.12f);
        while (px > 10 && CapsWide(text, Book(px, selected)) > box.Width) px--;
        Caps(g, text, Book(px, selected), box, ink, center: true);
    }
    /// <summary>One line of a menu or a list. The marked one glows from its left end.</summary>
    internal static void Line(Graphics g, RectangleF r, float u, bool marked, bool ground = true)
    {
        if (ground) g.Clear(Obsidian.Surface);
        if (!marked || r.Width < 8) return;
        var state = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias;
        r = RectangleF.FromLTRB(r.Left, r.Top + 1, r.Right - 1, r.Bottom - 1);
        using (var wash = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), Fade(Gold, 62), Fade(Gold, 4), 0f)) g.FillRectangle(wash, r);
        using (var edge = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), Fade(Gilt.At(.72f), 190), Fade(Gilt.At(.6f), 0), 0f)) { g.FillRectangle(edge, r.X, r.Y, r.Width, 1); g.FillRectangle(edge, r.X, r.Bottom - 1, r.Width, 1); }
        Lozenge(g, r.X + 5 * u, r.Y + r.Height / 2, 2.6f * u, 3.8f * u, Gilt.At(.82f));
        g.Restore(state);
    }
    internal static void Tick(Graphics g, RectangleF r, float u, float on, float hover, bool enabled, bool focus)
    {
        float show = enabled ? 1 : .45f;
        using var shape = Notch(r, 3 * u);
        using (var body = Down(r, Warm(5, 4, 3), Warm(22, 18, 13))) g.FillPath(body, shape);
        if (on > 0) Glow(g, shape, r.X + r.Width / 2, r.Y + r.Height / 2, r.Width * .8f, r.Height * .8f, Gold, 90 * show * on);
        float rest = .1f + .4f * hover; Frame(g, shape, r, u, rest + (.7f - rest) * on, show);
        if (focus) { using var pen = new Pen(Gold, Math.Max(1, 1.5f * u)); g.DrawPath(pen, shape); }
        // The stone grows out of the middle into its setting.
        float gap = .5f - .30f * on; if (on > .02f) Stone(g, RectangleF.Inflate(r, -r.Width * gap, -r.Height * gap), Gold, hover, show * on);
    }
    /// <summary>A cut stone.</summary>
    internal static void Stone(Graphics g, RectangleF r, Color ink, float light, float show = 1)
    {
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, w = r.Width / 2, h = r.Height / 2;
        Color C(float white, float dark) => Fade(Obsidian.Mix(Obsidian.Mix(ink, Color.White, white + .12f * light), Color.Black, dark), 255 * show);
        void Face(Color c, params PointF[] at) { using var b = new SolidBrush(c); g.FillPolygon(b, at); }
        PointF top = new(cx, cy - h), right = new(cx + w, cy), low = new(cx, cy + h), left = new(cx - w, cy), mid = new(cx, cy);
        Face(C(.55f, 0), left, top, mid); Face(C(.18f, 0), top, right, mid); Face(C(0, .22f), left, low, mid); Face(C(0, .45f), low, right, mid);
        using var rim = new Pen(Fade(Obsidian.Mix(ink, Color.Black, .55f), 200 * show), Math.Max(.8f, r.Width * .05f)); g.DrawPolygon(rim, (PointF[])[top, right, low, left]);
    }
    /// <summary>The bar at the side of a long page.</summary>
    internal static void Rod(Graphics g, RectangleF r, float light)
    {
        float w = r.Width * .5f, cx = r.X + r.Width / 2, tip = Math.Min(7, r.Height * .2f) * Math.Max(1, r.Width / 6);
        PointF[] at = [new(cx, r.Top), new(cx + w * .6f, r.Top + tip), new(cx + w * .6f, r.Bottom - tip), new(cx, r.Bottom), new(cx - w * .6f, r.Bottom - tip), new(cx - w * .6f, r.Top + tip)];
        using var body = new LinearGradientBrush(new RectangleF(cx - w, r.Y, w * 2, r.Height), Gilt.At(.60f + .24f * light), Bronze.At(.40f + .24f * light), 0f);
        g.FillPolygon(body, at);
    }

    // ---- The arches of the equipment -------------------------------------------------------------------------------

    internal static GraphicsPath Arch(RectangleF r)
    {
        var path = new GraphicsPath(); float w = r.Width, h = r.Height, spring = r.Y + Math.Min(h * .42f, w * .52f), cx = r.X + w / 2;
        path.AddLine(r.X, r.Bottom, r.X, spring);
        path.AddBezier(r.X, spring, r.X, spring - w * .27f, r.X + w * .22f, r.Y + w * .13f, cx, r.Y);
        path.AddBezier(cx, r.Y, r.Right - w * .22f, r.Y + w * .13f, r.Right, spring - w * .27f, r.Right, spring);
        path.AddLine(r.Right, spring, r.Right, r.Bottom);
        path.CloseFigure();
        return path;
    }
    /// <summary>One arch. Near is the pointer, chosen the slot the page is about.</summary>
    internal static void Niche(Graphics g, RectangleF r, float u, float near, float chosen, Color tone, bool worn, float show = 1)
    {
        if (r.Width < 4 || r.Height < 4) return;
        float lit = Math.Max(near, chosen);
        using var shape = Arch(r);
        using (var body = Down(r, Color.FromArgb((int)(255 * show), 5, 5, 6), Color.FromArgb((int)(255 * show), 17, 17, 19))) g.FillPath(body, shape);
        Glow(g, shape, r.X + r.Width / 2, r.Y + r.Height * .66f, r.Width * .80f, r.Height * .66f, Color.FromArgb(120, 122, 130), (22 + 26 * near) * (1 - chosen) * show);
        if (chosen > .01f) Glow(g, shape, r.X + r.Width / 2, r.Y + r.Height * .60f, r.Width * .92f, r.Height * .76f, Obsidian.Mix(tone, Color.Black, .22f), 190 * chosen * show);
        Frame(g, shape, r, u, (worn ? .05f : 0) + .75f * chosen + .35f * near * (1 - chosen), (worn ? .80f : .48f) * (1 - lit) * show + lit * show, 1 + .5f * chosen);
        if (chosen < .02f) return;
        var inside = RectangleF.FromLTRB(r.X + 3 * u, r.Y + 4.2f * u, r.Right - 3 * u, r.Bottom - 3 * u);
        using var second = Arch(inside); using var pen = new Pen(Fade(Gilt.At(.7f), 84 * chosen * show), Math.Max(1, .8f * u)); g.DrawPath(pen, second);
    }

    // ---- Signs -----------------------------------------------------------------------------------------------------

    /// <summary>The signs of the buttons, cut with a chisel instead of taken from the symbol font. Unknown ones come from the font.</summary>
    internal static bool Sign(Graphics g, string sign, RectangleF box, Color ink, float size = 0)
    {
        if (sign.Length != 1) return false;
        float s = size > 0 ? size : Math.Min(box.Width, box.Height), cx = box.X + box.Width / 2f, cy = box.Y + box.Height / 2f, u = Math.Clamp(s / 18f, .7f, 3);
        if (sign[0] is '\uE718' or '\uE77A') u *= .82f;
        var state = g.Save(); Smooth(g);
        using var pen = new Pen(ink, 1.35f * u) { LineJoin = LineJoin.Miter, StartCap = LineCap.Flat, EndCap = LineCap.Flat };
        using var fill = new SolidBrush(ink);
        bool known = true;
        switch (sign[0])
        {
            case '\uE721': // search
                g.DrawEllipse(pen, cx - 6.4f * u, cy - 6.4f * u, 10 * u, 10 * u);
                using (var grip = new Pen(ink, 2.5f * u) { EndCap = LineCap.Triangle, StartCap = LineCap.Flat }) g.DrawLine(grip, cx + 2.3f * u, cy + 2.3f * u, cx + 6.6f * u, cy + 6.6f * u);
                break;
            case '\uE713': // settings, a wheel with eight points
            {
                var star = new PointF[32]; const float t = MathF.Tau;
                for (int i = 0; i < 8; i++) for (int k = 0; k < 4; k++)
                {
                    float a = (i + new[] { -.27f, -.15f, .15f, .27f }[k]) * t / 8, r = k is 1 or 2 ? 7.9f * u : 5.6f * u;
                    star[i * 4 + k] = new(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r);
                }
                g.DrawPolygon(pen, star); g.DrawEllipse(pen, cx - 2.5f * u, cy - 2.5f * u, 5 * u, 5 * u);
                break;
            }
            case '\uE76C': // forward
                g.DrawLines(pen, (PointF[])[new(cx - 2 * u, cy - 4.2f * u), new(cx + 2.2f * u, cy), new(cx - 2 * u, cy + 4.2f * u)]);
                break;
            case '\uE76B': // back
                g.DrawLines(pen, (PointF[])[new(cx + 2 * u, cy - 4.2f * u), new(cx - 2.2f * u, cy), new(cx + 2 * u, cy + 4.2f * u)]);
                break;
            case '\uE70D': // open
                g.DrawLines(pen, (PointF[])[new(cx - 4.2f * u, cy - 2.3f * u), new(cx, cy + 1.9f * u), new(cx + 4.2f * u, cy - 2.3f * u)]);
                break;
            case '\uE718': case '\uE77A': // pin, and pinned
            {
                // The leaning pin is heavier on one side. What is seen of it stands in the middle, not the point it turns around.
                g.TranslateTransform(cx, cy); if (sign[0] == '\uE718') { g.TranslateTransform(-.95f * u, .95f * u); g.RotateTransform(40); } else g.TranslateTransform(0, .35f * u);
                PointF[] head = [new(-3 * u, -7 * u), new(3 * u, -7 * u), new(2.2f * u, -1.4f * u), new(4.4f * u, 1.4f * u), new(-4.4f * u, 1.4f * u), new(-2.2f * u, -1.4f * u)];
                if (sign[0] == '\uE77A') g.FillPolygon(fill, head); else g.DrawPolygon(pen, head);
                g.FillPolygon(fill, (PointF[])[new(-.8f * u, 1.4f * u), new(.8f * u, 1.4f * u), new(0, 7.6f * u)]);
                break;
            }
            case '\uE896': // a new version
                cy -= .35f * u;
                g.DrawLine(pen, cx, cy - 7 * u, cx, cy + 1 * u);
                g.FillPolygon(fill, (PointF[])[new(cx - 4.2f * u, cy - .8f * u), new(cx + 4.2f * u, cy - .8f * u), new(cx, cy + 4.4f * u)]);
                g.DrawLine(pen, cx - 5.6f * u, cy + 7 * u, cx + 5.6f * u, cy + 7 * u);
                break;
            default: known = false; break;
        }
        g.Restore(state);
        return known;
    }
}
