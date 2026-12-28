using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Security.Cryptography;
using Microsoft.Win32;

[assembly:AssemblyTitle("Affixary Update")]

internal static class Update {
    // Exile Lens became Affixary in 1.9.0. Installations under either name are found, and files end up under the new one.
    const string Brand="Affixary",Former="ExileLens",Shortcut="Affixary.lnk",FormerShortcut="Exile Lens.lnk";
#if ROLLBACK
    static string Title{get{return "Affixary "+Release.Version+Runtime.T(" geri dönüş"," rollback");}}
#else
    const string Title="Affixary "+Release.Version;
#endif
    static readonly string[] Files={Brand+".Core.dll",Brand+".dll",Brand+".deps.json",Brand+".runtimeconfig.json","README.md","Setup.ps1",Brand+".exe"};
    // The way out belongs to an installation, a portable copy has none. 1.23.4 and older put one there that Windows blocks.
    const string Exit="Uninstall.cmd";
    static IEnumerable<string> Parts(string dir){
        foreach(var name in Files)yield return name;
        if(File.Exists(Path.Combine(dir,".lens-install")) && Assembly.GetExecutingAssembly().GetManifestResourceInfo("payload."+Exit)!=null)yield return Exit;
    }
    static string FormerName(string name){return name.StartsWith(Brand+".")?Former+name.Substring(Brand.Length):name;}
    sealed class Step {
        // Fresh is null when a file under the former name is only set aside.
        public string Path,Fresh,Previous,Name,Hash;
        public bool Existed;
    }
    static byte[] Embedded(string name) {
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload."+name))
        using(var data=new MemoryStream()){
            if(input==null)throw new InvalidDataException(name);
            input.CopyTo(data);
            return data.ToArray();
        }
    }
    static string Digest(byte[] data){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(data));
    }
    static void Check(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Runtime.T("Bağlantılı dosya veya klasör atlandı. ","Linked path skipped. ")+path);
    }
    // Any earlier release can move straight to this one. Newer files are never replaced by older ones.
    static bool Accepted(FileVersionInfo v){
        if(v.FilePrivatePart!=0)return false;
        var version=new Version(v.FileMajorPart,v.FileMinorPart,v.FileBuildPart);
#if ROLLBACK
        return version>=new Version(1,9,0) && version<=Release.Newest;
#else
        return version>=new Version(0,2,0) && version<=Release.Newest;
#endif
    }
    static bool Marked(string dir){return File.Exists(Path.Combine(dir,"portable.flag"))||File.Exists(Path.Combine(dir,".lens-install"));}
    static string Plain(string dir){return Path.GetFullPath(dir).TrimEnd('\\');}
    static bool Same(string a,string b){return String.Equals(Plain(a),Plain(b),StringComparison.OrdinalIgnoreCase);}
    // The copy that asked for the update is replaced wherever it lives, together with the usual two places.
    static List<string> Find(string desktop,string local,string from){
        var found=new List<string>();
        foreach(var brand in new[]{Brand,Former}){
            var dir=Path.Combine(desktop,brand);
            if(File.Exists(Path.Combine(dir,"portable.flag")))found.Add(dir);
            dir=Path.Combine(local,brand);
            if(File.Exists(Path.Combine(dir,".lens-install")))found.Add(dir);
        }
        if(from!=null && Directory.Exists(from) && Marked(from) && !found.Exists(dir=>Same(dir,from)))found.Add(Plain(from));
        if(found.Count==0)throw new IOException(Runtime.T("Affixary veya Exile Lens kurulumu bulunamadı.","No Affixary or Exile Lens installation found."));
        foreach(var dir in found)Check(dir);
        return found;
    }
    static bool Named(string dir,string name){return String.Equals(Path.GetFileName(dir),name,StringComparison.OrdinalIgnoreCase);}
    static string Renamed(string dir){return Path.Combine(Path.GetDirectoryName(dir),Brand);}
    static bool Taken(string path){return Directory.Exists(path)||File.Exists(path);}
    static void Install(string desktop,string local,string from){
        var found=Find(desktop,local,from);
        Replace(found);
        // Both releases of the folder name work, so a folder in use simply keeps its former name.
        foreach(var dir in found){
            if(!Named(dir,Former) || Taken(Renamed(dir)))continue;
            try{Directory.Move(dir,Renamed(dir));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static void Replace(List<string> found){
        var plans=new List<Step>();
        var retired=new List<Step>();
        foreach(var dir in found){
            foreach(var name in Parts(dir)){
                string path=Path.Combine(dir,name),former=Path.Combine(dir,FormerName(name));
                bool here=File.Exists(path),before=former!=path && File.Exists(former);
                // This package carries every file, so one that is missing is put back. Find has already seen the mark of an installation.
                foreach(var file in new[]{here?path:null,before?former:null}){
                    if(file==null)continue;
                    Check(file);
                    if((name.EndsWith(".exe")||name.EndsWith(".dll")) && !Accepted(FileVersionInfo.GetVersionInfo(file)))
                        throw new IOException(Runtime.T("Beklenmeyen sürüm. ","Unexpected version. ")+file);
                }
                var hash=Digest(Embedded(name));
                if(!here || Digest(File.ReadAllBytes(path))!=hash){
                    var ticket=path+"."+Guid.NewGuid().ToString("N");
                    plans.Add(new Step{Path=path,Fresh=ticket+".new",Previous=ticket+".previous",Name=name,Hash=hash,Existed=here});
                }
                if(before)retired.Add(new Step{Path=former,Previous=former+"."+Guid.NewGuid().ToString("N")+".previous",Existed=true});
            }
        }
        // New files go in before former names are set aside, so an interrupted run always leaves one of the two.
        plans.AddRange(retired);
        var started=new List<string>();
        var pending=new List<string>();
        var torn=new List<string>();
        const string marker="ExileLens program files";
        foreach(var dir in found){
            var path=Path.Combine(dir,".lens-update.pending");
            if(File.Exists(path)){
                Check(path);
                // A mark that breaks off was written before any program file changed, see below. It is replaced.
                var text=File.ReadAllText(path).Trim('\0');
                if(!marker.StartsWith(text,StringComparison.Ordinal))throw new InvalidDataException(path);
                if(text!=marker)torn.Add(path);
            }
            pending.Add(path);
        }
        var drafts=new List<string>();
        int applied=0;
        try{
            foreach(var file in plans){
                if(file.Fresh==null)continue;
                using(var stream=new FileStream(file.Fresh,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var data=Embedded(file.Name);
                    stream.Write(data,0,data.Length);
                    stream.Flush(true);
                }
                if(Digest(File.ReadAllBytes(file.Fresh))!=file.Hash)throw new InvalidDataException(file.Path);
            }
            foreach(var path in pending){
                if(File.Exists(path) && !torn.Contains(path))continue;
                // The mark appears complete or not at all. While it is there the app does not open.
                var draft=path+".new";
                drafts.Add(draft);
                if(File.Exists(draft))Check(draft);
                using(var stream=new FileStream(draft,FileMode.Create,FileAccess.Write,FileShare.None)){
                    var bytes=System.Text.Encoding.ASCII.GetBytes(marker);
#if FIXTURE
                    if(Environment.GetEnvironmentVariable("LENS_FIXTURE_FULL")=="1" && path.Contains("Local"))throw new IOException("Disk full");
#endif
                    stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                }
                if(torn.Contains(path))File.Delete(path);
                File.Move(draft,path);
                started.Add(path);
            }
            foreach(var file in plans){
                if(file.Fresh==null)File.Move(file.Path,file.Previous);
                else if(file.Existed)File.Replace(file.Fresh,file.Path,file.Previous);
                else File.Move(file.Fresh,file.Path);
                applied++;
                if(file.Fresh!=null && Digest(File.ReadAllBytes(file.Path))!=file.Hash)throw new InvalidDataException(file.Path);
            }
        }catch{
            var failed=new List<string>();
            for(int j=applied-1;j>=0;j--){
                var file=plans[j];
                try{
                    if(file.Fresh==null)File.Move(file.Previous,file.Path);
                    else if(file.Existed)File.Replace(file.Previous,file.Path,null);
                    else File.Delete(file.Path);
                }catch{failed.Add(file.Existed?file.Previous:file.Path);}
            }
            if(failed.Count>0)throw new IOException(Runtime.T("Önceki dosyalar şu konumda korundu.\n","Previous files were retained here.\n")+String.Join("\n",failed));
            foreach(var path in started)File.Delete(path);
            throw;
        }finally{
            foreach(var file in plans)try{if(file.Fresh!=null && File.Exists(file.Fresh))File.Delete(file.Fresh);}catch(IOException){}
            foreach(var draft in drafts)try{File.Delete(draft);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        foreach(var path in pending)File.Delete(path);
        foreach(var file in plans)try{File.Delete(file.Previous);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    // Shortcuts and automatic start follow the program. A failure here never undoes a finished update.
    static void Relink(string desktop,string local,string programs,string[] pins,string runKey){
        foreach(var root in new[]{local,desktop}){
            string flag=root==local?".lens-install":"portable.flag",exe=null;
            foreach(var brand in new[]{Brand,Former})
                if(exe==null && File.Exists(Path.Combine(root,brand,flag)) && File.Exists(Path.Combine(root,brand,Brand+".exe")))exe=Path.Combine(root,brand,Brand+".exe");
            if(exe==null)continue;
            var stale=new List<string>();
            foreach(var brand in new[]{Brand,Former})foreach(var program in new[]{Brand,Former}){
                var path=Path.Combine(root,brand,program+".exe");
                if(!File.Exists(path))stale.Add(path);
            }
            foreach(var dir in new[]{programs,desktop})try{
                string old=Path.Combine(dir,FormerShortcut),link=Path.Combine(dir,Shortcut);
                if(!File.Exists(old) || !Retarget(old,stale,exe))continue;
                if(!File.Exists(link))File.Move(old,link);
            }catch(Exception){}
            foreach(var dir in pins)try{
                if(Directory.Exists(dir))foreach(var link in Directory.GetFiles(dir,"*.lnk"))Retarget(link,stale,exe);
            }catch(Exception){}
            try{
                using(var key=Registry.CurrentUser.OpenSubKey(runKey,true)){
                    var value=key==null?null:key.GetValue(Former) as string;
                    if(value!=null && stale.Exists(path=>String.Equals(value,"\""+path+"\" --tray",StringComparison.OrdinalIgnoreCase))){
                        key.SetValue(Brand,"\""+exe+"\" --tray");
                        key.DeleteValue(Former,false);
                    }
                }
            }catch(Exception){}
        }
    }
    static bool Retarget(string path,List<string> stale,string exe){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        string target=link.TargetPath;
        if(!stale.Exists(old=>String.Equals(old,target,StringComparison.OrdinalIgnoreCase)))return false;
        link.TargetPath=exe;link.WorkingDirectory=Path.GetDirectoryName(exe);link.IconLocation=exe+",0";link.Save();
        return true;
    }
#if FIXTURE
    [STAThread] static int Main(string[] args){
        try{
            string desktop=Path.Combine(args[0],"Desktop"),local=Path.Combine(args[0],"Local");
            Install(desktop,local,args.Length>2?args[2]:null);
            Relink(desktop,local,Path.Combine(args[0],"Programs"),new[]{Path.Combine(args[0],"Pins")},args.Length>1?args[1]:@"Software\AffixaryFixtureMissing");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex.Message);return 1;}
    }
#else
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
#if REHEARSAL
    // The whole run on temporary folders, with its own lock and no message box. See Tests/VerifyRestart.ps1.
    const string Gate=@"Local\AffixaryRehearsal",RunKey=@"Software\AffixaryRehearsalMissing";
    static readonly string Root=Environment.GetEnvironmentVariable("AFFIXARY_REHEARSAL");
    static string Folder(Environment.SpecialFolder id){return Path.Combine(Root,id==Environment.SpecialFolder.LocalApplicationData?"Local":id.ToString());}
    static DialogResult Tell(string text,MessageBoxButtons buttons,MessageBoxIcon icon){File.AppendAllText(Path.Combine(Root,"told.txt"),text+"\n");return DialogResult.Cancel;}
#else
    const string Gate=@"Local\ExileLens_0_1",RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Folder(Environment.SpecialFolder id){return Environment.GetFolderPath(id);}
    static DialogResult Tell(string text,MessageBoxButtons buttons,MessageBoxIcon icon){return MessageBox.Show(text,Title,buttons,icon);}
#endif
    [STAThread] static int Main(string[] args){
        bool applyOnly=args.Length==1 && args[0]=="--apply-only";
        string from=null;
        for(int i=0;i<args.Length;i++){
            if(args[i]=="--from" && i+1<args.Length)from=args[++i];
            else if(args[i]=="--tr")Runtime.Turkish=true;
        }
        try{
            Application.EnableVisualStyles();
            // A working directory inside the program folder would keep that folder from being renamed.
            Directory.SetCurrentDirectory(Path.GetTempPath());
            Runtime.Require();
            string desktop=Folder(Environment.SpecialFolder.DesktopDirectory),local=Folder(Environment.SpecialFolder.LocalApplicationData);
            // The app that started this package is still closing. It gets a minute before anyone is asked.
            var waiting=Stopwatch.StartNew();
            for(;;){
                bool exclusive;
                using(var mutex=new Mutex(true,Gate,out exclusive)){
                    if(exclusive){
                        try{
                            Apply(desktop,local,from);
                            var pinned=Path.Combine(Folder(Environment.SpecialFolder.ApplicationData),@"Microsoft\Internet Explorer\Quick Launch\User Pinned");
                            Relink(desktop,local,Folder(Environment.SpecialFolder.Programs),new[]{Path.Combine(pinned,"TaskBar"),Path.Combine(pinned,"StartMenu")},RunKey);
                            try{SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}catch{}
                        }finally{mutex.ReleaseMutex();}
                        break;
                    }
                }
                if(applyOnly)return 2;
                if(from!=null && waiting.ElapsedMilliseconds<60000){Thread.Sleep(150);continue;}
                if(Tell(Runtime.T("Uygulama açık. Sistem tepsisinden çıkıp yeniden dene.","The app is running. Exit it from the system tray and retry."),MessageBoxButtons.RetryCancel,MessageBoxIcon.Information)!=DialogResult.Retry)return 2;
            }
            if(applyOnly)return 0;
            string target=null;
            if(from!=null)foreach(var dir in new[]{from,Renamed(Plain(from))})if(target==null && File.Exists(Path.Combine(dir,Brand+".exe")))target=dir;
            if(target==null){
                var found=Find(desktop,local,null);
                target=found.Find(dir=>File.Exists(Path.Combine(dir,".lens-install")))??found[0];
            }
            Open(target,from==null?"--tray":"--updated");
            return 0;
        }catch(Exception ex){
            if(!applyOnly)Tell((from==null?Runtime.T("Güncelleme tamamlanamadı. Aynı paketi yeniden çalıştır.","Could not finish. Run the same package again."):
                Runtime.T("Güncelleme tamamlanamadı. Affixary yeniden açılıyor.","The update could not finish. Affixary opens again."))+"\n"+ex.Message,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            // Whoever pressed Update gets the app back, with the version that was there before.
            if(from!=null)try{Open(from,"");}catch(Exception){}
            return 1;
        }
    }
    static void Open(string dir,string arguments){
        using(Process.Start(new ProcessStartInfo(Path.Combine(dir,Brand+".exe"),arguments){WorkingDirectory=dir,UseShellExecute=false})){}
    }
    // Virus scanners may hold a file for a moment after the app closed. Every attempt restores the old files first.
    static void Apply(string desktop,string local,string from){
        for(int attempt=1;;attempt++){
            try{Install(desktop,local,from);return;}
            catch(IOException){if(from==null || attempt==5)throw;}
            catch(UnauthorizedAccessException){if(from==null || attempt==5)throw;}
            Thread.Sleep(700);
        }
    }
#endif
}
