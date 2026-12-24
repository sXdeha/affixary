#if VERIFY_UI
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;
namespace Lens;
// 1.14.0. Vendor search, Resistances after a swap, modifier tiers and the build code, on real windows. A session under test keeps copied text to itself, so the clipboard stays as it is.
internal static class VerifyTools {
    static string Gear(string kind,string name,string shown,string mods)=>$"Item Class: {kind}\nRarity: Rare\n{name}\nTest Base\n--------\n{shown}\n--------\nItem Level: 82\n--------\n{mods}";
    internal static void Run(string folder,Action<bool,string> check){
        foreach(string lang in new[]{"tr","en"}){
            string dir=Path.Combine(folder,"tools-"+Guid.NewGuid().ToString("N"));
            using(var app=Showcase.Make(dir)){
                app.S.UiLanguage=app.S.ReplyLanguage=lang;Words.Apply(app.S);
                var p=app.P;
                Search(folder,app,check,lang);
                var gloves=Reader.Parse(Gear("Gloves","Ember Grip","Evasion Rating: 120","+44% to Fire Resistance\n+4% to Cold Resistance\n+31 to maximum Life"));
                var junk=Reader.Parse(Gear("Rings","Lost Loop","Quality: +0%","+44% to Fire Resistance\n+43% to Lightning Resistance\n+9 to Strength"));
                LootReply Card(Item item,string slot,string verdict,int at)=>new(item.Name,verdict,"","+44% Fire Resistance, +31 Life","10% Attack Speed"){Slot=slot,Candidate=at,RequestId=Guid.NewGuid().ToString("N"),Route=app.Route,Milliseconds=500,Certainty=.86};
                var take=Card(gloves,"Gloves","TAK",1);
                var leave=Card(junk,"Ring R","KORU",2) with{Out=Disposal.For(junk,true,false)};
                app.TestSuggest([gloves,junk],[take,leave]);
                Decision(folder,app,check,lang,take,leave);
                Sense(folder,app,check,lang);
                Guards(folder,app,check,lang);
                Code(folder,app,check,lang);
            }
        }
    }
    static void Search(string folder,Session app,Action<bool,string> check,string lang){
        using(var home=new Home(app,5)){
            home.TestSize(1010,680);home.TestOpen(5);
            var button=home.TestBody.Controls.OfType<ActionButton>().Single(b=>b.AccessibleName==Words.SearchCopy);
            check(button.Kind=="primary" && home.TestBody.Controls.OfType<ActionButton>().Count(b=>b.Kind=="primary")==1,"the gaps page has one main button "+lang);
            var want=VendorSearch.For(app.P,BuildHealth.Analyze(app.P))!;
            check(home.TestBody.Painted.Contains(Words.SearchWants(want.Wants)),"it says what will light up "+lang);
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
        foreach(var (card,name) in new[]{(take,"take"),(leave,"leave")}){
            foreach(bool open in new[]{false,true}){
                using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
                pop.TestPicture(96).Dispose();if(pop.Expanded!=open)pop.ToggleDetails();
                using var shot=pop.TestPicture(open?120:96);
                shot.Save(Path.Combine(folder,$"tools-panel-{name}-{(open?"open":"small")}-{lang}.png"),ImageFormat.Png);
                var seen=pop.TestPainted;
                if(card==take)check(seen.Contains("62% → 106%") && seen.Contains(Words.AfterSwap),"the panel shows the Resistance after the swap "+lang+open);
                if(card==leave)check(seen.Contains(Words.TopRolls(ModTiers.Strong(app.ItemForDisplay(leave)!))),"the panel names the top rolls "+lang+open);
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
            using var shot=pop.TestPicture(120);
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
        app.TestSuggest([helm,coat],[grow,spirit]);
        foreach(var (card,name) in new[]{(grow,"upgrade"),(spirit,"spirit")}){
            using var pop=new Popup(app,null,"GPT  /  ",[card]){TestOffscreen=true};
            pop.TestPicture(96).Dispose();
            using var shot=pop.TestPicture(120);
            shot.Save(Path.Combine(folder,$"tools-panel-{name}-{lang}.png"),ImageFormat.Png);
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
