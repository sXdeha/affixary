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
    static double Change(Profile p,Item item,string slot)=>item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop?0:item["Spirit"]-worn["Spirit"];
    static string List(IEnumerable<string> names,bool en)=>string.Join(en?" and ":" ve ",names);
    // The line on the card. Empty when Spirit does not change enough to matter.
    public static string Note(Profile p,Item? item,string slot){
        if(item==null)return "";
        int change=(int)Change(p,item,slot);bool en=Words.English;
        if(change>=Buff){
            var ready=p.CopiedGems.Where(g=>!g.Support && Cost(g.Name) is >0 and var c && c<=change && !p.Skills.Any(s=>s.Name.Equals(g.Name,StringComparison.OrdinalIgnoreCase))).Select(g=>g.Name).FirstOrDefault();
            if(ready!=null)return en?$"+{change} Spirit makes room for {ready} ({Cost(ready)} Spirit).":$"+{change} Spirit, {ready} için yer açar ({Cost(ready)} Spirit).";
            int buffs=change/Buff,large=change>=100?100:60;
            return en?$"+{change} Spirit fits {buffs} more buff{(buffs==1?"":"s")} at {Buff}{(change>=60?$", or one at {large}":"")}.":
                $"+{change} Spirit, {Buff}'luk {buffs} buff'a{(change>=60?$" ya da {large}{(large==60?"'lık":"'lük")} bir gem'e":"")} yeter.";
        }
        if(change>-Buff)return "";
        var held=Held(p).Select(g=>g.Name).Take(2).ToArray();
        if(held.Length==0)return en?$"You lose {-change} Spirit. An active buff may turn off.":$"{-change} Spirit gidiyor. Açık bir buff kapanabilir.";
        return en?$"You lose {-change} Spirit. {List(held,true)} reserve{(held.Length==1?"s":"")} {Held(p).Take(2).Sum(g=>Cost(g.Name))}.":
            $"{-change} Spirit gidiyor. {List(held,false)} {Held(p).Take(2).Sum(g=>Cost(g.Name))} Spirit tutuyor.";
    }
    // The same knowledge as one calculated line of the request.
    public static string Context(Profile p,Item item,string slot){
        int change=(int)Change(p,item,slot);
        if(change==0)return "";
        bool en=Prompts.English;
        var b=new System.Text.StringBuilder("Spirit "+slot+": "+change.ToString("+0;-0",CultureInfo.InvariantCulture));
        if(!p.Estimated && p.Totals.TryGetValue("Spirit",out int total))b.Append(CultureInfo.InvariantCulture,$" ({total} -> {total+change})");
        b.Append(en?". Spirit keeps permanent buffs and minions active, most buffs reserve 30, some 60 or 100.":". Spirit kalıcı buff'ları ve minion'ları açık tutar, çoğu buff 30, bazıları 60 veya 100 ister.");
        if(change>=Buff)b.Append(en?$" Room for {change/Buff} more buff{(change/Buff==1?"":"s")} at 30.":$" 30'luk {change/Buff} buff'a daha yer açılır.");
        if(Reserved(p) is >0 and var used)b.Append(en?$" Tracked skills reserve at least {used}: ":$" Kayıtlı skill'ler en az {used} tutuyor: ").Append(string.Join(", ",Held(p).Select(g=>g.Name))).Append('.');
        return b.ToString();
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
        if(!free.Contains(first))return (best,Obstacle(p,item,first));
        // The model hesitates between two free slots, so the recorded numbers decide.
        return (sure<Unsure?best:first,"");
    }
    const double Unsure=.62;
}
