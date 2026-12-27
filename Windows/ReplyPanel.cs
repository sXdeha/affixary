using static Lens.Theme;
namespace Lens;

internal sealed partial class Popup
{
    LensCue cue;
    internal int SoundId => cue.Id;
    // The sound belongs to the moment in which the icon lands.
    internal int ContactMs => ReducedFadeOnly || show == null ? 0 : (int)show.Lands - 12;
    LootReply? Explained => HasCards && !Demo && !Standalone ? cards[index] : null;
    // The closed card says what to do. Asking for the reasons belongs to the open one.
    #if VERIFY_UI
    internal bool TestRow;
    internal bool ExplainRow => Expanded && (TestRow || Explained is { } r && app.Explainable(r));
    #else
    internal bool ExplainRow => Expanded && Explained is { } r && app.Explainable(r);
    #endif
    internal bool ExplainBusy => Explained is { } r && app.Explaining && ReferenceEquals(app.ExplainFor, r);
    internal void Explain() { if (Explained is { } r) _ = app.Explain(r); }
    internal void RefreshExplanation()
    {
        if (!HasCards || closingPanel || IsDisposed || !IsHandleCreated) return;
        RedrawPanel(morph: true); RestartClock();
    }
    internal bool Showing(LootReply r)=>HasCards && ReferenceEquals(cards[index],r);
    // What moves on the panel right now, and the time it has had. Nothing of it exists while the panel rests.
    PanelShow? show;
    FrameTime showTime;
    float shownMs = -1;
    bool toolsTurn;
    // The panel that waited for this answer: its place, its brightness and what was written on it.
    (Rectangle Bounds, byte Opacity, Pixels Ink, Pixels Glow, OrbShow.State? Orb)? grownFrom;
    internal void GrowFrom(Popup waiting)
    {
        if (NoMotion || ReducedFadeOnly || !waiting.IsHandleCreated || waiting.IsDisposed || waiting.Leaving || waiting.Picture() is not { } seen) return;
        grownFrom = (waiting.Bounds, waiting.opacity, seen.Ink, seen.Glow, waiting.OrbState());
    }
    // The picture on screen taken apart into its light and everything that stands on it.
    (Pixels Ink, Pixels Glow)? Picture()
    {
        if (show != null)
        {
            show.Compose(Width, Height, null, bare: true); shownMs = -1;
            var light = Pixels.From(show.Ground, Width, Height);
            return (Pixels.From(show.Frame, Width, Height).Without(light), light);
        }
        if (layer == null || glow == null) return null;
        var ground = Pixels.From(glow);
        if (orb != null)
        {
            // The orb and its letters move on by themselves, only the text is taken along.
            using var still = (Bitmap)plain!.Clone();
            if (IsLoading) using (var g = Graphics.FromImage(still)) StatusLine(g, still.Width);
            return (Pixels.From(still).Without(ground), ground);
        }
        return (Pixels.From(layer).Without(ground), ground);
    }
    void Begin(PanelShow.Act act, Size goal, Size from, (Pixels Ink, Pixels Glow)? before = null, int dir = 0, bool fresh = false)
    {
        show?.Dispose(); show = null; shownMs = -1; settling = false;
        if (plain == null || glow == null || layer == null) return;
        if (act == PanelShow.Act.Arrive && grownFrom is { } seed) { before = (seed.Ink, seed.Glow); orbWas ??= seed.Orb; }
        AimOrb(act);
        show = new PanelShow(act, plain, glow, cue, cueAt, cueUnit, PanelDpi / 96f, verdictPart, columns, orb == null ? layer : plain, before, dir, fresh, new(Math.Max(goal.Width, from.Width), Math.Max(goal.Height, from.Height)), orb);
        showTime.Reset();
        StartMotionClock();
    }
    void Compose(int w, int h)
    {
        if (show == null) return;
        show.Compose(w, h, g => Outline(g, w, h));
        shownMs = show.Ms;
    }
    internal const string Pending = "EL_WAIT";
    internal bool IsLoading => message == Pending;
    readonly List<LootReply> cards = [];
    internal bool HasCards => cards.Count > 0;
    internal int Pages => cards.Count;
    internal bool Standalone => HasCards && (cards[0].Doctor || cards[0].Archive != null);
    internal bool Expanded { get; private set; }
    readonly string? classicLabel;
    readonly Color? classicInk;
    readonly bool classicDetails;
    internal int PanelWidth => classicDetails && Expanded ? 480 : Notice != null ? 440 : HasCards ? (Expanded ? 492 : 440) : IsLoading ? 400 : 480;
    internal int Inset => HasCards || Notice != null ? Odak.Group : 20;
    internal int Inner => PanelWidth - Inset * 2;
    bool detailHeld, closingPanel, fading, morphing, noticeAccentActive, clockSubscribed;
    readonly Action<double> motionHandler;
    double fadeMs, boundsMs, noticeAccentStartMs;
    FrameTime fadeTime, boundsTime;
    byte opacity = 1;
    Point anchorLocation;
    Rectangle boundsGoal;
    float noticeAccentProgress = 1f;
    #if VERIFY_UI
    internal byte CurrentOpacity => opacity;
    internal bool IsMorphing => morphing;
    internal bool IsSwapping => show != null;
    internal PanelShow? TestShow => show;
    internal void TestHold() => StopMotionClock();
    internal void TestRest() { show?.Dispose(); show = null; shownMs = -1; settling = false; if (morphing) { morphing = false; MovePairAtomic(boundsGoal, true); } SetOpacity(255); fading = false; }
    internal void TestBounds(double ms)
    {
        if (!morphing) return;
        bool done = ms >= boundsMs;
        MovePairAtomic(new((int)Math.Round(leftEdge.At(ms, done)), (int)Math.Round(topEdge.At(ms, done)), (int)Math.Round(extentX.At(ms, done)), (int)Math.Round(extentY.At(ms, done))), true);
    }
    internal Bitmap TestAt(float ms) { show!.Ms = ms; return CaptureLiveComposite(); }
    internal float NoticeAccentProgress => noticeAccentProgress;
    internal Bitmap CaptureProgressFrame(float accentProgress, float dwellRemainingRatio, float loadingSweep = -1f)
    {
        using var bmp = new Bitmap(layer!.Width, layer.Height);
        using var g = Graphics.FromImage(bmp);
        g.DrawImageUnscaled(layer, 0, 0);
        if (IsLoading && loadingSweep >= 0f && orb != null) { orbMs = loadingSweep * (float)TraceMs * 2; PaintOrb(g, bmp.Width, bmp.Height); }
        else if (IsLoading && loadingSweep >= 0f) { using var orbit = Waiting(bmp.Width, bmp.Height, loadingSweep); g.DrawImageUnscaled(orbit.Image, 0, 0); }
        else if (Notice != null)
        {
            EdgeLine(g, bmp.Width, 3, Math.Clamp(accentProgress, 0f, 1f), 230);
            EdgeLine(g, bmp.Width, bmp.Height * 96f / PanelDpi - 6, Math.Clamp(dwellRemainingRatio, 0f, 1f), 150);
        }
        if (Dismiss is { IsDisposed: false } d)
        {
            using var bar = new Bitmap(Math.Max(1, d.Width), Math.Max(1, d.Height));
            using (var bg = Graphics.FromImage(bar)) d.RenderTools(bg);
            g.DrawImageUnscaled(bar, d.Left - Left, d.Top - Top);
        }
        return (Bitmap)bmp.Clone();
    }
    internal Bitmap CaptureLiveComposite()
    {
        int w = Math.Max(1, Width), h = Math.Max(1, Height);
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        PaintSurface(g, w, h);
        DrawProgress(g);
        if (Dismiss is { IsDisposed: false } d)
        {
            using var bar = new Bitmap(Math.Max(1, d.Width), Math.Max(1, d.Height));
            using (var bg = Graphics.FromImage(bar)) d.RenderTools(bg);
            g.DrawImageUnscaled(bar, d.Left - Left, d.Top - Top);
        }
        return bmp;
    }
    #endif

    void StartMotionClock()
    {
        if (clockSubscribed) return;
        clockSubscribed = true;
        MotionClock.Subscribe(motionHandler);
    }

    void StopMotionClock()
    {
        if (!clockSubscribed) return;
        clockSubscribed = false;
        MotionClock.Unsubscribe(motionHandler);
    }

    // The card has the size it is going to have.
    internal bool Stands => !morphing || Size == boundsGoal.Size;
    void MovePairAtomic(Rectangle popupBounds, bool sizeChanged)
    {
        if (Dismiss is { IsDisposed: false, IsHandleCreated: true } d)
        {
            MotionClock.DeferOverlayPair(Handle, popupBounds, d.Handle, d.TargetBoundsFor(popupBounds), sizeChanged);
            d.Shape();
        }
        else
        {
            MotionClock.DeferOverlayPair(Handle, popupBounds, IntPtr.Zero, Rectangle.Empty, sizeChanged);
        }
    }

    FluidSpring alphaSpring, leftEdge, topEdge, extentX, extentY;
    static Rectangle Small(Rectangle full, double wide, double high, int drop)
    {
        int w = (int)(full.Width * wide), h = (int)(full.Height * high);
        return new(full.X + (full.Width - w) / 2, full.Y + drop, w, h);
    }
    // The window itself glides to its place and size. A new goal keeps the speed it has.
    void GlideTo(Rectangle goal, double ms)
    {
        var at = Bounds;
        leftEdge.Aim(at.X, goal.X, ms, morphing); topEdge.Aim(at.Y, goal.Y, ms, morphing);
        extentX.Aim(at.Width, goal.Width, ms, morphing); extentY.Aim(at.Height, goal.Height, ms, morphing);
        boundsGoal = goal; boundsMs = ms; boundsTime.Reset(); morphing = true;
        StartMotionClock();
    }

    void PaintSurface(Graphics g, int w, int h, bool screen = false)
    {
        if (show != null)
        {
            Compose(w, h);
            if (screen) show.Frame.Show(g); else g.DrawImage(show.Frame.Image, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
            return;
        }
        g.Clear(Black);
        if (layer == null) return;
        if (orb != null && plain != null && (settling || IsLoading)) { PaintOrb(g, w, h); return; }
        if (IsLoading && glow != null)
        {
            using var waiting = Waiting(w, h, ReducedFadeOnly || NoMotion ? 0 : TracePhase);
            if (screen) waiting.Show(g); else g.DrawImageUnscaled(waiting.Image, 0, 0);
            return;
        }
        // While the size changes the picture stays centered in the window, so the headline never jumps.
        g.DrawImageUnscaled(layer, (w - layer.Width) / 2, 0);
        Outline(g, w, h);
    }
    // While an answer is on its way two lights run around the edge.
    Canvas Waiting(int w, int h, float phase)
    {
        var made = new Canvas(w, h);
        using (var g = Graphics.FromImage(made.Image)) { g.Clear(Black); g.DrawImageUnscaled(layer!, (w - layer!.Width) / 2, 0); Outline(g, w, h); }
        PanelShow.Orbit(made, w, h, PanelDpi / 96f, Gold, phase);
        return made;
    }

    // The card with an orb that still moves. The rest of the picture stands.
    bool settling;
    float OrbNow => orb == null ? 0 : show != null ? show.OrbMs : settling || IsLoading ? orbMs : orb.Show.Tail;
    Rectangle OrbArea { get { float r = orb!.R * Orb.Reach + 3; int mid = (Width - (plain?.Width ?? Width)) / 2; return Rectangle.Ceiling(new RectangleF(orb.At.X + mid - r, orb.At.Y - r, r * 2, r * 2)); } }
    void PaintOrb(Graphics g, int w, int h)
    {
        float mid = (w - plain!.Width) / 2;
        g.Clear(Black); g.DrawImageUnscaled(plain, (int)mid, 0);
        // The orb draws between the pixels. The edge of the panel has to stay on them, or its line gets wider for a moment.
        var saved = g.Save();
        orb!.Lines(g, mid, 0, 1);
        if (orb.Word != "") orb.Spell(g, mid, 0, orbMs - OrbCard.Hit, 0, orb.Show.Tells);
        orb.Show.Paint(g, orbMs, mid, 0, orb.At);
        g.Restore(saved);
        if (IsLoading) StatusLine(g, w);
        Outline(g, w, h);
    }
    // Beside the orb there is no room for a sentence, so the state of the request stands under the name.
    void StatusLine(Graphics g, int w)
    {
        int y = 58 + (int)MathF.Ceiling(OrbR * Orb.Reach) + 36; float u = PanelDpi / 96f;
        using var face = Obsidian.CreateFont((int)(13 * u));
        Draw(g, statusSeen = HeaderText, face, new Rectangle((int)(10 * u), (int)(y * u), w - (int)(20 * u), (int)(20 * u)), app.Queue.Paused ? Warn : Obsidian.InkSoft, false, true);
    }
    string statusSeen = "";
    internal string BarText => orb != null && IsLoading ? "" : HeaderText;

    internal bool ReducedFadeOnly => !ActionButton.Motion;

    internal bool NoMotion
    {
        get
        {
            #if VERIFY_UI
            if (TestOffscreen) return !TestAnimation;
            #endif
            // Reduced motion uses a gentler opacity-only fade (never zero feedback); only offscreen non-motion tests skip timers.
            return false;
        }
    }

    internal void SetOpacity(byte alpha)
    {
        opacity = alpha;
#if VERIFY_UI
        if (TestGhost) alpha = Math.Min(alpha, (byte)2);
#endif
        // The buttons first: when a new card takes over, its bar never leaves a hole in the one below.
        if (Dismiss is { IsDisposed: false, IsHandleCreated: true } h)
        {
            #if VERIFY_UI
            if (opacity > 2 && !h.TestPainted) TestBare = true;
            #endif
            SetLayeredWindowAttributes(h.Handle, 0, alpha, 2);
        }
        SetLayeredWindowAttributes(Handle, 0, alpha, 2);
    }

    const double EnterMs = 190, ExitMs = 200, CalmMs = 130;
    void Animate(bool exit)
    {
        if (exit && closingPanel) return;
        if (NoMotion)
        {
            noticeAccentProgress = 1f; noticeAccentActive = false;
            if (exit) Close(); else SetOpacity(255);
            return;
        }
        // Interruptible: turning around starts from the brightness, the place and the speed on screen.
        bool reversing = fading, back = !exit && closingPanel;
        closingPanel = exit;
        fading = true;
        if (exit) { timer.Stop(); noticeAccentActive = false; }
        else if (Notice != null && !ReducedFadeOnly && !back)
        {
            noticeAccentProgress = 0f;
            noticeAccentActive = true;
            noticeAccentStartMs = MotionClock.NowMs;
        }
        else
        {
            noticeAccentProgress = 1f;
            noticeAccentActive = false;
        }
        if (!ReducedFadeOnly)
        {
            var rest = new Rectangle(anchorLocation, layer?.Size ?? Size);
            if (exit) GlideTo(Small(rest, .94, .90, 14), 260);
            else if (back) GlideTo(rest, 300);
        }
        fadeMs = ReducedFadeOnly ? CalmMs : exit ? ExitMs : EnterMs;
        alphaSpring.Aim(opacity <= 1 ? 0 : opacity, exit ? 0 : 255, fadeMs, reversing);
        fadeTime.Reset();
        StartMotionClock();
    }

    internal void DismissPanel() => Animate(true);

    void Frame(double nowMs)
    {
        if (IsDisposed) { StopMotionClock(); return; }
        bool needPaint = false;
        if (fading)
        {
            double ms = fadeTime.Step(nowMs);
            bool done = ms >= fadeMs;
            byte nextOpacity = (byte)Math.Clamp(Math.Round(alphaSpring.At(ms, done)), 0, 255);
            if (nextOpacity != opacity) SetOpacity(nextOpacity);
            if (done)
            {
                fading = false;
                if (closingPanel) { StopMotionClock(); Close(); return; }
            }
        }
        if (show != null)
        {
            show.Ms = (float)showTime.Step(nowMs);
            if (show.Ms >= show.Length)
            {
                orbMs = show.OrbMs; settling = orb != null && orbMs < orb.Show.Tail; orbLast = nowMs;
                show.Dispose(); show = null; shownMs = -1; grownFrom = null;
            }
            needPaint = true;
            // The light behind the toolbar is the light of the panel. It changes softly, every second frame is enough for it.
            if (show == null || (toolsTurn = !toolsTurn)) Dismiss?.Invalidate();
        }
        else if (orb != null && (settling || IsLoading && !closingPanel && !ReducedFadeOnly))
        {
            // Only the smoke still moves. About fifty steps a second are enough for it, the rest belongs to the game.
            double step = nowMs - orbLast;
            if (step >= 18)
            {
                orbMs += (float)Math.Min(step, 60); orbLast = nowMs;
                if (settling && orbMs >= orb.Show.Tail) { settling = false; needPaint = true; }
                else
                {
                    Invalidate(OrbArea);
                    // The letters cool down a little longer than the panel moves.
                    if (settling && orb.Word != "" && orbMs < OrbCard.Hit + Orb.Cools) Invalidate(verdictPart with { X = 2, Width = Width - 4 });
                }
            }
        }
        if (morphing)
        {
            double ms = boundsTime.Step(nowMs);
            bool done = ms >= boundsMs;
            int nx = (int)Math.Round(leftEdge.At(ms, done)), ny = (int)Math.Round(topEdge.At(ms, done));
            int nw = Math.Max(1, (int)Math.Round(extentX.At(ms, done))), nh = Math.Max(1, (int)Math.Round(extentY.At(ms, done)));
            // Stop resizing each HWND for the final one or two pixels of spring travel.
            if (Math.Abs(nw - boundsGoal.Width) <= 2) nw = boundsGoal.Width;
            if (Math.Abs(nh - boundsGoal.Height) <= 2) nh = boundsGoal.Height;
            var bounds = new Rectangle(nx, ny, nw, nh);
            if (Bounds != bounds) MovePairAtomic(bounds, sizeChanged: Size != bounds.Size);
            needPaint = true;
            if (done) { morphing = false; Dismiss?.Shape(); Dismiss?.Invalidate(); }
        }
        if (noticeAccentActive)
        {
            float t = (float)Math.Clamp((nowMs - noticeAccentStartMs) / 240.0, 0.0, 1.0);
            noticeAccentProgress = Obsidian.EaseOutStrong(t);
            int h = Math.Max(3, DeviceDpi / 32);
            Invalidate(new Rectangle(0, 0, Width, h + 2));
            if (t >= 1f) { noticeAccentProgress = 1f; noticeAccentActive = false; }
        }
        bool tracing = Working && !closingPanel && !ReducedFadeOnly;
        if (tracing)
        {
            // A slow light needs no more than about seventy steps a second. The game keeps the rest.
            float at = (float)(nowMs / TraceMs % 1);
            if (Math.Abs(at - TracePhase) * TraceMs >= 13)
            {
                TracePhase = at;
                if (IsLoading && orb == null) Invalidate();
                Dismiss?.PulseLens();
            }
        }
        if (needPaint) Invalidate();
        if (!tracing && !fading && !settling && show == null && !morphing && !noticeAccentActive) StopMotionClock();
    }

    internal bool Demo;
    readonly HashSet<LootReply> unread = new();
    int index;
    internal bool Pinned { get; private set; }
    internal int Number => index + 1;
    Rectangle area;
    ReadingClock clock = new(0);
    long last, total;
    // One turn of the light that runs while a request is on its way.
    const double TraceMs = 2100;
    internal float TracePhase { get; private set; }
    internal bool Working => IsLoading || (HasCards && !Standalone && app.Queue.Count > 0 && !app.Queue.Paused);
    internal bool Leaving => closingPanel;

    internal LensState OverlayState =>
        Notice != null ? (Notice.IsError ? LensState.Error : Notice.IsWarning ? LensState.Capturing : LensState.Completed) :
        Working ? LensState.Analyzing :
        Bridge ? (app.AskWarning || app.RetiredDraft ? LensState.Error : LensState.Capturing) :
        app.AskWarning ? LensState.Error :
        HasCards ? LensState.Completed : LensState.Idle;

    // What stands beside the mark while nobody looks at the buttons: only something the card itself does not say.
    internal bool Speaks => Bridge || Demo || Standalone || Working || app.Queue.Paused || Notice == null && HasCards && (unread.Count > 0 || cards[index].TopPick || app.LastResult == Words.Failed && app.AskWarning);

    internal string HeaderText
    {
        get
        {
            if (Notice is { Plain: true } || Notice?.Context != null) return app.P.Name + " · " + Level(app.P);
            if (Notice != null) return Notice.CharacterName + " · " + Notice.Slot;
            if (Bridge) return app.Service.Label + " · " + app.PendingDrafts.Count;
            if (Demo) return Words.DEMO;
            if (Standalone) return cards[index].Archive ?? Words.Nav[5];
            if (app.Queue.Paused) return Words.SendPaused;
            if (Working)
            {
                if (app.Reconnecting) return Words.Reconnecting;
                bool vendor = (app.Queue.Active.FirstOrDefault() ?? app.Queue.Waiting.FirstOrDefault())?.Vendor == true;
                string mode = vendor ? Words.VendorShort : app.Service.Label;
                return app.Queue.Active.Length > 0 ? $"{mode} · {(app.ElapsedLabel == "" ? Words.Connecting : Words.Evaluating3 + app.ElapsedLabel)}" + (app.Backlog > 0 ? $" · +{app.Backlog}" : "") :
                    Words.WaitingItems(app.Backlog);
            }
            if (HasCards && app.LastResult == Words.Failed && app.AskWarning) return Words.LastRequestFailed;
            if (!HasCards) return app.P.Name + " · " + Level(app.P);
            var r = cards[index];
            if (unread.Count > 0) return Words.NewUseArrows(unread.Count);
            return (r.TopPick ? Words.TopPick2 : r.Vendor ? Words.VendorShort : r.Source) +
                (r.Cached ? (r.Vendor ? Words.Cached : "") : r.Timing != "" ? " · " + r.Timing : "");
        }
    }

    internal void TogglePin() { Pinned = !Pinned; Dismiss?.Invalidate(); }
    void RestartClock()
    {
        total = IsLoading ? 0 : Notice != null ? Math.Max(3800, 1800 + (Notice.StatusLabel.Length + Notice.Detail.Length) * 45) : Bridge ? (app.S.ReplySeconds == 0 ? 0 : Math.Max(25, app.S.ReplySeconds) * 1000) : IsAnswer ? app.S.ReplySeconds * 1000 : result == null ? 3500 : app.S.Seconds * 1000;
        if(total>0 && HasCards && !Expanded && cards[index].Reason.Length>150)
            total=Math.Max(total,Math.Min(30000,cards[index].Reason.Length*48));
        if(total>0 && Explained is { } told && app.Explanation(told) is { Length: > 0 } text)
            total=Math.Max(total,Math.Min(30000,4000+text.Length*60));
        clock = new(total); last = Environment.TickCount64;
    }

    long nextAreaCheck;
    void FollowGame(long now)
    {
        #if VERIFY_UI
        if (TestOffscreen) return;
        #endif
        if (now < nextAreaCheck || Dismiss?.Capture == true || Screen.PrimaryScreen is not Screen primary) return;
        nextAreaCheck = now + 1200;
        var current = OverlayLayout.Area(primary.WorkingArea, app.S.PrimaryOnly ? null : app.Capture.GameArea(), app.S.PrimaryOnly);
        if (current == area) return;
        Relocate(current);
    }

    internal void Relocate(Rectangle target)
    {
        if (target.Width <= 0 || target.Height <= 0) return;
        var saved = OverlayLayout.SavePoint(area, Size, Location);
        area = target;
        Drag(OverlayLayout.RestorePoint(area, Size, saved.X, saved.Y));
        RedrawPanel(); RestartClock();
    }

    #if VERIFY_UI
    internal bool? TestPointed;
    #endif
    void Pulse()
    {
        if (HasCards || Bridge)
        {
            bool down = GameCopy.DetailKey();
            if (down && !detailHeld) ToggleDetails();
            detailHeld = down;
        }
        bool here = Bounds.Contains(Cursor.Position);
        #if VERIFY_UI
        here = TestPointed ?? here;
        #endif
        Dismiss?.Near(here);
        var now = Environment.TickCount64;
        bool busy = Working;
        FollowGame(now);
        var paused = Reading || busy;
        bool done = clock.Advance(ReadingClock.Elapsed(now, last), paused); last = now;
        if (done)
        {
            if (index + 1 < cards.Count) Turn(1);
            else DismissPanel();
            return;
        }
        if (busy) { if (orb != null && IsLoading && statusSeen != HeaderText) Invalidate(); Dismiss?.Invalidate(); if (!NoMotion && !ReducedFadeOnly) StartMotionClock(); }
        if ((IsAnswer || Notice != null) && total > 0 && !paused)
        {
            int h = 7 * PanelDpi / 96 + 1;
            Invalidate(new Rectangle(Width / 2 - 70 * PanelDpi / 96, Height - h, 140 * PanelDpi / 96, h));
        }
    }

    void DrawProgress(Graphics g)
    {
        if (IsLoading) return;
        if (Notice != null) EdgeLine(g, Width, 3, noticeAccentProgress, 230);
        else if (!IsAnswer) return;
        // The remaining time shrinks toward the middle, in the color of the verdict.
        if (total > 0) EdgeLine(g, Width, Height * 96f / PanelDpi - 6, (float)((double)clock.Remaining / total) * (show?.Bar ?? 1), 150);
    }
    void EdgeLine(Graphics g, int width, float y, float ratio, int alpha)
    {
        float u = PanelDpi / 96f, w = 132 * u * ratio;
        if (w < 3 * u) return;
        var saved = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var line = Theme.Round(new RectangleF((width - w) / 2, y * u, w, 2.5f * u), 1.25f * u);
        using var ink = new SolidBrush(Color.FromArgb(alpha, EdgeAccent));
        g.FillPath(ink, line);
        g.Restore(saved);
    }

    internal void Drag(Point point)
    {
        var at = OverlayLayout.Clamp(area, Size, point);
        anchorLocation = at;
        MovePairAtomic(new Rectangle(at.X, at.Y, Width, Height), sizeChanged: false);
        // The hand leads. The rest of a running change of size continues from there.
        if (morphing && !closingPanel)
        {
            var end = OverlayLayout.Clamp(area, boundsGoal.Size, at);
            anchorLocation = end;
            morphing = false; GlideTo(new(end, boundsGoal.Size), 220);
        }
    }

    internal void RememberPosition()
    {
        var key = OverlayLayout.SavePoint(area, Size, Location);
        app.S.PanelX = key.X; app.S.PanelY = key.Y;
        app.SavePanelSettings();
    }

    internal bool Reading => Pinned || ExplainBusy || Bounds.Contains(Cursor.Position) || Dismiss?.Interacting == true;
    internal void Receive(IEnumerable<LootReply> items)
    {
        bool follow = !Reading;
        int previous = cards.Count;
        var additions = items.ToArray();
        Append(additions);
        if (follow && additions.Length > 0)
        {
            index = Math.Max(0, Math.Min(previous, Pages - additions.Length));
            freshCard = true;
            Turn(0, morph: false, forceCrossfadeDir: 1);
        }
    }

    internal void Append(IEnumerable<LootReply> items)
    {
        if (closingPanel) { Animate(false); timer.Start(); }
        foreach (var item in items) { cards.Add(item); unread.Add(item); }
        while (cards.Count > 64)
        {
            int remove = index > 0 ? 0 : 1;
            unread.Remove(cards[remove]); cards.RemoveAt(remove);
            if (index > 0) index--;
        }
        RestartClock();
        Dismiss?.Invalidate(); Invalidate();
    }

    internal void ToggleDetails()
    {
        if (Bridge && !closingPanel) { app.ReviewDrafts(); return; }
        if (!HasCards) return;
        if (closingPanel) { Animate(false); timer.Start(); }
        Expanded = !Expanded; Turn(0, morph: true);
    }

    internal void Turn(int direction, bool morph = false, int forceCrossfadeDir = 0)
    {
        if (!HasCards) return;
        int prevIndex = index;
        index = (index + direction + Pages) % Pages;
        unread.Remove(cards[index]);
        int dir = forceCrossfadeDir != 0 ? forceCrossfadeDir : (!morph && prevIndex != index ? (direction >= 0 ? 1 : -1) : 0);
        RedrawPanel(morph, crossfadeDir: dir); RestartClock();
    }

    void RedrawPanel(bool morph = false, int crossfadeDir = 0)
    {
        // The picture on screen is taken first, the new panel replaces the parts it was drawn from.
        bool moves = !NoMotion && IsHandleCreated && layer != null && Dismiss != null && (morph && !ReducedFadeOnly || crossfadeDir != 0);
        var before = moves ? Picture() : null;
        if (before != null) { orbWas = OrbState(); orbOld = orb; }
        bool arrived = freshCard; freshCard = false;
        grownFrom = null;
        var next = RenderPanel();
        var from = Size;
        // The headline keeps its place on the screen, the panel grows around it.
        int left = morphing ? boundsGoal.X + (boundsGoal.Width - next.Width) / 2 : anchorLocation.X + (layer?.Width - next.Width ?? 0) / 2;
        var point = OverlayLayout.Clamp(area, next.Size, new Point(left, anchorLocation.Y));
        anchorLocation = point;
        layer?.Dispose(); layer = next;
        show?.Dispose(); show = null; shownMs = -1; settling = false;
        var goal = new Rectangle(point, next.Size);
        if (moves && before != null)
        {
            Begin(ReducedFadeOnly ? PanelShow.Act.Calm : morph ? PanelShow.Act.Unfold : PanelShow.Act.Turn, next.Size, from, before, crossfadeDir, arrived);
            if (ReducedFadeOnly) { morphing = false; MovePairAtomic(goal, Size != goal.Size); }
            else if (Bounds != goal) GlideTo(goal, 300);
        }
        else
        {
            morphing = false;
            MovePairAtomic(goal, Size != goal.Size);
        }
        Dismiss?.Shape(); Dismiss?.Invalidate(); Invalidate();
    }
    // The next card to be shown has just been judged, so it arrives with everything a new panel has.
    bool freshCard;

    internal static Color Ink(string verdict) => verdict switch
    {
        "HEALTH" => Good,
        "TAKILI" or "MATCH" => Soft,
        "LEVEL" => Bad,
        "BUY" or "VALUE" or "TAK" or "GİY" => Good,
        "KORU" => White,
        "PASS" or "SAT" or "PARÇALA" or "GEÇ" or "ATLA" => Bad,
        _ => Warn
    };

    // Keep the toolbar and its hit targets independent of the card contents. Returns the height in logical pixels.
    int CardPanel(Sheet s, LootReply card)
    {
        int w = s.W, cx = w / 2;
        s.BackColor = Black;
        var candidate = Demo || card.Archive != null ? null : result?.Next ?? app.ItemForDisplay(card);
        var slot = Odak.SlotFor(card, candidate);
        cue = LensCue.For(card,candidate,Odak.GapFor(app.P,candidate,slot),classicLabel);
        var worn = Demo || card.Doctor || card.Archive != null || slot == "" || app.P.Sources.GetValueOrDefault(slot) == AutoGear.Drop ? null :
            LiveBuild.SlotsFor(app.P).Contains(slot) ? app.P.At(slot)?.Name : null;
        // The first card of the sample is a weapon, the second a body armour, the third an amulet.
        orbSlot = Demo && card.Slot == "" ? index switch { 0 => "Main Hand", 1 => "Body", _ => "Amulet" } : slot != "" ? slot : candidate != null && Slots.For(candidate.Kind) is [var first, ..] ? first : "";
        string context = card.Doctor ? "Set " + app.P.Set : card.Vendor ? (slot == "" ? "" : slot + "   ·   ") + card.PriceLabel : slot == "" ? "" : Words.WearingNow(slot, worn);
        if (worn != null && !card.Vendor && candidate != null && HandSwap.Falls(app.P, candidate, slot) is { } falls && Words.WearingBoth(candidate, slot, worn, falls.Name) is var both && s.Measure(both, 13) <= w) context = both;
        int y = Hero(s, context, card.Doctor ? app.P.Name : card.Name, cue.Text, cue.Ink, candidate, card.Doctor);
        void Block(string value, int x, int size, bool bold, Color color, int gap = 6, IReadOnlyList<string>? itemNames = null)
        {
            if (x == 0) { y = s.CenterText(value, cx, y, w - 6, size, color, itemNames) + gap; return; }
            int h = s.TextHeight(value, w - x, size, itemNames);
            s.WrappedSemantic(value, size, new Rectangle(s.Px(x), s.Px(y), s.Px(w - x), s.Px(h + 4)), color, itemNames);
            y += h + gap;
        }

        var summary = card.HasChanges && !card.Doctor && card.Archive == null
            ? Obsidian.FromReply(card, 3, balanceSides: true) : [];
        bool review = !card.Doctor && !card.Local && card.Archive == null && !card.Unreadable;
        bool deficit = cue.Id==17 && !Odak.Guarded(card);
        bool guided = review && (summary.Count > 0 || Odak.Guarded(card) || deficit);
        // What there is to say, the most important first. The closed card takes the first sentence, and one more only after a warning.
        var told = review ? app.Explanation(card) : "";
        var names = ItemHighlight.CollectVerifiedNames(app.P, card, cards, candidate);
        var says = new List<(string Text, int Size, bool Bold, Color Ink, IReadOnlyList<string>? Names, bool Warns)>();
        void Say(string text, int size, bool bold, Color ink, IReadOnlyList<string>? marked = null, bool warns = false) { if (text != "") says.Add((text, size, bold, ink, marked, warns)); }
        // What stops the item is the answer itself. Alone on the closed card, before anything the model wrote.
        string stop = review ? card.Obstacle ?? "" : "";
        if (stop != "") Say(Odak.CleanReason(stop, slot, compact: !Expanded), Odak.Body, false, White, names);
        else if (review && card.Verdict=="SAKLA" && !string.IsNullOrWhiteSpace(card.Conditions) && card.Conditions is not ("-" or "?"))
            Say(Odak.Later(card), Odak.Note, true, Soft, null, true);
        else if (review && Odak.Condition(card) is { Length: > 0 } condition && (Odak.Guarded(card) || !card.Reason.StartsWith(condition,StringComparison.Ordinal)))
            Say(condition, Odak.Note, true, Soft, null, true);
        string lead = !guided || stop != "" ? "" : deficit && !Expanded ? (Words.English ? "Meet the attribute requirement before equipping." : "Takmadan önce eksik niteliği tamamla.") : Odak.CleanReason(Odak.Summary(card, summary), slot, compact: !Expanded);
        bool stops = Odak.Guarded(card) || deficit || card.With != null;
        if (stops) Say(lead, Odak.Note, false, Soft, Odak.Guarded(card) ? null : names, true);
        var extras = review ? Odak.Extras(app.P, card, candidate, slot).ToArray() : [];
        foreach (var (more, ink) in extras.Where(x => x.Ink == Warn)) Say(more, Odak.Note, false, ink, null, true);
        if (review && card.Out is { } way) Say(way.Note, Odak.Body, true, White);
        Say(told, Odak.Body, false, Soft, names);
        if (told == "" && review && ReferenceEquals(app.ExplainFor, card) && app.ExplainNote != "") Say(app.ExplainNote, Odak.Note, false, Warn);
        foreach (var (more, ink) in extras.Where(x => x.Ink != Warn)) Say(more, Odak.Note, false, ink);
        if (!stops) Say(lead, Odak.Note, false, Soft, names);
        foreach (var line in Expanded ? says : says.Take(stop == "" && says.Count > 0 && says[0].Warns ? 2 : 1)) Block(line.Text, 0, line.Size, line.Bold, line.Ink, 8, line.Names);
        // Where the Resistances stand after the swap is written under the number it belongs to.
        var totals = review ? SwapTotal.For(app.P, candidate, slot, card.With) : [];
        SwapTotal? Total(Obsidian.DeltaRow row) => row.Label == Obsidian.AllElements ? totals.Where(t => t.Key != "Chaos res").MinBy(t => t.After) : totals.FirstOrDefault(t => row.Label.StartsWith(t.Name + " ", StringComparison.Ordinal) && row.Label.Contains("Resist", StringComparison.Ordinal));
        var defences = review ? Defence.For(app.P, candidate, slot, card.With) : [];
        Defence? Shield(Obsidian.DeltaRow row) => defences.FirstOrDefault(d => row.Label == d.Key);
        // One number for three elements stands for all of them only when they end at the same place.
        bool Alike(SwapTotal t) => totals.Count(o => o.Key != "Chaos res" && o.Before == t.Before && o.After == t.After) == 3;
        Under? Below(Obsidian.DeltaRow row) => Total(row) is { } t ? new((row.Label == Obsidian.AllElements && !Alike(t) ? t.Name + " " : "") + t.Text, t.Hurts ? Bad : t.Better ? Good : Obsidian.InkMuted) : Shield(row) is { } d ? new(d.Text, d.Better ? Good : Bad) : null;
        if (summary.Count > 0) { y += 4; y = Deltas(s, summary, y, [.. summary.Select(Below)]); }
        // The closed card only explains the numbers it shows.
        defences = Expanded ? [.. defences.Where(d => !summary.Any(row => Shield(row) == d))] : [];
        totals = [.. totals.Where(t => !summary.Any(row => Total(row) is { } told && (told == t || row.Label == Obsidian.AllElements && t.Key != "Chaos res" && Alike(told))))];
        // Only for an item that was just judged. An old record may belong to other gear.
        // One line at most on the closed card. The hit already contains the Resistances, so they wait in the details.
        var hits = review ? Endurance.For(app.P, candidate, slot, card.With) : [];
        bool one = !Expanded && Endurance.Weakest(hits) != null;
        // A loss that no number above shows is never kept back.
        if (!Expanded) totals = one ? [] : [.. totals.Where(t => t.Hurts)];
        if (totals.Length > 0) y = s.Outcome(totals, cx, y + 4, w - 6) + 6;
        if (one || Expanded && (hits.Length > 0 || defences.Length > 0)) y = s.Hits(hits, Expanded, cx, y, w - 6, 14, defences) + 6;
        if (guided && !Expanded) return y + 12;

        if (card.Doctor)
        {
            var report = BuildHealth.Analyze(app.P);
            foreach (var f in report.Findings.Take(Expanded ? 6 : 3))
            {
                s.Txt(f.Severity, 0, y - 2, 68, 12, f.Score >= 90 ? Bad : f.Score >= 65 ? Warn : Soft, true, 20, false, true);
                Block(f.Summary, 72, 13, false, White);
            }
            if (report.Estimated) Block(Words.CharacterTotalsAreEstimated, 0, 11, false, Warn);
            s.Rule(y + 2); s.Center(FocusArt.Caption(Words.NEXTTARGET), 0, y + 8, w, 18, 12, Gold, true);
            y += 28; Block(report.Target, 0, 14, true, White);
            if (Expanded) Block(Words.OpenBuildDoctorForThe, 0, 12, false, Muted);
        }
        else
        {
            var itemNames = ItemHighlight.CollectVerifiedNames(app.P, card, cards, candidate, result?.Current);
            if (card.Archive?.StartsWith(Words.OldBuild, StringComparison.Ordinal) == true)
                Block(Words.ThisReplyWasForA, 0, 12, true, Warn);
            if (!guided || Odak.Guarded(card))
            {
                if (Expanded && !card.Local && !card.Unreadable && !card.NeedsGear && card.LocalGuard==null) Block((card.Certainty is double sure ? Words.Certainty(sure) : Words.ModelReason) + (card.Evidence == Evidence.Missing ? "  ·  " + card.Confidence : ""), 0, Odak.Meta, true, Muted);
                if((card.LocalGuard??card.Reason)!="") Block(Odak.CleanReason(card.LocalGuard??card.Reason,slot,!Expanded), 0, Odak.Body, false, White, gap: 8, itemNames: itemNames);
            }
            else if (Expanded && card.Certainty != null && Odak.Judged(card)) { }
            else if (Expanded && card.Evidence == Evidence.Missing) Block(card.Confidence, 0, Odak.Meta, true, Muted);

            if ((card.Local || card.Archive != null) && !string.IsNullOrWhiteSpace(card.Conditions) && !DecisionHeadline.CoversCondition(card) && !card.Reason.Contains(card.Conditions, StringComparison.Ordinal))
                Block(card.Conditions, 0, 13, false, Warn, itemNames: itemNames);
            if (card.HasChanges && !Expanded && summary.Count == 0)
            {
                var rows = Obsidian.FromReply(card, 3, balanceSides: true);
                if (rows.Count != 0)
                {
                    y = Deltas(s, rows, y + 4);
                }
            }
            else if (card.HasChanges && Expanded)
            {
                // Structured Obsidian Stat Delta Table on F8 expand (zero nested rounded card)
                var rows = Obsidian.FromReply(card, 8, balanceSides: true);
                foreach (var shown in summary) rows.Remove(shown);
                rows = Obsidian.Paired(rows, summary);
                if (rows.Count > 0)
                {
                    y = s.DeltaTable(rows, 0, y + 6, w, withBaseline: false) + 10;
                }
                else if (summary.Count == 0)
                {
                    s.Rule(y);
                    y += 8;
                    foreach (var (label, value, color) in new[] { (Words.Gains, card.GainText, Good), (Words.Losses, card.LossText, Bad) })
                    {
                        s.Txt(label, 0, y, 86, 12, color, true, 18, false, true);
                        Block(value, 92, 13, false, Soft);
                    }
                    y += 4;
                }
            }

            if (Expanded)
            {
                if (candidate != null && ModTiers.Of(candidate) is { Length: > 0 } tiers) y = s.Tiers(tiers, cx, y + 4, w - 6);
                if (result is { Current: Item kept } comparison) Block(comparison.Slot + "  ·  " + kept.Name, 0, 13, false, Soft, itemNames: itemNames);
                else if (result != null) Block(Words.NoAnswer, 0, 12, false, Soft);
                var info = card.Archive ?? card.Source;
                if (card.Archive == null && card.Certainty is double known && Odak.Judged(card) && guided && !Odak.Guarded(card)) info = Words.Certainty(known) + (info == "" ? "" : "  ·  " + info);
                if (!card.Vendor && card.Timing != "") info += "  ·  " + card.Timing;
                s.Center(info, 0, y, w, 18, 12, Muted);
                y += 22;
            }
        }
        return y + 12;
    }
}
