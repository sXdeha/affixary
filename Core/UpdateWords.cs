namespace Lens;
public static partial class Words
{
    public static string UpdatesTitle => English ? "Updates" : "Güncellemeler";
    public static string UpdateTo(Version v) => English ? $"Update to {v}" : $"{v} sürümüne güncelle";
    public static string UpdateShort => English ? "Update" : "Güncelle";
    public static string UpdateCheckNow => English ? "Check now" : "Denetle";
    public static string UpdateAsk => English ? "Check for updates" : "Güncellemeleri denetle";
    public static string UpdateChecking => English ? "Checking…" : "Bakılıyor…";
    public static string UpdateInstalling => English ? "Restarting…" : "Yeniden açılıyor…";
    public static string UpdateIdle(Version v) => English ? $"You have version {v}." : $"Kullandığın sürüm {v}.";
    public static string UpdateNewest(Version v) => English ? $"You have the newest version, {v}." : $"En yeni sürümü kullanıyorsun: {v}.";
    public static string UpdateReady(Version v) => English
        ? $"Version {v} is out. Affixary restarts by itself and keeps your data."
        : $"{v} sürümü çıktı. Affixary kendini yeniden açar, kayıtların kalır.";
    public static string UpdateLoading(Version v) => English ? $"Downloading version {v}." : $"{v} sürümü indiriliyor.";
    public static string UpdateDone(Version v) => English ? $"Updated to version {v}" : $"{v} sürümüne güncellendi";
    public static string UpdateAfterReply => English ? "The update starts when the current reply arrives." : "Beklenen yanıt gelince güncelleme başlar.";
    public static string UpdateAuto => English ? "Check for updates automatically" : "Güncellemeleri kendiliğinden denetle";
    public static string UpdateAutoNote => English
        ? "Asks GitHub for the newest version number. Nothing about you or your items is sent."
        : "GitHub’a en yeni sürüm numarasını sorar. Sana veya eşyalarına ait bilgi gönderilmez.";
    public static string UpdateFailed(UpdateError error) => error switch
    {
        UpdateError.Unpublished => English ? "No published version was found." : "Yayımlanmış bir sürüm bulunamadı.",
        UpdateError.Busy => English ? "GitHub is busy. Try again in a while." : "GitHub şu an yoğun. Biraz sonra yeniden dene.",
        UpdateError.Damaged => English ? "The download was incomplete, so it was not installed. Try again." : "İndirilen dosya bozuktu, kurulmadı. Yeniden dene.",
        UpdateError.Disk => English ? "The update could not be written to disk." : "Güncelleme diske yazılamadı.",
        UpdateError.Invalid => English ? "The published version could not be read. Try again later." : "Yayımlanan sürüm okunamadı. Daha sonra yeniden dene.",
        _ => English ? "GitHub could not be reached. Check your connection." : "GitHub’a ulaşılamadı. Bağlantını kontrol et."
    };
}
