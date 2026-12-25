using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Lens;

internal enum StageTransitionKind
{
    PageSlide,       // Another page: the parts arrive one after another from the side of the menu they belong to
    SettingsTab,     // Another category inside the settings page
    ItemSwap,        // Another subject on the same page: the parts rise into place, the headline settles from a smaller size
    ItemTurn,        // The next or previous verdict: everything moves to the side the arrow points away from, like a card that is turned
    Unfold,          // The same page says something else: what is the same stays, what moved glides, what is new opens below it
    SoftCrossfade    // Reduced motion: opacity only
}

// One part of a page. Parts arrive in order, each a moment after the one before. A still part only blends in place.
// A gliding part was already on the old page, only somewhere else. It is never see-through.
internal readonly record struct Beat(Rectangle Area, float Delay, int Dx, int Dy, float Scale = 1, bool Still = false, bool Glide = false);

/// <summary>
/// Plays the change between two finished pages above the real controls. It is click-through and can be interrupted
/// at any frame: the next change starts from the picture on screen. It holds no memory while nothing moves.
/// </summary>
internal sealed partial class TransitionStage : Control
{
    internal const float Out = 150, Part = 340, Soft = 170;
    Canvas? from, to, ground, frame;
    Beat[] beats = [];
    Telling? told;
    double total;
    FrameTime time;
    int drift, sinks;
    // How long the old page can be seen. A page with a verdict clears sooner, so the two are never read together.
    float clears = Out;
    bool reduced, active;
    readonly Action<double> tickHandler;
    internal bool IsAnimating => active;
    // The old picture stands and the next page is still being made.
    internal bool Waiting => active && held;
    // The orb of the page is drawn above everything else, on its way from the old page to the new one.
    OrbShow? orb;
    float orbFrom, reached;
    Canvas? bare;
    internal (OrbShow Show, float Ms)? Orbit => orb == null ? null : (orb, orbFrom + reached);
    void DrawOrb(float ms)
    {
        reached = ms;
        if (orb == null || frame == null) return;
        using var g = Graphics.FromImage(frame.Image);
        Orb.Onto(frame, g);
        try { orb.Paint(g, orbFrom + ms, -Left, -Top); } finally { Orb.Onto(null, null); }
    }
    // The picture on screen without the orb, so the next change can go on moving it.
    Canvas Plain()
    {
        if (orb == null) return frame!.Clone();
        if (held) return (bare ?? frame!).Clone();
        Compose(reached, false);
        return frame!.Clone();
    }
    // Shares one timeline with the menu bar and the dock. The value is the progress of the light.
    internal Action<float>? Step;

    public TransitionStage()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        TabStop = false;
        BackColor = Color.Black;
        Visible = false;
        tickHandler = OnFrame;
    }

    protected override void WndProc(ref Message m)
    {
        // Pass every mouse hit straight through to the real WinForms controls underneath!
        if (m.Msg == 0x0084) { m.Result = (IntPtr)(-1); return; } // WM_NCHITTEST -> HTTRANSPARENT
        base.WndProc(ref m);
    }

    // The picture on screen: the running change, or the page with the light around it.
    // The bar with the choices stands above the page and does not scroll with it.
    internal Func<Sheet?>? Rail;
    void Crown(Canvas shot, Control page, Rectangle region, Backdrop light)
    {
        if (region.Y >= page.Top || Rail?.Invoke() is not { IsDisposed: false, IsHandleCreated: true } rail) return;
        using (var g = Graphics.FromImage(shot.Image)) { g.SetClip(new Rectangle(0, 0, region.Width, page.Top - region.Y)); light.Paint(g, region.Location); }
        Backdrop.Settled = rail;
        try { shot.Print(rail, new(rail.Left - region.X, rail.Top - region.Y)); } finally { Backdrop.Settled = null; }
    }
    internal Canvas? Shoot(Control page, Rectangle region, Backdrop light, bool live, bool tall = false)
    {
        if (page.IsDisposed || !page.IsHandleCreated || region.Width <= 0 || region.Height <= 0) return null;
        if (live && active && frame != null && Bounds == region) return Plain();
        var shot = Ground(region, light);
        if (live && active && frame != null)
        {
            using var shown = Plain();
            using var g = Graphics.FromImage(shot.Image);
            g.DrawImageUnscaled(shown.Image, Left - region.X, Top - region.Y);
            return shot;
        }
        try
        {
            // Only the page itself is drawn. Around it lies nothing but the light, which is already there.
            bool bar = page is ScrollableControl { VerticalScroll.Visible: true } && region.Right > page.Right - SystemInformation.VerticalScrollBarWidth;
            if (!bar && page.Controls.Count == 1 && page.Controls[0] is var sheet && (tall || sheet.Height <= region.Height * 3 / 2))
            {
                var at = sheet.Bounds; at.Offset(page.Left - region.X, page.Top - region.Y);
                shot.Print(sheet, at.Location);
                int end = page.Bottom - region.Y;
                if (at.Bottom > end && end < region.Height)
                {
                    using var g = Graphics.FromImage(shot.Image);
                    g.SetClip(new Rectangle(0, end, region.Width, region.Height - end));
                    light.Paint(g, region.Location);
                }
                Crown(shot, page, region, light);
                return shot;
            }
            var target = page.Bounds; target.Offset(-region.X, -region.Y);
            // Windows refuses a picture that begins above its edge, as it does when the bar at the top of a long page stays in place.
            if (target.X >= 0 && target.Y >= 0) page.DrawToBitmap(shot.Image, target);
            else
            {
                using var whole = Ground(new(page.Left, page.Top, page.Width, page.Height), light);
                page.DrawToBitmap(whole.Image, new(0, 0, page.Width, page.Height));
                using var g = Graphics.FromImage(shot.Image); g.DrawImageUnscaled(whole.Image, target.X, target.Y);
            }
            // The dark strip of the scroll bar is not part of the picture.
            if (GlassBar.Of(page) is { Visible: true } glass)
            {
                var strip = glass.Bounds; strip.Offset(-region.X, -region.Y);
                using var g = Graphics.FromImage(shot.Image);
                g.SetClip(strip); light.Paint(g, region.Location); glass.Draw(g, strip);
            }
            Crown(shot, page, region, light);
            return shot;
        }
        catch (Exception e) when (e is ArgumentException or ExternalException or InvalidOperationException) { shot.Dispose(); return null; }
    }
    internal static Canvas Ground(Rectangle region, Backdrop light)
    {
        var c = new Canvas(region.Width, region.Height);
        light.Fill(c, region.Location);
        return c;
    }

    // Keeps the old picture in place while the next one is being made, one step per frame.
    internal void Hold(Rectangle region, Canvas before, (OrbShow Show, float Ms)? shown = null)
    {
        // A change that is still running goes over into the picture without showing what lies behind it.
        Stop(keep: true);
        frame = before;
        if (Bounds != region) Bounds = region;
        active = held = true;
        if (shown is { } now)
        {
            // Only the orb goes on moving while the page is being made.
            bare = before; frame = before.Clone(); (orb, orbFrom) = now;
            time.Reset(); DrawOrb(0);
            MotionClock.Subscribe(tickHandler);
        }
        Raise();
        Visible = true;
        Invalidate();
        Update();
    }
    // The dock floats above every change, also in the first picture of it.
    internal Control? Above;
    void Raise()
    {
        if (Above is { IsDisposed: false, Visible: true } top && top.Parent is { } window && window == Parent && window.Controls.GetChildIndex(top) == 0) { if (window.Controls.GetChildIndex(this) != 1) window.Controls.SetChildIndex(this, 1); }
        else BringToFront();
    }
    bool held;
    // A part of the new page that goes on moving while the page arrives. It is drawn into the new picture before every step.
    internal sealed class Alive(Rectangle area, Canvas picture, Action<Graphics> paint)
    {
        readonly Canvas clean = Piece(picture, area);
        internal Rectangle Area => area;
        static Canvas Piece(Canvas picture, Rectangle area)
        {
            var c = new Canvas(area.Width, area.Height);
            for (int y = 0; y < area.Height; y++) picture.Row(area.Y + y)[area.Left..area.Right].CopyTo(c.Row(y));
            return c;
        }
        internal void Put(Canvas picture) => picture.Patch(area, paint, clean);
        internal void Dispose() => clean.Dispose();
    }
    Alive? alive;
    internal void Start(Rectangle region, Canvas? before, Canvas after, Canvas empty, IEnumerable<Beat> parts, bool soft, Telling? news = null, (OrbShow Show, float Ms)? act = null, Alive? moving = null)
    {
        if (held && before == null)
        {
            if (bare != null) { frame?.Dispose(); MotionClock.Unsubscribe(tickHandler); }
            before = bare ?? frame; frame = bare = null; orb = null; held = active = false;
        }
        else Stop(keep: true);
        from = before; to = after; ground = empty; alive = moving;
        reduced = soft || !ActionButton.Motion;
        sinks = reduced ? 0 : sink; sink = 0;
        beats = reduced ? [new(new(0, 0, region.Width, region.Height), 0, 0, 0, 1, true)] : [.. parts];
        told = reduced ? null : news;
        (orb, orbFrom) = act is { } turn ? (turn.Show, turn.Ms) : (null, 0);
        clears = !reduced && beats.Any(b => b.Scale != 1) || told != null || !reduced && orb is { Tells: true } ? Telling.Clear : Out;
        drift = reduced ? 0 : -beats.Where(b => !b.Still).Select(b => b.Dx).DefaultIfEmpty(0).Max(Math.Abs) * Math.Sign(beats.Sum(b => b.Dx)) / 2;
        total = reduced ? Soft : beats.All(b => b.Still) && told == null ? Soft : Math.Max(beats.Where(b => !b.Still).Select(b => b.Delay).DefaultIfEmpty(0).Max() + Part, told?.Length ?? 0);
        if (orb != null) total = Math.Max(total, orb.Length - orbFrom);
        frame = new Canvas(region.Width, region.Height);
        Bounds = region;
        time.Reset();
        active = true;
        Compose(0);
        Visible = true;
        Raise();
        Invalidate();
        MotionClock.Subscribe(tickHandler);
    }

    internal void Cancel() { if (active || Visible) Stop(); }

    void OnFrame(double nowMs)
    {
        if (!active || IsDisposed || !Visible) { Stop(); return; }
        float ms = (float)time.Step(nowMs);
        if (held)
        {
            if (bare == null || frame == null) return;
            frame.CopyFrom(bare); DrawOrb(ms); Invalidate();
            return;
        }
        if (ms >= total) { reached = ms; Stop(); return; }
        Compose(ms);
        Invalidate();
    }

    void Stop(bool keep = false)
    {
        bool ran = active;
        active = held = false;
        MotionClock.Unsubscribe(tickHandler);
        if (!keep) Visible = false;
        from?.Dispose(); to?.Dispose(); ground?.Dispose(); frame?.Dispose();
        bare?.Dispose(); alive?.Dispose(); alive = null;
        from = to = ground = frame = bare = null;
        told = null;
        if (ran) Step?.Invoke(1);
        orb = null;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Compose(float ms, bool full = true)
    {
        if (from == null || to == null || ground == null || frame == null) return;
        // The old page fades into the light and leans a little toward the side it leaves by.
        float clear = Obsidian.Ease(Math.Min(1, ms / clears));
        int stay = 256 - (int)(256 * clear), lean = (int)Math.Round(drift * clear);
        frame.CopyFrom(ground);
        alive?.Put(to);
        if (stay > 0 && !reduced)
        {
            int a = Math.Max(0, lean), b = Math.Min(frame.W, frame.W + lean);
            int fall = (int)Math.Round(sinks * FluidSpring.Ease(Math.Min(1, ms / Part)));
            for (int y = Math.Max(0, fall); y < Math.Min(frame.H, frame.H + fall); y++) Canvas.Lerp(frame.Row(y)[a..b], from.Row(y - fall)[(a - lean)..(b - lean)], stay);
        }
        foreach (var b in beats)
        {
            if (b.Glide) { Slide(b, (int)Math.Round(b.Dy * (1 - FluidSpring.Ease(Math.Clamp(ms / Part, 0, 1))))); continue; }
            if (b.Still) { Blend(b.Area, (int)(256 * Obsidian.Ease(Math.Min(1, ms / Soft)))); continue; }
            float u = Math.Clamp((ms - b.Delay) / Part, 0, 1);
            if (u <= 0) continue;
            float move = FluidSpring.Ease(u), alpha = FluidSpring.Ease(Math.Min(1, u * 1.3f));
            // On the sky only what stands on it moves, the picture behind it stays where it is.
            if (b.Scale != 1 && move < .995f) Scaled(b, move, alpha);
            else Shifted(b, (int)Math.Round(b.Dx * (1 - move)), (int)Math.Round(b.Dy * (1 - move)), (int)(256 * alpha));
        }
        told?.Draw(frame, ms);
        if (!full) return;
        DrawOrb(ms);
        Step?.Invoke(reduced ? Obsidian.Ease(Math.Min(1, ms / Soft)) : clear);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Blend(Rectangle area, int weight)
    {
        area.Intersect(new(0, 0, to!.W, to.H));
        for (int y = area.Top; y < area.Bottom; y++)
        {
            var row = frame!.Row(y)[area.Left..area.Right];
            from!.Row(y)[area.Left..area.Right].CopyTo(row);
            Canvas.Lerp(row, to.Row(y)[area.Left..area.Right], weight);
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Shifted(Beat b, int dx, int dy, int weight)
    {
        var src = Rectangle.Intersect(b.Area, new(0, 0, to!.W, to.H));
        int x0 = Math.Max(0, src.X + dx), x1 = Math.Min(frame!.W, src.Right + dx);
        if (x1 <= x0) return;
        for (int y = src.Y; y < src.Bottom; y++)
        {
            int ty = y + dy;
            if (ty < 0 || ty >= frame.H) continue;
            // From further away the light of the line would be seen as a strip. Only what stands in it goes along.
            if (Math.Abs(dy) > 16) Canvas.Stand(frame.Row(ty)[x0..x1], ground!.Row(ty)[x0..x1], to.Row(y)[(x0 - dx)..(x1 - dx)], ground.Row(y)[(x0 - dx)..(x1 - dx)], weight);
            else Canvas.Lerp(frame.Row(ty)[x0..x1], to.Row(y)[(x0 - dx)..(x1 - dx)], weight);
        }
    }
    void Slide(Beat b, int dy)
    {
        var src = Rectangle.Intersect(b.Area, new(0, 0, to!.W, to.H));
        for (int y = src.Y; y < src.Bottom; y++)
        {
            int at = y + dy;
            if (at < 0 || at >= frame!.H) continue;
            Canvas.Stand(frame.Row(at)[src.X..src.Right], ground!.Row(at)[src.X..src.Right], to.Row(y)[src.X..src.Right], ground.Row(y)[src.X..src.Right], 256);
        }
    }
    void Scaled(Beat b, float move, float alpha)
    {
        var src = Rectangle.Intersect(b.Area, new(0, 0, to!.W, to.H));
        if (src.Width <= 0 || src.Height <= 0) return;
        float s = b.Scale + (1 - b.Scale) * move;
        var dst = new RectangleF(src.X + src.Width * (1 - s) / 2 + b.Dx * (1 - move), src.Y + src.Height * (1 - s) / 2 + b.Dy * (1 - move), src.Width * s, src.Height * s);
        using var g = Graphics.FromImage(frame!.Image);
        using var fade = new ImageAttributes();
        fade.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(to.Image, [dst.Location, new PointF(dst.Right, dst.Top), new PointF(dst.Left, dst.Bottom)], src, GraphicsUnit.Pixel, fade);
    }

    // The dock floats above the page. It asks for the part of the running change behind it.
    internal bool PaintBehind(Graphics g, Rectangle area)
    {
        if (!active || frame == null || !Bounds.IntersectsWith(area)) return false;
        if (Left > area.Left || Right < area.Right) g.Clear(Obsidian.Void);
        g.DrawImageUnscaled(frame.Image, Left - area.X, Top - area.Y);
        return true;
    }

    #if VERIFY_UI
    internal double Length => total;
    internal bool TestGoalReady => active && !held && to != null;
    internal void TestStep(float ms) => Compose(ms);
    internal bool Tells => told != null;
    internal void TestHold() => MotionClock.Unsubscribe(tickHandler);
    internal void TestResume() { time.Reset(); MotionClock.Subscribe(tickHandler); }
    internal Bitmap? TestGoal()
    {
        if (to == null) return null;
        var goal = new Bitmap(to.Image);
        if (orb != null) { using var g = Graphics.FromImage(goal); orb.Paint(g, orbFrom + (float)total, -Left, -Top); }
        return goal;
    }
    // Where the orb is at this moment, and how much of the old and of the new verdict it shows.
    internal RectangleF TestOrb(float ms)
    {
        if (orb == null) return RectangleF.Empty;
        var at = orb.At(orbFrom + ms).Place; float r = at.R * 1.9f;
        return new(at.X - Left - r, at.Y - Top - r, r * 2, r * 2);
    }
    internal (float Old, float New) TestShown(float ms) => orb?.TestShown(orbFrom + ms) ?? (0, 0);
    internal Bitmap? SampleAt(float ms)
    {
        if (frame == null) return null;
        Compose(ms);
        return new Bitmap(frame.Image);
    }
    #endif

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!active || frame == null) { e.Graphics.Clear(Obsidian.Void); return; }
        MotionClock.Mark("stage");
        frame.Show(e.Graphics);
        MotionClock.Mark("stage end");
    }

    protected override void Dispose(bool disposing) { if (disposing) { Step = null; Stop(); } base.Dispose(disposing); }
}
