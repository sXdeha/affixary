using Lens;
// The expected numbers are worked out by hand from the formulas, not taken from the application.
static class DefenceTests {
    static Item Make(string kind,string shown,string mods="+10 to maximum Mana",string name="Next",string rarity="Rare")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(int evasion=0,int armour=0){
        var p=new Profile{Name="Hero",Class="Ranger",Plan=Profile.Plans[1],Level=80,SheetLevel=80,SheetAt=DateTimeOffset.UtcNow};
        foreach(string slot in LiveBuild.SlotsFor(p).Where(s=>!s.StartsWith("Off ")))
            p.Record(slot,Make(slot switch{"Body"=>"Body Armours","Ring L" or "Ring R"=>"Rings","Belt"=>"Belts","Amulet"=>"Amulets","Main I"=>"Bows","Helmet"=>"Helmets",_=>slot},
                slot=="Body"?"Evasion Rating: 993":slot=="Helmet"?"Armour: 1000":"",name:"Worn "+slot));
        foreach(string k in Item.Res)p.Totals[k]=50;
        p.Totals["Life"]=2000;p.Totals["ES"]=0;
        if(evasion>0)p.Totals["Evasion"]=evasion;if(armour>0)p.Totals["Armour"]=armour;
        p.SheetDerived=false;return p;
    }
    static bool Near(double a,double b,double by=.0006)=>Math.Abs(a-b)<by;
    static string Prompt(Profile p,Item i)=>new UniversalRequest(p,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[i]).Prompt.Replace("\\u003E",">").Replace("\\u002B","+");
    static string Back(Profile p,Item i){
        var s=new State{UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en"};
        return new UniversalRequest(p,s,DecisionModel.Id,[i]).Mirror(p,DecisionModel.Id,0,null)!.Value.Body;
    }
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        // Level 80: Accuracy 1964, a usual hit 334. 0.95 * 2000 / (2000 + 7856) = 19.28%. 3340 / (3340 + 3340) = 50%.
        check(Near(Defence.Evades(2000,80),.1928) && Near(Defence.Absorbs(3340,334),.5),"both formulas");
        check(Defence.Evades(1e9,80)<=.95 && Defence.Absorbs(1e9,334)==.9 && Defence.Evades(0,80)==0 && Defence.Absorbs(0,334)==0 && Defence.Evades(500,0)>0 && Defence.Evades(500,200)>0,"caps, nothing and odd levels");
        check(Defence.Absorbs(3000,100)>Defence.Absorbs(3000,1000) && Defence.Evades(3000,60)>Defence.Evades(3000,90),"Armour is weaker against a big hit, Evasion against a higher level");
        // The gear gives 1000 Evasion with the seven everybody has, the sheet says 2000, so a new 1993 counts double as well.
        var p=Hero(2000,1500);var coat=Make("Body Armours","Evasion Rating: 1993");
        var row=Defence.For(p,coat,"Body").Single();
        check(row is {Key:"Evasion",Better:true} && Near(row.Before,2000) && Near(row.After,4000) && Near(row.Then,.95*4000/11856),"passives count for the new item too");
        check(row.Text=="evades ~19% → 32%","the share is shown");
        var plate=Make("Body Armours","Armour: 1000");
        var both=Defence.For(p,plate,"Body");
        check(both.Length==2 && !both[0].Better && Near(both[0].After,14) && both[1].Better && Near(both[1].Before,1500) && Near(both[1].After,3000),"Evasion goes and Armour comes");
        string sent=Prompt(p,plate);
        check(sent.Contains("Evasion Body: about 2000 -> 14. A usual enemy at Level 80 misses 19% -> 0% of all its hits") && sent.Contains("Armour Body: about 1500 -> 3000. It takes 31% -> 47% off a usual Physical hit at Level 80"),"the model reads what both are worth");
        // Physical: (1-.4732)... worked out: arrives (1-.19278)*(1-.30992)=.55707 before, (1-.00169)*(1-.47319)=.52592 after, +6%. The rest only loses Evasion, -19%.
        check(sent.Contains("6% longer against Physical, 19% shorter against Fire, 19% shorter against Cold, 19% shorter against Lightning, 19% shorter against Chaos."),"and how long the character lasts against each kind "+string.Join(" | ",sent.Split("\\n").Where(l=>l.Contains("Survival ") || l.Contains("Largest"))));
        check(Prompt(p,Make("Body Armours","Energy Shield: 400")).Contains("11% shorter against Chaos"),"the first Energy Shield counts "+string.Join(" | ",Prompt(p,Make("Body Armours","Energy Shield: 400")).Split("\\n").Where(l=>l.Contains("Survival "))));
        // The question with both items swapped says the opposite about the same character.
        string back=Back(p,plate).Replace("\\u003E",">").Replace("\\u002B","+");
        check(back.Contains("Evasion Body: about 14 -> 2000.") && back.Contains("Armour Body: about 3000 -> 1500.") && back.Contains("6% shorter against Physical, 24% longer against Fire"),"both directions agree");
        // Carried on by a confirmed swap, gone with undo.
        p=Hero(2000,1500);
        check(p.Sync("Body",plate,false) && !p.Totals.ContainsKey("Evasion") && p.Carried["Armour"]==3000 && p.Carried["Evasion"]==14,"a confirmed swap keeps what is known");
        check(Defence.For(p,Make("Body Armours","Armour: 2000",name:"Third"),"Body").Single() is {Key:"Armour"} third && Near(third.After,4500,1),"and the next item is judged with it");
        check(p.Revert() && p.Carried.Count==0 && p.Totals["Evasion"]==2000,"undo brings the sheet back");
        // Without a sheet the gear alone is counted. A missing piece, an unread line or a rating a passive takes away leave it open.
        p=Hero();check(Defence.For(p,coat,"Body").Single() is var bare && Near(bare.Before,1000) && Near(bare.After,2000) && Prompt(p,coat).Contains("Evasion Body: about 1000 -> 2000."),"the gear alone is the least the character has");
        check(p.Sync("Body",coat,false) && !p.Carried.ContainsKey("Evasion"),"what no sheet said is not carried on");
        p=Hero(2000,1500);p.Gear.Remove("Boots");check(Defence.For(p,coat,"Body").Length==0 && !Prompt(p,coat).Contains("A usual enemy"),"a missing piece leaves it open");
        p=Hero(2000,1500);check(Defence.For(p,Make("Body Armours","Evasion Rating: 1993","Evasion Rating is doubled while you stand still"),"Body").Length==0,"an unread line about it leaves it open");
        p=Hero(2000,100);check(Defence.For(p,plate,"Body").All(d=>d.Key=="Evasion"),"a passive that takes Armour away is not ignored");
        p=Hero(2000,1500);check(Defence.For(p,Make("Body Armours","Evasion Rating: 1010"),"Body").Length==0,"a change within the error is not shown");
        // A rating the gear hardly gives stays what the sheet says.
        p=Hero(2000,1500);p.Record("Helmet",Make("Helmets","",name:"Bare"));p.Carried.Clear();p.Totals["Evasion"]=2000;p.Totals["Armour"]=500;p.Totals["Life"]=2000;
        check(Defence.For(p,Make("Helmets","Armour: 1000",name:"Iron"),"Helmet").Single() is {Before:500,After:1500},"Armour from elsewhere is kept");
        // Off armour an increase counts for all of it.
        p=Hero(2000,1500);var ring=Make("Rings","","40% increased Evasion Rating",name:"Loop");
        if(ring["Evasion %"]==40)check(Defence.For(p,ring,"Ring L").Single() is {} global && Near(global.After,2400),"an increase on a ring counts for all of the gear");
        else check(false,"the ring is read");
        // The order on the card: 500 Evasion are much at Level 30 and little at Level 90.
        string First(int level){var h=Hero(1000);h.Level=h.SheetLevel=level;return ItemFacts.Sides(Make("Body Armours","Evasion Rating: 1493","+10 to maximum Mana\n+40 to maximum Life"),h.At("Body"),null,h,"Body").Gains;}
        check(First(30).StartsWith("500 Evasion") && First(90).StartsWith("40 Life"),"a rating is weighed by what it does "+First(30)+" / "+First(90));
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});check(row.Text=="kaçınma ~19% → 32%","Turkish");
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
}
