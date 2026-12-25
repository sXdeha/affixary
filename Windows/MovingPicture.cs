#if VERIFY_UI
using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.IO.Compression;
namespace Lens;

/// <summary>Writes a moving PNG for the project page. Only what changed since the last frame is stored, so a card at rest costs nothing.</summary>
internal sealed class MovingPicture(int width, int height) : IDisposable
{
    readonly List<(Rectangle Area, byte[] Data, int Ms)> frames = [];
    byte[] last = new byte[width * height * 4];

    internal void Add(Bitmap frame, int ms)
    {
        var now = Read(frame); var area = Changed(now);
        if (frames.Count > 0 && area.IsEmpty) { var (a, d, t) = frames[^1]; frames[^1] = (a, d, t + ms); return; }
        if (frames.Count == 0) area = new(0, 0, width, height);
        // What stayed the same is left clear, so the frame before shows through. That works because the stage itself never changes and the card is solid.
        var part = (byte[])now.Clone();
        if (frames.Count > 0) for (int i = 0; i < part.Length; i += 4)
            if (now[i] == last[i] && now[i + 1] == last[i + 1] && now[i + 2] == last[i + 2]) part[i] = part[i + 1] = part[i + 2] = part[i + 3] = 0;
        frames.Add((area, Pack(part, area), ms)); last = now;
    }
    byte[] Read(Bitmap frame)
    {
        var bits = frame.LockBits(new(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var row = new byte[width * height * 4];
        for (int y = 0; y < height; y++) System.Runtime.InteropServices.Marshal.Copy(bits.Scan0 + y * bits.Stride, row, y * width * 4, width * 4);
        frame.UnlockBits(bits);
        // Blue comes first in Windows, red in the file.
        for (int i = 0; i < row.Length; i += 4)
        {
            if (row[i + 3] == 0) { row[i] = row[i + 1] = row[i + 2] = 0; continue; }
            (row[i], row[i + 2]) = (row[i + 2], row[i]);
        }
        return row;
    }
    Rectangle Changed(byte[] now)
    {
        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
        {
            int i = (y * width + x) * 4;
            // A step of one or two is no movement. It stays as it was, so the rest of the frame can be left out.
            if (Math.Abs(now[i] - last[i]) + Math.Abs(now[i + 1] - last[i + 1]) + Math.Abs(now[i + 2] - last[i + 2]) + Math.Abs(now[i + 3] - last[i + 3]) < 7)
            { now[i] = last[i]; now[i + 1] = last[i + 1]; now[i + 2] = last[i + 2]; now[i + 3] = last[i + 3]; continue; }
            left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = y;
        }
        return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
    byte[] Pack(byte[] pixels, Rectangle area)
    {
        int line = area.Width * 4; var before = new byte[line]; var now = new byte[line]; var tries = new byte[5][];
        for (int k = 0; k < 5; k++) tries[k] = new byte[line];
        using var into = new MemoryStream();
        using (var pack = new ZLibStream(into, CompressionLevel.SmallestSize, true))
            for (int y = 0; y < area.Height; y++)
            {
                Array.Copy(pixels, ((area.Y + y) * width + area.X) * 4, now, 0, line);
                int best = 0; long least = long.MaxValue;
                for (int k = 0; k < 5; k++)
                {
                    long sum = 0;
                    for (int i = 0; i < line; i++)
                    {
                        int a = i < 4 ? 0 : now[i - 4], b = before[i], c = i < 4 ? 0 : before[i - 4];
                        byte v = (byte)(now[i] - (k switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, _ => Near(a, b, c) }));
                        tries[k][i] = v; sum += v < 128 ? v : 256 - v;
                    }
                    if (sum < least) (least, best) = (sum, k);
                }
                pack.WriteByte((byte)best); pack.Write(tries[best]);
                (before, now) = (now, before);
            }
        return into.ToArray();
    }
    static int Near(int a, int b, int c) { int p = a + b - c, x = Math.Abs(p - a), y = Math.Abs(p - b), z = Math.Abs(p - c); return x <= y && x <= z ? a : y <= z ? b : c; }

    internal void Save(string path)
    {
        using var file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(file, "IHDR", [.. Big(width), .. Big(height), 8, 6, 0, 0, 0]);
        Chunk(file, "acTL", [.. Big(frames.Count), .. Big(0)]);
        int order = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            var (area, data, ms) = frames[i];
            Chunk(file, "fcTL", [.. Big(order++), .. Big(area.Width), .. Big(area.Height), .. Big(area.X), .. Big(area.Y), (byte)(ms >> 8), (byte)ms, 1000 >> 8, 1000 & 255, 0, (byte)(i == 0 ? 0 : 1)]);
            if (i == 0) Chunk(file, "IDAT", data); else Chunk(file, "fdAT", [.. Big(order++), .. data]);
        }
        Chunk(file, "IEND", []);
    }
    static byte[] Big(int value) { var four = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(four, value); return four; }
    static void Chunk(Stream file, string name, byte[] data)
    {
        byte[] body = [.. System.Text.Encoding.ASCII.GetBytes(name), .. data];
        file.Write(Big(data.Length)); file.Write(body);
        uint sum = 0xFFFFFFFF;
        foreach (byte b in body) { sum ^= b; for (int k = 0; k < 8; k++) sum = (sum & 1) != 0 ? sum >> 1 ^ 0xEDB88320 : sum >> 1; }
        file.Write(Big((int)~sum));
    }
    public void Dispose() => frames.Clear();
}
#endif
