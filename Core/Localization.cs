using System.Globalization;
namespace Lens;

// Only display text changes language. Internal item vocabulary, slot names and verdicts are stable.
public static partial class Words {
    public static bool English {get;private set;}
    static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US"),Tr=CultureInfo.GetCultureInfo("tr-TR");
    public static CultureInfo Culture=>English?En:Tr;
    public static void Apply(State state){
        English=state.UiLanguage=="en";
        Prompts.English=state.ReplyLanguage=="en";
    }
    public static string Focus(string value)=>value switch{
        "Auto"=>Automatic,"Hasar" when English=>"Damage","Savunma" when English=>"Defence","Hareket" when English=>"Movement",_=>value};
    public static string Price(string gold)=>English?gold.Replace('.',','):gold;
    public static readonly Dictionary<string,string> EnglishLabels=new(){
        ["TAK"]="Equip",["KORU"]="Keep current",["KONTROL"]="Check first",["TAKILI"]="Already equipped",
        ["SAKLA"]="Stash",["BUY"]="Buy",["TEMP"]="Temporary",["PASS"]="Skip",["VALUE"]="Consider"
    };
}
public static partial class Prompts {
    public static bool English {get;internal set;}
    static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US"),Tr=CultureInfo.GetCultureInfo("tr-TR");
    public static CultureInfo Culture=>English?En:Tr;
}

public static partial class Words {
    public static string PendingUpdate=>English?"Update interrupted. Close Affixary and run the same updater again.":"Güncelleme yarım kaldı. Affixary'yi kapatıp aynı güncellemeyi tekrar çalıştır.";
    public static string Percent(int n)=>n+"%";
    public static string CountSkills(int n)=>n+(English && n!=1?" skills":" skill");
    public static string CountItems(int n)=>n+(English && n==1?" item":Items);
    public static string RetryStep(int attempt,int seconds,bool reading)=>
        (English?$"Attempt {attempt}   ·   {seconds} s   ·   ":$"{attempt}. deneme   ·   {seconds} sn   ·   ")+(reading?ReadingReply:Connection);
    public static string RecordPrompt(string slot,string name)=>(English?$"{slot}   /   Record {name}":slot+" için "+name)+AsEquippedNCheckTotalsIn;
    public static string AppLanguage=>English?"Interface language":"Arayüz dili";
    public static string ChatLanguage=>English?"ChatGPT replies":"ChatGPT yanıtları";
    public static string LanguageName(string code)=>code=="tr"?"Türkçe":"English";
    public static string[] Languages=>["English","Türkçe"];
    public static string[] Anchors=>[NearPointer,TopRight,TopLeft,BottomRight,BottomLeft];
    public static string Welcome=>English?"Set up Affixary":"Affixary’yi ayarla";
    public static string Start=>English?"Get started":"Başla";
    public static string StartNote=>English?"Copy equipped gear first. Copy a bag item to compare. F8 shows details.":"Önce takılı eşyayı, karşılaştırmak için çantadaki eşyayı kopyala. F8 ayrıntıları açar.";
    public static string ChatNote=>English?"Paste with Ctrl+V in ChatGPT Desktop. Auto-send is off.":"Taslağı ChatGPT Desktop’a Ctrl+V ile yapıştır. Otomatik gönderim kapalı.";
    public static string ProjectNote=>English?"For auto-send, open the Build önerisi chat in the Affixary project.":"Otomatik gönderim için Affixary projesindeki Build önerisi sohbetini aç.";
    public static string BadHero=>English?"Enter a name and Class. Level is optional, from 1 to 100.":"Ad ve Class gir. Level isteğe bağlı, 1 ile 100 arasında olmalı.";
    public static string SleepWarning=>English?"Windows resumed. Check the chat before resuming the queue.":"Windows uyandı. Sıraya devam etmeden önce sohbeti kontrol et.";
    public static string NoResend=>English?"Not resent":"Yeniden gönderilmedi";
    public static string EquipmentPage=>English?"Equipment":"Ekipman";
    public static string InspectorPage=>English?"Item Inspector":"Eşya inceleme";
    public static string BuildsPage=>English?"Builds":"Profiller";
    public static string Classic(string action)=>English?action:action switch{
        "EQUIP"=>"TAK","KEEP CURRENT" or "KEEP"=>"TAKILI KALSIN","CHECK UPGRADE"=>"ÖNCE KONTROL ET",
        "CHECK" or "REVIEW"=>"KONTROL ET","WORN"=>"ZATEN TAKILI","STASH"=>"SAKLA",
        "SELL"=>"SAT","IDENTIFY"=>"ÖNCE TANIMLA",_=>action};
    public static string[] Nav=>[Overview,EquipmentPage,InspectorPage,BuildsPage,Settings,English?"Build check":"Eksikler",English?"Loot filter":"Ganimet filtresi","Build",History2,English?"Session totals":"Oturum özeti",Diagnostics];
    public static string GearRecordedTitle=>English?"Equipped gear recorded":"Takılı ekipman kaydedildi";
    public static string GearUpdatedTitle=>English?"Equipped gear updated":"Ekipman güncellendi";
    public static string GearAlreadyTitle=>English?"Already recorded":"Zaten kayıtlı";
    public static string GearInferredTitle=>English?"Inferred gear move":"Tahmini ekipman";
    public static string GearFailedTitle=>English?"Could not record gear":"Ekipman kaydedilemedi";
    public static string GearContextUpdated=>English?"Current Build updated · old results cleared":"Mevcut Build güncellendi · eski sonuçlar temizlendi";
    public static string GearNoChange=>English?"No change · Current slot record is up to date":"Değişiklik yok · Mevcut kayıt güncel";
    public static string GearConfirmHint=>English?"Press Ctrl+C on the equipped slot to confirm":"Doğrulamak için takılı slotta Ctrl+C yap";
    public static string GearReplacedDetail(string oldName,string newName)=>English?$"Previous: {oldName} → New: {newName}":$"Önceki: {oldName} → Yeni: {newName}";
    public static string GearAmbiguousSlot(string slot)=>English?$"Slot {slot} does not match this item type. Confirm the slot in Equipment.":$"{slot} slotu bu eşya türüyle eşleşmiyor. Ekipman ekranından slotu doğrula.";
}
