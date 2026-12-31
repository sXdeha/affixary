using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace Lens;

/// <summary>
/// The pictures of a moving orb are laid straight into the pixels of the stage. GDI+ needs several times as long for a
/// picture that is scaled, faded or stands between two pixels, and during a verdict that is every picture of every frame.
/// </summary>
internal static unsafe partial class Orb
{
    [ThreadStatic] static Canvas? direct;
    [ThreadStatic] static Graphics? owner;
    /// <summary>What this graphics draws goes straight into its canvas, without any transform. Windows can ask another part of
    /// the window to paint itself while a frame is being made, so nothing that is drawn with another graphics may end up here.</summary>
    internal static void Onto(Canvas? canvas, Graphics? g) { direct = canvas; owner = g; }
    static Canvas? Straight(Graphics g) => ReferenceEquals(g, owner) ? direct : null;

    // Two pixels mixed by f / 256, all four channels in two steps.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Between(uint a, uint b, uint f) =>
        ((a & 0xFF00FF) * (256 - f) + (b & 0xFF00FF) * f >> 8 & 0xFF00FF) | ((a >> 8 & 0xFF00FF) * (256 - f) + (b >> 8 & 0xFF00FF) * f & 0xFF00FF00);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Over(uint under, uint s, uint show)
    {
        if (show < 256) s = ((s & 0xFF00FF) * show >> 8 & 0xFF00FF) | ((s >> 8 & 0xFF00FF) * show & 0xFF00FF00);
        uint a = s >> 24, keep = 256 - a - (a >> 7);
        return 0xFF000000 | (s + (((under & 0xFF00FF) * keep + 0x800080 >> 8 & 0xFF00FF) | ((under >> 8 & 0xFF) * keep + 0x80 & 0xFF00)));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Blit(Canvas to, Bitmap image, float x, float y, float show, float scale)
    {
        int iw = image.Width, ih = image.Height; uint seen = (uint)Math.Clamp((int)(show * 256 + .5f), 0, 256);
        float w = iw * scale, h = ih * scale; x += (iw - w) / 2; y += (ih - h) / 2;
        int x0 = Math.Max(0, (int)MathF.Floor(x)), x1 = Math.Min(to.W, (int)MathF.Ceiling(x + w)), y0 = Math.Max(0, (int)MathF.Floor(y)), y1 = Math.Min(to.H, (int)MathF.Ceiling(y + h));
        if (x1 <= x0 || y1 <= y0 || seen == 0 || scale <= .01f) return;
        var data = image.LockBits(new(0, 0, iw, ih), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            int step = (int)(65536 / scale), start = (int)MathF.Floor(((x0 + .5f - x) / scale - .5f) * 65536);
            // Between these two places both neighbours lie inside the picture.
            int safe = start >= 0 ? x0 : x0 + (int)((-(long)start + step - 1) / step), last = Math.Min(x1, x0 + (int)Math.Max(0, (((long)(iw - 1) << 16) - 1 - start) / step + 1));
            bool exact = step == 65536 && (start & 0xFFFF) == 0;
            Rows.Share(y0, y1, x1 - x0, (top, end) =>
            {
                for (int yy = top; yy < end; yy++)
                {
                    float v = (yy + .5f - y) / scale - .5f; int v0 = (int)MathF.Floor(v); uint fv = (uint)((v - v0) * 256);
                    uint* a = v0 >= 0 && v0 < ih ? (uint*)((byte*)data.Scan0 + (long)v0 * data.Stride) : null, b = v0 + 1 >= 0 && v0 + 1 < ih && fv > 0 ? (uint*)((byte*)data.Scan0 + (long)(v0 + 1) * data.Stride) : null;
                    if (a == null && b == null) continue;
                    var row = to.Row(yy); int u = start;
                    for (int xx = x0; xx < x1; xx++, u += step)
                    {
                        int i = u >> 16; uint f = (uint)(u >> 8 & 255), s;
                        if (xx >= safe && xx < last && a != null && b != null)
                        {
                            uint p = a[i], q = a[i + 1], r = b[i], t = b[i + 1];
                            if ((p | q | r | t) == 0) continue;
                            s = Between(Between(p, q, f), Between(r, t, f), fv);
                        }
                        else if (exact && b == null) { if (i < 0 || i >= iw) continue; s = a[i]; }
                        else
                        {
                            uint At(uint* line, int n) => line != null && n >= 0 && n < iw ? line[n] : 0;
                            s = Between(Between(At(a, i), At(a, i + 1), f), Between(At(b, i), At(b, i + 1), f), fv);
                        }
                        if (s == 0) continue;
                        row[xx] = Over(row[xx], s, seen);
                    }
                }
            });
        }
        finally { image.UnlockBits(data); }
    }

    /// <summary>A thin circle of light.</summary>
    internal static void Circle(Graphics g, float cx, float cy, float r, float wide, Color ink)
    {
        if (Straight(g) is { } canvas) { g.Flush(FlushIntention.Sync); Trace(canvas, cx, cy, r, wide, ink); return; }
        using var pen = new Pen(ink, wide); g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Trace(Canvas to, float cx, float cy, float r, float wide, Color ink)
    {
        float half = wide / 2, far = r + half + .5f, near = Math.Max(0, r - half - .5f);
        Rows.Share(Math.Max(0, (int)(cy - far)), Math.Min(to.H, (int)MathF.Ceiling(cy + far)), (int)(far * 2), (head, foot) =>
        {
            for (int y = head; y < foot; y++)
            {
                float v = y + .5f - cy, rest = far * far - v * v;
                if (rest <= 0) continue;
                float outer = MathF.Sqrt(rest), inner = near * near > v * v ? MathF.Sqrt(near * near - v * v) : 0; var row = to.Row(y);
                for (int side = -1; side <= 1; side += 2)
                {
                    float from = side < 0 ? cx - outer : cx + inner, end = side < 0 ? cx - inner : cx + outer;
                    for (int x = Math.Max(0, (int)MathF.Ceiling(from - .5f)); x < Math.Min(to.W, (int)MathF.Ceiling(end - .5f)); x++)
                    {
                        float u = x + .5f - cx, cover = half + .5f - MathF.Abs(MathF.Sqrt(u * u + v * v) - r);
                        if (cover <= 0) continue;
                        int w = (int)(Math.Min(1, cover) * ink.A * 257); uint p = row[x];
                        int red = (int)(p >> 16 & 255), green = (int)(p >> 8 & 255), blue = (int)(p & 255);
                        row[x] = 0xFF000000 | (uint)(red + ((ink.R - red) * w + 32768 >> 16)) << 16 | (uint)(green + ((ink.G - green) * w + 32768 >> 16)) << 8 | (uint)(blue + ((ink.B - blue) * w + 32768 >> 16));
                    }
                }
            }
        });
    }

    // A round light that falls off softly. Its steps are finer than one shade, so no rings can be seen.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Shine(Canvas to, float cx, float cy, float rx, float ry, Color ink, float a)
    {
        const int fine = 1024;
        var fall = new int[fine + 1]; ReadOnlySpan<float> part = [0, .07f, .25f, .56f, 1];
        for (int i = 0; i <= fine; i++)
        {
            float t = (1 - MathF.Sqrt(i / (float)fine)) * 4; int k = Math.Min(3, (int)t);
            fall[i] = (int)(Math.Min(255, a) / 255f * (part[k] + (part[k + 1] - part[k]) * (t - k)) * 65536);
        }
        int y0 = Math.Max(0, (int)MathF.Floor(cy - ry)), y1 = Math.Min(to.H, (int)MathF.Ceiling(cy + ry));
        Rows.Share(y0, y1, (int)(rx * 2), (top, end) =>
        {
            for (int y = top; y < end; y++)
            {
                float v = (y + .5f - cy) / ry, rest = 1 - v * v;
                if (rest <= 0) continue;
                float half = rx * MathF.Sqrt(rest); int x0 = Math.Max(0, (int)MathF.Ceiling(cx - half - .5f)), x1 = Math.Min(to.W, (int)MathF.Floor(cx + half + .5f));
                var row = to.Row(y); float per = 1 / rx, u = (x0 + .5f - cx) * per, up = v * v;
                for (int x = x0; x < x1; x++, u += per)
                {
                    int w = fall[Math.Min(fine, (int)((u * u + up) * fine))]; uint p = row[x];
                    int r = (int)(p >> 16 & 255), g = (int)(p >> 8 & 255), b = (int)(p & 255);
                    row[x] = 0xFF000000 | (uint)(r + ((ink.R - r) * w + 32768 >> 16)) << 16 | (uint)(g + ((ink.G - g) * w + 32768 >> 16)) << 8 | (uint)(b + ((ink.B - b) * w + 32768 >> 16));
                }
            }
        });
    }
}
