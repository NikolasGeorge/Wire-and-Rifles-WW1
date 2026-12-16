using System;

// Shovel digging and trench wall rules, with no Unity dependency so the test
// project compiles this file directly. TerrainDigManager applies them to
// every heightmap sample a scoop touches; FortificationManager and
// FortificationBuilder use the trench wall rule.
//
// Heights can be in any one unit (TerrainDigManager passes normalised
// heightmap values), as long as every argument uses the same one.
public static class DigRules
{
    // Share of the scoop radius dug at full strength. The rest feathers out
    // to the rim, so a few scoops make a flat floor instead of a bowl.
    public const float FlatShare = 0.55f;

    // Strength of one scoop at a distance from its centre (0 = centre,
    // 1 = rim). Shovel scoops have a flat bottom; craters keep the bowl.
    public static float Falloff(float distance01, bool flatBottom)
    {
        if (distance01 >= 1f)
        {
            return 0f;
        }

        if (distance01 <= 0f)
        {
            return 1f;
        }

        float t = distance01;

        if (flatBottom)
        {
            if (t <= FlatShare)
            {
                return 1f;
            }

            t = (t - FlatShare) / (1f - FlatShare);
        }

        // Same curve as Mathf.SmoothStep(1, 0, t).
        return 1f - t * t * (3f - 2f * t);
    }

    // The lowest a sample may be dug to.
    //
    // Without a level floor (craters), each spot may go maxDepth below its
    // own original surface, so the bottom copies every bump of the ground.
    //
    // With a level floor (shovel scoops), the whole scoop digs to one height:
    // maxDepth below the lowest original ground the scoop covers
    // (scoopLowestOriginal). Digging next to an existing trench therefore
    // carries its floor on level. On a slope the uphill side may go up to
    // slopeAllowance deeper than maxDepth to stay level; past that it steps.
    public static float LowestHeight(float original, float scoopLowestOriginal, float maxDepth, float slopeAllowance, bool levelFloor)
    {
        float own = original - maxDepth;

        if (!levelFloor)
        {
            return own;
        }

        return Math.Max(scoopLowestOriginal - maxDepth, own - Math.Max(0f, slopeAllowance));
    }

    // A sample's height after one scoop. Digging lowers it by amount, never
    // past lowest and never raising ground an earlier scoop already took
    // deeper. Filling raises it back, never above the original surface.
    public static float AfterScoop(float current, float original, float lowest, float amount, bool fill)
    {
        amount = Math.Max(0f, amount);

        if (fill)
        {
            return Math.Max(current, Math.Min(original, current + amount));
        }

        if (current <= lowest)
        {
            return current;
        }

        return Math.Max(lowest, current - amount);
    }

    // Where a trench wall's base goes: the lowest anyone can ever dig the
    // ground under it, so digging only ever uncovers more of the wall and
    // never leaves it hanging. footprintLowest is the lowest original ground
    // under the wall; nearbyLowest the lowest within reach of a shovel scoop
    // that could touch it (a level-floor scoop digs to maxDepth below the
    // lowest ground it covers). On flat ground: maxDepth below the ground.
    public static float TrenchWallBase(float footprintLowest, float nearbyLowest, float maxDepth, float slopeAllowance)
    {
        return LowestHeight(footprintLowest, Math.Min(nearbyLowest, footprintLowest), maxDepth, slopeAllowance, true);
    }
}
