using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    bool guideOpen, statsOpen, skillsOpen;
    string jumpTo = "";
    #if VERIFY_UI
    internal void PreviewDetails(bool open) => guideOpen = statsOpen = skillsOpen = open;
    #endif
    // One next step in the middle, three quiet doors below it. Whatever is opened lies under them.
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
        bool open = guideOpen && P.TargetBuild is { HasData: true } || statsOpen || skillsOpen;

        int cx = W / 2, room = Room, art = open ? 84 : room >= 400 ? 128 : room >= 330 ? 96 : 72, text = Math.Min(W - 40, 640);
        var title = P.PlanPending ? Words.GoalFirst : slot != "" ? Words.NextUp(slot) : Words.GearFine;
        string lead = P.PlanPending ? Words.GoalFirstNote : problem ? issue!.Summary : slot != "" ? health!.Target : Words.GearFineNote;
        string step = problem && health!.Target != "" && health.Target != lead ? health.Target : "";
        string doubt = memory.Inferred > 0 ? Words.InferredGearRecords(memory.Inferred) : "";
        Color leadInk = issue is { Score: >= 90 } ? Bad : issue is { Score: >= 65 } ? Warn : Soft;
        int height = art + 14 + 56 + body.TextHeight(lead, text, 16) + 6 + (step == "" ? 0 : body.TextHeight(step, text, 14) + 6) + (doubt == "" ? 0 : 24) + 66 + 36;
        int y = open ? 4 : Math.Max(0, (room - height) * 45 / 100);
        if (Orb.On)
        {
            int r = Math.Clamp((int)((room - (height - art)) / 2 / Orb.Reach), 34, open ? 46 : 88);
            y = open ? 0 : Math.Max(0, (room - (height - art) - Sheet.OrbHigh(r)) * 45 / 100);
            body.Flex = new(height - art, 34, open ? 46 : 88, open ? 0 : .45f);
            y = body.OrbAt(new("", 0, Gold, slot), cx, y, r) + 8;
        }
        else
        {
            if (slot != "") body.SlotArt(slot, cx - art / 2, y, art); else body.LensCoreAt(cx - art / 2 + 14, y + 14, art - 28, LensState.Idle);
            y += art + 14;
        }
        body.Mark(y);
        body.Headline(cx, y, W - 40, open ? 34 : 42, title); y += 56;
        body.Mark(y);
        y = body.CenterText(lead, cx, y, text, 16, problem ? leadInk : Soft) + 6;
        if (step != "") y = body.CenterText(step, cx, y, text, 14, Muted) + 6;
        if (doubt != "") y = body.CenterText(doubt, cx, y, text, 13, Warn) + 6;
        y += 8;
        body.Mark(y);
        if (P.PlanPending) HeroButton(Words.PickGoal, cx, y, () => Go(3));
        else if (slot != "") HeroButton(Words.LookAt(slot), cx, y, () => OpenSlot(slot));
        else HeroButton(Words.InspectClipboard, cx, y, () => app.Inspect(false));
        y += 58;

        void Toggle(string which, bool on)
        {
            if (which == "skills") skillsOpen = on; else if (which == "guide") guideOpen = on; else statsOpen = on;
            jumpTo = on ? which : "";
            RefreshPage();
        }
        int skillCount = P.Skills.Count(g => !g.Support);
        var guide = P.TargetBuild is { HasData: true } known ? known : null;
        bool uncertain = guide != null && (guide.DetectConflicts(P).Count > 0 || guide.Warnings.Count > 0 || !guide.Verified);
        var res = Item.Res.Where(P.Totals.ContainsKey).ToArray();
        int low = res.Count(k => P.Totals[k] < P.Cap && k != "Chaos res");
        // Capped is a statement about all three elements.
        bool gaps = Item.Res.Any(k => k != "Chaos res" && !P.Totals.ContainsKey(k));
        var row = new List<Quiet>
        {
            new(skillCount == 0 ? Words.AddSkillShort : Words.SkillCount(skillCount), () => Toggle("skills", !skillsOpen), skillsOpen ? White : P.CopiedGems.Count > 0 ? Good : null, Words.SkillsSupports),
            new(guide == null ? Words.AddGuideShort : string.IsNullOrWhiteSpace(guide.Title) ? Words.GuideRow : Short(guide.Title, 30),
                () => { if (guide == null) OpenGuideDialog(false); else Toggle("guide", !guideOpen); }, guideOpen && guide != null ? White : uncertain ? Warn : null, Words.GuideRow),
            new(low > 0 ? Words.ResistsShort(low) : gaps ? Words.EnterResists : Words.ResistsFine,
                () => { if (P.Totals.Count == 0) { profileMore = true; Go(3); } else Toggle("stats", !statsOpen); }, statsOpen ? White : gaps || low > 0 ? Warn : null, Words.StatsRow),
        };
        if (!P.PlanPending) row.Add(new(Words.GapsRow, () => Go(5)));
        body.Mark(y);
        QuietRow(y, row, out y);

        int skillTop = 0, guideTop = 0, statTop = 0;
        if (skillsOpen) { skillTop = y + 14; body.Mark(skillTop); y = SkillSection(skillTop, memory); }
        if (guideOpen && guide != null)
        {
            guideTop = y + 18;
            body.Rule(guideTop - 8);
            y = guideTop + 6;
            if (health?.Progress is { } live)
            {
                if (live.Priorities.Length > 0)
                    y = Paragraph((Words.English ? "Priorities   " : "Öncelikler   ") + string.Join("   ·   ", live.Priorities), 0, y, W, Odak.Note, Soft) + 8;
                if (live.Phase is { } phase && live.Trusted)
                {
                    string phaseName = phase.Certain ? phase.StageLabel : Words.English ? "Phase unconfirmed" : "Aşama belirsiz";
                    string line = live.Goal != "" ? phaseName + "   ·   " + live.Goal : phaseName;
                    if (live.Unconfirmed.Length > 0) line += (Words.English ? "   ·   Not recorded: " : "   ·   Kayıtlarda yok: ") + live.Unconfirmed[0];
                    y = Paragraph(line, 0, y, W, Odak.Note, Soft) + 14;
                }
            }
            y = RenderTargetBuildSection(y) + 8;
        }
        if (statsOpen) { statTop = y + 18; y = StatSection(statTop, memory); }

        int goal = jumpTo switch { "skills" => skillTop, "guide" => guideTop, "stats" => statTop, _ => 0 };
        jumpTo = "";
        if (goal > 0 && IsHandleCreated && Visible)
        {
            var expected = P;
            BeginInvoke(() => { if (!IsDisposed && Page == 7 && P == expected) GlideTo(Math.Max(0, goal - 60)); });
        }
        return y;
    }

    int StatSection(int y, LiveBuild memory)
    {
        body.Rule(y - 8);
        body.Txt(Words.StatsRow, 0, y + 4, W - 140, 20, White, true, 30);
        body.Button(Words.EditTotals, W - 124, y + 4, 124, () => { profileMore = true; Go(3); }, "quiet", 28);
        y += 48;
        int[] stagger = [0, 20, 38, 52];
        var nextRatios = new float[Item.Res.Length];
        var nextValues = new int[Item.Res.Length];
        var nextInks = new Color[Item.Res.Length];
        bool sameBuildView = lastResRatios != null && lastResProfile == P.MemoryId && lastResPage == 7;
        bool morphBars = !navFromKeyboard && ActionButton.Motion;
        bool anyBarMoves = false;
        int cellW = (W + 28) / 4, barTop = y;
        for (int i = 0; i < Item.Res.Length; ++i)
        {
            string key = Item.Res[i];
            bool known = P.Totals.TryGetValue(key, out var amount);
            int bx = i * cellW, width = cellW - 28;
            Color ink = !known || P.Estimated ? Muted : amount >= P.Cap ? Good : P.Cap - amount >= 40 && key != "Chaos res" ? Bad : Warn;
            body.Txt(key.Split(' ')[0], bx, y, width - 66, 14, Soft);
            float targetRatio = known && amount > 0 ? (float)Math.Min(1.0, amount / (double)Math.Max(P.Cap, 1)) : 0f;
            nextRatios[i] = targetRatio;
            nextValues[i] = known ? amount : 0;
            nextInks[i] = ink;
            bool carryPrev = sameBuildView || (lastResRatios != null && lastResProfile != P.MemoryId);
            float fromRatio = !morphBars ? targetRatio : carryPrev ? lastResRatios![i] : 0f;
            int fromVal = !morphBars ? nextValues[i] : carryPrev && lastResValues != null ? lastResValues[i] : 0;
            Color? fromInk = carryPrev && lastResInks != null ? lastResInks[i] : null;
            if (MathF.Abs(targetRatio - fromRatio) > 0.005f || (known && fromVal != amount)) anyBarMoves = true;
            if (!known) body.Txt("?", bx + width - 64, y, 64, 14, ink, true, 24, true);
            body.AnimatedBar(bx, y + 30, width, 5, fromRatio, targetRatio, ink, Obsidian.Well,
                stagger[i], drawValue: known, fromVal: fromVal, toVal: amount, valPrefix: P.Estimated ? "~" : "",
                valX: bx + width - 64, valY: y, valW: 64, valSize: 15, valRight: true, fromInk: fromInk);
        }
        lastResRatios = nextRatios; lastResValues = nextValues; lastResInks = nextInks; lastResProfile = P.MemoryId; lastResPage = 7;
        if (anyBarMoves && morphBars)
        {
            pendingReveal = new Rectangle(0, D(barTop - 2), D(W + 4), D(44));
            pendingRevealMs = stagger[^1] + Obsidian.DurBarMs;
        }
        y += 54;
        var keys = LiveBuild.Keys;
        int left = Math.Clamp(W / 6, 86, 112), cell = (W - left) / keys.Length;
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i], unit = Item.Res.Contains(key) ? "%" : "";
            int kx = left + i * cell;
            body.Txt(key.Split(' ')[0], kx, y, cell - 4, 12, Muted, false, 20, true);
            int n = memory.Bonus[key];
            body.Txt(memory.Worn.Count == 0 ? "?" : n.ToString("+0;-0;0") + unit, kx, y + 26, cell - 4, 13, n == 0 ? Dim : Soft, false, 22, true, true);
            bool has = P.Totals.TryGetValue(key, out int total);
            Color ink = !has ? Dim : Item.Res.Contains(key) ? (total >= P.Cap ? Good : Warn) : White;
            body.Txt(has ? (P.Estimated ? "~" : "") + total + unit : "?", kx, y + 52, cell - 4, 14, ink, true, 24, true, true);
        }
        body.Txt(Words.Gear, 0, y + 26, left - 8, 13, Muted, false, 22);
        body.Txt(Words.Character, 0, y + 52, left - 8, 13, White, true, 24);
        body.Txt("Cap  " + P.Cap + "%   ·   " + (P.Totals.Count == 0 ? Words.EnterUncappedValuesInBuilds :
            P.Estimated ? Words.EstimatedAfterASwapCheck : Words.CharacterSheetTotalsResistancesAre), 0, y + 84, W, 12, Muted);
        return y + 112;
    }

    int SkillSection(int skillTop, LiveBuild memory)
    {
        body.Rule(skillTop - 4);
        body.Txt(Words.SkillsSupports, 0, skillTop + 8, W - 140, 20, White, true, 30);
        body.Button(Words.AddSkill, W - 124, skillTop + 8, 124, () => EditGem(null), "", 30);
        skillTop += 18;
        var owner = P;
        var focus = body.Button(Words.Priority + Words.Focus(P.Focus) + "  ▾", 0, skillTop + 28, 184, () => { }, "", 28);
        focus.AccessibleName = Words.BuildPriority;
        focus.Click += (_, _) => Choose(id =>
        {
            if (P != owner || P.Focus == Profile.Focuses[id]) return;
            P.Focus = Profile.Focuses[id]; app.SaveSkills();
        }, Profile.Focuses.Select(Words.Focus), focus);

        var skills = P.Skills.Where(g => !g.Support).Select(g => g.Name).ToArray();
        var primary = body.Button(Words.MainSkill + (P.SelectedSkill == "" ? Words.FromPlan : P.SelectedSkill) + "  ▾", 192, skillTop + 28, Math.Min(W - 192, 340), () => { }, "", 28);
        primary.AccessibleName = Words.MainSkill2; primary.Enabled = skills.Length > 0;
        primary.Click += (_, _) => Choose(id =>
        {
            if (P != owner) return;
            var name = id == 0 ? "" : skills[id - 1];
            if (name == P.PrimarySkill || name != "" && !P.Skills.Any(g => !g.Support && g.Name == name)) return;
            P.PrimarySkill = name; app.SaveSkills();
        }, new[] { Words.FromPlan }.Concat(skills), primary);

        int sy = skillTop + 68;
        if (P.CopiedGems.Count > 1)
        {
            body.Txt(P.CopiedGems.Count + Words.CopiedGemsNotSharedYet, 0, sy + 2, W - 140, 12, Muted);
            body.Button(Words.TrackAll, W - 124, sy, 124, () =>
            {
                foreach (var g in P.CopiedGems.ToArray()) P.Track(g);
                app.SaveSkills();
            }, "", 26);
            sy += 34;
        }
        foreach (var g in P.CopiedGems)
        {
            body.Card(0, sy, W, 42, 14, Obsidian.Equip);
            body.Txt(Words.Copied + g.Label, 14, sy + 9, W - 178, 12, Good, true, 22, false, true);
            bool update = P.Skills.Any(s => s.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase));
            body.Button(update ? Words.Update : Words.Track, W - 148, sy + 7, 72, () => { P.Track(g); app.SaveSkills(); }, "primary", 28);
            body.Button(Words.Clear, W - 70, sy + 7, 62, () => { P.CopiedGems.Remove(g); app.SaveSkills(); }, "", 28);
            sy += 48;
        }
        if (P.Skills.Count == 0)
        {
            body.Txt(Words.CopyAGemInGame, 0, sy, W, 13, Soft); sy += 30;
            if ((P.Blade || P.Bow) && P.CopiedGems.Count == 0)
            {
                string name = P.Plan.Split('/')[0].Trim();
                body.Button(Words.Add + name, 0, sy, 190, () => { P.Track(new Gem(name)); app.SaveSkills(); }, "", 28);
                sy += 38;
            }
        }
        foreach (var gem in P.Skills)
        {
            body.Rule(sy);
            body.Txt(gem.Label, 0, sy + 7, W - 160, 13, White, true, 22);
            body.Button(Words.Edit, W - 144, sy + 4, 66, () => EditGem(gem), "quiet", 26);
            body.Button(Words.Remove, W - 72, sy + 4, 72, () => { P.Skills.Remove(gem); if (P.PrimarySkill == gem.Name) P.PrimarySkill = ""; app.SaveSkills(); }, "quiet", 26);
            sy += 35;
        }
        body.Rule(sy);
        if (memory.SkillBonuses != "") { body.Txt(Words.FromGear + memory.SkillBonuses, 0, sy + 8, W, 12, Good, false, 20, false, true); sy += 30; }
        return sy + 14;
    }

    int RenderTargetBuildSection(int y)
    {
        var tb = P.TargetBuild;
        if (tb == null || !tb.HasData) return y;

        var conflicts=tb.DetectConflicts(P);
        Color dotColor = tb.Verified && conflicts.Count==0 && tb.Warnings.Count == 0 ? Good : Warn;
        body.Dot(0, y + 7, 8, dotColor);
        string title = string.IsNullOrWhiteSpace(tb.Title) ? Words.TargetBuildHeading : Words.TargetBuildHeading + "  ·  " + tb.Title;
        const int actionBlockW = 286;
        body.Txt(title, 16, y, W - actionBlockW - 24, 15, White, true, 24);

        var metaParts = new List<string> { tb.AnalyzerProvider == PobCode.Source ? PobCode.Source : Words.BlueprintSourceLabel(tb.SourceKind) };
        if (!string.IsNullOrWhiteSpace(tb.Class) || !string.IsNullOrWhiteSpace(tb.Ascendancy))
            metaParts.Add(string.Join(" / ", new[] { tb.Class, tb.Ascendancy }.Where(x => !string.IsNullOrWhiteSpace(x))));
        if (!string.IsNullOrWhiteSpace(tb.GameVersion)) metaParts.Add("PoE 2 " + tb.GameVersion);
        if (tb.AnalyzedAt is DateTimeOffset at) metaParts.Add(at.ToLocalTime().ToString("dd MMM HH:mm", Words.Culture));
        metaParts.Add(tb.Verified ? Words.BlueprintVerified : Words.BlueprintNeedsReview);
        body.Txt(string.Join("  ·  ", metaParts), 16, y + 26, W - 20, 12, Muted, false, 20);

        body.Button(Words.EditGuide, W - 262, y - 2, 76, () => OpenGuideDialog(true), "quiet", 28);
        body.Button(Words.ReanalyzeGuide, W - 182, y - 2, 122, () => OpenGuideDialog(false), "quiet", 28);
        body.Button(Words.RemoveGuide, W - 56, y - 2, 56, () =>
        {
            if (OdakDialog.Show(this, Words.RemoveGuideConfirm, Words.TargetBuildHeading, MessageBoxButtons.OKCancel) == DialogResult.OK)
                app.SaveTargetBuild(null);
        }, "quiet", 28);

        var stage = tb.ResolveProgression(P);
        bool mismatch = (tb.Class.Length > 0 && P.Class.Length > 0 && !tb.Class.Equals(P.Class, StringComparison.OrdinalIgnoreCase))
            || (tb.Ascendancy.Length > 0 && P.Ascendancy.Length > 0 && !tb.Ascendancy.Equals(P.Ascendancy, StringComparison.OrdinalIgnoreCase));
        bool unknown = P.PlanPending || tb.Class.Length == 0 || P.Class.Length == 0;
        string fit = mismatch ? Words.CompareClass : unknown ? Words.UnknownClass : Words.MatchedClass;
        string phase = stage.Certain ? stage.StageLabel : Words.UncertainStage;
        int rowY = Math.Max(y + 84, Paragraph(fit + "   ·   " + phase, 16, y + 54, W - 24, Odak.Body,
            mismatch || unknown || !stage.Certain ? Warn : Soft) + 12);
        if (tb.PrimarySkills.Count > 0)
        {
            int matched = tb.PrimarySkills.Count(name => P.Skills.Any(g => !g.Support && name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)));
            rowY = Paragraph(Words.GuideSkillCount(matched, tb.PrimarySkills.Count) + "   ·   " + string.Join(", ", tb.PrimarySkills.Take(3)),
                16, rowY, W - 24, Odak.Note, Soft) + 12;
        }
        if (tb.Warnings.Count > 0)
            rowY = Paragraph(string.Join("  ·  ", tb.Warnings), 16, rowY, W - 24, Odak.Note, Warn) + 8;
        var rows = new List<(string Label, string Value, Color ValueColor)>();
        void AddRow(string label, IEnumerable<string> values, Color? color = null)
        {
            var items = values.Where(v => !string.IsNullOrWhiteSpace(v)).ToArray();
            if (items.Length > 0) rows.Add((label, string.Join(", ", items), color ?? Soft));
        }

        AddRow(Words.BpShortSkills, tb.PrimarySkills.Concat(tb.SupportGems.Select(g => g + " (S)")), White);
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
            
            body.Txt(label, 0, rowY + 6, labelW, 12, Muted, true, 20);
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
            var gem = new Gem(name.Text.Trim(), n, support.Checked, needs.Text.Trim());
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
