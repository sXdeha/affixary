namespace Lens;

public readonly record struct TextSpan(int Start, int Length, bool Highlight);

/// <summary>
/// Matches verified PoE 2 item names inside AI-generated explanations using structured
/// item data only. Enforces strict word boundaries and rejects generic words/slots
/// so ordinary prose is never highlighted by mistake.
/// </summary>
public static class ItemHighlight
{
    static readonly HashSet<string> BlockedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        // Slots & hands
        "Main I", "Off I", "Main II", "Off II", "Main Hand", "Off Hand",
        "Helmet", "Body", "Body Armour", "Gloves", "Boots", "Belt", "Amulet",
        "Ring", "Ring L", "Ring R", "Rings", "Weapon", "Weapons", "Flask", "Charm",
        // Generic item classes
        "Dagger", "Daggers", "Wand", "Wands", "Bow", "Bows", "Staff", "Staves",
        "Sceptre", "Sceptres", "Quarterstaff", "Crossbow", "Mace", "Sword", "Axe",
        "Shield", "Quiver", "Focus", "Buckler", "Spear", "Flail", "Trap", "Traps",
        // Common stats & currencies
        "Life", "Mana", "Spirit", "Energy Shield", "Armour", "Evasion", "Evasion Rating",
        "Strength", "Dexterity", "Intelligence", "Fire", "Cold", "Lightning", "Chaos",
        "Physical", "Elemental", "Resistance", "Resistances", "Damage", "Attack Speed",
        "Cast Speed", "Movement Speed", "Critical", "Accuracy", "Gold", "Shard", "Shards",
        "Level", "Quality", "Sockets", "Item", "Gear", "Slot", "Build", "Set", "Act",
        // Rarities & verdicts
        "Normal", "Magic", "Rare", "Unique", "Common", "Unknown", "None", "Empty",
        "Equip", "Keep", "Sell", "Stash", "Check", "Buy", "Pass", "Temp", "Value",
        "Tak", "Koru", "Sat", "Sakla", "Kontrol", "Al", "Geç"
    };

    public static bool IsValidItemName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string trimmed = name.Trim();
        if (trimmed.Length is < 3 or > 80) return false;
        if (trimmed.Any(char.IsControl)) return false;
        if (!trimmed.Any(char.IsLetter)) return false;
        if (BlockedWords.Contains(trimmed)) return false;
        return true;
    }

    public static IReadOnlyList<string> CollectVerifiedNames(
        Profile? profile,
        LootReply? reply = null,
        IEnumerable<LootReply>? batch = null,
        Item? candidate = null,
        Item? current = null)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? raw)
        {
            if (!IsValidItemName(raw)) return;
            set.Add(raw!.Trim());
        }

        if (reply is { Doctor: false }) Add(reply.Name);
        Add(candidate?.Name);
        Add(current?.Name);

        if (batch != null)
        {
            foreach (var r in batch)
            {
                if (r is { Doctor: false }) Add(r.Name);
            }
        }

        if (profile != null)
        {
            foreach (var slot in profile.Gear.Keys)
            {
                if (profile.ReadSlot(slot) is Item worn) Add(worn.Name);
            }
            foreach (var change in profile.Changes)
            {
                Add(change.Before);
                Add(change.After);
            }
            if (profile.TargetBuild is { UniqueDependencies.Count: > 0 } tb)
            {
                foreach (var unique in tb.UniqueDependencies) Add(unique);
            }
        }

        if (set.Count == 0) return [];
        var list = set.ToList();
        // Longest names first so multi-word names always win over shorter substrings.
        list.Sort(static (a, b) =>
        {
            int cmp = b.Length.CompareTo(a.Length);
            return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a, b);
        });
        return list;
    }

    static bool IsBoundaryBefore(string text, int index) =>
        index <= 0 || !char.IsLetterOrDigit(text[index - 1]);

    static bool IsBoundaryAfter(string text, int end) =>
        end >= text.Length || !char.IsLetterOrDigit(text[end]);

    public static IReadOnlyList<TextSpan> Split(string? text, IReadOnlyList<string>? verifiedNames)
    {
        if (string.IsNullOrEmpty(text)) return [];
        if (verifiedNames == null || verifiedNames.Count == 0)
            return [new TextSpan(0, text.Length, false)];

        var spans = new List<TextSpan>();
        int normalStart = 0;
        int i = 0;

        while (i < text.Length)
        {
            int matchedLen = 0;
            if (IsBoundaryBefore(text, i))
            {
                for (int k = 0; k < verifiedNames.Count; k++)
                {
                    string name = verifiedNames[k];
                    int len = name.Length;
                    if (i + len > text.Length) continue;
                    if (!IsBoundaryAfter(text, i + len)) continue;
                    if (!text.AsSpan(i, len).Equals(name.AsSpan(), StringComparison.OrdinalIgnoreCase)) continue;

                    // Extra guard: single-word item names (e.g. a 1-word Unique like "Ingenuity")
                    // must start with an uppercase letter in prose so lowercase words never match.
                    bool singleWord = !name.Contains(' ');
                    if (singleWord && !char.IsUpper(text[i])) continue;

                    matchedLen = len;
                    break;
                }
            }

            if (matchedLen > 0)
            {
                if (i > normalStart) spans.Add(new TextSpan(normalStart, i - normalStart, false));
                spans.Add(new TextSpan(i, matchedLen, true));
                i += matchedLen;
                normalStart = i;
            }
            else
            {
                i++;
            }
        }

        if (normalStart < text.Length)
            spans.Add(new TextSpan(normalStart, text.Length - normalStart, false));

        return spans;
    }
}
