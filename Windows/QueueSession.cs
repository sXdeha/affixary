using System.Media;
namespace Lens;

internal sealed partial class Session {
    internal void SavePanelSettings(){
        if(testing)return;
        Save(false);
    }
    internal readonly SmartQueue Queue=new();

    readonly System.Windows.Forms.Timer delay=new();
    internal readonly List<LootReply> Replies=[];
    internal string BatchDraft="";
    internal int Backlog=>Queue.Waiting.Count;

    internal void RefreshChat(){if(!closing && Window?.Page==0)Window.RefreshPage();}
    internal void Enqueue(Item item){
        Haste.For(Haste.Moment);
        if(!item.Vendor && Queue.Count==0 && !Asking && TryCache([item]))return;
        if(!Configured || !AutoAsk || queueUnavailable){Status(queueUnavailable?Words.JournalError:Words.KeyInvalid,true,true);return;}
        if(item.Raw.Length>18000){Failure(Words.QueueFull);Status(Words.DraftTooLong,true,true);return;}
        // A decision model judges every item against the worn one, so the first copy leaves at once.
        // Copies made while it answers still travel together, see SmartQueue.Take.
        // The service was busy and asked for another copy. This is it, whichever of the waiting items it is.
        bool resumed=Queue.Held;
        if(resumed)Queue.Flush();
        var added=Queue.Add(item,Environment.TickCount64,S.BatchCompare && !Swift);
        if(added==SmartQueue.Added.Full){Failure(Words.QueueFull);Status("Queue full. Item copied only.",true,true);if(resumed)Schedule();return;}
        if(added==SmartQueue.Added.Duplicate){
            if(resumed)Status("Collecting gear",false);
            Acknowledge();RefreshChat();if(resumed)Schedule();return;
        }
        MotionClock.Mark("queued");
        Jot();
        if(!Queue.Paused && !Asking){
            Loading();
            // A question that leaves at once is on its way before the page could say that the item waits.
            string waits=item.Vendor?Words.VendorModeComparingDifferentSlots:"Collecting gear";
            if(Math.Max(nextSlot,Queue.Due)<=Environment.TickCount64){AskWarning=false;AskStatus=waits;}else Status(waits,false);
        }
        else if(Queue.Paused){
            Status(Words.PendingQueue,true,true);
        }
        else RefreshChat();
        MotionClock.Mark("card made");
        _=Follow();
        Schedule();
    }
    internal bool Swift=>DecisionModel.Is(S.ProviderId,Model);
    // The same item is already on its way. Without a sound or a panel the copy would look lost.
    void Acknowledge(){
        if(S.ReplySound)Chime.Confirm(LensCue.Known,testing?0:S.CrystalVolume);
        if(Asking || !Queue.Paused)Loading();
        // Nothing is sent before the player says so, and the sound alone would tell the opposite.
        else Status(Words.PendingQueue,true,true);
    }
    bool loadingDismissed;
    void Loading(){
        if(!S.ShowOverlay || Overlay is {IsAnswer:true,Leaving:false} or {IsLoading:true,Leaving:false})return;
        loadingDismissed=false;
        ShowResult(null,Popup.Pending);
        if(Overlay is Popup panel)panel.FormClosed+=(_,_)=>loadingDismissed=true;
    }
    long nextSlot;
    void Schedule(){
        delay.Stop();
        if(closing || !AutoAsk || Asking || Queue.Paused || Backlog==0)return;
        delay.Interval=(int)Math.Clamp(Math.Max(nextSlot,Queue.Due)-Environment.TickCount64,10,int.MaxValue);
        delay.Start();
    }
    internal void FlushQueue(){
        if(!AutoAsk || !Configured){Status(Words.ApiOff,false,true);return;}
        if(Queue.Paused && !Queue.Held && !testing && OdakDialog.Show(Words.ResumeConsent,"Affixary",MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        Queue.Flush();
        if(!Asking && Backlog>0){Status("Queue ready",false);Loading();}
        else RefreshChat();
        Schedule();
    }
    internal void ClearQueue(){
        var kept=Queue.Waiting.ToArray();
        Queue.ClearWaiting();delay.Stop();
        if(!Checkpoint()){
            // They are still on the disk and would come back later, so they stay in sight.
            foreach(var item in kept)Queue.Add(item,0,S.BatchCompare);
            Queue.PauseAfterSleep(false);KeepWaiting();RefreshChat();return;
        }
        if(!Asking)LastResult=Words.Ready;
        if(!Asking){
            if(Overlay?.IsLoading==true)Overlay.Close();
            Status("Waiting items cleared.",false);
        }
        else RefreshChat();
    }
    void PumpQueue(){
        delay.Stop();
        if(closing || !AutoAsk || Asking || Queue.Paused || Backlog==0)return;
        var items=Queue.Take(Environment.TickCount64,S.BatchCompare);
        if(items.Length==0){Schedule();return;}

        if(TryCache(items)){
            Queue.Finish(items,true,false);Checkpoint();Schedule();RefreshChat();return;
        }
        _=SendApi(items);
    }
    internal void BrowseRecent(){
        string build=ReviewLog.BuildKey(P);
        var recent=Reviews.Rows.Where(r=>r.Build==build).Take(12).Select(r=>r.Reply with{Archive=Words.History3+r.When.ToLocalTime().ToString("HH:mm")}).ToArray();
        if(recent.Length>0)ShowCards(recent,true);else Open(8);
    }
    internal void Replay(){
        if(Replies.Count>0)ShowCards(Replies,true);
        else if(AnswerText!="")ShowResult(null,"GPT  /  "+AnswerText);
    }
    internal void ShowCards(IEnumerable<LootReply> replies,bool replace=false,bool demo=false){
        if(!replace && Overlay is { IsAnswer:true,HasCards:true,Demo:false,Standalone:false,Leaving:false } current){
            current.Receive(replies);return;
        }
        bool pinned=Overlay is {Pinned:true,IsLoading:true};
        var waiting=Overlay;
        var panel=new Popup(this,null,"GPT  /  ",replies){Demo=demo};
        if(waiting is {IsLoading:true})panel.GrowFrom(waiting);
        Overlay=panel;
        panel.FormClosed+=(_,_)=>{if(Overlay==panel)Overlay=null;};
        if(pinned)panel.TogglePin();
        // The new panel covers the waiting one before that one goes, so nothing flashes between them.
        panel.Display();
        waiting?.Close();
    }
    internal void PublishReplies(LootReply[] rows){
        Replies.Clear();Replies.AddRange(rows);KeepQuestions();
        AnswerText=rows.Length==1?rows[0].Summary:Words.Items2(rows.Length)+string.Join(Environment.NewLine+Environment.NewLine,rows.Select(x=>x.Summary));
        if(S.ShowOverlay)ShowCards(rows);
        // A saved verdict answers a copy the player just made, so it sounds like a new one.
        if(S.ReplySound && rows[0].Cached)Chime.Confirm(LensCue.For(rows[0],ItemForDisplay(rows[0]),"").Id,testing?0:S.CrystalVolume);
        else if(S.ReplySound && !testing){
            if(!S.ShowOverlay)Chime.Play(LensCue.For(rows[0],ItemForDisplay(rows[0]),"").Id,S.CrystalVolume);
            else if(Overlay is {} panel && panel.Showing(rows[0]))Chime.Play(panel.SoundId,S.CrystalVolume,()=>!panel.IsDisposed&&panel.Showing(rows[0])&&!panel.Leaving,contactMs:panel.ContactMs);
        }
    }
}

internal static class Chime {
    static readonly Dictionary<(int,int), SoundPlayer> players=new();
    /// <summary>How loud the hand may sound in the window. The session answers with zero when sounds are off.</summary>
    internal static Func<int>? Level;
    static int ticket;
    static long last=-1000;
    static SoundPlayer Player(int id,int volume){
        lock(players){
            if(players.TryGetValue((id,volume),out var p))return p;
            byte[] data=Forge.Wav(id)??throw new IOException();
            for(int i=44;i<data.Length;i+=2)
                BitConverter.TryWriteBytes(data.AsSpan(i,2),(short)(BitConverter.ToInt16(data,i)*Math.Clamp(volume,0,100)/100));
            var player=new SoundPlayer(new MemoryStream(data));player.Load();
            return players[(id,volume)]=player;
        }
    }
    /// <summary>The sounds that are heard most are made before they are needed.</summary>
    internal static void Prepare(int volume){
        if(volume<=0)return;
        foreach(int id in new[]{Forge.Slot,Forge.Page,5,1,3,14,24,LensCue.Skill,Forge.Glass})
            try{Player(id,volume);}catch(Exception e) when(e is InvalidOperationException or IOException or System.Runtime.InteropServices.ExternalException){return;}
    }
    static long touched;
    /// <summary>A press in the window. It never sounds over a verdict.</summary>
    internal static void Touch(int id){
        int volume=Level?.Invoke()??0;
        if(volume<=0)return;
        long now=Environment.TickCount64;
        if(now-last<1500 || now-touched<40)return;
        touched=now;
        #if VERIFY_UI
        Touched++;
        #endif
        _=Task.Run(()=>{
            try{lock(gate)Player(id,volume).Play();}
            catch(Exception e) when(e is InvalidOperationException or IOException or System.Runtime.InteropServices.ExternalException){}
        });
    }
    #if VERIFY_UI
    internal static int Played,Touched;
    #endif
    static readonly object gate=new();
    // A copy the player made always sounds. Pressing again restarts the sound instead of dropping it.
    internal static void Confirm(int id,int volume){
        ticket++;
        #if VERIFY_UI
        Played++;
        #endif
        if(volume<=0||id==0)return;
        _=Task.Run(()=>{
            try{lock(gate)Player(id,volume).Play();}
            catch(Exception e) when(e is InvalidOperationException or IOException or System.Runtime.InteropServices.ExternalException){}
        });
        last=Environment.TickCount64;
    }
    internal static async void Play(int id,int volume,Func<bool>? visible=null,bool preview=false,int contactMs=86){
        int key=++ticket;
        if(volume<=0||id==0)return;
        try{
            var ready=Task.Run(()=>Player(id,volume));
            if(!preview && visible!=null)await Task.Delay(Math.Max(0,contactMs-Forge.LeadOf(id)));
            var player=await ready;
            // Two sounds at once are noise. The later one waits for the first instead of being dropped.
            if(!preview && 460-(Environment.TickCount64-last) is >0 and var rest)await Task.Delay((int)rest);
            if(ticket!=key||visible?.Invoke()==false)return;
            last=Environment.TickCount64;
            player.Play();
        }catch(Exception e) when(e is InvalidOperationException or IOException or System.Runtime.InteropServices.ExternalException){}
    }
}
