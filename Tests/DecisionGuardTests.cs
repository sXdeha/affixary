using Lens;
using System.Text.Json;

// 1.8.1. Synthetic items only. Each block reproduces a wrong decision found in the 1.8.0 audit.
static class DecisionGuardTests {
    static Item Gear(string kind,string name,string mods,string rarity="Rare")=>Reader.Parse(
        $"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n{(kind=="Boots"?"Armour: 50\n--------\n":"")}Requires: Level 8\n--------\nItem Level: 60\n--------\n{mods}");
    static Profile Hero(int level=60)=>new(){Name="Guard",Class="Ranger",Ascendancy="Deadeye",Plan=Profile.Plans[2],Level=level};
    static void Sheet(Profile p,int fire,int cold=75){
        p.Totals=new(){["Str"]=100,["Dex"]=100,["Int"]=100,["Fire res"]=fire,["Cold res"]=cold,["Lightning res"]=75,["Chaos res"]=30};
        p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.EffectiveLevel;p.SheetDerived=false;
    }
    sealed record Row(int N,string Slot,string Decision,string Gains="-",string Losses="-",string Reason="Better item.");
    static LootReply[] Read(Profile p,Item[] items,out ReplyIssue issue,out string detail,params Row[] rows){
        var s=new State{UseApi=true};
        var req=new UniversalRequest(p,s,"model",items);
        return req.Read(p,s,"model",JsonSerializer.Serialize(new{id=req.Id,items=rows.Select(r=>new{n=r.N,name=items[r.N-1].Name,slot=r.Slot,
            decision=r.Decision,reason=r.Reason,gains=r.Gains,losses=r.Losses,conditions="-"})}),out issue,out detail);
    }
    static LootReply One(Profile p,Item item,Row row)=>Read(p,[item],out _,out _,row).Single();

    public static void Run(Action<bool,string> check){
        // Resistance below the cap.
        LootReply Fire(int total,int loss){
            var p=Hero();p.Record("Boots",Gear("Boots","Old Step",$"+{loss+5}% to Fire Resistance"));Sheet(p,total);
            return One(p,Gear("Boots","New Step","+5% to Fire Resistance\n+90 to maximum Life"),new(1,"Boots","EQUIP","+90 Life",$"-{loss}% Fire Resistance"));
        }
        foreach(var (total,loss) in new[]{(75,1),(74,40),(60,55),(20,45)}){
            var row=Fire(total,loss);
            check(row.Verdict=="KONTROL" && row.LocalGuard?.Contains((total-loss).ToString())==true,$"Fire {total} to {total-loss} is guarded with the resulting total");
        }
        check(Fire(60,3).Verdict=="TAK" && Fire(20,5).Verdict=="TAK","small loss below the cap stays an AI decision");
        check(Fire(110,5).Verdict=="TAK" && Fire(110,35).Verdict=="TAK","overcapped loss that keeps the cap is allowed");
        {
            var p=Hero();
            p.Record("Boots",Gear("Boots","Old Step","+20% to Fire Resistance"));p.Record("Belt",Gear("Belts","Old Cord","+20% to Fire Resistance"));Sheet(p,50);
            Item boots=Gear("Boots","New Step","+13% to Fire Resistance\n+90 to maximum Life"),belt=Gear("Belts","New Cord","+13% to Fire Resistance\n+90 to maximum Life");
            check(One(p,boots,new(1,"Boots","EQUIP","+90 Life","-7% Fire Resistance")).Verdict=="TAK","one small loss below the cap passes alone");
            var both=Read(p,[boots,belt],out _,out _,new(1,"Boots","EQUIP","+90 Life","-7% Fire Resistance"),new(2,"Belt","EQUIP","+90 Life","-7% Fire Resistance"));
            check(both.Length==2 && both.All(r=>r.Verdict=="KONTROL" && r.LocalGuard?.Contains("36")==true),"small losses that add up below the cap are guarded together");
            Sheet(p,100);p.SheetDerived=true;
            belt=Gear("Belts","New Cord","+5% to Fire Resistance\n+90 to maximum Life");
            boots=Gear("Boots","New Step","+5% to Fire Resistance\n+90 to maximum Life");
            check(One(p,boots,new(1,"Boots","EQUIP","+90 Life","-15% Fire Resistance")).Verdict=="TAK" &&
                Read(p,[boots,belt],out _,out _,new(1,"Boots","EQUIP","+90 Life","-15% Fire Resistance"),new(2,"Belt","EQUIP","+90 Life","-15% Fire Resistance")).All(r=>r.Verdict=="KONTROL"),
                "carried totals still guard a combined loss");
        }

        // Older or carried totals block only a risky loss.
        {
            Profile Ready(int fire){
                var p=Hero();p.Record("Boots",Gear("Boots","Old Step","+10% to Fire Resistance"));p.Record("Belt",Gear("Belts","Old Cord","+10 to maximum Life"));Sheet(p,fire);return p;
            }
            var next=Gear("Boots","New Step","+5% to Fire Resistance\n+90 to maximum Life");
            var row=new Row(1,"Boots","EQUIP","+90 Life","-5% Fire Resistance");
            var p=Ready(110);p.Record("Belt",Gear("Belts","New Cord","+30 to maximum Life"),true);
            check(p.Estimated && One(p,next,row).Verdict=="TAK","unrelated belt swap does not veto a safe resistance change");
            p=Ready(110);p.Level++;
            check(p.Estimated && One(p,next,row).Verdict=="TAK","one level does not veto a safe resistance change");
            p=Ready(84);p.Level++;
            check(One(p,next,row).Verdict=="KONTROL","older total close to the cap must be confirmed");
            p=Ready(110);p.Level+=20;
            check(One(p,next,row).Verdict=="KONTROL","totals from far earlier levels are not trusted");
            p=Ready(110);p.SheetAt=null;
            check(One(p,next,row).Verdict=="KONTROL","totals never confirmed by the player are not trusted");
            p=Ready(110);p.Totals.Remove("Fire res");
            check(One(p,next,row).Verdict=="KONTROL","missing resistance total is never assumed");
            p=Ready(110);p.Sources["Belt"]=AutoGear.Drop;
            check(One(p,next,row).Verdict=="KONTROL","inferred equipment keeps the resistance guard");
        }

        // The JSON slot is authoritative.
        {
            var p=Hero();p.Record("Ring L",Gear("Rings","Left Loop","+10 to maximum Life"));p.Record("Ring R",Gear("Rings","Right Loop","+60 to maximum Life"));Sheet(p,75);
            var ring=Gear("Rings","New Loop","+50 to maximum Life");
            var row=One(p,ring,new(1,"Ring L","EQUIP","+40 Life","-","Replace Left Loop with New Loop, keep Ring R."));
            check(row.Verdict=="TAK" && row.Slot=="Ring L","mentioning the other ring does not make the slot ambiguous");
            var free=new LootReply(ring.Name,"TAK","Swap it.","Life","-"){Candidate=1};
            check(BatchPrompt.Verify(p,[ring],free).Verdict=="KONTROL" && BatchPrompt.Verify(p,[ring],free with{Slot="Belt"}).Verdict=="KONTROL",
                "missing or impossible slot is still refused");
        }

        // One bad row does not discard the rest of a verified reply.
        {
            var p=Hero();p.Record("Boots",Gear("Boots","Old Step","+10 to maximum Life"));p.Record("Belt",Gear("Belts","Old Cord","+10 to maximum Life"));Sheet(p,75);
            Item boots=Gear("Boots","New Step","+90 to maximum Life"),charm=Gear("Amulets","New Charm","+50 to maximum Life"),belt=Gear("Belts","New Cord","+30 to maximum Life");
            var good=new Row(1,"Boots","EQUIP","+80 Life");
            void Mixed(Item other,Row bad,string name){
                var rows=Read(p,[boots,other],out var issue,out var detail,good,bad);
                var kept=rows.SingleOrDefault(r=>r.Candidate==1);var held=rows.SingleOrDefault(r=>r.Candidate==2);
                check(issue==ReplyIssue.None && detail=="" && kept?.Verdict=="TAK" && held is {Verdict:"KONTROL",Evidence:Evidence.Missing,LocalGuard.Length:>0,Inconsistent:true},name);
            }
            Mixed(charm,new(2,"Amulet","EQUIP","+50 Life"),"equip without a worn record holds only that row");
            Mixed(charm,new(2,"Amulet","SELL"),"sale without a worn record holds only that row");
            Mixed(belt,new(2,"Belt","EQUIP","+21 Life"),"wrong stat difference holds only that row");
            check(Read(p,[boots,belt],out _,out _,good,new(2,"Belt","SELL","+21 Life")).Single(r=>r.Candidate==2).ProtectFromSale,"contradictory sale never recommends selling");
            check(Read(p,[boots,belt],out var all,out var code,new(1,"Boots","EQUIP","+81 Life"),new(2,"Belt","EQUIP","+21 Life")).Length==0 &&
                all==ReplyIssue.Conflict && code=="reply_conflict_delta","reply with no consistent row is still rejected and can be corrected");
            check(One(p,Gear("Boots","Weak Step","+10 to maximum Life"),new(1,"Boots","SELL","none","none")).Verdict=="SAT","no gains and no losses is not a contradiction");
            var dir=Path.Combine(Path.GetTempPath(),"affixary-guard-"+Guid.NewGuid().ToString("N"));
            try{
                var log=new ReviewLog(dir,p.MemoryId);
                check(log.Record(p,[boots,belt],Read(p,[boots,belt],out _,out _,good,new(2,"Belt","EQUIP","+21 Life"))) && log.Find(p,[boots,belt]).Length==0,
                    "inconsistent group is kept in history but never reused as an answer");
            }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }

        // A new character has no assumed act.
        var guide=new BuildBlueprint{Title="G",Verified=true,LevelingGoal="L",EndgameGoal="E"};
        check(new Profile().Act=="" && guide.ResolveProgression(new Profile{Level=92}).Stage=="Endgame","new level 92 character is not placed in Act 1");
        check(guide.ResolveProgression(new Profile{Level=20,Act="Act 1"}).Stage=="Leveling" &&
            JsonSerializer.Deserialize<Profile>("{\"Act\":\"Act 1\"}")!.Act=="Act 1","recorded act is preserved");
    }
}
