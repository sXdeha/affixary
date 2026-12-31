namespace Lens;

// Time as an animation sees it. It starts with the first frame that is drawn, and a pause of the interface
// costs one short step instead of the rest of the movement.
internal struct FrameTime
{
    const double Longest = 24;
    double last;
    internal double Ms { get; private set; }
    internal void Reset() { Ms = 0; last = -1; }
    // The next movement follows this one without a frame in between that stands still.
    internal void Restart() => Ms = 0;
    internal double Step(double now)
    {
        if (last >= 0) Ms += Math.Clamp(now - last, 0, Longest);
        last = now;
        return Ms;
    }
}

// Exact solution for critical damping. Velocity is in units per millisecond.
// Each retarget uses the last displayed state, independent of the frame interval.
internal struct FluidSpring
{
    double x, v, start, goal, speed, frequency;
    public readonly double Value => x;
    public readonly double Velocity => v;
    public void Aim(double from, double target, double duration, bool continueMotion)
    {
        start = x = continueMotion ? x : from;
        speed = v = continueMotion ? v : 0;
        goal = target;
        frequency = 8.6 / Math.Max(1, duration);
    }
    public double At(double ms, bool finish = false)
    {
        if (finish) { v = 0; return x = goal; }
        ms = Math.Max(0, ms);
        double displacement = start - goal;
        double b = speed + frequency * displacement;
        double decay = Math.Exp(-frequency * ms);
        v = (speed - frequency * b * ms) * decay;
        return x = goal + (displacement + b * ms) * decay;
    }
    public static float Ease(float fraction)
    {
        if (fraction >= 1) return 1;
        float t = Math.Max(0, fraction) * 8.6f;
        return 1 - (1 + t) * MathF.Exp(-t);
    }
}
