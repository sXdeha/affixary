namespace Lens;

// 1.14.0. A short text for the game's own search box, built from what the character lacks. It decides nothing.
// The game matches English tooltip lines, ignores case and reads "a|b" in quotes as "a or b".
public sealed record VendorSearch(string Text,string[] Wants) {
    // Sources name 50 and 250 characters. The smaller one works in both cases.
    public const int Limit=50;
    const int Most=5;
    static readonly Dictionary<string,string> Terms=new(){
        ["Str"]="to str",["Dex"]="to dex",["Int"]="to int",["Move %"]="d movement",
        ["Fire res"]="fire r",["Cold res"]="cold r",["Lightning res"]="ning r",["Chaos res"]="chaos r",
        ["Life"]="m life",["Attack %"]="attack sp",["Cast %"]="cast sp",["Minion Damage %"]="minions d"
    };
    // Weapon classes as the tooltip spells them. "Crossbow" also ends in "bow".
    static string Weapon(string kind)=>kind switch{"Bow"=>"[^s]bow","Quarterstaff"=>"quarters","Crossbow" or "Dagger" or "Spear" or "Claw" or "Wand" or "Sceptre" or "Trap" or "Flail"=>kind.ToLowerInvariant(),
        "Mace" or "Great mace"=>"hand mace","Sword" or "Great sword"=>"hand sword","Axe" or "Great axe"=>"hand axe",_=>""};

    // 1.15.0. Every gap gets the weight the build page gives it, so missing damage and missing Resistance are compared with each other.
    public static VendorSearch? For(Profile p,BuildHealth health){
        if(p.PlanPending)return null;
        var gaps=new List<(double Weight,string Term,string Name)>();
        void Add(double weight,string key){if(Terms.TryGetValue(key,out var term))Pick(weight,term,ChatDraft.StatName(key).TrimEnd('%',' '));}
        void Pick(double weight,string term,string name){if(term!="")gaps.Add((weight,term,name));}
        bool known=p.Totals.Count>0 && !p.Estimated;
        // A gem or an item that cannot be used comes first.
        foreach(string key in Item.Attr)
            if(known && p.Totals.TryGetValue(key,out int have) && have<BuildProgress.Requirement(p,key).Total)Add(100,key);
        string hand="Main "+p.Set;
        var held=p.Sources.GetValueOrDefault(hand)==AutoGear.Drop?null:p.ReadSlot(hand);
        var trained=ClassGear.Of(p);
        string kind=held?.Kind??(p.Bow?"Bow":p.Blade?"Dagger":trained?.Weapons[0]??"");
        // Damage. A weapon the build page calls weak, or one many levels behind the character.
        double weak=health.Findings.Where(f=>f.Slot==hand && f.Score is >=65 and <99).Select(f=>(double)f.Score).DefaultIfEmpty(0).Max();
        if(weak==0 && held is {Rarity:not "Unique",Level:>0} && p.EffectiveLevel-held.Level>=Behind)weak=66;
        if(weak>0)Pick(weak,Weapon(kind),kind);
        if(p.Casting){
            double need=weak>0?weak-1:held!=null && DamageSense.Lacks(p,held)?68:0;
            if(need>0){
                if(p.Caster){Pick(need,"spell d","Spell Damage");Pick(need-1,"spell sk","Spell Skill Levels");}
                else{Add(need,"Minion Damage %");Pick(need-1,"minion sk","Minion Skill Levels");}
            }
        }else if(DamageSense.Bare(p))Pick(p.Focus=="Hasar"?72:58,"to attacks","Added Damage to Attacks");
        if(p.ReadSlot("Boots") is not Item boots || !boots.Unidentified && boots.Rarity!="Unique" && boots["Move %"]==0)Add(p.Focus=="Hareket"?84:62,"Move %");
        // Without totals the worn gear shows what is covered least.
        var elements=health.Report.Defences.Take(3).ToArray();
        if(elements.Any(r=>r.Total!=null))foreach(var r in elements.Where(r=>r.Missing>0))Add(r.Missing>=40?90+r.Missing!.Value/20d:r.Missing>=20?65+r.Missing!.Value/3d:36+r.Missing!.Value,r.Name);
        else{int n=0;foreach(var r in elements.OrderBy(r=>r.Gear))Add(60-n++,r.Name);}
        // Fills the rest of the box, in the order most characters need it.
        bool frail=known && p.Totals.TryGetValue("Life",out int life) && life<p.EffectiveLevel*20;
        Add(frail?74:30,"Life");
        // Chaos damage becomes common late. A large gap counts as a real one from there on.
        if(health.Report.Defences[3] is {Missing:>0} chaos)Add(chaos.Missing>=40 && p.EffectiveLevel>=60?42:28,"Chaos res");
        Add(26,p.Caster?"Cast %":p.Summoner?"Minion Damage %":"Attack %");
        if(held==null && weak==0)Pick(24,Weapon(kind),kind);
        var picks=new List<(string Term,string Name)>();
        foreach(var (weight,term,name) in gaps.OrderByDescending(g=>g.Weight)){
            // Three real gaps are enough. The fillers only help while the list is short.
            if(picks.Count>=(weight<=30?3:Most) || picks.Any(x=>x.Term==term) || picks.Sum(x=>x.Term.Length+1)+term.Length+2>Limit)continue;
            picks.Add((term,name));
        }
        return picks.Count==0?null:new("\""+string.Join("|",picks.Select(x=>x.Term))+"\"",picks.Select(x=>x.Name).ToArray());
    }
    // Weapon requirements move in steps of a few levels, so a smaller distance is normal.
    const int Behind=14;
}
