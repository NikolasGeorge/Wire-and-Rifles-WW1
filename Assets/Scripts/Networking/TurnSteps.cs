using System;

// The feet of a man who turns on the spot, as others see him: they stay where they stand
// while his body comes round, then follow in steps, one after the other, the foot on the
// side he turns to first. Without it he spins like a figure on a stand. Look only.
// Pure, so it is unit-tested in Tests/. Degrees, clockwise from above.
public sealed class TurnSteps
{
    public const float StepAt = 42f;        // his body is this far round: a step
    public const float CloseUp = 9f;        // not worth a step of the other foot
    public const float Most = 78f;          // no leg turns further than this
    private const float SlowStep = 0.27f, QuickStep = 0.15f;   // seconds in the air
    private const float QuickTurn = 300f;   // degrees a second
    private const float SettleAfter = 0.5f; // still for so long: feet under him again

    private struct Foot
    {
        public float at, from, t;           // t below 0: it stands
        public bool Stands => t < 0f;
    }

    private Foot left, right;
    private float body, rate, still;
    private int follow;                     // the other foot comes after: 1 left, 2 right

    // From where his body faces to where each foot does.
    public float LeftOff => Delta(body, left.at);
    public float RightOff => Delta(body, right.at);

    // How far each is off the ground, 0 to 1.
    public float LeftUp => Up(left);
    public float RightUp => Up(right);

    public bool AtRest => left.Stands && right.Stands && Math.Abs(LeftOff) < 0.2f && Math.Abs(RightOff) < 0.2f;

    // Both under him: he has walked, or has only just come.
    public void Plant(float yaw)
    {
        body = left.at = right.at = yaw;
        left.t = right.t = -1f;
        rate = still = 0f;
        follow = 0;
    }

    public void Advance(float yaw, float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        float turned = Delta(body, yaw);
        body = yaw;
        rate += (turned / dt - rate) * (1f - (float)Math.Exp(-14f * dt));
        still = Math.Abs(turned / dt) > 12f ? 0f : still + dt;

        Move(ref left, dt);
        Move(ref right, dt);
        Hold(ref left);
        Hold(ref right);

        if (!left.Stands || !right.Stands)
        {
            return;
        }

        if (follow != 0)
        {
            int next = follow;
            follow = 0;

            if (Math.Abs(next == 1 ? LeftOff : RightOff) > CloseUp)
            {
                Lift(next);
                return;
            }
        }

        float most = Math.Max(Math.Abs(LeftOff), Math.Abs(RightOff));

        if (most > StepAt || most > CloseUp && still > SettleAfter)
        {
            // They lag behind to the left: he turns to the right, and that foot goes first.
            int first = LeftOff + RightOff < 0f ? 2 : 1;

            if (Math.Abs(first == 1 ? LeftOff : RightOff) <= CloseUp)
            {
                first = 3 - first;
            }

            Lift(first);
            follow = 3 - first;
        }
    }

    private void Lift(int which)
    {
        if (which == 1)
        {
            left.from = left.at;
            left.t = 0f;
        }
        else
        {
            right.from = right.at;
            right.t = 0f;
        }
    }

    private void Move(ref Foot foot, float dt)
    {
        if (foot.Stands)
        {
            return;
        }

        float quick = Math.Min(1f, Math.Abs(rate) / QuickTurn);
        foot.t += dt / (SlowStep + (QuickStep - SlowStep) * quick);

        // To where he will face, a little ahead of him while he goes on turning.
        float goal = body + Math.Max(-22f, Math.Min(22f, rate * 0.1f));

        if (foot.t >= 1f)
        {
            foot.t = -1f;
            foot.at = goal;
            return;
        }

        float k = foot.t * foot.t * (3f - 2f * foot.t);
        foot.at = foot.from + Delta(foot.from, goal) * k;
    }

    private void Hold(ref Foot foot)
    {
        float off = Delta(body, foot.at);

        if (Math.Abs(off) > Most)
        {
            foot.at = body + Math.Sign(off) * Most;
        }
    }

    private static float Up(Foot foot) => foot.Stands ? 0f : (float)Math.Sin(Math.PI * foot.t);

    // The short way round, -180 to 180.
    public static float Delta(float from, float to)
    {
        float d = (to - from) % 360f;
        return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
    }
}
