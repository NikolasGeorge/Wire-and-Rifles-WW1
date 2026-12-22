using System;

// A point on the deploy map as one team sees it.
public struct DeployPoint
{
    public float X;
    public float Z;

    // The team can spawn there now.
    public bool Spawnable;

    // The team could take or lose it now (not locked).
    public bool InPlay;
}

// Which spawn on the deploy map is closest to the fight: the one that is picked
// until the player clicks another. Pure for unit tests.
public static class DeployMapRules
{
    public const int Headquarters = -1;

    // Closer than this counts as just as close.
    private const float SameMetres = 1f;

    // Index of the point, or Headquarters. The fight is at the points in play
    // that are not safely ours; if they all are, we are defending them; with
    // none in play it is at the enemy's base. Of two that are just as close,
    // the one nearer the enemy.
    public static int ClosestToTheFight(DeployPoint[] points, float baseX, float baseZ, float enemyX, float enemyZ)
    {
        int best = Headquarters;
        float bestAway = ToTheFight(points, baseX, baseZ, enemyX, enemyZ);
        float bestEnemy = Distance(baseX, baseZ, enemyX, enemyZ);

        for (int i = 0; i < points.Length; i++)
        {
            if (!points[i].Spawnable)
            {
                continue;
            }

            float away = ToTheFight(points, points[i].X, points[i].Z, enemyX, enemyZ);
            float enemy = Distance(points[i].X, points[i].Z, enemyX, enemyZ);

            if (away < bestAway - SameMetres || (away <= bestAway + SameMetres && enemy < bestEnemy))
            {
                best = i;
                bestAway = away;
                bestEnemy = enemy;
            }
        }

        return best;
    }

    private static float ToTheFight(DeployPoint[] points, float x, float z, float enemyX, float enemyZ)
    {
        float open = float.MaxValue;
        float held = float.MaxValue;

        foreach (DeployPoint point in points)
        {
            if (!point.InPlay)
            {
                continue;
            }

            float away = Distance(x, z, point.X, point.Z);

            if (point.Spawnable)
            {
                held = Math.Min(held, away);
            }
            else
            {
                open = Math.Min(open, away);
            }
        }

        if (open < float.MaxValue)
        {
            return open;
        }

        return held < float.MaxValue ? held : Distance(x, z, enemyX, enemyZ);
    }

    private static float Distance(float ax, float az, float bx, float bz)
    {
        return (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    }
}
