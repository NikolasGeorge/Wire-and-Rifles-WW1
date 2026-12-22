using System;

// How a downed player's body is laid on the ground, with no Unity dependency
// so the test project compiles this file directly. PlayerNetworkHealth
// measures the world (raycasts) and applies the result.
public static class DownedPoseRules
{
    // Yaw offsets tried for the body, in order of preference: the natural
    // fall (backwards from where the player faced), the opposite way, then
    // either side.
    public static readonly float[] YawCandidates = { 0f, 180f, 90f, -90f };

    // The first direction with room for the whole body; otherwise the one
    // with the most room. -1 with no candidates.
    public static int PickDirection(float[] clearances, float needed)
    {
        if (clearances == null || clearances.Length == 0)
        {
            return -1;
        }

        int best = 0;

        for (int i = 0; i < clearances.Length; i++)
        {
            if (clearances[i] >= needed)
            {
                return i;
            }

            if (clearances[i] > clearances[best])
            {
                best = i;
            }
        }

        return best;
    }

    // The soldier's three fall clips (SoldierAnimationSetup): Fall1 to his
    // knees and onto his face, Fall2 flat on his back, Fall3 spun round onto
    // his back. Which way the head ends up from where he faced, and how much
    // room the body needs that way, measured on the soldier rig (m).
    public const int Falls = 3;
    public const float LongestFall = 1.75f;
    private static readonly float[] HeadYaws = { 0f, 180f, 0f };
    private static readonly float[] Reaches = { 1.35f, LongestFall, 1.4f };

    public static float FallHeadYaw(int fall) => HeadYaws[Wrap(fall)];
    public static float FallReach(int fall) => Reaches[Wrap(fall)];

    private static int Wrap(int fall) => ((fall % Falls) + Falls) % Falls;

    // The first fall from seed on that fits without turning him; when none
    // does, the one that needs least room (FallYaw then turns it).
    // clearances: free distance in YawCandidates order.
    public static int PickFall(int seed, float[] clearances)
    {
        for (int i = 0; i < Falls; i++)
        {
            int fall = Wrap(seed + i);

            if (FallYaw(fall, clearances) == 0f)
            {
                return fall;
            }
        }

        return 0;
    }

    // How far to turn him as he falls so the body has room: not at all if it
    // fits the way the clip goes, else towards the first way that does.
    public static float FallYaw(int fall, float[] clearances)
    {
        float head = FallHeadYaw(fall);
        float reach = FallReach(fall);

        if (clearances == null || clearances.Length != YawCandidates.Length
            || clearances[Array.IndexOf(YawCandidates, head)] >= reach)
        {
            return 0f;
        }

        float yaw = YawCandidates[PickDirection(clearances, reach)] - head;
        return yaw > 180f ? yaw - 360f : yaw <= -180f ? yaw + 360f : yaw;
    }

    // Tilt (degrees, positive = head up) that lays the body along the ground
    // between the feet and a point `run` metres towards the head that is
    // `rise` metres higher. Clamped so a step or a wall top does not stand
    // the body up.
    public static float SlopePitchDegrees(float rise, float run, float maxDegrees)
    {
        if (run <= 0.001f || float.IsNaN(rise) || float.IsInfinity(rise))
        {
            return 0f;
        }

        float degrees = (float)(Math.Atan2(rise, run) * 180.0 / Math.PI);
        float limit = Math.Abs(maxDegrees);

        return Math.Max(-limit, Math.Min(limit, degrees));
    }
}
