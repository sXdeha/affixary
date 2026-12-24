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
            // A window that fills the monitor has an upper frame, one that stands free has none.
            chrome = Size - ClientSize;
            fills = on; plan = goal.Size - chrome;
            navFromKeyboard = true;
            RefreshPage();
            stage.Play(Portrait(), Bounds, goal, chrome, EndMorph, .17f, WindowMorph.Far);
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
        var (waist, foot) = Verse();
        return new(picture, top, bar, UiDpi) { Menu = Groups(), Wide = D(LayoutWidth), Heart = Heart(top), Waist = waist, Foot = foot };
    }
}

// Nav and Bar are the heights of the menu and the dock, Dpi is the size of its letters. Heart is the line the page grows
// around and Wide the width it keeps to.
internal sealed record Portrait(Canvas Picture, int Nav, int Bar, float Dpi)
{
    internal MenuGroups? Menu;
    internal float Heart = Nav, Wide;
    // Where the orb ends and the line the words below it grow around, or nothing.
    internal float Waist, Foot;
    internal float Reach => (Foot - Nav) / Math.Max(1, Picture.H - Nav - Bar);
    // How far down the heart lies between the menu and the dock.
    internal float Depth => (Heart - Nav) / Math.Max(1, Picture.H - Nav - Bar);
}

// The bar of the menu without anything on it, and the groups on it: who is playing, the pages, the tools and the corner.
// Every group ends at a column and holds on to its own point, so a wider window moves them apart and does not swell them.
internal sealed record MenuGroups(Canvas Ground, int[] Ends, float[] Points) : IDisposable
{
    // Below this row only the stone and its light stand. They go with their tool, also under the corner.
    internal int Floor = int.MaxValue;
    public void Dispose() => Ground.Dispose();
}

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
    FluidSpring x, y, w, h, letters, bar, way;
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
        from?.Picture.Dispose(); from?.Menu?.Dispose(); from = before;
        to?.Picture.Dispose(); to?.Menu?.Dispose(); to = null;
        part = 0; Calm = true; Goal = null;
    }
    // Where the groups of the menu stand in the window of this moment.
    float[]? pins;
    // A narrow window takes a wide page a little smaller, so nothing of it is cut off. No heart: every page keeps its own place.
    float squeeze = 1, heart = float.NaN, foot = float.NaN;
    internal void Stretch(Size inner, float dpi, float dock, float room, float[] points)
    {
        pins = points; heart = foot = float.NaN;
        squeeze = Math.Min(1, room / Math.Max(1, from!.Wide * dpi / from.Dpi));
        letters.Aim(dpi, dpi, 1, false);
        if (frame.W < inner.Width || frame.H < inner.Height) { frame.Dispose(); frame = new Canvas(inner.Width + 160, inner.Height + 120); }
        bar.Aim(from.Bar * dock, from.Bar * dock, 1, false);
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
        return new(c, (int)Math.Round(from!.Nav * letters.Value / from.Dpi), (int)Math.Round(bar.Value), (float)letters.Value);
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
        float scale = (float)letters.Value / to.Dpi; int menu = (int)Math.Round(to.Nav * scale), foot = (int)Math.Round(bar.Value);
        var now = new Portrait(c, menu, foot, (float)letters.Value) { Wide = to.Wide * scale };
        if (pins == null || to.Menu is not { } groups) return now;
        // The bar and its groups as they stand now, so a second press lets them go on from there.
        var ground = new Canvas(wide, menu); var bare = new Fit(to, (float)letters.Value, 1, foot, wide, high, pins, float.NaN);
        for (int row = 0; row < menu; row++) bare.Bare(ground.Row(row), row);
        return now with { Menu = new(ground, groups.Ends.Select((e, i) => (int)MathF.Ceiling(pins[i] + (e - groups.Points[i]) * scale)).ToArray(), [.. pins]) { Floor = (int)Math.Min(int.MaxValue / 2, groups.Floor * scale) }, Heart = menu + heart * Math.Max(1, high - menu - foot), Foot = float.IsNaN(this.foot) ? 0 : menu + this.foot * Math.Max(1, high - menu - foot), Waist = menu + heart * Math.Max(1, high - menu - foot) + (to.Waist - to.Heart) * scale };
    }
    internal void Cover(Portrait before)
    {
        from?.Picture.Dispose(); from?.Menu?.Dispose(); from = before; pins = null;
        to?.Picture.Dispose(); to?.Menu?.Dispose(); to = null;
        frame.Dispose(); frame = before.Picture.Clone();
        Bounds = new(0, 0, frame.W, frame.H);
        Visible = true; BringToFront(); Update();
    }
    float fade = .26f;
    bool rests;
    internal void Play(Portrait after, Rectangle start, Rectangle goal, Size border, Action finished, float passes = .26f, float length = Length)
    {
        fade = passes; span = length;
        to = after; Goal = goal; chrome = border; done = finished;
        x.Aim(start.X, goal.X, span, moving); y.Aim(start.Y, goal.Y, span, moving);
        w.Aim(start.Width, goal.Width, span, moving); h.Aim(start.Height, goal.Height, span, moving);
        letters.Aim(from!.Dpi, after.Dpi, span, moving); way.Aim(0, 1, span, false); squeeze = 1;
        // Another look in the same window: both pictures lie exactly over each other.
        rests = start == goal;
        bar.Aim(from.Bar, after.Bar, span, moving);
        frame.Dispose();
        frame = new Canvas(Math.Max(start.Width, goal.Width), Math.Max(start.Height, goal.Height));
        time.Reset(); part = 0;
        var inner = start.Size - border;
        Place(inner.Width);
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
        letters.At(ms); bar.At(ms); way.At(ms); Place(Calm ? ClientSize.Width : nw - chrome.Width);
        // After a pull the window already stands and belongs to the hand that moves it.
        if (Calm) { Compose(ClientSize.Width, ClientSize.Height); Invalidate(); Update(); return; }
        // The picture for the new size is ready before the window takes it.
        Compose(nw - chrome.Width, nh - chrome.Height);
        SetWindowPos(home.Handle, IntPtr.Zero, nx, ny, nw, nh, 0x0114); // NOZORDER | NOACTIVATE | NOCOPYBITS
        Bounds = new(0, 0, nw - chrome.Width, nh - chrome.Height);
        Invalidate(); Update();
    }
    // Who is playing and the tools keep their distance to their own edge, the pages stay in the middle, the corner in the corner.
    void Place(int wide)
    {
        pins = null; heart = foot = float.NaN;
        if (rests || to?.Menu is not { } b || from?.Menu is not { } a) return;
        float part = (float)Math.Clamp(way.Value, 0, 1); static float Lerp(float a, float b, float t) => a + (b - a) * t;
        pins = [Lerp(a.Points[0], b.Points[0], part), wide / 2f, wide - Lerp(from.Picture.W - a.Points[2], to.Picture.W - b.Points[2], part), wide];
        heart = Lerp(from.Depth, to.Depth, part);
        if (from.Foot > 0 && to.Foot > 0) foot = Lerp(from.Reach, to.Reach, part);
    }
    void Compose(int wide, int high)
    {
        wide = Math.Min(wide, frame.W); high = Math.Min(high, frame.H);
        // Both pictures have letters of the same size at every moment and grow around the same line, so the new one appears
        // inside the outlines of the old one. The light never drops on the way.
        float size = (float)letters.Value, show = to == null ? 0 : Obsidian.Ease(Math.Clamp((part - .03f) / fade, 0, 1));
        var old = show < 1 ? new Fit(from!, size, squeeze, (float)bar.Value, wide, high, pins, heart, foot) : null;
        var next = to != null && show > 0 ? new Fit(to, size, 1, (float)bar.Value, wide, high, pins, heart, foot) : null;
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
        readonly float nav, bar, depth, reach;
        readonly int[]? menu, piece, low;
        readonly float letters;
        internal Fit(Portrait picture, float dpi, float squeeze, float foot, int wide, int tall, float[]? pins, float heart, float words = float.NaN)
        {
            p = picture; high = tall; depth = float.IsNaN(heart) ? p.Depth : heart;
            reach = words;
            float size = Math.Abs(dpi - p.Dpi) < .3f ? 1 : dpi / p.Dpi;
            scale = size * squeeze;
            dock = p.Bar == 0 || Math.Abs(foot - p.Bar) < .5f ? 1 : foot / p.Bar;
            nav = p.Nav * size; bar = p.Bar * dock; letters = size;
            at = Columns(scale, wide); under = Columns(dock, wide);
            if (pins == null || p.Menu is not { } groups) return;
            menu = Columns(size, wide);
            piece = Pieces(groups, pins, size, wide, false); low = Pieces(groups, pins, size, wide, true);
        }
        // For every column of the window the column of the group that stands there, or none.
        static int[] Pieces(MenuGroups groups, float[] pins, float size, int wide, bool low)
        {
            var piece = new int[wide]; Array.Fill(piece, -1);
            for (int i = 0, begin = 0; i < pins.Length; begin = groups.Ends[i++])
            {
                if (low && i == pins.Length - 1) break;
                float pin = size == 1 ? groups.Points[i] + MathF.Round(pins[i] - groups.Points[i]) : pins[i];
                int from = begin, to = groups.Ends[i], room = groups.Ground.H * 2 / 3;
                if (low && i == 1) to = Math.Max(from, to - room);
                if (low && i == 2) { from = Math.Max(groups.Ends[0], from - room); to = groups.Ends[3]; }
                int first = Math.Max(0, (int)MathF.Ceiling(pin + (from - groups.Points[i]) * size)), end = Math.Min(wide, (int)MathF.Ceiling(pin + (to - groups.Points[i]) * size));
                for (int x = first; x < end; x++) piece[x] = Math.Max(0, (int)MathF.Round(((x + .5f - pin) / size + groups.Points[i] - .5f) * 256));
            }
            return piece;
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
            if (piece != null && row + .5f < nav) { Menu(into, row); return; }
            float y = row + .5f, line, first = 0, last = src.H;
            if (y < nav) { line = y / letters; last = p.Nav; }
            else if (y >= high - bar) { line = src.H - (high - y) / dock; first = src.H - p.Bar; at = under; }
            else
            {
                // A list hangs from the menu, a page above the dock grows around its heart.
                float middle = nav + (high - nav - bar) * depth, page = p.Heart;
                if (scale == 1) middle = MathF.Floor(middle - page) + page;
                line = page + (y - middle) / scale;
                if (!float.IsNaN(reach))
                {
                    // The empty strip between the orb and the words takes what the two stand closer together or further apart.
                    float words = nav + (high - nav - bar) * reach, strip = p.Dpi / 12;
                    if (scale == 1) words = MathF.Floor(words - p.Foot) + p.Foot;
                    float top = middle + (p.Waist - page) * scale, end = words + (p.Waist + strip - p.Foot) * scale;
                    if (y >= end) line = p.Foot + (y - words) / scale;
                    else if (y > top) line = p.Waist + strip * (y - top) / (end - top);
                }
                first = p.Nav; last = src.H - p.Bar;
            }
            // The light of a page above the dock goes on beyond the picture, a list simply ends.
            if (p.Bar == 0 && (line < first || line >= last)) { into.Clear(); return; }
            int v = (int)MathF.Round((Math.Clamp(line, first + .5f, last - .5f) - .5f) * 256), y0 = Math.Clamp(v >> 8, (int)first, (int)last - 1), y1 = Math.Min(y0 + 1, (int)last - 1);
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
        internal void Bare(Span<uint> into, int row) { Array.Fill(piece!, -1); Array.Fill(low!, -1); Menu(into, row); }
        // The empty bar, with what each group adds to it. So the light under the menu stays whole between them.
        void Menu(Span<uint> into, int row)
        {
            var ground = p.Menu!.Ground; int v = (int)MathF.Round(((row + .5f) / letters - .5f) * 256);
            int y0 = Math.Clamp(v >> 8, 0, p.Nav - 1), y1 = Math.Min(y0 + 1, p.Nav - 1); uint fy = (uint)(v & 255);
            var g0 = ground.Row(y0); var g1 = ground.Row(y1); var a = p.Picture.Row(y0); var b = p.Picture.Row(y1);
            static uint At(Span<uint> a, Span<uint> b, int u, uint fy)
            {
                int x = u >> 8; uint fx = (uint)(u & 255);
                return x < 0 || x + 1 >= a.Length ? 0 : fx == 0 && fy == 0 ? a[x] : Mix(Mix(a[x], a[x + 1], fx), Mix(b[x], b[x + 1], fx), fy);
            }
            var piece = y0 >= p.Menu.Floor ? low : this.piece;
            for (int x = 0; x < into.Length; x++)
            {
                uint under = At(g0, g1, menu![x], fy); int u = piece![x];
                if (u < 0) { into[x] = under; continue; }
                uint full = At(a, b, u, fy), bare = At(g0, g1, u, fy);
                if (full == bare) { into[x] = under; continue; }
                uint sum = 0;
                for (int s = 0; s < 24; s += 8) sum |= (uint)Math.Clamp((int)(under >> s & 255) + (int)(full >> s & 255) - (int)(bare >> s & 255), 0, 255) << s;
                into[x] = sum;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static uint Mix(uint a, uint b, uint f) =>
            ((a & 0xFF00FF) * (256 - f) + (b & 0xFF00FF) * f >> 8 & 0xFF00FF) | ((a & 0xFF00) * (256 - f) + (b & 0xFF00) * f >> 8 & 0xFF00);
    }
    #if VERIFY_UI
    internal bool Moving => moving;
    internal double TestLetters => letters.Value;
    // One moment of the change as it would stand on the desktop.
    internal (Rectangle Window, Bitmap Picture) TestAt(double ms)
    {
        part = (float)(ms / span); bool end = ms >= span;
        var at = new Rectangle((int)Math.Round(x.At(ms, end)), (int)Math.Round(y.At(ms, end)), (int)Math.Round(w.At(ms, end)), (int)Math.Round(h.At(ms, end)));
        letters.At(ms, end); bar.At(ms, end); way.At(ms, end); Place(at.Width - chrome.Width);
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
            from?.Picture.Dispose(); to?.Picture.Dispose(); from?.Menu?.Dispose(); to?.Menu?.Dispose(); frame.Dispose();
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
