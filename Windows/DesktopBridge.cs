using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using A=System.Windows.Automation.AutomationElement;
using CT=System.Windows.Automation.ControlType;
namespace Lens;

// All cross-process calls run on a worker. Never foreground a window or issue keystrokes.
internal sealed class DesktopBridge {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFamilyName(nint process,ref uint length,StringBuilder name);
    static IEnumerable<nint> Windows(){
        foreach(var p in Process.GetProcessesByName("ChatGPT")){
            using(p){
                if(p.MainWindowHandle==0)continue;
                var family=new StringBuilder(256);
                uint length=256;
                if(GetPackageFamilyName(p.Handle,ref length,family)==0 && family.ToString()=="OpenAI.Codex_2p2nqsd0c76g0")
                    yield return p.MainWindowHandle;
            }
        }
    }
    static A[] Find(A root,CT type,string? name=null){
        Condition c=new PropertyCondition(A.ControlTypeProperty,type);
        if(name!=null)c=new AndCondition(c,new PropertyCondition(A.NameProperty,name));
        return root.FindAll(TreeScope.Descendants,c).Cast<A>().ToArray();
    }
    static bool Target(A doc)=>DesktopAsk.Target(doc.Current.Name,
        Find(doc,CT.Text,DesktopAsk.Title).Any(e=>!e.Current.IsOffscreen),
        Find(doc,CT.Image,"Project: Affixary").Any(e=>!e.Current.IsOffscreen));
    readonly A doc;
    
    static (ValuePattern Value,A Composer) Editor(A doc){
        var edits=Find(doc,CT.Edit).Where(e=>e.Current.IsEnabled && !e.Current.IsOffscreen &&
            e.Current.Name is "Work with ChatGPT" or "Ask ChatGPT" or "Message ChatGPT" or "ChatGPT’ye sor" or "ChatGPT ile çalış").ToArray();
        if(edits.Length!=1 || !edits[0].TryGetCurrentPattern(ValuePattern.Pattern,out object vp) || ((ValuePattern)vp).Current.IsReadOnly)
            throw new Unavailable("ChatGPT editor unavailable",true);
        var parent=TreeWalker.ControlViewWalker.GetParent(edits[0]);
        // Find the smallest composer instead of treating past turns as editor controls.
        for(int depth=0;depth<5 && parent!=null && !A.Equals(parent,doc);depth++){
            if(Find(parent,CT.Button).Any(b=>!b.Current.IsOffscreen && b.Current.Name is "Add files and more" or "Dosya ekle ve daha fazlası"))
                return ((ValuePattern)vp,parent);
            parent=TreeWalker.ControlViewWalker.GetParent(parent);
        }
        return ((ValuePattern)vp,doc);
    }
    ValuePattern value=null!;
    A composer=null!;
    readonly string? pending;
    internal string? Pending=>pending;
    public DesktopBridge(string? draft,bool readOnly=false){
        var docs=Windows().Select(h=>A.FromHandle(h)).SelectMany(w=>Find(w,CT.Document,DesktopAsk.Title))
            .Where(d=>d.Current.AutomationId=="RootWebArea" && Target(d)).ToArray();
        if(docs.Length!=1)throw new Unavailable("Open Affixary / Build önerisi in ChatGPT",docs.Length==0);
        doc=docs[0];
        if(readOnly)return;
        (value,composer)=Editor(doc);
        pending=draft==null?null:DesktopAsk.PendingTag(draft,value.Current.Value);
        CheckEditor(pending==null);
    }
    void CheckEditor(bool beforeWrite){
        var cache=new CacheRequest();
        cache.Add(A.NameProperty);
        cache.Add(A.IsEnabledProperty);
        cache.Add(A.IsOffscreenProperty);
        using(cache.Activate()){
            var buttons=Find(composer,CT.Button).Select(b=>new DesktopAsk.Button(
                b.Cached.Name,b.Cached.IsEnabled,!b.Cached.IsOffscreen));
            string? reason=DesktopAsk.BlockReason(value.Current.Value,buttons,beforeWrite);
            if(reason!=null)throw new Unavailable(reason,reason is "ChatGPT is still responding." or "Send is active. Check ChatGPT draft.");
        }
    }
    public string Send(string draft,string tag,Func<bool> valid,SendGate gate,Action<string> trace){
        tag=pending??tag;
        string request=DesktopAsk.Request(draft,tag);
        string text=pending!=null && DesktopAsk.Matches(request,value.Current.Value)?request:DesktopAsk.EditorText(request);
        void Guard(){
            if(!valid())throw new Unavailable("Cancelled. Game closed or timed out.");
            if(!Target(doc))throw new Unavailable("Chat changed. Not sent.");
        }
        Guard();
        CheckEditor(pending==null);
        if(pending==null){
            if(!valid())throw new Unavailable("Cancelled before writing.");
            trace("Writing draft");
            if(!DesktopAsk.Empty(value.Current.Value))throw new Unavailable("ChatGPT taslağı değişti. Üzerine yazılmadı.");
            value.SetValue(text);
        }
        trace("Waiting for Send");
        var watch=Stopwatch.StartNew();
        string reason="Send button unavailable.";
        bool refresh=true;
        while(watch.ElapsedMilliseconds<11000){
            Thread.Sleep(220);
            if(!valid())throw new Unavailable("Cancelled. Game closed or timed out.");
            A button;
            object pattern;
            try{
                if(refresh){(value,composer)=Editor(doc);refresh=false;}
                var buttons=Find(composer,CT.Button).Where(b=>DesktopAsk.IsSend(b.Current.Name) && !b.Current.IsOffscreen).ToArray();
                if(buttons.Length!=1){reason="No unique Send button.";refresh=true;continue;}
                button=buttons[0];
                if(!button.Current.IsEnabled){reason="Send stayed disabled.";continue;}
                if(!DesktopAsk.Matches(text,value.Current.Value)){reason="Draft differs. Not sent.";continue;}
                if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)){
                    reason="Send control unavailable.";continue;
                }
                CheckEditor(false);
                Guard();
                if(!button.Current.IsEnabled || button.Current.IsOffscreen)continue;
                if(!DesktopAsk.Matches(text,value.Current.Value))throw new Unavailable("Draft changed. Not sent.");
            }catch(ElementNotAvailableException){refresh=true;reason="Editor refreshed.";continue;}
            // Never retry an Invoke, even when the control disappears during submission.
            trace("Invoking Send");
            if(!valid())throw new Unavailable("Cancelled. Game closed or timed out.");
            if(!gate.TryClaim())throw new Unavailable("Gönderim iptal edildi.");
            ((InvokePattern)pattern).Invoke();
            return tag;
        }
        throw new Unavailable(reason+" Check draft.");
    }
    bool editorCleared;
    public string? Read(string tag,string draft){
        if(!Target(doc))throw new Unavailable("Chat changed. Check ChatGPT",true);
        if(!editorCleared && DesktopAsk.PendingTag(draft,Editor(doc).Value.Current.Value)==tag)
            throw new Unavailable("Gönderim doğrulanmadı. ChatGPT taslağını kontrol et.",true);
        editorCleared=true;
        var region=doc.FindFirst(TreeScope.Descendants,new OrCondition(
            new PropertyCondition(A.NameProperty,"Conversation"),
            new PropertyCondition(A.NameProperty,"Sohbet"),
            new PropertyCondition(A.NameProperty,"Konuşma")));
        if(region==null)return null;
        var cache=new CacheRequest();
        cache.Add(A.NameProperty);
        using(cache.Activate()){
            var lines=Find(region,CT.Text).Select(e=>e.Cached.Name).ToList();
            int index=lines.FindLastIndex(t=>t is "ChatGPT said:" or "ChatGPT şöyle dedi:");
            if(index<0 || lines.Skip(index+1).Any(t=>t is "You said:" or "Şunu dedin:"))return null;
            return DesktopAsk.Answer(string.Join(" ",lines.Skip(index+1)),tag);
        }
    }
    internal sealed class Unavailable(string message,bool transient=false):Exception(message){
        public bool Transient=>transient;
    }
    internal static bool CanReconnect(Exception e)=>e is Unavailable{Transient:true} or ElementNotAvailableException or COMException or TimeoutException;
}
