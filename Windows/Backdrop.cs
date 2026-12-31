using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using static Lens.Theme;

namespace Lens;

/// <summary>An opaque picture in native memory. Rows are blended directly, and the memory is returned at once.</summary>
internal sealed unsafe class Canvas : IDisposable
{
    sealed class Block { internal IntPtr Section; internal uint* Data; internal int W, H; internal Bitmap Image = null!; }
    readonly Block block;
    uint* data;
    internal readonly int W, H;
    internal Bitmap Image => block.Image;
    // Glass keeps how much shines through every point of it. It is empty at first. Raw is for a picture that is written whole at once.
    internal Canvas(int w, int h, bool glass = false, bool raw = false)
    {
        W = Math.Max(1, w); H = Math.Max(1, h);
        if (!glass && Again(W, H) is { } found)
        {
            block = found; data = found.Data;
            if (!raw) Rows.Share(0, H, W, (top, end) => { for (int y = top; y < end; y++) Row(y).Clear(); });
            return;
        }
        var info = new Header { Size = sizeof(Header), Width = W, Height = -H, Planes = 1, Bits = 32 };
        IntPtr section = CreateDIBSection(IntPtr.Zero, ref info, 0, out var bits, IntPtr.Zero, 0);
        if (section == IntPtr.Zero) throw new OutOfMemoryException();
        data = (uint*)bits;
        block = new() { Section = section, Data = data, W = glass ? 0 : W, H = H, Image = new Bitmap(W, H, W * 4, glass ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppRgb, (IntPtr)data) };
    }

    // Windows gives fresh memory out piece by piece, which takes longer than filling it. One change of the page after the other needs
    // the same few large pictures, so the last ones wait a moment for the next change. After that the memory goes back.
    const int Large = 400_000, Spares = 5, Rest = 4000;
    static readonly List<Block> spare = [];
    static System.Threading.Timer? sweep;
    // Nobody waits for the list: while a window waits, Windows may ask it to paint.
    static Block? Again(int w, int h)
    {
        if ((long)w * h < Large || !Monitor.TryEnter(spare)) return null;
        try
        {
            int i = spare.FindLastIndex(b => b.W == w && b.H == h);
            if (i < 0) return null;
            var found = spare[i]; spare.RemoveAt(i); return found;
        }
        finally { Monitor.Exit(spare); }
    }
    static bool Keeps(Block b)
    {
        if ((long)b.W * b.H < Large || !Monitor.TryEnter(spare)) return false;
        try
        {
            if (spare.Count >= Spares) { Free(spare[0]); spare.RemoveAt(0); }
            spare.Add(b); (sweep ??= new(_ => Sweep())).Change(Rest, Timeout.Infinite);
            return true;
        }
        finally { Monitor.Exit(spare); }
    }
    internal static void Sweep()
    {
        if (!Monitor.TryEnter(spare)) { sweep?.Change(Rest, Timeout.Infinite); return; }
        try { foreach (var b in spare) Free(b); spare.Clear(); } finally { Monitor.Exit(spare); }
    }
    #if VERIFY_UI
    internal static int TestSpare { get { lock (spare) return spare.Count; } }
    #endif
    static void Free(Block b) { b.Image.Dispose(); DeleteObject(b.Section); b.Section = IntPtr.Zero; b.Data = null; }

    internal Span<uint> Row(int y) => new(data + (long)y * W, W);
    internal void CopyFrom(Canvas other)
    {
        if (other.W == W && other.H == H) Rows.Share(0, H, W, (top, end) => { long size = 4L * W * (end - top); Buffer.MemoryCopy(other.data + (long)top * W, data + (long)top * W, size, size); });
    }
    // One part of the picture is taken from another one, whose corner stands at the given place.
    internal void Take(Canvas from, Point at, Rectangle part)
    {
        part.Intersect(new(0, 0, W, H)); part.Intersect(new(at, new(from.W, from.H)));
        for (int y = part.Top; y < part.Bottom; y++) from.Row(y - at.Y)[(part.Left - at.X)..(part.Right - at.X)].CopyTo(Row(y)[part.Left..part.Right]);
    }
    internal void Clear(Rectangle part, uint ink = 0xFF000000)
    {
        part.Intersect(new(0, 0, W, H));
        for (int y = part.Top; y < part.Bottom; y++) Row(y)[part.Left..part.Right].Fill(ink);
    }
    // Draws into one part of the picture. Words need a copy of the whole picture they are written on, so they get a small one.
    internal void Patch(Rectangle area, Action<Graphics> paint, Canvas? ground = null)
    {
        var part = Rectangle.Intersect(area, new(0, 0, W, H)); if (part.Width <= 0 || part.Height <= 0) return;
        using var piece = new Canvas(part.Width, part.Height);
        for (int y = 0; y < part.Height; y++) (ground == null ? Row(part.Y + y)[part.Left..part.Right] : ground.Row(y)).CopyTo(piece.Row(y));
        using (var g = Graphics.FromImage(piece.Image)) { g.TranslateTransform(-part.X, -part.Y); paint(g); }
        for (int y = 0; y < part.Height; y++) piece.Row(y).CopyTo(Row(part.Y + y)[part.Left..part.Right]);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, Bytes, X, Y, Used, Important; }
    [DllImport("gdi32.dll")]
    static extern int SetDIBitsToDevice(IntPtr hdc, int x, int y, uint w, uint h, int sx, int sy, uint first, uint lines, void* bits, ref Header info, uint usage);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref Header info, uint usage, out IntPtr bits, IntPtr file, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] static extern bool SetViewportOrgEx(IntPtr hdc, int x, int y, IntPtr old);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr hwnd, int message, IntPtr hdc, IntPtr flags);
    // A control and everything on it is painted straight into the picture, without a copy in between.
    // When the light is in the picture already, the page does not lay it a second time.
    internal void Print(Control control, Point at, bool laid = false)
    {
        IntPtr hdc = CreateCompatibleDC(IntPtr.Zero), old = SelectObject(hdc, block.Section);
        try
        {
            if (laid) Backdrop.Laid = (control, hdc);
            SetViewportOrgEx(hdc, at.X, at.Y, IntPtr.Zero);
            SendMessageW(control.Handle, 0x0317, hdc, 0x001E); // WM_PRINT with frame, client area, ground and children
            GdiFlush();
        }
        finally { if (laid) Backdrop.Laid = null; SelectObject(hdc, old); DeleteDC(hdc); }
    }
    // The rows go to the screen as they are. Drawing the same picture through GDI+ takes several times as long.
    internal void Show(Graphics g) => Show(g, new(0, 0, W, H));
    internal void Show(Graphics g, Rectangle part, Point at = default)
    {
        part.Intersect(new(0, 0, W, H)); if (part.Width <= 0 || part.Height <= 0) return;
        var info = new Header { Size = sizeof(Header), Width = W, Height = -part.Height, Planes = 1, Bits = 32 };
        IntPtr hdc = g.GetHdc();
        int done;
        try { done = SetDIBitsToDevice(hdc, at.X + part.X, at.Y + part.Y, (uint)part.Width, (uint)part.Height, part.X, 0, 0, (uint)part.Height, data + (long)part.Y * W, ref info, 0); }
        finally { g.ReleaseHdc(hdc); }
        if (done == 0) g.DrawImage(Image, new Rectangle(at.X + part.X, at.Y + part.Y, part.Width, part.Height), part, GraphicsUnit.Pixel);
    }
    // The same rows as a glass: each one as thick as cover says, of 256.
    internal Bitmap Glass(Func<int, int> cover)
    {
        for (int y = 0; y < H; y++)
        {
            uint a = (uint)Math.Clamp(cover(y), 0, 256) * 255 / 256;
            foreach (ref uint p in Row(y))
                p = a << 24 | ((p >> 16 & 255) * a + 127) / 255 << 16 | ((p >> 8 & 255) * a + 127) / 255 << 8 | ((p & 255) * a + 127) / 255;
        }
        return new(W, H, W * 4, PixelFormat.Format32bppPArgb, (IntPtr)data);
    }
    internal Canvas Clone() { var c = new Canvas(W, H, raw: true); c.CopyFrom(this); return c; }

    // dst moves toward src by weight / 256. Eight or sixteen pixels at a time.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static void Lerp(Span<uint> dst, ReadOnlySpan<uint> src, int weight)
    {
        if (weight <= 0) return;
        if (weight >= 256) { src.CopyTo(dst); return; }
        var a = MemoryMarshal.AsBytes(dst);
        var b = MemoryMarshal.AsBytes(src);
        int n = Vector<byte>.Count, i = 0;
        var keep = new Vector<ushort>((ushort)(256 - weight));
        var take = new Vector<ushort>((ushort)weight);
        for (; i <= a.Length - n; i += n)
        {
            Vector.Widen(new Vector<byte>(a.Slice(i, n)), out var a0, out var a1);
            Vector.Widen(new Vector<byte>(b.Slice(i, n)), out var b0, out var b1);
            Vector.Narrow(Vector.ShiftRightLogical(a0 * keep + b0 * take, 8), Vector.ShiftRightLogical(a1 * keep + b1 * take, 8)).CopyTo(a.Slice(i, n));
        }
        for (; i < a.Length; i++) a[i] = (byte)((a[i] * (256 - weight) + b[i] * weight) >> 8);
    }

    // Glass is laid over dst, with show / 256 of its strength.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static void Cover(Span<uint> dst, ReadOnlySpan<uint> glass, int show)
    {
        if (show <= 0) return;
        int n = Vector<uint>.Count, x = 0; show = Math.Min(show, 256);
        var seen = new Vector<ushort>((ushort)show); var full = new Vector<ushort>(255); var half = new Vector<ushort>(128);
        for (; x <= dst.Length - n; x += n)
        {
            var s = new Vector<uint>(glass[x..]); if (s == Vector<uint>.Zero) continue;
            var a = Vector.ShiftRightLogical(s, 24); a |= Vector.ShiftLeft(a, 8); a |= Vector.ShiftLeft(a, 16);
            Vector.Widen(Vector.AsVectorByte(s), out var s0, out var s1); Vector.Widen(Vector.AsVectorByte(a), out var a0, out var a1);
            Vector.Widen(Vector.AsVectorByte(new Vector<uint>(dst[x..])), out var d0, out var d1);
            if (show < 256)
            {
                s0 = Vector.ShiftRightLogical(s0 * seen, 8); s1 = Vector.ShiftRightLogical(s1 * seen, 8);
                a0 = Vector.ShiftRightLogical(a0 * seen, 8); a1 = Vector.ShiftRightLogical(a1 * seen, 8);
            }
            d0 = d0 * (full - a0) + half; d1 = d1 * (full - a1) + half;
            d0 = Vector.Min(full, s0 + Vector.ShiftRightLogical(d0 + Vector.ShiftRightLogical(d0, 8), 8)); d1 = Vector.Min(full, s1 + Vector.ShiftRightLogical(d1 + Vector.ShiftRightLogical(d1, 8), 8));
            Vector.AsVectorUInt32(Vector.Narrow(d0, d1)).CopyTo(dst[x..]);
        }
        for (; x < dst.Length; x++)
        {
            uint s = glass[x], d = dst[x], a = (s >> 24) * (uint)show >> 8, made = 0;
            for (int c = 0; c < 32; c += 8) { uint p = (d >> c & 255) * (255 - a) + 128; made |= Math.Min(255, ((s >> c & 255) * (uint)show >> 8) + (p + (p >> 8) >> 8)) << c; }
            dst[x] = made;
        }
    }

    // dst moves toward "under plus what src has more or less than its own ground". Where src is only ground nothing is drawn.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static void Carry(Span<uint> dst, ReadOnlySpan<uint> under, ReadOnlySpan<uint> src, ReadOnlySpan<uint> ground, int weight)
    {
        weight = Math.Clamp(weight, 0, 256);
        var d = MemoryMarshal.AsBytes(dst); var u = MemoryMarshal.AsBytes(under); var s = MemoryMarshal.AsBytes(src); var g = MemoryMarshal.AsBytes(ground);
        int n = Vector<byte>.Count, i = 0;
        var most = new Vector<short>(255); var take = new Vector<ushort>((ushort)weight); var keep = new Vector<ushort>((ushort)(256 - weight));
        for (; i <= d.Length - n; i += n)
        {
            var sv = new Vector<byte>(s.Slice(i, n)); var gv = new Vector<byte>(g.Slice(i, n));
            if (sv == gv) continue;
            var dv = new Vector<byte>(d.Slice(i, n)); var same = Vector.AsVectorByte(Vector.Equals(Vector.AsVectorUInt32(sv), Vector.AsVectorUInt32(gv)));
            Vector.Widen(sv, out var s0, out var s1); Vector.Widen(gv, out var g0, out var g1);
            Vector.Widen(new Vector<byte>(u.Slice(i, n)), out var u0, out var u1); Vector.Widen(dv, out var d0, out var d1);
            var t0 = Vector.AsVectorUInt16(Vector.Min(most, Vector.Max(Vector<short>.Zero, Vector.AsVectorInt16(u0) + Vector.AsVectorInt16(s0) - Vector.AsVectorInt16(g0))));
            var t1 = Vector.AsVectorUInt16(Vector.Min(most, Vector.Max(Vector<short>.Zero, Vector.AsVectorInt16(u1) + Vector.AsVectorInt16(s1) - Vector.AsVectorInt16(g1))));
            var made = Vector.Narrow(Vector.ShiftRightLogical(d0 * keep + t0 * take, 8), Vector.ShiftRightLogical(d1 * keep + t1 * take, 8));
            Vector.ConditionalSelect(same, dv, made).CopyTo(d.Slice(i, n));
        }
        for (; i < d.Length; i++)
        {
            if (src[i / 4] == ground[i / 4]) continue;
            int goal = Math.Clamp(u[i] + s[i] - g[i], 0, 255);
            d[i] = (byte)((d[i] * (256 - weight) + goal * weight) >> 8);
        }
    }

    // The same for lines that travel far: a full letter or a button keeps its own colour, only what lets the light through takes the light of the new place.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static void Stand(Span<uint> dst, ReadOnlySpan<uint> under, ReadOnlySpan<uint> src, ReadOnlySpan<uint> ground, int weight)
    {
        int n = Vector<uint>.Count;
        for (int x = 0; x < dst.Length; x++)
        {
            if (x <= dst.Length - n && new Vector<uint>(src[x..]) == new Vector<uint>(ground[x..])) { x += n - 1; continue; }
            uint s = src[x], g = ground[x], u = under[x], d = dst[x];
            if (s == g) continue;
            int far = 0;
            for (int c = 0; c < 24; c += 8) far = Math.Max(far, Math.Abs((int)(s >> c & 255) - (int)(g >> c & 255)));
            int lets = Math.Max(0, 64 - far); uint made = 0xFF000000;
            for (int c = 0; c < 24; c += 8)
            {
                int goal = Math.Clamp((int)(s >> c & 255) + ((int)(u >> c & 255) - (int)(g >> c & 255)) * lets / 64, 0, 255), old = (int)(d >> c & 255);
                made |= (uint)(old + ((goal - old) * weight >> 8)) << c;
            }
            dst[x] = made;
        }
    }

    public void Dispose()
    {
        if (data == null) return;
        data = null;
        if (!Keeps(block)) Free(block);
    }
}

/// <summary>
/// The soft light behind every page. It is drawn once per color with noise, so a dark OLED panel shows no rings,
/// and every control paints its own part of it. That is what makes buttons look transparent. Nothing runs while idle.
/// </summary>
internal sealed class Backdrop : IDisposable
{
    // The light between two colors is mixed once per frame and shared by everything that stands on it.
    Canvas? now, old, mid;
    float mixed = -1;
    (Color Ink, int Dpi) key = (Color.Empty, 0);
    internal Point Center { get; private set; }
    internal Color Ink => key.Ink;
    float mix = 1;
    bool moved, making;
    #if VERIFY_UI
    internal static Action<Backdrop>? TestMaking;
    #endif

    internal static Color Shade(Color ink, float strength) => Color.FromArgb(
        (int)(ink.R * strength), (int)(ink.G * strength), (int)(ink.B * strength));

    // Every light since the last rest, with the place where it stood. What none of them has reached looks the same all the time.
    readonly List<(Point At, int Strong)> stood = [];
    bool rested = true;
    static int Strong(Color ink) => Math.Max(ink.R, Math.Max(ink.G, ink.B));
    void Stood() { if (rested) stood.Clear(); rested = false; if (now != null) stood.Add((Center, Strong(key.Ink))); }
    // Whether more than half a shade of the light falls on this part of the window.
    internal bool Reaches(Rectangle area)
    {
        if (now == null) return false;
        float rx = now.W / 2f, ry = now.H / 2f;
        bool Falls(Point at, int strong)
        {
            float x = (Math.Clamp(at.X, area.Left, area.Right) - at.X) / rx, y = (Math.Clamp(at.Y, area.Top, area.Bottom) - at.Y) / ry, r = x * x + y * y;
            return r < 1 && strong * (1 - r) * (1 - r) >= .5f;
        }
        if (Falls(Center, Strong(key.Ink))) return true;
        foreach (var (at, strong) in stood) if (Falls(at, strong)) return true;
        return false;
    }

    // Returns true when the color changed and a blend from the old light is possible.
    internal bool Set(Color ink, int dpi, Point center, int width = 1040, int height = 660)
    {
        if (key == (ink, dpi) && now != null)
        {
            if (center != Center) { moved = true; Stood(); }
            Center = center; return false;
        }
        // While it is drawn Windows may ask the window to paint, so the light on screen stays whole until the new one is there.
        if (making) return false;
        Canvas made; making = true;
        try
        {
            made = Light(ink, dpi * width / 96, dpi * height / 96);
            #if VERIFY_UI
            TestMaking?.Invoke(this);
            #endif
        }
        finally { making = false; }
        Stood();
        // In the orb look the light stands behind the orb, wherever the page has put it.
        if (now != null && center != Center) moved = true;
        Center = center;
        bool blend = now != null && key.Dpi == dpi;
        old?.Dispose(); old = blend ? now : null;
        mixed = -1;
        if (!blend) now?.Dispose();
        key = (ink, dpi);
        now = made;
        mix = 1;
        return blend;
    }
    internal void Reset() { now?.Dispose(); old?.Dispose(); mid?.Dispose(); now = old = mid = null; mix = 1; mixed = -1; }
    // Returns true while the color is changing, so nothing is painted again for a light that stays the same.
    internal bool Blend(float t)
    {
        bool changing = old != null || moved;
        mix = Math.Clamp(t, 0, 1);
        if (mix >= 1) { old?.Dispose(); mid?.Dispose(); old = mid = null; moved = false; rested = true; }
        return changing;
    }
    Canvas Mixed()
    {
        if (mid == null || mid.W != now!.W || mid.H != now.H) { mid?.Dispose(); mid = new Canvas(now!.W, now.H, raw: true); mixed = -1; }
        if (mixed == mix) return mid;
        mixed = mix;
        int weight = (int)(256 * mix); Canvas into = mid, before = old!, after = now;
        Rows.Share(0, into.H, into.W, (top, end) => { for (int y = top; y < end; y++) { before.Row(y).CopyTo(into.Row(y)); Canvas.Lerp(into.Row(y), after.Row(y), weight); } });
        return mid;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static Canvas Light(Color ink, int w, int h)
    {
        var c = new Canvas(w, h, raw: true);
        float cx = w / 2f, cy = h / 2f;
        Rows.Share(0, h, w, (top, end) =>
        {
            for (int y = top; y < end; y++)
            {
                var row = c.Row(y);
                // A fixed sequence for every row keeps every drawing of the same light identical, whoever draws it.
                uint seed = (uint)(y + 1) * 2654435761; seed = (seed ^ seed >> 15) * 2246822519 | 1;
                float dy = (y + .5f - cy) / cy; dy *= dy;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + .5f - cx) / cx, r = dx * dx + dy;
                    if (r >= 1) { row[x] = 0xFF000000; continue; }
                    float f = (1 - r) * (1 - r);
                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    float n = (seed & 0xFFFF) / 65536f;
                    row[x] = 0xFF000000 | (uint)(ink.R * f + n) << 16 | (uint)(ink.G * f + n) << 8 | (uint)(ink.B * f + n);
                }
            }
        }, heavy: true);
        return c;
    }

    // While this is set the light under one page is a plain color, so that page can be printed without it. Everything else keeps
    // its light: Windows may ask any other part of the window to paint in the middle of the printing.
    internal static (Control Page, Color Ink)? Flat;
    // A part of the window that follows a change of color, printed into a finished picture.
    internal static Control? Settled;
    internal Canvas? Copy() => now?.Clone();
    // The finished light copied into an empty picture whose corner stands at the given place.
    internal void Fill(Canvas into, Point at)
    {
        if (now == null) return;
        int x = Center.X - now.W / 2 - at.X, y = Center.Y - now.H / 2 - at.Y;
        int x0 = Math.Max(0, x), x1 = Math.Min(into.W, x + now.W);
        if (x1 <= x0) return;
        for (int row = Math.Max(0, y); row < Math.Min(into.H, y + now.H); row++) now.Row(row - y)[(x0 - x)..(x1 - x)].CopyTo(into.Row(row)[x0..x1]);
    }
    // The same for one part of a picture, with black around the light.
    internal void Fill(Canvas into, Point at, Rectangle part, bool live)
    {
        into.Clear(part);
        if (now != null) into.Take(Shown(live), new(Center.X - now.W / 2 - at.X, Center.Y - now.H / 2 - at.Y), part);
    }
    Canvas Shown(bool live) => live && old != null && mix < 1 && old.W == now!.W && old.H == now.H ? Mixed() : now!;
    // The menu and the dock follow a change of color. The page itself is always drawn finished, its transition covers it.
    internal void Paint(Graphics g, Point at, bool live = false, bool straight = false)
    {
        if (now == null) { g.Clear(Black); return; }
        int x = Center.X - now.W / 2 - at.X, y = Center.Y - now.H / 2 - at.Y;
        if (!straight || !g.TransformElements.IsIdentity) { g.Clear(Black); g.DrawImageUnscaled(Shown(live).Image, x, y); return; }
        // On a window the rows go there as they are, and black only where the light ends. No point is painted twice.
        var seen = g.VisibleClipBounds;
        var room = Rectangle.FromLTRB((int)MathF.Floor(seen.Left), (int)MathF.Floor(seen.Top), (int)MathF.Ceiling(seen.Right), (int)MathF.Ceiling(seen.Bottom));
        var lit = Rectangle.Intersect(room, new(x, y, now.W, now.H));
        if (lit.Width <= 0 || lit.Height <= 0) { g.Clear(Black); return; }
        if (lit != room)
        {
            using var dark = new SolidBrush(Black);
            g.FillRectangle(dark, room.X, room.Y, room.Width, lit.Y - room.Y); g.FillRectangle(dark, room.X, lit.Bottom, room.Width, room.Bottom - lit.Bottom);
            g.FillRectangle(dark, room.X, lit.Y, lit.X - room.X, lit.Height); g.FillRectangle(dark, lit.Right, lit.Y, room.Right - lit.Right, lit.Height);
        }
        Shown(live).Show(g, new(lit.X - x, lit.Y - y, lit.Width, lit.Height), new(x, y));
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, Sheet> dialogs = [];
    // The same light in a dialog. The form shows the part around its page.
    internal static void Behind(Form form, Sheet page, int y, Color? ink = null)
    {
        var light = new Backdrop();
        int wide = form.ClientSize.Width * 96 / page.ScaleDpi;
        light.Set(Shade(ink ?? Gold, .16f), page.ScaleDpi, new(form.ClientSize.Width / 2, page.Px(y)), wide * 5 / 4, 400);
        page.Light = light; page.Origin = page.Location;
        page.Disposed += (_, _) => light.Dispose();
        if (!dialogs.TryGetValue(form, out _))
            form.Paint += (_, e) => { if (dialogs.TryGetValue(form, out var now) && now is { IsDisposed: false, Light: { } l }) l.Paint(e.Graphics, Point.Empty); };
        dialogs.AddOrUpdate(form, page);
    }

    // The page that is just being printed into a picture with the light in it. Another painting of the same page has its own ground.
    internal static (Control Page, IntPtr Dc)? Laid;
    static bool Lies(Graphics g, Control c)
    {
        if (Laid is not { } done || done.Page != c) return false;
        IntPtr dc = g.GetHdc(); g.ReleaseHdc(dc);
        return dc == done.Dc;
    }
    // Finds the light behind a control. Pages outside the main window keep their flat color. A control that is being painted
    // or printed gives its own surface and says so: straight.
    internal static void Under(Graphics g, Control c, Color flat, bool straight = false)
    {
        if (!Lies(g, c)) Ground(g, c, flat, straight);
        // Cards and choice bars of the page belong to the background of everything that stands on them.
        if (c is Sheet self) self.PaintUnder(g);
        else if (c.Parent is Sheet page)
        {
            var saved = g.Save();
            g.TranslateTransform(-c.Left, -c.Top);
            page.PaintUnder(g);
            g.Restore(saved);
        }
    }
    static void Ground(Graphics g, Control c, Color flat, bool straight)
    {
        int x = 0, y = 0;
        bool page = false;
        for (Control? p = c; p != null; p = p.Parent)
        {
            if (Flat is { } plain && plain.Page == p) { g.Clear(plain.Ink); return; }
            page |= p is PageHost || p == Settled;
            if (p is Form) { if (p is Home { Light: { } light }) { light.Paint(g, new(x, y), !page, straight); return; } if (p is Form box && dialogs.TryGetValue(box, out var now) && now is { IsDisposed: false, Light: { } lit }) { lit.Paint(g, new(x, y), straight: straight); return; } break; }
            if (p is Sheet { Light: { } own } s) { var at = s.Parent == null ? s.Origin : s.Location; own.Paint(g, new(x + at.X, y + at.Y), straight: straight); return; }
            x += p.Left; y += p.Top;
        }
        g.Clear(flat);
    }
    public void Dispose() { now?.Dispose(); old?.Dispose(); mid?.Dispose(); now = old = mid = null; }
}

// A page that goes on below its area fades into the light there, so no line is cut in half. At its end nothing is covered.
internal static class PageEdge
{
    // How much of the light covers a row, of 256. The last rows before the end of the page come free one after the other.
    internal static int Cover(int toEdge, int hidden, int dpi)
    {
        double reach = 30 * dpi / 96d;
        if (hidden <= 0 || toEdge < 0 || toEdge >= reach) return 0;
        double t = 1 - toEdge / reach;
        return (int)Math.Round(256 * t * t * (3 - 2 * t) * Math.Min(1, hidden / reach));
    }
    // The last thing every control of a page paints.
    internal static void Soften(Graphics g, Control c)
    {
        if (Backdrop.Flat != null) return;
        int x = 0, y = 0;
        for (Control? p = c; p?.Parent is { } parent; p = parent)
        {
            x += p.Left; y += p.Top;
            if (parent is not PageHost area) continue;
            if (p is Sheet page && area.Parent is Home { Light: { } light })
                Paint(g, light, new(x, y, c.Width, c.Height), area.Location, area.ClientSize.Height, page.Bottom - area.ClientSize.Height, page.ScaleDpi);
            return;
        }
    }
    // Windows paints the fields itself, so their colors go toward the dark there. Plain gives them back for a picture of the whole page.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextBox, Ink> fields = [];
    sealed class Ink { internal Color Fore, Back, SetFore, SetBack; }
    internal static void Tint(PageHost area, bool plain = false)
    {
        if (area.Controls.Count != 1 || area.Controls[0] is not Sheet page || area.Parent is not Home) return;
        int height = area.ClientSize.Height, hidden = page.Bottom - height;
        foreach (Control c in page.Controls)
        {
            if (c is not TextBox field) continue;
            float cover = plain ? 0 : Cover(Math.Max(0, height - page.Top - field.Top - field.Height / 2), hidden, page.ScaleDpi) / 256f;
            if (!fields.TryGetValue(field, out var ink)) { if (cover == 0) continue; fields.Add(field, ink = new()); }
            // A color that somebody else has given it since is its new own color.
            if (field.ForeColor != ink.SetFore) ink.Fore = field.ForeColor;
            if (field.BackColor != ink.SetBack) ink.Back = field.BackColor;
            ink.SetFore = Obsidian.Mix(ink.Fore, Obsidian.Void, cover); ink.SetBack = Obsidian.Mix(ink.Back, Obsidian.Void, cover);
            if (field.ForeColor != ink.SetFore) field.ForeColor = ink.SetFore;
            if (field.BackColor != ink.SetBack) field.BackColor = ink.SetBack;
        }
    }
    // The part of the light over one control. Its place is told from the corner of the page area.
    internal static void Paint(Graphics g, Backdrop light, Rectangle at, Point area, int height, int hidden, int dpi)
    {
        int top = Math.Max(at.Top, height - 30 * dpi / 96 - 1), end = Math.Min(at.Bottom, height);
        if (hidden <= 0 || end <= top || at.Width <= 0 || !g.IsVisible(new Rectangle(0, top - at.Y, at.Width, end - top))) return;
        using var veil = new Canvas(at.Width, end - top);
        light.Fill(veil, new(area.X + at.X, area.Y + top));
        using var glass = veil.Glass(row => Cover(height - 1 - top - row, hidden, dpi));
        var saved = g.Save();
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(glass, new Rectangle(0, top - at.Y, veil.W, veil.H), 0, 0, veil.W, veil.H, GraphicsUnit.Pixel);
        g.Restore(saved);
    }
}

// The page area. It shows the light and never erases to a flat color first.
internal sealed class PageHost : Panel
{
    // It shows nothing but the light beside the page, which is laid in one go. A picture in between would be as large as the window.
    internal PageHost() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); }
    protected override void OnPaintBackground(PaintEventArgs e) => Backdrop.Under(e.Graphics, this, BackColor, straight: true);
    // A page only ever moves up and down. The bar of Windows at the lower edge would appear for the few pixels the other bar takes.
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0083) { int style = GetWindowLongW(Handle, -16); if ((style & 0x00100000) != 0) _ = SetWindowLongW(Handle, -16, style & ~0x00100000); }
        base.WndProc(ref m);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr window, int index, int value);
    // The light stays still while the page moves over it, whoever has moved the page.
    internal PageScroll? Glide;
    internal Action? Moved;
    protected override void OnControlAdded(ControlEventArgs e) { base.OnControlAdded(e); if (e.Control is { } c) c.LocationChanged += (_, _) => { Moved?.Invoke(); PageEdge.Tint(this); if (Glide is not { Active: true }) Invalidate(true); }; }
    protected override void OnSizeChanged(EventArgs e) { Glide?.Stop(); base.OnSizeChanged(e); }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); PageEdge.Tint(this); }
    // Windows brings the focused control back into view after every layout, also when the player has just scrolled away from it.
    // Only a key that moves the focus may move the page.
    protected override Point ScrollToControl(Control active)
    {
        if (!Steps()) return DisplayRectangle.Location;
        Glide?.Stop();
        return base.ScrollToControl(active);
    }
    static bool Steps() { foreach (int key in (ReadOnlySpan<int>)[0x09, 0x25, 0x26, 0x27, 0x28]) if (GetKeyState(key) < 0) return true; return false; } // Tab and the arrows
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetKeyState(int key);
    protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(true); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Glide == null || !VerticalScroll.Visible) { base.OnMouseWheel(e); Invalidate(true); return; }
        if (e is HandledMouseEventArgs seen) seen.Handled = true;
        Glide.To(Glide.Goal - e.Delta, PageScroll.Wheel);
    }
}
