namespace Lens;

// 1.14.0. What the character's Resistances become when an item is worn. Only recorded numbers are added up, a doubtful one stays out.
public sealed record SwapTotal(string Key,int Before,int After,int Cap,bool Estimated) {
    public string Name=>Key.Split(' ')[0];
    public string Text=>(Estimated?"~":"")+Before+"% → "+After+"%";
    public bool Better=>After>Before;
    // A lower number above the cap costs nothing.
    public bool Hurts=>After<Before && After<Cap;

    public static SwapTotal[] For(Profile p,Item? next,string slot){
        if(next==null || next.Unidentified || !Slots.All.Contains(slot) || !Slots.For(next.Kind).Contains(slot))return [];
        if(!Slots.Shared(slot) && Slots.Set(slot)!=p.Set || p.Held.Any(h=>h.Slot==slot))return [];
        // An empty record is not an empty slot, so the swap needs the item that comes off.
        if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.ReadSlot(slot) is not Item worn || worn.Unidentified || worn.Raw==next.Raw)return [];
        // A weapon that needs both hands also takes the other item off.
        if(p.Partner(slot) is string partner && p.ReadSlot(partner)!=null && (Slots.BothHands(next.Kind) || (next.Kind=="Bow")!=(worn.Kind=="Bow")))return [];
        var unclear=SheetEffect.Unclear(next);unclear.UnionWith(SheetEffect.Unclear(worn));
        return Item.Res.Where(k=>!unclear.Contains(k) && p.Totals.ContainsKey(k))
            .Select(k=>new SwapTotal(k,p.Totals[k],p.Totals[k]+(int)(next[k]-worn[k]),p.Cap,p.Estimated))
            .Where(t=>t.Before!=t.After && (t.Before<t.Cap || t.After<t.Cap)).ToArray();
    }
}
