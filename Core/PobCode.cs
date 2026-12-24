using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Lens;

public enum PobIssue { None, NotACode, Link, OtherGame, Broken }

// 1.14.0. Reads a Path of Building 2 export on this computer. It opens no link and asks no service.
// The code is foreign data: its size is limited, documents that define entities are refused, and every text goes through Normalize.
public static class PobCode {
    public const string Source="Path of Building";
    const int MostText=600_000,MostXml=12_000_000;
    static readonly string[] Hosts=["pobb.in","pob.codes","poe.ninja","maxroll.gg/poe2/pob","poe2.ninja"];

    // A link leads to the page that holds the code. The player copies it there.
    public static bool IsLink(string? text){
        string t=(text??"").Trim();
        if(t.Length is 0 or >512 || t.Any(char.IsWhiteSpace))return false;
        t=Regex.Replace(t,@"^https?://(www\.)?","",RegexOptions.IgnoreCase);
        return Hosts.Any(h=>t.StartsWith(h+"/",StringComparison.OrdinalIgnoreCase));
    }
    // Compressed text starts with the same few letters every time. A guide never looks like this.
    public static bool Looks(string? text){
        string t=(text??"").Trim();
        return t.Length is >=60 and <=MostText && t[0]=='e' && t[1] is 'N' or 'J' or 'A' or 'F' && t.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '+' or '/' or '=' or '\r' or '\n');
    }
    public static BuildBlueprint? Read(string? text,out PobIssue issue){
        issue=PobIssue.None;
        if(IsLink(text)){issue=PobIssue.Link;return null;}
        if(!Looks(text)){issue=PobIssue.NotACode;return null;}
        XElement root;
        try{root=Open(text!);}
        catch(Exception e) when(e is FormatException or InvalidDataException or XmlException or DecoderFallbackException or IOException){issue=PobIssue.Broken;return null;}
        if(root.Name.LocalName=="PathOfBuilding"){issue=PobIssue.OtherGame;return null;}
        if(root.Name.LocalName!="PathOfBuilding2"){issue=PobIssue.Broken;return null;}
        var guide=Convert(root);
        if(guide.PrimarySkills.Count==0 && guide.UniqueDependencies.Count==0 && guide.OptionalGear.Count==0){issue=PobIssue.Broken;return null;}
        return guide;
    }
    static XElement Open(string text){
        string code=Regex.Replace(text,@"\s+","").TrimEnd('=').Replace('-','+').Replace('_','/');
        var packed=System.Convert.FromBase64String(code.PadRight((code.Length+3)/4*4,'='));
        using var zip=new ZLibStream(new MemoryStream(packed),CompressionMode.Decompress);
        using var plain=new MemoryStream();
        var part=new byte[32768];
        for(int n;(n=zip.Read(part))>0;){
            if(plain.Length+n>MostXml)throw new InvalidDataException();
            plain.Write(part,0,n);
        }
        plain.Position=0;
        using var reader=XmlReader.Create(plain,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MostXml,CheckCharacters=false});
        // Nesting is flat in every export. Deep nesting would only serve to exhaust the stack.
        while(reader.Read())if(reader.Depth>24)throw new InvalidDataException();
        plain.Position=0;
        using var again=XmlReader.Create(plain,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MostXml,CheckCharacters=false});
        return XElement.Load(again);
    }
    static string At(XElement? e,string name)=>(string?)e?.Attribute(name)??"";
    static string Known(string value)=>value.Equals("None",StringComparison.OrdinalIgnoreCase)||value=="nil"?"":value;
    static bool On(XElement e)=>At(e,"enabled")!="false" && At(e,"removed")!="true";
    // The set that is open in Path of Building. An old export may have no sets at all.
    static XElement? Chosen(XElement? tab,string set,string active)=>tab==null?null:
        tab.Elements(set).FirstOrDefault(e=>At(e,"id")==At(tab,active))??tab.Elements(set).FirstOrDefault();
    static string Title(XElement? set)=>Regex.Replace(At(set,"title"),@"\s*\{[\d,\s]*\}\s*|\^x[0-9A-Fa-f]{6}|\^\d","").Trim();

    static BuildBlueprint Convert(XElement root){
        var build=root.Element("Build");
        var guide=new BuildBlueprint{
            Class=Known(At(build,"className")),Ascendancy=Known(At(build,"ascendClassName")),
            SourceKind="clipboard",AnalyzerProvider=Source,AnalyzedAt=DateTimeOffset.UtcNow
        };
        var skills=root.Element("Skills");
        var skillSet=Chosen(skills,"SkillSet","activeSkillSet");
        // The main group first. Its number counts every group, also one that is switched off.
        var groups=(skillSet??skills)?.Elements("Skill").ToList()??[];
        if(int.TryParse(At(build,"mainSocketGroup"),out int main) && main>=1 && main<=groups.Count){var first=groups[main-1];groups.RemoveAt(main-1);groups.Insert(0,first);}
        var primary=new List<string>();var supports=new List<string>();
        // A group with a source is a skill that an item grants.
        foreach(var group in groups.Where(g=>On(g) && Known(At(g,"source"))=="")){
            var gems=group.Elements("Gem").Where(On).ToArray();
            var active=gems.Where(g=>!Support(g)).ToArray();
            if(int.TryParse(At(group,"mainActiveSkill"),out int pick) && pick>=1 && pick<=active.Length)primary.Add(At(active[pick-1],"nameSpec"));
            primary.AddRange(active.Select(g=>At(g,"nameSpec")));
            supports.AddRange(gems.Where(Support).Select(g=>At(g,"nameSpec")));
        }
        guide.PrimarySkills=primary.Where(n=>n.Trim()!="").ToList();guide.SupportGems=supports.Where(n=>n.Trim()!="").ToList();

        var items=root.Element("Items");
        var texts=new Dictionary<string,string>();
        foreach(var e in items?.Elements("Item")??[])texts[At(e,"id")]=string.Concat(e.Nodes().OfType<XText>().Select(t=>t.Value));
        var counts=new Dictionary<string,int>();
        var itemSet=Chosen(items,"ItemSet","activeItemSet");
        foreach(var slot in (itemSet??items)?.Elements("Slot")??[]){
            string name=At(slot,"name");
            if(!Places.TryGetValue(name,out var place) || !texts.TryGetValue(At(slot,"itemId"),out var text))continue;
            var lines=text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            int at=Array.FindIndex(lines,l=>l.StartsWith("Rarity:",StringComparison.OrdinalIgnoreCase));
            if(at<0 || at+1>=lines.Length)continue;
            string rarity=lines[at][7..].Trim().ToUpperInvariant();
            bool named=rarity is "UNIQUE" or "RELIC" or "RARE" && at+2<lines.Length;
            if(rarity is "UNIQUE" or "RELIC"){guide.UniqueDependencies.Add(lines[at+1]);continue;}
            // The base matters for a weapon and for the defence type of armour. A ring's base says little.
            if(named && place!="")guide.OptionalGear.Add(place+": "+lines[at+2]);
            if(rarity!="RARE")continue;
            foreach(var (words,stat) in Wanted)
                if(lines.Skip(at+3).Any(l=>words.IsMatch(l)))counts[stat]=counts.GetValueOrDefault(stat)+1;
        }
        // One appearance may be chance, unless only boots or weapons can have it.
        guide.StatPriorities=counts.Where(c=>c.Value>1 || c.Key is "Movement Speed" or "Spirit" or "Skill Level")
            .OrderByDescending(c=>c.Value).ThenBy(c=>c.Key,StringComparer.Ordinal).Take(8).Select(c=>c.Key).ToList();

        string[] titles=[..new[]{(skills,"SkillSet"),(items,"ItemSet")}.SelectMany(x=>x.Item1?.Elements(x.Item2)??[]).Select(Title).Where(t=>t!="").Distinct(StringComparer.OrdinalIgnoreCase)];
        string open=Title(skillSet)!=""?Title(skillSet):Title(itemSet);
        if(titles.Length>1){
            guide.Variants=titles.ToList();
            if(open!="")guide.Warnings.Add(Words.PobSet(open,titles.Length));
        }
        string who=guide.Ascendancy!=""?guide.Ascendancy:guide.Class;
        guide.Title=string.Join("  ·  ",new[]{guide.PrimarySkills.FirstOrDefault()??"",who}.Where(t=>t!=""));
        guide.Normalize(out bool filtered);
        if(filtered)guide.Warnings.Insert(0,Words.BlueprintInjectionFiltered);
        return guide;
    }
    static bool Support(XElement gem)=>At(gem,"skillId").StartsWith("Support",StringComparison.OrdinalIgnoreCase) || At(gem,"gemId").Contains("/SupportGem",StringComparison.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> Places=new(StringComparer.OrdinalIgnoreCase){
        ["Weapon 1"]="Main Hand",["Weapon 2"]="Off Hand",["Weapon 1 Swap"]="Main Hand II",["Weapon 2 Swap"]="Off Hand II",
        ["Helmet"]="Helmet",["Body Armour"]="Body",["Gloves"]="Gloves",["Boots"]="Boots",["Amulet"]="",["Ring 1"]="",["Ring 2"]="",["Ring 3"]="",["Belt"]=""
    };
    static Regex Any(string pattern)=>new(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    static readonly (Regex Words,string Stat)[] Wanted=[
        (Any(@"to maximum Life$"),"Life"),(Any(@"to maximum Energy Shield$|increased (?:maximum )?Energy Shield$"),"Energy Shield"),
        (Any(@"to maximum Mana$"),"Mana"),(Any(@"\d\)?% to (?:Fire|all Elemental)\b.*Resistances?$"),"Fire Resistance"),
        (Any(@"\d\)?% to (?:Cold|all Elemental)\b.*Resistances?$|and Cold Resistances$"),"Cold Resistance"),
        (Any(@"\d\)?% to (?:Lightning|all Elemental)\b.*Resistances?$|and Lightning Resistances$"),"Lightning Resistance"),
        (Any(@"\d\)?% to Chaos Resistance$|and Chaos Resistances$"),"Chaos Resistance"),(Any(@"increased Movement Speed$"),"Movement Speed"),
        (Any(@"increased Attack Speed$|increased Attack and Cast Speed$"),"Attack Speed"),(Any(@"increased Cast Speed$|increased Attack and Cast Speed$"),"Cast Speed"),
        (Any(@"to Level of all .*Skills$"),"Skill Level"),(Any(@"to Spirit$"),"Spirit"),(Any(@"increased Spell Damage$"),"Spell Damage"),
        (Any(@"^(?:\{[^}]*\})*Minions .*Damage"),"Minion Damage"),(Any(@"Critical Hit Chance"),"Critical Hit Chance"),(Any(@"Critical Damage Bonus"),"Critical Damage Bonus"),
        (Any(@"Adds .*Lightning Damage"),"Added Lightning Damage"),(Any(@"Adds .*Fire Damage"),"Added Fire Damage"),(Any(@"Adds .*Cold Damage"),"Added Cold Damage"),
        (Any(@"Adds .*Physical Damage"),"Added Physical Damage"),(Any(@"Adds .*Chaos Damage"),"Added Chaos Damage"),(Any(@"to Accuracy Rating$"),"Accuracy Rating"),
        (Any(@"increased Rarity of Items found$"),"Item Rarity")];
}
