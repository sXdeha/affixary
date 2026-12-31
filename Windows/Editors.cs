using static Lens.Theme;
namespace Lens;

internal sealed partial class Home
{
    // Every line has the same room on the left and on the right, and the panel the same room on all four sides.
    // Under a button that stands in the middle of the page the panel is centered as well.
    internal static AnimatedMenu BuildMenu(Action<int> choose, IEnumerable<string> values, int dpi, int least = 0, int current = -1)
    {
        int D(int n) => (int)Math.Round(n * dpi / 96d);
        var menu = new AnimatedMenu { Renderer = new LensMenuRenderer(), BackColor = Obsidian.Surface, ForeColor = White, ShowImageMargin = false, ShowCheckMargin = false };
        menu.Face(dpi);
        var lines = values.Select(v => v.Replace("&", "&&")).ToArray();
        int wide = lines.Select(v => TextRenderer.MeasureText(v, menu.Font, Size.Empty, TextFormatFlags.NoPadding).Width).DefaultIfEmpty(0).Max() + 2 * D(LensMenuRenderer.Inset);
        for (int j = 0; j < lines.Length; j++)
        {
            int id = j;
            var item = menu.Items.Add(lines[j], null, (_, _) => choose(id));
            item.AutoSize = false; item.Margin = Padding.Empty; item.Padding = Padding.Empty;
            item.Size = new Size(Math.Max(wide, least), D(32));
        }
        menu.Current = current >= 0 && current < menu.Items.Count ? menu.Items[current] : null;
        return menu;
    }
#if VERIFY_UI
    // A test picks an entry without a menu on the screen.
    internal static int? TestPick;
#endif
    internal static void Choose(Action<int> choose, IEnumerable<string> values, Control anchor, bool centered = false, int current = -1)
    {
#if VERIFY_UI
        if (TestPick is int pick) { choose(pick); return; }
#endif
        int dpi = anchor.Parent is Sheet page ? page.ScaleDpi : anchor.DeviceDpi;
        var menu = BuildMenu(choose, values, dpi, centered ? D96(120, dpi) : 0, current);
        var parent = anchor.FindForm() as Control ?? anchor;
        menu.Closed += (_, _) =>
        {
            if (parent.IsHandleCreated && !parent.IsDisposed) parent.BeginInvoke(menu.Dispose);
            else menu.Dispose();
        };
        menu.Show(anchor, centered ? (anchor.Width - menu.PreferredSize.Width) / 2 : 0, anchor.Height);
        // The list opens on the line that is chosen, the keys go on from there.
        menu.Current?.Select();
    }
    static int D96(int n, int dpi) => (int)Math.Round(n * dpi / 96d);

    // The form in progress. Showing or hiding the optional part rebuilds the page around the same values.
    sealed record ProfileDraft(Dictionary<string, string> Values, string Plan, string Set, string Kind, bool Pending, bool Reviewing, bool Confirmed, string Before, Dictionary<string, string> Start, Dictionary<string, string> Other);
    ProfileDraft? profileDraft;
    bool profileMore;
    static readonly string[] MainTotals = ["Fire res", "Cold res", "Lightning res", "Chaos res", "Cap", "Life", "ES"];
    static readonly string[] MoreTotals = ["Str", "Dex", "Int", "Mana", "Armour", "Evasion", "Spirit"];
    static readonly string[] MoreFields = ["Act", "Area", "League", .. MoreTotals, "Notes"];

    static string Recorded(Profile p, string key) => key switch
    {
        "Level" => p.EffectiveLevel == 0 ? "" : p.EffectiveLevel.ToString(),
        "Cap" => p.Cap.ToString(),
        _ => p.Totals.TryGetValue(key, out int n) ? n.ToString() : ""
    };
    int Builds()
    {
        bool add = draft == S.Profiles.Count;
        var p = add ? new Profile { Name = Words.NewCharacter } : P;
        var kept = profileDraft; profileDraft = null;
        BuildTabs();
        body.Center(add ? Words.TheNewCharacterHasIndependent : Words.ProfileFormHint, 0, 48, W, 20, 14, Soft);

        var who = body.Button(add ? Words.Cancel : Short(P.Name, 18) + "   ▾", 0, 76, 180, () => { }, "", 30);
        who.Click += (_, _) => { if (add) Go(3); else Choose(Switch, S.Profiles.Select(x => x.Name), who, current: S.Index); };
        body.Button(Words.AddProfile, 188, 76, 112, () => { draft = S.Profiles.Count; RefreshPage(); }, "", 30);
        if (!add && S.Profiles.Count > 1) body.Button(Words.Remove, 308, 76, 88, () =>
        {
            if (OdakDialog.Show(this, P.Name + Words.AndAllRecordedGearConfirm, Words.RemoveProfile, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                int removed = S.Index;
                S.Index = 0; S.Profiles.RemoveAt(removed); Switch(0);
            }
        }, "", 30);

        // Hidden fields stay in this map, so saving never depends on what is on screen.
        var values = kept?.Values ?? new Dictionary<string, string>
        {
            ["Name"] = p.Name, ["Class"] = p.Class, ["Ascendancy"] = p.Ascendancy,
            ["Level"] = Recorded(p, "Level"),
            ["Goal"] = p.PlanPending ? "" : p.Plan, ["Act"] = p.Act, ["Area"] = p.Area, ["League"] = p.League, ["Notes"] = p.Notes
        };
        if (kept == null)
            foreach (var k in MainTotals.Concat(MoreTotals)) values[k] = Recorded(p, k);
        // What the form showed at first, and the totals typed for the weapon set that is not shown.
        var start = kept?.Start ?? new Dictionary<string, string>(values);
        var other = kept?.Other ?? new Dictionary<string, string>();
        var boxes = new Dictionary<string, TextBox>();
        TextBox Input(string key, string title, int x, int y, int w, int length, bool mono = false, string? caption = null)
        {
            var box = boxes[key] = body.Field(title, values[key], x, y, w, length, false, mono, caption);
            box.TextChanged += (_, _) => values[key] = box.Text;
            return box;
        }
        void Put(string key, string value)
        {
            values[key] = value;
            if (boxes.TryGetValue(key, out var box)) box.Text = value;
        }

        // Cards behind the three groups of the form. The fields stand inside them.
        int pad = body.Pad, full = W;
        body.Pad += body.Px(16); body.W -= 32;
        body.Card(-16, 112, full, 138);
        body.Card(-16, 258, full, 96);
        int second = (W + 12) / 3, third = (W + 12) * 2 / 3;
        Input("Name", Words.Name, 0, 122, second - 12, 32);
        Input("Class", "Class", second, 122, third - second - 12, 32);
        Input("Ascendancy", "Ascendancy", third, 122, W - third, 48);
        Input("Level", p.LastLogLevel > p.Level ? "Log " + p.LastLogLevel : "Level", 0, 186, 85, 3, true);

        string plan = kept?.Plan ?? p.Plan, set = kept?.Set ?? p.Set, kind = kept?.Kind ?? (p.PlanPending ? "" : p.Scoring);
        bool pending = kept?.Pending ?? p.PlanPending;
        string beforeEdit = kept?.Before ?? LiveBuild.Signature(p);
        // The weapon set belongs to a few builds only, so it sits with the optional part unless it is in use.
        int side = profileMore || set != "I" ? 130 : 0;
        var goalBox = Input("Goal", Words.BuildGoal, 97, 186, W - 329 - side, 80);
        var scoring = body.Button("", W - 222 - side, 208, 110, () => { }, "", 30);
        body.FieldName(Words.PlanKind, W - 222 - side, 186, 110);
        void ShowKind()
        {
            int id = Array.IndexOf(Profile.Kinds, Profile.KindOf(goalBox.Text.Trim(), kind));
            string now = id < 0 ? Words.PlanKindChoose : Words.PlanKinds[id];
            scoring.Text = now + "  ▾"; scoring.AccessibleName = Words.PlanKind + "   " + now;
        }
        ShowKind();
        scoring.Click += (_, _) => Choose(id =>
        {
            kind = Profile.Kinds[id];
            // A preset states its own scoring. Another choice means the matching preset.
            if (Profile.KindOf(goalBox.Text.Trim(), kind) != kind) goalBox.Text = Profile.Plans[id + 2];
            ShowKind();
        }, Words.PlanKinds, scoring, current: Array.IndexOf(Profile.Kinds, Profile.KindOf(goalBox.Text.Trim(), kind)));
        goalBox.TextChanged += (_, _) =>
        {
            var text = goalBox.Text.Trim();
            if (text != "") { plan = text; pending = false; }
            // Editing a preset keeps its scoring.
            if (Profile.Plans.Contains(text)) kind = Profile.KindOf(text, kind);
            ShowKind();
        };
        var model = body.Button((Words.English ? "Presets" : "Şablon") + "  ▾", W - 102 - side, 208, 102, () => { }, "", 30);
        model.Click += (_, _) => Choose(id =>
        {
            pending = false; plan = Profile.Plans[id]; goalBox.Text = plan;
            // Two presets belong to one Class. The others say nothing about it, and a typed Class is never erased.
            if (id < 2 && values["Class"].Trim() is "" or "Ranger" or "Monk")
            {
                Put("Class", id == 0 ? "Monk" : "Ranger");
                Put("Ascendancy", id == 0 ? "Acolyte of Chayula" : "Deadeye");
            }
        }, Profile.Plans, model, current: Array.IndexOf(Profile.Plans, goalBox.Text.Trim()));
        if (side > 0) body.FieldName("Weapon set", W - 118, 186, 118);
        var swap = body.Button("Set " + set, W - 118, 208, 118, () => { }, "", 30);
        swap.Visible = side > 0;

        body.Label(Words.ResistanceForm, 0, 268, W - 162);
        int span = (W + 12) / 5;
        void Totals(string[] keys, int y, int row)
        {
            int At(int i) => i * (W + 12) / row;
            for (int i = 0; i < keys.Length; i++) Input(keys[i], keys[i], At(i % row), y + i / row * 64, At(i % row + 1) - At(i % row) - 12, 7, true, keys[i].Replace(" res", "")); // The card says Resistance.
        }
        Totals(MainTotals, 292, MainTotals.Length);

        bool reviewing = kept?.Reviewing ?? false;
        ObsidianCheck? confirm = null;
        void Rebuild(bool open)
        {
            profileMore = open;
            keepForm!();
            RefreshPage();
        }
        keepForm = () => profileDraft = new(values, plan, set, kind, pending, reviewing, confirm?.Checked == true, beforeEdit, start, other);
        if (p.LastSheet.Count > 0 && !add) body.Button(Words.LoadPrevious, W - 150, 264, 150, () =>
        {
            reviewing = true;
            bool hidden = false;
            foreach (var k in MainTotals.Concat(MoreTotals))
            {
                if (k == "Cap" || values[k] != "" || !p.LastSheet.TryGetValue(k, out var value)) continue;
                Put(k, value.ToString());
                hidden |= !boxes.ContainsKey(k);
            }
            // Restored totals have to be compared with the game, so none of them may stay out of sight.
            if (hidden) Rebuild(true);
        }, "", 26);

        int y = 358;
        var more = body.Button(Words.ProfileMore(profileMore), -16, y + 8, 190, () => { }, "", 30);
        more.Click += (_, _) =>
        {
            Rebuild(!profileMore);
            body.Controls.OfType<ActionButton>().FirstOrDefault(b => b.AccessibleName == Words.ProfileMore(profileMore))?.Select();
        };
        var summary = body.Add(new EdgeLabel
        {
            Font = body.FontAt(12), ForeColor = Muted, BackColor = Color.Transparent, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft
        }, 186, y + 8, W - 186, 30);
        void ShowSummary() => summary.Text = profileMore ? "" : Words.ProfileMoreHint(MoreFields.Count(k => values[k].Trim() != ""));
        ShowSummary();
        y += 48;
        if (profileMore)
        {
            body.Card(-16, y - 8, full, 264);
            Input("Act", "Act", 0, y, 110, 20);
            Input("Area", "Area", 122, y, (W - 134) / 2, 50);
            Input("League", "League", 134 + (W - 134) / 2, y, (W - 134) / 2, 50);
            Totals(MoreTotals, y + 64, 5);
            Input("Notes", Words.PrivateNotesManageSkillsIn, 0, y + 192, W, 260);
            y += 266;
        }
        swap.Click += (_, _) =>
        {
            set = set == "I" ? "II" : "I"; swap.Text = "Set " + set;
            // The totals of one set say nothing about the other. Pressing again brings them back.
            foreach (var k in MainTotals.Concat(MoreTotals))
            {
                if (k == "Cap") continue;
                string shown = values[k];
                Put(k, other.GetValueOrDefault(k, "")); other[k] = shown;
            }
            ShowSummary();
        };
        body.Pad = pad; body.W = full;
        confirm = body.Check(Words.IVerifiedTheseTotalsOn, kept?.Confirmed ?? false, 0, y, W);
        y += 34;

        void SaveBuild()
        {
            int lvl = 0;
            string name = values["Name"].Trim(), cls = values["Class"].Trim(), level = values["Level"];
            if (name == "" || (p.Class != "" && cls == "") || S.Profiles.Any(x => x != p && string.Equals(name, x.Name, StringComparison.OrdinalIgnoreCase)))
            {
                OdakDialog.Show(this, Words.EnterAUniqueNameAnd); return;
            }
            if (level != "" && (!int.TryParse(level, out lvl) || lvl < 1 || lvl > 100))
            {
                OdakDialog.Show(this, Words.LeaveLevelBlankOrEnter); return;
            }
            var stats = new Dictionary<string, int>(); int cap = 75;
            foreach (var k in MainTotals.Concat(MoreTotals))
            {
                string text = values[k];
                if (text.Trim() == "" && k != "Cap") continue;
                if (!int.TryParse(text, out int value) || value > (Item.Res.Contains(k) ? 999 : 999999) || value < (Item.Res.Contains(k) ? -999 : 0) || k == "Cap" && value is < 1 or > 90)
                {
                    if (!boxes.ContainsKey(k)) Rebuild(true);
                    OdakDialog.Show(this, k + Words.RequiresAWholeNumberCap); return;
                }
                if (k == "Cap") cap = value; else stats[k] = value;
            }
            if (reviewing && !confirm.Checked)
            {
                OdakDialog.Show(this, Words.CompareRestoredTotalsWithYour); return;
            }
            if (!add && beforeEdit != LiveBuild.Signature(p))
            {
                // Gear or a Level arrived while the form was open. What was typed stays, the rest follows the character.
                foreach (var k in MainTotals.Concat(MoreTotals).Append("Level"))
                {
                    // The totals of the set in use may be the ones out of sight. Level and the maximum belong to both.
                    string now = Recorded(p, k); var held = set == p.Set || k is "Level" or "Cap" ? values : other;
                    if (held.GetValueOrDefault(k, "") == start[k]) held[k] = now;
                    start[k] = now;
                }
                beforeEdit = LiveBuild.Signature(p);
                Rebuild(profileMore);
                OdakDialog.Show(this, Words.BuildChangedWhileTyping); return;
            }
            if (!p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
               !p.Class.Equals(cls, StringComparison.OrdinalIgnoreCase))
            {
                p.LastLogLevel = 0; p.Progress = null;
            }
            // A new character may carry the name of an old one. A lower Level that was typed counts until the game logs another.
            if (level != start["Level"] && lvl > 0 && lvl < p.EffectiveLevel) { p.LastLogLevel = 0; p.Progress = null; }
            bool recalibrate = confirm.Checked || stats.Count != p.Totals.Count || stats.Any(k => !p.Totals.TryGetValue(k.Key, out var v) || v != k.Value);
            if (recalibrate || p.Set != set) p.Undo.Clear();
            string typedPlan = values["Goal"].Trim();
            if (typedPlan != "") { plan = typedPlan; pending = false; }
            p.Name = name; p.Class = cls; p.Ascendancy = values["Ascendancy"].Trim();
            p.Act = values["Act"].Trim(); p.Area = values["Area"].Trim(); p.League = values["League"].Trim(); p.Level = lvl;
            p.Set = set; p.Cap = cap; p.Notes = values["Notes"].Trim(); p.Plan = plan; p.PlanPending = pending;
            p.PlanKind = pending || Profile.Plans.Contains(plan) ? "" : kind;
            p.Totals = stats;
            if (recalibrate)
            {
                p.Carried.Clear();
                p.SheetAt = DateTimeOffset.UtcNow; p.SheetDerived = false; p.SheetLevel = p.EffectiveLevel;
                if (stats.Count > 0) p.LastSheet = new(stats);
            }
            if (add) { S.Profiles.Add(p); Switch(S.Profiles.IndexOf(p)); }
            else { app.Reset(); if (app.Save()) { app.LinkProgress(); Go(7); } }
        }
        body.Button(Words.SaveProfile, W - 134, 76, 134, SaveBuild, "primary", 30);
        // The long form needs a second button at its end. The short one keeps both ends in view.
        if (profileMore) body.Button(Words.SaveProfile, W - 134, y, 134, SaveBuild, "primary", 30);
        if (side > 0) body.Txt(Words.SwitchingSetsClearsTotals, 0, y + 2, W - 146, 11, Muted);
        return y + (profileMore ? 44 : side > 0 ? 30 : 4);
    }

    // Sensitive AI credential edits live in a separate draft requiring explicit confirmation.
    sealed class ApiDraft
    {
        internal string ProviderId = "";
        internal string Model = "";
        internal string Key = "";
        internal bool ModelEdited, KeyEdited, PendingApi;
        internal bool Dirty => ModelEdited || KeyEdited;
        internal void Reset(string providerId)
        {
            ProviderId = providerId;
            Model = "";
            Key = "";
            ModelEdited = false;
            KeyEdited = false;
            PendingApi = false;
        }
    }

    ApiDraft? apiDraft;
    string settingsNote = "";
    bool settingsMore;
    bool settingsWarn;

    internal int SettingsCategory => Page == 4 ? settingsCategory : -1;
    internal bool HasPendingApiDraft => Page == 4 && apiDraft != null && (apiDraft.Dirty || apiDraft.PendingApi);

    internal void OpenSettings(int category)
    {
        int next = Math.Clamp(category, 0, 5);
        if (Page != 4)
        {
            wanted = next; Go(4);
            return;
        }
        if (settingsCategory != next)
        {
            pendingStageKind = StageTransitionKind.SettingsTab; pendingStageDir = next > settingsCategory ? 1 : -1;
            settingsCategory = next;
            settingsNote = "";
            settingsWarn = false;
            RefreshPage();
        }
    }

    internal void StartSetup()
    {
        if (Page != 4) return;
        apiDraft ??= new() { ProviderId = S.ProviderId };
        apiDraft.PendingApi = true;
        if (settingsCategory != 1) { pendingStageKind = StageTransitionKind.SettingsTab; pendingStageDir = settingsCategory < 1 ? 1 : -1; }
        settingsCategory = 1;
        RefreshPage();
        body.Controls.OfType<ActionButton>().FirstOrDefault(b => b.AccessibleName == Words.PickModel)?.PerformClick();
    }

    void OpenLink(string link)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            OdakDialog.Show(this, Words.OpenFailed);
        }
    }

    int Settings()
    {
        var api = apiDraft ??= new() { ProviderId = S.ProviderId };
        // A service without a key is only looked at. The one in use goes on until a key for the new one is saved.
        if (api.ProviderId != S.ProviderId && !api.PendingApi) api.Reset(S.ProviderId);

        bool sidePreview = settingsCategory == 2 && W >= (Compact ? 600 : 712), slim = sidePreview && Compact;
        // Rows stay close enough to their switches to be read as one line in a wide window.
        int paneW = sidePreview ? Math.Max(slim ? 372 : 402, W * 54 / 100) : Math.Min(W, 720), paneX = sidePreview ? 0 : (W - paneW) / 2;

        void SelectCategory(int index)
        {
            if (index == settingsCategory) return;
            pendingStageKind = StageTransitionKind.SettingsTab;
            pendingStageDir = index > settingsCategory ? 1 : -1;
            settingsCategory = index; settingsMore = false;
            if (!settingsWarn) settingsNote = "";
            RefreshPage();
        }

        string[] categories = [Words.SettingsCatGeneral, Words.SettingsCatAi, Words.SettingsCatOverlay,
            Words.SettingsCatGame, Words.SettingsCatShortcuts, Words.SettingsCatSystem];
        const int header = 48;
        Tabs("settings", 0, categories, settingsCategory, SelectCategory, 38);

        // Category header
        var (catTitle, catSub) = settingsCategory switch
        {
            1 => (Words.SettingsCatAi, Words.SettingsSubAi),
            2 => (Words.SettingsCatOverlay, Words.SettingsSubOverlay),
            3 => (Words.SettingsCatGame, Words.SettingsSubGame),
            4 => (Words.SettingsCatShortcuts, Words.SettingsSubShortcuts),
            5 => (Words.SettingsCatSystem, Words.SettingsSubSystem),
            _ => (Words.SettingsCatGeneral, Words.SettingsSubGeneral)
        };

        string statusText = settingsNote != ""
            ? settingsNote
            : settingsCategory == 1 && (api.Dirty || api.PendingApi) ? Words.SettingsPendingConfirm : "";
        Color statusColor = settingsWarn || (settingsNote == "" && (api.Dirty || api.PendingApi)) ? Warn : Mint;
        var statusLabel = body.Add(new EdgeLabel
        {
            Text = statusText != "" ? statusText : catSub, BackColor = Color.Transparent, ForeColor = statusText != "" ? statusColor : Muted,
            TextAlign = ContentAlignment.MiddleCenter, Font = body.FontAt(14), UseMnemonic = false, AutoEllipsis = true
        }, 0, header + 4, W, 22);
        void ShowStatus(string text, bool warn)
        {
            if (statusLabel.IsDisposed) return;
            statusLabel.Text = text;
            statusLabel.ForeColor = warn ? Warn : Mint;
        }

        // Rows that belong together share one card. A line stands only between two of them.
        int cardTop = -1;
        bool firstRow = true;
        void Open(int at) { cardTop = at; firstRow = true; paneX += 20; paneW -= 40; body.Mark(at); }
        void Close(ref int at)
        {
            if (cardTop < 0) return;
            paneX -= 20; paneW += 40; at += 4;
            body.Card(paneX, cardTop, paneW, at - cardTop);
            cardTop = -1; at += 14;
        }

        // Auto-save transaction helper for non-sensitive preferences
        bool AutoSave(Action apply, Action? rollback = null, bool changeProgress = false, bool changeMode = false,
            bool languagesChanged = false, bool rebind = false, bool failOnBindError = false, bool? manualForBind = null,
            string? note = null, bool refresh = true, string? newKey = null)
        {
            apply();
            // Seen at once and written when the switch has arrived. Only then the page says that it is kept.
            if (!refresh && !rebind && !changeMode && !languagesChanged && app.SaveSoon(apply, () => { app.ResumeSending(); settingsNote = note ?? Words.SettingsSaved; settingsWarn = false; ShowStatus(settingsNote, false); }))
            {
                if (!S.AutoCopy) app.StopSending();
                app.ApplyPreferences();
                if (changeProgress) app.ConfigureProgress();
                app.Capture.Apply();
                return true;
            }
            if (rebind && !app.Bind(manualForBind) && failOnBindError && (newKey == null || app.TakenKeys.Contains(newKey)))
            {
                string error = app.KeyError;
                rollback?.Invoke();
                app.Bind();
                settingsNote = error != "" ? error : Words.ShortcutsMustDiffer;
                settingsWarn = true;
                ShowStatus(settingsNote, true);
                if (refresh) RefreshPage();
                return false;
            }
            if (!app.Save())
            {
                if (rebind) app.Bind();
                return false;
            }
            if (changeMode) app.ClearConversation();
            else if (!S.AutoCopy) app.StopSending();
            if (languagesChanged) { navState = default; app.LocaleChanged(); }
            app.ApplyPreferences();
            if (changeProgress) app.ConfigureProgress();
            app.Capture.Apply();
            if (changeMode) { app.Reset(); app.LoadRoute(); }
            app.ResumeSending();
            settingsNote = note ?? Words.SettingsSaved;
            settingsWarn = false;
            ShowStatus(settingsNote, false);
            if (refresh) RefreshPage();
            return true;
        }

        // Explicit confirmation save for sensitive AI credentials
        bool SaveApiCredentials(string providerId, string model, string key, bool enableApi)
        {
            if (!Provider.ModelOk(model) || !Provider.KeyOk(key))
            {
                settingsNote = Words.KeyInvalid;
                settingsWarn = true;
                RefreshPage();
                return false;
            }
            var prior = app.GetCredential(providerId);
            if (!app.SaveCredential(providerId, model, key, false))
            {
                settingsNote = Words.KeyError120;
                settingsWarn = true;
                RefreshPage();
                return false;
            }
            string oldProvider = S.ProviderId;
            bool oldChat = S.ChatMode, oldApi = S.UseApi;
            S.ProviderId = providerId;
            // The button says that sending starts, so pressing it is the consent for this service.
            string oldSend = S.AutoSend;
            if (enableApi) { S.ChatMode = true; S.UseApi = true; S.AutoSend = providerId; app.Consent(); }
            if (!app.Save())
            {
                app.SaveCredential(providerId, prior?.Model ?? "", prior?.Secret ?? "", prior == null);
                S.ProviderId = oldProvider; S.ChatMode = oldChat; S.UseApi = oldApi; S.AutoSend = oldSend;
                app.LoadRoute(); app.Bind();
                return false;
            }
            app.ClearConversation();
            app.ApplyPreferences();
            app.Capture.Apply();
            app.Reset();
            app.LoadRoute();
            app.Bind(S.ChatMode && !S.UseApi);
            app.ResumeSending();
            api.Reset(providerId);
            settingsNote = app.AutoAsk ? Words.SavedAndSending : Words.SettingsSaved;
            settingsWarn = false;
            RefreshPage();
            return true;
        }

        // Layout helpers for clean Left (Title + Desc) | Right (Control) rows
        int MeasureWrapped(string text, int widthPx, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var sz = TextRenderer.MeasureText(text, font, new Size(Math.Max(40, body.Px(widthPx)), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            return Math.Max(18, Logical(sz.Height) + 2);
        }

        int Row(int y, string title, string desc, int controlWidth, Action<int, int, int> placeControl, bool enabled = true)
        {
            if (!firstRow) body.Rect(paneX, y, paneW, 1, Hairline); else y += 4;
            firstRow = false;
            // Compact view keeps the names. The explanation moves to a hint over the control.
            string hint = "";
            if (Compact && controlWidth > 0) { hint = desc; desc = ""; }
            int placed = body.Controls.Count;
            int textW = Math.Max(140, paneW - controlWidth - 20);
            int descH = desc == "" ? 0 : MeasureWrapped(desc, textW, body.FontAt(Odak.Note));
            int contentH = desc == "" ? 22 : 21 + 3 + descH;
            // The first page has the most lines. It fits into the window as it opens.
            int rowH = Math.Max(Compact ? 40 : 48, contentH + (settingsCategory == 0 ? 13 : 18));
            int textTop = y + (rowH - contentH) / 2;

            body.Txt(title, paneX, textTop, textW, Odak.Body, enabled ? White : Dim, true, 21);
            if (desc != "")
                body.Wrapped(desc, body.FontAt(Odak.Note), new Rectangle(body.Px(paneX), body.Px(textTop + 23), body.Px(textW), body.Px(descH + 4)), enabled ? Soft : Dim);

            int ctrlX = paneX + paneW - controlWidth;
            placeControl(ctrlX, y, rowH);
            for (int i = placed; hint != "" && i < body.Controls.Count; i++)
                if (string.IsNullOrEmpty(hints.GetToolTip(body.Controls[i]))) hints.SetToolTip(body.Controls[i], hint);

            return y + rowH;
        }

        int SwitchRow(int y, string title, string desc, bool value, Action<bool> onToggle, bool enabled = true, Action<ObsidianSwitch>? created = null)
        {
            return Row(y, title, desc, 46, (cx, ry, rh) =>
            {
                var sw = body.Switch(title, value, cx + 2, ry + (rh - 26) / 2);
                sw.Enabled = enabled;
                sw.CheckedChanged += (_, _) => onToggle(sw.Checked);
                created?.Invoke(sw);
            }, enabled);
        }

        ActionButton[] Segmented(int x, int y, int width, string[] labels, int activeIndex, Action<int> onPick, bool enabled = true, bool liveUpdate = false) =>
            body.Choices(settingsCategory + labels[0] + y, x, y, width, labels, activeIndex, onPick, 32, null, liveUpdate, enabled);

        int y = header + 40;
        if (settingsCategory is 0 or 3) Open(y);
        // Options most players never touch stay behind one line.
        bool More(ref int at)
        {
            Close(ref at);
            body.Button(Words.MoreOptions(settingsMore), paneX + (paneW - 180) / 2, at - 4, 180, () => { settingsMore = !settingsMore; RefreshPage(); }, "", 30);
            at += 38;
            if (settingsMore) Open(at);
            return settingsMore;
        }

        switch (settingsCategory)
        {
            case 0: // General
            {
                int langW = Math.Min(190, paneW - 180);
                y = Row(y, Words.AppLanguage, Words.DescUiLanguage, langW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, langW, Words.Languages.ToArray(), S.UiLanguage == "tr" ? 1 : 0, i =>
                    {
                        string next = i == 0 ? "en" : "tr";
                        string prev = S.UiLanguage;
                        AutoSave(() => S.UiLanguage = next, () => S.UiLanguage = prev, languagesChanged: true);
                    });
                });

                y = Row(y, Words.ReplyLocale, Words.DescReplyLanguage, langW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, langW, Words.Languages.ToArray(), S.ReplyLanguage == "tr" ? 1 : 0, i =>
                    {
                        string next = i == 0 ? "en" : "tr";
                        string prev = S.ReplyLanguage;
                        AutoSave(() => S.ReplyLanguage = next, () => S.ReplyLanguage = prev, languagesChanged: true);
                    });
                });

                y = Row(y, Words.FontTitle, Words.DescFont, langW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, langW, [Words.FontBook, Words.FontPlain], Obsidian.Booked ? 0 : 1, i =>
                    {
                        string next = i == 0 ? "book" : "sans";
                        if (IsHandleCreated && Visible) BeginInvoke(() => SetFace(next)); else SetFace(next);
                    });
                });

                int accentW = Obsidian.Accents.Length * 32 - 6;
                y = Row(y, Words.AccentColor, Words.DescAccentColor, accentW, (cx, ry, rh) =>
                {
                    int sy = ry + (rh - 26) / 2;
                    for (int i = 0; i < Obsidian.Accents.Length; i++)
                    {
                        var preset = Obsidian.Choices[i];
                        bool isCur = Obsidian.AccentId == preset.Id;
                        string name = Words.AccentName(preset.Id);
                        var sw = body.Add(new AccentSwatch(preset.Primary, isCur, name, () =>
                        {
                            if (isCur) return;
                            if (IsHandleCreated && Visible) BeginInvoke(() => SetAccent(preset.Id)); else SetAccent(preset.Id);
                        }), cx + i * 32, sy, 26, 26);
                        hints.SetToolTip(sw, name);
                    }
                });

                y = SwitchRow(y, Words.TitleCompact, Words.DescCompact, Compact, next =>
                {
                    if (IsHandleCreated && Visible) BeginInvoke(() => SetCompact(next)); else SetCompact(next);
                });

                bool? startup = Session.Startup;
                if (startup.HasValue)
                {
                    y = SwitchRow(y, Words.OpenOnLogin, Words.DescStartup, startup.Value, next =>
                    {
                        try
                        {
                            Session.StartupSet(next);
                            settingsNote = Words.SettingsSaved;
                            settingsWarn = false;
                            ShowStatus(settingsNote, false);
                        }
                        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                        {
                            settingsNote = Words.StartupSettingUnavailable;
                            settingsWarn = true;
                            ShowStatus(settingsNote, true);
                        }
                    });
                }
                else
                {
                    y = Row(y, Words.OpenOnLogin, Words.StartupSettingUnavailable, 0, (_, _, _) => { }, enabled: false);
                }
                y = Row(y, Words.UpdatesTitle, app.UpdateLine, 120, (cx, ry, rh) =>
                {
                    updateRow = body.Button(app.UpdateButton, cx, ry + (rh - 30) / 2, 120, app.PressUpdate, app.Offer != null ? "primary" : "", 30);
                });
                break;
            }

            case 1: // AI (Unified Provider, Method, Model, API Connection Status)
            {
                bool viewingStats = !S.ChatMode && !api.PendingApi;
                bool viewingApi = api.PendingApi || (S.ChatMode && S.UseApi);
                bool viewingManual = !viewingStats && !viewingApi;
                var provider = Provider.Find(api.PendingApi ? api.ProviderId : S.ProviderId) ?? Provider.All[0];
                var stored = app.GetCredential(provider.Id);
                bool hasStored = stored != null && Provider.ModelOk(stored.Model) && Provider.KeyOk(stored.Secret);
                bool hasActiveModel = hasStored || (app.Configured && provider.Id == app.Service.Id);
                string activeModel = stored?.Model ?? (app.Configured && provider.Id == app.Service.Id ? app.Model : "");

                // Unified status strip
                body.Card(paneX, y, paneW, 48, 24);
                Color dotColor = viewingStats ? Muted
                    : viewingManual ? Mint
                    : (api.Dirty || api.PendingApi || !app.Configured) ? Warn
                    : app.Connection == Words.ApiSuccess ? Mint : Soft;
                body.Dot(paneX + 20, y + 20, 8, dotColor);

                string summaryTitle = viewingStats
                    ? Words.StatsMode
                    : viewingApi ? provider.Label + "  ·  API" : provider.Label;
                string summaryRight = viewingStats ? Words.StatsOnlyStatus
                    : viewingManual ? Words.ManualTransfer
                    : api.Dirty || api.PendingApi ? Words.SettingsPendingConfirm
                    : app.Configured ? (app.Model + "  ·  " + app.Connection)
                    : Words.ApiSetupNeeded;

                int rightStatusW = Math.Min(paneW - 210, 340);
                body.Txt(summaryTitle, paneX + 38, y + 12, paneW - rightStatusW - 60, 14, White, true, 24);
                body.Txt(summaryRight, paneX + paneW - rightStatusW - 20, y + 12, rightStatusW, 12,
                    viewingApi && (api.Dirty || api.PendingApi || !app.Configured) ? Warn : viewingApi && app.Connection == Words.ApiSuccess ? Mint : Soft,
                    false, 24, right: true, foot: body.Foot(14, 24, true));
                y += 60;
                Open(y);

                // Row 1: Evaluation Method
                int methodW = Math.Clamp(paneW - 210, 264, 336);
                string methodHint = viewingStats ? (Words.English?"Compare stats without sending any data.":"Veri göndermeden yalnızca değerleri karşılaştır.")
                    : viewingApi ? (Words.English?"Send items directly using your API key.":"Kendi API anahtarınla doğrudan gönder.")
                    : (Words.English?"Paste the draft into chat yourself.":"Taslağı kendin sohbete yapıştır.");
                y = Row(y, Words.Method, methodHint, methodW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, methodW, [Words.ManualTransfer, "API", Words.StatsMode],
                        viewingStats ? 2 : viewingApi ? 1 : 0, i =>
                    {
                        if (i == 0)
                        {
                            string prevId = S.ProviderId;
                            api.Reset(provider.Id);
                            if (S.ChatMode && !S.UseApi && provider.Id == prevId) { RefreshPage(); return; }
                            bool prevChat = S.ChatMode, prevApi = S.UseApi;
                            AutoSave(() => { S.ProviderId = provider.Id; S.ChatMode = true; S.UseApi = false; },
                                () => { S.ProviderId = prevId; S.ChatMode = prevChat; S.UseApi = prevApi; },
                                changeMode: true, rebind: true, manualForBind: true);
                        }
                        else if (i == 2)
                        {
                            api.Reset(S.ProviderId);
                            if (!S.ChatMode) { RefreshPage(); return; }
                            bool prevChat = S.ChatMode, prevApi = S.UseApi;
                            AutoSave(() => { S.ChatMode = false; S.UseApi = false; },
                                () => { S.ChatMode = prevChat; S.UseApi = prevApi; },
                                changeMode: true, rebind: true, manualForBind: false);
                        }
                        else // API
                        {
                            if (hasActiveModel)
                            {
                                api.Reset(S.ProviderId);
                                bool prevChat = S.ChatMode, prevApi = S.UseApi;
                                AutoSave(() => { S.ChatMode = true; S.UseApi = true; },
                                    () => { S.ChatMode = prevChat; S.UseApi = prevApi; },
                                    changeMode: true, rebind: true, manualForBind: false);
                            }
                            else
                            {
                                api.Reset(provider.Id);
                                api.PendingApi = true;
                                settingsNote = "";
                                settingsWarn = false;
                                RefreshPage();
                            }
                        }
                    });
                });

                if (viewingStats)
                {
                    // Stats-only: hide irrelevant provider and API options completely
                    Close(ref y);
                    y = body.CenterText(Words.OfflineStats, W / 2, y, paneW - 40, 13, Muted) + 12;
                    break;
                }

                // Row 2: AI Provider (only shown when Manual or API is selected)
                int provW = Math.Clamp(paneW - 220, 222, 264);
                int provIndex = Math.Max(0, Array.FindIndex(Provider.All, p => p.Id == provider.Id));
                y = Row(y, Words.LabelProvider, Words.DescProvider, provW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, provW, Provider.All.Select(p => p.Label).ToArray(), provIndex, i =>
                    {
                        string nextId = Provider.All[i].Id;
                        if (nextId == provider.Id) return;
                        string prevId = S.ProviderId;
                        bool prevChat = S.ChatMode, prevApi = S.UseApi;
                        var nextCred = app.GetCredential(nextId);
                        bool nextHasCred = nextCred != null && Provider.ModelOk(nextCred.Model) && Provider.KeyOk(nextCred.Secret);

                        api.Reset(nextId);
                        if (viewingApi)
                        {
                            if (nextId == prevId && prevApi) RefreshPage();
                            else if (nextHasCred)
                            {
                                AutoSave(() => { S.ProviderId = nextId; S.ChatMode = true; S.UseApi = true; },
                                    () => { S.ProviderId = prevId; S.ChatMode = prevChat; S.UseApi = prevApi; },
                                    changeMode: true, rebind: true, manualForBind: false);
                            }
                            else
                            {
                                api.PendingApi = true;
                                settingsNote = "";
                                settingsWarn = false;
                                RefreshPage();
                            }
                        }
                        else
                        {
                            AutoSave(() => { S.ProviderId = nextId; S.ChatMode = true; S.UseApi = false; },
                                () => { S.ProviderId = prevId; S.ChatMode = prevChat; S.UseApi = prevApi; },
                                changeMode: true, rebind: true, manualForBind: true);
                        }
                    });
                });

                if (viewingManual)
                {
                    // Manual transfer contextual row (zero API clutter)
                    y = Row(y, Words.ShortcutHint(S.WebKey, S.ImportKey), Words.DescManualFlow, 152, (cx, ry, rh) =>
                    {
                        body.Button(Words.EditShortcuts, cx, ry + (rh - 30) / 2, 152, () => SelectCategory(4), "", 30);
                    });
                    break;
                }

                // API contextual section (only for the selected provider)
                void LaunchApiSetup()
                {
                    string initKey = api.KeyEdited ? api.Key : stored?.Secret ?? "";
                    string initModel = api.ModelEdited ? api.Model : stored?.Model ?? "";
                    using var form = new ApiSetup(provider, initKey, initModel);
                    if (form.ShowDialog(this) != DialogResult.OK || Page != 4) return;
                    SaveApiCredentials(provider.Id, form.Model, form.Key, enableApi: true);
                }

                const int sideW = 132;
                int fieldW = Math.Clamp(paneW - 230 - sideW, 180, 252);
                ActionButton? confirmBtn = null;

                void SyncConfirmButton()
                {
                    if (confirmBtn == null || confirmBtn.IsDisposed) return;
                    confirmBtn.Enabled = api.Dirty || api.PendingApi;
                }

                y = Row(y, Words.ApiKey, hasStored ? Words.DescApiKeyStored : Words.DescApiKeyEmpty, fieldW + sideW, (cx, ry, rh) =>
                {
                    if (!hasStored) body.Button(Words.CreateKey, cx, ry + (rh - 30) / 2, sideW - 10, () => OpenLink(provider.KeysUrl), "", 30);
                    var secret = body.InlineField(Words.ApiKey, api.KeyEdited ? api.Key : "", cx + sideW, ry + (rh - 30) / 2, fieldW, 1024, false, true);
                    secret.UseSystemPasswordChar = true;
                    secret.TextChanged += (_, _) =>
                    {
                        api.Key = secret.Text.Trim();
                        api.KeyEdited = true;
                        SyncConfirmButton();
                    };
                });

                y = Row(y, Words.ModelLabel, provider.Id == "google" ? Words.DecisionAdvice : Words.DescModelId, fieldW + sideW, (cx, ry, rh) =>
                {
                    body.Button(Words.PickModel, cx, ry + (rh - 30) / 2, sideW - 10, LaunchApiSetup, "", 30);
                    string initialModel = api.ModelEdited ? api.Model : activeModel;
                    var box = body.InlineField(Words.ModelId, initialModel, cx + sideW, ry + (rh - 30) / 2, fieldW, 110, false, true);
                    box.TextChanged += (_, _) =>
                    {
                        api.Model = box.Text.Trim();
                        api.ModelEdited = true;
                        SyncConfirmButton();
                    };
                });

                // Explicit confirmation action row for sensitive API credentials
                Close(ref y);
                int confirmW = 176;
                int forgetW = hasStored ? 122 : 0;
                int hintW = paneW;
                // Sending with the decision model starts without a question, so what it does and costs is told here.
                string hintText = Words.ApiHint(provider.Id) + (DecisionModel.Is(provider.Id, activeModel) ? Words.BothWays + Words.ExplainNotice : "");
                int hintH = MeasureWrapped(hintText, hintW, body.FontAt(12));
                body.Wrapped(hintText, body.FontAt(12), new Rectangle(body.Px(paneX), body.Px(y + 42), body.Px(hintW), body.Px(hintH + 6)), Muted);

                int btnRight = paneX + paneW;
                confirmBtn = body.Button(api.PendingApi ? Words.SaveAndEnableApi : Words.SaveAndApply,
                    btnRight - confirmW, y, confirmW, () =>
                {
                    string targetModel = api.ModelEdited ? api.Model : stored?.Model ?? "";
                    string targetKey = api.KeyEdited && api.Key != "" ? api.Key : stored?.Secret ?? "";
                    SaveApiCredentials(provider.Id, targetModel, targetKey, enableApi: true);
                }, "primary", 32);
                confirmBtn.Enabled = api.Dirty || api.PendingApi;

                if (hasStored)
                {
                    body.Button(Words.RemoveKey, btnRight - confirmW - forgetW - 10, y, forgetW, () =>
                    {
                        if (OdakDialog.Show(this, Words.RemoveKeyConfirm(provider.Label), Words.RemoveKey, MessageBoxButtons.OKCancel) != DialogResult.OK)
                            return;
                        if (!app.SaveCredential(provider.Id, "", "", forget: true))
                        {
                            settingsNote = Words.KeyError120;
                            settingsWarn = true;
                            RefreshPage();
                            return;
                        }
                        api.Reset(provider.Id);
                        bool wasApi = S.UseApi;
                        if (wasApi)
                        {
                            AutoSave(() => S.UseApi = false, () => S.UseApi = true,
                                changeMode: true, rebind: true, manualForBind: S.ChatMode);
                        }
                        else
                        {
                            app.LoadRoute();
                            settingsNote = Words.SettingsSaved;
                            settingsWarn = false;
                            RefreshPage();
                        }
                    }, "", 32);
                }
                y += 42 + hintH + 6;
                break;
            }

            case 2: // Overlay
            {
                string[] positions = [Words.NearPointer, Words.TopRight, Words.TopLeft, Words.BottomRight, Words.BottomLeft];
                int posIndex = Math.Max(0, Array.IndexOf(Positions, S.Position));
                int cardX = sidePreview ? paneW + 14 : paneX, cardW = sidePreview ? W - cardX : paneW, cardY = y;
                int px = cardX + 16, pw = cardW - 32, py = y + 12;
                // In the compact view the picture speaks for itself, and its buttons stand below the card.
                if (!slim) body.Txt(Words.PreviewHeading, px, py + 1, pw - 150, Odak.Body, White, true, 21);

                var image = Popup.Preview(app, body.ScaleDpi);
                var sizeLabel = body.Add(new EdgeLabel
                {
                    Text = $"{image.Width} × {image.Height}  ·  {Words.Percent(S.PanelScale)}",
                    BackColor = Color.Transparent, ForeColor = Muted, TextAlign = slim ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleRight,
                    Font = body.FontAt(12, false, true), UseMnemonic = false
                }, slim ? px : px + pw - 160, py, slim ? pw : 160, 24);
                // Fixed mat height prevents vertical layout shift when toggling 85% / 100% / 115% / 130%.
                int matPad = 4;
                int innerW = Math.Max(180, pw - matPad * 2);
                int maxImageW = Math.Min(innerW, Compact ? 330 : 538);
                int maxImageH = (int)Math.Round(maxImageW * (double)image.Height / image.Width);
                int matY = py + (slim ? 26 : 32), matH = maxImageH + matPad * 2;
                var sample = body.Add(new CrossfadePreviewBox { AccessibleName = Words.PreviewHeading },
                    px + matPad, matY + matPad, innerW, maxImageH);
                (Bitmap, Size) Shown(Bitmap card, int percent)
                {
                    int iw = (int)Math.Round(maxImageW * Math.Clamp(percent, 85, 130) / 130d);
                    int ih = Math.Min(maxImageH, (int)Math.Round(iw * (double)card.Height / card.Width));
                    if (!sizeLabel.IsDisposed) sizeLabel.Text = $"{card.Width} × {card.Height}  ·  {Words.Percent(percent)}";
                    return (card, new(D(iw), D(ih)));
                }
                sample.Put(Shown(image, S.PanelScale));
                int toolsY = matY + matH + 10;
                void Tools(int left, int right, int at)
                {
                    int test = slim ? 106 : 128;
                    body.Button(Words.TestPanel, right - test, at, test, app.TestPanel, "", 30);
                    body.Button(Words.ResetPosition, left, at, slim ? 120 : 138, () =>
                    {
                        int? ox = S.PanelX, oy = S.PanelY;
                        AutoSave(() => { S.PanelX = null; S.PanelY = null; }, () => { S.PanelX = ox; S.PanelY = oy; }, note: Words.SettingsPositionReset, refresh: false);
                    }, "", 30);
                }
                if (!slim) Tools(px, px + pw, toolsY);
                if (!sidePreview) { body.Card(cardX, cardY, cardW, toolsY + 44 - cardY); y = toolsY + 58; }
                Open(y);
                y = SwitchRow(y, Words.Display, Words.DescOverlayShow, S.ShowOverlay, next =>
                {
                    bool prev = S.ShowOverlay;
                    AutoSave(() => S.ShowOverlay = next, () => S.ShowOverlay = prev, refresh: false);
                });

                y = Row(y, Words.Chime, Words.English ? "Iron, coin and glass sounds for verdicts, gear and clicks." : "Karar, ekipman ve basışlarda demir, para ve cam sesi çalar.", 154, (cx, ry, rh) =>
                {
                    var test=body.Button(Words.TestSound,cx,ry+(rh-30)/2,100,()=>{},"",30);
                    test.Click+=(_,_)=>Choose(i=>Chime.Play(i>=20?i+3:i>=3?i+2:i+1,S.CrystalVolume,preview:true),
                        (Words.English?"Equip|Sell|Do not equip|Recorded|Salvage|Disenchant|Stash|Skip|Buy|Temporary|Pass|Price|Equipped|Level|Identify|Wait|Wait to buy|Do not sell|Build check|Error|Confirm|Updated|Stats|Upgradable":
                        "Tak|Sat|Takma|Kaydedildi|Salvage|Disenchant|Sakla|Geç|Satın al|Geçici al|Satın alma|Fiyat|Takılı|Seviye|Tanımla|Henüz takma|Henüz alma|Satma|Eksikler|Hata|Doğrula|Güncellendi|İstatistik|Geliştirilebilir").Split('|'),test);
                    var sw = body.Switch(Words.Chime, S.ReplySound, cx + 110, ry + (rh - 26) / 2);
                    sw.CheckedChanged += (_, _) =>
                    {
                        bool prev = S.ReplySound;
                        AutoSave(() => S.ReplySound = sw.Checked, () => S.ReplySound = prev, refresh: false);
                    };
                });

                y = Row(y, Words.English?"Sound volume":"Ses seviyesi", "", 100, (cx,ry,rh)=>{
                    var level=body.Button($"{Words.Percent(S.CrystalVolume)}  ▾",cx,ry+(rh-30)/2,100,()=>{},"",30);
                    void Named()=>level.AccessibleName=(Words.English?"Sound volume":"Ses seviyesi")+"   "+Words.Percent(S.CrystalVolume);
                    Named();
                    level.Click+=(_,_)=>Choose(i=>{
                        int old=S.CrystalVolume;
                        if(AutoSave(()=>S.CrystalVolume=i*10,()=>S.CrystalVolume=old,refresh:false))
                            {level.Text=$"{Words.Percent(S.CrystalVolume)}  ▾";Named();}
                    },Enumerable.Range(0,11).Select(i=>Words.Percent(i*10)),level,current:S.CrystalVolume%10==0?S.CrystalVolume/10:-1);
                });
                y = Row(y, Words.PanelPosition, Words.DescOverlayPosition, 176, (cx, ry, rh) =>
                {
                    var picker = body.Button(positions[posIndex] + "   ▾", cx, ry + (rh - 30) / 2, 176, () => { }, "", 30);
                    picker.AccessibleName = Words.PanelPosition + "   " + positions[posIndex];
                    picker.Click += (_, _) => Choose(i =>
                    {
                        string next = Positions[i];
                        if (next == S.Position) return;
                        string prev = S.Position;
                        int? ox = S.PanelX, oy = S.PanelY;
                        if (AutoSave(() => { S.Position = next; S.PanelX = null; S.PanelY = null; },
                            () => { S.Position = prev; S.PanelX = ox; S.PanelY = oy; }, refresh: false))
                        {
                            picker.Text = positions[i] + "   ▾";
                            picker.AccessibleName = Words.PanelPosition + "   " + positions[i];
                            picker.Invalidate();
                        }
                    }, positions, picker, current: Array.IndexOf(Positions, S.Position));
                });

                int[] scales = [85, 100, 115, 130];
                int scaleIndex = Math.Max(0, Array.IndexOf(scales, S.PanelScale));
                int scaleW = 216;
                y = Row(y, Words.PanelSize, Words.DescOverlayScale, scaleW, (cx, ry, rh) =>
                {
                    Segmented(cx, ry + (rh - 32) / 2, scaleW, scales.Select(Words.Percent).ToArray(), scaleIndex, i =>
                    {
                        int next = scales[i];
                        int prev = S.PanelScale;
                        if (AutoSave(() => S.PanelScale = next, () => S.PanelScale = prev, refresh: false))
                            sample.Turn(() => Shown(Popup.Preview(app, body.ScaleDpi), next));
                    }, liveUpdate: true);
                });

                if (sidePreview)
                {
                    // Both cards end on one line.
                    y = Math.Max(y, slim ? toolsY - 6 : toolsY + 40);
                    body.Card(cardX, cardY, cardW, y + 4 - cardY);
                }
                // On one line with the button for more options.
                if (slim) Tools(cardX, cardX + cardW, y + 14);
                if (!More(ref y)) { y = Math.Max(y, toolsY + 58); break; }
                y = SwitchRow(y, Words.AlwaysUseThePrimaryDisplay, Words.DescOverlayPrimary, S.PrimaryOnly, next =>
                {
                    bool prev = S.PrimaryOnly;
                    int? ox = S.PanelX, oy = S.PanelY;
                    AutoSave(() => { S.PrimaryOnly = next; S.PanelX = null; S.PanelY = null; },
                        () => { S.PrimaryOnly = prev; S.PanelX = ox; S.PanelY = oy; }, refresh: false);
                });

                void NumericDurationRow(string title, string desc, int current, int min, int max, Action<int> assign, Func<int> readCurrent, string invalidMsg)
                {
                    y = Row(y, title, desc, 96, (cx, ry, rh) =>
                    {
                        bool committing = false;
                        var box = body.InlineField(title, current.ToString(), cx, ry + (rh - 30) / 2, 66, 3, false, true, HorizontalAlignment.Center);
                        body.Txt(Words.SecondsShort, cx + 72, ry + (rh - 20) / 2, 24, 12, Muted, false, 20);
                        void Commit()
                        {
                            if (committing) return;
                            committing = true;
                            try
                            {
                                string raw = box.Text.Trim();
                                if (!int.TryParse(raw, out int parsed) || parsed < min || parsed > max)
                                {
                                    box.Text = readCurrent().ToString();
                                    settingsNote = invalidMsg;
                                    settingsWarn = true;
                                    RefreshPage();
                                    return;
                                }
                                if (parsed == readCurrent()) return;
                                int prev = readCurrent();
                                AutoSave(() => assign(parsed), () => assign(prev));
                            }
                            finally { committing = false; }
                        }
                        box.Leave += (_, _) => Commit();
                        box.KeyDown += (_, e) =>
                        {
                            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); }
                            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; box.Text = readCurrent().ToString(); }
                        };
                    });
                }

                NumericDurationRow(Words.LabelLocalDuration, Words.DescLocalDuration, S.Seconds, 2, 30,
                    v => S.Seconds = v, () => S.Seconds, Words.UseTwoToThirtySeconds);
                NumericDurationRow(Words.LabelReplyDuration, Words.DescReplyDuration, S.ReplySeconds, 0, 120,
                    v => S.ReplySeconds = v, () => S.ReplySeconds, Words.UseToSecondsOrTo);

                Close(ref y);
                y = Math.Max(y, toolsY + 58);
                break;
            }

            case 3: // Game Integration
            {
                ObsidianSwitch? autoTrackSwitch = null;
                y = SwitchRow(y, Words.TitleAutoCopy, Words.DescAutoCopy, S.AutoCopy, next =>
                {
                    bool prev = S.AutoCopy;
                    if (AutoSave(() => S.AutoCopy = next, () => S.AutoCopy = prev, refresh: false) && autoTrackSwitch != null && !autoTrackSwitch.IsDisposed)
                        autoTrackSwitch.Enabled = next;
                });

                y = SwitchRow(y, Words.TitleAutoTrack, Words.DescAutoTrack, S.AutoTrack, next =>
                {
                    bool prev = S.AutoTrack;
                    AutoSave(() => S.AutoTrack = next, () => S.AutoTrack = prev, refresh: false);
                }, enabled: S.AutoCopy, created: sw => autoTrackSwitch = sw);

                y = SwitchRow(y, Words.TitlePreferGold, Words.DescPreferGold, S.PreferGold, next =>
                {
                    bool prev = S.PreferGold;
                    AutoSave(() => S.PreferGold = next, () => S.PreferGold = prev, refresh: false);
                });

                if (!More(ref y)) break;
                y = SwitchRow(y, Words.TitleQuickChecks, Words.DescQuickChecks, S.QuickChecks, next =>
                {
                    bool prev = S.QuickChecks;
                    AutoSave(() => S.QuickChecks = next, () => S.QuickChecks = prev, refresh: false);
                });

                y = SwitchRow(y, Words.TitleLootSession, Words.DescLootSession, S.TrackSession, next =>
                {
                    bool prev = S.TrackSession;
                    AutoSave(() => S.TrackSession = next, () => S.TrackSession = prev, refresh: false);
                });

                y = SwitchRow(y, Words.TitleBatchCompare, Words.DescBatchCompare, S.BatchCompare, next =>
                {
                    bool prev = S.BatchCompare;
                    AutoSave(() => S.BatchCompare = next, () => S.BatchCompare = prev, refresh: false);
                });

                y = SwitchRow(y, Words.TitleAutoProgress, app.ProgressLabel, S.AutoProgress, next =>
                {
                    bool prev = S.AutoProgress;
                    AutoSave(() => S.AutoProgress = next, () => S.AutoProgress = prev, changeProgress: true, refresh: false);
                });
                break;
            }

            case 4: // Keyboard Shortcuts
            {
                if (app.KeyError != "")
                {
                    y = body.CenterText(app.KeyError, W / 2, y, paneW - 40, 13, Warn) + 12;
                }
                Open(y);

                void ShortcutRow(string title, string desc, string current, Func<string, bool> tryUpdate)
                {
                    y = Row(y, title, desc, 162, (cx, ry, rh) =>
                    {
                        var box = body.InlineField(title, current, cx, ry + (rh - 30) / 2, 162, 30, true, true, HorizontalAlignment.Center);
                        box.KeyDown += (_, e) =>
                        {
                            if (e.KeyCode == Keys.Tab) return;
                            e.SuppressKeyPress = true;
                            if (KeySink.From(e.KeyData) is not string next || next == current) return;
                            if (!tryUpdate(next)) box.Text = current;
                        };
                    });
                }

                bool UpdateShortcut(string next, Func<string> get, Action<string> set)
                {
                    string prev = get();
                    set(next);
                    string[] all = [S.Inspect, S.Confirm, S.ImportKey, S.WebKey, S.VendorKey];
                    if (all.Distinct().Count() != all.Length || !all.All(KeySink.Allowed) || KeySink.Writes(next))
                    {
                        set(prev);
                        settingsNote = all.Distinct().Count() != all.Length ? Words.ShortcutsMustDiffer : KeySink.Allowed(next) && KeySink.Writes(next) ? Words.ShortcutWrites : Words.ShortcutNotAllowed;
                        settingsWarn = true;
                        RefreshPage();
                        return false;
                    }
                    return AutoSave(() => { }, () => set(prev), rebind: true, failOnBindError: true, manualForBind: S.ChatMode && !S.UseApi, newKey: next);
                }

                bool manualActive = S.ChatMode && !S.UseApi;
                string manualDesc = Words.DescShortcutManualActive;

                ShortcutRow(Words.InspectClipboard, Words.DescShortcutInspect, S.Inspect,
                    next => UpdateShortcut(next, () => S.Inspect, v => S.Inspect = v));
                ShortcutRow(Words.ConfirmAi, Words.DescShortcutConfirm, S.Confirm,
                    next => UpdateShortcut(next, () => S.Confirm, v => S.Confirm = v));
                if (S.ChatMode) ShortcutRow(Words.VendorMode, Words.DescShortcutVendor(app.VendorKeyBusy), S.VendorKey,
                    next => UpdateShortcut(next, () => S.VendorKey, v => S.VendorKey = v));
                if (manualActive) ShortcutRow(Words.WebHot, manualDesc, S.WebKey,
                    next => UpdateShortcut(next, () => S.WebKey, v => S.WebKey = v));
                if (manualActive) ShortcutRow(Words.ImportHot, manualDesc, S.ImportKey,
                    next => UpdateShortcut(next, () => S.ImportKey, v => S.ImportKey = v));

                Close(ref y);
                body.Center(FocusArt.Caption(Words.BuiltInShortcutsTitle), 0, y + 4, W, 20, 13, Soft, true);
                y = body.CenterText(Words.BuiltInShortcutsLine, W / 2, y + 28, paneW - 40, 13, Muted) + 8;
                break;
            }

            case 5: // System
            {
                Open(y);
                y = Row(y, Words.Diagnostics, Words.DescDiagnostics, 152, (cx, ry, rh) =>
                {
                    body.Button(Words.OpenDiagnostics, cx, ry + (rh - 30) / 2, 152, () => Go(10), "", 30);
                });

                y = Row(y, Words.DataFolder, Words.DescDataFolder, 152, (cx, ry, rh) =>
                {
                    body.Button(Words.OpenFolder, cx, ry + (rh - 30) / 2, 152, () =>
                    {
                        var folder = Path.GetDirectoryName(app.Disk.FilePath)!;
                        Directory.CreateDirectory(folder);
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
                    }, "", 30);
                });

                // A record that cannot be read is still the player's, so its file can still be opened.
                if (app.Wrong.Count is not 0) y = Row(y, Words.WrongCallTitle(app.Wrong.Count ?? 0), Words.WrongCallNote, 152, (cx, ry, rh) =>
                {
                    body.Button(Words.OpenFolder, cx, ry + (rh - 30) / 2, 152, () =>
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + app.Wrong.FilePath + "\"") { UseShellExecute = true }), "", 30);
                });

                y = SwitchRow(y, Words.UpdateAuto, Words.UpdateAutoNote, S.CheckUpdates, next => AutoSave(() => S.CheckUpdates = next, () => S.CheckUpdates = !next, refresh: false));

                y = Row(y, Words.LabelVersion, Words.ThisProductIsnTAffiliated, 132, (cx, ry, rh) =>
                {
                    body.Txt("Affixary " + Updates.Current, cx, ry + (rh - 22) / 2, 132, 12, Soft, true, 21, right: true, foot: body.Foot(Odak.Body, 21, true));
                });

                y = Row(y, Words.ExitAffixary, Words.DescExitApp, 152, (cx, ry, rh) =>
                {
                    body.Button(Words.ExitShort, cx, ry + (rh - 30) / 2, 152, app.ExitThread, "", 30);
                });
                break;
            }
        }

        Close(ref y);
        int totalH = y + 4;
        return totalH;
    }
}
