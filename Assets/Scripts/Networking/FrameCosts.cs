using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// How long the things take that happen all at once: a soldier's body built, a crater dug, a
// photograph. Counted only while ServerStats runs (-server, -stats), told with its line.
//     using (FrameCosts.Of("soldier")) { ... }
public static class FrameCosts
{
    public static bool On;

    private static readonly Dictionary<string, (int times, double sum, double most)> all = new Dictionary<string, (int, double, double)>();

    public readonly struct Taken : IDisposable
    {
        private readonly string what;
        private readonly long from;

        public Taken(string what)
        {
            this.what = what;
            from = On ? Stopwatch.GetTimestamp() : 0L;
        }

        public void Dispose()
        {
            if (!On || from == 0L) return;
            double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            all.TryGetValue(what, out (int times, double sum, double most) had);
            all[what] = (had.times + 1, had.sum + ms, Math.Max(had.most, ms));
        }
    }

    public static Taken Of(string what) => new Taken(what);

    // "soldier 7x 18.2 ms (most 41.0)", dearest first; starts afresh.
    public static string Take()
    {
        string line = string.Join(", ", all.OrderByDescending(a => a.Value.sum).Select(a => a.Key + " " + a.Value.times + "x " + (a.Value.sum / a.Value.times).ToString("0.0#") + " ms (most " + a.Value.most.ToString("0.0") + ")"));
        all.Clear();
        return line;
    }
}
