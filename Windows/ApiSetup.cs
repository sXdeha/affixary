using static Lens.Theme;
namespace Lens;

internal sealed partial class Session
{
    internal static Task<ModelList> Catalog(Provider provider, string key, CancellationToken token) =>
        provider.ListModels(client.Value, key, token);
}

// This form only fetches a catalogue on an explicit click. It cannot submit a generation.
internal sealed class ApiSetup : Form
{
    readonly Provider provider;
    readonly string priorKey, priorModel;
    readonly Func<Provider, string, CancellationToken, Task<ModelList>> list;
    CancellationTokenSource? loading;
    string[] models = [];
    string entered = "", listedKey = "";
    internal string Key = "", Model = "";
    Sheet? sheet;

    internal ApiSetup(Provider service, string key, string model, Func<Provider, string, CancellationToken, Task<ModelList>>? catalog = null)
    {
        provider = service; priorKey = key; priorModel = model; list = catalog ?? Session.Catalog;
        Text = "Affixary  ·  " + provider.Label; BackColor = Black; ForeColor = White;
        StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        AutoScroll = true; KeyPreview = true;
        DarkScroll(this);
        Load += (_, _) => { Dark(this); LayoutView(); };
        DpiChanged += (_, _) => BeginInvoke(LayoutView);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { loading?.Cancel(); loading = null; }
        base.Dispose(disposing);
    }

    internal void LayoutView()
    {
        loading?.Cancel(); loading = null;
        var s = new Sheet(DeviceDpi, Black) { W = 532 };
        int D(int n) => s.Px(n);
        var limit = Screen.FromControl(this).WorkingArea;
        sheet?.Dispose(); sheet = s;
        s.Headline(266, 0, 532, 26, (provider.Label + " API", false));
        // What it costs and what happens to the text is always readable to the end, in both languages.
        int y = s.CenterText(Words.ApiCost(provider.Id) + Words.SendsAfterSaving, 266, 44, 532, 13, Soft) + 12;
        ClientSize = new(Math.Min(D(588), limit.Width - D(32)), Math.Min(D(y + 328), limit.Height - D(76)));
        s.Bounds = new(D(24), D(18), D(532), D(y + 294)); Controls.Add(s);
        Backdrop.Behind(this, s, 60);

        var note = s.Add(new Label
        {
            Text = Words.ModelsHelp + (provider.Id == "google" ? "\n" + Words.DecisionAdvice : ""), ForeColor = Muted, BackColor = Color.Transparent, UseMnemonic = false,
            Font = s.FontAt(12)
        }, -3, y + 186, 538, 42);

        void GoTo(string link)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { note.Text = Words.OpenFailed; }
        }
        s.Button(Words.GetKey, 0, y, 192, () => GoTo(provider.KeysUrl), "", 28);
        s.Button(Words.Prices, 200, y, 174, () => GoTo(provider.PriceUrl), "", 28);

        var field = s.Field(priorKey == "" ? Words.ApiKey : Words.KeyPresent, "", 0, y + 46, 356, 1024, false, true);
        field.UseSystemPasswordChar = true; field.Text = entered;
        string Secret() => entered == "" ? priorKey : entered;
        var fetch = s.Button(Words.LoadModels, 366, y + 68, 166, () => { }, "", 30);

        s.FieldName(Words.ChooseModel, 0, y + 116, 520);
        var pick = s.Add(new ChoiceList(Words.ChooseModel) { Font = s.FontAt(13, false, true) }, 0, y + 138, 532, 30);

        var use = s.Button(Words.ConfirmModel, 339, y + 250, 193, () =>
        {
            if (pick.SelectedItem is not string name || listedKey != Secret()) return;
            Key = listedKey; Model = name; DialogResult = DialogResult.OK;
        }, "primary", 38);
        s.Button(Words.Back, 0, y + 250, 94, Close, "", 38);

        pick.SelectedIndexChanged += (_, _) => use.Enabled = pick.SelectedIndex >= 0 && listedKey == Secret();
        void Choices()
        {
            // A first setup starts on the suggested model. A saved choice stays.
            pick.Options(models, models.Length == 1 ? 0 : Array.IndexOf(models, priorModel == "" && provider.Id == "google" ? DecisionModel.Id : priorModel));
            if (!pick.Enabled) return;
            note.Text = Words.CatalogReady; note.ForeColor = Mint;
        }
        Choices();
        field.TextChanged += (_, _) =>
        {
            entered = field.Text.Trim(); listedKey = ""; models = []; Choices();
            note.Text = Words.ModelsHelp; note.ForeColor = Muted;
        };
        fetch.Click += async (_, _) =>
        {
            if (loading != null) return;
            var secret = Secret();
            if (!Provider.KeyOk(secret)) { note.ForeColor = Warn; note.Text = Words.CheckKey; return; }
            using var job = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            loading = job; fetch.Enabled = field.Enabled = false; models = []; Choices();
            note.Text = Words.LoadingModels; note.ForeColor = Warn;
            ModelList result;
            try { result = await list(provider, secret, job.Token); }
            catch (Exception) { result = new(ApiError.Uncertain, []); }
            if (loading != job || IsDisposed || s.IsDisposed) return;
            loading = null; field.Enabled = fetch.Enabled = true;
            if (result.Error != ApiError.None)
            {
                note.ForeColor = Warn;
                note.Text = result.Error switch
                {
                    ApiError.Key => Words.CheckKey, ApiError.Limit or ApiError.Access => Words.ApiFailure(result.Error),
                    ApiError.Format or ApiError.Configuration => Words.CatalogUnavailable, _ => Words.CatalogOffline
                };
                return;
            }
            listedKey = secret; models = result.Names; Choices();
            pick.Focus();
        };
        ActiveControl = field;
    }
}
