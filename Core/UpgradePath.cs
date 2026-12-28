namespace Lens;

// 1.15.0. An item that loses today but carries modifiers this build wants and still has room to grow.
// Local knowledge only. It is never a reason to wear the item and never says what a random modifier will be.
public static class UpgradePath {
    const int Near=10;
    // Below this many points a modifier does not move the build.
    const double Least=5;
    // Further behind than this one more modifier does not close the gap.
    const double Reach=-14;
    // Modifiers near the best this character can find now, and useful to the plan.
    public static ModTier[] Wanted(Profile p,Item item,string slot){
        if(p.PlanPending || slot=="" || item.Unidentified || !BuildFit.Matches(p,item))return [];
        int level=Math.Max(1,p.EffectiveLevel>0?p.EffectiveLevel:item.Ilvl);
        var points=FitScale.For(p,item,slot);
        return ModTiers.Of(item).Where(t=>t.Place(level) is >0 and <=2 && t.Of>=3).Select(t=>(t,v:points(t.Text)))
            .Where(x=>x.v>=Least).OrderByDescending(x=>x.v).Select(x=>x.t).ToArray();
    }
    public static Disposal? For(Profile p,Item item,string slot){
        if(item.Vendor || item.Unidentified || item.Corrupt || item.Final || item.Special || item.Rarity is not ("Magic" or "Rare") || item.Raw.Contains("\nMirrored",StringComparison.Ordinal))return null;
        if(item.Level>p.EffectiveLevel && p.EffectiveLevel>0)return null;
        var steps=Steps(item);
        if(steps.Length==0 || Wanted(p,item,slot).Length<2)return null;
        var row=Compare.All(p,item).FirstOrDefault(r=>r.Slot==slot);
        // Currency does not bring the attributes. A few missing points can come from a passive, more cannot.
        if(Rules.Asked(p,item,slot).Any(n=>p.Totals.TryGetValue(n.Key,out int total) && n.Value-(total-(p.ReadSlot(slot)?[n.Key]??0))>Near))return null;
        if(row?.Current is Item held && !Fits(p,item,held,slot))return null;
        // Without a free place only the defences grow a little. That closes no real gap.
        if(!item.Weapon && Open(item)==0 && row is {Gap:<Small})return null;
        // Leech or a bonus may look good in points while the weapon itself can never hit as hard as the worn one.
        if(!p.Casting && item.Weapon && row?.Current is {Weapon:true,Rate:>0} worn && item.Rate>0 && Best(item)<worn.Rate*Enough)return null;
        return row is {Current:not null,Gap:>=Reach}?new("UPGRADE",string.Join(", ",steps),false):null;
    }
    const double Small=-4;
    // A hand holds what the build fights with. Currency on a shield does not replace a dagger, and a sword does not become a bow.
    // Another kind only counts when the plan names it and the worn weapon is not of it yet.
    static bool Fits(Profile p,Item item,Item worn,string slot)=>Slots.Shared(slot) || item.Kind==worn.Kind ||
        item.Weapon && !BuildFit.Matches(p,worn);
    const double Enough=.9;
    // The damage per second that is left to reach: full Quality, which multiplies the Physical Damage, a rune in the first socket
    // and a little for every free place. The next modifier is random and often adds no damage.
    public static double Best(Item item){
        double physical=item["Physical"]*Math.Max(1,1.2/(1+item.Quality/100d))*(item.Sockets==0?1.16:1);
        return (physical+item.Hit-item["Physical"])*item["APS"]*(1+.05*Math.Min(2,Open(item)));
    }
    // Cheap steps first, at most two. Each one only when the item has room for it.
    public static string[] Steps(Item item){
        var steps=new List<string>(3);
        int open=Open(item);
        if(open>0)steps.Add(item.Rarity=="Magic"?"Orb of Augmentation":"Exalted Orb");
        else if(item.Rarity=="Magic")steps.Add("Regal Orb");
        if((item.Armour || item.Weapon && item.Rate>0) && item.Quality<20)steps.Add(item.Armour?"Armourer's Scrap":"Blacksmith's Whetstone");
        if((item.Armour || item.Weapon && item.Kind!="Sceptre") && item.Sockets==0)steps.Add("Artificer's Orb");
        return steps.Take(2).ToArray();
    }
    // Free modifier places. The game's own headers count exactly. Without them every line is taken for one modifier,
    // which can only miss a place, because a combined modifier has two lines.
    public static int Open(Item item){
        int most=item.Rarity=="Magic"?2:6;
        if(item.Prefixes+item.Suffixes>0)return Math.Max(0,most-item.Prefixes-item.Suffixes);
        var lines=item.Raw.Split('\n',StringSplitOptions.TrimEntries);
        int from=Array.FindIndex(lines,l=>l.StartsWith("Item Level:",StringComparison.Ordinal));
        if(from<0)return 0;
        int count=lines.Skip(from+1).Count(l=>l!="" && !l.StartsWith("---",StringComparison.Ordinal) && !l.StartsWith("Grants Skill",StringComparison.Ordinal) && !l.StartsWith("Note:",StringComparison.Ordinal) &&
            !System.Text.RegularExpressions.Regex.IsMatch(l,@"\((?:implicit|rune|enchant)\)"));
        return Math.Max(0,most-count);
    }
}
