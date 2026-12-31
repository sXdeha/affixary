using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    // Pages that belong together share one bar at the top, so each of them is a single press away from the others.
    static readonly int[] buildPages = [7, 12, 13, 5, 3], historyPages = [8, 9];
    static int[] Together(int page) => buildPages.Contains(page) ? buildPages : historyPages.Contains(page) ? historyPages : [];
    // Where the content of such a page begins.
    const int TabRoom = 52;
    int BuildTabs()
    {
        int skills = P.Skills.Count(g => !g.Support), fresh = P.CopiedGems.Count;
        string[] names = [Words.TabNext, Words.TabSkills + (fresh > 0 ? "  +" + fresh : skills > 0 ? "  " + skills : ""), Words.TabGuide, Words.Nav[5], Words.TabCharacter];
        Tabs("build", 0, names, Array.IndexOf(buildPages, Page), i => Go(buildPages[i]), 38);
        body.Mark(TabRoom - 8);
        return TabRoom;
    }

    // One next step in the middle. Everything else about the build has its own name on the bar.
    int MemoryPage()
    {
        var memory = new LiveBuild(P);
        var health = P.PlanPending ? null : BuildHealth.Analyze(P);
        var issue = health?.Findings.FirstOrDefault();
        // A missing record and its next step say the same thing, so only the step is shown. A real problem keeps both.
        bool problem = issue is { Score: >= Finding.Problem };
        string slot = health?.TargetSlot ?? "";
        if (!LiveBuild.SlotsFor(P).Contains(slot)) slot = "";
        dockSlot = slot;

        int top = BuildTabs(), cx = W / 2, room = Room - top, art = room >= 400 ? 128 : room >= 330 ? 96 : 72, text = Math.Min(W - 40, 640);
        var title = P.PlanPending ? Words.GoalFirst : slot != "" ? Words.NextUp(slot) : problem ? Words.SomethingToFix : Words.GearFine;
        string lead = P.PlanPending ? Words.GoalFirstNote : problem ? issue!.Summary : slot != "" ? health!.Target : Words.GearFineNote;
        // The title names the slot already.
        if (slot != "" && lead.Split("   ·   ", 2) is [var named, var rest] && (named == slot || slot.StartsWith(named.Split(' ')[0] + " ", StringComparison.Ordinal) && named.EndsWith(" Hand", StringComparison.Ordinal))) lead = rest;
        string step = problem && health!.Target != "" && health.Target != lead ? health.Target : "";
        string doubt = memory.Inferred > 0 ? Words.InferredGearRecords(memory.Inferred) : "";
        Color leadInk = issue is { Score: >= 90 } ? Bad : issue is { Score: >= 65 } ? Warn : Soft;
        int height = art + 14 + 62 + body.TextHeight(lead, text, 16) + 6 + (step == "" ? 0 : body.TextHeight(step, text, 15) + 6) + (doubt == "" ? 0 : 24) + 58;
        int r = Math.Clamp((int)((room - (height - art)) / 2 / Orb.Reach), 34, 88);
        int y = top + Math.Max(0, (room - (height - art) - Sheet.OrbHigh(r)) * 45 / 100);
        body.Flex = new(top + height - art, 34, 88, .45f);
        y = body.OrbAt(new("", 0, Gold, slot), cx, y, r) + 8;
        body.Mark(y);
        body.Headline(cx, y, W - 40, 42, title); y += 62;
        body.Mark(y);
        y = body.CenterText(lead, cx, y, text, 16, problem ? leadInk : Soft) + 6;
        if (step != "") y = body.CenterText(step, cx, y, text, 15, Soft) + 6;
        if (doubt != "") y = body.CenterText(doubt, cx, y, text, 14, Warn) + 6;
        y += 8;
        body.Mark(y);
        if (P.PlanPending) HeroButton(Words.PickGoal, cx, y, () => Go(3));
        else if (slot != "") HeroButton(Words.LookAt(slot), cx, y, () => OpenSlot(slot));
        else if (problem && new BuildIntent(P).Conflict) HeroButton(Words.OpenSkills, cx, y, () => Go(12));
        else if (problem) HeroButton(Words.OpenGaps, cx, y, () => Go(5));
        else HeroButton(Words.InspectClipboard, cx, y, () => app.Inspect(false));
        return y + 50;
    }

    // What the gear gives and what the character has, side by side.
    int StatTable(int y)
    {
        var memory = new LiveBuild(P);
        body.Label(Words.StatsRow, 0, y + 6, W - 150);
        body.Button(Words.EditTotals, W - 136, y, 136, () => Go(3), "", 30);
        return InCard(y + 38, y =>
        {
            var keys = LiveBuild.Keys;
            int left = Math.Clamp(W / 6, 92, 124), cell = (W - left) / keys.Length;
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i], unit = Item.Res.Contains(key) ? "%" : "";
                int kx = left + i * cell, n = memory.Bonus[key];
                body.Txt(key.Split(' ')[0], kx, y + 4, cell - 4, 13, Muted, false, 20, true);
                body.Txt(memory.Worn.Count == 0 ? "?" : n.ToString("+0;-0;0") + unit, kx, y + 30, cell - 4, 14, n == 0 ? Muted : Soft, false, 22, true, true);
                bool has = P.Totals.TryGetValue(key, out int total);
                Color ink = !has ? Muted : Item.Res.Contains(key) ? (total >= P.Cap ? Good : Warn) : White;
                body.Txt(has ? (P.Estimated ? "~" : "") + total + unit : "?", kx, y + 56, cell - 4, 15, ink, true, 24, true, true);
            }
            body.Txt(Words.Gear, 0, y + 30, left - 8, 14, Soft, false, 22);
            body.Txt(Words.Character, 0, y + 56, left - 8, 14, White, true, 24);
            body.Rule(y + 88);
            string note = P.Totals.Count == 0 ? Words.EnterUncappedValuesInBuilds : P.Estimated ? Words.EstimatedAfterASwapCheck : Words.CharacterSheetTotalsResistancesAre;
            return body.CenterText("Cap  " + P.Cap + "%   ·   " + note, W / 2, y + 96, W, 13, Muted) + 2;
        });
    }

    int SkillPage()
    {
        var memory = new LiveBuild(P);
        int y = BuildTabs();
        if (P.Skills.Count == 0 && P.CopiedGems.Count == 0)
        {
            y = Nothing(y, Words.NoSkillsYet, Words.CopyAGemInGame);
            body.Mark(y); HeroButton(Words.AddSkill, W / 2, y, () => EditGem(null)); y += 50;
            if (P.Blade || P.Bow)
            {
                string name = P.Plan.Split('/')[0].Trim();
                body.Mark(y); QuietRow(y, [new(Words.Add + name, () => { P.Track(new Gem(name)); app.SaveSkills(); })], out y);
            }
            return y;
        }

        if (P.CopiedGems.Count > 0)
        {
            body.Label(Words.CopiedGems, 0, y + 6, W - 180);
            if (P.CopiedGems.Count > 1) body.Button(Words.TrackAll, W - 136, y, 136, () => { foreach (var g in P.CopiedGems.ToArray()) P.Track(g); app.SaveSkills(); }, "", 30);
            y = InCard(y + 38, y =>
            {
                foreach (var g in P.CopiedGems)
                {
                    if (g != P.CopiedGems[0]) body.Rule(y);
                    bool update = P.Skills.Any(s => s.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase));
                    GemLine(g, y, W - 208);
                    body.Button(Words.Ignore, W - 82, y + 11, 82, () => { P.CopiedGems.Remove(g); app.SaveSkills(); }, "", 30).AccessibleName = Words.Ignore + ", " + g.Name;
                    body.Button(update ? Words.Update : Words.AddShort, W - 190, y + 11, 100, () => { P.Track(g); app.SaveSkills(); }, "primary", 30).AccessibleName = (update ? Words.Update : Words.AddShort) + ", " + g.Name;
                    y += 52;
                }
                return y;
            }, top: 2, bottom: 2) + 18;
        }

        // What the verdicts should look at first, then the list itself.
        body.Mark(y);
        var owner = P;
        int add = 128, half = Math.Min(300, (W - add - 24) / 2);
        string shownSkill = Words.MainSkill + (P.SelectedSkill == "" ? Words.FromPlan : P.SelectedSkill);
        var skills = P.Skills.Where(g => !g.Support).Select(g => g.Name).ToArray();
        var primary = body.Button(shownSkill + "  ▾", 0, y, half, () => { }, "", 32);
        primary.AccessibleName = Words.MainSkill2; primary.Enabled = skills.Length > 0;
        primary.Click += (_, _) => Choose(id =>
        {
            if (P != owner) return;
            var name = id == 0 ? "" : skills[id - 1];
            if (name == P.PrimarySkill || name != "" && !P.Skills.Any(g => !g.Support && g.Name == name)) return;
            P.PrimarySkill = name; app.SaveSkills();
        }, new[] { Words.FromPlan }.Concat(skills), primary, current: P.PrimarySkill == "" ? 0 : Array.IndexOf(skills, P.PrimarySkill) is >= 0 and var at ? at + 1 : -1);
        var focus = body.Button(Words.Priority + Words.Focus(P.Focus) + "  ▾", half + 8, y, Math.Min(half, 210), () => { }, "", 32);
        focus.AccessibleName = Words.BuildPriority;
        focus.Click += (_, _) => Choose(id =>
        {
            if (P != owner || P.Focus == Profile.Focuses[id]) return;
            P.Focus = Profile.Focuses[id]; app.SaveSkills();
        }, Profile.Focuses.Select(Words.Focus), focus, current: Array.IndexOf(Profile.Focuses, P.Focus));
        body.Button(Words.AddSkill, W - add, y, add, () => EditGem(null), P.CopiedGems.Count == 0 ? "primary" : "", 32);
        y += 46;
        if (P.Skills.Count == 0) return y;
        y = InCard(y, y =>
        {
            bool first = true;
            foreach (var gem in P.Skills.OrderBy(g => g.Support))
            {
                if (!first) body.Rule(y);
                first = false;
                GemLine(gem, y, W - 190);
                body.Button(Words.Edit, W - 172, y + 11, 82, () => EditGem(gem), "", 30).AccessibleName = Words.Edit + ", " + gem.Name;
                body.Button(Words.Remove, W - 82, y + 11, 82, () => { P.Skills.Remove(gem); if (P.PrimarySkill == gem.Name) P.PrimarySkill = ""; app.SaveSkills(); }, "", 30).AccessibleName = Words.Remove + ", " + gem.Name;
                y += 52;
            }
            return y;
        }, top: 2, bottom: 2);
        if (memory.SkillBonuses != "") y = body.CenterText(Words.FromGear + memory.SkillBonuses, W / 2, y + 12, W - 20, 14, Good) + 6;
        return y + 8;
    }
    // The name of a gem with its facts below it. The main skill carries a filled stone.
    void GemLine(Gem gem, int y, int w)
    {
        bool main = !gem.Support && gem.Name == P.SelectedSkill;
        body.Dot(4, y + 21, 9, gem.Support ? Muted : main ? Gold : Obsidian.Mix(Gold, Black, .35f));
        body.Txt(gem.Name, 26, y + 5, w - 26, 16, White, true, 24);
        string facts = string.Join("   ·   ", new[] { main ? Words.MainSkill2 : gem.Support ? "Support" : "", gem.Level > 0 ? "Level " + gem.Level : "", gem.Requirements == "" ? "" : Words.NeedsText(gem.Requirements) }.Where(t => t != ""));
        body.Txt(facts == "" ? "Skill" : facts, 26, y + 28, w - 26, 13, Soft, false, 20);
    }

    int GuidePage()
    {
        int y = BuildTabs();
        if (P.TargetBuild is not { HasData: true })
        {
            y = Nothing(y, Words.NoGuideTitle, Words.NoGuideNote);
            body.Mark(y); HeroButton(Words.AddGuideShort, W / 2, y, () => OpenGuideDialog(false));
            return y + 52;
        }
        if (!P.PlanPending && BuildHealth.Analyze(P).Progress is { } live)
        {
            if (live.Priorities.Length > 0) y = body.CenterText(Words.StillMissing + string.Join("   ·   ", live.Priorities), W / 2, y, Math.Min(W - 20, 760), 15, White) + 6;
            y += 6;
        }
        return InCard(y, y => RenderTargetBuildSection(y + 6)) + 8;
    }

    int RenderTargetBuildSection(int y)
    {
        var tb = P.TargetBuild;
        if (tb == null || !tb.HasData) return y;

        var conflicts=tb.DetectConflicts(P);
        Color dotColor = tb.Verified && conflicts.Count==0 && tb.Warnings.Count == 0 ? Good : Warn;
        body.Dot(0, y + 7, 8, dotColor);
        string title = string.IsNullOrWhiteSpace(tb.Title) ? Words.TargetBuildHeading : Words.TargetBuildHeading + "  ·  " + tb.Title;
        int again = body.Measure(Words.ReanalyzeGuide, 14) + 30, change = body.Measure(Words.EditGuide, 14) + 30, drop = body.Measure(Words.RemoveGuide, 14) + 30, actionBlockW = again + change + drop + 16;
        body.Txt(title, 16, y, W - actionBlockW - 24, 15, White, true, 24);

        var metaParts = new List<string> { tb.AnalyzerProvider == PobCode.Source ? PobCode.Source : Words.BlueprintSourceLabel(tb.SourceKind) };
        if (!string.IsNullOrWhiteSpace(tb.Class) || !string.IsNullOrWhiteSpace(tb.Ascendancy))
            metaParts.Add(string.Join(" / ", new[] { tb.Class, tb.Ascendancy }.Where(x => !string.IsNullOrWhiteSpace(x))));
        if (!string.IsNullOrWhiteSpace(tb.GameVersion)) metaParts.Add("PoE 2 " + tb.GameVersion);
        if (tb.AnalyzedAt is DateTimeOffset at) metaParts.Add(at.ToLocalTime().ToString("dd MMM HH:mm", Words.Culture));
        metaParts.Add(tb.Verified ? Words.BlueprintVerified : Words.BlueprintNeedsReview);
        body.Txt(string.Join("  ·  ", metaParts), 16, y + 32, W - 20, 13, Muted, false, 20);

        body.Button(Words.EditGuide, W - actionBlockW, y - 3, change, () => OpenGuideDialog(true), "", 30);
        body.Button(Words.ReanalyzeGuide, W - drop - 8 - again, y - 3, again, () => OpenGuideDialog(false), "", 30);
        body.Button(Words.RemoveGuide, W - drop, y - 3, drop, () =>
        {
            if (OdakDialog.Show(this, Words.RemoveGuideConfirm, Words.TargetBuildHeading, MessageBoxButtons.OKCancel) == DialogResult.OK)
                app.SaveTargetBuild(null);
        }, "", 30);

        var stage = tb.ResolveProgression(P);
        bool mismatch = (tb.Class.Length > 0 && P.Class.Length > 0 && !tb.Class.Equals(P.Class, StringComparison.OrdinalIgnoreCase))
            || (tb.Ascendancy.Length > 0 && P.Ascendancy.Length > 0 && !tb.Ascendancy.Equals(P.Ascendancy, StringComparison.OrdinalIgnoreCase));
        bool unknown = P.PlanPending || tb.Class.Length == 0 || P.Class.Length == 0;
        string fit = mismatch ? Words.CompareClass : unknown ? Words.UnknownClass : Words.MatchedClass;
        string phase = stage.Certain ? stage.StageLabel : Words.UncertainStage;
        // Only the part that is open gets the color of a question.
        Color fitInk = mismatch || unknown ? Warn : Soft, phaseInk = stage.Certain ? Soft : Warn;
        string both = fit + "   ·   " + phase; int lead = body.Measure(fit + "   ·   ", Odak.Body), rowY = y + 84;
        if (fitInk != phaseInk && lead + body.Measure(phase, Odak.Body) + 8 <= W - 24)
        {
            body.Txt(fit, 16, y + 54, lead + 4, Odak.Body, fitInk, false, 22);
            body.Txt(phase, 16 + lead, y + 54, W - 24 - lead, Odak.Body, phaseInk, false, 22);
        }
        else rowY = Math.Max(rowY, Paragraph(both, 16, y + 54, W - 24, Odak.Body, fitInk == Warn || phaseInk == Warn ? Warn : Soft) + 12);
        if (tb.PrimarySkills.Count > 0)
        {
            // The names stand in the list below, so only the ones that are still missing are told here.
            var absent = tb.PrimarySkills.Where(name => !P.Skills.Any(g => !g.Support && Gem.Same(name, g.Name))).ToArray();
            rowY = Paragraph(Words.GuideSkillCount(tb.PrimarySkills.Count - absent.Length, tb.PrimarySkills.Count) + (absent.Length > 0 ? Words.GuideSkillsMissing(absent.Take(3)) : ""),
                16, rowY, W - 24, Odak.Note, Soft) + 12;
        }
        if (tb.Warnings.Count > 0)
            rowY = Paragraph(string.Join("  ·  ", tb.Warnings.Take(2)), 16, rowY, W - 24, Odak.Note, Warn) + 8;
        var rows = new List<(string Label, string Value, Color ValueColor)>();
        void AddRow(string label, IEnumerable<string> values, Color? color = null)
        {
            var items = values.Where(v => !string.IsNullOrWhiteSpace(v)).ToArray();
            if (items.Length > 0) rows.Add((label, string.Join(", ", items), color ?? Soft));
        }

        if (tb.PrimarySkills.Count + tb.SupportGems.Count > 0)
            rows.Add((Words.BpShortSkills, string.Join("   ·   ", new[] { string.Join(", ", tb.PrimarySkills), tb.SupportGems.Count > 0 ? Words.GuideSupports(tb.SupportGems) : "" }.Where(t => t != "")), White));
        AddRow(Words.BpShortScaling, tb.DamageScaling);
        AddRow(Words.BpShortPriorities, tb.StatPriorities);
        AddRow(Words.BpShortDefenses, tb.DefensiveRequirements);
        AddRow(Words.BpShortUniques, tb.UniqueDependencies, Warn);
        AddRow(Words.BpShortGear, tb.RequiredGear.Concat(tb.OptionalGear));
        if (!string.IsNullOrWhiteSpace(tb.LevelingGoal)) rows.Add((Words.BpShortLeveling, tb.LevelingGoal, Soft));
        if (!string.IsNullOrWhiteSpace(tb.EndgameGoal)) rows.Add((Words.BpShortEndgame, tb.EndgameGoal, White));
        AddRow(Words.BpShortVariants, tb.Variants);
        AddRow(Words.BpShortAvoid, tb.AvoidStats, Bad);
        AddRow(Words.BpShortSynergies, tb.Synergies);

        int labelW = 112;
        foreach (var (label, value, color) in rows)
        {
            body.Txt(label, 0, rowY + 7, labelW, 13, Muted, true, 20, foot: body.Foot(Odak.Body));
            int nextY = Paragraph(value, labelW + 10, rowY + 7, W - labelW - 12, Odak.Body, color);
            rowY = Math.Max(rowY + 32, nextY + 7);
        }
        return rowY;
    }

    void OpenGuideDialog(bool editOnly)
    {
        using var dialog = new BuildGuideDialog(app, P.TargetBuild, editOnly);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Result != null)
            app.SaveTargetBuild(dialog.Result);
    }

    void EditGem(Gem? old)
    {
        var owner = P;
        using var dialog = new Form
        {
            Text = old == null ? Words.AddSkill : Words.EditSkill, StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = Obsidian.Void, AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(D(450), D(272))
        };
        var s = new Sheet(UiDpi, Obsidian.Void) { W = 402, Bounds = new Rectangle(D(24), D(18), D(402), D(240)) };
        dialog.Controls.Add(s); Backdrop.Behind(dialog, s, 60); dialog.Shown += (_, _) => Dark(dialog);
        var name = s.Field(Words.Name, old?.Name ?? "", 0, 0, 287, 64);
        var level = s.Field("Gem level", old is { Level: > 0 } ? old.Level.ToString() : "", 299, 0, 103, 3, false, true);
        var needs = s.Field(Words.RequirementsOptionalEGDex, old?.Requirements ?? "", 0, 64, 402, 80, false, true);
        var support = s.Check("Support gem", old?.Support ?? false, 0, 130, 210);
        var error = s.Add(new Label { Font = s.FontAt(12), ForeColor = Warn, BackColor = Color.Transparent }, 0, 164, 402, 22);
        var cancel = s.Button(Words.Cancel2, 186, 202, 100, dialog.Close, "", 30);
        dialog.CancelButton = cancel;
        dialog.AcceptButton = s.Button(Words.Save, 294, 202, 108, () =>
        {
            int n = 0;
            if (level.Text.Trim() != "" && (!int.TryParse(level.Text, out n) || n is < 1 or > 100)) { error.Text = Words.CheckTheLevelOrLeave; return; }
            var gem = new Gem(Gem.Plain(name.Text.Trim()), n, support.Checked, needs.Text.Trim());
            if (old != null && gem.Support == old.Support && gem.Name.Equals(old.Name, StringComparison.OrdinalIgnoreCase)) gem = gem with { Tags = old.Tags };
            if (!gem.Valid) { error.Text = Words.CheckTheNameAndRequirements; return; }
            if (owner != P) { dialog.Close(); return; }
            if (P.Skills.Any(g => g != old && g.Name.Equals(gem.Name, StringComparison.OrdinalIgnoreCase))) { error.Text = Words.AlreadyTrackedEditTheExisting; return; }
            if (old != null)
            {
                if (P.PrimarySkill == old.Name) P.PrimarySkill = gem.Support ? "" : gem.Name;
                P.Skills.Remove(old);
            }
            P.Track(gem);
            dialog.DialogResult = DialogResult.OK;
        }, "primary", 30);
        if (dialog.ShowDialog(this) == DialogResult.OK) app.SaveSkills();
    }
}
