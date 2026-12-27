using System.Text.Json;
using System.Text.RegularExpressions;
using Lens;
// One answer in every place. Found by an independent audit of 1.23.0: a closed slot, a waived requirement and a changed character
// were known in one part of the application and not in another.
static class IntegrityTests {
    const string Weapon="Physical Damage: 80-140\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.30";
    static Item Make(string kind,string mods,string shown="",string name="Next",string rarity="Rare",string needs="")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}{(needs==""?"":"Requires: "+needs+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(params string[] skills){
        var p=new Profile{Name="Hero",Class="Ranger",Plan=Profile.Plans[1],Level=70,SheetLevel=70,SheetAt=DateTimeOffset.UtcNow};
        void Put(string slot,string kind,string mods,string shown="")=>p.Record(slot,Make(kind,mods,shown,"Worn "+slot));
        Put("Main I","Bows","+10 to maximum Mana","Physical Damage: 50-90\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20");
        Put("Helmet","Helmets","+20 to maximum Life","Evasion Rating: 300");Put("Body","Body Armours","+90 to maximum Life\n+20% to Fire Resistance","Evasion Rating: 900");
        Put("Gloves","Gloves","+30 to maximum Life","Evasion Rating: 200");Put("Boots","Boots","20% increased Movement Speed","Evasion Rating: 200");Put("Belt","Belts","+40 to maximum Life");
        Put("Amulet","Amulets","+30 to Spirit");Put("Ring L","Rings","+30% to Cold Resistance\n+15 to Dexterity");Put("Ring R","Rings","+25% to Lightning Resistance\n+50 to maximum Life");
        foreach(string k in Item.Res[..3])p.Totals[k]=75;
        p.Totals["Chaos res"]=10;p.Totals["Str"]=60;p.Totals["Dex"]=200;p.Totals["Int"]=100;p.Totals["Life"]=1500;p.Totals["ES"]=0;p.Totals["Mana"]=500;p.Totals["Spirit"]=130;p.Totals["Evasion"]=2400;
        p.Skills=[..skills.Select(s=>new Gem(s,10))];p.SheetDerived=false;return p;
    }
    static State S=new(){UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en"};
    static string Says(double yes)=>JsonSerializer.Serialize(new{decision=new{choice=yes>.5?"EQUIP":"KEEP",probabilities=new Dictionary<string,double>{["EQUIP"]=yes,["STASH"]=0,["KEEP"]=1-yes,["SELL"]=0,["CHECK"]=0}}});
    // The model wants the item, or not, asked both ways round.
    static LootReply Judge(Profile p,Item i,double yes=.99,PairMemory? pairs=null){
        var ask=new UniversalRequest(p,S,DecisionModel.Id,[i]){Pairs=pairs??new()};ask.Reverse[0]=1-yes;
        return ask.Read(p,S,DecisionModel.Id,Says(yes)).Single();
    }
    static string Plain(string text)=>Regex.Unescape(text.Replace("\\u0022","'").Replace("\\\"","'").Replace("\\u0027","'"));
    static string Ask(Profile p,Item i)=>Plain(new UniversalRequest(p,S,DecisionModel.Id,[i]).Prompt);
    static string Back(Profile p,Item i)=>Plain(new UniversalRequest(p,S,DecisionModel.Id,[i]).Mirror(p,DecisionModel.Id,0,null)!.Value.Body);
    static BuildBlueprint Guide(string unique)=>new(){Title="Test",Verified=true,UniqueDependencies=[unique],EndgameGoal="Mapping"};

    // Several items in one request, each wanted by the model.
    static LootReply[] Both(Profile p,params Item[] items){
        string Vote(Item i)=>i.Vendor?"{\"choice\":\"BUY\",\"probabilities\":{\"BUY\":0.9,\"TEMP\":0,\"VALUE\":0,\"PASS\":0.1,\"CHECK\":0}}":
            "{\"choice\":\"EQUIP\",\"probabilities\":{\"EQUIP\":0.9,\"STASH\":0,\"KEEP\":0.1,\"SELL\":0,\"CHECK\":0}}";
        var ask=new UniversalRequest(p,S,DecisionModel.Id,items){Pairs=new()};
        for(int n=0;n<items.Length;n++)if(!items[n].Vendor)ask.Reverse[n]=.1;
        return [..ask.Read(p,S,DecisionModel.Id,"{"+string.Join(",",items.Select((x,n)=>"\"decision"+(items.Length==1?"":"_"+(n+1))+"\":"+Vote(x)))+"}").OrderBy(r=>r.Candidate)];
    }
    static Item Offer(Item i){var o=Reader.Parse(i.Raw+"\n--------\nCost: 225 Gold");o.Vendor=true;return o;}

    // The third audit, before 1.23.2. The value a card names has to be the value at which everything works.
    static void Third(Action<bool,string> check){
        static string Goal(string text)=>System.Text.RegularExpressions.Regex.Match(text,@"Equip it once your \w+ is (\d+)").Groups[1].Value;
        void Worn(Profile p,string key,int goal,Item item,string slot,string what){
            foreach(bool shop in new[]{true,false}){
                var next=shop?Offer(item):item;
                p.Totals[key]=goal-1;p.SheetDerived=false;check(Both(p,next)[0].Verdict==(shop?"PASS":"SAKLA") || !shop && Both(p,next)[0].Verdict=="KORU",$"{what}, one less than {goal} is refused, vendor {shop}: {Both(p,next)[0].Reason}");
                p.Totals[key]=goal;p.SheetDerived=false;check(Both(p,next)[0].Verdict==(shop?"BUY":"TAK"),$"{what}, {goal} is enough, vendor {shop}: {Both(p,next)[0].Reason}");
            }
        }
        const string Mace="Physical Damage: 50-80\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20",Huge="Physical Damage: 150-260\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10";
        Profile Smith(string set){
            var w=new Profile{Name="Smith",Class="Warrior",Plan=Profile.Plans[2],Level=70,SheetLevel=70,SheetAt=DateTimeOffset.UtcNow,Set=set};
            w.Record("Main "+set,Make("One Hand Maces","+15 to Strength",Mace,"Old Mace"));w.Record("Off "+set,Make("Shields","+25 to Strength","Armour: 300","Old Shield"));
            foreach(string k in Item.Res[..3])w.Totals[k]=75;w.Totals["Str"]=110;w.Totals["Dex"]=40;w.Totals["Int"]=40;w.Totals["Life"]=1800;w.Skills=[new Gem("Rolling Slam",15,false,"95 Str")];w.SheetDerived=false;return w;
        }
        var maul=Make("Two Hand Maces","+1 to maximum Life",Huge,"Great Maul","Rare","Level 60, 100 Str");
        foreach(string set in new[]{"I","II"}){
            var row=Both(Smith(set),Offer(maul))[0];
            check(row.Verdict=="PASS" && row.LocalGuard!.Contains("Old Shield") && Goal(row.LocalGuard)=="140","the other hand counts: "+row.LocalGuard);
            row=Both(Smith(set),maul)[0];check(row.Reason.Contains("100 Strength") && row.Reason.Contains("70") && row.Reason.Contains("Old Shield"),"and for a find: "+row.Verdict+" "+row.Reason);
            Worn(Smith(set),"Str",140,maul,"Main "+set,"both hands");
        }
        // A closed slot takes its Attributes along as well.
        var p=Hero();p.Record("Body",Make("Body Armours","+20 to Strength\n+90 to maximum Life","Evasion Rating: 900","Old Coat"));p.Record("Helmet",Make("Helmets","+7 to Strength","Evasion Rating: 90","Old Cap"));
        var rain=Make("Helmets","+900 to maximum Life\nCan't use Body Armour","Armour: 215","The Bringer of Rain","Unique","Level 60, 100 Str");
        Worn(p,"Str",127,rain,"Helmet","a closed slot");p.Totals["Str"]=90;p.SheetDerived=false;check(Goal(Both(p,Offer(rain))[0].Reason)=="127","the goal with a closed slot: "+Both(p,Offer(rain))[0].Reason);

        // Two Attributes at once.
        p=Hero();p.Record("Helmet",Make("Helmets","+20 to Strength\n+20 to Intelligence","","Old Dome"));p.Totals["Str"]=70;p.Totals["Int"]=90;p.SheetDerived=false;
        p.Skills=[new Gem("Rolling Slam",12,false,"67 Str"),new Gem("Spark",16,false,"87 Int")];
        var dome=Make("Helmets","+150 to maximum Life","Evasion Rating: 420","New Dome","Rare","Level 50, 55 Str, 75 Int");
        string shopText=Both(p,Offer(dome))[0].Reason,findText=Both(p,dome)[0].Reason;
        check(shopText.Contains("Rolling Slam needs 67 Strength") && shopText.Contains("Spark needs 87 Intelligence") && shopText.Contains("17 Strength") && shopText.Contains("17 Intelligence"),"both are told at once: "+shopText);
        check(findText=="Needs 87 Strength and 107 Intelligence. Keep it until then.","with the values of the character sheet: "+findText);
        p.Totals["Str"]=87;p.Totals["Int"]=106;p.SheetDerived=false;check(Both(p,Offer(dome))[0].Verdict=="PASS","one of them is not enough");
        p.Totals["Int"]=107;p.SheetDerived=false;check(Both(p,Offer(dome))[0].Verdict=="BUY" && Both(p,dome)[0].Verdict=="TAK","both of them are");

        // Requirements that come back with a Unique, or rise with it.
        foreach(bool skill in new[]{true,false}){
            p=Hero();p.Record("Helmet",Make("Helmets","+18 to Strength\nEquipment has no Attribute Requirements\nSkill Gems have no Attribute Requirements","","The Vertex","Unique"));
            if(skill)p.Skills=[new Gem("Rolling Slam",15,false,"100 Str")];else p.Record("Gloves",Make("Gloves","+30 to maximum Life","Armour: 200","Iron Grip","Rare","Level 50, 100 Str"));
            p.Totals["Str"]=60;p.SheetDerived=false;var cap=Make("Helmets","+150 to maximum Life","Evasion Rating: 420","New Cap","Rare","Level 50, 67 Str");
            string told=Both(p,Offer(cap))[0].Reason;check(Goal(told)=="118","a requirement that returns counts, skill "+skill+": "+told);Worn(p,"Str",118,cap,"Helmet","a requirement that returns, skill "+skill);
        }
        p=Hero();p.Skills=[new Gem("Rolling Slam",15,false,"100 Str")];p.Record("Helmet",Make("Helmets","+19 to Strength","","Old Dome"));p.Totals["Str"]=110;p.SheetDerived=false;
        var heavy=Make("Helmets","+900 to maximum Life\nEquipment and Skill Gems have 50% increased Attribute Requirements","Armour: 300","Heavy Crown","Unique","Level 50, 100 Str");
        check(Goal(Both(p,Offer(heavy))[0].Reason)=="169","a requirement that rises counts: "+Both(p,Offer(heavy))[0].Reason);Worn(p,"Str",169,heavy,"Helmet","a requirement that rises");

        // A skill that starts to work on the way there would be switched off again.
        p=Hero();p.Record("Helmet",Make("Helmets","+20 to Strength","","Old Dome"));p.Skills=[new Gem("Rolling Slam",12,false,"60 Str"),new Gem("Sunder",14,false,"75 Str")];p.Totals["Str"]=70;p.SheetDerived=false;
        var late=Make("Helmets","+150 to maximum Life","Evasion Rating: 420","New Dome","Rare","Level 50, 58 Str");
        check(Goal(Both(p,Offer(late))[0].Reason)=="95","the next skill counts too: "+Both(p,Offer(late))[0].Reason);Worn(p,"Str",95,late,"Helmet","the next skill");

        // The value left for a worn item leaves out its own bonus, and the card says so.
        p=Hero();p.Record("Helmet",Make("Helmets","+20 to Strength","","Basalt"));p.Record("Gloves",Make("Gloves","+24 to Strength","Armour: 200","Black Grip","Rare","Level 50, 75 Str"));p.Totals["Str"]=100;p.SheetDerived=false;
        string grip=Both(p,Make("Helmets","+150 to maximum Life","Evasion Rating: 420","New Cap","Rare","Level 50, 81 Str"))[0].Reason;
        check(grip=="Black Grip needs 75 Strength, 56 would be left without its own bonus. Keep it until then.","its own bonus is named: "+grip);

        // A shorter reach is no equal line.
        var staff=new Profile{Name="Monk",Class="Monk",Plan=Profile.Plans[2],Level=70,SheetLevel=70,SheetAt=DateTimeOffset.UtcNow};
        Item Pole(string name,int top,string range)=>Make("Quarterstaves","+30 to maximum Life",$"Physical Damage: 80-{top}\nCritical Hit Chance: 10.00%\nAttacks per Second: 1.30\nWeapon Range: {range} metres",name);
        staff.Record("Main I",Pole("Old Pole",140,"1.4"));
        check(Dominance.Of(Pole("New Pole",142,"1.2"),staff.At("Main I"))==0 && Dominance.Of(Pole("New Pole",142,"1.4"),staff.At("Main I"))==1 && Dominance.Of(Pole("New Pole",138,"1.6"),staff.At("Main I"))==0,"another reach leaves the choice to the model");

        // Spirit that returns lets a recorded buff work again. A minion whose share is unknown may hold what goes.
        p=Hero();p.Skills=[new Gem("Wind Dancer",7)];p.Record("Body",Make("Body Armours","+90 to maximum Life\nYou have no Spirit","Armour: 900","Kaom's Heart","Unique"));p.Totals["Spirit"]=0;p.SheetDerived=false;
        var coat=Make("Body Armours","+80 to maximum Life","Evasion Rating: 900","Plain Coat");string back=SpiritSense.Context(p,coat,"Body");
        check(back.Contains("They need this Spirit") && !back.Contains("Room for") && !back.Contains("not all of them"),"a buff that can be on again: "+back);
        check(SpiritSense.Note(p,coat,"Body")=="+30 Spirit, Wind Dancer can be on again.","and on the card: "+SpiritSense.Note(p,coat,"Body"));
        p=Hero();p.Skills=[new Gem("Wind Dancer",7),new Gem("Skeletal Arsonist",7)];p.Record("Body",Make("Body Armours","+35 to Spirit","Evasion Rating: 194","Old Hide"));p.Totals["Spirit"]=65;p.SheetDerived=false;
        check(!SpiritSense.Context(p,Make("Body Armours","+31 to maximum Life","Evasion Rating: 194","New Hide"),"Body").Contains("None of them reserves"),"a minion may hold the Spirit that goes");
    }

    // The second round of the same audit, before 1.23.1.
    static void Second(Action<bool,string> check){
        // An item that has to stay off takes no slot from one that can be worn.
        var p=Hero();p.Skills=[new Gem("Spark",18,false,"75 Int")];
        p.Record("Gloves",Make("Gloves","+20 to Intelligence\n+30 to maximum Life","Evasion Rating: 200","Sage Grip"));p.Totals["Int"]=80;p.SheetDerived=false;
        var silk=Make("Gloves","+20 to Intelligence\n+45 to maximum Life","Evasion Rating: 200","Silk Grip");
        foreach(string life in new[]{"+92","+190"}){
            var burn=Make("Gloves",life+" to maximum Life\n+32% to Fire Resistance","Evasion Rating: 640","Burn Grip");
            foreach(bool shop in new[]{false,true})foreach(bool turned in new[]{false,true}){
                var a=shop?Offer(silk):silk;var b=shop?Offer(burn):burn;
                var rows=turned?Both(p,b,a).Reverse().ToArray():Both(p,a,b);
                check(rows[0].Verdict==(shop?"BUY":"TAK") && rows[0].LocalGuard==null,$"the item that works wins, {life} {shop} {turned}: {rows[0].Verdict} {rows[0].Reason}");
                check(rows[1].Verdict==(shop?"PASS":"KORU") && rows[1].LocalGuard!.Contains("Spark needs 75 Intelligence, 60 would be left"),"the one that is stopped says why: "+rows[1].Reason);
            }
        }
        var plain=Both(Hero(),Make("Gloves","+60 to maximum Life","Evasion Rating: 200","Small Grip"),Make("Gloves","+99 to maximum Life","Evasion Rating: 200","Large Grip"));
        check(plain[0].Verdict=="KORU" && plain[0].Reason.Contains("Large Grip") && plain[1].Verdict=="TAK","of two that work the better one is worn");

        // The game itself marks an offer the character cannot wear.
        var young=new Profile{Name="Young",Class="Monk",Plan=Profile.Plans[1],Level=8};young.Record("Boots",Make("Boots","+7 to maximum Life","Evasion Rating: 12","Tiny Boots"));
        var rush=Reader.Parse("Item Class: Boots\nRarity: Rare\nRush\nTest Base\n--------\nEvasion Rating: 21\n--------\nRequires: Level 6, 18 Dex (unmet)\n--------\nItem Level: 8\n--------\n+17 to maximum Life\n10% increased Movement Speed");
        check(Both(young,Offer(rush)) is [{Verdict:"PASS",LocalGuard:"Rush needs 18 Dexterity, you do not have that yet."}],"no gold for what the game marks as unmet");
        check(Both(young,rush) is [{Verdict:"SAKLA"}],"the same find is kept until then");
        check(Both(young,Offer(Reader.Parse(rush.Raw.Replace(" (unmet)","")))) is [{Verdict:"BUY"}],"an offer without the mark is still one");

        // A guess that is confirmed can lift a requirement.
        p=Hero();p.Record("Helmet",Make("Helmets","+30 to maximum Life\nEquipment has no Attribute Requirements","","The Vertex","Unique"));p.SheetDerived=false;
        p.Sources["Helmet"]=AutoGear.Drop;
        var fist=Make("Gloves","+94 to maximum Life","Armour: 190","Iron Fist","Rare","Level 49, 93 Str");string guessed=PairMemory.Key(p,fist,p.At("Gloves")!,"Gloves");
        p.Sources["Helmet"]=AutoGear.Copy;string known=PairMemory.Key(p,fist,p.At("Gloves")!,"Gloves");
        check(guessed!=known,"a confirmed item asks again");
        p.PlanPending=true;check(known!=PairMemory.Key(p,fist,p.At("Gloves")!,"Gloves"),"and so does a confirmed plan");

        // Without a requirement there is no gap a second item could fill.
        foreach(bool free in new[]{true,false}){
            p=Hero();p.Skills=[new Gem("Lightning Arrow",9,false,"80 Dex")];
            if(free)p.Record("Helmet",Make("Helmets","+20 to maximum Life\nSkill Gems have no Attribute Requirements","","The Vertex","Unique"));
            p.Record("Ring L",Make("Rings","+25 to Dexterity","","Amber Eye"));p.Record("Ring R",Make("Rings","+25 to Dexterity\n+1 to maximum Life","","Amber Two"));p.Totals["Dex"]=90;p.SheetDerived=false;
            var plan=Pairing.Find(p,Make("Rings","+100 to maximum Life\nAdds 7 to 12 Physical Damage to Attacks","","Ruby Coil"),[Make("Boots","30% increased Movement Speed\n+30 to Dexterity\n+45 to maximum Life","Evasion Rating: 200","Gold Step")],_=>null);
            check(free==(plan==null),"a pair only fills a gap that is there, free gems "+free);
        }

        // A record in a closed slot is not worn.
        p=Hero();var shell=Make("Body Armours","+52 to maximum Life\n+12% to Lightning Resistance","Armour: 260","Dusk Shell");
        p.Record("Body",shell);check(Evaluation.Facts(p,shell)?.Verdict=="MATCH","worn gear is known");
        p.Record("Helmet",Make("Helmets","+95 to maximum Life\nCan't use Body Armour","Armour: 215","The Bringer of Rain","Unique"));p.SheetDerived=false;
        check(Evaluation.Facts(p,shell)==null,"a closed slot holds nothing that is worn");
        check(Both(p,shell) is [{Verdict:"KORU",Worn:false,LocalGuard:"The Bringer of Rain allows no Body Armour. Take it off first to wear Dusk Shell."}],"the closed slot is the reason");
        var line=new SmartQueue();line.Add(shell,0,true);check(line.RemoveWorn(p)==0 && line.Waiting.Count==1,"an item from a closed slot stays in the line");
        p.Record("Body",null);
        check(Both(p,shell) is [{Verdict:"KONTROL",NeedsGear:false,Obstacle:{} shut}] && shut.StartsWith("The Bringer of Rain allows no"),"nor is anything missing there");

        // Everything that leaves with the swap is in the number the card tells.
        p=Hero();p.Record("Helmet",Make("Helmets","+10% to Fire Resistance","","Iron Mask"));p.Record("Body",Make("Body Armours","+26% to Fire Resistance","","Fire Shell"));p.Totals["Fire res"]=75;p.SheetDerived=false;
        string rain=SlotChoice.Obstacle(p,Make("Helmets","+300 to maximum Life\nCan't use Body Armour","","The Bringer of Rain","Unique"),"Helmet");
        check(rain=="Fire Shell cannot be worn with it. Fire Resistance 75% → 39%. Recover 36% before swapping.","both items count: "+rain);
        p=Hero();p.Record("Ring L",Make("Rings","Reflects opposite Ring","","Kalandra's Touch","Unique"));p.Record("Ring R",Make("Rings","+20% to Cold Resistance","","Sleet Eye"));p.Totals["Cold res"]=75;p.SheetDerived=false;
        var thief=Make("Rings","+11% to all Elemental Resistances\nCan't use other Rings","","Thief's Torment","Unique");
        foreach(string slot in new[]{"Ring L","Ring R"})check(SlotChoice.Obstacle(p,thief,slot).Contains("75% → 46%. Recover 29%"),slot+" tells the same loss: "+SlotChoice.Obstacle(p,thief,slot));

        // Two items with their own requirements share only what is missing.
        p=Hero();p.Record("Gloves",Make("Gloves","+25 to Strength","","Iron Grip","Rare","82 Str"));p.Record("Body",Make("Body Armours","+1 to maximum Life","","Strong Coat","Rare","99 Str"));p.Record("Belt",Make("Belts","+20 to Strength","","Red Belt"));p.Totals["Str"]=115;p.SheetDerived=false;
        string belt=SlotChoice.Obstacle(p,Make("Belts","+130 to maximum Life","","Silk Cord"),"Belt");
        check(belt=="You need 12 more Strength for Iron Grip and Strong Coat. Equip it once your Strength is 127, it is 115 now.","one number that is true for both: "+belt);

        // The value to wait for is the one at which the rest of the character works as well.
        p=Hero();p.Skills=[new Gem("Rolling Slam",7,false,"28 Str")];p.Record("Helmet",Make("Helmets","+10 to Strength","","Old Dome"));p.Totals["Str"]=31;p.SheetDerived=false;
        var dome=Make("Helmets","+99 to maximum Life","Evasion Rating: 320","New Dome","Rare","Level 16, 25 Str");
        check(Both(p,dome) is [{Verdict:"SAKLA",Reason:"Rolling Slam needs 28 Strength, you have 21 without Old Dome. Keep it until then."}],"the skill asks for more than the item: "+Both(p,dome)[0].Reason);
        check(Both(p,Offer(dome)) is [{Verdict:"PASS",LocalGuard:{} stop}] && stop.StartsWith("Rolling Slam needs 28 Strength, 21 would be left. Equip it once your Strength is 38"),"the same at the vendor");
        p.Totals["Str"]=38;p.SheetDerived=false;check(Both(p,dome) is [{Verdict:"TAK"}],"and at that value it is worn");
        p.Skills=[new Gem("Rolling Slam",7,false,"24 Str")];p.Totals["Str"]=31;p.SheetDerived=false;
        check(Both(p,dome)[0].Reason.StartsWith("Needs 25 Strength, you have 21 without Old Dome."),"otherwise the item's own requirement is told");

        // Spirit that no recorded skill holds is no loss. Spirit that one of them holds still is.
        p=Hero();p.Skills=[new Gem("Wind Dancer",7)];p.Record("Body",Make("Body Armours","+32 to Spirit","Evasion Rating: 194","Old Hide"));p.Totals["Spirit"]=62;p.SheetDerived=false;
        const string unheld="None of them reserves the Spirit that is lost";
        var vest=Make("Body Armours","+31 to maximum Life","Evasion Rating: 194","New Hide");
        check(SpiritSense.Context(p,vest,"Body").Contains(unheld),"free Spirit that goes is told as free");
        p.Totals["Spirit"]=61;p.SheetDerived=false;check(SpiritSense.Context(p,vest,"Body") is var lost && !lost.Contains(unheld) && lost.Contains("at least one turns off"),"and not when a skill needs it");
        p.Skills=[];p.Totals["Spirit"]=62;p.SheetDerived=false;check(!SpiritSense.Context(p,vest,"Body").Contains(unheld),"nor when no skill is recorded");

        // What the game tells about every melee weapon is no effect of the item.
        check(Make("Quarterstaves","+30 to maximum Life",Weapon+"\nWeapon Range: 1.4 metres") is {Unknown.Count:0,Unsettled:false},"the range of a weapon is read");

        // An empty slot is told apart from one that was never copied.
        var first=Both(young,Make("Gloves","+9 to maximum Life","Evasion Rating: 15","Red Palm"))[0];
        check(first is {NeedsGear:true} && first.Reason.EndsWith("If it is empty, wear this one."),"what to do without a record: "+first.Reason);
    }

    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(S);
        try{
            Second(check);Third(check);
            // An answer about two items belongs to the character it was given for.
            var boots=Make("Boots","30% increased Movement Speed\n+10 to maximum Life","Evasion Rating: 100","New Boots");
            var p=Hero();var pairs=new PairMemory();
            check(Judge(p,boots,.99,pairs).Verdict=="TAK","the first answer about a pair of items is taken");
            check(Judge(p,boots,.01,pairs).Verdict=="TAK","the same character keeps the first answer");
            p.Skills.Add(new Gem("Herald of Ice",10));
            check(new UniversalRequest(p,S,DecisionModel.Id,[boots]){Pairs=pairs}.Mirror(p,DecisionModel.Id,0,null)!=null,"a new skill asks both ways again");
            check(Judge(p,boots,.01,pairs).Verdict=="KORU","a new skill makes the old answer an old one");
            p=Hero();pairs=new();Judge(p,boots,.99,pairs);p.SheetAt=p.SheetAt!.Value.AddMinutes(5);p.Totals["Life"]=900;
            check(Judge(p,boots,.01,pairs).Verdict=="KORU","a newer character sheet makes the old answer an old one");
            // After the swap the other item must still lose.
            p=Hero();pairs=new();var off=p.At("Boots")!;Judge(p,boots,.99,pairs);p.Record("Boots",boots,true);
            check(Judge(p,off,.99,pairs).Verdict=="KORU","the item that lost still loses once the other one is worn");

            // The other weapon set carries skills, so a saved verdict rests on it.
            p=Hero("Lightning Arrow");p.Plan=Profile.Plans[2];p.Class="Huntress";
            p.Record("Main II",Make("Bows","+10 to maximum Mana",Weapon,"Spare Bow"));var spear=Make("Spears","+90 to maximum Life",Weapon,"New Spear");
            check(Judge(p,spear).Verdict=="TAK","a spare Bow keeps the Bow skill");
            string key=ReviewLog.BuildKey(p),live=LiveBuild.Signature(p);
            p.Record("Main II",Make("Bows","+20 to maximum Mana",Weapon,"Another Bow"));
            check(key==ReviewLog.BuildKey(p),"another spare Bow leaves saved verdicts alone");
            p.Record("Main II",null);
            check(key!=ReviewLog.BuildKey(p) && live!=LiveBuild.Signature(p),"without the spare Bow a saved verdict is an old one");
            check(Judge(p,spear) is {Verdict:not "TAK",Obstacle:{} bow} && bow.Contains("Bow"),"without the spare Bow the Spear stays off");

            // The Vertex drops in two kinds. One frees the gems, the other one the gear.
            Item Vertex()=>Make("Helmets","+20 to maximum Life\nEquipment has no Attribute Requirements","Evasion Rating: 300","The Vertex","Unique","Level 33, 27 Dex, 27 Int");
            var heavy=Make("Body Armours","+190 to maximum Life\n+40% to Fire Resistance","Evasion Rating: 1500","Heavy Coat","Rare","Level 60, 100 Str");
            p=Hero();check(Judge(p,heavy).Verdict=="SAKLA","100 Strength is missing without The Vertex");
            p.Record("Helmet",Vertex());p.SheetDerived=false;
            check(Judge(p,heavy) is {Verdict:"TAK",Obstacle:null},"with The Vertex no gear needs Strength");
            check(!Ask(p,heavy).Contains("NOT met"),"the request does not speak of a requirement that is waived");
            p.Record("Body",heavy);p.Totals["Str"]=60;p.SheetDerived=false;
            check(Judge(p,Make("Helmets","+90 to maximum Life","Evasion Rating: 400","Plain Helmet")) is {Verdict:not "TAK",Obstacle:{} bound} && bound.Contains("Heavy Coat") && bound.Contains("100 Strength"),"taking The Vertex off names the gear that stops working");
            check(Judge(p,Make("Gloves","+90 to maximum Life","Evasion Rating: 400","Plain Gloves")).Verdict=="TAK","another slot is free while The Vertex stays on");
            check(Judge(p,Make("Gloves","+90 to maximum Life","Evasion Rating: 400","High Gloves","Rare","Level 90, 10 Str")).Verdict!="TAK","The Vertex does not lift the level");
            p=Hero();p.Totals["Str"]=60;check(Judge(p,Vertex()).Verdict=="TAK","The Vertex needs no Attribute itself");

            // A Unique of the guide is lost as well when only its slot is closed.
            Item Bringer(string more="")=>Make("Helmets","+160 to maximum Life\nCan't use Body Armour"+more,"Evasion Rating: 600","The Bringer of Rain","Unique");
            p=Hero();p.Record("Body",Make("Body Armours","+50 to maximum Life","Armour: 116","Blackbraid","Unique"));p.TargetBuild=Guide("Blackbraid");p.SheetDerived=false;
            check(Judge(p,Bringer()) is {Verdict:not "TAK",Obstacle:{} core} && core.Contains("Blackbraid"),"a Unique of the guide is not closed off");
            check(BuildProgress.Analyze(p).Unconfirmed.Length==0,"the guide has its Unique");
            p.Record("Helmet",Bringer());
            check(BuildProgress.Analyze(p).Unconfirmed.Contains("Blackbraid"),"a Unique in a closed slot is missing for the guide");

            // What the guide needs is never sold, however far it is.
            var kaom=Make("Body Armours","+1500 to maximum Life\n+40% to Fire Resistance","","Kaom's Heart","Unique","Level 60, 116 Str");
            p=Hero();check(Judge(p,kaom).Reason.Contains("sell it"),"an item that is far off may go");
            p.TargetBuild=Guide("Kaom's Heart");
            check(Judge(p,kaom).Reason is var keep && !keep.Contains("sell") && keep.Contains("guide"),"a Unique of the guide is kept");
            Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});S.ReplyLanguage="tr";
            check(Judge(p,kaom).Reason=="116 Strength gerekiyor, sende 60 var. Rehberinde gerekli, sakla.","the same in Turkish");
            Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});S.ReplyLanguage="en";

            // The Spirit of the closed slot goes too.
            p=Hero("Archmage","Herald of Thunder");p.Record("Body",Make("Body Armours","+30 to Spirit\n+20 to maximum Life","Evasion Rating: 900","Spirit Coat"));p.Totals["Spirit"]=130;p.SheetDerived=false;p.Carried.Clear();
            check(SpiritSense.Note(p,Bringer(),"Helmet") is var spirit && spirit.Contains("lose 30") && spirit.Contains("keep 100") && spirit.Contains("turns off"),"the card tells the Spirit of the closed slot");
            check(Ask(p,Bringer()).Contains("Spirit Helmet: -30 (130 -> 100)"),"the request tells the Spirit of the closed slot");
            check(!Back(p,Bringer()).Contains("holds both hands"),"a helmet is no weapon for both hands");
            p=Hero();p.Record("Off I",Make("Quivers","+20 to maximum Life","","Old Quiver"));p.Plan=Profile.Plans[2];
            check(Back(p,Make("Quarterstaves","+90 to maximum Life",Weapon,"New Staff")).Contains("Off Hand empty, the weapon holds both hands."),"a weapon for both hands still is one");

            // What waiting does not solve is told before what it solves.
            foreach(int strength in new[]{60,112,116}){
                p=Hero("Herald of Ice");p.Totals["Str"]=strength;
                var none=Make("Body Armours","+1500 to maximum Life\n+40% to Fire Resistance\nYou have no Spirit","","Kaom's Heart","Unique","Level 60, 116 Str");
                check(Judge(p,none) is {Verdict:"KORU",Obstacle:{} why} && why.Contains("Spirit") && !why.Contains("Strength"),$"no Spirit comes before the Attribute, {strength} Strength");
            }

            // The request must not contradict its own numbers.
            p=Hero();foreach(var (slot,kind) in new[]{("Helmet","Helmets"),("Gloves","Gloves"),("Boots","Boots")})p.Record(slot,Make(kind,"+20 to maximum Life","Armour: 300","Iron "+slot));
            p.Record("Body",Make("Body Armours","+20 to maximum Life","Armour: 60","Old Plate"));p.Totals["Armour"]=960;p.Totals.Remove("Evasion");p.SheetDerived=false;p.Carried.Clear();
            string Rating(string mods)=>string.Join(' ',Ask(p,Make("Body Armours",mods,"Armour: 900","New Plate","Unique")).Split('\n').Where(l=>l.StartsWith("Armour Body:"))).Trim();
            check(Rating("+50 to maximum Life").EndsWith("less off a big one, and nothing off Elemental or Chaos Damage."),"plain Armour stops only Physical Damage");
            check(Rating("+125% of Armour also applies to Elemental Damage") is var told && told.Contains("nothing off Chaos Damage") && told.Contains("0% -> 125% of it also counts against Elemental Damage") && !told.Contains("nothing off Elemental"),"Armour that works against Elemental Damage is told so");

            // All gear that stops working is named, not only the worst.
            p=Hero();p.Record("Boots",Make("Boots","20% increased Movement Speed","Evasion Rating: 200","My Boots","Rare","Level 10, 110 Dex"));
            p.Record("Gloves",Make("Gloves","+30 to maximum Life","Evasion Rating: 200","My Gloves","Rare","Level 10, 115 Dex"));p.Record("Belt",Make("Belts","+25 to Dexterity","","Old Belt"));p.Totals["Dex"]=120;p.SheetDerived=false;
            check(Judge(p,Make("Belts","+150 to maximum Life","","Big Belt")).Obstacle is {} two && two.Contains("My Gloves and My Boots") && two.Contains("Dexterity is 140"),"both items that stop working are named");

            // A note on the item is the player's own.
            foreach(string note in new[]{"\n--------\nNote: TEST_47","\n--------\nNote: ~price 5 exalted\n--------\nCorrupted"}){
                p=Hero();var priced=Reader.Parse(boots.Raw+note);p.Record("Boots",Reader.Parse(p.At("Boots")!.Raw+note));
                string sent=Ask(p,priced)+Back(p,priced);
                check(!sent.Contains("Note:") && !sent.Contains("TEST_47") && !sent.Contains("5 exalted") && sent.Contains("30% increased Movement Speed") && priced.Raw.Contains("Note:"),"a note stays on this computer");
            }

            // A mirror has nothing to show next to a ring that forbids the other one.
            p=Hero();p.Record("Ring R",Make("Rings","Reflects opposite Ring","","Kalandra's Touch","Unique"));
            var alone=Make("Rings","+13% to all Elemental Resistances\n+50 to maximum Life\nCan't use other Rings","","Thief's Torment","Unique");
            check(Rules.Own(p,alone,"Ring L","Fire res")==13,"a ring next to an unused mirror counts once");
            check(Rules.Own(p,p.At("Ring L"),"Ring L","Cold res")==60,"a ring next to a mirror counts twice");
        }finally{S.ReplyLanguage="en";Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});}
    }
}
