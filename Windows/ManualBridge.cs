using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Lens;

internal sealed partial class Session {
    [DllImport("user32.dll")]static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")]static extern bool ShowWindow(nint hwnd,int cmd);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(nint hwnd);
    // Focus an already-open provider desktop window without UI Automation, title matching, or keystrokes.
    static bool FocusDesktopApp(string providerId){
        string? processName=providerId switch{"openai"=>"ChatGPT","anthropic"=>"Claude",_=>null};
        if(processName==null)return false;
        foreach(var p in Process.GetProcessesByName(processName)){
            using(p){
                nint handle=p.MainWindowHandle;
                if(handle==0 || (!IsWindowVisible(handle) && !IsIconic(handle)))continue;
                if(IsIconic(handle))ShowWindow(handle,9);
                if(SetForegroundWindow(handle))return true;
            }
        }
        return false;
    }
    internal bool OpenChat(){
        #if VERIFY_UI
        if(testing){
            if(TestFocusDesktop?.Invoke(Service.Id)==true)return true;
            OpenWeb();return false;
        }
        #endif
        if(FocusDesktopApp(Service.Id))return true;
        OpenWeb();return false;
    }
    const int ManualLimit=16;
    readonly List<UniversalRequest> manual=[];
    readonly Queue<string> consumed=[];
    DraftReview? preview;
    internal IReadOnlyList<UniversalRequest> PendingDrafts=>manual;
    internal bool RetiredDraft {get;private set;}
    internal ReplyIssue LastIssue {get;private set;}
    void ClearManual(){
        manual.Clear();consumed.Clear();currentDraft=null;RetiredDraft=false;
        preview?.Close();preview=null;
        if(Overlay?.Bridge==true)Overlay.Close();
    }
    UniversalRequest RememberDraft(Item[] items,string build){
        RetiredDraft=false;
        string route=Route,language=S.ReplyLanguage;
        UniversalRequest? found=null;
        for(int i=0;i<manual.Count;i++){
            var pending=manual[i];
            if(pending.Owner!=P.MemoryId || !pending.Same(build,route,language,items))continue;
            found=pending;manual.RemoveAt(i);break;
        }
        found??=new(P,S,Model,items,snapshot:build,history:Reviews);
        if(manual.Count>=ManualLimit){manual.RemoveAt(manual.Count-1);RetiredDraft=true;}
        manual.Insert(0,found);
        preview?.RefreshList();
        return found;
    }
    bool ManualError(ReplyIssue issue){
        LastIssue=issue;
        string message=Words.ReplyProblem(issue);
        Failure(message);Status(message,false,true);
        if(S.ShowOverlay){
            if(Overlay is {Pinned:true,IsAnswer:true})tray.ShowBalloonTip(2200,"Affixary",message,ToolTipIcon.Warning);
            else ShowResult(null,message);
        }
        return false;
    }
    internal bool Import(bool returnToGame=false){
        if(!S.ChatMode || Api)return false;
        if(!CanImport)return ManualError(ReplyIssue.NoDraft);
        string body;
        try{body=read();}
        catch(System.Runtime.InteropServices.ExternalException){return ManualError(ReplyIssue.Clipboard);}
        var error=UniversalRequest.Identify(body,out var id);
        if(error!=ReplyIssue.None)return ManualError(error);
        if(consumed.Contains(id))return ManualError(ReplyIssue.Duplicate);
        var target=manual.Find(r=>r.Id==id);
        if(target==null)return ManualError(ReplyIssue.Unknown);
        var rows=target.Read(P,S,Model,body,out error);
        if(rows.Length==0)return ManualError(error);
        // Consume before publishing to make even a reentrant shortcut harmless.
        manual.Remove(target);consumed.Enqueue(id);
        while(consumed.Count>ManualLimit)consumed.Dequeue();
        LastIssue=ReplyIssue.None;
        preview?.Close();
        if(returnToGame && !testing)Capture.ReturnToGame();
        ApplyRows(target,rows,0);
        RefreshChat();
        return true;
    }
    uint CurrentSequence {
        get {
            #if VERIFY_UI
            if(testing && TestPaste!=null)return TestSequence;
            #endif
            return Capture.Sequence;
        }
    }
    internal bool ReadyToVisit=>currentDraft!=null && draftSequence!=0 && CurrentSequence==draftSequence;
    internal void VisitProvider(){
        if(Api || !S.ChatMode)return;
        if(!CanImport){ManualError(ReplyIssue.NoDraft);return;}
        if(!ReadyToVisit){
            ReviewDrafts(true);return;
        }
        OpenChat();
    }
    internal void ReviewDrafts(bool changed=false){
        if(!CanImport)return;
        if(preview is not {IsDisposed:false}){
            var view=new DraftReview(this,changed);
            preview=view;
            view.FormClosed+=(_,_)=>{if(preview==view)preview=null;};
            view.Show();
        }
        preview.Activate();
    }
    internal bool CopyPending(UniversalRequest request){
        if(!CanImport || !manual.Contains(request) || !request.Matches(P,S,Model))return false;
        try{
            Clipboard.SetText(request.Prompt,TextDataFormat.UnicodeText);
            if(ReferenceEquals(request,currentDraft))draftSequence=Capture.Sequence;
            return true;
        }catch(System.Runtime.InteropServices.ExternalException){return false;}
    }
}
