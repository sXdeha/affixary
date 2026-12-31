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
    // The dock comes and goes with the page: it glides and fades, the middle first, and starts when the page starts.
    internal const double ComeMs = 520, GoMs = 320;
    const float Trail = .35f, Travel = 46;
    double risen;
    internal Func<bool>? Waits;
    bool Gliding => risen > 0 && risen < 1;
    float Risen(int i)
    {
        int n = slots.Length; float away = n < 2 ? 0 : Math.Abs(i - (n - 1) / 2f) / ((n - 1) / 2f);
        float t = Math.Clamp((float)risen * (1 + (Trail)) - away * Trail, 0, 1);
        return t * t * (3 - 2 * t);
    }
    // What the dock shows. Every tile in it is a picture on nothing that is drawn again when the tile changes, not when it only
    // moves. So a page that passes behind the dock costs no more than the light behind it.
    Canvas? face;
    Piece[] pieces = [];
    sealed class Piece { internal Canvas? Of; internal Look As; internal int X; internal float Left; }
    readonly record struct Look(DockSlot Slot, float Size, float Jump, float Near, float Chosen, float Pressed, bool Picked, bool Marked, bool Rests, float Unit, int High, Color Tone, string Accent);
    void Drop() { face?.Dispose(); face = null; foreach (var p in pieces) p.Of?.Dispose(); pieces = []; }
    Spring gain, press, label, labelX, labelW;
    double pointer, mouse;
    int hovered = -1, focus = -1, held = -1, named = -1, busy = -1;
    bool keys, inside, moving;
    // Its own time: it starts with the first frame drawn and a pause costs one short step.
    double last = -1, time;
    Color tone = Gold;
    float unit = 1;
    readonly Action<double> tick;
    internal Action<string>? Open;
    internal Func<Canvas, Rectangle, bool>? Behind;
    // Raised right before the dock grows over the page, so the page behind it can be kept.
    internal Action<Rectangle>? Rising;
    internal string Selected { get; private set; } = "";
    internal bool Wanted { get; private set; }

    internal GearDock()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false);
        BackColor = Color.Black; TabStop = true;
        AccessibleName = Words.EquipmentPage; AccessibleRole = AccessibleRole.ToolBar;
        tick = Frame;
    }

    #if VERIFY_UI
    internal double TestRisen => risen;
    // How long one step of the coming and going takes to draw.
    internal double TestGlide()
    {
        double was = risen; risen = .5; Arrange(); using var on = new Bitmap(Width, Height); using var g = Graphics.FromImage(on); Render(g, ClientRectangle);
        var watch = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) Render(g, ClientRectangle);
        risen = was; Drop(); return watch.Elapsed.TotalMilliseconds / 20;
    }
    // How often the tiles have been drawn, and how far their picture is from tiles that are drawn straight onto what lies behind them.
    internal int TestDrawn;
    internal int TestLaid()
    {
        using var laid = new Canvas(Width, Height); using var straight = new Canvas(Width, Height); int most = 0;
        using (var g = Graphics.FromImage(laid.Image)) Render(g, ClientRectangle);
        if (Behind?.Invoke(straight, ClientRectangle) != true) using (var g = Graphics.FromImage(straight.Image)) Backdrop.Under(g, this, Black);
        using (var g = Graphics.FromImage(straight.Image)) DrawTiles(g);
        for (int y = 0; y < Height; y++) { var a = laid.Row(y); var b = straight.Row(y); for (int x = 0; x < Width; x++) for (int c = 0; c < 24; c += 8) most = Math.Max(most, Math.Abs((int)(a[x] >> c & 255) - (int)(b[x] >> c & 255))); }
        return most;
    }
    // Windows can ask the dock to paint itself while the frame of a page is being made. Counts what lands in that frame
    // and how much of the dock itself is missing then.
    internal (int Stray, int Missing) TestAmid(double at)
    {
        double was = risen; risen = at; Arrange(); int stray = 0, missing = 0;
        using var frame = new Canvas(Width, Height); using var alone = new Canvas(Width, Height); using var amid = new Canvas(Width, Height);
        using (var g = Graphics.FromImage(alone.Image)) Render(g, ClientRectangle);
        Drop();
        using (var page = Graphics.FromImage(frame.Image)) using (var g = Graphics.FromImage(amid.Image))
        { Orb.Onto(frame, page); try { Render(g, ClientRectangle); } finally { Orb.Onto(null, null); } }
        for (int y = 0; y < Height; y++) { var f = frame.Row(y); var a = alone.Row(y); var b = amid.Row(y); for (int x = 0; x < Width; x++) { if ((f[x] & 0xFFFFFF) != 0) stray++; if (((a[x] ^ b[x]) & 0xFFFFFF) != 0) missing++; } }
        risen = was; Drop(); return (stray, missing);
    }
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
    // Where the plate with the name stands, from edge to edge.
    internal (float Left, float Right) TestPlate { get { float w = (float)labelW.X, x = Math.Clamp((float)labelX.X - w / 2, 8, Math.Max(8, Wide - 8 - w)); return (x, x + w); } }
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
        if (wanted != Wanted) Wanted = wanted;
        // Without a movement it leaves at once, otherwise it would stay over the lower end of the page.
        if (instant || !Animate) { Settle(); if (!Wanted) Visible = false; }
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
    // Turns the page although the pointer rests on the dock.
    internal Action<Message>? Turn;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x020A && Turn is { } turn) { turn(m); m.Result = 0; return; }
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
        gain.Land(); risen = Wanted ? 1 : 0; Drop(); press.Land(); label.Land(); labelX.Land(); labelW.Land(); pointer = mouse;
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
        // Beside the game a jump of a few tiles does not need every frame of a fast screen.
        if (last >= 0 && now - last < 12 && Form.ActiveForm == null) return;
        double span = last < 0 ? 0 : Math.Clamp((now - last) / 1000, 0, .024); last = now; time += span * 1000;
        pointer += (mouse - pointer) * (1 - Math.Exp(-span / .022));
        // While the next page is being made nothing can move evenly, so the change starts together with the page.
        bool waits = Waits?.Invoke() == true;
        if (!waits || Gliding) risen = Math.Clamp(risen + (Wanted ? span * 1000 / ComeMs : -span * 1000 / GoMs), 0, 1);
        int parts = Math.Max(1, (int)Math.Ceiling(span / .004));
        double dt = span / parts;
        for (int n = 0; n < parts; n++)
        {
            gain.Step(dt, 21, 1); press.Step(dt, 40, 1);
            label.Step(dt, 30, 1); labelX.Step(dt, 32, 1); labelW.Step(dt, 32, 1);
            if (!waits) for (int i = 0; i < pick.Length; i++) pick[i].Step(dt, 19, .58);
        }
        // The last step has to stay below what an eye can see on a sharp edge, a few hundredths of a pixel.
        bool still = gain.Rests(.0005) && risen == (Wanted ? 1 : 0) && press.Rests(.002) && label.Rests(.004) &&
            labelX.Rests(.04) && labelW.Rests(.04) && Math.Abs(mouse - pointer) < .04 && pick.All(p => p.Rests(.001)), rests = still;
        var jumping = Rectangle.Empty;
        for (int i = 0; i < pick.Length; i++)
        {
            if (still && (hop[i] >= 0 || lands[i] >= 0)) jumping = jumping.IsEmpty ? Column(i) : Rectangle.Union(jumping, Column(i));
            if (lands[i] >= 0) { if (time - lands[i] >= RingMs) lands[i] = -1; else rests = false; }
            if (hop[i] < 0) continue;
            rests = false;
            if (time - hop[i] < HopMs) continue;
            if (--hops[i] > 0) hop[i] = time; else { hop[i] = -1; hops[i] = 0; }
        }
        if (rests) Settle();
        if (!Wanted && risen <= 0) { Settle(); Visible = false; }
        bool same = lastCut.Item1 == Width && tall; Fit();
        // When nothing else moves, only the jumping tiles are painted again.
        if (still && !rests && same && !Gliding && !jumping.IsEmpty) Invalidate(jumping); else Touch();
    }
    // The room a tile and the ring of its landing need.
    Rectangle Column(int i) => sized[i] <= 0 ? ClientRectangle : Rectangle.Intersect(ClientRectangle, new((int)((lefts[i] - 16) * unit), 0, (int)Math.Ceiling((sized[i] + 32) * unit), Height));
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
        double range = Reach * (Tile + Gap), power = Math.Clamp(gain.X, 0, 1.1);
        double Lift(int i, double middle, double focus)
        {
            double away = Math.Abs(focus - middle) / range;
            return away < 1 ? (Grown + 6 * pick[i].X - sized[i]) * (.5 + .5 * Math.Cos(Math.PI * away)) * power : 0;
        }
        // Where a place of the resting row stands while the row is grown around it.
        double Seen(double focus)
        {
            double sum = 0, before = 0, left = start;
            for (int i = 0; i < n; i++)
            {
                double more = Lift(i, left + sized[i] / 2, focus);
                sum += more; before += more * Math.Clamp((focus - left) / sized[i], 0, 1);
                left += sized[i] + Gap;
            }
            double part = sum > room ? room / sum : 1;
            return focus + (before - sum / 2) * part;
        }
        // The tile under the pointer is the one that grows, although the whole row moves apart around the middle.
        double low = start - range, high = start + total + range;
        for (int i = 0; i < 26; i++) { double mid = (low + high) / 2; if (Seen(mid) < pointer) low = mid; else high = mid; }
        double under = (low + high) / 2;
        var grow = new double[n];
        for (int i = 0; i < n; i++) { grow[i] = Lift(i, at + sized[i] / 2, under); extra += grow[i]; at += sized[i] + Gap; }
        double fit = extra > room ? room / extra : 1, x = start - extra * fit / 2;
        // The row grows to both sides alike, so the bar under it stays in the middle of the window.
        for (int i = 0; i < n; i++) { lefts[i] = x; sized[i] += grow[i] * fit; x += sized[i] + Gap; }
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
        if (slots.Length == 0 || !Wanted) return false;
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

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { MotionClock.Mark("dock"); Render(e.Graphics, e.ClipRectangle); MotionClock.Mark("dock end"); }
    internal void Render(Graphics g, Rectangle part)
    {
        part.Intersect(new(0, 0, Width, Height)); if (part.Width <= 0 || part.Height <= 0) return;
        if (face == null || face.W != Width || face.H != Height) { Drop(); face = new(Width, Height); }
        var shown = face;
        if (Behind?.Invoke(shown, part) != true) using (var back = Graphics.FromImage(shown.Image)) { back.SetClip(part); Backdrop.Under(back, this, Black); }
        if (slots.Length > 0 && risen > 0)
        {
            Arrange();
            if (pieces.Length != slots.Length) { foreach (var p in pieces) p.Of?.Dispose(); pieces = [.. slots.Select(_ => new Piece())]; }
            bool rings = lands.Any(l => l >= 0 && time > l), named = label.X > .02 && this.named >= 0 && this.named < slots.Length;
            using var front = rings || named ? Graphics.FromImage(shown.Image) : null; front?.SetClip(part);
            if (rings) Ripples(front!);
            for (int i = 0; i < slots.Length; i++) Put(shown, i, part);
            if (named) DrawName(front!, slots[this.named], Sunk(slots.Length / 2), Risen(slots.Length / 2));
        }
        shown.Show(g, part);
    }
    float Sunk(int i) => (1 - Risen(i)) * Travel;
    // At rest every picture is made for exactly its pixels. While it grows one larger picture is enough.
    bool Exact(int i) => !moving || gain.X < .01 && pick[i].Rests(.003);
    (float Size, float Jump, float Near, float Chosen) Now(int i)
    {
        float chosen = Math.Clamp((float)pick[i].X, 0, 1), size = (float)sized[i], jump = 0;
        if (hop[i] >= 0) { float u = Math.Clamp((float)((time - hop[i]) / HopMs), 0, 1); jump = 17 * 4 * u * (1 - u); }
        return (size, jump, Math.Clamp((size - Tile - 20 * chosen) / 28f, 0, 1), chosen);
    }
    // Lays one tile over what is behind the dock. Every tile has its own strength and height while the dock comes and goes.
    void Put(Canvas on, int i, Rectangle part)
    {
        int show = (int)(256 * Risen(i)); if (show <= 0) return;
        const int Room = 14;
        var piece = pieces[i]; var (size, jump, near, chosen) = Now(i); float at = (float)lefts[i] * unit;
        var look = new Look(slots[i], size, jump, near, chosen, i == held || press.X > .01 && i == hovered ? (float)press.X : 0, slots[i].Name == Selected, keys && i == focus, Exact(i), unit, Height, tone, Obsidian.AccentId);
        if (piece.Of == null || piece.As != look || !moving && piece.Left != at)
        {
            int wide = (int)Math.Ceiling((Grown + 2 * Room) * unit);
            if (piece.Of == null || piece.Of.W != wide || piece.Of.H != Height) { piece.Of?.Dispose(); piece.Of = new(wide, Height, glass: true); } else piece.Of.Clear(new(0, 0, wide, Height), 0);
            piece.As = look; piece.Left = at; piece.X = (int)MathF.Floor(at - Room * unit);
            using var g = Graphics.FromImage(piece.Of.Image);
            Fine(g); g.TranslateTransform(-piece.X, 0); g.ScaleTransform(unit, unit);
            Niche(g, i, Baseline, jump, size, near, chosen, 0, piece.X);
            #if VERIFY_UI
            TestDrawn++;
            #endif
        }
        var from = piece.Of; float across = at - piece.Left, down = Sunk(i) * unit;
        int x = piece.X + (int)MathF.Floor(across), y = (int)MathF.Floor(down), aside = (int)((across - MathF.Floor(across)) * 256), below = (int)((down - y) * 256);
        int left = Math.Max(part.Left, x), right = Math.Min(part.Right, x + from.W); if (right <= left) return;
        Span<uint> row = stackalloc uint[from.W], next = stackalloc uint[from.W];
        // A tile never reaches the edges of its picture.
        for (int line = Math.Max(part.Top, y + 1); line < Math.Min(part.Bottom, from.H + y); line++)
        {
            from.Row(line - y).CopyTo(row);
            if (below > 0) Canvas.Lerp(row, from.Row(line - y - 1), below);
            if (aside > 0) { row[..^1].CopyTo(next[1..]); next[0] = 0; Canvas.Lerp(row, next, aside); }
            Canvas.Cover(on.Row(line)[left..right], row[(left - x)..(right - x)], show);
        }
    }
    static void Fine(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBilinear; }
    // The rings lie under every tile.
    void Ripples(Graphics g)
    {
        var saved = g.Save(); Fine(g); g.ScaleTransform(unit, unit);
        for (int i = 0; i < slots.Length; i++)
        {
            float t = lands[i] < 0 ? 0 : (float)((time - lands[i]) / RingMs);
            if (t is <= 0 or >= 1) continue;
            float size = (float)sized[i], grown = 11 * FluidSpring.Ease(t * .8f), light = (1 - t) * (1 - t);
            var box = RectangleF.Inflate(Stand((float)lefts[i], Baseline, size), grown, grown);
            using var ring = Orb.Arch(box);
            using var glow = new SolidBrush(Color.FromArgb((int)(70 * light), Good));
            using var line = new Pen(Color.FromArgb((int)(210 * light), Good), 1 + 1.4f * light);
            g.FillPath(glow, ring); g.DrawPath(line, ring);
        }
        g.Restore(saved);
    }
    // The dock as it is right now, for a picture of the window.
    internal void DrawTiles(Graphics g)
    {
        Arrange(); Ripples(g);
        var saved = g.Save(); Fine(g); g.ScaleTransform(unit, unit);
        for (int i = 0; i < slots.Length; i++)
        {
            var (size, jump, near, chosen) = Now(i); float low = Sunk(i);
            g.TranslateTransform(0, low); Niche(g, i, Baseline, jump, size, near, chosen, low, 0); g.TranslateTransform(0, -low);
        }
        g.Restore(saved);
        if (label.X > .02 && named >= 0 && named < slots.Length) DrawName(g, slots[named], Sunk(slots.Length / 2), 1);
    }

    // An arch is narrower than the tile it stands for and a little higher.
    static RectangleF Stand(float left, float ground, float size) => new(left + size * .07f, ground - size * 1.12f, size * .86f, size * 1.12f);
    void Niche(Graphics g, int i, float ground, float jump, float size, float near, float chosen, float sunk, int from)
    {
        bool worn = slots[i].Worn || slots[i].Held;
        var box = Stand((float)lefts[i], ground - jump, size);
        if (i == held || press.X > .01 && i == hovered) box.Inflate(-size * .04f * (float)press.X, -size * .04f * (float)press.X);
        if (worn) Orb.Lozenge(g, box.X + box.Width / 2, ground + Pad / 2 + .5f, 2.4f, 2.4f, slots[i].Held ? Warn : Obsidian.Mix(Obsidian.Mix(Obsidian.InkGhost, Gold, .35f), Obsidian.AccentLight, Math.Max(near, chosen)));
        Orb.Niche(g, box, 1, near, chosen, tone, worn);
        if (keys && i == focus) { using var ring = Orb.Arch(RectangleF.Inflate(box, 3.5f, 4)); using var pen = new Pen(White, 1.5f); g.DrawPath(pen, ring); }
        if (Orb.Picture(slots[i].Name) is not { } picture) return;
        float art = size * .68f, show = worn ? .80f + .20f * Math.Max(near, chosen) : slots[i].Name == Selected ? 1 : .30f + .25f * near;
        bool rests = Exact(i);
        var image = Orb.Gear(picture, (int)MathF.Round((rests ? art : Grown * .68f) * unit));
        var at = new RectangleF(box.X + (box.Width - art) / 2, box.Bottom - box.Height * .445f - art / 2, art, art);
        var saved = g.Save();
        if (rests) { g.ResetTransform(); float y = (at.Y + sunk) * unit; Orb.Lay(g, image, MathF.Round(at.X * unit) - from, sunk > 0 ? y : MathF.Round(y), show); }
        else Orb.Lay(g, image, at.X + (art - image.Width) / 2, at.Y + (art - image.Height) / 2, show, art / image.Width);
        g.Restore(saved);
    }

    void DrawName(Graphics g, DockSlot s, float sunk, float seen)
    {
        float show = Math.Clamp((float)label.X, 0, 1), w = (float)labelW.X, h = 27;
        float x = Math.Clamp((float)labelX.X - w / 2, 8, Math.Max(8, Wide - 8 - w));
        float peak = Baseline - (named < sized.Length ? (float)sized[named] : Tile) * (1.12f);
        float y = Math.Max(1, peak - h - 9 + 6 * (1 - show)) + sunk;
        Orb.Lay(g, Plate(s, Math.Max(8, (int)Math.Round(w * unit)), (int)Math.Round(h * unit)), MathF.Round(x * unit) - 1, MathF.Round(y * unit) - 1, show * seen);
    }
    // The plate with its words is one picture. So it comes and goes as a whole and never darkens the page before it can be read.
    Bitmap? plate;
    (string, string, bool, bool, int, int, string, bool) plateFor;
    Bitmap Plate(DockSlot s, int w, int h)
    {
        var key = (s.Name, Title(s), s.Worn, s.Held, w, h, Obsidian.AccentId, Obsidian.Booked);
        if (plate != null && plateFor == key) return plate;
        using var dark = new Canvas(w + 2, h + 2); using var bright = new Canvas(w + 2, h + 2);
        foreach (var (canvas, ground) in new[] { (dark, Color.Black), (bright, Color.White) })
        {
            using var g = Graphics.FromImage(canvas.Image); g.Clear(ground);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Orb.Plate(g, new(1, 1, w, h), h / 2f, unit, .25f, 0, 1);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            using var strong = Obsidian.CreateFont((int)Math.Round(13 * unit), true);
            using var item = Obsidian.ItemFace((int)Math.Round(13 * unit));
            int pad = (int)(13 * unit), left = 1 + pad, right = 1 + w - pad;
            int name = TextRenderer.MeasureText(s.Name, strong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            if (right <= left) continue;
            Draw(g, s.Name, strong, new(left, 1, Math.Min(name + 4, right - left), h), White);
            left += name + (int)(10 * unit);
            if (right > left) Draw(g, Title(s), s.Worn ? item : strong, new(left, 1, right - left + 2, h), s.Worn ? Obsidian.InkSoft : s.Held ? Warn : Obsidian.InkMuted);
        }
        var made = new Bitmap(w + 2, h + 2, PixelFormat.Format32bppPArgb);
        var bits = made.LockBits(new(0, 0, w + 2, h + 2), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        var row = new int[w + 2];
        for (int y = 0; y < h + 2; y++)
        {
            var d = dark.Row(y); var b = bright.Row(y);
            for (int x = 0; x < w + 2; x++)
            {
                int through = Math.Max(0, (int)(b[x] >> 8 & 255) - (int)(d[x] >> 8 & 255)), a = 255 - through;
                row[x] = a << 24 | Math.Min(a, (int)(d[x] >> 16 & 255)) << 16 | Math.Min(a, (int)(d[x] >> 8 & 255)) << 8 | Math.Min(a, (int)(d[x] & 255));
            }
            System.Runtime.InteropServices.Marshal.Copy(row, 0, bits.Scan0 + y * bits.Stride, w + 2);
        }
        made.UnlockBits(bits);
        plate?.Dispose(); plate = made; plateFor = key;
        return made;
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) { gain.Goal = 0; label.Goal = 0; inside = false; hovered = -1; Settle(); } }
    protected override void Dispose(bool disposing) { if (disposing) { Sleep(); plate?.Dispose(); Drop(); } base.Dispose(disposing); }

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
