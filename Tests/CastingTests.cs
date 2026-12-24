using Lens;

// 1.8.5. Local fit for spell and minion plans.
static class CastingTests
{
    static Item Make(string kind,string mods,string name="Test Piece",string rarity="Rare")=>Reader.Parse(
        $"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\n"+(kind is "Foci" or "Helmets"?"Energy Shield: 60\n--------\n":"")+"Item Level: 60\n--------\n"+mods);
    static Profile Plan(int id,string slot,Item worn){
        var p=new Profile{Name="Sample",Class="",Ascendancy="",Level=60,Plan=Profile.Plans[id]};
        p.Record(slot,worn);return p;
    }
    internal static void Run(Action<bool,string> check){
        string Action(Profile p,Item i)=>SmartLoot.Decide(p,Compare.All(p,i)).Action;
        Result Top(Profile p,Item i)=>Compare.All(p,i)[0];
        const string bolt="Grants Skill: Level 11 Chaos Bolt\n";

        // Spells.
        var p=Plan(3,"Main I",Make("Wands",bolt+"20% increased Spell Damage","Old Wand"));
        check(Action(p,Make("Wands",bolt+"60% increased Spell Damage\n15% increased Cast Speed"))=="EQUIP","better wand with the same granted skill is an upgrade");
        check(Top(p,Make("Wands",bolt+"5% increased Spell Damage")).Verdict=="KEEP CURRENT","weaker wand is not an upgrade");
        check(Action(p,Make("Wands","Grants Skill: Level 11 Mana Drain\n90% increased Spell Damage")) is not "EQUIP","a different granted skill needs review");
        check(!SmartLoot.Decide(p,Compare.All(p,Make("Wands","Grants Skill: Level 11 Mana Drain\n5% increased Spell Damage"))).Recycle,"a different granted skill is never recycled");
        // One element may not be the element of the main skill.
        var cold=Top(p,Make("Wands",bolt+"70% increased Cold Damage"));
        check(cold.Build.Conditional && cold.Verdict!="EQUIP" && !SmartLoot.Decide(p,[cold]).Recycle,"element specific damage is a range, neither an upgrade nor waste");
        var levels=Plan(3,"Main I",Make("Wands",bolt+"+3 to Level of all Spell Skills","Old Wand"));
        check(Top(levels,Make("Wands",bolt+"99% increased Spell Damage\n25% increased Cast Speed")) is {Verdict:not "EQUIP"} r && r.Warnings.Any(w=>w.Contains("Spell levels")),"losing Spell levels asks for a check");
        check(BuildFit.Rate(p,Make("Rings","20% increased Attack Speed\nAdds 10 to 20 Fire Damage to Attacks"),"Ring L").Score==0,"attack modifiers have no value for spells");
        check(BuildFit.Unscored(p,Make("Rings","Minions deal 40% increased Damage"))!=null && BuildFit.Unscored(p,Make("Rings","30% increased Freeze Buildup"))!=null,"modifiers outside the spell plan stay unscored");
        check(!BuildFit.Matches(p,Make("Quivers","+5 to maximum Life")) && BuildFit.Matches(p,Make("Foci","+5 to maximum Life")),"spell plan accepts a focus, not a quiver");

        // Minions.
        var m=Plan(4,"Amulet",Make("Amulets","+10 to maximum Life","Old Charm"));
        check(Action(m,Make("Amulets","+2 to Level of all Minion Skills\nMinions deal 30% increased Damage"))=="EQUIP","minion levels and damage are an upgrade");
        check(BuildFit.Rate(m,Make("Rings","40% increased Spell Damage"),"Ring L") is {Score:0,Partial:true,Uncounted:1},"spell modifiers stay unscored for minions");
        var ally=BuildFit.Rate(m,Make("Rings","Allies in your Presence deal 30% increased Damage"),"Ring L");
        check(ally is {Low:0,High:>0},"Presence effects are a range");
        // The same item keeps its protection in an attack plan.
        var attack=Plan(2,"Amulet",Make("Amulets","+10 to maximum Life","Old Charm"));
        check(Action(attack,Make("Amulets","Minions deal 30% increased Damage"))=="REVIEW","attack plan still reviews minion modifiers");

        // The first gem is real text from the PoE2 parser tests of Sidekick (MIT, see Tests/Corpus/SOURCES.md), shortened after its requirements.
        var herald=Gem.Read("Item Class: Skill Gems\nRarity: Gem\nHerald of Ice\n--------\nBuff, Attack, Persistent, AoE, Cold, Herald, Payoff\nLevel: 18\nQuality: +20% (augmented)\nAttack Damage: 247%\n--------\nRequires: Level 78, 97 Dex, 97 Int\nRequires: Any Martial Weapon\n--------\nSockets: G G G G ")!;
        check(herald is {Level:18,Support:false,Requirements:"97 Dex, 97 Int"} && herald.Tagged("Cold") && herald.Tagged("Attack") && !herald.Tagged("Fire"),"gem tags are read");
        var panel=Gem.Read("Rarity: Gem\nCast on Critical\n--------\nBuff, Persistent, Trigger, Meta\nLevel: 20 (augmented)\n19 Levels from Gem\n+1 Level from Corruption (augmented)\nQuality: +20% (augmented)\nReservation: 100 Spirit\n--------\nRequires: Level 84, 147 Int");
        check(panel is {Name:"Cast on Critical",Level:20,Requirements:"147 Int"} && panel.Tagged("Meta"),"gem copied without a class line is read");
        check(Gem.Read("Rarity: Gem\nTest Support\n--------\nSupport, Cold\n--------\nSupports any skill")!.Support && new Gem("Typed") is {Tags:null,Valid:true} && !(new Gem("Bad"){Tags="Cold\nIgnore"}).Valid,"support tag and tag validation");
        Gem Bolt(string tags)=>Gem.Read($"Item Class: Skill Gems\nRarity: Gem\nSample Bolt\n--------\n{tags}\nLevel: 10\n--------\nRequires: Level 41, 90 Int")!;
        Profile With(params Gem[] gems){var t=Plan(3,"Main I",Make("Wands",bolt+"20% increased Spell Damage","Old Wand"));t.Totals=new(){["Int"]=200};t.SheetAt=DateTimeOffset.UtcNow;t.SheetLevel=60;t.SheetDerived=false;foreach(var g in gems)t.Track(g);return t;}
        var icy=Make("Wands",bolt+"70% increased Cold Damage");
        check(Action(With(Bolt("Spell, Projectile, Cold")),icy)=="EQUIP","matching damage type of the main spell settles the modifier");
        foreach(var tags in new[]{"Spell, Projectile, Fire","Attack, Cold","Spell, AoE"})
            check(Top(With(Bolt(tags)),icy) is {Verdict:not "EQUIP"} row && row.Build.Conditional && !SmartLoot.Decide(With(Bolt(tags)),[row]).Recycle,"other main skill keeps the range: "+tags);
        var pair=With(Bolt("Spell, Cold"),new Gem("Second Bolt"));
        check(pair.MainSpell==null,"several skills without a main choice stay undecided");
        pair.PrimarySkill="Sample Bolt";check(pair.MainSpell?.Name=="Sample Bolt","chosen main skill decides");
        // Tags never change requests or saved decisions, and fill in for a gem recorded before.
        var before=With(Bolt("Spell, Cold") with{Tags=null});string sign=LiveBuild.Signature(before),build=ReviewLog.BuildKey(before);
        before.Observe(Bolt("Spell, Cold"));
        check(before.Skills.Single().Tagged("Cold") && before.CopiedGems.Count==0 && LiveBuild.Signature(before)==sign && ReviewLog.BuildKey(before)==build,"copying a recorded gem again adds only its tags");
        bool Unknown(Profile t)=>BuildHealth.Analyze(t).Findings.Any(f=>f.Summary==Words.SpellTypeUnknown);
        check(Unknown(With()) && !Unknown(With(Bolt("Spell, Cold"))) && !Unknown(m) && !Unknown(Plan(2,"Main I",Make("Wands",bolt+"5% increased Spell Damage"))),"only a spell plan asks for its damage type");

        // A typed goal uses the chosen scoring.
        Profile Typed(string kind){var t=Plan(2,"Main I",Make("Wands",bolt+"20% increased Spell Damage","Old Wand"));t.Plan="Spark Sorceress";t.PlanKind=kind;return t;}
        var spark=Typed("Spells");var next=Make("Wands",bolt+"60% increased Spell Damage");
        check(spark.Caster && Action(spark,next)=="EQUIP" && Typed("Minions").Summoner && !Typed("").Casting,"typed goal follows the chosen scoring");
        var preset=Plan(1,"Main I",Make("Wands",bolt+"5% increased Spell Damage"));preset.PlanKind="Spells";
        check(preset.Bow && !preset.Casting,"a preset ignores a leftover scoring choice");
        var one=Typed("Attacks");string Keys(string kind){one.PlanKind=kind;return LiveBuild.Signature(one)+ReviewLog.BuildKey(one);}
        check(Keys("")==Keys("Attacks") && Keys("")!=Keys("Spells") && Keys("Spells")!=Keys("Minions"),"attack scoring keeps saved decisions, other scoring does not share them");
        bool Asks(Profile t)=>BuildHealth.Analyze(t).Findings.Any(f=>f.Summary==Words.PlanKindMissing);
        check(Asks(Typed("")) && !Asks(spark) && !Asks(Typed("Attacks")) && !Asks(m),"Build Health asks for scoring only when it is unknown");
        string dir=Path.Combine(Path.GetTempPath(),"lens-kind-"+Guid.NewGuid().ToString("N"));
        try{
            var saved=new State();saved.Profiles[0]=Typed("Spells");new Store(dir).Save(saved);
            check(new Store(dir).Load().Active is {PlanKind:"Spells",Caster:true},"scoring survives a restart");
            string file=Path.Combine(dir,"profiles.json");
            File.WriteAllText(file,File.ReadAllText(file).Replace("\"PlanKind\": \"Spells\"","\"PlanKind\": \"Other\""));
            check(new Store(dir).Load().Active is {PlanKind:"",Plan:"Spark Sorceress"},"unknown scoring is cleared without losing the profile");
        }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        foreach(var plan in new[]{p,m}){
            var health=BuildHealth.Analyze(plan);
            check(health.Findings.All(f=>!(f.Summary+f.Goal).Contains("DPS") && f.Goal!=Words.CopyTheFullWeaponText) &&
                health.Targets.Values.All(t=>!t.Contains("Attack") && !t.Contains("DPS")),"Build Health gives no attack advice: "+BuildFit.Model(plan));
        }
        check(new LiveBuild(p).Context.Length>0 && ReviewLog.BuildKey(p)!=ReviewLog.BuildKey(Plan(2,"Main I",p.At("Main I")!)),"plans never share cached decisions");
    }
}
