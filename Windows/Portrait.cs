using System.Runtime.CompilerServices;
namespace Lens;

// The window taken apart into the pictures it is made of: the light, the page, the menu, the dock. Each holds on to its own
// place in a window of any size, so nothing is stretched and nothing is missing while the window changes.
internal sealed class Portrait : IDisposable
{
    internal required int W, H, Nav, Bar;
    internal required float Dpi;
    // The width the page keeps to, the line it grows around, where its orb ends and the line of the words under it.
    internal float Wide, Heart, Waist, Foot, Round, Mid;
    internal Layer? Light, Body, Strip, Dock, Rule, Menu;
    internal Sheet.OrbRoom? Flex;
    // The groups on the menu: who is playing, the pages, the tools and the corner. Each ends at a column and holds on to its point.
    internal int[] Ends = []; internal float[] Points = [];
    // Below this row of the menu only the stone and its light stand. They go with their tool, also under the corner.
    internal int Floor;
    // Who is playing reaches down to that row with the line of the level. Up to this column the menu is one piece.
    internal int Who;
    // A finished picture without parts, for a change that turns around on its way.
    internal Canvas? Whole;

    internal sealed record Layer(Canvas Image, Point At);
    internal Pose Rest => new()
    {
        W = W, H = H, Dpi = Dpi, Bar = Bar, Left = Points.Length > 0 ? Points[0] : 0, Right = Points.Length > 0 ? W - Points[2] : 0,
        Heart = (Heart - Nav) / Math.Max(1f, H - Nav - Bar), Foot = Foot > 0 ? (Foot - Nav) / Math.Max(1f, H - Nav - Bar) : float.NaN, Round = Round, Nav = Nav, Mid = Mid, Squeeze = 1
    };
    internal IEnumerable<Layer> Layers => new[] { Light, Body, Strip, Dock, Rule, Menu }.OfType<Layer>();
    public void Dispose() { foreach (var l in Layers) l.Image.Dispose(); Whole?.Dispose(); }

    // What stands on a ground, so that the ground can be laid under it again anywhere. Light that is added needs no cover.
    internal static Canvas Lift(Canvas full, Canvas ground)
    {
        Parallel.For(0, full.H, y =>
        {
            var f = full.Row(y); var g = ground.Row(y);
            for (int x = 0; x < f.Length; x++)
            {
                uint a = f[x] & 0xFFFFFF, b = g[x] & 0xFFFFFF;
                if (a == b) { f[x] = 0; continue; }
                int fr = (int)(a >> 16), fg = (int)(a >> 8 & 255), fb = (int)(a & 255), gr = (int)(b >> 16), gg = (int)(b >> 8 & 255), gb = (int)(b & 255);
                int cover = Math.Max(Need(fr, gr), Math.Max(Need(fg, gg), Need(fb, gb))), left = 255 - cover;
                f[x] = (uint)cover << 24 | (uint)Math.Max(0, fr - (gr * left + 127) / 255) << 16 | (uint)Math.Max(0, fg - (gg * left + 127) / 255) << 8 | (uint)Math.Max(0, fb - (gb * left + 127) / 255);
            }
        });
        return full;
        static int Need(int f, int g) => f >= g ? 0 : ((g - f) * 255 + g - 1) / g;
    }

    // The parts in a window of the given pose, from the back to the front. Columns and rows are cut to what the part may show.
    internal readonly record struct Part(Layer Of, float Left, float Top, float Right, float Bottom, float Kx, float Ky, float X, float Y);
    internal List<Part> Parts(in Pose pose)
    {
        var list = new List<Part>(14);
        float k = Near(pose.Dpi / Dpi), s = Near(k * pose.Squeeze), d = Bar > 0 ? Near(pose.Bar / Bar) : 1, w = pose.W, h = pose.H;
        float nav = pose.Nav, room = h - nav - pose.Bar, middle = w / 2, end = h - pose.Bar;
        float heart = nav + room * (float.IsNaN(pose.Heart) ? (Heart - Nav) / Math.Max(1f, H - Nav - Bar) : pose.Heart);
        float words = Foot <= 0 || float.IsNaN(pose.Foot) ? float.NaN : nav + room * pose.Foot;
        void Add(Layer? of, float left, float top, float right, float bottom, float kx, float ky, float x, float y, float from = 0, float to = float.MaxValue)
        {
            if (of == null) return;
            if (kx == 1) x = MathF.Round(x);
            if (ky == 1) y = MathF.Round(y);
            top = Math.Max(top, (from - y) / ky); if (to < float.MaxValue) bottom = Math.Min(bottom, (to - y) / ky);
            if (right > left && bottom > top) list.Add(new(of, left, top, right, bottom, kx, ky, x, y));
        }
        void All(Layer? of, float kx, float ky, float x, float y, float from = 0, float to = float.MaxValue) { if (of != null) Add(of, 0, 0, of.Image.W, of.Image.H, kx, ky, x, y, from, to); }
        float Across(int at, float by) => middle + (at - W / 2f) * by;
        if (Light is { } light) All(light, s, s, Across(light.At.X, s), heart + (light.At.Y - Heart) * s);
        if (Body is { } body)
        {
            float x = Across(body.At.X, s), y = heart + (body.At.Y - Heart) * s;
            if (float.IsNaN(words)) All(body, s, s, x, y, nav, end);
            else
            {
                float cut = Math.Clamp(Waist - body.At.Y, 0, body.Image.H);
                // The orb has a size of its own. Both pages show it equally large, so it grows instead of being swapped.
                float o = Round > 0 && pose.Round > 0 ? Near(pose.Round * pose.Squeeze / Round) : s;
                Add(body, 0, 0, body.Image.W, cut, o, o, Across(body.At.X, o), heart + (body.At.Y - Heart) * o, nav, end);
                Add(body, 0, cut, body.Image.W, body.Image.H, s, s, x, words + (body.At.Y - Foot) * s, nav, end);
            }
        }
        // The bar of a long page keeps to the right edge and is as high as the page.
        if (Strip is { } strip) All(strip, k, room / Math.Max(1f, H - Nav - Bar), w - (W - strip.At.X) * k, nav + (strip.At.Y - Nav) * room / Math.Max(1f, H - Nav - Bar), nav, end);
        if (Dock is { } dock) All(dock, d, d, Across(dock.At.X, d), h - (H - dock.At.Y) * d);
        if (Rule is { } rule) All(rule, k, k, Across(0, k), nav - Nav * k);
        if (Menu is { } menu && Ends.Length == 4)
        {
            // The names stand on their own line and the stone on the lower edge, however high the menu is.
            float line = pose.Mid - Mid * k, low = nav - Nav * k;
            float[] pins = [pose.Left, middle, w - pose.Right, w];
            for (int i = 0, begin = 0; i < 4; begin = Ends[i++]) 
            {
                if (i == 0) Add(menu, 0, 0, Who, Nav, k, k, pins[0] - Points[0] * k, line);
                Add(menu, i == 0 ? Who : begin, 0, Ends[i], Floor, k, k, pins[i] - Points[i] * k, line);
            }
            int split = Math.Max(Ends[0], Ends[1] - Nav * 2 / 3);
            Add(menu, Who, Floor, split, Nav, k, k, pins[1] - Points[1] * k, low);
            Add(menu, split, Floor, W, Nav, k, k, pins[2] - Points[2] * k, low);
        }
        return list;
        // Letters that almost have their own size keep it, so they stay sharp.
        static float Near(float scale) => Math.Abs(scale - 1) < .006f ? 1 : scale;
    }

    // The same picture made by the processor, for changes inside a window that keeps its size.
    internal void Render(Canvas into, in Pose pose)
    {
        int wide = Math.Min(into.W, (int)pose.W), high = Math.Min(into.H, (int)pose.H);
        if (Whole is { } whole)
        {
            for (int y = 0; y < high; y++) { var row = into.Row(y)[..wide]; row.Fill(0xFF000000); if (y < whole.H) whole.Row(y)[..Math.Min(wide, whole.W)].CopyTo(row); }
            return;
        }
        var parts = Parts(pose);
        Parallel.For(0, high, y =>
        {
            var row = into.Row(y)[..wide]; row.Fill(0xFF000000);
            foreach (var part in parts) Lay(row, y, part);
        });
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Lay(Span<uint> row, int y, in Part part)
    {
        var picture = part.Of.Image; float line = (y + .5f - part.Y) / part.Ky;
        if (line < part.Top || line >= part.Bottom) return;
        int from = Math.Max(0, (int)MathF.Ceiling(part.X + part.Left * part.Kx - .5f)), to = Math.Min(row.Length, (int)MathF.Ceiling(part.X + part.Right * part.Kx - .5f));
        if (to <= from) return;
        if (part.Kx == 1 && part.Ky == 1)
        {
            var src = picture.Row(Math.Clamp((int)line, 0, picture.H - 1)); int shift = (int)part.X;
            for (int x = from; x < to; x++) { uint s = src[x - shift]; if (s != 0) row[x] = Over(s, row[x]); }
            return;
        }
        int v = (int)MathF.Round((line - .5f) * 256), y0 = Math.Clamp(v >> 8, 0, picture.H - 1), y1 = Math.Min(y0 + 1, picture.H - 1); uint fy = v < 0 ? 0 : (uint)(v & 255);
        var a = picture.Row(y0); var b = picture.Row(y1); int last = picture.W - 1;
        double step = 256.0 / part.Kx, u = ((from + .5f - part.X) / part.Kx - .5f) * 256;
        for (int x = from; x < to; x++, u += step)
        {
            int at = (int)u, x0 = Math.Clamp(at >> 8, 0, last), x1 = Math.Min(x0 + 1, last); uint fx = at < 0 ? 0 : (uint)(at & 255);
            uint p = a[x0], q = a[x1], r = b[x0], t = b[x1];
            if ((p | q | r | t) == 0) continue;
            row[x] = Over(Mix(Mix(p, q, fx), Mix(r, t, fx), fy), row[x]);
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Mix(uint a, uint b, uint f) => f == 0 ? a :
        ((a & 0xFF00FF) * (256 - f) + (b & 0xFF00FF) * f >> 8 & 0xFF00FF) | ((a >> 8 & 0xFF00FF) * (256 - f) + (b >> 8 & 0xFF00FF) * f & 0xFF00FF00);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Over(uint s, uint d)
    {
        uint left = 255 - (s >> 24);
        if (left == 0) return s;
        uint rb = d & 0xFF00FF, g = d >> 8 & 0xFF;
        if (left != 255)
        {
            rb = rb * left + 0x800080; rb = rb + (rb >> 8 & 0xFF00FF) >> 8 & 0xFF00FF;
            g = g * left + 0x80; g = g + (g >> 8) >> 8;
        }
        uint r = Math.Min(255, (rb >> 16) + (s >> 16 & 255)), b = Math.Min(255, (rb & 255) + (s & 255)); g = Math.Min(255, g + (s >> 8 & 255));
        return 0xFF000000 | r << 16 | g << 8 | b;
    }
}

// Where the parts of the window stand at one moment.
internal struct Pose
{
    internal float W, H, Dpi, Bar, Left, Right, Heart, Foot, Round, Nav, Mid, Squeeze;
    internal static Pose Lerp(in Pose a, in Pose b, float t)
    {
        static float L(float a, float b, float t) => a + (b - a) * t;
        return new()
        {
            W = L(a.W, b.W, t), H = L(a.H, b.H, t), Dpi = L(a.Dpi, b.Dpi, t), Bar = L(a.Bar, b.Bar, t), Left = L(a.Left, b.Left, t), Right = L(a.Right, b.Right, t),
            Heart = L(a.Heart, b.Heart, t), Foot = L(a.Foot, b.Foot, t), Round = a.Round > 0 && b.Round > 0 ? L(a.Round, b.Round, t) : 0, Nav = L(a.Nav, b.Nav, t), Mid = L(a.Mid, b.Mid, t), Squeeze = L(a.Squeeze, b.Squeeze, t)
        };
    }
}
