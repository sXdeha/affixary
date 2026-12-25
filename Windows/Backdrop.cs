using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using static Lens.Theme;

namespace Lens;

/// <summary>An opaque picture in native memory. Rows are blended directly, and the memory is returned at once.</summary>
internal sealed unsafe class Canvas : IDisposable
{
    uint* data;
    IntPtr section;
    internal readonly int W, H;
    internal readonly Bitmap Image;
    internal Canvas(int w, int h)
    {
        W = Math.Max(1, w); H = Math.Max(1, h);
        var info = new Header { Size = sizeof(Header), Width = W, Height = -H, Planes = 1, Bits = 32 };
        section = CreateDIBSection(IntPtr.Zero, ref info, 0, out var bits, IntPtr.Zero, 0);
        if (section == IntPtr.Zero) throw new OutOfMemoryException();
        data = (uint*)bits;
        Image = new Bitmap(W, H, W * 4, PixelFormat.Format32bppRgb, (IntPtr)data);
    }
    internal Span<uint> Row(int y) => new(data + (long)y * W, W);
    internal void CopyFrom(Canvas other)
    {
        if (other.W == W && other.H == H) Buffer.MemoryCopy(other.data, data, 4L * W * H, 4L * W * H);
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
    internal void Print(Control control, Point at)
    {
        IntPtr hdc = CreateCompatibleDC(IntPtr.Zero), old = SelectObject(hdc, section);
        try
        {
            SetViewportOrgEx(hdc, at.X, at.Y, IntPtr.Zero);
            SendMessageW(control.Handle, 0x0317, hdc, 0x001E); // WM_PRINT with frame, client area, ground and children
            GdiFlush();
        }
        finally { SelectObject(hdc, old); DeleteDC(hdc); }
    }
    // The rows go to the screen as they are. Drawing the same picture through GDI+ takes several times as long.
    internal void Show(Graphics g)
    {
        var info = new Header { Size = sizeof(Header), Width = W, Height = -H, Planes = 1, Bits = 32 };
        IntPtr hdc = g.GetHdc();
        int done;
        try { done = SetDIBitsToDevice(hdc, 0, 0, (uint)W, (uint)H, 0, 0, 0, (uint)H, data, ref info, 0); }
        finally { g.ReleaseHdc(hdc); }
        if (done == 0) g.DrawImageUnscaled(Image, 0, 0);
    }
    internal Canvas Clone() { var c = new Canvas(W, H); c.CopyFrom(this); return c; }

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
        Image.Dispose();
        DeleteObject(section);
        section = IntPtr.Zero; data = null;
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

    // Returns true when the color changed and a blend from the old light is possible.
    internal bool Set(Color ink, int dpi, Point center, int width = 1040, int height = 660)
    {
        if (key == (ink, dpi) && now != null)
        {
            if (center != Center) moved = true;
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
        if (mix >= 1) { old?.Dispose(); mid?.Dispose(); old = mid = null; moved = false; }
        return changing;
    }
    Canvas Mixed()
    {
        if (mid == null || mid.W != now!.W || mid.H != now.H) { mid?.Dispose(); mid = new Canvas(now!.W, now.H); mixed = -1; }
        if (mixed == mix) return mid;
        mixed = mix;
        mid.CopyFrom(old!);
        for (int y = 0; y < mid.H; y++) Canvas.Lerp(mid.Row(y), now.Row(y), (int)(256 * mix));
        return mid;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal static Canvas Light(Color ink, int w, int h)
    {
        var c = new Canvas(w, h);
        // A fixed sequence keeps every drawing of the same light identical.
        uint seed = 2463534242;
        float cx = w / 2f, cy = h / 2f;
        for (int y = 0; y < h; y++)
        {
            var row = c.Row(y);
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
    // The menu and the dock follow a change of color. The page itself is always drawn finished, its transition covers it.
    internal void Paint(Graphics g, Point at, bool live = false)
    {
        g.Clear(Black);
        if (now == null) return;
        int x = Center.X - now.W / 2 - at.X, y = Center.Y - now.H / 2 - at.Y;
        g.DrawImageUnscaled((live && old != null && mix < 1 && old.W == now.W && old.H == now.H ? Mixed() : now).Image, x, y);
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

    // Finds the light behind a control. Pages outside the main window keep their flat color.
    internal static void Under(Graphics g, Control c, Color flat)
    {
        Ground(g, c, flat);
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
    static void Ground(Graphics g, Control c, Color flat)
    {
        int x = 0, y = 0;
        bool page = false;
        for (Control? p = c; p != null; p = p.Parent)
        {
            if (Flat is { } plain && plain.Page == p) { g.Clear(plain.Ink); return; }
            page |= p is PageHost || p == Settled;
            if (p is Form) { if (p is Home { Light: { } light }) { light.Paint(g, new(x, y), !page); return; } if (p is Form box && dialogs.TryGetValue(box, out var now) && now is { IsDisposed: false, Light: { } lit }) { lit.Paint(g, new(x, y)); return; } break; }
            if (p is Sheet { Light: { } own } s) { var at = s.Parent == null ? s.Origin : s.Location; own.Paint(g, new(x + at.X, y + at.Y)); return; }
            x += p.Left; y += p.Top;
        }
        g.Clear(flat);
    }
    public void Dispose() { now?.Dispose(); old?.Dispose(); mid?.Dispose(); now = old = mid = null; }
}

// The page area. It shows the light and never erases to a flat color first.
internal sealed class PageHost : Panel
{
    internal PageHost() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); }
    protected override void OnPaintBackground(PaintEventArgs e) => Backdrop.Under(e.Graphics, this, BackColor);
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
    protected override void OnControlAdded(ControlEventArgs e) { base.OnControlAdded(e); if (e.Control is { } c) c.LocationChanged += (_, _) => { Moved?.Invoke(); if (Glide is not { Active: true }) Invalidate(true); }; }
    protected override void OnSizeChanged(EventArgs e) { Glide?.Stop(); base.OnSizeChanged(e); }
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
