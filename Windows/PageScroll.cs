using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Lens;

/// <summary>
/// Scrolls a page in whole pictures. Windows scrolls by moving the pixels on the screen, the light behind the page with them,
/// and paints everything again afterwards, one control after the other. Here the page is printed once on black and once on white,
/// which tells exactly how much of the light shines through every point of it. After that each frame lays the page over the light
/// at its new place, and the light itself never moves. The real page waits at the goal behind this picture. It is click-through
/// and holds no memory at rest.
/// </summary>
internal sealed class PageScroll : Control
{
    internal const double Wheel = 230;
    // After the last step the picture stays for a moment, so the next turn of the wheel or the hand starts at once.
    const double Hold = 160;
    readonly PageHost page;
    readonly Func<Rectangle, Canvas?> shoot;
    readonly Func<Rectangle, Canvas> light;
    readonly Control above;
    readonly Action<double> tick;
    // The page on black and on white.
    Canvas? dark, bright, ground, frame;
    // What the real page paints at the goal. The edges of its letters are a trace stronger, so it fades in at the end.
    Canvas? real;
    int goal, at, top, side, sheet;
    // Bars that are still filling go on while the page glides. They are not part of the pictures, every frame gets them as they are now.
    Sheet? filling;
    double length;
    bool active;
    FluidSpring way;
    FrameTime time;

    internal PageScroll(PageHost page, Func<Rectangle, Canvas?> shoot, Func<Rectangle, Canvas> light, Control above)
    {
        this.page = page; this.shoot = shoot; this.light = light; this.above = above;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        TabStop = false; Visible = false; BackColor = Color.Black;
        tick = Frame;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084) { m.Result = -1; return; } // WM_NCHITTEST -> HTTRANSPARENT
        base.WndProc(ref m);
    }

    internal bool Active => active;
    // The dock lies over the lower end of the page while its tiles are grown. It shows the same picture below them.
    internal Action? Moved, Rested;
    internal void PaintBehind(Canvas into, Point origin, Rectangle part) { if (frame != null) into.Take(frame, new(Left - origin.X, Top - origin.Y), part); }
    internal int Goal => active ? goal : -page.AutoScrollPosition.Y;
    /// <summary>Brings the given line of the page to the upper edge. Without a time it is there at once.</summary>
    internal void To(int target, double ms)
    {
        target = Math.Clamp(target, 0, Math.Max(0, page.DisplayRectangle.Height - page.ClientSize.Height));
        if (target == Goal || page.Parent is not { } window) return;
        if (!ActionButton.Motion) ms = 0;
        bool on = active;
        if (!on && !Begin(window)) { page.AutoScrollPosition = new(0, target); page.Invalidate(true); return; }
        MotionClock.SetRedraw(page, false);
        try { page.AutoScrollPosition = new(0, target); }
        finally { MotionClock.SetRedraw(page, true); }
        // The edge that belongs to Windows has not been drawn meanwhile.
        RedrawWindow(page.Handle, 0, 0, 0x0481); // INVALIDATE | ALLCHILDREN | FRAME
        goal = -page.AutoScrollPosition.Y; length = ms;
        real?.Dispose(); real = null;
        way.Aim(at, goal, Math.Max(1, ms), on); time.Reset();
        MotionClock.Subscribe(tick);
        if (ms <= 0) { way.At(0, true); Compose(goal); Invalidate(); Update(); }
    }
    bool Begin(Control window)
    {
        if (!page.IsHandleCreated || !page.Visible || page.Controls.Count != 1 || page.Controls[0] is not Sheet { IsHandleCreated: true } body) return false;
        var room = Rectangle.Intersect(new(body.Left, 0, body.Width, page.ClientSize.Height), page.ClientRectangle);
        if (room.Width <= 0 || room.Height <= 0 || body.Height <= 0) return false;
        side = room.X - body.Left; filling = body.Filling ? body : null;
        at = -page.AutoScrollPosition.Y; top = body.Top + at; sheet = body.ScaleDpi;
        body.BarsAside = filling != null;
        PageEdge.Tint(page, plain: true);
        try
        {
            dark = Paper(room.Width, body.Height, 0xFF000000); bright = Paper(room.Width, body.Height, 0xFFFFFFFF);
            Backdrop.Flat = (body, Color.Black); dark.Print(body, new(-side, 0), laid: true);
            Backdrop.Flat = (body, Color.White); bright.Print(body, new(-side, 0), laid: true);
        }
        catch (Exception e) when (e is OutOfMemoryException or ArgumentException) { Free(); return false; }
        finally { Backdrop.Flat = null; body.BarsAside = false; }
        room.Offset(page.Location);
        ground = light(room); frame = new(room.Width, room.Height);
        active = true; Compose(at); Bars();
        Bounds = room;
        if (above.Visible && window.Controls.GetChildIndex(above) == 0) window.Controls.SetChildIndex(this, 1); else BringToFront();
        Visible = true; Invalidate(); Update();
        return true;
    }

    // The plain ground is laid by several hands, the page only writes on it. The first step of the wheel waits for both pictures.
    static Canvas Paper(int w, int h, uint ink)
    {
        var paper = new Canvas(w, h, raw: true);
        Rows.Share(0, paper.H, paper.W, (top, end) => { for (int y = top; y < end; y++) paper.Row(y).Fill(ink); });
        return paper;
    }

    void Frame(double now)
    {
        if (!active || IsDisposed || page.IsDisposed) { Stop(); return; }
        double ms = time.Step(now);
        if (ms >= length + Hold) { Stop(); return; }
        int place = (int)Math.Round(way.At(ms, ms >= length));
        if (ms > length && place == goal)
        {
            if (real == null)
            {
                Compose(place);
                if (filling is { IsDisposed: false }) filling.BarsAside = true;
                try { real = shoot(Bounds); } finally { if (filling != null) filling.BarsAside = false; }
            }
            if (real == null || real.W != frame!.W || real.H != frame.H) { Bars(); return; }
            Compose(place);
            int weight = (int)(256 * Math.Clamp((ms - length) / (Hold - 40), 0, 1));
            for (int y = 0; y < frame.H; y++) Canvas.Lerp(frame.Row(y), real.Row(y), weight);
            Bars(); Invalidate(); Moved?.Invoke(); return;
        }
        if (place == at && filling == null) return;
        Compose(place); Bars(); Invalidate(); Moved?.Invoke();
    }
    void Bars()
    {
        if (filling is not { IsDisposed: false } || frame == null) return;
        var area = filling.BarArea; area.Offset(-side, top - at);
        frame.Patch(area, g => { g.TranslateTransform(-side, top - at); filling.PaintBars(g); });
    }

    void Compose(int place)
    {
        at = place;
        Rows.Share(0, frame!.H, frame.W, (first, end) =>
        {
            for (int y = first; y < end; y++)
            {
                int line = y + place - top;
                if (line < 0 || line >= dark!.H) ground!.Row(y).CopyTo(frame.Row(y)); else Lay(frame.Row(y), ground!.Row(y), dark.Row(line), bright!.Row(line));
                Canvas.Lerp(frame.Row(y), ground!.Row(y), PageEdge.Cover(frame.H - 1 - y, top + dark!.H - place - frame.H, sheet));
            }
        });
        GlassBar.Of(page)?.Lean(place);
    }
    // What the page is on black, plus as much of the light as white is brighter there than black.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static void Lay(Span<uint> row, ReadOnlySpan<uint> light, ReadOnlySpan<uint> black, ReadOnlySpan<uint> white)
    {
        var d = MemoryMarshal.AsBytes(row); var l = MemoryMarshal.AsBytes(light); var b = MemoryMarshal.AsBytes(black); var w = MemoryMarshal.AsBytes(white);
        int n = Vector<byte>.Count, i = 0; var half = new Vector<ushort>(128);
        for (; i <= d.Length - n; i += n)
        {
            var on = new Vector<byte>(b.Slice(i, n)); var through = Vector.Max(new Vector<byte>(w.Slice(i, n)), on) - on;
            Vector.Widen(through, out var t0, out var t1); Vector.Widen(new Vector<byte>(l.Slice(i, n)), out var l0, out var l1); Vector.Widen(on, out var b0, out var b1);
            var p0 = t0 * l0 + half; var p1 = t1 * l1 + half; var full = new Vector<ushort>(255);
            p0 = Vector.Min(full, b0 + Vector.ShiftRightLogical(p0 + Vector.ShiftRightLogical(p0, 8), 8)); p1 = Vector.Min(full, b1 + Vector.ShiftRightLogical(p1 + Vector.ShiftRightLogical(p1, 8), 8));
            Vector.Narrow(p0, p1).CopyTo(d.Slice(i, n));
        }
        for (; i < d.Length; i++) { int p = Math.Max(0, w[i] - b[i]) * l[i] + 128; d[i] = (byte)Math.Min(255, b[i] + (p + (p >> 8) >> 8)); }
        foreach (ref uint p in row) p |= 0xFF000000;
    }

    internal void Stop()
    {
        if (!active) return;
        active = false; filling = null;
        MotionClock.Unsubscribe(tick);
        Visible = false;
        Free();
        GlassBar.Of(page)?.Lean(null);
        if (!page.IsDisposed) Rested?.Invoke();
    }
    void Free() { dark?.Dispose(); bright?.Dispose(); ground?.Dispose(); frame?.Dispose(); real?.Dispose(); real = dark = bright = ground = frame = null; }
    protected override void OnPaint(PaintEventArgs e) => frame?.Show(e.Graphics);
    protected override void Dispose(bool disposing) { if (disposing) Stop(); base.Dispose(disposing); }
    /// <summary>Scrolls without a glide. Nothing is painted before everything stands at its new place, so the light is never seen shifted.</summary>
    internal static void Jump(ScrollableControl area, int y)
    {
        MotionClock.SetRedraw(area, false);
        try { area.AutoScrollPosition = new(-area.AutoScrollPosition.X, Math.Max(0, y)); }
        finally { MotionClock.SetRedraw(area, true); }
        RedrawWindow(area.Handle, 0, 0, 0x0581); // INVALIDATE | ALLCHILDREN | UPDATENOW | FRAME
    }
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr window, IntPtr rect, IntPtr region, uint flags);
    #if VERIFY_UI
    internal int TestAt => at;
    internal Bitmap TestFrame() => new(frame!.Image);
    #endif
}
