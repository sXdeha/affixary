using Lens;
using System.Diagnostics;
using System.Globalization;
CultureInfo.CurrentCulture=new CultureInfo("tr-TR");
// Rewrites the expected readings after an intended parser change. Review the diff before committing.
if(args.Length==2 && args[0]=="--corpus"){File.WriteAllText(Path.Combine(args[1],"expected.txt"),CorpusTests.Dump(args[1]));return;}
if(args.Length==2 && args[0]=="--pool"){PoolTests.Report(args[1]);return;}
if(args.Length==2 && args[0]=="--uniques"){UniqueTests.Report(args[1]);return;}
if(args.Length==2 && args[0]=="--replay"){EnduranceTests.Replay(args[1]);return;}
if(args.Length>=1 && args[0]=="--fuzz"){
    int cases=args.Length>1?int.Parse(args[1]):4000,seed=args.Length>2?int.Parse(args[2]):1;string only=args.Length>3?args[3]:"";
    var shown=new Dictionary<string,int>();
    var broken=DecisionFuzz.Run(cases,seed,(rule,detail)=>{if(rule.Contains(only) && (shown[rule]=shown.GetValueOrDefault(rule)+1)<=(only==""?3:6))Console.WriteLine($"## {rule}\n{detail}\n");});
    Console.WriteLine($"{cases} cases, seed {seed}");foreach(var x in broken.OrderByDescending(x=>x.Value))Console.WriteLine($"{x.Value,6}  {x.Key}");Console.WriteLine("met: "+string.Join(", ",DecisionFuzz.Met.OrderBy(x=>x.Value).Select(x=>x.Key+" "+x.Value)));return;
}
int count=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception("FAILED "+name);
    Console.WriteLine($"PASS {++count}  {name}");
}
Item Parse(string raw)=>Reader.Parse(raw);
Item Fixture(string name)=>Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures",name+".txt")));
// Lists everything that fails instead of stopping at the first.
if(args is ["--startup"]){StartTests.Run((ok,name)=>Console.WriteLine((ok?"PASS  ":"FAIL  ")+name));return;}
if(args is ["--guide"]){GuideTests.Run((ok,name)=>Console.WriteLine((ok?"PASS  ":"FAIL  ")+name));return;}
if(args is ["--audit"]){Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});foreach(var part in AuditTests.Parts)try{part((ok,name)=>{Console.WriteLine((ok?"PASS  ":"FAIL  ")+name);if(!ok)Environment.ExitCode=1;});}catch(Exception e){Console.WriteLine("FAIL  "+e.GetType().Name+" "+e.Message);Environment.ExitCode=1;}return;}
var ring=Fixture("MorbidWhorl");
var cross=Fixture("StormCore");
var boots=Fixture("AtzirisStep");
Check(boots.Needs["Dex"]==86 && boots["Evasion"]==488 && boots["Move %"]==30 && boots["Life"]==85 && boots["Deflection from Evasion %"]==48 && boots.Unknown.Count==2,"real unique, unknown mechanics retained");
Check(ring.Level==23 && ring["Fire res"]==27 && ring["Lightning res"]==13 && ring["Evasion"]==35 && ring.Unknown.Count==0,"ring, implicit, legacy requirements");
Check(cross.Corrupt && cross.Sockets==2 && cross.Quality==20 && cross.Needs["Dex"]==89 && cross.Prefixes==3 && cross.Suffixes==3 && Math.Abs(cross.Rate-555.66)<.001,"advanced ranges, rune, local stats, invariant numbers");
Item Gear(string kind,string props,string mods="",string rarity="Magic",string req="Level 8")=>
    Parse($"Item Class: {kind}\r\nRarity: {rarity}\r\nTest {kind}\r\n--------\r\n{props}\r\nRequires: {req}\r\n--------\r\nItem Level: 19\r\n--------\r\n{mods}");
Item Knife(int dmg,string mods,string req="Level 8")=>Gear("Daggers",$"Physical Damage: 10-{dmg} (augmented)\nAttacks per Second: 1.50\nCritical Hit Chance: 7.50%",mods,"Magic",req);
var p=new Profile{Level=15,SheetLevel=15,SheetAt=DateTimeOffset.UtcNow, Totals=new(){["Fire res"]=75,["Dex"]=25}};
var k=Knife(22,"+20% to Fire Resistance");
var better=Knife(68,"15% increased Attack Speed\n25% increased Physical Damage\nAdds 1 to 3 Physical Damage");
Check(better.Rate==58.5 && better.Stats.Count==3 && better.Unknown.Count==0,"no local double count");
Check(Compare.All(p,better).All(x=>x.Verdict!="EQUIP"),"missing baseline");
p.Record("Main I",k);
Result First(Item x)=>Compare.All(p,x)[0];
Check(First(better).Verdict=="KEEP CURRENT" && First(better).Reason.Contains("55%"),"higher damage loses resistance");
p.Totals["Fire res"]=98;
Check(First(better).Verdict=="EQUIP","overcap preserved");
Check(First(Knife(80,"+99 to Dexterity","Level 9, 26 Dex")).Verdict=="KEEP CURRENT","cannot use own attribute bonus");
Check(First(Knife(80,"+80 to maximum Life","Level 16")).Verdict!="EQUIP","future level");
Check(First(cross).Fit==0 && First(cross).Verdict!="EQUIP","rare mismatch");
var bow=Gear("Bows","Physical Damage: 15-50\nAttacks per Second: 1.5\nSockets: S S\nQuality: +16%","","Normal");
Check(First(bow).Fit==0,"blade rejects bow");
var archer=new Profile{Plan=Profile.Plans[1],Level=17};
Check(Compare.All(archer,bow)[0].Craft=="Base to review" && Compare.All(archer,bow)[0].Fit>0,"normal base, bow build");
var unique=Gear("Rings","","Your damage has a secret effect","Unique");
Check(First(unique).Verdict=="KEEP" && First(unique).Confidence=="Low" && First(unique).Next.Unknown.Count==1,"unknown unique protected, no price");
p.Record("Ring L",ring);
p.Record("Ring R",Gear("Rings","","+1 to maximum Life"));
var great=Gear("Rings","","+30% to all Elemental Resistances\n+75 to maximum Life");
Check(Compare.All(p,great).Count==2 && First(great).Slot=="Ring R" && First(great).Verdict=="EQUIP","both ring swaps");
p.Record("Off I",Knife(12,"+1 to maximum Life"));
Check(Compare.All(p,better).Count==4 && First(better).Slot=="Off I","both hands and sets");
p.Record("Main II",k);
Check(Compare.All(p,better).Single(x=>x.Slot=="Main II").Verdict!="EQUIP","inactive set needs review");
archer.Record("Main I",bow);
archer.Record("Off I",Gear("Shields","Armour: 34","+3 to maximum Life"));
Check(Compare.All(archer,bow)[0].Warnings.Any(w=>w.Contains("pairing")),"offhand conflict");
Check(First(Knife(99,"50% more Chaos Damage")).Verdict!="EQUIP","unknown more not increased");
p.Record("Main I",better,true);
Check(p.Totals["Fire res"]==78,"swap updates uncapped total");
var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
var disk=new Store(path);
disk.Save(new State{Profiles=[p,archer]});disk.Save(disk.Load());
Check(disk.Load().Profiles[0].At("Main I")?.Rate==58.5 && disk.Load().Profiles[1].Gear.Count==2,"two isolated profiles, offline restore");
File.Delete(disk.FilePath);File.Delete(disk.FilePath+".bak");Directory.Delete(path);
foreach(var bad in new[]{"","unrelated clipboard",ring.Raw.Split("Item Level")[0],ring.Raw+new string('a',18000),ring.Raw.Replace("39","four")}) {
    try{Parse(bad);throw new Exception("malformed text accepted");}catch(FormatException){Check(true,"rejected invalid input");}
}
Check(First(boots).Verdict=="KEEP","unique boots protected");
Check(First(Knife(110,"+2 to maximum Life","Level 9, 2 Int")).Verdict!="EQUIP","unknown attribute");
InventoryPoint bag=new(985,535),left=new(989,204),right=new(1127,201),main=new(920,150),off=new(1190,150);
Check(InventoryPoint.FromClient(2560,1440,1970,1070)==bag && bag.InBag,"1440p inventory coordinates");
Check(InventoryPoint.FromClient(1920,1080,1692,303)?.Slot("I")=="Ring R","1080p right ring");
// The panel is as high as the window and stands at its right edge, so a wider picture only adds room on the left.
foreach(var (w,h,rx,ry,bx,by) in new[]{(3440,1440,3134,402,2850,1070),(2560,1080,2330,301,2117,802),(1920,1200,1665,335,1428,892),(3840,1600,3500,447,3184,1189)}){
    Check(InventoryPoint.FromClient(w,h,rx,ry)?.Slot("I")=="Ring R" && InventoryPoint.FromClient(w,h,bx,by) is {InBag:true} at && at.Slot("I")==null,$"worn ring and bag at {w} x {h}");
    Check(InventoryPoint.FromClient(w,h,w/4,ry) is {InBag:false} left2 && left2.Slot("I")==null,$"the left half is no slot at {w} x {h}");
}
Check(InventoryPoint.FromClient(5120,1440,4814,402)==null && InventoryPoint.FromClient(1280,1024,1127,286)==null,"unsupported aspect ratio");
Check(new InventoryPoint(1058,207).Slot("I")=="Body" && new InventoryPoint(1058,112).Slot("I")=="Helmet" &&
      new InventoryPoint(1145,260).Slot("I")=="Boots" && new InventoryPoint(960,260).Slot("I")=="Gloves" &&
      new InventoryPoint(1058,284).Slot("I")=="Belt" && new InventoryPoint(1126,161).Slot("I")=="Amulet","armour and jewellery hit boxes");
var sync=new Profile{Level=30,Totals=new(){["Fire res"]=80,["Dex"]=15}};
string? Move(Item n,InventoryPoint to,bool drag=true,int end=500){
    var a=new DropAttempt(sync,n,bag,0);
    a.Step(ButtonEdge.LeftDown,bag,40);
    if(!drag){a.Step(ButtonEdge.LeftUp,bag,65);a.Step(ButtonEdge.LeftDown,to,280);}
    return a.Step(ButtonEdge.LeftUp,to,end);
}
Check(Move(ring,left)=="Ring L" && Move(ring,right,false)=="Ring R","drag and click to place in distinct rings");
Check(Move(k,main)=="Main I" && Move(k,off,false)=="Off I","dual dagger placement");
sync.Set="II";Check(Move(k,off)=="Off II","active second set");
sync.Set="I";
Check(Move(ring,main)==null && Move(k,left,false)==null,"wrong item class");
Check(Move(k,main,true,12001)==null && sync.Gear.Count==0,"timeout, no phantom equip");
Check(Move(Knife(44,"+3 to maximum Life","Level 45"),main)==null && Move(Knife(41,"+1 to maximum Life","Level 8, 35 Dex"),off)==null,"known impossible requirements");
var cancelled=new DropAttempt(sync,ring,bag,10);
cancelled.Step(ButtonEdge.LeftDown,new(932,524),120);
Check(cancelled.Done && cancelled.Step(ButtonEdge.LeftUp,left,200)==null,"wrong source cannot be reused");
Check(sync.Sync("Main I",k,false) && !sync.Sync("Main I",k,false) && sync.Undo.Count==1,"slot sync deduplicates");
Check(sync.Sync("Main I",better,true)&&sync.Sources["Main I"]==AutoGear.Drop && sync.Totals["Fire res"]==60,"drop recorded as inferred");
Check(sync.Sync("Main I",better,false) && sync.Sources["Main I"]==AutoGear.Copy && sync.Totals["Fire res"]==60,"slot copy confirms without double counting");
Check(sync.Revert()&&sync.Revert()&&sync.At("Main I")!.Raw==k.Raw&&sync.Totals["Fire res"]==80,"restore prior gear and totals");
disk=new Store(path); // Previous fixture deleted this folder. A new installation starts a new session.
disk.Save(new State{Profiles=[sync]});var restored=disk.Load();
Check(restored.Active.Revert() && restored.Active.Gear.Count==0,"undo after restart");
File.Delete(disk.FilePath);Directory.Delete(path);
Check(BuildFit.Rate(p,bow,"Main I").Grade=="Off build","wrong model is labelled");
var expected=Gear("Gloves","Evasion Rating: 30","Adds 3 to 8 Lightning damage to Attacks\n15% increased Projectile Damage");
Check(BuildFit.Rate(archer,expected,"Gloves").Score>BuildFit.Rate(p,expected,"Gloves").Score,"projectile build values compatible damage");
foreach(string old in new[]{"012","021","022","023"})
    if(!File.Exists("work/backup"+old+"/profiles.json"))Console.WriteLine("SKIP  local backup "+old+" is missing, its checks did not run");
if(File.Exists("work/backup012/profiles.json")){
    var original=new Store("work/backup012").Load();
    var monk=original.Active;
    foreach(var (slot,raw) in monk.Gear){
        var it=Parse(raw);
        var analysis=Compare.All(monk,it).Single(x=>x.Slot==slot);
        Console.WriteLine($"{slot}  {it.Name}   {analysis.Build.Grade}  {analysis.Fit}  {analysis.Build.Strengths}  {string.Join(",",it.Unknown)}");
        Check(it.Unknown.Count==0 && analysis.Verdict=="WORN","recorded gear fit "+slot);
    }
    Check(monk.Level==0 && BuildFit.Rate(monk,monk.At("Body")!,"Body").Basis==20,"worn level floor without writing a level");
    var upgraded=Parse(monk.Gear["Main I"].Replace("17-45","41-83").Replace("Rapture Needle","Test upgrade"));
    Check(Compare.All(monk,upgraded).First().Verdict=="EQUIP","measurable upgrade without new requirements");
    var harder=Parse(upgraded.Raw.Replace("Level 16","Level 25"));
    Check(Compare.All(monk,harder).First().Verdict=="CHECK","better but level unconfirmed");
    var installed=Path.Combine(path,"AppData","ExileLens","Data");
    var desktop=Path.Combine(path,"Desktop","ExileLens");
    Directory.CreateDirectory(installed);Directory.CreateDirectory(desktop);
    File.Copy("work/backup012/profiles.json",Path.Combine(installed,"profiles.json"));
    File.WriteAllText(Path.Combine(desktop,"portable.flag"),"");
    var active=Store.Resolve(desktop,Path.Combine(path,"AppData"),Path.Combine(path,"Desktop"));
    Check(active.FilePath==Path.Combine(installed,"profiles.json"),"desktop opens installed profile");
    active.PreserveForUpgrade();
    var migrated050=active.Load();
    Check(migrated050.RequiresSave && migrated050.Active.MemoryId!=Guid.Empty,"old profile gets a private build id");
    active.Save(migrated050);active.PreserveForUpgrade();
    Check(active.Load().Active.MemoryId==migrated050.Active.MemoryId && !active.Load().RequiresSave,"first migration is persistent");
    // The two independent imports of the same legacy file get different random identifiers.
    for(int i=0;i<original.Profiles.Count;i++)original.Profiles[i].MemoryId=migrated050.Profiles[i].MemoryId;
    Check(File.ReadAllBytes(Path.Combine(installed,"profiles.before-"+typeof(Store).Assembly.GetName().Version!.ToString(3)+".json")).SequenceEqual(File.ReadAllBytes("work/backup012/profiles.json")),"version backup immutable");
    Check(System.Text.Json.JsonSerializer.Serialize(active.Load())==System.Text.Json.JsonSerializer.Serialize(original),"retained every setting and item");
    var portable=new Store(Path.Combine(desktop,"Data"));portable.Save(new State());
    Check(Store.Resolve(desktop,Path.Combine(path,"AppData"),Path.Combine(path,"Desktop")).FilePath==portable.FilePath,"independent portable profile protected");
}
{
    // Exile Lens became Affixary in 1.9.0. Records must be found under either name and never be split.
    string root=Path.Combine(Path.GetTempPath(),"affixary-names-"+Guid.NewGuid().ToString("N")),data=Path.Combine(root,"Local"),desk=Path.Combine(root,"Desktop");
    string Home(string at,string name)=>Path.Combine(at,name)+Path.DirectorySeparatorChar;
    string Records(string at,string name)=>Path.Combine(at,name,"Data","profiles.json");
    string Found(string app)=>Store.Resolve(app,data,desk).FilePath;
    Directory.CreateDirectory(Path.Combine(desk,"Affixary"));File.WriteAllText(Path.Combine(desk,"Affixary","portable.flag"),"");
    Check(Found(Home(data,"Affixary"))==Records(data,"Affixary") && Found(Home(data,"ExileLens"))==Records(data,"ExileLens"),"fresh installation writes beside its own program");
    new Store(Path.Combine(data,"ExileLens","Data")).Save(new State());
    Check(Found(Home(data,"Affixary"))==Records(data,"ExileLens") && Found(Home(desk,"Affixary"))==Records(data,"ExileLens"),"records under the former name are still opened");
    new Store(Path.Combine(data,"Affixary","Data")).Save(new State());
    Check(Found(Home(data,"Affixary"))==Records(data,"Affixary") && Found(Home(data,"ExileLens"))==Records(data,"ExileLens") && Found(Home(desk,"Affixary"))==Records(data,"Affixary"),"each copy keeps its own records");
    Directory.Delete(root,true);
}
var times=new List<double>();
for(int j=0;j<550;j++){
    var start=Stopwatch.GetTimestamp();
    Compare.All(p,Reader.Parse(better.Raw));
    if(j>=50)times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
}
times.Sort();
Console.WriteLine(FormattableString.Invariant($"500 hot offline parses and comparisons, 6 items, 4 slots. p50 {times[249]:F3} ms, p95 {times[474]:F3} ms, max {times[^1]:F3} ms."));

var testP=new Profile{Level=28,SheetLevel=28,SheetAt=DateTimeOffset.UtcNow,Totals=new(){["Cold res"]=39,["Fire res"]=78}};
var suit=Gear("Body Armours","Evasion Rating: 165","+80 to maximum Life\n+26% to Fire Resistance");
testP.Record("Body",suit);
testP.Record("Main I",k);testP.Record("Off I",better);
testP.Record("Main II",Knife(44,"+41% to Cold Resistance"));
testP.Record("Boots",Gear("Boots","Armour: 32","+2 to maximum Life"));
testP.Record("Amulet",Gear("Amulets","","+5 to maximum Mana"));
Advice Evaluate(Item item,bool gold=false)=>SmartLoot.Decide(testP,Compare.All(testP,item),gold);
Item Base(string extra="",string rarity="Normal",string mod="")=>Gear("Body Armours","Armour: 8\n"+extra,mod,rarity);
Check(Evaluate(Base()).Action=="SELL","plain base for gold");
Check(Evaluate(Base("Quality: +5%")).Action=="SALVAGE","quality armour");
Check(Evaluate(Base("Sockets: S")).Action=="SALVAGE","socketed base");
Check(Evaluate(Base("Sockets: S","Magic","+3 to maximum Life (rune)")).Action=="REVIEW","rune protection");
Check(Evaluate(Base("","Rare","+2 to maximum Life")).Action=="DISENCHANT","rare to shards");
Check(Evaluate(Base("","Magic","+5 to maximum Mana"),true).Action=="SELL","gold preference");
Check(Evaluate(Base("","Magic","Unidentified")).Action=="IDENTIFY","unidentified protection");
Check(Evaluate(Base("","Rare","Unrecognised modifier")).Action=="REVIEW","unknown protection");
Check(Evaluate(Base("Corrupted")).Action=="STASH" && Evaluate(unique).Action=="STASH","special gear protected");
Check(Evaluate(suit).Action=="WORN" && Evaluate(testP.At("Main II")!).Action=="WORN","all sets protected");
Check(Evaluate(Gear("Gloves","Armour: 8","","Normal")).Action=="REVIEW","no baseline protection");
Check(Evaluate(Gear("Amulets","","+66 to maximum Life\n+15% to Cold Resistance")).Action=="EQUIP","clear amulet upgrade");
Check(Evaluate(Gear("Amulets","","+66 to maximum Life","Magic","Level 35")).Action=="STASH","future upgrade retained");
Check(Evaluate(Gear("Amulets","","+1 to Level of all Projectile Skills")).Action=="STASH","valuable skill modifier");
testP.Record("Ring L",great);
Check(Evaluate(ring).Action=="REVIEW","second ring missing");
var report=BuildDoctor.Run(testP);
Check(report.Defences.Single(x=>x.Name=="Cold res").Missing==36 && report.Defences.Single(x=>x.Name=="Cold res").Gear==30,"active totals and inactive weapon excluded");
Check(report.Defences.Count(x=>x.Total==null)==2 && report.Missing.Contains("Ring R"),"no fake caps on unknowns");
Check(report.Priorities[0].Slot=="Boots" && report.Priorities[0].Target.Contains("Movement"),"missing movement priority");
Check(report.Priorities.Any(x=>x.Slot=="Amulet"&&x.Target.Contains("Cold res")),"personalized amulet target");
var batch=new BagBatch(testP);
batch.Add(k,bag,0);batch.Add(ring,new(890,498),300);
batch.Step(ButtonEdge.LeftDown,bag,560);
Check(batch.Step(ButtonEdge.LeftUp,main,700)=="Main I" && batch.Candidate==k,"earlier copied item can be equipped");
var amb=new BagBatch(testP);
amb.Add(k,bag,0);amb.Add(better,new(992,535),100);
amb.Step(ButtonEdge.LeftDown,bag,200);
Check(amb.Done && amb.Candidate==null,"ambiguous pickup ignored");
var expiring=new BagBatch(testP);
expiring.Add(k,bag,0);expiring.Add(ring,new(890,498),10000);
expiring.Step(ButtonEdge.LeftDown,bag,12001);
Check(expiring.Done && expiring.Candidate==null,"later copies do not renew old candidates");
var log=new ProgressLog();
var generic=new Profile();
string prefix="2026/12/17 02:00:00 24221 3ef23181 [INFO Client 2000] : ";
string entry=prefix+"Alpha (Acolyte of Chayula) is now level 28";
log.Feed(prefix+"#Player: Alpha (Acolyte of Chayula) is now level 99");
Check(log.Match(generic)==null,"ignore chat");
log.Feed(entry);log.Feed(prefix+"Other (Duelist) is now level 44");
log.Feed("2026/12/17 02:01:30 31223 2caa05ff [DEBUG Client 2000] Generating level 32 area \"G2_town\" with seed 1");
generic.Progress=log.Match(generic);
Check(generic.EffectiveLevel==28 && log.ZoneText.Contains("Act 2") && generic.Level==0,"log level separate from area and saved profile");
Check(BuildFit.Rate(generic,k,"Main I").Basis==28 && !System.Text.Json.JsonSerializer.Serialize(generic).Contains("Alpha"),"local progress updates fit without storing log");
log.Feed(prefix+"Beta (Monk) is now level 30");
Check(log.Match(generic)==null,"ambiguous class skipped");
generic.Name="Alpha";
Check(log.Match(generic)?.Level==28,"exact match in co-op");
var lf=Path.GetTempFileName();
try{
    var feed=new ProgressLog();
    File.WriteAllText(lf,entry);feed.Poll(lf);
    Check(feed.Match(generic)==null,"wait for full log lines");
    File.AppendAllText(lf,"\r\n");feed.Poll(lf);
    Check(feed.Match(generic)?.Level==28&&!feed.Poll(lf),"consume appended log once");
    File.WriteAllText(lf,"");feed.Poll(lf);Check(feed.Match(generic)==null,"log rotation");
}finally{File.Delete(lf);}
if(Environment.GetEnvironmentVariable("LENS_TEST_LOG") is string location){
    var real=new ProgressLog();real.Poll(location);
    var saved=new Store("work/backup020").Load().Active;
    saved.Progress=real.Match(saved);
    Console.WriteLine("Local check "+saved.EffectiveLevel+" / "+real.ZoneText);
    Check(saved.Progress!=null,"matching character in local log");
    foreach(var target in BuildDoctor.Run(saved).Priorities.Take(3))Console.WriteLine(target);
}

var palm=Fixture("LoathPalm");
Check(palm.Unknown.Count==0 && palm["Mana leech %"]==5.48 && palm["Life on kill"]==8 && palm["Added Lightning"]==7,"Loath Palm advanced tooltip under tr-TR");
Check(palm["Armour"]==18 && palm["ES"]==8,"local hybrid defense is counted once");
var palmProfile=new Profile{Level=28,SheetLevel=28,SheetAt=DateTimeOffset.UtcNow,Totals=new(){["Lightning res"]=59,["Dex"]=57,["Int"]=35}};
palmProfile.Record("Main I",Knife(52,"+1 to maximum Life"));
palmProfile.Record("Gloves",Gear("Gloves","Evasion Rating: 23\nEnergy Shield: 10","Adds 4 to 6 Cold damage to Attacks\n+33 to maximum Mana\nAdds 2 to 3 Fire damage to Attacks\n+20% to Lightning Resistance","Rare"));
var palmRows=Compare.All(palmProfile,palm);
Check(palmRows[0].Verdict=="KEEP CURRENT"&&palmRows[0].Reason.Contains("59% to 39%"),"leech does not override resistance loss");
Check(SmartLoot.Decide(palmProfile,palmRows).Action=="DISENCHANT" && palmRows[0].BestGap < -2,"clear downgrade even with maximum sustain");
Check(SmartLoot.Decide(palmProfile,palmRows,true).Action=="SELL","respect user gold preference");
Check(Parse(palm.Raw.Replace("5.48(5-5.9)","5.48").Replace("as Mana","as Life"))["Life leech %"]==5.48,"plain life leech");
Check(Parse(palm.Raw.Replace("5.48(5-5.9)","5.48(5–5.9)"))["Mana leech %"]==5.48,"decimal range with en dash");
Check(Parse(palm.Raw.Replace("Leech 5.48(5-5.9)% of Physical Attack Damage as Mana","3% of Physical Attack Damage Leeched as Mana"))["Mana leech %"]==3,"alternative leech wording");
var unsafePalm=Parse(palm.Raw+"\nCannot gain Mana");
var unsafeTip=SmartLoot.Decide(palmProfile,Compare.All(palmProfile,unsafePalm));
Check(unsafeTip.Action=="REVIEW" && unsafeTip.Why.Contains("Cannot gain Mana"),"unsupported effect identified by name");
var valuablePalm=Parse(unsafePalm.Raw+"\n+200 to maximum Life");
Check(SmartLoot.Decide(palmProfile,Compare.All(palmProfile,valuablePalm)).Action=="STASH","retain promising partial items");
Check(Parse(palm.Raw.Replace("5.48(5-5.9)","5.4x")).Unknown.Count==1,"malformed leech stays unknown");
Check(Parse(palm.Raw.Replace("as Mana","as Mana while moving")).Unknown.Count==1,"conditional leech text not swallowed");
var nearProfile=new Profile{Level=28};
nearProfile.Record("Main I",k);
nearProfile.Record("Gloves",Gear("Gloves","Evasion Rating: 44","+30 to maximum Life"));
var closeOne=Gear("Gloves","Evasion Rating: 44","+25 to maximum Life\nLeech 5.48% of Physical Attack Damage as Mana");
var nearRows=Compare.All(nearProfile,closeOne);
Check(nearRows[0].WorstGap<0 && nearRows[0].BestGap>0 && nearRows[0].Verdict!="EQUIP" && SmartLoot.Decide(nearProfile,nearRows).Action=="STASH","close leech case kept for player choice");
var highOne=Gear("Gloves","Evasion Rating: 100","+90 to maximum Life\nLeech 4% of Physical Attack Damage as Life");
Check(SmartLoot.Decide(nearProfile,Compare.All(nearProfile,highOne)).Action=="EQUIP","clear upgrade survives conservative comparison");
nearProfile.Record("Gloves",closeOne);
var vsWorn=Compare.All(nearProfile,Gear("Gloves","Evasion Rating: 44","+35 to maximum Life"));
Check(vsWorn[0].WorstGap<0 && !SmartLoot.Decide(nearProfile,vsWorn).Recycle && vsWorn[0].Verdict!="EQUIP","worn leech can also matter");
var utility=Gear("Belts","","14% increased Flask Charges gained\n10% reduced Charm Charges used\nGain 3 Mana per enemy hit with Attacks");
Check(utility.Unknown.Count==0 && BuildFit.Rate(nearProfile,utility,"Belt").Conditional,"secondary utility has finite score bounds");
if(File.Exists("work/backup021/profiles.json")){
    var snap=new Store("work/backup021").Load();
    var character=snap.Active;
    if(character.Estimated)Check(!Compare.All(character,palm)[0].Reason.Contains("59% to 39%"),"legacy unverified totals are not a known Resistance loss");
    character.SheetLevel=character.EffectiveLevel;character.SheetAt=DateTimeOffset.UtcNow;character.SheetDerived=false;
    var checks=Compare.All(character,palm);
    var suggestion=SmartLoot.Decide(character,checks,snap.PreferGold);
    var comparison=checks[0];
    Console.WriteLine($"Gloves: {comparison.Current?.Name} {comparison.Previous} vs {comparison.Fit} / {comparison.WorstGap} .. {comparison.BestGap} / {comparison.Reason} / {suggestion.Action}");
    if(character.At("Gloves")?.Name=="Cataclysm Vise" && character.Totals.GetValueOrDefault("Lightning res")==59 && !snap.PreferGold)
        Check(suggestion.Action=="DISENCHANT" && comparison.Reason.Contains("39%"),"live saved glove comparison");
}

var coat=Fixture("WrathCoat");
Check(coat.Unknown.Count==0&&coat["Physical Thorns"]==6 && coat.Hit==0 && coat["Added Physical"]==0,"advanced Wrath Coat thorns are not attack damage");
Check(Parse(coat.Raw.Replace("5(5-7) to 7(7-10) Physical","Adds 5-7 Cold"))["Cold Thorns"]==6,"alternate thorns range");
Check(Parse(coat.Raw.Replace("5(5-7) to 7(7-10)","9 to 1")).Unknown.Count==1,"bad roll refused");
Check(Parse(coat.Raw+"\n20% increased Thorns Damage\n10% increased Stun Threshold\n25% reduced Freeze Duration on you").Unknown.Count==0,"secondary modifier variants");
var armorP=new Profile{Level=30,SheetLevel=30,SheetAt=DateTimeOffset.UtcNow,Totals=new(){["Fire res"]=27,["Dex"]=57,["Int"]=35}};
armorP.Record("Body",Gear("Body Armours","Evasion Rating: 64\nEnergy Shield: 30","+76 to maximum Life\n3.3 Life Regeneration per second\n+11% to Fire Resistance","Rare"));
var coatRows=Compare.All(armorP,coat);
Check(coatRows[0].Blocked&&coatRows[0].Reason.Contains("16%")&&SmartLoot.Decide(armorP,coatRows).Action=="DISENCHANT","Wrath Coat clear downgrade");
var mystery=Compare.All(armorP,Parse(coat.Raw+"\nUnknown property"));
var retain=SmartLoot.Decide(armorP,mystery);
Check(retain.Headline(armorP,mystery)=="KEEP CURRENT" && !retain.Recycle,"separate known swap blocker from unidentified value");
Check(retain.Headline(armorP,mystery.Append(mystery[0] with {Blocked=false}).ToList())=="REVIEW","all eligible slots must be blocked");
if(File.Exists("work/backup022/profiles.json")){
    var actual=new Store("work/backup022").Load().Active;
    actual.Level=30;actual.SheetLevel=actual.EffectiveLevel;actual.SheetAt=DateTimeOffset.UtcNow;actual.SheetDerived=false;
    var options=Compare.All(actual,coat);
    var choice=SmartLoot.Decide(actual,options);
    Console.WriteLine($"{options[0].Previous} vs {options[0].Fit} / {options[0].Reason} / {choice.Action}");
    if(actual.At("Body")?.Name=="Mind Shelter" && actual.Totals.GetValueOrDefault("Fire res")==27)
        Check(choice.Action=="DISENCHANT" && options[0].Fit==50.5 && options[0].Gap<0 && options[0].Reason.Contains("27% to 16%"),"confirmed Fire Resistance adds defensive weight without reversing a downgrade");
}
var soul=Fixture("SoulStinger");
Check(soul.Unknown.Count==0 && soul["Cold"]==9.5 && soul["Lightning"]==10.5 && soul["Elemental"]==0,"read typed elemental ranges");
Check(soul["Lucky ambush"]==1 && soul.Rate==80 && soul["Base crit"]==16.5,"conditional ambush not included in sustained DPS");
Check(Parse(soul.Raw.Replace(" (cold)",""))["Elemental"]==9.5,"unlabelled element remains unknown");
Check(Parse(soul.Raw.Replace("is Lucky","is Lucky while moving")).Unknown.Count==1,"unrecognised condition protected");
if(File.Exists("work/backup023/profiles.json")){
    var previous=new Store("work/backup022").Load().Active;
    previous.Level=30;
    previous.Record("Main I",Parse(previous.Gear["Main I"]+"\n+1 to Level of all Melee Skills"));
    previous.SheetLevel=previous.EffectiveLevel;previous.SheetAt=DateTimeOffset.UtcNow;previous.SheetDerived=false;
    var hands=Compare.All(previous,soul);
    var plan=SmartLoot.Decide(previous,hands);
    Console.WriteLine($"{plan} {hands[0].Summary} {hands[0].Current?.Rate} to {soul.Rate}");
    Check(hands[0].Slot=="Off I" && plan.Action=="CHECK UPGRADE" && plan.Why.Contains("48 Dex"),"upgrade off hand with explicit gem check");
    Check(hands.Single(r=>r.Slot=="Main I").Warnings.Any(x=>x.Contains("Melee levels")),"main hand skill level protected");
    previous.Totals["Dex"]=39;
    Check(Compare.All(previous,soul).Single(x=>x.Slot=="Off I").Blocked,"cannot borrow old dex");
    var after=new Store("work/backup023").Load().Active;
    Check(after.Totals.GetValueOrDefault("Dex")==48 && after.Totals.GetValueOrDefault("Int")==44 && after.Totals.GetValueOrDefault("Fire res")==27 && !after.Totals.ContainsKey("Life"),"recover additive totals from undo without stale life");
    Check(SmartLoot.Decide(after,Compare.All(after,soul)).Action=="WORN","new item already worn");
}

var chatProfile=new Profile{Name="PRIVATE_NAME",Notes="PRIVATE_NOTES",Level=37,Set="II"};
chatProfile.Record("Main I",Knife(30,"+12 to Strength"));
chatProfile.Record("Main II",Knife(50,"+10 to Dexterity"));
chatProfile.Record("Off II",Knife(40,"+9 to Intelligence"));
chatProfile.Sources["Off II"]=AutoGear.Drop;
chatProfile.Totals["Fire res"]=46;
chatProfile.Totals["Dex"]=55;
var draftText=ChatDraft.Compose(chatProfile,soul);
Check(draftText.Contains("Main II") && draftText.Contains("Off II") && !draftText.Contains("+12 to Strength") && draftText.Contains("tahmini"),"chat uses active pair and marks inferred gear");
Check(draftText.Contains(soul.Raw.ReplaceLineEndings("\r\n")) && !draftText.Contains("STASH") && !draftText.Contains("EQUIP"),"raw effects without recommendation bias");
Check(!draftText.Contains("PRIVATE") && draftText.Contains("Level 37") && draftText.Contains("Fire Resistance 46%") && draftText.Contains("Dexterity 55"),"chat excludes names and notes");
chatProfile.Record("Ring L",ring);
var ringDraft=ChatDraft.Compose(chatProfile,ring);
Check(ringDraft.Contains("Ring L metni") && ringDraft.Contains("Ring R bilgisi yok") && !ringDraft.Contains("Main II"),"rings and missing slot");
Check(ChatDraft.Compose(chatProfile,ring,"Ring L").Contains("Takılı eşya (Ring L)"),"worn sync is not candidate");
Check(ChatDraft.Compose(chatProfile,boots).Contains("Boots bilgisi yok") && !ChatDraft.Compose(chatProfile,boots).Contains("Off II"),"armour limited to relevant slot");
Check(System.Text.Json.JsonSerializer.Deserialize<State>("{}")!.ChatMode && !System.Text.Json.JsonSerializer.Deserialize<State>("{\"ChatMode\":false}")!.ChatMode,"existing profile defaults and opt out");

Check(DesktopAsk.Target("Build önerisi",true,true) && !DesktopAsk.Target("Exile Lens geliştirme",true,true),"exact active chat title, not sidebar");
Check(!DesktopAsk.Target("Build önerisi",false,true) && !DesktopAsk.Target("Build önerisi",true,false),"require project and header");
Check(DesktopAsk.Matches("x\r\ny","x\ny") && !DesktopAsk.Matches("x","extra x"),"editor readback");
Check(DesktopAsk.Answer("[EL1] Test [SON]","EL2")==null && DesktopAsk.Answer("[EL1] Test","EL1")==null,"stale and partial response rejected");
Check(DesktopAsk.Answer(" [EL1] Soul\nStinger [SON] Copy","EL1")=="Soul Stinger","accept matching response only");
Check(DesktopAsk.Answer(DesktopAsk.Request(draftText,"EL1"),"EL1")==null,"never display user question as response");
Check(DesktopAsk.Duplicate("gear","gear",59999) && !DesktopAsk.Duplicate("gear","gear",60000) && !DesktopAsk.Duplicate("x","gear",42),"duplicate cooldown");

DesktopAsk.Button disabledSend=new("Send",false,true);
DesktopAsk.Button enabledSend=new("Send",true,true);
Check(DesktopAsk.BlockReason("",[new("Dictate",true,true),disabledSend],true)==null,"empty Build chat with disabled Send");
Check(DesktopAsk.BlockReason("\r\n\u200b\ufeff ",[disabledSend],true)==null,"empty editor formatting");
Check(DesktopAsk.BlockReason("draft",[disabledSend],true)!=null,"do not replace text even with disabled Send");
Check(DesktopAsk.BlockReason("",[enabledSend],true)!=null,"enabled Send protects pending content");
Check(DesktopAsk.BlockReason("our message",[enabledSend],false)==null,"verified message can enable Send");
Check(DesktopAsk.BlockReason("",[new("Stop",true,true)],true)!=null,"active response blocks");
Check(DesktopAsk.BlockReason("",[new("Remove attachment",true,true)],true)!=null,"attachment blocks writing");
Check(DesktopAsk.BlockReason("our message",[new("Remove file x",true,true)],false)!=null,"attachment blocks send");
Check(DesktopAsk.BlockReason("",[new("Stop",true,false),disabledSend],true)==null,"hidden stop ignored");

var tag033="EL012345abcd";
var message033=DesktopAsk.Request(draftText,tag033);
var flat033=string.Join(" ",message033.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
Check(DesktopAsk.Matches(message033,flat033),"flattened multiline UIA readback");
Check(DesktopAsk.Matches(message033,flat033.Replace(" ","\u00a0")),"nonbreaking spaces in UIA editor");
Check(!DesktopAsk.Matches("1 20","120"),"whitespace must preserve distinct tokens");
Check(DesktopAsk.PendingTag(draftText,flat033)==tag033,"resume exact tagged item only");
Check(DesktopAsk.PendingTag(draftText,flat033+" extra")==null,"manual edits block resume");
Check(DesktopAsk.PendingTag(draftText.Replace("Soul Stinger","Other"),flat033)==null,"different item blocks resume");
Check(DesktopAsk.PendingTag(draftText,flat033.Replace(tag033,"ELinvalid"))==null,"invalid tag blocks resume");
Check(DesktopAsk.PendingTag(draftText,draftText)==null,"manual draft has no request tag");

var line034=DesktopAsk.EditorText(message033);
Check(!line034.Contains('\r') && !line034.Contains('\n') && line034.Contains(" | "),"single line editor payload");
Check(DesktopAsk.PendingTag(draftText,line034)==tag033 && DesktopAsk.PendingTag(draftText,flat033)==tag033,"resume current and previous format");
Check(DesktopAsk.PendingTag(draftText,line034+" added")==null,"modified editor text does not send");
Check(DesktopAsk.Active(false,7000,true),"source remains open after foreground changes");
Check(!DesktopAsk.Active(false,7000,false) && !DesktopAsk.Active(true,7000,true) && !DesktopAsk.Active(false,27000,true),"source closed, cancellation and deadline");

var primary035=new System.Drawing.Rectangle(0,0,2560,1440);
var panel035=new System.Drawing.Size(480,183);
System.Drawing.Point Place035(int x,int y,string pos="Near pointer")=>OverlayLayout.Locate(primary035,new(x,y),panel035,18,pos);
Check(Place035(3000,80)==new System.Drawing.Point(2062,18) && Place035(-550,170)==Place035(3000,80),"both secondary monitor directions fall back to primary");
Check(Place035(2560,10)==Place035(3000,80) && Place035(120,-120)==Place035(3000,80),"screen edge and stacked displays");
Check(Place035(100,200)==new System.Drawing.Point(118,218),"pointer inside primary");
Check(Place035(2559,1439)==new System.Drawing.Point(2061,1238),"near bottom right corner flips inside primary");
Check(Place035(-100,50,"Bottom left")==new System.Drawing.Point(18,1239),"fixed corner independent of cursor");
var work035=new System.Drawing.Rectangle(0,48,1920,1032);
Check(OverlayLayout.Locate(work035,new(-200,0),new(720,546),27,"Near pointer")==new System.Drawing.Point(1173,75),"scaled overlay and top taskbar");

var game036=new System.Drawing.Rectangle(-2560,0,2560,1440);
Check(OverlayLayout.Area(work035,game036,false)==game036,"game monitor wins even at negative coordinates");
Check(OverlayLayout.Area(work035,game036,true)==work035,"explicit Windows primary override");
Check(OverlayLayout.Area(work035,null,false)==work035 && OverlayLayout.Area(work035,System.Drawing.Rectangle.Empty,false)==work035,"missing game monitor fallback");
Check(OverlayLayout.Locate(game036,new(700,120),panel035,18,"Near pointer")==new System.Drawing.Point(-498,18),"pointer on other monitor cannot move reply away");
Check(OverlayLayout.Locate(game036,new(-2000,300),panel035,18,"Near pointer")==new System.Drawing.Point(-1982,318),"pointer on game monitor");

var p037=new Profile();
p037.Record("Amulet",Gear("Amulets","","+12 to Intelligence\n+19 to Dexterity\n+5% to Chaos Resistance\n22% increased maximum Energy Shield"));
var amber037=Gear("Amulets","","+10 to Strength\n+7% to all Elemental Resistances");
var q037=ChatDraft.Compose(p037,amber037);
Check(new[]{"Fire Resistance +7","Cold Resistance +7","Lightning Resistance +7","Chaos Resistance -5","Dexterity -19","Intelligence -12","Strength +10","Energy Shield % -22"}.All(q037.Contains),"amulet net changes and elemental split");
Check(DesktopAsk.Request(q037,tag033).Contains("400 karakter") && !q037.Contains("170 karakter"),"expanded structured decision");
Check(DesktopAsk.Answer("[EL1] Karar // Gerekçe // Kayıp [SON]","EL1")==string.Join(Environment.NewLine,"Karar","Gerekçe","Kayıp"),"separate readable sections");
Check(System.Text.Json.JsonSerializer.Deserialize<State>("{\"Seconds\":8}")!.ReplySeconds==25,"old settings migrate to 25 second replies");
Check(System.Text.Json.JsonSerializer.Deserialize<State>("{\"ReplySeconds\":0}")!.ReplySeconds==0,"persistent reply setting");

foreach(int dpi038 in new[]{96,120,144,192}){
    int scale038(int n)=>(int)Math.Round(n*dpi038/96d);
    var panel038=new System.Drawing.Rectangle(-2000,110,scale038(480),scale038(82));
    var close038=OverlayLayout.CloseBounds(panel038,dpi038);
    Check(panel038.Contains(close038) && close038.Size==new System.Drawing.Size(scale038(30),scale038(30)) && close038.Right<panel038.Right,"close button stays in panel at "+dpi038+" dpi");
    Check(close038.Left>panel038.Left+scale038(408) && close038.Bottom<panel038.Top+scale038(41),"close button avoids profile and message at "+dpi038+" dpi");
}

var q040=new SmartQueue();
var k040=Knife(61,"+9 to Dexterity");
Check(q040.Add(soul,0,true)==SmartQueue.Added.Queued && q040.Add(soul,100,true)==SmartQueue.Added.Duplicate && q040.Due==2500,"duplicate does not prolong collection");
q040.Add(ring,1000,true);q040.Add(k040,1500,true);
Check(q040.Take(3999,true).Length==0 && q040.Take(4000,true).SequenceEqual(new[]{soul,k040}),"debounce last copy, group compatible candidates");
Check(q040.Add(k040,4010,true)==SmartQueue.Added.Duplicate && q040.Add(boots,4050,true)==SmartQueue.Added.Queued && !q040.Take(7000,true).Any(),"copies during generation stay queued, one active batch");
q040.Finish(false,false);
Check(q040.Paused && q040.Count==4 && q040.Take(8000,true).Length==0,"preflight failure retains queue and pauses");
q040.Flush();
Check(q040.Take(8001,true).Length==2,"resume reuses unsent group");
q040.Finish(false,true);
Check(q040.Paused && q040.Count==2 && q040.Waiting[0]==ring,"unconfirmed invoke never requeues submitted batch");
q040.Flush();
Check(q040.Take(8002,true).Single()==ring,"next kind goes first");
q040.Finish(true,true);
Check(q040.Take(8003,true).Single()==boots,"last kind handled next");
q040.Reset();q040.Add(soul,0,false);q040.Refuse(q040.Take(0,false));
Check(!q040.Paused && !q040.Held && q040.Count==0,"a refused item alone is forgotten");
q040.Add(soul,0,false);var refused040=q040.Take(0,false);q040.Add(boots,1,false);
Check(q040.Refuse(refused040) && !q040.Refuse(refused040) && q040.Held && q040.Paused && q040.Count==2 && q040.Take(9000,false).Length==0,"with another one behind it both wait for the player");
q040.Flush();Check(!q040.Held && q040.Take(9000,false).Single()==soul && q040.Waiting.Single()==boots,"and go on in their order");
q040.Refuse(q040.Active);q040.PauseAfterSleep(false);Check(q040.Paused && !q040.Held,"after sleep the player decides");
q040.Reset();
for(int j040=0;j040<32;j040++)q040.Add(Knife(30+j040,""),j040,true);
Check(q040.Add(boots,50,true)==SmartQueue.Added.Full && q040.Take(3000,true).Length==6,"bounded memory, batch cap");
q040.ClearWaiting();Check(q040.Count==6,"clear preserves active group");
q040.Finish(true,true);
q040.Add(k040,0,false);q040.Add(soul,0,false);
Check(q040.Take(0,false).Single()==k040 && q040.Waiting.Single()==soul,"batch disabled keeps queue");
var p040=new Profile();p040.Record("Main I",Knife(100,""));
Item[] pair040=[soul,k040];
var draft040=BatchPrompt.Compose(p040,pair040);
Check(draft040.Contains("Aday @1") && draft040.Contains("Aday @2") && draft040.Contains("Takılı Main I") && draft040.Contains("Takılı Off I") && pair040.All(x=>draft040.Contains(x.Raw)),"multi comparison shares equipped weapons");
Check(BatchPrompt.Compose(p040,[soul])==ChatDraft.Compose(p040,soul),"single compares using detailed local differences");
string a040=DesktopAsk.Answer("[EL1] @2 KORU // Kalsın // +9 Dex // 4 DPS @1 TAK // Tak // +41 DPS // 9 Dex [SON]","EL1")!;
var rows040=BatchPrompt.Parse(pair040,a040);
Check(rows040.Length==2 && rows040[0].Name==k040.Name && rows040[1].Name==soul.Name && rows040[1].Verdict=="TAK" && rows040[1].Gains=="+41 DPS" && rows040[1].Losses=="9 Dex","reordered replies map by candidate ID and preserve stat boundaries");
foreach(string bad040 in new[]{"@1 TAK // OK","@1 TAK // A @1 KORU // B","@2 TAK // B @3 TAK // C","unstructured","@1 KORU @2 TAK // B"})
    Check(BatchPrompt.Parse(pair040,bad040).Single().Verdict=="KONTROL","ambiguous reply stays neutral: "+bad040);
var timer040=new ReadingClock(25000);
Check(!timer040.Advance(5000,false) && !timer040.Advance(120000,true) && timer040.Remaining==20000 && !timer040.Advance(19999,false) && timer040.Advance(1,false),"hover or pin pauses exact remaining time");
Check(!new ReadingClock(0).Advance(999999,false),"indefinite timer");
var loc040=OverlayLayout.SavePoint(game036,panel035,new(-1400,510));
Check(OverlayLayout.RestorePoint(game036,panel035,loc040.X,loc040.Y)==new System.Drawing.Point(-1400,510),"restore position on negative origin");
Check(OverlayLayout.RestorePoint(game036,panel035,-200,20000)==new System.Drawing.Point(-2560,1257),"saved coordinates clamped to monitor");
var old040=System.Text.Json.JsonSerializer.Deserialize<State>("{\"ReplySeconds\":45}")!;
Check(old040.ReplySeconds==45 && old040.ReplySound && old040.BatchCompare && old040.PanelX==null,"upgrade old settings with safe defaults");
Check(BatchPrompt.Parse([soul],"@1 TAK // eksik // +4").Single().Verdict=="KONTROL","missing stat field cannot turn green");
Check(BatchPrompt.Parse([soul],"**@1 KORU** // mevcut kalsın // Yok // 9 Dex").Single().Losses=="9 Dex","rich text markup around verdict");
var pRing040=new Profile();pRing040.Record("Ring L",ring);pRing040.Record("Ring R",Gear("Rings","","+9 to Dexterity"));
var dual040=BatchPrompt.Compose(pRing040,[ring,Gear("Rings","","+25 to maximum Life")]);
Check(dual040.Contains("Aynı metin: Ring L.") && dual040.Contains("Takılı Ring R") && dual040.Contains("Dexterity -9"),"ring batch checks both slots and includes local changes");

var hero050=new Profile{Name="PrivateChar",Notes="PrivateThoughts",Level=28};
Check(!hero050.RememberLevel(new("Another","Monk",70)) && !hero050.RememberLevel(new("PrivateChar","Ranger",70)),"level cannot leak from co-op or a different class");
Check(hero050.RememberLevel(new("PrivateChar","Acolyte of Chayula",48)) && !hero050.RememberLevel(new("PrivateChar","Monk",30)) && hero050.EffectiveLevel==48,"remember matched ascending level, never regress");
hero050.Sync("Ring L",Gear("Rings","","+7 to all Attributes\n+9% to all Elemental Resistances"),false);
hero050.Sync("Ring R",Gear("Rings","","+12 to Intelligence\n+11% to Chaos Resistance"),false);
hero050.Sync("Main I",Knife(31,"+1 to Level of all Melee Skills"),false);
hero050.Record("Main II",Knife(79,"+36 to Strength\n+3 to Level of all Lightning Skills"));
var snapshot050=new LiveBuild(hero050);
Check(snapshot050.Worn.Count==3 && snapshot050.Bonus["Int"]==19 && snapshot050.Bonus["Str"]==7 && snapshot050.Bonus["Fire res"]==9 && snapshot050.Bonus["Chaos res"]==11,"gear contributions exclude inactive weapons and split all bonuses");
Check(snapshot050.SkillBonuses=="+1 to Level of all Melee Skills" && !snapshot050.Context.Contains("Kayıtlı toplamlar") && snapshot050.Context.Contains("karakter toplamı değil"),"never convert item bonuses to sheet totals");
var gem050=Gem.Read("Item Class: Skill Gems\nRarity: Gem\nBlade of Night\n--------\nAttack, Melee\nLevel: 12 (augmented)\n--------\nRequires: Level 41, 38 Dex, 28 Int")!;
Check(gem050.Name=="Blade of Night" && gem050.Level==12 && gem050.Requirements=="38 Dex, 28 Int","gem level separated from character requirements");
var support050=Gem.Read("Item Class: Support Gems\nRarity: Gem\nRapid Attacks\n--------\nSupport")!;
Check(support050.Support && support050.Level==0 && Gem.Read(soul.Raw)==null && Gem.Read("Item Class: Skill Gems\nRarity: Gem\nUncut Skill Gem\n--------\nLevel: 12")==null,"gem type, uncut and non-gem guards");
string sig050=LiveBuild.Signature(hero050);
hero050.Observe(support050);hero050.Observe(gem050);hero050.Observe(gem050);
Check(hero050.CopiedGems.Count==2 && LiveBuild.Signature(hero050)==sig050 && !ChatDraft.Compose(hero050,soul).Contains("Rapid Attacks"),"shop gem copies do not influence build or requests");
hero050.Track(gem050);hero050.Track(support050);
hero050.Observe(gem050 with {Level=13});
Check(hero050.Skills.Count==2 && hero050.Skills[0].Level==12 && hero050.CopiedGems.Count==1,"candidate gem upgrade never silently changes active skill");
hero050.Track(hero050.CopiedGems.Single());
var next050=new LiveBuild(hero050);
var chat050=ChatDraft.Compose(hero050,soul);
var multi050=BatchPrompt.Compose(hero050,pair040);
Check(LiveBuild.Signature(hero050)!=sig050 && hero050.Skills.Count==2 && hero050.CopiedGems.Count==0,"tracked skill update replaces previous gem");
foreach(var content050 in new[]{chat050,multi050}){
    var clean050=content050.ReplaceLineEndings("\n");
    Check(clean050.Contains(next050.Context.ReplaceLineEndings("\n")) && clean050.Contains("Blade of Night Lv 13") && clean050.Contains("Rapid Attacks (support)") && clean050.Contains("Level 48") && !clean050.Contains("Private") && !clean050.Contains("+36 to Strength"),"single and batch share current context, no private notes or inactive gear");
}
hero050.Totals=new(){["Fire res"]=58,["Dex"]=50};hero050.SheetAt=DateTimeOffset.UtcNow;hero050.SheetLevel=48;
var sigGear050=LiveBuild.Signature(hero050);
var replacement050=Gear("Rings","","+17 to Dexterity\n+20% to Fire Resistance");
Check(!hero050.Estimated && hero050.Sync("Ring L",replacement050,true) && hero050.Estimated && hero050.Totals["Fire res"]==69 && hero050.Totals["Dex"]==60,"swap carries forward additive differences and marks estimated");
Check(LiveBuild.Signature(hero050)!=sigGear050 && ChatDraft.Compose(hero050,soul).Contains("Fire Resistance 69%") && BatchPrompt.Compose(hero050,pair040).Contains("tahmini"),"other slot stats reflected in dagger prompt");
Check(hero050.Sync("Ring L",replacement050,false) && hero050.Totals["Dex"]==60 && new LiveBuild(hero050).Inferred==0,"confirmed swap adds no double bonus");
Check(hero050.Revert() && hero050.Revert() && LiveBuild.Signature(hero050)==sigGear050 && !hero050.Estimated,"undo restores sheet confidence and source");
var unknown050=Gear("Rings","","+12 to Intelligence\nStrange unmapped effect");
hero050.Sync("Ring L",unknown050,false);
Check(hero050.Totals.Count==0 && !new LiveBuild(hero050).Context.Contains("Fire Resistance 58%"),"unreliable swaps do not reuse old totals");
hero050.Revert();
var character050=new Profile{Name="Other",Level=5,Class="Ranger",Plan=Profile.Plans[1]};
var store050=new Store(Path.Combine(path,"profile050"));
store050.Save(new State{Profiles=[hero050,character050]});
var loaded050=store050.Load();
Check(loaded050.Active.EffectiveLevel==48 && loaded050.Active.Progress==null && loaded050.Active.Skills.Count==2 && loaded050.Active.MemoryId==hero050.MemoryId && loaded050.Active.SeenAt.Count==4,"offline restart retains equipment, levels and skills");
loaded050.Index=1;
Check(loaded050.Active.MemoryId!=hero050.MemoryId && loaded050.Active.EffectiveLevel==5 && loaded050.Active.Skills.Count==0 && loaded050.Active.Gear.Count==0 && !ChatDraft.Compose(loaded050.Active,soul).Contains("Rapid Attacks"),"second profile cannot inherit skills or gear");
var waiting050=new SmartQueue();
waiting050.Add(soul,0,true);waiting050.Add(replacement050,1,true);
hero050.Sync("Ring L",replacement050,false);
Check(waiting050.RemoveWorn(hero050)==1 && waiting050.Waiting.Single()==soul,"auto remove worn gear without discarding unrelated candidates");

var text051=DesktopAsk.Answer("[EL1] @2 Üzerindeki kalsın // Mind Shelter takılı kalsın. // 8 puan soğuk direnci // 76 can @1 Bunu tak // Soul Stinger tak. // 9 zekâ // 9 çeviklik [SON]","EL1")!;
var rows051=BatchPrompt.Parse(pair040,text051);
Check(rows051.Length==2 && rows051[0].Name==k040.Name && rows051[0].Verdict=="KORU" && rows051[1].Verdict=="TAK","plain Turkish labels, correct item after reordering");
Check(rows051[0].Summary.Contains("Üzerindeki kalsın") && !rows051[0].Summary.Contains("KORU") && rows051[0].Summary.Contains("Bunu takarsan") && rows051[0].Summary.Contains("Kaybedersin    76 can"),"last reply spells out action and comparison direction");
foreach(var (code051,label051) in new[]{("TAK","Bunu tak"),("KORU","Üzerindeki kalsın"),("KONTROL","Önce kontrol et"),("SAKLA","Sonraya sakla"),("TAKILI","Zaten takılı")}){
    var old051=BatchPrompt.Parse([soul],"@1 "+code051+" // Öneri // Yok // ?").Single();
    var parsed051=BatchPrompt.Parse([soul],"@1 "+label051+" // Öneri // Yok // ?").Single();
    Check(old051==parsed051 && parsed051.Decision==label051 && parsed051.HasChanges==(code051!="TAKILI"),"current and legacy decisions match "+label051);
}
Check(BatchPrompt.Parse([soul],"@1 **ÜZERİNDEKİ KALSIN** // Mevcut yüzüğün daha iyi. // Yok // 10 can").Single().Verdict=="KORU","Turkish uppercase and markdown");
Check(BatchPrompt.Parse([soul],"@1 Bunu takma // Eksik // Yok // ?").Single().Unreadable && BatchPrompt.Parse([soul],"@1 Bunu tak // // 8 can // ?").Single().Unreadable,"ambiguous label and missing explanation never recommend equip");
Check(DesktopAsk.Request(chat050,"EL1").Contains("Üzerindeki kalsın") && chat050.Contains("hangisini çıkarıp") && multi050.Contains("hangisini çıkarıp"),"both prompt modes request clear guidance");

var p052=new Profile{Totals=new(){["Evasion"]=385,["Lightning res"]=22,["Dex"]=53,["ES"]=192}};
p052.Record("Main I",soul);
foreach(var message052 in new[]{ChatDraft.Compose(p052,soul),ChatDraft.Compose(p052,soul,"Main I"), BatchPrompt.Compose(p052,pair040),DesktopAsk.Request(ChatDraft.Compose(p052,soul),"EL1")}){
    Check(message052.Contains("doğal Türkçe") && message052.Contains("İngilizce adlarıyla bırak") && !message052.Contains("güç, çeviklik"),"Turkish prose and English terminology in each request mode");
    Check(new[]{"Lightning Resistance 22%","Evasion 385","Dexterity 53","Energy Shield 192","Main Hand=Soul Stinger"}.All(message052.Contains),"full English names in request context");
}
var reply052=BatchPrompt.Parse([soul],DesktopAsk.Answer("[EL1] @1 Üzerindeki kalsın // Mind Shelter takılı kalsın. // 35 Evasion, 12 puan Lightning Resistance // 76 Life [SON]","EL1")!).Single();
Check(reply052.Decision=="Üzerindeki kalsın" && reply052.Summary.Contains("35 Evasion, 12 puan Lightning Resistance") && reply052.LossText=="76 Life","Turkish action keeps original English stat labels");

Check(new[]{"Cost: 1,250 Gold","Buy Price:\n1250 Gold","Price: 1.250 Gold","Purchase Cost: 1 250x Gold"}.All(x=>VendorOffer.Price(x)=="1.250 Gold"),"explicit Gold amounts, grouping and split lines");
Check(new[]{"Sell Price: 55 Gold","20% increased Gold found","1,202 Gold","Cost: 1 Divine Orb","Price: 1.2 Gold","Cost: 30 Gold\nPrice: 70 Gold"}.All(x=>VendorOffer.Price(x)==""),"unlabelled, sell, ambiguous and non-Gold prices cannot drive purchases");
var knife060=Parse(soul.Raw+"\nCost: 1,250 Gold");knife060.Vendor=true;
var feet060=Gear("Boots","Evasion Rating: 120","+12 to maximum Life");feet060.Vendor=true;
Item[] offers060=[knife060,feet060];
var q060=new SmartQueue();
Check(q060.Add(knife060,10,false)==SmartQueue.Added.Queued && q060.Add(feet060,3400,false)==SmartQueue.Added.Queued && q060.Take(6899,false).Length==0,"Vendor waits after last copy with regular batching disabled");
Check(q060.Add(feet060,3600,false)==SmartQueue.Added.Duplicate && q060.Take(6900,false).SequenceEqual(offers060),"Vendor deduplicates and compares different slots");
q060.Finish(true,false);
var plain060=Parse(feet060.Raw);
q060.Add(feet060,100,true);q060.Add(plain060,110,true);
Check(q060.Take(4000,true).Single()==feet060,"ordinary and vendor copies stay separate");
q060.Finish(true,false);
Check(q060.Take(4100,true).Single()==plain060,"ordinary comparison resumes");
q060.Reset();
for(int i=1;i<=13;i++){
    var offer=Parse(soul.Raw+"\nCost: "+i+" Gold");offer.Vendor=true;
    q060.Add(offer,i,true);
}
Check(q060.Take(4000,true).Length==12 && q060.Waiting.Count==1,"oversize vendor list is split without losing offers");
var hero060=new Profile{Level=48};
hero060.Record("Main I",Knife(145,"+5 to Dexterity"));hero060.Record("Off I",Knife(29,"+20 to Accuracy Rating"));
hero060.Record("Off II",Knife(260,""));hero060.Record("Boots",plain060);
var check060=BuildHealth.Analyze(hero060);
Check(check060.Findings.All(x=>!x.Summary.Contains("puan eksik")) && check060.Findings.Any(x=>x.Summary.Contains("toplamları")),"no cap deficits inferred from incomplete sheet");
Check(check060.Findings.Any(x=>x.Slot=="Off I" && x.Severity=="Yüksek" && x.Summary.Contains("Weapon DPS")) && check060.Findings.All(x=>x.Slot!="Off II"),"active dagger gap uses only active set");
Check(check060.Findings.Any(x=>x.Slot=="Boots" && x.Severity=="Orta" && x.Summary.Contains("Movement Speed")),"missing Movement Speed ranked");
hero060.SheetLevel=hero060.Level;hero060.SheetAt=DateTimeOffset.UtcNow;
hero060.Totals=new(){["Fire res"]=17,["Cold res"]=76,["Lightning res"]=85};
var report060=BuildHealth.Analyze(hero060);
Check(report060.Findings[0].Severity=="Kritik" && report060.Findings[0].Summary.Contains("Fire Resistance 17%") && report060.Findings[0].Summary.Contains("58 puan") && report060.Target.Contains("Movement Speed, Life ve Fire Resistance"),"highest priority directs a specific purchase");
hero060.Sources["Boots"]=AutoGear.Drop;
Check(!BuildHealth.Analyze(hero060).Findings.Any(x=>x.Summary.Contains("Movement Speed")),"unverified equipment not presented as confirmed");
hero060.Sources.Clear();
var vendor060=BatchPrompt.Compose(hero060,offers060);
var request060=DesktopAsk.Request(vendor060,"EL1");
Check(vendor060.Contains("Takılı Main I") && vendor060.Contains("Takılı Off I") && vendor060.Contains("Takılı Boots") && !vendor060.Contains("Takılı Off II") && vendor060.Contains("Alış fiyatı: 1.250 Gold") && vendor060.Contains("Alış fiyatı: bilinmiyor"),"vendor context includes correct active slots and priced offers");
Check(request060.Contains("Geçici yükseltme") && request060.Contains("Satın alma") && request060.Contains("İngilizce adlarıyla bırak") && !request060.Contains("@1 Bunu tak"),"vendor-specific purchase vocabulary and English game terms");
var response060=DesktopAsk.Answer("[EL1] @2 Geçici yükseltme // Boots için kısa süreli fayda. // 12 Life // Yok @1 Satın al // Off Hand için bu fiyata değer. // 8 Weapon DPS // 5 Dexterity [SON]","EL1")!;
var results060=BatchPrompt.Parse(offers060,response060).Select(x=>x with{Milliseconds=4860}).ToArray();
Check(results060.Length==2 && results060[0].Candidate==2 && results060[0].PriceLabel=="Fiyat bilinmiyor" && results060[0].Verdict=="TEMP" && results060[1].Candidate==1 && results060[1].PriceLabel=="1.250 Gold" && results060[1].Timing=="4,9 sn","reordered replies keep price, timing, slot and decision");
Check(BatchPrompt.Parse([feet060],"@1 Satın al // Boots için iyi. // Yok // Yok").Single().Verdict=="VALUE","no purchase endorsement at an unknown price");
Check(BatchPrompt.Parse([knife060],"@1 Satın alma // Gerek yok. // Yok // Yok").Single().Verdict=="PASS","negative vendor decision cannot match positive");
Check(BatchPrompt.Parse([feet060],"@1 Bunu tak // Tak. // ? // ?").Single().Unreadable && BatchPrompt.Parse([plain060],"@1 Satın al // Al. // ? // ?").Single().Unreadable,"wrong mode decision rejected");
var folder060=Path.Combine(path,"reviews060");
var log060=new ReviewLog(folder060,hero060.MemoryId);
Check(log060.Record(hero060,offers060,results060),"save comparison history");
var disk060=new ReviewLog(folder060,hero060.MemoryId);
var saved060=disk060.Find(hero060,offers060);
Check(saved060.Length==2 && saved060[1].Cached && saved060[1].Milliseconds==4860 && saved060[1].Price=="1.250 Gold" && !File.ReadAllText(Directory.GetFiles(folder060).Single()).Contains("Item Class"),"restart restores prices and cached answers without raw equipment");
Check(!disk060.Record(hero060,offers060,saved060) && !disk060.Record(hero060,offers060,[results060[0]]) && disk060.Rows.Count==2,"cache hits and incomplete responses never enter history");
var priced060=Parse(soul.Raw+"\nCost: 5,000 Gold");priced060.Vendor=true;
Check(disk060.Find(hero060,[priced060,feet060]).Length==0 && disk060.Find(hero060,[knife060]).Length==0 && disk060.Find(hero060,[knife060,plain060]).Length==0,"changing cost, list or vendor flag invalidates reply");
var stamp060=ReviewLog.BuildKey(hero060);
hero060.Record("Off II",Knife(31,""));hero060.Notes="Notes";hero060.Record("Boots",plain060);
Check(ReviewLog.BuildKey(hero060)==stamp060,"private notes, rechecks and alternate weapon do not invalidate active build");
hero060.Totals["Fire res"]++;
Check(disk060.Find(hero060,offers060).Length==0,"stat change invalidates reply");
hero060.Totals["Fire res"]--;hero060.Track(new Gem("Blade of Night",10));
Check(disk060.Find(hero060,offers060).Length==0,"skill change invalidates reply");
hero060.Skills.Clear();hero060.Level++;
Check(disk060.Find(hero060,offers060).Length==0,"level changes invalidate history match");
hero060.Level--;hero060.Record("Off I",soul);
Check(disk060.Find(hero060,offers060).Length==0,"active gear change invalidates reply");
var other060=new Profile();
var readiness060=new Profile{Level=48};
readiness060.Record("Ring R",Gear("Rings","","Adds 1 to 4 Physical Damage to Attacks\n+12 to Intelligence\n+7 to all Attributes"));
var focus060=BuildHealth.Analyze(readiness060);
Check(focus060.TargetSlot=="Ring R" && focus060.Target.Contains("19 Intelligence") && focus060.Target.Contains("Added Damage to Attacks") && !focus060.Target.Contains("puan eksik"),"offensive ring upgrade preserves attributes without inventing a resistance gap");
var limitQueue060=new SmartQueue();
limitQueue060.Add(knife060,100,true);limitQueue060.Add(plain060,110,false);
Check(limitQueue060.Take(120,false).Length==0 && limitQueue060.Take(3600,false).Single()==knife060,"switching mode does not shorten a pending vendor collection");
Check(!disk060.Record(hero060,offers060,[results060[0],results060[1] with {Price="2.500 Gold"}]),"wrong candidate price cannot enter history");
Check(!disk060.Record(hero060,offers060,[results060[0],results060[1] with {Name="wrong"}]),"wrong candidate name cannot enter history");
Check(new ReviewLog(folder060,other060.MemoryId).Rows.Count==0,"separate history per character");
for(int i=0;i<49;i++)disk060.Record(hero060,[soul],[reply052]);
var recent060=new ReviewLog(folder060,hero060.MemoryId);
Check(recent060.Rows.Count==50 && recent060.Rows.Last().Count==2 && recent060.Find(hero060,[soul]).Single().Cached,"latest 50 individual evaluations persisted");
Check(recent060.Clear() && new ReviewLog(folder060,hero060.MemoryId).Rows.Count==0,"clear removes cached answers and history");
Directory.Delete(folder060);
int calls060=0;var waits060=new List<int>();
Task<int> Try060()=>++calls060==4?Task.FromResult(7):Task.FromException<int>(new IOException());
Task Wait060(int ms){waits060.Add(ms);return Task.CompletedTask;}
Check(Reconnect.Run(Try060,e=>e is IOException,Wait060,default).GetAwaiter().GetResult()==7 && waits060.SequenceEqual(new[]{1000,2000,4000}),"transient disconnect recovers with bounded delays");
calls060=0;waits060.Clear();
try{Reconnect.Run(Try060,_=>false,Wait060,default).GetAwaiter().GetResult();throw new Exception("unexpected retry");}
catch(IOException){Check(calls060==1 && waits060.Count==0,"non-retryable errors stop immediately");}
try{Reconnect.Run(()=>Task.FromException<int>(new IOException()),_=>true,Wait060,default).GetAwaiter().GetResult();throw new Exception("unbounded");}
catch(IOException){Check(waits060.SequenceEqual(new[]{1000,2000,4000,8000}),"disconnect stops after four waits");}
using(var cancel060=new CancellationTokenSource()){
    calls060=0;
    try{Reconnect.Run(Try060,_=>true,_=>{cancel060.Cancel();return Task.CompletedTask;},cancel060.Token).GetAwaiter().GetResult();throw new Exception("ignored cancel");}
    catch(OperationCanceledException){Check(calls060==1,"cancel prevents another connection attempt");}
}

var perf070=new Profile();
perf070.Record("Main I",soul);
var isolated070=perf070.At("Main I")!;
isolated070.Stats.Clear();isolated070.Name="changed";isolated070.Unknown.Add("x");
Check(perf070.At("Main I")!.Name==soul.Name && perf070.At("Main I")!.Rate==soul.Rate && perf070.At("Main I")!.Unknown.Count==soul.Unknown.Count,"cached slot isolated from mutable results");
perf070.Gear["Main I"]=k.Raw;
Check(perf070.At("Main I")!.Raw==k.Raw,"direct slot changes invalidate parsed snapshot");
perf070.Gear.Remove("Main I");
Check(perf070.At("Main I")==null,"removed slot no longer cached");

var integrityDir=Path.Combine(path,"integrity");
var integrity=new Store(integrityDir);
var initial=new State{PanelX=312,ReplySeconds=61,AutoCopy=false};
initial.Active.Record("Off I",k);initial.Active.Track(new Gem("Blade of Night",8));
integrity.Save(initial);
var firstBytes=File.ReadAllBytes(integrity.FilePath);
initial.Active.Sync("Off I",soul,false);integrity.Save(initial);
Check(File.ReadAllBytes(integrity.FilePath+".bak").SequenceEqual(firstBytes) &&
    File.ReadAllBytes(Directory.GetFiles(integrity.BackupFolder).Single()).SequenceEqual(firstBytes),"daily backup and previous version identical to prior valid bytes");
var snapshot070=integrity.Load();
Check(snapshot070.Active.At("Off I")!.Raw==soul.Raw && snapshot070.Active.Skills.Count==1 && snapshot070.PanelX==312 && snapshot070.ReplySeconds==61 && !snapshot070.AutoCopy,"equipment, skill and settings survive restart");
var healthy070=File.ReadAllBytes(integrity.FilePath);
snapshot070.Active.Gear["Boots"]=soul.Raw;
try{integrity.Save(snapshot070);throw new Exception("invalid slot saved");}
catch(InvalidDataException){Check(File.ReadAllBytes(integrity.FilePath).SequenceEqual(healthy070),"invalid slot cannot overwrite valid build");}
File.WriteAllText(integrity.FilePath,"{}");
try{integrity.Save(initial);throw new Exception("stale writer");}
catch(IOException){Check(File.ReadAllText(integrity.FilePath)=="{}","external edit protected");}
try{new Store(integrityDir).Load();throw new Exception("partial profile accepted");}
catch(InvalidDataException){Check(true,"partial JSON does not create blank state");}
File.Delete(integrity.FilePath);File.Delete(integrity.FilePath+".bak");
try{new Store(integrityDir).Load();throw new Exception("lost backup");}
catch(InvalidDataException){Check(true,"missing primary with daily backup blocks silent reset");}

var ticket070=new CopyTicket(71,(nint)12,19);
Check(ticket070.Matches(71,12,19,0) && ticket070.Matches(71,12,19,19) && !ticket070.Matches(72,12,19,19) && !ticket070.Matches(71,13,19,19) && !ticket070.Matches(71,12,19,20),"clipboard retry only for original sequence, game, and writer");
Check(Enumerable.Range(0,4).Select(CopyTicket.Delay).SequenceEqual(new[]{25,60,120,0}),"bounded clipboard backoff");
var g070=new SendGate();int claims070=0;
Parallel.For(0,64,_=>{if(g070.TryClaim())Interlocked.Increment(ref claims070);});g070.Seal();
Check(claims070==1 && g070.Attempted && !g070.TryClaim(),"concurrent submission and ambiguous acknowledgement cannot repeat Invoke");
var stale070=new SendGate();stale070.Seal();
Check(!stale070.TryClaim() && !stale070.Attempted,"late worker cannot submit after timeout");
var retry070=new SmartQueue();retry070.Add(knife060,1,true);var owner070=retry070.Take(4000,true);
retry070.Add(feet060,4001,true);
retry070.Finish(owner070,false,false);retry070.Flush();
var second070=retry070.Take(4100,true);
Check(second070.Single()==knife060 && retry070.Waiting.Single()==feet060,"retry maintains the exact pending batch");
Check(!retry070.Finish(owner070,true,true) && retry070.Active==second070,"late completion cannot retire a replacement group");
retry070.Reset();Check(!retry070.Finish(second070,false,false) && retry070.Count==0,"old profile work cannot reappear");
var recent070=new RecentSubmissions();recent070.Mark("profile1",offers060,10);
Check(recent070.Contains("profile1",feet060,20) && !recent070.Contains("profile1",plain060,21) && !recent070.Contains("profile2",feet060,22) && !recent070.Contains("profile1",feet060,60010),"uncertain sends protected across batch, price, mode and profile");
Check(DesktopAsk.BlockReason("\u2060\u200f",[new("Send message",false,true)],true)==null && DesktopAsk.BlockReason("kişisel taslak",[],true)!=null,"empty formatting vs real draft");
Check(DesktopAsk.IsSend("Send prompt") && !DesktopAsk.IsSend("Send feedback") && DesktopAsk.BlockReason("",[new("Gönder",true,true)],true)!=null,"exact Send labels only");


Check(ReadingClock.Elapsed(500000,101)==250 && ReadingClock.Elapsed(150,101)==49 && ReadingClock.Elapsed(1,102)==0,"sleep, reversed time and normal animation ticks");

var split070=Gem.Read("Item Class: Skill Gems\nRarity: Gem\nBlade of Night\n--------\nLevel: 10\n--------\nRequirements:\nLevel: 33\nDex: 46\nIntelligence: 30")!;
Check(split070.Level==10 && split070.Required("Dex")==46 && split070.Required("Int")==30 && gem050.Required("Dex")==38,"gem requirements in both layouts");
var sheet070=new Profile{Level=40,Set="II"};
var old070=Gear("Boots","Evasion Rating: 50","+10 to Dexterity");
var equip070=new LootReply(plain060.Name,"TAK","Boots değişsin.","Life","Dexterity"){Candidate=1};
LootReply Validate070()=>BatchPrompt.Verify(sheet070,[plain060],equip070);
Check(Validate070().Verdict=="KONTROL","no equipment recommendation without current record");
sheet070.Record("Boots",old070);
sheet070.Track(split070);
Check(Validate070().Reason.Contains("Dexterity"),"critical missing attribute");
sheet070.Totals["Dex"]=55;sheet070.SheetLevel=40;sheet070.SheetAt=DateTimeOffset.Now;sheet070.SheetDerived=false;
Check(Compare.All(sheet070,plain060).Single().Blocked && Validate070().Reason.Contains("Blade of Night"),"skill requirement after removing old bonus");
sheet070.Totals["Dex"]=56;
Check(!Compare.All(sheet070,plain060).Single().Blocked && Validate070()==equip070,"exact gem threshold is sufficient");
sheet070.Sources["Boots"]=AutoGear.Drop;
Check(Validate070().Verdict=="KONTROL","inferred baseline is not confirmed");
var hand070=new LootReply(k.Name,"TAK","Off Hand değişsin.","DPS","Life"){Candidate=1};
sheet070.Record("Off I",better);
Check(BatchPrompt.Verify(sheet070,[k],hand070).Verdict=="KONTROL","inactive hand cannot substitute for active hand");
sheet070.Record("Off II",better);sheet070.Sources.Remove("Boots");
Check(BatchPrompt.Verify(sheet070,[k],hand070)==hand070 && BatchPrompt.Verify(sheet070,[k],hand070 with{Reason="Değiştir"}).Verdict=="KONTROL","active offhand requires unambiguous target");
Check(BatchPrompt.Verify(sheet070,[k],hand070 with{Reason="Off I değişsin."}).Verdict=="KONTROL" &&
      BatchPrompt.Verify(sheet070,[k],hand070 with{Reason="Off II değişsin."}).Verdict=="TAK","Roman numerals distinguish inactive and active hands");
sheet070.Set="I";
Check(BatchPrompt.Verify(sheet070,[k],hand070 with{Reason="Off II değişsin."}).Verdict=="KONTROL","Off II is not Off I");
var keep070=new Store(Path.Combine(path,"rotate070"));
var rotation070=new State();
keep070.Save(rotation070);
Directory.CreateDirectory(keep070.BackupFolder);
var custom070=Path.Combine(keep070.BackupFolder,"profiles-manual.json");
File.WriteAllText(custom070,"preserve");
for(int i=1;i<=9;i++)File.Copy(keep070.FilePath,Path.Combine(keep070.BackupFolder,"profiles-2000-01-0"+i+".json"));
rotation070.Position="Top right";keep070.Save(rotation070);
Check(Directory.GetFiles(keep070.BackupFolder,"profiles-????-??-??.json").Length==7 &&
    !File.Exists(Path.Combine(keep070.BackupFolder,"profiles-2000-01-03.json")) &&
    File.ReadAllText(custom070)=="preserve","seven daily backups, manual files untouched");
var daily070=Directory.GetFiles(keep070.BackupFolder,"profiles-????-??-??.json").Order().Last();
var bytes070=File.ReadAllBytes(daily070);
rotation070.Position="Bottom left";keep070.Save(rotation070);
Check(File.ReadAllBytes(daily070).SequenceEqual(bytes070) && !File.ReadAllBytes(keep070.FilePath+".bak").SequenceEqual(bytes070),"daily snapshot is immutable while previous version rolls forward");
var plan080=new Profile{Level=15,Act="Act 1"};
var grow080=Gear("Boots","Evasion Rating: 34","15% increased Movement Speed");
double BootFit080()=>BuildFit.Rate(plan080,grow080,"Boots").Score;
var base080=BootFit080();
plan080.Act="Act 4";Check(!new BuildIntent(plan080).Early && BootFit080()!=base080,"stage changes stat priorities");
plan080.Focus="Hareket";Check(BootFit080()>base080,"movement preference weights boots");
plan080.Track(new Gem("Blade of Night"));plan080.Track(new Gem("Fast Support",3,true,"56 Dex"));
Check(new BuildIntent(plan080).Chaos>1 && new BuildIntent(plan080).Dex==56,"specialization and support requirement included");
plan080.Ascendancy="Other";Check(new BuildIntent(plan080).Chaos==1.05,"no inherited ascendancy bonus");
plan080.Class="Other";Check(new BuildIntent(plan080).Chaos==1,"class without matching specialization stays neutral");
plan080.Track(new Gem("Lightning Arrow"));plan080.PrimarySkill="Lightning Arrow";
Check(new BuildIntent(plan080).Conflict,"active skill and conflicting goal not silently merged");
var intentStore080=new Store(Path.Combine(path,"preferences080"));
intentStore080.Save(new State{Profiles=[plan080,new Profile()]});
var after080=intentStore080.Load();
Check(after080.Active.SelectedSkill=="Lightning Arrow" && after080.Active.Focus=="Hareket" && after080.Profiles[1].Focus=="Auto","preferences persist separately");
Check((split070 with{Requirements="29 Dex"}).Required("Dex")==29 && split070.Required("Dex")==46,"edited gem uses fresh requirements");
var hist080=new ReviewLog(Path.Combine(path,"memory080"),hero050.MemoryId);
var prior080=new LootReply(soul.Name,"KORU","PRIVATE OLD TEXT","Life","Dexterity"){Candidate=1};
Check(hist080.Record(hero050,[soul],[prior080]),"record scoped comparison");
var related080=ChatDraft.Compose(hero050,k,null,hist080);
Check(related080.Contains("eski öneri") && !related080.Contains("PRIVATE OLD TEXT") && !ChatDraft.Compose(hero050,plain060,null,hist080).Contains("eski öneri"),"only relevant decision label enters prompt");
var priorAct080=hero050.Act;hero050.Act="Act 4";
Check(hist080.Find(hero050,[soul]).Length==0 && !ChatDraft.Compose(hero050,k,null,hist080).Contains("eski öneri"),"Act changes retire context and cache");
hero050.Act=priorAct080;hero050.Focus="Savunma";
Check(hist080.Find(hero050,[soul]).Length==0 && !ChatDraft.Compose(hero050,k,null,hist080).Contains("eski öneri"),"preference changes retire stale advice");
Check(!hist080.Record(other060,[soul],[prior080]) && hist080.Find(other060,[soul]).Length==0,"wrong character cannot save or retrieve decisions");
var goal080=ChatDraft.Compose(plan080,k);
Check(goal080.Contains("Seçili ana skill: Lightning Arrow") && goal080.Contains("Fast Support") && goal080.Contains("Act 4") && goal080.Contains("çelişiyor"),"goal, support, Act and conflict preserved");
Check(dual040.Split(ring.Raw).Length==2,"same item raw text sent only once");
var changed080=new Profile();
changed080.Record("Main I",k);changed080.Record("Main I",soul);
Check(ChatDraft.Compose(changed080,better).Contains("Son kayıt değişimi") && !ChatDraft.Compose(changed080,plain060).Contains("Son kayıt değişimi"),"recent confirmed transitions stay relevant");
changed080.Sources["Main I"]=AutoGear.Drop;
Check(!ChatDraft.Compose(changed080,better).Contains("Son kayıt değişimi"),"inferred swap not promoted to preference");
var fast080=new Profile{Level=27};
var low080=Gear("Boots","Evasion Rating: 33","10% increased Movement Speed");
var high080=Gear("Boots","Evasion Rating: 33","20% increased Movement Speed");
fast080.Record("Boots",low080);
var fit080=Evaluation.Local(fast080,high080)!;
Check(fit080.Confidence=="Kesin" && fit080.Local && fit080.Verdict=="TAK" && fast080.At("Boots")!.Raw==low080.Raw,"isolated Movement Speed gain, inspection never equips");
Check(Evaluation.Local(fast080,low080)?.Verdict=="MATCH" && fast080.Changes.Count==1,"matching item text is not a new equip");
Check(Evaluation.Local(fast080,Gear("Boots","Evasion Rating: 33","20% increased Movement Speed\n+2 to Intelligence"))==null,"tradeoffs stay with Desktop");
Check(Evaluation.Local(fast080,feet060)==null && Evaluation.Local(fast080,soul)==null,"vendor and dual weapons keep complex flow");
Check(Evaluation.Local(fast080,Knife(49,"","Level 35"))?.Verdict=="LEVEL","local level requirement");
fast080.Sources["Boots"]=AutoGear.Drop;
Check(Evaluation.Local(fast080,high080)==null,"inferred slot cannot authorize an upgrade");
fast080.Sources.Clear();
var multi080=Evaluation.Resolve(fast080,[high080,plain060],"@1 TAK // Boots değiştir // Speed // Yok @2 TAK // Boots tak // Life // Yok");
Check(multi080.All(x=>x.Verdict=="KONTROL" && x.Confidence=="Veri eksik"),"contradictory choices for one slot never both green");
Check(Evaluation.Resolve(fast080,[high080],"@1 TAKILI // Takılı // Yok // Yok").Single().Confidence=="Veri eksik","model cannot invent equipped status");
Check(Evaluation.Resolve(fast080,[high080],"@1 TAK // Boots tak // Speed // Yok").Single().Confidence=="Koşullu","model tradeoff is never labelled certain");
Check(Evaluation.Resolve(fast080,[high080],"@1 TAK // Boots tak // ? // Yok").Single().Confidence=="Veri eksik","unverified net gains do not get a positive badge");
var doctor080=new Profile{Level=58,SheetLevel=58,SheetAt=DateTimeOffset.UtcNow,Totals=new(){["Int"]=31,["Fire res"]=18}};
doctor080.Track(new Gem("Quick Support",2,true,"42 Int"));
var analysis080=BuildHealth.Analyze(doctor080);
Check(analysis080.Findings[0].Summary.Contains("Quick Support") && analysis080.Findings[0].Summary.Contains("11 puan") && analysis080.Findings.Any(f=>f.Summary.Contains("Fire Resistance 18%")),"doctor checks support and confirmed resistance together");
Check(analysis080.Targets.Count==10 && !analysis080.Targets.ContainsKey("Off II") && analysis080.Targets["Boots"].Contains("Movement Speed") && analysis080.Targets["Helmet"].Contains("Fire Resistance"),"active and empty slots get specific goals");
doctor080.LastLogLevel=59;
var stale080=BuildHealth.Analyze(doctor080);
Check(stale080.Estimated && !stale080.Findings.Any(x=>x.Summary.Contains("puan eksik")) && stale080.Findings.Any(x=>x.Summary.Contains("Intelligence toplamını")),"stale sheet cannot claim a deficit");
doctor080.Plan=Profile.Plans[1];doctor080.Set="II";
var archer080=BuildHealth.Analyze(doctor080);
Check(archer080.Targets["Off II"].Contains("Quiver") && archer080.Targets["Main II"].Contains("Lightning Damage"),"doctor goals adjust for bow on set II");
doctor080.Record("Boots",Gear("Boots","Evasion Rating: 50","+5 to Dexterity","Magic","Level 8, 25 Dex"));doctor080.Totals["Dex"]=27;doctor080.SheetLevel=59;
Check(BuildHealth.Analyze(doctor080).Findings.Any(f=>f.Summary.Contains("Dexterity") && f.Summary.Contains("3 puan eksik")),"gear cannot rely on its own Dexterity bonus");
var legacyDir080=Path.Combine(path,"oldHistory080");
Directory.CreateDirectory(legacyDir080);
File.WriteAllText(Path.Combine(legacyDir080,$"reviews-{fast080.MemoryId:N}.json"),System.Text.Json.JsonSerializer.Serialize(new[]{
    new{Request=Guid.NewGuid(),Build="v2",Query="q",Count=1,When=DateTimeOffset.Now,Reply=new{Name="Old",Verdict="KORU",Reason="eski",Gains="Yok",Losses="Yok",Candidate=1}}
}));
var legacy080=new ReviewLog(legacyDir080,fast080.MemoryId);
Check(legacy080.Rows.Count==1 && legacy080.Rows[0].Reply.Confidence=="Koşullu" && legacy080.Find(fast080,[high080]).Length==0,"legacy decisions remain visible but never supply verified evidence");
Check(legacy080.Record(fast080,[high080],[fit080]) && new ReviewLog(legacyDir080,fast080.MemoryId).Rows.Select(x=>x.Reply.Name).SequenceEqual([high080.Name,"Old"]),"legacy and local entries survive a new write");
armorP.LastLogLevel=31;
Check(!Compare.All(armorP,coat).Single().Blocked,"stale sheet cannot block a swap based on outdated Resistance");
var req080=new Profile{Level=40,SheetLevel=40,SheetAt=DateTimeOffset.Now,Totals=new(){["Dex"]=36}};
req080.Record("Gloves",Gear("Gloves","Evasion Rating: 26","+10 to Dexterity","Magic","Level 8, 25 Dex"));
req080.Record("Boots",Gear("Boots","Evasion Rating: 33","+5 to Dexterity"));
Check(Compare.All(req080,high080).Single().Blocked && Evaluation.Resolve(req080,[high080],"@1 TAK // Boots tak // Speed // Dexterity").Single().Evidence==Evidence.Missing,"other gear needs enough Dexterity without its own bonus");
var sets080=new Profile{Level=51};
sets080.Record("Main I",k);
Check(Evaluation.Resolve(sets080,[better],"@1 TAK // Main Hand Set II değişsin // Damage // Yok").Single().Evidence==Evidence.Missing,"explicit inactive weapon set not accepted as active");
Check(Evaluation.Resolve(sets080,[bow],"@1 TAK // Main I değişsin // Damage // Yok").Single().Evidence==Evidence.Missing,"mismatched plan does not authorize a weapon switch");
Check(Evaluation.Resolve(fast080,[high080],"@1 KORU // Boots kalsın // ? // Yok").Single().Verdict=="KONTROL","missing information does not authorize a definitive rejection");
Check(new LiveBuild(new Profile{Class="",Ascendancy=""}).Context.Contains("Ascendancy ?") && new LiveBuild(sets080).Context.Contains("Off Hand kaydı yok"),"missing specialization or hand is explicit");

var shop090=new Profile{Level=43,SheetAt=DateTimeOffset.Now,SheetLevel=43,Totals=new(){["Dex"]=50}};
shop090.Record("Gloves",Gear("Gloves","Evasion Rating: 26","+5 to Dexterity"));
shop090.Record("Boots",Gear("Boots","Evasion Rating: 33","+5 to Dexterity"));
shop090.Track(new Gem("Blade of Night",10,false,"41 Dex"));
var gloves090=Gear("Gloves","Evasion Rating: 29","+55 to maximum Life");gloves090.Vendor=true;
var boots090=Gear("Boots","Evasion Rating: 35","20% increased Movement Speed");boots090.Vendor=true;
Item[] basket090=[gloves090,boots090];
string shopping090="@2 Alınabilir // Boots tak // Movement Speed // 5 Dexterity @1 Alınabilir // Gloves tak // Life // 5 Dexterity";
var combined090=Evaluation.Resolve(shop090,basket090,shopping090);
Check(combined090.Length==2 && combined090.All(r=>r.Verdict=="KONTROL" && !r.TopPick && r.Reason.Contains("40 Dexterity") && r.Reason.Contains("Blade of Night")),"combined losses catch skill threshold even if each purchase alone works");
shop090.Totals["Dex"]=51;
var safe090=Evaluation.Resolve(shop090,basket090,shopping090);
Check(safe090[0].TopPick && safe090[0].Candidate==2 && safe090[0].Price=="" && safe090.Count(r=>r.TopPick)==1 && safe090.All(r=>r.Verdict=="VALUE"),"first verified purchase keeps candidate identity, exact threshold and missing price");
shop090.Record("Helmet",Gear("Helmets","Evasion Rating: 12","+5 to Dexterity","Magic","Level 8, 37 Dex"));
Check(Evaluation.Resolve(shop090,basket090,shopping090).All(r=>r.Evidence==Evidence.Missing && r.Reason.Contains("36 Dexterity")),"projected active gear excludes its own bonus");
shop090.Totals["Dex"]=58;
var same090=Parse(shop090.Gear["Boots"]+"\nCost: 410 Gold");same090.Vendor=true;
Check(Evaluation.Resolve(shop090,[same090],"@1 BUY // Boots tak // Life // Yok").Single().Verdict=="PASS","matching priced item cannot be promoted");
Check(VendorOffer.Compose(shop090,[boots090,gloves090,feet060]).Contains("Boots adayları: 1, 3") && shop090.Gear.Count==3,"group slots without changing original indices or gear");
Check(Evaluation.Resolve(shop090,[feet060,boots090],"@1 VALUE // Boots tak // Life // Dexterity @2 VALUE // Boots tak // Speed // Dexterity").All(x=>!x.TopPick && x.Verdict=="KONTROL"),"conflicting vendor choices cannot win the basket");

var game090=new Profile{Level=50};
var run090=new LootSession(game090.MemoryId);
run090.See(low080);run090.See(low080);run090.See(high080);
run090.Complete([low080,high080],[fit080 with{Candidate=2},new(low080.Name,"KORU","keep","Yok","Life"){Candidate=1}]);
Check(run090.Total==2 && run090.Count(Outcome.Upgrade)==1 && run090.Count(Outcome.Rejected)==1 && run090.Swaps==0 && game090.Gear.Count==0,"session tracks candidates by id, duplicate inspection never equips");
game090.Sync("Boots",low080,false);run090.Changed(game090,"Boots",low080,null,true);
game090.Sync("Boots",high080,true);run090.Changed(game090,"Boots",high080,low080.Raw,true);
Check(run090.Swaps==0,"baseline and inferred drop are not confirmed changes");
game090.Sync("Boots",high080,false);run090.Changed(game090,"Boots",high080,high080.Raw,true);
run090.Changed(game090,"Boots",high080,high080.Raw,true);
Check(run090.Swaps==1 && run090.Count(Outcome.Upgrade)==1,"confirmed inferred upgrade counted just once");
var undo090=game090.Undo[0];game090.Revert();run090.Undone(undo090);
Check(run090.Swaps==0 && game090.Sources["Boots"]==AutoGear.Drop,"reverting confirmation restores estimate and counts");
Check(!game090.Sync("Gloves",gloves090,false) && !game090.Sync("Main II",soul,false),"vendor and inactive set excluded from gear");
game090.Sync("Main I",soul,false);game090.Set="II";
Check(!game090.Revert() && game090.Gear["Main I"]==soul.Raw,"inactive set cannot consume an undo record");
run090.See(gloves090);run090.Decide(gloves090,"KONTROL");run090.See(boots090);
Check(run090.Count(Outcome.Conditional)==1 && run090.Count(Outcome.Pending)==1 && run090.Latest.Count()==4,"pending kept separate from conditional");
var opt090=new Store(Path.Combine(path,"prefs090"));
opt090.Save(new State{PanelScale=115,TrackSession=false,QuickChecks=false});
var state090=opt090.Load();
Check(state090.PanelScale==115 && !state090.TrackSession && !state090.QuickChecks && opt090.Integrity()=="Doğrulandı","optional features and panel size persist independently");
File.AppendAllText(opt090.FilePath," ");
Check(opt090.Integrity().StartsWith("Dosya değişti") && File.ReadAllText(opt090.FilePath).EndsWith(" "),"diagnostics detects external changes without writing");

var queued090=new SmartQueue();queued090.Add(high080,0,true);
var check090=Compare.All(game090,high080).Single();
Check(check090.Verdict=="CHECK" && queued090.RemoveWorn(game090)==0,"inferred gear neither confirms nor consumes a queued candidate");
Check(SmartLoot.Decide(game090,[check090]).Action=="REVIEW","classic advice cannot call an inferred copy worn");
check090.Current!.Stats["Life"]=9999;
Check(game090.At("Boots")!["Life"]!=9999,"analysis result cannot mutate a cached slot");
game090.Sync("Boots",high080,false);
Check(queued090.RemoveWorn(game090)==1 && Compare.All(game090,high080).Single().Verdict=="WORN","slot copy resolves the pending item");

var lang100=new State();
var tr100=CultureInfo.GetCultureInfo("tr-TR");
var system100=CultureInfo.CurrentUICulture;CultureInfo.CurrentUICulture=tr100;
Check(State.Fresh() is {UiLanguage:"en",ReplyLanguage:"en",ProviderId:"google"} && new State().ProviderId=="openai" && new Store(Path.Combine(path,"fresh100")).Load().UiLanguage=="en","a new player starts in English, also on Turkish Windows");
CultureInfo.CurrentUICulture=system100;
var old100=new Store(Path.Combine(path,"language100"));
Directory.CreateDirectory(Path.GetDirectoryName(old100.FilePath)!);
File.WriteAllText(old100.FilePath,"""{"Profiles":[{"Name":"Hero","Gear":{}}]}""");
Check(old100.Load().UiLanguage=="tr" && old100.Load().ReplyLanguage=="tr","legacy profile remains Turkish");
var key100=ReviewLog.BuildKey(game090);
var compare100=Compare.All(game090,low080).Single();
var raw100=ChatDraft.Compose(game090,low080);
lang100.UiLanguage="en";Words.Apply(lang100);
Check(ChatDraft.Compose(game090,low080)==raw100 && Words.Settings=="Settings","English UI does not affect Turkish prompt");
lang100.ReplyLanguage="en";Words.Apply(lang100);
var draft100=ChatDraft.Compose(game090,low080);
Check(draft100.StartsWith("PoE 2. [EN]") && draft100.Contains("Goal:") && DesktopAsk.Request(draft100,"EL0123456789").Contains("Reply in English") && !draft100.Contains("Türkçe"),"independent English prompt and response grammar");
var v100=VendorOffer.Compose(shop090,basket090);
Check(v100.Contains("Vendor Mode [EN]") && v100.Contains("Vendor @") && DesktopAsk.Request(v100,"EL0123456789").Contains("@1 Buy"),"English vendor grammar");
foreach(var culture100 in new[]{tr100,CultureInfo.GetCultureInfo("en-US")}){
    CultureInfo.CurrentCulture=culture100;
    var other100=Compare.All(game090,Reader.Parse(low080.Raw)).Single();
    Check(other100.Verdict==compare100.Verdict && other100.Fit==compare100.Fit && other100.Changes.SequenceEqual(compare100.Changes) && ReviewLog.BuildKey(game090)==key100,"locale invariant decision and key "+culture100.Name);
    Check(Reader.Parse(palm.Raw)["Mana leech %"]==5.48 && VendorOffer.Price("Cost: 1,250 Gold")=="1.250 Gold","invariant decimal and gold parsing "+culture100.Name);
}
CultureInfo.CurrentCulture=tr100;
Check(BatchPrompt.Parse([low080],"@1 Keep current // keep Boots // None // 12 Life").Single().Verdict=="KORU","English model label maps to canonical verdict");
lang100.UiLanguage="tr";Words.Apply(lang100);
Check(ChatDraft.Compose(game090,low080)==draft100 && Words.Settings=="Ayarlar","Turkish UI and English prompt independent");
old100.Save(lang100);
Check(old100.Load().ReplyLanguage=="en" && old100.Load().UiLanguage=="tr","both language preferences persist");
Words.Apply(new State());

var sleep100=new SmartQueue();sleep100.Add(soul,0,false);var first100=sleep100.Take(1,false);sleep100.Add(low080,2,false);
sleep100.PauseAfterSleep(true);
Check(sleep100.Paused && sleep100.Waiting.Single()==low080 && !sleep100.Finish(first100,true,true),"sleep drops uncertain submission and keeps unsent work paused");
sleep100.Flush();sleep100.Take(3,false);sleep100.PauseAfterSleep(false);
Check(sleep100.Paused && sleep100.Waiting.Single()==low080,"sleep preserves unattempted group without resending");

var journal100=Path.Combine(path,"journal100");Directory.CreateDirectory(journal100);
var logPath100=Path.Combine(journal100,$"reviews-{fast080.MemoryId:N}.json");
var active100=new ReviewLog(journal100,fast080.MemoryId);
File.WriteAllText(logPath100,"[null]");
Check(!new ReviewLog(journal100,fast080.MemoryId).Available && !active100.Record(fast080,[high080],[fit080]) && File.ReadAllText(logPath100)=="[null]","corrupt and concurrently changed history preserved");
var orphan100=Path.Combine(path,"orphan100");Directory.CreateDirectory(orphan100);
File.WriteAllText(Path.Combine(orphan100,"profiles.json.abc.tmp"),"{}");
var again100=new Store(orphan100);again100.Load();
Check(again100.IsFresh && File.ReadAllText(Path.Combine(orphan100,"profiles.json.abc.tmp"))=="{}","an unreadable first save starts over and is left alone");
foreach(var (w,h) in new[]{(1920,1080),(2560,1440),(3840,2160)})
foreach(var scale in new[]{96,120,144,192})
foreach(var bar in new[]{0,2,48}){
    var primary100=new System.Drawing.Rectangle(0,0,w,h-bar);
    var screen100=new System.Drawing.Rectangle(-w,30,w,h-bar);
    var size100=new System.Drawing.Size(382*scale/96,272*scale/96);
    var point100=OverlayLayout.SavePoint(screen100,size100,new(700,4000));
    var pos100=OverlayLayout.RestorePoint(OverlayLayout.Area(primary100,null,false),size100,point100.X,point100.Y);
    Check(primary100.Contains(new System.Drawing.Rectangle(pos100,size100)) && OverlayLayout.Area(primary100,screen100,false)==screen100,"monitor fallback "+w+"/"+scale+"/"+bar);
}

var bilingual100=new ReviewLog(Path.Combine(path,"bilingual100"),fast080.MemoryId);
Check(bilingual100.Record(fast080,[high080],[fit080 with{Local=false,ResponseLanguage=null,Reason="eski"}]) &&
    bilingual100.Record(fast080,[high080],[fit080 with{Local=false,ResponseLanguage="en",Reason="new"}]) &&
    bilingual100.Find(fast080,[high080],"tr").Single().Reason=="eski" && bilingual100.Find(fast080,[high080],"en").Single().Reason=="new",
    "preserve both languages in the same decision cache and treat legacy advice as Turkish");

Check(active100.Find(fast080,[high080]).Length==0,"a failed external history write cannot seed a cache hit");
var checkText100=typeof(Words).GetProperties().Where(p=>p.PropertyType==typeof(string)).ToArray();
foreach(var locale in new[]{"tr","en"}){
    Words.Apply(new State{UiLanguage=locale,ReplyLanguage=locale});
    var blanks=checkText100.Where(p=>string.IsNullOrWhiteSpace((string?)p.GetValue(null))).Select(p=>p.Name).ToArray();
    Check(blanks.Length==0 && Words.Nav.Length==11,"nonempty UI resources "+locale+" "+checkText100.Length+" "+string.Join(",",blanks));
}
Words.Apply(new State());

UniversalTests.Run(Check);
DecisionTests.Run(Check);
DecisionGuardTests.Run(Check);
ResilienceTests.Run(Check);
CorpusTests.Run(Check);
if(args.Length==1 && args[0]=="--rules"){RuleTests.Report();return;}
PoolTests.Run(Check);UniqueTests.Run(Check);RuleTests.Run(Check);FitTests.Run(Check);IntegrityTests.Run(Check);
CastingTests.Run(Check);
BuildIntelligenceTests.Run(Check);
GuideTests.Run(Check);
UpdateTests.Run(Check);
ToolTests.Run(Check);AuditTests.Run(Check);StartTests.Run(Check);

// 1.7.9: Objective item delta summary & swap-back anti-bias regression
{
    var p179 = new Profile { Name = "SwapTest", Class = "Monk", Ascendancy = "Acolyte of Chayula", Level = 53, Plan = "Chaos dagger" };
    var strongGloves = Reader.Parse(
        "Item Class: Gloves\nRarity: Rare\nBlight Grip\nIntricate Gloves\n--------\nEvasion Rating: 131\n--------\nRequires: Level 48\n--------\nItem Level: 52\n--------\nAdds 7 to 12 Cold Damage to Attacks\n22% increased Critical Hit Chance\n+18% to Fire Resistance");
    var weakUnique = Reader.Parse(
        "Item Class: Gloves\nRarity: Unique\nLochtonial Caress\nTempered Mitts\n--------\nArmour: 69\n--------\nRequires: Level 16, 22 Str\n--------\nItem Level: 25\n--------\n12% increased Skill Speed\n+20 to Armour\n+44 to maximum Life\n15% reduced maximum Mana");
    p179.Record("Gloves", strongGloves);
    p179.Record("Gloves", weakUnique);
    string draft = ChatDraft.Compose(p179, strongGloves);
    Check(draft.Contains("Added Cold Damage +9,5") || draft.Contains("Added Cold Damage +9.5"),
        "ChatDraft includes offensive flat added damage delta on armour/gloves");
    Check(draft.Contains("Critical Hit Chance % +22") && draft.Contains("Evasion +131") && draft.Contains("Armour -69"),
        "ChatDraft includes crit and defense deltas when comparing gloves");
    Check(!draft.Contains("Son kayıt değişimi"),
        "ContextEngine omits LastChangeTo when re-evaluating the recently unequipped item");
    Check(Prompts.Boundary.Contains("Unique") && Prompts.Boundary.Contains("ek düz hasar"),
        "Prompts.Boundary requires objective full-mod evaluation without Unique/equipped bias");
}
