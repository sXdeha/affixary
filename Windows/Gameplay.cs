namespace Lens;

internal sealed partial class Session {
    readonly Dictionary<Guid,LootSession> sessions=[];
    uint gameId;
    internal LootSession? Run {
        get{
            if(!S.TrackSession)return null;
            if(!sessions.TryGetValue(P.MemoryId,out var current))sessions[P.MemoryId]=current=new(P.MemoryId);
            return current;
        }
    }
    internal void NewRun(){
        sessions.Remove(P.MemoryId);
        if(Window?.Page==9)Window.RefreshPage();
    }
    internal void OnGame(uint process){
        if(gameId!=0 && gameId!=process){
            sessions.Clear();ClearConversation();LoadRoute();Reset();Recent.Clear();
            LastSuccess=LastFailure="";LastResult=Words.Ready;
            ResumeSending();
        }
        gameId=process;
    }
    internal void ApplyPreferences(){
        if(!S.TrackSession)sessions.Clear();
    }
    internal string LastSuccess="",LastFailure="",LastResult=Words.Ready,Connection=Words.NotTestedYet;
    internal string ClipboardState=Words.NoCopyYet;
    internal string Retry=Words.None;
    internal string Stage=>Queue.Paused?Words.Paused:Reconnecting?Words.Reconnecting2:Asking?Words.Evaluating2:
        Backlog>0?Words.Waiting2:LastResult;
    static string TimeNow()=>DateTime.Now.ToString("HH:mm:ss");
    internal void Failure(string code){
        LastFailure=TimeNow()+"   ·   "+code;LastResult=Words.Failed;
        Overlay?.Dismiss?.Invalidate();
    }
    void Complete(IReadOnlyList<Item> group,LootReply[] rows){
        if(rows.Length==0 || rows.Any(r=>r.Unreadable)){Failure(Words.ReplyMismatch);return;}
        Run?.Complete(group,rows);
        LastResult=Words.Completed;
        LastSuccess=TimeNow()+"   ·   "+rows[0].Source+"   ·   "+rows.Length+Words.Items;
        if(Window?.Page==9)Window.RefreshPage();
    }
    void InspectClassic(Item candidate){
        Run?.See(candidate);

        LastResult=Words.Completed;LastSuccess=TimeNow()+Words.Local;
        if(Window?.Page==9)Window.RefreshPage();
    }
    internal bool CanUndo=>P.Undo.FirstOrDefault() is AutoChange c && (Slots.Shared(c.Slot)||Slots.Set(c.Slot)==P.Set);
    internal string ClipboardLabel=>!Capture.Listening?Words.TrackingOff:ClipboardState;
    internal string QueueLabel=>Words.ActiveWaiting(Queue.Active.Length,Backlog)+(Queue.Paused?Words.Paused2:"");
}
