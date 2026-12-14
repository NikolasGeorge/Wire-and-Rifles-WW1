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
