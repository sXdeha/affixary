using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using static Lens.Theme;

namespace Lens;

internal static class Theme
{
    public static Color Hex(int c) => Obsidian.Hex(c);
    public static Color Mint => Obsidian.Equip;
    public static Color Canvas => Obsidian.Recessed;
    public static Color Hairline => Obsidian.Hairline;
    public static Color Sheen => Obsidian.Sheen;
    public static Color Black => Obsidian.Void;
    public static Color Surface => Obsidian.Surface;
    public static Color Raised => Obsidian.Elevated;
    public static Color Line => Obsidian.Line;
    public static Color White => Obsidian.Ink;
    public static Color Muted => Obsidian.InkMuted;
    public static Color Soft => Obsidian.InkSoft;
    public static Color Dim => Obsidian.InkGhost;
    public static Color Good => Obsidian.Equip;
    public static Color Bad => Obsidian.Sell;
    public static Color Warn => Obsidian.Brass;
    public static Color Gold => Obsidian.ItemGold;
    public static string[] Pages => Words.Nav;
    public static readonly string[] Glyph = ["\uE80F", "\uE8F1", "\uE721", "\uE77B", "\uE713", "\uE9D2", "\uE7B8", "\uE9F9", "\uE81C", "\uE823", "\uE9D9"];
    public static readonly string[] Positions = ["Near pointer", "Top right", "Top left", "Bottom right", "Bottom left"];
    public static string F(double? v) => v?.ToString("#,0.#", Words.Culture) ?? "—";
    public static string Caption(Item i) => i.Rarity + "   ·   " + i.Kind + (i.Level > 0 ? "   ·   " + Words.NeedsLevel(i.Level) : "");
    public static Color LootInk(Advice a) => a.Action switch { "EQUIP" => Good, "STASH" or "REVIEW" or "IDENTIFY" => Warn, _ => White };
    public static Color Status(Result r) => r.Verdict == "EQUIP" ? Good : r.Verdict is "KEEP" or "CHECK" ? Warn : White;
    public static Color FitInk(Assessment a) => Unclear(a) ? Warn : a.Grade switch { "Strong" or "Good" => Good, "Weak" or "Off build" => Bad, _ => Warn };
    // A low number says nothing about an item whose effects were not all counted.
    static bool Unclear(Assessment a) => a.Partial && a.Grade is "Weak" or "Limited";
    public static string FitGrade(Assessment a) => Unclear(a) ? Words.Unclear : a.Grade switch
    {
        "Good" => Words.Good, "Weak" => Words.Weak, "Limited" => Words.Limited, "Strong" => Words.Strong,
        "Off build" => Words.OffBuild, "Unidentified" => Words.Unknown, _ => a.Grade
    };
    public static string FitConfidence(Result r) => r.Confidence == "Low" ? Words.MissingData : r.Conditional ? Words.Conditional : Words.EstimatedFit;
    public static string FitSummary(Result r) => r.Gap is double gap ?
        (gap >= 2 ? Words.Better : gap <= -2 ? Words.Worse : Words.Similar) + (gap == 0 ? "" : "  " + gap.ToString("+0.#;-0.#;0") + Words.Points) :
        Words.NotRecorded;
    public static string FitText(Assessment a) => a.Grade is "Off build" or "Unidentified" ? FitGrade(a) :
        FitGrade(a) + "   ·   " + Words.RankOf(a.Rank, a.Uncounted, a.Special) + (Words.RankNote(a.Uncounted, a.Special) is { Length: > 0 } note ? "   ·   " + note : "");
    public static string RankWhy(Assessment a, Item item) => a.Grade is "Off build" or "Unidentified" ? a.Target :
        Words.RankHelp(a.Basis, item.Weapon && a.Model is not ("Spells" or "Minions")) +
        (a.Factors.Count == 0 ? "" : Words.RankFrom(a.Factors.Select(f => ChatDraft.StatName(f.Label).TrimEnd('%', ' ')).Distinct().Take(3).ToArray()));
    public static string Level(Profile p) => p.EffectiveLevel == 0 ? Words.LevelUnknown : "Level " + p.EffectiveLevel + (p.Progress != null ? " (log)" : p.LastLogLevel > p.Level ? Words.Saved : "");
    public static string Short(string s, int n) => s.Length > n ? s[..(n - 1)] + "…" : s;
    // Windows 11 cuts the corners of a frameless window. Older versions ignore the request.
    internal static void RoundCorners(Control form)
    {
        int round = 1; int rim = ColorTranslator.ToWin32(Orb.Dye(Color.FromArgb(90, 72, 46))); _ = DwmSetWindowAttribute(form.Handle, 33, ref round, 4);
        _ = DwmSetWindowAttribute(form.Handle, 34, ref rim, 4);
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string name, string? id);
    public static void DarkScroll(Control c)
    {
        GlassBar.Follow(c);
        c.HandleCreated += (_, _) => Bars(c);
        if (c.IsHandleCreated) Bars(c);
    }
    // The bars of Windows itself: dark ones.
    internal static void Bars(Control c)
    {
        SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        GlassBar.Sync(c);
    }
    public static void Dark(Form f)
    {
        // The title bar continues the upper edge of the page.
        int yes = 1, edge = 0;
        DwmSetWindowAttribute(f.Handle, 20, ref yes, 4); DwmSetWindowAttribute(f.Handle, 35, ref edge, 4);
        // A thin line of the metal around the whole window.
        int rim = ColorTranslator.ToWin32(Orb.Dye(Color.FromArgb(74, 58, 36)));
        DwmSetWindowAttribute(f.Handle, 34, ref rim, 4);
    }
    internal static Font Face(int size, bool strong = false, string? family = null) =>
        family != null ? Obsidian.Exact(family, size) : Obsidian.CreateFont(size, strong);
    internal static void Draw(Graphics g, string text, Font font, Rectangle rect, Color color, bool right = false, bool center = false)
    {
        if (text.Length == 1 && text[0] >= '\uE700' && Orb.Sign(g, text, rect, color)) return;
        // The book face is taller than the line made for it. Its tails may reach a little out of the line, they are never cut.
        if (Obsidian.Booked && font.Height > rect.Height && rect.Height > 0) { int more = (font.Height - rect.Height + 1) / 2; rect = new(rect.X, rect.Y - more, rect.Width, rect.Height + 2 * more); }
        #if VERIFY_UI
        Cut(text, font, rect, false);
        if (Stood != null)
        {
            int wide = Math.Min(rect.Width, TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width);
            Log(g, text, font, right ? rect.Right - wide : center ? rect.X + (rect.Width - wide) / 2 : rect.X, wide, rect.Y + (rect.Height - Stand(font).High) / 2);
        }
        #endif
        TextRenderer.DrawText(g, text, font, rect, color, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
            TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsTranslateTransform | (right ? TextFormatFlags.Right : center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
    }
    // How high a line of this font is and how far below its upper end the letters stand.
    static readonly Dictionary<(string, float, FontStyle), (int High, int Foot)> feet = [];
    internal static (int High, int Foot) Stand(Font font)
    {
        var key = (font.Name, font.Size, font.Style);
        lock (feet)
        {
            if (feet.TryGetValue(key, out var known)) return known;
            const TextFormatFlags plain = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            var size = TextRenderer.MeasureText("H", font, Size.Empty, plain);
            using var shot = new Bitmap(size.Width + 8, size.Height + 8, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var on = Graphics.FromImage(shot)) { on.Clear(Color.Black); TextRenderer.DrawText(on, "H", font, new Point(4, 4), Color.White, plain); }
            int foot = 0;
            for (int y = 0; y < shot.Height; y++) for (int x = 0; x < shot.Width; x++) if (shot.GetPixel(x, y).G > 90) foot = y + 1 - 4;
            return feet[key] = (size.Height, foot);
        }
    }
    // How far below the top of its box a text stands. Without a height it starts at the top, as a paragraph does.
    internal static int Foot(Font font, int height = 0)
    {
        var (high, foot) = Stand(font);
        if (height <= 0) return foot;
        int more = Obsidian.Booked && font.Height > height ? (font.Height - height + 1) / 2 : 0;
        return (height + 2 * more - high) / 2 - more + foot;
    }
    // A short sign made of letters, such as the name of a key. A font leaves more room above its letters than below them,
    // here the letters themselves stand in the middle.
    static readonly Dictionary<(string, string, float, bool), Point> leans = [];
    internal static void DrawMiddle(Graphics g, string text, Font font, Rectangle rect, Color color)
    {
        const TextFormatFlags plain = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform;
        var size = TextRenderer.MeasureText(text, font, Size.Empty, plain);
        var key = (text, font.Name, font.Size, font.Bold);
        if (!leans.TryGetValue(key, out var ink))
        {
            // Twice the middle of what is seen, counted from the corner of the text.
            using var shot = new Bitmap(size.Width + 8, size.Height + 8, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var on = Graphics.FromImage(shot)) { on.Clear(Color.Black); TextRenderer.DrawText(on, text, font, new Point(4, 4), Color.White, plain); }
            int left = shot.Width, top = shot.Height, right = -1, bottom = -1;
            for (int y = 0; y < shot.Height; y++) for (int x = 0; x < shot.Width; x++) if (shot.GetPixel(x, y).G > 90) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
            ink = right < 0 ? new(size.Width, size.Height) : new(left + right + 1 - 8, top + bottom + 1 - 8);
            if (leans.Count > 200) leans.Clear();
            leans[key] = ink;
        }
        int Half(int twice) => (int)Math.Floor(twice / 2d);
        TextRenderer.DrawText(g, text, font, new Point(Half(rect.X * 2 + rect.Width - ink.X), Half(rect.Y * 2 + rect.Height - ink.Y)), color, plain);
    }
    #if VERIFY_UI
    // Every text with its ends and the height its letters stand on. Texts of one line stand on the same height.
    internal sealed record Placed(Graphics On, string Text, int Left, int Right, int Foot, int High);
    internal static List<Placed>? Stood;
    internal static void Log(Graphics g, string text, Font font, int x, int wide, int top)
    {
        if (Stood == null || string.IsNullOrWhiteSpace(text)) return;
        using var place = g.Transform; int left = x + (int)place.OffsetX, foot = top + Stand(font).Foot + (int)place.OffsetY;
        lock (Stood) Stood.Add(new(g, text, left, left + wide, foot, Stand(font).High));
    }
    // Every text that did not fit where it was drawn. Names of items may be long, a sentence of the application may not be cut.
    internal static HashSet<string>? Cuts;
    internal static void Cut(string text, Font font, Rectangle rect, bool wraps)
    {
        if (Cuts == null || text.Length < 3) return;
        const TextFormatFlags plain = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var need = wraps ? TextRenderer.MeasureText(text, font, new Size(rect.Width, 9999), plain | TextFormatFlags.WordBreak) : TextRenderer.MeasureText(text, font, Size.Empty, plain | TextFormatFlags.SingleLine);
        if (wraps ? need.Height > rect.Height + 1 : need.Width > rect.Width + 1) lock (Cuts) Cuts.Add(text);
    }
    internal static void CutLabels(Control on)
    {
        foreach (Control c in on.Controls)
        {
            if (c is Label { AutoSize: false, Visible: true } l) Cut(l.Text, l.Font, new(0, 0, l.Width - 6, l.Height), true);
            CutLabels(c);
        }
    }
    #endif
    internal static GraphicsPath Round(RectangleF r, float radius)
    {
        if (Orb.Shape(r, radius) is { } cut) return cut;
        GraphicsPath path = new();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { path.AddRectangle(r); return path; }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    // The mark of the keyboard. It is only drawn while the player moves with the keys.
    #if VERIFY_UI
    internal static Control? Ringed;
    internal static bool Ring(Control c, bool cues) => c.Focused && cues || c == Ringed;
    #else
    internal static bool Ring(Control c, bool cues) => c.Focused && cues;
    #endif
    // One switch for the whole application: a round white knob that slides, and stretches while it is held.
    internal static void PaintSwitch(Graphics g, RectangleF r, float on, float held, float hover, bool enabled, bool focus)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        Orb.Switch(g, r, on, held, hover, enabled, focus);
        g.Restore(saved);
    }
    internal static GraphicsPath Box(Rectangle rect, int radius)
    {
        if (Orb.Shape(rect, radius) is { } cut) return cut;
        GraphicsPath path = new();
        if (radius <= 0) { path.AddRectangle(rect); return path; }
        int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (d <= 1) { path.AddRectangle(rect); return path; }
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

// Native labels add a few pixels of padding. This one starts exactly on the page edge.
internal sealed class EdgeLabel : Label
{
    protected override void OnPaintBackground(PaintEventArgs e) { MotionClock.Mark("under button"); Backdrop.Under(e.Graphics, this, Parent?.BackColor ?? BackColor, straight: true); MotionClock.Mark("under button end"); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Draw(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextAlign == ContentAlignment.MiddleRight, TextAlign == ContentAlignment.MiddleCenter);
        PageEdge.Soften(e.Graphics, this);
    }
}

internal class ActionButton : Button
{
    internal string Kind = "", Symbol = "", IndexTag = "";
    // Borderless buttons on a page edge align their text with that edge. -1 left, 1 right, 0 centered.
    internal int Flush;
    internal Color OfferColor = Soft, NameInk = Gold;
    // Level and weapon set under the name of the character. Empty while only a note stands there.
    internal (int Level, string Set) Rank = (0, "");
    internal const int RankChip = 14;
    internal Color? TextInk;
    // The marked choice of a bar is painted by the page, under its button.
    internal bool Bare;
    // How much of that mark lies under this button at this moment, and the letters without and with it.
    internal Func<float>? Cover;
    // A line of the history: the item, its verdict and the time. The whole line can be pressed.
    internal (string Name, string Verdict, string When, LensCue Cue) Entry;
    internal List<Obsidian.DeltaRow> Deltas = [];
    internal (Font Plain, Font Marked)? Faces;
    #if VERIFY_UI
    internal static List<(double At, float Knob)>? KnobLog;
    internal static bool? MotionOverride;
    internal void Exercise()
    {
        if (!Enabled) throw new Exception("Disabled button " + Text);
        OnClick(EventArgs.Empty);
    }
    #endif
    #if VERIFY_UI
    // The same order as a real press: down, a short hold, then up with the click inside it.
    internal void TestPress()
    {
        OnMouseEnter(EventArgs.Empty);
        OnMouseDown(new(MouseButtons.Left, 1, Width - 20, Height / 2, 0));
        for (double until = MotionClock.NowMs + 60; MotionClock.NowMs < until;) { Application.DoEvents(); Thread.Sleep(1); }
        pressed = false; Animate(); OnClick(EventArgs.Empty);
    }
    #endif
    float light, from, target, knob, pressAmt, pressFrom, pressTarget;
    FrameTime lightTime;
    bool hover, pressed, animating;
    readonly Action<double> tickHandler;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out bool pvParam, uint fWinIni);
    static bool ClientAreaAnimation => !SystemParametersInfo(0x1042, 0, out bool enabled, 0) || enabled;
    // Honors Windows "Animation effects" (SPI_GETCLIENTAREAANIMATION) + menu animation + high contrast + RDP
    internal static bool Motion
    {
        get
        {
            #if VERIFY_UI
            if (MotionOverride is bool forced) return forced;
            #endif
            return ClientAreaAnimation && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast && !SystemInformation.TerminalServerSession;
        }
    }
    // The knob has its own time, so hover, press and a busy page never restart or shorten its way.
    FrameTime slideTime;
    bool sliding;
    float KnobGoal => Kind == "toggleOn" ? 1 : 0;
    internal bool Sliding => sliding;
    internal Action? Settled;
    internal void Slide(bool previous)
    {
        if (!Enabled || !Motion || !Visible || IsDisposed || !IsHandleCreated) { Land(); Invalidate(); return; }
        if (!sliding) knob = previous ? 1 : 0;
        thumb.Aim(knob, KnobGoal, Obsidian.DurSwitchMs, sliding);
        slideTime.Reset();
        sliding = true;
        if (!animating) { lightTime.Reset(); from = light; pressFrom = pressAmt; animating = true; MotionClock.Subscribe(tickHandler); }
    }
    void Land()
    {
        knob = KnobGoal;
        if (!sliding) return;
        sliding = false;
        Settled?.Invoke();
    }
    public ActionButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
        tickHandler = OnMotionFrame;
    }
    internal static Color Mix(Color a, Color b, float t) => Obsidian.Mix(a, b, t);
    void Animate()
    {
        from = light; target = pressed ? 1f : hover ? 0.78f : 0f;
        pressFrom = pressAmt; pressTarget = pressed ? 1f : 0f;
        if (Math.Abs(from - target) < 0.005f && Math.Abs(pressFrom - pressTarget) < 0.005f && !animating) return;
        if (!Enabled || !Motion || !Visible || IsDisposed || !IsHandleCreated)
        {
            StopMotion(); light = target; pressAmt = pressTarget; Invalidate(); return;
        }
        lightTime.Reset();
        if (!animating) { animating = true; MotionClock.Subscribe(tickHandler); }
    }
    // The light of the open page passes from one name to the next. Both take the same time, so it never gets darker in between.
    FluidSpring pass;
    FrameTime passTime;
    float passed;
    bool passing;
    float Open => passing ? passed : Kind is "navOn" or "toolOn" ? 1 : 0;
    internal const float PassMs = 420;
    internal void Pass(bool open)
    {
        string next = (Kind.StartsWith("tool") ? "tool" : "nav") + (open ? "On" : "");
        if (Kind == next) return;
        float was = Open;
        Kind = next;
        if (!Motion || !Visible || IsDisposed || !IsHandleCreated) { passing = false; Invalidate(); return; }
        pass.Aim(was, open ? 1 : 0, PassMs, passing);
        passed = was; passTime.Reset(); passing = true;
        if (!animating) { lightTime.Reset(); from = light; target = light; pressFrom = pressTarget = pressAmt; animating = true; MotionClock.Subscribe(tickHandler); }
        Invalidate();
    }
    // Where the middle of what is written on it stands. Letters and pictures seldom fill their room evenly, the stone below them follows what is seen.
    internal float InkMiddle
    {
        get
        {
            if (inkOf == (Text, Symbol, Width, Font)) return ink;
            using var shot = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(shot))
            {
                g.Clear(Color.Black);
                if (Symbol != "") { int dpi = Parent is Sheet s ? s.ScaleDpi : DeviceDpi, w = (int)Math.Round(16 * dpi / 96d); using var face = Face((int)Math.Round(15 * dpi / 96d), false, Obsidian.IconFamily); Draw(g, Symbol, face, new Rectangle((Width - w) / 2, 0, w, Height), White, false, true); }
                else Orb.Tab(g, Text, Font, new(Point.Empty, shot.Size), White, true);
            }
            int first = -1, last = -1;
            for (int x = 0; x < shot.Width; x++) for (int y = 0; y < shot.Height; y++) if (shot.GetPixel(x, y).G > 110) { if (first < 0) first = x; last = x; break; }
            inkOf = (Text, Symbol, Width, Font);
            return ink = first < 0 ? Width / 2f : (first + last + 1) / 2f;
        }
    }
    (string, string, int, Font?) inkOf; float ink;
    #if VERIFY_UI
    internal float TestOpen => Open;
    #endif
    FluidSpring thumb;
    void OnMotionFrame(double nowMs)
    {
        if (IsDisposed || !Visible) { StopMotion(); return; }
        float elapsed = (float)lightTime.Step(nowMs);
        float durLight = target > from ? Obsidian.DurHoverMs : Obsidian.DurExitMs;
        float durPress = pressTarget > pressFrom ? Obsidian.DurPressMs : Obsidian.DurReleaseMs;
        float tLight = Math.Min(1f, elapsed / durLight);
        float tPress = Math.Min(1f, elapsed / durPress);
        light = from + (target - from) * Obsidian.Ease(tLight);
        pressAmt = pressFrom + (pressTarget - pressFrom) * Obsidian.EaseOutStrong(tPress);
        if (sliding)
        {
            double ms = slideTime.Step(nowMs);
            knob = Math.Clamp((float)thumb.At(ms, ms >= Obsidian.DurSwitchMs), 0, 1);
            if (ms >= Obsidian.DurSwitchMs) Land();
        }
        if (passing)
        {
            double ms = passTime.Step(nowMs);
            passed = Math.Clamp((float)pass.At(ms, ms >= PassMs), 0, 1);
            if (ms >= PassMs) passing = false;
        }
        if (tLight >= 1f && tPress >= 1f && !sliding && !passing) StopMotion();
        Invalidate();
    }
    void StopMotion() { Land(); passing = false; if (!animating) return; animating = false; MotionClock.Unsubscribe(tickHandler); }
    protected override void Dispose(bool disposing) { if (disposing) StopMotion(); base.Dispose(disposing); }
    #if VERIFY_UI
    internal float TestKnob => sliding ? knob : KnobGoal;
    internal void TestFrame(double now) => OnMotionFrame(now);
    #endif
    void Rest() { StopMotion(); hover = pressed = false; light = target = pressAmt = pressFrom = pressTarget = 0; }
    protected override void OnVisibleChanged(EventArgs e) { if (!Visible) Rest(); base.OnVisibleChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) Rest(); base.OnEnabledChanged(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyData == Keys.Space && !pressed) { pressed = true; Animate(); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space && pressed) { pressed = false; Animate(); } base.OnKeyUp(e); }
    protected override void OnLostFocus(EventArgs e) { if (pressed) { pressed = false; Animate(); } base.OnLostFocus(e); }
    Point mousePos;
    protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (hover && Motion && (Math.Abs(e.X - mousePos.X) >= 3 || Math.Abs(e.Y - mousePos.Y) >= 3))
        {
            mousePos = e.Location;
            if (Kind is "" or "on" or "primary" or "offer" or "offerOn" or "seg" or "segOn") Invalidate();
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Animate(); base.OnMouseLeave(e); }

    // React Bits SpotlightCard-inspired subtle cursor-following radial glow (zero idle CPU, reduced-motion safe)
    void PaintSpotlight(Graphics g, GraphicsPath clip, Color tint, int maxAlpha)
    {
        if (!Motion || light < 0.04f || Width <= 0 || Height <= 0) return;
        int alpha = Math.Clamp((int)Math.Round(maxAlpha * light), 0, 255);
        if (alpha <= 1) return;
        int rad = Math.Max(Width, Height);
        var state = g.Save();
        g.SetClip(clip, CombineMode.Intersect);
        using var glow = new GraphicsPath();
        glow.AddEllipse(mousePos.X - rad, mousePos.Y - rad, rad * 2, rad * 2);
        using var brush = new PathGradientBrush(glow)
        {
            CenterPoint = new PointF(mousePos.X, mousePos.Y),
            CenterColor = Color.FromArgb(alpha, tint),
            SurroundColors = [Color.FromArgb(0, tint)]
        };
        g.FillPath(brush, glow);
        g.Restore(state);
    }

    // React Bits ShinyText-inspired subtle single-pass specular sheen on primary CTA hover
    void PaintSheen(Graphics g, GraphicsPath clip)
    {
        if (!Motion || light <= 0.02f || light >= 0.99f || Width <= 0 || Height <= 0) return;
        float cx = -Width * 0.35f + Width * 1.7f * light;
        float band = Math.Max(28f, Width * 0.36f);
        var state = g.Save();
        g.SetClip(clip, CombineMode.Intersect);
        using var sheen = new LinearGradientBrush(new PointF(cx - band, 0), new PointF(cx + band, Height),
            Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
        sheen.InterpolationColors = new ColorBlend
        {
            Colors = [Color.FromArgb(0, 255, 255, 255), Color.FromArgb(44, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)],
            Positions = [0f, 0.5f, 1f]
        };
        g.FillRectangle(sheen, ClientRectangle);
        g.Restore(state);
    }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; if (pressed) Chime.Touch(Kind == "toggle" ? Forge.On : Kind == "toggleOn" ? Forge.Off : Kind.StartsWith("nav") || Kind.StartsWith("seg") || Kind.StartsWith("cat") ? Forge.Page : Forge.Slot); Animate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Animate(); base.OnMouseUp(e); }

    void PaintEntry(Graphics g, float u, bool focus)
    {
        int D(int n) => (int)Math.Round(n * u);
        float near = Math.Max(light, pressAmt);
        if (near > .01f || focus) Orb.Plate(g, new(0, 0, Width - 1, Height - 1), D(14), u, light * .6f, pressAmt, focus ? 1 : near);
        if (focus) Orb.Ring(g, new(0, 0, Width - 1, Height - 1), D(14), u);
        int x = D(10), art = D(36), text = x + (Symbol == "" && Entry.Cue.Id == 0 ? 0 : D(52)), end = Width - D(30);
        if (Symbol != "") FocusArt.Slot(g, new Rectangle(x, (Height - art) / 2, art, art), Symbol);
        else Entry.Cue.Draw(g, x + art / 2f, Height / 2f, u, 1);
        using var item = Obsidian.ItemFace(D(17)); using var strong = Obsidian.CreateFont(D(16), true);
        using var plain = Obsidian.CreateFont(D(14)); using var small = Obsidian.CreateFont(D(13));
        int Wide(string t, Font f) => TextRenderer.MeasureText(t, f, Size.Empty, TextFormatFlags.NoPadding).Width + D(4);
        int side = Math.Min(Width / 2, Math.Max(Wide(Entry.Verdict, strong), Wide(Entry.When, small))), top = D(6), low = D(31), line = D(24);
        Draw(g, Entry.Name, item, new(text, top, end - side - text - D(16), line), Mix(Obsidian.ItemInk(null), White, near * .5f));
        int room = end - side - text - D(16);
        if (Deltas.Count == 0) Draw(g, IndexTag, plain, new(text, low, room, D(20)), Mix(Obsidian.InkSoft, Obsidian.Ink, near));
        // Without a sentence the line says what the item gives and takes. Only what fits as a whole is written.
        for (int i = 0, from = text; i < Deltas.Count; i++)
        {
            string change = Deltas[i].Delta + " " + Obsidian.Neat(Deltas[i].Label); int wide = Wide(change, plain);
            if (from + wide > text + room) { if (i > 0) continue; wide = room; }
            Draw(g, change, plain, new(from, low, wide, D(20)), Mix(Deltas[i].Positive == false ? Theme.Bad : Deltas[i].Positive == true ? Theme.Good : Obsidian.InkSoft, White, near * .3f));
            from += wide + D(14);
        }
        Draw(g, Entry.Verdict, strong, new(end - side, top, side, line), OfferColor, true);
        Draw(g, Entry.When, small, new(end - side, low + Foot(plain, D(20)) - Foot(small, D(20)), side, D(20)), Obsidian.InkMuted, true);
        // The way in stands at the end of the line and leans forward under the pointer.
        Way(g, end + D(14) + 2.5f * u * near, Height / 2f, u, Mix(Obsidian.InkGhost, Gold, near), 1);
    }
    // A small open arrow, to the right or to the left.
    static void Way(Graphics g, float cx, float cy, float u, Color ink, int side)
    {
        float r = 4.5f * u;
        using var pen = new Pen(ink, 1.6f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(cx - side * r / 2, cy - r), new PointF(cx + side * r / 2, cy), new PointF(cx - side * r / 2, cy + r)]);
    }
    protected override void OnPaint(PaintEventArgs e) { MotionClock.Mark("button"); var plain = e.Graphics.Save(); PaintFace(e); e.Graphics.Restore(plain); PageEdge.Soften(e.Graphics, this); MotionClock.Mark("button end"); }
    void PaintFace(PaintEventArgs e)
    {
        var g = e.Graphics;
        Color ground = Parent!.BackColor;
        Backdrop.Under(g, this, ground, straight: true);
        int dpi = Parent is Sheet s ? s.ScaleDpi : DeviceDpi;
        int D(int n) => (int)Math.Round(n * dpi / 96d);
        bool nav = Kind.StartsWith("nav"), primary = Kind == "primary", on = Kind == "on";
        bool selected = Kind is "navOn" or "on";
        bool toggle = Kind.StartsWith("toggle"), quiet = Kind == "quiet";
        bool focus = Ring(this, ShowFocusCues);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (Kind == "entry") { PaintEntry(g, dpi / 96f, focus); return; }
        if (nav || Kind is "brand" or "who" || Kind == "offer" || Kind == "offerOn" || Kind == "cat" || Kind == "catOn")
        {
            var ink = Kind is "brand" or "catOn" ? White : Mix(Mix(Obsidian.InkGhost, Obsidian.InkSoft, light), White, Open);
            if (Kind.StartsWith("cat"))
            {
                bool activeCat = Kind == "catOn";
                Orb.Plate(g, new(0, 0, Width - 1, Height - 1), D(Obsidian.RadiusSharp), dpi / 96f, light, 0, activeCat ? 1 : light, activeCat ? Gold : null);
                Color fgCat = !Enabled ? Obsidian.InkGhost : activeCat ? Gold : Mix(Obsidian.InkMuted, White, light);
                int tx = D(12);
                if (Symbol != "")
                {
                    using var sym = Face(D(14), false, Obsidian.IconFamily);
                    Draw(g, Symbol, sym, new Rectangle(D(10), 0, D(18), Height), activeCat ? White : Mix(Obsidian.InkMuted, Obsidian.InkSoft, light), false, true);
                    tx = D(34);
                }
                Draw(g, Text, Font, new Rectangle(tx, 0, Width - tx - D(8), Height), fgCat);
            }
            else if (Kind.StartsWith("offer"))
            {
                bool activeOffer = Kind == "offerOn";
                Orb.Plate(g, new(0, 0, Width - 1, Height - 1), D(14), dpi / 96f, light, pressAmt, activeOffer ? 1 : light, activeOffer ? OfferColor : null);
                FocusArt.Slot(g, new Rectangle(D(10), D(13), D(28), D(28)), Symbol);
                Draw(g, Text, Font, new Rectangle(D(48), D(5), Width - D(56), D(23)), NameInk);
                using var small = Face(D(12), true);
                Draw(g, IndexTag, small, new Rectangle(D(48), D(27), Width - D(56), D(20)), OfferColor);
            }
            else if (Kind == "brand")
            {
                int sz = string.IsNullOrEmpty(Text) ? D(24) : D(26);
                int my = (Height - sz) / 2;
                int mx = string.IsNullOrEmpty(Text) ? (Width - sz) / 2 : D(4);
                // The same forged mark as in the glass of the orb. Under the pointer it gets hot.
                int px = Math.Min(Height, D(38)); float left = mx + sz / 2f - px / 2f, top = (Height - px) / 2f;
                var gold = Orb.Crest(px); float scale = 1 - .05f * pressAmt;
                Orb.Lay(g, gold, MathF.Round(left), MathF.Round(top), 1, scale);
                if (light > .01f) Orb.Lay(g, Orb.Glowing(gold), MathF.Round(left), MathF.Round(top), .45f * light, scale);
                if (!string.IsNullOrEmpty(Text))
                    Draw(g, Text, Font, new Rectangle(mx + sz + D(10), 0, Width - (mx + sz + D(10)), Height), White);
            }
            else if (Kind == "who")
            {
                // Name above, level and weapon set below, in one quiet block beside the logo.
                using var small = Obsidian.CreateFont(D(12));
                int half = Height / 2;
                if (light > .02f)
                {
                    using var wash = new SolidBrush(Color.FromArgb((int)(20 * light), 255, 255, 255));
                    using var shape = Box(new Rectangle(0, 0, Width - 1, Height - 1), D(12));
                    g.FillPath(wash, shape);
                }
                Draw(g, Text, Font, new Rectangle(D(8), D(3), Width - D(12), half), White);
                if (Rank.Set == "") Draw(g, IndexTag, small, new Rectangle(D(8), half - D(1), Width - D(12), half), OfferColor);
                else
                {
                    // The number carries the line. Its name stays quiet and the weapon set stands in its own outline.
                    using var strong = Obsidian.CreateFont(D(13), true);
                    int x = D(8), y = half - D(1);
                    int Run(string text, Font font, Color color)
                    {
                        int wide = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width;
                        Draw(g, text, font, new Rectangle(x, y + Foot(strong, half) - Foot(font, half), wide + D(2), half), color);
                        return wide;
                    }
                    if (Rank.Level > 0)
                    {
                        x += Run("Level", small, Mix(Obsidian.InkMuted, Obsidian.InkSoft, light)) + D(4);
                        x += Run(Rank.Level.ToString(Words.Culture), strong, White) + D(8);
                    }
                    int text = TextRenderer.MeasureText(Rank.Set, small, Size.Empty, TextFormatFlags.NoPadding).Width, high = D(16);
                    var chip = new Rectangle(x, y + (half - high) / 2, text + D(RankChip), high);
                    // A stone parts the two, as on a clasp.
                    if (Rank.Level > 0) Orb.Lozenge(g, x + D(1), y + half / 2f + (dpi / 96f), 3.2f * (dpi / 96f), 3.2f * (dpi / 96f), Obsidian.Brass);
                    x += Rank.Level > 0 ? D(10) : 0; Run(Rank.Set, small, Mix(Obsidian.InkMuted, Obsidian.InkSoft, light));
                }
            }
            else Orb.Tab(g, Text, Font, ClientRectangle, Mix(Mix(Obsidian.InkMuted, Obsidian.Ink, light), Obsidian.AccentLight, Open), true);
            if (focus)
            {
                using var outline = new Pen(Gold);
                using var shape = Box(new Rectangle(1, 1, Width - 3, Height - 3), D(10));
                g.DrawPath(outline, shape);
            }
            return;
        }

        // One line of a list: what it is on the left, its state on the right. The whole line is the target.
        if (Kind == "row")
        {
            if (light > 0.02f || focus)
            {
                using var wash = new SolidBrush(Color.FromArgb((int)(18 * (focus ? 1 : light)), 255, 255, 255));
                using var shape = Box(new Rectangle(0, D(2), Width - 1, Height - D(5)), D(10));
                g.FillPath(wash, shape);
            }
            g.SmoothingMode = SmoothingMode.None;
            using (var line = new SolidBrush(focus ? Gold : Hairline)) g.FillRectangle(line, 0, Height - 1, Width, 1);
            int edge0 = D(10), arrow = D(22);
            using var mark = Face(D(12), false, Obsidian.IconFamily);
            Draw(g, Symbol == "" ? "\uE76C" : Symbol, mark, new Rectangle(Width - arrow - D(4), 0, arrow, Height), Mix(Obsidian.InkMuted, White, light), false, true);
            int split = Math.Min(Width / 2, TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + edge0 + D(16));
            Draw(g, Text, Font, new Rectangle(edge0, 0, split - edge0, Height), Mix(Obsidian.Ink, White, light));
            using var value = Obsidian.CreateFont(D(13));
            Draw(g, IndexTag, value, new Rectangle(split, 0, Math.Max(1, Width - split - arrow - D(10)), Height), OfferColor, true);
            return;
        }

        // 3. Switch with its name on the left
        if (toggle)
        {
            Color ink = !Enabled ? Obsidian.InkGhost : Kind == "toggleOn" ? Obsidian.Ink : Mix(Obsidian.InkSoft, Obsidian.Ink, light);
            float scale = dpi / 96f;
            float k = sliding ? knob : KnobGoal;
            #if VERIFY_UI
            KnobLog?.Add((MotionClock.NowMs, k));
            #endif
            PaintSwitch(g, new RectangleF(Width - 46 * scale - 1, (Height - 26 * scale) / 2f, 46 * scale, 26 * scale), k, pressAmt, light, Enabled, focus);
            Draw(g, Text, Font, new Rectangle(0, 0, Width - D(58), Height), ink, right: true);
            return;
        }

        // 3b. Compact Segmented Control Item
        if (Kind is "seg" or "segOn")
        {
            bool activeSeg = Kind == "segOn";
            float under = Cover?.Invoke() ?? (activeSeg ? 1 : 0);
            Color fgSeg = !Enabled ? Obsidian.Off : Mix(Mix(Obsidian.InkMuted, White, light), Obsidian.AccentLight, under);
            var segRect = new Rectangle(D(1), D(1), Width - D(2) - 1, Height - D(2) - 1);
            using var path = Box(segRect, segRect.Height / 2);
            if (Enabled) Orb.Plate(g, segRect, segRect.Height / 2f, dpi / 96f, light, pressAmt, activeSeg ? Bare ? 0 : 1 : light * .8f, activeSeg ? Gold : null);
            if (focus)
            {
                using var pen = new Pen(Gold, Math.Max(1f, 1.5f * dpi / 96f));
                g.DrawPath(pen, path);
            }
            #if VERIFY_UI
            if (Text.Length > 2) Theme.Cut(Text, Font, new Rectangle(0, 0, Width - D(14), Height), false);
            #endif
            Draw(g, Text, Faces is { } faces ? under > .5f ? faces.Marked : faces.Plain : Font, ClientRectangle, fgSeg, false, true);
            return;
        }

        // 3c. A tool of the menu. Where the menu has a stone the open one is lit like a name, elsewhere its pill fades in.
        if (Kind.StartsWith("tool"))
        {
            float open = Open, near = Math.Max(light, pressAmt), u = dpi / 96f, give = pressAmt * u * 1.4f;
            var plate = new RectangleF(give, give, Math.Max(2, Width - 1 - give * 2), Math.Max(2, Height - 1 - give * 2));
            Color rest = Mix(Obsidian.InkSoft, White, near), lit = Mix(Obsidian.AccentLight, White, .35f * near);
            Orb.Plate(g, plate, plate.Height / 2, u, light, pressAmt, near);
            if (focus) Orb.Ring(g, plate, plate.Height / 2, u);
            var sign = Mix(rest, lit, open);
            if (Orb.Sign(g, Symbol, ClientRectangle, sign, D(16))) return;
            using var cog = Face(D(15), false, Obsidian.IconFamily);
            Draw(g, Symbol, cog, ClientRectangle, sign, false, true);
            return;
        }

        // 4. Pills. One filled with the accent, the others quiet. A press sinks the whole shape a little.
        Color face = primary ? Gold : on ? Mix(Obsidian.Pill, Gold, .18f) : quiet ? ground : Obsidian.Pill;
        Color fg = primary ? Obsidian.AccentLight : on ? Gold : TextInk ?? (quiet ? Obsidian.InkSoft : Obsidian.Ink);
        if (!Enabled)
        {
            face = quiet ? ground : primary ? Mix(Obsidian.Void, Gold, 0.16f) : Obsidian.Surface;
            fg = primary ? Mix(Obsidian.Void, Gold, 0.52f) : Obsidian.Off;
        }
        else if (pressAmt > 0.01f)
        {
            Color hoverFace = primary ? Mix(Gold, Obsidian.AccentLight, light * 0.65f)
                : on ? Mix(face, Obsidian.PillHover, light * .5f)
                : quiet ? Obsidian.Pill
                : Mix(face, Obsidian.PillHover, light);
            Color pressFace = primary ? Obsidian.AccentDark : on ? Mix(Obsidian.Pill, Gold, .10f) : Obsidian.Surface;
            face = Mix(hoverFace, pressFace, pressAmt);
            if (!primary) fg = Mix(fg, White, Math.Max(light, pressAmt));
        }
        else if (light > 0.01f)
        {
            face = primary ? Mix(Gold, Obsidian.AccentLight, light * 0.65f)
                : on ? Mix(face, Obsidian.PillHover, light * .5f)
                : quiet ? Obsidian.Pill
                : Mix(face, Obsidian.PillHover, light);
            if (!primary) fg = Mix(fg, White, light);
        }

        if (quiet && Flush != 0)
        {
            int textW = Math.Min(Width, TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width);
            int full = Math.Min(Width, textW + (Symbol == "" ? 0 : D(20))), at = Flush < 0 ? 0 : Width - full;
            var ink = Enabled ? Mix(fg, Obsidian.Ink, light) : fg;
            var line = new Rectangle(at, pressAmt > 0.35f ? D(1) : 0, full, Height);
            if (Symbol != "")
            {
                using var mark = Face(D(15), false, Obsidian.IconFamily);
                Draw(g, Symbol, mark, new Rectangle(at, line.Y, D(16), Height), ink);
                line.X += D(20); line.Width -= D(20);
            }
            Draw(g, Text, Font, line, ink, Flush > 0);
            if (focus || light > 0.05f)
            {
                using var under = new SolidBrush(focus ? Gold : Mix(ground, Obsidian.LineBright, light));
                g.FillRectangle(under, at, Math.Min(Height - D(2), (Height + Font.Height) / 2 + D(1)), full, Math.Max(1, D(focus ? 2 : 1)));
            }
            return;
        }
        float sink = pressAmt * dpi / 96f * 1.4f;
        var bounds = new RectangleF(sink, sink, Math.Max(2, Width - 1 - sink * 2), Math.Max(2, Height - 1 - sink * 2));
        float rad = bounds.Height / 2;
        using (var path = Round(bounds, rad))
        using (var bg = new SolidBrush(quiet ? Color.FromArgb((int)(230 * Math.Max(light, pressAmt)), face) : face))
        {
            float u = dpi / 96f;
            if (primary) Orb.Seal(g, bounds, u, Gold, light, pressAmt, Enabled ? 1 : .5f, focus && Enabled);
            else Orb.Plate(g, bounds, rad, u, light, pressAmt, quiet ? Math.Max(light, pressAmt) : Enabled ? 1 : .5f, on ? Gold : null);
            if (Enabled && primary) PaintSheen(g, path);
            if (focus && !primary)
            {
                using var pen = new Pen(Gold, Math.Max(1f, 1.5f * dpi / 96f));
                g.DrawPath(pen, path);
            }
        }

        var rect = ClientRectangle;
        if (Text is "‹" or "›") { Way(g, Width / 2f, Height / 2f, dpi / 96f, fg, Text == "›" ? 1 : -1); return; }
        if (Symbol != "")
        {
            if (Text.Length == 0 && Orb.Sign(g, Symbol, ClientRectangle, fg, D(16))) return;
            int left = Text.Length == 0 ? (Width - D(16)) / 2 : Math.Max(D(6), (Width - D(20) - TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width) / 2);
            using var sym = Face(D(15), false, Obsidian.IconFamily);
            Draw(g, Symbol, sym, new Rectangle(left, rect.Y, D(16), Height), fg, false, true);
            rect.X = left + D(20); rect.Width = Width - rect.X - D(4);
        }
        #if VERIFY_UI
        // A text that touches the ends of its button counts as cut. The stones of the main button need more room.
        int free = D(primary ? 10 : 6);
        if (Text.Length > 2 && Symbol == "") Theme.Cut(Text, Font, new Rectangle(0, 0, Width - 2 * free, Height), false);
        #endif
        Draw(g, Text, Font, rect, fg, false, Symbol == "");
    }
}

// Only UI-thread callers. Pooled fonts live until their session closes. Uncommon sizes
// beyond the cap stay local to the sheet, so monitor changes cannot grow the pool forever.
internal sealed class UiFonts : IDisposable
{
    readonly Dictionary<(int, bool, bool, int), Font> pool = new();
    internal Font? Get(int px, bool bold, bool display, bool item = false)
    {
        var key = (item ? -px : px, bold, display, Obsidian.Booked ? 2 : 0);
        if (pool.TryGetValue(key, out var face)) return face;
        if (pool.Count >= 72) return null;
        return pool[key] = item ? Obsidian.ItemFace(px) : Obsidian.CreateFont(px, bold, false, display);
    }
    public void Dispose()
    {
        foreach (var font in pool.Values) font.Dispose();
        pool.Clear();
    }
}

internal sealed partial class Sheet : Panel
{
    // The menu of the window: where it is empty, the window itself is under the pointer.
    internal bool Bar;
    // What a turn of the wheel means here, where it is not the page itself.
    internal Action<Message>? Turn;
    protected override void WndProc(ref Message m)
    {
        if (Bar && m.Msg == 0x0084) { m.Result = (IntPtr)(-1); return; }
        if (m.Msg == 0x020A && Turn is { } turn) { turn(m); m.Result = 0; return; }
        base.WndProc(ref m);
    }
    public readonly int ScaleDpi;
    public int Px(int x) => (int)Math.Round(x * ScaleDpi / 96d);
    public int W = 0;
    internal int Pad;
    readonly List<Action<Graphics>> drawings = [];
    // Everything is painted with the edge it was laid out with, also inside a card.
    void Later(Action<Graphics> draw)
    {
        int pad = Pad;
        drawings.Add(g => { int now = Pad; Pad = pad; draw(g); Pad = now; });
    }
    readonly UiFonts? shared;
    readonly Dictionary<(int, bool, bool), Font> fonts = new();
    internal Font ItemFont(int size)
    {
        int px = Px(size);
        if (shared?.Get(px, true, false, true) is Font cached) return cached;
        var key = (-size, true, false);
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = Obsidian.ItemFace(px);
        return f;
    }
    internal void ItemTitle(string name, int x, int y, int w, int size, int h = 24, Item? item = null)
    {
        Sum = HashCode.Combine(Sum, name, x, y);
        var face = ItemFont(size);
        var ink = Obsidian.ItemInk(item);
        var box = new Rectangle(Pad + Px(x), Px(y), Px(w), Px(h));
        Later(g => Draw(g, name, face, box, ink));
    }
    internal Font FontAt(int s, bool bold = false, bool mono = false, bool display = false)
    {
        s = Math.Max(12, s);
        display = !mono && (display || bold && s >= Odak.Compact);
        if (shared?.Get(Px(s), bold, display) is Font cached) return cached;
        var key = (s, bold, display);
        if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = Obsidian.CreateFont(Px(s), bold, mono, display);
        return f;
    }
    public Sheet(int dpi, Color color, UiFonts? shared = null)
    {
        this.shared = shared;
        ScaleDpi = dpi; DoubleBuffered = true; BackColor = color; ForeColor = White;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }
    // The height a text of this kind stands on, for another one beside it.
    internal int Foot(int size, int h = 0, bool bold = false, bool mono = false) => Theme.Foot(FontAt(size, bold, mono), h > 0 ? Px(h) : 0);
    // A field of text shows whole lines. What is left over is shared between its upper and its lower edge.
    internal static T Whole<T>(T box) where T : TextBoxBase
    {
        int spare = box.Height % Math.Max(1, Theme.Stand(box.Font).High);
        box.SetBounds(box.Left, box.Top + spare / 2, box.Width, box.Height - spare);
        return box;
    }
    public void Txt(string text, int x, int y, int w, int s = 13, Color? color = null, bool bold = false, int h = 24, bool right = false, bool mono = false, bool display = false, int? foot = null)
    {
        Sum = HashCode.Combine(Sum, text, x, y, color);
        if (bold && !mono) text = Language.Text(text);
        #if VERIFY_UI
        Every.Add(text);
        #endif
        var f = FontAt(s, bold, mono, display); var r = new Rectangle(Pad + Px(x), Px(y), Px(w), Px(h));
        if (foot is int line) r.Y += line - Theme.Foot(f, r.Height);
        Later(g => Draw(g, text, f, r, color ?? White, right));
    }
    internal void Wrapped(string value, Font font, Rectangle box, Color color)
    {
        box.Offset(Pad, 0);
        #if VERIFY_UI
        Theme.Cut(value, font, box, true);
        #endif
        Later(g =>
        {
            #if VERIFY_UI
            Theme.Log(g, value, font, box.X, Math.Min(box.Width, TextRenderer.MeasureText(value, font, Size.Empty, TextFormatFlags.NoPadding).Width), box.Y);
            #endif
            TextRenderer.DrawText(g, value, font, box, color, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsTranslateTransform);
        });
    }

    readonly record struct SemanticRun(string Text, int X, int Y, int W, int H, bool Highlight);

    // Pre-computes wrapped inline runs (regular + bold serif item spans) once at layout time
    // so OnPaint performs zero string splitting, zero measurement, and zero allocations.
    (List<SemanticRun> Runs, int Height) LayoutSemantic(string value, int size, int maxWidthPx, int maxHeightPx, IReadOnlyList<string> itemNames, bool singleLine)
    {
        var normalFont = FontAt(size, false);
        var boldFont = ItemFont(size);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int lineH = Math.Max(normalFont.Height, boldFont.Height) + Math.Max(1, Px(2));
        int spaceW = TextRenderer.MeasureText(" ", normalFont, Size.Empty, flags).Width;
        var spans = ItemHighlight.Split(value, itemNames);

        // Tokenize spans into words, spaces, and explicit line breaks while preserving highlight flag.
        var tokens = new List<(string Text, bool Highlight, bool Space, bool NewLine)>();
        foreach (var span in spans)
        {
            string seg = value.Substring(span.Start, span.Length);
            int pos = 0;
            while (pos < seg.Length)
            {
                char c = seg[pos];
                if (c is '\r' or '\n')
                {
                    if (c == '\r' && pos + 1 < seg.Length && seg[pos + 1] == '\n') pos++;
                    tokens.Add(("", false, false, true));
                    pos++;
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    int sStart = pos;
                    while (pos < seg.Length && seg[pos] is not ('\r' or '\n') && char.IsWhiteSpace(seg[pos])) pos++;
                    tokens.Add((" ", span.Highlight, true, false));
                    continue;
                }
                int wStart = pos;
                // "90% → 73%" is one word, a line never ends inside it.
                while (pos < seg.Length && (!char.IsWhiteSpace(seg[pos]) || seg[pos] == ' ' && pos > wStart && (seg[pos - 1] == '→' || pos + 1 < seg.Length && seg[pos + 1] == '→'))) pos++;
                tokens.Add((seg[wStart..pos], span.Highlight, false, false));
            }
        }

        var runs = new List<SemanticRun>(tokens.Count);
        int cx = 0, cy = 0;
        int maxW = Math.Max(24, maxWidthPx);
        int ellW = TextRenderer.MeasureText("…", normalFont, Size.Empty, flags).Width;

        for (int i = 0; i < tokens.Count; i++)
        {
            var tok = tokens[i];
            if (tok.NewLine)
            {
                if (singleLine) break;
                cx = 0;
                cy += lineH;
                if (maxHeightPx > 0 && cy + lineH > maxHeightPx) break;
                continue;
            }
            if (tok.Space)
            {
                if (cx == 0) continue; // never start a wrapped line with a leading space
                cx += spaceW;
                continue;
            }

            var f = tok.Highlight ? boldFont : normalFont;
            int w = TextRenderer.MeasureText(tok.Text, f, Size.Empty, flags).Width;

            if (cx > 0 && cx + w > maxW)
            {
                if (singleLine || (maxHeightPx > 0 && cy + lineH * 2 > maxHeightPx))
                {
                    // Truncate cleanly with ellipsis on the last permitted line.
                    int avail = Math.Max(0, maxW - cx - ellW);
                    if (avail > 0)
                    {
                        string part = FitPrefix(tok.Text, f, avail, flags);
                        if (part.Length > 0)
                        {
                            int pw = TextRenderer.MeasureText(part, f, Size.Empty, flags).Width;
                            runs.Add(new(part, cx, cy, pw, lineH, tok.Highlight));
                            cx += pw;
                        }
                    }
                    runs.Add(new("…", Math.Min(cx, Math.Max(0, maxW - ellW)), cy, ellW, lineH, false));
                    return (runs, cy + lineH);
                }
                cx = 0;
                cy += lineH;
            }

            // Merge adjacent tokens on the same line with identical highlight style to minimize GDI DrawText calls.
            if (runs.Count > 0 && runs[^1].Y == cy && runs[^1].Highlight == tok.Highlight && runs[^1].X + runs[^1].W == cx - spaceW)
            {
                var prev = runs[^1];
                string merged = prev.Text + " " + tok.Text;
                int mw = TextRenderer.MeasureText(merged, f, Size.Empty, flags).Width;
                runs[^1] = prev with { Text = merged, W = mw };
                cx = prev.X + mw;
            }
            else if (runs.Count > 0 && runs[^1].Y == cy && runs[^1].Highlight == tok.Highlight && runs[^1].X + runs[^1].W == cx)
            {
                var prev = runs[^1];
                string merged = prev.Text + tok.Text;
                int mw = TextRenderer.MeasureText(merged, f, Size.Empty, flags).Width;
                runs[^1] = prev with { Text = merged, W = mw };
                cx = prev.X + mw;
            }
            else
            {
                runs.Add(new(tok.Text, cx, cy, Math.Min(w, maxW - cx), lineH, tok.Highlight));
                cx += w;
            }
        }

        int totalH = runs.Count == 0 ? 0 : cy + lineH;
        return (runs, totalH);
    }

    static string FitPrefix(string word, Font font, int maxWidth, TextFormatFlags flags)
    {
        int lo = 0, hi = word.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (TextRenderer.MeasureText(word[..mid], font, Size.Empty, flags).Width <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return word[..lo];
    }

    internal int MeasureSemanticHeight(string value, int size, int maxWidthPx, IReadOnlyList<string>? itemNames, int maxHeightPx = 0)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        if (itemNames == null || itemNames.Count == 0 || !ItemHighlight.Split(value, itemNames).Any(s => s.Highlight))
        {
            int h = TextRenderer.MeasureText(value, FontAt(size), new Size(Math.Max(24, maxWidthPx), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Px(4);
            return maxHeightPx > 0 ? Math.Min(h, maxHeightPx) : h;
        }
        return LayoutSemantic(value, size, maxWidthPx, maxHeightPx, itemNames, false).Height + Px(2);
    }

    internal void WrappedSemantic(string value, int size, Rectangle box, Color color, IReadOnlyList<string>? itemNames, bool singleLine = false)
    {
        Sum = HashCode.Combine(Sum, value, box);
        if (string.IsNullOrWhiteSpace(value)) return;
        if (itemNames == null || itemNames.Count == 0 || !ItemHighlight.Split(value, itemNames).Any(s => s.Highlight))
        {
            if (singleLine)
            {
                var f = FontAt(size);
                var r = new Rectangle(Pad + box.X, box.Y, box.Width, box.Height);
                Later(g => Draw(g, value, f, r, color));
            }
            else
            {
                Wrapped(value, FontAt(size), box, color);
            }
            return;
        }

        var (runs, _) = LayoutSemantic(value, size, box.Width, singleLine ? 0 : box.Height, itemNames, singleLine);
        var normalFont = FontAt(size, false);
        var boldFont = ItemFont(size);
        int ox = Pad + box.X;
        int oy = singleLine ? box.Y + Math.Max(0, (box.Height - Math.Max(normalFont.Height, boldFont.Height)) / 2) : box.Y;
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform;

        Later(g =>
        {
            foreach (var run in runs)
            {
                TextRenderer.DrawText(g, run.Text, run.Highlight ? boldFont : normalFont,
                    new Rectangle(ox + run.X, oy + run.Y, run.W + 2, run.H),
                    run.Highlight ? Obsidian.ItemGold : color, flags);
            }
        });
    }
    internal void Draws(Action<Graphics> draw) => Later(draw);
    internal void Render(Graphics graphics) { PaintUnder(graphics); foreach (var draw in drawings) draw(graphics); }
    public void Label(string text, int x, int y, int w) => Txt(FocusArt.Caption(text), x, y, w, 13, Soft, true, 18, false, true);
    public void Rect(int x, int y, int w, int h, Color c)
    {
        Later(g => { using var b = new SolidBrush(c); g.FillRectangle(b, Pad + Px(x), Px(y), Math.Max(1, Px(w)), Math.Max(1, Px(h))); });
    }
    // A short state in its own color
    public void Badge(string text, int right, int top, Color ink)
    {
        var font = FontAt(11, true, true);
        string upper = text;
        int textW = TextRenderer.MeasureText(upper, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        int width = textW + Px(18);
        var bounds = new Rectangle(Pad + Px(right) - width - 1, Px(top), width, Px(22));
        Later(g =>
        {
            var saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var tint = new SolidBrush(Color.FromArgb(34, ink));
            using var shape = Box(bounds, bounds.Height / 2);
            g.FillPath(tint, shape);
            Draw(g, upper, font, bounds, ink, false, true);
            g.Restore(saved);
        });
    }
    public void Rule(int y) { Mark(y); Rect(0, y, W, 1, Hairline); }
    public void IconAt(Icon icon, int x, int y, int s) => Later(g => g.DrawIcon(icon, new Rectangle(Px(x), Px(y), Px(s), Px(s))));
    public T Add<T>(T c, int x, int y, int w, int h) where T : Control
    {
        c.SetBounds(Pad + Px(x), Px(y), Px(w), Px(h)); Controls.Add(c);
        Sum = HashCode.Combine(Sum, c.Text, c.Left, c.Top, c.Width, c is ActionButton b ? b.Kind + b.IndexTag : ""); return c;
    }
    public ActionButton Button(string text, int x, int y, int w, Action click, string kind = "", int h = 30, string glyph = "", string indexTag = "")
    {
        bool isNav = kind.StartsWith("nav");
        bool isCat = kind.StartsWith("cat");
        bool isSeg = kind.StartsWith("seg");
        var b = new ActionButton
        {
            Text = Language.Text(text),
            Kind = kind,
            Symbol = glyph,
            IndexTag = indexTag,
            Font = kind.StartsWith("offer") ? ItemFont(14) : FontAt(kind == "brand" ? 16 : isNav || kind.StartsWith("offer") ? 14 : isSeg ? Odak.Meta : Odak.Note,
                isCat ? kind == "catOn" : isSeg ? kind == "segOn" : !isNav || kind == "navOn"),
            AccessibleName = Language.Text(text)
        };
        if (kind == "quiet" && text.Length > 1) b.Flush = x == 0 ? -1 : x + w == W ? 1 : 0;
        b.Click += (_, _) => click();
        return Add(b, x, y, w, h);
    }
    internal ActionButton NavRow(string title, string value, int y, Action open, Color? ink = null, string glyph = "")
    {
        var row = Button(title, 0, y, W, open, "row", 40, glyph, value);
        // Neighbours share one rounded edge, otherwise the next line hides the divider at some scales.
        row.Height = Px(y + 40) - Px(y);
        row.Font = FontAt(14, true);
        row.OfferColor = ink ?? Soft;
        row.AccessibleDescription = value;
        return row;
    }
    public ObsidianSwitch Switch(string accessibleName, bool value, int x, int y, Action<bool>? onChange = null)
    {
        var c = Add(new ObsidianSwitch { AccessibleName = accessibleName, Checked = value, BackColor = BackColor }, x, y, 44, 26);
        if (onChange != null) c.CheckedChanged += (_, _) => onChange(c.Checked);
        return c;
    }
    public void Dot(int x, int y, int size, Color color)
    {
        Later(g =>
        {
            var prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, Pad + Px(x), Px(y), Px(size), Px(size));
            g.SmoothingMode = prev;
        });
    }
    public void RoundedSurface(int x, int y, int w, int h, Color fill, Color border, int radius = Obsidian.RadiusSharp)
    {
        #if VERIFY_UI
        Frames.Add(new(Pad + Px(x), Px(y), Px(w), Px(h)));
        #endif
        Later(g =>
        {
            var prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(Pad + Px(x), Px(y), Px(w) - 1, Px(h) - 1);
            using var path = Box(rect, Px(radius));
            using var bg = new SolidBrush(fill);
            using var pen = new Pen(border);
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
            g.SmoothingMode = prev;
        });
    }
    internal void Fielded(Graphics g, Rectangle rect, bool focused) { rect.X += Pad; PaintField(g, rect, focused); }
    void PaintField(Graphics g, Rectangle rect, bool focused)
    {
        var prev = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Orb.Field(g, rect, ScaleDpi / 96f, focused);
        g.SmoothingMode = prev;
    }
    public TextBox InlineField(string accessibleName, string value, int x, int y, int w, int length = 50, bool readOnly = false, bool mono = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        bool focused = false;
        Later(g =>
        {
            PaintField(g, new Rectangle(Pad + Px(x), Px(y), Px(w) - 1, Px(30) - 1), focused);
        });
        var input = Add(new TextBox
        {
            Text = value,
            Font = FontAt(13, false, mono),
            BorderStyle = BorderStyle.None,
            BackColor = Obsidian.Surface,
            ForeColor = White,
            AccessibleName = accessibleName,
            MaxLength = length,
            ReadOnly = readOnly,
            TextAlign = align
        }, x + 8, y + 6, w - 16, 18);
        input.Enter += (_, _) => { focused = true; if (!readOnly) input.SelectAll(); Invalidate(new Rectangle(Pad + Px(x) - 1, Px(y) - 1, Px(w) + 2, Px(32))); };
        input.Leave += (_, _) => { focused = false; Invalidate(new Rectangle(Pad + Px(x) - 1, Px(y) - 1, Px(w) + 2, Px(32))); };
        return input;
    }
    public ObsidianCheck Check(string label, bool value, int x, int y, int w, Action<bool>? onChange = null)
    {
        var c = Add(new ObsidianCheck { Text = label, Checked = value, Font = FontAt(13), ForeColor = White, BackColor = BackColor }, x, y, w, 26);
        if (onChange != null) c.CheckedChanged += (_, _) => onChange(c.Checked);
        return c;
    }
    // The name above a field, or above a button that stands among fields.
    public void FieldName(string title, int x, int y, int w) => Txt(FocusArt.Caption(title), x, y, w, 12, Muted, true, 18, false, true);
    public TextBox Field(string title, string value, int x, int y, int w, int length = 50, bool readOnly = false, bool mono = false, string? caption = null)
    {
        FieldName(caption ?? title, x, y, w);
        bool focused = false;
        Later(g =>
        {
            PaintField(g, new Rectangle(Pad + Px(x), Px(y + 22), Px(w) - 1, Px(30) - 1), focused);
        });
        var input = Add(new TextBox
        {
            Text = value,
            Font = FontAt(13, false, mono),
            BorderStyle = BorderStyle.None,
            BackColor = Obsidian.Surface,
            ForeColor = White,
            AccessibleName = title,
            MaxLength = length,
            ReadOnly = readOnly
        }, x + 8, y + 28, w - 16, 20);
        input.Enter += (_, _) => { focused = true; input.SelectAll(); Invalidate(new Rectangle(Pad + Px(x), Px(y + 21), Px(w) + 2, Px(33))); };
        input.Leave += (_, _) => { focused = false; Invalidate(new Rectangle(Pad + Px(x), Px(y + 21), Px(w) + 2, Px(33))); };
        return input;
    }
    public void CompareRow(Result r, int y)
    {
        int mid = W / 2;
        Label(Words.CURRENT + r.Slot, 0, y, mid - 12);
        Label(Words.CANDIDATE, mid + 16, y, mid - 18);
        if (r.Current is Item worn) ItemTitle(worn.Name, 0, y + 22, mid - 18, 16, 24, worn);
        else Txt(Words.NotRecorded, 0, y + 22, mid - 18, 16, Muted);
        ItemTitle(r.Next.Name, mid + 16, y + 22, mid - 18, 16, 24, r.Next);
        Txt(F(r.Previous) + " / 100", 0, y + 48, mid - 16, 14, Soft, true, 22, false, true);
        Txt(F(r.Fit) + " / 100", mid + 16, y + 48, mid - 16, 14, r.Verdict == "EQUIP" ? Good : Soft, true, 22, false, true);
        Rect(mid, y + 2, 1, 66, Hairline);
    }
    // The light of the window, for a page that is drawn without its window.
    internal Backdrop? Light;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Point Origin { get; set; }
    protected override void OnPaintBackground(PaintEventArgs e) { MotionClock.Mark("under sheet"); Backdrop.Under(e.Graphics, this, BackColor, straight: true); MotionClock.Mark("under sheet end"); }
    protected override void OnPaint(PaintEventArgs e) { MotionClock.Mark("sheet"); base.OnPaint(e); foreach (var draw in drawings) draw(e.Graphics); PageEdge.Soften(e.Graphics, this); MotionClock.Mark("sheet end"); }
    protected override void Dispose(bool disposing) { if (disposing) { StopSheetMotion(); StopMarkers(); } base.Dispose(disposing); if (disposing) { foreach (var f in fonts.Values) f.Dispose(); foreach (var f in own) f.Dispose(); } }
}

internal sealed class LensMenuRenderer : ToolStripProfessionalRenderer
{
    internal const int Inset = 14;
    internal LensMenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var rect = new Rectangle(Point.Empty, e.Item.Size);
        Orb.Line(e.Graphics, rect, e.Item.Owner!.DeviceDpi / 96f, e.Item.Selected && e.Item.Enabled);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? (e.Item.Selected ? Color.White : Obsidian.Ink) : Obsidian.InkGhost;
        if (e.Item.Owner is AnimatedMenu menu)
        {
            if (menu.Current == e.Item) e.TextColor = e.Item.Selected ? Obsidian.AccentLight : Gold;
            int inset = (int)Math.Round(Inset * menu.Dpi / 96d);
            Theme.Draw(e.Graphics, e.Item.Text ?? "", menu.Font, new Rectangle(inset, 0, e.Item.Width - inset, e.Item.Height), e.TextColor);
            return;
        }
        // Windows lays the letters at the top of their room. They stand in the middle of the line, and the keys of a command are quieter than its name.
        if (e.Item.Enabled && e.Text != e.Item.Text) e.TextColor = Obsidian.InkMuted;
        e.TextRectangle = new(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
        e.TextFormat = e.TextFormat & ~TextFormatFlags.Bottom | TextFormatFlags.VerticalCenter;
        base.OnRenderItemText(e);
    }
    // What is on carries the stone of a check box, and what opens further has the arrow of a line in a list.
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        float u = e.Item.Owner!.DeviceDpi / 96f, size = 9 * u; var at = e.ImageRectangle; var state = e.Graphics.Save();
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Orb.Stone(e.Graphics, new(at.X + (at.Width - size) / 2, at.Y + (at.Height - size) / 2, size, size), Gold, e.Item.Selected ? 1 : 0, e.Item.Enabled ? 1 : .45f);
        e.Graphics.Restore(state);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if (e.Item?.Owner is not { } owner || e.Direction != ArrowDirection.Right) { e.ArrowColor = Obsidian.InkSoft; base.OnRenderArrow(e); return; }
        float u = owner.DeviceDpi / 96f, r = 3.6f * u, x = e.ArrowRectangle.X + e.ArrowRectangle.Width / 2f, y = e.ArrowRectangle.Y + e.ArrowRectangle.Height / 2f; var state = e.Graphics.Save();
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(e.Item.Selected ? Gold : Obsidian.InkSoft, 1.5f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            e.Graphics.DrawLines(pen, [new PointF(x - r / 2, y - r), new PointF(x + r / 2, y), new PointF(x - r / 2, y + r)]);
        e.Graphics.Restore(state);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        e.Graphics.Clear(Obsidian.Surface); Orb.Rule(e.Graphics, 0, e.Item.Width, e.Item.Height / 2f, e.Item.Owner!.DeviceDpi / 96f, .5f);
    }
    // The menu beside the clock is made by Windows. It takes the letters and the room between the lines from here.
    internal static void Dress(ToolStripDropDown menu)
    {
        string look = $"{menu.DeviceDpi} {Obsidian.Booked}"; var old = menu.Tag is string ? menu.Font : null;
        // The lists that open from it follow once they are filled.
        if (menu.Tag == null) foreach (var line in menu.Items.OfType<ToolStripMenuItem>())
        {
            line.DropDownOpening += (_, _) => Space(line.DropDown); line.DropDownOpened += (_, _) => Theme.RoundCorners(line.DropDown);
        }
        if (!look.Equals(menu.Tag)) { menu.Font = Obsidian.CreateFont((int)Math.Round(14 * menu.DeviceDpi / 96d)); menu.Tag = look; old?.Dispose(); }
        Space(menu);
    }
    static void Space(ToolStripDropDown menu)
    {
        int room = (int)Math.Round(4 * menu.DeviceDpi / 96d);
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>()) item.Padding = new(0, room, 0, room);
    }
    sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Obsidian.Surface;
        public override Color ImageMarginGradientBegin => Obsidian.Surface;
        public override Color ImageMarginGradientMiddle => Obsidian.Surface;
        public override Color ImageMarginGradientEnd => Obsidian.Surface;
        public override Color MenuBorder => Obsidian.Line;
        public override Color MenuItemBorder => Obsidian.Elevated;
        public override Color MenuItemSelected => Obsidian.Elevated;
        public override Color SeparatorDark => Obsidian.Hairline;
        public override Color SeparatorLight => Obsidian.Surface;
        public override Color CheckBackground => Gold;
        public override Color CheckSelectedBackground => Gold;
    }
}

internal sealed class ChoiceList : ActionButton
{
    readonly string label;
    internal string[] Items { get; private set; } = [];
    public event EventHandler? SelectedIndexChanged;
    internal int SelectedIndex { get; private set; } = -1;
    internal string? SelectedItem => SelectedIndex < 0 ? null : Items[SelectedIndex];
    internal ChoiceList(string title)
    {
        label = title; AccessibleRole = AccessibleRole.ButtonDropDown;
        Click += (_, _) =>
        {
            var original = Items;
            Home.Choose(i => { if (!IsDisposed && Items == original) Pick(i); }, original, this, current: SelectedIndex);
        };
    }
    internal void Options(string[] values, int index = -1)
    {
        Items = values; Enabled = values.Length > 0; Pick(index);
    }
    internal void Pick(int index)
    {
        SelectedIndex = index >= 0 && index < Items.Length ? index : -1;
        Text = (SelectedItem ?? label) + "   ▾";
        AccessibleName = SelectedItem == null ? label : label + "   " + SelectedItem;
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }
}
