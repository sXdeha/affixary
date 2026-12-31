using System.Globalization;
namespace Lens;

// 1.15.0. What a class brings along. Attributes come from the game data, the weapon is the one the class is built around.
// The plan of the player always outranks this.
public sealed record ClassGear(string Class,string[] Attributes,string[] Weapons,string[] Ascendancies) {
    static readonly ClassGear[] All=[
        new("Warrior",["Str"],["Mace","Great mace"],["Titan","Warbringer","Smith of Kitava"]),
        new("Ranger",["Dex"],["Bow"],["Deadeye","Pathfinder"]),
        new("Huntress",["Dex"],["Spear"],["Amazon","Spirit Walker","Ritualist"]),
        new("Sorceress",["Int"],["Staff","Wand"],["Stormweaver","Chronomancer","Disciple of Varashta"]),
        new("Witch",["Int"],["Wand","Sceptre"],["Infernalist","Blood Mage","Lich","Abyssal Lich"]),
        new("Mercenary",["Str","Dex"],["Crossbow"],["Tactician","Witchhunter","Gemling Legionnaire"]),
        new("Duelist",["Str","Dex"],["Sword","Great sword"],["Master at Arms","Knight"]),
        new("Monk",["Dex","Int"],["Quarterstaff"],["Martial Artist","Invoker","Acolyte of Chayula"]),
        new("Shadow",["Dex","Int"],["Dagger","Trap"],["Assassin","Infiltrator"]),
        new("Druid",["Str","Int"],["Talisman","Staff"],["Oracle","Shaman"])];
    public static ClassGear? Of(Profile p)=>Array.Find(All,c=>c.Class.Equals(p.Class.Trim(),StringComparison.OrdinalIgnoreCase))??
        Array.Find(All,c=>c.Ascendancies.Contains(p.Ascendancy.Trim(),StringComparer.OrdinalIgnoreCase));
    // Each attribute has the defence that its bases carry.
    static string Defence(string attribute)=>attribute switch{"Str"=>"Armour","Dex"=>"Evasion",_=>"ES"};
    public string[] Defences=>Attributes.Select(Defence).ToArray();
    public bool Suits(string stat)=>Defences.Contains(stat);
    // One line for the request.
    internal string Context(){
        string and=Prompts.English?" and ":" ve ";
        return string.Join(and,Attributes.Select(ChatDraft.StatName))+(Prompts.English?" class. Fitting bases: ":" sınıfı. Uyan base'ler: ")+
            string.Join(and,Defences.Select(ChatDraft.StatName))+(Prompts.English?". Usual weapon: ":". Alışılmış silah: ")+string.Join("/",Weapons)+
            (Prompts.English?". The player's plan outranks this.":". Oyuncunun planı önce gelir.");
    }
}

// 1.18.3. Some uniques take away what an Attribute gives by itself, two Mana per Intelligence and two Life per Strength.
// The line has no number, so the card and the request used to leave it out. Dexterity is not counted, the sources disagree on its Accuracy.
public static class Inherent {
    static readonly System.Text.RegularExpressions.Regex line=new(@"^Gain no inherent bonus(?:es)? from (Strength|Dexterity|Intelligence)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    const int Each=2;
    internal static string Of(string text)=>line.Match(text.Trim()) is {Success:true} m?m.Groups[1].Value[..3]:"";
    static bool Takes(Item? i,string key)=>i is {Unidentified:false} && i.Unknown.Any(l=>Of(l).Equals(key,StringComparison.OrdinalIgnoreCase));
    // What the swap changes because of such a line. Nothing when the Attribute is not known or another item already takes the bonus away.
    public static IEnumerable<(string Key,string From,int Delta)> Changes(Profile p,Item item,string slot){
        if(item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn)yield break;
        foreach(var (key,gives) in new[]{("Int","Mana"),("Str","Life")}){
            bool next=Takes(item,key),now=Takes(worn,key);
            if(next==now || !p.Totals.TryGetValue(key,out int total) || Rules.InUse(p).Any(s=>s!=slot && Takes(p.ReadSlot(s),key)))continue;
            // The bonus that ends is the one of today, the one that returns is counted with the new item.
            int delta=next?-Each*total:Each*(int)(total+item[key]-worn[key]);
            if(delta!=0)yield return (gives,ChatDraft.StatName(key),delta);
        }
    }
    internal static string Context(Profile p,Item item,string slot)=>string.Join(" ",Changes(p,item,slot).Select(x=>
        $"Inherent bonus {slot}: {(x.Delta<0?"ends":"returns")}, {x.From} gives {Each} {x.Key} per point, so {x.Key} {x.Delta.ToString("+0;-0",CultureInfo.InvariantCulture)}."));
}

// 1.15.0. What Spirit is good for. The reservations come from the game data of the same patch as ModTiers.txt.
public static class SpiritSense {
    static readonly Dictionary<string,int> cost=new(StringComparer.OrdinalIgnoreCase);
    static SpiritSense(){
        void Put(int spirit,string names){foreach(string n in names.Split('|'))cost[n]=spirit;}
        Put(30,"Alchemist's Boon|Arcane Parry|Arctic Armour|Attrition|Barkskin|Barrier Invocation|Berserk|Briarpatch|Cast on Minion Death|Charge Regulation|Combat Frenzy|Convalescence|Defiance Banner|Dread Banner|Explosive Transmutation|Ghost Dance|Herald of Ash|Herald of Blood|Herald of Ice|Herald of Plague|Herald of Thunder|Iron Ward|Jagged Edge|Leylines|Lingering Illusion|Magma Barrier|Mana Remnants|Overwhelming Presence|Plague Bearer|Raging Spirits|Ravenous Swarm|Reaper's Invocation|Remnants of Kalguur|Savage Fury|Scavenged Plating|Scrap Collector|Seething Metal|Shard Scavenger|Siphon Elements|Spirits of Solerai|Time of Need|Trail of Caltrops|Verisium Manifestations|War Banner|Wind Dancer|Withering Presence");
        Put(60,"Blink|Cast on Freeze|Cast on Ignite|Cast on Melee Kill|Cast on Melee Stun|Cast on Shock|Cloak of Darkness|Elemental Conflux|Elemental Invocation|Feral Invocation|Grim Bargain|Hydra Familiar|Projected Mirage|Sacrifice|Wolf Pack");
        Put(100,"Archmage|Cast on Critical|Cast on Death|Cast on Dodge|Cast on Elemental Ailment|Cast when Damage Taken|Cast when Stunned|Cast while Channelling|Dead Ringer|Eternal Rage|Rhoa Mount|Summon Companion|Trinity");
    }
    public const int Buff=30;
    // Zero when the skill holds no Spirit or its reservation is not known.
    public static int Cost(string gem)=>cost.GetValueOrDefault(gem.Trim());
    static Gem[] Held(Profile p)=>p.Skills.Where(g=>!g.Support && Cost(g.Name)>0).ToArray();
    // Support gems can raise it, so this is the least that is reserved.
    public static int Reserved(Profile p)=>Held(p).Sum(g=>Cost(g.Name));
    // A recorded gem may be out of use. When all of them together need more than the character can have, not all of them are active.
    // Without a sheet the most is what the campaign gives and what is worn. A passive can add to it, then the card only says less.
    const int Campaign=100;
    internal static bool Active(Profile p)=>Reserved(p)<=(p.Totals.TryGetValue("Spirit",out int total)?total:
        Campaign+Rules.InUse(p).Where(s=>p.Sources.GetValueOrDefault(s)!=AutoGear.Drop).Sum(s=>p.ReadSlot(s)?["Spirit"]??0));
    // The recorded gems that hold Spirit, when all of them can be on.
    internal static string[] On(Profile p)=>Active(p)?[..Held(p).Select(g=>g.Name).Distinct()]:[];
    internal static double Change(Profile p,Item item,string slot)=>item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop?0:
        // "You have no Spirit" takes more than the item shows.
        Rules.Spirit(p,item,slot)??item["Spirit"]-worn["Spirit"]-(HandSwap.Falls(p,item,slot)?["Spirit"]??0);
    public static bool Rises(Profile p,Item item,string slot)=>Change(p,item,slot)>0;
    static string List(IReadOnlyList<string> names,bool en)=>names.Count<2?string.Concat(names):string.Join(", ",names.Take(names.Count-1))+(en?" and ":" ve ")+names[^1];
    // The line on the card. Empty when Spirit does not change enough to matter.
    public static string Note(Profile p,Item? item,string slot){
        if(item==null)return "";
        int change=(int)Change(p,item,slot);bool en=Words.English;
        if(change>=Buff){
            if(!p.Estimated && p.Totals.TryGetValue("Spirit",out int none) && none==0 && Held(p).Where(g=>Cost(g.Name)<=change).Select(g=>g.Name).FirstOrDefault() is string again)
                return en?$"+{change} Spirit, {again} can be on again.":$"+{change} Spirit, {again} yeniden açılabilir.";
            var ready=p.CopiedGems.Where(g=>!g.Support && Cost(g.Name) is >0 and var c && c<=change && !p.Skills.Any(s=>s.Name.Equals(g.Name,StringComparison.OrdinalIgnoreCase))).Select(g=>g.Name).FirstOrDefault();
            if(ready!=null)return en?$"+{change} Spirit makes room for {ready} ({Cost(ready)} Spirit).":$"+{change} Spirit, {ready} için yer açar ({Cost(ready)} Spirit).";
            int buffs=change/Buff,large=change>=100?100:60;
            return en?$"+{change} Spirit only helps if you add a buff: {buffs} at {Buff}{(change>=60?$", or one at {large}":"")}.":
                $"+{change} Spirit ancak yeni bir buff açarsan işe yarar: {Buff}'luk {buffs} buff{(change>=60?$" ya da {large}{(large==60?"'lık":"'lük")} bir gem":"")}.";
        }
        if(change>-Buff)return "";
        var held=Held(p).Select(g=>g.Name).ToArray();int used=Reserved(p);
        // With a confirmed sheet the card says what is left, and whether the tracked skills still fit into it.
        bool sure=!p.Estimated && p.Totals.TryGetValue("Spirit",out _);int left=sure?p.Totals["Spirit"]+change:0;
        if(sure && left<0)sure=false;
        string lost=en?sure?$"You lose {-change} Spirit and keep {left}.":$"You lose {-change} Spirit.":sure?$"{-change} Spirit gidiyor, {left} kalıyor.":$"{-change} Spirit gidiyor.";
        if(held.Length==0 || !Active(p))return lost+(en?" An active buff may turn off.":" Açık bir buff kapanabilir.");
        string names=held.Length<4?List(held,en):en?$"Your {held.Length} tracked skills":$"Kayıtlı {held.Length} skill";
        return lost+" "+(en?$"{names} reserve{(held.Length==1?"s":"")} {used}.":$"{names} {used} Spirit tutuyor.")+
            (sure && left<used?en?held.Length==1?" It turns off.":" One of them turns off.":held.Length==1?" Bu buff kapanır.":" Biri kapanır.":"");
    }
    // Whether the card should say it: not when every recorded buff stays on, the number alone tells that, and not when it is the obstacle itself.
    public static bool Worth(Profile p,Item item,string slot){
        if(Rules.Final(p,item,slot)!="" && Rules.EndsSpirit(item))return false;
        int change=(int)Change(p,item,slot);
        return change>0 || !(On(p).Length>0 && !p.Estimated && p.Totals.TryGetValue("Spirit",out int total) && total+change>=Reserved(p));
    }
    // The same knowledge as one calculated line of the request.
    public static string Context(Profile p,Item item,string slot){
        return Line(p,(int)Change(p,item,slot),!p.Estimated && p.Totals.TryGetValue("Spirit",out int total)?total:null,slot);
    }
    // The same swap seen from the item that would come back, with the Spirit that is known now.
    internal static string Back(Profile p,Item item,string slot){
        int change=(int)Change(p,item,slot);
        return Prompts.InEnglish(()=>Line(p,-change,!p.Estimated && p.Totals.TryGetValue("Spirit",out int total)?total+change:null,slot));
    }
    static string Line(Profile p,int change,int? known,string slot){
        if(change==0)return "";
        bool en=Prompts.English;int used=Reserved(p);bool active=used>0 && Active(p);
        // Which side of the swap leaves a recorded buff without its Spirit.
        bool ends=active && known is int now && used<=now && used>now+change,returns=used>0 && known is int low && used>low && used<=low+change && (active || low==0);
        // Without any Spirit no recorded buff is on. What comes back is for them first.
        bool some=!returns && used>0 && known==0 && Held(p).Any(g=>Cost(g.Name)<=change);
        var b=new System.Text.StringBuilder("Spirit "+slot+": "+change.ToString("+0;-0",CultureInfo.InvariantCulture));
        if(known is int total)b.Append(CultureInfo.InvariantCulture,$" ({total} -> {total+change})");
        b.Append(en?". Spirit keeps permanent buffs and minions active, most buffs reserve 30, some 60 or 100.":". Spirit kalıcı buff'ları ve minion'ları açık tutar, çoğu buff 30, bazıları 60 veya 100 ister.");
        if(change>=Buff && !returns && !some)b.Append(en?$" Room for {change/Buff} more buff{(change/Buff==1?"":"s")} at 30, but only if further buff gems are added. Spirit that nothing reserves usually gives no benefit.":$" 30'luk {change/Buff} buff'a daha yer açılır, ama yalnız yeni buff gem'i eklenirse. Hiçbir şeyin tutmadığı Spirit genelde fayda sağlamaz.");
        if(used>0)b.Append(!active && !returns?en?" Recorded skills that hold Spirit, not all of them can be active: ":" Spirit tutan kayıtlı skill'ler, hepsi aynı anda açık olamaz: ":
            en?$" Tracked skills reserve at least {used}: ":$" Kayıtlı skill'ler en az {used} tutuyor: ").Append(string.Join(", ",Held(p).Select(g=>g.Name))).Append('.');
        // How much a minion holds depends on their number, which is not recorded. The Spirit that goes may be theirs.
        bool minion=p.Skills.Any(g=>!g.Support && Cost(g.Name)==0 && (g.Name.StartsWith("Skeletal ",StringComparison.OrdinalIgnoreCase) || g.Tagged("Minion") || g.Tagged("Persistent")));
        if(ends)b.Append(en?" There is not enough left for all of them, so at least one turns off.":" Kalan hepsine yetmez, en az biri kapanır.");
        else if(some)b.Append(en?" At least one of them can be on with it.":" Bununla en az biri açılabilir.");
        else if(returns)b.Append(en?" They need this Spirit, without it at least one of them is off.":" Bu Spirit'e ihtiyaçları var, olmazsa en az biri kapalı kalır.");
        else if(active && known is int rest && change<0 && used<=rest+change)b.Append(en?" What is left is enough for all of them."+(minion?"":" None of them reserves the Spirit that is lost, and Spirit that nothing reserves usually gives no benefit."):
            " Kalan hepsine yeter."+(minion?"":" Giden Spirit'i hiçbiri tutmuyor, hiçbir şeyin tutmadığı Spirit de genelde bir şey kazandırmaz."));
        return b.ToString();
    }
}

// 1.15.1. A weapon held with both hands also takes the other item off. Its Resistances and attributes leave with it.
// A Unique can do the same to another slot, "Can't use Body Armour". Both are one kind of swap.
public static class HandSwap {
    internal static bool Together(string main,string off)=>(main=="Bow")==(off=="Quiver") && !Slots.BothHands(main);
    // Two wands or two sceptres cannot be held. The hand beside the first one is no place for a second.
    internal static bool Twice(string kind,string? beside)=>kind is "Wand" or "Sceptre" && beside==kind;
    internal static bool Twice(Profile p,Item item,string slot)=>p.Partner(slot) is string beside && Twice(item.Kind,p.ReadSlot(beside)?.Kind);
    // What is in a hand is known by its class, also when its modifiers are not identified yet.
    static bool Held(Profile p,string slot)=>p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop && p.ReadSlot(slot)!=null;
    // The character already holds such a weapon in one hand, which only a passive allows.
    static bool OneHanded(Profile p,string kind)=>kind.StartsWith("Great ",StringComparison.Ordinal) && Rules.Wields(p) || kind.StartsWith("Great ",StringComparison.Ordinal) &&
        p.ReadSlot("Main "+p.Set) is Item main && main.Kind.StartsWith("Great ",StringComparison.Ordinal) && Held(p,"Off "+p.Set);
    // The recorded item of the other hand that comes off, or null.
    public static Item? Falls(Profile p,Item next,string slot)=>Rules.Closes(next,slot) is {Length:>0} closed?
        // A slot that is closed already holds only an old record.
        Held(p,closed) && Rules.ClosedBy(p,closed)==null && Rules.Closes(p.ReadSlot(slot),slot)!=closed?p.ReadSlot(closed):null:
        slot.StartsWith("Main",StringComparison.Ordinal) && p.Partner(slot) is string partner &&
        Held(p,partner) && p.ReadSlot(partner) is Item other && !Together(next.Kind,other.Kind) && !OneHanded(p,next.Kind) &&
        // A record that does not even fit the weapon worn now is left over from an older one. A great weapon in one hand does fit.
        (p.ReadSlot(slot) is not Item now || Together(now.Kind,other.Kind) || OneHanded(p,now.Kind) && other.Kind!="Quiver")?other:null;
    // The slot of the item that comes off.
    internal static string Freed(Profile p,Item next,string slot)=>Rules.Closes(next,slot) is {Length:>0} closed?closed:p.Partner(slot)??"";
    static bool Closes(Item next,string slot)=>Rules.Closes(next,slot)!="";
    // The values both hands give now, without the damage of a second weapon.
    public static Item? Both(Item? worn,Item? other){
        if(worn==null || other is not {Unidentified:false})return worn;
        var both=worn.Copy();
        foreach(var (key,value) in other.Stats)if(!other.Weapon || !ChatDraft.Folded(key) && key!="Base crit")both.Add(key,value);
        return both;
    }
    internal static string Taken(Profile p,Item next,string slot)=>Rules.ClosedBy(p,slot) is Item owner?Words.SlotIsClosed(owner.Name,slot,next.Name):slot.StartsWith("Off",StringComparison.Ordinal) && p.Partner(slot) is string hand &&
        Held(p,hand) && p.ReadSlot(hand) is Item main && !Together(main.Kind,next.Kind) && !OneHanded(p,main.Kind)?Busy(main,next):"";
    // A bow holds both hands. A dagger does not, only a quiver cannot be worn beside it.
    internal static string Busy(Item main,Item next)=>next.Kind=="Quiver"?Words.QuiverNeedsBow(next.Name):Words.HandIsTaken(main.Name,next.Name);
    // What speaks against the swap once both hands are counted. Empty when nothing known does.
    public static string Guard(Profile p,Item next,string slot){
        if(Taken(p,next,slot) is {Length:>0} taken)return taken;
        if(Falls(p,next,slot) is not Item other || p.ReadSlot(slot)==null)return "";
        var halts=Halt.Told(Halt.Swap(p,next,slot));
        string why=halts.Count>0?Words.Halted(halts,p.SheetLevel<p.EffectiveLevel?p.SheetLevel:0):"";
        if(why=="")why=ResistanceRisk.Hole(p,next,slot);
        return why==""?"":Words.Falls(p,next,slot,other.Name)+" "+why;
    }
    // One calculated line of the request.
    internal static string Context(Profile p,Item next,string slot){
        if(Falls(p,next,slot) is not Item other)return "";
        string lost=string.Join(", ",other.Stats.Where(x=>x.Value>0).Select(x=>ChatDraft.StatName(x.Key)+" -"+x.Value.ToString("0.##",CultureInfo.InvariantCulture)));
        return (Closes(next,slot)?$"Closed slot: with it in {slot} nothing can be used in {Freed(p,next,slot)}, so {other.Name} stops counting":$"Both hands: wearing it in {slot} also takes off {other.Name}")+(lost==""?".":$" ({lost}).");
    }
    // The swapped question: the weapon for both hands is worn, and what it took off comes back together with the other weapon.
    internal static string Back(Profile p,Item next,string slot){
        if(Falls(p,next,slot) is not Item other || p.ReadSlot(slot) is not Item worn)return "";
        string gained=string.Join(", ",other.Stats.Where(x=>x.Value>0 && !(other.Weapon && ChatDraft.Folded(x.Key))).Select(x=>ChatDraft.StatName(x.Key)+" +"+x.Value.ToString("0.##",CultureInfo.InvariantCulture)));
        string text=(Closes(next,slot)?$"Closed slot: with {next.Name} nothing can be used in {Freed(p,next,slot)}.":$"Both hands: {next.Name} holds both hands.")+$" Wearing {worn.Name} instead also brings back {other.Name} in {Freed(p,next,slot)}"+(gained==""?".":$" ({gained}).");
        var rows=Endurance.For(p,next,slot);
        string Number(double hit)=>(Math.Round(hit/10)*10).ToString("0",CultureInfo.InvariantCulture);
        return rows.Length==0?text:text+"\nLargest single hit survived with both, estimated from Life, Energy Shield and Resistances: "+string.Join(", ",rows.Select(r=>$"{r.Name} {Number(r.After)} -> {Number(r.Before)}"))+".";
    }
    // Takes the item of the other hand out of a copy of the character, with everything it gave.
    internal static void Release(Profile twin,string partner,Item other,(double Life,double Shield)? pool,bool counted=false){
        // The record of a closed slot has already left the totals, see Profile.Record.
        if(counted){twin.Gear.Remove(partner);twin.Sources.Remove(partner);twin.SeenAt.Remove(partner);return;}
        var ratings=Defence.Carry(twin,null,other);
        twin.Gear.Remove(partner);twin.Sources.Remove(partner);twin.SeenAt.Remove(partner);twin.Changes.Clear();
        var unclear=SheetEffect.Unclear(other);
        foreach(string key in twin.Totals.Keys.ToArray())
            if(!other.Unidentified && !unclear.Contains(key))twin.Totals[key]-=(int)other[key];else twin.Totals.Remove(key);
        twin.Carried.Clear();
        if(pool is {} then){twin.Carried["Life"]=(int)Math.Round(then.Life);twin.Carried["ES"]=(int)Math.Round(then.Shield);}
        foreach(var (key,value) in ratings)twin.Carried[key]=value;
    }
}

// 1.15.1. Two items of one kind, compared line by line. It holds only when every line of both was read, so nothing is guessed.
public static class Dominance {
    // 1 when no line is lower and one is higher, -1 when no line is higher, 0 when each has its own advantage or a line is unclear.
    // The same values count as -1, because the swap would change nothing.
    public static int Of(Item? next,Item? worn){
        if(!Clear(next) || !Clear(worn) || next!.Kind!=worn!.Kind || !Alike(next,worn) || !Level(next,worn))return 0;
        bool higher=false,lower=false;
        foreach(string key in next.Stats.Keys.Union(worn.Stats.Keys)){
            higher|=next[key]>worn[key];lower|=next[key]<worn[key];
        }
        // An open socket can still be filled.
        if(!higher)return next.Sockets<=worn.Sockets?-1:0;
        return !lower && next.Sockets>=worn.Sockets?1:0;
    }
    // Better in the lines alone is not enough. What it has more of must also count for this build.
    public static bool Wins(Profile p,Item next,string slot)=>next.Rarity!="Unique" && Of(next,p.ReadSlot(slot))>0 &&
        Compare.All(p,next).FirstOrDefault(r=>r.Slot==slot) is {Gap:>.01};
    public static bool Same(Item next,Item worn)=>Of(next,worn)==-1 && Of(worn,next)==-1;
    static bool Clear(Item? i)=>i is {Unidentified:false} && i.Effects.Count()==i.Unknown.Count;
    // 1.23.9. A Unique is compared only with another copy of itself. What makes it special is on both, only the rolls differ.
    static bool Alike(Item a,Item b)=>a.Rarity!="Unique" && b.Rarity!="Unique" || a.Rarity==b.Rarity && a.Name==b.Name && a.Base==b.Base;
    // An effect without a stat is no difference when both items have the very same line.
    static bool Level(Item a,Item b)=>a.Effects.Order(StringComparer.Ordinal).SequenceEqual(b.Effects.Order(StringComparer.Ordinal)) && a.Grants.Order(StringComparer.Ordinal).SequenceEqual(b.Grants.Order(StringComparer.Ordinal)) &&
        // A longer or shorter reach is an advantage no line of numbers weighs.
        a.Reach==b.Reach;
    // The request for a Unique stays as it was measured.
    internal static string Context(Item next,Item? worn,string slot)=>next.Rarity=="Unique"?"":Of(next,worn) switch{
        1=>$"Line by line {slot}: no line of the candidate is lower, at least one is higher.",
        -1=>Same(next,worn!)?$"Line by line {slot}: both have the same values.":$"Line by line {slot}: no line of the candidate is higher, at least one is lower.",_=>""};
}

// 1.21.0. Movement Speed comes from the boots alone on most characters. The difference is on both items, that nothing else gives any is not.
public static class MoveSense {
    const string Key="Move %";
    public static string Context(Profile p,Item item,string slot){
        if(slot!="Boots" || item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn || item[Key]==worn[Key])return "";
        double rest=Rules.InUse(p).Where(s=>s!=slot).Sum(s=>p.ReadSlot(s)?[Key]??0);
        return string.Create(CultureInfo.InvariantCulture,$"Movement Speed Boots: {worn[Key]:0.#}% -> {item[Key]:0.#}%.")+(rest==0?" No other equipped item gives any.":"");
    }
}

// 1.22.1. What stops working when an attribute falls. All of it, the skills first: with only the first one told, a missing point
// of Dexterity hid a skill that would have been switched off.
public sealed record Halt(string[] Who,bool Skill,string Key,int Need,double Left,int Total,int Recorded) {
    // The new item itself cannot be worn. The others work today and would stop.
    internal bool Own {get;init;}
    internal double Lacks=>Need-Left;
    // The value on the character sheet, with today's gear on, from which it works.
    internal int Goal=>(int)Math.Ceiling(Total+Lacks);
    // Everything one swap leaves without its Attributes: the item itself, the skills and the rest of the gear. Every check and every
    // text asks here, so all of them name the same value. It counts what comes off as well, and Uniques that lift or raise requirements.
    // firm: an old record is never below what the worn gear proves, see ItemFacts.Total.
    internal static List<Halt> Swap(Profile p,Item item,string slot,bool firm=true){
        var list=new List<Halt>();
        if(item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn)return list;
        var falls=HandSwap.Falls(p,item,slot);string? freed=falls==null?null:HandSwap.Freed(p,item,slot);
        var rest=Rules.InUse(p).Where(s=>s!=slot && s!=freed).Select(s=>(Slot:s,Item:p.ReadSlot(s)!)).Where(x=>x.Item!=null).ToArray();
        bool freeGems=Rules.FreeGems(item) || rest.Any(x=>Rules.FreeGems(x.Item)),freeGear=Rules.FreeGear(item) || rest.Any(x=>Rules.FreeGear(x.Item));
        // What a Unique lifted until now comes back when it leaves.
        bool gemsBound=!freeGems && (Rules.FreeGems(worn) || Rules.FreeGems(falls)),gearBound=!freeGear && (Rules.FreeGear(worn) || Rules.FreeGear(falls));
        double others=rest.Sum(x=>Rules.Raised(x.Item)),more=(1+others+Rules.Raised(item))/(1+others+Rules.Raised(worn)+Rules.Raised(falls));
        int Asks(int need)=>(int)Math.Ceiling(Math.Round(need*more,6));
        // The same for a Unique that lifts only one requirement of the weapon.
        Item?[] now=[worn,falls,..rest.Select(x=>x.Item)],then=[item,..rest.Select(x=>x.Item)];
        double had=p.Totals.GetValueOrDefault("Str"),has=had+Rules.Own(p,item,slot,"Str")-Rules.Own(p,worn,slot,"Str")-(falls?["Str"]??0);
        foreach(string key in Item.Attr){
            if(!p.Totals.TryGetValue(key,out int recorded) || firm && !ResistanceRisk.Known(p,key))continue;
            int total=firm?ItemFacts.Total(p,item,key,recorded):recorded;
            double own=Rules.Own(p,item,slot,key),after=total+own-Rules.Own(p,worn,slot,key)-(falls?[key]??0);
            bool less=after<total;var here=new List<Halt>();
            // No more than the worn item asks for is met, also when the record is too old to show it.
            int need=Rules.Asked(p,item,slot).GetValueOrDefault(key);
            if(need>after-own && (less || falls!=null || need>Rules.Asked(p,worn,slot).GetValueOrDefault(key)))here.Add(new([item.Name],false,key,need,after-own,total,recorded){Own=true});
            // Every item whose requirement breaks. The numbers are those of the one that lacks most, without its own bonus.
            if(!freeGear && rest.Where(x=>x.Item.Needs.TryGetValue(key,out int asks) && !Rules.Lifted(then,x.Item,x.Slot,key,Asks(asks),has) &&
                (less || more>1 || gearBound || Rules.Lifted(now,x.Item,x.Slot,key,asks,had))).Select(x=>(x.Item.Name,Need:Asks(x.Item.Needs[key]),Left:after-Rules.Own(p,x.Item,x.Slot,key)))
                .Where(x=>x.Need>x.Left).OrderByDescending(x=>x.Need-x.Left).ToArray() is {Length:>0} gear)
                here.Add(new([..gear.Select(x=>x.Name).Distinct()],false,key,gear[0].Need,gear[0].Left,total,recorded));
            if(!freeGems && (less || more>1 || gemsBound)){
                // A gem that does not work today is not broken by the swap, and one that asks for nothing cannot be.
                Halt? Off(int reached)=>p.Skills.Where(g=>Asks(g.Required(key))>after && (gemsBound || g.Required(key)<=reached)).OrderByDescending(g=>g.Required(key)).ToArray() is {Length:>0} gems?
                    new([..gems.Select(g=>g.Name).Distinct()],true,key,Asks(gems[0].Required(key)),after,total,recorded):null;
                var stopped=Off(total);
                // On the way to the value that is named a skill can start to work that the swap would switch off again. It counts as well.
                for(int goal=total;here.Append(stopped).Max(h=>h?.Goal??0) is var next && next>goal;)stopped=Off(goal=next);
                if(stopped!=null)here.Add(stopped);
            }
            list.AddRange(here);
        }
        return list;
    }
    // Where the item itself lacks something, the highest value of that Attribute says it all.
    internal static List<Halt> Told(List<Halt> all)=>[..all.GroupBy(h=>h.Key).SelectMany(g=>g.Any(h=>h.Own)?[g.OrderByDescending(h=>h.Lacks).ThenByDescending(h=>h.Own).First()]:(IEnumerable<Halt>)g)];
    internal static IEnumerable<Halt> Of(Profile p,string key,int total,double after,(string Slot,Item Item)[] worn,double strength){
        // A gem that does not work today is not broken by the swap, and one that asks for nothing cannot be.
        var rest=worn.Select(x=>x.Item);
        var gems=rest.Any(Rules.FreeGems)?[]:p.Skills.Where(g=>g.Required(key)>after && g.Required(key)<=total).OrderByDescending(g=>g.Required(key)).ToArray();
        if(gems.Length>0)yield return new([..gems.Select(g=>g.Name).Distinct()],true,key,gems[0].Required(key),after,total,total);
        // Every item whose requirement breaks. The numbers are those of the one that lacks most, without its own bonus.
        if(rest.Any(Rules.FreeGear))yield break;
        var gear=worn.Where(x=>x.Item.Needs.TryGetValue(key,out int need) && need>after-x.Item[key] && !Rules.Lifted(rest,x.Item,x.Slot,key,need,strength)).Select(x=>x.Item).OrderByDescending(i=>i.Needs[key]+i[key]).ToArray();
        if(gear.Length>0)yield return new([..gear.Select(i=>i.Name).Distinct()],false,key,gear[0].Needs[key],after-gear[0][key],total,total);
    }
}

// 1.15.0. Two rings or two weapons. The model names the weaker one, but it cannot see that an item is needed to carry the rest.
// The application's own guards are asked for every slot first, so a blocked slot never wins while another one is free.
public static class SlotChoice {
    internal static bool Recorded(Profile p,string slot)=>p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop && p.ReadSlot(slot) is {Unidentified:false};
    // Why the item cannot go there. Empty when nothing known speaks against it.
    public static string Obstacle(Profile p,Item item,string slot){
        if(!Recorded(p,slot))return "";
        var row=new LootReply(item.Name,item.Vendor?"BUY":"TAK","-","-","-"){Candidate=1,Slot=slot,Certainty=1,Price=item.Vendor?item.Price:null};
        return Evaluation.Validate(p,[item],[row])[0].LocalGuard??"";
    }
    static double Gap(Profile p,Item item,string slot)=>Compare.All(p,item).FirstOrDefault(r=>r.Slot==slot)?.Gap??0;
    // A swap nobody could confirm stands only when the recorded numbers alone already show a gain.
    public static bool Holds(Profile p,Item item,string slot)=>Compare.All(p,item).FirstOrDefault(r=>r.Slot==slot) is {Gap:>=2,Conditional:false};

    // sure is the share the model gave to its slot. Obstacle says why its first choice was left.
    internal static (string Slot,string Left) Settle(Profile p,Item item,string[] slots,string first,double sure){
        if(slots.Length<2)return (first,"");
        if(slots.FirstOrDefault(s=>p.Gear.GetValueOrDefault(s)==item.Raw) is string own)return (own,"");
        var known=slots.Where(s=>Recorded(p,s)).ToArray();
        // A weapon replaces a weapon. An empty or unread off hand is not the weaker item, and a shield is another decision.
        if(item.Weapon && known.Where(s=>p.ReadSlot(s)!.Weapon).ToArray() is {Length:>0} armed){
            known=armed;
            if(!armed.Contains(first)){first=armed[0];sure=0;}
        }
        if(!known.Contains(first))return (first,"");
        var free=known.Where(s=>Obstacle(p,item,s)=="").ToArray();
        if(free.Length==0)return (first,"");
        string best=free.OrderByDescending(s=>Gap(p,item,s)).ThenByDescending(s=>s==first).First();
        if(!free.Contains(first))return (best,Words.WhyNot(first,Obstacle(p,item,first)));
        // The model hesitates between two free slots, so the recorded numbers decide.
        // An item with no better line than the one in that slot cannot replace it, so the other slot is tried.
        return (sure<Unsure || Dominance.Of(item,p.ReadSlot(first))<0?best:first,"");
    }
    const double Unsure=.62;
}
