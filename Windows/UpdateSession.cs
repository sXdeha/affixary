using System.Diagnostics;
namespace Lens;

internal enum UpdateStage { Idle, Checking, Newest, Offered, Waiting, Loading, Installing, Failed }

// The only connection the app opens on its own. It asks GitHub for the newest release and nothing else.
internal sealed partial class Session
{
    static readonly Lazy<HttpClient> updateClient = new(() => new HttpClient(new SocketsHttpHandler
    {
        AllowAutoRedirect = true, MaxAutomaticRedirections = 4, UseCookies = false, UseProxy = true, PooledConnectionLifetime = TimeSpan.FromMinutes(3)
    }) { Timeout = TimeSpan.FromSeconds(30) });
    #if VERIFY_UI
    internal HttpClient? UpdateSimulation;
    internal string? UpdateHome;
    internal Action<ProcessStartInfo>? UpdateLaunch;
    internal Task UpdateWork = Task.CompletedTask;
    HttpClient UpdateHttp => UpdateSimulation ?? throw new InvalidOperationException("No network in tests");
    string UpdateDir => UpdateHome ?? AppContext.BaseDirectory;
    #else
    static HttpClient UpdateHttp => updateClient.Value;
    static string UpdateDir => AppContext.BaseDirectory;
    const Action<ProcessStartInfo>? UpdateLaunch = null;
    #endif
    readonly System.Windows.Forms.Timer updateTimer = new();
    readonly CancellationTokenSource updateStop = new();
    internal UpdateStage UpdateState { get; private set; }
    internal UpdateOffer? Offer { get; private set; }
    internal UpdateError UpdateProblem { get; private set; }
    internal int UpdatePercent { get; private set; }
    internal bool UpdateBusy => UpdateState is UpdateStage.Checking or UpdateStage.Waiting or UpdateStage.Loading or UpdateStage.Installing;
    internal string UpdateLine => UpdateState switch
    {
        UpdateStage.Checking => Words.UpdateChecking,
        UpdateStage.Newest => Words.UpdateNewest(Updates.Current),
        UpdateStage.Offered => Words.UpdateReady(Offer!.Version),
        UpdateStage.Waiting => Words.UpdateAfterReply,
        UpdateStage.Loading or UpdateStage.Installing => Words.UpdateLoading(Offer!.Version),
        UpdateStage.Failed => Words.UpdateFailed(UpdateProblem),
        _ => Words.UpdateIdle(Updates.Current)
    };
    internal string UpdateButton => UpdateState switch
    {
        UpdateStage.Loading => UpdatePercent + "%",
        UpdateStage.Installing => Words.UpdateInstalling,
        UpdateStage.Checking => Words.UpdateChecking,
        _ => Offer != null ? Words.UpdateShort : Words.UpdateCheckNow
    };

    void StartUpdates()
    {
        if (testing) return;
        updateTimer.Interval = 12000;
        updateTimer.Tick += (_, _) =>
        {
            if (updateTimer.Interval == 12000) { updateTimer.Interval = 6 * 60 * 60 * 1000; ClearPackages(); }
            if (S.CheckUpdates && Offer == null && !UpdateBusy) _ = CheckUpdates(false);
        };
        updateTimer.Start();
    }

    // Someone who leaves the app running sees a release when they come back to the window.
    // The first check after the start belongs to the timer, and an answer counts for half an hour.
    long? lastLook;
    internal void LookForUpdate(long now)
    {
        if (lastLook is not long last || now - last < 30 * 60 * 1000 || !S.CheckUpdates || Offer != null || UpdateBusy || closing) return;
        var work = CheckUpdates(false);
        #if VERIFY_UI
        UpdateWork = work;
        #endif
    }

    void StopUpdates() { updateTimer.Dispose(); updateStop.Cancel(); }

    static void ClearPackages()
    {
        try { foreach (string dir in Directory.GetDirectories(Path.GetTempPath(), "affixary-update-*")) Directory.Delete(dir, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    void SetUpdate(UpdateStage stage, UpdateError problem = UpdateError.None)
    {
        UpdateState = stage; UpdateProblem = problem;
        Window?.UpdateChanged();
    }

    // A check nobody asked for never shows a problem.
    internal async Task CheckUpdates(bool byHand)
    {
        if (UpdateBusy || closing) return;
        lastLook = Environment.TickCount64;
        if (byHand) SetUpdate(UpdateStage.Checking);
        var result = await Updates.Check(UpdateHttp, Updates.Current, updateStop.Token);
        if (closing || !byHand && UpdateBusy) return;
        if (result.Offer != null) { Offer = result.Offer; SetUpdate(UpdateStage.Offered); }
        else if (byHand) SetUpdate(result.Error == UpdateError.None ? UpdateStage.Newest : UpdateStage.Failed, result.Error);
    }

    internal void PressUpdate()
    {
        if (UpdateBusy) return;
        var work = Offer == null ? CheckUpdates(true) : InstallUpdate(Offer);
        #if VERIFY_UI
        UpdateWork = work;
        #endif
    }

    async Task InstallUpdate(UpdateOffer offer)
    {
        // A copy outside a known installation cannot be replaced safely, so the player gets the download page.
        if (!Updates.Managed(UpdateDir))
        {
            var page = new ProcessStartInfo(Updates.Page) { UseShellExecute = true };
            if (UpdateLaunch != null) UpdateLaunch(page); else try { Process.Start(page)?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
            return;
        }
        string folder = Path.Combine(Path.GetTempPath(), "affixary-update-" + Guid.NewGuid().ToString("N"));
        string package = Path.Combine(folder, $"AffixaryUpdate-{offer.Version}.exe");
        UpdatePercent = 0;
        SetUpdate(UpdateStage.Loading);
        var error = await Updates.Download(UpdateHttp, offer, package, percent =>
        {
            if (dispatch.IsHandleCreated && !dispatch.IsDisposed) dispatch.BeginInvoke(() =>
            {
                if (UpdateState != UpdateStage.Loading) return;
                UpdatePercent = percent; Window?.UpdateChanged();
            });
        }, updateStop.Token);
        if (closing) return;
        if (error == UpdateError.None && Asking)
        {
            // A reply that may already be paid for is not thrown away.
            SetUpdate(UpdateStage.Waiting);
            while (Asking && !closing) await Task.Delay(200);
            if (closing) return;
        }
        if (error == UpdateError.None && !Updates.Launch(package, offer, UpdateDir, Words.English == false, UpdateLaunch)) error = UpdateError.Disk;
        if (error != UpdateError.None)
        {
            try { Directory.Delete(folder, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            SetUpdate(UpdateStage.Failed, error);
            return;
        }
        SetUpdate(UpdateStage.Installing);
        ExitThread();
    }
}

internal sealed partial class Home
{
    // Shown only while there is something to install, so the bar stays as quiet as before.
    ActionButton? updateButton;

    // Progress repaints one button. The page is rebuilt only when what it offers changes.
    UpdateStage shownStage;
    internal void UpdateChanged()
    {
        if (IsDisposed || !ready) return;
        bool moved = shownStage != app.UpdateState; shownStage = app.UpdateState;
        if (moved) { SyncNavigation(); if (Page == 4 && settingsCategory == 0) RefreshPage(); }
        LabelUpdate(updateButton);
        if (updateRow is { IsDisposed: false }) { updateRow.Text = app.UpdateButton; updateRow.Invalidate(); }
    }
    ActionButton? updateRow;

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); Sighted(); app.LookForUpdate(Environment.TickCount64); }

    void LabelUpdate(ActionButton? b)
    {
        if (b is not { IsDisposed: false } || app.Offer == null) return;
        if (b.Text != "") b.Text = app.UpdateState is UpdateStage.Loading ? app.UpdateButton : Words.UpdateShort;
        b.AccessibleName = Words.UpdateTo(app.Offer.Version);
        hints.SetToolTip(b, app.UpdateState is UpdateStage.Offered ? Words.UpdateTo(app.Offer.Version) : app.UpdateLine);
        b.Invalidate();
    }
    internal void Note(string text) { homeNote = text; homeNoteWarn = false; if (Page == 0) RefreshPage(); }
    #if VERIFY_UI
    internal IEnumerable<Control> TestBar => nav!.Controls.Cast<Control>();
    internal ActionButton? TestUpdate => updateButton;
    internal ActionButton? TestUpdateRow => updateRow;
    #endif
}
