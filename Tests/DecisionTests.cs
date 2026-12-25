using System.Net;
using System.Text.Json;
using Lens;

// The option-only Gemini path: request shape, local numbers, certainty, guards and refusals. No network.
static class DecisionTests {
    sealed class Fake(string reply):HttpMessageHandler {
        public string Uri="",Key="",Body="";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            Uri=r.RequestUri!.ToString();Key=string.Join("",r.Headers.GetValues("x-goog-api-key"));Body=await r.Content!.ReadAsStringAsync(token);
            return new(HttpStatusCode.OK){Content=new StringContent(reply)};
        }
    }
    static Item Make(string cls,string name,string baseName,string extra,params string[] mods)=>Reader.Parse(
        $"Item Class: {cls}\nRarity: Rare\n{name}\n{baseName}\n--------\n{(cls=="Rings"?"":"Evasion Rating: 33\n--------\n")}{extra}Item Level: 60\n--------\n"+string.Join("\n",mods));
    static object Odds(string choice,params (string,double)[] odds)=>new{choice,probabilities=odds.ToDictionary(x=>x.Item1,x=>x.Item2),confidence=odds[0].Item2};
    static string Answers(object decision,string? slot=null)=>JsonSerializer.Serialize(slot==null?
        new Dictionary<string,object>{["decision"]=decision}:new Dictionary<string,object>{["decision"]=decision,["slot"]=new{choice=slot}});

    public static void Run(Action<bool,string> check){
        var s=new State{UseApi=true,ProviderId="google",ReplyLanguage="en"};
        Words.Apply(s);
        var p=s.Active;p.Name="SENSITIVE_HERO";p.Notes="PRIVATE_NOTE";
        void Sheet(int level){p.Level=p.SheetLevel=level;p.SheetAt=DateTimeOffset.UtcNow;p.SheetDerived=false;}
        p.Totals["Fire res"]=110;p.Totals["Dex"]=100;p.Totals["Str"]=50;p.Totals["Int"]=50;
        p.Record("Boots",Make("Boots","Old Trail","Leather Boots","","+10 to maximum Life","+20% to Fire Resistance"));
        Sheet(60);
        var better=Make("Boots","Storm Trail","Leather Boots","","+60 to maximum Life","+15% to Fire Resistance");
        check(better.Unknown.Count+p.At("Boots")!.Unknown.Count==0,"fixture items are fully read: "+string.Join("; ",better.Unknown));
        const string model=DecisionModel.Id;
        LootReply? One(Item item,string answer,out string detail){
            var r=new UniversalRequest(p,s,model,[item]);
            return r.Read(p,s,model,answer,out _,out detail).SingleOrDefault();
        }
        var request=new UniversalRequest(p,s,model,[better]);
        using(var doc=JsonDocument.Parse(request.Prompt)){
            var root=doc.RootElement;string input=root.GetProperty("input").GetString()!;
            check(request.Choice && root.GetProperty("model").GetString()==model && root.GetProperty("questions").EnumerateObject().Select(x=>x.Name).SequenceEqual(["decision","worth"]),"decision model gets options, one slot needs no slot question");
            check(!input.Contains("SENSITIVE_HERO") && !input.Contains(p.MemoryId.ToString("N")[..10]) && !input.Contains("\"id\"") && !input.Contains(Prompts.Boundary),"decision input holds no identity and no writing instructions");
            check(input.Contains("Storm Trail") && input.Contains("Old Trail") && input.Contains("Requirements Boots: met"),"decision input has both items and the calculated requirement line");
        }
        string sure=Answers(Odds("EQUIP",("EQUIP",.93),("KEEP",.07)));
        var wire=new Fake("{\"answers\":"+sure+",\"usage\":{}}");
        using(var client=new HttpClient(wire)){
            var reply=Provider.Find("google")!.Send(client,model,"synthetic-test-token",request.Prompt,default).GetAwaiter().GetResult();
            check(reply.Error==ApiError.None && wire.Uri=="https://generativelanguage.googleapis.com/v1beta/decisions" && wire.Key=="synthetic-test-token" &&
                !wire.Body.Contains("synthetic-test-token") && wire.Body==request.Prompt,"decision request uses its fixed endpoint and header key");
            var row=request.Read(p,s,model,reply.Text).Single();
            check(row.Verdict=="TAK" && row.Slot=="Boots" && row.Certainty==.93 && row.Reason=="" && row.Gains=="50 Life" && row.Losses=="5% Fire Resistance","sure answer becomes a verdict with calculated gains and losses "+row);
        }
        var plain=new UniversalRequest(p,s,"gemini-3.5-flash-lite",[better]);
        check(!plain.Choice && plain.Prompt.Contains("Requirements Boots: met") && plain.Route!=request.Route,"written models get the same requirement line and a separate history");
        s.UseApi=false;
        check(!new UniversalRequest(p,s,model,[better]).Choice,"manual transfer never uses the option format");
        s.UseApi=true;

        var close=One(better,Answers(Odds("EQUIP",("EQUIP",.53),("KEEP",.47))),out _)!;
        check(close.Verdict=="TAK" && close.Reason=="" && close.Gains=="50 Life","53 percent equip is equip");
        check(One(better,Answers(Odds("KEEP",("EQUIP",.3),("KEEP",.7))),out _)!.Verdict=="KORU","30 percent equip is keep");
        check(One(better,Answers(Odds("KEEP",("EQUIP",.3),("STASH",.25),("KEEP",.4),("SELL",.05))),out _)!.Verdict=="TAK","sides are added up before they are compared");
        var unsure=One(better,Answers(Odds("CHECK",("CHECK",.6),("EQUIP",.1),("KEEP",.3))),out _)!;
        check(unsure.Verdict=="KORU" && unsure.Certainty is >.74 and <.76 && unsure.Reason=="","missing information is never the answer when both items are recorded");
        check(One(better,Answers(Odds("CHECK",("CHECK",1))),out _)!.Verdict=="KORU","no side at all leaves the worn item");
        var split=One(better,Answers(Odds("SELL",("SELL",.5),("KEEP",.45),("EQUIP",.05))),out _)!;
        check(split.Verdict=="KORU" && split.Certainty is >.94 and <.96,"not wearing is certain but selling is not, so the item is kept");
        var saved=JsonSerializer.Deserialize<LootReply>("{\"Leaning\":\"TAK\","+JsonSerializer.Serialize(close)[1..])!;
        check(saved.Certainty==close.Certainty && saved.Verdict=="TAK","records of 1.10.0 with a leaning still open");
        check(request.Route.StartsWith("u9/",StringComparison.Ordinal) && plain.Route.StartsWith("u1/",StringComparison.Ordinal),"undecided answers of 1.10.0 are not reused, other models keep their history");

        string Bare(string body){var root=System.Text.Json.Nodes.JsonNode.Parse(body)!;root["questions"]!.AsObject().Remove("worth");return root.ToJsonString();}
        // An item that is not worn names what to do with it.
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        Item Junk(string rarity,string extra,params string[] mods)=>Reader.Parse($"Item Class: Boots\nRarity: {rarity}\nDull Trail\n{(rarity=="Magic"?"":"Leather Boots\n")}--------\n{extra}Evasion Rating: 33\n--------\nItem Level: 60\n--------\n"+string.Join("\n",mods));
        LootReply Lost(Item item,double? trade=0,double yes=.1){
            var body=new Dictionary<string,object>{["decision"]=Odds("KEEP",("EQUIP",yes),("KEEP",1-yes))};
            if(trade!=null)body["worth"]=Odds("SCRAP",("TRADE",trade.Value),("SCRAP",1-trade.Value));
            return One(item,JsonSerializer.Serialize(body),out _)!;
        }
        check(Lost(Junk("Rare","Quality: +12%\n","+5 to maximum Life")) is {Verdict:"KORU",Out:{Title:"Salvage et",Note:"12% Quality"}},"quality is pointed out as Salvage");
        check(Lost(Junk("Rare","","+5 to maximum Life")).Out is {Title:"Disenchant et",Note:"Regal Shard"},"plain rare is Disenchant");
        check(Lost(Junk("Magic","","+5 to maximum Life")).Out is {Title:"Disenchant et",Note:"Transmutation Shard"},"plain magic is Disenchant");
        check(Lost(Junk("Rare","Quality: +12%\n","+5 to maximum Life"),.8).Out is {Title:"Trade fiyatına bak",Note:"Satılmazsa: Salvage et (12% Quality)"},"an item others want asks for its price and still names the quality");
        check(Lost(Junk("Rare","","+95 to maximum Life"),null).Out!.Trade && !Lost(Junk("Rare","","+5 to maximum Life"),null).Out!.Trade,"without the extra answer the application judges strong modifiers itself");
        check(Lost(Junk("Unique","","+5 to maximum Life"),null).Out is {Trade:true,Way:"DISENCHANT"} && Lost(Junk("Unique","","+5 to maximum Life"),.4).Out!.Trade && !Lost(Junk("Unique","","+5 to maximum Life"),.1).Out!.Trade,"a unique asks for its price unless the model is sure that nobody looks for it");
        s.PreferGold=true;
        check(Lost(Junk("Rare","","+5 to maximum Life")).Out is {Title:"Sat",Note:"Gold"} && Lost(Junk("Rare","Quality: +12%\n","+5 to maximum Life")).Out!.Way=="SALVAGE","the Gold setting replaces shards but not quality");
        s.PreferGold=false;
        check(Lost(Junk("Rare","","+60 to maximum Life"),0,.9).Out==null && Lost(p.At("Boots")!) is {Out:null,Worn:true,Verdict:"KORU"},"an item to wear or already worn has no such line");
        var again=JsonSerializer.Deserialize<LootReply>(JsonSerializer.Serialize(Lost(Junk("Rare","Quality: +12%\n","+5 to maximum Life"))))!;
        check(again.Out is {Title:"Salvage et",Note:"12% Quality"},"the line survives saving");
        Words.Apply(s);

        // Same two items asked from both sides.
        var pairs=new PairMemory();
        LootReply Both(Profile who,Item item,double yes,double? back){
            var r=new UniversalRequest(who,s,model,[item]){Pairs=pairs};
            if(back!=null)r.Reverse[0]=back.Value;
            return r.Read(who,s,model,Answers(Odds("KEEP",("EQUIP",yes),("KEEP",1-yes)))).Single();
        }
        var old=p.At("Boots")!;
        var swapped=request.Mirror(p,model,0,null);
        var after=JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p))!;after.Record("Boots",better,true);
        check(swapped is {Slot:"Boots"} && Bare(swapped.Value.Body)==Bare(new UniversalRequest(after,s,model,[old]).Prompt) && p.At("Boots")!.Name=="Old Trail","swapped question is exactly what the player's own swap would ask, and changes no record");
        check(!new UniversalRequest(after,s,model,[old]).Prompt.Contains("Last change",StringComparison.OrdinalIgnoreCase),"the model is not told which item was just chosen");
        foreach(var (yes,back) in new[]{(.4,.3),(.3,.4),(.7,.6),(.2,.1),(.9,.2),(.5,.5)}){
            pairs=new();
            var one=Both(p,better,yes,back);var two=Both(after,old,back,null);
            check((one.Verdict=="TAK")!=(two.Verdict=="TAK") && one.Verdict==(yes>back?"TAK":"KORU") && Math.Abs(one.Certainty!.Value-two.Certainty!.Value)<1e-9,$"swapping two items never gives the same answer twice {yes} {back}");
            pairs=new();
            if(yes!=back)check(Both(after,old,back,yes).Verdict==(yes>back?"KORU":"TAK"),$"the answer does not depend on which item was worn first {yes} {back}");
        }
        pairs=new();Both(p,better,.4,.3);
        check(new UniversalRequest(p,s,model,[better]){Pairs=pairs}.Mirror(p,model,0,null)==null,"a settled pair needs no second question");
        check(new UniversalRequest(p,s,model,[old]).Mirror(p,model,0,null)==null,"the worn item itself is not compared");
        check(DecisionModel.ReadExplanation("{\"text\":\"Bu aşamadabuild için maximum life ve fire resistance önemli.\"}")=="Bu aşamada build için Maximum Life ve Fire Resistance önemli.","glued words and lower case stat names are repaired");
        check(DecisionModel.ReadExplanation("{\"text\":\"Build'in rebuild planı builder içindir.\"}")=="Build'in rebuild planı builder içindir.","correct words stay as written");
        string turkish=DecisionModel.ExplainPrompt(p,better,close,"tr");
        check(turkish.Contains("devrik cümle kurma") && !DecisionModel.ExplainPrompt(p,better,close,"en").Contains("devrik"),"Turkish explanations get Turkish writing rules");

        // Totals are unknown or estimated after a swap. Only a known obstacle turns the verdict around.
        var blank=JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p))!;
        blank.Totals.Clear();blank.SheetDerived=true;
        LootReply On(Profile who,Item item){
            var r=new UniversalRequest(who,s,model,[item]);
            return r.Read(who,s,model,sure).Single();
        }
        Item Grip(string needs,params string[] mods)=>Reader.Parse($"Item Class: Boots\nRarity: Rare\nBlight Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\n{needs}Item Level: 60\n--------\n"+string.Join("\n",mods));
        var needy=Grip("Requires: Level 50, 57 Dex\n--------\n","+60 to maximum Life");
        var free=On(blank,needy);
        check(free.Verdict=="TAK" && free.LocalGuard==null && free.Reason=="Requires Dexterity 57.","an unknown attribute total names the requirement and leaves the verdict "+free);
        var known=JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p))!;known.SheetDerived=true;
        check(On(known,needy) is {Verdict:"TAK",Reason:""},"an estimated total that covers the requirement needs no remark");
        check(On(blank,Grip("","+60 to maximum Life")) is {Verdict:"TAK",Reason:""},"an unknown resistance total leaves the verdict");
        known.Totals["Fire res"]=90;
        check(On(known,Grip("","+60 to maximum Life","+10% to Fire Resistance")) is {Verdict:"TAK",Reason:""},"an estimated total above the cap needs no reserve");
        known.Totals["Fire res"]=80;
        var hurt=On(known,Grip("","+60 to maximum Life"));
        check(hurt.Verdict=="KORU" && hurt.Out==null && hurt.LocalGuard!=null && hurt.Reason.Contains("Fire Resistance") && !hurt.Reason.Contains("Confirm"),"a known loss still stops the swap and says what is lost "+hurt.Reason);
        var strange=Grip("","+60 to maximum Life","Grants the unreadable favour of a test");
        check(strange.Unknown.Count>0 && On(blank,strange).Verdict=="TAK","an unreadable line does not turn the verdict around");
        check(BatchPrompt.Verify(blank,[needy],new(needy.Name,"TAK","Boots","-","-"){Candidate=1,Slot="Boots"}).Verdict=="KONTROL","written models keep the stricter guard");

        Sheet(20);
        var heavy=Reader.Parse("Item Class: Boots\nRarity: Rare\nLate Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nRequires: Level 70, 180 Dex\n--------\nItem Level: 70\n--------\n+90 to maximum Life");
        var stash=One(heavy,Answers(Odds("STASH",("STASH",.95),("EQUIP",.05))),out _)!;
        check(stash.Verdict=="SAKLA" && stash.Conditions.Contains("Level 70") && stash.Conditions.Contains("Dexterity 180"),"stash condition is the calculated requirement "+stash.Conditions);
        check(new UniversalRequest(p,s,model,[heavy]).Prompt.Contains("Requirements Boots: NOT met, needs Level 70, Dexterity 180"),"unmet requirement is sent");
        Sheet(60);
        var vague=One(better,Answers(Odds("STASH",("STASH",.95),("EQUIP",.05))),out _)!;
        check(vague.Verdict=="TAK","stash without any unmet requirement is equip");
        var early=One(Reader.Parse(better.Raw.Replace("Item Level: 60","Requires: Level 70\n--------\nItem Level: 60")),Answers(Odds("EQUIP",("EQUIP",.95),("KEEP",.05))),out _)!;
        check(early.Verdict=="SAKLA" && early.Conditions=="Level 70","equip with an unmet level becomes stash with the level "+early.Verdict+early.Conditions);
        p.SheetDerived=true;
        check(!new UniversalRequest(p,s,model,[Reader.Parse(heavy.Raw.Replace("Level 70, ",""))]).Prompt.Contains("unverified"),"estimated totals after a swap are not reported as missing information");
        check(ItemFacts.Unmet(p,Reader.Parse(heavy.Raw.Replace("Level 70, ","")),"Boots")==null,"estimated totals never confirm a requirement");
        p.SheetDerived=false;

        var gloves=Make("Gloves","Storm Grip","Leather Gloves","","+60 to maximum Life");
        var none=One(gloves,Answers(Odds("EQUIP",("EQUIP",.99),("KEEP",.01))),out _)!;
        check(none.Verdict=="KONTROL" && none.NeedsGear && none.Gains=="?" && none.Reason.Contains("Gloves") && none.Reason.Contains("Ctrl+C"),"no recorded item names the slot and what to do, whatever the model picked");

        p.Record("Ring L",Make("Rings","Left Loop","Iron Ring","","+5 to maximum Life"));p.Record("Ring R",Make("Rings","Right Loop","Iron Ring","","+50 to maximum Life"));
        var ring=Make("Rings","New Loop","Iron Ring","","+40 to maximum Life");
        var rings=new UniversalRequest(p,s,model,[ring]);
        using(var doc=JsonDocument.Parse(rings.Prompt))
            check(doc.RootElement.GetProperty("questions").GetProperty("slot").GetProperty("criteria").EnumerateObject().Select(x=>x.Name).Order().SequenceEqual(["Ring_L","Ring_R"]),"two slots ask which one to replace");
        var placed=One(ring,Answers(Odds("EQUIP",("EQUIP",.9),("KEEP",.1)),"Ring_L"),out _)!;
        check(placed.Slot=="Ring L" && placed.Gains=="35 Life","model picks the slot and the numbers follow it");
        check(One(ring,Answers(Odds("EQUIP",("EQUIP",.9),("KEEP",.1)),"Helmet"),out var where)==null && where=="reply_choice","foreign slot is refused");
        foreach(var (bad,name) in new[]{
            (Answers(Odds("BUY",("BUY",.9),("KEEP",.1))),"vendor action for loot"),
            (Answers(Odds("EQUIP",("KEEP",.9),("SELL",.1))),"choice without a probability"),
            (Answers(Odds("EQUIP",("EQUIP",1.4),("KEEP",.1))),"impossible probability"),
            ("{}","empty answer"),("[]","wrong shape"),("not json","text")})
            check(One(better,bad,out var why)==null && why=="reply_choice",name+" is refused");

        // Two items for one slot arrive with separate questions, so the application settles them.
        var best=Make("Boots","Best Trail","Leather Boots","","+90 to maximum Life","+30% to Fire Resistance");
        var pair=new UniversalRequest(p,s,model,[better,best]);
        string both=JsonSerializer.Serialize(new{decision_1=Odds("EQUIP",("EQUIP",.95),("KEEP",.05)),decision_2=Odds("EQUIP",("EQUIP",.9),("KEEP",.1))});
        var rows=pair.Read(p,s,model,both);
        check(rows.Length==2 && rows.Single(r=>r.Verdict=="TAK").Name=="Best Trail" && rows.Single(r=>r.Name=="Storm Trail").Verdict=="KORU","only one item is suggested for one slot");

        foreach(var i in new[]{better,best}){i.Vendor=true;}
        var shop=new UniversalRequest(p,s,model,[better,best]);
        check(shop.Prompt.Contains("\"BUY\"") && !shop.Prompt.Contains("\"SELL\""),"vendor offers get buying options");
        var offers=shop.Read(p,s,model,JsonSerializer.Serialize(new{decision_1=Odds("PASS",("PASS",.9),("BUY",.1)),decision_2=Odds("BUY",("BUY",.5),("TEMP",.4),("PASS",.1))}));
        check(offers.Length==2 && offers.Single(r=>r.Name=="Best Trail").Verdict is "VALUE" && offers.Single(r=>r.Name=="Storm Trail").Verdict=="PASS","vendor reply is read, a missing price stays a price check");
        better.Vendor=best.Vendor=false;

        string bow(string name,int low,int high)=>$"Item Class: Bows\nRarity: Rare\n{name}\nCrude Bow\n--------\nPhysical Damage: {low}-{high}\nAttacks per Second: 1.00\n--------\nItem Level: 60\n--------\n+{high-low} to Accuracy Rating";
        string main=Slots.For("Bows").First(x=>Slots.Set(x)==p.Set);
        p.Record(main,Reader.Parse(bow("Old Bow",20,40)));
        var strong=Reader.Parse(bow("New Bow",80,120));
        var dps=One(strong,Answers(Odds("EQUIP",("EQUIP",.95),("KEEP",.05))),out _)!;
        check(new UniversalRequest(p,s,model,[strong]).Prompt.Contains($"Weapon DPS {main}: 30 -\\u003E 100") && dps.Gains.StartsWith("70 Weapon DPS",StringComparison.Ordinal),"weapon DPS is calculated, sent and shown first "+dps.Gains);

        string ask=DecisionModel.ExplainPrompt(p,better,close,"en");
        check(ask.Contains("The decision is final: equip.") && ask.Contains("Do not question or change the decision") && !ask.Contains("SENSITIVE_HERO"),"explanation request carries the finished decision");
        check(DecisionModel.ReadExplanation("{\"text\":\"Life matters here. Cold drops from 76 to 41. Boots stay strong.\"}")=="Life matters here. Boots stay strong." &&
            DecisionModel.ReadExplanation("{\"text\":\"You gain 50 Life.\"}")=="" && DecisionModel.ReadExplanation("oops")=="","a sentence with its own numbers is dropped");
        check(!DecisionModel.Is("openai",model) && !DecisionModel.Is("google","gemini-3.5-flash-lite"),"other providers and models keep the written path");
        Words.Apply(new State());
    }
}
