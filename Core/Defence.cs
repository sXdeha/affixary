using System.Globalization;
using System.Text.RegularExpressions;
namespace Lens;

// 1.22.1. What Armour and Evasion do for this character. A rating alone says little: how often an enemy misses depends on its Accuracy,
// and how much of a hit Armour takes off depends on the size of the hit. Both grow with the level.
// Formulas of the game as of patch 1.0: an enemy misses with 0.95 * Evasion / (Evasion + 4 * Accuracy), at most 95%, and that is true for
// every kind of hit. Armour takes off Armour / (Armour + 10 * hit), at most 90%, of Physical Damage only. A deflected hit loses 40%.
// Accuracy and damage by level are the averages Path of Building for PoE 2 works with (MIT, Copyright (c) 2016 David Gowor). They are
// typical numbers, so the results are estimates.
public sealed record Defence(string Key,double Before,double After,double Was,double Then) {
    public bool Better=>Then>Was;
    // A change below two points is within the error of the estimate.
    public bool Matters=>Math.Abs(Then-Was)>=.02;
    public string Text=>Words.DefenceShare(Key=="Evasion",Percent(Was),Percent(Then));
    static int Percent(double share)=>(int)Math.Round(share*100);

    static readonly int[] Accuracy=[32,35,39,43,48,52,57,62,67,72,78,84,90,96,103,110,117,124,132,140,149,158,167,176,186,196,207,218,230,242,254,267,281,295,309,325,340,356,373,391,409,428,447,468,489,511,533,557,581,606,632,659,688,717,747,778,810,844,878,914,951,990,1030,1071,1114,1158,1204,1251,1300,1351,1403,1457,1514,1572,1632,1694,1758,1824,1893,1964,2038,2114,2192,2273,2357,2444,2534,2626,2722,2821,2923,3029,3138,3251,3368,3488,3613,3741,3874,4011];
    static readonly int[] Damage=[9,10,11,13,14,15,16,18,19,20,22,23,25,27,28,30,32,34,35,37,39,41,43,46,48,50,52,55,57,60,63,65,68,71,74,77,80,83,87,90,94,97,101,105,108,112,117,121,125,130,134,139,144,149,154,159,164,170,175,181,187,193,199,206,212,219,226,233,240,248,256,263,271,280,288,297,306,315,324,334,344,354,364,375,385,397,408,420,432,444,456,469,482,496,510,524,538,553,568,584];
    static T At<T>(T[] table,int level)=>table[Math.Clamp(level,1,table.Length)-1];
    public static int Hit(int level)=>At(Damage,level);
    public static double Evades(double evasion,int level)=>evasion<=0?0:Math.Min(.95,.95*evasion/(evasion+4*At(Accuracy,level)));
    public static double Absorbs(double armour,double hit)=>armour<=0?0:Math.Min(.9,armour/(armour+10*hit));
    static double Deflects(double rating,int level)=>rating<=0?0:Math.Clamp(1.5*(1-At(Accuracy,level)/(At(Accuracy,level)+.12*rating)),0,.95);

    internal static readonly string[] Keys=["Evasion","Armour"];
    // An unread line that may change a rating or how it works. Breaking the Armour of an enemy is no defence.
    static readonly Regex Unsure=new(@"\b(?:Evasion|Armour|Deflect\w*|Evade\w*|equipped|bonus(?:es)?|modifiers?|doubled?|effects?|passives?|socketed|instead|converted?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool Clear(Item i)=>!i.Unidentified && !i.Unknown.Any(l=>!Rules.Plain(Reader.Clean(l)) && Unsure.IsMatch(GameLines.Told(Reader.Clean(l))) && !Regex.IsMatch(l,@"\bBreaks?\b|\bBroken\b",RegexOptions.IgnoreCase) && Inherent.Of(l)=="");

    // What the gear gives before any passive. Null when a slot is not known.
    static (double Flat,double More)? Gear(Profile p,string key){
        double flat=key=="Evasion"?7:0,more=0;
        foreach(string slot in LiveBuild.SlotsFor(p)){
            if(Rules.ClosedBy(p,slot)!=null)continue;
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.Held.Any(h=>h.Slot==slot))return null;
            if(p.ReadSlot(slot) is Item item){if(!Clear(item))return null;flat+=item[key];more+=item[key+" %"];}
            else if(!slot.StartsWith("Off ",StringComparison.Ordinal))return null;
        }
        return (flat,more);
    }
    internal static double? Recorded(Profile p,string key)=>p.Totals.TryGetValue(key,out int sheet)?sheet:p.Carried.TryGetValue(key,out int carried)?carried:null;
    // The rating before and after, and passives as the share that every point of the gear is raised by. Without a recorded total
    // the gear alone is counted, which is the least the character has.
    internal static (double Before,double After)? Rating(Profile p,string key,Item? next,params Item?[] off){
        if(Gear(p,key) is not {} gear || next!=null && !Clear(next))return null;
        double scale=1+gear.More/100;double? known=Recorded(p,key);
        if(known is double total && gear.Flat>=30){
            // Far from what the gear gives, a passive turns the rating into something else.
            if(total/gear.Flat is <.9 or >6)return null;
            scale=total/gear.Flat;
        }else if(known!=null && Raised(p,key) is double raised)scale=Math.Max(scale,raised);
        double Change(string k)=>(next?[k]??0)-off.Sum(i=>i?[k]??0);
        double before=gear.Flat*scale,after=Math.Max(0,gear.Flat+Change(key))*Math.Max(.1,scale+Change(key+" %")/100);
        // A rating the gear hardly gives comes from elsewhere and stays.
        return known is double sheet && gear.Flat<30?(sheet,Math.Max(0,sheet+after-before)):(before,after);
    }
    // How much passives raise a rating. Remembered over a swap, because gear that gives none of it no longer shows it.
    internal static double? Raised(Profile p,string key)=>p.Carried.TryGetValue(key+" scale",out int percent)?percent/100d:null;
    // Carries a recorded rating over a swap, so the share of the passives is not lost. A number that was never recorded is not made up.
    internal static Dictionary<string,int> Carry(Profile p,Item? next,params Item?[] off){
        var kept=new Dictionary<string,int>();
        foreach(string key in Keys){
            if(Recorded(p,key) is not double total || Rating(p,key,next,off) is not {} r)continue;
            kept[key]=(int)Math.Round(r.After);
            if((Gear(p,key)!.Value.Flat>=30?total/Gear(p,key)!.Value.Flat:Raised(p,key)) is double scale)kept[key+" scale"]=(int)Math.Round(scale*100);
        }
        if(Endurance.Pool(p) is {} pool && Endurance.Scale(p,pool.Shield) is double shield && shield!=1)kept["ES scale"]=(int)Math.Round(shield*100);
        return kept;
    }

    public static Defence[] For(Profile p,Item? next,string slot,Companion? with=null){
        if(with is {Later:false}){
            // One swap after the other. The numbers before both stay those of today.
            if(!SwapTotal.Swaps(p,with.Item,with.Slot,out _))return [];
            var then=For(Pairing.World(p,with.Item,with.Slot),next,slot);
            return [..then.Select(d=>Rating(p,d.Key,null) is {} now?d with{Before=now.Before,Was=Share(d.Key,now.Before,p.EffectiveLevel)}:d).Where(d=>d.Matters)];
        }
        return [..All(p,next,slot).Where(d=>d.Matters)];
    }
    static double Share(string key,double rating,int level)=>key=="Evasion"?Evades(rating,level):Absorbs(rating,Hit(level));
    static IEnumerable<Defence> All(Profile p,Item? next,string slot){
        int level=p.EffectiveLevel;
        if(level<=0 || Rules.Mirrored(p,slot) || !SwapTotal.Swaps(p,next,slot,out var worn))yield break;
        var other=HandSwap.Falls(p,next!,slot);
        foreach(string key in Keys)
            if(Rating(p,key,next,worn,other) is {} r)yield return new(key,r.Before,r.After,Share(key,r.Before,level),Share(key,r.After,level));
    }
    // How much of what an enemy deals arrives when many hits come in, after misses, deflected hits and Armour.
    static double Arrives(Profile p,double evasion,double armour,double deflect,double applies,int level)=>
        (1-Evades(evasion,level))*(1-.4*Deflects(evasion*deflect/100,level))*(1-Absorbs(armour*applies/100,Hit(level)));

    // The change in how long the character lasts, for each kind of damage. Life, Energy Shield and Resistances count too when they are known.
    internal static (string Name,double Change)[] Lasts(Profile p,Item item,string slot){
        var all=All(p,item,slot).ToArray();
        if(all.Length!=Keys.Length || !SwapTotal.Swaps(p,item,slot,out var worn))return [];
        var other=HandSwap.Falls(p,item,slot);int level=p.EffectiveLevel;
        double Sum(string key)=>Rules.InUse(p).Sum(s=>p.ReadSlot(s)?[key]??0);
        double Gain(string key)=>item[key]-worn![key]-(other?[key]??0);
        double Share(string kind){
            string? key=kind switch{"Physical"=>null,"Chaos"=>"Armour vs Chaos %",_=>"Armour applied to Elemental Damage %"};
            double now=key==null?100:Sum(key),then=key==null?100:now+Gain(key),d=Sum("Deflection from Evasion %");
            return Arrives(p,all[0].Before,all[1].Before,d,now,level)/Arrives(p,all[0].After,all[1].After,d+Gain("Deflection from Evasion %"),then,level);
        }
        var rows=new List<(string,double)>();
        if(Endurance.Pool(p) is {} pool && Endurance.Swapped(p,pool,item,worn!,other) is {} left)
            rows.Add(("Physical",(left.Life+left.Shield)/(pool.Life+pool.Shield)*Share("Physical")-1));
        foreach(var hit in Endurance.Rows(p,item,slot,false).Where(h=>h.Before>0))rows.Add((hit.Name,hit.After/hit.Before*Share(hit.Name)-1));
        return [..rows];
    }
    // The calculated lines of the request. Empty when neither rating moves enough to notice.
    internal static string Context(Profile p,Item item,string slot){
        var rows=For(p,item,slot);
        if(rows.Length==0)return "";
        string N(double v)=>Math.Round(v).ToString("0",CultureInfo.InvariantCulture);
        int level=p.EffectiveLevel;
        // Armour stops only Physical Damage unless the gear says otherwise.
        string Beyond(){
            var other=HandSwap.Falls(p,item,slot);var parts=new List<string>();var none=new List<string>();
            foreach(var (key,name) in new[]{("Armour applied to Elemental Damage %","Elemental"),("Armour vs Chaos %","Chaos")}){
                double now=Rules.InUse(p).Sum(s=>p.ReadSlot(s)?[key]??0),then=now+item[key]-(p.ReadSlot(slot)?[key]??0)-(other?[key]??0);
                if(now==0 && then==0)none.Add(name);else parts.Add($"{N(now)}% -> {N(then)}% of it also counts against {name} Damage");
            }
            return (none.Count>0?$", and nothing off {string.Join(" or ",none)} Damage":"")+(parts.Count>0?". "+string.Join(", ",parts):"");
        }
        var lines=rows.Select(r=>r.Key=="Evasion"
            ?$"Evasion {slot}: about {N(r.Before)} -> {N(r.After)}. A usual enemy at Level {level} misses {Percent(r.Was)}% -> {Percent(r.Then)}% of all its hits, of every damage type."
            :$"Armour {slot}: about {N(r.Before)} -> {N(r.After)}. It takes {Percent(r.Was)}% -> {Percent(r.Then)}% off a usual Physical hit at Level {level}, less off a big one{Beyond()}.").ToList();
        var lasts=Lasts(p,item,slot);
        if(lasts.Any(x=>Math.Abs(x.Change)>=.015))
            // Longer and shorter, because "damage taken +20%" reads like a loss.
            lines.Add($"Survival {slot} over many hits, with Life, Energy Shield, Resistances, Armour and Evasion together. With the Candidate the character lasts: "+
                string.Join(", ",lasts.Select(x=>(Math.Abs(Percent(x.Change)),x) is ({} by and >0,_)?$"{by}% {(x.Change>0?"longer":"shorter")} against {x.Name}":$"as long against {x.Name}"))+".");
        return string.Join('\n',lines);
    }
    // How much less damage arrives because of one change of a rating. Only for the order on the card and the words of an explanation.
    internal static double? Worth(Profile p,string key,double delta){
        if(p.EffectiveLevel<=0 || Rating(p,key,null) is not {} now || Gear(p,key) is not {Flat:>0} gear)return null;
        double then=Math.Max(0,now.Before+delta*now.Before/gear.Flat);
        double change=(1-Share(key,now.Before,p.EffectiveLevel))/(1-Share(key,then,p.EffectiveLevel))-1;
        // Armour stops Physical Damage alone.
        return key=="Armour"?change/2:change;
    }
}
