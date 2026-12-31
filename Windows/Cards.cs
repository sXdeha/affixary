using System.Drawing.Drawing2D;
using static Lens.Theme;
namespace Lens;

// Surfaces that lie under the controls of a page. A control asks for them when it paints its own background,
// so a switch or a button on a card never shows a dark box around itself.
internal sealed partial class Sheet
{
    readonly List<Action<Graphics>> under = [];
    // The widest pane of this page.
    internal int CardWide { get; private set; }
    internal void PaintUnder(Graphics g) { foreach (var draw in under) draw(g); }
    // Something that lies behind the controls, not only behind the page. What stands on it shows it around its own shape.
    internal void Behind(Action<Graphics> draw) => under.Add(draw);

    // A thin pane of glass. The light of the window stays visible through it.
    internal void Card(int x, int y, int w, int h, int radius = 18, Color? edge = null)
    {
        int pad = Pad;
        CardWide = Math.Max(CardWide, w); Sum = HashCode.Combine(Sum, x, y, w, h);
        #if VERIFY_UI
        Frames.Add(new(Pad + Px(x), Px(y), Px(w), Px(h)));
        #endif
        under.Add(g =>
        {
            var saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(pad + Px(x) + .5f, Px(y) + .5f, Px(w) - 1, Px(h) - 1);
            Orb.Pane(g, box, Px(radius), ScaleDpi / 96f, edge);
            g.Restore(saved);
        });
    }

    // Where the marked part of each choice bar was last. A page that is built again lets it glide from there.
    static readonly Dictionary<string, (float X, float W, int Full, int Dpi)> places = [];
    internal static void ForgetPlaces() => places.Clear();
    internal sealed class Marker(Sheet page, string id, int full, Rectangle area, int pad, int[] edges)
    {
        internal string Id => id; internal Rectangle Area => area;
        // How much of a choice lies under the pill. Its letters light up as the pill comes, not before it.
        internal float Over(float left, float wide) => wide <= 0 ? 0 : Math.Clamp((Math.Min(X + W, left + wide) - Math.Max(X, left)) / wide, 0, 1);
        FluidSpring at, size;
        FrameTime time;
        bool moving;
        Action<double>? tick;
        internal float X, W;
        internal (float X, float W)? From;
        internal bool Moving => moving;
        internal void To(float x, float w, bool jump = false)
        {
            places[id] = (x, w, full, page.ScaleDpi);
            if (jump || !ActionButton.Motion) { Stop(); X = x; W = w; page.Invalidate(area, true); return; }
            at.Aim(X, x, 300, moving); size.Aim(W, w, 300, moving);
            time.Reset();
            if (moving) return;
            moving = true;
            MotionClock.Subscribe(tick ??= now =>
            {
                double ms = time.Step(now); float left = X, right = X + W;
                bool done = ms >= 300 || page.IsDisposed || !page.Visible;
                X = (float)at.At(ms, done); W = (float)size.At(ms, done);
                if (done) Stop();
                if (page.IsDisposed) return;
                // Every choice the pill lay on or lies on now is painted whole, because its letters light up with it. The others stay as they are.
                left = Math.Min(left, X) - 3; right = Math.Max(right, X + W) + 3; int a = 0, b = edges.Length - 1; float u = page.ScaleDpi / 96f;
                while (a < b - 1 && edges[a + 1] <= left) a++;
                while (b > a + 1 && edges[b - 1] >= right) b--;
                page.Invalidate(Rectangle.Intersect(area, Rectangle.FromLTRB(a == 0 ? area.Left : pad + (int)(edges[a] * u) - 1, area.Top, b == edges.Length - 1 ? area.Right : pad + (int)MathF.Ceiling(edges[b] * u) + 1, area.Bottom)), true);
            });
        }
        internal void Stop() { if (moving && tick != null) MotionClock.Unsubscribe(tick); moving = false; }
    }
    readonly List<Marker> markers = [];
    internal IReadOnlyList<Marker> Markers => markers;

    // One rounded bar with choices. The marked choice is a pill that glides to the next one.
    internal ActionButton[] Choices(string id, int x, int y, int w, IReadOnlyList<string> labels, int active, Action<int> pick, int h = 34, IReadOnlyList<int>? widths = null, bool live = false, bool enabled = true)
    {
        int n = labels.Count, left = x + 3, room = w - 6, current = active, pad = Pad;
        // Equal parts, unless a name needs more than its part.
        if (widths == null && labels.Select(t => Measure(t, 13, true) + 24).ToArray() is { Length: > 0 } need && need.Max() * n > room && need.Sum() is var used && used <= room)
            widths = [.. need.Select(t => t + (room - used) / n)];
        var edges = new int[n + 1];
        edges[0] = left;
        int sum = widths?.Sum() ?? n;
        for (int i = 0, run = 0; i < n; i++) { run += widths?[i] ?? 1; edges[i + 1] = left + room * run / sum; }
        var marker = new Marker(this, id, w, new Rectangle(pad + Px(x), Px(y), Px(w), Px(h)), pad, edges);
        markers.Add(marker);
        bool known = places.TryGetValue(id, out var was) && was.Full == w && was.Dpi == ScaleDpi && active >= 0;
        if (active >= 0)
        {
            // Drawn finished. ReleaseMarkers lets it start from the old place once the page is on screen.
            if (known && was.X != edges[active]) marker.From = (was.X, was.W);
            marker.To(edges[active], edges[active + 1] - edges[active], true);
        }
        under.Add(g =>
        {
            var saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float u = ScaleDpi / 96f;
            var box = new RectangleF(pad + Px(x) + .5f, Px(y) + .5f, Px(w) - 1, Px(h) - 1);
            Orb.Groove(g, box, box.Height / 2, u);
            if (marker.W > 0)
            {
                var pill = new RectangleF(pad + marker.X * u, (y + 3) * u, marker.W * u, (h - 6) * u);
                Orb.Plate(g, pill, pill.Height / 2, u, enabled ? .3f : 0, 0, enabled ? 1 : .6f, Gold);
            }
            g.Restore(saved);
        });
        var made = new ActionButton[n];
        for (int i = 0; i < n; i++)
        {
            int k = i;
            made[k] = Button(labels[k], edges[k], y + 3, edges[k + 1] - edges[k], () =>
            {
                if (k == current) return;
                if (live)
                {
                    made[current].Kind = "seg"; made[current].Invalidate();
                    current = k;
                    made[k].Kind = "segOn"; made[k].Invalidate();
                    marker.To(edges[k], edges[k + 1] - edges[k]);
                }
                pick(k);
            }, k == active ? "segOn" : "seg", h - 6);
            made[k].Bare = true; made[k].Enabled = enabled; made[k].Cover = () => marker.Over(edges[k], edges[k + 1] - edges[k]);
        }
        return made;
    }
    // Where the pictures of a change lie over a bar the pill is already at its new place.
    internal void ReleaseMarkers(Func<Marker, bool>? seen = null)
    {
        foreach (var m in markers)
        {
            if (m.From is not { } old) continue;
            if (seen?.Invoke(m) == false) { m.From = null; continue; }
            float x = m.X, w = m.W;
            m.From = null; (m.X, m.W) = old; m.To(x, w);
        }
    }
    void StopMarkers() { foreach (var m in markers) m.Stop(); }
}

internal sealed partial class Home
{
    // Draws one group of a page inside a card. Content keeps its own coordinates, only the edges move in.
    int InCard(int y, Func<int, int> content, int inset = 18, int top = 6, int bottom = 8)
    {
        int width = body.W, pad = body.Pad;
        body.Mark(y);
        body.Pad += body.Px(inset); body.W -= inset * 2;
        int end;
        try { end = content(y + top) + bottom; }
        finally { body.Pad = pad; body.W = width; }
        body.Card(0, y, width, end - y);
        return end;
    }

    // The bar of a section above its page, and the one that is just being made.
    Sheet? rail, coming;
    Eased? edge;
    const int RailRoom = 44;
    static bool Railed(int page) => page == 4 || Together(page).Length > 0;
    int RailSpace => Railed(Page) ? D((Compact ? 10 : 20) + RailRoom) : 0;
    Sheet MakeRail(int x, int width)
    {
        var bar = new Sheet(UiDpi, Black, app.Fonts) { W = width, Bounds = new(D(x), D(NavHeight), D(width), RailSpace) };
        bar.Turn = m => { if (host is { IsHandleCreated: true }) SendMessageW(host.Handle, m.Msg, m.WParam, m.LParam); };
        // A line of metal closes the bar as soon as something of the page has gone under it.
        var line = new Eased(bar);
        bar.Behind(g => { if (line.Now > .01f) Orb.Rule(g, 0, bar.Width, bar.Height - 2, UiDpi / 96f, .5f * line.Now); });
        comingEdge = line;
        return bar;
    }
    Eased? comingEdge;
    void PlaceRail()
    {
        var old = rail; rail = coming; coming = null; edge = comingEdge; comingEdge = null;
        if (rail != null)
        {
            // Before the page for the eye and for the Tab key.
            Controls.Add(rail); Controls.SetChildIndex(rail, Controls.GetChildIndex(host)); rail.TabIndex = host.TabIndex; Edge();
        }
        if (old != null) { Controls.Remove(old); old.Dispose(); }
        rail?.Update();
    }
    void Edge() => edge?.Go(host.AutoScrollPosition.Y < 0 ? 1 : 0, 160);
    internal IEnumerable<Control> Everything => (rail?.Controls.Cast<Control>() ?? []).Concat(body.Controls.Cast<Control>());

    // Page choices as one centered bar, sized by their names.
    ActionButton[] Tabs(string id, int y, IReadOnlyList<string> labels, int active, Action<int> pick, int h = 36)
    {
        var sizes = labels.Select(t => body.Measure(t, 13, true) + (Compact ? 26 : 38)).ToArray();
        int w = Math.Min(W, sizes.Sum() + 6);
        // The pages of a section have their choices on a bar of their own, which stays where it is while the page scrolls.
        var on = coming ?? body; if (coming != null) y += Compact ? 10 : 20;
        var made = on.Choices(id, (W - w) / 2, y, w, labels, active, pick, h, sizes);
        for (int i = 0; i < made.Length; i++) { made[i].Font = on.FontAt(13, i == active); made[i].Faces = (on.FontAt(13), on.FontAt(13, true)); }
        return made;
    }

    // An empty page says one thing in the middle.
    int Nothing(int y, string title, string note)
    {
        int cx = W / 2, art = Room >= 420 ? 64 : 44;
        y = Math.Max(y, (Room - art - 110) / 2);
        body.Mark(y);
        int size = body.Px(art), px = body.Px(cx - art / 2), py = body.Px(y);
        y = body.OrbAt(new("", 0, Obsidian.InkGhost), cx, y - 14, Room >= 420 ? 52 : 34) + 6;
        body.Headline(cx, y, W - 40, 30, (title, false));
        return body.CenterText(note, cx, y + 44, Math.Min(W - 40, 560), 15, Soft) + 20;
    }
}
