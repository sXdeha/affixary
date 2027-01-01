#if VERIFY_UI
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
namespace Lens;

// From the start of the program to its first painted window, then the first visit of every page. It works on an invented record in a folder of its own,
// nothing is sent or heard. The window stands on the screen, because Windows paints no other, but almost invisible and without taking the keyboard.
// The first run only writes the record. LENS_ALONE=1 reads it with nothing beside it and leaves the cores to Windows, as before 1.23.10, to compare the two ways. LENS_LATER says how long after the first picture the first press comes, in ms.
// LENS_ONLY=start ends with the first picture, LENS_STEPS=1 lists every step up to it. LENS_JIT=1 lists what was compiled while the app ran: when, on which thread, how thoroughly and which method.
internal static class VerifyStart
{
    sealed class Compiled : System.Diagnostics.Tracing.EventListener
    {
        internal readonly List<string> Rows = [];
        protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source)
        {
            if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose, (System.Diagnostics.Tracing.EventKeywords)0x10);
        }
        protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e)
        {
            if (e.EventName?.StartsWith("MethodLoadVerbose") != true || e.Payload is not { Count: > 8 } p) return;
            lock (Rows) Rows.Add($"{e.TimeStamp:mm:ss.fff}\t{e.OSThreadId}\t{p[5]}\t{p[3]}\t{p[6]}.{p[7]}\t{p[8]}");
        }
    }
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    internal static void Run(string target)
    {
        using var me = Process.GetCurrentProcess();
        var born = me.StartTime.ToUniversalTime();
        double Now() => (DateTime.UtcNow - born).TotalMilliseconds;
        double main = Now();
        using var jit = Environment.GetEnvironmentVariable("LENS_JIT") != null ? new Compiled() : null;
        string dir = target + ".store";
        if (!Directory.Exists(dir)) { MotionRecorder.Seed(dir); File.WriteAllText(target, "prepared"); return; }
        var lines = new List<string>();
        void Say(string name, double value) => lines.Add($"{name}\t{value:0.0}");
        void Code(string name) { Say(name + " compiled methods", JitInfo.GetCompiledMethodCount()); Say(name + " compiled ms", JitInfo.GetCompilationTime().TotalMilliseconds); }
        void Wait(double ms) { for (double end = Now() + ms; Now() < end;) { Application.DoEvents(); Thread.Sleep(1); } }
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        try
        {
            // Every step with the share that went into compiling code on this thread.
            double at = Now(); var spent = JitInfo.GetCompilationTime(true);
            void Step(string name) { double now = Now(); var jitted = JitInfo.GetCompilationTime(true); Say("step: " + name, now - at); Say("step: " + name + ", of it compiling", (jitted - spent).TotalMilliseconds); at = Now(); spent = jitted; }
            bool alone = Environment.GetEnvironmentVariable("LENS_ALONE") != null; if (alone) Haste.Rest();
            Store? store = null;
            State Load() => (store = new Store(dir)).Load();
            var state = alone ? Load() : Opening.Read(Load); Step("record and toolkit");
            Words.Apply(state); Step("words");
            using var app = new Session(store!, state, () => "") { TestBridge = true };
            double session = Now(); Step("session");
            using var home = new Home(app, 0) { Opacity = .01, ShowInTaskbar = false };
            MotionRecorder.LetThrough(home); app.Window = home; Step("window made"); var early = MotionClock.Marks = [];
            home.Show(); Step("window shown");
            while (!home.TestReady) Application.DoEvents();
            Application.DoEvents(); DwmFlush(); double painted = Now(); Step("page painted");
            Say("start: code of the app runs", main); Say("start: session ready", session); Say("start: window painted", painted); Code("start:");
            me.Refresh(); Say("start: cpu ms", me.TotalProcessorTime.TotalMilliseconds);
            MotionClock.Marks = null; double was = early.Count == 0 ? 0 : early[0].At;
            foreach (var (when, name) in early) { if (when - was >= 3) Say("first page: up to " + name, when - was); was = when; }
            if (Environment.GetEnvironmentVariable("LENS_STEPS") != null) { was = early[0].At; foreach (var (when, name) in early) { lines.Add($"   {when - early[0].At,6:0.0} +{when - was:0.0} {name}"); was = when; } }
            if (Environment.GetEnvironmentVariable("LENS_ONLY") == "start") { home.Close(); File.WriteAllLines(target, lines); return; }
            Rehearsal.Begin(app, 2500);
            Wait(int.TryParse(Environment.GetEnvironmentVariable("LENS_LATER"), out int later) ? later : 400);
            void Press(string name, Action act)
            {
                var marks = MotionClock.Marks = []; double begun = MotionClock.NowMs; var before = JitInfo.GetCompilationTime(true);
                act(); double block = MotionClock.NowMs - begun; Say(name + ": compiling while held", (JitInfo.GetCompilationTime(true) - before).TotalMilliseconds);
                Wait(520); MotionClock.Marks = null;
                var shown = marks.Where(m => m.Name == "shown").Select(m => m.At - begun).ToArray();
                Say(name + ": press holds", block); Say(name + ": first frame", shown.FirstOrDefault());
                Say(name + ": longest gap", shown.Zip(shown.Skip(1), (a, b) => b - a).DefaultIfEmpty().Max());
            }
            for (int round = 1; round <= 2; round++)
            {
                string r = round == 1 ? "first visit, " : "again, ";
                Press(r + "build", () => home.Go(7, fromKeyboard: false));
                Press(r + "history", () => home.Go(8, fromKeyboard: false));
                Press(r + "settings", () => home.Go(4, fromKeyboard: false));
                Press(r + "slot", () => { var t = home.TestDock.Tiles[5]; home.TestDock.TestClick(t.Left + t.Size / 2, GearDock.FullHeight - 40); });
                Press(r + "home", () => home.Go(0, fromKeyboard: false));
            }
            for (double end = Now() + 12000; Now() < end && !(Warmup.Done && Rehearsal.Finished);) Wait(50);
            Say("ready: all prepared after", Now()); Wait(1500);
            Code("ready:"); me.Refresh(); Say("ready: cpu ms", me.TotalProcessorTime.TotalMilliseconds);
            Say("ready: working set MB", me.WorkingSet64 / 1048576d); Say("ready: private MB", me.PrivateMemorySize64 / 1048576d);
            home.Close();
        }
        catch (Exception e) { lines.Add(e.ToString()); Environment.ExitCode = 1; }
        ActionButton.MotionOverride = old;
        File.WriteAllLines(target, lines);
        if (jit != null) lock (jit.Rows) File.WriteAllLines(target + ".jit", jit.Rows);
    }
}
internal sealed partial class Home { internal bool TestReady => ready; }
#endif
