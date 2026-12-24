namespace Lens;

/// <summary>
/// News told on a page the way the card tells it: the headline arrives letter by letter, its numbers turn like counters and
/// one light runs over the finished word. It only plays when something new has happened, never for walking around.
/// </summary>
internal sealed class Telling
{
    // The old headline has left before the first new letter can be seen, two verdicts are never read together.
    internal const float Clear = 110;
    const float Letter = 390, Spread = 130, Glint = 340;
    sealed record Layer(Pixels Ink, Pixels Shade, Point At);
    readonly record struct Piece(Rectangle Area, float At);
    readonly Layer? word;
    readonly List<Piece> letters = [];
    readonly Rectangle told;
    readonly Color tone;
    readonly float u;
    readonly List<(Layer On, PanelShow.Reel Reel, List<Rectangle> Signs, float At)> numbers = [];
    internal float Length { get; private set; }
    internal bool Any => letters.Count > 0 || numbers.Count > 0;

    // Takes the headline and the numbers out of the parts of the page. What it cannot cut stays an ordinary part.
    internal Telling(Canvas page, Canvas ground, List<Beat> parts, Point origin, Rectangle headline, Color ink, IReadOnlyList<(Rectangle Area, string Text, string Label, Font Face, Color Ink)> cells, float unit)
    {
        u = unit; tone = ink;
        Rectangle Placed(Rectangle r) => r with { X = r.X + origin.X, Y = r.Y + origin.Y };
        Layer Lift(Rectangle area)
        {
            var on = Pixels.From(page, area); var under = Pixels.From(ground, area);
            return new(on.Without(under), under.Without(on), area.Location);
        }
        var whole = new Rectangle(0, 0, page.W, page.H);
        if (!headline.IsEmpty)
        {
            var box = Placed(headline);
            int i = parts.FindIndex(p => p.Area.Contains(box.X + box.Width / 2, box.Y + box.Height / 2));
            // The headline has to be alone in its part and entirely on the picture.
            if (i >= 0 && whole.Contains(parts[i].Area) && parts[i].Area.Height <= box.Height * 3 / 2)
            {
                var layer = Lift(parts[i].Area);
                var all = new Rectangle(0, 0, layer.Ink.W, layer.Ink.H);
                var cut = PanelShow.Letters(all, PanelShow.Signs(layer.Ink, all));
                if (cut.Count > 1)
                {
                    float step = Math.Min(20, Spread / (cut.Count - 1));
                    for (int n = 0; n < cut.Count; n++) letters.Add(new(cut[n], Clear + step * n));
                    word = layer; told = Rectangle.FromLTRB(cut[0].X, 0, cut[^1].Right, layer.Ink.H);
                    Length = Math.Max(letters[^1].At + Letter, GlintAt + Glint);
                    parts.RemoveAt(i);
                }
            }
        }
        for (int n = 0; n < cells.Count; n++)
        {
            var box = Placed(cells[n].Area);
            int i = parts.FindIndex(p => p.Area.Contains(box.X + box.Width / 2, box.Y + box.Height / 2));
            if (i < 0 || !whole.Contains(parts[i].Area)) continue;
            var part = parts[i];
            var top = Rectangle.FromLTRB(Math.Max(part.Area.X, box.X), box.Y, Math.Min(part.Area.Right, box.Right), Math.Min(part.Area.Bottom, box.Bottom));
            if (top.Width != box.Width || top.Height != box.Height) continue;
            var layer = Lift(top);
            var (strip, cell) = Pixels.Digits(cells[n].Face, box.Height, cells[n].Ink);
            float at = Math.Max(Clear, part.Delay) + 20;
            if (PanelShow.Roll(layer.Ink, new(0, 0, top.Width, top.Height), cells[n].Text, strip, cell, at, .72f) is not { } roll) continue;
            numbers.Add((layer, roll.Reel, roll.Others, at));
            Length = Math.Max(Length, roll.Reel.Digits.Max(d => d.At + d.Long));
            // The label below the number stays an ordinary part.
            parts[i] = part with { Area = Rectangle.FromLTRB(part.Area.X, top.Bottom, part.Area.Right, part.Area.Bottom) };
        }
    }
    const float GlintAt = Clear + 175;

    // Compiles all of it on a small picture nobody sees.
    internal static void Warm()
    {
        using var ground = new Canvas(140, 90); using var page = new Canvas(140, 90); using var frame = new Canvas(140, 90);
        using var face = new Font("Segoe UI", 14, GraphicsUnit.Pixel);
        for (int y = 0; y < 90; y++) { ground.Row(y).Fill(0xFF000000); page.Row(y).Fill(0xFF000000); }
        using (var g = Graphics.FromImage(page.Image))
        {
            for (int i = 0; i < 6; i++) g.FillRectangle(Brushes.White, 20 + i * 14, 8, 8, 24);
            Theme.Draw(g, "25", face, new(20, 50, 100, 20), Color.White, false, true);
        }
        var told = new Telling(page, ground, [new(new(0, 0, 140, 40), 0, 0, 0), new(new(0, 40, 140, 50), 0, 0, 0)], Point.Empty, new(10, 2, 120, 36), Color.White,
            [(new(20, 50, 100, 20), "25", "", face, Color.White)], 1);
        for (float ms = 0; ms < told.Length; ms += 30) told.Draw(frame, ms);
    }

    internal void Draw(Canvas frame, float ms)
    {
        if (word is { } on)
        {
            foreach (var one in letters)
            {
                float t = (ms - one.At) / Letter;
                if (t <= 0) continue;
                if (t >= 1) { PanelShow.Put(frame, on.Ink, on.Shade, one.Area, on.At.X, on.At.Y, 1, frame.W, frame.H); continue; }
                float way = PanelShow.Lively(t), size = .7f + .3f * way, alpha = PanelShow.Smooth((ms - one.At) / 150), dy = on.At.Y + 20 * u * (1 - way);
                if (Math.Abs(size - 1) < .004f) PanelShow.Put(frame, on.Ink, on.Shade, one.Area, on.At.X, dy, alpha, frame.W, frame.H);
                else PanelShow.Stretch(frame, on.Ink, one.Area, on.At.X, dy, size, alpha, frame.W, frame.H);
            }
            PanelShow.Shine(frame, on.Ink, told, tone, (ms - GlintAt) / Glint, u, frame.W, frame.H, on.At.X, on.At.Y);
        }
        foreach (var (layer, reel, rest, at) in numbers)
        {
            foreach (var sign in rest) PanelShow.Put(frame, layer.Ink, layer.Shade, sign, layer.At.X, layer.At.Y, PanelShow.Smooth((ms - at) / 130), frame.W, frame.H);
            PanelShow.Turn(frame, layer.Ink, layer.Shade, reel, ms, u, frame.W, frame.H, layer.At.X, layer.At.Y);
        }
    }
}
