using Lens;
static class EnduranceTests {
    static Item Make(string kind,string mods,string name="Next",string shown="",string rarity="Rare")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}Item Level: 60\n--------\n{mods}");
    static Profile Hero(bool full=false){
        var p=new Profile{Name="Hero",Class="Sorceress",Plan=Profile.Plans[3],Level=60,SheetLevel=60,SheetAt=DateTimeOffset.UtcNow};
        p.Record("Ring L",Make("Rings","+40 to maximum Life\n+20% to Fire Resistance","Old Ring"));
        if(full){
            foreach(string slot in LiveBuild.SlotsFor(p).Where(s=>s!="Ring L" && !s.StartsWith("Off")))
                p.Record(slot,Make(Slots.All.Contains(slot)?slot switch{"Body"=>"Body Armours","Ring R"=>"Rings","Belt"=>"Belts","Amulet"=>"Amulets","Helmet"=>"Helmets","Gloves"=>"Gloves","Boots"=>"Boots",_=>"Wands"}:"",
                    "+10 to maximum Mana","Worn "+slot,slot is "Body" or "Helmet" or "Gloves" or "Boots"?"Energy Shield: 100":""));
        }
        foreach(string k in Item.Res)p.Totals[k]=k=="Chaos res"?0:50;
        p.Totals["Life"]=2000;p.Totals["ES"]=full?800:0;p.SheetDerived=false;
        return p;
    }
    static bool Near(double a,double b)=>Math.Abs(a-b)<.5;
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
        var p=Hero();
        Endurance Of(Item i,string key,string slot="Ring L")=>Endurance.For(p,i,slot).Single(x=>x.Key==key);
        // 2000 / (1 - 50%) = 4000. After: 2060 / (1 - 40%) = 3433.
        var swap=Make("Rings","+100 to maximum Life\n+10% to Fire Resistance");
        check(Near(Of(swap,"Fire res").Before,4000) && Near(Of(swap,"Fire res").After,2060/.6) && Near(Of(swap,"Cold res").After,4120),"the hit follows Life and Resistance");
        check(Endurance.Weakest(Endurance.For(p,swap,"Ring L")) is {Name:"Fire",Text:"≈4,000 → 3,430"},"the weakest element after the swap is named");
        check(Endurance.Weakest(Endurance.For(p,Make("Rings","+45 to maximum Life\n+20% to Fire Resistance"),"Ring L"))==null,"a change within the error is not shown");
        check(Near(Of(Make("Rings","+40 to maximum Life\n+20% to Fire Resistance\n+30 to Strength\n+30% to Cold Resistance"),"Cold res").After,2060/.25),"30 Strength are 60 Life, and the cap holds");
        // An allocated passive can raise Life by an amount nobody wrote on the item.
        Endurance[] Oiled(string passive)=>Endurance.For(p,Make("Rings","+100 to maximum Life\n+10% to Fire Resistance\nAllocates "+passive+" (enchant)"),"Ring L");
        check(Oiled("Pure Power").Length>0 && Oiled("Chakra of Life").Length==0 && Oiled("Cooked").Length==0,"no estimate beside a passive that changes Life or Energy Shield");
        // The details call an element the weakest only when it was that before and clearly stays it.
        check(Endurance.Still([new("Fire res",3750,6000),new("Cold res",5000,5000),new("Lightning res",3570,3570),new("Chaos res",2000,2000)]) is {Name:"Lightning"},"the element that was the weakest and stays it is named");
        check(Endurance.Still([new("Fire res",8160,8320),new("Cold res",8160,8320),new("Lightning res",4250,8320)])==null,"an element that another one only catches up with is not the weakest");
        check(Endurance.Still([new("Fire res",3000,6000),new("Cold res",5000,5000),new("Lightning res",3570,3570)])==null,"nor is it still the weakest when another one was weaker before");
        p.Totals["Fire res"]=90;
        check(Near(Of(Make("Rings","+40 to maximum Life\n+10% to Fire Resistance\n+30% to Cold Resistance"),"Fire res").After,2000/.25),"Resistance above the cap does not count");
        check(Near(Of(Make("Rings","+40 to maximum Life\n+20% to Fire Resistance\n+2% to Maximum Fire Resistance\n+30% to Cold Resistance"),"Fire res").After,2000/.23),"a higher maximum counts");
        p=Hero();p.Totals["Life"]=1;p.Totals["ES"]=0;
        check(Endurance.For(p,swap,"Ring L").All(x=>x.Key!="Chaos res" && x.After<=x.Before),"with one Life the ring adds none, and Chaos does no harm");
        // The gear gives 400, the sheet says 800, so every point counts twice.
        p=Hero(true);
        var robe=Make("Body Armours","+10 to maximum Mana",shown:"Energy Shield: 200");
        check(Near(Of(robe,"Fire res","Body").Before,5600) && Near(Of(robe,"Fire res","Body").After,6000) && Near(Of(robe,"Chaos res","Body").After,2500),"Energy Shield is scaled like the sheet, Chaos removes it twice as fast");
        p.Gear.Remove("Boots");
        check(Endurance.For(p,robe,"Body").Length==0,"with a missing piece the scale is unknown");
        p=Hero();
        check(Endurance.For(p,Make("Rings","+100 to maximum Life\nLife is doubled while you stand still"),"Ring L").Length==0,"an unread line about Life leaves it open");
        p.Totals.Remove("Life");
        check(Endurance.For(p,swap,"Ring L").Length==0,"without Life there is no number");
        // Carried over a confirmed swap, dropped by a new sheet and restored by undo.
        p=Hero();
        check(p.Sync("Ring L",swap,false) && !p.Totals.ContainsKey("Life") && p.Carried["Life"]==2060 && Endurance.Pool(p) is {Life:2060},"a confirmed swap carries the estimate on");
        check(Endurance.For(p,Make("Rings","+40 to maximum Life\n+20% to Fire Resistance","Third"),"Ring L").Length==4,"the next item is judged with it");
        check(p.Revert() && p.Carried.Count==0 && p.Totals["Life"]==2000,"undo brings the sheet back");
        string before=ReviewLog.BuildKey(p);p.Carried["Life"]=5;check(before!=ReviewLog.BuildKey(p),"the estimate belongs to the build a verdict was made for");p.Carried.Clear();
        p.Record("Ring L",null);check(p.Carried.Count==0,"an empty slot ends the estimate");
        p=Hero();p.Level=70;check(Endurance.For(p,swap,"Ring L").Length==0,"a sheet from ten levels ago is too old");
        p=Hero();string text=new UniversalRequest(p,new State{UseApi=true,ProviderId="google"},DecisionModel.Id,[swap]).Prompt.Replace("\\u003E",">");
        check(text.Contains("Largest single hit survived Ring L, estimated from Life, Energy Shield and Resistances: Fire 4000 -> 3430, Cold 4000 -> 4120"),"the model reads the same numbers");
        Notes(check,swap);
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
    static LootReply Ask(Profile p,Item item,double yes){
        var s=new State{UseApi=true,ProviderId="google",ReplyLanguage="en",UiLanguage="en"};
        string body=System.Text.Json.JsonSerializer.Serialize(new{decision=new{choice=yes>.5?"EQUIP":"KEEP",probabilities=new Dictionary<string,double>{["EQUIP"]=yes,["KEEP"]=1-yes}},
            slot=new{choice="Ring_L",probabilities=new{Ring_L=.95}}});
        return new UniversalRequest(p,s,DecisionModel.Id,[item]).Read(p,s,DecisionModel.Id,body).Single();
    }
    static void Notes(Action<bool,string> check,Item item){
        string folder=Path.Combine(Path.GetTempPath(),"affixary-wrong-"+Guid.NewGuid().ToString("N"));
        try{
            var calls=new WrongCalls(folder);var p=Hero();p.Name="Secret Name";p.Notes="private note";
            check(calls.Count==0 && !Directory.Exists(folder),"looking for records creates nothing");
            var reply=Ask(p,item,.2);
            check(calls.Add(WrongCall.From(p,item,reply,true)) && calls.Count==1 && !File.ReadAllText(calls.FilePath).Contains("Secret Name") && !File.ReadAllText(calls.FilePath).Contains("private note"),"a record holds no name and no note");
            var back=WrongCalls.Read(calls.FilePath)![0];
            check(back.Verdict==reply.Verdict && back.Item==item.Raw && back.Wrong=="VERDICT" && ReviewLog.BuildKey(back.Hero()) is {Length:>0},"it reads back");
            var again=Ask(back.Hero(),back.Candidate(),.2);
            check(again.Verdict==reply.Verdict && again.Gains==reply.Gains && again.Losses==reply.Losses && Endurance.For(back.Hero(),back.Candidate(),back.Slot).Length==4,"the same question can be asked again");
            check(calls.Add(WrongCall.From(p,item,reply,false)) && WrongCalls.Read(calls.FilePath) is [{Wrong:"TEXT"}],"the same verdict stays one record, the later choice counts");
            for(int i=0;i<WrongCalls.Limit+3;i++)calls.Add(back with{Level=i+100});
            check(calls.Count==WrongCalls.Limit && WrongCalls.Read(calls.FilePath)![0].Level==WrongCalls.Limit+102,"the oldest records make room");
            File.WriteAllText(calls.FilePath,"{ broken");
            check(calls.Count==null && !calls.Add(back) && File.ReadAllText(calls.FilePath)=="{ broken","a file that cannot be read is never overwritten");
            // What the player wrote on an item, a price for example, stays out. Records from before are cleaned with the next one.
            calls.Clear();
            Item Priced(string raw,string note)=>Reader.Parse(raw+"\n--------\nNote: "+note);
            var worn=p.At(back.Slot)!;p.Record(back.Slot,Priced(worn.Raw,"~price 3 worn"));var next=Priced(item.Raw,"~price 9 next");
            File.WriteAllText(calls.FilePath,System.Text.Json.JsonSerializer.Serialize(new[]{back with{Level=7,Item=item.Raw+"\n--------\nNote: ~price 5 old",Gear=new(){["Boots"]=worn.Raw+"\n--------\nNote: ~price 6 old"}}}));
            var noted=Ask(p,next,.2);noted=noted with{With=new("Boots","Other",item.Raw+"\n--------\nNote: ~price 4 with")};
            check(calls.Add(WrongCall.From(p,next,noted,true)) && calls.Count==2 && !File.ReadAllText(calls.FilePath).Contains("~price"),"a record holds nothing the player wrote on an item");
            check(WrongCalls.Read(calls.FilePath)![0].Candidate().Name==item.Name,"and is still readable without it");
            check(calls.Clear() && calls.Count==0 && Directory.GetFiles(folder).Length==0,"records can be deleted and leave nothing behind");
        }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
    // What the current rules make of the verdicts a player called wrong. The model's old answer is given again, nothing is sent.
    internal static void Replay(string path){
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        if(WrongCalls.Read(path) is not {} rows){Console.WriteLine("The file cannot be read.");return;}
        foreach(var c in rows){
            var p=c.Hero();var item=c.Candidate();
            Console.WriteLine($"## {c.When:dd.MM HH:mm} {c.App} {c.Wrong}\n{item.Name} -> {c.Slot}, said {c.Verdict} {c.Certainty:0.00}{(c.Counted?" counted":"")}\n  {c.Reason} {c.Guard}\n  + {c.Gains}\n  - {c.Losses}{(c.With==""?"":$"\n  with {c.WithSlot}\n  {c.With.Replace("\r","").Replace("\n","\n  ")}")}");
            foreach(var x in Compare.All(p,item))Console.WriteLine($"  local {x.Slot}: {x.Verdict} {x.Gap:+0.0;-0.0} {x.Reason}");
            Console.WriteLine(new UniversalRequest(p,new State{UseApi=true,ProviderId="google",ReplyLanguage="tr"},DecisionModel.Id,[item]).Prompt.Replace("\\r\\n","\n  ")+"\n");
        }
    }
}
