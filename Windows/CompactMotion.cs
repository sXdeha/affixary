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
    Flight? flight;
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
            bool on = flight != null && fills is { } way ? way : WindowState == FormWindowState.Maximized;
            // The buttons of the window and a double click on its title. A second press on the way turns around.
            if (what == 0xF030 && WindowState != FormWindowState.Minimized && Fill(!on)) return;
            if (what == 0xF120 && on && Fill(false)) return;
            if (what is 0xF020 or 0xF010 or 0xF000 && fills != null) EndMorph();
        }
        if (Framed)
        {
            if (m.Msg == 0x0083) { Frameless(ref m); return; }
            if (m.Msg == 0x0084)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt64() == 1) m.Result = HitFrame(PointToClient(new((short)(m.LParam.ToInt64() & 0xFFFF), (short)(m.LParam.ToInt64() >> 16 & 0xFFFF))));
                return;
            }
            if (m.Msg is >= 0x00A0 and <= 0x00A3 or 0x02A2 && FrameMouse(ref m)) return;
        }
        if (m.Msg == 0x0231) holding = true; // ENTERSIZEMOVE
        // Windows would copy the old picture into the new size first. A window that is only moved keeps its picture, painting it again would make the move stutter.
        // The next picture of a pull is ready before the window takes its size, so edge and page arrive together.
        if (m.Msg == 0x0046 && holding && morph is { Pulled: true } pulled && Resized(m.LParam))
            pulled.Ahead(PullPose(new Size(Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size + 8), Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size + 12)) - (Size - ClientSize)));
        if (m.Msg == 0x0046 && holding && Resized(m.LParam)) Marshal.WriteInt32(m.LParam, 2 * IntPtr.Size + 16, Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size + 16) | 0x0100);
        base.WndProc(ref m);
    }

    // Whether a coming change (WINDOWPOS) gives the window another size.
    bool Resized(IntPtr change)
    {
        int at = 2 * IntPtr.Size;
        return (Marshal.ReadInt32(change, at + 16) & 1) == 0 && (Marshal.ReadInt32(change, at + 8) != Width || Marshal.ReadInt32(change, at + 12) != Height);
    }

    // Windows would stretch a picture of the old page while the new one is still being drawn. The window glides itself instead,
    // with its page growing along, and is handed to Windows once it stands.
    bool Fill(bool on)
    {
        if (!ready || !Visible || !IsHandleCreated || !ActionButton.Motion || !Framed || body is not { IsDisposed: false }) return false;
        if (flight != null && fills != null && flight.Ready)
        {
            if (fills == on) return true;
            fills = on; flight.Turn(); Under(on);
            return true;
        }
        EndMorph();
        keepForm?.Invoke();
        var area = Screen.FromControl(this).WorkingArea;
        if (on) resting = Bounds;
        var back = resting.IsEmpty ? RestoreBounds : resting;
        var goal = on ? area : Inside(back);
        var start = RectangleToScreen(ClientRectangle); int round = Rounded;
        var before = Portrait(); var guess = Guess(before, goal.Size);
        morphing = true;
        try
        {
            flight = Flight.Begin(this, before, start, goal, guess, Flight.Far, on ? round : 0, on ? 0 : round, EndMorph);
            if (flight == null) return false;
            fills = on;
            Under(on);
            flight.Join(Portrait());
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
        return true;
    }
    // The page for the new size is made under the pane that shows the movement. A window that leaves the monitor stands in its
    // place at once, one that fills it waits until the pane covers everything.
    void Under(bool on)
    {
        bool was = morphing; morphing = true;
        try
        {
            MinimumSize = Size.Empty;
            if (!on && WindowState == FormWindowState.Maximized) Place(false, resting.IsEmpty ? RestoreBounds : resting);
            plan = on ? Screen.FromControl(this).WorkingArea.Size : null;
            navFromKeyboard = true;
            RefreshPage();
            // The pointer is over the pane now, and the button is drawn as it stands at the end.
            foreach (var b in corner) b.Arrive();
        }
        finally { morphing = was; }
    }
    // Where the parts will stand before the new page is made. The page then only leans a little towards its exact places.
    Pose Guess(Portrait now, Size size, float dpi = 0)
    {
        if (dpi == 0) dpi = DpiFor(size);
        var points = MenuPoints(size); float k = dpi / now.Dpi, nav = now.Nav * k, bar = now.Bar * DockFor(size) / DockFor(laid);
        var pose = now.Rest with { W = size.Width, H = size.Height, Dpi = dpi, Round = now.Round * k, Nav = nav, Mid = now.Mid * k, Bar = bar, Left = points[0], Right = size.Width - points[2] };
        if (now.Flex is not { } flex || now.Round <= 0 || now.Foot <= 0) return pose;
        // The page does the same sum when it is laid out: the orb takes what its lines leave free, then all of it is centered.
        float was = now.Dpi / 96f, unit = dpi / 96f, pad = (Compact ? 10 : 20) + 6;
        float before = (now.H - now.Nav - now.Bar) / was - pad, room = (size.Height - nav - bar) / unit - pad;
        float round = Math.Clamp((room - flex.Others) / 2 / Orb.Reach, flex.Least, flex.Most);
        float High(float r) => 2 * (r * Orb.Reach + 1.5f);
        float Top(float free, float r) => Math.Max(0, (free - flex.Others - High(r)) * flex.Share);
        float down = Top(room, round) - Top(before, now.Round / was), more = High(round) - High(now.Round / was), all = Math.Max(1, size.Height - nav - bar);
        pose.Round = round * unit;
        pose.Heart = ((now.Heart - now.Nav) / was + down + more / 2) * unit / all;
        pose.Foot = ((now.Foot - now.Nav) / was + down + more) * unit / all;
        return pose;
    }
    // The part of a window that can be seen. Windows keeps an invisible edge around it for the hand.
    Rectangle Inside(Rectangle outer) { int edge = Edge(DeviceDpi); return Rectangle.FromLTRB(outer.Left + edge, outer.Top, outer.Right - edge, outer.Bottom - edge); }
    int Rounded => Environment.OSVersion.Version.Build >= 22000 ? (int)Math.Round(8 * DeviceDpi / 96d) : 0;
    // A press on the middle button while the window is on its way turns it around.
    internal void FlightPress(Point at)
    {
        if (flight == null || fills is not { } on || corner.Length < 2) return;
        if (Rectangle.Inflate(pressedAt, 14, 14).Contains(at)) Fill(!on);
    }
    Rectangle pressedAt;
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
    void PaintNow() => RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0185); // INVALIDATE | ERASE | UPDATENOW | ALLCHILDREN
    struct Placement { public int Length, Flags, Show, MinX, MinY, MaxX, MaxY, Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr hwnd, ref Placement placement);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, int dpi);
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd, IntPtr area, IntPtr region, uint flags);

    // The whole window, not only the bar: size, spacing and text of every page. The choice is saved.
    internal void SetCompact(bool on)
    {
        if (on == Compact) return;
        #if VERIFY_UI
        TestPress = MotionClock.NowMs; TestBeats = [];
        #endif
        MotionClock.Mark("compact");
        bool turns = flight is { Ready: true } && fills == null;
        if (!turns) EndMorph();
        bool shown = ready;
        var size = Extent;
        bool play = ready && Visible && IsHandleCreated && ActionButton.Motion && WindowState != FormWindowState.Minimized && body is { IsDisposed: false };
        S.CompactView = on;
        if (!(play && app.SaveSoon(() => S.CompactView = on)) && !app.Save()) { S.CompactView = !on; return; }
        keepForm?.Invoke();
        S.CompactView = !on;
        var before = play && !turns ? Portrait() : null;
        MotionClock.Mark("portrait");
        if (!play && turns) { S.CompactView = on; EndMorph(); turns = false; }
        S.CompactView = on;
        bool wide = WindowState == FormWindowState.Maximized;
        if (on && !wide) fullSize = size;
        var area = Screen.FromControl(this).WorkingArea;
        var from = Bounds;
        var place = wide ? (resting.IsEmpty ? RestoreBounds : resting).Location : from.Location;
        if (before == null && !turns)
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
            var goal = turns ? came : Goal();
            // A second press on the way: the window goes back to where it came from.
            if (turns) { came = heads; flight!.Turn(); }
            else
            {
                var start = RectangleToScreen(ClientRectangle); int round = Rounded;
                came = from; var guess = Guess(before!, Inside(goal).Size);
                flight = Flight.Begin(this, before!, start, Inside(goal), guess, Flight.Near, wide ? 0 : round, round, EndMorph);
                if (flight == null) { morphing = false; S.CompactView = !on; bool motion = ready; ready = false; S.CompactView = on; if (wide) WindowState = FormWindowState.Normal; Bounds = goal; ready = motion; navFromKeyboard = true; RefreshPage(); return; }
            }
            MotionClock.Mark("flight");
            #if VERIFY_UI
            if (flight != null) TestBeats = flight.TestBeats;
            #endif
            heads = goal;
            if (wide) { Place(false, goal); came = new(place, came.Size); }
            MinimumSize = Size.Empty;
            // A smaller window stands in its place at once, unseen under the movement. A larger one waits for the end.
            bool shrinks = goal.Width <= Width && goal.Height <= Height;
            if (shrinks) { plan = null; if (Bounds != goal) Bounds = goal; } else plan = Inside(goal).Size;
            navFromKeyboard = true;
            RefreshPage();
            foreach (var b in corner) b.Arrive();
            if (!turns) flight!.Join(Portrait());
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }

        Rectangle Goal()
        {
            // The logo stays under the pointer, so a second press brings the window back.
            var outer = SizeFromClientSize(Fitting(area, on || fullSize.IsEmpty ? null : fullSize)); var smallest = Smallest(area);
            outer = new(Math.Max(outer.Width, smallest.Width), Math.Max(outer.Height, smallest.Height));
            return new(Within(area, place, outer), outer);
        }
    }
    #if VERIFY_UI
    internal double TestPress;
    internal List<(double At, Rectangle Window, float Shown)> TestBeats = [];
    #endif
    // Where a window that changes between its two sizes came from and where it goes.
    Rectangle came, heads;
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    static Point Within(Rectangle area, Point at, Size size) => new(
        Math.Clamp(at.X, area.Left, Math.Max(area.Left, area.Right - size.Width)), Math.Clamp(at.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));

    internal bool SetFace(string face) { string old = S.Face; return face == old || Redress(() => S.Face = face, () => S.Face = old); }
    internal bool SetAccent(string id)
    {
        string old = Obsidian.AccentId;
        return id == old || Redress(() => S.OrbAccent = id, () => S.OrbAccent = old);
    }
    // Another face or accent. The whole window passes from one picture into the other, nothing on it moves.
    bool Redress(Action change, Action back)
    {
        bool play = ready && Visible && IsHandleCreated && ActionButton.Motion && WindowState != FormWindowState.Minimized && body is { IsDisposed: false };
        keepForm?.Invoke();
        // A second press turns back from the picture on screen. A window that is changing its size arrives first.
        var shown = play && morph is { Moving: true, Pulled: false } ? morph.Now() : null;
        if (shown == null) EndMorph();
        var before = play ? shown ?? Portrait() : null;
        change();
        if (!(play && app.SaveSoon(change)) && !app.Save()) { back(); before?.Dispose(); return false; }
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
            stage?.Play(Portrait(), EndMorph, .82f, WindowMorph.Length);
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
        return true;
    }

    // The window has arrived, or something else needs it at once.
    void EndMorph()
    {
        if (morph is { } stage)
        {
            morph = null; pause?.Stop(); plan = null; lastWindowState = WindowState;
            bool pulled = stage.Pulled;
            if (pulled && !morphing && !IsDisposed && !Disposing) { navFromKeyboard = true; ResizeContent(true); }
            stage.Dispose();
        }
        if (flight is not { } pane) return;
        bool was = ready; ready = false; bool again = morphing; morphing = true;
        if (!IsDisposed && !Disposing)
        {
            if (fills == true) { if (WindowState != FormWindowState.Maximized) Place(true, resting); }
            else if (fills == false) { if (WindowState == FormWindowState.Maximized) Place(false, resting); }
            else if (Bounds != heads) Bounds = heads;
            MinimumSize = Smallest(Screen.FromControl(this).WorkingArea);
        }
        flight = null; plan = null; fills = null; lastWindowState = WindowState;
        ready = was; morphing = again;
        if (!IsDisposed && !Disposing)
        {
            // A bar of Windows that hides itself can take a line from the window.
            if (!morphing && laid != ClientSize) { navFromKeyboard = true; ResizeContent(true); }
            PaintNow();
        }
        pane.Dispose();
    }

    // The window as it looks at rest, taken apart into its pictures.
    Portrait Portrait()
    {
        var size = Extent; int top = nav.Height, bar = 0;
        Canvas Ground(Rectangle area) { var c = new Canvas(area.Width, area.Height); Light.Fill(c, area.Location); return c; }
        // The whole page, also what the window is too low to show.
        var room = body.Bounds; room.Offset(host.Location); if (rail != null) room = Rectangle.Union(room, rail.Bounds); room = Rectangle.Intersect(room, new(0, top - size.Height / 2, size.Width, size.Height * 2 + 400));
        Portrait.Layer? page = null, dockLayer = null, strip = null;
        if (room is { Width: > 0, Height: > 0 })
        {
            using var under = Ground(room); var full = under.Clone();
            full.Print(body, new(host.Left + body.Left - room.X, host.Top + body.Top - room.Y), laid: true);
            if (rail != null)
            {
                for (int y = 0; y < Math.Min(full.H, host.Top - room.Y); y++) under.Row(y).CopyTo(full.Row(y));
                full.Print(rail, new(rail.Left - room.X, rail.Top - room.Y));
            }
            page = new(Lens.Portrait.Lift(full, under), room.Location);
        }
        if (GlassBar.Of(host) is { Visible: true, Width: > 0, Height: > 0 } glass && glass.Parent is { } holder)
        {
            var at = new Rectangle(PointToClient(holder.PointToScreen(glass.Location)), glass.Size);
            using var under = Ground(at); var full = under.Clone();
            using (var g = Graphics.FromImage(full.Image)) glass.Draw(g, new(Point.Empty, at.Size));
            strip = new(Lens.Portrait.Lift(full, under), at.Location);
        }
        if (dock.Wanted)
        {
            using var under = Ground(dock.Bounds); var full = under.Clone();
            using (var g = Graphics.FromImage(full.Image)) dock.DrawTiles(g);
            int hidden = Math.Max(0, host.Bottom - dock.Top); bar = full.H - hidden;
            for (int y = 0; y < hidden; y++) under.Row(y).CopyTo(full.Row(y));
            dockLayer = new(Lens.Portrait.Lift(full, under), dock.Location);
        }
        var bare = Ground(nav.Bounds); var ruled = bare.Clone();
        bareMenu = true;
        try { using var g = Graphics.FromImage(ruled.Image); nav.PaintPart(g, Point.Empty, new(Point.Empty, nav.Size), true); } finally { bareMenu = false; }
        var bars = bare.Clone(); bars.Print(nav, Point.Empty, laid: true);
        foreach (var b in corner) bars.Print(b, new(b.Left - nav.Left, b.Top - nav.Top));
        var menu = Lens.Portrait.Lift(bars, ruled); var rule = Lens.Portrait.Lift(ruled, bare); bare.Dispose();
        var (ends, points, floor, who) = Groups(); var (waist, foot) = Verse();
        return new()
        {
            W = size.Width, H = size.Height, Nav = top, Bar = bar, Dpi = UiDpi, Wide = D(LayoutWidth), Heart = Heart(top), Waist = waist, Foot = foot, Round = DockPage && body.Globe is { } orb ? orb.R : 0, Flex = body.Flex,
            Mid = nav.Controls.OfType<ActionButton>().Where(b => b.Kind is "nav" or "navOn").Average(b => b.Top + b.Height / 2f),
            Light = Light.Copy() is { } light ? new(light, new(Light.Center.X - light.W / 2, Light.Center.Y - light.H / 2)) : null,
            Body = page, Strip = strip, Dock = dockLayer, Rule = new(rule, Point.Empty), Menu = new(menu, Point.Empty), Ends = ends, Points = points, Floor = floor, Who = who
        };
    }
}

// A change inside a window that keeps its size: another look, or the page that follows the hand on the edge and is then laid
// out again. The window that changes its size by itself is the work of Flight.
internal sealed class WindowMorph : Control
{
    internal const float Length = 420;
    float span = Length, fade = .26f, part;
    readonly Home home;
    readonly Action<double> tick;
    Portrait? from, to;
    Pose begun, ends, now;
    Canvas frame = new(1, 1), over = new(1, 1);
    FluidSpring way;
    FrameTime time;
    Action? done;
    internal bool Moving { get; private set; }
    // A picture that follows the hand on the edge of the window.
    internal bool Pulled;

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
    void Room(Size size)
    {
        if (frame.W >= size.Width && frame.H >= size.Height) return;
        frame.Dispose(); frame = new Canvas(Math.Max(frame.W, size.Width + 160), Math.Max(frame.H, size.Height + 120));
    }
    void Take(Portrait before) { if (before == from) return; from?.Dispose(); to?.Dispose(); to = null; from = before; now = before.Rest; part = 0; ready = default; }
    internal void Hold(Portrait before) { MotionClock.Unsubscribe(tick); Moving = false; Take(before); }
    // The picture stands in front before anything behind it is taken apart.
    internal void Cover(Portrait before)
    {
        Hold(before); Show(home.ClientSize);
    }
    void Show(Size inner)
    {
        if (inner != ready) { Room(inner); Compose(inner); }
        Bounds = new(Point.Empty, inner);
        if (!Visible) { Visible = true; BringToFront(); }
        Invalidate(); Update();
    }
    // The page in a window whose edge is in the hand of the player. A narrow window takes a wide page a little smaller.
    internal void Stretch(Pose pose) { Ahead(pose); Show(ready); ready = default; }
    // Made before the window has its new size. Then only the finished picture is put on the screen.
    internal void Ahead(Pose pose)
    {
        var size = new Size((int)pose.W, (int)pose.H);
        if (from == null || size.Width < 1 || size.Height < 1 || size == ready) return;
        pose.Squeeze = Math.Min(1, (pose.W - 24 * pose.Dpi / 96f) / Math.Max(1, from.Wide * pose.Dpi / from.Dpi));
        now = pose; Room(size); Compose(size); ready = size;
    }
    Size ready;
    // The picture on screen in the middle of a change. The next change starts from it.
    internal Portrait? Now()
    {
        if (!Moving || to == null) return null;
        int wide = Math.Min(frame.W, ClientSize.Width), high = Math.Min(frame.H, ClientSize.Height);
        var c = new Canvas(wide, high);
        for (int row = 0; row < high; row++) frame.Row(row)[..wide].CopyTo(c.Row(row));
        return new() { W = wide, H = high, Nav = to.Nav, Bar = to.Bar, Dpi = to.Dpi, Whole = c };
    }
    // The finished page takes over. What stood elsewhere glides to its exact place on the way.
    internal void Play(Portrait after, Action finished, float passes, float length)
    {
        fade = passes; span = length; to = after; done = finished;
        begun = now; ends = after.Rest; way.Aim(0, 1, span, false);
        time.Reset(); part = 0; Moving = true;
        Show(home.ClientSize); BringToFront();
        MotionClock.Subscribe(tick);
    }
    void Frame(double at)
    {
        if (IsDisposed || home.IsDisposed) { MotionClock.Unsubscribe(tick); return; }
        double ms = time.Step(at);
        if (ms >= span) { MotionClock.Unsubscribe(tick); Moving = false; done?.Invoke(); return; }
        Step(ms); Compose(ClientSize); Invalidate(); Update();
    }
    void Step(double ms, bool end = false) { part = (float)(ms / span); way.At(ms, end); now = Pose.Lerp(begun, ends, (float)Math.Clamp(way.Value, 0, 1)); }
    void Compose(Size inner)
    {
        now.W = inner.Width; now.H = inner.Height;
        float show = to == null ? 0 : Obsidian.Ease(Math.Clamp((part - .03f) / fade, 0, 1));
        if (show >= 1) { to!.Render(frame, now); return; }
        from!.Render(frame, now);
        if (show <= 0) return;
        if (over.W < inner.Width || over.H < inner.Height) { over.Dispose(); over = new Canvas(frame.W, frame.H); }
        to!.Render(over, now);
        int weight = (int)(256 * show);
        Parallel.For(0, inner.Height, y => Canvas.Lerp(frame.Row(y)[..inner.Width], over.Row(y)[..inner.Width], weight));
    }
    #if VERIFY_UI
    // One moment of the change as it would stand on the desktop.
    internal (Rectangle Window, Bitmap Picture) TestAt(double ms)
    {
        Step(ms, ms >= span); Compose(ClientSize);
        return (home.Bounds, frame.Image.Clone(new Rectangle(Point.Empty, ClientSize), System.Drawing.Imaging.PixelFormat.Format32bppRgb));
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
            from?.Dispose(); to?.Dispose(); frame.Dispose(); over.Dispose();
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
    internal static volatile bool Done;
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
            foreach (var type in new[] { typeof(Home), typeof(Sheet), typeof(GearDock), typeof(TransitionStage), typeof(WindowMorph), typeof(Portrait), typeof(Flight), typeof(Compositor), typeof(Canvas), typeof(Backdrop),
                typeof(ActionButton), typeof(ObsidianSwitch), typeof(FocusArt), typeof(BuildHealth), typeof(BuildFit), typeof(LiveBuild), typeof(PanelShow), typeof(Pixels), typeof(Light), typeof(LensCue), typeof(Popup), typeof(OverlayClose) }) Prepare(type);
            // The orb is only compiled here. Its pictures belong to the thread of the window.
            Orb.Clouds(); foreach (var type in new[] { typeof(Orb), typeof(OrbShow), typeof(OrbView), typeof(OrbCard) }) Prepare(type);
            Compositor.Prepare();
            try { PanelShow.Warm(); Telling.Warm(); }
            catch (Exception) { /* The first verdict does the same work itself. */ }
            Chime.Prepare(Chime.Level?.Invoke() ?? 0);
            Done = true;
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
