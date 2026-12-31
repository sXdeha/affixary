namespace Lens;

public record Finding(int Score,string Summary,string Slot,string Goal){
    // Below this a finding only says that a record is missing.
    public const int Problem=35;
    public string Severity=>Score>=90?Words.Critical:Score>=65?Words.High:Score>=Problem?Words.Medium:Words.Check2;
}

public sealed record BuildHealth(Diagnosis Report,Finding[] Findings,string Target,string TargetSlot,bool Estimated){
    public BuildProgress? Progress {get;init;}
    public IReadOnlyDictionary<string,string> Targets {get;init;}=new Dictionary<string,string>();
    public static BuildHealth Analyze(Profile p){
        var intent=new BuildIntent(p);
        var report=BuildDoctor.Run(p);
        var issues=new List<Finding>();
        var gap=report.Defences.Where(r=>r.Missing>0 && r.Name!="Chaos res").OrderByDescending(r=>r.Missing).FirstOrDefault()
            ??report.Defences.FirstOrDefault(r=>r.Missing>0);
        string need=gap==null || !intent.ConfirmedSheet?"Elemental Resistance":ChatDraft.StatName(gap.Name);
        bool Confirmed(string slot)=>p.Sources.GetValueOrDefault(slot)!=AutoGear.Drop;
        var targets=LiveBuild.SlotsFor(p).ToDictionary(slot=>slot,slot=>intent.Target(p,slot,need));
        var known=report.Priorities.Where(x=>Confirmed(x.Slot)).Select(x=>(row:x,item:p.ReadSlot(x.Slot)!)).ToArray();
        string Slot(string slot)=>slot.StartsWith("Off ")?"Off Hand":slot.StartsWith("Main ")?"Main Hand":slot;
        string Protected(Item i){
            var loss=report.Defences.Where(d=>i[d.Name]>0 && (d.Total==null || d.Total-i[d.Name]<d.Cap))
                .OrderByDescending(d=>i[d.Name]).FirstOrDefault();
            var weights=Item.Attr.Where(k=>i[k]>0).OrderByDescending(k=>i[k]).Select(k=>$"{i[k]} {ChatDraft.StatName(k)}").ToList();
            string note=loss==null?"":Words.TryToKeep(i[loss.Name],ChatDraft.StatName(loss.Name));
            if(weights.Count>0)note+=Words.CheckRequirementsWithout(string.Join(", ",weights));
            return note;
        }
        string Goal(string slot,Item item,string stat){
            string search=intent.Target(p,slot,stat);
            return Words.LookForOn(Slot(slot),search)+Protected(item);
        }
        foreach(var h in p.Held)issues.Add(new(96,Words.HeldRecord(h.Slot,h.Name),h.Slot,Words.HeldRecordHelp));
        if(intent.Conflict)issues.Add(new(101,Words.MainSkillConflictsWithPlan,"",Words.VerifyTheMainSkillIn));
        if(p.Caster && p.MainSpell==null)issues.Add(new(33,Words.SpellTypeUnknown,"",Words.SpellTypeHelp));
        if(!p.PlanPending && p.Scoring=="")issues.Add(new(36,Words.PlanKindMissing,"",Words.PlanKindHelp));
        if(p.Skills.All(g=>g.Support))issues.Add(new(33,Words.NoActiveSkillRecorded,"",Words.AddYourSkillInLive));
        if(!known.Any(x=>x.row.Slot=="Main "+p.Set)){
            var slot="Main "+p.Set;
            issues.Add(new(34,Words.MainHandNotConfirmed,slot,Words.PressCtrlCOnYour+targets[slot]+"."));
        }
        foreach(string key in Item.Attr){
            var (required,owner,bonus)=BuildProgress.Requirement(p,key);
            if(required==0)continue;
            string name=ChatDraft.StatName(key);
            string detail=Words.Needs(owner,required-bonus,name)+(bonus>0?Words.ExcludeTheItemSOwn(bonus):"");
            if(!intent.ConfirmedSheet || !p.Totals.TryGetValue(key,out var total)){
                issues.Add(new(32,Words.VerifyTotal(name,owner),"",detail+Words.UpdateTotalsInLiveBuild));
            }else if(total<required){
                issues.Add(new(100,Words.NeedsMorePoints(name,owner,required-total),"",detail+Words.CheckRingOrAmuletBonuses));
            }else if(known.Any(x=>x.item[key]>total-required)){
                issues.Add(new(38,Words.LowMarginSpare(name,total-required),"",detail+Words.YouCanLoseAtMost(total-required)));
            }
        }
        if(!intent.ConfirmedSheet && report.Defences.Any(r=>r.Total!=null))
            issues.Add(new(34,Words.ResistanceTotalsEstimated,"",Words.ConfirmUncappedResistanceTotalsIn));
        // Only a confirmed character sheet can supply a cap deficit.
        foreach(var r in report.Defences.Where(r=>intent.ConfirmedSheet && r.Missing>0)){
            int deficit=r.Missing!.Value;
            bool chaos=r.Name=="Chaos res";
            int score=chaos?Math.Min(63,36+deficit/3):deficit>=40?90+Math.Min(8,deficit/10):deficit>=20?65+deficit/3:36+deficit;
            string stat=ChatDraft.StatName(r.Name);
            var pick=known.Where(x=>Slots.Shared(x.row.Slot) && x.item.Rarity!="Unique" && !x.item.Unidentified)
                .OrderByDescending(x=>(x.item.Kind=="Boots" && x.item["Move %"]==0?32:0)+
                    (x.item[r.Name]==0?20:0)-x.row.Fit.Rank/2-x.item[r.Name]-
                    (BuildFit.Unscored(p,x.item)!=null?25:0)).FirstOrDefault();
            var target=pick.item==null?Words.LookForMorePointsOf(stat,deficit):Goal(pick.row.Slot,pick.item,stat);
            issues.Add(new(score,Words.PointsShort2(stat,r.Total,deficit),pick.row?.Slot??"",target));
        }
        foreach(var (row,i) in known){
            string slot=row.Slot;
            if(intent.Conflict && !Slots.Shared(slot))continue;
            if(row.Fit.Grade=="Off build"){
                issues.Add(new(99,Slot(slot)+Words.ConflictsWithYourPlan,slot,p.Blade?Words.FindADaggerForBlade:p.Bow?Words.UseABowAndQuiver:row.Fit.Target));
                continue;
            }
            if(i.Unidentified || i.Rarity=="Unique")continue;
            if(i.Weapon && !p.Casting && (i.Rate==0 || i["APS"]<=0)){
                issues.Add(new(33,Slot(slot)+Words.HasNoWeaponDPSData,slot,Words.CopyTheFullWeaponText));continue;
            }
            if(i.Kind=="Boots" && i["Move %"]==0 && !i.Unknown.Any(l=>l.Contains("Movement Speed",StringComparison.OrdinalIgnoreCase))){
                issues.Add(new(p.Focus=="Hareket"?84:62,Words.BootsLackMovementSpeed,slot,Goal(slot,i,need)));continue;
            }
            if(i.Weapon && !p.Casting && i.Rate>0){
                var other=known.FirstOrDefault(x=>x.row.Slot==p.Partner(slot)).item;
                bool behind=p.Blade && other?.Kind=="Dagger" && other.Rate>0 && i.Rate<.75*other.Rate;
                if(behind || row.Fit.Grade is "Limited" or "Weak"){
                    var detail=string.Format(Words.Culture,behind?"{0:0.#} / {1:0.#} Weapon DPS":"{0:0.#} Weapon DPS",i.Rate,other?.Rate);
                    issues.Add(new(p.Focus=="Hasar"?88:behind?83:70,Words.Weak2(Slot(slot),i.Kind,detail),slot,
                        Words.FindAAboveWeaponDPS(Slot(slot),i.Rate,i.Kind)));
                }
                continue;
            }
            // A good offensive ring may still be the easiest place to improve defences.
            // Describe the tradeoff without treating missing sheet data as a deficit.
            if(i.Kind is "Ring" or "Belt" or "Gloves" or "Helmet" or "Body" && BuildFit.Unscored(p,i)==null &&
               i["Life"]==0 && i["Life %"]==0 && Item.Res.Take(3).All(k=>i[k]==0)){
                issues.Add(new(row.Fit.Grade=="Weak"?58:39,Words.LacksLifeAndElementalResistance(Slot(slot)),slot,Goal(slot,i,need)));
                continue;
            }
            // Spells and minions take their damage from the modifiers of the weapon, not from its hits.
            if(p.Casting && slot=="Main "+p.Set && i.Weapon && DamageSense.Lacks(p,i)){
                issues.Add(new(p.Focus=="Hasar"?88:68,Words.WeaponAddsNoDamage(i.Name,p.Summoner),slot,Goal(slot,i,need)));continue;
            }
            if(row.Fit is {Partial:false,Grade:"Limited" or "Weak"} && Slots.Shared(slot))
                issues.Add(new(row.Fit.Grade=="Weak"?58:40,Words.ContributesLittleToYourPlan(Slot(slot),i.Name),slot,Goal(slot,i,need)));
        }
        if(DamageSense.Bare(p))issues.Add(new(p.Focus=="Hasar"?72:44,Words.NoAddedDamage,"",Words.NoAddedDamageHelp));
        if(report.Inferred>0)issues.Add(new(32,Words.InferredGearRecords(report.Inferred),"",Words.ConfirmSlotsByCopyingEquipped));
        if(report.Missing.Count>0)issues.Add(new(31,Words.UnrecordedSlots2(report.Missing.Count),report.Missing[0],Slot(report.Missing[0])+Words.NeedsAnEquippedItemCopy2));
        if(report.Defences.Any(r=>r.Total==null))issues.Add(new(30,Words.MissingResistanceTotals,"",Words.EnterMissingResistanceValuesIn));
        var progress=BuildProgress.Analyze(p);
        if(progress.Conflicts.Length>0)
            issues.Add(new(67,progress.Conflicts[0],"",Words.English?"Check the guide against your character.":"Rehberi karakterinle karşılaştır."));
        if(progress.Trusted && progress.Unconfirmed.Length>0)
            issues.Add(new(35,(Words.English?"Unconfirmed: ":"Kayıtlarda görünmüyor: ")+progress.Unconfirmed[0],"",
                Words.English?"Check the active gear and skill records.":"Aktif ekipman ve skill kayıtlarını kontrol et."));
        var sorted=issues.OrderByDescending(f=>f.Score).ToArray();
        return new(report,sorted,sorted.FirstOrDefault()?.Goal??Words.NoUrgentGapsCompareNew,sorted.FirstOrDefault()?.Slot??"",p.Estimated && report.Defences.Any(r=>r.Total!=null)){Targets=targets,Progress=progress};
    }
    public (string Why,string Goal) Guidance(Profile p,Priority row){
        var i=p.ReadSlot(row.Slot)!;
        if(p.Sources.GetValueOrDefault(row.Slot)==AutoGear.Drop)
            return (Words.ThisSlotChangeWasInferred,Words.ConfirmEquippedGearWithCtrl);
        if(i.Unidentified)return (Words.ModifiersUnknown,Words.IdentifyAndCopyAgain);
        var issue=Findings.FirstOrDefault(x=>x.Slot==row.Slot);
        if(issue!=null)return (issue.Summary,issue.Goal);
        if(i.Rarity=="Unique" || row.Fit.Partial)
            return (Words.SomeEffectsAreUnscored,Words.CheckSpecialEffectsAndSkill);
        string hint=Targets.GetValueOrDefault(row.Slot,row.Target);
        return (Words.NoUrgentChangeIndicatedBy,Words.Target+hint+".");
    }
    public LootReply Card()=>new("Build Health","HEALTH",string.Join("\n",Findings.Take(3).Select(x=>x.Severity+"   ·   "+x.Summary))+
        (Estimated?Words.NEstimatedTotals:""),Target,""){Doctor=true};
}
