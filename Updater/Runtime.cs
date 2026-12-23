using System;
using System.IO;

internal static class Runtime {
    public const string Download="https://dotnet.microsoft.com/download/dotnet/10.0";
    // English unless the app that started the package is used in Turkish.
    public static bool Turkish=false;
    public static string T(string tr,string en){return Turkish?tr:en;}
    public static void Verify(string root){
        var dir=Path.Combine(root,"shared","Microsoft.WindowsDesktop.App");
        if(Directory.Exists(dir) && File.Exists(Path.Combine(root,"dotnet.exe"))){
            foreach(var sub in Directory.GetDirectories(dir,"10.0.*")){
                Version v;
                if(Version.TryParse(Path.GetFileName(sub),out v) && v.Major==10 && v.Minor==0 &&
                   File.Exists(Path.Combine(sub,"System.Windows.Forms.dll")) &&
                   File.Exists(Path.Combine(root,"shared","Microsoft.NETCore.App",v.ToString(),"coreclr.dll")))return;
            }
        }
        throw new IOException(T("Microsoft .NET 10 Desktop Runtime (Windows x64) kurup yeniden dene.",
            "Install Microsoft .NET 10 Desktop Runtime for Windows x64, then retry.")+
            "\n"+Download);
    }
    public static void Require(){
        Verify(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet"));
    }
}
