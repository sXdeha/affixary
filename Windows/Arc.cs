using static Lens.Theme;
using System.Drawing.Drawing2D;

namespace Lens;

internal sealed partial class Sheet
{
    // Where a new part of the page starts. Parts arrive one after another, cuts split one into columns.
    // A line between sections starts a new part by itself.
    internal readonly SortedDictionary<int, (float Scale, int[] Cuts)> Beats = [];
    internal void Mark(int y, float scale = 1, params int[] cuts)
    {
        if (scale != 1 || cuts.Length > 0 || !Beats.ContainsKey(y)) Beats[y] = (scale, cuts);
    }

    bool motionActive;
    FrameTime motionTime;
    float motionDelay;
    Rectangle motionRegion;
    Rectangle? motionDetail;
    Action<double>? motionTick;
    float progress = 1f;
    float motionElapsed = 1000f;
    float motionDuration = Obsidian.DurNavMs;
    internal void StopSheetMotion()
    {
        progress = 1f;
        if (!motionActive) return;
        motionActive = false;
        if (motionTick != null) MotionClock.Unsubscribe(motionTick);
    }
    #if VERIFY_UI
    internal float TestBar;
    internal bool TestFilling => motionActive;
    internal bool TestWaits => unseen != null;
    #endif
    // The bars of a page fill while the page is still arriving. The stage draws them over its picture, so the picture is taken without them.
    internal bool BarsAside;
    readonly List<Action<Graphics>> barDraws = [];
    internal bool Filling => motionActive || unseen != null;
    internal Rectangle BarArea => unseen?.Region ?? motionRegion;
    internal void PaintBars(Graphics g) { int pad = Pad; Pad = barPad; foreach (var draw in barDraws) draw(g); Pad = pad; }
    int barPad;
    // Bars further down wait until they are scrolled into view.
    (Rectangle Region, float Ms)? unseen;
    bool InView(Rectangle region) => Parent is not { } view || Top + region.Top + region.Height / 2 < view.ClientSize.Height - Px(90);
    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (unseen is { } bars && InView(bars.Region)) Reveal(bars.Region, durationMs: bars.Ms, delayMs: 200);
    }
    internal void PrepareReveal()
    {
        if (!ActionButton.Motion) return;
        progress = 0f;
        motionElapsed = 0f;
    }
    internal void Reveal(Rectangle region, Rectangle? detail = null, float durationMs = Obsidian.DurNavMs, float delayMs = 0f)
    {
        StopSheetMotion(); unseen = null;
        progress = 1f; motionDuration = Math.Max(1f, durationMs); motionElapsed = motionDuration;
        if (!ActionButton.Motion || !Visible || !IsHandleCreated) return;
        progress = 0f; motionElapsed = 0f;
        if (detail == null && !InView(region)) { unseen = (region, durationMs); return; }
        motionRegion = region; motionDetail = detail;
        motionTime.Reset(); motionDelay = Math.Max(0f, delayMs);
        motionTick ??= nowMs =>
        {
            if (IsDisposed || !Visible) { StopSheetMotion(); progress = 1f; motionElapsed = motionDuration; return; }
            float raw = (float)motionTime.Step(nowMs) - motionDelay;
            if (raw < 0f) { motionElapsed = 0f; progress = 0f; return; }
            motionElapsed = raw;
            float t = Math.Min(1f, motionElapsed / motionDuration);
            progress = Obsidian.EaseInOutStrong(t);
            if (t >= 1f) { StopSheetMotion(); progress = 1f; motionElapsed = motionDuration; }
            Invalidate(motionRegion);
            if (motionDetail is Rectangle part) Invalidate(part);
        };
        motionActive = true;
        MotionClock.Subscribe(motionTick);
    }
    #if VERIFY_UI
    internal void SampleMotionAt(float elapsedMs, float durationMs = Obsidian.DurNavMs)
    {
        StopSheetMotion();
        motionDuration = Math.Max(1f, durationMs);
        motionElapsed = Math.Clamp(elapsedMs, 0f, motionDuration);
        float t = motionElapsed / motionDuration;
        progress = t >= 1f ? 1f : Obsidian.EaseInOutStrong(t);
        Invalidate();
    }
    #endif

    sealed class BarMotion
    {
        public FluidSpring ratio, number;
    }
    readonly List<BarMotion> bars = [];
    List<BarMotion>? prior;
    internal void InheritBars(Sheet old)
    {
        if (old.motionActive && ActionButton.Motion) prior = old.bars;
    }

    // Precision animated Resistance bar with synchronized numeric counter & color morph (zero bounce, < 300ms)
    internal void AnimatedBar(int x, int y, int w, int h, float fromRatio, float toRatio, Color fill, Color track, int delayMs,
        Color? capAnchor = null, bool ticks = false,
        bool drawValue = false, int fromVal = 0, int toVal = 0, string valPrefix = "", string valSuffix = "%",
        int valX = 0, int valY = 0, int valW = 56, int valSize = 14, bool valRight = true, Color? fromInk = null)
    {
        float f0 = Math.Clamp(fromRatio, 0f, 1f);
        float f1 = Math.Clamp(toRatio, 0f, 1f);
        bool resume = prior != null && bars.Count < prior.Count;
        var state = resume ? prior![bars.Count] : new BarMotion();
        if (resume) delayMs = 0;
        if (prior != null && bars.Count + 1 >= prior.Count) prior = null;
        state.ratio.Aim(f0, f1, Obsidian.DurBarMs, resume);
        state.number.Aim(fromVal, toVal, Obsidian.DurBarMs, resume);
        bars.Add(state);
        Color c0 = fromInk ?? Obsidian.Mix(Obsidian.InkMuted, fill, 0.45f);
        barPad = Pad;
        barDraws.Add(Fill);
        Later(g => { if (!BarsAside) Fill(g); });
        void Fill(Graphics g)
        {
            int px = Pad + Px(x), py = Px(y), pw = Math.Max(1, Px(w)), ph = Math.Max(1, Px(h));
            var smooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var tb = new SolidBrush(track))
            using (var rail = Box(new Rectangle(px, py, pw, ph), ph / 2)) g.FillPath(tb, rail);
            float localEased;
            bool settled = motionElapsed >= delayMs + Obsidian.DurBarMs || (!resume && MathF.Abs(f1 - f0) < 0.001f && (!drawValue || fromVal == toVal));
            if (settled) localEased = 1f;
            else if (motionElapsed <= delayMs) localEased = 0f;
            else localEased = FluidSpring.Ease((motionElapsed - delayMs) / Obsidian.DurBarMs);

            #if VERIFY_UI
            if (y != 0 && bars.Count > 0 && state == bars[0]) TestBar = (float)Math.Clamp(state.ratio.Value, 0, 1);
            #endif
            float ratio = Math.Clamp((float)state.ratio.At(motionElapsed - delayMs, settled), 0, 1);
            Color curInk = settled ? fill : Obsidian.Mix(c0, fill, localEased);
            if (ratio > 0.001f)
            {
                // On its way the end of the bar moves by parts of a pixel, at rest it stands on a whole one.
                float fw = Math.Max(ph, settled ? Math.Max(2, (int)Math.Round(pw * ratio)) : pw * ratio);
                using var fb = new SolidBrush(curInk);
                Orb.Vein(g, new RectangleF(px, py, fw, ph), curInk);
                // The end of a bar on its way carries a light, which goes out as the bar arrives.
                float spark = settled ? 0 : Math.Clamp((1 - localEased) * 1.6f, 0, 1) * Math.Clamp(ratio * 12, 0, 1);
                if (spark > .02f) Orb.Tip(g, px + fw - ph / 2f, py + ph / 2f, Px(9), Px(4), curInk, spark);
            }
            g.SmoothingMode = smooth;
            if (capAnchor is Color cap)
            {
                Color anchorInk = settled ? cap : Obsidian.Mix(Line, cap, localEased);
                using var cb = new SolidBrush(anchorInk);
                g.FillRectangle(cb, px + pw, py - Px(3), Math.Max(1, Px(1)), ph + Px(6));
            }
            if (drawValue)
            {
                int curVal = (int)Math.Round(state.number.At(motionElapsed - delayMs, settled));
                string txt = valPrefix + curVal + valSuffix;
                var vf = FontAt(valSize, true, true);
                Draw(g, txt, vf, new Rectangle(Pad + Px(valX), Px(valY), Px(valW), Px(valSize + 10)), curInk, valRight);
            }
        }
    }

    // Subtle structural hairline left-to-right arrival sweep for mouse-initiated section changes
    internal void RevealRule(int y, int x = 0, int? width = null)
    {
        int rw = width ?? W;
        Later(g =>
        {
            float t = Math.Min(1f, motionElapsed / 170f);
            float factor = motionElapsed >= 170f ? 1f : Obsidian.EaseOutStrong(t);
            int wpx = Math.Max(1, (int)Math.Round(Px(rw) * factor));
            using var b = new SolidBrush(Hairline);
            g.FillRectangle(b, Pad + Px(x), Px(y), wpx, 1);
        });
    }

    internal void Round(int x, int y, int w, int h, int r, Color face, Color? edge = null)
    {
        Later(g =>
        {
            var state = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(Pad + Px(x), Px(y), Math.Max(1, Px(w) - 1), Math.Max(1, Px(h) - 1));
            int rad = Math.Min(Px(r), Math.Max(0, (Math.Min(rect.Width, rect.Height) - 1) / 2));
            using var path = Box(rect, rad);
            using var fill = new SolidBrush(face); g.FillPath(fill, path);
            if (edge is Color color) { using var pen = new Pen(color); g.DrawPath(pen, path); }
            g.Restore(state);
        });
    }
    // What a field of text stands on. It has one even color, so the field on it has no edge of its own.
    internal void TextPlate(int x, int y, int w, int h) => RoundedSurface(x, y, w, h, Obsidian.Surface, Obsidian.Hairline);

    // Signature LensCore vector emblem painted directly on Sheet
    internal void LensCoreAt(int x, int y, int size, LensState state, float phase = 0f)
    {
        Later(g => Obsidian.DrawLensCore(g, new Rectangle(Pad + Px(x), Px(y), Px(size), Px(size)), state, phase, !ActionButton.Motion));
    }
    // Signature Edge Light hairline highlight
    internal void EdgeLightAt(int x, int y, int w, Color accent, float sweep = -1f)
    {
        Later(g => Obsidian.DrawEdgeLight(g, Pad + Px(x), Px(y), Px(w), Math.Max(2, Px(2)), accent, sweep));
    }
    // Signature Decision Surface typographic lockup (Verdict typography + Item title + left signal bar — zero pill sticker)
    internal int VerdictHeader(string verdict, string itemName, string kicker, int x, int y, int w, Color signal, bool compact = false)
    {
        if (kicker != "")
            Txt(kicker, x, y, w, 10, Muted, true, 16, false, true);
        int rowY = kicker == "" ? y : y + 20;
        int verdictSize = compact ? 16 : 24;
        int titleSize = compact ? 16 : 20;
        int rowH = compact ? 24 : 34;

        string vText = verdict;
        var vFont = FontAt(verdictSize, true, true);
        int vWidth = (int)Math.Ceiling(TextRenderer.MeasureText(vText, vFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width * 96d / ScaleDpi) + 12;
        vWidth = Math.Min(vWidth, w / 2);

        Rect(x, rowY + 3, 3, rowH - 6, signal);
        Txt(vText, x + 12, rowY, vWidth, verdictSize, signal, true, rowH, false, true);
        ItemTitle(itemName, x + 14 + vWidth, rowY + (compact ? 0 : 2), Math.Max(40, w - vWidth - 16), titleSize, rowH);
        return rowY + rowH + 4;
    }
    // Shared stat table for item inspection and vendor offers
    internal int DeltaTable(IReadOnlyList<Obsidian.DeltaRow> rows, int x, int y, int w, bool withBaseline = false, bool dense = false)
    {
        if (rows.Count == 0) return y;
        int curY = y;
        if (withBaseline)
        {
            Rect(x, curY, w, 1, Line);
            int cDelta = Math.Clamp(w / 6, 80, 136), cCand = cDelta, cCur = cDelta, cStat = Math.Max(80, w - cDelta - cCand - cCur);
            Txt("Stat", x, curY + 6, cStat, 12, Muted, true, 16, false, true);
            Txt(Words.FocusWorn, x + cStat, curY + 6, cCur, 12, Muted, true, 16, true, true);
            Txt(Words.FocusCandidate, x + cStat + cCur, curY + 6, cCand, 12, Muted, true, 16, true, true);
            Txt(Words.FocusDelta, x + cStat + cCur + cCand, curY + 6, cDelta, 12, Muted, true, 16, true, true);
            curY += 28;
            Rect(x, curY, w, 1, Hairline);
            int rowH = w >= 620 && !dense ? 34 : 30;
            int textY = (rowH - 22) / 2;
            int iconY = (rowH - 16) / 2;
            for (int rIdx = 0; rIdx < rows.Count; rIdx++)
            {
                var row = rows[rIdx];
                StatMark(row.Label, x, curY + iconY);
                if (row.Line)
                {
                    int high = Whole(row, x, curY, w, cDelta, textY, rowH);
                    curY += high;
                    Rect(x, curY, w, 1, rIdx == rows.Count - 1 ? Hairline : Obsidian.RowDivider);
                    continue;
                }
                Txt(Obsidian.Neat(row.Label), x + 26, curY + textY, cStat - 32, 14, Soft, false, 22);
                Txt(row.Current == "" ? "—" : row.Current, x + cStat, curY + textY, cCur, 14, row.Current == "?" ? Dim : Muted, false, 22, true, true);
                Txt(row.Candidate == "" ? "—" : row.Candidate, x + cStat + cCur, curY + textY, cCand, 14, White, false, 22, true, true);
                Color dInk = row.Positive == true ? Good : row.Positive == false ? Bad : Dim;
                Txt(row.Delta, x + cStat + cCur + cCand, curY + textY, cDelta, 15, dInk, true, 22, true, true, foot: Foot(14, 22));
                curY += rowH;
                Rect(x, curY, w, 1, rIdx == rows.Count - 1 ? Hairline : Obsidian.RowDivider);
            }
        }
        else
        {
            int cDelta = Math.Min(124, Math.Max(88, w / 3));
            int cStat = Math.Max(80, w - cDelta - 10);
            for (int rIdx = 0; rIdx < rows.Count; rIdx++)
            {
                var row = rows[rIdx];
                StatMark(row.Label, x, curY + 7);
                Color dInk = row.Positive == true ? Good : row.Positive == false ? Bad : Dim;
                if (row.Line) curY += Whole(row, x, curY, w, 58, 4, 32);
                else
                {
                    Txt(Obsidian.Neat(row.Label), x + 26, curY + 4, cStat - 26, 14, Soft, false, 22);
                    Txt(row.Delta, x + w - cDelta, curY + 4, cDelta, 15, dInk, true, 22, true, true, foot: Foot(14, 22));
                    curY += 32;
                }
                if (rIdx < rows.Count - 1) Rect(x, curY, w, 1, Obsidian.RowDivider);
            }
        }
        return curY;
    }
    // A line of the item in one row of the table, on as many lines as it needs. Returns the height of the row.
    int Whole(Obsidian.DeltaRow row, int x, int y, int w, int right, int textY, int rowH)
    {
        int room = w - 26 - right - 8, tall = TextHeight(row.Label, room, 14);
        Txt(row.Delta, x + w - right, y + textY, right, 14, Dim, true, 22, true, true, foot: Foot(14, 22));
        if (tall <= 24) { Txt(row.Label, x + 26, y + textY, room, 14, Soft, false, 22); return rowH; }
        Say(row.Label);
        WrappedSemantic(row.Label, 14, new Rectangle(Px(x + 26), Px(y + textY + 1), Px(room), Px(tall + 4)), Soft, null);
        return Math.Max(rowH, tall + 2 * textY + 2);
    }
    #if VERIFY_UI
    internal readonly List<string> Painted = [];
    // The same with the plain texts of tables and rows.
    internal readonly List<string> Every = [];
    internal readonly List<Rectangle> Frames = [];
    #endif
    // A short sum of what the page says and of the controls on it. Two pages with the same sum look the same.
    internal int Sum { get; private set; }
    void Say(string text)
    {
        Sum = HashCode.Combine(Sum, text);
        #if VERIFY_UI
        Painted.Add(text); Every.Add(text);
        #endif
    }
    #if VERIFY_UI
    #endif
    internal void Center(string text, int x, int y, int w, int h, int size, Color color, bool bold = false, bool mono = false)
    {
        var f = FontAt(size, bold, mono);
        Say(text);
        Later(g => Draw(g, text, f, new(Pad + Px(x), Px(y), Px(w), Px(h)), color, false, true));
    }
    internal void Symbol(string glyph, int x, int y, int size, Color color, int h = 24)
    {
        Later(g =>
        {
            using var face = Face(Px(size), false, Obsidian.IconFamily);
            Draw(g, glyph, face, new(Pad + Px(x), Px(y), Px(size + 4), Px(h)), color, false, true);
        });
    }
}
