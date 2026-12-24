using System.Drawing.Drawing2D;
using static Lens.Theme;

namespace Lens;

/// <summary>The orb and the metal letters of the card. They are not part of its picture, so they can move while the picture changes.</summary>
internal sealed record OrbCard(OrbShow Show, float From, PointF At, float R, string Word, int Px, PointF Ground, Color Ink, OrbCard? Old = null)
{
    internal const float Hit = PanelShow.Contact;
    internal static float Clamp(float ms, OrbShow show) => Math.Min(Math.Max(0, ms), show.Tail);
    /// <summary>The verdict as it stands when everything has come to rest.</summary>
    internal void Rest(Graphics g, float mid, float down = 0)
    {
        float end = float.IsInfinity(Show.Tail) ? 0 : Show.Tail;
        Lines(g, mid, down, 1);
        Show.Paint(g, end, mid, down, At);
        if (Word != "") Spell(g, mid, down, -1, 0);
    }
    /// <summary>The thin lines beside the orb grow out of it.</summary>
    internal void Lines(Graphics g, float mid, float down, float show)
    {
        if (show <= .01f) return;
        float u = R / 36f, near = R * Orb.Reach + 9 * u, far = near + 108 * u * show, y = At.Y + down;
        Orb.Smooth(g);
        for (int side = -1; side <= 1; side += 2)
        {
            float a = At.X + mid + side * near, b = At.X + mid + side * far;
            if (Math.Abs(b - a) < 3) continue;
            using var ink = new LinearGradientBrush(new PointF(a - side, y), new PointF(b + side, y), Color.FromArgb((int)(170 * show), Orb.Gilt.At(.66f)), Color.FromArgb(0, Orb.Gilt.At(.5f)));
            g.FillRectangle(ink, Math.Min(a, b), MathF.Round(y), Math.Abs(b - a), Math.Max(1, MathF.Round(u)));
        }
    }
    /// <summary>After is the time since the blow, or below zero for a finished word.</summary>
    internal void Spell(Graphics g, float mid, float down, float after, float gone, bool told = false)
    {
        var word = Orb.Cast(Word, Px, Ink); float left = Ground.X + mid - word.Width / 2, y = Ground.Y + down; int count = word.Letters.Length;
        Orb.Smooth(g);
        if (told) Orb.Print(g, word, left, y, i => Orb.Forged(after, i, count, Px, Show.Scene.Refuses || Show.Scene.Breaks, 1));
        else if (gone > 0) Orb.Print(g, word, left, y, _ => (1 - gone, 0, 0, 1));
        else Orb.Print(g, word, left, y);
    }
}

internal static partial class Orb
{
    /// <summary>After this time the last letter of any word has the color of its metal.</summary>
    internal const float Cools = 1400;
    /// <summary>Forged: a letter comes out of the smoke or is stamped, glows from the fire and cools down to its metal.</summary>
    internal static (float Show, float Heat, float Dy, float Scale) Forged(float after, int index, int count, int px, bool stamped, float size)
    {
        float step = Math.Min(34, 170f / Math.Max(1, count - 1)), t = after - 40 - step * index, seen = Math.Clamp(t / 105, 0, 1);
        if (seen <= 0) return (0, 0, 0, 1);
        seen = seen * seen * (3 - 2 * seen);
        float heat = MathF.Exp(-Math.Max(0, t - 95) / 190) * Math.Clamp(1.06f - t / 1100, 0, 1), land = t > 520 ? 0 : MathF.Exp(-t / 62f) * (1 - t / 520);
        return stamped ? (seen, heat, 0, size * (1 + .55f * land)) : (seen, heat, px * .30f * land, size * (1 - .16f * land));
    }
}
