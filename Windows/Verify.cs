#if VERIFY_UI
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;
namespace Lens;
internal static class Verify
{
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int process);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")]static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out uint key,out byte opacity,out uint flags);
    static byte OpacityOf(Form form)=>GetLayeredWindowAttributes(form.Handle,out _,out byte alpha,out _)?alpha:throw new Exception("Missing layered window");
    static void Flows(string part,string folder,Action<bool,string> check,Action<Popup,string> snapshot){
        if(part is "" or "api")VerifyUniversal.Run(folder,check);
        if(part is "" or "decision")foreach(string lang in new[]{"tr","en"})VerifyUniversal.Decision(folder,check,snapshot,lang);
        if(part is "" or "workflow")VerifyWorkflow.Run(folder,check);
        if(part is "" or "polish")VerifyPolish.Run(folder,check);
        if(part is "" or "tools")VerifyTools.Run(folder,check);
        if(part is "" or "audit")VerifyAudit.Run(folder,check);
    }
    // LENS_PART splits the long run: "api", "decision", "workflow", "polish", "tools" and "audit" play the request flows, "views" is everything else. Empty runs both.
    sealed class Handless : IMessageFilter { public bool PreFilterMessage(ref Message m) => m.Msg is 0x0200 or 0x00A0 or 0x02A0 or 0x02A1 or 0x02A2 or 0x02A3; }
    internal static void PreviewLoot(string folder){
        // The pointer of whoever sits at this computer may rest over a window that is being checked. It touches nothing.
        Application.AddMessageFilter(new Handless());
        Directory.CreateDirectory(folder);
        string part=Environment.GetEnvironmentVariable("LENS_PART")??"";
        var failed=new List<string>();
        try{
            var state=new State();
            state.Active.Name="Aangully";state.Active.Level=38;
            using var preview=new Session(new Store(folder),state,()=>"");
            preview.Capture.PreviewListening();
            using var home=new Home(preview,0);
            home.Preview(Path.Combine(folder,"empty.png"),1010,707,0,0);
            home.Preview(Path.Combine(folder,"settings.png"),1010,720,4,0);
            home.Preview(Path.Combine(folder,"settings-ai-manual.png"),1010,720,4,1);
            home.Preview(Path.Combine(folder,"settings-overlay.png"),1010,780,4,2);
            home.Preview(Path.Combine(folder,"settings-game.png"),1010,780,4,3);
            home.Preview(Path.Combine(folder,"settings-shortcuts.png"),1010,720,4,4);
            home.Preview(Path.Combine(folder,"settings-system.png"),1010,720,4,5);
            home.Preview(Path.Combine(folder,"settingsSmall.png"),860,620,4,2);
            state.PanelScale=130;
            home.Preview(Path.Combine(folder,"settings130.png"),860,620,4,2);
            state.PanelScale=100;
            var checks=Path.Combine(folder,"checks.txt");
            File.WriteAllText(checks,"");
            void Check(bool ok,string label){
                if(!ok)failed.Add(label);
                File.AppendAllText(checks,(ok?"PASS ":"FAIL ")+label+Environment.NewLine);
            }
            if(part is not ("" or "views")){Flows(part,folder,Check,Snapshot);if(failed.Count>0)throw new Exception(string.Join(Environment.NewLine,failed));return;}
            using (var confirmation = OdakDialog.Create(120, Words.RemoveGuideConfirm, Words.TargetBuildHeading,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2))
            {
                Check(confirmation.CancelButton==confirmation.AcceptButton && confirmation.ActiveControl==(Control)confirmation.CancelButton!,
                    "sensitive confirmation defaults to cancel");
                VerifyWorkflow.SnapshotSheet(confirmation,Path.Combine(folder,"confirmation.png"));
            }
            using (var hiddenPanel = new Popup(preview, null, "", Session.DemoCards()){Demo=true,TestOffscreen=true})
            {
                var displays = Screen.AllScreens;
                foreach (var screen in displays)
                {
                    var work = screen.WorkingArea;
                    hiddenPanel.Bounds = new Rectangle(work.Left + 32,work.Top + 32,320,180);
                    var handle = hiddenPanel.Handle;
                    int dpi = (int)GetDpiForWindow(handle);
                    using var card = Popup.Preview(preview,dpi);
                    var point = OverlayLayout.Locate(work,work.Location,card.Size,18,"Bottom right");
                    hiddenPanel.Bounds = new Rectangle(point,card.Size);
                    Check(dpi>0 && !hiddenPanel.NativeVisible && work.Contains(hiddenPanel.Bounds) &&
                        Screen.FromHandle(handle).DeviceName == screen.DeviceName,
                        $"hidden popup on display {Array.IndexOf(displays,screen)+1}, {work.Width}x{work.Height}, {dpi} DPI, {card.Width}x{card.Height}");
                }
            }
            using (var focus = new Session(new Store(Path.Combine(folder,"focus")),new State {ShowOverlay=false},()=>""))
            using (var review = new Home(focus,0))
            {
                focus.Capture.PreviewListening();focus.P.Name="Aangully";focus.P.Level=48;
                focus.P.Record("Boots",Reader.Parse("Item Class: Boots\nRarity: Rare\nDragon Stride\nLeather Boots\n--------\nItem Level: 30\n--------\n+12 to maximum Life"));
                var normal = new LootReply("Storm Trail","TAK","Dragon Stride yerine Storm Trail takmalısın. Movement Speed ve Cold Resistance artıyor; 12 Life kaybı bu değişime değer.",
                    "15% Movement Speed, 22 puan Cold Resistance","12 Life"){Slot="Boots",Candidate=1};
                focus.PublishReplies([normal]);focus.AskStatus=Words.Completed;
                var sellClean = normal with { Verdict = "SAT", Conditions = "Build ile uyumsuz olduğu için satılabilir.", Reason = "Gloves · Horror Cowl 98 Life ve Fire Resistance veriyor; Ghoul Corona zayıf kalıyor." };
                Check(Odak.Action(normal) == normal.ActionHeadline && Odak.Signal(normal) == Theme.Good &&
                      Odak.Action(sellClean) == "Sat" && Odak.Signal(sellClean) == Theme.Bad &&
                      Odak.Condition(sellClean) == "" &&
                      Odak.CleanReason(sellClean.Reason, "Gloves", true) == "Horror Cowl 98 Life ve Fire Resistance veriyor; Ghoul Corona zayıf kalıyor." &&
                      Odak.Summary(sellClean, Obsidian.FromReply(sellClean, 3, true)) == sellClean.Reason &&
                      Odak.Action(normal with {Verdict="TEMP",Price=""}) == Words.PriceCheck &&
                      Odak.Action(normal with {Evidence=Evidence.Missing}) == Words.CheckMissing &&
                      Odak.Signal(normal with {Evidence=Evidence.Missing}) == Theme.Warn &&
                      Odak.Action(normal with {Verdict="BUY",Price="1 Gold"}) == (normal with {Verdict="BUY",Price="1 Gold"}).ActionHeadline &&
                      Odak.Action(normal with {Conditions="Level 52"}) == Words.ConditionalEquip &&
                      Odak.Signal(normal with {Conditions="Level 52"}) == Theme.Warn &&
                      Odak.Action(normal with {Verdict="BUY",Price="1 Gold",Conditions="Level 52"}) == Words.ConditionalBuy &&
                      normal.Verdict == "TAK" && normal.Evidence == Evidence.Conditional, "direct verdicts and conditional/price guards are presentation only");
                focus.PublishReplies([normal with {Name="Storm Trail of the Everlasting Winter Beyond the Silent Citadel",Conditions="Requires 98 Dexterity and Level 52."}]);
                review.PageCheck=(page,height)=>Check(new[]{Words.MoreActions}.All(name=>
                    page.Controls.OfType<ActionButton>().Single(b=>b.AccessibleName==name).Bottom+page.Top<=height),"long item keeps its actions visible in the smallest window");
                review.Preview(Path.Combine(folder,"long.png"),800,520,0,0);
                using(var failure=new Popup(focus,null,""){TestOffscreen=true,Notice=new GearNotice("Boots","Storm Trail",null,"Aangully","Kayıt başarısız","Kaydı doğrula ve yeniden dene.",true,false,false)}){
                    failure.Display(); Snapshot(failure,"record-error");failure.Close();
                }
                focus.PublishReplies([normal]);focus.AskStatus=Words.Completed;
                review.Preview(Path.Combine(folder,"focus-home.png"),928,624,0,0);
                using(var semOverlay=new Popup(focus,null,"GPT  /  ",[normal]){TestOffscreen=true,Demo=true}){
                    semOverlay.Display();Snapshot(semOverlay,"focus-compact");semOverlay.ToggleDetails();
                    using var shot=new Bitmap(semOverlay.Width,semOverlay.Height);
                    semOverlay.DrawToBitmap(shot,semOverlay.ClientRectangle);
                    var bar=semOverlay.Dismiss!;
                    bar.DrawToBitmap(shot,new Rectangle(bar.Left-semOverlay.Left,bar.Top-semOverlay.Top,bar.Width,bar.Height));
                    shot.Save(Path.Combine(folder,"focus-semantic-overlay.png"),ImageFormat.Png);
                    semOverlay.Close();
                }
                string longText="Dragon Stride yerine Storm Trail takarsan Movement Speed ve Cold Resistance artar. Bu değişimle 12 Life kaybedersin fakat Fire Resistance sabit kalır ve Blade of Night için gereken Dexterity değerini korursun.";
                Check(Odak.CleanReason(longText,"Boots",true)==longText && LensCue.For(normal with {Verdict="KORU"},null,"").Id==3 &&
                    LensCue.For(normal with {Verdict="KONTROL"},null,"").Text=="Takma" && LensCue.For(normal with {Verdict="KONTROL",NeedsGear=true},null,"").Id==23 && LensCue.For(normal,null,"").Id==1,"Lens safety and unabridged compact reason");
                foreach(var v in new[]{"TAK","KORU","KONTROL","SAT","SAKLA","BUY","PASS","TEMP","VALUE"}){
                    var testCard=normal with { Verdict=v,Reason=v=="TAK"?longText:v=="KONTROL"?"Takılı Boots bilgisini kopyala.":v=="SAT"?"Storm Trail ile 12 Life kaybedersin. Dragon Stride bu build için daha iyi.":"Storm Trail için örnek karşılaştırma.",Price=v is "BUY" or "TEMP" or "PASS"?"400 Gold":null, Conditions=v=="SAKLA"?"4 Dexterity kazan.":"" };
                    if(v is "SAT" or "KONTROL" or "KORU" or "PASS")testCard=new LootReply("Storm Trail",v,testCard.Reason,"-","12 Life"){Slot="Boots",Price=testCard.Price};
                    using var lensPopup=new Popup(focus,null,"GPT  /  ",[testCard]){TestOffscreen=true,Demo=true};
                    lensPopup.Display();Snapshot(lensPopup,"lens-"+v);lensPopup.Close();
                }
                var cues=new[]{"TAK","SAT","KORU","SAKLA","ATLA","BUY","TEMP","PASS","VALUE","MATCH","LEVEL","IDENTIFY","KONTROL"};
                foreach(var code in cues){
                    var example=normal with {Verdict=code,Price="280 Gold"};
                    var mapped=LensCue.For(example,null,"");
                    Check(mapped.Ink!=Theme.Warn && mapped.Id>0 && mapped.Text.Length>0,"Lens mapping "+code);
                }
                foreach(int side in new[]{16,32}){
                    // The white mark needs its own dark tile, and must fill it, or the icon is lost on a light taskbar or folder.
                    using var stream=typeof(Session).Assembly.GetManifestResourceStream("Affixary.lens.ico")!;
                    using var icon=new Icon(stream,side,side); using var art=icon.ToBitmap();
                    var pixels=Enumerable.Range(0,side*side).Select(i=>art.GetPixel(i%side,i/side)).ToArray();
                    int wide=Enumerable.Range(0,side).Count(x=>Enumerable.Range(0,side).Any(y=>art.GetPixel(x,y).GetBrightness()>.6f));
                    Check(art.Width==side && pixels.Count(c=>c.A>240 && c.GetBrightness()<.3f)>side*side*.35 && wide>=side*.68 &&
                        art.GetPixel(side/2,side*15/32).GetBrightness()<.45f,"Icon tile, size and open A at "+side);
                }
                Check(LensCue.For(normal with {Verdict="SAT"},Reader.Parse("Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nItem Level: 30"),"").Id==7,"Rare disposal is Disenchant");
                Check(LensCue.For(normal with {Verdict="SAT"},Reader.Parse("Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nQuality: +12%\n--------\nItem Level: 30"),"").Id==6,"Quality disposal is Salvage");
                var rareTest=Reader.Parse("Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nItem Level: 30");
                var recordFolder=Path.Combine(folder,"sale-history");
                Directory.CreateDirectory(recordFolder);
                var saleLog=new ReviewLog(recordFolder,focus.P.MemoryId);
                Check(saleLog.Record(focus.P,[rareTest],[normal with {Verdict="SAT"}]) &&
                      LensCue.For(new ReviewLog(recordFolder,focus.P.MemoryId).Rows.Single().Reply with {Archive="history"},null,"").Id==7,
                      "history preserves Disenchant after restart");
                var probe = new State().Active;
                probe.Level = 48;
                var worn = Reader.Parse("Item Class: Boots\nRarity: Rare\nDragon Stride\nLeather Boots\n--------\nItem Level: 30\n--------\n+6 to Dexterity");
                var next = Reader.Parse("Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nRequires: 68 Dexterity\n--------\nItem Level: 30\n--------\n15% increased Movement Speed");
                probe.Record("Boots",worn);
                probe.Totals["Dex"]=70;
                Check(Odak.GapFor(probe,next,"Boots")=="","estimated sheet does not invent a deficit");
                probe.SheetAt = DateTimeOffset.UtcNow; probe.SheetLevel = 48; probe.SheetDerived = false;
                var gap = Odak.GapFor(probe,next,"Boots");
                Check(gap==Words.Deficit(4,"Dexterity") && Odak.Headline(normal,gap).Contains("4 Dexterity"),"shortfall excludes the outgoing item bonus");
                Check(Odak.GapFor(probe,next,"Helmet")=="" && normal.Verdict=="TAK","mismatched slot cannot provide a requirement");
                using(var testPopup = new Popup(focus,null,"GPT  /  ",[normal with { Conditions="68 Dexterity", Verdict="TAK" }]){TestOffscreen=true,Demo=true})
                {
                    testPopup.Display(); Snapshot(testPopup,"conditional"); testPopup.Close();
                }
                using(var swap = new Session(new Store(Path.Combine(folder,"swap")),new State{ShowOverlay=false},()=>""))
                using(var inspect = new Home(swap,0))
                {
                    swap.Capture.PreviewListening();
                    swap.P.Level = 48;
                    swap.P.Record("Boots", Reader.Parse(worn.Raw + "\n10% increased Movement Speed\n+8% to Cold Resistance\n+42 to maximum Life"));
                    swap.P.SheetAt = DateTimeOffset.UtcNow; swap.P.SheetLevel=48; swap.P.SheetDerived=false;
                    swap.P.Totals["Dex"]=70;
                    var trial = Reader.Parse(next.Raw.Replace("15%","25%") + "\n+30% to Cold Resistance\n+30 to maximum Life");
                    swap.Reviews.Record(swap.P,[trial],[normal with {Verdict="KONTROL", Reason="Dragon Stride çıkarıldığında 64 Dexterity kalıyor. Storm Trail için 68 Dexterity gerekiyor.",
                        Route=swap.Route,ProviderId=swap.S.ProviderId,RequestId=Guid.NewGuid().ToString("N")}]);
                    Check(swap.TryCache([trial]) && swap.ItemForDisplay(swap.Replies[0])==trial,"synthetic requirement uses current candidate identity");
                    inspect.Preview(Path.Combine(folder,"swap.png"),928,624,0,0);
                    using var swapPopup = new Popup(swap,null,"GPT  /  ",swap.Replies){TestOffscreen=true};
                    swapPopup.Display();Snapshot(swapPopup,"swap-panel");swapPopup.Close();
                }
                probe.Level++;
                Check(Odak.GapFor(probe,next,"Boots")=="","old level prevents exact shortfall");
                Check(Obsidian.ItemInk(null)==Theme.Gold && Obsidian.ItemInk(next)!=Theme.Gold,"unknown rarity stays neutral");
                Check(Odak.Summary(normal with {Conditions="Level 52"},Obsidian.FromReply(normal,3,true))!=normal.Reason,"conditional suggestion does not echo model command");
                using (var firstPreview=Popup.Preview(focus,96))
                using (var secondPreview=Popup.Preview(focus,144))
                    Check(firstPreview.Width<secondPreview.Width && focus.Overlay==null,"preview scales without activating an overlay");
                focus.P.Record("Boots",null);
                var deltas = Obsidian.FromReply(normal,3,true);
                Check(deltas.Count==3 && deltas[0].Delta=="+15%" && deltas[1].Label=="Cold Resistance" && deltas[2].Delta=="−12",
                    "compact three-column summary includes loss");
                Check(Obsidian.FromReply(normal with {Gains="22 Cold Resistance, 15 Movement Speed, 5% Life, 40 Mana",Losses=""},4) is
                    [{Delta:"+22%"},{Delta:"+15%"},{Delta:"+5%"},{Delta:"+40"}],"percentage-only stats always carry their sign");
                Check(FocusArt.Caption("ES")=="ES" && Words.BUILDFIT=="Build uyumu" && FocusArt.Caption("KAYITLI EŞYA")=="Kayıtlı eşya","captions keep English letters in Turkish");
                Check(Obsidian.FromReply(normal with {Gains="?",Losses=""},3,true).Count==0,"unknown stats never become fabricated deltas");
                Check(Obsidian.FromReply(normal with {Gains="1,5 Life, 2 Mana, 3 Dexterity"},3,true) is [{Delta:"+1,5"},_,{Positive:false}],
                    "decimal comma and loss retained at compact limit");
                var boot=Reader.Parse("Item Class: Boots\nRarity: Magic\nLeather Boots\n--------\nItem Level: 19\n--------\n+12 to maximum Life");
                var fang=Reader.Parse("Item Class: Daggers\nRarity: Rare\nTest Fang\nTest Base\n--------\nPhysical Damage: 40-80\nAttacks per Second: 2.00\n--------\nItem Level: 60\n--------\n+5 to Dexterity");
                Check(Home.CompareValues(deltas[0] with{Label="Weapon DPS",Delta="-120"},fang,boot) is {Current:"120",Candidate:"0"},"a weapon that leaves for something else ends at no damage");
                Check(Home.CompareValues(deltas[2],boot,boot) is {Current:"12",Candidate:"12"} && Home.CompareValues(deltas[0],null,boot) is {Current:"",Candidate:""},
                    "vendor cells use parsed values and leave unavailable values unknown");
                var bare=Reader.Parse("Item Class: Boots\nRarity: Magic\nBare Boots\n--------\nItem Level: 19\n--------\n+5 to Strength");
                var murky=Reader.Parse("Item Class: Boots\nRarity: Magic\nMurky Boots\n--------\nItem Level: 19\n--------\n+9 to maximum Life while moving");
                Check(Home.CompareValues(deltas[2],boot,bare) is {Current:"12",Candidate:"0"} && Home.CompareValues(deltas[2],boot,murky) is {Current:"12",Candidate:""} &&
                    Home.CompareValues(deltas[0],boot,bare) is {Current:"",Candidate:""},"a known missing stat is zero, an unread or unknown one is not");
                focus.PublishReplies([normal with {Name="Soul Stinger",Slot="Off I",Verdict="KONTROL",Reason="Dexterity gereksinimini kontrol et."}]);
                review.Preview(Path.Combine(folder,"focus-hand.png"),800,520,0,0);
                Words.Apply(new State{UiLanguage="en"});
                Check(Odak.Action(normal)=="Equip now" && Odak.Action(normal with {Conditions="Level 52"})=="Wait before equipping","English direct and conditional actions");
                focus.PublishReplies([normal with {Reason="Gain Movement Speed and Cold Resistance at the cost of 12 Life.",Gains="15% Movement Speed, 22 Cold Resistance"}]);
                focus.AskStatus=Words.Completed;review.TestDpi=144;
                review.Preview(Path.Combine(folder,"focus-english.png"),860,620,0,0);
                Words.Apply(new State());
                Check(focus.P.Gear.Count==0 && !focus.AutoAsk,"visual navigation never equips or sends");
            }
            var emptyStore=new Store(Path.Combine(folder,"first-"+Guid.NewGuid().ToString("N")));
            var first=emptyStore.Load();
            var fresh110=new State();FirstRun.StartBlank(fresh110);
            foreach(var language in new[]{"tr","en"}){
                var caster183=new State{ShowOverlay=false,ChatMode=false,UiLanguage=language,ReplyLanguage=language};
                caster183.Active.Name="Sample";caster183.Active.Level=60;
                caster183.Active.Record("Amulet",Reader.Parse(File.ReadAllText("Tests/Corpus/own-amulet-2.txt")));
                var disk183=new Store(Path.Combine(folder,"caster-"+Guid.NewGuid().ToString("N")));disk183.Save(caster183);
                using var session183=new Session(disk183,disk183.Load(),()=>File.ReadAllText("Tests/Corpus/ee2-caster-amulet.txt"));
                Words.Apply(session183.S);
                session183.AutoInspect(null);
                using var home183=new Home(session183,0);
                home183.Preview(Path.Combine(folder,$"caster-{language}.png"),928,760,0,0);
                Check(session183.Selected?.Changes.Any(d=>d.Key=="Spell Damage %" && d.Delta==12)==true && session183.Loot?.Recycle==false,"caster item shows its Spell Damage difference and is not recycled, "+language);
            }
            foreach(var language in new[]{"tr","en"}){
                var spells185=new State{ShowOverlay=false,ChatMode=false,UiLanguage=language,ReplyLanguage=language};
                spells185.Active.Name="Sample";spells185.Active.Class="Sorceress";spells185.Active.Ascendancy="";spells185.Active.Level=60;
                spells185.Active.Plan=Profile.Plans[3];
                string Wand(string name,string mods)=>$"Item Class: Wands\nRarity: Rare\n{name}\nBone Wand\n--------\nItem Level: 60\n--------\nGrants Skill: Level 11 Bone Blast\n--------\n{mods}";
                spells185.Active.Record("Main I",Reader.Parse(Wand("Sample Wand 1","20% increased Spell Damage")));
                var disk185=new Store(Path.Combine(folder,"spells-"+Guid.NewGuid().ToString("N")));disk185.Save(spells185);
                using var session185=new Session(disk185,disk185.Load(),()=>Wand("Sample Wand 2","60% increased Spell Damage\n15% increased Cast Speed"));
                Words.Apply(session185.S);
                session185.AutoInspect(null);
                using var home185=new Home(session185,0);
                home185.Preview(Path.Combine(folder,$"spells-{language}.png"),928,760,0,0);
                home185.PageCheck=(page,_)=>Check(page.Controls.OfType<ActionButton>().Count(b=>b.AccessibleName==Words.Details)==1 &&
                    page.Controls.OfType<ActionButton>().Count(b=>b.AccessibleName==Words.RemoveRecord)==1,"equipment shows one slot with its links, "+language);
                home185.Preview(Path.Combine(folder,$"spells-gear-{language}.png"),928,760,1,0);
                Check(session185.Loot?.Action=="EQUIP","caster plan recognises a better wand, "+language);
                home185.Preview(Path.Combine(folder,$"spells-doctor-{language}.png"),928,760,5,0);
                Check(session185.ObserveGem("Rarity: Gem\nSample Bolt\n--------\nSpell, Projectile, Cold\nLevel: 10\n--------\nRequires: Level 41, 90 Int") && session185.P.CopiedGems.Single().Tagged("Cold"),"gem copied from the skill panel is offered, "+language);
                // Typing over the preset keeps spell scoring, through the real profile form.
                home185.Preview(Path.Combine(folder,$"kind-{language}.png"),860,760,3,0);
                using(var form185=new Home(session185,0))
                    Check(form185.ExerciseGoal("Spark Sorceress")==Words.PlanKinds[1],"typed goal still shows spell scoring, "+language);
                Check(session185.P is {Plan:"Spark Sorceress",PlanKind:"Spells",Caster:true} && disk185.Load().Active.Caster,"typed goal is saved with spell scoring, "+language);
                session185.P.Notes="Kept note";session185.P.Totals["Mana"]=1234;session185.P.Act="Act 3";
                using(var form192=new Home(session185,0))
                    Check(form192.ExerciseDetails() && disk185.Load().Active is {Notes:"Kept note",Act:"Act 3"} saved192 && saved192.Totals["Mana"]==1245,"closed profile details keep typed and hidden values, "+language);
                home185.PreviewProfile(true);
                home185.Preview(Path.Combine(folder,$"profile-open-{language}.png"),860,760,3,0);
                home185.PreviewProfile(false);
            }
            Words.Apply(new State());
            var sample110=Reader.Parse(File.ReadAllText("Tests/Fixtures/SoulStinger.txt"));
            Check(fresh110.ChatMode && !fresh110.UseApi && fresh110.Active.PlanPending && fresh110.Active.Class=="" && fresh110.Active.Act=="" && fresh110.Active.Level==0,"one click starts manual transfer without fictional details");
            Check(SmartLoot.Decide(fresh110.Active,Compare.All(fresh110.Active,sample110)).Action=="REVIEW" &&
                ChatDraft.Compose(fresh110.Active,sample110).Contains(Prompts.NoPlan),"unknown goal limits local advice and is disclosed to ChatGPT");
            var guestDisk=new Store(Path.Combine(folder,"guest-"+Guid.NewGuid().ToString("N")));guestDisk.Save(fresh110);
            Check(guestDisk.Load() is {ChatMode:true,UseApi:false,Active:{PlanPending:true,Level:0,Class:"",Ascendancy:"",Act:""}} && !guestDisk.IsFresh,"blank manual profile survives restart");
            using(var local110=new Session(guestDisk,guestDisk.Load(),()=>File.ReadAllText("Tests/Fixtures/SoulStinger.txt"))){
                local110.Capture.PreviewListening();
                local110.S.ShowOverlay=false;
                local110.S.ChatMode=false; // Existing profiles can opt out of draft generation.
                using var landing=new Home(local110,0);
                landing.Preview(Path.Combine(folder,"guest.png"),860,620,0,0);
                local110.AutoInspect(null);
                Check(local110.Selected?.Next.Name==sample110.Name && local110.Loot?.Action=="REVIEW","first Ctrl+C works without a build");
                Check(!local110.AutoAsk && local110.Draft=="" && local110.Queue.Count==0 && local110.P.Gear.Count==0,"local first copy neither sends nor equips");
                landing.Preview(Path.Combine(folder,"local110.png"),860,620,0,0);
                landing.Preview(Path.Combine(folder,"historyLocal.png"),860,620,8,0);
                using(var basic=new Popup(local110,local110.Selected,"",compactLocal:true){TestOffscreen=true}){
                    basic.Display();Snapshot(basic,"localBasic");
                    Check(basic.HasCards && !basic.IsAnswer && !basic.CanConfirm && !basic.Expanded,"first comparison cannot confirm an unconfigured swap");
                    basic.ToggleDetails();Snapshot(basic,"localBasicFull");
                    Check(!basic.HasStatBreakdown,"no stat deltas against an unknown baseline");basic.Close();
                }
                var blank=local110.P;
                Check(Session.FriendlyStatus("Response received  /  Item")==Words.ReplyReceived+"Item","legacy status uses active language");
                string key=ReviewLog.BuildKey(blank),signature=LiveBuild.Signature(blank);
                blank.PlanPending=false;
                Check(ReviewLog.BuildKey(blank)!=key && LiveBuild.Signature(blank)!=signature,"choosing even the default goal invalidates the unconfigured context");
                using(var cmp=new Popup(local110,local110.Selected,"",compactLocal:true){TestOffscreen=true}){
                    cmp.Display();Snapshot(cmp,"localCard");int small=cmp.Height;
                    cmp.ToggleDetails();Snapshot(cmp,"localCardFull");
                    Check(cmp.Expanded && cmp.Height>small && cmp.Width==(int)Math.Round(480*cmp.DeviceDpi/96d),"local F8 restores full classic comparison");
                    cmp.ToggleDetails();Check(!cmp.Expanded && cmp.Height==small,"F8 restores local compact view");cmp.Close();
                }
                blank.PlanPending=true;
                Check(ReviewLog.BuildKey(blank)==key && LiveBuild.Signature(blank)==signature,"unconfigured context stable");
            }
            Check(emptyStore.IsFresh && !File.Exists(emptyStore.FilePath),"no profile write on wizard cancellation");
            foreach(var code in new[]{"en","tr"}){
                first.UiLanguage=first.ReplyLanguage=code;Words.Apply(first);
                using var wizard=new FirstRun(first);_=wizard.Handle;wizard.LayoutForm();
                using var bitmap=new Bitmap(wizard.Controls[0].Width,wizard.Controls[0].Height);
                using var surface=wizard.Controls[0];wizard.Controls.Remove(surface);surface.CreateControl();
                surface.DrawToBitmap(bitmap,surface.ClientRectangle);bitmap.Save(Path.Combine(folder,"start-"+code+".png"));
                Check(!FirstRun.Configure(first,"","Monk","","",0,0,true),"reject missing character name "+code);
            }
            Check(FirstRun.Configure(first,"Hero","Ranger","Deadeye","18",1,2,true) && first.Active.Plan==Profile.Plans[1],"save explicit first character");
            Check(FirstRun.Configure(first,"Hero","Witch","","18",4,2,true,"Skeleton army") && first.Active.Summoner && FirstRun.Configure(first,"Hero","Ranger","Deadeye","18",1,2,true) && first.Active.PlanKind=="","first run keeps the scoring of an edited preset");
            emptyStore.Save(first);emptyStore.Load();
            Check(!emptyStore.IsFresh && !preview.AutoAsk,"existing profile skips setup and Auto Ask stays off");
            preview.S.UseApi=true;
            preview.SaveCredential("openai","gpt-5-mini","synthetic-preview-key-123456",false);
            preview.LoadRoute();
            home.Preview(Path.Combine(folder,"settings-ai-api.png"),1010,760,4,1);
            home.Preview(Path.Combine(folder,"settings-ai-api-small.png"),860,640,4,1);
            string service192=preview.S.ProviderId;preview.S.ProviderId="google";preview.LoadRoute();
            foreach(string language in new[]{"tr","en"}){
                preview.S.UiLanguage=language;Words.Apply(preview.S);
                home.PageCheck=(page,_)=>Check(page.Controls.OfType<TextBox>().Count()==2 && page.Controls.OfType<ActionButton>().Any(b=>b.Text==Words.CreateKey) &&
                    page.Controls.OfType<ActionButton>().Count(b=>b.Text==Words.PickModel)==1,"new API key page asks for one key and one model, "+language);
                home.Preview(Path.Combine(folder,$"settings-gemini-{language}.png"),860,640,4,1);
            }
            preview.S.UiLanguage="tr";preview.S.ProviderId=service192;Words.Apply(preview.S);preview.LoadRoute();
            preview.S.ChatMode=false;preview.S.UseApi=false;preview.LoadRoute();
            home.Preview(Path.Combine(folder,"settings-ai-stats.png"),1010,680,4,1);
            preview.S.ChatMode=true;preview.S.UseApi=true;preview.LoadRoute();
            if(part=="")Flows(part,folder,Check,Snapshot);
            Words.Apply(preview.S);
            using(var actions=new Home(preview,0))actions.TestControls(Check);
            preview.SaveCredential("openai","","",true);
            preview.S.UseApi=false;preview.LoadRoute();
            using(var languageTest=new Session(emptyStore,first,()=>"")){
                languageTest.Failure(Words.ClipboardBusy);
                first.UiLanguage="en";first.ReplyLanguage="tr";languageTest.LocaleChanged();
                Check(languageTest.LastFailure.EndsWith(Words.ClipboardBusy) && languageTest.Connection==Words.NotTestedYet && Words.English &&
                    !Prompts.English && !languageTest.AutoAsk && Words.RetryStep(2,4,false).StartsWith("Attempt 2"),"diagnostics and retry labels follow live language without consent change");
                first.UiLanguage="tr";languageTest.LocaleChanged();
            }
            preview.DraftName="Soul Stinger";
            preview.Original=File.ReadAllText("Tests/Fixtures/SoulStinger.txt");
            preview.Draft=ChatDraft.Compose(preview.P,Reader.Parse(preview.Original));
            preview.AnswerText="Soul Stinger  /  İkinci elde Soul Stinger kullan.\r\nSilah DPS değeri 39,1 civarından 80’e yükseliyor. Ana eldeki beceri bonusun da korunuyor.\r\n9 Dex kaybının becerilerini engellemediğini kontrol et.";
            preview.ReplyTime="12:04";
            preview.AskStatus="Response received  /  Soul Stinger";
            preview.AutoAsk=true;
            home.Preview(Path.Combine(folder,"chat.png"),1010,707,0,0);
            home.Preview(Path.Combine(folder,"narrow.png"),860,620,0,1);
            var active=GetForegroundWindow();
            // Other programs may change the front window meanwhile, for example a test that runs beside this one. The panel and its own program may not.
            bool Calm(){var now=GetForegroundWindow();if(now==active)return true;GetWindowThreadProcessId(now,out int whose);return now!=IntPtr.Zero && whose!=Environment.ProcessId;}
            void Focus(string label){
                var now=GetForegroundWindow();
                File.AppendAllText(Path.Combine(folder,"focus.txt"),$"{label} unchanged={active==now} empty={now==IntPtr.Zero} local={Control.FromHandle(now)?.GetType().Name ?? "external"}\n");
            }
            Focus("start");
            using(var popup=new Popup(preview,null,"GPT  /  "+preview.AnswerText){TestOffscreen=true}){
                popup.Display();
                var button=popup.Dismiss!;
                Check((GetWindowLong(popup.Handle,-20)&0x08080020)==0x08080020,"panel remains transparent to mouse");
                Check((GetWindowLong(button.Handle,-20)&0x08000020)==0x08000000,"close target accepts mouse without activation");
                Check(button.Visible && popup.Bounds.Contains(button.Bounds),"button within popup");
                Check(Calm(),"no focus change");
                button.TestClick(false);
                Check(!popup.IsDisposed,"release outside keeps popup open");
                button.TestClick(true);
                Check(popup.IsDisposed && button.IsDisposed,"close disposes panel and button");
                Check(preview.AutoAsk && preview.AnswerText.Length>0,"closing preserves answer and Auto Ask");
            }
            preview.S.ReplySound=false;
            preview.Queue.Add(Reader.Parse(preview.Original),0,true);
            preview.AutoInspect(null,77,preview.Original);
            Check(preview.Queue.Count==1 && preview.Results.Count==0 && preview.AnswerText!="","queued duplicate does not replace current answer or recalculate");
            home.Preview(Path.Combine(folder,"queue.png"),1010,707,0,3);
            using(var pending=new Popup(preview,null,Popup.Pending){TestOffscreen=true}){
                preview.Queue.Take(4000,true);
                pending.Display();
                Check(pending.Working && pending.HeaderText.Contains("ChatGPT"),"loading shows active request");
                using var shot=new Bitmap(pending.Width,pending.Height);
                pending.DrawToBitmap(shot,pending.ClientRectangle);
                var toolbar=pending.Dismiss!;
                toolbar.DrawToBitmap(shot,new Rectangle(toolbar.Left-pending.Left,toolbar.Top-pending.Top,toolbar.Width,toolbar.Height));
                shot.Save(Path.Combine(folder,"loading.png"),ImageFormat.Png);
                toolbar.TestClick(true);
                Check(preview.Queue.Active.Length==1,"closing pending panel does not cancel question");
            }
            preview.Queue.Reset();
            var demo040=Session.DemoCards();
            Focus("before pump");
            using(var motion=new Popup(preview,null,"GPT  /  ",demo040){TestOffscreen=true,TestAnimation=true}){
                void TickFor(int ms){
                    var elapsed=Stopwatch.StartNew();
                    while(elapsed.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(10);}
                }
                // A busy computer draws fewer frames. The state is awaited, the checks below stay as strict as they were.
                void Await(Func<bool> done){var limit=Stopwatch.StartNew();while(!done() && limit.ElapsedMilliseconds<3000)TickFor(5);}
                bool? prevMotion=ActionButton.MotionOverride;
                try{
                    ActionButton.MotionOverride=true;
                    motion.Display();
                    var controls=motion.Dismiss!;
                    int startTop=motion.Top;
                    Check(OpacityOf(motion)<255 && OpacityOf(controls)<255,"panel and controls start the transition together");
                    Await(()=>OpacityOf(motion)==255 && OpacityOf(controls)==255);
                    Check(OpacityOf(motion)==255 && OpacityOf(controls)==255 && motion.Top<=startTop,"panel and controls reach full opacity with upward micro-lift");

                    // Interruptible F8 expand + mid-flight collapse morph
                    // The panel may still be growing when it is already fully opaque.
                    Await(()=>!motion.IsMorphing);
                    int compactH=motion.Height;
                    motion.ToggleDetails();
                    Check(motion.Expanded && motion.IsMorphing,"F8 expand starts smooth morph");
                    TickFor(55);
                    motion.ToggleDetails();
                    Check(!motion.Expanded,"F8 mid-flight collapse interrupts morph cleanly");
                    Await(()=>!motion.IsMorphing);
                    Check(!motion.IsMorphing && motion.Height==compactH,"F8 morph settles at exact compact height"+(motion.Height==compactH?"":$", {motion.Height} for {compactH}"));

                    // Interruptible mid-close reversal
                    controls.TestClick(true);
                    Check(motion.Leaving && !motion.IsDisposed,"close fades before disposal");
                    // The card arrives between two frames of the closing motion, however slow the frames are.
                    bool handed=false;
                    void Hand(double now){if(handed || motion.IsDisposed || OpacityOf(motion)==255)return;handed=true;motion.Append(demo040);}
                    MotionClock.Subscribe(Hand);Await(()=>handed || motion.IsDisposed);MotionClock.Unsubscribe(Hand);
                    Check(handed && !motion.Leaving && !motion.IsDisposed,"new card interrupts closing fade without disposing");
                    Await(()=>OpacityOf(motion)==255);
                    Check(OpacityOf(motion)==255 && !motion.IsDisposed,"interrupted overlay smoothly returns to full opacity");

                    // Clean asymmetric exit
                    controls.TestClick(true);
                    Check(motion.Leaving && !motion.IsDisposed,"second close starts exit transition");
                    Await(()=>motion.IsDisposed && controls.IsDisposed);
                    Check(motion.IsDisposed && controls.IsDisposed,"transition disposes both windows");
                }finally{ActionButton.MotionOverride=prevMotion;}
            }
            // Reduced motion accessibility verification: gentler opacity fade, zero vertical lift, instant F8
            using(var reduced=new Popup(preview,null,"GPT  /  ",demo040){TestOffscreen=true,TestAnimation=true}){
                void TickFor(int ms){
                    var elapsed=Stopwatch.StartNew();
                    while(elapsed.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(10);}
                }
                bool? prevMotion=ActionButton.MotionOverride;
                try{
                    ActionButton.MotionOverride=false;
                    reduced.Display();
                    int startTop=reduced.Top;
                    Check(reduced.ReducedFadeOnly && OpacityOf(reduced)<255,"reduced motion keeps gentle opacity fade instead of zero feedback");
                    for(int n=0;n<60 && OpacityOf(reduced)<255;n++)TickFor(50);
                    Check(OpacityOf(reduced)==255 && reduced.Top==startTop,"reduced motion drops vertical movement (0px lift)");
                    reduced.ToggleDetails();
                    Check(reduced.Expanded && !reduced.IsMorphing,"reduced motion snaps F8 resize without morph delay");
                    reduced.Close();
                }finally{ActionButton.MotionOverride=prevMotion;}
            }
            // Capture real WinForms animation frames for GearNotice confirmation sweep, Loading ping-pong sweep, and Build motion
            {
                var noticeDemo=new GearNotice("Boots","Dragon Stride","Storm Trail","Aangully",Words.GearUpdatedTitle,Words.GearReplacedDetail("Storm Trail","Dragon Stride"),false,false,false);
                using var gnPop=new Popup(preview,null,""){Notice=noticeDemo,TestOffscreen=true};
                gnPop.Display();
                float[] acc=[0.05f,0.38f,0.72f,0.94f,1f];
                float[] dwell=[1f,0.92f,0.76f,0.52f,0.28f];
                for(int i=0;i<acc.Length;i++){
                    using var f=gnPop.CaptureProgressFrame(acc[i],dwell[i]);
                    f.Save(Path.Combine(folder,$"motion-gear-{i}.png"),ImageFormat.Png);
                }
                gnPop.Close();

                using var ldPop=new Popup(preview,null,Popup.Pending){TestOffscreen=true};
                ldPop.Display();
                float[] sweeps=[0f,0.18f,0.38f,0.50f,0.72f,0.92f];
                for(int i=0;i<sweeps.Length;i++){
                    using var f=ldPop.CaptureProgressFrame(1f,0f,sweeps[i]);
                    f.Save(Path.Combine(folder,$"motion-load-{i}.png"),ImageFormat.Png);
                }
                ldPop.Close();

                // Capture real F8 compact -> expanded morph frames (t = 0, 35, 75, 115, 155ms)
                using var f8Pop=new Popup(preview,null,"GPT  /  ",demo040){TestOffscreen=true,Demo=true};
                f8Pop.Display();
                using var compactBmp=f8Pop.CaptureProgressFrame(1f,1f);
                f8Pop.ToggleDetails();
                using var expBmp=f8Pop.CaptureProgressFrame(1f,1f);
                float[] f8Times=[0f,35f,75f,115f,155f];
                for(int i=0;i<f8Times.Length;i++){
                    float e=Obsidian.EaseDrawer(f8Times[i]/Obsidian.DurMorphMs);
                    int fw=Math.Max(1,(int)Math.Round(compactBmp.Width+(expBmp.Width-compactBmp.Width)*e));
                    int fh=Math.Max(1,(int)Math.Round(compactBmp.Height+(expBmp.Height-compactBmp.Height)*e));
                    using var canvas=new Bitmap(expBmp.Width,expBmp.Height);
                    using(var g=Graphics.FromImage(canvas)){
                        g.Clear(Theme.Black);
                        g.SetClip(new Rectangle(0,0,fw,fh));
                        g.DrawImageUnscaled(i==0?compactBmp:expBmp,0,0);
                        g.ResetClip();
                        using var pen=new Pen(Obsidian.Line);
                        g.DrawRectangle(pen,0,0,fw-1,fh-1);
                    }
                    canvas.Save(Path.Combine(folder,$"motion-f8-{i}.png"),ImageFormat.Png);
                }
                f8Pop.Close();

                using var motionHome=new Home(preview,7);
                motionHome.CaptureMotionSuite(folder,Check);
                var spring = new FluidSpring();
                spring.Aim(0,100,215,false);
                double x = spring.At(38), v = spring.Velocity;
                spring.Aim(100,0,175,true);
                Check(x > 0 && x < 100 && v > 0 && Math.Abs(spring.At(0)-x)<1e-8 &&
                    Math.Abs(spring.Velocity-v)<1e-8,"spring interruption preserves position and velocity");
                Check(spring.At(1)>x && spring.At(100)<x && spring.At(175,true)==0 &&
                    spring.Velocity==0,"spring reversal settles at exact target without overshoot");
                foreach(int hz in new[]{60,120,165,180})
                {
                    spring.Aim(0,1,200,false);
                    double previous = 0;
                    bool monotone = true;
                    for(double ms=0;ms<200;ms+=1000d/hz){
                        double next=spring.At(ms);
                        monotone &= next>=previous && next<=1;
                        previous=next;
                    }
                    Check(monotone && previous>.99,"spring stable at "+hz+" Hz");
                }
            }
            Check(DesktopBridge.CanReconnect(new DesktopBridge.Unavailable("offline",true)) &&
                !DesktopBridge.CanReconnect(new DesktopBridge.Unavailable("draft present")) &&
                !DesktopBridge.CanReconnect(new OperationCanceledException()),"reconnect only on transient errors");
            using(var pop=new Popup(preview,null,"GPT  /  ",demo040){TestOffscreen=true,Demo=true}){
                pop.Display();var bar=pop.Dismiss!;
                void Snap(string name){
                    using var snap=new Bitmap(pop.Width,pop.Height);
                    pop.DrawToBitmap(snap,pop.ClientRectangle);
                    bar.DrawToBitmap(snap,new Rectangle(bar.Left-pop.Left,bar.Top-pop.Top,bar.Width,bar.Height));
                    snap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
                }
                Snap("batch");
                bar.TestClick(true,194);
                Check(pop.Expanded && pop.Number==1 && pop.Width==(int)Math.Round(492*pop.DeviceDpi/96d),"expand details without focus");
                Snap("expanded");bar.TestClick(true,194);
                Check(!pop.Expanded && pop.Width==(int)Math.Round(440*pop.DeviceDpi/96d),"compact view restored");
                bar.TestClick(true,36);Check(pop.Pinned,"pin click");
                Focus("before turn");
                bar.TestClick(true,72);Check(pop.Number==2 && pop.Pinned,"next keeps pin");
                Snap("keep");
                bar.TestClick(true,158);Check(pop.Number==1,"previous goes back");
                bar.TestClick(true,158);Check(pop.Number==3,"wrap pages");
                Snap("check");
                pop.Append(demo040);Check(pop.Number==3 && pop.Pages==6,"new reply keeps current page");
                pop.Drag(new Point(-50000,-50000));
                Check(pop.Left==-20000 && pop.Top==-20000 && pop.Bounds.Contains(bar.Bounds),"drag clamped, toolbar follows");
                var shifted=new Rectangle(-26000,-22000,1700,940);
                pop.Relocate(shifted);
                Check(shifted.Contains(pop.Bounds) && pop.Bounds.Contains(bar.Bounds) && pop.Pinned && pop.Number==3,"relocation preserves pin, selected page and controls");
                bar.TestClick(true,36);Check(!pop.Pinned,"unpin click");
                bar.TestClick(true);Check(pop.IsDisposed,"close batch");
                Focus("after closing");
                Check(Calm(),"toolbar does not activate");
            }
            foreach(int dpi in new[]{96,120,144,192}){
                int scale=Popup.Scaled(dpi,130,492,2560);
                Check(scale==(int)Math.Round(dpi*1.3) && Popup.Scaled(dpi,130,492,720)*492/96<=720,"monitor scale and width cap "+dpi);
            }
            using(var panel=new Popup(preview,null,"GPT  /  ",[demo040[0]]){TestOffscreen=true}){
                state.PanelScale=115;panel.Display();
                Check(panel.PanelDpi==(int)Math.Round(panel.DeviceDpi*1.15) && panel.Bounds.Contains(panel.Dismiss!.Bounds),"toolbar and panel share user scale");
                panel.Receive([demo040[1]]);Check(panel.Number==2 && panel.Pages==2,"latest reply follows when not reading");
                panel.TogglePin();panel.Receive([demo040[2]]);
                Check(panel.Number==2 && panel.Reading && panel.Pages==3,"pinned reply remains while new cards arrive");
                panel.Close();state.PanelScale=100;
            }
            void Snapshot(Popup target,string title){
                var toolbar=target.Dismiss!;
                using var image=new Bitmap(target.Width,target.Height);
                target.DrawToBitmap(image,target.ClientRectangle);
                using(var tools=new Bitmap(toolbar.Width,toolbar.Height)){
                    toolbar.DrawToBitmap(tools,toolbar.ClientRectangle);
                    using var g=Graphics.FromImage(image);
                    using var visible=toolbar.Region?.Clone();
                    g.TranslateTransform(toolbar.Left-target.Left,toolbar.Top-target.Top);
                    if(visible!=null)g.Clip=visible;
                    g.DrawImageUnscaled(tools,0,0);
                }
                image.Save(Path.Combine(folder,title+".png"),ImageFormat.Png);
            }
            var offers=new LootReply[]{
                new("Storm Trail","BUY","Boots için bunu al. Movement Speed ve Cold Resistance artışı bu fiyata değer.","15% Movement Speed, 22 puan Cold Resistance","12 Life"){Candidate=2,Price="1.250 Gold",Milliseconds=4860},
                new("Soul Stinger","TEMP","Off Hand için kısa süreli bir yükseltme. Gold biriktiriyorsan bekle.","11 Weapon DPS","9 Dexterity"){Candidate=1,Price="",Milliseconds=4860},
                new("Iron Loop","PASS","Bu Ring için Gold harcama. Fire Resistance açığın büyür.","5 Mana","11 puan Fire Resistance"){Candidate=3,Price="830 Gold",Milliseconds=4860}};
            using(var shop=new Popup(preview,null,"GPT  /  ",offers){TestOffscreen=true}){
                shop.Display();Snapshot(shop,"vendor");shop.ToggleDetails();Snapshot(shop,"vendorFull");shop.Turn(1);Snapshot(shop,"unknown");shop.Close();
            }
            var rawDemo=File.ReadAllText("Tests/Fixtures/SoulStinger.txt");
            using(var temp=new Session(new Store(Path.Combine(folder,"demo")),new State{ShowOverlay=false},()=>rawDemo)){
                temp.P.Name="Aangully";temp.P.Level=48;
                temp.Capture.PreviewListening();temp.AutoAsk=true;temp.ToggleVendor();
                var i1=Reader.Parse(rawDemo);i1.Vendor=true;
                var i2=Reader.Parse("Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n15% increased Movement Speed\n+22% to Cold Resistance\nCost: 1,250 Gold");i2.Vendor=true;
                var i3=Reader.Parse("Item Class: Rings\nRarity: Rare\nIron Loop\nIron Ring\n--------\nItem Level: 32\n--------\n+5 to maximum Mana\nCost: 830 Gold");i3.Vendor=true;
                string batchId=Guid.NewGuid().ToString("N");
                temp.Reviews.Record(temp.P,[i1,i2,i3],offers.Select(o=>o with{Slot=o.Candidate switch {2=>"Boots",1=>"Off I",_=>"Ring L"},Route=temp.Route,ProviderId=temp.S.ProviderId,RequestId=batchId}).ToArray());
                temp.Queue.Add(i1,0,true);temp.Queue.Add(i2,1,true);temp.Queue.Add(i3,2,true);
                using var h=new Home(temp,0);
                h.Preview(Path.Combine(folder,"shop.png"),1010,707,0,3);
                h.Preview(Path.Combine(folder,"history.png"),1010,707,8,0);
                h.Preview(Path.Combine(folder,"changes.png"),860,620,8,1);
                h.Preview(Path.Combine(folder,"shopSmall.png"),860,620,0,3);
                temp.Queue.Reset();
                Check(temp.TryCache([i1,i2,i3]) && !temp.Asking && temp.Replies.All(x=>x.Cached),"identical vendor basket bypasses ChatGPT");
                Check(!temp.TryCache([i1]),"vendor subset never reuses basket result");
                Check(temp.ItemForDisplay(temp.Replies[0])?.Name=="Storm Trail" && temp.ItemForDisplay(temp.Replies[1])?.Name=="Soul Stinger",
                    "ranked offers resolve original candidate numbers");
                Check(temp.ItemForDisplay(temp.Replies[0] with {Candidate=1})==null,"foreign offer cannot borrow a comparison");
                h.TestOfferNavigation(Check);
            h.Preview(Path.Combine(folder,"result.png"),1010,707,0,0);
                var oldOffer = temp.Replies[0];
                temp.Reviews.Clear();
                temp.AutoAsk=false;
                temp.AutoInspect(new InventoryPoint(931,295));
                Check(temp.P.Gear.Count==0 && VendorOffer.IsDraft(temp.Draft),"Vendor Mode never overwrites a worn slot");
                rawDemo=i2.Raw;temp.AutoInspect(null);
                Check(temp.Draft.Contains("Satıcı @2") && temp.Draft.Contains("1.250 Gold"),"manual Vendor Mode combines mixed slots in one draft");
                for(int j=3;j<=VendorOffer.Limit;j++){
                    rawDemo=i2.Raw.Replace("Storm Trail","Test Boots "+j);
                    temp.AutoInspect(null);
                }
                var fullBasket=temp.Draft;temp.AutoInspect(null);
                Check(fullBasket.Contains("Satıcı @"+VendorOffer.Limit) && temp.Draft==fullBasket,"duplicate at capacity does not discard the manual vendor basket");
                temp.ToggleVendor();
                rawDemo=i1.Raw;temp.AutoInspect(null);
                Check(!VendorOffer.IsDraft(temp.Draft),"normal item draft restored on exit from Vendor Mode");
                rawDemo=i3.Raw;temp.AutoInspect(null);
                Check(VendorOffer.IsDraft(temp.Draft) && temp.Draft.Contains("830 Gold") && !temp.Draft.Contains("Satıcı @2"),"priced copies enter Vendor Mode without toggle");
                var training=Reader.Parse("Item Class: Boots\nRarity: Magic\nLeather Boots\n--------\nEvasion Rating: 21\n--------\nItem Level: 19\n--------\n+12 to maximum Life");
                temp.P.Record("Main I",i1);
                temp.P.Record("Off I",Reader.Parse("Item Class: Daggers\nRarity: Magic\nSkinning Knife\n--------\nPhysical Damage: 13-33\nAttacks per Second: 1.70\n--------\nItem Level: 18\n--------\n+9 to Dexterity"));
                temp.P.Record("Boots",training);
                temp.P.SheetLevel=temp.P.EffectiveLevel;temp.P.SheetAt=DateTimeOffset.UtcNow;temp.P.SheetDerived=false;
                temp.P.Totals=new(){["Fire res"]=17,["Cold res"]=77,["Lightning res"]=75,["Chaos res"]=60};
                Check(temp.ItemForDisplay(oldOffer)==null,"old offer cannot borrow a new baseline");
                batchId=Guid.NewGuid().ToString("N");
                temp.Reviews.Record(temp.P,[i1,i2,i3],offers.Select(o=>o with{Slot=o.Candidate switch {2=>"Boots",1=>"Off I",_=>"Ring L"},Route=temp.Route,ProviderId=temp.S.ProviderId,RequestId=batchId}).ToArray());
                Check(temp.TryCache([i1,i2,i3]) && temp.ItemForDisplay(temp.Replies[0])?.Name=="Storm Trail","fresh review resolves after gear change");
                h.Preview(Path.Combine(folder,"focus-vendor.png"),928,624,0,0);
                h.Preview(Path.Combine(folder,"focus-build.png"),928,624,7,0);
                // 1.6.0 Build Intelligence visual + behavioral verification
                long beforeGuideVer=temp.MemoryVersion;
                string beforeGuideKey=ReviewLog.BuildKey(temp.P);
                var previewBp=new BuildBlueprint{
                    Title="Spark Archmage Stormweaver",Class="Sorceress",Ascendancy="Stormweaver",
                    PrimarySkills=["Spark","Orb of Storms"],SupportGems=["Arcane Tempo","Archmage","Controlled Destruction"],
                    DamageScaling=["Maximum Mana","Lightning Spell Damage","Cast Speed"],
                    StatPriorities=["Maximum Mana","Cast Speed","Energy Shield","All Elemental Resistances"],
                    RequiredGear=["Wand with +Lightning Spell Levels","Boots with 25%+ Movement Speed"],
                    OptionalGear=["Focus with Spell Damage and Mana"],
                    UniqueDependencies=["Everlasting Gaze"],
                    DefensiveRequirements=["75% Elemental Resistances","Mind Over Matter","High Energy Shield"],
                    LevelingGoal="Prioritize flat Lightning spell damage, Cast Speed and Resistances through Acts.",
                    EndgameGoal="Scale Maximum Mana with Everlasting Gaze + Mind Over Matter for T15+ maps.",
                    AvoidStats=["Physical Attack Damage","Armour"],
                    Synergies=["Everlasting Gaze converts Mana into Energy Shield"],
                    SourceKind="mobalytics",SourceUrl="https://mobalytics.gg/poe-2/builds/spark-archmage",
                    GameVersion="0.2.0",AnalyzedAt=DateTimeOffset.Now,Verified=true
                };
                Check(temp.SaveTargetBuild(previewBp) && temp.MemoryVersion>beforeGuideVer && ReviewLog.BuildKey(temp.P)!=beforeGuideKey,
                    "SaveTargetBuild persists blueprint and invalidates memoryVersion and BuildKey");
                h.Preview(Path.Combine(folder,"build-guide-tr.png"),1010,920,7,0);
                var savedTarget=temp.P.TargetBuild;
                temp.P.TargetBuild=new BuildBlueprint{Class=temp.P.Class,Ascendancy=temp.P.Ascendancy,Title="Chaos Dagger",Verified=true,StatPriorities=["Attack Speed"],LevelingGoal="Boots üzerinde Movement Speed ara.",PrimarySkills=["Viper Strike"]};
                h.Preview(Path.Combine(folder,"progression-tr.png"),928,624,7,0);
                temp.P.TargetBuild=savedTarget;
                h.Preview(Path.Combine(folder,"guide-open.png"),1010,1040,13,0);
                using(var gd=new BuildGuideDialog(temp,temp.P.TargetBuild,false)){
                    _=gd.Handle;gd.LayoutView();
                    var panel=gd.Controls[0];
                    var s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
                    using var shot=new Bitmap(s.Width,s.Height);
                    s.DrawToBitmap(shot,s.ClientRectangle);
                    shot.Save(Path.Combine(folder,"build-guide-dialog-import.png"),ImageFormat.Png);
                    panel.Controls.Add(s);

                    gd.PreviewState(0,true,false);
                    panel=gd.Controls[0];s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
                    using var shotA=new Bitmap(s.Width,s.Height);
                    s.DrawToBitmap(shotA,s.ClientRectangle);
                    shotA.Save(Path.Combine(folder,"build-guide-dialog-assisted.png"),ImageFormat.Png);
                    panel.Controls.Add(s);

                    gd.PreviewState(0,true,true,"Chayula Chaos Dagger Master of Shades\nOverview\nSkills\nGear\nPassive Tree\nSkill Gems and Support Gems: Blade of Night, Shadow Assault, Herald of Chayula.\nDefenses: Chaos Inoculation (CI), Energy Shield.");
                    panel=gd.Controls[0];s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
                    using var shotC=new Bitmap(s.Width,s.Height);
                    s.DrawToBitmap(shotC,s.ClientRectangle);
                    shotC.Save(Path.Combine(folder,"build-guide-dialog-captured.png"),ImageFormat.Png);
                    panel.Controls.Add(s);
                }
                using(var gdEdit=new BuildGuideDialog(temp,temp.P.TargetBuild,true)){
                    _=gdEdit.Handle;gdEdit.LayoutView();
                    var panel=gdEdit.Controls[0];
                    var s=panel.Controls[0];panel.Controls.Remove(s);s.CreateControl();
                    using var shot=new Bitmap(s.Width,s.Height);
                    s.DrawToBitmap(shot,s.ClientRectangle);
                    shot.Save(Path.Combine(folder,"build-guide-dialog-verify.png"),ImageFormat.Png);
                    panel.Controls.Add(s);
                }
                Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
                h.Preview(Path.Combine(folder,"build-guide-en.png"),860,820,7,0);
                Words.Apply(new State());
                Check(temp.SaveTargetBuild(null) && temp.P.TargetBuild==null,"removing TargetBuild restores clean state");
                h.Preview(Path.Combine(folder,"healthExample.png"),860,725,5,0);
                var gear182=temp.P.At("Belt");var held182=temp.P.Held;
                temp.P.Gear.Remove("Belt");
                temp.P.Held=[new("Belt","Item Class: Belts\nRarity: Rare\nOld Cord\nTest Belt")];
                foreach(var language in new[]{"tr","en"}){
                    Words.Apply(new State{UiLanguage=language,ReplyLanguage=language});
                    h.Preview(Path.Combine(folder,$"held-{language}.png"),860,860,1,0);
                    h.Preview(Path.Combine(folder,$"held-doctor-{language}.png"),860,725,5,0);
                    Check(BuildHealth.Analyze(temp.P).Findings.Any(f=>f.Slot=="Belt" && f.Summary.Contains("Old Cord")),"unreadable slot is named for the player, "+language);
                }
                Words.Apply(new State());
                temp.P.Held=held182;if(gear182!=null)temp.P.Gear["Belt"]=gear182.Raw;
                using var example=new Popup(temp,null,"GPT  /  ",[BuildHealth.Analyze(temp.P).Card()]){TestOffscreen=true};
                example.Display();
                Snapshot(example,"healthCard");
                example.Close();
            }

            var disk070=new Store(Path.Combine(folder,"fault-"+Guid.NewGuid().ToString("N")));
            var state070=new State{ShowOverlay=false};
            state070.Active.Sync("Main I",Reader.Parse(rawDemo),false);disk070.Save(state070);
            using(var transaction=new Session(disk070,state070,()=>rawDemo)){
                var old=System.Text.Json.JsonSerializer.Serialize(transaction.S);
                transaction.ApplyAutomatic("Boots",Reader.Parse(rawDemo),false);
                Check(transaction.Error!="" && old==System.Text.Json.JsonSerializer.Serialize(transaction.S),"incompatible automatic slot ignored");
                File.WriteAllText(disk070.FilePath,"externally changed");
                transaction.ApplyAutomatic("Off I",Reader.Parse(rawDemo),false);
                Check(old==System.Text.Json.JsonSerializer.Serialize(transaction.S) && transaction.Error!="" && File.ReadAllText(disk070.FilePath)=="externally changed","write failure restores gear, undo and settings without overwriting disk");
            }
            var quick080=new State{ShowOverlay=false};
            quick080.Active.Level=3;
            using(var q=new Session(new Store(Path.Combine(folder,"local-"+Guid.NewGuid().ToString("N"))),quick080,()=>File.ReadAllText("Tests/Fixtures/SoulStinger.txt"))){
                q.AutoAsk=true;
                q.AutoInspect(null);
                Check(q.Replies.Single().Local && q.Replies.Single().Confidence=="Kesin" && !q.Asking && q.Queue.Count==0 && q.P.Gear.Count==0,"local requirement shortcut without enqueue or equip");
                q.AutoInspect(null);
                Check(q.Replies.Single().Cached && q.Reviews.Rows.Count==1 && q.Draft!="","local cache does not duplicate history, manual draft retained");
            }
            Check(Session.CanReuseEditor(null,null) && Session.CanReuseEditor("EL1","EL1") &&
                !Session.CanReuseEditor("EL1",null) && !Session.CanReuseEditor("EL1","EL2"),"only this session's exact unsent editor tag can be resumed");
            Check(LocalText.Note("Fire res falls from 59% to 39% (cap 75%).")=="Fire res   59% → 39% (cap 75%)." &&
                LocalText.Note("Unscored: Adds 10 to 12 Cold Damage").EndsWith("Adds 10 to 12 Cold Damage"),"classic note keeps English modifiers and original Resistance totals");
            var state090=new State{ShowOverlay=false};
            state090.Active.Level=3;
            using(var play=new Session(new Store(Path.Combine(folder,"play-"+Guid.NewGuid().ToString("N"))),state090,()=>File.ReadAllText("Tests/Fixtures/SoulStinger.txt"))){
                play.OnGame(7);play.AutoInspect(null);play.AutoInspect(null);
                Check(play.Run!.Total==1 && play.Run.Count(Outcome.Rejected)==1 && play.Stage=="Tamamlandı","duplicate local and cached decisions share one session entry");
                using(var dash=new Home(play,9)){
                    play.AskStatus="SENSITIVE_USER_TEXT";play.P.Name="PRIVATE_PROFILE";
                    dash.Preview(Path.Combine(folder,"session.png"),860,690,9,0);
                    dash.Preview(Path.Combine(folder,"diagnostics.png"),1010,660,10,0);
                    string report=dash.DiagnosticText("cpu","ram",play.Disk.Integrity());
                    Check(!report.Contains(play.P.Name) && !report.Contains(play.AskStatus) && !report.Contains("Soul Stinger") && !report.Contains(folder) && report.Contains(Words.Queue.Trim()),"diagnostic projection excludes name, model, paths, clipboard and gear");
                    Check(!dash.Sampling,"hidden diagnostic screen never polls");
                    dash.Preview(Path.Combine(folder,"sessionLarge.png"),1600,980,9,0);
                    Check(!dash.Sampling,"leaving diagnostics releases its sampler");
                }
                play.S.Profiles.Add(new Profile{Name="Second"});play.SwitchProfile(1);
                Check(play.Run!.Total==0 && play.LastSuccess=="","new character has no previous session details");
                play.SwitchProfile(0);Check(play.Run!.Total==1,"return to first session");
                play.OnGame(8);Check(play.Run!.Total==0 && play.Reviews.Rows.Count==1,"new game resets session but keeps history");
                var queuedItem=Reader.Parse(File.ReadAllText("Tests/Fixtures/SoulStinger.txt"));
                play.Queue.Add(queuedItem,0,false);
                var transaction090=play.Queue.Take(20,false);
                long generation=play.MemoryVersion;Guid owner=play.P.MemoryId;
                Check(play.OwnsRequest(generation,owner,transaction090) && !play.OwnsRequest(generation+1,owner,transaction090) &&
                    !play.OwnsRequest(generation,Guid.NewGuid(),transaction090),"exact profile and generation required to accept a reply");
                play.Queue.Finish(transaction090,true,true);play.Queue.Add(queuedItem,0,false);
                var newer=play.Queue.Take(20,false);
                Check(!play.OwnsRequest(generation,owner,transaction090) && play.OwnsRequest(generation,owner,newer),"a late reply cannot claim the next request for the same item");
                play.Queue.Reset();
                play.S.TrackSession=false;play.S.QuickChecks=false;play.ApplyPreferences();play.AutoInspect(null);
                Check(play.Run==null && play.Replies.Count==0 && play.Draft.Length>0,"optional tracking and quick checks can be disabled");
            }
            using(var inference=new Session(new Store(Path.Combine(folder,"inference-"+Guid.NewGuid().ToString("N"))),new State{ShowOverlay=false},()=>File.ReadAllText("Tests/Fixtures/SoulStinger.txt"))){
                inference.Inspect(true);
                var copied=Reader.Parse(inference.Original);
                inference.Queue.Add(copied,0,true);
                inference.ApplyAutomatic("Off I",copied,true);
                Check(inference.Backlog==1 && !inference.Draft.Contains("Takılı eşya (Off I)"),"an inferred move leaves the candidate pending");
                inference.ApplyAutomatic("Off I",copied,false);
                Check(inference.Backlog==0 && inference.Draft.Contains("Takılı eşya (Off I)"),"slot copy refreshes context and clears pending item");
            }
            var state050=new State{ShowOverlay=false};
            var raw050=File.ReadAllText("Tests/Fixtures/SoulStinger.txt");
            using(var test050=new Session(new Store(Path.Combine(folder,"changes")),state050,()=>raw050)){
                test050.Inspect(true);
                static string ContextOnly(string s)=>s.Split("{\"id\":")[0];
                var first050=test050.Draft;
                var generation050=test050.MemoryVersion;
                var item050=Reader.Parse(raw050);
                test050.Queue.Add(item050,0,true);
                test050.PublishReplies([new("Old result","TAK","Old advice","Life","Dex")]);
                test050.ApplyAutomatic("Off I",item050,false);
                Check(test050.MemoryVersion>generation050 && test050.AnswerText=="" && test050.Replies.Count==0,"new gear invalidates replay and old generation");
                Check(test050.Draft!=first050 && test050.Draft.Contains("Takılı eşya (Off I)") && test050.Backlog==0,"remove equipped candidate from queue and refresh draft");
                var before050=test050.MemoryVersion;
                test050.ApplyAutomatic("Off I",item050,false);
                Check(test050.MemoryVersion==before050,"identical slot copy does not invalidate current context");
                test050.UndoAutomatic();
                Check(test050.P.Gear.Count==0 && ContextOnly(test050.Draft)==ContextOnly(first050) && test050.Draft!=first050 && test050.MemoryVersion>before050,"undo refreshes context without reviving old requests");
                string afterUndo=test050.Draft;
                test050.ObserveGem("Item Class: Skill Gems\nRarity: Gem\nBlade of Night\n--------\nLevel: 10");
                Check(test050.P.Skills.Count==0 && test050.P.CopiedGems.Count==1 && test050.Draft==afterUndo,"copied gem needs confirmation");
                test050.P.Track(test050.P.CopiedGems[0]);test050.SaveSkills();
                Check(test050.Draft.Contains("Blade of Night Lv 10"),"active skill refreshes pending draft");
                test050.PublishReplies([new("Old result","TAK","Old advice","Life","Dex")]);
                long before080=test050.MemoryVersion;
                test050.P.PrimarySkill="Blade of Night";test050.P.Focus="Hasar";test050.SaveSkills();
                Check(test050.Draft.Contains("Seçili ana skill: Blade of Night") && test050.Draft.Contains("Hasar (oyuncu)") && test050.MemoryVersion>before080 && test050.AnswerText=="" && test050.P.Gear.Count==0,"new preferences retire prior response and refresh draft without equipping");
                test050.S.Profiles.Add(new Profile{Name="Second",Plan=Profile.Plans[1]});
                test050.AutoAsk=true;test050.Queue.Add(item050,10,true);test050.SwitchProfile(1);
                Check(!test050.AutoAsk && test050.Backlog==0 && test050.Original=="" && test050.Draft=="" && test050.P.Skills.Count==0,"switch clears cross-character message paths");
                test050.SwitchProfile(0);
                Check(test050.P.Skills.Single().Level==10,"return restores first character skills");
                Check(test050.P.Focus=="Hasar" && test050.P.SelectedSkill=="Blade of Night" && test050.S.Profiles[1].Focus=="Auto","character switch isolates skill selection and priority");
            }
            if(Environment.GetEnvironmentVariable("LENS_PREVIEW_PROFILE") is string folder050){
                var saved050=new Store(folder050).Load();
                foreach(var character in saved050.Profiles){
                    string source=Path.Combine(folder050,$"reviews-{character.MemoryId:N}.json");
                    if(!File.Exists(source))continue;
                    var oldLog=new ReviewLog(folder050,character.MemoryId);
                    using var diskRows=System.Text.Json.JsonDocument.Parse(File.ReadAllText(source));
                    Check(oldLog.Available && oldLog.Rows.Count==Math.Min(ReviewLog.Limit,diskRows.RootElement.GetArrayLength()),"read installed decision history without dropping entries");
                }
                var copy050=new Store(Path.Combine(folder,"upgrade"));
                copy050.Save(saved050);
                var reloaded050=copy050.Load();
                Check(reloaded050.Active.MemoryId==saved050.Active.MemoryId && reloaded050.Active.Gear.SequenceEqual(saved050.Active.Gear) && reloaded050.Active.Notes==saved050.Active.Notes && reloaded050.Active.Undo.Count==saved050.Active.Undo.Count,"installed profile copy preserves all slots, notes and undo");
                Check(reloaded050.Active.Focus==saved050.Active.Focus && reloaded050.Active.Skills.SequenceEqual(saved050.Active.Skills) && reloaded050.Active.SelectedSkill==saved050.Active.SelectedSkill,"profile migration retains skill list and resolves preferences");
                File.Delete(copy050.FilePath);
                if(Environment.GetEnvironmentVariable("LENS_PREVIEW_LOG") is string file050){
                    var log050=new ProgressLog();log050.Poll(file050);
                    var ev=log050.Match(saved050.Active);
                    Check(ev!=null && saved050.Active.RememberLevel(ev),"profile matched character level from local log");
                    saved050.Active.Progress=ev;
                    Check(ChatDraft.Compose(saved050.Active,Reader.Parse(preview.Original)).Contains("Level "+ev!.Level),"fresh log level passed to prompt");
                }
                using var demo=new Session(new Store(Path.Combine(folder,"offline")),saved050,()=>"");
                using var view=new Home(demo,7);
                demo.Capture.PreviewListening();
                view.Preview(Path.Combine(folder,"main.png"),1010,707,0,0);
                view.Preview(Path.Combine(folder,"compact.png"),860,620,0,0);
                var savedPlan=demo.P.Plan;demo.P.Plan=Profile.Plans[1];
                view.Preview(Path.Combine(folder,"bow.png"),1100,800,0,0);
                demo.P.Plan=savedPlan;
                view.Preview(Path.Combine(folder,"doctor.png"),1010,874,5,0);
                view.Preview(Path.Combine(folder,"doctorSmall.png"),860,710,5,0);
                foreach(int id in new[]{1,2,3,4,6,8,9,10})
                    view.Preview(Path.Combine(folder,$"page{id}.png"),1010,820,id,0);
                foreach(int dpi in new[]{120,144,192}){
                    view.TestDpi=dpi;
                    view.Preview(Path.Combine(folder,$"scale{dpi}.png"),1010,650,0,0);
                    Check(view.ClientSize.Width==(int)Math.Round(1010*dpi/96d) && view.ClientSize.Height<=1440,"logical layout at "+dpi+" dpi within 1440p");
                }
                demo.S.UiLanguage=demo.S.ReplyLanguage="en";
                demo.LocaleChanged();
                Check(demo.ClipboardLabel==Words.NoCopyYet && demo.Stage==Words.Ready &&
                    demo.Connection==Words.NotTestedYet && demo.Retry==Words.None,"English diagnostics refresh all session status values");
                using(var localized=new Home(demo,0)){
                    foreach(int id in Enumerable.Range(0,11))
                        localized.Preview(Path.Combine(folder,$"en{id}.png"),860,720,id,0);
                    localized.Preview(Path.Combine(folder,"settingsEN-ai.png"),860,720,4,1);
                    localized.Preview(Path.Combine(folder,"settingsEN-overlay.png"),860,760,4,2);
                    foreach(var (x,y,dpi) in new[]{(1920,1080,96),(2560,1440,120),(2560,1440,144),(3840,2160,192)}){
                        localized.TestDpi=dpi;
                        localized.Preview(Path.Combine(folder,$"en{dpi}.png"),1010,720,0,0);
                        Check(localized.ClientSize.Width<=x && localized.ClientSize.Height<=y,"English layout fits "+x+" at "+dpi+" DPI");
                    }
                    using(var englishOverlay=new Popup(demo,null,"GPT  /  ",Session.DemoCards()){TestOffscreen=true,Demo=true}){
                        englishOverlay.Display();Snapshot(englishOverlay,"overlayEN");englishOverlay.ToggleDetails();Snapshot(englishOverlay,"fullEN");englishOverlay.Close();
                    }
                    demo.S.UiLanguage=demo.S.ReplyLanguage="tr";
                    Check(Words.Nav[1]=="Equipment" && Words.Classic("CHECK")=="CHECK" && Session.FriendlyStatus("ChatGPT taslağı değişti. Üzerine yazılmadı.").Contains("draft",StringComparison.OrdinalIgnoreCase),"English classic controls and guarded editor error");
                    Check(Words.Nav[10]=="Diagnostics" && Session.DemoCards()[0].Decision=="Equip","English navigation and overlay labels");
                }
                demo.LocaleChanged();
                Check(Words.Nav[1]=="Ekipman" && Words.Classic("CHECK")=="KONTROL ET" && LocalText.Note("Wrong item type for Blade of Night.").Contains("uymuyor"),"Turkish classic labels return without restart");
                view.TestDpi=0;
                view.Preview(Path.Combine(folder,"memory.png"),1010,1120,7,0);
                using(var doctor=new Popup(demo,null,"GPT  /  ",[BuildHealth.Analyze(demo.P).Card()]){TestOffscreen=true}){
                    doctor.Display();
                    Snapshot(doctor,"health");
                    doctor.Dismiss!.TestClick(true,72);
                    Check(doctor.Expanded && doctor.Standalone,"one card doctor expansion");
                    doctor.Close();
                }
                view.Preview(Path.Combine(folder,"small.png"),860,620,7,0);
                demo.P.Notes="";
                view.Preview(Path.Combine(folder,"profile.png"),1010,824,3,0);
            }
            // 1.6.5 Equipped-gear recording feedback overlay (API+AutoAsk, swap, duplicate, ambiguous slot, bag isolation)
            {
                var gState=new State{ChatMode=true,UseApi=true,ProviderId="google",ShowOverlay=true,AutoTrack=true,UiLanguage="tr",ReplyLanguage="tr"};
                Words.Apply(gState);
                gState.Active.Name="Aangully";gState.Active.Level=55;
                var boot1Raw="Item Class: Boots\nRarity: Rare\nStorm Trail\nVelvet Slippers\n--------\nEnergy Shield: 75\n--------\nItem Level: 55\n--------\n20% increased Movement Speed\n+55 to maximum Life";
                var boot2Raw="Item Class: Boots\nRarity: Rare\nDragon Stride\nVelvet Slippers\n--------\nEnergy Shield: 95\n--------\nItem Level: 58\n--------\n30% increased Movement Speed\n+70 to maximum Life";
                string gClip=boot1Raw;
                using var gApp=new Session(new Store(Path.Combine(folder,"gear165-"+Guid.NewGuid().ToString("N"))),gState,()=>gClip){TestBridge=true};
                gApp.FixtureKey();gApp.LoadRoute();gApp.Capture.PreviewListening();gApp.ToggleAsk();
                gApp.PublishReplies([new("Old Boots","KORU","Old reply","-","-"){Slot="Boots"}]);
                long v0=gApp.MemoryVersion;
                gApp.AutoInspect(new InventoryPoint(1140,260),101,boot1Raw); // Boots slot hitbox
                Check(gApp.P.At("Boots")?.Name=="Storm Trail" && gApp.MemoryVersion>v0 && gApp.Replies.Count==0 && gApp.Queue.Count==0 &&
                    gApp.Overlay is {Notice:{Slot:"Boots",ItemName:"Storm Trail",IsError:false,IsNoChange:false}},
                    "equipped Boots Ctrl+C in API+AutoAsk records gear, invalidates old context, makes zero API calls, and shows Odak overlay");
                Snapshot(gApp.Overlay!,"focus-gear-recorded");
                long v1=gApp.MemoryVersion;
                gApp.AutoInspect(new InventoryPoint(1140,260),102,boot1Raw); // Exact same verified Boots again
                Check(gApp.MemoryVersion==v1 && gApp.Queue.Count==0 &&
                    gApp.Overlay is {Notice:{Slot:"Boots",IsNoChange:true,IsError:false}},
                    "duplicate verified equipped copy makes no unnecessary data write and shows Already recorded overlay");
                gApp.AutoInspect(new InventoryPoint(1140,260),103,boot2Raw); // Swap to Dragon Stride
                Check(gApp.P.At("Boots")?.Name=="Dragon Stride" && gApp.MemoryVersion>v1 && gApp.Queue.Count==0 &&
                    gApp.Overlay is {Notice:{Slot:"Boots",ItemName:"Dragon Stride",PreviousName:"Storm Trail",IsError:false}},
                    "replacing equipped gear shows previous and new item names in Odak overlay");
                Snapshot(gApp.Overlay!,"focus-gear-replaced");
                long v2=gApp.MemoryVersion;
                gApp.AutoInspect(new InventoryPoint(1050,100),104,boot1Raw); // Boots copied over Helmet slot hitbox
                Check(gApp.P.At("Helmet")==null && gApp.P.At("Boots")?.Name=="Dragon Stride" && gApp.MemoryVersion==v2 && gApp.Queue.Count==0 &&
                    gApp.Overlay is {Notice:{Slot:"Helmet",IsWarning:true}},
                    "ambiguous mismatched slot warns user without corrupting gear or calling API");
                gApp.AutoInspect(new InventoryPoint(900,450),105,boot1Raw); // Bag copy must NOT record as equipped
                Check(gApp.P.At("Boots")?.Name=="Dragon Stride" && gApp.MemoryVersion==v2,
                    "bag candidate Ctrl+C never overwrites equipped slot");
                gApp.Overlay?.Close();
            }
            foreach(int dpi in new[]{96,144}){
                string message="GPT  /  Amber Amulet of the Prism  /  Kolyada Chimeric Noose kalsın.\nAmber üç element direncini ayrı ayrı 7 puan artırır. Buna karşılık 19 Dex, 12 Int ve 5 puan kaos direnci kaybedersin.\nGeçmeden önce hançerlerinin Dex gereksinimini kontrol et.";
                using var sheet=new Sheet(dpi,Theme.Surface){W=440};
                sheet.Size=new Size(sheet.Px(440),Popup.ReplyPanel(sheet,message,false));
                using var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)!;
                Popup.Fill(sheet,null,message,icon,state.Active,null,"","");
                using var bitmap=new Bitmap(sheet.Width,sheet.Height);
                sheet.DrawToBitmap(bitmap,sheet.ClientRectangle);
                using var full=new Bitmap(sheet.Px(480),sheet.Height);
                using(var g=Graphics.FromImage(full)){
                    g.Clear(Theme.Surface);g.DrawImageUnscaled(bitmap,sheet.Px(20),0);
                    OverlayClose.PaintIcon(g,OverlayLayout.CloseBounds(new Rectangle(Point.Empty,full.Size),dpi),0,false);
                }
                full.Save(Path.Combine(folder,"answer"+dpi+".png"),ImageFormat.Png);
            }
            string text=File.ReadAllText("Tests/Fixtures/SoulStinger.txt");
            foreach(bool extra in new[]{false,true}){
                var item=Reader.Parse(text+(extra?"\nUnrecognised attack effect":""));
                var rows=Compare.All(state.Active,item);
                var advice=SmartLoot.Decide(state.Active,rows,state.PreferGold);
                using var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)!;
                using var sheet=new Sheet(96,Theme.Surface){W=440,Width=440,Height=362};
                Popup.Fill(sheet,rows[0],"",icon,state.Active,advice,"","");
                using var bitmap=new Bitmap(sheet.Width,sheet.Height);
                sheet.DrawToBitmap(bitmap,sheet.ClientRectangle);
                bitmap.Save(Path.Combine(folder,extra?"review.png":"soul.png"),ImageFormat.Png);
            }
            if(failed.Count>0)throw new Exception(string.Join(Environment.NewLine,failed));
        }catch(Exception ex){File.WriteAllText(Path.Combine(folder,"error.txt"),string.Join(Environment.NewLine,failed.Append(ex.ToString())));Environment.ExitCode=1;}
    }
    public static void Run(string output){
        string folder=Path.GetFullPath(output);Directory.CreateDirectory(folder);
        void Log(string text)=>File.AppendAllText(Path.Combine(folder,"verify.log"),text+Environment.NewLine);
        Application.ThreadException+=(_,e)=>Log("ERROR "+e.Exception);
        void Check(bool ok,string test){
            if(!ok)throw new Exception("FAIL "+test);
            Log("PASS "+test);
        }
        void Pump(int ms){
            var clock=Stopwatch.StartNew();
            do{Application.DoEvents();Thread.Sleep(15);}while(clock.ElapsedMilliseconds<ms);
        }
        void Shot(Form form,string name){
            Pump(160);
            using Bitmap bmp=new(form.Width,form.Height);
            form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
            bmp.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        void Stats(string text){
            using var process=Process.GetCurrentProcess();process.Refresh();
            Log(FormattableString.Invariant($"{text} working set {process.WorkingSet64/1048576d:F1} MiB, private bytes {process.PrivateMemorySize64/1048576d:F1} MiB"));
        }
        try{
            File.WriteAllText(Path.Combine(folder,"verify.log"),"Windows smoke test\n");
            string clip="";int reads=0;
            var s=new State{Seconds=3,ReplySeconds=3,ChatMode=false};
            using var app=new Session(new Store(folder),s,()=>{reads++;return clip;});
            app.Start(true);Pump(350);Stats("Cold tray");
            Check(app.Window==null,"tray start has no main UI");
            Log("Clipboard notifications: "+app.Capture.Listening+"  Mouse registration: "+app.Capture.TestMouseRegistration());
            Check(GameCopy.GameTitle("Path of Exile 2")&&!GameCopy.GameTitle("Path of Exile 2 - Chrome"),"foreground title filter");
            Check(KeySink.Allowed("Ctrl+Alt+I") && KeySink.Allowed("Ctrl+Alt+E") && !KeySink.Allowed("Ctrl+C") && !KeySink.Allowed("F12"),"shortcut rules");
            Log("Registration: "+app.KeyError+" win32="+KeySink.LastError+" allowed="+KeySink.Allowed(s.Inspect));
            if(app.KeyError==""){
                using var duplicate=new KeySink();Check(!duplicate.Bind(1,s.Inspect),"duplicate registration rejected");
            }
            app.Open();Pump(290);var home=app.Window!;
            Stats("Overview");Shot(home,"Overview");
            for(int j=1;j<Theme.Pages.Length;j++){home.Go(j);Shot(home,Theme.Pages[j].Replace(" ",""));}
            home.Go(2);
            s.Active.Level=19;
            clip="Item Class: Daggers\nRarity: Magic\nTest Dagger\n--------\nPhysical Damage: 7-16\nAttacks per Second: 1.55\n--------\nRequires: Level 12\n--------\nItem Level: 16\n--------\n10% increased Physical Damage";
            app.Inspect(false);app.Record(false);
            Check(s.Active.Gear.Count==1,"initial sync");
            clip=clip.Replace("7-16","14-37").Replace("Test Dagger","Sample Candidate")+"\n+10 to maximum Life";
            Pump(180);
            var active=GetForegroundWindow();
            app.Shortcut(1);VerifyUniversal.ConfirmFixture(app);Pump(200);
            Check(reads==2 && app.Overlay?.CanConfirm==true && app.Selected?.Slot=="Main I","single read per inspection and valid swap");
            var current=GetForegroundWindow();
            Log($"Foreground before={active}, after={current}, popup={app.Overlay!.Handle}, home={home.Handle}");
            Check(current!=app.Overlay.Handle,"popup is not foreground window");
            Check((GetWindowLong(app.Overlay!.Handle,-20)&0x08080020)==0x08080020,"noactivate, layered, transparent styles");
            Shot(app.Overlay!,"Overlay");Log($"Overlay {app.Overlay!.Size} at {app.Overlay.DeviceDpi} dpi");var panel=app.Overlay;
            var expanded=panel.Size;
            using(var target=panel.CaptureProgressFrame(1,1))
                Check(panel.Expanded && !panel.IsMorphing && expanded==target.Size && expanded.Width>=480 && Screen.FromControl(panel).WorkingArea.Contains(panel.Bounds),"expanded overlay fits the complete rendered layer");
            panel.ToggleDetails();Pump(70);
            Check(panel.IsMorphing && panel.Width<expanded.Width,"F8 collapse progresses before reversal");
            panel.ToggleDetails();Pump(300);
            Check(panel.Expanded && !panel.IsMorphing && panel.Size==expanded && GetForegroundWindow()!=panel.Handle,"F8 reversal restores bounds without focus");Shot(home,"Compare");
            int focusChanges=0;
            for(int i=0;i<10;i++){
                var before=GetForegroundWindow();
                app.Shortcut(1);VerifyUniversal.ConfirmFixture(app);Pump(130);
                if(before!=GetForegroundWindow()){
                    focusChanges++;
                    Log($"Foreground change destination: {Control.FromHandle(GetForegroundWindow())?.GetType().Name??"external or unmanaged"}");
                }
                Check(GetForegroundWindow()!=app.Overlay!.Dismiss?.Handle && (GetWindowLong(app.Overlay.Dismiss!.Handle,-20)&0x08000008)==0x08000008,"toolbar remains topmost without activating");
                if(GetForegroundWindow()==app.Overlay!.Handle)throw new Exception("Overlay took focus");
            }
            Log("Foreground changes on 10 repeats: "+focusChanges);
            Check(reads==12,"10 repeated manual handler calls produce exactly 10 more reads");
            app.Shortcut(2);Check(s.Active.At("Main I")!.Name=="Sample Candidate","record confirmed swap");
            clip="bogus";app.Inspect(true);Check(reads==13&&app.Selected==null,"invalid input clears stale candidate");
            var timeout=Stopwatch.StartNew();
            while(app.Overlay!=null && timeout.ElapsedMilliseconds<4300)Pump(32);
            Log($"Timeout check {timeout.ElapsedMilliseconds} ms, paused={app.Overlay?.Reading}, busy={app.Overlay?.Working}");
            Check(app.Overlay==null,"popup timed out");
            clip=s.Active.At("Main I")!.Raw;
            app.AutoInspect(new InventoryPoint(1190,150));
            Check(s.Active.Sources["Off I"]=="Slot copy" && reads==14,"slot copy without extra shortcut");
            Check(app.Selected?.Verdict=="WORN" && app.Selected.Build.Grade!="","slot copy retains assessment");
            Shot(app.Overlay!,"Worn");
            clip=clip.Replace("Sample Candidate","Second Sample");
            app.AutoInspect(new InventoryPoint(910,499));
            Check(s.Active.Gear.Count==2 && reads==15 && app.Selected!=null,"bag inspection does not equip");
            home.Go(9);Shot(home,"RecentLoot");
            Check(app.Recent.Count==3 && reads==15,"recent list deduplicated without clipboard reads");
            app.ApplyAutomatic("Off I",app.Selected!.Next,true);
            Check(app.Loot?.Action=="REVIEW" && app.Selected?.Verdict=="CHECK","inferred gear requires confirmation and never authorizes a swap");
            Check(s.Active.Sources["Off I"]=="Inferred" && app.Disk.Load().Active.At("Off I")!.Name=="Second Sample","inferred record persisted");
            home.Go(1);Shot(home,"Sync");
            app.UndoAutomatic();
            Check(app.Disk.Load().Active.At("Off I")!.Name=="Sample Candidate" && reads==15,"undo does not reread clipboard");
            app.Reset();
            home.Close();Pump(200);Check(app.Window==null && home.IsDisposed,"closed form disposed");
            if(File.Exists("work/backup012/profiles.json")){
                var copy=new Store("work/backup012").Load();
                using var sample=new Session(new Store(Path.Combine(folder,"example")),copy,()=>string.Empty);
                sample.Open(5);Pump(300);
                if(Environment.GetEnvironmentVariable("LENS_TEST_LOG")!=null){
                    Log("Starting local log discovery");sample.VerifyProgress();
                    for(int tries=0;tries<80&&sample.P.Progress==null;tries++)Pump(60);
                    Log(sample.ProgressLabel);Check(sample.P.Progress!=null&&sample.LastArea!="","auto-discovered PoE2 log with character and zone");
                    Check(sample.P.Level==0 && sample.P.Gear.Count==10,"no writes to original gear or level");
                    sample.Open(0);Shot(sample.Window!,"LiveOverview");
                    sample.Open(5);
                }
                Shot(sample.Window!,"DoctorProfile");
                sample.Open(1);Pump(300);Shot(sample.Window!,"RealEquipment");
                sample.Review("Main I");Shot(sample.Window!,"RealInspector");
                sample.Window!.Close();
            }
            using var p=Process.GetCurrentProcess();var cpu=p.TotalProcessorTime;
            using var loop=new ApplicationContext();
            using var idle=new System.Windows.Forms.Timer{Interval=5000};
            idle.Tick+=(_,_)=>loop.ExitThread();
            idle.Start();Application.Run(loop);
            p.Refresh();Log("5 s event loop CPU ms "+(p.TotalProcessorTime-cpu).TotalMilliseconds);
            Stats("After UI captures and close");
            Log("DONE");
        }catch(Exception ex){Log(ex.ToString());Environment.ExitCode=1;}
    }
}
#endif
