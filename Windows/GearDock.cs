using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Lens.Theme;

namespace Lens;

internal readonly record struct DockSlot(string Name, string Item, bool Worn, bool Held);

/// <summary>
/// The equipment of the active set at the bottom of the window. Tiles grow under the pointer and push their neighbours
/// aside, the way a desktop dock does. All ten slots are one control: every size comes from the same pointer position
/// and springs, so a movement can turn around at any frame. The clock stops as soon as everything rests.
/// </summary>
internal sealed class GearDock : Control
{
    // Seconds and logical pixels. Damping below one gives a small overshoot.
    struct Spring
    {
        internal double X, V, Goal;
        internal void Step(double dt, double speed, double damping)
        {
            V += (speed * speed * (Goal - X) - 2 * damping * speed * V) * dt;
            X += V * dt;
        }
        internal readonly bool Rests(double near) => Math.Abs(Goal - X) < near && Math.Abs(V) < near * 20;
        internal void Land() { X = Goal; V = 0; }
    }

    internal const int FullHeight = 150;
    const float Tile = 54, Chosen = 74, Grown = 86, Gap = 9, Pad = 11, Foot = 12, Bar = 96, Reach = 2.5f;
    DockSlot[] slots = [];
    Spring[] pick = [];
    double[] hop = [];
    int[] hops = [];
    // The moment in which the tile of a new record lands. A ring of light leaves it, like the icon on the card.
    double[] lands = [];
    string owner = "";
    double[] sized = [], lefts = [];
    Spring gain, rise, press, label, labelX, labelW;
    double pointer, mouse;
    int hovered = -1, focus = -1, held = -1, named = -1, busy = -1;
    bool keys, inside, moving;
    // Its own time: it starts with the first frame drawn and a pause costs one short step.
    double last = -1, time;
    Color tone = Gold;
    float unit = 1;
    readonly Action<double> tick;
    internal Action<string>? Open;
    internal Func<Graphics, bool>? Behind;
    // Raised right before the dock grows over the page, so the page behind it can be kept.
    internal Action<Rectangle>? Rising;
    internal string Selected { get; private set; } = "";
    internal bool Wanted { get; private set; }

    internal GearDock()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
        BackColor = Color.Black; TabStop = true;
        AccessibleName = Words.EquipmentPage; AccessibleRole = AccessibleRole.ToolBar;
        tick = Frame;
    }

    #if VERIFY_UI
    internal bool Moving => moving;
    internal bool Rings => lands.Any(x => x >= 0);
    internal (float Left, float Size)[] Tiles { get { Arrange(); return [.. lefts.Select((x, i) => ((float)x, (float)sized[i]))]; } }
    internal float TestTop => Baseline - (float)(sized.Length == 0 ? 0 : sized.Max());
    internal void TestPointer(float x, float y) { OnMouseMove(new(MouseButtons.None, 0, (int)(x * unit), (int)(y * unit), 0)); }
    internal float TestMiddle(int i) { Arrange(); return (float)(lefts[i] + sized[i] / 2); }
    // The room for the name of a tile and what it needs.
    internal (float Room, float Need) TestName
    {
        get
        {
            using var strong = Obsidian.CreateFont((int)Math.Round(13 * unit), true); using var item = Obsidian.ItemFace((int)Math.Round(13 * unit));
            const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix; var s = slots[named]; int pad = (int)(13 * unit);
            float start = pad + TextRenderer.MeasureText(s.Name, strong, Size.Empty, f).Width + (int)(10 * unit);
            return ((float)labelW.X * unit - pad - start + 2, TextRenderer.MeasureText(Title(s), s.Worn ? item : strong, Size.Empty, f).Width);
        }
    }
    internal void TestLeave() => OnMouseLeave(EventArgs.Empty);
    internal void TestDown(float x, float y) => OnMouseDown(new(MouseButtons.Left, 1, (int)(x * unit), (int)(y * unit), 0));
    internal void TestUp(float x, float y) => OnMouseUp(new(MouseButtons.Left, 1, (int)(x * unit), (int)(y * unit), 0));
    internal void TestClick(float x, float y)
    {
        OnMouseDown(new(MouseButtons.Left, 1, (int)(x * unit), (int)(y * unit), 0));
        OnMouseUp(new(MouseButtons.Left, 1, (int)(x * unit), (int)(y * unit), 0));
    }
    internal void TestKey(Keys key) => OnKeyDown(new(key));
    internal void TestAdvance(double ms) { if (last < 0) last = 0; double now = last; for (double t = 0; t < ms; t += 8) { now += 8; Frame(now); } }
    internal float TestUnit => unit;
    #endif

    bool Animate =>
    #if VERIFY_UI
        ForceMotion ||
    #endif
        ActionButton.Motion && Visible && IsHandleCreated;
    #if VERIFY_UI
    internal bool ForceMotion;
    #endif

    internal static int Reserve => (int)(Bar + Foot) + 4;
    internal void Show(DockSlot[] next, string selected, Color ink, float scale, bool wanted, bool instant = false, string whose = "")
    {
        bool rebuilt = next.Length != slots.Length;
        if (rebuilt)
        {
            pick = new Spring[next.Length]; hop = new double[next.Length]; hops = new int[next.Length];
            sized = new double[next.Length]; lefts = new double[next.Length];
            lands = new double[next.Length];
            Array.Fill(hop, -1); Array.Fill(lands, -1);
        }
        // Another character brings other gear, that is no news.
        else if (whose == owner) for (int i = 0; i < next.Length; i++)
            // A new record makes its tile jump once.
            if (next[i].Name == slots[i].Name && next[i].Worn && next[i].Item != slots[i].Item) { Hop(i, 1); if (Animate) lands[i] = hop[i] + HopMs * .94; }
        slots = next; owner = whose;
        unit = scale;
        tone = ink;
        Selected = selected;
        for (int i = 0; i < slots.Length; i++) { pick[i].Goal = slots[i].Name == selected ? 1 : 0; if (rebuilt) pick[i].Land(); }
        if (focus >= slots.Length) focus = -1;
        if (wanted != Wanted) { Wanted = wanted; rise.Goal = wanted ? 1 : 0; }
        if (instant || !Animate) Settle();
        else Wake();
        Fit();
        Invalidate();
    }
    // At rest only the bar belongs to the dock and the page keeps the space above it. Grown tiles and names
    // need that space, so the dock takes it for as long as they are there.
    bool tall = true;
    void Fit()
    {
        bool need = gain.X > .001 || gain.Goal > 0 || label.X > .001 || label.Goal > 0 || press.X > .001 || hop.Any(h => h >= 0);
        int cut = Height - (int)Math.Ceiling((Bar + Foot + 1) * unit);
        if (need == tall && (need || Region != null && lastCut == (Width, cut))) return;
        if (need && !tall) Rising?.Invoke(new(0, 0, Width, cut));
        tall = need; lastCut = (Width, cut);
        var old = Region;
        Region = need ? null : new Region(new Rectangle(0, cut, Width, Height - cut));
        old?.Dispose();
    }
    (int, int) lastCut;
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (slots.Length > 0) Fit(); }
    protected override void WndProc(ref Message m)
    {
        // The empty space beside the names stays part of the page.
        if (m.Msg == 0x0084 && !Capture && IsHandleCreated)
        {
            long at = m.LParam.ToInt64();
            if (!Near(PointToClient(new((short)(at & 0xFFFF), (short)(at >> 16 & 0xFFFF))))) { m.Result = (IntPtr)(-1); return; }
        }
        base.WndProc(ref m);
    }
    // While an item is being judged its slot jumps like an application that is starting. It gives up after a few jumps.
    internal void Judge(string slot)
    {
        int i = slot == "" ? -1 : Array.FindIndex(slots, s => s.Name == slot);
        if (i == busy) return;
        if (busy >= 0 && busy < hops.Length) hops[busy] = 0;
        busy = i;
        if (i >= 0) Hop(i, 7);
    }
    void Hop(int i, int times)
    {
        if (!Animate) return;
        if (hop[i] < 0) hop[i] = time;
        hops[i] = times;
        Wake(); Fit();
    }
    internal void Settle()
    {
        for (int i = 0; i < pick.Length; i++) { pick[i].Land(); hop[i] = lands[i] = -1; hops[i] = 0; }
        gain.Land(); rise.Land(); press.Land(); label.Land(); labelX.Land(); labelW.Land(); pointer = mouse;
        Sleep();
    }
    void Wake()
    {
        if (moving) return;
        moving = true; last = -1;
        MotionClock.Subscribe(tick);
    }
    void Sleep() { if (!moving) return; moving = false; MotionClock.Unsubscribe(tick); }

    void Frame(double now)
    {
        if (IsDisposed) { Sleep(); return; }
        double span = last < 0 ? 0 : Math.Clamp((now - last) / 1000, 0, .024); last = now; time += span * 1000;
        pointer += (mouse - pointer) * (1 - Math.Exp(-span / .022));
        int parts = Math.Max(1, (int)Math.Ceiling(span / .004));
        double dt = span / parts;
        for (int n = 0; n < parts; n++)
        {
            gain.Step(dt, 21, 1); rise.Step(dt, 16, .82); press.Step(dt, 40, 1);
            label.Step(dt, 30, 1); labelX.Step(dt, 32, 1); labelW.Step(dt, 32, 1);
            for (int i = 0; i < pick.Length; i++) pick[i].Step(dt, 19, .58);
        }
        // The last step has to stay below what an eye can see on a sharp edge, a few hundredths of a pixel.
        bool rests = gain.Rests(.0005) && rise.Rests(.0004) && press.Rests(.002) && label.Rests(.004) &&
            labelX.Rests(.04) && labelW.Rests(.04) && Math.Abs(mouse - pointer) < .04;
        for (int i = 0; i < pick.Length; i++)
        {
            rests &= pick[i].Rests(.001);
            if (lands[i] >= 0) { if (time - lands[i] >= RingMs) lands[i] = -1; else rests = false; }
            if (hop[i] < 0) continue;
            rests = false;
            if (time - hop[i] < HopMs) continue;
            if (--hops[i] > 0) hop[i] = time; else { hop[i] = -1; hops[i] = 0; }
        }
        if (rests) Settle();
        if (!Wanted && rise.X < .01) { rise.Land(); Visible = false; }
        Fit();
        Touch();
    }
    // Tiles and names keep to the middle of a wide window. Its empty ends are not painted again in every frame.
    internal void Touch()
    {
        int w = (int)(1400 * unit);
        if (w >= Width) Invalidate(); else Invalidate(new Rectangle((Width - w) / 2, 0, w, Height));
    }
    // The space above the bar that the dock covers right now.
    internal Rectangle? Raised => tall && Visible ? new Rectangle(0, 0, Width, Height - (int)Math.Ceiling((Bar + Foot + 1) * unit)) : null;
    // A slot is held down. The window uses the moment until the finger lifts.
    internal Action? Pressing;
    const double HopMs = 460, RingMs = 440;

    float Wide => Width / unit;
    float Baseline => Height / unit - Foot - Pad;
    // Sizes come from the resting places, so growing tiles never push the pointer onto a neighbour.
    void Arrange()
    {
        int n = slots.Length;
        if (n == 0) return;
        double total = Gap * (n - 1);
        for (int i = 0; i < n; i++) { sized[i] = Tile + (Chosen - Tile) * pick[i].X; total += sized[i]; }
        double start = (Wide - total) / 2, room = Math.Max(0, Wide - 2 * (Pad + 10) - total), at = start, extra = 0;
        double range = Reach * (Tile + Gap);
        var grow = new double[n]; var rest = new double[n];
        for (int i = 0; i < n; i++)
        {
            rest[i] = at;
            double away = Math.Abs(pointer - (at + sized[i] / 2)) / range;
            grow[i] = away < 1 ? (Grown + 6 * pick[i].X - sized[i]) * (.5 + .5 * Math.Cos(Math.PI * away)) * Math.Clamp(gain.X, 0, 1.1) : 0;
            extra += grow[i];
            at += sized[i] + Gap;
        }
        double fit = extra > room ? room / extra : 1, x = start, under = 0;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            double size = sized[i] + grow[i] * fit;
            if (!found && pointer < rest[i] + sized[i] + (i == n - 1 ? double.MaxValue / 4 : 0))
            {
                // The point under the pointer stays under the pointer.
                double inside = Math.Clamp((pointer - rest[i]) / sized[i], 0, 1);
                under = pointer <= rest[i] ? pointer - rest[i] + x : x + inside * size + Math.Max(0, pointer - rest[i] - sized[i]);
                found = true;
            }
            else if (!found && pointer < rest[i] + sized[i] + Gap) { under = x + size + (pointer - rest[i] - sized[i]); found = true; }
            lefts[i] = x; sized[i] = size;
            x += size + Gap;
        }
        double shift = found && extra > 0 ? pointer - under : 0, end = x - Gap;
        shift = Math.Clamp(shift, 10 + Pad - start, Math.Max(10 + Pad - start, Wide - 10 - Pad - end));
        for (int i = 0; i < n; i++) lefts[i] += shift;
    }

    int Hit(Point p)
    {
        Arrange();
        float x = p.X / unit, y = p.Y / unit;
        for (int i = 0; i < slots.Length; i++)
            if (x >= lefts[i] - Gap / 2 && x < lefts[i] + sized[i] + Gap / 2 && y >= Baseline - sized[i] - 3 && y <= Baseline + Pad) return i;
        return -1;
    }
    bool Near(Point p)
    {
        if (slots.Length == 0) return false;
        float x = p.X / unit, y = p.Y / unit;
        return y >= Baseline + Pad - Bar && y <= Baseline + Pad && x >= lefts[0] - Pad && x <= lefts[^1] + sized[^1] + Pad || Hit(p) >= 0;
    }

    void Point(int i)
    {
        if (i != hovered) { hovered = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; }
        if (i < 0) { label.Goal = 0; return; }
        bool first = label.X < .02 || named < 0;
        named = i;
        labelW.Goal = LabelWidth(slots[i]);
        labelX.Goal = lefts[i] + sized[i] / 2;
        if (first) { labelW.Land(); labelX.Land(); }
        // The next name stands there at once, so its plate may not still be growing around it.
        else if (labelW.Goal > labelW.X) labelW.Land();
        label.Goal = 1;
    }
    // Asked with every step of the mouse, measured once per name.
    readonly Dictionary<(string, string), float> widths = [];
    float LabelWidth(DockSlot s)
    {
        var key = (s.Name, Title(s));
        if (!widths.TryGetValue(key, out float full)) { if (widths.Count > 60) widths.Clear(); widths[key] = full = Measured(s); }
        return Math.Min(Wide - 24, full);
    }
    // Small letters are a little wider than large ones made smaller, so there is some room to spare.
    static float Measured(DockSlot s)
    {
        using var a = Obsidian.CreateFont(40, true); using var b = Obsidian.ItemFace(38);
        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        string item = Title(s);
        return (TextRenderer.MeasureText(s.Name, a, Size.Empty, f).Width * 13f / 40 + (item == "" ? 0 : 10 + Math.Min(230, s.Worn ? TextRenderer.MeasureText(item, b, Size.Empty, f).Width * 13f / 38 : TextRenderer.MeasureText(item, a, Size.Empty, f).Width * 13f / 40)) + 34);
    }
    static string Title(DockSlot s) => s.Worn ? s.Item : s.Held ? Words.Unreadable : Words.NotRecorded;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool near = Near(e.Location);
        mouse = e.X / unit;
        if (near && !inside) { if (gain.X < .05) pointer = mouse; inside = true; }
        if (!near) inside = false;
        keys = false;
        gain.Goal = near ? 1 : 0;
        Point(near ? Hit(e.Location) : -1);
        if (Animate) Wake(); else { gain.Goal = 0; Settle(); }
        Fit();
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        inside = false; held = -1; gain.Goal = 0; press.Goal = 0; Point(-1);
        if (Animate) Wake(); else Settle();
        Fit();
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        held = Hit(e.Location);
        if (held < 0) return;
        Chime.Touch(Forge.Slot);
        press.Goal = 1;
        if (Animate) Wake();
        Invalidate();
        Pressing?.Invoke();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int hit = e.Button == MouseButtons.Left ? Hit(e.Location) : -1, was = held;
        held = -1; press.Goal = 0;
        if (Animate) Wake(); else Settle();
        Invalidate();
        if (hit >= 0 && hit == was) Choose(hit);
    }
    internal void Choose(int i)
    {
        if (i < 0 || i >= slots.Length) return;
        Hop(i, 1);
        Open?.Invoke(slots[i].Name);
    }

    protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int n = slots.Length;
        if (n == 0) return;
        int from = focus >= 0 ? focus : Math.Max(0, Array.FindIndex(slots, s => s.Name == Selected));
        switch (e.KeyCode)
        {
            case Keys.Left: FocusSlot(focus < 0 ? from : (from + n - 1) % n); break;
            case Keys.Right: FocusSlot(focus < 0 ? from : (from + 1) % n); break;
            case Keys.Home: FocusSlot(0); break;
            case Keys.End: FocusSlot(n - 1); break;
            case Keys.Enter or Keys.Space: Choose(from); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
    void FocusSlot(int i)
    {
        focus = i; keys = true;
        Arrange();
        // The keyboard moves the same lens over the tiles.
        double total = Gap * (slots.Length - 1) + pick.Sum(p => Tile + (Chosen - Tile) * p.X), at = (Wide - total) / 2;
        for (int j = 0; j < i; j++) at += Tile + (Chosen - Tile) * pick[j].X + Gap;
        mouse = at + (Tile + (Chosen - Tile) * pick[i].X) / 2;
        if (gain.X < .05) pointer = mouse;
        gain.Goal = 1; Point(i);
        if (Animate) Wake(); else { gain.Goal = 0; Settle(); }
        Fit();
        AccessibilityNotifyClients(AccessibleEvents.Focus, i);
        Invalidate();
    }
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (ShowFocusCues && !inside) FocusSlot(focus >= 0 ? focus : Math.Max(0, Array.FindIndex(slots, s => s.Name == Selected)));
    }
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        if (keys) { keys = false; if (!inside) { gain.Goal = 0; Point(-1); if (Animate) Wake(); else Settle(); } }
        focus = -1; Invalidate();
    }

    static readonly Dictionary<(string Slot, int Ink, int Px, bool Dim), Bitmap> icons = new();
    static Bitmap Icon(string slot, int px, bool dim)
    {
        var key = (slot, Obsidian.Art.ToArgb(), px, dim);
        if (icons.TryGetValue(key, out var ready)) return ready;
        if (icons.Count > 80) { foreach (var old in icons.Values) old.Dispose(); icons.Clear(); }
        var bmp = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            // On glass a pictogram needs its own small shadow.
            if (Aero.On) FocusArt.Slot(g, new(0, Math.Max(1, px / 36), px, px), slot, dim ? .22f : .5f, Color.FromArgb(2, 34, 82));
            FocusArt.Slot(g, new(0, 0, px, px), slot, dim ? Aero.On ? .62f : .42f : 1f);
        }
        return icons[key] = bmp;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { MotionClock.Mark("dock"); Render(e.Graphics); MotionClock.Mark("dock end"); }
    internal void Render(Graphics g)
    {
        if (Behind?.Invoke(g) != true) Backdrop.Under(g, this, Black);
        if (slots.Length == 0) return;
        DrawTiles(g);
    }
    internal void DrawTiles(Graphics g)
    {
        Arrange();
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.ScaleTransform(unit, unit);
        float sunk = (float)(1 - rise.X) * (Bar + Foot + 14);
        g.TranslateTransform(0, sunk);
        float ground = Baseline, top = ground + Pad - Bar;
        var bar = new RectangleF((float)lefts[0] - Pad, top, (float)(lefts[^1] + sized[^1] - lefts[0]) + 2 * Pad, Bar);
        // Arches stand by themselves and need no shelf.
        if (Orb.On) { }
        else if (Aero.On) Aero.Shelf(g, bar, 26);
        else using (var shape = Round(bar, 26))
        {
            using var fill = new SolidBrush(Color.FromArgb(236, Obsidian.DockFill));
            using var light = new LinearGradientBrush(RectangleF.Inflate(bar, 1, 1), Color.FromArgb(46, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90f);
            using var rim = new Pen(light, 1);
            g.FillPath(fill, shape); g.DrawPath(rim, shape);
        }
        // The rings lie on the bar, under every tile.
        for (int i = 0; i < slots.Length; i++)
        {
            float t = lands[i] < 0 ? 0 : (float)((time - lands[i]) / RingMs);
            if (t is <= 0 or >= 1) continue;
            float size = (float)sized[i], grown = 11 * FluidSpring.Ease(t * .8f), light = (1 - t) * (1 - t);
            var box = RectangleF.Inflate(Orb.On ? Stand((float)lefts[i], ground, size) : new((float)lefts[i], ground - size, size, size), grown, grown);
            using var ring = Orb.On ? Orb.Arch(box) : Round(box, size * .27f + grown);
            using var glow = new SolidBrush(Color.FromArgb((int)(70 * light), Good));
            using var line = new Pen(Color.FromArgb((int)(210 * light), Good), 1 + 1.4f * light);
            g.FillPath(glow, ring); g.DrawPath(line, ring);
        }
        for (int i = 0; i < slots.Length; i++)
        {
            float chosen = Math.Clamp((float)pick[i].X, 0, 1), size = (float)sized[i], jump = 0;
            if (hop[i] >= 0) { float u = Math.Clamp((float)((time - hop[i]) / HopMs), 0, 1); jump = 17 * 4 * u * (1 - u); }
            float near = Math.Clamp((size - Tile - 20 * chosen) / 28f, 0, 1);
            var box = new RectangleF((float)lefts[i], ground - size - jump, size, size);
            if (i == held || press.X > .01 && i == hovered) box.Inflate(-size * .04f * (float)press.X, -size * .04f * (float)press.X);
            if (Orb.On) { Niche(g, i, ground, jump, size, near, chosen); continue; }
            // The mark of a worn item stays on the ground while its tile jumps.
            if (slots[i].Worn || slots[i].Held)
                using (var dot = new SolidBrush(slots[i].Held ? Warn : Obsidian.Mix(Obsidian.InkGhost, White, near)))
                    g.FillEllipse(dot, box.X + box.Width / 2 - 1.75f, ground + Pad / 2 - 1.25f, 3.5f, 3.5f);
            using var tile = Round(box, box.Width * .27f);
            if (Aero.On) Aero.Drop(g, box, near, chosen, tone, slots[i].Worn || slots[i].Held);
            else using (var face = new LinearGradientBrush(RectangleF.Inflate(box, 1, 1),
                Obsidian.Mix(Obsidian.Mix(Obsidian.Pill, Color.FromArgb(48, 46, 56), near), tone, .24f * chosen), Obsidian.Mix(Obsidian.Mix(Hex(0x17151C), Obsidian.Pill, near), tone, .13f * chosen), 90f))
                g.FillPath(face, tile);
            if (Aero.On) { }
            else if (chosen > .02f)
            {
                using var edge = new Pen(Color.FromArgb((int)(255 * chosen), tone), 2);
                g.DrawPath(edge, tile);
            }
            else
            {
                using var glint = new LinearGradientBrush(RectangleF.Inflate(box, 1, 1), Color.FromArgb(28 + (int)(40 * near), 255, 255, 255), Color.FromArgb(3, 255, 255, 255), 90f);
                using var edge = new Pen(glint, 1);
                g.DrawPath(edge, tile);
            }
            if (keys && i == focus)
            {
                using var ring = Round(RectangleF.Inflate(box, 3, 3), box.Width * .27f + 3);
                using var pen = new Pen(White, 1.5f);
                g.DrawPath(pen, ring);
            }
            float art = box.Width * .7f;
            bool dim = !slots[i].Worn && !slots[i].Held && slots[i].Name != Selected;
            g.DrawImage(Icon(slots[i].Name, (int)Math.Round(62 * unit), dim), box.X + (box.Width - art) / 2, box.Y + (box.Height - art) / 2, art, art);
        }
        g.Restore(saved);
        if (label.X > .02 && named >= 0 && named < slots.Length) DrawName(g, slots[named], sunk);
    }

    // An arch is narrower than the tile it stands for and a little higher.
    static RectangleF Stand(float left, float ground, float size) => new(left + size * .07f, ground - size * 1.12f, size * .86f, size * 1.12f);
    void Niche(Graphics g, int i, float ground, float jump, float size, float near, float chosen)
    {
        bool worn = slots[i].Worn || slots[i].Held;
        var box = Stand((float)lefts[i], ground - jump, size);
        if (i == held || press.X > .01 && i == hovered) box.Inflate(-size * .04f * (float)press.X, -size * .04f * (float)press.X);
        if (worn) Orb.Lozenge(g, box.X + box.Width / 2, ground + Pad / 2 + .5f, 2.4f, 2.4f, slots[i].Held ? Warn : Obsidian.Mix(Obsidian.Mix(Obsidian.InkGhost, Gold, .35f), Obsidian.AccentLight, Math.Max(near, chosen)));
        Orb.Niche(g, box, 1, near, chosen, tone, worn);
        if (keys && i == focus) { using var ring = Orb.Arch(RectangleF.Inflate(box, 3.5f, 4)); using var pen = new Pen(White, 1.5f); g.DrawPath(pen, ring); }
        if (Orb.Picture(slots[i].Name) is not { } picture) return;
        float art = size * .68f, show = worn ? .80f + .20f * Math.Max(near, chosen) : slots[i].Name == Selected ? 1 : .30f + .25f * near;
        // At rest every picture is made for exactly its pixels. While it grows one larger picture is enough.
        bool rests = !moving || gain.X < .01 && pick[i].Rests(.003);
        var image = Orb.Gear(picture, (int)MathF.Round((rests ? art : Grown * .68f) * unit));
        var at = new RectangleF(box.X + (box.Width - art) / 2, box.Bottom - box.Height * .445f - art / 2, art, art);
        var saved = g.Save();
        if (rests) { g.ResetTransform(); float sunk = (float)(1 - rise.X) * (Bar + Foot + 14); Orb.Lay(g, image, MathF.Round(at.X * unit), MathF.Round((at.Y + sunk) * unit), show); }
        else Orb.Lay(g, image, at.X + (art - image.Width) / 2, at.Y + (art - image.Height) / 2, show, art / image.Width);
        g.Restore(saved);
    }

    void DrawName(Graphics g, DockSlot s, float sunk)
    {
        float show = Math.Clamp((float)label.X, 0, 1), w = (float)labelW.X, h = 27;
        float x = Math.Clamp((float)labelX.X - w / 2, 8, Math.Max(8, Wide - 8 - w));
        float peak = Baseline - (named < sized.Length ? (float)sized[named] : Tile) * (Orb.On ? 1.12f : 1);
        float y = Math.Max(1, peak - h - 9 + 6 * (1 - show)) + sunk;
        var box = new RectangleF(x * unit, y * unit, w * unit, h * unit);
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var back = Orb.On ? Obsidian.Pill : Aero.On ? Color.FromArgb(18, 92, 158) : Hex(0x2B2933);
        if (Orb.On) Orb.Plate(g, box, box.Height / 2, unit, .25f, 0, show);
        else if (Aero.On) { using var under = Round(box, box.Height / 2); using var body = new SolidBrush(Color.FromArgb((int)(236 * show), 10, 74, 142)); g.FillPath(body, under); Aero.Glass(g, box, box.Height / 2, unit, 0, 0, show); }
        else using (var shape = Round(box, box.Height / 2))
        using (var fill = new SolidBrush(Color.FromArgb((int)(250 * show), back)))
        using (var rim = new Pen(Color.FromArgb((int)(60 * show), 255, 255, 255)))
        { g.FillPath(fill, shape); g.DrawPath(rim, shape); }
        g.Restore(saved);
        using var strong = Obsidian.CreateFont((int)Math.Round(13 * unit), true);
        using var item = Obsidian.ItemFace((int)Math.Round(13 * unit));
        int pad = (int)(13 * unit), left = (int)box.X + pad;
        int name = TextRenderer.MeasureText(s.Name, strong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        int right = (int)box.Right - pad;
        if (right <= left) return;
        Draw(g, s.Name, strong, new(left, (int)box.Y, Math.Min(name + 4, right - left), (int)box.Height), Obsidian.Mix(back, White, show));
        left += name + (int)(10 * unit);
        if (right > left) Draw(g, Title(s), s.Worn ? item : strong, new(left, (int)box.Y, right - left + 2, (int)box.Height), Obsidian.Mix(back, s.Worn ? Obsidian.InkSoft : s.Held ? Warn : Obsidian.InkGhost, show));
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) { gain.Goal = 0; label.Goal = 0; inside = false; hovered = -1; Settle(); } }
    protected override void Dispose(bool disposing) { if (disposing) Sleep(); base.Dispose(disposing); }

    protected override AccessibleObject CreateAccessibilityInstance() => new Reader(this);
    RectangleF TileBounds(int i) { Arrange(); return new((float)lefts[i] * unit, (Baseline - (float)sized[i]) * unit, (float)sized[i] * unit, (float)sized[i] * unit); }
    sealed class Reader(GearDock dock) : ControlAccessibleObject(dock)
    {
        public override int GetChildCount() => dock.slots.Length;
        public override AccessibleObject? GetChild(int index) => index >= 0 && index < dock.slots.Length ? new TileReader(dock, index) : null;
        public override AccessibleObject? GetFocused() => dock.focus >= 0 ? GetChild(dock.focus) : base.GetFocused();
    }
    sealed class TileReader(GearDock dock, int index) : AccessibleObject
    {
        DockSlot Slot => index < dock.slots.Length ? dock.slots[index] : default;
        public override string? Name { get => Slot.Name + ", " + Title(Slot); set { } }
        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override AccessibleObject? Parent => dock.AccessibilityObject;
        public override Rectangle Bounds => index < dock.slots.Length ? dock.RectangleToScreen(Rectangle.Round(dock.TileBounds(index))) : Rectangle.Empty;
        public override AccessibleStates State => AccessibleStates.Focusable | (dock.focus == index ? AccessibleStates.Focused : 0) | (Slot.Name == dock.Selected ? AccessibleStates.Selected : 0);
        public override string DefaultAction => Words.Inspect;
        public override void DoDefaultAction() { if (dock.IsHandleCreated) dock.BeginInvoke(() => dock.Choose(index)); }
    }
}
