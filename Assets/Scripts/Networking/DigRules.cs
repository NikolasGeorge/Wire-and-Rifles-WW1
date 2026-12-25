using System;

// Shovel digging and trench wall rules, with no Unity dependency so the test
// project compiles this file directly. TerrainDigManager applies them to
// every heightmap sample a scoop touches; FortificationManager and
// FortificationBuilder use the trench wall rule.
//
// Heights can be in any one unit (TerrainDigManager passes normalised
// heightmap values), as long as every argument uses the same one.
// What is in item slot 3. Everyone has the shovel; the engineer may take a
// pickaxe instead, the officer his sword (LoadoutData). Sent between client and server by value.
public enum DigTool : byte
{
    Shovel = 0,
    Pickaxe = 1,
    Club = 2, // the Trench Raider's (EliteRules): to hit with, not to dig
    Sword = 3 // digs like the shovel (the user's wish)
}

public static class DigRules
{
    // How much of TerrainDigManager.depthPerScoop one scoop moves. The
    // pickaxe breaks ground twice as fast as the shovel but puts it back at a
    // quarter of the shovel's speed. A class's own dig speed (engineer 2x) comes on top,
    // as a deeper scoop: the second between scoops is the same for everyone.
    public const float ShovelDig = 1f;
    public const float ShovelFill = 2f;
    public const float PickaxeDig = 2f;
    public const float PickaxeFill = 0.5f;

    // What a blow of the officer's sword takes off a man (the shovel: 70).
    public const float SwordDamage = 100f;

    public static float ScoopStrength(DigTool tool, bool fill)
    {
        if (tool == DigTool.Pickaxe)
        {
            return fill ? PickaxeFill : PickaxeDig;
        }

        return fill ? ShovelFill : ShovelDig;
    }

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

    // How deep the ground may be dug, metres: this much below ground nobody has
    // touched, and a trench the map already has down to this much below the
    // country round it. A hole a man can stand in unseen, and a trench whose
    // timber wall (2.2 m) comes out level with the ground.
    public const float OpenDepth = 1.4f;
    public const float TrenchDepth = 2f;

    // A shell or grenade takes no more than this.
    public const float CraterDepth = 1f;

    // And it never bares a trench wall: the earth stays lying against the boards
    // in a slope, this far under the old surface at the wall and down from there.
    public const float BankUnder = 0.2f;
    public const float BankSlope = 0.55f;       // metres down for each metre away
    public const float BankReach = (CraterDepth - BankUnder) / BankSlope;

    // Past the end of a wall it falls away this much quicker: the trench may turn there.
    public const float BankPastEnd = 1.5f;

    // All dirt can be walked up (the user's wish; a man takes 45 degrees): the sides
    // of what is dug, blown out or filled in are never steeper than this, 36 degrees (a corner between three spots comes to 45).
    // Metres up for each metre away.
    public const float WalkSlope = 0.72f;

    // A scoop by hand is this much wider than TerrainDigManager.digRadius, or there
    // would be no floor left between two such sides.
    public const float HandWider = 1.3f;

    // How low a scoop or a blast may take the ground, for its sides: down from the
    // ground at its rim. rim: that height; toRim: metres to it.
    public static float SideLowest(float rim, float toRim, float slope) => rim - slope * Math.Max(0f, toRim);

    // How high filling may heap it up: from the lowest it covers.
    public static float HeapHighest(float lowest, float toRim, float slope) => lowest + slope * Math.Max(0f, toRim);

    // Earth that would stand steeper than that against what lies beside it slides: what
    // was dug is less deep there, what was filled in less high, never more than it was
    // moved. Goes for any mixture of holes, whatever they were made with. Only what
    // changed gives way, so the map's own steep places stay. held: a wall between two
    // neighbours (row, column, and the steps to the other). Heights and slope in the
    // same measure, cell in metres.
    public static void Slide(float[,] before, float[,] after, float cell, float slope, Func<int, int, int, int, bool> held)
    {
        int rows = after.GetLength(0), columns = after.GetLength(1);

        for (int round = 0; round < 12; round++)
        {
            bool still = true;

            for (int n = 0; n < rows * columns; n++)
            {
                int at = round % 2 == 0 ? n : rows * columns - 1 - n, k = at / columns, i = at % columns;
                float was = before[k, i], now = after[k, i], next = now;

                for (int side = 0; side < 9 && now != was; side++)
                {
                    int dk = side / 3 - 1, di = side % 3 - 1;

                    if (side == 4 || k + dk < 0 || i + di < 0 || k + dk >= rows || i + di >= columns || held != null && held(k, i, dk, di))
                    {
                        continue;
                    }

                    float most = slope * cell * (dk != 0 && di != 0 ? 1.4142f : 1f), beside = after[k + dk, i + di];
                    next = now < was ? Math.Min(was, Math.Max(next, beside - most)) : Math.Max(was, Math.Min(next, beside + most));
                }

                still &= next == now;
                after[k, i] = next;
            }

            if (still)
            {
                return;
            }
        }
    }

    // ---- Soft edges ----

    // What is seen and walked on is the dug shape with its edges rounded off, as loose
    // earth lies: each spot the average of those round it, this many times over. The
    // shape itself is kept as it was dug, so that it does not melt away with every
    // scoop. Spots further off than this from anything dug stay as they are.
    public const int SoftReach = 3;

    // Heights in metres. original: as the map made it; fixedDepth: how deep each spot
    // may be dug (what may not be touched keeps still); held: as for Slide; rough: -1
    // to 1, how uneven the earth lies there. soft: what comes out; the outermost
    // SoftReach rows and columns are only there to be averaged with.
    public const float Roughness = 0.045f;

    public static void Soften(float[,] hard, float[,] original, float[,] allowed, float cell, Func<int, int, int, int, bool> held,
        Func<int, int, float> rough, float[,] soft)
    {
        int rows = hard.GetLength(0), columns = hard.GetLength(1);
        var share = new float[rows, columns];       // how much of it is dug earth
        var still = new bool[rows, columns];
        float[,] height = (float[,])hard.Clone(), nextHeight = new float[rows, columns], nextShare = new float[rows, columns];

        for (int k = 0; k < rows; k++)
        {
            for (int i = 0; i < columns; i++)
            {
                float dug = original[k, i] - hard[k, i];
                share[k, i] = Math.Min(1f, Math.Max(0f, dug) / 0.15f);
                still[k, i] = dug < 0.005f && allowed[k, i] < 0.03f;
            }
        }

        for (int round = 0; round < SoftReach; round++)
        {
            for (int k = 0; k < rows; k++)
            {
                for (int i = 0; i < columns; i++)
                {
                    float sum = 0f, dug = 0f;

                    for (int side = 0; side < 9; side++)
                    {
                        int dk = side / 3 - 1, di = side % 3 - 1;
                        float weight = (dk == 0 ? 0.5f : 0.25f) * (di == 0 ? 0.5f : 0.25f);
                        bool own = side == 4 || k + dk < 0 || i + di < 0 || k + dk >= rows || i + di >= columns
                            || still[k + dk, i + di] || still[k, i] || held != null && held(k, i, dk, di);

                        // Nothing comes over a wall: it leans on itself there.
                        sum += weight * (own ? height[k, i] : height[k + dk, i + di]);
                        dug += weight * (own ? share[k, i] : share[k + dk, i + di]);
                    }

                    nextHeight[k, i] = sum;
                    nextShare[k, i] = dug;
                }
            }

            (height, nextHeight) = (nextHeight, height);
            (share, nextShare) = (nextShare, share);
        }

        for (int k = 0; k < rows; k++)
        {
            for (int i = 0; i < columns; i++)
            {
                float much = still[k, i] ? 0f : Math.Min(1f, share[k, i] * 1.7f);

                if (much < 0.004f)
                {
                    soft[k, i] = hard[k, i];
                    continue;
                }

                // Uneven on the slopes only: floors are for duckboards.
                float up = (height[Math.Min(rows - 1, k + 1), i] - height[Math.Max(0, k - 1), i]) / (2f * cell);
                float along = (height[k, Math.Min(columns - 1, i + 1)] - height[k, Math.Max(0, i - 1)]) / (2f * cell);
                float steep = Math.Min(1f, (float)Math.Sqrt(up * up + along * along) / 0.45f);
                float to = height[k, i] + (rough != null ? rough(k, i) * Roughness * steep : 0f);
                to = hard[k, i] + (to - hard[k, i]) * much;

                // Never over the old ground, nor deeper than anyone may dig.
                soft[k, i] = Math.Min(original[k, i], Math.Max(Math.Min(hard[k, i], original[k, i] - allowed[k, i]), to));
            }
        }
    }

    // How deep a blast may dig. fromWall: metres to the boards of the nearest one.
    public static float CraterAllowed(float allowed, float fromWall)
    {
        return Math.Min(Math.Min(allowed, CraterDepth), BankAt(fromWall));
    }

    // The slope of earth behind a trench wall: metres under the old surface, this
    // far behind its boards. Nobody digs it away, by hand or otherwise, and it is
    // thrown up when a wall is finished.
    public static float BankAt(float behind) => BankUnder + BankSlope * Math.Max(0f, behind);

    // Metres from its boards for a spot behind a wall: off them, and past its end.
    public static float BehindWall(float off, float past)
    {
        past = Math.Max(0f, past) * BankPastEnd;
        off = Math.Max(0f, off);
        return (float)Math.Sqrt(off * off + past * past);
    }

    // On which side of a wall the earth is, 1 or -1, from the ground's height on
    // either; 0 when it stands in the open, or in the middle of a hole.
    public const float BankFrom = 0.35f;

    public static int BankSide(float before, float behind)
    {
        return Math.Abs(behind - before) < BankFrom ? 0 : behind > before ? 1 : -1;
    }

    // Beside a building, a wreck or a tree no deeper than it always was (the
    // user's choice), or men would get in under them: this deep up to the first
    // distance, all of it from the second on.
    public const float BesideDepth = 1f;
    public const float BesideClear = 1f;
    public const float BesideFull = 2.8f;

    // How far one spot may be dug below the surface the map gives it. dug: how
    // deep the map's own trench is there; open: the depth in open ground (less
    // in the village); from: metres to the nearest thing that stands there.
    public static float Allowed(float dug, float open, float from)
    {
        float t = Math.Max(0f, Math.Min(1f, (from - BesideClear) / (BesideFull - BesideClear)));
        float beside = Math.Min(open, BesideDepth), depth = beside + (open - beside) * t * t * (3f - 2f * t);
        return Math.Max(0f, Math.Min(depth, TrenchDepth - Math.Max(0f, dug)));
    }

    // The lowest a sample may be dug to. own: as far as this spot may be dug.
    //
    // Without a level floor (craters) that is it, so the bottom copies every bump
    // of the ground. With one (shovel scoops) the whole scoop digs to one height:
    // the lowest any spot it covers may go (scoopLowest). Digging next to an
    // existing trench therefore carries its floor on level. On a slope the uphill
    // side may go up to slopeAllowance deeper to stay level; past that it steps.
    public static float LowestHeight(float own, float scoopLowest, float slopeAllowance, bool levelFloor)
    {
        return levelFloor ? Math.Max(scoopLowest, own - Math.Max(0f, slopeAllowance)) : own;
    }

    // The slope allowance shrinks where little is left to dig: the floor of a deep
    // trench stays where it is. allowed: metres.
    public static float AllowanceShare(float allowed)
    {
        return Math.Max(0f, Math.Min(1f, allowed));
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
    // never leaves it hanging. footprintLowest is the lowest the ground under the
    // wall may be dug; nearbyLowest the lowest within reach of a shovel scoop that
    // could touch it.
    public static float TrenchWallBase(float footprintLowest, float nearbyLowest, float slopeAllowance)
    {
        return LowestHeight(footprintLowest, Math.Min(nearbyLowest, footprintLowest), slopeAllowance, true);
    }
}
