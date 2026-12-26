using System;

// The wind that carries the trench mortar's bombs aside (the user: so that nobody can make a mortar
// calculator). The server has it, it changes every minute or two without a word, and no number of it
// is ever shown: the flags over the objectives and the mortar's own smoke tell which way and about how
// hard, the bombs themselves the rest. Pure, unit-tested. x and z as in the world, 1 = the strongest.
public static class WindRules
{
    // The smoke over the ruins drifts this way, from +x towards +z: it always blows more or less so.
    public const float Prevails = 17f;
    public const float Swings = 75f; // degrees to either side of that
    public const float Weakest = 0.15f;

    public const float HoldsLeast = 60f, HoldsMost = 120f; // seconds till the next change
    public const float ShiftSeconds = 15f;                 // it takes to come round

    // The longer in the air, the further: about 12 metres to the bridge in the strongest, 7 at full range.
    public const float Pull = 0.35f;

    // Metres a wind of strength 1 has carried a bomb after so many seconds.
    public static float Drift(float seconds) => 0.5f * Pull * seconds * seconds;

    // One of them; a, b: two dice, 0 to 1.
    public static void Blow(float a, float b, out float x, out float z)
    {
        double angle = (Prevails + Swings * (2f * a - 1f)) * Math.PI / 180.0;
        float hard = Weakest + (1f - Weakest) * b;
        x = (float)Math.Cos(angle) * hard;
        z = (float)Math.Sin(angle) * hard;
    }

    // No two bombs meet quite the same: a little more or less of it, a little aside.
    public static void Gust(ref float x, ref float z, float a, float b)
    {
        float hard = 1f + 0.12f * (2f * a - 1f);
        double aside = 6.0 * (2f * b - 1f) * Math.PI / 180.0;
        float was = x;
        x = (float)(was * Math.Cos(aside) - z * Math.Sin(aside)) * hard;
        z = (float)(was * Math.Sin(aside) + z * Math.Cos(aside)) * hard;
    }
}
