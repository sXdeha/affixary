using System.Text.RegularExpressions;
using Lens;

// Every modifier line the game data knows, read the way a copied item would be.
static class PoolTests {
    static readonly Regex Number=new(@"\d+(?:\.\d+)?",RegexOptions.CultureInvariant);
    public static string Shape(string line)=>Number.Replace(line,"#");
    public static Item Make(string kind,string line){
        string head=Slots.Kinds.GetValueOrDefault(kind) switch {
            "Wand" or "Staff"=>"",
            "Sceptre"=>"Spirit: 100",
            "Focus" or "Helmet" or "Body" or "Gloves" or "Boots"=>"Energy Shield: 50",
            "Shield" or "Buckler"=>"Block chance: 26%\nArmour: 120",
            "Ring" or "Amulet" or "Belt" or "Quiver"=>"",
            _=>"Physical Damage: 30-60\nCritical Hit Chance: 12.00%\nAttacks per Second: 1.60"};
        return Reader.Parse($"Item Class: {kind}\nRarity: Rare\nTest Piece\nTest Base\n--------\n{(head==""?"":head+"\n--------\n")}Requires: Level 60, 50 Dex\n--------\nItem Level: 80\n--------\n{line}");
    }
    // Lists what stays unread in a file of "class, tab, pool, tab, line".
    public static void Report(string file){
        var rows=File.ReadAllLines(file).Select(l=>l.Split('\t')).Where(r=>r.Length==3).ToArray();
        var open=rows.Where(r=>Make(r[0],r[2]).Unknown.Count>0).ToArray();
        foreach(var g in rows.GroupBy(r=>r[1]))Console.WriteLine($"{g.Key,-12} {g.Count()-open.Count(r=>r[1]==g.Key),5} of {g.Count(),5} as stats, {g.Count(r=>!Make(r[0],r[2]).Unsettled || GameLines.Knows(r[2])),5} known");
        foreach(var g in open.GroupBy(r=>(r[1]=="UNIQUE",Shape(r[2]))).OrderBy(g=>g.Key.Item1).ThenByDescending(g=>g.Count()))
            Console.WriteLine($"{(g.Key.Item1?"U":"-")}\t{g.Count()}\t{string.Join(",",g.Select(r=>r[1]).Distinct())}\t{string.Join(",",g.Select(r=>r[0]).Distinct().Take(4))}\t{g.First()[2]}");
    }

    // Every prefix and suffix an ordinary item can roll, as a middle roll of each tier. Core/ModTiers.txt holds them all.
    public static void Run(Action<bool,string> check){
        var asm=typeof(ModTiers).Assembly;using var reader=new StreamReader(asm.GetManifestResourceStream("Affixary.ModTiers.txt")!);
        var lines=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Where(l=>l[0]!='#').ToArray();var classes=lines[0].Split('|');
        int total=0;var open=new HashSet<string>();var strange=new HashSet<string>();
        foreach(string row in lines.Skip(1)){
            var part=row.Split('|',3);
            foreach(string tier in part[2].Split("||"))foreach(string text in tier[(tier.IndexOf(':')+1)..].Split(" / ")){
                string line=Regex.Replace(text,@"\(([\d.]+)-([\d.]+)\)",m=>((int)Math.Ceiling(double.Parse(m.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture))).ToString());
                if(!GameLines.Knows(line))strange.Add(line);
                foreach(string n in part[1].Split(',')){total++;var i=Make(classes[int.Parse(n)],line);if(i.Unknown.Count>0)open.Add(classes[int.Parse(n)]+": "+line);}
            }
        }
        check(total>4000 && open.Count==0,$"every ordinary prefix and suffix is read as a stat ({total} rolls){string.Concat(open.Take(5).Select(x=>"\n"+x))}");
        check(strange.Count==0,"both game data files know the same modifiers"+string.Concat(strange.Take(5).Select(x=>"\n"+x)));
        // Implicit, corrupted, desecrated and unique lines are at least known by the game data. Text that was copied wrong is not.
        foreach(string line in new[]{"Culling Strike","Immune to Curses","Warcries grant 2 Rage per 5 Power of Enemies in range","30% increased Spell Damage while on Full Energy Shield","You are Immune to Bleeding"})
            check(GameLines.Knows(line) && Make("Rings",line).Effects.SequenceEqual([line]),"known effect without a stat: "+line);
        check(!GameLines.Knows("Your damage has a secret effect") && Make("Rings","Your damage has a secret effect").Unsettled && !Make("Rings","Culling Strike").Unsettled,"a strange line may hide something, a known one does not");
        foreach(var (kind,line,key,value) in new[]{("Gloves","Damage Penetrates 12% Cold Resistance","Cold Penetration %",12d),("Crossbows","Loads an additional bolt","Additional Bolts",1d),("Amulets","5% increased Skill Speed","Skill Speed %",5d),
            ("Boots","25% increased Freeze Threshold","Freeze Threshold %",25d),("Helmets","+1 to Maximum Power Charges","Maximum Power Charges",1d),("Rings","+1% to all maximum Resistances","Maximum Resistances",1d),("Daggers","Grants 1 Rage on Hit","Rage on hit",1d)})
            check(Make(kind,line) is {Unknown.Count:0} i && i[key]==value && Item.Res.All(r=>i[r]==0),"reads "+line);

        // What the recorded skills can use.
        foreach(var (line,needs) in new[]{("+2 to Level of all Minion Skills","minion"),("Minions have 12% increased Attack Speed","minion"),("Grenade Skills have +1 Cooldown Use","grenade"),("+2 to Level of all Fire Spell Skills","spell fire"),
            ("50% increased Damage while you have a Totem","totem"),("10% increased Attack Speed while your Companion is in your Presence","attack"),("Projectile Skill Levels","projectile"),("+80 to maximum Life",""),("6% increased Attack and Cast Speed",""),
            ("Attacks against you deal 5% less Damage",""),("12% increased Cast Speed","spell"),("Allies in your Presence deal 20% increased Damage",""),("30% increased Block chance","")})
            check(string.Join(" ",SkillUse.Needs(line))==needs,$"what a line needs: {line} ({string.Join(" ",SkillUse.Needs(line))})");
        Item Charm(string name,string mods)=>Reader.Parse($"Item Class: Amulets\nRarity: Rare\n{name}\nTest Base\n--------\nItem Level: 60\n--------\n{mods}");
        var p=new Profile{Class="Monk",Level=60,Name="Use"};p.Record("Amulet",Charm("Old Charm","+40 to maximum Life"));
        var grave=Charm("Grave Charm","+2 to Level of all Minion Skills\n+10 to maximum Life");
        check(SkillUse.Context(p,grave,"Amulet")=="" && !SkillUse.Idle(p,"+2 to Level of all Minion Skills"),"without recorded skills nothing is said about them");
        p.Skills.Add(new Gem("Ice Strike",10));p.Skills.Add(new Gem("Herald of Ice",10));
        string told=SkillUse.Context(p,grave,"Amulet");
        check(told.StartsWith("Skill use Amulet: recorded skills are Ice Strike, Herald of Ice. Candidate: \"+2 to Level of all Minion Skills\" does nothing",StringComparison.Ordinal) && !told.Contains("Life"),"a modifier no skill can use is named: "+told);
        check(new UniversalRequest(p,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[grave]).Prompt.Contains("Skill use Amulet"),"the request holds it");
        check(DecisionModel.ExplainPrompt(p,grave,new LootReply("Grave Charm","KORU","","2 Minion Skill Levels","30 Life"){Slot="Amulet",Certainty=.9,Candidate=1},"en").Contains("Open with the fact that none of the recorded skills is a Minion skill") &&
            !DecisionModel.ExplainPrompt(p,grave,new LootReply("Grave Charm","TAK","","2 Minion Skill Levels","30 Life"){Slot="Amulet",Certainty=.9,Candidate=1},"en").Contains("Open with the fact"),"an item turned down is explained by what nobody can use");
        check(!DecisionModel.ExplainPrompt(p,Charm("Quick Charm","+2 to Level of all Minion Skills\n12% increased Movement Speed"),new LootReply("Quick Charm","KORU","","12% Movement Speed","40 Life"){Slot="Amulet",Certainty=.9,Candidate=1},"en").Contains("Open with the fact"),"a useless line is not the reason while the item brings something real");
        var claw=Charm("Claw Charm","+2 to Level of all Melee Skills");
        check(SkillUse.Context(p,claw,"Amulet").Contains("works for Ice Strike"),"one that a skill uses is named with it: "+SkillUse.Context(p,claw,"Amulet"));
        check(ItemFacts.Sides(Charm("Mixed Charm","+2 to Level of all Minion Skills\n+60 to maximum Life"),p.At("Amulet"),null,p,"Amulet").Gains.StartsWith("20 Life",StringComparison.Ordinal),"what nobody uses is no headline");
        p.Skills.Add(new Gem("Homemade Skill"));check(SkillUse.Context(p,grave,"Amulet")=="","an unknown skill could be anything, so nothing is claimed");
        p.Skills.RemoveAt(2);p.Skills.Add(new Gem("Raise Zombie",5));check(!SkillUse.Context(p,grave,"Amulet").Contains("does nothing"),"a minion skill makes minion modifiers useful");
        // An effect both items have is no difference, and one that goes is not kept quiet.
        var a=Charm("One Charm","+50 to maximum Life\nCulling Strike");var b=Charm("Two Charm","+30 to maximum Life\nCulling Strike");
        check(Dominance.Of(a,b)==1 && Dominance.Of(Charm("Three Charm","+50 to maximum Life"),b)==0,"the same effect on both sides cancels out, another one does not");
        var (gains,losses)=ItemFacts.Sides(Charm("Bare Charm","+60 to maximum Life\nWarcries grant 2 Rage per 5 Power of Enemies in range"),b);
        check(gains=="30 Life, 1 Special Effect" && losses=="Culling Strike","effects reach the card: "+gains+" / "+losses);
    }
}
