using System.Text.RegularExpressions;
using Lens;
// Which build a Unique is for. What a line needs is worked out by hand from the words of the game.
static class FitTests {
    static Item Make(string kind,string mods,string name="Next",string shown="",string rarity="Unique")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(string weapon,string? off,params string[] skills){
        var p=new Profile{Name="Hero",Class="Mercenary",Plan=Profile.Plans[2],Level=70,SheetLevel=70,SheetAt=DateTimeOffset.UtcNow};
        const string hits="Physical Damage: 50-90\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20";
        p.Record("Main I",Make(weapon,"+10 to maximum Mana","Worn Main",hits,"Rare"));
        if(off!=null)p.Record("Off I",Make(off,"+20 to maximum Life","Worn Off",off.EndsWith("Shields",StringComparison.Ordinal)?"Block chance: 25%\nArmour: 200":hits,"Rare"));
        foreach(var (slot,kind) in new[]{("Helmet","Helmets"),("Body","Body Armours"),("Gloves","Gloves"),("Boots","Boots"),("Belt","Belts"),("Amulet","Amulets")})p.Record(slot,Make(kind,"+20 to maximum Life","Worn "+slot,"","Rare"));
        p.Skills=[..skills.Select(s=>new Gem(s,10,Support(s)))];p.SheetDerived=false;return p;
    }
    static bool Support(string name)=>Regex.IsMatch(name," I+$");
    static State English=>new(){UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en"};
    static string Plain(string text)=>Regex.Unescape(text.Replace("\\u0022","'").Replace("\\\"","'").Replace("\\u0027","'")).Replace('"','\'');
    static string Told(Profile p,Item i,string slot,bool back=false)=>Fit.Context(p,i,slot,back).Replace('"','\'');

    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        // The game data.
        check(GameLines.Weapons("Ice Strike") is ["Quarterstaff"] && GameLines.Weapons("Lightning Arrow") is ["Bow"] && GameLines.Weapons("Fireball").Length==0 && GameLines.Weapons("Boneshatter").Order().SequenceEqual(["Great mace","Mace"]),"the weapons a skill works with");
        check(GameLines.Gives("Killing Palm").Contains("power") && GameLines.Uses("Falling Thunder").Contains("power") && !GameLines.Gives("Falling Thunder").Contains("power") && GameLines.Gives("Rage I").Contains("rage") &&
            GameLines.Gives("Blood Rage").Contains("frenzy") && GameLines.Uses("Blood Rage").Contains("rage") && !GameLines.Gives("Blood Rage").Contains("rage") && GameLines.Gives("Poison I").Contains("poison"),"what a skill builds up and what it spends");
        // What a line asks for and what it brings.
        foreach(var (line,asks,gives) in new[]{("Every Rage also grants 1% increased Armour","rage",""),("Gain 5 Rage on Hit","","rage"),("5% increased Movement Speed per Frenzy Charge","frenzy",""),
            ("25% chance to gain a Power Charge on Critical Hit","","power"),("Gain 3 Leviathan Scales for each Endurance Charge you consume","endurance",""),("Gain a random Charge on reaching Maximum Rage, no more than once every 5 seconds","rage","power frenzy endurance"),
            ("Lose all Power Charges on reaching maximum Power Charges","",""),("-10% to all Elemental Resistances per Power Charge","",""),("Gain an additional Charge when you gain a Charge","power frenzy endurance",""),
            ("20% increased Magnitude of Poison you inflict","poison",""),("25% chance to Poison on Hit","","poison"),("+25% chance to be Poisoned","",""),("50% reduced Poison Duration on you","",""),
            ("Hits that Freeze targets always inflict Bleeding","freeze","bleeding"),("Aggravate Bleeding on targets you Critically Hit with Attacks","bleeding",""),("25% chance to be inflicted with Bleeding when Hit","",""),
            ("Recover 4% of maximum Life when you Block","block",""),("Cannot Block","",""),("Regenerate 2% of maximum Life per second while Ignited","",""),("30% increased Fire Damage","fire",""),("+30% to Fire Resistance","",""),
            ("Adds 10 to 20 Fire Damage to Attacks","","fire"),("Gain 20% of Damage as Extra Cold Damage against Frozen targets","freeze","cold"),("Bow Attacks fire an additional Arrow","Bow",""),
            ("1% more Unarmed Damage per 5 Strength","Unarmed",""),("Can Attack as though using a One Handed Mace while both of your hand slots are empty","Unarmed",""),("25% increased Damage while Leeching","leech",""),("+40 to maximum Life","",""),
            ("Life Flasks gain 0.4 charges per Second","",""),("Drop Shocked Ground while moving, lasting 8 seconds","","")})
            check(string.Join(" ",Fit.Asks(line))==asks && string.Join(" ",Fit.Gives(line))==gives,$"{line}: asks {string.Join(" ",Fit.Asks(line))}, gives {string.Join(" ",Fit.Gives(line))}");

        // Rage from a support makes a helmet work, without it the record says what is missing.
        var crown=Make("Helmets","Every Rage also grants 1% increased Armour\nEvery Rage also grants 1% increased Stun Threshold","Crown");
        var angry=Hero("Two Hand Maces",null,"Boneshatter","Rage I");var calm=Hero("Two Hand Maces",null,"Boneshatter");
        check(Told(angry,crown,"Helmet")=="Build fit Helmet. With the Candidate: 'Every Rage also grants 1% increased Armour' works, Rage from Rage I. Of its 2 lines that need something, 2 have it here.","a source is named: "+Told(angry,crown,"Helmet"));
        check(Told(calm,crown,"Helmet")=="Build fit Helmet. With the Candidate: 'Every Rage also grants 1% increased Armour' needs Rage, which no recorded skill or worn item gives, so it does nothing unless a passive gives it. Of its 2 lines that need something, 0 have it here.","so is what is missing: "+Told(calm,crown,"Helmet"));
        check(Fit.Elsewhere(calm,crown,"Helmet")=="Rage" && Fit.Elsewhere(angry,crown,"Helmet")==null,"it is an item for another build only when this one has no Rage");
        // Worn gear is a source as well, and only while it is worn.
        var hitter=Hero("Two Hand Maces",null,"Boneshatter");hitter.Record("Gloves",Make("Gloves","Gain 5 Rage on Hit","Fists"));hitter.SheetDerived=false;
        check(Told(hitter,crown,"Helmet").Contains("works, Rage from Fists"),"an item gives it too");
        check(Told(hitter,Make("Gloves","Every Rage also grants 1% increased Armour","Mitts"),"Gloves").Contains("With the Candidate: 'Every Rage also grants 1% increased Armour' needs Rage"),"but not when it is the one that comes off");
        // Charges that nobody spends.
        var vest=Make("Body Armours","25% chance to gain a Power Charge on Critical Hit","Vest");
        check(Told(Hero("Quarterstaves",null,"Ice Strike"),vest,"Body").Contains("no recorded skill or worn item spends or counts Power Charges") && Told(Hero("Quarterstaves",null,"Falling Thunder"),vest,"Body").Contains("feeds Falling Thunder"),"a Charge needs a use");
        check(Told(calm,Make("Gloves","Gain 5 Rage on Hit"),"Gloves").Contains("Rage raises the damage of Attacks"),"Rage is of use to an Attack by itself");
        // Nobody knows what an unknown skill gives, and with no skill on record nothing is claimed.
        var strange=Hero("Two Hand Maces",null,"Boneshatter","Homemade Skill");var bare=Hero("Two Hand Maces",null);
        check(Told(strange,crown,"Helmet")=="" && Fit.Elsewhere(strange,crown,"Helmet")==null && Told(bare,crown,"Helmet")=="" && Fit.Elsewhere(bare,crown,"Helmet")==null,"an unknown skill could give anything, so nothing is claimed");
        // The question both ways speaks of the same item.
        string sent=Plain(new UniversalRequest(calm,English,DecisionModel.Id,[crown]).Prompt),back=Plain(new UniversalRequest(calm,English,DecisionModel.Id,[crown]).Mirror(calm,DecisionModel.Id,0,null)!.Value.Body);
        check(sent.Contains("Build fit Helmet. With the Candidate: 'Every Rage") && back.Contains("Build fit Helmet. With the Equipped item: 'Every Rage") && !back.Contains("With the Candidate: 'Every Rage"),"both directions name the right item");
        calm.Record("Helmet",crown);calm.SheetDerived=false;
        check(Told(calm,Make("Helmets","+40 to maximum Life","Cap","","Rare"),"Helmet").Contains("With the Equipped item: 'Every Rage"),"a Unique that is worn is told as well");
        calm=Hero("Two Hand Maces",null,"Boneshatter");
        check(Told(calm,Make("Helmets","Every Rage also grants 1% increased Armour","Cap","","Rare"),"Helmet")=="","a Rare alone is asked as before");

        // Weapons in the lines.
        var quiver=Make("Gloves","Adds 1 to 94 Lightning Damage to Unarmed Melee Hits","Wraps");
        check(Told(calm,quiver,"Gloves").Contains("does nothing without empty hands"),"empty hands are asked for: "+Told(calm,quiver,"Gloves"));
        check(Told(Hero("Two Hand Swords",null,"Boneshatter"),Make("Belts","20% increased Damage with Mace Skills"),"Belt").Contains("does nothing without a Mace") && !Told(calm,Make("Belts","20% increased Damage with Mace Skills"),"Belt").Contains("nothing"),"a mace is a mace in one hand or two");

        // A weapon the skills cannot be used with.
        var staff=Hero("Quarterstaves",null,"Ice Strike","Tempest Bell","Herald of Ice");
        var spear=Make("Spears","50% increased Physical Damage","Pike","Physical Damage: 150-290\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.60","Rare");
        check(SlotChoice.Obstacle(staff,spear,"Main I")=="Ice Strike and Tempest Bell only work with a Quarterstaff.","the reason names the skills: "+SlotChoice.Obstacle(staff,spear,"Main I"));
        check(SlotChoice.Obstacle(staff,Make("Quarterstaves","50% increased Physical Damage","Pole","Physical Damage: 150-290\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.60","Rare"),"Main I")=="","another weapon of the kind is fine");
        staff.Gear["Main II"]=Make("Quarterstaves","+10 to maximum Mana","Spare","Physical Damage: 50-90\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20","Rare").Raw;
        check(Fit.Stops(staff,spear,"Main I").Length==0,"the other weapon set can still use them");
        check(Fit.Stops(Hero("Spears",null,"Ice Strike"),Make("Two Hand Maces","+10 to maximum Mana"),"Main I").Length==0,"a skill that does not work today is not stopped");
        check(Fit.Stops(Hero("Wands",null,"Fireball","Spark"),Make("Staves","+10 to maximum Mana"),"Main I").Length==0,"spells work with every weapon");
        var guard=Hero("One Hand Maces","Tower Shields","Shield Charge");
        check(SlotChoice.Obstacle(guard,Make("Foci","+30 to maximum Mana"),"Off I")=="Shield Charge only works with a Shield." && SlotChoice.Obstacle(guard,Make("Two Hand Maces","+30 to maximum Mana"),"Main I").Contains("Shield Charge"),"a shield skill goes with the shield: "+SlotChoice.Obstacle(guard,Make("Foci","+30 to maximum Mana"),"Off I")+" / "+SlotChoice.Obstacle(guard,Make("Two Hand Maces","+30 to maximum Mana"),"Main I"));
        // Each swap leaves a weapon in one hand, both together leave none.
        var pair=Hero("One Hand Maces","One Hand Maces","Herald of Ice");Item wand=Make("Wands","+30 to maximum Mana","Rod","","Rare"),wall=Make("Tower Shields","+30 to maximum Life","Wall","","Rare");
        check(Fit.Stops(pair,wand,"Main I").Length==0 && Fit.Stops(pair,wall,"Off I").Length==0 && Fit.Stops(pair,new(){["Main I"]=wand,["Off I"]=wall},[]) is [{Skill:"Herald of Ice"}],"two finds can take the last weapon together");
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        check(Words.WrongWeapon([("Ice Strike",["Quarterstaff"])],"Spear")=="Ice Strike yalnız Quarterstaff ile çalışır." && Words.WrongWeapon([("Whirlwind",["Axe","Sword","Spear"])],"Bow")=="Whirlwind, Bow ile çalışmaz.","the reason in Turkish");
        check(new Disposal("DISENCHANT","Chance Shard",true){Build="Rage"}.Note=="Rage build'lerine yarar. Satılmazsa: Disenchant et","the card says who would want it");
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        check(new Disposal("DISENCHANT","Chance Shard",true){Build="Rage"}.Note=="Fits Rage builds. If it does not sell: Disenchant" && new Disposal("DISENCHANT","Chance Shard",true).Note=="If it does not sell: Disenchant (Chance Shard)","and stays as it was otherwise");
        // The explanation of a Unique that is turned down starts with what it lacks.
        string why=DecisionModel.ExplainPrompt(calm,crown,new LootReply("Crown","KORU","","2 Special Effects","20 Life"){Slot="Helmet",Certainty=.9,Candidate=1},"en");
        check(why.Contains("needs Rage, and nothing recorded for this character gives that") && !DecisionModel.ExplainPrompt(angry,crown,new LootReply("Crown","KORU","","2 Special Effects","20 Life"){Slot="Helmet",Certainty=.9,Candidate=1},"en").Contains("nothing recorded"),"the explanation opens with it");

        // Every Unique of the game, for four builds. The line stays short, tells no nonsense and holds in both directions.
        var bad=new List<string>();var suits=new Dictionary<string,int>();int told=0;
        foreach(var p in new[]{Hero("Two Hand Maces",null,"Boneshatter","Rage I"),Hero("Bows",null,"Lightning Arrow","Poison I"),Hero("Wands","Tower Shields","Fireball","Raise Zombie","Despair"),Hero("Quarterstaves",null,"Ice Strike","Killing Palm","Falling Thunder")})
            foreach(string text in UniqueTests.Texts(Path.Combine(AppContext.BaseDirectory,"Corpus","uniques.data"))){
                var i=Reader.Parse(text);string slot=Slots.For(i.Kind)[0];
                if(p.At(slot)==null)continue;
                string a=Fit.Context(p,i,slot),b=Fit.Context(p,i,slot,true);
                if(a!="")told++;
                if(a.Length>1500 || a.Contains("  ") || a.Contains(", from") || a.Replace("Candidate:","Equipped item:")!=b.Replace("Candidate:","Equipped item:") || a.Contains('\n'))bad.Add(i.Name+": "+a);
                if(Fit.Elsewhere(p,i,slot) is string kind)suits[kind]=suits.GetValueOrDefault(kind)+1;
            }
        check(bad.Count==0 && told>200,$"every Unique is told in one line ({told})"+string.Concat(bad.Take(4).Select(x=>"\n"+x)));
        check(suits.Count>=12,"and for whom: "+string.Join(", ",suits.OrderByDescending(x=>x.Value).Select(x=>x.Key+" "+x.Value)));
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
}
