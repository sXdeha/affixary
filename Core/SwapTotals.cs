namespace Lens;

// 1.14.0. What the character's Resistances become when an item is worn. Only recorded numbers are added up, a doubtful one stays out.
public sealed record SwapTotal(string Key,int Before,int After,int Cap,bool Estimated) {
    public string Name=>Key.Split(' ')[0];
    public string Text=>(Estimated?"~":"")+Before+"% → "+After+"%";
    public bool Better=>After>Before;
    // A lower number above the cap costs nothing.
    public bool Hurts=>After<Before && After<Cap;

    // Whether wearing the item in that slot is a swap both sides of which are recorded.
    internal static bool Swaps(Profile p,Item? next,string slot,out Item? worn){
        worn=null;
        if(next==null || next.Unidentified || !Slots.All.Contains(slot) || !Slots.For(next.Kind).Contains(slot))return false;
        if(!Slots.Shared(slot) && Slots.Set(slot)!=p.Set || p.Held.Any(h=>h.Slot==slot))return false;
        // An empty record is not an empty slot, so the swap needs the item that comes off.
        worn=p.Sources.GetValueOrDefault(slot)==AutoGear.Drop?null:p.ReadSlot(slot);
        return worn is {Unidentified:false} && worn.Raw!=next.Raw;
    }
    // with is another find worn at the same time, see Pairing.
    public static SwapTotal[] For(Profile p,Item? next,string slot,Companion? with=null){
        if(with is {Later:false}){
            if(!Swaps(p,next,slot,out _) || !Swaps(p,with.Item,with.Slot,out _))return [];
            // One swap after the other. Both sides of each are recorded, so the sums are exact.
            var world=Pairing.World(p,with.Item,with.Slot);
            var last=Rows(world,next,slot);
            return last.Where(t=>p.Totals.ContainsKey(t.Key)).Select(t=>t with{Before=p.Totals[t.Key],Estimated=p.Estimated})
                .Where(t=>t.Before!=t.After && (t.Before<t.Cap || t.After<t.Cap)).ToArray();
        }
        return Rows(p,next,slot).Where(t=>t.Before!=t.After && (t.Before<t.Cap || t.After<t.Cap)).ToArray();
    }
    static SwapTotal[] Rows(Profile p,Item? next,string slot){
        if(!Swaps(p,next,slot,out var worn) || next==null || worn==null)return [];
        // A weapon that needs both hands also takes the other item off.
        var other=HandSwap.Falls(p,next,slot);
        var unclear=SheetEffect.Unclear(next);unclear.UnionWith(SheetEffect.Unclear(worn));
        if(other!=null)unclear.UnionWith(SheetEffect.Unclear(other));
        return Item.Res.Where(k=>!unclear.Contains(k) && p.Totals.ContainsKey(k))
            .Select(k=>new SwapTotal(k,p.Totals[k],p.Totals[k]+(int)(next[k]-worn[k]-(other?[k]??0)),p.CapOf(k),p.Estimated)).ToArray();
    }
}
