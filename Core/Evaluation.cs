namespace Lens;

public enum Evidence { Conditional, Missing, Verified }

public static class Evaluation {
    // Resolve facts first. Do not guess a second hand, a vendor purchase, a price or a skill interaction.
    // Retained for compatibility tests of pre-1.2 comparisons. The application uses Facts only.
    public static LootReply? Local(Profile p,Item item)=>Check(p,item,true);
    public static LootReply? Facts(Profile p,Item item)=>Check(p,item,false);
    static LootReply? Check(Profile p,Item item,bool legacy){
        if(item.Vendor)return null;
        LootReply Result(string code,string reason,Evidence certainty=Evidence.Verified,string gain="",string loss="")=>
            new(item.Name,code,reason,gain,loss){Candidate=1,Local=true,Evidence=certainty};
        if(item.Unidentified)return Result("IDENTIFY",Words.MissingModifiersIdentifyAndCopy,Evidence.Missing);
        if(p.EffectiveLevel>0 && item.Level>p.EffectiveLevel)
            return Result("LEVEL",Words.RequiresLevelRecordedLevel(item.Level,p.EffectiveLevel));
        string[] slots=Slots.For(item.Kind);
        if(slots.Length!=1 || !Slots.Shared(slots[0]))return null;
        string slot=slots[0];
        if(!p.Gear.TryGetValue(slot,out string? raw) || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)return null;
        if(raw==item.Raw && Rules.ClosedBy(p,slot)!=null)return null;
        if(raw==item.Raw)return Result("MATCH",Words.MatchesTheRecordedNoGear(slot));
        if(!legacy)return null;
        if(item.Rarity is not ("Magic" or "Rare") || item.Corrupt || item.Sockets!=0 || item.Unknown.Count!=0 ||
           item.Kind is not ("Boots" or "Helmet" or "Gloves" or "Body" or "Belt") || p.EffectiveLevel==0)return null;
        var old=p.At(slot)!;
        if(old.Rarity!=item.Rarity || old.Base!=item.Base || old.Unidentified || old.Corrupt || old.Sockets!=0 ||
           old.Quality!=item.Quality || old.Unknown.Count>0 || old.Level!=item.Level ||
           old.Needs.Count!=item.Needs.Count || old.Needs.Any(x=>item.Needs.GetValueOrDefault(x.Key)!=x.Value))return null;
        // Only an isolated improvement in an already used stat can be conclusive.
        string? stat=null;
        foreach(var k in item.Stats.Keys.Union(old.Stats.Keys)){
            if(item[k]==old[k])continue;
            if(stat!=null || k is not ("Life" or "Move %") || k=="Move %" && slot!="Boots")return null;
            stat=k;
        }
        if(stat==null || stat=="Life" && (p.Estimated || p.Totals.GetValueOrDefault("Life")<=1))return null;
        if(p.Sources.Values.Contains(AutoGear.Drop) || new BuildIntent(p).Conflict)return null;
        double delta=item[stat]-old[stat];
        string amount=$"{Math.Abs(delta):0.##}"+(stat=="Life"?" Life":"% Movement Speed");
        return delta>0 ? Result("TAK",Words.EquipInsteadOfInOnly(slot,old.Name,item.Name,amount),Evidence.Verified,amount,Words.None)
            : Result("KORU",Words.KeepInOnlyChangeLose(slot,old.Name,amount),Evidence.Verified,Words.None,amount);
    }

    public static LootReply[] Resolve(Profile p,IReadOnlyList<Item> items,string answer){
        return Validate(p,items,BatchPrompt.Parse(items,answer));
    }
    internal static LootReply[] Validate(Profile p,IReadOnlyList<Item> items,LootReply[] rows){
        if(rows.Any(r=>r.Unreadable))return rows;
        var seen=new HashSet<string>();
        var conflict=new HashSet<string>();
        for(int j=0;j<rows.Length;j++){
            var row=BatchPrompt.Verify(p,items,rows[j],out string slot) with {Slot=slot};
            // An item that stays off takes no slot from the next one. It is told its own reason below.
            if(row.Verdict is "TAK" or "GİY" or "BUY" or "TEMP" or "VALUE" && row.Slot!="" && rows.Length>1 && Loadout.Blocker(p,items[row.Candidate-1],row)=="" && !seen.Add(row.Slot))
                conflict.Add(row.Slot);
            rows[j]=row;
        }
        for(int j=0;j<rows.Length;j++)
            if(conflict.Contains(rows[j].Slot))rows[j]=rows[j] with{Verdict="KONTROL",Evidence=Evidence.Missing,
                Reason=Words.MultipleRecommendationsForASingle(rows[j].Slot),Gains="",Losses=""};
        return Loadout.Validate(p,items,rows);
    }
}
