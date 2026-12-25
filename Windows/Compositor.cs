using System.Runtime.InteropServices;
using System.Text;
namespace Lens;

// Draws the window on its way with the graphics card. Every frame is mixed here into one finished picture before Windows gets it:
// on an HDR screen Windows mixes half transparent pictures in another way, and light that is only added comes out nearly black.
internal sealed unsafe class Compositor : IDisposable
{
    IntPtr device, context, factory, composition, vertex, pixel, numbers, blend, sampler, raster;
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi, in Guid iid, out IntPtr device);
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] source, nint length, IntPtr name, IntPtr defines, IntPtr include, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint flags, uint effect, out IntPtr code, out IntPtr errors);
    static readonly Guid Dxgi = new("77db970f-6276-48ba-ba28-070143b4392c"), Factory = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0"),
        Composition = new("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), Texture = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    // The colors are mixed as the numbers they are, exactly as Portrait.Render does it. Outside the window the picture is empty.
    const string Shader = """
        cbuffer C : register(b0) { float4 area; float4 map; float4 sizes; float4 window; float4 more; };
        Texture2D picture : register(t0); SamplerState smooth : register(s0);
        float4 VS(uint i : SV_VertexID) : SV_Position
        {
            float2 p = lerp(area.xy, area.zw, float2(i & 1, i >> 1));
            return float4(p.x / sizes.z * 2 - 1, 1 - p.y / sizes.w * 2, 0, 1);
        }
        float4 PS(float4 at : SV_Position) : SV_Target
        {
            float2 half2 = (window.zw - window.xy) / 2, q = abs(at.xy - window.xy - half2) - half2 + more.y;
            float edge = saturate(.5 - (length(max(q, 0)) + min(max(q.x, q.y), 0) - more.y));
            return picture.SampleLevel(smooth, (at.xy - map.xy) / map.zw / sizes.xy, 0) * (edge * more.x);
        }
        """;

    // One of them is kept while the window is open. The first movement does not wait for it.
    static readonly Lock gate = new();
    static Compositor? spare;
    internal static void Prepare() { lock (gate) spare ??= Make(); }
    internal static Compositor? Take() { lock (gate) { var ready = spare; spare = null; if (ready is { Works: true }) return ready; ready?.Dispose(); return Make(); } }
    internal static void Return(Compositor made) { made.Rest(); lock (gate) { if (spare == null && made.Works) { spare = made; return; } } made.Dispose(); }
    internal static void Forget() { lock (gate) { spare?.Dispose(); spare = null; } }

    static Compositor? Make()
    {
        // The graphics card first, then the one Windows draws with software.
        foreach (int driver in new[] { 1, 5 })
        {
            var made = new Compositor();
            try
            {
                if (D3D11CreateDevice(0, driver, 0, 0x20, 0, 0, 7, out made.device, out _, out made.context) >= 0) { made.Build(); return made; }
            }
            catch (Exception e) when (e is COMException or DllNotFoundException or EntryPointNotFoundException) { }
            made.Dispose();
        }
        return null;
    }
    void Build()
    {
        Check(Marshal.QueryInterface(device, in Dxgi, out var dxgi)); IntPtr adapter = 0;
        try
        {
            Check(((delegate* unmanaged<IntPtr, uint, int>)Method(dxgi, 12))(dxgi, 1)); // one frame waits at most
            Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(dxgi, 7))(dxgi, &adapter));
            var iid = Factory; IntPtr parent; Check(((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)Method(adapter, 6))(adapter, &iid, &parent)); factory = parent;
            Check(DCompositionCreateDevice(dxgi, in Composition, out composition));
        }
        finally { Free(ref adapter); Free(ref dxgi); }
        IntPtr made;
        var code = Code("VS", "vs_4_0");
        fixed (byte* c = code) Check(((delegate* unmanaged<IntPtr, void*, nint, IntPtr, IntPtr*, int>)Method(device, 12))(device, c, code.Length, 0, &made)); vertex = made;
        code = Code("PS", "ps_4_0");
        fixed (byte* c = code) Check(((delegate* unmanaged<IntPtr, void*, nint, IntPtr, IntPtr*, int>)Method(device, 15))(device, c, code.Length, 0, &made)); pixel = made;
        var room = stackalloc uint[6] { 80, 0, 4, 0, 0, 0 };
        Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Method(device, 3))(device, room, null, &made)); numbers = made;
        var mix = stackalloc uint[66]; new Span<uint>(mix, 66).Clear();
        mix[2] = 1; mix[3] = 2; mix[4] = 6; mix[5] = 1; mix[6] = 2; mix[7] = 6; mix[8] = 1; mix[9] = 15;
        Check(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)Method(device, 20))(device, mix, &made)); blend = made;
        var both = stackalloc uint[10] { 3, 1, 0, 0, 0, 0, 1, 0, 0, 0 };
        Check(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)Method(device, 22))(device, both, &made)); raster = made;
        var soft = stackalloc uint[13] { 0x15, 3, 3, 3, 0, 1, 1, 0, 0, 0, 0, 0, 0x7F7FFFFF };
        Check(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)Method(device, 23))(device, soft, &made)); sampler = made;
    }
    static byte[] Code(string entry, string target)
    {
        var text = Encoding.ASCII.GetBytes(Shader);
        int result = D3DCompile(text, text.Length, 0, 0, 0, entry, target, 0x8000, 0, out var code, out var errors);
        Free(ref errors); Check(result);
        try
        {
            var from = ((delegate* unmanaged<IntPtr, void*>)Method(code, 3))(code); var size = ((delegate* unmanaged<IntPtr, nint>)Method(code, 4))(code);
            return new Span<byte>(from, (int)size).ToArray();
        }
        finally { Free(ref code); }
    }
    static void Check(int result) { if (result < 0) throw new COMException("graphics", result); }
    static void* Method(IntPtr of, int index) => (*(void***)of)[index];
    bool Works => device != 0 && composition != 0 && ((delegate* unmanaged<IntPtr, int>)Method(device, 39))(device) >= 0; // GetDeviceRemovedReason

    // A picture on the graphics card. It can be drawn, some can also be drawn on.
    internal struct Sheet { internal IntPtr Image, Look, Desk; internal int W, H; }
    internal Sheet Picture(int w, int h, Canvas? from = null)
    {
        var made = new Sheet { W = w, H = h }; IntPtr p;
        var about = stackalloc uint[11] { (uint)w, (uint)h, 1, 1, 87, 1, 0, 0, from == null ? 0x28u : 8u, 0, 0 };
        try
        {
            if (from != null)
                fixed (uint* pixels = from.Row(0))
                {
                    var data = stackalloc nint[2]; data[0] = (nint)pixels; data[1] = w * 4;
                    Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Method(device, 5))(device, about, data, &p));
                }
            else Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Method(device, 5))(device, about, null, &p));
            made.Image = p;
            Check(((delegate* unmanaged<IntPtr, IntPtr, void*, IntPtr*, int>)Method(device, 7))(device, made.Image, null, &p)); made.Look = p;
            if (from == null) made.Desk = Desk(made.Image);
            return made;
        }
        catch { Free(ref made); throw; }
    }
    IntPtr Desk(IntPtr image) { IntPtr p; Check(((delegate* unmanaged<IntPtr, IntPtr, void*, IntPtr*, int>)Method(device, 9))(device, image, null, &p)); return p; }
    internal static void Free(ref Sheet of) { Free(ref of.Desk); Free(ref of.Look); Free(ref of.Image); }

    // What one window shows. The opacity belongs to the whole of it.
    internal sealed class Screen { internal IntPtr Chain, Target, Visual, Effect, Desk; internal int W, H; }
    internal Screen Open(IntPtr window, int w, int h, float opacity)
    {
        var made = new Screen { W = w, H = h }; IntPtr p;
        try
        {
            // Two pictures in turn, premultiplied, for the composition of Windows.
            var about = stackalloc uint[12] { (uint)w, (uint)h, 87, 0, 1, 0, 0x20, 2, 0, 3, 1, 0 };
            Check(((delegate* unmanaged<IntPtr, IntPtr, void*, IntPtr, IntPtr*, int>)Method(factory, 24))(factory, device, about, 0, &p)); made.Chain = p;
            var iid = Texture; IntPtr back;
            Check(((delegate* unmanaged<IntPtr, uint, Guid*, IntPtr*, int>)Method(made.Chain, 9))(made.Chain, 0, &iid, &back));
            try { made.Desk = Desk(back); } finally { Free(ref back); }
            Check(((delegate* unmanaged<IntPtr, IntPtr, int, IntPtr*, int>)Method(composition, 6))(composition, window, 1, &p)); made.Target = p;
            Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(composition, 7))(composition, &p)); made.Visual = p;
            Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(made.Visual, 15))(made.Visual, made.Chain));
            if (opacity < 1)
            {
                Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)Method(composition, 23))(composition, &p)); made.Effect = p;
                Check(((delegate* unmanaged<IntPtr, float, int>)Method(made.Effect, 4))(made.Effect, opacity));
                Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(made.Visual, 10))(made.Visual, made.Effect));
            }
            Check(((delegate* unmanaged<IntPtr, IntPtr, int>)Method(made.Target, 3))(made.Target, made.Visual));
            Check(((delegate* unmanaged<IntPtr, int>)Method(composition, 3))(composition));
            return made;
        }
        catch { Close(made); throw; }
    }
    internal static void Close(Screen of) { Free(ref of.Desk); Free(ref of.Effect); Free(ref of.Visual); Free(ref of.Target); Free(ref of.Chain); }
    // The frame goes out with the next beat of the screen.
    internal static void Present(Screen on) => Check(((delegate* unmanaged<IntPtr, uint, uint, int>)Method(on.Chain, 8))(on.Chain, 1, 0));

    float wide, high;
    internal void Begin(IntPtr desk, int w, int h)
    {
        wide = w; high = h; IntPtr p = numbers;
        var none = stackalloc IntPtr[1]; none[0] = 0;
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Method(context, 8))(context, 0, 1, none);
        ((delegate* unmanaged<IntPtr, uint, IntPtr*, IntPtr, void>)Method(context, 33))(context, 1, &desk, 0);
        var clear = stackalloc float[4]; new Span<float>(clear, 4).Clear();
        ((delegate* unmanaged<IntPtr, IntPtr, float*, void>)Method(context, 50))(context, desk, clear);
        var view = stackalloc float[6] { 0, 0, w, h, 0, 1 };
        ((delegate* unmanaged<IntPtr, uint, float*, void>)Method(context, 44))(context, 1, view);
        ((delegate* unmanaged<IntPtr, int, void>)Method(context, 24))(context, 5); // triangle strip
        ((delegate* unmanaged<IntPtr, IntPtr, void*, uint, void>)Method(context, 11))(context, vertex, null, 0);
        ((delegate* unmanaged<IntPtr, IntPtr, void*, uint, void>)Method(context, 9))(context, pixel, null, 0);
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Method(context, 7))(context, 0, 1, &p);
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Method(context, 16))(context, 0, 1, &p);
        p = sampler; ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Method(context, 10))(context, 0, 1, &p);
        ((delegate* unmanaged<IntPtr, IntPtr, float*, uint, void>)Method(context, 35))(context, blend, null, 0xFFFFFFFF);
        ((delegate* unmanaged<IntPtr, IntPtr, void>)Method(context, 43))(context, raster);
    }
    // A picture at a place and scale, cut to an area and to the rounded window.
    internal void Draw(in Sheet of, float left, float top, float right, float bottom, float kx, float ky, float x, float y, Rectangle window, float round, float opacity)
    {
        var c = stackalloc float[20] { left, top, right, bottom, x, y, kx, ky, of.W, of.H, wide, high, window.Left, window.Top, window.Right, window.Bottom, opacity, round, 0, 0 };
        ((delegate* unmanaged<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)Method(context, 48))(context, numbers, 0, null, c, 0, 0);
        IntPtr look = of.Look;
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Method(context, 8))(context, 0, 1, &look);
        ((delegate* unmanaged<IntPtr, uint, uint, void>)Method(context, 13))(context, 4, 0);
    }
    // Lets go of the pictures of the last movement, so their memory is free while the window stands.
    void Rest()
    {
        if (context == 0) return;
        ((delegate* unmanaged<IntPtr, void>)Method(context, 110))(context); ((delegate* unmanaged<IntPtr, void>)Method(context, 111))(context); // ClearState, Flush
    }
    #if VERIFY_UI
    // The picture as Windows gets it, with how much of each point is covered.
    internal uint[] TestRead(Screen of)
    {
        var iid = Texture; IntPtr back, copy; var data = new uint[of.W * of.H];
        Check(((delegate* unmanaged<IntPtr, uint, Guid*, IntPtr*, int>)Method(of.Chain, 9))(of.Chain, 0, &iid, &back));
        var about = stackalloc uint[11] { (uint)of.W, (uint)of.H, 1, 1, 87, 1, 0, 3, 0, 0x20000, 0 };
        Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Method(device, 5))(device, about, null, &copy));
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)Method(context, 47))(context, copy, back);
        var map = stackalloc nint[2]; Check(((delegate* unmanaged<IntPtr, IntPtr, uint, int, uint, void*, int>)Method(context, 14))(context, copy, 0, 1, 0, map));
        for (int y = 0; y < of.H; y++) new Span<uint>((byte*)map[0] + (long)y * (int)map[1], of.W).CopyTo(data.AsSpan(y * of.W));
        ((delegate* unmanaged<IntPtr, IntPtr, uint, void>)Method(context, 15))(context, copy, 0);
        Free(ref copy); Free(ref back); return data;
    }
    #endif
    static void Free(ref IntPtr item) { if (item != 0) Marshal.Release(item); item = 0; }
    public void Dispose()
    {
        Rest();
        Free(ref raster); Free(ref sampler); Free(ref blend); Free(ref numbers); Free(ref pixel); Free(ref vertex); Free(ref composition); Free(ref factory); Free(ref context); Free(ref device);
    }
}
