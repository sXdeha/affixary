using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static Lens.Theme;

namespace Lens;

/// <summary>
/// The look a new installation starts with: black glass, old gold and one orb that holds the verdict. The layout rules, the wording and every decision
/// stay those of the black look. Metal, smoke and letters are all drawn here from numbers, there is no picture file and
/// nothing in it was taken from the game.
/// </summary>
internal static partial class Orb
{
    internal const string Id = "orb", BlackId = "black";
    internal static bool On { get; private set; }
    internal static void Apply(string? theme)
    {
        bool on = Id.Equals(theme, StringComparison.OrdinalIgnoreCase);
        if (on == On) return;
        On = on;
        if (!on) Forget();
    }

    // ---- Materials -------------------------------------------------------------------------------------------------

    /// <summary>A material: the color of a surface from its darkest to its brightest light.</summary>
    internal sealed class Ramp
    {
        internal readonly uint[] Lut = new uint[256];
        internal readonly float[] R = new float[256], G = new float[256], B = new float[256];
        internal Ramp(params (float At, float R, float G, float B)[] stops)
        {
            int i = 1;
            for (int n = 0; n < 256; n++)
            {
                float t = n / 255f;
                while (i < stops.Length - 1 && t > stops[i].At) i++;
                var a = stops[i - 1]; var b = stops[i];
                float k = Math.Clamp((t - a.At) / (b.At - a.At), 0, 1);
                R[n] = a.R + (b.R - a.R) * k; G[n] = a.G + (b.G - a.G) * k; B[n] = a.B + (b.B - a.B) * k;
                Lut[n] = (uint)R[n] << 16 | (uint)G[n] << 8 | (uint)B[n];
            }
        }
        internal Color At(float t) { int n = (int)(Math.Clamp(t, 0, 1) * 255); return Color.FromArgb((int)R[n], (int)G[n], (int)B[n]); }
    }
    // The accent colors the metal. Everything that was drawn as gold keeps its light and takes the hue of the accent.
    static (float R, float G, float B)? dye;
    static readonly (float R, float G, float B) gold = Hue(Color.FromArgb(211, 180, 120));
    static float Bright(float r, float g, float b) => r * .299f + g * .587f + b * .114f;
    static (float R, float G, float B) Hue(Color c) { float l = Bright(c.R, c.G, c.B); return (c.R - l, c.G - l, c.B - l); }
    /// <summary>The look takes another accent. Pictures of the old metal are thrown away.</summary>
    internal static void Tint(string id, Color accent)
    {
        (float, float, float)? next = id == "gold" ? null : Hue(accent);
        if (next == dye) return;
        dye = next;
        Mint(); Forget();
        lock (forms) forms.Clear();
        lock (words) words.Clear();
        lock (made) made.Clear();
    }
    static (float R, float G, float B) Dye(float r, float g, float b)
    {
        if (dye is not { } to) return (r, g, b);
        // How much gold is in the color. The rest of it, its light, stays.
        float l = Bright(r, g, b), much = ((r - l) * gold.R + (g - l) * gold.G + (b - l) * gold.B) / (gold.R * gold.R + gold.G * gold.G + gold.B * gold.B);
        return (Math.Clamp(l + much * to.R, 0, 255), Math.Clamp(l + much * to.G, 0, 255), Math.Clamp(l + much * to.B, 0, 255));
    }
    internal static Color Dye(Color c) { if (dye == null) return c; var (r, g, b) = Dye(c.R, c.G, (float)c.B); return Color.FromArgb(c.A, (int)MathF.Round(r), (int)MathF.Round(g), (int)MathF.Round(b)); }
    static Color Warm(int r, int g, int b) => Dye(Color.FromArgb(r, g, b));
    static Ramp Cast(params (float At, float R, float G, float B)[] stops) => new([.. stops.Select(s => { var (r, g, b) = Dye(s.R, s.G, s.B); return (s.At, r, g, b); })]);
    internal static Ramp Gilt = null!, Bronze = null!, Hot = null!;
    static void Mint()
    {
        Gilt = Cast((0, 12, 8, 6), (.25f, 44, 32, 19), (.5f, 106, 79, 43), (.72f, 172, 136, 79), (.88f, 224, 193, 132), (1, 255, 243, 212));
        Bronze = Cast((0, 9, 7, 5), (.3f, 34, 26, 17), (.55f, 78, 60, 36), (.78f, 132, 105, 65), (.92f, 186, 157, 108), (1, 232, 212, 170));
        Hot = Cast((0, 120, 52, 16), (.3f, 214, 126, 50), (.55f, 252, 204, 122), (.75f, 255, 238, 190), (1, 255, 255, 246));
    }
    static Orb() => Mint();
    internal static readonly Ramp
        Iron = new((0, 5, 6, 7), (.35f, 26, 27, 29), (.6f, 54, 55, 57), (.82f, 98, 97, 95), (1, 188, 184, 176)),
        Steel = new((0, 9, 10, 12), (.3f, 44, 46, 50), (.55f, 96, 98, 102), (.78f, 158, 158, 156), (1, 246, 242, 230)),
        Hide = new((0, 10, 6, 4), (.3f, 40, 26, 17), (.55f, 82, 55, 36), (.8f, 134, 98, 66), (1, 214, 182, 140)),
        Jade = new((0, 14, 30, 18), (.3f, 52, 92, 54), (.55f, 110, 164, 100), (.75f, 170, 216, 146), (.9f, 214, 243, 190), (1, 250, 255, 238)),
        Blood = new((0, 34, 8, 6), (.3f, 104, 26, 20), (.55f, 176, 58, 42), (.75f, 224, 112, 84), (.9f, 248, 180, 148), (1, 255, 240, 226)),
        GreenSmoke = new((0, 2, 9, 7), (.25f, 8, 42, 30), (.5f, 26, 96, 62), (.75f, 92, 176, 104), (1, 214, 246, 176)),
        RedSmoke = new((0, 10, 2, 2), (.25f, 54, 8, 8), (.5f, 122, 22, 16), (.75f, 196, 62, 38), (1, 255, 190, 140));

    static readonly Dictionary<(int, bool), Ramp> made = [];
    /// <summary>The letters or the smoke that belong to an ink. Green and red have a mixture of their own.</summary>
    internal static Ramp Metal(Color ink) => ink == Obsidian.Equip ? Jade : ink == Obsidian.Sell ? Blood : Made(ink, true);
    internal static Ramp Smoke(Color ink) => ink == Obsidian.Equip ? GreenSmoke : ink == Obsidian.Sell ? RedSmoke : Made(ink, false);
    static Ramp Made(Color c, bool metal)
    {
        lock (made)
        {
            if (made.TryGetValue((c.ToArgb(), metal), out var ready)) return ready;
            if (made.Count > 24) made.Clear();
            (float, float, float, float) S(float at, float k, float white) => (at, Math.Min(255, c.R * k) + (255 - Math.Min(255, c.R * k)) * white, Math.Min(255, c.G * k) + (255 - Math.Min(255, c.G * k)) * white, Math.Min(255, c.B * k) + (255 - Math.Min(255, c.B * k)) * white);
            return made[(c.ToArgb(), metal)] = metal
                ? new(S(0, .13f, 0), S(.3f, .40f, 0), S(.55f, .72f, 0), S(.75f, 1, .06f), S(.9f, 1, .45f), S(1, 1, .86f))
                : new(S(0, .03f, 0), S(.25f, .17f, 0), S(.5f, .43f, 0), S(.75f, .80f, 0), S(1, 1, .5f));
        }
    }

    // ---- Noise -----------------------------------------------------------------------------------------------------

    // Two clouds that repeat without a seam. Smoke is this cloud, pushed aside by itself.
    const int Side = 512, Unit = 32;
    static float[]? soft, fine;
    static readonly object noiseLock = new();
    static float[] Cloud(int octaves)
    {
        var made = new float[Side * Side];
        Parallel.For(0, Side, y =>
        {
            for (int x = 0; x < Side; x++)
            {
                float sum = 0, part = .5f; int cells = Side / Unit;
                for (int o = 0; o < octaves; o++, cells *= 2, part *= .5f)
                {
                    float fx = (float)x * cells / Side, fy = (float)y * cells / Side; int ix = (int)fx, iy = (int)fy;
                    float u = fx - ix, v = fy - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
                    int jx = (ix + 1) % cells, jy = (iy + 1) % cells;
                    sum += part * ((Dice(ix, iy, o) * (1 - u) + Dice(jx, iy, o) * u) * (1 - v) + (Dice(ix, jy, o) * (1 - u) + Dice(jx, jy, o) * u) * v);
                }
                made[y * Side + x] = sum;
            }
        });
        return made;
    }
    static float Dice(int x, int y, int o)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + o * 1442695041);
        h = (h ^ h >> 13) * 1274126177; h ^= h >> 16;
        return (h & 0xFFFFFF) / 16777216f;
    }
    internal static void Clouds() { lock (noiseLock) { soft ??= Cloud(3); fine ??= Cloud(5); } }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Look(float[] cloud, float x, float y)
    {
        x = x * Unit + 65536; y = y * Unit + 65536;
        int ix = (int)x, iy = (int)y; float u = x - ix, v = y - iy;
        int a = (iy & Side - 1) * Side, b = (iy + 1 & Side - 1) * Side, l = ix & Side - 1, r = ix + 1 & Side - 1;
        float up = cloud[a + l] + (cloud[a + r] - cloud[a + l]) * u, low = cloud[b + l] + (cloud[b + r] - cloud[b + l]) * u;
        return up + (low - up) * v;
    }
    static float Step(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }

    // ---- The glass -------------------------------------------------------------------------------------------------

    /// <summary>What the smoke does at one moment. Time moves it, Swirl winds it up around the middle, Mix lets the next color in.</summary>
    internal readonly record struct Breath(double Time, float Swirl, Ramp From, Ramp To, float Mix = 1, float Flash = 0, float Energy = 1);

    /// <summary>One size of the orb. Everything that does not change is worked out once, a frame only asks where the smoke is.</summary>
    internal sealed unsafe class Glass : IDisposable
    {
        internal readonly int R, N;
        internal readonly Bitmap Image;
        // The picture stands on memory of its own and is never locked: while the rows are made in parallel, Windows may already ask for the next picture.
        readonly uint[] pixels;
        readonly float[] A, B, C, S, E, U, V, Z, Q, Core, Grain;
        readonly byte[] Turn;
        readonly int[] first, last;
        Breath? drawn;
        internal Glass(int r)
        {
            Clouds();
            R = Math.Max(6, r); N = R * 2 + 2;
            int n = N * N;
            pixels = GC.AllocateArray<uint>(n, pinned: true);
            Image = new Bitmap(N, N, N * 4, PixelFormat.Format32bppPArgb, Marshal.UnsafeAddrOfPinnedArrayElement(pixels, 0));
            A = new float[n]; B = new float[n]; C = new float[n]; S = new float[n]; E = new float[n]; U = new float[n]; V = new float[n]; Z = new float[n]; Q = new float[n]; Core = new float[n]; Grain = new float[n];
            Turn = new byte[n]; first = new int[N]; last = new int[N];
            float soft = Math.Max(.008f, 1.1f / R);
            for (int y = 0; y < N; y++)
            {
                first[y] = N; last[y] = -1;
                for (int x = 0; x < N; x++)
                {
                    float u = (x + .5f - N / 2f) / R, v = (y + .5f - N / 2f) / R, q = u * u + v * v;
                    int i = y * N + x;
                    if (q > 1.02f + soft) continue;
                    float edge = 1 - Step(1 - soft, 1 + soft * .4f, MathF.Sqrt(q));
                    if (edge <= 0) continue;
                    first[y] = Math.Min(first[y], x); last[y] = x;
                    float z = MathF.Sqrt(Math.Max(0, 1 - q)), k = 1 / (.45f + z);
                    A[i] = .02f + .05f * Step(-.4f, .9f, -v);
                    B[i] = .95f * MathF.Pow(1 - z, 1.7f) * (.25f + .75f * Step(-.6f, .8f, v + u * .2f));
                    C[i] = .50f * (1 - z * .4f);
                    // The window that is mirrored in the glass, the bright rim above and a thin line inside it.
                    float spot = MathF.Pow(Math.Clamp(-u * .42f - v * .62f + z * .66f, 0, 1), 46) * 110;
                    float brow = Step(.80f, 1, -v) * MathF.Exp(-u * u * 5) * 120 * z;
                    float arc = 26 * MathF.Exp(-MathF.Pow((MathF.Sqrt((u + .12f) * (u + .12f) + (v + .16f) * (v + .16f)) - .80f) / .035f, 2)) * Step(-.1f, .5f, -(u + v));
                    S[i] = spot + brow + arc; E[i] = edge;
                    U[i] = u * k; V[i] = v * k; Z[i] = z * .6f; Q[i] = MathF.Sqrt(Math.Min(1, q)); Core[i] = MathF.Exp(-q * 2.4f);
                    Turn[i] = (byte)(MathF.Pow(Math.Max(0, 1 - q), 1.3f) * 63);
                    Grain[i] = (Dice(x, y, 9) - .5f) * 1.5f + .5f;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal Bitmap Render(Breath b)
        {
            if (drawn == b) return Image;
            drawn = b;
            var sin = new float[64]; var cos = new float[64];
            for (int i = 0; i < 64; i++) (sin[i], cos[i]) = MathF.SinCos(b.Swirl * i / 63f);
            float t = (float)(b.Time % 4096);
            bool one = b.Mix >= 1 || ReferenceEquals(b.From, b.To), burst = b.Flash > .004f;
            // At 0 no grain of the new color is in yet and at 1 none of the old one is left.
            float reach = b.Mix * 2 - .61f;
            var from = b.From; var to = b.To; float power = b.Energy, flash = b.Flash;
            var (near, far) = (soft!, fine!);
            void Row(int y)
            {
                var row = pixels.AsSpan(y * N, N);
                row.Clear();
                for (int x = first[y], i = y * N + x; x <= last[y]; x++, i++)
                {
                    float s = sin[Turn[i]], c = cos[Turn[i]], u = U[i] * c - V[i] * s, v = U[i] * s + V[i] * c;
                    float w = Look(near, u * 2.2f + 4 + t * .11f, v * 2.2f + Z[i] - t * .07f) * 3;
                    float f = Look(far, u * 2.1f + w + t * .04f, v * 2.6f - w * .7f + t * .10f);
                    float l = A[i] + (B[i] * (.55f + .9f * f) + C[i] * Math.Max(0, f - .5f)) * power;
                    if (burst) l += flash * Core[i] * (.55f + .9f * f);
                    int n = (int)(Math.Clamp(l, 0, 1) * 255);
                    float r, g, d;
                    if (one) { r = to.R[n]; g = to.G[n]; d = to.B[n]; }
                    else
                    {
                        // The new color eats its way outward through the smoke. Its edge glows.
                        float m = Step(-.16f, .16f, reach - Q[i] * .78f - (f - .5f) * .9f), rim = 4 * m * (1 - m) * .30f;
                        r = from.R[n] + (to.R[n] - from.R[n]) * m + to.R[214] * rim; g = from.G[n] + (to.G[n] - from.G[n]) * m + to.G[214] * rim; d = from.B[n] + (to.B[n] - from.B[n]) * m + to.B[214] * rim;
                    }
                    float a = E[i], shine = S[i] + Grain[i];
                    row[x] = (uint)(a * 255) << 24 | (uint)(Math.Clamp(r + shine, 0, 255) * a) << 16 | (uint)(Math.Clamp(g + shine, 0, 255) * a) << 8 | (uint)(Math.Clamp(d + shine, 0, 255) * a);
                }
            }
            // The small orb of the card stays on one core, the others belong to the game.
            if (N < 150) for (int y = 0; y < N; y++) Row(y); else Parallel.For(0, N, Row);
            return Image;
        }
        public void Dispose() => Image.Dispose();
    }

    // ---- Relief ----------------------------------------------------------------------------------------------------

    internal readonly record struct Cut(float Depth = 1, float Near = .7f, float NearWeight = .5f, float Far = 2, float FarWeight = 1, float Rough = .12f, float Ambient = .34f, float Diffuse = .62f, float Shine = .5f, float Hard = 18);

    /// <summary>What is drawn becomes a height and is lit from the upper left, so letters and ornaments are real relief. Bright is high.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static unsafe Bitmap Relief(int w, int h, float u, Action<Graphics> draw, Ramp metal, Cut cut)
    {
        Clouds();
        w = Math.Max(1, w); h = Math.Max(1, h);
        var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            draw(g);
        }
        var data = image.LockBits(new(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            var high = new float[w * h]; var mask = new byte[w * h]; var tone = new byte[w * h];
            for (int y = 0, i = 0; y < h; y++)
            {
                uint* row = (uint*)((byte*)data.Scan0 + (long)y * data.Stride);
                for (int x = 0; x < w; x++, i++) { mask[i] = (byte)(row[x] >> 24); tone[i] = (byte)(row[x] >> 16); }
            }
            void Swell(float radius, float weight)
            {
                if (weight <= 0) return;
                float sigma = Math.Max(.35f, radius * u);
                var soft = Blur(tone, w, h, sigma);
                float k = weight * sigma / 255;
                for (int i = 0; i < high.Length; i++) high[i] += soft[i] * k;
            }
            Swell(cut.Near, cut.NearWeight); Swell(cut.Far, cut.FarWeight);
            if (cut.Rough > 0)
                for (int y = 0, i = 0; y < h; y++) for (int x = 0; x < w; x++, i++)
                    if (mask[i] != 0) high[i] += cut.Rough * (3 * Look(soft!, x / 7f / u, y / 7f / u) + Look(fine!, x / 1.9f / u, y / 1.9f / u));
            for (int y = 0, i = 0; y < h; y++)
            {
                uint* row = (uint*)((byte*)data.Scan0 + (long)y * data.Stride);
                for (int x = 0; x < w; x++, i++)
                {
                    int m = mask[i];
                    if (m == 0) continue;
                    float l = high[x > 0 ? i - 1 : i], r = high[x < w - 1 ? i + 1 : i], a = high[y > 0 ? i - w : i], b = high[y < h - 1 ? i + w : i];
                    float nx = (l - r) * cut.Depth, ny = (a - b) * cut.Depth, nz = 1.1f, q = 1 / MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                    nx *= q; ny *= q; nz *= q;
                    float lit = Math.Max(0, -nx * .38f - ny * .74f + nz * .55f), spark = MathF.Pow(Math.Clamp(-nx * .24f - ny * .5f + nz * .83f, 0, 1), cut.Hard);
                    float t = (cut.Ambient * (.55f + .45f * tone[i] / m) + cut.Diffuse * lit * .8f + cut.Shine * spark) * (.9f + .2f * Look(soft!, x / 40f / u, y / 40f / u)) - .12f;
                    uint c = metal.Lut[(int)(Math.Clamp(t, 0, 1) * 255)];
                    row[x] = (uint)m << 24 | (uint)((c >> 16 & 255) * m / 255) << 16 | (uint)((c >> 8 & 255) * m / 255) << 8 | (uint)((c & 255) * m / 255);
                }
            }
        }
        finally { image.UnlockBits(data); }
        return image;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static float[] Blur(byte[] src, int w, int h, float sigma)
    {
        int reach = Math.Max(1, (int)MathF.Ceiling(sigma * 2.6f));
        var k = new float[reach + 1]; float sum = 0;
        for (int i = 0; i <= reach; i++) { k[i] = MathF.Exp(-i * i / (2 * sigma * sigma)); sum += i == 0 ? k[i] : 2 * k[i]; }
        for (int i = 0; i <= reach; i++) k[i] /= sum;
        var pass = new float[w * h]; var done = new float[w * h];
        void Across(int y)
        {
            int at = y * w;
            for (int x = 0; x < w; x++)
            {
                float s = src[at + x] * k[0];
                for (int i = 1; i <= reach; i++) s += k[i] * ((x >= i ? src[at + x - i] : 0) + (x + i < w ? src[at + x + i] : 0));
                pass[at + x] = s;
            }
        }
        void Down(int y)
        {
            int at = y * w;
            for (int x = 0; x < w; x++) done[at + x] = pass[at + x] * k[0];
            for (int i = 1; i <= reach; i++)
            {
                if (y >= i) for (int x = 0, o = at - i * w; x < w; x++) done[at + x] += k[i] * pass[o + x];
                if (y + i < h) for (int x = 0, o = at + i * w; x < w; x++) done[at + x] += k[i] * pass[o + x];
            }
        }
        if (w * h < 4000) { for (int y = 0; y < h; y++) Across(y); for (int y = 0; y < h; y++) Down(y); }
        else { Parallel.For(0, h, Across); Parallel.For(0, h, Down); }
        return done;
    }

    // ---- Everything that is drawn once and kept ----------------------------------------------------------------------

    static readonly Dictionary<object, (Bitmap Image, long Used)> kept = [];
    static long clock; static long pixels;
    /// <summary>A finished piece. Pieces that were not needed for long leave first.</summary>
    internal static Bitmap Keep(object key, Func<Bitmap> make)
    {
        lock (kept)
        {
            if (kept.TryGetValue(key, out var old)) { kept[key] = (old.Image, ++clock); return old.Image; }
            // A piece can be needed for the first time in the middle of a frame. Its light belongs into its own picture then.
            var canvas = direct; direct = null; Bitmap image;
            try { image = make(); } finally { direct = canvas; }
            pixels += image.Width * image.Height;
            kept[key] = (image, ++clock);
            // Eight million pixels are a full page in four sizes.
            while (pixels > 8_000_000 && kept.Count > 8)
            {
                var gone = kept.MinBy(p => p.Value.Used);
                pixels -= gone.Value.Image.Width * gone.Value.Image.Height;
                kept.Remove(gone.Key);
            }
            return image;
        }
    }
    static void Forget() { lock (kept) { kept.Clear(); pixels = 0; } }

    internal static void Smooth(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; }
    /// <summary>A kept picture, lighter or darker and between pixels when it moves. At rest it lies exactly on them.</summary>
    internal static void Lay(Graphics g, Bitmap image, float x, float y, float show = 1, float scale = 1)
    {
        if (show <= .004f) return;
        if (direct is { } canvas) { g.Flush(FlushIntention.Sync); Blit(canvas, image, x, y, show, scale); return; }
        if (show >= .996f && scale == 1 && x == MathF.Round(x) && y == MathF.Round(y)) { g.DrawImage(image, new Rectangle((int)x, (int)y, image.Width, image.Height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel); return; }
        var state = g.Save();
        g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
        // The place is that of the picture in its own size. It grows and shrinks around its middle.
        float w = image.Width * scale, h = image.Height * scale; x += (image.Width - w) / 2; y += (image.Height - h) / 2;
        using var fade = new ImageAttributes();
        fade.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(show, 0, 1) });
        fade.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(image, [new PointF(x, y), new PointF(x + w, y), new PointF(x, y + h)], new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, fade);
        g.Restore(state);
    }
}
