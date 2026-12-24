using System.Drawing.Drawing2D;
using static Lens.Theme;

namespace Lens;

/// <summary>
/// Owner-drawn pure OLED precision checkbox. Inherits CheckBox so accessibility,
/// keyboard navigation, and VerifyUI CheckBox queries remain 100% intact.
/// </summary>
internal sealed class ObsidianCheck : CheckBox
{
    bool hover;
    public ObsidianCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
        BackColor = Obsidian.Void;
        ForeColor = Obsidian.Ink;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? BackColor);
        int dpi = Parent is Sheet s ? s.ScaleDpi : DeviceDpi;
        int D(int n) => (int)Math.Round(n * dpi / 96d);
        int box = D(17);
        int top = (Height - box) / 2;
        var rect = new Rectangle(0, top, box, box);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = !Enabled ? Obsidian.Recessed : Checked ? Obsidian.ItemGold : hover ? Obsidian.Elevated : Obsidian.Surface;
        Color border = !Enabled ? Obsidian.Hairline : Focused && ShowFocusCues ? Obsidian.Ink : Checked ? Obsidian.ItemGold : hover ? Obsidian.LineBright : Obsidian.Line;

        if (Aero.On)
        {
            float u = dpi / 96f;
            Aero.Groove(g, rect, D(5), u, Enabled ? 1 : .5f);
            if (Checked) Aero.Jelly(g, rect, D(5), u, Obsidian.ItemGold, hover ? 1 : 0, 0, Enabled ? 1 : .4f);
            else if (hover) Aero.Glass(g, rect, D(5), u, 1);
            if (Focused && ShowFocusCues) { using var ring = Box(rect, D(5)); using var pen = new Pen(Obsidian.Ink, u); g.DrawPath(pen, ring); }
        }
        else if (Orb.On) Orb.Tick(g, rect, dpi / 96f, Checked, hover, Enabled, Focused && ShowFocusCues);
        else
        using (var path = Box(rect, D(5)))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(border))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        if (Checked && !Orb.On)
        {
            using var mark = new Pen(Enabled ? Obsidian.Void : Obsidian.InkGhost, Math.Max(1.6f, D(2)))
            {
                StartCap = LineCap.Square,
                EndCap = LineCap.Square,
                LineJoin = LineJoin.Miter
            };
            g.DrawLines(mark, [
                new PointF(rect.X + box * 0.24f, rect.Y + box * 0.52f),
                new PointF(rect.X + box * 0.43f, rect.Y + box * 0.71f),
                new PointF(rect.X + box * 0.78f, rect.Y + box * 0.30f)
            ]);
        }

        var textRect = new Rectangle(box + D(10), 0, Math.Max(1, Width - box - D(10)), Height);
        Color ink = !Enabled ? Obsidian.InkGhost : hover ? Obsidian.Ink : ForeColor;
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? BackColor);
        float u = (Parent is Sheet s ? s.ScaleDpi : DeviceDpi) / 96f;
        float k = animating ? Math.Clamp(knob, 0f, 1f) : Checked ? 1f : 0f;
        float hl = animating ? Math.Clamp(hoverLight, 0f, 1f) : hover ? 1f : 0f;
        float pr = animating ? Math.Clamp(pressAmt, 0f, 1f) : pressed ? 1f : 0f;
        float h = Math.Min(24 * u, Height - 2), w = h * 46 / 26;
        PaintSwitch(g, new RectangleF(Width - w - 1, (Height - h) / 2f, w, h), k, pr, hl, Enabled, Focused && ShowFocusCues);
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

    void StopMotion() { if (!animating) return; animating = false; MotionClock.Unsubscribe(tickHandler); }
    protected override void OnClosed(ToolStripDropDownClosedEventArgs e) { StopMotion(); base.OnClosed(e); }
    protected override void Dispose(bool disposing) { if (disposing) StopMotion(); base.Dispose(disposing); if (disposing) face?.Dispose(); }
}

/// <summary>
/// Crossfading PictureBox replacement for the inline Settings -> Overlay preview so changing
/// %85/%100/%115/%130 scale smoothly crossfades the preview without rebuilding the Settings page.
/// </summary>
internal sealed class CrossfadePreviewBox : PictureBox
{
    Bitmap? prevImg, currImg;
    Size prevSize, currSize;
    double startMs;
    float progress = 1f;
    bool animating;
    readonly Action<double> tickHandler;

    public CrossfadePreviewBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
        BackColor = Obsidian.Recessed;
        TabStop = false;
        tickHandler = OnMotionFrame;
    }

    public void SetImage(Bitmap next, bool animate, Size? targetSize = null)
    {
        Size nextSz = targetSize ?? new Size(Width, Height);
        if (animate && currImg != null && Visible && IsHandleCreated)
        {
            prevImg?.Dispose();
            prevImg = currImg;
            prevSize = CurrentInterpolatedSize();
            currImg = next;
            currSize = nextSz;
            base.Image = next;
            progress = 0f;
            startMs = MotionClock.NowMs;
            if (!animating) { animating = true; MotionClock.Subscribe(tickHandler); }
            Invalidate();
            return;
        }
        StopMotion();
        prevImg?.Dispose(); prevImg = null;
        currImg?.Dispose(); currImg = next;
        prevSize = currSize = nextSz;
        base.Image = next;
        progress = 1f;
        Invalidate();
    }

    Size CurrentInterpolatedSize()
    {
        if (prevSize.Width <= 0 || prevSize.Height <= 0) return currSize;
        int w = Math.Max(1, (int)Math.Round(prevSize.Width + (currSize.Width - prevSize.Width) * progress));
        int h = Math.Max(1, (int)Math.Round(prevSize.Height + (currSize.Height - prevSize.Height) * progress));
        return new Size(w, h);
    }

    void OnMotionFrame(double nowMs)
    {
        if (IsDisposed || !Visible) { StopMotion(); return; }
        double dur = ActionButton.Motion ? 205.0 : 120.0;
        float t = (float)Math.Clamp((nowMs - startMs) / dur, 0.0, 1.0);
        progress = Obsidian.EaseOutStrong(t);
        if (t >= 1f) { prevImg?.Dispose(); prevImg = null; prevSize = currSize; progress = 1f; StopMotion(); }
        Invalidate();
    }

    void StopMotion() { if (!animating) return; animating = false; MotionClock.Unsubscribe(tickHandler); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, BackColor);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        Size box = CurrentInterpolatedSize();
        if (prevImg != null && progress < 0.995f)
            DrawInBox(g, prevImg, box, 1f - progress);
        if (currImg != null)
            DrawInBox(g, currImg, box, prevImg != null ? progress : 1f);
    }

    void DrawInBox(Graphics g, Bitmap img, Size box, float alpha)
    {
        if (alpha <= 0.01f) return;
        int bw = Math.Max(1, Math.Min(Width, box.Width));
        int bh = Math.Max(1, Math.Min(Height, box.Height));
        float scale = Math.Min((float)bw / img.Width, (float)bh / img.Height);
        int dw = Math.Max(1, (int)Math.Round(img.Width * scale));
        int dh = Math.Max(1, (int)Math.Round(img.Height * scale));
        int dx = (Width - dw) / 2, dy = (Height - dh) / 2;
        if (alpha >= 0.995f)
        {
            g.DrawImage(img, new Rectangle(dx, dy, dw, dh));
            return;
        }
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha },
            System.Drawing.Imaging.ColorMatrixFlag.Default, System.Drawing.Imaging.ColorAdjustType.Bitmap);
        g.DrawImage(img, new Rectangle(dx, dy, dw, dh), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attrs);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopMotion();
            prevImg?.Dispose(); prevImg = null;
            currImg?.Dispose(); currImg = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Bencho / UI Library inspired keyboard Command Palette (Ctrl+K) for instant navigation and actions.
/// </summary>
internal sealed class CommandPalette : Form
{
    readonly record struct Entry(string Group, string Title, string Shortcut, Action Run);
    readonly List<Entry> all = [];
    List<Entry> filtered = [];
    int selected;
    TextBox query = null!;
    Panel list = null!;

    int D(int n) => (int)Math.Round(n * DeviceDpi / 96d);

    internal CommandPalette(Session app, Home home)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Obsidian.Void;
        ForeColor = Obsidian.Ink;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        DoubleBuffered = true;
        ClientSize = new Size(D(500), D(376));

        all.Add(new("NAV", Words.HomeTitle, "Ctrl+1", () => home.Go(0)));
        all.Add(new("NAV", "Build", "Ctrl+2", () => home.Go(7)));
        all.Add(new("NAV", Words.EquipmentPage, "", () => home.Go(1)));
        all.Add(new("NAV", Words.Nav[5], "", () => home.Go(5)));
        all.Add(new("NAV", Words.Nav[6], "", () => home.Go(6)));
        all.Add(new("NAV", Words.History2, "Ctrl+H", () => home.Go(8)));
        all.Add(new("NAV", Words.Nav[9], "Ctrl+L", () => home.Go(9)));
        all.Add(new("NAV", Words.Diagnostics, "Ctrl+D", () => home.Go(10)));
        if (!app.P.PlanPending) all.Add(new("NAV", Words.Priorities, "", () => home.Go(12)));
        all.Add(new("NAV", Words.Settings, "Ctrl+,", () => home.Go(4)));
        all.Add(new("CMD", app.S.CompactView ? Words.FocusExpand : Words.FocusCompact, "", () => home.SetCompact(!app.S.CompactView)));
        all.Add(new("CMD", app.Offer is { } offer ? Words.UpdateTo(offer.Version) : Words.UpdateAsk, "", () => { if (app.Offer == null) home.Go(4); app.PressUpdate(); }));
        all.Add(new("CMD", Words.InspectClipboard, app.S.Inspect, () => app.Inspect(false)));
        if (app.S.ChatMode)
        {
            all.Add(new("CMD", Words.CompareVendor(app.VendorMode), "", app.ToggleVendor));
            if (app.Api && app.Configured)
                all.Add(new("CMD", Words.English ? "Auto-send" : "Otomatik gönderim", app.AutoAsk ? Words.On : Words.Off, app.ToggleAsk));
            else if (!app.Api)
                all.Add(new("CMD", Words.OpenWeb, app.S.WebKey, () => app.OpenChat()));
            if (app.CanImport)
                all.Add(new("CMD", Words.ImportAnswer, app.S.ImportKey, () => app.Import()));
        }
        for (int i = 0; i < app.S.Profiles.Count; i++)
        {
            int idx = i;
            string name = app.S.Profiles[i].Name;
            all.Add(new("CHAR", name, idx == app.S.Index ? "✓" : "", () => { if (idx != app.S.Index) app.SwitchProfile(idx); }));
        }
        filtered = [.. all];

        query = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Obsidian.Recessed,
            ForeColor = Obsidian.Ink,
            Font = Obsidian.CreateFont(D(14)),
            PlaceholderText = Words.English ? "Jump to screen, action, or character..." : "Ekran, komut veya karakter ara...",
            Bounds = new Rectangle(D(16), D(14), ClientSize.Width - D(76), D(24))
        };
        query.TextChanged += (_, _) => Filter();
        Controls.Add(query);

        list = new DoubleBufferedPanel
        {
            BackColor = Obsidian.Void,
            Bounds = new Rectangle(1, D(48), ClientSize.Width - 2, ClientSize.Height - D(74))
        };
        list.Paint += PaintList;
        list.MouseMove += (_, e) =>
        {
            int idx = top + e.Y / D(32);
            if (idx >= 0 && idx < filtered.Count && idx != selected) { selected = idx; list.Invalidate(); }
        };
        list.MouseDown += (_, e) =>
        {
            int idx = top + e.Y / D(32);
            if (idx >= 0 && idx < filtered.Count) Execute(idx);
        };
        MouseWheel += (_, e) => { top = Math.Clamp(top - Math.Sign(e.Delta) * 3, 0, Math.Max(0, filtered.Count - Rows)); selected = Math.Clamp(selected, top, top + Rows - 1); list.Invalidate(); };
        Controls.Add(list);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down && filtered.Count > 0) { selected = (selected + 1) % filtered.Count; Follow(); list.Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Up && filtered.Count > 0) { selected = (selected - 1 + filtered.Count) % filtered.Count; Follow(); list.Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && filtered.Count > 0) { Execute(selected); e.Handled = true; }
        };
        Opacity = ActionButton.Motion ? 0 : 1;
        rise = now =>
        {
            float t = (float)Math.Clamp((now - shownAt) / 190, 0, 1);
            if (IsDisposed) { MotionClock.Unsubscribe(rise!); return; }
            Opacity = FluidSpring.Ease(Math.Min(1, t * 1.4f));
            Top = home0 + (int)Math.Round(D(10) * (1 - FluidSpring.Ease(t)));
            if (t >= 1) MotionClock.Unsubscribe(rise!);
        };
        Shown += (_, _) =>
        {
            Dark(this); RoundCorners(this); query.Focus();
            if (!ActionButton.Motion) return;
            home0 = Top; shownAt = MotionClock.NowMs; MotionClock.Subscribe(rise);
        };
        FormClosed += (_, _) => MotionClock.Unsubscribe(rise);
        Deactivate += (_, _) => Close();
    }

    readonly Action<double> rise;
    double shownAt;
    int home0;
    // The list can be longer than the window. The selection is always in view.
    int top;
    int Rows => Math.Max(1, list.Height / D(32));
    void Follow() => top = Math.Clamp(top, Math.Max(0, selected - Rows + 1), selected);
    #if VERIFY_UI
    internal bool TestReach()
    {
        for (int i = 0; i < all.Count; i++)
        {
            if (selected < top || selected >= top + Rows) return false;
            selected = (selected + 1) % filtered.Count; Follow();
        }
        return selected == 0 && top == 0 && all.Count > Rows;
    }
    #endif
    void Filter()
    {
        string q = query.Text.Trim();
        filtered = q == "" ? [.. all] : all.Where(x => x.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || GroupName(x.Group).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        selected = top = 0;
        list.Invalidate();
    }

    static string GroupName(string id) => Words.PaletteGroups[id switch { "NAV" => 0, "CMD" => 1, _ => 2 }];
    void Execute(int idx)
    {
        var act = filtered[idx].Run;
        Close();
        act();
    }

    // The same calm sky as in a dialog.
    Canvas? sky;
    void Under(Graphics g, Point at)
    {
        g.Clear(Obsidian.Void);
        if (!Aero.On) return;
        if (sky == null || sky.W != ClientSize.Width || sky.H != ClientSize.Height)
        {
            sky?.Dispose();
            sky = Aero.Ground(ClientSize, DeviceDpi, Backdrop.Shade(Gold, .12f), new(ClientSize.Width / 2f, ClientSize.Height / 2f), new(ClientSize.Width, ClientSize.Height), Aero.View.Still);
        }
        g.DrawImageUnscaled(sky.Image, -at.X, -at.Y);
    }
    protected override void Dispose(bool disposing) { if (disposing) { sky?.Dispose(); sky = null; } base.Dispose(disposing); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Under(g, Point.Empty);
        using (var topBg = new SolidBrush(Obsidian.Recessed))
            g.FillRectangle(topBg, 1, 1, ClientSize.Width - 2, D(46));
        using (var rule = new Pen(Obsidian.Hairline))
        {
            g.DrawLine(rule, 1, D(47), ClientSize.Width - 2, D(47));
            g.DrawLine(rule, 1, ClientSize.Height - D(26), ClientSize.Width - 2, ClientSize.Height - D(26));
        }
        using var fEsc = Obsidian.CreateFont(D(12), true, true);
        Draw(g, "ESC", fEsc, new Rectangle(ClientSize.Width - D(52), D(12), D(38), D(22)), Obsidian.InkMuted, right: true);
        Draw(g, Words.English ? "↑↓ NAVIGATE   ·   ENTER RUN   ·   ESC CLOSE" : "↑↓ GEZİN   ·   ENTER ÇALIŞTIR   ·   ESC KAPAT",
            fEsc, new Rectangle(D(14), ClientSize.Height - D(24), ClientSize.Width - D(28), D(22)), Obsidian.InkGhost);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Theme.Round(new RectangleF(.5f, .5f, ClientSize.Width - 1.5f, ClientSize.Height - 1.5f), D(8));
        using var border = new Pen(Obsidian.LineBright);
        g.DrawPath(border, shape);
    }

    void PaintList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        Under(g, list.Location);
        int rowH = D(32);
        using var fGrp = Obsidian.CreateFont(D(12), true, true);
        using var fTitle = Obsidian.CreateFont(D(13), true);
        using var fKey = Obsidian.CreateFont(D(11), false, true);
        int max = Math.Min(filtered.Count - top, Rows);
        for (int i = 0; i < max; i++)
        {
            var item = filtered[top + i];
            var rect = new Rectangle(0, i * rowH, list.Width, rowH);
            bool current = top + i == selected;
            if (current)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (Aero.On) Aero.Glass(g, new RectangleF(D(6), rect.Y + 1, rect.Width - D(12), rect.Height - 2), D(10), DeviceDpi / 96f, 1, 0);
                if (Orb.On) Orb.Line(g, new(D(6), rect.Y + 1, rect.Width - D(12), rect.Height - 2), DeviceDpi / 96f, true, false);
                using var fill = new SolidBrush(Aero.On || Orb.On ? Color.Transparent : Obsidian.PillHover);
                using var pill = Theme.Round(new RectangleF(D(6), rect.Y + 1, rect.Width - D(12), rect.Height - 2), D(10));
                g.FillPath(fill, pill);
            }
            Draw(g, GroupName(item.Group), fGrp, new Rectangle(D(14), rect.Y, D(66), rowH), current ? Obsidian.Ink : Obsidian.InkGhost);
            Draw(g, item.Title, fTitle, new Rectangle(D(84), rect.Y, list.Width - D(184), rowH), current ? Obsidian.Ink : Obsidian.InkSoft);
            if (item.Shortcut != "")
                Draw(g, item.Shortcut, fKey, new Rectangle(list.Width - D(104), rect.Y, D(90), rowH), Obsidian.InkMuted, right: true);
        }
        if (filtered.Count == 0)
            Draw(g, Words.English ? "No matching command" : "Eşleşen komut yok", fTitle, list.ClientRectangle, Obsidian.InkMuted, center: true);
    }

    sealed class DoubleBufferedPanel : Panel { public DoubleBufferedPanel() { DoubleBuffered = true; } }
}

/// <summary>
/// Minimalist Apple-style circular OLED accent swatch with selection ring & keyboard support.
/// </summary>
internal sealed class AccentSwatch : Control
{
    readonly Color swatchColor;
    readonly bool selected;
    readonly Action onPick;
    bool hover;

    public AccentSwatch(Color color, bool isSelected, string label, Action pick)
    {
        swatchColor = color;
        selected = isSelected;
        onPick = pick;
        AccessibleName = label;
        AccessibleRole = AccessibleRole.RadioButton;
        Cursor = Cursors.Hand;
        BackColor = Color.Black;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); onPick(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) { e.SuppressKeyPress = true; onPick(); return; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Under(g, this, Parent?.BackColor ?? Obsidian.Void);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        int s = Math.Min(Width, Height) - 2;
        int x = (Width - s) / 2, y = (Height - s) / 2;
        if (selected || (Focused && ShowFocusCues))
        {
            using var ring = new Pen(Obsidian.Ink, Math.Max(1.5f, s * 0.08f));
            g.DrawEllipse(ring, x + 1, y + 1, s - 2, s - 2);
        }
        else if (hover)
        {
            using var ring = new Pen(Obsidian.LineBright, 1f);
            g.DrawEllipse(ring, x + 1, y + 1, s - 2, s - 2);
        }
        int inset = selected ? Math.Max(4, s / 5) : Math.Max(3, s / 6);
        if (Aero.On) { Aero.Jelly(g, new RectangleF(x + inset, y + inset, s - inset * 2, s - inset * 2), s / 2f - inset, s / 26f, swatchColor, hover ? 1 : 0); return; }
        if (Orb.On) { Orb.Stone(g, new RectangleF(x + inset, y + inset, s - inset * 2, s - inset * 2), swatchColor, hover ? 1 : 0); return; }
        using var fill = new SolidBrush(swatchColor);
        g.FillEllipse(fill, x + inset, y + inset, s - inset * 2, s - inset * 2);
    }
}
