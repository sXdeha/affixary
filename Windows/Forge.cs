namespace Lens;

/// <summary>
/// The sounds of the Obsidian look: iron, coins, chains, stone and glass in a stone hall. Nothing is recorded or taken from the
/// game. Every sound is struck from the numbers below when it is needed for the first time, always the same way.
/// </summary>
internal static class Forge
{
    internal const int Page = 101, Slot = 102, On = 103, Off = 104, Glass = 105;
    /// <summary>The smoke is drawn in for this long before the blow falls.</summary>
    internal const int Lead = 70;
    /// <summary>Only a verdict that is revealed has smoke to draw in. A record answers the key at once.</summary>
    internal static int LeadOf(int id) => id is 5 or 13 or 14 or 20 or 21 or 23 or 24 or 25 or 27 or > 100 ? 0 : Lead;
    const int Rate = 48000;
    const double Hit = Lead / 1000d;

    /// <summary>A stereo sound with sixteen bits, ready to be played, or nothing for a sign without one.</summary>
    internal static byte[]? Wav(int id) => Make(id) is { } made ? Pack(made.L, made.R) : null;

    static (float[] L, float[] R)? Make(int id)
    {
        Smith s;
        switch (id)
        {
            // A buckle closes, the plate settles, and a bright fifth opens above it.
            case 1:
                s = new(id, 1.65); s.Draw(.55); s.Drum(Hit, 122, 50, .42); s.Plate(Hit - .024, 1040, .05, .13); s.Plate(Hit, 640, .15, .34); s.Click(Hit, .30);
                s.Bell(Hit, 293.66, 1.05, .30); s.Bell(Hit + .062, 440, .95, .21, .25); s.Bell(Hit + .128, 659.26, .85, .13, -.3); s.Pad(Hit, 146.83, .60, .14); s.Pad(Hit, 220, .55, .09); s.Embers(Hit + .10, .55, 9, .030);
                return s.Finish(.28, .125);
            // The same with more of everything.
            case 26:
                s = new(id, 1.9); s.Draw(.6); s.Drum(Hit, 126, 48, .46); s.Plate(Hit - .024, 1180, .05, .13); s.Plate(Hit, 660, .17, .34); s.Click(Hit, .32);
                s.Bell(Hit, 293.66, 1.2, .27); s.Bell(Hit + .055, 440, 1.1, .21, .3); s.Bell(Hit + .110, 587.33, 1.0, .16, -.3); s.Bell(Hit + .175, 880, .9, .10, .15); s.Pad(Hit, 146.83, .7, .15); s.Pad(Hit, 220, .6, .10); s.Embers(Hit + .12, .75, 14, .032);
                return s.Finish(.30, .130);
            // A dull blow on cracked stone. It does not ring.
            case 3:
                s = new(id, 1.35); s.Draw(.5); s.Drum(Hit, 100, 46, .44); s.Plate(Hit, 312, .085, .36); s.Plate(Hit, 545, .05, .22); s.Stone(Hit, .11, 1500, 260, .40); s.Shards(Hit + .004, .05, 5, 2300, 4300, .045, .035);
                s.Bell(Hit, 116.54, .46, .24); s.Bell(Hit, 164.81, .36, .13); s.Stone(Hit + .10, .16, 700, 180, .10);
                return s.Finish(.24, .120);
            case 12:
                s = new(id, 1.05); s.Draw(.4); s.Drum(Hit, 94, 48, .32); s.Plate(Hit, 350, .06, .27); s.Plate(Hit, 610, .035, .15); s.Stone(Hit, .08, 1200, 260, .30); s.Bell(Hit, 130.81, .34, .15);
                return s.Finish(.22, .100);
            // Coins fall into a purse.
            case 2:
                s = new(id, 1.15); s.Draw(.3); s.Wood(Hit, 128, .30); s.Stone(Hit, .06, 900, 240, .20); s.Coins(Hit, [(0, 3350, .15), (.046, 3920, .12), (.083, 3140, .11), (.139, 4260, .085), (.214, 3610, .06), (.31, 3480, .03)]); s.Bell(Hit, 220, .5, .10);
                return s.Finish(.20, .110);
            case 10:
                s = new(id, 1.4); s.Draw(.4); s.Drum(Hit, 112, 52, .28); s.Coins(Hit, [(0, 3480, .12), (.052, 4120, .10), (.118, 3760, .06)]); s.Plate(Hit, 700, .09, .16); s.Bell(Hit + .02, 293.66, .9, .22); s.Bell(Hit + .085, 440, .8, .17, .25); s.Embers(Hit + .12, .4, 5, .022);
                return s.Finish(.26, .115);
            // A hammer, and what flies off.
            case 6:
                s = new(id, 1.55); s.Draw(.45); s.Drum(Hit, 112, 46, .50); s.Click(Hit, .40); s.Bar(Hit, 1174.7, .62, .17); s.Plate(Hit, 540, .13, .32); s.Shards(Hit + .03, .62, 13, 1500, 4300, .15, .055); s.Stone(Hit, .05, 5200, 1400, .12);
                return s.Finish(.27, .120);
            // Glass gives way and turns into air.
            case 7:
                s = new(id, 1.6); s.Draw(.7); s.Drum(Hit, 92, 48, .24); s.Glass(Hit, 987.77, .62, .15, -.3, -.05); s.Glass(Hit + .03, 1318.5, .55, .12, .3, -.05); s.Glass(Hit + .07, 1760, .46, .08, 0, -.06); s.Air(Hit, .62, 900, 5200, .13); s.Shards(Hit + .02, .5, 9, 2600, 6200, .07, .022);
                return s.Finish(.32, .105);
            // The lid of a chest, then its lock.
            case 8:
                s = new(id, 1.05); s.Draw(.25); s.Wood(Hit, 92, .46); s.Wood(Hit + .012, 208, .22); s.Stone(Hit, .07, 760, 200, .24); s.Plate(Hit + .105, 1460, .045, .13); s.Click(Hit + .105, .10); s.Bell(Hit, 110, .5, .09);
                return s.Finish(.22, .105);
            case 9:
                s = new(id, .75); s.Draw(.25); s.Wood(Hit, 150, .28); s.Stone(Hit, .06, 950, 240, .26);
                return s.Finish(.20, .080);
            case 11:
                s = new(id, 1.25); s.Draw(.4); s.Drum(Hit, 112, 52, .28); s.Plate(Hit - .02, 1040, .04, .10); s.Plate(Hit, 700, .10, .26); s.Click(Hit, .2); s.Bell(Hit, 220, .8, .24); s.Bell(Hit + .07, 329.63, .7, .15, .2);
                return s.Finish(.25, .110);
            case 13:
                s = new(id, .95); s.Coins(Hit * .3, [(0, 3480, .14), (.085, 4300, .12)]); s.Bell(Hit * .3 + .085, 659.26, .5, .07);
                return s.Finish(.24, .090);
            // Gear that was recorded: short, because it is heard often.
            case 5:
                s = new(id, 1.15); s.Plate(.0, 1180, .035, .13, -.2); s.Click(0, .10); s.Drum(.085, 118, 56, .26); s.Plate(.085, 820, .085, .24); s.Click(.085, .20); s.Bell(.087, 440, .60, .15); s.Bell(.145, 659.26, .52, .085, .2);
                return s.Finish(.25, .100);
            // One piece comes off, the other takes its place.
            case 24:
                s = new(id, 1.35); s.Plate(.0, 1180, .05, .15, -.35); s.Stone(.004, .07, 2600, 800, .08); s.Drum(.115, 118, 52, .36); s.Plate(.115, 640, .12, .32, .1); s.Click(.115, .26); s.Bell(.118, 293.66, .85, .22); s.Bell(.178, 440, .75, .15, .25); s.Embers(.24, .35, 5, .024);
                return s.Finish(.26, .110);
            // A gem slides into its socket and lights up.
            case 27:
                s = new(id, 1.8); s.Plate(.004, 1560, .03, .09, -.25); s.Drum(.075, 128, 60, .24); s.Plate(.075, 760, .06, .18); s.Click(.075, .20);
                s.Glass(.080, 587.33, .60, .13, -.2); s.Glass(.150, 880, .58, .11, .2); s.Glass(.225, 1174.7, .55, .08, -.1); s.Glass(.30, 1760, .5, .05, .1); s.Pad(.08, 220, .55, .08); s.Embers(.20, .4, 6, .022);
                return s.Finish(.32, .100);
            // Already worn: two fingers on the buckle.
            case 14:
                s = new(id, .70); s.Plate(.004, 610, .045, .22, -.15); s.Plate(.092, 720, .045, .17, .15); s.Wood(.004, 170, .14);
                return s.Finish(.20, .080);
            // Locked. A chain and a bell without an answer.
            case 15:
                s = new(id, 1.25); s.Draw(.3); s.Chain(Hit, 4, .055, .11); s.Drum(Hit, 96, 50, .22); s.Bell(Hit, 146.83, .75, .21); s.Bell(Hit + .01, 155.56, .60, .09);
                return s.Finish(.25, .100);
            case 17:
                s = new(id, 1.25); s.Draw(.3); s.Chain(Hit, 4, .050, .12); s.Drum(Hit, 98, 50, .22); s.Bell(Hit + .05, 174.61, .70, .20); s.Bell(Hit + .12, 146.83, .70, .13);
                return s.Finish(.25, .105);
            case 18:
                s = new(id, 1.2); s.Draw(.25); s.Coins(Hit, [(0, 3300, .11)]); s.Chain(Hit + .06, 3, .055, .10); s.Drum(Hit, 96, 50, .18); s.Bell(Hit + .03, 174.61, .65, .17);
                return s.Finish(.25, .100);
            // The lock of the chest snaps shut before the coins are gone.
            case 19:
                s = new(id, 1.15); s.Draw(.3); s.Coins(Hit - .02, [(0, 3700, .07)]); s.Drum(Hit + .05, 104, 48, .40); s.Plate(Hit + .05, 430, .09, .32); s.Plate(Hit + .072, 1500, .03, .10); s.Bell(Hit + .05, 293.66, .60, .14);
                return s.Finish(.23, .110);
            // Something unknown in the glass.
            case 16:
                s = new(id, 1.6); s.Draw(.8); s.Glass(Hit, 587.33, .75, .15, -.3); s.Glass(Hit + .075, 698.46, .70, .12, .3); s.Glass(Hit + .150, 932.33, .65, .10, -.15); s.Glass(Hit + .235, 1318.5, .60, .07, .2); s.Pad(Hit, 146.83, .5, .10); s.Air(Hit, .5, 700, 2400, .06);
                return s.Finish(.36, .095);
            case 20:
                s = new(id, 1.35); s.Drum(.01, 96, 52, .28); s.Drum(.185, 90, 50, .20); s.Bell(.012, 146.83, .80, .20); s.Bell(.19, 220, .70, .14, .2); s.Plate(.012, 392, .05, .12);
                return s.Finish(.26, .105);
            case 21:
                s = new(id, 1.0); foreach (double t in (double[])[.004, .150]) { s.Growl(t, 98, .10, .22); s.Plate(t, 262, .05, .22); s.Stone(t, .05, 1100, 260, .18); }
                return s.Finish(.20, .105);
            case 23:
                s = new(id, 1.2); s.Drum(.006, 92, 46, .24); s.Bell(.008, 174.61, .55, .22); s.Bell(.140, 146.83, .80, .22); s.Plate(.008, 420, .05, .12);
                return s.Finish(.25, .100);
            case 25:
                s = new(id, .95); s.Glass(.006, 587.33, .42, .15, -.2); s.Glass(.088, 880, .40, .11, .2);
                return s.Finish(.26, .075);

            // What the hand does in the window. Far quieter than a verdict, and never over one.
            case Page:
                s = new(id, .42); s.Air(.0, .15, 420, 1100, .20); s.Wood(.012, 138, .12);
                return s.Finish(.10, .017);
            case Slot:
                s = new(id, .40); s.Plate(.001, 1900, .022, .16); s.Click(.001, .10); s.Wood(.001, 240, .06);
                return s.Finish(.14, .021);
            case On:
                s = new(id, .46); s.Plate(.001, 1240, .022, .12, -.1); s.Plate(.052, 1720, .030, .15, .1); s.Click(.052, .10);
                return s.Finish(.15, .024);
            case Off:
                s = new(id, .46); s.Plate(.001, 1620, .020, .12, .1); s.Plate(.052, 1080, .028, .15, -.1); s.Wood(.052, 180, .08);
                return s.Finish(.15, .022);
            // A fingertip on the orb.
            case Glass:
                s = new(id, 1.5); s.Glass(.001, 587.33, .80, .13, -.2); s.Glass(.004, 880, .66, .07, .25); s.Glass(.010, 1318.5, .5, .035); s.Pad(.0, 146.83, .5, .08); s.Air(.0, .30, 500, 1500, .03);
                return s.Finish(.38, .042);
            default: return null;
        }
    }

    static byte[] Pack(float[] l, float[] r)
    {
        int n = l.Length; var data = new byte[44 + n * 4];
        void Text(int at, string t) { for (int i = 0; i < 4; i++) data[at + i] = (byte)t[i]; }
        void Four(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        void Two(int at, short v) => BitConverter.TryWriteBytes(data.AsSpan(at, 2), v);
        Text(0, "RIFF"); Four(4, data.Length - 8); Text(8, "WAVE"); Text(12, "fmt "); Four(16, 16); Two(20, 1); Two(22, 2); Four(24, Rate); Four(28, Rate * 4); Two(32, 4); Two(34, 16); Text(36, "data"); Four(40, n * 4);
        for (int i = 0; i < n; i++) { Two(44 + i * 4, (short)Math.Clamp(MathF.Round(l[i] * 32767), -32767, 32767)); Two(46 + i * 4, (short)Math.Clamp(MathF.Round(r[i] * 32767), -32767, 32767)); }
        return data;
    }

    /// <summary>One piece of work: everything that sounds is added to it, the hall comes last.</summary>
    sealed class Smith(int seed, double seconds)
    {
        readonly float[] left = new float[(int)(seconds * Rate)], right = new float[(int)(seconds * Rate)];
        readonly Random dice = new(seed * 7919 + 17);
        double Dice(double a, double b) => a + (b - a) * dice.NextDouble();

        // One vibration of a struck body. A small difference between the ears makes it wide.
        void Mode(double at, double f, double decay, double gain, double pan, double attack = .0006, double glide = 0)
        {
            if (f is < 20 or > 17000 || gain < .0002) return;
            int from = Math.Max(0, (int)(at * Rate)), long_ = Math.Min(left.Length - from, (int)(decay * 6.9 * Rate));
            double lg = gain * Math.Sqrt((1 - pan) / 2) * 1.414, rg = gain * Math.Sqrt((1 + pan) / 2) * 1.414, off = Dice(.0006, .0018), start = Dice(0, .6);
            double a = start, b = start + Dice(-.4, .4), da = Math.Tau * f * (1 - off) / Rate, db = Math.Tau * f * (1 + off) / Rate, fall = Math.Exp(-1 / (decay * Rate)), level = 1, bend = glide == 0 ? 1 : Math.Exp(Math.Log(1 + glide) / (decay * 3 * Rate)), rise = Math.Max(1, attack * Rate);
            for (int i = 0; i < long_; i++)
            {
                double k = level * Math.Min(1, i / rise);
                left[from + i] += (float)(Math.Sin(a) * k * lg); right[from + i] += (float)(Math.Sin(b) * k * rg);
                a += da; b += db; level *= fall; if (bend != 1) { da *= bend; db *= bend; }
            }
        }
        void Body(double at, double f, double decay, double gain, double pan, (double Ratio, double Gain, double Decay)[] modes, double loose = 0, double glide = 0)
        { foreach (var m in modes) Mode(at, f * m.Ratio * (1 + Dice(-loose, loose)), decay * m.Decay, gain * m.Gain, Math.Clamp(pan + Dice(-.25, .25), -1, 1), .0006, glide); }

        internal void Bell(double at, double f, double decay, double gain, double pan = 0) =>
            Body(at, f, decay * .42, gain, pan, [(.5, .30, 1.35), (1, 1, 1), (1.189, .34, .72), (1.506, .26, .62), (2.003, .46, .58), (2.52, .16, .40), (3.01, .17, .32), (4.17, .09, .20), (5.43, .05, .14)], .0015);
        internal void Plate(double at, double f, double decay, double gain, double pan = 0) =>
            Body(at, f, decay, gain, pan, [(1, 1, 1), (1.47, .72, .86), (2.09, .60, .70), (2.71, .46, .60), (3.43, .33, .50), (4.61, .24, .40), (6.2, .14, .30), (8.3, .07, .22)], .02);
        internal void Bar(double at, double f, double decay, double gain, double pan = 0) => Body(at, f, decay * .4, gain, pan, [(1, 1, 1), (2.756, .52, .55), (5.404, .24, .30), (8.933, .08, .18)], .004);
        internal void Glass(double at, double f, double decay, double gain, double pan = 0, double glide = 0) => Body(at, f, decay * .42, gain, pan, [(1, 1, 1), (2.32, .30, .62), (4.25, .12, .36), (6.63, .05, .22)], .003, glide);
        internal void Wood(double at, double f, double gain) => Body(at, f, .034, gain, 0, [(1, 1, 1), (2.57, .45, .6), (4.2, .22, .42)], .01);
        internal void Pad(double at, double f, double decay, double gain) { Mode(at, f, decay * .5, gain, -.3, .055); Mode(at, f * 1.0035, decay * .5, gain * .8, .3, .070); Mode(at, f * 2, decay * .34, gain * .22, 0, .05); }
        internal void Coins(double at, (double After, double F, double Gain)[] coins)
        { foreach (var c in coins) Body(at + c.After, c.F, .060, c.Gain, Dice(-.4, .4), [(1, 1, 1), (1.313, .55, .8), (1.71, .62, .74), (2.31, .40, .52), (3.04, .22, .36)], .006); }
        internal void Chain(double at, int links, double step, double gain)
        { for (int i = 0; i < links; i++) Body(at + i * step + Dice(0, .012), Dice(1250, 2300), .020, gain * (1 - i * .16), Dice(-.45, .45), [(1, 1, 1), (1.62, .7, .8), (2.37, .5, .6), (3.9, .25, .4)], .03); }
        internal void Shards(double at, double over, int count, double low, double high, double gain, double last)
        {
            for (int i = 0; i < count; i++)
            {
                double p = (i + dice.NextDouble()) / count, f = high - (high - low) * p * Dice(.6, 1);
                Body(at + over * p * p, f, .022 + .03 * dice.NextDouble(), gain + (last - gain) * Math.Sqrt(p), Dice(-.8, .8), [(1, 1, 1), (1.53, .5, .7), (2.41, .3, .5)], .02);
            }
        }
        internal void Embers(double at, double over, int count, double gain)
        { for (int i = 0; i < count; i++) { double p = (i + dice.NextDouble()) / count; Mode(at + over * p, Dice(2500, 5600), .050 + .05 * dice.NextDouble(), gain * (1 - .6 * p), Dice(-.8, .8), .004); } }

        internal void Drum(double at, double f, double low, double gain)
        {
            int from = (int)(at * Rate); double phase = 0;
            for (int i = 0; from + i < left.Length && i < Rate * .8; i++)
            {
                double t = i / (double)Rate, now = low + (f - low) * Math.Exp(-t / .030), k = Math.Exp(-t / .115) * Math.Min(1, t / .0016);
                phase += Math.Tau * now / Rate;
                float v = (float)(Math.Tanh(Math.Sin(phase) * 1.5) * k * gain);
                left[from + i] += v; right[from + i] += v;
            }
        }
        internal void Growl(double at, double f, double decay, double gain)
        {
            int from = (int)(at * Rate); double a = 0, b = 0, c = 0, la = 0;
            for (int i = 0; from + i < left.Length && i < decay * 7 * Rate; i++)
            {
                double t = i / (double)Rate, k = Math.Exp(-t / decay) * Math.Min(1, t / .004) * gain;
                a = (a + f / Rate) % 1; b = (b + f * 1.0595 / Rate) % 1; c = (c + f * .5 / Rate) % 1;
                double raw = (a + b + c) * 2 / 3 - 1; la += (raw - la) * .075;
                left[from + i] += (float)(la * k * 1.6); right[from + i] += (float)(la * k * 1.6);
            }
        }
        // Noise through a narrow door that moves from one pitch to another.
        void Rush(double at, double over, double f0, double f1, double width, double gain, Func<double, double> shape)
        {
            int from = Math.Max(0, (int)(at * Rate)), n = (int)(over * Rate);
            double l1 = 0, b1 = 0, l2 = 0, b2 = 0;
            for (int i = 0; i < n && from + i < left.Length; i++)
            {
                double p = i / (double)n, f = 2 * Math.Sin(Math.PI * Math.Min(9000, f0 * Math.Pow(f1 / f0, p)) / Rate), k = gain * shape(p);
                double x = dice.NextDouble() * 2 - 1, y = x * .5 + (dice.NextDouble() * 2 - 1) * .5;
                l1 += f * b1; b1 += f * (x - l1 - width * b1); l2 += f * b2; b2 += f * (y - l2 - width * b2);
                left[from + i] += (float)(b1 * width * k); right[from + i] += (float)(b2 * width * k);
            }
        }
        internal void Click(double at, double gain) => Rush(at, .010, 5200, 2600, .9, gain, p => (1 - p) * (1 - p) * Math.Min(1, p * 30));
        internal void Stone(double at, double over, double f0, double f1, double gain) => Rush(at, over * 2.4, f0, f1, 1.1, gain, p => Math.Exp(-p * 6.5) * Math.Min(1, p * 90) * (1 - p) * (.7 + .3 * Math.Sin(p * 61) * Math.Sin(p * 37)));
        internal void Air(double at, double over, double f0, double f1, double gain) => Rush(at, over, f0, f1, .55, gain, p => Math.Pow(Math.Sin(Math.PI * Math.Pow(p, .55)), 2));
        /// <summary>The smoke is drawn in before the blow and breathes out after it.</summary>
        internal void Draw(double gain)
        {
            Rush(0, Hit, 260, 1500, .6, gain * .20, p => p * p * p);
            Rush(Hit, .46, 1500, 300, .7, gain * .13, p => Math.Exp(-p * 4) * (1 - p));
        }

        internal (float[], float[]) Finish(double hall, double loud)
        {
            Hall((float)hall);
            int n = left.Length;
            // No rumble below what small speakers can play, a soft end, and the same loudness for every sound of its kind.
            foreach (var side in new[] { left, right })
            {
                float low = 0, seen = 0;
                for (int i = 0; i < n; i++) { float x = side[i]; low += (x - low) * .0045f; seen = x - low; float end = Math.Min(1, (n - i) / (.34f * Rate)); side[i] = seen * end * end * (3 - 2 * end); }
            }
            double worst = 0, sum = 0, a = 0, b = 0, peak = 0; const int window = 2400;
            var held = new double[window];
            for (int i = 0; i < n; i++)
            {
                // Low notes sound quieter than they measure.
                a += (left[i] - a) * .022; b += (right[i] - b) * .022;
                double x = left[i] - a, y = right[i] - b, e = (x * x + y * y) / 2;
                sum += e - held[i % window]; held[i % window] = e; worst = Math.Max(worst, sum); peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }
            double k = Math.Min(loud / Math.Max(1e-6, Math.Sqrt(worst / window)), 1.35 / Math.Max(1e-6, peak));
            for (int i = 0; i < n; i++) { left[i] = Soft(left[i] * k); right[i] = Soft(right[i] * k); }
            return (left, right);
        }
        // Loud peaks are rounded instead of being cut.
        static float Soft(double x) => (float)(Math.Abs(x) < .45 ? x : Math.Sign(x) * (.45 + .40 * Math.Tanh((Math.Abs(x) - .45) / .40)));

        static readonly int[] combs = [1694, 1760, 1623, 1548, 1390, 1476], walls = [605, 480, 371];
        // A hall of stone: the first echoes come late, the bright ones die first.
        void Hall(float wet)
        {
            int n = left.Length; const int before = 620;
            foreach (int side in (int[])[0, 1])
            {
                var into = side == 0 ? left : right; var other = side == 0 ? right : left;
                // The drum stays dry. Its echo would only be mud.
                var send = new float[n]; float deep = 0, deeper = 0;
                for (int i = before; i < n; i++) { float x = into[i - before] * .75f + other[i - before] * .25f; deep += (x - deep) * .030f; x -= deep; deeper += (x - deeper) * .030f; send[i] = x - deeper; }
                var sum = new float[n];
                foreach (int size in combs)
                {
                    var line = new float[size + side * 25]; int at = 0; float dull = 0;
                    for (int i = 0; i < n; i++) { float y = line[at]; dull += (y - dull) * .42f; line[at] = send[i] + dull * .865f; sum[i] += y; if (++at == line.Length) at = 0; }
                }
                foreach (int size in walls)
                {
                    var line = new float[size + side * 25]; int at = 0;
                    for (int i = 0; i < n; i++) { float y = line[at], x = sum[i]; line[at] = x + y * .5f; sum[i] = y - x * .5f; if (++at == line.Length) at = 0; }
                }
                if (side == 0) firstHall = sum; else for (int i = 0; i < n; i++) { left[i] += firstHall![i] * wet * .22f; right[i] += sum[i] * wet * .22f; }
            }
            firstHall = null;
        }
        float[]? firstHall;
    }
}
