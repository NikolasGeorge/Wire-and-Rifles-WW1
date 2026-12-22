using System;

// Rules for the battlefield ambience (FrontAmbience), with no Unity
// dependency so the test project compiles this file directly.
public static class AmbienceRules
{
    // The playable map (MapBuilder): x -55..145 round x 45, z -254..254;
    // front trenches at z +/-144, spawn trenches at +/-238.
    public const float MapCentreX = 45f;
    public const float PlayHalfWidth = 100f;
    public const float PlayHalfLength = 254f;
    public const float FrontLineZ = 144f;
    public const float SpawnLineZ = 238f;

    // Strength of a distant gun's glow: full up to the reference distance,
    // then falling with distance, never under the floor (the far front
    // still lights the sky).
    public static float DistantStrength(float distance, float reference, float floor)
    {
        if (distance <= reference)
        {
            return 1f;
        }

        return Math.Max(floor, reference / distance);
    }

    // Where a distant gun or shell burst is, from a pick and two rolls (each
    // 0..1): mostly along the front line past the east or west end of the
    // map, otherwise a battery behind either line. Never in the play area.
    public static (float x, float z, bool front) HorizonPoint(float pick, float rollA, float rollB)
    {
        float side = rollA < 0.5f ? -1f : 1f;
        float far = Frac(rollA * 2f);

        if (pick < 0.6f)
        {
            float along = 175f + far * 110f;
            return (MapCentreX + side * along, (rollB - 0.5f) * 2f * FrontLineZ, true);
        }

        return (MapCentreX + (rollB - 0.5f) * 360f, side * (SpawnLineZ + 72f + far * 90f), false);
    }

    public static bool InsidePlayArea(float x, float z)
    {
        return Math.Abs(x - MapCentreX) <= PlayHalfWidth && Math.Abs(z) <= PlayHalfLength;
    }

    private static float Frac(float value)
    {
        return value - (float)Math.Floor(value);
    }
}
