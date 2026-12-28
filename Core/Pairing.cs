namespace Lens;

// Another find that belongs to a verdict. Later means it can follow, the verdict stands without it.
public sealed record Companion(string Slot,string Name,string Raw,bool Later=false) {
    [System.Text.Json.Serialization.JsonIgnore] internal Item Item=>Reader.Parse(Raw);
}

// 1.16.0. Two finds worn at once. An item is often left only because it takes away a Resistance or an attribute that another find brings.
// Everything here is counted from recorded numbers. Where one is missing there is no pair. The model still decides whether the pair is worn.
public static class Pairing {
    public sealed record Plan(Item Item,string Slot,Item Other,string OtherSlot,string[] Closed,double Gain,bool OtherLiked);
    // Less than this is no reason to look for a second item.
    const double Noticeable=5;
    // Local points both swaps must bring together. More when the model has not liked the other item on its own.
    const double Least=4,Unsure=10;
    // An answer closer than this is no reason to change two items.
    public const double Sure=.55;

    static bool Hand(string slot)=>!Slots.Shared(slot);
    static Item? Worn(Profile p,string slot)=>SlotChoice.Recorded(p,slot) && !p.Held.Any(h=>h.Slot==slot)?p.ReadSlot(slot):null;
    // The character once the item is worn, the way the application records it after a copy of the worn slot.
    internal static Profile World(Profile p,Item item,string slot){
        var twin=DecisionModel.Twin(p);
        twin.Sync(slot,item.Copy(),false);
        twin.Changes.Clear();
        return twin;
    }
    static double Change(Profile p,string key,(Item Item,string Slot)[] swaps)=>
        swaps.Sum(x=>x.Item[key]-p.ReadSlot(x.Slot)![key]-(HandSwap.Falls(p,x.Item,x.Slot)?[key]??0));
    // The Resistances that end lower than they count now, and the attributes that no longer carry the gear and the gems.
    static List<string> Harm(Profile p,(Item Item,string Slot)[] swaps){
        var harm=new List<string>();
        var falls=swaps.Where(x=>HandSwap.Falls(p,x.Item,x.Slot)!=null).Select(x=>HandSwap.Freed(p,x.Item,x.Slot)).ToArray();
        var after=Rules.InUse(p).Where(s=>!falls.Contains(s)).Select(s=>(Item:swaps.FirstOrDefault(x=>x.Slot==s).Item??p.ReadSlot(s),New:swaps.Any(x=>x.Slot==s))).Where(x=>x.Item!=null).ToArray();
        foreach(string key in Item.Attr){
            if(!p.Totals.TryGetValue(key,out int total))continue;
            double left=total+Change(p,key,swaps);
            if(!after.Any(x=>Rules.FreeGear(x.Item)) && after.Any(x=>x.Item!.Needs.GetValueOrDefault(key) is >0 and var need && left-x.Item[key]<need && (x.New || total-x.Item[key]>=need)) ||
                !after.Any(x=>Rules.FreeGems(x.Item)) && p.Skills.Any(g=>g.Required(key)>left && g.Required(key)<=total))harm.Add(key);
        }
        foreach(string key in Item.Res)
            if(p.Totals.TryGetValue(key,out int total) && Change(p,key,swaps)<0 && Math.Min(p.CapOf(key),total+Change(p,key,swaps))<Math.Min(p.CapOf(key),total))harm.Add(key);
        return harm;
    }
    static double Counted(Profile p,string key,(Item Item,string Slot)[] swaps)=>Math.Min(p.CapOf(key),p.Totals[key]+Change(p,key,swaps));
    static double Lost(Profile p,string key,(Item Item,string Slot)[] swaps)=>Math.Min(p.CapOf(key),p.Totals[key])-Counted(p,key,swaps);
    // Losing a little of one element is no harm when the weakest one and the sum do not fall.
    static bool Whole(Profile p,(Item Item,string Slot)[] swaps){
        var harm=Harm(p,swaps);
        if(harm.Count==0)return true;
        if(harm.Any(k=>k=="Chaos res" || Item.Attr.Contains(k)) || !Item.Res[..3].All(p.Totals.ContainsKey) || harm.Any(k=>p.Totals[k]>=p.CapOf(k) || Lost(p,k,swaps)>=Noticeable))return false;
        double Now(string k)=>Math.Min(p.CapOf(k),p.Totals[k]);
        return Item.Res[..3].Min(k=>Counted(p,k,swaps))>=Item.Res[..3].Min(Now) && Item.Res[..3].Sum(k=>Counted(p,k,swaps))>=Item.Res[..3].Sum(Now);
    }
    // Nothing about either item may be open. A total that was never entered cannot be promised.
    static bool Told(Profile p,(Item Item,string Slot)[] swaps){
        foreach(var (item,slot) in swaps){
            if(Worn(p,slot) is not Item old || item.Unidentified || item.Vendor || item.Raw==old.Raw || Rules.Wears(p,item) || !BuildFit.Matches(p,item))return false;
            if(item.Level>(p.EffectiveLevel>0?p.EffectiveLevel:old.Level))return false;
            var falls=HandSwap.Falls(p,item,slot);
            // A rule that reaches into another slot is one swap too many to promise.
            if(Rules.Closes(item,slot)!="" || Rules.Closes(old,slot)!="" || Rules.Mirrored(p,slot) || Rules.Lifting(item) || Rules.Lifting(old))return false;
            if(falls?.Unidentified==true || SheetEffect.Unclear(item).Count+SheetEffect.Unclear(old).Count+(falls==null?0:SheetEffect.Unclear(falls).Count)>0)return false;
            foreach(string key in Item.Attr)
                if(Rules.Asked(p,item,slot).GetValueOrDefault(key)>old.Needs.GetValueOrDefault(key) && !p.Totals.ContainsKey(key))return false;
        }
        foreach(string key in Item.Attr)if(Change(p,key,swaps)<0 && !p.Totals.ContainsKey(key))return false;
        foreach(string key in Item.Res)if(Change(p,key,swaps)<0 && !ResistanceRisk.Known(p,key))return false;
        return true;
    }
    // The final state holds, and so does the way there: each item passes the usual guards once the other one is worn.
    static bool Holds(Profile p,Item item,string slot,Item other,string otherSlot){
        (Item,string)[] both=[(item,slot),(other,otherSlot)];
        if(slot==otherSlot || item.Raw==other.Raw || Hand(otherSlot) || !Told(p,both) || !Whole(p,both))return false;
        LootReply Row(Item i,string s,int n)=>new(i.Name,"TAK","-","-","-"){Candidate=n,Slot=s,Certainty=1};
        if(Loadout.Combined(p,[item,other],[Row(item,slot,1),Row(other,otherSlot,2)])!=null)return false;
        // Two items that each need the other's attributes cannot be put on at all.
        if(Harm(p,[(other,otherSlot)]).Any(Item.Attr.Contains))return false;
        return SlotChoice.Obstacle(World(p,other,otherSlot),item,slot)=="" && SlotChoice.Obstacle(World(p,item,slot),other,otherSlot)=="";
    }
    // Points are compared on a sheet that counts as confirmed, so Resistance above the cap is worth nothing in both worlds.
    static Profile Scored(Profile p){var twin=DecisionModel.Twin(p);twin.SheetDerived=false;twin.SheetLevel=twin.EffectiveLevel;twin.SheetAt??=DateTimeOffset.UtcNow;return twin;}
    static double Points(Profile p,Item item,string slot)=>BuildFit.Rate(p,item,slot).Points-BuildFit.Rate(p,p.ReadSlot(slot)!,slot).Points;
    static double Gain(Profile p,Item item,string slot,Item other,string otherSlot)=>
        Points(Scored(p),other,otherSlot)+Points(Scored(World(p,other,otherSlot)),item,slot);
    // A line without points on the worn item is a loss nobody has counted. On the new one it can only make the gain look smaller.
    static bool Hidden(Profile p,string slot)=>BuildFit.Unscored(p,p.ReadSlot(slot)!)!=null;
    static bool Unscored(Profile p,Item item)=>BuildFit.Unscored(p,item)!=null;

    // Whether the model preferred the item to the worn one, also when a guard stopped it.
    public static bool Liked(LootReply? r,string slot)=>r is {Certainty:not null,Local:false,With:null or {Later:true}} && r.Slot==slot && (r.Verdict is "TAK" or "SAKLA" || r.Verdict=="KORU" && r.LocalGuard!=null);
    // A verdict another find could still change.
    public static bool Open(LootReply r)=>r is {Local:false,Vendor:false,NeedsGear:false,Worn:false,Certainty:not null} && (r.Verdict=="SAKLA" || r.Verdict=="KORU" && !r.Counted);

    // The best find that makes up for what this item would take away. Nothing is asked and nothing is recorded here.
    // known returns the saved verdict about an item for the same character, or null.
    public static Plan? Find(Profile p,Item item,IEnumerable<Item> finds,Func<Item,LootReply?> known){
        if(item.Vendor || item.Unidentified || p.PlanPending)return null;
        var plans=new List<Plan>();
        foreach(string slot in UniversalRequest.SlotsFor(p,item)){
            // An item with no better line stays off in any company.
            if(!Told(p,[(item,slot)]) || Dominance.Of(item,p.ReadSlot(slot))<0)continue;
            var alone=Harm(p,[(item,slot)]);
            if(alone.Count==0)continue;
            double lost=alone.Where(Item.Res.Contains).Sum(k=>Lost(p,k,[(item,slot)]));
            if(lost<Noticeable && !alone.Any(Item.Attr.Contains) && SlotChoice.Obstacle(p,item,slot)=="")continue;
            foreach(var other in finds)foreach(string at in UniversalRequest.SlotsFor(p,other)){
                if(at==slot || Hand(at) || Worn(p,at) is not Item off || !alone.Any(k=>other[k]>off[k]))continue;
                // A find that is worse in every line and only fills the hole is still allowed, the points decide.
                if(!Holds(p,item,slot,other,at))continue;
                var closed=alone.Except(Harm(p,[(item,slot),(other,at)])).Where(k=>other[k]>off[k]).ToArray();
                if(closed.Length==0)continue;
                bool liked=Liked(known(other),at);
                double gain=Gain(p,item,slot,other,at);
                // Points mean little when a worn line has none. Then the model must have liked the other item by itself.
                if(Hidden(p,slot) || Hidden(p,at)?!liked:gain<(liked?Least:Unsure) && !(liked && (Unscored(p,item) || Unscored(p,other))))continue;
                plans.Add(new(item,slot,other,at,closed,gain,liked));
            }
        }
        return plans.OrderByDescending(x=>x.OtherLiked).ThenByDescending(x=>x.Gain).FirstOrDefault();
    }
    // An earlier find the model preferred, stopped only by something this item brings.
    public static Companion? Later(Profile p,Item item,string slot,IEnumerable<Item> finds,Func<Item,LootReply?> known){
        if(item.Vendor || Hand(slot) || !Told(p,[(item,slot)]))return null;
        foreach(var other in finds){
            if(known(other) is not {Verdict:not "TAK",Certainty:>=Sure} r || r.Slot==slot || !Liked(r,r.Slot) || !Told(p,[(other,r.Slot)]) || Dominance.Of(other,p.ReadSlot(r.Slot))<0)continue;
            var alone=Harm(p,[(other,r.Slot)]);
            if(alone.Count==0 || !Holds(p,other,r.Slot,item,slot))continue;
            if(alone.Except(Harm(p,[(other,r.Slot),(item,slot)])).Any())return new(r.Slot,other.Name,other.Raw,true);
        }
        return null;
    }
    // An item that stays off only for what another find brings is asked about once more, as if that one were worn already.
    // Both items must win, each with the other one worn. A question that gets no answer leaves the plain verdict.
    public static async Task Join(UniversalRequest request,Profile p,State state,string model,string answer,Item[] finds,Func<Item,LootReply?> known,Func<string,Task<TransportResult>> send,Func<bool> mine){
        if(request.Items is not [{Vendor:false} item] || !request.Choice || request.Pairs is not {} pairs || request.Read(p,state,model,answer) is not [var row])return;
        if(row is {Verdict:"TAK",LocalGuard:null}){request.Later=Later(p,item,row.Slot,finds,known);return;}
        if(!Open(row) || Find(p,item,finds,known) is not {} plan)return;
        // The answers are kept with the pair of items, so the verdict stays the same once the first of them is worn.
        async Task<double?> Weigh(Profile world,Item one,string slot){
            var worn=world.At(slot)!;string key=PairMemory.Key(world,one,worn,slot);
            if(pairs.Find(key) is var (winner,sure))return winner==one.Raw?sure:1-sure;
            if(DecisionModel.Mirror(model,world,one,slot) is not string turned)return null;
            TransportResult[] told;
            try{told=await Task.WhenAll(send(DecisionModel.Ask(model,world,one)),send(turned)).WaitAsync(TimeSpan.FromSeconds(8));}
            catch(TimeoutException){return null;}
            if(!mine() || told.Any(x=>x.Error!=ApiError.None) || DecisionModel.Share(world,worn,slot,told[1].Text) is not double back)return null;
            double yes=((DecisionModel.Share(world,one,slot,told[0].Text)??1-back)+1-back)/2;
            pairs.Keep(key,yes>.5?one.Raw:worn.Raw,Math.Max(yes,1-yes));
            return yes;
        }
        // The model wanted this item already and only a guard stopped it. The guard is gone, so nothing is left to ask.
        double? first=Liked(row,plan.Slot)?row.Certainty:await Weigh(World(p,plan.Other,plan.OtherSlot),item,plan.Slot);
        if(first==null)return;
        double? second=first<Sure || plan.OtherLiked?1:await Weigh(World(p,item,plan.Slot),plan.Other,plan.OtherSlot);
        if(second==null)return;
        request.Tried=Mark(plan);
        if(first>=Sure && second>=Sure)request.Together=(plan,Math.Min(first.Value,second.Value));
    }
    // What a saved card was judged with. Another partner makes it an old answer.
    public static string Mark(Plan? plan)=>plan==null?"":Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(plan.Slot+"\n"+plan.OtherSlot+"\n"+plan.Other.Raw)))[..16];
    public static string Text(Plan plan){
        var attributes=plan.Closed.Where(Item.Attr.Contains).Select(k=>ChatDraft.StatName(k)).ToArray();
        return attributes.Length>0?Words.WearFirst(plan.Other.Name,plan.OtherSlot,attributes):
            Words.WearTogether(plan.Other.Name,plan.OtherSlot,plan.Closed.Select(k=>ChatDraft.StatName(k)).ToArray());
    }
}
