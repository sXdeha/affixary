using System.Runtime.InteropServices;
namespace Lens;

// Many processors have fast and slow cores. Windows keeps the fast ones for the window in front, and this app has no window yet while it starts
// and stands behind the game when an item is copied. For the short work a player waits for it asks Windows for the fast ones and gives them back
// a moment later. Movements stay where Windows puts them, they look the same there and the game keeps its cores.
internal static class Haste
{
    [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, Control, State; }
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(nint process, int kind, ref Throttle what, int size);
    const int PowerThrottling = 4; const uint Speed = 1;
    // The start, until the first picture, and what follows a copy, an answer, a shortcut or a press on the card.
    internal const int Start = 1500, Moment = 300;
    static readonly Lock gate = new();
    static readonly System.Threading.Timer end = new(_ => Ended());
    static long until;
    static bool asked;

    // A longer wish that is still open is not cut short by a new one.
    internal static void For(int ms)
    {
        lock (gate)
        {
            long now = Environment.TickCount64;
            until = Math.Max(until, now + ms);
            if (!asked) Ask(true);
            end.Change(until - now, Timeout.Infinite);
        }
    }
    internal static void Rest() { lock (gate) { until = 0; if (asked) Ask(false); } }
    static void Ended()
    {
        lock (gate)
        {
            long left = until - Environment.TickCount64;
            if (left > 0) end.Change(left, Timeout.Infinite); else if (asked) Ask(false);
        }
    }
    // Without the bit for speed Windows decides again. A Windows that does not know the question leaves everything as it was.
    static void Ask(bool fast)
    {
        asked = fast;
        var what = new Throttle { Version = 1, Control = fast ? Speed : 0, State = 0 };
        _ = SetProcessInformation(-1, PowerThrottling, ref what, Marshal.SizeOf<Throttle>());
    }
    #if VERIFY_UI
    [DllImport("kernel32.dll")] static extern bool GetProcessInformation(nint process, int kind, ref Throttle what, int size);
    // What Windows itself says, not what was asked.
    internal static bool? TestFast
    {
        get { var now = new Throttle { Version = 1 }; return GetProcessInformation(-1, PowerThrottling, ref now, Marshal.SizeOf<Throttle>()) ? (now.Control & Speed) != 0 && (now.State & Speed) == 0 : null; }
    }
    #endif
}
