using System;

// Rules for leaving the battlefield (MapBounds, BoundsWatch), with no Unity
// dependency so the test project compiles this file directly.
public static class BoundsRules
{
    // Inside the outline (corners as x/z pairs, in order round it; the last
    // joins the first), by the even-odd rule, so it may be any shape. An
    // outline of fewer than 3 corners has no edge: everywhere is inside.
    public static bool Inside(float x, float z, float[] xs, float[] zs)
    {
        int n = Math.Min(xs != null ? xs.Length : 0, zs != null ? zs.Length : 0);

        if (n < 3)
        {
            return true;
        }

        bool inside = false;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            if ((zs[i] > z) != (zs[j] > z))
            {
                float crossX = xs[j] + (z - zs[j]) * (xs[i] - xs[j]) / (zs[i] - zs[j]);

                if (x < crossX)
                {
                    inside = !inside;
                }
            }
        }

        return inside;
    }

    // How long a player has been outside: counting while they are out and
    // able to move, held while they cannot (downed), and back to nothing the
    // moment they are inside again.
    public static float OutsideFor(float before, bool outside, bool canMove, float deltaTime)
    {
        if (!outside)
        {
            return 0f;
        }

        return canMove ? before + Math.Max(0f, deltaTime) : before;
    }

    // The whole seconds the warning shows: the full allowance as they step
    // out, 1 in the last second, 0 once time is up.
    public static int SecondsShown(float outsideFor, float secondsAllowed)
    {
        return (int)Math.Ceiling(Math.Max(0f, secondsAllowed - outsideFor));
    }

    // The server's call: time is up, plus a little grace for the time a
    // player's position takes to reach it.
    public static bool TimeUp(float outsideFor, float secondsAllowed, float grace)
    {
        return outsideFor >= secondsAllowed + Math.Max(0f, grace);
    }
}
