using System.Diagnostics;
using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    int SessionPage()
    {
        Header(Words.Nav[9], Words.ForThisCharacterAndPlay, false);
        body.Button(Words.History2, W - 102, 2, 102, () => Go(8), "", 30);
        if (app.Run is not LootSession run)
        {
            int at = Nothing(90, Words.SessionTrackingIsOff, Words.DescLootSession);
            HeroButton(Words.Settings, W / 2, at, () => OpenSettings(3));
            return at + 60;
        }
        if (run.Total + run.Swaps > 0) body.Button(Words.NewSession, 0, 2, 118, app.NewRun, "", 30);

        string[] captions = [Words.Inspected, "Upgrade", Words.Rejected, Words.Conditional, Words.Pending];
        int[] values = [run.Total, run.Count(Outcome.Upgrade), run.Count(Outcome.Rejected), run.Count(Outcome.Conditional), run.Count(Outcome.Pending)];
        int y = InCard(80, y =>
        {
            body.Columns(captions.Select((name, j) => (values[j].ToString(), name, j == 1 ? Good : j == 3 ? Warn : White)).ToList(), W / 2, y + 6, W, 28);
            return y + 72;
        }) + 12;

        y = InCard(y, y =>
        {
            body.Txt(Words.ConfirmedChanges + run.Swaps, 0, y + 6, W - 170, 15, White, true, 22);
            body.Txt(run.LastChange == "" ? Words.InitialRecordsAndInferredMoves : run.LastChange, 0, y + 29, W - 170, 13, Muted, false, 20);
            if (app.CanUndo) body.Button(Words.UndoLastRecord, W - 156, y + 12, 156, app.UndoAutomatic, "", 30);
            return y + 52;
        }) + 18;

        body.Label(Words.RecentItems, 0, y, W - 144);
        body.Button(Words.RecentResults, W - 134, y - 6, 134, app.BrowseRecent, "", 28);
        y += 30;
        if (run.Total == 0) y = body.CenterText(Words.CopyAnItemWithCtrl, W / 2, y + 14, W - 40, 15, Soft) + 14;
        else y = InCard(y, y =>
        {
            bool first = true;
            foreach (var item in run.Latest)
            {
                if (!first) body.Rule(y);
                first = false;
                Color outInk = item.Outcome switch { Outcome.Upgrade => Good, Outcome.Conditional => Warn, Outcome.Rejected => Bad, _ => Soft };
                body.ItemTitle(item.Name, 0, y + 9, W - 300, 16, 24);
                body.Txt((item.Vendor ? Words.VendorShort + " · " : "") + item.Kind + "   ·   " + item.When.ToString("HH:mm"), W - 292, y + 10, 160, 12, Muted, false, 22);
                body.Txt(item.Label, W - 124, y + 10, 124, 13, outInk, true, 22, true);
                y += 42;
            }
            return y;
        }, top: 2, bottom: 2);

        return body.CenterText(Words.SameTextAndModeCount, W / 2, y + 12, W - 20, 12, Muted) + 14;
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
    static string[] measures => [Words.Clipboard, Words.ProviderName, Words.Status, "Smart Queue", Words.LastResult, Words.LastError, Words.Retry, Words.Profile, Words.DecisionHistory, "CPU", "RAM"];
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
        body.Button(Words.Refresh, W - 88, 2, 88, RefreshPage, "", 30);
        string integrity = app.Disk.Integrity();
        string ram = Words.Measuring, cpu = Words.Measuring;
        long last = 0; TimeSpan previous = default;
        var labels = new List<Label>();
        int y = 76, top = y;
        for (int idx = 0; idx < measures.Length; idx++)
        {
            string name = measures[idx];
            if (idx is 0 or 4 or 7 or 9) body.Mark(y); else body.Rect(18, y, W - 36, 1, Hairline);
            body.Txt(name, 18, y + 5, 178, 13, Muted, false, 22);
            labels.Add(body.Add(new EdgeLabel
            {
                TextAlign = ContentAlignment.MiddleRight, BackColor = Color.Transparent, ForeColor = White, AutoEllipsis = true,
                UseMnemonic = false, Font = body.FontAt(13, true, true), AccessibleName = name
            }, 202, y + 5, W - 220, 22));
            y += 32;
            if (idx is 3 or 6 or 8 || idx == measures.Length - 1) { body.Card(0, top - 2, W, y - top + 4); y += 12; top = y; }
        }
        void UpdateValues()
        {
            using var process = Process.GetCurrentProcess();
            long now = Stopwatch.GetTimestamp();
            var time = process.TotalProcessorTime;
            if (last != 0) cpu = Words.OneCore((time - previous).TotalMilliseconds / Stopwatch.GetElapsedTime(last, now).TotalMilliseconds * 100);
            previous = time; last = now;
            ram = $"{process.WorkingSet64 / 1048576d:0.0} MiB  ·  working set";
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
