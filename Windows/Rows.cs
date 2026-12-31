namespace Lens;

/// <summary>
/// Shares the rows of a picture between a few processors. The window works along and never sleeps while it waits for the
/// others: in a sleeping window Windows may start another painting in the middle of this one.
/// </summary>
internal static class Rows
{
    sealed class Job(Action<int, int> work, int from, int to, int band) : IThreadPoolWorkItem
    {
        int next = from, busy;
        Exception? failed;
        public void Execute()
        {
            Interlocked.Increment(ref busy);
            try { for (int at; (at = Interlocked.Add(ref next, band) - band) < to;) work(at, Math.Min(to, at + band)); }
            catch (Exception e) { failed = e; Volatile.Write(ref next, to); }
            finally { Interlocked.Decrement(ref busy); }
        }
        internal void Finish()
        {
            Execute();
            // Whoever comes late finds nothing left to do. Only a band that has been taken is waited for.
            for (var spin = new SpinWait(); Volatile.Read(ref busy) != 0;) spin.SpinOnce(-1);
            if (failed != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failed);
        }
    }
    // Copying and mixing waits for the memory, more hands do not make it faster. Work that is only calculated goes on getting faster.
    static readonly int few = Math.Clamp(Environment.ProcessorCount - 1, 0, 3), many = Math.Clamp(Environment.ProcessorCount * 2 / 3 - 1, few, 9);
    #if VERIFY_UI
    internal static bool Alone;
    #endif
    /// <summary>Calls the work with one band of rows after the other, from the first row up to the one before the last. Small pictures are not worth the way.</summary>
    internal static void Share(int from, int to, int wide, Action<int, int> work, bool heavy = false)
    {
        if (to <= from) return;
        int helpers = heavy ? many : few;
        bool alone = helpers == 0 || (long)(to - from) * wide < 60000;
        #if VERIFY_UI
        alone |= Alone;
        #endif
        if (alone) { work(from, to); return; }
        var job = new Job(work, from, to, Math.Max(heavy ? 4 : 8, (to - from + 23) / (heavy ? 48 : 24)));
        for (int i = 0; i < helpers; i++) ThreadPool.UnsafeQueueUserWorkItem(job, preferLocal: false);
        job.Finish();
    }
}
