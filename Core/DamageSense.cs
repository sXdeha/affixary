namespace Lens;

// 1.15.0. Where the damage of a character is missing. Used by the build page and the vendor search, never by a verdict.
public static class DamageSense {
    static readonly string[] Hands=["Gloves","Ring L","Ring R"];
    // A weapon of a caster or a summoner that brings nothing to the skills.
    internal static bool Lacks(Profile p,Item weapon)=>!weapon.Unidentified && weapon.Rarity!="Unique" && weapon.Grants.Count+weapon.Unknown.Count==0 &&
        !weapon.Stats.Any(s=>s.Value>0 && CastingFit.Covers(p,s.Key)) && !(p.Summoner && weapon["Spirit"]>0);
    // Attacks take flat damage from gloves and rings. True only when all three are known and none of them brings any.
    internal static bool Bare(Profile p){
        if(p.PlanPending || p.Casting)return false;
        var items=Hands.Where(s=>p.Sources.GetValueOrDefault(s)!=AutoGear.Drop).Select(p.ReadSlot).OfType<Item>().ToArray();
        return items.Length==Hands.Length && items.All(i=>!i.Unidentified && i.Rarity!="Unique" && i.Unknown.Count==0 && !Item.Types.Any(t=>i["Added "+t]>0));
    }
}
