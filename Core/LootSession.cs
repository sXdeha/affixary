namespace Lens;

public enum Outcome { Pending, Upgrade, Rejected, Conditional, Recorded }
public sealed class Inspection {
    public required string Name {get;init;}
    public required string Kind {get;init;}
    public bool Vendor {get;init;}
    public Outcome Outcome {get;internal set;}
    public DateTime When {get;internal set;}
    public string Label=>Outcome switch{
        Outcome.Upgrade=>Words.UpgradeFound,Outcome.Rejected=>Words.Rejected2,Outcome.Conditional=>Words.Conditional,
        Outcome.Recorded=>Words.SlotVerified,_=>Words.Pending3
    };
}

// The short index owns no profiles or model responses. Counters survive eviction, not a game restart.
public sealed class LootSession(Guid owner) {
    const int Limit=128;
    readonly Dictionary<(string Raw,bool Vendor),Inspection> recent=new();
    readonly Queue<(string Raw,bool Vendor)> order=new();
    readonly int[] counts=new int[5];
    readonly Queue<AutoChange> recorded=new();
    public int Total {get;private set;}
    public int Swaps {get;private set;}
    public string LastChange {get;private set;}="";
    public int Count(Outcome outcome)=>counts[(int)outcome];
    public IEnumerable<Inspection> Latest=>recent.Values.OrderByDescending(x=>x.When).Take(12);
    public void See(Item i){
        var key=(i.Raw,i.Vendor);
        if(recent.TryGetValue(key,out var row)){
            row.When=DateTime.Now;Set(row,Outcome.Pending);return;
        }
        if(order.Count==Limit)recent.Remove(order.Dequeue());
        order.Enqueue(key);
        recent.Add(key,new Inspection{Name=i.Name,Kind=i.Kind,Vendor=i.Vendor,When=DateTime.Now});
        Total++;counts[0]++;
    }
    void Set(Inspection row,Outcome outcome){
        counts[(int)row.Outcome]--;row.Outcome=outcome;counts[(int)outcome]++;
    }
    public void Decide(Item item,string code){
        if(recent.TryGetValue((item.Raw,item.Vendor),out var row))
            Set(row,code switch{
                "TAK" or "GİY" or "EQUIP" or "BUY" or "VALUE"=>Outcome.Upgrade,
                "KORU" or "PASS" or "LEVEL" or "KEEP" or "KEEP CURRENT" or "SELL" or "DISENCHANT" or "SALVAGE" or "SAT" or "PARÇALA" or "ATLA" or "GEÇ"=>Outcome.Rejected,
                "MATCH" or "WORN" or "TAKILI"=>Outcome.Recorded,
                "IDENTIFY" or "REVIEW" or "UNREADABLE"=>Outcome.Pending,
                _=>Outcome.Conditional
            });
    }
    public void Complete(IReadOnlyList<Item> group,IEnumerable<LootReply> rows){
        foreach(var r in rows)
            if(!r.Unreadable && r.Candidate>=1 && r.Candidate<=group.Count && group[r.Candidate-1] is Item i && r.Name==i.Name && r.Vendor==i.Vendor)
                Decide(i,r.Verdict);
    }
    // Only a successful slot copy or an explicit player confirmation can replace a known baseline.
    public void Changed(Profile p,string slot,Item item,string? before,bool automatic){
        if(p.MemoryId!=owner || p.Gear.GetValueOrDefault(slot)!=item.Raw || item.Vendor ||
            !Slots.Shared(slot) && Slots.Set(slot)!=p.Set || p.Sources.GetValueOrDefault(slot)==AutoGear.Drop)return;
        if(automatic){
            if(p.Undo.FirstOrDefault() is not AutoChange change || change.Slot!=slot || recorded.Any(x=>ReferenceEquals(x,change)))return;
            var original=p.Undo.FirstOrDefault(x=>x.Slot==slot && x.Source!=AutoGear.Drop);
            before=original?.Before;
            if(before==null || before==item.Raw)return;
            recorded.Enqueue(change);
            if(recorded.Count>12)recorded.Dequeue();
        }
        if(before==null || before==item.Raw)return;
        Swaps++;LastChange=slot+"   ·   "+item.Name;
        if(recent.TryGetValue((item.Raw,false),out var row) && row.Outcome==Outcome.Pending)Set(row,Outcome.Recorded);
    }
    public void Undone(AutoChange change){
        if(!recorded.Any(x=>ReferenceEquals(x,change)))return;
        Swaps--;LastChange=Words.LastChangeUndone;
        int n=recorded.Count;
        while(n-->0){var entry=recorded.Dequeue();if(!ReferenceEquals(entry,change))recorded.Enqueue(entry);}
    }
}
