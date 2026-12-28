using System.Globalization;
namespace Lens;

public record Difference(string Key,double Delta)
{
    public string Number => Delta.ToString("+0.##;-0.##;0",CultureInfo.InvariantCulture);
    public override string ToString()=>Number+" "+Key;
}
public record Result(string Slot,Item? Current,Item Next,string Verdict,double Fit,double? Previous,
    List<Difference> Changes,List<string> Warnings,string Reason,string Craft,Assessment Build)
{
    public bool Blocked {get;init;}
    public Assessment? Baseline {get;init;}
    public double? BestGap=>Build.High-Baseline?.Low;
    public double? WorstGap=>Build.Low-Baseline?.High;
    public bool Conditional=>Build.Conditional||Baseline?.Conditional==true;
    public string Direction=>Current==null?"No baseline":Next.Raw==Current.Raw?"Recorded":Gap>=2?"Better fit":Gap<=-2?"Worse fit":"Similar fit";
    public string Summary=>Direction+(Gap is null or 0?"":"  "+Gap.Value.ToString("+0.#;-0.#;0",CultureInfo.InvariantCulture)+" pts");
    public string Confidence=>Warnings.Count>0||Current==null||Build.Estimated?"Low":Conditional?"Estimated":"Moderate";
    public double? Gap=>Fit-Previous;
    public string Gains=>Text(Changes.Where(d=>d.Delta>0));
    public string Losses=>Text(Changes.Where(d=>d.Delta<0));
    static string Text(IEnumerable<Difference> ds)=>string.Join("    ",ds.Take(3).Select(d=>d.ToString()));
}
public static class Compare
{
    public static List<Result> All(Profile p, Item candidate)
    {
        var gear=p.AnalysisGear();
        int floor=BuildFit.LevelFloor(p,gear);
        var intent=new BuildIntent(p);
        return Slots.For(candidate.Kind).Select(slot=>One(p,gear,slot,candidate,floor,intent))
            .OrderByDescending(r=>r.Verdict=="WORN")
            .ThenByDescending(r=>r.Verdict=="EQUIP")
            .ThenByDescending(r=>Slots.Shared(r.Slot)||Slots.Set(r.Slot)==p.Set)
            .ThenByDescending(r=>r.Current!=null)
            .ThenByDescending(r=>!r.Blocked)
            .ThenByDescending(r=>r.Verdict=="CHECK" && r.Gap>=2)
            .ThenByDescending(r=>r.Gap).ToList();
    }
    static Result One(Profile p, Dictionary<string,Item> gear,string slot,Item n,int floor,BuildIntent intent)
    {
        Item? old=gear.GetValueOrDefault(slot)?.Copy();
        bool active=Slots.Shared(slot)||Slots.Set(slot)==p.Set;
        var warn=new List<string>();
        string? block=null;
        void Stop(string message){block??=message;warn.Add(message);}
        int Delta(string k)=>(int)(n[k]-(old?[k]??0));
        if(intent.Conflict)warn.Add(Words.VerifyMainSkillAndBuild);
        if(!BuildFit.Matches(p,n))Stop("Wrong item type for "+p.Plan.Split("  /")[0]+".");
        if(p.Partner(slot) is string partner && gear.TryGetValue(partner,out Item? other)){
            var main=slot.StartsWith("Main")?n:other;
            var off=main==n?other:n;
            if((main.Kind=="Bow")!=(off.Kind=="Quiver") || Slots.BothHands(main.Kind) || HandSwap.Twice(main.Kind,off.Kind))
                Stop("Check pairing with "+partner+" ("+other.Kind+").");
            else if(off.Weapon && (main.Kind!="Dagger" || off.Kind!="Dagger"))warn.Add("Dual wield rules need review.");
        }
        if(p.EffectiveLevel==0 && n.Level>floor)warn.Add($"Check level {n.Level}. Worn gear only establishes level {floor}+.");
        else if(p.EffectiveLevel>0 && n.Level>p.EffectiveLevel)Stop($"Requires level {n.Level}. You are level {p.EffectiveLevel}.");
        if(!active)warn.Add("Inactive set. Switch sets and check totals first.");
        if(active){
            foreach(string k in Item.Res){
                int diff=Delta(k);
                if(diff>=0)continue;
                if(!intent.ConfirmedSheet || !p.Totals.TryGetValue(k,out int total))warn.Add($"Loses {-diff} {k}. Enter uncapped total.");
                else if(total+diff<p.CapOf(k))Stop($"{k} falls from {total}% to {total+diff}% (cap {p.CapOf(k)}%).");
            }
            foreach(string k in Item.Attr){
                int need=Rules.Asked(p,n,slot).GetValueOrDefault(k);
                if(need==0 && Delta(k)>=0)continue;
                if(!intent.ConfirmedSheet || !p.Totals.TryGetValue(k,out int total)){
                    if(Delta(k)<0 || old==null || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop ||
                       need>old.Needs.GetValueOrDefault(k))warn.Add(Delta(k)<0?$"Loses {-Delta(k)} {k}. Check requirements.":$"Check {need} {k} without the old item.");
                    continue;
                }
                int free=total-(int)(old?[k]??0);
                if(need>free)Stop($"Needs {need} {k}. Only {free} without old gear.");
                if(Delta(k)<0 && !Rules.GemsFree(p,slot,n) && p.Skills.FirstOrDefault(g=>g.Required(k)>free+n[k]) is Gem gem)
                    Stop(Words.NeedsTheSwapLeaves(gem.Name,gem.Required(k),ChatDraft.StatName(k),free+n[k]));
                int afterNeed=gear.Where(g=>g.Key!=slot&&(Slots.Shared(g.Key)||Slots.Set(g.Key)==p.Set)&&Rules.ClosedBy(p,g.Key)==null&&!Rules.FreeGear(n)).Select(g=>Rules.Asked(p,g.Value,g.Key).TryGetValue(k,out int minimum)?minimum+(int)g.Value[k]:0).DefaultIfEmpty().Max();
                if(free+n[k]<afterNeed)Stop($"Other gear needs {afterNeed} {k}.");
                else if(Delta(k)<0)warn.Add($"Check gems at {free+n[k]:0} {k} ({Delta(k)}).");
            }
            if(Delta("Spirit")<0)warn.Add("Check reserved Spirit before switching.");
        }
        if(n.Rarity=="Unique" || old?.Rarity=="Unique")warn.Add("Unique mechanics and market value need review.");
        if(old?.Kind!=null && old.Kind!=n.Kind && n.Weapon && old.Weapon)warn.Add("Check the main skill and weapon type.");
        if(active && old!=null && p.Casting){
            var lost=old.Stats.Keys.FirstOrDefault(k=>k.EndsWith(" levels") && Delta(k)<0 && CastingFit.Covers(p,k));
            if(lost!=null)warn.Add($"Loses {-Delta(lost)} {lost}. Check skill damage.");
        }
        if(active && old!=null && n.Weapon && old.Weapon && !p.Casting){
            var lostLevels=old.Stats.Keys.FirstOrDefault(k=>k.EndsWith(" levels") && Delta(k)<0 &&
                (k=="Attack levels" || p.Blade && k is "Melee levels" or "Dagger levels" || p.Bow && k is "Bow levels" or "Projectile levels" or "Lightning levels"));
            if(lostLevels!=null)warn.Add($"Loses {-Delta(lostLevels)} {lostLevels}. Check skill damage.");
            if(n.Rate<old.Rate*.95)warn.Add("Lower weapon DPS. Check skill damage.");
        }
        if(n.Unidentified || old?.Unidentified==true)warn.Add("Unidentified modifiers.");
        if(BuildFit.Unscored(p,n,old) is string effect)warn.Add("Unscored: "+effect);
        if(old!=null && BuildFit.Unscored(p,old,n) is string held)warn.Add("Current unscored: "+held);
        if(n["Elemental"]>0 || old?["Elemental"]>0)warn.Add("Elemental split unavailable.");
        if(old==null)warn.Insert(0,"Record the worn item for "+slot+" first.");
        var diffs=n.Stats.Keys.Union(old?.Stats.Keys??Enumerable.Empty<string>())
            .Select(k=>new Difference(k,n[k]-(old?[k]??0))).Where(d=>Math.Abs(d.Delta)>.0001)
            .OrderByDescending(d=>Item.Res.Contains(d.Key))
            // Short tables cut the tail. A few skill levels matter more than a large flat number.
            .ThenByDescending(d=>d.Key.EndsWith(" levels",StringComparison.Ordinal)||CasterMods.Casting(d.Key)).ThenByDescending(d=>Math.Abs(d.Delta)).ToList();
        if(n.Weapon && n.Rate!= (old?.Rate??0))diffs.Insert(0,new("weapon DPS",n.Rate-(old?.Rate??0)));
        var assessment=BuildFit.Rate(p,gear,n,slot,floor,intent);
        double fit=assessment.Score;
        var baseline=old==null?null:BuildFit.Rate(p,gear,old,slot,floor,intent);
        double? prev=baseline?.Score;
        if(fit-prev>=2 && assessment.Low-baseline?.High<2)
            warn.Add("Upgrade depends on conditional effects.");
        string craft=n.Corrupt?"Locked by corruption":n.Unidentified || n.Rarity=="Unique"?"Manual review":
            !BuildFit.Matches(p,n)?"Off plan":n.Rarity=="Normal" && (n.Sockets>0 || n.Quality>0)?"Base to review":
            n.Rarity=="Normal"?"Unrolled base":n.Prefixes+n.Suffixes>0?$"{n.Prefixes}P / {n.Suffixes}S seen":"Affixes unverified";
        string verdict="KEEP",why;
        if(block!=null)why=block;
        else if(warn.Count>0){
            why=warn[0];
            if(old!=null && active && n.Rarity!="Unique" && old.Rarity!="Unique" && !n.Unidentified && !old.Unidentified)
                verdict=fit-prev>=2?"CHECK":"KEEP CURRENT";
        }
        else if(fit-prev>=2){
            verdict="EQUIP";
            why="Upgrade for "+slot+". "+assessment.Strengths;
        }else{
            verdict="KEEP CURRENT";
            why=fit<prev?"Current gear scores higher. "+diffs.FirstOrDefault(d=>d.Delta<0):"No clear gain in modelled stats.";
        }
        if(block!=null && old!=null && BuildFit.Matches(p,old) && n.Rarity!="Unique")verdict="KEEP CURRENT";
        if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop){
            warn.Add("Current slot inferred from drop.");
            if(verdict=="EQUIP"){verdict="CHECK";why="Verify the inferred slot first.";}
        }
        if(old?.Raw==n.Raw && active){
            bool inferred=p.Sources.GetValueOrDefault(slot)==AutoGear.Drop;
            verdict=inferred?"CHECK":"WORN";why=inferred?Words.InferredCopyEquippedGearTo:assessment.Target;
        }
        return new(slot,old,n,verdict,fit,prev,diffs,warn,why,craft,assessment){Baseline=baseline,Blocked=block!=null};
    }
}
