using static Lens.Theme;
namespace Lens;

internal sealed partial class Home : Form
{
    readonly Session app;
    State S => app.S;
    Profile P => app.P;
    Sheet nav = null!, body = null!;
    PageHost host = null!;
    TransitionStage? stage;
    GearDock dock = null!;
    internal Backdrop Light { get; } = new();
    int W => body.W;
    #if VERIFY_UI
    internal int TestDpi;
    internal bool TestFail;
    internal Sheet TestBody => body;
    internal Sheet TestNav => nav;
    internal string TestNote => settingsNote;
    // Types a model and a key into the settings and presses the button below them.
    internal void TestKey(string model, string key)
    {
        Everything.OfType<ActionButton>().Single(b => b.Text == Words.SettingsCatAi || b.AccessibleName == Words.SettingsCatAi).Exercise();
        var boxes = body.Controls.OfType<TextBox>().ToArray();
        boxes.Single(b => b.AccessibleName == Words.ModelId).Text = model;
        boxes.Single(b => b.AccessibleName == Words.ApiKey).Text = key;
        body.Controls.OfType<ActionButton>().Single(b => b.Kind == "primary").Exercise();
    }
    internal void TestSize(int w, int h) { _ = Handle; ready = false; MinimumSize = Size.Empty; ClientSize = new Size(Plain(w), Plain(h)); }
    internal void TestOpen(int page) { _ = Handle; ready = true; Go(page); }
    int BaseDpi => TestDpi > 0 ? TestDpi : DeviceDpi;
    #else
    int BaseDpi => DeviceDpi;
    #endif
    // Compact view draws every page at nine tenths. The smallest text stays at 11 pixels on a normal display.
    // Text and spacing grow and shrink with the window, see WindowPull.cs.
    int UiDpi => DpiFor(Extent);
    int PlainDpi => Compact ? (int)Math.Round(BaseDpi * .9) : BaseDpi;
    internal bool Compact => S.CompactView;
    int D(int n) => (int)Math.Round(n * UiDpi / 96d);
    int Logical(int px) => (int)Math.Round(px * 96d / UiDpi);
    internal int Page { get; private set; }
    bool ready;
    int NavHeight => Compact ? 44 : 62;
    int LayoutWidth => WidthFor(Extent);
    int draft = -1;
    string? expanded;

    int lastPage = -1;
    string? lastItemSig;
    bool navFromKeyboard;
    StageTransitionKind? pendingStageKind;
    int pendingStageDir = 1;
    float[]? lastResRatios;
    int[]? lastResValues;
    Color[]? lastResInks;
    Guid lastResProfile;
    int lastResPage = -1;
    Rectangle? pendingReveal;
    float pendingRevealMs = Obsidian.DurNavMs;
    readonly Hint hints = new();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Push fresh embedded icons directly to Win32 so the Windows Taskbar never shows a stale cached icon.
        SendMessage(Handle, 0x0080, (IntPtr)1, app.Logo.Handle);      // WM_SETICON ICON_BIG
        SendMessage(Handle, 0x0080, IntPtr.Zero, app.TrayIcon.Handle); // WM_SETICON ICON_SMALL
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { StopSampling(); StopGlide(); StopArrival(); prepared?.Dispose(); pause?.Dispose(); stone?.Dispose(); EndMorph(); ready = false; hints.Dispose(); Compositor.Forget(); }
        base.Dispose(disposing);
        if (disposing) { Light.Dispose(); strip?.Dispose(); lit?.Dispose(); lit = null; }
    }

    internal Home(Session session, int start)
    {
        app = session; Page = start; Text = "Affixary"; Icon = app.Logo; AutoScaleMode = AutoScaleMode.None;
        BackColor = Black; ForeColor = White; StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        Font = app.Fonts.Get(13, false, false) ?? SystemFonts.MessageBoxFont;
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        FitWindow(work);
        KeyPreview = true;
        dock = new GearDock { Visible = false, Open = OpenSlot, Behind = BehindDock, Waits = () => stage?.Waiting == true, Rising = KeepStrip, Pressing = Prepare, Turn = m => { if (host is { IsHandleCreated: true }) SendMessageW(host.Handle, m.Msg, m.WParam, m.LParam); } };
        Controls.Add(dock);
        VisibleChanged += (_, _) => SyncSampler();
        SizeChanged += (_, _) => SyncSampler();
        KeyDown += (_, e) =>
        {
            if (ActiveControl is not TextBox && e.Control && !e.Alt && e.KeyCode is Keys.F or Keys.K)
            {
                e.SuppressKeyPress = true;
                SearchHistory();
                return;
            }
            if (ActiveControl is not TextBox && e.Control && !e.Alt)
            {
                int page = e.KeyCode switch { Keys.Oemcomma => 4, Keys.D3 => 8, Keys.H => 8, Keys.L => 9, Keys.D => 10, Keys.D1 => 0, Keys.D2 => 7, _ => -1 };
                if (page >= 0) { e.SuppressKeyPress = true; Go(page, fromKeyboard: true); return; }
            }
            if (Page == 0 && S.ChatMode && e.Alt && e.KeyCode is Keys.Left or Keys.Right && app.Replies.Count > 1)
            {
                e.SuppressKeyPress = true; int count = app.Replies.Count;
                chatTab = 0; replyIndex = (replyIndex + (e.KeyCode == Keys.Left ? -1 : 1) + count) % count;
                navFromKeyboard = true; RefreshPage(); return;
            }
            if (e.KeyCode == Keys.Escape && ActiveControl is not TextBox)
            {
                if (Page != Section(Page)) Go(Section(Page), fromKeyboard: true); else Close(); e.Handled = true;
            }
        };
        Shown += (_, _) =>
        {
            Dark(this);
            Warmup.Start();
            var area = Screen.FromControl(this).WorkingArea;
            FitWindow(area);
            Haste.For(Haste.Moment); CenterToScreen(); ready = true; RefreshPage();
        };
        ResizeEnd += (_, _) => { holding = false; Land(); if (flight == null && WindowState == FormWindowState.Normal) resting = Bounds; ResizeContent(true); };
        bool minimized = false;
        SizeChanged += (_, _) =>
        {
            if (!ready) return;
            if (holding && Visible && WindowState == FormWindowState.Normal && lastWindowState == WindowState && flight == null) { resting = Bounds; Pull(); return; }
            if (flight != null) return;
            EndMorph();
            if (WindowState == FormWindowState.Minimized) { minimized = true; return; }
            if (minimized && (Page == 0 || missed)) { minimized = false; if (Page == 0) RefreshPage(); else Rebuild(); return; }
            bool jumped = WindowState != lastWindowState; lastWindowState = WindowState;
            if (WindowState == FormWindowState.Normal) resting = Bounds; else if (jumped) resting = RestoreBounds;
            minimized = false;
            if (jumped && Visible) { Settled(); return; }
            ResizeContent(jumped);
        };
        DpiChanged += (_, _) => { if (ready) BeginInvoke(() => { FitWindow(Screen.FromControl(this).WorkingArea, minimumOnly: true); Rebuild(); }); };
    }

    FormWindowState lastWindowState;
    Size fullSize;
    int lastDpi;
    void FitWindow(Rectangle area, bool minimumOnly = false, Size? size = null)
    {
        MinimumSize = Smallest(area);
        if (minimumOnly) return;
        ClientSize = Fitting(area, size);
    }
    int Plain(int n) => (int)Math.Round(n * PlainDpi / 96d);
    Size Smallest(Rectangle area) => new(Math.Min(Plain(Compact ? 660 : 800), area.Width), Math.Min(Plain(Compact ? 430 : 520), area.Height));
    Size Fitting(Rectangle area, Size? size)
    {
        var wanted = size ?? new Size(Plain(Compact ? 700 : 928), Plain(Compact ? 540 : 624));
        int Edge(int n) => (int)Math.Round(n * BaseDpi / 96d);
        return new Size(Math.Min(wanted.Width, area.Width - Edge(40)), Math.Min(wanted.Height, area.Height - Edge(68)));
    }


    #if VERIFY_UI
    internal void TestOfferNavigation(Action<bool, string> check)
    {
        _ = Handle; ready = true; SelectChatTab(0); Go(0);
        var offers = body.Controls.OfType<ActionButton>().Where(b => b.Kind.StartsWith("offer")).ToArray();
        check(offers.Length == 3 && offers[0].Kind == "offerOn", "ranked vendor list selects first offer");
        offers[1].Exercise();
        check(replyIndex == 1 && body.Controls.OfType<ActionButton>().Single(b => b.Kind == "offerOn").Text == "Soul Stinger" &&
            app.ItemForDisplay(app.Replies[replyIndex])?.Name == "Soul Stinger" && P.Gear.Count == 0, "selecting offer changes detail without equipping");
        SelectChatTab(0); ready = false;
    }

    internal void TestControls(Action<bool, string> check)
    {
        _ = Handle; ready = true; Go(0);
        ActionButton Find(string label) => Everything.OfType<ActionButton>().Concat(nav.Controls.OfType<ActionButton>()).Single(b => b.AccessibleName == label);
        check(Find(Words.TurnOnSending).Enabled && !QueueSelected && !Everything.OfType<ActionButton>().Any(b => b.Kind.StartsWith("seg")), "empty state offers the one missing step with no inactive tabs");
        var previousNav = nav;
        check(!body.Controls.OfType<ActionButton>().Any(b => b.AccessibleName == Words.MoreActions), "nothing hides in a menu on the empty page");
        Find(Words.CompareVendor(false)).Exercise(); RefreshPage();
        check(previousNav == nav && !nav.IsDisposed, "same page reuses live navigation");
        check(app.VendorMode && Find(Words.CompareVendor(true)).Kind == "on", "vendor selection retained");
        Find(Words.CompareVendor(true)).Exercise(); RefreshPage();
        Find("Oto. gönder kapalı").Exercise(); RefreshPage();
        check(app.AutoAsk && Find("Oto. gönder açık").Kind == "toggleOn", "Auto Ask accessible switch follows session");
        check(!QueueSelected && !body.Controls.OfType<ActionButton>().Any(b=>b.Text==Words.Queue+"0"),"idle queue hidden on Home");
        SelectChatTab(3); RefreshPage();
        check(QueueSelected && Find("Son yanıt").Enabled, "empty queue selection");
        Find("Son yanıt").Exercise();
        check(!QueueSelected && Find("Panodan incele").Enabled, "empty queue returns to inspection");
        Find("Oto. gönder açık").Exercise(); RefreshPage();
        check(!app.AutoAsk && !app.VendorMode, "switching back to manual");
        nav.Controls.OfType<ActionButton>().Single(b => b.Text == Words.History2).Exercise(); check(Page == 8, "history action");
        WhoActions()[^1].Run(); check(Page == 3, "the character name opens the profile");
        check(!dock.Wanted && host.Bottom == ClientSize.Height, "a form keeps the whole height, the dock steps aside");
        Go(7); check(dock.Wanted && host.Bottom < ClientSize.Height, "Build carries the dock");
        nav.Controls.OfType<ActionButton>().Single(b => b.Text == Words.HomeTitle).Exercise();
        check(Page == 0, "top navigation returns to Home");
        check(nav == previousNav && nav.Controls.OfType<ActionButton>().Single(b => b.Kind == "navOn").Text == Words.HomeTitle,
            "section changes reuse navigation and restore the active destination");
        check(nav.Controls.OfType<ActionButton>().Count(b => b.Kind.StartsWith("nav")) == 3 && Section(5) == 7 && Section(9) == 8 && Section(10) == 4, "three primary destinations and contextual tools");
        nav.Controls.OfType<ActionButton>().Single(b => b.AccessibleName == Words.Settings).Exercise();
        check(Page == 4 && SettingsCategory == 0 && !body.Controls.OfType<ActionButton>().Any(b => b.Text == Words.OpenDiagnostics) &&
            Everything.OfType<ActionButton>().Count(b => b.Kind.StartsWith("seg") && b.Parent == rail) == 6 && Find(Words.SettingsCatSystem).Enabled &&
            Find(Words.SettingsCatGeneral).Kind == "segOn" &&
            !body.Controls.OfType<ActionButton>().Any(b => b.Text == Words.Advanced),
            "gear opens General category with six tabs in one bar and no legacy Advanced tab");
        Find(Words.SettingsCatOverlay).Exercise();
        check(SettingsCategory == 2 && body.Controls.OfType<CrossfadePreviewBox>().Single().TestWide > 100 && !body.Controls.OfType<ObsidianCheck>().Any() &&
            body.Controls.OfType<ObsidianSwitch>().Any(s => s.AccessibleName == Words.Display),
            "Overlay tab shows the compact preview and switches");
        bool original = S.ShowOverlay;
        body.Controls.OfType<ObsidianSwitch>().Single(s => s.AccessibleName == Words.Display).Checked = !original;
        check(S.ShowOverlay != original, "non-sensitive toggle switch auto-saves immediately");
        body.Controls.OfType<ObsidianSwitch>().Single(s => s.AccessibleName == Words.Display).Checked = original;
        check(S.ShowOverlay == original, "restoring toggle switch auto-saves back cleanly");
        Find(Words.SettingsCatAi).Exercise();
        string originalModel = app.Model;
        check(SettingsCategory == 1 && S.UseApi && body.Controls.OfType<TextBox>().Any(t => t.AccessibleName == Words.ModelId) &&
            !Find(Words.SaveAndApply).Enabled,
            "AI category shows unified API fields and disables confirmation before edits");
        body.Controls.OfType<TextBox>().Single(t => t.AccessibleName == Words.ModelId).Text = "draft-model-unsaved";
        check(HasPendingApiDraft && Find(Words.SaveAndApply).Enabled && app.Model == originalModel,
            "sensitive API edits require explicit confirmation instead of auto-saving");
        // The same as when the window is shown, whatever display the pointer rests on.
        FitWindow(Screen.FromControl(this).WorkingArea); RefreshPage();
        body.Controls.OfType<TextBox>().Single(t => t.AccessibleName == Words.ModelId).Text = "draft-model-unsaved";
        var form = body; int wide = ClientSize.Width;
        nav.Controls.OfType<ActionButton>().Single(b => b.Kind == "brand").Exercise();
        check(Compact && form != body && HasPendingApiDraft && ClientSize.Width < wide && body.ScaleDpi < form.ScaleDpi &&
            body.Controls.OfType<TextBox>().Single(t => t.AccessibleName == Words.ModelId).Text == "draft-model-unsaved",
            "the logo makes the whole window compact and keeps the pending API draft");
        nav.Controls.OfType<ActionButton>().Single(b => b.Kind == "brand").Exercise();
        check(!Compact && ClientSize.Width == wide && HasPendingApiDraft, "pressing the logo again restores the earlier size");
        Find(Words.SettingsCatGeneral).Exercise();
        Find(Words.SettingsCatSystem).Exercise();
        check(SettingsCategory == 5 && Find(Words.OpenDiagnostics).Enabled && HasPendingApiDraft,
            "switching categories to System exposes diagnostics while keeping pending API draft");
        Find(Words.SettingsCatAi).Exercise();
        check(body.Controls.OfType<TextBox>().Single(t => t.AccessibleName == Words.ModelId).Text == "draft-model-unsaved",
            "unsaved sensitive model edit restored across categories");
        Find(Words.ManualTransfer).Exercise();
        check(!S.UseApi && S.ChatMode && !app.AutoAsk && !body.Controls.OfType<TextBox>().Any(t => t.AccessibleName == Words.ApiKey),
            "manual transfer hides API fields and never enables Auto Ask");
        Find(Words.StatsMode).Exercise();
        check(!S.ChatMode && !app.AutoAsk && !body.Controls.OfType<ActionButton>().Any(b => b.Text == "Gemini"),
            "stats-only mode hides irrelevant provider and API options");
        Find("API").Exercise();
        check(S.ChatMode && S.UseApi && !app.AutoAsk && body.Controls.OfType<TextBox>().Any(t => t.AccessibleName == Words.ApiKey),
            "switching back to configured API keeps Auto Ask off");
        body.Controls.OfType<TextBox>().Single(t => t.AccessibleName == Words.ModelId).Text = "discard-me";
        Go(0);
        check(!HasPendingApiDraft && app.Model == originalModel && S.ShowOverlay == original && !app.AutoAsk,
            "leaving settings without confirmation discards only unsaved API draft");
        app.Replies.AddRange(Session.DemoCards());
        app.AnswerText = "Preview"; SelectChatTab(0); RefreshPage();
        Find("›").Exercise(); check(replyIndex == 1 && HomeActions().Any(a => a.Title == Words.CopyAll), "next item and full batch copy");
        Find("‹").Exercise(); check(replyIndex == 0, "previous item");
        app.Replies.Clear(); app.AnswerText = "";
        ready = false;
    }
    #if VERIFY_UI
    // Checks the laid out page before the preview releases it.
    internal Action<Sheet, int>? PageCheck;
    #endif
    internal void Preview(string path, int width, int height, int page, int tab)
    {
        _ = Handle;
        ready = false;
        ClientSize = new Size(Plain(width), Plain(height));
        ready = true;
        SelectChatTab(tab); Go(page);
        if (page == 8 && tab == 1) { showChanges = true; RefreshPage(); }
        if (page == 4 && settingsCategory != Math.Clamp(tab, 0, 5)) { settingsCategory = Math.Clamp(tab, 0, 5); RefreshPage(); }
        #if VERIFY_UI
        PageCheck?.Invoke(body, host.Height); PageCheck = null;
        #endif
        using var image = new Bitmap(ClientSize.Width, ClientSize.Height);
        using (var canvas = Graphics.FromImage(image)) Light.Paint(canvas, Point.Empty);
        var origin = new Point(host.Left + body.Left, host.Top + body.Top);
        Controls.Remove(nav); host.Controls.Remove(body);
        nav.Light = body.Light = Light; nav.Origin = nav.Location; body.Origin = origin;
        nav.CreateControl(); body.CreateControl();
        nav.DrawToBitmap(image, nav.Bounds);
        body.DrawToBitmap(image, new Rectangle(origin, body.Size));
        using (var canvas = Graphics.FromImage(image))
        {
            var room = host.Bounds; canvas.TranslateTransform(room.X, room.Y);
            PageEdge.Paint(canvas, Light, new(0, 0, room.Width, room.Height), room.Location, room.Height, origin.Y + body.Height - room.Bottom, UiDpi);
        }
        if (rail is { } bar) { Controls.Remove(bar); bar.Light = Light; bar.Origin = bar.Location; bar.CreateControl(); bar.DrawToBitmap(image, bar.Bounds); }
        DrawDock(image, false);
        using (var canvas = Graphics.FromImage(image)) foreach (var b in corner) b.Stand(canvas);
        nav.Dispose(); body.Dispose(); ready = false;
        if (path != "") image.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    // The dock at rest covers only its bar. With tall it also shows grown tiles and the name above them.
    internal void DrawDock(Bitmap target, bool tall)
    {
        if (!dock.Wanted) return;
        using var shot = new Bitmap(dock.Width, dock.Height);
        using (var g = Graphics.FromImage(shot))
        {
            Light.Paint(g, dock.Location);
            if (tall) g.DrawImage(target, new Rectangle(0, 0, dock.Width, host.Bottom - dock.Top), new Rectangle(dock.Left, dock.Top, dock.Width, host.Bottom - dock.Top), GraphicsUnit.Pixel);
            dock.DrawTiles(g);
        }
        int top = tall ? 0 : host.Bottom - dock.Top;
        using var to = Graphics.FromImage(target);
        to.DrawImage(shot, new Rectangle(dock.Left, dock.Top + top, dock.Width, dock.Height - top), new Rectangle(0, top, dock.Width, dock.Height - top), GraphicsUnit.Pixel);
    }
    internal GearDock TestDock => dock;
    internal Sheet? TestRail => rail;
    internal void TestSlot(string slot) => EquipSlot = slot;
    internal TransitionStage TestStage => Stage();
    internal void TestStep(int n) { pendingStageKind = StageTransitionKind.ItemTurn; pendingStageDir = Math.Sign(n); replyIndex += n; RefreshPage(); }
    internal WindowMorph? TestMorph => morph;
    internal Flight? TestFlight => flight;
    internal bool TestArrived => morph == null && flight == null;
    internal Size TestExtent => Extent;
    internal void TestGlide(int y) => GlideTo(y);
    internal void TestPressSwitch() => askToggle!.TestPress();
    internal ActionButton TestSwitch => askToggle!;

    // Types into both parts of the profile form around a show and hide, then saves with the optional part closed.
    internal bool ExerciseDetails()
    {
        _ = Handle; ready = true; profileMore = false; Go(3);
        TextBox Box(string text) => body.Controls.OfType<TextBox>().Single(b => b.Text == text);
        void Toggle() => body.Controls.OfType<ActionButton>().Single(b => b.AccessibleName == Words.ProfileMore(profileMore)).Exercise();
        int few = body.Controls.OfType<TextBox>().Count();
        string notes = P.Notes; int mana = P.Totals["Mana"];
        Box(P.Plan).Text = "Typed goal";
        Toggle();
        int all = body.Controls.OfType<TextBox>().Count();
        bool kept = Box("Typed goal") != null && Box(notes) != null;
        Box(mana.ToString()).Text = (mana + 11).ToString();
        Toggle();
        kept &= body.Controls.OfType<TextBox>().Count() == few && Box("Typed goal") != null;
        body.Controls.OfType<ActionButton>().First(b => b.AccessibleName == Words.SaveProfile).Exercise();
        ready = false;
        return kept && few == 12 && all == 23 && P.Plan == "Typed goal" && P.Totals["Mana"] == mana + 11 && P.Notes == notes && notes != "";
    }
    internal void PreviewProfile(bool open) => profileMore = open;

    // Edits the build goal in the real profile form, saves it and returns the scoring shown before saving.
    internal string ExerciseGoal(string text)
    {
        _ = Handle; ready = true; Go(3);
        body.Controls.OfType<TextBox>().Single(b => b.Text == P.Plan).Text = text;
        string label = Words.PlanKind + "   ";
        string shown = body.Controls.OfType<ActionButton>().Single(b => b.AccessibleName?.StartsWith(label) == true).AccessibleName![label.Length..];
        body.Controls.OfType<ActionButton>().First(b => b.AccessibleName == Words.SaveProfile).Exercise();
        ready = false;
        return shown;
    }

    internal void CaptureMotionSuite(string folder, Action<bool, string> check)
    {
        bool? prevOverride = ActionButton.MotionOverride;
        try
        {
            ActionButton.MotionOverride = true;
            _ = Handle; ready = false;
            ClientSize = new Size(Plain(928), Plain(624));
            ready = true;

            // 1. Keyboard shortcut navigation must bypass motion
            Go(0, fromKeyboard: false);
            Go(5, fromKeyboard: true);
            check(!navFromKeyboard && lastResPage == 5, "keyboard shortcut opens Build cleanly without lingering motion flag");

            // 2. Capture real WinForms Build Resistance bar staggered sweep frames (0..285ms)
            var savedTotals = new Dictionary<string, int>(P.Totals);
            P.Totals["Fire res"] = 17; P.Totals["Cold res"] = 77; P.Totals["Lightning res"] = 75; P.Totals["Chaos res"] = 60;
            try
            {
                lastResRatios = null; lastResPage = -1;
                Go(0, fromKeyboard: false);
                Go(5, fromKeyboard: false);
                float[] resTimes = [0f, 45f, 95f, 150f, 215f, 285f];
                var origin = new Point(host.Left + body.Left, host.Top + body.Top);
                Controls.Remove(nav); host.Controls.Remove(body);
                nav.Light = body.Light = Light; body.Origin = origin;
                nav.CreateControl(); body.CreateControl();
                for (int i = 0; i < resTimes.Length; i++)
                {
                    body.SampleMotionAt(resTimes[i], 285f);
                    using var full = new Bitmap(ClientSize.Width, ClientSize.Height);
                    using (var g = Graphics.FromImage(full)) g.Clear(Black);
                    nav.DrawToBitmap(full, nav.Bounds);
                    body.DrawToBitmap(full, new Rectangle(origin, body.Size));
                    var cropRect = new Rectangle(D(400), D(164), Math.Min(D(496), full.Width - D(400)), Math.Min(D(176), full.Height - D(164)));
                    using var crop = full.Clone(cropRect, full.PixelFormat);
                    crop.Save(Path.Combine(folder, $"motion-res-{i}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            finally
            {
                P.Totals.Clear();
                foreach (var kv in savedTotals) P.Totals[kv.Key] = kv.Value;
            }

            nav.Dispose(); body.Dispose(); ready = false;
        }
        finally { ActionButton.MotionOverride = prevOverride; }
    }

    internal void ExerciseSettingsFlow(Action<Action, int> step)
    {
        ActionButton? FindBtn(string text) => Everything.OfType<ActionButton>().FirstOrDefault(b => b.Text == text || b.AccessibleName == text);
        ObsidianSwitch? FindSw(string name) => body.Controls.OfType<ObsidianSwitch>().FirstOrDefault(s => s.AccessibleName == name);
        // 1. Switch General -> AI -> Overlay (sliding underline + directional content crossfade)
        step(() => FindBtn(Words.SettingsCatAi)?.Exercise(), 380);
        step(() => FindBtn(Words.SettingsCatOverlay)?.Exercise(), 380);
        // 2. Toggle switches LIVE without destroying page (60fps thumb glide!)
        step(() => { var sw = FindSw(Words.Display); if (sw != null) sw.Checked = !sw.Checked; }, 340);
        step(() => { var sw = FindSw(Words.Display); if (sw != null) sw.Checked = !sw.Checked; }, 340);
        step(() => { var sw = FindSw(Words.Chime); if (sw != null) sw.Checked = !sw.Checked; }, 340);
        // 3. Switch %100 -> %130 -> %85 -> %100 (in-place CrossfadePreviewBox inside fixed mat!)
        step(() => FindBtn(Words.Percent(130))?.Exercise(), 360);
        step(() => FindBtn(Words.Percent(85))?.Exercise(), 360);
        step(() => FindBtn(Words.Percent(100))?.Exercise(), 360);
        // 4. Switch to Game Integration & toggle switch live
        step(() => FindBtn(Words.SettingsCatGame)?.Exercise(), 380);
        step(() => { var sw = FindSw(Words.TitlePreferGold); if (sw != null) sw.Checked = !sw.Checked; }, 340);
    }

    internal void ExerciseOfferFlow(Action<Action, int> step)
    {
        ActionButton[] Offers() => body.Controls.OfType<ActionButton>().Where(b => b.Kind.StartsWith("offer")).ToArray();
        step(() => { var o = Offers(); if (o.Length > 1) o[1].Exercise(); }, 420);
        step(() => { var o = Offers(); if (o.Length > 2) o[2].Exercise(); }, 420);
        step(() => { var o = Offers(); if (o.Length > 0) o[0].Exercise(); }, 420);
    }

    internal void RenderLiveFrame(Bitmap target)
    {
        using var g = Graphics.FromImage(target);
        g.Clear(Black);
        void PaintChild(Control? c)
        {
            if (c == null || c.IsDisposed || !c.Visible || c.Width <= 0 || c.Height <= 0) return;
            using var snap = new Bitmap(c.Width, c.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            c.DrawToBitmap(snap, new Rectangle(0, 0, c.Width, c.Height));
            g.DrawImageUnscaled(snap, c.Left, c.Top);
        }
        // True Windows DWM screen Z-order: host underneath, nav header, then active TransitionStage on top
        PaintChild(host);
        PaintChild(rail);
        PaintChild(nav);
        PaintChild(stage);
        DrawDock(target, true);
    }
    #endif

    void ResizeContent(bool settled = false)
    {
        if (Disposing || IsDisposed) return;
        if (!ready || host == null) return;
        if (laid == Extent && navState.Dpi == UiDpi && navState.Compact == Compact && host.Bounds == HostBounds()) return;
        // Nothing of the old layout stays: a page that is only pushed aside keeps marks where its parts have been.
        if (!settled) navFromKeyboard = true;
        Rebuild();
        host.Invalidate(true); Invalidate(false);
    }

    internal void Go(int page, bool fromKeyboard = false, bool changes = false)
    {
        navFromKeyboard = fromKeyboard;
        if (page != 8 || page != Page) { historyPage = 0; showChanges = changes; historyQuery = ""; if (page is not (8 or 9)) vendorOnly = false; }
        if (page != 4 || Page != 4) { settingsCategory = wanted; settingsMore = false; apiDraft = null; settingsNote = ""; settingsWarn = false; }
        if (page != 5) lastResPage = -1;
        wanted = 0; draft = -1; expanded = null; Page = page; RefreshPage();
    }
    // The category that is open when the settings are reached from somewhere else.
    int wanted;
    void Switch(int index) => app.SwitchProfile(index);
    readonly record struct NavKey(int Width, int Dpi, bool English, bool Compact, string Accent, string Who, string Meta, bool Pending, bool Switch, string Update);
    NavKey navState;
    int navSection = -1;
    bool navAuto;
    int settingsCategory;
    internal static int Section(int page) => page switch { 1 or 3 or 5 or 7 or 12 or 13 => 7, 8 or 9 => 8, 4 or 10 or 11 => 4, _ => 0 };

    // The slots of the active set, in the order they lie on the dock.
    bool DockPage => Page is 0 or 1 or 2 or 5 or 7 or 12 or 13;
    // A short window gets a smaller dock, so the page keeps most of the height.
    float DockScale => DockFor(Extent);
    int DockSpace => DockPage ? (int)Math.Ceiling(GearDock.Reserve * DockScale) : 0;
    // Where the margin is narrower than the scroll bar, the page moves aside for it.
    int Beside(int left) => body.Height + D(Compact ? 10 : 20) <= HostBounds().Height + RailSpace ? left : Math.Max(0, Math.Min(left, Extent.Width - SystemInformation.VerticalScrollBarWidth - body.Width));
    Rectangle HostBounds() => new(0, D(NavHeight) + RailSpace, Extent.Width, Math.Max(1, Extent.Height - D(NavHeight) - RailSpace - DockSpace));
    string dockSlot = "";
    Color? dockInk;

    void PlaceDock(bool instant)
    {
        float scale = DockScale;
        int high = (int)Math.Ceiling(GearDock.FullHeight * scale);
        var at = new Rectangle(0, Extent.Height - high, Extent.Width, high);
        if (dock.Bounds != at) dock.Bounds = at;
        var gear = P.Equipped();
        var tiles = LiveBuild.SlotsFor(P).Select(s => new DockSlot(s, gear.TryGetValue(s, out var i) ? i.Name : "", gear.ContainsKey(s), P.Held.Any(h => h.Slot == s))).ToArray();
        if (DockPage) dock.Visible = true;
        dock.Show(tiles, dockSlot, dockInk ?? Gold, scale, DockPage, instant, P.MemoryId.ToString());
        dock.Judge(Page == 0 && app.Asking ? app.DraftSlot : "");
        dock.BringToFront();
    }
    // What lies behind the dock: the running page change, or the light with the part of the page it grew over.
    Canvas? strip;
    // The same picture the window shows, to the pixel: the page with its scroll bar, cut off where the page ends.
    void KeepStrip(Rectangle over)
    {
        MotionClock.Mark("strip");
        strip?.Dispose(); strip = null;
        if (body == null || body.IsDisposed || !body.IsHandleCreated || over.Height <= 0) return;
        over.Offset(dock.Location);
        strip = TransitionStage.Ground(over, Light);
        strip.Print(body, new(host.Left + body.Left - over.X, host.Top + body.Top - over.Y), laid: true);
        using (var g = Graphics.FromImage(strip.Image))
        {
            PaintScroll(g, over.Location);
            if (host.Bottom < over.Bottom) { g.SetClip(new Rectangle(0, host.Bottom - over.Y, over.Width, over.Bottom - host.Bottom)); Light.Paint(g, over.Location); }
        }
        MotionClock.Mark("strip end");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, IntPtr l);
    void KeepStrip() { if (dock.Raised is Rectangle over) { KeepStrip(over); dock.Touch(); } }
    void PaintScroll(Graphics g, Point origin)
    {
        if (GlassBar.Of(host) is not { Visible: true } glass) return;
        var at = glass.Bounds; at.Offset(-origin.X, -origin.Y);
        var saved = g.Save(); g.SetClip(at); Light.Paint(g, origin); glass.Draw(g, at); g.Restore(saved);
    }
    bool BehindDock(Canvas into, Rectangle part)
    {
        if (stage?.PaintBehind(into, dock.Bounds, part) == true) return true;
        Light.Fill(into, dock.Location, part, true);
        if (host.Glide is { Active: true } glide && dock.Raised != null)
        {
            glide.PaintBehind(into, dock.Location, part);
            using var g = Graphics.FromImage(into.Image); g.SetClip(part); PaintScroll(g, dock.Location);
        }
        else if (strip != null) into.Take(strip, Point.Empty, part);
        return true;
    }

    internal string EquipSlot { get; private set; } = "";
    internal void OpenSlot(string slot)
    {
        if (Page == 1 && slot == EquipSlot) return;
        bool same = Page == 1;
        int from = Array.IndexOf(Slots.All, EquipSlot);
        EquipSlot = slot;
        if (!same) { Go(1); return; }
        expanded = null; navFromKeyboard = false;
        pendingStageKind = StageTransitionKind.PageSlide; pendingStageDir = Array.IndexOf(Slots.All, slot) >= from ? 1 : -1;
        RefreshPage();
    }

    // Violet behind the plans, the color of the verdict behind a verdict, almost nothing behind lists and settings.
    // Everything that stands on the light outside the page: the menu with its buttons and the three of the window.
    // In a large window most of it lies in the dark, and nothing is painted there for a light that does not reach it.
    void Relight()
    {
        void Follow(Control c, Point at)
        {
            if (!Light.Reaches(new(at, c.Size))) return;
            c.Invalidate();
            foreach (Control on in c.Controls) Follow(on, new(at.X + on.Left, at.Y + on.Top));
        }
        if (nav is { IsDisposed: false }) Follow(nav, nav.Location);
        if (rail is { IsDisposed: false }) Follow(rail, rail.Location);
        foreach (var b in corner) Follow(b, b.Location);
    }
    // The line of the menu and its stone run on behind the buttons of the window.
    internal void PaintBar(Graphics g, Control over)
    {
        if (nav is not { IsDisposed: false } bar) return;
        var saved = g.Save(); g.TranslateTransform(bar.Left - over.Left, bar.Top - over.Top);
        bar.PaintUnder(g); g.Restore(saved);
    }
    Point LightCenter => (DockPage || Page == 9) && body is { IsDisposed: false, Globe: { } globe } page ?
        new(host.Left + page.Left + globe.Left + globe.Width / 2, host.Top + page.Top - host.AutoScrollPosition.Y + globe.Top + globe.Height / 2) : new(Extent.Width / 2, D(NavHeight) + (Extent.Height - D(NavHeight)) * 34 / 100);

    internal List<(string Title, Action Run)> WhoActions()
    {
        var list = S.Profiles.Select((p, i) => (p.Name + (i == S.Index ? "   ✓" : ""), (Action)(() => { if (i == S.Index) return; bool form = Page == 3; Switch(i); if (form) Go(7); }))).ToList();
        list.Add((P.PlanPending ? Words.PickGoal : Words.EditProfile, () => Go(3)));
        return list;
    }
    // Reflects the state of the session without touching the page, so typed text stays where it is.
    internal void SyncNavigation() { if (ready && !IsDisposed && nav is { IsDisposed: false }) RefreshNavigation(); }

    void RefreshNavigation()
    {
        int section = Section(Page);
        bool auto = app.AutoAsk && app.Capture.Listening;
        bool offer = S.ChatMode && app.Api && app.Configured;
        string meta = P.PlanPending ? Words.PickGoal : Words.LevelSet(P.EffectiveLevel, P.Set);
        var state = new NavKey(Extent.Width, UiDpi, Words.English, Compact, Obsidian.AccentId, P.Name, meta, P.PlanPending, offer, app.Offer?.Version.ToString() ?? "");
        void State(ActionButton b)
        {
            b.AccessibleName = Words.AutoSendState(app.AutoAsk);
            b.Enabled = app.Capture.Listening;
            hints.SetToolTip(b, app.AutoAsk ? Words.StopAutomaticSending : Words.SwitchHint);
        }
        if (nav is { IsDisposed: false } && navState == state)
        {
            if (askToggle is { IsDisposed: false } && offer)
            {
                askToggle.Kind = app.AutoAsk ? "toggleOn" : "toggle";
                State(askToggle);
                if (auto != navAuto) askToggle.Slide(navAuto);
                askToggle.Invalidate();
            }
            navAuto = auto;
            if (navSection == section) return;
            foreach (Control control in nav.Controls)
            {
                if (control is not ActionButton b || b.Tag is not int id) continue;
                bool selected = id == section;
                b.Pass(selected);
                b.Invalidate();
            }
            navSection = section;
            stone?.To(section);
            return;
        }
        if (nav != null && !nav.IsDisposed)
        {
            foreach (Control control in nav.Controls) hints.SetToolTip(control, null);
            nav.Dispose();
        }
        navState = state; navSection = section; navAuto = auto;
        int w = Logical(Extent.Width), h = NavHeight;
        int left = (w - LayoutWidth) / 2;
        nav = new Sheet(UiDpi, Black, app.Fonts) { W = w, Bounds = new(0, 0, Extent.Width, D(h)), Bar = Framed, TabIndex = 0 };
        // A thin line of gold closes the bar.
        float mid = Extent.Width / 2f, reach = Math.Min(Extent.Width * .46f, D(560)), at = D(h) - D(5);
        nav.Behind(g => { Orb.Rule(g, mid - reach, mid + reach, at, UiDpi / 96f, .55f); if (!bareMenu) stone?.Paint(g, at); });
        int logoH = Compact ? 32 : 38;
        var logo = nav.Button("", left - 7, (h - logoH) / 2, logoH, () =>
        {
            // The bar is rebuilt, so the logo finishes its own click first.
            if (IsHandleCreated && Visible) BeginInvoke(() => SetCompact(!Compact)); else SetCompact(!Compact);
        }, "brand", logoH);
        logo.AccessibleName = "Affixary";
        logo.AccessibleDescription = Compact ? Words.FocusExpand : Words.FocusCompact;
        hints.SetToolTip(logo, $"Affixary {Updates.Current}  ·  " + logo.AccessibleDescription);

        // Nothing on the bar reaches the line below it.
        int tabW = Compact ? 84 : 92, tabStep = tabW + 6, tabH = Compact ? 30 : 38;
        // Build stands in the middle. The names beside it are of different length and keep the same distance to it.
        var tabFace = nav.FontAt(Compact ? 13 : 14, true);
        int even = Obsidian.Booked ? (int)Math.Round((Orb.TabWide(Words.HomeTitle, tabFace) - Orb.TabWide(Words.History2, tabFace)) / 4 * 96 / UiDpi) : 0;
        int first = w / 2 - tabStep - tabW / 2 - even;
        int whoX = left + logoH - 1, whoH = Compact ? 38 : 44;
        int whoW = Math.Min(Math.Max(nav.Measure(P.Name, 15, true), nav.Measure(meta, 12) + (P.PlanPending ? 0 : ActionButton.RankChip + 12)) + 22, first - whoX - 6);
        var who = nav.Button(P.Name, whoX, (h - whoH) / 2 - (Compact ? 2 : 0), whoW, () => { }, "who", whoH, "", meta);
        who.Font = nav.FontAt(15, true);
        who.OfferColor = P.PlanPending ? Warn : Soft;
        if (!P.PlanPending) who.Rank = (P.EffectiveLevel, "Set " + P.Set);
        who.AccessibleName = P.Name + ", " + meta;
        who.Click += (_, _) => { var list = WhoActions(); Choose(i => list[i].Run(), list.Select(a => a.Title), who); };
        hints.SetToolTip(who, P.Name);

        foreach (var (id, caption, idx, key) in new[] {
            (0, Words.HomeTitle, 0, "Ctrl+1"), (7, "Build", 1, "Ctrl+2"), (8, Words.History2, 2, "Ctrl+H") })
        {
            // What the outer names take from the middle, the place of Build gives, so no two places overlap.
            int give = idx == 1 ? Math.Abs(even) : idx == 2 ? Math.Max(0, -even) : 0, x = first + idx * tabStep + (idx == 1 ? even : 0) + give;
            var button = nav.Button(caption, x, (h - tabH) / 2, tabW - 2 * give, () => Go(id), id == section ? "navOn" : "nav", tabH);
            // Every name has the same weight, only its light tells which page is open. So nothing jumps when the light passes on.
            button.Font = nav.FontAt(Compact ? 13 : 14, true);
            button.Tag = id;
            button.MouseDown += (_, _) => Prepare();
            button.AccessibleDescription = key;
            hints.SetToolTip(button, caption + "   " + key);
        }
        int toolSz = Compact ? 30 : 34, right = Math.Min(w - left + 6, w - CornerRoom) - toolSz;
        var gear = nav.Button("", right, (h - toolSz) / 2, toolSz, () => Go(4), section == 4 ? "toolOn" : "tool", toolSz, Glyph[4]);
        gear.Tag = 4;
        gear.MouseDown += (_, _) => Prepare();
        gear.AccessibleName = Words.Settings; gear.AccessibleDescription = "Ctrl+,";
        hints.SetToolTip(gear, Words.Settings + "   Ctrl+,");
        updateButton = null;
        if (app.Offer != null)
        {
            // Words where they fit, otherwise one icon. The switch for sending keeps its place.
            int full = nav.Measure(Words.UpdateShort, 13, true) + 30;
            bool wide = right - full - 8 - (offer ? 64 : 0) >= first + 2 * tabStep + tabW + 4;
            int size = wide ? full : toolSz;
            right -= size + (wide ? 8 : 2);
            updateButton = nav.Button(wide ? Words.UpdateShort : "", right, (h - (wide ? 30 : toolSz)) / 2, size, app.PressUpdate, "on", wide ? 30 : toolSz, wide ? "" : "\uE896");
            LabelUpdate(updateButton);
        }
        askToggle = null;
        if (offer)
        {
            int want = nav.Measure(Words.AutoSend, 13, true) + 64, room = right - 10 - (first + 2 * tabStep + tabW + 4);
            // In the narrowest window the switch stands alone, its name stays in the hint.
            string label = want <= room ? Words.AutoSend : "";
            int size = label == "" ? 50 : want;
            askToggle = nav.Button(label, right - (Compact ? 6 : 10) - size, (h - 32) / 2, size, PressSwitch, app.AutoAsk ? "toggleOn" : "toggle", 32);
            askToggle.Settled = () => { if (pageWaits && IsHandleCreated && !IsDisposed) BeginInvoke(() => { if (!pageWaits) return; askToggle?.Update(); RefreshPage(); }); };
            State(askToggle);
        }
        Controls.Add(nav);
        PlaceCorner();
        stone ??= new NavStone(this);
        stone.Settle(nav, section);
    }
    NavStone? stone;

    static int SectionOrder(int section) => section switch { 0 => 0, 7 => 1, 8 => 2, 4 => 3, _ => 0 };
    string CurrentHomeItemSig()
    {
        if (Page != 0) return "";
        if (S.ChatMode && chatTab == 0 && app.Replies.Count > 0)
        {
            var r = app.Replies[Math.Clamp(replyIndex, 0, app.Replies.Count - 1)];
            return $"R|{replyIndex}|{r.Name}|{r.Decision}|{r.Slot}";
        }
        if (!S.ChatMode && app.Selected is Result res) return $"L|{res.Next.Name}|{res.Slot}|{res.Verdict}";
        return $"E|{chatTab}|{app.DraftName}|{app.Queue.Count}";
    }

    // Building the page takes as long as several frames. After a press the switch moves first, then the page follows.
    bool pressing, pageWaits;
    void PressSwitch()
    {
        pressing = true;
        try { app.ToggleAsk(); } finally { pressing = false; }
        if (pageWaits && askToggle is not { Sliding: true }) RefreshPage();
    }

    // The middle of the window. Outside of it no page has anything but black.
    Rectangle Moving(int keep = 0)
    {
        int w = Math.Min(Extent.Width, D(1240)), top = D(NavHeight) + keep;
        return new((Extent.Width - w) / 2, top, w, Math.Max(1, Extent.Height - top));
    }
    TransitionStage Stage()
    {
        if (stage is { IsDisposed: false }) return stage;
        stage = new TransitionStage { Above = dock, Rail = () => rail };
        stage.Step = t =>
        {
            if (IsDisposed || Disposing) return;
            if (Light.Blend(t)) Relight();
            // The orb on the page takes the movement over where the stage has left it.
            if (t >= 1 && stage is { IsAnimating: false, Orbit: { } turn } && !turn.Show.Leaves && body is { IsDisposed: false, Globe: { } globe }) globe.Play(turn.Show, turn.Ms);
            // The page that has arrived also stands behind tiles that are still grown. Until then they show the picture of the stage.
            if (stage is { IsAnimating: false }) KeepStrip();
            dock.Touch();
        };
        Controls.Add(stage);
        return stage;
    }
    Action<double>? arrive;
    Canvas? arriving, arrivingGround;
    TransitionStage.Alive? living;
    void StopArrival()
    {
        if (arrive != null) MotionClock.Unsubscribe(arrive);
        arrive = null;
        arriving?.Dispose(); arriving = null;
        living?.Dispose(); living = null;
        arrivingGround?.Dispose(); arrivingGround = null;
    }
    // A press lasts some fifty milliseconds. The picture of the page that is about to leave is taken in that time.
    // A page without its orb. The stage lays the living one over it.
    Canvas? Photo(Rectangle region, bool live)
    {
        OrbView.Hidden = ActionButton.Motion;
        try { return Stage().Shoot(host, region, Light, live); }
        finally { OrbView.Hidden = false; }
    }
    #if VERIFY_UI
    internal (OrbPlace Shown, OrbPlace Real)? TestOrb => OrbNow() is { } now ? (now.Show.At(now.Ms).Place, now.State.Place) : null;
    #endif
    // Where the orb is and what it shows right now, on the stage or on the page.
    (OrbShow Show, float Ms, OrbShow.State State)? OrbNow()
    {
        if (!ActionButton.Motion) return null;
        if (stage is { IsDisposed: false, IsAnimating: true, Orbit: { } turn }) return turn.Show.Leaves ? null : (turn.Show, turn.Ms, turn.Show.At(turn.Ms));
        return body is { IsDisposed: false, Globe: { IsDisposed: false, Visible: true, IsHandleCreated: true } globe } && globe.Now(this) is var now ? (globe.Show.At(now.Place), globe.Ms, now) : null;
    }
    // How the orb gets from the old page to the new one.
    (OrbShow Show, float Ms)? OrbTurn((OrbShow Show, float Ms, OrbShow.State State)? old, bool news, bool play)
    {
        if (!ActionButton.Motion) return null;
        if (body.Globe is not { } globe) return old is { } gone && play ? (new(OrbShow.Act.Leave, default, default, gone.State), 0) : null;
        var at = globe.Now(this).Place;
        if (old is not { } was) return play ? (new(news ? OrbShow.Act.Tell : OrbShow.Act.Appear, globe.Scene, at), news ? 0 : -80) : null;
        if (news) return (new(OrbShow.Act.Tell, globe.Scene, at, was.State), 0);
        bool still = Math.Abs(was.State.Place.X - at.X) < 1 && Math.Abs(was.State.Place.Y - at.Y) < 1 && Math.Abs(was.State.Place.R - at.R) < 1;
        if (still && was.State.Scene == globe.Scene) return (was.Show, was.Ms);
        return (new(play ? OrbShow.Act.Move : OrbShow.Act.Stir, globe.Scene, at, was.State, force: .7f), 0);
    }
    Canvas? prepared;
    (Sheet Of, Rectangle Region, Point Scroll, double At) preparedAs;
    void Prepare()
    {
        prepared?.Dispose(); prepared = null;
        if (!ready || !Visible || !ActionButton.Motion || body is not { IsDisposed: false } || Stage().IsAnimating) return;
        var region = Moving();
        prepared = Photo(region, live: false);
        preparedAs = (body, region, host.AutoScrollPosition, MotionClock.NowMs);
    }
    Canvas? Prepared(Rectangle region)
    {
        if (prepared == null || stage!.IsAnimating || preparedAs.Of != body || preparedAs.Region != region ||
            preparedAs.Scroll != host.AutoScrollPosition || MotionClock.NowMs - preparedAs.At > 1200) return null;
        var picture = prepared; prepared = null;
        return picture;
    }

    // Something changed while the window was minimized. The page is built anew as soon as it is seen again.
    bool missed;
    // A movement that failed would leave its picture over the page. What is being typed stays. One that fails again and again is left alone.
    long recovered = -5000;
    internal void Recover()
    {
        if (IsDisposed || !IsHandleCreated || Environment.TickCount64 - recovered < 5000) return;
        recovered = Environment.TickCount64; BeginInvoke(() => { navFromKeyboard = true; Rebuild(); });
    }
    internal void RefreshPage()
    {
        if ((morph != null || flight != null) && !morphing) EndMorph();
        if (!ready || IsDisposed) return;
        if (WindowState == FormWindowState.Minimized) { missed = true; return; }
        if (gathering > 0) { gathered = true; return; }
        if (Covered) { Unseen(); return; }
        missed = false;
        // The page is laid out as soon as the hand on the edge rests.
        if (morph is { Pulled: true } && !morphing) return;
        if (pressing) { pageWaits = true; SyncNavigation(); return; }
#if VERIFY_UI
        TestBuilt++;
#endif
        pageWaits = false; bool resized = laid != Extent || lastDpi != UiDpi; laid = Extent; lastDpi = UiDpi;
        StopSampling();
        keepForm = null;

        StopGlide();
        int width = LayoutWidth;
        int padX = (Logical(Extent.Width) - width) / 2;
        var hostBounds = HostBounds();

        // Decide how the change is shown before anything is rebuilt
        StageTransitionKind? stageKind = null;
        int stageDir = 1;
        string itemSig = CurrentHomeItemSig(), detail = DetailSig(), subject = SubjectSig();
        bool news = false;
        bool canComposite = Visible && IsHandleCreated && host != null && !host.IsDisposed && body != null && !body.IsDisposed && !navFromKeyboard;
        if (canComposite)
        {
            if (lastPage >= 0 && lastPage != Page && Together(Page) is { Length: > 0 } near && near.Contains(lastPage))
            {
                stageKind = StageTransitionKind.SettingsTab;
                stageDir = Array.IndexOf(near, Page) > Array.IndexOf(near, lastPage) ? 1 : -1;
            }
            else if (lastPage >= 0 && lastPage != Page)
            {
                stageKind = StageTransitionKind.PageSlide;
                int prevSec = SectionOrder(Section(lastPage)), nextSec = SectionOrder(Section(Page));
                stageDir = nextSec != prevSec ? (nextSec > prevSec ? 1 : -1) : (Page > lastPage ? 1 : -1);
            }
            // A page that is made once more while it comes in still comes from the same side.
            else if (pendingStageKind == null && Stage().IsAnimating && lastWay is { Kind: StageTransitionKind.PageSlide or StageTransitionKind.SettingsTab } way && way.Page == Page && MotionClock.NowMs - way.At < 120) { stageKind = way.Kind; stageDir = way.Dir; }
            else if (pendingStageKind is StageTransitionKind explicitKind) { stageKind = explicitKind; stageDir = pendingStageDir; }
            else if (Page == 0 && lastPage == 0 && !string.IsNullOrEmpty(lastItemSig) && lastItemSig != itemSig) { stageKind = StageTransitionKind.ItemSwap; news = true; }
            // The next goal or the item in the open slot has become another one while the player was looking at it.
            else if (lastPage == Page && subject != "" && lastSubject != "" && subject != lastSubject) { stageKind = StageTransitionKind.ItemSwap; news = Whose(subject) == Whose(lastSubject); }
            else if (lastPage == Page && !resized && !morphing && ActionButton.Motion) stageKind = StageTransitionKind.Unfold;
            else if (lastPage == Page && detail != lastDetail) stageKind = StageTransitionKind.SoftCrossfade;
        }
        pendingStageKind = null;
        if (stageKind is { } chosen && !(lastWay is { } same && same.Kind == chosen && same.Page == Page && Stage().IsAnimating && MotionClock.NowMs - same.At < 120)) lastWay = (chosen, stageDir, Page, MotionClock.NowMs);

        stage = Stage();
        // The bar with the pages of a section stays in place, everything else plays over the whole page and under the dock.
        int keep = rail != null && !resized && Railed(Page) && (lastPage == Page || Together(Page).Contains(lastPage)) ? RailSpace : 0;
        var region = Moving(keep);
        MotionClock.Mark("begin");
        StopArrival();
        // On the same page the bar with the choices stays free. It moves by itself.
        bool within = stageKind is StageTransitionKind.Unfold or StageTransitionKind.SettingsTab, running = stage.IsAnimating;
        List<(string Id, Rectangle At)> Bars() => [.. body!.Markers.Select(m => (m.Id, body.RectangleToScreen(m.Area))).Select(m => (m.Id, new Rectangle(PointToClient(m.Item2.Location), m.Item2.Size)))];
        var bars0 = within && !(running && stage.Holes.Count == 0) ? Bars() : [];
        var olds = within ? Lines(body!, region) : [];
        lit?.Dispose(); lit = stageKind == StageTransitionKind.Unfold && ActionButton.Motion ? TransitionStage.Ground(region, Light) : null;
        hadBar = within && host!.VerticalScroll.Visible;
        int sum = body?.Sum ?? 0;
        Canvas? before = stageKind != null ? Prepared(region) ?? Photo(region, live: true) : null;
        var orbWas = OrbNow();
        prepared?.Dispose(); prepared = null;
        MotionClock.Mark("old picture");
        // The old picture stands in front before anything behind it is taken apart. No half built page can be seen.
        bool covered = before != null && Visible;
        Rectangle Inside(Rectangle r) { r.Offset(-region.X, -region.Y); return r; }
        stage.Free([.. bars0.Select(b => Inside(b.At)).Where(r => r.Y >= 0)]);
        if (covered) stage.Hold(region, before!, orbWas is { } was ? (was.Show, was.Ms) : null);
        else stage.Cancel();
        dockSlot = ""; dockInk = null; still = 0; unseen = Page != 0;

        SuspendLayout();
        if (nav != null && !nav.IsDisposed && body != null && !body.IsDisposed)
        {
            foreach (Control c in Everything) hints.SetToolTip(c, null);
        }
        else hints.RemoveAll();

        RefreshNavigation();
        MotionClock.Mark("menu");

        // Keep host Panel alive across refreshes to eliminate WinForms HWND recreate flicker
        if (host == null || host.IsDisposed)
        {
            host = new PageHost { AutoScroll = true, BackColor = Black, Bounds = hostBounds };
            DarkScroll(host);
            Controls.Add(host);
            host.Glide = new PageScroll(host, room => Stage().Shoot(host, room, Light, live: false, tall: true), room => TransitionStage.Ground(room, Light), dock) { Moved = dock.Touch, Rested = KeepStrip };
            Controls.Add(host.Glide); host.Moved = Edge;
        }
        var stood = host.Bounds;

        MotionClock.SetRedraw(host, false);
        if (host.Bounds != hostBounds) host.Bounds = hostBounds;
        var oldBody = body;
        // On a page about the same thing only a number that has changed may turn.
        (string, string)[] known = Page != 0 && lastPage == Page && oldBody != null ? [.. oldBody.Numbers.Select(n => (n.Label, n.Text))] : [];
        bool complete = false;
        try
        {
            // The same page stays where the player has scrolled it. Something new starts at the top.
            int kept = lastPage == Page && !resized && !morphing && !news && (stageKind is null or StageTransitionKind.Unfold or StageTransitionKind.SoftCrossfade) ? host.AutoScrollPosition.Y : 0;
            if (lastPage != Page) { host.AutoScrollPosition = Point.Empty; if (!Together(Page).Contains(lastPage)) Sheet.ForgetPlaces(); }
            body = new Sheet(UiDpi, Black, app.Fonts) { W = width, Location = new Point(D(padX), D(Compact ? 10 : 20) - RailSpace + kept), Width = D(width) };
            coming = Railed(Page) ? MakeRail(padX, width) : null;
            if (lastPage == Page && oldBody is { IsDisposed: false }) body.InheritBars(oldBody);
            pendingReveal = null;
            pendingRevealMs = Obsidian.DurNavMs;
            #if VERIFY_UI
            if (TestFail) throw new InvalidOperationException("synthetic");
            #endif
            int end = Page switch
            {
                1 => Equipment(),
                2 => Inspector(),
                3 => Builds(),
                4 => Settings(),
                5 => Doctor(),
                7 => MemoryPage(),
                8 => HistoryPage(),
                9 => SessionPage(),
                10 => DiagnosticsPage(),
                12 => SkillPage(),
                13 => GuidePage(),
                _ => Overview()
            };
            body.Height = D(end + (DockPage ? 6 : 24));
            // The empty line at the end of a page is no reason to scroll.
            if (!DockPage && body.Bottom - kept > hostBounds.Height) body.Height = Math.Max(D(end + 6), Math.Min(body.Height, hostBounds.Height - body.Top + kept));
            body.Left = Beside(body.Left);
            MotionClock.Mark("page");
            Light.Set(PageGlow(), UiDpi, LightCenter);
            MotionClock.Mark("light");
            host.Controls.Add(body);
            PlaceRail();
            if (oldBody != null && !oldBody.IsDisposed)
            {
                host.Controls.Remove(oldBody);
                oldBody.Dispose();
            }
            complete = true;
        }
        finally
        {
            // A page that could not be drawn leaves the previous one in place instead of a half built window.
            if (!complete)
            {
                coming?.Dispose(); coming = null; host.Bounds = stood;
                if (body != oldBody) { host.Controls.Remove(body); body!.Dispose(); body = oldBody!; }
                if (covered) stage.Cancel(); else before?.Dispose();
            }
            MotionClock.SetRedraw(host, true);
            ResumeLayout(true);
        }
        MotionClock.Mark("controls");
        // A bar that has moved or gone is part of the pictures again.
        if (stage.Holes.Count > 0) { var now = Bars(); stage.Free([.. bars0.Where(now.Contains).Select(b => Inside(b.At)).Where(r => r.Y >= 0)]); }
        PlaceDock(navFromKeyboard);
        MotionClock.Mark("dock placed");
        strip?.Dispose(); strip = null;
        // Beside the middle a wide window is always black and stays as it is. In another size the middle was elsewhere.
        var middle = Moving(); middle.Offset(-host.Left, -host.Top);
        if (resized || lastPage < 0 || middle.Width >= host.Width || host.VerticalScroll.Visible) host.Invalidate(true);
        else { host.Invalidate(middle, false); body.Invalidate(true); }

        if (pendingReveal is Rectangle && !navFromKeyboard) body.PrepareReveal();

        // A verdict is told once. Coming back to it or repainting the page shows it at rest.
        news &= unseen;
        bool stageStarted = false;
        // The same page with the same words again: nothing to show.
        if (covered && stageKind == StageTransitionKind.Unfold && !running && body.Sum == sum && olds.SequenceEqual(Lines(body, region))) { stage.Cancel(); before = null; }
        if (before != null && stageKind is StageTransitionKind kind)
        {
            bool soft = kind == StageTransitionKind.SoftCrossfade;
            (List<Beat> Parts, Telling? Told) Cut(Canvas picture)
            {
                var empty = stage.Floor ?? (arrivingGround = TransitionStage.Ground(region, Light));
                var parts = PageBeats(region, kind, stageDir, news || Page == 0);
                var told = news && !soft && ActionButton.Motion
                    ? new Telling(picture, empty, parts, new(host.Left + body.Left - region.X, host.Top + body.Top - region.Y), body.Told.Area, body.Told.Ink, [.. body.Numbers.Where(n => !known.Contains((n.Label, n.Text)))], UiDpi / 96f) : null;
                return (parts, told is { Any: true } ? told : null);
            }
            if (Visible && ActionButton.Motion)
            {
                // The new picture and the start of the change get a frame each, so the dock never waits for them.
                stage.Step?.Invoke(0);
                dock.BringToFront();
                stageStarted = true;
                // Another page: the one on screen begins to go right now.
                if (kind == StageTransitionKind.PageSlide && covered && !news) stage.SetOff(TransitionStage.Ground(region, Light), -D(30) * stageDir / 2, body.Beats.Any(b => b.Value.Scale != 1));
                bool rested = false, cast = false;
                (List<Beat> Parts, Telling? Told)? cut = null;
                Rectangle? filling = navFromKeyboard ? null : pendingReveal;
                float fillMs = pendingRevealMs;
                TransitionStage.Alive? alive = null;
                arrive = _ =>
                {
                    double from = MotionClock.NowMs;
                    if (!rested) { rested = true; return; }
                    if (arriving == null)
                    {
                        var fill = Rectangle.Empty; var origin = new Point(host.Left + body.Left - region.X, host.Top + body.Top - region.Y);
                        if (filling is { } full) { full.Offset(origin); fill = Rectangle.Intersect(full, new(Point.Empty, region.Size)); }
                        body.BarsAside = !fill.IsEmpty;
                        try { arriving = Photo(region, live: false); } finally { body.BarsAside = false; }
                        MotionClock.Mark("new picture");
                        if (arriving == null) { StopArrival(); stage.Cancel(); }
                        else if (!fill.IsEmpty)
                        {
                            var page = body;
                            living = alive = new(fill, arriving, g => { g.TranslateTransform(origin.X, origin.Y); page.PaintBars(g); });
                            alive.Put(arriving);
                        }
                        return;
                    }
                    // Cutting the news into its letters gets a frame of its own too.
                    if (cut == null) { cut = Cut(arriving); MotionClock.Mark("cut"); if (news) return; }
                    // The letters of a verdict are cast before they are needed.
                    if (!cast) { cast = body.Globe is not { } next || Orb.Warm(next.Scene, next.R, 4); MotionClock.Mark("cast"); if (!cast || MotionClock.NowMs - from > 1.5) return; }
                    var (parts, told) = cut.Value;
                    var picture = arriving; arriving = null;
                    var empty = arrivingGround ?? stage.Floor!; arrivingGround = null;
                    // What the old page has gained is not waited for a second time.
                    if (stage.Lead is > 0 and var led) parts = parts.ConvertAll(b => b.Still ? b : b with { Delay = Math.Max(0, b.Delay - Math.Min(led, 30)) });
                    living = null;
                    StopArrival();
                    using var stood = lit; lit = null;
                    if (within && told == null)
                    {
                        #if VERIFY_UI
                        double begun = MotionClock.NowMs; try {
                        #endif
                        if (stage.Settle(parts, olds, picture, empty, stood) is { } sorted) parts = sorted;
                        else { picture.Dispose(); empty.Dispose(); alive?.Dispose(); if (filling is { } own) body.Reveal(own, durationMs: fillMs); var on = OrbTurn(OrbNow(), false, false); stage.Cancel(); if (on is { } turn && body.Globe is { } globe) globe.Play(turn.Show, turn.Ms); Light.Blend(1); Relight(); dock.Invalidate(); return; }
                        #if VERIFY_UI
                        } finally { TestSettle = MotionClock.NowMs - begun; }
                        #endif
                    }
                    MotionClock.Mark("settled");
                    // The orb has gone on moving meanwhile, the change starts from where it is now.
                    stage.Start(region, null, picture, empty, parts, soft, told, OrbTurn(orbWas == null ? null : OrbNow(), news, true), alive);
                    // The bars start as soon as the part they stand in can be seen, so the page and the bars are one movement.
                    MotionClock.Mark("stage started");
                    if (filling is { } bars) body.Reveal(bars, durationMs: fillMs, delayMs: alive == null ? 0 : parts.Where(b => b.Area.IntersectsWith(alive.Area)).Select(b => b.Still || b.Glide ? 40 : b.Delay + 90).DefaultIfEmpty(0).Max());
                    dock.BringToFront();
                };
                MotionClock.Subscribe(arrive);
            }
            else if (Photo(region, live: false) is { } after)
            {
                var (parts, told) = Cut(after);
                var empty = arrivingGround!; arrivingGround = null;
                stage.Start(region, covered ? null : before, after, empty, parts, soft, told, OrbTurn(orbWas, news, true));
                stageStarted = true;
                dock.BringToFront();
            }
            else if (covered) stage.Cancel(); else before.Dispose();
        }
        if (!stageStarted && body.Globe is { } calm && OrbTurn(orbWas, false, false) is { } on) calm.Play(on.Show, on.Ms);
        if (!stageStarted) { Light.Blend(1); Relight(); KeepStrip(); dock.Invalidate(); }

        if (Visible && !navFromKeyboard) body.ReleaseMarkers(!stageStarted ? null : m => region.Y > host.Top && !region.Contains(Seat(m)) || stage.Holes.Contains(Inside(Seat(m))));
        // The bar above the page is seen all the time while the page below it changes, elsewhere it comes in with the page.
        if (Visible && !navFromKeyboard) rail?.ReleaseMarkers(!stageStarted || keep > 0 ? null : _ => false);
        Rectangle Seat(Sheet.Marker m) => new(PointToClient(body.PointToScreen(m.Area.Location)), m.Area.Size);
        if (pendingReveal is Rectangle bars && !navFromKeyboard)
            // The bars start to fill while the page is still arriving, so both read as one movement.
            body.Reveal(bars, durationMs: pendingRevealMs, delayMs: stageStarted ? 600f : 0f);
        MotionClock.Mark("started");
        lastPage = Page;
        lastItemSig = CurrentHomeItemSig();
        lastDetail = DetailSig();
        // The equipment page picks its slot while it is built.
        lastSubject = SubjectSig();
        navFromKeyboard = false;
        pendingReveal = null;
    }

    (StageTransitionKind Kind, int Dir, int Page, double At)? lastWay;
    string lastDetail = "", lastSubject = "";
    // What Build and Equipment are about. A change of it is news, as long as the character is the same.
    string SubjectSig()
    {
        if (Page == 1) return P.MemoryId + "|" + EquipSlot + "|" + (P.Equipped().GetValueOrDefault(EquipSlot) is { } item ? item.Name + "|" + string.Join(",", item.Stats.Select(s => s.Key + s.Value)) : "");
        // A new number in the glass is news. An evening that starts again is not.
        if (Page == 9) return app.Run is { } run ? (run.Total + run.Swaps == 0 ? "" : P.MemoryId) + "|" + run.Total + "|" + run.Swaps + "|" + string.Join(",", Enum.GetValues<Outcome>().Select(run.Count)) : "off|";
        return Page == 7 ? P.MemoryId + "|" + (P.PlanPending ? "?" : BuildHealth.Analyze(P).TargetSlot) : "";
    }
    static string Whose(string subject) => subject.Split('|')[0];
    // Verdicts that have already been on this page.
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> seen = [];
    bool unseen;
    bool News(object verdict) => seen.TryAdd(verdict, verdict);
    // What a page shows beyond its subject: opened sections, a reason that has arrived, a request on its way.
    string DetailSig()
    {
        var r = Page == 0 && S.ChatMode && app.Replies.Count > 0 ? app.Replies[Math.Clamp(replyIndex, 0, app.Replies.Count - 1)] : null;
        return $"{Page}|{expanded}|{settingsMore}|{profileMore}|{app.Asking}|{app.AutoAsk}|{app.VendorMode}|" +
            (r == null ? "" : $"{app.Explaining}|{app.Explanation(r).Length}|{app.ExplainNote}|{expandedStats != null}|{expandedReason != null}");
    }

    Color PageGlow() => dockInk is Color ink ? Backdrop.Shade(ink, .15f) :
        Page is 0 or 1 or 2 or 7 or 9 ? Backdrop.Shade(Gold, .17f) : Backdrop.Shade(Gold, .07f);

    // Turns the parts a page has marked into movements. Columns follow each other, long pages stop counting early.
    List<Beat> PageBeats(Rectangle region, StageTransitionKind kind, int dir, bool news = true)
    {
        int X(int n) => host.Left + body.Left + D(n) - region.X;
        int Y(int n) => host.Top + body.Top + D(n) - region.Y;
        int dx = kind switch { StageTransitionKind.PageSlide => D(30) * dir, StageTransitionKind.ItemTurn => D(26) * dir, StageTransitionKind.SettingsTab => D(24) * dir, _ => 0 };
        // The offers lie below each other, so one further up comes from above.
        int dy = kind == StageTransitionKind.ItemSwap ? D(16) * dir : kind == StageTransitionKind.Unfold ? D(-14) : 0;
        var list = new List<Beat>();
        int left = 0;
        if (kind is StageTransitionKind.ItemSwap or StageTransitionKind.ItemTurn && still > 0)
        {
            left = Math.Max(0, X(still));
            list.Add(new(new(0, 0, left, region.Height), 0, 0, 0, 1, true));
        }
        int orbRow = -1;
        var starts = new List<(int Top, float Scale, int[] Cuts)> { (0, 1, []) };
        foreach (var (y, beat) in body.Beats)
        {
            int top = Y(y);
            if (top <= starts[^1].Top) { if (top == starts[^1].Top || starts.Count == 1) starts[^1] = (starts[^1].Top, beat.Scale, beat.Cuts); continue; }
            if (top >= region.Height) break;
            if (body.GlobeBand is { } band && y == band.Top) orbRow = starts.Count;
            starts.Add((top, kind == StageTransitionKind.Unfold ? 1 : beat.Scale, beat.Cuts));
        }
        // The scroll bar belongs to the window. It changes in its place while the lines beside it move.
        int wide = region.Width;
        if ((host.VerticalScroll.Visible || hadBar) && region.Right > host.Right - SystemInformation.VerticalScrollBarWidth)
        {
            wide = Math.Max(left, host.Right - SystemInformation.VerticalScrollBarWidth - region.X);
            list.Add(new(new(wide, 0, region.Width - wide, region.Height), 0, 0, 0, 1, true));
        }
        // A new subject waits until the old one is nearly gone, their lines stand in the same places.
        float delay = kind is StageTransitionKind.ItemSwap or StageTransitionKind.ItemTurn ? 66 : 30;
        for (int i = 0; i < starts.Count; i++)
        {
            int top = starts[i].Top, bottom = i + 1 < starts.Count ? starts[i + 1].Top : region.Height, x = left;
            float at = delay;
            if (i == orbRow)
            {
                // Beside the orb the numbers come out of it, one after another. The orb itself is not part of the picture.
                bool tells = kind == StageTransitionKind.ItemSwap && (Page is 0 or 9) && news;
                float first = tells ? OrbShow.Contact + 150 : delay + 20;
                for (int n = 0; n < body.Flanks.Count; n++)
                {
                    var (area, side) = body.Flanks[n];
                    list.Add(new(new(X(area.X), Y(area.Y), D(area.Width), D(area.Height)), first + n * 42, kind is StageTransitionKind.ItemSwap ? D(-22) * side : dx, 0));
                }
                delay = tells ? OrbShow.Contact + 210 : delay + 26;
                continue;
            }
            foreach (int edge in starts[i].Cuts.Select(X).Append(wide))
            {
                if (edge <= x) continue;
                list.Add(new(new(x, top, edge - x, bottom - top), at, dx, dy, starts[i].Scale));
                x = edge; at += 30;
            }
            delay = Math.Min(Math.Max(150, delay), delay + (delay < 66 || kind is not (StageTransitionKind.ItemSwap or StageTransitionKind.ItemTurn) ? 26 : 20));
        }
        return list;
    }
    int still;
    // The page before had a scroll bar, so its place is not part of the lines.
    bool hadBar;
    #if VERIFY_UI
    internal double TestSettle;
    #endif
    // The light the old page stood in.
    Canvas? lit;
    // The rows of a page as they stand in the window.
    List<(int Top, int Bottom)> Lines(Sheet page, Rectangle region)
    {
        int y0 = host.Top + page.Top - region.Y;
        var tops = page.Beats.Keys.Prepend(0).Select(y => y0 + D(y)).Distinct().Where(y => y < region.Height).ToList();
        var list = tops.Select((y, i) => (y, i + 1 < tops.Count ? tops[i + 1] : region.Height)).ToList();
        foreach (var (area, _) in page.Flanks) list.Add((y0 + D(area.Y), y0 + D(area.Y) + D(area.Height)));
        return list;
    }

    // The way back from a page that is not on the bar of its section.
    void Back(string to, Action go)
    {
        var b = body.Button("‹  " + to, 0, 2, body.Measure(to, 14, true) + 46, go, "", 34);
        b.Font = body.FontAt(14, true); b.AccessibleName = Words.BackTo(to);
    }
    void Header(string title, string desc, bool inspect = true)
    {
        body.Center(title, 100, 0, W - 200, 38, 28, White, true);
        body.Mark(39);
        body.Center(desc, 0, 40, W, 20, 14, Soft);
        if (inspect) body.Button(Words.InspectClipboard, W - 148, 4, 148, () => app.Inspect(false), "primary", 32);
        body.Mark(66);
    }

    int Overview() => S.ChatMode ? Chat() : LocalHome();

    static string SlotOrigin(string source) => source switch { AutoGear.Drop => Words.Inferred, AutoGear.Copy => Words.Verified, _ => "" };

    void RemoveGear(string slot)
    {
        (Guid, string?, string?) Now() => (P.MemoryId, P.Gear.GetValueOrDefault(slot), P.Held.Find(h => h.Slot == slot)?.Raw);
        var asked = Now();
        if (OdakDialog.Show(this, Words.RemoveRecordQuestion(slot, P.Totals.Count > 0 && LiveBuild.SlotsFor(P).Contains(slot)), Words.EquipmentPage, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        // Another item was put on behind the question. The answer was not about that one.
        if (Now() != asked) { RefreshPage(); return; }
        P.Forget(slot); app.Reset(); if (app.Save()) { app.LinkProgress(); Go(1); }
    }

    int Equipment()
    {
        var gear = P.Equipped();
        var health = P.PlanPending ? null : BuildHealth.Analyze(P);
        if (!Slots.All.Contains(EquipSlot) || !Slots.Shared(EquipSlot) && Slots.Set(EquipSlot) != P.Set && !gear.ContainsKey(EquipSlot))
            EquipSlot = health is { TargetSlot: not "" } ? health.TargetSlot : LiveBuild.SlotsFor(P).First();
        string slot = dockSlot = EquipSlot;
        var item = gear.GetValueOrDefault(slot);
        var held = P.Held.Find(h => h.Slot == slot);
        bool open = item != null && expanded == slot;
        Assessment? fit = null;
        var stats = item == null ? [] : item.Stats.Where(s => s.Value != 0)
            .OrderByDescending(s => Array.IndexOf(["Life", "weapon DPS", "Move %"], s.Key) >= 0).Take(4)
            .Select(s => (F(s.Value) + (Item.Res.Contains(s.Key) || s.Key.EndsWith('%') ? "%" : ""), ChatDraft.StatName(s.Key).TrimEnd(' ', '%'), White)).ToList();
        if (item is { Rate: > 0 }) stats = [.. new[] { (F(item.Rate), "Weapon DPS", White) }.Concat(stats.Where(s => s.Item2 != "Weapon DPS")).Take(4)];
        string goal = health != null && health.Targets.TryGetValue(slot, out var want) ? Words.LookFor(want) : "";
        int top = BuildTabs(), room = Room - top, text = Math.Min(W - 40, 620);
        const int art = 104; int least = Compact ? 29 : 34;
        int height = art + 24 + 42 + (item != null ? (P.PlanPending || Compact ? 26 : 48) + (stats.Count > 0 ? 74 : 8) : 30) + (goal == "" ? 0 : body.TextHeight(goal, text, 14) + 8) + (Compact ? 50 : 48);
        int r = Math.Clamp((int)((room - (height - art)) / 2 / Orb.Reach), least, open ? 46 : 78), cx = W / 2;
        int y = top + (open ? 0 : Math.Max(0, (room - (height - art) - Sheet.OrbHigh(r)) / 2));
        body.Flex = new(top + height - art, least, open ? 46 : 78, open ? 0 : .5f);
        y = body.OrbAt(new("", 0, item == null ? Obsidian.InkGhost : item.Rarity is "Normal" or "" ? Gold : Obsidian.ItemInk(item), slot), cx, y, r) + 4;
        body.Mark(y);
        body.Center(slot, 0, y, W, 22, 15, Muted); y += 22;
        if (item != null)
        {
            body.CenterItem(item.Name, cx, y, W - 40, 30, 40, item); y += 42;
            string source = P.Sources.GetValueOrDefault(slot, "Manual");
            fit = P.PlanPending ? null : FitScale.Grade(P, item, slot);
            if (fit != null) { body.Center(FitText(fit) + (Compact && item.Level > 0 ? "   ·   " + Words.NeedsLevel(item.Level) : ""), 0, y, W, 22, 15, FitInk(fit), true); if (!Compact) y += 22; }
            // The small window has room for one line, and the number is what the page is opened for.
            if (fit == null || !Compact) body.Center(string.Join("   ·   ", new[] { item.Level > 0 ? Words.NeedsLevel(item.Level) : "", SlotOrigin(source) }.Where(t => t != "")), 0, y, W, 22, 14,
                source == AutoGear.Drop ? Warn : Muted);
            y += 28;
            if (stats.Count > 0)
            {
                body.Mark(y, 1, body.Columns(stats, cx, y + 4, Math.Min(W, 640)));
                y += 72;
                body.Mark(y);
            }
        }
        else
        {
            body.Headline(cx, y, W - 40, 30, (held != null ? Words.HeldRecord(slot, held.Name) : Words.CopySlotTitle(slot), false)); y += 42;
            y = body.CenterText(held != null ? Words.HeldRecordHelp : Words.CopySlotNote, cx, y, text, 15, held != null ? Warn : Soft) + 8;
        }
        if (goal != "") y = body.CenterText(goal, cx, y, text, 14, Muted) + 8;
        y += 6;

        var row = new List<Quiet>();
        if (item != null) row.Add(new(Words.Inspect, () => app.Review(slot), null, "", "primary"));
        if (item != null) row.Add(new(open ? Words.Close : Words.Details, () => { expanded = open ? null : slot; RefreshPage(); }));
        if (item != null || held != null) row.Add(new(Words.RemoveRecord, () => RemoveGear(slot)));
        if (app.CanUndo) row.Add(new(Words.UndoRecord(P.Undo[0].Slot), app.UndoAutomatic));
        foreach (string spare in Slots.All.Where(s => !Slots.Shared(s) && Slots.Set(s) != P.Set && gear.ContainsKey(s)))
            row.Add(new(Words.OtherWeapon(spare, gear[spare].Name), () => OpenSlot(spare), spare == slot ? White : Muted));
        body.Mark(y);
        QuietRow(y, row, out y);
        if (open)
        {
            body.Mark(y);
            // What the number above means and where it comes from.
            if (fit != null && RankWhy(fit, item!) is { Length: > 0 } why) y = body.CenterText(why, cx, y + 6, Math.Min(W - 40, 660), 14, Soft) + 6;
            body.TextPlate(0, y + 8, W, 200);
            body.Txt(Caption(item!), 18, y + 18, W - 36, 13, Soft, false, 22);
            Raw(item!, y + 48, 16, W - 34);
            y += 220;
        }
        return y;
    }

    int Changes(int y)
    {
        if (P.Changes.Count == 0) return Nothing(y, Words.NoChangesYet, Words.ChangeHelp);
        var rows = P.Changes.Take(12).ToArray();
        // The whole list stands on the page. A long one moves closer together.
        int high = Math.Clamp((Room - y - 40) / rows.Length, 40, 46), at = (high - 22) / 2;
        return InCard(y, y =>
        {
            bool first = true;
            foreach (var c in rows)
            {
                if (!first) body.Rule(y);
                first = false;
                body.SlotArt(c.Slot, 0, y + (high - 30) / 2, 30);
                body.Txt(c.Slot, 46, y + at, 76, 13, White, true, 22);
                body.Txt((c.Before ?? Words.Empty) + "   →   " + (c.After ?? Words.Empty), 126, y + at, W - 246, 13, Soft, false, 22);
                body.Txt(c.When.ToString("dd MMM HH:mm", Words.Culture), W - 116, y + at, 116, 13, Muted, false, 22, true);
                y += high;
            }
            return y;
        });
    }

    int Raw(Item item, int y, int x = 0, int? width = null, int height = 148)
    {
        int w = width ?? W;
        var text = body.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
            BorderStyle = BorderStyle.None, Font = body.FontAt(12, false, true),
            BackColor = Obsidian.Surface, ForeColor = Soft, Text = item.Raw.Replace("\n", Environment.NewLine)
        }, x, y, w, height);
        DarkScroll(Sheet.Whole(text));
        text.Select(0, 0);
        return y + height + 14;
    }

    int Inspector()
    {
        Header(Words.InspectorPage, P.Name + "   ·   " + Words.DefaultPlan(P) + "   ·   " + Level(P));
        Back(Words.HomeTitle, () => Go(0));
        if (app.Selected is not Result r)
        {
            string[] help = app.Capture.Listening && S.AutoTrack
                ? [Words.CopyAnEquippedItemWith, Words.CopyABagItemTo, Words.MovingItToAMatching, Words.UndoInEquipmentOrCopy]
                : [Words.PressCtrlCOverYour, S.Inspect + Words.OrInspectClipboardReadsThe, Words.SelectASlotAndChoose, Words.CopyACandidateToCompare];
            body.Headline(W / 2, 92, W - 40, 26, (app.Error != "" ? app.Error : Words.NoItemInspectedYet, false));
            int hy = InCard(144, y =>
            {
                for (int j = 0; j < help.Length; j++)
                {
                    if (j > 0) body.Rule(y);
                    body.Txt((j + 1).ToString(), 0, y + 10, 24, 16, Gold, true, 24);
                    body.Txt(help[j], 30, y + 10, W - 30, 14, Soft, false, 24);
                    y += 44;
                }
                return y;
            }, top: 2, bottom: 2);
            return body.CenterText(Words.NoGameInputIsSent, W / 2, hy + 14, W - 20, 13, Muted) + 14;
        }

        // Signature Editorial Decision Surface + Split Stat Delta Table
        dockSlot = r.Slot;
        var facts = Evaluation.Facts(P, r.Next);
        string verdict = facts?.Decision ?? (r.Current == null ? Words.MissingSlot : Words.StatsMode);
        Color signal = facts == null ? Soft : Popup.Ink(facts.Verdict);
        int topY = body.VerdictHeader(verdict, r.Next.Name, r.Current == null ? r.Slot + "   ·   " + Words.NoBaseline : Words.WearingNow(r.Slot, r.Current.Name), 0, 74, W - 160, signal);
        if (P.PlanPending) body.Button(Words.PickGoal, W - 144, 80, 144, () => Go(3), "", 28);
        body.Txt(facts?.Reason ?? (r.Current == null ? Words.SlotHelp(r.Slot) : Words.OfflineStats), 15, topY + 2, W - 16, 13, Soft, false, 22);

        int slotBarY = topY + 32;
        int x = 0;
        for (int j = 0; j < app.Results.Count; j++)
        {
            int id = j; var opt = app.Results[id];
            body.Button(opt.Slot, x, slotBarY, 82, () => { app.Overlay?.Close(); app.Chosen = id; RefreshPage(); }, j == app.Chosen ? "on" : "", 28);
            x += 88;
        }
        if (r.Verdict != "WORN" && !r.Next.Vendor && (Slots.Shared(r.Slot) || Slots.Set(r.Slot) == P.Set))
            body.Button(Words.RecordAsWorn, W - 156, slotBarY, 156, () =>
            {
                bool replacing = r.Current != null;
                if (!replacing || OdakDialog.Show(this, Words.RecordPrompt(r.Slot, r.Next.Name), Words.RecordEquippedGear, MessageBoxButtons.OKCancel) == DialogResult.OK)
                {
                    // Another copy behind the question brought its own comparison. The answer was about this one.
                    if (app.Selected != r) { RefreshPage(); return; }
                    app.Record(replacing, true);
                }
            }, "primary", 28);

        int splitY = slotBarY + 42;
        body.Rule(splitY);
        int leftW = (int)(W * 0.58);
        int rightX = leftW + 20;
        int rightW = W - rightX;

        // Left: Full 4-column Stat Delta Table
        body.Label(Words.STATCHANGES, 0, splitY + 14, leftW);
        int dy = splitY + 38;
        if (r.Current == null)
        {
            body.Wrapped(Words.NeedSlot, body.FontAt(13), new Rectangle(0, D(dy), D(leftW), D(72)), Soft);
            dy += 76;
        }
        else
        {
            var rows = Obsidian.FromResult(r, 9);
            if (rows.Count == 0) { body.Txt(Words.NoMeasuredDifference, 0, dy, leftW, 13, Muted); dy += 28; }
            else dy = body.DeltaTable(rows, 0, dy, leftW, withBaseline: true) + 8;
        }

        // Right: Item Details & Metadata
        body.Rect(leftW + 10, splitY + 10, 1, Math.Max(140, dy - splitY), Hairline);
        body.Label(Words.ITEMDETAILS, rightX, splitY + 14, rightW);
        int ry = splitY + 38;
        foreach (var t in new[] { Caption(r.Next), "Quality " + r.Next.Quality + "%   ·   Sockets " + r.Next.Sockets })
        {
            body.Txt(t, rightX, ry, rightW, 12, Soft, false, 22, false, true);
            ry += 25;
        }

        int y = Math.Max(dy, ry) + 12;
        var notes = r.Warnings.Concat(r.Next.Unknown.Select(s => Words.Candidate + s)).Concat((r.Current?.Unknown ?? []).Select(s => Words.Current + s)).Distinct().ToArray();
        if (notes.Length > 0)
        {
            body.Rule(y); y += 10;
            foreach (string note in notes) { body.Txt(LocalText.Note(note), 0, y, W, 12, Warn, false, 22); y += 23; }
        }
        body.Label(Words.COPIEDITEM, 0, y + 12, W);
        return Raw(r.Next, y + 36);
    }
}
