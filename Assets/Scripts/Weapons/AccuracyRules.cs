// How much of a weapon's movingInaccuracyPenalty a man shoots with, from how he
// moves and whether he has his gas mask on. Pure for unit tests.
//
// Best to worst: standing still, walking crouched, walking, in the air (that
// penalty comes on top). The mask costs as much as walking does, on top of
// whatever he is doing: standing still in it is always better than running in it.
public static class AccuracyRules
{
    public const float CrouchedWalk = 0.75f;
    public const float Walk = 1f;
    public const float Mask = 1f;

    public static float MovingShare(bool moving, bool crouched, bool masked)
    {
        return (!moving ? 0f : crouched ? CrouchedWalk : Walk) + (masked ? Mask : 0f);
    }
}
