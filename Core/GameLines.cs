using System.Globalization;
using System.Text.RegularExpressions;

namespace Lens;

// 1.22.0. Every modifier line equipment can have and every skill gem with its kinds, its weapons and what it gives or uses, from the game data of GameLines.txt.
// It tells a line the game knows from one that was copied wrong, reads plain increases as stats, and finds what an item gives to the recorded skills.
public static class GameLines {
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    static readonly Regex Number=new(@"\d+(?:\.\d+)?",Plain),
        // "#% increased X" and "+# to Maximum X" say all there is to say. Anything with a condition, a price or a total behind it stays an effect.
        Simple=new(@"^(?:#% increased ([A-Z][A-Za-z' ]{3,31})|\+# to (Maximum [A-Z][A-Za-z ]{3,23}))$",Plain),
        Tricky=new(@"\b(?:if|while|when|per|during|against|on|with|from|for|to|as|also|every|each|you|your|taken|cost|requirements?|penalty|strength|dexterity|intelligence|attributes?|resistances?|life|energy shield|mana|spirit|armour|evasion|defences|block|effects?|bonus(?:es)?|equipped|modifiers?|enem(?:y|ies)|allies|monsters?|reservation|consumed|delay|sockets?|gems?|quality|charges used|size|fish|fishing|amount|runic|rating|beam|ailments|cooldown)\b",Plain|RegexOptions.IgnoreCase);
    sealed record Skill(string[] Kinds,string[] Weapons,string[] Gives,string[] Uses);
    sealed record Data(Dictionary<string,Skill> Skills,HashSet<string> Lines,Dictionary<string,string> Stats,Dictionary<string,string> Passives);
    static readonly Lazy<Data> data=new(Load);
    static Data Load(){
        using var reader=new StreamReader(typeof(GameLines).Assembly.GetManifestResourceStream("Affixary.GameLines.txt")!);
        var skills=new Dictionary<string,Skill>(StringComparer.OrdinalIgnoreCase);
        var lines=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var stats=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var passives=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        bool gems=true,named=false;
        while(reader.ReadLine() is string line){
            if(gems && line.StartsWith("# ",StringComparison.Ordinal))continue;
            if(line=="="){named=!gems;gems=false;continue;}
            if(named){int bar=line.IndexOf('|');passives[bar<0?line:line[..bar]]=bar<0?"":line[(bar+1)..];continue;}
            if(gems){
                string[] parts=line.Split('|');string[] Part(int at)=>at<parts.Length?parts[at].Split(',',StringSplitOptions.RemoveEmptyEntries):[];
                skills[parts[0]]=new(Part(1),Part(2),Part(3),Part(4));continue;
            }
            lines.Add(line);
            if(Simple.Match(line) is {Success:true} m && !Tricky.IsMatch(m.Groups[1].Success?m.Groups[1].Value:""))
                stats[line]=m.Groups[1].Success?CultureInfo.InvariantCulture.TextInfo.ToTitleCase(m.Groups[1].Value).Replace(" Of "," of ")+" %":m.Groups[2].Value;
        }
        return new(skills,lines,stats,passives);
    }
    internal static string Shape(string line)=>Number.Replace(line,"#");
    // A line of the game, whatever its numbers are. "Bonded: " stands before the lines of a rune that only some characters gain.
    public static bool Knows(string line)=>Passive(line)!=null || data.Value.Lines.Contains(Shape(line.StartsWith(Bonded,StringComparison.Ordinal)?line[Bonded.Length..]:line)) || Legacy.IsMatch(line);
    const string Bonded="Bonded: ",Allocates="Allocates ";
    static string? Passive(string line)=>line.StartsWith(Allocates,StringComparison.Ordinal)?data.Value.Passives.GetValueOrDefault(line[Allocates.Length..]):null;
    // The totals a line speaks of. An anointed amulet only names its passive, the game data tells which totals that one changes.
    internal static string Told(string line)=>Passive(line)??line;
    // The data holds a placeholder where the item names one of its flasks.
    static readonly Regex Legacy=new(@"^Legacy of (?:Amethyst|Aquamarine|Basalt|Bismuth|Diamond|Gold|Granite|Jade|Quartz|Quicksilver|Ruby|Sapphire|Silver|Stibnite|Sulphur|Topaz)(?:\(\.\.\.\))?$",Plain);
    // The stat of a plain line, or null.
    internal static string? Stat(string shape)=>data.Value.Stats.GetValueOrDefault(shape);
    static readonly Lazy<HashSet<string>> names=new(()=>[..data.Value.Stats.Values]);
    public static IEnumerable<string> StatNames=>names.Value;
    internal static bool Names(string key)=>names.Value.Contains(key);
    internal static string[]? Kinds(string skill)=>data.Value.Skills.GetValueOrDefault(skill)?.Kinds;
    // The weapons a skill can be used with. Empty when it works with any, or nobody knows.
    public static string[] Weapons(string skill)=>data.Value.Skills.GetValueOrDefault(skill)?.Weapons??[];
    // What a skill builds up and what it spends: "power", "rage", "poison".
    public static string[] Gives(string skill)=>data.Value.Skills.GetValueOrDefault(skill)?.Gives??[];
    public static string[] Uses(string skill)=>data.Value.Skills.GetValueOrDefault(skill)?.Uses??[];
}

// What a modifier line needs to do anything, held against the recorded skills. A line for grenades is worth nothing without one.
public static class SkillUse {
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Cut=new(@" (?:if|while|when|per|for each|against|during) ",Any),
        // What happens to the character needs no skill, and allies may be other players.
        Aside=new(@"\btaken\b|\b(?:against|on|hit|hits) you\b|\bBlock|\bImmune\b|\bHit by\b|\bThorns\b|\bAllies\b|\bAlly\b|\bAttacks?(?: Speed)? and Cast\b|\bParr|\bcannot\b",Any),
        Level=new(@"\bLevel of all (Fire|Cold|Lightning|Chaos|Physical)( Spell)? Skills\b|^(Fire|Cold|Lightning|Chaos|Physical)( Spell)? Skill Levels$",Any);
    // The first word that fits decides. A companion that attacks needs a companion, not an attack.
    static readonly (Regex Word,string Kind)[] Words=[..new[]{
        (@"Companions?","companion"),("Minions?","minion"),("Totems?","totem"),("Grenades?","grenade"),("Warcr(?:y|ies)","warcry"),("Heralds?","herald"),("Banners?","banner"),
        ("Remnants?","remnant"),("Slams?","slam"),("Shapeshift(?:ing|ed)?","shapeshift"),("Invocat(?:ed|ion)","invocation"),("Traps?","trap"),("Mark(?:s| Skills?)","mark"),("Curses?","curse"),
        ("Projectiles?|Arrows?","projectile"),("Melee","melee"),("Spells?|Cast Speed","spell"),("Attacks?|Accuracy","attack")}
        .Select(x=>(new Regex(@"\b(?:"+x.Item1+@")\b",Any),x.Item2))];
    // Nearly every build has one of these, so having it is no news.
    static readonly string[] Common=["attack","spell"];
    // The kinds a line needs. Empty when it works for everyone or nobody can tell.
    public static string[] Needs(string line){
        if(Aside.IsMatch(line))return [];
        if(Level.Match(line) is {Success:true} m){
            int at=m.Groups[1].Success?1:3;string element=m.Groups[at].Value.ToLowerInvariant();
            return m.Groups[at+1].Success?["spell",element]:[element];
        }
        string[] Of(string text)=>Words.Where(x=>x.Word.IsMatch(text)).Select(x=>x.Kind).Take(1).ToArray();
        int cut=Cut.Match(line) is {Success:true} c?c.Index:line.Length;
        return Of(line[..cut]) is {Length:>0} own?own:Of(line[cut..]);
    }
    static readonly Regex Granted=new(@"^Grants Skill: (?:Level \d+ )?(.+)$",Any);
    // The recorded skills with their kinds, the main one first. Null when there is none or one of them is not known.
    static (string Name,string[] Kinds)[]? Skills(Profile p,params Item?[] items){
        if(!p.Skills.Any(g=>!g.Support))return null;
        var list=new List<(string,string[])>();
        foreach(var g in p.Skills.OrderByDescending(g=>g==p.MainGem)){
            string[]? kinds=GameLines.Kinds(g.Name)??g.Tags?.ToLowerInvariant().Split(", ");
            if(kinds==null){if(g.Support)continue;return null;}
            list.Add((g.Name,kinds));
        }
        if(p.TargetBuild is {HasData:true} guide)foreach(string name in guide.PrimarySkills)if(GameLines.Kinds(name) is {} kinds)list.Add((name,kinds));
        foreach(var item in items.Concat(Rules.InUse(p).Select(p.ReadSlot)))foreach(string grant in item?.Grants??[])
            if(Granted.Match(grant) is {Success:true} m)list.Add((m.Groups[1].Value,GameLines.Kinds(m.Groups[1].Value)??[]));
        return [..list];
    }
    internal static (string Name,string[] Kinds)[]? Recorded(Profile p,Item[] gear)=>Skills(p,gear);
    static bool Has(Profile p,(string Name,string[] Kinds)[] skills,string[] needs)=>
        skills.Any(s=>needs.All(s.Kinds.Contains)) || needs is [string one] && (one switch{"attack"=>!p.Casting,"spell"=>p.Caster,"minion"=>p.Summoner,"projectile"=>p.Bow,_=>false}) ||
        // A weapon hit can be of any element, whatever the gem says.
        needs is ["physical"] && !p.Casting;
    // True when the recorded skills are known and none of them can use the line.
    public static bool Idle(Profile p,string line)=>Needs(line) is {Length:>0} needs && Skills(p) is {} skills && !Has(p,skills,needs);
    // The first line that only the new item has and no recorded skill can use, with the kind of skill it asks for.
    public static (string Line,string Kind)? Wasted(Profile p,Item item,string slot){
        if(item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn || Skills(p,item) is not {} skills)return null;
        var kept=worn.Lines.Select(GameLines.Shape).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(string line in item.Lines)
            if(!kept.Contains(GameLines.Shape(line)) && Needs(line) is {Length:>0} needs && !Has(p,skills,needs))return (line,Kind(needs));
        return null;
    }
    internal static string Kind(string[] needs)=>string.Join(" ",needs.Reverse().Select(k=>char.ToUpperInvariant(k[0])+k[1..]));
    public static string Context(Profile p,Item item,string slot){
        if(item.Unidentified || p.ReadSlot(slot) is not {Unidentified:false} worn || Skills(p,item) is not {} skills)return "";
        var other=HandSwap.Falls(p,item,slot);
        string Of(IEnumerable<string> mine,IEnumerable<string> theirs){
            var kept=theirs.Select(GameLines.Shape).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var idle=new List<string>();var used=new List<string>();
            foreach(string line in mine.Where(l=>!kept.Contains(GameLines.Shape(l))).Distinct()){
                if(Needs(line) is not {Length:>0} needs)continue;
                string kind=Kind(needs);
                if(!Has(p,skills,needs))idle.Add($"\"{line}\" does nothing, none of them is a {kind} skill");
                else if(needs.Any(k=>!Common.Contains(k)) && skills.Where(s=>needs.All(s.Kinds.Contains)).Select(s=>s.Name).Distinct().Take(2).ToArray() is {Length:>0} by)used.Add($"\"{line}\" works for {string.Join(" and ",by)}");
            }
            return string.Join("; ",idle.Concat(used).Take(4));
        }
        string next=Of(item.Lines,worn.Lines.Concat(other?.Lines??[])),now=Of(worn.Lines.Concat(other?.Lines??[]),item.Lines);
        if(next=="" && now=="")return "";
        return $"Skill use {slot}: recorded skills are {string.Join(", ",skills.Select(s=>s.Name).Distinct().Take(8))}."+(next==""?"":$" Candidate: {next}.")+(now==""?"":$" Equipped: {now}.");
    }
}
