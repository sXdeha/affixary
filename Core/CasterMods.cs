using System.Text.RegularExpressions;

namespace Lens;

// Modifiers that are read and compared while the attack score leaves them out. CastingFit scores the caster and minion part.
// Minion and ally values never share a key with the character, so they cannot change a character total.
internal static class CasterMods
{
    // The first number of a line becomes #. Everything else must match literally, so conditions stay unread.
    static readonly Dictionary<string,string> Lines=new(StringComparer.OrdinalIgnoreCase) {
        ["#% increased Spell Damage"]="Spell Damage %",
        ["#% more Spell Damage"]="More Spell Damage %",
        ["#% increased Spell Physical Damage"]="Spell Physical Damage %",
        ["#% increased Critical Hit Chance for Spells"]="Spell Critical Hit Chance %",
        ["#% increased Critical Spell Damage Bonus"]="Critical Spell Damage Bonus %",
        ["#% chance for Spell Skills to fire 2 additional Projectiles"]="Spell chance for 2 extra Projectiles %",
        ["Spell Skills have #% increased Area of Effect"]="Spell Area of Effect %",
        ["Spells have #% increased Cooldown Recovery Rate"]="Spell Cooldown Recovery %",
        ["#% increased Mana Cost Efficiency of Spells"]="Spell Mana Cost Efficiency %",
        ["#% increased Fire Damage"]="Fire Damage %",
        ["#% increased Cold Damage"]="Cold Damage %",
        ["Gain #% of Damage as Extra Fire Damage"]="Extra Fire Damage %",
        ["Gain #% of Damage as Extra Cold Damage"]="Extra Cold Damage %",
        ["Gain #% of Damage as Extra Lightning Damage"]="Extra Lightning Damage %",
        ["Gain #% of Damage as Extra Physical Damage"]="Extra Physical Damage %",
        ["Gain #% of Damage as Extra Fire Damage with Spells"]="Spell Extra Fire Damage %",
        ["Gain #% of Damage as Extra Cold Damage with Spells"]="Spell Extra Cold Damage %",
        ["Gain #% of Damage as Extra Lightning Damage with Spells"]="Spell Extra Lightning Damage %",
        ["Spells Gain #% of Damage as extra Chaos Damage"]="Spell Extra Chaos Damage %",
        ["#% increased Curse Magnitudes"]="Curse Magnitude %",
        ["#% increased Exposure Effect"]="Exposure Effect %",
        ["#% increased Freeze Buildup"]="Freeze Buildup %",
        ["#% increased chance to Shock"]="Shock Chance %",
        ["#% increased Flammability Magnitude"]="Flammability Magnitude %",
        ["+# to maximum number of Elemental Infusions"]="Maximum Elemental Infusions",
        ["#% increased maximum Mana"]="Mana %",
        ["#% increased Energy Shield Recharge Rate"]="Energy Shield Recharge Rate %",
        ["Minions deal #% increased Damage"]="Minion Damage %",
        ["Minions deal #% increased Damage with Command Skills"]="Minion Command Damage %",
        ["Minions have #% increased maximum Life"]="Minion Life %",
        ["Minions have #% increased Attack and Cast Speed"]="Minion Attack and Cast Speed %",
        ["Minions have #% increased Movement Speed"]="Minion Movement Speed %",
        ["Minions have #% increased Critical Hit Chance"]="Minion Critical Hit Chance %",
        ["Minions have #% increased Critical Damage Bonus"]="Minion Critical Damage Bonus %",
        ["Minions have +#% to all Elemental Resistances"]="Minion Elemental Resistance %",
        ["Minions have #% increased Area of Effect"]="Minion Area of Effect %",
        ["Minions have #% increased Cooldown Recovery Rate"]="Minion Cooldown Recovery %",
        ["Minions have #% increased Immobilisation buildup"]="Minion Immobilisation Buildup %",
        ["Minions Revive #% faster"]="Minion Revival Speed %",
        ["#% increased Minion Duration"]="Minion Duration %",
        ["#% Surpassing Chance to gain a Puppet Master stack whenever you use a Command Skill"]="Puppet Master chance %",
        ["#% increased Reservation Efficiency of Minion Skills"]="Minion Reservation Efficiency %",
        ["Allies in your Presence deal #% increased Damage"]="Ally Damage %",
        ["Allies in your Presence have #% increased Attack Speed"]="Ally Attack Speed %",
        ["Allies in your Presence have #% increased Cast Speed"]="Ally Cast Speed %",
        ["Allies in your Presence have #% increased Critical Hit Chance"]="Ally Critical Hit Chance %",
        ["Allies in your Presence have #% increased Critical Damage Bonus"]="Ally Critical Damage Bonus %",
        ["Allies in your Presence have +#% to all Elemental Resistances"]="Ally Elemental Resistance %",
        ["Allies in your Presence have +# to Accuracy Rating"]="Ally Accuracy",
        ["Allies in your Presence Regenerate # Life per second"]="Ally Life per second",
        ["#% increased Presence Area of Effect"]="Presence Area of Effect %"
    };
    // Effects no local plan can value. Reading them keeps the comparison and the sheet totals exact.
    static readonly Dictionary<string,string> Other=new(StringComparer.OrdinalIgnoreCase) {
        ["+#% to Maximum Fire Resistance"]="Maximum Fire Resistance",
        ["+#% to Maximum Cold Resistance"]="Maximum Cold Resistance",
        ["+#% to Maximum Lightning Resistance"]="Maximum Lightning Resistance",
        ["+#% to Maximum Chaos Resistance"]="Maximum Chaos Resistance",
        ["+#% to all Maximum Elemental Resistances"]="Maximum Elemental Resistances",
        ["+#% of Armour also applies to Elemental Damage"]="Armour applied to Elemental Damage %",
        ["Gain Deflection Rating equal to #% of Evasion Rating"]="Deflection from Evasion %",
        ["#% additional Physical Damage Reduction"]="Physical Damage Reduction %",
        ["Hits against you have #% reduced Critical Damage Bonus"]="Enemy Critical Damage Bonus reduction %",
        ["#% of Damage taken Recouped as Life"]="Damage Recouped as Life %",
        ["#% of Damage taken Recouped as Mana"]="Damage Recouped as Mana %",
        ["#% of Damage is taken from Mana before Life"]="Damage taken from Mana %",
        ["#% reduced Slowing Potency of Debuffs on You"]="Slowing Potency reduction %",
        ["Debuffs on you expire #% faster"]="Debuff expiry speed %",
        ["+# to Maximum Rage"]="Maximum Rage",
        ["Gain # Rage when Hit by an Enemy"]="Rage when Hit",
        ["#% increased Magnitude of Damaging Ailments you inflict"]="Damaging Ailment Magnitude %",
        ["#% increased Magnitude of Ailments you inflict"]="Ailment Magnitude %",
        ["#% increased Magnitude of Bleeding you inflict"]="Bleeding Magnitude %",
        ["#% increased Magnitude of Poison you inflict"]="Poison Magnitude %",
        ["#% increased Ignite Magnitude"]="Ignite Magnitude %",
        ["#% increased Withered Magnitude"]="Withered Magnitude %",
        ["#% increased Decay inflicted"]="Decay %",
        ["Damaging Ailments deal damage #% faster"]="Damaging Ailment speed %",
        ["#% increased Duration of Damaging Ailments on Enemies"]="Damaging Ailment Duration %",
        ["+#% to Physical Damage over Time Multiplier"]="Physical Damage over Time Multiplier %",
        ["+#% to Fire Damage over Time Multiplier"]="Fire Damage over Time Multiplier %",
        ["+#% to Cold Damage over Time Multiplier"]="Cold Damage over Time Multiplier %",
        ["+#% to Chaos Damage over Time Multiplier"]="Chaos Damage over Time Multiplier %",
        ["Causes #% increased Stun Buildup"]="Stun Buildup %",
        ["Break #% increased Armour"]="Armour Break %",
        ["#% increased Projectile Speed"]="Projectile Speed %",
        ["Bow Attacks have +#% Surpassing chance to fire an additional Projectile"]="Bow extra Projectile chance %",
        ["+#% Surpassing chance to fire an additional Projectile"]="Extra Projectile chance %",
        ["+#% Surpassing chance to Pierce a target"]="Pierce chance %",
        ["#% reduced Movement Speed Penalty from using Skills while moving"]="Skill Movement Penalty reduction %",
        ["#% chance when you gain a Power Charge to gain an additional Power Charge"]="Extra Power Charge chance %",
        ["#% chance when you gain a Frenzy Charge to gain an additional Frenzy Charge"]="Extra Frenzy Charge chance %",
        ["#% chance when you gain an Endurance Charge to gain an additional Endurance Charge"]="Extra Endurance Charge chance %",
        ["Flasks gain # charges per Second"]="Flask charges per Second",
        ["Life Flasks gain # charges per Second"]="Life Flask charges per Second",
        ["Mana Flasks gain # charges per Second"]="Mana Flask charges per Second",
        ["Charms gain # charges per Second"]="Charm charges per Second",
        // 1.22.0. Implicit, corrupted and desecrated modifiers.
        ["Damage Penetrates #% Fire Resistance"]="Fire Penetration %",
        ["Damage Penetrates #% Cold Resistance"]="Cold Penetration %",
        ["Damage Penetrates #% Lightning Resistance"]="Lightning Penetration %",
        ["Damage Penetrates #% Elemental Resistances"]="Elemental Penetration %",
        ["Hits with this Weapon Penetrate #% Fire Resistance"]="Fire Penetration %",
        ["Hits with this Weapon Penetrate #% Cold Resistance"]="Cold Penetration %",
        ["Hits with this Weapon Penetrate #% Lightning Resistance"]="Lightning Penetration %",
        ["+#% to all maximum Resistances"]="Maximum Resistances",
        ["#% increased Melee Strike Range with this weapon"]="Melee Strike Range %",
        ["Grants # Rage on Hit"]="Rage on hit",
        ["# Life gained when you Block"]="Life on Block",
        ["# Mana gained when you Block"]="Mana on Block",
        ["Generate # Glory when you kill an enemy"]="Glory on kill",
        ["+#% to maximum Block chance"]="Maximum Block Chance %",
        ["+#% to Block chance"]="Extra Block Chance %",
        ["#% chance to Maim on Hit"]="Maim Chance %",
        ["Breaks # Armour on Hit"]="Armour Broken on hit",
        ["Break Armour equal to #% of Physical Damage dealt"]="Armour Break by hit %",
        ["Loads # additional bolts"]="Additional Bolts",
        ["Grenade Skills have +# Cooldown Use"]="Grenade Cooldown Uses",
        ["Grenade Skills have +# Cooldown Uses"]="Grenade Cooldown Uses",
        ["Grenade Skills Fire # additional Projectiles"]="Grenade Projectiles",
        ["#% increased Cooldown Recovery Rate for Grenade Skills"]="Grenade Recovery %",
        ["Grenades have #% chance to activate a second time"]="Grenade second activation %",
        ["Skills which create Fissures have a #% chance to create an additional Fissure"]="Extra Fissure chance %",
        ["#% Surpassing chance for Slam Skills you use yourself to cause an Aftershock"]="Slam Aftershock chance %",
        ["#% Surpassing chance for Mace Slam Skills you use yourself to cause an Aftershock"]="Slam Aftershock chance %",
        ["#% increased Warcry Cooldown Recovery Rate"]="Warcry Recovery %",
        ["#% increased Duration of Lightning Ailments"]="Lightning Ailment time %",
        ["+# to Shade Limit"]="Shade Limit",
        ["+# to Trap Limit"]="Trap Limit",
        ["#% increased Cooldown Recovery Rate for throwing Traps"]="Trap Cooldown Recovery %",
        ["Bow Attacks fire # additional Arrows"]="Bow extra Arrows",
        ["Projectiles have #% chance to Chain an additional time from terrain"]="Terrain Chain chance %",
        ["#% increased Quantity of Gold Dropped by Slain Enemies"]="Gold Quantity %",
        ["Warcries Empower # additional Attacks"]="Warcry Empowered Attacks",
        ["Empowered Attacks deal #% increased Damage"]="Empowered Attack Damage %",
        ["Invocated Spells deal #% more Damage"]="Invocated Spell Damage %",
        ["Companions deal #% increased Damage"]="Companion Damage %",
        ["Companions have #% increased Attack Speed"]="Companion Attack Speed %",
        ["#% increased bonuses gained from Shapeshifting forms"]="Shapeshift bonus %",
        ["Remnants you create have #% increased effect"]="Remnant effect %",
        ["#% increased Life Regeneration rate"]="Life Regeneration Rate %",
        ["#% increased Spirit Reservation Efficiency of Skills"]="Spirit Reservation Efficiency %",
        ["#% increased Magnitude of Shock you inflict"]="Shock Magnitude %",
        ["Ignites you inflict deal Damage #% faster"]="Ignite speed %",
        ["Bleeding you inflict deals damage #% faster"]="Bleeding speed %",
        ["Hits have #% reduced Critical Hit Chance against you"]="Enemy Crit reduction %",
        ["+#% of Armour also applies to Chaos Damage"]="Armour vs Chaos %",
        ["#% chance for Flasks you use to not consume Charges"]="Flask Charges kept %",
        ["#% chance for Charms you use to not consume Charges"]="Charm Charges kept %",
        ["Charms applied to you have #% increased Effect"]="Charm effect %",
        ["Attacks Gain #% of Damage as Extra Physical Damage"]="Attack Extra Physical %",
        ["Attacks Gain #% of Damage as Extra Fire Damage"]="Attack Extra Fire %",
        ["Attacks Gain #% of Damage as Extra Cold Damage"]="Attack Extra Cold %",
        ["Attacks Gain #% of Damage as Extra Lightning Damage"]="Attack Extra Lightning %",
        ["Attacks Gain #% of Damage as Extra Chaos Damage"]="Attack Extra Chaos %",
        ["#% increased Skill Effect Duration"]="Skill Effect Duration %",
        ["#% increased Cooldown Recovery Rate"]="Cooldown Recovery %",
        ["#% increased effect of Arcane Surge on you"]="Arcane Surge effect %",
        ["#% increased amount of Life Leeched"]="Life Leeched amount %",
        // 1.23.0. Plain lines of unique items.
        ["#% increased Area of Effect"]="Area of Effect %",
        ["#% increased Area of Effect for Attacks"]="Attack Area of Effect %",
        ["#% increased Accuracy Rating"]="Accuracy Rating %",
        ["+# to Ailment Threshold"]="Ailment Threshold",
        ["#% increased Mana Cost Efficiency"]="Mana Cost Efficiency %",
        ["#% increased Life Recovery rate"]="Life Recovery Rate %",
        ["#% increased Projectile Speed with this Weapon"]="Projectile Speed %",
        ["Regenerate #% of maximum Life per second"]="Maximum Life per second %",
        ["#% increased Spirit Reservation Efficiency"]="Spirit Reservation Efficiency %"
    };
    // "An additional" is one.
    static readonly Dictionary<string,string> One=new(StringComparer.OrdinalIgnoreCase) {
        ["Bow Attacks fire an additional Arrow"]="Bow extra Arrows",
        ["Loads an additional bolt"]="Additional Bolts",
        ["Grenade Skills Fire an additional Projectile"]="Grenade Projectiles",
        ["Warcries Empower an additional Attack"]="Warcry Empowered Attacks"
    };
    // A displayed defence of 1.0 gear. No local plan values it yet.
    const string Ward="Runic Ward";
    static readonly string[] Damage=["Physical","Fire","Cold","Lightning","Chaos"];
    static readonly Regex Number=new(@"\d{1,4}(?:\.\d{1,2})?",RegexOptions.CultureInvariant),
        Range=new(@"^(?:Adds (\d{1,5}) to (\d{1,5}) (\w+) Damage to Spells|Allies in your Presence deal (\d{1,5}) to (\d{1,5}) (?:added|additional) Attack (\w+) Damage)$",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static readonly string[] Keys=[..Lines.Values,..Damage.Select(t=>"Spell Added "+t+" Damage"),..Damage.Select(t=>"Ally Added "+t+" Damage"),..Other.Values,Ward];
    static readonly HashSet<string> Known=[..Keys];
    static readonly HashSet<string> Rest=[..Other.Values,Ward];
    internal static bool Has(string key)=>Known.Contains(key) || GameLines.Names(key);
    internal static bool Casting(string key)=>Known.Contains(key) && !Rest.Contains(key);

    internal static bool Read(Item i,string line){
        if(One.TryGetValue(line,out var single)){i.Add(single,1);return true;}
        var number=Number.Match(line);
        if(!number.Success)return false;
        string shape=line[..number.Index]+"#"+line[(number.Index+number.Length)..];
        if(Lines.TryGetValue(shape,out var key) || Other.TryGetValue(shape,out key) || (key=GameLines.Stat(shape))!=null){
            i.Add(key,double.Parse(number.Value,System.Globalization.CultureInfo.InvariantCulture));return true;
        }
        // "20% reduced Spell Damage" takes away what the increase gives.
        string other=shape.StartsWith("#% reduced ",StringComparison.OrdinalIgnoreCase)?"#% increased "+shape[11..]:shape.StartsWith("Lose #% ",StringComparison.OrdinalIgnoreCase)?"Regenerate"+shape[4..]:
            shape.EndsWith("% slower",StringComparison.OrdinalIgnoreCase)?shape[..^6]+"faster":shape.Contains(" have #% reduced ",StringComparison.OrdinalIgnoreCase)?shape.Replace("#% reduced","#% increased",StringComparison.OrdinalIgnoreCase):"";
        if(other!="" && (Lines.TryGetValue(other,out key) || Other.TryGetValue(other,out key) || (key=GameLines.Stat(other))!=null)){
            i.Add(key,-double.Parse(number.Value,System.Globalization.CultureInfo.InvariantCulture));return true;
        }
        var range=Range.Match(line);
        if(!range.Success)return false;
        int at=range.Groups[1].Success?1:4;
        int low=int.Parse(range.Groups[at].Value),high=int.Parse(range.Groups[at+1].Value);
        string? type=Damage.FirstOrDefault(t=>t.Equals(range.Groups[at+2].Value,StringComparison.OrdinalIgnoreCase));
        if(type==null || low>high)return false;
        i.Add((at==1?"Spell":"Ally")+" Added "+type+" Damage",(low+high)/2d);
        return true;
    }
}
