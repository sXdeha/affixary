using System.Collections.Concurrent;
using System.Text.RegularExpressions;
namespace Lens;

// After 1.22.1. Which build a Unique is for. Most of its lines ask for something: Rage, Power Charges, enemies that bleed, a Bow, a block.
// The skills, the supports and the worn gear either give that or they do not. Passives are not recorded, so a missing source is told as
// missing from the record and never as impossible. Only a weapon that a recorded skill cannot be used with is certain.
public static class Fit {
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // One thing a line can ask for. Give is a line that brings it, Ask one that needs it. Give is looked at first.
    sealed record Thing(string Key,string Name,string Label,Regex Ask,Regex Give);
    static Thing New(string key,string name,string label,string ask,string give)=>new(key,name,label,new(ask,Any),new(give,Any));
    const string Never="(?!)";
    static readonly Thing[] Things=[
        ..new[]{"Power","Frenzy","Endurance"}.Select(n=>New(n.ToLowerInvariant(),n+" Charges",n+" Charge",$@"\b{n} Charges?\b|\bConsume a Charge\b|\bwhen you gain a Charge\b",$@"\b(?:gain|grants?) (?:\d+ |an? |additional )*{n} Charge|\bgain a random Charge\b")),
        New("rage","Rage","Rage",@"\bRage\b",@"\b(?:Gain|Regenerate) \d+ Rage\b"),
        New("infusion","Elemental Infusions","Infusion",@"\bInfusions?\b",Never),
        New("combo","Combo","Combo",@"\bCombo\b",Never),
        New("parry","Parry","Parry",@"\bParr(?:y|ied|ying)\b",@"\bapplies Parried\b"),
        New("block","Block","Block",@"\b(?:on|when you) Block\b|\bBlock a Hit\b|\bwhile Blocking\b|\bBlocking\b|\bBlocked\b|\bincreased Block chance\b|\bmaximum Block chance\b|\bChance to Block\b|\bBlock Chance equal\b",@"^\+\d+% (?:to Block chance|Chance to Block)\b"),
        New("poison","Poison","Poison",@"\bPoison",@"\bchance to Poison\b|\bAlways Poison|\binflict Poison\b|\bPoisons the Enemy\b"),
        New("bleeding","Bleeding","Bleeding",@"\bBleeding\b",@"\binflicts? Bleeding\b|\bchance to inflict Bleeding\b|\balways inflict Bleeding\b"),
        New("ignite","Ignite","Ignite",@"\bIgnit(?:e|es|ed)\b",@"\bContribut\w+ to .*\bIgnite\b|\balways Ignite\b|\bIgnite Enemies\b"),
        New("freeze","Freeze","Freeze",@"\bFreez\w*|\bFrozen\b",@"\bContribut\w+ to .*\bFreeze\b|^Freezes targets\b"),
        New("chill","Chill","Chill",@"\bChill(?:ed)?\b",@"\bContribut\w+ to .*\bChill\b"),
        New("shock","Shock","Shock",@"\bShock(?:ed|ing)?\b",@"\bContribut\w+ to .*\bShock\b"),
        New("leech","Leech","Leech",@"\bLeeching\b|\b(?:Life|Mana) Leech\b|\bfrom Leech\b",@"^(?:Leech(?:es)?|\d+% of .+) .*\d*%? ?.*\bas (?:Life|Mana)\b"),
        New("hazard","Hazards","Hazard",@"\bHazards?\b",Never),
        ..new[]{"Fire","Cold","Lightning","Chaos"}.Select(e=>New(e.ToLowerInvariant(),e+" Damage",e,
            $@"\bincreased {e} Damage\b|\b(?:Convert \d+% of|based on (?:your )?|\d+% of) {e} Damage\b|^{e} Damage (?:from Hits )?(?:also )?Contribut|\bPenetrat\w+ .*\b{e} Resistance|\bIgnore .*\b{e} Resistance",
            $@"\bAdds \d+ to \d+ {e} Damage\b|\bas (?:Extra )?{e}\b|\b(?:to|deals?) {e} Damage\b"))];
    static readonly (string Key,string Name,string Label,string[] Kinds,Regex Ask)[] Weapons=[..new[]{
        ("a Bow","Bow","Bow",@"\bBow (?:Attacks?|Skills?|Rain)\b|\bEquipped Quiver\b"),("a Crossbow","Crossbow","Crossbow",@"\bCrossbow\b"),("a Spear","Spear","Spear",@"\bSpear (?:Attacks?|Skills?)\b"),
        ("a Mace","Mace","Mace,Great mace",@"\bMace (?:Attacks?|Skills?)\b"),("a Sword","Sword","Sword,Great sword",@"\bSword (?:Attacks?|Skills?)\b"),("an Axe","Axe","Axe,Great axe",@"\bAxe (?:Attacks?|Skills?)\b"),
        ("a Dagger","Dagger","Dagger",@"\bDagger (?:Attacks?|Skills?)\b"),("a Quarterstaff","Quarterstaff","Quarterstaff",@"\bQuarterstaff (?:Attacks?|Skills?)\b"),
        ("empty hands","Unarmed","Unarmed",@"\bUnarmed\b|\bhand slots are empty\b")}.Select(x=>(x.Item2,x.Item1,x.Item2,x.Item3.Split(','),new Regex(x.Item4,Any)))];
    // Lines about what happens to the character, what it costs, or that only name a skill.
    static readonly Regex Aside=new(@"^(?:Lose|Take|Drop|Shocks you|Grants Skill|Grants effect|You (?:cannot|take|count)|Cannot|Moving|Allies|-)\b|\bImmune\b|\bon you\b|\bbe (?:Poisoned|Ignited|Chilled|Frozen|Shocked|inflicted)\b|\bwhile (?:you are )?(?:Poisoned|Ignited|Chilled|Frozen|Shocked|Bleeding)\b|\btaken\b|\bbeing boosted\b|\bdoes not Consume\b|\bHits against you\b|\bBlock Chance against\b.*\byou\b",Any),
        Life=new(@"\bon Low Life\b",Any);

    // Every pattern on every line of a Unique would be slow on a scan, and the lines are few.
    static readonly ConcurrentDictionary<string,(string[] Gives,string[] Asks,string Weapon)> read=new(StringComparer.Ordinal);
    static (string[] Gives,string[] Asks,string Weapon) Read(string line){
        if(read.Count>4000)read.Clear();
        return read.GetOrAdd(line,static l=>{
            string weapon=Weapons.FirstOrDefault(w=>w.Ask.IsMatch(l)).Key??"";
            if(Aside.IsMatch(l))return ([],[],l.StartsWith("Can",StringComparison.Ordinal)?weapon:"");
            // A line that goes on from the one before it says only half of it.
            if(l.Length==0 || char.IsLower(l[0]))return ([],[],"");
            var gives=Things.Where(t=>t.Give.IsMatch(l)).Select(t=>t.Key).ToArray();
            return (gives,[..Things.Where(t=>!gives.Contains(t.Key) && t.Ask.IsMatch(l)).Select(t=>t.Key)],weapon);
        });
    }
    public static string[] Asks(string line)=>Read(line) is var x && x.Weapon!=""?[x.Weapon,..x.Asks]:x.Asks;
    public static string[] Gives(string line)=>Read(line).Gives;
    static Thing Of(string key)=>Array.Find(Things,t=>t.Key==key)!;

    static readonly Regex Dealt=new(@"^(Fire|Cold|Lightning|Chaos|Elemental) Damage: \d",Any|RegexOptions.Multiline);
    static readonly Dictionary<string,string> From=new(){["ignite"]="fire",["freeze"]="cold",["chill"]="cold",["shock"]="lightning"};
    // What the character has after or before a swap, with the names of what gives it.
    sealed class Stock {
        readonly Dictionary<string,List<string>> have=new(StringComparer.Ordinal);
        internal readonly Dictionary<string,List<string>> Users=new(StringComparer.Ordinal);
        internal readonly string[] Hands;
        // False when a gem is not in the game data. It could give anything.
        internal readonly bool Known;
        internal readonly bool Attacks;
        internal Stock(Profile p,Rules.World w){
            var skills=SkillUse.Recorded(p,[..w.Gear.Select(x=>x.Item)]);
            Known=skills!=null && p.Skills.All(g=>GameLines.Kinds(g.Name)!=null);
            Attacks=!p.Casting || skills?.Any(s=>s.Kinds.Contains("attack"))==true;
            Hands=[..new[]{"Main "+p.Set,"Off "+p.Set}.Select(s=>w.At(s)?.Kind).OfType<string>()];
            foreach(var (name,kinds) in skills??[]){
                foreach(string key in GameLines.Gives(name).Concat(kinds.Where(k=>k is "fire" or "cold" or "lightning" or "chaos")))Add(have,key,name);
                foreach(string key in GameLines.Uses(name))Add(Users,key,name);
            }
            foreach(var (_,i) in w.Gear){
                if(i.Unidentified)continue;
                foreach(string line in i.Lines.Distinct()){
                    foreach(string key in Read(line).Gives)Add(have,key,i.Name);
                    foreach(string key in Read(line).Asks)Add(Users,key,i.Name);
                }
                foreach(Match m in Dealt.Matches(i.Raw))foreach(string key in m.Groups[1].Value.Equals("Elemental",StringComparison.OrdinalIgnoreCase)?["fire","cold","lightning"]:new[]{m.Groups[1].Value.ToLowerInvariant()})Add(have,key,i.Name);
                if(i.Kind is "Shield" or "Buckler" || i["Block %"]>0)Add(have,"block",i.Name);
            }
            foreach(var (what,element) in From)foreach(string name in have.GetValueOrDefault(element)??[])Add(have,what,name);
        }
        static void Add(Dictionary<string,List<string>> to,string key,string name){
            if(!to.TryGetValue(key,out var list))to[key]=list=[];
            if(!list.Contains(name))list.Add(name);
        }
        internal string[] Sources(string key)=>have.TryGetValue(key,out var list)?[..list]:[];
        internal bool Holds(string weapon)=>weapon=="Unarmed"?Hands.Length==0:Array.Find(Weapons,w=>w.Key==weapon).Kinds.Any(Hands.Contains);
    }
    static string Join(IEnumerable<string> names)=>string.Join(" and ",names.Take(2));
    static bool Loose(string[] asks)=>asks is ["power","frenzy","endurance"];
    // True and false when it is known, null when the record cannot tell.
    static bool? Works(string line,Stock s,out string missing){
        missing="";var (_,asks,weapon)=Read(line);
        if(weapon!="" && !s.Holds(weapon)){missing=Array.Find(Weapons,w=>w.Key==weapon).Name;return false;}
        if(asks.Length==0)return weapon==""?null:true;
        // "Consume a Charge" and "Ignite, Shock and Chill" are content with any of them. Everything else has to be there.
        var open=asks.Where(k=>s.Sources(k).Length==0).ToArray();
        if(open.Length==0 || (Loose(asks) || asks.All(From.ContainsKey)) && open.Length<asks.Length)return true;
        if(!s.Known)return null;
        missing=Loose(asks)?"Charges":Join(open.Select(k=>Of(k).Name));
        return false;
    }

    internal const string Mark="Build fit ";
    // What the lines of a Unique ask for and whether this character has it. Told while the item is worn, so it is true in both directions.
    public static string Context(Profile p,Item item,string slot,bool back=false){
        if(p.ReadSlot(slot) is not {} worn || item.Rarity!="Unique" && worn.Rarity!="Unique" || Rules.Worlds(p,item,slot) is not var (before,after))return "";
        string Side(Item i,Item other,Stock s){
            var facts=new List<string>();var said=new HashSet<string>(StringComparer.Ordinal);int good=0,bad=0;
            foreach(string line in i.Lines.Distinct().Except(other.Lines)){
                // The line about the skills tells this one already.
                if(SkillUse.Idle(p,line)){bad++;continue;}
                var (gives,asks,weapon)=Read(line);
                bool? works=Works(line,s,out string missing);
                if(works==false){
                    bad++;
                    if(said.Add("-"+missing))facts.Add(weapon!="" && !s.Holds(weapon)?$"\"{line}\" does nothing without {missing}":$"\"{line}\" needs {missing}, which no recorded skill or worn item gives, so it does nothing unless a passive gives it");
                }else if(works==true){
                    good++;
                    string[] by=[..asks.SelectMany(s.Sources).Where(n=>n!=i.Name).Distinct()];
                    if(by.Length>0 && said.Add("+"+string.Join(",",asks))){
                        string what=Join(asks.Where(k=>s.Sources(k).Any(n=>n!=i.Name)).Select(k=>Of(k).Name));
                        facts.Add($"\"{line}\" works, "+(by is [var only] && only==what?"the recorded skill "+only+" gives it":$"{what} from {Join(by)}"));
                    }
                }
                // A Charge does nothing until something spends or counts it. Rage raises the damage of Attacks alone.
                foreach(string key in gives.Where(k=>k is "power" or "frenzy" or "endurance" or "rage")){
                    string name=Of(key).Name;string[] by=[..(s.Users.GetValueOrDefault(key)??[]).Where(n=>n!=i.Name)];
                    if(!said.Add("="+key))continue;
                    if(by.Length>0)facts.Add($"\"{line}\" feeds {Join(by)}");
                    else if(s.Known && !(s.Users.GetValueOrDefault(key)??[]).Contains(i.Name) && gives.Length==1)
                        facts.Add(key=="rage"?s.Attacks?$"\"{line}\": Rage raises the damage of Attacks":$"\"{line}\": Rage raises only the damage of Attacks, and no recorded skill is one":$"\"{line}\": no recorded skill or worn item spends or counts {name}, so they do nothing unless a passive uses them");
                }
            }
            if(facts.Count==0)return "";
            return $" With the {(ReferenceEquals(i,item)!=back?"Candidate":"Equipped item")}: {string.Join("; ",facts.Take(5))}."+(good+bad>1?$" Of its {good+bad} lines that need something, {good} {(good==1?"has":"have")} it here.":"");
        }
        string text=Side(item,worn,new(p,after))+Side(worn,item,new(p,before));
        return text==""?"":Mark+slot+"."+text;
    }
    // The first line of a Unique that asks for something nothing recorded gives.
    public static (string Line,string Missing)? Missing(Profile p,Item item,string slot){
        if(item.Rarity!="Unique" || p.ReadSlot(slot) is not {Unidentified:false} worn || Rules.Worlds(p,item,slot) is not var (_,after))return null;
        var s=new Stock(p,after);
        foreach(string line in item.Lines.Distinct().Except(worn.Lines))if(Works(line,s,out string missing)==false)return (line,missing);
        return null;
    }
    // Lines that do nothing here. They are the last thing a card names.
    internal static bool Idle(Profile p,Item item,string slot,string line)=>SkillUse.Idle(p,line) ||
        Asks(line).Length>0 && Rules.Worlds(p,item,slot) is var (_,after) && Works(line,new(p,after),out _)==false;

    // The build another player would use a Unique for, when this character does not have it: "Minion", "Rage", "Bow". Null when its lines ask
    // for nothing, for too many things, or for what is here already.
    public static string? Elsewhere(Profile p,Item item,string slot){
        if(item.Rarity!="Unique" || item.Unidentified || Rules.Worlds(p,item,slot) is not var (_,after))return null;
        var s=new Stock(p,after);
        if(!s.Known)return null;
        var wants=new Dictionary<string,int>(StringComparer.Ordinal);int here=0;
        foreach(string line in item.Lines.Distinct()){
            string? label=SkillUse.Needs(line) is {Length:>0} needs && SkillUse.Idle(p,line)?SkillUse.Kind(needs):
                Works(line,s,out _)==false?Read(line) is var x && x.Weapon!="" && !s.Holds(x.Weapon)?x.Weapon:Loose(x.Asks)?"Charge":Of(x.Asks.First(k=>s.Sources(k).Length==0)).Label:
                Life.IsMatch(line) && !Aside.IsMatch(line)?"Low Life":null;
            if(label!=null)wants[label]=wants.GetValueOrDefault(label)+1;
            else if(Works(line,s,out _)==true)here++;
        }
        var top=wants.OrderByDescending(x=>x.Value).Take(2).ToArray();
        return top.Length==0 || top[0].Value<=here || top.Length==2 && top[0].Value==top[1].Value?null:top[0].Key;
    }

    // Recorded skills that work with the weapon of today and not with the one after the swap. The other weapon set counts as well.
    public static (string Skill,string[] Weapons)[] Stops(Profile p,Item item,string slot){
        if(Slots.Shared(slot) || Slots.Set(slot)!=p.Set || Rules.Worlds(p,item,slot) is not var (before,after))return [];
        return Stops(p,new Stock(p,before).Hands,new Stock(p,after).Hands);
    }
    // The same for finds that are worn together. gone are the slots that become empty.
    public static (string Skill,string[] Weapons)[] Stops(Profile p,Dictionary<string,Item> next,ICollection<string> gone){
        string[] hands=["Main "+p.Set,"Off "+p.Set];
        string? Now(string s)=>p.Sources.GetValueOrDefault(s)==AutoGear.Drop?null:p.ReadSlot(s)?.Kind;
        return hands.Any(next.ContainsKey)?Stops(p,[..hands.Select(Now).OfType<string>()],[..hands.Select(s=>next.GetValueOrDefault(s)?.Kind??(gone.Contains(s)?null:Now(s))).OfType<string>()]):[];
    }
    // What the other weapon set holds. A verdict rests on it, so every key that says whether a verdict is still true has it as well.
    internal static string[] Spare(Profile p){
        string other=p.Set=="I"?"II":"I";
        return [..new[]{"Main "+other,"Off "+other}.Where(s=>p.Sources.GetValueOrDefault(s)!=AutoGear.Drop).Select(s=>p.ReadSlot(s)?.Kind).OfType<string>()];
    }
    static (string Skill,string[] Weapons)[] Stops(Profile p,string[] now,string[] then){
        string[] spare=Spare(p);
        return [..p.Skills.Where(g=>!g.Support).Select(g=>(g.Name,Of:GameLines.Weapons(g.Name))).Where(x=>x.Of.Length>0 && x.Of.Any(now.Contains) && !x.Of.Any(then.Contains) && !x.Of.Any(spare.Contains)).DistinctBy(x=>x.Name)];
    }
}
