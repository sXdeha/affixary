#if VERIFY_UI
using System.Diagnostics;
using System.Net;
using System.Text.Json;
namespace Lens;
// Time from an accepted copy to the request leaving and from the answer to the verdict. The service is simulated and answers after a fixed 200 ms.
internal static class VerifyLatency {
    sealed class Echo:HttpMessageHandler {
        internal long Left,Answered;internal int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token){
            if(Interlocked.Increment(ref Calls)==1)Left=Stopwatch.GetTimestamp();
            await Task.Delay(200,token);
            Answered=Stopwatch.GetTimestamp();
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{answers=new{decision=new{choice="EQUIP",probabilities=new{EQUIP=.9,KEEP=.1}}}}))};
        }
    }
    // Which code is compiled only when the first item comes. LENS_JIT=1 writes its names beside the result.
    sealed class Compiled:System.Diagnostics.Tracing.EventListener {
        internal readonly List<string> Names=[];
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        readonly uint here=GetCurrentThreadId();
        protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source){
            if(source.Name=="Microsoft-Windows-DotNETRuntime")EnableEvents(source,System.Diagnostics.Tracing.EventLevel.Verbose,(System.Diagnostics.Tracing.EventKeywords)0x10);
        }
        protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e){
            if(e.EventName?.StartsWith("MethodLoadVerbose")==true && e.Payload is {Count:>7} p && e.OSThreadId==here)lock(Names)Names.Add($"{p[5]} {p[6]}.{p[7]}");
        }
    }
    internal static void Run(string output){
        const string gear="Item Class: Boots\nRarity: Rare\nOld Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";
        var state=new State{ShowOverlay=true,ChatMode=true,UseApi=true,QuickChecks=false,ReplySound=false,ProviderId="google"};
        Words.Apply(state);
        state.Active.Level=state.Active.SheetLevel=48;state.Active.Record("Boots",Reader.Parse(gear));
        var echo=new Echo();
        using var client=new HttpClient(echo);
        using var app=new Session(new Store(output+".scratch"),state,()=>throw new Exception("Unexpected clipboard access")){TestBridge=true};
        app.Capture.PreviewListening();
        if(!app.SaveCredential("google",DecisionModel.Id,"synthetic-test-token",false))throw new Exception("Credential");
        app.LoadRoute();app.Simulation=client;app.ToggleAsk();
        // The warm-up, when there is one, has time to finish. A player also needs longer than this to reach the first item.
        if(Environment.GetEnvironmentVariable("LENS_COLD")==null)Rehearsal.Begin(app,1);long settle=Environment.TickCount64+(Environment.GetEnvironmentVariable("LENS_COLD")==null?15000:4000);while(Environment.TickCount64<settle && !(Rehearsal.Finished && Rehearsal.Thought)){Application.DoEvents();Thread.Sleep(2);}
        var ready=$"rehearsed {Rehearsal.Finished} {Rehearsal.Thought} after {Environment.TickCount64-settle+15000} ms steps {Rehearsal.Took}{Rehearsal.Trouble}";
        var lines=new List<string>{ready};
        // LENS_ONLY=window: the home page stands open beside the game and follows.
        Home? home=null;var old=ActionButton.MotionOverride;ActionButton.MotionOverride=true;
        if(Environment.GetEnvironmentVariable("LENS_ONLY")=="window"){home=MotionRecorder.ShowRealHome(app,0,928,624);app.Window=home;for(long end=Environment.TickCount64+2500;Environment.TickCount64<end;){Application.DoEvents();Thread.Sleep(2);}}
        // LENS_ITEMS=2 stops after the first items of the session.
        int items=int.TryParse(Environment.GetEnvironmentVariable("LENS_ITEMS"),out int few)?few:6;
        for(int i=0;i<items;i++){
            var item=Reader.Parse(gear.Replace("Old Trail","New Trail "+i).Replace("+10","+"+(40+i)));
            echo.Calls=0;app.Replies.Clear();
            using var jit=i==0 && Environment.GetEnvironmentVariable("LENS_JIT")!=null?new Compiled():null;var spent=System.Runtime.JitInfo.GetCompilationTime(true);long made=System.Runtime.JitInfo.GetCompiledMethodCount(true);
            var seen=Popup.Seen=[];var marks=MotionClock.Marks=[];
            long start=Stopwatch.GetTimestamp();double copied=MotionClock.NowMs;
            app.Enqueue(item);double block=MotionClock.NowMs-copied;
            long until=Environment.TickCount64+12000;
            while((app.Replies.Count==0 || app.Asking) && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(1);}
            if(app.Replies.Count==0)throw new Exception("No verdict "+app.AskStatus);
            long shown=Stopwatch.GetTimestamp();double answered=MotionClock.NowMs-Stopwatch.GetElapsedTime(echo.Answered,shown).TotalMilliseconds;
            // The verdict arrives, then the card closes and the next copy begins with a new one.
            for(long end=Environment.TickCount64+1000;Environment.TickCount64<end;){Application.DoEvents();Thread.Sleep(1);}
            MotionClock.Marks=null;Popup.Seen=null;app.Overlay?.Close();for(long end=Environment.TickCount64+400;Environment.TickCount64<end;){Application.DoEvents();Thread.Sleep(1);}
            string Told(double a,double b){double last=a;var text=new System.Text.StringBuilder();foreach(var m in marks)if(m.At>=a && m.At<=b && m.Name is not ("tick" or "ticked" or "shown")){text.Append($"{m.Name} +{m.At-last:0.0} | ");last=m.At;}return text.ToString();}
            (double At,double Long) Wait(IEnumerable<double> of){var at=of.ToArray();(double,double) worst=(0,0);for(int k=1;k<at.Length;k++)if(at[k]-at[k-1]>worst.Item2)worst=(at[k-1],at[k]-at[k-1]);return worst;}
            var before=seen.Select(p=>p.At).Where(x=>x<answered).ToArray();var after=seen.Select(p=>p.At).Where(x=>x>=answered-40).ToArray();
            var stop=Wait(before);var turn=Wait(after.Where(x=>x<answered+800));var next=Wait(after.Where(x=>x<answered+800 && x>=turn.At+turn.Long));
            lines.Add($"item{i+1} leaveMs={Stopwatch.GetElapsedTime(start,echo.Left).TotalMilliseconds:F0} showMs={Stopwatch.GetElapsedTime(echo.Answered,shown).TotalMilliseconds:F0} totalMs={Stopwatch.GetElapsedTime(start,shown).TotalMilliseconds:F0}"+
                $" | copy holds {block:0}, card after {(before.Length==0?-1:before[0]-copied):0}, longest stop while it waits {stop.Long:0} at {stop.At-copied:0} | verdict: longest stop {turn.Long:0} at {turn.At-answered:0}, then {next.Long:0} at {next.At-answered:0}");
            if(i==0)lines.Add($"   compiled on the way: {System.Runtime.JitInfo.GetCompiledMethodCount(true)-made} methods, {(System.Runtime.JitInfo.GetCompilationTime(true)-spent).TotalMilliseconds:0} ms");
            if(jit!=null)lock(jit.Names)File.WriteAllLines(output+".jit",jit.Names);
            if(i is 0 or >4){lines.Add("   copy: "+Told(copied,copied+block));lines.Add("   stop while it waits: "+Told(stop.At,stop.At+stop.Long));lines.Add("   stop at the verdict: "+Told(turn.At,turn.At+turn.Long));lines.Add("   then: "+Told(next.At,next.At+next.Long));}
        }
        ActionButton.MotionOverride=old;home?.Close();
        File.WriteAllLines(output,lines);
        app.Overlay?.Close();
        if(Directory.Exists(output+".scratch"))Directory.Delete(output+".scratch",true);
    }
}
#endif
