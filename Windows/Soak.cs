#if VERIFY_UI
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
namespace Lens;

// Explicit opt-in test build only. No hook, tray, user data, real clipboard or Desktop bridge.
internal static class Soak {
    [DllImport("user32.dll")]static extern uint GetGuiResources(IntPtr h,int kind);
    internal static void Run(string target,int seconds){
        try{
            if(seconds<30 || seconds>86400)throw new ArgumentOutOfRangeException(nameof(seconds));
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var state=new State{ChatMode=true,ShowOverlay=false};
            var items=Directory.GetFiles("Tests/Fixtures","*.txt").Order().Select(File.ReadAllText).Where(x=>Reader.Parse(x).Kind!="").ToArray();
            int n=0,loops=0;
            using var s=new Session(new Store(target+".scratch"),state,()=>items[n++%items.Length]);
            using var home=new Home(s,0);
            using var proc=Process.GetCurrentProcess();
            var clock=Stopwatch.StartNew();
            using var output=new StreamWriter(new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
            output.WriteLine("seconds scans overlays wsMiB privateMiB managedMiB gdi user cpuMs");
            void Sample(){
                proc.Refresh();
                output.WriteLine($"{clock.Elapsed.TotalSeconds:F1} {n} {loops} {proc.WorkingSet64/1048576d:F2} {proc.PrivateMemorySize64/1048576d:F2} {GC.GetTotalMemory(false)/1048576d:F2} {GetGuiResources(proc.Handle,0)} {GetGuiResources(proc.Handle,1)} {proc.TotalProcessorTime.TotalMilliseconds:F0}");
            }
            var next=TimeSpan.FromSeconds(30);
            do{
                state.UiLanguage=loops%2==0?"tr":"en";state.ReplyLanguage=loops%4<2?"en":"tr";Words.Apply(state);
                for(int i=0;i<10;i++)s.AutoInspect(null);
                home.ExercisePages(1);
                using(var popup=new Popup(s,null,"GPT  /  ",Session.DemoCards()){TestOffscreen=true}){
                    popup.Display();popup.ToggleDetails();popup.Close();
                }
                loops++;
                Application.DoEvents();
                if(loops==1 || clock.Elapsed>=next){
                    Sample();if(loops>1)next+=TimeSpan.FromSeconds(30);
                }
                Thread.Sleep(480);
            }while(clock.Elapsed.TotalSeconds<seconds);
            Sample();
        }catch(Exception ex){File.WriteAllText(target+".err",ex.ToString());Environment.ExitCode=1;}
    }
}
#endif
