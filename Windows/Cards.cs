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

    // A thin pane of glass. The light of the window stays visible through it.
    internal void Card(int x, int y, int w, int h, int radius = 18, Color? edge = null)
    {
        int pad = Pad;
        CardWide = Math.Max(CardWide, w);
        under.Add(g =>
        {
            var saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(pad + Px(x) + .5f, Px(y) + .5f, Px(w) - 1, Px(h) - 1);
            if (Aero.On) { Aero.Pane(g, box, Px(radius), ScaleDpi / 96f, edge); g.Restore(saved); return; }
            if (Orb.On) { Orb.Pane(g, box, Px(radius), ScaleDpi / 96f, edge); g.Restore(saved); return; }
            using var shape = Theme.Round(box, Px(radius));
            using var glass = new SolidBrush(Color.FromArgb(13, 255, 255, 255));
            g.FillPath(glass, shape);
            using var rim = new LinearGradientBrush(RectangleF.Inflate(box, 1, 1), Color.FromArgb(30, 255, 255, 255), Color.FromArgb(9, 255, 255, 255), 90f);
            using var pen = new Pen(edge is Color ink ? new SolidBrush(Color.FromArgb(150, ink)) : rim);
            g.DrawPath(pen, shape);
            g.Restore(saved);
        });
    }

    // Where the marked part of each choice bar was last. A page that is built again lets it glide from there.
    static readonly Dictionary<string, (float X, float W, int Full, int Dpi)> places = [];
    internal static void ForgetPlaces() => places.Clear();
    internal sealed class Marker(Sheet page, string id, int full, Rectangle area)
    {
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
                double ms = time.Step(now);
                bool done = ms >= 300 || page.IsDisposed || !page.Visible;
                X = (float)at.At(ms, done); W = (float)size.At(ms, done);
                if (done) Stop();
                if (!page.IsDisposed) page.Invalidate(area, true);
            });
        }
        internal void Stop() { if (moving && tick != null) MotionClock.Unsubscribe(tick); moving = false; }
    }
    readonly List<Marker> markers = [];
    #if VERIFY_UI
    internal IReadOnlyList<Marker> Markers => markers;
    #endif

    // One rounded bar with choices. The marked choice is a pill that glides to the next one.
    internal ActionButton[] Choices(string id, int x, int y, int w, IReadOnlyList<string> labels, int active, Action<int> pick, int h = 34, IReadOnlyList<int>? widths = null, bool live = false, bool enabled = true)
    {
        int n = labels.Count, left = x + 3, room = w - 6, current = active, pad = Pad;
        var edges = new int[n + 1];
        edges[0] = left;
        int sum = widths?.Sum() ?? n;
        for (int i = 0, run = 0; i < n; i++) { run += widths?[i] ?? 1; edges[i + 1] = left + room * run / sum; }
        var marker = new Marker(this, id, w, new Rectangle(pad + Px(x), Px(y), Px(w), Px(h)));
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
            if (Aero.On) Aero.Groove(g, box, box.Height / 2, u);
            else if (Orb.On) Orb.Groove(g, box, box.Height / 2, u);
            else using (var track = Theme.Round(box, box.Height / 2))
            using (var fill = new SolidBrush(Color.FromArgb(200, Obsidian.DockFill)))
            using (var pen = new Pen(Color.FromArgb(24, 255, 255, 255))) { g.FillPath(fill, track); g.DrawPath(pen, track); }
            if (marker.W > 0)
            {
                var pill = new RectangleF(pad + marker.X * u, (y + 3) * u, marker.W * u, (h - 6) * u);
                if (Aero.On) { Aero.Glass(g, pill, pill.Height / 2, u, enabled ? .55f : 0, 0, enabled ? 1 : .6f, Gold); g.Restore(saved); return; }
                if (Orb.On) { Orb.Plate(g, pill, pill.Height / 2, u, enabled ? .3f : 0, 0, enabled ? 1 : .6f, Gold); g.Restore(saved); return; }
                using var shape = Theme.Round(pill, pill.Height / 2);
                using var face = new LinearGradientBrush(RectangleF.Inflate(pill, 1, 1), Obsidian.Mix(Obsidian.PillHover, Gold, enabled ? .24f : .06f), Obsidian.Mix(Obsidian.PillHover, Gold, enabled ? .12f : .02f), 90f);
                g.FillPath(face, shape);
                using var rim = new Pen(Color.FromArgb(34, 255, 255, 255));
                g.DrawPath(rim, shape);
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
            made[k].Bare = true; made[k].Enabled = enabled;
        }
        return made;
    }
    internal void ReleaseMarkers()
    {
        foreach (var m in markers)
        {
            if (m.From is not { } old) continue;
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

    // Page choices as one centered bar, sized by their names.
    ActionButton[] Tabs(string id, int y, IReadOnlyList<string> labels, int active, Action<int> pick, int h = 36)
    {
        var sizes = labels.Select(t => body.Measure(t, 13, true) + (Compact ? 26 : 38)).ToArray();
        int w = Math.Min(W, sizes.Sum() + 6);
        var made = body.Choices(id, (W - w) / 2, y, w, labels, active, pick, h, sizes);
        for (int i = 0; i < made.Length; i++) made[i].Font = body.FontAt(13, i == active);
        return made;
    }

    // An empty page says one thing in the middle.
    int Nothing(int y, string title, string note)
    {
        int cx = W / 2, art = Room >= 420 ? 64 : 44;
        y = Math.Max(y, (Room - art - 110) / 2);
        body.Mark(y);
        int size = body.Px(art), px = body.Px(cx - art / 2), py = body.Px(y);
        if (Orb.On) y = body.OrbAt(new("", 0, Obsidian.InkGhost), cx, y - 14, Room >= 420 ? 52 : 34) + 6;
        else
        {
            body.Draws(g => FocusArt.Mark(g, new Rectangle(px, py, size, size), Obsidian.Mix(Obsidian.InkGhost, Gold, .35f)));
            y += art + 18;
        }
        body.Headline(cx, y, W - 40, 30, (title, false));
        return body.CenterText(note, cx, y + 44, Math.Min(W - 40, 560), 15, Soft) + 20;
    }
}
