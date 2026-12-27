using Lens;

// 1.8.2. An unreadable record must not lock a profile, and a unique must not erase unrelated totals.
static class ResilienceTests {
    static Item Gear(string kind,string name,string mods,string rarity="Rare")=>Reader.Parse(
        $"Item Class: {kind}\nRarity: {rarity}\n{name}\nTest Base\n--------\nItem Level: 60\n--------\n{mods}");
    static void Sheet(Profile p){
        p.Totals=new(){["Str"]=100,["Dex"]=90,["Int"]=80,["Fire res"]=100,["Cold res"]=90,["Lightning res"]=85,["Chaos res"]=30,["Life"]=2000};
        p.SheetAt=DateTimeOffset.UtcNow;p.SheetLevel=p.EffectiveLevel;p.SheetDerived=false;
    }
    // The very first save was interrupted. Nothing older exists, so the player must neither be locked out nor lose a finished record.
    static void FirstSave(Action<bool,string> check){
        string root=Path.Combine(Path.GetTempPath(),"affixary-first-"+Guid.NewGuid().ToString("N"));
        string Dir(string name)=>Directory.CreateDirectory(Path.Combine(root,name)).FullName;
        string Temp(string dir)=>Path.Combine(dir,"profiles.json."+Guid.NewGuid().ToString("N")+".tmp");
        State? Open(Store store){try{return store.Load();}catch(InvalidDataException e){last=e.Message;return null;}}
        try{
            var state=State.Fresh();state.Active.Name="Interrupted Hero";
            string source=Dir("source");new Store(source).Save(state);byte[] whole=File.ReadAllBytes(Path.Combine(source,"profiles.json"));
            string dir=Dir("whole");File.WriteAllBytes(Temp(dir),whole);
            var store=new Store(dir);var found=Open(store);
            check(found?.Active.Name=="Interrupted Hero" && !store.IsFresh && File.ReadAllBytes(store.FilePath).AsSpan().SequenceEqual(whole),"a finished first save is picked up after an interruption");
            if(found!=null){found.Active.Level=12;store.Save(found);check(new Store(dir).Load().Active.Level==12,"and is saved like any other record");}
            dir=Dir("torn");string torn=Temp(dir);File.WriteAllBytes(torn,whole[..(whole.Length/2)]);File.WriteAllBytes(Temp(dir),[]);
            store=new(dir);found=Open(store);
            check(found!=null && store.IsFresh && File.ReadAllBytes(torn).Length==whole.Length/2,"a torn first save starts over and deletes nothing");
            if(found!=null){store.Save(found);check(new Store(dir).Load().Profiles.Count==1,"the new record opens again");}
            dir=Dir("both");string good=Temp(dir),bad=Temp(dir);File.WriteAllBytes(good,whole);File.WriteAllBytes(bad,whole[..40]);File.SetLastWriteTimeUtc(good,DateTime.UtcNow.AddMinutes(-3));
            check(Open(new(dir))?.Active.Name=="Interrupted Hero","a torn file does not hide a finished one");
            dir=Dir("backup");File.WriteAllBytes(Temp(dir),whole);File.WriteAllBytes(Path.Combine(dir,"profiles.json.bak"),whole);
            check(Open(new(dir))==null && last==Words.ProfileMissingBackupsInData && !File.Exists(Path.Combine(dir,"profiles.json")),"a lost record with a backup is still never replaced by itself");
            dir=Dir("history");File.WriteAllText(Path.Combine(dir,"reviews-1.json"),"[]");
            check(Open(new(dir))==null && last==Words.ProfileMissing,"without a backup none is promised");
        }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    static string last="";
    public static void Run(Action<bool,string> check){
        FirstSave(check);
        // Totals.
        Dictionary<string,int> After(string oldMods,string newMods,string rarity="Unique",string oldRarity="Rare"){
            var p=new Profile{Level=60};p.Record("Belt",Gear("Belts","Old Cord",oldMods,oldRarity));Sheet(p);
            p.Record("Belt",Gear("Belts","New Cord",newMods,rarity),true);
            check(p.Estimated,"swapped totals are marked estimated");
            return p.Totals;
        }
        var t=After("+20% to Fire Resistance\n+10 to Strength","+30% to Cold Resistance\n+50 to maximum Life");
        check(t["Fire res"]==80 && t["Cold res"]==120 && t["Str"]==90 && t["Dex"]==90 && !t.ContainsKey("Life"),"fully readable unique carries additive totals");
        t=After("+20% to Fire Resistance","Your hits cannot be evaded\n+5% to Fire Resistance");
        check(t["Fire res"]==85 && t.Count==7,"unrelated unread line keeps Attribute and Resistance totals");
        t=After("+5 to Strength","Chaos Resistance is Zero");
        check(!t.ContainsKey("Chaos res") && t["Fire res"]==100 && t["Str"]==95,"unread Chaos Resistance line clears only that total");
        t=After("+5 to Strength","20% increased Attributes");
        check(!Item.Attr.Any(t.ContainsKey) && Item.Res.All(t.ContainsKey),"unread Attribute line keeps Resistance");
        t=After("All Resistances are lowered","+5 to Strength","Rare","Unique");
        check(!Item.Res.Any(t.ContainsKey) && t["Str"]==105,"removing an unread effect is as uncertain as adding it");
        t=After("+5 to Strength","50% increased bonuses gained from Equipped Rings");
        check(t.Count==0,"an effect on other gear clears every total");
        t=After("+5 to Strength","Reflects opposite Ring");
        check(t.Count==0,"copying another item clears every total");
        t=After("+5 to Strength","+2% to Maximum Fire Resistance\n1% increased Damage per 10 Strength\n25% reduced Attribute Requirements");
        check(t["Fire res"]==100 && t["Str"]==95 && t.Count==7,"cap, scaling and requirement lines do not change totals");
        t=After("+5 to Strength","Unidentified");
        check(t.Count==0,"unidentified item still clears totals");

        // Quarantine.
        var dir=Path.Combine(Path.GetTempPath(),"affixary-held-"+Guid.NewGuid().ToString("N"));
        try{
            var store=new Store(dir);store.Load();
            var state=new State();var p=state.Active;p.Name="First";p.Level=60;
            var boots=Gear("Boots","Old Step","+10 to maximum Life");
            var belt=Gear("Belts","Old Cord","+10 to maximum Life");
            p.Record("Belt",belt);p.Sync("Boots",boots,false);Sheet(p);
            state.Profiles.Add(new(){Name="Second",Level=20});
            store.Save(state);
            string good=File.ReadAllText(store.FilePath);
            // The record is valid JSON, but this parser refuses its item level.
            string bad=good.Replace("Old Step\\nTest Base\\n--------\\nItem Level: 60","Old Step\\nTest Base\\n--------\\nItem Level: 101");
            check(bad!=good,"fixture altered one record");
            File.WriteAllText(store.FilePath,bad);
            var again=new Store(dir);
            check(again.Integrity()==Words.Verified,"integrity check accepts a recoverable profile");
            var loaded=again.Load();var q=loaded.Active;
            check(loaded.Profiles.Count==2 && q.At("Belt")?.Name=="Old Cord" && q.Totals["Fire res"]==100 && !q.Gear.ContainsKey("Boots"),"one unreadable item leaves characters, gear and totals usable");
            check(q.Held.Single() is {Slot:"Boots",Name:"Old Step",Source:AutoGear.Copy,Seen:not null} h && h.Raw.Contains("Item Level: 101") && !q.Sources.ContainsKey("Boots"),"raw text and origin are held");
            check(File.ReadAllText(again.FilePath)==bad && loaded.RequiresSave,"loading alone does not rewrite the file");
            check(BuildHealth.Analyze(q).Findings.Any(f=>f.Slot=="Boots" && f.Summary.Contains("Old Step")),"player is told which record needs a new copy");
            again.Save(loaded);
            var copies=Directory.GetFiles(again.BackupFolder,"profiles-unreadable-*.json");
            check(copies.Length==1 && File.ReadAllText(copies[0])==bad,"original file is copied before the first write");
            again.Save(loaded);
            check(Directory.GetFiles(again.BackupFolder,"profiles-unreadable-*.json").Length==1 && new Store(dir).Load() is {RequiresSave:false} kept && kept.Active.Held.Count==1,"held record survives restarts without more copies");
            // A later parser that understands the text gets the slot back.
            File.WriteAllText(again.FilePath,File.ReadAllText(again.FilePath).Replace("Item Level: 101","Item Level: 60"));
            var healed=new Store(dir).Load().Active;
            check(healed.Held.Count==0 && healed.At("Boots")?.Name=="Old Step" && healed.Sources["Boots"]==AutoGear.Copy && healed.SeenAt.ContainsKey("Boots"),"record returns once it can be read");
            // Copying the item again.
            check(q.Sync("Boots",boots,false) && q.Held.Count==0 && q.Totals["Fire res"]==100 && !q.Estimated,"copying the same item again keeps confirmed totals");
            check(q.Revert() && q.Held.Single().Name=="Old Step" && !q.Gear.ContainsKey("Boots"),"undo restores the held record");
            q.Record("Boots",Gear("Boots","Other Step","+10 to maximum Life"));
            check(q.Held.Count==0 && q.Totals.Count==0 && q.Estimated,"a different item in a held slot is not assumed equal");
            // Undo behind an unreadable step.
            var u=new Profile{Name="Undo",Level=60};
            foreach(var name in new[]{"One","Two","Three","Four"})u.Sync("Belt",Gear("Belts",name+" Cord","+10 to maximum Life"),false);
            var dir2=Path.Combine(dir,"undo");var s2=new Store(dir2);s2.Load();
            s2.Save(new State{Profiles=[u]});
            File.WriteAllText(s2.FilePath,File.ReadAllText(s2.FilePath).Replace("Two Cord\\nTest Base\\n--------\\nItem Level: 60","Two Cord\\nTest Base\\n--------\\nItem Level: 101"));
            var cut=new Store(dir2).Load().Active;
            check(cut.At("Belt")!.Name=="Four Cord" && cut.Undo.Count==1 && cut.Undo[0].Before!.Contains("Three Cord"),"undo keeps every step before the unreadable one");
            // Null values and records from releases without the field.
            File.WriteAllText(s2.FilePath,System.Text.RegularExpressions.Regex.Replace(good,@",\s*""Held"": (null|\[\])",""));
            check(!File.ReadAllText(s2.FilePath).Contains("\"Held\"") && new Store(dir2).Load().Active is {Held.Count:0} plain && plain.Gear.Count==2,"older profile without held records loads unchanged");
            var strict=new Store(dir2);var edited=strict.Load();edited.Active.Gear["Gloves"]="broken";
            try{strict.Save(edited);check(false,"unreadable gear written");}
            catch(FormatException){check(true,"the app still refuses to write unreadable gear");}
        }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        // 1.11.0. A crash between writing and renaming the history must not turn it off for good.
        string logs=Path.Combine(Path.GetTempPath(),"affixary-log-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logs);
        try{
            var id=Guid.NewGuid();string main=Path.Combine(logs,$"reviews-{id:N}.json"),left=main+".tmp";
            File.WriteAllText(left,"[{\"half");
            check(new ReviewLog(logs,id).Available && !File.Exists(left) && !File.Exists(main) && File.Exists(main+".unfinished"),"half written history is set aside and history stays on");
            File.WriteAllText(left,"[]");
            check(new ReviewLog(logs,id).Available && !File.Exists(left) && File.ReadAllText(main)=="[]","a complete leftover becomes the history when none was finished");
            File.WriteAllText(main,"[ ]");File.WriteAllText(left,"[]");
            check(new ReviewLog(logs,id).Available && !File.Exists(left) && File.ReadAllText(main)=="[ ]","a finished history is never replaced by a leftover");
        }finally{Directory.Delete(logs,true);}
        check(!new State().CompactView && System.Text.Json.JsonSerializer.Deserialize<State>("{}")!.CompactView==false,"compact view is off for new and older records");
    }
}
