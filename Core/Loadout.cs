namespace Lens;

// Only evaluate an explicit, non-conflicting set of swaps. Never write this projection to Gear.
internal static class Loadout {
    static bool Positive(LootReply r)=>r.Slot!="" && r.Verdict is "BUY" or "TEMP" or "VALUE" or "TAK" or "GİY";
    // What no Attribute, level or other find makes up for. Told before anything that time solves, or the card would say
    // "keep it until then" about an item that stays off even then.
    internal static string Lasting(Profile p,Item next,string slot)=>Protected(p,next,slot) is {Length:>0} core?core:
        // A hand that is not free is the first thing to say.
        HandSwap.Taken(p,next,slot) is {Length:>0} taken?taken:Rules.Final(p,next,slot);
    // A Unique the guide needs, also when it would only stop working because its slot is closed.
    static string Protected(Profile p,Item next,string slot){
        if(p.TargetBuild is not {UniqueDependencies.Count:>0} guide || !BuildProgress.Compatible(p,guide))return "";
        var lost=new[]{p.ReadSlot(slot),HandSwap.Falls(p,next,slot)}.FirstOrDefault(i=>i!=null && BuildProgress.IsCore(guide,i) && !string.Equals(i.Name,next.Name,StringComparison.OrdinalIgnoreCase));
        return lost==null?"":Words.English?$"Keep {lost.Name} equipped. Your guide requires it.":$"{lost.Name} rehberinde gerekli. Çıkarma.";
    }
    // Why a single swap does not work. Empty when nothing known speaks against it.
    internal static string Blocker(Profile p,Item next,LootReply row){
        // What nothing makes up for comes before a hole that other gear can close, or the card would send the player to fill it for nothing.
        if(Lasting(p,next,row.Slot) is {Length:>0} lasting)return lasting;
        // Two items leave at once, so the sentence names the other one as well.
        if(HandSwap.Guard(p,next,row.Slot) is {Length:>0} hands)return hands;
        var projected=SwapProjection.For(p,row.Slot,next);
        return projected.Guard!="" && !(projected.Unsure && row.Certainty!=null)?projected.Guard:Rules.Guard(p,next,row.Slot);
    }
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
            if(Positive(row))blocker=Blocker(p,next,row);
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
    internal static string? Combined(Profile p,IReadOnlyList<Item> items,LootReply[] rows){
        bool firm=rows.All(r=>r.Certainty!=null);
        var next=rows.ToDictionary(r=>r.Slot,r=>items[r.Candidate-1]);
        // A new weapon for both hands empties the other one, also when that hand was to get something new.
        string main="Main "+p.Set,off="Off "+p.Set;var gone=new Dictionary<string,Item>();
        if(next.TryGetValue(main,out var weapon)){
            if(next.TryGetValue(off,out var second) && !HandSwap.Together(weapon.Kind,second.Kind))return Words.HandIsTaken(weapon.Name,second.Name);
        }
        foreach(var (slot,item) in next){
            // Two finds can close a slot for each other as well.
            if(Rules.Closes(item,slot) is {Length:>0} closed && next.TryGetValue(closed,out var shut))return Words.SlotIsClosed(item.Name,closed,shut.Name);
            if(HandSwap.Falls(p,item,slot) is Item other && HandSwap.Freed(p,item,slot) is var freed && !next.ContainsKey(freed))gone[freed]=other;
        }
        if(Fit.Stops(p,next,gone.Keys) is {Length:>0} idle)return Words.WrongWeapon(idle,(next.GetValueOrDefault(main)??next.GetValueOrDefault(off))!.Kind);
        double Change(string key)=>next.Sum(pair=>Rules.Own(p,pair.Value,pair.Key,key)-Rules.Own(p,p.ReadSlot(pair.Key),pair.Key,key))-gone.Values.Sum(i=>i[key]);
        var planned=Rules.InUse(p).Where(s=>!gone.ContainsKey(s)).Select(s=>next.GetValueOrDefault(s)??p.ReadSlot(s)).OfType<Item>().ToArray();
        var halts=new List<Halt>();
        foreach(var key in Item.Attr){
            double difference=Change(key);
            bool changed=gone.Values.Any(i=>i[key]>0) || difference!=0 || next.Any(pair=>pair.Value[key]!=p.ReadSlot(pair.Key)![key] ||
                pair.Value.Needs.GetValueOrDefault(key)!=p.ReadSlot(pair.Key)!.Needs.GetValueOrDefault(key));
            if(!changed)continue;
            string stat=ChatDraft.StatName(key);
            // Totals carried over a confirmed swap count here as they do for one item. They were skipped, so two swaps could switch off a third item.
            if(!p.Totals.TryGetValue(key,out var total) || (firm?!ResistanceRisk.Known(p,key):p.Estimated)){
                if(!firm && (difference<0 || next.Any(x=>x.Value[key]<p.ReadSlot(x.Key)![key])))
                    return Words.ConfirmCurrentBeforeEquippingTogether(stat);
                continue;
            }
            var after=total+difference;
            halts.AddRange(Halt.Of(p,key,total,total,after,planned));
        }
        if(halts is [{Who.Length:1} only])return only.Skill?Words.EquippingTogetherLeavesNeeds(only.Left,ChatDraft.StatName(only.Key),only.Who[0],only.Need):
            Words.TogetherHasExcludingItsOwn(only.Who[0],only.Left,ChatDraft.StatName(only.Key),only.Need);
        if(halts.Count>0)return Words.WornTogether+Words.Halted(halts,0);
        // Unreadable rows with a loss were already held one by one. Known differences still add up.
        foreach(string key in Item.Res){
            if(!ResistanceRisk.Known(p,key))continue;
            int total=p.Totals[key];
            int after=(int)Math.Floor(total+Change(key));
            if(ResistanceRisk.Loses(p,total,after,!firm) && !ResistanceRisk.Shifted(p,key,Change,true))return ResistanceRisk.Describe(p,key,total,after,true,!firm);
        }
        return null;
    }
}
