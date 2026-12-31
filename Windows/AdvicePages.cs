using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    string searchCopied = "";
    int Doctor()
    {
        if (P.PlanPending)
        {
            int at = Nothing(BuildTabs(), Words.PickGoalFirst, Words.GoalFirstNote);
            HeroButton(Words.PickGoal, W / 2, at, () => Go(3));
            return at + 60;
        }
        var health = BuildHealth.Analyze(P);
        var report = health.Report;
        BuildTabs();

        // Without a single value or recorded item the strip would be four empty columns.
        bool measured = P.Gear.Count > 0 || report.Defences.Any(r => r.Total != null);
        int stripY = measured ? TabRoom + 6 : TabRoom - 100;
        if (measured) { body.Card(0, stripY - 6, W, 100); body.Mark(stripY - 6); }
        int cellW = (W - 16) / 4;
        int[] stagger = [0, 70, 140, 210];
        var nextRatios = new float[4];
        var nextValues = new int[4];
        var nextInks = new Color[4];
        bool sameDoctorView = lastResRatios != null && lastResProfile == P.MemoryId && lastResPage == 5;
        bool morphBars = !navFromKeyboard && ActionButton.Motion;
        bool anyBarMoves = false;
        for (int j = 0; measured && j < 4; j++)
        {
            int tx = 18 + j * cellW, tw = cellW - 20;
            var r = report.Defences[j];
            var ink = r.Total == null || health.Estimated ? Muted : r.Missing >= 40 && j != 3 ? Bad : r.Missing > 0 ? Warn : Good;
            body.Dot(tx, stripY + 10, 6, Obsidian.StatCategoryColor(r.Name));
            body.Txt(S.CompactView ? ChatDraft.StatName(r.Name).Replace(" Resistance", " Res") : ChatDraft.StatName(r.Name), tx + 12, stripY + 3, cellW - 14, S.CompactView ? 13 : 14, Soft, false, 20);
            bool hasTotal = r.Total is int;
            int totalVal = r.Total ?? 0;
            float targetRatio = hasTotal && totalVal > 0 ? (float)Math.Clamp((double)totalVal / Math.Max(1, r.Cap), 0, 1) : 0f;
            nextRatios[j] = targetRatio; nextValues[j] = totalVal; nextInks[j] = ink;
            bool carryPrev = sameDoctorView || (lastResRatios != null && lastResProfile != P.MemoryId);
            float fromRatio = !morphBars ? targetRatio : carryPrev ? lastResRatios![j] : 0f;
            int fromVal = !morphBars ? totalVal : carryPrev && lastResValues != null ? lastResValues[j] : 0;
            Color? fromInk = carryPrev && lastResInks != null ? lastResInks[j] : null;
            if (MathF.Abs(targetRatio - fromRatio) > 0.005f || (hasTotal && fromVal != totalVal)) anyBarMoves = true;
            if (!hasTotal)
                body.Txt(P.Gear.Count == 0 ? "—" : r.Gear.ToString("+0;-0;0") + "%", tx, stripY + 26, tw, 22, ink, true, 30, false, true);
            body.AnimatedBar(tx, stripY + 58, tw, 5, fromRatio, targetRatio, ink, Obsidian.Rail, stagger[j],
                drawValue: hasTotal, fromVal: fromVal, toVal: totalVal, valPrefix: health.Estimated ? "~" : "",
                valX: tx, valY: stripY + 26, valW: tw, valSize: 22, valRight: false, fromInk: fromInk);
            body.Txt(r.Total == null ? (P.Gear.Count == 0 ? Words.MissingData : Words.GearOnly) : health.Estimated ? Words.CheckTotal : r.Missing > 0 ? Words.PointsShort(r.Missing.Value) : Words.Capped,
                tx, stripY + 67, tw, 13, Muted, false, 18);
        }
        lastResRatios = nextRatios; lastResValues = nextValues; lastResInks = nextInks; lastResProfile = P.MemoryId; lastResPage = 5;
        if (anyBarMoves && morphBars)
        {
            pendingReveal = new Rectangle(0, D(stripY + 22), body.Width, D(46));
            pendingRevealMs = stagger[^1] + Obsidian.DurBarMs;
        }

        // The next target is the one sentence of this page.
        int y = stripY + 110;
        body.Mark(y);
        body.Center(FocusArt.Caption(Words.NEXTTARGET), 0, y, W, 20, 13, Gold, true);
        y = body.CenterText(health.Target, W / 2, y + 24, Math.Min(W - 40, 680), 18, White) + 20;
        // The gaps above as a text for the vendor's own search box. No service is asked.
        if (VendorSearch.For(P, health) is { } search)
        {
            bool copied = searchCopied == search.Text;
            searchCopied = "";
            HeroButton(Words.SearchCopy, W / 2, y - 4, () =>
            {
                searchCopied = search.Text;
                CopyOut(search.Text);
                if (homeNoteWarn) { searchCopied = ""; RefreshPage(); }
            });
            string note = homeNoteWarn && homeNote != "" ? homeNote : copied ? Words.SearchCopied : Words.SearchWants(search.Wants);
            y = body.CenterText(note, W / 2, y + 44, W - 40, 14, homeNoteWarn && homeNote != "" ? Warn : copied ? Good : Muted) + 22;
            homeNote = ""; homeNoteWarn = false;
        }

        // Real problems get a row each. Missing records share one line, the first of them is already the next step.
        // The bars at the top show every open resistance and the slots below tell their own problem, so the list repeats neither.
        var shown = report.Defences.Where(r => r.Missing > 0).Select(r => Words.PointsShort2(ChatDraft.StatName(r.Name), r.Total, r.Missing)).Concat(report.Priorities.Select(row => health.Guidance(P, row).Why)).ToHashSet();
        var problems = health.Findings.Where(f => f.Score >= Finding.Problem && !shown.Contains(f.Summary)).Take(4).ToArray();
        var records = health.Findings.Skip(health.Findings.Any(f => f.Score >= Finding.Problem) ? 0 : 1).Where(f => f.Score < Finding.Problem).Select(f => f.Summary.Split("   ·   ")[0]).ToArray();
        if (problems.Length > 0 || health.Findings.Length == 0)
        {
            body.Label(Words.ToFix, 0, y, 180);
            body.Txt((health.Estimated ? Words.EstimatedCap : Words.ActiveSetCap) + P.Cap + "%", 186, y, W - 186, 13, Muted, false, 18, true, true, foot: body.Foot(13, 18, true, true));
            y += 26;
        }
        if (problems.Length > 0) y = InCard(y, y =>
        {
            for (int i = 0; i < problems.Length; i++)
            {
                var f = problems[i];
                if (i > 0) body.Rule(y);
                Color ink = f.Score >= 90 ? Bad : f.Score >= 65 ? Warn : Obsidian.Info;
                body.Dot(0, y + 17, 7, ink);
                body.Txt(f.Severity, 16, y + 9, 78, 13, ink, true, 22, foot: body.Foot(14, 22));
                body.Txt(f.Summary, 96, y + 9, W - 96, 14, White, false, 22);
                y += 40;
            }
            return y;
        }, top: 2, bottom: 2) + 14;
        if (health.Findings.Length == 0) y = body.CenterText(Words.NoUrgentIssuesInThe, W / 2, y, W - 40, 14, Good) + 16;
        if (records.Length > 0) y = body.CenterText(Words.MissingRecords + string.Join("   ·   ", records), W / 2, y, Math.Min(W - 20, 760), 14, Muted) + 18;

        // Slot Priority Matrix
        if (report.Priorities.Count > 0)
        {
            body.Label(Words.SlotPriority, 0, y, 220);
            body.Txt(report.Priorities.Count + Words.Recorded + (report.Inferred > 0 ? "   ·   " + report.Inferred + Words.Estimated : ""), 224, y, W - 224, 13, Muted, false, 18, true, true, foot: body.Foot(13, 18, true, true));
            y += 26;
        }
        if (report.Priorities.Count > 0) y = InCard(y, y => {
        bool first = true;
        foreach (var row in report.Priorities.OrderByDescending(row => row.Slot == health.TargetSlot)
            .ThenByDescending(row => health.Findings.Where(f => f.Slot == row.Slot).Select(f => f.Score).DefaultIfEmpty(0).Max()))
        {
            if (!first) body.Rule(y);
            first = false;
            var ink = FitInk(row.Fit);
            body.SlotArt(row.Slot, 0, y + 14, 40);
            body.ItemTitle(row.Name, 58, y + 9, W - 250, 16, 24);
            string grade = FitGrade(row.Fit);
            bool tentative = P.Sources.GetValueOrDefault(row.Slot) == AutoGear.Drop || row.Fit.Estimated;
            body.Txt(tentative ? Words.Check : grade, W - 186, y + 9, 92, 13, tentative ? Warn : ink, true, 24, true, foot: Foot(body.ItemFont(16), D(24)));
            body.Button(Words.Inspect, W - 80, y + 8, 80, () => app.Review(row.Slot), "", 28).AccessibleName = Words.Inspect + ", " + row.Slot;

            var (why, goal) = health.Guidance(P, row);
            // The sentence at the top is the goal of this row. It is not told twice.
            bool told = row.Slot == health.TargetSlot && goal == health.Target;
            string rest = told ? "" : goal;
            if (health.Targets.TryGetValue(row.Slot, out var stats) && !goal.Contains(stats, StringComparison.Ordinal) && !goal.Contains(Words.Listed(stats), StringComparison.Ordinal) && !goal.Contains(" için " + stats.Split(',')[0], StringComparison.Ordinal))
                rest = told ? stats : stats + "   ·   " + goal;
            // The name and the slot stand above and beside it already.
            if (why == Words.ContributesLittleToYourPlan(row.Slot, row.Name)) why = Words.ContributesLittle;
            else if (why.StartsWith(row.Slot + "   ·   ", StringComparison.Ordinal)) why = why[(row.Slot.Length + 7)..];
            body.Txt(row.Slot + "   ·   " + why, 58, y + 33, W - 150, 13, Muted, false, 20);
            int high = body.TextHeight(rest, W - 62, 13);
            if (rest != "") body.WrappedSemantic(rest, 13, new Rectangle(D(58), D(y + 55), D(W - 62), D(high + 4)), Soft, null);
            y += 68 + high;
        }
        return y; }, top: 2, bottom: 2);
        y = StatTable(y + 14);
        var absent = health.Targets.Where(x => !P.Gear.ContainsKey(x.Key)).ToArray();
        if (absent.Length > 0)
        {
            body.Label(Words.SlotTargets, 0, y + 16, W); y += 42;
            y = InCard(y, y =>
            {
                foreach (var entry in absent)
                {
                    body.SlotArt(entry.Key, 0, y + 2, 24);
                    body.Txt(entry.Key, 36, y + 4, 76, 13, White, true, 20);
                    body.Txt(entry.Value, 116, y + 4, W - 116, 13, Soft, false, 20);
                    y += 30;
                }
                return y;
            });
        }
        return body.CenterText(Words.PrioritiesUseRecordedStatsAnd, W / 2, y + 14, W - 20, 13, Muted) + 14;
    }

    int RecentItems(int y)
    {
        y = InCard(y, y =>
        {
            bool first = true;
            foreach (var item in app.Recent.Where(i => Named(i.Name)))
            {
                var all = Compare.All(P, item);
                var fit = all.FirstOrDefault(r => Slots.Shared(r.Slot) || Slots.Set(r.Slot) == P.Set) ?? all[0];
                if (!first) body.Rule(y);
                first = false;
                body.SlotArt(fit.Slot, 0, y + 12, 36);
                body.ItemTitle(item.Name, 54, y + 9, W - 150, 16, 24, item);
                body.Button(Words.Inspect, W - 82, y + 16, 82, () => app.Recheck(item), "", 28).AccessibleName = Words.Inspect + ", " + item.Name;
                string summary = Evaluation.Facts(P, item)?.Reason ?? (fit.Current == null ? Words.NoBaseline : string.Join("  ·  ", new[] { fit.Slot, (fit.Gains + "   " + fit.Losses).Trim() }.Where(t => t != "")));
                body.Txt(summary, 54, y + 33, W - 150, 13, Soft, false, 20);
                y += 62;
            }
            return y;
        }, top: 2, bottom: 2);
        return y + 8;
    }
}
