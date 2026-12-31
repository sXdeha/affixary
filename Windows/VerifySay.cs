#if VERIFY_UI
using System.Text;
using System.Text.Json;
namespace Lens;

// Writes what the card says for the invented cases of Trial (Trial -- --cikar <file>), closed and open, in both languages and for both
// answers of the model. LENS_PART=2/4 takes every fourth case from the second on. Nothing is sent.
internal static class VerifySay
{
    sealed record Case(string Id, string Why, State State, string Raw, bool Vendor, string Slot);
    internal static void Run(string file)
    {
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllText(file))!;
        // LENS_SHOW=id:EQUIP:tr:open,id:KEEP:en:closed puts these cards side by side into one picture instead.
        if (Environment.GetEnvironmentVariable("LENS_SHOW") is { Length: > 0 } list) { Show(file, cases, list.Split(',')); return; }
        var part = (Environment.GetEnvironmentVariable("LENS_PART") ?? "1/1").Split('/').Select(int.Parse).ToArray();
        string dir = Path.Combine(Path.GetTempPath(), "affixary-say-" + Guid.NewGuid().ToString("N")); var text = new StringBuilder();
        try
        {
            foreach (var one in cases.Where((_, i) => i % part[1] == part[0] - 1))
            {
                text.Append("# ").Append(one.Id).Append("  ").AppendLine(one.Why);
                foreach (string language in new[] { "tr", "en" }) foreach (bool take in new[] { true, false })
                {
                    try { text.AppendLine(Say(one, language, take, dir)); }
                    catch (Exception e) { text.AppendLine($"!! {language} {take} {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Lens."))?.Trim()}"); }
                }
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        File.WriteAllText($"{file}.{part[0]}.txt", text.ToString());
    }
    static void Show(string file, Case[] cases, string[] wanted)
    {
        string dir = Path.Combine(Path.GetTempPath(), "affixary-say-" + Guid.NewGuid().ToString("N")); var shots = new List<Bitmap>();
        try
        {
            foreach (var w in wanted.Select(x => x.Split(':')))
                Say(cases.First(c => c.Id == w[0]), w[2], w[1] == "EQUIP", dir, card => { card.TestOpen(w[3] == "open"); shots.Add(card.Whole(144)); });
            using var all = new Bitmap(shots.Sum(s => s.Width + 24) + 24, shots.Max(s => s.Height) + 48);
            using (var g = Graphics.FromImage(all))
            {
                g.Clear(Color.FromArgb(52, 58, 64)); int x = 24;
                foreach (var s in shots) { g.DrawImageUnscaled(s, x, 24); x += s.Width + 24; }
            }
            all.Save(file + ".png");
        }
        finally { shots.ForEach(s => s.Dispose()); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
    // The model answers every question it is asked. Only the verdict is chosen.
    static string Answer(string prompt, bool take, string slot)
    {
        using var asked = JsonDocument.Parse(prompt); var answers = new Dictionary<string, object>();
        foreach (var q in asked.RootElement.GetProperty("questions").EnumerateObject())
        {
            var options = q.Value.GetProperty("criteria").EnumerateObject().Select(x => x.Name).ToArray();
            string pick = q.Name.StartsWith("decision") ? options.First(o => take ? o is "EQUIP" or "BUY" : o is "KEEP" or "PASS") : options.FirstOrDefault(o => o == slot.Replace(' ', '_')) ?? options[0];
            answers[q.Name] = new { choice = pick, probabilities = options.ToDictionary(o => o, o => o == pick ? .9 : .1 / Math.Max(1, options.Length - 1)) };
        }
        return JsonSerializer.Serialize(answers);
    }
    static string Say(Case one, string language, bool take, string dir, Action<Popup>? show = null)
    {
        var state = JsonSerializer.Deserialize<State>(JsonSerializer.Serialize(one.State))!;
        state.UiLanguage = state.ReplyLanguage = language; state.ChatMode = state.UseApi = true; state.ProviderId = "google"; state.ReplySound = false; Words.Apply(state);
        using var app = new Session(new Store(dir), state, () => "") { TestBridge = true };
        // LENS_VENDOR=1 asks for every item as if a vendor sold it.
        bool sold = Environment.GetEnvironmentVariable("LENS_VENDOR") == "1";
        var item = Reader.Parse(one.Raw + (sold ? "\n--------\nCost: 900 Gold" : "")); item.Vendor = one.Vendor || sold;
        var request = new UniversalRequest(app.P, app.S, DecisionModel.Id, [item]) { Pairs = new() };
        if (request.Mirror(app.P, DecisionModel.Id, 0, null) != null) request.Reverse[0] = take ? .1 : .9;
        var rows = request.Read(app.P, app.S, DecisionModel.Id, Answer(request.Prompt, take, one.Slot), out _, out string why);
        if (rows.Length == 0) return $"!! {language} {(take ? "EQUIP" : "KEEP")} not read: {why}";
        using var card = new Popup(app, null, "GPT  /  ", rows) { Sample = item };
        if (show != null) { show(card); return ""; }
        string Read(bool open) { card.TestOpen(open); card.Whole(96).Dispose(); return string.Join(" | ", card.TestEvery); }
        return $"{language} {(take ? "EQUIP" : "KEEP "),-5} {rows[0].Verdict,-8} raw:    {rows[0].Gains} / {rows[0].Losses} / {rows[0].Reason}\n{language} {(take ? "EQUIP" : "KEEP "),-5} {rows[0].Verdict,-8} closed: {Read(false)}\n{language} {(take ? "EQUIP" : "KEEP "),-5} {rows[0].Verdict,-8} open:   {Read(true)}";
    }
}
#endif
