using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lens;

/// <summary>Pixels in managed memory. Everything on the panel is light on a dark ground, so a part of it can be taken
/// off its ground, moved, and added to any other ground without an edge.</summary>
internal sealed class Pixels(int w, int h)
{
    internal readonly int W = w, H = h;
    // The color of a strip of digits. On a bright ground they cover what lies behind them.
    internal Color Ink = Color.White;
    readonly uint[] data = new uint[w * h];
    internal Span<uint> Row(int y) => data.AsSpan(y * W, W);

    internal static Pixels From(Bitmap image)
    {
        var made = new Pixels(image.Width, image.Height);
        var bits = image.LockBits(new Rectangle(0, 0, made.W, made.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try { unsafe { for (int y = 0; y < made.H; y++) new Span<uint>((uint*)(bits.Scan0 + y * bits.Stride), made.W).CopyTo(made.Row(y)); } }
        finally { image.UnlockBits(bits); }
        return made;
    }
    internal static Pixels From(Canvas image, int w, int h)
    {
        var made = new Pixels(Math.Min(w, image.W), Math.Min(h, image.H));
        for (int y = 0; y < made.H; y++) image.Row(y)[..made.W].CopyTo(made.Row(y));
        return made;
    }
    // One part of a picture. The part has to lie inside of it.
    internal static Pixels From(Canvas image, Rectangle part)
    {
        var made = new Pixels(part.Width, part.Height);
        for (int y = 0; y < made.H; y++) image.Row(part.Y + y).Slice(part.X, made.W).CopyTo(made.Row(y));
        return made;
    }
    // The ten digits side by side in one face and color, so a number can turn like a counter.
    internal static (Pixels Strip, int Cell) Digits(Font face, int high, Color ink)
    {
        int cell = Enumerable.Range(0, 10).Max(d => TextRenderer.MeasureText(d.ToString(), face, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width) + 6;
        using var strip = new Bitmap(cell * 10, high, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(strip))
        {
            g.Clear(Color.Black);
            for (int d = 0; d < 10; d++) Theme.Draw(g, d.ToString(), face, new Rectangle(d * cell, 0, cell, high), ink, false, true);
        }
        var digits = From(strip);
        for (int y = 0; y < digits.H; y++) foreach (ref uint p in digits.Row(y)) p &= 0xFFFFFF;
        digits.Ink = ink;
        return (digits, cell);
    }
    // What stands on the ground. Letters also take a little light away at their edges, that is the same sum the other way around.
    internal Pixels Without(Pixels ground)
    {
        var made = new Pixels(W, H);
        for (int y = 0; y < H; y++)
        {
            var into = made.Row(y); Row(y).CopyTo(into);
            if (y < ground.H) Light.Take(into[..Math.Min(W, ground.W)], ground.Row(y)[..Math.Min(W, ground.W)]);
            foreach (ref uint p in into) p &= 0xFFFFFF;
        }
        return made;
    }
}

internal static class Light
{
    // dst + src * weight / 256, never brighter than full.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static void Add(Span<uint> dst, ReadOnlySpan<uint> src, int weight)
    {
        if (weight <= 0) return;
        var a = MemoryMarshal.AsBytes(dst); var b = MemoryMarshal.AsBytes(src);
        int n = Vector<byte>.Count, i = 0;
        weight = Math.Min(weight, 256);
        var k = new Vector<ushort>((ushort)weight);
        for (; i <= a.Length - n; i += n)
        {
            var s = new Vector<byte>(b.Slice(i, n));
            if (s == Vector<byte>.Zero) continue;
            if (weight < 256)
            {
                Vector.Widen(s, out var lo, out var hi);
                s = Vector.Narrow(Vector.ShiftRightLogical(lo * k, 8), Vector.ShiftRightLogical(hi * k, 8));
            }
            var d = new Vector<byte>(a.Slice(i, n));
            (Vector.Min(d, Vector.OnesComplement(s)) + s).CopyTo(a.Slice(i, n));
        }
        for (; i < a.Length; i++) a[i] = (byte)Math.Min(255, a[i] + (b[i] * weight >> 8));
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static void Take(Span<uint> dst, ReadOnlySpan<uint> src, int weight = 256)
    {
        if (weight <= 0) return;
        var a = MemoryMarshal.AsBytes(dst); var b = MemoryMarshal.AsBytes(src);
        int n = Vector<byte>.Count, i = 0;
        var k = new Vector<ushort>((ushort)weight);
        for (; i <= a.Length - n; i += n)
        {
            var s = new Vector<byte>(b.Slice(i, n));
            if (s == Vector<byte>.Zero) continue;
            if (weight < 256)
            {
                Vector.Widen(s, out var lo, out var hi);
                s = Vector.Narrow(Vector.ShiftRightLogical(lo * k, 8), Vector.ShiftRightLogical(hi * k, 8));
            }
            var d = new Vector<byte>(a.Slice(i, n));
            (Vector.Max(d, s) - s).CopyTo(a.Slice(i, n));
        }
        for (; i < a.Length; i++) a[i] = (byte)Math.Max(0, a[i] - (b[i] * weight >> 8));
    }
    // Letters over a ground that is not dark. Every color channel carries its own cover, like the letters of Windows do.
    internal static void Cover(Span<uint> dst, ReadOnlySpan<uint> src, Color ink, int weight)
    {
        if (weight <= 0) return;
        weight = Math.Min(weight, 256);
        for (int i = 0; i < dst.Length; i++)
        {
            uint s = src[i];
            if (s == 0) continue;
            uint d = dst[i], made = 0xFF000000;
            for (int at = 0; at <= 16; at += 8)
            {
                int full = Math.Max(1, at == 0 ? (int)ink.B : at == 8 ? ink.G : ink.R), v = (int)(s >> at & 255), under = (int)(d >> at & 255);
                made |= (uint)Math.Clamp(under + (v - under * Math.Min(v, full) / full) * weight / 256, 0, 255) << at;
            }
            dst[i] = made;
        }
    }
    // The flare of a new verdict on the sky. It glows a little and never turns white, and the card never opens from black.
    internal static void Rise(Span<uint> dst, int weight)
    {
        if (weight <= 260) return;
        var a = MemoryMarshal.AsBytes(dst);
        int k = 256 + Math.Clamp((weight - 256) / 7, 0, 56);
        for (int i = 0; i < a.Length; i++) a[i] = (byte)Math.Min(255, a[i] * k >> 8);
        foreach (ref uint p in dst) p |= 0xFF000000;
    }
    // Only for dim grounds, whose values stay far below a quarter of full.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static void Scale(Span<uint> dst, int weight)
    {
        if (weight == 256) return;
        weight = Math.Clamp(weight, 0, 900);
        var a = MemoryMarshal.AsBytes(dst);
        int n = Vector<byte>.Count, i = 0;
        var k = new Vector<ushort>((ushort)weight); var top = new Vector<byte>(72);
        for (; i <= a.Length - n; i += n)
        {
            Vector.Widen(Vector.Min(new Vector<byte>(a.Slice(i, n)), top), out var lo, out var hi);
            Vector.Narrow(Vector.ShiftRightLogical(lo * k, 8), Vector.ShiftRightLogical(hi * k, 8)).CopyTo(a.Slice(i, n));
        }
        for (; i < a.Length; i++) a[i] = (byte)Math.Min(255, Math.Min(a[i], (byte)72) * weight >> 8);
        foreach (ref uint p in dst) p |= 0xFF000000;
    }
    internal static uint Tint(Color ink, float k) => (uint)(ink.R * k) << 16 | (uint)(ink.G * k) << 8 | (uint)(ink.B * k);
    // A soft dot of light at any fraction of a pixel.
    internal static void Dot(Canvas into, int w, int h, float x, float y, float r, Color ink, float strength)
    {
        if (strength <= .004f) return;
        int x0 = Math.Max(0, (int)(x - r)), x1 = Math.Min(w - 1, (int)(x + r) + 1), y0 = Math.Max(0, (int)(y - r)), y1 = Math.Min(h - 1, (int)(y + r) + 1);
        for (int py = y0; py <= y1; py++)
        {
            var row = into.Row(py);
            float dy = (py + .5f - y) / r; dy *= dy;
            for (int px = x0; px <= x1; px++)
            {
                float dx = (px + .5f - x) / r, f = 1 - dx * dx - dy;
                if (f <= 0) continue;
                row[px] = Plus(row[px], ink, f * f * strength);
            }
        }
    }
    // A small bubble: a bright rim, a clear middle and one glint in its upper left.
    internal static void Ring(Canvas into, int w, int h, float x, float y, float r, float strength)
    {
        if (strength <= .004f || r < .6f) return;
        int x0 = Math.Max(0, (int)(x - r - 1)), x1 = Math.Min(w - 1, (int)(x + r) + 2), y0 = Math.Max(0, (int)(y - r - 1)), y1 = Math.Min(h - 1, (int)(y + r) + 2);
        for (int py = y0; py <= y1; py++)
        {
            var row = into.Row(py);
            for (int px = x0; px <= x1; px++)
            {
                float dx = px + .5f - x, dy = py + .5f - y, d = MathF.Sqrt(dx * dx + dy * dy);
                float rim = Math.Max(0, 1 - Math.Abs(d - r + .5f) / Math.Max(1, r * .22f)), body = d < r ? .16f : 0, ex = dx + r * .36f, ey = dy + r * .40f;
                float f = rim * .75f + body + Math.Max(0, 1 - (ex * ex + ey * ey) / (r * r * .09f + .3f)) * .9f;
                if (f > 0) row[px] = Plus(row[px], Color.White, f * strength);
            }
        }
    }
    internal static uint Plus(uint p, Color ink, float k) => 0xFF000000 |
        (uint)Math.Min(255, (p >> 16 & 255) + ink.R * k) << 16 | (uint)Math.Min(255, (p >> 8 & 255) + ink.G * k) << 8 | (uint)Math.Min(255, (p & 255) + ink.B * k);
}

/// <summary>
/// One performance of the panel: a verdict that arrives, a card that is turned, details that unfold. The finished picture is
/// cut into letters, lines and columns, and every part has its own moment. A frame is made from the time alone.
/// </summary>
internal sealed class PanelShow : IDisposable
{
    internal enum Act { Arrive, Turn, Unfold, Calm }
    // The moment in which the icon lands. Light, sparks and sound belong to it.
    internal const float Contact = 120;
    readonly record struct Part(Rectangle Area, float At, float Long, float X, float Y, float From, bool Lively);
    internal readonly record struct Digit(int Goal, Rectangle Place, float CellX, float At, float Long, float Way);
    internal sealed record Reel(Rectangle Area, Pixels Strip, int Cell, List<Digit> Digits);

    readonly Pixels glow, ink, shade;
    readonly Pixels? before, beforeGlow;
    readonly List<Part> parts = [];
    readonly List<Reel> reels = [];
    readonly LensCue cue;
    readonly OrbCard? orb;
    readonly PointF cueAt;
    readonly float cueUnit, u, cueFrom;
    // When the icon lands, counted from the first frame.
    internal float Lands => cueFrom + Contact;
    readonly Act act;
    readonly int dir;
    readonly bool fresh;
    readonly Rectangle word;
    readonly float shineAt;
    readonly int still;
    Canvas frame, ground;
    internal float Ms;
    internal float Length { get; }
    float OrbStart => act is Act.Arrive or Act.Turn ? cueFrom : 0;
    internal float OrbMs => orb == null ? 0 : orb.From + Math.Max(0, Ms - OrbStart);
    internal Canvas Frame => frame;
    internal Canvas Ground => ground;
    internal Rectangle Word => word;
    // The line of the remaining time grows out of the place where the two lights meet.
    internal float Bar => !Beams ? 1 : FluidSpring.Ease(Math.Clamp((Ms - BeamAt - BeamLong + 60) / 320, 0, 1));
    const float BeamAt = 90, BeamLong = 560;
    bool Beams => fresh && cue.Id != 0 && act is (Act.Arrive or Act.Turn);

    // Compiles everything a first verdict needs, on a small picture nobody sees.
    internal static void Warm()
    {
        using var dark = new Bitmap(96, 64, PixelFormat.Format32bppRgb); using var plain = new Bitmap(96, 64, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(plain)) for (int i = 0; i < 6; i++) g.FillRectangle(Brushes.White, 30 + i * 9, 8 + i / 3 * 26, 5, 16);
        foreach (var act in new[] { Act.Arrive, Act.Turn, Act.Unfold })
        {
            var from = act == Act.Arrive ? ((Pixels, Pixels)?)null : (Pixels.From(plain), Pixels.From(dark));
            using var show = new PanelShow(act, plain, dark, new LensCue(1, "", Color.White), new(14, 16), .5f, 1, new(26, 4, 66, 24), [(new(26, 30, 66, 30), new(26, 30, 66, 20), "", null, 0)], plain, from, 1, true);
            for (show.Ms = 0; show.Ms < show.Length; show.Ms += 24) show.Compose(96, 64, null);
        }
    }

    internal PanelShow(Act act, Bitmap plain, Bitmap glow, LensCue cue, PointF cueAt, float cueUnit, float unit, Rectangle verdict,
        IReadOnlyList<(Rectangle Area, Rectangle Value, string Text, Pixels? Strip, int Cell)> columns, Bitmap whole,
        (Pixels Ink, Pixels Glow)? from = null, int dir = 0, bool fresh = false, Size? room = null, OrbCard? orb = null)
    {
        this.orb = orb; this.act = act; this.cue = cue; this.cueAt = cueAt; this.cueUnit = cueUnit; u = unit; this.dir = dir; this.fresh = fresh;
        this.glow = Pixels.From(glow); var made = Pixels.From(plain); ink = made.Without(this.glow); shade = this.glow.Without(made);
        before = from?.Ink; beforeGlow = from?.Glow; word = verdict;
        var size = room ?? Size.Empty;
        frame = new(Math.Max(size.Width, Math.Max(ink.W, before?.W ?? 0)), Math.Max(size.Height, Math.Max(ink.H, before?.H ?? 0)));
        ground = new(frame.W, frame.H);
        float start = act == Act.Turn ? 60 : before != null && act == Act.Arrive ? 40 : 0, pace = act == Act.Turn ? .6f : 1, side = act == Act.Turn ? dir * 64 * u : 0;
        if (act == Act.Calm) parts.Add(new(new(0, 0, ink.W, ink.H), before == null ? 0 : 60, 70, 0, 0, 1, false));
        else if (act == Act.Unfold)
        {
            // Everything above the first difference stays where it is.
            still = verdict.Bottom;
            if (before != null)
            {
                var full = Pixels.From(whole).Without(this.glow);
                int y = 0; while (y < Math.Min(full.H, before.H) && Same(full, before, y)) y++;
                still = Math.Max(still, Math.Min(y, ink.H));
            }
            parts.Add(new(new(0, 0, ink.W, still), -1, 1, 0, 0, 1, false));
            int i = 0;
            foreach (var line in Lines(still, ink.H)) parts.Add(new(line, 55 + 30 * Math.Min(i++, 9), 320, 0, 12 * u, 1, false));
        }
        else
        {
            int body = verdict.IsEmpty ? 0 : verdict.Bottom, top = columns.Count > 0 ? columns.Min(c => c.Area.Y) : ink.H, i = 0;
            if (!verdict.IsEmpty) foreach (var line in Lines(0, verdict.Y)) parts.Add(new(line, start + 20 * i++, 340, side, act == Act.Turn ? 0 : -9 * u, 1, false));
            var letters = verdict.IsEmpty ? [] : Letters(verdict, Signs(ink, verdict));
            float step = letters.Count < 2 ? 0 : Math.Min(24, 170f / (letters.Count - 1)), at = act == Act.Turn ? Gone + 4 : start + 70;
            for (i = 0; i < letters.Count; i++) parts.Add(new(letters[i], at + step * (dir < 0 ? letters.Count - 1 - i : i), 430, side, act == Act.Turn ? 0 : 24 * u, .62f, true));
            cueFrom = dir < 0 ? at + step * letters.Count : act == Act.Turn ? Gone : start;
            shineAt = at + step * Math.Max(0, letters.Count - 1) + 200;
            i = 0;
            foreach (var line in Lines(body, Math.Max(body, top))) parts.Add(new(line, start + (verdict.IsEmpty ? 20 : 190) * pace + 40 * i++, 360, side, act == Act.Turn ? 0 : 13 * u, 1, false));
            for (i = 0; i < columns.Count; i++)
            {
                var c = columns[i];
                float when = start + 225 * pace + 60 * i;
                if (c.Strip != null && Roll(ink, c.Value, c.Text, c.Strip, c.Cell, when) is { } reel)
                {
                    reels.Add(reel.Reel);
                    foreach (var rest in reel.Others) parts.Add(new(rest, when, 260, 0, 0, 1, false));
                    parts.Add(new(new(c.Area.X, c.Value.Bottom, c.Area.Width, Math.Max(0, c.Area.Bottom - c.Value.Bottom)), when + 50, 320, 0, 9 * u, 1, false));
                }
                else parts.Add(new(c.Area, when, 380, 0, 16 * u, 1, false));
            }
            if (columns.Count > 0)
            {
                i = 0;
                foreach (var line in Lines(columns.Max(c => c.Area.Bottom), ink.H)) parts.Add(new(line, start + 330 * pace + 30 * Math.Min(i++, 9), 320, side, act == Act.Turn ? 0 : 12 * u, 1, false));
            }
        }
        float end = parts.Count == 0 ? 1 : parts.Max(p => p.At + p.Long);
        foreach (var reel in reels) end = Math.Max(end, reel.Digits.Max(d => d.At + d.Long));
        if (act is Act.Arrive or Act.Turn) end = Math.Max(end, Math.Max(shineAt + ShineLong, start + 760));
        if (Beams) end = Math.Max(end, BeamAt + BeamLong + 300);
        // The smoke in the orb goes on after everything else has arrived. The panel looks after that.
        Length = end;
    }
    const float ShineLong = 420;
    // After this time nothing of the old picture is left.
    const float Gone = 92;
    static bool Same(Pixels a, Pixels b, int y)
    {
        int w = Math.Min(a.W, b.W);
        return a.Row(y).Slice((a.W - w) / 2, w).SequenceEqual(b.Row(y).Slice((b.W - w) / 2, w));
    }

    static bool Lit(uint p) => (p & 0xFF) > 9 || (p >> 8 & 0xFF) > 9 || (p >> 16 & 0xFF) > 9;
    List<Rectangle> Lines(int top, int bottom)
    {
        var found = new List<Rectangle>();
        int from = -1, dark = 0, gap = Math.Max(2, (int)(3 * u));
        for (int y = top; y <= bottom; y++)
        {
            bool lit = false;
            if (y < bottom) foreach (uint p in ink.Row(y)) if (Lit(p)) { lit = true; break; }
            if (lit) { if (from < 0) from = y; dark = 0; }
            else if (from >= 0 && (++dark >= gap || y >= bottom))
            {
                int first = Math.Max(top, from - 2);
                found.Add(new(0, first, ink.W, Math.Min(bottom, y + 1) - first)); from = -1; dark = 0;
            }
        }
        return found;
    }
    // Where the signs of a word begin and end. The thin edge of a letter may reach into the next one.
    const int Bright = 64;
    internal static List<(int From, int To)> Signs(Pixels image, Rectangle area, int bright = Bright)
    {
        var found = new List<(int, int)>();
        area.Intersect(new(0, 0, image.W, image.H));
        int from = -1;
        for (int x = area.X; x <= area.Right; x++)
        {
            bool lit = false;
            for (int y = area.Y; x < area.Right && y < area.Bottom && !lit; y++) { uint p = image.Row(y)[x]; lit = (p & 0xFF) > bright || (p >> 8 & 0xFF) > bright || (p >> 16 & 0xFF) > bright; }
            if (lit && from < 0) from = x;
            else if (!lit && from >= 0) { found.Add((from, x)); from = -1; }
        }
        return found;
    }
    // The word is cut between its letters, every column belongs to one of them. Letters that touch travel together.
    internal static List<Rectangle> Letters(Rectangle area, List<(int From, int To)> signs)
    {
        var found = new List<Rectangle>();
        if (signs.Count == 0) return found;
        // The letters of Aero stand on a soft shadow that reaches further than their ink.
        int soft = Aero.On ? 14 : 3;
        for (int i = 0, left = Math.Max(area.X, signs[0].From - soft); i < signs.Count; i++)
        {
            int right = i == signs.Count - 1 ? Math.Min(area.Right, signs[i].To + soft) : (signs[i].To + signs[i + 1].From + 1) / 2;
            found.Add(new(left, area.Y, right - left, area.Height)); left = right;
        }
        return found;
    }
    // A number turns into place like a counter. It is used only when every sign of the finished text was found on the picture.
    internal static (Reel Reel, List<Rectangle> Others)? Roll(Pixels ink, Rectangle area, string text, Pixels strip, int cell, float at, float pace = 1)
    {
        text = text.Replace(" ", "");
        // Two digits can touch with their soft edges. Then only their bright middle counts.
        int bright = Bright;
        var signs = Signs(ink, area);
        while (signs.Count < text.Length && bright < 170) signs = Signs(ink, area, bright += 35);
        var letters = Letters(area, signs);
        if (signs.Count != text.Length || !text.Any(char.IsAsciiDigit)) return null;
        var digits = new List<Digit>(); var rest = new List<Rectangle>();
        bool down = text[0] is '−' or '-';
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsAsciiDigit(text[i])) { rest.Add(letters[i]); continue; }
            int d = text[i] - '0';
            if (Signs(strip, new(d * cell, 0, cell, strip.H), bright) is not [var sign]) return null;
            // The turning digit has to stop exactly on the finished one.
            int place = 0; long best = long.MaxValue;
            for (int x = signs[i].From - 1; x <= signs[i].From + 1; x++)
            {
                long off = 0;
                for (int y = 0; y < Math.Min(strip.H, area.Height) && area.Y + y < ink.H; y++)
                    for (int px = 0; px < sign.To - sign.From; px++)
                        if (x + px >= 0 && x + px < ink.W) off += Math.Abs((int)(ink.Row(area.Y + y)[x + px] >> 8 & 255) - (int)(strip.Row(y)[sign.From + px] >> 8 & 255));
                if (off < best) { best = off; place = x; }
            }
            digits.Add(new(d, letters[i], place - (sign.From - d * cell), at + 26 * pace * digits.Count, (480 + 50 * digits.Count) * pace, (down ? -1 : 1) * (6 + 4 * digits.Count)));
        }
        return (new(area, strip, cell, digits), rest);
    }

    internal static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    // Goes a little past its goal and comes back.
    internal static float Lively(float t) => t >= 1 ? 1 : 1 - MathF.Exp(-5.2f * t) * MathF.Cos(7.4f * t);

    /// <summary>Makes the picture of this moment for a window of the given size.</summary>
    internal void Compose(int w, int h, Action<Graphics>? outline, bool bare = false)
    {
        if (w > frame.W || h > frame.H) { int fw = Math.Max(w, frame.W), fh = Math.Max(h, frame.H); frame.Dispose(); ground.Dispose(); frame = new(fw, fh); ground = new(fw, fh); }
        int mid = (w - ink.W) / 2;
        float cueMs = Ms - cueFrom, blend = before == null ? 1 : Smooth(Ms / 280), hit = cueMs - Contact;
        // The ground: the light of the old verdict passes into the new one. A new verdict makes it flare up once.
        float open = act == Act.Arrive && before == null ? Smooth(Ms / 170) : 1;
        bool speaks = act is (Act.Arrive or Act.Turn);
        float flare = speaks && cue.Id != 0 && hit > -60 ? (fresh ? 1.5f : .8f) * Smooth((hit + 60) / 90) * MathF.Exp(-Math.Max(0, hit) / 190) : 0;
        int strength = (int)(256 * (open + flare));
        Span<uint> old = stackalloc uint[Math.Min(w, 2400)];
        for (int y = 0; y < h; y++)
        {
            var row = ground.Row(y)[..w];
            if (Aero.On) Sky(row, glow, y, h); else Lay(row, glow, y, mid);
            if (blend < 1 && beforeGlow != null)
            {
                // The old light grows with the window, its lower end would be an edge.
                if (Aero.On) Sky(old, beforeGlow, y, h);
                else Lay(old, beforeGlow, h > beforeGlow.H ? y * beforeGlow.H / h : y, (w - beforeGlow.W) / 2);
                Canvas.Lerp(row[..old.Length], old, 256 - (int)(256 * blend));
            }
            if (Aero.On) Light.Rise(row, strength); else Light.Scale(row, strength);
        }
        if (orb != null && !bare) { using var g = Graphics.FromImage(ground.Image); g.SetClip(new Rectangle(0, 0, w, h)); orb.Show.Wave(g, OrbMs, mid, 0); }
        else if (fresh && hit is > 0 and < 620 && !word.IsEmpty) Wave(w, h, mid, hit);
        for (int y = 0; y < h; y++) ground.Row(y)[..w].CopyTo(frame.Row(y));

        if (before != null) Leave(w, h);
        foreach (var part in parts) Draw(part, w, h, mid);
        foreach (var reel in reels) Turn(frame, ink, shade, reel, Ms, u, w, h, mid, 0);
        if (orb == null && speaks && !word.IsEmpty) Shine(frame, ink, word, cue.Ink, (Ms - shineAt) / ShineLong, u, w, h, mid, 0);
        using (var g = Graphics.FromImage(frame.Image))
        {
            g.SetClip(new Rectangle(0, 0, w, h));
            if (orb != null && bare) { }
            else if (orb != null)
            {
                var state = g.Save();
                float at = OrbMs, seen = act == Act.Arrive && before == null ? Smooth(Ms / 420) : 1;
                orb.Lines(g, mid, 0, seen);
                // Two verdicts never share a place, the old letters are gone first.
                if (orb.Old is { Word: not "" } old_ && Ms < Gone) old_.Spell(g, (w - (before?.W ?? w)) / 2f, 0, -1, Smooth(Ms / Gone));
                if (orb.Word != "") orb.Spell(g, mid, 0, at - OrbCard.Hit, 0, orb.Show.Tells);
                orb.Show.Paint(g, at, mid, 0, null, 36 * u);
                g.Restore(state);
            }
            else if (cue.Id != 0 && !word.IsEmpty)
            {
                float side = act == Act.Turn ? dir * 64 * u * (1 - Lively(Math.Clamp(cueMs / 430, 0, 1))) : 0;
                if (!speaks) { if (act == Act.Unfold || Ms >= parts[0].At) cue.Draw(g, cueAt.X + mid, cueAt.Y, cueUnit, 1); }
                else if (cueMs > 0) cue.Perform(g, cueAt.X + mid + side, cueAt.Y, cueUnit, cueMs);
            }
            outline?.Invoke(g);
        }
        if (orb == null && fresh && hit > 0 && !word.IsEmpty) Sparks(w, h, mid, hit);
        if (Beams) Beam(frame, w, h, u, cue.Ink, (Ms - BeamAt) / BeamLong);
    }
    // The sky of Aero belongs to the window. Its bubbles keep their distance to the edges while the window grows, only what lies between them stretches.
    void Sky(Span<uint> row, Pixels from, int y, int h)
    {
        int top = (int)(156 * u), side = (int)(76 * u), w = row.Length;
        var line = from.Row(Math.Clamp(Along(y, h, from.H, top, 0), 0, from.H - 1));
        if (w == from.W) { line.CopyTo(row); return; }
        for (int x = 0; x < w; x++) row[x] = line[Math.Clamp(Along(x, w, from.W, side, side), 0, from.W - 1)];
    }
    static int Along(int at, int now, int full, int first, int last)
    {
        if (now == full) return at;
        if (Math.Min(now, full) <= first + last + 8) return (int)((long)at * full / now);
        if (at < first) return at;
        if (at >= now - last) return at + full - now;
        return first + (int)((long)(at - first) * (full - first - last) / (now - first - last));
    }
    static void Lay(Span<uint> row, Pixels from, int y, int at)
    {
        row.Fill(0xFF000000);
        if (y >= from.H) return;
        int x0 = Math.Max(0, at), x1 = Math.Min(row.Length, at + from.W);
        if (x1 > x0) from.Row(y)[(x0 - at)..(x1 - at)].CopyTo(row[x0..x1]);
    }

    // Adds a rectangle of the picture at any fraction of a pixel.
    void Put(Pixels from, Rectangle area, float dx, float dy, float alpha, int w, int h) => Put(frame, from, from == ink ? shade : null, area, dx, dy, alpha, w, h);
    internal static void Put(Canvas frame, Pixels from, Pixels? shade, Rectangle area, float dx, float dy, float alpha, int w, int h)
    {
        int k = (int)(256 * Math.Clamp(alpha, 0, 1));
        if (k <= 0) return;
        int ix = (int)MathF.Floor(dx), iy = (int)MathF.Floor(dy), fx = (int)((dx - ix) * 256), fy = (int)((dy - iy) * 256);
        void Copy(int ox, int oy, int part)
        {
            if (part <= 0) return;
            int x0 = Math.Max(0, area.X + ox), x1 = Math.Min(w, area.Right + ox);
            if (x1 <= x0) return;
            for (int y = Math.Max(0, -(area.Y + oy)); y < area.Height; y++)
            {
                int row = area.Y + oy + y;
                if (row >= h || area.Y + y >= from.H) break;
                if (shade != null) Light.Take(frame.Row(row)[x0..x1], shade.Row(area.Y + y)[(x0 - ox)..(x1 - ox)], part);
                Light.Add(frame.Row(row)[x0..x1], from.Row(area.Y + y)[(x0 - ox)..(x1 - ox)], part);
            }
        }
        Copy(ix, iy, k * (256 - fx) * (256 - fy) >> 16);
        if (fx > 0) Copy(ix + 1, iy, k * fx * (256 - fy) >> 16);
        if (fy > 0) Copy(ix, iy + 1, k * (256 - fx) * fy >> 16);
        if (fx > 0 && fy > 0) Copy(ix + 1, iy + 1, k * fx * fy >> 16);
    }
    void Draw(in Part p, int w, int h, int mid)
    {
        float t = Math.Clamp((Ms - p.At) / p.Long, 0, 1);
        if (Ms < p.At || p.Area.Height <= 0) return;
        float way = p.Lively ? Lively(t) : FluidSpring.Ease(t), alpha = act == Act.Calm ? t : Smooth((Ms - p.At) / Math.Min(150, p.Long * .5f));
        if (t >= 1) { Put(ink, p.Area, mid, 0, 1, w, h); return; }
        float dx = mid + p.X * (1 - way), dy = p.Y * (1 - way), size = p.From + (1 - p.From) * way;
        if (Math.Abs(size - 1) < .004f) { Put(ink, p.Area, dx, dy, alpha, w, h); return; }
        Stretch(frame, ink, p.Area, dx, dy, size, alpha, w, h);
    }
    // One letter at another size. It grows from its middle.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static void Stretch(Canvas frame, Pixels ink, Rectangle a, float dx, float dy, float size, float alpha, int w, int h)
    {
        float cx = a.X + a.Width / 2f, cy = a.Y + a.Height * .56f;
        int x0 = Math.Max(0, (int)(cx + dx - a.Width * size / 2 - 1)), x1 = Math.Min(w - 1, (int)(cx + dx + a.Width * size / 2 + 1));
        int y0 = Math.Max(0, (int)(cy + dy - a.Height * size * .56f - 1)), y1 = Math.Min(h - 1, (int)(cy + dy + a.Height * size * .44f + 1));
        for (int y = y0; y <= y1; y++)
        {
            float sy = (y + .5f - cy - dy) / size + cy - .5f; int iy = (int)MathF.Floor(sy); float fy = sy - iy;
            if (iy < a.Y || iy + 1 >= a.Bottom || iy + 1 >= ink.H) continue;
            var r0 = ink.Row(iy); var r1 = ink.Row(iy + 1); var to = frame.Row(y);
            for (int x = x0; x <= x1; x++)
            {
                float sx = (x + .5f - cx - dx) / size + cx - .5f; int ix = (int)MathF.Floor(sx); float fx = sx - ix;
                if (ix < a.X || ix + 1 >= a.Right) continue;
                uint p00 = r0[ix], p10 = r0[ix + 1], p01 = r1[ix], p11 = r1[ix + 1];
                if ((p00 | p10 | p01 | p11) == 0) continue;
                float a00 = (1 - fx) * (1 - fy) * alpha, a10 = fx * (1 - fy) * alpha, a01 = (1 - fx) * fy * alpha, a11 = fx * fy * alpha;
                uint d = to[x], made = 0xFF000000;
                for (int s = 0; s <= 16; s += 8)
                    made |= (uint)Math.Min(255, (d >> s & 255) + (p00 >> s & 255) * a00 + (p10 >> s & 255) * a10 + (p01 >> s & 255) * a01 + (p11 >> s & 255) * a11) << s;
                to[x] = made;
            }
        }
    }
    // The old picture is gone before the new verdict can be read. Two verdicts never share a place.
    void Leave(int w, int h)
    {
        float gone = act == Act.Calm ? 60 : Gone, t = Ms / gone;
        if (t >= 1) return;
        float dx = act == Act.Turn ? -dir * 54 * u * t * t : 0;
        Put(before!, new(0, still, before!.W, Math.Max(0, before.H - still)), (w - before.W) / 2 + dx, act == Act.Arrive ? -10 * u * t * t : 0, 1 - Smooth(t), w, h);
    }
    internal static void Turn(Canvas frame, Pixels ink, Pixels shade, Reel reel, float ms, float u, int w, int h, int mid, int down)
    {
        float line = reel.Area.Height * .86f, soft = 5 * u;
        foreach (var d in reel.Digits)
        {
            float t = (ms - d.At) / d.Long;
            if (t <= 0) continue;
            if (t >= 1) { Put(frame, ink, shade, d.Place, mid, down, 1, w, h); continue; }
            float q = 1 - Math.Min(1, t), way = 1 - q * q * q * q, at = d.Goal - d.Way * (1 - way), alpha = Smooth((ms - d.At) / 120);
            int low = (int)MathF.Floor(at);
            float part = at - low;
            for (int n = 0; n < 2; n++)
            {
                float dy = (n - part) * line;
                if (n == 1 && part < .002f) break;
                int face = ((low + n) % 10 + 10) % 10, iy = (int)MathF.Floor(dy); float fy = dy - iy;
                for (int s = 0; s < 2; s++)
                {
                    float share = s == 0 ? 1 - fy : fy;
                    if (share <= .003f) continue;
                    for (int y = 0; y < reel.Strip.H; y++)
                    {
                        int row = y + iy + s, to = reel.Area.Y + row + down;
                        if (row < 0 || row >= reel.Area.Height || to < 0 || to >= h) continue;
                        float edge = Math.Min(1, Math.Min(row + .5f, reel.Area.Height - row - .5f) / soft);
                        int x = (int)d.CellX + mid, x0 = Math.Max(0, x), x1 = Math.Min(w, x + reel.Cell);
                        if (x1 <= x0) continue;
                        var sign = reel.Strip.Row(y).Slice(face * reel.Cell + x0 - x, x1 - x0);
                        if (Aero.On) Light.Cover(frame.Row(to)[x0..x1], sign, reel.Strip.Ink, (int)(256 * share * edge * alpha));
                        else Light.Add(frame.Row(to)[x0..x1], sign, (int)(256 * share * edge * alpha));
                    }
                }
            }
        }
    }
    // A band of light runs once over the finished word.
    internal static void Shine(Canvas frame, Pixels ink, Rectangle word, Color tone, float t, float u, int w, int h, int mid, int down)
    {
        if (t is <= 0 or >= 1) return;
        float wide = 46 * u, x = word.X - wide + (word.Width + 2 * wide + word.Height * .4f) * Smooth(t);
        float peak = Math.Max(tone.R, Math.Max(tone.G, tone.B));
        for (int y = word.Y; y < Math.Min(word.Bottom, Math.Min(h - down, ink.H)); y++)
        {
            if (y + down < 0) continue;
            var from = ink.Row(y); var to = frame.Row(y + down);
            float at = x - (y - word.Y) * .4f;
            for (int px = Math.Max(word.X, (int)(at - wide)); px < Math.Min(word.Right, (int)(at + wide)); px++)
            {
                uint p = from[px];
                if (p == 0 || px + mid < 0 || px + mid >= w) continue;
                float d = (px - at) / wide, cover = Math.Max(p >> 16 & 255, Math.Max(p >> 8 & 255, p & 255)) / peak;
                to[px + mid] = Light.Plus(to[px + mid], Color.White, cover * (1 - d * d) * (1 - d * d) * .62f);
            }
        }
    }
    // A ring of light leaves the icon when it lands.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Wave(int w, int h, int mid, float ms)
    {
        float t = ms / 620, r = (14 + 215 * FluidSpring.Ease(t * .72f)) * u, thick = (10 + 34 * t) * u, power = (Aero.On ? .24f : .34f) * (1 - t) * (1 - t), cx = cueAt.X + mid, cy = cueAt.Y;
        float far = r + thick;
        var ink = cue.Ink;
        for (int y = Math.Max(0, (int)(cy - far)); y < Math.Min(h, cy + far); y++)
        {
            var row = ground.Row(y);
            float dy = y + .5f - cy, half = MathF.Sqrt(Math.Max(0, far * far - dy * dy)), near = r - thick, hole = near > 0 && Math.Abs(dy) < near ? MathF.Sqrt(near * near - dy * dy) : 0;
            for (int x = Math.Max(0, (int)(cx - half)); x < Math.Min(w, cx + half); x++)
            {
                float dx = x + .5f - cx;
                if (hole > 0 && Math.Abs(dx) < hole) { x = Math.Max(x, (int)(cx + hole) - 1); if (x >= w) break; dx = x + .5f - cx; }
                float d = (MathF.Sqrt(dx * dx + dy * dy) - r) / thick, f = 1 - d * d;
                if (f > 0) row[x] = Light.Plus(row[x], ink, f * f * power);
            }
        }
    }
    // Sparks fly up when something is worth wearing or buying. When an item is taken apart, pieces fall.
    void Sparks(int w, int h, int mid, float ms)
    {
        bool up = cue.Rises, down = cue.Breaks;
        if (!up && !down) return;
        int count = up ? 22 : 12;
        uint seed = 88172645u + (uint)cue.Id;
        float Next() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xFFFF) / 65536f; }
        for (int i = 0; i < count; i++)
        {
            float turn = up ? -MathF.PI * (.06f + .88f * (i + Next()) / count) : -MathF.PI * (.1f + .8f * Next()), speed = (up ? 70 + 125 * Next() : 45 + 60 * Next()) * u, life = 420 + 420 * Next(), size = (1.1f + 1.3f * Next()) * u;
            float t = ms / life;
            if (t >= 1) continue;
            float gone = 1 - MathF.Exp(-3.4f * t), fall = (up ? 34 : 120) * u * t * t;
            float x = cueAt.X + mid + MathF.Cos(turn) * speed * gone, y = cueAt.Y + MathF.Sin(turn) * speed * gone + fall;
            // They fade before they reach the buttons in the upper edge.
            float light = (1 - t) * (1 - t * .4f) * Smooth((y - 40 * u) / (14 * u));
            var color = Obsidian.Mix(Color.White, cue.Ink, Math.Min(1, .35f + t * 1.6f));
            if (Aero.On && up) { Light.Ring(frame, w, h, x, y, size * (1.5f + 2.1f * t), light * .95f * Smooth(ms / 150)); continue; }
            Light.Dot(frame, w, h, x, y, size * 3.4f, cue.Ink, light * .30f);
            Light.Dot(frame, w, h, x, y, size, color, light);
        }
    }

    // Two lights leave the middle of the upper edge, run down both sides and meet where the remaining time is shown.
    internal static void Beam(Canvas into, int w, int h, float u, Color ink, float t)
    {
        if (t is <= 0 or >= 1.45f) return;
        float tail = .42f, head = t < 1 ? Smooth(t) : 1;
        float fade = t < 1 ? Math.Min(1, t * 6) : 1 - (t - 1) / .45f, end = t < 1 ? head - tail : 1 - tail * (1 - Smooth((t - 1) / .45f));
        Trail(into, w, h, u, ink, Math.Max(0, end), head, fade, 1); Trail(into, w, h, u, ink, Math.Max(0, end), head, fade, -1);
        if (t > .92f) Light.Dot(into, w, h, w / 2f, h - 2 * u, 46 * u * (1 + .6f * (t - .92f)), ink, (Aero.On ? .3f : .55f) * Math.Max(0, 1 - Math.Abs(t - 1.08f) / .37f));
    }
    // A light that keeps going around while an answer is on its way.
    internal static void Orbit(Canvas into, int w, int h, float u, Color ink, float phase)
    {
        for (int i = 0; i < 2; i++)
        {
            float head = (phase + i * .5f) % 1 * 2;
            Around(into, w, h, u, ink, head, .46f);
        }
    }
    static (float X, float Y) Edge(int w, int h, float u, float s)
    {
        // s runs from 0 in the middle of the upper edge over the right side to 1 in the middle of the lower edge.
        float r = (Orb.On ? 2 : 8) * u, inset = 1.1f * u, l = inset, t = inset, rgt = w - inset, b = h - inset, arc = r * MathF.PI / 2;
        float a = (rgt - l) / 2 - r, side = b - t - 2 * r, all = 2 * a + side + 2 * arc, d = Math.Clamp(s, 0, 1) * all;
        if (d < a) return (w / 2f + d, t); d -= a;
        if (d < arc) { float k = d / r; return (rgt - r + MathF.Sin(k) * r, t + r - MathF.Cos(k) * r); } d -= arc;
        if (d < side) return (rgt, t + r + d); d -= side;
        if (d < arc) { float k = d / r; return (rgt - r + MathF.Cos(k) * r, b - r + MathF.Sin(k) * r); } d -= arc;
        return (rgt - r - d, b);
    }
    static void Trail(Canvas into, int w, int h, float u, Color ink, float from, float to, float fade, int side)
    {
        float step = 1.5f / (w + h);
        for (float s = to; s >= from; s -= step)
        {
            float k = 1 - (to - s) / Math.Max(.001f, to - from + .02f); k *= k;
            var (x, y) = Edge(w, h, u, s);
            Spot(into, w, h, u, ink, side > 0 ? x : w - x, y, k * fade);
        }
    }
    static void Around(Canvas into, int w, int h, float u, Color ink, float head, float tail)
    {
        float step = 1.5f / (w + h);
        for (float back = 0; back < tail; back += step)
        {
            float s = (head - back + 2) % 2, k = 1 - back / tail; k *= k;
            var (x, y) = Edge(w, h, u, s <= 1 ? s : 2 - s);
            Spot(into, w, h, u, ink, s <= 1 ? x : w - x, y, k * .8f);
        }
    }
    static void Spot(Canvas into, int w, int h, float u, Color ink, float x, float y, float k)
    {
        Light.Dot(into, w, h, x, y, 1.5f * u, Obsidian.Mix(ink, Color.White, k * .7f), k * .62f);
        Light.Dot(into, w, h, x, y, 6.5f * u, ink, k * .045f);
    }
    public void Dispose() { frame.Dispose(); ground.Dispose(); }
}
