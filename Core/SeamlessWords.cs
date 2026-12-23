namespace Lens;
public static partial class Words {
    public static string BridgeBusy=>English?"Clipboard busy. Press F8 to copy the draft.":"Pano meşgul. Taslağı kopyalamak için F8’e bas.";
    public static string BridgeFallback=>English?"Shortcut unavailable. Use the panel or tray.":"Kısayol kullanılamıyor. Paneli veya tepsiyi kullan.";
    public static string ApiSetup=>English?"Connect API":"API’ye bağlan";
    public static string ApiIntro=>English?"Optional automation":"İsteğe bağlı otomasyon";
    public static string GetKey=>English?"Create API key":"API anahtarı oluştur";
    public static string Prices=>English?"Prices and limits":"Ücret ve kotalar";
    public static string LoadModels=>English?"List models":"Modelleri getir";
    public static string LoadingModels=>English?"Loading models…":"Modeller alınıyor…";
    public static string PickModel=>English?"Pick from list":"Listeden seç";
    public static string CreateKey=>English?"Get a key":"Anahtar al";
    public static string ModelLabel=>"Model";
    public static string ProfileFormHint=>English?"Class, Level and goal are enough to start. Leave unknown values blank.":"Başlamak için Class, Level ve hedef yeter. Bilmediğin değerleri boş bırak.";
    public static string ProfileMore(bool open)=>open?(English?"Hide details  ▴":"Diğer bilgileri gizle  ▴"):(English?"More details  ▾":"Diğer bilgiler  ▾");
    public static string ProfileMoreHint(int filled)=>(English?"Attributes, Life, defences, Act, League and notes":"Attribute, Life, savunma, Act, League ve notlar")+
        (filled==0?"":English?"   ·   "+filled+" filled":"   ·   "+filled+" alan dolu");
    public static string ResistanceForm=>English?"Resistance   ·   uncapped, with equipped gear":"Resistance   ·   uncapped, takılı ekipman dahil";
    public static string MissingRecords=>English?"Also missing   ·   ":"Diğer eksik kayıtlar   ·   ";
    public static string SlotTargets=>English?"What to look for in empty slots":"Kayıtsız slotlarda aranacaklar";
    public static string ChooseModel=>English?"Choose a model":"Model seç";
    public static string ConfirmModel=>English?"Use this model":"Bu modeli kullan";
    public static string ModelsHelp=>English?"Only a model list is requested. No item or test prompt is sent.":"Yalnız model listesi istenir. Eşya veya test mesajı gönderilmez.";
    public static string CatalogReady=>English?"Key accepted for listing. Evaluation is still untested.":"Listeye erişildi. Eşya değerlendirmesi henüz sınanmadı.";
    public static string CatalogUnavailable=>English?"No compatible list. Enter the model in Settings > AI.":"Uygun liste yok. Modeli Ayarlar > Yapay Zekâ bölümünde girebilirsin.";
    public static string CatalogOffline=>English?"Cannot reach the service. No evaluation was sent.":"Hizmete ulaşılamadı. Değerlendirme gönderilmedi.";
    public static string CheckKey=>English?"Check the API key and access permissions.":"API anahtarını ve erişim yetkisini kontrol et.";
    public static string SendsAfterSaving=>English?" Auto-send starts when you save.":" Kaydedince Oto. gönder açılır.";
    public static string ApiCost(string id)=>id=="google"?
        (English?"Decision 2 is free within Google’s limits. Google’s terms: professional use, 18+. In the EEA, UK and Switzerland apps need a paid plan. Google may use text sent for free.":
        "Decision 2, Google’ın kotası içinde ücretsizdir. Google’ın koşulları: profesyonel kullanım, 18+. AEA, Birleşik Krallık ve İsviçre’de ücretli plan gerekir. Google ücretsiz gönderilen metni kullanabilir."):
        (English?"API usage is billed separately. A chat subscription does not guarantee API credit. Manual transfer needs no API key.":
        "API kullanımı ayrıca ücretlendirilebilir. Sohbet aboneliği API kredisi garantisi vermez. Manuel aktarımda anahtar gerekmez.");
    public static string MoreActions=>English?"More":"Diğer";
    public static string CompareVendor(bool on)=>on?(English?"Stop comparing vendor items":"Satıcı karşılaştırmasını kapat"):(English?"Compare vendor items":"Satıcı eşyalarını karşılaştır");
    public static string VendorShort=>English?"Vendor":"Satıcı";
    public static string NeedKeyTitle=>English?"One step left":"Son bir adım kaldı";
    public static string NeedKeyNote(string id)=>id=="google"?(English?"Add your free Gemini key so copied items can be judged.":"Kopyaladığın eşyaların değerlendirilmesi için ücretsiz Gemini anahtarını ekle."):
        English?"Add your API key so copied items can be judged.":"Kopyaladığın eşyaların değerlendirilmesi için API anahtarını ekle.";
    public static string AddKey=>English?"Add API key":"API anahtarı ekle";
    public static string NeedSendTitle=>English?"Ready to judge items":"Değerlendirmeye hazır";
    public static string NeedSendNote(string name)=>English?$"Turn it on and every item you copy goes to {name}.":$"Açınca kopyaladığın her eşya {name} ile değerlendirilir.";
    public static string TurnOnSending=>English?"Turn on auto-send":"Otomatik göndermeyi aç";
    public static (string Text,bool Accent)[] NextUp(string slot)=>English?[("Next up: ",false),(slot,true)]:[("Sırada ",false),(slot,true),(" var",false)];
    public static string LookAt(string slot){
        string key=slot.StartsWith("Main")?"Main":slot.StartsWith("Off")?"Off":slot.StartsWith("Ring")?"Ring":slot;
        return English?key switch{"Main"=>"See weapon","Off"=>"See off hand",_=>"See "+key.ToLowerInvariant()}:
            key switch{"Main"=>"Silaha bak","Off"=>"Off Hand’e bak","Helmet"=>"Miğfere bak","Body"=>"Zırha bak","Gloves"=>"Eldivene bak",
                "Boots"=>"Botlara bak","Belt"=>"Kemere bak","Amulet"=>"Kolyeye bak",_=>"Yüzüğe bak"};
    }
    public static (string Text,bool Accent)[] GearFine=>English?[("Your gear has ",false),("no urgent gap",true)]:[("Ekipmanında ",false),("acil bir açık",true),(" yok",false)];
    public static string GearFineNote=>English?"Copy an item you found to compare it.":"Bulduğun eşyayı kopyalayıp karşılaştırabilirsin.";
    public static (string Text,bool Accent)[] GoalFirst=>English?[("First pick a ",false),("build goal",true)]:[("Önce bir ",false),("build hedefi",true),(" seç",false)];
    public static string GoalFirstNote=>English?"Items are judged for that goal.":"Eşyalar bu hedefe göre değerlendirilir.";
    public static string WearingNow(string slot,string? worn)=>worn==null?slot:slot+(English?"   ·   wearing ":"   ·   takılı olan: ")+worn;
    public static string AllDifferences(int n)=>(English?"All changes":"Tüm farklar")+" ("+n+")";
    public static string FewerDifferences=>English?"Show fewer":"Daha az göster";
    public static string EnterResists=>English?"Enter resistances":"Dirençleri gir";
    public static string ResistsFine=>English?"Resistances capped":"Dirençler tamam";
    public static string ResistsShort(int n)=>English?(n==1?"1 resistance low":n+" resistances low"):n+" direnç düşük";
    public static string AddSkillShort=>English?"Add skills":"Skill ekle";
    public static string AddGuideShort=>English?"Add build guide":"Build rehberi ekle";
    public static string GapsRow=>English?"Build check":"Eksikler";
    public static string AutoSend=>English?"Auto-send":"Oto. gönder";
    public static string AutoSendState(bool on)=>AutoSend+" "+(on?On:Off);
    public static string LastVerdict(string name,string verdict)=>(English?"Last check: ":"Son karar: ")+name+", "+verdict;
    public static string NeedsLevel(int level)=>English?"Requires Level "+level:"Level "+level+" gerekir";
    public static string LevelSet(int level,string set)=>(level>0?"Level "+level+", ":"")+"Set "+set;
    public static string CopySlotTitle(string slot)=>English?$"{slot} is not recorded":$"{slot} henüz kayıtlı değil";
    public static string CopySlotNote=>English?"In the game, press Ctrl+C over the item you wear.":"Oyunda üzerindeki eşyanın üstündeyken Ctrl+C’ye bas.";
    public static string LookFor(string stats)=>(English?"Look for: ":"Bu slotta ara: ")+stats;
    public static string OtherWeapon(string slot,string name)=>slot+"   "+name;
    public static string RemoveRecord=>English?"Delete record":"Kaydı sil";
    public static string FirstGearTitle=>English?"First copy the gear you wear":"Önce üzerindeki eşyaları kopyala";
    public static string FirstGearNote=>English?"Press Ctrl+C over each equipped item, then over the one you found.":"Takılı her eşyanın üzerinde Ctrl+C’ye bas, sonra bulduğun eşyayı kopyala.";
    public static string NotAdded=>English?"Not added":"Eklenmedi";
    public static string NotEntered=>English?"Not entered":"Girilmedi";
    public static string ItemsRecorded(int n)=>n==0?(English?"Nothing recorded":"Kayıt yok"):n+(English?" recorded":" kayıt");
    public static string SkillCount(int n)=>n+" skill"+(English && n!=1?"s":"");
    public static string TotalsEntered(int n)=>n+(English?(n==1?" value entered":" values entered"):" değer girildi");
    public static string GuideRow=>English?"Build guide":"Build rehberi";
    public static string StatsRow=>English?"Character stats":"Karakter değerleri";
    public static string[] FirstSteps=>English?["Copy the gear you wear with Ctrl+C.","Copy an item you found.","See the verdict on top of the game."]:
        ["Üzerindeki eşyaları Ctrl+C ile kopyala.","Bulduğun eşyayı kopyala.","Kararı oyunun üstünde gör."];
    public static string[] PaletteGroups=>English?["Page","Action","Character"]:["Ekran","Komut","Karakter"];
    public static string HelpBridge(string key)=>English?
        $"Paste the draft into chat and send it. Copy the full reply and press {key}.":$"Taslağı sohbete yapıştırıp gönder. Yanıtın tamamını kopyala ve {key} tuşlarına bas.";
    public static string DraftHeader=>English?"F8  Review":"F8  İncele";
    public static string ImportHot=>English?"Import reply and return to game":"Yanıtı al ve oyuna dön";
    public static string WebHot=>English?"Open provider chat (Desktop or web)":"Sağlayıcı sohbetini aç (Desktop veya web)";
    public static string DraftPreview=>English?"Review draft":"Taslağı incele";
    public static string PendingCount(int n)=>English?$"{n} pending":$"{n} bekliyor";
    public static string CopyOpen=>English?"Copy and open chat":"Kopyala ve sohbeti aç";
    public static string MovedDraft=>English?"Clipboard changed. Choose a draft to copy.":"Pano değişti. Kopyalamak istediğin taslağı seç.";
    public static string OldestExpired=>English?"16 drafts. Oldest expired.":"16 taslak. En eskisinin süresi doldu.";
    public static string ShortcutHint(string web,string import)=>English?
        $"{web} Open chat  ·  {import} Import reply":$"{web} Sohbeti aç  ·  {import} Yanıtı al";
    public static string BridgeIntro=>English?"Paste and send in any chat. Copy the entire JSON reply.":"İstediğin sohbete yapıştırıp gönder. JSON yanıtının tamamını kopyala.";
    public static string ModelMissing=>English?"Select a model first.":"Önce bir model seç.";
    public static string ReplyProblem(ReplyIssue code)=>code switch{
        ReplyIssue.Empty=>English?"No text. Copy the full reply.":"Panoda metin yok. Yanıtın tamamını kopyala.",
        ReplyIssue.Clipboard=>ClipboardBusyTryAgain,
        ReplyIssue.Length=>English?"Reply too long. Ask for shorter JSON.":"Yanıt çok uzun. Daha kısa JSON iste.",
        ReplyIssue.Incomplete=>English?"Missing fields or items. Copy the full JSON.":"Alan veya eşya eksik. JSON’un tamamını kopyala.",
        ReplyIssue.Unknown=>English?"Request ID does not match a pending draft.":"İstek kimliği bekleyen taslaklarla eşleşmiyor.",
        ReplyIssue.Duplicate=>English?"This reply was already imported.":"Bu yanıt daha önce alındı.",
        ReplyIssue.Stale=>English?"Build or connection changed. Copy the item again.":"Build veya bağlantı değişti. Eşyayı yeniden kopyala.",
        ReplyIssue.Item=>English?"Item, number or slot does not match.":"Eşya, sıra numarası veya slot eşleşmiyor.",
        ReplyIssue.Conflict=>English?"Inconsistent stats or missing comparison data.":"Statlar çelişkili veya karşılaştırma verisi eksik.",
        ReplyIssue.NoDraft=>English?"No pending draft. Copy an item first.":"Bekleyen taslak yok. Önce eşyayı kopyala.",
        _=>English?"Expected JSON. Copy just the complete reply.":"JSON bekleniyor. Yalnızca tam yanıtı kopyala."
    };
}
