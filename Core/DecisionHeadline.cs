namespace Lens;

// Action-oriented decision headlines for Odak UI surfaces (Overlay, Home, Vendor Mode, History).
// Reflects verified stash conditions directly in the headline without adding new badges or weakening validation.
public static class DecisionHeadline
{
    const int MaxTriggerLength = 32;

    static readonly string[] StripPrefixes =
    [
        "condition:", "conditions:", "koşul:", "koşullar:", "requires:", "require:", "gerekli:", "gereksinim:",
        "keep until ", "stash until ", "hold until ", "save until ", "wait until ", "use at ", "equip at ",
        "sakla:", "sakla -", "sakla ·", "şuna kadar sakla:", "kadar sakla:"
    ];

    public static bool HasConcreteTrigger(string? conditions) => !string.IsNullOrWhiteSpace(ExtractTrigger(conditions));

    public static string ExtractTrigger(string? conditions)
    {
        if (string.IsNullOrWhiteSpace(conditions)) return "";
        string raw = conditions.Trim();
        if (raw is "-" or "?" or "None" or "none" or "Yok" or "yok" or "N/A" or "n/a" or "unknown" or "Unknown")
            return "";

        // Take only the first concise clause when multiple clauses are separated.
        int cut = raw.IndexOfAny(['·', ';', '\n', '\r']);
        if (cut > 0) raw = raw[..cut].Trim();
        int period = raw.IndexOf(". ", StringComparison.Ordinal);
        if (period > 0) raw = raw[..period].Trim();
        raw = raw.TrimEnd('.', ',', ':', ';', ' ');

        foreach (string prefix in StripPrefixes)
        {
            if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                raw = raw[prefix.Length..].Trim();
                break;
            }
        }

        if (raw.Length == 0 || raw is "-" or "?" or "None" or "Yok") return "";
        if (raw.Length <= MaxTriggerLength) return raw;

        int space = raw.LastIndexOf(' ', MaxTriggerLength);
        return space >= 12 ? raw[..space].TrimEnd(',', ':', ';', '-', ' ') + "…" : raw[..(MaxTriggerLength - 1)].TrimEnd() + "…";
    }

    public static bool CoversCondition(LootReply reply)
    {
        if (reply.Verdict != "SAKLA" || string.IsNullOrWhiteSpace(reply.Conditions)) return false;
        string trigger = ExtractTrigger(reply.Conditions);
        if (trigger.Length == 0 || trigger.EndsWith('…')) return false;
        string normalized = reply.Conditions.Trim().TrimEnd('.', ',', ':', ';', ' ');
        return string.Equals(trigger, normalized, StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatDisposal(Item? item, string verdict, bool en)
    {
        if (item != null)
        {
            if (item.Sockets > 0 || item.Quality > 0) return en ? "Salvage" : "Salvage et";
            if (item.Rarity is "Rare" or "Unique") return en ? "Disenchant" : "Disenchant et";
            return en ? "Sell" : "Sat";
        }
        return verdict == "PARÇALA"
            ? (en ? "Disenchant" : "Disenchant et")
            : (en ? "Sell" : "Sat");
    }

    public static string Format(LootReply reply, Item? candidate = null)
    {
        if (reply.Doctor) return Words.Nav[5];
        if (reply.Unreadable) return Words.UnreadableReply;
        bool en = Words.English;
        return reply.Verdict switch
        {
            "TAK" when reply.With is { Later: false } => Words.EquipTogether,
            "TAK" or "GİY" => en ? "Equip now" : "Şimdi tak",
            "KORU" => en ? "Keep current gear" : "Mevcut eşyada kal",
            "SAKLA" => FormatStash(reply.Conditions, en),
            "SAT" or "PARÇALA" => FormatDisposal(candidate, reply.Verdict, en),
            "ATLA" or "GEÇ" => en ? "Skip" : "Geç",
            "KONTROL" => en ? "Check first" : "Önce kontrol et",
            "BUY" => en ? "Buy now" : "Satın al",
            "TEMP" => en ? "Buy (temporary)" : "Geçici satın al",
            "PASS" => en ? "Do not buy" : "Satın alma",
            "VALUE" => en ? "Check price" : "Fiyatı kontrol et",
            "TAKILI" or "MATCH" => en ? "Already equipped" : "Zaten takılı",
            "LEVEL" => en ? "Level too low" : "Seviye yetersiz",
            "IDENTIFY" => en ? "Identify first" : "Önce tanımla",
            _ => reply.Decision
        };
    }

    static string FormatStash(string? conditions, bool en)
    {
        string trigger = ExtractTrigger(conditions);
        if (trigger.Length > 0) return (en ? "Stash · " : "Sakla · ") + trigger;
        return en ? "Stash (verify use)" : "Koşullu sakla";
    }
}
