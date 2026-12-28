using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Lens;

/// <summary>
/// Centralized, zero-idle-cost high-precision animation clock for WinForms.
/// Follows the picture signal of the screen while at least one animation is active and sleeps when idle.
/// Also provides atomic DeferWindowPos and WM_SETREDRAW helpers to eliminate WinForms flicker.
/// </summary>
internal static class MotionClock
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int nNumWindows);
    [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr hWinPosInfo, IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr hWinPosInfo);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr hwnd, IntPtr insert, int x, int y, int width, int height, uint flags);

    static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;
    public static double NowMs => Stopwatch.GetTimestamp() * TicksToMs;

    static readonly List<Action<double>> subscribers = [];
    static readonly List<Action<double>> snapshot = [];
    static readonly SendOrPostCallback dispatch = Dispatch;
    static SynchronizationContext? ui;
    static int pending;
    static volatile bool running;
    static double frameAt, posted;
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);
    // Windows says when the screen takes its next picture. One frame is made for each, so every step is as long as the last one,
    // whatever the rate of the screen is. The thread sleeps while nothing moves.
    static Thread? beat;
    static readonly AutoResetEvent wake = new(false);
    // The screen signal can stay away, for example while a display is switched off. Then this keeps the time.
    static readonly System.Threading.Timer guard = new(_ => { if (running && NowMs - Volatile.Read(ref posted) > 32) Post(NowMs); });
    static void Beat()
    {
        double before = 0;
        while (true)
        {
            if (!running) { wake.WaitOne(); continue; }
            int failed = DwmFlush();
            double now = NowMs;
            if (failed != 0 || now - before < 1.5) { Thread.Sleep(8); now = NowMs; }
            before = now;
            if (running) Post(now);
        }
    }

    public static bool Active => subscribers.Count > 0;

    #if VERIFY_UI
    // One line per start and per frame of every movement: when, whose, and how long the step took.
    internal static List<(double At, string Who, bool Start, double Cost)>? Log;
    // Named moments inside one action, to see which part of it holds the interface.
    internal static List<(double At, string Name)>? Marks;
    static string Who(Action<double> f) => (f.Method.DeclaringType?.FullName ?? "").Replace("Lens.", "") + "." + f.Method.Name;
    #endif
    [Conditional("VERIFY_UI")]
    internal static void Mark(string name)
    {
        #if VERIFY_UI
        Marks?.Add((NowMs, name));
        #endif
    }
    public static void Subscribe(Action<double> onFrame)
    {
        if (subscribers.Contains(onFrame)) return;
        #if VERIFY_UI
        Log?.Add((NowMs, Who(onFrame), true, 0));
        #endif
        subscribers.Add(onFrame);
        EnsureRunning();
    }

    public static void Unsubscribe(Action<double> onFrame)
    {
        if (!subscribers.Remove(onFrame)) return;
        if (subscribers.Count == 0) StopClock();
    }

    static void EnsureRunning()
    {
        if (running) return;
        ui = SynchronizationContext.Current as WindowsFormsSynchronizationContext ?? new WindowsFormsSynchronizationContext();
        running = true;
        // A full collection waits until everything stands still.
        if (System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.Interactive) System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        Volatile.Write(ref posted, NowMs);
        guard.Change(16, 16);
        if (beat == null) { beat = new Thread(Beat) { IsBackground = true, Name = "Frames", Priority = ThreadPriority.AboveNormal }; beat.Start(); }
        wake.Set();
    }

    static void Post(double now)
    {
        Volatile.Write(ref frameAt, now);
        // A frame that is still being made is never followed by a queue of old ones.
        if (Interlocked.Exchange(ref pending, 1) != 0) return;
        Volatile.Write(ref posted, now);
        try { ui!.Post(dispatch, null); }
        catch (InvalidOperationException) { Interlocked.Exchange(ref pending, 0); }
    }

    static void Dispatch(object? state)
    {
        try
        {
            if (!running) return;
            Mark("tick");
            OnTick();
            Mark("ticked");
            Present();
            Mark("shown");
        }
        finally { Interlocked.Exchange(ref pending, 0); }
    }

    // Everything that moved in this frame is painted together, so the page, the menu and the dock are never a step apart.
    static void Present()
    {
        var forms = Application.OpenForms;
        for (int i = forms.Count - 1; i >= 0; i--)
            if (i < forms.Count && forms[i] is { IsDisposed: false, IsHandleCreated: true, Visible: true } form)
                RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, 0x0180); // UPDATENOW | ALLCHILDREN
    }

    static void StopClock()
    {
        running = false;
        if (System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.SustainedLowLatency) System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Interactive;
        guard.Change(Timeout.Infinite, Timeout.Infinite);
    }

    static void OnTick()
    {
        if (subscribers.Count == 0) { StopClock(); return; }
        double now = Volatile.Read(ref frameAt);
        snapshot.Clear();
        snapshot.AddRange(subscribers);
        for (int i = 0; i < snapshot.Count; i++)
        {
            #if VERIFY_UI
            double begun = NowMs;
            #endif
            try
            {
                if (!subscribers.Contains(snapshot[i])) continue;
                snapshot[i](now);
                #if VERIFY_UI
                Log?.Add((begun, Who(snapshot[i]), false, NowMs - begun));
                #endif
            }
            catch
            {
                // A panel that stopped halfway would stay on top of the game with no way to finish.
                Unsubscribe(snapshot[i]);
                if (snapshot[i].Target is Popup { IsDisposed: false, IsHandleCreated: true } panel) panel.BeginInvoke(panel.Close);
                else Session.Live?.Window?.Recover();
                Session.Live?.Fault();
            }
        }
        snapshot.Clear();
        if (subscribers.Count == 0) StopClock();
    }

    public static void SetRedraw(Control control, bool allow)
    {
        if (control.IsDisposed || !control.IsHandleCreated) return;
        SendMessage(control.Handle, 0x000B, allow ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// Atomically repositions/resizes two topmost overlay windows (Popup + OverlayClose)
    /// in a single DWM frame so the toolbar never lags behind the panel body.
    /// </summary>
    public static void DeferOverlayPair(IntPtr popupHwnd, Rectangle popupBounds, IntPtr toolsHwnd, Rectangle toolsBounds, bool sizeChanged)
    {
        uint flags = 0x0010 | 0x0004; // SWP_NOACTIVATE | SWP_NOZORDER
        if (!sizeChanged) flags |= 0x0001; // SWP_NOSIZE
        if (toolsHwnd == IntPtr.Zero)
        {
            SetWindowPos(popupHwnd, IntPtr.Zero, popupBounds.X, popupBounds.Y, popupBounds.Width, popupBounds.Height, flags);
            return;
        }
        IntPtr hdwp = BeginDeferWindowPos(2);
        if (hdwp != IntPtr.Zero)
        {
            hdwp = DeferWindowPos(hdwp, popupHwnd, IntPtr.Zero, popupBounds.X, popupBounds.Y, popupBounds.Width, popupBounds.Height, flags);
            if (hdwp != IntPtr.Zero)
                hdwp = DeferWindowPos(hdwp, toolsHwnd, IntPtr.Zero, toolsBounds.X, toolsBounds.Y, toolsBounds.Width, toolsBounds.Height, 0x0010 | 0x0004);
            if (hdwp != IntPtr.Zero && EndDeferWindowPos(hdwp)) return;
        }
        SetWindowPos(popupHwnd, IntPtr.Zero, popupBounds.X, popupBounds.Y, popupBounds.Width, popupBounds.Height, flags);
        SetWindowPos(toolsHwnd, IntPtr.Zero, toolsBounds.X, toolsBounds.Y, toolsBounds.Width, toolsBounds.Height, 0x0010 | 0x0004);
    }
}
