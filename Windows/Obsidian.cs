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
    // Every warm color follows the chosen metal.
    static Color Tone(int color) => Orb.Dye(Hex(color));
    public static string Upper(string s) => s.ToUpper(Words.Culture);

    // 1. Background Layers & Surface Hierarchy (Pure OLED Black -> Subtle Stepped Charcoal)
    public static Color Void => Color.Black;                // #000000 true OLED canvas
    public static Color Recessed => Tone(0x0A0907);          // instrument rail / secondary column
    public static Color Surface => Tone(0x100E0B);           // subtle recessed well / input fill
    public static Color Elevated => Tone(0x1A160F);          // dock tile, hover / active row tint
    public static Color Well => Tone(0x282118);              // active control fill / track

    // 2. Border & Hairline Treatments (Swiss 1px discipline)
    public static Color RowDivider => Color.FromArgb(26, Orb.Dye(Hex(0xD3B478)));        // subtle intra-table / intra-group row hairline
    public static Color Hairline => Color.FromArgb(44, Orb.Dye(Hex(0xD3B478)));          // primary structural divider
    public static Color Line => Tone(0x4A3D2A);              // control border / focused divider
    public static Color LineBright => Tone(0x9C8255);        // hover / active edge
    public static Color SelectedEdge => activeAccent.SelectedEdge;  // subtle accent edge on selected rows/offers
    public static Color Sheen => Tone(0x5A4A32);             // subtle 1px optical highlight

    // 3. Typography Ink Hierarchy (Controlled Bone-White to prevent OLED halation)
    public static Color Ink => Tone(0xEFE6D2);               // primary editorial text
    public static Color InkSoft => Tone(0xE0D5BF);           // secondary body copy
    public static Color InkMuted => Tone(0xC6BAA2);          // labels, captions, metadata
    public static Color InkGhost => Tone(0xA79B82);          // indices, disabled, unknown markers

    // 4. Restrained Semantic & Precision Signal Accents
    public static Color Equip => Hex(0xB4DC98);             // Patina Emerald (EQUIP / BUY / gain)
    public static Color Brass => Orb.Dye(Hex(0xEDBB66)); // Obsidian Brass (CHECK / KEEP / Vendor / active index)
    public static Color Sell => Hex(0xEE8E76);              // Crimson Clay (SELL / PASS / loss / error)
    public static Color Info => Hex(0xC6D0D8);              // Muted Steel (informational note)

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
    // The accents a player can choose from, in the colors of the look that is on.
    // In the orb look the accent is the metal itself: frames, lines, letters and lights all follow it.
    static readonly AccentPreset[] gilded = [new("gold", Hex(0xD3B478), Hex(0xF6E6BD), Hex(0xA98A52), Hex(0x1E1810), Hex(0x2A2216), Hex(0x5A482C)), .. Accents[1..]];
    public static AccentPreset[] Choices => gilded;
    static int accent;
    static AccentPreset activeAccent => Choices[accent];
    public static string AccentId => activeAccent.Id;
    public static Color ItemGold => activeAccent.Primary;           // Active UI accent (buttons, underlines, switches, highlights)
    public static Color AccentLight => activeAccent.Light;
    public static Color AccentDark => activeAccent.Dark;
    public static Color SelectedFill => activeAccent.SelectedFill;
    public static Color SelectedHover => activeAccent.SelectedHover;
    public static void Dress(State s)
    {
        face = s.Face; ApplyAccent(s.OrbAccent);
    }
    // Text on a filled accent, disabled text and the pictograms of the equipment.
    public static Color Off => Tone(0x746A55);
    public static Color Rail => Tone(0x1D1811);
    public static Color Art => ItemGold;
    public static void ApplyAccent(string? id)
    {
        accent = Math.Max(0, Array.FindIndex(Accents, a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));
        Orb.Tint(AccentId, ItemGold);
    }

    // 5. Stat Category Micro-Tick Colors (2px vertical key markers only — never heavy fills)
    public static Color CatLife => Hex(0xD96B78);
    public static Color CatFire => Hex(0xE0844F);
    public static Color CatCold => Hex(0x66B2DC);
    public static Color CatLight => Hex(0xDEC262);
    public static Color CatChaos => Hex(0xAE78DF);
    public static Color CatAttr => Hex(0x84B0CE);

    // Buttons that are not the main one, and the bar that holds the equipment.
    public static Color Pill => Tone(0x15120C);
    public static Color PillHover => Tone(0x272015);
    public static Color DockFill => Tone(0x0B0A08);
    public static Color SwitchOff => Tone(0x2A251C);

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
    public const float DurBarMs = 900f;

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
    // The book letters belong to the look. A player can ask for the plain ones instead.
    static string face = "";
    internal static bool Booked => face != "sans";
    internal static string Serif => Booked ? Book : serif;
    // Windows Forms turns the size into points and back and rounds up. With a main screen at 125% that made 11, 12, 14, 19, 22 and 24
    // one pixel larger, so names did not fit. A hair less than the whole number always ends on it.
    internal const float Hair = .002f;
    internal static Font Exact(string family, int px, FontStyle style = FontStyle.Regular) => new(family, px - Hair, style, GraphicsUnit.Pixel);
    public static Font ItemFace(int px) => Obsidian.Exact(Serif, px, FontStyle.Bold);
    public static Color ItemInk(Item? item) => item?.Rarity switch
    {
        "Normal" => Hex(0xD9D3C6),
        "Magic" => Hex(0xA9B0F8),
        "Rare" => Hex(0xF0DC92),
        "Unique" => Hex(0xE09A5C),
        _ => ItemGold
    };

    public static Font CreateFont(int px, bool strong = false, bool mono = false, bool display = false)
    {
        // One book face for everything. Its small letters are lower, so it is set a little larger.
        if (Booked) return Obsidian.Exact(Book, px <= 12 ? px + 1 : (int)MathF.Round(px * 1.06f), strong ? FontStyle.Bold : FontStyle.Regular);
        // Headlines use the serif face of the item names. Numbers keep the text face, its digits share one height.
        if (display && strong && !mono) return Obsidian.Exact(Serif, px);
        if (display || px >= 20)
        {
            string family = strong && installed.Contains("Segoe UI Variable Display Semib") ? "Segoe UI Variable Display Semib"
                : strong && installed.Contains("Inter SemiBold") ? "Inter SemiBold"
                : strong ? "Segoe UI Semibold" : DisplayFamily;
            return Obsidian.Exact(family, px);
        }
        if (px <= 11)
        {
            string family = strong && installed.Contains("Segoe UI Variable Small Semibol") ? "Segoe UI Variable Small Semibol"
                : strong ? "Segoe UI Semibold" : SmallFamily;
            return Obsidian.Exact(family, px);
        }
        string body = strong && installed.Contains("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold"
            : strong && installed.Contains("Inter Medium") ? "Inter Medium"
            : strong ? "Segoe UI Semibold" : TextFamily;
        return Obsidian.Exact(body, px);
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
        var ink = Color.White;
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
    // Line: the label is a whole line of the item, so it may take more than one line of the table.
    public sealed record DeltaRow(string Label, string Current, string Candidate, string Delta, bool? Positive, Color Category) { public bool Line { get; init; } }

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
            rows.Add(new DeltaRow(label, cur, cand, d.Delta.ToString("+#,0.##;−#,0.##;0", Words.Culture) + unitDelta, d.Delta > 0, StatCategoryColor(d.Key)));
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
        // A count of effects tells the least, so it comes once and last.
        var counts = Counted(gains).Concat(Counted(losses)).ToArray();
        gains = Tidy(gains); losses = Tidy(losses);
        var rows = new List<DeltaRow>(maxRows);
        // What speaks against an item that is turned down comes first and gets the larger half.
        bool against = LossesFirst(reply);
        if (against) (gains, losses) = (losses, gains);
        if (balanceSides && gains.Count > 0 && losses.Count > 0 && maxRows >= 2)
        {
            // Each side gets half of the rows. What one side does not need goes to the other.
            int take = Math.Min(gains.Count, Math.Max(maxRows - maxRows / 2, maxRows - losses.Count));
            for (int i = 0; i < take; i++) rows.Add(gains[i]);
            for (int i = 0; i < losses.Count && rows.Count < maxRows; i++) rows.Add(losses[i]);
            return Close();
        }
        foreach (var g in gains) { if (rows.Count >= maxRows) break; rows.Add(g); }
        foreach (var l in losses) { if (rows.Count >= maxRows) break; rows.Add(l); }
        return Close();
        List<DeltaRow> Close()
        {
            if (counts.Length > 0 && (rows.Count == 0 || maxRows > 3 && rows.Count < maxRows || maxRows >= 8))
                rows.Add(new(Words.OtherEffects, "", "", string.Join("  ", counts.Select(c => c.Delta)), counts.Length == 1 ? counts[0].Positive : null, StatCategoryColor("")));
            return rows;
        }
    }

    // How many effects differ says nothing. A fresh card knows both items, so the lines stand there themselves.
    internal static List<DeltaRow> Told(List<DeltaRow> rows, Profile p, LootReply r, Item? item, string slot, int most = 4)
    {
        int at = rows.FindIndex(x => x.Label == Words.OtherEffects);
        if (at < 0 || r.Archive != null || r.With != null || item == null || slot == "" || ItemFacts.Untold(p, item, slot) is not { Length: > 0 } lines) return rows;
        rows.RemoveAt(at);
        // One line more is no longer than the row that would count it.
        if (lines.Length == most + 1) most++;
        rows.AddRange(lines.Take(most).Select(x => new DeltaRow(x.Line, "", "", Words.EffectWord(x.New), null, StatCategoryColor(x.Line)) { Line = true }));
        if (lines.Length > most) rows.Add(new(Words.OtherEffects, "", "", "+" + (lines.Length - most), null, StatCategoryColor("")));
        return rows;
    }

    internal const string AllElements = "All Elemental Resistances", AllAttributes = "All Attributes";
    internal static readonly (string Name, string[] Of)[] Groups = [(AllAttributes, ["Strength", "Dexterity", "Intelligence"]), (AllElements, ["Fire Resistance", "Cold Resistance", "Lightning Resistance"])];
    static DeltaRow[] Counted(List<DeltaRow> rows) => [.. rows.Where(r => r.Label is "Special Effect" or "Special Effects")];
    // The same number three times is one line, as the game writes it.
    static List<DeltaRow> Tidy(List<DeltaRow> rows)
    {
        rows.RemoveAll(r => r.Label is "Special Effect" or "Special Effects");
        foreach (var (name, of) in Groups)
        {
            var parts = rows.Where(r => of.Contains(r.Label)).ToArray();
            if (parts.Length != 3 || parts.Any(r => r.Delta != parts[0].Delta)) continue;
            rows[rows.IndexOf(parts[0])] = parts[0] with { Label = name };
            rows.Remove(parts[1]); rows.Remove(parts[2]);
        }
        return rows;
    }
    // Names a player knows in fewer words. Only what is drawn changes, the record keeps the name of the game.
    internal static string Neat(string label) => label switch
    {
        "Life Regeneration per second" => "Life per second", "Rarity of Items found" => "Item Rarity", "maximum Life" => "Maximum Life", "maximum Mana" => "Maximum Mana", AllElements => "Elemental Resistances",
        _ => label.Replace(" per Enemy killed", " per Kill").Replace(" per Enemy hit", " per Hit"),
    };
    internal static bool LossesFirst(LootReply r) => r.Verdict is "KORU" or "PASS" && r.LocalGuard is not { Length: > 0 } && r.Out is not { Upgrade: true } && r.With == null;
    // Armour that comes for Evasion is read together. seen are the rows above the table, the other half of a pair follows them at once.
    internal static List<DeltaRow> Paired(List<DeltaRow> rows, IReadOnlyList<DeltaRow>? seen = null)
    {
        DeltaRow? One(IEnumerable<DeltaRow> from, string name) => from.FirstOrDefault(r => r.Label == name);
        foreach (var (name, other) in new[] { ("Armour", "Evasion"), ("Evasion", "Armour") })
        {
            if (One(rows, other) is not { } late) continue;
            if (seen != null && One(seen, name) is { } above && above.Positive != late.Positive) { rows.Remove(late); rows.Insert(0, late); return rows; }
            if (One(rows, name) is not { } first || first.Positive == late.Positive || rows.IndexOf(first) > rows.IndexOf(late)) continue;
            rows.Remove(late); rows.Insert(rows.IndexOf(first) + 1, late); return rows;
        }
        return rows;
    }

    // The numbers of a change look like every other number of the card: 1500 is 1,500 and in Turkish 1.500.
    internal static string Spelled(string change) => AnyNumber.Replace(change, m =>
    {
        string n = m.Value; int at = n.IndexOfAny(['.', ',']);
        if (at > 0 && n.Length - at == 4) n = n.Remove(at, 1);
        return decimal.TryParse(n.Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var v)
            ? v.ToString("#,0.##", Words.Culture) : m.Value;
    });
    static readonly Regex AnyNumber = new(@"\d+(?:[.,]\d+)?", RegexOptions.Compiled);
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
            if (delta.Length == 1) delta = Words.EffectChange(label, positive);
            // These stats exist only as percentages. A reply may leave the sign out.
            if (!delta.Contains('%') && delta.Length > 1 && AlwaysPercent.IsMatch(label)) delta += "%";
            list.Add(new DeltaRow(label, "", "", Spelled(delta), positive, StatCategoryColor(label)));
        }
        return list;
    }

    // 14. Active Session -> LensState mapper
}
