using System;

// Where a player stood over the last second or so, recorded by the server
// every network tick. Used to check hit reports against where the target was
// when the shooter saw it, rather than where it is now. A light stand-in for
// Fish-Net Pro's collider rollback (whose API is empty in the free version):
// it cannot re-run the shooter's raycast, but it can tell whether a reported
// impact was anywhere near the target during the shooter's latency.
//
// No Unity dependency, so the test project compiles this file directly.
public class PositionHistory
{
    private readonly double[] times;
    private readonly float[] xs;
    private readonly float[] ys;
    private readonly float[] zs;

    private int newest = -1;

    public PositionHistory(int capacity)
    {
        capacity = Math.Max(2, capacity);
        times = new double[capacity];
        xs = new float[capacity];
        ys = new float[capacity];
        zs = new float[capacity];
    }

    public int Count { get; private set; }

    public int Capacity => times.Length;

    // Samples must come in time order. A sample at (or before) the newest
    // one's time replaces it.
    public void Add(double time, float x, float y, float z)
    {
        if (Count > 0 && time <= times[newest])
        {
            Write(newest, times[newest], x, y, z);
            return;
        }

        newest = (newest + 1) % times.Length;
        Write(newest, time, x, y, z);
        Count = Math.Min(Count + 1, times.Length);
    }

    public void Clear()
    {
        Count = 0;
        newest = -1;
    }

    // The smallest distance from the point to the target's body at any
    // recorded position between fromTime and toTime, counting the position
    // it already had when the window opened. The body is a vertical segment
    // from bottom to top above the recorded (feet) position.
    // PositiveInfinity with nothing recorded.
    public float MinDistanceToBody(double fromTime, double toTime, float px, float py, float pz, float bottom, float top)
    {
        float best = float.PositiveInfinity;

        for (int age = 0; age < Count; age++)
        {
            int index = (newest - age + times.Length) % times.Length;
            double time = times[index];

            if (time > toTime)
            {
                continue;
            }

            float distance = DistanceToBodyAxis(xs[index], ys[index], zs[index], px, py, pz, bottom, top);
            best = Math.Min(best, distance);

            // Older samples only matter up to the one in force at fromTime.
            if (time <= fromTime)
            {
                break;
            }
        }

        return best;
    }

    // Distance from a point to the vertical segment [footY + bottom,
    // footY + top] standing on the given feet position.
    public static float DistanceToBodyAxis(float footX, float footY, float footZ, float px, float py, float pz,
        float bottom, float top)
    {
        float low = footY + Math.Min(bottom, top);
        float high = footY + Math.Max(bottom, top);
        float nearestY = Math.Max(low, Math.Min(high, py));

        float dx = px - footX;
        float dy = py - nearestY;
        float dz = pz - footZ;

        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // How far back to look for a shooter: their round trip (they see the
    // world about half a trip late, and their report takes the other half),
    // plus the interpolation delay of what they were looking at, plus slack.
    // An unknown ping (0 or less) uses the maximum, so a missing report never
    // turns a fair hit away.
    public static double LookBackSeconds(int pingMs, double interpolationSeconds, double slackSeconds, double maxSeconds)
    {
        if (pingMs <= 0)
        {
            return maxSeconds;
        }

        double seconds = pingMs / 1000.0 + Math.Max(0.0, interpolationSeconds) + Math.Max(0.0, slackSeconds);

        return Math.Min(maxSeconds, seconds);
    }

    // Enough samples to cover the given time at the given tick length.
    public static int CapacityFor(double seconds, double tickDelta)
    {
        if (tickDelta <= 0.0)
        {
            return 64;
        }

        return Math.Max(2, (int)Math.Ceiling(seconds / tickDelta) + 2);
    }

    private void Write(int index, double time, float x, float y, float z)
    {
        times[index] = time;
        xs[index] = x;
        ys[index] = y;
        zs[index] = z;
    }
}
