using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    int historyPage;
    bool vendorOnly, showChanges;

    int HistoryPage()
    {
        var log = app.Reviews;
        var entries = log.Rows.Where(r => !vendorOnly || r.Reply.Vendor).ToList();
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

        int y = 126;
        if (showChanges)
        {
            if (app.CanUndo) { QuietRow(y - 6, [new(Words.UndoLastRecord, app.UndoAutomatic)], out y); y += 6; }
            return Changes(y) + 14;
        }
        if (!log.Available) y = body.CenterText(Words.HistoryUnreadableTheOriginalFile, W / 2, y, W - 40, 14, Warn) + 12;
        if (local && historyPage == 0)
        {
            body.Center(Words.ComparisonsUpdateWhenYourGear, 0, y - 6, W, 20, 13, Muted);
            y = RecentItems(y + 22) + 18;
            if (entries.Count == 0) return y;
            body.Label(Words.ReplyHistory, 0, y, W); y += 26;
        }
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
}
