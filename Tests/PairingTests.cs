using System.Text.Json;
using Lens;
// Two finds worn at once. The model is played by a list of answers, nothing is sent.
static class PairingTests {
    static Item Make(string kind,string name,string mods,string needs="",int level=0)=>Reader.Parse($"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n"+
        (kind is "Boots" or "Gloves"?"Evasion Rating: 120\n--------\n":"")+
        (needs==""&&level==0?"":$"Requires: Level {Math.Max(level,1)}{(needs==""?"":", "+needs)}\n--------\n")+$"Item Level: 60\n--------\n{mods}");
    static readonly State state=new(){UseApi=true,ProviderId="google",ReplyLanguage="en",UiLanguage="en"};
    static Profile Hero(){
        var p=new Profile{Name="Hero",Class="Ranger",Plan=Profile.Plans[2],Level=60,SheetLevel=60,SheetAt=DateTimeOffset.UtcNow};
        p.Record("Ring L",Make("Rings","Old Loop","+40 to maximum Life\n+30% to Fire Resistance"));
        p.Record("Ring R",Make("Rings","Other Loop","+90 to maximum Life\n+30% to Cold Resistance\n+25% to Lightning Resistance"));
        p.Record("Boots",Make("Boots","Old Walk","+20% to Cold Resistance\n20% increased Movement Speed"));
        p.Record("Gloves",Make("Gloves","Old Grip","+40 to maximum Life"));
        p.Record("Belt",Make("Belts","Old Cord","+50 to maximum Life"));
        foreach(string k in Item.Res)p.Totals[k]=k=="Chaos res"?0:75;
        foreach(string k in Item.Attr)p.Totals[k]=60;
        p.Totals["Life"]=2000;p.Totals["ES"]=0;p.SheetDerived=false;
        return p;
    }
    internal static string Says(double yes,string slot)=>JsonSerializer.Serialize(new{decision=new{choice=yes>.5?"EQUIP":"KEEP",probabilities=new Dictionary<string,double>{["EQUIP"]=yes,["KEEP"]=1-yes}},
        slot=new{choice=slot.Replace(' ','_'),probabilities=new Dictionary<string,double>{[slot.Replace(' ','_')]=.95}}});
    // answers holds pairs: the item asked in the other world, then the same question turned round.
    static LootReply Judge(Profile p,Item item,double alone,Item[] finds,Func<Item,LootReply?> known,(double Yes,string Slot)[] answers,out int sent,PairMemory? memory=null,ApiError error=ApiError.None,string slot="Ring L"){
        var request=new UniversalRequest(p,state,DecisionModel.Id,[item]){Pairs=memory??new()};
        int n=0;
        Task<TransportResult> Send(string body){
            var (yes,at)=answers[n/2];bool turned=n++%2==1;
            return Task.FromResult(new TransportResult(error,Says(turned?1-yes:yes,at)));
        }
        string text=Says(alone,slot);
        Pairing.Join(request,p,state,DecisionModel.Id,text,finds,known,Send,()=>true).GetAwaiter().GetResult();
        sent=n;
        return request.Read(p,state,DecisionModel.Id,text).Single();
    }
    internal static void Run(Action<bool,string> check){
        bool english=Words.English;Words.Apply(state);
        var p=Hero();string before=LiveBuild.Signature(p);
        var ring=Make("Rings","Bright Loop","+100 to maximum Life\n+30% to Lightning Resistance\nAdds 5 to 9 Physical Damage to Attacks");
        var boots=Make("Boots","Storm Stride","+30 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed");
        LootReply? None(Item _)=>null;
        LootReply Good(string slot)=>new("x","TAK","","-","-"){Certainty=.8,Slot=slot,Candidate=1};
        // The ring alone.
        var alone=Judge(p,ring,.3,[],None,[],out int sent);
        check(alone.Verdict=="KORU" && alone.With==null && alone.Tried=="" && sent==0,"without another find nothing changes and nothing more is asked");
        var plan=Pairing.Find(p,ring,[boots],None);
        check(plan is {Slot:"Ring L",OtherSlot:"Boots",Closed:["Fire res"],OtherLiked:false},"the boots make up for the Fire Resistance of the ring");
        var both=Judge(p,ring,.3,[boots],None,[(.8,"Ring L"),(.7,"Boots")],out sent);
        check(both is {Verdict:"TAK",Slot:"Ring L",LocalGuard:null,Out:null,With:{Slot:"Boots",Name:"Storm Stride",Later:false}} && sent==4 && Math.Abs(both.Certainty!.Value-.7)<.001,"both win with the other one worn, so both are worn");
        check(both.Reason=="Storm Stride (Boots) makes up for the lost Fire Resistance." && both.ActionHeadline=="Equip together" && both.Gains.Contains("60 Life") && both.Losses.Contains("30% Fire Resistance"),"the card names the other find and the cause: "+both.Reason+" / "+both.Gains+" / "+both.Losses);
        check(LiveBuild.Signature(p)==before,"trying a pair records nothing");
        check(JsonSerializer.Deserialize<LootReply>(JsonSerializer.Serialize(both))==both,"a pair survives saving");
        check(Judge(p,ring,.3,[boots],None,[(.4,"Ring L")],out sent) is {Verdict:"KORU",With:null,Tried.Length:>0} && sent==2,"when the ring loses even with the boots, nothing more is asked");
        check(Judge(p,ring,.3,[boots],None,[(.8,"Ring L"),(.3,"Boots")],out sent) is {Verdict:"KORU",With:null} && sent==4,"when the boots lose even with the ring, the ring stays off");
        check(Judge(p,ring,.3,[boots],None,[(.52,"Ring L"),(.9,"Boots")],out _) is {Verdict:"KORU"},"a hair is no reason to change two items");
        check(Judge(p,ring,.3,[boots],None,[(.8,"Ring L")],out _,error:ApiError.Limit) is {Verdict:"KORU",With:null,Tried:""},"a question without an answer leaves the plain verdict and may be asked again");
        check(Judge(p,ring,.3,[boots],i=>Good("Boots"),[(.8,"Ring L")],out sent) is {Verdict:"TAK",With.Slot:"Boots"} && sent==2,"boots that already won are not asked about again");
        check(Judge(p,ring,.8,[boots],i=>Good("Boots"),[],out sent) is {Verdict:"TAK",With.Slot:"Boots"} && sent==0,"a ring that only a guard stopped needs no new question");
        // The promise holds afterwards.
        var memory=new PairMemory();
        check(Judge(p,ring,.3,[boots],None,[(.8,"Ring L"),(.7,"Boots")],out _,memory).Verdict=="TAK","asked once");
        var next=Hero();next.MemoryId=p.MemoryId;next.SheetAt=p.SheetAt;next.Sync("Boots",boots,false);
        check(Judge(next,ring,.1,[],None,[],out _,memory) is {Verdict:"TAK",With:null},"with the boots on, the ring is worn, whatever the model says the second time");
        // What the card adds up.
        var totals=SwapTotal.For(p,ring,"Ring L",both.With);var hits=Endurance.For(p,ring,"Ring L",both.With);
        check(totals.All(t=>t.Key!="Fire res"),"the Fire Resistance above the cap is no change: "+string.Join(", ",totals.Select(t=>t.Text)));
        check(hits.Single(h=>h.Key=="Fire res") is var fire && Math.Abs(fire.Before-8000)<1 && Math.Abs(fire.After-2090/.25)<1,"the biggest hit counts both items");
        check(SwapTotal.For(p,ring,"Ring L").Any(t=>t.Text=="75% → 45%"),"alone the ring still shows its loss");
        // A pair needs the hole to be closed, and both items to be clear.
        Pairing.Plan? With(string mods,string kind="Boots",string needs="",int level=0,Profile? hero=null)=>Pairing.Find(hero??p,ring,[Make(kind,"Second",mods,needs,level)],None);
        check(With("+80 to maximum Life\n+20% to Cold Resistance\n+20% to Fire Resistance\n20% increased Movement Speed")==null,"half of the loss is not enough");
        check(With("+80 to maximum Life\n+32% to Fire Resistance\n20% increased Movement Speed")==null,"boots that open another hole do not help");
        check(With("+20% to Cold Resistance\n+32% to Fire Resistance")==null,"boots that cost more than the ring brings do not help");
        check(With("+80 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed",level:70)==null,"boots above the level do not help");
        check(With("+80 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed",needs:"90 Dex")==null,"boots that cannot be worn do not help");
        check(With("+80 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed\n20% reduced bonuses from equipped Rings")==null,"an unread line promises nothing");
        var offer=Make("Boots","Shop Walk","+80 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed");offer.Vendor=true;
        check(Pairing.Find(p,ring,[offer],None)==null,"an offer costs gold and is no find");
        var blank=Hero();blank.Totals.Remove("Fire res");
        check(Pairing.Find(blank,ring,[boots],None)==null,"without the total there is no promise");
        blank=Hero();blank.Gear.Remove("Boots");
        check(Pairing.Find(blank,ring,[boots],None)==null,"an empty record is no slot to swap");
        check(Pairing.Find(p,Make("Rings","Fine","+60 to maximum Life\n+30% to Fire Resistance"),[boots],None)==null,"an item that takes nothing away is judged alone");
        // Two rings, one for each hand.
        check(Pairing.Find(p,ring,[Make("Rings","Warm Loop","+90 to maximum Life\n+30% to Cold Resistance\n+31% to Fire Resistance\n+25% to Lightning Resistance")],None) is {Slot:var one,OtherSlot:var two} && one!=two && one.StartsWith("Ring") && two.StartsWith("Ring"),"two rings go on two fingers");
        check(Pairing.Find(p,Make("Rings","Bare Loop","+30 to maximum Life"),[boots],i=>Good("Boots"))==null,"a ring that is worse in every line stays off in any company");
        // What a real evening looks like.
        const string shoe="+30 to maximum Life\n+20% to Cold Resistance\n+32% to Fire Resistance\n20% increased Movement Speed";
        bool Fits(Action<Profile> set,string more="",string extra="",Func<Item,LootReply?>? known=null){
            var h=Hero();set(h);
            return Pairing.Find(h,Make("Rings","Real Loop","+100 to maximum Life\n+30% to Lightning Resistance"+more),[Make("Boots","Real Stride",shoe+extra)],known??None)!=null;
        }
        check(Fits(h=>h.SheetDerived=true) && Fits(h=>h.Level=63) && Fits(h=>h.Totals.Remove("Chaos res")),"an estimated sheet, a few levels and a missing Chaos total are no reason to give up");
        check(!Fits(h=>h.Level=66),"numbers from six levels ago promise nothing");
        check(Fits(h=>{h.Totals["Fire res"]=40;h.Totals["Cold res"]=35;h.Totals["Lightning res"]=30;}),"it works below the cap too");
        check(Fits(_=>{},"\n15% increased Fire Damage") && Fits(_=>{},"\nLeeches 5% of Physical Damage as Life") && Fits(_=>{},"","\n30% reduced Attribute Requirements"),"a line without points on a new item is no obstacle");
        check(!Fits(h=>h.Record("Boots",Make("Boots","Odd Walk","+20% to Cold Resistance\n20% increased Movement Speed\n30% reduced Attribute Requirements"))),"on the worn item it is an uncounted loss");
        check(!Fits(_=>{},"","\n20% reduced bonuses from equipped Rings",_=>Good("Boots")),"an unread line promises nothing, even on boots the model liked");
        // Fifteen finds are looked through while the player waits.
        var bag=Enumerable.Range(0,15).Select(n=>Make("Boots","Pair "+n,$"+{30+n} to maximum Life\n+20% to Cold Resistance\n+{30+n%3}% to Fire Resistance\n20% increased Movement Speed")).ToArray();
        Pairing.Find(p,ring,bag,None);var clock=System.Diagnostics.Stopwatch.StartNew();var best=Pairing.Find(p,ring,bag,None);clock.Stop();
        Console.WriteLine($"pair search over 15 finds: {clock.ElapsedMilliseconds} ms");
        check(best?.Other.Name=="Pair 14" && clock.ElapsedMilliseconds<400,"the best of many finds is named, quickly: "+best?.Other.Name+" "+clock.ElapsedMilliseconds);
        // What the model reads about the totals. Known after an earlier swap and beside a harmless unread line, open only where nobody can tell.
        string Told(Profile h,Item i){string t=new UniversalRequest(h,state,DecisionModel.Id,[i]).Prompt;using var q=JsonDocument.Parse(t[t.IndexOf('{')..]);return q.RootElement.GetProperty("input").GetString()!;}
        var later=Hero();later.SheetDerived=true;
        check(Told(p,ring).Contains("Sheet Ring L: Fire Resistance 75->45, Lightning Resistance 75->105"),"a confirmed sheet is told as it is");
        check(Told(later,ring).Contains("Fire Resistance 75->45, Lightning Resistance 75->105") && Told(later,ring).Contains("Recorded totals (estimated"),"after an earlier swap the total is still told, and the sheet is called estimated");
        check(Told(p,Make("Rings","Odd Loop","+30% to Lightning Resistance\n12% increased Glory generation")).Contains("Fire Resistance 75->45"),"an unread line about something else hides nothing");
        check(Told(p,Make("Rings","Dark Loop","+30% to Lightning Resistance\n+1% to Fire Resistance per 10 Devotion")).Contains("Fire Resistance ?"),"an unread Resistance stays open");
        later.Level=70;check(Told(later,ring).Contains("Fire Resistance ?"),"an old estimate is not told as a total");
        var armed=Hero();armed.Record("Main I",Make("Wands","Old Wand","20% increased Spell Damage"));armed.Record("Off I",Make("Foci","Old Focus","+25% to Cold Resistance"));
        check(Told(armed,Make("Staves","Long Staff","90% increased Spell Damage\n+10% to Fire Resistance")).Contains("Sheet Main I: Fire Resistance 75->85, Cold Resistance 75->50"),"a weapon for both hands counts the other hand");
        // Attributes.
        var gloves=Make("Gloves","Iron Grip","+140 to maximum Life","90 Str");var belt=Make("Belts","Giant Cord","+50 to maximum Life\n+35 to Strength");
        var strong=Judge(p,gloves,.8,[belt],i=>Good("Belt"),[],out sent,slot:"Gloves");
        check(strong is {Verdict:"TAK",With.Slot:"Belt",Reason:"Put on Giant Cord (Belt) first. It brings the Strength you need."} && sent==0,"the belt carries the gloves: "+strong.Verdict+" "+strong.Reason);
        check(Pairing.Find(p,gloves,[Make("Belts","Locked Cord","+50 to maximum Life\n+35 to Strength","70 Dex")],None)==null,"a belt that cannot be put on first does not help");
        check(Pairing.Find(p,gloves,[Make("Belts","Thin Cord","+50 to maximum Life\n+29 to Strength")],None)==null,"one point short is short");
        // Each brings what the other one needs, so neither can go on first.
        check(Pairing.Find(p,Make("Gloves","Knot Grip","+140 to maximum Life\n+40 to Dexterity","90 Str"),[Make("Belts","Knot Cord","+60 to maximum Life\n+40 to Strength","90 Dex")],_=>Good("Belt"))==null,"two items that wait for each other are no pair");
        // The other order: the ring was held back, now the boots win on their own.
        LootReply? Held(Item i)=>i.Raw==ring.Raw?new("Bright Loop","KORU","x","-","-"){Certainty=.8,Slot="Ring L",LocalGuard="x",Candidate=1}:null;
        var first=Judge(p,boots,.8,[ring],Held,[],out sent,slot:"Boots");
        check(first is {Verdict:"TAK",With:{Later:true,Slot:"Ring L",Name:"Bright Loop"}} && sent==0 && first.ActionHeadline=="Equip now","boots that win free the ring that was held back");
        check(Judge(p,boots,.8,[ring],i=>Held(i)! with{LocalGuard=null},[],out _,slot:"Boots") is {With:null},"a ring the model did not want is not brought up again");
        check(Judge(p,Make("Boots","Plain Walk","+90 to maximum Life\n+20% to Cold Resistance\n25% increased Movement Speed"),.8,[ring],Held,[],out _,slot:"Boots") is {Verdict:"TAK",With:null},"boots that do not close the hole say nothing about the ring");
        check(DecisionModel.ExplainPrompt(p,ring,both,"en").Contains("worn together with Storm Stride in Boots"),"the explanation knows about the pair");
        check(WrongCall.From(p,ring,both,true) is {With.Length:>0,WithSlot:"Boots"},"a noted verdict keeps both items");
        Words.Apply(new State{UiLanguage="tr",ReplyLanguage="tr"});
        check(Pairing.Text(plan!)=="Storm Stride (Boots), Fire Resistance kaybını kapatıyor.","the Turkish sentence");
        Words.Apply(new State{UiLanguage=english?"en":"tr",ReplyLanguage=english?"en":"tr"});
    }
}
