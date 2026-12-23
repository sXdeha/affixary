namespace Lens;

public static partial class Words {
    public static string HomeTitle=>English?"Home":"Ana ekran";
    public static string StartLocal=>English?"Start locally":"Yerel başla";
    public static string GuestName=>English?"Player":"Oyuncu";
    public static string NoPlan=>English?"No build selected":"Build seçilmedi";
    public static string QuickIntro=>English?"Copy an item with Ctrl+C in Path of Exile 2.":"Path of Exile 2’de eşyanın üzerinde Ctrl+C’ye bas.";
    public static string NoSharing=>English?"Checks run on this PC. Nothing is sent to ChatGPT.":"İnceleme bu bilgisayarda yapılır. ChatGPT’ye veri gönderilmez.";
    public static string PlanNote=>English?"Add a build for tailored advice.":"Build eklersen öneriler karakterine göre şekillenir.";
    public static string PlanRequired=>English?"Select your build to compare this item.":"Bu eşyayı karşılaştırmak için build hedefini seç.";
    public static string NeedSlot=>English?"Copy your equipped item first, then copy this one again.":"Önce takılı eşyayı, ardından bu eşyayı tekrar kopyala.";
    public static string EditLater=>English?"Set up a character":"Karakter bilgisi gir";
    public static string Back=>English?"Back":"Geri";
    public static string DefaultPlan(Profile p)=>p.PlanPending?NoPlan:p.Plan;
    public static string Method=>English?"Evaluation method":"Değerlendirme yöntemi";
    public static string Advanced=>English?"Advanced":"Gelişmiş";
    public static string General=>English?"General":"Genel";
    public static string LocalMode=>English?"Local":"Yerel";
    public static string ManualChat=>English?"ChatGPT · Manual":"ChatGPT · Manuel";
    public static string LocalHint=>English?"Local checks only. No data is sent.":"Yalnızca yerel inceleme yapılır. Veri gönderilmez.";
    public static string ManualHint=>English?"Ctrl+C prepares a draft. Auto-send needs separate consent on Home.":"Ctrl+C taslak hazırlar. Otomatik gönderim için ana ekrandan ayrıca izin ver.";
    public static string Tools=>English?"Tools":"Araçlar";
    public static string ChangesTab=>English?"Gear changes":"Değişimler";
    public static string ActiveHero=>English?"Active character":"Aktif karakter";
    public static string ReadyLocal=>English?"Ready on this PC":"Yerel inceleme hazır";
    public static string ReadyManual=>English?"Ready to prepare drafts":"Taslak hazırlamaya hazır";
    public static string Offline=>English?"Clipboard tracking off":"Pano takibi kapalı";
    public static string CompareGuide=>English?"Copy equipped gear first, then a candidate.":"Önce takılı eşyayı, sonra adayı kopyala.";
    public static string LastCheck=>English?"Last review":"Son inceleme";
    public static string ReplyOptions=>English?"Reply options":"Yanıt seçenekleri";
    public static string SessionChoices=>English?"Session controls":"Oturum kontrolleri";
    public static string Display=>English?"Show overlay":"Paneli göster";
    public static string Chime=>English?"Reply sound":"Yanıt sesi";
    public static string OpenOnLogin=>English?"Start with Windows":"Windows ile başlat";
    public static string EmptySession=>English?"No items this session":"Bu oturumda eşya yok";
    public static string PickGoal=>English?"Select build":"Build seç";
    public static string ChatLink=>English?"Affixary project · Build önerisi chat":"Affixary projesi · Build önerisi sohbeti";
    public static string OfflineHelp=>English?"Choose ChatGPT in Settings to compare vendor items.":"Satıcı karşılaştırması için Ayarlar’dan ChatGPT’yi seç.";
    public static string LocalHistory=>English?"Recent local checks":"Son yerel incelemeler";
}
public static partial class Prompts {
    public static string NoPlan=>English?"Build goal unknown. Avoid definite advice when the goal matters.":"Build hedefi bilinmiyor. Hedefe bağlıysa kesin karar verme.";
}
