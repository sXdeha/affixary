namespace Lens;

public static partial class Words
{
    public static string CurrentBuildHeading => English ? "Current Build" : "Mevcut Build";
    public static string TargetBuildHeading => English ? "Target Build" : "Hedef Build";
    public static string BuildGuideTitle => English ? "Build Guide" : "Build Rehberi";
    public static string NoGuideYet => English ? "No target build guide added" : "Henüz hedef build rehberi eklenmedi";
    public static string NoGuideDesc => English
        ? "Import a Mobalytics or Maxroll guide, paste guide text, or enter your target build so AI separates leveling and endgame goals."
        : "Mobalytics veya Maxroll bağlantısı, kopyalanmış rehber metni ya da elle hedef girerek yapay zekâya Leveling ve Endgame hedefini tanıt.";
    public static string AddGuide => English ? "Add guide" : "Rehber ekle";
    public static string EditGuide => English ? "Edit" : "Düzenle";
    public static string ReanalyzeGuide => English ? "Re-analyze" : "Yeniden analiz et";
    public static string RemoveGuide => English ? "Remove" : "Kaldır";
    public static string RemoveGuideConfirm => English
        ? "Remove the Target Build blueprint from this character? Your Current Build gear, skills and history stay intact."
        : "Hedef Build planı bu karakterden kaldırılsın mı? Mevcut ekipman, skill ve karar geçmişin korunur.";

    public static string BlueprintVerified => English ? "Verified" : "Doğrulandı";
    public static string BlueprintNeedsReview => English ? "Needs verification" : "Doğrulama bekliyor";
    public static string BlueprintSourceLabel(string kind) => kind switch
    {
        "mobalytics" => "Mobalytics",
        "maxroll" => "Maxroll",
        "browser" => English ? "Browser import" : "Tarayıcı aktarımı",
        "file" => English ? "Saved webpage" : "Kaydedilen sayfa",
        "clipboard" => English ? "Copied guide" : "Kopyalanan rehber",
        _ => English ? "Manual" : "Elle giriş"
    };

    // 1.6.1 Browser Assisted Import & clean single-primary-action flow
    public static string GuideOpenAndImport => English ? "Open in browser & import" : "Tarayıcıda aç ve aktar";
    public static string GuideAnalyzeFromText => English ? "Analyze from text" : "Metinden analiz et";
    public static string GuideImportClipboard => English ? "Import from clipboard" : "Panodan aktar";
    public static string GuideAppendTab => English ? "+ Add tab from clipboard" : "+ Başka sekme ekle";
    public static string GuideLoadSavedFile => English ? "Load saved page (.html)" : "Kaydedilen sayfa (.html)";
    public static string GuideBrowserAssistedReady => English
        ? "Direct access isn’t available for this guide. Open it in your browser, press Ctrl+A then Ctrl+C, and import it here."
        : "Bu rehbere doğrudan erişilemedi. Tarayıcıda aç, Ctrl+A → Ctrl+C yap ve tek tıkla buraya aktar.";
    public static string GuideBrowserOpened => English
        ? "Guide opened in your browser. Press Ctrl+A then Ctrl+C on the page (or Ctrl+S to save HTML), then click Import from clipboard."
        : "Rehber tarayıcıda açıldı. Sayfada Ctrl+A → Ctrl+C yap (veya Ctrl+S ile kaydet) ve “Panodan aktar”a bas.";
    public static string GuideTabAppended(int added, int total) => English
        ? $"Added {added} new chars ({total} total). Duplicate site menus were filtered."
        : $"{added} yeni karakter eklendi (toplam {total}). Yinelenen menüler temizlendi.";
    public static string GuideTabNoNewText => English
        ? "No new guide text found in clipboard. Open another tab (Skills, Gear, Leveling) and press Ctrl+A → Ctrl+C."
        : "Panoda yeni rehber metni bulunamadı. Başka bir sekmeyi (Skills, Gear, Leveling) açıp Ctrl+A → Ctrl+C yap.";
    public static string GuideSectionName(string key) => key switch
    {
        "overview" => English ? "Overview" : "Özet",
        "skills" => English ? "Skills" : "Skill'ler",
        "gear" => English ? "Gear" : "Ekipman",
        "stats" => English ? "Stat priorities" : "Stat öncelikleri",
        "uniques" => English ? "Uniques" : "Unique'ler",
        "defenses" => English ? "Defenses" : "Savunma",
        "leveling" => "Leveling",
        "endgame" => "Endgame",
        "variants" => English ? "Variants" : "Varyantlar",
        "progression" => English ? "Leveling / Endgame" : "Leveling / Endgame",
        _ => key
    };
    public static string GuideCoverageSummary(GuideCoverage c)
    {
        var captured = c.CapturedKeys().Select(GuideSectionName).ToArray();
        var missing = c.MissingCoreKeys().Select(GuideSectionName).ToArray();
        string cap = captured.Length > 0
            ? (English ? "Detected: " : "Algılanan: ") + string.Join(", ", captured)
            : (English ? "Limited build sections detected." : "Sınırlı rehber bölümü algılandı.");
        if (!c.PossiblyIncomplete || missing.Length == 0) return cap;
        string miss = (English ? " · May be in unopened tabs: " : " · Açılmamış sekmelerde kalmış olabilir: ") + string.Join(", ", missing);
        return cap + miss;
    }
    public static string GuidePartialTabWarning(GuideCoverage c) => English
        ? "Some guide sections may be missing from dynamic tabs (" + string.Join(", ", c.MissingCoreKeys().Select(GuideSectionName)) + "). Verify empty fields or add another tab."
        : "Dinamik sekmelerdeki bazı bölümler eksik kalmış olabilir (" + string.Join(", ", c.MissingCoreKeys().Select(GuideSectionName)) + "). Boş alanları kontrol et veya başka sekme ekle.";
    public static string BpVariants => English ? "Build variants" : "Build varyantları";
    public static string BpShortVariants => English ? "Variants" : "Varyantlar";

    public static string GuideTabUrl => English ? "Mobalytics / Maxroll" : "Mobalytics / Maxroll";
    public static string GuideTabText => English ? "Paste / Clipboard" : "Metin / Pano";
    public static string GuideTabManual => English ? "Manual Blueprint" : "Elle Blueprint";
    public static string GuideUrlLabel => English ? "Guide URL (HTTPS)" : "Rehber bağlantısı (HTTPS)";
    public static string GuideFetchBtn => English ? "Fetch guide" : "Rehberi getir";
    public static string GuideFetching => English ? "Fetching guide…" : "Rehber alınıyor…";
    public static string GuideFetchedOk(int chars) => English
        ? $"Guide text loaded ({chars} chars). Ready for AI blueprint extraction."
        : $"Rehber metni alındı ({chars} karakter). Yapay zekâ analizine hazır.";
    public static string GuidePasteFromClip => English ? "Paste clipboard" : "Panodan yapıştır";
    public static string GuideTextLabel => English ? "Build code or guide text" : "Build kodu veya rehber metni";
    public static string GuideTextHint => English
        ? "Paste a Path of Building code, text from Mobalytics or Maxroll, or your own notes. A code is read on your PC without AI."
        : "Path of Building kodu, Mobalytics veya Maxroll metni ya da kendi notlarını yapıştır. Kod, yapay zekâ olmadan bilgisayarında okunur.";
    public static string GuideAnalyzeApi(string provider) => English
        ? $"Analyze with {provider} API"
        : $"{provider} API ile analiz et";
    public static string GuideAnalyzing => English ? "Analyzing build guide…" : "Rehber analiz ediliyor…";
    public static string GuideCopyPrompt => English ? "Copy AI prompt" : "Analiz taslağını kopyala";
    public static string GuideImportJson => English ? "Import JSON reply" : "JSON yanıtını al";
    public static string GuidePromptCopied => English
        ? "Extraction prompt copied. Paste it in your AI chat, copy the JSON reply, then click Import JSON reply."
        : "Analiz taslağı kopyalandı. Yapay zekâ sohbetine yapıştırıp JSON yanıtını kopyala, ardından “JSON yanıtını al”a bas.";
    public static string GuideUsePasteFallback => English ? "Switch to paste text" : "Metin yapıştırmaya geç";
    public static string GuideFetchProblem(GuideFetchIssue issue) => issue switch
    {
        GuideFetchIssue.InvalidUrl => English ? "Enter a valid HTTPS guide URL." : "Geçerli bir HTTPS rehber bağlantısı gir.",
        GuideFetchIssue.UnsupportedHost => English ? "Only Mobalytics and Maxroll HTTPS links are supported. For other sources, paste the guide text." : "Yalnızca Mobalytics ve Maxroll HTTPS bağlantıları desteklenir. Diğer kaynaklar için rehber metnini yapıştır.",
        GuideFetchIssue.BlockedOrChallenge => English ? "Direct access was blocked by site protection. Copy the guide text in your browser and paste it below — Affixary never bypasses site checks." : "Site koruması doğrudan erişimi engelledi. Tarayıcıdan rehber metnini kopyalayıp aşağı yapıştır; Affixary güvenlik kontrollerini aşmaz.",
        GuideFetchIssue.EmptyOrDynamic => English ? "The page returned no readable guide text (likely JavaScript-rendered). Copy the guide text in your browser and paste it below." : "Sayfadan okunabilir rehber metni alınamadı (sayfa JavaScript ile yükleniyor olabilir). Tarayıcıdan metni kopyalayıp yapıştır.",
        GuideFetchIssue.TooLarge => English ? "Guide page is too large to download. Copy the relevant guide sections and paste them below." : "Rehber sayfası indirilemeyecek kadar büyük. İlgili bölümleri kopyalayıp yapıştır.",
        _ => English ? "Could not reach the guide URL. Copy and paste the guide text instead." : "Rehber bağlantısına ulaşılamadı. Bunun yerine rehber metnini kopyalayıp yapıştır."
    };

    public static string GuideVerifyHeading => English ? "Verify extracted Blueprint" : "Çıkarılan Blueprint'i doğrula";
    public static string GuideVerifySub => English
        ? "Review every field before saving. Empty fields mean the guide did not state them — never guess."
        : "Kaydetmeden önce alanları kontrol et. Boş alanlar rehberde belirtilmediği anlamına gelir.";
    public static string ConfirmAndSaveBlueprint => English ? "Confirm & save" : "Onayla ve kaydet";
    public static string BlueprintNeedText => English ? "Fetch a guide or paste guide text first." : "Önce bir rehber getir veya rehber metni yapıştır.";
    public static string BlueprintNeedFields => English ? "Enter at least a build title, skill, stat priority or goal." : "En azından bir başlık, skill, stat önceliği veya hedef gir.";
    public static string BlueprintParseFailed => English ? "Could not read a valid Blueprint JSON matching this request." : "Bu istekle eşleşen geçerli bir Blueprint JSON yanıtı okunamadı.";
    public static string BlueprintInjectionFiltered => English
        ? "Suspicious instruction-like lines inside external guide text were ignored."
        : "Harici rehber metnindeki komut benzeri şüpheli satırlar yok sayıldı.";
    public static string BlueprintClassMismatch(string target, string current) => English
        ? $"Target class ({target}) differs from Current Build ({current})."
        : $"Hedef sınıf ({target}) mevcut karakterle ({current}) farklı.";
    public static string BlueprintAscendancyMismatch(string target, string current) => English
        ? $"Target ascendancy ({target}) differs from Current Build ({current})."
        : $"Hedef Ascendancy ({target}) mevcut karakterle ({current}) farklı.";
    public static string BlueprintStatConflict(string stat) => English
        ? $"Conflicting guide note: \"{stat}\" appears in both priorities and avoid list."
        : $"Çelişkili rehber bilgisi: \"{stat}\" hem önceliklerde hem kaçınılacaklarda yer alıyor.";
    public static string BlueprintSparseWarning => English
        ? "Guide data is sparse; verify skills, stat priorities and goals manually."
        : "Rehber verisi sınırlı; skill, stat öncelikleri ve hedefleri elle doğrula.";

    // Blueprint field labels
    public static string BpTitle => English ? "Build title" : "Build adı";
    public static string BpGameVersion => English ? "Game version" : "Oyun sürümü";
    public static string BpPrimarySkills => English ? "Primary skills (comma-separated)" : "Ana skill'ler (virgülle)";
    public static string BpSupportGems => English ? "Support gems" : "Support gem'ler";
    public static string BpScaling => English ? "Damage scaling" : "Hasar ölçekleme";
    public static string BpPriorities => English ? "Stat priorities" : "Stat öncelikleri";
    public static string BpRequiredGear => English ? "Required gear" : "Zorunlu ekipman";
    public static string BpOptionalGear => English ? "Optional gear" : "Opsiyonel ekipman";
    public static string BpUniques => English ? "Unique dependencies" : "Unique bağımlılıkları";
    public static string BpDefenses => English ? "Defensive requirements" : "Savunma hedefleri";
    public static string BpLevelingGoal => English ? "Leveling goal" : "Leveling hedefi";
    public static string BpEndgameGoal => English ? "Endgame goal" : "Endgame hedefi";
    public static string BpAvoidStats => English ? "Stats to avoid" : "Kaçınılacak statlar";
    public static string BpSynergies => English ? "Build synergies" : "Build sinerjileri";

    // Short labels for Build page summary
    public static string BpShortSkills => English ? "Skills" : "Skill'ler";
    public static string BpShortScaling => English ? "Scaling" : "Ölçekleme";
    public static string BpShortPriorities => English ? "Priorities" : "Öncelikler";
    public static string BpShortDefenses => English ? "Defenses" : "Savunma";
    public static string BpShortUniques => English ? "Uniques" : "Unique'ler";
    public static string BpShortGear => English ? "Gear" : "Ekipman";
    public static string BpShortAvoid => English ? "Avoid" : "Kaçın";
    public static string BpShortSynergies => English ? "Synergies" : "Sinerjiler";
    public static string BpShortLeveling => "Leveling";
    public static string BpShortEndgame => "Endgame";
    public static string BpCommaHint => English ? "Separate multiple entries with commas." : "Birden fazla öğeyi virgülle ayır.";
}
