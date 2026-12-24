namespace Lens;
// Words of the local helpers added in 1.14.0.
public static partial class Words
{
    public static string PobSet(string open, int count) => English
        ? $"This code holds {count} setups. The one open in it was used: {open}."
        : $"Bu kodda {count} kurulum var. Kodda açık olan alındı: {open}.";
    public static string PobProblem(PobIssue issue) => issue switch
    {
        PobIssue.Link => English ? "Open this link in your browser, copy the build code there, then press Import from clipboard."
            : "Bu bağlantıyı tarayıcında aç, oradaki build kodunu kopyala, sonra Panodan aktar düğmesine bas.",
        PobIssue.OtherGame => English ? "This code is for the first Path of Exile. Copy a Path of Exile 2 code." : "Bu kod ilk Path of Exile için. Path of Exile 2 kodunu kopyala.",
        _ => English ? "This build code is incomplete. Copy all of it again." : "Bu build kodu eksik. Tamamını yeniden kopyala."
    };
    public static string TopRolls(IEnumerable<ModTier> tiers) => (English ? "Top rolls: " : "Güçlü modlar: ") + string.Join("   ·   ", tiers.Select(t => "T" + t.Tier + " " + t.Name));
    public static string TierHeading => English ? "Modifier tiers, T1 is the best" : "Mod tier'ları, en iyisi T1";
    public static string AfterSwap => English ? "If worn" : "Takınca";
    public static string SearchCopy => English ? "Copy vendor search" : "Satıcı aramasını kopyala";
    public static string SearchWants(string[] wants) => (English ? "Highlights " : "Parlayacaklar: ") + string.Join(", ", wants);
    public static string SearchCopied => English ? "Copied. Click the vendor's search box and press Ctrl+V." : "Kopyalandı. Satıcının arama kutusuna tıkla, Ctrl+V yap.";
    // 1.15.0
    public static string UpgradeSteps(string steps) => English
        ? $"Do not wear it yet. Improve it with {steps.Replace(", ", " and ")}, then copy it again."
        : $"Şimdilik takma. {steps.Replace(", ", " ve ")} ile geliştir, sonra yeniden kopyala.";
    public static string FitsBuild(IEnumerable<ModTier> tiers) => (English ? "Good for your build: " : "Build'ine uyan modlar: ") + string.Join("   ·   ", tiers.Select(t => t.Name));
    public static string ComparedInstead(string slot) => English ? $"Compared with {slot} instead." : $"Bu yüzden {slot} ile karşılaştırıldı.";
    public static string SecondSlotToo(string slot) => English ? $"{slot} does not work either." : $"{slot} için de uygun değil.";
    // 1.15.1
    // The reason a slot was passed over. The advice to repair it first belongs to a refusal, not to an item that is worn elsewhere.
    public static string WhyNot(string slot, string guard) {
        string plain = System.Text.RegularExpressions.Regex.Replace(guard, @" (?:Takmadan önce|Recover) [^.]*\.$", "");
        return plain == guard ? guard : slot + ": " + plain;
    }
    public static string HandFalls(string name) => English ? $"It needs both hands, so {name} comes off too." : $"İki elle tutuluyor, Off Hand'deki {name} çıkar.";
    public static string HandNeeds(string name, int need, string stat, double left) => string.Format(Culture, English
        ? "{0} needs {1} {2}, {3:0} would be left." : "{0} için {1} {2} gerekiyor, {3:0} kalır.", name, need, stat, left);
    public static string HandIsTaken(string main, string next) => English ? $"{main} leaves no free hand for {next}." : $"{main} iki elle tutuluyor, yanına {next} takılamaz.";
    public static string NoBetterLine(bool same) => same
        ? English ? "It has the same values as the one you wear." : "Değerleri üzerindekiyle aynı."
        : English ? "Nothing on it is better than on the one you wear." : "Hiçbir değeri üzerindekinden iyi değil.";
    public static string OnlyBetter => English ? "Nothing on it is worse than on the one you wear." : "Hiçbir değeri üzerindekinden kötü değil.";
    public static string NoWorseLine => English ? "Nothing on it is worse than on the one you wear, so do not sell it yet." : "Hiçbir değeri üzerindekinden kötü değil. Şimdilik elinden çıkarma.";
    public static string WeaponAddsNoDamage(string name, bool minions) => English
        ? $"{name} adds nothing to your {(minions ? "minions" : "spells")}" : $"{name} {(minions ? "minion" : "Spell")} hasarına bir şey katmıyor";
    public static string NoAddedDamage => English ? "Gloves and rings add no damage to attacks" : "Gloves ve yüzükler saldırı hasarı eklemiyor";
    public static string NoAddedDamageHelp => English ? "Look for Added Damage to Attacks on gloves or a ring." : "Gloves veya yüzükte Added Damage to Attacks ara.";
    public static string RankOf(double rank, int uncounted, bool special) => (uncounted > 0 || special ? English ? "at least " : "en az " : "") + rank.ToString("0", Culture) + "/100";
    public static string RankNote(int uncounted, bool special) => special
        ? English ? "special effects are not counted" : "özel etkileri sayılmadı"
        : uncounted <= 0 ? "" : English ? uncounted == 1 ? "1 modifier is not counted" : uncounted + " modifiers are not counted" : uncounted + " mod sayılmadı";
    public static string RankHelp(int level, bool weapon) => (weapon ? English
        ? $"100 is a very good weapon for a Level {level} character, by damage, speed and critical chance."
        : $"100 puan, Level {level} bir karakter için çok iyi bir silah demek. Hasar, hız ve Critical Hit Chance ile ölçülür." : English
        ? $"100 is a very good item for this slot that a Level {level} character can find: three prefixes and three suffixes that help the build, at the best tiers."
        : $"100 puan, Level {level} bir karakterin bu slotta bulabileceği çok iyi bir eşya demek: build'ine yarayan üç prefix ve üç suffix, en iyi tier'larda.") +
        (English ? " Strong starts at 60, Good at 40, Limited at 20." : " Güçlü 60, İyi 40, Sınırlı 20 puandan başlar.");
    public static string RankFrom(string[] parts)
    {
        string list = parts.Length < 2 ? string.Concat(parts) : string.Join(", ", parts[..^1]) + (English ? " and " : " ve ") + parts[^1];
        return English ? $" Here most of it comes from {list}." : $" Bu eşyada puanı en çok {list} getiriyor.";
    }
    public static string Unclear => English ? "Unclear" : "Belirsiz";
}
