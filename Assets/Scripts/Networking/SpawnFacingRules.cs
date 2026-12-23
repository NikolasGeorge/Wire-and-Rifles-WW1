using System;

// An objective as one who spawns sees it.
public struct FacingPoint
{
    public float X;
    public float Z;
    public bool Inside;  // he comes in on it
    public bool ToTake;  // not his side's, and it could be taken now
}

// Which way a man looks as he comes in: to the nearest objective there is
// something to do at, or, if his side has them all, just the nearest. Pure for
// unit tests.
public static class SpawnFacingRules
{
    // Index of the point, or -1.
    public static int Pick(FacingPoint[] points, float x, float z)
    {
        int best = -1;
        float bestAway = float.MaxValue;
        bool bestToTake = false;

        for (int i = 0; i < points.Length; i++)
        {
            if (points[i].Inside)
            {
                continue;
            }

            float away = (points[i].X - x) * (points[i].X - x) + (points[i].Z - z) * (points[i].Z - z);

            if (best < 0 || points[i].ToTake && !bestToTake || points[i].ToTake == bestToTake && away < bestAway)
            {
                best = i;
                bestAway = away;
                bestToTake = points[i].ToTake;
            }
        }

        return best;
    }

    // Degrees, as Unity turns: 0 = +z, 90 = +x.
    public static float Yaw(float fromX, float fromZ, float toX, float toZ) => (float)(Math.Atan2(toX - fromX, toZ - fromZ) * 180.0 / Math.PI);
}
