namespace Lens;

// A window that is pulled at its edge. The page follows as one picture whose letters have the size they really get in the
// window of that moment. When the hand rests or lets go, the page is laid out and takes over from the picture.
internal sealed partial class Home
{
    // The size the page on screen was laid out for.
    Size laid;
    bool holding;
    System.Windows.Forms.Timer? pause;

    // The largest part of a side that fits decides. It grows more slowly than the window, so a large window also shows more.
    double Growth(Size size)
    {
        double side = Math.Min(size.Width / (double)Plain(Compact ? 700 : 928), size.Height / (double)Plain(Compact ? 540 : 624));
        return Math.Clamp(Math.Pow(Math.Max(.1, side), .55), .84, 1.6);
    }
    int DpiFor(Size size) => (int)Math.Round(PlainDpi * Growth(size));
    int WidthFor(Size size) => Math.Clamp((int)Math.Round(size.Width * 96d / DpiFor(size)) - (Compact ? 36 : 64), 620, 1112);
    float DockFor(Size size) { int dpi = DpiFor(size); return dpi / 96f * Math.Clamp((float)(size.Height * 96d / dpi / 600), .74f, 1f); }

    Portrait? held;
    Pose PullPose(Size size) => Guess(held!, size, (float)(PlainDpi * Growth(size)));
    void Pull()
    {
        var stage = morph;
        if (stage is not { Pulled: true })
        {
            // Everything still stands where it was laid out, the window is already larger or smaller.
            plan = laid;
            var before = Portrait();
            stage ??= morph = new WindowMorph(this);
            stage.Pulled = true; stage.Hold(before); held = before;
        }
        // A list is as wide as the window lets it be. It is laid out on the way too, but seldom enough to keep the pull smooth.
        if (Page is not (0 or 1 or 2 or 4 or 7) && Math.Abs(WidthFor(ClientSize) - WidthFor(laid)) > 56 && MotionClock.NowMs - relaid > 320) Relay(stage);
        // The letters grow with the hand and not from one whole size to the next.
        stage.Stretch(PullPose(ClientSize));
        if (pause == null) { pause = new() { Interval = 90 }; pause.Tick += (_, _) => Land(); }
        pause.Stop(); pause.Start();
    }
    // Who is playing keeps to the left margin, the pages to the middle, the tools to their margin and the corner to the edge.
    float[] MenuPoints(Size size)
    {
        float u = DpiFor(size) / 96f, wide = size.Width / u, margin = (wide - WidthFor(size)) / 2;
        return [margin * u, size.Width / 2f, Math.Min(wide - margin + 6, wide - CornerRoom) * u, size.Width];
    }
    // The line a page grows around: the middle of the orb, or its largest button. A list hangs from the menu.
    float Heart(int top)
    {
        if (!DockPage) return top;
        float at = host.Top + body.Top;
        if (body.Globe is { } globe) return at + globe.Top + globe.Height / 2f;
        return body.Controls.OfType<ActionButton>().MaxBy(b => b.Width * b.Height) is { } b ? at + b.Top + b.Height / 2f : top + (Extent.Height - top - dock.Height) / 2f;
    }
    // Below an orb the words grow around their button. Orb and words stand a little closer together in a low window.
    (float Waist, float Foot) Verse()
    {
        if (!DockPage || body.Globe is not { } globe || body.Controls.OfType<ActionButton>().Where(b => b.Top >= globe.Bottom).MaxBy(b => b.Width * b.Height) is not { } b) return (0, 0);
        float at = host.Top + body.Top;
        return (at + globe.Bottom, at + b.Top + b.Height / 2f);
    }
    // The columns where the groups of the menu end, the points they hold on to and the row where only the stone is left.
    (int[] Ends, float[] Points, int Floor, int Who) Groups()
    {
        var pages = nav.Controls.OfType<ActionButton>().Where(b => b.Kind is "nav" or "navOn").ToArray();
        var tools = nav.Controls.Cast<Control>().Where(c => c.Left > pages.Max(b => b.Right) - 2).ToArray();
        int first = pages.Min(b => b.Left), last = pages.Max(b => b.Right), end = corner.Length > 0 ? corner[0].Left : Extent.Width;
        return ([first, tools.Length > 0 ? tools.Min(c => c.Left) : last + 2, end, Extent.Width], MenuPoints(Extent), nav.Height - D(11),
            Math.Min(first, nav.Controls.OfType<ActionButton>().Where(b => b.Kind is "who" or "brand").Select(b => b.Right).DefaultIfEmpty(0).Max()));
    }
    // The bar is painted without the stone, which belongs to the page or the tool above it.
    bool bareMenu;
    double relaid;
    void Relay(WindowMorph stage)
    {
        double begun = MotionClock.NowMs;
        plan = null; morphing = true;
        try
        {
            stage.Pulled = false; navFromKeyboard = true;
            Rebuild();
            held = Portrait(); stage.Hold(held); stage.Pulled = true; stage.BringToFront();
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
        relaid = MotionClock.NowMs;
        #if VERIFY_UI
        TestRelays.Add(relaid - begun);
        #endif
    }
    #if VERIFY_UI
    internal readonly List<double> TestRelays = [];
    #endif
    void Land()
    {
        pause?.Stop();
        if (IsDisposed || morph is not { Pulled: true } stage) return;
        // The page already stands behind its picture.
        if (laid == ClientSize) { plan = null; EndMorph(); return; }
        plan = null; morphing = true;
        try
        {
            stage.Pulled = false;
            navFromKeyboard = true;
            Rebuild();
            if (ActionButton.Motion) stage.Play(Portrait(), EndMorph, .7f, 220); else EndMorph();
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
    }

    // Set by a page that holds typed text, so a new layout starts from the same values.
    Action? keepForm;
    internal void Rebuild()
    {
        // The field the player types in keeps the caret.
        var field = ActiveControl as TextBox; int at = field == null ? -1 : Everything.OfType<TextBox>().ToList().IndexOf(field);
        var (start, length) = field == null ? (0, 0) : (field.SelectionStart, field.SelectionLength);
        keepForm?.Invoke(); RefreshPage();
        if (at >= 0 && Everything.OfType<TextBox>().ElementAtOrDefault(at) is { } next && next != field)
        {
            next.Select(); next.Select(Math.Min(start, next.TextLength), Math.Min(length, Math.Max(0, next.TextLength - start)));
        }
    }
}
