using System.Runtime.InteropServices;
namespace Lens;

// Behind the game nobody sees this window. Its page waits until it comes into sight again, so a card over the game has the computer for itself.
internal sealed partial class Home
{
    [DllImport("user32.dll")] static extern nint GetWindow(nint window, uint way);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int WindowStyle(nint window, int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window, int what, out int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window, int what, out Edges value, int size);
    [StructLayout(LayoutKind.Sequential)] struct Edges { public int Left, Top, Right, Bottom; }
    // What is seen of a window, without the invisible frame around it.
    static Rectangle? Seen(nint window) => DwmGetWindowAttribute(window, 9, out Edges e, 16) == 0 ? Rectangle.FromLTRB(e.Left, e.Top, e.Right, e.Bottom) : null;

    // One window above this one hides it completely. What lets something through hides nothing.
    internal static bool Hidden(nint window)
    {
        if (Seen(window) is not { Width: > 0 } mine) return false;
        for (nint above = GetWindow(window, 3); above != 0; above = GetWindow(above, 3))
        {
            if (!IsWindowVisible(above) || IsIconic(above) || (WindowStyle(above, -20) & 0x80020) != 0) continue;
            if (DwmGetWindowAttribute(above, 14, out int cloaked, 4) == 0 && cloaked != 0) continue;
            if (Seen(above) is { } other && other.Contains(mine)) return true;
        }
        return false;
    }
#if VERIFY_UI
    internal Func<bool>? TestCovered;
    internal int TestBuilt;
    internal bool TestMissed => missed;
#endif
    bool Covered
    {
        get
        {
            if (sighted || lastPage < 0 || ActiveForm == this) return false;
#if VERIFY_UI
            if (TestCovered != null || app.IsTest) return TestCovered?.Invoke() == true;
#endif
            return Hidden(Handle);
        }
    }

    bool sighted;
    System.Windows.Forms.Timer? sight;
    // Most often the player comes back to the window. The game may also close or move away from it.
    void Unseen()
    {
        missed = true;
        if (sight == null)
        {
            sight = new() { Interval = 300 };
            sight.Tick += (_, _) => { if (!missed || IsDisposed) sight.Stop(); else if (WindowState != FormWindowState.Minimized && !Covered) Sighted(); };
            Disposed += (_, _) => sight.Dispose();
        }
        sight.Start();
    }
    internal void Sighted()
    {
        sight?.Stop();
        if (!missed || WindowState == FormWindowState.Minimized) return;
        sighted = true;
        try { if (Page == 0) RefreshPage(); else Rebuild(); }
        finally { sighted = false; }
    }

    // Several things change at once when an answer arrives. The page is made once, after the last of them.
    int gathering; bool gathered;
    internal void Hold() => gathering++;
    internal void Release()
    {
        if (--gathering > 0 || !gathered || IsDisposed) return;
        gathered = false; RefreshPage();
    }
}
