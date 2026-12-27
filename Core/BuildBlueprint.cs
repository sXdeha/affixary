using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Lens;

public sealed partial class Profile
{
    public BuildBlueprint? TargetBuild { get; set; }
}

public sealed class ProgressionStage
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = ""; // leveling | transition | endgame
    public int MinLevel { get; set; }
    public int MaxLevel { get; set; }
    public string ActHint { get; set; } = "";
    public string Requirements { get; set; } = "";
    public string Summary { get; set; } = "";

    public ProgressionStage Clone() => new()
    {
        Name = Name, Kind = Kind, MinLevel = MinLevel, MaxLevel = MaxLevel,
        ActHint = ActHint, Requirements = Requirements, Summary = Summary
    };

    public bool Normalize(out bool flagged)
    {
        bool f1, f2, f3, f4, f5;
        Name = BuildBlueprint.CleanText(Name, 64, out f1);
        Kind = (Kind ?? "").Trim().ToLowerInvariant();
        if (Kind is not ("leveling" or "transition" or "endgame")) Kind = "";
        MinLevel = Math.Clamp(MinLevel, 0, 100);
        MaxLevel = Math.Clamp(MaxLevel, 0, 100);
        if (MinLevel > 0 && MaxLevel > 0 && MaxLevel < MinLevel) (MinLevel, MaxLevel) = (MaxLevel, MinLevel);
        ActHint = BuildBlueprint.CleanText(ActHint, 48, out f2);
        Requirements = BuildBlueprint.CleanText(Requirements, 120, out f3);
        Summary = BuildBlueprint.CleanText(Summary, 160, out f4);
        f5 = false;
        flagged = f1 || f2 || f3 || f4 || f5;
        // A level range with a kind is enough to know when a stage begins, also without a name.
        return Name != "" || Summary != "" || Requirements != "" || Kind != "" && (MinLevel > 0 || MaxLevel > 0 || ActHint != "");
    }

    public bool ValidForStore() =>
        Name is not null and { Length: <= 64 } && !Name.Any(char.IsControl) &&
        Kind is "" or "leveling" or "transition" or "endgame" &&
        MinLevel is >= 0 and <= 100 && MaxLevel is >= 0 and <= 100 &&
        ActHint is not null and { Length: <= 48 } && !ActHint.Any(char.IsControl) &&
        Requirements is not null and { Length: <= 120 } && !Requirements.Any(char.IsControl) &&
        Summary is not null and { Length: <= 160 } && !Summary.Any(char.IsControl);
}

public sealed record ProgressionState(string Stage, string StageLabel, bool Certain, string Basis, string StageSummary = "", string Requirements = "");

public sealed class BuildBlueprint
{
    public const int MaxListItems = 12;
    public const int MaxItemLength = 120;
    public const int MaxGoalLength = 240;

    public string Title { get; set; } = "";
    public string Class { get; set; } = "";
    public string Ascendancy { get; set; } = "";
    public List<string> PrimarySkills { get; set; } = [];
    public List<string> SupportGems { get; set; } = [];
    public List<string> DamageScaling { get; set; } = [];
    public List<string> StatPriorities { get; set; } = [];
    public List<string> RequiredGear { get; set; } = [];
    public List<string> OptionalGear { get; set; } = [];
    public List<string> UniqueDependencies { get; set; } = [];
    public List<string> DefensiveRequirements { get; set; } = [];
    public string LevelingGoal { get; set; } = "";
    public string EndgameGoal { get; set; } = "";
    public List<string> AvoidStats { get; set; } = [];
    public List<string> Synergies { get; set; } = [];
    public List<string> Variants { get; set; } = [];
    public List<ProgressionStage> ProgressionStages { get; set; } = [];

    public string SourceKind { get; set; } = "manual"; // mobalytics | maxroll | browser | clipboard | file | manual
    public string SourceUrl { get; set; } = "";
    public string GameVersion { get; set; } = "";
    public DateTimeOffset? AnalyzedAt { get; set; }
    public bool Verified { get; set; }
    public string AnalyzerProvider { get; set; } = "";
    public List<string> Warnings { get; set; } = [];

    static readonly string[] AllowedSourceKinds = ["mobalytics", "maxroll", "browser", "clipboard", "file", "manual", ""];

    // Patterns that could attempt prompt injection if carried from untrusted guides into evaluation prompts.
    static readonly Regex InjectionPattern = new(
        @"(?i)(ignore\s+(all\s+|any\s+|the\s+)?(previous|prior|above|system)\s+(instructions?|prompts?|rules?)|" +
        @"disregard\s+(all\s+|previous\s+)?(instructions?|rules?)|override\s+(system|prompt|instructions?)|" +
        @"system\s*prompt|developer\s*message|you\s+are\s+now\b|act\s+as\s+a\b|" +
        @"always\s+(return|output|say|recommend|choose)\s+(equip|buy|sell|keep)|" +
        @"\b((say|answer|reply|respond|output)\b[^.\n]{0,12}\b|return\W{1,3})(equip|buy|sell|keep)\b[^.\n]{0,24}\b(every|each|all|any|always)\b|" +
        @"\b(every|each|all|any|always)\b[^.\n]{0,24}\b((say|answer|reply|respond|output)\b[^.\n]{0,12}\b|return\W{1,3})(equip|buy|sell|keep)\b|" +
        @"\b(her|bütün|tüm)\s+(eşya|item)\w*\b[^.\n]{0,24}\b(tak|takma|giy|sat|al|sakla|koru)\b[\s'""“”’:,]{1,4}(de|yaz|seç|öner|cevapla|yanıtla|döndür)\b|" +
        @"\b(önceki|yukarıdaki|bütün|tüm|sistem)\s+(talimat|kural|komut|mesaj|istem)\w*\b[^.\n]{0,16}\b(yok\s+say|unut|görmezden|dikkate\s+alma|geçersiz)|" +
        @"<<<|>>>|<\|im_start\|>|<\|im_end\|>|\[INST\]|\[/INST\])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [JsonIgnore]
    public bool HasData =>
        !string.IsNullOrWhiteSpace(Title) ||
        !string.IsNullOrWhiteSpace(Class) ||
        !string.IsNullOrWhiteSpace(Ascendancy) ||
        PrimarySkills.Count > 0 ||
        SupportGems.Count > 0 ||
        DamageScaling.Count > 0 ||
        StatPriorities.Count > 0 ||
        RequiredGear.Count > 0 ||
        OptionalGear.Count > 0 ||
        UniqueDependencies.Count > 0 ||
        DefensiveRequirements.Count > 0 ||
        !string.IsNullOrWhiteSpace(LevelingGoal) ||
        !string.IsNullOrWhiteSpace(EndgameGoal) ||
        AvoidStats.Count > 0 ||
        Synergies.Count > 0 ||
        Variants.Count > 0 ||
        ProgressionStages.Count > 0;

    public static bool ContainsInjection(string? value) =>
        !string.IsNullOrWhiteSpace(value) && InjectionPattern.IsMatch(value);

    public static string CleanText(string? value, int maxLen, out bool flagged)
    {
        flagged = false;
        if (string.IsNullOrWhiteSpace(value)) return "";
        var sb = new StringBuilder(Math.Min(value.Length, maxLen));
        bool lastSpace = false;
        foreach (char c in value)
        {
            if (char.IsControl(c) || c is '\u200B' or '\u200C' or '\u200D' or '\uFEFF' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069'))
            {
                if (c is '\r' or '\n' or '\t')
                {
                    if (!lastSpace && sb.Length > 0) { sb.Append(' '); lastSpace = true; }
                }
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                if (!lastSpace && sb.Length > 0) { sb.Append(' '); lastSpace = true; }
                continue;
            }
            sb.Append(c);
            lastSpace = false;
            if (sb.Length >= maxLen) break;
        }
        string cleaned = sb.ToString().Trim();
        if (cleaned.Length > 0 && InjectionPattern.IsMatch(cleaned))
        {
            flagged = true;
            return "";
        }
        return cleaned;
    }

    public static List<string> CleanList(IEnumerable<string>? values, out bool flagged, int maxItems = MaxListItems, int maxLen = MaxItemLength)
    {
        flagged = false;
        var list = new List<string>();
        if (values == null) return list;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in values)
        {
            string item = CleanText(raw, maxLen, out bool bad);
            if (bad) { flagged = true; continue; }
            if (item.Length == 0 || !seen.Add(item)) continue;
            list.Add(item);
            if (list.Count >= maxItems) break;
        }
        return list;
    }

    public BuildBlueprint Clone() => new()
    {
        Title = Title,
        Class = Class,
        Ascendancy = Ascendancy,
        PrimarySkills = [.. PrimarySkills],
        SupportGems = [.. SupportGems],
        DamageScaling = [.. DamageScaling],
        StatPriorities = [.. StatPriorities],
        RequiredGear = [.. RequiredGear],
        OptionalGear = [.. OptionalGear],
        UniqueDependencies = [.. UniqueDependencies],
        DefensiveRequirements = [.. DefensiveRequirements],
        LevelingGoal = LevelingGoal,
        EndgameGoal = EndgameGoal,
        AvoidStats = [.. AvoidStats],
        Synergies = [.. Synergies],
        Variants = [.. Variants],
        ProgressionStages = ProgressionStages.Select(s => s.Clone()).ToList(),
        SourceKind = SourceKind,
        SourceUrl = SourceUrl,
        GameVersion = GameVersion,
        AnalyzedAt = AnalyzedAt,
        Verified = Verified,
        AnalyzerProvider = AnalyzerProvider,
        Warnings = [.. Warnings]
    };

    public bool Normalize(out bool injectionFiltered)
    {
        bool anyFlag = false;
        string S(string? v, int max) { string r = CleanText(v, max, out bool f); anyFlag |= f; return r; }
        List<string> L(IEnumerable<string>? v, int max = MaxItemLength) { var r = CleanList(v, out bool f, MaxListItems, max); anyFlag |= f; return r; }

        Title = S(Title, 100);
        Class = S(Class, 48);
        Ascendancy = S(Ascendancy, 48);
        PrimarySkills = L(PrimarySkills, 64);
        SupportGems = L(SupportGems, 64);
        DamageScaling = L(DamageScaling, 100);
        StatPriorities = L(StatPriorities, 100);
        RequiredGear = L(RequiredGear, MaxItemLength);
        OptionalGear = L(OptionalGear, MaxItemLength);
        UniqueDependencies = L(UniqueDependencies, MaxItemLength);
        DefensiveRequirements = L(DefensiveRequirements, 100);
        LevelingGoal = S(LevelingGoal, MaxGoalLength);
        EndgameGoal = S(EndgameGoal, MaxGoalLength);
        AvoidStats = L(AvoidStats, 100);
        Synergies = L(Synergies, MaxItemLength);
        Variants = L(Variants, 100);
        var cleanStages = new List<ProgressionStage>();
        if (ProgressionStages != null)
        {
            foreach (var st in ProgressionStages)
            {
                if (st == null) continue;
                var copy = st.Clone();
                bool ok = copy.Normalize(out bool f);
                anyFlag |= f;
                if (ok) cleanStages.Add(copy);
                if (cleanStages.Count >= 6) break;
            }
        }
        ProgressionStages = cleanStages;
        GameVersion = S(GameVersion, 32);
        AnalyzerProvider = S(AnalyzerProvider, 32);
        Warnings = L(Warnings, 160);

        SourceKind = (SourceKind ?? "").Trim().ToLowerInvariant();
        if (!AllowedSourceKinds.Contains(SourceKind)) SourceKind = "manual";
        if (string.IsNullOrWhiteSpace(SourceUrl))
        {
            SourceUrl = "";
        }
        else if (BuildGuide.ValidateUrl(SourceUrl) is { Ok: true } valid)
        {
            SourceUrl = valid.NormalizedUrl;
            if (SourceKind is "" or "manual") SourceKind = valid.SourceKind;
        }
        else
        {
            SourceUrl = "";
        }

        injectionFiltered = anyFlag;
        return HasData;
    }

    public bool ValidForStore()
    {
        if (Title is null or { Length: > 100 } || Class is null or { Length: > 48 } || Ascendancy is null or { Length: > 48 }) return false;
        if (LevelingGoal is null or { Length: > MaxGoalLength } || EndgameGoal is null or { Length: > MaxGoalLength }) return false;
        if (GameVersion is null or { Length: > 32 } || AnalyzerProvider is null or { Length: > 32 }) return false;
        if (SourceKind is null || !AllowedSourceKinds.Contains(SourceKind)) return false;
        if (SourceUrl is null || (SourceUrl.Length > 0 && !BuildGuide.ValidateUrl(SourceUrl).Ok)) return false;
        List<string>[] lists = [PrimarySkills, SupportGems, DamageScaling, StatPriorities, RequiredGear, OptionalGear, UniqueDependencies, DefensiveRequirements, AvoidStats, Synergies, Variants, Warnings];
        foreach (var list in lists)
        {
            if (list == null || list.Count > MaxListItems) return false;
            if (list.Any(s => s is null or { Length: > 160 } || s.Any(char.IsControl))) return false;
        }
        if (ProgressionStages == null || ProgressionStages.Count > 6 || ProgressionStages.Any(st => st == null || !st.ValidForStore())) return false;
        return !Title.Any(char.IsControl) && !Class.Any(char.IsControl) && !Ascendancy.Any(char.IsControl) &&
               !LevelingGoal.Any(char.IsControl) && !EndgameGoal.Any(char.IsControl);
    }

    public List<string> DetectConflicts(Profile profile)
    {
        var issues = new List<string>();
        if (!string.IsNullOrWhiteSpace(Class) && !string.IsNullOrWhiteSpace(profile.Class) &&
            !Class.Equals(profile.Class, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Words.BlueprintClassMismatch(Class, profile.Class));
        }
        if (!string.IsNullOrWhiteSpace(Ascendancy) && !string.IsNullOrWhiteSpace(profile.Ascendancy) &&
            !Ascendancy.Equals(profile.Ascendancy, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Words.BlueprintAscendancyMismatch(Ascendancy, profile.Ascendancy));
        }
        foreach (var stat in StatPriorities)
        {
            if (AvoidStats.Any(a => a.Equals(stat, StringComparison.OrdinalIgnoreCase)))
                issues.Add(Words.BlueprintStatConflict(stat));
        }
        if (UniqueDependencies.Count==0 && RequiredGear.Count==0 && ProgressionStages.Count==0 && PrimarySkills.Count == 0 && StatPriorities.Count == 0 && DamageScaling.Count == 0 &&
            string.IsNullOrWhiteSpace(LevelingGoal) && string.IsNullOrWhiteSpace(EndgameGoal))
        {
            issues.Add(Words.BlueprintSparseWarning);
        }
        return issues;
    }

    // The form does not show the text of a stage. What the player changed there wins over it, so no older sentence goes on behind it.
    public void Follow(BuildBlueprint before)
    {
        bool leveling = LevelingGoal != before.LevelingGoal, endgame = EndgameGoal != before.EndgameGoal;
        static IEnumerable<string> Asked(BuildBlueprint b) => b.RequiredGear.Concat(b.UniqueDependencies).Concat(b.PrimarySkills).Concat(b.SupportGems);
        var gone = Asked(before).Except(Asked(this), StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var stage in ProgressionStages)
            if (stage.Kind switch { "leveling" => leveling, "endgame" => endgame, _ => leveling || endgame } ||
                gone.Any(name => BuildProgress.Names(stage.Summary, name) || BuildProgress.Names(stage.Requirements, name)))
                stage.Summary = stage.Requirements = "";
    }

    // How many of the parts a decision needs are empty.
    int Gaps => new[] { PrimarySkills.Count, RequiredGear.Count + OptionalGear.Count + UniqueDependencies.Count, StatPriorities.Count + DamageScaling.Count,
        DefensiveRequirements.Count, LevelingGoal.Length + EndgameGoal.Length }.Count(n => n == 0);
    // Notes about the guide stay with it until the player has dealt with them: by filling a gap, or by any change when nothing was empty.
    public IEnumerable<string> StillOpen(BuildBlueprint before, Profile profile) =>
        Gaps < before.Gaps || before.Gaps == 0 && Digest() != before.Digest() ? [] : before.Warnings.Except(before.DetectConflicts(profile));

    // Stable content hash used by ReviewLog.BuildKey and LiveBuild.Signature.
    public string Digest() => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        Title, Class, Ascendancy, PrimarySkills, SupportGems, DamageScaling, StatPriorities,
        RequiredGear, OptionalGear, UniqueDependencies, DefensiveRequirements,
        LevelingGoal, EndgameGoal, AvoidStats, Synergies, Variants, ProgressionStages, GameVersion, Verified
    })));

    static readonly Regex CampaignActPattern = new(@"(?i)\b(?:act\s*[1-6]|cruel|campaign|interlude)\b", RegexOptions.Compiled);
    static readonly Regex EndgameActPattern = new(@"(?i)\b(?:endgame|maps?|atlas|waystone|pinnacle|t1[0-6]|t[1-9]\s*maps?)\b", RegexOptions.Compiled);

    // Progression Intelligence: derive phase from guide stages, Act, character level, and build requirements.
    // Never rely on a rigid Level 65 cutoff and never assume a firm phase when data is insufficient.
    public ProgressionState ResolveProgression(Profile profile)
    {
        int lvl = profile.EffectiveLevel;
        string act = (profile.Act ?? "").Trim();
        string area = (profile.Area ?? "").Trim();
        string loc = (act + " " + area).Trim();
        bool isCampaignAct = CampaignActPattern.IsMatch(loc);
        bool isEndgameAct = !isCampaignAct && EndgameActPattern.IsMatch(loc);

        // Check if guide requires specific uniques and whether active gear confirms each one.
        bool missingCoreUnique = BuildProgress.Missing(profile,this).Length>0;

        // 1. Prefer the guide's own ProgressionStages when available and backed by real profile data.
        if (ProgressionStages.Count > 0 && (lvl > 0 || loc.Length > 0))
        {
            ProgressionStage? best = null;
            int bestScore = -1;
            foreach (var stage in ProgressionStages)
            {
                int score = 0;
                if ((isCampaignAct && stage.Kind=="endgame") || (isEndgameAct && stage.Kind=="leveling")) continue;
                if (lvl > 0 && (stage.MinLevel > 0 || stage.MaxLevel > 0))
                {
                    int min = stage.MinLevel > 0 ? stage.MinLevel : 1;
                    int max = stage.MaxLevel > 0 ? stage.MaxLevel : 100;
                    if (lvl >= min && lvl <= max) score += 4;
                    else continue;
                }
                if (loc.Length > 0 && !string.IsNullOrWhiteSpace(stage.ActHint))
                {
                    var actMatch=Regex.Match(loc,@"(?i)\bact\s*([1-6])\b");
                    var hint=Regex.Match(stage.ActHint,@"(?i)^act\s*([1-6])$");
                    if(actMatch.Success && hint.Success && actMatch.Groups[1].Value!=hint.Groups[1].Value)continue;
                    if (loc.Contains(stage.ActHint, StringComparison.OrdinalIgnoreCase) ||
                        (isCampaignAct && CampaignActPattern.IsMatch(stage.ActHint)) ||
                        (isEndgameAct && EndgameActPattern.IsMatch(stage.ActHint)))
                        score += 3;
                }
                if (isCampaignAct && stage.Kind == "leveling") score += 2;
                if (isEndgameAct && stage.Kind is "endgame" or "transition") score += 2;
                if (score > bestScore) { bestScore = score; best = stage; }
                else if(score==bestScore)best=null;
            }
            if (best != null && bestScore >= 2)
            {
                string kind = best.Kind switch { "leveling" => "Leveling", "transition" => "Transition", "endgame" => "Endgame", _ => "Unknown" };
                bool certain = kind != "Unknown" && !(kind == "Endgame" && missingCoreUnique);
                if (kind == "Endgame" && missingCoreUnique) kind = "Transition";
                string label = string.IsNullOrWhiteSpace(best.Name) ? kind : best.Name;
                string basis = missingCoreUnique ? "guide stage · missing core unique" : "guide stage";
                return new(kind, certain?label:kind, certain, basis, certain?best.Summary:"",best.Requirements);
            }
        }

        // 2. Explicit Act / zone signals
        if (isCampaignAct)
            return new("Leveling", "Leveling", true, act != "" ? act : "campaign");
        if (isEndgameAct)
        {
            if (missingCoreUnique || (lvl > 0 && lvl < 65))
                return new("Transition", "Transition", false, missingCoreUnique ? "endgame · missing core unique" : "early endgame");
            return new("Endgame", "Endgame", true, act != "" ? act : "endgame");
        }

        // 3. Level-only fallback — never assume a firm phase if level is unknown or in the ambiguous transition band!
        if (lvl <= 0)
            return new("Unknown", "Unknown", false, "level & act unknown");
        if (lvl <= 55)
            return new("Leveling", "Leveling", true, "Level " + lvl);
        if (lvl < 75)
            return new("Transition", "Transition", false, "Level " + lvl + " · act unknown");
        if (missingCoreUnique)
            return new("Transition", "Transition", false, "Level " + lvl + " · missing core unique");
        return new("Endgame", "Endgame", true, "Level " + lvl);
    }

    // Compact, progression- and slot-aware projection for AI evaluation prompts (never sends raw guide text).
    public string FormatForContext(Profile profile, IReadOnlyList<Item>? items = null)
    {
        if (!HasData) return "";
        var b = new StringBuilder(380);
        bool en = Prompts.English;
        var prog = ResolveProgression(profile);

        b.Append(en ? "[TARGET BUILD]" : "[HEDEF BUILD]");
        if (!string.IsNullOrWhiteSpace(Title)) b.Append(' ').Append(Title);
        if (!string.IsNullOrWhiteSpace(Class) || !string.IsNullOrWhiteSpace(Ascendancy))
        {
            b.Append(" (").Append(string.Join("/", new[] { Class, Ascendancy }.Where(x => !string.IsNullOrWhiteSpace(x)))).Append(')');
        }
        if (!string.IsNullOrWhiteSpace(GameVersion)) b.Append(" v").Append(GameVersion);
        b.Append(" · ").Append(en ? "Phase: " : "Aşama: ").Append(prog.StageLabel);
        if (!prog.Certain) b.Append(en ? " (uncertain)" : " (belirsiz)");
        if (!string.IsNullOrWhiteSpace(prog.Basis)) b.Append(" [").Append(prog.Basis).Append(']');
        b.AppendLine();

        if(prog.Requirements!="") b.Append(en?"Stage requirements (verify): ":"Aşama gereksinimleri (doğrula): ").AppendLine(prog.Requirements);
        if (!string.IsNullOrWhiteSpace(prog.StageSummary))
            b.Append(en ? "Active stage: " : "Aktif aşama: ").AppendLine(prog.StageSummary);

        if (PrimarySkills.Count > 0 || SupportGems.Count > 0)
        {
            b.Append(en ? "Skills: " : "Skill: ").AppendJoin(", ", PrimarySkills.Take(4));
            if (SupportGems.Count > 0)
            {
                if (PrimarySkills.Count > 0) b.Append(" | ");
                b.Append("Supports: ").AppendJoin(", ", SupportGems.Take(5));
            }
            b.AppendLine(".");
        }

        if (DamageScaling.Count > 0 || StatPriorities.Count > 0)
        {
            if (DamageScaling.Count > 0) b.Append(en ? "Scaling: " : "Ölçekleme: ").AppendJoin(", ", DamageScaling.Take(4));
            if (StatPriorities.Count > 0)
            {
                if (DamageScaling.Count > 0) b.Append(" | ");
                b.Append(en ? "Priorities: " : "Öncelikler: ").AppendJoin(", ", StatPriorities.Take(5));
            }
            b.AppendLine(".");
        }

        // Their order says nothing about their weight, so none is left out.
        if (DefensiveRequirements.Count > 0 || AvoidStats.Count > 0)
        {
            if (DefensiveRequirements.Count > 0) b.Append(en ? "Defense: " : "Savunma: ").AppendJoin(", ", DefensiveRequirements);
            if (AvoidStats.Count > 0)
            {
                if (DefensiveRequirements.Count > 0) b.Append(" | ");
                b.Append(en ? "Avoid: " : "Kaçın: ").AppendJoin(", ", AvoidStats);
            }
            b.AppendLine(".");
        }

        // Slot-aware gear projection: always keep core uniques; prioritize gear entries matching evaluated item slot/kind.
        var slotKeywords = items is { Count: > 0 }
            ? items.SelectMany(i => Slots.For(i.Kind).Concat([i.Kind])).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : [];

        List<string> SelectRelevant(List<string> list, int limit, bool matchOnly)
        {
            if (list.Count == 0) return [];
            if (slotKeywords.Length == 0) return matchOnly ? [] : list.Take(limit).ToList();
            var matched = list.Where(entry => slotKeywords.Any(k => entry.Contains(k, StringComparison.OrdinalIgnoreCase))).ToList();
            if (matchOnly) return matched.Take(limit).ToList();
            foreach (var entry in list)
            {
                if (matched.Count >= limit) break;
                if (!matched.Contains(entry)) matched.Add(entry);
            }
            return matched.Take(limit).ToList();
        }

        var reqGear = SelectRelevant(RequiredGear, 3, false);
        var optGear = SelectRelevant(OptionalGear, 2, true);
        if (UniqueDependencies.Count > 0 || reqGear.Count > 0 || optGear.Count > 0)
        {
            bool any = false;
            if (UniqueDependencies.Count > 0) { b.Append("Uniques: ").AppendJoin(", ", UniqueDependencies); any = true; }
            if (reqGear.Count > 0) { if (any) b.Append(" | "); b.Append(en ? "Required: " : "Zorunlu: ").AppendJoin(", ", reqGear); any = true; }
            if (optGear.Count > 0) { if (any) b.Append(" | "); b.Append(en ? "Optional: " : "Opsiyonel: ").AppendJoin(", ", optGear); }
            b.AppendLine(".");
        }

        // Omit leveling-only goal ONLY when Endgame is certain; otherwise keep both so AI does not assume a stage.
        if (!(prog.Stage == "Endgame" && prog.Certain) && !string.IsNullOrWhiteSpace(LevelingGoal))
            b.Append(en ? "Leveling goal: " : "Leveling hedefi: ").AppendLine(LevelingGoal);
        if (!string.IsNullOrWhiteSpace(EndgameGoal))
            b.Append(en ? "Endgame goal: " : "Endgame hedefi: ").AppendLine(EndgameGoal);

        if (Variants.Count > 0)
            b.Append(en ? "Variants: " : "Varyantlar: ").AppendJoin(", ", Variants.Take(3)).AppendLine(".");
        if (Synergies.Count > 0)
            b.Append(en ? "Synergies: " : "Sinerji: ").AppendJoin(", ", Synergies.Take(2)).AppendLine(".");
        return b.ToString();
    }
}
