using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Lens;

public sealed partial class Profile {
    public Guid MemoryId {get;set;}=Guid.NewGuid();
    public bool Migrated {get;set;}
    public int LastLogLevel {get;set;}
    public bool SheetDerived {get;set;}
    public int SheetLevel {get;set;}
    public Dictionary<string,int> LastSheet {get;set;}=new();
    public DateTimeOffset? SheetAt {get;set;}
    // Life and Energy Shield since the last sheet, moved along with every confirmed swap. Only an estimate, see Endurance.
    public Dictionary<string,int> Carried {get;set;}=new();
    public Dictionary<string,DateTimeOffset> SeenAt {get;set;}=new();
    public List<Gem> Skills {get;set;}=[];
    public List<Gem> CopiedGems {get;set;}=[];
    // Copied at this level, so its requirement is the one of today.
    internal bool SeenNow(Gem g)=>GemSeen.GetValueOrDefault(g.Name)>=EffectiveLevel;
    // The character level at which a tracked gem was last copied. Without one it may be an old record.
    public Dictionary<string,int> GemSeen {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    // own: the player copied it in the game, not from a trade listing. A tracked gem is then brought up to date, never down.
    public void Observe(Gem skill,bool own=false){
        if(!skill.Valid)throw new ArgumentException("Invalid skill");
        if(own && Skills.Any(s=>s.Name.Equals(skill.Name,StringComparison.OrdinalIgnoreCase) && s.Level<=skill.Level)){Track(skill);return;}
        CopiedGems.RemoveAll(s=>s.Name.Equals(skill.Name,StringComparison.OrdinalIgnoreCase));
        if(Skills.Contains(skill)){GemSeen[skill.Name]=EffectiveLevel;return;}
        // The same tracked gem, recorded before tags were read. Only its tags are new.
        int known=Skills.FindIndex(s=>s.Tags==null && s with{Tags=skill.Tags}==skill);
        if(known>=0){Skills[known]=skill;GemSeen[skill.Name]=EffectiveLevel;return;}
        CopiedGems.Insert(0,skill);
        if(CopiedGems.Count>16)CopiedGems.RemoveAt(16);
    }
    public bool RememberLevel(LevelEvent? e){
        if(e==null || !Name.Equals(e.Character,StringComparison.OrdinalIgnoreCase) ||
           !(Class.Equals(e.Class,StringComparison.OrdinalIgnoreCase)||Ascendancy.Equals(e.Class,StringComparison.OrdinalIgnoreCase)) ||
           e.Level<=LastLogLevel || e.Level<Level || e.Level>100)return false;
        LastLogLevel=e.Level;
        return true;
    }
    public void Track(Gem skill){
        if(!skill.Valid)throw new ArgumentException("Invalid skill");
        int index=Skills.FindIndex(s=>s.Name.Equals(skill.Name,StringComparison.OrdinalIgnoreCase));
        if(index<0)Skills.Add(skill);else Skills[index]=skill;
        GemSeen[skill.Name]=EffectiveLevel;
        CopiedGems.RemoveAll(s=>s.Name.Equals(skill.Name,StringComparison.OrdinalIgnoreCase));
    }
    [JsonIgnore] public bool Estimated=>SheetDerived || SheetLevel!=EffectiveLevel || SheetAt==null ||
        LiveBuild.SlotsFor(this).Any(slot=>Sources.GetValueOrDefault(slot)==AutoGear.Drop);
}

public sealed record Gem(string Name,int Level=0,bool Support=false,string Requirements=""){
    // The tag line of a copied gem, such as "Spell, Projectile, Cold". Null when it was typed or copied by an older version.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Tags {get;init;}
    public bool Tagged(string tag)=>Tags!=null && Tags.Split(", ").Contains(tag,StringComparer.OrdinalIgnoreCase);
    static readonly Regex TagLine=new(@"^[A-Za-z]+(?: [A-Za-z]+)?(?:, [A-Za-z]+(?: [A-Za-z]+)?)*\z",RegexOptions.CultureInvariant);
    // Tags steer the local score only. Requests and saved decisions identify a gem without them.
    internal static object Identity(Gem g)=>new{g.Name,g.Level,g.Support,g.Requirements};
    [JsonIgnore] public bool Valid=>Name is {Length:>0 and <=64} && Regex.IsMatch(Name,@"^[\p{L}\p{M}0-9][\p{L}\p{M}0-9'’ .-]*\z") &&
        Level is >=0 and <=100 && Requirements is {Length:<=80} && Regex.IsMatch(Requirements,@"^[0-9a-zA-Z, :]*\z") && (Tags==null || Tags.Length<=160 && TagLine.IsMatch(Tags));
    [JsonIgnore] public string Label=>Name+(Level>0?" Lv "+Level:"")+(Support?" (support)":"")+(Requirements!=""?" ["+Requirements+"]":"");
    static readonly Regex Attribute=new(@"\b(?:(?<value>\d{1,3}) +(?<name>Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?)|(?<name>Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?) *: *(?<value>\d{1,3}))\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Each immutable Gem instance is parsed once. A record copy receives its own entry.
    sealed class Needs {
        public int Str,Dex,Int;
        public Needs(Gem gem){
            foreach(Match m in Attribute.Matches(gem.Requirements)){
                var n=int.Parse(m.Groups["value"].Value);
                switch(m.Groups["name"].Value[..3].ToUpperInvariant()){
                    case "STR":Str=Math.Max(Str,n);break;
                    case "DEX":Dex=Math.Max(Dex,n);break;
                    case "INT":Int=Math.Max(Int,n);break;
                }
            }
        }
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Gem,Needs> parsedNeeds=new();
    public int Required(string key){
        if(Requirements.Length==0)return 0;
        var n=parsedNeeds.GetValue(this,static g=>new(g));
        return key switch{"Str"=>n.Str,"Dex"=>n.Dex,"Int"=>n.Int,_=>0};
    }
    // "Spectre: Lost Soul" is kept without the colon. 1.23.4 and older versions refuse a whole record that has one in a gem name.
    public static string Plain(string name)=>name.Replace(": "," ");
    public static bool Same(string a,string b)=>Plain(a).Equals(Plain(b),StringComparison.OrdinalIgnoreCase);
    // Something offered for trade carries a note with its price.
    public static bool Offered(string raw)=>raw.Contains("\nNote:",StringComparison.Ordinal);
    // A copied gem may be in the bag or at a vendor. It can be suggested, never silently equipped.
    public static Gem? Read(string? raw){
        // Some places in the game copy a gem without its class line.
        if(raw!=null && raw.StartsWith("Rarity: Gem",StringComparison.Ordinal))raw="Item Class: Gems\n"+raw;
        if(raw==null || raw.Length>16384 || !raw.StartsWith("Item Class: ",StringComparison.Ordinal))return null;
        var lines=Reader.Usable(raw.ReplaceLineEndings("\n")).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(lines.Length<5 || lines[0] is not ("Item Class: Skill Gems" or "Item Class: Support Gems" or "Item Class: Spirit Gems" or "Item Class: Gems") ||
            lines[1]!="Rarity: Gem" || !lines[3].StartsWith("-----") || lines[2].StartsWith("Uncut ") ||
            lines.Skip(1).Any(l=>l.StartsWith("Item Class:")))return null;
        string? tags=TagLine.IsMatch(lines[4])?lines[4]:null;
        bool support=tags?.Split(", ").Contains("Support")==true || lines[0]=="Item Class: Support Gems" || lines[2].EndsWith(" Support");
        int level=0;
        var req=new List<string>();
        int block=0;bool requirements=false;
        foreach(string l in lines.Skip(4)){
            if(l.Length>400)return null;
            if(l.StartsWith("-----")){requirements=false;if(++block>2)break;continue;}
            var m=Regex.Match(l,@"^(?:Gem )?Level: (\d{1,2})(?:\s*\(.*\))?$");
            if(m.Success && block==0 && !requirements)level=int.Parse(m.Groups[1].Value);
            if(l.StartsWith("Requires:")||l.StartsWith("Requirements:")||l.StartsWith("Requires "))requirements=true;
            if(requirements)foreach(Match n in Attribute.Matches(l))req.Add(n.Value);

        }
        var gem=new Gem(Plain(lines[2]),level,support,string.Join(", ",req)){Tags=tags};
        return gem.Valid?gem:null;
    }
}

public sealed class LiveBuild {
    public static IEnumerable<string> SlotsFor(Profile p)=>Slots.All.Where(s=>Slots.Shared(s)||Slots.Set(s)==p.Set);
    public static readonly string[] Keys=[..Item.Attr,..Item.Res];
    public readonly Dictionary<string,Item> Worn=new();
    public readonly Dictionary<string,int> Bonus=new();
    public readonly int Inferred;
    public readonly string SkillBonuses;
    public readonly string Context;
    public static string Signature(Profile p)=>JsonSerializer.Serialize(new{
        p.MemoryId,p.Class,p.Ascendancy,p.Set,Plan=p.PlanPending?null:p.PlanKey,p.Act,p.Focus,p.PrimarySkill,phase=p.TargetBuild?.ResolveProgression(p),p.EffectiveLevel,p.Totals,p.Carried,p.Cap,p.SheetDerived,p.SheetLevel,p.SheetAt,Skills=p.Skills.Select(Gem.Identity),seen=p.Skills.Select(p.SeenNow),
        target=p.TargetBuild is {HasData:true} tb?tb.Digest():null,
        spare=Fit.Spare(p),
        gear=SlotsFor(p).Select(s=>new{raw=p.Gear.GetValueOrDefault(s),source=p.Sources.GetValueOrDefault(s),time=p.SeenAt.GetValueOrDefault(s)})});
    public LiveBuild(Profile p):this(p,false){}
    internal LiveBuild(Profile p,bool forDraft,bool anonymous=false,IReadOnlyList<Item>? items=null){
        var hands=new List<string>(2);
        foreach(var slot in SlotsFor(p)){
            if((forDraft?p.ReadSlot(slot):p.At(slot)) is not Item item)continue;
            Worn[slot]=item;
            string source=p.Sources.GetValueOrDefault(slot) switch {
                AutoGear.Drop=>Prompts.Inferred,AutoGear.Copy=>Prompts.Slot,_=>Prompts.Manual};
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)Inferred++;
            if(!Slots.Shared(slot)){
                string hand=slot.StartsWith("Main ")?"Main Hand":"Off Hand";
                hands.Add($"{hand}={item.Name} ({item.Kind}, {source})");
            }
        }
        foreach(var key in Keys){
            double sum=0;
            foreach(var item in Worn.Values)sum+=item[key];
            Bonus[key]=(int)sum;
        }
        SkillBonuses=string.Join(", ",Worn.Values.SelectMany(i=>i.Stats)
            .Where(k=>k.Key.EndsWith(" levels",StringComparison.Ordinal)).GroupBy(k=>k.Key)
            .Select(g=>$"+{g.Sum(k=>k.Value):0} to Level of all {g.Key[..^7]} Skills"));
        var intent=new BuildIntent(p);
        bool hasTarget=p.TargetBuild is {HasData:true};
        var b=new StringBuilder(hasTarget?1280:720);
        if(hasTarget)b.AppendLine(Prompts.English?"[CURRENT BUILD]":"[MEVCUT BUILD]");
        string act=string.IsNullOrWhiteSpace(p.Act)?Prompts.ActUnknown:p.Act;
        b.AppendLine((Prompts.English?"Character ":"Karakter ")+(anonymous?"":p.MemoryId.ToString("N")[..10]+" · ")+$"{(string.IsNullOrWhiteSpace(p.Class)?"Class ?":p.Class)} / {(string.IsNullOrWhiteSpace(p.Ascendancy)?"Ascendancy ?":p.Ascendancy)} · {(p.EffectiveLevel>0?"Level "+p.EffectiveLevel:"Level ?")} · {act} ({(Prompts.English?"profile":"profil")}) · Set {p.Set}");
        if(ClassGear.Of(p) is {} trained)b.AppendLine(trained.Context());
        b.AppendLine(p.PlanPending?Prompts.NoPlan:Prompts.GoalPriority(p.Plan,Prompts.Priority(intent.Goal),Prompts.Origin(p.Focus=="Auto")));
        if(p.SelectedSkill!="")b.AppendLine(Prompts.MainSkill+p.SelectedSkill+".");
        if(!p.PlanPending && intent.Conflict)b.AppendLine(Prompts.MainSkillConflictsWithThe);
        b.AppendLine(Prompts.TrackedSkills+(p.Skills.Any(g=>!g.Support)?string.Join(", ",p.Skills.Where(g=>!g.Support).Select(g=>g.Label)):Prompts.Unknown2)+".");
        b.AppendLine("Support: "+(p.Skills.Any(g=>g.Support)?string.Join(", ",p.Skills.Where(g=>g.Support).Select(g=>g.Label))+Prompts.LinksUnknown:Prompts.Unknown2)+".");
        if(hands.Count>0)b.AppendLine(string.Join(", ",hands));
        if(!Worn.ContainsKey("Main "+p.Set))b.AppendLine(Prompts.MainHandUnknown);
        if(!Worn.ContainsKey("Off "+p.Set))b.AppendLine(Prompts.OffHandUnknown);
        if(SkillBonuses!="")b.AppendLine(Prompts.English?$"Gear bonus{(Inferred>0?" (inferred)":"")}: {SkillBonuses} (do not add again).":$"Ekipman bonusu{(Inferred>0?" (tahmini)":"")}: {SkillBonuses} (tekrar ekleme).");
        var sheet=Profile.Fields.Where(p.Totals.ContainsKey).Select(k=>$"{ChatDraft.StatName(k)} {p.Totals[k]}"+(Item.Res.Contains(k)?"%":"")).ToArray();
        if(sheet.Length>0){
            string age=p.SheetAt is DateTimeOffset at?$"{at.UtcDateTime:dd.MM HH:mm} UTC, Level {p.SheetLevel}":Prompts.DateUnknown;
            b.AppendLine(Prompts.English?$"Recorded totals ({(p.Estimated?"estimated":"character sheet")}, {age}): {string.Join(", ",sheet)}.":$"Kayıtlı toplamlar ({(p.Estimated?Prompts.Inferred:"karakter ekranı")}, {age}): {string.Join(", ",sheet)}.");
        }
        if(Worn.Count>0 && Keys.Any(k=>!p.Totals.ContainsKey(k) && Bonus[k]!=0)){
            var flat=Keys.Where(k=>!p.Totals.ContainsKey(k) && Bonus[k]!=0).Select(k=>$"{ChatDraft.StatName(k)} {Bonus[k]:+0;-0;0}");
            b.AppendLine(Prompts.GearOnlyRecordedInferredNot(Worn.Count,Inferred)+string.Join(", ",flat)+".");
        }
        b.AppendLine(Prompts.ResistanceTargetMissingTotalsAre(p.Cap));
        b.AppendLine(Prompts.UseTheLatestExplicitPlayer);
        if(hasTarget){
            b.Append(p.TargetBuild!.FormatForContext(p,items));
            b.AppendLine(Prompts.DualBuildRule);
        }
        var progress=BuildProgress.Analyze(p).Context();
        if(progress!="")b.Append("[LOCAL] ").AppendLine(progress);
        Context=b.ToString();
    }
}
