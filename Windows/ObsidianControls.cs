using System.Drawing.Drawing2D;
using static Lens.Theme;

namespace Lens;

/// <summary>
/// Owner-drawn pure OLED precision checkbox. Inherits CheckBox so accessibility,
/// keyboard navigation, and VerifyUI CheckBox queries remain 100% intact.
/// </summary>
internal sealed class ObsidianCheck : CheckBox
{
    readonly Eased light, mark;
    public ObsidianCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
        BackColor = Obsidian.Void;
        ForeColor = Obsidian.Ink;
        light = new(this); mark = new(this);
    }
    protected override void OnMouseEnter(EventArgs e) { light.Go(1, Obsidian.DurHoverMs); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { light.Go(0, Obsidian.DurExitMs); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { mark.Go(Checked ? 1 : 0, Obsidian.DurSwitchMs); base.OnCheckedChanged(e); }
    #if VERIFY_UI
    internal float TestMark => mark.Now;
    #endif
    protected override void OnPaint(PaintEventArgs e) { var plain = e.Graphics.Save(); PaintFace(e); e.Graphics.Restore(plain); PageEdge.Soften(e.Graphics, this); }
    void PaintFace(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? BackColor, straight: true);
        int dpi = Parent is Sheet s ? s.ScaleDpi : DeviceDpi;
        int D(int n) => (int)Math.Round(n * dpi / 96d);
        int box = D(17);
        int top = (Height - box) / 2;
        var rect = new Rectangle(0, top, box, box);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        float hover = light.Now, on = mark.Now;
        Orb.Tick(g, rect, dpi / 96f, on, hover, Enabled, Ring(this, ShowFocusCues));

        var textRect = new Rectangle(box + D(10), 0, Math.Max(1, Width - box - D(10)), Height);
        Color ink = !Enabled ? Obsidian.InkGhost : Obsidian.Mix(ForeColor, Obsidian.Ink, hover);
        Draw(g, Text, Font, textRect, ink, false, false);
    }
}

/// <summary>
/// Modern OLED toggle switch. Inherits CheckBox for native keyboard, Spacebar,
/// and accessibility support with zero idle timers.
/// </summary>
internal sealed class ObsidianSwitch : CheckBox
{
    bool hover, pressed, animating;
    float knob, from;
    float hoverLight, hoverFrom;
    float pressAmt, pressFrom;
    FrameTime lightTime;
    readonly Action<double> tickHandler;

    public ObsidianSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
        BackColor = Obsidian.Void;
        ForeColor = Obsidian.Ink;
        tickHandler = OnMotionFrame;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        StartTween();
        base.OnCheckedChanged(e);
    }

    void StartTween()
    {
        float goalKnob = Checked ? 1f : 0f;
        float goalHover = hover ? 1f : 0f;
        float goalPress = pressed ? 1f : 0f;
        if (!ActionButton.Motion || !Visible || IsDisposed || !IsHandleCreated)
        {
            StopMotion();
            knob = goalKnob; hoverLight = goalHover; pressAmt = goalPress;
            Invalidate();
            return;
        }
        from = knob; hoverFrom = hoverLight; pressFrom = pressAmt;
        if (!animating && Math.Abs(from - goalKnob) < 0.005f && Math.Abs(hoverFrom - goalHover) < 0.005f && Math.Abs(pressFrom - goalPress) < 0.005f)
        {
            knob = goalKnob; hoverLight = goalHover; pressAmt = goalPress;
            Invalidate();
            return;
        }
        // Hover and press never restart the way of the knob.
        if (goalKnob != aimed || !animating) { thumb.Aim(from, goalKnob, Obsidian.DurSwitchMs, animating); aimed = goalKnob; knobTime.Reset(); }
        lightTime.Reset();
        if (!animating) { animating = true; MotionClock.Subscribe(tickHandler); }
    }

    FluidSpring thumb;
    FrameTime knobTime;
    float aimed;
    void OnMotionFrame(double nowMs)
    {
        if (IsDisposed || !Visible) { StopMotion(); return; }
        float elapsed = (float)lightTime.Step(nowMs);
        float gKnob = Checked ? 1f : 0f;
        float gHover = hover ? 1f : 0f;
        float gPress = pressed ? 1f : 0f;
        double ms = knobTime.Step(nowMs);
        float tk = (float)Math.Min(1, ms / Obsidian.DurSwitchMs);
        float th = Math.Min(1f, elapsed / (gHover > hoverFrom ? Obsidian.DurHoverMs : Obsidian.DurExitMs));
        float tp = Math.Min(1f, elapsed / (gPress > pressFrom ? Obsidian.DurPressMs : Obsidian.DurReleaseMs));
        knob = Math.Clamp((float)thumb.At(ms, tk >= 1f), 0, 1);
        hoverLight = hoverFrom + (gHover - hoverFrom) * Obsidian.Ease(th);
        pressAmt = pressFrom + (gPress - pressFrom) * Obsidian.EaseOutStrong(tp);
        if (tk >= 1f && th >= 1f && tp >= 1f) { knob = gKnob; hoverLight = gHover; pressAmt = gPress; StopMotion(); }
        Invalidate();
    }

    void StopMotion() { if (!animating) return; animating = false; MotionClock.Unsubscribe(tickHandler); }
    protected override void Dispose(bool disposing) { if (disposing) StopMotion(); base.Dispose(disposing); }
    protected override void OnVisibleChanged(EventArgs e) { if (!Visible) { StopMotion(); hover = pressed = false; knob = Checked ? 1f : 0f; hoverLight = pressAmt = 0f; } base.OnVisibleChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; StartTween(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; StartTween(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; StartTween(); Chime.Touch(Checked ? Forge.Off : Forge.On); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { if (pressed) { pressed = false; StartTween(); } base.OnMouseUp(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyData == Keys.Space && !pressed) { pressed = true; StartTween(); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space && pressed) { pressed = false; StartTween(); } base.OnKeyUp(e); }
    protected override void OnLostFocus(EventArgs e) { if (pressed) { pressed = false; StartTween(); } base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e) { var plain = e.Graphics.Save(); PaintFace(e); e.Graphics.Restore(plain); PageEdge.Soften(e.Graphics, this); }
    void PaintFace(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? BackColor, straight: true);
        float u = (Parent is Sheet s ? s.ScaleDpi : DeviceDpi) / 96f;
        float k = animating ? Math.Clamp(knob, 0f, 1f) : Checked ? 1f : 0f;
        float hl = animating ? Math.Clamp(hoverLight, 0f, 1f) : hover ? 1f : 0f;
        float pr = animating ? Math.Clamp(pressAmt, 0f, 1f) : pressed ? 1f : 0f;
        float h = Math.Min(24 * u, Height - 2), w = h * 46 / 26;
        PaintSwitch(g, new RectangleF(Width - w - 1, (Height - h) / 2f, w, h), k, pr, hl, Enabled, Ring(this, ShowFocusCues));
    }
}

/// <summary>
/// Origin-aware layered ContextMenuStrip that fades + glides 6px down from its trigger anchor
/// at 60fps via MotionClock (opacity-only under Reduced Motion).
/// </summary>
internal sealed class AnimatedMenu : ContextMenuStrip
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte opacity, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr insert, int x, int y, int w, int h, uint flags);

    double startMs;
    int anchorX, anchorY, startY;
    bool animating, reduced;
    readonly Action<double> tickHandler;

    internal int Dpi { get; private set; } = 96;
    // The line that is chosen now. It keeps the colour of a chosen thing while the pointer is elsewhere.
    internal ToolStripItem? Current;
    public AnimatedMenu()
    {
        tickHandler = OnMotionFrame;
    }
    // The size of the text follows the page, so compact view gets a smaller menu.
    internal void Face(int dpi)
    {
        Dpi = dpi;
        face?.Dispose();
        Font = face = Obsidian.CreateFont((int)Math.Round(14 * dpi / 96d));
    }
    Font? face;
    // Windows keeps room for check marks and arrows on the right. A menu that fits on the screen is laid out here instead,
    // with the same room on all four sides. A longer one keeps the scrolling layout of Windows.
    int Edge => (int)Math.Round(6 * Dpi / 96d);
    Size Even()
    {
        if (Items.Count == 0 || Items.Cast<ToolStripItem>().Any(i => i.AutoSize)) return Size.Empty;
        var size = new Size(Items.Cast<ToolStripItem>().Max(i => i.Width) + 2 * Edge, Items.Cast<ToolStripItem>().Sum(i => i.Height) + 2 * Edge);
        return size.Height <= Screen.PrimaryScreen!.WorkingArea.Height * 2 / 3 ? size : Size.Empty;
    }
    public override Size GetPreferredSize(Size proposed) => Even() is { IsEmpty: false } even ? even : base.GetPreferredSize(proposed);
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Even().IsEmpty) return;
        int y = Edge;
        // A menu line moves itself to the left by the padding of its menu.
        foreach (ToolStripItem item in Items) { SetItemLocation(item, new Point(Edge + Padding.Left, y)); y += item.Height; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000; // WS_EX_LAYERED
            return cp;
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (IsDisposed || !IsHandleCreated) return;
        RoundCorners(this);
        #if VERIFY_UI
        TestUp.Add(this);
        #endif
        reduced = !ActionButton.Motion;
        anchorX = Left;
        anchorY = Top;
        int lift = reduced ? 0 : Math.Max(4, (int)Math.Round(6 * DeviceDpi / 96d));
        startY = anchorY - lift;
        SetLayeredWindowAttributes(Handle, 0, 1, 2);
        if (lift > 0) SetWindowPos(Handle, IntPtr.Zero, anchorX, startY, 0, 0, 0x0015);
        startMs = MotionClock.NowMs;
        if (!animating) { animating = true; MotionClock.Subscribe(tickHandler); }
    }

    void OnMotionFrame(double nowMs)
    {
        if (IsDisposed || !Visible || !IsHandleCreated) { StopMotion(); return; }
        double dur = reduced ? 115.0 : 165.0;
        float t = (float)Math.Clamp((nowMs - startMs) / dur, 0.0, 1.0);
        float eased = Obsidian.EaseOutStrong(t);
        SetLayeredWindowAttributes(Handle, 0, (byte)Math.Round(255f * eased), 2);
        if (startY != anchorY)
        {
            int ny = (int)Math.Round(startY + (anchorY - startY) * eased);
            SetWindowPos(Handle, IntPtr.Zero, anchorX, ny, 0, 0, 0x0015);
        }
        if (t >= 1f) StopMotion();
    }

    #if VERIFY_UI
    // Every menu that was opened, the newest last.
    internal static readonly List<AnimatedMenu> TestUp = [];
    #endif
    void StopMotion() { if (!animating) return; animating = false; MotionClock.Unsubscribe(tickHandler); }
    protected override void OnClosed(ToolStripDropDownClosedEventArgs e) { StopMotion(); base.OnClosed(e); }
    protected override void Dispose(bool disposing) { if (disposing) StopMotion(); base.Dispose(disposing); if (disposing) face?.Dispose(); }
}

/// <summary>The small text beside the pointer. Windows draws its own on white, this one stands on the dark plate of a menu.</summary>
internal sealed class Hint : ToolTip
{
    const TextFormatFlags Lines = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
    internal Hint()
    {
        InitialDelay = 320; ReshowDelay = 1; BackColor = Obsidian.Surface; ForeColor = Obsidian.Ink; OwnerDraw = true;
        Popup += (_, e) =>
        {
            if (e.AssociatedControl is not { } of) return;
            int dpi = Scale(of); int D(int n) => (int)Math.Round(n * dpi / 96d);
            using var font = Obsidian.CreateFont(D(13)); var (name, key) = Parts(GetToolTip(of));
            var text = TextRenderer.MeasureText(name, font, new(D(340), 0), Lines);
            int more = key == "" ? 0 : TextRenderer.MeasureText(key, font, Size.Empty, Lines).Width + D(14);
            e.ToolTipSize = new(text.Width + more + 2 * D(10) + 2, text.Height + 2 * D(6));
        };
        Draw += (_, e) =>
        {
            var g = e.Graphics; int dpi = e.AssociatedControl is { } of ? Scale(of) : 96; int D(int n) => (int)Math.Round(n * dpi / 96d);
            g.Clear(Obsidian.Surface);
            using (var rim = new Pen(Obsidian.LineBright)) g.DrawRectangle(rim, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            using var font = Obsidian.CreateFont(D(13)); var (name, key) = Parts(e.ToolTipText);
            var room = Rectangle.Inflate(e.Bounds, -D(10), -D(6));
            TextRenderer.DrawText(g, name, font, room, Obsidian.Ink, Lines);
            if (key != "") TextRenderer.DrawText(g, key, font, room, Obsidian.InkMuted, Lines | TextFormatFlags.Right);
        };
    }
    static int Scale(Control c) => c.Parent is Sheet page ? page.ScaleDpi : c.DeviceDpi;
    // The key of a command stands apart from its name and is quieter.
    static (string Name, string Key) Parts(string? text) => text?.Split("   ", 2) is [var name, var key] ? (name, key) : (text ?? "", "");
}

/// <summary>
/// The card in the settings. A press on another size lets it grow or shrink in its place. Both pictures are brought to their
/// size once, a frame only lays them, so the last frame is the picture that stays.
/// </summary>
internal sealed class CrossfadePreviewBox : Control
{
    const float Ms = 300;
    Bitmap? was, now;
    FrameTime time;
    float part = 1;
    bool moving;
    Canvas? ground, face;
    Func<(Bitmap Image, Size Fit)>? next;
    readonly Action<double> tick;

    public CrossfadePreviewBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        SetStyle(ControlStyles.Selectable, false);
        AccessibleRole = AccessibleRole.Graphic;
        BackColor = Obsidian.Recessed;
        TabStop = false;
        tick = OnFrame;
    }

    // The new picture is made in the first frame after the press, so the choice itself moves at once.
    internal void Turn(Func<(Bitmap Image, Size Fit)> make)
    {
        if (!ActionButton.Motion || now == null || !Visible || !IsHandleCreated) { Rest(); Put(make()); return; }
        next = make; Run();
    }
    internal void Put((Bitmap Image, Size Fit) picture) { now?.Dispose(); now = Fitted(picture); Invalidate(); }
    // Never larger than the box and never out of proportion.
    Bitmap Fitted((Bitmap Image, Size Fit) picture)
    {
        using var image = picture.Image;
        float scale = Math.Min((float)Math.Clamp(picture.Fit.Width, 1, Math.Max(1, Width)) / image.Width, (float)Math.Clamp(picture.Fit.Height, 1, Math.Max(1, Height)) / image.Height);
        var made = new Bitmap(Math.Max(1, (int)Math.Round(image.Width * scale)), Math.Max(1, (int)Math.Round(image.Height * scale)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(made); using var edge = new System.Drawing.Imaging.ImageAttributes();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; edge.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(image, new Rectangle(Point.Empty, made.Size), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, edge);
        return made;
    }

    void Run() { if (moving) return; moving = true; time.Reset(); MotionClock.Subscribe(tick); }
    void Rest()
    {
        next = null; part = 1; was?.Dispose(); was = null; ground?.Dispose(); face?.Dispose(); ground = face = null;
        if (moving) { moving = false; MotionClock.Unsubscribe(tick); }
    }
    void OnFrame(double at)
    {
        if (IsDisposed || !Visible) { if (next is { } late && !IsDisposed) Put(late()); Rest(); return; }
        float ms = (float)time.Step(at);
        if (next is { } make)
        {
            // It goes on from the size on screen, also in the middle of an earlier change.
            next = null; var old = now!; float seen = Grown;
            was?.Dispose(); was = old; now = Fitted(make()); from = old.Width * seen; part = 0; time.Restart(); ms = 0;
        }
        part = FluidSpring.Ease(ms / Ms);
        if (ms >= Ms) Rest();
        Invalidate();
    }
    // How wide the card stood when the change began, and how large the new picture is shown right now.
    float from;
    float Grown => now == null || part >= 1 ? 1 : (from + (now.Width - from) * part) / now.Width;
    #if VERIFY_UI
    internal bool TestMoving => moving;
    internal float TestWide => now == null ? 0 : now.Width * Grown;
    // Holds one moment of the movement. False once it has ended.
    internal bool TestAt(float at) { if (was == null) return false; part = at; return true; }
    #endif

    protected override void OnPaint(PaintEventArgs e) { var plain = e.Graphics.Save(); PaintFace(e.Graphics); e.Graphics.Restore(plain); PageEdge.Soften(e.Graphics, this); }
    void PaintFace(Graphics g)
    {
        if (now == null || was == null || part >= 1)
        {
            Backdrop.Under(g, this, BackColor);
            if (now != null) g.DrawImageUnscaled(now, (Width - now.Width) / 2, (Height - now.Height) / 2);
            return;
        }
        if (ground == null || ground.W != Width || ground.H != Height)
        {
            ground?.Dispose(); face?.Dispose(); ground = new(Width, Height); face = new(Width, Height, raw: true);
            using var under = Graphics.FromImage(ground.Image); Backdrop.Under(under, this, BackColor);
        }
        face!.CopyFrom(ground);
        float wide = now.Width * Grown;
        using (var on = Graphics.FromImage(face.Image))
        {
            Orb.Onto(face, on);
            // The old picture goes as soon as the new one covers it. Only at its soft edge something of it could still be seen.
            float covers = Math.Min(1, part * 1.6f), leaves = Math.Clamp((1 - part) / .375f, 0, 1);
            try { foreach (var (image, show) in new[] { (was, leaves), (now, covers) }) Orb.Lay(on, image, (Width - image.Width) / 2, (Height - image.Height) / 2, show, wide / image.Width); }
            finally { Orb.Onto(null, null); }
        }
        face.Show(g);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Rest(); now?.Dispose(); now = null; }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Minimalist Apple-style circular OLED accent swatch with selection ring & keyboard support.
/// </summary>
internal sealed class AccentSwatch : Control
{
    readonly Color swatchColor;
    readonly bool selected;
    readonly Action onPick;
    readonly Eased light;

    public AccentSwatch(Color color, bool isSelected, string label, Action pick)
    {
        swatchColor = color;
        selected = isSelected;
        onPick = pick;
        light = new(this);
        AccessibleName = label;
        AccessibleRole = AccessibleRole.RadioButton;
        Cursor = Cursors.Hand;
        BackColor = Color.Black;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true);
    }

    protected override void OnMouseEnter(EventArgs e) { light.Go(1, Obsidian.DurHoverMs); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { light.Go(0, Obsidian.DurExitMs); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); onPick(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) { e.SuppressKeyPress = true; onPick(); return; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e) { var plain = e.Graphics.Save(); PaintFace(e); e.Graphics.Restore(plain); PageEdge.Soften(e.Graphics, this); }
    void PaintFace(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? Obsidian.Void, straight: true);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        int s = Math.Min(Width, Height) - 2;
        int x = (Width - s) / 2, y = (Height - s) / 2;
        // The chosen colour has a round ring. The mark of the keyboard is the same as on every button, so the two are told apart.
        if (Ring(this, ShowFocusCues))
        {
            float u = (Parent is Sheet sheet ? sheet.ScaleDpi : DeviceDpi) / 96f; Orb.Ring(g, new(1, 1, Width - 2.5f, Height - 2.5f), Height / 2f, u);
            int room = (int)MathF.Round(4 * u); x += room; y += room; s -= room * 2;
        }
        if (selected)
        {
            using var ring = new Pen(Obsidian.Ink, Math.Max(1.5f, s * 0.08f));
            g.DrawEllipse(ring, x + 1, y + 1, s - 2, s - 2);
        }
        else if (light.Now > 0)
        {
            using var ring = new Pen(Color.FromArgb((int)(255 * light.Now), Obsidian.LineBright), 1f);
            g.DrawEllipse(ring, x + 1, y + 1, s - 2, s - 2);
        }
        int inset = selected ? Math.Max(4, s / 5) : Math.Max(3, s / 6);
        Orb.Stone(g, new RectangleF(x + inset, y + inset, s - inset * 2, s - inset * 2), swatchColor, light.Now);
    }
}

/// <summary>One value of a control that goes softly to its goal. It can be turned round at any moment and holds no clock at rest.</summary>
internal sealed class Eased
{
    readonly Control of;
    readonly Action<double> tick;
    float from, goal, over;
    bool running;
    FrameTime time;
    internal float Now { get; private set; }
    internal Eased(Control control)
    {
        of = control; tick = Frame;
        control.Disposed += (_, _) => Stop();
    }
    internal void Go(float to, float ms)
    {
        if (to == goal && (running || Now == to)) return;
        from = Now; goal = to; over = ms;
        if (!ActionButton.Motion || !of.IsHandleCreated || !of.Visible) { Stop(); Now = goal; of.Invalidate(); return; }
        time.Reset();
        if (!running) { running = true; MotionClock.Subscribe(tick); }
    }
    void Frame(double now)
    {
        float t = Math.Min(1, (float)time.Step(now) / over);
        Now = t >= 1 ? goal : from + (goal - from) * Obsidian.Ease(t);
        if (t >= 1 || of.IsDisposed || !of.Visible) { Now = goal; Stop(); }
        if (!of.IsDisposed) of.Invalidate();
    }
    void Stop() { if (running) MotionClock.Unsubscribe(tick); running = false; }
}

// A field that says what it is for until something stands in it. The words are also there in a picture of the page.
internal sealed class CueBox : TextBox
{
    internal string Cue = "";
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (IsHandleCreated && TextLength < 2) Invalidate(); }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is not (0x000F or 0x0318) || Cue == "" || TextLength > 0) return;
        // Painted by Windows, or printed into a picture.
        if (m.Msg == 0x000F) { using var g = Graphics.FromHwnd(Handle); Write(g); }
        else { using var g = Graphics.FromHdc(m.WParam); Write(g); }
    }
    void Write(Graphics g) => TextRenderer.DrawText(g, Cue, Font, ClientRectangle, Obsidian.InkMuted,
        TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform);
}
