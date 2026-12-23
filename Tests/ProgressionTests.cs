using Lens;
using System.Text.Json;

static class ProgressionTests {
    public static void Run(Action<bool,string> check){
        Item Belt(string name,string mods,string rarity="Rare")=>Reader.Parse($"Item Class: Belts\nRarity: {rarity}\n{name}\nRawhide Belt\n--------\nItem Level: 40\n--------\n{mods}");
        var old=Belt("Ember Cord","+20% to Fire Resistance");
        var candidate=Belt("Dusk Cord","+60 to maximum Life\n+10% to Fire Resistance");
        var s=new State{UseApi=true};
        var p=s.Active;p.Class="Monk";p.Ascendancy="Acolyte of Chayula";p.Level=48;p.Act="Act 3";p.Plan="Chaos dagger";p.PlanPending=false;
        void Wear(Item item){
            p.Record("Belt",item);p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.Level;p.SheetDerived=false;
        }
        Wear(old);
        LootReply Evaluate(Item next,string action="EQUIP"){
            var req=new UniversalRequest(p,s,"model",[next]);
            return req.Read(p,s,"model",JsonSerializer.Serialize(new{id=req.Id,items=new[]{new{n=1,name=next.Name,slot="Belt",decision=action,reason="Life gain",gains=action=="SELL"?"-":"+60 Life",losses=action=="SELL"?"-":"-10 Fire Resistance",conditions="-"}}})).Single();
        }
        var unknown=SwapProjection.For(p,"Belt",candidate);
        check(unknown.Unknown.Contains("Fire res") && unknown.Changes.Length==0 && Evaluate(candidate).Verdict=="KONTROL","no invented baseline for missing resistance");
        p.Totals["Fire res"]=75;
        check(Evaluate(candidate).LocalGuard?.Contains("65")==true && p.Totals["Fire res"]==75,"Monk loses cap, local veto without writing totals");
        var boots=Reader.Parse("Item Class: Boots\nRarity: Rare\nCoal Step\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 40\n--------\n+20% to Fire Resistance");
        var step=Reader.Parse(boots.Raw.Replace("Coal Step","Star Step").Replace("+20%","+10%")+"\n+60 to maximum Life");
        p.Record("Boots",boots);Wear(old);p.Totals["Fire res"]=90;
        var pair=new UniversalRequest(p,s,"model",[candidate,step]);
        var both=pair.Read(p,s,"model",JsonSerializer.Serialize(new{id=pair.Id,items=new[]{candidate,step}.Select((item,k)=>new{n=k+1,name=item.Name,slot=k==0?"Belt":"Boots",decision="EQUIP",reason="Life gain",gains="+60 Life",losses="-10 Fire Resistance",conditions="-"})}));
        check(both.Length==2&&both.All(r=>r.LocalGuard?.Contains("70")==true),"two safe swaps together drop Fire Resistance to 70");
        var partial=Reader.Parse(candidate.Raw);partial.Unknown.Add("unparsed modifier");
        check(SwapProjection.For(p,"Belt",partial).Changes.Length==0 && SwapProjection.For(p,"Belt",partial).Guard!="","partial modifiers cannot prove a safe swap");
        p.Class="Ranger";p.Ascendancy="Deadeye";p.Plan="Lightning Arrow";p.Totals["Fire res"]=100;
        check(Evaluate(candidate).Verdict=="TAK"&&SwapProjection.For(p,"Belt",candidate).Changes.Single().After==90,"Deadeye keeps cap with identical belt");
        p.SheetDerived=true;
        check(SwapProjection.For(p,"Belt",candidate).Changes.Length==0,"derived sheet never projected as verified");
        p.SheetDerived=false;
        var g=p.TargetBuild=new BuildBlueprint{Title="Lightning Arrow",Verified=true,Class=p.Class,Ascendancy=p.Ascendancy,StatPriorities=["Attack Speed"],ProgressionStages=[
            new(){Name="First",Kind="leveling",ActHint="Act 1",Summary="Early"},
            new(){Name="Third",Kind="leveling",ActHint="Act 3",Summary="Bow upgrade",Requirements="Lightning Arrow"},
            new(){Name="Maps",Kind="endgame",MinLevel=75,Summary="Map setup"}]};
        p.Totals["Cold res"]=55;
        var prog=BuildProgress.Analyze(p);
        check(prog.Goal=="Bow upgrade"&&prog.Priorities.First().Contains("20")&&prog.Priorities.Last()=="Attack Speed","active act and measured deficit precede guide stats");
        string? shared=null;UniversalRequest? prior=null;
        foreach(var provider in Provider.All){
            s.ProviderId=provider.Id;
            var req=new UniversalRequest(p,s,"model",[candidate]);
            string prompt=req.Prompt.Replace(req.Id,"");
            shared??=prompt;
            check(shared==prompt&&prompt.Contains("Lightning Arrow")&&g.ResolveProgression(p).Requirements=="Lightning Arrow"&&prompt.Contains("100->90")&&(prior==null||!prior.Matches(p,s,"model")),provider.Id+" identical context, isolated route");
            prior=req;
        }
        p.Level=85;p.Act="";p.Area="Endgame";
        var maps=new UniversalRequest(p,s,"model",[candidate]);
        check(BuildProgress.Analyze(p).Goal=="Map setup","maps select endgame goal");
        p.Area="Act 3";
        check(!maps.Matches(p,s,"model")&&BuildProgress.Analyze(p).Goal=="Bow upgrade","zone change alone expires stage snapshot");
        p.Area="Endgame";g.Class="Witch";
        check(!BuildProgress.Analyze(p).Trusted && BuildProgress.Analyze(p).Goal=="","wrong class cannot set active goal");
        g.Class=p.Class;g.UniqueDependencies=["Ingenuity","Astramentis"];
        var unique=Belt("Ingenuity","+20% to Fire Resistance","Unique");
        check(Evaluate(unique,"SELL").LocalGuard?.Contains("Ingenuity")==true,"protect guide unique against sale");
        Wear(unique);p.Totals["Fire res"]=100;
        check(g.ResolveProgression(p).Stage=="Transition"&&BuildProgress.Analyze(p).Unconfirmed.SequenceEqual(["Astramentis"]),"one of two required uniques does not confirm readiness");
        check(Evaluate(candidate).LocalGuard?.Contains("Ingenuity")==true,"protect equipped dependency");
        foreach(var source in new[]{"mobalytics","maxroll","manual"}){
            var draft=new BuildBlueprint{SourceKind=source};
            BuildGuide.MergeExplicitGoals(draft,"Leveling goal: Life\nEndgame goal: Mana");
            check(draft.LevelingGoal=="Life"&&draft.EndgameGoal=="Mana"&&!draft.Verified,source+" explicit phase labels, still draft");
        }
        var ambiguous=new BuildBlueprint{EndgameGoal="Mana"};
        BuildGuide.MergeExplicitGoals(ambiguous,"Leveling goal: Life\nLeveling goal: ES\nEndgame goal: Armour");
        check(ambiguous.LevelingGoal==""&&ambiguous.EndgameGoal=="Mana","conflicting labels omitted, existing goals preserved");
    }
}
