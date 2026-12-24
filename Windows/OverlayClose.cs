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
    int PinOffset => Tight ? 27 : 36;
    int NextOffset => Tight ? 53 : 72;
    int PrevOffset => Tight ? 104 : 158;
    int DetailOffset => popup.Bridge ? 273 : popup.Pages > 1 ? Tight ? 129 : 194 : Tight ? 56 : 72;
    Rectangle ImportRect => new(Width - D(267), 0, D(86), Head);
    Rectangle WebRect => new(Width - D(175), 0, D(103), Head);
    Tool over, down;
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

    int Head => popup.ExplainRow ? Math.Min(Height, D(30)) : Height;
    string ExplainText => popup.ExplainBusy ? Words.Explaining : Words.ExplainWhy;
    Rectangle ExplainRect
    {
        get
        {
            using var font = Obsidian.CreateFont(D(13), true);
            int wide = TextRenderer.MeasureText(ExplainText, font, Size.Empty, TextFormatFlags.NoPadding).Width + D(44);
            return new((popup.Width - wide) / 2 - D(10), Height - D(39), wide, D(34));
        }
    }
    (Size Size, Rectangle Button, float Orb) shaped;
    internal void Shape()
    {
        var button = popup.ExplainRow ? ExplainRect : Rectangle.Empty;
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
        return p.Y < Head || popup.ExplainRow && ExplainRect.Contains(p);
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
        // The panel may already be visible, when it takes the place of the one that waited.
        popup.SetOpacity(popup.NoMotion ? (byte)255 : popup.Alpha);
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
        if (p.Y >= Head) return popup.ExplainRow && ExplainRect.Contains(p) ? Tool.Explain : Tool.None;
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

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; over = Tool.None; Invalidate(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = Hit(e.Location);
        if (hit != over)
        {
            over = hit; Cursor = over == Tool.Move ? Cursors.SizeAll : Cursors.Hand;
            Invalidate();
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
        if (Tight) offset = offset switch { 36 => PinOffset, 72 => popup.Pages > 1 ? NextOffset : DetailOffset, 158 => PrevOffset, 194 => DetailOffset, _ => offset };
        int x = Width - D(offset + Side / 2);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, 10, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, inside ? x : -5, 10, 0));
    }
    #endif

    #if VERIFY_UI
    internal bool HasExplain => popup.ExplainRow && Region != null && Region.IsVisible(new Point(ExplainRect.X + 4, ExplainRect.Y + 4)) && !Region.IsVisible(new Point(ExplainRect.X + 4, ExplainRect.Y - 4));
    internal void TestExplain()
    {
        var r = ExplainRect; int x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
    }
    #endif
    internal bool Interacting => pressed || hover;

    internal static void PaintIcon(Graphics g, Rectangle rect, bool hot, bool down)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float d = rect.Width / 30f;
        if (hot || down)
        {
            using var fill = new SolidBrush(Aero.On ? Color.FromArgb(down ? 230 : 180, 196, 62, 44) : down ? Hex(0x451D1D) : Hex(0x281414));
            float side = Math.Min(rect.Width, rect.Height) - 3 * d;
            g.FillEllipse(fill, rect.X + (rect.Width - side) / 2, rect.Y + (rect.Height - side) / 2, side, side);
        }
        using var pen = new Pen(hot ? Obsidian.Sell : Obsidian.InkMuted, 1.4f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float x = rect.Left + rect.Width / 2f - 0.5f, y = rect.Top + rect.Height / 2f - 0.5f, r = d * 4.5f;
        g.DrawLine(pen, x - r, y - r, x + r, y + r);
        g.DrawLine(pen, x + r, y - r, x - r, y + r);
        g.Restore(saved);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        RenderTools(e.Graphics, false);
    }

    internal void PulseLens() => Invalidate(new Rectangle(D(16), D(4), D(22), D(22)));
    internal void RenderTools(Graphics g, bool whole = true)
    {
        popup.PaintGround(g, new Point(D(10), Top - popup.Top is var drop && drop > 0 && drop < D(20) ? drop : D(4)), whole);
        int Height = Head;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var monoSmall = Obsidian.CreateFont(D(12), true);
        using var monoBody = Obsidian.CreateFont(D(12), true);
        using var btnFont = Obsidian.CreateFont(D(12), true);
        void Pill(Rectangle r, Color face, Color? edge = null)
        {
            if (Orb.On)
            {
                bool gold = face == Gold || face == Obsidian.AccentLight;
                Orb.Plate(g, new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2f, popup.PanelDpi / 96f, face == Obsidian.PillHover || face == Obsidian.AccentLight ? 1 : 0, 0, 1, gold ? Gold : edge);
                return;
            }
            if (Aero.On)
            {
                var box = new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1);
                float u = popup.PanelDpi / 96f, lit = face == Obsidian.PillHover || face == Obsidian.AccentLight ? 1 : 0;
                if (face == Gold || face == Obsidian.AccentLight) Aero.Jelly(g, box, r.Height / 2f, u, Gold, lit);
                else Aero.Glass(g, box, r.Height / 2f, u, lit, 0, 1, edge);
                return;
            }
            using var shape = Theme.Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2f);
            using var fill = new SolidBrush(face);
            g.FillPath(fill, shape);
            using var pen = new Pen(edge ?? Color.FromArgb(24, 255, 255, 255));
            g.DrawPath(pen, shape);
        }
        if (popup.ExplainRow)
        {
            var r = ExplainRect;
            bool busy = popup.ExplainBusy, hot = over == Tool.Explain && !busy;
            using var wordFont = Obsidian.CreateFont(D(13), true);
            if (pressed && down == Tool.Explain) r.Inflate(-D(1), -D(1));
            Pill(r, hot ? Obsidian.PillHover : Obsidian.Pill);
            Draw(g, ExplainText, wordFont, r, busy ? Obsidian.InkMuted : Obsidian.Ink, false, true);
        }

        // Minimal tactile grip dots
        using (var dots = new SolidBrush(over == Tool.Move ? White : Obsidian.Line))
            for (int x = 0; x < 2; x++) for (int y = 0; y < 3; y++) g.FillRectangle(dots, D(4 + x * 4), D(9 + y * 5), Math.Max(1, D(2)), Math.Max(1, D(2)));

        // Signature LensCore vector emblem (replaces generic spinning circle & raster app icon!)
        Obsidian.DrawLensCore(g, new Rectangle(D(18), D(6), D(18), D(18)), popup.OverlayState, popup.TracePhase, !ActionButton.Motion);

        if (popup.Bridge)
        {
            var ir = new Rectangle(ImportRect.X, D(3), ImportRect.Width - 1, Height - D(6));
            Pill(ir, over == Tool.Import ? Obsidian.AccentLight : Gold);
            Draw(g, Words.ImportAnswer, btnFont, ir, Orb.On ? Obsidian.AccentLight : Obsidian.Void, false, true);

            var wr = new Rectangle(WebRect.X, D(3), WebRect.Width - 1, Height - D(6));
            Pill(wr, over == Tool.Web ? Obsidian.PillHover : Obsidian.Pill);
            Draw(g, Words.OpenWeb, btnFont, wr, Obsidian.Ink, false, true);
        }

        int end = popup.HasCards || popup.Bridge ? Rect(DetailOffset).Left : Rect(PinOffset).Left;
        if (popup.HasCards || popup.Bridge)
        {
            var key = Rect(DetailOffset);
            var kr = new Rectangle(key.X + 1, D(4), key.Width - 2, Height - D(8));
            Pill(kr, over == Tool.Details ? Obsidian.PillHover : Obsidian.Pill, popup.Expanded ? Gold : null);
            Draw(g, "F8", monoSmall, kr, popup.Expanded ? Obsidian.Ink : Obsidian.InkSoft, false, true);
        }

        string label = popup.BarText;
        Color headerColor = popup.app.Queue.Paused ? Warn : popup.Working ? White : Obsidian.InkSoft;
        Draw(g, label, monoSmall, new Rectangle(D(44), 0, Math.Max(10, (popup.OrbPlace is { } at ? Math.Min(end, Width / 2 - (int)(at.R * 1.17f)) : end) - D(50)), Height), headerColor);

        if (popup.Pages > 1)
        {
            foreach (int offset in new[] { NextOffset, PrevOffset })
            {
                var r = Rect(offset);
                bool left = offset == PrevOffset;
                int x = r.X + r.Width / 2, y = Height / 2, d = D(4) * (left ? -1 : 1);
                using var arrow = new Pen(over == (left ? Tool.Prev : Tool.Next) ? White : Obsidian.InkMuted, Math.Max(1.4f, 1.5f * Height / 30f));
                g.DrawLines(arrow, [new Point(x - d / 2, y - D(4)), new Point(x + d / 2, y), new Point(x - d / 2, y + D(4))]);
            }
            Draw(g, popup.Number + "/" + popup.Pages, monoBody, new Rectangle(Rect(PrevOffset).Right - D(4), 0, Rect(NextOffset).Left - Rect(PrevOffset).Right + D(8), Height), White, false, true);
        }

        var pin = Rect(PinOffset);
        if (popup.Pinned || over == Tool.Pin)
        {
            var pr = new Rectangle(pin.X + 1, D(3), pin.Width - 2, Height - D(6));
            using var brush = new SolidBrush(popup.Pinned ? Color.FromArgb(40, Gold) : Obsidian.Elevated);
            int side = Math.Min(pr.Width, pr.Height);
            g.FillEllipse(brush, pr.X + (pr.Width - side) / 2, pr.Y + (pr.Height - side) / 2, side, side);
        }
        using var icon = Face(D(14), false, Obsidian.IconFamily);
        if (Orb.On) { int s = D(17); Orb.Sign(g, popup.Pinned ? "\uE77A" : "\uE718", new(pin.X + (pin.Width - s) / 2, (Height - s) / 2, s, s), popup.Pinned ? Gold : over == Tool.Pin ? Obsidian.Ink : Obsidian.InkMuted); }
        else Draw(g, popup.Pinned ? "\uE77A" : "\uE718", icon, pin, popup.Pinned ? Gold : Obsidian.InkMuted, false, true);
        PaintIcon(g, Rect(0), over == Tool.Close, pressed && down == Tool.Close);
    }
}
