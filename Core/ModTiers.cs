using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lens;

// Tier 1 is the best roll of a modifier. Of is the number of tiers, or 0 when only the game's own header is known.
public sealed record ModTier(string Text,int Tier,int Of,bool Wanted) {
    // The level each tier needs, best tier first. Empty when the modifier is not in the game data.
    internal int[] Levels {get;init;}=[];
    // The place among the tiers a character of this level can find. 1 is the best of them, 0 means unknown.
    public int Place(int level)=>Levels.Length<Tier?0:Math.Max(1,Tier-Levels.Count(l=>l>level));
    // An application rule for "others may want this". It is not a price.
    public bool Strong=>Wanted && (Tier==1 && Of is 0 or >=3 || Tier==2 && Of is 0 or >=5);
    // "+44% to Fire Resistance" becomes "Fire Resistance". A sentence that starts with words is kept whole.
    public string Name=>string.Join(" + ",Text.Split(" / ").Select(l=>Regex.Replace(l,@"^(?:(?:Adds|Gain) )?[+-]?[\d.]+%?(?: to [\d.]+)?(?: (?:to|of|increased))? ","")));
}

// 1.14.0. Reads the tier of each modifier. The game's header wins, otherwise the value is looked up in the game data of ModTiers.txt.
// A line that two modifiers could have produced together has no certain tier and is left out.
public static class ModTiers {
    sealed record Ladder(char Side,(string[] Shapes,(double Low,double High)[][] Ranges,int Level)[] Tiers);
    static readonly RegexOptions Plain=RegexOptions.CultureInvariant;
    static readonly Regex Number=new(@"\(([\d.]+)-([\d.]+)\)|\d+(?:\.\d+)?",Plain),
        Rolled=new(@"\([+-]?[\d.]+\s*[-–]\s*[+-]?[\d.]+\)",Plain),Marker=new(@"\s*\((?:augmented|fractured|desecrated|sanctified|mirrored)\)|\s+—\s+Unscalable Value",Plain|RegexOptions.IgnoreCase),
        Foreign=new(@"\((?:implicit|rune|enchant|crafted|corrupted)\)",Plain|RegexOptions.IgnoreCase),
        Header=new(@"^\{ (?:\w+ )*(Prefix|Suffix) Modifier\b.*?(?:\(Tier: (\d{1,2})\))?[^()]*\}$",Plain),
        Good=new(@"maximum (?:Life|Energy Shield)|Resistances?$|Movement Speed$|Spell Damage|Added |^Adds .*Damage|increased (?:Physical|Fire|Cold|Lightning|Elemental|Chaos) Damage|Damage as Extra|Attack Speed|Cast Speed|Critical|to Level of all|Spirit|Rarity of Items|all Attributes|^Minions deal|increased (?:Armour|Evasion|Energy Shield)",Plain),
        Never=new(@"Thorns|Stun|Flask|Light Radius|Requirements|per enemy killed|Recovery|Threshold",Plain|RegexOptions.IgnoreCase);
    static readonly Lazy<Dictionary<string,Ladder[]>> data=new(Load);
    static readonly ConcurrentDictionary<string,ModTier[]> seen=new();

    static double D(string s)=>double.Parse(s,CultureInfo.InvariantCulture);
    static (string Shape,(double,double)[] Ranges) Shape(string line){
        var ranges=new List<(double,double)>();
        string shape=Number.Replace(line,m=>{
            bool span=m.Groups[1].Success;
            double a=D(span?m.Groups[1].Value:m.Value),b=span?D(m.Groups[2].Value):a;
            ranges.Add((Math.Min(a,b),Math.Max(a,b)));
            return "#";
        });
        return (shape.ToLowerInvariant(),[..ranges]);
    }
    static Dictionary<string,Ladder[]> Load(){
        using var reader=new StreamReader(typeof(ModTiers).Assembly.GetManifestResourceStream("Affixary.ModTiers.txt")!);
        var lines=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Where(l=>l[0]!='#').ToArray();
        var classes=lines[0].Split('|');
        var all=classes.Select(_=>new List<Ladder>()).ToArray();
        foreach(string line in lines.Skip(1)){
            var part=line.Split('|',3);
            var ladder=new Ladder(part[0][0],part[2].Split("||").Select(tier=>{
                int cut=tier.IndexOf(':');
                var shapes=tier[(cut+1)..].Split(" / ").Select(Shape).ToArray();
                return (shapes.Select(s=>s.Shape).ToArray(),shapes.Select(s=>s.Ranges).ToArray(),int.Parse(tier[..cut],CultureInfo.InvariantCulture));
            }).ToArray());
            foreach(string n in part[1].Split(','))all[int.Parse(n,CultureInfo.InvariantCulture)].Add(ladder);
        }
        return classes.Select((name,i)=>(name,i)).ToDictionary(x=>x.name,x=>all[x.i].ToArray(),StringComparer.OrdinalIgnoreCase);
    }

    public static ModTier[] Of(Item item){
        if(item.Unidentified || item.Rarity is not ("Magic" or "Rare"))return [];
        if(seen.Count>256)seen.Clear();
        return seen.GetOrAdd(item.Raw,_=>Find(item));
    }
    public static ModTier[] Strong(Item item)=>Of(item).Where(t=>t.Strong).ToArray();

    static ModTier[] Find(Item item){
        var lines=item.Raw.Split('\n',StringSplitOptions.TrimEntries);
        string kind=lines[0].StartsWith("Item Class: ",StringComparison.Ordinal)?lines[0][12..].Trim():"";
        var ladders=(data.Value.GetValueOrDefault(kind)??[]).Where(l=>char.IsLower(l.Side)).ToArray();
        int from=Array.FindIndex(lines,l=>l.StartsWith("Item Level:",StringComparison.Ordinal));
        if(from<0)return [];
        var result=new List<ModTier>();
        string Clean(string line)=>Marker.Replace(Rolled.Replace(line,""),"").Trim();
        ModTier Make(IEnumerable<string> text,int tier,Ladder? own){string t=string.Join(" / ",text);bool fits=own!=null && own.Tiers.Length>=tier;return new(t,tier,fits?own!.Tiers.Length:0,Good.IsMatch(t) && !Never.IsMatch(t)){Levels=fits?own!.Tiers.Select(x=>x.Level).ToArray():[]};}
        // With advanced descriptions the game groups the lines itself.
        if(lines.Skip(from).Any(l=>Header.IsMatch(l))){
            for(int i=from;i<lines.Length;i++){
                var head=Header.Match(lines[i]);
                if(!head.Success)continue;
                var body=new List<string>();
                while(i+1<lines.Length && lines[i+1]!="" && lines[i+1][0]!='{' && !lines[i+1].StartsWith("---",StringComparison.Ordinal))body.Add(Clean(lines[++i]));
                if(!head.Groups[2].Success || body.Count==0)continue;
                var shapes=body.Select(l=>Shape(l).Shape).Order().ToArray();
                char side=char.ToLowerInvariant(head.Groups[1].Value[0]);
                var own=ladders.FirstOrDefault(l=>l.Side==side && l.Tiers[0].Shapes.Order().SequenceEqual(shapes));
                int tier=int.Parse(head.Groups[2].Value,CultureInfo.InvariantCulture);
                if(tier>0)result.Add(Make(body,tier,own));
            }
            return [..result];
        }
        // Quality on jewellery raises the numbers above what was rolled.
        if(item.Quality>0 && !item.Armour && !item.Weapon)return [];
        var mods=lines.Skip(from+1).Where(l=>l!="" && !l.StartsWith("---",StringComparison.Ordinal) && !Foreign.IsMatch(l)).Select(l=>{var c=Clean(l);var s=Shape(c);return (Text:c,s.Shape,s.Ranges);}).ToArray();
        var here=mods.GroupBy(x=>x.Shape).ToDictionary(g=>g.Key,g=>g.ToArray());
        var possible=ladders.Where(l=>l.Tiers.Any(t=>t.Shapes.All(here.ContainsKey))).ToArray();
        var used=new HashSet<string>();
        foreach(var mod in mods){
            if(used.Contains(mod.Shape) || here[mod.Shape].Length>1)continue;
            // Prefix and suffix, or a plain and a combined modifier, may be added up in one line.
            var makers=possible.Where(l=>l.Tiers.Any(t=>t.Shapes.Contains(mod.Shape) && t.Shapes.All(here.ContainsKey))).ToArray();
            if(makers.Length!=1)continue;
            var fits=makers[0].Tiers.Select((t,n)=>(t,n)).Where(x=>x.t.Shapes.All(here.ContainsKey) && x.t.Shapes.Select((s,k)=>Inside(here[s][0].Ranges,x.t.Ranges[k])).All(ok=>ok)).ToArray();
            if(fits.Length!=1)continue;
            // A patch moved the rolls and items from before keep theirs. A value that both place differently has no certain tier.
            if(data.Value[kind].Any(l=>l.Side==char.ToUpperInvariant(makers[0].Side) && l.Tiers[0].Shapes.SequenceEqual(makers[0].Tiers[0].Shapes) &&
                l.Tiers.Select((t,n)=>(t,n)).Any(x=>x.n!=fits[0].n && x.t.Shapes.Select((s,k)=>Inside(here[s][0].Ranges,x.t.Ranges[k])).All(ok=>ok))))continue;
            var parts=fits[0].t.Shapes;
            // The other lines of a combined modifier must not come from anywhere else either.
            if(parts.Any(s=>possible.Count(l=>l.Tiers.Any(t=>t.Shapes.Contains(s) && t.Shapes.All(here.ContainsKey)))!=1))continue;
            used.UnionWith(parts);
            result.Add(Make(parts.Select(s=>here[s][0].Text),fits[0].n+1,makers[0]));
        }
        return [..result];
    }
    // For every modifier this class of item can have: a middle roll of the best tier up to this level.
    internal static IEnumerable<(char Side,Dictionary<string,double> Stats)> Best(Item item,int level){
        string kind=item.Raw.StartsWith("Item Class: ",StringComparison.Ordinal)?item.Raw[12..].Split('\n')[0].Trim():"";
        foreach(var ladder in data.Value.GetValueOrDefault(kind)??[]){
            if(char.IsUpper(ladder.Side))continue;
            int n=Array.FindIndex(ladder.Tiers,t=>t.Level<=level);
            if(n>=0)yield return (ladder.Side,new(Middle(ladder,n)));
        }
    }
    static readonly ConcurrentDictionary<(Ladder,int),Dictionary<string,double>> middles=new();
    static Dictionary<string,double> Middle(Ladder ladder,int n)=>middles.GetOrAdd((ladder,n),static key=>{
        var tier=key.Item1.Tiers[key.Item2];
        return Reader.Stats(string.Join(" / ",tier.Shapes.Select((shape,k)=>{
            int i=0;
            return Regex.Replace(shape,"#",_=>{var (low,high)=tier.Ranges[k][i++];return Math.Round((low+high)/2).ToString(CultureInfo.InvariantCulture);});
        })));
    });
    static bool Inside((double Low,double High)[] value,(double Low,double High)[] range)=>
        value.Length==range.Length && value.Zip(range).All(x=>x.First.Low>=x.Second.Low-1e-6 && x.First.Low<=x.Second.High+1e-6);
}
