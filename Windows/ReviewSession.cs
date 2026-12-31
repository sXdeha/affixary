namespace Lens;
internal sealed partial class Session {
    internal ReviewLog Reviews;
    // Next to the profile, on this computer only.
    internal WrongCalls Wrong=>new(Path.GetDirectoryName(Disk.FilePath)!);
    ReviewLog LoadReviews(){Reviews?.Saved();return new(Path.GetDirectoryName(Disk.FilePath)!,P.MemoryId);}
    #if VERIFY_UI
    internal void TestReviews()=>Reviews=LoadReviews();
    #endif
    internal bool VendorMode;
    internal bool Reconnecting;
    internal long SentAt;
    internal string ElapsedLabel=>SentAt==0?"":$"{Math.Max(0,(Environment.TickCount64-SentAt)/1000)}"+Words.S;
    readonly List<Item> manualOffers=[];
    long lastOffer;
    bool draftVendor;
    internal void ToggleVendor(){
        if(!S.ChatMode)return;
        VendorMode=!VendorMode;
        manualOffers.Clear();
        Capture.Cancel();
        Status(VendorMode?Words.VendorModeOnTurnIt:Words.VendorModeOffComparingGear,false);
    }
    // The same switch from inside the game. The answer is a card, because the window is not in front.
    internal void VendorShortcut(){
        if(!S.ChatMode)return;
        ToggleVendor();
        if(!S.ShowOverlay || Overlay is {IsLoading:true})return;
        ShowGearNotice(new("","",null,P.Name,VendorMode?Words.VendorOnTitle:Words.VendorOffTitle,VendorMode?Words.VendorOnDetail(S.VendorKey):Words.VendorOffDetail,false,false,false){Plain=true,Cue=VendorMode?13:14});
    }
    string ComposeDraft(Item item,string? worn,bool collect){
        draftVendor=item.Vendor;
        if(!item.Vendor){
            manualOffers.Clear();
            if(worn!=null){currentDraft=null;return ChatDraft.Equipped(P,item,worn);}
            return PrepareEnvelope([item]);

        }
        if(AutoAsk)return PrepareEnvelope([item]);
        if(!collect && manualOffers.Count>0)return PrepareEnvelope(manualOffers.ToArray());
        long now=Environment.TickCount64;
        if(now-lastOffer>VendorOffer.QuietMs)manualOffers.Clear();
        lastOffer=now;
        if(!manualOffers.Any(x=>x.Raw==item.Raw)){
            if(manualOffers.Count>=VendorOffer.Limit || manualOffers.Sum(x=>x.Raw.Length)+item.Raw.Length>18000)
                manualOffers.Clear();
            manualOffers.Add(item);
        }
        return PrepareEnvelope(manualOffers.ToArray());
    }
    internal void ShowDoctor(){
        if(P.PlanPending){Open(5);return;}
        var summary=BuildHealth.Analyze(P);
        ShowCards([summary.Card()],true);
    }
    internal void ShowReview(ReviewEntry entry){
        bool old=entry.Build!=ReviewLog.BuildKey(P);
        ShowCards([entry.Reply with {Archive=(old?Words.OldBuild:Words.History2)+" · "+entry.When.ToLocalTime().ToString("dd.MM HH:mm")}],true);
    }
    internal bool TryLocal(Item item){
        var result=Evaluation.Facts(P,item);
        if(result==null)return false;
        Item[] items=[item];
        if(TryCache(items))return true;
        answeredDraft="";
        ReplyTime=DateTime.Now.ToString("HH:mm")+Words.Local2;
        if(Window?.QueueSelected!=true)Window?.SelectChatTab(0);
        bool stored=Reviews.Record(P,items,[result]);
        Complete(items,[result]);PublishReplies([result]);
        Status(stored?Words.LocalCheckCompleteNoMessage:Words.LocalResultReadyCouldNot,false,!stored);
        return true;
    }
    internal bool TryCache(Item[] items){
        var rows=Reviews.Find(P,items,S.ReplyLanguage,Route);
        if(rows.Length==0 && S.QuickChecks && items.Length==1 && Evaluation.Facts(P,items[0]) is LootReply fact &&
           Reviews.Find(P,items,S.ReplyLanguage).FirstOrDefault() is {Local:true} previous && previous.Verdict==fact.Verdict)
            rows=[fact with{Cached=true}];
        if(rows.Length==0 || !S.QuickChecks && rows.Any(r=>r.Local))return false;
        if(rows.Any(r=>!r.Local)){
            if(rows.Length!=items.Length || rows.Any(r=>r.Local || r.ProviderId!=Service.Id || r.Route!=Route ||
                r.RequestId!=rows[0].RequestId || !Guid.TryParseExact(r.RequestId,"N",out _)))return false;
            suggestions=items;suggestionsBuild=ReviewLog.BuildKey(P);
        }
        // A saved verdict also depends on the other finds. The model is asked again when a new one could change it.
        if(items is [{Vendor:false} one] && rows is [{Local:false,Certainty:not null} saved]){
            if(Pairing.Open(saved) || saved.With is {Later:false}){
                if(Pairing.Mark(Pairing.Find(P,one,Finds(one),Known))!=saved.Tried && (AutoAsk || saved.With!=null))return false;
            }else if(saved.Verdict=="TAK")rows=[saved with{With=Pairing.Later(P,one,saved.Slot,Finds(one),Known)}];
        }
        if(rows.Length==1 && rows[0].Local && Evaluation.Facts(P,items[0]) is LootReply local)
            rows=[local with{Cached=true}];
        // The most important changes come first, also in an answer that was kept by an older version.
        rows=[..rows.Select(r=>r.Candidate>0 && r.Candidate<=items.Length?ItemFacts.Reorder(P,items[r.Candidate-1],r) with{Out=Disposal.Again(r.Out,items[r.Candidate-1],S.PreferGold)}:r)];
        answeredDraft="";
        ReplyTime=DateTime.Now.ToString("HH:mm")+Words.Saved2;
        if(Window?.QueueSelected!=true)Window?.SelectChatTab(0);
        Complete(items,rows);PublishReplies(rows);
        Status(Words.CachedReplyNoNewMessage,false);
        return true;
    }
}
