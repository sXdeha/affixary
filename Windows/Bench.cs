#if VERIFY_UI
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
namespace Lens;

// Isolated instrumented session. No tray, actual clipboard, keystrokes, disk writes to the profile, or ChatGPT.
internal static class Bench {
    [DllImport("user32.dll")]static extern uint GetGuiResources(IntPtr process,uint flag);
    public static void Run(string output){
        try{
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var s=new Store(Environment.GetEnvironmentVariable("LENS_PREVIEW_PROFILE")!).Load();
            s.ChatMode=true;s.ShowOverlay=false;
            var items=new[]{"SoulStinger","MorbidWhorl","WrathCoat","LoathPalm","StormCore"}.Select(name=>File.ReadAllText($"Tests/Fixtures/{name}.txt")).ToArray();
            int n=0;
            using var app=new Session(new Store(output+".scratch"),s,()=>items[n++%items.Length]);
            using var process=Process.GetCurrentProcess();
            File.WriteAllText(output,$"slots={s.Active.Gear.Count} skills={s.Active.Skills.Count} cpu={Environment.ProcessorCount}\n");
            void Scan(int count){
                for(int i=0;i<count;i++){app.AutoInspect(null);if(app.Draft==""||app.Selected==null)throw new Exception("invalid workload");}
            }
            void Sample(string name,Action work){
                GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
                process.Refresh();
                var before=process.TotalProcessorTime;var ticks=Stopwatch.StartNew();
                long alloc=GC.GetTotalAllocatedBytes(true);
                work();
                long bytes=GC.GetTotalAllocatedBytes(true)-alloc;
                ticks.Stop();process.Refresh();
                var cpu=(process.TotalProcessorTime-before).TotalMilliseconds;
                File.AppendAllText(output,$"{name} wallMs={ticks.Elapsed.TotalMilliseconds:F1} cpuMs={cpu:F1} WS_MiB={process.WorkingSet64/1048576d:F2} peak={process.PeakWorkingSet64/1048576d:F2} private={process.PrivateMemorySize64/1048576d:F2} alloc_MiB={bytes/1048576d:F3} retained={GC.GetTotalMemory(true)/1048576d:F2} gdi={GetGuiResources(process.Handle,0)} user={GetGuiResources(process.Handle,1)}\n");
            }
            Scan(10);
            Thread.Sleep(5000); // Let background tiered JIT work settle before sampling idle CPU.
            var log=output+".logfixture";
            File.WriteAllText(log,"2026/01/01 12:00:00 123 ab [DEBUG Client 1] Generating level 2 area \"G1_town\" with seed 1\n");
            app.BeginMeasuredLog(log);
            Sample("idle",()=>{

                using var timer=new System.Windows.Forms.Timer{Interval=30000};
                timer.Tick+=(_,_)=>Application.ExitThread();timer.Start();Application.Run();
            });
            app.EndMeasuredLog();
            File.Delete(log);
            for(int i=0;i<3;i++)Sample("scan30",()=>Scan(30));
            using var form=new Home(app,0);
            for(int i=0;i<3;i++)Sample("rebuild30",()=>form.ExercisePages());
            for(int i=0;i<3;i++)Sample("scan300",()=>Scan(300));
            for(int i=0;i<3;i++)Sample("rebuild100",()=>form.ExercisePages(33,1));
            var elapsed=new double[300];
            for(int i=0;i<elapsed.Length;i++){
                long t=Stopwatch.GetTimestamp();
                Scan(1);
                elapsed[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            Array.Sort(elapsed);
            var samples=items.Select(text=>Reader.Parse(text)).ToArray();
            int Size(string q)=>DesktopAsk.EditorText(DesktopAsk.Request(q,"EL0123456789")).Length;
            var mean=samples.Average(item=>Size(ChatDraft.Compose(s.Active,item)));
            foreach(var sample in samples)sample.Vendor=true;
            int vendor=Size(VendorOffer.Compose(s.Active,samples));
            File.AppendAllText(output,$"localMsP50={elapsed[149]:F3} localMsP95={elapsed[284]:F3} meanChars={mean:F0} vendorChars={vendor}\n");
            // Keep the original samples intact. Recheck latency once tiering and page changes have settled.
            Scan(3000);
            Thread.Sleep(3000);
            var steady=new double[3000];
            Sample("steady3000",()=>{
                for(int i=0;i<steady.Length;i++){
                    long start=Stopwatch.GetTimestamp();
                    Scan(1);
                    steady[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
            });
            Array.Sort(steady);
            File.AppendAllText(output,$"steadyMsP50={steady[1499]:F3} steadyMsP95={steady[2849]:F3}\n");
            LootReply[] overlay=[new("Test Dagger","TAK","Off Hand için değerlendir.","9 Life","5 Dexterity"){Candidate=1}];
            void DrawCards(int count){
                for(int i=0;i<count;i++){
                    using var popup=new Popup(app,null,"GPT  /  ",overlay){TestOffscreen=true};
                    popup.Display();popup.Close();
                }
            }
            DrawCards(5);
            for(int i=0;i<3;i++)Sample("overlay100",()=>DrawCards(100));
            for(int i=0;i<3;i++)Sample("sustain5000",()=>Scan(5000));
        }catch(Exception ex){File.AppendAllText(output,ex.ToString());Environment.ExitCode=2;}
    }
}
internal sealed partial class Session {
    int logTicks;
    internal void BeginMeasuredLog(string file){
        logPath=file;S.AutoProgress=true;
        ReadProgress();
        var deadline=Stopwatch.StartNew();
        while(reading && deadline.ElapsedMilliseconds<4000){Application.DoEvents();Thread.Sleep(10);}
        if(reading)throw new Exception("Initial log read failed");
        poll.Tick+=(_,_)=>logTicks++;
        poll.Interval=4000;poll.Start();
    }
    internal void EndMeasuredLog(){
        poll.Stop();
        if(!logAvailable || progress.LastZone!="G1_town" || reading || logTicks<6)throw new Exception($"Log polling fixture failed {logTicks} {logAvailable} {reading}");
    }
}
internal sealed partial class Home {
    internal void ExercisePages(int cycles=10,int extra=0){
        _=Handle;ready=true;
        for(int j=0;j<cycles;j++){Go(0);Go(5);Go(7);}
        if(extra==1)Go(0);
        ready=false;
    }
}
#endif
