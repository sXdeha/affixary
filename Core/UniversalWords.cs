namespace Lens;
public static partial class Words {
    public static string ProviderName=>English?"AI provider":"Yapay zekâ";
    public static string ManualTransfer=>English?"Manual transfer":"Manuel aktarım";
    public static string StatsMode=>English?"Stats only":"Yalnız statlar";
    public static string ManualGuide=>English?"Paste in any chat. Copy its full reply, then choose Import reply.":"Sohbete yapıştırıp gönder. Yanıtı kopyala ve “Yanıtı al”a bas.";
    public static string PickService => English ? "Which AI should judge your items?" : "Eşyalarını hangi yapay zekâ değerlendirsin?";
    public static string Begin=>English?"Start":"Başla";
    // Gemini Decision 2 has a free quota, so it is what a new player is offered first.
    public static string ServiceNote(string id)=>id=="google"?
        (English?"Recommended. Free with your own Google key, judges every item by itself.":"Önerilen. Kendi Google anahtarınla ücretsiz, her eşyayı kendiliğinden değerlendirir."):
        (English?"A key is billed by use. Without one, you paste each item into the chat yourself.":"Anahtar kullandıkça ücretlidir. Anahtarsız, her eşyayı sohbete kendin yapıştırırsın.");
    public static string ReadsWhat=>English?"Affixary reads the items you copy and your level from the game’s log.":"Affixary kopyaladığın eşyaları ve oyun günlüğündeki seviyeni okur.";
    public static string FreeKey=>English?"Set up free key":"Ücretsiz anahtarı kur";
    public static string NoKey=>English?"Start without a key":"Anahtarsız başla";
    public static string ImportAnswer=>English?"Import reply":"Yanıtı al";
    public static string OpenWeb=>English?"Open chat":"Sohbeti aç";
    public static string OpenFailed=>English?"Open your browser manually.":"Tarayıcını elle aç.";
    public static string CopiedPrompt=>English?"Draft ready. Paste into your chosen chat.":"Taslak hazır. Seçtiğin sohbete yapıştır.";
    public static string NoAnswer=>English?"No AI decision yet":"Henüz yapay zekâ yanıtı yok";
    public static string CopyResponse=>English?"Copy the matching JSON reply, then import again.":"Bu isteğe ait JSON yanıtını kopyalayıp yeniden al.";
    public static string NoBaseline=>English?"No verified gear in this slot.":"Bu slotta doğrulanmış eşya yok.";
    public static string OfflineStats=>English?"Only measured differences are shown. No decision is generated.":"Yalnızca ölçülen farklar gösterilir. Karar üretilmez.";
    public static string ApiKey=>English?"API key":"API anahtarı";
    public static string ReplyLocale=>English?"Response language":"Yanıt dili";
    public static string DraftTooLong=>English?"Item too long for the queue. Use manual transfer.":"Eşya metni sıraya eklenemeyecek kadar uzun. Manuel aktarımı kullan.";
    public static string ModelId=>English?"Model ID":"Model kimliği";
    public static string RemoveKey=>English?"Forget key":"Anahtarı sil";
    public static string KeyPresent=>English?"Saved in Windows · blank keeps key":"Windows’ta kayıtlı · boş bırakırsan korunur";
    public static string ApiHint(string id) => (English ? "After saving, every item you copy is sent by itself. " : "Kaydedince kopyaladığın her eşya kendiliğinden gönderilir. ") + (id == "google"
        ? (English ? "Gemini has a free quota. On free use Google may use sent text to improve its products."
            : "Gemini’nin ücretsiz kotası var. Ücretsiz kullanımda Google gönderilen metni ürünlerini geliştirmek için kullanabilir.")
        : (English ? "API calls may cost money." : "API ücretli olabilir."));
    public static string SwitchHint=>English?"Send every copied item by itself":"Kopyaladığın her eşyayı kendiliğinden gönder";
    public static string SavedAndSending=>English?"Saved. Auto-send is on.":"Kaydedildi. Oto. gönder açık.";
    public static string ApiConfirm(string name,string model)=>ApiConsent(name,model)+(DecisionModel.Is("google",model)?BothWays+ExplainNotice:"");
    static string ApiConsent(string name,string model)=>English?
        $"Send copied items and build context to {name} ({model})? This stays on, also after a restart, until you turn it off. Your API account may be charged.":
        $"Kopyaladığın eşyalar ve build bilgileri {name} ({model}) API hizmetine gönderilsin mi? Sen kapatana kadar açık kalır, uygulamayı yeniden açınca da sürer. API hesabına ücret yansıyabilir.";
    public static string DecisionAdvice=>English?"Suggested: gemini-decision-2. Free quota, fast verdicts.":"Öneri: gemini-decision-2. Ücretsiz kotası var, hızlı karar verir.";
    public static string BothWays=>English?" Each item takes two requests, a pair of items up to four more.":" Her eşya iki istek, birlikte denenen çift en çok dört istek daha demektir.";
    public static string ExplainNotice=>English?$" “See why” sends the item, and reading a guide sends its text, to {DecisionModel.Explainer}.":$" “Nedenini gör” dersen eşya, rehber okutursan metni {DecisionModel.Explainer} modeline gider.";
    public static string Certainty(double value)=>English?$"{Math.Round(value*100)}% sure":$"%{Math.Round(value*100)} emin";
    public static string ExplainWhy=>English?"See why":"Nedenini gör";
    public static string CopyWornFirst=>English?"Your equipped item is unknown":"Takılı eşyan bilinmiyor";
    public static string Explaining=>English?"Writing…":"Yazılıyor…";
    public static string ExplainedBy=>English?"Explanation by Gemini Flash-Lite. It does not change the decision.":"Açıklamayı Gemini Flash-Lite yazdı. Kararı değiştirmez.";
    public static string ExplainNeedsConsent=>English?"Turn on Auto-send on Home first.":"Önce ana ekrandan otomatik gönderimi aç.";
    // The decision is already there, so a missing explanation is no reason to check the account.
    public static string ExplainFailure(ApiError e)=>e is ApiError.Timeout or ApiError.Busy or ApiError.Uncertain?
        English?"Gemini is not answering right now. Press the button again in a moment.":"Gemini şu an yanıt vermiyor. Biraz sonra düğmeye tekrar bas.":
        e==ApiError.Format?ExplainFailed:ApiFailure(e);
    public static string ExplainFailed=>English?"No usable explanation came back. The decision stands.":"Kullanılabilir bir açıklama gelmedi. Karar geçerli.";
    public static string KeyInvalid=>English?"Check your API key and model ID in Settings > Item analysis.":"Ayarlar > Eşya analizi bölümünde API anahtarını ve model kimliğini kontrol et.";
    public static string KeyError120=>English?"Windows could not protect or read these credentials.":"Windows bağlantı bilgilerini koruyamadı veya okuyamadı.";
    public static string ApiReady => English ? "Connection not tested yet" : "Bağlantı henüz denenmedi";
    public static string ApiSuccess=>English?"Response verified":"Yanıt doğrulandı";
    public static string ApiOn => English ? "Auto-send is on." : "Otomatik gönderim açık.";
    public static string ApiOff => English ? "Auto-send is off. No request was sent." : "Otomatik gönderim kapalı. İstek gönderilmedi.";
    public static string ResumeConsent=>English?"The last request may have reached the provider. Send pending items again? This can incur another charge.":"Son istek sağlayıcıya ulaşmış olabilir. Bekleyen eşyalar yeniden gönderilsin mi? Tekrar ücret alınabilir.";
    public static string PendingQueue=>English?"Pending items paused. Check the queue before resuming.":"Bekleyenler duraklatıldı. Devam etmeden önce sırayı kontrol et.";
    public static string SettingChanged=>English?"A setting changed, so the answer was not used. The item is still in the queue.":"Ayar değiştiği için gelen yanıt kullanılmadı. Eşya sırada bekliyor.";
    public static string QueueSetAside=>English?"Waiting items could not be read. Copy them again.":"Bekleyen eşyalar okunamadı. Tekrar kopyala.";
    public static string JournalError=>English?"Cannot save or load the queue. Sending stopped.":"Sıra kaydedilemedi veya okunamadı. Gönderim durdu.";
    public static string ApiFailure(ApiError e)=>e switch{
        ApiError.Limit=>English?"Usage limit reached. No automatic retry.":"Kullanım sınırına ulaşıldı. Otomatik tekrar yok.",
        ApiError.Busy=>English?"Provider server temporarily busy. Copy again shortly.":"Sağlayıcı sunucusu geçici olarak meşgul. Biraz sonra tekrar kopyala.",
        ApiError.Timeout=>English?"Request timed out. Check your API account before retrying.":"Yanıt zaman aşımına uğradı. Tekrar denemeden önce API hesabını kontrol et.",
        ApiError.Configuration or ApiError.Key=>KeyInvalid,
        ApiError.Access=>English?"The provider refused this project. Check its access and billing in your API account.":"Sağlayıcı bu projeyi kabul etmedi. API hesabında projenin erişimini ve faturalandırmasını kontrol et.",
        ApiError.Format=>English?"Invalid or mismatched response. Queue paused.":"Yanıt hatalı veya eşleşmedi. Sıra duraklatıldı.",
        _=>English?"Connection interrupted. Check your API account before retrying.":"Bağlantı kesildi. Tekrar denemeden önce API hesabını kontrol et."};
    public static string ConfirmAi=>English?"Confirm an AI suggestion after equipping":"Taktıktan sonra yapay zekâ önerisini onayla";
}
