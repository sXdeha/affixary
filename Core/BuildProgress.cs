namespace Lens;

// A projection of the active set. Never persist it, mutate the sheet or authorize an equip.
public sealed record BuildProgress(ProgressionState? Phase, string Goal, string[] Priorities,
    string[] Unconfirmed, string[] Conflicts, bool Trusted)
{
    internal static bool Needed(Profile p,Item item)=>p.TargetBuild is {} guide && Compatible(p,guide) && IsCore(guide,item);
    internal static bool IsCore(BuildBlueprint guide, Item item) =>
        item.Rarity=="Unique" && !item.Unidentified &&
        guide.UniqueDependencies.Contains(item.Name,StringComparer.OrdinalIgnoreCase);

    internal static string[] Missing(Profile p, BuildBlueprint guide)
    {
        if(guide.UniqueDependencies.Count==0)return [];
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var slot in LiveBuild.SlotsFor(p))
            if(p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop &&
               p.ReadSlot(slot) is {Rarity:"Unique",Unidentified:false} item)names.Add(item.Name);
        return guide.UniqueDependencies.Where(name=>!names.Contains(name)).ToArray();
    }

    internal static bool Compatible(Profile p, BuildBlueprint? guide) =>
        guide is {Verified:true,HasData:true} && (guide.Class=="" || p.Class!="") &&
        (guide.Ascendancy=="" || p.Ascendancy!="") && guide.DetectConflicts(p).Count==0;

    internal static (int Total,string Owner,int Bonus) Requirement(Profile p,string key){
        int total=0,bonus=0;
        string owner="";
        foreach(var skill in p.Skills){
            int need=skill.Required(key);
            if(need>total){total=need;owner=skill.Name;}
        }
        foreach(var slot in LiveBuild.SlotsFor(p)){
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.ReadSlot(slot) is not {Unidentified:false} item)continue;
            int need=item.Needs.GetValueOrDefault(key);
            if(need<=0 || need+item[key]<=total)continue;
            bonus=(int)item[key]; total=need+bonus;owner=item.Name;
        }
        return (total,owner,bonus);
    }

    public static BuildProgress Analyze(Profile p)
    {
        var guide=p.TargetBuild is {HasData:true} g?g:null;
        var phase=guide?.ResolveProgression(p);
        string[] conflicts=guide?.DetectConflicts(p).ToArray()??[];
        bool trusted=Compatible(p,guide);
        var priorities=new List<string>();
        if(p.Totals.Count>0 && !p.Estimated){
            foreach(var key in Item.Attr){
                var needed=Requirement(p,key).Total;
                if(p.Totals.TryGetValue(key,out int total)&&needed>total)
                    priorities.Add($"+{needed-total} {ChatDraft.StatName(key)}");
            }
            foreach(var key in Item.Res.Where(k=>p.Totals.ContainsKey(k)&&p.Totals[k]<p.Cap)
                    .OrderByDescending(k=>p.Cap-p.Totals[k]))
                priorities.Add($"+{p.Cap-p.Totals[key]}% {ChatDraft.StatName(key)}");
        }
        string goal="";
        if(trusted && phase is {Certain:true}){
            goal=phase.StageSummary!=""?phase.StageSummary:phase.Stage switch{
                "Leveling"=>guide!.LevelingGoal,"Endgame"=>guide!.EndgameGoal,_=>""};
            foreach(string stat in guide!.StatPriorities){
                if(Item.Res.Any(k=>ChatDraft.StatName(k).Equals(stat,StringComparison.OrdinalIgnoreCase)
                    && !p.Estimated && p.Totals.ContainsKey(k)))continue;
                priorities.Add(stat);
            }
        }
        var missing=guide==null?[]:Missing(p,guide)
            .Concat(guide.PrimarySkills.Where(name=>!p.Skills.Any(g=>!g.Support&&g.Name.Equals(name,StringComparison.OrdinalIgnoreCase))))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return new(phase,goal,priorities.Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray(),missing,conflicts,trusted);
    }

    internal string Context(){
        var parts=new List<string>();
        var gaps=Priorities.Where(x=>x.StartsWith('+')).ToArray();
        if(gaps.Length>0)parts.Add("deficits "+string.Join(", ",gaps));
        if(Phase!=null && !Trusted)parts.Add("guide unconfirmed or conflicting; do not override current build");
        if(Unconfirmed.Length>0)parts.Add("unconfirmed: "+string.Join(", ",Unconfirmed.Take(3)));
        return string.Join(" | ",parts);
    }
}

// An application threshold for stopping a swap, not a combat simulation.
internal static class ResistanceRisk
{
    // Totals carried over a swap or a few levels may be slightly off. Keep this many points in reserve.
    const int Reserve=10, LevelWindow=5;
    // Large enough to need the player's attention even when the total was already below the cap.
    const double MoreDamage=1.25;
    // False when the recorded total says too little about the character to judge any loss.
    internal static bool Known(Profile p,string key)=>p.Totals.ContainsKey(key) && (!p.Estimated || p.SheetAt!=null &&
        p.EffectiveLevel-p.SheetLevel is >=0 and <=LevelWindow &&
        !LiveBuild.SlotsFor(p).Any(s=>p.Sources.GetValueOrDefault(s)==AutoGear.Drop));
    internal static bool Loses(Profile p,int total,int after,bool reserve=true){
        if(after>=total || after-(p.Estimated && reserve?Reserve:0)>=p.Cap)return false;
        return total>=p.Cap || 100-after>=MoreDamage*(100-total);
    }
    // Below the cap a loss is no harm by itself when the same swap lifts the weakest element and the total stays.
    internal static bool Shifted(Profile p,string key,Func<string,double> change){
        if(key=="Chaos res" || p.Totals.GetValueOrDefault(key)>=p.Cap || !Item.Res[..3].All(k=>Known(p,k)))return false;
        double Now(string k)=>Math.Min(p.Cap,p.Totals[k]);
        double Then(string k)=>Math.Min(p.Cap,p.Totals[k]+change(k));
        return Item.Res[..3].Min(Then)>=Item.Res[..3].Min(Now) && Item.Res[..3].Sum(Then)>=Item.Res[..3].Sum(Now);
    }
    internal static string Describe(Profile p,string key,int total,int after,bool together=false,bool reserve=true){
        string stat=ChatDraft.StatName(key);
        if(p.Estimated && reserve)return Words.ConfirmResistanceLoss(stat,total,after);
        return total>=p.Cap?Words.RecoverResistanceCap(stat,total,after,p.Cap-after,together):Words.RecoverResistanceLoss(stat,total,after,together);
    }
}

public sealed record SheetChange(string Key,int Before,int After);
public sealed record SwapProjection(SheetChange[] Changes,string[] Unknown,string Guard)
{
    // The guard only says that something could not be read.
    internal bool Unsure {get;init;}
    public static SwapProjection For(Profile p,string slot,Item next)
    {
        if(!LiveBuild.SlotsFor(p).Contains(slot)||!Slots.For(next.Kind).Contains(slot)||
           p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.ReadSlot(slot) is not {Unidentified:false} old || next.Unidentified)
            return new([],["slot"],"");
        var changes=new List<SheetChange>();
        var unknown=new List<string>();
        string guard="";
        bool partial=old.Unknown.Count!=0 || next.Unknown.Count!=0;
        // An unread line hides a resistance only when it speaks of resistances.
        bool hidden=old.Unknown.Concat(next.Unknown).Any(l=>l.Contains("Resist",StringComparison.OrdinalIgnoreCase));
        bool stale=p.Estimated;
        if(partial && !hidden && !stale)
            foreach(string key in Item.Res)
                if(p.Totals.TryGetValue(key,out int now) && next[key]<old[key] && (int)Math.Floor(now+next[key]-old[key]) is var left && ResistanceRisk.Loses(p,now,left) && !ResistanceRisk.Shifted(p,key,k=>next[k]-old[k]))
                    return new([],[key],ResistanceRisk.Describe(p,key,now,left));
        foreach(string key in Item.Attr.Concat(Item.Res)){
            double delta=next[key]-old[key];
            if(delta==0)continue;
            if(partial && delta<0 && guard=="")guard=Words.English?$"Verify {ChatDraft.StatName(key)} before swapping. Some modifiers are unreadable.":$"Bazı modlar okunamadı. Takmadan önce {ChatDraft.StatName(key)} değerini doğrula.";
            if(stale||partial||!p.Totals.TryGetValue(key,out int total)||delta!=Math.Truncate(delta)){
                unknown.Add(key);continue;
            }
            int after=total+(int)delta;
            changes.Add(new(key,total,after));
            if(guard=="" && Item.Res.Contains(key) && ResistanceRisk.Loses(p,total,after) && !ResistanceRisk.Shifted(p,key,k=>next[k]-old[k]))
                guard=ResistanceRisk.Describe(p,key,total,after);
        }
        return new(changes.ToArray(),unknown.ToArray(),guard){Unsure=partial};
    }
    // The totals after the swap for the request. Only a value that really cannot be told stays open. The guards above keep their own, stricter rule.
    internal static string Context(Profile p,string slot,Item next){
        if(For(p,slot,next).Unknown.Contains("slot"))return "slot unknown";
        var old=p.ReadSlot(slot)!;var falls=HandSwap.Falls(p,next,slot);
        var unclear=SheetEffect.Unclear(next);unclear.UnionWith(SheetEffect.Unclear(old));
        if(falls!=null)unclear.UnionWith(SheetEffect.Unclear(falls));
        var parts=new List<string>();
        foreach(string key in Item.Attr.Concat(Item.Res)){
            double delta=next[key]-old[key]-(falls?[key]??0);
            if(delta==0)continue;
            bool known=!unclear.Contains(key) && falls?.Unidentified!=true && ResistanceRisk.Known(p,key) && delta==Math.Truncate(delta);
            parts.Add(ChatDraft.StatName(key)+(known?$" {p.Totals[key]}->{p.Totals[key]+(int)delta}":" ?"));
        }
        // The line with the recorded totals already says when they are estimated. Repeating it made the model answer that information is missing.
        return string.Join(", ",parts);
    }
}
