using System.Drawing.Drawing2D;
using static Lens.Theme;
namespace Lens;

// The overlay is a transparent, click-through native window. This small owned
// window receives events only in the header without taking focus.
internal sealed class OverlayClose : Form
{
    readonly Popup popup;
    bool hover, pressed;

    internal OverlayClose(Popup parent)
    {
        popup = parent;
        shown = new Eased(this); row = new Eased(this);
        lights = [.. Enum.GetValues<Tool>().Select(_ => new Eased(this))];
        AccessibleName = Words.CloseOverlay;
        AccessibleRole = AccessibleRole.PushButton;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        BackColor = Black;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x08080080; return cp; }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = 3; return; } // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    enum Tool { None, Move, Prev, Next, Pin, Close, Details, Web, Import, Explain }
    // Beside the orb the buttons stand closer together.
    bool Tight => popup.HasOrb;
    int Side => Tight ? 26 : 30;
    // The cross and the key stay in the corner. What only a pointer needs comes in beside them, so nothing ever moves away under the hand.
    int DetailOffset => popup.Bridge ? 273 : Tight ? 28 : 36;
    int NextOffset => Tight ? 55 : 72;
    int PrevOffset => Tight ? 105 : 158;
    int PinOffset => popup.Bridge || !popup.HasCards ? Tight ? 27 : 36 : popup.Pages > 1 ? Tight ? 131 : 194 : Tight ? 56 : 72;
    // The two words differ in length with the language. Each button is as wide as its word needs, with the same room around both.
    static int ReplyWide => Words.English ? 102 : 88;
    Rectangle ImportRect => new(Width - D(267), 0, D(ReplyWide), Head);
    Rectangle WebRect => new(Width - D(261 - ReplyWide), 0, D(189 - ReplyWide), Head);
    Tool over, down;
    // The light of each tool comes and goes softly.
    readonly Eased[] lights;
    float Lit(Tool tool) => lights[(int)tool].Now;
    // The buttons are there for a pointer. Until one comes to the card it shows only its mark and what has something to say.
    readonly Eased shown;
    bool near;
    internal void Near(bool on)
    {
        on |= Interacting; if (on == near) return;
        near = on; shown.Go(on ? 1 : 0, on ? 160 : 260);
    }
    internal bool Pointed;
    #if VERIFY_UI
    internal bool TestPainted;
    internal float TestOpen => shown.Now;
    internal Rectangle TestCross => Rect(0);
    internal Rectangle TestKey => Rect(DetailOffset);
    internal Rectangle TestExplainRect => ExplainRect;
    internal Rectangle TestPin => Rect(PinOffset);
    #endif
    float Open => popup.Bridge || Pointed ? 1 : shown.Now;
    void Over(Tool tool)
    {
        over = tool;
        for (int i = 0; i < lights.Length; i++) lights[i].Go(i == (int)over ? 1 : 0, i == (int)over ? Obsidian.DurHoverMs : Obsidian.DurExitMs);
        Invalidate();
    }
    Point start, origin;
    bool moved;
    int D(int n) => (int)Math.Round(n * popup.PanelDpi / 96d);

    internal Rectangle TargetBoundsFor(Rectangle popupBounds)
    {
        var button = OverlayLayout.CloseBounds(popupBounds, popup.PanelDpi);
        // With an explanation button the window reaches down to it. Shape() leaves everything between click-through.
        int bottom = popup.ExplainRow ? Math.Max(button.Bottom, popupBounds.Bottom - D(10)) : button.Bottom;
        return Rectangle.FromLTRB(popupBounds.Left + D(10), button.Top, button.Right, bottom);
    }

    int Head => Math.Min(Height, D(30));
    // The button belongs to the lower edge of the opened card. It comes when the card has its size, never on the way there.
    bool Row => popup.ExplainRow && popup.Stands && Height > D(90);
    readonly Eased row;
    string ExplainText => popup.ExplainBusy ? Words.Explaining : Words.ExplainWhy;
    Rectangle ExplainRect
    {
        get
        {
            using var font = Obsidian.CreateFont(D(13), true);
            int wide = TextRenderer.MeasureText(ExplainText, font, Size.Empty, TextFormatFlags.NoPadding).Width + D(44);
            return new((Width - wide) / 2, Height - D(39), wide, D(34));
        }
    }
    (Size Size, Rectangle Button, float Orb) shaped;
    internal void Shape()
    {
        var button = Row ? ExplainRect : Rectangle.Empty;
        row.Go(button.IsEmpty ? 0 : 1, button.IsEmpty ? 1 : 200);
        float hole = popup.OrbPlace?.R ?? 0;
        if (shaped == (Size, button, hole)) return;
        shaped = (Size, button, hole);
        var old = Region;
        if (popup.OrbPlace is { } orb)
        {
            // The orb looks out between the buttons. It belongs to the panel below.
            var area = new Region(new Rectangle(0, 0, Width, Head));
            if (!button.IsEmpty) area.Union(button);
            using var glass = new GraphicsPath(FillMode.Winding); float r = orb.R * 1.17f, cx = Width / 2f, cy = orb.At.Y - D(4);
            glass.AddEllipse(cx - r, cy - r, r * 2, r * 2); glass.AddRectangle(new RectangleF(cx - r * .16f, cy - r * 1.2f, r * .32f, r)); area.Exclude(glass);
            Region = area;
        }
        else if (button.IsEmpty) Region = null;
        else
        {
            var area = new Region(new Rectangle(0, 0, Width, Head));
            area.Union(button);
            Region = area;
        }
        old?.Dispose();
        Invalidate();
    }
    internal bool Covers(Point screen)
    {
        if (!Bounds.Contains(screen)) return false;
        var p = new Point(screen.X - Left, screen.Y - Top);
        return p.Y < Head || Row && ExplainRect.Contains(p);
    }

    internal void Align()
    {
        Bounds = TargetBoundsFor(popup.Bounds);
        Shape();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);

    internal void Attach()
    {
        AccessibleName = Words.MovePanelBrowseResultsPin;
        AccessibleRole = AccessibleRole.ToolBar;
        Align();
        _ = Handle;
        // Stays unseen until it is painted, see Popup.PositionAndShow.
        popup.SetOpacity(1);
        // Form.TopMost calls SetWindowPos during CreateHandle without SWP_NOACTIVATE.
        // Promote only after creating the handle, with activation explicitly disabled.
        Show(popup);
        const uint noActivateShow = 0x0010 | 0x0040 | 0x0200;
        if (!SetWindowPos(Handle, new IntPtr(-1), Left, Top, Width, Height, noActivateShow))
            ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
        Align();
    }

    Rectangle Rect(int offset) => new(Width - D(offset + Side), 0, D(Side), Head);

    Tool Hit(Point p)
    {
        if (!ClientRectangle.Contains(p)) return Tool.None;
        if (p.Y >= Head) return Row && ExplainRect.Contains(p) ? Tool.Explain : Tool.None;
        if (Rect(0).Contains(p)) return Tool.Close;
        if (Rect(PinOffset).Contains(p)) return Tool.Pin;
        if (popup.Bridge && ImportRect.Contains(p)) return Tool.Import;
        if (popup.Bridge && WebRect.Contains(p)) return Tool.Web;
        if ((popup.HasCards || popup.Bridge) && Rect(DetailOffset).Contains(p)) return Tool.Details;
        if (popup.Pages > 1)
        {
            if (Rect(NextOffset).Contains(p)) return Tool.Next;
            if (Rect(PrevOffset).Contains(p)) return Tool.Prev;
        }
        return Tool.Move;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Near(true); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Over(Tool.None); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = Hit(e.Location);
        if (hit != over)
        {
            Over(hit); Cursor = over == Tool.Move ? Cursors.SizeAll : Cursors.Hand;
        }
        if (pressed && down == Tool.Move)
        {
            var delta = Cursor.Position - new Size(start);
            if (moved || Math.Abs(delta.X) + Math.Abs(delta.Y) > D(3))
            {
                moved = true; popup.Drag(origin + new Size(delta));
            }
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!pressed && popup.Pages > 1 && e.Delta != 0) popup.Turn(e.Delta > 0 ? -1 : 1);
        base.OnMouseWheel(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        down = Hit(e.Location); start = Cursor.Position; origin = popup.Location;
        moved = false; pressed = true; Capture = true; Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { pressed = false; Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        var action = pressed && e.Button == MouseButtons.Left && (down == Tool.Move || Hit(e.Location) == down) ? down : Tool.None;
        pressed = false; Capture = false;
        base.OnMouseUp(e);
        if (popup.IsDisposed) return;
        // The card never takes the focus, so a press on it is not a press in the window in front.
        if (action != Tool.None) Haste.For(Haste.Moment);
        switch (action)
        {
            case Tool.Close: popup.DismissPanel(); break;
            case Tool.Import: popup.app.Import(true); break;
            case Tool.Web: popup.app.VisitProvider(); break;
            case Tool.Explain: popup.Explain(); break;
            case Tool.Details: popup.ToggleDetails(); break;
            case Tool.Move: if (moved) popup.RememberPosition(); break;
            case Tool.Pin: popup.TogglePin(); break;
            case Tool.Prev: popup.Turn(-1); break;
            case Tool.Next: popup.Turn(1); break;
        }
    }

    #if VERIFY_UI
    internal void TestClick(bool inside, int offset = 0)
    {
        if (!popup.Bridge) offset = offset switch { 36 => PinOffset, 72 => popup.Pages > 1 ? NextOffset : DetailOffset, 158 => PrevOffset, 194 => DetailOffset, _ => offset };
        int x = Width - D(offset + Side / 2);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, 10, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, inside ? x : -5, 10, 0));
    }
    #endif

    #if VERIFY_UI
    internal bool HasExplain => Row && Region != null && Region.IsVisible(new Point(ExplainRect.X + 4, ExplainRect.Y + 4)) && !Region.IsVisible(new Point(ExplainRect.X + 4, ExplainRect.Y - 4));
    internal void TestExplain()
    {
        var r = ExplainRect; int x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
    }
    #endif
    internal bool Interacting => pressed || hover;

    internal static void PaintIcon(Graphics g, Rectangle rect, float hot, bool down)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float d = rect.Width / 30f;
        if (hot > 0 || down)
        {
            using var fill = new SolidBrush(down ? Hex(0x451D1D) : Color.FromArgb((int)(255 * hot), Hex(0x281414)));
            float side = Math.Min(rect.Width, rect.Height) - 3 * d;
            g.FillEllipse(fill, rect.X + (rect.Width - 1 - side) / 2, rect.Y + (rect.Height - 1 - side) / 2, side, side);
        }
        using var pen = new Pen(Obsidian.Mix(Obsidian.InkMuted, Obsidian.Sell, hot), 1.4f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float x = rect.Left + rect.Width / 2f - 0.5f, y = rect.Top + rect.Height / 2f - 0.5f, r = d * 4.5f;
        g.DrawLine(pen, x - r, y - r, x + r, y + r);
        g.DrawLine(pen, x + r, y - r, x - r, y + r);
        g.Restore(saved);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        RenderTools(e.Graphics, false);
        #if VERIFY_UI
        TestPainted = true;
        #endif
    }

    // The mark with the light around it, the only part that is drawn again while an answer is on its way.
    internal Rectangle Lens => new(D(14), D(2), D(26), D(26));
    internal void PulseLens() => Invalidate(Lens);
    internal void RenderTools(Graphics g, bool whole = true)
    {
        popup.PaintGround(g, new Point(D(10), Top - popup.Top is var drop && drop > 0 && drop < D(20) ? drop : D(4)), whole);
        int Height = Head; var target = g;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var monoSmall = Obsidian.CreateFont(D(12), true);
        using var monoBody = Obsidian.CreateFont(D(12), true);
        using var btnFont = Obsidian.CreateFont(D(12), true);
        void Pill(Rectangle r, Color face, Color? edge = null)
        {
            bool gold = face == Gold || face == Obsidian.AccentLight;
            Orb.Plate(g, new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2f, popup.PanelDpi / 96f, face == Obsidian.PillHover || face == Obsidian.AccentLight ? 1 : 0, 0, 1, gold ? Gold : edge);
        }
        if (whole ? popup.ExplainRow && popup.Stands : Row)
        {
            var r = ExplainRect; var place = Rectangle.Inflate(r, D(3), D(3));
            bool busy = popup.ExplainBusy;
            using var wordFont = Obsidian.CreateFont(D(13), true);
            if (pressed && down == Tool.Explain) r.Inflate(-D(1), -D(1));
            Pill(r, Obsidian.Mix(Obsidian.Pill, Obsidian.PillHover, busy ? 0 : Lit(Tool.Explain)));
            Draw(g, ExplainText, wordFont, r, busy ? Obsidian.InkMuted : Obsidian.Ink, false, true);
            if (!whole && row.Now < 1)
            {
                using var bare = new Bitmap(place.Width, place.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                using (var on = Graphics.FromImage(bare)) popup.PaintGround(on, new Point(D(10) + place.X, D(4) + place.Y), false);
                using var veil = new System.Drawing.Imaging.ImageAttributes(); veil.SetColorMatrix(new() { Matrix33 = 1 - row.Now });
                g.DrawImage(bare, place, 0, 0, place.Width, place.Height, GraphicsUnit.Pixel, veil);
            }
        }

        // The mark of the application. Its light breathes while an answer is on its way.
        void Always(Graphics g, bool full)
        {
            int px = D(24); var mark = Orb.Crest(px);
            Orb.Lay(g, mark, D(27) - px / 2, D(15) - px / 2, 1, 1);
            if (popup.Working && ActionButton.Motion) Orb.Lay(g, Orb.Glowing(mark), D(27) - px / 2, D(15) - px / 2, .28f + .28f * MathF.Sin(popup.TracePhase * 2 * MathF.PI), 1);
            if (popup.HasCards || popup.Bridge)
            {
                var kr = new Rectangle(Rect(DetailOffset).X + 1, D(4), D(Side) - 2, Height - D(8));
                if (full) Pill(kr, Obsidian.Mix(Obsidian.Pill, Obsidian.PillHover, Lit(Tool.Details)), popup.Expanded ? Gold : null);
                DrawMiddle(g, "F8", monoSmall, kr, popup.Expanded ? Obsidian.Ink : full ? Obsidian.InkSoft : Obsidian.InkMuted);
            }
            if (popup.Pages > 1) DrawMiddle(g, popup.Number + "/" + popup.Pages, monoBody, new Rectangle(Rect(PrevOffset).Right - D(4), 0, Rect(NextOffset).Left - Rect(PrevOffset).Right + D(8), Height), White);
            if (popup.Pinned) Pin(g, Rect(PinOffset).X);
            PaintIcon(g, Rect(0), full ? Lit(Tool.Close) : 0, full && pressed && down == Tool.Close);
        }
        void Pin(Graphics g, int x)
        {
            if (popup.Pinned || Lit(Tool.Pin) > 0)
            {
                using var brush = new SolidBrush(popup.Pinned ? Color.FromArgb(40, Gold) : Color.FromArgb((int)(255 * Lit(Tool.Pin)), Obsidian.Elevated));
                int side = Math.Min(D(Side) - 2, Height - D(6));
                g.FillEllipse(brush, x + (D(Side) - side) / 2f, (Height - side) / 2f, side - 1, side - 1);
            }
            Orb.Sign(g, popup.Pinned ? "\uE77A" : "\uE718", new RectangleF(x, 0, D(Side), Height), popup.Pinned ? Gold : Obsidian.Mix(Obsidian.InkSoft, Obsidian.Ink, Lit(Tool.Pin)), D(17));
        }
        void State(Graphics g)
        {
            int end = Math.Min(Rect(PinOffset).Left, popup.HasCards || popup.Bridge ? Rect(DetailOffset).Left : Width);
            Color ink = popup.app.Queue.Paused ? Warn : popup.Working ? White : Obsidian.InkSoft;
            Draw(g, popup.BarText, monoSmall, new Rectangle(D(44), 0, Math.Max(10, (popup.OrbPlace is { } at ? Math.Min(end, Width / 2 - (int)(at.R * 1.17f)) : end) - D(50)), Height), ink);
        }
        void Buttons(Graphics g)
        {
            // Three pairs of dots to take the card by.
            using (var dots = new SolidBrush(Obsidian.Mix(Obsidian.InkGhost, White, Lit(Tool.Move))))
                for (int x = 0; x < 2; x++) for (int y = 0; y < 3; y++) g.FillRectangle(dots, D(4 + x * 4), D(9 + y * 5), Math.Max(1, D(2)), Math.Max(1, D(2)));
            if (popup.Bridge)
            {
                var ir = new Rectangle(ImportRect.X, D(3), ImportRect.Width - 1, Height - D(6));
                Pill(ir, Obsidian.Mix(Gold, Obsidian.AccentLight, Lit(Tool.Import)));
                Draw(g, Words.ImportAnswer, btnFont, ir, Obsidian.AccentLight, false, true);

                var wr = new Rectangle(WebRect.X, D(3), WebRect.Width - 1, Height - D(6));
                Pill(wr, Obsidian.Mix(Obsidian.Pill, Obsidian.PillHover, Lit(Tool.Web)));
                Draw(g, Words.OpenWeb, btnFont, wr, Obsidian.Ink, false, true);
            }
            if (popup.Pages > 1) foreach (int offset in new[] { NextOffset, PrevOffset })
            {
                var r = Rect(offset);
                bool left = offset == PrevOffset;
                float x = r.X + (r.Width - 1) / 2f, y = (Height - 1) / 2f, d = D(4) * (left ? -1 : 1);
                using var arrow = new Pen(Obsidian.Mix(Obsidian.InkSoft, White, Lit(left ? Tool.Prev : Tool.Next)), Math.Max(1.4f, 1.5f * Height / 30f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(arrow, (PointF[])[new(x - d / 2, y - D(4)), new(x + d / 2, y), new(x - d / 2, y + D(4))]);
            }
            if (!popup.Pinned) Pin(g, Rect(PinOffset).X);
        }
        float open = Open; bool speaks = popup.Speaks;
        if (open >= 1) { Always(g, true); State(g); Buttons(g); return; }
        Always(g, false);
        if (speaks) State(g);
        if (open <= 0) return;
        // On the way both pictures are laid over each other, so every button comes out of the card as one.
        using var over = new Bitmap(Width, Head, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var top = Graphics.FromImage(over))
        {
            popup.PaintGround(top, new Point(D(10), Top - popup.Top is var drop2 && drop2 > 0 && drop2 < D(20) ? drop2 : D(4)), whole);
            top.SmoothingMode = SmoothingMode.AntiAlias;
            g = top; Always(top, true); State(top); Buttons(top);
        }
        using var mix = new System.Drawing.Imaging.ImageAttributes();
        mix.SetColorMatrix(new() { Matrix33 = open });
        target.DrawImage(over, new Rectangle(0, 0, Width, Head), 0, 0, Width, Head, GraphicsUnit.Pixel, mix);
    }
}
