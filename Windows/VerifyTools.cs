#if VERIFY_UI
using System.Text.Json;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;
namespace Lens;
// 1.14.0. Vendor search, Resistances after a swap, modifier tiers and the build code, on real windows. A session under test keeps copied text to itself, so the clipboard stays as it is.
internal static class VerifyTools {
    static string Gear(string kind,string name,string shown,string mods)=>$"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{shown}\n--------\nItem Level: 82\n--------\n{mods}";
    internal static void Run(string folder,Action<bool,string> check){
        VerifyGuide.Run(folder,check);
        Start(folder,check);
        foreach(string lang in new[]{"tr","en"}){
            string dir=Path.Combine(folder,"tools-"+Guid.NewGuid().ToString("N"));
            using(var app=Showcase.Make(dir)){
                app.S.UiLanguage=app.S.ReplyLanguage=lang;Words.Apply(app.S);
                var p=app.P;
                Search(folder,app,check,lang);
                Notes(folder,app,check,lang);
                var gloves=Reader.Parse(Gear("Gloves","Ember Grip","Evasion Rating: 120","+44% to Fire Resistance\n+4% to Cold Resistance\n+31 to maximum Life"));
                var junk=Reader.Parse(Gear("Rings","Lost Loop","Quality: +0%","+44% to Fire Resistance\n+43% to Lightning Resistance\n+9 to Strength"));
                LootReply Card(Item item,string slot,string verdict,int at)=>new(item.Name,verdict,"","+44% Fire Resistance, +31 Life","10% Attack Speed"){Slot=slot,Candidate=at,RequestId=Guid.NewGuid().ToString("N"),Route=app.Route,Milliseconds=500,Certainty=.86};
                var take=Card(gloves,"Gloves","TAK",1);
                var leave=Card(junk,"Ring R","KORU",2) with{Out=Disposal.For(junk,true,false)};
                app.TestSuggest([gloves,junk],[take,leave]);
                Decision(folder,app,check,lang,take,leave);
                Sense(folder,app,check,lang);
                Guards(folder,app,check,lang);
                Hits(folder,app,check,lang);
                Pairs(folder,check,lang);
                Code(folder,app,check,lang);
            }
        }
    }
    // The record is read beside the first work of the window. What comes back, and what goes wrong, has to be the same as when it is read alone.
    static void Start(string folder,Action<bool,string> check){
        string dir=Path.Combine(folder,"start-"+Guid.NewGuid().ToString("N"));using(Showcase.Make(dir))MotionRecorder.Seed(dir);
        Store? store=null;string alone=JsonSerializer.Serialize(new Store(dir).Load()),beside=JsonSerializer.Serialize(Opening.Read(()=>(store=new Store(dir)).Load()));
        check(alone==beside && alone.Length>2000 && store is{IsFresh:false},$"a record read beside the first work of the window is the same record {alone.Length}");
        File.WriteAllText(Path.Combine(dir,"profiles.json"),"{ not a record");
        string Told(Func<State> read){try{read();return "nothing";}catch(Exception e){return e.GetType().Name+" "+e.Message;}}
        string first=Told(()=>new Store(dir).Load()),second=Told(()=>Opening.Read(()=>new Store(dir).Load()));
        check(first==second && first!="nothing",$"and a broken one is told in the same words: {second}");
        // The wish for the fast cores ends by itself, and a long one is not cut by a short one that follows.
        Haste.Rest();bool? before=Haste.TestFast;Haste.For(700);Haste.For(50);bool? during=Haste.TestFast;Thread.Sleep(250);bool? still=Haste.TestFast;
        long limit=Environment.TickCount64+4000;while(Haste.TestFast==true && Environment.TickCount64<limit)Thread.Sleep(20);
        check(before is null || before==false && during==true && still==true && Haste.TestFast==false,$"the fast cores are asked for only for a moment {before} {during} {still} {Haste.TestFast}");
    }
    static void Search(string folder,Session app,Action<bool,string> check,string lang){
        using(var home=new Home(app,5)){
            home.TestSize(1010,680);home.TestOpen(5);
            var button=home.TestBody.Controls.OfType<ActionButton>().Single(b=>b.AccessibleName==Words.SearchCopy);
            check(button.Kind=="primary" && home.TestBody.Controls.OfType<ActionButton>().Count(b=>b.Kind=="primary")==1,"the gaps page has one main button "+lang);
            var want=VendorSearch.For(app.P,BuildHealth.Analyze(app.P))!;
            check(home.TestBody.Painted.Contains(Words.SearchWants(want.Wants)),"it says what will light up "+lang);
            var health=BuildHealth.Analyze(app.P);
            string[] told=[..health.Report.Priorities.Select(row=>health.Guidance(app.P,row).Why),..health.Report.Defences.Where(r=>r.Missing>0).Select(r=>Words.PointsShort2(ChatDraft.StatName(r.Name),r.Total,r.Missing))];
            var twice=health.Findings.Where(f=>f.Score>=Finding.Problem && told.Contains(f.Summary)).ToArray();
            check(twice.Length>0 && !twice.Any(f=>home.TestBody.Painted.Contains(f.Summary)),$"the bars and the slots tell their problem once {lang} {twice.Length}");
            check(health.Target=="" || home.TestBody.Painted.Count(t=>t.Contains(health.Target))==1,"the next target is told once, not again in the list "+lang);
            button.Exercise();
            check(home.TestCopied==want.Text && home.TestBody.Painted.Contains(Words.SearchCopied),"a press copies the search and says where to paste it "+lang);
            home.RefreshPage();
            check(!home.TestBody.Painted.Contains(Words.SearchCopied),"the note is shown once "+lang);
        }
        foreach(bool small in new[]{false,true}){
            app.S.CompactView=small;
            using var home=new Home(app,5);home.Preview(Path.Combine(folder,$"tools-search-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,5,0);
        }
        app.S.CompactView=false;
    }
    static void Decision(string folder,Session app,Action<bool,string> check,string lang,LootReply take,LootReply leave){
        foreach(bool cached in new[]{false,true})using(var pop=new Popup(app,null,"GPT  /  ",[take with{Cached=cached,Milliseconds=1200}]){TestOffscreen=true}){
            pop.TestPicture(96).Dispose();if(!pop.Expanded)pop.ToggleDetails();pop.TestPicture(96).Dispose();
            check(pop.TestPainted.Any(t=>t.Contains((take with{Milliseconds=1200}).Timing))!=cached,$"only an answer that was waited for shows its time {lang} {cached}");
        }
        foreach(var (card,name) in new[]{(take,"take"),(leave,"leave")}){
            foreach(bool open in new[]{false,true}){
                using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
                pop.TestPicture(96).Dispose();if(pop.Expanded!=open)pop.ToggleDetails();
                using var shot=pop.TestPicture(open?120:96);
                shot.Save(Path.Combine(folder,$"tools-panel-{name}-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
                var seen=pop.TestPainted;
                if(card==take)check(seen.Contains("62% → 106%"),"the panel shows the Resistance after the swap "+lang+open);
                if(card==leave)check(seen.Contains(Words.TopRolls(ModTiers.Strong(app.ItemForDisplay(leave)!)))==open,"the open card names the top rolls "+lang+open);
                check(seen.Contains(Words.TierHeading)==open,"tiers appear only when the card is opened "+lang+name+open);
            }
        }
        for(int i=0;i<2;i++){
            if(i==1)app.Replies.Reverse();
            using var home=new Home(app,0);
            home.PageCheck=(body,_)=>check(i==0?body.Painted.Contains("62% → 106%"):body.Painted.Any(t=>t.StartsWith(Words.TopRolls([]),StringComparison.Ordinal)),"the window shows the same as the panel "+lang+i);
            home.Preview(Path.Combine(folder,$"tools-home-{i}-{lang}.png"),1010,680,0,0);
            using var all=new Home(app,0);
            all.PageCheck=(body,_)=>{
                check(!body.Painted.Contains(Words.TierHeading),"the window hides the tiers until asked "+lang+i);
                body.Controls.OfType<ActionButton>().First(b=>b.Text.StartsWith(lang=="en"?"All changes":"Tüm farklar",StringComparison.Ordinal)).Exercise();
                check(all.TestBody.Painted.Contains(Words.TierHeading),"all changes list the tiers "+lang+i);
            };
            all.Preview(Path.Combine(folder,$"tools-all-{i}-{lang}.png"),1010,680,0,0);
        }
    }
    // Answers by the item that is asked about and by the totals in that question, which is all a model learns about the other slots.
    internal sealed class Oracle(Func<string,string,double> yes):HttpMessageHandler{
        internal int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken stop){
            Calls++;
            using var body=JsonDocument.Parse(await message.Content!.ReadAsStringAsync(stop));
            string text=body.RootElement.GetProperty("input").GetString()!.Replace("\r","");
            int at=text.LastIndexOf("Candidate @1",StringComparison.Ordinal);
            double sure=yes(text[at..].Split("Rarity: Rare\n")[1].Split('\n')[0].Split("\\n")[0],text[..at]);
            object odds=new{choice=sure>.5?"EQUIP":"KEEP",probabilities=new{EQUIP=sure,KEEP=1-sure}};
            object answers=body.RootElement.GetProperty("questions").TryGetProperty("slot",out _)?new{decision=odds,slot=new{choice="Ring_L",probabilities=new{Ring_L=.95,Ring_R=.05}}}:new{decision=odds};
            return new(System.Net.HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{answers}))};
        }
    }
    // 1.16.0. Two finds worn at once, through the real session with a played model.
    static void Pairs(string folder,Action<bool,string> check,string lang){
        Item Make(string kind,string name,string mods)=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{(kind=="Boots"?"Evasion Rating: 120\n--------\n":"")}Item Level: 62\n--------\n{mods}");
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google",UiLanguage=lang,ReplyLanguage=lang};
        Words.Apply(state);
        var p=state.Active;p.Name="Maren";p.Class="Ranger";p.Ascendancy="Deadeye";p.Plan=Profile.Plans[2];p.Level=p.SheetLevel=62;p.SheetAt=DateTimeOffset.UtcNow;
        p.Record("Ring L",Make("Rings","Old Loop","+40 to maximum Life\n+30% to Fire Resistance"));
        p.Record("Ring R",Make("Rings","Other Loop","+90 to maximum Life\n+30% to Cold Resistance"));
        p.Record("Boots",Make("Boots","Old Walk","+45 to maximum Life\n+20% to Cold Resistance\n20% increased Movement Speed"));
        foreach(string k in Item.Res)p.Totals[k]=k=="Chaos res"?-10:75;
        p.Totals["Lightning res"]=58;p.Totals["Life"]=2040;p.SheetDerived=false;
        var ring=Make("Rings","Bright Loop","+95 to maximum Life\n+34% to Lightning Resistance\nAdds 5 to 9 Physical Damage to Attacks");
        var boots=Make("Boots","Storm Stride","+30 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed");
        // The model leaves each one alone and takes each one beside the other. The worn item is asked about with the opposite answer.
        static bool Booted(string text)=>text.Contains("Fire Resistance 107%") || text.Contains("Fire Resistance 77%");
        static bool Ringed(string text)=>text.Contains("Lightning Resistance 92%");
        var oracle=new Oracle((name,worn)=>name switch{"Bright Loop"=>Booted(worn)?.8:.3,"Storm Stride"=>Ringed(worn)?.75:.35,
            "Old Loop"=>Booted(worn)?.2:.7,_=>Ringed(worn)?.25:.65});
        using var client=new HttpClient(oracle);string clip="";
        using var app=new Session(new Store(Path.Combine(folder,"pairs-"+Guid.NewGuid().ToString("N"))),state,()=>clip){TestBridge=true};
        app.Capture.PreviewListening();app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false);app.LoadRoute();app.Simulation=client;
        if(!app.AutoAsk)app.ToggleAsk();
        LootReply Copy(Item item){
            clip=item.Raw;app.AutoInspect(null);app.Queue.ClearWaiting();
            if(!app.TryCache([item])){
                app.Queue.Add(item,0,false);var work=app.SimulateRequest(app.Queue.Take(1,false));
                long until=Environment.TickCount64+5000;while(!work.IsCompleted && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(2);}
                work.GetAwaiter().GetResult();
            }
            return app.Replies.Single();
        }
        var alone=Copy(boots);
        check(alone is {Verdict:"KORU",With:null} && oracle.Calls==2,"boots alone stay off with the usual two questions "+lang+" "+alone.Verdict+oracle.Calls);
        string before=ReviewLog.BuildKey(app.P);
        var both=Copy(ring);
        check(both is {Verdict:"TAK",With:{Slot:"Boots",Name:"Storm Stride",Later:false}} && oracle.Calls==8,"the ring is worn together with the boots copied before it "+lang+" "+both.Verdict+oracle.Calls);
        check(ReviewLog.BuildKey(app.P)==before && !app.Confirmable(both) && LensCue.For(both,ring,"Dex").Text==Words.EquipTogether,"nothing is recorded, and one key cannot confirm two items "+lang);
        app.ClearConversation();app.LoadRoute();if(!app.AutoAsk)app.ToggleAsk();
        check(Copy(ring) is {Verdict:"TAK",With:not null,Cached:true} && oracle.Calls==8,"the same copy is answered from the record "+lang);
        foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",app.Replies){TestOffscreen=true};
            pop.TestPicture(96).Dispose();
            if(pop.Expanded!=open)pop.ToggleDetails();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);shot.Save(Path.Combine(folder,$"tools-pair-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            check(pop.TestPainted.Any(t=>t.Contains("Storm Stride")) && !pop.TestPainted.Any(t=>t.Contains("75% → 45%")),"the panel names the boots and counts both "+lang+open);
        }
        foreach(bool small in new[]{false,true}){
            state.CompactView=small;
            using var home=new Home(app,0);home.PageCheck=(body,_)=>check(body.Painted.Any(t=>t.Contains("Storm Stride")),"the window names the boots "+lang+small);
            home.Preview(Path.Combine(folder,$"tools-pair-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,0,0);
        }
        state.CompactView=false;
        using(var home=new Home(app,8))home.Preview(Path.Combine(folder,$"tools-pair-history-{lang}.png"),1010,680,8,0);
        // The boots go on. The ring is judged for the new character and wins as promised, without the first answer being asked for again.
        app.ApplyAutomatic("Boots",boots,false);app.ClearConversation();app.LoadRoute();if(!app.AutoAsk)app.ToggleAsk();
        var kept=Copy(ring);
        check(kept is {Verdict:"TAK",With:null,LocalGuard:null},"with the boots on, the ring is worn by itself "+lang+" "+kept.Verdict);
        app.UndoAutomatic();app.ClearConversation();app.LoadRoute();if(!app.AutoAsk)app.ToggleAsk();
        // Another order: a ring only the guard held back, then boots that win alone.
        app.P.Level=app.P.SheetLevel=63;
        oracle=null!;
        var second=new Oracle((name,_)=>name is "Bright Loop" or "Storm Stride"?.8:.2);using var other=new HttpClient(second);app.Simulation=other;app.Recent.Clear();
        var held=Copy(ring);
        check(held is {Verdict:"KORU",LocalGuard.Length:>0,Out:null},"the guard holds the ring back "+lang+" "+held.Verdict);
        int calls=second.Calls;var first=Copy(boots);
        check(first is {Verdict:"TAK",With:{Later:true,Name:"Bright Loop"}} && second.Calls==calls+2,"the boots win and free the ring, without another question "+lang+" "+first.Verdict);
        using(var pop=new Popup(app,null,"GPT  /  ",app.Replies){TestOffscreen=true}){
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);shot.Save(Path.Combine(folder,$"tools-pair-later-{lang}.png"),ImageFormat.Png);
            check(pop.TestPainted.Any(t=>t.Contains("Bright Loop")),"the panel says that the ring fits afterwards "+lang);
        }
    }
    // 1.21.2. A card that says no begins with what would be lost, and the details keep what belongs together side by side.
    static void Lost(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;var gear=new Dictionary<string,string>(p.Gear);var totals=new Dictionary<string,int>(p.Totals);string plan=p.Plan;
        Item Make(string kind,string name,string shown,string mods)=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{shown}\n--------\nItem Level: 53\n--------\n{mods}");
        p.Plan=Profile.Plans[0];
        p.Record("Main "+p.Set,Make("Daggers","Test Edge","Physical Damage: 60-100\nCritical Hit Chance: 15.00%\nAttacks per Second: 2.10","+10 to Intelligence"));
        p.Record("Gloves",Make("Gloves","Old Grip","Evasion Rating: 131","Adds 7 to 12 Cold damage to Attacks\n+18% to Fire Resistance\n22% increased Critical Hit Chance"));
        p.Totals["Fire res"]=66;p.Totals["Cold res"]=18;p.Totals["Lightning res"]=44;p.Totals["Chaos res"]=11;p.Totals["Life"]=1060;
        p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.EffectiveLevel;p.SheetDerived=false;
        var next=Make("Gloves","New Talons","Armour: 164","10% increased Attack Speed\nGain 8 Life per enemy killed\nGain 2 Life per Enemy Hit with Attacks");
        var state=new State{UseApi=true,ProviderId="google",ReplyLanguage=lang,UiLanguage=lang};
        var no=new UniversalRequest(p,state,DecisionModel.Id,[next]).Read(p,state,DecisionModel.Id,"{\"decision\":{\"choice\":\"KEEP\",\"probabilities\":{\"EQUIP\":0.17,\"KEEP\":0.83}}}").Single() with{Route=app.Route};
        app.TestSuggest([next],[no]);
        check(Obsidian.FromReply(no,3,true) is [{Label:"Critical Hit Chance",Positive:false},{Label:"Added Cold Damage"},{Label:"Attack Speed",Positive:true}],"the card begins with the two losses that decide "+lang);
        var many=no with{Verdict="TAK",LocalGuard=null,Gains="1 Special Effect, 15 Strength, 15 Dexterity, 15 Intelligence, Immune to Curses",Losses="10% Fire Resistance, 10% Cold Resistance, 10% Lightning Resistance, 2 Special Effects, Cannot use Warcries, Culling Strike"};
        check(Obsidian.FromReply(many,3,true) is [{Label:"All Attributes",Delta:"+15"},_,{Label:"All Elemental Resistances",Delta:"−10%"}],"three equal numbers are one "+lang);
        var full=Obsidian.FromReply(many,8,true);
        check(full.Count==6 && full[^1].Label==Words.OtherEffects && full[^1].Delta=="+1  −2" && full.Where(r=>r.Delta==Words.EffectChange("",true)).Count()==2 && full.Count(r=>r.Delta==Words.EffectChange("",false))==1,"effects without a name are counted once, at the end "+lang+string.Join(" | ",full.Select(r=>r.Delta+" "+r.Label)));
        check(Obsidian.FromReply(many with{Gains="15 Strength, 14 Dexterity, 15 Intelligence",Losses="-"},8,true).Count==3,"different numbers stay apart "+lang);
        var table=Obsidian.Paired(Obsidian.FromReply(no,8,true));int at=table.FindIndex(r=>r.Label=="Evasion");
        check(at>=0 && Math.Abs(at-table.FindIndex(r=>r.Label=="Armour"))==1,"Armour and Evasion stand side by side "+lang);
        foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",[no]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();if(pop.Expanded!=open)pop.ToggleDetails();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-lost-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            if(open)check(pop.TestPainted.Contains(Endurance.Still(Endurance.For(p,next,"Gloves"))!.Now) && !pop.TestPainted.Any(t=>t==Endurance.For(p,next,"Gloves").Single(r=>r.Key=="Lightning res").Text),"the details show the hit that changes and name the weakest element "+lang);
        }
        p.Plan=plan;p.Gear.Clear();foreach(var g in gear)p.Gear[g.Key]=g.Value;p.Totals=totals;
    }
    // 1.23.9. An effect without a number stands where the changes stand, as the item writes it and not as a count.
    static void Effects(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;var gear=new Dictionary<string,string>(p.Gear);var totals=new Dictionary<string,int>(p.Totals);
        Item Make(string name,string mods)=>Reader.Parse($"Item Class: Gloves\nRarity: Rare\n{name}\nTest Base\n--------\nEvasion Rating: 100\n--------\nItem Level: 53\n--------\n{mods}");
        const string fresh="50% increased Damage while you have a Totem, as long as the Totem was summoned within the last five seconds",gone="Trigger Skills refund half of Energy Spent";
        p.Record("Gloves",Make("Old Grip","+20 to maximum Life\n"+gone));
        var next=Make("New Talons","+14 to maximum Life\n"+fresh);
        var state=new State{UseApi=true,ProviderId="google",ReplyLanguage=lang,UiLanguage=lang};
        var yes=new UniversalRequest(p,state,DecisionModel.Id,[next]).Read(p,state,DecisionModel.Id,"{\"decision\":{\"choice\":\"EQUIP\",\"probabilities\":{\"EQUIP\":0.83,\"KEEP\":0.17}}}").Single() with{Route=app.Route};
        app.TestSuggest([next],[yes]);
        check(yes.Reason==Words.EffectLine(fresh,true),"the effect is the reason of a verdict no number speaks for "+lang+" "+yes.Reason);
        foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",[yes]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();if(pop.Expanded!=open)pop.ToggleDetails();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-effects-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            check(pop.TestEvery.Count(t=>t.Contains(fresh))==1 && pop.TestEvery.Any(t=>t.Contains(gone))==open && !pop.TestEvery.Contains(Words.OtherEffects),"the card writes the effects themselves, each once "+lang+open+" "+string.Join(" | ",pop.TestEvery));
        }
        foreach(var (width,height) in new[]{(1010,680),(620,560)}){
            using var home=new Home(app,0);
            home.PageCheck=(body,_)=>{
                check(!body.Every.Any(t=>t.Contains(gone)) && body.Every.Count(t=>t.Contains(fresh))==1,"the decision page names the effect that decided "+lang+width);
                body.Controls.OfType<ActionButton>().First(b=>b.Text.StartsWith(lang=="en"?"All changes":"Tüm farklar",StringComparison.Ordinal)).Exercise();
                var all=home.TestBody.Every;
                check(all.Contains(gone) && all.Contains(fresh) && all.Contains(Words.EffectWord(true)) && all.Contains(Words.EffectWord(false)) && !all.Contains(Words.OtherEffects),"the list of all changes writes the effects themselves "+lang+width+" "+string.Join(" | ",all));
            };
            home.Preview(Path.Combine(folder,$"tools-effects-home-{width}-{lang}.png"),width,height,0,0);
        }
        p.Gear.Clear();foreach(var g in gear)p.Gear[g.Key]=g.Value;p.Totals=totals;
    }
    // 1.22.1. Below Armour and Evasion stands what they do, and the closed card gets no line of its own for it.
    static void Shields(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;string plan=p.Plan;var gear=new Dictionary<string,string>(p.Gear);var totals=p.Totals;
        Item Make(string kind,string name,string shown,string mods="+20 to maximum Mana")=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}Item Level: 62\n--------\n{mods}");
        p.Plan=Profile.Plans[1];
        foreach(string slot in LiveBuild.SlotsFor(p).ToArray()){
            if(slot.StartsWith("Off ")){p.Gear.Remove(slot);continue;}
            string kind=slot switch{"Body"=>"Body Armours","Helmet"=>"Helmets","Ring L" or "Ring R"=>"Rings","Belt"=>"Belts","Amulet"=>"Amulets","Gloves" or "Boots"=>slot,_=>"Bows"};
            p.Gear[slot]=Make(kind,"Worn "+kind,slot switch{"Body"=>"Evasion Rating: 1400","Helmet"=>"Evasion Rating: 500",_=>""}).Raw;
        }
        p.Totals=new(totals){["Life"]=1500,["Fire res"]=60,["Evasion"]=3800,["Armour"]=0,["ES"]=0};p.Carried.Clear();
        var next=Make("Body Armours","Plate of Dusk","Armour: 1500","+20 to maximum Mana\n+38% to Fire Resistance");
        var state=new State{UseApi=true,ProviderId="google",ReplyLanguage=lang,UiLanguage=lang};
        var card=new UniversalRequest(p,state,DecisionModel.Id,[next]).Read(p,state,DecisionModel.Id,"{\"decision\":{\"choice\":\"KEEP\",\"probabilities\":{\"EQUIP\":0.2,\"KEEP\":0.8}}}").Single() with{Route=app.Route};
        var rows=Defence.For(p,next,"Body");
        check(rows.Length==2,"both ratings are calculated "+lang);
        app.TestSuggest([next],[card]);
        foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();if(pop.Expanded!=open)pop.ToggleDetails();
            Theme.Cuts=[];pop.TestPicture(120).Dispose();check(!Theme.Cuts.Any(t=>t.Contains('→')),"nothing below a number is cut "+lang+open);Theme.Cuts=null;
            using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-shields-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            check(rows.All(d=>pop.TestPainted.Count(t=>t==d.Text)==1),"each rating is explained once "+lang+open+" "+string.Join(" | ",pop.TestPainted));
        }
        p.Plan=plan;p.Gear.Clear();foreach(var g in gear)p.Gear[g.Key]=g.Value;p.Totals=totals;
    }
    // 1.16.0. The biggest hit on the cards, and a verdict the player calls wrong.
    static void Hits(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;string plan=p.Plan;var gear=new Dictionary<string,string>(p.Gear);var totals=new Dictionary<string,int>(p.Totals);
        Item Ring(string name,string mods)=>Reader.Parse($"Item Class: Rings\nRarity: Rare\n{name}\nTest Base\n--------\nItem Level: 62\n--------\n{mods}");
        p.Plan=Profile.Plans[3];
        foreach(string slot in LiveBuild.SlotsFor(p))if(p.Gear.ContainsKey(slot) && p.At(slot)!["ES"]>0)p.Gear.Remove(slot);
        p.Record("Ring L",Ring("Old Loop","+60 to maximum Life\n+30% to Fire Resistance"));
        p.Totals=new(totals){["Fire res"]=70,["Cold res"]=60,["Lightning res"]=58,["Chaos res"]=-10,["Life"]=1940};p.Totals.Remove("ES");
        p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.EffectiveLevel;p.SheetDerived=false;
        var ring=Ring("Bright Loop","+70 to maximum Life\n+34% to Lightning Resistance\n+12% to Cold Resistance");
        string decision="{\"decision\":{\"choice\":\"KEEP\",\"probabilities\":{\"EQUIP\":0.3,\"KEEP\":0.7}},\"slot\":{\"choice\":\"Ring_L\",\"probabilities\":{\"Ring_L\":0.95}}}";
        var state=new State{UseApi=true,ProviderId="google",ReplyLanguage=lang,UiLanguage=lang};
        var card=new UniversalRequest(p,state,DecisionModel.Id,[ring]).Read(p,state,DecisionModel.Id,decision).Single() with{Route=app.Route};
        var rows=Endurance.For(p,ring,card.Slot);
        check(rows.Length==4 && Endurance.Weakest(rows) is {Name:"Fire",Change:<0},"the example ring moves every element "+lang);
        app.TestSuggest([ring],[card]);
        foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();
            if(pop.Expanded!=open)pop.ToggleDetails();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-hits-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            check(pop.TestPainted.Any(t=>t==rows[0].Text) && pop.TestPainted.Any(t=>t==rows[2].Text)==open && !pop.TestPainted.Any(t=>t==rows[3].Text) && pop.TestPainted.Any(t=>t.Contains(Words.BiggestHitsNote))==open,"the panel shows one hit, the details show every one that changes "+lang+open);
            check(!pop.TestPainted.Contains(Words.AfterSwap),"what is written under a number is not told twice "+lang+open);
        }
        Lost(folder,app,check,lang);Shields(folder,app,check,lang);Effects(folder,app,check,lang);
        app.TestSuggest([ring],[card]);
        foreach(bool small in new[]{false,true}){
            app.S.CompactView=small;
            using var home=new Home(app,0);
            home.PageCheck=(body,_)=>{
                check(body.Painted.Any(t=>t==rows[0].Text) && !body.Painted.Any(t=>t==rows[3].Text) && !body.Painted.Contains(Words.AfterSwap),"the window shows the weakest element "+lang+small);
                if(small)return;
                check(home.Doubted() is {} shown && ReferenceEquals(shown.Reply,app.Replies[0]) && shown.Item.Raw==ring.Raw && app.Wrong.Count==0,"a fresh verdict can be called wrong "+lang);
                home.NoteWrong(app.Replies[0],home.Doubted()!.Value.Item,true);
                check(home.TestBody.Painted.Any(t=>t.Contains(Words.WrongCallSaved)) && app.Wrong.Count==1,"the window says that it was noted "+lang);
            };
            home.Preview(Path.Combine(folder,$"tools-hits-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,0,0);
        }
        app.S.CompactView=false;
        using(var home=new Home(app,0)){
            home.PageCheck=(body,_)=>body.Controls.OfType<ActionButton>().First(b=>b.Text.StartsWith(lang=="en"?"All changes":"Tüm farklar",StringComparison.Ordinal)).Exercise();
            home.Preview(Path.Combine(folder,$"tools-hits-all-{lang}.png"),1010,1000,0,0);
        }
        var item=app.ItemForDisplay(app.Replies[0])!;
        p.Totals["Fire res"]=10;
        using(var home=new Home(app,0))home.PageCheck=(_,_)=>{
            check(home.Doubted()==null,"after a change of the gear the old verdict is not noted "+lang);
        };
        check(app.ItemForDisplay(app.Replies[0])==null && app.Wrong.Clear() && app.Wrong.Count==0,"the records can be deleted "+lang);
        foreach(bool small in new[]{false,true}){
            app.S.CompactView=small;
            using var form=new Home(app,0);form.PageCheck=(_,_)=>{form.Go(3);check(new[]{"Life","ES"}.All(k=>form.TestBody.Painted.Contains(k) || form.TestBody.Controls.Cast<Control>().Any(c=>c.Text==k || c.AccessibleName==k)),"Life and Energy Shield stand in the main form "+lang+small);};form.Preview(Path.Combine(folder,$"tools-form-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,0,0);
        }
        app.S.CompactView=false;
        using(var menu=Home.BuildMenu(_=>{},Words.WrongCallKinds(true,false),120))check(menu.Items.Count==2,"two answers are offered "+lang);
        p.Plan=plan;p.Gear=gear;p.Totals=totals;
    }
    // 1.15.1. Cards that count both hands, list every change on both sides and settle a line by line comparison.
    static void Guards(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;string plan=p.Plan;var gear=new Dictionary<string,string>(p.Gear);var totals=new Dictionary<string,int>(p.Totals);
        Item Hold(string cls,string name,string shown,string mods)=>Reader.Parse($"Item Class: {cls}\nRarity: Rare\n{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}Item Level: 62\n--------\n{mods}");
        p.Plan=Profile.Plans[3];
        p.Record("Main "+p.Set,Hold("Wands","Ash Song","","60% increased Spell Damage\n+40 to maximum Mana\n24% increased Mana Regeneration Rate"));
        p.Record("Off "+p.Set,Hold("Foci","Pale Knot","Energy Shield: 42","+31 to Intelligence\n+38 to maximum Energy Shield\n+12% to Chaos Resistance"));
        p.Record("Ring L",Hold("Rings","Old Loop","","+60 to maximum Life\n+30% to Fire Resistance"));
        p.Totals=new(totals){["Chaos res"]=20,["Int"]=160,["Fire res"]=60};p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.EffectiveLevel;p.SheetDerived=false;
        var staff=Hold("Staves","Dusk Reach","","120% increased Spell Damage\n+4 to Level of all Spell Skills\n25% increased Cast Speed\n+18% to Cold Resistance\n16% increased Rarity of Items found\n30% increased Critical Hit Chance for Spells");
        var ring=Hold("Rings","Small Loop","","+20 to maximum Life\n+30% to Fire Resistance");
        LootReply Read(Item item,string slot,double yes=.9){
            string decision="{\"decision\":{\"choice\":\""+(yes>.5?"EQUIP":"KEEP")+"\",\"probabilities\":{\"EQUIP\":"+(yes>.5?"0.9":"0.1")+",\"KEEP\":"+(yes>.5?"0.1":"0.9")+"}},\"slot\":{\"choice\":\""+slot.Replace(' ','_')+"\",\"probabilities\":{\""+slot.Replace(' ','_')+"\":0.95}}}";
            var state=new State{UseApi=true,ProviderId="google",ReplyLanguage=lang,UiLanguage=lang};
            return new UniversalRequest(p,state,DecisionModel.Id,[item]).Read(p,state,DecisionModel.Id,decision).Single() with{Route=app.Route};
        }
        var two=Read(staff,"Main "+p.Set);var less=Read(ring,"Ring L") with{Candidate=2};
        check(two.Verdict=="TAK" && two.Reason==Words.HandFalls("Pale Knot"),"the staff card names the focus that comes off "+lang+" "+two.Verdict+" "+two.Reason);
        check(less is {Verdict:"KORU",Counted:true} && less.Reason==Words.NoBetterLine(false),"a ring without a better line is left "+lang);
        // The model said no to a ring that only has more of what the build uses.
        var gain=Read(Hold("Rings","Bright Loop","","+85 to maximum Life\n+34% to Fire Resistance"),"Ring L",.1);
        check(gain is {Verdict:"TAK",Counted:true} && gain.Reason==Words.OnlyBetter,"a ring that is only better is worn "+lang+" "+gain.Verdict+" "+gain.Reason);
        app.TestSuggest([staff,ring],[two,less]);
        foreach(var (card,name) in new[]{(two,"hands"),(less,"lines"),(gain,"gain")})foreach(bool open in new[]{false,true}){
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();
            if(pop.Expanded!=open)pop.ToggleDetails();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-guard-{name}-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
            check(pop.TestPainted.All(t=>card==two || !t.Contains(Words.Certainty(.9))),"no share is shown for a calculated answer "+lang+open);
        }
        for(int i=0;i<2;i++){
            if(i==1)app.Replies.Reverse();
            using var home=new Home(app,0);
            home.PageCheck=(body,_)=>{
                if(i==1){check(body.Painted.Any(t=>t.Contains(Words.NoBetterLine(false))),"the window says that nothing is better "+lang);return;}
                check(body.Painted.Count(t=>t.StartsWith('+')&&t.Length<6)==2 && body.Painted.Count(t=>t.StartsWith('−')&&t.Length<6)==2,"the card shows two gains and two losses "+lang);
                var rest=body.Controls.OfType<ActionButton>().First(b=>b.Text.StartsWith(lang=="en"?"All changes":"Tüm farklar",StringComparison.Ordinal));
                check(rest.Text==Words.AllDifferences(11),"nothing is missing from the list of changes "+lang+" "+rest.Text);
                rest.Exercise();
                var shield=Home.CompareValues(Obsidian.FromReply(two,20).Single(d=>d.Label=="Energy Shield"),HandSwap.Both(p.At("Main "+p.Set),p.At("Off "+p.Set)),staff);
                check(shield is {Current:"42",Candidate:"0"},"the table counts what the other hand holds now "+lang+" "+shield);
            };
            home.Preview(Path.Combine(folder,$"tools-guard-home-{i}-{lang}.png"),1010,680,0,0);
        }
        using(var home=new Home(app,0)){if(app.Replies[0]!=two)app.Replies.Reverse();home.Preview(Path.Combine(folder,$"tools-guard-plain-{lang}.png"),1010,680,0,0);}
        p.Plan=plan;p.Gear=gear;p.Totals=totals;
    }
    // 1.18.5. Every short message is drawn by the same card as a verdict.
    static void Notes(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;var skills=p.Skills;var copied=p.CopiedGems;p.Skills=[new("Despair",10,false,"65 Int")];p.CopiedGems=[];
        string Raw(string name,int level,string needs,string more="")=>$"Item Class: Skill Gems\nRarity: Gem\n{name}\n--------\nSpell, Chaos\nLevel: {level}\n--------\nRequires: Level 41, {needs}\n--------\nText{more}";
        void Shown(string name,string title,string part){
            var pop=app.Overlay!;
            pop.TestPicture(96).Dispose();
            using var shot=pop.TestPicture(144);shot.Save(Path.Combine(folder,$"tools-note-{name}-{lang}.png"),ImageFormat.Png);
            check(pop.Notice!=null && pop.TestPainted.Any(t=>t==title || t.Equals(title,StringComparison.CurrentCultureIgnoreCase)) && (part=="" || pop.TestPainted.Any(t=>t.Contains(part))),$"the short message {name} uses the card of the verdicts {lang}: "+string.Join(" | ",pop.TestPainted));
            check(!pop.TestPainted.Any(t=>t.Contains(" / ")),$"the short message {name} has no slashes {lang}");
            app.Overlay?.Close();
        }
        app.ObserveGem(Raw("Despair",11,"74 Int"));
        check(p.Skills.Single() is {Level:11,Requirements:"74 Int"} && p.CopiedGems.Count==0,"copying a leveled skill updates its record "+lang);
        check(app.Overlay!.SoundId==0 || app.Overlay.SoundId==LensCue.Skill,"a copied gem has a sign of its own "+lang);
        check(Orb.GemSlot("41 Dex, 41 Int")=="Gem:D" && Orb.GemSlot("20 Str, 65 Int")=="Gem:I" && Orb.GemSlot("")=="Gem:N","the stone takes the color of the attribute it asks for most "+lang);
        Shown("gem-updated",Words.GemUpdatedTitle,"74 Int");
        app.ObserveGem(Raw("Despair",11,"74 Int"));Shown("gem-known",Words.GemKnownTitle,"74 Int");
        app.ObserveGem(Raw("Despair",7,"47 Int"));check(p.Skills.Single().Level==11,"a lower gem leaves the record alone "+lang);Shown("gem-lower",Words.GemCopiedTitle,"11");
        app.ObserveGem(Raw("Despair",13,"92 Int","\n--------\nNote: ~price 1 exalted"));check(p.Skills.Single().Level==11,"a gem that is offered for trade leaves the record alone "+lang);app.Overlay?.Close();
        app.ObserveGem(Raw("Grim Bargain",12,"46 Dex, 46 Int"));Shown("gem-new",Words.GemCopiedTitle,"F9");
        // The key that confirms a swap adds the gem that was just copied, once, and only after the player pressed it.
        check(!p.Skills.Any(s=>s.Name=="Grim Bargain"),"a copied gem is not added by itself "+lang);
        app.DispatchRegistered(2);
        check(p.Skills.Count(s=>s.Name=="Grim Bargain" && s.Level==12)==1,"one press adds the copied gem to the build "+lang);Shown("gem-added",Words.GemAddedTitle,"46 Int");
        p.Skills.RemoveAll(s=>s.Name=="Grim Bargain");app.DispatchRegistered(2);
        check(!p.Skills.Any(s=>s.Name=="Grim Bargain") && app.Overlay==null,"a second press adds nothing "+lang);
        app.ObserveGem(Raw("Sunder",9,"61 Str"));Shown("gem-red",Words.GemCopiedTitle,"F9");
        app.ObserveGem(Raw("Persistence",0,""));app.Overlay?.Close();
        app.ShowResult(null,Words.CopiedPrompt);Shown("draft",Words.CopiedPrompt.Split('.')[0],Words.CopiedPrompt.Split(". ")[1]);
        app.ShowResult(null,Words.SaveFailed);using(var shot=app.Overlay!.TestPicture(144))shot.Save(Path.Combine(folder,$"tools-note-warning-{lang}.png"),ImageFormat.Png);
        check(app.Overlay!.Notice is {IsWarning:true},"a failed save is a warning "+lang);app.Overlay.Close();
        app.ShowResult(null,Words.GearContextUpdated);using(var shot=app.Overlay!.TestPicture(144))shot.Save(Path.Combine(folder,$"tools-note-long-{lang}.png"),ImageFormat.Png);
        app.Overlay!.Close();
        p.Skills=skills;p.CopiedGems=copied;p.GemSeen.Clear();app.SaveSkills();
    }
    // 1.15.0. An item worth improving, Spirit, a ring that cannot leave, and what the rating means.
    static void Sense(string folder,Session app,Action<bool,string> check,string lang){
        var p=app.P;
        var helm=Reader.Parse(Gear("Helmets","Raw Brow","Evasion Rating: 118","+38% to Fire Resistance\n+19% to Chaos Resistance\n+6 to Strength"));
        var coat=Reader.Parse(Gear("Body Armours","Grey Dawn","Evasion Rating: 390","+100 to Spirit\n+14% to all Elemental Resistances\n+52 to maximum Life"));
        LootReply Card(Item item,string slot,int at){
            var (gains,losses)=ItemFacts.Sides(item,p.At(slot));
            return new(item.Name,"KORU","",gains,losses){Slot=slot,Candidate=at,RequestId=Guid.NewGuid().ToString("N"),Route=app.Route,ProviderId="google",ResponseLanguage=lang,Certainty=.82};
        }
        var grow=Card(helm,"Helmet",1) with{Out=UpgradePath.For(p,helm,"Helmet")};
        var spirit=Card(coat,"Body",2) with{Out=Disposal.For(coat,false,false)};
        check(grow.Out is {Upgrade:true},"the example helmet is worth improving "+lang+" "+string.Join(", ",ModTiers.Of(helm).Select(t=>t.Name+" "+t.Place(p.EffectiveLevel)+"/"+t.Of))+" gap "+Compare.All(p,helm)[0].Gap);
        // 1.22.1. Better, but not wearable today. The reason stands alone on the closed card, the model's text waits in the details.
        var boots=Reader.Parse(Gear("Boots","Far Stride","Evasion Rating: 283","+29% to Lightning Resistance\n+60 to maximum Life"));
        string reason=Words.NotYet([("Dex",72,58)],p.EffectiveLevel-3,""),wrote=lang=="en"?"Lightning is your weak side, so these boots would help.":"Lightning zayıf tarafın, bu bot onu kapatırdı.";
        var soon=Card(boots,"Boots",1) with{Verdict="SAKLA",Conditions="Dexterity 72",Reason=reason};
        // The longest reason there is: a skill and an item stop, and the other slot does not help either.
        string stops=Words.Halted([new(["Dark Curse"],true,"Int",82,71,90,90),new(["Sharp Gloves"],false,"Dex",52,51,58,58)],0)+" "+Words.SecondSlotToo("Ring L");
        var held=Card(boots,"Boots",1) with{Reason=stops,LocalGuard=stops,Waits=true};
        // The longest a rule of a Unique says. No waiting helps, so the headline is final.
        string forbids=Words.SkillsForbidden(["Lightning Arrow","Tornado Shot","Rain of Arrows","Ice Shot"],"Projectile Attacks")+" "+Words.SpiritGone(["Herald of Ice","Wind Dancer"])+" "+Words.ResistanceGone([("Fire",75),("Cold",68),("Lightning",71)]);
        var rule=Card(boots,"Boots",1) with{Reason=forbids,LocalGuard=forbids};
        foreach(var (card,name) in new[]{(soon,"soon"),(held,"held"),(rule,"rule")}){
            app.TestSuggest([boots],[card]);app.TestExplain(card,wrote);
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-panel-{name}-{lang}.png"),ImageFormat.Png);
            string why=card.Obstacle!;
            check(pop.TestPainted.Contains(card==rule?lang=="en"?"Do not equip":"Takma":lang=="en"?"Do not equip yet":"Henüz takma") && pop.TestPainted.Any(t=>why.StartsWith(t[..Math.Min(12,t.Length)],StringComparison.Ordinal)) && !pop.TestPainted.Any(t=>t.StartsWith(wrote[..12],StringComparison.Ordinal)),"the closed card says what stops the item and nothing else "+lang+name+" "+string.Join(" | ",pop.TestPainted));
            pop.ToggleDetails();pop.TestPicture(120).Dispose();
            check(pop.TestPainted.Any(t=>t.StartsWith(wrote[..12],StringComparison.Ordinal)) && pop.TestPainted.Count(t=>t.StartsWith(why[..12],StringComparison.Ordinal))==1,"the details add the explanation and say the reason once "+lang+name+" "+string.Join(" | ",pop.TestPainted));
            using var home=new Home(app,0);
            home.PageCheck=(body,_)=>check(body.Painted.Count(t=>t.StartsWith(why[..12],StringComparison.Ordinal))==1,"the window gives the same reason once "+lang+name+" "+string.Join(" | ",body.Painted));
            home.Preview(Path.Combine(folder,$"tools-{name}-{lang}.png"),1010,680,0,0);
        }
        // A Unique that another build would wear. The longest name of a build is Endurance Charge.
        var band=Card(boots,"Boots",1) with{Out=new Disposal("DISENCHANT","Chance Shard",true){Build="Endurance Charge"}};
        app.TestSuggest([boots],[band]);
        using(var pop=new Popup(app,null,"GPT  /  ",[band]){TestOffscreen=true}){
            pop.TestPicture(96).Dispose();pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-panel-build-{lang}.png"),ImageFormat.Png);
            string painted=string.Join(" ",pop.TestPainted);
            check(painted.Contains(Words.ForBuild("Endurance Charge")) && !painted.Contains('…'),"the card says which build a Unique is for "+lang+" "+painted);
        }
        app.TestSuggest([helm,coat],[grow,spirit]);
        foreach(var (card,name) in new[]{(grow,"upgrade"),(spirit,"spirit")}){
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();
            pop.TestPicture(120).Dispose();using var shot=pop.Whole(120);
            shot.Save(Path.Combine(folder,$"tools-panel-{name}-{lang}.png"),ImageFormat.Png);
            check(!pop.TestPainted.Any(t=>t.StartsWith(card==grow?Words.FitsBuild([]):"+100 Spirit",StringComparison.Ordinal)),"the closed card stays with one sentence "+lang+name);
            pop.ToggleDetails();pop.TestPicture(120).Dispose();
            var seen=pop.TestPainted;
            if(card==grow)check(pop.SoundId==26 && seen.Any(t=>t.Contains("Exalted Orb")) && seen.Any(t=>t.StartsWith(Words.FitsBuild([]),StringComparison.Ordinal)),"the panel names the step and the modifiers that fit "+lang);
            else check(seen.Any(t=>t.StartsWith("+100 Spirit",StringComparison.Ordinal)),"the panel says what the Spirit is good for "+lang);
        }
        foreach(bool small in new[]{false,true}){
            app.S.CompactView=small;
            using(var home=new Home(app,0)){
                home.PageCheck=(body,_)=>check(body.Painted.Any(t=>t.StartsWith(Words.FitsBuild([]),StringComparison.Ordinal)),"the window shows the same line "+lang+small);
                home.Preview(Path.Combine(folder,$"tools-upgrade-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,0,0);
            }
            using(var home=new Home(app,1)){
                home.PageCheck=(body,_)=>{
                    check(body.Painted.Any(t=>t.Contains("/100")),"the equipment page shows the rating "+lang+small);
                    body.Controls.OfType<ActionButton>().First(b=>b.Text==Words.Details).Exercise();
                    check(home.TestBody.Painted.Any(t=>t.Contains("100")&&t.Contains("Level 62")),"the details explain the rating "+lang+small);
                };
                home.Preview(Path.Combine(folder,$"tools-rating-{(small?"compact":"wide")}-{lang}.png"),small?700:1010,small?540:680,1,0);
            }
        }
        app.S.CompactView=false;
        // One film strip of the new icon, from the first frame to rest.
        using var strip=new Bitmap(9*90,90);
        using(var g=Graphics.FromImage(strip)){g.Clear(Color.Black);for(int i=0;i<9;i++)LensCue.For(grow,helm,"").Perform(g,45+i*90,45,2,i*70);}
        strip.Save(Path.Combine(folder,$"tools-icon-{lang}.png"),ImageFormat.Png);
    }
    static void Code(string folder,Session app,Action<bool,string> check,string lang){
        string xml="<PathOfBuilding2><Build className='Ranger' ascendClassName='Deadeye' mainSocketGroup='1'/><Skills activeSkillSet='1'><SkillSet id='1'><Skill enabled='true'><Gem nameSpec='Lightning Arrow' skillId='LightningArrowPlayer' enabled='true'/></Skill></SkillSet></Skills></PathOfBuilding2>";
        using var m=new MemoryStream();using(var z=new ZLibStream(m,CompressionLevel.SmallestSize,true))z.Write(Encoding.UTF8.GetBytes(xml));
        using var d=new BuildGuideDialog(app,null,false);_=d.Handle;d.LayoutView();
        void Shot(string name){
            var panel=d.Controls[0];var s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
            using var shot=new Bitmap(s.Width,s.Height);s.DrawToBitmap(shot,s.ClientRectangle);
            shot.Save(Path.Combine(folder,$"tools-code-{name}-{lang}.png"),ImageFormat.Png);panel.Controls.Add(s);
        }
        IEnumerable<string> Texts()=>d.Controls[0].Controls[0].Controls.OfType<TextBox>().Select(t=>t.Text);
        d.PreviewState(1,false);Shot("paste");
        check(d.TakeCode("https://pobb.in/abc") && ((Sheet)d.Controls[0].Controls[0]).Painted.Count>0,"a link is answered "+lang);Shot("link");
        check(!d.TakeCode("My own notes about a build"),"notes still go the usual way "+lang);
        check(d.TakeCode(Convert.ToBase64String(m.ToArray())) && Texts().Contains("Lightning Arrow") && Texts().Contains("Deadeye") && d.Result==null,"a code fills the form and waits for the player "+lang);
        Shot("filled");
    }
}
#endif
