using System.Runtime.InteropServices;
using static Lens.Theme;

namespace Lens;

internal sealed record GearNotice(string Slot, string ItemName, string? PreviousName, string CharacterName, string StatusLabel, string Detail, bool IsError, bool IsWarning, bool IsNoChange)
{
    // What stands above the name when it is not a slot, and an icon of its own.
    internal string? Context { get; init; }
    internal int Cue { get; init; }
    // What a copied gem asks for. The Obsidian look cuts its stone in that color and gives it a sound of its own.
    internal string? Stone { get; init; }
    // A short message of the application. It has no item, its first sentence is the headline.
    internal bool Plain { get; init; }
    internal static GearNotice Say(string text, bool warn)
    {
        text = text.Trim();
        var parts = System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
        string head = parts[0].TrimEnd('.'), rest = string.Join(" ", parts.Skip(1));
        // A whole sentence is no headline. It is read under the icon.
        bool titled = head.Length is > 0 and <= 30;
        return new("", "", null, "", titled ? head : "", titled ? rest : text, false, warn, false) { Plain = true, Cue = warn ? 19 : 14 };
    }
}

internal sealed partial class Popup : Form
{
    internal readonly Session app;
    readonly Result? result;
    readonly string message;
    internal GearNotice? Notice;
    readonly System.Windows.Forms.Timer timer = new();
    internal LootReply? CurrentSuggestion => HasCards && !Demo && !Standalone ? cards[index] : null;
    public bool CanConfirm => IsHandleCreated && IsWindowVisible(Handle) && app.Confirmable(CurrentSuggestion);

    #if VERIFY_UI
    internal bool NativeVisible => IsHandleCreated && IsWindowVisible(Handle);
    internal bool HasStatBreakdown => HasCards && cards[index].HasChanges;
    #endif
    internal bool Bridge;
    internal bool IsAnswer => message.StartsWith("GPT  /  ");
    internal string DisplayStatus { get; private set; } = "No display";
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr hwnd, IntPtr insert, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte opacity, uint flags);
    protected override bool ShowWithoutActivation => true;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = 3; return; }
        base.WndProc(ref m);
    }
    #if VERIFY_UI
    internal bool TestOffscreen, TestAnimation, TestBare;
#if VERIFY_UI
    // On a real screen, but almost transparent, because Windows paints nothing outside of a screen.
    internal bool TestGhost;
    internal List<(double At, double Cost)>? TestPaints;
    // Every card of the session is painted by Windows, nearly invisible, and writes its pictures here.
    internal static List<(double At, double Cost)>? Seen;
#endif
    #endif
    internal OverlayClose? Dismiss { get; private set; }
    internal bool OverClose(Point cursor) => Dismiss is { IsDisposed: false } x && (x.Covers(cursor) || x.Capture);
    Bitmap? layer;
    protected override void OnPaintBackground(PaintEventArgs e) { if (layer == null) base.OnPaintBackground(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
#if VERIFY_UI
        double began = MotionClock.NowMs;
#endif
        PaintSurface(e.Graphics, Width, Height, true);
        DrawProgress(e.Graphics);
#if VERIFY_UI
        TestPaints?.Add((began, MotionClock.NowMs - began));
#endif
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000; // NOACTIVATE, TOOLWINDOW, TRANSPARENT, LAYERED
            return cp;
        }
    }

    public Popup(Session session, Result? r, string text, IEnumerable<LootReply>? replies = null, bool compactLocal = false)
    {
        app = session; result = r; message = text;
        #if VERIFY_UI
        TestOffscreen = session.TestBridge;
        if (Seen != null) { TestGhost = TestAnimation = true; TestPaints = Seen; }
        #endif
        AutoScaleMode = AutoScaleMode.None; BackColor = Obsidian.Line; FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        DoubleBuffered = true;
        if (replies != null) cards.AddRange(replies);
        // A local comparison contains facts only and cannot authorize a gear change.
        if (r != null)
        {
            var fact = Evaluation.Facts(app.P, r.Next);
            classicLabel = fact?.Decision ?? (r.Current == null ? Words.MissingSlot : Words.StatsMode); classicInk = Soft;
            classicDetails = !app.P.PlanPending; Expanded = classicDetails && !compactLocal;
            cards.Add(fact ?? new LootReply(r.Next.Name, "STATS", r.Current == null ? Words.SlotHelp(r.Slot) : Words.OfflineStats,
                r.Current == null ? "" : r.Gains, r.Current == null ? "" : r.Losses)
            { Local = true, Slot = r.Slot, Evidence = Evidence.Missing });
        }
        motionHandler = Frame;
        timer.Interval = HasCards || Notice != null ? 33 : IsLoading ? 33 : 200;
        DpiChanged += (_, _) =>
        {
            if (Dismiss == null || closingPanel || repaintPending) return;
            repaintPending = true;
            BeginInvoke(() =>
            {
                repaintPending = false;
                if (!IsDisposed && !closingPanel && Dismiss != null) RedrawPanel();
            });
        };
        timer.Tick += (_, _) => Pulse();
    }

    // Everything that is no answer, no wait and no draft speaks through the same card.
    void Settle()
    {
        if (Notice != null || HasCards || IsLoading || IsAnswer || Bridge || result != null || message == "") return;
        Notice = GearNotice.Say(message, app.AskWarning && Session.FriendlyStatus(app.AskStatus) == message || app.Error == message ||
            message.StartsWith(Words.ClipboardBusy) || message.StartsWith(Words.Inferred) || message.StartsWith(Words.SaveFailed));
        timer.Interval = 33;
    }
    public void Display()
    {
        Settle();
        Point mouse = Cursor.Position;
        var primary = Screen.PrimaryScreen;
        if (primary == null) { Close(); return; }
        Rectangle a = OverlayLayout.Area(primary.WorkingArea, app.Capture.GameArea(), app.S.PrimaryOnly);
        #if VERIFY_UI
#if VERIFY_UI
        if (TestOffscreen && !TestGhost) a = new Rectangle(-20000, -20000, 1920, 1080);
#else
        if (TestOffscreen) a = new Rectangle(-20000, -20000, 1920, 1080);
#endif
        #endif
        area = a;
        Location = a.Location;
        Size = new Size(480, result == null ? (message.StartsWith("GPT  /  ") ? 183 : 82) : 364);
        _ = Handle;
        RoundCorners(this);
        MotionClock.Mark("card window");
        layer = RenderPanel(); Size = layer.Size;
        MotionClock.Mark("card drawn");
        PositionAndShow(a, mouse, Size.Width, Size.Height);
    }

    // What Display does until a card stands on the screen, in parts and without showing it. See Rehearsal.
    internal const int Parts = 7;
    // An item that is not in the queue, only for the rehearsal.
    internal Item? Sample;
    internal void Rehearse(int part)
    {
        if (part == 0) { area = Screen.PrimaryScreen?.WorkingArea ?? new(0, 0, 1920, 1080); Settle(); _ = Handle; RoundCorners(this); }
        else if (part == 1) { layer = RenderPanel(); Size = layer.Size; }
        else if (part == 2) { Begin(PanelShow.Act.Arrive, Size, Size, fresh: true); StopMotionClock(); }
        else if (part < Parts - 1)
        {
            // The beginning, the middle and the end of the entrance, then the card at rest.
            using var seen = new Bitmap(Width, Height); using var g = Graphics.FromImage(seen);
            if (part == Parts - 2) { show?.Dispose(); show = null; shownMs = -1; }
            for (int i = 0; show != null && i < 4; i++) { show.Ms = show.Length * ((part - 3) * 4 + i) / 8f; PaintSurface(g, Width, Height); }
            if (show == null) { PaintSurface(g, Width, Height); DrawProgress(g); }
        }
        else
        {
            using var tools = new OverlayClose(this); _ = tools.Handle; tools.ClientSize = new(Width, 30 * PanelDpi / 96);
            using var bar = new Bitmap(tools.Width, tools.Height); using var g = Graphics.FromImage(bar); tools.RenderTools(g);
        }
    }

    bool repaintPending;
    internal int PanelDpi { get; private set; } = 96;
    internal static int Scaled(int dpi, int scale, int width, int available) =>
        Math.Max(1, Math.Min((int)Math.Round(dpi * scale / 100d), Math.Max(1, available - 2) * 96 / width));

    internal Color EdgeAccent =>
        Notice != null ? LensCue.Gear(Notice).Ink :
        IsLoading ? Obsidian.InkSoft :
        Bridge ? (app.AskWarning || app.RetiredDraft ? Obsidian.Sell : Obsidian.InkSoft) :
        HasCards ? cue.Ink :
        app.AskWarning ? Obsidian.Sell : Obsidian.Equip;

    // Use the real painters without showing either form or starting timers.
    // Composite toolbar via an isolated bitmap so GDI TextRenderer coordinates match GDI+ shapes at all DPIs.
    #if VERIFY_UI
    internal List<string> TestPainted=[],TestEvery=[];
    internal Bitmap TestPicture(int dpi)
    {
        area = new Rectangle(0, 0, 4096, 4096);
        Settle();
        return RenderPanel(dpi);
    }
    #endif
    internal static Bitmap Preview(Session session, int dpi)
    {
        using var sample = new Popup(session, null, "", Session.DemoCards()) { Demo = true };
        return sample.Whole(dpi);
    }
    // The card with its buttons as one picture. No window is opened for it.
    internal Bitmap Whole(int dpi, bool pointed = false)
    {
        var sample = this;
        Settle();
        sample.area = new Rectangle(0, 0, 4096, 4096);
        var image = sample.RenderPanel(dpi);
        sample.still = (Bitmap)image.Clone();
        using var tools = new OverlayClose(sample) { Pointed = pointed };
        int D(int n) => (int)Math.Round(n * sample.PanelDpi / 96d);
        int tw = Math.Max(1, image.Width - D(20)), th = Math.Max(1, sample.ExplainRow ? image.Height - D(14) : D(30));
        tools.ClientSize = new Size(tw, th);
        using var bar = new Bitmap(tw, th);
        using (var bg = Graphics.FromImage(bar)) tools.RenderTools(bg);
        using var g = Graphics.FromImage(image);
        g.DrawImageUnscaled(bar, D(10), D(4));
        sample.still.Dispose(); sample.still = null;
        sample.Outline(g, image.Width, image.Height);
        var cut = new Bitmap(image.Width, image.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var paint = Graphics.FromImage(cut))
        using (var fill = new TextureBrush(image))
        using (var shape = Theme.Round(new RectangleF(0, 0, image.Width, image.Height), 12 * sample.PanelDpi / 96f))
        {
            paint.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            paint.FillPath(fill, shape);
        }
        image.Dispose();
        return cut;
    }

    // The finished panel, the same panel without its icon, and the empty light. The last two feed the entrance.
    Bitmap? plain, glow;
    PointF cueAt;
    float cueUnit = 1;
    // The verdict and its icon leave room at the sides.
    Rectangle verdictPart;
    Rectangle[] columnParts = [];
    Bitmap Ground(int w, int h, int dpi)
    {
        var image = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(image);
        g.Clear(Black);
        if (orb != null) { using var halo = Backdrop.Light(Backdrop.Shade(IsLoading ? Gold : cue.Ink, .22f), w, 300 * dpi / 96); g.DrawImageUnscaled(halo.Image, (w - halo.W) / 2, (int)orb.At.Y - halo.H / 2); return image; }
        var tone = Backdrop.Shade(IsLoading || Bridge ? Gold : cue.Id != 0 ? cue.Ink : EdgeAccent, .19f);
        using var light = Backdrop.Light(tone, w * 5 / 4, 330 * dpi / 96);
        g.DrawImageUnscaled(light.Image, (w - light.W) / 2, 100 * dpi / 96 - light.H / 2);
        return image;
    }
    // A finished picture of the panel, for buttons that are drawn on it without a window.
    Bitmap? still;
    internal void PaintGround(Graphics g, Point at, bool whole = true)
    {
        if (still != null) { g.DrawImageUnscaled(still, -at.X, -at.Y); return; }
        g.Clear(Black);
        // While the light changes the toolbar shows the same moment as the panel behind it.
        if (show != null && shownMs >= 0) g.DrawImageUnscaled(show.Ground.Image, -at.X, -at.Y);
        else if (glow != null) g.DrawImageUnscaled(glow, (Width - glow.Width) / 2 - at.X, -at.Y);
        // The window of the buttons leaves the place of the orb free. In a picture made of both it is drawn here.
        if (orb == null || !whole || glow == null) return;
        float mid = (Width - glow.Width) / 2 - at.X;
        orb.Lines(g, mid, -at.Y, 1); orb.Show.Paint(g, OrbNow, mid, -at.Y, orb.At);
    }
    void Outline(Graphics g, int w, int h)
    {
        var saved = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Theme.Round(new RectangleF(.5f, .5f, Math.Max(1, w - 1.5f), Math.Max(1, h - 1.5f)), 8 * DeviceDpi / 96f);
        using var pen = new Pen(Obsidian.Mix(Obsidian.Line, EdgeAccent, .22f));
        g.DrawPath(pen, path);
        g.Restore(saved);
    }

    // The orb on the card: what it shows, how long it has been moving, and what was there before.
    OrbCard? orb, orbOld;
    OrbShow.State? orbWas;
    float orbMs;
    double orbLast;
    string orbSlot = "";
    const int OrbR = 36, OrbY = 58;
    internal bool HasOrb => orb != null;
    internal bool Settling => settling;
    internal Rectangle? WordPlace => orb is { Word: not "" } ? verdictPart : null;
    internal (PointF At, float R)? OrbPlace => orb == null ? null : (orb.At, orb.R);
    OrbShow.State? OrbState() => orb?.Show.At(OrbNow);
    OrbCard Card(Sheet s, OrbScene scene, string word = "", int px = 0, float ground = 0, Color ink = default)
    {
        var at = new PointF(s.Px(PanelWidth) / 2, s.Px(OrbY)); float r = s.Px(OrbR);
        var place = new global::Lens.OrbPlace(at.X, at.Y, r);
        return new(new OrbShow(scene.Waiting ? OrbShow.Act.Appear : OrbShow.Act.Rest, scene, place, skull: false), 0, at, r, word, px, new(at.X, ground), ink);
    }
    // The movement that belongs to what the panel does. A turned or a new card strikes, an unfolded one only goes on.
    void AimOrb(PanelShow.Act act)
    {
        if (orb == null) return;
        var place = new global::Lens.OrbPlace(orb.At.X, orb.At.Y, orb.R); var scene = orb.Show.Scene;
        OrbShow next; float from = 0;
        if (scene.Waiting) next = new(orbWas == null ? OrbShow.Act.Appear : OrbShow.Act.Move, scene, place, orbWas is { } w ? w with { Place = place } : null, skull: false);
        else if (act is PanelShow.Act.Arrive or PanelShow.Act.Turn) next = new(OrbShow.Act.Tell, scene, place, orbWas is { } was ? was with { Place = place } : null, OrbCard.Hit, false);
        else next = new(OrbShow.Act.Stir, scene, place, orbWas is { } held ? held with { Place = place } : null, skull: false, force: .5f);
        orb = orb with { Show = next, From = from, Old = orbOld };
        orbWas = null; orbOld = null; orbMs = 0;
        if (layer == null || plain == null || scene.Waiting) return;
        // The finished picture gets the smoke as it will stand when it has come to rest.
        using var g = Graphics.FromImage(layer);
        g.DrawImageUnscaled(plain, 0, 0); orb.Rest(g, 0);
    }
    int Hero(Sheet s, string context, string name, string action, Color ink, Item? item, bool doctor = false)
    {
        int w = s.W, cx = w / 2, y = OrbY + (int)MathF.Ceiling(OrbR * Orb.Reach);
        if (context != "") { s.Center(Theme.Short(context, 64), 0, y - 1, w, 18, 13, Obsidian.InkMuted); y += 18; } else y += 3;
        if (doctor) s.Center(name, 0, y, w, 26, Odak.Compact, White, true); else if (name != "") s.CenterItem(name, cx, y, w, 20, 26, item);
        if (name != "") y += 27;
        if (action == "")
        {
            orb = Card(s, new("", cue.Id, cue.Ink, orbSlot)); cueUnit = s.ScaleDpi / 96f; cueAt = orb.At;
            return y + 5;
        }
        var (size, high) = s.FitWord(action, w - 10, name == "" ? 34 : 50, 21);
        int room = Math.Max(34, Math.Min(high, size + 1));
        #if VERIFY_UI
        s.Painted.Add(action);
        #endif
        orb = Card(s, new("", cue.Id, cue.Ink, orbSlot), action, s.Px(size), s.Px(y) + s.Px(room) / 2f + s.Px(size) * .33f, ink);
        cueUnit = s.ScaleDpi / 96f; cueAt = orb.At;
        verdictPart = new(0, s.Px(y), s.Px(PanelWidth), s.Px(room + 2));
        return y + room + 6;
    }
    // What a number on the card means for the character, written below it.
    sealed record Under(string Text, Color Ink);
    int Deltas(Sheet s, IReadOnlyList<Obsidian.DeltaRow> rows, int y, IReadOnlyList<Under?>? after = null)
    {
        var cells = rows.Select(r => (r.Delta, Obsidian.Neat(r.Label), r.Positive == true ? Good : r.Positive == false ? Bad : Obsidian.InkMuted)).ToList();
        var edges = s.Columns(cells, s.W / 2, y, s.W, DeltaSize, after == null ? null : [.. after.Select(t => t == null ? 0 : s.Measure(t.Text, 12, true) + 14)]).Select(x => s.Pad + s.Px(x)).Prepend(0).Append(s.Px(PanelWidth)).ToArray();
        columnParts = [.. Enumerable.Range(0, edges.Length - 1).Select(i => new Rectangle(edges[i], s.Px(y), edges[i + 1] - edges[i], s.Px(56)))];
        columnCells = [.. cells.Select(cell => (cell.Delta, cell.Item3))];
        columnFace = s.FontAt(DeltaSize, true, true); columnValue = new(s.Px(y), s.Px(DeltaSize + 9));
        if (after == null || after.All(t => t == null)) return y + 58;
        for (int i = 0; i < rows.Count; i++)
        {
            if (after[i] is not { } total) continue;
            var (cellX, cellW) = s.LastCells[i];
            s.Center(total.Text, cellX, y + 49, cellW, 18, 12, total.Ink, true, true);
        }
        columnParts = [.. columnParts.Select(c => c with { Height = s.Px(72) })];
        return y + 74;
    }

    const int DeltaSize = 21;
    (string Text, Color Ink)[] columnCells = [];
    Font? columnFace;
    Point columnValue;
    List<(Rectangle Area, Rectangle Value, string Text, Pixels? Strip, int Cell)> columns = [];
    // The ten digits in the face and color of each difference, so the number can turn like a counter.
    void CutColumns()
    {
        columns = [];
        for (int i = 0; i < columnParts.Length && i < columnCells.Length; i++)
        {
            var (text, ink) = columnCells[i];
            var (digits, cell) = Pixels.Digits(columnFace!, columnValue.Y, ink);
            var part = columnParts[i];
            columns.Add((part, new Rectangle(part.X, columnValue.X, part.Width, columnValue.Y), text, digits, cell));
        }
    }
    Bitmap RenderPanel(int? previewDpi = null)
    {
        int dpi = Scaled(previewDpi ?? DeviceDpi, app.S.PanelScale, PanelWidth, area.Width);
        verdictPart = Rectangle.Empty; columnParts = []; columnCells = []; columns = [];
        plain?.Dispose(); glow?.Dispose(); plain = glow = null; orb = null; orbSlot = "";
        if (HasCards || Notice != null || Bridge || IsLoading)
        {
            // Render without creating a native window for every line of text.
            for (; ; )
            {
                using var sheet = new Sheet(dpi, Black, app.Fonts) { W = Inner };
                sheet.Pad = sheet.Px(Inset);
                int h = sheet.Px(HasCards ? CardPanel(sheet, cards[index]) : Notice is { } gear ? NoticePanel(sheet, gear) : Bridge ? BridgePanel(sheet) : LoadingPanel(sheet));
                // The button itself belongs to the clickable toolbar window.
                if (ExplainRow) h += sheet.Px(50);
                if (h > area.Height && dpi > 64)
                {
                    dpi = Math.Max(64, Math.Min(dpi - 1, (int)(dpi * area.Height / (double)h))); continue;
                }
                #if VERIFY_UI
                TestPainted = [.. sheet.Painted]; TestEvery = [.. sheet.Every];
                #endif
                PanelDpi = dpi;
                MotionClock.Mark("card laid out");
                glow = Ground(sheet.Px(PanelWidth), h, dpi);
                MotionClock.Mark("card light");
                plain = (Bitmap)glow.Clone();
                using (var g = Graphics.FromImage(plain)) sheet.Render(g);
                MotionClock.Mark("card words");
                if (previewDpi == null && !NoMotion && !ReducedFadeOnly) CutColumns();
                MotionClock.Mark("card digits");
                var image = (Bitmap)plain.Clone();
                using (var g = Graphics.FromImage(image)) if (orb != null) orb.Rest(g, 0); else if (HasCards || Notice != null) cue.Draw(g, cueAt.X, cueAt.Y, cueUnit, 1);
                MotionClock.Mark("card orb");
                return image;
            }
        }
        PanelDpi = dpi;
        using var s = new Sheet(dpi, Black, app.Fonts) { W = Inner };
        int w = s.Px(PanelWidth), height = IsAnswer ? ReplyPanel(s, message, false) : s.Px(result == null ? 108 : 364);
        s.SetBounds(s.Px(Inset), 1, s.Px(Inner), height - 2);
        using var bg = new Panel { BackColor = Black, Bounds = new Rectangle(0, 0, w, height) };
        bg.Controls.Add(s);
        Fill(s, result, message, app.Logo, app.P, null, app.TrackingNote, app.KeyError == "" ? app.S.Confirm : "", app.Results, app.AskWarning && Session.FriendlyStatus(app.AskStatus) == message);
        var image2 = new Bitmap(w, height);
        bg.DrawToBitmap(image2, bg.Bounds);
        return image2;
    }

    int NoticePanel(Sheet s, GearNotice n)
    {
        cue = LensCue.Gear(n); orbSlot = n.Stone != null ? Orb.GemSlot(n.Stone) : n.Slot;
        var known = n.IsError || n.IsWarning ? null : app.P.At(n.Slot);
        int y = Hero(s, n.Context ?? n.Slot, n.ItemName, n.StatusLabel, EdgeAccent, known?.Name == n.ItemName ? known : null);
        if (n.Detail == "") return y + 12;
        var names = new[] { n.ItemName, n.PreviousName ?? "" }.Where(ItemHighlight.IsValidItemName).ToArray();
        return s.CenterText(n.Detail, s.W / 2, y, s.W - 6, n.StatusLabel == "" ? Odak.Body : Odak.Note, n.IsError ? Bad : n.StatusLabel == "" ? White : Soft, names) + 18;
    }
    int BridgePanel(Sheet s)
    {
        int cx = s.W / 2;
        s.CenterItem(app.DraftName, cx, 42, s.W, 18, 28, null);
        int y = s.CenterText(app.KeyError != "" ? Words.BridgeFallback : Words.ShortcutHint(app.S.WebKey, app.S.ImportKey), cx, 74, s.W, 13, app.KeyError == "" ? Soft : Warn) + 4;
        y = s.CenterText(app.RetiredDraft ? Words.OldestExpired : message, cx, y, s.W, 12, app.AskWarning || app.RetiredDraft ? Warn : Muted) + 8;
        var compared = app.DraftComparison;
        var rows = compared == null ? [] : Obsidian.Balanced(Obsidian.FromResult(compared, 99), 3);
        if (rows.Count == 0) return y + 6;
        y = s.CenterText(Words.LocalDelta(compared!.Slot, compared.Current!.Name, compared.Next.Unknown.Count + compared.Current.Unknown.Count), cx, y, s.W, 12, Soft) + 8;
        return Deltas(s, rows, y) + 8;
    }
    int LoadingPanel(Sheet s)
    {
        var item = app.Queue.Active.FirstOrDefault() ?? app.Queue.Waiting.FirstOrDefault();
        string slot = item != null && Slots.For(item.Kind) is [var first, ..] ? first : "";
        orb = Card(s, new("", 0, Gold, slot, true));
        int y = OrbY + (int)MathF.Ceiling(OrbR * Orb.Reach) + 4;
        if (item == null) s.Center(app.P.Plan, 0, y, s.W, 28, 17, White, true); else s.CenterItem(item.Name, s.W / 2, y, s.W, 20, 28, item);
        return y + 58;
    }

    internal static void Fill(Sheet s, Result? result, string message, Icon icon, Profile profile, Advice? advice, string note, string confirm, IReadOnlyList<Result>? all = null, bool appWarning = false)
    {
        s.LensCoreAt(0, 12, 18, appWarning ? LensState.Error : LensState.Idle);
        s.Txt("Affixary", 24, 11, 110, 10, White, true, 20, false, true);
        s.Txt(profile.Name + "  ·  " + Level(profile), 137, 11, 251, 11, Muted, false, 20, true, true);
        if (result is Result r)
        {
            s.Rule(40);
            s.Rect(0, 50, 3, 22, Status(r));
            s.ItemTitle(r.Next.Name, 12, 47, 428, 17, 26, r.Next);
            s.Txt(r.Slot + "  ·  " + (r.Current == null ? Words.NoBaseline : r.Current.Name), 12, 76, 428, 11, Muted, true, 20, false, true);
            if (r.Current != null)
            {
                var rows = Obsidian.FromResult(r, 6);
                if (rows.Count > 0) s.DeltaTable(rows, 0, 106, 440, withBaseline: false);
                else
                {
                    s.Txt(r.Gains, 0, 116, 440, 13, Good, false, 22, false, true);
                    s.Txt(r.Losses, 0, 146, 440, 13, Bad, false, 22, false, true);
                }
            }
        }
        else if (message.StartsWith("GPT  /  "))
        {
            ReplyPanel(s, message, true);
        }
        else
        {
            // Only a panel without any text ends here.
            s.Rule(38);
        }
    }

    internal static int ReplyPanel(Sheet s, string message, bool draw)
    {
        var parts = message["GPT  /  ".Length..].Split("  /  ", 2, StringSplitOptions.TrimEntries);
        string title = parts.Length > 1 ? parts[0] : "Affixary";
        if (draw)
        {
            s.Rule(42);

            s.Txt(title, 0, 46, 440, Odak.Compact, White, true, 30);
        }
        var lines = parts[^1].ReplaceLineEndings("\n").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        int y = s.Px(82);
        for (int j = 0; j < lines.Length; j++)
        {
            var font = s.FontAt(j == 0 ? 15 : 13, j == 0);
            int h = TextRenderer.MeasureText(lines[j], font, new Size(s.Px(435), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + s.Px(4);
            if (draw) s.Controls.Add(new Label
            {
                Text = lines[j], Font = font, ForeColor = j == 0 ? White : Soft,
                BackColor = Black, UseMnemonic = false, AutoSize = false, Bounds = new Rectangle(0, y, s.Px(440), h)
            });
            y += h + s.Px(7);
        }
        return y + s.Px(10);
    }

    void PositionAndShow(Rectangle a, Point mouse, int w, int height)
    {
        var target = app.S.PanelX is int x && app.S.PanelY is int y ? OverlayLayout.RestorePoint(a, Size, x, y) : OverlayLayout.Locate(a, mouse, Size, (int)Math.Round(18 * PanelDpi / 96d), app.S.Position);
        bool moves = !NoMotion && !ReducedFadeOnly;
        // The answer grows out of the panel that was waiting for it, where that panel stands.
        if (grownFrom is { } seed && app.S.PanelX == null) target = OverlayLayout.Clamp(a, Size, new(seed.Bounds.X + (seed.Bounds.Width - w) / 2, seed.Bounds.Y));
        anchorLocation = target;
        var goal = new Rectangle(target, new(w, height));
        var start = !moves ? goal : grownFrom?.Bounds ?? Small(goal, .90, .80, 20);
        var startPt = start.Location;

        // A window that was never painted is white for one frame. Both windows wait unseen, the panel they replace is still there.
        byte ready = NoMotion ? (byte)255 : grownFrom != null && moves ? grownFrom.Value.Opacity : (byte)1;
        SetOpacity(1);
        // Explicitly show without activation, including the initial transition to topmost.
        if (moves) Begin(PanelShow.Act.Arrive, goal.Size, start.Size, fresh: true);
        MotionClock.Mark("card cut");
        bool placed = SetWindowPos(Handle, new IntPtr(-1), startPt.X, startPt.Y, start.Width, start.Height, 0x0010 | 0x0040 | 0x0200);
        if (!placed || !IsWindowVisible(Handle))
        {
            Bounds = start;
            Show();
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0010 | 0x0001 | 0x0002 | 0x0200);
        }
        MotionClock.Mark("card placed");
        Dismiss = new OverlayClose(this);
        Dismiss.Attach();
        MotionClock.Mark("card buttons");
        DisplayStatus = $"visible={IsWindowVisible(Handle)} screen={Screen.FromHandle(Handle).DeviceName} bounds={Bounds} target={a}";
        RestartClock(); Invalidate(); Update(); Dismiss.Invalidate(); Dismiss.Update(); SetOpacity(ready); timer.Start();
        MotionClock.Mark("card shown");
        if (moves) GlideTo(goal, grownFrom != null ? 460 : 420);
        Animate(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { StopMotionClock(); Dismiss?.Dispose(); Dismiss = null; show?.Dispose(); show = null; layer?.Dispose(); plain?.Dispose(); glow?.Dispose(); timer.Dispose(); }
        base.Dispose(disposing);
    }
}
