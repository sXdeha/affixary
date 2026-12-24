using System.Runtime.InteropServices;
namespace Lens;

// Pictures that Windows itself moves, scales and fades (DirectComposition). Each picture is handed over once, a frame of a
// movement is only a few numbers. The size of the window no longer matters for how smooth it is.
internal sealed unsafe class Compositor : IDisposable
{
    IntPtr graphics, context, device;
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi, in Guid iid, out IntPtr device);
    static readonly Guid Dxgi = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), Composition = new("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), Texture = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    // One of them is kept while the window is open. The first movement does not wait for it.
    static readonly Lock gate = new();
    static Compositor? spare;
    internal static void Prepare() { lock (gate) spare ??= Make(); }
    internal static Compositor? Take() { lock (gate) { var ready = spare; spare = null; return ready is { Works: true } ? ready : Make(); } }
    internal static void Return(Compositor made) { lock (gate) { if (spare == null && made.Works) { spare = made; return; } } made.Dispose(); }
    internal static void Forget() { lock (gate) { spare?.Dispose(); spare = null; } }

    static Compositor? Make()
    {
        // The graphics card first, then the one Windows draws with software.
        foreach (int driver in new[] { 1, 5 })
        {
            var made = new Compositor();
            try
            {
                if (D3D11CreateDevice(0, driver, 0, 0x20, 0, 0, 7, out made.graphics, out _, out made.context) < 0) { made.Dispose(); continue; }
                Check(Marshal.QueryInterface(made.graphics, in Dxgi, out var dxgi));
                try { Check(DCompositionCreateDevice(dxgi, in Composition, out made.device)); } finally { Marshal.Release(dxgi); }
                return made;
            }
            catch (Exception e) when (e is COMException or DllNotFoundException or EntryPointNotFoundException) { made.Dispose(); }
        }
        return null;
    }
    static void Check(int result) { if (result < 0) throw new COMException("composition", result); }
    static void* Method(IntPtr of, int index) => (*(void***)of)[index];
    internal bool Works
    {
        get { int valid = 0; return device != 0 && ((delegate* unmanaged<IntPtr, int*, int>)Method(device, 26))(device, &valid) >= 0 && valid != 0; }
    }

    internal IntPtr Target(IntPtr window) { IntPtr made; Check(((delegate* unmanaged<IntPtr, IntPtr, int, IntPtr*, int>)Method(device, 6))(device, window, 1, &made)); return made; }
    internal static void Root(IntPtr target, IntPtr visual) => Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(target, 3))(target, visual));
    internal IntPtr Visual()
    {
        IntPtr made; Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(device, 7))(device, &made));
        Check(((delegate* unmanaged<IntPtr, int, int>)Method(made, 11))(made, 1)); // linear
        return made;
    }
    internal IntPtr Effect() { IntPtr made; Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(device, 23))(device, &made)); return made; }
    internal IntPtr Clip() { IntPtr made; Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(device, 24))(device, &made)); return made; }
    internal IntPtr Surface(Canvas picture)
    {
        IntPtr surface, texture; int x, y;
        Check(((delegate* unmanaged<IntPtr, uint, uint, int, int, IntPtr*, int>)Method(device, 8))(device, (uint)picture.W, (uint)picture.H, 87, 1, &surface));
        try
        {
            var at = stackalloc int[2]; var iid = Texture;
            Check(((delegate* unmanaged<IntPtr, void*, Guid*, IntPtr*, int*, int>)Method(surface, 3))(surface, null, &iid, &texture, at));
            x = at[0]; y = at[1];
            var box = stackalloc uint[6] { (uint)x, (uint)y, 0, (uint)(x + picture.W), (uint)(y + picture.H), 1 };
            fixed (uint* pixels = picture.Row(0))
                ((delegate* unmanaged<IntPtr, IntPtr, uint, uint*, void*, uint, uint, void>)Method(context, 48))(context, texture, 0, box, pixels, (uint)picture.W * 4, 0);
            Marshal.Release(texture);
            Check(((delegate* unmanaged<IntPtr, int>)Method(surface, 4))(surface));
            return surface;
        }
        catch { Marshal.Release(surface); throw; }
    }
    internal static void Content(IntPtr visual, IntPtr surface) => Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(visual, 15))(visual, surface));
    // Above everything the parent already holds.
    internal static void Add(IntPtr parent, IntPtr child, IntPtr below) => Check(((delegate* unmanaged<IntPtr, IntPtr, int, IntPtr, int>)Method(parent, 16))(parent, child, 1, below));
    internal static void Place(IntPtr visual, float kx, float ky, float x, float y)
    {
        var matrix = stackalloc float[6] { kx, 0, 0, ky, x, y };
        Check(((delegate* unmanaged<IntPtr, float*, int>)Method(visual, 8))(visual, matrix));
    }
    internal static void Cut(IntPtr visual, float left, float top, float right, float bottom)
    {
        var area = stackalloc float[4] { left, top, right, bottom };
        Check(((delegate* unmanaged<IntPtr, float*, int>)Method(visual, 14))(visual, area));
    }
    internal static void Wear(IntPtr visual, IntPtr effect) => Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(visual, 10))(visual, effect));
    internal static void Fade(IntPtr effect, float opacity) => Check(((delegate* unmanaged<IntPtr, float, int>)Method(effect, 4))(effect, opacity));
    internal static void Frame(IntPtr visual, IntPtr clip) => Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(visual, 13))(visual, clip));
    // The rounded rectangle of the window. Every number of a clip stands behind its animated twin.
    internal static void Shape(IntPtr clip, float left, float top, float right, float bottom, float radius)
    {
        void Set(int index, float value) => Check(((delegate* unmanaged<IntPtr, float, int>)Method(clip, index))(clip, value));
        Set(4, left); Set(6, top); Set(8, right); Set(10, bottom);
        for (int i = 12; i <= 26; i += 2) Set(i, radius);
    }
    internal void Commit() => Check(((delegate* unmanaged<IntPtr, int>)Method(device, 3))(device));
    // Returns once Windows has taken the last frame, which is also the beat of the screen.
    internal void Wait() => Check(((delegate* unmanaged<IntPtr, int>)Method(device, 4))(device));
    internal static void Free(ref IntPtr item) { if (item != 0) Marshal.Release(item); item = 0; }
    public void Dispose() { Free(ref device); Free(ref context); Free(ref graphics); }
}
