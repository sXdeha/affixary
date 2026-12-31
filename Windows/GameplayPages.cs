using System.Diagnostics;
using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    // The evening in one glass: how many items were looked at, what became of them on both sides, the last ones below.
    int SessionPage()
    {
        int cx = W / 2;
        HistoryTabs(Vendors ? 3 : 2, Vendors);
        if (app.Run is not LootSession run)
        {
            int at = Nothing(TabRoom, Words.SessionTrackingIsOff, Words.DescLootSession);
            body.Mark(at); HeroButton(Words.Settings, cx, at, () => OpenSettings(3));
            return at + 60;
        }
        if (run.Total + run.Swaps == 0)
        {
            int at = Nothing(TabRoom, Words.NothingInspected, Words.CopyAnItemWithCtrl);
            body.Mark(at); HeroButton(Words.InspectClipboard, cx, at, () => app.Inspect(false)); at += 52;
            return at;
        }
        (string Value, string Label, Color Ink) Cell(Outcome of, string label, Color ink) { int n = run.Count(of); return (n.ToString(), label, n == 0 ? Muted : ink); }
        // What was good stands on the left, what was turned down or still waits on the right.
        (string Value, string Label, Color Ink)[] cells = [Cell(Outcome.Upgrade, Words.UpgradesFound, Good), Cell(Outcome.Conditional, Words.Conditional, Warn), Cell(Outcome.Rejected, Words.Rejected, Bad), Cell(Outcome.Pending, Words.Pending, White)];
        string total = run.Total.ToString(), last = run.Swaps > 0 ? Words.ConfirmedChanges + run.Swaps + (run.LastChange == "" ? "" : "   ·   " + run.LastChange) : Words.ForThisCharacterAndPlay;
        // The first items of the list can be seen without scrolling.
        int seen = Math.Max(Room, 380), others = Math.Max(136 + TabRoom, seen + 72 - 236 + 28), y = TabRoom;
        body.Mark(y);
        bool beside = false;
        if (body.PlanOrb(total, 0, Gold, "", cells.Length, W, seen, others, 72) is { } plan) { beside = plan.Flanks; y = body.OrbVerdict(plan, cx, y, cells); }
        else { var (size, high) = body.FitWord(total, W - 60, 84, 44); body.Word(total, cx, y, size, White, W - 40); y += high; }
        body.Mark(y);
        body.Center(Words.ItemsInspected(run.Total), 0, y, W, 38, 26, White, true); y += 40;
        y = body.CenterText(last, cx, y, Math.Min(W - 40, 640), 14, run.Swaps > 0 ? Soft : Muted) + 6;
        if (!beside) { y += 6; body.Mark(y, 1, body.Columns(cells, cx, y, Math.Min(W, 660))); y += 66; }
        body.Mark(y);
        var row = new List<Quiet> { new(Words.RecentResults, app.BrowseRecent) };
        if (app.CanUndo) row.Add(new(Words.UndoRecord(P.Undo[0].Slot), app.UndoAutomatic));
        row.Add(new(Words.NewSession, app.NewRun, null, Words.ForThisCharacterAndPlay));
        QuietRow(y, row, out y); y += 14;
        if (!run.Latest.Any()) return y;
        y = InCard(y, y =>
        {
            bool first = true;
            // The results share one width, so the column before them stands straight.
            int end = run.Latest.Max(i => Math.Max(100, body.Measure(i.Label, 14, true) + 8)), wide = W - 46 - end - 12, name = wide * 58 / 100;
            foreach (var item in run.Latest)
            {
                if (!first) body.Rule(y);
                first = false;
                Color ink = item.Outcome switch { Outcome.Upgrade => Good, Outcome.Conditional => Warn, Outcome.Rejected => Bad, _ => Soft };
                body.SlotArt(Slots.For(item.Kind)[0], 0, y + 7, 32);
                body.ItemTitle(item.Name, 46, y + 10, name, 16, 26);
                body.Txt((item.Vendor ? Words.VendorShort + "  ·  " : "") + item.Kind + "  ·  " + item.When.ToString("HH:mm"), 46 + name + 6, y + 12, wide - name - 6, 13, Muted, false, 22);
                body.Txt(item.Label, W - end, y + 11, end, 14, ink, true, 24, true);
                y += 46;
            }
            return y;
        }, top: 2, bottom: 2);
        return y + 8;
    }

    System.Windows.Forms.Timer? sampler;
    internal bool Sampling => sampler?.Enabled == true;
    void StopSampling() { sampler?.Dispose(); sampler = null; }
    void SyncSampler()
    {
        if (sampler != null) sampler.Enabled = Page == 10 && Visible && WindowState != FormWindowState.Minimized;
    }
    string[] ReadHealth(string cpu, string ram, string integrity) => [
        app.ClipboardLabel, app.Connection, app.Stage, app.QueueLabel,
        app.LastSuccess == "" ? Words.NoneYet : app.LastSuccess,
        app.LastFailure == "" ? Words.None : app.LastDiagnosticCode == "" ? app.LastFailure : app.LastFailure + " [" + app.LastDiagnosticCode + "]",
        app.Retry, integrity, app.Reviews.Available ? Words.Readable : Words.Unreadable, cpu, ram
    ];
    static string[] measures => [Words.Clipboard, Words.ProviderName, Words.Status, Words.Queue.Trim(), Words.LastResult, Words.LastError, Words.Retry, Words.Profile, Words.DecisionHistory, "CPU", "RAM"];
    internal string DiagnosticText(string cpu, string ram, string integrity)
    {
        // Allowlisted internal status codes only. Never include arbitrary exceptions or user-provided text.
        var rows = ReadHealth(cpu, ram, integrity);
        return "Affixary " + typeof(Session).Assembly.GetName().Version!.ToString(3) + Environment.NewLine +
            string.Join(Environment.NewLine, measures.Select((label, i) => label + "   " + rows[i]));
    }
    int DiagnosticsPage()
    {
        Header(Words.Diagnostics, Words.LastConnectionAttemptCPUAnd, false);
        Back(Words.SettingsCatSystem, () => OpenSettings(5));
        body.Button(Words.Refresh, W - 100, 2, 100, RefreshPage, "", 34);
        string integrity = app.Disk.Integrity();
        string ram = Words.Measuring, cpu = Words.Measuring;
        long last = 0; TimeSpan previous = default;
        var labels = new List<Label>();
        int y = 76, top = y, line = Compact ? 27 : 32;
        for (int idx = 0; idx < measures.Length; idx++)
        {
            string name = measures[idx];
            if (idx is 0 or 4 or 7 or 9) body.Mark(y); else body.Rect(18, y, W - 36, 1, Hairline);
            body.Txt(name, 18, y + (line - 22) / 2, 178, 13, Muted, false, 22);
            labels.Add(body.Add(new EdgeLabel
            {
                TextAlign = ContentAlignment.MiddleRight, BackColor = Color.Transparent, ForeColor = White, AutoEllipsis = true,
                UseMnemonic = false, Font = body.FontAt(13, true, true), AccessibleName = name
            }, 202, y + (line - 22) / 2, W - 220, 22));
            y += line;
            if (idx is 3 or 6 or 8 || idx == measures.Length - 1) { body.Card(0, top - 2, W, y - top + 4); y += 12; top = y; }
        }
        void UpdateValues()
        {
            using var process = Process.GetCurrentProcess();
            long now = Stopwatch.GetTimestamp();
            var time = process.TotalProcessorTime;
            if (last != 0) cpu = Words.OneCore((time - previous).TotalMilliseconds / Stopwatch.GetElapsedTime(last, now).TotalMilliseconds * 100);
            previous = time; last = now;
            ram = string.Create(Words.Culture, $"{process.WorkingSet64 / 1048576d:0.0} MiB");
            var rows = ReadHealth(cpu, ram, integrity);
            for (int i = 0; i < labels.Count; i++)
            {
                if (labels[i].Text != rows[i]) labels[i].Text = rows[i];
                labels[i].ForeColor = i == 5 && app.LastFailure != "" || i == 7 && integrity != Words.Verified || i == 8 && !app.Reviews.Available ? Warn : White;
            }
        }
        UpdateValues();
        sampler = new() { Interval = 1200 };
        sampler.Tick += (_, _) => { if (Sampling) UpdateValues(); };
        SyncSampler();
        y += 4;
        var status = body.Add(new EdgeLabel
        {
            Text = Words.NoCharacterPathOrMessage, BackColor = Color.Transparent, ForeColor = Muted, UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft, Font = body.FontAt(12), AutoEllipsis = true
        }, 0, y + 5, W - 166, 22);
        body.Button(Words.CopyDiagnostics, W - 154, y, 154, () =>
        {
            try { Clipboard.SetText(DiagnosticText(cpu, ram, integrity)); status.Text = Words.DiagnosticsCopiedToClipboard; }
            catch (System.Runtime.InteropServices.ExternalException) { status.Text = Words.ClipboardBusyTryAgain; }
        }, "primary", 30);
        return y + 48;
    }
}
