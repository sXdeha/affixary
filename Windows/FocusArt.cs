using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Lens.Theme;

namespace Lens;

// Slot pictograms have no rarity, sockets or base-specific details. Unknown slots use the lens.
internal static class FocusArt
{
    static readonly Dictionary<string, Bitmap?> iconCache = new(StringComparer.Ordinal);
    static readonly Dictionary<(int Argb, int AlphaPct), ImageAttributes> tintCache = new();
    static readonly object iconLock = new();

    static string? SlotIconKey(string slot) => slot switch
    {
        "Gloves" => "gloves",
        "Boots" => "boots",
        "Helmet" => "helmet",
        "Body" => "body",
        "Belt" => "belt",
        "Amulet" => "amulet",
        "Ring L" => "ring-left",
        "Ring R" => "ring-right",
        _ when slot.StartsWith("Main", StringComparison.Ordinal) => "main-hand",
        _ when slot.StartsWith("Off", StringComparison.Ordinal) => "off-hand",
        _ => null
    };

    static Bitmap? LoadSlotIcon(string key, bool compact)
    {
        string variant = compact ? "compact" : "standard";
        string id = $"Affixary.Icons.{variant}.{key}.png";
        lock (iconLock)
        {
            if (iconCache.TryGetValue(id, out var cached)) return cached;
            using var stream = typeof(FocusArt).Assembly.GetManifestResourceStream(id);
            Bitmap? bmp = null;
            if (stream != null)
            {
                using var raw = new Bitmap(stream);
                bmp = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppPArgb);
                using var bg = Graphics.FromImage(bmp);
                bg.DrawImageUnscaled(raw, 0, 0);
            }
            iconCache[id] = bmp;
            return bmp;
        }
    }

    static ImageAttributes GetTintAttributes(Color accent, float opacity)
    {
        float alpha = Math.Clamp(opacity, 0f, 1f);
        var key = (accent.ToArgb(), (int)MathF.Round(alpha * 100f));
        lock (iconLock)
        {
            if (tintCache.TryGetValue(key, out var cached)) return cached;
            if (tintCache.Count >= 16)
            {
                foreach (var old in tintCache.Values) old.Dispose();
                tintCache.Clear();
            }

            // Luminance-preserving tint: maps monochrome silver shading onto the active accent color
            // with a gentle 1.16x highlight lift so bright strokes reach true accent vibrance on OLED black.
            const float lift = 1.16f;
            float r = (accent.R / 255f) * lift;
            float g = (accent.G / 255f) * lift;
            float b = (accent.B / 255f) * lift;
            const float wr = 0.299f, wg = 0.587f, wb = 0.114f;

            // On the sky the dark inside of a pictogram would look like a hole. There it becomes light and only its lines stay a little darker.
            if (Aero.On && accent.R + accent.G + accent.B > 600) { r *= .52f; g *= .42f; b *= .34f; }
            float raise = Aero.On && accent.R + accent.G + accent.B > 600 ? .66f : 0;
            var matrix = new ColorMatrix(new[]
            {
                new[] { wr * r, wr * g, wr * b, 0f, 0f },
                new[] { wg * r, wg * g, wg * b, 0f, 0f },
                new[] { wb * r, wb * g, wb * b, 0f, 0f },
                new[] { 0f,     0f,     0f,     alpha, 0f },
                new[] { raise * .86f, raise * 1.02f, raise * 1.14f, 0f, 1f }
            });

            var attrs = new ImageAttributes();
            attrs.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            tintCache[key] = attrs;
            return attrs;
        }
    }
    internal static string Caption(string s)
    {
        if (s.Length < 2 || s.Any(char.IsLower) || s is "ES" or "API" or "DPS" or "CPU" or "RAM") return s;
        return s[..1] + s[1..].ToLower(Words.Culture);
    }

    internal static void Mark(Graphics g, Rectangle box, Color color) => BrandMark.Draw(g, box, color);

    internal static void Slot(Graphics g, Rectangle box, string slot, float opacity = 1f, Color? ink = null)
    {
        if (!Slots.All.Contains(slot)) { Mark(g, Rectangle.Inflate(box, -box.Width / 5, -box.Height / 5), Soft); return; }
        if (Orb.On && Orb.Picture(slot) is { } picture) { Orb.Lay(g, Orb.Gear(picture, box.Width, ink), box.X, box.Y, opacity); return; }
        string? key = SlotIconKey(slot);
        var bmp = key == null ? null : LoadSlotIcon(key, box.Width <= 40);
        if (bmp == null) { Mark(g, Rectangle.Inflate(box, -box.Width / 5, -box.Height / 5), Soft); return; }

        var state = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var attrs = GetTintAttributes(ink ?? Obsidian.Art, opacity);
        g.DrawImage(bmp, box, 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attrs);
        g.Restore(state);
    }

    internal static void DrawStatGlyph(Graphics g, string stat, Pen p)
    {
        bool Has(string k) => stat.Contains(k, StringComparison.OrdinalIgnoreCase);

        if (Has("Leech"))
        {
            // Siphon droplet with subtle inward draw arrow (distinct for Mana/Life Leech)
            g.DrawBezier(p, 6.5f, 2f, 2f, 7.5f, 2.5f, 13.5f, 6.5f, 13.5f);
            g.DrawBezier(p, 6.5f, 13.5f, 10.5f, 13.5f, 11f, 7.5f, 6.5f, 2f);
            g.DrawBezier(p, 14.5f, 4.5f, 13.5f, 7.5f, 11.5f, 8.5f, 10f, 8.5f);
            g.DrawLines(p, new PointF[] { new(11.8f, 6.6f), new(10f, 8.5f), new(11.8f, 10.3f) });
        }
        else if (Has("Fire"))
        {
            // Minimalist flame silhouette with inner wick
            g.DrawBezier(p, 8f, 1.5f, 13.5f, 6f, 13.5f, 14.5f, 8f, 14.5f);
            g.DrawBezier(p, 8f, 14.5f, 2.5f, 14.5f, 2.5f, 8f, 5.2f, 5.2f);
            g.DrawBezier(p, 5.2f, 5.2f, 5.2f, 7.2f, 6.4f, 7.2f, 8f, 1.5f);
            g.DrawBezier(p, 8f, 8.8f, 9.8f, 10.6f, 9.4f, 12.8f, 8f, 12.8f);
        }
        else if (Has("Cold"))
        {
            g.TranslateTransform(8, 8);
            for (int i = 0; i < 6; i++)
            {
                g.DrawLine(p, 0, 0, 0, -7);
                g.DrawLines(p, new Point[] { new(-2, -6), new(0, -4), new(2, -6) });
                g.RotateTransform(60);
            }
        }
        else if (Has("Lightning"))
        {
            // Crisp single-stroke lightning bolt
            g.DrawLines(p, new PointF[]
            {
                new(9.8f, 1.5f), new(4.2f, 8.2f), new(8.4f, 8.2f), new(6.2f, 14.5f),
                new(11.8f, 7.6f), new(7.8f, 7.6f), new(9.8f, 1.5f)
            });
        }
        else if (Has("Chaos"))
        {
            // 4-point dark chaos star + inner core
            g.DrawPolygon(p, new PointF[]
            {
                new(8f, 1.5f), new(9.8f, 6.2f), new(14.5f, 8f), new(9.8f, 9.8f),
                new(8f, 14.5f), new(6.2f, 9.8f), new(1.5f, 8f), new(6.2f, 6.2f)
            });
            g.DrawEllipse(p, 6.6f, 6.6f, 2.8f, 2.8f);
        }
        else if (Has("Life"))
        {
            g.DrawBezier(p, 8, 14, -5, 6, 4, -2, 8, 5);
            g.DrawBezier(p, 8, 5, 12, -2, 21, 6, 8, 14);
        }
        else if (Has("Mana"))
        {
            // Clean teardrop mana droplet
            g.DrawBezier(p, 8f, 1.8f, 2.5f, 7.8f, 3f, 14.2f, 8f, 14.2f);
            g.DrawBezier(p, 8f, 14.2f, 13f, 14.2f, 13.5f, 7.8f, 8f, 1.8f);
        }
        else if (Has("Spirit"))
        {
            // Floating spirit diamond inside soft ring
            g.DrawEllipse(p, 2.2f, 2.2f, 11.6f, 11.6f);
            g.DrawPolygon(p, new PointF[] { new(8f, 4.5f), new(11.2f, 8f), new(8f, 11.5f), new(4.8f, 8f) });
        }
        else if (Has("Crit"))
        {
            // Precision crosshair + spark
            g.DrawLine(p, 8f, 1.5f, 8f, 14.5f);
            g.DrawLine(p, 1.5f, 8f, 14.5f, 8f);
            g.DrawEllipse(p, 4.2f, 4.2f, 7.6f, 7.6f);
        }
        else if (Has("Speed"))
        {
            for (int i = 0; i < 3; i++)
                g.DrawBezier(p, 1, 6 + i * 4, 9, 6 + i * 4, 7, 2 + i * 4, 15, 2 + i * 4);
        }
        else if (Has("Evasion"))
        {
            // Agile double upward chevron (evasive wing)
            g.DrawLines(p, new PointF[] { new(2.5f, 9f), new(8f, 3f), new(13.5f, 9f) });
            g.DrawLines(p, new PointF[] { new(3.5f, 13.5f), new(8f, 8.2f), new(12.5f, 13.5f) });
        }
        else if (Has("Energy Shield") || stat.Equals("ES", StringComparison.OrdinalIgnoreCase) || Has("ES "))
        {
            // Hexagonal energy prism
            g.DrawPolygon(p, new PointF[] { new(8f, 1.5f), new(13.8f, 4.8f), new(13.8f, 11.2f), new(8f, 14.5f), new(2.2f, 11.2f), new(2.2f, 4.8f) });
            g.DrawLine(p, 8f, 1.5f, 8f, 14.5f);
        }
        else if (Has("Armour") || Has("Resistance") || Has("Block"))
        {
            g.DrawPolygon(p, new Point[] { new(8, 1), new(14, 3), new(13, 10), new(8, 15), new(3, 10), new(2, 3) });
        }
        else if (Has("Damage") || Has("DPS") || Has("Physical") || Has("Attack"))
        {
            // Minimalist diagonal blade
            g.DrawLine(p, 13.5f, 2.5f, 4.8f, 11.2f);
            g.DrawLine(p, 3.8f, 8.2f, 7.8f, 12.2f);
            g.DrawLine(p, 4.8f, 11.2f, 2.4f, 13.6f);
        }
        else if (Has("Strength") || Has("Dexterity") || Has("Intelligence") || Has("Attribute"))
        {
            // Clean hollow diamond attribute node
            g.DrawPolygon(p, new PointF[] { new(8f, 2f), new(13.5f, 8f), new(8f, 14f), new(2.5f, 8f) });
        }
        else if (Has("Skill") || Has("Level"))
        {
            // Crisp plus badge for +Skill levels
            g.DrawLine(p, 8f, 3f, 8f, 13f);
            g.DrawLine(p, 3f, 8f, 13f, 8f);
        }
        else
        {
            g.DrawLine(p, 2, 12, 2, 9); g.DrawLine(p, 7, 12, 7, 3); g.DrawLine(p, 12, 12, 12, 6);
        }
    }
}

internal sealed partial class Sheet
{
    internal void SlotArt(string slot, int x, int y, int size) =>
        Later(g => FocusArt.Slot(g, new Rectangle(Pad + Px(x), Px(y), Px(size), Px(size)), slot));

    // Small monochrome symbols are reserved for the full-width stat row.
    internal void StatMark(string stat, int x, int y)
    {
        Later(g =>
        {
            var save = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(Pad + Px(x), Px(y));
            g.ScaleTransform(Px(16) / 16f, Px(16) / 16f);
            using var p = new Pen(Orb.On ? Gold : Soft, 1.1f) { LineJoin = Orb.On ? LineJoin.Miter : LineJoin.Round, StartCap = Orb.On ? LineCap.Flat : LineCap.Round, EndCap = Orb.On ? LineCap.Flat : LineCap.Round };
            FocusArt.DrawStatGlyph(g, stat, p);
            g.Restore(save);
        });
    }
}
