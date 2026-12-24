namespace Lens;

// 1.15.0. Turns the raw points of BuildFit into "how much of a very good item for this slot and level is this".
// Very good means three prefixes and three suffixes that help the plan most, each at a middle roll of the best tier the character can find.
public static class FitScale {
    public static Assessment Grade(Profile p,Item item,string slot){
        var gear=p.AnalysisGear();
        return Grade(p,gear,item,slot,BuildFit.LevelFloor(p,gear),new BuildIntent(p));
    }
    public static double Ideal(Profile p,Item item,string slot){
        var gear=p.AnalysisGear();
        return Ideal(p,gear,item,slot,BuildFit.LevelFloor(p,gear),new BuildIntent(p));
    }
    // Points of a modifier text for this plan. The rest of the gear and the Resistance caps count as in every comparison.
    internal static Func<string,double> For(Profile p,Item item,string slot){
        var gear=p.AnalysisGear();
        int floor=BuildFit.LevelFloor(p,gear);
        var intent=new BuildIntent(p);
        return text=>Points(p,gear,item.Kind,slot,floor,intent,Reader.Stats(text));
    }
    static double Points(Profile p,Dictionary<string,Item> gear,string kind,string slot,int floor,BuildIntent intent,Dictionary<string,double> stats){
        if(stats.Count==0)return 0;
        return BuildFit.Rate(p,gear,new Item{Kind=kind,Rarity="Rare",Raw="",Name="",Base="",Stats=stats},slot,floor,intent).Points;
    }
    static bool Base(string key)=>key is "Armour" or "Evasion" or "ES" or "Armour %" or "Evasion %" or "ES %";
    // A weapon that hits as hard as BuildFit expects at this level, with an ordinary speed and critical chance.
    const double WeaponPoints=95,DefencePoints=12,CastingLeast=90,Least=40;
    internal static double Ideal(Profile p,Dictionary<string,Item> gear,Item item,string slot,int floor,BuildIntent intent){
        if(item.Weapon && !p.Casting)return WeaponPoints;
        int level=Math.Max(1,p.EffectiveLevel>0?p.EffectiveLevel:Math.Max(floor,item.Ilvl));
        var best=new Dictionary<char,List<double>>{['p']=[],['s']=[]};
        foreach(var (side,stats) in ModTiers.Best(item,level)){
            // The defences of an armour piece are part of its base and are counted below.
            if(item.Armour && stats.Keys.All(Base))continue;
            double value=Points(p,gear,item.Kind,slot,floor,intent,stats);
            if(value>0)best[side].Add(value);
        }
        double sum=best.Values.Sum(v=>v.OrderDescending().Take(3).Sum());
        if(item.Armour)sum+=Math.Max(DefencePoints,Points(p,gear,item.Kind,slot,floor,intent,item.Stats.Where(s=>Base(s.Key)).ToDictionary()));
        // Some bases roll next to nothing for a plan, such as wands for minions. Any single useful line would then look perfect.
        return Math.Max(item.Weapon?CastingLeast:Least,sum);
    }
    // 0 to 100, rounded to whole points. More precision than that would be a claim.
    internal static Assessment Grade(Profile p,Dictionary<string,Item> gear,Item item,string slot,int floor,BuildIntent intent){
        var fit=BuildFit.Rate(p,gear,item,slot,floor,intent);
        if(fit.Grade is "Off build" or "Unidentified")return fit;
        double ideal=Ideal(p,gear,item,slot,floor,intent);
        double rank=ideal<=0?0:Math.Round(Math.Clamp(100*fit.Points/ideal,0,100));
        return fit with{Rank=rank,Grade=rank>=60?"Strong":rank>=40?"Good":rank>=20?"Limited":"Weak"};
    }
}
