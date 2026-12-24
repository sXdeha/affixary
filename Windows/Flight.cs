using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Lens;

// The window on its way to another size. A pane over the monitor shows the whole movement, so the real window changes its
// size only once and unseen under it. The movement has its own thread and goes on while the page for the new size is made.
internal sealed class Flight : NativeWindow, IDisposable
{
    internal const double Near = 430, Far = 520;
    readonly Home home;
    readonly Rectangle pane, start, goal;
    readonly float opacity, corner, cornerEnd;
    readonly double span;
    readonly Lock gate = new();
    readonly ManualResetEventSlim seen = new(false), over = new(false);
    readonly Action landed;
    readonly Portrait from; Portrait? to;
    Pose first, guess, real;
    // The way as one number: 0 is the old size, 1 the new one. A second press turns it around with the speed it has.
    double place, speed, since, aim = 1, origin, push;
    // From this place on the parts lean to where the finished page has them.
    double joined = -1, shown, shownAt; bool fades = true;
    bool stop, paused, quiet;
    internal bool Back => aim == 0;
    internal Exception? Trouble { get; private set; }
    internal bool Ready => to != null;

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    Flight(Home home, Portrait from, Rectangle start, Rectangle goal, in Pose guess, double span, float corner, float cornerEnd, Action landed)
    {
        this.home = home; this.from = from; this.start = start; this.goal = goal; this.guess = real = guess; first = from.Rest; this.span = span;
        this.corner = corner; this.cornerEnd = cornerEnd; this.landed = landed; opacity = (float)home.Opacity; pane = Rectangle.Union(start, goal);
    }
    // Nothing when Windows cannot do it. Then the window takes its new size at once.
    internal static Flight? Begin(Home home, Portrait from, Rectangle start, Rectangle goal, in Pose guess, double span, float corner, float cornerEnd, Action landed)
    {
        var made = new Flight(home, from, start, goal, guess, span, corner, cornerEnd, landed);
        try
        {
            made.CreateHandle(new CreateParams
            {
                Caption = "", Parent = home.Handle, X = made.pane.X, Y = made.pane.Y, Width = made.pane.Width, Height = made.pane.Height,
                Style = unchecked((int)0x80000000), ExStyle = 0x00200000 | 0x08000000 | 0x80 // popup; without a picture of its own, never active, no button on the taskbar
            });
            SetWindowPos(made.Handle, 0, made.pane.X, made.pane.Y, made.pane.Width, made.pane.Height, 0x0050); // NOACTIVATE | SHOWWINDOW
        }
        catch (System.ComponentModel.Win32Exception) { from.Dispose(); return null; }
        new Thread(made.Run) { IsBackground = true, Name = "Flight", Priority = ThreadPriority.AboveNormal }.Start();
        // The page under the pane is only touched when its picture covers it.
        made.seen.Wait(400);
        if (!made.over.IsSet) return made;
        made.Dispose(); return null;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021) { m.Result = 3; return; } // MOUSEACTIVATE: stay as you are
        if (m.Msg == 0x0201) { home.FlightPress(new((short)(m.LParam.ToInt64() & 0xFFFF) + pane.X, (short)(m.LParam.ToInt64() >> 16 & 0xFFFF) + pane.Y)); return; }
        base.WndProc(ref m);
    }

    // The finished page for the new size.
    internal void Join(Portrait after)
    {
        lock (gate) { to = after; real = after.Rest; joined = place; shownAt = MotionClock.NowMs; }
    }
    internal void Turn()
    {
        lock (gate) { Move(MotionClock.NowMs); aim = 1 - aim; origin = place; push = speed; since = MotionClock.NowMs; shown = Shown(since); shownAt = since; fades = aim == 1; }
    }
    // A spring without a bounce. It leaves gently, is fast in the middle and settles into place.
    void Move(double now)
    {
        double ms = Math.Max(0, now - since), rate = 9.4 / span, gone = origin - aim, b = push + rate * gone, decay = Math.Exp(-rate * ms);
        place = aim + (gone + b * ms) * decay; speed = (push - rate * b * ms) * decay;
        if (Math.Abs(place - aim) * Math.Max(pane.Width, pane.Height) < .4 && ms > span * .5) { place = aim; speed = 0; }
    }
    double Shown(double now) => to == null ? 0 : fades ? Math.Min(1, shown + (now - shownAt) / 120) : Math.Max(0, shown - (now - shownAt) / 120);
    (Rectangle Window, Pose Pose, float Corner) At()
    {
        float t = (float)place;
        var window = Rectangle.FromLTRB((int)Math.Round(start.Left + (goal.Left - start.Left) * place), (int)Math.Round(start.Top + (goal.Top - start.Top) * place),
            (int)Math.Round(start.Right + (goal.Right - start.Right) * place), (int)Math.Round(start.Bottom + (goal.Bottom - start.Bottom) * place));
        float lean = joined < 0 ? 0 : (float)Math.Clamp((place - joined) / Math.Max(.001, 1 - joined), 0, 1);
        var pose = Pose.Lerp(first, Pose.Lerp(guess, real, lean), t);
        pose.W = window.Width; pose.H = window.Height;
        return (window, pose, corner + (cornerEnd - corner) * t);
    }

    sealed class Actor(IntPtr group, IntPtr effect, Dictionary<Portrait.Layer, IntPtr> surfaces)
    {
        internal readonly IntPtr Group = group, Effect = effect; internal IntPtr Floor; internal readonly List<IntPtr> Visuals = []; internal readonly List<Portrait.Layer?> Shows = [];
        internal readonly Dictionary<Portrait.Layer, IntPtr> Surfaces = surfaces;
    }
    Actor Cast(Compositor stage, Portrait of, IntPtr root, IntPtr below, IntPtr ink)
    {
        var made = new Actor(stage.Visual(), stage.Effect(), []);
        Compositor.Wear(made.Group, made.Effect); Compositor.Add(root, made.Group, below);
        // Each picture has its own black ground. Light has no body, so without it the picture underneath would shine through.
        var floor = stage.Visual(); made.Floor = floor; Compositor.Content(floor, ink); Compositor.Place(floor, pane.Width / 8f, pane.Height / 8f, 0, 0); Compositor.Add(made.Group, floor, 0);
        foreach (var layer in of.Layers) made.Surfaces[layer] = stage.Surface(layer.Image);
        return made;
    }
    static void Show(Compositor stage, Actor actor, Portrait of, in Pose pose, Rectangle window, Rectangle pane)
    {
        var parts = of.Parts(pose); float dx = window.X - pane.X, dy = window.Y - pane.Y;
        for (int i = 0; i < Math.Max(parts.Count, actor.Visuals.Count); i++)
        {
            if (i == actor.Visuals.Count) { var v = stage.Visual(); Compositor.Add(actor.Group, v, i > 0 ? actor.Visuals[i - 1] : actor.Floor); actor.Visuals.Add(v); actor.Shows.Add(null); }
            var part = i < parts.Count ? parts[i] : default;
            if (actor.Shows[i] != part.Of) { Compositor.Content(actor.Visuals[i], part.Of is { } layer ? actor.Surfaces[layer] : 0); actor.Shows[i] = part.Of; }
            if (part.Of == null) continue;
            Compositor.Place(actor.Visuals[i], part.Kx, part.Ky, part.X + dx, part.Y + dy);
            Compositor.Cut(actor.Visuals[i], part.Left, part.Top, part.Right, part.Bottom);
        }
    }
    void Run()
    {
        Compositor? stage = null; var free = new List<IntPtr>(); Actor? a = null, b = null; bool whole = false;
        try
        {
            stage = Compositor.Take();
            if (stage == null) return;
            IntPtr target = stage.Target(Handle), root = stage.Visual(), frame = stage.Clip(), see = stage.Effect(), ink;
            free.AddRange([target, root, frame, see]);
            Compositor.Frame(root, frame); Compositor.Wear(root, see); Compositor.Fade(see, opacity);
            using (var black = new Canvas(8, 8)) { for (int y = 0; y < 8; y++) black.Row(y).Fill(0xFF000000); ink = stage.Surface(black); free.Add(ink); }
            a = Cast(stage, from, root, 0, ink);
            Compositor.Root(target, root);
            since = MotionClock.NowMs;
            while (true)
            {
                bool there; Rectangle window; Pose pose; float round, show; Portrait? next;
                lock (gate)
                {
                    if (stop) break;
                    double now = MotionClock.NowMs;
                    if (paused) since = now; else if (whole) Move(now); else since = now;
                    (window, pose, round) = At(); next = to; show = (float)Shown(now);
                    // It ends when it stands and only the page that belongs there can be seen.
                    there = whole && !paused && place == aim && (aim == 1 ? show >= 1 : show <= 0);
                }
                if (next != null && b == null) b = Cast(stage, next, root, a.Group, ink);
                Compositor.Shape(frame, window.Left - pane.Left, window.Top - pane.Top, window.Right - pane.Left, window.Bottom - pane.Top, round);
                Compositor.Fade(a.Effect, show < 1 ? 1 : 0);
                if (show < 1) Show(stage, a, from, pose, window, pane);
                if (b != null) { Compositor.Fade(b.Effect, Obsidian.Ease(show)); if (show > 0) Show(stage, b, next!, pose, window, pane); }
                stage.Commit(); stage.Wait();
                #if VERIFY_UI
                lock (TestBeats) TestBeats.Add((MotionClock.NowMs, window, show));
                #endif
                if (!whole) { whole = true; DwmFlush(); seen.Set(); }
                if (there) break;
            }
        }
        // A lost graphics card ends the movement, not the app. The window then stands at its new size.
        catch (Exception e) { Trouble = e; }
        finally
        {
            if (whole && !stop) Land();
            else { over.Set(); seen.Set(); }
            leave.Wait(4000);
            foreach (var actor in new[] { a, b }.OfType<Actor>()) { free.AddRange(actor.Visuals); free.AddRange(actor.Surfaces.Values); free.AddRange([actor.Group, actor.Effect, actor.Floor]); }
            for (int i = 0; i < free.Count; i++) { var item = free[i]; Compositor.Free(ref item); }
            if (stage != null) Compositor.Return(stage);
            over.Set(); gone.Set();
        }
    }
    readonly ManualResetEventSlim leave = new(false), gone = new(false);
    void Land() { try { if (!home.IsDisposed) home.BeginInvoke(() => { if (!quiet) landed(); }); } catch (InvalidOperationException) { } }

    // The real window stands finished under the pane. The pane goes with the next picture of the screen.
    public void Dispose()
    {
        bool first = !quiet || Handle != 0; quiet = true;
        lock (gate) stop = true;
        if (first && Handle != 0) { DwmFlush(); DestroyHandle(); }
        leave.Set();
        if (first) ThreadPool.QueueUserWorkItem(_ => { gone.Wait(3000); from.Dispose(); to?.Dispose(); });
    }

    #if VERIFY_UI
    internal readonly List<(double At, Rectangle Window, float Shown)> TestBeats = [];
    internal Rectangle Goal => goal;
    internal double Span => span;
    internal bool Moving => !over.IsSet && !quiet;
    internal double TestPlace { get { lock (gate) return place; } }
    internal double TestLetters { get; private set; }
    internal void TestPause() { lock (gate) { origin = place; push = speed; paused = true; } }
    internal void TestResume() { lock (gate) { since = MotionClock.NowMs; paused = false; } }
    // One moment of the way as it stands on the screen, made by the processor from the same parts.
    internal (Rectangle Window, Bitmap Picture) TestAt(double ms)
    {
        lock (gate)
        {
            var (p, v, s, f) = (place, speed, since, shownAt);
            since = 0; Move(ms); double seen = joined < 0 ? 0 : Math.Clamp((ms - 60) / 120, 0, 1); joined = 0;
            var (window, pose, _) = At(); TestLetters = pose.Dpi; (place, speed, since, shownAt) = (p, v, s, f);
            using var a = new Canvas(window.Width, window.Height); from.Render(a, pose);
            if (to != null && seen > 0)
            {
                using var b = new Canvas(window.Width, window.Height); to.Render(b, pose); int weight = (int)(256 * Obsidian.Ease((float)seen));
                for (int y = 0; y < a.H; y++) Canvas.Lerp(a.Row(y), b.Row(y), weight);
            }
            return (window, new Bitmap(a.Image));
        }
    }
    #endif
}
