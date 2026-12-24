namespace Lens;

// A window that is pulled at its edge. The page grows and shrinks with it as one picture, nothing on it is taken apart
// meanwhile. When the hand rests or lets go, the page is laid out for the new size and takes over from the picture.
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

    void Pull()
    {
        var stage = morph;
        if (stage is not { Pulled: true })
        {
            // Everything still stands where it was laid out, the window is already larger or smaller.
            plan = laid;
            var before = stage?.Now() ?? Portrait();
            if (stage == null) stage = morph = new WindowMorph(this); else stage.Halt();
            stage.Pulled = true; stage.Hold(before);
        }
        int dpi = DpiFor(ClientSize);
        stage.Stretch(ClientSize, (float)Math.Round(WidthFor(ClientSize) * dpi / 96d), DockFor(ClientSize) / DockFor(laid));
        if (pause == null) { pause = new() { Interval = 150 }; pause.Tick += (_, _) => Land(); }
        pause.Stop(); pause.Start();
    }
    void Land()
    {
        pause?.Stop();
        if (IsDisposed || morph is not { Pulled: true } stage) return;
        var shown = stage.Shown();
        plan = null; morphing = true;
        try
        {
            stage.Cover(shown); stage.Pulled = false;
            navFromKeyboard = true;
            Rebuild();
            if (ActionButton.Motion) stage.Play(Portrait(), Bounds, Bounds, Size - ClientSize, EndMorph, .9f, 240); else EndMorph();
        }
        catch { morphing = false; EndMorph(); throw; }
        finally { morphing = false; }
    }

    // Set by a page that holds typed text, so a new layout starts from the same values.
    Action? keepForm;
    void Rebuild()
    {
        // The field the player types in keeps the caret.
        var field = ActiveControl as TextBox; int at = field == null ? -1 : body.Controls.OfType<TextBox>().ToList().IndexOf(field);
        var (start, length) = field == null ? (0, 0) : (field.SelectionStart, field.SelectionLength);
        keepForm?.Invoke(); RefreshPage();
        if (at >= 0 && body.Controls.OfType<TextBox>().ElementAtOrDefault(at) is { } next && next != field)
        {
            next.Select(); next.Select(Math.Min(start, next.TextLength), Math.Min(length, Math.Max(0, next.TextLength - start)));
        }
    }
}
