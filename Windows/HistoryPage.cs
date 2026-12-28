using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    int historyPage;
    bool vendorOnly, showChanges;
    // Part of a name the player looks for. It is kept while the page is open.
    string historyQuery = "";
    TextBox? finder;
    #if VERIFY_UI
    internal void TestHistory(bool changes) { if (changes != showChanges) TestTab(changes ? Vendors ? 2 : 1 : 0).Exercise(); }
    internal ActionButton TestTab(int i) => Everything.OfType<ActionButton>().Where(b => b.Kind is "seg" or "segOn").ElementAt(i);
    internal void TestSettings(int category) { settingsCategory = category; settingsMore = false; RefreshPage(); }
    #endif
    internal void SearchHistory()
    {
        showChanges = false;
        if (Page != 8) Go(8, fromKeyboard: true); else RefreshPage();
        if (finder is { IsDisposed: false }) { finder.Select(); finder.SelectAll(); }
    }
    bool Named(string name) => historyQuery.Trim() is not { Length: > 0 } part || Plain(name).Contains(Plain(part), StringComparison.Ordinal);
    // Large and small letters, dots and accents make no difference, in both languages.
    static string Plain(string text) => string.Concat(text.Normalize(System.Text.NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)).ToLowerInvariant().Replace('\u0131', 'i');

    int HistoryTabs(int active, bool vendors)
    {
        string[] names = vendors ? [Words.All, Words.VendorShort, Words.ChangesTab, Words.SessionTab] : [Words.All, Words.ChangesTab, Words.SessionTab];
        Tabs("history", 0, names, active, i =>
        {
            bool changes = i == names.Length - 2, vendor = vendors && i == 1;
            if (i == names.Length - 1) { Go(9); return; }
            if (Page == 8) { pendingStageKind = StageTransitionKind.SettingsTab; pendingStageDir = i > active ? 1 : -1; }
            showChanges = changes; vendorOnly = vendor; historyPage = 0;
            if (Page == 8) RefreshPage(); else GoHistory();
        }, 38);
        body.Mark(TabRoom - 8);
        return names.Length;
    }
    // Go starts the history at its first choice, a press on another choice of the bar asks for just that one.
    void GoHistory() { bool changes = showChanges; Go(8, changes: changes); }
    bool Vendors => vendorOnly || app.Reviews.Rows.Any(row => row.Reply.Vendor);

    int HistoryPage()
    {
        var log = app.Reviews;
        var entries = log.Rows.Where(r => (!vendorOnly || r.Reply.Vendor) && Named(r.Reply.Name)).ToList();
        // As many rows as the window has room for.
        const int high = 58;
        int perPage = Math.Clamp((Room - TabRoom - 62) / high, 4, 14);
        int pages = Math.Max(1, (entries.Count + perPage - 1) / perPage);
        historyPage = Math.Clamp(historyPage, 0, pages - 1);
        var build = showChanges || entries.Count == 0 ? null : ReviewLog.BuildKey(P);
        bool local = !S.ChatMode && !vendorOnly && app.Recent.Count > 0, vendors = Vendors;
        int count = HistoryTabs(showChanges ? vendors ? 2 : 1 : vendorOnly ? 1 : 0, vendors);

        finder = null;
        if (!showChanges && (log.Rows.Count > 0 || local)) Finder(1);

        int y = TabRoom;
        if (showChanges)
        {
            if (app.CanUndo) { QuietRow(y - 2, [new(Words.UndoRecord(P.Undo[0].Slot), app.UndoAutomatic)], out y); y += 8; }
            return Changes(y) + 14;
        }
        if (!log.Available) y = body.CenterText(Words.HistoryUnreadableTheOriginalFile, W / 2, y, W - 40, 14, Warn) + 12;
        if (local && historyPage == 0 && app.Recent.Any(i => Named(i.Name)))
        {
            body.Center(Words.ComparisonsUpdateWhenYourGear, 0, y - 2, W, 20, 14, Muted);
            y = RecentItems(y + 26) + 18;
            if (entries.Count == 0) return y;
            body.Label(Words.ReplyHistory, 0, y, W); y += 26;
        }
        if (entries.Count == 0 && historyQuery.Trim() != "") return Nothing(y, Words.NoItemNamed, "");
        if (entries.Count == 0) return Nothing(y, Words.NoRepliesYet, vendorOnly ? Words.VendorComparisonsWillAppearHere : Words.LocalChecksAndChatGPTReplies);

        var pageItems = entries.Skip(historyPage * perPage).Take(perPage).ToList();
        y = InCard(y, y =>
        {
            foreach (var entry in pageItems)
            {
                var r = entry.Reply;
                if (entry != pageItems[0]) body.Rule(y);
                var cue = LensCue.For(r with { Archive = "history" }, null, "");
                string meta = entry.When.ToLocalTime().ToString("dd MMM HH:mm", Words.Culture)
                    + (r.Vendor ? "   ·   " + r.PriceLabel : "") + (entry.Count > 1 ? "   ·   " + entry.Count + Words.Items : "");
                string reason = Odak.Condition(r) is { Length: > 0 } condition ? condition : Odak.CleanReason(Odak.Summary(r, Obsidian.FromReply(r, 3, true)), r.Slot, false);
                // The whole line opens the verdict.
                var row = body.Button("", -10, y + 1, W + 20, () => app.ShowReview(entry), "entry", high - 2, Odak.SlotFor(r, null), reason);
                if (reason == "") row.Deltas = Obsidian.FromReply(r, 4, true);
                row.AccessibleName = r.Name + ", " + cue.Text; row.OfferColor = cue.Ink; row.Entry = (r.Name, cue.Text, meta, cue);
                hints.SetToolTip(row, entry.Build != build ? Words.BuildHasChanged : Words.OpenVerdict);
                y += high;
            }
            return y;
        }, top: 2, bottom: 2) + 14;
        int mid = W / 2;
        void Turn(int by) { pendingStageKind = StageTransitionKind.SettingsTab; pendingStageDir = by; historyPage += by; RefreshPage(); }
        body.Mark(y - 4);
        if (pages > 1)
        {
            body.Button(Words.Previous, mid - 140, y, 100, () => Turn(-1), "", 32).Enabled = historyPage > 0;
            body.Center((historyPage + 1) + " / " + pages, mid - 36, y + 4, 72, 24, 15, Soft, true, true);
            body.Button(Words.Next, mid + 40, y, 100, () => Turn(1), "", 32).Enabled = historyPage + 1 < pages;
        }
        int clear = body.Measure(Words.ClearHistory, 13, true) + 34;
        body.Button(Words.ClearHistory, W - clear, y, clear, () =>
        {
            if (OdakDialog.Show(this, Words.ClearRepliesAndCacheFor, "Affixary", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!log.Clear()) OdakDialog.Show(this, Words.CouldNotClearHistory);
            RefreshPage();
        }, "", 32);
        return y + 40;
    }

    // One quiet field beside the choices. It only looks through the names of the items on this page.
    void Finder(int y)
    {
        // The bar stands in the middle, what it leaves on the right belongs to the field.
        var bar = coming!;
        int choices = Logical(bar.Markers[0].Area.Width), w = Math.Min(196, (W - choices) / 2 - 14), x = W - w;
        if (w < 96) return;
        y += Compact ? 10 : 20;
        var area = new Rectangle(D(x), D(y + 2), D(w) - 1, D(32) - 1);
        bool focused = false;
        bar.Draws(g =>
        {
            bar.Fielded(g, area, focused);
            using var mark = Face(D(14), false, Obsidian.IconFamily);
            Draw(g, Glyph[2], mark, new Rectangle(area.X + D(8), area.Y, D(18), area.Height), focused ? Gold : Obsidian.InkMuted, false, true);
        });
        var box = finder = bar.Add(new CueBox
        {
            Text = historyQuery, Font = bar.FontAt(13), BorderStyle = BorderStyle.None, BackColor = Obsidian.Surface, ForeColor = White,
            Cue = Words.SearchItems, AccessibleName = Words.SearchItems, MaxLength = 60
        }, x + 32, y + 9, w - 42, 18);
        void Light(bool on) { focused = on; if (!bar.IsDisposed) bar.Invalidate(Rectangle.Inflate(area, D(4), D(4))); }
        box.Enter += (_, _) => Light(true); box.Leave += (_, _) => Light(false);
        bar.Click += (_, _) => { if (box.Focused) ActiveControl = null; };
        body.Click += (_, _) => { if (box.Focused) ActiveControl = null; };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape) return;
            e.SuppressKeyPress = e.Handled = true;
            if (box.TextLength > 0) box.Clear(); else ActiveControl = null;
        };
        box.TextChanged += (_, _) => { if (box != finder) return; historyQuery = box.Text; historyPage = 0; navFromKeyboard = true; Rebuild(); };
    }
}
