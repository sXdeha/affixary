using static Lens.Theme;
namespace Lens;

// Deliberate confirmation is required for changes to data or paid API consent.
internal static class OdakDialog
{
    internal static DialogResult Show(string message, string title, MessageBoxButtons buttons,
        MessageBoxIcon icon, MessageBoxDefaultButton initial) =>
        Show(null, message, title, buttons, icon, initial);

    internal static DialogResult Show(Form? owner, string message, string title = "Affixary",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton initial = MessageBoxDefaultButton.Button1)
    {
        #if VERIFY_UI
        if (Answer != null) return Answer(message, buttons);
        #endif
        using var prompt = Create(owner?.DeviceDpi ?? Application.OpenForms.OfType<Home>().FirstOrDefault()?.DeviceDpi ?? 96,
            message, title, buttons, icon, initial);
        return owner == null ? prompt.ShowDialog() : prompt.ShowDialog(owner);
    }

    #if VERIFY_UI
    internal static Func<string, MessageBoxButtons, DialogResult>? Answer;
    #endif

    internal static Form Create(int dpi, string message, string title, MessageBoxButtons buttons,
        MessageBoxIcon icon, MessageBoxDefaultButton initial)
    {
        bool choice = buttons != MessageBoxButtons.OK;
        var form = new Form
        {
            Text = title, AccessibleDescription = message, BackColor = Black, AutoScaleMode = AutoScaleMode.None,
            ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false
        };
        form.HandleCreated += (_, _) => Dark(form);
        var s = new Sheet(dpi, Black) { W = 428 };
        int D(int n) => s.Px(n);
        // Short questions stand centered on the page. A long one scrolls in a field of its own.
        int h = s.TextHeight(message, 420, 15) + 4, height = Math.Clamp(h, 24, 248);
        form.ClientSize = new Size(D(476), D(152 + height));
        s.Bounds = new Rectangle(D(24), D(22), D(428), D(124 + height));
        form.Controls.Add(s);
        Backdrop.Behind(form, s, 60, icon == MessageBoxIcon.Warning ? Obsidian.Sell : null);
        s.Headline(214, 0, 428, 24, (title, false));
        if (h <= height) s.CenterText(message, 214, 46, 420, 15, Soft);
        else s.Add(new TextBox
        {
            Text=message, ReadOnly=true, Multiline=true, BorderStyle=BorderStyle.None, BackColor=Black,
            ForeColor=Soft, Font=s.FontAt(15), TabStop=false, AccessibleName=title, ScrollBars=ScrollBars.Vertical
        }, 0, 46, 428, height);
        int top = height + 72;
        var accept = s.Button(choice ? Words.DialogAccept : Words.DialogDismiss, choice ? 220 : 144, top, 140,
            () => form.DialogResult = buttons == MessageBoxButtons.YesNo ? DialogResult.Yes : DialogResult.OK, "primary", 38);
        var cancel = choice ? s.Button(Words.Cancel, 68, top, 140,
            () => form.DialogResult = buttons == MessageBoxButtons.YesNo ? DialogResult.No : DialogResult.Cancel, "", 38) : accept;
        form.CancelButton = cancel;
        form.AcceptButton = initial == MessageBoxDefaultButton.Button2 ? cancel : accept;
        form.ActiveControl = (Control)form.AcceptButton;
        return form;
    }
}
