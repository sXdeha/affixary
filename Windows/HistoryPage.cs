using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    int historyPage;
    bool vendorOnly, showChanges;
    // Part of a name the player looks for. It is kept while the page is open.
    string historyQuery = "";
    TextBox? finder;
    internal void SearchHistory()
    {
        showChanges = false;
        if (Page != 8) Go(8, fromKeyboard: true); else RefreshPage();
        if (finder is { IsDisposed: false }) { finder.Select(); finder.SelectAll(); }
    }
    bool Named(string name) => historyQuery.Trim() is not { Length: > 0 } part || Plain(name).Contains(Plain(part), StringComparison.Ordinal);
    // Large and small letters, dots and accents make no difference, in both languages.
    static string Plain(string text) => string.Concat(text.Normalize(System.Text.NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)).ToLowerInvariant().Replace('\u0131', 'i');

    int HistoryPage()
    {
        var log = app.Reviews;
        var entries = log.Rows.Where(r => (!vendorOnly || r.Reply.Vendor) && Named(r.Reply.Name)).ToList();
        const int perPage = 6;
        int pages = Math.Max(1, (entries.Count + perPage - 1) / perPage);
        historyPage = Math.Clamp(historyPage, 0, pages - 1);
        var build = showChanges || entries.Count == 0 ? null : ReviewLog.BuildKey(P);
        bool local = !S.ChatMode && !vendorOnly && app.Recent.Count > 0;
        Header(Words.History2, P.Name + (local && !showChanges && log.Rows.Count == 0 ? "   ·   " + Words.Nav[6] : showChanges ? "   ·   " + Words.RecentChanges : "   ·   " + log.Rows.Count + (Words.English ? " reviews":" kayıt")), false);
        bool canClear = log.Rows.Count > 0 || !log.Available;
        void Clear()
        {
            if (OdakDialog.Show(this, Words.ClearRepliesAndCacheFor, "Affixary", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!log.Clear()) OdakDialog.Show(this, Words.CouldNotClearHistory);
            RefreshPage();
        }
        var tools=body.Button(Words.MoreActions+"  ▾",W-76,2,76,()=>{},"quiet",30);
        tools.Click+=(_,_)=>
        {
            var list=new List<(string Title,Action Run)>{(Words.Nav[6],()=>Go(6)),(Words.Nav[9],()=>Go(9))};
            // A record that cannot be read is still the player's, so its file can still be opened.
            if(app.Wrong.Count is not 0)
                list.Add((Words.WrongCallFile(app.Wrong.Count??0),()=>
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","/select,\""+app.Wrong.FilePath+"\""){UseShellExecute=true})));
            if(canClear)list.Add((Words.ClearHistory,Clear));
            Choose(i=>list[i].Run(),list.Select(a=>a.Title),tools);
        };

        bool vendorFilter=vendorOnly || log.Rows.Any(row=>row.Reply.Vendor);
        string[] filters = vendorFilter ? [Words.All, Words.English ? "Vendor" : "Satıcı", Words.ChangesTab] : [Words.All, Words.ChangesTab];
        Tabs("history", 74, filters, showChanges ? filters.Length - 1 : vendorOnly ? 1 : 0, i =>
        {
            showChanges = i == filters.Length - 1; vendorOnly = !showChanges && i == 1; historyPage = 0; RefreshPage();
        });

        finder = null;
        if (!showChanges && (log.Rows.Count > 0 || local)) Finder(74, filters);

        int y = 126;
        if (showChanges)
        {
            if (app.CanUndo) { QuietRow(y - 6, [new(Words.UndoLastRecord, app.UndoAutomatic)], out y); y += 6; }
            return Changes(y) + 14;
        }
        if (!log.Available) y = body.CenterText(Words.HistoryUnreadableTheOriginalFile, W / 2, y, W - 40, 14, Warn) + 12;
        if (local && historyPage == 0 && app.Recent.Any(i => Named(i.Name)))
        {
            body.Center(Words.ComparisonsUpdateWhenYourGear, 0, y - 6, W, 20, 13, Muted);
            y = RecentItems(y + 22) + 18;
            if (entries.Count == 0) return y;
            body.Label(Words.ReplyHistory, 0, y, W); y += 26;
        }
        if (entries.Count == 0 && historyQuery.Trim() != "") return Nothing(y, Words.NoItemNamed, "");
        if (entries.Count == 0) return Nothing(y, Words.NoRepliesYet, vendorOnly ? Words.VendorComparisonsWillAppearHere : Words.LocalChecksAndChatGPTReplies);

        var pageItems = entries.Skip(historyPage * perPage).Take(perPage).ToList();
        y = InCard(y, y =>
        {
            for (int eIdx = 0; eIdx < pageItems.Count; eIdx++)
            {
                var entry = pageItems[eIdx];
                var r = entry.Reply;
                bool old = entry.Build != build;
                var cue = LensCue.For(r with { Archive = "history" }, null, "");
                Color ink = old ? Muted : cue.Ink;
                if (eIdx > 0) body.Rule(y);
                const int left = 58;
                string slot = Odak.SlotFor(r, null);
                if (slot != "") body.SlotArt(slot, 2, y + 15, 38); else body.CueAt(cue, 21, y + 18, 32);
                string meta = entry.When.ToLocalTime().ToString("dd MMM HH:mm", Words.Culture)
                    + (r.Vendor ? "  ·  " + r.PriceLabel : "") + (entry.Count > 1 ? "  ·  " + entry.Count + Words.Items : "") + (old ? Words.PreviousBuild : "");
                int metaW = Math.Min(W / 3, body.Measure(meta, 12) + 8), wide = W - left - metaW - 16;
                int nameW = Math.Min(wide / 2 + 30, Logical(TextRenderer.MeasureText(r.Name, body.ItemFont(17)).Width) + 4);
                body.ItemTitle(r.Name, left, y + 9, nameW, 17, 26);
                body.Txt(cue.Text, left + nameW + 10, y + 9, wide - nameW - 10, 15, ink, true, 26);
                body.Txt(meta, W - metaW, y + 11, metaW, 12, old ? Warn : Muted, false, 22, true);
                var itemNames = ItemHighlight.CollectVerifiedNames(P, r, entries.Where(e => e.Request == entry.Request).Select(e => e.Reply));
                string reason = Odak.Condition(r) is { Length: > 0 } condition ? condition : Odak.CleanReason(Odak.Summary(r, Obsidian.FromReply(r, 3, true)), r.Slot, false);
                body.Button(Words.Show, W - 80, y + 34, 80, () => app.ShowReview(entry), "", 28);
                int text = W - left - 100;
                int high = pageItems.Count == 1 ? Math.Max(22, body.TextHeight(reason, text, Odak.Body, itemNames) + 2) : 23;
                body.WrappedSemantic(reason, Odak.Body, new Rectangle(D(left), D(y + 37), D(text), D(high)), Soft, itemNames, singleLine: pageItems.Count > 1);
                y += 50 + high;
            }
            return y;
        }, top: 2, bottom: 2);
        y += 14;
        if(pages==1)return y;
        int mid = W / 2;
        body.Button(Words.Previous, mid - 134, y, 96, () => { historyPage--; RefreshPage(); }, "", 30).Enabled = historyPage > 0;
        body.Center((historyPage + 1) + " / " + pages, mid - 34, y + 3, 68, 24, 13, Soft, true, true);
        body.Button(Words.Next, mid + 38, y, 96, () => { historyPage++; RefreshPage(); }, "", 30).Enabled = historyPage + 1 < pages;
        return y + 44;
    }

    // One quiet field beside the choices. It only looks through the names of the items on this page.
    void Finder(int y, string[] filters)
    {
        int bar = Math.Min(W, filters.Sum(t => body.Measure(t, 13, true) + (Compact ? 26 : 38)) + 6), w = Math.Min(196, (W - bar) / 2 - 14), x = W - w;
        if (w < 96) return;
        var area = new Rectangle(D(x), D(y + 2), D(w) - 1, D(32) - 1);
        bool focused = false;
        body.Draws(g =>
        {
            body.Fielded(g, area, focused);
            using var mark = Face(D(14), false, Obsidian.IconFamily);
            Draw(g, Glyph[2], mark, new Rectangle(area.X + D(8), area.Y, D(18), area.Height), focused ? Gold : Obsidian.InkMuted, false, true);
        });
        var box = finder = body.Add(new TextBox
        {
            Text = historyQuery, Font = body.FontAt(13), BorderStyle = BorderStyle.None, BackColor = Obsidian.Surface, ForeColor = White,
            PlaceholderText = Words.SearchItems, AccessibleName = Words.SearchItems, MaxLength = 60
        }, x + 32, y + 9, w - 42, 18);
        void Light(bool on) { focused = on; if (!body.IsDisposed) body.Invalidate(Rectangle.Inflate(area, D(4), D(4))); }
        box.Enter += (_, _) => Light(true); box.Leave += (_, _) => Light(false);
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
