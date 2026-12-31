namespace Lens;

// 1.16.0. The largest single hit the character survives, from Life, Energy Shield and Resistances. Armour, Evasion and Block are not part of it.
// Chaos damage removes twice as much Energy Shield. One point of Strength is worth two Life.
public sealed record Endurance(string Key,double Before,double After) {
    public string Name=>Key.Split(' ')[0];
    public double Change=>Before>0?After/Before-1:0;
    // Smaller changes are within the error of the estimate.
    public bool Matters=>Math.Abs(Change)>=.03;
    public string Text=>"≈"+Show(Before)+" → "+Show(After);
    static string Show(double hit)=>(Math.Round(hit/10)*10).ToString("N0",Words.Culture);

    const int HardCap=90;
    const System.Text.RegularExpressions.RegexOptions Any=System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant;
    // An unread line with one of these words may move the result in a way nobody can calculate.
    static readonly System.Text.RegularExpressions.Regex Unsure=new(@"\b(?:Life|Energy Shield|damage taken|converted|equipped|bonus(?:es)?|modifiers?|doubled?|effects?|passives?|socketed|instead|equal|reflects?)\b",Any);
    static bool Clear(Item i)=>!i.Unidentified && i.Grants.Count==0 && !i.Unknown.Any(l=>!Rules.Plain(Reader.Clean(l)) && Unsure.IsMatch(GameLines.Told(Reader.Clean(l))) && Inherent.Of(l) is "" or "Str");

    // Life and Energy Shield now. A confirmed swap drops them from the sheet, the carried values are an estimate since then.
    public static (double Life,double Shield)? Pool(Profile p){
        double? Of(string key)=>p.Totals.TryGetValue(key,out int sheet)?sheet:p.Carried.TryGetValue(key,out int carried)?carried:null;
        if(Of("Life") is not double life || life<1)return null;
        // A character with Energy Shield on the gear and none on the sheet has not entered it.
        if(Of("ES") is double shield)return (life,shield);
        return Rules.InUse(p).Any(s=>p.ReadSlot(s)?["ES"]>0)?null:(life,0);
    }
    // Passives raise every point of Energy Shield on the gear. How much is seen from the sheet, but only when all of the gear is known.
    internal static double? Scale(Profile p,double shield){
        double gear=0;
        foreach(string slot in LiveBuild.SlotsFor(p)){
            if(Rules.ClosedBy(p,slot)!=null)continue;
            if(p.Sources.GetValueOrDefault(slot)==AutoGear.Drop || p.Held.Any(h=>h.Slot==slot))return null;
            if(p.ReadSlot(slot) is Item item){if(item.Unidentified)return null;gear+=item["ES"];}
            else if(!slot.StartsWith("Off ",StringComparison.Ordinal))return null;
        }
        // The first Energy Shield of a character counts as it stands on the item, which is the least it gives.
        if(gear==0 && shield==0)return Defence.Raised(p,"ES")??1;
        return gear>=20 && shield/gear is >=.9 and <=5?shield/gear:null;
    }
    // Life and Energy Shield after the swap. Null when the change cannot be told.
    internal static (double Life,double Shield)? Swapped(Profile p,(double Life,double Shield) now,Item next,Item worn,Item? other=null){
        if(!Clear(next) || !Clear(worn) || other!=null && !Clear(other))return null;
        double Gain(string key)=>next[key]-worn[key]-(other?[key]??0);
        double life=now.Life,shield=now.Shield;
        // One Life means Chaos Inoculation, nothing on the gear changes that.
        if(life>1)life=(life+Gain("Life")+2*Gain("Str"))*(1+Gain("Life %")/(100+worn["Life %"]+(other?["Life %"]??0)));
        double flat=Gain("ES"),more=Gain("ES %");
        if(flat!=0 || more!=0 && shield>0){
            if(Scale(p,shield) is not double scale)return null;
            shield=(shield/scale+flat)*(scale+more/100);
        }
        return life<1?null:(life,Math.Max(0,shield));
    }
    static double Hit(string key,double life,double shield,double resistance)=>(life+(key=="Chaos res"?shield/2:shield))/(1-resistance/100);

    // One row for every Resistance that is known. Empty when Life is not recorded or a line leaves the result open.
    // with is another find worn at the same time, see Pairing.
    public static Endurance[] For(Profile p,Item? next,string slot,Companion? with=null){
        if(with is {Later:false}){
            // The other swap comes first, then this one is counted from there. The numbers before both stay those of today.
            var other=with.Item;
            if(!SwapTotal.Swaps(p,other,with.Slot,out var off) || SheetEffect.Unclear(other).Count+SheetEffect.Unclear(off!).Count>0 ||
                other.Stats.Keys.Concat(off!.Stats.Keys).Any(k=>k.StartsWith("Maximum ",StringComparison.Ordinal) && k.EndsWith("Resistances",StringComparison.Ordinal)))return [];
            var today=Rows(p,p.ReadSlot(slot),slot,true);var then=Rows(Pairing.World(p,other,with.Slot),next,slot,false);
            var both=then.Where(r=>today.Any(t=>t.Key==r.Key)).Select(r=>r with{Before=today.First(t=>t.Key==r.Key).Before}).ToArray();
            return both.Any(r=>r.Matters)?both:[];
        }
        var rows=Rows(p,next,slot,false);
        return rows.Any(r=>r.Matters)?rows:[];
    }
    // same asks for the character as it is, without a swap.
    internal static Endurance[] Rows(Profile p,Item? next,string slot,bool same){
        Item? worn=same?next:null;
        if(!same && !SwapTotal.Swaps(p,next,slot,out worn) || worn==null || Pool(p) is not {} now)return [];
        // Old numbers say too little about a character that has grown since.
        if(p.SheetAt==null || p.EffectiveLevel-p.SheetLevel is <0 or >5 || !same && Rules.Mirrored(p,slot))return [];
        var other=same?null:HandSwap.Falls(p,next!,slot);
        if(Swapped(p,now,next!,worn!,other) is not {} then)return [];
        var unclear=SheetEffect.Unclear(next!);unclear.UnionWith(SheetEffect.Unclear(worn!));
        if(other!=null)unclear.UnionWith(SheetEffect.Unclear(other));
        double Gain(string key)=>next![key]-worn![key]-(other?[key]??0);
        var rows=new List<Endurance>();
        foreach(string key in Item.Res){
            if(unclear.Contains(key) || !p.Totals.TryGetValue(key,out int total) || key=="Chaos res" && now.Life<=1)continue;
            bool chaos=key=="Chaos res";
            double cap=p.CapOf(key);
            double raised=Math.Min(HardCap,cap+Gain("Maximum "+ChatDraft.StatName(key).TrimEnd('%',' '))+(chaos?0:Gain("Maximum Elemental Resistances")));
            rows.Add(new(key,Hit(key,now.Life,now.Shield,Math.Min(total,cap)),Hit(key,then.Life,then.Shield,Math.Min(total+Gain(key),raised))));
        }
        return [..rows];
    }
    // The element that will kill the character first. Null when the swap hardly touches it. Chaos has its own place in the details.
    public static Endurance? Weakest(IReadOnlyList<Endurance> rows)=>
        rows.Count(r=>r.Key!="Chaos res")==3 && rows.Where(r=>r.Key!="Chaos res").MinBy(r=>r.After) is {Matters:true} weak?weak:null;
    // The element that was the weakest and stays it although the swap does not touch it. The player should know where the danger still is.
    // Nothing is said when another one was weaker before, or when two of them end up level.
    public static Endurance? Still(IReadOnlyList<Endurance> rows){
        var elements=rows.Where(r=>r.Key!="Chaos res").ToArray();
        return elements.Length==3 && elements.MinBy(r=>r.After) is {Matters:false} weak &&
            elements.All(r=>r==weak || r.Before>=weak.Before && r.After>weak.After*1.03)?weak:null;
    }
    public string Now=>"≈"+Show(After);
    // One calculated line of the request.
    internal static string Context(Profile p,Item item,string slot){
        var rows=For(p,item,slot);
        string Number(double hit)=>(Math.Round(hit/10)*10).ToString("0",System.Globalization.CultureInfo.InvariantCulture);
        return rows.Length==0?"":$"Largest single hit survived {slot}, estimated from Life, Energy Shield and Resistances: "+
            string.Join(", ",rows.Select(r=>$"{r.Name} {Number(r.Before)} -> {Number(r.After)}"))+".";
    }
}
