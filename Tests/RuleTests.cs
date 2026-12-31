using System.Text.RegularExpressions;
using Lens;
// Lines of a Unique that change a rule or are counted from the character. The expected numbers are worked out by hand.
static class RuleTests {
    static Item Make(string kind,string mods,string shown="",string name="Next",string rarity="Unique",string needs="")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}{(needs==""?"":"Requires: "+needs+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static readonly Dictionary<string,(string Kind,string Shown,string Mods)> worn=new(){
        ["Main I"]=("Bows","Physical Damage: 50-90\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20","+10 to maximum Mana"),
        ["Helmet"]=("Helmets","Evasion Rating: 300","+20 to maximum Life"),["Body"]=("Body Armours","Evasion Rating: 900","+90 to maximum Life\n+20% to Fire Resistance"),
        ["Gloves"]=("Gloves","Evasion Rating: 200","+30 to maximum Life"),["Boots"]=("Boots","Evasion Rating: 200","20% increased Movement Speed"),["Belt"]=("Belts","","+40 to maximum Life"),
        ["Amulet"]=("Amulets","","+30 to Spirit"),["Ring L"]=("Rings","","+30% to Cold Resistance\n+15 to Dexterity"),["Ring R"]=("Rings","","+25% to Lightning Resistance\n+50 to maximum Life")};
    static Profile Hero(params Gem[] gems){
        var p=new Profile{Name="Hero",Class="Ranger",Plan=Profile.Plans[1],Level=70,SheetLevel=70,SheetAt=DateTimeOffset.UtcNow};
        foreach(var (slot,x) in worn)p.Record(slot,Make(x.Kind,x.Mods,x.Shown,"Worn "+slot,"Rare"));
        foreach(string k in Item.Res[..3])p.Totals[k]=75;
        p.Totals["Chaos res"]=10;p.Totals["Str"]=60;p.Totals["Dex"]=200;p.Totals["Int"]=100;p.Totals["Life"]=1500;p.Totals["ES"]=0;p.Totals["Mana"]=500;p.Totals["Spirit"]=130;p.Totals["Evasion"]=2400;
        p.Skills=[..gems];p.SheetDerived=false;return p;
    }
    static State English=>new(){UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en"};
    static string Plain(string text)=>Regex.Unescape(text.Replace("\\u0022","'").Replace("\\\"","'").Replace("\\u0027","'"));
    static string Ask(Profile p,Item i)=>Plain(new UniversalRequest(p,English,DecisionModel.Id,[i]).Prompt).Replace('"','\'');
    static string Back(Profile p,Item i)=>Plain(new UniversalRequest(p,English,DecisionModel.Id,[i]).Mirror(p,DecisionModel.Id,0,null)!.Value.Body).Replace('"','\'');
    static double Of(Profile p,Item i,string slot,string key)=>Rules.Changes(p,i,slot).Where(x=>x.Key==key).Sum(x=>x.Delta);
    static string Seen(Profile p,Item i,string slot)=>string.Join("; ",Rules.Changes(p,i,slot).Select(x=>x.Key+" "+x.Delta.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)));
    // For the developer: what the request says about every Unique, for one made up character.
    internal static void Report(){
        Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        var p=Hero(new Gem("Lightning Arrow",10,false,"140 Dex"),new Gem("Herald of Ice",10));
        foreach(string text in UniqueTests.Texts(Path.Combine(AppContext.BaseDirectory,"Corpus","uniques.data"))){
            var i=Reader.Parse(text);string slot=Slots.For(i.Kind)[0];
            if(p.At(slot)==null)continue;
            string told=Rules.Context(p,i,slot),stop=SlotChoice.Obstacle(p,i,slot);var (gains,losses)=ItemFacts.Sides(i,p.At(slot),HandSwap.Falls(p,i,slot),p,slot);
            string fit=Fit.Context(p,i,slot)+(Fit.Elsewhere(p,i,slot) is string build?"\n  ? "+build:"");
            if(told+Seen(p,i,slot)+fit=="")continue;
            Console.WriteLine("== "+i.Name+"\n"+told+(fit==""?"":"\n"+fit)+"\n  # "+Seen(p,i,slot)+"\n  + "+gains+"\n  - "+losses+(stop==""?"":"\n  ! "+stop));
        }
    }
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        Gem Skill(string name,string needs="")=>new(name,10,false,needs);
        // A slot that is closed.
        var p=Hero();var rain=Make("Helmets","700% increased Armour and Evasion\nCan't use Body Armour","Evasion Rating: 800",name:"Rain");
        check(HandSwap.Falls(p,rain,"Helmet")?.Name=="Worn Body" && HandSwap.Falls(p,Make("Helmets","+10 to maximum Life","Evasion Rating: 800"),"Helmet")==null,"the body armour goes with the helmet that forbids it");
        var (gain,loss)=ItemFacts.Sides(rain,p.At("Helmet"),HandSwap.Falls(p,rain,"Helmet"),p,"Helmet");
        check(loss.Contains("110 Life") && loss.Contains("400 Evasion") && loss.Contains("20% Fire Resistance") && !(gain+loss).Contains("Special Effect"),"and its values are losses on the card: "+loss);
        string sent=Ask(p,rain),back=Back(p,rain);
        check(sent.Contains("Closed slot: with it in Helmet nothing can be used in Body, so Worn Body stops counting (") && sent.Contains("With the Candidate: 'Can't use Body Armour': no Body Armour can be worn with it."),"the model reads it");
        check(back.Contains("Closed slot: with Rain nothing can be used in Body. Wearing Worn Helmet instead also brings back Worn Body in Body (") && back.Contains("With the Equipped item: 'Can't use Body Armour'") && !back.Contains("Equipped Body unknown"),"also in the swapped question");
        check(Words.Falls(p,rain,"Helmet","Worn Body")=="Worn Body cannot be worn with it.","the card names the item");
        p.Record("Helmet",rain,true);
        check(p.Totals["Fire res"]==55 && p.Totals["Cold res"]==75,"after the swap the body armour no longer counts");
        var plate=Make("Body Armours","+100 to maximum Life","Evasion Rating: 1200",name:"Coat");
        check(SlotChoice.Obstacle(p,plate,"Body")=="Rain allows no Body Armour. Take it off first to wear Coat.","a body armour cannot be worn below it: "+SlotChoice.Obstacle(p,plate,"Body"));
        p.Gear["Body"]=Make("Body Armours","+90 to maximum Life","Evasion Rating: 900","Old Coat","Rare","190 Dex").Raw;p.SheetDerived=false;
        check(SlotChoice.Obstacle(p,Make("Rings","+40 to maximum Life\n+30% to Cold Resistance",name:"Band"),"Ring L")=="","an item that is out of use asks for nothing: "+SlotChoice.Obstacle(p,Make("Rings","+40 to maximum Life\n+30% to Cold Resistance",name:"Band"),"Ring L"));
        p=Hero();var thief=Make("Rings","+13% to all Elemental Resistances\nCan't use other Rings",name:"Thief");
        check(HandSwap.Falls(p,thief,"Ring L")?.Name=="Worn Ring R" && HandSwap.Falls(p,thief,"Ring R")?.Name=="Worn Ring L","a ring that stands alone takes the other one off");
        p.Record("Ring L",thief,true);p.SheetDerived=false;
        check(SlotChoice.Obstacle(p,Make("Rings","+40 to maximum Life",name:"Band"),"Ring R").StartsWith("Thief allows no second ring.") && SlotChoice.Obstacle(p,Make("Rings","+40 to maximum Life\n+60% to Cold and Lightning Resistances\n+20 to Dexterity",name:"Band"),"Ring L")=="","the other slot stays closed, its own does not");
        // Resistances that stay at zero.
        p=Hero();var scale=Make("Body Armours","+43% to Fire and Cold Resistances\nYou have no Lightning Resistance","Evasion Rating: 900");
        check(Of(p,scale,"Body","Lightning res")==-75 && SlotChoice.Obstacle(p,scale,"Body")=="It keeps your Lightning Resistance at 0, now 75%.","a Resistance that is gone is an obstacle: "+SlotChoice.Obstacle(p,scale,"Body"));
        check(Ask(p,scale).Contains("Lightning Resistance stays 0, whatever the gear gives, now 75%, so that damage hits up to 4 times as hard.") && Back(p,scale).Contains("With the Equipped item: 'You have no Lightning Resistance': Lightning Resistance stays 0"),"told in both directions");
        p.Totals["Lightning res"]=-20;
        check(SlotChoice.Obstacle(p,scale,"Body")=="" && Of(p,scale,"Body","Lightning res")==20,"with less than nothing it is a gain");
        p=Hero();p.Record("Body",scale,true);
        check(!p.Totals.ContainsKey("Lightning res") && Seen(p,plate,"Body")=="","nobody knows what comes back, so nothing is claimed: "+Seen(p,plate,"Body"));
        // Spirit.
        p=Hero(Skill("Herald of Ice"),Skill("Wind Dancer"));var heart=Make("Body Armours","+1500 to maximum Life\nYou have no Spirit","Evasion Rating: 900");
        check(Of(p,heart,"Body","Spirit")==-130 && SpiritSense.Note(p,heart,"Body").StartsWith("You lose 130 Spirit and keep 0."),"all Spirit goes: "+SpiritSense.Note(p,heart,"Body"));
        check(Ask(p,heart).Contains("Spirit Body: -130 (130 -> 0).") && Back(p,heart).Contains("Spirit Body: +130 (0 -> 130).") && Back(p,heart).Contains("Spirit stays 0, now 130, so nothing that reserves Spirit can be active. Recorded skills that need it: Herald of Ice"),"and comes back in the swapped question");
        check(!SpiritSense.Worth(p,heart,"Body") && SpiritSense.Worth(p,plate,"Body")==false,"the obstacle is not told twice");
        check(SlotChoice.Obstacle(p,heart,"Body")=="It takes all your Spirit, so Herald of Ice and Wind Dancer would turn off.","buffs that turn off for good stop the item: "+SlotChoice.Obstacle(p,heart,"Body"));
        var warm=Make("Body Armours","+1500 to maximum Life\n+20% to Fire Resistance\nYou have no Spirit","Evasion Rating: 900");
        check(SlotChoice.Obstacle(p,warm,"Body")!="" && SlotChoice.Obstacle(Hero(Skill("Lightning Arrow")),warm,"Body")=="","without a buff the Spirit is free to go");
        var few=Hero(Skill("Herald of Ice"),Skill("Archmage"),Skill("Wind Dancer"));check(SlotChoice.Obstacle(few,warm,"Body")=="","buffs that cannot all be on prove nothing");
        var had=Hero(Skill("Herald of Ice"));had.Record("Body",warm,true);check(SlotChoice.Obstacle(had,Make("Body Armours","+1600 to maximum Life\n+20% to Fire Resistance\nYou have no Spirit","Evasion Rating: 900",name:"Other"),"Body")=="","what is off already does not stop the next one");
        // Skills that cannot be used.
        p=Hero(Skill("Lightning Arrow"),Skill("Herald of Ice"));var grip=Make("Rings","+40 to maximum Life\n+30% to Cold Resistance\n+15 to Dexterity\nCannot use Projectile Attacks");
        check(SlotChoice.Obstacle(p,grip,"Ring L")=="It forbids Projectile Attacks, so Lightning Arrow would stop working.","a skill that is forbidden stops the item: "+SlotChoice.Obstacle(p,grip,"Ring L"));
        check(SlotChoice.Obstacle(Hero(Skill("Seismic Cry")),grip,"Ring L")=="" && ItemFacts.Sides(grip,p.At("Ring L"),null,p,"Ring L").Losses.Contains("Cannot use Projectile Attacks"),"without such a skill it is only a line, on the side of the losses");
        // A loss for every level counts for requirements.
        p=Hero(Skill("Lightning Arrow","140 Dex"));var mask=Make("Helmets","+40 to Strength\n+40 to Dexterity\n+40 to Intelligence\n-1 to all Attributes per Level","Evasion Rating: 300",name:"Grey");
        check(Of(p,mask,"Helmet","Dex")==-70 && SlotChoice.Obstacle(p,mask,"Helmet")=="" && Ask(p,mask).Contains("Dexterity 200->170"),"40 for 70 levels is a loss of 30: "+Seen(p,mask,"Helmet"));
        p.Skills=[Skill("Lightning Arrow","180 Dex")];
        check(SlotChoice.Obstacle(p,mask,"Helmet").StartsWith("Lightning Arrow needs 180 Dexterity, 170 would be left."),"and can switch off a skill: "+SlotChoice.Obstacle(p,mask,"Helmet"));
        p=Hero();p.Record("Helmet",mask,true);
        check(p.Totals["Dex"]==170 && p.Totals["Str"]==30,"a confirmed swap keeps the totals");
        // The other ring once more.
        p=Hero();var glass=Make("Rings","Reflects opposite Ring",name:"Glass");
        check(Of(p,glass,"Ring L","Lightning res")==25 && Of(p,glass,"Ring L","Life")==50 && Rules.Own(p,glass,"Ring L","Lightning res")==25,"a mirror gives what the other ring gives: "+Seen(p,glass,"Ring L"));
        p.Record("Ring L",glass,true);p.SheetDerived=false;
        check(Rules.Own(p,p.At("Ring R"),"Ring R","Lightning res")==50,"and the other ring then counts twice");
        // Requirements.
        p=Hero(Skill("Lightning Arrow","170 Dex"));var ipse=Make("Helmets","+20 to maximum Life\nEquipment and Skill Gems have 25% increased Attribute Requirements","Evasion Rating: 300");
        check(SlotChoice.Obstacle(p,ipse,"Helmet").StartsWith("Lightning Arrow would need 213 Dexterity, you have 200."),"a quarter more is asked for: "+SlotChoice.Obstacle(p,ipse,"Helmet"));
        var vertex=Make("Rings","+30% to Cold Resistance\nSkill Gems have no Attribute Requirements",name:"Vertex");p=Hero(Skill("Lightning Arrow","195 Dex"));
        check(SlotChoice.Obstacle(p,vertex,"Ring L")=="" && SlotChoice.Obstacle(p,Make("Rings","+30% to Cold Resistance"),"Ring L")!="","gems that ask for nothing are not switched off");
        // Counted from the recorded totals. 200 Dexterity less the 15 of the ring.
        p=Hero();var ring="+30% to Cold Resistance\n+15 to Dexterity\n";
        foreach(var (line,key,value) in new[]{("2% increased Spell Damage per 10 Intelligence","Spell Damage %",20d),("1% increased Attack Speed per 20 Dexterity","Attack %",10),("10% increased Intelligence","Int",10),("10% reduced Dexterity","Dex",-20),
            ("Regenerate 2 Life per second for every 10 Intelligence","Life/s",20),("+1 to Armour per Strength","Armour",60),("Gain 13% of maximum Life as Extra maximum Energy Shield","ES",195),("Gain 5% of maximum Mana as Extra maximum Energy Shield","ES",25),
            ("Gain 40% of Maximum Mana as Armour","Armour",200),("Gain 23% of Evasion Rating as extra Armour","Armour",552),("35% of Maximum Life Converted to Energy Shield","Life",-525),("35% of Maximum Life Converted to Energy Shield","ES",525),
            ("Your maximum Energy Shield is equal to 250% of your Strength","ES",150),("Evasion Rating is increased by Uncapped Lightning Resistance","Evasion %",75),("+8% to Fire and Cold Resistances per Equipped Item with a Lightning Resistance Modifier","Fire res",8),
            ("25% increased bonuses gained from right Equipped Ring","Life",12.5),("Blood Magic","Mana",-500)}){
            var i=Make("Rings",ring+line);double got=Of(p,i,"Ring L",key);
            check(Math.Abs(got-value)<.6,$"{line} gives {value} {key}: {Seen(p,i,"Ring L")}");
        }
        check(Ask(p,Make("Rings",ring+"2% increased Spell Damage per 10 Intelligence")).Contains("'2% increased Spell Damage per 10 Intelligence': with 100 Intelligence that is '20% increased Spell Damage'."),"the model reads the result");
        p.Totals.Remove("Int");
        check(Seen(p,Make("Rings",ring+"2% increased Spell Damage per 10 Intelligence"),"Ring L")=="","without a total nothing is counted");
        // What a line says about something else leaves the totals known.
        foreach(var (line,known) in new[]{("Flammability Magnitude is doubled",true),("You have no Critical Damage Bonus",true),("Enemies in your Presence have -25% to Fire Resistance",true),("Damage Penetrates 10% Elemental Resistances",true),
            ("You take Fire Damage instead of Physical Damage from Bleeding",true),("25% increased bonuses gained from left Equipped Ring",false),("100% increased effect of Socketed Runes",false),("Modifiers to Maximum Block Chance instead apply to Maximum Resistances",false),
            ("Can have 3 additional Instilled Modifiers",false),("Only Runes can be Socketed in this item",false)}){
            var i=Make("Rings","+35% to Cold Resistance\n"+line);p=Hero();
            check(Ask(p,i).Split('\n').First(x=>x.StartsWith("Sheet Ring L",StringComparison.Ordinal)).Contains("Cold Resistance ?")!=known,line+(known?" moves no total":" may move a total"));
        }
        p=Hero();check(Ask(p,Make("Rings",ring+"25% increased bonuses gained from right Equipped Ring")).Contains("gives once more, about +"),"a share of the other ring is told in numbers");
        // A penalty for the damage of the weapon itself belongs to its DPS.
        var quill=Make("Bows","40% less Attack Damage","Physical Damage: 10-30\nCritical Hit Chance: 5.00%\nAttacks per Second: 2.00",name:"Rain");
        check(Math.Abs(quill.Rate-24)<.01 && Make("Bows","+5 to Dexterity","Physical Damage: 10-30\nCritical Hit Chance: 5.00%\nAttacks per Second: 2.00").Rate==40,"40% less Attack Damage is in the Weapon DPS: "+quill.Rate);
        // Taking such a line off is the same with the other sign.
        p=Hero();p.Record("Ring L",Make("Rings",ring+"2% increased Spell Damage per 10 Intelligence",name:"Old"),true);
        check(Of(p,Make("Rings",ring+"+5 to maximum Life"),"Ring L","Spell Damage %")==-20,"what goes is a loss");
        // Conditions.
        p=Hero();var cold=Make("Belts","+30 to maximum Life\n40% increased Movement Speed while Sprinting\nRegenerate 3% of maximum Life per second while on Low Life");
        sent=Ask(p,cold);back=Back(p,cold);
        check(sent.Contains("Not always Belt.") && sent.Contains("Candidate: '40% increased Movement Speed while Sprinting' (only while running without using a skill); 'Regenerate 3% of maximum Life per second while on Low Life' (only at 35% Life or less).") &&
            back.Contains("Equipped: '40% increased Movement Speed while Sprinting'"),"lines with a condition say when they work");
        var rare=Make("Belts","+30 to maximum Life\n40% increased Movement Speed while Sprinting",rarity:"Rare");
        check(!Ask(p,rare).Contains("Not always "),"two Rares are asked as before");
        check(Rules.When("+5 to maximum Life")=="" && Rules.When("Regenerate 5% of maximum Life per second")=="","a plain line has no condition");
        check(Rules.Costs("Cannot use Warcries") && !Rules.Costs("Cannot be Light Stunned") && !Rules.Costs("You have no Accuracy Penalty at Distance"),"what protects is no loss");
        check(Rules.When("Targets you Fully Armour Break count as on Full Life")=="" && Rules.When("second if you have used a Life Flask Recently")=="","a condition of others or half a line is left out");
        // Every Unique, worn and offered, in both languages. A sentence of the card is never cut short and no number is odd.
        var bad=new List<string>();int told=0,counted=0,closed=0;p=Hero(Skill("Lightning Arrow","140 Dex"),Skill("Herald of Ice"));
        foreach(string text in UniqueTests.Texts(Path.Combine(AppContext.BaseDirectory,"Corpus","uniques.data"))){
            var i=Reader.Parse(text);
            foreach(string slot in Slots.For(i.Kind).Where(s=>p.At(s)!=null)){
                try{
                    var there=Rules.Changes(p,i,slot);string a=Rules.Context(p,i,slot),b=Rules.Context(p,i,slot,true);
                    if(a!="")told++;if(there.Length>0)counted++;if(Rules.Closes(i,slot)!="")closed++;
                    if(a.Length>2400 || (a=="")!=(b=="") || a.Replace("Candidate","#").Replace("Equipped item","#").Replace("Equipped","#").Length!=b.Replace("Candidate","#").Replace("Equipped item","#").Replace("Equipped","#").Length)bad.Add(i.Name+": "+a);
                    if(there.Any(x=>double.IsNaN(x.Delta) || double.IsInfinity(x.Delta) || Math.Abs(x.Delta)>20000))bad.Add(i.Name+": "+Seen(p,i,slot));
                    ItemFacts.Sides(i,p.At(slot),HandSwap.Falls(p,i,slot),p,slot);SlotChoice.Obstacle(p,i,slot);
                    var q=Hero(Skill("Lightning Arrow","140 Dex"));q.Record(slot,i,true);q.SheetDerived=false;
                    var plainItem=Make(worn[slot].Kind,worn[slot].Mods,worn[slot].Shown,"Back","Rare");
                    Rules.Changes(q,plainItem,slot);Rules.Context(q,plainItem,slot);SlotChoice.Obstacle(q,plainItem,slot);
                }catch(Exception e) when(e is not OutOfMemoryException){bad.Add(i.Name+" in "+slot+": "+e.GetType().Name+" "+e.Message+e.StackTrace?.Split('\n')[0]);}
            }
        }
        check(bad.Count==0,$"every Unique can be told and counted ({told} told, {counted} counted, {closed} closing a slot)"+string.Concat(bad.Take(5).Select(x=>"\n"+x)));
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        check(Words.Falls(p,rain,"Helmet","Eski Zırh")=="Eski Zırh bununla takılamaz." && Words.ResistanceGone([("Fire Resistance",75),("Cold Resistance",68)])=="Fire ve Cold Resistance değerini 0'da tutar, şu an %75 ve %68." && Words.ResistanceGone([("Lightning Resistance",75)])=="Lightning Resistance değerini 0'da tutar, şu an %75.","in Turkish as well");
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
}
