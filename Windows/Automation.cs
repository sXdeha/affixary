namespace Lens;

internal sealed partial class Session
{
    readonly System.Windows.Forms.Timer poll=new(){Interval=4000};
    ProgressLog progress=new(),tail=new();
    string? logPath;
    bool logAvailable,reading,closing;
    int generation;
    internal string LastArea=>S.AutoProgress && logAvailable?progress.ZoneText:"";
    internal string ProgressLabel=>!S.AutoProgress?Words.LogTrackingOff:!logAvailable?Words.WaitingForPoEClientTxt:
        P.Progress is LevelEvent e?$"Client.txt   /   {e.Character}   /   Level {e.Level}":Words.NoUniqueLevelMatchSet;
    internal string AreaLabel=>LastArea!=""?Words.LastZone+LastArea:string.Join("   /   ",new[]{P.Act,P.Area}.Where(t=>t!=""));
    internal readonly List<Item> Recent=new();
    #if VERIFY_UI
    internal Advice? Loot=>Results.Count==0?null:SmartLoot.Decide(P,Results,S.PreferGold);
    #endif
    internal void Remember(){
        if(Selected is not Result r || P.Gear.ContainsValue(r.Next.Raw))return;
        Recent.RemoveAll(x=>x.Raw==r.Next.Raw);
        Recent.Insert(0,r.Next);
        if(Recent.Count>16)Recent.RemoveAt(16);
        foreach(string old in copied.Keys.Where(k=>!Recent.Any(x=>x.Raw==k)).ToArray())copied.Remove(old);
        copied[r.Next.Raw]=Environment.TickCount64;
    }
    // Finds the player most likely still has. The game does not say when one is sold, so older copies are left out.
    readonly Dictionary<string,long> copied=new();
    internal const long Kept=30*60*1000;
    internal Item[] Finds(Item item)=>Recent.Where(x=>x.Raw!=item.Raw && !P.Gear.ContainsValue(x.Raw) && copied.TryGetValue(x.Raw,out long at) && Environment.TickCount64-at<Kept).ToArray();
    internal LootReply? Known(Item item)=>Reviews.Find(P,[item],null,Route).FirstOrDefault();
    internal void Recheck(Item item){
        Reset();Results=Compare.All(P,item);Open(2);
    }
    static string? Locate(){
        string? steam=null;
        try{steam=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}catch(Exception){}
        var program=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var paths=new List<string>{Path.Combine(program,"Grinding Gear Games","Path of Exile 2"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Grinding Gear Games","Path of Exile 2")};
        if(steam!=null)paths.Add(Path.Combine(steam,"steamapps","common","Path of Exile 2"));
        foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed))
            paths.Add(Path.Combine(drive.Name,"SteamLibrary","steamapps","common","Path of Exile 2"));
        return paths.Select(d=>Path.Combine(d,"logs","Client.txt")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }
    internal void ConfigureProgress(){
        generation++;poll.Stop();logPath=null;logAvailable=false;progress=new();tail=new();
        foreach(var profile in S.Profiles)profile.Progress=null;
        CheckMemory();
        if(!S.AutoProgress)return;
        if(testing)return;
        poll.Interval=4000;poll.Start();ReadProgress();
    }
    #if VERIFY_UI
    internal void VerifyProgress()=>ReadProgress();
    #endif
    internal void LinkProgress(){
        bool save=false;
        foreach(var p in S.Profiles){
            var ev=logAvailable && S.AutoProgress?progress.Match(p):null;
            if(ev!=null && (!p.Name.Equals(ev.Character,StringComparison.OrdinalIgnoreCase) || ev.Level<Math.Max(p.Level,p.LastLogLevel) || BuildFit.LevelFloor(p,p.Equipped())>ev.Level))ev=null;
            p.Progress=ev;
            if(p.RememberLevel(ev))save=true;
        }
        CheckMemory();
        if(save)PersistMemory();
    }
    void ReadProgress(){
        if(reading||closing||!S.AutoProgress)return;
        reading=true;int id=generation;
        string? path=logPath;
        var reader=tail;
        _=Task.Run(()=>{
            ProgressLog? change=null;
            try{
                path??=Locate();
                if(path==null||!File.Exists(path))path=null;
                else if(reader.Poll(path))change=reader.Snapshot();
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException){
                path=null;
            }
            try{
                dispatch.BeginInvoke(()=>ReceiveProgress(id,path,change));
            }catch(InvalidOperationException){ /* The tray application has exited. */ }
        });
    }
    void ReceiveProgress(int id,string? path,ProgressLog? change){
        reading=false;
        if(closing || generation!=id)return;
        bool available=path!=null;
        bool changed=available!=logAvailable || change!=null;
        logPath=path;
        if(!available){tail=new();progress=new();}
        if(change!=null)progress=change;
        poll.Interval=available?4000:30000;
        if(!changed)return;
        if(available==logAvailable && change!=null && progress.LastZone==change.LastZone &&
           S.Profiles.All(p=>progress.Match(p)==change.Match(p))){progress=change;return;}
        logAvailable=available;
        var old=P.Progress;
        LinkProgress();
        if(old!=P.Progress && Selected is Result current){
            Results=Compare.All(P,current.Next);
            Chosen=Math.Max(0,Results.FindIndex(r=>r.Slot==current.Slot));
            if(Overlay is {IsAnswer:false,IsLoading:false})Overlay.Close();
        }
        if(Window?.Page is 0 or 1 or 2 or 5 or 6 or 7 or 8)Window.RefreshPage();
    }
}
