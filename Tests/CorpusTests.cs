using System.Globalization;
using Lens;

// 1.8.3. Real item texts with their exact expected reading. Every unread line is listed, never hidden.
static class CorpusTests {
    static string Reading(Item i){
        var rows=new List<string>{$"{i.Kind}, {i.Rarity}, Level {i.Level}, iLvl {i.Ilvl}"+(i.Unidentified?", unidentified":"")};
        rows.AddRange(i.Needs.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>$"needs {x.Key} {x.Value}"));
        rows.AddRange(i.Stats.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+" = "+x.Value.ToString("0.###",CultureInfo.InvariantCulture)));
        rows.AddRange(i.Grants);
        rows.AddRange(i.Unknown.Select(x=>"unread: "+x));
        return string.Join("\n",rows);
    }
    static Item Make(string kind,string mods,string name="Test Piece")=>Reader.Parse(
        $"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{(kind is "Helmets" or "Foci"?"Energy Shield: 50\n--------\n":"")}Item Level: 60\n--------\n{mods}");
    public static string Dump(string folder)=>string.Join("\n\n",Directory.GetFiles(folder,"*.txt").Where(f=>Path.GetFileName(f)!="expected.txt")
        .Order(StringComparer.Ordinal).Select(f=>$"[{Path.GetFileNameWithoutExtension(f)}]\n"+Reading(Reader.Parse(File.ReadAllText(f)))))+"\n";
    public static void Run(Action<bool,string> check){
        string folder=Path.Combine(AppContext.BaseDirectory,"Corpus");
        Dictionary<string,string> Blocks(string text)=>text.ReplaceLineEndings("\n").Trim().Split("\n\n").ToDictionary(b=>b[..b.IndexOf('\n')],b=>b.Trim());
        var expected=Blocks(File.ReadAllText(Path.Combine(folder,"expected.txt")));
        var actual=Blocks(Dump(folder));
        check(actual.Count>=30 && actual.Keys.Order().SequenceEqual(expected.Keys.Order()),"every corpus item has an expected reading");
        foreach(var (name,reading) in actual)check(reading==expected[name],"corpus "+name);
        check(!Directory.GetFiles(folder).Any(f=>File.ReadAllText(f).Contains("Note:")||File.ReadAllText(f).Contains("Cost:")),"corpus holds no price or trade note");

        // Wording variants that the corpus does not contain. Values are made up.
        void Stat(string kind,string line,string key,double value){
            var i=Make(kind,line);
            check(i.Unknown.Count==0 && i.Stats.Where(x=>x.Key!="ES").Select(x=>(x.Key,x.Value)).SequenceEqual([(key,value)]),"reads "+line);
        }
        // 1.13.3. Item classes, the defence and the paired attributes of 1.0. Class names and labels come from the game data, values are made up.
        Item Gear(string kind,string shown,string mods="+20 to maximum Life")=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\nTest Piece\nTest Base\n--------\n{shown}\n--------\nItem Level: 80\n--------\n{mods}");
        var trap=Gear("Traps","Physical Damage: 8-14\nCritical Hit Chance: 10.00%\nAttacks per Second: 1.75","20% increased Physical Damage");
        check(trap.Kind=="Trap" && trap.Weapon && trap.Unknown.Count==0 && trap["Physical"]==11 && trap["APS"]==1.75 && Slots.For("Trap").SequenceEqual(["Main I","Main II"]) && Slots.BothHands("Trap"),"a trap is a two-handed weapon");
        foreach(string kind in new[]{"Tower Shields","Crest Shields"}){
            var shield=Gear(kind,"Block chance: 26%\nArmour: 120");
            check(shield.Kind=="Shield" && shield.Armour && shield.Unknown.Count==0 && shield["Block %"]==26 && Slots.For(shield.Kind)[0]=="Off I","reads "+kind);
        }
        var ward=Gear("Body Armours","Armour: 232\nRunic Ward: 107 (augmented)");
        check(ward["Runic Ward"]==107 && ward["Armour"]==232 && ward.Unknown.Count==0 && ward.Unscored=="Runic Ward","Runic Ward is read and named as unscored");
        check(Gear("Body Armours","Runic Ward: 107").Unknown.Count==0,"a piece with only Runic Ward is complete");
        foreach(var (line,a,b) in new[]{("Strength and Dexterity","Str","Dex"),("Strength and Intelligence","Str","Int"),("Dexterity and Intelligence","Dex","Int")}){
            var ring=Make("Rings","+14 to "+line);
            check(ring.Unknown.Count==0 && ring.Stats.Count==2 && ring[a]==14 && ring[b]==14,"reads both parts of "+line);
        }
        check(!Slots.BothHands("Bow") && !Slots.BothHands("Spear") && !Slots.BothHands("Sword"),"one-handed weapons and bows keep their other hand");
        // 1.23.9. The game writes a comma into a number of four digits, one weapon used to be refused for it. Values are made up, the forms are not.
        var maul=Gear("Two Hand Maces","Physical Damage: 414-1,042 (augmented)\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10");
        check(maul["Physical"]==728 && maul.Unknown.Count==0,"reads a damage above a thousand");
        var bolt=Gear("Crossbows","Elemental Damage: 10-20 (fire), 1-1,201 (lightning)\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.50");
        check(bolt["Fire"]==15 && bolt["Lightning"]==601 && bolt.Unknown.Count==0,"a comma in a number does not split the elements");
        check(Gear("Two Hand Maces","Lightning Damage: 90-1,200 (lightning)\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10")["Lightning"]==645,"reads one element above a thousand");
        var plate=Gear("Body Armours","Armour: 1,234 (augmented)\nEvasion Rating: 2045","+1,050 to Accuracy Rating");
        check(plate["Armour"]==1234 && plate["Evasion"]==2045 && plate["Accuracy"]==1050 && plate.Unknown.Count==0,"reads defences and modifiers above a thousand, with and without the comma");
        var odd=Gear("Rings","","Curses you inflict have 1,500% more Oddity");
        check(odd.Unknown.SequenceEqual(["Curses you inflict have 1,500% more Oddity"]) && odd.Effects.Single()=="Curses you inflict have 1500% more Oddity","an unread line stays as it was copied");
        var asks=Reader.Parse("Item Class: Crossbows\nRarity: Rare\nTest Piece\nTest Base\n--------\nPhysical Damage: 10-20\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.50\n--------\nRequires: Level 79, 89 (unmet) Str, 189 Dex\n--------\nItem Level: 82\n--------\n+20 to maximum Life");
        check(asks.Level==79 && asks.Needs["Str"]==89 && asks.Needs["Dex"]==189 && asks.Unknown.Count==0,"the commas between requirements stay");
        // The number on a belt already holds what its modifiers add.
        foreach(var (shown,mods,slots) in new[]{("Charm Slots: 2 (augmented)","+20 to maximum Life\n+1 Charm Slot",2),("Charm Slots: 3 (augmented)","Has 1 Charm Slot (implicit)\n--------\n+2 Charm Slots",3),("Charm Slots: 1","+20 to maximum Life",1),("","Has 2(1-3) Charm Slots",2),("","Has 1 Charm Slot\n+1 Charm Slot",2)}){
            var belt=Gear("Belts",shown,mods);
            check(belt["Charm slots"]==slots && belt.Unknown.Count==0 && !belt.Unsettled,$"counts {slots} Charm Slots once: {shown} {mods.Replace("\n"," ")}");
        }
        check(Gear("Body Armours","Armour: 100","+2 Charm Slots").Unknown.Count==1,"Charm Slots away from a belt stay an effect");
        // Bonded lines work for some characters only, so they are never added up. They say what they are about, like any other effect.
        var rune=Gear("Gloves","Armour: 50","+20 to maximum Life (rune)\nBonded: +40 to maximum Life (rune)\nBonded: 30% increased Freeze Buildup (rune)");
        check(rune["Life"]==20 && rune.Unknown.Count==2 && !rune.Unsettled,"a Bonded line is not added up and hides no total it does not name");
        check(Gear("Gloves","Armour: 50","Bonded: +15% to Fire Resistance (rune)") is {Unsettled:true} fire && fire["Fire res"]==0,"a Bonded Resistance leaves the total open");
        check(Gear("Gloves","Armour: 50","Bonded: something copied wrong").Unsettled,"a Bonded line the game does not know stays unread");
        check(Gear("Rings","","+20 to maximum Life\n--------\nHinekora's Lock").Unknown.Count==0,"Hinekora's Lock is a state, not a modifier");
        Stat("Wands","85(75-89)% increased Spell Damage","Spell Damage %",85);
        Stat("Staves","30% more Spell Damage","More Spell Damage %",30);
        Stat("Wands","Adds 10(8-12) to 20(18-22) Cold Damage to Spells","Spell Added Cold Damage",15);
        Stat("Wands","+4 to Level of all Fire Spell Skills","Fire Spell levels",4);
        Stat("Sceptres","+3 to Level of all Minion Skills","Minion levels",3);
        Stat("Foci","45% increased Critical Hit Chance for Spells","Spell Critical Hit Chance %",45);
        Stat("Wands","20% chance for Spell Skills to fire 2 additional Projectiles","Spell chance for 2 extra Projectiles %",20);
        Stat("Wands","Gain 25% of Damage as Extra Lightning Damage","Extra Lightning Damage %",25);
        Stat("Rings","Gain 8% of Damage as Extra Fire Damage with Spells","Spell Extra Fire Damage %",8);
        Stat("Sceptres","Minions deal 40% increased Damage","Minion Damage %",40);
        Stat("Helmets","Minions have +20% to all Elemental Resistances","Minion Elemental Resistance %",20);
        Stat("Sceptres","Minions have 12% increased Attack and Cast Speed","Minion Attack and Cast Speed %",12);
        Stat("Belts","Minions Revive 9% faster","Minion Revival Speed %",9);
        Stat("Sceptres","Allies in your Presence have +15% to all Elemental Resistances","Ally Elemental Resistance %",15);
        Stat("Sceptres","Allies in your Presence deal 4 to 9 added Attack Chaos Damage","Ally Added Chaos Damage",6.5);
        Stat("Sceptres","Allies in your Presence Regenerate 12.5 Life per second","Ally Life per second",12.5);
        var speed=Make("Rings","6% increased Attack and Cast Speed");
        check(speed["Attack %"]==6 && speed["Cast %"]==6 && speed.Unscored==null,"hybrid speed feeds both speeds");
        var altered=Reader.Parse("Item Class: Helmets\nRarity: Rare\nTest Piece\nTest Base\n--------\nEnergy Shield: 86\n--------\nRequires: Level 26 (unmet), 30 (augmented) Int\n--------\nItem Level: 38\n--------\n20% reduced Attribute Requirements");
        check(altered.Level==26 && altered.Needs["Int"]==30 && altered.Unknown.Count==0,"altered Attribute requirement is read");
        // 1.8.4. Attack weapon, flask and shield wording.
        Item Blade(string mods,string head="{ Implicit Modifier }")=>Reader.Parse("Item Class: Daggers\nRarity: Rare\nTest Piece\nTest Base\n--------\nPhysical Damage: 30-60\nCritical Hit Chance: 12.00%\nAttacks per Second: 1.60\n--------\nItem Level: 60\n--------\n"+head+"\n"+mods);
        var leech=Blade("Leeches 7.35(7-7.9)% of Physical Damage as Life\nLeeches 5% of Physical Damage as Mana\nGrants 3 Life per Enemy Hit");
        check(leech["Life leech %"]==7.35 && leech["Mana leech %"]==5 && leech["Life on hit"]==3 && leech.Unscored==null,"reads weapon leech and life per hit");
        check(Make("Rings","Leeches 5% of Physical Damage as Life").Unknown.Count==1 && Blade("Leeches 5% of Physical Damage as Life while moving").Unknown.Count==1,"weapon wording is limited to weapons and to the plain line");
        Stat("Belts","9(5-10)% increased Flask Life Recovery rate","flask life recovery rate %",9);
        var bladePlan=new Profile{Name="Blade",Level=60};
        check(BuildFit.Rate(bladePlan,leech,"Main I").High>BuildFit.Rate(bladePlan,Blade("+1 to Strength"),"Main I").High,"weapon leech can raise the local score");
        // Advanced descriptions mark special modifiers in the header only.
        bladePlan.Record("Main I",Blade("+50 to maximum Life"));bladePlan.Record("Off I",Blade("+50 to maximum Life"));
        foreach(var head in new[]{"{ Desecrated Suffix Modifier \"of Dueling\" (Tier: 4) — Attack }","{ Fractured Prefix Modifier \"Hale\" (Tier: 9) — Life }"}){
            var special=Blade("+1 to maximum Life",head);
            check(special.Special && !SmartLoot.Decide(bladePlan,Compare.All(bladePlan,special)).Recycle,"special header is protected: "+head[2..12]);
        }
        var ordinary=Blade("+1 to maximum Life");
        check(!ordinary.Special && SmartLoot.Decide(bladePlan,Compare.All(bladePlan,ordinary)).Recycle,"the same item with an ordinary header may be recycled");
        // 1.8.8. Wording from the Path of Building modifier list.
        Stat("Quivers","22% increased Critical Hit Chance for Attacks","Attack Critical Hit Chance %",22);
        Stat("Quivers","20% increased Critical Damage Bonus for Attack Damage","Attack Critical Damage Bonus",20);
        Stat("Quivers","30% increased Damage with Bow Skills","Bow Damage %",30);
        Stat("Helmets","36% reduced Duration of Bleeding on You","bleeding duration reduction %",36);
        foreach(var (kind,line,key,value) in new[]{("Belts","Flasks gain 0.17 charges per Second","Flask charges per Second",.17),("Amulets","12% of Damage taken Recouped as Life","Damage Recouped as Life %",12d),
            ("Rings","+2% to Maximum Fire Resistance","Maximum Fire Resistance",2d),("Quivers","+25% Surpassing chance to Pierce a target","Pierce chance %",25d)}){
            Stat(kind,line,key,value);
            check(Make(kind,line).Unscored==key,"read but unscored: "+key);
        }
        var both=Make("Amulets","20% increased Evasion and Energy Shield");
        check(both["Evasion %"]==20 && both["ES %"]==20,"combined defence increase on jewellery");
        var bow=new Profile{Name="Bow",Level=60,Plan=Profile.Plans[1]};
        var quiver=Make("Quivers","30% increased Damage with Bow Skills\n22% increased Critical Hit Chance for Attacks");
        check(BuildFit.Rate(bow,quiver,"Off I").Score>0 && BuildFit.Rate(new Profile{Level=60,Plan=Profile.Plans[4]},Make("Rings","22% increased Critical Hit Chance for Attacks"),"Ring L").Score==0,"attack critical counts for attacks only");
        // Maximum Resistance is not Resistance, and a known effect no longer clears the sheet.
        var held=new Profile{Name="Sheet",Level=60};held.Record("Amulet",Make("Amulets","+5 to Strength","Old Charm"));
        held.Totals=new(){["Str"]=50,["Fire res"]=80};held.SheetAt=DateTimeOffset.UtcNow;held.SheetLevel=60;held.SheetDerived=false;
        held.Record("Amulet",Make("Amulets","+9 to Strength\n30% increased effect of Arcane Surge on you\n+2% to Maximum Fire Resistance"),true);
        check(held.Totals.GetValueOrDefault("Str")==54 && held.Totals.GetValueOrDefault("Fire res")==80,"read effects keep unrelated sheet totals");
        // A penalty is read as what it takes away.
        foreach(var (line,key,value) in new[]{("20% reduced Spell Damage","Spell Damage %",-20),("10% reduced Movement Speed","Move %",-10),("-15 to Strength","Str",-15),("-30 to maximum Life","Life",-30)})Stat("Rings",line,key,value);
        // Conditions must stay unread.
        foreach(var line in new[]{"30% increased Spell Damage while on Full Energy Shield","Minions deal 40% increased Damage while you are Shocked",
            "Adds 20 to 10 Cold Damage to Spells","Adds 1 to 2 Holy Damage to Spells","-5% to all Elemental Resistances of Minions","20% increased Spirit"})
            check(Make("Rings",line).Unknown.Count==1,"stays unread: "+line);

        // Reading a modifier must not remove the protection it had while unread.
        var p=new Profile{Name="Caster",Level=60};
        p.Record("Amulet",Make("Amulets","+5 to maximum Life","Old Charm"));
        foreach(var line in new[]{"29% increased Spell Damage","Minions deal 40% increased Damage","Grants Skill: Level 11 Warmth"}){
            var item=Make("Amulets",line);var rows=Compare.All(p,item);
            var advice=SmartLoot.Decide(p,rows);
            check(item.Unknown.Count==0 && !advice.Recycle && rows[0].Build.Partial && rows[0].Warnings.Any(w=>w.StartsWith("Unscored: ")),"unscored modifier is never recycled: "+line);
        }
        var minion=Make("Rings","Minions have +20% to all Elemental Resistances\nAllies in your Presence have +15% to all Elemental Resistances");
        check(Item.Res.All(k=>minion[k]==0),"minion and ally Resistance never counts for the character");
        // Caster gains reach the comparison and the AI draft.
        p.Record("Amulet",Make("Amulets","10% increased Spell Damage","Old Charm"));
        var better=Make("Amulets","29% increased Spell Damage\n+2 to Level of all Fire Spell Skills");
        check(Compare.All(p,better)[0].Changes.Any(d=>d.Key=="Spell Damage %" && d.Delta==19),"comparison lists the Spell Damage difference");
        var busy=Compare.All(p,Reader.Parse(File.ReadAllText(Path.Combine(folder,"ee2-caster-amulet.txt"))))[0].Changes.Take(5).Select(d=>d.Key).ToArray();
        check(busy.Contains("Spell levels") && busy.Contains("Spell Damage %"),"short table keeps skill levels and Spell Damage");
        string draft=ChatDraft.Compose(p,better);
        check(draft.Contains("Spell Damage % +19") && draft.Contains("Fire Spell Skill Levels +2"),"draft carries caster differences");
        // A granted aura may hold Resistance.
        p.Record("Amulet",Make("Amulets","+5 to Strength\nGrants Skill: Level 17 Purity of Lightning","Aura Charm"));
        p.Totals=new(){["Str"]=50,["Fire res"]=80,["Lightning res"]=90};p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=60;p.SheetDerived=false;
        p.Record("Amulet",better,true);
        check(p.Totals.GetValueOrDefault("Str")==45 && !Item.Res.Any(p.Totals.ContainsKey),"losing a granted Purity clears Resistance totals only");
    }
}
