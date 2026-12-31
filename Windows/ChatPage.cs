using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    int chatTab, replyIndex;
    ActionButton? askToggle;

    bool fullDraft;
    internal bool QueueSelected => chatTab == 3;
    internal void SelectChatTab(int index) { chatTab = index; fullDraft = false; if (index == 0) replyIndex = 0; }
    string homeNote = "";
    bool homeNoteWarn;
    internal string TestCopied = "";
    void CopyOut(string text)
    {
        #if VERIFY_UI
        if (app.TestBridge) { TestCopied = text; RefreshPage(); return; }
        #endif
        try { Clipboard.SetText(text); homeNote = Words.CopiedToClipboard; homeNoteWarn = false; }
        catch (System.Runtime.InteropServices.ExternalException) { homeNote = Words.ClipboardBusyTryAgain; homeNoteWarn = true; }
        RefreshPage();
    }

    internal List<(string Title, Action Run)> HomeActions()
    {
        var list = new List<(string, Action)>();
        // An empty page has this as its main button.
        if (app.Replies.Count > 0 || app.Selected != null || app.Draft != "") list.Add((Words.InspectClipboard, () => app.Inspect(false)));
        void Tab(string title, int index) => list.Add((title, () => { SelectChatTab(index); RefreshPage(); }));
        if (app.AnswerText != "") list.Add((app.Replies.Count > 1 ? Words.CopyAll : Words.CopyReply, () => CopyOut(app.AnswerText)));
        if (app.Selected != null) list.Add((Words.InspectorPage, () => Go(2)));
        if (app.Draft != "") { Tab(Words.Draft, 1); Tab(Words.ItemText, 2); }
        if (app.Queue.Count > 0 || app.BatchDraft != "") Tab(Words.Queue + app.Queue.Count, 3);
        return list;
    }

    // The few things that are seldom needed. The button is there only when it has something to offer.
    void MoreMenu(List<Quiet> row, bool verdict = false)
    {
        if (!verdict && HomeActions().Count == 0) return;
        row.Add(new(Words.MoreActions + "  ▾", () =>
        {
            var list = (verdict ? new List<(string Title, Action Run)> { (Words.ShowPanel, app.Replay) } : []).Concat(HomeActions()).ToList();
            if (Named(Words.MoreActions) is { } anchor) Choose(i => list[i].Run(), list.Select(a => a.Title), anchor, centered: true);
        }, Name: Words.MoreActions));
        ActionButton? Named(string name) => body.Controls.OfType<ActionButton>().FirstOrDefault(b => b.AccessibleName == name);
    }
    // A verdict the player does not agree with is one press away from being noted.
    void DoubtChip(List<Quiet> row)
    {
        if (Doubted() is not { } shown) return;
        row.Add(new(Words.WrongCall, () =>
        {
            if (body.Controls.OfType<ActionButton>().FirstOrDefault(b => b.AccessibleName == Words.WrongCall) is { } anchor)
                Choose(i => NoteWrong(shown.Reply, shown.Item, i == 0), Words.WrongCallKinds(WrongCall.Took(shown.Reply), shown.Item.Vendor), anchor, centered: true);
        }, null, Words.WrongCallNote));
    }
    // Only a verdict whose item and gear are still the ones it was made for can be noted.
    internal (LootReply Reply, Item Item)? Doubted()
    {
        if (app.Replies.Count == 0) return null;
        var r = app.Replies[Math.Clamp(replyIndex, 0, app.Replies.Count - 1)];
        return r.Unreadable || r.NeedsGear || r.Archive != null || app.ItemForDisplay(r) is not { } item ? null : (r, item);
    }
    internal void NoteWrong(LootReply reply, Item item, bool verdict)
    {
        // The gear may have changed while the menu was open.
        bool saved = ReferenceEquals(app.ItemForDisplay(reply), item) && app.Wrong.Add(WrongCall.From(P, item, reply, verdict));
        homeNote = saved ? Words.WrongCallSaved : Words.WrongCallFailed; homeNoteWarn = !saved;
        RefreshPage();
    }
    void VendorChip(List<Quiet> row)
    {
        // Without an AI service there is nothing that could compare vendor items.
        if (!S.ChatMode) return;
        row.Add(new(app.VendorMode ? Words.VendorMode + "  ✕" : Words.VendorMode, app.ToggleVendor, null,
            (app.VendorMode ? Words.ReturnToGearTracking : Words.CompareVendorItemsTogether) + (app.VendorKeyBusy ? "" : "  (" + S.VendorKey + ")"), app.VendorMode ? "on" : "", Words.CompareVendor(app.VendorMode)));
    }

    // Progress and problems share one centered line. It stays away when there is nothing to say.
    int StatusLine(int y, bool force = false)
    {
        bool busy = homeNote != "" || app.AskWarning || app.Asking || app.Backlog > 0 || app.Queue.Paused || app.VendorMode || force;
        string text = homeNote != "" ? homeNote : Message();
        Color ink = homeNote != "" ? (homeNoteWarn ? Warn : Mint) : app.AskWarning || app.Queue.Paused ? Warn : Muted;
        homeNote = "";
        if (!busy || text == "") return y;
        body.Mark(y);
        return body.CenterText(text, W / 2, y + 2, Math.Min(W, 640), 14, ink) + 6;
    }

    int EmptyHome(int top, bool queue = false)
    {
        bool judging = !queue && (app.Asking || app.Api && app.AutoAsk && app.Backlog > 0 && !app.Queue.Paused);
        // One state, one sentence, one button. The button is whatever still stands between the player and a verdict.
        var (title, note, label, run) =
            queue ? (Words.QueueEmpty, Words.CopiedItemsWillAppearHere, "", null) :
            judging ? (Words.Evaluating2, app.DraftName, "", null) :
            !app.Capture.Listening ? (Words.WaitingForAnItem, Words.CopyAnItemAndInspect, Words.InspectClipboard, () => app.Inspect(false)) :
            S.ChatMode && app.Api && !app.Configured ? (Words.NeedKeyTitle, Words.NeedKeyNote(S.ProviderId), Words.AddKey, () => { Go(4); StartSetup(); }) :
            S.ChatMode && app.Api && !app.AutoAsk ? (Words.NeedSendTitle, Words.NeedSendNote(app.Service.Label), Words.TurnOnSending, app.ToggleAsk) :
            app.VendorMode ? (Words.CopyVendorItems, Words.QuickIntro, Words.InspectClipboard, () => app.Inspect(false)) :
            S.AutoTrack && P.Gear.Count == 0 ? (Words.FirstGearTitle, Words.FirstGearNote, Words.InspectClipboard, () => app.Inspect(false)) :
            (Words.WaitingForAnItem, Words.QuickIntro, Words.InspectClipboard, (Action?)(() => app.Inspect(false)));
        int room = Room - top, art = room >= 360 ? 84 : 64, cx = W / 2, text = Math.Min(W - 40, 620);
        int height = art + 18 + 50 + body.TextHeight(note, text, 15) + 8 + (run == null ? 0 : 60) + 40;
        int y = top + Math.Max(0, (room - height) * 45 / 100);
        // The line for the manual way takes its room from the orb, not from the page.
        if (S.ChatMode && !app.Api && !app.VendorMode && app.Capture.Listening && !queue) height += body.TextHeight(Words.ManualIdle, text, 13) + 6;
        int r = Math.Clamp((int)((room - (height - art)) / 2 / Orb.Reach), 34, 100);
        y = top + Math.Max(0, (room - (height - art) - Sheet.OrbHigh(r)) * 45 / 100);
        body.Flex = new(top + height - art, 34, 100, .45f);
        y = body.OrbAt(new("", 0, Gold, judging ? app.DraftSlot : "", judging), cx, y, r) + 10;
        body.Mark(y);
        body.Headline(cx, y, W - 40, 36, (title, false)); y += 50;
        body.Mark(y);
        y = body.CenterText(note, cx, y, text, 15, Soft) + 8;
        if (run != null)
        {
            body.Mark(y + 4);
            HeroButton(label, cx, y + 8, run); y += 60;
        }
        if (S.ChatMode && !app.Api && !app.VendorMode && app.Capture.Listening && !queue) y = body.CenterText(Words.ManualIdle, cx, y, text, 13, Muted) + 6;
        if (!judging) y = StatusLine(y);
        var row = new List<Quiet>();
        VendorChip(row);
        if (!judging && !queue && app.Reviews.Rows.FirstOrDefault() is ReviewEntry latest)
        {
            string verdict = LensCue.For(latest.Reply with { Archive = "history" }, null, "").Text;
            row.Add(new(Words.LastVerdict(Short(latest.Reply.Name, 30), verdict), () => Go(8), null, latest.When.ToLocalTime().ToString("dd MMM HH:mm", Words.Culture)));
        }
        if (S.ChatMode && !app.Api) row.Add(new(Words.OpenWeb, () => app.OpenChat()));
        if (!S.ChatMode) row.Add(new(Words.Method, () => OpenSettings(1)));
        MoreMenu(row);
        body.Mark(y);
        QuietRow(y, row, out y);
        return y;
    }

    // The verdict layout for a comparison that was made without a service.
    int LocalHome()
    {
        if (app.Selected is not Result r) return EmptyHome(0);
        dockSlot = r.Slot;
        unseen = News(r);
        var known = Evaluation.Facts(P, r.Next);
        string reason = known?.Reason ?? (r.Current == null ? Words.SlotHelp(r.Slot) : Words.OfflineStats);
        string action = known?.Decision ?? (r.Current == null ? Words.MissingSlot : Words.StatsMode);
        Color ink = known == null ? Soft : Popup.Ink(known.Verdict);
        if (known != null) dockInk = ink;
        var rows = r.Current != null && r.Verdict != "WORN" ? Obsidian.Balanced(Obsidian.FromResult(r, 99), 4) : [];
        int cx = W / 2, text = Math.Min(W - 40, 620);
        var (size, high) = body.FitWord(action, Math.Min(W - 60, 720), known == null ? 44 : Room >= 400 ? 84 : 60, 26);
        int height = 24 + 40 + high + body.TextHeight(reason, text, 15) + 12 + (rows.Count > 0 ? 72 : 0) + 96, y = Math.Max(0, (Room - height) * 45 / 100);
        var orb = body.PlanOrb(action, known == null ? 0 : known.Verdict is "TAK" or "GİY" ? 1 : 3, ink, r.Slot, rows.Count, W, Room, height - high, rows.Count > 0 ? 72 : 0);
        if (orb is { } plan) y = Math.Max(0, (Room - plan.Whole) * 45 / 100);
        body.Center(Words.WearingNow(r.Slot, r.Current?.Name), 0, y, W, 24, 15, Muted); y += 24;
        body.Mark(y);
        body.CenterItem(r.Next.Name, cx, y, W - 40, 27, 40, r.Next); y += 40;
        if (orb is { } put) { y = body.OrbVerdict(put, cx, y, Cells(rows)); if (put.Flanks) rows = []; if (put.Inside) body.Flex = new(put.Whole - Sheet.OrbHigh(put.R), 72, 132, .45f); }
        else { body.Mark(y, .9f); body.Word(action, cx, y, size, ink, W - 40); y += high; }
        body.Mark(y);
        y = body.CenterText(reason, cx, y, text, 15, Soft) + 12;
        if (rows.Count > 0) { body.Mark(y, 1, body.Columns(Cells(rows), cx, y, Math.Min(W, 640))); y += 72; }
        body.Mark(y);
        HeroButton(Words.InspectorPage, cx, y, () => Go(2), ""); y += 50;
        if (app.Error != "") y = body.CenterText(app.Error, cx, y, text, 14, Warn) + 6;
        var row = new List<Quiet> { new(Words.InspectClipboard, () => app.Inspect(false)), new(Words.Method, () => OpenSettings(1)) };
        VendorChip(row);
        MoreMenu(row);
        body.Mark(y);
        QuietRow(y, row, out y);
        return y;
    }

    int Chat()
    {
        bool reply = app.AnswerText.Length > 0, draft = app.Draft.Length > 0, queue = chatTab == 3;
        // With automatic sending the draft is an inner detail. It opens only from the menu.
        if (chatTab == 0 && !reply && draft && !app.Api) chatTab = 1;
        if (!draft && chatTab != 0 && !queue) chatTab = 0;

        string[] tabs = [Words.LastReply, Words.Draft, Words.ItemText, Words.Queue + app.Queue.Count];
        bool tools = reply && chatTab == 0 && !app.Asking;
        bool showTabs = !tools && (chatTab != 0 || !app.Api && draft);
        if (showTabs)
        {
            var shown = Enumerable.Range(0, tabs.Length).Where(i => !(i == 0 && !reply && draft || i is 1 or 2 && !draft ||
                i == 3 && !queue && !app.AutoAsk && app.Queue.Count == 0 && app.BatchDraft == "")).ToArray();
            Tabs("chat", 0, [.. shown.Select(i => tabs[i])], Array.IndexOf(shown, chatTab), i => { pendingStageKind = StageTransitionKind.SettingsTab; pendingStageDir = shown[i] > chatTab ? 1 : -1; chatTab = shown[i]; fullDraft = false; RefreshPage(); }, 34);
        }
        int top = showTabs ? 48 : 0;
        if (showTabs) body.Mark(top - 4);

        var parts = app.AnswerText.Split("  /  ", 2, StringSplitOptions.TrimEntries);
        string Describe(Item i) => i.Vendor ? (i.Price == "" ? Words.PriceUnknown : Words.Price(i.Price)) + "     " + i.Name + "  ·  " + i.Kind : i.Name + "  ·  " + i.Kind;
        string value = chatTab switch
        {
            0 => parts[^1],
            1 => app.Draft,
            3 => string.Join("\r\n\r\n",
                app.Queue.Active.Select(i => Words.Processing + Describe(i))
                .Concat(app.Queue.Waiting.Select((i, n) => (n + 1).ToString("00") + "   " + Describe(i)))),
            _ => app.Original
        };
        if (value == "") return EmptyHome(top, queue);
        if (chatTab == 0 && app.Replies.Count > 0) return DecisionPane();
        if (chatTab == 1 && !fullDraft) return DraftHero(top);

        int y;
        if (queue && app.Queue.Count <= 5 && app.Queue.Active.Length == 0 && !fullDraft &&
            app.Queue.Waiting.All(item => Logical(TextRenderer.MeasureText(item.Name, body.ItemFont(Odak.Body)).Width) < W - 332))
        {
            body.Headline(W / 2, top + 4, W - 40, 28, (app.Queue.Paused ? Words.QueuePaused : Words.ItemsQueued(app.Queue.Count), false));
            y = InCard(top + 56, y =>
            {
            int index = 0;
            foreach (var item in app.Queue.Waiting)
            {
                if (index > 0) body.Rule(y);
                string price = item.Vendor ? (item.Price == "" ? Words.PriceUnknown : Words.Price(item.Price)) : "";
                body.Txt((++index).ToString(), 0, y, 34, Odak.Meta, Muted, false, 42);
                body.ItemTitle(item.Name, 30, y, W - 322, Odak.Heading, 42, item);
                body.Txt(item.Kind, price == "" ? W - 160 : W - 280, y, price == "" ? 160 : 120, Odak.Note, Soft, false, 42, price == "");
                if (price != "") body.Txt(price, W - 160, y, 160, Odak.Body, item.Price == "" ? Warn : Soft, true, 42, true);
                y += 42;
            }
            return y;
            }, top: 2, bottom: 2) + 18;
        }
        else
        {
            int view = Math.Clamp(Room - top - 104, 200, 520);
            body.TextPlate(0, top, W, view);
            string heading = queue ? (app.Queue.Paused ? Words.QueuePaused : Words.ItemsQueued(app.Queue.Count)) : chatTab == 0 && parts.Length > 1 ? parts[0] : app.DraftName;
            body.Txt(heading, 20, top + 14, W - 180, 18, White, true, 28);
            body.Txt(queue ? (app.Queue.Active.Concat(app.Queue.Waiting).Any(i => i.Vendor) ? Words.VendorShort : S.BatchCompare ? Words.BatchComparison : Words.OneAtATime) : chatTab == 0 ? app.ReplyTime : chatTab == 1 ? Words.Draft : Words.OriginalText,
                W - 170, top + 18, 150, 12, Muted, false, 20, true);
            // A field keeps a little room before its letters, so it begins that much earlier than the heading.
            ReadBox(value, tabs[chatTab], 18, top + 52, W - 38, view - 68, queue || chatTab == 0 ? Odak.Body : Odak.Meta, Obsidian.Surface, !queue && chatTab != 0);
            y = top + view + 12;
        }
        body.Mark(y);
        if (queue)
        {
            if (app.Backlog > 0) { HeroButton(app.Queue.Paused ? Words.Resume : Words.SendNow, W / 2, y, app.FlushQueue); y += 48; }
        }
        else
        {
            HeroButton(chatTab == 0 ? Words.CopyReply : chatTab == 1 ? Words.CopyDraft : Words.CopyText, W / 2, y, () => CopyOut(chatTab == 0 ? app.AnswerText : value),
                chatTab == 0 || chatTab == 1 && app.CanImport ? "" : "primary"); y += 48;
        }
        // The heading of the queue already says how many items wait.
        if (!queue || homeNote != "" || Message() != Words.Waiting + Words.ItemCount(app.Backlog)) y = StatusLine(y);
        var row = new List<Quiet>();
        if (queue && app.Backlog > 0) row.Add(new(Words.ClearQueue, app.ClearQueue));
        if (queue && !fullDraft && app.Queue.Count <= 5) row.Add(new(Words.Details, () => { fullDraft = true; RefreshPage(); }));
        if (queue && app.BatchDraft != "") row.Add(new(Words.CopyLastBatch, () => CopyOut(app.BatchDraft)));
        if (chatTab == 1 && app.CanImport) row.Add(new(Words.ImportAnswer, () => app.Import(), Gold));
        VendorChip(row);
        MoreMenu(row);
        QuietRow(y, row, out y);
        return y;
    }

    // A draft that waits to be pasted by hand: the item, what to do next, one button.
    int DraftHero(int top)
    {
        dockSlot = app.DraftSlot;
        int room = Room - top, cx = W / 2, art = room >= 340 ? 104 : 72, text = Math.Min(W - 40, 620);
        var cells = app.DraftComparison is { } local ? Cells(Obsidian.Balanced(Obsidian.FromResult(local, 99), 4)) : [];
        string detail = app.Asking ? Words.Evaluating2 : app.Api || app.AskWarning ? Message() : Words.ManualGuide;
        int height = art + 8 + 42 + body.TextHeight(detail, text, 15) + 10 + (cells.Count > 0 ? 72 : 0) + 88;
        int y = top + Math.Max(0, (room - height) * 45 / 100);
        int r = Math.Clamp((int)((room - (height - art)) / 2 / Orb.Reach), 34, 84);
        y = top + Math.Max(0, (room - (height - art) - Sheet.OrbHigh(r)) * 45 / 100);
        body.Flex = new(top + height - art, 34, 84, .45f);
        y = body.OrbAt(new("", 0, Gold, app.DraftSlot, app.Asking), cx, y, r) + 6;
        body.Mark(y);
        body.CenterItem(app.DraftName, cx, y, W - 40, 30, 40, null); y += 42;
        y = body.CenterText(detail, cx, y, text, 15, app.AskWarning ? Warn : Soft) + 10;
        if (cells.Count > 0) { body.Mark(y, 1, body.Columns(cells, cx, y, Math.Min(W, 640))); y += 72; }
        body.Mark(y);
        if (app.CanImport) HeroButton(Words.ImportAnswer, cx, y, () => app.Import());
        else HeroButton(Words.CopyDraft, cx, y, () => CopyOut(app.Draft));
        y += 48;
        if (homeNote != "") y = StatusLine(y);
        var row = new List<Quiet>();
        if (app.CanImport)
        {
            row.Add(new(Words.CopyDraft, () => CopyOut(app.Draft)));
            row.Add(new(Words.PendingCount(app.PendingDrafts.Count), () => app.ReviewDrafts(), null, Words.ShortcutHint(S.WebKey, S.ImportKey)));
        }
        if (!app.Api) row.Add(new(Words.OpenWeb, () => app.OpenChat()));
        row.Add(new(Words.Details, () => { fullDraft = true; RefreshPage(); }));
        VendorChip(row);
        MoreMenu(row);
        body.Mark(y);
        QuietRow(y, row, out y);
        return y;
    }
    static List<(string, string, Color)> Cells(IEnumerable<Obsidian.DeltaRow> rows) =>
        [.. rows.Select(r => (r.Delta, Obsidian.Neat(r.Label), r.Positive == true ? Good : r.Positive == false ? Bad : Muted))];

    void ReadBox(string content, string title, int x, int y, int w, int h, int size, Color? bg = null, bool mono = false)
    {
        var font = body.FontAt(size, false, mono);
        bool scroll = TextRenderer.MeasureText(content, font, new Size(D(w - 9), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + font.Height > D(h);
        var box = body.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = scroll ? ScrollBars.Vertical : ScrollBars.None, BorderStyle = BorderStyle.None,
            BackColor = bg ?? Black, ForeColor = Soft, AccessibleName = title, Font = font, Text = content.ReplaceLineEndings("\r\n")
        }, x, y, w, h);
        if (scroll) DarkScroll(Sheet.Whole(box));
    }

    string Message()
    {
        if (app.AnswerText != "" && app.AskStatus == Words.ManualGuide && !app.AskWarning && !app.Asking && app.Backlog == 0)
            return app.ReplyTime;
        if (!app.Capture.Listening && !app.AskWarning && !app.Asking && app.Draft == "") return Words.AutomaticTrackingIsOffEnable;
        if (app.VendorMode && !app.AskWarning && !app.Asking && app.Queue.Count == 0 && app.Draft == "" && app.AnswerText == "" &&
            (app.AskStatus == Words.VendorModeOnTurnIt || app.AskStatus.StartsWith("Auto Ask") || app.AskStatus.StartsWith("Manual mode")))
            return app.AutoAsk ? Words.ItemsAreGroupedForSeconds : Words.CopyItemsInSequencePaste;
        if (app.Queue.Paused) return app.AskWarning ? Session.FriendlyStatus(app.AskStatus) : Words.PendingQueue;
        if (app.Api && !app.Configured) return Words.KeyInvalid;
        if (app.Api && !app.AutoAsk && !app.AskWarning && app.AnswerText == "") return Words.ApiOff;
        if (!app.Api && !app.AskWarning && app.Draft == "" && !app.VendorMode && app.AnswerText == "" && app.LastFailure == "") return "";
        if (app.Reconnecting) return Words.Reconnecting;
        if (app.Asking && app.Queue.Active.Length > 0) return Words.Evaluating + Words.ItemCount(app.Queue.Active.Length);
        if (app.Backlog > 0 && !app.AskWarning) return Words.Waiting + Words.ItemCount(app.Backlog);
        string detail = Session.FriendlyStatus(app.AskStatus);
        if (app.AskWarning && app.LastResult == Words.Failed) return Words.Failed2 + detail;
        if (!app.AskWarning && app.AnswerText != "" && app.LastResult == Words.Completed && app.AskStatus.StartsWith(Words.ReplyReceived2))
            return Words.Completed2 + app.ReplyTime;
        return detail;
    }
}

internal sealed partial class Session
{
    internal static string FriendlyStatus(string message)
    {
        return message switch
        {
            string s when s.StartsWith("Response received  /  ", StringComparison.Ordinal) => Words.ReplyReceived + s["Response received  /  ".Length..],
            "Clipboard busy. Copy the draft here." => Words.ClipboardBusyCopyTheDraft,
            "Busy. New item only copied." => Words.RequestInProgressNewItem,
            "Cancelled. Game closed or timed out." => Words.TheGameClosedOrThe,
            "Cancelled before writing." => Words.StoppedBeforeWritingTheDraft,
            "Manual mode. No automatic sending." => Words.ManualGuide,
            "Auto Ask on. Open Build önerisi in the Affixary project." => Words.AutoAskOnKeepBuild,
            "Draft copied. Paste it in your build chat." => Words.PasteTheDraftIntoYour,
            "Checking desktop connection..." => Words.CheckingConnection,
            "Connected. Empty editor found. No message sent." => Words.ConnectionReadyNoMessageSent,
            "Collecting gear" => Words.CollectingItems,
            "Aynı build ve eşya için kayıtlı yanıt. Yeni mesaj gönderilmedi." => Words.CachedReplyNoNewMessage,
            string s when s.StartsWith("Waiting for ChatGPT") => Words.WaitingForChatGPT2,
            string s when s.StartsWith("Checking Build önerisi") => Words.CheckingBuildNerisi,
            "ChatGPT draft present. Text left unchanged." => Words.ChatGPTAlreadyHasADraft,
            "Send is active. Check ChatGPT draft." => Words.SendIsActiveCheckYour,
            "ChatGPT attachment present." => Words.ChatGPTHasAnAttachmentSend,
            "ChatGPT is still responding." => Words.ChatGPTIsStillResponding,
            "ChatGPT editor unavailable" => Words.ChatGPTEditorUnavailable,
            "Open Affixary / Build önerisi in ChatGPT" => Words.OpenBuildNerisiInThe,
            "No verified reply. Check Build önerisi." => Words.ReplyNotVerifiedCheckBuild,
            "Duplicate skipped. No new request sent." => Words.AlreadyRequestedNoDuplicateSent,
            "Waiting items cleared." => Words.WaitingItemsCleared,
            "Queue full. Item copied only." => Words.QueueFullItemCopiedOnly,
            "Queue ready" => Words.QueueReady,
            string s when s.EndsWith("Check draft.") => Words.CouldNotSendCheckYour,
            string s when s.StartsWith("Recorded in ") => Words.SlotConfirmedNoMessageSent,
            "Previous build reply ignored. Copy again to compare." => Words.PreviousBuildReplyIgnoredCopy,
            "Build changed. Check the queue." => Words.BuildChangedCheckTheQueue,
            "Cancelled. Draft copied." => Words.SendingStoppedDraftOnClipboard,
            "Gönderim doğrulanmadı. ChatGPT taslağını kontrol et." => Words.CouldNotSendCheckYour,
            "Gönderim iptal edildi." => Words.StoppedBeforeWritingTheDraft,
            "Chat changed. Check ChatGPT" or "Chat changed. Not sent." => Words.ChatChangedNothingSent,
            "ChatGPT taslağı değişti. Üzerine yazılmadı." or "Draft changed. Not sent." => Words.DraftChangedNothingSent,
            "Build updated. Previous results cleared." => Words.BuildUpdatedOldResultsCleared,
            "Equipped item removed from waiting list." => Words.EquippedItemRemovedFromQueue,
            "Build changed. Waiting for the previous request to finish." => Words.BuildChangedWaitingForThe,
            string s when s.Contains("Exception") => Words.ConnectionFailedCheckDiagnostics,
            _ => message
        };
    }
}
