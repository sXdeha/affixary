using System.Buffers;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static Lens.Theme;
namespace Lens;

// The change between the full and the compact window. The page is laid out for its new size first, then the window
// itself glides there while its content grows or shrinks with it and hands over to the new layout.
internal sealed partial class Home
{
    // The size every part is laid out for. While the window is on its way this is already the size it will have.
    Size? plan;
    Size Extent => plan ?? ClientSize;
    WindowMorph? morph;
    bool morphing;
    // Whether the page is laid out for a window that fills the monitor. While the window is on its way there, or back, Windows does not know yet.
    bool? fills;
    // Where the window stands when it does not fill the monitor.
    Rectangle resting;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0112) // WM_SYSCOMMAND
        {
            int what = (int)(m.WParam.ToInt64() & 0xFFF0);
            bool on = morph != null ? fills == true : WindowState == FormWindowState.Maximized;
            // The buttons of the window and a double click on its title. A second press on the way turns around.
            if (what == 0xF030 && WindowState != FormWindowState.Minimized && Fill(!on)) return;
            if (what == 0xF120 && WindowState == FormWindowState.Maximized && Fill(false)) return;
            if (what is 0xF020 or 0xF010 or 0xF000 && fills != null) EndMorph();
        }
        if (Framed)
        {
            if (m.Msg == 0x0083 && m.WParam != IntPtr.Zero) { Frameless(ref m); return; }
            if (m.Msg == 0x0084)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt64() == 1) m.Result = HitFrame(PointToClient(new((short)(m.LParam.ToInt64() & 0xFFFF), (short)(m.LParam.ToInt64() >> 16 & 0xFFFF))));
                return;
            }
            if (m.Msg is >= 0x00A0 and <= 0x00A3 or 0x02A2 && FrameMouse(ref m)) return;
        }
        if (m.Msg == 0x0231) holding = true; // ENTERSIZEMOVE
        // Windows would copy the old picture into the new size first.
        if (m.Msg == 0x0046 && holding) Marshal.WriteInt32(m.LParam, 2 * IntPtr.Size + 16, Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size + 16) | 0x0100);
        base.WndProc(ref m);
    }

    // Windows would stretch a picture of the old page while the new one is still being drawn. The window glides itself instead,
    // with its page growing along, and is handed to Windows once it stands.
    bool Fill(bool on)
    {
        bool play = ready && Visible && IsHandleCreated && ActionButton.Motion && body is { IsDisposed: false };
        if (!play || morph != null && fills == null) return false;
        keepForm?.Invoke();
        bool turning = morph != null;
        var before = morph?.Now() ?? Portrait();
        var from = Bounds;
        if (!turning && on) resting = from;
        var chrome = Size - ClientSize;
        morphing = true;
        try
        {
            var stage = morph ??= new WindowMorph(this);
            stage.Cover(before);
            MinimumSize = Size.Empty;
            // The outer edge of a window that fills the monitor lies just outside of it, so nothing moves when Windows takes over.
            var goal = on ? Whole() : resting.IsEmpty ? RestoreBounds : resting;
            if (!turning && !on) Place(false, from);
            fills = on; plan = goal.Size - chrome;
            navFromKeyboard = true;
            RefreshPage();
            stage.Play(Portrait(), Bounds, goal, chrome, EndMorph, length: WindowMorph.Far);
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
        return true;
    }
    Rectangle Whole()
    {
        var at = Screen.FromControl(this).WorkingArea;
        if (!Framed) return at;
        // The upper edge has no frame, so the page ends exactly at the edges of the free area.
        int edge = Edge(DeviceDpi);
        return new(at.X - edge, at.Y, at.Width + 2 * edge, at.Height + edge);
    }
    // One step for Windows: the state of the window together with the place it returns to, without a movement of its own.
    void Place(bool filled, Rectangle rest)
    {
        // Windows counts this place from the corner of the free area.
        var screen = Screen.FromControl(this);
        rest.Offset(screen.Bounds.X - screen.WorkingArea.X, screen.Bounds.Y - screen.WorkingArea.Y);
        var to = new Placement { Length = Marshal.SizeOf<Placement>(), Show = filled ? 3 : 1, Left = rest.Left, Top = rest.Top, Right = rest.Right, Bottom = rest.Bottom, MaxX = -1, MaxY = -1, MinX = -1, MinY = -1 };
        int off = 1, back = 0;
        DwmSetWindowAttribute(Handle, 3, ref off, 4);
        SetWindowPlacement(Handle, ref to);
        DwmSetWindowAttribute(Handle, 3, ref back, 4);
    }
    // Windows has moved the window on its own, for example to the edge of the monitor. The page is finished before the next picture.
    void Settled()
    {
        navFromKeyboard = true;
        ResizeContent(true);
        PaintNow();
    }
    void PaintNow() => RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0180); // UPDATENOW | ALLCHILDREN
    struct Placement { public int Length, Flags, Show, MinX, MinY, MaxX, MaxY, Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr hwnd, ref Placement placement);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, int dpi);
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd, IntPtr area, IntPtr region, uint flags);

    // The whole window, not only the bar: size, spacing and text of every page. The choice is saved.
    internal void SetCompact(bool on)
    {
        if (on == Compact) return;
        if (fills != null) EndMorph();
        bool shown = ready;
        var size = Extent;
        bool play = ready && Visible && IsHandleCreated && ActionButton.Motion && WindowState != FormWindowState.Minimized && body is { IsDisposed: false };
        S.CompactView = on;
        if (!app.Save()) { S.CompactView = !on; return; }
        keepForm?.Invoke();
        S.CompactView = !on;
        var before = play ? morph?.Now() ?? Portrait() : null;
        S.CompactView = on;
        bool wide = WindowState == FormWindowState.Maximized;
        if (on && !wide) fullSize = size;
        var area = Screen.FromControl(this).WorkingArea;
        var from = Bounds;
        var place = wide ? (resting.IsEmpty ? RestoreBounds : resting).Location : from.Location;
        if (before == null)
        {
            ready = false;
            if (wide) WindowState = FormWindowState.Normal;
            FitWindow(area, size: on || fullSize.IsEmpty ? null : fullSize);
            Location = Within(area, Location, Size);
            ready = shown;
            RefreshPage();
            return;
        }
        morphing = true;
        try
        {
            var stage = morph ??= new WindowMorph(this);
            stage.Cover(before);
            if (wide)
            {
                // Windows would shrink the window on its own. It stays where it is and leaves with the movement below.
                int off = 1, back = 0;
                DwmSetWindowAttribute(Handle, 3, ref off, 4);
                WindowState = FormWindowState.Normal;
                MinimumSize = Size.Empty;
                Bounds = Rectangle.Intersect(from, area);
                DwmSetWindowAttribute(Handle, 3, ref back, 4);
                from = Bounds;
            }
            MinimumSize = Size.Empty;
            var chrome = Size - ClientSize;
            var goal = Fitting(area, on || fullSize.IsEmpty ? null : fullSize);
            // The logo stays under the pointer, so a second press brings the window back.
            var outer = goal + chrome;
            var smallest = Smallest(area);
            outer = new(Math.Max(outer.Width, smallest.Width), Math.Max(outer.Height, smallest.Height));
            plan = outer - chrome;
            navFromKeyboard = true;
            RefreshPage();
            stage.Play(Portrait(), from, new Rectangle(Within(area, place, outer), outer), chrome, EndMorph);
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    static Point Within(Rectangle area, Point at, Size size) => new(
        Math.Clamp(at.X, area.Left, Math.Max(area.Left, area.Right - size.Width)), Math.Clamp(at.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));

    internal bool SetTheme(string theme) { string old = S.Theme; return theme == old || Redress(() => S.Theme = theme, () => S.Theme = old); }
    internal bool SetFace(string face) { string old = S.Face; return face == old || Redress(() => S.Face = face, () => S.Face = old); }
    internal bool SetAccent(string id)
    {
        string old = Obsidian.AccentId; bool orb = Orb.On;
        void Take(string to) { if (orb) S.OrbAccent = to; else S.Accent = to; }
        return id == old || Redress(() => Take(id), () => Take(old));
    }
    // Another look, face or accent. The whole window passes from one picture into the other, nothing on it moves.
    bool Redress(Action change, Action back)
    {
        bool play = ready && Visible && IsHandleCreated && ActionButton.Motion && WindowState != FormWindowState.Minimized && body is { IsDisposed: false };
        keepForm?.Invoke();
        // A second press turns back from the picture on screen. A window that is changing its size arrives first.
        var shown = play && morph is { Goal: { } goal } && goal == Bounds ? morph.Now() : null;
        if (shown == null) EndMorph();
        var before = play ? shown ?? Portrait() : null;
        change();
        if (!app.Save()) { back(); before?.Picture.Dispose(); return false; }
        morphing = true;
        try
        {
            WindowMorph? stage = null;
            if (before != null) { stage = morph ??= new WindowMorph(this); stage.Cover(before); }
            Obsidian.Dress(S);
            BackColor = Black; ForeColor = White; host.BackColor = Black;
            hints.BackColor = Obsidian.Surface; hints.ForeColor = Obsidian.Ink;
            if (IsHandleCreated) { Dark(this); Bars(host); }
            Light.Reset();
            navState = default; navFromKeyboard = true;
            RefreshPage();
            stage?.Play(Portrait(), Bounds, Bounds, Size - ClientSize, EndMorph, .82f);
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
        return true;
    }

    // The window has arrived, or something else needs it at once.
    void EndMorph()
    {
        if (morph == null) return;
        var stage = morph; morph = null;
        pause?.Stop();
        bool was = ready; ready = false;
        if (!IsDisposed && !Disposing)
        {
            if (fills == true) Place(true, resting);
            else if (!stage.Calm && stage.Goal is Rectangle goal && Bounds != goal) Bounds = goal;
            MinimumSize = Smallest(Screen.FromControl(this).WorkingArea);
        }
        // A bar of Windows that hides itself can take a line from the window.
        bool other = stage.Pulled || fills != null && plan is { } meant && meant != ClientSize;
        plan = null; fills = null; lastWindowState = WindowState;
        ready = was;
        if (other && !morphing && !IsDisposed && !Disposing) { navFromKeyboard = true; ResizeContent(true); }
        stage.Dispose();
    }

    // The window as it looks at rest, with the places its parts hold on to while it changes size.
    Portrait Portrait()
    {
        var size = Extent;
        var picture = new Canvas(size.Width, size.Height);
        int top = nav.Height, bar = 0;
        using (var page = Stage().Shoot(host, new Rectangle(0, top, size.Width, Math.Max(1, size.Height - top)), Light, live: false))
            if (page != null) for (int y = 0; y < page.H && y + top < picture.H; y++) page.Row(y).CopyTo(picture.Row(y + top));
        picture.Print(nav, nav.Location);
        foreach (var b in corner) picture.Print(b, b.Location);
        if (dock.Wanted)
        {
            using var shot = new Canvas(dock.Width, dock.Height);
            Light.Fill(shot, dock.Location);
            using (var g = Graphics.FromImage(shot.Image)) dock.DrawTiles(g);
            int cut = Math.Max(0, host.Bottom - dock.Top);
            bar = shot.H - cut;
            for (int y = cut; y < shot.H && y + dock.Top < picture.H; y++) shot.Row(y).CopyTo(picture.Row(y + dock.Top));
        }
        return new(picture, top, bar, D(LayoutWidth));
    }
}

// Nav and Bar are the heights of the menu and the dock, Content is the width all parts of the page keep to.
internal sealed record Portrait(Canvas Picture, int Nav, int Bar, int Content);

internal sealed class WindowMorph : Control
{
    internal const float Length = 420, Far = 620;
    // The way to the edges of the monitor is longer and takes its time, so the eye can follow it.
    float span = Length;
    internal float Span => span;
    readonly Home home;
    readonly Action<double> tick;
    Portrait? from, to;
    Canvas frame = new(1, 1);
    FluidSpring x, y, w, h, content, bar;
    FrameTime time;
    Size chrome;
    Action? done;
    bool moving;
    float part = 0;
    internal Rectangle? Goal { get; private set; }
    // A picture that follows the hand on the edge of the window, and the short change into the new layout after it.
    internal bool Pulled, Calm;
    internal void Halt() { MotionClock.Unsubscribe(tick); moving = false; }
    internal void Hold(Portrait before)
    {
        from?.Picture.Dispose(); from = before;
        to?.Picture.Dispose(); to = null;
        part = 0; Calm = true; Goal = null;
    }
    internal void Stretch(Size inner, float wide, float dock)
    {
        if (frame.W < inner.Width || frame.H < inner.Height) { frame.Dispose(); frame = new Canvas(inner.Width + 160, inner.Height + 120); }
        content.Aim(wide, wide, 1, false); bar.Aim(from!.Bar * dock, from.Bar * dock, 1, false);
        Compose(inner.Width, inner.Height);
        Bounds = new(Point.Empty, inner);
        if (!Visible) { Visible = true; BringToFront(); }
        Invalidate(); Update();
    }
    internal Portrait Shown()
    {
        int wide = Math.Min(frame.W, ClientSize.Width), high = Math.Min(frame.H, ClientSize.Height);
        var c = new Canvas(wide, high);
        for (int row = 0; row < high; row++) frame.Row(row)[..wide].CopyTo(c.Row(row));
        return new(c, (int)Math.Round(from!.Nav * content.Value / from.Content), (int)Math.Round(bar.Value), (int)content.Value);
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    internal WindowMorph(Home owner)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        TabStop = false; BackColor = Color.Black; Visible = false;
        home = owner; tick = Frame;
        home.Controls.Add(this);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084) { m.Result = (IntPtr)(-1); return; }
        base.WndProc(ref m);
    }

    // The picture on screen in the middle of a change. The next change starts from it.
    internal Portrait? Now()
    {
        if (!moving || to == null) return null;
        int wide = Math.Min(frame.W, ClientSize.Width), high = Math.Min(frame.H, ClientSize.Height);
        var c = new Canvas(wide, high);
        for (int row = 0; row < high; row++) frame.Row(row)[..wide].CopyTo(c.Row(row));
        float scale = (float)content.Value / to.Content;
        return new(c, (int)Math.Round(to.Nav * scale), (int)Math.Round(bar.Value), (int)content.Value);
    }
    internal void Cover(Portrait before)
    {
        from?.Picture.Dispose(); from = before;
        to?.Picture.Dispose(); to = null;
        frame.Dispose(); frame = before.Picture.Clone();
        Bounds = new(0, 0, frame.W, frame.H);
        Visible = true; BringToFront(); Update();
    }
    float fade = .26f;
    internal void Play(Portrait after, Rectangle start, Rectangle goal, Size border, Action finished, float passes = .26f, float length = Length)
    {
        fade = passes; span = length;
        to = after; Goal = goal; chrome = border; done = finished;
        x.Aim(start.X, goal.X, span, moving); y.Aim(start.Y, goal.Y, span, moving);
        w.Aim(start.Width, goal.Width, span, moving); h.Aim(start.Height, goal.Height, span, moving);
        content.Aim(from!.Content, after.Content, span, moving);
        bar.Aim(from.Bar, after.Bar, span, moving);
        frame.Dispose();
        frame = new Canvas(Math.Max(start.Width, goal.Width), Math.Max(start.Height, goal.Height));
        time.Reset(); part = 0;
        var inner = start.Size - border;
        Compose(inner.Width, inner.Height);
        BringToFront();
        moving = true;
        MotionClock.Subscribe(tick);
    }
    void Frame(double now)
    {
        if (IsDisposed || home.IsDisposed) { MotionClock.Unsubscribe(tick); return; }
        double ms = time.Step(now);
        if (ms >= span) { MotionClock.Unsubscribe(tick); moving = false; done?.Invoke(); return; }
        part = (float)(ms / span);
        int nx = (int)Math.Round(x.At(ms)), ny = (int)Math.Round(y.At(ms)), nw = (int)Math.Round(w.At(ms)), nh = (int)Math.Round(h.At(ms));
        content.At(ms); bar.At(ms);
        // After a pull the window already stands and belongs to the hand that moves it.
        if (Calm) { Compose(ClientSize.Width, ClientSize.Height); Invalidate(); Update(); return; }
        // The picture for the new size is ready before the window takes it.
        Compose(nw - chrome.Width, nh - chrome.Height);
        SetWindowPos(home.Handle, IntPtr.Zero, nx, ny, nw, nh, 0x0114); // NOZORDER | NOACTIVATE | NOCOPYBITS
        Bounds = new(0, 0, nw - chrome.Width, nh - chrome.Height);
        Invalidate(); Update();
    }
    void Compose(int wide, int high)
    {
        wide = Math.Min(wide, frame.W); high = Math.Min(high, frame.H);
        // Both pictures have the same width of content at every moment, so the new one appears inside the outlines of the
        // old one. The light never drops on the way.
        float width = (float)content.Value, show = to == null ? 0 : Obsidian.Ease(Math.Clamp((part - .03f) / fade, 0, 1));
        var old = show < 1 ? new Fit(from!, width, (float)bar.Value, wide, high, Calm) : null;
        var next = to != null && show > 0 ? new Fit(to, width, (float)bar.Value, wide, high, Calm) : null;
        int weight = (int)(256 * show);
        Parallel.For(0, high, row =>
        {
            var line = frame.Row(row)[..wide];
            if (old != null) old.Row(line, row); else { next!.Row(line, row); return; }
            if (next == null) return;
            var over = ArrayPool<uint>.Shared.Rent(wide);
            next.Row(over.AsSpan(0, wide), row);
            Canvas.Lerp(line, over.AsSpan(0, wide), weight);
            ArrayPool<uint>.Shared.Return(over);
        });
    }

    // One picture at one scale in a window of one size. The menu holds on to the top, the dock to the bottom, the page to the middle.
    sealed class Fit
    {
        readonly Portrait p;
        readonly float scale, dock;
        readonly int high;
        readonly int[] at, under;
        readonly float nav, bar;
        readonly bool hang;
        internal Fit(Portrait picture, float content, float foot, int wide, int tall, bool top)
        {
            hang = top;
            p = picture; high = tall; scale = content / p.Content;
            if (Math.Abs(scale - 1) * p.Content < 1) scale = 1;
            dock = p.Bar == 0 || Math.Abs(foot - p.Bar) < .5f ? 1 : foot / p.Bar;
            nav = p.Nav * scale; bar = p.Bar * dock;
            at = Columns(scale, wide); under = Columns(dock, wide);
        }
        int[] Columns(float scale, int wide)
        {
            var at = new int[wide];
            // The column in the picture for every column of the window, in 256ths.
            float half = scale == 1 ? (wide - p.Picture.W) / 2 + p.Picture.W / 2f : wide / 2f;
            for (int x = 0; x < wide; x++) at[x] = (int)MathF.Round(((x + .5f - half) / scale + p.Picture.W / 2f - .5f) * 256);
            return at;
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal void Row(Span<uint> into, int row)
        {
            var src = p.Picture;
            var at = this.at;
            float y = row + .5f, line, first = 0, last = src.H;
            if (y < nav) { line = y / scale; last = p.Nav; }
            else if (y >= high - bar) { line = src.H - (high - y) / dock; first = src.H - p.Bar; at = under; }
            else
            {
                // A list keeps to the menu, a page above the dock to the middle.
                float middle = p.Bar == 0 && hang ? nav : nav + (high - nav - bar) / 2, page = p.Bar == 0 && hang ? p.Nav : p.Nav + (src.H - p.Nav - p.Bar) / 2f;
                if (scale == 1) middle = MathF.Floor(middle - page) + page;
                line = page + (y - middle) / scale; first = p.Nav; last = src.H - p.Bar;
            }
            // The sky goes on beyond the picture, black simply ends.
            if (line < first || line >= last) { into.Clear(); return; }
            int v = (int)MathF.Round((line - .5f) * 256), y0 = Math.Clamp(v >> 8, (int)first, (int)last - 1), y1 = Math.Min(y0 + 1, (int)last - 1);
            uint fy = (uint)(v & 255);
            var a = src.Row(y0); var b = src.Row(y1);
            for (int x = 0; x < into.Length; x++)
            {
                int u = at[x], x0 = u >> 8;
                if (x0 < 0 || x0 + 1 >= src.W) { into[x] = 0; continue; }
                uint fx = (uint)(u & 255);
                into[x] = fx == 0 && fy == 0 ? a[x0] : Mix(Mix(a[x0], a[x0 + 1], fx), Mix(b[x0], b[x0 + 1], fx), fy);
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static uint Mix(uint a, uint b, uint f) =>
            ((a & 0xFF00FF) * (256 - f) + (b & 0xFF00FF) * f >> 8 & 0xFF00FF) | ((a & 0xFF00) * (256 - f) + (b & 0xFF00) * f >> 8 & 0xFF00);
    }
    #if VERIFY_UI
    internal bool Moving => moving;
    // One moment of the change as it would stand on the desktop.
    internal (Rectangle Window, Bitmap Picture) TestAt(double ms)
    {
        part = (float)(ms / span); bool end = ms >= span;
        var at = new Rectangle((int)Math.Round(x.At(ms, end)), (int)Math.Round(y.At(ms, end)), (int)Math.Round(w.At(ms, end)), (int)Math.Round(h.At(ms, end)));
        content.At(ms, end); bar.At(ms, end);
        Compose(at.Width - chrome.Width, at.Height - chrome.Height);
        return (at, frame.Image.Clone(new Rectangle(0, 0, Math.Min(frame.W, at.Width - chrome.Width), Math.Min(frame.H, at.Height - chrome.Height)), System.Drawing.Imaging.PixelFormat.Format32bppRgb));
    }
    internal void TestPause() => MotionClock.Unsubscribe(tick);
    internal void TestResume() => MotionClock.Subscribe(tick);
    #endif
    protected override void OnPaint(PaintEventArgs e) => frame.Show(e.Graphics);
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            MotionClock.Unsubscribe(tick);
            from?.Picture.Dispose(); to?.Picture.Dispose(); frame.Dispose();
            from = to = null;
        }
        base.Dispose(disposing);
    }
}

// The first visit of a page used to wait for its code to be compiled in the middle of a movement.
// The same code is compiled in the background once the window stands. Nothing of it is run.
internal static class Warmup
{
    static int started;
    internal static void Start()
    {
        if (Interlocked.Exchange(ref started, 1) != 0) return;
        var thread = new Thread(() =>
        {
            Thread.Sleep(350);
            try
            {
                // An invented item runs through the rules that a slot page asks. No record of the player is read.
                const string text = "Item Class: Boots\nRarity: Rare\nWarm Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";
                var hero = new State().Active; hero.Level = hero.SheetLevel = 30; hero.Plan = "Lightning Arrow"; hero.PlanPending = false;
                hero.Record("Boots", Reader.Parse(text));
                var gear = hero.Equipped();
                _ = LiveBuild.SlotsFor(hero).ToArray(); _ = BuildHealth.Analyze(hero);
                _ = BuildFit.Rate(hero, gear, gear["Boots"], "Boots", BuildFit.LevelFloor(hero, gear));
            }
            catch (Exception) { /* The page does the same work itself. */ }
            foreach (var type in new[] { typeof(Home), typeof(Sheet), typeof(GearDock), typeof(TransitionStage), typeof(WindowMorph), typeof(Canvas), typeof(Backdrop),
                typeof(ActionButton), typeof(ObsidianSwitch), typeof(FocusArt), typeof(BuildHealth), typeof(BuildFit), typeof(LiveBuild), typeof(PanelShow), typeof(Pixels), typeof(Light), typeof(LensCue), typeof(Popup), typeof(OverlayClose) }) Prepare(type);
            // The orb is only compiled here. Its pictures belong to the thread of the window.
            if (Orb.On) { Orb.Clouds(); foreach (var type in new[] { typeof(Orb), typeof(OrbShow), typeof(OrbView), typeof(OrbCard) }) Prepare(type); }
            try { PanelShow.Warm(); Telling.Warm(); }
            catch (Exception) { /* The first verdict does the same work itself. */ }
            Chime.Prepare(Chime.Level?.Invoke() ?? 0);
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Warmup" };
        thread.Start();
    }
    static void Prepare(Type type)
    {
        const BindingFlags own = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        if (type.ContainsGenericParameters) return;
        foreach (var method in type.GetMethods(own).Cast<MethodBase>().Concat(type.GetConstructors(own & ~BindingFlags.Static)))
        {
            if (method.IsAbstract || method.ContainsGenericParameters || (method.Attributes & MethodAttributes.PinvokeImpl) != 0) continue;
            try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
            catch (Exception) { /* It is compiled when it is first used, as before. */ }
        }
        foreach (var inner in type.GetNestedTypes(own)) Prepare(inner);
    }
}
