using System.Numerics;
using System.Runtime.CompilerServices;
namespace Lens;

// What two pictures of the same page have in common. Nobody looks at a page that is thrown away and dealt out again because of one
// line: the lines that stay, stay, and the others make room for the new one.
internal sealed partial class TransitionStage
{
    // Bars whose pill glides by itself. The pictures leave them free, so the real bar is seen all the time.
    Rectangle[] holes = [];
    internal IReadOnlyList<Rectangle> Holes => holes;
    internal void Free(params Rectangle[] open)
    {
        if (holes.SequenceEqual(open)) return;
        holes = open; var was = Region;
        if (open.Length == 0) Region = null;
        else { var shape = new Region(new Rectangle(0, 0, 8192, 8192)); foreach (var h in open) shape.Exclude(h); Region = shape; }
        was?.Dispose();
    }

    /// <summary>Sorts the parts of the new page against the picture on screen. Nothing comes back when both are the same.</summary>
    internal List<Beat>? Settle(List<Beat> parts, IReadOnlyList<(int Top, int Bottom)> olds, Canvas next, Canvas empty, Canvas? before)
    {
        if ((bare ?? frame) is not { } last || last.W != next.W || last.H != next.H) return parts;
        bool same = true, glide = before != null; before ??= empty;
        for (int y = 0; same && y < next.H; y++) same = Same(last, next, y, 0, next.W);
        if (same) return null;
        // The strip of the scroll bar is not part of the lines.
        int wide = parts.Where(b => !b.Still).Select(b => b.Area.Right).DefaultIfEmpty(next.W).Max();
        if (glide) { parts = Split(parts, next, empty); olds = Split([.. olds.Select(o => new Beat(new(0, o.Top, wide, o.Bottom - o.Top), 0, 0, 0))], last, before).ConvertAll(b => (b.Area.Top, b.Area.Bottom)); }
        var made = new List<Beat>();
        var fresh = new List<(List<Beat> Row, Rectangle Area, int Top, int High)>();
        var was = !glide ? [] : olds.Select(o => Shape(last, before, o.Top, o.Bottom, 0, wide)).OfType<(int Top, int High)>().Where(o => o.High > 6).Distinct().ToList();
        var gone = new List<Rectangle>();
        foreach (var row in parts.GroupBy(b => (b.Area.Y, b.Area.Height, b.Still)))
        {
            var area = row.Select(b => b.Area).Aggregate(Rectangle.Union); area.Intersect(new(0, 0, next.W, next.H));
            if (row.Key.Still || area.Width <= 0 || area.Height <= 0) { made.AddRange(row); continue; }
            bool rests = true;
            for (int y = area.Y; rests && y < area.Bottom; y++) rests = Same(last, next, y, area.X, area.Right);
            if (rests) { made.Add(new(area, 0, 0, 0, 1, true)); continue; }
            if (!glide || Shape(next, empty, area.Y, area.Bottom, area.X, area.Right) is not { } now) { fresh.Add(([.. row], area, area.Y, 0)); continue; }
            (int Top, int High)? from = null;
            foreach (var old in was)
            {
                if (now.High <= 6 || old.Top == now.Top || from is { } known && Math.Abs(known.Top - now.Top) <= Math.Abs(old.Top - now.Top)) continue;
                // A line at the lower edge of the window may only be seen in part.
                if (old.High != now.High && old.Top + old.High < last.H - 1 && now.Top + now.High < next.H - 1) continue;
                if (Alike(last, old.Top, next, now.Top, before, empty, Math.Min(old.High, now.High), area.X, area.Right)) from = old;
            }
            if (from is not { } at) { fresh.Add(([.. row], area, now.Top, now.High)); continue; }
            was.Remove(at); gone.Add(new(area.X, at.Top, area.Width, now.High));
            made.Add(new(area, 0, 0, at.Top - now.Top, 1, false, true));
        }
        // Lines that say something new travel with their neighbours, and so does what is left of the old page.
        int carried = made.Where(b => b.Glide).GroupBy(b => b.Dy).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? 0;
        sink = -carried;
        float start = carried != 0 ? 60 : 30; int step = 0;
        foreach (var (row, area, top, high) in fresh)
        {
            // Something else in the same place with the same size only changes over.
            int twin = !glide || high == 0 ? -1 : was.FindIndex(o => Math.Abs(o.Top - carried - top) < 9 && Math.Abs(o.High - high) < 9);
            if (twin >= 0)
            {
                was.RemoveAt(twin);
                made.Add(carried != 0 ? new(area, 0, 0, carried) : new(area, 0, 0, 0, 1, true));
                continue;
            }
            // New parts follow each other from the first one that is new, not from the top of the page.
            float at = start + Math.Min(step++ * 26, 130), left = row.Min(b => b.Delay);
            // What opens below lines that go up comes up behind them.
            bool behind = carried > 0 && made.Any(b => b.Glide && b.Area.Y < area.Y);
            foreach (var b in row) made.Add(b with { Delay = at + Math.Min(b.Delay - left, 60), Dy = behind ? carried : b.Dy });
        }
        // What glides is no longer part of the old picture, it would be seen twice.
        foreach (var from in gone) for (int y = Math.Max(0, from.Y); y < Math.Min(last.H, from.Bottom); y++) before.Row(y)[from.X..from.Right].CopyTo(last.Row(y)[from.X..from.Right]);
        return [.. made.OrderBy(b => b.Glide)];
    }
    // How far the rest of the old page goes along with the lines that glide.
    int sink;
    bool Same(Canvas a, Canvas b, int y, int from, int to)
    {
        foreach (var h in holes) if (y >= h.Top && y < h.Bottom && h.Right > from && h.Left < to)
            return Equal(a.Row(y)[from..Math.Max(from, h.Left)], b.Row(y)[from..Math.Max(from, h.Left)]) && Equal(a.Row(y)[Math.Min(to, h.Right)..to], b.Row(y)[Math.Min(to, h.Right)..to]);
        return Equal(a.Row(y)[from..to], b.Row(y)[from..to]);
    }
    // Windows leaves the fourth byte of a pixel empty where it writes letters. It is no part of the colour.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static bool Equal(ReadOnlySpan<uint> a, ReadOnlySpan<uint> b)
    {
        int x = 0, wide = Vector<uint>.Count; var colour = new Vector<uint>(0xFFFFFF);
        for (; x <= a.Length - wide; x += wide) if (((new Vector<uint>(a[x..]) ^ new Vector<uint>(b[x..])) & colour) != Vector<uint>.Zero) return false;
        for (; x < a.Length; x++) if (((a[x] ^ b[x]) & 0xFFFFFF) != 0) return false;
        return true;
    }
    // A part ends where the page is empty for a moment, so a card or a line of text is one part of its own.
    static List<Beat> Split(List<Beat> parts, Canvas page, Canvas empty)
    {
        var made = new List<Beat>();
        foreach (var part in parts)
        {
            var area = Rectangle.Intersect(part.Area, new(0, 0, page.W, page.H)); int top = area.Top, bare = 0; bool any = false; float delay = part.Delay;
            if (part.Still) { made.Add(part); continue; }
            for (int y = area.Top; y < area.Bottom; y++)
            {
                if (Bare(page.Row(y)[area.X..area.Right], empty.Row(y)[area.X..area.Right])) { bare++; continue; }
                if (any && bare > 3) { made.Add(part with { Area = Rectangle.FromLTRB(area.X, top, area.Right, y - bare / 2), Delay = delay }); top = y - bare / 2; delay = Math.Min(delay + 26, 220); }
                any = true; bare = 0;
            }
            if (area.Bottom > top) made.Add(part with { Area = Rectangle.FromLTRB(area.X, top, area.Right, area.Bottom), Delay = delay });
        }
        return made;
    }
    // The rows of a part on which something stands.
    static (int Top, int High)? Shape(Canvas page, Canvas empty, int top, int bottom, int from, int to)
    {
        top = Math.Max(0, top); bottom = Math.Min(page.H, bottom);
        while (top < bottom && Bare(page.Row(top)[from..to], empty.Row(top)[from..to])) top++;
        while (bottom > top && Bare(page.Row(bottom - 1)[from..to], empty.Row(bottom - 1)[from..to])) bottom--;
        return bottom > top ? (top, bottom - top) : null;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static bool Bare(ReadOnlySpan<uint> row, ReadOnlySpan<uint> empty)
    {
        if (Equal(row, empty)) return true;
        for (int x = 0; x < row.Length; x++) if (row[x] != empty[x] && Apart(row[x], empty[x], 0, 0) > 5) return false;
        return true;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Apart(uint a, uint b, uint underA, uint underB)
    {
        int Part(int s) => Math.Abs((int)(a >> s & 255) - (int)(underA >> s & 255) - (int)(b >> s & 255) + (int)(underB >> s & 255));
        return Math.Max(Part(0), Math.Max(Part(8), Part(16)));
    }
    // The same line at another height or on another page stands in another light. A full letter keeps its colour, bare ground takes the new
    // light, and an edge lies between the two.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool Close(uint a, uint b, uint under, uint now)
    {
        if (((a ^ b) & 0xFFFFFF) == 0) return true;
        for (int s = 0; s < 24; s += 8)
        {
            int d = (int)(b >> s & 255) - (int)(a >> s & 255), light = (int)(now >> s & 255) - (int)(under >> s & 255);
            if (d < Math.Min(0, light) - 12 || d > Math.Max(0, light) + 12) return false;
        }
        return true;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static bool Alike(Canvas a, int ay, Canvas b, int by, Canvas under, Canvas empty, int high, int from, int to)
    {
        int off = 0, most = high * (to - from) / 300;
        for (int i = 0; i < high; i++)
        {
            var p = a.Row(ay + i)[from..to]; var q = b.Row(by + i)[from..to]; var u = under.Row(ay + i)[from..to]; var v = empty.Row(by + i)[from..to];
            for (int x = 0; x < p.Length; x++) if (!Close(p[x], q[x], u[x], v[x]) && ++off > most) return false;
        }
        return true;
    }
}
