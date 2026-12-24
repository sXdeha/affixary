using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    string searchCopied = "";
    int Doctor()
    {
        if (P.PlanPending)
        {
            Header(Words.Nav[5], P.Name + "   ·   Set " + P.Set, false);
            int at = Nothing(90, Words.PlanRequired, Words.GoalFirstNote);
            HeroButton(Words.PickGoal, W / 2, at, () => Go(3));
            return at + 60;
        }
        var health = BuildHealth.Analyze(P);
        var report = health.Report;
        Header(Words.Nav[5], P.Name + "   ·   " + BuildFit.Model(P) + "   ·   " + Level(P) + "   ·   Set " + P.Set, false);
        body.Button(Words.ShowPanel, W - 140, 2, 140, app.ShowDoctor, "", 30);

        // Full-bleed 4-channel Resistance Telemetry Strip (1px vertical dividers, zero rounded cards)
        // Without a single value or recorded item the strip would be four empty columns.
        bool measured = P.Gear.Count > 0 || report.Defences.Any(r => r.Total != null);
        int stripY = measured ? 80 : -20;
        if (measured) { body.Card(0, stripY - 6, W, 100); body.Mark(stripY - 6); }
        int cellW = (W - 16) / 4;
        int[] stagger = [0, 20, 38, 52];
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
            body.Txt(ChatDraft.StatName(r.Name), tx + 12, stripY + 4, tw - 12, 12, Muted, false, 18);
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
            body.Txt(r.Total == null ? (P.Gear.Count == 0 ? Words.MissingData : Words.GearOnly) : health.Estimated ? Words.CheckTotal : r.Missing > 0 ? r.Missing + Words.PointsShort : Words.Capped,
                tx, stripY + 67, tw, 11, Muted, false, 18);
        }
        lastResRatios = nextRatios; lastResValues = nextValues; lastResInks = nextInks; lastResProfile = P.MemoryId; lastResPage = 5;
        if (anyBarMoves && morphBars)
        {
            pendingReveal = new Rectangle(0, D(stripY + 22), D(W), D(46));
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
            y = body.CenterText(note, W / 2, y + 44, W - 40, 13, homeNoteWarn && homeNote != "" ? Warn : copied ? Good : Muted) + 22;
            homeNote = ""; homeNoteWarn = false;
        }

        // Real problems get a row each. Missing records share one line, the first of them is already the next step.
        var problems = health.Findings.Where(f => f.Score >= Finding.Problem).Take(4).ToArray();
        var records = health.Findings.Skip(problems.Length == 0 ? 1 : 0).Where(f => f.Score < Finding.Problem).Select(f => f.Summary.Split("   ·   ")[0]).ToArray();
        if (problems.Length > 0 || health.Findings.Length == 0)
        {
            body.Label(Words.Nav[5], 0, y, 180);
            body.Txt((health.Estimated ? Words.EstimatedCap : Words.ActiveSetCap) + P.Cap + "%", 186, y - 1, W - 186, 11, Muted, false, 18, true, true);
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
                body.Txt(f.Severity, 16, y + 9, 76, 12, ink, true, 22);
                body.Txt(f.Summary, 96, y + 9, W - 96, 14, White, false, 22);
                y += 40;
            }
            return y;
        }, top: 2, bottom: 2) + 14;
        if (health.Findings.Length == 0) y = body.CenterText(Words.NoUrgentIssuesInThe, W / 2, y, W - 40, 14, Good) + 16;
        if (records.Length > 0) y = body.CenterText(Words.MissingRecords + string.Join("   ·   ", records), W / 2, y, Math.Min(W - 20, 760), 13, Muted) + 18;

        // Slot Priority Matrix
        if (report.Priorities.Count > 0)
        {
            body.Label(Words.SlotPriority, 0, y, 220);
            body.Txt(report.Priorities.Count + Words.Recorded + report.Inferred + Words.Estimated, 224, y - 1, W - 224, 11, Muted, false, 18, true, true);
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
            body.Txt(tentative ? Words.Check : grade, W - 186, y + 10, 92, 13, tentative ? Warn : ink, true, 22, true);
            body.Button(Words.Inspect, W - 80, y + 8, 80, () => app.Review(row.Slot), "", 28);

            var (why, goal) = health.Guidance(P, row);
            if (health.Targets.TryGetValue(row.Slot, out var stats) && !goal.Contains(stats, StringComparison.Ordinal) && !goal.Contains(" için " + stats.Split(',')[0], StringComparison.Ordinal))
                goal = stats + "   ·   " + goal;
            body.Txt(row.Slot + "   ·   " + why, 58, y + 33, W - 150, 13, Muted, false, 20);
            int high = body.TextHeight(goal, W - 62, 13);
            body.WrappedSemantic(goal, 13, new Rectangle(D(58), D(y + 55), D(W - 62), D(high + 4)), Soft, null);
            y += 68 + high;
        }
        return y; }, top: 2, bottom: 2);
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
        return body.CenterText(Words.PrioritiesUseRecordedStatsAnd, W / 2, y + 14, W - 20, 12, Muted) + 14;
    }

    int LootPage()
    {
        Header(Words.Nav[6], (P.PlanPending ? Words.NoPlan : BuildFit.Model(P)) + "   ·   " + (S.PreferGold ? Words.GoldFirst : Words.ShardsFirst) + Words.ThisSession);
        if (app.Recent.Count == 0) return Nothing(90, Words.CopyGearWithCtrlC, Words.ComparisonsUpdateWhenYourGear);
        body.Center(Words.NoPriceChecksOrAutomatic, 0, 70, W, 20, 13, Muted);
        int y = 104;
        return RecentItems(y);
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
                body.Button(Words.Inspect, W - 82, y + 16, 82, () => app.Recheck(item), "", 28);
                string summary = Evaluation.Facts(P, item)?.Reason ?? (fit.Current == null ? Words.NoBaseline : string.Join("  ·  ", new[] { fit.Slot, (fit.Gains + "   " + fit.Losses).Trim() }.Where(t => t != "")));
                body.Txt(summary, 54, y + 33, W - 150, 13, Soft, false, 20);
                y += 62;
            }
            return y;
        }, top: 2, bottom: 2);
        return y + 8;
    }
}
