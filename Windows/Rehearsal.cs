namespace Lens;

/// <summary>
/// The first verdict of a session stood still for a fifth of a second, because its code was compiled while the card should
/// already have been moving. The same steps now run once before it, with an invented item. No window is shown, nothing is
/// sent, kept or heard, and no record of the player changes.
/// </summary>
internal static class Rehearsal
{
    const string Worn = "Item Class: Boots\nRarity: Rare\nWarm Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";
    // What the transport hands on. It has taken the answers out of their envelope already.
    internal static string Answer(bool equip) => "{\"decision\":{\"choice\":\"" + (equip ? "EQUIP" : "KEEP") + "\",\"probabilities\":{\"EQUIP\":" + (equip ? "0.9" : "0.1") + ",\"KEEP\":" + (equip ? "0.1" : "0.9") + "}}}";

    static (State State, Profile Hero, Item Item) Invent(string provider)
    {
        var state = new State { ChatMode = true, UseApi = true, ProviderId = provider };
        var hero = state.Active; hero.Level = hero.SheetLevel = 30; hero.Plan = "Lightning Arrow"; hero.PlanPending = false; hero.Record("Boots", Reader.Parse(Worn));
        return (state, hero, Reader.Parse(Worn.Replace("Warm Trail", "Early Trail").Replace("+10", "+20").Replace("Fire", "Cold")));
    }

    // Both parts have come to their end. A step that fails ends its part, the tests want to know why.
    internal static volatile bool Finished, Thought;
    internal static string Trouble = "", Took = "";
    static void Failed(Exception e) => Trouble += e.GetType().Name + " " + e.Message + " " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim() + "\n";
    // Everything between the copy and the answer. None of it belongs to a window, so it runs beside the program.
    static int thought;
    internal static void Think(string provider, string model)
    {
        if (Interlocked.Exchange(ref thought, 1) != 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                // The switch finishes its movement first.
                await Task.Delay(500);
                await Run(provider, model);
            }
            catch (Exception e) { Failed(e); /* The first item does the same work itself. */ }
            Thought = true;
        });
    }
    internal static async Task Run(string provider, string model)
    {
        var (state, hero, item) = Invent(provider);
        var queue = new SmartQueue(); queue.Add(item, 0, false); var group = queue.Take(long.MaxValue / 2, false);
        PrivateStore.Warm([.. queue.Active.Select(i => new PrivateStore.Pending(i.Raw, i.Vendor))]);
        _ = Compare.All(hero, item);
        foreach (bool equip in new[] { true, false })
        {
            string said = Answer(equip);
            var request = new UniversalRequest(hero, state, model, group.Length == 0 ? [item] : group) { Pairs = new() };
            _ = request.Prompt; _ = request.Matches(hero, state, model); _ = request.Mirror(hero, model, 0, null); _ = request.Mirror(hero, model, 0, said);
            _ = DecisionModel.Share(hero, hero.At("Boots")!, "Boots", said);
            await Pairing.Join(request, hero, state, model, said, [], _ => null, _ => Task.FromResult(new TransportResult(ApiError.None, said)), () => true);
            var rows = request.Read(hero, state, model, said, out _, out string why);
            if (rows.Length == 0) throw new InvalidDataException(why);
            ReviewLog.Warm(hero, item, rows);
            if (rows.Length > 0) _ = DecisionModel.ExplainPrompt(hero, item, rows[0], state.ReplyLanguage);
            foreach (var row in rows) { _ = LensCue.For(row, item, ""); _ = ModTiers.Of(item); }
        }
        queue.Finish(group, true, false); queue.RemoveWorn(hero);
    }

    // The cards belong to the thread of the window. They are rehearsed there in small steps, and only while nothing moves.
    static bool begun;
    internal static void Begin(Session app, int wait)
    {
        if (begun) return;
        begun = true;
        var steps = new Queue<Action>(Steps(app)); var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1, wait) };
        timer.Tick += (_, _) =>
        {
            if (app.Ending) { timer.Dispose(); return; }
            timer.Interval = 90; Warmup.Start();
            if (!Warmup.Done || MotionClock.Active || app.Asking || app.Overlay != null || Busy()) return;
            if (!steps.TryDequeue(out var step)) { timer.Dispose(); return; }
            double at = MotionClock.NowMs;
            try { step(); }
            catch (Exception e) { steps.Clear(); Failed(e); /* The first card does the same work itself. */ }
            Took += $"{MotionClock.NowMs - at:0} ";
            if (steps.Count == 0) Finished = true;
        };
        timer.Start();
    }
    // Somebody works in the window right now.
    static bool Busy() => Form.ActiveForm != null && GetLastInputInfo(ref last) && unchecked((uint)Environment.TickCount - last.At) < 600;
    struct Input { public int Size; public uint At; }
    static Input last = new() { Size = 8 };
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input input);

    internal static IEnumerable<Action> Steps(Session app)
    {
        var (state, hero, item) = Invent("google"); LootReply[] rows = [];
        Popup? wait = null, card = null, note = null;
        yield return () =>
        {
            rows = new UniversalRequest(hero, state, DecisionModel.Id, [item]).Read(hero, state, DecisionModel.Id, Answer(true), out _, out string why);
            if (rows.Length == 0) throw new InvalidDataException(why);
        };
        yield return () => wait = new(app, null, Popup.Pending);
        for (int part = 0; part < Popup.Parts; part++) { int k = part; yield return () => wait!.Rehearse(k); }
        yield return () => { card = new(app, null, "GPT  /  ", rows) { Sample = item }; card.GrowFrom(wait!); };
        for (int part = 0; part < Popup.Parts; part++) { int k = part; yield return () => card!.Rehearse(k); }
        yield return () => note = new(app, null, "") { Notice = new("Boots", item.Name, "Warm Trail", "", Words.GearUpdatedTitle, Words.GearReplacedDetail("Warm Trail", item.Name), false, false, false) };
        for (int part = 0; part < Popup.Parts; part++) { int k = part; yield return () => note!.Rehearse(k); }
        yield return () => { wait!.Dispose(); card!.Dispose(); note!.Dispose(); };
    }
}
