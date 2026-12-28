namespace Lens;

public record Advice(string Action,string Why,string Slot)
{
    public string Headline(Profile p,IReadOnlyList<Result> results){
        // Separate the swap from the fate of an item with an unknown effect.
        if(Action!="REVIEW" || p.PlanPending)return Action;
        var active=results.Where(r=>Slots.Shared(r.Slot)||Slots.Set(r.Slot)==p.Set).ToArray();
        return active.Length>0 && active.All(r=>r.Blocked && r.Verdict=="KEEP CURRENT" &&
            r.Current!=null && p.Sources.GetValueOrDefault(r.Slot)!=AutoGear.Drop)?"KEEP CURRENT":Action;
    }
    public bool Recycle=>Action is "SELL" or "DISENCHANT" or "SALVAGE";
}
public static class SmartLoot
{
    // One decision across all usable slots. Never discard a second ring or an inactive weapon.
    public static Advice Decide(Profile p,IReadOnlyList<Result> results,bool gold=false){
        var rows=results.Where(r=>Slots.Shared(r.Slot)||Slots.Set(r.Slot)==p.Set).ToList();
        var best=rows[0];
        var i=best.Next;
        Advice Pick(string action,string why)=>new(action,why,best.Slot);
        var worn=p.Gear.FirstOrDefault(e=>e.Value==i.Raw);
        if(worn.Key!=null && p.Sources.GetValueOrDefault(worn.Key)==AutoGear.Drop)
            return new("REVIEW",worn.Key+Words.IsInferredConfirmEquippedGear,worn.Key);
        if(worn.Key!=null)return new("WORN",worn.Key+Words.MatchesTheRecordedItem,worn.Key);
        if(i.Unidentified)return Pick("IDENTIFY",Words.IdentifyBeforeComparingOrRecycling);
        if(p.PlanPending)return Pick("REVIEW",best.Current==null?Words.NeedSlot:Words.PlanRequired);
        if(p.TargetBuild is {HasData:true} tb && BuildProgress.IsCore(tb,i))
            return Pick("STASH",Words.English?"Target Build unique dependency: keep for target build transition.":"Hedef Build için zorunlu Unique bağımlılığı: build geçişi için sakla.");
        if(i.Rarity=="Unique" || i.Corrupt || i.Special)
            return Pick("STASH",Words.SpecialItemReviewItsEffects);
        // A positive retention decision is safe even when part of the item is unreadable.
        // Never recommend recycling an item whose unsupported effects have no upper bound.
        // A slot without a recorded item cannot vouch for a granted skill. EQUIP already means that its own slot has no open question.
        string? unscored=rows.Any(r=>r.Verdict=="EQUIP")?null:rows.Select(r=>BuildFit.Unscored(p,i,r.Current)).FirstOrDefault(x=>x!=null);
        if(unscored!=null || i["Elemental"]>0){
            string detail=unscored??Words.ElementalDamageSplitUnavailable;
            if(rows.Any(r=>r.Fit>=55 || r.Gap>=2))
                return Pick("STASH",Words.PotentialUpgradeCheck+detail);
            return Pick("REVIEW",Words.Unscored+detail);
        }
        if(p.Undo.Any(x=>x.Before==i.Raw))return Pick("STASH",Words.PreviousGearKeepUntilThe);
        bool compatible=BuildFit.Matches(p,i);
        if(compatible){
            var good=rows.FirstOrDefault(r=>r.Verdict=="EQUIP"&&p.Sources.GetValueOrDefault(r.Slot)!=AutoGear.Drop);
            if(good!=null)return new("EQUIP",good.Slot+"   /   "+good.Summary,good.Slot);
            var conditional=rows.FirstOrDefault(r=>!r.Blocked && r.Verdict=="CHECK" && r.WorstGap>=2 &&
                r.Current!=null && BuildFit.Unscored(p,r.Current,i)==null && r.Current["Elemental"]==0 &&
                r.Next.Weapon && r.Current.Kind==r.Next.Kind && r.Next.Rate>r.Current.Rate &&
                p.Sources.GetValueOrDefault(r.Slot)!=AutoGear.Drop &&
                r.Warnings.All(w=>w.StartsWith("Check gems at ")||w.StartsWith("Loses ")||w.StartsWith("Check ")));
            if(conditional!=null)return new("CHECK UPGRADE",conditional.Slot+"   /   "+conditional.Reason,conditional.Slot);
            foreach(var row in rows){
                var current=row.Current;
                if(current==null)return new("REVIEW",row.Slot+Words.NeedsAnEquippedItemCopy,row.Slot);
                if(p.Sources.GetValueOrDefault(row.Slot)==AutoGear.Drop)
                    return new("REVIEW",row.Slot+Words.IsInferredVerifyEquippedGear,row.Slot);
                if(BuildFit.Unscored(p,current,i) is string held)return new("REVIEW",row.Slot+Words.Unscored2+held,row.Slot);
                if(current.Rarity=="Unique" || current.Unidentified)
                    return new("REVIEW",row.Slot+Words.HasAUniqueOrUnidentified,row.Slot);
            }
            var gain=rows.OrderByDescending(r=>r.Gap).First();
            if(gain.Gap>=2)return new("STASH",gain.Reason,gain.Slot);
            var close=rows.Where(r=>r.Conditional && (r.BestGap>=-2 || r.Build.High>=55))
                .OrderByDescending(r=>r.BestGap).FirstOrDefault();
            if(close!=null)return new("STASH",close.Slot+Words.MayDependOnConditionalEffects,close.Slot);
            if(rows.Any(r=>r.Gap>=-2 && r.Fit>=35 || r.Fit>=65 && r.Gap>=-5))return Pick("STASH",Words.AStrongOrSimilarAlternative);
            if(rows.Any(r=>r.Build.Partial || r.Current!["Elemental"]>0))return Pick("REVIEW",Words.MissingDataForAReliable);
        }
        if(i.Raw.Contains("(rune)") || i.Raw.Contains("(enchant)") || i.Sockets>=3 || i.Quality>20)
            return Pick("REVIEW",Words.CheckSocketContentsAndSpecial);
        // High item level or rarity alone is not a stash reason; protect only concrete high-value modifiers.
        if(i.Stats.Any(t=>t.Key.EndsWith(" levels") && t.Value>0) || i["Move %"]>=25 || i["Item rarity %"]>=20 ||
           i["Spirit"]>=30 || Item.Res.Sum(k=>i[k])>=45 || i["Life"]>=80)
            return Pick("STASH",Words.MaySuitAnotherBuildNo);
        if((i.Armour || i.Weapon) && (i.Sockets>0 || i.Quality>0))
            return Pick("SALVAGE",i.Sockets>0?Words.SocketsCheckContentsBeforeSalvage(i.Sockets):Words.UseTheSalvageBenchFor(i.Quality));
        if(i.Sockets!=0 || i.Quality!=0)return Pick("REVIEW",Words.SpecialBaseOrQualityCheck);
        if(!gold && i.Rarity is "Magic" or "Rare" && compatible && rows.All(r=>r.BestGap < -2) && rows.Any(r=>r.Conditional))
            return Pick("DISENCHANT",best.Slot+Words.RemainsStrongerEvenInThe);
        if(!gold && i.Rarity is "Magic" or "Rare")
            return Pick("DISENCHANT",i.Rarity=="Rare"?Words.WeakRarePrioritizeRegalShards:Words.WeakMagicPrioritizeTransmutationShards);
        return Pick("SELL",i.Rarity=="Normal"?Words.PlainBaseWithoutSocketsOr:Words.GoldFirstNoClearUpgrade);
    }
}

public record Priority(string Slot,string Name,Assessment Fit,string Reason,string Target,double Urgency);
public record Resistance(string Name,int Gear,int? Total,int Cap){
    public int? Missing=>Total==null?null:Math.Max(0,Cap-Total.Value);
}
public record Diagnosis(List<Priority> Priorities,List<Resistance> Defences,List<string> Missing,int Inferred);
public static class BuildDoctor
{
    public static Diagnosis Run(Profile p){
        var gear=p.Gear.Where(x=>Slots.Shared(x.Key)||Slots.Set(x.Key)==p.Set)
            .ToDictionary(x=>x.Key,x=>p.ReadSlot(x.Key)!);
        int floor=BuildFit.LevelFloor(p,gear);
        var res=Item.Res.Select(k=>new Resistance(k,(int)gear.Values.Sum(i=>i[k]),p.Totals.TryGetValue(k,out int n)?n:null,p.CapOf(k))).ToList();
        var gap=res.Where(x=>x.Missing>0 && !p.Estimated).OrderByDescending(x=>x.Missing).FirstOrDefault();
        var missing=Slots.All.Where(s=>(Slots.Shared(s)||Slots.Set(s)==p.Set)&&!gear.ContainsKey(s)
            && !(s.StartsWith("Off") && !p.Bow && !p.Blade && !p.Casting)).ToList();
        var priorities=new List<Priority>();
        var intent=new BuildIntent(p);
        foreach(var (slot,i) in gear){
            var fit=FitScale.Grade(p,gear,i,slot,floor,intent);
            // A low rank says nothing while part of the item is not counted.
            bool open=fit.Grade=="Unidentified" || fit.Partial && fit.Grade is "Weak" or "Limited";
            double rank=60-fit.Rank;
            string reason=open?"Review unscored effects":fit.Grade switch{
                "Off build"=>"Incompatible with selected skill",
                "Weak"=>"Low build fit","Limited"=>"Few useful modifiers",
                _=>"Compare only if better"
            };
            string target=fit.Target;
            if(fit.Grade=="Off build")rank=110;
            else if(open)rank=-60;
            else if(i.Kind=="Boots" && i["Move %"]==0){
                rank+=25;reason="No movement speed";target="Movement speed, life and resistances";
            }else if(i.Weapon && !p.Casting){
                if(fit.Rank<40){rank+=18;reason="Low weapon score";}
                target=$"Beat {i.Rate:0.#} weapon DPS with "+(p.Blade?"a fast dagger and extra chaos":p.Bow?"a fast bow and lightning":"a physical weapon");
            }else{
                string need=gap==null?"elemental resistance":gap.Name;
                target=i.Kind switch{
                    "Belt"=>"Life, "+need+" and charm slots",
                    "Amulet"=> (p.Caster?"Spell skill levels":p.Summoner?"Minion skill levels":p.Blade?"Melee skill levels":p.Bow?"Projectile skill levels":"Attack skill levels")+", life and "+need,
                    "Ring"=> (p.Caster?"Cast speed":p.Summoner?"Minion modifiers":p.Bow?"Added lightning":"Added attack damage")+", life and "+need,
                    "Gloves" or "Quiver" when !p.Casting=>(p.Bow?"Added lightning":p.Blade?"Added attack damage":"Added physical")+", attack speed and "+need,
                    _ when i.Weapon || i.Kind=="Focus"=>fit.Target,
                    _=>"Life, "+(p.Blade?"evasion or ES":p.Bow?"evasion":"defences")+" and "+need
                };
                if(gap!=null&&i[gap.Name]<=0){rank+=8;reason="No "+gap.Name+" on this item";}
            }
            var preserve=res.Where(x=>i[x.Name]>0 && (x.Total==null||x.Total-i[x.Name]<x.Cap))
                .OrderByDescending(x=>i[x.Name]).FirstOrDefault();
            if(preserve!=null)target+="   /   Keep "+i[preserve.Name]+"% "+preserve.Name;
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop){reason="Inferred swap. Verify slot";rank=-70;}
            priorities.Add(new(slot,i.Name,fit,reason,target,rank));
        }
        return new(priorities.OrderByDescending(x=>x.Urgency).ToList(),res,missing,
            gear.Keys.Count(k=>p.Sources.GetValueOrDefault(k)==AutoGear.Drop));
    }
}
