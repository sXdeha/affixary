using static Lens.Theme;
namespace Lens;

// Only created on an explicit preview command. Never polls the clipboard or visits a conversation.
internal sealed class DraftReview : Form
{
    readonly Session app;
    readonly bool changed;
    Sheet? sheet;
    ChoiceList? selection;
    TextBox? text;
    UniversalRequest[] rows = [];

    public DraftReview(Session owner, bool clipboardChanged)
    {
        app = owner; changed = clipboardChanged;
        Text = "Affixary  ·  " + Words.DraftPreview; BackColor = Black; ForeColor = White;
        StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        AutoScroll = true; KeyPreview = true;
        DarkScroll(this);
        Load += (_, _) => { Dark(this); LayoutView(); };
        DpiChanged += (_, _) => BeginInvoke(LayoutView);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }

    internal void LayoutView()
    {
        var s = new Sheet(DeviceDpi, Black) { W = 572 };
        int D(int n) => s.Px(n);
        var limit = Screen.FromControl(this).WorkingArea;
        ClientSize = new(Math.Min(D(628), limit.Width - D(30)), Math.Min(D(476), limit.Height - D(80)));
        sheet?.Dispose(); sheet = s;
        s.Bounds = new(D(24), D(18), D(572), D(440)); Controls.Add(s);

        Backdrop.Behind(this, s, 60, changed ? Obsidian.Sell : null);
        s.Headline(286, 0, 560, 24, (app.Service.Label + "  ·  " + Words.DraftPreview, false));

        selection = s.Add(new ChoiceList(Words.Draft) { Font = s.FontAt(13, false, true) }, 0, 46, 572, 30);
        s.Well(0, 86, 572, 248, Obsidian.InkSoft, true);
        text = s.Add(new TextBox
        {
            ReadOnly = true, Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None, Font = s.FontAt(12, false, true),
            BackColor = Obsidian.Recessed, ForeColor = Soft, AccessibleName = Words.DraftPreview
        }, 12, 96, 548, 228);
        DarkScroll(text);
        selection.SelectedIndexChanged += (_, _) =>
        {
            if (selection.SelectedIndex >= 0) text.Text = rows[selection.SelectedIndex].Prompt.ReplaceLineEndings("\r\n");
        };
        var note = s.Add(new Label
        {
            Text = changed ? Words.MovedDraft : Words.BridgeIntro, ForeColor = changed ? Warn : Muted,
            BackColor = Color.Transparent, UseMnemonic = false, Font = s.FontAt(12)
        }, 0, 346, 572, 36);
        void Copy(bool open)
        {
            if (selection.SelectedIndex < 0 || !app.CopyPending(rows[selection.SelectedIndex]))
            {
                note.Text = Words.ClipboardBusyTryAgain; note.ForeColor = Warn; return;
            }
            Close(); if (open) app.OpenChat();
        }
        s.Button(Words.CopyDraft, 244, 396, 142, () => Copy(false), "", 36);
        s.Button(Words.CopyOpen, 394, 396, 178, () => Copy(true), "primary", 36);
        RefreshList();
    }

    internal void RefreshList()
    {
        if (selection == null || selection.IsDisposed) return;
        int index = selection.SelectedIndex;
        var keep = index >= 0 ? rows[index] : null;
        rows = app.PendingDrafts.ToArray();
        selection.Options(rows.Select(row => string.Join(", ", row.Items.Select(i => i.Name)) + "  ·  " + row.Id[..6]).ToArray(),
            keep != null ? Math.Max(0, Array.IndexOf(rows, keep)) : 0);
    }
}
