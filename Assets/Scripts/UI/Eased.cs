// A number that comes over the network in steps (ten a second), shown moving evenly from one
// to the next. Look only: rules go by the number itself. The host, who has it new every
// frame, sees it a moment late and just as smooth.
public struct Eased
{
    // A little more than the time between two that come in.
    public const float Over = 0.12f;

    private float shown, target, perSecond, at;
    private int of;
    private bool begun;

    // Further than snap at once is no movement but something new (a round begun).
    public float Step(float value, float now, float snap = 30f, int thing = 0)
    {
        if (!begun || thing != of || System.Math.Abs(value - shown) > snap)
        {
            begun = true;
            of = thing;
            shown = target = value;
            at = now;
            return shown;
        }

        if (value != target)
        {
            target = value;
            perSecond = System.Math.Abs(value - shown) / Over;
        }

        float most = perSecond * System.Math.Max(0f, now - at);
        at = now;
        shown = System.Math.Abs(target - shown) <= most ? target : shown + System.Math.Sign(target - shown) * most;
        return shown;
    }
}
