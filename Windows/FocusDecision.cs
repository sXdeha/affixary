using static Lens.Theme;
using Row = Lens.Obsidian.DeltaRow;
namespace Lens;

internal sealed partial class Session
{
    internal string DraftSlot => currentDraft?.Items is [var one] && currentDraft.Prompt == Draft &&
        Slots.For(one.Kind) is [string slot] ? slot : "";

    // Local stat difference for a waiting manual draft. It is measured data, never a recommendation.
    internal Result? DraftComparison
    {
        get
        {
            if (currentDraft?.Items is not [var one] || currentDraft.Prompt != Draft || one.Unidentified) return null;
            var all = Compare.All(P, one);
            return all.Any(r => r.Verdict == "WORN") ? null : all.FirstOrDefault(r => r.Current is { Unidentified: false } && r.Changes.Count > 0 &&
                LiveBuild.SlotsFor(P).Contains(r.Slot) && P.Sources.GetValueOrDefault(r.Slot) != AutoGear.Drop);
        }
    }

    // View-only lookup. The reply list may be ranked differently from the original basket.
    #if VERIFY_UI
    internal void TestSuggest(Item[] items, LootReply[] replies)
    {
        suggestions = items; suggestionsBuild = ReviewLog.BuildKey(P);
        Replies.Clear(); Replies.AddRange(replies); AnswerText = "Test";
    }
    #endif
    internal Item? ItemForDisplay(LootReply r)
    {
        if (r.Local || r.Route != Route || r.RequestId == null || !Replies.Any(x => ReferenceEquals(x, r)) ||
            r.Candidate <= 0 || r.Candidate > suggestions.Length || suggestionsBuild != ReviewLog.BuildKey(P)) return null;
        var item = suggestions[r.Candidate - 1];
        return item.Name == r.Name && item.Vendor == r.Vendor ? item : null;
    }
}

internal sealed partial class Home
{
    int Paragraph(string value, int x, int y, int w, int size, Color ink, IReadOnlyList<string>? itemNames = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return y;
        if (itemNames is { Count: > 0 })
        {
            int spx = body.MeasureSemanticHeight(value, size, D(w), itemNames);
            body.WrappedSemantic(value, size, new Rectangle(D(x), D(y), D(w), spx), ink, itemNames);
            return y + Logical(spx);
        }
        var f = body.FontAt(size);
        int px = TextRenderer.MeasureText(value, f, new Size(D(w), int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + D(4);
        body.Wrapped(value, f, new Rectangle(D(x), D(y), D(w), px), ink);
        return y + Logical(px);
    }

    LootReply? expandedReason, expandedStats;
    int DecisionPane()
    {
        // With more than one answer the first line shares its height with the arrows on the right.
        int count = app.Replies.Count, lead = count > 1 ? 4 : 0, w = W, room = Room - lead * 5 / 4;
        replyIndex = Math.Clamp(replyIndex, 0, count - 1);
        var r = app.Replies[replyIndex];
        unseen = News(r);
        var candidate = app.ItemForDisplay(r);
        string slot = Odak.SlotFor(r, candidate);
        // A choice model writes no reasons. Its text here comes from Affixary, and an explanation is fetched on request.
        bool choice = r.Certainty != null, shop = r.Vendor;
        // The first four show both sides, the rest follows under "All changes".
        var rows = r.HasChanges ? Obsidian.FromReply(r, 4, balanceSides: true) : [];
        if (rows.Count == 4) rows.AddRange(Obsidian.FromReply(r, 20).Where(d => !rows.Contains(d)).ToArray());
        rows = Obsidian.Told(rows, P, r, candidate, slot, 6);
        // A line of an item does not fit under a number. It waits in the list of all changes.
        var numbers = rows.Where(d => !d.Line).Take(4).ToArray();
        var names = ItemHighlight.CollectVerifiedNames(P, r, app.Replies, candidate);
        var cue = LensCue.For(r, candidate, Odak.GapFor(P, candidate, slot));
        Color signal = cue.Ink;
        dockSlot = slot; dockInk = signal;
        int x = 0, railEnd = 0;
        if (shop)
        {
            int rail = Math.Clamp(w / 4, 210, 254);
            body.Txt(Words.FocusOffers + "  ·  " + count, 0, 0, rail, 14, Muted);
            const int page = 5;
            int first = replyIndex / page * page;
            railEnd = 34;
            for (int i = first; i < Math.Min(first + page, count); i++)
            {
                int index = i;
                var offer = app.Replies[i];
                var offered = app.ItemForDisplay(offer);
                var offerCue = LensCue.For(offer, offered, Odak.GapFor(P, offered, Odak.SlotFor(offer, offered)));
                var button = body.Button(offer.Name, 0, railEnd, rail - 8, () => {
                    if (index < app.Replies.Count && ReferenceEquals(app.Replies[index], offer) && replyIndex != index)
                    { pendingStageKind = StageTransitionKind.ItemSwap; pendingStageDir = index > replyIndex ? 1 : -1; replyIndex = index; RefreshPage(); }
                }, i == replyIndex ? "offerOn" : "offer", 54, i == replyIndex ? slot : offer.Slot, offerCue.Text);
                button.Text = offer.Name;
                button.AccessibleName = offer.Name + " · " + offerCue.Text;
                button.NameInk = Obsidian.ItemInk(offered);
                button.OfferColor = offerCue.Ink;
                hints.SetToolTip(button, button.AccessibleName + " · " + offer.PriceLabel);
                railEnd += 58;
            }
            x = rail + 16; still = x;
        }
        var current = LiveBuild.SlotsFor(P).Contains(slot) && P.Sources.GetValueOrDefault(slot) != AutoGear.Drop ? P.At(slot) : null;
        var comparable = candidate != null && Slots.For(candidate.Kind).Contains(slot) ? candidate : null;
        if (current != null || comparable != null)
            {
            var before = comparable == null ? current : HandSwap.Both(current, HandSwap.Falls(P, comparable, slot));
            for (int i = 0; i < rows.Count; i++) if (!rows[i].Line) rows[i] = CompareValues(rows[i], before, comparable);
        }

        // The texts under the verdict, in reading order.
        bool guarded = Odak.Guarded(r);
        var lines = new List<(string Text, int Size, Color Ink)>();
        if (r.Obstacle == null && (Odak.Condition(r) != "" || r.Verdict == "SAKLA" && r.Conditions.Length > 0) && (guarded || !r.Reason.StartsWith(r.Conditions, StringComparison.Ordinal)))
            lines.Add((Odak.Later(r), 14, Soft));
        if (r.Out is { } way) lines.Add((way.Note, 15, White));
        foreach (var (more, ink) in Odak.Extras(P, r, candidate, slot)) lines.Add((more, 14, ink));
        lines.Add((Odak.CleanReason(Odak.Summary(r, rows), slot, compact: false), 15, Soft));
        string explained = choice ? app.Explanation(r) : "";
        string note = explained != "" ? explained : ReferenceEquals(app.ExplainFor, r) ? app.ExplainNote : "";
        bool explainable = app.Explainable(r), ownReason = !explainable && guarded && !choice && r.Reason.Length > 0;
        bool openReason = ownReason && ReferenceEquals(expandedReason, r);
        if (openReason) note = r.Reason;
        if (cue.Missing != "") lines.Insert(0, (cue.Missing + ".", 15, White));
        lines.RemoveAll(l => string.IsNullOrWhiteSpace(l.Text));

        int cx = x + (w - x) / 2, wide = w - x, text = Math.Min(wide - 40, 640);
        bool all = ReferenceEquals(expandedStats, r) && rows.Count > 0;
        int textH = lines.Sum(l => body.TextHeight(l.Text, text, l.Size, names) + 6) + (note == "" ? 0 : body.TextHeight(note, text, 15, names) + 30);
        var totals = r.Local || r.Unreadable || r.Archive != null ? [] : SwapTotal.For(P, comparable, slot, r.With);
        var hits = r.Local || r.Unreadable || r.Archive != null ? [] : Endurance.For(P, comparable, slot, r.With);
        var defences = r.Local || r.Unreadable || r.Archive != null ? [] : Defence.For(P, comparable, slot, r.With);
        bool weak = Endurance.Weakest(hits) != null, stands;
        // One line at most. The hit already contains the Resistances, so they wait under "All changes".
        if (weak && !all) totals = [];
        stands = totals.Length > 0 || !weak && defences.Length > 0;
        int fixedH = 24 + 38 + (shop ? 26 : 0) + textH + (numbers.Length > 0 ? 70 : 0) + (stands ? 30 : 0) + (weak ? 30 : 0) + (explainable ? 50 : 0) + 38;
        // The verdict takes what the other parts leave, within reason.
        int most = shop ? 72 : 104, tallest = Math.Clamp((int)((room - fixedH) / 1.16), 44, most);
        var (size, high) = body.FitWord(cue.Word, Math.Min(wide - 24, 780), note != "" || all ? Math.Min(tallest, 64) : tallest, 24);
        int height = fixedH + high, y = all ? 0 : Math.Max(0, (room - height) * 45 / 100);
        var orb = body.PlanOrb(cue.Word, cue.Id, signal, slot, numbers.Length, wide, all ? 0 : room, fixedH, numbers.Length > 0 ? 70 : 0);
        if (orb is { } plan) { height = plan.Whole; y = all ? 0 : Math.Max(0, (room - height) * 45 / 100); }

        y += lead;
        if (count > 1)
        {
            void Step(int n) { pendingStageKind = StageTransitionKind.ItemTurn; pendingStageDir = n >= 0 ? 1 : -1; replyIndex = (replyIndex + n + count) % count; RefreshPage(); }
            body.Button("‹", w - 116, 0, 32, () => Step(-1), "quiet", 32);
            body.Center($"{replyIndex + 1} / {count}", w - 84, lead, 52, 24, 15, Soft);
            body.Button("›", w - 32, 0, 32, () => Step(1), "quiet", 32);
            if (y < 30) y = Math.Max(y, height + 30 <= room ? 30 : y);
        }
        int side = count > 1 && y < 34 ? 236 : 40;
        body.Center(Short(Words.WearingNow(slot, current?.Name), 90), x + side / 2, y, wide - side, 24, 15, Muted); y += 24;
        body.Mark(y);
        body.CenterItem((r.TopPick ? Words.TopPick : "") + r.Name, cx, y, wide - (y < 34 && count > 1 ? 236 : 40), shop ? 23 : 27, 36, candidate); y += 38;
        if (shop) { body.Center(r.PriceLabel, x, y - 2, wide, 24, 15, string.IsNullOrWhiteSpace(r.Price) ? Warn : White, true); y += 26; }
        if (orb is { } put) y = body.OrbVerdict(put, cx, y, Cells(numbers));
        else { body.Mark(y, .88f); body.Word(cue.Word, cx, y, size, signal, wide - 8); y += high; }
        body.Mark(y);
        foreach (var l in lines) y = body.CenterText(l.Text, cx, y, text, l.Size, l.Ink, names) + 6;
        if (numbers.Length > 0 && orb is not { Flanks: true })
        {
            y += 4;
            body.Mark(y, 1, body.Columns(Cells(numbers), cx, y, Math.Min(wide, 660)));
            y += 66;
        }
        if (stands) { body.Mark(y); y = body.Outcome(totals, cx, y, Math.Min(wide, 660), 14, weak && !all ? null : defences) + 8; }
        if (weak && !all) { body.Mark(y); y = body.Hits(hits, false, cx, y, Math.Min(wide, 660), 14, defences) + 8; }
        body.Mark(y);
        if (explainable)
        {
            var ask = HeroButton(app.Explaining ? Words.Explaining : Words.ExplainWhy, cx, y + 2, () => _ = app.Explain(r), "");
            ask.Enabled = !app.Explaining;
            y += 50;
        }
        if (note != "")
        {
            y = body.CenterText(note, cx, y + 2, text, 15, explained != "" || openReason ? Soft : Warn, names) + 4;
            if (explained != "") y = body.CenterText(Words.ExplainedBy, cx, y, text, 12, Obsidian.InkGhost) + 4;
        }
        var row = new List<Quiet>();
        if (r.Certainty is double sure && Odak.Judged(r)) row.Add(new(Words.Certainty(sure)));
        if (rows.Count > 0 && (rows.Count > 4 || rows.Any(d => d.Line || d.Current != "" || d.Candidate != "")))
            row.Add(new(all ? Words.FewerDifferences : Words.AllDifferences(rows.Count), () => { expandedStats = all ? null : r; RefreshPage(); }));
        if (ownReason) row.Add(new(Words.ModelReason + (openReason ? "   ▴" : "   ▾"), () => { expandedReason = openReason ? null : r; RefreshPage(); }));
        VendorChip(row);
        DoubtChip(row);
        MoreMenu(row, verdict: true);
        body.Mark(y);
        QuietRow(y, row, out y, cx, wide);
        y = StatusLine(y);
        if (all)
        {
            bool baseline = rows.Any(d => d.Current != "" || d.Candidate != "");
            int table = Math.Min(wide, 760);
            body.Mark(y);
            y = body.DeltaTable(Obsidian.Paired([.. rows.OrderByDescending(d => d.Positive == !Obsidian.LossesFirst(r))]), cx - table / 2, y + 6, table, baseline) + 8;
            if (baseline && rows.Any(d => !d.Line && (d.Current == "" || d.Candidate == ""))) { body.Center(Words.UnknownCells, x, y, wide, 18, 12, Muted); y += 22; }
            if (hits.Length > 0) { body.Mark(y); y = body.Hits(hits, true, cx, y + 6, table) + 8; }
            if (candidate != null && ModTiers.Of(candidate) is { Length: > 0 } tiers) { body.Mark(y); y = body.Tiers(tiers, cx, y + 6, table); }
        }
        return Math.Max(y, railEnd);
    }

    // Compare only unambiguous parsed keys, without reverse-engineering a baseline from a model delta.
    internal static Row CompareValues(Row row, Item? worn, Item? next)
    {
        if (Obsidian.Groups.FirstOrDefault(g => g.Name == row.Label).Of is { } of)
        {
            var each = of.Select(name => CompareValues(row with { Label = name }, worn, next)).ToArray();
            string All(Func<Row, string> of) => each.Any(e => of(e) == "") ? "" : each.Select(of).Distinct().Count() == 1 ? of(each[0]) : string.Join("/", each.Select(e => of(e).TrimEnd('%'))) + (of(each[0]).EndsWith('%') ? "%" : "");
            return row with { Current = All(e => e.Current), Candidate = All(e => e.Candidate) };
        }
        // null: identified item without this stat. Empty: the value cannot be known.
        string? Value(Item? item, string name)
        {
            if (item == null || item.Unidentified) return "";
            if (name.Equals("Weapon DPS", StringComparison.OrdinalIgnoreCase)) return item.Rate > 0 ? F(item.Rate) : item.Weapon ? "" : null;
            string? match = null;
            foreach (var (key, n) in item.Stats)
            {
                if (!ChatDraft.StatName(key).TrimEnd(' ', '%').Equals(name.TrimEnd(' ', '%'), StringComparison.OrdinalIgnoreCase)) continue;
                if (!Item.Res.Contains(key) && ChatDraft.Percent(key) != (row.Delta.Contains('%') || name.EndsWith('%'))) continue;
                if (match != null) return "";
                match = F(n) + (ChatDraft.Percent(key) ? "%" : "");
            }
            return match ?? (Obsidian.Lacks(item, name.TrimEnd(' ', '%')) ? null : "");
        }
        string? before = Value(worn, row.Label), after = Value(next, row.Label);
        // Zero is certain only for a stat that the other item proves the reader knows.
        string Zero(string? other) => string.IsNullOrEmpty(other) ? "" : other.EndsWith('%') ? "0%" : "0";
        return row with { Current = before ?? Zero(after), Candidate = after ?? Zero(before) };
    }
}
