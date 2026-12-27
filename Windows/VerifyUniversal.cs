#if VERIFY_UI
using System.Net;
using System.Text.Json;
namespace Lens;
internal static class VerifyUniversal {
    sealed class Fake:HttpMessageHandler {
        public int Calls;
        public bool Delay;
        public HttpStatusCode Status=HttpStatusCode.TooManyRequests;
        public TaskCompletionSource<HttpResponseMessage> Pending=new();
        public string Payload="";
        // Answers the swapped question at once: the candidate there is the worn item.
        public bool Cancels;
        public string Worn="",Swapped="";public int Back;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token){
            string body=await message.Content!.ReadAsStringAsync();
            if(Worn!="" && body.Contains("\"questions\"") && body.LastIndexOf(Worn,StringComparison.Ordinal)>body.IndexOf("Candidate @1",StringComparison.Ordinal)){
                Back++;
                return Swapped==""?new(HttpStatusCode.TooManyRequests):new(HttpStatusCode.OK){Content=new StringContent(Swapped)};
            }
            Calls++;
            Payload=body;
            if(Delay)return Cancels?await Pending.Task.WaitAsync(token):await Pending.Task;
            return new HttpResponseMessage(Status);
        }
    }
    static void Wait(Task task){
        long until=Environment.TickCount64+5000;
        while(!task.IsCompleted && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(5);}
        if(!task.IsCompletedSuccessfully)throw new Exception("Test provider did not complete");
    }
    internal static string Response(string prompt,Item item,string slot,string decision){
        using var sample=JsonDocument.Parse(prompt[prompt.LastIndexOf("{\"id\":",StringComparison.Ordinal)..]);
        string id=sample.RootElement.GetProperty("id").GetString()!;
        return JsonSerializer.Serialize(new{id,items=new[]{new{n=1,name=item.Name,slot,decision,
            reason="Life increases on this slot.",gains="+10 Life",losses="-",conditions="-"}}});
    }
    // Exercise the real validation and rendering paths in the legacy interactive hotkey suite.
    internal static void ConfirmFixture(Session app){
        var fit=app.Selected!;
        var item=fit.Next;
        var request=new UniversalRequest(app.P,app.S,app.Model,[item],"test");
        if(!app.AcceptFixture(request,Response(request.Prompt,item,fit.Slot,"EQUIP")))throw new Exception("Fixture failed");
        if(app.Overlay is {Expanded:false} p)p.ToggleDetails();
    }
    // Decision model path: two sided verdict, explanation on click only, consent, and no effect on the decision.
    internal static void Decision(string folder,Action<bool,string> check,Action<Popup,string> shot,string lang){
        const string gear="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance\n10% increased Movement Speed";
        var item=Reader.Parse(gear.Replace("Old Trail","Storm Trail").Replace("+10","+60").Replace("+30%","+18%").Replace("10% inc","20% inc").Replace("Evasion Rating: 33","Quality: +12%\nEvasion Rating: 33"));
        var state=new State{ShowOverlay=false,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google",UiLanguage=lang,ReplyLanguage=lang};
        Words.Apply(state);
        state.Active.Level=state.Active.SheetLevel=48;state.Active.SheetAt=DateTimeOffset.UtcNow;state.Active.Totals["Fire res"]=100;
        state.Active.Record("Boots",Reader.Parse(gear));state.Active.SheetDerived=false;
        var fake=new Fake{Delay=true};
        using var client=new HttpClient(fake);
        using var app=new Session(new Store(Path.Combine(folder,"decision-"+Guid.NewGuid().ToString("N"))),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
        app.Capture.PreviewListening();
        check(app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false),"decision model is a valid saved choice "+lang);
        app.LoadRoute();app.Simulation=client;
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,$"ready-{lang}.png"),928,624,0,0);
        app.ToggleAsk();
        void Answer(string body)=>fake.Pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)});
        string Odds(double equip)=>JsonSerializer.Serialize(new{answers=new{decision=new{choice="EQUIP",probabilities=new{EQUIP=equip,KEEP=1-equip}}}});
        LootReply Ask(double equip,double? back=null,Item? other=null){
            fake.Worn=other==null?"Old Trail":"Storm Trail";fake.Swapped=back==-1?"":Odds(back??1-equip);
            fake.Pending=new();app.Queue.Add(other??item,0,false);
            var work=app.SimulateRequest(app.Queue.Take(1,false));
            Answer(Odds(equip));
            Wait(work);
            return app.Replies.Single();
        }
        string Told(string text)=>JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=JsonSerializer.Serialize(new{text})}}}}}});
        void Settle(Popup p){long until=Environment.TickCount64+700;while(Environment.TickCount64<until && (p.IsMorphing||p.IsSwapping)){Application.DoEvents();Thread.Sleep(5);}}
        var yes=Ask(.61);
        check(yes.Verdict=="TAK" && yes.Reason=="" && app.Confirmable(yes) && LensCue.For(yes,item,"").Text==(lang=="en"?"Equip":"Tak") && fake.Calls==1,"61 percent is a plain equip without a template sentence "+lang);
        app.ClearConversation();app.LoadRoute();app.P.Level++;app.P.SheetLevel++;app.ToggleAsk();
        var no=Ask(.3);
        check(no.Verdict=="KORU" && LensCue.For(no,item,"") is {Id:6} cue && cue.Text==(lang=="en"?"Salvage":"Salvage et"),"an item that is not worn shows the Salvage headline, icon and sound "+lang);
        check(LensCue.For(no with {Out=null},item,"") is {Id:3},"an item that is better but blocked stays a plain do not equip "+lang);
        foreach(var (way,trade,id) in new[]{("SALVAGE",false,6),("DISENCHANT",false,7),("SELL",false,2),("SALVAGE",true,13),("UPGRADE",false,26)}){
            var shown=no with {Out=new(way,way=="DISENCHANT"?"Regal Shard":way=="SELL"?"Gold":way=="UPGRADE"?"Exalted Orb, Armourer's Scrap":"12% Quality",trade)};
            check(LensCue.For(shown,item,"").Id==id && LensCue.For(shown with {Archive="history"},null,"").Id==id,way+" has its own cue on the card and in history "+lang);
            using var card=new Popup(app,null,"GPT  /  ",[shown]){TestOffscreen=true};
            card.Display();Settle(card);check(card.SoundId==id,way+" plays its own sound "+lang);
            shot(card,"out-"+way.ToLowerInvariant()+(trade?"-trade-":"-")+lang);card.Close();
        }
        check(LensCue.For(no with {Out=null,Worn=true},item,"").Id==14,"the worn item says so "+lang);
        check(no.Out?.Way=="SALVAGE" && no.Out.Note.Contains("12% Quality"),"the card names the quality the player may have missed "+lang);
        string history=JsonSerializer.Serialize(no);
        int calls=fake.Calls;
        string words=lang=="en"?"The lost Fire Resistance matters more than the extra Life here.":"Kaybedilen Fire Resistance, gelen Life ve Movement Speed artışından daha önemli.";
        using(var panel=new Popup(app,null,"GPT  /  ",app.Replies){TestOffscreen=true}){
            app.Overlay=panel;panel.Display();Settle(panel);
            check(!panel.Dismiss!.HasExplain,"the closed card does not ask for reasons "+lang);
            shot(panel,"reason-panel-"+lang);
            panel.ToggleDetails();Settle(panel);
            check(panel.Dismiss.HasExplain && panel.Bounds.Contains(panel.Dismiss.Bounds),"the open card has a clickable reason button and stays click-through above it "+lang);
            shot(panel,"reason-details-"+lang);
            fake.Pending=new();panel.Dismiss.TestExplain();
            check(app.Explaining && panel.Reading && fake.Calls==calls+1 && fake.Payload.Contains("\"thinkingLevel\":\"low\"") && !fake.Payload.Contains("synthetic-test-token"),"panel button sends one explanation request and holds the panel open "+lang);
            shot(panel,"reason-busy-"+lang);
            panel.Dismiss.TestExplain();
            check(fake.Calls==calls+1,"second click while writing sends nothing "+lang);
            Answer(Told(words+" You reach 90."));
            long until=Environment.TickCount64+5000;while(app.Explaining && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(5);}
            Settle(panel);
            check(app.Explanation(no)==words && !panel.ExplainRow && JsonSerializer.Serialize(app.Replies.Single())==history,"panel shows the reason without its own numbers and the decision is unchanged "+lang);
            shot(panel,"reason-shown-"+lang);
            panel.Close();app.Overlay=null;
        }
        using(var home=new Home(app,0)){
            home.Preview(Path.Combine(folder,$"explained-{lang}.png"),860,620,0,0);
            home.Preview(Path.Combine(folder,$"settings-decision-{lang}.png"),860,700,4,1);
        }
        app.ClearConversation();app.LoadRoute();app.P.Level++;app.P.SheetLevel++;app.ToggleAsk();
        var sure=Ask(.93);
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,$"decided-{lang}.png"),860,620,0,0);
        // Every page in compact view, at the window size it opens with and at the smallest one.
        state.CompactView=true;
        foreach(var (name,page,tab) in new[]{("home",0,0),("gear",1,0),("profile",3,0),("general",4,0),("ai",4,1),("panel",4,2),("game",4,3),("keys",4,4),("doctor",5,0),("build",7,0),("history",8,0),("session",9,0)})
            using(var home=new Home(app,0))home.Preview(Path.Combine(folder,$"small-{name}-{lang}.png"),700,540,page,tab);
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,$"small-min-{lang}.png"),644,400,0,0);
        state.CompactView=false;
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,$"wide-build-{lang}.png"),928,624,7,0);
        // The card keeps its question after the gear record changes.
        app.P.Record("Boots",item);
        fake.Pending=new();var failed=app.Explain(sure);Answer("{}");Wait(failed);
        check(app.ExplainNote!="" && app.Explainable(sure),"a failed explanation says so and can be asked again "+lang);
        // A silent provider ends the wait, says so without blaming the account, and the next press works.
        int silent=fake.Calls;
        fake.Cancels=true;fake.Pending=new();app.ExplainLimit=TimeSpan.FromMilliseconds(80);Wait(app.Explain(sure));
        check(!app.Explaining && fake.Calls==silent+1 && app.ExplainNote==Words.ExplainFailure(ApiError.Timeout) && app.ExplainNote!=Words.ApiFailure(ApiError.Timeout) && app.Explainable(sure),"a silent provider ends the wait and is not asked again by itself "+lang);
        fake.Cancels=false;app.ExplainLimit=TimeSpan.FromSeconds(15);
        fake.Pending=new();var busy=app.Explain(sure);fake.Pending.SetResult(new(HttpStatusCode.ServiceUnavailable));Wait(busy);
        check(app.ExplainNote==Words.ExplainFailure(ApiError.Busy) && app.Explainable(sure),"a busy provider leaves the button "+lang);
        int before=fake.Calls;
        app.ToggleAsk();app.Explain(sure).GetAwaiter().GetResult();
        check(fake.Calls==before && app.ExplainNote==Words.ExplainNeedsConsent,"explanation needs the same session consent "+lang);
        app.ToggleAsk();fake.Pending=new();var late=app.Explain(sure);
        app.ToggleAsk();Answer("{}");Wait(late);
        check(!app.Explaining && app.Explanation(sure)=="","turning sending off drops a late explanation "+lang);
        // Two mixed items, and the model favours whichever is worn. Swapping them must not repeat "do not equip".
        void Fresh(){app.ClearConversation();app.LoadRoute();if(!app.AutoAsk)app.ToggleAsk();}
        Fresh();app.P.Undo.Clear();app.P.Record("Boots",Reader.Parse(gear));app.P.Level++;app.P.SheetLevel=app.P.Level;app.P.SheetDerived=false;app.P.Totals["Fire res"]=140;
        int back=fake.Back;
        var first=Ask(.4,.3);
        check(first.Verdict=="TAK" && first.Certainty is >.549 and <.551 && fake.Back==back+1,"worn item wins both ways, so the one that wins more is worn "+lang);
        app.P.Record("Boots",item,true);Fresh();
        var second=Ask(.45,.3,Reader.Parse(gear));
        check(second.Verdict=="KORU" && second.Certainty is >.549 and <.551 && fake.Back==back+1,"after the swap and a cleared history the other item is not worn, without a second question "+lang);
        app.P.Level++;Fresh();
        var alone=Ask(.6,-1,Reader.Parse(gear));
        check(alone.Verdict=="TAK" && alone.Reason.Length>0,"a failed swapped question is not repeated and the card says so "+lang);
        // Four quick copies of worn gear are four sounds.
        state.ReplySound=true;state.ShowOverlay=true;int sounds=Chime.Played;
        for(int i=0;i<4;i++)app.ApplyAutomatic("Boots",Reader.Parse(gear),false);
        check(Chime.Played==sounds+4,"every copy of equipped gear sounds "+lang);
        app.Overlay?.Close();state.ReplySound=false;state.ShowOverlay=false;
    }
    internal static void Run(string folder,Action<bool,string> check){
        var dir=Path.Combine(folder,"universal-"+Guid.NewGuid().ToString("N"));
        var disk=new Store(dir);
        var state=new State{ShowOverlay=false,ChatMode=true,QuickChecks=false};
        var old="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life";
        string raw=old.Replace("Old Trail","Storm Trail").Replace("+10","+20");
        var item=Reader.Parse(raw);
        state.Active.Level=48;state.Active.Record("Boots",Reader.Parse(old));
        string clip=raw;
        using var app=new Session(disk,state,()=>clip);
        app.Capture.PreviewListening();app.AutoInspect(null);
        check(app.CanImport && !app.AutoAsk && !app.Api,"manual connection does not authorize API");
        app.AskWarning=false;app.AskStatus=Words.CopiedPrompt;
        using(var home=new Home(app,0))home.Preview(Path.Combine(folder,"import.png"),860,620,0,1);
        check(!app.Draft.Contains(app.P.MemoryId.ToString("N")[..10]) && !app.Draft.Contains("Build önerisi"),"request excludes persistent character ID and chat title");
        var answer=Response(app.Draft,item,"Boots","EQUIP");
        clip=answer.Replace("\"id\":\"","\"id\":\"0");
        check(!app.Import() && app.Replies.Count==0 && app.CanImport,"wrong id preserves valid draft");
        clip=answer.Replace("10 Life","99 Life");
        check(!app.Import() && app.CanImport,"contradictory flat stat gain is rejected");
        clip=answer;
        check(app.Import() && app.Replies.Single().Verdict=="TAK" && app.Confirmable(app.Replies.Single()),"manual JSON validated and bound to exact slot");
        check(!app.Import() && app.P.At("Boots")!.Name=="Old Trail","consumed answer cannot replay or equip");
        check(app.TryCache([item]) && app.Replies.Single().Cached,"identical request reuses verified answer");
        app.P.Level++;
        check(!app.Confirmable(app.Replies.Single()) && !app.TryCache([item]),"changed build blocks shortcut and reuse");
        app.P.Level--;
        app.ClearConversation();state.ProviderId="google";app.LoadRoute();
        check(!app.TryCache([item]) && !app.Import(),"provider switch isolates cache and discards prior envelope");
        const string token="synthetic-test-token";
        check(app.SaveCredential("google","model-test",token,false) && app.GetCredential("google")?.Secret==token &&
            app.GetCredential("openai")==null,"DPAPI current user roundtrip and provider isolation");
        disk.Save(state);
        check(!Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Any(p=>System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(p)).Contains(token)),
            "no plaintext token in settings, encrypted stores or review history");
        state.UseApi=true;app.LoadRoute();app.ToggleAsk();
        var fake=new Fake();
        using var client=new HttpClient(fake);
        app.Simulation=client;
        app.Queue.Add(item,0,false);var group=app.Queue.Take(1,false);
        Wait(app.SimulateRequest(group));
        check(fake.Calls==1 && !fake.Payload.Contains(token) && app.Queue.Paused && app.Queue.Count==1 &&
            app.Queue.Take(long.MaxValue,false).Length==0,"429 retains work, never retries automatically");
        using(var restart=new Session(disk,state,()=>clip)){
            check(restart.Queue.Paused && !restart.AutoAsk && restart.Queue.Waiting.Single().Raw==item.Raw,"restart restores encrypted work paused");
            restart.ClearConversation();state.ProviderId="anthropic";restart.LoadRoute();
            check(!restart.Configured && restart.Queue.Count==0,"another provider cannot drain pending group");
            state.ProviderId="google";
        }
        fake.Delay=true;app.Queue.Flush();group=app.Queue.Take(2,false);
        var operation=app.SimulateRequest(group);
        check(app.Asking && fake.Calls==2,"one explicit resume makes one new attempt");
        var delayed=Response(app.BatchDraft,item,"Boots","KEEP");
        var body=JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=delayed}}}}}});
        app.ClearConversation();state.ProviderId="openai";app.LoadRoute();
        fake.Pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)});
        Wait(operation);
        check(app.Replies.Count==0 && !app.AutoAsk && fake.Calls==2,"late callback excluded after switch without fallback");
        app.ClearConversation();state.ProviderId="google";app.LoadRoute();
        check(app.Queue.Paused && app.Queue.Count==1,"interrupted request remains with original provider");
        app.ClearQueue();app.ClearConversation();app.LoadRoute();
        app.TestBridge=true;state.ShowOverlay=true;
        app.ToggleAsk();app.Queue.Add(item,0,false);
        fake.Pending=new();var live=app.SimulateRequest(app.Queue.Take(2,false));
        var verified=Response(app.BatchDraft,item,"Boots","EQUIP");
        fake.Pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(
            JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=verified}}}}}}))});
        Wait(live);
        check(app.Queue.Count==0 && !app.Asking && app.Replies.Single().ProviderId=="google" && app.Confirmable(app.Replies.Single()),
            "simulated provider reply clears the correct group only");
        check(app.Window==null && app.Overlay is {IsAnswer:true,NativeVisible:true} && app.Connection==Words.ApiSuccess,"API success reaches the overlay without Home");
        app.Overlay!.Close();state.ShowOverlay=false;
        app.Enqueue(item);check(fake.Calls==3 && app.Queue.Count==0 && app.Replies.Single().Cached,"duplicate after API completion has zero new calls");
        state.Profiles.Add(new Profile{Name="Secondary"});app.SwitchProfile(1);
        check(app.AutoAsk && !app.CanImport && app.Replies.Count==0 && app.Queue.Count==0 && fake.Calls==3 && !app.TryCache([item]),"profile switch isolates queue and history, sending stays on because the player turned it on");
        app.ToggleAsk();app.SwitchProfile(0);
        check(!app.AutoAsk && state.AutoSend=="off" && fake.Calls==3,"sending that was turned off stays off with another character");
        // The reply language changes while an answer is on its way. The answer is not used and nothing says that it is still coming.
        app.ToggleAsk();app.P.Level++;string spoken=state.ReplyLanguage;
        fake.Delay=true;fake.Pending=new();app.Queue.Add(item,0,false);var foreign=app.SimulateRequest(app.Queue.Take(2,false));
        HttpResponseMessage Answered(string prompt,Item about)=>new(HttpStatusCode.OK){Content=new StringContent(
            JsonSerializer.Serialize(new{candidates=new[]{new{finishReason="STOP",content=new{parts=new[]{new{text=Response(prompt,about,"Boots","EQUIP")}}}}}}))};
        state.ReplyLanguage=spoken=="tr"?"en":"tr";app.LocaleChanged();
        fake.Pending.SetResult(Answered(app.BatchDraft,item));Wait(foreign);
        check(!app.Asking && app.Queue.Paused && app.Queue.Count==1 && app.Replies.Count==0 && app.AskWarning && app.AskStatus==Words.SettingChanged && app.Connection==Words.NotTestedYet,
            $"an answer in the former language ends the wait: {app.AskStatus} / {app.Connection}");
        state.ReplyLanguage=spoken;app.LocaleChanged();app.ClearQueue();app.StopSending();app.ToggleAsk();
        // The service turns one item away while another waits. Copying again, as the message says, judges both.
        bool Until(Func<bool> done,int wait=5000){long until=Environment.TickCount64+wait;while(!done() && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(5);}return done();}
        var second=Reader.Parse(raw.Replace("Storm Trail","Dusk Trail"));
        foreach(var copied in new[]{item,second}){
            app.P.Level++;app.ClearQueue();int sent=fake.Calls;
            fake.Pending=new();app.Queue.Add(item,0,false);var refused=app.SimulateRequest(app.Queue.Take(2,false));app.Enqueue(second);
            fake.Pending.SetResult(new(HttpStatusCode.ServiceUnavailable));Wait(refused);
            bool alone=!Until(()=>fake.Calls>sent+1,1600);
            check(app.AskStatus==Words.ApiFailure(ApiError.Busy) && alone,"a busy service is not asked again by itself");
            fake.Pending=new();app.Enqueue(copied);
            bool went=Until(()=>fake.Calls==sent+2);
            check(went && app.Asking && !app.Queue.Paused && !app.AskWarning,$"copying again goes on: {app.AskStatus}");
            if(!went){app.ClearQueue();continue;}
            bool one=fake.Payload.Contains("Storm Trail");var next=fake.Pending;fake.Pending=new();next.SetResult(Answered(app.BatchDraft,one?item:second));
            bool both=Until(()=>fake.Calls==sent+3);
            if(both){fake.Pending.SetResult(Answered(app.BatchDraft,one?second:item));Until(()=>!app.Asking);}
            check(both && app.Queue.Count==0 && app.Replies.Single().Name==(one?second:item).Name,"and both items get their answer");
        }
        app.StopSending();
        check(app.Queue.Count==0 && app.SaveCredential("google","","",true) && app.GetCredential("google")==null,"explicit queue and key removal persist");
    }
}
#endif
