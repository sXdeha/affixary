using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.RegularExpressions;

namespace Lens;

internal enum LensState { Idle, Capturing, Analyzing, Completed, Error }

/// <summary>
/// Centralized Project Obsidian design tokens, typography resolver,
/// asymmetric motion curves, and signature precision painters.
/// </summary>
internal static class Obsidian
{
    public static Color Hex(int c) => Color.FromArgb((c >> 16) & 255, (c >> 8) & 255, c & 255);
    // Every color has a value for the black look and one for Aero. The black values never change with the other look.
    static Color Tone(int black, int aero) => Hex(Aero.On ? aero : black);
    static Color Tone(int black, int aero, int orb) => Hex(Orb.On ? orb : Aero.On ? aero : black);
    public static string Upper(string s) => s.ToUpper(Words.Culture);

    // 1. Background Layers & Surface Hierarchy (Pure OLED Black -> Subtle Stepped Charcoal)
    public static Color Void => Aero.On ? Hex(0x093A74) : Color.Black;                // #000000 true OLED canvas
    public static Color Recessed => Tone(0x0C0B10, 0x0A3F7E, 0x0A0907);          // instrument rail / secondary column
    public static Color Surface => Tone(0x141318, 0x0C4A8E, 0x100E0B);           // subtle recessed well / input fill
    public static Color Elevated => Tone(0x1C1A22, 0x17619F, 0x1A160F);          // dock tile, hover / active row tint
    public static Color Well => Tone(0x2A2832, 0x1E74B8, 0x282118);              // active control fill / track

    // 2. Border & Hairline Treatments (Swiss 1px discipline)
    public static Color RowDivider => Orb.On ? Color.FromArgb(26, 211, 180, 120) : Aero.On ? Color.FromArgb(30, 255, 255, 255) : Hex(0x1B1A20);        // subtle intra-table / intra-group row hairline
    public static Color Hairline => Orb.On ? Color.FromArgb(44, 211, 180, 120) : Aero.On ? Color.FromArgb(44, 255, 255, 255) : Hex(0x25232B);          // primary structural divider
    public static Color Line => Tone(0x35333D, 0x4A9AD0, 0x4A3D2A);              // control border / focused divider
    public static Color LineBright => Tone(0x625F6C, 0xA5DCF7, 0x9C8255);        // hover / active edge
    public static Color SelectedEdge => activeAccent.SelectedEdge;  // subtle accent edge on selected rows/offers
    public static Color Sheen => Tone(0x404040, 0xBFE9FF, 0x5A4A32);             // subtle 1px optical highlight

    // 3. Typography Ink Hierarchy (Controlled Bone-White to prevent OLED halation)
    public static Color Ink => Tone(0xF4F3F1, 0xFFFFFF, 0xEFE6D2);               // primary editorial text
    public static Color InkSoft => Tone(0xCFCDD6, 0xE4F4FD, 0xD6CAB2);           // secondary body copy
    public static Color InkMuted => Tone(0xA5A2AE, 0xD2EAFA, 0xB2A68E);          // labels, captions, metadata
    public static Color InkGhost => Tone(0x8A8794, 0xB0D6F0, 0x948970);          // indices, disabled, unknown markers

    // 4. Restrained Semantic & Precision Signal Accents
    public static Color Equip => Tone(0x80D6A7, 0xBDF8A6, 0xB4DC98);             // Patina Emerald (EQUIP / BUY / gain)
    public static Color Brass => Tone(0xF1B45E, 0xFFE5A2, 0xEDBB66);             // Obsidian Brass (CHECK / KEEP / Vendor / active index)
    public static Color Sell => Tone(0xFF9286, 0xFFC6B8, 0xEE8E76);              // Crimson Clay (SELL / PASS / loss / error)
    public static Color Info => Tone(0xCECECE, 0xD8F0FC, 0xC6D0D8);              // Muted Steel (informational note)

    // Dynamic User-Selectable Accent Palette (defaults to Champagne Gold)
    public sealed record AccentPreset(string Id, Color Primary, Color Light, Color Dark, Color SelectedFill, Color SelectedHover, Color SelectedEdge);
    public static readonly AccentPreset[] Accents =
    [
        new("gold",    Hex(0xDBBA84), Hex(0xF6E5C4), Hex(0xB89763), Hex(0x23201B), Hex(0x2E2A22), Hex(0x4A4132)),
        new("violet",  Hex(0xB794F6), Hex(0xD7C3FA), Hex(0x916BD4), Hex(0x1F1A26), Hex(0x2B2336), Hex(0x46385C)),
        new("cyan",    Hex(0x7CC4FA), Hex(0xB4DEFC), Hex(0x529FD9), Hex(0x172026), Hex(0x202E38), Hex(0x324B5C)),
        new("emerald", Hex(0x6EE7B7), Hex(0xA7F3D0), Hex(0x47BF90), Hex(0x16241E), Hex(0x1E332A), Hex(0x2D5243)),
        new("rose",    Hex(0xF48FB1), Hex(0xF8BBD0), Hex(0xD16A8D), Hex(0x26191E), Hex(0x362229), Hex(0x543440)),
        new("silver",  Hex(0xD4D4D8), Hex(0xF4F4F5), Hex(0xA1A1AA), Hex(0x202022), Hex(0x2C2C30), Hex(0x48484E))
    ];
    // The same six names, brighter, for a blue ground.
    static readonly AccentPreset[] bright =
    [
        Bright("gold", 0xFFE08C, 0xFFF2CF, 0xE8BC55), Bright("violet", 0xDCCBFF, 0xF1EAFF, 0xB99DF2), Bright("cyan", 0xA2ECFF, 0xDAF8FF, 0x5CC9F0),
        Bright("emerald", 0xB9F394, 0xE0FBCE, 0x82D85E), Bright("rose", 0xFFC8DD, 0xFFE6F0, 0xF497BD), Bright("silver", 0xF1F8FC, 0xFFFFFF, 0xC3D8E6)
    ];
    static AccentPreset Bright(string id, int primary, int light, int dark) => new(id, Hex(primary), Hex(light), Hex(dark), Mix(Hex(0x0C4A8E), Hex(primary), .14f), Mix(Hex(0x0C4A8E), Hex(primary), .24f), Mix(Hex(0x0C4A8E), Hex(primary), .5f));
    // The accents a player can choose from, in the colors of the look that is on.
    // Gold is the metal of the orb look, the other five only color its smoke and its lights.
    static readonly AccentPreset[] gilded = [new("gold", Hex(0xD3B478), Hex(0xF6E6BD), Hex(0xA98A52), Hex(0x1E1810), Hex(0x2A2216), Hex(0x5A482C)), .. Accents[1..]];
    public static AccentPreset[] Choices => Orb.On ? gilded : Aero.On ? bright : Accents;
    static int accent;
    static AccentPreset activeAccent => Choices[accent];
    public static string AccentId => activeAccent.Id;
    public static Color ItemGold => activeAccent.Primary;           // Active UI accent (buttons, underlines, switches, highlights)
    public static Color AccentLight => activeAccent.Light;
    public static Color AccentDark => activeAccent.Dark;
    public static Color SelectedFill => activeAccent.SelectedFill;
    public static Color SelectedHover => activeAccent.SelectedHover;
    // The look and the accent that belongs to it. Each look remembers its own accent.
    public static void Dress(State s)
    {
        string look = s.Theme;
        #if VERIFY_UI
        // Every check can run on the other look as well.
        look = Environment.GetEnvironmentVariable("LENS_LOOK") ?? look;
        #endif
        Aero.Apply(look); Orb.Apply(look); ApplyAccent(Aero.On ? s.AeroAccent : Orb.On ? s.OrbAccent : s.Accent);
    }
    // Text on a filled accent, disabled text and the pictograms of the equipment.
    public static Color Off => Tone(0x707070, 0x9CC6E4, 0x746A55);
    public static Color Rail => Orb.On ? Hex(0x1D1811) : Aero.On ? Color.FromArgb(150, 3, 36, 88) : Hex(0x1E1E1E);
    public static Color Art => Aero.On ? Hex(0xF2FBFF) : ItemGold;
    public static void ApplyAccent(string? id)
    {
        accent = Math.Max(0, Array.FindIndex(Accents, a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));
    }

    // 5. Stat Category Micro-Tick Colors (2px vertical key markers only — never heavy fills)
    public static Color CatLife => Tone(0xD96B78, 0xFFA9B8);
    public static Color CatFire => Tone(0xE0844F, 0xFFBE94);
    public static Color CatCold => Tone(0x66B2DC, 0xA6E3FF);
    public static Color CatLight => Tone(0xDEC262, 0xFFE79A);
    public static Color CatChaos => Tone(0xAE78DF, 0xDDBCFF);
    public static Color CatAttr => Tone(0x84B0CE, 0xBFE2FF);

    // Buttons that are not the main one, and the bar that holds the equipment.
    public static Color Pill => Tone(0x1C1A22, 0x12569A, 0x15120C);
    public static Color PillHover => Tone(0x2A2832, 0x1E74BC, 0x272015);
    public static Color DockFill => Tone(0x0F0E13, 0x0B4482, 0x0B0A08);
    public static Color SwitchOff => Tone(0x39393F, 0x2C6A9E, 0x2A251C);

    // 6. Geometry & Radius Tokens. Buttons are pills, fields and surfaces share one soft corner.
    public const int RadiusNone = 0;
    public const int RadiusSharp = 10;
    public const int RadiusTight = 8;

    // 7. Spacing Scale (4px base grid)
    public const int Space1 = 4;
    public const int Space2 = 8;
    public const int Space3 = 12;
    public const int Space4 = 16;
    public const int Space5 = 24;
    public const int Space6 = 32;

    // 8. Motion Durations (ms) — Sub-300ms UI discipline; asymmetric enter/exit & press/release
    public const float DurPressMs = 105f;
    public const float DurReleaseMs = 155f;
    public const float DurSwitchMs = 280f;
    public const float DurHoverMs = 135f;
    public const float DurEnterMs = 175f;
    public const float DurExitMs = 115f;
    public const float DurNavMs = 200f;
    public const float DurMorphMs = 155f;
    public const float DurBarMs = 210f;
    public const float DurNoticeAccentMs = 220f;

    // Single proportional family, including legacy technical labels.
    static readonly HashSet<string> installed = LoadFamilies();
    public static readonly string DisplayFamily = Pick("Segoe UI Variable Display", "Inter", "Segoe UI");
    public static readonly string TextFamily = Pick("Segoe UI Variable Text", "Inter", "Segoe UI");
    public static readonly string SmallFamily = Pick("Segoe UI Variable Small", "Inter", "Segoe UI");
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    static HashSet<string> LoadFamilies()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var col = new InstalledFontCollection();
            foreach (var fam in col.Families) set.Add(fam.Name);
        }
        catch { }
        return set;
    }

    static string Pick(params string[] names)
    {
        foreach (var n in names) if (installed.Contains(n)) return n;
        return names[^1];
    }

    static readonly string serif = Pick("Georgia", "Cambria", "Times New Roman");
    // The face of the orb look. It is part of Windows, the others only stand in for it.
    internal static readonly string Book = Pick("Palatino Linotype", "Book Antiqua", "Georgia", "Cambria");
    // Aero has no serif. Its headlines use the open sans face that belongs to that time.
    internal static string Serif => Orb.On ? Book : Aero.On ? "Segoe UI Semibold" : serif;
    public static Font ItemFace(int px) => new(Serif, px, Aero.On ? FontStyle.Regular : FontStyle.Bold, GraphicsUnit.Pixel);
    public static Color ItemInk(Item? item) => Orb.On ? item?.Rarity switch
    {
        "Normal" => Hex(0xD9D3C6),
        "Magic" => Hex(0xA9B0F8),
        "Rare" => Hex(0xF0DC92),
        "Unique" => Hex(0xE09A5C),
        _ => ItemGold
    } : item?.Rarity switch
    {
        "Normal" => Hex(0xECEBE8),
        "Magic" => Hex(0xC2D4FA),
        "Rare" => Hex(0xF4EFE0),
        "Unique" => Hex(0xE7D2F8),
        _ => ItemGold
    };

    public static Font CreateFont(int px, bool strong = false, bool mono = false, bool display = false)
    {
        // One book face for everything in the orb look. Its small letters are lower, so it is set a little larger.
        if (Orb.On) return new Font(Book, px <= 12 ? px + 1 : (int)MathF.Round(px * 1.06f), strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        // Headlines use the serif face of the item names. Numbers keep the text face, its digits share one height.
        if (display && strong && !mono) return new Font(Serif, px, FontStyle.Regular, GraphicsUnit.Pixel);
        if (display || px >= 20)
        {
            string family = strong && installed.Contains("Segoe UI Variable Display Semib") ? "Segoe UI Variable Display Semib"
                : strong && installed.Contains("Inter SemiBold") ? "Inter SemiBold"
                : strong ? "Segoe UI Semibold" : DisplayFamily;
            return new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel);
        }
        if (px <= 11)
        {
            string family = strong && installed.Contains("Segoe UI Variable Small Semibol") ? "Segoe UI Variable Small Semibol"
                : strong ? "Segoe UI Semibold" : SmallFamily;
            return new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel);
        }
        string body = strong && installed.Contains("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold"
            : strong && installed.Contains("Inter Medium") ? "Inter Medium"
            : strong ? "Segoe UI Semibold" : TextFamily;
        return new Font(body, px, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    // 10. Canonical Cubic-Bezier & Motion Curves (zero-allocation, Emil Kowalski STANDARDS.md)
    public static float CubicBezier(float x1, float y1, float x2, float y2, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        float cx = 3f * x1, bx = 3f * (x2 - x1) - cx, ax = 1f - cx - bx;
        float cy = 3f * y1, by = 3f * (y2 - y1) - cy, ay = 1f - cy - by;
        float u = t;
        for (int i = 0; i < 5; i++)
        {
            float x = ((ax * u + bx) * u + cx) * u - t;
            if (MathF.Abs(x) < 1e-4f) break;
            float dx = (3f * ax * u + 2f * bx) * u + cx;
            if (MathF.Abs(dx) < 1e-5f) break;
            u = Math.Clamp(u - x / dx, 0f, 1f);
        }
        return ((ay * u + by) * u + cy) * u;
    }

    // Standard hover/color ease: cubic-bezier(0.25, 0.1, 0.25, 1)
    public static float Ease(float t) => CubicBezier(0.25f, 0.1f, 0.25f, 1f, t);
    // Strong UI ease-out: cubic-bezier(0.23, 1, 0.32, 1)
    public static float EaseOutStrong(float t) => CubicBezier(0.23f, 1f, 0.32f, 1f, t);
    // Strong on-screen movement: cubic-bezier(0.77, 0, 0.175, 1)
    public static float EaseInOutStrong(float t) => CubicBezier(0.77f, 0f, 0.175f, 1f, t);
    // Drawer / overlay morph curve: cubic-bezier(0.32, 0.72, 0, 1)
    public static float EaseDrawer(float t) => CubicBezier(0.32f, 0.72f, 0f, 1f, t);
    public static float EaseOutCubic(float t) { t = Math.Clamp(t, 0f, 1f); float u = 1f - t; return 1f - u * u * u; }
    public static float EaseOutExpo(float t) => t <= 0f ? 0f : t >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * t);
    public static float SpringSmooth(float t) => EaseOutStrong(t);
    public static float SpringSnappy(float t) => EaseOutStrong(t);

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    public static void DrawLensCore(Graphics g, Rectangle bounds, LensState state, float phase = 0f, bool reducedMotion = false)
    {
        // The mark never turns into a warning. What went wrong is written next to it.
        var ink = Orb.On ? Color.White : state == LensState.Completed ? ItemGold : Ink;
        if (state == LensState.Analyzing && !reducedMotion)
            ink = Mix(InkSoft, Ink, (1 + MathF.Sin(phase * 2 * MathF.PI)) * .5f);
        FocusArt.Mark(g, bounds, ink);
    }

    public static void DrawEdgeLight(Graphics g, int x, int y, int width, int height, Color accent, float sweep = -1f)
    {
        using var b = new SolidBrush(sweep < 0 ? Line : ItemGold);
        int length = sweep < 0 ? width : Math.Max(24, width / 4);
        // Smooth ping-pong ease-in-out sweep prevents abrupt wrap-around teleportation
        float pos = sweep < 0 ? 0f : EaseInOutStrong(sweep <= 0.5f ? sweep * 2f : (1f - sweep) * 2f);
        g.FillRectangle(b, x + (int)Math.Round((width - length) * pos), y, length, Math.Max(1, height));
    }

    // 13. Stat Delta System — Category classification & structured row parsing
    public sealed record DeltaRow(string Label, string Current, string Candidate, string Delta, bool? Positive, Color Category);

    public static Color StatCategoryColor(string key)
    {
        string k = key.ToLowerInvariant();
        if (k.Contains("fire")) return CatFire;
        if (k.Contains("cold")) return CatCold;
        if (k.Contains("light")) return CatLight;
        if (k.Contains("chaos")) return CatChaos;
        if (k.Contains("life")) return CatLife;
        if (k.Contains("str") || k.Contains("dex") || k.Contains("int") || k.Contains("spirit") || k.Contains("req") || k.Contains("level")) return CatAttr;
        if (k.Contains("speed") || k.Contains("crit") || k.Contains("aps") || k.Contains("move")) return Brass;
        return Ink;
    }

    public static List<DeltaRow> FromResult(Result r, int maxRows = 7)
    {
        var rows = new List<DeltaRow>(maxRows);
        if (r.Current == null) return rows;
        foreach (var d in r.Changes.OrderByDescending(d => d.Key is "weapon DPS" or "Move %").Take(maxRows))
        {
            string cur, cand, label = ChatDraft.StatName(d.Key).TrimEnd(' ', '%');
            if (d.Key == "weapon DPS")
            {
                label = "Weapon DPS";
                cur = r.Current.Rate > 0 ? Theme.F(r.Current.Rate) : "—";
                cand = r.Next.Rate > 0 ? Theme.F(r.Next.Rate) : "—";
            }
            else
            {
                string unit = Item.Res.Contains(d.Key) || d.Key.EndsWith('%') ? "%" : "";
                string Cell(Item item) => Math.Abs(item[d.Key]) > 0.0001 ? Theme.F(item[d.Key]) + unit : Lacks(item, label) ? "0" + unit : "";
                cur = Cell(r.Current);
                cand = Cell(r.Next);
            }
            string unitDelta = Item.Res.Contains(d.Key) || d.Key.EndsWith('%') ? "%" : "";
            rows.Add(new DeltaRow(label, cur, cand, d.Delta.ToString("+0.##;−0.##;0", Words.Culture) + unitDelta, d.Delta > 0, StatCategoryColor(d.Key)));
        }
        return rows;
    }

    // A stat is truly absent only when the item is identified and no unread line mentions it.
    internal static bool Lacks(Item item, string label) => !item.Unidentified &&
        !item.Unknown.Any(line => line.Contains(label, StringComparison.OrdinalIgnoreCase));

    // Short panels show at least one gain and one loss when both exist.
    internal static List<DeltaRow> Balanced(List<DeltaRow> rows, int max)
    {
        var shown = rows.Take(max).ToList();
        foreach (bool side in new[] { true, false })
            if (shown.Count == max && shown.All(r => r.Positive != side) && rows.Find(r => r.Positive == side) is { } other) shown[^1] = other;
        return shown;
    }

    static readonly Regex AlwaysPercent = new(@"^(?:(?:All |Maximum )?(?:Fire|Cold|Lightning|Chaos|Elemental) Resistances?|(?:Movement|Attack|Cast) Speed)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex LeadingSignNum = new(@"^(?<num>[+-]?\d+(?:[.,]\d+)?%?(?:\s*[-–]\s*\d+(?:[.,]\d+)?)?)\s+(?<stat>.+)$", RegexOptions.Compiled);
    static readonly Regex TrailingSignNum = new(@"^(?<stat>.+?)\s+(?<num>[+-]?\d+(?:[.,]\d+)?%?)$", RegexOptions.Compiled);
    static readonly Regex ListSplit = new(@"(?<!\d),\s*|,\s+|;\s*|\r?\n", RegexOptions.Compiled);

    public static List<DeltaRow> FromReply(LootReply reply, int maxRows = 6, bool balanceSides = false)
    {
        var gains = ParseSide(reply.Gains, true);
        var losses = ParseSide(reply.Losses, false);
        var rows = new List<DeltaRow>(maxRows);
        if (balanceSides && gains.Count > 0 && losses.Count > 0 && maxRows >= 2)
        {
            // Each side gets half of the rows. What one side does not need goes to the other.
            int take = Math.Min(gains.Count, Math.Max(maxRows - maxRows / 2, maxRows - losses.Count));
            for (int i = 0; i < take; i++) rows.Add(gains[i]);
            for (int i = 0; i < losses.Count && rows.Count < maxRows; i++) rows.Add(losses[i]);
            return rows;
        }
        foreach (var g in gains) { if (rows.Count >= maxRows) break; rows.Add(g); }
        foreach (var l in losses) { if (rows.Count >= maxRows) break; rows.Add(l); }
        return rows;
    }

    static List<DeltaRow> ParseSide(string raw, bool positive)
    {
        var list = new List<DeltaRow>();
        if (string.IsNullOrWhiteSpace(raw) || raw is "-" or "—" or "Yok" or "None") return list;
        foreach (var rawPart in ListSplit.Split(raw))
        {
            string part = rawPart.Trim();
            if (part == "" || part == Words.Unknown2 || part is "?" or "-" or "—" or "Yok" or "None") continue;
            string label = part;
            string delta = positive ? "+" : "−";
            var m1 = LeadingSignNum.Match(part);
            if (m1.Success)
            {
                string num = m1.Groups["num"].Value.TrimStart('+', '-');
                label = m1.Groups["stat"].Value.Trim();
                if (label.StartsWith("puan ", StringComparison.OrdinalIgnoreCase)) label = label[5..].Trim();
                delta = (positive ? "+" : "−") + num;
            }
            else
            {
                var m2 = TrailingSignNum.Match(part);
                if (m2.Success)
                {
                    string num = m2.Groups["num"].Value.TrimStart('+', '-');
                    label = m2.Groups["stat"].Value.Trim();
                    delta = (positive ? "+" : "−") + num;
                }
            }
            // These stats exist only as percentages. A reply may leave the sign out.
            if (!delta.Contains('%') && delta.Length > 1 && AlwaysPercent.IsMatch(label)) delta += "%";
            list.Add(new DeltaRow(label, "", "", delta, positive, StatCategoryColor(label)));
        }
        return list;
    }

    // 14. Active Session -> LensState mapper
}
