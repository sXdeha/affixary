using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace Lens;

/// <summary>
/// Windows draws its scroll bar on a dark strip. On the sky of Aero that strip would look like a hole, so a thin bar of
/// glass lies over it and shows the ground behind. It follows the real bar and never keeps a position of its own.
/// In the black look it does not exist.
/// </summary>
internal sealed class GlassBar : Control
{
    static readonly ConditionalWeakTable<Control, Watch> known = [];
    static bool Shown => Aero.On || Orb.On;
    readonly Control page;
    Info now;
    // While the page glides the bar goes along with it.
    int? shown;
    internal void Lean(int? place) { if (shown == place) return; shown = place; Invalidate(); }
    bool hot;
    int grab = -1;

    GlassBar(Control owner)
    {
        page = owner;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false; Visible = false; AccessibleRole = AccessibleRole.ScrollBar;
    }

    internal static void Follow(Control c) { if (!known.TryGetValue(c, out _)) known.Add(c, new Watch(c)); }
    internal static void Sync(Control c) { if (known.TryGetValue(c, out var watch)) watch.Sync(); }
    internal static GlassBar? Of(Control c) => known.TryGetValue(c, out var watch) ? watch.Bar : null;

    // Looks at the messages of the control that scrolls. There is no timer.
    sealed class Watch : NativeWindow
    {
        readonly Control page;
        bool busy;
        internal GlassBar? Bar;
        internal Watch(Control owner)
        {
            page = owner;
            if (page.IsHandleCreated) AssignHandle(page.Handle);
            page.HandleCreated += (_, _) => { if (Handle != page.Handle) { ReleaseHandle(); AssignHandle(page.Handle); } Sync(); };
            page.ParentChanged += (_, _) => { if (page.Parent == null) Drop(); else Sync(); };
            page.VisibleChanged += (_, _) => Sync();
            page.Disposed += (_, _) => Drop();
        }
        void Drop() { var bar = Bar; Bar = null; bar?.Dispose(); }
        protected override void WndProc(ref Message m)
        {
            // A dialog that is taller than the screen: one finished picture for each turn of the wheel.
            if (m.Msg == 0x020A && page is ScrollableControl { VerticalScroll.Visible: true } area and not PageHost { Glide: not null })
            {
                PageScroll.Jump(area, -area.AutoScrollPosition.Y - (short)((long)m.WParam >> 16));
                m.Result = 0; Sync(); return;
            }
            base.WndProc(ref m);
            if (m.Msg == 0x0115 && page is ScrollableControl) page.Invalidate(true);
            if (Shown && m.Msg is 0x0003 or 0x0005 or 0x000C or 0x000F or 0x0085 or 0x0100 or 0x0115 or 0x020A) Sync();
        }
        internal void Sync()
        {
            if (busy || page.IsDisposed || page.Disposing || !page.IsHandleCreated || page.Parent is not { IsDisposed: false, Disposing: false } parent) return;
            busy = true;
            try
            {
                var info = new Info { Size = Marshal.SizeOf<Info>(), Mask = 0x17 };
                var place = new BarInfo { Size = Marshal.SizeOf<BarInfo>(), States = new int[6] };
                bool shown = Shown && page.Visible && GetScrollBarInfo(page.Handle, -5, ref place) && (place.States[0] & 0x8000) == 0 && place.Right > place.Left;
                if (!shown) { if (Bar is { Visible: true }) Bar.Visible = false; return; }
                bool moves = GetScrollInfo(page.Handle, 1, ref info) && (place.States[0] & 1) == 0 && info.Max - info.Min >= info.Page;
                if (!moves) info = default;
                if (Bar == null || Bar.Parent != parent)
                {
                    Bar?.Dispose();
                    parent.Controls.Add(Bar = new GlassBar(page));
                    parent.Controls.SetChildIndex(Bar, parent.Controls.GetChildIndex(page));
                }
                var at = parent.RectangleToClient(Rectangle.FromLTRB(place.Left, place.Top, place.Right, place.Bottom));
                if (Bar.Bounds != at) Bar.Bounds = at;
                bool other = Bar.now.At != info.At || Bar.now.Max != info.Max || Bar.now.Page != info.Page;
                Bar.now = info;
                if (!Bar.Visible) Bar.Visible = true;
                if (other) Bar.Invalidate();
            }
            finally { busy = false; }
        }
    }

    float Unit => DeviceDpi / 96f;
    RectangleF Thumb(RectangleF room)
    {
        float range = now.Max - now.Min + 1;
        if (range <= 1 || now.Page >= range) return RectangleF.Empty;
        float u = Unit, high = room.Height - 8 * u, size = Math.Max(30 * u, high * now.Page / range), wide = (hot || grab >= 0 ? 8 : 6) * u;
        return new(room.X + (room.Width - wide) / 2, room.Y + 4 * u + (high - size) * ((shown ?? now.At) - now.Min) / Math.Max(1, range - now.Page), wide, size);
    }
    // Also used by the pictures a page change is made of.
    internal void Draw(Graphics g, Rectangle room)
    {
        var thumb = Thumb(room);
        if (thumb.IsEmpty) return;
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Theme.Round(thumb, thumb.Width / 2);
        bool lit = hot || grab >= 0;
        if (Orb.On) { Orb.Rod(g, thumb, lit ? 1 : 0); g.Restore(saved); return; }
        using (var glass = new LinearGradientBrush(RectangleF.Inflate(thumb, 1, 1), Color.FromArgb(lit ? 230 : 160, 226, 247, 255), Color.FromArgb(lit ? 190 : 110, 128, 206, 246), 0f)) g.FillPath(glass, shape);
        using (var rim = new Pen(Color.FromArgb(lit ? 220 : 130, 236, 251, 255))) g.DrawPath(rim, shape);
        g.Restore(saved);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (page is TextBoxBase) e.Graphics.Clear(page.BackColor); else Backdrop.Under(e.Graphics, this, Obsidian.Void);
        Draw(e.Graphics, ClientRectangle);
    }

    void Go(float at)
    {
        int most = Math.Max(now.Min, now.Max - now.Page + 1), goal = Math.Clamp((int)Math.Round(at), now.Min, most);
        if (goal == now.At) return;
        if (page is PageHost { Glide: { } glide }) glide.To(goal, 0);
        else if (page is ScrollableControl area) { PageScroll.Jump(area, goal); }
        else SendMessageW(page.Handle, 0x00B6, 0, goal - now.At); // EM_LINESCROLL
        Sync(page);
    }
    float Place(float top)
    {
        var thumb = Thumb(ClientRectangle);
        float room = Height - 8 * Unit - thumb.Height;
        return room <= 0 ? now.Min : now.Min + (top - 4 * Unit) / room * (now.Max - now.Min + 1 - now.Page);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var thumb = Thumb(ClientRectangle);
        if (e.Button != MouseButtons.Left || thumb.IsEmpty) return;
        // A press beside the bar brings its middle there and holds on to it.
        bool on = e.Y >= thumb.Top && e.Y <= thumb.Bottom;
        grab = on ? (int)(e.Y - thumb.Top) : (int)(thumb.Height / 2);
        Capture = true;
        if (!on) Go(Place(e.Y - grab));
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (grab >= 0) Go(Place(e.Y - grab)); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grab = -1; Capture = false; Invalidate(); }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture && grab >= 0) { grab = -1; Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
    protected override void WndProc(ref Message m)
    {
        // The wheel turns the page, also while the pointer rests on the bar.
        if (m.Msg == 0x020A && page.IsHandleCreated) { SendMessageW(page.Handle, m.Msg, m.WParam, m.LParam); m.Result = 0; return; }
        base.WndProc(ref m);
    }

    #if VERIFY_UI
    internal RectangleF TestThumb => Thumb(ClientRectangle);
    internal void TestDrag(int from, int to) { OnMouseDown(new(MouseButtons.Left, 1, 4, from, 0)); OnMouseMove(new(MouseButtons.Left, 0, 4, to, 0)); OnMouseUp(new(MouseButtons.Left, 1, 4, to, 0)); }
    #endif

    [StructLayout(LayoutKind.Sequential)] struct Info { public int Size, Mask, Min, Max, Page, At, Track; }
    [StructLayout(LayoutKind.Sequential)]
    struct BarInfo { public int Size, Left, Top, Right, Bottom, Line, ThumbTop, ThumbBottom, Reserved; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] States; }
    [DllImport("user32.dll")] static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref Info info);
    [DllImport("user32.dll")] static extern bool GetScrollBarInfo(IntPtr hwnd, int part, ref BarInfo info);
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr hwnd, int message, IntPtr w, IntPtr l);
}
