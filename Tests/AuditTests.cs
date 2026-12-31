using System.Text;
using System.Text.Json;
using Lens;
// Regressions of the audit of 1.23.4. Each block names what a player saw before.
static class AuditTests {
    const string Bow="Physical Damage: 60-120\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.20",Help="Can only be equipped if you are wielding a Bow.";
    static Item Make(string kind,string mods,string shown="",string name="Next",string rarity="Rare",string needs="",string tail="",string head="")=>
        Reader.Parse($"Item Class: {kind}\nRarity: {rarity}\n{head}{name}\nTest Base\n--------\n{(shown==""?"":shown+"\n--------\n")}{(needs==""?"":"Requires: "+needs+"\n--------\n")}Item Level: 80\n--------\n{mods}{(tail==""?"":"\n--------\n"+tail)}");
    static Profile Hero(int plan,params (string Slot,Item Item)[] gear){
        var p=new Profile{Name="Hero",Class="Ranger",Plan=Profile.Plans[plan],Level=80,SheetLevel=80,SheetAt=DateTimeOffset.UtcNow};
        foreach(var (slot,item) in gear)p.Record(slot,item);
        foreach(string k in Item.Res)p.Totals[k]=75;
        foreach(string k in Item.Attr)p.Totals[k]=150;
        p.Totals["Life"]=2000;p.Totals["ES"]=0;p.Totals["Evasion"]=3000;p.Totals["Armour"]=0;p.Totals["Spirit"]=130;p.Totals["Mana"]=500;p.SheetDerived=false;
        return p;
    }
    // Every slot filled, so that nothing about the gear is unknown.
    static (string,Item)[] Set(params (string Slot,Item Item)[] more){
        var all=new Dictionary<string,Item>{["Main I"]=Make("Bows","+5 to Dexterity",Bow,"Old Bow"),["Body"]=Make("Body Armours","+100 to maximum Life","Evasion Rating: 800","Old Coat"),
            ["Helmet"]=Make("Helmets","+50 to maximum Life","Evasion Rating: 300","Old Hood"),["Gloves"]=Make("Gloves","+50 to maximum Life","Evasion Rating: 200","Old Gloves"),["Boots"]=Make("Boots","30% increased Movement Speed","Evasion Rating: 200","Old Boots"),
            ["Belt"]=Make("Belts","+50 to maximum Life",name:"Old Belt"),["Amulet"]=Make("Amulets","+50 to maximum Life",name:"Old Amulet"),["Ring L"]=Make("Rings","+50 to maximum Life",name:"Left Ring"),["Ring R"]=Make("Rings","+60 to maximum Life",name:"Right Ring")};
        foreach(var (slot,item) in more)all[slot]=item;
        return [..all.Select(x=>(x.Key,x.Value))];
    }
    static readonly State S=new(){UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en"};
    static LootReply Judge(Profile p,Item i,double yes=.9,string slot=""){
        object Odds(string a,string b,double share)=>new{choice=share>.5?a:b,probabilities=new Dictionary<string,double>{[a]=share,[b]=1-share}};
        var body=new Dictionary<string,object>{["decision"]=Odds("EQUIP","KEEP",yes)};
        if(slot!="")body["slot"]=new{choice=slot.Replace(' ','_'),probabilities=new Dictionary<string,double>{[slot.Replace(' ','_')]=.95}};
        return new UniversalRequest(p,S,DecisionModel.Id,[i]).Read(p,S,DecisionModel.Id,JsonSerializer.Serialize(body)).Single();
    }
    internal static readonly Action<Action<bool,string>>[] Parts=[Items,Records,Verdicts,Services,Hands,Shown];
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(S);
        foreach(var part in Parts)part(check);
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
    // 1.23.9. Every belt says how many Charm Slots it has. As an unread modifier that line kept the app from telling the Resistances after the swap.
    static void Shown(Action<bool,string> check){
        Item Belt(string name,string mods,string shown)=>Make("Belts",mods,shown,name);
        var worn=Belt("Old Belt","+50 to maximum Life\n+30% to Fire Resistance","Charm Slots: 1");var next=Belt("New Belt","+90 to maximum Life\n+20% to Fire Resistance\n+1 Charm Slot","Charm Slots: 2 (augmented)");
        var p=Hero(0,Set(("Belt",worn)));p.Totals["Fire res"]=95;
        var swap=SwapProjection.For(p,"Belt",next);
        check(swap.Changes.Single()==new SheetChange("Fire res",95,85) && swap.Unknown.Length==0 && swap.Guard=="","a belt with Charm Slots has exact Resistances after the swap");
        p.Totals["Fire res"]=80;
        check(SwapProjection.For(p,"Belt",next).Guard.Contains("70"),"and a loss below the cap is still named");
        var runed=Make("Gloves","+20% to Cold Resistance\nBonded: +40 to maximum Life (rune)","Evasion Rating: 210","New Gloves");
        check(SwapProjection.For(p,"Gloves",runed) is {Guard:""} cold && cold.Changes.Single()==new SheetChange("Cold res",75,95),"so do gloves with a Bonded Life rune");
        // An anointed amulet only names its passive. Most passives change no total of the character.
        Item Anointed(string passive)=>Make("Amulets","+30% to Cold Resistance",name:"Oiled Amulet",tail:"Allocates "+passive+" (enchant)");
        check(SwapProjection.For(p,"Amulet",Anointed("Cooked")) is {Guard:""} oiled && oiled.Changes.Single()==new SheetChange("Cold res",75,105),"an anointed amulet has exact Resistances after the swap");
        check(!Anointed("Cooked").Unsettled && Anointed("Cooked").Effects.Single()=="Allocates Cooked","the passive stays an effect of the amulet");
        check(Anointed("Battle-hardened").Unsettled && Anointed("All Natural").Unsettled,"a passive with Attributes or Resistances leaves its totals open");
        check(SwapProjection.For(p,"Amulet",Anointed("All Natural")).Changes.Length==0,"and no exact number is given for it");
        check(Anointed("Nobody Knows This").Unsettled,"a passive the game data does not have stays unread");
        check(Make("Gloves","+20 to maximum Life\nOther Idols socketed in this item gain the benefits of their Bonded modifiers (rune)\nMeta Skills have 10% reduced Reservation Efficiency (rune)","Evasion Rating: 210").Effects.All(GameLines.Knows),"the lines of runes are known");
        check(GameLines.Knows("Legacy of Gold(...)") && GameLines.Knows("Legacy of Gold") && !GameLines.Knows("Legacy of Nothing"),"the detailed view of a flask Unique is known");
        var locked=Reader.Parse("Item Class: Rings\nRarity: Unique\nOdd Ring\nTest Base\n--------\nItem Level: 80\n--------\n+20 to maximum Life\n--------\nA tale of a ring nobody wore.\n--------\nHinekora's Lock");
        check(locked.Unknown.Count==0 && locked["Life"]==20,"the story of a Unique under Hinekora's Lock is not read as a modifier");
    }
    // A quiver beside two daggers: the card named small losses and neither the weapon that goes nor why it cannot be worn.
    static void Hands(Action<bool,string> check){
        Item Knife(string name)=>Make("Daggers","+5 to Dexterity","Physical Damage: 40-80\nCritical Hit Chance: 15.00%\nAttacks per Second: 2.00",name);
        var quiver=Make("Quivers","Adds 5 to 10 Physical Damage to Attacks\n7% increased Attack Speed",name:"Far Stinger",tail:Help);
        var shield=Make("Shields","+60 to maximum Life","Armour: 200\nBlock chance: 25%","Round Wall");
        var p=Hero(3,Set(("Main I",Knife("First Fang")),("Off I",Knife("Second Fang"))));
        var card=Judge(p,quiver,.1);
        check(card.Verdict=="KORU" && card.Losses.StartsWith("120 Weapon DPS",StringComparison.Ordinal),"the weapon that goes leads the losses: "+card.Verdict+" "+card.Losses);
        check(card.Reason=="Far Stinger needs a Bow in the other hand." && card.LocalGuard==null && card.Out!=null,"a quiver without a bow says why, and what to do with it stays: "+card.Reason);
        check(!Judge(p,quiver).Reason.Contains("no free hand",StringComparison.Ordinal),"a dagger is not said to take both hands: "+Judge(p,quiver).Reason);
        var beside=Judge(p,shield,.1);
        check(beside.Losses.StartsWith("120 Weapon DPS",StringComparison.Ordinal) && !beside.Reason.Contains("needs a Bow",StringComparison.Ordinal),"a shield in its place loses the weapon as well: "+beside.Losses+" / "+beside.Reason);
        check(ItemFacts.Sides(Knife("Second Fang"),shield).Gains.StartsWith("120 Weapon DPS",StringComparison.Ordinal),"and a weapon for a shield brings it");
        var archer=Hero(0,Set(("Off I",Make("Quivers","6% increased Attack Speed",name:"Old Stinger",tail:Help))));
        var better=Judge(archer,quiver,.1);
        check(!better.Losses.Contains("Weapon DPS",StringComparison.Ordinal) && !better.Reason.Contains("needs a Bow",StringComparison.Ordinal),"with a bow a quiver is compared as before: "+better.Losses+" / "+better.Reason);
        check(Judge(archer,shield,.1).Reason=="Old Bow leaves no free hand for Round Wall.","a shield beside a bow is told about both hands: "+Judge(archer,shield,.1).Reason);
        check(DecisionModel.ExplainPrompt(p,quiver,card,"en").Contains("because of what it takes away: Weapon DPS",StringComparison.Ordinal),"an explanation starts from the same loss");
    }
    static Item Known(string line)=>Reader.Parse(File.ReadAllText(Corpus).Split("\n====\n").First(t=>t.Contains(line,StringComparison.Ordinal)));
    static readonly string Corpus=new[]{"Tests/Corpus/uniques.data","../Tests/Corpus/uniques.data","../../../../Tests/Corpus/uniques.data"}.Select(x=>Path.GetFullPath(x)).FirstOrDefault(File.Exists)??"uniques.data";
    // One request with an answer for every item. back is the swapped question, null when it did not answer.
    static LootReply[] Ask(Profile p,Item[] items,(double Yes,string Slot)[] says,double? back=null,State? state=null){
        object Odds(string a,string b,double share)=>new{choice=share>.5?a:b,probabilities=new Dictionary<string,double>{[a]=share,[b]=1-share}};
        var body=new Dictionary<string,object>();var s=state??S;
        for(int i=0;i<items.Length;i++){
            string t=items.Length==1?"":"_"+(i+1);body["decision"+t]=items[i].Vendor?Odds("BUY","PASS",says[i].Yes):Odds("EQUIP","KEEP",says[i].Yes);body["worth"+t]=Odds("TRADE","SCRAP",0);
            if(says[i].Slot!="")body["slot"+t]=new{choice=says[i].Slot.Replace(' ','_'),probabilities=new Dictionary<string,double>{[says[i].Slot.Replace(' ','_')]=.95}};
        }
        var ask=new UniversalRequest(p,s,DecisionModel.Id,items){Pairs=new()};
        if(back is double share2)ask.Reverse[0]=share2;else if(items.Length==1)ask.OneSided.Add(0);
        return ask.Read(p,s,DecisionModel.Id,JsonSerializer.Serialize(body));
    }
    sealed class Line(System.Net.HttpStatusCode code,string body):HttpMessageHandler{
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token)=>Task.FromResult(new HttpResponseMessage(code){Content=new StringContent(body)});
    }
    // A server that answers with a head and then never with the rest.
    sealed class Silent:HttpMessageHandler{
        sealed class Never:Stream{
            public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>throw new NotSupportedException();
            public override long Position{get=>0;set=>throw new NotSupportedException();}
            public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){await Task.Delay(Timeout.Infinite,token);return 0;}
            public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
            public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();public override void SetLength(long value)=>throw new NotSupportedException();
            public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();public override void Flush(){}
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token)=>Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StreamContent(new Never())});
    }
    // The services and the guide pages, without any network.
    static void Services(Action<bool,string> check){
        ApiError Sent(string provider,int code){using var client=new HttpClient(new Line((System.Net.HttpStatusCode)code,"{}"));return Provider.Find(provider)!.Send(client,"model-test","synthetic-test-token","hello",default).GetAwaiter().GetResult().Error;}
        ApiError Listed(string provider,int code){using var client=new HttpClient(new Line((System.Net.HttpStatusCode)code,"{}"));return Provider.Find(provider)!.ListModels(client,"synthetic-test-token",default).GetAwaiter().GetResult().Error;}
        foreach(var provider in Provider.All){
            check(Sent(provider.Id,529)==ApiError.Busy && Sent(provider.Id,503)==ApiError.Busy && Sent(provider.Id,429)==ApiError.Limit && Sent(provider.Id,524)==ApiError.Uncertain && Sent(provider.Id,400)==ApiError.Configuration,provider.Id+" is busy when it says that it is overloaded");
            check(Sent(provider.Id,403)==ApiError.Access && Listed(provider.Id,403)==ApiError.Access && Sent(provider.Id,401)==ApiError.Key,provider.Id+" refuses the project, not the key");
            check(Listed(provider.Id,400)==ApiError.Key && Listed(provider.Id,404)==ApiError.Configuration,provider.Id+" refuses a wrong key when it is asked for its models");
        }
        bool wasEnglish=Words.English;
        foreach(string language in new[]{"en","tr"}){
            Words.Apply(new State{UiLanguage=language,ReplyLanguage=language});
            string asked=Words.ApiConfirm("ChatGPT","model-test");
            // The permission is kept until the switch is turned off, so the question must say so.
            check(!asked.Contains("session") && !asked.Contains("oturum") && asked.Contains(language=="en"?"until you turn":"kapatana kadar"),"the question about sending says how long it lasts: "+language);
            check(Words.ApiFailure(ApiError.Access)!=Words.KeyInvalid && Words.GuideReadProblem(ApiError.Access)==Words.ApiFailure(ApiError.Access),"a refused project is not called a wrong key: "+language);
        }
        Words.Apply(new State{UiLanguage=wasEnglish?"en":"tr",ReplyLanguage=wasEnglish?"en":"tr"});
        // What Claude thinks counts against the same limit as what it writes. Cut off, a reply is paid for and of no use.
        using(var asked=Provider.Find("anthropic")!.Create("model-test","synthetic-test-token","Which one?"))
            check(JsonDocument.Parse(asked.Content!.ReadAsStringAsync().GetAwaiter().GetResult()).RootElement.GetProperty("max_tokens").GetInt32()>=16000,"Claude has room to think before it answers");
        using(var client=new HttpClient(new Silent()){Timeout=TimeSpan.FromMilliseconds(300)}){
            using var quit=new CancellationTokenSource();var look=Updates.Check(client,new(1,0,0),quit.Token);
            check(look.Wait(4000) && look.Result.Error==UpdateError.Offline,"a server that falls silent does not hold the look for an update");quit.Cancel();
        }
        // Two different shares for one answer are no answer.
        var p=Hero(3,Set(("Amulet",Make("Amulets","+10 to maximum Life",name:"Old Charm"))));var item=Make("Amulets","+60 to maximum Life",name:"New Charm");
        var ask=new UniversalRequest(p,S,DecisionModel.Id,[item]);string good="{\"decision\":{\"choice\":\"EQUIP\",\"probabilities\":{\"EQUIP\":0.9,\"KEEP\":0.1}}}";
        check(ask.Read(p,S,DecisionModel.Id,good).Length==1 && ask.Read(p,S,DecisionModel.Id,good.Replace("\"KEEP\":0.1","\"KEEP\":0.1,\"EQUIP\":0.2")).Length==0,"an answer that names one share twice is not read");
        // The game writes minion gems with a colon.
        string Gemstone(string name)=>$"Item Class: Skill Gems\nRarity: Gem\n{name}\n--------\nMinion, Persistent\nLevel: 9\n--------\nRequires: Level 31, 55 Int";
        check(Gem.Read(Gemstone("Spectre: Quill Crab")) is {Name:"Spectre Quill Crab"} crab && Gem.Same(crab.Name,"spectre: quill crab") && !Gem.Same(crab.Name,"Spectre"),"a gem whose name has a colon is read");
        // A guide page.
        string text=string.Concat(Enumerable.Range(1,40).Select(n=>$"<p>Step {n}: level the main skill gems and keep a bow with physical damage, armour and boots.</p>"));
        string Mail(string html,Encoding e)=>"From: <Saved>\r\nMIME-Version: 1.0\r\nContent-Type: multipart/related; boundary=\"----X\"\r\n\r\n------X\r\nContent-Type: text/html\r\nContent-Transfer-Encoding: quoted-printable\r\n\r\n"+
            string.Concat(e.GetBytes(html).Select(b=>b is >=33 and <=126 and not 61 || b==32?((char)b).ToString():b=='\n'?"\r\n":"="+b.ToString("X2")))+"\r\n------X--\r\n";
        string saved=BuildGuide.SanitizeUntrustedText(Mail("<html><body><p>Güçlü yay: Hunter’s Mark, şimşek 🏹 oku</p>"+text+"</body></html>",Encoding.UTF8),out _);
        check(saved.Contains("Güçlü yay: Hunter’s Mark, şimşek 🏹 oku"),"a saved page keeps its letters: "+saved[..60]);
        string root=Path.Combine(Path.GetTempPath(),"lens-audit-"+Guid.NewGuid().ToString("N")+".html");
        try{
            const string wall="<script src=\"/cdn-cgi/challenge-platform/x.js\"></script>";
            File.WriteAllText(root,"<!doctype html><html><head>"+wall+"</head><body><main>"+text+"</main></body></html>");
            check(BuildGuide.LoadSavedFile(root) is {Ok:true},"a whole guide that also carries the script of a barrier is read");
            File.WriteAllText(root,"<!doctype html><html><head>"+wall+"</head><body><p>Just a moment... Checking that the connection is secure before going on to the site you asked for.</p></body></html>");
            check(BuildGuide.LoadSavedFile(root) is {Ok:false,Issue:GuideFetchIssue.BlockedOrChallenge},"the barrier alone is still told");
            File.WriteAllText(root,"<!doctype html><html><body>"+string.Concat(Enumerable.Repeat("<!--",500000)));var watch=System.Diagnostics.Stopwatch.StartNew();
            check(BuildGuide.LoadSavedFile(root) is {Ok:false} && watch.ElapsedMilliseconds<6000,"a page of tags that never close does not hold the window: "+watch.ElapsedMilliseconds+" ms");
        }finally{File.Delete(root);}
        // Text on the screen keeps its language while a request is prepared beside it.
        var turkish=new State{UseApi=true,ProviderId="google",UiLanguage="tr",ReplyLanguage="tr"};Words.Apply(turkish);bool stop=false,other=false;
        var beside=Task.Run(()=>{for(int n=0;n<60;n++)_=new UniversalRequest(p,turkish,DecisionModel.Id,[item]).Prompt;Volatile.Write(ref stop,true);});
        while(!Volatile.Read(ref stop))other|=Prompts.English || Words.English;
        beside.Wait();Words.Apply(S);check(!other,"a request that is prepared does not turn the screen to English");
    }
    static string Told(LootReply r)=>string.Join(" | ",new[]{r.Verdict,r.Reason,r.LocalGuard,r.Obstacle,r.Conditions}.Where(t=>t is not (null or "" or "-")).Distinct());
    // Verdicts and what the card says about them.
    static void Verdicts(Action<bool,string> check){
        const string Maul="Physical Damage: 80-120\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.10",Better="Physical Damage: 160-220\nCritical Hit Chance: 6.00%\nAttacks per Second: 1.20";
        // 2. Both hands at once, with totals that were carried over a level.
        foreach(bool aged in new[]{false,true}){
            var p=Hero(3,Set(("Main I",Make("Wands","+20 to maximum Life",name:"Old Wand")),("Off I",Make("Foci","+30% to Cold Resistance",name:"Old Focus"))));p.Totals["Cold res"]=80;if(aged)p.Level++;
            check(Judge(p,Make("Staves","+90 to maximum Life\n80% increased Spell Damage",name:"New Staff")) is var r && r.Verdict!="TAK" && Told(r).Contains("Cold Resistance"),"a two hander does not hide the Resistance that leaves with the other hand"+(aged?", also a level later":"")+": "+Told(r));
        }
        // 3. A line about one element says nothing about another.
        foreach(bool aged in new[]{false,true}){
            var p=Hero(2,Set(("Main I",Make("One Hand Maces","+10 to maximum Life",Maul,"Old Mace")),("Off I",Make("Shields","+35% to Cold Resistance\n+30 to maximum Life","Block chance: 25%\nArmour: 100","Old Shield"))));
            foreach(string k in Item.Attr)p.Totals[k]=300;p.Totals["Cold res"]=80;p.SheetDerived=aged;
            var r=Judge(p,Known("\nRise of the Phoenix\n"),.7);
            check(r.Verdict!="TAK" && Told(r).Contains("Cold Resistance"),"an unread line about Fire does not hide a loss of Cold"+(aged?", also with estimated totals":"")+": "+Told(r));
        }
        // 4. Three offers, two of which do not work together.
        foreach(bool shop in new[]{true,false}){
            var p=Hero(3,Set(("Ring L",Make("Rings","+20% to Fire Resistance\n+10 to maximum Life",name:"Old Loop")),("Ring R",Make("Rings","+20% to Fire Resistance\n+12 to maximum Life",name:"Other Loop")),
                ("Boots",Make("Boots","+20% to Fire Resistance\n+10 to maximum Life","Armour: 50","Old Boots")),("Helmet",Make("Helmets","+10 to maximum Life","Armour: 50","Old Helm"))));p.Totals["Fire res"]=90;
            Item Next(string kind,string mods,string shown,string name){var i=Make(kind,mods,shown,name,tail:shop?"Cost: 100 Gold":"");i.Vendor=shop;return i;}
            Item[] items=[Next("Rings","+10% to Fire Resistance\n+80 to maximum Life","","New Ring"),Next("Boots","+10% to Fire Resistance\n+80 to maximum Life","Armour: 60","New Boots"),Next("Helmets","+90 to maximum Life","Armour: 70","New Helm")];
            var rows=Ask(p,items,[(.9,"Ring L"),(.9,""),(.95,"")]);
            check(rows.Single(r=>r.Name=="New Helm").Verdict is "TAK" or "BUY" or "VALUE","an item with no part in it keeps its answer, "+(shop?"offer":"find")+": "+string.Join(" / ",rows.Select(Told)));
            check(rows.Where(r=>r.Name!="New Helm").All(r=>r.Verdict is not ("TAK" or "BUY" or "VALUE") && Told(r).Contains("Together")),"the two that do not work together are still stopped");
        }
        // The stricter rule for items worn together may stop one of two by itself. The other one has no part in that.
        {
            var p=Hero(3,Set(("Ring R",Make("Rings","+18% to all Elemental Resistances",name:"Old Loop")),("Boots",Make("Boots","+10 to maximum Life","Armour: 50","Old Boots"))));
            p.Totals["Fire res"]=-19;p.Totals["Cold res"]=38;p.Totals["Lightning res"]=9;p.Totals["Chaos res"]=-30;p.Totals["Life"]=1178;
            Item ring=Make("Rings","+48% to Lightning Resistance\n+60 to maximum Life",name:"New Ring"),boots=Make("Boots","+80 to maximum Life","Armour: 90","New Boots");
            check(Judge(p,ring,slot:"Ring R").Verdict=="TAK" && Judge(p,boots).Verdict=="TAK","each is worn alone");
            var rows=Ask(p,[boots,ring],[(.9,""),(.95,"Ring R")]);
            check(rows.Single(r=>r.Name=="New Boots").Verdict=="TAK" && rows.Single(r=>r.Name=="New Ring") is {Verdict:not "TAK"} only && Told(only).Contains("Cold"),"boots without any Resistance are not blamed for the ring: "+string.Join(" / ",rows.Select(Told)));
        }
        // Two offers for one slot while the totals are not certain. Both were refused, without a word why.
        {
            Item Offer(string mods,string needs,string name){var i=Make("Amulets",mods,name:name,needs:needs,tail:"Cost: 100 Gold");i.Vendor=true;return i;}
            foreach(string gone in new[]{"","Belt"}){
                var p=Hero(3,Set(("Amulet",Make("Amulets","+10 to maximum Life",name:"Old Charm"))));if(gone!="")p.Sources[gone]=AutoGear.Drop;
                Item sure=Offer("+60 to maximum Life","","Sure Charm"),strong=Offer("+90 to maximum Life\n+30% to Cold Resistance","Level 60, 170 Int","Strong Charm");
                foreach(bool first in new[]{true,false}){
                    var rows=Ask(p,first?[sure,strong]:[strong,sure],[(.9,""),(.9,"")]);
                    check(rows.Single(r=>r.Name=="Sure Charm").Verdict is "BUY" or "VALUE" && rows.Single(r=>r.Name=="Strong Charm") is {Verdict:"PASS",Reason.Length:>0},
                        $"the offer that can surely be worn is bought and the other one says why it is not, {(gone==""?"certain":"uncertain")}: "+string.Join(" / ",rows.Select(Told)));
                }
            }
        }
        // The very item that is worn, on sale. The model wanted it, the application did not, and nobody said why.
        {
            // Gloves whose defences are missing from the text, because the lines of two such items alone do not settle it.
            var worn=Make("Gloves","+40 to maximum Life",name:"Old Grip",rarity:"Unique");
            var same=Reader.Parse(worn.Raw.TrimEnd()+"\n--------\nCost: 100 Gold");same.Vendor=true;
            var row=Ask(Hero(3,Set(("Gloves",worn))),[same],[(.9,"")]).Single();
            check(Dominance.Of(same,worn)==0 && row.Verdict=="PASS" && row.Reason==Words.MatchesNoExtraBenefit("Gloves"),"an offer that is worn already is turned down with the reason: "+Told(row));
            // Where every line can be read the lines settle it, also for a Unique.
            worn=Make("Amulets","+40 to maximum Life",name:"Old Charm",rarity:"Unique");
            same=Reader.Parse(worn.Raw.TrimEnd()+"\n--------\nCost: 100 Gold");same.Vendor=true;
            row=Ask(Hero(3,Set(("Amulet",worn))),[same],[(.9,"")]).Single();
            check(row.Verdict=="PASS" && row.Reason==Words.NoBetterLine(true),"the same for a Unique whose lines are all read: "+Told(row));
        }
        // 5. Nothing is destroyed that the model wanted.
        {
            var p=Hero(3,Set(("Ring L",Make("Rings","+20 to Dexterity\n+10 to maximum Life",name:"Ring A")),("Ring R",Make("Rings","+90 to maximum Life\n+20% to Fire Resistance",name:"Ring B")),("Helmet",Make("Helmets","+30 to maximum Life","Evasion Rating: 100","Helm",needs:"Level 10, 145 Dex"))));foreach(string k in Item.Res)p.Totals[k]=40;
            Item[] ring=[Make("Rings","+60 to maximum Life\n+10% to Fire Resistance",name:"Ring C")];
            foreach(double? back in new double?[]{.9,null}){
                var r=Ask(p,ring,[(.9,"Ring L")],back).Single();
                check(r.Verdict!="TAK" && r.Out is null or {Upgrade:true} && Told(r).Contains("Helm"),"a ring that only waits for Dexterity is not to be disenchanted, "+back+": "+r.Out?.Way+" "+Told(r));
            }
            p.Totals["Dex"]=165;check(Ask(p,ring,[(.9,"Ring L")],.1).Single().Verdict=="TAK","with it the same ring is worn");
            var q=Hero(2,Set(("Main I",Make("Sceptres","+60 to maximum Life","Spirit: 100","Old Sceptre")),("Off I",Make("Shields","+20 to maximum Life","Block chance: 25%\nArmour: 100","Old Shield"))));
            var lost=Ask(q,[Make("One Hand Swords","+30 to maximum Life","Physical Damage: 30-50\nCritical Hit Chance: 5.00%\nAttacks per Second: 1.50","Rare Sword")],[(.9,"Off I")]).Single();
            check(lost.Verdict=="TAK" || lost.Out is null or {Upgrade:true} && lost.Reason!="","a swapped question that failed does not destroy the item: "+lost.Out?.Way+" "+Told(lost));
        }
        // 6. Uniques that lift a requirement.
        {
            var p=Hero(2,Set(("Gloves",Known("\nIgnore Strength Requirements of main hand Weapon")),("Main I",Make("Two Hand Maces","+10 to maximum Life",Maul,"Old Maul",needs:"Level 30, 150 Str"))));p.Gear.Remove("Off I");p.Totals["Str"]=100;p.SheetDerived=false;
            var maul=Make("Two Hand Maces","+30 to maximum Life",Better,"New Maul",needs:"Level 40, 160 Str");
            check(Judge(p,maul) is var m && m.Verdict=="TAK","a Unique that lifts the Strength of the main hand is counted: "+Told(m));
            var plain=Judge(p,Make("Gloves","+90 to maximum Life\n+20 to Strength","Armour: 90","New Gloves"));
            check(plain.Verdict!="TAK" && Told(plain).Contains("Old Maul"),"and what it lifted comes back when it leaves: "+Told(plain));
            check(Judge(p,Make("Helmets","+90 to maximum Life","Armour: 90","New Helm",needs:"120 Str")).Verdict!="TAK","nothing else is lifted by it");
            p.Totals["Str"]=170;check(Judge(p,Make("Gloves","+90 to maximum Life\n+20 to Strength","Armour: 90","New Gloves")).Verdict=="TAK","with enough Strength the gloves may go");
            var j=Hero(2,Set(("Gloves",Known("\nStrength can satisfy other Attribute Requirements")),("Main I",Make("Quarterstaves","+10 to maximum Life",Maul,"Old Staff",needs:"Level 30, 60 Dex, 25 Int"))));j.Gear.Remove("Off I");j.Totals["Str"]=200;j.Totals["Dex"]=60;j.Totals["Int"]=60;j.SheetDerived=false;
            var staff=Make("Quarterstaves","+30 to maximum Life",Better,"New Staff",needs:"Level 40, 90 Dex, 30 Int");
            check(Judge(j,staff) is var f && f.Verdict=="TAK","Strength that stands for Dexterity is counted for a melee weapon: "+Told(f));
            check(Judge(j,Make("Helmets","+90 to maximum Life","Evasion Rating: 390","New Helm",needs:"90 Dex")).Verdict!="TAK","and for nothing else");
            j.Totals["Str"]=80;check(Judge(j,staff).Verdict!="TAK","too little Strength stands for nothing");
            j.Totals["Str"]=200;j.Record("Main I",staff);j.Totals["Str"]=200;j.Totals["Dex"]=60;j.Totals["Int"]=60;j.SheetDerived=false;
            check(Judge(j,Make("Gloves","+90 to maximum Life","Armour: 90","New Gloves")) is var off && off.Verdict!="TAK" && Told(off).Contains("New Staff"),"the staff that needed those gloves is named when they leave: "+Told(off));
        }
        // The same Uniques next to an older character sheet and next to a shield that comes off.
        {
            // The coat that is worn asks for 120 Dexterity, so the typed 100 is out of date. Gloves that lift Strength change nothing about that.
            foreach(string lift in new[]{"\nIgnore Strength Requirements of main hand Weapon","\nStrength can satisfy other Attribute Requirements"}){
                var o=Hero(2,Set(("Gloves",Known(lift)),("Main I",Make("One Hand Maces","+10 to maximum Life",Maul,"Old Mace",needs:"Level 30, 90 Str")),("Body",Make("Body Armours","+40 to maximum Life","Evasion Rating: 300","Old Coat",needs:"Level 60, 120 Dex"))));
                o.Totals["Dex"]=100;o.Totals["Str"]=60;o.SheetLevel=80;o.Level=81;
                var coat=Judge(o,Make("Body Armours","+90 to maximum Life","Evasion Rating: 600","New Coat",needs:"Level 65, 118 Dex"));
                check(coat.Verdict=="TAK","an old sheet does not outrank the gear that is worn, also next to"+lift.Replace("\n"," ")+": "+Told(coat));
                if(!lift.Contains("Ignore"))continue;
                // What the gloves lift proves no Strength.
                var helm=Judge(o,Make("Helmets","+90 to maximum Life","Armour: 300","New Helm",needs:"Level 65, 88 (unmet) Str"));
                check(helm.Verdict!="TAK" && Told(helm).Contains("Strength"),"a weapon that is worn thanks to the gloves proves no Strength: "+Told(helm));
            }
            // Strength that stands for Dexterity and Intelligence of a melee weapon does nothing for a staff that casts.
            var c=Hero(3,Set(("Gloves",Known("\nStrength can satisfy other Attribute Requirements")),("Main I",Make("Staves","+10 to maximum Life",name:"Old Staff"))));c.Gear.Remove("Off I");c.Totals["Str"]=7;c.Totals["Int"]=90;c.SheetLevel=80;c.Level=81;
            foreach(string needs in new[]{"Level 54, 108 Str","Level 54, 120 Int"})check(Judge(c,Make("Staves","+90 to maximum Life",name:"New Staff",needs:needs)) is var cast && cast.Verdict=="TAK","a requirement that the game did not mark is met, "+needs+": "+Told(cast));
            check(Judge(c,Make("Staves","+90 to maximum Life",name:"New Staff",needs:"Level 54, 108 (unmet) Str")).Verdict!="TAK","and one that it marked is not");
            var s=Hero(2,Set(("Gloves",Known("\nStrength can satisfy other Attribute Requirements")),("Main I",Make("One Hand Maces","+10 to maximum Life",Maul,"Old Mace")),("Off I",Make("Shields","+40 to Strength","Block chance: 25%\nArmour: 100","Old Shield"))));
            s.Totals["Str"]=100;s.Totals["Dex"]=60;s.SheetDerived=false;var staff=Make("Quarterstaves","+30 to maximum Life",Better,"New Staff",needs:"Level 40, 90 Dex");
            check(Judge(s,staff) is var fell && fell.Verdict!="TAK" && Told(fell).Contains("Dexterity"),"Strength on the shield that comes off satisfies nothing: "+Told(fell));
            s.Totals["Str"]=130;check(Judge(s,staff).Verdict=="TAK","with enough left the staff is worn");
            var t=Hero(2,Set(("Gloves",Known("\nStrength can satisfy other Attribute Requirements")),("Main I",Make("Quarterstaves","+10 to maximum Life",Maul,"Old Staff",needs:"Level 40, 90 Dex")),("Belt",Make("Belts","+15 to Strength",name:"Old Belt")),("Amulet",Make("Amulets","+15 to Strength",name:"Old Charm"))));
            t.Gear.Remove("Off I");t.Totals["Str"]=110;t.Totals["Dex"]=60;t.SheetDerived=false;Item belt=Make("Belts","+90 to maximum Life",name:"New Belt"),charm=Make("Amulets","+90 to maximum Life",name:"New Charm");
            check(Judge(t,belt).Verdict=="TAK" && Judge(t,charm).Verdict=="TAK","each of the two is worn alone");
            var both=Ask(t,[belt,charm],[(.95,""),(.9,"")]);
            check(both.Count(r=>r.Verdict=="TAK")<2 && both.Any(r=>Told(r).Contains("Old Staff")),"two swaps that take the Strength of the staff together are not both worn: "+string.Join(" / ",both.Select(Told)));
        }
        // 7 and 8. "Keep it until then" only when it works then.
        {
            var p=Hero(1,Set());p.Level=p.SheetLevel=47;var dagger=Make("Daggers","Adds 30 to 60 Physical Damage",Better,"New Dagger",needs:"Level 49, 80 Dex");
            var r=Judge(p,dagger,.9,"Main I");check(!Told(r).Contains("until then") && Told(r).Contains("plan"),"a weapon the plan never allows is not kept for later: "+Told(r));
            var h=Hero(3,Set(("Amulet",Make("Amulets","+30% to Cold Resistance\n+10 to maximum Life",name:"Old Charm"))));h.Level=h.SheetLevel=47;h.Totals["Cold res"]=80;
            r=Judge(h,Make("Amulets","+90 to maximum Life",name:"Next Charm",needs:"Level 49"));
            check(Told(r).Contains("Level 49") && Told(r).Contains("Cold Resistance"),"what waits for a level also names the Resistance it leaves open: "+Told(r));
            // The card before the level and the verdict after it speak of the same hole.
            foreach(int level in new[]{35,37}){
                var f=Hero(2,Set(("Main I",Make("One Hand Maces","+10 to maximum Life",Maul,"Old Mace")),("Off I",Make("Shields","+90% to Fire Resistance","Block chance: 25%\nArmour: 100","Old Shield"))));f.Level=f.SheetLevel=level;
                r=Judge(f,Known("\nRise of the Phoenix\n"));check(!Told(r).Contains("Fire Resistance"),$"a line about Fire hides Fire at Level {level} too: {r.Verdict} "+Told(r));
            }
            // Nor does an unread line of the wand hide what the focus is known to give.
            foreach(int later in new[]{0,1}){
                var w=Hero(3,Set(("Main I",Make("Wands","+20 to maximum Life\n-10% to all Elemental Resistances per Power Charge",name:"Old Wand")),("Off I",Make("Foci","+40% to Cold Resistance",name:"Old Focus"))));w.Level+=later;
                r=Judge(w,Make("Staves","+90 to maximum Life\n80% increased Spell Damage",name:"New Staff"));check(r.Verdict!="TAK" && Told(r).Contains("Cold Resistance"),"an unread line of the wand does not hide the loss of the focus, "+later+": "+Told(r));
            }
            // The shield that comes off is read, so its loss counts even when another line of it is not.
            var g=Hero(3,Set(("Main I",Make("Wands","+20 to maximum Life",name:"Old Wand")),("Off I",Make("Shields","+40% to Cold Resistance\n+25% to Cold Resistance while on Low Life","Block chance: 25%\nArmour: 100","Old Shield"))));
            foreach(int later in new[]{0,1}){
                g.Level+=later;r=Judge(g,Make("Staves","+90 to maximum Life\n80% increased Spell Damage",name:"New Staff"));
                check(r.Verdict!="TAK" && Told(r).Contains("Cold Resistance"),"an unread line of the shield does not hide what its other line gives, "+later+": "+Told(r));
            }
        }
        // 9. A saved card follows the way out that is chosen now.
        {
            var p=Hero(3,Set(("Amulet",Make("Amulets","+90 to maximum Life",name:"Old Charm"))));var item=Make("Amulets","+10 to maximum Life\n+5 to maximum Mana",name:"Weak Charm");
            var saved=Judge(p,item,.05);var gold=new State{UseApi=true,ProviderId="google",UiLanguage="en",ReplyLanguage="en",PreferGold=true};
            check(saved.Out is {Way:"DISENCHANT"} && Disposal.Again(saved.Out,item,true) is {Way:"SELL"} sold && sold==Ask(p,[item],[(.05,"")],state:gold).Single().Out && Disposal.Again(saved.Out,item,false)==saved.Out && Disposal.Again(null,item,true)==null,"Prefer Gold reaches a saved card");
        }
        // 10. A Unique of the guide that is not better now.
        {
            var p=Hero(3,Set(("Amulet",Make("Amulets","+90 to maximum Life",name:"Old Charm"))));p.TargetBuild=new BuildBlueprint{Title="Guide",Verified=true,UniqueDependencies=["Guide Charm"]};
            var r=Ask(p,[Make("Amulets","+20 to maximum Life\n+5 to maximum Mana",name:"Guide Charm",rarity:"Unique")],[(.05,"")],.95).Single();
            check(r.Verdict=="KORU" && r.Out==null && Told(r).Contains("guide"),"a Unique of the guide is told to be kept: "+Told(r));
        }
        // 11. The cap the player typed is that of the three elements.
        {
            var p=Hero(3,Set(("Amulet",Make("Amulets","+13% to Chaos Resistance\n+10 to maximum Life",name:"Old Charm"))));p.Cap=80;foreach(string k in Item.Res)p.Totals[k]=82;
            var next=Make("Amulets","+7% to Chaos Resistance\n+60 to maximum Life",name:"Next Charm");
            check(Judge(p,next) is var c && c.Verdict=="TAK","Chaos Resistance above 75% is no loss: "+Told(c));p.Totals["Chaos res"]=78;check(Judge(p,next) is var d && d.Verdict!="TAK" && Told(d).Contains("Chaos"),"below it is: "+Told(d));
        }
        // 1. What decides about a saved answer decides about the waiting one.
        {
            var p=Hero(1,Set());p.Skills.Add(new("Lightning Arrow",9,false,"60 Dex"));string build=LiveBuild.Signature(p),key=ReviewLog.BuildKey(p);
            p.GemSeen["Lightning Arrow"]=p.EffectiveLevel;check(key!=ReviewLog.BuildKey(p) && build!=LiveBuild.Signature(p),"a gem that was seen again changes both records of the build");
        }
    }
    static void Records(Action<bool,string> check){
        string root=Path.Combine(Path.GetTempPath(),"lens-audit-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(root);
            string dir=Path.Combine(root,"held");var store=new Store(dir);var state=State.Fresh();state.Active.Name="Held Hero";state.Active.Level=10;store.Save(state);
            string main=store.FilePath;
            // While a record is replaced there is always one to open. ReplaceFile moved the old one away first.
            for(int level=11;level<14;level++){state.Active.Level=level;store.Save(state);}
            check(new Store(dir).Load().Active.Level==13 && JsonSerializer.Deserialize<State>(File.ReadAllText(main+".bak"))!.Active.Level==12,"the backup holds the record before the last one");
            check(Directory.GetFiles(dir,"*.tmp").Length==0,"nothing is left beside the record");
            // Another program that holds the backup does not stop the save, one that holds the record for a moment is waited for.
            using(File.Open(main+".bak",FileMode.Open,FileAccess.Read,FileShare.Read)){state.Active.Level=14;store.Save(state);}
            check(new Store(dir).Load().Active.Level==14,"a held backup does not cost the player a change");
            void Held(string file,Action act){var held=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);var free=Task.Run(async()=>{await Task.Delay(60);held.Dispose();});act();free.Wait();}
            Held(main,()=>{state.Active.Level=15;store.Save(state);});
            check(new Store(dir).Load().Active.Level==15,"a record held for a moment is written after it");
            using(File.Open(main,FileMode.Open,FileAccess.Read,FileShare.Read)){
                state.Active.Level=16;bool refused=false;try{store.Save(state);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){refused=true;}
                check(refused,"a record that stays held is still an error");
            }
            check(new Store(dir).Load().Active.Level==15 && Directory.GetFiles(dir,"*.tmp").Length==0,"and the old record is whole");
            // Copies dated tomorrow or later pushed out the one of today.
            string old=Path.Combine(root,"clock");var late=new Store(old);state=State.Fresh();late.Save(state);Directory.CreateDirectory(late.BackupFolder);
            for(int day=1;day<=8;day++)File.WriteAllText(Path.Combine(late.BackupFolder,$"profiles-{DateTime.Today.AddYears(1).AddDays(day):yyyy-MM-dd}.json"),"{}");
            state.Active.Level=9;late.Save(state);
            check(File.Exists(Path.Combine(late.BackupFolder,$"profiles-{DateTime.Today:yyyy-MM-dd}.json")),"a clock that ran ahead does not cost today's copy");
            // What is left of an old history is no reason to refuse to open.
            string bare=Path.Combine(root,"bare");Directory.CreateDirectory(bare);File.WriteAllText(Path.Combine(bare,$"reviews-{Guid.NewGuid():N}.json.unfinished"),"[{");
            check(new Store(bare).Load().Profiles.Count==1,"an unfinished history alone does not keep the player out");
            // History.
            var hero=Hero(1,("Ring L",Make("Rings","+10 to maximum Life",name:"Worn Loop")));var logs=Path.Combine(root,"logs");var log=new ReviewLog(logs,hero.MemoryId);
            Item[] One(int n)=>[Make("Rings",$"+{n} to maximum Life",name:"Loop "+(char)('A'+n))];
            LootReply Reply(Item item)=>new(item.Name,"KORU","Reason","",""){Candidate=1};
            bool Note(int n){var items=One(n);return log.Record(hero,items,[Reply(items[0])]);}
            check(Note(1),"a history is written");
            string rows=Path.Combine(logs,$"reviews-{hero.MemoryId:N}.json");
            using(File.Open(rows,FileMode.Open,FileAccess.Read,FileShare.Read))check(!Note(2) && log.Available,"a held history says so and goes on");
            check(Note(3) && new ReviewLog(logs,hero.MemoryId).Rows.Count==3,"the next reply writes what was missing");
            File.WriteAllText(rows+".tmp","[{");check(Note(4),"a leftover does not end the history");
            File.WriteAllText(rows+".unfinished","[{");check(log.Clear() && Directory.GetFiles(logs).Length==0,"clearing the history leaves nothing");
            // A record somebody edited by hand.
            var wrong=new WrongCalls(Path.Combine(root,"wrong"));Directory.CreateDirectory(Path.Combine(root,"wrong"));
            File.WriteAllText(wrong.FilePath,"[{\"Item\":\"x\",\"Verdict\":\"TAK\",\"Slot\":\"Belt\",\"Gear\":{\"Belt\":null}}]");
            var belt=Make("Belts","+10 to maximum Life");
            check(!wrong.Add(WrongCall.From(hero,belt,Reply(belt),true)) && wrong.Count==null,"a damaged list of wrong verdicts is reported, not a crash");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    static void Items(Action<bool,string> check){
        // The sentence below every quiver switched off the checks of Attributes and Resistances, and deleted the totals on a swap.
        foreach(string tail in new[]{"",Help}){
            string how=tail==""?"without the sentence":"with the sentence every quiver has";
            var p=Hero(1,Set(("Off I",Make("Quivers","+20% to Fire Resistance",name:"Old Quiver",tail:tail)),("Boots",Make("Boots","30% increased Movement Speed\n+35% to Cold Resistance","Evasion Rating: 200",name:"Old Boots"))));
            var boots=Make("Boots","30% increased Movement Speed\n+90 to maximum Life","Evasion Rating: 1400",name:"New Boots");
            check(Judge(p,boots) is {Verdict:not "TAK",LocalGuard.Length:>0},"boots that lose the cold cap stay off "+how);
            check(Defence.For(p,boots,"Boots").Length>0,"the change of Evasion is told "+how);
            p.Record("Off I",Make("Quivers","+20% to Fire Resistance\n+90 to maximum Life",name:"New Quiver",tail:tail),true);
            check(p.Totals.GetValueOrDefault("Cold res")==75 && p.Totals.GetValueOrDefault("Dex")==150,"a new quiver leaves the other totals "+how);
            check(Judge(p,boots) is {Verdict:not "TAK",LocalGuard.Length:>0},"and the boots stay off after it "+how);
        }
        // The detailed view writes the range of a negative roll with two signs.
        var plain=Make("Amulets","-30% to Lightning Resistance\n+90 to maximum Life",rarity:"Unique",name:"Storm Eye");
        var full=Make("Amulets","{ Unique Modifier — Elemental, Lightning, Resistance }\n-30(-35--30)% to Lightning Resistance\n{ Unique Modifier — Life }\n+90(80-100) to maximum Life",rarity:"Unique",name:"Storm Eye");
        check(plain["Lightning res"]==-30 && full["Lightning res"]==-30 && full.Unknown.Count==0 && full["Life"]==90,"a negative roll reads the same in both views");
        var signs=Make("Rings","+5(-10-10)% to Fire Resistance\n-7(-12--6)% to amount of Damage Prevented by Deflection",rarity:"Unique");
        check(signs.Lines.SequenceEqual(["+5% to Fire Resistance","-7% to amount of Damage Prevented by Deflection"]),"every signed range goes");
        var tier=ModTiers.Of(Reader.Parse("Item Class: Rings\nRarity: Rare\nTest Loop\nRuby Ring\n--------\nItem Level: 80\n--------\n{ Suffix Modifier \"of X\" (Tier: 2) — Attribute }\n-12(-15--10) to Strength"));
        check(tier.All(t=>!t.Text.Contains('(')),"and leaves no brackets beside a tier");
        // "Unscalable Value" stands behind a rule in the detailed view and hid the rule.
        var worn=("Body",Make("Body Armours","+110 to maximum Life","Evasion Rating: 800",name:"Old Coat"));
        foreach(string rule in new[]{"You have no Spirit","Can't use Body Armour","Blood Magic"}){
            var p=Hero(1,("Main I",Make("Bows","+5 to Dexterity",Bow)),worn,("Helmet",Make("Helmets","+50 to maximum Life","Evasion Rating: 300",name:"Old Hood")));
            Item One(string mods)=>Make("Helmets",mods,"Evasion Rating: 500",name:"Strange Mask",rarity:"Unique");
            LootReply a=Judge(p,One("+60 to maximum Life\n"+rule)),b=Judge(p,One("{ Unique Modifier — Life }\n+60(50-70) to maximum Life\n{ Unique Modifier }\n"+rule+" — Unscalable Value"));
            check(a.Verdict==b.Verdict && a.Losses==b.Losses && a.Gains==b.Gains && a.LocalGuard==b.LocalGuard,$"\"{rule}\" means the same in both views: {a.Losses} | {b.Losses}");
        }
        // The same for a line that changes the damage of the weapon, and for ranges in lines that decide which totals stay.
        {
            string quill=Known("\nQuill Rain\n").Raw;
            foreach(string line in new[]{"40% less Attack Damage — Unscalable Value","40(50-30)% less Attack Damage"})
                check(Reader.Parse(quill.Replace("40% less Attack Damage","{ Unique Modifier }\n"+line)).Rate==Reader.Parse(quill).Rate && Reader.Parse(quill).Rate<20,"the damage of a weapon is the same in both views: "+line);
            foreach(var (name,simple,ranged) in new[]{("The Brass Dome","-8% to all Maximum Elemental Resistances","-8(-10--5)% to all Maximum Elemental Resistances"),("Shankgonne","Gain Deflection Rating equal to 20% of Armour","Gain Deflection Rating equal to 20(15-25)% of Armour")}){
                string raw=Known("\n"+name+"\n").Raw;check(raw.Contains(simple),name+" has the line");
                int Kept(Item i){string slot=Slots.For(i.Kind)[0];var p=Hero(2,Set((slot,Make(i.Kind=="Body"?"Body Armours":"Boots","+10 to maximum Life","Armour: 50","Old "+slot))));p.Record(slot,i,true);return p.Totals.Count;}
                int a=Kept(Reader.Parse(raw)),b=Kept(Reader.Parse(raw.Replace(simple,"{ Unique Modifier }\n"+ranged)));check(a==b && a>=7,$"{name} keeps the same totals in both views: {a} {b}");
            }
        }
        // Every Unique of the game, written the way the detailed view does it, with a story below.
        {
            var other=new List<string>();int read=0;
            // The totals that stay when it goes on. An unread line may take some along.
            string Left(Item i){
                string slot=Slots.For(i.Kind)[0];var p=Hero(2,(slot,Reader.Parse(string.Join("\n",i.Raw.Split('\n').TakeWhile(l=>!l.StartsWith("Item Level:")))+"\nItem Level: 82")));
                p.Record(slot,i,true);return string.Join(",",p.Totals.OrderBy(x=>x.Key,StringComparer.Ordinal));
            }
            string Seen(Item i)=>string.Join("|",i.Stats.OrderBy(x=>x.Key,StringComparer.Ordinal))+"#"+string.Join("|",i.Lines)+"#"+string.Join("|",i.Effects)+"#"+Left(i)+"#"+i.Rate+"#"+i.Unsettled+"#"+string.Join("|",i.Grants)+"#"+i.Corrupt;
            foreach(string text in File.ReadAllText(Corpus).Split("\n====\n")){
                var rows=text.Trim().Split('\n').SkipWhile(l=>!l.StartsWith("Item Class:")).ToArray();int at=Array.FindIndex(rows,l=>l.StartsWith("Item Level:"));
                if(at<0 || at==rows.Length-1)continue;
                var told=rows[..(at+1)].ToList();
                foreach(string row in rows[(at+1)..]){
                    if(row.StartsWith("---") || row is "Corrupted" or "Mirrored" || row.StartsWith("Grants Skill") || row.StartsWith("Can only be")){told.Add(row);continue;}
                    told.Add(row.EndsWith("(implicit)")?"{ Implicit Modifier }":"{ Unique Modifier }");
                    var number=System.Text.RegularExpressions.Regex.Match(row,@"\d+(?:\.\d+)?");
                    told.Add(!number.Success?row+" — Unscalable Value":row[..(number.Index+number.Length)]+(row[..number.Index].Contains('-')?$"(-99-{number})":$"({number}-{number})")+row[(number.Index+number.Length)..]);
                }
                Item a=Reader.Parse(string.Join("\n",rows)),b=Reader.Parse(string.Join("\n",[..told,"--------","A tale of the old king,","whose Life was equal to his bonus."]));read++;
                if(Seen(a)!=Seen(b))other.Add(a.Name);
            }
            check(read>400 && other.Count==0,$"{read} Uniques read the same in both views: "+string.Join(", ",other));
        }
        // Nobody holds two wands or two sceptres.
        {
            Item wand=Make("Wands","60% increased Spell Damage",name:"Old Wand"),sceptre=Make("Sceptres","+10 to Strength","Spirit: 100",name:"Old Sceptre");
            var p=Hero(3,("Main I",wand),("Off I",sceptre));
            Item next=Make("Wands","80% increased Spell Damage\n15% increased Cast Speed",name:"New Wand"),other=Make("Sceptres","+10 to Strength\n40% increased Spell Damage","Spirit: 100",name:"New Sceptre");
            check(Judge(p,next,slot:"Off I") is {Slot:"Main I"},"a new wand goes where the old one is");
            check(Judge(p,other,slot:"Main I") is {Slot:"Off I"},"a new sceptre goes where the old one is");
            check(Compare.All(p,next)[0].Slot=="Main I" && Compare.All(p,other)[0].Slot=="Off I","the local table agrees");
            p=Hero(3,("Main I",wand));
            check(Compare.All(p,next)[0].Slot=="Main I" && Judge(p,next,slot:"Off I").Slot=="Main I","one wand and an empty hand");
        }
        // The Quality of a catalyst.
        string Cold(int roll,int by)=>$"{{ Suffix Modifier \"of X\" (Tier: 3) — Elemental, Cold, Resistance{(by>0?$" — {by}% Increased":"")} }}\n+{roll}(26-30)% to Cold Resistance";
        foreach(string line in new[]{"Quality (Resistance Modifiers): +20% (augmented)","Quality: +20% (Resistance Modifiers)","Quality: +20% (augmented)"}){
            var ring=Make("Rings",Cold(29,20),line);
            check(ring is {Quality:20,Unknown.Count:0} && ring["Cold res"]==34,$"{line}: 29% raised by 20% is 34%, not {ring["Cold res"]}%");
        }
        check(Make("Rings","{ Implicit Modifier }\n2.9(2-4) Life Regeneration per second — Unscalable Value").Unknown.Count==0,"a value that does not scale is read as it is");
        check(Make("Rings","{ Prefix Modifier \"X\" (Tier: 1) — Life — 20% Increased }\n2.9(2-4) Life Regeneration per second")["Life/s"]==3.48,"parts of a number are kept");
        // The story below a Unique is no modifier.
        foreach(bool heads in new[]{true,false}){
            string mods=heads?"{ Implicit Modifier — Mana }\n+20(20-30) to maximum Mana (implicit)\n--------\n{ Unique Modifier — Life }\n+60(50-70) to maximum Life":"+20 to maximum Mana (implicit)\n--------\n+60 to maximum Life";
            foreach(string after in new[]{"","\n--------\nCorrupted","\n--------\nNote: ~b/o 5 exalted"}){
                var tale=Make("Amulets",mods,rarity:"Unique",name:"Quiet Eye",tail:"Two eyes to see,\none other to be the bonus of all effects."+after);
                check(tale.Unknown.Count==0 && tale["Life"]==60 && tale["Mana"]==20 && tale.Corrupt==after.Contains("Corrupted"),"the story of a Unique stays out "+heads+after.Length);
            }
            var odd=Make("Amulets",mods,rarity:"Unique",name:"Quiet Eye",tail:heads?"{ Unique Modifier }\nEverything is quiet":"Everything is quiet for 5 seconds");
            check(odd.Unknown.Count==1,"an unread modifier is never taken for a story "+heads);
        }
        check(Make("Helmets","Blood Magic","Evasion Rating: 63",rarity:"Unique").Unknown.Count==1,"the only section holds modifiers");
        // The sentence above the name of an item the character cannot use now.
        const string warning="You cannot use this item. Its stats will be ignored\n--------\n";
        Item ready=Make("Rings","+30% to Fire Resistance"),shut=Make("Rings","+30% to Fire Resistance",head:warning);
        check(shut.Name=="Next" && shut.Base=="Test Base" && shut.Raw==ready.Raw && shut.Unknown.Count==0,"the sentence is not the name of the item, and it is the same item");
        // An explanation in brackets.
        var leech=Make("Rings","{ Prefix Modifier \"X\" (Tier: 1) — Life }\nLeech 5% of Physical Attack Damage as Life\n(Leeched Life is recovered over time.\nSeveral other effects can happen at once)\n+20 to maximum Life");
        check(leech.Unknown.Count==0 && leech["Life"]==20,"an explanation is no modifier");
        // One whose end is not where it should be may not take the modifiers below it along in silence.
        foreach(string end in new[]{"more help).","more help"}){
            var open=Make("Rings","+10 to Strength\n(Some help\n"+end+"\n+30% to Fire Resistance\n+40 to maximum Life");
            check(open["Fire res"]==30 && open["Life"]==40 || open.Unknown.Count>0,$"an explanation that ends with \"{end}\" hides no modifier: "+string.Join(" | ",open.Unknown));
        }
        // Currency cannot change these.
        var hero=Hero(1,("Boots",Make("Boots","30% increased Movement Speed\n+80 to maximum Life\n+30% to Fire Resistance\n+28% to Cold Resistance","Evasion Rating: 120","Swift Trail")));hero.Level=hero.SheetLevel=47;foreach(string k in Item.Res)hero.Totals[k]=40;hero.Totals["Life"]=1128;hero.Totals["Str"]=60;hero.Totals["Dex"]=100;hero.Totals["Int"]=90;hero.Totals["Spirit"]=60;
        Item Weak(string tail)=>Make("Boots","25% increased Movement Speed\n+31% to Lightning Resistance\n+6 to Strength","Evasion Rating: 90","Raw Trail",tail:tail);
        check(UpgradePath.For(hero,Weak(""),"Boots")!=null,"boots with room can be improved: "+string.Join(", ",ModTiers.Of(Weak("")).Select(t=>t.Name+" "+t.Place(47)))+" wanted "+UpgradePath.Wanted(hero,Weak(""),"Boots").Length+" gap "+Compare.All(hero,Weak(""))[0].Gap);
        foreach(string mark in new[]{"Sanctified","Unmodifiable","Twice Corrupted","Corrupted","Mirrored"})check(UpgradePath.For(hero,Weak(mark),"Boots")==null,"no currency for "+mark);
        check(Make("Rings","{ Fractured Prefix Modifier \"X\" (Tier: 1) — Life }\n+60(50-70) to maximum Life (fractured)\n{ Desecrated Suffix Modifier \"of Y\" (Tier: 1) — Attribute }\n+10(9-12) to Strength (desecrated)") is {Prefixes:1,Suffixes:1},"fractured and desecrated modifiers are counted");
        // Taking off what turns Armour into Evasion.
        {
            const string rule="Convert All Armour to Evasion Rating";
            var plainCoat=Make("Body Armours","+50 to maximum Life","Armour: 40\nEvasion Rating: 260",name:"Plain Coat");
            var odd=Make("Body Armours","+50 to maximum Life\n"+rule,"Evasion Rating: 260",name:"Odd Coat",rarity:"Unique");
            (string,Item) helm=("Helmet",Make("Helmets","+50 to maximum Life","Armour: 228",name:"Iron Hood"));
            double Moved(Item from,Item to){var p=Hero(2,("Body",from),helm);p.Totals.Remove("Armour");p.Totals.Remove("Evasion");return Rules.Changes(p,to,"Body").Where(x=>x.Key=="Evasion").Sum(x=>x.Delta);}
            double on=Moved(plainCoat,odd),off=Moved(odd,plainCoat);
            check(on>0 && off<0,$"on brings {on:0} Evasion, off takes {off:0}");
        }
    }
}
