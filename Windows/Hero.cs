using System.Drawing.Drawing2D;
using static Lens.Theme;
namespace Lens;

// The centered layout shared by Home, Build and Equipment: one picture, one headline, one line, one button.
internal sealed partial class Sheet
{
    const TextFormatFlags Tight = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
    int Wide(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, Tight).Width;
    internal int Measure(string text, int size, bool bold = false) => (int)Math.Ceiling(Wide(text, FontAt(size, bold)) * 96d / ScaleDpi);
    // Width of the verdict face at a logical size, in logical pixels.
    internal int Wide(string text, int size) => (int)Math.Ceiling(Wide(text, Own(Px(size), FontStyle.Regular)) * 96d / ScaleDpi) + 4;
    readonly List<Font> own = [];
    Font Own(int px, FontStyle style) { var f = Obsidian.Exact(Obsidian.Serif, px, style); own.Add(f); return f; }

    // The headline of the page and its numbers, for a page that tells something new.
    internal (Rectangle Area, Color Ink) Told { get; private set; }
    internal readonly List<(Rectangle Area, string Text, string Label, Font Face, Color Ink)> Numbers = [];

    // One line of the serif face. Parts marked as accent are italic. It shrinks until it fits.
    internal int Headline(int cx, int y, int maxW, int size, params (string Text, bool Accent)[] runs)
    {
        Font plain, slant;
        int total;
        while (true)
        {
            plain = Own(Px(size), FontStyle.Regular); slant = Own(Px(size), FontStyle.Italic);
            total = runs.Sum(r => Wide(r.Text, r.Accent ? slant : plain));
            if (total <= Px(maxW) || size <= 20) break;
            size -= 2;
        }
        int x = Pad + Px(cx) - total / 2, h = plain.Height, top = Px(y);
        Told = (new(x, top, total, h), White);
        Say(string.Concat(runs.Select(r => r.Text)));
        foreach (var (text, accent) in runs)
        {
            var font = accent ? slant : plain;
            int w = Wide(text, font);
            var at = new Rectangle(x, top, w + Px(6), h);
            Later(g => TextRenderer.DrawText(g, text, font, at, accent ? Obsidian.AccentLight : White, Tight | TextFormatFlags.PreserveGraphicsTranslateTransform));
            x += w;
        }
        return y + (int)Math.Ceiling(h * 96d / ScaleDpi);
    }

    // The verdict. As large as the space allows, never on two lines.
    internal (int Size, int Height) FitWord(string text, int maxW, int size, int floor)
    {
        // Letters of metal, in small capitals.
        int px = Math.Clamp((int)(maxW / (double)Math.Max(1, Orb.CapsWide(text, Orb.Book(100, true)) * 1.03) * 100), Math.Min(floor, size), size);
        return (px, (int)(px * 1.10));
    }
    internal void Word(string text, int cx, int y, int size, Color ink, int maxW)
    {
        Say(text);
        int px = Px(size), high = Px((int)(size * 1.10)), long_ = (int)(Orb.CapsWide(text, Orb.Book(px, true)) * 1.04f) + Px(8);
        var room = new Rectangle(Pad + Px(cx) - long_ / 2, Px(y), long_, high);
        Told = (room, ink);
        Later(g => { var word = Orb.Cast(text, px, ink); Orb.Smooth(g); Orb.Print(g, word, room.X + (room.Width - word.Width) / 2, room.Y + high / 2f + px * .33f); });
    }
    internal void CenterItem(string name, int cx, int y, int maxW, int size, int h, Item? item)
    {
        while (size > 16 && Orb.CapsWide(name, ItemFont(size), true) > Px(maxW)) size--;
        var face = ItemFont(size);
        var ink = Obsidian.ItemInk(item);
        var box = new Rectangle(Pad + Px(cx - maxW / 2), Px(y), Px(maxW), Px(h));
        Say(name);
        Later(g => Orb.Caps(g, name, face, box, ink, center: true, name: true));
    }

    // ---- The orb of a page -----------------------------------------------------------------------------------------

    /// <summary>The orb of this page. There is never more than one.</summary>
    internal OrbView? Globe;
    internal (int Top, int Bottom)? GlobeBand;
    // The numbers beside it, with the side they stand on.
    internal readonly List<(Rectangle Area, int Side)> Flanks = [];
    // How the orb takes what the rest of its page leaves free, so a window on its way knows its size before the page is laid out.
    internal readonly record struct OrbRoom(float Others, int Least, int Most, float Share);
    internal OrbRoom? Flex;
    internal static int OrbHigh(int r) => 2 * ((int)Math.Ceiling(r * Orb.Reach) + 1);
    internal int OrbAt(OrbScene scene, int cx, int y, int r)
    {
        int high = OrbHigh(r);
        Mark(y);
        GlobeBand = (y, y + high);
        Globe = Add(new OrbView(scene, Px(r)), cx - high / 2, y, high, high);
        Mark(y + high);
        return y + high;
    }
    /// <summary>How a verdict is laid out: inside the glass with its numbers on both sides, or under a small orb where the room is short.</summary>
    internal readonly record struct OrbPlan(string Word, OrbScene Scene, int R, bool Inside, bool Flanks, int Size, int Whole);
    internal OrbPlan? PlanOrb(string word, int cue, Color ink, string slot, int numbers, int wide, int room, int others, int columns)
    {
        const int least = 72, most = 132;
        int side = (int)(wide / 2 - (most * .8f * Orb.Reach + 30));
        bool flanks = numbers > 0 && side >= 118;
        int free = room - others + (flanks ? columns : 0), r = Math.Min(most, (int)(free / 2f / Orb.Reach) - 1);
        // The glass may not push the numbers out of the page.
        if (flanks) r = Math.Min(r, (int)((wide / 2f - 148) / Orb.Reach));
        r = Math.Min(r, (int)(wide / 2f / Orb.Reach));
        if (r >= least) return new(word, new(word, cue, ink, ""), r, true, flanks, 0, others - (flanks ? columns : 0) + OrbHigh(r));
        free = room - others;
        var (size, high) = FitWord(word, Math.Min(wide - 24, 620), Math.Clamp(free / 3, 34, 58), 24);
        r = Math.Clamp((int)((free - high) / 2f / Orb.Reach) - 1, 26, 44);
        return new(word, new("", cue, ink, slot), r, false, false, size, others + OrbHigh(r) + high + 2);
    }
    internal int OrbVerdict(OrbPlan plan, int cx, int y, IReadOnlyList<(string Value, string Label, Color Ink)> cells)
    {
        int top = y;
        y = OrbAt(plan.Scene, cx, y, plan.R);
        if (!plan.Inside)
        {
            Mark(y, .9f); Word(plan.Word, cx, y + 2, plan.Size, plan.Scene.Ink, W); y += (int)(plan.Size * 1.10) + 2;
            return y;
        }
        Say(plan.Word);
        if (!plan.Flanks) return y;
        // Two rows on each side at the height of the glass. What is gained is read before what is lost.
        int left = (cells.Count + 1) / 2, reach = (int)(plan.R * Orb.Reach) + 26, wide = Math.Min(190, W / 2 - reach);
        const int cell = 56, gap = 10;
        for (int i = 0; i < cells.Count; i++)
        {
            bool first = i < left; int row = first ? i : i - left, rows = first ? left : cells.Count - left;
            int x = first ? cx - reach - wide : cx + reach, at = top + OrbHigh(plan.R) / 2 - (rows * cell + (rows - 1) * gap) / 2 + row * (cell + gap);
            var c = cells[i];
            Txt(c.Value, x, at, wide, 26, c.Ink, true, 34, first);
            Txt(c.Label, x, at + 34, wide, 14, Obsidian.InkMuted, false, 23, first);
            Say(c.Value); Say(c.Label);
            Numbers.Add((new(Pad + Px(x), Px(at), Px(wide), Px(34)), c.Value, c.Label, FontAt(26, true), c.Ink));
            Flanks.Add((new(x, at, wide, cell), first ? -1 : 1));
        }
        return y;
    }

    // Wrapped text with every line centered. Verified item names keep their own face.
    internal int CenterText(string value, int cx, int y, int maxW, int size, Color ink, IReadOnlyList<string>? names = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return y;
        Say(value);
        int room = Px(maxW);
        var (runs, height) = LayoutSemantic(value, size, room, 0, names ?? [], false);
        // No word stands alone on the last line: the lines get about the same length, as in an inscription.
        if (runs.Any(r => r.Y > 0))
            for (int less = room * 92 / 100; less > room / 2; less = less * 92 / 100)
            {
                var (tried, tall) = LayoutSemantic(value, size, less, 0, names ?? [], false);
                if (tall > height || tried.Max(r => r.X + r.W) > less) break;
                (runs, room) = (tried, less);
            }
        var normal = FontAt(size); var bold = ItemFont(size);
        var lines = runs.GroupBy(r => r.Y).ToDictionary(l => l.Key, l => (room - l.Max(r => r.X + r.W)) / 2);
        int left = Pad + Px(cx) - room / 2, top = Px(y);
        Later(g =>
        {
            foreach (var r in runs)
                TextRenderer.DrawText(g, r.Text, r.Highlight ? bold : normal, new Rectangle(left + lines[r.Y] + r.X, top + r.Y, r.W + 4, r.H),
                    r.Highlight ? Obsidian.ItemGold : ink, Tight | TextFormatFlags.PreserveGraphicsTranslateTransform);
        });
        return y + (int)Math.Ceiling(height * 96d / ScaleDpi);
    }
    internal int TextHeight(string value, int maxW, int size, IReadOnlyList<string>? names = null) =>
        string.IsNullOrWhiteSpace(value) ? 0 : (int)Math.Ceiling(LayoutSemantic(value, size, Px(maxW), 0, names ?? [], false).Height * 96d / ScaleDpi);

    // One line per modifier, its tier in front. Returns the bottom.
    internal int Tiers(IReadOnlyList<ModTier> tiers, int cx, int y, int maxW)
    {
        if (tiers.Count == 0) return y;
        Center(Words.TierHeading, cx - maxW / 2, y, maxW, 20, 12, Theme.Muted); y += 24;
        const int size = 13, mark = 34;
        int wide = Math.Min(maxW - mark, tiers.Max(t => Measure(t.Text, size)) + 6), x = cx - (wide + mark) / 2;
        foreach (var t in tiers)
        {
            Txt("T" + t.Tier, x, y, mark, size, t.Tier <= 2 ? Theme.Good : t.Tier <= 4 ? Theme.White : Theme.Muted, true, 20);
            Txt(t.Text, x + mark, y, wide, size, Theme.Soft, false, 20);
            y += 21;
        }
        return y + 6;
    }

    // "Fire 31% → 49%" for every Resistance a swap moves, in centered lines. Returns the bottom.
    internal int Outcome(IReadOnlyList<SwapTotal> totals, int cx, int y, int maxW, int size = 14, IReadOnlyList<Defence>? more = null) => totals.Count + (more?.Count ?? 0) == 0 ? y :
        Facts(Words.AfterSwap, [.. totals.Select(t => (t.Name, t.Text, t.Hurts ? Theme.Bad : t.Better ? Theme.Good : Theme.Muted)), .. Shares(more)], cx, y, maxW, size);

    static IEnumerable<(string, string, Color)> Shares(IReadOnlyList<Defence>? rows) => (rows ?? []).Select(d => (d.Key, d.Text, d.Better ? Theme.Good : Theme.Bad));
    // The biggest hit the character survives. One line for the weakest element, every element once the details are open.
    internal int Hits(IReadOnlyList<Endurance> rows, bool all, int cx, int y, int maxW, int size = 14, IReadOnlyList<Defence>? more = null)
    {
        Color Ink(Endurance e) => !e.Matters ? Theme.Muted : e.Change < 0 ? Theme.Bad : Theme.Good;
        if (!all) return Endurance.Weakest(rows) is { } weak ? Facts("", [(Words.BiggestHit(weak.Name), weak.Text, Ink(weak)), .. Shares(more)], cx, y, maxW, size) : y;
        if (rows.Count == 0) return more is { Count: > 0 } ? Facts("", [.. Shares(more)], cx, y, maxW, size) : y;
        // Only what changes. The element that stays the weakest is named once behind it.
        var facts = rows.Where(e => e.Matters).Select(e => (e.Name, e.Text, Ink(e))).ToList();
        if (Endurance.Still(rows) is { } still) facts.Add((Words.WeakestHit(still.Name), still.Now, Theme.Soft));
        if (more is { Count: > 0 }) y = Facts("", [.. Shares(more)], cx, y, maxW, size);
        y = Facts(Words.BiggestHits, facts, cx, y, maxW, size);
        return CenterText(Words.BiggestHitsNote, cx, y + 1, maxW, 12, Theme.Muted) + 4;
    }
    int Facts(string lead, IReadOnlyList<(string Name, string Text, Color Ink)> facts, int cx, int y, int maxW, int size)
    {
        const int gap = 18, high = 22;
        var parts = new List<(string Name, string Value, Color Ink, int NameW, int W)>();
        if (lead != "") parts.Add((lead, "", Theme.Muted, Measure(lead, size), Measure(lead, size) + 2));
        foreach (var t in facts)
        {
            int name = Measure(t.Name, size) + 7;
            parts.Add((t.Name, t.Text, t.Ink, name, name + Measure(t.Text, size, true) + 4));
        }
        for (int i = 0; i < parts.Count;)
        {
            int end = i, total = 0;
            while (end < parts.Count && (end == i || total + gap + parts[end].W <= maxW)) { total += (end == i ? 0 : gap) + parts[end].W; end++; }
            int x = cx - total / 2;
            for (; i < end; i++)
            {
                var p = parts[i];
                Txt(p.Name, x, y, p.NameW + 4, size, Theme.Muted, false, high);
                Say(p.Value == "" ? p.Name : p.Value);
                if (p.Value != "") Txt(p.Value, x + p.NameW, y, p.W - p.NameW + 4, size, p.Ink, true, high);
                x += p.W + gap;
            }
            y += high;
        }
        return y;
    }

    // Up to four measured differences side by side. Returns the edges, so each column can arrive by itself.
    // Where the cells of the last row of numbers stand, for a line below one of them.
    internal readonly List<(int X, int W)> LastCells = [];
    // Shorter names that players use themselves. The opened card shows the whole name in its list.
    internal static string Brief(string label, int step)
    {
        label = label.Replace("Critical Hit Chance", "Crit Chance").Replace("Critical Damage", "Crit Damage").Replace(" per second", "/s").Replace("Regeneration", "Regen");
        label = step < 2 ? label : label.Replace(" per Enemy killed", " on Kill").Replace(" per Enemy hit", " on Hit").Replace("Resistance", "Res").Replace("Rarity of Items found", "Item Rarity")
            .Replace("Armour applied to Elemental Damage", "Elemental Armour").Replace(" Magnitude", "").Replace(" Damage", " Dmg").Replace("Dmg Bonus", "Dmg").Replace(" from Evasion", "").Replace("Projectiles", "Proj.").Replace("Projectile", "Proj.");
        // Only for the longest names, when even the shorter ones do not fit beside each other.
        return step < 3 ? label : label.Replace("Dmg over Time Multiplier", "DoT Multi").Replace("Dmg over Time", "DoT").Replace("Skill Movement Penalty reduction", "Move Penalty reduced").Replace("Spell chance for 2 extra Proj.", "Spell +2 Proj. chance")
            .Replace("Dmg as Extra", "Extra").Replace("Damage as Extra", "Extra").Replace("Attack and Cast Speed", "Atk/Cast Speed").Replace("Attack Crit", "Atk Crit").Replace("Reservation Efficiency", "Reservation Eff.").Replace("Immobilisation", "Immob.").Replace("charges per Second", "charges/s")
            .Replace("Physical", "Phys").Replace("Elemental", "Ele").Replace("Maximum", "Max").Replace("maximum", "Max").Replace("Energy Shield", "ES").Replace("Recharge Rate", "Recharge").Replace(" Regen Rate", " Regen").Replace(" Duration reduction", " Duration").Replace("Recovery from Flasks", "from Flasks")
            .Replace("Charge chance", "Charge").Replace("Extra Endurance", "Endurance").Replace("Extra Frenzy", "Frenzy").Replace("Extra Power", "Power").Replace("Atk/Cast Speed", "Atk/Cast").Replace("Proj. chance", "Proj.").Replace("Enemy Crit Dmg reduction", "less Enemy Crit Dmg").Replace("Move Penalty reduced", "less Move Penalty").Replace("Immob. Buildup", "Immob.").Replace("Reservation Eff.", "Reservation").Replace("Spell Extra ", "Spell +");
    }
    #if VERIFY_UI
    // The names that would end in three dots.
    int lastLabel;
    internal string[] TestColumns(IReadOnlyList<(string Value, string Label, Color Ink)> cells)
    {
        Numbers.Clear(); Columns(cells, W / 2, 0, W, 21);
        return [.. Numbers.Where((n, i) => Measure(n.Label, lastLabel) > LastCells[i].W - 6).Select(n => n.Label)];
    }
    #endif
    internal int[] Columns(IReadOnlyList<(string Value, string Label, Color Ink)> cells, int cx, int y, int maxW, int size = 25, IReadOnlyList<int>? least = null)
    {
        if (cells.Count == 0) return [];
        int need = cells.Max(c => Math.Max(Measure(c.Value, size, true), Measure(c.Label, 13))) + 30;
        int cell = Math.Clamp(need, 104, Math.Max(80, maxW / cells.Count)), x = cx - cell * cells.Count / 2;
        var edges = new int[cells.Count - 1];
        LastCells.Clear();
        // A long name of a stat gets a little smaller. Then it takes room from the short ones, and only then it is written shorter.
        int label = 13;
        while (label > 11 && cells.Max(c => Measure(c.Label, label)) > cell - 6) label--;
        var wide = Enumerable.Repeat(cell, cells.Count).ToArray();
        // least is the room of what is written below a number.
        if (cells.Max(c => Measure(c.Label, label)) > cell - 6 || least != null && least.Any(n => n > cell))
        {
            int[] Needs() => [.. cells.Select((c, i) => Math.Max(Math.Max(76, least?[i] ?? 0), Math.Max(Measure(c.Value, size, true), Measure(c.Label, label)) + 14))];
            int room = Math.Max(80 * cells.Count, maxW); var needs = Needs();
            for (int step = 1; step <= 3 && needs.Sum() > room; step++) { cells = [.. cells.Select(c => (c.Value, Brief(c.Label, step), c.Ink))]; needs = Needs(); }
            if (needs.Sum() > room) { label = 10; needs = Needs(); }
            // What is left over is shared, what is missing is taken from the widest.
            for (int left = room - needs.Sum(); left > 0; left--) needs[Array.IndexOf(needs, needs.Min())]++;
            for (int more = needs.Sum() - room; more > 0; more--) needs[Array.IndexOf(needs, needs.Max())]--;
            wide = needs; x = cx - wide.Sum() / 2;
        }
        #if VERIFY_UI
        lastLabel = label;
        #endif
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i]; cell = wide[i];
            Center(c.Value, x, y, cell, size + 9, size, c.Ink, true, true);
            Numbers.Add((new(Pad + Px(x), Px(y), Px(cell), Px(size + 9)), c.Value, c.Label, FontAt(size, true, true), c.Ink));
            Center(c.Label, x + 3, y + size + 9, cell - 6, 20, label, Obsidian.InkMuted);
            LastCells.Add((x, cell));
            x += cell;
            if (i < edges.Length) edges[i] = x;
        }
        return edges;
    }
    // Draws one part of the page again, for the dock that grows over it.
    internal void PaintPart(Graphics g, Point origin, Rectangle part, bool alone = false)
    {
        var saved = g.Save();
        g.SetClip(new Rectangle(part.X + origin.X, part.Y + origin.Y, part.Width, part.Height));
        g.TranslateTransform(origin.X, origin.Y);
        Render(g);
        g.Restore(saved);
        if (alone) return;
        foreach (Control c in Controls)
        {
            if (!c.Visible || !c.Bounds.IntersectsWith(part)) continue;
            using var shot = new Bitmap(c.Width, c.Height);
            c.DrawToBitmap(shot, new Rectangle(Point.Empty, c.Size));
            g.DrawImageUnscaled(shot, origin.X + c.Left, origin.Y + c.Top);
        }
    }
    internal void CueAt(LensCue cue, int cx, int y, int size)
    {
        float u = ScaleDpi / 96f * size / 32f;
        Later(g => cue.Draw(g, Pad + Px(cx), Px(y) + Px(size) / 2f, u, 1));
    }
}

internal readonly record struct Quiet(string Text, Action? Run = null, Color? Ink = null, string Hint = "", string Kind = "", string Name = "", bool Enabled = true);

internal sealed partial class Home
{
    // The space a page has before it needs to scroll.
    int Room => Logical(host.Height + RailSpace) - (Compact ? 10 : 20) - 6;

    // Text buttons in one centered line. They wrap only when the window is too narrow for them.
    List<ActionButton> QuietRow(int y, IReadOnlyList<Quiet> items, out int bottom, int cx = -1, int maxW = -1)
    {
        if (cx < 0) cx = W / 2;
        if (maxW < 0) maxW = W;
        const int high = 32, gap = 8;
        var made = new List<ActionButton>();
        int Size(Quiet q) => body.Measure(q.Text, 14) + (q.Run == null ? 16 : 34);
        for (int i = 0; i < items.Count;)
        {
            int total = 0, end = i;
            while (end < items.Count && (end == i || total + gap + Size(items[end]) <= maxW)) { total += (end == i ? 0 : gap) + Size(items[end]); end++; }
            int x = cx - total / 2;
            for (; i < end; i++)
            {
                var q = items[i];
                int w = Math.Min(Size(q), maxW);
                if (q.Run is not { } run) body.Center(q.Text, x, y, w, high, 14, q.Ink ?? Muted);
                else
                {
                    var b = body.Button(q.Text, x, y, w, run, q.Kind, high);
                    b.Font = body.FontAt(14); b.Flush = 0; b.TextInk = q.Ink; b.Enabled = q.Enabled;
                    if (q.Name != "") b.AccessibleName = q.Name;
                    if (q.Hint != "") hints.SetToolTip(b, q.Hint);
                    made.Add(b);
                }
                x += w + gap;
            }
            y += high + 6;
        }
        bottom = y;
        return made;
    }
    ActionButton HeroButton(string text, int cx, int y, Action run, string kind = "primary")
    {
        int w = Math.Max(150, body.Measure(text, 14, true) + 52);
        var b = body.Button(text, cx - w / 2, y, w, run, kind, 40);
        b.Font = body.FontAt(14, true);
        return b;
    }

    // Moves the page to a section with one even glide. A wheel turn or a new page takes over at once.
    void StopGlide() => host?.Glide?.Stop();
    void GlideTo(int y)
    {
        if (host == null || !IsHandleCreated) return;
        host.Glide!.To(D(y), 340);
    }
}

// The lens breathes while an answer is on its way. The clock runs only as long as this is visible.
internal sealed class LensPulse : Control
{
    readonly Action<double> tick;
    double now;
    internal LensPulse()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        TabStop = false;
        tick = t => { if (IsDisposed || !Visible) { MotionClock.Unsubscribe(tick!); return; } if (t - now < 13) return; now = t; Invalidate(); };
    }
    void Sync() { MotionClock.Unsubscribe(tick); if (Visible && IsHandleCreated && ActionButton.Motion) MotionClock.Subscribe(tick); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Sync(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); Sync(); }
    protected override void Dispose(bool disposing) { if (disposing) MotionClock.Unsubscribe(tick); base.Dispose(disposing); }
    protected override void OnPaintBackground(PaintEventArgs e) => Backdrop.Under(e.Graphics, this, Black, straight: true);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float half = Math.Min(Width, Height) / 2f, cx = Width / 2f, cy = Height / 2f;
        for (int i = 0; i < 2; i++)
        {
            float u = (float)((now / 1700 + i * .5) % 1), r = half * (.42f + .54f * FluidSpring.Ease(u * .8f));
            using var ring = new Pen(Color.FromArgb((int)(120 * (1 - u) * Math.Min(1, u * 6)), Gold), Math.Max(1, half / 34));
            g.DrawEllipse(ring, cx - r, cy - r, r * 2, r * 2);
        }
        float s = half * (.80f + .05f * MathF.Sin((float)(now / 1700 * Math.Tau)));
        FocusArt.Mark(g, Rectangle.Round(new RectangleF(cx - s / 2, cy - s / 2, s, s)), Obsidian.Mix(Obsidian.InkSoft, Gold, .5f + .5f * MathF.Sin((float)(now / 1700 * Math.Tau))));
    }
}
