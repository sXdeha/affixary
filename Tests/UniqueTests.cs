using System.Text.RegularExpressions;
using Lens;

// Every unique item and every base of the game, read as a player would copy them. The files come from scripts/BuildUniques.py.
static class UniqueTests {
    public static string[] Texts(string file)=>File.ReadAllText(file).Split('\n',2)[1].Split("\n====\n",StringSplitOptions.RemoveEmptyEntries).Select(t=>t.Trim()).ToArray();
    // Words that make a line count only sometimes. The second one holds the few that belong to a plain stat.
    static readonly Regex Asks=new(@"\b(?:if|while|when|per|during|against|recently|every|each|until|unless|after|on (?:low|full))\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        Plain=new(@"\bper (?:second|enemy killed|enemy hit)\b|^Gain \d+ Rage when Hit by an Enemy$|^Hits (?:have|against you)\b|\bagainst you$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // What Path of Building words in another way than the game.
    static readonly string[] Odd=["Incubating a new Modifier on drop","Freezes targets with Opening Blows, no more than once per enemy","Has 4 Augment Sockets","40% increased Spirit Reservation Efficiency"];
    static Item Of(string kind,string mods,string props="",string rarity="Unique")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\nTest Piece\nTest Base\n--------\n{(props==""?"":props+"\n--------\n")}Requires: Level 60, 90 Str\n--------\nItem Level: 80\n--------\n{mods}");
    public static void Run(Action<bool,string> check){
        var all=Texts(Path.Combine(AppContext.BaseDirectory,"Corpus","uniques.data"));
        var strange=new HashSet<string>();var loose=new HashSet<string>();var broken=new List<string>();int lines=0,stats=0;
        foreach(string text in all){
            Item i;try{i=Reader.Parse(text);}catch(Exception e){broken.Add(text.Split('\n')[2]+": "+e.Message);continue;}
            foreach(string u in i.Unknown.Where(u=>!i.Lines.Contains(u)))broken.Add(i.Name+": "+u);
            foreach(string l in i.Lines){
                lines++;bool read=!i.Unknown.Contains(l);if(read)stats++;
                if(!read && !GameLines.Knows(l) && !Odd.Contains(l))strange.Add(l);
                if(read && Asks.IsMatch(l) && !Plain.IsMatch(l))loose.Add(l);
            }
        }
        check(all.Length>=460 && broken.Count==0,$"every unique item can be copied ({all.Length}){string.Concat(broken.Take(5).Select(x=>"\n"+x))}");
        check(strange.Count==0,"every line of a unique item is known by the game data"+string.Concat(strange.Take(5).Select(x=>"\n"+x)));
        check(loose.Count==0,"no line with a condition is read as a plain stat"+string.Concat(loose.Take(5).Select(x=>"\n"+x)));
        check(stats>=1600,$"unique lines read as stats: {stats} of {lines}");
        // What the displayed values already hold is no separate effect.
        const string mace="Physical Damage: 30-60\nCritical Hit Chance: 10.00%\nAttacks per Second: 1.60";
        foreach(var (kind,line,props) in new[]{("One Hand Maces","+5% to Critical Hit Chance",mace),("One Hand Maces","+150 Strength Requirement",mace),("One Hand Maces","-15 Strength Requirement",mace),
            ("One Hand Maces","50% increased Strength Requirement",mace),("Sceptres","50% reduced Spirit","Spirit: 50"),("Body Armours","+75 to maximum Runic Ward","Armour: 300\nRunic Ward: 90"),
            ("Body Armours","Has no Attribute Requirements","Armour: 300"),("Gloves","+250 to Armour and Evasion Rating","Armour: 300\nEvasion Rating: 280")}){
            var with=Of(kind,line,props);var bare=Of(kind,"Culling Strike",props);
            check(with.Unknown.Count==0 && with.Stats.Count==bare.Stats.Count && with.Stats.All(x=>bare[x.Key]==x.Value),"already in the displayed values: "+line);
        }
        check(Of("Rings","+5% to Critical Hit Chance").Unknown.Count==1,"off a weapon the same line stays an effect");
        foreach(var (line,key,value) in new[]{("Lose 5% of maximum Life per second","Maximum Life per second %",-5d),("Regenerate 3% of maximum Life per second","Maximum Life per second %",3d),("Minions Revive 40% slower","Minion Revival Speed %",-40d),
            ("Minions have 23% reduced maximum Life","Minion Life %",-23d),("10% reduced Skill Speed","Skill Speed %",-10d),("20% reduced Stun Threshold","stun threshold %",-20d),("50% increased Flask Charges used","flask charges used %",-50d),
            ("13% reduced Flask Charges used","flask charges used %",13d),("40% increased Chill Duration on you","chill duration reduction %",-40d),("13% reduced Attack and Cast Speed","Cast %",-13d),("30% reduced Cooldown Recovery Rate","Cooldown Recovery %",-30d),
            ("+35 to maximum Runic Ward","Runic Ward",35d),("+250 to Armour and Evasion Rating","Evasion",250d),("15% increased Area of Effect","Area of Effect %",15d),("+125 to Ailment Threshold","Ailment Threshold",125d)})
            check(Of("Rings",line) is {Unknown.Count:0} i && i[key]==value,$"reads {line}");
        foreach(string line in new[]{"+25% to Fire Resistance while on Low Life","-1 to all Attributes per Level","Chaos Resistance is zero","10% reduced Intelligence","Regenerate 3% of maximum Life per second while on Low Life"})
            check(Of("Rings",line).Unknown.Count==1,"stays an effect: "+line);
        check(Of("Flails","+20 to Strength",mace).Kind=="Flail" && Slots.For("Flail").Contains("Off I"),"a flail is a one handed weapon");
        check(Reader.Parse("Item Class: Body Armours\nRarity: Unique\nTabula Test\nGarment\n--------\nItem Level: 80\n--------\nHas 3 Sockets").Unknown.SequenceEqual(["Has 3 Sockets"]) &&
            Reader.Parse("Item Class: Body Armours\nRarity: Rare\nTest Coat\nChain Mail\n--------\nItem Level: 80\n--------\n+20 to maximum Life").Unknown.Contains("Missing base defences"),"only a base without defences may show none");
    }
    static string Tell(Dictionary<string,double> d)=>string.Join(", ",d.Select(x=>x.Key+" "+x.Value.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)));
    // For the developer: what cannot be copied at all, what stays an effect, what the game data does not know, and what every line is read as.
    public static void Report(string file){
        var lines=new Dictionary<string,(string Line,string Name,string Read,int Count)>();int items=0,failed=0,stat=0,effect=0,strange=0,whole=0,rule=0,asks=0;
        foreach(string text in Texts(file)){
            Item i;string name=text.Split('\n')[2];
            try{i=Reader.Parse(text);items++;}catch(Exception e){failed++;Console.WriteLine("X\t"+name+"\t"+text.Split('\n')[0]+"\t"+e.Message);continue;}
            if(i.Unknown.Count==0)whole++;
            if(i.Unknown.Any(l=>!Asks.IsMatch(l)))rule++;
            if(i.Unknown.Any(Asks.IsMatch))asks++;
            foreach(string line in i.Lines){
                var alone=Reader.Parse(string.Join('\n',text.Split('\n').TakeWhile(l=>!l.StartsWith("Item Level")))+"\nItem Level: 82\n--------\n"+line);
                var bare=Reader.Parse(string.Join('\n',text.Split('\n').TakeWhile(l=>!l.StartsWith("Item Level")))+"\nItem Level: 82\n--------\n"+"Culling Strike");
                bool open=alone.Unknown.Contains(line),known=GameLines.Knows(line);
                if(!open)stat++;else if(known)effect++;else strange++;
                string read=open?(known?"E":"U"):"S";
                var diff=alone.Stats.Where(x=>bare[x.Key]!=x.Value).ToDictionary(x=>x.Key,x=>x.Value-bare[x.Key]);
                string key=read+PoolTests.Shape(line)+(i.Weapon?"w":i.Armour?"a":"");
                lines[key]=lines.TryGetValue(key,out var old)?old with{Count=old.Count+1}:(line,name,read+"\t"+Tell(diff),1);
            }
            foreach(string u in i.Unknown.Where(u=>!i.Lines.Contains(u)))Console.WriteLine("?\t"+name+"\t"+u);
        }
        Console.WriteLine($"{items} read, {failed} not. Lines: {stat} as stats, {effect} known effects, {strange} strange. {whole} items are read whole, {asks} have a line with a condition, {rule} an effect without one.");
        foreach(var x in lines.Values.OrderBy(x=>x.Read[0]).ThenBy(x=>x.Line))Console.WriteLine($"{x.Read}\t{x.Count}\t{x.Name}\t{x.Line}");
    }
}
