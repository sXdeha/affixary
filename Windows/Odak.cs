using static Lens.Theme;
namespace Lens;

// Presentation only. Never infer an action from free text, or write back to the reply.
internal static class Odak
{
    internal const int Unit=4, Gap=8, Inset=12, Group=16, Section=24, Margin=32;
    internal const int Title=26, Decision=26, Heading=16, Body=14, Note=13, Meta=12, Compact=18;
    internal static Color Selected => Obsidian.SelectedFill;

    internal static string Action(LootReply r, Item? candidate = null)
    {
        if(r.ProtectFromSale)return Words.English?"Do not sell":"Satma";
        if (r.Doctor || r.Unreadable || r.Local) return DecisionHeadline.Format(r, candidate);
        if (r.Verdict is "BUY" or "TEMP" && string.IsNullOrWhiteSpace(r.Price)) return Words.PriceCheck;
        if (r.Evidence == Evidence.Missing && r.Verdict is "TAK" or "GİY" or "BUY" or "TEMP" or "SAT" or "PARÇALA")
            return Words.CheckMissing;
        if (Condition(r).Length > 0)
        {
            if (r.Verdict is "TAK" or "GİY") return Words.ConditionalEquip;
            if (r.Verdict is "BUY" or "TEMP") return Words.ConditionalBuy;
        }
        return DecisionHeadline.Format(r, candidate);
    }

    // A shortfall can block a swap. Absence of a shortfall never authorizes one.
    internal static string GapFor(Profile profile, Item? next, string slot)
    {
        if (next == null || next.Unidentified || profile.Estimated ||
            !Slots.For(next.Kind).Contains(slot) || !LiveBuild.SlotsFor(profile).Contains(slot) ||
            profile.At(slot) is not { Unidentified: false } worn || profile.Sources.GetValueOrDefault(slot) == AutoGear.Drop) return "";
        var asked = Rules.Asked(profile, next, slot);
        foreach (string key in Item.Attr)
        {
            if (!asked.TryGetValue(key, out int need) || !profile.Totals.TryGetValue(key, out int value)) continue;
            double remaining = value - worn[key];
            if (remaining >= 0 && need > remaining) return Words.Deficit(need - remaining, ChatDraft.StatName(key));
        }
        return "";
    }

    internal static string SlotFor(LootReply r, Item? candidate) =>
        r.Slot.Length == 0 && candidate != null && Slots.For(candidate.Kind) is [string slot] ? slot : r.Slot;

    internal static string Headline(LootReply r, string gap, Item? candidate = null) =>
        !r.ProtectFromSale && gap != "" && r.Verdict is "TAK" or "GİY" or "KONTROL" && !r.Unreadable && !r.Local
            ? Words.WaitEquip + " · " + gap : Action(r, candidate);

    // The share belongs to the model's own answer. It is not shown when something else settled the matter.
    internal static bool Judged(LootReply r) => !r.NeedsGear && !r.Counted && r.LocalGuard == null;
    internal static bool Guarded(LootReply r) => !r.Local && !r.Unreadable && !r.Doctor &&
        r.Verdict is "TAK" or "GİY" or "BUY" or "TEMP" or "SAT" or "PARÇALA" &&
        (r.Evidence == Evidence.Missing ||
         (r.Verdict is "BUY" or "TEMP" && string.IsNullOrWhiteSpace(r.Price)) ||
         Condition(r).Length > 0);

    internal static string Summary(LootReply r, IReadOnlyList<Obsidian.DeltaRow> rows)
    {
        if(r.LocalGuard is {Length:>0} guard)return guard;
        if (!Guarded(r)) return r.Reason;
        if (r.Verdict is "BUY" or "TEMP" && string.IsNullOrWhiteSpace(r.Price)) return Words.PriceHelp;
        if (r.Evidence == Evidence.Missing) return Words.VerifyMissingStatsAndEquipped;
        if (r.Verdict is "SAT" or "PARÇALA") return string.IsNullOrWhiteSpace(r.Reason) ? Words.SaleReview : r.Reason;
        var gain = rows.FirstOrDefault(row => row.Positive == true);
        var loss = rows.FirstOrDefault(row => row.Positive == false);
        if (gain != null && r.Verdict is "TAK" or "GİY" or "BUY" or "TEMP")
            return Words.Advantage(gain.Label, loss?.Label ?? "");
        return Words.CheckSpecialEffectsAndSkill;
    }

    internal static Color Signal(LootReply r) =>
        r.Unreadable || Guarded(r) ? Warn : Popup.Ink(r.Verdict);

    // What else is worth a line below the verdict. The panel and the window show the same.
    internal static IEnumerable<(string Text, Color Ink)> Extras(Profile p, LootReply r, Item? item, string slot)
    {
        if (item == null || slot == "") yield break;
        var mods = r.Out is { Upgrade: true } ? UpgradePath.Wanted(p, item, slot) : r.Out is { Trade: true } ? ModTiers.Strong(item) : [];
        if (mods.Length > 0) yield return (r.Out!.Upgrade ? Words.FitsBuild(mods.Take(3)) : Words.TopRolls(mods.Take(3)), Theme.Good);
        if (r.Archive == null && r.With is { Later: true } next) yield return (Words.FitsAfter(next.Name, next.Slot), Theme.Good);
        // Spirit is only a number until the player knows what it can hold.
        if (r.Archive == null && !r.Local && SpiritSense.Worth(p, item, slot) && SpiritSense.Note(p, item, slot) is { Length: > 0 } spirit) yield return (spirit, SpiritSense.Rises(p, item, slot) ? Theme.Good : Theme.Warn);
    }
    internal static string Condition(LootReply r) =>
        r.Verdict is "SAT" or "PARÇALA" or "PASS" or "ATLA" or "GEÇ" ? "" :
        DecisionHeadline.HasConcreteTrigger(r.Conditions) && !DecisionHeadline.CoversCondition(r) ? r.Conditions : "";

    // A plain list of requirements reads as a sentence. Words of a written model stay as they are.
    internal static string Later(LootReply card) => System.Text.RegularExpressions.Regex.IsMatch(card.Conditions, @"^[A-Z][a-z]+ \d+(?:, [A-Z][a-z]+ \d+)*$") ? Words.WhenMet(card.Conditions) : card.Conditions;

    internal static string CleanReason(string text, string slot, bool compact)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string s = text.Trim();
        if (!string.IsNullOrWhiteSpace(slot))
        {
            foreach (string sep in new[] { " · ", " - ", ": ", " — " })
            {
                string prefix = slot + sep;
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s[prefix.Length..].TrimStart();
                    break;
                }
            }
        }
        return s;
    }
}
