namespace Lens;
internal sealed partial class Session {
    internal bool AutoAsk;
    internal string AskStatus=Words.ManualGuide;
    internal string AnswerText="",DraftName="",ReplyTime="",LastDiagnosticCode="";
    string answeredDraft="";
    internal bool Asking=>activeAsk!=null;
    internal bool AskWarning;
    internal void ClearConversation(){
        CancelAsk();ClearManual();questions.Clear();explanations.Clear();subjects.Clear();cachedBuild=null;AutoAsk=false;autoMenu.Checked=false;
        AskWarning=false;
        VendorMode=draftVendor=false;manualOffers.Clear();
        Replies.Clear();BatchDraft="";draftSlot=null;draftSequence=0;
        suggestions=[];answeredDraft=AnswerText=DraftName=ReplyTime=Draft=Original="";
        AskStatus=Words.ManualGuide;
    }
    readonly ToolStripMenuItem autoMenu=new(Words.English?"Auto-send":"Otomatik gönderim");
    CancellationTokenSource? activeAsk;
    SendGate? activeGate;
    void PowerChanged(object? sender,Microsoft.Win32.PowerModeChangedEventArgs change){
        if(change.Mode is not (Microsoft.Win32.PowerModes.Suspend or Microsoft.Win32.PowerModes.Resume))return;
        Volatile.Read(ref activeGate)?.Seal();
        try{if(!closing && dispatch.IsHandleCreated)dispatch.BeginInvoke((Action)PauseForSleep);}
        catch(InvalidOperationException){ }
    }
    internal void PauseForSleep()=>SuspendQueue(true);
    void SuspendQueue(bool sleep){
        CancelExplain();
        Capture.Cancel();
        if(!Asking && Queue.Count==0)return;
        delay.Stop();activeGate?.Seal();
        Queue.PauseAfterSleep(false);Checkpoint();
        activeGate?.Seal();activeGate=null;
        activeAsk?.Cancel();activeAsk=null;SentAt=0;Reconnecting=false;
        if(Overlay?.IsLoading==true)Overlay.Close();
        Retry=Words.NoResend;Connection=Words.NotTestedYet;
        if(sleep){Failure(Words.SleepWarning);Status(Words.SleepWarning,false,true);}
    }

    // Only remap known application status labels. Never search and replace in user text or a reply.
    string[] StatusLabels()=>[Words.ManualGuide,Words.ApiOn,Words.ApiOff,Words.KeyInvalid,Words.ApiSuccess,Words.StatsMode,Words.ApiReady,
        Words.ApiFailure(ApiError.Limit),Words.ApiFailure(ApiError.Access),Words.ApiFailure(ApiError.Busy),Words.ApiFailure(ApiError.Timeout),Words.ApiFailure(ApiError.Uncertain),Words.ApiFailure(ApiError.Format),
        Words.CopiedPrompt,Words.JournalError,Words.QueueSetAside,Words.PendingQueue,Words.SettingChanged,Words.OpenFailed,Words.CopyResponse,Words.NoAnswer,
        Words.NoCopyYet,Words.ClipboardBusy,Words.LastItemRead,Words.UnreadableCopy,Words.CouldNotCopyDraft,
        Words.NotTestedYet,Words.Connecting,Words.ConnectionVerified,Words.DraftPreserved,Words.ConnectionNotVerified,
        Words.ConnectionLost,Words.Failed,Words.Completed,Words.BuildChanged,Words.Waiting2,Words.Ready,Words.DraftReady,
        Words.None,Words.NoResend,Words.NotResent,Words.WaitingForResume,Words.Stopped,Words.SleepWarning,
        Words.ReplyNotVerified,Words.SendPaused,Words.ReplyMismatch,Words.ProfileSaveFailed,Words.CouldNotReadClipboard,
        Words.ClipboardOrItemText,Words.PreviousSubmissionUncertain,Words.QueueFull,Words.CouldNotReadTheReply,Words.ReplyReceivedCouldNotSave,
        Words.UnexpectedFault,Words.VendorModeOnTurnIt,Words.VendorModeOffComparingGear,Words.SendNotVerifiedCheckThe,Words.ReconnectingToChatGPT,Words.ReconnectingToReadTheReply];
    internal void LocaleChanged(){
        if(manual.Any(x=>x.Language!=S.ReplyLanguage))ClearManual();
        var old=StatusLabels();
        string cached=Words.Cached2,local=Words.Local3,classic=Words.Local;
        Words.Apply(S);
        var current=StatusLabels();
        string Label(string value){int index=Array.IndexOf(old,value);return index<0?value:current[index];}
        ClipboardState=Label(ClipboardState);Connection=Label(Connection);Retry=Label(Retry);
        LastResult=Label(LastResult);AskStatus=Label(AskStatus);
        int start=LastFailure.IndexOf("   ·   ",StringComparison.Ordinal);
        if(start>=0)LastFailure=LastFailure[..(start+7)]+Label(LastFailure[(start+7)..]);
        if(LastSuccess.EndsWith(classic,StringComparison.Ordinal))LastSuccess=LastSuccess[..^classic.Length]+Words.Local;
        else if(LastSuccess.LastIndexOf("   ·   ",StringComparison.Ordinal) is >0 and var end && int.TryParse(LastSuccess[(end+7)..].Split(' ')[0],out int count))
            LastSuccess=LastSuccess[..(end+7)].Replace(cached,Words.Cached2).Replace(local,Words.Local3)+Words.ItemCount(count);
        if(!Asking && Queue.Count==0 && !AskWarning){
            AskStatus=AutoAsk?Words.ApiOn:Words.ManualGuide;
            LastResult=Words.Ready;
        }
        // Never touch the system clipboard or a pending request to switch languages.
        if(!Asking && Original!="" && Draft!=""){
            var item=Reader.Parse(Original);item.Vendor=draftVendor;
            Draft=ComposeDraft(item,draftSlot,false);
            draftSequence=0;
        }
        if(Replies.Count>0)AnswerText=string.Join(Environment.NewLine+Environment.NewLine,Replies.Select(r=>r.Summary));
    }

    internal bool AsksFirst=>!DecisionModel.Is(Service.Id,Model);
    internal void ToggleAsk(){
        if(!AutoAsk){
            // The list of waiting items may have been held for a moment only.
            if(queueUnavailable)LoadRoute();
            if(!Configured || queueUnavailable){Status(queueUnavailable?Words.JournalError:Words.KeyInvalid,false,true);return;}
            // With the decision model the switch itself is the consent. Its cost and data use are written in Settings.
            if(!testing && AsksFirst && OdakDialog.Show(Words.ApiConfirm(Service.Label,Model),"Affixary",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        }
        // The choice stays. Setting up a service or pressing the switch turns sending on, only the switch turns it off for good.
        string before=S.AutoSend;
        S.AutoSend=AutoAsk?SendOff:Service.Id;playerOff=AutoAsk;
        if(S.AutoSend!=before && !Save()){if(playerOff)KeepOff(true);return;}
        if(!playerOff)KeepOff(false);
        if(AutoAsk)StopSending();else StartSending();
    }
    const string SendOff="off";
    // The player's press counts even when its save failed. Then the next save that works carries it.
    bool playerOff;
    internal void Consent()=>playerOff=false;
    // The profile could not be written, so the choice waits in a file of its own until it can. A restart reads it, see the constructor.
    const string OffFile="sending-off";
    bool offKept;
    void KeepOff(bool keep){
        if(!keep && !offKept)return;
        try{vault.Write(OffFile,keep?SendOff:null);offKept=keep;}
        catch(Exception e) when(PrivateStore.StorageError(e)){ }
    }
    void ReadOff(){
        // A file that cannot be read still says that the player pressed the switch.
        try{offKept=vault.Read<string>(OffFile)!=null;}
        catch(Exception e) when(PrivateStore.StorageError(e)){offKept=true;}
        playerOff=offKept;
    }
    void StartSending(){Capture.Cancel();AskWarning=false;SetSending(true);}
    internal void StopSending(bool show=true){
        if(!AutoAsk)return;
        SuspendQueue(false);
        Capture.Cancel();
        AskWarning=false;
        SetSending(false,show);
    }
    void SetSending(bool on,bool show=true){
        AutoAsk=on;
        autoMenu.Checked=on;
        AskStatus=on?Words.ApiOn:Words.ApiOff;
        if(on)Warm(Service.Id,Model);
        if(!show)return;
        if(Window?.Page==0)Window.RefreshPage();else Window?.SyncNavigation();
    }
    // With a service that is set up the application is meant to judge every copied item, so sending is on without another press.
    // A record from before this choice existed counts only for the decision model, whose switch never asked anything.
    // Items that were interrupted stay paused. Nothing is sent again by this.
    internal void ResumeSending(bool show=true){
        if(AutoAsk || playerOff || !Configured || queueUnavailable || !S.AutoCopy)return;
        if(string.IsNullOrEmpty(S.AutoSend)?AsksFirst:S.AutoSend!=Service.Id)return;
        bool warned=AskWarning;string status=AskStatus;
        SetSending(true,show);
        if(warned || Queue.Paused){AskWarning=warned;AskStatus=status;}
    }
    static bool warmed;
    // The first request of a session used to wait for its own code to be compiled. An invented item runs through
    // the same steps in the background instead. Nothing is sent and no record of the player is read.
    static void Warm(string provider,string model){
        if(warmed)return;
        warmed=true;
        _=Task.Run(async()=>{
            try{
                // The switch finishes its movement first.
                await Task.Delay(500);
                const string text="Item Class: Boots\nRarity: Rare\nWarm Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";
                var state=new State{ChatMode=true,UseApi=true,ProviderId=provider};
                var hero=state.Active;hero.Level=hero.SheetLevel=30;hero.Record("Boots",Reader.Parse(text));
                Item[] group=[Reader.Parse(text.Replace("+10","+20"))];
                var request=new UniversalRequest(hero,state,model,group);
                _=request.Prompt;_=request.Matches(hero,state,model);_=request.Mirror(hero,model,0,null);
                var rows=request.Read(hero,state,model,"{\"answers\":{\"decision\":{\"choice\":\"EQUIP\",\"probabilities\":{\"EQUIP\":0.9,\"KEEP\":0.1}}}}",out _,out _);
                if(rows.Length>0)_=DecisionModel.ExplainPrompt(hero,group[0],rows[0],state.ReplyLanguage);
                _=client.Value;
            }catch(Exception){ }
        });
    }
    internal void CancelAsk(){
        CancelExplain();
        delay.Stop();Queue.Reset();Reconnecting=false;SentAt=0;manualOffers.Clear();
        LastResult=Words.Ready;Retry=Words.None;
        if(Overlay?.IsLoading==true)Overlay.Close();
        activeGate?.Seal();activeGate=null;
        activeAsk?.Cancel();
        activeAsk=null;
    }
    void Status(string message,bool show=true,bool warning=false){
        AskWarning=warning;
        AskStatus=message;
        if(Window?.Page==0)Window.RefreshPage();
        if(show && S.ShowOverlay && Overlay?.IsAnswer!=true)ShowResult(null,FriendlyStatus(message));
    }
    internal bool OwnsRequest(long version,Guid owner,Item[]? group)=>
        version==Volatile.Read(ref memoryVersion) && owner==P.MemoryId &&
        (group==null || group.Length>0 && ReferenceEquals(group,Queue.Active));
    internal static bool CanReuseEditor(string? found,string? owned)=>found==null || owned!=null && found==owned;
    UniversalRequest? currentDraft;
    string? cachedBuild;
    internal bool CanImport=>!Api && S.ChatMode && manual.Count!=0;
    internal void OpenWeb(){
        #if VERIFY_UI
        if(testing){TestBrowse?.Invoke(Service.Home);return;}
        #endif
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Service.Home){UseShellExecute=true});}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException){Status(Words.OpenFailed,false,true);}
    }
    string PrepareEnvelope(Item[] group){
        string build=cachedBuild??=ReviewLog.BuildKey(P);
        if(!Api && S.ChatMode){
            currentDraft=RememberDraft(group,build);
        }else if(currentDraft?.Same(build,Route,S.ReplyLanguage,group)!=true)
            currentDraft=new(P,S,Model,group,snapshot:build,history:Reviews);
        return currentDraft.Prompt;
    }
    bool Accept(UniversalRequest request,string response,long elapsed)=>Accept(request,response,elapsed,out _);
    bool Accept(UniversalRequest request,string response,long elapsed,out string detail){
        var rows=request.Read(P,S,Model,response,out _,out detail);
        if(rows.Length==0)return false;
        LastDiagnosticCode="";
        return ApplyRows(request,rows,elapsed);
    }
    bool ApplyRows(UniversalRequest request,LootReply[] rows,long elapsed){
        if(elapsed>0)rows=rows.Select(x=>x with{Milliseconds=elapsed}).ToArray();
        bool saved=Reviews.Record(P,request.Items,rows);
        ReplyTime=TimeNow();
        if(Window?.QueueSelected!=true)Window?.SelectChatTab(0);
        suggestions=request.Items;suggestionsBuild=request.Build;
        Complete(request.Items,rows);PublishReplies(rows);
        if(ReferenceEquals(request,currentDraft))currentDraft=null;
        if(Api)Connection=Words.ApiSuccess;
        Status(saved?Words.ReplyReceived+rows[0].Name:Words.ReplyReceivedCouldNotSave,false,!saved);
        if(Window?.Page==8)Window.RefreshPage();
        return true;
    }

    // One POST per claimed group. No provider fallback, redirect, cookie jar or retry middleware.
    // Short idle timeout prevents reusing stale HTTP/2 connections dropped by provider edge servers.
    static readonly Lazy<HttpClient> client=new(()=>new HttpClient(new SocketsHttpHandler{
        AllowAutoRedirect=false,UseCookies=false,UseProxy=true,
        PooledConnectionLifetime=TimeSpan.FromMinutes(3),
        PooledConnectionIdleTimeout=TimeSpan.FromSeconds(15)
    }){Timeout=TimeSpan.FromMinutes(4)}); // Every request brings its own shorter limit.
    #if VERIFY_UI
    internal bool AcceptFixture(UniversalRequest request,string reply)=>Accept(request,reply,0);
    internal void FixtureKey()=>credentials=new(){Model="fixture",Secret="synthetic-test-token"};
    internal HttpClient? Simulation;
    internal Task SimulateRequest(Item[] items)=>SendApi(items);
    #endif
    // An explanation is a separate request after a click. It never touches the queue, the history or the decision.
    // The question is kept with the card, because gear and replies may change before the player asks.
    readonly Dictionary<(string,int),string> questions=new(),explanations=new();
    readonly Dictionary<(string,int),Item?[]> subjects=new();
    CancellationTokenSource? explaining;
    internal bool Explaining=>explaining!=null;
    internal LootReply? ExplainFor {get;private set;}
    internal string ExplainNote {get;private set;}="";
    static (string,int) ExplainKey(LootReply r)=>(r.RequestId??"",r.Candidate);
    internal string Explanation(LootReply r)=>explanations.GetValueOrDefault(ExplainKey(r),"");
    internal void TestExplain(LootReply r,string text)=>explanations[ExplainKey(r)]=text;
    internal bool Explainable(LootReply r)=>r.Certainty!=null && !r.NeedsGear && Configured && DecisionModel.Is(S.ProviderId,Model) &&
        questions.ContainsKey(ExplainKey(r)) && Explanation(r)=="";
    void KeepQuestions(){
        foreach(var r in Replies)
            if(r.Certainty!=null && !r.NeedsGear && !questions.ContainsKey(ExplainKey(r)) && ItemForDisplay(r) is Item item){
                if(questions.Count>=64){questions.Clear();explanations.Clear();subjects.Clear();}
                questions[ExplainKey(r)]=DecisionModel.ExplainPrompt(P,item,r,S.ReplyLanguage);
                subjects[ExplainKey(r)]=DecisionModel.About(P,item,r);
            }
    }
    void ShowExplain(){
        if(Window?.Page==0)Window.RefreshPage();
        Overlay?.RefreshExplanation();
    }
    void CancelExplain(){
        if(ExplainFor==null && explaining==null)return;
        explaining?.Cancel();explaining=null;ExplainFor=null;ExplainNote="";
        Overlay?.RefreshExplanation();
    }
    internal TimeSpan ExplainLimit=TimeSpan.FromSeconds(15);
    internal async Task Explain(LootReply r){
        if(Explaining || !Explainable(r) || credentials==null)return;
        ExplainFor=r;ExplainNote="";
        if(!AutoAsk){ExplainNote=Words.ExplainNeedsConsent;ShowExplain();return;}
        HttpClient transport;
        #if VERIFY_UI
        if(testing && Simulation==null)return;
        transport=Simulation??client.Value;
        #else
        transport=client.Value;
        #endif
        // Kept from the moment of the verdict, the gear may have changed since.
        var about=subjects.GetValueOrDefault(ExplainKey(r),[]);
        string text="",note=Words.ExplainFailed;
        using var job=new CancellationTokenSource(ExplainLimit);
        explaining=job;ShowExplain();
        try{
            var reply=await Service.Send(transport,DecisionModel.Explainer,credentials.Secret,questions[ExplainKey(r)],job.Token,prose:true);
            if(reply.Error==ApiError.None)text=DecisionModel.ReadExplanation(reply.Text,r.Obstacle,about);
            else note=Words.ExplainFailure(reply.Error);
        }catch(Exception){ }
        // Cancelled by a profile, provider or consent change.
        if(explaining!=job)return;
        explaining=null;
        if(text!="")explanations[ExplainKey(r)]=text;
        ExplainNote=text!=""?"":note;
        ShowExplain();
    }
    // Outlives a cleared conversation, so the same two items cannot get opposite answers.
    readonly PairMemory pairs=new();
    internal const int MirrorWait=8000;
    async Task SendApi(Item[] group){
        if(Asking || !AutoAsk || !Api || credentials==null || !ReferenceEquals(Queue.Active,group) || group.Length==0){
            Queue.Finish(group,false,false);Checkpoint();RefreshChat();return;
        }
        if(!Checkpoint())return;
        var selected=Service;
        long version=Volatile.Read(ref memoryVersion);
        using var job=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        activeAsk=job;
        var gate=new SendGate();Volatile.Write(ref activeGate,gate);
        bool success=false,rejectedServerSide=false,told=false;
        Connection=Words.Connecting;Retry=Words.None;
        SentAt=Environment.TickCount64;
        try{
            // Inside the guard: an item that cannot be put into words would otherwise keep the queue busy without an end.
            var request=new UniversalRequest(P,S,Model,group,history:Reviews){Pairs=pairs};
            BatchDraft=request.Prompt;
            if(!loadingDismissed)Loading();
            Status(Words.Evaluating2,false);
            if(!AutoAsk || !request.Matches(P,S,Model) || !gate.TryClaim())return;
            HttpClient transport;
            #if VERIFY_UI
            if(testing && Simulation==null)throw new InvalidOperationException();
            transport=Simulation??client.Value;
            #else
            transport=client.Value;
            #endif
            string model=Model,secret=credentials.Secret;
            var mirrors=new List<(int Index,string Slot,Task<TransportResult> Work)>();
            void Swapped(string? answer){
                for(int i=0;i<group.Length;i++)if(request.Mirror(P,model,i,answer) is var (slot,body))
                    mirrors.Add((i,slot,selected.Send(transport,model,secret,body,job.Token)));
            }
            Swapped(null);
            // The tier table is read while the model thinks, so the panel never waits for it.
            _=Task.Run(()=>{foreach(var item in request.Items)ModTiers.Of(item);});
            var response=await selected.Send(transport,model,secret,request.Prompt,job.Token);
            if(response.Error==ApiError.None && activeAsk==job && OwnsRequest(version,request.Owner,group) && request.Matches(P,S,Model)){
                Swapped(response.Text);
                // One wait for all of them. They are on their way together, and the player looks at a panel that still thinks.
                long until=Environment.TickCount64+MirrorWait;
                foreach(var (index,slot,work) in mirrors){
                    // A failed swapped question is not sent again. The card says it was judged from one side.
                    TransportResult back;
                    try{back=await work.WaitAsync(TimeSpan.FromMilliseconds(Math.Max(0,until-Environment.TickCount64)));}
                    catch(TimeoutException){back=new(ApiError.Timeout);}
                    if(activeAsk!=job || !OwnsRequest(version,request.Owner,group) || !request.Matches(P,S,Model))return;
                    if(back.Error==ApiError.None && P.At(slot) is Item worn && DecisionModel.Share(P,worn,slot,back.Text) is double share)request.Reverse[index]=share;
                    else if(back.Error!=ApiError.None)request.OneSided.Add(index);
                }
            }
            bool Mine()=>activeAsk==job && OwnsRequest(version,request.Owner,group) && request.Matches(P,S,Model);
            if(!Mine())return;
            if(response.Error==ApiError.None)await Pairing.Join(request,P,S,model,response.Text,Finds(group[0]),Known,body=>selected.Send(transport,model,secret,body,job.Token),Mine);
            if(!Mine())return;
            string detail=response.Detail;
            if(response.Error==ApiError.None)success=Accept(request,response.Text,Math.Max(1,Environment.TickCount64-SentAt),out detail);
            if(!success){
                rejectedServerSide=response.Error==ApiError.Busy;
                LastDiagnosticCode=detail;
                Connection=Words.ConnectionNotVerified;
                var why=Words.ApiFailure(response.Error==ApiError.None?ApiError.Format:response.Error);
                Failure(why);Status(why,false,true);told=true;
            }
        }catch(Exception){
            if(activeAsk==job){told=true;Connection=Words.ConnectionNotVerified;LastDiagnosticCode="local_exception";Failure(Words.ReplyNotVerified);Status(Words.ApiFailure(ApiError.Uncertain),false,true);}
        }finally{
            gate.Seal();
            job.Cancel();
            if(activeAsk==job){
                activeGate=null;activeAsk=null;SentAt=0;
                if(!success && !told)Connection=Words.NotTestedYet;
                if(version!=Volatile.Read(ref memoryVersion))Status(Words.BuildChanged,false,true);
                // The language, the model or the connection changed on the way. Nothing would say that the wait is over.
                else if(!success && !told)Status(Words.SettingChanged,false,true);
                // Uncertain submissions are quarantined. After an explicit 5xx Busy rejection the next Ctrl+C goes on without unlocking a frozen queue.
                if(rejectedServerSide)Queue.Refuse(group);else Queue.Finish(group,success,false);
                Queue.RemoveWorn(P);Checkpoint();
                nextSlot=Environment.TickCount64+(Swift?250:1200);
                if(!success){
                    Retry=Words.NoResend;
                    if(Overlay?.IsLoading==true)Overlay.Close();
                    if(S.ShowOverlay && Overlay==null)ShowResult(null,AskStatus);
                }
                loadingDismissed=false;Schedule();RefreshChat();
            }
        }
    }
}
