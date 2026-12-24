namespace Lens;

// Local fit for spell and minion plans. These are ranking rules, not game coefficients: every weight repeats
// the one the attack model already gives to the corresponding modifier.
internal static class CastingFit
{
    // Always useful to the plan.
    static readonly Dictionary<string,double> SpellSure=new() {
        ["Spell Damage %"]=.6,["More Spell Damage %"]=1.35,["Cast %"]=1.4,
        ["Spell Critical Hit Chance %"]=.32,["Critical Spell Damage Bonus %"]=.45,["Crit %"]=.32,["Crit bonus"]=.45,
        ["Extra chaos %"]=1.35,["Extra Fire Damage %"]=1.35,["Extra Cold Damage %"]=1.35,["Extra Lightning Damage %"]=1.35,["Extra Physical Damage %"]=1.35,
        ["Spell Extra Fire Damage %"]=1.35,["Spell Extra Cold Damage %"]=1.35,["Spell Extra Lightning Damage %"]=1.35,["Spell Extra Chaos Damage %"]=1.35,
        ["Spell levels"]=10,["All levels"]=10,["Mana %"]=.35
    };
    // Useful only for some skills, or stated without the detail that would settle it. Scored as a range from zero.
    static readonly Dictionary<string,double> SpellMaybe=new() {
        ["Damage %"]=.6,["Elemental %"]=.58,["Fire Damage %"]=.58,["Cold Damage %"]=.58,["Lightning %"]=.58,["Chaos %"]=.58,
        ["Spell Physical Damage %"]=.58,["Projectile %"]=.6,["Projectile levels"]=10
    };
    static readonly Dictionary<string,double> MinionSure=new() {
        ["Minion Damage %"]=.6,["Minion Attack and Cast Speed %"]=1.4,["Minion Critical Hit Chance %"]=.32,
        ["Minion Critical Damage Bonus %"]=.45,["Minion levels"]=10,["All levels"]=10
    };
    // Presence effects need the minions nearby. Minion defence has no equivalent weight, so it stays a small range.
    static readonly Dictionary<string,double> MinionMaybe=new() {
        ["Ally Damage %"]=.6,["Ally Attack Speed %"]=1.4,["Ally Cast Speed %"]=1.4,["Ally Critical Hit Chance %"]=.32,["Ally Critical Damage Bonus %"]=.45,
        ["Minion Command Damage %"]=.6,["Minion Life %"]=.3,["Minion Elemental Resistance %"]=.3,["Ally Elemental Resistance %"]=.3
    };
    static CastingFit(){
        foreach(var type in new[]{"Fire","Cold","Lightning","Chaos","Physical","Elemental"}){
            SpellMaybe[type+" Spell levels"]=SpellMaybe[type+" levels"]=10;
            MinionMaybe[type+" levels"]=10;
        }
    }
    static Dictionary<string,double> Sure(Profile p)=>p.Caster?SpellSure:MinionSure;
    static Dictionary<string,double> Maybe(Profile p)=>p.Caster?SpellMaybe:MinionMaybe;
    static bool Added(Profile p,string key)=>key.StartsWith(p.Caster?"Spell Added ":"Ally Added ",StringComparison.Ordinal);

    internal static bool Covers(Profile p,string key)=>p.Casting && (Sure(p).ContainsKey(key) || Maybe(p).ContainsKey(key) || Added(p,key));

    // Settles a modifier when the tags of the main spell name its damage type. Other modifiers keep their range.
    static readonly string[] Elements=["Fire","Cold","Lightning"];
    static bool Settled(Gem? spell,string key){
        if(spell==null)return false;
        if(key is "Projectile %" or "Projectile levels")return spell.Tagged("Projectile");
        // "Elemental %" and "Damage %" also stand for damage with attacks. Added damage depends on the skill as well.
        if(key is "Elemental %" or "Damage %" || key.StartsWith("Spell Added ",StringComparison.Ordinal))return false;
        string type=key.Split(' ').First(w=>w!="Spell");
        return type=="Elemental"?Elements.Any(spell.Tagged):spell.Tagged(type);
    }

    internal static IEnumerable<(string Key,double Weight,bool Sure)> Weights(Profile p,Item i,double scale){
        var spell=p.Caster?p.MainSpell:null;
        foreach(var key in i.Stats.Keys){
            if(Sure(p).TryGetValue(key,out var sure))yield return (key,sure,true);
            else if(Maybe(p).TryGetValue(key,out var maybe))yield return (key,maybe,Settled(spell,key));
            else if(Added(p,key))yield return (key,2.4/scale,false);
        }
    }
}
