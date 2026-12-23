using System;

// A trench wall takes the worst of what bursts behind it (the user's rule): whoever is close
// to one, on the other side of it from the burst, is hurt less. What goes off on his own
// side, in the trench with him, hurts as ever, and so does a direct hit. One wall counts, the
// best; two do not add up. Pure, so it is unit-tested in Tests/.
public static class BlastCover
{
    public const float Near = 2.5f;             // metres from the wall
    public const float TrenchWall = 0.5f;       // of the damage gets through: a player's wall
    public const float OldBoards = 0.8f;        // the map's worn ones
    // Metres it has to stand above his feet: not for one up on the bank. In a front trench
    // that nobody has dug deeper it is 0.9 to 1.
    private const float Covers = 0.5f;
    private const float Ends = 0.3f;            // walls stand end to end, never quite closed

    // Along and across are metres in the wall's own axes, from the middle of its foot.
    public static bool Shelters(float manAlong, float manAcross, float burstAlong, float burstAcross, float halfLong, float halfThick, float topOverFeet)
    {
        float side = manAcross < 0f ? -1f : 1f, man = manAcross * side, burst = burstAcross * side;

        // Too low for him, he is on top of it, or it burst on his side.
        if (topOverFeet < Covers || man < halfThick - 0.05f || burst > halfThick)
        {
            return false;
        }

        if (BuildRules.DistanceToBox(manAlong, 0f, man, -halfLong, 0f, -halfThick, halfLong, 0f, halfThick) > Near)
        {
            return false;
        }

        // The way from the burst to him goes through this wall, not past its end.
        float share = man - burst < 0.001f ? 0f : Math.Max(0f, man - halfThick) / (man - burst);
        return Math.Abs(manAlong + (burstAlong - manAlong) * share) <= halfLong + Ends;
    }
}
