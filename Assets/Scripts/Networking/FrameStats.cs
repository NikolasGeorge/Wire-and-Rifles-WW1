using System;

// Frame-time statistics for ServerStats, with no Unity dependency so the test
// project compiles this file directly. Samples go into 0.5 ms buckets (up to
// 250 ms), so the 95th percentile needs no sorting and no per-frame memory.
public class FrameStats
{
    private const float BucketMs = 0.5f;
    private const int BucketCount = 500;

    private readonly int[] buckets = new int[BucketCount];

    public int Count { get; private set; }
    public double TotalMs { get; private set; }
    public float MaxMs { get; private set; }

    // Frames that took longer than SlowFrameMs.
    public int SlowFrames { get; private set; }
    public float SlowFrameMs { get; }

    public FrameStats(float slowFrameMs = 50f)
    {
        SlowFrameMs = slowFrameMs;
    }

    public float AverageMs => Count == 0 ? 0f : (float)(TotalMs / Count);

    public void Add(float frameMs)
    {
        if (float.IsNaN(frameMs) || frameMs < 0f)
        {
            return;
        }

        Count++;
        TotalMs += frameMs;
        MaxMs = Math.Max(MaxMs, frameMs);

        if (frameMs > SlowFrameMs)
        {
            SlowFrames++;
        }

        int bucket = (int)(frameMs / BucketMs);
        buckets[Math.Min(bucket, BucketCount - 1)]++;
    }

    // The frame time that the given fraction of frames stayed under, to the
    // nearest bucket (upper edge). 0 with no samples.
    public float Percentile(float fraction)
    {
        if (Count == 0)
        {
            return 0f;
        }

        int needed = Math.Max(1, (int)Math.Ceiling(Count * Math.Min(1f, Math.Max(0f, fraction))));
        int seen = 0;

        for (int i = 0; i < BucketCount; i++)
        {
            seen += buckets[i];

            if (seen >= needed)
            {
                return Math.Min((i + 1) * BucketMs, Math.Max(MaxMs, BucketMs));
            }
        }

        return MaxMs;
    }

    public void Reset()
    {
        Array.Clear(buckets, 0, buckets.Length);
        Count = 0;
        TotalMs = 0;
        MaxMs = 0f;
        SlowFrames = 0;
    }

    // One log line, e.g.
    // "32 players | frame avg 6.1 ms, p95 9.5, max 23.4, 2 over 50 ms | 30.0 ticks/s (target 30) | 812 MB"
    public string Describe(int players, float seconds, int ticks, int tickRate, long memoryBytes)
    {
        float ticksPerSecond = seconds > 0f ? ticks / seconds : 0f;

        return players + (players == 1 ? " player" : " players")
            + " | frame avg " + AverageMs.ToString("0.0") + " ms, p95 " + Percentile(0.95f).ToString("0.0")
            + ", max " + MaxMs.ToString("0.0") + ", " + SlowFrames + " over " + SlowFrameMs.ToString("0") + " ms"
            + " | " + ticksPerSecond.ToString("0.0") + " ticks/s (target " + tickRate + ")"
            + " | " + (memoryBytes / (1024 * 1024)) + " MB";
    }

    // "out 120.5 KB/s (10.0 per player), in 15.2 KB/s" for the bytes the
    // server sent and received over a window of the given length.
    public static string DescribeTraffic(long bytesOut, long bytesIn, float seconds, int players)
    {
        float outRate = seconds > 0f ? bytesOut / 1024f / seconds : 0f;
        float inRate = seconds > 0f ? bytesIn / 1024f / seconds : 0f;

        return "out " + outRate.ToString("0.0") + " KB/s"
            + (players > 0 ? " (" + (outRate / players).ToString("0.0") + " per player)" : "")
            + ", in " + inRate.ToString("0.0") + " KB/s";
    }
}
