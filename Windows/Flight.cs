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

    // One of the two pages: its pictures on the graphics card.
    static Dictionary<Portrait.Layer, Compositor.Sheet> Cast(Compositor stage, Portrait of)
    {
        var made = new Dictionary<Portrait.Layer, Compositor.Sheet>();
        foreach (var layer in of.Layers) made[layer] = stage.Picture(layer.Image.W, layer.Image.H, layer.Image);
        return made;
    }
    static void Show(Compositor stage, Portrait of, Dictionary<Portrait.Layer, Compositor.Sheet> pictures, in Compositor.Sheet ink, in Pose pose, Rectangle window, float round)
    {
        stage.Draw(ink, window.Left, window.Top, window.Right, window.Bottom, window.Width, window.Height, window.Left, window.Top, window, round, 1);
        foreach (var p in of.Parts(pose))
        {
            float x = window.X + p.X, y = window.Y + p.Y;
            stage.Draw(pictures[p.Of], x + p.Left * p.Kx, y + p.Top * p.Ky, x + p.Right * p.Kx, y + p.Bottom * p.Ky, p.Kx, p.Ky, x, y, window, round, 1);
        }
    }
    void Run()
    {
        Compositor? stage = null; Compositor.Screen? screen = null; Dictionary<Portrait.Layer, Compositor.Sheet>? a = null, b = null; Compositor.Sheet ink = default, mix = default; bool whole = false;
        try
        {
            stage = Compositor.Take();
            if (stage == null) return;
            screen = stage.Open(Handle, pane.Width, pane.Height, opacity);
            using (var black = new Canvas(1, 1)) { black.Row(0)[0] = 0xFF000000; ink = stage.Picture(1, 1, black); }
            a = Cast(stage, from);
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
                if (next != null && b == null) b = Cast(stage, next);
                window.Offset(-pane.X, -pane.Y);
                bool mixed = b != null && show is > 0 and < 1;
                if (mixed)
                {
                    // The new page is finished by itself first and then laid over the old one as a whole.
                    if (mix.Image == 0) mix = stage.Picture(pane.Width, pane.Height);
                    stage.Begin(mix.Desk, mix.W, mix.H); Show(stage, next!, b!, ink, pose, window, 0);
                }
                stage.Begin(screen.Desk, screen.W, screen.H);
                if (b != null && show >= 1) Show(stage, next!, b, ink, pose, window, round); else Show(stage, from, a, ink, pose, window, round);
                if (mixed) stage.Draw(mix, window.Left, window.Top, window.Right, window.Bottom, 1, 1, 0, 0, window, round, Obsidian.Ease(show));
                #if VERIFY_UI
                if (TestAsk) { TestSeen = (stage.TestRead(screen), screen.W, window); TestAsk = false; }
                #endif
                Compositor.Present(screen);
                #if VERIFY_UI
                lock (TestBeats) TestBeats.Add((MotionClock.NowMs, window with { X = window.X + pane.X, Y = window.Y + pane.Y }, show));
                #endif
                if (!whole) { whole = true; DwmFlush(); DwmFlush(); seen.Set(); }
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
            foreach (var cast in new[] { a, b }) if (cast != null) foreach (var picture in cast.Values) { var p = picture; Compositor.Free(ref p); }
            Compositor.Free(ref ink); Compositor.Free(ref mix);
            if (screen != null) Compositor.Close(screen);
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
    internal volatile bool TestAsk;
    internal (uint[] Points, int Wide, Rectangle Window) TestSeen;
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
