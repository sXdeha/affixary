using System;
using System.IO;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
[assembly:AssemblyTitle("Affixary Setup")]

internal static class Setup {
    const string Title="Affixary "+Release.Version;
    static readonly string[] Files={"Affixary.Core.dll","Affixary.dll","Affixary.deps.json","Affixary.runtimeconfig.json","README.md","Setup.ps1","Uninstall.cmd","Affixary.exe",".lens-install"};
    static void Check(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Runtime.T("Bağlantılı klasör atlandı. ","Linked folder skipped. ")+path);
    }
    static void Stage(string path,string name){
        using(var src=name==".lens-install" ? new MemoryStream(System.Text.Encoding.ASCII.GetBytes(Release.Version)) :
            Assembly.GetExecutingAssembly().GetManifestResourceStream("payload."+name)){
            if(src==null)throw new InvalidDataException(name);
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                src.CopyTo(output);output.Flush(true);
            }
            src.Position=0;
            using(var sha=SHA256.Create())
            using(var disk=File.OpenRead(path))
                if(!String.Equals(Convert.ToBase64String(sha.ComputeHash(src)),Convert.ToBase64String(sha.ComputeHash(disk))))
                    throw new InvalidDataException(name);
        }
    }
    static string Former(string stage,string path){return Path.Combine(stage,"previous."+Path.GetFileName(path));}
    static bool Ours(string file){return File.Exists(file) && FileVersionInfo.GetVersionInfo(file).ProductName=="Affixary.Core";}
    static void Install(string dest){
        // Records of an existing Exile Lens installation move with the Update package. Setup must not split them.
        if(File.Exists(Path.Combine(Path.GetDirectoryName(dest),"ExileLens",".lens-install")))
            throw new IOException(Runtime.T("Exile Lens kurulu. Affixary'ye geçmek için Update paketini kullan.","Exile Lens is installed. Use the Update package to move to Affixary."));
        bool kept=Directory.Exists(dest);
        // A reinstall that stopped before its mark leaves program files without one. Update does not know such a folder, so Setup finishes it.
        bool stopped=kept && !File.Exists(Path.Combine(dest,".lens-install")) && Ours(Path.Combine(dest,Files[0]));
        var left=new List<string>();
        if(kept){
            Check(dest);
            foreach(var path in Directory.GetFileSystemEntries(dest)){
                Check(path);
                if(stopped && File.Exists(path) && Array.IndexOf(Files,Path.GetFileName(path))>=0){left.Add(path);continue;}
                if(!Directory.Exists(path)||!String.Equals(Path.GetFileName(path),"Data",StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Runtime.T("Klasör kullanımda. Mevcut kurulum için Update paketini kullan.","Folder in use. For an existing installation use the Update package."));
            }
        }
        var stage=dest+".stage-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try{
            foreach(var name in Files)Stage(Path.Combine(stage,name),name);
            if(!kept){Directory.Move(stage,dest);return;}
            // Reinstall alongside a retained Data directory. Never move, open or copy user records.
            // What a stopped reinstall left waits in the stage until the new files are in place. The library that tells whose folder
            // this is leaves last and arrives first, so a stop at any moment can be finished by the next run.
            var installed=new Stack<string>();var aside=new Stack<string>();
            left.Sort((a,b)=>Array.IndexOf(Files,Path.GetFileName(b))-Array.IndexOf(Files,Path.GetFileName(a)));
            try{
                foreach(var path in left){File.Move(path,Former(stage,path));aside.Push(path);}
                foreach(var name in Files){
                    var path=Path.Combine(dest,name);
                    File.Move(Path.Combine(stage,name),path);
                    installed.Push(path);
                }
            }catch{
                while(installed.Count>0)File.Delete(installed.Pop());
                while(aside.Count>0){var path=aside.Pop();File.Move(Former(stage,path),path);}
                throw;
            }
        }finally{
            if(Directory.Exists(stage)){
                foreach(var name in Files)File.Delete(Path.Combine(stage,name));
                // Windows keeps the old file of a program that still runs. That is no reason to call the setup failed.
                try{
                    foreach(var name in Files)File.Delete(Former(stage,name));
                    Directory.Delete(stage);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
#if FIXTURE
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length>1)Runtime.Verify(args[1]);else Runtime.Require();
            Install(args[0]);return 0;
        }catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
#else
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
    static void Link(string path,string exe){
        if(File.Exists(path))return;
        dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=ws.CreateShortcut(path);
        link.TargetPath=exe;link.WorkingDirectory=Path.GetDirectoryName(exe);link.IconLocation=exe+",0";link.Save();
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        string dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Affixary");
        string exe=Path.Combine(dest,"Affixary.exe");
        try{Runtime.Require();}
        catch(IOException){
            // The player downloads and installs the runtime, Setup only shows where it is.
            if(MessageBox.Show(Runtime.T("Affixary için ücretsiz Microsoft .NET 10 Desktop Runtime (x64) gerekiyor.\n\nİndirme sayfası açılsın mı? Kurduktan sonra bu dosyayı yeniden çalıştır.",
                "Affixary needs the free Microsoft .NET 10 Desktop Runtime (x64).\n\nOpen the download page? Install it, then run this file again."),Title,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
                Process.Start(new ProcessStartInfo(Runtime.Download){UseShellExecute=true});
            return 1;
        }
        try{
            if(MessageBox.Show(Runtime.T("Affixary bu kullanıcı için kurulsun mu?","Install Affixary for this user?")+"\n"+dest,Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return 2;
            bool first;
            using(var mutex=new Mutex(true,@"Local\ExileLens_0_1",out first)){
                if(!first)throw new IOException(Runtime.T("Önce Affixary'yi sistem tepsisinden kapat.","Exit Affixary from the system tray first."));
                try{Install(dest);SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}finally{mutex.ReleaseMutex();}
            }
        }catch(Exception e){MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
        try{
            foreach(var target in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.DesktopDirectory}){
                var dir=Environment.GetFolderPath(target);
                if(Directory.Exists(dir))Link(Path.Combine(dir,"Affixary.lnk"),exe);
            }
            Process.Start(new ProcessStartInfo(exe){WorkingDirectory=dest,UseShellExecute=false});
        }catch(Exception e){
            MessageBox.Show(Runtime.T("Kuruldu. Elle açabilirsin.","Installed. Open the program manually.")+"\n"+exe+"\n"+e.Message,Title);
        }
        return 0;
    }
#endif
}
