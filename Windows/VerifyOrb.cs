#if VERIFY_UI
using System.Security.Cryptography;

namespace Lens;

/// <summary>Checks of the Obsidian look: its colors, the orb and the sounds that are made at run time.</summary>
internal static class VerifyOrb
{
    static readonly int[] Verdicts = [.. new[] { 1, 2, 3 }, .. Enumerable.Range(5, 17), 23, 24, 25, 26, 27];
    static readonly int[] Hands = [Forge.Page, Forge.Slot, Forge.On, Forge.Off, Forge.Glass];

    internal static void Run(string folder, string at, Action<bool, string> check)
    {
        Colors(check);
        Sounds(folder, check);
        Orbs(check);
        Window(folder, at, check);
    }

    static double Contrast(Color a, Color b)
    {
        static double Part(int v) { double c = v / 255d; return c <= .03928 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4); }
        static double Light(Color c) => .2126 * Part(c.R) + .7152 * Part(c.G) + .0722 * Part(c.B);
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    static void Colors(Action<bool, string> check)
    {
        Obsidian.Dress(new State { Theme = Orb.Id, Accent = "emerald", AeroAccent = "cyan" });
        check(Orb.On && !Aero.On && Obsidian.Void.ToArgb() == Color.Black.ToArgb(), "Obsidian stands on pure black");
        // The page is darkest at the edge and has its light behind the orb, so the text is measured there.
        foreach (var ink in new[] { Obsidian.Equip, Obsidian.Sell, Obsidian.Brass, Obsidian.ItemGold })
        {
            var ground = Backdrop.Shade(ink, .2f);
            double text = Contrast(Obsidian.Ink, ground), quiet = Contrast(Obsidian.InkMuted, ground), verdict = Contrast(ink, ground);
            check(text >= 5.5 && quiet >= 4.5 && verdict >= 3.7, $"text can be read in Obsidian on {ground.R},{ground.G},{ground.B}: ink {text:0.0} muted {quiet:0.0} verdict {verdict:0.0}");
        }
        Obsidian.Dress(new State());
        check(!Orb.On && !Aero.On, "an older record without a look stays black");
        Obsidian.Dress(State.Fresh());
        check(Orb.On, "a new installation starts in Obsidian");
    }

    static void Sounds(string folder, Action<bool, string> check)
    {
        Obsidian.Dress(new State { Theme = Orb.Id });
        var seen = new Dictionary<string, int>(); var lines = new List<string>();
        bool all = true, clean = true, ends = true, hits = true, apart = true, same = true; double loudest = 0, quietest = 9, hands = 0;
        foreach (int id in Verdicts.Concat(Hands))
        {
            if (Forge.Wav(id) is not { } wav) { all = false; lines.Add($"{id}: missing"); continue; }
            apart &= seen.TryAdd(Convert.ToHexString(SHA256.HashData(wav)), id);
            same &= wav.AsSpan().SequenceEqual(Forge.Wav(id));
            int n = (wav.Length - 44) / 4; double peak = 0, sum = 0, first = 0, last = 0; int from = -1;
            for (int i = 0; i < n; i++)
            {
                double l = BitConverter.ToInt16(wav, 44 + i * 4) / 32768d, r = BitConverter.ToInt16(wav, 46 + i * 4) / 32768d, now = Math.Max(Math.Abs(l), Math.Abs(r));
                peak = Math.Max(peak, now); sum += l + r;
                if (i < 24) first = Math.Max(first, now); if (i > n - 48) last = Math.Max(last, now);
            }
            // The loudest tenth of a second is what the ear takes for the volume.
            double loud = 0, part = 0; int wide = 4800;
            for (int i = 0; i < n; i++)
            {
                double v = BitConverter.ToInt16(wav, 44 + i * 4) / 32768d; part += v * v;
                if (i >= wide) { double w = BitConverter.ToInt16(wav, 44 + (i - wide) * 4) / 32768d; part -= w * w; }
                loud = Math.Max(loud, part);
            }
            loud = Math.Sqrt(loud / wide);
            for (int i = 0; i < n && from < 0; i++) if (Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 4)) > peak * 32768 * .6) from = i;
            double blow = from / 48d;
            clean &= peak is > .02 and < .9 && Math.Abs(sum / (2 * n)) < .003; ends &= last < .004 && first < .05;
            if (Forge.LeadOf(id) > 0) hits &= blow is > 45 and < 260;
            if (id < 100) { loudest = Math.Max(loudest, loud); quietest = Math.Min(quietest, loud); } else hands = Math.Max(hands, loud);
            lines.Add($"{id}: {n / 48000d:0.00} s, peak {peak:0.00}, loud {loud:0.000}, blow {blow:0} ms");
        }
        File.WriteAllLines(Path.Combine(folder, "sounds.txt"), lines);
        check(all && Forge.Wav(0) == null && Forge.Wav(99) == null, "every verdict and every press has a sound of its own look");
        check(apart && same, "no two sounds are the same and each is made the same way every time");
        check(clean && ends, "the sounds do not clip, start softly and end in silence");
        check(hits, "the blow comes when the orb changes its color");
        check(loudest / quietest < 2.6 && hands < quietest, $"the verdicts are equally loud and a press is quieter {quietest:0.000} {loudest:0.000} {hands:0.000}");
        // Sounds of the hand exist only in this look, follow the setting and never cover a verdict.
        var level = Chime.Level;
        try
        {
            int before = Chime.Touched;
            Chime.Level = () => 0; Chime.Touch(Forge.Page);
            check(Chime.Touched == before, "with sounds off a press is silent");
            Obsidian.Dress(new State()); Chime.Level = () => 40; Chime.Touch(Forge.Page);
            check(Chime.Touched == before, "the other looks have no sounds for a press");
        }
        finally { Chime.Level = level; }
    }

    static void Orbs(Action<bool, string> check)
    {
        Obsidian.Dress(new State { Theme = Orb.Id });
        // Every kind of equipment has a picture that is not empty and not the one of another.
        var kinds = new[] { "Main I", "Off I", "Helmet", "Body", "Gloves", "Boots", "Belt", "Amulet", "Ring L" };
        var pictures = kinds.Select(Orb.Picture).ToArray();
        check(pictures.All(p => !string.IsNullOrEmpty(p)) && pictures.Distinct().Count() == kinds.Length, "every slot has its own picture " + string.Join(",", pictures));
        ActionButton.MotionOverride = true; OrbView.ForceMotion = false;
        var scene = new OrbScene("Equip", 1, Obsidian.Equip); var no = new OrbScene("Skip", 3, Obsidian.Sell);
        var place = new OrbPlace(150, 150, 90);
        using var a = new Bitmap(300, 300); using var b = new Bitmap(300, 300); using var c = new Bitmap(300, 300);
        void Draw(Bitmap to, OrbShow show, float ms) { using var g = Graphics.FromImage(to); g.Clear(Color.Black); show.Paint(g, ms, 0, 0, new(150, 150)); }
        var rest = new OrbShow(OrbShow.Act.Rest, scene, place);
        var tell = new OrbShow(OrbShow.Act.Tell, scene, place, new OrbShow(OrbShow.Act.Rest, no, place).At(0));
        check(!float.IsInfinity(tell.Tail) && tell.Tail < 6000 && float.IsInfinity(new OrbShow(OrbShow.Act.Rest, scene with { Waiting = true }, place).Tail), "a told orb comes to rest, a waiting one keeps turning");
        Draw(a, tell, tell.Tail); Draw(b, tell, tell.Tail + 5000);
        check(VerifyPolish.Glow(a) > 5 && Equal(a, b), "a resting orb is one still picture");
        Draw(c, tell, OrbShow.Contact - 40); Draw(b, tell, tell.Tail);
        check(!Equal(b, c), "the orb moves before it rests");
        // A piece that is made in the middle of a frame leaves nothing in the frame.
        using (var frame = new Canvas(64, 64)) { Orb.Direct = frame; Orb.Crest(47); Orb.Skull(21); Orb.Direct = null; bool clean = true; for (int y = 0; y < 64; y++) foreach (uint p in frame.Row(y)) clean &= (p & 0xFFFFFF) == 0; check(clean, "a piece made during a frame does not light up its corner"); }
        // The logo is forged from the gold of the ring. It is not the flat white one of the menu.
        foreach (int px in new[] { 26, 52, 124 })
        {
            var logo = Orb.Crest(px); int solid = 0, warm = 0, edge = 0;
            for (int y = 0; y < px; y++) for (int x = 0; x < px; x++) { var p = logo.GetPixel(x, y); if (p.A < 250) continue; if (x < 2 || y < 2 || x >= px - 2 || y >= px - 2) edge++; if (p.R + p.G + p.B < 150) continue; solid++; if (p.R > p.B + 12) warm++; }
            check(solid > px * px / 9 && warm > solid * .8 && edge == 0, $"the logo in the orb is golden and complete at {px}: {warm} of {solid}, {edge} at the edge");
        }
        // Two panels can ask for the same glass at once. Making the picture may not depend on nobody else using it.
        var glass = Orb.Of(36); bool free = true;
        var used = glass.Image.LockBits(new(0, 0, glass.N, glass.N), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { glass.Render(new(123.4, 0, Orb.Smoke(Obsidian.Equip), Orb.Smoke(Obsidian.Equip))); } catch (InvalidOperationException) { free = false; } finally { glass.Image.UnlockBits(used); }
        check(free, "the glass can be made while its picture is in use");
        Orb.Ramp green = Orb.Smoke(Obsidian.Equip), red = Orb.Smoke(Obsidian.Sell);
        bool pure = true;
        for (int i = 0; i < 12; i++)
        {
            using Bitmap onlyRed = new(glass.Render(new(i * 37.3, i * .7f, red, red))), start = new(glass.Render(new(i * 37.3, i * .7f, red, green, 0))),
                end = new(glass.Render(new(i * 37.3, i * .7f, red, green, .9999f))), onlyGreen = new(glass.Render(new(i * 37.3, i * .7f, green, green)));
            pure &= Equal(onlyRed, start) && Most(end, onlyGreen) <= 3;
        }
        check(pure, "no grain of the new color is in the glass before the blow and none of the old one stays");
        // The quick way into the pixels shows the same orb.
        using (var one = new Canvas(400, 400)) using (var two = new Canvas(400, 400))
        {
            var big = new OrbPlace(200, 200, 96); var film = new OrbShow(OrbShow.Act.Tell, scene, big, new OrbShow(OrbShow.Act.Rest, no, big).At(0)); double apart = 0;
            foreach (float ms in new[] { 60f, 240f, 420f, 900f })
            {
                using (var g = Graphics.FromImage(one.Image)) { g.Clear(Color.Black); film.Paint(g, ms, 0, 0); }
                using (var g = Graphics.FromImage(two.Image)) { g.Clear(Color.Black); Orb.Direct = two; film.Paint(g, ms, 0, 0); Orb.Direct = null; }
                long sum = 0; for (int y = 0; y < 400; y++) { var p = one.Row(y); var q = two.Row(y); for (int x = 0; x < 400; x++) for (int s = 0; s < 24; s += 8) sum += Math.Abs((int)(p[x] >> s & 255) - (int)(q[x] >> s & 255)); }
                apart = Math.Max(apart, sum / 480000d);
            }
            check(apart < .8, $"the quick drawing shows the same orb {apart:0.00}");
        }
        // The old word is gone before the new one is seen.
        bool both = false;
        // The compact window has a smaller orb with the item in place of the word. Its picture is taken in the first moment.
        {
            var word = new OrbScene("Disenchant", 7, Color.FromArgb(232, 84, 70)); var item = new OrbScene("", 7, Color.FromArgb(232, 84, 70), "Body");
            foreach (var (one, two) in new[] { (word, item), (item, word) })
            {
                var left = new OrbShow(OrbShow.Act.Rest, one, new(60, 60, 40)).At(0f); var turned = new OrbShow(OrbShow.Act.Stir, two, new(60, 60, 40), left, force: .7f);
                bool stays = false; for (float ms = 0; ms < 400; ms += 5) stays |= turned.TestShown(ms).Old > 0;
                using var shown = new Bitmap(120, 120); using var alone = new Bitmap(120, 120);
                using (var g = Graphics.FromImage(shown)) turned.Paint(g, 0, 0, 0);
                using (var g = Graphics.FromImage(alone)) new OrbShow(OrbShow.Act.Stir, two, new(60, 60, 40), left with { Scene = two }, force: .7f).Paint(g, 0, 0, 0);
                check(!stays && Equal(shown, alone), "nothing of the old content stays in an orb of another size, " + (two.Word == "" ? "item" : "word"));
            }
        }
        for (float ms = 0; ms < 1200; ms += 8) { var (old, fresh) = tell.TestShown(ms); both |= old > .02f && fresh > .02f; }
        check(!both, "two words are never in the glass together");
        Draw(a, rest, 0);
        using var view = new OrbView(scene, 60) { Size = new(170, 170) };
        ActionButton.MotionOverride = false;
        view.CreateControl(); view.Play(tell, 0);
        check(!view.Running && view.Ms >= tell.Tail, "without animation effects the orb stands finished at once");
    }
    static int Most(Bitmap a, Bitmap b)
    {
        int most = 0;
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) { var p = a.GetPixel(x, y); var q = b.GetPixel(x, y); most = Math.Max(most, Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)))); }
        return most;
    }
    static bool Equal(Bitmap a, Bitmap b)
    {
        for (int y = 0; y < a.Height; y += 2) for (int x = 0; x < a.Width; x += 2) if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }

    static void Window(string folder, string at, Action<bool, string> check)
    {
        ActionButton.MotionOverride = true;
        var state = State.Fresh(); state.ShowOverlay = false; state.QuickChecks = false; state.ReplySound = false; state.Accent = "gold";
        Words.Apply(state); state.Active.Level = state.Active.SheetLevel = 48; Obsidian.Dress(state);
        var store = new Store(at);
        using var app = new Session(store, state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
        using var home = new Home(app, 0) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Opacity = .01 };
        app.Window = home; home.Show();
        check(VerifyPolish.Until(() => home.TestBody?.Globe != null, 3000), "the home page has its orb");
        check(VerifyPolish.Until(() => !MotionClock.Active, 9000), "the orb comes to rest and nothing runs");
        home.TestBody.Globe!.Stir(1.6f);
        check(home.TestOrb is { } orb && Math.Abs(orb.Shown.X - orb.Real.X) < 1 && Math.Abs(orb.Shown.Y - orb.Real.Y) < 1 && orb.Real.X > 100, "an orb that was touched leaves from where it stands " + home.TestOrb);
        home.Go(4);
        foreach (string look in new[] { Aero.Id, Orb.Id, Aero.Plain, Orb.Id })
        {
            home.SetTheme(look);
            check(VerifyPolish.Until(() => home.TestMorph == null, 3000) && state.Theme == look && Orb.On == (look == Orb.Id) && Aero.On == (look == Aero.Id), "the window changes to " + look);
        }
        check(new Store(at).Load().Theme == Orb.Id && state.Accent == "gold", "the look is saved and the accent of black is kept");
        ActionButton.MotionOverride = false; home.Go(0); home.RefreshPage();
        check(VerifyPolish.Until(() => home.TestBody.Globe != null, 2000), "the orb returns with the page");
        using (var page = new Bitmap(home.TestBody.Width, home.TestBody.Height))
        {
            home.TestBody.DrawToBitmap(page, new(0, 0, page.Width, page.Height));
            page.Save(Path.Combine(folder, "orb-still.png"));
            var globe = home.TestBody.Globe!; int lit = 0;
            for (int y = globe.Top; y < globe.Bottom; y += 3) for (int x = globe.Left; x < globe.Right; x += 3) { var p = page.GetPixel(x, y); if (Math.Max(p.R, Math.Max(p.G, p.B)) > 60) lit++; }
            check(lit > 80 && !MotionClock.Active, "without animation effects the orb is still there");
        }
        home.Close();
    }
}
#endif
