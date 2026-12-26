// How much of a weapon's movingInaccuracyPenalty a man shoots with, from how he moves. Pure for unit tests.
//
// Best to worst: standing still, walking crouched, walking, in the air (that penalty comes on top). The gas mask
// cost as much as walking till it took his sights from him (GasMask.BlocksSights), as in Battlefield 1.
public static class AccuracyRules
{
    public const float CrouchedWalk = 0.75f;
    public const float Walk = 1f;

    public static float MovingShare(bool moving, bool crouched)
    {
        return !moving ? 0f : crouched ? CrouchedWalk : Walk;
    }
}
