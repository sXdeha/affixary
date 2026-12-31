using System.Text.Json;
namespace Lens;

public sealed partial class Profile
{
    public string Name { get; set; } = "Monk";
    public string Class { get; set; } = "Monk";
    public string Ascendancy { get; set; } = "Acolyte of Chayula";
    // Existing profiles always have an explicit plan. A new quick start does not.
    public bool PlanPending {get;set;}
    public string Plan { get; set; } = Plans[0];
    public string Act { get; set; } = "";
    public string Area { get; set; } = "";
    public string League { get; set; } = "";
    public string Set { get; set; } = "I";
    public string Notes { get; set; } = "";
    public int Level { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public LevelEvent? Progress {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public int EffectiveLevel=>Math.Max(Math.Max(Level,LastLogLevel),Progress?.Level??0);
    public int Cap { get; set; } = 75;
    // The recorded maximum is that of the three elements. Nothing says that Chaos has been raised with them.
    internal int CapOf(string key)=>key=="Chaos res"?75:Cap;
    public Dictionary<string,int> Totals { get; set; } = new();
    public Dictionary<string,string> Gear { get; set; } = new();
    public Dictionary<string,string> Sources {get;set;}=new();
    // Equipped records this version cannot read. Raw text is kept and retried on every start.
    public List<HeldItem> Held {get;set;}=new();
    public List<AutoChange> Undo {get;set;}=new();
    public List<Change> Changes {get;set;} = new();
    public static readonly string[] Plans=["Blade of Night  /  Chaos dagger","Lightning Arrow  /  Bow","Physical attacks  /  General","Spells  /  Caster","Minions  /  Summoner"];
    public static readonly string[] Fields=[..Item.Attr,..Item.Res,"Life","ES","Evasion","Armour","Spirit","Mana"];
    public bool Bow=>Plan==Plans[1];
    public bool Blade=>Plan==Plans[0];
    // How a goal typed by the player is scored. A preset always decides this itself. Empty means not chosen yet.
    public static readonly string[] Kinds=["Attacks","Spells","Minions"];
    public string PlanKind {get;set;}="";
    public static string KindOf(string plan,string chosen){int id=Array.IndexOf(Plans,plan);return id<0?chosen:Kinds[Math.Max(0,id-2)];}
    [System.Text.Json.Serialization.JsonIgnore] public string Scoring=>KindOf(Plan,PlanKind);
    // Attack scoring is what every typed goal used before, so it keeps the old identity and its saved decisions.
    internal string PlanKey=>Casting && !Plans.Contains(Plan)?Plan+"\n"+PlanKind:Plan;
    public bool Caster=>Scoring==Kinds[1];
    public bool Summoner=>Scoring==Kinds[2];
    // Plans whose damage does not come from weapon hits.
    public bool Casting=>Caster||Summoner;
    // One immutable parse per occupied slot. Public callers receive mutable, isolated copies.
    readonly Dictionary<string,Item> parsed=new();
    public Item? At(string slot)=>ReadSlot(slot)?.Copy();
    // Private analysis paths never mutate or expose the cached instance.
    internal Item? ReadSlot(string slot){
        if(!Gear.TryGetValue(slot,out var raw)){parsed.Remove(slot);return null;}
        if(!parsed.TryGetValue(slot,out var item) || item.Raw!=raw)parsed[slot]=item=Reader.Parse(raw);
        return item;
    }
    internal Dictionary<string,Item> AnalysisGear()=>Gear.Keys.ToDictionary(slot=>slot,slot=>ReadSlot(slot)!);
    public Dictionary<string,Item> Equipped()=>Gear.Keys.ToDictionary(slot=>slot,slot=>At(slot)!);
    public string? Partner(string slot) => Slots.Shared(slot)?null:(slot.StartsWith("Main")?"Off ":"Main ")+Slots.Set(slot);
    // Old releases discarded all sheet totals on an unknown ambush implicit.
    // Recover only additive fields for the last confirmed swap, never life or mana.
    internal void RecoverAmbushSwap(){
        if(Totals.Count!=0 || Undo.FirstOrDefault() is not AutoChange last || last.Before==null ||
           Sources.GetValueOrDefault(last.Slot)!=AutoGear.Copy || Slots.Shared(last.Slot) || Slots.Set(last.Slot)!=Set ||
           At(last.Slot) is not Item now || now["Lucky ambush"]==0 || now.Unknown.Count>0 ||
           Changes.FirstOrDefault() is not Change change || change.Slot!=last.Slot || change.After!=now.Name)return;
        var old=Reader.Parse(last.Before);
        if(old.Name!=change.Before || old.Unknown.Count!=0 || old.Kind!=now.Kind || now.Rarity=="Unique" || old.Rarity=="Unique")return;
        foreach(string k in Item.Attr.Concat(Item.Res))
            if(last.Totals.TryGetValue(k,out int value))Totals[k]=value+(int)(now[k]-old[k]);
    }
    internal readonly Dictionary<string,string> LastRemovedRaw=new();
    public void Record(string slot,Item? item,bool swap=false)
    {
        if(!Slots.All.Contains(slot)||item!=null&&!Slots.For(item.Kind).Contains(slot))throw new ArgumentException("Check slot.");
        var old=At(slot);
        // Copying the held item again describes the same gear. Another item is a change of unknown size.
        bool replacesHeld=item!=null && Held.Any(h=>h.Slot==slot && h.Name!=item.Name);
        Held.RemoveAll(h=>h.Slot==slot);
        Undo.Clear();Sources.Remove(slot);
        if(item==null)SeenAt.Remove(slot);else SeenAt[slot]=DateTimeOffset.UtcNow;
        if(old?.Raw==item?.Raw)return;
        if(old!=null)LastRemovedRaw[slot]=old.Raw; else LastRemovedRaw.Remove(slot);
        Changes.Insert(0,new(slot,old?.Name,item?.Name,DateTime.Now));
        if(Changes.Count>40)Changes.RemoveAt(40);
        // Life and Energy Shield are estimated while the old gear is still in place.
        // "Can't use Body Armour" takes a second item out of use, and one that comes off gives its slot back.
        var shut=item!=null && old!=null && Rules.Closes(item,slot)!=""?HandSwap.Falls(this,item,slot):null;
        var open=item!=null && old!=null && Rules.Closes(old,slot) is {Length:>0} was && Rules.Closes(item,slot)!=was?ReadSlot(was):null;
        var moved=item!=null && old!=null && Endurance.Pool(this) is {} now?Endurance.Swapped(this,now,item,old,shut):null;
        var ratings=item!=null && old is {Unidentified:false}?Defence.Carry(this,item,old,shut):new();
        if(item==null) Gear.Remove(slot); else Gear[slot]=item.Raw;
        // Baseline sync describes an item already worn. A confirmed swap changes the sheet.
        if((swap || item==null || old!=null || replacesHeld) && (Slots.Shared(slot)||Slots.Set(slot)==Set)){
            SheetDerived=true;
            Carried.Clear();
            if(moved is {} then){Carried["Life"]=(int)Math.Round(then.Life);Carried["ES"]=(int)Math.Round(then.Shield);}
            foreach(var (key,value) in ratings)Carried[key]=value;
            if(item==null || old==null || old.Unidentified || item.Unidentified)Totals.Clear();
            else {
                // Forget only totals that an unreadable line may have changed. Rarity alone proves nothing.
                var unclear=SheetEffect.Unclear(old,this);unclear.UnionWith(SheetEffect.Unclear(item,this));
                if(shut!=null)unclear.UnionWith(SheetEffect.Unclear(shut));
                // Whether it is worn again is not known until it is copied.
                if(open!=null){unclear.UnionWith(open.Stats.Keys);if(Rules.Mirrors(open))unclear.UnionWith(item.Stats.Keys);}
                foreach(string key in Totals.Keys.ToArray()){
                    if(!unclear.Contains(key) && (Item.Attr.Contains(key)||Item.Res.Contains(key)))Totals[key]+=(int)(Rules.Own(this,item,slot,key)-Rules.Own(this,old,slot,key)-(shut?[key]??0));
                    else Totals.Remove(key);
                }
            }
        }
    }
}
public sealed record HeldItem(string Slot,string Raw,string? Source=null,DateTimeOffset? Seen=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Name=>
        (Raw.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(2) ?? "") is {Length:>0 and <=110} name ? name : "?";
}
// Attribute and Resistance totals that the unread lines of an item may influence.
internal static class SheetEffect
{
    const System.Text.RegularExpressions.RegexOptions Any=System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant;
    static readonly System.Text.RegularExpressions.Regex
        // Maximum Resistance moves the cap, not the uncapped total. Scaling and requirements read an Attribute without changing it.
        Harmless=new(@"^[+-]?\d+% to (?:all )?Maximum .*Resistances?\b|\bper \d+ \w+|\bAttribute Requirements\b",Any),
        Broad=new(@"\b(?:equipped|bonus(?:es)?|modifiers?|doubled?|effects?|passives?|socketed|instead|equal|reflects?|opposite|other)\b",Any),
        // Words that would leave every total open, in lines about something else: a Critical Damage Bonus, the size of an area, an enemy, another number.
        Named=new(@"^(?:Enemies|Allies|Minions|Undead Minions|Totems|Your Totems|Companions|Offering Skills|Warcry Skills|Curse Skills)\b.*|\bEnemy Monster .*|\bPenetrates? .*|\bCritical (?:Spell )?Damage Bonus\b|\bDouble Stun Buildup\b|\b(?:Magnitude|Radius|Rating|Threshold|Generation) is Doubled\b|"+
            @"\bArea of Effect\b|\b(?:Skill|Charm|Charms|Buff) Effect(?: Duration)?\b|\beffect duration\b|\beffect of (?:your Mark Skills|(?:Chill|Shock|Blind) on you)\b|\bEffects? (?:happen|ends|are not removed|constantly)\b|\bRecoup Effects\b|\bequal to (?=\d+%)|"+
            @"\b(?:Damage|Magnitudes?|Buildup|Chance) instead of\b|\binstead of (?:\w+ )?(?:Damage|Buildup)\b|\bto other (?=Enemies)",Any),
        Resist=new(@"\bResist",Any),Attribute=new(@"\bAttributes?\b",Any);
    static readonly (string Key,System.Text.RegularExpressions.Regex Word)[]
        Elements=[..Item.Res.Select(k=>(k,new System.Text.RegularExpressions.Regex(@"\b"+k.Split(' ')[0]+@"\b",Any)))],
        Stats=[("Str",new(@"\bStrength\b",Any)),("Dex",new(@"\bDexterity\b",Any)),("Int",new(@"\bIntelligence\b",Any))];
    internal static bool Touches(string effect)=>GameLines.Told(effect) is var line && Inherent.Of(line)=="" && !Rules.Plain(line) && Rest(line) is var rest && (Broad.IsMatch(rest) || Attribute.IsMatch(rest) || Resist.IsMatch(rest) || Stats.Any(x=>x.Word.IsMatch(rest)));
    static string Rest(string line)=>Named.Replace(Harmless.Replace(line,""),"");
    // With the character at hand, a line whose effect is exact leaves nothing open, see Rules.Own.
    internal static HashSet<string> Unclear(Item item,Profile? p=null){
        var keys=new HashSet<string>();
        // A granted Purity aura raises Resistance while its Spirit is reserved.
        if(item.Grants.Any(g=>g.Contains("Purity",StringComparison.OrdinalIgnoreCase)))keys.UnionWith(Item.Res);
        foreach(string raw in item.Unknown){
            // It ends what an Attribute gives. The Attribute itself and every Resistance stay as they are.
            string plain=GameLines.Told(Reader.Clean(raw));
            if(Inherent.Of(raw)!="" || Rules.Plain(plain) || p!=null && Rules.Exact(p,plain))continue;
            string line=Rest(plain);
            if(Broad.IsMatch(line)){keys.UnionWith(Item.Attr);keys.UnionWith(Item.Res);return keys;}
            if(Attribute.IsMatch(line))keys.UnionWith(Item.Attr);
            else keys.UnionWith(Stats.Where(x=>x.Word.IsMatch(line)).Select(x=>x.Key));
            if(!Resist.IsMatch(line))continue;
            var named=Elements.Where(x=>x.Word.IsMatch(line)).Select(x=>x.Key).ToArray();
            keys.UnionWith(named.Length>0?named:Item.Res);
        }
        return keys;
    }
}
public record Change(string Slot,string? Before,string? After,DateTime When);
public sealed class State
{
    // Absence on an older save means the original Turkish interface, not first run.
    public string UiLanguage {get;set;}="tr";
    public string ReplyLanguage {get;set;}="tr";
    // Obsidian is the only look since 1.21.0. The word is still written, so an older version that is put back opens the same way.
    public string Theme {get=>"orb";set{}}
    public string OrbAccent {get;set;}="gold";
    // The face of the letters: "sans" or "book". Empty means the book letters that belong to the look.
    public string Face {get;set;}="";
    // Everyone starts in English. Turkish is one press away on the first screen and in Settings.
    public static State Fresh()=>new(){UiLanguage="en",ReplyLanguage="en",ProviderId="google"};
    [System.Text.Json.Serialization.JsonIgnore] public bool RequiresSave {get;set;}
    // Set when loading moved a record aside. The untouched file is copied before the next write.
    [System.Text.Json.Serialization.JsonIgnore] internal bool Quarantined {get;set;}
    public List<Profile> Profiles {get;set;}=[new()];
    public int Index {get;set;}
    public string Inspect {get;set;}="Ctrl+Shift+F8";
    public string Confirm {get;set;}="Ctrl+Shift+F9";
    public string ImportKey {get;set;}="Ctrl+Shift+F10";
    public string WebKey {get;set;}="Ctrl+Shift+F11";
    // 1.21.0. Turns the comparison of vendor items on and off without leaving the game.
    public string VendorKey {get;set;}="Ctrl+Shift+F7";
    internal void RestoreBridgeKeys(){
        var used=new HashSet<string>([Inspect,Confirm],StringComparer.OrdinalIgnoreCase);
        string Free(string? value){
            if(!string.IsNullOrWhiteSpace(value) && value.Length<=40 && used.Add(value))return value;
            return new[]{"Ctrl+Shift+F10","Ctrl+Shift+F11","Ctrl+Alt+F10","Ctrl+Alt+F11"}.First(used.Add);
        }
        ImportKey=Free(ImportKey);WebKey=Free(WebKey);
        // The keys that were there first keep their place.
        if(string.IsNullOrWhiteSpace(VendorKey) || VendorKey.Length>40 || !used.Add(VendorKey))
            VendorKey=new[]{"Ctrl+Shift+F7","Ctrl+Alt+F7","Ctrl+Shift+F6","Ctrl+Alt+F6","Ctrl+Shift+F5"}.First(used.Add);
    }
    public string Position {get;set;}="Near pointer";
    public int Seconds {get;set;}=8;
    public int ReplySeconds {get;set;}=25;
    public bool AutoProgress {get;set;}=true;
    public bool PreferGold {get;set;}
    public string ProviderId {get;set;}="openai";
    public bool UseApi {get;set;}
    // The service the player agreed to send to. "off" after the switch was turned off, empty while nothing was chosen.
    public string AutoSend {get;set;}="";
    public bool ChatMode {get;set;}=true;
    public bool AutoCopy {get;set;}=true;
    public bool AutoTrack {get;set;}=true;
    public int PanelScale {get;set;}=100;
    public bool TrackSession {get;set;}=true;
    public bool QuickChecks {get;set;}=true;
    public int CrystalVolume {get;set;}=40;
    public bool ReplySound {get;set;}=true;
    public bool BatchCompare {get;set;}=true;
    public int? PanelX {get;set;}
    public int? PanelY {get;set;}
    public bool PrimaryOnly {get;set;}
    // The whole window in a smaller, shorter form. Older records have no such field and stay as they were.
    public bool CompactView {get;set;}
    public bool ShowOverlay {get;set;}=true;
    public bool CheckUpdates {get;set;}=true;
    [System.Text.Json.Serialization.JsonIgnore] public Profile Active=>Profiles[Index];
}
public class Store(string folder)
{
    public bool IsFresh=>loaded && expected==null;
    public string FilePath=>Path.Combine(folder,"profiles.json");
    public string BackupFolder=>Path.Combine(folder,"Backups");
    static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
    byte[]? expected;
    bool loaded;
    static bool Orphans(string dir)=>
        (Directory.Exists(dir) && (Directory.EnumerateFiles(dir,"profiles.json.*.tmp").Any() ||
        Directory.EnumerateFiles(dir,"profiles.before-*.json").Any() || Directory.EnumerateFiles(dir,"reviews-*.json").Any()));
    static bool HasBackup(string dir)=>File.Exists(Path.Combine(dir,"profiles.json.bak")) ||
        (Directory.Exists(dir) && Directory.EnumerateFiles(dir,"profiles.before-*.json").Any()) ||
        (Directory.Exists(Path.Combine(dir,"Backups")) && Directory.EnumerateFiles(Path.Combine(dir,"Backups"),"profiles-*.json").Any());
    // The application was called Exile Lens before 1.9.0. Its folder stays valid when it could not be renamed.
    static readonly string[] Homes=["Affixary","ExileLens"];
    // Prefer the established installed profile when a Desktop extraction has no history.
    public static Store Resolve(string appDir,string localRoot,string desktop){
        string app=Path.TrimEndingDirectorySeparator(appDir),local=Path.Combine(appDir,"Data");
        bool Inside(string root)=>Homes.Any(home=>app.Equals(Path.Combine(root,home),StringComparison.OrdinalIgnoreCase));
        bool HasRecords(string d)=>File.Exists(Path.Combine(d,"profiles.json"))||HasBackup(d)||Orphans(d);
        // A copy keeps its own records. Otherwise records left under the former name are used where they are.
        var places=Homes.Select(home=>Path.Combine(localRoot,home,"Data")).ToList();
        if(Inside(localRoot))places.Insert(0,local);
        string installed=places.Find(HasRecords)??places[0];
        bool desktopCopy=Inside(desktop);
        bool portable=File.Exists(Path.Combine(appDir,"portable.flag"));
        if(!portable || desktopCopy && !HasRecords(local) && HasRecords(installed))return new Store(installed);
        return new Store(local);
    }
    public void PreserveForUpgrade(){
        if(!File.Exists(FilePath))return;
        var version=typeof(Store).Assembly.GetName().Version!.ToString(3);
        var snapshot=Path.Combine(folder,"profiles.before-"+version+".json");
        if(!File.Exists(snapshot))SafeFile.Write(snapshot,SafeFile.Read(FilePath),false);
    }
    // Every later save leaves a daily backup before it writes. A temporary file without one is the very first save, stopped before
    // its last step. A complete one is that record. One that breaks off holds nothing to keep the player out for, and stays where it is.
    bool FinishFirstSave(){
        if(!Directory.Exists(folder))return false;
        foreach(var file in new DirectoryInfo(folder).GetFiles("profiles.json.*.tmp").OrderByDescending(f=>f.LastWriteTimeUtc)){
            try{_=Decode(File.ReadAllBytes(file.FullName));}
            catch(Exception e) when(e is InvalidDataException or JsonException or FormatException or NotSupportedException or System.Text.RegularExpressions.RegexMatchTimeoutException){continue;}
            File.Move(file.FullName,FilePath);
            return true;
        }
        return false;
    }
    public State Load()
    {
        if(!File.Exists(FilePath)){
            if(HasBackup(folder))throw new InvalidDataException(Words.ProfileMissingBackupsInData);
            if(Directory.Exists(folder) && Directory.EnumerateFiles(folder,"reviews-*.json").Any())throw new InvalidDataException(Words.ProfileMissing);
            if(!FinishFirstSave()){
                loaded=true;expected=null;
                return State.Fresh();
            }
        }
        byte[] data=SafeFile.Read(FilePath);
        var state=Decode(data);
        expected=data;loaded=true;
        return state;
    }
    static bool Readable(string slot,string? raw){
        try{return Slots.For(Reader.Parse(raw).Kind).Contains(slot);}
        catch(Exception e) when(e is FormatException or OverflowException or System.Text.RegularExpressions.RegexMatchTimeoutException){return false;}
    }
    // One record a new or older parser cannot read must not lock the player out of every character.
    static void SetAside(State state,Profile p){
        p.Held??=new();
        p.Held.RemoveAll(h=>h?.Slot==null || h.Raw==null);
        foreach(var h in p.Held.ToArray())
            if(!p.Gear.ContainsKey(h.Slot) && Readable(h.Slot,h.Raw)){
                p.Gear[h.Slot]=h.Raw;p.Held.Remove(h);
                if(h.Source!=null)p.Sources[h.Slot]=h.Source;
                if(h.Seen is DateTimeOffset seen)p.SeenAt[h.Slot]=seen;
                state.RequiresSave=true;
            }
        foreach(var (slot,raw) in p.Gear.ToArray()){
            if(raw!=null && Reader.Usable(raw) is var clean && clean!=raw){p.Gear[slot]=clean;state.RequiresSave=true;}
            if(Readable(slot,raw))continue;
            p.Held.RemoveAll(h=>h.Slot==slot);
            if(raw!=null)p.Held.Add(new(slot,raw,p.Sources.GetValueOrDefault(slot),p.SeenAt.TryGetValue(slot,out var seen)?seen:null));
            p.Gear.Remove(slot);p.Sources.Remove(slot);p.SeenAt.Remove(slot);
            state.RequiresSave=state.Quarantined=true;
        }
        // Undo runs newest first, so nothing behind an unreadable step can be reached.
        int broken=p.Undo.FindIndex(u=>u is {Slot:not null,Before:not null} && !Readable(u.Slot,u.Before));
        if(broken>=0){p.Undo.RemoveRange(broken,p.Undo.Count-broken);state.RequiresSave=state.Quarantined=true;}
    }
    // Loading tolerates unreadable gear. Writing never does, so a bad record cannot enter through the app.
    static State Decode(byte[] data,bool strict=false){
        var bytes=data.AsSpan();
        if(bytes.StartsWith(System.Text.Encoding.UTF8.Preamble))bytes=bytes[3..];
        using var doc=JsonDocument.Parse(bytes.ToArray());
        if(doc.RootElement.ValueKind!=JsonValueKind.Object || !doc.RootElement.TryGetProperty("Profiles",out var profiles) ||
           profiles.ValueKind!=JsonValueKind.Array || profiles.EnumerateArray().Any(p=>p.ValueKind!=JsonValueKind.Object ||
           !p.TryGetProperty("Gear",out var gear) || gear.ValueKind!=JsonValueKind.Object || !p.TryGetProperty("Name",out _)))
            throw new InvalidDataException(Words.IncompleteProfile);
        var state=doc.Deserialize<State>()??throw new InvalidDataException();
        if(state.Index<0 || state.Index>=state.Profiles.Count || state.Seconds is <2 or >30 || string.IsNullOrWhiteSpace(state.Inspect)||string.IsNullOrWhiteSpace(state.Confirm))throw new InvalidDataException();
        state.RestoreBridgeKeys();
        if(Provider.Find(state.ProviderId)==null){state.ProviderId="openai";state.UseApi=false;}
        if(state.UiLanguage is not ("en" or "tr"))state.UiLanguage="en";
        if(state.ReplyLanguage is not ("en" or "tr"))state.ReplyLanguage=state.UiLanguage;
        if(state.Face is not ("" or "sans" or "book"))state.Face="";
        if(state.PanelScale is not (85 or 100 or 115 or 130))state.PanelScale=100;
        if(state.ReplySeconds is <0 or >120)state.ReplySeconds=25;
        var ids=new HashSet<Guid>();
        foreach(var p in state.Profiles){
            if(p.MemoryId==Guid.Empty || !ids.Add(p.MemoryId)){p.MemoryId=Guid.NewGuid();ids.Add(p.MemoryId);state.RequiresSave=true;}
            if(p.Cap is <1 or >90 || p.Class==null || p.Ascendancy==null || p.Notes==null || p.Gear==null ||
               p.Changes==null || p.Changes.Any(c=>c==null || !Slots.All.Contains(c.Slot)))throw new InvalidDataException();
            if(!Profile.Focuses.Contains(p.Focus) || p.PrimarySkill is null or {Length:>64} || p.Act==null)throw new InvalidDataException(Words.InvalidBuildPreference);
            if(!Profile.Kinds.Contains(p.PlanKind))p.PlanKind="";
            if(p.Carried==null || p.Carried.Values.Any(v=>v<0))p.Carried=new();
            if(p.LastLogLevel is <0 or >100 || p.Skills==null || p.CopiedGems==null || p.GemSeen==null || p.SeenAt==null || p.Skills.Concat(p.CopiedGems).Any(g=>g==null || !g.Valid))throw new InvalidDataException();
            if(string.IsNullOrWhiteSpace(p.Plan) || p.Plan.Length>80 || p.Plan.Any(char.IsControl) || p.Set is not ("I" or "II") || p.Level is <0 or >100 || p.Totals==null || p.Changes==null || string.IsNullOrWhiteSpace(p.Name))throw new InvalidDataException();
            if(p.Undo==null || p.Sources==null || p.Undo.Count>12)throw new InvalidDataException();
            if(!strict)SetAside(state,p);
            if(p.Held==null || p.Held.Any(h=>h?.Slot==null || h.Raw==null))throw new InvalidDataException();
            foreach(var u in p.Undo)
                if(u==null || !Slots.All.Contains(u.Slot)||u.Totals==null||u.Before!=null&&!Slots.For(Reader.Parse(u.Before).Kind).Contains(u.Slot))throw new InvalidDataException();
            foreach(var (s,text) in p.Gear)if(!Slots.For(Reader.Parse(text).Kind).Contains(s))throw new InvalidDataException();
            if(p.TargetBuild!=null && !p.TargetBuild.ValidForStore())throw new InvalidDataException();
        }
        foreach(var profile in state.Profiles){
            if(profile.LastSheet==null)throw new InvalidDataException();
            if(!profile.Migrated){
                profile.RecoverAmbushSwap();
                profile.LastSheet=new(profile.Totals);
                profile.Migrated=true;state.RequiresSave=true;
            }
        }
        return state;
    }
    void Daily(byte[] prior){
        Directory.CreateDirectory(BackupFolder);
        var file=Path.Combine(BackupFolder,"profiles-"+DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+".json");
        if(File.Exists(file))return;
        SafeFile.Write(file,prior,false);
        try{
            foreach(var old in Directory.GetFiles(BackupFolder,"profiles-????-??-??.json")
                // A copy from a clock that ran ahead does not push out the real ones.
                .Where(f=>DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(f)[9..],"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var day) && day<=DateOnly.FromDateTime(DateTime.Today))
                .OrderDescending(StringComparer.Ordinal).Skip(7))File.Delete(old);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){ /* Retain extra backups if locked. */ }
    }
    public string Integrity(){
        try{
            if(!File.Exists(FilePath))return expected==null && !HasBackup(folder)?Words.NoSavedProfileYet:Words.ProfileMissing;
            var data=File.ReadAllBytes(FilePath);
            if(expected!=null && !data.AsSpan().SequenceEqual(expected))return Words.FileChangedReopenTheApp;
            _=Decode(data);
            return Words.Verified;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or FormatException or System.Text.RegularExpressions.RegexMatchTimeoutException){
            return Words.CouldNotVerifyFile;
        }
    }
    public void Save(State state){
        Directory.CreateDirectory(folder);
        byte[]? prior=File.Exists(FilePath)?SafeFile.Read(FilePath):null;
        if(loaded && ((expected==null)!=(prior==null) || !expected.AsSpan().SequenceEqual(prior)))
            throw new IOException(Words.ProfileChangedExternallyReopenBefore);
        if(prior==null && HasBackup(folder))throw new IOException(Words.ProfileMissingBackupsWereNot);
        if(prior!=null && !loaded)Decode(prior);
        var next=JsonSerializer.SerializeToUtf8Bytes(state,Options);
        var validated=Decode(next,true);
        if(validated.Profiles.Select(p=>p.MemoryId).SequenceEqual(state.Profiles.Select(p=>p.MemoryId))==false)
            throw new InvalidDataException(Words.InvalidProfileID);
        if(state.Profiles.Any(p=>!p.Migrated)){
            var copy=JsonSerializer.Deserialize<State>(next)!;
            foreach(var p in copy.Profiles)p.Migrated=true;
            next=JsonSerializer.SerializeToUtf8Bytes(copy,Options);
        }
        if(prior==null)SafeFile.Write(FilePath,next,false);
        else if(!prior.AsSpan().SequenceEqual(next)){
            Daily(prior);
            if(state.Quarantined){
                string copy=Path.Combine(BackupFolder,"profiles-unreadable-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(prior))[..12]+".json");
                if(!File.Exists(copy))SafeFile.Write(copy,prior,false);
            }
            // The backup first, then the record. Both in one step (ReplaceFile) could stop with no record in place, and the application did not open.
            // Another program reading the backup does not hold up the player's change, today's copy is there.
            try{SafeFile.Write(FilePath+".bak",prior);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            SafeFile.Write(FilePath,next);
        }
        expected=next;loaded=true;
        foreach(var p in state.Profiles)p.Migrated=true;
        state.RequiresSave=state.Quarantined=false;
    }

}
