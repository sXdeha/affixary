using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using static Lens.Theme;
namespace Lens;

// The window has no title bar of Windows. The page begins at its upper edge, the empty part of the menu moves it, and three
// buttons of our own stand in the corner. Sides, lower edge, shadow, snapping and the system menu stay those of Windows.
internal sealed partial class Home
{
    FrameButton[] corner = [];
    bool Framed => FormBorderStyle == FormBorderStyle.Sizable;
    static int Edge(int dpi) => GetSystemMetricsForDpi(33, dpi) + GetSystemMetricsForDpi(92, dpi);

    protected override Size SizeFromClientSize(Size inner)
    {
        if (!Framed) return base.SizeFromClientSize(inner);
        int edge = Edge(DeviceDpi);
        return new(inner.Width + 2 * edge, inner.Height + edge);
    }
    // The size of the page is asked for, but the framework adds the height of a title bar that is not there. The page would end above the lower edge.
    protected override void SetClientSizeCore(int x, int y)
    {
        base.SetClientSizeCore(x, y);
        if (Framed && IsHandleCreated) Size = SizeFromClientSize(new(x, y));
    }
    // Windows works out the sides as always. Only the upper edge is given to the page.
    void Frameless(ref Message m)
    {
        int top = Marshal.ReadInt32(m.LParam, 4);
        base.WndProc(ref m);
        Marshal.WriteInt32(m.LParam, 4, top + (IsZoomed(Handle) ? Edge(DeviceDpi) : 0));
    }
    // What lies under the pointer where no control answers: the upper edge, the button that fills the monitor, or the bar.
    int HitFrame(Point at)
    {
        int band = Math.Max(4, DeviceDpi * 6 / 96), side = band * 3;
        if (WindowState == FormWindowState.Normal && at.Y < band) return at.X < side ? 13 : at.X >= ClientSize.Width - side ? 14 : 12;
        if (corner.Length > 0 && corner[1].Visible && corner[1].Bounds.Contains(at)) return 9;
        return nav is { IsDisposed: false } && at.Y < nav.Height ? 2 : 1;
    }
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref Track track);
    struct Track { public int Size, Flags; public IntPtr Window; public int Hover; }

    // The middle button belongs to the frame, so Windows can show its places for a window over it.
    bool FrameMouse(ref Message m)
    {
        if (corner.Length == 0) return false;
        bool over = m.WParam.ToInt64() == 9;
        switch (m.Msg)
        {
            case 0x00A0: // NCMOUSEMOVE
                corner[1].Hover(over);
                if (over) { var track = new Track { Size = Marshal.SizeOf<Track>(), Flags = 0x12, Window = Handle }; TrackMouseEvent(ref track); }
                return false;
            case 0x02A2: corner[1].Hover(false); return false; // NCMOUSELEAVE
            case 0x00A1 when over: corner[1].Press(true); return true;
            case 0x00A2 when over: { bool was = corner[1].Pressed; corner[1].Press(false); if (was) { pressedAt = new(Cursor.Position, Size.Empty); corner[1].Run(); } return true; }
            case 0x00A3 when over: return true;
            default: return false;
        }
    }
    void PlaceCorner()
    {
        if (!Framed && corner.Length == 0
        #if VERIFY_UI
            && !TestCorner
        #endif
        ) return;
        if (corner.Length == 0)
        {
            void System(int what) => SendMessage(Handle, 0x0112, what, IntPtr.Zero);
            corner = [new(FrameButton.Part.Least, () => System(0xF020)), new(FrameButton.Part.Most, () => System(On ? 0xF120 : 0xF030)), new(FrameButton.Part.Close, Close)];
            foreach (var b in corner) Controls.Add(b);
        }
        int w = D(CornerStep), h = D(Compact ? 28 : 32), top = (D(NavHeight) - h) / 2, right = Extent.Width - D(CornerEdge);
        for (int i = 0; i < 3; i++)
        {
            var b = corner[i];
            b.Dpi = UiDpi; b.Bounds = new(right - (3 - i) * w, top, w, h);
            b.AccessibleName = i == 0 ? Words.WindowLeast : i == 1 ? On ? Words.WindowBack : Words.WindowMost : Words.WindowClose;
            if (hints.GetToolTip(b) != b.AccessibleName) hints.SetToolTip(b, b.AccessibleName);
            b.BringToFront();
        }
        corner[1].Turn(On);
    }
    bool On => fills ?? WindowState == FormWindowState.Maximized;
    int CornerStep => Compact ? 28 : 36;
    int CornerEdge => Compact ? 6 : 12;
    // The room the buttons need at the right end of the menu.
    int CornerRoom => corner.Length > 0 || Framed ? CornerEdge + 3 * CornerStep + (Compact ? 6 : 8) : 0;
    #if VERIFY_UI
    internal bool TestCorner;
    internal Session TestApp => app;
    internal IReadOnlyList<FrameButton> Corner => corner;
    internal int TestHit(Point at) => HitFrame(at);
    #endif
}

/// <summary>
/// One button of the window. In the orb look it is forged from the metal of the accent, in the black look it is a thin line.
/// The blade sinks, the four corners spread, the two blades turn once around each other.
/// </summary>
internal sealed class FrameButton : Control
{
    internal enum Part { Least, Most, Close }
    struct Pull
    {
        internal double X, V, Goal;
        internal void Step(double dt, double speed, double damping) { V += (speed * speed * (Goal - X) - 2 * damping * speed * V) * dt; X += V * dt; }
        internal readonly bool Rests => Math.Abs(Goal - X) < .002 && Math.Abs(V) < .04;
        internal void Land() { X = Goal; V = 0; }
    }
    readonly Part part;
    readonly Action run;
    readonly Action<double> tick;
    Pull light, press, turn, move;
    double last = -1;
    bool moving, hover;
    internal bool Pressed { get; private set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Dpi { get; set; } = 96;
    internal FrameButton(Part what, Action pressed)
    {
        part = what; run = pressed; tick = Frame;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
        TabStop = false; AccessibleRole = AccessibleRole.PushButton; BackColor = Color.Black;
    }
    #if VERIFY_UI
    internal bool Moving => moving;
    internal (double Light, double Move, double Turn) TestState => (light.X, move.X, turn.X);
    #endif
    // The middle one is answered by the frame of the window.
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084 && part == Part.Most && FindForm() is Home { FormBorderStyle: FormBorderStyle.Sizable }) { m.Result = (IntPtr)(-1); return; }
        base.WndProc(ref m);
    }
    internal void Run() => run();
    internal void Hover(bool on)
    {
        if (hover == on) return;
        hover = on; light.Goal = move.Goal = on ? 1 : 0;
        if (!on) { Pressed = false; press.Goal = 0; }
        Wake();
    }
    internal void Press(bool on)
    {
        if (Pressed == on) return;
        Pressed = on; press.Goal = on ? 1 : 0;
        if (on) Chime.Touch(Forge.Slot);
        Wake();
    }
    // Whether the window fills the monitor. The corners of the frame turn inside out.
    internal void Turn(bool filled) { double goal = filled ? 1 : 0; if (turn.Goal == goal) return; turn.Goal = goal; Wake(); }
    void Wake()
    {
        if (!ActionButton.Motion || !Visible || !IsHandleCreated) { Land(); return; }
        if (moving) return;
        moving = true; last = -1; MotionClock.Subscribe(tick);
    }
    internal void Arrive() { hover = Pressed = false; light.Goal = move.Goal = press.Goal = 0; Land(); }
    void Land() { light.Land(); press.Land(); turn.Land(); move.Land(); Stop(); Invalidate(); }
    void Stop() { if (!moving) return; moving = false; MotionClock.Unsubscribe(tick); }
    void Frame(double now)
    {
        if (IsDisposed || !Visible) { Stop(); return; }
        double span = last < 0 ? 0 : Math.Clamp((now - last) / 1000, 0, .024); last = now;
        for (int i = 0; i < 6; i++)
        {
            double dt = span / 6;
            light.Step(dt, light.Goal > 0 ? 24 : 13, 1); press.Step(dt, 42, 1); turn.Step(dt, 15, .72); move.Step(dt, 16, move.Goal > 0 ? .62 : .9);
        }
        if (light.Rests && press.Rests && turn.Rests && move.Rests) { Land(); return; }
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(false); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Press(true); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Capture) Hover(ClientRectangle.Contains(e.Location)); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bool was = Pressed && ClientRectangle.Contains(e.Location);
        Press(false);
        if (!was) return;
        if (part == Part.Least) Hover(false);
        // The press is over before the window goes away.
        if (IsHandleCreated) BeginInvoke(run); else run();
    }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) { hover = Pressed = false; light.Goal = press.Goal = move.Goal = 0; Land(); } }
    protected override void Dispose(bool disposing) { if (disposing) Stop(); base.Dispose(disposing); }

    protected override void OnPaintBackground(PaintEventArgs e) => Backdrop.Under(e.Graphics, this, BackColor);
    protected override void OnPaint(PaintEventArgs e) => Render(e.Graphics, new(0, 0, Width, Height), Dpi / 96f, part, (float)Math.Clamp(light.X, 0, 1), (float)Math.Clamp(press.X, 0, 1), (float)turn.X, (float)move.X);

    // The button at rest in a picture of the whole window.
    internal void Stand(Graphics g) => Render(g, Bounds, Dpi / 96f, part, 0, 0, (float)turn.Goal, 0);

    internal static void Render(Graphics g, RectangleF box, float u, Part part, float light, float press, float turn, float move)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2, k = 1 - .1f * press;
        bool shut = part == Part.Close;
        if (Orb.On)
        {
            var glow = shut ? Obsidian.Sell : Gold;
            Orb.Light(g, cx, cy + 3 * u, 17 * u, 14 * u, glow, 96 * light + 40 * press);
            k *= 1.12f; g.TranslateTransform(cx, cy); g.ScaleTransform(k * u, k * u);
            // A dark copy below lifts the metal off the glass.
            Forged(g, part, turn, move, null, 1.1f);
            Forged(g, part, turn, move, light, 0);
        }
        else
        {
            if (light > .01f)
            {
                var plate = RectangleF.Inflate(new(cx - 15 * u, cy - 14 * u, 30 * u, 28 * u), -press * u, -press * u);
                using var shape = Theme.Round(plate, 9 * u);
                using var fill = new SolidBrush(shut ? Color.FromArgb((int)(210 * light), 150, 52, 46) : Color.FromArgb((int)(30 * light), 255, 255, 255));
                g.FillPath(fill, shape);
            }
            g.TranslateTransform(cx, cy); g.ScaleTransform(k * u, k * u);
            using var pen = new Pen(Obsidian.Mix(Obsidian.InkSoft, Color.White, light), 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            if (part == Part.Least) { float y = 2.4f * move, w = 5 - .8f * move; g.DrawLine(pen, -w, y, w, y); }
            else if (part == Part.Most) Corners(turn, move, (a, b, c) => g.DrawLines(pen, (PointF[])[a, b, c]));
            else { g.RotateTransform(90 * move); g.DrawLine(pen, -4.4f, -4.4f, 4.4f, 4.4f); g.DrawLine(pen, 4.4f, -4.4f, -4.4f, 4.4f); }
        }
        g.Restore(state);
    }
    // Four corners of a frame. They step apart under the pointer. When the window is full they stand inside and open outward.
    static void Corners(float turn, float move, Action<PointF, PointF, PointF> line)
    {
        float at = 5 + 1.5f * move * (1 - 2 * turn) - 3.2f * turn, arm = 3.4f * (1 - 2 * turn);
        foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            line(new(x * at, y * (at - arm)), new(x * at, y * at), new(x * (at - arm), y * at));
    }
    static void Forged(Graphics g, Part part, float turn, float move, float? lit, float drop)
    {
        float light = lit ?? 0;
        Color bright = Color.FromArgb(200, 0, 0, 0), deep = bright;
        if (lit != null)
        {
            var ramp = part == Part.Close && light > .01f ? Orb.Metal(Obsidian.Sell) : null;
            Color Of(float t) => ramp == null ? Orb.Gilt.At(t) : Obsidian.Mix(Orb.Gilt.At(t), ramp.At(t), light);
            bright = Of(.80f + .16f * light); deep = Of(.58f + .22f * light);
        }
        using var metal = new LinearGradientBrush(new RectangleF(-10, -10, 20, 20), bright, deep, 65f);
        // A blade: broad in the middle, pointed at both ends.
        void Blade(float half, float thick) => g.FillPolygon(metal, (PointF[])[new(-half, 0), new(-half * .3f, -thick), new(half * .3f, -thick), new(half, 0), new(half * .3f, thick), new(-half * .3f, thick)]);
        void Stone(float size) => Orb.Lozenge(g, 0, 0, size, size, lit == null ? bright : Obsidian.Mix(Orb.Gilt.At(.9f), Color.White, .75f * light));
        var state = g.Save();
        g.TranslateTransform(0, drop);
        if (part == Part.Least) { g.TranslateTransform(0, 2.6f * move); Blade(7.4f - .8f * move, 1.05f); Stone(2 + .4f * move); }
        else if (part == Part.Close) { g.RotateTransform(45 + 90 * move); Blade(7.2f, 1.1f); g.RotateTransform(90); Blade(7.2f, 1.1f); g.RotateTransform(-45); Stone(1.7f + .5f * move); }
        else
        {
            using var pen = new Pen(metal, 1.5f) { LineJoin = LineJoin.Miter };
            Corners(turn, move, (a, b, c) => g.DrawLines(pen, (PointF[])[a, b, c]));
            Stone(1.5f + .5f * move);
        }
        g.Restore(state);
    }
}

/// <summary>The stone on the line of the menu. It lies under the open page and glides along the line to the next one. Only the orb look has it.</summary>
internal sealed class NavStone(Home home) : IDisposable
{
    FluidSpring at, show;
    FrameTime time;
    float x, seen;
    bool moving, placed;
    Sheet? bar;
    Action<double>? tick;
    const double Ms = 420;
    internal bool Moving => moving;
    internal float X => x;
    static float Middle(Sheet nav, int section) => nav.Controls.OfType<ActionButton>().FirstOrDefault(b => b.Tag is int id && id == section) is { } b ? b.Left + b.Width / 2f : -1;
    // The menu was built again, the stone is already there.
    internal void Settle(Sheet nav, int section)
    {
        bar = nav; float goal = Middle(nav, section);
        if (moving) { at.Aim(at.Value, goal, Ms, true); time.Reset(); return; }
        if (goal >= 0) { x = goal; seen = 1; placed = true; }
    }
    internal void To(int section)
    {
        if (bar is not { IsDisposed: false }) return;
        float goal = Middle(bar, section);
        if (goal < 0) return;
        if (!Orb.On || !ActionButton.Motion || !home.Visible || !placed) { Stop(); x = goal; seen = 1; placed = true; bar.Invalidate(); return; }
        at.Aim(x, goal, Ms, moving); show.Aim(seen, 1, Ms, moving); time.Reset();
        if (moving) return;
        moving = true; MotionClock.Subscribe(tick ??= Frame);
    }
    void Frame(double now)
    {
        if (home.IsDisposed || bar is not { IsDisposed: false }) { Stop(); return; }
        double ms = time.Step(now); bool done = ms >= Ms; float was = x;
        x = (float)at.At(ms, done); seen = (float)show.At(ms, done);
        if (done) Stop();
        int reach = bar.Px(56), high = bar.Px(16);
        bar.Invalidate(new Rectangle((int)Math.Min(was, x) - reach, bar.Height - high, (int)Math.Abs(was - x) + 2 * reach, high));
    }
    void Stop() { if (moving && tick != null) MotionClock.Unsubscribe(tick); moving = false; }
    internal void Paint(Graphics g, float y)
    {
        if (!Orb.On || !placed || bar == null) return;
        float u = bar.ScaleDpi / 96f;
        var state = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Orb.Light(g, x, y + .5f * u, 46 * u, 9 * u, Gold, 120 * seen);
        Orb.Lozenge(g, x, y + .5f * u, 4.4f * u, 3.4f * u, Color.Black);
        Orb.Lozenge(g, x, y + .5f * u, 3.4f * u, 2.6f * u, Orb.Gilt.At(.9f));
        g.Restore(state);
    }
    public void Dispose() => Stop();
}
