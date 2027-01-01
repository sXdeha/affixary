using System.Runtime.InteropServices;
using System.Text;
namespace Lens;

// A clipboard notification carries no text. Before asking for text, require a new
// manual Ctrl+C chord in the foreground game and reject a foreign owner.
internal sealed partial class GameCopy:NativeWindow,IDisposable
{
    [DllImport("user32.dll",SetLastError=true)]static extern bool AddClipboardFormatListener(nint hwnd);
    [DllImport("user32.dll")]static extern bool RemoveClipboardFormatListener(nint hwnd);
    [DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]static extern nint GetClipboardOwner();
    [DllImport("user32.dll")]static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(nint hwnd,StringBuilder text,int count);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern bool GetClientRect(nint hwnd,out Bounds rect);
    [DllImport("user32.dll")]static extern bool ScreenToClient(nint hwnd,ref Point pt);
    [DllImport("user32.dll")]static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
    [DllImport("user32.dll")]static extern uint GetRawInputData(nint input,uint command,out MouseData bytes,ref uint size,uint header);
    [StructLayout(LayoutKind.Sequential)]struct Device {public ushort Page,Usage;public uint Flags;public nint Target;}
    [StructLayout(LayoutKind.Sequential)]struct Bounds {public int Left,Top,Width,Height;}
    [StructLayout(LayoutKind.Sequential)]struct Header {public uint Type,Size;public nint Device,Param;}
    [StructLayout(LayoutKind.Sequential)]struct MouseData {
        public Header Info;public ushort Flags,Padding,Buttons,Wheel;public uint Raw;public int Dx,Dy;public uint Extra;
    }
    readonly Session app;
    readonly System.Windows.Forms.Timer timeout=new(){Interval=12000};
    readonly System.Windows.Forms.Timer retryRead=new();
    CopyTicket pendingCopy;
    InventoryPoint? copyPoint;
    int retries;
    uint sourceProcess;
    uint last;
    nint source;
    BagBatch? attempt;
    BagBatch? carried;
    public bool Listening {get;private set;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint FindWindow(string? className,string title);
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo {public int Bytes;public Bounds Monitor,Work;public uint Flags;}
    [DllImport("user32.dll")]static extern nint MonitorFromWindow(nint window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(nint monitor,ref MonitorInfo info);
    internal Rectangle? GameArea(){
        var foreground=GetForegroundWindow();
        var window=Game(foreground)?foreground:Game(source)?source:FindWindow(null,"Path of Exile 2");
        if(window==0)return null;
        var info=new MonitorInfo{Bytes=Marshal.SizeOf<MonitorInfo>()};
        var monitor=MonitorFromWindow(window,2);
        if(monitor!=0 && GetMonitorInfo(monitor,ref info)){
            var r=info.Work; // Win32 RECT stores right and bottom in the last two fields.
            return Rectangle.FromLTRB(r.Left,r.Top,r.Width,r.Height);
        }
        return Screen.FromHandle(window).WorkingArea;
    }
    [DllImport("user32.dll")]static extern bool IsIconic(nint window);
    [DllImport("user32.dll")]static extern bool ShowWindow(nint window,int cmd);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(nint window);
    // Only in direct response to the explicit import-and-return hotkey.
    internal bool ReturnToGame(){
        if(source==0 || sourceProcess==0)return false;
        GetWindowThreadProcessId(source,out uint pid);
        if(pid!=sourceProcess || !Game(source))return false;
        if(GetForegroundWindow()==source)return true;
        if(IsIconic(source))ShowWindow(source,9);
        return SetForegroundWindow(source);
    }
    internal Func<bool> SourceCheck(){
        var handle=source;
        var pid=sourceProcess;
        return ()=>{
            GetWindowThreadProcessId(handle,out uint current);
            return handle!=0 && pid!=0 && current==pid && Game(handle);
        };
    }
    public bool Tracking=>attempt!=null;
    public string Status=>Listening?Words.CtrlCInPoE:Words.UseManualInspection;
    internal static bool DetailKey()=>Down(Keys.F8) && !Down(Keys.ControlKey) && !Down(Keys.ShiftKey) && !Down(Keys.Menu) &&
        (Game(GetForegroundWindow()) || Form.ActiveForm is Home);
    static bool Down(Keys key)=>(GetAsyncKeyState((int)key)&0x8000)!=0;
    static bool Pressed(Keys key)=>(GetAsyncKeyState((int)key)&0x8001)!=0;
    public GameCopy(Session session){
        app=session;
        CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
        timeout.Tick+=(_,_)=>Cancel();
        retryRead.Tick+=(_,_)=>Consume();
    }
    public void Apply(){
        Cancel();
        if(Listening)RemoveClipboardFormatListener(Handle);
        last=GetClipboardSequenceNumber();
        Listening=app.S.AutoCopy && AddClipboardFormatListener(Handle);
    }
    internal static bool GameTitle(string name)=>name.Trim().Equals("Path of Exile 2",StringComparison.OrdinalIgnoreCase);
    static bool Game(nint window){
        if(window==0)return false;
        var name=new StringBuilder(96);
        GetWindowText(window,name,name.Capacity);
        return GameTitle(name.ToString());
    }
    static InventoryPoint? PointInGame(nint window){
        var point=Cursor.Position;
        if(!GetClientRect(window,out var rect)||!ScreenToClient(window,ref point))return null;
        return InventoryPoint.FromClient(rect.Width,rect.Height,point.X,point.Y);
    }
    static bool Current(CopyTicket ticket){
        var window=GetForegroundWindow();
        GetWindowThreadProcessId(window,out uint pid);
        nint owner=GetClipboardOwner();
        uint writer=0;
        if(owner!=0 && GetWindowThreadProcessId(owner,out writer)==0)return false;
        return ticket.Matches(GetClipboardSequenceNumber(),window,pid,writer) && Game(window);
    }
    bool consuming;
    void Updated(){
        if(!Listening || consuming)return;
        uint id=Sequence;
        if(id==0 || id==last)return;
        last=id;
        if(GetClipboardOwner()==Handle)return;
        var window=GetForegroundWindow();
        var previous=window==source && attempt?.Started==false?attempt:null;
        Cancel();
        if(!Game(window))return;
        GetWindowThreadProcessId(window,out uint game);
        nint owner=GetClipboardOwner();
        uint writer=0;
        if(owner!=0)GetWindowThreadProcessId(owner,out writer);
        bool fromGameProcess=owner!=0 && writer==game;
        if(!fromGameProcess && (!Pressed(Keys.ControlKey)||!Pressed(Keys.C)))return;
        var ticket=new CopyTicket(id,window,game);
        if(!Current(ticket))return;
        Haste.For(Haste.Moment);
        app.OnGame(game);
        source=window;sourceProcess=game;
        pendingCopy=ticket;copyPoint=PointInGame(window);retries=0;carried=previous;
        Consume();
    }
    void Consume(){
        retryRead.Stop();
        var ticket=pendingCopy;
        if(!Listening || !Current(ticket)){Cancel();return;}
        string? raw=ReadCopy(ticket);
        if(raw==null){
            int wait=CopyTicket.Delay(retries++);
            if(wait>0){retryRead.Interval=wait;retryRead.Start();}
            else{Cancel();app.ClipboardUnavailable();}
            return;
        }
        if(raw.Length==0 || !Current(ticket)){Cancel();return;}
        consuming=true;
        try{app.AutoInspect(copyPoint,ticket.Sequence,raw);}
        finally{carried=null;consuming=false;}
    }
    public bool Arm(Item item,InventoryPoint from){
        if(!Listening || source==0 || GetForegroundWindow()!=source || !from.InBag)return false;
        if(!Mouse(true))return false;
        attempt=carried?.Owner==app.P?carried:new BagBatch(app.P);
        attempt.Add(item,from,Environment.TickCount64);
        timeout.Start();
        return true;
    }
    #if VERIFY_UI
    internal void PreviewListening()=>Listening=true;
    internal bool TestMouseRegistration()=>Mouse(true)&&Mouse(false);
    #endif
    bool Mouse(bool enable){
        // Mouse only. No keyboard hook, no suppression, no synthetic events.
        var device=new Device{Page=1,Usage=2,Flags=enable?0x100u:1u,Target=enable?Handle:0};
        return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>());
    }
    void Input(nint handle){
        if(attempt==null)return;
        uint count=(uint)Marshal.SizeOf<MouseData>();
        uint read=GetRawInputData(handle,0x10000003,out var mouse,ref count,(uint)Marshal.SizeOf<Header>());
        if(read==uint.MaxValue || mouse.Info.Type!=0)return;
        if(source!=GetForegroundWindow()){Cancel();return;}
        if(mouse.Buttons==0 || app.Overlay?.OverClose(Cursor.Position)==true)return;
        if(source!=GetForegroundWindow() || attempt.Owner!=app.P || !app.S.AutoTrack ||
           Down(Keys.ControlKey)||Down(Keys.ShiftKey)||Down(Keys.Menu)||PointInGame(source) is not InventoryPoint at){
            Cancel();return;
        }
        var edge=mouse.Buttons switch{1=>ButtonEdge.LeftDown,2=>ButtonEdge.LeftUp,_=>ButtonEdge.Cancel};
        var pending=attempt;
        string? slot=pending.Step(edge,at,Environment.TickCount64);
        if(!pending.Done)return;
        Cancel();
        if(slot!=null)app.ApplyAutomatic(slot,pending.Candidate!,true);
    }
    protected override void WndProc(ref Message m){
        try{
            if(m.Msg==0x031D)Updated();
            else if(m.Msg==0x00FF)Input(m.LParam);
        }finally{base.WndProc(ref m);}
    }
    public void Cancel(){
        retryRead.Stop();pendingCopy=default;if(!consuming)carried=null;
        timeout.Stop();
        if(attempt!=null)Mouse(false);
        attempt=null;
    }
    public void Dispose(){
        Cancel();
        if(Listening)RemoveClipboardFormatListener(Handle);
        retryRead.Dispose();timeout.Dispose();DestroyHandle();
    }
}
