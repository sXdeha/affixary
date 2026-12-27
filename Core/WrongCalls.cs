using System.Text.Json;
namespace Lens;

// 1.16.0. A verdict the player calls wrong, with everything needed to look at it again. It stays on this computer.
// No character name, note, guide text, request or key is part of it, and nothing the player wrote on an item.
public sealed record WrongCall {
    public DateTimeOffset When {get;init;}
    public string App {get;init;}="";
    // VERDICT when the player would have done the opposite, TEXT when only the words are wrong.
    public string Wrong {get;init;}="VERDICT";
    public string Verdict {get;init;}="";
    public string Slot {get;init;}="";
    public double? Certainty {get;init;}
    public bool Counted {get;init;}
    public string Reason {get;init;}="";
    public string Guard {get;init;}="";
    public string Gains {get;init;}="";
    public string Losses {get;init;}="";
    public string Conditions {get;init;}="";
    public string Route {get;init;}="";
    public string Item {get;init;}="";
    public bool Vendor {get;init;}
    // The other find of a verdict about two items, and where it goes.
    public string With {get;init;}="";
    public string WithSlot {get;init;}="";
    public string Class {get;init;}="";
    public string Ascendancy {get;init;}="";
    public string Plan {get;init;}="";
    public string PlanKind {get;init;}="";
    public string Focus {get;init;}="";
    public string PrimarySkill {get;init;}="";
    public string Act {get;init;}="";
    public string Set {get;init;}="I";
    public int Level {get;init;}
    public int SheetLevel {get;init;}
    public bool SheetDerived {get;init;}
    public bool HasSheet {get;init;}
    public int Cap {get;init;}=75;
    public Dictionary<string,int> Totals {get;init;}=new();
    public Dictionary<string,int> Carried {get;init;}=new();
    public Dictionary<string,string> Gear {get;init;}=new();
    public Dictionary<string,string> Sources {get;init;}=new();
    public Gem[] Skills {get;init;}=[];

    // Whether the verdict was to take the item, now or once it can be worn.
    public static bool Took(LootReply r)=>r.Verdict is "TAK" or "SAKLA" or "BUY" or "TEMP" or "VALUE";
    public static WrongCall From(Profile p,Item item,LootReply r,bool verdict)=>new(){
        When=DateTimeOffset.UtcNow,App=Updates.Current.ToString(),Wrong=verdict?"VERDICT":"TEXT",
        Verdict=r.Verdict,Slot=r.Slot,Certainty=r.Certainty,Counted=r.Counted,Reason=r.Reason,Guard=r.LocalGuard??"",Gains=r.Gains,Losses=r.Losses,Conditions=r.Conditions??"",Route=r.Route??"",
        Item=item.Sent,Vendor=item.Vendor,With=Lens.Item.Unnoted(r.With?.Raw??""),WithSlot=r.With?.Slot??"",Class=p.Class,Ascendancy=p.Ascendancy,Plan=p.PlanPending?"":p.Plan,PlanKind=p.PlanKind,Focus=p.Focus,PrimarySkill=p.PrimarySkill,Act=p.Act,Set=p.Set,
        Level=p.EffectiveLevel,SheetLevel=p.SheetLevel,SheetDerived=p.SheetDerived,HasSheet=p.SheetAt!=null,Cap=p.Cap,Totals=new(p.Totals),Carried=new(p.Carried),
        Gear=LiveBuild.SlotsFor(p).Where(p.Gear.ContainsKey).ToDictionary(s=>s,s=>Lens.Item.Unnoted(p.Gear[s])),
        Sources=LiveBuild.SlotsFor(p).Where(p.Sources.ContainsKey).ToDictionary(s=>s,s=>p.Sources[s]),Skills=[..p.Skills]};
    // The character as it was, to ask the same question again.
    public Profile Hero(){
        var p=new Profile{Name="Record",Class=Class,Ascendancy=Ascendancy,Plan=Plan==""?Profile.Plans[2]:Plan,PlanPending=Plan=="",PlanKind=PlanKind,Focus=Focus,PrimarySkill=PrimarySkill,Act=Act,Set=Set,
            Level=Level,SheetLevel=SheetLevel,SheetDerived=SheetDerived,SheetAt=HasSheet?When:null,Cap=Cap,Totals=new(Totals),Carried=new(Carried),Gear=new(Gear),Sources=new(Sources)};
        p.Skills.AddRange(Skills);
        return p;
    }
    public Item Candidate(){var item=Reader.Parse(Item);item.Vendor=Vendor;return item;}
}

public sealed class WrongCalls(string folder) {
    public const int Limit=100;
    public string FilePath=>Path.Combine(folder,"wrong-verdicts.json");
    static readonly JsonSerializerOptions options=new(){WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    public static WrongCall[]? Read(string path){
        try{
            if(!File.Exists(path))return [];
            var rows=JsonSerializer.Deserialize<WrongCall[]>(File.ReadAllText(path));
            return rows==null || rows.Any(r=>r is not {Item:not null,Gear:not null,Totals:not null,Verdict:not null,Slot:not null})?null:rows;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return null;}
    }
    // Null when the file is there but cannot be read.
    public int? Count=>Read(FilePath)?.Length;
    // The same verdict noted twice is one record, the later choice counts.
    public bool Add(WrongCall call){
        if(Read(FilePath) is not {} rows)return false;
        // Records from before 1.23.3 may still hold what was written on an item.
        rows=[..rows.Select(r=>r with{Item=Lens.Item.Unnoted(r.Item),With=Lens.Item.Unnoted(r.With??""),Gear=r.Gear.ToDictionary(g=>g.Key,g=>Lens.Item.Unnoted(g.Value))})];
        var next=rows.Where(r=>r.Item!=call.Item || r.Slot!=call.Slot || r.Verdict!=call.Verdict || r.Level!=call.Level).Prepend(call).Take(Limit).ToArray();
        string temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(folder);
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(next,options));stream.Flush(true);
            }
            File.Move(temp,FilePath,true);
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
        finally{try{File.Delete(temp);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}}
    }
    public bool Clear(){
        try{File.Delete(FilePath);return true;}catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
}
