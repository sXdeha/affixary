namespace Lens;

// A projection of the active set. Never persist it, mutate the sheet or authorize an equip.
public sealed record BuildProgress(ProgressionState? Phase, string Goal, string[] Priorities,
    string[] Unconfirmed, string[] Conflicts, bool Trusted)
{
    // Selling cannot be undone, so the guide the player confirmed for this character is enough, also while its Class or a stat note disagrees.
    internal static bool Needed(Profile p,Item item)=>p.TargetBuild is {Verified:true} guide && IsCore(guide,item);
    // A summary may name it among the Uniques or among the required gear, and with a few words around it.
    internal static bool IsCore(BuildBlueprint guide, Item item) =>
        item is {Rarity:"Unique",Unidentified:false} && guide.UniqueDependencies.Concat(guide.RequiredGear).Any(e=>Names(e,item.Name)) &&
        !guide.AvoidStats.Any(e=>Asks(e,item.Name));
    // Whether it also has to stay on. "A rare helmet instead of Goldrim" names it without asking for it.
    internal static bool Stays(BuildBlueprint guide, Item item) =>
        IsCore(guide,item) && guide.UniqueDependencies.Concat(guide.RequiredGear).Any(e=>Asks(e,item.Name));
    static readonly System.Text.RegularExpressions.Regex Otherwise=new(@"(?i)\b(?:instead|replac\w*|swap\w*|without|until|or|either|not?|never|optional\w*|alternativ\w*|yerine|yoksa|veya|ya da|kadar|olmadan|değiştir\w*|opsiyonel|isteğe)\b",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static bool Asks(string entry,string name)=>Find(entry,name) is var (at,length) && at>=0 && !Otherwise.IsMatch(entry[..at]+" "+entry[(at+length)..]);
    internal static bool Names(string entry,string name)=>Find(entry,name).At>=0;
    static (int At,int Length) Find(string entry,string name){
        entry=entry.Replace('\u2019','\'');name=name.Replace('\u2019','\'').Trim();
        if(name=="")return (-1,0);
        for(int at=entry.IndexOf(name,StringComparison.OrdinalIgnoreCase);at>=0;at=entry.IndexOf(name,at+1,StringComparison.OrdinalIgnoreCase))
            if((at==0 || !char.IsLetterOrDigit(entry[at-1])) && (at+name.Length==entry.Length || !char.IsLetterOrDigit(entry[at+name.Length])))return (at,name.Length);
        // "Flame of Hope" is still The Flame of Hope.
        return name.StartsWith("The ",StringComparison.Ordinal) && (name.IndexOf(' ',4)>0 || entry.Trim().Equals(name[4..],StringComparison.OrdinalIgnoreCase))?Find(entry,name[4..]):(-1,0);
    }

    internal static string[] Missing(Profile p, BuildBlueprint guide)
    {
        if(guide.UniqueDependencies.Count==0)return [];
        var names=new List<string>();
        // A Unique in a closed slot does nothing for the build.
        foreach(var slot in Rules.InUse(p))
            if(p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop &&
               p.ReadSlot(slot) is {Rarity:"Unique",Unidentified:false} item)names.Add(item.Name);
        return guide.UniqueDependencies.Where(entry=>!names.Any(name=>Names(entry,name))).ToArray();
    }

    internal static bool Compatible(Profile p, BuildBlueprint? guide) =>
        guide is {Verified:true,HasData:true} && (guide.Class=="" || p.Class!="") &&
        (guide.Ascendancy=="" || p.Ascendancy!="") && guide.DetectConflicts(p).Count==0;

    internal static (int Total,string Owner,int Bonus) Requirement(Profile p,string key){
        int total=0,bonus=0;
        string owner="";
        if(!Rules.GemsFree(p))foreach(var skill in p.Skills){
            int need=skill.Required(key);
            if(need>total){total=need;owner=skill.Name;}
        }
        foreach(var slot in Rules.InUse(p)){
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.ReadSlot(slot) is not {Unidentified:false} item)continue;
            int need=Rules.Asked(p,item,slot).GetValueOrDefault(key);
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
            foreach(var key in Item.Res.Where(k=>p.Totals.ContainsKey(k)&&p.Totals[k]<p.CapOf(k))
                    .OrderByDescending(k=>p.CapOf(k)-p.Totals[k]))
                priorities.Add($"+{p.CapOf(key)-p.Totals[key]}% {ChatDraft.StatName(key)}");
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
            .Concat(guide.PrimarySkills.Where(name=>!p.Skills.Any(g=>!g.Support&&Gem.Same(g.Name,name))))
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
    internal static bool Loses(Profile p,string key,int total,int after,bool reserve=true){
        if(after>=total || after-(p.Estimated && reserve?Reserve:0)>=p.CapOf(key))return false;
        return total>=p.CapOf(key) || 100-after>=MoreDamage*(100-total);
    }
    // An unread line hides a resistance only when it speaks of resistances, and then only the ones it means.
    // What an item that comes off as well is known to give is lost for certain, whatever the two others say.
    internal static HashSet<string> Hidden(Profile p,Item worn,Item next,Item? falls){
        Item[] both=[worn,next];
        if(!both.Any(i=>i.Unknown.Any(l=>l.Contains("Resist",StringComparison.OrdinalIgnoreCase))))return [];
        return [..both.SelectMany(i=>SheetEffect.Unclear(i,p)).Where(k=>!(falls?[k]>0))];
    }
    // What one swap leaves open, with what else comes off. Empty when no recorded total speaks against it.
    internal static string Hole(Profile p,Item next,string slot,bool reserve=false){
        if(p.ReadSlot(slot) is not Item worn || next.Unidentified)return "";
        var other=HandSwap.Falls(p,next,slot);var hidden=Hidden(p,worn,next,other);
        double Change(string key)=>Rules.Own(p,next,slot,key)-Rules.Own(p,worn,slot,key)-(other?[key]??0);
        return Tell(p,Gaps(p,Change,reserve,k=>!hidden.Contains(k)),reserve:reserve);
    }
    // 1.23.9. Every Resistance a swap takes too low. With only the first one told, the player repaired it and met the next one with the next copy.
    internal static List<(string Key,int Total,int After)> Gaps(Profile p,Func<string,double> change,bool reserve,Func<string,bool>? asked=null,bool together=false){
        var list=new List<(string,int,int)>();
        foreach(string key in Item.Res){
            if(asked?.Invoke(key)==false || !Known(p,key))continue;
            int total=p.Totals[key],after=(int)Math.Floor(total+change(key));
            if(Loses(p,key,total,after,reserve) && !Shifted(p,key,change,together))list.Add((key,total,after));
        }
        return list;
    }
    // One sentence for all of them, the widest gap first.
    internal static string Tell(Profile p,IReadOnlyCollection<(string Key,int Total,int After)> gaps,bool together=false,bool reserve=true){
        var rows=gaps.OrderByDescending(g=>Math.Min(g.Total,p.CapOf(g.Key))-g.After).ToArray();
        return rows.Length==0?"":rows.Length==1?Describe(p,rows[0].Key,rows[0].Total,rows[0].After,together,reserve):
            Words.ResistanceLosses([..rows.Select(g=>(ChatDraft.StatName(g.Key).Replace(" Resistance","").TrimEnd('%',' '),g.Total,g.After))],together,p.Estimated && reserve);
    }
    // Below the cap a loss is also no harm by itself when the same swap lifts the weakest element and the total stays.
    internal static bool Shifted(Profile p,string key,Func<string,double> change,bool together=false){
        if(!together && Repaid(p,change))return true;
        if(key=="Chaos res" || p.Totals.GetValueOrDefault(key)>=p.Cap || !Item.Res[..3].All(k=>Known(p,k)))return false;
        double Now(string k)=>Math.Min(p.CapOf(k),p.Totals[k]);
        double Then(string k)=>Math.Min(p.CapOf(k),p.Totals[k]+change(k));
        return Item.Res[..3].Min(Then)>=Item.Res[..3].Min(Now) && Item.Res[..3].Sum(Then)>=Item.Res[..3].Sum(Now);
    }
    // 1.22.0. The same swap may give back more than it takes. Then the loss alone does not decide and the answer of the model stands.
    // Counted as hits survived, on average over the three elements and Chaos, with Life and Energy Shield as one pool.
    // The weakest element must not become a hole, by the same measure that makes a loss large. Only a confirmed sheet is good enough for this.
    // This holds for a Resistance at the cap too, by the decision of the player. Two items worn together keep the stricter rule.
    static bool Repaid(Profile p,Func<string,double> change){
        if(p.Estimated || !Item.Res.All(k=>p.Totals.ContainsKey(k)))return false;
        double Now(string k)=>Math.Min(p.CapOf(k),p.Totals[k]);
        double Then(string k)=>Math.Min(p.CapOf(k),p.Totals[k]+change(k));
        if(100-Item.Res[..3].Min(Then)>=MoreDamage*(100-Item.Res[..3].Min(Now)))return false;
        double pool=p.Totals.GetValueOrDefault("Life")+p.Totals.GetValueOrDefault("ES"),more=change("Life")+change("ES");
        // Without the total a gain counts for nothing and a loss cannot be weighed.
        if(p.Totals.GetValueOrDefault("Life")<=0){if(more<0)return false;more=0;pool=1;}
        if(pool+more<=0)return false;
        return Math.Log((pool+more)/pool)+Item.Res.Average(k=>Math.Log((100-Now(k))/(100-Then(k))))>=0;
    }
    internal static string Describe(Profile p,string key,int total,int after,bool together=false,bool reserve=true){
        string stat=ChatDraft.StatName(key);
        if(p.Estimated && reserve)return Words.ConfirmResistanceLoss(stat,total,after);
        return total>=p.CapOf(key)?Words.RecoverResistanceCap(stat,total,after,p.CapOf(key)-after,together):Words.RecoverResistanceLoss(stat,total,after,together);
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
        bool partial=old.Unsettled || next.Unsettled;
        bool stale=p.Estimated;
        // What leaves together with the worn item counts as well.
        var falls=HandSwap.Falls(p,next,slot);var hidden=ResistanceRisk.Hidden(p,old,next,falls);
        double Swap(string key)=>Rules.Own(p,next,slot,key)-Rules.Own(p,old,slot,key)-(falls?[key]??0);
        if(partial && !stale && ResistanceRisk.Gaps(p,Swap,true,k=>!hidden.Contains(k) && Swap(k)<0) is {Count:>0} open)
            return new([],[..open.Select(g=>g.Key)],ResistanceRisk.Tell(p,open));
        var gaps=new List<(string,int,int)>();
        foreach(string key in Item.Attr.Concat(Item.Res)){
            double delta=Swap(key);
            if(delta==0)continue;
            if(partial && delta<0 && guard=="")guard=Words.English?$"Verify {ChatDraft.StatName(key)} before swapping. Some modifiers are unreadable.":$"Bazı modlar okunamadı. Takmadan önce {ChatDraft.StatName(key)} değerini doğrula.";
            if(stale||partial||!p.Totals.TryGetValue(key,out int total)||delta!=Math.Truncate(delta)){
                unknown.Add(key);continue;
            }
            int after=total+(int)delta;
            changes.Add(new(key,total,after));
            if(Item.Res.Contains(key) && ResistanceRisk.Loses(p,key,total,after) && !ResistanceRisk.Shifted(p,key,Swap))gaps.Add((key,total,after));
        }
        if(guard=="")guard=ResistanceRisk.Tell(p,gaps);
        return new(changes.ToArray(),unknown.ToArray(),guard){Unsure=partial};
    }
    // The totals after the swap for the request. Only a value that really cannot be told stays open. The guards above keep their own, stricter rule.
    internal static string Context(Profile p,string slot,Item next){
        if(For(p,slot,next).Unknown.Contains("slot"))return "slot unknown";
        var old=p.ReadSlot(slot)!;var falls=HandSwap.Falls(p,next,slot);
        var unclear=SheetEffect.Unclear(next,p);unclear.UnionWith(SheetEffect.Unclear(old,p));
        if(falls!=null)unclear.UnionWith(SheetEffect.Unclear(falls));
        var parts=new List<string>();
        foreach(string key in Item.Attr.Concat(Item.Res)){
            double delta=Rules.Own(p,next,slot,key)-Rules.Own(p,old,slot,key)-(falls?[key]??0);
            if(delta==0)continue;
            bool known=!unclear.Contains(key) && falls?.Unidentified!=true && ResistanceRisk.Known(p,key) && delta==Math.Truncate(delta);
            parts.Add(ChatDraft.StatName(key)+(known?$" {p.Totals[key]}->{p.Totals[key]+(int)delta}":" ?"));
        }
        // The line with the recorded totals already says when they are estimated. Repeating it made the model answer that information is missing.
        return string.Join(", ",parts);
    }
}
