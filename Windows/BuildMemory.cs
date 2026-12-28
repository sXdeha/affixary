namespace Lens;
internal sealed partial class Session {
    string memorySnapshot;
    long memoryVersion;
    string? draftSlot;
    uint draftSequence;
    internal bool PersistMemory()=>Save(false);
    internal bool ObserveGem(string text){
        if(!S.AutoTrack || Gem.Read(text) is not Gem gem)return false;
        Capture.Cancel();
        bool held=P.Skills.Contains(gem);
        P.Observe(gem,!Gem.Offered(text));
        bool tracked=P.Skills.Contains(gem);
        // The key that confirms a swap also adds this gem, so nobody has to look for the right page.
        copiedGem=tracked?null:gem;copiedAt=Environment.TickCount64;
        if(!PersistMemory())return true;
        // An answer that waits belongs to the build before this copy. The same gem once more changes nothing a shown verdict says.
        CheckMemory(held);
        Status(tracked?held?Words.GemAlreadyTracked:Words.GemUpdated:Words.GemCopiedAddItIn,false);
        if(Window?.Page is 7 or 12)Window.RefreshPage();
        if(S.ShowOverlay && Overlay is not ({IsAnswer:true} or {IsLoading:true}))
            ShowGearNotice(new("",gem.Name,null,P.Name,tracked?held?Words.GemKnownTitle:Words.GemUpdatedTitle:Words.GemCopiedTitle,
                tracked?held?Words.GemKnownDetail(gem.Requirements):Words.GemUpdatedDetail(gem.Requirements):
                    P.Skills.Find(s=>s.Name.Equals(gem.Name,StringComparison.OrdinalIgnoreCase)) is Gem kept?Words.GemLowerDetail(kept.Level,S.Confirm):Words.GemNewDetail(S.Confirm),
                false,false,held){Context=Words.GemContext(gem.Level),Cue=tracked?held?14:24:16,Stone=gem.Requirements});
        return true;
    }
    Gem? copiedGem;
    long copiedAt;
    // Only a gem that was copied a moment ago, and only by the player's own press.
    internal void AddCopiedGem(){
        if(copiedGem is not Gem gem || Environment.TickCount64-copiedAt>60000)return;
        copiedGem=null;
        P.Track(gem);
        if(P.SelectedSkill=="")P.PrimarySkill="";
        if(!Save())return;
        CheckMemory();
        Status(Words.GemUpdated,false);
        if(Window?.Page is 7 or 12)Window.RefreshPage();
        if(S.ShowOverlay)ShowGearNotice(new("",gem.Name,null,P.Name,Words.GemAddedTitle,Words.GemUpdatedDetail(gem.Requirements),false,false,false){Context=Words.GemContext(gem.Level),Cue=24,Stone=gem.Requirements});
    }
    internal void CheckMemory(bool keep=false){
        var fresh=LiveBuild.Signature(P);
        if(memorySnapshot==fresh)return;
        Interlocked.Increment(ref memoryVersion);
        cachedBuild=null;ClearManual();
        memorySnapshot=fresh;
        bool hadReply=AnswerText!="";BatchDraft="";
        if(!keep){
            Replies.Clear();
            suggestions=[];answeredDraft=ReplyTime=AnswerText="";
            if(Overlay is {IsAnswer:true,Demo:false})Overlay.Close();
        }
        int removed=Queue.RemoveWorn(P);
        if(removed>0)Checkpoint();
        if(Backlog==0 && !Asking){
            delay.Stop();
            if(Overlay?.IsLoading==true)Overlay.Close();
        }
        if(Original!="" && Draft!=""){
            string previous=Draft;
            var item=Reader.Parse(Original);
            item.Vendor=draftVendor;
            bool Confirmed(string s)=>P.Gear.GetValueOrDefault(s)==item.Raw && P.Sources.GetValueOrDefault(s)!=AutoGear.Drop;
            if(draftSlot!=null && (!Confirmed(draftSlot) || !LiveBuild.SlotsFor(P).Contains(draftSlot)))draftSlot=null;
            if(!draftVendor)draftSlot??=LiveBuild.SlotsFor(P).FirstOrDefault(Confirmed);
            Draft=ComposeDraft(item,draftSlot,false);
            // Only replace an unchanged draft still owned by this session.
            if(!testing && draftSequence!=0 && Capture.Sequence==draftSequence){
                try{
                    draftSequence=read()==previous && Capture.Publish(draftSequence,previous,Draft,false)?Capture.Sequence:0;
                }catch(System.Runtime.InteropServices.ExternalException){draftSequence=0;}
            }
        }
        if(Asking)Status("Build changed. Waiting for the previous request to finish.",false,true);
        else if(removed>0 || hadReply || Draft!=""){
            Status(removed>0?"Equipped item removed from waiting list.":"Build updated. Previous results cleared.",false);
        }
    }
    internal void SwitchProfile(int index){
        if(index<0 || index>=S.Profiles.Count || Answer())return;
        bool sending=AutoAsk;StopSending(false);
        ClearConversation();Reset();Recent.Clear();S.Index=index;copiedGem=null;
        LastSuccess=LastFailure="";LastResult=Words.Ready;Retry=Words.None;
        Reviews=LoadReviews();LoadRoute();
        memorySnapshot=LiveBuild.Signature(P);
        Interlocked.Increment(ref memoryVersion);
        if(!Save()){stoppedBySave|=sending;return;}
        LinkProgress();ResumeSending(false);
        if(Window!=null){Window.SelectChatTab(0);Window.Go(0);}
    }
    internal void SaveSkills(){
        if(P.SelectedSkill=="")P.PrimarySkill="";
        if(!Save())return;
        CheckMemory();
        ShowBuild();
    }
    // Skills and Guide have a page of their own. A press there stays there.
    void ShowBuild(){if(Window?.Page is 12 or 13)Window.RefreshPage();else Window?.Go(7);}
    internal bool SaveTargetBuild(BuildBlueprint? blueprint){
        if(blueprint!=null){
            if(!blueprint.Normalize(out _))return false;
            blueprint.Verified=true;
            P.TargetBuild=blueprint;
        }else{
            P.TargetBuild=null;
        }
        if(!Save())return false;
        CheckMemory();
        ShowBuild();
        return true;
    }
    static readonly Lazy<HttpClient> guideClient=new(()=>new HttpClient(new SocketsHttpHandler{
        AllowAutoRedirect=false,UseCookies=false,UseProxy=true,PooledConnectionLifetime=TimeSpan.FromMinutes(3)
    }){Timeout=TimeSpan.FromSeconds(15)});
    internal Task<GuideFetchResult> FetchGuideAsync(string url,CancellationToken token)=>
        BuildGuide.FetchAsync(guideClient.Value,url,token);
    internal async Task<(TransportResult Transport,BlueprintParseResult? Parsed)> AnalyzeGuideAsync(BlueprintPrompt.Request request,string sourceKind,string sourceUrl,CancellationToken token){
        if(!Api || !Configured || credentials==null)return (new(ApiError.Configuration),null);
        #if VERIFY_UI
        var http=Simulation??client.Value;
        #else
        var http=client.Value;
        #endif
        // The decision model only picks between answers, so another one reads the guide. A model the player chose reads it itself.
        bool picks=DecisionModel.Is(S.ProviderId,credentials.Model);
        var result=await Service.Send(http,picks?DecisionModel.GuideReader:credentials.Model,credentials.Secret,request.Prompt,token,prose:picks,effort:DecisionModel.GuideEffort);
        if(result.Error!=ApiError.None)return (result,null);
        var parsed=BlueprintPrompt.Parse(request.Id,result.Text,sourceKind,sourceUrl,Service.Label,P);
        return (result,parsed);
    }
    #if VERIFY_UI
    internal long MemoryVersion=>Volatile.Read(ref memoryVersion);
    #endif
}
