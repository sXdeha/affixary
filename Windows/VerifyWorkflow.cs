#if VERIFY_UI
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
namespace Lens;

internal sealed partial class Session {
    internal bool TestBridge;
    internal Func<string,bool>? TestPaste;
    internal Action<string>? TestBrowse;
    internal Func<string,bool>? TestFocusDesktop;
    internal uint TestSequence;
    [DllImport("user32.dll")]static extern nint SendMessage(nint h,uint msg,nint id,nint data);
    internal void DispatchRegistered(int id)=>SendMessage(sink.Handle,0x0312,id,0);
}

internal static class VerifyWorkflow {
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern nint CreateWindowStation(string name,uint flags,uint access,nint sa);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetProcessWindowStation(nint station);
    [DllImport("user32.dll")]static extern nint GetProcessWindowStation();
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern nint CreateDesktop(string name,nint device,nint mode,uint flags,uint access,nint sa);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetThreadDesktop(nint desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool GetUserObjectInformation(nint h,int kind,StringBuilder name,int bytes,out int needed);
    static string Name(){
        var name=new StringBuilder(256);
        if(!GetUserObjectInformation(GetProcessWindowStation(),2,name,512,out _))throw new System.ComponentModel.Win32Exception();
        return name.ToString();
    }
    const string old="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life";
    static string Sample(string name)=>old.Replace("Old Trail",name).Replace("+10","+20");
    static State Initial(){
        var state=new State{ChatMode=true,ShowOverlay=true,QuickChecks=true};
        state.Active.Level=48;state.Active.Record("Boots",Reader.Parse(old));
        return state;
    }
    static string Reply(string prompt,string item)=>VerifyUniversal.Response(prompt,Reader.Parse(Sample(item)),"Boots","EQUIP");
    // Separate process. Exit on any isolation failure, before attempting a clipboard write.
    internal static void Isolated(string file){
        try{
            File.WriteAllText(file,"");
            string target="AffixaryFixture"+Guid.NewGuid().ToString("N");
            string original=Name();
            var station=CreateWindowStation(target,0,0x02000000,0);
            if(station==0 || !SetProcessWindowStation(station))throw new System.ComponentModel.Win32Exception();
            var desktop=CreateDesktop("Hidden",0,0,0,0x02000000,0);
            if(desktop==0 || !SetThreadDesktop(desktop))throw new System.ComponentModel.Win32Exception();
            void Confirm(){if(Name()!=target || Name()==original)throw new Exception("Isolation unavailable");}
            Confirm();ApplicationConfiguration.Initialize();
            void Log(string s)=>File.AppendAllText(file,s+Environment.NewLine);
            Log("Private noninteractive Windows station and desktop verified");
            using var app=new Session(new Store(file+"."+Guid.NewGuid().ToString("N")),Initial(),()=>Clipboard.GetText()){TestBridge=true};
            bool bound=app.Bind();
            Log("RegisterHotKey="+bound);
            var times=new List<double>();
            for(int i=0;i<21;i++){
                string item="Trial Boots "+i,raw=Sample(item);
                Confirm();Clipboard.SetText(raw);
                app.AutoInspect(null);
                if(!app.Capture.Publish(app.Capture.Sequence,raw,app.Draft,false))throw new Exception("Cannot publish draft");
                string prompt=Clipboard.GetText();
                if(prompt!=app.Draft || app.Overlay?.Bridge!=true)throw new Exception("Draft mismatch");
                Confirm();string reply=Reply(prompt,item);Clipboard.SetText(reply);
                long start=Stopwatch.GetTimestamp();
                app.DispatchRegistered(3);
                var elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if(app.Replies.Single().Name!=item || app.Overlay?.IsAnswer!=true || app.Window!=null ||
                    app.Overlay.Dismiss==null || Clipboard.GetText()!=reply)throw new Exception("Reply or window mismatch "+app.LastIssue);
                if(i==0)Log(FormattableString.Invariant($"First import to hidden overlay ms={elapsed:F3}"));
                else times.Add(elapsed);
                app.Overlay.Close();Application.DoEvents();
            }
            times.Sort();
            Log(FormattableString.Invariant($"PASS 21 OS clipboard roundtrips. 20 warm imports ms p50={times[9]:F3} p95={times[18]:F3}"));
        }catch(Exception e){File.AppendAllText(file,e.ToString());Environment.ExitCode=1;}
    }
    static void Snapshot(Popup popup,string path){
        using var image=new Bitmap(popup.Width,popup.Height);
        popup.DrawToBitmap(image,popup.ClientRectangle);
        var tools=popup.Dismiss!;
        tools.DrawToBitmap(image,new Rectangle(tools.Left-popup.Left,tools.Top-popup.Top,tools.Width,tools.Height));
        image.Save(path);
    }
    internal static void SnapshotSheet(Form view,string path){
        // Render without showing a top-level dialog in the user's foreground.
        var sheet=view.Controls[0];
        view.Controls.Remove(sheet);
        try{
            sheet.CreateControl();
            using var shot=new Bitmap(sheet.Width,sheet.Height);
            sheet.DrawToBitmap(shot,sheet.ClientRectangle);shot.Save(path);
        }finally{view.Controls.Add(sheet);}
    }
    static void ExerciseSetup(string folder,Action<bool,string> check,string lang){
        Words.Apply(new State{UiLanguage=lang,ReplyLanguage=lang});
        int calls=0;
        using var view=new ApiSetup(Provider.Find(lang=="en"?"anthropic":"google")!,"","",(p,key,token)=>{
            calls++;
            return Task.FromResult(new ModelList(ApiError.None,["fixture-fast","fixture-base"]));
        });
        _=view.Handle;view.LayoutView();
        var controls=view.Controls[0].Controls;
        var field=controls.OfType<TextBox>().Single();
        var fetch=controls.OfType<ActionButton>().Single(x=>x.Text==Words.LoadModels);
        var use=controls.OfType<ActionButton>().Single(x=>x.Text==Words.ConfirmModel);
        var picker=controls.OfType<ChoiceList>().Single();
        check(calls==0 && !use.Enabled && field.UseSystemPasswordChar,"setup masks key and never probes account on opening "+lang);
        SnapshotSheet(view,Path.Combine(folder,"api-"+lang+".png"));
        field.Text="synthetic-credential";fetch.Exercise();
        check(calls==1 && picker.Items.Length==2 && !use.Enabled,"model request only after click "+lang);
        picker.Pick(1);
        check(use.Enabled && view.Key=="","model choice alone does not save or send "+lang);
        field.Text="another-credential";
        check(!use.Enabled && picker.Items.Length==0,"changing key invalidates prior models "+lang);
        fetch.Exercise();picker.Pick(0);use.Exercise();
        check(view.Model=="fixture-fast" && view.Key=="another-credential" && calls==2,"selected model returned without generation "+lang);
    }
    sealed class DelayedTransport:HttpMessageHandler {
        internal int Count;
        internal TaskCompletionSource<HttpResponseMessage> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            Count++;return Completion.Task;
        }
    }
    static void QueueToPanel(string folder,Provider provider,Action<bool,string> check){
        var fake=new DelayedTransport();
        using var transport=new HttpClient(fake);
        var s=Initial();s.ProviderId=provider.Id;s.UseApi=true;s.ReplySound=false;
        using var app=new Session(new Store(Path.Combine(folder,"auto-"+Guid.NewGuid().ToString("N"))),s,
            ()=>throw new Exception("Unexpected clipboard access")){TestBridge=true,Simulation=transport,TestSequence=42};
        app.Capture.PreviewListening();app.FixtureKey();
        var raw=Sample("Queue Steps");
        app.AutoInspect(null,42,raw);
        check(fake.Count==0 && app.Queue.Count==0 && !app.AutoAsk,provider.Label+" no automatic transmission before consent");
        app.ToggleAsk();
        app.AutoInspect(null,40,raw);
        check(fake.Count==0 && app.Queue.Count==0,provider.Label+" stale clipboard sequence does not queue");
        var clock=Stopwatch.StartNew();
        app.AutoInspect(null,42,raw);
        app.AutoInspect(null,42,raw);
        check(app.Queue.Count==1 && app.Overlay?.IsLoading==true,provider.Label+" one copy in Smart Queue, loading panel");
        void Until(Func<bool> ready){
            while(!ready() && clock.ElapsedMilliseconds<11000){Application.DoEvents();Thread.Sleep(2);}
            if(!ready())throw new Exception("Queue timeout "+provider.Label);
        }
        Until(()=>fake.Count==1);
        long sent=clock.ElapsedMilliseconds;
        string text=Reply(app.BatchDraft,"Queue Steps");
        object payload=provider.Id switch{
            "openai"=>new{status="completed",output=new[]{new{type="message",content=new[]{new{type="output_text",text}}}}},
            "anthropic"=>new{stop_reason="end_turn",content=new[]{new{type="text",text}}},
            _=>new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text}}}}}}
        };
        var response=new HttpResponseMessage(System.Net.HttpStatusCode.OK){
            Content=new StringContent(System.Text.Json.JsonSerializer.Serialize(payload))};
        long ready=clock.ElapsedMilliseconds;
        fake.Completion.SetResult(response);
        Until(()=>!app.Asking);
        long elapsed=clock.ElapsedMilliseconds;
        check(app.Overlay is {IsAnswer:true,NativeVisible:true} && app.Queue.Count==0 && app.Window==null &&
            app.Replies.Single().ProviderId==provider.Id && fake.Count==1 && app.P.At("Boots")?.Name=="Old Trail",
            provider.Label+" synthetic API native timer to overlay, no Home or equip");
        File.AppendAllText(Path.Combine(folder,"api-timing.txt"),$"{provider.Id} queueMs={sent} renderMs={elapsed-ready} totalMs={elapsed}\n");
    }
    static void DraftDelta(string folder,Action<bool,string> check,string language){
        var state=Initial();state.UiLanguage=language;Words.Apply(state);
        state.Active.Record("Boots",Reader.Parse(old.Replace("+10 to maximum Life","25% increased Movement Speed\n+48 to maximum Life\n+12 to Dexterity")));
        string copied=Sample("Second Steps").Replace("+20 to maximum Life","30% increased Movement Speed\n+31% to Cold Resistance\n+22% to Fire Resistance\n+18 to maximum Mana\n+20 to maximum Life\nSpecial steps leave frost");
        using var app=new Session(new Store(Path.Combine(folder,Guid.NewGuid().ToString("N"))),state,()=>copied){TestBridge=true};
        app.Capture.PreviewListening();app.TestPaste=prompt=>{copied=prompt;app.TestSequence++;return true;};
        app.AutoInspect(null);
        var rows=app.DraftComparison is {} r?Obsidian.Balanced(Obsidian.FromResult(r,99),3):[];
        check(rows.Count==3 && rows.Any(x=>x is {Positive:false,Label:"Life",Current:"48",Candidate:"20",Delta:"−28"}) && rows[0] is {Label:"Movement Speed",Delta:"+5%"} && rows.Any(x=>x is {Label:"Cold Resistance",Current:"0%",Delta:"+31%"}),
            language+" manual overlay keeps a loss among the local differences");
        Snapshot(app.Overlay!,Path.Combine(folder,"bridge-delta-"+language+".png"));
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,"draft-delta-"+language+".png"),928,700,0,1);
        state.Active.Record("Boots",null);
        check(app.DraftComparison==null,language+" no local difference without a recorded item");
        Words.Apply(Initial());
    }
    internal static void Run(string folder,Action<bool,string> check){
        File.WriteAllText(Path.Combine(folder,"api-timing.txt"),"");
        foreach(var provider in Provider.All)QueueToPanel(folder,provider,check);
        ExerciseSetup(folder,check,"en");ExerciseSetup(folder,check,"tr");
        string value=Sample("First Steps");
        var s=Initial();int reads=0;
        using var app=new Session(new Store(Path.Combine(folder,Guid.NewGuid().ToString("N"))),s,()=>{reads++;return value;}){TestBridge=true};
        app.Capture.PreviewListening();
        app.TestPaste=prompt=>{value=prompt;app.TestSequence++;return true;};
        app.AutoInspect(null);
        string first=app.Draft;
        Snapshot(app.Overlay!,Path.Combine(folder,"bridge-tr.png"));
        check(app.PendingDrafts.Count==1 && app.Overlay is {Bridge:true,HasCards:false} && app.Window==null,"copy opens manual overlay without Home");
        check(value==first,"draft is immediately available for pasting");
        check(app.DraftComparison is {Slot:"Boots",Current.Name:"Old Trail"} local && Obsidian.FromResult(local) is {Count:>0} shown &&
            shown.All(r=>!r.Label.EndsWith(" res") && r.Current!="—") && app.Replies.Count==0,"waiting draft shows the local difference without a verdict");
        DraftDelta(folder,check,"tr");DraftDelta(folder,check,"en");
        string site="";app.TestBrowse=url=>site=url;
        app.DispatchRegistered(4);
        check(site==app.Service.Home && !site.Contains(first) && value==first,"open hotkey passes only the provider homepage");
        string focused="";site="";
        app.TestFocusDesktop=id=>{focused=id;return id is "openai" or "anthropic";};
        app.DispatchRegistered(4);
        check(focused=="openai" && site=="" && value==first,"open hotkey focuses running ChatGPT Desktop without spawning browser tab");
        app.TestFocusDesktop=null;
        app.TestSequence++;
        check(!app.ReadyToVisit,"a newer clipboard requires draft review");
        value=Sample("First Steps");app.AutoInspect(null);
        check(app.Draft==first && app.PendingDrafts.Count==1,"identical pending draft reuses exact id");
        value=Sample("Second Steps");app.AutoInspect(null);var second=app.Draft;
        check(app.PendingDrafts.Count==2 && second!=first,"two manual drafts retained");
        using(var view=new DraftReview(app,false)){
            _=view.Handle;view.LayoutView();
            SnapshotSheet(view,Path.Combine(folder,"draft-review.png"));
        }
        Words.Apply(new State{UiLanguage="en",ReplyLanguage=s.ReplyLanguage});
        app.Overlay!.Relocate(new Rectangle(-21000,-21000,1920,1080));
        Snapshot(app.Overlay!,Path.Combine(folder,"bridge-en.png"));Words.Apply(s);
        value=Reply(first,"First Steps");app.DispatchRegistered(3);
        check(app.Replies.Single().Name=="First Steps" && app.PendingDrafts.Single().Prompt==second && app.Draft==second &&
            app.Window==null && app.Overlay?.IsAnswer==true && app.P.At("Boots")!.Name=="Old Trail","older reply routes correctly via WM_HOTKEY, no Home or equip");
        app.DispatchRegistered(3);
        check(app.LastIssue==ReplyIssue.Duplicate && app.Reviews.Rows.Count==1,"replay rejected before persistence");
        value=Reply(second,"Second Steps")[..^3];app.DispatchRegistered(3);
        check(app.LastIssue==ReplyIssue.Incomplete && app.CanImport,"truncated manual reply retains pending draft");
        value="irrelevant";app.DispatchRegistered(3);
        check(app.LastIssue==ReplyIssue.Format && app.CanImport,"unrelated text cannot satisfy import");
        value="Here is the evaluation:\r\n```json\r\n"+Reply(second,"Second Steps")+"\r\n```\r\n";app.DispatchRegistered(3);
        check(!app.CanImport && app.Reviews.Rows.Count==2 && app.Replies.Single().Name=="Second Steps","second reply completes independently even with prose wrapper");
        int before=reads;app.DispatchRegistered(3);
        check(reads==before && app.LastIssue==ReplyIssue.NoDraft,"nothing pending means no clipboard read");
        s.ShowOverlay=false;app.Overlay?.Close();
        for(int i=0;i<18;i++){value=Sample("Pending "+i);app.AutoInspect(null);}
        check(app.PendingDrafts.Count==16 && app.RetiredDraft,"pending history has a visible bounded eviction");
        var late=Reply(app.Draft,"Pending 17");
        app.P.Level++;app.CheckMemory();value=late;
        check(!app.Import() && app.Reviews.Rows.Count==2,"build update revokes even valid old identifiers");
        app.ClearConversation();s.ProviderId="anthropic";app.LoadRoute();
        check(!app.CanImport && app.P.Gear.Count==1,"provider change clears pending, keeps equipment");
        s.ShowOverlay=true;value=Sample("Click Steps");app.AutoInspect(null);
        value=Reply(app.Draft,"Click Steps");app.Overlay!.Dismiss!.TestClick(true,230);
        check(app.Replies.Single().Name=="Click Steps" && !app.CanImport && app.Overlay?.IsAnswer==true,
            "click on import in manual toolbar without a registered shortcut");
        // Vendor mode is switched from the game. Nothing that is worn, waiting or decided may move.
        string Kept()=>System.Text.Json.JsonSerializer.Serialize(new{app.P.Gear,app.P.Totals,app.Backlog,app.Reviews.Rows.Count,app.PendingDrafts});
        string kept=Kept();app.Overlay?.Close();
        foreach(bool on in new[]{true,false}){
            app.DispatchRegistered(5);
            check(app.VendorMode==on && Kept()==kept && app.Window==null,"the vendor key switches the mode and touches nothing else, on "+on);
            using var shot=app.Overlay!.TestPicture(144);shot.Save(Path.Combine(folder,"vendor-key-"+(on?"on":"off")+".png"));
            check(app.Overlay.Notice is {IsWarning:false,IsError:false} && app.Overlay.TestPainted.Any(t=>t.Equals(on?Words.VendorOnTitle:Words.VendorOffTitle,StringComparison.CurrentCultureIgnoreCase)) &&
                (!on || app.Overlay.TestPainted.Any(t=>t.Contains("F7"))),"a card tells which mode is on "+on+": "+string.Join(" | ",app.Overlay.TestPainted));
        }
        app.Overlay?.Close();s.ChatMode=false;app.DispatchRegistered(5);
        check(!app.VendorMode && app.Overlay==null,"without a chat there is no vendor mode to switch");s.ChatMode=true;
        var store=new Store(Path.Combine(folder,Guid.NewGuid().ToString("N")));
        var legacy=Initial();legacy.Inspect=legacy.ImportKey;
        store.Save(legacy);var loaded=store.Load();
        check(loaded.Inspect==legacy.Inspect && new[]{loaded.Inspect,loaded.Confirm,loaded.ImportKey,loaded.WebKey,loaded.VendorKey}.Distinct().Count()==5,
            "existing custom hotkeys survive default bridge collision");
    }
}
#endif

#if VERIFY_UI
internal static class DesktopTiming {
    // Native WM_HOTKEY handler and actual off-screen layered windows, no desktop clipboard access.
    internal static void Run(string folder){
        Directory.CreateDirectory(folder);
        var output=Path.Combine(folder,"workflow.txt");
        try{
            File.WriteAllText(output,"");
            string sample="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life";
            var data=new DataObject();
            var state=new State{ShowOverlay=true,ReplySound=false,ChatMode=true};
            state.Active.Level=48;state.Active.Record("Boots",Reader.Parse(sample));
            using var app=new Session(new Store(Path.Combine(folder,Guid.NewGuid().ToString("N"))),state,()=>data.GetText(TextDataFormat.UnicodeText)){TestBridge=true};
            void Log(string s)=>File.AppendAllText(output,s+Environment.NewLine);
            app.Capture.PreviewListening();
            app.TestPaste=prompt=>{data.SetText(prompt,TextDataFormat.UnicodeText);return true;};
            using(var sink=new KeySink()){
                bool ok=sink.Bind(3,state.ImportKey) && sink.Bind(4,state.WebKey);
                Log("Win32 registration "+ok+" error="+KeySink.LastError);
            }
            var prep=new List<double>();var imports=new List<double>();
            for(int i=0;i<=40;i++){
                string name="Trial Boots "+i,raw=sample.Replace("Old Trail",name).Replace("+10","+20");
                data.SetText(raw,TextDataFormat.UnicodeText);
                long t=Stopwatch.GetTimestamp();
                app.AutoInspect(null);
                var prepare=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                if(data.GetText(TextDataFormat.UnicodeText)!=app.Draft || app.Overlay?.Bridge!=true || app.Window!=null)throw new Exception("Home required");
                var answer=VerifyUniversal.Response(app.Draft,Reader.Parse(raw),"Boots","EQUIP");
                data.SetText(answer,TextDataFormat.UnicodeText);
                t=Stopwatch.GetTimestamp();
                app.DispatchRegistered(3);
                var import=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                if(app.Overlay is not {IsAnswer:true,NativeVisible:true} || app.Window!=null || app.Replies.Single().Name!=name ||
                    data.GetText(TextDataFormat.UnicodeText)!=answer || app.PendingDrafts.Count!=0)throw new Exception("Native result mismatch "+app.LastIssue);
                if(i>0){prep.Add(prepare);imports.Add(import);}
                else Log(FormattableString.Invariant($"first draft={prepare:F3} import={import:F3}"));
                app.Overlay.Close();Application.DoEvents();
            }
            prep.Sort();imports.Sort();
            Log(FormattableString.Invariant($"PASS 40 warm trials draft50={prep[19]:F3} draft95={prep[37]:F3} import50={imports[19]:F3} import95={imports[37]:F3}"));
        }catch(Exception ex){File.AppendAllText(output,ex.ToString());Environment.ExitCode=1;}
    }
}
#endif
