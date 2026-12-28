namespace Lens;

public static partial class Words {
    public static string HomeTitle=>English?"Home":"Ana ekran";
    public static string GuestName=>English?"Player":"Oyuncu";
    public static string NoPlan=>English?"No build selected":"Build seçilmedi";
    public static string QuickIntro=>English?"Copy an item with Ctrl+C in Path of Exile 2.":"Path of Exile 2’de eşyanın üzerinde Ctrl+C’ye bas.";
    public static string PlanNote=>English?"Add a build for tailored advice.":"Build eklersen öneriler karakterine göre şekillenir.";
    public static string PickGoalFirst=>English?"Choose a build goal first":"Önce build hedefini seç";
    public static string PlanRequired=>English?"Select your build to compare this item.":"Bu eşyayı karşılaştırmak için build hedefini seç.";
    public static string NeedSlot=>English?"Copy your equipped item first, then copy this one again.":"Önce takılı eşyayı, ardından bu eşyayı tekrar kopyala.";
    public static string EditLater=>English?"Set up a character":"Karakter bilgisi gir";
    public static string Back=>English?"Back":"Geri";
    public static string DefaultPlan(Profile p)=>p.PlanPending?NoPlan:p.Plan;
    public static string Method=>English?"Evaluation method":"Değerlendirme yöntemi";
    public static string Advanced=>English?"Advanced":"Gelişmiş";
    public static string General=>English?"General":"Genel";
    public static string Tools=>English?"Tools":"Araçlar";
    public static string ChangesTab=>English?"Gear changes":"Değişimler";
    public static string Offline=>English?"Clipboard tracking off":"Pano takibi kapalı";
    public static string Display=>English?"Show overlay":"Paneli göster";
    public static string Chime=>English?"Reply sound":"Yanıt sesi";
    public static string OpenOnLogin=>English?"Start with Windows":"Windows ile başlat";
    public static string PickGoal=>English?"Select build":"Build seç";
}
public static partial class Prompts {
    public static string NoPlan=>English?"Build goal unknown. Avoid definite advice when the goal matters.":"Build hedefi bilinmiyor. Hedefe bağlıysa kesin karar verme.";
}
