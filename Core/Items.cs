using System.Globalization;
using System.Text.RegularExpressions;

namespace Lens;

public static class Slots
{
    public static readonly string[] All = ["Main I","Off I","Main II","Off II","Helmet","Body","Gloves","Boots","Belt","Amulet","Ring L","Ring R"];
    public static readonly Dictionary<string,string> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Daggers"]="Dagger", ["Bows"]="Bow", ["Crossbows"]="Crossbow", ["Quivers"]="Quiver",
        ["Wands"]="Wand", ["Staves"]="Staff", ["Quarterstaves"]="Quarterstaff", ["Spears"]="Spear",
        ["One Hand Maces"]="Mace", ["Two Hand Maces"]="Great mace", ["Sceptres"]="Sceptre",
        ["One Hand Swords"]="Sword", ["Two Hand Swords"]="Great sword", ["Claws"]="Claw",
        ["One Hand Axes"]="Axe", ["Two Hand Axes"]="Great axe", ["Talismans"]="Talisman",
        ["Traps"]="Trap", ["Flails"]="Flail",
        ["Shields"]="Shield", ["Targes"]="Shield", ["Tower Shields"]="Shield", ["Crest Shields"]="Shield", ["Foci"]="Focus", ["Bucklers"]="Buckler",
        ["Rings"]="Ring", ["Amulets"]="Amulet", ["Belts"]="Belt", ["Boots"]="Boots", ["Gloves"]="Gloves",
        ["Body Armours"]="Body", ["Helmets"]="Helmet"
    };
    // Nothing goes in the other hand. A bow is the exception, it takes a quiver.
    public static bool BothHands(string kind)=>kind is "Staff" or "Crossbow" or "Quarterstaff" or "Great sword" or "Great axe" or "Great mace" or "Talisman" or "Trap";
    public static bool Shared(string s) => !s.Contains(" I");
    public static string Set(string s) => s.EndsWith(" II") ? "II" : "I";
    public static string[] For(string k) => k switch {
        "Ring"=>["Ring L","Ring R"],
        "Quiver" or "Shield" or "Focus" or "Buckler"=>["Off I","Off II"],
        "Dagger" or "Mace" or "Sword" or "Axe" or "Claw" or "Flail" or "Sceptre" or "Wand"=>["Main I","Off I","Main II","Off II"],
        _ when All.Contains(k)=>[k],
        _=>["Main I","Main II"]
    };
}
public sealed class Item
{
    public required string Raw, Name, Base, Kind, Rarity;
    public bool Vendor;
    internal Item Copy(){
        var clone=(Item)MemberwiseClone();
        clone.Stats=new(Stats);clone.Needs=new(Needs);clone.Unmet=[..Unmet];clone.Unknown=[..Unknown];clone.Grants=[..Grants];clone.Lines=[..Lines];
        return clone;
    }
    public string Price=>VendorOffer.Price(Raw);
    // The text for a request. What the player wrote on the item, a price for example, stays here.
    internal string Sent=>Unnoted(Raw);
    internal static string Unnoted(string raw)=>raw.Contains("Note:",StringComparison.OrdinalIgnoreCase)?Regex.Replace(Regex.Replace(raw,@"\n-{5,}[ \t]*(?:\n[ \t]*Note:[^\n]*)+(?=\n-{5,}|$)","",RegexOptions.IgnoreCase),@"\n[ \t]*Note:[^\n]*","",RegexOptions.IgnoreCase):raw;
    public int Level, Ilvl, Sockets, Quality, Prefixes, Suffixes;
    public bool Corrupt, Unidentified;
    // Nothing can be changed on it any more, for a reason other than corruption.
    internal bool Final;
    // How far a melee weapon hits, 0 when it does not say. No number on the card, but a shorter one is a loss, see Dominance.
    internal double Reach;
    public Dictionary<string,int> Needs = new();
    // The game marks what the character lacked at the moment of the copy, "Level" or an attribute.
    public HashSet<string> Unmet = new();
    public List<string> Unknown = new();
    public List<string> Grants = new();
    // Every modifier line without its markers, read or not.
    public List<string> Lines = new();
    // Lines whose effect has no stat. The game data tells them from text that was copied wrong.
    public IEnumerable<string> Effects=>Unknown.Where(l=>Raw.Contains(l,StringComparison.Ordinal)).Select(Reader.Clean);
    // What may still hide a total. A line of the game that speaks of no total hides none.
    public bool Unsettled=>Unknown.Any(l=>!Raw.Contains(l,StringComparison.Ordinal) || !GameLines.Knows(Reader.Clean(l)) || SheetEffect.Touches(Reader.Clean(l)));
    // Fractured and desecrated modifiers appear as a line marker or, with advanced descriptions, as a header.
    public bool Special=>Array.Exists(SpecialMarks,m=>Raw.Contains(m,StringComparison.OrdinalIgnoreCase));
    static readonly string[] SpecialMarks=["(fractured)","(desecrated)","{ Fractured ","{ Desecrated ","Fractured Item"];
    // The first part of the item that the local score does not cover, or null.
    public string? Unscored=>Unknown.FirstOrDefault()??Stats.Keys.FirstOrDefault(CasterMods.Has)??Grants.FirstOrDefault();
    public Dictionary<string,double> Stats = new();
    public double this[string key] => Stats.GetValueOrDefault(key);
    public void Add(string key,double v) => Stats[key]=this[key]+v;
    public bool Weapon => Slots.For(Kind)[0]=="Main I";
    public bool Armour => Kind is "Helmet" or "Body" or "Boots" or "Gloves" or "Shield" or "Focus" or "Buckler";
    public double Hit => Types.Sum(t=>this[t]);
    public double Rate => Hit*this["APS"]*(1-Weaker/100.0);
    // "40% less Attack Damage" on the weapon itself. The damage printed on it does not have this in it.
    internal int Weaker {get{
        foreach(string line in Unknown.Select(Reader.Clean))if(line.EndsWith("% less Attack Damage",StringComparison.OrdinalIgnoreCase) && int.TryParse(line[..line.IndexOf('%')],NumberStyles.None,CultureInfo.InvariantCulture,out int less) && less<100)return less;
        return 0;
    }}
    public static readonly string[] Types=["Physical","Lightning","Cold","Fire","Chaos","Elemental"];
    public static readonly string[] Res=["Fire res","Cold res","Lightning res","Chaos res"];
    public static readonly string[] Attr=["Str","Dex","Int"];
}

public static class Reader
{
    static readonly Dictionary<string,string> Flat = new(StringComparer.OrdinalIgnoreCase) {
        ["maximum life"]="Life", ["maximum mana"]="Mana", ["accuracy rating"]="Accuracy",
        ["strength"]="Str", ["dexterity"]="Dex", ["intelligence"]="Int", ["spirit"]="Spirit",
        ["maximum energy shield"]="ES", ["evasion rating"]="Evasion", ["armour"]="Armour",
        ["energy shield"]="ES", ["critical damage bonus"]="Crit bonus", ["stun threshold"]="Stun threshold",
        ["stun and ailment threshold"]="Stun threshold"
    };
    static readonly Dictionary<string,string> Inc = new(StringComparer.OrdinalIgnoreCase) {
        ["movement speed"]="Move %", ["attack speed"]="Attack %", ["cast speed"]="Cast %",
        ["critical hit chance"]="Crit %", ["critical damage bonus"]="Crit bonus", ["physical damage"]="Physical %",
        ["elemental damage with attacks"]="Elemental %", ["elemental damage"]="Elemental %",
        ["lightning damage"]="Lightning %", ["chaos damage"]="Chaos %", ["projectile damage"]="Projectile %",
        ["melee damage"]="Melee %", ["attack damage"]="Damage %", ["damage"]="Damage %",
        ["mana regeneration rate"]="Mana regen %", ["light radius"]="Light radius %",
        ["mana recovery from flasks"]="Mana flask %", ["life recovery from flasks"]="Life flask %",
        ["evasion"]="Evasion %", ["rarity of items found"]="Item rarity %", ["evasion rating"]="Evasion %", ["armour"]="Armour %",
        ["energy shield"]="ES %", ["maximum energy shield"]="ES %", ["maximum life"]="Life %"
    };
    // Only literal patterns owned by the parser reach Rx. They exceed the runtime's shared regex cache.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> patterns=new();
    static Match Rx(string l,string regex)=>patterns.GetOrAdd(regex,static pattern=>
        new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150))).Match(l);
    static double D(string s) => double.Parse(s,CultureInfo.InvariantCulture);
    static int N(string s) => int.Parse(s,CultureInfo.InvariantCulture);
    // The line that closes the bracket opened here, or -1 when the section or the modifier ends before.
    static int NoteEnd(string[] lines,int at){
        for(int n=at,open=0;n<lines.Length && (n==at || !lines[n].StartsWith("-----") && !lines[n].StartsWith("{ "));n++)
            if((open+=lines[n].Count(c=>c=='(')-lines[n].Count(c=>c==')'))<=0)return n;
        return -1;
    }
    public static Item Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text) || text.Length>16384 || text.Contains('\0')) throw Bad();
        // The game writes this above the name of an item the character cannot use now. The item is the same one without it.
        string raw=Unusable.Replace(text.Trim().Replace("\r","").TrimStart('\uFEFF'),"$1");
        var lines=raw.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(lines.Length<5 || lines.Length>200 || lines.Any(l=>l.Length>400)) throw Bad();
        int stop=Array.FindIndex(lines,l=>l.StartsWith("-----"));
        if(stop is <3 or >4 || !lines[0].StartsWith("Item Class: ") || !lines[1].StartsWith("Rarity: ")) throw Bad();
        if(!Slots.Kinds.TryGetValue(lines[0][12..].Trim(),out var kind)) throw new FormatException("Unsupported equipment class. Copy an English gear tooltip.");
        var i=new Item {Raw=raw, Name=lines[2], Base=lines[stop-1], Kind=kind,Rarity=lines[1][8..].Trim()};
        if(i.Rarity is not ("Normal" or "Magic" or "Rare" or "Unique") || i.Name.Length>110 || i.Base.Length>110) throw Bad();
        var (story,ends)=i.Rarity=="Unique"?Story(lines):(lines.Length,lines.Length);
        double raised=0;bool slotted=false;
        for(int at=stop+1;at<lines.Length;at++)
        {
            string line=lines[at];
            // An explanation in brackets below a modifier, on one line or more. The last section of a Unique may tell a story.
            // One that never closes is read like any other line, so it cannot take the modifiers below it along.
            if(line.StartsWith('(') && !(line.Length>1 && char.IsDigit(line[1])) && NoteEnd(lines,at) is >=0 and var last){at=last;continue;}
            if(at>=story && at<ends)continue;
            // Every quiver ends with this. As an unread modifier it switched off every check of Attributes and Resistances.
            if(line.Equals("Can only be equipped if you are wielding a Bow.",StringComparison.OrdinalIgnoreCase))continue;
            // The price is read on its own. As an unread modifier it switched off the resistance check of every offer.
            if(VendorOffer.CostLines(lines,at) is >0 and var cost){at+=cost-1;continue;}
            if(line.StartsWith("-----") || line==i.Kind) continue;
            if(line.StartsWith('{') && line.EndsWith('}')){
                if(Rx(line,@"^\{ (?:\w+ )?Prefix Modifier\b").Success) i.Prefixes++;
                if(Rx(line,@"^\{ (?:\w+ )?Suffix Modifier\b").Success) i.Suffixes++;
                raised=Rx(line,@"— (\d{1,3})% Increased \}$") is {Success:true} by?D(by.Groups[1].Value):0;
                continue;
            }
            string l=Clean(line);
            if(l is "Corrupted" or "Twice Corrupted"){i.Corrupt=true;continue;}
            if(l is "Sanctified" or "Unmodifiable"){i.Final=true;continue;}
            // It shows what the next currency would do and changes nothing on the item.
            if(l=="Hinekora's Lock")continue;
            if(l=="Unidentified" || Rx(l,@"^Unidentified \(Tier \d{1,2}\)$").Success){i.Unidentified=true;continue;}
            if(l is "Requirements:" or "Requires:" or "Mirrored" or "Split" or "Fractured Item")continue;
            if(l.StartsWith("Note:",StringComparison.OrdinalIgnoreCase) || l.StartsWith("Reload Time:",StringComparison.OrdinalIgnoreCase))continue;
            if(Rx(l,@"^Weapon Range: (\d+(?:\.\d+)?) metres?(?: \(augmented\))?$") is {Success:true} reach){i.Reach=D(reach.Groups[1].Value);continue;}
            if(l.StartsWith("Grants Skill: ")){i.Grants.Add(l);continue;}
            if(l.StartsWith("Sockets:")){ i.Sockets=l[8..].Split([' ','-'],StringSplitOptions.RemoveEmptyEntries).Length;continue; }
            if(l.StartsWith("Requires: ")||l.StartsWith("Requirements: ")){
                foreach(string piece in Whole(line)[(line.IndexOf(':')+1)..].Split(',',StringSplitOptions.TrimEntries))
                    if(!Requirement(i,Clean(piece),Lacks(piece))) i.Unknown.Add(Clean(piece));
                continue;
            }
            if(i.Weapon && line.StartsWith("Elemental Damage: ",StringComparison.OrdinalIgnoreCase)){
                foreach(var part in Whole(line)[(line.IndexOf(':')+1)..].Split(',',StringSplitOptions.TrimEntries)){
                    var roll=Rx(part,@"^(\d{1,6})\s*[-–]\s*(\d{1,6})(?:\s*\((fire|cold|lightning)\))?(?:\s*\(augmented\))?$");
                    if(!roll.Success || N(roll.Groups[1].Value)>N(roll.Groups[2].Value))throw Bad();
                    string type=Item.Types.FirstOrDefault(t=>t.Equals(roll.Groups[3].Value,StringComparison.OrdinalIgnoreCase))??"Elemental";
                    i.Add(type,(D(roll.Groups[1].Value)+D(roll.Groups[2].Value))/2);
                }
                continue;
            }
            if(i.Weapon && l.Equals("Damage of Ambushing Hits with this weapon is Lucky",StringComparison.OrdinalIgnoreCase)){
                i.Add("Lucky ambush",1);continue;
            }
            if(Requirement(i,l,Lacks(line)))continue;
            if(l.StartsWith("Item Class:") || l.StartsWith("Rarity:"))throw Bad();
            Match m=Rx(l,@"^Item Level: (\d{1,3})$");
            if(m.Success){if(i.Ilvl!=0)throw Bad();i.Ilvl=N(m.Groups[1].Value);continue;}
            m=Rx(l,@"^(Armour|Evasion Rating|Evasion|Energy Shield|Runic Ward|Quality|Critical Hit Chance|Critical Strike Chance|Attacks per Second|Block Chance|Spirit): \+?(\d{1,6}(?:\.\d{1,3})?)%?$");
            if(m.Success){
                string key=m.Groups[1].Value switch {"Evasion Rating"=>"Evasion","Energy Shield"=>"ES","Critical Hit Chance" or "Critical Strike Chance"=>"Base crit","Attacks per Second"=>"APS","Block Chance" or "Block chance"=>"Block %",var k=>k};
                if(key=="Quality") i.Quality=(int)D(m.Groups[2].Value);
                else { if(i.Stats.ContainsKey(key))throw Bad(); i.Add(key,D(m.Groups[2].Value)); }
                continue;
            }
            m=Rx(l,@"^(Physical|Cold|Fire|Lightning|Chaos|Elemental) Damage: (.+)$");
            if(m.Success && i.Weapon){
                foreach(var range in m.Groups[2].Value.Split(',',StringSplitOptions.TrimEntries)){
                    var a=Rx(range,@"^(\d{1,6})\s*[-–]\s*(\d{1,6})$");
                    if(!a.Success || N(a.Groups[1].Value)>N(a.Groups[2].Value))throw Bad();
                    i.Add(m.Groups[1].Value,(D(a.Groups[1].Value)+D(a.Groups[2].Value))/2);
                }
                continue;
            }
            // What the belt gives in all, its own modifiers included.
            m=Rx(l,@"^Charm Slots: (\d)$");
            if(m.Success){if(slotted)throw Bad();slotted=true;i.Add("Charm slots",N(m.Groups[1].Value));continue;}
            // A catalyst names the modifiers it raises.
            m=Rx(l,@"^Quality(?: \([A-Za-z ]+\))?: \+?(\d{1,3})%(?: \([A-Za-z ]+\))?$");
            if(m.Success){i.Quality=N(m.Groups[1].Value);continue;}
            // The detailed view shows such a modifier without the part the catalyst adds. Only the line above it tells how much that is.
            if(raised>0 && !line.EndsWith(Fixed,StringComparison.Ordinal))l=Raise(l,raised);
            i.Lines.Add(l);
            if(slotted && CharmSlots(l).Success)continue;
            if(!Mod(i,l)) i.Unknown.Add(line);
        }
        if(i.Ilvl is <1 or >100 || i.Level>100 || i["APS"]>20 || i.Sockets>12 || i.Quality>100)throw Bad();
        if(i.Armour && i["Armour"]+i["Evasion"]+i["ES"]+i["Runic Ward"]+i["Block %"]==0 && !Bare(i.Base))i.Unknown.Add("Missing base defences");
        if(i.Weapon && i.Kind is not ("Wand" or "Staff" or "Sceptre") && (i["APS"]<=0 || i.Hit<=0)) i.Unknown.Add("Incomplete attack values");
        if(i.Rarity is "Magic" or "Rare" && !i.Unidentified && raw.Split("Item Level:").Last().Split('\n').Skip(1).All(l=>l.Trim().Length==0||l.StartsWith("----"))) i.Unknown.Add("Missing modifiers");
        return i;
    }
    // These bases have no defences of their own, so nothing is missing from the copy.
    static bool Bare(string name)=>name.EndsWith("Garment",StringComparison.Ordinal) || name.EndsWith("Featherweight Boots",StringComparison.Ordinal) || name.EndsWith("Fists of Stone",StringComparison.Ordinal) ||
        Rx(name,@"\bGolden (?:Plate|Caligae|Greaves|Bracers|Wreath|Visage)\b").Success;
    // Records of older versions still hold that line.
    internal static string Usable(string raw)=>Unusable.Replace(raw,"$1");
    static readonly Regex Unusable=new(@"\A(Item Class: [^\n]*\n\s*Rarity: [^\n]*\n)\s*You cannot use this item\b[^\n]*\n\s*-{5,}[^\n]*\n",RegexOptions.CultureInvariant),
        Roll=new(@"(?<![\d.])\d+(?:\.\d+)?",RegexOptions.CultureInvariant);
    const string Fixed=" — Unscalable Value";
    static string Raise(string line,double by)=>Roll.Replace(line,x=>{
        bool parts=x.Value.Contains('.');
        double value=D(x.Value)*(100+by)/100;
        // The game cuts, it does not round.
        return (parts?Math.Floor(value*100+1e-6)/100:Math.Floor(value+1e-6)).ToString("0.##",CultureInfo.InvariantCulture);
    });
    static readonly string[] States=["Corrupted","Twice Corrupted","Mirrored","Sanctified","Unmodifiable","Split","Fractured Item","Hinekora's Lock"];
    // Where the story of a Unique stands: its last section, below another one with modifiers. In the detailed view every modifier has a line above it.
    // Otherwise a line that is known or holds a number is a modifier, and the section is read like any other.
    static (int From,int To) Story(string[] lines){
        int level=Array.FindIndex(lines,l=>l.StartsWith("Item Level:",StringComparison.Ordinal));
        var nothing=(lines.Length,lines.Length);
        if(level<0)return nothing;
        bool heads=lines.Any(l=>l.StartsWith("{ ",StringComparison.Ordinal));
        for(int to=lines.Length;to>level;){
            int from=Array.FindLastIndex(lines,to-1,to-level,l=>l.StartsWith("-----"))+1;
            if(from==to){to=from-1;continue;}
            if(from<=level+1)return nothing;
            var part=lines[from..to];
            if(VendorOffer.CostLines(lines,from)==part.Length || part.All(l=>States.Contains(l) || l.StartsWith("Note:",StringComparison.OrdinalIgnoreCase) || l.StartsWith("Can only be equipped",StringComparison.Ordinal))){to=from-1;continue;}
            if(lines[(level+1)..(from-1)].All(l=>l.StartsWith("-----")))return nothing;
            bool story=!part.Any(l=>l.StartsWith("{ ",StringComparison.Ordinal) || l.StartsWith("Grants Skill",StringComparison.Ordinal) || l.EndsWith("(rune)",StringComparison.Ordinal) || l.EndsWith("(enchant)",StringComparison.Ordinal) || l.EndsWith("(implicit)",StringComparison.Ordinal)) &&
                (heads || !part.Any(l=>l.Any(char.IsDigit) || GameLines.Knows(Clean(l)) || Mod(new Item{Raw="",Name="",Base="",Kind="Ring",Rarity="Unique"},Clean(l))));
            return story?(from,to):nothing;
        }
        return nothing;
    }
    // The game writes 1,043 on a weapon. In a list a space follows the comma.
    static readonly Regex Thousands=new(@"(?<=\d),(?=\d{3}(?!\d))",RegexOptions.CultureInvariant);
    static string Whole(string line)=>line.Contains(',')?Thousands.Replace(line,""):line;
    static Match CharmSlots(string l)=>Rx(l,@"^(?:Has )?\+?(\d) Charm Slots?$");
    internal static string Clean(string line){
        if(line.EndsWith(Fixed,StringComparison.Ordinal))line=line[..^Fixed.Length];
        line=Whole(line);
        string l=Regex.Replace(line,@"\((?:augmented|implicit|rune|added rune|enchant|crafted|corrupted|fractured|desecrated|sanctified|mirrored|unmet|fire|cold|lightning|chaos|physical|[+-]?\d+(?:\.\d+)?\s*[-–]\s*[+-]?\d+(?:\.\d+)?)\)","",RegexOptions.IgnoreCase).Trim();
        // A removed marker leaves two spaces, as in "36 (augmented) Dex".
        while(l.Contains("  "))l=l.Replace("  "," ");
        return l;
    }
    static FormatException Bad()=>new("Copy one complete English item with Ctrl+C, including Item Level.");
    static bool Lacks(string text)=>text.Contains("(unmet)",StringComparison.OrdinalIgnoreCase);
    static bool Requirement(Item i,string s,bool lacks)
    {
        Match m=Rx(s,@"^(Level|Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?):?\s+(\d{1,4})$");
        if(!m.Success) m=Rx(s,@"^(\d{1,4}) (Str(?:ength)?|Dex(?:terity)?|Int(?:elligence)?)$");
        if(!m.Success)return false;
        bool reverse=char.IsDigit(s[0]);
        int v=N(m.Groups[reverse?1:2].Value);
        string k=m.Groups[reverse?2:1].Value[..3];
        if(k=="Lev") i.Level=v; else i.Needs[k]=v;
        if(lacks)i.Unmet.Add(k=="Lev"?"Level":k);
        return true;
    }
    // The stats of one modifier text on its own, as they count off weapons and armour.
    internal static Dictionary<string,double> Stats(string text){
        var i=new Item{Kind="Ring",Rarity="Rare",Raw="",Name="",Base=""};
        foreach(string line in text.Split(" / "))Mod(i,line);
        return i.Stats;
    }
    static int Sign(Match m)=>m.Groups[2].Value.Equals("reduced",StringComparison.OrdinalIgnoreCase)?-1:1;
    static bool Mod(Item i,string l)
    {
        var m=Rx(l,@"^([+-]?\d{1,4})% to (all Elemental|Fire|Cold|Lightning|Chaos)(?: and (Fire|Cold|Lightning|Chaos))? Resistances?$");
        if(m.Success){
            foreach(var key in Item.Res)
                if((m.Groups[2].Value=="all Elemental" && key!="Chaos res") || l.Contains(key.Split(' ')[0])) i.Add(key,N(m.Groups[1].Value));
            return true;
        }
        m=Rx(l,@"^([+-]?\d{1,5})%? to (.+)$");
        if(m.Success){
            int n=N(m.Groups[1].Value); string t=m.Groups[2].Value;
            if(t=="all Attributes"){ foreach(string k in Item.Attr)i.Add(k,n);return true; }
            var pair=Rx(t,@"^(Strength|Dexterity) and (Dexterity|Intelligence)$");
            if(pair.Success && pair.Groups[1].Value!=pair.Groups[2].Value){ foreach(int part in new[]{1,2})i.Add(pair.Groups[part].Value[..3],n);return true; }
            if(Flat.TryGetValue(t,out var key)){
                if(!i.Armour || key is not ("ES" or "Evasion" or "Armour")) i.Add(key,n);
                return true;
            }
            var skill=Rx(t,@"^Level of all (?:(Melee|Projectile|Lightning|Chaos|Attack|Dagger|Bow|Spell|Minion|Trap|Fire|Cold|Physical|Elemental|Quarterstaff|Crossbow|Spear|Mace|Sword|Axe|Claw)( Spell)?\s+)?Skills$");
            if(skill.Success){i.Add((skill.Groups[1].Success?skill.Groups[1].Value:"All")+(skill.Groups[2].Success?" Spell":"")+" levels",n);return true;}
        }
        m=Rx(l,@"^(\d{1,4})% (increased|reduced) (.+)$");
        if(m.Success && Inc.TryGetValue(m.Groups[3].Value,out string? inc)){
            // Local rolls are already included in displayed item properties.
            if(i.Weapon && inc is "Attack %" or "Physical %" or "Crit %")return true;
            if(i.Armour && inc is "Armour %" or "Evasion %" or "ES %")return true;
            i.Add(inc,m.Groups[2].Value.Equals("reduced",StringComparison.OrdinalIgnoreCase)?-N(m.Groups[1].Value):N(m.Groups[1].Value));return true;
        }
        m=Rx(l,@"^(\d{1,4})% (increased|reduced) Attack and Cast Speed$");
        if(m.Success && !i.Weapon){int n=Sign(m)*N(m.Groups[1].Value);i.Add("Attack %",n);i.Add("Cast %",n);return true;}
        // Critical and bow lines limited to attacks. They keep their own keys, because spells do not benefit.
        m=Rx(l,@"^(\d{1,4})% increased (Critical Hit Chance for Attacks|Critical Damage Bonus for Attack Damage|Damage with Bow Skills)$");
        if(m.Success){
            i.Add(char.ToUpperInvariant(m.Groups[2].Value[0])=='D'?"Bow Damage %":m.Groups[2].Value.Contains("Chance",StringComparison.OrdinalIgnoreCase)?"Attack Critical Hit Chance %":"Attack Critical Damage Bonus",N(m.Groups[1].Value));
            return true;
        }
        // Off armour pieces a combined increase applies to the whole character.
        m=Rx(l,@"^(\d{1,4})% increased (Armour|Evasion) and (Evasion|Energy Shield)$");
        if(m.Success && !i.Armour){
            foreach(int part in new[]{2,3})i.Add(m.Groups[part].Value.Contains(' ')?"ES %":m.Groups[part].Value.Equals("Armour",StringComparison.OrdinalIgnoreCase)?"Armour %":"Evasion %",N(m.Groups[1].Value));
            return true;
        }
        // The displayed requirements already include these lines.
        if(i.Needs.Count>0 && Rx(l,@"^(?:\d{1,3}% (?:reduced|increased) (?:Attribute Requirements|(?:Strength|Dexterity|Intelligence) Requirement)|[+-]\d{1,4} (?:Strength|Dexterity|Intelligence) Requirement)$").Success)return true;
        if(l.Equals("Has no Attribute Requirements",StringComparison.OrdinalIgnoreCase))return true;
        // The displayed Spirit of a sceptre already includes its own increase.
        if(i.Kind=="Sceptre" && i["Spirit"]>0 && Rx(l,@"^\d{1,4}% (?:increased|reduced) Spirit$").Success)return true;
        // The displayed Critical Hit Chance and Physical Damage of a weapon already include these.
        if(i.Weapon && i["Base crit"]>0 && Rx(l,@"^[+-]\d{1,2}(?:\.\d{1,2})?% to Critical Hit Chance$").Success)return true;
        if(i.Weapon && i.Hit>0 && l.Equals("No Physical Damage",StringComparison.OrdinalIgnoreCase))return true;
        m=Rx(l,@"^\+(\d{1,4}) to maximum Runic Ward$");
        if(m.Success){if(!i.Armour || i["Runic Ward"]==0)i.Add("Runic Ward",N(m.Groups[1].Value));return true;}
        m=Rx(l,@"^([+-]\d{1,4}) to (Armour|Evasion Rating) and (Evasion Rating|Energy Shield)$");
        if(m.Success){if(!i.Armour)foreach(int part in new[]{2,3})i.Add(Flat[m.Groups[part].Value],N(m.Groups[1].Value));return true;}
        m=Rx(l,@"^Adds (\d{1,5}) to (\d{1,5}) (Physical|Cold|Fire|Lightning|Chaos) Damage( to Attacks)?$");
        if(m.Success){
            if(!i.Weapon || m.Groups[4].Success)i.Add("Added "+m.Groups[3].Value,(D(m.Groups[1].Value)+D(m.Groups[2].Value))/2);
            return true;
        }
        if(i.Armour && Rx(l,@"^\d+% increased (Armour|Evasion(?: Rating)?) and (Evasion(?: Rating)?|Energy Shield)$").Success)return true;
        if(i.Armour && Rx(l,@"^\d+% increased (?:Armour, Evasion and Energy Shield|Defences)$").Success)return true;
        if(i["Runic Ward"]>0 && Rx(l,@"^\d+% increased Runic Ward$").Success)return true;
        // The displayed Block chance already includes its own increase.
        if(i["Block %"]>0 && Rx(l,@"^\d{1,3}% increased Block chance$").Success)return true;
        m=Rx(l,@"^(?:Regenerate )?(\d{1,4}(?:\.\d+)?) Life (?:Regeneration )?per second$");
        if(m.Success){i.Add("Life/s",D(m.Groups[1].Value));return true;}
        m=Rx(l,@"^Gain (\d{1,4}) (Life|Mana) per enemy killed$");
        if(m.Success){i.Add(m.Groups[2].Value+" on kill",N(m.Groups[1].Value));return true;}
        // Thorns is a separate effect. Never include it in the weapon hit or flat attack damage.
        m=Rx(l,@"^(?:Adds? )?(\d{1,5})(?:\s*(?:to|[-–])\s*(\d{1,5}))? (Physical|Fire|Cold|Lightning|Chaos) Thorns Damage$");
        if(m.Success){
            int low=N(m.Groups[1].Value),high=m.Groups[2].Success?N(m.Groups[2].Value):low;
            if(high<low)return false;
            string type=Item.Types.First(t=>t.Equals(m.Groups[3].Value,StringComparison.OrdinalIgnoreCase));
            i.Add(type+" Thorns",(low+high)/2d);return true;
        }
        m=Rx(l,@"^(\d{1,3})% increased (?:(?:Physical|Fire|Cold|Lightning|Chaos) )?Thorns Damage$");
        if(m.Success){i.Add("Thorns %",N(m.Groups[1].Value));return true;}
        m=Rx(l,@"^(\d{1,3})% (increased|reduced) (?:(Stun Recovery|Stun Threshold|Ailment Threshold)|(Freeze|Shock|Ignite|Chill|Bleeding|Poison) Duration on you)$");
        if(m.Success){
            i.Add((m.Groups[3].Success?m.Groups[3].Value:m.Groups[4].Value+" duration reduction").ToLowerInvariant()+" %",(m.Groups[3].Success?1:-1)*Sign(m)*N(m.Groups[1].Value));return true;
        }
        m=Rx(l,@"^(\d{1,3})% reduced Duration of Bleeding on You$");
        if(m.Success){i.Add("bleeding duration reduction %",N(m.Groups[1].Value));return true;}
        // Physical attack leech is conditional sustain, not a flat resource or a damage roll.
        m=Rx(l,@"^Leech (\d{1,3}(?:\.\d{1,3})?)% of Physical Attack Damage as (Mana|Life)$");
        if(!m.Success)m=Rx(l,@"^(\d{1,3}(?:\.\d{1,3})?)% of Physical Attack Damage Leeched as (Mana|Life)$");
        // Weapons word the same effect as a property of their own hits.
        if(!m.Success && i.Weapon)m=Rx(l,@"^Leeches (\d{1,3}(?:\.\d{1,3})?)% of Physical Damage as (Mana|Life)$");
        if(m.Success && D(m.Groups[1].Value) is >0 and <=100){
            i.Add((m.Groups[2].Value.Equals("Mana",StringComparison.OrdinalIgnoreCase)?"Mana":"Life")+" leech %",D(m.Groups[1].Value));
            return true;
        }
        m=Rx(l,@"^Gain (\d{1,4}) (Life|Mana) per (?:enemy|target) hit (?:by|with) attacks$");
        if(!m.Success && i.Weapon)m=Rx(l,@"^Grants (\d{1,4}) (Life|Mana) per enemy hit$");
        if(m.Success){
            i.Add((m.Groups[2].Value.Equals("Mana",StringComparison.OrdinalIgnoreCase)?"Mana":"Life")+" on hit",N(m.Groups[1].Value));return true;
        }
        // Using fewer charges is the good side, so the two directions swap there.
        m=Rx(l,@"^(\d{1,3})% (increased|reduced) (?:((?:Flask|Charm) Charges gained|(?:Flask|Charm) Effect Duration|Flask (?:Life|Mana) Recovery rate)|((?:Flask|Charm) Charges used))$");
        if(m.Success){
            i.Add((m.Groups[3].Success?m.Groups[3]:m.Groups[4]).Value.ToLowerInvariant()+" %",(m.Groups[3].Success?1:-1)*Sign(m)*N(m.Groups[1].Value));return true;
        }
        // Away from a belt, a Unique takes the Charms away again in the next line.
        m=CharmSlots(l);
        if(m.Success && (i.Kind=="Belt" || l.StartsWith("Has ",StringComparison.OrdinalIgnoreCase) && !l.Contains('+'))){i.Add("Charm slots",N(m.Groups[1].Value));return true;}
        m=Rx(l,@"^Gain (\d{1,3})% of Damage as Extra Chaos Damage$");
        if(m.Success){i.Add("Extra chaos %",N(m.Groups[1].Value));return true;}
        return CasterMods.Read(i,l);
    }
}
