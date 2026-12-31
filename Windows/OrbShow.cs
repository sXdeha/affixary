using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Lens.Theme;

namespace Lens;

/// <summary>What the orb holds: a verdict, the picture of a slot or the logo. The ink is the color of its smoke.</summary>
internal readonly record struct OrbScene(string Word, int Cue, Color Ink, string Slot = "", bool Waiting = false)
{
    // Worth wearing or buying: embers rise. Taken apart: splinters fly. Turned down: the glass cracks for a moment.
    internal bool Rises => Cue is 1 or 5 or 10 or 11 or 24 or 26;
    internal bool Breaks => Cue is 6 or 7;
    internal bool Refuses => Cue is 2 or 3 or 9 or 12 or 17 or 18 or 21;
    internal bool Same(OrbScene other) => Word == other.Word && Slot == other.Slot && Ink == other.Ink && Cue == other.Cue;
}
internal readonly record struct OrbPlace(float X, float Y, float R);

/// <summary>
/// One movement of the orb, from any state into the next. Every value comes from the time alone, so the stage of a page
/// change, the orb on the page and the card can hand it over to each other in the middle of it without a jump.
/// </summary>
internal sealed class OrbShow
{
    internal enum Act { Rest, Move, Tell, Appear, Leave, Stir }
    /// <summary>The blow: the sound, the flash and the new color start here.</summary>
    internal const float Contact = 200;
    internal readonly record struct State(OrbScene Scene, OrbPlace Place, double Time, float Swirl, Orb.Ramp Smoke, float Content);

    readonly Act act;
    readonly State? was;
    internal readonly OrbScene Scene;
    readonly OrbPlace to;
    readonly Orb.Ramp smoke, old;
    readonly float hit, force;
    readonly double begin;
    readonly bool skull, ringed;

    internal OrbShow(Act act, OrbScene scene, OrbPlace place, State? from = null, float contact = Contact, bool skull = true, float force = 1, bool ringed = true)
    {
        this.act = act; Scene = act == Act.Leave ? from!.Value.Scene : scene; to = act == Act.Leave ? from!.Value.Place : place; was = from; hit = contact; this.skull = skull; this.force = force; this.ringed = ringed;
        smoke = Orb.Smoke(Scene.Ink); old = from?.Smoke ?? smoke; begin = from?.Time ?? 3;
    }

    /// <summary>The same movement at another place. An orb on a page does not know where in the window it stands.</summary>
    internal OrbShow At(OrbPlace place) => new(act, Scene, place, was is { } w ? w with { Place = place } : null, hit, skull, force, ringed);

    /// <summary>How long it needs the room around the orb, and how long the smoke takes to come to rest after that.</summary>
    internal float Length => act switch { Act.Tell => hit + 820, Act.Move => 440, Act.Appear => 420, Act.Leave => 180, _ => 0 };
    internal float Tail => Scene.Waiting && act != Act.Leave ? float.PositiveInfinity : act switch { Act.Tell => hit + 2500, Act.Move or Act.Appear => 1500, Act.Stir => 1700, Act.Leave => 180, _ => 0 };

    static float Ease(float t) => FluidSpring.Ease(Math.Clamp(t, 0, 1));
    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    static float Die(float t, float long_) => t < 0 ? 0 : MathF.Exp(-t / long_);

    float Left(float ms) => float.IsInfinity(Tail) ? 1 : Tail <= 0 ? 0 : Math.Clamp(1 - ms / Tail, 0, 1);
    double Time(float ms)
    {
        if (Scene.Waiting && act != Act.Leave) return begin + ms * .0031;
        float p = 1 - Left(ms), way = act switch { Act.Tell => 5.4f, Act.Move or Act.Appear => 2.4f, Act.Stir => 2.6f * force, Act.Leave => .3f, _ => 0 };
        return begin + way * (1 - (1 - p) * (1 - p) * (1 - p));
    }
    float Swirl(float ms)
    {
        float first = was?.Swirl ?? 0;
        if (Scene.Waiting && act != Act.Leave) return first * Die(ms, 420) + 1.9f * MathF.Sin(ms / 1150) * Smooth(ms / 900);
        float left = Left(ms), p = 1 - left;
        if (act == Act.Tell)
        {
            // The smoke is wound up faster and faster. In the flash it lets go and runs on the same way round.
            if (ms < hit) { float t = ms / hit; return first - (4.4f + first) * t * t; }
            return (4.6f * Die(ms - hit, 150) + 2.5f * Die(ms - hit, 720)) * left;
        }
        float bump = 6.75f * p * left * left;
        return first * left * left * left + bump * act switch { Act.Move => 1.5f, Act.Appear => 1.9f, Act.Stir => 2.1f * force, _ => 0 };
    }
    float Mix(float ms) => act switch { Act.Tell => Smooth((ms - hit + 24) / 340), Act.Move or Act.Appear or Act.Stir => ReferenceEquals(old, smoke) ? 1 : Smooth((ms - 30) / 420), Act.Leave => 1, _ => 1 };
    // The logo grows hot under a touch and breathes with the embers while the app waits for an answer.
    float Warmth(float ms) => act == Act.Stir ? Math.Min(1, .42f * force) * Smooth(ms / 160) * Die(Math.Max(0, ms - 160), 420) * Smooth(Left(ms) * 3)
        : Scene.Waiting && act != Act.Leave ? (.20f + .16f * MathF.Sin(ms / 830)) * Smooth(ms / 600) : 0;
    float Flash(float ms) => act switch
    {
        Act.Tell => ms < hit ? .34f * MathF.Pow(ms / hit, 3) : 1.25f * Die(ms - hit, 115),
        Act.Stir when force > 1.2f => .55f * Smooth(ms / 50) * Die(ms, 210),
        _ => 0
    } + (Scene.Waiting && act != Act.Leave ? (.10f + .09f * MathF.Sin(ms / 520)) * Smooth(ms / 500) : 0);
    float Energy(float ms) => 1 + (Scene.Waiting && act != Act.Leave ? (.22f + .16f * MathF.Sin(ms / 830)) * Smooth(ms / 600) : 0) +
        act switch { Act.Tell => ms < hit ? .5f * Smooth(ms / hit) : .5f * Die(ms - hit, 520) * Left(ms), Act.Stir => .35f * force * 6.75f * (1 - Left(ms)) * Left(ms) * Left(ms), _ => 0 };
    OrbPlace Place(float ms)
    {
        if (was is not { } from || act is Act.Rest or Act.Stir or Act.Leave or Act.Appear) return to;
        float t = Ease(ms / (act == Act.Tell ? hit + 130 : 420));
        return new(from.Place.X + (to.X - from.Place.X) * t, from.Place.Y + (to.Y - from.Place.Y) * t, from.Place.R + (to.R - from.Place.R) * t);
    }
    float Alpha(float ms) => act switch { Act.Appear => Smooth(ms / 240), Act.Tell when was == null => Smooth(ms / 150), Act.Leave => 1 - Smooth(ms / 150), _ => 1 };
    float Size(float ms) => act switch
    {
        Act.Appear => .86f + .14f * Ease(ms / 420),
        Act.Leave => 1 - .05f * Smooth(ms / 180),
        Act.Tell => (was == null ? .88f + .12f * Ease(ms / hit) : 1) * (ms < hit ? 1 - .04f * Smooth(ms / hit) : 1 + (.075f * MathF.Sin((ms - hit) / 44) - .04f * MathF.Cos((ms - hit) / 44)) * Die(ms - hit, 120)),
        Act.Stir when force > 1.2f => 1 - .035f * MathF.Sin(Math.Min(ms, 420) / 420 * MathF.PI * 2) * Die(ms, 220),
        _ => 1
    };
    bool Keeps => was is { } w && w.Scene.Same(Scene) && act != Act.Tell;
    // The item that was waited for is already in the glass. Only its metal takes the color of the verdict.
    bool Held => act == Act.Tell && was is { } w && w.Content > .9f && Scene.Slot != "" && Scene.Word == "" && w.Scene.Word == "" && w.Scene.Slot == Scene.Slot;
    // The old content is gone before the new one can be seen.
    // An orb that is only stirred shows its content at once, so nothing of another one may stay. The compact window takes its picture then.
    float Goes(float ms) => act != Act.Stir && was is { } from && !Keeps ? Held ? ms < hit ? from.Content : 0 : from.Content * (1 - Smooth(ms / Math.Min(112, hit * .56f))) : 0;
    float Falls(float after) => Held ? after < 0 ? 0 : 1 : Smooth((after + hit * .42f) / (hit * .34f));
    #if VERIFY_UI
    internal (float Old, float New) TestShown(float ms) => (act == Act.Leave ? 0 : Goes(ms), act switch { Act.Tell => Scene.Word != "" ? Orb.Forged(ms - hit, 0, 5, 50, false, 1).Show : Falls(ms - hit), Act.Move or Act.Appear when !Keeps => Smooth((ms - 108) / 200), _ => 1 });
    internal bool TestHeld => Held;
    #endif

    internal State At(float ms) => new(Scene, Place(ms), Time(ms), Swirl(ms), Mix(ms) > .5f ? smoke : old, act switch { Act.Tell => Held ? 1 : Smooth((ms - hit) / 200), Act.Appear or Act.Move when !Keeps => Smooth((ms - 90) / 200), Act.Leave => 0, _ => 1 });
    internal bool Leaves => act == Act.Leave;
    internal bool Tells => act == Act.Tell;

    // ---- Painting --------------------------------------------------------------------------------------------------

    /// <summary>Draws the orb. Outside a stage the center is given and the space around the ring stays free.</summary>
    internal void Paint(Graphics g, float ms, float dx, float dy, PointF? center = null, float ceiling = float.NegativeInfinity)
    {
        // An orb may wait for the old page to go.
        if (act == Act.Appear) ms = Math.Max(0, ms);
        float alpha = Alpha(ms);
        if (alpha <= .004f || to.R < 5) return;
        var state = g.Save(); Orb.Smooth(g); g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        var place = Place(ms); if (center is { } fixedAt) place = to with { X = fixedAt.X, Y = fixedAt.Y };
        float cx = place.X + dx, cy = place.Y + dy, grown = place.R / to.R, size = grown * Size(ms), u = Math.Max(.6f, to.R / 96f), after = ms - hit;
        int r = (int)MathF.Round(to.R);
        bool room = center == null, tell = act == Act.Tell;
        // A refused item makes the ring tremble.
        float shake = tell && Scene.Refuses ? 4.2f * u * Die(after, 95) * MathF.Sin(after / 15) : 0;

        // On the card the wave belongs to the ground, so the buttons above it show it too.
        if (tell && room && after > 0 && float.IsNegativeInfinity(ceiling)) Aura(g, cx, cy, to.R, after);
        var glass = Orb.Of(r);
        glass.Render(new(Time(ms), Swirl(ms), old, smoke, Mix(ms), Flash(ms), Energy(ms)));
        Orb.Lay(g, glass.Image, cx - glass.N / 2f, cy - glass.N / 2f, alpha, size);
        Inside(g, ms, cx, cy, size, alpha);
        if (tell && after > 0 && (Scene.Refuses || Scene.Breaks)) Cracks(g, cx, cy, to.R * size, after);
        if (ringed)
        {
            var ring = Orb.Hoop(r, Math.Max(.7f, r / 96f), skull && r > 44);
            Orb.Lay(g, ring, cx - ring.Width / 2f + shake, cy - ring.Height / 2f, alpha, grown * (act is Act.Appear or Act.Leave ? Size(ms) : 1));
        }
        if (Scene.Waiting && act != Act.Leave) Comets(g, ms, cx, cy, place.R, alpha);
        if (tell && after > -40) Glints(g, cx + shake, cy, to.R, after);
        if (tell && room && after > 0) Sparks(g, cx, cy, to.R, after, u, ceiling);
        g.Restore(state);
    }

    void Inside(Graphics g, float ms, float cx, float cy, float size, float alpha)
    {
        if (act != Act.Leave && Goes(ms) is > .01f and var goes) Content(g, was!.Value.Scene, cx, cy, to.R, size * (1 - .06f * (1 - goes)), goes * alpha, -1);
        Content(g, Scene, cx, cy, to.R, size, act switch
        {
            Act.Tell => 1,
            Act.Move or Act.Appear when !Keeps => Smooth((ms - 108) / 200),
            Act.Leave => alpha * was!.Value.Content,
            _ => alpha
        }, act == Act.Tell ? ms - hit : -1, Warmth(ms));
    }
    void Content(Graphics g, OrbScene s, float cx, float cy, float r, float size, float show, float after, float warm = 0)
    {
        bool tell = act == Act.Tell && after != -1;
        if (show <= .004f) return;
        if (s.Word != "") { Letters(g, s, cx, cy, r, size, show, after, tell); return; }
        float dy = 0, turn = 0, part = 0, seen = show, grow = size;
        if (tell)
        {
            // A new item falls into the glass and lands with the blow.
            float fall = hit * .42f, into = Held ? 1 : Math.Clamp((after + fall) / fall, 0, 1), ring = Die(after, 95);
            seen = Falls(after);
            if (s.Breaks) { part = after < 0 ? 0 : 1 - MathF.Exp(-after / 300) * MathF.Cos(after / 120); part = Math.Clamp(part, 0, 1) * .62f; grow *= 1 + .05f * ring; turn = after < 0 ? 0 : 9 * ring * MathF.Sin(after / 22); }
            else if (s.Refuses) { grow *= after < 0 ? 1.4f - .4f * into * into : 1 - .06f * ring * MathF.Cos(after / 30); }
            else { dy = after < 0 ? -r * .85f * (1 - into * into) : r * .055f * ring * MathF.Sin(after / 30); grow *= after < 0 ? 1 : 1 + .11f * ring * MathF.Cos(after / 34); }
            if (seen <= .004f) return;
        }
        else if (s.Breaks) part = .62f;
        var image = Orb.Emblem(s, r);
        if (part > .01f) { Orb.Split(g, image, cx, cy + dy, grow, seen, part * r * .13f, 7 * part, turn); return; }
        Orb.Lay(g, image, cx - image.Width / 2f, cy - image.Height / 2f + dy, seen, grow);
        if (warm > .01f && s.Slot == "" && s.Cue == 0) Orb.Lay(g, Orb.Glowing(image), cx - image.Width / 2f, cy - image.Height / 2f, seen * warm, grow);
        if (tell && after > 0) { float hot = .85f * Die(after, 190); if (hot > .02f) Orb.Lay(g, Orb.Glowing(image), cx - image.Width / 2f, cy - image.Height / 2f + dy, seen * hot, grow); }
    }
    static void Letters(Graphics g, OrbScene s, float cx, float cy, float r, float size, float show, float after, bool tell)
    {
        var (lines, px) = Orb.Lines(s.Word, r);
        float high = px * .90f, first = cy - high * (lines.Length - 1) / 2 + px * .305f; int count = lines.Sum(l => l.Length), n = 0;
        for (int k = 0; k < lines.Length; k++)
        {
            var word = Orb.Cast(lines[k], px, s.Ink); int from = n; n += word.Letters.Length;
            float left = cx - word.Width / 2, ground = first + k * high;
            if (!tell) { Orb.Print(g, word, left, ground, show >= .996f && size == 1 ? null : _ => (show, 0, 0, size)); continue; }
            Orb.Print(g, word, left, ground, i => Orb.Forged(after, from + i, count, px, s.Refuses || s.Breaks, size));
        }
    }

    internal void Wave(Graphics g, float ms, float dx, float dy) { if (act != Act.Tell || ms <= hit) return; var state = g.Save(); Orb.Smooth(g); Aura(g, to.X + dx, to.Y + dy, to.R, ms - hit); g.Restore(state); }
    void Aura(Graphics g, float cx, float cy, float r, float after)
    {
        float t = after / 620;
        if (t >= 1) return;
        float light = MathF.Pow(1 - t, 2.2f);
        Orb.Light(g, cx, cy, r * (1.7f + .5f * t), r * (1.6f + .4f * t), Scene.Ink, 118 * light);
        for (int i = 0; i < 2; i++)
        {
            float w = (after - i * 95) / 560;
            if (w is <= 0 or >= 1) continue;
            float reach = r * (1.10f + (i == 0 ? 1.15f : .72f) * Ease(w * .82f)), a = MathF.Pow(1 - w, 1.7f) * (i == 0 ? 1 : .6f);
            Orb.Circle(g, cx, cy, reach, r * .10f * (1 - .5f * w), Color.FromArgb((int)(46 * a), Scene.Ink));
            Orb.Circle(g, cx, cy, reach, Math.Max(1, r * .012f), Color.FromArgb((int)(190 * a), Obsidian.Mix(Scene.Ink, Color.White, .45f)));
        }
    }
    // The four points of the ring catch the flash one after another.
    static void Glints(Graphics g, float cx, float cy, float r, float after)
    {
        for (int i = 0; i < 4; i++)
        {
            float t = (after - i * 38) / 460;
            if (t is <= 0 or >= 1) continue;
            var (sin, cos) = MathF.SinCos((i - 1) * MathF.PI / 2); float light = MathF.Sin(MathF.PI * MathF.Pow(t, .55f)), x = cx + cos * r * 1.10f, y = cy + sin * r * 1.10f;
            Orb.Star(g, x, y, r * (.10f + .16f * light), Orb.Gilt.At(.92f), light);
        }
    }
    static void Comets(Graphics g, float ms, float cx, float cy, float r, float alpha)
    {
        float show = alpha * Smooth(ms / 500);
        for (int k = 0; k < 2; k++)
        {
            float head = ms / 620 + k * MathF.PI + .35f * MathF.Sin(ms / 900);
            for (int i = 0; i < 13; i++)
            {
                float a = head - i * .085f, fade = 1 - i / 13f; var (sin, cos) = MathF.SinCos(a);
                Orb.Dot(g, cx + cos * r * 1.05f, cy + sin * r * 1.05f, r * (.055f - .0032f * i), Obsidian.Mix(Gold, Color.White, .5f * fade * fade), show * fade * fade * .95f);
            }
        }
    }
    // Lightning in the glass where the blow fell. It heals from its ends.
    void Cracks(Graphics g, float cx, float cy, float r, float after)
    {
        float t = after / 430;
        if (t >= 1) return;
        float grow = Math.Min(1, after / 55), light = MathF.Pow(1 - t, 1.4f);
        var hot = Obsidian.Mix(Scene.Ink, Color.White, .72f);
        using var wide = new Pen(Color.FromArgb((int)(74 * light), Scene.Ink), r * .055f) { LineJoin = LineJoin.Bevel };
        using var thin = new Pen(Color.FromArgb((int)(235 * light), hot), Math.Max(1, r * .013f)) { LineJoin = LineJoin.Miter };
        var roll = new Random(Scene.Cue * 31 + 5);
        for (int k = 0; k < 7; k++)
        {
            float a = k * MathF.Tau / 7 + (float)roll.NextDouble() * .5f, reach = r * (.62f + .34f * (float)roll.NextDouble()) * grow;
            var at = new List<PointF> { new(cx, cy) };
            for (int i = 1; i <= 5; i++) { a += ((float)roll.NextDouble() - .5f) * .75f; float far = reach * i / 5; at.Add(new(cx + MathF.Cos(a) * far, cy + MathF.Sin(a) * far)); }
            PointF[] line = [.. at.Skip(t > .5f ? 1 : 0).Take(t > .75f ? 3 : 6)];
            if (line.Length < 2) continue;
            g.DrawLines(wide, line); g.DrawLines(thin, line);
        }
    }
    void Sparks(Graphics g, float cx, float cy, float r, float after, float u, float ceiling)
    {
        var roll = new Random(Scene.Cue * 97 + 11);
        int count = Scene.Rises ? 34 : Scene.Breaks ? 26 : Scene.Refuses ? 16 : 12;
        for (int i = 0; i < count; i++)
        {
            float a = (float)roll.NextDouble() * MathF.Tau, speed = .5f + (float)roll.NextDouble(), wait = (float)roll.NextDouble() * (Scene.Rises ? 170 : 40), life = 380 + 360 * (float)roll.NextDouble(), size = .6f + (float)roll.NextDouble();
            float t = (after - wait) / life;
            if (t is <= 0 or >= 1) continue;
            float far = r * 1.04f + r * .85f * speed * (1 - MathF.Exp(-3.2f * t)), x = cx + MathF.Cos(a) * far, y = cy + MathF.Sin(a) * far;
            float light = MathF.Pow(1 - t, 1.3f);
            // They fade before they reach the buttons in the upper edge of the card.
            if (!float.IsNegativeInfinity(ceiling) && Math.Abs(x - cx) > r * .9f) light *= Smooth((y - ceiling) / (12 * u));
            if (Scene.Rises) { y -= r * .95f * t * t * speed; x += r * .06f * MathF.Sin(a * 7 + t * 9); }
            else if (Scene.Breaks) y += r * 1.0f * t * t;
            var ink = Obsidian.Mix(Obsidian.Mix(Scene.Ink, Orb.Hot.At(.86f), Scene.Rises ? .35f : .55f), Color.White, MathF.Pow(1 - t, 5));
            if (Scene.Breaks && i % 2 == 0) { Orb.Splinter(g, x, y, (2.2f + 3.2f * size) * u, a * 5 + t * 9 * speed, Obsidian.Mix(ink, Color.Black, .15f), light); continue; }
            Orb.Dot(g, x, y, (2.1f + 2.3f * size) * u * (1 - .35f * t), ink, light);
        }
    }
}

internal static partial class Orb
{
    // The tables of the glass take a few megabytes for each size, so only the last ones used are kept.
    static readonly List<Glass> glasses = [];
    internal static Glass Of(int r)
    {
        int i = glasses.FindIndex(x => x.R == Math.Max(6, r));
        var found = i >= 0 ? glasses[i] : new Glass(r);
        if (i >= 0) glasses.RemoveAt(i); else if (glasses.Count > 2) glasses.RemoveAt(0);
        glasses.Add(found);
        return found;
    }

    /// <summary>Everything a scene needs is made before its first frame. With a budget it takes several calls, so the orb on screen goes on moving in between.</summary>
    internal static bool Warm(OrbScene s, float r, double budget = double.MaxValue)
    {
        long begun = System.Diagnostics.Stopwatch.GetTimestamp();
        bool Late() => System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds > budget;
        Of((int)MathF.Round(r)); Hoop((int)MathF.Round(r), Math.Max(.7f, MathF.Round(r) / 96f), r > 44);
        if (Late()) return false;
        if (s.Word == "") { var image = Emblem(s, r); if (Late()) return false; Glowing(image); return true; }
        var (lines, px) = Lines(s.Word, r);
        foreach (string line in lines) foreach (var (part, big) in Split(line, false)) foreach (char ch in part)
        {
            if (Form(ch, big, px, s.Ink) is { Cold: { } cold }) Keep(("shade", cold), () => Soft(cold));
            if (Late()) return false;
        }
        foreach (string line in lines) Cast(line, px, s.Ink);
        return true;
    }

    static readonly Dictionary<(string, int, bool), (string[], int)> fitted = [];
    /// <summary>The largest letters with which a verdict still fits into the glass, on one line or on more.</summary>
    internal static (string[] Lines, int Px) Lines(string text, float r)
    {
        var key = (text, (int)MathF.Round(r), Words.English);
        if (fitted.TryGetValue(key, out var ready)) return ready;
        if (fitted.Count > 60) fitted.Clear();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries); var face = Book(100, true);
        (string[] Lines, float Px) best = ([text], Math.Min(.78f * r, 1.64f * r / Math.Max(1, CapsWide(text, face) * 1.03f) * 100));
        for (int a = 1; a < words.Length; a++)
        {
            Try(.60f, 1.48f, words[..a], words[a..]);
            for (int b = a + 1; b < words.Length; b++) Try(.44f, 1.28f, words[..a], words[a..b], words[b..]);
        }
        void Try(float most, float wide, params string[][] parts)
        {
            string[] lines = [.. parts.Select(p => string.Join(' ', p))];
            float px = Math.Min(most * r, wide * r / Math.Max(1, lines.Max(l => CapsWide(l, face)) * 1.03f) * 100);
            if (px > best.Px * 1.04f) best = (lines, px);
        }
        return fitted[key] = (best.Lines, Math.Max(8, (int)best.Px));
    }

    /// <summary>The picture inside the glass: the item of the slot, in its own metal or in the color of the verdict, or the logo.</summary>
    internal static Bitmap Emblem(OrbScene s, float r)
    {
        int px = Math.Max(12, (int)MathF.Round(r * 1.18f));
        if (Picture(s.Slot) is { } picture) return s.Slot.StartsWith(GemMark) ? Gear(picture, px, null, Stone(s.Slot)) : Gear(picture, px, s.Cue > 0 ? s.Ink : null);
        if (s.Cue > 0) return Keep(("cue", s.Cue, s.Ink.ToArgb(), px), () => Relief(px, px, Math.Max(.5f, px / 60f), g => new LensCue(s.Cue, "", Color.White).Draw(g, px / 2f, px / 2f, px / 36f, 1), Metal(s.Ink), new Cut(.9f, .5f, .7f, 1.8f, 1.1f, .05f, .42f, .66f, .4f)));
        return Crest(px);
    }
    /// <summary>The logo is forged like the equipment, from the same gold as the ring, with the warmth of the embers behind it.</summary>
    internal static Bitmap Crest(int px) => Keep(("logo", px), () =>
    {
        // Forged three times as large and made smaller, so its slanted edges are smooth.
        using var large = Forged(px * 3, px >= 34);
        var image = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingMode = CompositingMode.SourceCopy;
        using var edge = new ImageAttributes(); edge.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(large, new(0, 0, px, px), 0, 0, large.Width, large.Height, GraphicsUnit.Pixel, edge);
        return image;
    });
    static Bitmap Forged(int px, bool framed)
    {
        var image = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image); Smooth(g);
        float side = px * .86f, s = side / 420f, u = Math.Max(1, px / 124f);
        using var mark = BrandMark.Ribbon(Math.Max(20, BrandMark.Fold(side / 3)));
        void Place(Graphics t) { t.TranslateTransform(px / 2f, px * .475f); t.ScaleTransform(s, s); t.TranslateTransform(-767, -271.5f); }
        void Under(float wide, Color ink) { var state = g.Save(); Place(g); using var pen = new Pen(ink, wide * u / s) { LineJoin = LineJoin.Round }; g.DrawPath(pen, mark); g.Restore(state); }
        Light(g, px / 2f, px * .52f, px * .5f, px * .46f, Hot.At(.35f), 60);
        Under(8, Color.FromArgb(50, 0, 0, 0)); Under(5.5f, Color.FromArgb(90, 0, 0, 0)); Under(3.2f, Color.FromArgb(170, 0, 0, 0));
        using (var body = Relief(px, px, u, t => { Place(t); using var white = new SolidBrush(Color.White); t.FillPath(white, mark); }, Gilt, new Cut(1.25f, 1.2f, .5f, 5, 1.7f, .13f, .40f, .68f, .55f, 14))) g.DrawImageUnscaled(body, 0, 0);
        // Small logos have no room for a frame.
        if (framed)
            using (var trim = Relief(px, px, u, t => { Place(t); t.SetClip(mark); using var pen = new Pen(Color.White, 2 * Math.Max(2.1f * u, 2.4f) / s) { LineJoin = LineJoin.Miter }; t.DrawPath(pen, mark); }, Gilt, new Cut(1.15f, 1, .6f, 2.4f, 1, .05f, .46f, .74f, .62f, 14))) g.DrawImageUnscaled(trim, 0, 0);
        return image;
    }
    /// <summary>The same picture white from the heat.</summary>
    internal static Bitmap Glowing(Bitmap of) => Keep(("glowing", of), () =>
    {
        var image = new Bitmap(of.Width, of.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image); using var hot = new ImageAttributes();
        hot.SetColorMatrix(new ColorMatrix { Matrix00 = .3f, Matrix01 = .2f, Matrix02 = .1f, Matrix11 = .3f, Matrix12 = .15f, Matrix22 = .2f, Matrix40 = .72f, Matrix41 = .56f, Matrix42 = .34f });
        g.DrawImage(of, new(0, 0, of.Width, of.Height), 0, 0, of.Width, of.Height, GraphicsUnit.Pixel, hot);
        return image;
    });
    /// <summary>Two halves of a picture, broken along a slanted line.</summary>
    internal static void Split(Graphics g, Bitmap image, float cx, float cy, float scale, float show, float gap, float lean, float turn)
    {
        float w = image.Width, h = image.Height;
        // The halves are turned and cut, that is work for GDI+.
        var canvas = direct; direct = null;
        for (int side = -1; side <= 1; side += 2)
        {
            var state = g.Save();
            g.TranslateTransform(cx + side * gap, cy - side * gap * .35f); g.RotateTransform(turn + side * lean); g.ScaleTransform(scale, scale);
            using var half = new GraphicsPath();
            PointF[] edge = [new(w * .16f, -h * .6f), new(w * .02f, -h * .22f), new(w * .09f, -h * .05f), new(-w * .07f, h * .14f), new(0, h * .30f), new(-w * .14f, h * .6f)];
            half.AddLines((PointF[])[.. edge, new(side * w, h * .6f), new(side * w, -h * .6f)]); half.CloseFigure();
            g.SetClip(half, CombineMode.Intersect);
            Lay(g, image, -w / 2, -h / 2, show);
            g.Restore(state);
        }
        direct = canvas;
    }

    /// <summary>A soft dot of light at any fraction of a pixel.</summary>
    internal static void Dot(Graphics g, float x, float y, float r, Color ink, float show)
    {
        if (show <= .01f || r < .4f) return;
        // One dot in a few colors is drawn once and laid down as often as needed.
        var tone = Color.FromArgb(ink.R & 0xF0 | 8, ink.G & 0xF0 | 8, ink.B & 0xF0 | 8);
        const int n = 48;
        var dot = Keep(("dot", tone.ToArgb()), () =>
        {
            var image = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            for (int yy = 0; yy < n; yy++) for (int xx = 0; xx < n; xx++)
            {
                float d = MathF.Sqrt(MathF.Pow(xx + .5f - n / 2f, 2) + MathF.Pow(yy + .5f - n / 2f, 2)) / (n / 2f);
                if (d >= 1) continue;
                float glow = MathF.Pow(1 - d, 2.4f) * .75f + MathF.Exp(-d * d * 34), white = MathF.Exp(-d * d * 42);
                image.SetPixel(xx, yy, Color.FromArgb((int)(255 * Math.Min(1, glow)), Obsidian.Mix(tone, Color.White, .8f * white)));
            }
            return image;
        });
        Lay(g, dot, x - n / 2f, y - n / 2f, show, r * 3.4f / n);
    }
    /// <summary>A star of light with four rays.</summary>
    internal static void Star(Graphics g, float x, float y, float r, Color ink, float show)
    {
        if (show <= .01f) return;
        Dot(g, x, y, r * .55f, ink, show * .9f);
        using var brush = new SolidBrush(Color.FromArgb((int)(230 * show), Obsidian.Mix(ink, Color.White, .6f)));
        float w = Math.Max(.7f, r * .055f);
        g.FillPolygon(brush, (PointF[])[new(x - r, y), new(x, y - w), new(x + r, y), new(x, y + w)]);
        g.FillPolygon(brush, (PointF[])[new(x, y - r), new(x + w, y), new(x, y + r), new(x - w, y)]);
    }
    internal static void Splinter(Graphics g, float x, float y, float s, float turn, Color ink, float show)
    {
        var state = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(turn * 57);
        using var brush = new SolidBrush(Color.FromArgb((int)(255 * Math.Clamp(show * 1.4f, 0, 1)), ink)); using var lit = new Pen(Fade(Warm(255, 236, 200), 200 * show), .8f);
        PointF[] at = [new(-s, -s * .3f), new(s * .9f, -s * .5f), new(s * .2f, s * .6f)];
        g.FillPolygon(brush, at); g.DrawLine(lit, at[0], at[1]);
        g.Restore(state);
    }
}

/// <summary>
/// The orb on a page. It takes a movement over from the stage, lets the smoke come to rest and then costs nothing.
/// The pointer stirs the smoke. While the player waits for an answer it keeps turning.
/// </summary>
internal sealed class OrbView : Control
{
    // The stage draws the orb itself, so the page below is photographed without it.
    [ThreadStatic] internal static bool Hidden;
    internal readonly OrbScene Scene;
    internal readonly float R;
    internal OrbShow Show { get; private set; }
    internal float Ms { get; private set; }
    readonly Action<double> tick;
    FrameTime time;
    float from;
    bool running;

    internal OrbView(OrbScene scene, float r)
    {
        Scene = scene; R = r;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false; AccessibleRole = AccessibleRole.Graphic; AccessibleName = scene.Word != "" ? scene.Word : scene.Slot != "" ? scene.Slot : "Affixary";
        Show = new(OrbShow.Act.Rest, scene, new(0, 0, r));
        tick = Frame;
    }
    static bool Moves =>
    #if VERIFY_UI
        ForceMotion ||
    #endif
        ActionButton.Motion;
    #if VERIFY_UI
    internal static bool ForceMotion;
    internal bool Running => running;
    internal void TestStir(float force) => Stir(force);
    #endif

    internal void Play(OrbShow show, float ms)
    {
        Show = show; Ms = from = ms; time.Reset();
        Sync(); Invalidate();
    }
    internal OrbShow.State Now(Control window) => Show.At(Ms) with { Place = new(window.PointToClient(PointToScreen(Point.Empty)).X + Width / 2, window.PointToClient(PointToScreen(Point.Empty)).Y + Height / 2, R) };
    void Sync()
    {
        bool want = Moves && Visible && IsHandleCreated && !IsDisposed && Ms < Show.Tail;
        // Without motion the smoke stands still and the finished picture is shown at once.
        if (!want && !Moves && !float.IsInfinity(Show.Tail)) Ms = Show.Tail;
        if (want == running) return;
        running = want;
        if (want) MotionClock.Subscribe(tick); else MotionClock.Unsubscribe(tick);
    }
    void Frame(double now)
    {
        if (IsDisposed || !Visible) { running = false; MotionClock.Unsubscribe(tick); return; }
        // A slow turn does not need every frame of a fast screen, and a waiting glass beside the game needs fewer still.
        float next = from + (float)time.Step(now);
        if (next - Ms < (Scene.Waiting && Form.ActiveForm == null ? 30 : 11) && next < Show.Tail) return;
        Ms = Math.Min(next, Show.Tail);
        Invalidate(); Sync();
    }
    internal void Stir(float force)
    {
        if (!Moves || Scene.Waiting || Ms < Show.Tail && !(Ms > Show.Length + 400)) return;
        var state = Show.At(Ms);
        Play(new(OrbShow.Act.Stir, Scene, new(0, 0, R), state, force: force), 0);
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Stir(1); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Chime.Touch(Forge.Glass); if (e.Button == MouseButtons.Left && !Scene.Waiting && Moves) Play(new(OrbShow.Act.Stir, Scene, new(0, 0, R), Show.At(Ms), force: 1.7f), 0); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Sync(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); Sync(); }
    protected override void Dispose(bool disposing) { if (disposing && running) { running = false; MotionClock.Unsubscribe(tick); } base.Dispose(disposing); }
    protected override void OnPaintBackground(PaintEventArgs e) => Backdrop.Under(e.Graphics, this, Black, straight: true);
    protected override void OnPaint(PaintEventArgs e) { if (!Hidden) Show.Paint(e.Graphics, Ms, 0, 0, new(Width / 2, Height / 2)); }
}
