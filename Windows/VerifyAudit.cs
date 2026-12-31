#if VERIFY_UI
using System.Net;
using System.Text.Json;
namespace Lens;

// What the audit of 1.23.4 found in the windows, the queue and the records, each played once more the way a player met it.
internal static class VerifyAudit
{
    // Answers like the service, as slowly as asked. No test request leaves this process.
    sealed class Service : HttpMessageHandler
    {
        public int Calls, SwappedMs;
        public string Swapped = "";
        public bool Keep;
        public Func<HttpResponseMessage>? Refuse;
        public TaskCompletionSource? Gate;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken token)
        {
            string body = await message.Content!.ReadAsStringAsync(token);
            Interlocked.Increment(ref Calls);
            if (Gate != null) await Gate.Task;
            if (Refuse != null) return Refuse();
            // The swapped question asks about the worn item, which stands last in it.
            bool turned = Swapped != "" && body.LastIndexOf(Swapped, StringComparison.Ordinal) > body.IndexOf("Candidate @1", StringComparison.Ordinal);
            if (turned) await Task.Delay(SwappedMs, token);
            using var asked = JsonDocument.Parse(body);
            var questions = asked.RootElement.TryGetProperty("questions", out var direct) ? direct : default;
            var answers = new Dictionary<string, object>();
            if (questions.ValueKind == JsonValueKind.Object)
                foreach (var q in questions.EnumerateObject())
                {
                    var options = q.Value.GetProperty("criteria").EnumerateObject().Select(x => x.Name).ToArray();
                    // A character that keeps what it wears says the opposite once both items change places.
                    string pick = Keep && !turned && options.Length == 2 ? options[1] : options[0];
                    answers[q.Name] = new { choice = pick, probabilities = options.ToDictionary(o => o, o => o == pick ? .9 : .1 / Math.Max(1, options.Length - 1)) };
                }
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { answers })) };
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr process, uint flag);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    static void Wait(int ms) { long until = Environment.TickCount64 + ms; while (Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(2); } }
    static bool Until(Func<bool> done, int wait = 5000)
    {
        long until = Environment.TickCount64 + wait;
        while (!done() && Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(5); }
        return done();
    }
    static string Text(string kind, string name, string basis, string shown, int level, string mods) =>
        $"Item Class: {kind}\nRarity: Rare\n{name}\n{basis}\n--------\n{(shown == "" ? "" : shown + "\n--------\n")}Item Level: {level}\n--------\n{mods}";
    static Item Trail(string name = "Storm Trail", int life = 90) => Reader.Parse(Text("Boots", name, "Laced Boots", "Evasion Rating: 121", 50, $"30% increased Movement Speed\n+{life} to maximum Life\n+32% to Fire Resistance"));

    internal static void Run(string folder, Action<bool, string> check)
    {
        int made = 0;
        void With(int page, Action<Session, Home, string> act)
        {
            string dir = Path.Combine(folder, "audit" + made++);
            using var app = Showcase.Make(dir); Showcase.Fill(app, dir); app.TestReviews(); app.S.ShowOverlay = false; app.S.ReplySound = false; app.S.QuickChecks = false;
            if (!app.Save()) throw new Exception(app.Error);
            using var home = new Home(app, page) { ShowInTaskbar = false }; app.Window = home; home.TestSize(928, 624); home.TestOpen(page);
            // One step that cannot be played does not hide the others.
            try { act(app, home, dir); } catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException or ArgumentException) { check(false, $"page {page}: {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("VerifyAudit"))?.Trim()}"); }
        }
        ActionButton Find(Home h, string text) => h.Everything.OfType<ActionButton>().FirstOrDefault(b => b.AccessibleName == text || b.Text == text)
            ?? h.Everything.OfType<ActionButton>().First(b => (b.AccessibleName ?? "").Contains(text) || b.Text.Contains(text));
        TextBox Box(Home h, string name) => h.Everything.OfType<TextBox>().First(b => b.AccessibleName == name);
        var told = new List<string>();
        DialogResult Yes(string message, MessageBoxButtons buttons) { told.Add(message); return buttons == MessageBoxButtons.YesNo ? DialogResult.Yes : DialogResult.OK; }
        OdakDialog.Answer = Yes;
        try
        {
            // LENS_ONLY names the groups to run, so they can run beside each other.
            var only = (Environment.GetEnvironmentVariable("LENS_ONLY") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var (name, group) in new (string, Action)[] { ("pages", Pages), ("records", Records), ("queues", Queues), ("panels", Panels), ("shown", Shown), ("second", Second), ("disk", Disk) })
                if (only.Length == 0 || only.Contains(name)) group();
        }
        finally { OdakDialog.Answer = null; }

        void Pages()
        {
            With(3, (app, home, _) =>
            {
                // Copying gear in the game while the form is open.
                Box(home, Words.BuildGoal).Text = "Typed for a long time"; Box(home, "Life").Text = "1840";
                app.ApplyAutomatic("Boots", Trail(), false); app.CheckMemory();
                Find(home, Words.SaveProfile).Exercise(); told.Clear();
                if (home.Page == 3) Find(home, Words.SaveProfile).Exercise();
                check(app.P.Plan == "Typed for a long time" && app.P.Totals.GetValueOrDefault("Life") == 1840 && app.P.At("Boots")?.Name == "Storm Trail", "typed values survive gear that is copied while the form is open");
            });
            With(3, (app, home, _) =>
            {
                app.P.LastLogLevel = 70; home.RefreshPage();
                home.Everything.OfType<TextBox>().First(b => b.Text == "70").Text = "62"; Find(home, Words.SaveProfile).Exercise();
                check(app.P.EffectiveLevel == 62, "a level the player corrects downwards stays, not " + app.P.EffectiveLevel);
            });
            With(3, (app, home, _) =>
            {
                Box(home, "Life").Text = "1234"; string set = app.P.Set; Find(home, "Set " + set).Exercise(); bool empty = Box(home, "Life").Text == ""; Box(home, "Life").Text = "900";
                Find(home, "Set " + (set == "I" ? "II" : "I")).Exercise();
                check(empty && Box(home, "Life").Text == "1234", "the values of a weapon set come back with it: " + Box(home, "Life").Text);
                Find(home, "Set " + set).Exercise(); check(Box(home, "Life").Text == "900", "and so do those of the other one");
            });
            With(3, (app, home, _) =>
            {
                try
                {
                    var type = home.Everything.OfType<TextBox>().First(b => b.AccessibleName == "Class"); var preset = Find(home, "Presets");
                    foreach (var (pick, before, after) in new[] { (2, "Ranger", "Ranger"), (3, "Monk", "Monk"), (1, "Monk", "Ranger"), (0, "Warrior", "Warrior"), (0, "", "Monk") })
                    {
                        type.Text = before; Home.TestPick = pick; preset.Exercise();
                        check(type.Text == after, $"preset {pick} on \"{before}\" leaves \"{after}\", not \"{type.Text}\"");
                    }
                }
                finally { Home.TestPick = null; }
            });
            foreach (string service in new[] { "google", "openai" })
            {
                // The first start with an own character. The free key was only offered to the one who skipped it.
                var state = State.Fresh(); state.ProviderId = service; Words.Apply(state);
                using var first = new FirstRun(state) { ShowInTaskbar = false, Opacity = 0 }; first.CreateControl(); first.LayoutForm();
                ActionButton Press(string text) => first.Controls.OfType<Sheet>().SelectMany(s => s.Controls.OfType<ActionButton>()).First(b => b.Text == text || b.AccessibleName == text);
                Press(Words.EditLater).Exercise(); first.Controls.OfType<Sheet>().SelectMany(s => s.Controls.OfType<TextBox>()).First(b => b.AccessibleName == Words.Name).Text = "Tester";
                first.Controls.OfType<Sheet>().SelectMany(s => s.Controls.OfType<TextBox>()).First(b => b.AccessibleName == "Class").Text = "Monk";
                Press(Words.Start).Exercise();
                check(first.DialogResult == DialogResult.OK && state.Active.Name == "Tester" && first.ConnectRequested == (service == "google"), $"the connection follows the first character with {service}: {first.ConnectRequested}");
            }
            With(3, (app, home, _) =>
            {
                Box(home, Words.BuildGoal).Text = "Typed for a long time"; Box(home, "Life").Text = "1234";
                home.Recover(); Wait(120);
                check(Box(home, Words.BuildGoal).Text == "Typed for a long time" && Box(home, "Life").Text == "1234", "a movement that failed leaves what is typed: " + Box(home, "Life").Text);
            });
            With(3, (app, home, _) =>
            {
                // The totals change while the form shows the other weapon set.
                string was = Box(home, "Life").Text; Find(home, "Set I").Exercise(); app.P.Totals["Life"] = 777; app.P.Totals["Fire res"] = 40;
                Find(home, Words.SaveProfile).Exercise(); if (home.Page == 3) Find(home, "Set II").Exercise();
                check(was != "777" && home.Page == 3 && Box(home, "Life").Text == "777", "the set that was out of sight follows the character: " + (home.Page == 3 ? Box(home, "Life").Text : "left"));
            });
            With(1, (app, home, _) =>
            {
                home.TestSlot("Boots"); home.RefreshPage(); string raw = app.P.Gear["Boots"]; var totals = new Dictionary<string, int>(app.P.Totals);
                Find(home, Words.RemoveRecord).Exercise();
                check(!app.P.Gear.ContainsKey("Boots") && app.CanUndo, "a removed record can be taken back");
                app.UndoAutomatic();
                check(app.P.Gear.GetValueOrDefault("Boots") == raw && totals.Count == app.P.Totals.Count && totals.All(t => app.P.Totals.GetValueOrDefault(t.Key) == t.Value), "with the totals that went with it");
            });
            With(4, (app, home, _) =>
            {
                home.OpenSettings(1); bool sending = app.AutoAsk;
                Find(home, "ChatGPT").Exercise();
                check(sending && app.S.ProviderId == "google" && app.S.UseApi && app.AutoAsk, "looking at another service leaves the working one on");
            });
            With(0, (app, home, _) =>
            {
                app.S.ChatMode = false; app.Save(); home.Go(0);
                check(!home.Everything.OfType<ActionButton>().Any(b => b.Text == Words.VendorMode), "no vendor button that does nothing without a service");
            });
            With(12, (app, home, _) =>
            {
                Find(home, Words.Ignore).Exercise();
                check(home.Page == 12, "a press on Skills stays on Skills");
                check(app.ObserveGem("Item Class: Skill Gems\nRarity: Gem\nSpectre: Lost Soul\n--------\nMinion, Spell\nLevel: 9\n--------\nRequires: Level 36, 80 Int\n--------\nRaises it")
                    && app.P.CopiedGems.Any(g => g.Name == "Spectre Lost Soul") && home.Everything.OfType<ActionButton>().Any(b => (b.AccessibleName ?? "").Contains("Spectre Lost Soul")), "a gem with a colon in its name is read and shown at once");
                check(app.Save() && app.Error == "", "and saved");
            });
            With(4, (app, home, _) =>
            {
                using var other = new KeySink(); const string first = "Ctrl+Alt+Shift+F2", second = "Ctrl+Alt+Shift+F3";
                if (!other.Bind(1, first) || !other.Bind(2, second)) return;
                app.S.Inspect = first; app.S.Confirm = second; app.S.VendorKey = "Ctrl+Alt+Shift+F4"; app.Save(); app.Bind(); home.OpenSettings(4);
                var box = home.Everything.OfType<TextBox>().First(t => t.AccessibleName == Words.InspectClipboard);
                typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(box, [new KeyEventArgs(Keys.Control | Keys.Alt | Keys.Shift | Keys.F5)]);
                check(app.S.Inspect == "Ctrl+Alt+Shift+F5", "one taken shortcut does not keep the player from changing another: " + app.S.Inspect);
            });
            With(13, (app, home, _) =>
            {
                using var form = new BuildGuideDialog(app, app.P.TargetBuild, true); form.CreateControl(); form.LayoutView();
                Sheet Page() => form.Controls[0].Controls.OfType<Sheet>().First();
                ActionButton[] Tabs() => [.. Page().Controls.OfType<ActionButton>().Where(b => b.Kind.StartsWith("seg"))];
                Page().Controls.OfType<TextBox>().First().Text = "My own title"; Tabs()[1].Exercise(); Tabs()[2].Exercise();
                check(Page().Controls.OfType<TextBox>().First().Text == "My own title", "typed guide fields survive a look at the other tab");
            });
        }

        // What the outside audit of 1.23.5 found.
        void Second()
        {
            FileStream Hold(string file, FileShare share = FileShare.Read) => File.Open(file, FileMode.Open, FileAccess.Read, share);
            string Waiting(Session app, string dir) => Path.Combine(dir, "Private", "pending-" + app.P.MemoryId.ToString("N") + "-google.dat");
            With(0, (app, home, dir) =>
            {
                using (Hold(Path.Combine(dir, "profiles.json"))) app.ToggleAsk();
                app.Window = null;
                using (var next = new Session(new Store(dir), new Store(dir).Load(), () => "")) { next.ResumeSending(); check(!next.AutoAsk, "off is still off after a restart when the save of it failed"); next.ToggleAsk(); check(next.AutoAsk, "the switch works after it"); }
                using (var third = new Session(new Store(dir), new Store(dir).Load(), () => "")) { third.ResumeSending(); check(third.AutoAsk, "and on is kept as well"); }
            });
            With(0, (app, home, dir) =>
            {
                // The key and the button promise a verdict for the item on the clipboard.
                var service = new Service(); using var client = new HttpClient(service); app.Window = null;
                using var next = new Session(new Store(dir), new Store(dir).Load(), () => Trail("Board Trail", 95).Raw) { Simulation = client }; next.S.ShowOverlay = false;
                next.Inspect(true); Wait(300); check(service.Calls == 0, "nothing on the clipboard is sent while sending is off");
                next.ResumeSending(); next.Inspect(true);
                check(Until(() => service.Calls > 0 && !next.Asking && next.Replies.Count > 0, 9000) && next.Replies[0].Name == "Board Trail", $"the item on the clipboard is judged: {service.Calls} {next.Replies.Count}");
            });
            With(1, (app, home, _) =>
            {
                // Another pair is put on while the question about the old one is open.
                app.ApplyAutomatic("Boots", Trail("Old Trail"), false); home.TestSlot("Boots"); home.RefreshPage(); var before = OdakDialog.Answer;
                OdakDialog.Answer = (_, _) => { OdakDialog.Answer = before; app.ApplyAutomatic("Boots", Trail("Jet Trail"), false); return DialogResult.OK; };
                Find(home, Words.RemoveRecord).Exercise(); OdakDialog.Answer = before;
                check(app.P.At("Boots")?.Name == "Jet Trail", "the answer about one pair does not remove the next one: " + app.P.At("Boots")?.Name);
            });
            With(2, (app, home, _) =>
            {
                app.S.ChatMode = false; app.ApplyAutomatic("Boots", Trail("Old Trail"), false); app.AutoInspect(null, 0, Trail("Asked Trail", 95).Raw); home.Go(2); var before = OdakDialog.Answer;
                OdakDialog.Answer = (_, _) => { OdakDialog.Answer = before; app.AutoInspect(null, 0, Trail("Later Trail", 20).Raw); return DialogResult.OK; };
                Find(home, Words.RecordAsWorn).Exercise(); bool asked = OdakDialog.Answer == before; OdakDialog.Answer = before;
                check(asked && app.P.At("Boots")?.Name == "Old Trail", "the answer about one item does not record another: " + app.P.At("Boots")?.Name);
            });
            With(1, (app, home, _) =>
            {
                string other = app.P.Set == "I" ? "Main II" : "Main I";
                app.P.Record(other, Reader.Parse(Text("Bows", "Spare Bow", "Test Bow", "Physical Damage: 20-40\nAttacks per Second: 1.20", 50, "+10 to Dexterity"))); app.Save();
                app.ApplyAutomatic("Boots", Trail("Jet Trail"), false); home.TestSlot(other); home.RefreshPage();
                Find(home, Words.RemoveRecord).Exercise(); bool gone = !app.P.Gear.ContainsKey(other), can = app.CanUndo; app.UndoAutomatic();
                check(gone && can && app.P.At(other)?.Name == "Spare Bow", "a weapon of the other set comes back: " + can);
                app.UndoAutomatic(); check(app.P.At("Boots")?.Name != "Jet Trail", "and the change before it can be taken back too");
            });
            foreach (string again in new[] { "First Trail", "Second Trail" }) With(0, (app, home, _) =>
            {
                var service = new Service(); using var client = new HttpClient(service); app.Simulation = client; service.Gate = new();
                service.Refuse = () => new(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("{}") };
                app.Enqueue(Trail("First Trail")); Until(() => service.Calls > 0); app.Enqueue(Trail("Second Trail")); service.Gate.SetResult();
                Until(() => app.Queue.Held, 9000); bool held = app.Queue.Held && app.Queue.Count == 2; service.Refuse = null;
                app.AutoInspect(null, 0, Trail(again).Raw);
                check(held && Until(() => app.Queue.Count == 0 && !app.Asking, 9000), $"copying {again} again goes on with everything that waits: {held} {app.Queue.Count}");
            });
            With(0, (app, home, dir) =>
            {
                app.Queue.Reset(); app.Queue.Add(Trail("Queued Trail"), long.MaxValue / 2, false); app.TestCheckpoint(); app.StopSending(); app.Queue.PauseAfterSleep(false);
                using (Hold(Waiting(app, dir), FileShare.None)) app.ClearQueue();
                check(app.AskWarning && app.AskStatus != "Waiting items cleared." && app.Queue.Count == 1, "a list that could not be cleared is not called cleared: " + app.AskStatus + " " + app.Queue.Count);
                app.ClearQueue(); check(app.Queue.Count == 0 && !File.Exists(Waiting(app, dir)), "and the next press clears it");
            });
            With(0, (app, home, dir) =>
            {
                app.Queue.Reset(); app.Queue.Add(Trail("One Trail"), long.MaxValue / 2, false); app.TestCheckpoint(); int at = app.S.Index;
                using (Hold(Waiting(app, dir), FileShare.None))
                {
                    app.Queue.Add(Trail("Two Trail"), long.MaxValue / 2, false); app.TestCheckpoint(); app.SwitchProfile(at == 0 ? 1 : 0);
                }
                bool clean = app.Queue.Count == 0; string first = "pending-" + app.S.Profiles[at].MemoryId.ToString("N") + "-google"; app.TestCheckpoint();
                check(new PrivateStore(Path.Combine(dir, "Private")).Read<PrivateStore.Pending[]>(first)?.Length == 2, "and reaches the disk without a way back to it"); app.SwitchProfile(at);
                check(clean && app.Queue.Waiting.Select(i => i.Name).SequenceEqual(["One Trail", "Two Trail"]), "an item whose list was held waits for its character: " + string.Join(", ", app.Queue.Waiting.Select(i => i.Name)));
            });
            With(3, (app, home, dir) =>
            {
                Box(home, "Life").Text = "1432";
                using (Hold(Path.Combine(dir, "profiles.json"))) app.ApplyAutomatic("Boots", Trail("Jet Trail"), false);
                check(home.Page == 3 && Box(home, "Life").Text == "1432", "a record that fails behind the form leaves what is typed: page " + home.Page);
                if (home.Page == 3) Find(home, Words.SaveProfile).Exercise(); if (home.Page == 3) Find(home, Words.SaveProfile).Exercise();
                check(app.P.Totals.GetValueOrDefault("Life") == 1432, "and it can be saved afterwards");
            });
        }

        void Records()
        {
            With(3, (app, home, _) =>
            {
                // The question names one character. A switch from the tray behind it would remove another one.
                string asked = app.P.Name; var others = app.S.Profiles.Where(p => p != app.P).Select(p => p.Name).ToArray(); bool moved = true;
                OdakDialog.Answer = null;
                using var tick = new System.Windows.Forms.Timer { Interval = 60 };
                tick.Tick += (_, _) =>
                {
                    if (Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Modal) is not { } question) return;
                    tick.Stop(); app.SwitchProfile(1); moved = app.P.Name != asked; question.DialogResult = DialogResult.Yes;
                };
                tick.Start(); Find(home, Words.Remove).Exercise(); OdakDialog.Answer = Yes;
                check(!moved, "no switch of the character behind an open question");
                check(!app.S.Profiles.Any(p => p.Name == asked) && others.All(o => app.S.Profiles.Any(p => p.Name == o)), "the character that was asked about is removed, no other");
            });
            With(0, (app, home, dir) =>
            {
                // A save that fails while sending is on.
                check(app.AutoAsk, "sending is on");
                using (File.Open(Path.Combine(dir, "profiles.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) { app.P.Notes = "x"; check(!app.Save(false) && !app.AutoAsk, "a save that fails stops sending"); }
                app.P.Notes = "y"; check(app.Save(false) && app.AutoAsk, "the next save that works starts it again");
                app.ToggleAsk(); app.P.Notes = "z"; app.Save(false); check(!app.AutoAsk, "what the player switched off stays off");
            });
            With(0, (app, home, dir) =>
            {
                // The press that switches sending off meets a file that is held.
                using (File.Open(Path.Combine(dir, "profiles.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) app.ToggleAsk();
                bool off = !app.AutoAsk; app.P.Notes = "later"; bool saved = app.Save(false); app.ResumeSending();
                check(off && saved && !app.AutoAsk && new Store(dir).Load().AutoSend == "off", "off stays off when only the save of it failed: " + app.AutoAsk + " " + app.S.AutoSend);
                app.ToggleAsk(); check(app.AutoAsk, "and the switch turns it on again");
            });
            With(0, (app, home, dir) =>
            {
                string first = app.P.Name;
                using (File.Open(Path.Combine(dir, "profiles.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) app.SwitchProfile(1);
                bool stayed = app.P.Name == first && !app.AutoAsk; app.P.Notes = "later"; app.Save(false);
                check(stayed && app.AutoAsk, "a switch of the character that could not be saved does not end sending");
            });
            With(0, (app, home, dir) =>
            {
                // A whole list of waiting items that another program reads for a moment.
                string name = "pending-" + app.P.MemoryId.ToString("N") + "-google", file = Path.Combine(dir, "Private", name + ".dat");
                new PrivateStore(Path.Combine(dir, "Private")).Write<PrivateStore.Pending[]>(name, [new(Trail("Waiting Trail").Raw, false)]);
                var held = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None); var free = Task.Run(async () => { await Task.Delay(420); held.Dispose(); });
                app.Queue.Reset(); app.LoadRoute(); free.Wait();
                bool whole = File.Exists(file) && !File.Exists(file + ".unreadable");
                app.StopSending(); app.ToggleAsk(); check(whole && app.Queue.Count == 1 && app.AutoAsk, "waiting items that were only held for a moment are kept: " + app.Queue.Count);
            });
            With(0, (app, home, dir) =>
            {
                string file = Directory.CreateDirectory(Path.Combine(dir, "Private")).FullName + "\\pending-" + app.P.MemoryId.ToString("N") + "-google.dat";
                File.WriteAllText(file, "damaged"); app.ClearConversation(); app.LoadRoute(); app.ResumeSending();
                check(app.AutoAsk && !File.Exists(file) && File.Exists(file + ".unreadable"), "a damaged list of waiting items does not end sending");
                using var service = new HttpClient(new Service()); app.Simulation = service; app.Enqueue(Trail());
                check(Until(() => app.Replies.Count == 1), "and the next copy is judged");
            });
        }

        // What is written on the way from a copy to its verdict, and what happens meanwhile.
        void Disk()
        {
            string Waiting(Session app, string dir) => Path.Combine(dir, "Private", "pending-" + app.P.MemoryId.ToString("N") + "-google.dat");
            FileStream Hold(string file) => File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
            // A list that stands on the disk while the queue is empty, so another program can hold it.
            void Leave(Session app) { app.Queue.Reset(); app.Queue.Add(Trail("Older Trail"), long.MaxValue / 2, false); app.TestCheckpoint(); app.Queue.Reset(); }
            With(0, (app, home, dir) =>
            {
                var service = new Service(); using var client = new HttpClient(service); app.Simulation = client; Leave(app);
                var held = Hold(Waiting(app, dir)); var free = Task.Run(async () => { await Task.Delay(170); held.Dispose(); });
                var time = System.Diagnostics.Stopwatch.StartNew(); app.Enqueue(Trail("Jet Trail")); double took = time.Elapsed.TotalMilliseconds;
                Until(() => app.Queue.Active.Length > 0, 100); bool early = service.Calls > 0; Until(() => free.IsCompleted, 100); early |= service.Calls > 0 && !free.IsCompleted;
                check(took < 120 && !early, $"a slow disk holds back the question and not the copy: {took:0} ms, {service.Calls} sent");
                check(Until(() => app.Replies.Count == 1 && !app.Asking) && app.Replies[0].Name == "Jet Trail", "and the verdict comes as soon as the list stands there");
            });
            With(0, (app, home, dir) =>
            {
                var service = new Service(); using var client = new HttpClient(service); app.Simulation = client; Leave(app);
                using (Hold(Waiting(app, dir)))
                {
                    app.Enqueue(Trail("Jet Trail"));
                    check(Until(() => app.AskStatus == Words.JournalError && app.Queue.Paused, 3000), "a list that does not reach the disk is told: " + app.AskStatus); Wait(400);
                    check(service.Calls == 0 && app.Queue.Count == 1 && !app.Asking, $"and nothing is sent then: {service.Calls} {app.Queue.Count}");
                }
            });
            With(0, (app, home, dir) =>
            {
                var service = new Service { Gate = new() }; using var client = new HttpClient(service); app.Simulation = client; string file = Waiting(app, dir);
                app.Enqueue(Trail("Jet Trail")); app.TestCheckpoint(); var first = File.GetLastWriteTimeUtc(file); Wait(30);
                check(Until(() => service.Calls > 0) && File.GetLastWriteTimeUtc(file) == first, "the question finds the list on the disk and does not write it again");
                File.Delete(file); app.TestCheckpoint(); check(File.Exists(file), "a list that somebody removed is written again");
                app.Queue.Add(Trail("Second Trail"), 0, false); app.TestCheckpoint();
                check(new PrivateStore(Path.Combine(dir, "Private")).Read<PrivateStore.Pending[]>(Path.GetFileNameWithoutExtension(file))?.Length == 2, "and so is a list that grew");
                service.Gate.SetResult(); check(Until(() => app.Queue.Count == 0 && !app.Asking, 9000) && app.TestCheckpoint() && !File.Exists(file), "after the last verdict nothing waits on the disk: " + app.Queue.Count);
            });
            With(0, (app, home, dir) =>
            {
                using var client = new HttpClient(new Service()); app.Simulation = client; app.Enqueue(Trail("Jet Trail")); Until(() => app.Replies.Count == 1 && !app.Asking); app.Reviews.Saved();
                string file = Path.Combine(dir, $"reviews-{app.P.MemoryId:N}.json"); int before = app.Reviews.Rows.Count;
                using (Hold(file))
                {
                    var time = System.Diagnostics.Stopwatch.StartNew(); app.Enqueue(Trail("Second Trail", 95));
                    check(Until(() => app.Replies.Count == 1 && app.Replies[0].Name == "Second Trail", 3000) && !app.Reviews.Written.IsCompleted, "the verdict is seen while the history still waits for the disk");
                    check(Until(() => app.AskStatus == Words.ReplyReceivedCouldNotSave && app.AskWarning, 3000), "a history that cannot be written is told afterwards: " + app.AskStatus);
                }
                app.Enqueue(Trail("Third Trail", 99)); Until(() => app.Replies[0].Name == "Third Trail" && !app.Asking); app.Reviews.Saved();
                check(new ReviewLog(dir, app.P.MemoryId).Rows.Count == before + 2, "and the next verdict writes both");
            });
            With(0, (app, home, dir) =>
            {
                // Behind the game the page is not made for anybody.
                var service = new Service { Gate = new() }; using var client = new HttpClient(service); app.Simulation = client;
                int Made(Action act) { int was = home.TestBuilt; act(); return home.TestBuilt - was; }
                bool Shows(string name) => home.TestBody.Controls.OfType<Control>().Any(c => (c.AccessibleName ?? "").Contains(name) || c.Text.Contains(name)) || home.TestBody.Painted.Any(t => t.Contains(name));
                app.Enqueue(Trail("Jet Trail")); Until(() => service.Calls > 0);
                int one = Made(() => { service.Gate.SetResult(); Until(() => app.Replies.Count == 1 && !app.Asking); });
                check(one == 1, $"one verdict makes the page once: {one}"); service.Gate = null;
                bool covered = true; home.TestCovered = () => covered;
                int unseen = Made(() => { app.Enqueue(Trail("Second Trail", 95)); Until(() => app.Replies[0].Name == "Second Trail" && !app.Asking); Wait(400); });
                check(unseen == 0, $"a window behind the game is left alone: {unseen}");
                covered = false; int back = Made(() => Until(() => home.TestMissed == false, 1500));
                check(back == 1 && !home.TestMissed, $"it is made once when nothing covers it any more: {back}");
                covered = true; app.Enqueue(Trail("Third Trail", 99)); Until(() => app.Replies[0].Name == "Third Trail" && !app.Asking);
                int come = Made(home.Sighted); check(come == 1 && !home.TestMissed, $"and at once when the player comes back to it: {come}");
                covered = false; home.TestOpen(3); Box(home, "Life").Text = "1840"; covered = true; int form = Made(() => app.ApplyAutomatic("Boots", Trail(), false)); home.Sighted();
                check(form == 0 && Box(home, "Life").Text == "1840", $"what was typed before the game was opened is still there: {form} {Box(home, "Life").Text}");
            });
            With(0, (app, home, dir) =>
            {
                // The rehearsal before the first copy.
                string Seen() => string.Join("|", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Order().Select(f => f + new FileInfo(f).Length + File.GetLastWriteTimeUtc(f).Ticks));
                var service = new Service(); using var client = new HttpClient(service); app.Simulation = client; string files = Seen(), state = JsonSerializer.Serialize(app.S); int open = Application.OpenForms.Count, rows = app.Reviews.Rows.Count;
                Exception? thrown = null; int steps = 0;
                try { foreach (var step in Rehearsal.Steps(app)) { step(); steps++; if (Application.OpenForms.Count != open || app.Overlay != null) throw new Exception("a window was shown"); } Rehearsal.Run("google", DecisionModel.Id).Wait(9000); } catch (Exception e) { thrown = e; }
                check(thrown == null && steps > 10, $"the first card is rehearsed to its end: {steps} {thrown}");
                check(service.Calls == 0 && app.Queue.Count == 0 && app.Reviews.Rows.Count == rows && app.Replies.Count == 0 && files == Seen() && state == JsonSerializer.Serialize(app.S), "and nothing of it is sent, kept or shown");
            });
        }

        // The card over the game. It stays outside of every screen here.
        void Panels()
        {
            With(0, (app, home, _) =>
            {
                app.S.ShowOverlay = true; app.Window = null; var before = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
                try
                {
                    var shown = Showcase.Replies(); app.ShowCards(shown, true); var card = app.Overlay!; Wait(700);
                    card.DismissPanel(); Wait(30); bool leaving = card is { IsDisposed: false, Leaving: true };
                    using var client = new HttpClient(new Service { Swapped = "Late Trail", SwappedMs = 1500 }); app.Simulation = client;
                    app.Enqueue(Trail("Late Trail")); Wait(300);
                    check(!leaving || app.Overlay is { IsLoading: true }, "a copy made while the last card leaves is seen to be judged");
                    Until(() => app.Replies.Any(r => r.Name == "Late Trail") && !app.Asking, 9000); app.Overlay?.Close();
                }
                finally { ActionButton.MotionOverride = before; }
            });
            With(0, (app, home, _) =>
            {
                app.S.ShowOverlay = true; app.Window = null;
                var worn = Trail("Worn Trail"); app.ApplyAutomatic("Boots", worn, false); app.CheckMemory(); app.Overlay?.Close();
                app.ShowCards(Showcase.Replies(), true); var pinned = app.Overlay!; pinned.TogglePin();
                // The same worn item once more. Nothing about the build is new, so the verdict still counts.
                app.ApplyAutomatic("Boots", worn, false);
                check(app.Overlay == pinned && pinned is { IsDisposed: false, Pinned: true }, "a pinned verdict stays while worn gear is copied again");
                app.ShowGearNotice(new("Boots", "Worn Trail", null, app.P.Name, Words.GearFailedTitle, "", true, false, false));
                check(app.Overlay?.Notice?.IsError == true, "a record that failed is still shown"); app.Overlay?.Close();
            });
            With(0, (app, home, _) =>
            {
                app.S.ShowOverlay = true; app.Window = null;
                string Despair(int level) => $"Item Class: Skill Gems\nRarity: Gem\nDespair\n--------\nSpell\nLevel: {level}\n--------\nRequires: Level 41, 74 Int";
                app.P.Skills.Clear(); app.P.Skills.Add(Gem.Read(Despair(11))!); app.P.GemSeen.Clear(); app.Save(); app.CheckMemory(); app.Overlay?.Close();
                app.ShowCards(Showcase.Replies(), true); var pinned = app.Overlay!; pinned.TogglePin();
                app.ObserveGem(Despair(11));
                check(app.Overlay == pinned && pinned is { IsDisposed: false, Pinned: true }, "a pinned verdict stays while a gem of the build is copied");
                app.ObserveGem(Despair(12)); check(pinned.IsDisposed, "and goes when the build changes");
                app.Overlay?.Close();
            });
            // Copying a gem of the build again changes the saved key, so an answer that waits in the clipboard has to be asked for anew.
            With(0, (app, home, _) =>
            {
                app.S.ChatMode = true; app.S.UseApi = false; app.LoadRoute(); app.Window = null;
                app.P.Skills.Clear(); app.P.Skills.Add(new("Despair", 11, false, "Level 41, 74 Int") { Tags = "Spell" }); app.P.GemSeen.Clear(); app.SaveSkills(); app.CheckMemory();
                app.AutoInspect(null, 0, Trail("First Trail").Raw); bool had = app.CanImport && app.TestDraftIsFresh; string first = app.Draft;
                app.ObserveGem("Item Class: Skill Gems\nRarity: Gem\nDespair\n--------\nSpell\nLevel: 11\n--------\nRequires: Level 41, 74 Int");
                check(had && app.CanImport && app.TestDraftIsFresh, "the draft in the clipboard is written anew when a gem of the build is copied");
                app.AutoInspect(null, 0, Trail("Second Trail").Raw);
                check(app.CanImport && app.Draft != first && app.TestDraftIsFresh, "and the next one belongs to the build of now");
            });
            With(0, (app, home, _) =>
            {
                app.Window = null; app.S.PreferGold = false;
                app.P.Record("Amulet", Reader.Parse(Text("Amulets", "Old Charm", "Jade Amulet", "", 50, "+90 to maximum Life"))); app.CheckMemory();
                var weak = Reader.Parse(Text("Amulets", "Weak Charm", "Jade Amulet", "", 50, "+10 to maximum Life\n+5 to maximum Mana"));
                using var client = new HttpClient(new Service { Keep = true, Swapped = "Weak Charm" }); app.Simulation = client; app.Enqueue(weak);
                Until(() => app.Replies.Any(r => r.Name == "Weak Charm") && !app.Asking); string? way = app.Replies.FirstOrDefault()?.Out?.Way;
                app.S.PreferGold = true; bool again = app.TryCache([weak]);
                check(way == "DISENCHANT" && again && app.Replies.Single() is { Cached: true, Out.Way: "SELL" }, "a saved verdict follows the way out that is chosen now: " + way + " " + app.Replies.FirstOrDefault()?.Out?.Way);
            });
            bool turkish = GetKeyboardLayout(0).ToInt64() is var id && (id & 0xFFFF) == 0x041F;
            check(KeySink.Writes("Shift+A") && KeySink.Writes("Shift+D1") && !KeySink.Writes("Ctrl+Shift+F8") && !KeySink.Writes("Shift+F9") && !KeySink.Writes("Ctrl+Shift+K") && !KeySink.Writes("Alt+Q") && !KeySink.Writes("Shift+Insert") && !KeySink.Writes("Shift+Home") &&
                (!turkish || KeySink.Writes("Ctrl+Alt+Q")), "a shortcut that types a character is known");
            With(4, (app, home, _) =>
            {
                home.OpenSettings(4); string old = app.S.Inspect;
                var box = home.Everything.OfType<TextBox>().First(t => t.AccessibleName == Words.InspectClipboard);
                typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(box, [new KeyEventArgs(Keys.Shift | Keys.A)]);
                check(app.S.Inspect == old && home.TestNote == Words.ShortcutWrites, "and refused with its reason");
            });
        }

        // Almost transparent, never in front, and every click goes through.
        void Shown()
        {
            Home Quiet(Session app, int page)
            {
                var home = new Home(app, page) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Opacity = .01, TestQuiet = true };
                SetWindowLongW(home.Handle, -20, GetWindowLongW(home.Handle, -20) | 0x20 | 0x08000000);
                home.Show(); app.Window = home; Wait(250); return home;
            }
            With(1, (app, _, _) =>
            {
                using var home = Quiet(app, 1); home.TestSlot("Boots"); home.RefreshPage(); Wait(200);
                bool Sees(string name) { home.Refresh(); return home.TestBody.Painted.Any(t => t.Contains(name)); }
                bool had = Sees("Old Trail");
                home.WindowState = FormWindowState.Minimized; Wait(150);
                app.ApplyAutomatic("Boots", Trail("Worn Away"), false); home.WindowState = FormWindowState.Normal; Wait(300);
                check(had && Sees("Worn Away") && !Sees("Old Trail"), "the equipment page shows what changed while the window was minimized");
                home.WindowState = FormWindowState.Maximized; Wait(300); var large = home.ClientSize;
                home.WindowState = FormWindowState.Minimized; Wait(150); app.Open(); Wait(300);
                check(home.WindowState == FormWindowState.Maximized && home.ClientSize == large, $"a maximized window comes back maximized, not {home.WindowState}");
                home.Close();
            });
            With(3, (app, _, _) =>
            {
                using var home = Quiet(app, 3); Box(home, "Life").Text = "1234";
                home.WindowState = FormWindowState.Minimized; Wait(150); app.Open(); Wait(300);
                check(home.Page == 3 && Box(home, "Life").Text == "1234", "typed values are there when the tray brings the window back: " + Box(home, "Life").Text);
                home.Close();
            });
            With(0, (app, _, _) =>
            {
                var before = ActionButton.MotionOverride; ActionButton.MotionOverride = true; app.Replies.AddRange(Showcase.Replies());
                try
                {
                    int Pictures() { for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); Application.DoEvents(); } using var me = System.Diagnostics.Process.GetCurrentProcess(); return (int)GetGuiResources(me.Handle, 0); }
                    void Round(int n)
                    {
                        for (int i = 0; i < n; i++)
                        {
                            var home = Quiet(app, 0);
                            if (i % 2 == 0) { app.Replies[0] = Showcase.Replies()[i / 2 % 3] with { Name = "Trail " + i }; home.RefreshPage(); Wait(120); } else { home.Go(1); Wait(90); }
                            home.Close(); home.Dispose(); app.Window = null; Wait(10);
                        }
                    }
                    Round(4); int first = Pictures(); Round(16); int last = Pictures();
                    check(last - first <= 6, $"closed windows leave no pictures behind: {first} to {last}");
                }
                finally { ActionButton.MotionOverride = before; }
            });
        }

        void Queues()
        {
            With(0, (app, home, _) =>
            {
                // Five items whose swapped questions never come back. Each one was waited for on its own.
                var answers = new Service { Swapped = "Old Trail", SwappedMs = 60000 }; using var client = new HttpClient(answers); app.Simulation = client;
                for (int i = 0; i < 4; i++) app.Queue.Add(Trail("Trail " + (char)('A' + i), 60 + i), 0, true);
                long began = Environment.TickCount64; var work = app.SimulateRequest(app.Queue.Take(long.MaxValue, true));
                Until(() => work.IsCompleted, 30000); long took = Environment.TickCount64 - began;
                check(app.Replies.Count == 4 && took < Session.MirrorWait + 3000, $"swapped questions share one wait: {took} ms for {app.Replies.Count}");
            });
            With(0, (app, home, _) =>
            {
                // An answer that cannot be read leaves the item in a paused queue. The same copy then only made a sound.
                using var client = new HttpClient(new Service { Refuse = () => new(HttpStatusCode.TooManyRequests) }); app.Simulation = client;
                app.Queue.Add(Trail("First Trail"), 0, true); var work = app.SimulateRequest(app.Queue.Take(long.MaxValue, true)); app.Queue.Add(Trail("Second Trail"), 0, true); Until(() => work.IsCompleted);
                if (app.Queue.Paused) { app.AskStatus = ""; app.Enqueue(Trail("Second Trail")); }
                check(app.Queue.Paused && app.AskStatus == Words.PendingQueue, "a copy that waits in a paused queue says so: " + app.AskStatus);
            });
            With(0, (app, home, _) =>
            {
                using var client = new HttpClient(new Service()); app.Simulation = client;
                app.P.Skills.Add(null!); app.Queue.Add(Trail(), 0, true); Exception? thrown = null;
                try { var work = app.SimulateRequest(app.Queue.Take(long.MaxValue, true)); Until(() => work.IsCompleted); thrown = work.Exception; } catch (Exception e) { thrown = e; }
                check(thrown == null && app.Queue.Active.Length == 0 && !app.Asking, "a request that cannot be written does not hold the queue");
                app.P.Skills.RemoveAll(g => g == null);
            });
        }
    }
}
internal sealed partial class Home { internal bool TestQuiet; protected override bool ShowWithoutActivation => TestQuiet; }
partial class Session
{
    internal bool TestDraftIsFresh => currentDraft is { } draft && draft.Same(ReviewLog.BuildKey(P), Route, S.ReplyLanguage, draft.Items);
}
#endif
