namespace Lens;

// Only evaluate an explicit, non-conflicting set of swaps. Never write this projection to Gear.
internal static class Loadout {
    static bool Positive(LootReply r)=>r.Slot!="" && r.Verdict is "BUY" or "TEMP" or "VALUE" or "TAK" or "GİY";
    internal static LootReply[] Validate(Profile p,IReadOnlyList<Item> items,LootReply[] rows){
        bool shop=items[0].Vendor;
        var guide=p.TargetBuild;
        bool core=BuildProgress.Compatible(p,guide);
        if(shop){
            for(int n=0;n<rows.Length;n++){
                var r=rows[n];
                if(!Positive(r))continue;
                var item=items[r.Candidate-1];
                var old=p.ReadSlot(r.Slot)!;
                if(item.Raw==old.Raw || item.Price!="" && item.Raw.StartsWith(old.Raw,StringComparison.Ordinal)
                   && VendorOffer.OnlyCost(item.Raw[old.Raw.Length..]))
                    rows[n]=r with{Verdict="PASS",Reason=Words.MatchesNoExtraBenefit(r.Slot),Gains=Words.None,Losses=Words.None};
            }
        }
        for(int n=0;n<rows.Length;n++){
            var row=rows[n];
            if(row.Candidate<1 || row.Candidate>items.Count)continue;
            var next=items[row.Candidate-1];
            string blocker="";
            if(row.Verdict is "SAT" or "PARÇALA" && core && BuildProgress.IsCore(guide!,next))
                blocker=Words.English?$"Keep {next.Name}. Your guide requires it.":$"{next.Name} rehberinde gerekli. Sakla.";
            if(Positive(row)){
                var current=p.ReadSlot(row.Slot);
                if(core && current!=null && BuildProgress.IsCore(guide!,current) && !string.Equals(current.Name,next.Name,StringComparison.OrdinalIgnoreCase))
                    blocker=Words.English?$"Keep {current.Name} equipped. Your guide requires it.":$"{current.Name} rehberinde gerekli. Çıkarma.";
                else {
                    var projected=SwapProjection.For(p,row.Slot,next);
                    if(projected.Guard!="" && !(projected.Unsure && row.Certainty!=null))blocker=projected.Guard;
                }
            }
            if(blocker!="")rows[n]=row with{Verdict="KONTROL",Evidence=Evidence.Missing,Reason=blocker,LocalGuard=blocker,ProtectFromSale=row.Verdict is "SAT" or "PARÇALA",TopPick=false};
        }
        var changes=rows.Where(Positive).ToArray();
        if(changes.Length>1 && Combined(p,items,changes) is string reason){
            for(int n=0;n<rows.Length;n++)if(Positive(rows[n]))
                rows[n]=rows[n] with{Verdict="KONTROL",Evidence=Evidence.Missing,Reason=reason,LocalGuard=reason,Gains="",Losses=""};
        }else if(shop && changes.Length>0){
            // The request orders recommendations by value. Keep candidate numbers even when the model reorders rows.
            int best=Array.IndexOf(rows,changes[0]);
            rows[best]=changes[0] with{TopPick=true};
            if(best>0){var top=rows[best];Array.Copy(rows,0,rows,1,best);rows[0]=top;}
        }
        return rows;
    }
    static string? Combined(Profile p,IReadOnlyList<Item> items,LootReply[] rows){
        bool firm=rows.All(r=>r.Certainty!=null);
        var next=rows.ToDictionary(r=>r.Slot,r=>items[r.Candidate-1]);
        var planned=LiveBuild.SlotsFor(p).Select(s=>next.GetValueOrDefault(s)??p.ReadSlot(s)).OfType<Item>().ToArray();
        foreach(var key in Item.Attr){
            double difference=next.Sum(pair=>pair.Value[key]-p.ReadSlot(pair.Key)![key]);
            bool changed=next.Any(pair=>pair.Value[key]!=p.ReadSlot(pair.Key)![key] ||
                pair.Value.Needs.GetValueOrDefault(key)!=p.ReadSlot(pair.Key)!.Needs.GetValueOrDefault(key));
            if(!changed)continue;
            string stat=ChatDraft.StatName(key);
            if(p.Estimated || !p.Totals.TryGetValue(key,out var total)){
                if(!firm && (difference<0 || next.Any(x=>x.Value[key]<p.ReadSlot(x.Key)![key])))
                    return Words.ConfirmCurrentBeforeEquippingTogether(stat);
                continue;
            }
            var after=total+difference;
            foreach(var gem in p.Skills)
                if(gem.Required(key)>after)return Words.EquippingTogetherLeavesNeeds(after,stat,gem.Name,gem.Required(key));
            foreach(var item in planned)
                if(item.Needs.TryGetValue(key,out int needed) && after-item[key]<needed)
                    return Words.TogetherHasExcludingItsOwn(item.Name,after-item[key],stat,needed);
        }
        // Unreadable rows with a loss were already held one by one. Known differences still add up.
        foreach(string key in Item.Res){
            if(!ResistanceRisk.Known(p,key))continue;
            int total=p.Totals[key];
            int after=(int)Math.Floor(total+next.Sum(pair=>pair.Value[key]-p.ReadSlot(pair.Key)![key]));
            if(ResistanceRisk.Loses(p,total,after,!firm))return ResistanceRisk.Describe(p,key,total,after,true,!firm);
        }
        return null;
    }
}
