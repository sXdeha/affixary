using System.Text.Json;
using Lens;

// What the application knows on its own since 1.15.0: two slots, Spirit, the class, items worth improving, the rating and the gaps a vendor can fill.
// The items follow real cases, names and characters are made up.
static class SenseTests {
    static Item Make(string kind,string mods,string name="Test Piece",string rarity="Rare",string shown="",string needs="")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\n{(rarity=="Magic"?"":"Test Base\n")}--------\n{(shown==""?"":shown+"\n--------\n")}{(needs==""?"":"Requires: "+needs+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(int level,string cls="Monk",int plan=0,int dex=100){
        var p=new Profile{Name="Hero",Class=cls,Ascendancy="",Plan=Profile.Plans[plan],Level=level};
        foreach(string k in Item.Res)p.Totals[k]=40;
        p.Totals["Str"]=60;p.Totals["Dex"]=dex;p.Totals["Int"]=90;p.Totals["Life"]=level*24;p.Totals["Spirit"]=60;
        return p;
    }
    // Recording gear changes the totals, so the sheet is confirmed afterwards.
    static Profile Seal(Profile p,int dex=100){
        p.Totals["Dex"]=dex;p.Totals["Spirit"]=60;foreach(string k in Item.Res)p.Totals[k]=40;
        p.Totals["Str"]=60;p.Totals["Int"]=90;p.Totals["Life"]=p.Level*24;
        p.SheetLevel=p.Level;p.SheetAt=DateTimeOffset.UtcNow;p.SheetDerived=false;return p;
    }
    static object Odds(string choice,params (string,double)[] odds)=>new{choice,probabilities=odds.ToDictionary(x=>x.Item1,x=>x.Item2)};
    static string Answer(double yes,string? slot=null,double sure=.9,string other="",double? trade=null){
        var body=new Dictionary<string,object>{["decision"]=Odds(yes>.5?"EQUIP":"KEEP",("EQUIP",yes),("KEEP",1-yes))};
        if(slot!=null)body["slot"]=Odds(slot,(slot,sure),(other,1-sure));
        if(trade!=null)body["worth"]=Odds("TRADE",("TRADE",trade.Value),("SCRAP",1-trade.Value));
        return JsonSerializer.Serialize(body);
    }
    static LootReply Ask(Profile p,Item item,string answer,double? back=null,bool gold=false){
        var s=new State{UseApi=true,ProviderId="google",ReplyLanguage=Words.English?"en":"tr"};
        var r=new UniversalRequest(p,s,DecisionModel.Id,[item]);
        if(back!=null){r.Pairs=new();r.Reverse[0]=back.Value;}
        return r.Read(p,s,DecisionModel.Id,answer).Single();
    }
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        TwoSlots(check);Turned(check);Gems(check);Spirit(check);Classes(check);Upgrade(check);Explain(check);Losses(check);Rating(check);Gaps(check);
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
    // The swapped question has to describe the character that would really be left, see Trial/Sense.cs.
    static void Turned(Action<bool,string> check){
        string Input(string body)=>JsonDocument.Parse(body).RootElement.GetProperty("input").GetString()!;
        string Row(string text,string start)=>text.Split('\n').FirstOrDefault(l=>l.StartsWith(start,StringComparison.Ordinal))??"";
        Item Hammer(string kind,string name,string damage,int str)=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\nPhysical Damage: {damage}\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20\n--------\nRequires: Level 40, {str} Str\n--------\nItem Level: 60\n--------\n20% increased Physical Damage");
        var s=new State{UseApi=true,ProviderId="google"};
        var p=Hero(60,"Warrior",2);p.Record("Main I",Hammer("One Hand Maces","Old Club","50-80",40));p.Record("Off I",Make("Shields","+80 to maximum Life\n+35% to Fire Resistance","Old Wall",shown:"Armour: 400"));Seal(p);
        p.Totals["Fire res"]=76;p.Totals["ES"]=0;
        var great=Hammer("Two Hand Maces","Great Ram","68-108",50);string gear=JsonSerializer.Serialize(p);
        var turned=new UniversalRequest(p,s,DecisionModel.Id,[great]).Mirror(p,DecisionModel.Id,0,null)??new UniversalRequest(p,s,DecisionModel.Id,[great]).Mirror(p,DecisionModel.Id,0,Answer(.5,"Main_I",.9,"Off_I"));
        check(turned is {Slot:"Main I"} && JsonSerializer.Serialize(p)==gear,"the swapped question about a great weapon is about the main hand and leaves the character alone");
        string text=Input(turned!.Value.Body);
        check(!text.Contains("Equipped Off I") && !text.Contains("Off Hand unknown") && text.Contains("Off Hand empty") && !text.Contains("Old Wall (") && text.Contains("Fire Resistance 41%"),"with a great weapon the shield is off, and so is what it gave: "+text);
        check(!text.Contains("Delta (Off I") && !text.Contains("Fire Resistance -35") && Row(text,"Both hands:") is var both && both.Contains("brings back Old Wall in Off I") && both.Contains("Life +80") && both.Contains("Fire Resistance +35"),"the smaller weapon brings the shield back and does not cost it: "+Row(text,"Both hands:"));
        check(Row(text,"Largest single hit survived with both") is {Length:>0} hit && System.Text.RegularExpressions.Regex.Match(hit,@"Fire (\d+) -> (\d+)") is {Success:true} m && int.Parse(m.Groups[2].Value)>2*int.Parse(m.Groups[1].Value),"and with it the hit that is survived: "+Row(text,"Largest single hit"));
        check(!JsonDocument.Parse(turned.Value.Body).RootElement.GetProperty("questions").TryGetProperty("slot",out _) && DecisionModel.Share(p,p.At("Main I")!,"Main I",Answer(.8)) is >.79 and <.81,"no slot is asked where only one is meant, and the answer still counts");
        // A plain swap of one hand stays the question it was.
        var club=Hammer("One Hand Maces","New Club","60-90",40);
        check(Input(new UniversalRequest(p,s,DecisionModel.Id,[club]).Mirror(p,DecisionModel.Id,0,Answer(.5,"Main_I",.9,"Off_I"))!.Value.Body) is var plain && plain.Contains("Equipped Off I") && !plain.Contains("Both hands: New"),"another weapon of one hand leaves the shield where it is");
        // Spirit that recorded buffs need is no Spirit without a use, whichever item is asked about.
        Profile Buffed(int spirit,params string[] gems){var h=Hero(53);h.Record("Body",Make("Body Armours","+35 to Spirit\n+40 to maximum Life","Old Ward",shown:"Evasion Rating: 80"));Seal(h);h.Totals["Spirit"]=spirit;foreach(string g in gems)h.Skills.Add(new Gem(g,10));return h;}
        var next=Make("Body Armours","+85 to maximum Life","New Ward",shown:"Evasion Rating: 80");
        (string There,string Back) Lines(Profile h){var r=new UniversalRequest(h,s,DecisionModel.Id,[next]);return (Row(Input(r.Prompt),"Spirit Body"),Row(Input(r.Mirror(h,DecisionModel.Id,0,null)!.Value.Body),"Spirit Body"));}
        var tight=Lines(Buffed(95,"Herald of Ice","Wind Dancer","Ghost Dance"));var loose=Lines(Buffed(130,"Herald of Ice"));
        check(tight.There.Contains("at least one turns off") && tight.Back.Contains("(60 -> 95)") && tight.Back.Contains("They need this Spirit") && !tight.Back.Contains("gives no benefit"),"used Spirit is told as needed from both sides: "+tight);
        check(loose.There.Contains("enough for all of them") && loose.Back.Contains("Room for 1 more buff") && !loose.Back.Contains("They need"),"Spirit to spare is told as spare: "+loose);
        var guess=Buffed(95,"Herald of Ice","Wind Dancer","Ghost Dance");guess.Totals.Remove("Spirit");
        check(Lines(guess) is var open && !open.There.Contains("turns off") && !open.Back.Contains("They need"),"without a known total nothing is claimed");
    }
    // A ring that takes the Intelligence of a skill. The totals are carried over an earlier swap, as they are after every new item.
    static void Gems(Action<bool,string> check){
        var grip=Make("Rings","Adds 1 to 16 Lightning Damage to Attacks\n+12 to Intelligence\n+7 to all Attributes","Red Grip");
        var hold=Make("Rings","+29% to Lightning Resistance\n15.1 Life Regeneration per second","Storm Hold");
        Profile With(string need,int level,int sheet=53){
            var p=Hero(54);p.Record("Ring R",grip);p.Record("Ring L",Make("Rings","+30 to maximum Life","Grey Loop"));Seal(p);
            p.Totals["Int"]=90;p.SheetLevel=sheet;p.SheetDerived=true;p.Skills.Add(new Gem("Despair",level,false,need));return p;
        }
        LootReply Put(Profile p)=>Ask(p,hold,Answer(.9,"Ring_R",.9,"Ring_L"),back:.1);
        var old=Put(With("65 Int",10));
        check(old is {Verdict:"TAK",Slot:"Ring R",LocalGuard:null} && old.Reason.Contains("74 Intelligence") && old.Reason.Contains("71") && old.Reason.Contains("Despair"),"an old gem record warns about its next level: "+old.Verdict+" "+old.Reason);
        var fresh=With("65 Int",10);
        fresh.Observe(Gem.Read("Rarity: Gem\nDespair\n--------\nAoE, Chaos, Duration, Curse\nLevel: 11\n--------\nRequires: Level 41, 74 Int\n--------\nCurses the ground")!,true);
        check(fresh.CopiedGems.Count==0 && fresh.Skills.Single() is {Level:11,Requirements:"74 Int"},"a copy of a leveled skill updates the record by itself");
        var stop=Put(fresh);
        check(stop.LocalGuard?.Contains("Despair needs 74 Intelligence")==true && stop.Verdict!="TAK" || stop is {Verdict:"TAK",Slot:"Ring L"},"a ring that switches off a skill is not put on there: "+stop.Verdict+" "+stop.Slot+" "+stop.LocalGuard+" "+stop.Reason);
        Console.WriteLine("GEM "+stop.Verdict+" "+stop.Slot+" | "+stop.LocalGuard+" | "+stop.Reason);
        check(SlotChoice.Obstacle(fresh,hold,"Ring R").Contains("Despair") && SlotChoice.Obstacle(fresh,hold,"Ring L")=="","totals carried over a swap count for skills");
        var now=With("65 Int",10);now.GemSeen["Despair"]=54;
        check(Put(now) is {Verdict:"TAK",Slot:"Ring R",Reason:""},"a gem that was just confirmed needs no hint");
        check(SlotChoice.Obstacle(With("74 Int",11,40),hold,"Ring R")=="","a sheet from many levels ago proves nothing");
        check(Put(With("92 Int",13)).LocalGuard==null,"a skill that does not work today is not broken by the ring");
        var bag=With("65 Int",10);bag.Observe(new Gem("Despair",11,false,"74 Int"));
        check(bag.Skills.Single().Level==10 && bag.CopiedGems.Count==1,"a gem from a trade listing still waits for the player");
        bag.Observe(new Gem("Despair",7,false,"47 Int"),true);
        check(bag.Skills.Single().Level==10 && bag.CopiedGems.Single().Level==7 && Gem.Offered("Rarity: Gem\nDespair\n--------\nNote: ~price 1 exalted"),"a lower copy never replaces the record");
        // The rule against gems that were really copied. Shown levels can be one higher because of the gear.
        check(GemGrowth.Next(new("a",10,false,"65 Int"),"Int",54).SequenceEqual([74,82,92]) && GemGrowth.Next(new("b",12,false,"41 Dex, 41 Int"),"Int",50).SequenceEqual([46]) &&
            GemGrowth.Next(new("c",10,false,"37 Str, 37 Dex"),"Dex",41).SequenceEqual([41]) && !GemGrowth.Next(new("d",10,false,"64 Int"),"Int",54).Any(),"requirements of the next levels follow the game");
    }
    static void TwoSlots(Action<bool,string> check){
        // The weaker ring carries the Dexterity that the gloves need, so it cannot leave. The other ring can.
        var loop=Make("Rings","+9% to all Elemental Resistances\n+32 to maximum Life","Grey Loop");
        var grip=Make("Rings","Adds 1 to 16 Lightning Damage to Attacks\n+12 to Intelligence\n+7 to all Attributes","Red Grip");
        var vise=Make("Gloves","+20 to maximum Life","Old Vise",shown:"Evasion Rating: 40",needs:"Level 40, 55 Dex");
        var find=Make("Rings","Adds 5 to 11 Cold Damage to Attacks\n+42% to Lightning Resistance\n+30% to Fire Resistance\n+60 to maximum Life","Storm Grip");
        Profile With(Item left,Item right,int dex){var p=Hero(47);p.Record("Ring L",left);p.Record("Ring R",right);p.Record("Gloves",vise);return Seal(p,dex);}
        var hero=With(loop,grip,58);
        check(SlotChoice.Obstacle(hero,find,"Ring R").Contains("Old Vise") && SlotChoice.Obstacle(hero,find,"Ring R").Contains("51 would be left") && SlotChoice.Obstacle(hero,find,"Ring R").Contains("once your Dexterity is 62, it is 58 now") && SlotChoice.Obstacle(hero,find,"Ring L")=="","the guard names the item that would stop working and the value that settles it: "+SlotChoice.Obstacle(hero,find,"Ring R"));
        var moved=Ask(hero,find,Answer(.9,"Ring_R",.9,"Ring_L"),back:.2);
        // The value it names is the one from which the swap really works, and an older record says its age.
        check(SlotChoice.Obstacle(With(loop,grip,62),find,"Ring R")=="" && SlotChoice.Obstacle(With(loop,grip,61),find,"Ring R")!="","one point below the named value still stops it, the value itself does not");
        var older=With(loop,grip,58);older.SheetLevel=older.Level-2;
        check(SlotChoice.Obstacle(older,find,"Ring R").Contains($"it was 58 at Level {older.SheetLevel}"),"an older record says at which level it was entered: "+SlotChoice.Obstacle(older,find,"Ring R"));
        check(moved is {Verdict:"TAK",Slot:"Ring L",LocalGuard:null} && moved.Reason.Contains("Ring L") && moved.Reason.Contains("Old Vise") && !moved.Reason.Contains("Equip it once"),"a blocked ring slot gives way to the free one and the card says why: "+moved.Reason);
        check(Ask(hero,find,Answer(.9,"Ring_R",.9,"Ring_L"),back:.8) is {Verdict:"KORU",Slot:"Ring L"},"the swapped question decides about the other ring");
        var turned=With(grip,loop,58);
        check(Ask(turned,find,Answer(.9,"Ring_L",.9,"Ring_R"),back:.2) is {Verdict:"TAK",Slot:"Ring R"},"the same rings on the other fingers give the same answer");
        check(Ask(With(loop,grip,120),find,Answer(.9,"Ring_R",.9,"Ring_L"),back:.2) is {Verdict:"TAK",Slot:"Ring R",Reason:""},"with enough Dexterity the weaker ring is replaced as the model said");
        check(Ask(hero,find,Answer(.1,"Ring_R",.9,"Ring_L")) is {Verdict:"KORU",Slot:"Ring R",LocalGuard:null},"a ring that clearly loses is not tried again");
        var both=With(Make("Rings","+12 to Dexterity","Blue Loop"),grip,58);
        var stuck=Ask(both,find,Answer(.9,"Ring_R",.9,"Ring_L"));
        check(stuck.Verdict=="KORU" && stuck.LocalGuard!=null && stuck.LocalGuard.Contains("Ring L does not work either"),"when both rings are needed the card says so: "+stuck.LocalGuard);
        // Nobody confirmed the other slot. The recorded numbers must already show a gain.
        check(Ask(hero,find,Answer(.9,"Ring_R",.9,"Ring_L")).Verdict==(SlotChoice.Holds(hero,find,"Ring L")?"TAK":"KORU"),"without the swapped question the recorded numbers decide");
        var close=Ask(With(loop,Make("Rings","+3 to maximum Life","Dull Ring"),120),find,Answer(.9,"Ring_L",.51,"Ring_R"),back:.2);
        check(close.Slot=="Ring R","a model that hesitates between two free slots follows the recorded numbers");
        // A weapon replaces a weapon, never the shield next to it.
        string dagger(string name,int hit)=>$"Item Class: Daggers\nRarity: Rare\n{name}\nTest Knife\n--------\nPhysical Damage: {hit}-{hit*2}\nAttacks per Second: 1.50\n--------\nItem Level: 60\n--------\n+{hit} to Accuracy Rating";
        var duelist=Hero(47,"Shadow");duelist.Record("Main I",Reader.Parse(dagger("Old Fang",20)));duelist.Record("Off I",Make("Shields","+60 to maximum Life","Old Wall",shown:"Armour: 90"));Seal(duelist);
        var fang=Reader.Parse(dagger("New Fang",60));
        if(Slots.For(fang.Kind).Count(x=>Slots.Set(x)=="I")>1)
            check(Ask(duelist,fang,Answer(.9,"Off_I",.8,"Main_I"),back:.1) is {Verdict:"TAK",Slot:"Main I"},"a dagger is compared with the dagger, not with the shield");
    }
    static Gem Skill(string name)=>new(name,5);
    static void Spirit(Action<bool,string> check){
        var worn=Make("Body Armours","+39 to maximum Life","Old Ward",shown:"Armour: 80");
        var dawn=Make("Body Armours","56% increased Armour and Energy Shield\n+100 to Spirit\n+14% to all Elemental Resistances\nGain no inherent bonus from Intelligence","Grey Dawn","Unique","Armour: 39\nEnergy Shield: 25");
        var p=Hero(47);p.Record("Body",worn);Seal(p);
        check(dawn["Spirit"]==100,"Spirit on armour is read");
        var card=Ask(p,dawn,Answer(.1));
        check(card.Gains.StartsWith("100 Spirit",StringComparison.Ordinal),"the largest gain is named first: "+card.Gains);
        string sent=new UniversalRequest(p,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[dawn]).Prompt;
        check(sent.Contains("Spirit Body: \\u002B100 (60 -\\u003E 160)") && sent.Contains("Room for 3 more buffs at 30"),"the decision model is told what the Spirit is good for");
        check(SpiritSense.Note(p,dawn,"Body")=="+100 Spirit only helps if you add a buff: 3 at 30, or one at 100.","the card says what fits: "+SpiritSense.Note(p,dawn,"Body"));
        p.CopiedGems.Add(Skill("Wind Dancer"));
        check(SpiritSense.Note(p,dawn,"Body")=="+100 Spirit makes room for Wind Dancer (30 Spirit).","a gem the player already owns is named");
        var back=Hero(47);back.Record("Body",dawn);Seal(back);back.Skills.Add(Skill("Herald of Ice"));
        check(SpiritSense.Note(back,worn,"Body")=="You lose 100 Spirit. Herald of Ice reserves 30.","losing Spirit names the buff that depends on it: "+SpiritSense.Note(back,worn,"Body"));
        check(SpiritSense.Note(p,Make("Body Armours","+12 to Spirit",shown:"Armour: 9"),"Body")=="" && SpiritSense.Note(p,dawn,"Helmet")=="" && SpiritSense.Cost("Fireball")==0,"small changes, empty slots and other gems stay silent");
        check(sent.Contains("only if further buff gems are added"),"the decision model is told that spare Spirit does nothing by itself");
        // The price of the unique has no number of its own. It ends two Mana for every Intelligence.
        var mind=Hero(47);mind.Record("Body",worn);Seal(mind);mind.Totals["Int"]=90;mind.Totals["Fire res"]=40;mind.Skills.Clear();
        string Told(Profile x,Item item)=>new UniversalRequest(x,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[item]).Prompt;
        check(Ask(mind,dawn,Answer(.1)).Losses.StartsWith("180 Mana",StringComparison.Ordinal) && Told(mind,dawn).Contains("so Mana -180"),"the Mana that Intelligence no longer gives is a loss: "+Ask(mind,dawn,Answer(.1)).Losses);
        var clad=Hero(47);clad.Record("Body",worn);Seal(clad);clad.Totals["Int"]=90;clad.Totals["Fire res"]=40;clad.Record("Body",dawn,true);
        check(clad.Totals.GetValueOrDefault("Int")==90 && clad.Totals.GetValueOrDefault("Fire res")==54,"the line does not make the totals unknown");
        check(Inherent.Changes(clad,worn,"Body").Single() is ("Mana","Intelligence",180) && !Inherent.Changes(clad,dawn,"Body").Any(),"taking it off brings the Mana back");
        mind.Totals.Remove("Int");check(!Inherent.Changes(mind,dawn,"Body").Any(),"without a known Intelligence no number is made up");
        check(!SpiritSense.Context(p,dawn,"Body").Contains("Hero"),"the Spirit line names no character");
        // Four recorded buffs need 180. A character with 95 Spirit cannot have all of them active, so nobody says that they hold 180.
        var many=Hero(53);many.Record("Body",Make("Body Armours","+35 to Spirit","Old Ward",shown:"Armour: 80"));Seal(many);
        foreach(string gem in new[]{"Herald of Ice","Wind Dancer","Ghost Dance","Grim Bargain","War Banner"})many.Skills.Add(Skill(gem));
        int reserved=SpiritSense.Reserved(many);
        many.Totals.Remove("Spirit");
        check(reserved>135 && SpiritSense.Note(many,worn,"Body")=="You lose 35 Spirit. An active buff may turn off.","more buffs than the character can hold are not all active: "+reserved+" "+SpiritSense.Note(many,worn,"Body"));
        check(SpiritSense.Context(many,worn,"Body") is var told && told.Contains("not all of them can be active") && !told.Contains("reserve at least"),"the model is not told either that they all hold Spirit: "+SpiritSense.Context(many,worn,"Body"));
        many.Totals["Spirit"]=95;
        check(SpiritSense.Note(many,worn,"Body")=="You lose 35 Spirit and keep 60. An active buff may turn off.","a known total says what is left: "+SpiritSense.Note(many,worn,"Body"));
        many.Skills.RemoveRange(1,many.Skills.Count-1);
        check(SpiritSense.Note(many,worn,"Body")=="You lose 35 Spirit and keep 60. Herald of Ice reserves 30.","one buff that fits is still named: "+SpiritSense.Note(many,worn,"Body"));
    }
    static void Classes(Action<bool,string> check){
        foreach(string name in new[]{"Warrior","Ranger","Huntress","Witch","Sorceress","Mercenary","Duelist","Monk","Shadow","Druid"})
            check(ClassGear.Of(new Profile{Class=name,Ascendancy=""}) is {Attributes.Length:1 or 2},"class is known: "+name);
        check(ClassGear.Of(new Profile{Class="?",Ascendancy="Deadeye"})?.Class=="Ranger" && ClassGear.Of(new Profile{Class="?",Ascendancy=""})==null,"an ascendancy names its class, an unknown one adds nothing");
        var s=new State{UseApi=true,ProviderId="google"};
        string Sent(string cls){var p=Hero(47,cls,3);p.Record("Boots",Make("Boots","+10 to maximum Life","Old Boots",shown:"Evasion Rating: 30"));Seal(p);return new UniversalRequest(p,s,DecisionModel.Id,[Make("Boots","+20 to maximum Life",shown:"Evasion Rating: 30")]).Prompt;}
        check(Sent("Sorceress").Contains("Intelligence class") && Sent("Ranger").Contains("Dexterity class") && Sent("Ranger").Contains("Usual weapon: Bow"),"the model is told what the class wears");
        double Fit(string cls,string shown){var p=Hero(47,cls,2);Seal(p);return BuildFit.Rate(p,Make("Boots","+10 to maximum Life",shown:shown),"Boots").Score;}
        check(Fit("Ranger","Evasion Rating: 90")>Fit("Warrior","Evasion Rating: 90") && Fit("Warrior","Armour: 90")>Fit("Ranger","Armour: 90"),"a class values the defence of its own attributes more");
    }
    static void Upgrade(Action<bool,string> check){
        // Boots: a good worn pair, and a find with two modifiers that a level 47 character can hardly beat, but nothing else.
        var worn=Make("Boots","30% increased Movement Speed\n+80 to maximum Life\n+30% to Fire Resistance\n+28% to Cold Resistance","Swift Trail",shown:"Evasion Rating: 120");
        var p=Hero(47,"Ranger",1);p.Record("Boots",worn);Seal(p);
        var find=Make("Boots","25% increased Movement Speed\n+31% to Lightning Resistance\n+6 to Strength","Raw Trail",shown:"Evasion Rating: 90");
        var names=ModTiers.Of(find).Select(t=>t.Name+" "+t.Tier+"/"+t.Of+" place "+t.Place(47));
        var card=Ask(p,find,Answer(.25,trade:.9));
        check(card is {Verdict:"KORU",Out:{Upgrade:true,Trade:false,Title:"Upgradable"}} && card.Out.Note.Contains("Exalted Orb"),"two modifiers this build wants and free places make an item upgradable, not a price check: "+card.Out+" "+string.Join(", ",names)+" gap "+Compare.All(p,find)[0].Gap);
        check(Ask(p,find,Answer(.9)).Out==null,"an item to wear is not something to improve first");
        var caster=Hero(47,"Sorceress",3);caster.Record("Main I",Make("Wands","60% increased Spell Damage\n+40 to maximum Mana","Old Wand"));Seal(caster);
        var bolt=Make("Rings","Adds 5 to 11 Cold Damage to Attacks\n12% increased Attack Speed","Raw Loop");caster.Record("Ring L",Make("Rings","+60 to maximum Life","Good Loop"));Seal(caster);
        check(UpgradePath.For(caster,bolt,"Ring L")==null,"modifiers of another build do not count");
        check(UpgradePath.For(p,Reader.Parse(find.Raw+"\nCorrupted"),"Boots")==null,"a corrupted item cannot be improved");
        check(UpgradePath.For(p,Reader.Parse(find.Raw.Replace("Item Level: 60","Requires: Level 60\n--------\nItem Level: 60")),"Boots")==null,"an item for a much later level is not suggested");
        var near=Hero(47,"Ranger",1);near.Record("Boots",worn);Seal(near);near.Totals["Str"]=20;
        Item Heavy(int need)=>Reader.Parse(find.Raw.Replace("Item Level: 60",$"Requires: Level 40, {need} Str\n--------\nItem Level: 60"));
        check(UpgradePath.For(near,Heavy(90),"Boots")==null && UpgradePath.For(near,Heavy(25),"Boots")!=null,"no currency for an item the character is far from being able to wear");
        // A dagger that stays far behind in damage is not worth a single Whetstone, however good its other lines are.
        Item Knife(string name,int low,int high,int quality=0)=>Reader.Parse($"Item Class: Daggers\nRarity: Rare\n{name}\nMail Breaker\n--------\nQuality: +{quality}%\nPhysical Damage: {low}-{high}\nCritical Hit Chance: 15.00%\nAttacks per Second: 2.00\n--------\nSockets: S\n--------\nItem Level: 50\n--------\n"+
            "54% increased Elemental Damage with Attacks\nLeeches 5.47% of Physical Damage as Mana\n+26% to Critical Damage Bonus\n19% increased Attack Speed\n+90 to Accuracy Rating\n26% increased Stun Buildup");
        check(Math.Abs(UpgradePath.Best(Knife("Low",40,60))-120)<.01 && Math.Abs(UpgradePath.Best(Knife("Full",40,60,20))-100)<.01,"Quality that is still missing counts, Quality that is there does not");
        var rogue=Hero(53,"Monk",0);rogue.Record("Main I",Knife("Worn Edge",60,100,20));Seal(rogue);
        var slow=Knife("Slow Gutter",35,65);var fair=Knife("Fair Gutter",52,90);
        check(UpgradePath.For(rogue,slow,"Main I")==null,"a weapon that can never catch up is not to be improved");
        check(UpgradePath.For(rogue,fair,"Main I") is {Upgrade:true} && Compare.All(rogue,slow)[0].Gap>-14,"one that is close still is, and only the damage makes the difference");
        // Currency only goes into what the hands of this build hold.
        string good="+29 to maximum Life\n+22% to Cold Resistance\n+27% to Fire Resistance";
        // The invented builds of DecisionFuzz check the same rule for all the others.
        void Hands(string cls,int asc,string slot,Item held,Item other,Item same,string what){
            var h=Hero(53,cls,asc);h.Record(slot,held);Seal(h);
            check(UpgradePath.For(h,other,slot)==null && UpgradePath.For(h,same,slot) is {Upgrade:true},$"no currency for {what}, the same kind stays possible");
        }
        var buckler=Make("Bucklers",good,"Fair Guard",shown:"Evasion Rating: 105");
        Hands("Monk",0,"Off I",Knife("Second Edge",45,75),buckler,Knife("Third Edge",44,74),"a buckler in the place of a dagger");
        Hands("Sorceress",3,"Off I",Make("Foci",good,"Old Focus",shown:"Energy Shield: 40"),Make("Shields",good,"Blue Wall",shown:"Armour: 105"),Make("Foci",good,"Next Focus",shown:"Energy Shield: 38"),"a shield in the place of a focus");
        check(Ask(p,find,Answer(.05,trade:.1)).Out is {Upgrade:false},"an item that was clearly turned down is not to be improved");
        check(UpgradePath.For(p,Make("Boots","+6 to Strength\n+5 to maximum Life",shown:"Evasion Rating: 90"),"Boots")==null,"weak modifiers are not worth a currency");
        check(UpgradePath.Steps(Make("Boots","+6 to Strength","Magic Trail","Magic","Evasion Rating: 90"))[0]=="Orb of Augmentation" &&
            UpgradePath.Steps(Make("Boots","+6 to Strength\n+5 to maximum Life","Magic Trail","Magic","Evasion Rating: 90"))[0]=="Regal Orb","a magic item is filled first and then becomes rare");
        check(UpgradePath.Open(Make("Rings","+1 to Strength\n+2 to Dexterity\n+3 to Intelligence\n+4 to maximum Life\n+5 to maximum Mana\n+6% to Fire Resistance"))==0,"a full rare has no free place");
        check(!UpgradePath.Steps(Make("Rings","+6 to Strength")).Any(x=>x is "Artificer's Orb" or "Armourer's Scrap" or "Blacksmith's Whetstone"),"rings take neither sockets nor scraps");
        var again=JsonSerializer.Deserialize<LootReply>(JsonSerializer.Serialize(card))!;
        check(again.Out is {Upgrade:true,Title:"Upgradable"} && again.Out.Note==card.Out!.Note,"the upgrade line survives saving");
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        check(again.Out!.Title=="Geliştirilebilir" && again.Out.Note.StartsWith("Şimdilik takma.",StringComparison.Ordinal),"the upgrade line follows the language: "+again.Out.Note);
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
    }
    // What a player loses by a swap is named in the order it counts for this character.
    static void Losses(Action<bool,string> check){
        Item Hand(string name)=>Reader.Parse($"Item Class: Daggers\nRarity: Rare\n{name}\n--------\nPhysical Damage: 60-100\nCritical Hit Chance: 15.00%\nAttacks per Second: 2.10\n--------\nItem Level: 50");
        var p=Hero(53);p.Record("Main "+p.Set,Hand("Old Edge"));
        p.Record("Gloves",Make("Gloves","Adds 7 to 12 Cold damage to Attacks\n+18% to Fire Resistance\n22% increased Critical Hit Chance","Old Grip",shown:"Evasion Rating: 131"));Seal(p);
        p.Totals["Fire res"]=66;p.Totals["Cold res"]=18;p.Totals["Lightning res"]=44;p.Totals["Life"]=1060;p.Totals["ES"]=0;
        var next=Make("Gloves","10% increased Attack Speed\nGain 8 Life per enemy killed\nGain 2 Life per Enemy Hit with Attacks","New Talons",shown:"Armour: 164");
        var worn=p.At("Gloves")!;
        var (gains,losses)=ItemFacts.Sides(next,worn,null,p,"Gloves");
        check(losses.StartsWith("22% Critical Hit Chance, 9.5 Added Cold Damage, 18% Fire Resistance",StringComparison.Ordinal) && losses.EndsWith("131 Evasion",StringComparison.Ordinal),"a dagger that crits loses its damage first, the best covered element later: "+losses);
        check(gains.StartsWith("10% Attack Speed",StringComparison.Ordinal) && !gains.StartsWith("10% Attack Speed, 164",StringComparison.Ordinal),"Armour that only replaces Evasion is no headline: "+gains);
        var card=new LootReply("New Talons","KORU","","10% Attack Speed, 164 Armour, 8 Life per Enemy killed, 2 Life per Enemy hit","18% Fire Resistance, 22% Critical Hit Chance, 131 Evasion, 9.5 Added Cold Damage"){Slot="Gloves",Certainty=.8,Candidate=1};
        var again=ItemFacts.Reorder(p,next,card);
        check(again.Gains==gains && again.Losses==losses && ItemFacts.Reorder(p,next,card with{Losses="5 Life"}).Losses=="5 Life","a kept answer gets the new order and never other content");
        string ask=DecisionModel.ExplainPrompt(p,next,again,"tr");
        check(ask.Contains("Critical Hit Chance first, then Added Cold Damage") && ask.Contains("Armour and Evasion replace each other") && ask.Contains("Do not call the loss of Fire Resistance the main danger") && !ask.Contains("Open with the equipped item"),"the explanation is asked for what decides");
        p.Totals["Fire res"]=20;check(ItemFacts.Sides(next,worn,null,p,"Gloves").Losses.StartsWith("18% Fire Resistance",StringComparison.Ordinal),"a Resistance that is low comes first");
        p.Totals["Fire res"]=110;check(!ItemFacts.Sides(next,worn,null,p,"Gloves").Losses.Contains("Damage, 18% Fire"),"what lies above the cap is no loss worth a headline");
        var (much,_)=ItemFacts.Sides(Make("Body Armours","42% reduced Ignite Duration on you\n+46 to maximum Life"),Make("Body Armours","+1 to Strength"),null,p,"Body");
        check(much.StartsWith("46 Life",StringComparison.Ordinal),"a shorter Ignite never stands before Life: "+much);
        string Json(string text)=>JsonSerializer.Serialize(new{text});
        check(DecisionModel.ReadExplanation(Json("Critical Hit Chance kaybı vuruşlarını zayıflatır. Critical Hit Chance azalıyor. Attack Speed bunu karşılamıyor."))=="Critical Hit Chance kaybı vuruşlarını zayıflatır. Attack Speed bunu karşılamıyor.","the same loss is not told twice");
        check(DecisionModel.ReadExplanation(Json("Critical Hit Chance geliyor ama Attack Speed gidiyor. Attack Speed kaybı burada ağır basıyor. Attack Speed azalıyor."))=="Critical Hit Chance geliyor ama Attack Speed gidiyor. Attack Speed kaybı burada ağır basıyor.","the sentence that weighs what was only listed stays, once");
        check(DecisionModel.ReadExplanation(Json("Attack Speed kaybı vuruşlarını yavaşlatır. Bu yüzden karar değişmiyor."))=="Attack Speed kaybı vuruşlarını yavaşlatır." && DecisionModel.ReadExplanation(Json("The missing Attack Speed slows you down. New Talons is turned down because of that."))=="The missing Attack Speed slows you down.","a sentence about the decision itself goes");
        check(DecisionModel.ReadExplanation(Json("Your Resistances are capped, so giving up some Life is fine. A little Mana does not make up for that."))=="Your Resistances are capped, so giving up some Life is fine.","the example of the request is not told as an answer");
        check(ask.Contains("A sentence that only repeats that is useless") && !ask.Contains("moment in a fight") && !ask.Contains("Bu yüzük Mana kazandırıyor"),"the request asks for the reason and no longer shows a list as its example");
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
    }
    static void Explain(Action<bool,string> check){
        var p=Hero(47);p.Record("Boots",Make("Boots","+40 to maximum Life\n+20% to Fire Resistance","Old Trail",shown:"Evasion Rating: 30"));Seal(p);
        var asked=new HashSet<string>();
        for(int i=0;i<24;i++){
            var item=Make("Boots",$"+{50+i} to maximum Life\n+{5+i}% to Cold Resistance","Trail "+(char)('A'+i),shown:"Evasion Rating: 30");
            string ask=DecisionModel.ExplainPrompt(p,item,Ask(p,item,Answer(.9)),"tr");
            asked.Add(ask.Split('\n').First(l=>l.StartsWith("Open with",StringComparison.Ordinal)).Split(" Talk about")[0]);
            if(i==0)check(ask==DecisionModel.ExplainPrompt(p,item,Ask(p,item,Answer(.9)),"tr") && ask.Contains("Never write a list of modifiers") && !ask.Contains("önemli modifier'ları söyle"),"the same item asks the same thing and no request demands a list");
        }
        check(asked.Count>=4,$"different items are opened in different ways ({asked.Count})");
        string Json(string text)=>JsonSerializer.Serialize(new{text});
        check(DecisionModel.ReadExplanation(Json("Life kaybı seni zor durumda bırakır. Bu build için en önemli modifier'lar Energy Shield, Evasion ve Chaos Damage."))=="Life kaybı seni zor durumda bırakır.","the stock sentence about important modifiers is dropped");
        check(DecisionModel.ReadExplanation(Json("You would lose the speed that keeps you alive. The most important modifiers are Life and Evasion."))=="You would lose the speed that keeps you alive.","the stock sentence is dropped in English");
        // An explanation stays with the two items. Nobody asks a dagger for Energy Shield.
        Item Blade(string name,string mods)=>Reader.Parse($"Item Class: Daggers\nRarity: Rare\n{name}\n--------\nPhysical Damage: 40-60\nCritical Hit Chance: 15.00%\nAttacks per Second: 2.00\n--------\nItem Level: 50\n--------\n{mods}");
        Item[] blades=[Blade("New Edge","5% increased Attack Speed\n+10 to Intelligence"),Blade("Old Edge","26% increased Stun Buildup")];
        string Told(string text)=>DecisionModel.ReadExplanation(Json(text),null,blades);
        check(Told("Bu karakterin şu an en çok Energy Shield ve Chaos Damage ihtiyacı var ancak bu hançer bunları sağlamıyor. Attack Speed vuruşlarını hızlandırıyor.")=="Attack Speed vuruşlarını hızlandırıyor.","a stat that is on neither item is not talked about");
        check(Told("Critical Hit Chance aynı kalıyor. Mana biraz artıyor. Stun Buildup azalıyor.")=="Critical Hit Chance aynı kalıyor. Mana biraz artıyor. Stun Buildup azalıyor.","what the items do have stays, Mana through Intelligence too");
        check(Told("Bu karşılaştırma oldukça manalı.")!="" && Told("Fire Resistance eksik.")=="","a Turkish word is no stat, and an answer about nothing else is not shown");
        check(DecisionModel.ReadExplanation(Json("Fire Resistance eksik."))!="","without the items nothing is held back");
        // Both amulets give the same Lightning Resistance, one of them in a line about all three.
        Item[] charms=[Make("Amulets","+7% to all Elemental Resistances\n+32 to Dexterity","New Charm"),Make("Amulets","+7% to Lightning Resistance\n+30% to Fire Resistance","Old Charm")];
        string Weighed(string text,string? guard=null)=>DecisionModel.ReadExplanation(Json(text),guard,charms);
        check(Weighed("Your Lightning Resistance declines. The loss of Fire Resistance hurts more than Dexterity helps.")=="The loss of Fire Resistance hurts more than Dexterity helps.","a stat that both items give in the same amount is not called a loss");
        check(Weighed("Cold Resistance goes up.")=="Cold Resistance goes up.","a stat that changes may be named");
        check(Weighed("You keep your Fire Resistance. The Dexterity uniquely defines this upgrade.")=="You keep your Fire Resistance.","a sentence that only sounds like something goes");
        var neck=Hero(47);neck.Record("Amulet",charms[1]);Seal(neck);
        check(DecisionModel.ExplainPrompt(neck,charms[0],Ask(neck,charms[0],Answer(.1)),"en").Contains("Both items give the same Lightning Resistance. Do not mention it."),"the model is told what does not change");
        const string guard="Red Grip çıkınca 51 Dexterity kalıyor. Old Vise için 55 gerekiyor.";
        check(DecisionModel.ReadExplanation(Json("Red Grip çıkınca Dexterity yetersiz kalıyor. Lightning Resistance açığını kapatabilirdi."),guard)=="Lightning Resistance açığını kapatabilirdi.","the obstacle on the card is not told twice");
    }
    static void Rating(Action<bool,string> check){
        var p=Hero(47,"Ranger",1);Seal(p);
        Assessment Grade(Item i,string slot)=>FitScale.Grade(p,i,slot);
        var great=Grade(Make("Rings","Adds 1 to 40 Lightning Damage to Attacks\n+90 to maximum Life\n+35% to Fire Resistance\n+35% to Cold Resistance\n+35% to Lightning Resistance"),"Ring L");
        var fair=Grade(Make("Rings","+45 to maximum Life\n+20% to Fire Resistance"),"Ring L");
        var poor=Grade(Make("Rings","+6 to Strength"),"Ring L");
        Console.WriteLine($"rank great {great.Rank} fair {fair.Rank} poor {poor.Rank}");
        check(great is {Grade:"Strong",Partial:false} && great.Rank>fair.Rank && fair.Rank>poor.Rank && poor.Grade=="Weak","the rating orders items and names them");
        check(new[]{great,fair,poor}.All(f=>f.Rank is >=0 and <=100 && f.Rank==Math.Round(f.Rank)),"the rating is a whole number out of 100");
        var unread=Grade(Make("Rings","+45 to maximum Life\n+20% to Fire Resistance\nGrants the unreadable favour of a test"),"Ring L");
        check(unread.Grade==fair.Grade && unread is {Partial:true,Uncounted:1} && unread.Rank==fair.Rank,"an uncounted modifier is reported on its own and no longer hides the grade");
        check(Grade(Make("Rings","+45 to maximum Life",rarity:"Unique"),"Ring L") is {Special:true,Partial:true},"a unique says that its effects are not counted");
        // The same ring is worth less to a character that can find better ones.
        double At(int level){var h=Hero(level,"Ranger",1);Seal(h);return FitScale.Grade(h,Make("Rings","+45 to maximum Life\n+20% to Fire Resistance"),"Ring L").Rank;}
        check(At(20)>At(80),$"the scale grows with the character ({At(20)} at 20, {At(80)} at 80)");
        foreach(int plan in Enumerable.Range(0,Profile.Plans.Length))foreach(var (kind,slot) in new[]{("Helmets","Helmet"),("Body Armours","Body"),("Gloves","Gloves"),("Boots","Boots"),("Belts","Belt"),("Amulets","Amulet"),("Rings","Ring L")}){
            var h=Hero(60,"Monk",plan);Seal(h);
            double ideal=FitScale.Ideal(h,Make(kind,"+45 to maximum Life",shown:kind is "Belts" or "Amulets" or "Rings"?"":"Evasion Rating: 200"),slot);
            check(ideal>30,$"a very good item is known for {kind} of plan {plan}: {ideal:0}");
        }
    }
    static void Gaps(Action<bool,string> check){
        string Bow(string name,int low,int level)=>$"Item Class: Bows\nRarity: Rare\n{name}\nTest Bow\n--------\nPhysical Damage: {low}-{low*2}\nAttacks per Second: 1.20\n--------\nRequires: Level {level}\n--------\nItem Level: 60\n--------\n+{low} to Accuracy Rating";
        VendorSearch Find(Profile p)=>VendorSearch.For(p,BuildHealth.Analyze(p))!;
        Profile Dressed(string cls,int plan,Item weapon,string ring){
            var p=Hero(60,cls,plan);p.Record("Main I",weapon);
            foreach(string s in new[]{"Ring L","Ring R"})p.Record(s,Make("Rings",ring+(s=="Ring L"?"":"\n+1 to Strength"),"Loop "+s[^1]));
            p.Record("Gloves",Make("Gloves","+60 to maximum Life",shown:"Evasion Rating: 90"));
            p.Record("Boots",Make("Boots","30% increased Movement Speed\n+60 to maximum Life",shown:"Evasion Rating: 90"));
            Seal(p);foreach(string k in Item.Res)p.Totals[k]=75;return p;
        }
        var archer=Dressed("Ranger",1,Reader.Parse(Bow("Old Bow",20,20)),"+30 to maximum Life");
        var plain=Find(archer);
        check(plain.Text.Contains("bow",StringComparison.OrdinalIgnoreCase) && plain.Text.Contains("to attacks"),"an outdated bow and rings without damage are what the search looks for: "+plain.Text);
        var mage=Dressed("Sorceress",3,Make("Wands","+40 to maximum Mana","Dull Wand"),"+30 to maximum Life");
        var spells=Find(mage);
        check(spells.Text.Contains("spell d") && !spells.Text.Contains("to attacks"),"a caster whose wand adds nothing looks for Spell Damage: "+spells.Text);
        check(BuildHealth.Analyze(mage).Findings.Any(f=>f.Slot=="Main I" && f.Summary.Contains("Dull Wand")),"the build page names the wand that adds nothing");
        archer.Totals["Fire res"]=20;
        check(Find(archer).Text.Contains("fire",StringComparison.OrdinalIgnoreCase),"a large Resistance gap is still found next to missing damage: "+Find(archer).Text);
        foreach(var p in new[]{archer,mage})check(Find(p).Text.Length<=50,"the search fits the box");
    }
}
