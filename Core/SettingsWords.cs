namespace Lens;
public static partial class Words
{
    public static string SettingsCatGeneral => English ? "General" : "Genel";
    public static string SettingsCatAi => English ? "Item analysis" : "Eşya analizi";
    public static string SettingsCatOverlay => English ? "Overlay" : "Oyun içi panel";
    public static string SettingsCatGame => English ? "Gameplay" : "Oyun";
    public static string SettingsCatShortcuts => English ? "Shortcuts" : "Kısayollar";
    public static string SettingsCatSystem => English ? "System" : "Sistem";

    public static string SettingsSubGeneral => English ? "Language, color and startup" : "Dil, renk ve başlangıç";
    public static string SettingsSubAi => English ? "How should items be evaluated?" : "Eşyaları nasıl değerlendirelim?";
    public static string SettingsSubOverlay => English ? "What appears in game?" : "Oyunda ne görünsün?";
    public static string SettingsSubGame => English ? "Ctrl+C and automatic tracking" : "Ctrl+C ve otomatik takip";
    public static string SettingsSubShortcuts => English ? "Select a field and press the new keys." : "Bir alana tıkla ve yeni tuşlara bas.";
    public static string SettingsSubSystem => English ? "Files and troubleshooting" : "Dosyalar ve sorun giderme";

    public static string SettingsSaved => English ? "Saved" : "Kaydedildi";
    public static string SettingsPendingConfirm => English ? "Confirmation required" : "Onay bekleniyor";
    public static string SettingsPositionReset => English ? "Position reset" : "Konum sıfırlandı";

    public static string DescUiLanguage => English ? "Menus, headings and interface labels." : "Menü, başlık ve arayüz etiketleri.";
    public static string DescReplyLanguage => English ? "Language requested for AI item advice." : "Yapay zekâ değerlendirme yanıt dili.";
    public static string DescStartup => English ? "Starts quietly in the system tray at sign-in." : "Windows açıldığında tepside sessiz başlar.";

    public static string LabelProvider => English ? "AI service" : "Yapay zekâ";
    public static string DescEvalMethod => English ? "Choose how copied items are evaluated." : "Kopyalanan eşyaların nasıl değerlendirileceği.";
    public static string DescProvider => English ? "Which service should evaluate your items?" : "Yanıtı hangi hizmetten almak istiyorsun?";
    public static string DescModelId => English ? "Enter your key, then pick from the list or type a name." : "Anahtarını gir, listeden seç veya adını yaz.";
    public static string DescApiKeyStored => English ? "Leave blank to keep the saved key." : "Kayıtlı anahtarı kullanmak için boş bırak.";
    public static string DescApiKeyEmpty => English ? "Saved only for your Windows account." : "Anahtar yalnızca Windows hesabında saklanır.";
    public static string DescManualFlow => English ? "Copy an item in game, paste the draft into your chat, then import the JSON reply." : "Oyunda eşyayı kopyala, taslağı sohbetine yapıştır ve JSON yanıtını al.";
    public static string EditShortcuts => English ? "Edit shortcuts" : "Kısayolları düzenle";
    public static string SaveAndApply => English ? "Save changes" : "Değişiklikleri kaydet";
    public static string SaveAndEnableApi => English ? "Save and enable API" : "Kaydet ve API’yi aç";
    public static string ApiSetupNeeded => English ? "API setup required" : "API kurulumu gerekli";
    public static string StatsOnlyStatus => English ? "Offline · no AI calls" : "Çevrimdışı · yapay zekâ kapalı";
    public static string RemoveKeyConfirm(string provider) => English
        ? $"Remove the saved API key and model for {provider} from Windows Credential protection? API mode will turn off if active."
        : $"{provider} için kayıtlı API anahtarı ve model kimliği silinsin mi? Aktifse API yöntemi kapatılır.";

    public static string DescOverlayShow => English ? "Show the compact decision panel over the game." : "Eşya kopyalandığında oyun içi karar panelini açar.";
    public static string DescOverlaySound => English ? "Play a soft chime when an AI reply arrives." : "Yapay zekâ yanıtı geldiğinde hafif bildirim sesi çalar.";
    public static string DescOverlayPosition => English ? "Where new panels appear." : "Yeni panelin açılacağı köşe.";
    public static string DescOverlayScale => English ? "Scales text and icons together." : "Yazı ve simgeleri birlikte büyütür.";
    public static string DescOverlayPrimary => English ? "Turn off to follow the game across displays." : "Kapalıysa panel oyunun bulunduğu ekranı izler.";
    public static string LabelLocalDuration => English ? "Item details" : "Eşya bilgilerinin gösterim süresi";
    public static string DescLocalDuration => English ? "Offline comparisons stay open for 2 to 30 seconds." : "Çevrimdışı karşılaştırma, 2 ile 30 saniye.";
    public static string LabelReplyDuration => English ? "Decision duration" : "Kararın gösterim süresi";
    public static string DescReplyDuration => English ? "Set to 0 to keep the panel open." : "Süresiz açık kalması için 0 yaz.";
    public static string LabelOverlayTools => English ? "Preview and position" : "Önizleme ve konum";
    public static string DescOverlayTools => English ? "Preview the panel now or clear a dragged position." : "Paneli dene veya sürüklenmiş konumu sıfırla.";
    public static string SecondsShort => English ? "s" : "sn";

    public static string TitleAutoCopy => English ? "Inspect items with Ctrl+C" : "Ctrl+C ile eşyayı incele";
    public static string DescAutoCopy => English ? "Only while PoE 2 is in focus." : "Yalnızca PoE 2 açık ve ön plandayken çalışır.";
    public static string TitleAutoTrack => English ? "Track equipped items" : "Takılı eşyaları kaydet";
    public static string DescAutoTrack => English ? "Records equipped items on copy and watches bag moves for 12 seconds (16:9)." : "Takılı eşyayı kopyalayınca kaydeder. Çantadan taşımayı 12 saniye izler (16:9).";
    public static string TitleQuickChecks => English ? "Check item requirements" : "Eşya gereksinimlerini kontrol et";
    public static string DescQuickChecks => English ? "Shows missing levels or attributes before sending." : "Göndermeden önce eksik seviye ve özellikleri gösterir.";
    public static string TitleLootSession => English ? "Session totals" : "Oturum özeti";
    public static string DescLootSession => English ? "Per-character loot totals reset when you quit." : "Karakterin ganimet sayacı uygulama kapanınca sıfırlanır.";
    public static string TitleCompact => English ? "Compact view" : "Kompakt görünüm";
    public static string DescCompact => English ? "Makes the window and every page smaller. The logo at the top left does the same." : "Pencereyi ve bütün sayfaları küçültür. Sol üstteki logo da aynı işi yapar.";
    public static string MoreOptions(bool open) => open ? (English ? "Fewer options  ▴" : "Daha az seçenek  ▴") : (English ? "More options  ▾" : "Diğer seçenekler  ▾");
    public static string TitleBatchCompare => English ? "Compare similar items together" : "Benzer eşyaları birlikte karşılaştır";
    public static string DescBatchCompare => English ? "Items of the same type copied in a row travel together, 6 at most." : "Art arda kopyaladığın aynı türdeki eşyalar birlikte gider, en fazla 6 tane.";
    public static string TitlePreferGold => English ? "Prefer Gold when selling" : "Satışta Gold tercih et";
    public static string DescPreferGold => English ? "Prefer Gold over disenchant shards on low-value items." : "Düşük değerli eşyalarda shard yerine Gold değerini öne alır.";
    public static string TitleAutoProgress => English ? "Read level from game log" : "Seviyeyi oyun günlüğünden al";

    public static string DescShortcutInspect => English ? "Inspect the current clipboard item immediately." : "Panodaki eşyayı anında değerlendirir.";
    public static string DescShortcutConfirm => English ? "Update your worn slot after equipping a suggested item." : "Önerilen eşyayı taktıktan sonra slot kaydını günceller.";
    public static string DescShortcutManualActive => English ? "Active in manual transfer mode." : "Manuel aktarım yönteminde etkindir.";
    public static string DescShortcutManualInactive => English ? "Registered only while manual transfer mode is active." : "Yalnız manuel aktarım yönteminde kaydedilir.";
    public static string BuiltInShortcutsTitle => English ? "Built-in shortcuts" : "Yerleşik kısayollar";
    public static string BuiltInShortcutsLine => English
        ? "F8 Details   ·   Ctrl+F Search history   ·   Ctrl+1/2/3 Navigation   ·   Ctrl+L Session   ·   Ctrl+D Diagnostics"
        : "F8 Detaylar   ·   Ctrl+F Geçmişte ara   ·   Ctrl+1/2/3 Gezinme   ·   Ctrl+L Oturum   ·   Ctrl+D Tanılama";

    public static string DescDiagnostics => English ? "Inspect runtime metrics, storage integrity and route status." : "Çalışma metrikleri, veri bütünlüğü ve bağlantı özeti.";
    public static string OpenDiagnostics => English ? "Open diagnostics" : "Tanılamayı aç";
    public static string DescDataFolder => English ? "Local folder where profiles and settings are stored." : "Profil ve ayar dosyalarının saklandığı yerel klasör.";
    public static string OpenFolder => English ? "Open folder" : "Klasörü aç";
    public static string LabelVersion => English ? "Application version" : "Uygulama sürümü";
    public static string DescExitApp => English ? "Stop clipboard listening and close the tray icon." : "Pano izlemeyi durdurur ve uygulamayı kapatır.";
    public static string ExitShort => English ? "Exit" : "Çıkış";
}
