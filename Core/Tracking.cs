namespace Lens;

// Client coordinates measured in logical 1280 x 720 units. No desktop coordinates persisted.
// The inventory is as high as the window and stands at its right edge, so X is counted from there. A wider picture has negative X on its left.
public readonly record struct InventoryPoint(double X,double Y)
{
    public static InventoryPoint? FromClient(int width,int height,int x,int y){
        // Past 21:9 the game puts black bars beside the picture, and where those end is not known here.
        if(height<540 || (double)width/height is <1.59 or >2.41 || x<0 || y<0 || x>=width || y>=height)return null;
        return new(1280-720d*(width-x)/height,720d*y/height);
    }
    public bool InBag=>X>=849 && X<=1266 && Y>=396 && Y<=568;
    public bool Near(InventoryPoint other)=>Math.Abs(X-other.X)<28 && Math.Abs(Y-other.Y)<28;
    public string? Slot(string set){
        var x=X;var y=Y;
        bool Inside(int left,int top,int right,int bottom)=>x>=left && x<=right && y>=top && y<=bottom;
        if(Inside(886,84,954,220))return "Main "+set;
        if(Inside(1162,84,1229,220))return "Off "+set;
        if(Inside(1024,76,1092,142))return "Helmet";
        if(Inside(1024,155,1092,255))return "Body";
        if(Inside(1024,268,1092,299))return "Belt";
        if(Inside(1111,145,1143,178))return "Amulet";
        if(Inside(973,189,1005,220))return "Ring L";
        if(Inside(1111,189,1143,220))return "Ring R";
        if(Inside(937,233,1005,299))return "Gloves";
        if(Inside(1111,233,1179,299))return "Boots";
        return null;
    }
}
public enum ButtonEdge { LeftDown, LeftUp, Cancel }
public sealed class DropAttempt(Profile profile,Item item,InventoryPoint origin,long start)
{
    public Profile Owner=>profile;
    public Item Candidate=>item;
    public bool Done {get;private set;}
    readonly string set=profile.Set;
    enum Phase{Pickup,Release,Place,Finish}
    Phase phase;
    string? destination;
    public string? Step(ButtonEdge edge,InventoryPoint at,long now){
        if(Done)return null;
        Done=true;
        if(!origin.InBag || edge==ButtonEdge.Cancel || now-start is <0 or >12000 || set!=profile.Set)return null;
        string? slot=at.Slot(set);
        switch(phase){
            case Phase.Pickup when edge==ButtonEdge.LeftDown && origin.Near(at) && at.InBag:
                phase=Phase.Release;break;
            case Phase.Release when edge==ButtonEdge.LeftUp && origin.Near(at):
                phase=Phase.Place;break;
            case Phase.Place when edge==ButtonEdge.LeftDown && slot!=null:
                destination=slot;phase=Phase.Finish;break;
            case Phase.Release when edge==ButtonEdge.LeftUp:
            case Phase.Finish when edge==ButtonEdge.LeftUp && slot==destination:
                return slot!=null && Allowed(slot)?slot:null;
            default:return null;
        }
        Done=false;return null;
    }
    bool Allowed(string slot){
        if(!Slots.For(item.Kind).Contains(slot)||item.Unidentified || (profile.EffectiveLevel>0 && item.Level>profile.EffectiveLevel))return false;
        var old=profile.At(slot);
        foreach(var (k,need) in Rules.Asked(profile,item,slot))
            if(profile.Totals.TryGetValue(k,out int total)&&total-(old?[k]??0)<need)return false;
        if(profile.Partner(slot) is string partner && profile.At(partner) is Item other){
            var main=slot.StartsWith("Main")?item:other;
            var off=main==item?other:item;
            if((main.Kind=="Bow")!=(off.Kind=="Quiver")||Slots.BothHands(main.Kind))return false;
        }
        return true;
    }
}

public record AutoChange(string Slot,string? Before,string? Source,Dictionary<string,int> Totals,DateTimeOffset? Seen=null,bool Derived=false,HeldItem? Held=null,Dictionary<string,int>? Carried=null,string? Set=null){
    // The totals in it belong to the weapon set that was in use. A weapon of the other set can be removed as well, so the slot alone does not tell.
    public bool Fits(Profile p)=>Slots.Shared(Slot) || (Set??Slots.Set(Slot))==p.Set;
}
public static class AutoGear
{
    public const string Drop="Inferred", Copy="Slot copy";
    public static bool Sync(this Profile p,string slot,Item item,bool drop){
        if(item.Vendor || !Slots.For(item.Kind).Contains(slot) || !Slots.Shared(slot)&&Slots.Set(slot)!=p.Set)return false;
        var previous=p.Gear.GetValueOrDefault(slot);
        string? origin=p.Sources.GetValueOrDefault(slot);
        if(previous==item.Raw && drop)return false;
        if(previous==item.Raw && origin==Copy && p.SeenAt.TryGetValue(slot,out var known)){
            if(known.UtcDateTime.Date==DateTime.UtcNow.Date)return false;
            p.SeenAt[slot]=DateTimeOffset.UtcNow;
            return true;
        }
        var restore=Before(p,slot);
        var history=p.Undo.ToList();
        p.Record(slot,item,previous!=null);
        if(drop && previous==null){p.Totals.Clear();p.Carried.Clear();}
        p.Sources[slot]=drop?Drop:Copy;
        history.Insert(0,restore);p.Undo=history.Take(12).ToList();
        return true;
    }
    // Deleting a record ends the totals, because nobody knows what is worn there now. It can be undone like any other change.
    public static void Forget(this Profile p,string slot){
        if(!p.Gear.ContainsKey(slot) && p.Held.All(h=>h.Slot!=slot))return;
        var restore=Before(p,slot);var history=p.Undo.ToList();
        p.Record(slot,null);
        history.Insert(0,restore);p.Undo=history.Take(12).ToList();
    }
    static AutoChange Before(Profile p,string slot)=>new(slot,p.Gear.GetValueOrDefault(slot),p.Sources.GetValueOrDefault(slot),new(p.Totals),p.SeenAt.TryGetValue(slot,out var seen)?seen:null,p.SheetDerived,p.Held.Find(h=>h.Slot==slot),new(p.Carried),p.Set);
    public static bool Revert(this Profile p){
        if(p.Undo.Count==0)return false;
        var change=p.Undo[0];
        if(!change.Fits(p))return false;
        var rest=p.Undo.Skip(1).ToList();
        p.Record(change.Slot,change.Before==null?null:Reader.Parse(change.Before));
        if(change.Source!=null)p.Sources[change.Slot]=change.Source;
        else p.Sources.Remove(change.Slot);
        p.Totals=new(change.Totals);p.Carried=change.Carried==null?new():new(change.Carried);p.SheetDerived=change.Derived;
        if(change.Seen is DateTimeOffset seen)p.SeenAt[change.Slot]=seen;else p.SeenAt.Remove(change.Slot);
        if(change.Held!=null)p.Held.Add(change.Held);
        p.Undo=rest;
        return true;
    }
}

public sealed class BagBatch(Profile owner)
{
    public Profile Owner=>owner;
    readonly List<(Item Item,InventoryPoint At,long When)> items=new();
    DropAttempt? pending;
    public Item? Candidate=>pending?.Candidate;
    public bool Started=>pending!=null;
    public bool Done {get;private set;}
    public void Add(Item item,InventoryPoint at,long now){
        items.RemoveAll(x=>now-x.When>12000 || (x.At.Near(at)&&x.Item.Raw==item.Raw));
        items.Insert(0,(item,at,now));
        if(items.Count>10)items.RemoveAt(10);
    }
    public string? Step(ButtonEdge edge,InventoryPoint at,long now){
        if(Done)return null;
        if(pending==null){
            var matches=items.Where(x=>now-x.When is >=0 and <=12000 && x.At.Near(at))
                .OrderBy(x=>Math.Pow(x.At.X-at.X,2)+Math.Pow(x.At.Y-at.Y,2)).ToArray();
            if(edge!=ButtonEdge.LeftDown || matches.Length==0 ||
               matches.Length>1 && matches[0].Item.Raw!=matches[1].Item.Raw){
                Done=true;return null;
            }
            var source=matches[0];
            pending=new(Owner,source.Item,source.At,source.When);
        }
        string? slot=pending.Step(edge,at,now);
        Done=pending.Done;
        return slot;
    }
}

public readonly record struct CopyTicket(uint Sequence,nint Window,uint Process) {
    public bool Matches(uint sequence,nint window,uint foreground,uint owner)=>
        Sequence!=0 && Window!=0 && Process!=0 && sequence==Sequence && window==Window &&
        foreground==Process && (owner==0 || owner==Process);
    public static int Delay(int attempt)=>attempt switch{0=>25,1=>60,2=>120,_=>0};
}
