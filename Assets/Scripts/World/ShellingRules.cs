using System;

// The shelling before the middle opens (ShellBarrage), with no Unity
// dependency so the test project compiles this file directly. Every client
// works out the same shells from the round's seed; nothing is sent.
public struct ShellFall
{
    // Seconds after the first gun that it lands.
    public float Time;

    // Whose guns fired it.
    public bool Allied;

    // 0 = just in front of the firing side's own trench, 1 = just in front of
    // the enemy's.
    public float Along;

    // -1 to 1 across the front.
    public float Across;

    // 0 to 1: picks what kind of shell it is (ShellingRules.Pick).
    public float Kind;
}

public static class ShellingRules
{
    // Two curtains of fire, one from each side, that creep towards each other,
    // cross over the middle and stop in front of the far trench. In the order
    // they land.
    public static ShellFall[] Plan(int seed, int shellsPerSide, float seconds)
    {
        var random = new Random(seed);
        int count = Math.Max(0, shellsPerSide);
        var shells = new ShellFall[count * 2];

        for (int side = 0; side < 2; side++)
        {
            float across = Roll(random, -1f, 1f);

            for (int i = 0; i < count; i++)
            {
                float done = (i + Roll(random, 0.1f, 0.9f)) / count;

                // Well away from the last one, so it walks about the front
                // instead of digging one hole.
                across = Wrap(across + Roll(random, 0.45f, 1.35f));

                shells[side * count + i] = new ShellFall
                {
                    Time = done * seconds,
                    Allied = side == 0,
                    Along = Clamp01(done + Roll(random, -0.05f, 0.05f)),
                    Across = across,
                    Kind = Roll(random, 0f, 1f)
                };
            }
        }

        Array.Sort(shells, (a, b) => a.Time.CompareTo(b.Time));
        return shells;
    }

    // Which of the kinds a roll (0 to 1) lands on, each as likely as its weight.
    // -1 without any.
    public static int Pick(float roll, float[] weights)
    {
        float total = 0f;
        int last = -1;

        for (int i = 0; i < weights.Length; i++)
        {
            total += Math.Max(0f, weights[i]);
            if (weights[i] > 0f) last = i;
        }

        float at = roll * total;

        for (int i = 0; i < weights.Length; i++)
        {
            float weight = Math.Max(0f, weights[i]);
            if (weight > 0f && at < weight) return i;
            at -= weight;
        }

        return last;
    }

    // How hard a shell this far off is felt: 1 up close, 0 at reach.
    public static float Felt(float distance, float full, float reach)
    {
        if (distance <= full) return 1f;
        if (distance >= reach) return 0f;
        float t = 1f - (distance - full) / (reach - full);
        return t * t;
    }

    private static float Roll(Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static float Wrap(float value)
    {
        return value > 1f ? value - 2f : value;
    }

    private static float Clamp01(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }
}
