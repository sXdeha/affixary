#if VERIFY_UI
using System.Runtime.InteropServices;
using static Lens.VerifyPolish;
namespace Lens;

/// <summary>The window itself: its own corner instead of a title bar, the page that follows a pulled edge, the light of the menu, the search and the dock.</summary>
internal static class VerifyWindow
{
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr window, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr to, uint flags);
    // The window as it stands on the desktop, without the frame of Windows.
    static Bitmap Shot(Home home)
    {
        Application.DoEvents();
        using var all = new Bitmap(home.Width, home.Height);
        using (var g = Graphics.FromImage(all)) { var hdc = g.GetHdc(); PrintWindow(home.Handle, hdc, 2); g.ReleaseHdc(hdc); }
        var at = home.PointToScreen(Point.Empty); var shot = new Bitmap(home.ClientSize.Width, home.ClientSize.Height);
        using (var g = Graphics.FromImage(shot)) g.DrawImage(all, home.Left - at.X, home.Top - at.Y);
        return shot;
    }
    // The page exactly as it stands in the window. PrintWindow may ask for a new one and then hides what was left over.
    static Bitmap Kept(Home home, Control? of = null)
    {
        var page = of ?? home.TestBody.Parent!; var shot = new Bitmap(page.ClientSize.Width, page.ClientSize.Height);
        using var from = Graphics.FromHwnd(page.Handle); using var g = Graphics.FromImage(shot); var a = from.GetHdc(); var b = g.GetHdc();
        BitBlt(b, 0, 0, shot.Width, shot.Height, a, 0, 0, 0x00CC0020); g.ReleaseHdc(b); from.ReleaseHdc(a); return shot;
    }
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint how);
    const string Boots = "Item Class: Boots\nRarity: Rare\nStorm Trail\nLeather Boots\n--------\nEvasion Rating: 33\n--------\nItem Level: 31\n--------\n+10 to maximum Life\n+30% to Fire Resistance";

    internal static void Run(string folder, Action<bool, string> check)
    {
        bool? old = ActionButton.MotionOverride; ActionButton.MotionOverride = true;
        if (Environment.GetEnvironmentVariable("LENS_FILM") != null) { Film(folder); ActionButton.MotionOverride = old; return; }
        Start(folder, check);
        string at = Path.Combine(folder, "window-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (language, small) in new[] { ("tr", false), ("en", true) })
            {
                string where = language + (small ? " compact" : "");
                var state = new State { ShowOverlay = false, QuickChecks = false, ReplySound = false, ChatMode = false, UiLanguage = language, ReplyLanguage = language, CompactView = small };
                Words.Apply(state); state.Active.Level = state.Active.SheetLevel = 48; state.Active.Record("Boots", Reader.Parse(Boots));
                using var app = new Session(new Store(at + where.Replace(' ', '-')), state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
                foreach (string name in new[] { "Gale Hold", "Işık Çemberi", "Doom Grip" }) app.Recent.Add(Reader.Parse(Boots.Replace("Storm Trail", name)));
                using var home = new Home(app, 7) { StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Opacity = .01 };
                app.Window = home; home.Show(); Until(() => home.TestDock.Visible, 2000); Until(() => false, 500);
                home.Location = new(140, 90);
                Frame(home, folder, where, check);
                home.Opacity = 1; home.Location = new(-6000, 100); Until(() => false, 60);
                Tiles(home, where, check);
                Pull(home, app, folder, where, check);
                Light(home, where, check);
                Search(home, app, folder, where, check);
                Pill(home, where, check);
                Gallery(home, state, folder, small, check);
                check(Until(() => !MotionClock.Active, 6000), "nothing runs in a window that rests " + where);
                home.Close();
            }
        }
        finally { ActionButton.MotionOverride = old; foreach (string made in Directory.GetDirectories(folder, "window-*")) Directory.Delete(made, true); }
    }

    // The mark of a choice bar goes over its choices and leaves nothing behind: what stands in the window is what a new painting gives.
    static void Pill(Home home, string where, Action<bool, string> check)
    {
        int page = home.Page; home.Go(4); Until(() => !MotionClock.Active, 4000);
        ActionButton[] Bar() => [.. home.Everything.OfType<ActionButton>().Where(b => b.Kind.StartsWith("seg") && b.Parent != home.TestBody)];
        foreach (int to in new[] { 2, 4, 1, 5, 0 })
        {
            if (Bar() is not { Length: 6 } bar) { check(false, "the settings have six pages " + where); return; }
            bar[to].Exercise(); Until(() => !MotionClock.Active, 4000); DwmFlush(); DwmFlush();
            using var stands = Kept(home, Bar()[0].Parent!); home.Invalidate(true); Bar()[0].Parent!.Refresh(); foreach (Control c in Bar()) c.Refresh(); Until(() => false, 30);
            using var fresh = Kept(home, Bar()[0].Parent!); int left = 0;
            for (int y = 0; y < fresh.Height; y++) for (int x = 0; x < fresh.Width; x++) if (Math.Abs(fresh.GetPixel(x, y).G - stands.GetPixel(x, y).G) > 6) left++;
            check(left == 0, $"the mark leaves nothing behind on its way to {to} {where}: {left}");
        }
        home.Go(page); Until(() => !MotionClock.Active, 4000);
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Box box);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    struct Box { public int Left, Top, Right, Bottom; }
    // Counts what is painted anew, on the window and on everything in it.
    sealed class Paints : IMessageFilter { internal int Count; public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x000F) Count++; return false; } }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Box box);
    // What Windows really shows of the window and of the pane over it, while it fills the monitor and comes back. Only these two
    // are photographed, never the screen: other programs of the player are nobody's business.
    static void Film(string folder)
    {
        string at = Path.Combine(folder, "window-film-" + Guid.NewGuid().ToString("N"));
        var state = new State { ShowOverlay = false, QuickChecks = false, ReplySound = false }; Words.Apply(state);
        using var app = new Session(new Store(at), state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
        using var home = new Home(app, 0) { ShowInTaskbar = false, Opacity = .01 };
        app.Window = home; home.Show();
        Until(() => false, 700); var side = Screen.AllScreens[^1].Bounds; home.Bounds = new(side.X + 250, side.Y + 400, 1300, 560);
        if (!side.Contains(home.Bounds)) throw new InvalidOperationException("The window is not where it is filmed");
        home.Opacity = 1; home.AllowTransparency = false; Until(() => false, 1200); // a window that was ever transparent is repainted by Windows more often
        File.WriteAllText(Path.Combine(folder, "film.txt"), string.Join("\n", Screen.AllScreens.Select(s => $"{s.Bounds} {s.Primary}")) + $"\nside {side} home {home.Bounds} dpi {home.DeviceDpi} {home.WindowState} visible {home.Visible}\n");
        foreach (string act in new[] { "fills", "back", "turns", "small", "large" })
        {
            var shots = new List<(double At, Bitmap Picture)>(); bool run = true; double begun = MotionClock.NowMs;
            var window = home.Handle;
            var eye = new Thread(() =>
            {
                while (Volatile.Read(ref run))
                {
                    var b = new Bitmap(side.Width, side.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb); double now = MotionClock.NowMs - begun;
                    using (var g = Graphics.FromImage(b))
                    {
                        g.Clear(Color.SteelBlue);
                        foreach (var pick in new Func<IntPtr>[] { () => window, () => home.TestFlight?.Handle ?? 0 })
                        {
                            var hwnd = pick();
                            if (hwnd == 0 || !GetWindowRect(hwnd, out var r) || r.Right <= r.Left) continue;
                            using var one = new Bitmap(r.Right - r.Left, r.Bottom - r.Top, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                            using (var o = Graphics.FromImage(one)) { var hdc = o.GetHdc(); PrintWindow(hwnd, hdc, 2); o.ReleaseHdc(hdc); }
                            g.DrawImageUnscaled(one, r.Left - side.X, r.Top - side.Y);
                        }
                    }
                    shots.Add((now, b));
                }
            });
            eye.Start();
            if (act is "fills" or "back" or "turns") home.Corner[1].Run(); else home.SetCompact(act == "small");
            if (act == "turns") { Until(() => home.TestFlight is not { TestPlace: < .5 }, 1000); home.Corner[1].Run(); }
            if (act == "turns" && home.TestFlight is not { Back: true }) throw new InvalidOperationException("The second press did not turn the window around");
            Until(() => home.TestArrived, 3000); Until(() => false, 150); Volatile.Write(ref run, false); eye.Join();
            int wide = 640, high = side.Height * 640 / side.Width;
            using var sheet = new Bitmap(4 * (wide + 4), (shots.Count + 3) / 4 * (high + 4));
            using (var g = Graphics.FromImage(sheet)) for (int i = 0; i < shots.Count; i++)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; int x = i % 4 * (wide + 4), y = i / 4 * (high + 4);
                g.DrawImage(shots[i].Picture, x, y, wide, high); g.DrawString($"{shots[i].At:0}", SystemFonts.DefaultFont, Brushes.Lime, x + 4, y + 4);
                if (act == "fills" && i is 4 or 6) shots[i].Picture.Save(Path.Combine(folder, $"film-{act}-{i}.png"));
            }
            sheet.Save(Path.Combine(folder, $"film-{act}.png")); foreach (var shot in shots) shot.Picture.Dispose();
        }
        home.Close();
    }

    // The window opens as it does for the player: nothing sets its size or place afterwards.
    static void Start(string folder, Action<bool, string> check)
    {
        foreach (bool small in new[] { false, true }) foreach (int page in new[] { 0, 4 })
        {
            string where = $"page {page}{(small ? " compact" : "")}", at = Path.Combine(folder, "window-start-" + Guid.NewGuid().ToString("N"));
            var state = new State { ShowOverlay = false, QuickChecks = false, ReplySound = false, CompactView = small };
            Words.Apply(state);
            using var app = new Session(new Store(at), state, () => throw new Exception("Unexpected clipboard access")) { TestBridge = true };
            using var home = new Home(app, page) { ShowInTaskbar = false, Opacity = .01 };
            app.Window = home; home.Show(); Until(() => false, 700);
            GetClientRect(home.Handle, out var real);
            check(home.ClientSize == new Size(real.Right, real.Bottom) && home.TestExtent == home.ClientSize && home.TestDock.Bottom == real.Bottom, $"a new window is filled by its page {where}: real {real.Right}x{real.Bottom}, page {home.TestExtent}, dock {home.TestDock.Bottom}, outer {home.Size}");
            // Moving takes the finished picture along, nothing is painted again.
            if (Environment.GetEnvironmentVariable("LENS_SEEN") != null) { home.Opacity = 1; var side = Screen.AllScreens[^1].WorkingArea; home.Location = new(side.X + 80, side.Y + 80); Until(() => false, 300); }
            // The orb and the numbers come to rest first, also on a computer that is busy.
            for (int calm = 0; calm < 6; calm++) { Until(() => !MotionClock.Active, 6000); Until(() => false, 60); if (!MotionClock.Active) break; }
            var paints = new Paints(); Application.AddMessageFilter(paints);
            var from = home.Location; long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            using (var calmly = Shot(home)) calmly.Save(Path.Combine(folder, $"window-calm-{page}.png"));
            SendMessageW(home.Handle, 0x0231, 0, 0);
            for (int i = 1; i <= 60; i++) { SetWindowPos(home.Handle, 0, from.X + i, from.Y + i / 2, home.Width, home.Height, 0x0014); Application.DoEvents(); }
            double ms = System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds / 60;
            SendMessageW(home.Handle, 0x0232, 0, 0); Application.DoEvents(); Application.RemoveMessageFilter(paints);
            File.AppendAllText(Path.Combine(folder, "window.txt"), $"move {where}: {ms:0.00} ms a step, {paints.Count} paints\n");
            check(paints.Count <= 4 && home.Location == new Point(from.X + 60, from.Y + 30), $"a window that is moved is not painted again {where}: {paints.Count} paints, {ms:0.00} ms a step");
            if (page == 0) Fills(home, folder, check);
            home.Close();
        }
    }
    // The button in the corner and back, with a real window and a real clock. Then the same way picture by picture.
    static void Fills(Home home, string folder, Action<bool, string> check)
    {
        foreach (bool on in new[] { true, false })
        {
            string where = on ? "to the whole monitor" : "back";
            home.Corner[1].Run();
            if (home.TestFlight is not { } way) { check(false, "the window moves by itself " + where); return; }
            // Windows gets a finished picture. A half transparent one is mixed in another way on an HDR screen and turns dark.
            foreach (double place in new[] { .3, .97 })
            {
                Until(() => way.TestPlace >= place, 1000); way.TestPause(); way.TestAsk = true; Until(() => !way.TestAsk, 1000);
                // A mark at the edge of the page stands for whatever the small page had there.
                using (var g = Graphics.FromHwnd(home.TestBody.Parent!.Handle)) g.FillRectangle(Brushes.White, 2, 60, 14, 60);
                var (points, wide, area) = way.TestSeen; int open = 0, light = 0;
                for (int y = area.Top + 10; y < area.Bottom - 10; y += 3) for (int x = area.Left + 10; x < area.Right - 10; x += 3) { uint p = points[y * wide + x]; if (p >> 24 != 255) open++; if ((p >> 8 & 255) > 150) light++; }
                check(open == 0 && light > 60, $"the picture on the way is whole and bright {where} at {place}: {open} open, {light} bright");
                way.TestResume();
            }
            Until(() => home.TestArrived, 4000); GetClientRect(home.Handle, out var end);
            // Nothing of the page in its earlier size may be left beside the new one.
            Until(() => !MotionClock.Active, 3000); DwmFlush(); DwmFlush();
            using (var stands = Kept(home))
            {
                home.Invalidate(true); home.Refresh(); foreach (Control c in home.Controls) c.Refresh(); Until(() => false, 60);
                using var fresh = Kept(home); int left = 0;
                for (int y = 0; y < fresh.Height; y += 2) for (int x = 0; x < fresh.Width; x += 2) if (Math.Abs(fresh.GetPixel(x, y).G - stands.GetPixel(x, y).G) > 24) left++;
                stands.Save(Path.Combine(folder, $"window-stands-{(on ? "full" : "back")}{(home.Compact ? "-compact" : "")}.png"));
                check(left == 0, $"nothing of the old page is left {where}{(home.Compact ? " compact" : "")}: {left}");
            }
            var beats = way.TestBeats; double worst = beats.Zip(beats.Skip(1)).Max(b => b.Second.At - b.First.At), all = beats[^1].At - beats[0].At;
            File.AppendAllText(Path.Combine(folder, "window.txt"), $"{where}: {beats.Count} pictures, one every {all / beats.Count:0.0} ms, longest wait {worst:0.0} ms\n");
            check(way.Trouble == null, $"nothing goes wrong on the way {where} {way.Trouble}");
            check(beats[^1].Window == way.Goal && home.RectangleToScreen(home.ClientRectangle) == way.Goal && home.TestExtent == new Size(end.Right, end.Bottom), $"the real window stands exactly where the movement ends {where}: {way.Goal} {home.RectangleToScreen(home.ClientRectangle)}");
            Until(() => !MotionClock.Active, 3000);
        }
        foreach (bool on in new[] { true, false })
        {
            home.Corner[1].Run();
            if (home.TestFlight is not { } stage) { check(false, "the window moves to its new size"); return; }
            stage.TestPause(); var words = new List<double>(); double from;
            for (int ms = 0; ms <= 600; ms += 60)
            {
                var (_, picture) = stage.TestAt(ms); using (picture) { if (ms == 120) using (var cut = picture.Clone(new Rectangle(picture.Width / 2 - 260, picture.Height * 2 / 5, 520, 330), picture.PixelFormat)) cut.Save(Path.Combine(folder, $"window-words-{(on ? "up" : "back")}.png")); words.Add(Words(picture) / Math.Pow(stage.TestLetters, 2)); }
            }
            from = Math.Min(words[0], words[^1]);
            // Two pictures that do not lie over each other show every word twice and half as bright.
            check(words.Min() > from * .5 && from > 0, $"no word is seen twice {(on ? "on the way up" : "on the way back")} {string.Join(" ", words.Select(w => (w / from).ToString("0.00")))}");
            stage.TestResume(); Until(() => home.TestArrived, 4000); Until(() => !MotionClock.Active, 3000);
        }
        static double Words(Bitmap picture)
        {
            int n = 0;
            for (int y = picture.Height / 2; y < picture.Height * 4 / 5; y += 2) for (int x = picture.Width / 4; x < picture.Width * 3 / 4; x += 2) { var p = picture.GetPixel(x, y); if (p.R > 170 && p.G > 150) n++; }
            return n;
        }
    }

    static void Frame(Home home, string folder, string where, Action<bool, string> check)
    {
        var client = home.RectangleToScreen(home.ClientRectangle); int side = client.Left - home.Left;
        check(client.Top == home.Top && side > 0 && home.Right - client.Right == side && home.Bottom - client.Bottom == side, $"the page begins at the upper edge of the window {where} {home.Bounds} {client}");
        var size = home.ClientSize; home.ClientSize = size; GetClientRect(home.Handle, out var real);
        check(size == new Size(real.Right, real.Bottom), $"the page is as large as the window really is {where} {size} {real.Right}x{real.Bottom}");
        check(home.ClientSize == size, $"the size of the page is kept {where} {size} {home.ClientSize}");
        var corner = home.Corner;
        check(corner.Count == 3 && corner.All(b => b.Visible) && corner[2].Right <= home.ClientSize.Width, "three buttons stand in the corner " + where);
        var menu = home.Controls.OfType<Sheet>().First(s => s.Top == 0);
        string over = string.Join(" ", menu.Controls.Cast<Control>().Where(c => corner.Any(b => b.Bounds.IntersectsWith(c.Bounds))).Select(c => c.Text + c.Bounds));
        check(over == "", "nothing of the menu lies under them " + where + over);
        int mid = corner[1].Left + corner[1].Width / 2, line = corner[1].Top + corner[1].Height / 2;
        check(home.TestHit(new(mid, line)) == 9 && home.TestHit(new(mid - 200, 2)) == 12 && home.TestHit(new(2, 2)) == 13 && home.TestHit(new(home.ClientSize.Width - 2, 2)) == 14 && home.TestHit(new(4, line)) == 2 && home.TestHit(new(300, 300)) == 1, "the bar moves the window and its edge pulls it " + where);
        IntPtr To(Point p) { p = home.PointToScreen(p); return (IntPtr)((p.Y & 0xFFFF) << 16 | p.X & 0xFFFF); }
        check(SendMessageW(menu.Handle, 0x0084, 0, To(new(4, line))) == -1 && SendMessageW(home.Handle, 0x0084, 0, To(new(4, line))) == 2, "the empty part of the menu belongs to the window " + where);
        // Each picture is drawn at every moment of its movement.
        using (var sheet = new Bitmap(8 * 72, 4 * 64)) using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.Black);
            for (int row = 0; row < 4; row++) for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                FrameButton.Render(g, new(i * 72, row * 64, 72, 64), 2, row switch { 0 => FrameButton.Part.Least, 3 => FrameButton.Part.Close, _ => FrameButton.Part.Most }, row == 2 ? 0 : t, 0, row == 2 ? t : 0, row == 2 ? 0 : t);
            }
            sheet.Save(Path.Combine(folder, "window-icons.png"));
        }
        corner[1].Hover(true);
        check(corner[1].Moving && Until(() => !corner[1].Moving, 2000) && corner[1].TestState is { Light: 1, Move: 1 }, "a button lights up and comes to rest " + where);
        corner[1].Hover(false); Until(() => !corner[1].Moving, 2000);
        check(corner[1].TestState is { Light: 0, Move: 0 }, "and its light goes out " + where);
        var rest = home.Bounds; corner[1].Run();
        check(Until(() => home.TestArrived && home.WindowState == FormWindowState.Maximized, 3000) && Until(() => !corner[1].Moving, 2000) && corner[1].TestState.Turn == 1, "the middle button fills the monitor and turns " + where);
        var area = Screen.FromControl(home).WorkingArea; client = home.RectangleToScreen(home.ClientRectangle);
        check(client.Top == area.Top && client.Left == area.Left && client.Right == area.Right && area.Bottom - client.Bottom is >= 0 and <= 2, $"the page fills the free area exactly {where} {client} {area}");
        corner[1].Run();
        check(Until(() => home.TestArrived && home.WindowState == FormWindowState.Normal, 3000) && home.Bounds == rest, "and brings the window back " + where);
        Until(() => !corner[1].Moving, 2000);
    }

    static void Tiles(Home home, string where, Action<bool, string> check)
    {
        var dock = home.TestDock; int n = dock.Tiles.Length; float middle = dock.Width / dock.TestUnit / 2; string off = "";
        for (int i = 0; i < n; i++)
        {
            dock.ForceMotion = true; dock.TestPointer(dock.TestMiddle(i), GearDock.FullHeight - 40); dock.TestAdvance(700);
            var tiles = dock.Tiles; float left = middle - tiles[0].Left, right = tiles[^1].Left + tiles[^1].Size - middle;
            if (Math.Abs(left - right) > .1f) off += $" {i}:{left:0.0}/{right:0.0}";
            // The tile under the pointer is still the one that was pointed at.
            float point = dock.TestMiddle(i); if (Enumerable.Range(0, n).Any(j => j != i && j != 5 && tiles[j].Size > tiles[i].Size) || tiles[i].Size < 60 || point < tiles[i].Left || point > tiles[i].Left + tiles[i].Size) off += $" {i} lost {tiles[i]} {point} {string.Join(",", tiles.Select(t => (int)t.Size))}";
        }
        check(off == "", "the bar of the dock stays in the middle while its tiles grow " + where + off);
        dock.TestLeave(); dock.TestAdvance(900); dock.ForceMotion = false;
    }

    static void Pull(Home home, Session app, string folder, string where, Action<bool, string> check)
    {
        var rest = home.Bounds;
        foreach (int page in new[] { 7, 4, 8, 0 })
        {
            home.Go(page, fromKeyboard: true); Until(() => home.TestArrived && !home.TestStage.IsAnimating, 2000);
            int dpi = home.TestBody.ScaleDpi; var body = home.TestBody; bool same = true, black = false; double slow = 0;
            SendMessageW(home.Handle, 0x0231, 0, 0);
            for (int i = 1; i <= 24; i++)
            {
                long begun = System.Diagnostics.Stopwatch.GetTimestamp();
                home.Bounds = new(rest.X, rest.Y, rest.Width + i * 14, rest.Height + i * 9);
                if (i > 1) slow = Math.Max(slow, System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds);
                same &= home.TestMorph is { Pulled: true, Visible: true } m && m.Size == home.ClientSize && home.Controls.GetChildIndex(m) == 0;
                if (i == 24 && page != 0) using (var shot = Shot(home)) { shot.Save(Path.Combine(folder, $"window-pull-{page}{(where.Length > 2 ? "-compact" : "")}.png")); black = VerifyPolish.Glow(shot) < 1; }
            }
            check(same && !black, $"page {page} follows the edge as one picture {where}");
            File.AppendAllText(Path.Combine(folder, "window.txt"), $"{where} page {page}: dearest step {slow:0.0} ms\n");
            check(Until(() => home.TestMorph is { Pulled: false }, 1500) && home.TestBody != body && home.TestBody.ScaleDpi > dpi, $"when the hand rests the page is laid out larger {where} {page} {dpi} {home.TestBody.ScaleDpi}");
            // The hand goes on before the change is over, then lets go.
            home.Bounds = new(rest.X, rest.Y, rest.Width + 100, rest.Height + 60);
            check(home.TestMorph is { Pulled: true }, $"it can go on at once {where} {page}");
            home.Bounds = rest; SendMessageW(home.Handle, 0x0232, 0, 0);
            check(Until(() => home.TestArrived, 2000) && home.Bounds == rest && home.TestBody.ScaleDpi == dpi && home.TestExtent == home.ClientSize, $"it comes back as it was {where} {page}");
            check(home.TestBody.Parent!.Right == home.ClientSize.Width && home.Corner[2].Right <= home.ClientSize.Width && home.Corner[2].Right > home.ClientSize.Width - 30, $"every part has its new place {where} {page}");
        }
        // Pulled only sideways the letters keep their size and their shape at every step, as they stand in the finished window.
        foreach (int page in new[] { 0, 4, 7 })
        {
            home.Go(page, fromKeyboard: true); Until(() => !MotionClock.Active, 3000);
            int calm = home.TestBody.ScaleDpi, logo = Mark(home), worst = 0, most = 0; home.TestRelays.Clear();
            var steps = new List<double>();
            using (var calmly = Shot(home)) calmly.Save(Path.Combine(folder, $"window-calm-{page}.png"));
            SendMessageW(home.Handle, 0x0231, 0, 0);
            for (int i = 1; i <= 60; i++)
            {
                long begun = System.Diagnostics.Stopwatch.GetTimestamp();
                home.Bounds = new(rest.X, rest.Y, rest.Width + (i <= 30 ? i : 60 - i) * 16, rest.Height); Application.DoEvents();
                steps.Add(System.Diagnostics.Stopwatch.GetElapsedTime(begun).TotalMilliseconds);
                if (home.TestMorph != null) { int seen = Math.Abs(Mark(home) - logo); if (seen > 1 && worst <= 1) using (var odd = Shot(home)) odd.Save(Path.Combine(folder, $"window-odd-{page}.png")); worst = Math.Max(worst, seen); most = Math.Max(most, home.TestBody.ScaleDpi - calm); }
                if (i == 30) using (var broad = Shot(home)) broad.Save(Path.Combine(folder, $"window-wide-{page}{(where.Length > 2 ? "-compact" : "")}.png"));
                Thread.Sleep(4);
            }
            check(home.TestRelays.Count == 0, $"a page in the middle needs no layout on the way {where} {page}");
            check(worst <= 1 && most == 0, $"nothing swells while the window is only made wider {where} {page} {worst} {most}");
            SendMessageW(home.Handle, 0x0232, 0, 0);
            check(Until(() => home.TestArrived, 1500) && home.Bounds == rest, $"and it stands at once {where} {page}");
            File.AppendAllText(Path.Combine(folder, "window.txt"), $"{where} sideways {page}: step {steps.Average():0.0}, dearest {steps.Max():0.0}\n");
        }
        // One pull and one jump to the same size end in the same picture: nothing of an earlier size is left.
        home.Go(4, fromKeyboard: true); Until(() => false, 80);
        var wide = new Rectangle(rest.X, rest.Y, rest.Width + 220, rest.Height + 90);
        home.Bounds = wide; Until(() => !MotionClock.Active, 2000); using var jumped = Shot(home); home.Bounds = rest; Until(() => !MotionClock.Active, 2000);
        SendMessageW(home.Handle, 0x0231, 0, 0);
        for (int i = 1; i <= 11; i++) { home.Bounds = new(rest.X, rest.Y, rest.Width + 20 * i, rest.Height + 90 * i / 11); if (i % 4 == 0) Until(() => false, 200); }
        SendMessageW(home.Handle, 0x0232, 0, 0); Until(() => home.TestArrived && !MotionClock.Active, 3000);
        using (var pulled = Shot(home))
        {
            int differ = 0; for (int y = 0; y < pulled.Height; y += 2) for (int x = 0; x < pulled.Width; x += 2) if (Math.Abs(pulled.GetPixel(x, y).G - jumped.GetPixel(x, y).G) > 6) differ++;
            pulled.Save(Path.Combine(folder, "window-pulled.png"));
            check(pulled.Size == jumped.Size && differ == 0, $"a pulled window has no marks of its way {where} {differ}");
        }
        home.Bounds = rest; Until(() => !MotionClock.Active, 2000);
        Short(home, folder, where, check);
    }

    // The upper edge is pushed down until the page no longer fits above the dock, rests there and is pulled up again. The page may
    // disappear behind the dock, but its last line may never be drawn out into stripes.
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    static void Short(Home home, string folder, string where, Action<bool, string> check)
    {
        var rest = home.Bounds; home.Go(0, fromKeyboard: true); Until(() => home.TestArrived && !MotionClock.Active, 3000);
        int least = home.MinimumSize.Height, stripes = 0; var shots = new List<Bitmap>();
        SendMessageW(home.Handle, 0x0231, 0, 0);
        void To(int high, int wide = 0) { home.Bounds = new(rest.X, rest.Bottom - high, rest.Width + wide, high); Application.DoEvents(); }
        void See() { DwmFlush(); DwmFlush(); var shot = Shot(home); stripes = Math.Max(stripes, Drawn(shot, home.TestDock.Height)); shots.Add(shot); }
        for (int i = 1; i <= 12; i++) { To(rest.Height + (least - rest.Height) * i / 12); if (i % 3 == 0) See(); }
        Until(() => home.TestMorph is { Pulled: false }, 1500); Until(() => false, 90); See();
        Until(() => home.TestArrived, 1500); See();
        for (int i = 1; i <= 15; i++) { To(least + (rest.Height + 240 - least) * i / 15, i * 12); if (i % 3 == 0) See(); }
        SendMessageW(home.Handle, 0x0232, 0, 0); Until(() => false, 80); See(); Until(() => home.TestArrived, 2000); See();
        int w = shots.Max(b => b.Width) / 2 + 6, h = shots.Max(b => b.Height) / 2 + 6;
        using (var sheet = new Bitmap(w * 5, h * ((shots.Count + 4) / 5)))
        {
            using (var g = Graphics.FromImage(sheet)) { g.Clear(Color.SteelBlue); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; for (int i = 0; i < shots.Count; i++) g.DrawImage(shots[i], i % 5 * w, i / 5 * h, shots[i].Width / 2, shots[i].Height / 2); }
            sheet.Save(Path.Combine(folder, $"window-short{(where.Length > 2 ? "-compact" : "")}.png"));
        }
        foreach (var shot in shots) shot.Dispose();
        check(stripes < 6, $"a page cut by the dock is never drawn out into stripes {where}: {stripes} equal rows");
        home.Bounds = rest; Until(() => home.TestArrived && !MotionClock.Active, 2000);
    }
    // The most rows with letters on them that follow each other unchanged above the dock.
    static int Drawn(Bitmap shot, int dock)
    {
        int most = 0, run = 0; int[]? before = null;
        for (int y = 60; y < shot.Height - dock / 2; y++)
        {
            var row = new int[shot.Width / 2]; int light = 0;
            for (int x = 0; x < row.Length; x++) { row[x] = shot.GetPixel(shot.Width / 4 + x, y).G; if (row[x] > 110) light++; }
            run = light > 8 && before != null && row.Zip(before).All(p => Math.Abs(p.First - p.Second) < 3) ? run + 1 : 0;
            most = Math.Max(most, run); before = row;
        }
        return most;
    }

    // The height of the white mark in the menu, in the picture the player sees.
    static int Mark(Home home)
    {
        using var shot = Shot(home); int from = 9999, to = 0;
        for (int x = 0; x < shot.Width / 2; x++) for (int y = 4; y < 50; y++) { var p = shot.GetPixel(x, y); if (p.R > 200 && p.G > 200 && p.B > 200) { from = Math.Min(from, x); break; } }
        if (from == 9999) return 0;
        int top = 99, low = 0;
        for (int x = from; x < from + 24; x++) for (int y = 2; y < 58; y++) { var p = shot.GetPixel(x, y); if (p.R > 170 && p.G > 170 && p.B > 170) { top = Math.Min(top, y); low = Math.Max(low, y); } }
        return low - top;
    }

    static void Light(Home home, string where, Action<bool, string> check)
    {
        home.Go(7, fromKeyboard: true); Until(() => !MotionClock.Active, 3000);
        var menu = home.Controls.OfType<Sheet>().First(s => s.Top == 0);
        ActionButton Tab(int id) => menu.Controls.OfType<ActionButton>().First(b => b.Tag is int t && t == id);
        var build = Tab(7); var past = Tab(8);
        check(build.TestOpen == 1 && past.TestOpen == 0 && build.Font.Equals(past.Font), "only the light tells which page is open " + where);
        home.Go(8);
        var seen = new List<(float Old, float New)>();
        Until(() => { seen.Add((build.TestOpen, past.TestOpen)); return build.TestOpen == 0 && past.TestOpen == 1; }, 3000);
        var steps = seen.Distinct().ToArray();
        check(steps.Length > 8 && steps.All(s => Math.Abs(s.Old + s.New - 1) < .12f) && steps.Zip(steps.Skip(1)).All(p => p.Second.New >= p.First.New), $"the light passes from one name to the other without a dark moment {where} {steps.Length}");
        home.Go(7); Until(() => build.TestOpen > .4f, 1500); float turn = build.TestOpen; home.Go(8);
        check(Math.Abs(build.TestOpen - turn) < .15f, $"a second press takes the light from where it is {where}");
        Until(() => !MotionClock.Active, 3000);
    }

    // Pictures for a person: every accent, both faces, the smallest and a large window.
    static void Gallery(Home home, State state, string folder, bool small, Action<bool, string> check)
    {
        string look = small ? "compact-" : ""; var rest = home.Bounds;
        void Take(int page, string name) { home.Go(page, fromKeyboard: true); Until(() => false, 40); Until(() => !MotionClock.Active, 3000); check(home.TestDock.Visible == (page is 0 or 1 or 2 or 7), $"the dock does not stay over a page without one {name}"); Until(() => false, 60); using var shot = Shot(home); shot.Save(Path.Combine(folder, $"g-{look}{name}.png")); }
        if (small) { Take(0, "home"); Take(7, "build"); Take(4, "settings"); return; }
        foreach (string accent in new[] { "violet", "cyan", "gold" }) { home.SetAccent(accent); Take(7, "build-" + accent); Take(4, "settings-" + accent); }
        home.SetFace(Obsidian.Booked ? "sans" : "book"); Take(7, "build-face"); Take(4, "settings-face"); Take(8, "history-face"); home.SetFace("");
        Until(() => home.TestArrived, 2000); home.ClientSize = new(800, 520); check(home.ClientSize == new Size(800, 520), "the smallest window is allowed " + home.ClientSize + home.MinimumSize); Take(7, "build-small"); Take(4, "settings-small");
        home.ClientSize = new(1700, 1050); Take(7, "build-large"); Take(4, "settings-large"); Take(8, "history-large");
        home.Bounds = rest; home.TestDock.TestPointer(home.TestDock.TestMiddle(2), GearDock.FullHeight - 40); home.Go(7, fromKeyboard: true); Until(() => false, 300);
        home.TestDock.ForceMotion = true; home.TestDock.TestPointer(home.TestDock.TestMiddle(2), GearDock.FullHeight - 40); home.TestDock.TestAdvance(800);
        using (var dock = Shot(home)) dock.Save(Path.Combine(folder, "g-dock.png"));
        home.TestDock.TestLeave(); home.TestDock.TestAdvance(900); home.TestDock.ForceMotion = false;
        home.SetAccent("violet"); Until(() => home.TestArrived, 2000); using (var hue = Popup.Preview(home.TestApp, 96)) hue.Save(Path.Combine(folder, "g-panel-violet.png")); home.SetAccent("gold");
        using var panel = Popup.Preview(home.TestApp, 96); panel.Save(Path.Combine(folder, "g-panel.png"));
    }

    static void Search(Home home, Session app, string folder, string where, Action<bool, string> check)
    {
        home.Go(8, fromKeyboard: true); Until(() => false, 60);
        TextBox Box() => home.TestRail!.Controls.OfType<TextBox>().Single();
        int Rows() => home.TestBody.Controls.OfType<ActionButton>().Count(b => b.Text == Words.Inspect);
        check(Rows() == 3 && (Box() as CueBox)?.Cue == Words.SearchItems, "the history has a field for names " + where);
        home.SearchHistory(); Box().Text = "gale";
        check(Rows() == 1 && Box().Text == "gale" && home.ActiveControl == Box(), $"a part of a name is enough and the caret stays {where} {Rows()}");
        using (var shot = Shot(home)) shot.Save(Path.Combine(folder, $"window-search{(where.Length > 2 ? "-compact" : "")}.png"));
        Box().Text = "zzz"; check(Rows() == 0, "a name nobody has shows nothing " + where);
        Box().Text = "isik"; int plain = Rows(); Box().Text = "ışık"; check(Rows() == 1 && plain == 1, $"Turkish letters are found {where} {plain}");
        Box().Text = ""; check(Rows() == 3, "an empty field shows everything again " + where);
        Box().Text = "gale"; home.Go(7, fromKeyboard: true); home.Go(8, fromKeyboard: true); check(Rows() == 3 && Box().Text == "", "the next visit starts without a search " + where);
        check(!home.Controls.OfType<Sheet>().First(s => s.Top == 0).Controls.OfType<ActionButton>().Any(b => b.Symbol == "\uE721"), "the menu has no search button " + where);
    }
}
#endif
