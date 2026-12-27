using System.Text;
namespace Lens;

public static class ChatDraft
{
    const string EnglishRule="Explain in English. Keep English game terms.";
    const string TurkishRule="Açıklama doğal Türkçe olsun. Oyun terimlerini her alanda İngilizce adlarıyla bırak.";
    internal static string PlainAdvice=>Prompts.English?"[EN] For each candidate, give 1-2 short, concrete sentences naming the slot, worn and candidate items, the exact action (equip now, keep worn, stash only with a concrete condition, sell/disenchant, or check missing info) and the main net stat change. "+EnglishRule:"Her aday için 1-2 kısa ve somut cümlede slot ve eşya adlarıyla hangisini çıkarıp hangisini takacağımı, mevcut eşyada kalıp kalmayacağımı, somut koşulla mı saklayacağımı yoksa satıp/disenchant mı edeceğimi ve en önemli net farkı yaz. " + TurkishRule;
    internal static string LanguageRule=>Prompts.English?EnglishRule:TurkishRule;
    public static string Compose(Profile p,Item item,string? worn=null,ReviewLog? history=null)=>
        ContextEngine.Compose(p,[item],worn,history).ReplaceLineEndings("\r\n");
    public static string Equipped(Profile p,Item item,string slot)=>ContextEngine.Compose(p,[item],slot,null,anonymous:true);
    public static string StatName(string key)=>key switch{
        "Str"=>"Strength","Dex"=>"Dexterity","Int"=>"Intelligence",
        "Fire res"=>"Fire Resistance","Cold res"=>"Cold Resistance",
        "Lightning res"=>"Lightning Resistance","Chaos res"=>"Chaos Resistance",
        "ES"=>"Energy Shield","ES %"=>"Energy Shield %","Accuracy"=>"Accuracy Rating",
        "Move %"=>"Movement Speed %","Attack %"=>"Attack Speed %","Cast %"=>"Cast Speed %",
        "Crit %"=>"Critical Hit Chance %","Crit bonus"=>"Critical Damage Bonus",
        "Added Physical"=>"Added Physical Damage","Added Cold"=>"Added Cold Damage",
        "Added Fire"=>"Added Fire Damage","Added Lightning"=>"Added Lightning Damage","Added Chaos"=>"Added Chaos Damage",
        "Physical %"=>"Physical Damage %","Elemental %"=>"Elemental Damage %",
        "Lightning %"=>"Lightning Damage %","Chaos %"=>"Chaos Damage %",
        "Projectile %"=>"Projectile Damage %","Melee %"=>"Melee Damage %","Damage %"=>"Damage %",
        "Life/s"=>"Life Regeneration per second","Life %"=>"maximum Life %","Maximum Life per second %"=>"maximum Life per second %","Mana regen %"=>"Mana Regeneration Rate %","Item rarity %"=>"Rarity of Items found %",
        "Base crit"=>"Base Critical Hit Chance","Block %"=>"Block Chance %","APS"=>"Attacks per Second","Charm slots"=>"Charm Slots","Stun threshold"=>"Stun Threshold",
        "Life flask %" or "Mana flask %"=>key[..4]+" Recovery from Flasks %","Light radius %"=>"Light Radius %","Extra chaos %"=>"Damage as Extra Chaos Damage %",
        "Life on kill" or "Mana on kill"=>key[..4]+" per Enemy killed","Life on hit" or "Mana on hit"=>key[..4]+" per Enemy hit","Life leech %" or "Mana leech %"=>key[..4]+" Leech %",
        "Lucky ambush"=>"Lucky Ambush Damage","Thorns %"=>"Thorns Damage %",
        _ when key.EndsWith(" Thorns",StringComparison.Ordinal)=>key+" Damage",
        _ when key.EndsWith(" duration reduction %",StringComparison.Ordinal)=>char.ToUpperInvariant(key[0])+key[1..^21]+" Duration reduction %",
        _ when key.EndsWith(" levels",StringComparison.Ordinal)=>$"{key[..^7]} Skill Levels",
        _ when key.Length>0 && char.IsLower(key[0])=>System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key),
        _=>key
    };
    // Already part of the weapon's damage per second.
    // A change of it is written with a percent sign.
    public static bool Percent(string key)=>key.EndsWith('%') || Item.Res.Contains(key) || key is "Crit bonus" or "Base crit" or "Attack Critical Damage Bonus" ||
        key.StartsWith("Maximum ",StringComparison.Ordinal) && key.Contains("Resistance");
    internal static bool Folded(string key)=>key=="APS" || Item.Types.Contains(key);
    public static readonly IReadOnlyList<string> DeltaKeys=[..Item.Attr,..Item.Res,"Life","Mana","Spirit","Armour","Evasion","ES","ES %",
        "Accuracy","Move %","Attack %","Cast %","Crit %","Crit bonus",
        "Added Physical","Added Cold","Added Fire","Added Lightning","Added Chaos",
        "Physical %","Elemental %","Lightning %","Chaos %","Projectile %","Melee %","Damage %","Attack Critical Hit Chance %","Attack Critical Damage Bonus","Bow Damage %",..CasterMods.Keys];
    internal static IEnumerable<(string Key,double Delta)> Changes(Item item,Item current)=>
        // Every line that was read. A fixed list used to hide item rarity, regeneration and everything new.
        DeltaKeys.Concat(item.Stats.Keys.Concat(current.Stats.Keys).Where(k=>!Folded(k)))
            .Distinct(StringComparer.Ordinal).Select(key=>(key,item[key]-current[key])).Where(x=>x.Item2!=0);
    internal static void AppendChanges(StringBuilder b,Item item,Item current,string slot){
        bool first=true;
        foreach(var (key,delta) in Changes(item,current)){
            if(first)b.Append(Prompts.DeltaItemBonuses(slot));else b.Append(", ");
            first=false;
            b.Append(StatName(key)).Append(' ').Append(delta.ToString("+0.##;-0.##;0",Prompts.Culture));
        }
        if(!first)b.AppendLine(".");
    }

}
