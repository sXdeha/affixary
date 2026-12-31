using System.Text.Json;
using Lens;

// Mistakes the random test of 1.15.1 found, each as one small case, and a short run of that test.
static class GuardTests {
    static Item Make(string kind,string mods,string name="Test Piece",string rarity="Rare",string shown="",string needs="")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\n{(rarity is "Magic" or "Normal"?"":"Test Base\n")}--------\n{(shown==""?"":shown+"\n--------\n")}{(needs==""?"":"Requires: "+needs+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(int plan,params (string Slot,Item Item)[] gear){
        var p=new Profile{Name="Hero",Class="Sorceress",Ascendancy="",Plan=Profile.Plans[plan],Level=47};
        foreach(var (slot,item) in gear)p.Record(slot,item);
        foreach(string k in Item.Res)p.Totals[k]=40;
        foreach(string k in Item.Attr)p.Totals[k]=90;
        p.Totals["Life"]=1200;p.SheetLevel=p.Level;p.SheetAt=DateTimeOffset.UtcNow;p.SheetDerived=false;return p;
    }
    static LootReply Ask(Profile p,Item item,double yes,string? slot=null){
        var s=new State{UseApi=true,ProviderId="google",ReplyLanguage="en",UiLanguage="en"};
        object Odds(string a,string b,double share)=>new{choice=share>.5?a:b,probabilities=new Dictionary<string,double>{[a]=share,[b]=1-share}};
        var body=new Dictionary<string,object>{["decision"]=item.Vendor?Odds("BUY","PASS",yes):Odds("EQUIP","KEEP",yes)};
        if(slot!=null)body["slot"]=new{choice=slot.Replace(' ','_'),probabilities=new Dictionary<string,double>{[slot.Replace(' ','_')]=.95}};
        return new UniversalRequest(p,s,DecisionModel.Id,[item]).Read(p,s,DecisionModel.Id,JsonSerializer.Serialize(body)).Single();
    }
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        Look(check);Offers(check);Lines(check);Differences(check);Silent(check);Gaps(check);Hands(check);Missing(check);Goals(check);Shifts(check);Settled(check);Keys(check);NotYet(check);Stops(check);
        var broken=DecisionFuzz.Run(1500,115);
        check(broken.Count==0,"1500 invented decisions keep every rule: "+string.Join(", ",broken.Select(x=>x.Value+" "+x.Key)));
        foreach(string met in new[]{"TAK","KORU","BUY","PASS","guard","counted","upgradable","other slot","second slot too","both hands note","no better line","no worse line","changed places","unread line"})
            check(DecisionFuzz.Met.GetValueOrDefault(met)>=5,"the random test reaches: "+met);
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
    // Obsidian is the only look. A record of any older version opens in it and keeps everything else.
    static void Look(Action<bool,string> check){
        var kept=JsonSerializer.Deserialize<State>(JsonSerializer.Serialize(new State{OrbAccent="violet",Face="sans"}))!;
        check(kept is {OrbAccent:"violet",Face:"sans",Theme:"orb"},"the accent and the letters are kept");
        check(JsonSerializer.Serialize(new State()).Contains("\"Theme\":\"orb\""),"an older version that is put back opens in Obsidian too");
        string at=Path.Combine(Path.GetTempPath(),"lens-look-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(at);
            var was=new Store(at);was.Load();
            foreach(string theme in new[]{"black","aero","something else"}){
                File.WriteAllText(was.FilePath,JsonSerializer.Serialize(new State{OrbAccent="cyan",Face="odd",CompactView=true,Inspect="Ctrl+Alt+I"}).Replace("\"Theme\":\"orb\"",$"\"Theme\":\"{theme}\",\"Accent\":\"rose\",\"AeroAccent\":\"lime\""));
                check(new Store(at).Load() is {Theme:"orb",OrbAccent:"cyan",Face:"",CompactView:true,Inspect:"Ctrl+Alt+I"},"a record with "+theme+" opens in Obsidian and keeps its settings");
            }
        }finally{if(Directory.Exists(at))Directory.Delete(at,true);}
    }
    static void Offers(Action<bool,string> check){
        var old=Make("Boots","+40% to Cold Resistance","Old Boots",shown:"Armour: 40");
        var p=Hero(3,("Boots",old));p.Totals["Cold res"]=80;
        Item Offer(string price,string more=""){var i=Make("Boots","+90 to maximum Life\n+20% to Fire Resistance"+more+price,"New Boots",shown:"Armour: 60");i.Vendor=true;return i;}
        foreach(string price in new[]{"\n--------\nCost: 1101 Gold","\n--------\nCost:\n1,101x Gold","\nPrice: 1.101 Gold"}){
            var offer=Offer(price);
            check(offer.Unknown.Count==0 && offer.Price=="1.101 Gold","a price is not an unread modifier");
            check(Ask(p,offer,.9) is {Verdict:"PASS",LocalGuard:not null},"an offer that drops a capped Resistance is not bought");
        }
        check(Offer("\nCost: a kiss").Unknown.Count==1,"other text under the title stays unread");
        var vague=Make("Boots","+90 to maximum Life\nYour steps are quiet","Odd Boots",shown:"Armour: 60");
        check(Ask(p,vague,.9) is {Verdict:"KORU",LocalGuard:not null},"an unread line about something else does not hide a lost Resistance cap");
        check(Ask(p,Make("Boots","+90 to maximum Life\nResistances are doubled","Odd Boots",shown:"Armour: 60"),.9).Verdict=="TAK","an unread line about Resistances leaves the answer to the model");
    }
    // 1.22.1. Boots that won were turned down with a bare "do not equip", because of an attribute typed in many levels ago.
    static void NotYet(Action<bool,string> check){
        var worn=Make("Boots","+20 to maximum Life","Old Boots",shown:"Evasion Rating: 40");
        Item Next(string needs)=>Make("Boots","+80 to maximum Life\n+20% to Fire Resistance","New Boots",shown:"Evasion Rating: 90",needs:needs);
        Profile Has(int dex,int level=47,int sheet=47,Item? boots=null){var h=Hero(3,("Boots",boots??worn));h.Totals["Dex"]=dex;h.Level=level;h.SheetLevel=sheet;return h;}
        var marked=Next("Level 40, 72 Dex (unmet)");
        check(marked.Needs["Dex"]==72 && marked.Level==40 && marked.Unmet.SetEquals(["Dex"]) && marked.Unknown.Count==0,"the mark of the game is read");
        check(Next("Level 40 (unmet), 72 (unmet) Dex").Unmet.SetEquals(["Dex","Level"]) && Next("Level 40, 72 (augmented) Dex").Unmet.Count==0,"on either side of the name, and only where it stands");
        var old=Ask(Has(58,51),marked,.6);
        check(old is {Verdict:"SAKLA",Conditions:"Dexterity 72",Out:null,Obstacle:"Needs 72 Dexterity, you had 58 at Level 47. Keep it until then."},"an old total says how old it is: "+old.Verdict+" "+old.Reason);
        check(Ask(Has(58),marked,.6).Obstacle=="Needs 72 Dexterity, you have 58. Keep it until then.","a confirmed total is named");
        check(Ask(Has(30),marked,.6).Obstacle=="Needs 72 Dexterity, you have 30. That is far off, sell it if you need the room.","a large gap says so");
        check(Ask(Has(90,51),marked,.6) is {Verdict:"SAKLA"} lost && lost.Reason=="Needs 72 Dexterity. Keep it until then.","the game knows better than an old total: "+Ask(Has(90,51),marked,.6).Reason);
        check(Ask(Has(90),marked,.6) is {Verdict:"TAK"},"a total confirmed at this level is newer than the copy");
        var empty=Has(58,51);empty.Totals.Clear();
        check(Ask(empty,marked,.6) is {Verdict:"SAKLA",Reason:"Needs 72 Dexterity. Keep it until then."},"without any total the mark is enough");
        // Attributes from passives are not in the record, the copied text shows them.
        check(Ask(Has(58,51),Next("Level 40, 72 Dex"),.6) is {Verdict:"TAK",LocalGuard:null,Reason:"Requires Dexterity 72."},"a requirement the game does not mark is met in spite of an old total");
        check(Ask(Has(58),Next("Level 40, 72 Dex"),.6) is {Verdict:"SAKLA"},"a confirmed total still counts");
        var nimble=Make("Boots","+20 to maximum Life\n+15 to Dexterity","Nimble Boots",shown:"Evasion Rating: 40");
        var own=Ask(Has(58,51,47,nimble),Next("Level 40, 72 Dex"),.6);
        check(own.Obstacle=="Needs 72 Dexterity, you have 57 without Nimble Boots. Keep it until then.","the bonus of the item that comes off does not carry the new one: "+own.Verdict+" "+own.Reason);
        check(Ask(Has(58),Next("Level 60, 72 Dex"),.6).Obstacle=="Needs Level 60 and 72 Dexterity. That is far off, sell it if you need the room.","two gaps are told in one sentence");
        check(Ask(Has(58),Next("Level 50, 20 Dex"),.6).Obstacle=="Needs Level 50, you are 47. Keep it until then.","a level is named with the present one");
        check(Ask(Has(58,47,47,Make("Boots","+20 to maximum Life\n25% increased Movement Speed","Fast Boots",shown:"Evasion Rating: 40")),marked,.2) is {Verdict:"KORU",Obstacle:null,Out:not null},"boots that lost are not kept for later");
        // What is worn works, whatever an old record says.
        var glove=Make("Gloves","+20 to maximum Life","Fine Gloves",shown:"Evasion Rating: 40",needs:"Level 40, 80 Dex");
        var late=Has(58,51,47,Make("Boots","+20 to maximum Life\n+5 to Strength","Old Boots",shown:"Evasion Rating: 40"));late.Record("Gloves",glove);late.Totals["Dex"]=58;
        check(Ask(late,Next(""),.6) is {Verdict:"TAK"},"worn gloves prove their own requirement");
        // Another obstacle that can be removed says "yet", a build that cannot use the item does not.
        var cold=Make("Boots","+40% to Cold Resistance","Cold Boots",shown:"Evasion Rating: 40");var hole=Has(90,47,47,cold);hole.Totals["Cold res"]=60;
        check(Ask(hole,Next(""),.9) is {Verdict:"KORU",Waits:true,Obstacle.Length:>0},"a Resistance that has to be made up first can wait");
        var staff=Make("Staves","20% increased Cast Speed","Old Staff",shown:"");var held=Hero(3,("Main I",staff),("Off I",Make("Foci","+20 to maximum Mana","Old Focus",shown:"Energy Shield: 30")));
        check(Ask(held,Make("Foci","+50 to maximum Mana","New Focus",shown:"Energy Shield: 40"),.9) is {Verdict:"KORU",Waits:false,Obstacle.Length:>0},"a hand that is not free does not get free by waiting");
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        check(Words.NotYet([("Dex",72,58)],47,"")=="72 Dexterity gerekiyor, Level 47 kaydında 58. O zamana kadar sakla." && Words.NotYet([("Dex",72,58)],0,"")=="72 Dexterity gerekiyor, sende 58 var. O zamana kadar sakla.","the same in Turkish");
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
    }
    // 1.22.1. A ring took away Intelligence a skill needs, and the card only spoke of one missing point of Dexterity.
    static void Stops(Action<bool,string> check){
        var ring=Make("Rings","+12 to Intelligence\n+7 to all Attributes","Old Ring");
        var blade=Make("Gloves","+20 to maximum Life","Sharp Gloves",shown:"Evasion Rating: 40",needs:"Level 40, 52 Dex");
        var next=Make("Rings","+30 to maximum Life\n+12% to Chaos Resistance","New Ring");
        Profile Has(params Gem[] gems){
            var h=Hero(3,("Ring R",ring),("Gloves",blade));h.Totals["Dex"]=58;h.Totals["Int"]=90;h.Totals["Str"]=93;h.Level=51;h.Skills=[..gems];
            h.Record("Ring L",Make("Rings","+90 to maximum Life\n+40% to Fire Resistance","Good Ring"));h.Totals["Dex"]=58;h.Totals["Int"]=90;h.Totals["Str"]=93;h.Totals["Fire res"]=40;h.Totals["Chaos res"]=40;return h;
        }
        Gem Skill(string name,string needs)=>new(name,12,false,needs);
        string Why(params Gem[] gems)=>Ask(Has(gems),next,.9,"Ring R").LocalGuard??"";
        string curse=Why(Skill("Weak Strike","46 Dex, 46 Int"),Skill("Dark Curse","82 Int"));
        check(curse.StartsWith("Dark Curse needs 82 Intelligence, 71 would be left. Sharp Gloves needs 52 Dexterity, 51 would be left. Get 11 Intelligence and 1 Dexterity elsewhere first."),"every obstacle is told, the skill first: "+curse);
        string two=Why(Skill("Dark Curse","82 Int"),Skill("Cold Curse","75 Int"));
        check(two.StartsWith("Dark Curse and Cold Curse need up to 82 Intelligence, 71 would be left."),"all skills that stop are named: "+two);
        string many=Why(Skill("A One","82 Int"),Skill("B Two","80 Int"),Skill("C Three","79 Int"),Skill("D Four","78 Int"));
        check(many.StartsWith("A One, B Two and 2 more need up to 82 Intelligence"),"a long list is counted: "+many);
        string alone=Why();
        check(alone.StartsWith("Sharp Gloves needs 52 Dexterity, 51 would be left. Equip it once your Dexterity is 59, it was 58 at Level 47."),"one obstacle keeps its goal: "+alone);
        check(Words.AttributeNeed("Old Coat",116,"Strength",60,116,60,0)=="Old Coat needs 116 Strength, you have 60." && Words.AttributeNeed("Old Coat",116,"Strength",90,130,104,0)=="Old Coat needs 116 Strength, 90 would be left. Equip it once your Strength is 130, it is 104 now.","what is there and what is needed fit into one sentence");
        check(!Why(Skill("Dead Curse","95 Int")).Contains("Dead Curse"),"a skill that does not work today is not blamed on the ring");
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        string turkish=Words.Halted([new Halt(["Sharp Gloves"],false,"Dex",52,51,58,58),new Halt(["Dark Curse"],true,"Int",82,71,90,90)],0);
        check(turkish=="Dark Curse için 82 Intelligence gerekiyor, 71 kalıyor. Sharp Gloves için 52 Dexterity gerekiyor, 51 kalıyor. Önce başka yerden 11 Intelligence ve 1 Dexterity bul.","the same in Turkish: "+turkish);
        check(Words.WhyNot("Ring R",turkish)=="Ring R: "+turkish[..turkish.IndexOf(" Önce",StringComparison.Ordinal)],"the advice does not follow an item that goes into the other slot");
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        check(!Words.WhyNot("Ring R",curse[..(curse.IndexOf("first.",StringComparison.Ordinal)+6)]).Contains("elsewhere"),"nor in English");
    }
    static void Lines(Action<bool,string> check){
        var worn=Make("Rings","+40 to maximum Life\n+20% to Fire Resistance","Old Ring");
        var p=Hero(3,("Ring L",worn),("Ring R",Make("Rings","+90 to maximum Life\n+40% to Fire Resistance\n+30% to Cold Resistance","Good Ring")));
        var less=Make("Rings","+30 to maximum Life\n+20% to Fire Resistance","Small Ring");
        check(Dominance.Of(less,worn)==-1 && Dominance.Of(worn,less)==1,"one item can be better in every line");
        check(Ask(p,less,.95,"Ring L") is {Verdict:"KORU",Counted:true,LocalGuard:null,Out:not null} no && no.Reason==Words.NoBetterLine(false),"an item without a better line is never worn");
        var twin=Make("Rings","+40 to maximum Life\n+20% to Fire Resistance","Twin Ring");
        check(Dominance.Same(twin,worn) && Ask(p,twin,.95,"Ring L").Reason==Words.NoBetterLine(true),"the same values are no upgrade");
        var better=Make("Rings","+60 to maximum Life\n+20% to Fire Resistance","New Ring");
        check(Ask(p,better,.95,"Ring R") is {Slot:"Ring L"},"an item that cannot replace one ring is compared with the other one");
        check(Ask(p,better,.05,"Ring L") is {Verdict:"TAK",Slot:"Ring L",Counted:true,LocalGuard:null,Out:null} up && up.Reason==Words.OnlyBetter,"an item that is only better is worn");
        check(Ask(p,better,.05,"Ring R") is {Verdict:"TAK",Slot:"Ring L",Counted:true},"it goes to the ring it beats, whichever one the model named");
        var early=Make("Rings","+60 to maximum Life\n+20% to Fire Resistance","Late Ring",needs:"Level 99");
        check(Ask(p,early,.05,"Ring L") is {Verdict:"SAKLA",Conditions:"Level 99",Out:null},"an item that is only better but cannot be worn yet is kept for later");
        var idle=Make("Rings","+40 to maximum Life\n+20% to Fire Resistance\n15% increased Light Radius","Bright Ring");
        check(!Dominance.Wins(p,idle,"Ring L") && Ask(p,idle,.05,"Ring L") is {Verdict:"KORU",Out:null} kept && kept.Reason==Words.NoWorseLine,"a gain the build does not use leaves the answer to the model and is not thrown away");
        var sale=Make("Rings","+60 to maximum Life\n+20% to Fire Resistance\n--------\nCost: 900 Gold","Shop Ring");sale.Vendor=true;
        check(Ask(p,sale,.05,"Ring L") is {Verdict:"PASS"},"spending gold is left to the model");
        check(Dominance.Of(Make("Rings","+60 to maximum Life","A"),worn)==0 && Dominance.Of(Make("Rings","+60 to maximum Life\n+20% to Fire Resistance\nOdd effect","B"),worn)==0 &&
            Dominance.Of(Make("Rings","+60 to maximum Life\n+20% to Fire Resistance","C","Unique"),worn)==0 && Dominance.Of(null,worn)==0,"mixed, unread, unique and missing items are left to the model");
        // 1.23.9. A second copy of a Unique differs only in its rolls. A worse one is never worn, a better one stays with the model.
        var loop=Make("Rings","+40 to maximum Life\n+20% to Fire Resistance\nOdd effect","Odd Loop","Unique");var again=Make("Rings","+34 to maximum Life\n+20% to Fire Resistance\nOdd effect","Odd Loop","Unique");
        var q=Hero(3,("Ring L",loop),("Ring R",Make("Rings","+90 to maximum Life\n+40% to Fire Resistance\n+30% to Cold Resistance","Good Ring")));
        check(Dominance.Of(again,loop)==-1 && Ask(q,again,.95,"Ring L") is {Verdict:"KORU",Counted:true,LocalGuard:null} copy && copy.Reason==Words.NoBetterLine(false),"a copy of a worn Unique with lower rolls is never worn");
        q=Hero(3,("Ring L",again),("Ring R",Make("Rings","+90 to maximum Life\n+40% to Fire Resistance\n+30% to Cold Resistance","Good Ring")));
        check(Dominance.Of(loop,again)==1 && !Dominance.Wins(q,loop,"Ring L") && Ask(q,loop,.95,"Ring L") is {Verdict:"TAK",Counted:false} && Ask(q,loop,.05,"Ring L").Verdict=="KORU","a copy with higher rolls is left to the model");
        check(Dominance.Of(Make("Rings","+34 to maximum Life\n+20% to Fire Resistance\nOdd effect","Other Loop","Unique"),loop)==0 && Dominance.Of(Make("Rings","+34 to maximum Life\n+20% to Fire Resistance\nOther effect","Odd Loop","Unique"),loop)==0,"another Unique and another line are no copy");
        check(!new UniversalRequest(q,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[loop]).Prompt.Contains("Line by line"),"the request for a Unique stays as it was measured");
        var plain=Make("Boots","+20 to maximum Life",shown:"Armour: 40");var open=Make("Boots","+10 to maximum Life",shown:"Armour: 40\n--------\nSockets: S");
        check(Dominance.Of(open,plain)==0,"a free socket can make up for a lower line");
        string text=new UniversalRequest(p,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[less]).Prompt;
        check(text.Contains("Line by line Ring L: no line of the candidate is higher"),"the model is told what the lines say");
    }
    // 1.23.9. A swap that opens several Resistance gaps names all of them, the widest first.
    static void Gaps(Action<bool,string> check){
        var p=Hero(1,("Belt",Make("Belts","+20% to Fire Resistance\n+34% to Lightning Resistance\n+30% to Cold Resistance","Old Belt")),("Helmet",Make("Helmets","+30% to Fire Resistance","Old Helmet")));
        p.Totals["Fire res"]=80;p.Totals["Cold res"]=70;p.Totals["Lightning res"]=75;p.Totals["Life"]=1500;
        var bare=Make("Belts","+90 to maximum Life","New Belt");
        string all=Ask(p,bare,.95,"Belt").LocalGuard??"";
        check(all=="Resistances fall: Lightning 75% → 41%, Cold 70% → 40%, Fire 80% → 60%. Recover all three before swapping.","every Resistance that falls too low is told at once: "+all);
        string two=Ask(p,Make("Belts","+90 to maximum Life\n+20% to Fire Resistance","New Belt"),.95,"Belt").LocalGuard??"";
        check(two=="Resistances fall: Lightning 75% → 41%, Cold 70% → 40%. Recover both before swapping.","two of them as well: "+two);
        check(Ask(p,Make("Belts","+90 to maximum Life\n+20% to Fire Resistance\n+30% to Cold Resistance","New Belt"),.95,"Belt").LocalGuard=="Lightning Resistance 75% → 41%. Recover 34% before swapping.","one alone reads as before");
        check(Words.WhyNot("Ring R",two)=="Ring R: Resistances fall: Lightning 75% → 41%, Cold 70% → 40%.","the advice does not follow an item that goes into the other slot: "+Words.WhyNot("Ring R",two));
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        string turkish=Ask(p,bare,.95,"Belt").LocalGuard??"";
        check(turkish=="Resistance düşüyor: Lightning 75% → 41%, Cold 70% → 40%, Fire 80% → 60%. Takmadan önce üçünü de telafi et.","the same in Turkish: "+turkish);
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
    }
    // 1.23.9. A verdict no number on the card speaks for tells what does: the effect that comes or goes, or that only the model sees it so.
    static void Silent(Action<bool,string> check){
        Item Mace(string mods,string name)=>Make("Two Hand Maces",mods,name,shown:"Physical Damage: 100-160\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10");
        var p=Hero(2,("Main I",Mace("+40 to Accuracy Rating\n+20 to Strength","Plain Ram")),("Helmet",Make("Helmets","+20 to maximum Mana","Old Hood",shown:"Energy Shield: 40")));
        var idol=Mace("50% increased Damage while you have a Totem","Idol Ram");
        check(Ask(p,idol,.95,"Main I") is {Verdict:"TAK"} up && up.Reason==Words.EffectLine("50% increased Damage while you have a Totem",true),"what an item is worn for is told when every number falls: "+Ask(p,idol,.95,"Main I").Reason);
        check(Ask(p,idol,.05,"Main I") is {Verdict:"KORU",Reason:"",Out:not null},"a loss on the card is reason enough");
        var crown=Make("Helmets","+80 to maximum Mana\n10% of Damage taken bypasses Energy Shield","Dark Crown",shown:"Energy Shield: 62");
        check(Ask(p,crown,.05,"Helmet") is {Verdict:"KORU",Out:not null} no && no.Reason==Words.EffectLine("10% of Damage taken bypasses Energy Shield",true),"the price of an item is told when only gains are on the card: "+Ask(p,crown,.05,"Helmet").Reason);
        p.Record("Helmet",Make("Helmets","+20 to maximum Mana\nEvery 5 Rage also grants 1% chance to Freeze","Rage Hood","Unique",shown:"Energy Shield: 40"));
        var plain=Make("Helmets","+80 to maximum Mana","Plain Hood",shown:"Energy Shield: 62");
        check(Ask(p,plain,.05,"Helmet") is {Verdict:"KORU"} gone && gone.Reason==Words.EffectLine("Every 5 Rage also grants 1% chance to Freeze",false),"so is the effect that goes with the worn one: "+Ask(p,plain,.05,"Helmet").Reason);
        var slow=Make("Two Hand Maces","40% increased Physical Damage","Slow Ram",shown:"Physical Damage: 110-170\nCritical Hit Chance: 5.00%\nAttacks per Second: 0.70");
        p.Record("Main I",Make("Two Hand Maces","30% increased Physical Damage","Fast Ram",shown:"Physical Damage: 100-160\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10"));
        check(Ask(p,slow,.95,"Main I") is {Verdict:"TAK"} odd && odd.Reason==Words.LowerButWanted,"a verdict against every number says that it is the model's");
        var quick=Make("Two Hand Maces","20% increased Physical Damage","Quick Ram",shown:"Physical Damage: 95-150\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.60");
        check(Ask(p,quick,.05,"Main I") is {Verdict:"KORU",Out:null} kept && kept.Reason==Words.NoWorseLine,"and nothing is destroyed for it");
        var high=Make("Two Hand Maces","20% increased Physical Damage","High Ram",shown:"Physical Damage: 195-250\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.60",needs:"Level 99");high.Vendor=true;p.Level=70;
        check(Ask(p,high,.95,"Main I") is {Verdict:"PASS"} early && early.LocalGuard==Words.LevelShort("High Ram",99,70),"an offer for a higher Level names the Level of the character: "+Ask(p,high,.95,"Main I").LocalGuard);
        quick.Vendor=true;
        check(Ask(p,quick,.05,"Main I") is {Verdict:"PASS"} pass && pass.Reason==Words.BetterNotBought,"an offer says the same about buying");
        check(new[]{"Curses have no Activation Delay","You have no Accuracy Penalty at Distance","Skills reserve 50% less Spirit","20% less Damage taken if you have not been Hit Recently","Damage over Time cannot bypass your Energy Shield","Cannot be Frozen"}.All(l=>!ItemFacts.Costly(l)) &&
            new[]{"25% less Life Regeneration Rate","Lose 5 Life when you use a Skill","Curses you inflict are reflected back to you","Projectiles from Spells cannot Pierce","10% increased Mana Cost of Skills"}.All(ItemFacts.Costly),"the price of an item is told from what it gives");
    }
    static void Differences(Action<bool,string> check){
        var old=Make("Rings","24% increased Mana Regeneration Rate\n3.2 Life Regeneration per second","Old Ring");
        var next=Make("Rings","16% increased Rarity of Items found\nGain 5 Mana per enemy killed","New Ring");
        var (gains,losses)=ItemFacts.Sides(next,old);
        check(gains=="16% Rarity of Items found, 5 Mana per Enemy killed" || gains=="5 Mana per Enemy killed, 16% Rarity of Items found","every gained line is on the card: "+gains);
        check(losses.Contains("24% Mana Regeneration Rate") && losses.Contains("3.2 Life Regeneration per second"),"every lost line is on the card: "+losses);
        check(ItemFacts.Sides(Make("Amulets","25% increased Critical Damage Bonus"),Make("Amulets","+5 to Strength")).Gains=="25% Critical Damage Bonus","a bonus in percent is written in percent");
        var knife=Reader.Parse("Item Class: Daggers\nRarity: Rare\nA\nB\n--------\nPhysical Damage: 20-40\nCritical Hit Chance: 9.00%\nAttacks per Second: 1.50\n--------\nItem Level: 60\n--------\n+5 to Strength");
        var blade=Reader.Parse(knife.Raw.Replace("20-40","40-80").Replace("9.00","12.00"));
        check(ItemFacts.Sides(blade,knife) is ("45 Weapon DPS, 3% Base Critical Hit Chance","-"),"weapon damage is written once: "+ItemFacts.Sides(blade,knife));
        var many=Make("Belts",string.Join("\n","24% increased Flask Charges gained","10% reduced Flask Charges used","22% increased Charm Effect Duration","10% reduced Charm Charges used","Has 3 Charm Slots","22% increased Flask Life Recovery rate","22% increased Flask Mana Recovery rate","30% increased Stun Threshold","20% reduced Freeze Duration on you","+10% to Fire Resistance","+10 to Strength","24% increased Flask Effect Duration","5% of Damage taken Recouped as Life"));
        check(ItemFacts.Sides(many,Make("Belts","+1 to maximum Mana")).Gains.Length<480,"a long list still fits the reply");
    }
    static void Hands(Action<bool,string> check){
        var wand=Make("Wands","30% increased Spell Damage","Old Wand");
        var staff=Make("Staves","90% increased Spell Damage","New Staff");
        Profile With(string focus,int cold=40){var p=Hero(3,("Main I",wand),("Off I",Make("Foci",focus,"Old Focus",shown:"Energy Shield: 30")));p.Totals["Cold res"]=cold;return p;}
        check(HandSwap.Falls(With("+20 to maximum Mana"),staff,"Main I")?.Name=="Old Focus" && HandSwap.Falls(With("+20 to maximum Mana"),Make("Wands","+5 to Strength"),"Main I")==null,"a staff takes the focus off, a wand does not");
        check(Ask(With("+20 to maximum Mana"),staff,.9) is {Verdict:"TAK"} ok && ok.Reason.Contains("Old Focus"),"the card says that the focus comes off");
        check(Ask(With("+30% to Cold Resistance",80),staff,.9) is {Verdict:"KORU"} cold && cold.LocalGuard!.Contains("Old Focus") && cold.LocalGuard.Contains("50%"),"the Resistance of the focus counts as lost: ");
        var needy=With("+40 to Intelligence");needy.Record("Helmet",Make("Helmets","+5 to maximum Life","Old Hat",shown:"Energy Shield: 20",needs:"Level 40, 60 Int"));
        needy.Totals["Int"]=90;needy.SheetDerived=false;needy.SheetAt=DateTimeOffset.UtcNow;
        check(Ask(needy,staff,.9) is {Verdict:"KORU"} hat && hat.LocalGuard!.Contains("Old Hat needs 60 Intelligence, 50 would be left"),"other gear must still work without the focus");
        // The shield comes off with the maul, so its own requirement no longer counts.
        Item mace(string cls,string name,string mod)=>Reader.Parse($"Item Class: {cls}\nRarity: Rare\n{name}\nTest Mace\n--------\nPhysical Damage: 40-80\nAttacks per Second: 1.10\n--------\nItem Level: 60\n--------\n{mod}");
        var guard=Hero(2,("Main I",mace("One Hand Maces","Old Mace","+18 to Strength")),("Off I",Make("Shields","+5 to maximum Life","Old Wall",shown:"Armour: 90",needs:"Level 40, 31 Str")));guard.Totals["Str"]=38;
        check(Ask(guard,mace("Two Hand Maces","New Maul","+40 to Accuracy Rating"),.9) is {Verdict:"TAK",LocalGuard:null},"the requirement of an item that comes off does not hold the swap");
        var held=Hero(3,("Main I",staff),("Off I",Make("Foci","+5 to maximum Mana","Left Focus",shown:"Energy Shield: 30")));
        check(Ask(held,Make("Foci","+50 to maximum Mana","New Focus",shown:"Energy Shield: 40"),.9) is {Verdict:"KORU"} hand && hand.LocalGuard!.Contains("no free hand"),"nothing goes next to a staff");
        var dark=Hero(3,("Main I",Make("Staves","Unidentified","Dark Staff")),("Off I",Make("Foci","+5 to maximum Mana","Left Focus",shown:"Energy Shield: 30")));
        check(Ask(dark,Make("Foci","+50 to maximum Mana","New Focus",shown:"Energy Shield: 40"),.9).Verdict=="KORU","an unidentified staff needs both hands as well");
        check(HandSwap.Falls(held,Make("Staves","99% increased Spell Damage","Next Staff"),"Main I")==null,"a focus left in the records does not come off twice");
        var lost=Ask(With("+30 to Intelligence\n+20 to maximum Mana"),staff,.9);
        check(lost.Losses.Contains("30 Intelligence") && lost.Losses.Contains("30 Energy Shield") && lost.Gains=="60% Spell Damage","the card counts what leaves with the focus: "+lost.Losses);
        var bow=Hero(1,("Main I",Reader.Parse("Item Class: Bows\nRarity: Rare\nOld Bow\nTest Bow\n--------\nPhysical Damage: 20-40\nAttacks per Second: 1.20\n--------\nItem Level: 60\n--------\n+5 to Strength")),("Off I",Make("Quivers","+20 to maximum Life","Old Quiver")));
        // A great weapon beside a shield needs a passive. A bow takes the shield off, whose requirement then no longer counts.
        var titan=Hero(1,("Main I",mace("Two Hand Maces","Left Maul","+9 to Strength")),("Off I",Make("Shields","+5 to maximum Life","Old Wall",shown:"Armour: 90",needs:"Level 18, 57 Str")));
        titan.Totals["Str"]=64;titan.SheetDerived=false;titan.SheetAt=DateTimeOffset.UtcNow;
        var longbow=Reader.Parse("Item Class: Bows\nRarity: Rare\nLong Bow\nTest Bow\n--------\nPhysical Damage: 60-120\nAttacks per Second: 1.20\n--------\nItem Level: 60\n--------\n+5 to maximum Life");
        check(HandSwap.Falls(titan,longbow,"Main I")?.Name=="Old Wall" && Ask(titan,longbow,.9) is {Verdict:"TAK",LocalGuard:null},"the shield beside a great weapon comes off for a bow and holds nothing back");
        check(HandSwap.Falls(bow,Reader.Parse(bow.At("Main I")!.Raw.Replace("Old Bow","New Bow")),"Main I")==null,"a bow keeps its quiver");
        string maul(string name)=>$"Item Class: Two Hand Maces\nRarity: Rare\n{name}\nTest Maul\n--------\nPhysical Damage: 40-80\nAttacks per Second: 1.10\n--------\nItem Level: 60\n--------\n+5 to Strength";
        var giant=Hero(2,("Main I",Reader.Parse(maul("Old Maul"))),("Off I",Make("Shields","+20 to maximum Life","Old Wall",shown:"Armour: 90")));
        check(HandSwap.Falls(giant,Reader.Parse(maul("New Maul")),"Main I")==null && HandSwap.Guard(giant,Make("Shields","+40 to maximum Life","New Wall",shown:"Armour: 90"),"Off I")=="","a character that already holds a maul in one hand keeps the shield");
    }
    static void Shifts(Action<bool,string> check){
        // Fire 10 and Cold 60 become 45 and 25. The weakest element is better off, so this is the model's decision.
        var p=Hero(3,("Belt",Make("Belts","+35% to Cold Resistance","Old Belt")));p.Totals["Fire res"]=10;p.Totals["Cold res"]=60;
        var next=Make("Belts","+35% to Fire Resistance\n+60 to maximum Life","New Belt");
        check(Ask(p,next,.9) is {Verdict:"TAK"},"a loss that lifts the weakest Resistance is allowed");
        p.Totals["Fire res"]=45;p.Totals["Cold res"]=45;
        check(Ask(p,next,.9) is {Verdict:"KORU",LocalGuard:not null},"a loss that opens a new hole is not");
        p.Totals["Fire res"]=10;p.Totals["Cold res"]=80;
        check(Ask(p,next,.9) is {Verdict:"KORU",LocalGuard:not null},"a Resistance at the cap stays protected when the swap does not repay it");
        // 1.22.0. Chaos 73 to 53 beside 37% Fire and 21% Lightning: fewer deaths than before, so the loss alone does not decide.
        var grip=Hero(3,("Belt",Make("Belts","+20% to Chaos Resistance","Dark Belt")));
        grip.Totals["Fire res"]=30;grip.Totals["Cold res"]=60;grip.Totals["Lightning res"]=50;grip.Totals["Chaos res"]=73;grip.Totals["Life"]=1500;
        var rich=Make("Belts","+37% to Fire Resistance\n+21% to Lightning Resistance\n+10 to maximum Life","Rich Belt");
        check(Ask(grip,rich,.9) is {Verdict:"TAK"},"a loss the same swap more than repays is left to the model");
        check(Ask(grip,rich,.05) is {Verdict:"KORU"},"a repaid loss never turns a no into a yes");
        check(Ask(grip,Make("Belts","+5% to Fire Resistance\n+60 to maximum Life","Poor Belt"),.9) is {Verdict:"KORU",LocalGuard:not null},"a loss that is not repaid still stops the swap");
        grip.Totals["Chaos res"]=80;
        check(Ask(grip,rich,.9) is {Verdict:"TAK"},"a repaid loss may also fall below the cap");
        grip.Totals["Chaos res"]=73;grip.Totals.Remove("Lightning res");
        check(Ask(grip,rich,.9) is {Verdict:"KORU",LocalGuard:not null},"with a Resistance unknown nothing counts as repaid");
        // The card of an item that is worn must not say what to repair before wearing it.
        var rings=Hero(3,("Ring L",Make("Rings","+10 to maximum Mana","Dull Ring")),("Ring R",Make("Rings","+38% to Fire Resistance","Fire Ring")));
        var moved=Ask(rings,Make("Rings","+90 to maximum Life\n+30% to Cold Resistance","New Ring"),.9,"Ring R");
        check(moved is {Verdict:"TAK",Slot:"Ring L"} && moved.Reason.StartsWith("Ring R: Fire Resistance 40%") && !moved.Reason.Contains("before swapping"),"the other ring is explained without advice: "+moved.Reason);
        var monk=Hero(0,("Body",Make("Body Armours","+30 to Spirit\n+10 to maximum Life",shown:"Evasion Rating: 90")));
        foreach(string gem in new[]{"Herald of Ice","Wind Dancer","Ghost Dance"})monk.Skills.Add(new(gem,5));
        var coat=Make("Body Armours","+90 to maximum Life","Life Coat",shown:"Evasion Rating: 90");
        monk.Totals["Spirit"]=100;
        check(SpiritSense.Note(monk,coat,"Body")=="You lose 30 Spirit and keep 70. Herald of Ice, Wind Dancer and Ghost Dance reserve 90. One of them turns off.","every buff that holds Spirit is counted: "+SpiritSense.Note(monk,coat,"Body"));
        monk.Totals["Spirit"]=130;
        check(SpiritSense.Note(monk,coat,"Body")=="You lose 30 Spirit and keep 100. Herald of Ice, Wind Dancer and Ghost Dance reserve 90.","enough Spirit is left");
        // 40% more weapon damage outweighs twenty Dexterity that nothing needs.
        Item bow(string name,int hit,string mod)=>Reader.Parse($"Item Class: Bows\nRarity: Rare\n{name}\nTest Bow\n--------\nPhysical Damage: {hit}-{hit*2}\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20\n--------\nItem Level: 60\n--------\n{mod}");
        var archer=Hero(1,("Main I",bow("Old Bow",40,"+20 to Dexterity")));archer.Class="Ranger";
        check(Compare.All(archer,bow("New Bow",56,"+5 to Strength"))[0].Gap>=2,"weapon damage counts for more than spare Dexterity");
        // A gem that could not be used before is no reason to refuse.
        p.Totals["Cold res"]=45;p.Totals["Dex"]=50;p.Skills.Add(new Gem("Test Strike",5,false,"70 Dex"));
        p.Record("Belt",Make("Belts","+10 to Dexterity","Old Belt"));p.Totals["Dex"]=50;p.SheetDerived=false;p.SheetAt=DateTimeOffset.UtcNow;
        check(Ask(p,Make("Belts","+90 to maximum Life","New Belt"),.9).Verdict=="TAK","a gem that already lacks its attribute does not hold the swap");
    }
    // 1.21.0. A goal in the player's own words is not a conflict just because it is no preset.
    static void Settled(Action<bool,string> check){
        // A refusal that can be counted says so, instead of passing for an opinion.
        var worn=Make("Belts","+40 to maximum Life\n+20% to Fire Resistance","Old Belt");
        var p=Hero(3,("Belt",worn));
        var no=Ask(p,Make("Belts","+30 to maximum Life\n+20% to Fire Resistance","Thin Belt"),.05);
        check(no is {Verdict:"KORU",Counted:true} && no.Reason==Words.NoBetterLine(false),"an item without a better line is counted, also when the model refused it: "+no.Reason);
        check(Ask(p,Make("Belts","+90 to maximum Life","Other Belt"),.05) is {Verdict:"KORU",Counted:false},"one that has a better line stays the model's decision");
        // The Movement Speed of the boots is lost as a whole when nothing else brings any.
        var boots=Make("Boots","25% increased Movement Speed\n+20 to maximum Life","Fast Trail");
        var slow=Make("Boots","+90 to maximum Life\n+30% to Cold Resistance","Slow Trail");
        var q=Hero(3,("Boots",boots));
        check(MoveSense.Context(q,slow,"Boots")=="Movement Speed Boots: 25% -> 0%. No other equipped item gives any.","the lost Movement Speed is written for the model: "+MoveSense.Context(q,slow,"Boots"));
        check(MoveSense.Context(q,Make("Boots","25% increased Movement Speed","Same Trail"),"Boots")=="" && MoveSense.Context(p,worn,"Belt")=="","nothing is written when it stays the same or for another slot");
        // Totals that were carried over a swap also count when two items are worn at once.
        var gate=Make("Helmets","+20 to maximum Life","Heavy Crown",shown:"Armour: 90",needs:"Level 40, 80 Str");
        var two=Hero(0,("Belt",Make("Belts","+8 to Strength\n+10 to maximum Life","Strong Belt")),("Amulet",Make("Amulets","+8 to Strength\n+10 to maximum Life","Strong Charm")),("Helmet",gate));
        two.Totals["Str"]=90;two.SheetDerived=true;
        Item[] finds=[Make("Belts","+90 to maximum Life","Life Belt"),Make("Amulets","+90 to maximum Life","Life Charm")];
        LootReply[] Both(int str){
            two.Totals["Str"]=str;
            var state=new State{UseApi=true,ProviderId="google",ReplyLanguage="en",UiLanguage="en"};
            object Yes()=>new{choice="EQUIP",probabilities=new Dictionary<string,double>{["EQUIP"]=.9,["KEEP"]=.1}};
            return new UniversalRequest(two,state,DecisionModel.Id,finds).Read(two,state,DecisionModel.Id,JsonSerializer.Serialize(new Dictionary<string,object>{["decision_1"]=Yes(),["decision_2"]=Yes()})).ToArray();
        }
        check(two.Estimated && Both(97).All(r=>r.Verdict=="TAK"),"two swaps that leave enough Strength are both worn");
        check(Both(90).All(r=>r.LocalGuard?.Contains("Heavy Crown")==true),"two swaps that switch off a third item together are not: "+Both(90)[0].Reason);
    }
    // The key of 1.21.0 never takes one that the player already gave to something else.
    static void Keys(Action<bool,string> check){
        State Read(Action<State> set){
            string at=Path.Combine(Path.GetTempPath(),"lens-keys-"+Guid.NewGuid().ToString("N"));
            try{Directory.CreateDirectory(at);var store=new Store(at);store.Load();var s=new State();set(s);store.Save(s);return new Store(at).Load();}
            finally{if(Directory.Exists(at))Directory.Delete(at,true);}
        }
        check(Read(_=>{}).VendorKey=="Ctrl+Shift+F7","vendor mode has a key of its own");
        check(Read(s=>s.VendorKey="").VendorKey=="Ctrl+Shift+F7","a record without the key gets the usual one");
        check(Read(s=>{s.Inspect="Ctrl+Shift+F7";s.VendorKey="";}) is {Inspect:"Ctrl+Shift+F7",VendorKey:"Ctrl+Alt+F7"},"a key that is already used stays where it was");
        check(Read(s=>s.VendorKey="Ctrl+Alt+V").VendorKey=="Ctrl+Alt+V","a chosen key is kept");
    }
    static void Goals(Action<bool,string> check){
        var p=Hero(1);p.Skills.Add(new("Lightning Arrow",9));p.Skills.Add(new("Ice Strike",9));p.PrimarySkill="Lightning Arrow";
        check(!new BuildIntent(p).Conflict,"the preset of the main skill fits");
        foreach(string mine in new[]{"Lightning Arrow Deadeye","my bow character"}){p.Plan=mine;check(!new BuildIntent(p).Conflict,"a goal in own words fits: "+mine);}
        p.Plan="Ice Strike Monk";check(new BuildIntent(p).Conflict,"a goal that names another recorded skill does not");
        p.Plan=Profile.Plans[3];check(new BuildIntent(p).Conflict,"nor does another preset");
    }
    static void Missing(Action<bool,string> check){
        var p=Hero(3,("Belt",Make("Belts","+20 to maximum Life","Old Belt",needs:"Level 12")));p.Level=0;p.SheetLevel=0;
        var next=Make("Belts","+80 to maximum Life","New Belt",needs:"Level 40");
        check(Ask(p,next,.9) is {Verdict:"TAK"} blind && blind.Reason.Contains("Level 40"),"an unrecorded level is written on the card and does not turn the answer around");
        p.Level=p.SheetLevel=30;
        var low=Ask(p,next,.9);
        check(low.Verdict!="TAK","a level that is known to be too low does");
        var hero=Hero(3,("Belt",Make("Belts","+20 to maximum Life\n+30% to Cold Resistance","Old Belt")));hero.Totals["Cold res"]=80;
        check(Ask(hero,Make("Belts","+80 to maximum Life","New Belt"),.9).LocalGuard is string only && !only.Contains("does not work either"),"an item with one slot is not refused for a second one");
    }
}
