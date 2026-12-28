using System.Globalization;
namespace Lens;

public record Factor(string Label,double Value,double Points)
{
    public string Text=>Value.ToString("0.##",CultureInfo.InvariantCulture)+" "+Label;
}
public record Assessment(string Model,string Grade,double Score,List<Factor> Factors,string Target,int Basis,bool Estimated)
{
    public double Low {get;init;}=Score;
    public double High {get;init;}=Score;
    // The raw sum behind the score, and the share of a very good item for this slot and level. See FitScale.
    public double Points {get;init;}
    public double Rank {get;init;}
    // Modifiers the local score has no value for. The rank is a lower bound then.
    public int Uncounted {get;init;}
    public bool Special {get;init;}
    public bool Partial=>Uncounted>0 || Special || Estimated && Basis<=1;
    public bool Conditional=>High>Low;
    public string Strengths=>Factors.Count==0?Target:string.Join("   /   ",Factors.Take(3).Select(x=>x.Text));
    public string Scale=>Estimated?(Basis>1?"Level basis "+Basis+" from worn gear":"No level data"):"Level "+Basis;
}
public static class BuildFit
{
    static readonly string[] Added=Item.Types.Select(t=>"Added "+t).ToArray();
    public static bool Matches(Profile p,Item i)=>i.Kind=="Quiver"?p.Bow||!p.Blade&&!p.Casting:
        p.Bow && i.Kind is "Shield" or "Focus" or "Buckler"?false:
        !i.Weapon || (p.Blade?i.Kind=="Dagger":!p.Bow||i.Kind=="Bow");
    // The first part of the item that this plan cannot score. A skill granted by both items does not change the comparison.
    public static string? Unscored(Profile p,Item i,Item? other=null)=>!p.Casting?i.Unscored:
        i.Unknown.FirstOrDefault()??i.Stats.Keys.FirstOrDefault(k=>CasterMods.Has(k)&&!CastingFit.Covers(p,k))??
        i.Grants.FirstOrDefault(g=>other?.Grants.Contains(g)!=true);
    public static string Model(Profile p)=>p.Caster?"Spells":p.Summoner?"Minions":p.Blade?"Chaos dagger":p.Bow?"Lightning Arrow":"Physical attack";
    public static int LevelFloor(Profile p,Dictionary<string,Item> gear)=>gear
        .Where(e=>(Slots.Shared(e.Key)||Slots.Set(e.Key)==p.Set) && p.Sources.GetValueOrDefault(e.Key)!=AutoGear.Drop)
        .Select(e=>e.Value.Level).DefaultIfEmpty(0).Max();
    public static Assessment Rate(Profile p,Item item,string slot){
        var gear=p.AnalysisGear();
        return Rate(p,gear,item,slot,LevelFloor(p,gear));
    }
    public static Assessment Rate(Profile p,Dictionary<string,Item> gear,Item i,string slot,int floor)=>
        Rate(p,gear,i,slot,floor,new BuildIntent(p));
    internal static Assessment Rate(Profile p,Dictionary<string,Item> gear,Item i,string slot,int floor,BuildIntent intent){
        bool active=Slots.Shared(slot)||Slots.Set(slot)==p.Set;
        int level=p.EffectiveLevel>0?p.EffectiveLevel:Math.Max(1,floor);
        var old=gear.GetValueOrDefault(slot);
        var factors=new List<Factor>();
        string model=Model(p);
        var remaining=gear.Where(e=>e.Key!=slot&&(Slots.Shared(e.Key)||Slots.Set(e.Key)==p.Set)).Select(e=>e.Value).ToArray();
        double Gear(string stat){
            double sum=0;
            foreach(var piece in remaining)sum+=piece[stat];
            return sum;
        }
        double Room(string k)=>active && intent.ConfirmedSheet && p.Totals.TryGetValue(k,out var total)?Math.Max(0,p.CapOf(k)-(total-(old?[k]??0))):double.PositiveInfinity;
        string? missing=Item.Res.Where(k=>double.IsFinite(Room(k)) && Room(k)>i[k]).OrderByDescending(k=>Room(k)-i[k]).FirstOrDefault();
        string def=missing??(p.Blade?"evasion or energy shield":"evasion and life");
        string target=p.Casting && (i.Weapon||i.Kind is "Focus" or "Amulet")?(p.Caster?"Spell Damage, Spell Skill Levels and Cast Speed":"Minion Damage, Minion Skill Levels and Spirit"):
            p.Casting && i.Kind is "Ring" or "Gloves"?"Life or Energy Shield, resistances and "+(p.Caster?"Cast Speed":"minion modifiers"):
            i.Weapon?(p.Blade?"Dagger: high hit damage, attack speed, extra chaos":p.Bow?"Bow: physical or lightning damage and attack speed":"Physical weapon damage and attack speed"):
            i.Kind=="Boots"&&i["Move %"]==0?"Look for movement speed and "+def:
            i.Kind=="Amulet"?"Life, relevant skill levels and resistances":
            i.Kind=="Ring"?"Added attack damage, life and resistances":
            i.Kind is "Gloves" or "Quiver"?(p.Bow?"Flat lightning, attack speed, "+def:p.Blade?"Flat attack damage, attack speed, "+def:"Flat physical damage and "+def):
            "Look for "+(i["Life"]>0?"":"life and ")+def;
        if(!Matches(p,i))return new(model,"Off build",0,factors,p.Blade?"Blade of Night requires a dagger.":p.Bow?"Lightning Arrow needs a bow and compatible gear.":"Mismatched weapon.",level,p.EffectiveLevel==0);
        if(i.Unidentified)return new(model,"Unidentified",0,factors,"Identify before comparing.",level,p.EffectiveLevel==0);
        double value=0,scale=1+level/25d;
        void Add(string label,double amount,double points){
            if(points==0)return;
            points*=label switch {
                "ES" or "Evasion" or "Armour"=>intent.Defence*intent.Suits(label),
                "Life" or "Life %" or "Block %"=>intent.Defence,
                "Fire res" or "Cold res" or "Lightning res"=>intent.Defence*intent.Elemental,
                "Move %"=>intent.Movement,
                "weapon DPS" or "APS" or "Attack %" or "Physical %" or "Melee %" or "Base crit"=>intent.Offence,
                "Chaos %" or "Extra chaos %" or "Added Chaos" or "chaos per hit"=>intent.Chaos*intent.Offence,
                "Projectile %" or "Added Lightning" or "Lightning %"=>intent.Projectile*intent.Offence,
                "Added Physical" or "Added Fire" or "Added Cold"=>intent.Offence,
                _=>1
            };
            value+=points;
            if(points>0)factors.Add(new(label,amount,points));
        }
        void Stat(string k,double weight){
            double amount=i[k];
            if(amount!=0)Add(k,amount,amount*weight);
        }
        if(i.Weapon && !p.Casting){
            double lightning=i["Lightning"]+(p.Bow?.8:0)*i["Physical"];
            double focus=p.Bow?lightning:p.Blade?i["Chaos"]:i["Physical"];
            double weaponScale=60/(12+level*2.6);
            Add("weapon DPS",i.Rate,i.Rate*weaponScale);
            Add(p.Bow?"lightning after conversion":p.Blade?"chaos per hit":"physical per hit",focus,focus*.25*i["APS"]*weaponScale);
            double flat=0;
            foreach(var key in Added)flat+=Gear(key);
            Add("APS",i["APS"],i["APS"]*(3+flat*weaponScale));
            Stat("Base crit",.65);
        }
        foreach(var k in Item.Res){
            double room=Room(k);
            double credit=Math.Min(room,i[k])+Math.Max(0,i[k]-room)*.08;
            Add(k,i[k],credit*(k=="Chaos res"?.68:1));
        }
        bool lowLife=intent.ConfirmedSheet && p.Totals.TryGetValue("Life",out var life)&&life<level*20;
        Stat("Life",.8*(lowLife?1.3:1)/scale);Stat("Life %",2);Stat("Mana",.14/scale);Stat("Spirit",.5);
        Stat("Move %",i.Kind=="Boots"?1.7:1);Stat("Block %",.65);
        Stat("Evasion",(p.Bow||p.Blade?.32:.18)/scale);Stat("Armour",.17/scale);Stat("ES",(p.Blade?.85:.52)/scale);
        Stat("Evasion %",.3);Stat("Armour %",.2);Stat("ES %",.4);Stat("Accuracy",.08/scale);
        Stat("Life/s",1.15/scale);Stat("Stun threshold",.08/scale);Stat("Charm slots",5);
        Stat("Life on kill",.32/scale);Stat("Mana on kill",.22/scale);Stat("Mana regen %",.1);
        Stat("Mana flask %",.08);Stat("Life flask %",.12);
        // Attack modifiers have no local value for spells or minions.
        var casting=p.Casting?CastingFit.Weights(p,i,scale).ToArray():[];
        foreach(var c in casting)if(c.Sure)Stat(c.Key,c.Weight*intent.Offence);
        if(!p.Casting){
        Stat("Attack %",1.4);Stat("Crit %",.32);Stat("Crit bonus",.45);Stat("Damage %",.6);
        Stat("Attack Critical Hit Chance %",.32);Stat("Attack Critical Damage Bonus",.45);Stat("Bow Damage %",p.Bow?.6:0);
        Stat("Physical %",p.Bow?.10:.55);Stat("Elemental %",p.Bow?.58:.12);
        if(i["Lightning %"]!=0)Stat("Lightning %",p.Bow?.60:Gear("Lightning")+Gear("Added Lightning")+i["Added Lightning"]+i["Lightning"]>0?.15:0);
        Stat("Projectile %",p.Bow?.60:0);Stat("Melee %",p.Bow?0:.55);
        Stat("Chaos %",p.Blade?.50:0);Stat("Extra chaos %",p.Blade?1.35:.55);
        double speed=0;int wielded=0;
        foreach(var piece in remaining){
            if(!piece.Weapon || !Matches(p,piece) || piece["APS"]<=0)continue;
            speed+=piece["APS"];wielded++;
        }
        speed=wielded==0?1.5:speed/wielded;
        foreach(var stat in Added)
            Stat(stat,(p.Bow&&stat is "Added Lightning" or "Added Physical"||p.Blade&&stat=="Added Chaos"?3:2.4)*speed/(1.5*scale));
        }
        foreach(var k in Item.Attr){
            // The attributes of the class carry its gear and gems. Beyond that a point is worth little.
            double own=intent.Suits(k=="Str"?"Armour":k=="Dex"?"Evasion":"ES");
            Stat(k,own>1 || own==1 && k=="Dex" && (p.Bow||p.Blade)?.4:.25);
            if(active && intent.ConfirmedSheet && intent.Required(k)>0 && p.Totals.TryGetValue(k,out int sum)){
                double needed=Math.Max(0,intent.Required(k)-sum+(old?[k]??0));
                double covered=Math.Min(needed,i[k]);
                if(covered>0)Add(ChatDraft.StatName(k)+" (skill)",covered,Math.Min(15,covered*2));
            }
        }
        if(!p.Casting)Stat("Attack levels",10);
        if(p.Bow){Stat("Bow levels",10);Stat("Projectile levels",10);Stat("Lightning levels",10);}
        if(p.Blade){Stat("Melee levels",10);Stat("Dagger levels",10);}
        // Fit estimates only. Bracket utility between no benefit and a capped bonus
        // so that a close recommendation cannot depend on an unknown sustain requirement.
        double baseValue=value,bonusLimit=0;
        void Utility(string key,double weight,double max,double fraction){
            if(i[key]<=0)return;
            double ceiling=Math.Min(max,i[key]*weight);
            bonusLimit+=ceiling;
            Add(key,i[key],ceiling*fraction);
        }
        foreach(var c in casting)if(!c.Sure)Utility(c.Key,c.Weight*intent.Offence,60,.5);
        // Only leech weights depend on the proportion of physical damage.
        if(!p.Casting && (i["Mana leech %"]>0 || i["Life leech %"]>0)){
            var weapons=remaining.Append(i).Where(g=>g.Weapon && Matches(p,g)).ToArray();
            double hit=weapons.Sum(w=>w.Hit)+Added.Sum(key=>Gear(key)+i[key]);
            double physical=weapons.Sum(w=>w["Physical"])+Gear("Added Physical")+i["Added Physical"];
            double proportion=weapons.Length==0 || hit==0?0:Math.Clamp(physical/hit,0,1);
            if(p.Bow)proportion*=.2;
            Utility("Mana leech %",1.5,9,proportion*.75);
            Utility("Life leech %",2,12,proportion*(lowLife?1:.8));
        }
        if(!p.Casting){Utility("Life on hit",.85,9,.65);Utility("Mana on hit",.65,7,.6);}
        foreach(string stat in i.Stats.Keys)
            if(stat.StartsWith("flask ",StringComparison.Ordinal)||stat.StartsWith("charm ",StringComparison.Ordinal))
                Utility(stat,.18,5,.5);
        // These attack models have no Thorns scaling. Allow a modest upside in close comparisons.
        foreach(var key in i.Stats.Keys){
            if(key.EndsWith(" Thorns",StringComparison.Ordinal)||key=="Thorns %")Utility(key,.12,4,0);
            if(key.EndsWith(" duration reduction %",StringComparison.Ordinal)||key is "stun recovery %" or "stun threshold %" or "ailment threshold %")
                Utility(key,.16,5,.5);
        }
        static double Score(double v)=>Math.Round(100*Math.Max(0,v)/(Math.Max(0,v)+50),1);
        double score=Score(value);
        string grade=score>=55?"Strong":score>=35?"Good":score>=20?"Limited":"Weak";
        int uncounted=Unscored(p,i)==null?0:Math.Max(1,i.Unknown.Count+(p.Casting?i.Stats.Keys.Count(k=>CasterMods.Has(k)&&!CastingFit.Covers(p,k)):i.Stats.Keys.Count(CasterMods.Has))+i.Grants.Count);
        return new(model,grade,score,factors.OrderByDescending(f=>f.Points).ToList(),target,level,p.EffectiveLevel==0){
            Low=Score(baseValue),High=Score(baseValue+bonusLimit),Points=Math.Max(0,value),Uncounted=uncounted,Special=i.Rarity=="Unique"};
    }
}
