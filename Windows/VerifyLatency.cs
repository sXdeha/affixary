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
        long settle=Environment.TickCount64+1500;while(Environment.TickCount64<settle){Application.DoEvents();Thread.Sleep(2);}
        var lines=new List<string>();
        for(int i=0;i<6;i++){
            var item=Reader.Parse(gear.Replace("Old Trail","New Trail "+i).Replace("+10","+"+(40+i)));
            echo.Calls=0;app.Replies.Clear();
            long start=Stopwatch.GetTimestamp();
            app.Enqueue(item);
            long until=Environment.TickCount64+12000;
            while((app.Replies.Count==0 || app.Asking) && Environment.TickCount64<until){Application.DoEvents();Thread.Sleep(1);}
            if(app.Replies.Count==0)throw new Exception("No verdict "+app.AskStatus);
            long shown=Stopwatch.GetTimestamp();
            lines.Add($"item{i+1} leaveMs={Stopwatch.GetElapsedTime(start,echo.Left).TotalMilliseconds:F0} showMs={Stopwatch.GetElapsedTime(echo.Answered,shown).TotalMilliseconds:F0} totalMs={Stopwatch.GetElapsedTime(start,shown).TotalMilliseconds:F0}");
        }
        File.WriteAllLines(output,lines);
        app.Overlay?.Close();
        if(Directory.Exists(output+".scratch"))Directory.Delete(output+".scratch",true);
    }
}
#endif
