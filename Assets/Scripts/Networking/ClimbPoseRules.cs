using System;

// How a man on a ladder looks to others: which rung each hand and foot is at, by
// how far up he is. A hand and the other side's foot hold on while the other two go
// up past them. Look only. Pure, so it is unit-tested in Tests/.
public static class ClimbPoseRules
{
    // Of the ladder's model, metres along it (SoldierAnimationSetup.Climb logs them).
    public static readonly float[] Rungs = { 0.28f, 0.7f, 1.11f, 1.52f, 1.91f, 2.3f };

    public const float Round = 0.81f;       // metres he climbs while each limb moves once
    public const float HandHighest = 1.72f; // over his feet, as a hand takes hold
    public const float FootHighest = 0.42f;

    // Where one limb is, metres along the ladder. above: his feet over its foot;
    // highest: HandHighest or FootHighest; second: it moves while the first holds on;
    // off: 0 to 1, how far it is from the rungs just now.
    public static float LimbAt(float above, float highest, bool second, float length, out float off)
    {
        float turn = above / Round + (second ? 0.5f : 0f), whole = (float)Math.Floor(turn), part = turn - whole;
        float held = (whole - (second ? 0.5f : 0f)) * Round + highest;
        float t = Math.Max(0f, part * 2f - 1f);
        t = t * t * (3f - 2f * t);
        off = (float)Math.Sin(t * Math.PI);
        float from = Rung(held, length), to = Rung(held + Round, length);
        return from + (to - from) * t;
    }

    // The nearest one; past the last of them the ladder's top.
    public static float Rung(float along, float length)
    {
        float best = length - 0.06f;

        foreach (float rung in Rungs)
        {
            if (rung < length && Math.Abs(rung - along) < Math.Abs(best - along))
            {
                best = rung;
            }
        }

        return best;
    }
}
