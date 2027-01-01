using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32;
namespace Lens;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        #if VERIFY_UI
        if(args.Length==2 && args[0]=="--isolated-bridge"){VerifyWorkflow.Isolated(args[1]);return;}
        #endif
        Haste.For(Haste.Start);
        ApplicationConfiguration.Initialize();
        // The menu, a card or a wide button gets the picture it is painted in from one that stays. By default anything larger than
        // a small button would ask Windows for new memory with every painting.
        BufferedGraphicsManager.Current.MaximumBuffer = new(1200, 700);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        // A box over the game would take the focus away. The running session reports the fault on its own page.
        Application.ThreadException+=(_,e)=>{
            #if VERIFY_UI
            // In a test nobody closes a box, so the fault is written down and counted.
            if(Environment.GetEnvironmentVariable("LENS_ERRORS") is {Length:>0} errors){File.AppendAllText(errors,e.Exception+"\n"+Environment.StackTrace+"\n\n");return;}
            #endif
            if(Session.Live is {} live)live.Fault();
            else MessageBox.Show(e.Exception.Message,"Affixary");
        };
        #if VERIFY_UI
        if(args.Length==2 && args[0]=="--workflow"){DesktopTiming.Run(args[1]);return;}
        if(args.Length==3 && args[0]=="--soak"){Soak.Run(args[1],int.Parse(args[2]));return;}
        if(args.Length==2 && args[0]=="--preview-loot"){Verify.PreviewLoot(args[1]);return;}
        if(args.Length==2 && args[0]=="--record-motion"){MotionRecorder.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--measure"){
            if(Environment.GetEnvironmentVariable("LENS_BENCH_LANGUAGE")=="en")Words.Apply(new State{UiLanguage="en",ReplyLanguage="en"});
            Bench.Run(args[1]);return;
        }
        if(args.Length==2 && args[0]=="--polish"){
            Directory.CreateDirectory(args[1]);
            var found=new List<string>();
            try{VerifyPolish.Run(args[1],(ok,name)=>found.Add((ok?"PASS ":"FAIL ")+name));}catch(Exception e){found.Add("ERROR "+e);}
            File.WriteAllLines(Path.Combine(args[1],"polish.txt"),found);return;
        }
        if(args.Length==2 && args[0]=="--showcase"){Showcase.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--post"){Showcase.Post(args[1]);return;}
        if(args.Length==2 && args[0]=="--sounds"){
            Directory.CreateDirectory(args[1]);
            for(int id=1;id<=Forge.Glass;id++){long began=System.Diagnostics.Stopwatch.GetTimestamp();if(Forge.Wav(id) is {} data){File.WriteAllBytes(Path.Combine(args[1],id+".wav"),data);File.AppendAllText(Path.Combine(args[1],"made.txt"),$"{id} {System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0.0} ms\n");}}
            return;
        }
        if(args.Length==2 && args[0]=="--orb"){OrbSheet.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--real"){Showcase.Real(args[1]);return;}
        if(args.Length==2 && args[0]=="--pages"){Showcase.Pages(args[1],Environment.GetEnvironmentVariable("LENS_FIT")??"");return;}
        if(args.Length==2 && args[0]=="--states"){Showcase.States(args[1]);return;}
        if(args.Length==2 && args[0]=="--compact"){MotionRecorder.Compact(args[1]);return;}
        if(args.Length==2 && args[0]=="--panel-time"){MotionRecorder.PanelTime(args[1]);return;}
        if(args.Length==2 && args[0]=="--orb-time"){MotionRecorder.OrbTime(args[1]);return;}
        if(args.Length==2 && args[0]=="--looks"){MotionRecorder.Looks(args[1]);return;}
        if(args.Length==2 && args[0]=="--panel"){MotionRecorder.Panel(args[1]);return;}
        if(args.Length==2 && args[0]=="--dock"){MotionRecorder.Press(args[1]);return;}
        if(args.Length==2 && args[0]=="--motion"){MotionRecorder.Time(args[1]);return;}
        if(args.Length==2 && args[0]=="--waits"){MotionRecorder.Waits(args[1]);return;}
        if(args.Length==2 && args[0]=="--switch"){VerifyPolish.Switch(args[1]);return;}
        if(args.Length==2 && args[0]=="--latency"){VerifyLatency.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--start"){VerifyStart.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--say"){VerifySay.Run(args[1]);return;}
        if(args.Length==2 && args[0]=="--verify"){ Verify.Run(args[1]); return; }
        #endif
        // Shared with releases named Exile Lens, so both can never run at once and the updater sees either.
        using var mutex=new Mutex(true,@"Local\ExileLens_0_1",out bool first);
        using var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ExileLens_Show");
        if(!first){wake.Set();return;}
        Words.Apply(State.Fresh());
        if(Updates.Interrupted(AppContext.BaseDirectory)){
            MessageBox.Show(Words.PendingUpdate,"Affixary");return;
        }
        Store? store=null;
        try{
            // A Data folder that Windows does not let us list is told like any other problem of the record.
            var state=Opening.Read(()=>(store=Store.Resolve(AppContext.BaseDirectory,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))).Load());bool connect=false;
            Words.Apply(state);
            if(store.IsFresh){
                using var welcome=new FirstRun(state);
                if(welcome.ShowDialog()!=DialogResult.OK)return;
                store.Save(state);connect=welcome.ConnectRequested;
            }else store.PreserveForUpgrade();
            if(state.RequiresSave)store.Save(state);
            using var app=new Session(store,state);
            Session.Live=app;
            var notify=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>app.Wake(),null,-1,false);
            app.Start(args.Contains("--tray"));
            if(args.Contains("--updated"))app.Window?.Note(Words.UpdateDone(Updates.Current));
            if(connect)app.WakeSetup();
            Application.Run(app);
            Session.Live=null;
            notify.Unregister(null);
        } catch(Exception ex){
            MessageBox.Show(Words.CouldNotStartAffixary(ex.Message,store?.FilePath??AppContext.BaseDirectory),"Affixary");
        }
    }
}
internal sealed class KeySink : NativeWindow,IDisposable
{
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
    public Action<int>? Pressed;
    public KeySink()=>CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Haste.For(Haste.Moment);Pressed?.Invoke(m.WParam.ToInt32());}
        base.WndProc(ref m);
    }
    public static string? From(Keys data){
        var key=data&Keys.KeyCode;
        if(key is not (>=Keys.A and <=Keys.Z or >=Keys.F1 and <=Keys.F11 or >=Keys.D0 and <=Keys.D9))return null;
        return (data.HasFlag(Keys.Control)?"Ctrl+":"")+(data.HasFlag(Keys.Alt)?"Alt+":"")+(data.HasFlag(Keys.Shift)?"Shift+":"")+key;
    }
    static readonly string[] Reserved=["Alt+F4","Ctrl+C","Ctrl+V","Ctrl+X","Ctrl+Z","Ctrl+A","Ctrl+S","Ctrl+F","Ctrl+W","Ctrl+T","Ctrl+N","Ctrl+P","Ctrl+R","Ctrl+Shift+S","Ctrl+Shift+I","Alt+Z","Alt+R","Alt+F2","Shift+F10"];
    public static bool Allowed(string s)=>s.Contains('+')&&!Reserved.Contains(s) && Enum.TryParse<Keys>(s.Split('+')[^1],out var key) &&
        From(key|(s.Contains("Ctrl+")?Keys.Control:0)|(s.Contains("Alt+")?Keys.Alt:0)|(s.Contains("Shift+")?Keys.Shift:0))==s;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int ToUnicodeEx(uint key,uint scan,byte[] state,System.Text.StringBuilder text,int size,uint flags,IntPtr layout);
    [DllImport("user32.dll")]static extern IntPtr GetKeyboardLayout(uint thread);
    // Windows takes a shortcut away from every program. One that writes a letter or a sign could never be typed again.
    public static bool Writes(string s){
        if(!Enum.TryParse<Keys>(s.Split('+')[^1],out var key) || key is >=Keys.F1 and <=Keys.F24)return false;
        bool ctrl=s.Contains("Ctrl+"),alt=s.Contains("Alt+"),shift=s.Contains("Shift+");
        // Ctrl and Alt together are the AltGr of many keyboards. One of them alone writes nothing.
        if(ctrl!=alt)return false;
        var state=new byte[256];if(ctrl)state[0x11]=state[0x12]=0x80;if(shift)state[0x10]=0x80;
        var text=new System.Text.StringBuilder(8);
        // Bit 2 leaves the keyboard as it is, a waiting accent of the player stays waiting.
        int made=ToUnicodeEx((uint)key,0,state,text,text.Capacity,4,GetKeyboardLayout(0));
        return made<0 || made>0 && !char.IsControl(text[0]);
    }
    public bool Bind(int id,string s){
        if(!Allowed(s))return false;
        var key=Enum.Parse<Keys>(s.Split('+')[^1]);
        uint mods=(uint)(0x4000|(s.Contains("Ctrl+")?2:0)|(s.Contains("Alt+")?1:0)|(s.Contains("Shift+")?4:0));
        var ok=RegisterHotKey(Handle,id,mods,(uint)key); LastError=Marshal.GetLastWin32Error();return ok;
    }
    internal static int LastError;
    public void Clear(){for(int i=1;i<=5;i++)UnregisterHotKey(Handle,i);}
    public void Dispose(){Clear();DestroyHandle();}
}
internal sealed partial class Session : ApplicationContext
{
    internal readonly UiFonts Fonts = new();
    internal readonly Store Disk;
    internal State S {get;private set;}
    byte[] savedState;
    internal Profile P=>S.Active;
    internal List<Result> Results=[];
    internal int Chosen;
    internal Result? Selected=>Chosen>=0 && Results.Count>Chosen?Results[Chosen]:null;
    internal string Error="",KeyError="";
    static Icon LoadEmbeddedIcon(Size desired, Icon fallback)
    {
        try
        {
            using var stream = typeof(Session).Assembly.GetManifestResourceStream("Affixary.lens.ico");
            if (stream != null) return new Icon(stream, desired);
        }
        catch { }
        return fallback;
    }

    internal readonly Icon Logo;
    internal readonly Icon TrayIcon;
    internal Home? Window;
    internal Popup? Overlay;
    readonly KeySink sink=new();
    internal readonly GameCopy Capture;
    internal string TrackingNote="";
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu=new();
    readonly Control dispatch=new();
    readonly Func<string> read;
    readonly bool testing;
    Item[] suggestions=[];
    string suggestionsBuild="";
    internal bool Confirmable(LootReply? r)=>r is {Verdict:"TAK",Local:false,Vendor:false,RequestId:not null,With:not {Later:false}} &&
        r.Route==Route && Replies.Contains(r) && r.Candidate>0 && r.Candidate<=suggestions.Length &&
        suggestions[r.Candidate-1].Name==r.Name && P.At(r.Slot)!=null && !P.Gear.ContainsValue(suggestions[r.Candidate-1].Raw) &&
        LiveBuild.SlotsFor(P).Contains(r.Slot) && ReviewLog.BuildKey(P)==suggestionsBuild;
    internal void Shortcut(int code){
        if(code==3 && S.ChatMode && !Api){Import(true);return;}
        if(code==4 && S.ChatMode && !Api){VisitProvider();return;}
        if(code==5){VendorShortcut();return;}
        if(code==1)Inspect(true);
        else if(code==2 && Overlay?.CanConfirm==true && Overlay.CurrentSuggestion is LootReply r){
            Results=Compare.All(P,suggestions[r.Candidate-1]);Chosen=Results.FindIndex(x=>x.Slot==r.Slot);
            Record(true,true);
        }
        else if(code==2 && Overlay?.HasCards!=true)AddCopiedGem();
    }
    internal Session(Store store,State state,Func<string>? clipboard=null)
    {
        Disk=store;S=state;testing=clipboard!=null;
        Chime.Level=()=>testing||!S.ReplySound?0:S.CrystalVolume;
        Obsidian.Dress(S);
        vault=new PrivateStore(Path.Combine(Path.GetDirectoryName(Disk.FilePath)!,"Private"));
        ReadOff();LoadRoute();
        savedState=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(S);
        memorySnapshot=LiveBuild.Signature(P);
        Reviews=LoadReviews();
        Capture=new GameCopy(this);
        read=clipboard??(()=>Clipboard.GetText(TextDataFormat.UnicodeText));
        _=dispatch.Handle;
        var fallback=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
        Logo=LoadEmbeddedIcon(new Size(48,48),fallback);
        TrayIcon=LoadEmbeddedIcon(SystemInformation.SmallIconSize,Logo);
        if(!ReferenceEquals(Logo,fallback) && !ReferenceEquals(TrayIcon,fallback)) fallback.Dispose();
        tray=new NotifyIcon{Icon=TrayIcon,Text="Affixary",ContextMenuStrip=menu,Visible=!testing};
        ToolStripItem Tray(Func<string> label,EventHandler action){
            var item=menu.Items.Add(label(),null,action);
            menu.Opening+=(_,_)=>item.Text=label();
            return item;
        }
        menu.Opening+=(_,e)=>{e.Cancel|=Answer();LensMenuRenderer.Dress(menu);};
        menu.Opened+=(_,_)=>Theme.RoundCorners(menu);
        menu.BackColor=Obsidian.Surface;menu.ForeColor=Theme.White;menu.Renderer=new LensMenuRenderer();
        Tray(()=>Words.OpenAffixary,(_,_)=>Open());
        var characters=new ToolStripMenuItem("Build");
        characters.DropDownOpening+=(_,_)=>{
            while(characters.DropDownItems.Count>0){
                var entry=characters.DropDownItems[0];characters.DropDownItems.RemoveAt(0);entry.Dispose();
            }
            characters.DropDownItems.Add(Words.OpenLiveBuild2,null,(_,_)=>Open(7));
            characters.DropDownItems.Add(new ToolStripSeparator());
            for(int i=0;i<S.Profiles.Count;i++){
                int id=i;
                var entry=new ToolStripMenuItem(S.Profiles[i].Name.Replace("&","&&")){Checked=S.Index==id};
                entry.Click+=(_,_)=>{if(S.Index!=id)SwitchProfile(id);};
                characters.DropDownItems.Add(entry);
            }
        };
        menu.Items.Add(characters);
        Tray(()=>Words.InspectClipboard,(_,_)=>Inspect(true));
        var drafts=Tray(()=>Words.DraftPreview,(_,_)=>ReviewDrafts());
        var import=Tray(()=>Words.ImportAnswer,(_,_)=>Import());
        menu.Opening+=(_,_)=>{drafts.Visible=import.Visible=CanImport;};
        menu.Items.Add(new ToolStripSeparator());
        var tools=new ToolStripMenuItem(Words.Tools);
        ToolStripItem Tool(Func<string> label,EventHandler action){
            var item=tools.DropDownItems.Add(label(),null,action);
            menu.Opening+=(_,_)=>item.Text=label();
            return item;
        }
        var mode=new ToolStripMenuItem(Words.ProviderName){Checked=S.ChatMode};
        mode.Click+=(_,_)=>{
            S.ChatMode=!S.ChatMode;
            if(!Save())return;
            StopSending();
            ClearConversation();LoadRoute();Reset();Bind();ResumeSending();
            if(Window?.Page is 0 or 2 or 4)Window.Go(0);
        };
        tools.DropDownItems.Add(mode);
        menu.Opening+=(_,_)=>{mode.Text=Words.ProviderName;mode.Checked=S.ChatMode;tools.Text=Words.Tools;};
        autoMenu.Click+=(_,_)=>ToggleAsk();
        menu.Items.Add(autoMenu);
        var vendor=new ToolStripMenuItem(Words.CompareVendor(false));
        vendor.Click+=(_,_)=>ToggleVendor();
        menu.Opening+=(_,_)=>{vendor.Text=Words.CompareVendor(false);vendor.Checked=VendorMode;vendor.Enabled=S.ChatMode;vendor.ShortcutKeyDisplayString=VendorKeyBusy?"":S.VendorKey;};
        tools.DropDownItems.Add(vendor);
        Tool(()=>Words.Nav[5],(_,_)=>ShowDoctor());
        Tool(()=>Words.Nav[9],(_,_)=>Open(9));
        Tool(()=>Words.Diagnostics,(_,_)=>Open(10));
        Tool(()=>Words.BrowseRecentDecisions,(_,_)=>BrowseRecent());
        Tray(()=>Words.ReplyHistory,(_,_)=>Open(8));
        Tool(()=>Words.TestPanel,(_,_)=>TestPanel());
        var replay=Tray(()=>Words.ShowLastReply,(_,_)=>Replay());
        var flush=Tray(()=>Words.SendWaitingItems,(_,_)=>FlushQueue());
        var clear=Tray(()=>Words.ClearWaitingItems,(_,_)=>ClearQueue());
        menu.Opening+=(_,_)=>{flush.Visible=clear.Visible=Backlog>0;flush.Text=Queue.Paused?Words.ResumeQueue:Words.SendWaitingItems;};
        var hide=Tray(()=>Words.ClosePanel,(_,_)=>Overlay?.DismissPanel());
        menu.Opening+=(_,_)=>{replay.Visible=AnswerText.Length>0;hide.Visible=Overlay!=null;};
        menu.Opening+=(_,_)=>{autoMenu.Text=Words.English?"Auto-send":"Otomatik gönderim";autoMenu.Visible=Configured && Capture.Listening;};
        var undo=Tool(()=>Words.UndoLastAutomaticRecord,(_,_)=>UndoAutomatic());
        menu.Opening+=(_,_)=>{undo.Enabled=CanUndo;if(CanUndo)undo.Text=Words.UndoRecord(P.Undo[0].Slot);};
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(tools);
        var update=Tray(()=>Offer==null?"":Words.UpdateTo(Offer.Version),(_,_)=>PressUpdate());
        menu.Opening+=(_,_)=>{update.Visible=Offer!=null;update.Enabled=!UpdateBusy;};
        Tray(()=>Words.Settings,(_,_)=>Open(4));
        Tray(()=>Words.ExitAffixary2,(_,_)=>ExitThread());
        tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left && !Answer())Open();};
        sink.Pressed+=Shortcut;
        poll.Tick+=(_,_)=>ReadProgress();
        delay.Tick+=(_,_)=>PumpQueue();
    }
    public void Start(bool hidden){
        SystemEvents.PowerModeChanged+=PowerChanged;
        Capture.Apply();Bind();
        ConfigureProgress();
        ResumeSending();
        StartUpdates();
        if(!hidden||KeyError!=""&&!Capture.Listening&&!testing)Open();
        // Beside other programs that start with Windows it waits a little longer.
        if(!testing)Rehearsal.Begin(this,Window==null?12000:2500);
    }
    internal bool Ending=>closing;
    #if VERIFY_UI
    internal bool IsTest=>testing;
    #endif
    internal static Session? Live;
    bool faulted;
    // Unexpected interface error. The message carries no exception text, only a fixed code for diagnostics.
    internal void Fault(){
        if(closing || faulted)return;
        faulted=true;
        try{
            LastDiagnosticCode="ui_exception";
            Failure(Words.UnexpectedFault);
            Status(Words.UnexpectedFault,false,true);
        }catch(Exception){ }
        finally{faulted=false;}
    }
    // An open question or form belongs to the character it was opened for. The tray brings it forward instead of changing that character behind it.
    internal static bool Answer(){
        var open=Application.OpenForms.Cast<Form>().LastOrDefault(f=>f.Modal);
        if(open==null)return false;
        if(open.Owner is {WindowState:FormWindowState.Minimized} owner)Restore(owner);
        open.Activate();
        return true;
    }
    // Back to the size it had, which may have been the whole screen.
    static void Restore(Form window)=>ShowWindow(window.Handle,9);
    internal void WakeSetup()=>dispatch.BeginInvoke(()=>{Open(4);Window?.StartSetup();});
    public void Wake(){if(!dispatch.IsDisposed)dispatch.BeginInvoke(()=>Open());}
    public void Open(int page=-1)
    {
        if(Window==null||Window.IsDisposed){
            Window=new Home(this,page<0?0:page);
            Window.FormClosed+=(_,_)=>Window=null;
        }else if(page>=0)Window.Go(page);
        Window.Show(); if(Window.WindowState==FormWindowState.Minimized){Restore(Window);Window.Rebuild();}
        Window.Activate();
    }
    internal bool VendorKeyBusy {get;private set;}
    // The keys another program holds. Settings refuses only a new key that is one of them.
    internal readonly List<string> TakenKeys=[];
    internal bool Bind(bool? manualMode=null){
        sink.Clear();
        var failures=TakenKeys;failures.Clear();
        bool accessDenied=false;
        void TryBind(int id,string key){
            if(!sink.Bind(id,key)){failures.Add(key);if(KeySink.LastError==5)accessDenied=true;}
        }
        TryBind(1,S.Inspect);
        TryBind(2,S.Confirm);
        if(manualMode??(S.ChatMode && !S.UseApi)){
            TryBind(3,S.ImportKey);
            TryBind(4,S.WebKey);
        }
        // Another program may hold this one. Settings says so, nothing else depends on it.
        VendorKeyBusy=S.ChatMode && !sink.Bind(5,S.VendorKey);
        KeyError=failures.Count==0?"":accessDenied?(Capture.Listening?Words.ExtraHotkeysUnavailablePoECtrl:Words.WindowsBlockedHotkeysUseInspect):Words.UnavailableShortcut+string.Join(", ",failures)+Words.CheckSettings;
        return failures.Count==0;
    }
    internal void Reset(){
        Capture.Cancel();TrackingNote="";Results.Clear();Chosen=0;Error="";Overlay?.Close();
    }
    // Only sending that a failed save has stopped goes on with the next one that works. Never what the player switched off, see ResumeSending.
    bool stoppedBySave;
    // A switch that only concerns how things look or sound is seen at once and written as soon as nothing moves any more, because the
    // disk takes longer than a frame. Every other save takes it along, and so does the end of the program. When it cannot be written
    // the player is told, and what is seen stays as it is.
    readonly List<(Action Again,Action? Kept)> tastes=[];
    System.Windows.Forms.Timer? calm;
    double pressed;
    internal bool Unwritten=>tastes.Count>0;
    // False when there is nothing to wait for. Then the caller saves as always.
    internal bool SaveSoon(Action again,Action? kept=null){
        if(closing || !ActionButton.Motion || Window is not {IsDisposed:false,Visible:true})return false;
        tastes.Add((again,kept));pressed=MotionClock.NowMs;
        if(calm==null){
            calm=new(){Interval=40};
            calm.Tick+=(_,_)=>{double since=MotionClock.NowMs-pressed;if(since>120 && !MotionClock.Active || since>2000)Save();};
        }
        calm.Start();return true;
    }
    static bool CannotSave(Exception ex)=>ex is IOException or InvalidDataException or UnauthorizedAccessException or
        System.Text.Json.JsonException or FormatException or System.Text.RegularExpressions.RegexMatchTimeoutException;
    // The program ends. What still waits is written, and nothing else begins any more.
    void WriteTastes(){
        calm?.Dispose();
        if(!Unwritten)return;
        tastes.Clear();if(playerOff)S.AutoSend=SendOff;
        try{Disk.Save(S);}catch(Exception ex) when(CannotSave(ex)){ }
    }
    internal bool Save(bool interactive=true){
        var along=tastes.ToArray();tastes.Clear();calm?.Stop();
        try{
            if(playerOff)S.AutoSend=SendOff;
            MotionClock.Mark("save");
            Disk.Save(S);
            MotionClock.Mark("on disk");
            savedState=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(S);
            MotionClock.Mark("saved");
            KeepOff(false);
            if(stoppedBySave){stoppedBySave=false;ResumeSending();}
            foreach(var taste in along)taste.Kept?.Invoke();
            return true;
        }catch(Exception ex) when(CannotSave(ex)){
            // Revert the whole transaction, including secondary effects on undo, history, totals and confidence.
            S=System.Text.Json.JsonSerializer.Deserialize<State>(savedState)!;
            foreach(var taste in along)taste.Again();
            stoppedBySave|=AutoAsk;StopSending();
            ClearConversation();Reset();Recent.Clear();
            Reviews=LoadReviews();LoadRoute();
            memorySnapshot=LiveBuild.Signature(P);Interlocked.Increment(ref memoryVersion);
            Failure(Words.ProfileSaveFailed);
            Error=Words.SaveFailedLastSavedProfile;
            Status(Error,false,true);
            // What is typed in the form of the character is not part of the save that failed.
            if(Window?.Page==3)Window.Rebuild();
            else if(Window!=null && Window.Page!=0)Window.Go(0);
            if(interactive && !testing)MessageBox.Show(Error+"\n"+ex.Message,"Affixary");
            return false;
        }
    }
    internal string Draft="",Original="";
    internal void ClipboardUnavailable(){
        ClipboardState=Words.ClipboardBusy;Failure(Words.CouldNotReadClipboard);
        Status(Words.ClipboardStillBusyCopyThe,true,true);
    }
    internal void AutoInspect(InventoryPoint? position,uint id=0,string? verified=null)
    {
        Item item;
        string raw;
        try{raw=verified??read();if(ObserveGem(raw))return;copiedGem=null;item=Reader.Parse(raw);}
        catch(ExternalException){ClipboardUnavailable();return;}
        catch(FormatException){if(Window?.Page==2)Window.RefreshPage();return;}
        catch(System.Text.RegularExpressions.RegexMatchTimeoutException){return;}
        ClipboardState=Words.LastItemRead;
        if(!S.ChatMode)AskWarning=false;
        item.Vendor=S.ChatMode && (VendorMode || item.Price!="");
        if(S.ChatMode && AutoAsk && Queue.Contains(item) &&
           (item.Vendor || position?.Slot(P.Set)==null)){
            if(!item.Vendor && S.AutoTrack && position is InventoryPoint same && same.InBag)Capture.Arm(item,same);
            // The service was busy and asked for another copy. This is one.
            if(Queue.Held)Enqueue(item);else Acknowledge();
            return;
        }
        if(S.ChatMode && (AutoAsk && Overlay is { IsAnswer:true } or { IsLoading:true } || Overlay is {Pinned:true,IsAnswer:true})){
            Capture.Cancel();TrackingNote="";Results.Clear();Chosen=0;Error="";
        }else Reset();
        if(item.Vendor){
            PrepareChat(item,raw,id,true);
            return;
        }
        if(S.AutoTrack && position is InventoryPoint at && at.Slot(P.Set) is string worn){
            if(Slots.For(item.Kind).Contains(worn)){
                ApplyAutomatic(worn,item,false);
                if(S.ChatMode && !Api && Error==""){
                    draftSlot=worn;DraftName=item.Name;Original=raw;
                    Draft=ComposeDraft(item,worn,true);
                    bool ready=!testing && Capture.Publish(id,raw,Draft,true);
                    #if VERIFY_UI
                    if(testing && TestPaste!=null)ready=TestPaste(Draft);
                    #endif
                    draftSequence=ready?CurrentSequence:0;
                }
                return;
            }
            Error=Words.GearAmbiguousSlot(worn);
            if(S.ShowOverlay)ShowGearNotice(new(worn,item.Name,null,P.Name,Words.GearFailedTitle,Error,false,true,false));
            return;
        }
        Results=Compare.All(P,item);Remember();
        if(S.AutoTrack && position is InventoryPoint bag && bag.InBag){
            TrackingNote=Capture.Arm(item,bag)?Words.AMoveWithinSWill:Words.MoveTrackingUnavailableCopyEquipped;
        }
        if(Window?.Page is 2 or 6 || (!S.ChatMode && Window?.Page is 0 or 8))Window.RefreshPage();
        if(S.ChatMode)PrepareChat(item,raw,id,true);
        else{InspectClassic(item);if(S.ShowOverlay)ShowResult(Selected,Error,compactLocal:true);}
    }
    internal void ApplyAutomatic(string slot,Item item,bool drop){
        bool reading=Overlay is {IsAnswer:true} or {IsLoading:true};
        if(reading){Capture.Cancel();TrackingNote="";Results.Clear();Chosen=0;Error="";}
        else Reset();
        if(item.Vendor || !Slots.For(item.Kind).Contains(slot) || !Slots.Shared(slot) && Slots.Set(slot)!=P.Set){
            Error=item.Vendor?Words.ItemDoesNotMatchThe:Words.GearAmbiguousSlot(slot);
            if(S.ShowOverlay)ShowGearNotice(new(slot,item.Name,null,P.Name,Words.GearFailedTitle,Error,true,false,false));
            return;
        }
        var before=P.Gear.GetValueOrDefault(slot);
        string? beforeName=P.At(slot)?.Name;
        string? beforeSource=P.Sources.GetValueOrDefault(slot);
        bool exactSameVerified=!drop && before==item.Raw && beforeSource==AutoGear.Copy;
        bool changed=!exactSameVerified && P.Sync(slot,item,drop);
        if(changed){
            if(!Save(false)){
                if(S.ShowOverlay)ShowGearNotice(new(slot,item.Name,beforeName,P.Name,Words.GearFailedTitle,Error,true,false,false));
                return;
            }
            Run?.Changed(P,slot,item,before,true);
            LinkProgress();
        }
        if(Window?.Page is 0 or 1 or 2 or 5 or 6 or 7 or 8 or 9)Window.RefreshPage();
        if(Error==""){
            Results=Compare.All(P,item);
            Chosen=Results.FindIndex(x=>x.Slot==slot);
            TrackingNote=(drop?Words.InferredRecord:Words.SlotVerified)+"   ·   "+slot+"   ·   "+Selected!.Build.Scale;
            if(Window?.Page==2)Window.RefreshPage();
        }
        if(S.ShowOverlay){
            if(drop){
                ShowGearNotice(new(slot,item.Name,beforeName,P.Name,Words.GearInferredTitle,Words.GearConfirmHint,false,true,false));
            }else if(!changed){
                ShowGearNotice(new(slot,item.Name,null,P.Name,Words.GearAlreadyTitle,Words.GearNoChange,false,false,true));
            }else if(before!=null && before!=item.Raw){
                ShowGearNotice(new(slot,item.Name,beforeName,P.Name,Words.GearUpdatedTitle,Words.GearReplacedDetail(beforeName??slot,item.Name),false,false,false));
            }else{
                ShowGearNotice(new(slot,item.Name,null,P.Name,Words.GearRecordedTitle,Words.GearContextUpdated,false,false,false));
            }
        }
    }
    internal void Review(string slot){
        Reset();
        if(P.At(slot) is not Item item)return;
        Results=Compare.All(P,item);
        Chosen=Results.FindIndex(x=>x.Slot==slot);
        Open(2);
    }
    internal void UndoAutomatic(){
        if(!CanUndo)return;
        var change=P.Undo[0];
        string slot=change.Slot;
        Reset();if(!P.Revert())return;
        bool saved=Save();
        if(saved){Run?.Undone(change);LinkProgress();}
        if(Window?.Page is 0 or 1 or 2 or 5 or 6 or 7 or 8 or 9)Window.RefreshPage();
        if(saved&&S.ShowOverlay)ShowGearNotice(new(slot,P.At(slot)?.Name??slot,null,P.Name,Words.RestoredTitle,Words.GearContextUpdated,false,false,false){Cue=24});
    }
    internal void Inspect(bool global)
    {
        Reset();
        try{
            var seq=Capture.Sequence;
            var raw=read();
            if(ObserveGem(raw)){if(!global)Open(7);return;}
            if(S.ChatMode && Draft!="" && raw==Draft){
                if(!global)Open(0);
                else if(S.ShowOverlay)ShowResult(null,Words.DraftReadyCtrlV);
                return;
            }
            var item=Reader.Parse(raw);
            ClipboardState=Words.LastItemRead;
            if(S.ChatMode){
                item.Vendor=VendorMode || item.Price!="";
                PrepareChat(item,raw,seq,false);
                if(!global)Open(0);
                return;
            }
            AskWarning=false;Results=Compare.All(P,item);Remember();InspectClassic(item);
        }
        catch(ExternalException){Error=Words.ClipboardBusyCopyTheItem;}
        catch(FormatException){Error=Words.CannotReadItemCopyThe;}
        catch(Exception){Error=Words.CannotReadItemCopyThe;}
        if(Error!=""){ClipboardState=Words.UnreadableCopy;Failure(Words.ClipboardOrItemText);}
        if(!global||!S.ShowOverlay)Open(P.PlanPending && Error==""?0:2);
        else {
            if(Window?.Page is 0 or 2 or 6 or 8)Window.RefreshPage();
            ShowResult(Selected,Error);
        }
    }
    bool IsCurrentGameCopy(uint id){
        #if VERIFY_UI
        if(testing)return Simulation!=null && TestSequence==id;
        #endif
        return !testing && Capture.Sequence==id;
    }
    void PrepareChat(Item item,string raw,uint id,bool gameOnly,string? worn=null){
        if(worn==null){Run?.See(item);LastResult=gameOnly && AutoAsk?Words.Waiting2:Words.DraftReady;}
        if(Window?.Page==9)Window.RefreshPage();
        draftSlot=worn;
        DraftName=item.Name;
        Original=raw;
        if(Window?.QueueSelected!=true)Window?.SelectChatTab(Api?0:1);
        Draft=ComposeDraft(item,worn,true);
        bool ready=!Api && !testing && Capture.Publish(id,raw,Draft,gameOnly);
        #if VERIFY_UI
        if(testing && !Api && TestPaste!=null)ready=TestPaste(Draft);
        #endif
        draftSequence=ready?CurrentSequence:0;
        if(gameOnly && worn==null && !item.Vendor && S.QuickChecks && TryLocal(item))return;
        // A clipboard writer can lose the lock after a successful read. Auto Ask already has the verified item.
        if(gameOnly && worn==null && AutoAsk && (ready || id!=0 && IsCurrentGameCopy(id))){Enqueue(item);return;}
        // The key and the button for the clipboard are a press of the player. With sending on they ask like a copy in the game.
        if(!gameOnly && worn==null && AutoAsk){
            if(item.Vendor || !S.QuickChecks || !TryLocal(item))Enqueue(item);
            return;
        }
        if(Api){
            if(!AutoAsk && worn==null && TryCache(item.Vendor?manualOffers.ToArray():[item]))return;
            if(!Asking)Status(!Configured?Words.KeyInvalid:AutoAsk?Words.NoAnswer:Words.ApiOff,true,!Configured);
            return;
        }
        if(!ready && !testing){ClipboardState=Words.CouldNotCopyDraft;Failure(Words.ClipboardBusy);}
        if(Asking && Window?.Page==0)Window.RefreshPage();
        if(worn==null && !AutoAsk && TryCache(item.Vendor?manualOffers.ToArray():[item]))return;
        if(gameOnly && (AutoAsk && Overlay is {IsAnswer:true} or {IsLoading:true} || Overlay is {Pinned:true,IsAnswer:true}))return;
        if(!Asking){
            AskWarning=!ready;
            AskStatus=!ready?"Clipboard busy. Copy the draft here.":worn!=null?"Recorded in "+worn+". No message sent.":Words.CopiedPrompt;
            if(Window?.Page==0)Window.RefreshPage();
        }
        if(worn==null && CanImport && S.ShowOverlay)ShowResult(null,ready?Words.CopiedPrompt:Words.BridgeBusy,bridge:true);
        else if(S.ShowOverlay)ShowResult(null,ready?(worn==null?Words.CopiedPrompt:worn+Words.Confirmed+item.Name):Words.ClipboardBusyCopyTheDraft2);
    }
    internal static LootReply[] DemoCards()=>[
        new("Soul Stinger","TAK",Words.EquipSoulStingerInsteadOf,Words.WeaponDPSIntelligence,"9 Dexterity, 61 Accuracy Rating"),
        new("Wrath Coat","KORU",Words.KeepMindShelterWrathCoat,Words.LightningResistanceColdResistance,Words.LifeFireResistance),
        new("Amber Amulet","KONTROL",Words.EquipAmberAmuletOnlyIf,Words.AllElementalResistances,"19 Dexterity")];
    internal void TestPanel()=>ShowCards(DemoCards(),true,true);
    internal void ShowGearNotice(GearNotice notice){
        // A verdict the player pinned stays. A record that went well is heard, only trouble takes its place.
        if(Overlay is {Pinned:true,IsAnswer:true,Leaving:false} && notice is {IsError:false,IsWarning:false,Cue:0}){
            if(S.ReplySound)Chime.Confirm(LensCue.Gear(notice).Id,testing?0:S.CrystalVolume);
            return;
        }
        Overlay?.Close();
        var pop=new Popup(this,null,""){Notice=notice};Overlay=pop;
        pop.FormClosed+=(_,_)=>{if(Overlay==pop)Overlay=null;};
        pop.Display();
        if(S.ReplySound)Chime.Confirm(pop.SoundId,testing?0:S.CrystalVolume);
    }
    internal void ShowResult(Result? r,string text,bool compactLocal=false,bool bridge=false){
        Overlay?.Close();
        var pop=new Popup(this,r,text,compactLocal:compactLocal){Bridge=bridge};Overlay=pop;
        pop.FormClosed+=(_,_)=>{if(Overlay==pop)Overlay=null;};
        pop.Display();
    }
    internal void Record(bool swap,bool explicitSlot=false){
        if(Selected is not Result r || swap && (r.Current==null || !explicitSlot))return;
        if(!Slots.For(r.Next.Kind).Contains(r.Slot) || r.Next.Vendor ||
           (!Slots.Shared(r.Slot) && Slots.Set(r.Slot)!=P.Set) ||
           r.Current?.Raw!=P.Gear.GetValueOrDefault(r.Slot)){
            Status(Words.GearChangedCopyTheCandidate,true,true);return;
        }
        var before=P.Sources.GetValueOrDefault(r.Slot)==AutoGear.Drop?null:r.Current?.Raw;
        string? beforeName=r.Current?.Name;
        P.Record(r.Slot,r.Next,swap);
        bool saved=Save();
        if(saved){Run?.Changed(P,r.Slot,r.Next,before,false);LinkProgress();}
        Reset();
        if(Window?.Page is 0 or 1 or 2 or 5 or 6 or 7 or 8 or 9)Window.RefreshPage();
        if(saved && S.ShowOverlay){
            bool replaced=before!=null && before!=r.Next.Raw;
            ShowGearNotice(new(r.Slot,r.Next.Name,replaced?beforeName:null,P.Name,
                replaced?Words.GearUpdatedTitle:Words.GearRecordedTitle,
                replaced?Words.GearReplacedDetail(beforeName??r.Slot,r.Next.Name):Words.GearContextUpdated,
                false,false,false));
        }
    }
    protected override void ExitThreadCore(){
        Window?.Close();Overlay?.Close();
        base.ExitThreadCore();
    }
    protected override void Dispose(bool disposing){
        if(disposing){WriteTastes();Settle();WriteLate();Reviews.Saved();if(playerOff && S.AutoSend!=SendOff)KeepOff(true);StopUpdates();ClearManual();Overlay?.Close();if(!testing)SystemEvents.PowerModeChanged-=PowerChanged;CancelAsk();delay.Dispose();closing=true;poll.Dispose();Capture.Dispose();tray.Visible=false;tray.Dispose();if(!ReferenceEquals(TrayIcon,Logo))TrayIcon.Dispose();menu.Dispose();sink.Dispose();dispatch.Dispose();Logo.Dispose();Fonts.Dispose();}
        base.Dispose(disposing);
    }
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool? Startup{
        get{
            try{
                using var key=Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue("Affixary") as string==StartupCommand;
            }catch(System.Security.SecurityException){return null;}catch(UnauthorizedAccessException){return null;}
        }
    }
    static string StartupCommand=>"\""+Application.ExecutablePath+"\" --tray";
    internal static void StartupSet(bool yes){
        using var key=Registry.CurrentUser.CreateSubKey(RunKey);
        if(yes)key.SetValue("Affixary",StartupCommand);else if(Startup==true)key.DeleteValue("Affixary",false);
    }
}
