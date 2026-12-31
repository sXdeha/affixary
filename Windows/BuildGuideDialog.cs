using static Lens.Theme;

namespace Lens;

internal sealed class BuildGuideDialog : Form
{
    readonly Session app;
    readonly Profile owner;
    CancellationTokenSource? pendingOp;
    Panel? scrollHost;
    Sheet? sheet;

    int tab; // 0 = Guide URL / Browser Assisted, 1 = Text / Saved Page, 2 = Verify/Edit Blueprint
    string urlText = "";
    string guideText = "";
    string sourceKind = "manual";
    string sourceUrl = "";
    string statusText = "";
    bool statusWarn;
    bool browserAssisted;
    bool browserOpened;
    bool busy;
    // Only the long wait for the model can be stopped by the player.
    bool reading, stopped;
    // The end of the text did not fit. The player is told, and the note stays with the saved guide.
    bool clipped;
    GuideCoverage? coverage;

    BlueprintPrompt.Request? manualRequest;
    string manualSource="";
    // As it was read or saved, and as the player changed it since. The first one stays, saving compares the two.
    BuildBlueprint draft;
    BuildBlueprint? edited;
    Action? typed;
    void Open(BuildBlueprint read) { draft = read; edited = null; typed = null; }

    internal BuildBlueprint? Result { get; private set; }

    internal BuildGuideDialog(Session session, BuildBlueprint? existing, bool editOnly)
    {
        app = session;
        owner = session.P;
        draft = existing?.Clone() ?? new BuildBlueprint
        {
            Class = owner.Class,
            Ascendancy = owner.Ascendancy
        };
        urlText = existing?.SourceUrl ?? "";
        tab = editOnly ? 2 : 0;

        Text = "Affixary  ·  " + Words.BuildGuideTitle;
        BackColor = Black;
        ForeColor = White;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        Load += (_, _) => { Dark(this); LayoutView(); };
        DpiChanged += (_, _) => BeginInvoke(LayoutView);
        KeyDown += (_, e) => { if (e.KeyCode != Keys.Escape) return; if (reading) Stop(); else if (!busy) Close(); };
    }

    #if VERIFY_UI
    internal void PreviewState(int nextTab, bool assisted, bool opened = false, string? sampleText = null)
    {
        tab = nextTab;
        browserAssisted = assisted;
        browserOpened = opened;
        if (assisted && !opened) { statusText = Words.GuideBrowserAssistedReady; statusWarn = true; }
        else if (opened) { statusText = Words.GuideBrowserOpened; statusWarn = false; }
        if (sampleText != null)
        {
            guideText = BuildGuide.SanitizeUntrustedText(sampleText, out _);
            coverage = BuildGuide.AnalyzeCoverage(guideText);
        }
        LayoutView();
    }
    #endif

    protected override void Dispose(bool disposing)
    {
        if (disposing) { pendingOp?.Cancel(); pendingOp?.Dispose(); pendingOp = null; }
        base.Dispose(disposing);
    }

    static string JoinList(List<string> list) => string.Join(", ", list);

    static List<string> SplitList(string raw) =>
        raw.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
           .Where(s => s.Length > 0).ToList();

    internal void LayoutView()
    {
        int dpi = DeviceDpi;
        int D(int n) => (int)Math.Round(n * dpi / 96d);
        var area = Screen.FromControl(this).WorkingArea;
        int dialogW = Math.Min(D(720), area.Width - D(32));
        int dialogH = Math.Min(D(616), area.Height - D(64));
        ClientSize = new Size(dialogW, dialogH);

        // Another tab builds the form again. What was typed is kept first.
        typed?.Invoke(); typed = null;
        SuspendLayout();
        scrollHost?.Dispose();
        int pad = 22;
        int w = (int)Math.Round(dialogW * 96d / dpi) - pad * 2 - 18;
        w = Math.Max(460, w);

        scrollHost = new PageHost
        {
            AutoScroll = true,
            BackColor = Black,
            Dock = DockStyle.Fill
        };
        DarkScroll(scrollHost);
        Controls.Add(scrollHost);

        sheet = new Sheet(dpi, Black, app.Fonts) { W = w, Location = new Point(D(pad), D(18)), Width = D(w) };
        var s = sheet;

        s.Headline(w / 2, 0, w - 40, 26, (Words.BuildGuideTitle, false));
        string[] tabs = [Words.GuideTabUrl, Words.GuideTabText, Words.GuideTabManual];
        s.Choices("guide", 0, 42, w, tabs, tab, i => { if (busy) return; tab = i; LayoutView(); }, 36, null, false, !busy);
        int endY = tab == 2 ? RenderBlueprintEditor(s, w, 96) : RenderImportPane(s, w, 96);
        s.Height = D(endY + 16);
        scrollHost.Controls.Add(s);
        Backdrop.Behind(this, s, 40);
        if (Visible) s.ReleaseMarkers();
        ResumeLayout(true);
    }

    int RenderImportPane(Sheet s, int w, int y)
    {
        bool hasText = !string.IsNullOrWhiteSpace(guideText);
        bool hasApi = app.Api && app.Configured;

        if (tab == 0)
        {
            s.Label(Words.GuideUrlLabel, 0, y, w);
            int fetchBtnW = 144;
            bool primaryIsFetch = !browserAssisted && !hasText;
            var urlBox = s.InlineField(Words.GuideUrlLabel, urlText, 0, y + 22, w - fetchBtnW - 10, 512, false, true);
            urlBox.Enabled = !busy;
            urlBox.MaxLength = 0;
            urlBox.TextChanged += (_, _) =>
            {
                if (PobCode.Looks(urlBox.Text))
                {
                    string code = urlBox.Text;
                    BeginInvoke(() => { if (!IsDisposed && !busy) TakeCode(code); });
                    return;
                }
                string next = urlBox.Text.Trim();
                if (next != urlText)
                {
                    urlText = next;
                    browserAssisted = false;
                    browserOpened = false;
                }
            };

            var fetchBtn = s.Button(busy ? Words.GuideFetching : Words.GuideFetchBtn, w - fetchBtnW, y + 22, fetchBtnW, () => _ = FetchUrlAsync(),
                primaryIsFetch ? "primary" : "", 30);
            fetchBtn.Enabled = !busy;
            y += 66;
        }
        else
        {
            s.Label(Words.GuideTextLabel, 0, y, w - 390);
            var fileBtn = s.Button(Words.GuideLoadSavedFile, w - 386, y - 6, 190, LoadSavedFile, "", 28);
            fileBtn.Enabled = !busy;
            var clipBtn = s.Button(hasText ? Words.GuideAppendTab : Words.GuideImportClipboard, w - 188, y - 6, 188,
                () => ImportFromClipboard(append: hasText), !hasText ? "primary" : "", 28);
            clipBtn.Enabled = !busy;

            s.RoundedSurface(0, y + 26, w, 168, Obsidian.Surface, Obsidian.Line, Obsidian.RadiusSharp);
            var box = s.Add(new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                BackColor = Obsidian.Surface,
                ForeColor = White,
                Font = s.FontAt(12),
                Text = guideText.Replace("\n", Environment.NewLine),
                Enabled = !busy,
                AccessibleName = Words.GuideTextLabel
            }, 10, y + 34, w - 20, 152);
            DarkScroll(Sheet.Whole(box));
            // A pasted code is longer than the usual limit of a text field.
            box.MaxLength = 0;
            box.TextChanged += (_, _) =>
            {
                if (PobCode.Looks(box.Text) || PobCode.IsLink(box.Text))
                {
                    string code = box.Text;
                    BeginInvoke(() => { if (!IsDisposed && !busy) TakeCode(code); });
                    return;
                }
                string before = guideText;
                guideText = box.Text.ReplaceLineEndings("\n");
                if (sourceKind is "" or "mobalytics" or "maxroll") sourceKind = "manual";
                // Another text does not belong to the address the earlier one came from.
                if (before != "" && !browserOpened && !guideText.Contains(before[..Math.Min(80, before.Length)])) { sourceKind = "manual"; sourceUrl = ""; clipped = false; }
                bool empty = string.IsNullOrWhiteSpace(guideText);
                coverage = empty ? null : BuildGuide.AnalyzeCoverage(guideText);
                // The buttons below depend on whether there is a text. Typing on does not rebuild the page at every letter.
                if (empty != string.IsNullOrWhiteSpace(before) || Math.Abs(guideText.Length - before.Length) > 40) BeginInvoke(() => Renew(box));
            };
            y += 206;
        }

        // Calm status / Browser Assisted guidance strip
        if (statusText != "")
        {
            s.Card(0, y, w, 50, 14, statusWarn ? Warn : null);
            int tall = Math.Min(38, s.TextHeight(statusText, w - 32, 12));
            s.Wrapped(statusText, s.FontAt(12), new Rectangle(s.Px(16), s.Px(y + (50 - tall) / 2), s.Px(w - 32), s.Px(tall + 4)), statusWarn ? Warn : Mint);
            y += 60;
        }
        else
        {
            s.Wrapped(tab == 0 ? Words.GuideUrlHint : Words.GuideTextHint, s.FontAt(12), new Rectangle(0, s.Px(y), s.Px(w), s.Px(36)), Muted);
            y += 40;
        }

        // Browser Assisted action panel on URL tab (when direct access was blocked/dynamic)
        if (tab == 0 && browserAssisted)
        {
            if (!browserOpened)
            {
                s.Button(Words.GuideOpenAndImport, 0, y, 224, OpenInBrowserAndAssist, "primary", 32);
                s.Button(Words.GuideLoadSavedFile, 234, y, 184, LoadSavedFile, "", 32);
                y += 44;
            }
            else if (!hasText)
            {
                s.Button(Words.GuideImportClipboard, 0, y, 184, () => ImportFromClipboard(append: false), "primary", 32);
                s.Button(Words.GuideLoadSavedFile, 194, y, 184, LoadSavedFile, "", 32);
                s.Button(Words.GuideOpenAndImport, 388, y, 200, OpenInBrowserAndAssist, "", 32);
                y += 44;
            }
        }

        // Coverage & Multi-Tab strip when guide text is captured
        if (hasText)
        {
            coverage ??= BuildGuide.AnalyzeCoverage(guideText);
            string covText = Words.GuideCoverageSummary(coverage);
            Color covInk = coverage.PossiblyIncomplete ? Warn : Mint;
            s.Card(0, y, w, 54, 14, coverage.PossiblyIncomplete ? Warn : null);
            s.Dot(12, y + 23, 8, covInk);
            int appendW = 166;
            int covH = Math.Min(40, s.TextHeight(covText, w - appendW - 38, 12));
            s.Wrapped(covText, s.FontAt(12), new Rectangle(s.Px(26), s.Px(y + (54 - covH) / 2), s.Px(w - appendW - 38), s.Px(covH + 4)), covInk);
            var addTab = s.Button(Words.GuideAppendTab, w - appendW - 8, y + 13, appendW, () => ImportFromClipboard(append: true), "", 28);
            addTab.Enabled = !busy;
            y += 64;

            if (tab == 0)
            {
                s.RoundedSurface(0, y, w, 96, Obsidian.Surface, Obsidian.Hairline, Obsidian.RadiusSharp);
                var preview = s.Add(new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    WordWrap = true,
                    BorderStyle = BorderStyle.None,
                    BackColor = Obsidian.Surface,
                    ForeColor = Soft,
                    Font = s.FontAt(12),
                    Text = guideText[..Math.Min(guideText.Length, 2400)].Replace("\n", Environment.NewLine)
                }, 10, y + 8, w - 20, 80);
                DarkScroll(Sheet.Whole(preview));
                y += 106;
            }
        }

        // Clean Footer — single primary CTA for current state
        y += 14;
        var cancel = s.Button(Words.Cancel2, 0, y, 96, () => { if (reading) Stop(); else Close(); }, "", 32);
        cancel.Enabled = !busy || reading;

        if (hasText)
        {
            if (hasApi)
            {
                int analyzeW = 196;
                var analyzeBtn = s.Button(busy ? Words.GuideAnalyzing : Words.GuideAnalyzeFromText, w - analyzeW, y, analyzeW,
                    () => _ = AnalyzeWithApiAsync(), "primary", 32);
                analyzeBtn.AccessibleDescription = app.Service.Label;
                analyzeBtn.Enabled = !busy;

                var copyBtn = s.Button(Words.GuideCopyPrompt, w - analyzeW - 172, y, 162, CopyExtractionPrompt, "", 32);
                copyBtn.Enabled = !busy;
                if (manualRequest != null)
                {
                    y += 40;
                    var importBtn = s.Button(Words.GuideImportJson, w - 180, y, 180, ImportManualJson, "", 30);
                    importBtn.Enabled = !busy;
                }
            }
            else
            {
                int importW = 166;
                int copyW = 186;
                var importBtn = s.Button(Words.GuideImportJson, w - importW, y, importW, ImportManualJson, manualRequest != null ? "primary" : "", 32);
                importBtn.Enabled = !busy && manualRequest != null;
                var copyBtn = s.Button(Words.GuideCopyPrompt, w - importW - copyW - 10, y, copyW, CopyExtractionPrompt, manualRequest == null ? "primary" : "", 32);
                copyBtn.Enabled = !busy;
            }
        }

        return y + 48;
    }

    // Shows what now fits the text, with the cursor where it was.
    void Renew(TextBox box)
    {
        if (IsDisposed || busy || box.IsDisposed) return;
        bool typing = box.Focused; int at = box.SelectionStart;
        LayoutView();
        if (!typing || sheet?.Controls.OfType<TextBox>().FirstOrDefault(t => t.AccessibleName == Words.GuideTextLabel) is not { } fresh) return;
        fresh.Focus(); fresh.Select(Math.Min(at, fresh.TextLength), 0); fresh.ScrollToCaret();
    }

    int RenderBlueprintEditor(Sheet s, int w, int y)
    {
        var shown = edited ?? draft;
        s.Txt(Words.GuideVerifyHeading, 0, y, w, 15, White, true, 24);
        string hint = Words.GuideVerifySub + " " + Words.BpCommaHint;
        int high = s.TextHeight(hint, w, 12);
        s.WrappedSemantic(hint, 12, new Rectangle(0, s.Px(y + 26), s.Px(w), s.Px(high + 4)), Muted, null);
        y += high + 36;

        if (draft.Warnings.Count > 0)
        {
            string joined = string.Join(" · ", draft.Warnings);
            int tall = s.TextHeight(joined, w - 32, 12);
            s.Card(0, y, w, tall + 20, 14, Warn);
            s.Wrapped(joined, s.FontAt(12), new Rectangle(s.Px(16), s.Px(y + 10), s.Px(w - 32), s.Px(tall + 4)), Warn);
            y += tall + 30;
        }

        if (statusText != "" && statusWarn)
        {
            s.Txt(statusText, 0, y, w, 12, Warn, true, 22);
            y += 26;
        }

        int half = (w - 16) / 2;
        int right = half + 16;

        var title = s.Field(Words.BpTitle, shown.Title, 0, y, half, 100);
        var gameVer = s.Field(Words.BpGameVersion, shown.GameVersion, right, y, half, 32);
        y += 62;

        var cls = s.Field("Class", shown.Class, 0, y, half, 48);
        var asc = s.Field("Ascendancy", shown.Ascendancy, right, y, half, 48);
        y += 62;

        var skills = s.Field(Words.BpPrimarySkills, JoinList(shown.PrimarySkills), 0, y, half, 400);
        var supports = s.Field(Words.BpSupportGems, JoinList(shown.SupportGems), right, y, half, 400);
        y += 62;

        var scaling = s.Field(Words.BpScaling, JoinList(shown.DamageScaling), 0, y, half, 400);
        var priorities = s.Field(Words.BpPriorities, JoinList(shown.StatPriorities), right, y, half, 400);
        y += 62;

        var reqGear = s.Field(Words.BpRequiredGear, JoinList(shown.RequiredGear), 0, y, half, 500);
        var optGear = s.Field(Words.BpOptionalGear, JoinList(shown.OptionalGear), right, y, half, 500);
        y += 62;

        var uniques = s.Field(Words.BpUniques, JoinList(shown.UniqueDependencies), 0, y, half, 400);
        var defenses = s.Field(Words.BpDefenses, JoinList(shown.DefensiveRequirements), right, y, half, 400);
        y += 62;

        var leveling = s.Field(Words.BpLevelingGoal, shown.LevelingGoal, 0, y, w, BuildBlueprint.MaxGoalLength);
        y += 62;

        var endgame = s.Field(Words.BpEndgameGoal, shown.EndgameGoal, 0, y, w, BuildBlueprint.MaxGoalLength);
        y += 62;

        var avoid = s.Field(Words.BpAvoidStats, JoinList(shown.AvoidStats), 0, y, half, 400);
        var variants = s.Field(Words.BpVariants, JoinList(shown.Variants), right, y, half, 400);
        y += 62;

        var synergies = s.Field(Words.BpSynergies, JoinList(shown.Synergies), 0, y, w, 400);
        y += 70;

        y += 4;
        s.Button(Words.Cancel2, 0, y, 100, () => Close(), "", 32);
        // A field nobody touched keeps its entries, also those with a comma inside.
        static List<string> Take(TextBox field, List<string> old) => field.Text == JoinList(old) ? old : SplitList(field.Text);
        BuildBlueprint Entered()
        {
            var next = shown.Clone();
            next.Title = title.Text;
            next.GameVersion = gameVer.Text;
            next.Class = cls.Text;
            next.Ascendancy = asc.Text;
            next.PrimarySkills = Take(skills, shown.PrimarySkills);
            next.SupportGems = Take(supports, shown.SupportGems);
            next.DamageScaling = Take(scaling, shown.DamageScaling);
            next.StatPriorities = Take(priorities, shown.StatPriorities);
            next.RequiredGear = Take(reqGear, shown.RequiredGear);
            next.OptionalGear = Take(optGear, shown.OptionalGear);
            next.UniqueDependencies = Take(uniques, shown.UniqueDependencies);
            next.DefensiveRequirements = Take(defenses, shown.DefensiveRequirements);
            next.LevelingGoal = leveling.Text;
            next.EndgameGoal = endgame.Text;
            next.AvoidStats = Take(avoid, shown.AvoidStats);
            next.Variants = Take(variants, shown.Variants);
            next.Synergies = Take(synergies, shown.Synergies);
            return next;
        }
        typed = () => edited = Entered();
        s.Button(Words.ConfirmAndSaveBlueprint, w - 178, y, 178, () =>
        {
            if (owner != app.P) { Close(); return; }
            var next = Entered();
            if (string.IsNullOrWhiteSpace(next.SourceKind)) next.SourceKind = sourceKind;
            if (string.IsNullOrWhiteSpace(next.SourceUrl)) next.SourceUrl = sourceUrl;
            next.AnalyzedAt ??= DateTimeOffset.Now;

            if (!next.Normalize(out bool filtered))
            {
                edited = next; typed = null;
                statusText = Words.BlueprintNeedFields;
                statusWarn = true;
                LayoutView();
                return;
            }
            next.Follow(draft);
            // Conflicts first, they keep the guide from being followed. What the reader of the guide noted stays while it is still open.
            next.Warnings = [.. next.DetectConflicts(owner).Concat(filtered ? [Words.BlueprintInjectionFiltered] : []).Concat(next.StillOpen(draft, owner)).Distinct().Take(BuildBlueprint.MaxListItems)];
            next.Verified = true;
            Result = next;
            DialogResult = DialogResult.OK;
        }, "primary", 32);

        return y + 48;
    }

    void OpenInBrowserAndAssist()
    {
        var check = BuildGuide.ValidateUrl(urlText);
        if (!check.Ok)
        {
            statusText = Words.GuideFetchProblem(check.Issue);
            statusWarn = true;
            LayoutView();
            return;
        }
        sourceKind = check.SourceKind;
        sourceUrl = check.NormalizedUrl;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(check.NormalizedUrl) { UseShellExecute = true });
            browserAssisted = true;
            browserOpened = true;
            statusText = Words.GuideBrowserOpened;
            statusWarn = false;
            LayoutView();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            statusText = Words.OpenFailed;
            statusWarn = true;
            LayoutView();
        }
    }

    void ImportFromClipboard(bool append)
    {
        string clip;
        try { clip = Clipboard.GetText(TextDataFormat.UnicodeText); }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            statusText = Words.ClipboardBusy;
            statusWarn = true;
            LayoutView();
            return;
        }
        if (string.IsNullOrWhiteSpace(clip))
        {
            statusText = Words.GuideTabNoNewText;
            statusWarn = true;
            LayoutView();
            return;
        }

        if (TakeCode(clip)) return;
        if (append && !string.IsNullOrWhiteSpace(guideText))
        {
            guideText = BuildGuide.MergeSections(guideText, clip, out bool filtered, out int added, out bool over);
            clipped |= over;
            coverage = BuildGuide.AnalyzeCoverage(guideText);
            if (added == 0 || over)
            {
                statusText = over ? Words.GuideClipped : Words.GuideTabNoNewText;
                statusWarn = true;
            }
            else
            {
                statusText = Words.GuideTabAppended(added, guideText.Length) + (filtered ? " " + Words.BlueprintInjectionFiltered : "");
                statusWarn = false;
            }
        }
        else
        {
            guideText = BuildGuide.SanitizeUntrustedText(clip, out bool filtered, out clipped);
            coverage = BuildGuide.AnalyzeCoverage(guideText);
            if (string.IsNullOrWhiteSpace(guideText))
            {
                statusText = Words.GuideTabNoNewText;
                statusWarn = true;
            }
            else
            {
                if (sourceKind is "" or "manual") sourceKind = browserOpened ? "browser" : "clipboard";
                Taken(filtered);
            }
        }
        LayoutView();
    }

    void Taken(bool filtered)
    {
        statusText = clipped ? Words.GuideClipped : Words.GuideFetchedOk(guideText.Length) + (filtered ? " " + Words.BlueprintInjectionFiltered : "");
        statusWarn = clipped;
    }

    // The notes that belong to the text itself, whoever reads it.
    void Note(BlueprintPrompt.Request request)
    {
        void Add(string note, bool first = false) { if (!draft.Warnings.Contains(note)) draft.Warnings.Insert(first ? 0 : draft.Warnings.Count, note); }
        if (coverage is { PossiblyIncomplete: true }) Add(Words.GuidePartialTabWarning(coverage));
        if (clipped || request.Clipped) Add(Words.GuideClipped, true);
        if (request.InjectionFiltered) Add(Words.BlueprintInjectionFiltered, true);
        if (draft.Warnings.Count > BuildBlueprint.MaxListItems) draft.Warnings.RemoveRange(BuildBlueprint.MaxListItems, draft.Warnings.Count - BuildBlueprint.MaxListItems);
    }

    void LoadSavedFile()
    {
        using var pick = new OpenFileDialog
        {
            Filter = "Webpage / Text (*.html;*.htm;*.mhtml;*.txt)|*.html;*.htm;*.mhtml;*.txt",
            CheckFileExists = true,
            Multiselect = false
        };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        var res = BuildGuide.LoadSavedFile(pick.FileName, sourceKind is "mobalytics" or "maxroll" ? sourceKind : "file", sourceUrl);
        if (!res.Ok)
        {
            statusText = Words.GuideFetchProblem(res.Issue);
            statusWarn = true;
            LayoutView();
            return;
        }
        guideText = res.CleanText;
        sourceKind = res.SourceKind;
        coverage = res.Coverage ?? BuildGuide.AnalyzeCoverage(guideText);
        clipped = res.Clipped;
        Taken(res.InjectionFiltered);
        LayoutView();
    }

    // A Path of Building code needs no analysis. It goes straight to the page where the player confirms it.
    internal bool TakeCode(string text)
    {
        var read = PobCode.Read(text, out var issue);
        if (issue == PobIssue.NotACode) return false;
        if (read == null)
        {
            statusText = Words.PobProblem(issue);
            statusWarn = true;
            LayoutView();
            return true;
        }
        Open(read);
        sourceKind = read.SourceKind; sourceUrl = ""; urlText = "";
        guideText = ""; coverage = null; clipped = false; manualRequest = null;
        browserAssisted = browserOpened = false;
        statusText = ""; statusWarn = false;
        tab = 2;
        LayoutView();
        return true;
    }

    async Task FetchUrlAsync()
    {
        if (busy || TakeCode(urlText)) return;
        var check = BuildGuide.ValidateUrl(urlText);
        if (!check.Ok)
        {
            statusText = Words.GuideFetchProblem(check.Issue);
            statusWarn = true;
            browserAssisted = false;
            LayoutView();
            return;
        }

        pendingOp?.Cancel();
        pendingOp?.Dispose();
        pendingOp = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        busy = true;
        browserAssisted = false;
        browserOpened = false;
        statusText = Words.GuideFetching;
        statusWarn = false;
        LayoutView();

        GuideFetchResult res;
        try { res = await app.FetchGuideAsync(check.NormalizedUrl, pendingOp.Token); }
        catch (Exception) { res = new(false, GuideFetchIssue.Unreachable, check.SourceKind, check.NormalizedUrl, ""); }

        if (IsDisposed) return;
        busy = false;
        if (!res.Ok)
        {
            // Keep entered URL & existing draft intact; offer calm single-click Browser Assisted Import.
            sourceKind = check.SourceKind;
            sourceUrl = check.NormalizedUrl;
            browserAssisted = true;
            browserOpened = false;
            statusText = Words.GuideBrowserAssistedReady;
            statusWarn = true;
            LayoutView();
            return;
        }

        guideText = res.CleanText;
        sourceKind = res.SourceKind;
        sourceUrl = res.SourceUrl;
        coverage = res.Coverage ?? BuildGuide.AnalyzeCoverage(guideText);
        clipped = res.Clipped;
        Taken(res.InjectionFiltered);
        LayoutView();
    }

    async Task AnalyzeWithApiAsync()
    {
        if (busy) return;
        if (string.IsNullOrWhiteSpace(guideText))
        {
            statusText = Words.BlueprintNeedText;
            statusWarn = true;
            LayoutView();
            return;
        }
        string snapshot=guideText;
        var request = BlueprintPrompt.Compose(snapshot, sourceKind, sourceUrl);
        pendingOp?.Cancel();
        pendingOp?.Dispose();
        pendingOp = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        busy = reading = true; stopped = false;
        statusText = Words.GuideReading;
        statusWarn = false;
        LayoutView();

        (TransportResult transport, BlueprintParseResult? parsed) outcome;
        try { outcome = await app.AnalyzeGuideAsync(request, sourceKind, sourceUrl, pendingOp.Token); }
        catch (Exception) { outcome = (new(ApiError.Uncertain), null); }

        if (IsDisposed) return;
        busy = reading = false;
        if (stopped)
        {
            statusText = ""; statusWarn = false;
            LayoutView();
            return;
        }
        if (outcome.transport.Error != ApiError.None)
        {
            statusText = Words.GuideReadProblem(outcome.transport.Error);
            statusWarn = true;
            LayoutView();
            return;
        }
        if (outcome.parsed is not { Ok: true, Blueprint: not null })
        {
            statusText = Words.GuideReadProblem(ApiError.Format);
            statusWarn = true;
            LayoutView();
            return;
        }

        Open(outcome.parsed.Blueprint);
        BuildGuide.MergeExplicitGoals(draft,snapshot);
        Note(request);
        statusText = "";
        statusWarn = false;
        tab = 2;
        LayoutView();
    }

    #if VERIFY_UI
    internal string TestStatus => statusText;
    #endif
    void Stop() { stopped = true; pendingOp?.Cancel(); }

    void CopyExtractionPrompt()
    {
        if (string.IsNullOrWhiteSpace(guideText))
        {
            statusText = Words.BlueprintNeedText;
            statusWarn = true;
            LayoutView();
            return;
        }
        manualSource=guideText;
        manualRequest = BlueprintPrompt.Compose(manualSource, sourceKind, sourceUrl);
        try
        {
            Clipboard.SetText(manualRequest.Prompt);
            statusText = Words.GuidePromptCopied;
            statusWarn = false;
            LayoutView();
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            statusText = Words.ClipboardBusy;
            statusWarn = true;
            LayoutView();
        }
    }

    void ImportManualJson()
    {
        if (manualRequest == null) return;
        string clip;
        try { clip = Clipboard.GetText(TextDataFormat.UnicodeText); }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            statusText = Words.ClipboardBusy;
            statusWarn = true;
            LayoutView();
            return;
        }
        var parsed = BlueprintPrompt.Parse(manualRequest.Id, clip, sourceKind, sourceUrl, app.Service.Label, owner);
        if (!parsed.Ok || parsed.Blueprint == null)
        {
            statusText = Words.BlueprintParseFailed;
            statusWarn = true;
            LayoutView();
            return;
        }
        Open(parsed.Blueprint);
        BuildGuide.MergeExplicitGoals(draft,manualSource);
        Note(manualRequest);
        manualRequest = null;
        statusText = "";
        statusWarn = false;
        tab = 2;
        LayoutView();
    }
}
